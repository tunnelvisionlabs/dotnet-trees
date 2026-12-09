<#
.SYNOPSIS
    Builds the solution and tests the supported runtime combinations on Windows.
.DESCRIPTION
    Requires Windows and a dotnet SDK selected by global.json. Restores from
    NuGet.Config, reuses the global NuGet package cache, and stores newly
    restored packages under obj/validation/cache. Uses the tool versions in
    .nuget/packages.config. CI jobs can preinstall those tools under packages.
    Runs the following library build/runtime pairings in each configuration:
      net45          / installed .NET Framework x86, with OpenCover
      netstandard1.1 / installed .NET Framework x64
      netstandard2.0 / installed .NET Framework x64
      netcoreapp3.0  / .NET Core 3.0.3 x64
      netstandard2.1 / .NET Core 3.0.3 x64
      net8.0         / .NET 8.0.34 x64
      netstandard2.0 / .NET 8.0.34 x64
      net8.0         / .NET 10.0.15 x64
    Both libraries use the selected build. Extended runs use isolated copies
    of the test output, including the child-process test helper. Extended
    pairings run concurrently after the x86 coverage run, up to the logical
    processor count by default. Tests within each pairing are sequential.
    Debug and Release run sequentially. Timings include process startup; timings.csv
    records stages, parallel extended-test wall time, and total elapsed time.
    The first extended run downloads Microsoft's checksum-pinned runtimes to
    the repository cache. Subsequent runs reuse them. No machine-wide install
    is performed, and runtime selection also applies to child-process tests.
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
.PARAMETER MaxParallelTests
    Maximum number of concurrent extended pairings. Defaults to the logical
    processor count, so all seven run together on machines with at least
    seven logical processors. Set to 1 to run the extended pairings sequentially.
.EXAMPLE
    .\build\validate.ps1 -Configuration Debug
