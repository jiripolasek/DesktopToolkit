// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string Checklist
        = "+ [X] __Ship__ [guide][ref].\r\n  - [ ] Child **label**\r\n  - [x] Tests\r\n+ [ ] Final\r\n\r\n[ref]: /guide 'Docs'";

    private async Task ViewerShowsReadOnlyTaskStates()
    {
        var viewer = new MarkdownViewer { Text = Checklist, RenderResources = new ResourceDictionary { ["TaskCheckBoxSize"] = 24d } };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Checklist viewer did not load.");
        var reader = await WaitForReader(viewer);
        var rows = reader.Layout!.Boxes.Where(b => b.Part.TaskOffset >= 0).ToArray();
        Check(
            reader.IsReadOnly && rows.Select(b => viewer.Text[b.Part.TaskOffset] != ' ').SequenceEqual(new[] { true, false, true, false }),
            "The reader lost its four read-only task states.");
        Check(
            rows[1].Bounds.Left > rows[0].Bounds.Left
            && rows[1].Part.AccessibleText == "Child label"
            && rows[0].Origin.X - rows[0].Bounds.Left >= 24, "The nested task lost its indent, sizing, or accessible text.");
    }
}
