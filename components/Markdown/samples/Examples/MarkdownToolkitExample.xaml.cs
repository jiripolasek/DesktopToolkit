// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownToolkitExample : Page
{
    private static readonly Uri DocumentUri = new(
        "https://github.com/CommunityToolkit/WindowsCommunityToolkit/blob/main/Microsoft.Toolkit.Uwp.SampleApp/");

    private readonly MarkdownConfiguration _configuration = new()
    {
        ReadFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.ToolkitExtensions,
        WriteFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.ToolkitExtensions,
        OpenImageAsync = OpenSampleImage,
        SvgRenderer = new SkiaSvgRenderer(),
        CodeHighlighter = new LexillaCodeHighlighter(),
        EmojiProvider = new GEmojiSharpProvider(),
    };

    private readonly MarkdownViewer _viewer;
    private MarkdownEditor? _editor;

    public MarkdownToolkitExample()
    {
        this.InitializeComponent();
        this._configuration.HandleLink = request =>
        {
            if (request.ResolvedUri?.Scheme is not ("companyportal" or "randomscheme"))
            {
                return false;
            }

            this.LinkTarget.Text = request.Address;
            this.LinkTarget.Visibility = Visibility.Visible;
            return true;
        };
        this._viewer = new()
        {
            Configuration = this._configuration,
            DocumentUri = DocumentUri,
            IsImagePreloadingEnabled = true,
            Text = ReadSample(),
        };
        this.Surface.Content = this._viewer;
        this.SetSections(this._viewer.Document);
    }

    internal static string ReadSample()
    {
        using var stream = typeof(MarkdownToolkitExample).Assembly.GetManifestResourceStream("MarkdownToolkit.CommunityToolkit.md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static Task<Stream?> OpenSampleImage(MarkdownImageRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string upstream = "https://raw.githubusercontent.com/CommunityToolkit/WindowsCommunityToolkit/main/";
        var name = request.Image.Url switch
        {
            upstream + "Microsoft.Toolkit.Uwp.SampleApp/Assets/Helpers.png" => "Helpers.png",
            "/Assets/NotificationAssets/Sunny-Square.png" => "Sunny-Square.png",
            "https://upload.wikimedia.org/wikipedia/commons/0/02/SVG_logo.svg" => "SVG_logo.svg",
            upstream + "build/nuget.png" => "nuget.png",
            _ => null,
        };
        return Task.FromResult(
            name is null ? null : typeof(MarkdownToolkitExample).Assembly.GetManifestResourceStream("MarkdownToolkit." + name));
    }

    private void SetSections(MarkdownDocumentSnapshot document)
    {
        this.Sections.Items.Clear();
        foreach (var heading in document.Outline)
        {
            this.Sections.Items.Add(new ComboBoxItem { Content = heading.Title, Tag = heading });
        }
    }

    private void OnEditClick(object sender, RoutedEventArgs args)
    {
        var heading = (this.Sections.SelectedItem as ComboBoxItem)?.Tag as MarkdownHeading;
        if (this.Edit.IsChecked == true)
        {
            this._editor ??= new() { Configuration = this._configuration, DocumentUri = DocumentUri, Text = this._viewer.Text };
            this.Surface.Content = this._editor;
        }
        else
        {
            this._viewer.Document = this._editor!.Document;
            this.Surface.Content = this._viewer;
        }

        var document = this.Edit.IsChecked == true ? this._editor!.Document : this._viewer.Document;
        this.SetSections(document);
        if (heading is not null)
        {
            this.Sections.SelectedItem = this.Sections.Items.OfType<ComboBoxItem>().FirstOrDefault(i =>
                i.Tag is MarkdownHeading h && h.Title == heading.Title && h.Level == heading.Level);
        }
    }

    private void OnSectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if ((this.Sections.SelectedItem as ComboBoxItem)?.Tag is not MarkdownHeading heading)
        {
            return;
        }

        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (this.Edit.IsChecked == true)
            {
                this._editor?.ScrollToHeading(heading);
            }
            else
            {
                this._viewer.ScrollToHeading(heading);
            }
        });
    }

    private void OnSizeClick(object sender, RoutedEventArgs args)
    {
        this._configuration.MeasureImage = this.NaturalSize.IsChecked == true ? FitPreview : null;
    }

    private static Size FitPreview(MarkdownImageLayout layout)
    {
        if (layout.Image.Width.Length != 0 || layout.Image.Height.Length != 0 || layout.IntrinsicSize is not { } size)
        {
            return layout.DefaultSize;
        }

        var fit = Math.Min(1, layout.AvailableWidth / size.Width);
        return new(size.Width * fit, size.Height * fit);
    }
}
