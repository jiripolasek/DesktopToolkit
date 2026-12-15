// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static async Task VerifyEditorMenuFocus(Samples.MarkdownEditorExample page, MarkdownEditor editor, DropDownButton picker)
    {
        var surface = (Grid)Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(editor, 0);
        var states = VisualStateManager.GetVisualStateGroups(surface).Single(g => g.Name == "DocumentFocusStates");

        bool Focused()
        {
            return states.CurrentState?.Name == "DocumentFocused";
        }

        editor.Session.Select(1, 3);
        var selection = editor.Session.Selection;
        editor.FocusDocument();
        await WaitFor(Focused, () => "Focusing the document did not apply the focused background.");
        var background = surface.Background;
        Check(background is not null, "The focused document has no fill.");
        var context = editor.ContextMenuAt(new Point(), keyboard: true)!;
        var insert = (AppBarButton)page.FindName("InsertButton");
        var insertMenu = (MenuFlyout)insert.Flyout;
        var formats = (AppBarButton)page.FindName("TextFormats");
        var formatsMenu = (MenuFlyout)formats.Flyout;
        Check(insertMenu.Items.Count == 0 && formatsMenu.Items.Count == 0, "Hidden menus already have items.");
        var box = editor.Layout!.Boxes[0].Bounds;
        editor.HoverDocument(new(box.Left + 12, box.Top + 6));
        var grip = editor.Handles[0];
        foreach (var (menu, anchor) in new[]
                 {
                     (context, (FrameworkElement)surface), ((MenuFlyout)grip.Flyout, grip), ((MenuFlyout)picker.Flyout, picker),
                     (insertMenu, insert), (formatsMenu, formats)
                 })
        {
            var lostFocusColor = false;

            void Track(object sender, VisualStateChangedEventArgs args)
            {
                lostFocusColor |= args.NewState?.Name == "DocumentUnfocused";
            }

            states.CurrentStateChanged += Track;
            menu.ShowAt(anchor);

            static bool CanFocus(MenuFlyoutItemBase item)
            {
                return item.IsLoaded && item.IsEnabled && item is not MenuFlyoutSeparator;
            }

            await WaitFor(() => menu.IsOpen && menu.Items.Any(CanFocus), () => "Editor menu did not open.");
            var item = menu.Items.First(CanFocus);
            Check(item.Focus(FocusState.Keyboard), "Could not move keyboard focus into the editor menu.");
            await WaitFor(() => editor.Input.FocusState == FocusState.Unfocused, () => "The popup did not take keyboard focus.");
            Check(
                Focused() && surface.Background == background && !lostFocusColor && editor.Session.Selection == selection,
                "Moving keyboard focus into an editor command changed the document fill or selection.");
            states.CurrentStateChanged -= Track;
            menu.Hide();
            await WaitFor(() => !menu.IsOpen, () => "Editor menu did not close.");
            editor.FocusDocument();
            await WaitFor(Focused, () => "The focused document lost its fill after dismissing a menu.");
        }

        picker.Focus(FocusState.Keyboard);
        await WaitFor(() => !Focused() && surface.Background != background, () => "Focus outside the editor retained its focused fill.");
        var formatting = Visuals<CommandBar>(page).Single(bar => MarkdownEditor.GetMenuOwner(bar) == editor);
        formatting.IsOpen = true;
        await WaitFor(
            () => Focused() && surface.Background == background, () => "Toolbar overflow did not keep the editing surface active.");
        formatting.IsOpen = false;
        await WaitFor(() => !Focused(), () => "Dismissing the toolbar overflow left the editor active.");
        var other = new MenuFlyout();
        other.Items.Add(new MenuFlyoutItem { Text = "Other action" });
        other.ShowAt(picker);
        await WaitFor(() => other.IsOpen && other.Items[0].IsLoaded, () => "The unrelated menu did not open.");
        Check(!Focused(), "An unrelated popup activated the editor.");
        other.Hide();
        Console.WriteLine("PASS CanvasEditorMenuFocus");
    }
}
