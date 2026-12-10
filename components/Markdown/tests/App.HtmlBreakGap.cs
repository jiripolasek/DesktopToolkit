// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    // Text after <br/> in a raw HTML block shares the break's paragraph, so both keys can remove the break.
    private async Task HtmlBreakGap()
    {
        var view = this.ClipboardEditor();
        const string source
            = "<h3 align=\"center\">\n  <a href=\"#a\">Install</a>\n</h3>\n<br/>Intro text.\n\n| A | B |\n|---|---|\n| 1 | 2 |\n";
        const string removed
            = "<h3 align=\"center\">\n  <a href=\"#a\">Install</a>\n</h3>\nIntro text.\n\n| A | B |\n|---|---|\n| 1 | 2 |\n";
        view.LoadSource(source);
        await WaitFor(() => view.IsLoaded && view.Text == source, () => "The document did not load.");
        var intro = view.Session.Document.Parts.Single(p => p.Text.EndsWith("Intro text.", StringComparison.Ordinal));
        Check(
            intro.Text == "\nIntro text.", "The break and its text were split into separate paragraphs: " + intro.Text.Replace("\n", "\n"));
        var text = intro.Start + 1;
        foreach (var (key, caret) in new[] { (VirtualKey.Back, text), (VirtualKey.Delete, intro.Start) })
        {
            view.LoadSource(source);
            view.Session.Select(caret, caret);
            Check(view.HandleKey(key, false, false) && view.Text == removed, key + " did not remove the line break: " + view.Text);
            view.Undo();
            Check(view.Text == source, "Undo did not restore the line break.");
        }

        Console.WriteLine("PASS HtmlBreakGap");
    }
}
