// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownViewer
{
    private readonly MarkdownSearch _search = new();
    private MarkdownFindBar? _findBar;
    private Panel? _findHost;
    private readonly TranslateTransform _findBarPlacement = new();

    /// <summary>Opens the built-in Find bar in the default control template.</summary>
    /// <returns>True when the Find bar opened. A disabled bar or a template without a Find host returns false.</returns>
    public bool ShowFindBar()
    {
        if (this.Configuration?.IsFindBarEnabled == false)
        {
            return false;
        }

        this.ApplyTemplate();
        if (this._findHost is null)
        {
            return false;
        }

        if (this._findBar is null)
        {
            this._findBar = new(this.FindAll, this.RevealMatch, null, null, () => this._viewport?.FocusDocument(), () => 0);
            this.PositionFindBar();
            this._findHost.Children.Add(this._findBar);
        }

        this._findBar.Open(false, this._viewport?.FindSelection() ?? "");
        return true;
    }

    private void PositionFindBar()
    {
        if (this._findBar is { } bar)
        {
            bar.RenderTransform = this._scrollWithParent ? this._findBarPlacement : null;
            this.UpdateFindBarPlacement();
        }
    }

    private void UpdateFindBarPlacement()
    {
        if (this._scrollWithParent && this._findBar is { } bar && this._findHost is { } host && this._surface is { } surface)
        {
            var top = double.IsFinite(this._parentViewport.Top) ? this._parentViewport.Top : 0;
            var y = surface.TransformToVisual(host).TransformPoint(new(0, top)).Y;
            this._findBarPlacement.Y = Math.Clamp(y, 0, Math.Max(0, host.ActualHeight - bar.ActualHeight - bar.Margin.Top));
        }
    }

    /// <summary>Finds non-overlapping literal matches, including folded sections and words split by formatting.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="options">Case sensitivity and word boundaries to use for matching.</param>
    /// <returns>Non-overlapping matches in reading order for the current document revision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> contains unknown flags.</exception>
    public IReadOnlyList<MarkdownSearchMatch> FindAll(string query, MarkdownSearchOptions options = MarkdownSearchOptions.None)
    {
        return this._viewport?.FindAll(query, options) ?? this._search.Find(this.Document, this.ShowFrontMatter, query, options);
    }

    /// <summary>Finds the next result, starting at the beginning when no previous result is supplied.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="after">A previous result in this revision, or null to start at the beginning.</param>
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
        return MarkdownSearch.Step(this.FindAll(query, options), after, 0, false, wrap);
    }

    /// <summary>Finds the previous result, starting at the end when no previous result is supplied.</summary>
    /// <param name="query">Single-line literal to find in formatted text. An empty query produces no matches.</param>
    /// <param name="before">A previous result in this revision, or null to start at the end.</param>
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
        return MarkdownSearch.Step(this.FindAll(query, options), before, int.MaxValue, true, wrap);
    }

    /// <summary>Reveals the result and selects its native text. A host-rendered block is revealed at its anchor.</summary>
    /// <param name="match">Match from the current document revision.</param>
    /// <returns>True if the result could be revealed. A stale or hidden match returns false.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="match"/> is null.</exception>
    public bool RevealMatch(MarkdownSearchMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return this.IsLoaded && this._viewport?.RevealMatch(match) == true;
    }
}
