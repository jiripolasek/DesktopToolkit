// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using VirtualKey = Windows.System.VirtualKey;
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class MarkdownPadWindow : Window
{
    private const string AppName = "Markdown Pad";

    // About the text column of a GitHub README.
    private const double ReadingWidth = 880;
    private static readonly AppSettings Settings = AppSettings.Load();
    private readonly MarkdownConfiguration _configuration;
    private readonly DispatcherQueueTimer _idleTimer;
    private int _zoom = 100;
    private string? _lineStartsFor;
    private List<int> _lineStarts = [0];

    public MarkdownPadWindow(string? path = null, string? initialText = null)
    {
        this.InitializeComponent();
        this.MainMenu.Populate();
        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(this.AppTitleBar);
        // Work area is in physical pixels, so this sizing is DPI independent.
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(this.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary)
            .WorkArea;
        this.AppWindow.MoveAndResize(new(area.X + area.Width / 8, area.Y + area.Height / 10, area.Width * 3 / 4, area.Height * 4 / 5));

        this._configuration = new()
        {
            SvgRenderer = new SkiaSvgRenderer(),
            CodeHighlighter = new MermaidCodeHighlighter(new LexillaCodeHighlighter()),
            EmojiProvider = new GEmojiSharpProvider(),
            BlockExtensions = new[] { MermaidBlockExtension.Create() },
            HandleLink = this.HandleLink,
            ImportImageAsync = this.ImportImageAsync,
        };
        this.Editor.Configuration = this.Reader.Configuration = this._configuration;
        this.ParagraphStyles.Flyout = this.Editor.CreateParagraphStyleFlyout(includeLists: false);
        this.ListsButton.Flyout = this.Editor.CreateListStyleFlyout();

        this.Editor.FormattingChanged += (_, _) => this.UpdateCommands();
        this.Editor.SelectionChanged += (_, _) =>
        {
            this.UpdateStatus();
            this.HighlightOutline();
        };
        this.Editor.DocumentChanged += (_, _) => this.DocumentEdited();
        this.Editor.ViewportChanged += (_, _) => this.SyncPreview();
        this._idleTimer = this.DispatcherQueue.CreateTimer();
        this._idleTimer.Interval = TimeSpan.FromMilliseconds(250);
        this._idleTimer.IsRepeating = false;
        this._idleTimer.Tick += (_, _) => this.RefreshIdle();

        this.AppWindow.Closing += this.WindowClosing;
        this.Root.ActualThemeChanged += (_, _) => this.UpdateCaptionButtons();
        this.AddAccelerators();
        this.ConfigureShortcuts();
        this.ApplySettings();
        this.BuildRecentMenu();

        if (path is not null)
        {
            _ = this.OpenPathAsync(Path.GetFullPath(path), confirm: false);
        }
        else
        {
            this.LoadDocument(null, initialText ?? string.Empty, TextFileFormat.Default);
        }

        this.Root.Loaded += (_, _) => this.Editor.FocusDocument();
    }

    private void AddAccelerators()
    {
        Add(VirtualKey.N, VirtualKeyModifiers.Control, () => this.NewClick(this, new()));
        Add(VirtualKey.N, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => this.NewWindowClick(this, new()));
        Add(VirtualKey.O, VirtualKeyModifiers.Control, () => this.OpenClick(this, new()));
        Add(VirtualKey.S, VirtualKeyModifiers.Control, () => this.SaveClick(this, new()));
        Add(VirtualKey.S, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => this.SaveAsClick(this, new()));
        Add(VirtualKey.G, VirtualKeyModifiers.Control, () => this.GoToClick(this, new()));
        Add(VirtualKey.O, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, this.ShowJump);
        Add(VirtualKey.F, VirtualKeyModifiers.Control, () => this.FindClick(this, new()));
        Add(VirtualKey.H, VirtualKeyModifiers.Control, () => this.ReplaceClick(this, new()));
        Add(VirtualKey.L, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => this.SetOutline(!Settings.ShowOutline));
        Add(VirtualKey.I, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => this.ImageFileClick(this, new()));
        Add(VirtualKey.M, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => this.SetSourceMode(!this.IsSourceMode));
        Add(VirtualKey.Space, VirtualKeyModifiers.Control, () => this.ClearFormattingClick(this, new()));
        Add(VirtualKey.Add, VirtualKeyModifiers.Control, () => this.SetZoom(this._zoom + 10));
        Add((VirtualKey)187, VirtualKeyModifiers.Control, () => this.SetZoom(this._zoom + 10));
        Add(VirtualKey.Subtract, VirtualKeyModifiers.Control, () => this.SetZoom(this._zoom - 10));
        Add((VirtualKey)189, VirtualKeyModifiers.Control, () => this.SetZoom(this._zoom - 10));
        Add(VirtualKey.Number0, VirtualKeyModifiers.Control, () => this.SetZoom(100));
        Add(VirtualKey.NumberPad0, VirtualKeyModifiers.Control, () => this.SetZoom(100));

        void Add(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
        {
            var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
            accelerator.Invoked += (_, args) =>
            {
                args.Handled = true;
                action();
            };
            this.Root.KeyboardAccelerators.Add(accelerator);
        }
    }

    private void ApplySettings()
    {
        this.Root.RequestedTheme = Settings.Theme;
        this.ThemeSystem.IsChecked = Settings.Theme == ElementTheme.Default;
        this.ThemeLight.IsChecked = Settings.Theme == ElementTheme.Light;
        this.ThemeDark.IsChecked = Settings.Theme == ElementTheme.Dark;
        this._configuration.CodeFenceStyle = Settings.BacktickFences ? MarkdownCodeFenceStyle.Backtick : MarkdownCodeFenceStyle.Tilde;
        var font = new Microsoft.UI.Xaml.Media.FontFamily(Settings.FontFamily);
        this.Editor.FontFamily = this.Reader.FontFamily = font;
        this.ApplyLineSpacing();
        this.SetReadingWidth(Settings.LimitWidth);
        this.SetZoom(this._zoom);
        this.SetPreview(Settings.ShowPreview);
        this.SetOutline(Settings.ShowOutline);
        this.SyncToggle.IsChecked = Settings.SyncPreview;
        this.SetStatusBar(Settings.ShowStatusBar);
        this.UpdateCaptionButtons();
    }

    private void UpdateCaptionButtons()
    {
        var bar = this.AppWindow.TitleBar;
        var dark = this.Root.ActualTheme == ElementTheme.Dark;
        bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = Colors.Transparent;
        bar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        bar.ButtonHoverBackgroundColor
            = dark ? Windows.UI.Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0x18, 0, 0, 0);
        bar.ButtonHoverForegroundColor = bar.ButtonForegroundColor;
    }

    private void SetZoom(int zoom)
    {
        this._zoom = Math.Clamp(zoom, 50, 400);
        var size = Settings.FontSize * this._zoom / 100;
        this.Editor.FontSize = this.Reader.FontSize = size;
        this.SourceEditor.FontSize = Math.Max(10, size - 1);
        this.ZoomStatus.Text = this._zoom + "%";
        foreach (var item in new[] { this.Zoom50, this.Zoom75, this.Zoom100, this.Zoom125, this.Zoom150, this.Zoom200 })
        {
            item.IsChecked = (string)item.Tag == this._zoom.ToString();
        }
    }

    private void SetPreview(bool show)
    {
        Settings.ShowPreview = show;
        this.PreviewToggle.IsChecked = show;
        this.PreviewButton.IsChecked = show;
        this.PreviewPane.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        this.Editor.ShowCodePreviews = !show;
        this.DocumentArea.ColumnDefinitions[2].Width = show ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        if (show)
        {
            this.RefreshPreview();
        }
        else
        {
            this.Reader.ClearValue(MarkdownViewer.DocumentProperty);
        }
    }

    private void WidthToggleClick(object sender, RoutedEventArgs args)
    {
        this.SetReadingWidth(!Settings.LimitWidth);
    }

    private void SetReadingWidth(bool limit)
    {
        Settings.LimitWidth = limit;
        this.WidthToggle.IsChecked = limit;
        this.WidthToolButton.IsChecked = limit;
        // Rendered views only; the Markdown source keeps the full width.
        this.Editor.MaxContentWidth = this.Reader.MaxContentWidth = limit ? ReadingWidth : double.PositiveInfinity;
        this.WidthGlyph.Glyph = limit ? "\uE740" : "\uE73F";
        var tip = limit ? "Show full width" : "Limit text width";
        ToolTipService.SetToolTip(this.WidthButton, tip);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this.WidthButton, tip);
    }

    // Both views read the multiplier from the shared configuration theme.
    private void ApplyLineSpacing()
    {
        if (this._configuration.Theme?.TryGetValue("LineSpacingScale", out var current) == true
            && current is double value
            && value == Settings.LineSpacing)
        {
            return;
        }

        this._configuration.Theme = new ResourceDictionary { ["LineSpacingScale"] = Settings.LineSpacing };
    }

    private void SetStatusBar(bool show)
    {
        Settings.ShowStatusBar = show;
        this.StatusBarToggle.IsChecked = show;
        this.StatusBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DocumentEdited()
    {
        this.UpdateTitle();
        this.UpdateStatus();
        this.UpdateCommands();
        this._idleTimer.Stop();
        this._idleTimer.Start();
    }

    private void RefreshIdle()
    {
        this.RefreshPreview();
        this.RefreshOutline();
    }

    private void RefreshPreview()
    {
        if (this.PreviewPane.Visibility != Visibility.Visible)
        {
            return;
        }

        if (this.Reader.DocumentUri != this.Editor.DocumentUri)
        {
            this.Reader.ClearValue(MarkdownViewer.DocumentProperty);
            this.Reader.DocumentUri = this.Editor.DocumentUri;
        }

        this.Reader.Document = this.Editor.Document;
        this.QueuePreviewSync();
    }

    private void UpdateTitle()
    {
        var name = this._filePath is null ? "Untitled" : Path.GetFileName(this._filePath);
        var title = (this.IsDirty ? "*" : "") + name + (this._repository is { } repo ? " - " + repo.Name : "") + " - " + AppName;
        this.Title = this.TitleText.Text = title;
    }

    private void UpdateCommands()
    {
        var state = this.Editor.Formatting;
        var editable = !this.Editor.IsReadOnly && !this.IsSourceMode;
        this.ParagraphStyles.Content = state.ParagraphStyleName;
        this.ParagraphStyles.IsEnabled = editable && state.CanChangeParagraphStyle;
        this.ListsButton.IsEnabled = editable && state.CanChangeListStyle;
        this.UndoButton.IsEnabled = this.UndoItem.IsEnabled = this.IsSourceMode ? this.SourceEditor.CanUndo : state.CanUndo;
        this.RedoButton.IsEnabled = this.RedoItem.IsEnabled = this.IsSourceMode ? this.SourceEditor.CanRedo : state.CanRedo;
        Set(this.BoldButton, this.BoldItem, MarkdownTextFormat.Bold);
        Set(this.ItalicButton, this.ItalicItem, MarkdownTextFormat.Italic);
        Set(this.UnderlineButton, this.UnderlineItem, MarkdownTextFormat.Underline);
        Set(this.StrikeButton, this.StrikeItem, MarkdownTextFormat.Strikethrough);
        Set(this.CodeButton, this.CodeItem, MarkdownTextFormat.InlineCode);
        Set(null, this.SuperscriptItem, MarkdownTextFormat.Superscript);
        Set(null, this.SubscriptItem, MarkdownTextFormat.Subscript);
        this.ClearButton.IsEnabled = this.ClearFormattingItem.IsEnabled = editable && state.ActiveFormats != MarkdownTextFormat.None;
        this.ParagraphMenu.IsEnabled = editable && state.CanChangeParagraphStyle;
        this.AlignButton.IsEnabled = this.AlignMenu.IsEnabled = editable && this._configuration.CanAuthor(MarkdownFeatures.BlockAlignment);
        this.CalloutMenu.IsEnabled = editable && state.CanChangeAlertKind;
        this.LinkButton.IsEnabled = this.LinkItem.IsEnabled = editable;
        this.ImageButton.IsEnabled = this.ImageItem.IsEnabled = this.ImageFileItem.IsEnabled = editable;
        this.TableButton.IsEnabled = this.TableItem.IsEnabled = editable && this._configuration.CanAuthor(MarkdownFeatures.PipeTables);
        this.MermaidItem.IsEnabled = editable;
        this.FootnoteItem.IsEnabled = editable && state.CanInsertFootnote;
        this.DefinitionItem.IsEnabled = editable && this._configuration.CanAuthor(MarkdownFeatures.DefinitionLists);
        this.DisclosureItem.IsEnabled = editable && this._configuration.CanAuthor(MarkdownFeatures.Html);
        this.MetadataItem.IsEnabled = editable && this._configuration.CanAuthor(MarkdownFeatures.FrontMatter);
        this.ReplaceItem.IsEnabled = !this.Editor.IsReadOnly;

        void Set(Microsoft.UI.Xaml.Controls.Primitives.ToggleButton? button, ToggleMenuFlyoutItem item, MarkdownTextFormat format)
        {
            var active = state.ActiveFormats.HasFlag(format);
            var enabled = editable && state.AvailableFormats.HasFlag(format);
            item.IsChecked = active;
            item.IsEnabled = enabled;
            if (button is not null)
            {
                button.IsChecked = active;
                button.IsEnabled = enabled;
            }
        }
    }

    private void UpdateStatus()
    {
        string text;
        int active, anchor;
        if (this.IsSourceMode)
        {
            // TextBox uses a bare CR for every line break.
            text = this.SourceEditor.Text;
            active = this.SourceEditor.SelectionStart + this.SourceEditor.SelectionLength;
            anchor = this.SourceEditor.SelectionStart;
        }
        else
        {
            var selection = this.Editor.Selection;
            text = selection.Document.Text;
            active = selection.ActiveSourceOffset;
            anchor = selection.AnchorSourceOffset;
        }

        var line = this.LineOf(text, active);
        this.CaretStatus.Text = $"Ln {line + 1:N0}, Col {active - this._lineStarts[line] + 1:N0}";
        var selected = Math.Abs(active - anchor);
        this.CountStatus.Text = selected > 0 ? $"{selected:N0} of {text.Length:N0} characters" : $"{text.Length:N0} characters";
        var editable = !this.Editor.IsReadOnly;
        this.CutItem.IsEnabled = editable && selected > 0;
        this.CopyItem.IsEnabled = selected > 0;
        this.PasteItem.IsEnabled = this.PastePlainItem.IsEnabled = editable;
    }

    private int LineOf(string text, int offset)
    {
        if (!ReferenceEquals(text, this._lineStartsFor))
        {
            this._lineStartsFor = text;
            this._lineStarts = [0];
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                if (text[i] is '\r' or '\n')
                {
                    this._lineStarts.Add(i + 1);
                }
            }
        }

        var index = this._lineStarts.BinarySearch(Math.Clamp(offset, 0, text.Length));
        return index >= 0 ? index : ~index - 1;
    }

    private void UpdateFormatStatus()
    {
        this.LineEndingButton.Content = this._format.LineEndingLabel;
        this.EncodingButton.Content = this._format.EncodingLabel;
        this.CrLfItem.IsChecked = this._format.LineEnding == LineEnding.CrLf;
        this.LfItem.IsChecked = this._format.LineEnding == LineEnding.Lf;
        this.CrItem.IsChecked = this._format.LineEnding == LineEnding.Cr;
        this.MixedItem.IsChecked = this._format.LineEnding == LineEnding.Mixed;
        this.MixedItem.Visibility = this._format.LineEnding == LineEnding.Mixed ? Visibility.Visible : Visibility.Collapsed;
        this.Utf8Item.IsChecked = this._format.Encoding == TextEncodingKind.Utf8;
        this.Utf8BomItem.IsChecked = this._format.Encoding == TextEncodingKind.Utf8Bom;
        this.Utf16LeItem.IsChecked = this._format.Encoding == TextEncodingKind.Utf16LittleEndian;
        this.Utf16BeItem.IsChecked = this._format.Encoding == TextEncodingKind.Utf16BigEndian;
        this.Latin1Item.IsChecked = this._format.Encoding == TextEncodingKind.Latin1;
        if (this._repository is { } repo && this._filePath is not null)
        {
            var relative = Path.GetRelativePath(repo.Root, this._filePath).Replace('\\', '/');
            this.RepoStatus.Text = repo.Branch is null ? $"{repo.Name}: {relative}" : $"{repo.Name} ({repo.Branch}): {relative}";
            this.RevealItem.IsEnabled = true;
            ToolTipService.SetToolTip(this.RepoStatus, "Root-relative links resolve from " + repo.Root);
        }
        else
        {
            this.RepoStatus.Text = this._filePath ?? "";
            this.RevealItem.IsEnabled = this._filePath is not null;
            ToolTipService.SetToolTip(this.RepoStatus, null);
        }
    }

    // Menu items created in code do not dismiss their MenuBar flyout on their own.
    private void CloseMenus()
    {
        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(this.Root.XamlRoot))
        {
            popup.IsOpen = false;
        }
    }

    private void ShowNotice(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Error)
    {
        this.Notice.Title = title;
        this.Notice.Message = message;
        this.Notice.Severity = severity;
        this.Notice.IsOpen = true;
    }
}
