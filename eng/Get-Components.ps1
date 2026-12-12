[CmdletBinding()]
param([string]$Tag, [switch]$Json, [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot))

$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $SourceRoot).FullName
$packageDirs = foreach ($componentDir in Get-ChildItem -Directory -LiteralPath (Join-Path $root 'components') | Sort-Object Name) {
    $additional = Join-Path $componentDir.FullName 'packages'
    if (Test-Path -LiteralPath $additional -PathType Container) {
        Get-ChildItem -Directory -LiteralPath $additional |
            Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'component.props') -PathType Leaf } |
            Sort-Object Name
    }
    $componentDir
}
$catalog = @(foreach ($dir in $packageDirs) {
    $manifest = Join-Path $dir.FullName 'component.props'
    $values = ([xml](Get-Content -Raw -LiteralPath $manifest)).Project.PropertyGroup
    $slug = [string]$values.ComponentSlug
    $id = [string]$values.PackageId
    $version = [string]$values.Version
    if ($slug -cnotmatch '^[a-z0-9]+(-[a-z0-9]+)*$' -or $id -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$' -or
        $version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$' -or !$values.Title -or !$values.Description -or !$values.ComponentStage) {
        throw "Invalid package metadata in $manifest."
    }
    $base = [IO.Path]::GetRelativePath($root, $dir.FullName).Replace('\', '/')
    $project = "$base/src/$id.csproj"
    $test = if ($values.ComponentTestProject) { "$base/$($values.ComponentTestProject)" }
    $check = if ($values.ComponentPackageCheck) { "$base/$($values.ComponentPackageCheck)" }
    $integration = if ($values.ComponentIntegrationCheck) { "$base/$($values.ComponentIntegrationCheck)" }
    $compatibility = if ($values.ComponentPackageCompatibilityCheck) { "$base/$($values.ComponentPackageCompatibilityCheck)" }
    foreach ($path in @($project, "$base/src/README.md", $test, $check, $integration, $compatibility) | Where-Object { $_ }) {
        if (!(Test-Path -LiteralPath (Join-Path $root $path) -PathType Leaf)) { throw "Missing $path." }
    }
    [pscustomobject]@{
        slug = $slug; title = [string]$values.Title; stage = [string]$values.ComponentStage
        packageId = $id; version = $version; description = [string]$values.Description
        project = $project; testProject = $test; packageCheck = $check
        integrationCheck = $integration; packageCompatibilityCheck = $compatibility
        isCompanion = $base -like '*/packages/*'
        hasSymbols = [string]$values.IncludeSymbols -ne 'false'
        tag = "$slug/v$version"
    }
})
if (!$catalog.Count) { throw 'The component catalog is empty.' }
foreach ($key in 'slug', 'packageId') {
    if ($catalog | Group-Object $key | Where-Object Count -gt 1) { throw "Duplicate component $key." }
}
if ($Tag -clike 'v*') {
    $mismatches = @($catalog | Where-Object { "v$($_.version)" -cne $Tag })
    if ($mismatches.Count) {
        throw "Toolkit tag '$Tag' must match every package version. Check: $($mismatches.packageId -join ', ')."
    }
} elseif ($Tag) {
    $catalog = @($catalog | Where-Object { $_.tag -ceq $Tag })
    if ($catalog.Count -ne 1) { throw "No component matches '$Tag'." }
}
if ($Json) { ConvertTo-Json -InputObject $catalog -Depth 3 } else { $catalog }
