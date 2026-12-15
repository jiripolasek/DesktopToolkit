#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot/../..")

function Assert-ConsumerSetup($Metadata, $TestProject, $App) {
    $slug = $Metadata.ComponentSlug
    $id = '$(ControlPackageId)'
    $version = '$(ControlPackageVersion)'
    if ($slug -eq 'notifications') {
        $id = $Metadata.PackageId
        $version = '$(NotificationsVersion)'
    }
    $project = [xml](Get-Content -Raw -LiteralPath "$App/PackageConsumer.csproj")
    if (!$project.SelectSingleNode("//PackageReference[@Include='$id' and @Version='$version']")) {
        throw "$slug must reference package '$id' at '$version'."
    }
    if ($project.SelectSingleNode('//ProjectReference')) { throw "$slug must use the packed NuGet." }

    $tests = [xml](Get-Content -Raw -LiteralPath $TestProject)
    foreach ($link in $tests.SelectNodes('//Compile[@Link]')) {
        $name = Split-Path -Leaf $link.Include
        if (!(Test-Path -LiteralPath "$App/$name" -PathType Leaf)) {
            throw "$slug is missing linked test source '$name'."
        }
    }
}

function Assert-DialogsPackageSetup([string]$App) {
    $component = "$root/components/Dialogs"
    $metadata = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup
    & "$component/$($metadata.ComponentPackageCheck)" -SetupDirectory $App
    foreach ($file in 'App.xaml', 'App.xaml.cs', 'app.manifest', 'DialogsPackageConsumer.csproj') {
        if (!(Test-Path -LiteralPath "$App/$file" -PathType Leaf)) { throw "dialogs is missing '$file'." }
    }

    $project = [xml](Get-Content -Raw -LiteralPath "$App/DialogsPackageConsumer.csproj")
    $references = @($project.SelectNodes('//PackageReference') | Where-Object Include -like 'JPSoftworks.DesktopToolkit.*')
    if ($references.Count -ne 1 -or $references[0].Include -cne $metadata.PackageId -or
        $references[0].Version -cne '$(DialogsVersion)' -or $project.SelectSingleNode('//ProjectReference | //Compile[@Include]')) {
        throw 'dialogs must consume only the Dialogs package and get Core transitively.'
    }
    $library = [xml](Get-Content -Raw -LiteralPath "$component/src/$($metadata.PackageId).csproj")
    $assembly = $project.Project.PropertyGroup.AssemblyName
    if (!$assembly -or $assembly -in $library.SelectNodes('//InternalsVisibleTo').Include) {
        throw "dialogs must not grant internal access to '$assembly'."
    }
    if (Select-String -Quiet -LiteralPath "$App/App.xaml" -SimpleMatch 'JPSoftworks.DesktopToolkit') {
        throw 'dialogs must start without optional Toolkit dictionaries.'
    }
}

$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-consumers-')
try {
    foreach ($name in 'BreadcrumbsBar', 'Omnibox', 'Notifications') {
        $component = "$root/components/$name"
        $metadata = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup
        $testProject = "$component/$($metadata.ComponentTestProject)"
        $app = $folder.CreateSubdirectory($metadata.ComponentSlug).FullName
        $project = if ($name -eq 'Notifications') {
            "$component/tests/PackageConsumer/PackageConsumer.csproj"
        } else {
            "$root/shared/WinUI.Navigation/PackageConsumer/PackageConsumer.csproj"
        }
        & "$root/eng/Copy-ControlTestConsumer.ps1" -TestProject $testProject `
            -PackageProject $project -Destination $app
        Assert-ConsumerSetup $metadata $testProject $app
        if ($name -ne 'Notifications') { continue }

        # Reproduce #102 by leaving a linked test helper out of the standalone app.
        Move-Item -LiteralPath "$app/ControlTestHelpers.cs" -Destination $folder.FullName
        try {
            Assert-ConsumerSetup $metadata $testProject $app
            throw 'A missing Notifications helper passed.'
        } catch {
            if ($_.Exception.Message -cne "notifications is missing linked test source 'ControlTestHelpers.cs'.") { throw }
        }
    }
    Assert-DialogsPackageSetup $folder.CreateSubdirectory('dialogs').FullName
    Write-Host 'Passed control test and standalone Dialogs package setup.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
