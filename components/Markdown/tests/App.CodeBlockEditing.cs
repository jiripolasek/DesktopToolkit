// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task GeneratedCodeFenceStyle()
    {
        var editor = this.ClipboardEditor();
        var config = editor.Configuration!;
        var session = editor.Session;
        Check(config.CodeFenceStyle == MarkdownCodeFenceStyle.Tilde, "The default fence style changed.");
        const string body = "first\n```\n~~~~";
        const string original = ">     first\r\n>     ```\r\n>     ~~~~";
        foreach (var (style, marker, opposite) in new[]
                 {
                     (MarkdownCodeFenceStyle.Backtick, "````", "~~~~~"), (MarkdownCodeFenceStyle.Tilde, "~~~~~", "````"),
                 })
        {
            editor.LoadSource(original);
            var code = session.Document.Parts.Single();
            session.Select(code.End, code.Start);
            var selection = session.Selection;
            var document = editor.Document;
            config.CodeFenceStyle = style;
            Check(
                editor.Document == document && editor.Text == original && session.Selection == selection && !session.CanUndo,
                "Changing the preference changed the document, selection or history.");
            Check(
                editor.SetCodeLanguage("yaml")
                && editor.Text == "> " + marker + "yaml\r\n> first\r\n> ```\r\n> ~~~~\r\n> " + marker
                && session.Document.Parts.Single().Text == body
                && session.Selection == selection, "A new quoted fence did not contain its literal delimiters.");
            editor.Undo();
            Check(
                editor.Text == original && session.Selection == selection && !session.CanUndo,
                "Undo did not restore the indented source and selection.");

            editor.LoadSource("");
            var newline = session.Document.Newline;
            await editor.PasteAsync(Browser("<pre><code>" + body + "</code></pre>").GetView());
            var pasted = marker + newline + body.ReplaceLineEndings(newline) + newline + marker;
            Check(
                editor.Text == pasted && session.Document.Parts.Single().Text == body,
                "Browser paste used the wrong fence or closed it early.");
            editor.Undo();
            config.CodeFenceStyle = style == MarkdownCodeFenceStyle.Tilde ? MarkdownCodeFenceStyle.Backtick : MarkdownCodeFenceStyle.Tilde;
            Check(editor.Text.Length == 0 && !session.CanUndo && session.CanRedo, "A preference change disturbed paste history.");
            editor.Redo();
            Check(editor.Text == pasted, "Redo regenerated the paste with a different delimiter.");

            config.CodeFenceStyle = style;
            var authored = opposite + "js args\nvalue\n" + opposite;
            var clipboard = new DataPackage();
            clipboard.SetData(MarkdownClipboard.MarkdownFormat, authored);
            editor.LoadSource("");
            await editor.PasteAsync(clipboard.GetView());
            Check(editor.Text.ReplaceLineEndings("\n") == authored, "Pasting Markdown regenerated its authored fence.");
            editor.SetCaretFromSourceOffset(editor.Text.IndexOf("value", StringComparison.Ordinal));
            var beforeRelabel = editor.Text;
            Check(
                editor.SetCodeLanguage("json") && editor.Text == beforeRelabel.Replace("js args", "json args", StringComparison.Ordinal),
                "Relabeling reformatted an existing fence.");
        }

        config.CodeFenceStyle = MarkdownCodeFenceStyle.Backtick;
        const string indented = "    only";
        editor.LoadSource(indented);
        Check(
            editor.ReplaceAll("only", "") == 1 && session.Document.Parts.Single().Fence?.FencedChar == '`',
            "A staged replacement that promoted indented code lost the host's delimiter.");
        editor.Undo();
        Check(editor.Text == indented && !session.CanUndo, "Promoting indented code needed more than one undo.");
        editor.Configuration = null;
        Check(
            editor.SetCodeLanguage("js") && session.Document.Parts.Single().Fence?.FencedChar == '~',
            "Detaching the configuration kept its old preference.");
        Console.WriteLine("PASS GeneratedCodeFenceStyle");
    }

    private async Task InlineFenceEditing(MarkdownEditor view)
    {
        var session = view.Session;

        void Load(string source)
        {
            if (view.Text == source)
            {
                session.Load(source);
            }
            else
            {
                view.Text = source;
            }
        }

        CanvasParagraph Code()
        {
            return session.Document.Parts.Single(p => p.Fence is not null);
        }

        void Select(int anchor, int active)
        {
            session.Select(Code().Start + anchor, Code().Start + active);
        }

        CanvasSelection Local()
        {
            return new(session.Selection.Anchor - Code().Start, session.Selection.Active - Code().Start);
        }

        void Key(VirtualKey key, bool shift = false, bool control = false)
        {
            Check(view.HandleKey(key, control, shift), $"Code did not handle {key}, Shift={shift}, Ctrl={control}.");
        }

        void UndoTo(string source, CanvasSelection selection)
        {
            var changed = view.Text;
            var after = Local();
            Key(VirtualKey.Z, control: true);
            Check(view.Text == source && Local() == selection && !session.CanUndo, $"Undo returned [{view.Text}] at {Local()}.");
            Key(VirtualKey.Y, control: true);
            Check(view.Text == changed && Local() == after, $"Redo returned [{view.Text}] at {Local()}.");
        }

        const string snippet
            = "> - Log the **result**\r\n>   ~~~csharp\r\n>   // Log the result\r\n>   Log(value);\r\n>   ~~~\r\n\r\nContinue.";
        var revisedProse = snippet.Replace("**result**", "**outcome**", StringComparison.Ordinal);
        var revisedBoth = revisedProse.Replace("// Log the result", "// Log the outcome", StringComparison.Ordinal);
        Load(snippet);
        view.FocusDocument();
        view.SetCaretFromSourceOffset(snippet.IndexOf("result", StringComparison.Ordinal) + "result".Length);
        Key(VirtualKey.Left, shift: true, control: true);
        var proseWord = session.Selection;
        view.Input.Text = "outcome";
        await WaitFor(() => view.Text == revisedProse, () => "Replacing the word in prose changed its formatting: " + view.Text);

        Key(VirtualKey.Right, shift: true);
        Key(VirtualKey.Right, shift: true);
        var across = session.Selection;
        Check(
            across.Active == Code().Start + 1 && session.Document.Text[across.Anchor..across.Active] == "\n/",
            "Shift+Right did not extend the prose selection into the code comment.");
        Key(VirtualKey.Right);
        Key(VirtualKey.End);
        Key(VirtualKey.Left, shift: true, control: true);
        var commentWord = session.Selection;
        Check(
            commentWord.Anchor > commentWord.Active && session.Document.Text[commentWord.Start..commentWord.End] == "result",
            "Keyboard navigation missed the word in the code comment.");
        view.Input.Text = "outcome";
        await WaitFor(() => view.Text == revisedBoth, () => "Typing in the comment changed the surrounding snippet: " + view.Text);
        Key(VirtualKey.End, control: true);
        Check(session.Document.PartAt(session.Selection.Active).Text == "Continue.", "The caret did not leave the snippet for prose.");
        Key(VirtualKey.Z, control: true);
        Check(
            view.Text == revisedProse && session.Selection == commentWord, "The first Undo did not restore the comment and its selection.");
        Key(VirtualKey.Z, control: true);
        Check(
            view.Text == snippet && session.Selection == proseWord && !session.CanUndo,
            "The second Undo did not restore the prose and its selection.");
        Key(VirtualKey.Y, control: true);
        Key(VirtualKey.Y, control: true);
        Check(view.Text == revisedBoth, "Redo did not restore both documentation edits.");

        const string prefix = "> 10. Item\r\n>\r\n>     ~~~~future attr\r\n";
        const string suffix = ">     ~~~~  \r\n>\r\n> 11. Next\r\n\r\nAfter";
        const string nested = prefix + ">       abcd\r\n>     ef\r\n>     gh\r\n" + suffix;
        Load(nested);
        Check(
            Code().Text == "  abcd\nef\ngh" && Code().Item is not null && Code().Quote is not null,
            "Nested code fixture lost its container.");
        Select(2, 2);
        Key(VirtualKey.Tab);
        Check(
            view.Text == prefix + ">         abcd\r\n>     ef\r\n>     gh\r\n" + suffix && Local() == new CanvasSelection(4, 4),
            "Tab did not advance to the next stop inside the fence: " + view.Text);
        UndoTo(nested, new(2, 2));
        Load(nested);
        Select(10, 2);
        Key(VirtualKey.Tab);
        Check(
            view.Text == prefix + ">           abcd\r\n>         ef\r\n>     gh\r\n" + suffix && Local() == new CanvasSelection(18, 6),
            "Backward selection indented the wrong lines: " + view.Text);
        UndoTo(nested, new(10, 2));
        Key(VirtualKey.Tab, shift: true);
        Check(view.Text == nested && Local() == new CanvasSelection(10, 2), "Outdent lost the backward range or container indentation.");

        Load(nested);
        Select(3, 3);
        Key(VirtualKey.Right, shift: true);
        Key(VirtualKey.Right, shift: true);
        Key(VirtualKey.Enter);
        Check(
            view.Text == prefix + ">       a\r\n>       d\r\n>     ef\r\n>     gh\r\n" + suffix && Local() == new CanvasSelection(6, 6),
            "Enter over a keyboard selection lost the remaining code or indentation.");
        UndoTo(nested, new(3, 5));
        Load(nested);
        Select(8, 3);
        Key(VirtualKey.Enter, shift: true);
        Check(
            Code().Text == "  a\n  f\ngh" && Local() == new CanvasSelection(6, 6),
            "Shift+Enter did not replace a backward multiline range.");
        UndoTo(nested, new(8, 3));

        const string compact = "- > ~~~mermaid\n  > flowchart LR\n  >\n  > ~~~\n\nOutside";
        Load(compact);
        Select(13, 13);
        Key(VirtualKey.Tab);
        Check(
            view.Text == compact.Replace("  >\n", "  >     \n", StringComparison.Ordinal) && Code().Text == "flowchart LR\n    ",
            "Tab on a compact blank quote line lost its code indentation: " + view.Text);
        view.Input.Focus(FocusState.Programmatic);
        view.Input.Text = "A --> B";
        await WaitFor(
            () => Code().Text.EndsWith("    A --> B", StringComparison.Ordinal),
            () => "Native typing missed the indented line: " + view.Text);
        view.Undo();
        view.Undo();
        Check(
            view.Text == compact && Local() == new CanvasSelection(13, 13),
            "Typing and indentation did not have separate undo boundaries.");

        const string empty = "- > ~~~mermaid\r\n  >   ~~~   \r\n\r\nText";
        Load(empty);
        Select(0, 0);
        Key(VirtualKey.Enter);
        Check(
            view.Text == "- > ~~~mermaid\r\n  > \r\n  > \r\n  >   ~~~   \r\n\r\nText"
            && Code().Text == "\n"
            && Local() == new CanvasSelection(1, 1), "Enter in an empty nested fence changed its closing line: " + view.Text);
        UndoTo(empty, new(0, 0));

        const string partialTab = "- ~~~x\n\tword\n  ~~~";
        Load(partialTab);
        Check(Code().Text == "  word", "A tab crossing the list prefix projected the wrong columns.");
        Select(4, 4);
        session.Replace("X", typing: true);
        Check(view.Text == "- ~~~x\n\twoXrd\n  ~~~" && Code().Text == "  woXrd", "Typing after a partial tab changed its source.");
        UndoTo(partialTab, new(4, 4));
        Load(partialTab);
        Select(0, 0);
        Key(VirtualKey.Tab, shift: true);
        Check(
            view.Text == "- ~~~x\n  word\n  ~~~" && Local() == new CanvasSelection(0, 0),
            "Outdent edited a list marker or a tab outside the body.");
        UndoTo(partialTab, new(0, 0));

        const string selectionSource = "> - ~~~cs\n>   alpha\n>   bravo\n>   delta\n>   ~~~\n\nAfter";
        Load(selectionSource);
        await WaitFor(() => view.Layout?.Boxes.Any(box => box.Part == Code()) == true, () => "The nested fence was not arranged.");
        Select(2, 2);
        Key(VirtualKey.Down, shift: true);
        Check(
            Local() == new CanvasSelection(2, 8) && session.Copy()?.Text == "pha\r\nbr",
            $"Shift+Down selected {Local()} ({session.Copy()?.Text}).");
        Key(VirtualKey.End, shift: true);
        Check(Local() == new CanvasSelection(2, 11), "Shift+End selected the newline on the next visual line: " + Local());
        Key(VirtualKey.Back);
        Check(Code().Text == "al\ndelta" && Local() == new CanvasSelection(2, 2), "Deleting a multiline range lost the nested fence.");
        UndoTo(selectionSource, new(2, 11));
        Load(selectionSource);
        Select(3, 1);
        Check(
            session.MoveSelection(Code().Start + 5, false, false) && Code().Text == "ahalp\nbravo\ndelta",
            "Dragging selected code to the end of its line moved the wrong text: " + Code().Text);
        UndoTo(selectionSource, new(3, 1));

        const string pasteTarget = "> ~~~unknown\n> before after\n> ~~~\n\nEnd";
        Load(pasteTarget);
        Select(7, 7);
        var data = new DataPackage();
        data.SetText("# literal\r\n\t*code*\r\n~~~\r\n");
        await view.PasteAsync(data.GetView());
        Check(
            view.Text == "> ~~~~unknown\n> before # literal\n> \t*code*\n> ~~~\n> after\n> ~~~~\n\nEnd"
            && Code().Text == "before # literal\n\t*code*\n~~~\nafter"
            && Code().CodeBody == Code().Text, "Multiline paste escaped code or closed the fence: " + view.Text);
        UndoTo(pasteTarget, new(7, 7));

        const string collision = "~~~\n    ~~~\n~~~";
        Load(collision);
        Select(3, 3);
        Key(VirtualKey.Tab, shift: true);
        Check(view.Text == "~~~~\n~~~\n~~~~" && Local() == new CanvasSelection(0, 0), "Outdenting a delimiter closed the fence.");
        UndoTo(collision, new(3, 3));

        const string open = "~~~cs\nline";
        Load(open);
        Select(4, 4);
        Key(VirtualKey.Enter);
        Check(
            view.Text == open + "\n" && Code().CodeBody == "line\n" && Code().Text == "line\n" && Local() == new CanvasSelection(5, 5),
            "Enter at EOF did not create an editable code line.");
        session.Replace("next", typing: true);
        Check(view.Text == open + "\nnext" && Code().Text == "line\nnext", "Typing on an open fence's final line escaped the code.");
        view.Undo();
        view.Undo();
        Check(view.Text == open && Local() == new CanvasSelection(4, 4), "Undo of an open fence changed its delimiter.");

        const string mixed = "~~~\n\txy\n  \nzzz\n~~~";
        Load(mixed);
        view.Configuration = new() { EditorCodeTabSize = 2 };
        Select(2, 2);
        Key(VirtualKey.Tab);
        Check(Code().Text == "\tx y\n  \nzzz", "The host tab width or a literal tab was ignored.");
        view.Undo();
        Select(7, 0);
        Key(VirtualKey.Tab, shift: true);
        Check(Code().Text == "xy\n\nzzz" && Local() == new CanvasSelection(4, 0), "Outdent did not handle literal tabs and blank lines.");
        UndoTo(mixed, new(7, 0));

        Load("~~~\nx\n~~~");
        Select(0, 0);
        Key(VirtualKey.Tab, shift: true);
        Check(!session.CanUndo && Local() == new CanvasSelection(0, 0), "An outdent at column zero added an undo step.");
        view.IsReadOnly = true;
        Check(!view.HandleKey(VirtualKey.Tab, false, false) && view.Text == "~~~\nx\n~~~", "Read-only code captured Tab.");
        view.IsReadOnly = false;
        Check(!view.HandleKey(VirtualKey.Tab, true, false), "Code captured the host's Ctrl+Tab.");
    }
}
