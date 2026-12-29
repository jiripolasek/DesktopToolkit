function Copy-PackageNotices($Assets, [string]$Layout, [string]$Id, [string]$PackagePath, [string[]]$Notices) {
    $package = $Assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $PackagePath } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    if (!$package) { throw "Cannot locate the restored package $Id." }
    $destination = [IO.Directory]::CreateDirectory((Join-Path $Layout "ThirdParty/$Id"))
    foreach ($file in $Notices) { Copy-Item -LiteralPath (Join-Path $package $file) -Destination $destination.FullName }
}

function Copy-RuntimeNotices($Assets, [string]$Rid, [string]$Layout, [switch]$IncludeDotNetRuntime) {
    $target = $Assets.targets.GetEnumerator() | Where-Object { $_.Key.EndsWith("/$Rid") } | Select-Object -First 1
    foreach ($entry in $target.Value.GetEnumerator()) {
        if ($entry.Value.type -ne 'package' -or !($entry.Value.runtime -or $entry.Value.native)) { continue }
        $library = $Assets.libraries[$entry.Key]
        $notices = @($library.files -match '^(license|notice|third[-_ ]?party[-_ ]?notices?)(\.(txt|md))?$')
        if (!$notices.Count) { continue }
        Copy-PackageNotices $Assets $Layout $entry.Key.Split('/')[0] $library.path $notices
    }

    if ($IncludeDotNetRuntime) {
        $runtimeId = "Microsoft.NETCore.App.Runtime.$Rid"
        $runtime = $Assets.project.frameworks.Values | ForEach-Object { $_.downloadDependencies } |
            Where-Object name -eq $runtimeId | Select-Object -First 1
        if (!$runtime) { throw "Cannot identify the restored .NET runtime pack for $Rid." }
        $version = $runtime.version.Trim('[', ']').Split(',')[0].Trim()
        $runtimePath = "$($runtimeId.ToLowerInvariant())/$version"
        Copy-PackageNotices $Assets $Layout $runtimeId $runtimePath @('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')
    }
}

function Copy-GalleryNotices([string]$Root, [string]$AssetsPath, [string]$Rid, [string]$Layout, [switch]$IncludeDotNetRuntime) {
    foreach ($file in 'LICENSE', 'NOTICE.md') { Copy-Item -LiteralPath (Join-Path $Root $file) -Destination $Layout }
    $assets = Get-Content -Raw -LiteralPath $AssetsPath | ConvertFrom-Json -AsHashtable
    Copy-RuntimeNotices $assets $Rid $Layout -IncludeDotNetRuntime:$IncludeDotNetRuntime
}
