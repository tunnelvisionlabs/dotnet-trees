<#
.SYNOPSIS
    Builds the solution and tests the supported runtime combinations on Windows.
.DESCRIPTION
    Requires Windows and a dotnet SDK selected by global.json. Restores from
    NuGet.Config, reuses the global NuGet package cache, and stores newly
    restored packages under obj/validation/cache. Uses the tool versions in
    .nuget/packages.config. CI jobs can preinstall those tools under packages.
    Runs net452 with x86 OpenCover, both .NET Standard 1.1 and 2.0 library
    builds on x64 .NET Framework, and netcoreapp3.0 on .NET Core 3.0.3 x64.
    The first extended run downloads Microsoft's checksum-pinned runtime to
    the repository cache. Subsequent runs reuse it.
    An MSBuild failure prints a diagnostic summary from the stage binlog.
    Each stage retains its complete output in the run directory. A native
    command failure returns its original exit code.
.PARAMETER Configuration
    Configuration to build and test. Defaults to both Debug and Release.
.PARAMETER OutputDirectory
    A new directory for this run, relative to the repository root or
    absolute. Defaults to a distinct directory under obj/validation.
.PARAMETER SkipExtendedTests
    Runs the regular x86 coverage suite only. AppVeyor uses this switch.
.EXAMPLE
    .\build\validate.ps1 -Configuration Debug
#>
[CmdletBinding()]
param (
    [ValidateNotNullOrEmpty()]
    [ValidateSet('Debug', 'Release')]
    [string[]]$Configuration = @('Debug', 'Release'),

    [string]$OutputDirectory,

    [switch]$SkipExtendedTests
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

function Get-CoreTestRuntime {
    $name = "dotnet-runtime-$coreVersion-win-x64"
    $directory = Join-Path $cache $name
    $hostPath = Join-Path $directory 'dotnet.exe'
    if (Test-Path -LiteralPath $hostPath -PathType Leaf) { return $directory }

    $url = "https://builds.dotnet.microsoft.com/dotnet/Runtime/$coreVersion/$name.zip"
    # SHA-512 from Microsoft's dotnet/release-metadata/3.0/releases.json.
    $sha512 = '00428351d01f90e2951699f035d60068313f59e8ca5f07dfe228f1196644d2e1e4d7d8e80396bbc659001ac47df000c2f3b73433cba5f18ee7a39c0465daf60b'
    $archive = Join-Path $runDirectory "$name.zip"
    $unpacked = Join-Path $cache "$name-$runId"
    $cachePath = [IO.Directory]::CreateDirectory($cache).FullName
    foreach ($path in $unpacked, $directory) {
        if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path)) -ne $cachePath) {
            throw "Runtime extraction must stay under $cachePath."
        }
    }
    Write-Host "Fetching .NET Core $coreVersion x64 for local tests."
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash -ne $sha512) {
            throw "SHA-512 verification failed for $name.zip."
        }
        Expand-Archive -LiteralPath $archive -DestinationPath $unpacked
        # Publish only a complete runtime, even if two validations start together.
        try { [IO.Directory]::Move($unpacked, $directory) }
        catch [IO.IOException] {
            if (-not (Test-Path -LiteralPath $hostPath -PathType Leaf)) { throw }
        }
    } finally {
        if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive }
        if (Test-Path -LiteralPath $unpacked) { Remove-Item -LiteralPath $unpacked -Recurse -Force }
    }
    return $directory
}

function Read-TestResult {
    param ([string]$Path)

    $result = ([xml](Get-Content -LiteralPath $Path -Raw)).assemblies.assembly
    if (-not $result -or [int]$result.passed -le 0 -or [int]$result.failed -ne 0 -or [int]$result.GetAttribute('errors') -ne 0) {
        throw "Expected a passing, nonempty xUnit result in $Path."
    }
    return $result
}

