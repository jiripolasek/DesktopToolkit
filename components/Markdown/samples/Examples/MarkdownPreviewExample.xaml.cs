// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownPreviewExample : Page
{
    internal const string VisitExample = """
                                         :::visit Visit checklist
                                         Check the **south wall** at midday.

                                         - [x] Record the first **snowdrops**.
                                         - [ ] Count the open flowers.
                                           - [x] South wall
                                           - [ ] North side of the hedge
                                         - [ ] Photograph the [same patch](#observations) after the weekend.
                                         :::
                                         """;

    private readonly MarkdownConfiguration _configuration = new()
    {
        SvgRenderer = new SkiaSvgRenderer(),
        CodeHighlighter = new MermaidCodeHighlighter(new LexillaCodeHighlighter()),
        EmojiProvider = new GEmojiSharpProvider(),
        BlockExtensions = SampleBlocks(),
    };

    public string InitialMarkdown { get; } = $$"""
                                               ---
                                               author: Field team
                                               ---

                                               # Field notes

                                               The first **snowdrops** opened along the south wall. The soil under the hedge is still *frozen*.

                                               ~~~mermaid
                                               flowchart LR
                                                   accTitle: When to count a flower
                                                   Open{Fully open?} -->|Yes| Count
                                                   Open -->|No| Revisit
                                               ~~~

                                               ![Toolkit logo](ms-appx:///Assets/StoreLogo.png) [Desktop Toolkit field notes](https://github.com/jiripolasek/DesktopToolkit)

                                               ## Observations

                                               | Location | Open flowers | Field guide |
                                               | :--- | ---: | :--- |
                                               | **South wall** | 6 | [Toolkit notes](https://github.com/jiripolasek/DesktopToolkit "Project notes"). Count from the path at midday, when the petals are open and each flower is visible. |
                                               | Under the *hedge*<br />North side | 2 | ![Toolkit logo](ms-appx:///Assets/StoreLogo.png "Toolkit badge") |

                                               {{VisitExample}}

                                               ## Journal excerpts

                                               > The **first flowers** appeared where the wall catches the morning sun.

                                               > [!TIP]
                                               > Use the same viewpoint each time so the photographs are easy to compare.

                                               ~~~csv
                                               location,open_flowers
                                               south wall,6
                                               hedge,2
                                               ~~~

                                               <div align="center">Field journal &amp; specimen log</div>
                                               """;

    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public MarkdownPreviewExample()
    {
        this.InitializeComponent();
        this.Reader.Configuration = this.Editor.Configuration = this._configuration;
        this.ReadingStyle.SelectionChanged += (_, _) =>
        {
            if (this.ReadingStyle.SelectedItem is ComboBoxItem { Tag: Style style })
            {
                this.Reader.Style = style;
            }
            else
            {
                this.Reader.ClearValue(StyleProperty);
            }
        };

        // Keep the document color while the editor has focus.
        var paper = new SolidColorBrush();
        this.Editor.Background = paper;
        this.Editor.Resources["TextControlBackgroundFocused"] = paper;
        this.Editor.Loaded += (_, _) => UpdateTheme();
        this.Editor.ActualThemeChanged += (_, _) => UpdateTheme();
        this.Reader.RegisterPropertyChangedCallback(BackgroundProperty, (sender, _) => UpdatePaper((MarkdownViewer)sender));
        MarkdownSamplePreview.Connect(this.Editor, this.Preview, this.Reader);

        void UpdateTheme()
        {
            // A collapsed preview does not inherit theme changes.
            this.Reader.RequestedTheme = this.Editor.ActualTheme;
            UpdatePaper(this.Reader);
        }

        void UpdatePaper(MarkdownViewer reader)
        {
            if (reader.Background is SolidColorBrush brush)
            {
                paper.Color = brush.Color;
            }
        }
    }

    internal static MarkdownBlockExtension[] SampleBlocks()
    {
        return
        [
            MarkdownSamplePreview.Mermaid,
            new(
                "visit", MarkdownBlockSyntax.Container(":::visit", ":::").WithoutResources(),
                context => new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE823", FontSize = 19 },
                        new TextBlock { Text = context.Content, FontSize = 21, FontWeight = FontWeights.SemiBold },
                    },
                }) { InsertionTemplate = VisitExample },
            new(
                "checklist",
                MarkdownBlockSyntax.ExistingBlock(block =>
                    block.Kind == MarkdownBlockKind.List
                    && block.Children.Count >= 3
                    && block.Children.All(item => item.ListStyle == MarkdownListStyle.Task)), ChecklistProgress),
        ];
    }

    private static FrameworkElement ChecklistProgress(MarkdownBlockContext context)
    {
        var done = 0;
        var total = 0;
        Count(context.Block);

        void Count(MarkdownBlock block)
        {
            if (block.ListStyle == MarkdownListStyle.Task)
            {
                total++;
                if (block.Children[0].Inlines[0].IsChecked == true)
                {
                    done++;
                }
            }

            foreach (var child in block.Children)
            {
                Count(child);
            }
        }

        var label = $"{done} of {total} tasks complete";
        var progress = new ProgressBar { Width = 128, Maximum = total, Value = done, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(progress, label);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new(0, 4, 0, 6),
            Children = { progress, new TextBlock { Text = label, FontSize = 13, Opacity = .8 } },
        };
    }

    private void MetadataVisibilityChanged(object sender, SelectionChangedEventArgs args)
    {
        this._configuration.FrontMatterVisibility = ((ComboBox)sender).SelectedIndex switch
        {
            1 => MarkdownFrontMatterVisibility.Editor,
            2 => MarkdownFrontMatterVisibility.Viewer,
            3 => MarkdownFrontMatterVisibility.None,
            _ => MarkdownFrontMatterVisibility.Both,
        };
    }

    private void EditorCodeHeaderChanged(object sender, SelectionChangedEventArgs args)
    {
        this._configuration.EditorCodeBlockHeader = CodeHeaderOptions((ComboBox)sender);
    }

    private void ViewerCodeHeaderChanged(object sender, SelectionChangedEventArgs args)
    {
        this._configuration.ViewerCodeBlockHeader = CodeHeaderOptions((ComboBox)sender);
    }

    private static MarkdownCodeBlockHeaderOptions CodeHeaderOptions(ComboBox choice)
    {
        return choice.SelectedIndex switch
        {
            1 => MarkdownCodeBlockHeaderOptions.Language,
            2 => MarkdownCodeBlockHeaderOptions.CopyButton,
            3 => MarkdownCodeBlockHeaderOptions.Language | MarkdownCodeBlockHeaderOptions.CopyButton,
            _ => MarkdownCodeBlockHeaderOptions.None,
        };
    }
}
