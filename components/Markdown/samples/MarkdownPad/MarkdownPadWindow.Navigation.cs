// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using WinRT.Interop;
using VirtualKey = Windows.System.VirtualKey;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class MarkdownPadWindow
{
    private readonly List<(MarkdownHeading Heading, int Depth)> _headings = [];
    private bool _previewSyncQueued;
    private TableSizePicker? _tablePicker;

    // Outline sidebar

    private void OutlineToggleClick(object sender, RoutedEventArgs args)
    {
        this.SetOutline(!Settings.ShowOutline);
    }

    private void SetOutline(bool show)
    {
        Settings.ShowOutline = show;
        this.OutlineToggle.IsChecked = show;
        this.OutlinePane.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            this.RefreshOutline();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void RefreshOutline()
    {
        this._headings.Clear();
        foreach (var heading in this.Editor.Document.Outline)
        {
            Collect(heading, 0);
        }

        if (this.OutlinePane.Visibility != Visibility.Visible)
        {
            return;
        }

        var titles = this._headings.Select(entry => entry.Heading.Title).ToList();
        var current = this.OutlineList.Items.OfType<ListViewItem>().Select(item => ((MarkdownHeading)item.Tag).Title).ToList();
        if (!titles.SequenceEqual(current))
        {
            this.OutlineList.Items.Clear();
            foreach (var (heading, depth) in this._headings)
            {
                this.OutlineList.Items.Add(CreateItem(heading, depth));
            }
        }
        else
        {
            // Same titles; refresh tags so offsets follow the latest snapshot.
            for (var i = 0; i < this._headings.Count; i++)
            {
                ((ListViewItem)this.OutlineList.Items[i]).Tag = this._headings[i].Heading;
            }
        }

        this.OutlineEmpty.Visibility = this._headings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        this.HighlightOutline();

        void Collect(MarkdownHeading heading, int depth)
        {
            this._headings.Add((heading, depth));
            foreach (var child in heading.Children)
            {
                Collect(child, depth + 1);
            }
        }
    }

    // Marks the section that contains the caret.
    private void HighlightOutline()
    {
        if (this.OutlinePane.Visibility != Visibility.Visible || this.OutlineList.Items.Count == 0)
        {
            return;
        }

        var caret = this.Editor.Selection.ActiveSourceOffset;
        var index = -1;
        for (var i = 0; i < this._headings.Count && this._headings[i].Heading.SourceStart <= caret; i++)
        {
            index = i;
        }

        if (this.OutlineList.SelectedIndex != index)
        {
            this.OutlineList.SelectedIndex = index;
        }

        if (index >= 0)
        {
            this.OutlineList.ScrollIntoView(this.OutlineList.Items[index]);
        }
    }

    private static ListViewItem CreateItem(MarkdownHeading heading, int depth)
    {
        return new()
        {
            Tag = heading,
            MinHeight = 32,
            Padding = new(12 + 24 * Math.Min(depth, 5), 0, 8, 0),
            Content = new TextBlock
            {
                Tag = heading,
                Text = heading.Title,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = depth == 0 ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
            },
        };
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void OutlineItemClick(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is FrameworkElement { Tag: MarkdownHeading heading })
        {
            this.JumpTo(heading, focusEditor: false);
        }
    }

    private void JumpTo(MarkdownHeading heading, bool focusEditor = true)
    {
        if (this.IsSourceMode)
        {
            this.SetSourceMode(false);
        }

        this.Editor.ScrollToHeading(heading);
        if (focusEditor)
        {
            this.Editor.FocusDocument();
        }
    }

    // Quick jump palette: a transient alternative to the sidebar.

    private void JumpClick(object sender, RoutedEventArgs args)
    {
        this.ShowJump();
    }

    private void ShowJump()
    {
        this.CloseMenus();
        this.RefreshOutline();
        if (this._headings.Count == 0)
        {
            this.ShowNotice("No headings", "Add a heading to navigate by sections.", InfoBarSeverity.Informational);
            return;
        }

        this.JumpPopup.XamlRoot = this.Root.XamlRoot;
        this.JumpCard.RequestedTheme = this.Root.ActualTheme;
        this.JumpCard.Width = Math.Min(480, Math.Max(240, this.DocumentArea.ActualWidth - 32));
        this.JumpPopup.HorizontalOffset = (this.DocumentArea.ActualWidth - this.JumpCard.Width) / 2;
        this.JumpQuery.Text = string.Empty;
        this.FilterJump();
        this.JumpPopup.IsOpen = true;
        this.JumpQuery.Focus(FocusState.Programmatic);
    }

    private void FilterJump()
    {
        var query = this.JumpQuery.Text.Trim();
        this.JumpList.Items.Clear();
        foreach (var (heading, depth) in this._headings)
        {
            if (query.Length == 0 || heading.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            {
                this.JumpList.Items.Add(CreateItem(heading, query.Length == 0 ? depth : 0));
            }
        }

        if (this.JumpList.Items.Count > 0)
        {
            this.JumpList.SelectedIndex = 0;
        }
    }

    private void JumpQueryChanged(object sender, TextChangedEventArgs args)
    {
        this.FilterJump();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void JumpKeyDown(object sender, KeyRoutedEventArgs args)
    {
        var count = this.JumpList.Items.Count;
        switch (args.Key)
        {
            case VirtualKey.Down when count > 0:
                this.JumpList.SelectedIndex = (this.JumpList.SelectedIndex + 1) % count;
                break;
            case VirtualKey.Up when count > 0:
                this.JumpList.SelectedIndex = (this.JumpList.SelectedIndex - 1 + count) % count;
                break;
            case VirtualKey.Enter:
                if (this.JumpList.SelectedItem is ListViewItem { Tag: MarkdownHeading heading })
                {
                    this.JumpPopup.IsOpen = false;
                    this.JumpTo(heading);
                }

                break;
            case VirtualKey.Escape:
                this.JumpPopup.IsOpen = false;
                this.Editor.FocusDocument();
                break;
            default: return;
        }

        if (this.JumpList.SelectedItem is { } selected)
        {
            this.JumpList.ScrollIntoView(selected);
        }

        args.Handled = true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void JumpItemClick(object sender, ItemClickEventArgs args)
    {
        if (args.ClickedItem is not FrameworkElement { Tag: MarkdownHeading heading })
        {
            return;
        }

        this.JumpPopup.IsOpen = false;
        this.JumpTo(heading);
    }

    private void JumpClosed(object? sender, object args)
    {
        this.JumpList.Items.Clear();
    }

    // Preview scroll sync

    private void SyncToggleClick(object sender, RoutedEventArgs args)
    {
        Settings.SyncPreview = this.SyncToggle.IsChecked;
        this.SyncPreview();
    }

    private void SyncPreview()
    {
        if (!Settings.SyncPreview || this.IsSourceMode || this.PreviewPane.Visibility != Visibility.Visible)
        {
            return;
        }

        this.Reader.ScrollToAnchor(this.Editor.ScrollAnchor);
    }

    // The viewer lays out a new document asynchronously, so sync after it renders.
    private void QueuePreviewSync()
    {
        if (this._previewSyncQueued)
        {
            return;
        }

        this._previewSyncQueued = true;
        this.DispatcherQueue.TryEnqueue(
            DispatcherQueuePriority.Low, () =>
            {
                this._previewSyncQueued = false;
                this.SyncPreview();
            });
    }

    // Insert: table and image

    private void TableFlyoutOpened(object? sender, object args)
    {
        if (this._tablePicker is null)
        {
            this._tablePicker = new TableSizePicker();
            this._tablePicker.Picked += (_, size) =>
            {
                this.TableFlyout.Hide();
                this.Editor.InsertTable(size.Columns, size.Rows);
            };
            this._tablePicker.CustomRequested += (_, _) =>
            {
                this.TableFlyout.Hide();
                this.TableDialogClick(this, new());
            };
            this.TableFlyout.Content = this._tablePicker;
        }

        this._tablePicker.RequestedTheme = this.Root.ActualTheme;
        var picker = this._tablePicker;
        // Focus after the flyout content is in the tree.
        this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, picker.Reset);
    }

    private async void TableDialogClick(object sender, RoutedEventArgs args)
    {
        NumberBox Box(string header, double value, double max)
        {
            return new()
            {
                Header = header,
                Value = value,
                Minimum = 1,
                Maximum = max,
                Width = 140,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            };
        }

        var columns = Box("Columns", 3, 64);
        var rows = Box("Rows (with header)", 3, 1000);
        var dialog = new ContentDialog
        {
            XamlRoot = this.Root.XamlRoot,
            RequestedTheme = this.Root.ActualTheme,
            Title = "Insert table",
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { columns, rows } },
            PrimaryButtonText = "Insert",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        columns.Loaded += (_, _) => columns.Focus(FocusState.Programmatic);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || double.IsNaN(columns.Value) || double.IsNaN(rows.Value))
        {
            return;
        }

        if (this.IsSourceMode)
        {
            this.SetSourceMode(false);
        }

        this.Editor.InsertTable((int)columns.Value, (int)rows.Value);
    }

    private async void ImageFileClick(object sender, RoutedEventArgs args)
    {
        this.CloseMenus();
        if (this.Editor.IsReadOnly)
        {
            return;
        }

        if (this._filePath is null)
        {
            this.ShowNotice(
                "Save the document first", "Images are referenced relative to the document, so it needs a location.",
                InfoBarSeverity.Informational);
            return;
        }

        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary, ViewMode = PickerViewMode.Thumbnail };
        foreach (var type in new[] { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp", ".bmp" })
        {
            picker.FileTypeFilter.Add(type);
        }

        InitializeWithWindow.Initialize(picker, this.WindowHandle);
        if (await picker.PickSingleFileAsync() is not { } file)
        {
            return;
        }

        if (this.IsSourceMode)
        {
            this.SetSourceMode(false);
        }

        if (!await this.Editor.InsertImageAsync(file))
        {
            this.ShowNotice("Image not inserted", file.Name + " could not be imported.");
        }
    }
}
