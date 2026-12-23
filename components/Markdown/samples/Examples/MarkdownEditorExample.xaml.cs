// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownEditorExample : Page
{
    private const string Sample = """
                                  # Field guide

                                  A **red squirrel** (*Sciurus vulgaris*) sat on a stump beside the path.

                                  We paused on our [survey route](#survey-route) to watch it turn a hazelnut between its paws.

                                  <img src="ms-appx:///Assets/Markdown/RedSquirrel.jpg" width="320" alt="A tuft-eared red squirrel eating a hazelnut on a tree stump">

                                  *Photo by [Peter Trimming](https://commons.wikimedia.org/wiki/File:Squirrel_posing.jpg), [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/).*

                                  Read the [field notes](https://github.com/jiripolasek/DesktopToolkit) before the next survey. Mark an observation with <img src="ms-appx:///Assets/StoreLogo.png" alt="Toolkit logo" title="Field survey toolkit" width="16"> when its `count` is **confirmed**.

                                  | Location | Observation |
                                  | :--- | :--- |
                                  | South wall | The **first flowers** are open. Compare the [previous count](https://github.com/jiripolasek/DesktopToolkit) before recording another visit. |
                                  | North hedge | Still in shade.<br />Check again at midday. |
                                  | Orchard | <ul><li>Count the **open** flowers.</li><li>Record the first buds.</li></ul> |

                                  ## Next visit

                                  - [x] Photograph the south wall.
                                  - [ ] Count the flowers at the north hedge.[^count]

                                  > [!TIP]
                                  > Stand in the same place each time.

                                  ### Survey route

                                  ~~~mermaid
                                  flowchart LR
                                      accTitle: Survey route
                                      Wall[South wall] --> Hedge[North hedge] --> Orchard
                                  ~~~

                                  <ol start="3">
                                  <li>Inspect the <strong>south wall</strong>.
                                    <ul><li>Count open flowers.</li><li>Photograph the first cluster.</li></ul>
                                  </li>
                                  <li value="8">Record the field notes.</li>
                                  </ol>

                                  ### Field glossary

                                  <dl>
                                  <dt>Transect</dt>
                                  <dd>A fixed route walked on each visit so the counts can be compared.</dd>
                                  <dt>Quadrat</dt>
                                  <dd>A small marked plot used to count <em>every</em> plant in one area.</dd>
                                  </dl>

                                  ### Field notation

                                  Water is H<sub>2</sub>O. Plot area is recorded in m<sup>2</sup>.
                                  Use x<sub>min</sub> and x<sup>n+1</sup> in calculations. <ins>Record the units</ins>.

                                  ~~~csharp
                                  // Count only flowers that have opened.
                                  return observations.Count(flower => flower.IsOpen);
                                  ~~~

                                  [^count]: Count only flowers that have opened fully.
                                  """;

    private readonly FluentMarkdownResources _fluent = new();

    private readonly MarkdownConfiguration _configuration = new()
    {
        SvgRenderer = new SkiaSvgRenderer(),
        CodeHighlighter = new MermaidCodeHighlighter(new LexillaCodeHighlighter()),
        EmojiProvider = new GEmojiSharpProvider(),
        BlockExtensions = new[] { MarkdownSamplePreview.Mermaid },
    };

    private MarkdownDraftSource? _sourceView;

    private nint WindowHandle => Win32Interop.GetWindowFromWindowId(this.XamlRoot.ContentIslandEnvironment.AppWindowId);

    public MarkdownEditorExample()
    {
        this.InitializeComponent();
        this._configuration.Theme = this._fluent;
        this._configuration.HandleLink = this.HandleDocumentLink;
        this._configuration.ImportImageAsync = this.ImportImage;
        this.BindDraft();
        this.Reader.Configuration = this.Editor.Configuration = this._configuration;
        MarkdownSamplePreview.Connect(this.Editor, this.Preview, this.Reader);
        this.Preview.Expanding += (_, _) => this.PlacePreview(true);
        this.Preview.Collapsed += (_, _) => this.PlacePreview(false);
        this.FileLayout.SizeChanged += (_, _) => this.PlacePreview(this.Preview.IsExpanded);
        this.ParagraphStyles.Flyout = this.Editor.CreateParagraphStyleFlyout(includeLists: false);
        this.ListsButton.Flyout = this.Editor.CreateListStyleFlyout();
        this.Editor.FormattingChanged += (_, _) => this.UpdateToolbar();
        this.Editor.DocumentChanged += (_, _) => this.UpdateFileStatus();
        this.Editor.Text = Sample;
        this.UpdateToolbar();
    }

    private void PlacePreview(bool expanded)
    {
        var besideEditor = expanded && this.FileLayout.ActualWidth >= 900;
        if (besideEditor == (Grid.GetColumn(this.Preview) == 1))
        {
            return;
        }

        this.FileLayout.ColumnDefinitions[1].Width = besideEditor ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(this.Preview, besideEditor ? 2 : 3);
        Grid.SetColumn(this.Preview, besideEditor ? 1 : 0);
        this.Preview.Margin = besideEditor ? new Thickness(10, 0, 0, 0) : new Thickness(0, 10, 0, 0);
        this.Reader.MaxHeight = besideEditor ? 420 : 320;
    }

    private void InsertFootnote(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertFootnote();
    }

    private void InsertMermaid(object sender, RoutedEventArgs args)
    {
        this.Editor.TryInsertBlock("mermaid");
    }

    private async void InsertMetadata(object sender, RoutedEventArgs args)
    {
        if (this.Editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.FrontMatter))
        {
            await this.Editor.EditFrontMatterAsync();
        }
        else
        {
            this.Editor.InsertFrontMatter();
        }
    }

    private void ToggleMetadata(object sender, RoutedEventArgs args)
    {
        if (((AppBarToggleButton)sender).IsChecked == true)
        {
            this._configuration.FrontMatterVisibility |= MarkdownFrontMatterVisibility.Editor;
        }
        else
        {
            this._configuration.FrontMatterVisibility &= ~MarkdownFrontMatterVisibility.Editor;
        }
    }

    private void InsertDisclosure(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertCollapsibleSection();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private void ChangeTheme(object sender, RoutedEventArgs args)
    {
        this.Reader.RenderResources = this.Editor.RenderResources = ((AppBarToggleButton)sender).IsChecked == true
            ? (ResourceDictionary)this.Resources["JournalMarkdownTheme"]
            : null;
    }

    private void DefinitionListsChanged(object sender, RoutedEventArgs args)
    {
        var enabled = ((ToggleSwitch)sender).IsOn;
        this.SetFeature(MarkdownFeatures.DefinitionLists, enabled, enabled);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void EditorStyleChanged(object sender, SelectionChangedEventArgs args)
    {
        if (((ComboBox)sender).SelectedItem is not ComboBoxItem { Tag: Style style } item)
        {
            return;
        }

        this.Editor.Style = style;
        if (item == this.GitHubStyle)
        {
            this._configuration.Theme = null;
            this.Reader.ClearValue(StyleProperty);
            this.Editor.SetBinding(
                BackgroundProperty, new Binding { Source = this.Reader, Path = new PropertyPath(nameof(MarkdownViewer.Background)) });
        }
        else
        {
            this.Editor.ClearValue(BackgroundProperty);
            this.Reader.Style = (Style)this.Resources["FluentPreviewStyle"];
            this._configuration.Theme = this._fluent;
        }
    }

    private void CodeFenceStyleChanged(object sender, SelectionChangedEventArgs args)
    {
        this._configuration.CodeFenceStyle
            = ((ComboBox)sender).SelectedIndex == 1 ? MarkdownCodeFenceStyle.Backtick : MarkdownCodeFenceStyle.Tilde;
    }

    private void FootnotesChanged(object sender, SelectionChangedEventArgs args)
    {
        var choice = ((ComboBox)sender).SelectedIndex;
        this.SetFeature(MarkdownFeatures.Footnotes, choice is 0 or 1, choice == 0);
    }

    private void PipeCellBlocksChanged(object sender, SelectionChangedEventArgs args)
    {
        var choice = ((ComboBox)sender).SelectedIndex;
        this.SetFeature(MarkdownFeatures.HtmlBlocksInPipeTableCells, choice is 0 or 1, choice == 0);
    }

    private void AlignmentChanged(object sender, SelectionChangedEventArgs args)
    {
        var choice = ((ComboBox)sender).SelectedIndex;
        this.SetFeature(MarkdownFeatures.BlockAlignment, choice is 0 or 1, choice == 0);
    }

    private void SetFeature(MarkdownFeatures feature, bool read, bool write)
    {
        this._configuration.ReadFeatures = read ? this._configuration.ReadFeatures | feature : this._configuration.ReadFeatures & ~feature;
        this._configuration.WriteFeatures
            = write ? this._configuration.WriteFeatures | feature : this._configuration.WriteFeatures & ~feature;
        this.UpdateToolbar();
    }

    private void OpenFind(object sender, RoutedEventArgs args)
    {
        this.Editor.ShowFindBar();
    }

    private void OpenReplace(object sender, RoutedEventArgs args)
    {
        this.Editor.ShowFindBar(replace: true);
    }

    private void UpdateToolbar()
    {
        if (this.Editor is null)
        {
            return;
        }

        var state = this.Editor.Formatting;
        AutomationProperties.SetName(this.ParagraphStyles, "Paragraph style, " + state.ParagraphStyleName);
        this.ParagraphStyles.IsEnabled = state.CanChangeParagraphStyle;
        this.ListsButton.IsEnabled = state.CanChangeListStyle;
        SetButton(this.BoldButton, MarkdownTextFormat.Bold);
        SetButton(this.ItalicButton, MarkdownTextFormat.Italic);
        SetButton(this.UnderlineButton, MarkdownTextFormat.Underline);
        SetButton(this.InlineCodeButton, MarkdownTextFormat.InlineCode);
        const MarkdownTextFormat more = MarkdownTextFormat.Strikethrough | MarkdownTextFormat.Superscript | MarkdownTextFormat.Subscript;
        this.TextFormats.IsEnabled = (state.AvailableFormats & more) != 0;
        this.InsertButton.IsEnabled = !this.Editor.IsReadOnly;
        this.MetadataVisibilityButton.IsChecked = this._configuration.FrontMatterVisibility.HasFlag(MarkdownFrontMatterVisibility.Editor);
        this.UndoButton.IsEnabled = state.CanUndo;
        this.RedoButton.IsEnabled = state.CanRedo;

        void SetButton(AppBarToggleButton button, MarkdownTextFormat format)
        {
            button.IsChecked = state.ActiveFormats.HasFlag(format);
            button.IsEnabled = state.AvailableFormats.HasFlag(format);
        }
    }

    private void OpenTextFormats(object sender, object args)
    {
        var menu = (MenuFlyout)sender;
        var state = this.Editor.Formatting;
        menu.Items.Clear();
        Add("Strikethrough", MarkdownTextFormat.Strikethrough, this.Strike);
        Add("Superscript", MarkdownTextFormat.Superscript, this.Superscript);
        Add("Subscript", MarkdownTextFormat.Subscript, this.Subscript);

        void Add(string label, MarkdownTextFormat format, RoutedEventHandler click)
        {
            var item = new ToggleMenuFlyoutItem
            {
                Text = label, IsChecked = state.ActiveFormats.HasFlag(format), IsEnabled = state.AvailableFormats.HasFlag(format),
            };
            item.Click += click;
            menu.Items.Add(item);
        }
    }

    private void OpenInsert(object sender, object args)
    {
        var menu = (MenuFlyout)sender;
        menu.Items.Clear();
        var link = Add("Link", this.Link);
        link.Icon = new SymbolIcon(Symbol.Link);
        link.KeyboardAcceleratorTextOverride = "Ctrl+K";
        Add("Image", this.Image).Icon = new SymbolIcon(Symbol.Pictures);
        var table = Add("Table", this.Table);
        table.Icon = new FontIcon { Glyph = "\uF0E2" };
        table.IsEnabled = this._configuration.CanAuthor(MarkdownFeatures.PipeTables);
        AutomationProperties.SetAutomationId(Add("Mermaid diagram", this.InsertMermaid), "InsertMermaid");
        var footnote = Add("Footnote", this.InsertFootnote);
        AutomationProperties.SetAutomationId(footnote, "InsertFootnote");
        footnote.IsEnabled = this.Editor.Formatting.CanInsertFootnote;
        if (this._configuration.FrontMatterVisibility.HasFlag(MarkdownFrontMatterVisibility.Editor))
        {
            Add("Document metadata", this.InsertMetadata).IsEnabled = this._configuration.CanAuthor(MarkdownFeatures.FrontMatter);
        }

        Add("Collapsible section", this.InsertDisclosure).IsEnabled = this._configuration.CanAuthor(MarkdownFeatures.Html);

        MenuFlyoutItem Add(string label, RoutedEventHandler click)
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += click;
            menu.Items.Add(item);
            return item;
        }
    }

    private async void OpenReadme(object sender, RoutedEventArgs args)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".md");
        picker.FileTypeFilter.Add(".markdown");
        picker.FileTypeFilter.Add(".mdown");
        InitializeWithWindow.Initialize(picker, this.WindowHandle);
        try
        {
            if (await picker.PickSingleFileAsync() is not { } file)
            {
                return;
            }

            await this.OpenDocumentAsync(new Uri(file.Path), file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            this.ShowFileError(error);
        }
    }

    private async void SaveCopy(object sender, RoutedEventArgs args)
    {
        if (this._saving)
        {
            return;
        }

        var draft = this.Draft;
        var document = this.Editor.Document;
        this._saving = true;
        try
        {
            var fileName = this.Editor.DocumentUri is { IsFile: true } uri ? uri.LocalPath : "README.md";
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (extension is not (".md" or ".markdown" or ".mdown"))
            {
                extension = ".md";
            }

            var picker = new FileSavePicker
            {
                SuggestedFileName = Path.GetFileNameWithoutExtension(fileName), DefaultFileExtension = extension
            };
            picker.FileTypeChoices.Add("Markdown", new List<string> { extension });
            InitializeWithWindow.Initialize(picker, this.WindowHandle);
            if (await picker.PickSaveFileAsync() is not { } file || draft != this.Draft)
            {
                return;
            }

            var count = await draft.SaveAsync(file, document);
            if (draft != this.Draft)
            {
                return;
            }

            this.FileError.IsOpen = false;
            this.UpdateFileStatus();
            var suffix = count == 0 ? "" : count == 1 ? " with 1 image in assets" : $" with {count} images in assets";
            this.FileStatus.Text = $"Saved {file.Name}{suffix}" + (this.Editor.Document == document ? "" : " (newer edits remain)");
            this.FileStatus.Visibility = Visibility.Visible;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                          or System.Runtime.InteropServices.COMException)
        {
            this.ShowFileError(error);
        }
        finally
        {
            this._saving = false;
        }
    }

    private void EditSource(object sender, RoutedEventArgs args)
    {
        this.FindName(nameof(this.SourceEditor));
        this.FindName(nameof(this.SourceTools));
        this.UpdateSourceCommands();
        var view = new MarkdownDraftSource(this.Draft, this.Editor.Document, this.Editor.Selection.ActiveSourceOffset);
        this._sourceView = view;
        this.SourceEditor.Text = view.Text.ReplaceLineEndings("\r");
        this.Editor.Visibility = this.Tools.Visibility = Visibility.Collapsed;
        this.SourceEditor.Visibility = this.SourceTools.Visibility = Visibility.Visible;
        this.SourceEditor.Focus(FocusState.Programmatic);
        this.SourceEditor.Select(view.Text[..view.Caret].ReplaceLineEndings("\r").Length, 0);
    }

    private void ApplySource(object sender, RoutedEventArgs args)
    {
        if (this.Editor.IsReadOnly || this._sourceView is not { } view)
        {
            return;
        }

        if (this.Editor.Document != view.Document)
        {
            this.FileError.Title = "The formatted document changed while the source was open.";
            this.FileError.Message = "Copy your source edits before returning to the document.";
            this.FileError.IsOpen = true;
            return;
        }

        var original = view.Text.ReplaceLineEndings("\n");
        var edited = this.SourceEditor.Text.ReplaceLineEndings("\n");
        var prefix = original.AsSpan().CommonPrefixLength(edited);
        var suffix = 0;
        while (suffix < Math.Min(original.Length, edited.Length) - prefix && original[^(suffix + 1)] == edited[^(suffix + 1)])
        {
            suffix++;
        }

        var firstBreak = view.Text.AsSpan().IndexOfAny('\r', '\n');
        var newline = firstBreak < 0 ? "\n" : view.Text.AsSpan(firstBreak).StartsWith("\r\n") ? "\r\n" : view.Text[firstBreak].ToString();
        var next = view.Text[..RawOffset(view.Text, prefix)]
                   + edited[prefix..(edited.Length - suffix)].ReplaceLineEndings(newline)
                   + view.Text[RawOffset(view.Text, original.Length - suffix)..];
        var caret = RawOffset(next, this.SourceEditor.SelectionStart);
        if (!view.RestoreBindings(this._configuration, ref next, ref caret))
        {
            this.FileError.Title = "Could not match the attached images";
            this.FileError.Message = "Check the Markdown for incomplete image references, then apply your changes again.";
            this.FileError.IsOpen = true;
            return;
        }

        this.Editor.ReplaceSource(next);
        this.CloseSource(sender, args);
        this.Editor.SetCaretFromSourceOffset(caret);
    }

    private static int RawOffset(string text, int normalized)
    {
        var i = 0;
        while (i < text.Length && normalized-- > 0)
        {
            i += text.AsSpan(i).StartsWith("\r\n") ? 2 : 1;
        }

        return i;
    }

    private void CloseSource(object sender, RoutedEventArgs args)
    {
        this._sourceView = null;
        this.SourceEditor.Visibility = this.SourceTools.Visibility = Visibility.Collapsed;
        this.Editor.Visibility = this.Tools.Visibility = Visibility.Visible;
        this.Editor.FocusDocument();
    }

    private async void Link(object sender, RoutedEventArgs args)
    {
        await this.Editor.EditLinkAsync();
    }

    private async void Image(object sender, RoutedEventArgs args)
    {
        await this.Editor.EditImageAsync();
    }

    private void Table(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertTable();
    }

    private void Undo(object sender, RoutedEventArgs args)
    {
        this.Editor.Undo();
        this.Editor.FocusDocument();
    }

    private void Redo(object sender, RoutedEventArgs args)
    {
        this.Editor.Redo();
        this.Editor.FocusDocument();
    }

    private void Bold(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleBold);
    }

    private void Italic(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleItalic);
    }

    private void Underline(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleUnderline);
    }

    private void InlineCode(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleInlineCode);
    }

    private void Strike(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleStrikethrough);
    }

    private void Superscript(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleSuperscript);
    }

    private void Subscript(object sender, RoutedEventArgs args)
    {
        this.ApplyFormat(this.Editor.ToggleSubscript);
    }

    private void ApplyFormat(Func<bool> command)
    {
        if (command())
        {
            this.UpdateToolbar();
        }
    }

    private void ReadOnlyChanged(object sender, RoutedEventArgs args)
    {
        if (this.Editor is not null)
        {
            this.Editor.IsReadOnly = ((ToggleSwitch)sender).IsOn;
            this.UpdateToolbar();
            if (this.SourceTools is not null)
            {
                this.UpdateSourceCommands();
            }
        }
    }

    private void UpdateSourceCommands()
    {
        this.SourceEditor.IsReadOnly = this.Editor.IsReadOnly;
        this.ApplySourceButton.IsEnabled = !this.Editor.IsReadOnly;
        this.CloseSourceButton.Label = this.Editor.IsReadOnly ? "Back to document" : "Cancel";
    }
}
