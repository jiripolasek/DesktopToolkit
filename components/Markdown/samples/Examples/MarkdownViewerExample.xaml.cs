// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownViewerExample : Page
{
    private const string Sample = """
                                  # Field journal

                                  A plain-text notebook for **seasonal observations**.[^survey] Jump to the [example entry](#example-entry) for a count by location.

                                  ~~~mermaid
                                  sequenceDiagram
                                      accTitle: Recording a flower count
                                      Observer->>Journal: Six open snowdrops
                                      Journal-->>Observer: Two more than last week
                                  ~~~

                                  ## Record a visit

                                  1. Note the location and weather.
                                  2. Record what has changed.
                                     - Count open flowers.
                                     - Photograph the same patch from the original viewpoint.

                                  > Include the date so readers can compare visits.

                                  ### Photographs

                                  Keep a close-up of each species and a wider view with a fixed landmark. Start both filenames with `YYYY-MM-DD`.

                                  <img src="ms-appx:///Assets/Markdown/RedSquirrel.jpg" width="320" alt="A tuft-eared red squirrel eating a hazelnut on a tree stump">

                                  *Photo by [Peter Trimming](https://commons.wikimedia.org/wiki/File:Squirrel_posing.jpg), [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/).*

                                  > [!NOTE]
                                  > A **fixed viewpoint** makes the photographs comparable.

                                  ## Example entry

                                  | Location | Count | Notes |
                                  | :--- | ---: | :--- |
                                  | South wall | 6 | **Open** flowers[^survey] |
                                  | Under the hedge | 2 | Ground still frozen[^shade] |

                                  ~~~text
                                  South wall, 28 February
                                  Six snowdrops open. Ground still frozen in the shade.
                                  ~~~

                                  <div align="center">End of the February observations</div>

                                  ## Visit checklist

                                  - [x] Record the first **snowdrops**.
                                  - [ ] Count the open flowers.
                                    - [x] South wall
                                    - [ ] North side of the hedge
                                  - [ ] Photograph the [same patch](#example-entry) after the weekend.

                                  ## License

                                  The sample text is available under the [Desktop Toolkit license](https://github.com/jiripolasek/DesktopToolkit/blob/main/LICENSE).

                                  [![Desktop Toolkit](ms-appx:///Assets/StoreLogo.png)](https://github.com/jiripolasek/DesktopToolkit)

                                  [^shade]: Take the soil temperature at ground level.
                                  [^survey]: Count only **fully open** flowers.

                                      Use the same patch on every visit.
                                  """;

    public MarkdownDocumentSnapshot Document { get; }

    public MarkdownViewerExample()
    {
        var configuration = new MarkdownConfiguration
        {
            SvgRenderer = new SkiaSvgRenderer(),
            CodeHighlighter = new MermaidCodeHighlighter(new LexillaCodeHighlighter()),
            EmojiProvider = new GEmojiSharpProvider(),
            BlockExtensions = new[] { MarkdownSamplePreview.Mermaid },
        };
        this.Document = MarkdownDocumentSnapshot.Parse(Sample, configuration);
        this.InitializeComponent();
        this.Viewer.Configuration = configuration;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    private void OnReadingStyleChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.Viewer is { } viewer)
        {
            if (((ComboBox)sender).SelectedItem is ComboBoxItem { Tag: Style style })
            {
                viewer.Style = style;
            }
            else
            {
                viewer.ClearValue(StyleProperty);
            }
        }
    }

    private void OnHeadingInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is MarkdownHeading heading)
        {
            this.Viewer.ScrollToHeading(heading);
        }
    }

    private void OnLayoutSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var stacked = args.NewSize.Width < 560;
        Grid.SetColumn(this.Viewer, stacked ? 0 : 1);
        Grid.SetColumnSpan(this.Viewer, stacked ? 2 : 1);
        Grid.SetRow(this.Viewer, stacked ? 1 : 0);
        this.Outline.MaxHeight = stacked ? 120 : 300;
    }
}
