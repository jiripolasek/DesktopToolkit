// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class MarkdownPadWindow
{
    private static readonly string[] MarkdownExtensions = [".md", ".markdown", ".mdown", ".mkd", ".txt"];
    private string? _filePath;
    private GitRepository? _repository;
    private TextFileFormat _format = TextFileFormat.Default;
    private bool _formatChanged;
    private string _savedText = string.Empty;
    private bool _closeConfirmed;
    private bool _busy;

    private nint WindowHandle => WindowNative.GetWindowHandle(this);

    private bool IsSourceMode => this.SourceEditor.Visibility == Visibility.Visible;

    private string CurrentText => this.IsSourceMode ? this.SourceEditor.Text.ReplaceLineEndings(this.DocumentNewline()) : this.Editor.Text;

    private bool IsDirty => this._formatChanged || !string.Equals(this.CurrentText, this._savedText, StringComparison.Ordinal);

    private string DocumentNewline()
    {
        return this._format.LineEnding switch
        {
            LineEnding.Lf => "\n",
            LineEnding.Cr => "\r",
            LineEnding.CrLf => "\r\n",
            _ => this.Editor.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n",
        };
    }

    private void LoadDocument(string? path, string text, TextFileFormat format)
    {
        if (this.IsSourceMode)
        {
            this.SetSourceMode(false, apply: false);
        }

        this._filePath = path;
        this._format = format;
        this._formatChanged = false;
        this.SetRepository(path);
        this.Editor.DocumentUri = path is null ? null : new Uri(path);
        this.Editor.LoadSource(text);
        this._savedText = this.Editor.Text;
        this.Notice.IsOpen = false;
        if (path is not null)
        {
            Settings.AddRecent(path);
            this.BuildRecentMenu();
        }

        this.UpdateFormatStatus();
        this.DocumentEdited();
        this.Editor.FocusDocument();
    }

    private void SetRepository(string? path)
    {
        this._repository = path is null ? null : GitRepository.Find(path);
        // GitHub resolves "/docs/x.png" from the repository root, so the editor needs the clone root.
        this._configuration.RepositoryRoot = this._repository is { } repo
            ? new Uri(repo.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
            : null;
    }

    private async Task OpenPathAsync(string path, bool confirm = true, string? fragment = null)
    {
        if (this._busy)
        {
            return;
        }

        var same = string.Equals(path, this._filePath, StringComparison.OrdinalIgnoreCase);
        if (!same)
        {
            if (confirm && !await this.ConfirmDiscardAsync())
            {
                return;
            }

            try
            {
                var (text, format) = TextFileFormat.Decode(await File.ReadAllBytesAsync(path));
                this.LoadDocument(path, text, format);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Settings.RecentFiles.Remove(path);
                Settings.Save();
                this.BuildRecentMenu();
                this.ShowNotice("Could not open " + Path.GetFileName(path), error.Message);
                return;
            }
        }

        if (fragment is { Length: > 1 })
        {
            this.Editor.NavigateToFragment(fragment);
        }
    }

    private async Task<bool> SaveAsync(bool pickLocation)
    {
        if (this._busy)
        {
            return false;
        }

        this._busy = true;
        try
        {
            var path = this._filePath;
            if (pickLocation || path is null)
            {
                var picker = new FileSavePicker
                {
                    SuggestedFileName = path is null ? "README" : Path.GetFileNameWithoutExtension(path), DefaultFileExtension = ".md",
                };
                picker.FileTypeChoices.Add("Markdown", [".md", ".markdown"]);
                picker.FileTypeChoices.Add("Text", [".txt"]);
                InitializeWithWindow.Initialize(picker, this.WindowHandle);
                if (await picker.PickSaveFileAsync() is not { } file)
                {
                    return false;
                }

                path = file.Path;
            }

            if (this.IsSourceMode)
            {
                this.ApplySource();
            }

            var text = this.Editor.Text;
            await File.WriteAllBytesAsync(path, this._format.Encode(text));
            if (!string.Equals(path, this._filePath, StringComparison.OrdinalIgnoreCase))
            {
                this._filePath = path;
                this.SetRepository(path);
                this.Editor.DocumentUri = new Uri(path);
            }

            this._savedText = text;
            this._formatChanged = false;
            Settings.AddRecent(path);
            this.BuildRecentMenu();
            this.UpdateFormatStatus();
            this.UpdateTitle();
            this.Notice.IsOpen = false;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            this.ShowNotice("Could not save the document", error.Message);
            return false;
        }
        finally
        {
            this._busy = false;
        }
    }

    /// <summary>Asks to save unsaved changes. Returns false when the user cancels.</summary>
    private async Task<bool> ConfirmDiscardAsync()
    {
        if (!this.IsDirty)
        {
            return true;
        }

        var name = this._filePath is null ? "Untitled" : Path.GetFileName(this._filePath);
        var dialog = new ContentDialog
        {
            XamlRoot = this.Root.XamlRoot,
            RequestedTheme = this.Root.ActualTheme,
            Title = AppName,
            Content = $"Do you want to save changes to {name}?",
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Don't save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary => await this.SaveAsync(false),
            ContentDialogResult.Secondary => true,
            _ => false,
        };
    }

    private async void WindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (this._closeConfirmed || !this.IsDirty)
        {
            Settings.Save();
            return;
        }

        args.Cancel = true;
        if (await this.ConfirmDiscardAsync())
        {
            this._closeConfirmed = true;
            this.Close();
        }
    }

    private void BuildRecentMenu()
    {
        this.RecentMenu.Items.Clear();
        foreach (var path in Settings.RecentFiles)
        {
            var item = new MenuFlyoutItem { Text = path };
            item.Click += (_, _) =>
            {
                this.CloseMenus();
                _ = this.OpenPathAsync(path);
            };
            this.RecentMenu.Items.Add(item);
        }

        this.RecentMenu.IsEnabled = this.RecentMenu.Items.Count > 0;
    }

    private async void NewClick(object sender, RoutedEventArgs args)
    {
        if (await this.ConfirmDiscardAsync())
        {
            this.LoadDocument(null, string.Empty, TextFileFormat.Default);
        }
    }

    private void NewWindowClick(object sender, RoutedEventArgs args)
    {
        new MarkdownPadWindow().Activate();
    }

    private async void OpenClick(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker();
        foreach (var extension in MarkdownExtensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, this.WindowHandle);
        if (await picker.PickSingleFileAsync() is { } file)
        {
            await this.OpenPathAsync(file.Path);
        }
    }

    private async void SaveClick(object sender, RoutedEventArgs args)
    {
        await this.SaveAsync(false);
    }

    private async void SaveAsClick(object sender, RoutedEventArgs args)
    {
        await this.SaveAsync(true);
    }

    private void RevealClick(object sender, RoutedEventArgs args)
    {
        if (this._filePath is { } path && File.Exists(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
    }

    private async void ExitClick(object sender, RoutedEventArgs args)
    {
        // Window.Close does not raise AppWindow.Closing, so confirm here.
        if (!await this.ConfirmDiscardAsync())
        {
            return;
        }

        this._closeConfirmed = true;
        this.Close();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void LineEndingClick(object sender, RoutedEventArgs args)
    {
        var ending = Enum.Parse<LineEnding>((string)((FrameworkElement)sender).Tag);
        if (ending == this._format.LineEnding)
        {
            return;
        }

        this._format = this._format with { LineEnding = ending };
        this._formatChanged = true;
        this.UpdateFormatStatus();
        this.UpdateTitle();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void EncodingClick(object sender, RoutedEventArgs args)
    {
        var encoding = Enum.Parse<TextEncodingKind>((string)((FrameworkElement)sender).Tag);
        if (encoding == this._format.Encoding)
        {
            return;
        }

        this._format = this._format with { Encoding = encoding };
        this._formatChanged = true;
        this.UpdateFormatStatus();
        this.UpdateTitle();
    }

    /// <summary>Opens links to other Markdown files of the clone in this window; other links use the default handling.</summary>
    private bool HandleLink(MarkdownResourceRequest request)
    {
        if (request.Address.StartsWith('#')
            || request.ResolvedUri is not { IsFile: true, IsUnc: false } uri
            || !MarkdownExtensions.Contains(Path.GetExtension(uri.LocalPath).ToLowerInvariant()))
        {
            return false;
        }

        if (!File.Exists(uri.LocalPath))
        {
            this.ShowNotice("Link target not found", uri.LocalPath, InfoBarSeverity.Warning);
            return true;
        }

        _ = this.OpenPathAsync(uri.LocalPath, fragment: uri.Fragment);
        return true;
    }

    /// <summary>Stores pasted or dropped images in an images folder beside the document and links them relatively.</summary>
    private async Task<MarkdownImageSource?> ImportImageAsync(MarkdownImageImportRequest request, CancellationToken token)
    {
        if (this._filePath is not { } documentPath)
        {
            this.ShowNotice(
                "Save the document first", "Images are stored in an images folder next to the document.", InfoBarSeverity.Informational);
            return null;
        }

        // Reference files that already live in the repository (or next to the document) instead of copying them.
        var directory = Path.GetDirectoryName(documentPath)!;
        if (request.SourceUri is { IsFile: true } source
            && Path.GetFullPath(source.LocalPath) is var existing
            && IsInside(existing, this._repository?.Root ?? directory))
        {
            var relative = Path.GetRelativePath(directory, existing).Replace('\\', '/');
            return new MarkdownImageSource(
                Uri.EscapeDataString(relative).Replace("%2F", "/", StringComparison.Ordinal),
                Path.GetFileNameWithoutExtension(request.FileName));
        }

        var extension = request.ContentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/gif" => ".gif",
            "image/svg+xml" => ".svg",
            "image/webp" => ".webp",
            "image/bmp" => ".bmp",
            _ => Path.GetExtension(request.FileName),
        };
        var stem = Path.GetFileNameWithoutExtension(request.FileName);
        stem = new string(stem.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()).Trim('-');
        if (stem.Length == 0)
        {
            stem = "image";
        }

        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(documentPath)!, "images"));
            var name = stem + extension;
            for (var i = 2; File.Exists(Path.Combine(folder.FullName, name)); i++)
            {
                name = $"{stem}-{i}{extension}";
            }

            await using (var output = File.Create(Path.Combine(folder.FullName, name)))
            {
                await request.Content.CopyToAsync(output, token);
            }

            return new MarkdownImageSource("images/" + name, Path.GetFileNameWithoutExtension(request.FileName));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            this.ShowNotice("Could not store the image", error.Message);
            return null;
        }
    }

    private static bool IsInside(string path, string root)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
