// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private Flyout? _codeLanguagePicker;

    /// <summary>Sets the current code block's language. Null or empty selects plain text.</summary>
    /// <param name="language">Fence identifier, or null or an empty string to remove the language.</param>
    /// <returns>True if the Markdown source changed.</returns>
    /// <exception cref="ArgumentException">The identifier contains characters other than letters, digits, plus, hash, hyphen, underscore or period.</exception>
    public bool SetCodeLanguage(string? language)
    {
        if (!MarkdownCodeLanguage.IsValidId(language ?? ""))
        {
            throw new ArgumentException("Expected a single language identifier.", nameof(language));
        }

        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        return this.Session.SetCodeLanguage(this.Session.Document.PartAt(this.Session.Selection.Active), language ?? "");
    }

    private bool CanPickCodeLanguage(CanvasParagraph part)
    {
        return !this.IsReadOnly && !this.IsViewerSurface && this.Session.CanSetCodeLanguage(part);
    }

    private void ShowCodeLanguage(CanvasParagraph part, FrameworkElement anchor, Point? at = null)
    {
        this.FlushInput();
        var doc = this.Session.Document;
        if (!this.CanPickCodeLanguage(part) || !doc.Parts.Contains(part))
        {
            return;
        }

        var original = part.FenceInfo ?? "";
        this._codeLanguagePicker?.Hide();
        var popup = new Flyout();
        this._codeLanguagePicker = popup;
        popup.Closed += (_, _) =>
        {
            if (this._codeLanguagePicker == popup)
            {
                this._codeLanguagePicker = null;
            }
        };
        SetMenuOwner(popup, this);
        var title = WinUIResourceStrings.Get("CodeLanguage");
        var entry = new TextBox
        {
            Header = title,
            PlaceholderText = WinUIResourceStrings.Get("CodeLanguagePlaceholder"),
            Text = original,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false
        };
        AutomationProperties.SetAutomationId(entry, "CodeLanguageInput");
        var apply = new Button { Content = WinUIResourceStrings.Get("Apply"), VerticalAlignment = VerticalAlignment.Bottom };
        AutomationProperties.SetAutomationId(apply, "ApplyCodeLanguage");
        var row = new Grid { ColumnSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(apply, 1);
        row.Children.Add(entry);
        row.Children.Add(apply);

        var plain = new MarkdownCodeLanguage("", WinUIResourceStrings.Get("CodePlainText"));
        var choices = (this.Configuration?.GetCodeLanguages(this.Recovery) ?? []).Prepend(plain).ToArray();
        var list = new ListView { IsItemClickEnabled = true, MaxHeight = 245, SelectionMode = ListViewSelectionMode.Single };
        AutomationProperties.SetAutomationId(list, "CodeLanguageChoices");
        AutomationProperties.SetName(list, title);
        var duplicateNames = choices.GroupBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var visible = choices;

        void Suggest(string filter)
        {
            visible = filter.Length == 0
                ? choices
                : choices.Where(c =>
                    c.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || c.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || c.Aliases?.Any(a => a?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true) == true).ToArray();
            list.ItemsSource = visible.Select(c =>
                duplicateNames.Contains(c.DisplayName) && c.Id.Length != 0 ? c.DisplayName + " (" + c.Id + ")" : c.DisplayName).ToArray();
            list.SelectedIndex = Array.FindIndex(
                visible, c => c == plain ? MarkdownCodeLanguage.IsPlainText(original) : c.Matches(original));
            list.Visibility = visible.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void Choose(string value)
        {
            this.FlushInput();
            if (this.Session.Document == doc && this.CanPickCodeLanguage(part))
            {
                this.Session.SetCodeLanguage(part, value);
            }

            popup.Hide();
            this.FocusDocument();
        }

        void Submit()
        {
            var value = entry.Text.Trim();
            if (MarkdownCodeLanguage.IsValidId(value))
            {
                Choose(value);
            }
        }

        Suggest("");
        apply.IsEnabled = MarkdownCodeLanguage.IsValidId(original);
        entry.TextChanged += (_, _) =>
        {
            var value = entry.Text.Trim();
            apply.IsEnabled = MarkdownCodeLanguage.IsValidId(value);
            Suggest(value);
        };
        entry.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Enter)
            {
                args.Handled = true;
                Submit();
            }
            else if (args.Key == VirtualKey.Down && visible.Length > 0)
            {
                args.Handled = list.Focus(FocusState.Keyboard);
            }
        };
        apply.Click += (_, _) => Submit();
        list.ItemClick += (_, args) =>
        {
            var i = list.Items.IndexOf(args.ClickedItem);
            if (i >= 0 && i < visible.Length)
            {
                var choice = visible[i];
                Choose(choice.Matches(original) ? original : choice.Id);
            }
        };
        popup.Content = new StackPanel { Width = 260, Spacing = 6, Children = { row, list } };
        popup.Opened += (_, _) =>
        {
            entry.Focus(FocusState.Programmatic);
            entry.SelectAll();
        };
        popup.ShowAt(anchor, new FlyoutShowOptions { Position = at, Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
    }
}
