#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$gallery = Join-Path $PSScriptRoot '../../gallery'
$preferences = Get-Content -Raw -LiteralPath "$gallery/app/GalleryPreferences.cs"
$languageList = [regex]::Match($preferences, 'Languages\s*=\s*\[([^\]]+)\]').Groups[1].Value
$languages = @([regex]::Matches($languageList, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
if ($languages[0] -cne 'en-US' -or ($languages | Sort-Object -Unique).Count -ne $languages.Count) {
    throw 'Expected a unique list of Gallery languages starting with en-US.'
}

function Read-GalleryStrings([string]$Path) {
    $strings = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $document = [xml](Get-Content -Raw -LiteralPath $Path)
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $key = $entry.GetAttribute('name')
        $value = [string]$entry.value
        if (!$key -or [string]::IsNullOrWhiteSpace($value)) { throw "Empty key or value for '$key' in $Path." }
        if (!$strings.TryAdd($key, $value)) { throw "Duplicate '$key' in $Path." }
    }
    return $strings
}

foreach ($project in 'app', 'ui', 'Charts', 'Styles') {
    $samples = $project -in 'Charts', 'Styles'
    $root = if ($samples) { "$gallery/../components/$project/samples" } else { "$gallery/$project" }
    $folders = @(Get-ChildItem -LiteralPath "$root/Strings" -Directory -Name)
    if (Compare-Object $languages $folders -CaseSensitive) { throw "Picker and resource languages differ in $project." }
    $catalogs = @{}
    foreach ($language in $languages) {
        $catalogs[$language] = Read-GalleryStrings "$root/Strings/$language/Resources.resw"
    }
    $english = $catalogs['en-US']
    foreach ($language in $languages) {
        $strings = $catalogs[$language]
        if (!$english.Count -or $english.Count -ne $strings.Count) { throw "Mismatched resource counts in $project/$language." }
        foreach ($key in $english.Keys) {
            if (!$strings.ContainsKey($key)) { throw "Missing '$key' in $project/$language." }
            $formatted = [string]::Format($strings[$key], 'ARGUMENT')
            if ([regex]::Matches($formatted, 'ARGUMENT').Count -ne [regex]::Matches($english[$key], '\{0\}').Count) {
                throw "Mismatched format argument for '$key' in $project/$language."
            }
        }
    }

    $folders = @($root)
    if ($project -eq 'Charts') {
        $folders += "$root/Controls", "$root/Pages", "$root/Services", "$root/../dev", "$root/../dev/Pages"
    }
    $source = (Get-ChildItem -LiteralPath $folders -File -Include '*.cs','*.xaml' | Get-Content -Raw) -join "`n"
    foreach ($lookup in [regex]::Matches($source, '(?:Strings|Shared)\.(?:Get|Format|English)\(\s*["'']([^"'']+)')) {
        $key = $lookup.Groups[1].Value.Replace('/', '.')
        if (!$english.ContainsKey($key)) { throw "Missing resource '$key' in $project." }
    }
    if ($samples) {
        $assembly = (Get-ChildItem -LiteralPath $root -File -Filter '*.csproj').BaseName
        $prefix = "/$assembly/Resources/"
        $pages = if ($project -eq 'Charts') { "$root/Pages" } else { $root }
        foreach ($page in Get-ChildItem -LiteralPath $pages -Filter '*Page.xaml') {
            $markup = [xml](Get-Content -Raw -LiteralPath $page.FullName)
            $headers = $markup.SelectNodes("//*[local-name()='GalleryPageHeader' or local-name()='SamplePageHeader']")
            if ($headers.Count -ne 1) { throw "Expected a page header in $page." }
            $control = $headers[0].GetAttribute('StylingControl')
            if ($project -eq 'Charts' -and $control -and !$english.ContainsKey("StyleTry$control")) {
                throw "Missing styling instructions for $control."
            }
            foreach ($element in @($headers) + @($markup.SelectNodes("//*[local-name()='ExampleCard']"))) {
                $uid = $element.GetAttribute('x:Uid')
                if (!$uid.StartsWith($prefix, [StringComparison]::Ordinal)) { throw "Invalid resource path '$uid' in $page." }
                $key = $uid.Substring($prefix.Length)
                $properties = if ($element.LocalName -eq 'ExampleCard') { 'Header' } else { 'Title', 'Description', 'ApiNotes' }
                foreach ($property in $properties) {
                    if (!$english.ContainsKey("$key.$property")) { throw "Missing '$key.$property' for $page." }
                }
                if ($element.HasAttribute('Description')) { throw "Unlocalized description in $page." }
            }
        }
    } else {
        foreach ($uid in [regex]::Matches($source, 'x:Uid="([^"]+)"')) {
            $prefix = $uid.Groups[1].Value + '.'
            if (!($english.Keys -clike "$prefix*")) { throw "Missing resources for '$prefix' in $project." }
        }
    }
    if ($project -eq 'app') {
        foreach ($target in $languages) {
            $key = "Language_$target"
            $native = $catalogs[$target][$key]
            if (!$native -or $native.Contains(' - ')) { throw "Expected a native name for $target." }
            foreach ($language in $languages) {
                $label = $catalogs[$language][$key]
                if ($label -cne $native -and (!$label.EndsWith(" - $native", [StringComparison]::Ordinal) -or
                    $label -ceq "$native - $native")) {
                    throw "Invalid language name for $target in $language."
                }
            }
        }

        $catalog = Get-Content -Raw -LiteralPath "$root/GalleryCatalog.cs"
        $sections = [regex]::Matches($catalog, 'new\("(Section\w+)",')
        if (!$sections.Count) { throw 'No Gallery sections found.' }
        foreach ($section in $sections) {
            $key = $section.Groups[1].Value
            if (!$english.ContainsKey($key)) { throw "Missing section resource '$key'." }
            if (!(Test-Path -LiteralPath "$root/Assets/Icons/$key.svg" -PathType Leaf)) { throw "Missing section icon '$key'." }
        }

        # The catalog builds its lookup keys from the icon name or example key.
        $registrations = [regex]::Matches($catalog, 'new\(\s*(?:"[^"]+",\s*)?"(\w+)",\s*(typeof\(|\(\)\s*=>|"\\u)')
        if (!$registrations.Count) { throw 'No Gallery registrations found.' }
        foreach ($registration in $registrations) {
            $name = $registration.Groups[1].Value
            $kind = $registration.Groups[2].Value
            $suffixes = @('Title', 'Description')
            if (!$kind.StartsWith('()')) { $suffixes += 'SearchTerms' }
            if ($kind.StartsWith('"')) { $suffixes += 'ApiNotes' }
            foreach ($suffix in $suffixes) {
                if (!$english.ContainsKey("$name$suffix")) { throw "Missing catalog resource '$name$suffix'." }
            }
        }
        Write-Host "Checked $($registrations.Count) Gallery destinations and examples."
    }
    Write-Host "Checked $($english.Count) strings in $($languages.Count) languages in Gallery $project."
}
