// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task EditorSurfaceStyles()
    {
        var native = new RichEditBox { Height = 64 };
        var sample = new Samples.MarkdownEditorExample();
        var host = new StackPanel { Children = { native, sample } };
        this._window.Content = host;
        var editor = (MarkdownEditor)sample.FindName("Editor");
        var styles = (ComboBox)sample.FindName("EditorStyle");
        var reader = (MarkdownViewer)sample.FindName("Reader");
        await WaitFor(() => editor.Layout is not null, () => "The workspace did not load.");
        var reference = Visuals<Border>(native).Single(b => b.Name == "BorderElement");
        editor.LoadSource("first");
        editor.ReplaceSource("second");
        var document = editor.Document;
        Check(editor.TrySetSelection(new MarkdownSelection(document, 5, 1)), "Could not set a selection.");

        foreach (var theme in new[] { ElementTheme.Dark, ElementTheme.Light })
        {
            host.RequestedTheme = theme;
            Check(native.Focus(FocusState.Keyboard), "The native field did not take focus.");
            await WaitFor(
                () => editor.ActualTheme == theme && SameFill(Workspace().Background, reference.Background),
                () => $"The idle {theme} workspace did not use the active input fill.");
            var active = reference.Background;
            var thickness = reference.BorderThickness;
            Check(editor.FocusDocument(), "The workspace did not take focus.");
            await WaitFor(() => SameFill(Workspace().Background, active), () => "The workspace changed on focus.");

            var field = await ShowFormEditor(styles, editor);
            Check(editor.FocusDocument(), "The form field did not take focus.");
            await WaitFor(
                () => SameFill(field.Background, active) && field.BorderThickness == thickness,
                () => $"The focused {theme} field did not match RichEditBox.");
            var height = editor.ViewportElement.ActualHeight;
            Check(styles.Focus(FocusState.Keyboard), "Focus did not leave the form field.");
            await WaitFor(
                () => SameFill(field.Background, native.Background) && field.BorderThickness == native.BorderThickness
                      && editor.ViewportElement.ActualHeight == height,
                () => $"The idle {theme} field did not match RichEditBox or moved its content.");
            native.IsEnabled = editor.IsEnabled = false;
            await WaitFor(() => SameFill(field.Background, reference.Background), () => "The disabled fills differ.");
            native.IsEnabled = editor.IsEnabled = true;
            await ShowWorkspaceEditor(styles, editor, github: true);
            await CheckReadingBackground(reader, fluent: false, editor);
            Check(editor.FocusDocument(), "The GitHub workspace did not take focus.");
            await CheckReadingBackground(reader, fluent: false, editor);
            await ShowWorkspaceEditor(styles, editor);
            await WaitFor(
                () => editor.FontSize == 14 && reader.FontSize == 14 && SameFill(Workspace().Background, active),
                () => "Switching back from GitHub did not restore the Fluent workspace.");
        }

        Check(
            editor.Document == document && editor.Selection.IsBackward && editor.Selection.SourceLength == 4
            && editor.Undo() && editor.Text == "first", "Changing editor style lost the selection or undo history.");

        Grid Workspace() => (Grid)VisualTreeHelper.GetChild(editor, 0);

        static bool SameFill(Brush a, Brush b) =>
            a is SolidColorBrush first && b is SolidColorBrush second && first.Color == second.Color && first.Opacity == second.Opacity;
    }

    private static async Task<Border> ShowFormEditor(ComboBox styles, MarkdownEditor editor)
    {
        styles.SelectedIndex = 1;
        await WaitFor(
            () => editor.Layout is not null && Visuals<Border>(editor).Any(b => b.Name == "PART_FieldChrome"),
            () => "The form style did not load.");
        return Visuals<Border>(editor).Single(b => b.Name == "PART_FieldChrome");
    }

    private static async Task ShowWorkspaceEditor(ComboBox styles, MarkdownEditor editor, bool github = false)
    {
        styles.SelectedIndex = github ? 2 : 0;
        await WaitFor(
            () => VisualTreeHelper.GetChildrenCount(editor) > 0 && editor.Layout is not null
                  && !Visuals<Border>(editor).Any(b => b.Name == "PART_FieldChrome"),
            () => "The workspace did not return.");
    }

    private static async Task VerifyEditorMenuFocus(Samples.MarkdownEditorExample page, MarkdownEditor editor, DropDownButton picker)
    {
        var styles = (ComboBox)page.FindName("EditorStyle");
        var field = await ShowFormEditor(styles, editor);
        var surface = (Grid)VisualTreeHelper.GetChild(editor, 0);
        var states = VisualStateManager.GetVisualStateGroups(surface).Single(g => g.Name == "DocumentFocusStates");

        bool Focused()
        {
            return states.CurrentState?.Name == "DocumentFocused";
        }

        editor.Session.Select(1, 3);
        var selection = editor.Session.Selection;
        editor.FocusDocument();
        await WaitFor(Focused, () => "Focusing the document did not apply the focused background.");
        var background = field.Background;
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
                lostFocusColor |= args.NewState?.Name != "DocumentFocused";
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
                Focused() && field.Background == background && !lostFocusColor && editor.Session.Selection == selection,
                "Moving keyboard focus into an editor command changed the document fill or selection.");
            states.CurrentStateChanged -= Track;
            menu.Hide();
            await WaitFor(() => !menu.IsOpen, () => "Editor menu did not close.");
            editor.FocusDocument();
            await WaitFor(Focused, () => "The focused document lost its fill after dismissing a menu.");
        }

        picker.Focus(FocusState.Keyboard);
        await WaitFor(() => !Focused() && field.Background != background, () => "Focus outside the editor retained its focused fill.");
        var formatting = Visuals<CommandBar>(page).Single(bar => MarkdownEditor.GetMenuOwner(bar) == editor);
        formatting.IsOpen = true;
        await WaitFor(
            () => Focused() && field.Background == background, () => "Toolbar overflow did not keep the editing surface active.");
        formatting.IsOpen = false;
        await WaitFor(() => !Focused(), () => "Dismissing the toolbar overflow left the editor active.");
        var other = new MenuFlyout();
        other.Items.Add(new MenuFlyoutItem { Text = "Other action" });
        other.ShowAt(picker);
        await WaitFor(() => other.IsOpen && other.Items[0].IsLoaded, () => "The unrelated menu did not open.");
        Check(!Focused(), "An unrelated popup activated the editor.");
        other.Hide();
        await ShowWorkspaceEditor(styles, editor);
        Console.WriteLine("PASS CanvasEditorMenuFocus");
    }
}