#>
[CmdletBinding()]
param (
    [ValidateNotNullOrEmpty()]
    [ValidateSet('Debug', 'Release')]
    [string[]]$Configuration = @('Debug', 'Release'),

    [string]$OutputDirectory,

    [switch]$SkipExtendedTests,

    [ValidateRange(1, 1024)]
    [int]$MaxParallelTests = [Environment]::ProcessorCount
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exitCode = 1
$validationTimer = [Diagnostics.Stopwatch]::StartNew()
$stageTimings = [Collections.Generic.List[object]]::new()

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
    $timer = [Diagnostics.Stopwatch]::StartNew()
    try {
        & $Command @Arguments *> $log
        $status = $LASTEXITCODE
    } finally {
        $timer.Stop()
        $ErrorActionPreference = 'Stop'
        $stageTimings.Add([pscustomobject]@{ Stage = $Name; Seconds = $timer.Elapsed.TotalSeconds; ExitCode = $status })
    }
    Write-Host ("{0} | {1:F2} s" -f $Name, $timer.Elapsed.TotalSeconds)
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

function Get-TestRuntime {
    param ([string]$Version, [string]$Sha512)

    $name = "dotnet-runtime-$Version-win-x64"
    $directory = Join-Path $cache $name
    $hostPath = Join-Path $directory 'dotnet.exe'
    if (Test-Path -LiteralPath $hostPath -PathType Leaf) { return $directory }

    $url = "https://builds.dotnet.microsoft.com/dotnet/Runtime/$Version/$name.zip"
    $archive = Join-Path $runDirectory "$name.zip"
    $unpacked = Join-Path $cache "$name-$runId"
    $cachePath = [IO.Directory]::CreateDirectory($cache).FullName
    foreach ($path in $unpacked, $directory) {
        if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($path)) -ne $cachePath) {
            throw "Runtime extraction must stay under $cachePath."
        }
    }
    Write-Host "Fetching .NET $Version x64 for local tests."
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash -ne $Sha512) {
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
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $pairings = @(
        @{ Library = 'netstandard1.1'; Test = 'net452' }
        @{ Library = 'netstandard2.0'; Test = 'net452' }
        @{ Library = 'netcoreapp3.0'; Test = 'netcoreapp3.0' }
        @{ Library = 'netstandard2.1'; Test = 'netcoreapp3.0' }
        @{ Library = 'net8.0'; Test = 'net8.0' }
        @{ Library = 'netstandard2.0'; Test = 'net8.0' }
        @{ Library = 'net8.0'; Test = 'net10.0' }
    )
    $pending = [Collections.Generic.Queue[object]]::new()
    $parallelism = [Math]::Min($MaxParallelTests, $pairings.Count)
    foreach ($pair in $pairings) {
        $stage = "test-$Config-$($pair.Library)-on-$($pair.Test)-x64"
        $directory = Join-Path $runDirectory "$Config-$($pair.Library)-on-$($pair.Test)"
        Copy-Item -LiteralPath (Join-Path $testOutput $pair.Test) -Destination $directory -Recurse
        foreach ($library in 'TunnelVisionLabs.Collections.Trees', 'TunnelVisionLabs.Collections.Trees.Experimental') {
            $binary = Join-Path $root "$library/bin/$Config/$($pair.Library)/$library"
            Copy-Item -LiteralPath "$binary.dll", "$binary.pdb" -Destination $directory -Force
        }
        $xmlPath = Join-Path $runDirectory "$stage.xml"
        $assembly = Join-Path $directory $suite
        $command = $frameworkRunner
        $arguments = @("$assembly.dll", '-noshadow', '-xml', $xmlPath)
        $runtime = $testRuntimes[$pair.Test]
        $label = "$($pair.Library) on .NET Framework x64"
        if ($runtime) {
            # Pin both the test runner and the helper launched by the suite.
            foreach ($executable in $suite, 'WideRangeSplice') {
                $configPath = Join-Path $directory "$executable.runtimeconfig.json"
                $runtimeConfig = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
                $runtimeConfig.runtimeOptions.framework.version = $runtime.Version
                $runtimeConfig.runtimeOptions | Add-Member -NotePropertyName rollForward -NotePropertyValue 'Disable' -Force
                $runtimeConfig | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $configPath -Encoding utf8
            }
            $command = Join-Path $runtime.Directory 'dotnet.exe'
            $arguments = @('exec', '--runtimeconfig', "$assembly.runtimeconfig.json", '--depsfile', "$assembly.deps.json",
                $coreRunner, "$assembly.dll", '-xml', $xmlPath)
            $label = "$($pair.Library) on .NET $($runtime.Version) x64"
        }
        $pending.Enqueue([pscustomobject]@{
            Stage = $stage; Label = $label; Command = $command; Arguments = $arguments; Runtime = $runtime
            Xml = $xmlPath; Log = (Join-Path $runDirectory "$stage.log"); ErrorLog = (Join-Path $runDirectory "$stage.stderr.log")
            Process = $null
        })
    }

    $running = [Collections.Generic.List[object]]::new()
    $failure = $null
    $completed = $false
    try {
        while ($pending.Count -or $running.Count) {
            while ($pending.Count -and $running.Count -lt $parallelism) {
                $test = $pending.Dequeue()
                $previousEnvironment = @{}
                try {
                    if ($test.Runtime) {
                        $runtimeEnvironment = @{
                            DOTNET_ROOT = $test.Runtime.Directory; DOTNET_ROOT_X64 = $test.Runtime.Directory
                            DOTNET_MULTILEVEL_LOOKUP = '0'; DOTNET_ROLL_FORWARD = 'Disable'
                        }
                        foreach ($name in $runtimeEnvironment.Keys) {
                            $previousEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
                            [Environment]::SetEnvironmentVariable($name, $runtimeEnvironment[$name])
                        }
                    }
                    # Start-Process joins ArgumentList; quote each path for checkouts containing spaces.
                    $quotedArguments = $test.Arguments | ForEach-Object { '"' + $_ + '"' }
                    $test.Process = Start-Process -FilePath $test.Command -ArgumentList $quotedArguments -PassThru -WindowStyle Hidden `
                        -RedirectStandardOutput $test.Log -RedirectStandardError $test.ErrorLog
                    # Windows PowerShell needs an open handle to retain the exit code after the process exits.
                    [void]$test.Process.Handle
                    $running.Add($test)
                } finally {
                    foreach ($name in $previousEnvironment.Keys) {
                        [Environment]::SetEnvironmentVariable($name, $previousEnvironment[$name])
                    }
                }
            }
            foreach ($test in @($running.ToArray())) {
                if (-not $test.Process.HasExited) { continue }
                $test.Process.WaitForExit()
                $seconds = ($test.Process.ExitTime - $test.Process.StartTime).TotalSeconds
                $status = $test.Process.ExitCode
                if ($null -eq $status) { throw "Could not read the exit code for $($test.Stage)." }
                $stageTimings.Add([pscustomobject]@{ Stage = $test.Stage; Seconds = $seconds; ExitCode = $status })
                try {
                    if ($status -ne 0) {
                        if (-not $failure) { $script:exitCode = $status }
                        Get-Content -LiteralPath $test.Log, $test.ErrorLog -Tail 6 | ForEach-Object { Write-Host $_ }
                        throw "$($test.Stage) exited with code $status. Logs: $($test.Log), $($test.ErrorLog)"
                    }
                    $tests = Read-TestResult $test.Xml
                    Write-Host ("{0} | {1} | {2} tests passed | {3:F2} s" -f $Config, $test.Label, $tests.passed, $seconds)
                } catch {
                    if (-not $failure) { $failure = $_ }
                    Write-Host "FAILED $($test.Stage): $_"
                } finally {
                    $test.Process.Dispose()
                    [void]$running.Remove($test)
                }
            }
            if ($running.Count) { Start-Sleep -Milliseconds 50 }
        }
        $completed = -not $failure
    } finally {
        # Finish and release every launched process even if a later launch fails.
        foreach ($test in $running) {
            $test.Process.WaitForExit()
            $test.Process.Dispose()
        }
        $timer.Stop()
        $stageTimings.Add([pscustomobject]@{ Stage = "extended-$Config-wall"; Seconds = $timer.Elapsed.TotalSeconds; ExitCode = $(if ($completed) { 0 } else { 1 }) })
        Write-Host ("{0} | extended tests, up to {1} in parallel | {2:F2} s wall time" -f $Config, $parallelism, $timer.Elapsed.TotalSeconds)
    }
    if ($failure) { throw $failure }
}

Push-Location -LiteralPath $root
$savedEnvironment = @{}
$runDirectory = $null
try {
    if ([Environment]::OSVersion.Platform -ne 'Win32NT') {
        throw 'The net452 x86 tests and OpenCover require Windows.'
    }

    $runId = [guid]::NewGuid().ToString('N')
    $validationRoot = Join-Path $root 'obj/validation'
    if (-not $OutputDirectory) { $OutputDirectory = Join-Path $validationRoot $runId }
    $outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
    $runDirectory = (New-Item -ItemType Directory -Path $outputPath).FullName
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

    if (-not $SkipExtendedTests) {
        $frameworkRunner = Find-TestTool 'xunit.runner.console' $runnerVersion 'tools/net452/xunit.console.exe'
        $coreRunner = Find-TestTool 'xunit.runner.console' $runnerVersion 'tools/netcoreapp2.0/xunit.console.dll'
        if (-not ($frameworkRunner -and $coreRunner)) { throw 'The pinned xUnit package is missing the extended test runners.' }
        # SHA-512 values from https://builds.dotnet.microsoft.com/dotnet/release-metadata/{major.minor}/releases.json.
        $testRuntimes = [ordered]@{
            'netcoreapp3.0' = @{ Version = '3.0.3'; Sha512 = '00428351d01f90e2951699f035d60068313f59e8ca5f07dfe228f1196644d2e1e4d7d8e80396bbc659001ac47df000c2f3b73433cba5f18ee7a39c0465daf60b' }
            'net8.0' = @{ Version = '8.0.34'; Sha512 = 'd86d165a29dcdb71df23dd150a3fc5db6386fa55da5cb18c0c22889a0dab5071a3a2d852572e6cebfecf12b489870ac76243ae35665a746ed5b1011e7c68979d' }
            'net10.0' = @{ Version = '10.0.15'; Sha512 = '06f0bedd59ae4ac722ada805a6d6bbf605bcdc790c71f59b7003878072902b5cde5dec8c40c0baa81192660d4748e9d79afdbdcb0c0ea9d6b821d0a044c4c6dd' }
        }
        foreach ($runtime in $testRuntimes.Values) {
            $runtime.Directory = Get-TestRuntime -Version $runtime.Version -Sha512 $runtime.Sha512
        }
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
    $validationTimer.Stop()
    $stageTimings.Add([pscustomobject]@{ Stage = 'total-wall'; Seconds = $validationTimer.Elapsed.TotalSeconds; ExitCode = $exitCode })
    if ($runDirectory -and (Test-Path -LiteralPath $runDirectory -PathType Container)) {
        $stageTimings | Export-Csv -LiteralPath (Join-Path $runDirectory 'timings.csv') -NoTypeInformation
    }
    Write-Host ("Validation total | {0:F2} s wall time | exit {1}" -f $validationTimer.Elapsed.TotalSeconds, $exitCode)
}
exit $exitCode
