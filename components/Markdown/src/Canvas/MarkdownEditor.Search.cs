// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly MarkdownSearch _search = new();
    private MarkdownFindBar? _findBar;

    internal IEnumerable<Microsoft.UI.Xaml.FrameworkElement> FindControls =>
        this._findBar is { Visibility: Microsoft.UI.Xaml.Visibility.Visible } bar
            ? bar.AccessibleChildren()
            : Array.Empty<Microsoft.UI.Xaml.FrameworkElement>();

    /// <summary>Opens the built-in search bar and optionally shows replacement controls.</summary>
    /// <param name="replace">True to include replacement controls.</param>
    /// <returns>False if the Find bar is disabled or replacement is requested in read-only mode. Otherwise, true.</returns>
    public bool ShowFindBar(bool replace = false)
    {
        if (this.Configuration?.IsFindBarEnabled == false || replace && this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (this._findBar is null)
        {
            this._findBar = new(
                this.FindAll, this.RevealMatch, this.ReplaceMatch, this.ReplaceAll, () => this.FocusDocument(),
                () => this.Selection.ActiveSourceOffset);
            this.FindHost.Children.Add(this._findBar);
        }

        this._findBar.SetReadOnly(this.IsReadOnly);
        this._findBar.Open(replace, this.FindSelection());
        return true;
    }

    internal string FindSelection()
    {
        var selection = this.Session.Selection;
        return selection.End - selection.Start is > 0 and <= 256 ? this.Session.Document.Text[selection.Start..selection.End] : "";
    }

    private void SearchBarShortcut(KeyRoutedEventArgs e)
    {
        if (this.Configuration?.IsFindBarEnabled == false || e.Handled)
        {
            return;
        }

        var control = Down(Windows.System.VirtualKey.Control);
        var alt = Down(Windows.System.VirtualKey.Menu);
        var command = alt && (!control || AltGrDown())
            ? null
            : this.PressedCommand(e.Key, control, Down(Windows.System.VirtualKey.Shift), alt);
        if (command is MarkdownEditorCommand.Find or MarkdownEditorCommand.Replace)
        {
            e.Handled = this.ShowFindBar(command == MarkdownEditorCommand.Replace);
            return;
        }

        MarkdownFindBar.Shortcut(e, this.ShowFindBar, this._findBar, findKeys: false);
    }

    /// <summary>Finds non-overlapping literal matches in formatted reading order, including folded sections.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="options">Case sensitivity and word boundaries to use for matching.</param>
    /// <returns>Non-overlapping matches in reading order for the current document revision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> contains unknown flags.</exception>
    public IReadOnlyList<MarkdownSearchMatch> FindAll(string query, MarkdownSearchOptions options = MarkdownSearchOptions.None)
    {
        this.FlushInput();
        var doc = this.Session.Document;
        return this._search.Find(doc.Snapshot, doc.ShowFrontMatter, query, options, doc);
    }

    /// <summary>Finds the next match after a previous result, or from the caret when no result is supplied.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="after">A previous result in this revision, or null to start at the caret.</param>
    /// <param name="options">Case sensitivity and word boundaries to use for matching.</param>
    /// <param name="wrap">True to continue from the other end of the document when the search reaches a boundary.</param>
    /// <returns>The next match, or null if none is available or the supplied result is stale.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> contains unknown flags.</exception>
    public MarkdownSearchMatch? FindNext(
        string query,
        MarkdownSearchMatch? after = null,
        MarkdownSearchOptions options = MarkdownSearchOptions.None,
        bool wrap = true)
    {
        return MarkdownSearch.Step(this.FindAll(query, options), after, this.Selection.ActiveSourceOffset, false, wrap);
    }

    /// <summary>Finds the previous match before a previous result, or before the caret.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="before">A previous result in this revision, or null to start at the caret.</param>
    /// <param name="options">Case sensitivity and word boundaries to use for matching.</param>
    /// <param name="wrap">True to continue from the other end of the document when the search reaches a boundary.</param>
    /// <returns>The previous match, or null if none is available or the supplied result is stale.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> contains unknown flags.</exception>
    public MarkdownSearchMatch? FindPrevious(
        string query,
        MarkdownSearchMatch? before = null,
        MarkdownSearchOptions options = MarkdownSearchOptions.None,
        bool wrap = true)
    {
        return MarkdownSearch.Step(this.FindAll(query, options), before, this.Selection.ActiveSourceOffset, true, wrap);
    }

    /// <summary>Expands enclosing disclosures, selects the result and scrolls it into view. Stale results return false.</summary>
    /// <param name="match">Match from the current document revision.</param>
    /// <returns>True if the result could be revealed. A stale or hidden match returns false.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="match"/> is null.</exception>
    public bool RevealMatch(MarkdownSearchMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);
        this.FlushInput();
        if (match.Document != this.Document)
        {
            return false;
        }

        this.Session.RevealDisclosures(match.SourceStart);
        if (match.Resolve(this.Session.Document) is not { } range)
        {
            return false;
        }

        this.Session.Select(range.Anchor, range.Active);
        this.Reveal(range.Start, alignToTop: true);
        return true;
    }

    /// <summary>Replaces a current match with literal text in one undo step. Returns false if no edit was made.</summary>
    /// <param name="match">Result in the current document revision.</param>
    /// <param name="replacement">Literal text to insert. Use an empty string to remove the match.</param>
    /// <returns>True if the match was replaced. A stale or uneditable match returns false.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public bool ReplaceMatch(MarkdownSearchMatch match, string replacement)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(replacement);
        this.FlushInput();
        if (this.IsReadOnly || match.Document != this.Document)
        {
            return false;
        }

        if (!match.Projection.Editing || match.Projection.ShowFrontMatter != this.Session.Document.ShowFrontMatter)
        {
            var local = this.FindAll(match.Text, MarkdownSearchOptions.MatchCase).FirstOrDefault(candidate =>
                candidate.SourceStart == match.SourceStart && candidate.SourceLength == match.SourceLength);
            if (local is null)
            {
                return false;
            }

            match = local;
        }

        return this.Session.ReplaceMatches(new[] { match }, replacement) == 1;
    }

    /// <summary>Replaces all matches atomically and returns the number changed. Undo restores the prior selection and source.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="replacement">Literal replacement text, or an empty string to remove matches.</param>
    /// <param name="options">Case sensitivity and word boundaries to use for matching.</param>
    /// <returns>Number of replacements committed in one undo step, or zero when no edit was applied.</returns>
    /// <exception cref="ArgumentNullException">The query or replacement is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> contains unknown flags.</exception>
    public int ReplaceAll(string query, string replacement, MarkdownSearchOptions options = MarkdownSearchOptions.None)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var matches = this.FindAll(query, options);
        return this.IsReadOnly ? 0 : this.Session.ReplaceMatches(matches, replacement);
    }
}
