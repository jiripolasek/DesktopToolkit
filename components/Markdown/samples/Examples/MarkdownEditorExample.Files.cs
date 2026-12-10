// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownEditorExample
{
    private bool _saving;
    private string _openedSource = Sample;
    private bool _openingDocument;

    internal MarkdownImageDraft Draft { get; private set; } = new();

    private void BindDraft()
    {
        this.Reader.ClearValue(MarkdownViewer.DocumentProperty);
        this.Editor.ResourceOwnerId = this.Reader.ResourceOwnerId = this.Draft.Id;
        this._configuration.ResourceTransfer = this.Draft.Transfer;
        this._configuration.OpenImageAsync = this.Draft.OpenAsync;
    }

    internal void ShowDocument(Uri uri, string source)
    {
        this.Draft.Discard();
        this.Draft = new();
        this.BindDraft();
        var directory = new FileInfo(uri.LocalPath).Directory;
        while (directory is not null
               && !Directory.Exists(Path.Combine(directory.FullName, ".git"))
               && !File.Exists(Path.Combine(directory.FullName, ".git")))
        {
            directory = directory.Parent;
        }

        this._configuration.RepositoryRoot = directory is null ? null : new Uri(directory.FullName + Path.DirectorySeparatorChar);
        this.Editor.DocumentUri = uri;
        ToolTipService.SetToolTip(this.FileStatus, uri.LocalPath);
        this._openedSource = source;
        this.Editor.LoadSource(source);
        this.UpdateFileStatus();
    }

    internal Task<int> SaveDocumentCopyAsync(StorageFile file, MarkdownDocumentSnapshot document)
    {
        return this.Draft.SaveAsync(file, document);
    }

    private void UpdateFileStatus()
    {
        var status = new List<string>();
        if (this.Editor.DocumentUri is { IsFile: true } uri)
        {
            var name = Path.GetFileName(uri.LocalPath);
            status.Add(this.Editor.Text == this._openedSource ? name : name + " (modified)");
        }

        if (this.Draft.Count > 0)
        {
            var active = this.Draft.ActiveCount(this.Editor.Document);
            status.Add(active == 1 ? "1 image to save" : $"{active} images to save");
            var size = this.Draft.ByteCount < 1024 * 1024
                ? $"{Math.Ceiling(this.Draft.ByteCount / 1024d):N0} KiB"
                : $"{this.Draft.ByteCount / (1024d * 1024):N1} MiB";
            status.Add($"{this.Draft.Count} in memory ({size})");
        }

        this.FileStatus.Text = string.Join("  /  ", status);
        this.FileStatus.Visibility = status.Count == 0 ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
    }

    private void OpenContents(object sender, object args)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        foreach (var heading in this.Editor.Document.Outline)
        {
            Add(heading, 0);
        }

        if (menu.Items.Count == 0)
        {
            menu.Items.Add(new MenuFlyoutItem { Text = "No headings", IsEnabled = false });
        }

        void Add(MarkdownHeading heading, int depth)
        {
            var item = new MenuFlyoutItem { Text = heading.Title };
            if (depth > 0)
            {
                item.Margin = new Microsoft.UI.Xaml.Thickness(12 * depth, 0, 0, 0);
            }

            item.Click += (_, _) =>
            {
                this.Editor.ScrollToHeading(heading);
                this.Editor.FocusDocument();
            };
            menu.Items.Add(item);
            foreach (var child in heading.Children)
            {
                Add(child, depth + 1);
            }
        }
    }

    private bool HandleDocumentLink(MarkdownResourceRequest request)
    {
        if (request.Address.StartsWith('#')
            || request.ResolvedUri is not { IsFile: true, IsUnc: false } uri
            || Path.GetExtension(uri.LocalPath).ToLowerInvariant() is not (".md" or ".markdown" or ".mdown"))
        {
            return false;
        }

        _ = this.OpenDocumentAsync(uri);
        return true;
    }

    private async Task OpenDocumentAsync(Uri uri, StorageFile? picked = null)
    {
        if (this._openingDocument)
        {
            return;
        }

        this._openingDocument = true;
        try
        {
            var path = uri.LocalPath;
            var previousUri = this.Editor.DocumentUri;
            if (picked is not null || !string.Equals(previousUri?.LocalPath, path, StringComparison.OrdinalIgnoreCase))
            {
                var current = this.Editor.Document;
                if (current.Text != this._openedSource)
                {
                    var dialog = new ContentDialog
                    {
                        XamlRoot = this.XamlRoot,
                        Title = "Open another document?",
                        Content = "Opening this file will discard your changes to the current document.",
                        PrimaryButtonText = "Open document",
                        CloseButtonText = "Keep editing",
                        DefaultButton = ContentDialogButton.Close
                    };
                    if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    {
                        return;
                    }
                }

                var source = picked is null ? await File.ReadAllTextAsync(path) : await FileIO.ReadTextAsync(picked);
                if (this.Editor.Document != current || this.Editor.DocumentUri != previousUri)
                {
                    return;
                }

                this.ShowDocument(new Uri(path), source);
            }

            if (uri.Fragment.Length > 1)
            {
                this.Editor.NavigateToFragment(uri.Fragment);
            }

            this.Editor.FocusDocument();
            this.FileError.IsOpen = false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            this.ShowFileError(error);
        }
        finally
        {
            this._openingDocument = false;
        }
    }

    private async Task<MarkdownImageSource?> ImportImage(MarkdownImageImportRequest request, CancellationToken token)
    {
        try
        {
            return await this.Draft.StageAsync(request, token);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            this.ShowFileError(error);
            return null;
        }
    }

    private void ShowFileError(Exception error)
    {
        this.FileError.Title = "Could not access the file";
        this.FileError.Message = error.Message;
        this.FileError.IsOpen = true;
    }
}
