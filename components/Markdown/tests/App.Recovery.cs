// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string FailureSample = "# Heading\n\n**broken**\n\nlast";
    private const string HiddenHeader = "---\nsecret: 1\n---\n\n";

    private async Task RecoveryHostCallbacks(MarkdownEditor view)
    {
        var config = new MarkdownConfiguration { ShowRecoveryNotifications = false, EmojiProvider = new StarEmojiProvider() };
        view.Configuration = config;
        view.LoadSource(":broken:");
        Check(
            view.Diagnostics.Single().Operation == "ResolveEmoji" && view.Text == ":broken:",
            "Failed emoji provider lost source or diagnostic.");
        view.LoadSource("");
        var s = view.Session;
        s.Recovery.Probe = (op, _) =>
        {
            if (op is "Replace" or "LiteralInput")
            {
                throw new InvalidOperationException();
            }
        };
        view.Input.Text = "failed";
        view.FlushInput();
        Check(
            view.Input.Text == ""
            && view.Text == ""
            && !s.CanUndo
            && view.Diagnostics.Single().Recovery == MarkdownRecovery.Rejected
            && !Visuals<InfoBar>(view).Any(b => b.IsOpen), "Input failed twice and was retained or changed the document.");
        s.Recovery.Probe = null;
        var notified = false;
        view.DocumentChanged += (_, _) => throw new InvalidOperationException();
        view.DocumentChanged += (_, _) => notified = true;
        view.Failed += (_, _) => throw new InvalidOperationException();
        var reported = new List<MarkdownDiagnostic>();
        view.Failed += (_, e) => reported.Add(e.Diagnostic);
        view.Input.Text = "safe";
        view.FlushInput();
        Check(
            view.Text == "safe" && notified && reported.Single().Operation == "DocumentChanged" && view.Document.Text == view.Text,
            "Subscriber failure prevented publication, or rejected text replayed.");
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(view)!;
        s.Recovery.Probe = (op, _) =>
        {
            if (op == "Automation")
            {
                throw new InvalidOperationException();
            }
        };
        var result = await Task.Run(() =>
        {
            try
            {
                return peer.OnUI(() => 0);
            }
            catch (System.Runtime.InteropServices.COMException error)
            {
                return error.HResult;
            }
        });
        s.Recovery.Probe = null;
        Check(
            result == unchecked((int)0x80040201) && reported[^1].Stage == MarkdownFailureStage.Automation,
            "An automation error escaped its adapter.");
        var log = new MarkdownRecoveryLog();
        config = new()
        {
            CodeHighlighter = new TestHighlighter(_ => throw new InvalidOperationException()),
            ResolveResource = _ => throw new InvalidOperationException(),
            HandleLink = _ => throw new InvalidOperationException(),
            OpenImageAsync = (_, _) => throw new InvalidOperationException(),
            MeasureImage = _ => throw new InvalidOperationException(),
        };
        await MarkdownMedia.ActivateLinkAsync("#local", null, config, _ => throw new InvalidOperationException(), log);
        Check(config.HighlightCode("cs", "true", log).Length == 0, "Throwing classifier produced colors.");
        var picture = new MarkdownImageSource("bad", "label", Width: "55");
        var request = MarkdownMedia.ImageRequest(picture, null, null, config, log);
        try
        {
            using var stream = await MarkdownMedia.OpenImageDataAsync(request, config.OpenImageAsync, default, log);
        }
        catch (InvalidOperationException)
        {
        }

        Check(
            picture.Measure(null, 300, 40, measure: config.MeasureImage, recovery: log).Width == 55,
            "Failed image measurement lost default width.");
        Check(
            log.Items.Count == 5
            && log.Items.All(d => d.Stage == MarkdownFailureStage.Host)
            && log.Items.Select(d => d.Operation).ToHashSet().SetEquals(
                new[] { "ResolveResource", "ActivateLink", "OpenImageAsync", "MeasureImage", "HighlightCode" }),
            "Missing or repeated callback reports " + string.Join(", ", log.Items));
        Check(
            MarkdownCanvasDocument.UnparsedBodyStart(HiddenHeader + "body") == HiddenHeader.Length
            && MarkdownCanvasDocument.UnparsedBodyStart("---\r\nx: y\r\n...\r\n\r\nbody") == "---\r\nx: y\r\n...\r\n\r\n".Length
            && MarkdownCanvasDocument.UnparsedBodyStart("---\nbody") == 0, "Unparsed metadata boundary was incorrect.");
    }

    private async Task RecoverySurfaces(MarkdownEditor view)
    {
        var s = view.Session;
        var offset = FailureSample.IndexOf("**", StringComparison.Ordinal);
        var reported = new List<MarkdownFailureEventArgs>();
        var resets = 0;
        view.Failed += (_, args) => reported.Add(args);
        view.DiagnosticsChanged += (_, _) => resets++;
        s.Recovery.Probe = (op, at) =>
        {
            if (op == "ProjectBlock" && at == offset)
            {
                throw new InvalidOperationException("secret");
            }
        };
        view.LoadSource(FailureSample);
        var raw = s.Document.Parts.Single(p => p.Kind == CanvasParagraphKind.Source);
        Check(
            raw.Text == "**broken**"
            && s.Document.Parts.Count == 3
            && s.Document.Parts[0].Text == "Heading"
            && view.Diagnostics.Single() is { Recovery: MarkdownRecovery.BlockSource, SourceLength: 10 } item
            && item.SourceStart == offset
            && reported.Count == 1
            && resets >= 1, "Projection fallback lost neighboring text or its source range.");
        s.Recovery.Probe = null;
        s.Select(raw.Start, raw.End);
        s.Replace("**fixed**", typing: true);
        Check(
            view.Text == FailureSample.Replace("broken", "fixed") && s.Document.Parts[1].Text == "fixed" && view.Diagnostics.Count == 0,
            "Raw source could not be corrected in place: " + view.Text);
        s.Undo(false);
        Check(view.Text == FailureSample && s.Document.Parts[1].Text == "broken", "Undo did not retry the repaired projection.");

        view.Configuration = new() { FrontMatterVisibility = MarkdownFrontMatterVisibility.None };
        s.Recovery.Probe = (op, _) =>
        {
            if (op == "ProjectDocument")
            {
                throw new InvalidOperationException();
            }
        };
        view.LoadSource(HiddenHeader + FailureSample);
        Check(
            s.Document.IsSourceFallback
            && s.Document.Text == FailureSample
            && view.Diagnostics.Single().Recovery == MarkdownRecovery.DocumentSource,
            "Projection exposed hidden metadata or lost body text: " + s.Document.Text);
        s.Recovery.Probe = null;
        view.RefreshRendering();
        Check(
            !s.Document.IsSourceFallback
            && s.Document.Parts.Count == 3
            && view.Diagnostics.Count == 0
            && view.Text == HiddenHeader + FailureSample, "Retry changed the source.");
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "No layout after retry.");

        var draws = 0;
        s.Recovery.Probe = (op, at) =>
        {
            if (op == "DrawBlock" && at == HiddenHeader.Length + offset && s.Document.Parts[1].Kind != CanvasParagraphKind.Source)
            {
                draws++;
                throw new InvalidOperationException();
            }
        };
        view.RefreshRendering();
        await WaitFor(
            () => s.Document.Parts[1].Kind == CanvasParagraphKind.Source && view.Layout?.Boxes.Count == 3,
            () => $"Draw recovery failed after {draws} faults: {string.Join(", ", view.Diagnostics)}");
        Check(
            draws == 2 && !view.UsingSourceSurface && view.Diagnostics.Any(d => d.Recovery == MarkdownRecovery.BlockSource),
            "Draw retries were unbounded or replaced the whole document.");
        var layouts = 0;
        s.Recovery.Probe = (op, _) =>
        {
            if (op == "LayoutDocument")
            {
                layouts++;
                throw new InvalidOperationException();
            }
        };
        view.RefreshRendering();
        await WaitFor(() => view.UsingSourceSurface, () => "No independent surface after " + layouts + " layout faults.");
        var box = Visuals<TextBox>(view).Single(b => b.AcceptsReturn && b.Text.ReplaceLineEndings("\n") == FailureSample);
        Check(layouts == 2 && view.Diagnostics.Any(d => d.Recovery == MarkdownRecovery.DocumentSource), "Layout retry was unbounded.");
        box.Text = "repair";
        await WaitFor(() => view.Text == HiddenHeader + "repair", () => "Raw edit damaged metadata: " + view.Text);
        s.Recovery.Probe = null;
        view.RefreshRendering();
        s.Undo(false);
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "Retry did not restore the canvas.");
        Check(view.Text == HiddenHeader + FailureSample && !view.UsingSourceSurface && !s.CanUndo, "Safe-mode undo or retry lost source.");
    }

    private async Task RecoveryViewer()
    {
        var viewer = new MarkdownViewer
        {
            Width = 440, Height = 280, Configuration = new() { FrontMatterVisibility = MarkdownFrontMatterVisibility.None }
        };
        this._window.Content = viewer;
        var viewport = await WaitForReader(viewer);

        string[] Runs()
        {
            return viewport.Session.Document.Parts.Select(p => p.Text).ToArray();
        }

        var offset = FailureSample.IndexOf("**", StringComparison.Ordinal);
        var faults = 0;
        viewer.Recovery.Probe = (op, at) =>
        {
            if (op == "ProjectBlock" && at == offset)
            {
                faults++;
                throw new InvalidOperationException();
            }
        };
        viewer.Text = FailureSample;
        Check(
            faults == 1
            && Runs().Contains("**broken**")
            && Runs().Contains("last")
            && Runs().Length == 3
            && viewer.Diagnostics.Single().SourceStart == offset, "Viewer dropped, duplicated or retried the wrong block.");
        viewer.Recovery.Probe = (op, _) =>
        {
            if (op == "ProjectDocument")
            {
                throw new InvalidOperationException();
            }
        };
        viewer.Text = HiddenHeader + FailureSample;
        Check(
            Runs().Single() == FailureSample && viewer.Diagnostics.Single().Recovery == MarkdownRecovery.DocumentSource,
            "Native viewer fallback displayed hidden data.");
        viewer.Recovery.Probe = null;
        viewer.RefreshRendering();
        Check(viewer.Diagnostics.Count == 0 && Runs().Length == 3 && !Runs().Contains("**broken**"), "Viewer retry was incomplete.");

        void BrokenRenderer(object? sender, MarkdownBlockRenderingEventArgs args)
        {
            throw new InvalidOperationException("private");
        }

        viewer.BlockRendering += BrokenRenderer;
        viewer.RefreshRendering();
        await WaitFor(
            () => Runs().Length == 3 && viewer.Diagnostics.Any(d => d.Stage == MarkdownFailureStage.Host),
            () => "Host failure suppressed the built-in renderer.");
        viewer.BlockRendering -= BrokenRenderer;
        viewer.Recovery.Probe = (op, at) =>
        {
            if (op == "ProjectBlock" && at == HiddenHeader.Length + offset)
            {
                throw new InvalidOperationException();
            }
        };
        viewer.ViewportRenderingThreshold = 1;
        await WaitFor(
            () => Visuals<MarkdownEditor>(viewer).Any(v => v.Layout?.Boxes.Count == 3), () => "Viewport recovery did not lay out.");
        viewer.Document = MarkdownDocumentSnapshot.Parse(viewer.Text);
        Check(
            viewport.Session.Document.Parts[1].Kind == CanvasParagraphKind.Source
            && viewer.Diagnostics.Any(d => d.Stage == MarkdownFailureStage.Projection), "Viewport diagnostics did not reach the viewer.");
        viewer.Recovery.Probe = null;
        viewer.RefreshRendering();
        Check(
            viewport.Session.Document.Parts[1].Text == "broken" && viewer.Diagnostics.Count == 0,
            "Viewport did not retry the affected block.");

        viewer.ClearValue(FrameworkElement.HeightProperty);
        viewer.Text = string.Concat(Enumerable.Repeat("Long reply.\n\n", 80));
        this._window.Content = null;
        var page = new ScrollViewer { Width = 440, Height = 280, Content = new StackPanel { Children = { viewer } } };
        this._window.Content = page;
        await WaitFor(() => viewer.ActualHeight > 1600, () => "The page did not take ownership of the long reply.");
        viewer.Recovery.Probe = (op, _) =>
        {
            if (op == "LayoutDocument")
            {
                throw new InvalidOperationException();
            }
        };
        viewer.RefreshRendering();
        await WaitFor(
            () => viewport.UsingSourceSurface && viewer.XamlRoot is { } root && viewer.ActualHeight <= root.Size.Height + 1,
            () => "Source recovery did not restore a bounded reading area.");
        viewer.Recovery.Probe = null;
        viewer.RefreshRendering();
        await WaitFor(
            () => !viewport.UsingSourceSurface && viewer.ActualHeight > 1600 && page.ScrollableHeight > page.Height,
            () => "Retrying the renderer did not restore page scrolling.");
    }

    private static void RecoveryEdits()
    {
        var s = new MarkdownCanvasSession();
        var errors = new List<MarkdownFailureEventArgs>();
        s.Recovery.Failed = errors.Add;

        void Select(string source, string text)
        {
            s.Load(source);
            var i = s.Document.Text.IndexOf(text, StringComparison.Ordinal);
            Check(i >= 0, source);
            s.Select(i, i + text.Length);
        }

        void Restore(string original)
        {
            if (s.CanUndo)
            {
                s.Undo(false);
            }

            Check(s.Document.Source == original && !s.CanUndo && errors.Count == 0, original + " " + errors.FirstOrDefault()?.Diagnostic);
        }

        foreach (var source in new[] { "**word**", "x **word** y", "~~word~~" })
        {
            Select(source, "word");
            s.Replace(" ", typing: true);
            Check(s.Document.Source == (source.StartsWith('x') ? "x   y" : " "), s.Document.Source);
            Restore(source);
        }

        foreach (var source in new[] { "-", "- ", "*", "1. ", "text\n\n- " })
        {
            s.Load(source);
            s.Select(s.Document.Text.Length, s.Document.Text.Length);
            Check(s.ChangeQuoteDepth(false) && s.Document.Source == source.TrimEnd() + " > ", "Quote after " + s.Document.Source);
            Restore(source);
        }

        foreach (var (source, prefix, expected) in new[]
                 {
                     ("-\n  first\n- second", "1. ", "1. first\n- second"), ("1.\n   a", "- [ ] ", "- [ ] a")
                 })
        {
            s.Load(source);
            s.SetParagraphStyle(s.Document.Parts[0], prefix);
            Check(s.Document.Source == expected, "Conversion yielded " + s.Document.Source);
            Restore(source);
        }

        foreach (var source in new[] { "-\n  a\n- b", "- \n- b" })
        {
            s.Load(source);
            var last = s.Document.Parts[^1];
            s.Select(last.Start, last.Start);
            Check(s.IndentList(last, false) && s.Document.Source.EndsWith("\n  - b", StringComparison.Ordinal), s.Document.Source);
            Restore(source);
        }

        foreach (var (source, text, command) in new (string, string, Action)[]
                 {
                     ("> e\n> <b>", "e", () => s.SetParagraphStyle(s.Document.Parts[0], "## ")),
                     ("<p>a <code>b</p>", "b", () => s.ToggleStyle(MarkdownStyle.Code)),
                     ("<h1><sup>|</h1", "|", () => s.ToggleStyle(MarkdownStyle.Superscript)), ("<dl></dl><kbd>e", "e", () =>
                     {
                         s.Select(s.Document.Text.Length, s.Document.Text.Length);
                         s.BreakText(false);
                     }),
                     ("- [x]\n<kbd>", "", () => s.SetParagraphStyle(s.Document.Parts[0], "1. ")),
                 })
        {
            Select(source, text);
            command();
            Check(s.Document.Text.Contains(text, StringComparison.Ordinal), "Lost content in " + source);
            Restore(source);
        }
    }

    private static void RecoveryInterop()
    {
        var config = new MarkdownConfiguration { ResolveResource = r => r.ResolvedUri };
        var request = MarkdownMedia.Request("#setup", null, config);
        Check(MarkdownMedia.LinkDestination(request, config) == ("#setup", null), "Resolver lost the document fragment.");
        config.ResolveResource = _ => new Uri("https://example.org/other#setup");
        var target = MarkdownMedia.LinkDestination(MarkdownMedia.Request("#setup", null, config), config);
        Check(target.Fragment is null && target.External?.Host == "example.org", "An explicit redirect was ignored.");
        var provider = new LexillaCodeHighlighter();
        config.CodeHighlighter = provider;
        var code = string.Concat(Enumerable.Range(0, 400).Select(i => $"var value{i} = Compute(items[{i}], \"name\", {i});\n"));
        var spans = provider.Highlight("cs", code);
        Check(
            spans.Count > 4096 && config.HighlightCode("cs", code).SequenceEqual(spans.Take(4096)),
            "Long code lost its bounded highlight prefix.");

        var s = new MarkdownCanvasSession();
        foreach (var (html, expected, style) in new[]
                 {
                     ("price<b>($5)</b> today", "price($5) today", MarkdownStyle.Bold), ("x<b>(y)</b>z", "x(y)z", MarkdownStyle.Bold),
                     ("He said<b>\"hi\"</b>", "He said\"hi\"", MarkdownStyle.Bold), ("word<b>.</b>", "word.", MarkdownStyle.Bold),
                     ("snake<i>_case_</i>x", "snake_case_x", MarkdownStyle.Italic), ("a<del>.</del>b", "a.b", MarkdownStyle.Strike),
                 })
        {
            s.Load("");
            var fragment = new MarkdownHtmlPaste(MarkdownContentLimits.ParseHtml(html)!.DocumentNode, null);
            s.PasteBrowserMarkup(s.BrowserMarkup(fragment, null), false);
            Check(
                s.Document.Text == expected && s.Document.Parts.Single().Runs.Any(r => r.Style.HasFlag(style)),
                html + " became " + s.Document.Source + " shown as " + s.Document.Text);
            s.Undo(false);
            Check(s.Document.Source == "" && !s.CanUndo, "Paste was not one edit.");
        }

        s.SetFeatures(MarkdownFeatures.GitHub, MarkdownFeatures.GitHub & ~MarkdownFeatures.Html);
        s.Load("xz");
        s.Select(1, 1);
        var punctuation = new MarkdownHtmlPaste(MarkdownContentLimits.ParseHtml("<b>(y)</b>")!.DocumentNode, null);
        s.PasteBrowserMarkup(s.BrowserMarkup(punctuation, null), false);
        Check(s.Document.Source == "x(y)z", "Disabled HTML emitted invalid syntax at the insertion boundary: " + s.Document.Source);
        foreach (var source in new[] { "- one\n- two", "> quoted", "~~~cs\ncode\n~~~", "# title\n\n> body" })
        {
            s.Load(source);
            s.Select(0, s.Document.Text.Length);
            Check(s.Copy()?.Markdown == source, "Lost block structure in " + source + " -> " + s.Copy()?.Markdown);
        }

        s.Load("- one\n- two");
        s.Select(s.Document.Text.Length, 0);
        s.Replace("x", typing: true);
        Check(s.Document.Source == "x", "Left list scaffolding " + s.Document.Source);
        s.Undo(false);
        Check(s.Document.Source == "- one\n- two" && s.Selection.Active == 0, "List undo lost direction.");
        const string mixed = "Some **bold**\n\n- a\n- b\n\n> Q\n\n~~~cs\nx\n~~~\n\n| A | B |\n|---|---|\n| a | b |\n\nFinal paragraph.";
        s.Load(mixed);
        s.Select(5, s.Document.Text.IndexOf("paragraph", StringComparison.Ordinal));
        s.Delete(true);
        Check(s.Document.Source == "Some paragraph.", "Left structure " + s.Document.Source);
        s.Undo(false);
        Check(s.Document.Source == mixed && !s.CanUndo, "Mixed deletion was not atomic.");
    }

    private static void RecoveryTransactions()
    {
        var s = new MarkdownCanvasSession();
        s.Load("saved");
        s.Select(5, 5);
        s.Replace("!");
        s.Undo(false);
        s.Select(5, 1);
        var original = s.Document;
        var selection = s.Selection;
        var changes = 0;
        var reports = 0;
        s.Changed += (_, _) => changes++;
        s.Recovery.Failed = _ =>
        {
            reports++;
            throw new InvalidOperationException("observer");
        };
        s.Recovery.Changed = () => throw new InvalidOperationException("observer");
        s.Recovery.Probe = (op, _) =>
        {
            if (op == "BeforeCommit")
            {
                throw new InvalidOperationException("secret text");
            }
        };
        s.ToggleStyle(MarkdownStyle.Bold);
        s.ToggleStyle(MarkdownStyle.Bold);
        Check(
            s.Document == original && s.Selection == selection && s.CanRedo && !s.CanUndo && changes == 0 && reports == 1,
            "Rejected draft changed selection, history or notified twice.");
        var rejected = s.Recovery.Items.Single();
        Check(
            rejected.Recovery == MarkdownRecovery.Rejected && rejected.SourceStart == 0 && !rejected.ToString().Contains("secret"),
            "Diagnostics exposed input.");
        s.Load("replacement");
        Check(s.Document == original && s.Selection == selection && s.CanRedo && changes == 0, "Rejected load discarded history.");
        s.Undo(true);
        Check(s.Document == original && s.CanRedo && changes == 0, "Rejected redo consumed history.");
        s.Recovery.Probe = null;
        s.Undo(true);
        Check(s.Document.Source == "saved!" && changes == 1 && s.Recovery.Items.Count == 0, "Redo failed after rollback.");
        s.Changed += (_, _) => throw new InvalidOperationException();
        s.Changed += (_, _) => changes++;
        s.Replace("?");
        Check(
            s.Document.Source == "saved!?" && changes == 3 && s.Recovery.Items.Single().Stage == MarkdownFailureStage.Host,
            "A subscriber rolled back a committed edit or starved the next listener.");

        foreach (var operation in new[] { "Replace", "Compose", "PasteBrowserMarkup" })
        {
            var input = new MarkdownCanvasSession();
            input.Load("");
            input.Recovery.Probe = (op, _) =>
            {
                if (op == operation)
                {
                    throw new InvalidOperationException();
                }
            };
            if (operation == "Compose")
            {
                input.BeginComposition();
                input.Compose("preview", false);
                input.Compose("# title", true);
            }
            else if (operation == "Replace")
            {
                input.Replace("# title", typing: true);
            }
            else
            {
                input.PasteBrowserMarkup("**title**", false, "# title");
            }

            Check(
                !input.IsComposing
                && input.Document.Text == "# title"
                && input.Document.Parts[0].Kind == CanvasParagraphKind.Paragraph
                && input.Recovery.Items.Single().Recovery == MarkdownRecovery.LiteralText,
                operation + " fallback " + input.Document.Source);
            input.Undo(false);
            Check(input.Document.Source == "" && !input.CanUndo, "Literal fallback was not one edit.");
        }

        var composition = new MarkdownCanvasSession();
        composition.Load("text");
        composition.Select(4, 1);
        composition.BeginComposition();
        composition.Compose("preview", false);
        composition.Recovery.Probe = (op, _) =>
        {
            if (op is "Compose" or "LiteralInput")
            {
                throw new InvalidOperationException();
            }
        };
        composition.Compose("failed", true);
        Check(
            !composition.IsComposing
            && composition.Document.Source == "text"
            && composition.Selection == new CanvasSelection(4, 1)
            && !composition.CanUndo
            && composition.Recovery.Items.Single().Recovery == MarkdownRecovery.Rejected, "Failed composition leaked preview state.");
        var reentrant = new MarkdownCanvasSession();
        reentrant.Load("original");
        reentrant.Select(0, 8);
        reentrant.Paste(
            "https://example.org", false, shouldLink: _ =>
            {
                reentrant.Load("new revision");
                return true;
            });
        Check(reentrant.Document.Source == "new revision" && !reentrant.CanUndo, "An older draft overwrote a newer load.");

        var log = new MarkdownRecoveryLog();
        for (var i = 0; i < 100; i++)
        {
            log.Report(MarkdownFailureStage.Layout, "Measure", MarkdownRecovery.Skipped, null, i, 1);
        }

        Check(log.Items.Count == 64, "Unbounded diagnostics.");
    }

    private static void RecoveryEditSequences()
    {
        const int seed = 473981;
        var random = new Random(seed);
        string[] cases =
        [
            "", "a **strong** end", "1.\n   a\n2. b", "- [x] task\n  -", "> **one**\n> two", "<p>a <code>b</p>",
            "~~~cs\n1 + 2\n~~~", "| A | B |\n|---|---|\n| a | b |", "# Title\n\n\U0001F331 garden", "<dl></dl><kbd>e"
        ];
        for (var i = 0; i < 80; i++)
        {
            var s = new MarkdownCanvasSession();
            var failures = new List<MarkdownFailureEventArgs>();
            s.Recovery.Failed = failures.Add;
            var source = cases[i % cases.Length];
            s.Load(source);
            for (var j = 0; j < 20; j++)
            {
                var end = s.Document.Text.Length + 1;
                var caret = random.Next(end);
                s.Select(caret, random.Next(3) == 0 ? random.Next(end) : caret);
                var op = random.Next(14);
                var part = s.Document.PartAt(s.Selection.Active);
                switch (op)
                {
                    case 0: s.Replace(" ", typing: true); break;
                    case 1: s.Replace("x", typing: true); break;
                    case 2: s.Delete(false, true); break;
                    case 3: s.Delete(true); break;
                    case 4: s.BreakText(false); break;
                    case 5: s.ToggleStyle(MarkdownStyle.Bold); break;
                    case 6: s.ToggleStyle(MarkdownStyle.Code); break;
                    case 7: s.ChangeQuoteDepth(random.Next(2) == 1); break;
                    case 8: s.IndentList(part, random.Next(2) == 1); break;
                    case 9: s.SetParagraphStyle(part, "1. "); break;
                    case 10: s.Replace("a\n# b", literalPaste: true); break;
                    case 11:
                        s.BeginComposition();
                        s.Compose("pre", false);
                        s.Compose("done", true);
                        break;
                    case 12: s.BreakText(true); break;
                    case 13: s.ToggleStyle(MarkdownStyle.Superscript); break;
                }

                Check(
                    failures.Count == 0
                    && s.Document.Source == s.Document.Snapshot.Text
                    && s.Selection.Start >= 0
                    && s.Selection.End <= s.Document.Text.Length,
                    $"Seed {seed}, case {i}, edit {j}, op {op}: {failures.FirstOrDefault()?.Diagnostic}");
            }

            var final = s.Document.Source;
            for (var j = 0; j < 40 && s.CanUndo; j++)
            {
                s.Undo(false);
            }

            Check(!s.CanUndo && s.Document.Source == source && failures.Count == 0, $"Undo seed {seed}, case {i}");
            for (var j = 0; j < 40 && s.CanRedo; j++)
            {
                s.Undo(true);
            }

            Check(!s.CanRedo && s.Document.Source == final && failures.Count == 0, $"Redo seed {seed}, case {i}");
        }
    }
}
