#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$log = Get-Content -Raw -LiteralPath (Join-Path $SourceRoot 'CHANGELOG.md')
$section = ($log -split '(?m)^## ', 3)[1] -split '\r?\n', 2
$headings = @($log.Split("`n").Trim() -ceq "## $Version")
if ($headings.Count -ne 1 -or $section.Count -ne 2 -or $section[0] -cne $Version -or $section[1].Contains('<!-- Add release notes') -or
    !($section[1] -replace '(?s)<!--.*?-->', '').Trim()) {
    throw "Complete the changelog for v$Version before releasing."
}
$section[1].Trim()
