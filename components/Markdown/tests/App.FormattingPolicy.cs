// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task FormattingPolicyAndChatComposition()
    {
        var editor = this.ClipboardEditor();
        var settings = new MarkdownConfiguration();
        var policy = new MarkdownFormattingPolicy(MarkdownTextFormat.Bold, MarkdownBlockFormatOptions.BulletedLists);
        settings.FormattingPolicy = policy;
        editor.Configuration = settings;
        var s = editor.Session;
        const string original = "Before *old* and __strong__.";
        editor.LoadSource(original);
        var snapshot = editor.Document;
        var bubble = new MarkdownViewer { Document = snapshot, Configuration = settings };
        s.Select(9, 9);
        Check(
            editor.Formatting.ActiveFormats.HasFlag(MarkdownTextFormat.Italic)
            && editor.Formatting.AvailableFormats == MarkdownTextFormat.Bold,
            "The composer must report the original italic and the host's available styles independently.");
        editor.ToggleItalic();
        Check(
            !editor.HandleKey(VirtualKey.I, true, false)
            && !editor.HandleKey(VirtualKey.Number2, true, false)
            && editor.Document == snapshot
            && !s.CanUndo, "A prohibited formatting shortcut modified the document or claimed the keystroke.");
        editor.LoadSource("");
        editor.ToggleBold();
        settings.FormattingPolicy = policy with { TextFormats = MarkdownTextFormat.None };
        s.Replace("plain", typing: true);
        Check(
            editor.Text == "plain" && bubble.Document == snapshot && bubble.Text == original,
            "Changing the policy kept pending bold or changed the message bubble.");

        settings.FormattingPolicy = policy;
        foreach (var marker in new[] { "# ", "1. ", "1) " })
        {
            editor.LoadSource("");
            foreach (var c in marker + "literal")
            {
                s.Replace(c.ToString(), typing: true);
            }

            Check(
                s.Document.Parts[0].Kind == CanvasParagraphKind.Paragraph && s.Document.Text == marker + "literal",
                "A prohibited typed block style was introduced: " + editor.Text);
        }

        editor.LoadSource("");
        s.Replace("-", typing: true);
        s.Replace("item", typing: true);
        Check(s.Document.Parts[0].Item is not null, "A permitted typed bullet was lost.");
        settings.FormattingPolicy = new(MarkdownTextFormat.None, MarkdownBlockFormatOptions.None);
        foreach (var marker in new[] { "-", "+", "*" })
        {
            editor.LoadSource("");
            foreach (var c in marker + " literal")
            {
                s.Replace(c.ToString(), typing: true);
            }

            Check(
                s.Document.Parts[0].Item is null && s.Document.Text == marker + " literal",
                "A forbidden bullet was created: " + editor.Text);
        }

        settings.FormattingPolicy = policy;
        foreach (var data in new[] { Browser("<h2><i>a</i> <b>b</b></h2>"), MarkdownPackage("## _a_ **b**") })
        {
            editor.LoadSource("replace me");
            s.Select(s.Document.Text.Length, 0);
            var before = s.Selection;
            await editor.PasteAsync(data.GetView());
            Check(
                s.Document.Parts[0].Kind == CanvasParagraphKind.Paragraph
                && s.Document.Text.Trim() == "a b"
                && s.Document.Parts[0].Runs.Any(r => r.Text == "b" && r.Style.HasFlag(MarkdownStyle.Bold))
                && s.Document.Parts[0].Runs.All(r => !r.Style.HasFlag(MarkdownStyle.Italic)), "Restricted paste: " + editor.Text);
            CheckPasteUndo(editor, "replace me", before);
        }

        editor.LoadSource(original);
        s.Select(9, 3);
        var originalSelection = s.Selection;
        var clean = MarkdownFormatting.StripDisallowed(editor.Text, settings);
        Check(clean != original && editor.Text == original && !s.CanUndo, "Cleaning a copy modified the open document.");
        editor.ReplaceSource(clean);
        editor.Undo();
        Check(
            editor.Text == original && s.Selection == originalSelection && !s.CanUndo,
            "Undo lost an explicitly cleaned document or its selection.");
        this.CheckCleanedMarkdown(settings);
        Console.WriteLine("PASS FormattingPolicyAndChatComposition");
    }

    private async Task ChatMessageLifecycle()
    {
        var page = new Samples.MarkdownChatExample();
        this._window.Content = page;
        var composer = (MarkdownEditor)page.FindName("Composer");
        var send = (Button)page.FindName("Send");
        var conversation = (ListView)page.FindName("Conversation");
        await WaitFor(() => composer.IsLoaded && conversation.Items.Count == 1, () => "The sample conversation did not load.");
        await WaitFor(() => composer.Layout?.Boxes.Count == 1, () => "The empty composer did not reach layout.");
        var empty = composer.Layout!.Boxes[0];
        Check(composer.IsCompact && empty.Origin.X == 12 && empty.Bounds.Top == 8, "An empty draft reserved document margins.");
        Check(!send.IsEnabled, "An empty draft enabled Send.");
        await composer.PasteAsync(Browser("<h2>Tests <em>passed</em></h2>").GetView());
        var sent = composer.Document;
        Check(send.IsEnabled && composer.Session.Document.Parts[0].Heading == 0, "The draft lost its composer policy.");
        Invoke(send);
        await WaitFor(
            () => conversation.Items.Count == 2 && composer.Text == "", () => "Sending did not append one message and clear the draft.");
        var reply = (Samples.MarkdownChatMessage)conversation.Items[1];
        Check(
            reply.Document == sent && !send.IsEnabled && !composer.Formatting.CanUndo,
            "Sending retained draft history or reparsed the message.");
        await WaitFor(
            () => Visuals<MarkdownViewer>(conversation).Any(v => v.Document == sent),
            () => "The message bubble did not receive the sent snapshot.");
        var bubble = Visuals<MarkdownViewer>(conversation).Single(v => v.Document == sent);
        var body = await WaitForReader(bubble);
        var label = Visuals<TextBlock>(conversation).Single(v => v.Text == reply.Author);
        await WaitFor(
            () => body.Layout?.Boxes.FirstOrDefault() is { } line
                  && Math.Abs(bubble.ActualWidth - line.Layout.LayoutBounds.Width) <= 1
                  && Math.Abs(body.TransformToVisual(label).TransformPoint(new(line.Origin.X, line.Origin.Y)).X) < 1,
            () => $"The sent bubble did not fit its text or line up with the author ({bubble.ActualWidth} DIPs).");
        composer.Session.Replace("Another draft", typing: true);
        Check(
            reply.Document.Text.Contains("*passed*") && ((Samples.MarkdownChatMessage)conversation.Items[0]).Document.Outline.Count == 1,
            "An edit changed a sent message or suppressed the assistant heading.");
        await CompactComposerEditing(page, composer);
    }

    private static async Task CompactComposerEditing(Samples.MarkdownChatExample page, MarkdownEditor editor)
    {
        editor.LoadSource("Hi");
        editor.SetCaretFromSourceOffset(2);
        Check(editor.HandleKey(VirtualKey.Enter, false, false), "The compact composer did not accept Enter.");
        editor.Input.Text = "Next";
        await WaitFor(
            () => editor.Text == "Hi\n\nNext" && editor.Layout?.Boxes.Count == 2, () => "Enter did not produce two message paragraphs.");
        var paragraphs = editor.Layout!.Boxes;
        Check(
            paragraphs[0].Origin.X == 12
            && paragraphs[1].Origin.X == 12
            && Math.Abs(paragraphs[1].Bounds.Top - paragraphs[0].Bounds.Bottom - 4) < .01,
            $"Compact paragraph origins {paragraphs[0].Origin}, {paragraphs[1].Origin} and gap {paragraphs[1].Bounds.Top - paragraphs[0].Bounds.Bottom}.");

        const string list = "- first\n- second";
        editor.LoadSource(list);
        editor.SetCaretFromSourceOffset(list.Length);
        editor.FocusDocument();
        editor.Input.Text = "!";
        await WaitFor(() => editor.Text == list + "!" && editor.Layout?.Boxes.Count == 2, () => "The compact list edit did not render.");
        var snapshot = editor.Document;
        var selection = editor.Session.Selection;
        var boxes = editor.Layout!.Boxes;
        Check(
            boxes[0].Bounds.Left == 12 && boxes[1].Bounds.Left == 12 && boxes[1].Origin.X > boxes[1].Bounds.Left,
            "The compact list lost its marker or retained a block gutter.");
        var caret = editor.Layout.Caret(editor.Session.Document, selection.Active);
        Check(
            editor.Layout.Hit(new(caret.X, caret.Y + caret.Height / 2)).Position == selection.Active,
            "The compact caret and pointer hit test disagreed.");
        editor.HoverDocument(new(caret.X, caret.Y + caret.Height / 2));

        bool HasBlockMenu()
        {
            return editor.ContextMenuAt(default, keyboard: true)!.Items.OfType<MenuFlyoutSubItem>().SelectMany(item => item.Items)
                .Any(item => AutomationProperties.GetAutomationId(item) == "SelectBlock");
        }

        Check(
            editor.Handles.All(h => h.Visibility == Visibility.Collapsed) && !HasBlockMenu(), "A compact draft exposed a block selector.");

        var navigation = new FindNextElementOptions { SearchRoot = page };
        Check(
            !editor.HandleKey(VirtualKey.Tab, false, false)
            && (await FocusManager.TryMoveFocusAsync(FocusNavigationDirection.Next, navigation)).Succeeded
            && Equals(FocusManager.GetFocusedElement(editor.XamlRoot), page.FindName("Bold")),
            "Tab did not lead from a draft list to its toolbar.");
        Check(
            (await FocusManager.TryMoveFocusAsync(FocusNavigationDirection.Previous, navigation)).Succeeded
            && Equals(FocusManager.GetFocusedElement(editor.XamlRoot), editor.Input)
            && !editor.HandleKey(VirtualKey.Tab, false, true),
            "Reverse navigation did not return to the draft or Shift+Tab indented the list.");
        Check(editor.Document == snapshot && editor.Session.Selection == selection, "Tabbing out changed the draft or its selection.");

        editor.IsCompact = false;
        await WaitFor(() => editor.Layout?.Boxes[0].Bounds.Left == 38, () => "Document mode did not restore its gutter.");
        var item = editor.Layout!.Boxes[1];
        editor.HoverDocument(new(item.Origin.X, item.Origin.Y + 2));
        var grip = editor.Handles.Single(h => h.Visibility == Visibility.Visible);
        Check(HasBlockMenu() && editor.BeginHandleDrag(grip), "The document block menu or drag grip was unavailable.");
        editor.IsCompact = true;
        await WaitFor(() => editor.Layout?.Boxes[0].Bounds.Left == 12, () => "Changing presentation did not release the gutter.");
        Check(
            editor.Handles.All(h => h.Visibility == Visibility.Collapsed)
            && !editor.BeginHandleDrag(grip)
            && editor.HandleDropMark is null
            && editor.Document == snapshot
            && editor.Session.Selection == selection, "Switching presentation retained a block drag or changed the draft.");
        editor.Undo();
        Check(editor.Text == list && !editor.Formatting.CanUndo, "Changing presentation lost the original undo step.");

        editor.LoadSource("| A | B |\n| --- | --- |\n| x | y |\n\n~~~cs\nreturn 1;\n~~~");
        await WaitFor(
            () => editor.Layout?.Boxes.Any(b => b.Part.Kind == CanvasParagraphKind.Code) == true,
            () => "Existing rich draft content did not render.");
        foreach (var firstWord in new[] { "A", "return" })
        {
            var box = editor.Layout!.Boxes.First(b => b.Part.Text.StartsWith(firstWord, StringComparison.Ordinal));
            editor.SetCaretFromSourceOffset(editor.Text.IndexOf(firstWord, StringComparison.Ordinal));
            var position = editor.Session.Selection;
            editor.HoverDocument(new(box.Origin.X + 1, box.Origin.Y + 1));
            Check(
                editor.Handles.All(h => h.Visibility == Visibility.Collapsed)
                && !editor.HandleKey(VirtualKey.Tab, false, false)
                && !editor.HandleKey(VirtualKey.Tab, false, true)
                && editor.Session.Selection == position
                && !editor.Formatting.CanUndo, "A table or code block captured Tab or exposed a structural handle in a compact draft.");
        }
    }

    private static DataPackage MarkdownPackage(string text)
    {
        var data = new DataPackage();
        data.SetData(MarkdownClipboard.MarkdownFormat, text);
        return data;
    }

    private void CheckCleanedMarkdown(MarkdownConfiguration settings)
    {
        settings.FormattingPolicy = new(
            MarkdownTextFormat.Bold | MarkdownTextFormat.InlineCode,
            MarkdownBlockFormatOptions.BulletedLists | MarkdownBlockFormatOptions.CodeBlocks);
        const string source
            = "# Head ###\r\n\r\n> ***word*** and [*link*](https://example.org/a_b) with \u0060*literal*\u0060\r\n\r\n- __keep__\r\n\r\n~~~md\r\n# *inside*\r\n~~~";
        const string expected
            = "Head\r\n\r\n**word** and [link](https://example.org/a_b) with \u0060*literal*\u0060\r\n\r\n- __keep__\r\n\r\n~~~md\r\n# *inside*\r\n~~~";
        Clean(source, expected);
        Clean("Setext\r\n======", "Setext\r\n");
        Clean("<div><em>one</em> <strong>two</strong> <code>*x*</code></div>", "<div>one <strong>two</strong> <code>*x*</code></div>");
        Clean("| A | B |\n| --- | --- |\n| *one* | **two** |", "| A | B |\n| --- | --- |\n| one | **two** |");
        Clean("> 1. first\r\n>    continued\r\n>    - *child*", "first\r\ncontinued\r\n- child");
        Clean("---\r\ntitle: '*metadata*'\r\n---\r\n\r\n*text*", "---\r\ntitle: '*metadata*'\r\n---\r\n\r\ntext");
        settings.FormattingPolicy = new(MarkdownTextFormat.None, MarkdownBlockFormatOptions.None);
        Clean("\u0060**literal**\u0060 and <kbd>F1</kbd>", @"\*\*literal\*\* and F1");
        Clean("~~~md\n# heading\n~~~", "\n\\# heading\n");
        Clean("**# literal heading**", @"\# literal heading");
        Clean("_1. literal item_", @"1\. literal item");
        Clean("<pre>**literal**</pre>", @"\*\*literal\*\*");
        Clean("    **literal**", @"\*\*literal\*\*");
        Clean("<details><summary>More</summary>**folded**</details>", "<details><summary>More</summary>folded</details>");
        Clean("| A |\n| --- |\n| \u0060a\\|b\u0060 |", "| A |\n| --- |\n| a\\|b |");
        Clean("<table><tr><td><sup>3</sup></td></tr></table>", "<table><tr><td>3</td></tr></table>");
        settings.FormattingPolicy = MarkdownFormattingPolicy.Default;
        Check(ReferenceEquals(MarkdownFormatting.StripDisallowed(source, settings), source), "The unrestricted helper rewrote source.");

        void Clean(string input, string expected)
        {
            var clean = MarkdownFormatting.StripDisallowed(input, settings);
            Check(
                clean == expected && MarkdownFormatting.StripDisallowed(clean, settings) == clean,
                $"Clean failed for [{input}]. Expected [{expected}], got [{clean}].");
        }
    }
}
