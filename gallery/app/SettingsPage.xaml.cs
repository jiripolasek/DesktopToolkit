// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel;

namespace JPSoftworks.DesktopToolkit.Gallery;

public sealed partial class SettingsPage : Page
{
    private static readonly ElementTheme[] Themes = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];
    private string? _exportedFile;

    private readonly GalleryDiagnostics _diagnostics;
    private readonly ILogger<SettingsPage> _logger;

    private Uri HomepageUri { get; } = new("https://desktoptoolkit.jiripolasek.com");

    private Uri AuthorUri { get; } = new("https://jiripolasek.com");

    private Uri RepositoryUri { get; } = new(GalleryCatalog.RepositoryUrl);

    private Uri NewIssueUri { get; } = new($"{GalleryCatalog.RepositoryUrl}/issues/new?template=bug_report.yml");

    private nint OwnerWindowHandle => Win32Interop.GetWindowFromWindowId(this.XamlRoot.ContentIslandEnvironment.AppWindowId);

    public SettingsPage()
    {
        var services = ((App)Application.Current).Services;
        this._diagnostics = services.GetRequiredService<GalleryDiagnostics>();
        this._logger = services.GetRequiredService<ILogger<SettingsPage>>();
        this.InitializeComponent();
        this.InitializeAbout();

        this.UpdatePickers();
    }

    private void UpdatePickers()
    {
        this.ThemePicker.SelectionChanged -= this.OnThemeChanged;
        this.ThemePicker.ItemsSource = new[]
        {
            GalleryCatalog.Strings.Get("SystemTheme"),
            GalleryCatalog.Strings.Get("LightTheme"),
            GalleryCatalog.Strings.Get("DarkTheme"),
        };
        this.ThemePicker.SelectedIndex = Array.IndexOf(Themes, GalleryPreferences.Theme);
        this.ThemePicker.SelectionChanged += this.OnThemeChanged;

        this.LanguagePicker.SelectionChanged -= this.OnLanguageChanged;
        this.LanguagePicker.ItemsSource = Array.ConvertAll(GalleryPreferences.Languages,
            tag => GalleryCatalog.Strings.Get(tag.Length == 0 ? "LanguageSystem" : "Language_" + tag));
        this.LanguagePicker.SelectedIndex = GalleryPreferences.LanguageIndex;
        this.LanguagePicker.SelectionChanged += this.OnLanguageChanged;
    }

    private void InitializeAbout()
    {
        const int noPackage = unchecked((int)0x80073D54);
        try
        {
            this.AboutExpander.Header = Package.Current.DisplayName;
        }
        catch (Exception exception) when (exception.HResult == noPackage)
        {
            this.AboutExpander.Header = "JPSoftworks Desktop Toolkit Gallery";
        }

        var assembly = typeof(SettingsPage).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+', 2)[0];
        this.AboutVersion.Text = GalleryCatalog.Strings.Format(
            "VersionLabel", version ?? assembly.GetName().Version?.ToString() ?? string.Empty);
    }

    private async void OnOpenLogFolder(object sender, RoutedEventArgs args)
    {
        try
        {
            await this._diagnostics.OpenLogFolderAsync(this.OwnerWindowHandle);
            this.LogFolderError.IsOpen = false;
            this._logger.LogInformation("Opened log folder");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException)
        {
            this.LogFolderError.IsOpen = true;
            this._logger.LogWarning(exception, "Could not open the log folder");
        }
    }

    private async void OnExportLogs(object sender, RoutedEventArgs args)
    {
        this.ExportLogsButton.IsEnabled = false;
        this.LogExportStatus.IsOpen = false;

        try
        {
            var destinationPath = await this._diagnostics.ExportLogsAsync(this.PickLogDestinationAsync);
            if (destinationPath is null)
            {
                return;
            }

            var fileName = Path.GetFileName(destinationPath);
            this.LogExportStatus.Severity = InfoBarSeverity.Success;
            this._exportedFile = fileName;
            this._logger.LogInformation("Exported error report {FileName}", fileName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException)
        {
            this.LogExportStatus.Severity = InfoBarSeverity.Warning;
            this._exportedFile = null;
            this.LogExportStatus.Message = exception.Message;
            this._logger.LogWarning(exception, "Could not export the error report");
        }
        finally
        {
            this.ExportLogsButton.IsEnabled = true;
        }

        this.UpdateExportStatus();
        this.LogExportStatus.IsOpen = true;
    }

    private void UpdateExportStatus()
    {
        if (this._exportedFile is { } fileName)
        {
            this.LogExportStatus.Title = GalleryCatalog.Strings.Get("ReportSaved");
            this.LogExportStatus.Message = GalleryCatalog.Strings.Format("ReportSavedMessage", fileName);
        }
        else
        {
            this.LogExportStatus.Title = GalleryCatalog.Strings.Get("ExportFailed");
        }
    }

    private async Task<string?> PickLogDestinationAsync()
    {
        if (this.XamlRoot is not { } xamlRoot)
        {
            return null;
        }

        var picker = new FileSavePicker(xamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.Desktop,
            DefaultFileExtension = ".zip",
            ShowOverwritePrompt = true,
            SuggestedFileName = string.Create(
                CultureInfo.InvariantCulture, $"Desktop-Toolkit-Gallery-Report-{DateTime.Now:yyyyMMdd-HHmmss}"),
        };
        picker.FileTypeChoices.Add(GalleryCatalog.Strings.Get("ZipArchive"), [".zip"]);

        var destination = await picker.PickSaveFileAsync();
        return destination?.Path;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.LanguagePicker.SelectedIndex < 0)
        {
            return;
        }

        var language = GalleryPreferences.Languages[this.LanguagePicker.SelectedIndex];
        if (language == GalleryPreferences.Language)
        {
            return;
        }

        try
        {
            GalleryPreferences.SetLanguage(language);
            this.LanguageError.IsOpen = false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException)
        {
            this.LanguagePicker.SelectedIndex = GalleryPreferences.LanguageIndex;
            this.LanguageError.Title = GalleryCatalog.Strings.Get("LanguageSaveFailed");
            this.LanguageError.IsOpen = true;
            this._logger.LogWarning(exception, "Could not save the Gallery language");
            return;
        }

        this.Bindings.Update();
        this.UpdatePickers();
        this.InitializeAbout();
        if (this.LogExportStatus.IsOpen)
        {
            this.UpdateExportStatus();
        }
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.ThemePicker.SelectedIndex >= 0)
        {
            GalleryPreferences.Theme = Themes[this.ThemePicker.SelectedIndex];
        }
    }
}
