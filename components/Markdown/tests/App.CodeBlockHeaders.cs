// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task EditBlockLabels(MarkdownEditor editor)
    {
        const string source = "Before\r\n\r\n- Snippet\r\n\r\n  > ~~~~cs numbered  \r\n  > return 1;\r\n  > ~~~~\r\n\r\n"
                              + "> [!TIP]\r\n> > Inside\r\n\r\n~~~\r\nother\r\n~~~";
        var config = new MarkdownConfiguration { CodeHighlighter = new LexillaCodeHighlighter() };
        editor.Configuration = config;
        editor.LoadSource(source);
        var session = editor.Session;
        var body = session.Document.Text;
        session.Select(5, 1);
        var selection = session.Selection;
        const string inputId = "CodeLanguageInput";

        T? Popup<T>(string id)
            where T : FrameworkElement
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot).SelectMany(p => Visuals<T>(p.Child))
                .FirstOrDefault(e => AutomationProperties.GetAutomationId(e) == id);
        }

        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
        await WaitFor(
            () => editor.CodeHeaders.Count == 2 && editor.AlertTypeButtons.Count() == 1, () => "The editable block labels were missing.");
        var button = editor.CodeHeaders.Single(h => h.Target?.FenceInfo == "cs").LanguageButton;
        Check(
            peer.GetChildren().Contains(FrameworkElementAutomationPeer.CreatePeerForElement(button))
            && AutomationProperties.GetName(editor.CodeHeaders.Single(h => string.IsNullOrEmpty(h.Target?.FenceInfo)).LanguageButton)
            == "Change code language, Plain text", "An editable language was missing from automation or the blank fence.");
        Invoke(button);
        await WaitFor(() => Popup<TextBox>(inputId)?.IsLoaded == true, () => "Invoking the language header did not open its picker.");
        var field = Popup<TextBox>(inputId)!;
        var choices = Popup<ListView>("CodeLanguageChoices")!;
        var apply = Popup<Button>("ApplyCodeLanguage")!;
        Check(
            field.Text == "cs"
            && (string?)choices.SelectedItem == "C#"
            && choices.Items.Contains("JSON")
            && choices.Items.Contains("Plain text"), "The picker lost the authored alias or its provider's language list.");
        field.Text = "not a tag";
        await WaitFor(() => !apply.IsEnabled, () => "Apply stayed enabled for a language containing whitespace.");
        Check(editor.Text == source && !session.CanUndo, "An invalid edit altered the fence.");
        field.Text = "mermaid";
        await WaitFor(() => apply.IsEnabled, () => "A valid custom language could not be applied.");
        Invoke(apply);

        string WithLanguage(string lang)
        {
            return source.Replace("~~~~cs ", "~~~~" + lang + " ", StringComparison.Ordinal);
        }

        await WaitFor(
            () => editor.Text == WithLanguage("mermaid") && Popup<TextBox>(inputId) is null,
            () => "Applying a custom language changed the wrong block or left its picker open.");
        Check(
            session.Document.Text == body
            && session.Selection == selection
            && editor.Layout!.Boxes.Single(b => b.Part.FenceInfo == "mermaid").CodeSpans.Length == 0,
            "Changing a language lost code, directed selection, or retained the previous highlighter.");
        editor.Undo();
        Check(
            editor.Text == source
            && !session.CanUndo
            && session.Selection == selection
            && editor.Layout!.Boxes.Single(b => b.Part.FenceInfo == "cs").CodeSpans.Length > 0,
            "Undo lost the exact source, selection or syntax colors.");
        editor.Redo();
        Check(editor.Text == WithLanguage("mermaid") && session.Selection == selection, "Redo did not restore the language.");
        editor.Undo();

        Invoke(editor.CodeHeaders.Single(h => h.Target?.FenceInfo == "cs").LanguageButton);
        await WaitFor(
            () => Popup<ListView>("CodeLanguageChoices")?.ContainerFromItem("JSON") is ListViewItem,
            () => "The supported languages were unavailable to keyboard and automation.");
        Invoke((ListViewItem)Popup<ListView>("CodeLanguageChoices")!.ContainerFromItem("JSON"));
        await WaitFor(
            () => editor.Text == WithLanguage("json") && Popup<TextBox>(inputId) is null,
            () => "Choosing JSON from the list did not relabel the clicked fence.");
        editor.Undo();
        Check(
            editor.Text == source && !session.CanUndo && session.Selection == selection,
            "Choosing a suggestion changed the selection or needed two undo steps.");

        var alert = editor.AlertTypeButtons.Single();
        Check(
            peer.GetChildren().Contains(FrameworkElementAutomationPeer.CreatePeerForElement(alert)),
            "The alert title was missing from automation.");
        Invoke(alert);
        var menu = (MenuFlyout)alert.Flyout;
        await WaitFor(() => menu.IsOpen && menu.Items.Count == 6, () => "The alert title did not open its type choices.");
        var radio = menu.Items.OfType<RadioMenuFlyoutItem>().Single(i => i.Text == "Warning");
        radio.IsChecked = true;
        menu.Hide();
        await WaitFor(() => !menu.IsOpen, () => "The alert picker did not close.");
        Check(
            editor.Text == source.Replace("[!TIP]", "[!WARNING]", StringComparison.Ordinal) && session.Selection == selection,
            "Changing the title of an alert starting with a nested quote edited the wrong block.");
        editor.Undo();
        Check(editor.Text == source && !session.CanUndo && session.Selection == selection, "Changing an alert needed more than one undo.");

        editor.SetCaretFromSourceOffset(source.IndexOf("return", StringComparison.Ordinal));
        var codeSelection = session.Selection;
        Check(
            !editor.SetCodeLanguage("cs")
            && !session.CanUndo
            && editor.SetCodeLanguage(null)
            && editor.Text == WithLanguage("text")
            && session.Selection == codeSelection, "Plain text promoted a trailing fence argument or lost the selection.");
        editor.Undo();
        config.EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        await WaitFor(() => editor.Layout is not null && editor.CodeHeaders.Count == 0, () => "The host could not hide the header.");
        Check(
            editor.ContextMenuAt(default, keyboard: true)!.Items.Any(i => AutomationProperties.GetAutomationId(i) == "CodeLanguage"),
            "The keyboard menu lost its language action when the header was hidden.");
        config.EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language;
        editor.IsReadOnly = true;
        await WaitFor(
            () => editor.CodeHeaders.Count == 1 && editor.AlertTypeButtons.Count() == 0,
            () => "Read-only surfaces exposed writable block labels.");
        Check(
            editor.CodeHeaders.All(h => h.LanguageButton.Visibility == Visibility.Collapsed)
            && !editor.SetCodeLanguage("json")
            && !editor.ContextMenuAt(default, keyboard: true)!.Items.Any(i => AutomationProperties.GetAutomationId(i) == "CodeLanguage"),
            "Read-only code was editable.");
        editor.IsReadOnly = false;
        await WaitFor(() => editor.CodeHeaders.Any(h => h.Target?.FenceInfo == "cs"), () => "The writable language picker did not return.");
        Invoke(editor.CodeHeaders.Single(h => h.Target?.FenceInfo == "cs").LanguageButton);
        await WaitFor(() => Popup<TextBox>(inputId)?.IsLoaded == true, () => "The active block's picker did not reopen.");
        Popup<TextBox>(inputId)!.Text = "discard";
        config.FormattingPolicy = new(MarkdownTextFormat.All, MarkdownBlockFormatOptions.None);
        await WaitFor(
            () => Popup<TextBox>(inputId) is null && editor.Text == source,
            () => "A policy change left a stale selection or saved its draft.");
        await WaitFor(
            () => editor.CodeHeaders.Count == 1 && editor.AlertTypeButtons.Count() == 0,
            () => "The formatting policy left an active selector.");
        Check(!editor.SetCodeLanguage("json") && !session.CanUndo, "A forbidden code edit changed the history.");
        Console.WriteLine("PASS EditableCodeLanguageAndAlertLabels");
    }

    private static void CodeLanguageSourceEdits()
    {
        var editor = new MarkdownEditor();
        var session = editor.Session;

        void Change(string before, string content, string language, string expected)
        {
            editor.LoadSource(before);
            var part = session.Document.Parts.Single(p => p.Text.Contains(content, StringComparison.Ordinal));
            session.Select(part.End, part.Start);
            var selected = session.Selection;
            var text = session.Document.Text;
            Check(
                editor.SetCodeLanguage(language)
                && editor.Text == expected
                && session.Document.Text == text
                && session.Selection == selected, $"Changing [{before}] to [{language}] produced [{editor.Text}].");
            editor.Undo();
            Check(editor.Text == before && !session.CanUndo && session.Selection == selected, "Undo lost the code markup or selection.");
            editor.Redo();
            Check(editor.Text == expected && session.Selection == selected, "Redo lost the source spelling or selection.");
        }

        Change("~~~\r\nvalue\r\n~~~", "value", "json", "~~~json\r\nvalue\r\n~~~");
        Change("~~~json\nvalue\n~~~", "value", "", "~~~\nvalue\n~~~");
        Change(">     value\r\n>     ~~~", "value", "yaml", "> ~~~~yaml\r\n> value\r\n> ~~~\r\n> ~~~~");
        Change("Intro\r\n\r\n    value\n    more\r\n    end", "value", "ruby", "Intro\r\n\r\n~~~ruby\r\nvalue\nmore\r\nend\r\n~~~");
        Change(
            "<table><tr><td><pre data-x='k'><code class='block language-js extra'>value &amp; other</code></pre></td></tr></table>",
            "value", "json",
            "<table><tr><td><pre data-x='k'><code class='block language-json extra'>value &amp; other</code></pre></td></tr></table>");
        Change(
            "<pre class='wide&#32;language-cs extra'>value</pre>", "value", "xml", "<pre class='wide&#32;language-xml extra'>value</pre>");
        Change(
            "<pre class=wide><code>value</code></pre>", "value", "python",
            "<pre class=wide><code class=\"language-python\">value</code></pre>");
        Change("<pre class='language-js'><code class=language-cs>value</code></pre>", "value", "", "<pre><code>value</code></pre>");
        Console.WriteLine("PASS CodeLanguageSourceEdits");
    }

    private static async Task ToggleCodeOption(MarkdownEditor editor, string language, string id, string label, bool expected)
    {
        var header = editor.CodeHeaders.Single(h => (h.Target?.FenceInfo ?? h.LanguageLabel.Text) == language);
        var button = header.OverflowButton;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)!;
        Check(
            AutomationProperties.GetAutomationId(button) == "CodeBlockMoreOptions"
            && button.IsTabStop
            && FrameworkElementAutomationPeer.CreatePeerForElement(editor)!.GetChildren().Contains(peer),
            "The code overflow button was missing from automation or keyboard navigation.");
        Invoke(button);
        var menu = (MenuFlyout)button.Flyout;
        var item = menu.Items.OfType<ToggleMenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == id);
        await WaitFor(() => menu.IsOpen && item.IsLoaded, () => $"The code overflow menu did not show {label}.");
        Check(
            item.Visibility == Visibility.Visible && item.Text == label && item.IsEnabled && item.IsChecked == expected,
            $"{label} was unavailable or showed the wrong state.");
        var toggle = FrameworkElementAutomationPeer.CreatePeerForElement(item)!;
        ((IToggleProvider)toggle.GetPattern(PatternInterface.Toggle)).Toggle();
        menu.Hide();
        await WaitFor(() => !menu.IsOpen, () => "The code overflow menu stayed open.");
    }

    private async Task CodeLineNumbers()
    {
        var line = string.Concat(Enumerable.Repeat("Calculate(); ", 6)) + "Finish();";
        var source = $"Notes\r\n\r\n~~~cs\r\n{line}\r\n\r\nDone();\r\n~~~\r\n\r\n~~~js\r\nNext();\r\n~~~\r\n\r\n"
                     + "<table><tr><td><pre><code class='language-json'>42</code></pre></td></tr></table>";
        var editor = new MarkdownEditor { Width = 320, Height = 520 };
        editor.LoadSource("Original");
        editor.ReplaceSource(source);
        var viewer = new MarkdownViewer { Document = editor.Document, Width = 320, Height = 520 };
        this._window.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout.Box Code(string language)
        {
            return editor.Layout!.Boxes.Single(b => b.Part.FenceInfo == language);
        }

        bool Numbered(bool enabled)
        {
            return editor.ShowCodeLineNumbers == enabled
                   && editor.Layout is not null
                   && editor.CodeHeaders.Count(h => h.Target?.Fence is not null && h.LineNumbersItem.IsChecked == enabled) == 2
                   && (Code("cs").CodeGutter.Width > 0) == enabled
                   && (Code("js").CodeGutter.Width > 0) == enabled;
        }

        await WaitFor(() => Numbered(false), () => "Line numbers were not off by default.");
        var session = editor.Session;
        var start = Code("cs").Part.Start;
        session.Select(start + 5, start);
        var selection = session.Selection;
        await ToggleCodeOption(editor, "cs", "ToggleCodeLineNumbers", "Line numbers", expected: false);
        await WaitFor(() => Numbered(true), () => "Enabling line numbers did not update both code blocks and menus.");
        var code = Code("cs");
        var metrics = code.Layout.GetLineMetrics();
        var blankTop = metrics.Take(metrics.Length - 2).Sum(m => m.Height);
        Check(
            metrics.Length > 3
            && code.CodeLineNumbers is [var first, var blank, var last]
            && Math.Abs(first - metrics[0].Baseline) <= 1
            && Math.Abs(blank - blankTop - metrics[^2].Baseline) <= 1
            && Math.Abs(last - blankTop - metrics[^2].Height - metrics[^1].Baseline) <= 1
            && Code("js").CodeLineNumbers is [var next]
            && Math.Abs(next - Code("js").Layout.GetLineMetrics()[0].Baseline) <= 1,
            "Line numbers counted a soft wrap, skipped the blank line or did not restart in the second fence.");
        Check(
            editor.Layout!.Boxes[0].CodeGutter.Width == 0
            && Code("json").CodeGutter.Width == 0
            && reader.Layout!.Boxes.All(b => b.CodeGutter.Width == 0)
            && session.Selection == selection
            && editor.Document == viewer.Document,
            "Numbering affected prose, a table cell, the viewer, the shared source or the directed selection.");

        editor.WrapCodeLines = false;
        await WaitFor(
            () => Numbered(true) && editor.CodeScrollBars.Count() == 1 && Code("cs").Layout.GetLineMetrics().Length == 3,
            () => "Turning off wrapping lost the numbered physical lines.");
        var gutter = Code("cs").CodeGutter;
        var bar = editor.CodeScrollBars.Single();
        bar.Value = bar.Maximum / 2;
        await WaitFor(() => Code("cs").CodeOffset > 0, () => "The numbered code did not scroll.");
        code = Code("cs");
        var visible = editor.Layout!.Rectangles(start, start + line.Length).ToArray();
        Check(
            code.CodeGutter == gutter
            && gutter.Right <= code.CodeViewport.Left + 1
            && code.Origin.X < gutter.Left
            && code.CodeLineNumbers.Count == 3
            && visible.Length > 0
            && visible.All(r => r.Left >= gutter.Right - 1),
            "Horizontal scrolling moved the numbers or let selected code cover the gutter.");
        await ToggleCodeOption(editor, "js", "ToggleCodeLineNumbers", "Line numbers", expected: true);
        await WaitFor(() => Numbered(false), () => "Hiding line numbers left a gutter or a checked menu item.");
        Check(
            !editor.WrapCodeLines
            && session.Selection == selection
            && editor.Text == source
            && editor.Undo()
            && editor.Text == "Original"
            && !session.CanUndo, "Toggling line numbers affected word wrap, the selection or undo history.");
    }

    private async Task ViewerCodeLineNumbers()
    {
        const string body = "Start();\r\n\r\n    Finish();";
        const string source = "~~~cs\r\n" + body + "\r\n~~~\r\n\r\n~~~js\r\nNext();\r\n~~~";
        string? copied = null;
        var configuration = new MarkdownConfiguration
        {
            CopyCode = text =>
            {
                copied = text;
                return true;
            }
        };
        var editor = new MarkdownEditor { Configuration = configuration, Text = source, Width = 340, Height = 320 };
        var viewer = new MarkdownViewer { Configuration = configuration, Document = editor.Document, Width = 340, Height = 320 };
        this._window.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);

        static bool Numbered(MarkdownEditor surface, bool enabled)
        {
            return surface.Layout?.Boxes.Count(b => b.Part.Fence is not null && (b.CodeGutter.Width > 0) == enabled) == 2;
        }

        bool ViewerMenus(bool visible)
        {
            var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            return reader.CodeHeaders.Count == 2 && reader.CodeHeaders.All(h => h.OverflowButton.Visibility == visibility);
        }

        await WaitFor(
            () => editor.CodeHeaders.Count == 2 && ViewerMenus(false) && Numbered(editor, false) && Numbered(reader, false),
            () => "The viewer exposed line numbers or an overflow menu by default.");
        Check(
            !viewer.ShowCodeLineNumbers
            && !viewer.CanToggleCodeLineNumbers
            && !editor.ShowCodeLineNumbers
            && editor.CanToggleCodeLineNumbers, "The editor and viewer lost their independent line-number defaults.");

        viewer.ShowCodeLineNumbers = true;
        await WaitFor(() => ViewerMenus(false) && Numbered(reader, true), () => "Forced viewer numbers required an overflow menu.");
        var headers = configuration.ViewerCodeBlockHeader;
        configuration.ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        await WaitFor(
            () => reader.CodeHeaders.Count == 0 && Numbered(reader, true), () => "Hiding the viewer headers also hid the line numbers.");
        configuration.ViewerCodeBlockHeader = headers;
        viewer.CanToggleCodeLineNumbers = true;
        await WaitFor(
            () => ViewerMenus(true)
                  && reader.CodeHeaders.All(h => h.LineNumbersItem.IsChecked && h.WrapItem.Visibility == Visibility.Collapsed),
            () => "The viewer failed to expose only the checked Line numbers option.");
        await ToggleCodeOption(reader, "cs", "ToggleCodeLineNumbers", "Line numbers", expected: true);
        await WaitFor(
            () => !viewer.ShowCodeLineNumbers
                  && Numbered(reader, false)
                  && ViewerMenus(true)
                  && reader.CodeHeaders.All(h => !h.LineNumbersItem.IsChecked),
            () => "The first menu did not turn off both viewer gutters and update the public setting.");
        await ToggleCodeOption(reader, "js", "ToggleCodeLineNumbers", "Line numbers", expected: false);
        await WaitFor(
            () => viewer.ShowCodeLineNumbers
                  && Numbered(reader, true)
                  && ViewerMenus(true)
                  && reader.CodeHeaders.All(h => h.LineNumbersItem.IsChecked),
            () => "The second menu did not restore both viewer gutters and checked states.");
        Invoke(reader.CodeHeaders.Single(h => h.LanguageLabel.Text == "cs").CopyButton);
        await WaitFor(() => copied == body, () => $"Copy changed the numbered code or its line endings: [{copied}]");
        viewer.CanToggleCodeLineNumbers = false;
        await WaitFor(
            () => ViewerMenus(false) && viewer.ShowCodeLineNumbers && Numbered(reader, true),
            () => "Disabling viewer toggles left the overflow menu or removed forced numbering.");
        var children = FrameworkElementAutomationPeer.CreatePeerForElement(reader)!.GetChildren();
        Check(
            reader.CodeHeaders.All(h => !children.Contains(FrameworkElementAutomationPeer.CreatePeerForElement(h.OverflowButton)!)),
            "The disabled viewer overflow menu was still available through automation.");
        Check(
            Numbered(editor, false) && !editor.ShowCodeLineNumbers && editor.Document == viewer.Document && editor.Text == source,
            "Viewer line-number settings propagated to the editor or changed the shared document.");

        editor.CanToggleCodeLineNumbers = false;
        await WaitFor(
            () => editor.CodeHeaders.Count == 2
                  && editor.CodeHeaders.All(h =>
                      h.LineNumbersItem.Visibility == Visibility.Collapsed
                      && h.WrapItem.Visibility == Visibility.Visible
                      && h.OverflowButton.Visibility == Visibility.Visible),
            () => "Disabling editor line-number toggles hid Word wrap or left Line numbers visible.");
        await ToggleCodeOption(editor, "cs", "ToggleCodeWrap", "Word wrap", expected: true);
        await WaitFor(() => !editor.WrapCodeLines && Numbered(reader, true), () => "Word wrap stopped working independently.");

        configuration.ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        viewer.Text = "~~~cs\r\nx\r\n~~~";
        viewer.ShowCodeLineNumbers = false;
        await WaitFor(
            () => reader.Layout?.Boxes.Count == 1 && reader.CodeHeaders.Count == 0 && reader.ViewerContentSize.Width > 0,
            () => "The headerless viewer did not measure the short fence.");
        var width = reader.ViewerContentSize.Width;
        viewer.ShowCodeLineNumbers = true;
        await WaitFor(
            () => reader.ViewerContentSize.Width > width && reader.Layout!.Boxes[0].CodeGutter.Width > 0,
            () => "Numbering did not increase the intrinsic width of a short headerless fence.");
        viewer.ShowCodeLineNumbers = false;
        await WaitFor(
            () => Math.Abs(reader.ViewerContentSize.Width - width) < 1,
            () => "The headerless viewer retained the gutter width after numbering was hidden.");
    }

    private async Task CodeLineWrapping()
    {
        var prose = string.Join(" ", Enumerable.Repeat("Count the flowers along the path.", 3));
        var line = string.Concat(Enumerable.Repeat("Calculate(); ", 5)) + "Finish();";
        var source = $"{prose}\r\n\r\n~~~cs\r\n{line}\r\n~~~\r\n\r\n~~~js\r\n{line}\r\n~~~";
        var configuration = new MarkdownConfiguration();
        var editor = new MarkdownEditor { Configuration = configuration, Width = 320, Height = 480 };
        editor.LoadSource(source);
        var viewer = new MarkdownViewer { Configuration = configuration, Document = editor.Document, Width = 320, Height = 480 };
        this._window.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);

        bool Ready()
        {
            return editor.Layout is not null && editor.CodeHeaders.Count == 2;
        }

        static int Lines(MarkdownCanvasLayout.Box box)
        {
            return box.Layout.GetLineMetrics().Length;
        }

        MarkdownCanvasLayout.Box Code(string language)
        {
            return editor.Layout!.Boxes.Single(b => b.Part.FenceInfo == language);
        }

        await WaitFor(() => Ready() && reader.CodeHeaders.Count == 2, () => "The two fences did not load in both controls.");
        var wrapped = Lines(Code("cs"));
        var proseLines = Lines(editor.Layout!.Boxes[0]);
        var viewerLines = Lines(reader.Layout!.Boxes.Single(b => b.Part.FenceInfo == "cs"));
        Check(
            editor.WrapCodeLines
            && wrapped > 1
            && viewerLines > 1
            && proseLines > 1
            && !editor.CodeScrollBars.Any()
            && editor.CodeHeaders.All(h => h.OverflowButton.Visibility == Visibility.Visible && h.WrapItem.IsChecked)
            && reader.CodeHeaders.All(h => h.OverflowButton.Visibility == Visibility.Collapsed),
            "Long lines did not wrap by default or the viewer exposed the editor toggle.");

        var session = editor.Session;
        var start = Code("cs").Part.Start;
        session.Select(start + 5, start);
        var selected = session.Selection;
        await ToggleCodeOption(editor, "cs", "ToggleCodeWrap", "Word wrap", expected: true);
        await WaitFor(
            () => Ready()
                  && !editor.WrapCodeLines
                  && editor.CodeScrollBars.Count(b => b.IsLoaded && b.ActualWidth > 0) == 2
                  && Lines(Code("cs")) == 1
                  && Lines(Code("js")) == 1
                  && editor.CodeHeaders.All(h => !h.WrapItem.IsChecked), () => "Toggling one fence did not unwrap both code blocks.");
        Check(
            editor.Document == viewer.Document
            && session.Selection == selected
            && !session.CanUndo
            && Lines(editor.Layout!.Boxes[0]) == proseLines
            && !reader.CodeScrollBars.Any()
            && Lines(reader.Layout!.Boxes.Single(b => b.Part.FenceInfo == "cs")) == viewerLines,
            "Unwrapping changed the selection, history, prose or viewer.");

        var bar = editor.CodeScrollBars.OrderBy(b => b.TransformToVisual(editor).TransformPoint(default).Y).First();
        Check(
            AutomationProperties.GetAutomationId(bar) == "MarkdownCodeScrollBar"
            && bar.Orientation == Orientation.Horizontal
            && bar.Maximum > 0
            && bar.Visibility == Visibility.Visible, "The overflowing code did not expose a horizontal scroll bar.");
        var middle = bar.Maximum / 2;
        bar.Value = middle;
        await WaitFor(
            () => Math.Abs(Code("cs").CodeOffset - middle) <= 1 && Code("js").CodeOffset == 0,
            () => "Scrolling one code block did not move its text independently of the identical second block.");
        editor.FocusDocument();
        var finish = source.IndexOf("Finish", StringComparison.Ordinal);
        editor.SetCaretFromSourceOffset(finish);
        await WaitFor(() => Code("cs").CodeOffset > middle, () => "The editor did not reveal the offscreen caret.");
        var layout = editor.Layout!;
        var caret = layout.Caret(session.Document, session.Selection.Active);
        var viewport = Code("cs").CodeViewport;
        Check(
            caret.X >= viewport.Left
            && caret.X <= viewport.Right + 1
            && layout.Hit(new(caret.X, caret.Y + caret.Height / 2)).Position == session.Selection.Active,
            "The scrolled caret and code hit test disagreed.");
        session.Replace("New");
        Check(
            editor.Text == source.Insert(finish, "New") && editor.Undo() && editor.Text == source && !session.CanUndo,
            "Editing scrolled code inserted text at the wrong position or required extra undo steps.");

        editor.Width = 1000;
        await WaitFor(
            () => Ready() && editor.ActualWidth == 1000 && !editor.CodeScrollBars.Any() && Code("cs").CodeOffset == 0,
            () => "Widening the editor left a scroll bar or offset on code that fits.");
        editor.Width = 320;
        await WaitFor(() => Ready() && editor.CodeScrollBars.Count() == 2, () => "Narrowing the editor lost the code scroll bars.");
        await ToggleCodeOption(editor, "js", "ToggleCodeWrap", "Word wrap", expected: false);
        await WaitFor(
            () => Ready()
                  && editor.WrapCodeLines
                  && !editor.CodeScrollBars.Any()
                  && Lines(Code("cs")) == wrapped
                  && Code("cs").CodeOffset == 0
                  && editor.CodeHeaders.All(h => h.WrapItem.IsChecked),
            () => "Re-enabling wrap did not restore the original lines and text origin.");
        Check(session.CanRedo && editor.Redo() && editor.Text == source.Insert(finish, "New"), "Toggling wrap lost the redo history.");

        editor.WrapCodeLines = false;
        editor.LoadSource($"~~~cs\r\n{line}\r\nx\r\n{line}   \r\n~~~");
        await WaitFor(
            () => editor.CodeHeaders.Count == 1 && editor.CodeScrollBars.Count() == 1 && Lines(Code("cs")) == 3,
            () => "Setting WrapCodeLines did not preserve the three physical code lines.");
        editor.FocusDocument();
        var first = Code("cs").Part.Start;
        var last = first + line.Length + 3;
        session.Select(first, first);
        Check(
            editor.HandleKey(VirtualKey.End, false, false) && session.Selection.Active == first + line.Length && Code("cs").CodeOffset > 0,
            "End stopped at the viewport edge.");
        Check(
            editor.HandleKey(VirtualKey.Down, false, false) && Code("cs").CodeOffset == 0,
            $"Moving to a short line left a horizontal offset of {Code("cs").CodeOffset}.");
        Check(
            editor.HandleKey(VirtualKey.Down, false, false) && session.Selection.Active == last + line.Length,
            $"Moving past a short line reached {session.Selection.Active} instead of {last + line.Length}.");
        Check(
            editor.HandleKey(VirtualKey.End, false, false)
            && session.Selection.Active == Code("cs").Part.End
            && editor.Layout!.VisibleCaret(session.Document, session.Selection.Active).Width > 0
            && !editor.Layout.Rectangles(first, first + 1).Any(), "The scrolled viewport lost trailing spaces or exposed clipped text.");
        Check(
            editor.HandleKey(VirtualKey.Home, false, true)
            && session.Selection.Active == last
            && session.Selection.Anchor == Code("cs").Part.End
            && Code("cs").CodeOffset == 0, "Shift+Home did not select back to the physical line start.");
        session.Select(last, last);
        editor.CodeScrollBars.Single().Value = 80;
        Check(editor.HandleKey(VirtualKey.Home, false, false) && Code("cs").CodeOffset == 0, "Home left the caret scrolled out of view.");
        editor.HandleKey(VirtualKey.End, false, false);
        editor.FontSize += 1;
        await WaitFor(
            () => editor.Layout is { } updated
                  && Code("cs").CodeOffset > 0
                  && updated.VisibleCaret(session.Document, last + line.Length + 3).Width > 0,
            () => "Changing font size hid the code caret.");

        var distant = string.Concat(Enumerable.Repeat("Another paragraph.\r\n\r\n", 300));
        editor.LoadSource($"{distant}~~~cs\r\n{line}\r\n~~~");
        await WaitFor(() => editor.Layout is not null && session.Document.UseViewport, () => "The distant code document did not load.");
        Check(editor.RevealMatch(editor.FindAll("Finish").Single()), "The distant match could not be selected.");
        await WaitFor(
            () => Code("cs").CodeOffset > 0 && editor.Layout!.Rectangles(session.Selection.Start, session.Selection.End).Any(),
            () => "Searching an unrealized fence left the match offscreen.");
    }

    private async Task PlainCodeBlockHeaders()
    {
        const string code = "if (ready)\r\n\r\n    Go();";
        const string source = "Notes\r\n\r\n> ~~~csharp numbered\r\n> if (ready)\r\n>\r\n>     Go();\r\n> ~~~\r\n\r\n"
                              + "    indented\r\n\r\n~~~\r\n~~~\r\n\r\n<table><tr><td><pre><code class='language-json'>{&quot;k&quot;:1}</code></pre></td></tr></table>";
        string? copied = null;
        var config = new MarkdownConfiguration
        {
            CopyCode = value =>
            {
                copied = value;
                return true;
            }
        };
        var editor = new MarkdownEditor { Configuration = config, Width = 420, Height = 240 };
        editor.LoadSource("Original");
        editor.ReplaceSource(source);
        var snapshot = editor.Document;
        var reader = new MarkdownViewer { Document = snapshot, Configuration = config, Width = 420, Height = 240 };
        this._window.Content = new StackPanel { Children = { reader, editor } };

        MarkdownCodeBlockHeader[] Headers(FrameworkElement element)
        {
            return Visuals<MarkdownCodeBlockHeader>(element).ToArray();
        }

        MarkdownCodeBlockHeader Named(FrameworkElement element, string language)
        {
            return Headers(element).Single(h => h.LanguageLabel.Text == language);
        }

        await WaitFor(
            () => Headers(reader) is { Length: 4 } items && items.All(h => h.ActualWidth > 0) && editor.CodeHeaders.Count == 4,
            () => $"Missing code block headers (viewer {Headers(reader).Length}, editor {editor.CodeHeaders.Count}).");
        var main = await WaitForReader(reader);
        var language = Named(reader, "csharp");

        MarkdownCanvasLayout.Box Row()
        {
            return main.Layout!.Boxes.Single(b => b.Part.Text.Contains("Go();"));
        }

        var row = Row().Part;
        var bounds = main.Layout!.CodeHeaders.Single(h => h.Part == row).Bounds;
        var quote = main.Layout.BlockBounds(row.Quote!);
        Check(
            Headers(editor).All(h => h.CopyButton.Visibility == Visibility.Collapsed)
            && Headers(reader).Count(h => h.CopyButton.IsEnabled) == 3
            && language.LanguageLabel.ActualWidth > 0
            && language.CopyButton.TransformToVisual(language).TransformPoint(default).X > language.ActualWidth / 2
            && bounds.Bottom <= Row().Origin.Y
            && quote.Top <= bounds.Top, "The code header crossed the code text or enclosing quote.");

        double ButtonRightInset()
        {
            return Row().Bounds.Right
                   - (Canvas.GetLeft(language)
                      + language.CopyButton.TransformToVisual(language).TransformPoint(default).X
                      + language.CopyButton.ActualWidth);
        }

        var inset = ButtonRightInset();
        Check(inset >= 0 && inset <= 24, $"The copy button was {inset} DIPs inside the panel.");
        reader.Width = 270;
        await WaitFor(
            () => reader.ActualWidth == 270 && Math.Abs(ButtonRightInset() - inset) <= 1.5,
            () => "Copy did not stay aligned after resize.");
        Invoke(language.CopyButton);
        await WaitFor(() => copied is not null, () => "The viewer Copy action did not reach the host.");
        Check(copied == code, $"Copy changed indentation, line endings, or quote markers: [{copied}]");
        var feedback = (TextBlock)language.FindName("CopyLabel");
        Check(feedback.Text == "Copied", "A successful copy had no confirmation.");
        var copy = config.CopyCode;
        config.CopyCode = _ => false;
        Invoke(language.CopyButton);
        await WaitFor(() => feedback.Text == "Copy", () => "An unsuccessful copy still showed a success confirmation.");
        config.CopyCode = copy;
        Invoke(Named(reader, "json").CopyButton);
        await WaitFor(() => copied == "{\"k\":1}", () => "The nested HTML code button copied another block.");
        main.Session.Select(row.Start, row.End);
        var selected = main.FindSelection();
        Check(
            selected.Contains("Go();") && !selected.Contains("csharp") && !selected.Contains("Copy"),
            "The native text included header controls.");
        var session = editor.Session;
        session.Select(4, 1);
        var directed = session.Selection;
        config.ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        await WaitFor(() => Headers(reader).Length == 0 && main.Layout?.Boxes.Count > 0, () => "The viewer header did not disappear.");
        Check(
            main.FindSelection() == selected && Row().Part == row && Headers(editor).Length == 4,
            "Hiding the viewer header replaced the native selection or changed the editor.");
        config.ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language;
        await WaitFor(() => Headers(reader).Length == 2, () => "The viewer language rows did not return.");
        Check(Headers(reader).All(h => h.CopyButton.Visibility == Visibility.Collapsed), "An unlabeled block left an empty language row.");
        config.EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.CopyButton;
        await WaitFor(
            () => editor.CodeHeaders.Count == 4 && editor.CodeHeaders.All(h => h.LanguageLabel.Text == ""),
            () => "The editor did not switch to Copy only.");
        var editorCopy = editor.CodeHeaders[0].CopyButton;
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
        Check(
            peer.GetChildren().Contains(FrameworkElementAutomationPeer.CreatePeerForElement(editorCopy))
            && AutomationProperties.GetName(editorCopy) == "Copy code"
            && editorCopy.IsTabStop, "The editor Copy button was absent from automation or keyboard navigation.");
        copied = null;
        Invoke(editorCopy);
        await WaitFor(() => copied == code, () => "Editor and viewer copied different code.");
        Check(
            editor.Text == source
            && editor.Document == snapshot
            && reader.Document == snapshot
            && session.Selection == directed
            && session.CanUndo, "Copy or a setting change mutated the document or selection.");
        config.EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        await WaitFor(
            () => editor.CodeHeaders.Count == 0 && editor.Layout is not null, () => "The hidden editor header still occupied space.");
        editor.Undo();
        Check(editor.Text == "Original" && !session.CanUndo, "Header presentation created an undo entry.");
        Console.WriteLine("PASS PlainCodeBlockHeaders");
    }
}
