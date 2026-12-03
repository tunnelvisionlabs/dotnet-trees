<#
.SYNOPSIS
    Builds the solution and runs its Windows x86 test suite under OpenCover.
.DESCRIPTION
    Requires Windows and a dotnet SDK selected by global.json. Restores from
    NuGet.Config, reuses the global NuGet package cache, and stores newly
    restored packages under obj/validation/cache. Uses the tool versions in
    .nuget/packages.config. CI jobs can preinstall those tools under packages.
    An MSBuild failure prints a diagnostic summary from the stage binlog.
    Each stage retains its complete output in the run directory. A native
    command failure returns its original exit code.
.PARAMETER Configuration
    Configuration to build and test. Defaults to both Debug and Release.
.PARAMETER OutputDirectory
    A new directory for this run, relative to the repository root or
    absolute. Defaults to a distinct directory under obj/validation.
.EXAMPLE
    .\build\validate.ps1 -Configuration Debug
#>
[CmdletBinding()]
param (
    [ValidateNotNullOrEmpty()]
    [ValidateSet('Debug', 'Release')]
    [string[]]$Configuration = @('Debug', 'Release'),

    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exitCode = 1

function Invoke-Stage {
    param ([string]$Name, [string]$Command, [string[]]$Arguments, [switch]$MSBuild)

    $log = Join-Path $runDirectory "$Name.log"
    if ($MSBuild) {
        $binlog = Join-Path $runDirectory "$Name.binlog"
        $Arguments += @("-bl:$binlog;ProjectImports=None", '-nologo', '-tl:off')
    }

    # Windows PowerShell converts redirected native stderr into error records.
    # The child exit code determines whether the validation stage succeeded.
    $ErrorActionPreference = 'Continue'
    $PSNativeCommandUseErrorActionPreference = $false
    & $Command @Arguments *> $log
    $status = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($status -ne 0) {
        $script:exitCode = $status
        Write-Host "FAILED $Name (exit $status). Log: $log"
        if ($MSBuild -and (Test-Path -LiteralPath $binlog)) {
            try {
                & (Join-Path $PSScriptRoot 'binlog.ps1') -Path $binlog | Out-Host
            } catch {
                Write-Host "Diagnostic replay failed. $($_.Exception.Message)"
            }
        }
        Get-Content -LiteralPath $log -Tail 6 | ForEach-Object { Write-Host $_ }
        throw "Validation stopped at $Name."
    }
}

function Find-TestTool {
    param ([string]$Id, [string]$Version, [string]$Executable)

    $locations = @((Join-Path $root "packages/$Id.$Version"))
    foreach ($packageRoot in $packageRoots) {
        $locations += Join-Path $packageRoot "$Id/$Version"
    }
    foreach ($location in $locations) {
        $path = Join-Path $location $Executable
        if (Test-Path -LiteralPath $path -PathType Leaf) { return $path }
    }
}

Push-Location -LiteralPath $root
$savedEnvironment = @{}
try {
    if ([Environment]::OSVersion.Platform -ne 'Win32NT') {
        throw 'The net452 x86 tests and OpenCover require Windows.'
    }

    $runId = [guid]::NewGuid().ToString('N')
    $validationRoot = Join-Path $root 'obj/validation'
    if (-not $OutputDirectory) { $OutputDirectory = Join-Path $validationRoot $runId }
    $runDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    [void](New-Item -ItemType Directory -Path $runDirectory)
    $Configuration = @('Debug', 'Release') | Where-Object { $Configuration -contains $_ }
    Write-Host "Validation artifacts: $runDirectory"

    $cache = Join-Path $validationRoot 'cache'
    $sharedPackages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
    $localPackages = Join-Path $cache 'packages'
    $packageRoots = @($localPackages, $sharedPackages)
    $environment = @{
        DOTNET_CLI_HOME = Join-Path $cache 'cli'
        DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
        DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
        DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
        NUGET_HTTP_CACHE_PATH = Join-Path $cache 'http'
        NUGET_SCRATCH = Join-Path $cache 'scratch'
    }
    foreach ($name in $environment.Keys) {
        $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $environment[$name])
    }

    $sdk = & dotnet --version
    if ($LASTEXITCODE) { $exitCode = $LASTEXITCODE; throw 'Could not resolve the SDK from global.json.' }
    Write-Host "SDK $sdk | $($Configuration -join ', ')"
    $restoreArgs = @('--configfile', 'NuGet.Config', '--packages', $localPackages)
    if (Test-Path -LiteralPath $sharedPackages -PathType Container) {
        $restoreArgs += "-p:RestoreFallbackFolders=$sharedPackages"
    }

    $manifest = [xml](Get-Content -LiteralPath '.nuget/packages.config' -Raw)
    $coverVersion = $manifest.SelectSingleNode('/packages/package[@id="OpenCover"]').version
    $runnerVersion = $manifest.SelectSingleNode('/packages/package[@id="xunit.runner.console"]').version
    $coverArgs = @('OpenCover', $coverVersion, 'tools/OpenCover.Console.exe')
    $runnerArgs = @('xunit.runner.console', $runnerVersion, 'tools/net452/xunit.console.x86.exe')
    $cover = Find-TestTool @coverArgs
    $runner = Find-TestTool @runnerArgs
    if (-not ($cover -and $runner)) {
        $toolArgs = @('restore', 'build/ValidationTools.proj', '-p:ImportDirectoryBuildProps=false', '-p:ImportDirectoryBuildTargets=false',
            "-p:OpenCoverVersion=$coverVersion", "-p:XunitRunnerVersion=$runnerVersion") + $restoreArgs
        Invoke-Stage 'restore-tools' 'dotnet' $toolArgs -MSBuild
        $cover = Find-TestTool @coverArgs
        $runner = Find-TestTool @runnerArgs
        if (-not ($cover -and $runner)) { throw 'The restored packages did not contain the pinned x86 validation tools.' }
    }

    Invoke-Stage 'restore' 'dotnet' (@('restore', 'dotnet-trees.sln') + $restoreArgs) -MSBuild
    $buildArgs = @('--no-restore')
    # ReferenceAssemblyAnnotator 1.0.0-alpha.154 only searches NuGetPackageRoot.
    # Supply the restored reference directory when NuGet reused a fallback pack.
    $props = [xml](Get-Content -LiteralPath 'Directory.Build.props' -Raw)
    $version = $props.SelectSingleNode('//AnnotatedReferenceAssemblyVersion').InnerText
    $referencePath = "microsoft.netcore.app.ref/$version/ref"
    if (-not (Test-Path -LiteralPath (Join-Path $localPackages $referencePath))) {
        $referenceRoot = Join-Path $sharedPackages $referencePath
        if (Test-Path -LiteralPath $referenceRoot) {
            $referenceDirectory = @(Get-ChildItem -LiteralPath $referenceRoot -Directory)
            if ($referenceDirectory.Count -eq 1) {
                $buildArgs += "-p:AnnotatedReferenceAssemblyDirectory=$($referenceDirectory[0].FullName)/"
            }
        }
    }

    foreach ($config in $Configuration) {
        $buildName = "build-$config"
        Invoke-Stage $buildName 'dotnet' (@('build', 'dotnet-trees.sln', '-c', $config) + $buildArgs) -MSBuild
        $assembly = "TunnelVisionLabs.Collections.Trees.Test/bin/$config/net452/TunnelVisionLabs.Collections.Trees.Test.dll"
        # Use checkout-relative target arguments so paths containing spaces work
        # with both Windows PowerShell's native quoting and OpenCover's parser.
        $relativeTestXml = "obj/validation/$runId-$config.xml"
        $xunitArgs = "$assembly -noshadow -xml $relativeTestXml"
        if ($env:APPVEYOR -eq 'true') { $xunitArgs += ' -appveyor' }
        $coverageXml = Join-Path $runDirectory "coverage-$config.xml"
        $testXml = Join-Path $runDirectory "tests-$config.xml"
        try {
            Invoke-Stage "test-$config" $cover @('-register:Path32', "-target:$runner", "-targetdir:$root",
                "-targetargs:$xunitArgs", '-threshold:1', '-oldStyle', '-returntargetcode', '-filter:+[TunnelVisionLabs*]*',
                '-excludebyattribute:*.ExcludeFromCodeCoverage*', '-excludebyfile:*\*Designer.cs', '-hideskipped:All', "-output:$coverageXml")
        } catch {
            if (Test-Path -LiteralPath $relativeTestXml) {
                try {
                    $xml = [xml](Get-Content -LiteralPath $relativeTestXml -Raw)
                    $failure = $xml.SelectSingleNode('//test[@result="Fail"] | //errors/error')
                    if ($failure) {
                        $message = $failure.SelectSingleNode('failure/message').InnerText
                        Write-Host ("First xUnit failure: {0} | {1}" -f $failure.GetAttribute('name'), ($message -split '\r?\n')[0])
                    }
                } catch { Write-Host "Could not read the xUnit failure. See $testXml" }
            }
            throw
        } finally {
            if (Test-Path -LiteralPath $relativeTestXml) { Move-Item -LiteralPath $relativeTestXml -Destination $testXml }
        }

        $tests = ([xml](Get-Content -LiteralPath $testXml -Raw)).assemblies.assembly
        $reader = [Xml.XmlReader]::Create($coverageXml)
        try {
            if (-not $reader.ReadToFollowing('Summary') -or [int]$reader.GetAttribute('visitedSequencePoints') -le 0) {
                throw "$config produced no visited coverage points."
            }
            $coverage = $reader.GetAttribute('sequenceCoverage')
        } finally { $reader.Dispose() }
        if ([int]$tests.passed -le 0 -or [int]$tests.failed -ne 0 -or [int]$tests.GetAttribute('errors') -ne 0) {
            throw "$config did not produce a passing nonempty xUnit result. See $testXml"
        }
        # Keep MSBuild's localized counts when its console summary is available.
        $counts = @(Get-Content -LiteralPath (Join-Path $runDirectory "$buildName.log") -Tail 6 |
            Where-Object { $_ -match '^\s*\d+\s+\S' } | ForEach-Object { $_.Trim() })
        $buildStatus = if ($counts.Count -eq 2) { $counts -join ', ' } else { 'build passed' }
        Write-Host "$config | $buildStatus | $($tests.passed) tests passed, $($tests.failed) failed, $($tests.skipped) skipped | coverage $coverage%"
    }
    $exitCode = 0
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
} finally {
    foreach ($name in $savedEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name])
    }
    Pop-Location
}
exit $exitCode
