// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
using Windows.Storage;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Gallery;

internal static class GalleryPreferences
{
    public static event Action<ElementTheme>? ThemeChanged;

    public static event Action? ContrastChanged;

    public static event Action? LanguageChanged;

    private const string ThemeKey = "GalleryTheme";

    public static readonly string[] Languages =
    [
        string.Empty, "en-US", "cs-CZ", "de-DE", "es-ES", "fr", "it-IT", "ja-JP", "ko-KR",
        "nl-NL", "pl-PL", "pt-BR", "pt-PT", "zh-CN", "zh-TW",
    ];

    private static readonly string SystemLanguage = CultureInfo.CurrentUICulture.Name;
    private static readonly IDictionary<string, object>? LocalSettings = OpenSettings();
    private static readonly IDictionary<string, object> Settings = LocalSettings ?? new Dictionary<string, object>();

    private static string PortableLanguagePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JPSoftworks", "DesktopToolkit.Gallery", "language.txt");

    public static string Language { get; private set; } = string.Empty;

    public static int LanguageIndex => Array.IndexOf(Languages, Language);

    public static bool HighContrast { get; private set; } = new AccessibilitySettings().HighContrast;

    public static ElementTheme Theme
    {
        get => Settings.TryGetValue(ThemeKey, out var value)
               && value is string name
               && Enum.TryParse(name, out ElementTheme theme)
               && Enum.IsDefined(theme)
            ? theme
            : ElementTheme.Default;
        set
        {
            Settings[ThemeKey] = value.ToString();
            ThemeChanged?.Invoke(value);
        }
    }

    public static void InitializeLanguage()
    {
        var saved = LocalSettings is not null ? Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride :
            File.Exists(PortableLanguagePath) ? File.ReadAllText(PortableLanguagePath).Trim() : string.Empty;
        var language = Array.Find(Languages, tag => string.Equals(tag, saved, StringComparison.OrdinalIgnoreCase));
        if (language is null && LocalSettings is not null)
        {
            // Windows can return normalized tags such as cs or zh-Hant-TW.
            language = Array.Find(
                Languages,
                tag => tag.Length > 0
                       && new Windows.Globalization.Language(tag).LanguageTag.Equals(saved, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(language) && LocalSettings is null)
        {
            ApplicationLanguages.PrimaryLanguageOverride = language;
        }

        Language = language ?? string.Empty;
    }

    public static void SetLanguage(string language)
    {
        // WinUI caches x:Uid lookups. Update MRT as well as the package preference.
        ApplicationLanguages.PrimaryLanguageOverride = language.Length == 0 ? SystemLanguage : language;
        if (LocalSettings is not null)
        {
            if (language.Length == 0)
            {
                Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
            }
        }
        else
        {
            try
            {
                var path = PortableLanguagePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, language);
            }
            catch
            {
                ApplicationLanguages.PrimaryLanguageOverride = Language.Length == 0 ? SystemLanguage : Language;
                throw;
            }
        }

        Language = language;
        GalleryCatalog.Refresh();
        ToolkitLocalization.InvalidateStringResources();
        LanguageChanged?.Invoke();
    }

    public static bool RefreshContrast()
    {
        var highContrast = new AccessibilitySettings().HighContrast;
        if (HighContrast == highContrast)
        {
            return false;
        }

        HighContrast = highContrast;
        ContrastChanged?.Invoke();
        return true;
    }

    private static IDictionary<string, object>? OpenSettings()
    {
        const int noPackage = unchecked((int)0x80073D54);
        try
        {
            return ApplicationData.Current.LocalSettings.Values;
        }
        catch (Exception exception) when (exception.HResult == noPackage)
        {
            return null;
        }
    }
}
