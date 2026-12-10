// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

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
