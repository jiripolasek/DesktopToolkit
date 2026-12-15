[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$TestProject,
    [Parameter(Mandatory)][string]$PackageProject,
    [Parameter(Mandatory)][string]$Destination
)

$ErrorActionPreference = 'Stop'
$tests = Split-Path -Parent $TestProject
Copy-Item -LiteralPath $PackageProject -Destination $Destination
Copy-Item -Path "$tests/*.xaml", "$tests/*.cs" -Destination $Destination
if (Test-Path -LiteralPath "$tests/Strings") {
    Copy-Item -LiteralPath "$tests/Strings" -Destination $Destination -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot/WinUI.ControlTests.manifest" -Destination "$Destination/app.manifest"

# The standalone app loses the test project's linked sources when it switches to package references.
$project = [xml](Get-Content -Raw -LiteralPath $TestProject)
foreach ($link in $project.SelectNodes('//Compile[@Include and @Link]')) {
    $source = Join-Path $tests $link.Include
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Missing linked source '$($link.Include)' for $TestProject."
    }
    Copy-Item -LiteralPath $source -Destination $Destination
}
