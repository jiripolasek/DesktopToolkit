#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$check = Join-Path $PSScriptRoot '../Test-ComponentSources.ps1'
& $check -RequireBasicLanguages

$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-sources-')

function Assert-SourceFailure([string]$Message, [string]$Slug = 'sample', [switch]$RequireBasicLanguages) {
    try { & $check -SourceRoot $folder.FullName -Slug $Slug -RequireBasicLanguages:$RequireBasicLanguages } catch {
        if ($_.Exception.Message -like $Message) { return }
        throw
    }
    throw "Expected an error matching $Message."
}

try {
    $src = $folder.CreateSubdirectory('components/Sample/src').FullName
    $project = Join-Path $src 'Sample.csproj'
    $index = Join-Path $folder.FullName 'README.md'
    $readme = Join-Path $src 'PACKAGE.md'
    @'
<Project><PropertyGroup>
  <PackageId>Sample</PackageId><Version>1.0.0</Version>
  <ComponentSlug>sample</ComponentSlug><ComponentStage>preview</ComponentStage>
  <Title>Sample</Title><Description>Sample package</Description>
</PropertyGroup></Project>
'@ | Set-Content -LiteralPath (Join-Path $src '../component.props')
    Set-Content -LiteralPath $project -Value '<Project />'
    Set-Content -LiteralPath (Join-Path $src 'README.md') -Value 'Guide'
    Set-Content -LiteralPath $index -Value '[Guide](components/Sample/src/README.md)'
    Assert-SourceFailure 'Unknown component*' 'missing'
    Assert-SourceFailure 'Missing or empty *PACKAGE.md*'
    $install = 'dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown'
    $guide = Join-Path $src 'README.md'
    Set-Content -LiteralPath $readme -Value "$install --prerelease"
    Set-Content -LiteralPath $guide -Value "$install --version 0.1.0-preview.4"
    Assert-SourceFailure 'Use --prerelease *components/Sample/src/README.md*'
    Set-Content -LiteralPath $guide -Value 'dotnet add package JPSoftworks.DesktopToolkit.Controls.Dialogs --version $dialogs.version'
    Add-Content -LiteralPath $guide -Value 'dotnet add package External.Package --version 1.0.0'
    Set-Content -LiteralPath $readme -Value 'dotnet package add JPSoftworks.DesktopToolkit.Controls'
    Assert-SourceFailure 'Use --prerelease *components/Sample/src/PACKAGE.md*'
    Set-Content -LiteralPath $readme -Value "$install --prerelease"
    Add-Content -LiteralPath $index -Value "$install --prerelease --version 0.1.0-preview.4"
    Assert-SourceFailure 'Use --prerelease *in README.md*'
    Set-Content -LiteralPath $index -Value '[Guide](components/Sample/src/README.md)'
    & $check -SourceRoot $folder.FullName

    $name = 'JPSoftworks.DesktopToolkit.Sample.resw'
    $english = Join-Path $folder.CreateSubdirectory('components/Sample/src/Strings/en-US').FullName $name
    $translated = Join-Path $folder.CreateSubdirectory('components/Sample/src/Strings/fr-FR').FullName $name
    $label = '<data name="Label"><value>Label</value></data>'
    Set-Content -LiteralPath $translated -Value '<root><data name="Label"><value>Nom</value></data></root>'
    Assert-SourceFailure 'Missing shared localization import*'
    Set-Content -LiteralPath $project -Value '<Project><Import Project="JPSoftworks.DesktopToolkit.WinUI.Localization.projitems" /></Project>'
    Assert-SourceFailure 'Expected one English Toolkit catalog*'
    Set-Content -LiteralPath $english -Value "<root>$label$label</root>"
    Assert-SourceFailure 'Link *resw from the root README.md.'
    Add-Content -LiteralPath $index -Value "[English](components/Sample/src/Strings/en-US/$name)"
    Assert-SourceFailure 'Duplicate resource*'
    Set-Content -LiteralPath $english -Value '<root><data name="Label"><value> </value></data></root>'
    Assert-SourceFailure 'Blank English resource*'
    Set-Content -LiteralPath $english -Value '<root><data name="label"><value>Label</value></data></root>'
    Assert-SourceFailure "Resource 'Label' * is missing from *"
    Set-Content -LiteralPath $english -Value ('<root>' + $label + '<data name="Help"><value>Help</value></data></root>')
    & $check -SourceRoot $folder.FullName -Slug sample
    Assert-SourceFailure 'Missing cs-CZ catalog*' -RequireBasicLanguages
    Set-Content -LiteralPath $translated -Value '<root><data name="Label"><value> </value></data></root>'
    Assert-SourceFailure 'Blank translated resource*'
    $count = '<data name="Count"><value>{0:N0} of {1:N0}</value></data>'
    Set-Content -LiteralPath $english -Value "<root>$label$count</root>"
    foreach ($bad in '{0:N0}', '{0} sur {1:N0}', '{0:N0} sur {0:N0}', '{{0:N0}} sur {1:N0}') {
        Set-Content -LiteralPath $translated -Value ('<root>' + $count.Replace('{0:N0} of {1:N0}', $bad) + '</root>')
        Assert-SourceFailure 'Mismatched format arguments*'
    }
    Set-Content -LiteralPath $translated -Value "<root>$($count.Replace(' of ', ' } '))</root>"
    Assert-SourceFailure 'Invalid format*'
    $reordered = $count.Replace('{0:N0} of {1:N0}', '{1:N0} / {0:N0}')
    Set-Content -LiteralPath $translated -Value "<root>$reordered</root>"
    foreach ($locale in 'cs-CZ', 'de-DE', 'es-ES', 'fr', 'it-IT', 'ja-JP', 'ko-KR', 'nl-NL', 'pl-PL', 'pt-BR', 'pt-PT', 'zh-CN', 'zh-TW') {
        $path = Join-Path $folder.CreateSubdirectory("components/Sample/src/Strings/$locale").FullName $name
        Set-Content -LiteralPath $path -Value "<root>$label$reordered</root>"
    }
    & $check -SourceRoot $folder.FullName -RequireBasicLanguages
    Set-Content -LiteralPath $path -Value "<root>$label</root>"
    Assert-SourceFailure "Missing resource 'Count'*" -RequireBasicLanguages
    Write-Host 'Passed guide, preview install, format, partial translation and basic language checks.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
