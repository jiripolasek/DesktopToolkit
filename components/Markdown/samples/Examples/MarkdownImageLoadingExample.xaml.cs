// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownImageLoadingExample : Page
{
    private const int ResizePhoto = 5;
    private const int PhotoPlaceholder = 6;
    private const int EditPhoto = 7;
    private static readonly MarkdownImageMetadata PhotoMetadata = new(new Windows.Foundation.Size(1280, 1070));
    private static readonly MarkdownImageMetadata VisibleOnly = new(canPreload: false);
    private const string PhotoFolder = "ms-appx:///Assets/Markdown/";
    private const string PhotoFileName = "RedSquirrel.jpg";
    private const string PhotoAddress = PhotoFolder + PhotoFileName;
    private const string Comparison = """
                                      ### Coast and lake

                                      <img src="coast.svg" width="216" height="88" alt="Lighthouse at sunset"> <img src="lake.svg" width="216" height="88" alt="Mountain lake">

                                      ### Harbor and island

                                      <img src="harbor.svg" width="216" height="88" alt="Sailboats at night"> <img src="island.svg" width="216" height="88" alt="Sandstone arch">
                                      """;

    private readonly Dictionary<string, (string Name, TextBlock State)> _postcards;
    private readonly string _story;
    private int _requests;
    private int _widthChanges;
    private int _preloads;
    private int _canceled;
    private bool _simulateFailure;

    public MarkdownImageLoadingExample()
    {
        this.InitializeComponent();
        this._postcards = new()
        {
            ["lake.svg"] = ("Lake", this.LakeState),
            ["coast.svg"] = ("Coast", this.CoastState),
            ["harbor.svg"] = ("Harbor", this.HarborState),
            ["island.svg"] = ("Island", this.IslandState),
        };
        this._story = """
                           ### Morning at the lake

                           <img src="lake.svg" width="480" height="196" alt="Sunrise over a mountain lake">

                           The water was still when we set off.

                           **Along the trail**

                           We followed the river through the pines. At the old mill we crossed a footbridge and stopped for lunch.

                           | Time  | Landmark       | Distance |
                           | ----- | -------------- | -------: |
                           | 06:30 | Lake           |     0 km |
                           | 09:00 | Pine grove     |     6 km |
                           | 12:15 | Old mill       |    11 km |
                           | 15:45 | First sea view |    16 km |
                           | 18:30 | Lighthouse     |    21 km |

                           The last stretch took us along the cliff path. We could hear the waves long before we saw them.

                           ### Evening on the coast

                           <img src="coast.svg" width="480" height="196" alt="A lighthouse above the waves">

                           We reached the headland just as the lighthouse came on.

                           ### Moonrise over the harbor

                           <img src="harbor.svg" width="480" height="196" alt="Sailboats in a moonlit harbor">

                           The boats rocked gently at their moorings.

                           ### A morning on the island

                           <img src="island.svg" width="480" height="196" alt="A sandstone arch in a turquoise bay">

                           We took the first ferry and had the beach to ourselves.
                           """;
        this.Viewer.Text = this._story;
        this.Viewer.ImageLoadStatesChanged += (_, _) => this.UpdateProgress();
        this.Loaded += (_, _) => this.StartOver();
        this.Placeholders.SelectionChanged += (_, _) => this.UpdatePlaceholders();
        this.Scenario.SelectionChanged += (_, _) => this.StartOver();
        this.PhotoWidth.ValueChanged += (_, args) =>
        {
            if (this.Scenario.SelectedIndex == ResizePhoto)
            {
                this._widthChanges++;
                this.Viewer.MaxContentWidth = args.NewValue;
                this.UpdateProgress();
            }
        };
        this.Limit.SelectionChanged += (_, _) => this.StartOver();
        this.Cache.SelectionChanged += (_, _) => this.StartOver();
        this.Retry.Click += (_, _) => this.Viewer.RefreshRendering();
        this.Preload.Toggled += (_, _) => this.StartOver();
        this.WaitForCoast.Toggled += (_, _) => this.StartOver();
        this.ReserveSpace.Toggled += (_, _) => this.StartOver();
        this.FailFirst.Toggled += (_, _) => this.StartOver();
        this.Delay.SelectionChanged += (_, _) => this.StartOver();
        this.Restart.Click += (_, _) => this.StartOver();
        this.ShowLake.Click += (_, _) => this.ShowPicture(0);
        this.ShowCoast.Click += (_, _) => this.ShowPicture(1);
        this.ShowHarbor.Click += (_, _) => this.ShowPicture(2);
        this.ShowIsland.Click += (_, _) => this.ShowPicture(3);
    }

    public static MarkdownImageLoadingExample ForEditor()
    {
        var sample = new MarkdownImageLoadingExample();
        sample.Scenario.SelectedIndex = EditPhoto;
        sample.Scenario.Visibility = Visibility.Collapsed;
        sample.Instructions.Visibility = Visibility.Collapsed;
        sample.ReserveSpace.IsOn = false;
        return sample;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Settings);
        return this.Settings;
    }

    private static string WidthLabel(double value) => $"Maximum photo width ({value:0} DIPs)";

    private static string DistanceLabel(double value)
    {
        return value == 1 ? "Preload distance (1 viewport)" : $"Preload distance ({value:0.##} viewports)";
    }

    private static void SetState((string Name, TextBlock State) postcard, string value)
    {
        if (postcard.State.Text == value)
        {
            return;
        }

        postcard.State.Text = value;
        AutomationProperties.SetName(postcard.State, $"{postcard.Name}, {value}");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private void UpdatePlaceholders()
    {
        this.Viewer.RenderResources = this.PostcardOptions.Visibility == Visibility.Visible && this.Placeholders.SelectedIndex == 1
            ? (ResourceDictionary)this.Resources["PostcardPlaceholders"]
            : null;
    }

    private void ShowPicture(int index)
    {
        var heading = this.Scenario.SelectedIndex == 4 ? index / 2 : index;
        this.Viewer.ScrollToHeading(this.Viewer.Document.Outline[heading]);
    }

    private int DelaySeconds => this.Delay.SelectedIndex switch { 0 => 1, 2 => 6, _ => 3 };

    private string Album()
    {
        var document = new StringBuilder();
        var cards = this._postcards.ToArray();
        for (var section = 0; section < cards.Length; section++)
        {
            document.AppendLine($"### {cards[section].Value.Name}").AppendLine();
            for (var i = 0; i < 15; i++)
            {
                var (address, postcard) = cards[(section + i) % cards.Length];
                var url = i == 0 ? address : $"{address}?card={section * 15 + i}";
                document.Append($"<img src='{url}' width='136' height='56' alt='{postcard.Name} {i + 1}'> ");
                if (i % 3 == 2)
                {
                    document.AppendLine().AppendLine();
                }
            }
        }

        return document.ToString();
    }

    private void StartOver()
    {
        if (!this.IsLoaded)
        {
            return;
        }

        var scenario = this.Scenario.SelectedIndex;
        var timeout = scenario == 2 ? this.DelaySeconds + 1 : 30;
        var editing = scenario == EditPhoto;
        var photo = scenario is ResizePhoto or PhotoPlaceholder or EditPhoto;
        var viewing = editing ? Visibility.Collapsed : Visibility.Visible;
        this.Viewer.Visibility = this.ViewerStatus.Visibility = this.Retry.Visibility = viewing;
        this.ShowMarkdown.Visibility = this.FailFirst.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        this.PhotoWidth.Visibility = scenario == ResizePhoto ? Visibility.Visible : Visibility.Collapsed;
        this.ReserveSpace.Visibility = scenario is PhotoPlaceholder or EditPhoto ? Visibility.Visible : Visibility.Collapsed;
        this.WaitForCoast.Visibility = scenario == 0 && this.Preload.IsOn ? Visibility.Visible : Visibility.Collapsed;
        var postcards = photo ? Visibility.Collapsed : Visibility.Visible;
        this.PostcardOptions.Visibility = postcards;
        this.UpdatePlaceholders();
        this.Preload.Visibility = postcards;
        this.Distance.Visibility = postcards;
        this.Delay.Visibility = scenario == ResizePhoto ? Visibility.Collapsed : Visibility.Visible;
        this.PostcardLinks.Visibility = postcards;
        if (editing)
        {
            this.StartEditor();
            return;
        }

        if (this.PhotoWorkspace is not null)
        {
            this.PhotoWorkspace.Visibility = Visibility.Collapsed;
        }

        AutomationProperties.SetName(this.Viewer, photo ? "Photo" : "Postcards");
        this.Viewer.MaxContentWidth = scenario switch { ResizePhoto => this.PhotoWidth.Value, PhotoPlaceholder => 240, _ => 480 };
        this.Instructions.Text = scenario switch
        {
            1 => "Preload at 2 viewports. Wait for the coast to fail, then choose View coast to see one automatic retry.",
            2 => $"The coast loads only when visible. Choose View coast, wait {timeout} seconds for the timeout, then choose Retry failed.",
            3 => "Try a smaller offscreen bitmap limit. Jump to the island, then return to the lake and compare request counts.",
            4 => "The coast fails immediately. Use the retry button on the warning to reload just that postcard.",
            ResizePhoto => "Wait for the photo, then drag the width slider to the right. Pause to request more detail. "
                           + "Shrink and choose Restart to try again from a smaller size.",
            PhotoPlaceholder => "Watch the caption as the photo loads. Toggle Reserve photo space to compare the two layouts.",
            0 when this.Preload.IsOn => "Compare the lake request with a coast preload. Turn on Load coast only when visible to defer it.",
            _ => "Try a different scenario to simulate a dropped connection, a stalled request or a 60-image document.",
        };
        this.Viewer.Text = scenario switch
        {
            3 => this.Album(),
            4 => Comparison,
            ResizePhoto => $"![Red squirrel eating a hazelnut]({PhotoAddress})",
            PhotoPlaceholder => $"![Red squirrel]({PhotoAddress})\n\nA red squirrel eating a hazelnut.",
            _ => this._story,
        };
        if (!photo)
        {
            this.ShowPicture(0);
        }

        this.Viewer.IsImagePreloadingEnabled = !photo && this.Preload.IsOn;
        this._simulateFailure = scenario is 1 or 2 or 4;

        // A fresh configuration releases decoded bitmaps and cancels pending requests.
        var reserve = scenario == PhotoPlaceholder && this.ReserveSpace.IsOn;
        var deferCoast = scenario == 2 || scenario == 0 && this.WaitForCoast.IsOn;
        this.Viewer.Configuration = new()
        {
            GetImageMetadata = image => image.Url switch
            {
                PhotoAddress when reserve => PhotoMetadata,
                "coast.svg" when deferCoast => VisibleOnly,
                _ => null,
            },
            OpenImageAsync = this.OpenImageAsync,
            ViewerImageLoading = new()
            {
                MaxConcurrentLoads = this.Limit.SelectedIndex switch { 0 => 1, 1 => 2, _ => 4 },
                OffscreenBitmapLimitInBytes = this.Cache.SelectedIndex switch { 0 => 0, 1 => 1024 * 1024, _ => 64 * 1024 * 1024 },
                Timeout = TimeSpan.FromSeconds(timeout),
            },
        };
        this._canceled = 0;
        this._requests = 0;
        this._widthChanges = 0;
        this._preloads = 0;
        this.RequestSize.Text = "";
        this.UpdateProgress();
    }

    private void StartEditor()
    {
        this.Viewer.Text = "";
        this.Instructions.Text = "Choose Restart, then edit the text below the photo while it loads.";
        var workspace = this.PhotoWorkspace;
        if (workspace is null)
        {
            workspace = (Grid)this.FindName(nameof(this.PhotoWorkspace));
            this.Editor.DocumentUri = new Uri(PhotoFolder);
            this.Editor.Text = $"![Red squirrel]({PhotoFileName})\n\nA red squirrel eating a hazelnut.";
            this.Editor.DocumentChanged += (_, _) => this.UpdatePhotoSource();
            workspace.SizeChanged += (_, _) => this.ArrangePhotoPanes();
            this.ShowMarkdown.Toggled += (_, _) =>
            {
                this.SourcePane.Visibility = this.ShowMarkdown.IsOn ? Visibility.Visible : Visibility.Collapsed;
                this.UpdatePhotoSource();
                this.ArrangePhotoPanes();
            };
        }

        workspace.Visibility = Visibility.Visible;
        this.PhotoRetryHint.Visibility = Visibility.Collapsed;
        this.PhotoRequests.Text = "0 requests";
        var requests = 0;
        var failFirst = this.FailFirst.IsOn;
        var delay = TimeSpan.FromSeconds(this.DelaySeconds);
        this.Editor.Configuration = new()
        {
            GetImageMetadata = image => image.Url == PhotoFileName ? PhotoMetadata : null,
            OpenImageAsync = async (request, token) =>
            {
                if (request.Address != PhotoFileName)
                {
                    throw new FileNotFoundException();
                }

                var attempt = ++requests;
                if (this.Scenario.SelectedIndex == EditPhoto)
                {
                    this.PhotoRequests.Text = attempt == 1 ? "1 request" : $"{attempt} requests";
                    this.PhotoRetryHint.Visibility = Visibility.Collapsed;
                }

                await Task.Delay(delay, token);
                token.ThrowIfCancellationRequested();
                if (this.Scenario.SelectedIndex != EditPhoto)
                {
                    return null;
                }

                if (failFirst && attempt == 1)
                {
                    this.PhotoRetryHint.Visibility = Visibility.Visible;
                    throw new IOException("Simulated connection loss.");
                }

                return null;
            },
        };
    }

    private void UpdatePhotoSource()
    {
        if (this.ShowMarkdown.IsOn)
        {
            this.PhotoSource.Text = this.Editor.Text;
        }
    }

    private void ArrangePhotoPanes()
    {
        var beside = this.ShowMarkdown.IsOn && this.PhotoWorkspace.ActualWidth >= 680;
        Grid.SetColumnSpan(this.EditorPane, beside ? 1 : 2);
        Grid.SetRow(this.SourcePane, beside ? 0 : 1);
        Grid.SetColumn(this.SourcePane, beside ? 1 : 0);
        Grid.SetColumnSpan(this.SourcePane, beside ? 1 : 2);
        this.SourceScroll.MaxHeight = beside ? this.Editor.Height : 136;
    }

    private void UpdateProgress()
    {
        if (this.Scenario.SelectedIndex == EditPhoto)
        {
            return;
        }

        var images = this.Viewer.GetImageLoadStates();
        foreach (var (address, postcard) in this._postcards)
        {
            var state = images.FirstOrDefault(pair => pair.Key.Url == address).Value;
            SetState(postcard, state switch
            {
                MarkdownImageLoadState.NotRequested => "Not requested",
                MarkdownImageLoadState.Loading => "Loading...",
                MarkdownImageLoadState.TimedOut => "Timed out",
                _ => state.ToString(),
            });
        }

        int Count(MarkdownImageLoadState state) => images.Values.Count(value => value == state);
        var failed = Count(MarkdownImageLoadState.Failed) + Count(MarkdownImageLoadState.TimedOut);
        this.Retry.IsEnabled = failed > 0;
        this.Progress.Text = $"Loading {Count(MarkdownImageLoadState.Loading)}    Queued {Count(MarkdownImageLoadState.Queued)}"
                             + $"    Ready {Count(MarkdownImageLoadState.Ready)}    Evicted {Count(MarkdownImageLoadState.Evicted)}";
        this.Outcomes.Text = this.Scenario.SelectedIndex == ResizePhoto
            ? $"Requests {this._requests}    Width changes {this._widthChanges}"
            : $"Requests {this._requests}    Preloads {this._preloads}    Canceled {this._canceled}    Failed {failed}";
    }

    private async Task<Stream?> OpenImageAsync(MarkdownImageRequest request, CancellationToken token)
    {
        if (request.Address == PhotoAddress)
        {
            this._requests++;
            this.RequestSize.Text = $"Last requested width {request.DesiredPixelWidth} px";
            this.UpdateProgress();
            if (this.Scenario.SelectedIndex == PhotoPlaceholder)
            {
                await Task.Delay(TimeSpan.FromSeconds(this.DelaySeconds), token);
            }

            return null; // The built-in loader opens the bundled JPEG.
        }

        if (!this._postcards.TryGetValue(request.Address.Split('?')[0], out var postcard))
        {
            throw new FileNotFoundException();
        }

        this._requests++;
        if (request.IsPreload)
        {
            this._preloads++;
        }

        var kind = request.IsPreload ? "preload" : "visible request";
        var name = this.Scenario.SelectedIndex == 3 ? request.Image.Label : postcard.Name;
        this.RequestSize.Text = $"Last {kind} for {name} at {request.DesiredPixelWidth} x {request.DesiredPixelHeight} px";
        using var reset = token.Register(() => this._canceled++);
        var simulate = this._simulateFailure && request.Address == "coast.svg";
        if (simulate && this.Scenario.SelectedIndex == 2)
        {
            this._simulateFailure = false;
            await Task.Delay(Timeout.Infinite, token);
        }

        if (!simulate || this.Scenario.SelectedIndex != 4)
        {
            await Task.Delay(TimeSpan.FromSeconds(this.DelaySeconds), token);
        }

        token.ThrowIfCancellationRequested();
        if (simulate)
        {
            this._simulateFailure = false;
            throw new IOException("Simulated connection loss.");
        }

        var resource = $"MarkdownToolkit.Postcard{postcard.Name}.svg";
        return typeof(MarkdownImageLoadingExample).Assembly.GetManifestResourceStream(resource)
               ?? throw new FileNotFoundException(resource);
    }
}
