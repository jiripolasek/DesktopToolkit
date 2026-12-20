// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Windows.Input;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Defines a named search mode activated by a keyword followed by a space.</summary>
/// <param name="Keyword">The keyword displayed in the suggestion list, such as @commands.</param>
/// <param name="Label">The label displayed while the scope is active.</param>
public sealed partial record OmniboxScope(string Keyword, string Label)
{
    /// <summary>Gets an optional prefix that activates the scope immediately, such as &gt;.</summary>
    public string? Alias { get; init; }

    /// <summary>Gets the input placeholder while this scope is active.</summary>
    public string? PlaceholderText { get; init; }

    /// <summary>Gets the icon shown when this scope is offered as a suggestion.</summary>
    public IconSource? IconSource { get; init; }

    /// <summary>Gets the message shown when this scope has no results.</summary>
    public string? EmptyMessage { get; init; }

    /// <summary>Gets optional footer text shown for results in this scope.</summary>
    public string? SuggestionHint { get; init; }

    /// <summary>Gets whether Enter in a nonempty draft chooses the first enabled result when none is selected.</summary>
    public bool SelectFirstOnSubmit { get; init; }
}

/// <summary>Identifies the draft and scope supplied to a suggestion provider.</summary>
/// <param name="Text">The draft, excluding the scope prefix.</param>
/// <param name="Scope">The active scope, if any.</param>
public sealed partial record OmniboxQuery(string Text, OmniboxScope? Scope)
{
    /// <summary>Gets why suggestions were requested.</summary>
    public OmniboxSuggestionReason Reason { get; init; }
}

/// <summary>Identifies the interaction that requested suggestions.</summary>
public enum OmniboxSuggestionReason
{
    /// <summary>The draft changed.</summary>
    Input,

    /// <summary>The editor opened. Text contains the initial draft.</summary>
    Opened,

    /// <summary>The active scope changed.</summary>
    ScopeChanged,

    /// <summary>A result action finished and the suggestions need refreshing.</summary>
    ActionCompleted,
}

/// <summary>Controls the icon column in the built-in omnibox suggestion templates.</summary>
public enum OmniboxSuggestionIconColumnMode
{
    /// <summary>Reserve space if any result in the current list has an icon, including results outside the viewport.</summary>
    Auto,

    /// <summary>Reserve space even when no result has an icon, keeping labels aligned as the query changes.</summary>
    Always,

    /// <summary>Hide suggestion icons and remove the space reserved for them.</summary>
    Never,
}

/// <summary>Describes a group of results. Items with the same group are displayed together.</summary>
/// <param name="Label">The displayed group heading.</param>
/// <param name="PreviewCount">The number of initially visible results, or null to show the full group.</param>
public sealed record OmniboxSuggestionGroup(string Label, int? PreviewCount = null);

/// <summary>Describes an action associated with a suggestion.</summary>
/// <param name="Label">The displayed action label.</param>
/// <param name="ExecuteAsync">Performs the action.</param>
/// <param name="CloseEditor">Whether to dismiss the editor before running the action.</param>
public sealed record OmniboxSuggestionAction(string Label, Func<CancellationToken, Task> ExecuteAsync, bool CloseEditor = false);

/// <summary>Describes the outcome returned by an asynchronous submission handler.</summary>
/// <param name="Accepted">Whether to complete the edit.</param>
/// <param name="Text">The canonical text to commit, or null to preserve the committed text.</param>
public sealed record OmniboxSubmissionResult(bool Accepted, string? Text = null);

/// <summary>Describes a selectable omnibox result.</summary>
/// <param name="Label">The result's display label.</param>
[WinRT.GeneratedBindableCustomProperty(
    [nameof(Label), nameof(Text), nameof(Description), nameof(IconSource), nameof(Value), nameof(SecondaryText)], [])]
public sealed partial record OmniboxSuggestion(string Label)
{
    internal OmniboxScope? Scope { get; init; }

    internal OmniboxSuggestion? FirstHiddenResult { get; init; }

    internal bool IsStatus { get; init; }

    internal string? StatusLabel { get; init; }

    internal string? AutomationLabel { get; init; }

    /// <summary>Gets the text to submit for this result, or null to use its label.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the result's secondary text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the supplementary text displayed at the trailing edge of the row.</summary>
    public string? SecondaryText { get; init; }

    /// <summary>Gets the optional group containing this result.</summary>
    public OmniboxSuggestionGroup? Group { get; init; }

    /// <summary>Gets whether this result has actions supplied by the control's action provider.</summary>
    public bool HasActions { get; init; }

    /// <summary>Gets the result's optional icon.</summary>
    public IconSource? IconSource { get; init; }

    /// <summary>Gets the application object represented by this result.</summary>
    public object? Value { get; init; }

    /// <summary>Gets an optional command to execute when this result is accepted.</summary>
    public ICommand? Command { get; init; }

    /// <summary>Gets the parameter passed to <see cref="Command"/>.</summary>
    public object? CommandParameter { get; init; }

    /// <summary>Returns the display label.</summary>
    public override string ToString()
    {
        return this.Label;
    }
}

/// <summary>Describes a submission before the control commits text or invokes a command.</summary>
public sealed partial class OmniboxQuerySubmittedEventArgs : EventArgs
{
    /// <summary>Gets the draft and active scope at submission time.</summary>
    public OmniboxQuery Query { get; }

    /// <summary>Gets the selected suggestion, if any.</summary>
    public OmniboxSuggestion? Suggestion { get; }

    /// <summary>Gets or sets the text that will be committed when <see cref="UpdateText"/> is true.</summary>
    public string Text { get; set; }

    /// <summary>Gets or sets whether to copy <see cref="Text"/> to the control after submission.</summary>
    public bool UpdateText { get; set; }

    /// <summary>Gets or sets whether to keep the draft open and skip committing text and running the command.</summary>
    public bool Cancel { get; set; }

    internal OmniboxQuerySubmittedEventArgs(OmniboxQuery query, OmniboxSuggestion? suggestion)
    {
        this.Query = query;
        this.Suggestion = suggestion;
        this.Text = suggestion?.Text ?? suggestion?.Label ?? query.Text;
        this.UpdateText = suggestion?.Command is null;
    }
}
