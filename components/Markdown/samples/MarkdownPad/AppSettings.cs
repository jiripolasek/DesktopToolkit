// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

/// <summary>User preferences stored as simple key=value lines in local app data.</summary>
internal sealed class AppSettings
{
    private const int MaxRecent = 10;

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JPSoftworks", "MarkdownPad", "settings.txt");

    internal string FontFamily { get; set; } = "Segoe UI";

    internal double FontSize { get; set; } = 15;

    internal double LineSpacing { get; set; } = 1;

    internal bool LimitWidth { get; set; }

    internal ElementTheme Theme { get; set; } = ElementTheme.Default;

    internal bool ShowPreview { get; set; }

    internal bool ShowStatusBar { get; set; } = true;

    internal bool ShowOutline { get; set; }

    internal bool SyncPreview { get; set; } = true;

    internal bool BacktickFences { get; set; } = true;

    internal List<string> RecentFiles { get; } = [];

    internal static AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (!File.Exists(FilePath))
            {
                return settings;
            }

            foreach (var line in File.ReadAllLines(FilePath))
            {
                var split = line.IndexOf('=');
                if (split <= 0)
                {
                    continue;
                }

                var value = line[(split + 1)..];
                switch (line[..split])
                {
                    case "FontFamily" when value.Length > 0: settings.FontFamily = value; break;
                    case "FontSize"
                        when double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var size):
                        settings.FontSize = Math.Clamp(size, 8, 48); break;
                    case "LineSpacing"
                        when double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var spacing):
                        settings.LineSpacing = Math.Clamp(spacing, .8, 2.5); break;
                    case "LimitWidth": settings.LimitWidth = value == "1"; break;
                    case "Theme" when Enum.TryParse<ElementTheme>(value, out var theme): settings.Theme = theme; break;
                    case "ShowPreview": settings.ShowPreview = value == "1"; break;
                    case "ShowStatusBar": settings.ShowStatusBar = value == "1"; break;
                    case "ShowOutline": settings.ShowOutline = value == "1"; break;
                    case "SyncPreview": settings.SyncPreview = value == "1"; break;
                    case "BacktickFences": settings.BacktickFences = value == "1"; break;
                    case "Recent" when settings.RecentFiles.Count < MaxRecent: settings.RecentFiles.Add(value); break;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }

        return settings;
    }

    internal void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var lines = new List<string>
            {
                "FontFamily=" + this.FontFamily,
                "FontSize=" + this.FontSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "LineSpacing=" + this.LineSpacing.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "LimitWidth=" + (this.LimitWidth ? "1" : "0"),
                "Theme=" + this.Theme,
                "ShowPreview=" + (this.ShowPreview ? "1" : "0"),
                "ShowStatusBar=" + (this.ShowStatusBar ? "1" : "0"),
                "ShowOutline=" + (this.ShowOutline ? "1" : "0"),
                "SyncPreview=" + (this.SyncPreview ? "1" : "0"),
                "BacktickFences=" + (this.BacktickFences ? "1" : "0"),
            };
            lines.AddRange(this.RecentFiles.Select(path => "Recent=" + path));
            File.WriteAllLines(FilePath, lines);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    internal void AddRecent(string path)
    {
        this.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        this.RecentFiles.Insert(0, path);
        if (this.RecentFiles.Count > MaxRecent)
        {
            this.RecentFiles.RemoveRange(MaxRecent, this.RecentFiles.Count - MaxRecent);
        }

        this.Save();
    }
}
