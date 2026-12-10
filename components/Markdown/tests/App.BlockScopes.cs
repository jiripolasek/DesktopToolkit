// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task BlockScopes()
    {
        const string nested = "  1. [ ] Print **map**\r\n     - Backup\r\n  2. [x] Water";
        const string list = "- Pack\r\n" + nested + "\r\n- Return";
        const string original = "Before\r\n\r\n" + list + "\r\n\r\nTail";
        var view = new MarkdownEditor { Width = 580, Height = 480, Text = original };
        this._window.Content = view;
        await WaitFor(
            () => view.Layout?.Boxes.Count == 7,
            () => "Unexpected list structure: " + string.Join(" / ", view.Session.Document.Parts.Select(p => p.Text)));
        var grip = view.BlockHandle;
        var session = view.Session;

        Rect Bounds(string text)
        {
            return view.Layout!.Boxes.Single(b => b.Part.Text == text).Bounds;
        }

        Point Inside(string text)
        {
            return new(Bounds(text).Left + 64, Bounds(text).Top + Bounds(text).Height * .65);
        }

        Point Gutter(string text)
        {
            return new(view.Layout!.RailLeft + MarkdownCanvasLayout.BlockGripWidth / 2d, Inside(text).Y);
        }

        CanvasBlock Item(string text)
        {
            return view.Layout!.Boxes.Single(b => b.Part.Text == text).Part.Block!.Scopes.Last(b => b.IsItem);
        }

        string Names()
        {
            return string.Join(" > ", view.ScopeCrumbs.Select(AutomationProperties.GetName));
        }

        async Task Engage(string text)
        {
            view.HoverDocument(Inside(text));
            view.HoverDocument(Gutter(text));
            await WaitFor(() => view.CrumbsShown, () => "The breadcrumb did not open beside " + text);
        }

        void Drag(Button crumb, Point to, string expected)
        {
            var before = view.Text;
            Check(view.BeginHandleDrag(crumb), "The breadcrumb level did not start a drag.");
            view.UpdateHandleDrag(new(to.X, to.Y - view.ScrollOffset));
            Check(view.HandleDropMark is not null && view.Text == before, "No drop preview for " + expected);
            Check(view.FinishHandleDrag(to, true) && view.Text == expected, "Unexpected breadcrumb move: " + view.Text);
            view.Undo();
            Check(view.Text == before && !session.CanUndo, "The breadcrumb move did not undo in one edit.");
        }

        // Text hover shows only the grip; resting in the grip column opens every level, innermost active.
        view.HoverDocument(Inside("Backup"));
        await Task.Delay(350);
        Check(grip.Visibility == Visibility.Visible && !view.CrumbsShown, "The breadcrumb opened over the text.");
        await Engage("Backup");
        var scopes = Item("Backup").Scopes;
        Check(
            view.ScopeCrumbs.Count == scopes.Count
            && Names() == string.Join(" > ", scopes.Select(s => s.Name))
            && AutomationProperties.GetName(grip) == "List item actions", "Unexpected breadcrumb: " + Names());
        var bar = view.CrumbBarBounds;
        Check(bar.Bottom <= Canvas.GetTop(grip) && bar.Left == Canvas.GetLeft(grip), $"The breadcrumb was not above the grip: {bar}");

        // Crossing from the grip to the breadcrumb keeps both in place.
        var gripTop = Canvas.GetTop(grip);
        view.HoverDocument(new(bar.Left + bar.Width - 4, bar.Top + bar.Height / 2));
        Check(
            view.CrumbsShown && Canvas.GetTop(grip) == gripTop && view.CrumbBarBounds == bar,
            "The breadcrumb moved while the pointer crossed to it.");

        // Grip clicks widen through every level and wrap; the breadcrumb stays put and marks the level.
        view.WidenSelection(Item("Backup"));
        Check(session.SelectedBlock == Item("Backup") && !session.CanUndo, "The first click did not select the item.");
        for (var i = scopes.Count - 2; i >= 0; i--)
        {
            view.WidenSelection(session.SelectedBlock!);
            Check(
                session.SelectedBlock == scopes[i] && session.Selection == scopes[i].Selection,
                "Widening skipped " + scopes[i].Name + "; got " + session.SelectedBlock?.Name);
            Check(view.CrumbsShown && view.CrumbBarBounds == bar, "Widening moved the breadcrumb.");
        }

        view.WidenSelection(session.SelectedBlock!);
        Check(session.SelectedBlock == Item("Backup"), "Widening did not wrap back to the innermost level.");

        // A breadcrumb level selects directly and drags its own block.
        var outer = scopes[0];
        view.PickScope(outer);
        Check(
            session.SelectedBlock == outer && AutomationProperties.GetName(grip) == outer.Name + " actions",
            "Picking the list did not move the grip to it.");
        await Engage("Backup");
        Drag(view.ScopeCrumbs[0], Inside("Tail"), "Before\r\n\r\nTail\r\n\r\n" + list);
        session.Select(0, 0);
        await Engage("Water");
        var sublist = Item("Water").Parent!;
        Check(Names().Contains(sublist.Name), "The sublist was missing from the breadcrumb: " + Names());
        Drag(
            view.ScopeCrumbs[Item("Water").Scopes.ToList().IndexOf(sublist)], Inside("Tail"),
            "Before\r\n\r\n- Pack\r\n- Return\r\n\r\nTail\r\n\r\n1. [ ] Print **map**\r\n   - Backup\r\n2. [x] Water");

        // A single level has no breadcrumb, and leaving the gutter closes it at once.
        view.HoverDocument(Inside("Tail"));
        Check(!view.CrumbsShown, "The breadcrumb stayed open over the text.");
        view.HoverDocument(Gutter("Tail"));
        await Task.Delay(350);
        Check(!view.CrumbsShown && grip.Visibility == Visibility.Visible, "A single paragraph opened a breadcrumb.");

        // HTML lists list their own levels.
        const string htmlChild = "<ul><li>North</li><li>South</li></ul>";
        const string htmlParent = "<ol start='3'>\n<li>Sites\n  " + htmlChild + "\n</li>\n<li>Pack</li>\n</ol>";
        view.LoadSource(htmlParent + "\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Any(b => b.Part.Text == "North") == true, () => "The HTML list did not load.");
        await Engage("North");
        var ul = Item("North").Parent!;
        Check(ul.Wrapper == "ul", "The HTML item had no list parent.");
        Drag(
            view.ScopeCrumbs[Item("North").Scopes.ToList().IndexOf(ul)], Inside("Tail"),
            htmlParent.Replace("  " + htmlChild + "\n", "") + "\n\nTail\n\n" + htmlChild);

        // A quote leads the breadcrumb and owns the gutter; a div and its paragraph are separate levels.
        view.LoadSource("> - One\n> - Two\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "The quote did not load.");
        await Engage("Two");
        var quote = session.Document.Blocks[0];
        Check(
            Item("Two").Scopes[0] == quote
            && AutomationProperties.GetName(view.ScopeCrumbs[0]) == quote.Name
            && view.ScopeCrumbs.Count == 3, "The quote did not lead the breadcrumb: " + Names());
        Drag(view.ScopeCrumbs[0], Inside("Tail"), "Tail\n\n> - One\n> - Two");
        view.LoadSource("<div>\n\nInside\n\n</div>\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Count == 2, () => "The div did not load.");
        await Engage("Inside");
        Check(Names() == "HTML div > Paragraph", "A div and its paragraph were not separate levels: " + Names());

        // The grip menu still offers the list, and read-only or compact editors show no breadcrumb.
        view.LoadSource("- One\n- Two\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "The flat list did not load.");
        await Engage("One");
        var menu = (MenuFlyout)grip.Flyout;
        var closed = false;
        menu.Closed += (_, _) => closed = true;
        menu.ShowAt(grip);
        await WaitFor(() => menu.Items.Count > 0, () => "The item menu did not open.");
        Invoke(menu.Items.OfType<MenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "SelectEntireList"));
        menu.Hide();
        await WaitFor(
            () => !menu.IsOpen && session.SelectedBlock == session.Document.Blocks[0], () => "The list command selected the item.");
        await WaitFor(() => closed, () => "The list menu did not finish closing.");
        view.IsReadOnly = true;
        view.HoverDocument(Gutter("One"));
        await Task.Delay(350);
        Check(!view.CrumbsShown && grip.Visibility == Visibility.Collapsed, "A read-only editor showed a breadcrumb.");
        view.IsReadOnly = false;
        view.IsCompact = true;
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "The compact list did not load.");
        view.HoverDocument(Gutter("One"));
        await Task.Delay(350);
        Check(!view.CrumbsShown && grip.Visibility == Visibility.Collapsed, "A compact editor showed a breadcrumb.");
    }
}
