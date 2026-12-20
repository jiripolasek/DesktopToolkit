// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task InlineTokenActions()
    {
        const string person = "[Maya](person:maya)";
        const string source = TokenMarker + " " + person + " {{ready}} [Site](app:site \"Open site\")";
        var invoked = new List<MarkdownTokenContext>();
        var navigated = new List<string>();
        var resolved = new List<string>();
        var options = new MarkdownConfiguration
        {
            InlineTokens = TokenMap(),
            InlineTokenStyle = new() { ToolTip = "Check status", AutomationDescription = "Status details" },
            LinkTokenPatterns = new[] { new MarkdownLinkTokenPattern("person:*", new MarkdownInlineTokenStyle { ToolTip = "Profile" }) },
            AddTokenContextMenuItems = (context, items) => items.Add(new MenuFlyoutItem { Text = context.Id }),
            AddLinkContextMenuItems = (_, label, items) => items.Add(new MenuFlyoutItem { Text = "Visit " + label }),
            ResolveResource = request =>
            {
                resolved.Add(request.Address);
                return request.ResolvedUri;
            },
            HandleLink = request =>
            {
                navigated.Add(request.Address);
                return true;
            },
        };
        options.TokenInvoked += (_, args) =>
        {
            invoked.Add(args.Context);
            args.Handled = args.Context.Type == "registry";
        };

        var viewer = new MarkdownViewer { Configuration = options, Text = source, Width = 480, Height = 115 };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var nodes = ReaderPeer(reader).Nodes;
        var status = nodes.Single(n => n.GetName() == "Ready");
        var profile = nodes.Single(n => n.GetName() == "Maya");
        Check(
            status.Kind == AutomationControlType.Text
            && status.GetHelpText() == "Status details"
            && profile.GetHelpText() == "Profile"
            && nodes.Single(n => n.GetName() == "Site").GetHelpText() == "Open site",
            "The tooltip, accessible description or authored title was lost.");

        foreach (var (label, hint) in new[] { ("Maya", "Profile"), ("Ready", "Check status"), ("Site", "Open site") })
        {
            reader.UpdateMousePosition(PointFor(label));
            await WaitFor(() => reader.VisibleInlineHint == hint, () => "Missing tooltip for " + label);
            if (label == "Maya")
            {
                Check(
                    reader.HandleKey(VirtualKey.Escape, false, false) && reader.VisibleInlineHint is null,
                    "Escape did not dismiss the tooltip.");
            }

            reader.UpdateMousePosition(null);
            Check(reader.VisibleInlineHint is null, "Leaving the inline did not dismiss its tooltip.");
        }

        var passive = reader.ContextMenuAt(PointFor("Ready"))!.Items;
        Check(
            passive.OfType<MenuFlyoutItem>().Any(item => item.Text == "ready")
            && passive.All(item => AutomationProperties.GetAutomationId(item) != "CanvasOpenLink")
            && resolved.Count == 0
            && invoked.Count == 0, "Inspecting a passive token ran link handling.");
        reader.Session.Select(0, 0);
        Check(
            reader.HandleKey(VirtualKey.Tab, false, false)
            && reader.HandleKey(VirtualKey.Enter, false, false)
            && invoked is
            [
                {
                    Id: "registry:contoso", Type: "registry", Token.Label: TokenLabel, Target: TokenAddress,
                    LinkAddress: null, SourceStart: 0
                }
            ]
            && invoked[0].SourceLength == TokenMarker.Length
            && resolved.Count == 0
            && navigated.Count == 0, "Handling the marker did not suppress navigation.");
        profile.Invoke();
        await WaitFor(() => navigated.Count > 0, () => "The profile did not fall through to link handling.");
        Check(
            invoked.Count == 2
            && invoked[1] is { Id: "person:maya", Type: "person", LinkAddress: "person:maya", Token.Label: "Maya" }
            && source.Substring(invoked[1].SourceStart, invoked[1].SourceLength) == person
            && resolved is ["person:maya"]
            && navigated is ["person:maya"], "The link token lost its source or ran twice.");

        var editor = new MarkdownEditor { Configuration = options, Text = source, Width = 480, Height = 115 };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout?.Boxes.Count == 1, () => "The editor did not lay out the sample.");
        reader = editor;
        var menu = editor.ContextMenuAt(PointFor("Maya"))!.Items.OfType<MenuFlyoutItem>().ToArray();
        Check(
            menu.Any(item => item.Text == "person:maya")
            && !menu.Any(item => item.Text == "Visit Maya")
            && editor.ContextMenuAt(PointFor("Site"))!.Items.OfType<MenuFlyoutItem>().Any(item => item.Text == "Visit Site"),
            "The editor did not distinguish link and token menu commands.");
        Invoke(menu.Single(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink"));
        Check(invoked.Count == 3 && navigated.Count == 2, "The editor menu skipped token activation.");
        options.TokenInvoked += (_, _) => throw new InvalidOperationException();
        editor.OpenLink(editor.Session.Document.Parts[0].Markup.Single(mark => mark.LinkAddress == "person:maya"));
        Check(
            navigated.Count == 2 && editor.Diagnostics.Any(d => d.Operation == nameof(MarkdownConfiguration.TokenInvoked)),
            "A failing token handler allowed navigation or went unreported.");

        Point PointFor(string label)
        {
            var start = reader.Session.Document.Text.IndexOf(label, StringComparison.Ordinal);
            var area = reader.Layout!.Rectangles(start, start + label.Length).Single();
            return new(area.Left + 5, area.Top + area.Height / 2);
        }
    }

    private async Task InlineLabelStyles()
    {
        const string first = "[One](person:one)";
        var options = new MarkdownConfiguration
        {
            LinkTokenPatterns
                = new[]
                {
                    new MarkdownLinkTokenPattern(
                        "person:*",
                        new MarkdownInlineTokenStyle
                        {
                            Background = Colors.Red,
                            BackgroundResourceKey = "People",
                            HoverBackground = Colors.Gold,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            FontScale = 1.2,
                            Padding = new Thickness(10, 4, 10, 4),
                            BorderThickness = 3,
                            BorderColor = Colors.Teal,
                            CornerRadius = 0,
                        }),
                },
            LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["app:"] = new("\u25CF", "Segoe UI") },
            LinkStyle = new()
            {
                ForegroundResourceKey = "Label",
                Background = Colors.Lavender,
                HoverBackgroundResourceKey = "Highlight",
                HoverForegroundResourceKey = "HoverLabel",
                ToolTip = "Read more",
                AutomationDescription = "Documentation",
            },
        };
        var viewer = new MarkdownViewer
        {
            Configuration = options,
            Text = first + " [Two](person:two) [MMMM](app:help)",
            Width = 480,
            Height = 120,
            FontSize = 24,
            RenderResources = new ResourceDictionary
            {
                ["People"] = new SolidColorBrush(Colors.Green),
                ["Label"] = new SolidColorBrush(Colors.Maroon),
                ["Highlight"] = new SolidColorBrush(Colors.Pink),
                ["HoverLabel"] = new SolidColorBrush(Colors.Purple),
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var layout = reader.Layout!;
        var session = reader.Session;
        var part = session.Document.Parts.Single();
        var badge = part.Markup.Single(mark => mark.TokenTarget == "person:one");
        var link = part.Markup.Single(mark => mark.Address == "app:help");
        Check(
            session.Document.Text == "One Two MMMM"
            && session.Step(0, true) == 3
            && session.Step(4, true) == 7
            && session.Step(8, true) == 9
            && part.Markup.Any(mark => mark.TokenTarget == "person:two")
            && ReaderPeer(reader).Nodes.Single(node => node.GetName() == "MMMM").GetHelpText() == "Documentation",
            "A style-only rule lost a link label, destination, description or editing boundary.");
        session.Select(0, 3);
        Check(session.Copy() is { Markdown: first, Text: "One" }, "A style-only rule changed the Markdown clipboard text.");
        var width = layout.Rectangles(0, 3).Single().Width;
        using var normal = RenderLinkSample(reader, _ => null);
        using var personHover = RenderLinkSample(reader, _ => null, hover: new(part, badge));
        using var linkHover = RenderLinkSample(reader, _ => null, hover: new(part, link));
        using var selected = RenderLinkSample(reader, _ => null, new(0, part.End), hover: new(part, link));
        var colors = normal.GetPixelColors();
        if (!layout.Ink.IsHighContrast)
        {
            Check(
                colors.Contains(Colors.Green)
                && colors.Contains(Colors.Teal)
                && !colors.Contains(Colors.Red)
                && colors.Contains(Colors.Maroon)
                && colors.Contains(Colors.Lavender)
                && personHover.GetPixelColors().Contains(Colors.Gold)
                && linkHover.GetPixelColors().Contains(Colors.Pink)
                && linkHover.GetPixelColors().Contains(Colors.Purple), "Theme keys, hover or border colors did not render.");
        }

        var protectedPixels = layout.Ink.IsHighContrast ? colors : selected.GetPixelColors();
        Check(
            !protectedPixels.Contains(Colors.Green)
            && !protectedPixels.Contains(Colors.Pink)
            && !protectedPixels.Contains(Colors.Purple)
            && !protectedPixels.Contains(Colors.Maroon), "A custom color overrode high contrast or selection.");
        options.LinkStyle = default;
        using var reset = RenderLinkSample(reader, _ => null);
        Check(
            layout == reader.Layout
            && layout.Rectangles(0, 3).Single().Width == width
            && !reset.GetPixelColors().Contains(Colors.Lavender)
            && !reset.GetPixelColors().Contains(Colors.Maroon), "A link style change reshaped text or left a stale fill or glyph color.");
    }

    private async Task InlineTokenImages()
    {
        var bitmap = MarkdownLinkIcon.FromImage("people.png") with { Placement = MarkdownLinkIconPlacement.AfterLabel, FontScale = 1 };
        var other = MarkdownLinkIcon.FromImage("other.png");
        var loaded = new List<string>();
        var viewer = new MarkdownViewer
        {
            Text = "| Owner |\n| --- |\n" + string.Concat(Enumerable.Repeat("| [Maya](person:maya) |\n", 120)) + "| {{last}} |",
            DocumentUri = new("https://example.test/guide/README.md"),
            Width = 380,
            Height = 155,
            Configuration = new MarkdownConfiguration
            {
                LinkTokenPatterns = new[] { new MarkdownLinkTokenPattern("person:*", new MarkdownInlineTokenStyle { Icon = bitmap }) },
                InlineTokens = new Dictionary<string, MarkdownInlineToken> { ["last"] = new("Sam") { Style = new() { Icon = other } } },
                OpenImageAsync = (request, _) =>
                {
                    loaded.Add(request.Address);
                    return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.LoadedLinkIcon(bitmap.Image!) is not null, () => "The visible badge did not load its bitmap.");
        Check(loaded is ["people.png"], "The badge bitmap loaded twice or an offscreen token loaded eagerly.");
        var last = reader.Session.Document.Parts[^1];
        var bounds = reader.Layout!.CellBounds(last);
        reader.Reveal(last.Start);
        await WaitFor(() => reader.LoadedLinkIcon(other.Image!) is not null, () => "Revealing the last row did not load its bitmap.");
        Check(
            loaded is ["people.png", "other.png"] && reader.Layout!.CellBounds(last) == bounds,
            "Loading an offscreen token changed the table geometry or repeated the image request.");
    }
}
