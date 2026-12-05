<#
.SYNOPSIS
Queries recorded MSBuild diagnostic events without rebuilding the project.
.DESCRIPTION
Uses the SDK selected by this repository. Results follow the recorded event
order. Summary counts use the reported severity and ID, including repeated
occurrences across target frameworks. Example messages come from the log;
rule titles are optional metadata supplied separately by diagnostic authors.
A successful query exits zero, including when there are no matching events.
.PARAMETER Path
Path to an existing MSBuild binary log, relative to the caller or absolute.
.PARAMETER Query
Failure (default) prints the first recorded error and up to eight groups.
FirstError prints the first recorded error. Summary prints every group.
Instances prints the first matching events for an exact ID, ignoring case.
.PARAMETER Id
Diagnostic ID used by Instances. Use '(no ID)' for diagnostics without a code.
.PARAMETER First
Maximum number of matching events for Instances. Defaults to five.
.EXAMPLE
.\build\binlog.ps1 -Path .\obj\validation\run\build-Debug.binlog
.EXAMPLE
.\build\binlog.ps1 -Path build.binlog -Query Instances -Id MSB4044 -First 3
#>
[CmdletBinding()]
param (
    [Parameter(Mandatory, Position = 0)]
    [string]$Path,

    [ValidateSet('Failure', 'FirstError', 'Summary', 'Instances')]
    [string]$Query = 'Failure',

    [string]$Id,

    [ValidateRange(1, 2147483647)]
    [int]$First = 5
)

$ErrorActionPreference = 'Stop'
if (($Query -eq 'Instances') -ne (-not [string]::IsNullOrWhiteSpace($Id))) {
    throw 'Specify -Id with the Instances query.'
}

$log = Get-Item -LiteralPath $Path
if ($log -isnot [System.IO.FileInfo]) {
    throw "Expected a binary log file at '$Path'."
}

# Pass path and ID as data, including characters special to the MSBuild
# command line. Restore the caller's environment after the child exits.
$previousPath = $env:TREES_QUERY_BINLOG
$previousId = $env:TREES_QUERY_DIAGNOSTIC
Push-Location -LiteralPath $PSScriptRoot
try {
    $env:TREES_QUERY_BINLOG = $log.FullName
    $env:TREES_QUERY_DIAGNOSTIC = $Id
    & dotnet msbuild binlog.proj -nologo -v:minimal -tl:off "-p:Query=$Query" "-p:First=$First"
    $result = $LASTEXITCODE
}
finally {
    $env:TREES_QUERY_BINLOG = $previousPath
    $env:TREES_QUERY_DIAGNOSTIC = $previousId
    Pop-Location
}

exit $result
