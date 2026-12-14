// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class OmniboxExample : Page
{
    private readonly OmniboxScope _commands = new("@commands", "Commands")
    {
        Alias = ">",
        IconSource = CreateIcon("\uE756"),
        PlaceholderText = "Find a command",
    };

    private readonly OmniboxSuggestion[] _workspace =
    [
        new("Design brief") { Description = "Document", IconSource = CreateIcon("\uE8A5"), Value = 101 },
        new("Design review") { Description = "Meeting notes", IconSource = CreateIcon("\uE70F"), Value = 102 },
        new("Release checklist") { Description = "Document", IconSource = CreateIcon("\uE8FD"), Value = 103 },
        new("Release notes") { Description = "Recent search" },
    ];

    private readonly OmniboxSuggestion[] _actions =
    [
        new("New document") { Description = "Ctrl+N", IconSource = CreateIcon("\uE710") },
        new("Open settings") { Description = "Ctrl+,", IconSource = CreateIcon("\uE713") },
        new("Refresh workspace") { Description = "F5", IconSource = CreateIcon("\uE72C") },
    ];

    public OmniboxExample()
    {
        this.InitializeComponent();
        this.SearchBox.Scopes = new[] { this._commands };
        this.SearchBox.SuggestionProvider = this.GetSuggestionsAsync;
    }

    private static FontIconSource CreateIcon(string glyph) => new() { Glyph = glyph, FontSize = 14 };

    private async Task<IReadOnlyList<OmniboxSuggestion>> GetSuggestionsAsync(
        OmniboxQuery query, CancellationToken cancellationToken)
    {
        await Task.Delay(150, cancellationToken);
        var source = query.Scope == this._commands ? this._actions : this._workspace;
        return source.Where(item => item.Label.Contains(query.Text, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private void SearchBox_QuerySubmitted(object? sender, OmniboxQuerySubmittedEventArgs args)
    {
        if (args.Query.Scope == this._commands)
        {
            args.UpdateText = false;
            args.Cancel = args.Suggestion is null;
            this.Result.Text = args.Cancel ? "Choose a command from the suggestions." : $"Command: {args.Text}";
            return;
        }

        this.Result.Text = args.Suggestion?.Value is int id
            ? $"Opened {args.Text} (item {id})."
            : $"Searched for {args.Text}.";
    }
}
