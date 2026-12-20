// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Labels and formats used by the omnibox.</summary>
/// <remarks>Blank overrides use toolkit resources. Formats use the current culture.</remarks>
public sealed partial class OmniboxStrings
{
    private readonly string? _editText;
    private readonly string? _queryInput;
    private readonly string? _clearScope;
    private readonly string? _clearText;
    private readonly string? _showMore;
    private readonly string? _showMoreFormat;
    private readonly string? _moreActions;
    private readonly string? _suggestionHint;
    private readonly string? _suggestions;
    private readonly string? _suggestionCountFormat;
    private readonly string? _loadingSuggestions;
    private readonly string? _suggestionsUnavailable;
    private readonly string? _scopeCompletionHint;
    private readonly string? _dismissSuggestionsHint;
    private readonly string? _copyText;

    /// <summary>Gets the default localized strings.</summary>
    public static OmniboxStrings Default { get; } = new();

    /// <summary>Gets or initializes the label for clearing the draft.</summary>
    public string ClearText
    {
        get => WinUIResourceStrings.GetOverride(this._clearText, nameof(this.ClearText));
        init => this._clearText = value;
    }

    /// <summary>Gets or initializes the label for expanding a group.</summary>
    public string ShowMore
    {
        get => WinUIResourceStrings.GetOverride(this._showMore, nameof(this.ShowMore));
        init => this._showMore = value;
    }

    /// <summary>Gets or initializes the accessible label format for expanding a group.</summary>
    public string ShowMoreFormat
    {
        get => WinUIResourceStrings.GetOverride(this._showMoreFormat, nameof(this.ShowMoreFormat));
        init => this._showMoreFormat = value;
    }

    /// <summary>Gets or initializes the tooltip for a result's action button.</summary>
    public string MoreActions
    {
        get => WinUIResourceStrings.GetOverride(this._moreActions, nameof(this.MoreActions));
        init => this._moreActions = value;
    }

    /// <summary>Gets or initializes the keyboard hint below results.</summary>
    public string SuggestionHint
    {
        get => WinUIResourceStrings.GetOverride(this._suggestionHint, nameof(this.SuggestionHint));
        init => this._suggestionHint = value;
    }

    /// <summary>Gets or initializes the accessible name of the suggestions list.</summary>
    public string Suggestions
    {
        get => WinUIResourceStrings.GetOverride(this._suggestions, nameof(this.Suggestions));
        init => this._suggestions = value;
    }

    /// <summary>Gets or initializes the announcement format. The {0} argument is the result count.</summary>
    public string SuggestionCountFormat
    {
        get => WinUIResourceStrings.GetOverride(this._suggestionCountFormat, nameof(this.SuggestionCountFormat));
        init => this._suggestionCountFormat = value;
    }

    /// <summary>Gets or initializes the announcement for a slow suggestion request.</summary>
    public string LoadingSuggestions
    {
        get => WinUIResourceStrings.GetOverride(this._loadingSuggestions, nameof(this.LoadingSuggestions));
        init => this._loadingSuggestions = value;
    }

    /// <summary>Gets or initializes the announcement for a failed suggestion request.</summary>
    public string SuggestionsUnavailable
    {
        get => WinUIResourceStrings.GetOverride(this._suggestionsUnavailable, nameof(this.SuggestionsUnavailable));
        init => this._suggestionsUnavailable = value;
    }

    /// <summary>Gets or initializes the keyboard hint when one scope can be completed.</summary>
    public string ScopeCompletionHint
    {
        get => WinUIResourceStrings.GetOverride(this._scopeCompletionHint, nameof(this.ScopeCompletionHint));
        init => this._scopeCompletionHint = value;
    }

    /// <summary>Gets or initializes the keyboard hint when results contain only a status message.</summary>
    public string DismissSuggestionsHint
    {
        get => WinUIResourceStrings.GetOverride(this._dismissSuggestionsHint, nameof(this.DismissSuggestionsHint));
        init => this._dismissSuggestionsHint = value;
    }

    /// <summary>Gets or initializes the label for copying committed text.</summary>
    public string CopyText
    {
        get => WinUIResourceStrings.GetOverride(this._copyText, nameof(this.CopyText));
        init => this._copyText = value;
    }

    /// <summary>Gets the accessible name and tooltip for the edit button.</summary>
    public string EditText
    {
        get => WinUIResourceStrings.GetOverride(this._editText, nameof(this.EditText));
        init => this._editText = value;
    }

    /// <summary>Gets optional tooltip text for the edit button, such as a label with the app's keyboard shortcut.</summary>
    public string? EditToolTip { get; init; }

    /// <summary>Gets the accessible name of the input when no label is supplied.</summary>
    public string QueryInput
    {
        get => WinUIResourceStrings.GetOverride(this._queryInput, nameof(this.QueryInput));
        init => this._queryInput = value;
    }

    /// <summary>Gets the scope button label format. The {0} argument is the active scope label.</summary>
    public string ClearScope
    {
        get => WinUIResourceStrings.GetOverride(this._clearScope, nameof(this.ClearScope));
        init => this._clearScope = value;
    }

    internal string FormatClearScope(string label)
    {
        return WinUIResourceStrings.Format(this._clearScope, nameof(this.ClearScope), label);
    }

    internal string FormatShowMore(string label)
    {
        return WinUIResourceStrings.Format(this._showMoreFormat, nameof(this.ShowMoreFormat), label);
    }

    internal string FormatMoreActions(string label)
    {
        return WinUIResourceStrings.Format(this._moreActions, nameof(this.MoreActions), label);
    }

    internal string FormatSuggestionCount(int count)
    {
        return WinUIResourceStrings.Format(this._suggestionCountFormat, nameof(this.SuggestionCountFormat), count);
    }

    internal string GetSuggestionHint(bool tabCompletion)
    {
        return tabCompletion ? WinUIResourceStrings.GetOverride(this._suggestionHint, "TabSuggestionHint") : this.SuggestionHint;
    }
}