function Invoke-ExtendedTests {
    param ([string]$Config)

    $suite = 'TunnelVisionLabs.Collections.Trees.Test'
    $testOutput = Join-Path $root "$suite/bin/$Config"
    $coreAssembly = Join-Path $testOutput "netcoreapp3.0/$suite"
    $stage = "test-$Config-netcoreapp3.0"
    $xmlPath = Join-Path $runDirectory "$stage.xml"
    $previousRoot = $env:DOTNET_ROOT
    $previousLookup = $env:DOTNET_MULTILEVEL_LOOKUP
    try {
        # The child process exercising small stacks must also use the private runtime.
        $env:DOTNET_ROOT = $coreRuntime
        $env:DOTNET_MULTILEVEL_LOOKUP = '0'
        Invoke-Stage $stage (Join-Path $coreRuntime 'dotnet.exe') @('exec', '--fx-version', $coreVersion,
            '--depsfile', "$coreAssembly.deps.json", $coreRunner, "$coreAssembly.dll", '-xml', $xmlPath)
    } finally {
        $env:DOTNET_ROOT = $previousRoot
        $env:DOTNET_MULTILEVEL_LOOKUP = $previousLookup
    }
    $tests = Read-TestResult $xmlPath
    Write-Host "$Config | netcoreapp3.0 on .NET Core $coreVersion x64 | $($tests.passed) tests passed"

    foreach ($target in 'netstandard1.1', 'netstandard2.0') {
        $stage = "test-$Config-$target"
        $directory = Join-Path $runDirectory "$Config-$target"
        Copy-Item -LiteralPath (Join-Path $testOutput 'net452') -Destination $directory -Recurse
        foreach ($library in 'TunnelVisionLabs.Collections.Trees', 'TunnelVisionLabs.Collections.Trees.Experimental') {
            $binary = Join-Path $root "$library/bin/$Config/$target/$library"
            Copy-Item -LiteralPath "$binary.dll", "$binary.pdb" -Destination $directory -Force
        }
        $xmlPath = Join-Path $runDirectory "$stage.xml"
        Invoke-Stage $stage $frameworkRunner @((Join-Path $directory "$suite.dll"), '-noshadow', '-xml', $xmlPath)
        $tests = Read-TestResult $xmlPath
        Write-Host "$Config | $target on .NET Framework x64 | $($tests.passed) tests passed"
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
    $coreVersion = '3.0.3'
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

    if (-not $SkipExtendedTests) {
        $frameworkRunner = Find-TestTool 'xunit.runner.console' $runnerVersion 'tools/net452/xunit.console.exe'
        $coreRunner = Find-TestTool 'xunit.runner.console' $runnerVersion 'tools/netcoreapp2.0/xunit.console.dll'
        if (-not ($frameworkRunner -and $coreRunner)) { throw 'The pinned xUnit package is missing the extended test runners.' }
        $coreRuntime = Get-CoreTestRuntime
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

        $tests = Read-TestResult $testXml
        $reader = [Xml.XmlReader]::Create($coverageXml)
        try {
            if (-not $reader.ReadToFollowing('Summary') -or [int]$reader.GetAttribute('visitedSequencePoints') -le 0) {
                throw "$config produced no visited coverage points."
            }
            $coverage = $reader.GetAttribute('sequenceCoverage')
        } finally { $reader.Dispose() }
        # Keep MSBuild's localized counts when its console summary is available.
        $counts = @(Get-Content -LiteralPath (Join-Path $runDirectory "$buildName.log") -Tail 6 |
            Where-Object { $_ -match '^\s*\d+\s+\S' } | ForEach-Object { $_.Trim() })
        $buildStatus = if ($counts.Count -eq 2) { $counts -join ', ' } else { 'build passed' }
        Write-Host "$config | $buildStatus | $($tests.passed) tests passed, $($tests.failed) failed, $($tests.skipped) skipped | coverage $coverage%"
        if (-not $SkipExtendedTests) { Invoke-ExtendedTests $config }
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
