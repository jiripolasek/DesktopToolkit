// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A compact floating find and replace card. Hosts place it over the top-right corner of the document.</summary>
internal sealed partial class MarkdownFindBar : StackPanel
{
    private readonly Func<string, MarkdownSearchOptions, IReadOnlyList<MarkdownSearchMatch>> _find;
    private readonly Func<MarkdownSearchMatch, bool> _reveal;
    private readonly Func<MarkdownSearchMatch, string, bool>? _replace;
    private readonly Func<string, string, MarkdownSearchOptions, int>? _replaceAll;
    private readonly Action _returnFocus;
    private readonly Func<int> _caret;
    private readonly TextBox _query = new() { MinWidth = 0 };
    private readonly TextBox _replacement = new() { MinWidth = 0 };

    private readonly TextBlock _status = new()
    {
        FontSize = 12,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new(6, 0, 4, 0),
        MinWidth = 44,
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Right
    };

    private readonly Grid _layout = new() { ColumnSpacing = 2, RowSpacing = 4 };
    private readonly List<(ButtonBase Button, string Key)> _actions = [];
    private readonly Button _showReplace;
    private readonly ToggleButton _case;
    private readonly ToggleButton _word;
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Button _one;
    private readonly Button _all;
    private bool _replaceShown;
    private (string Key, object[] Arguments)? _message;
    private MarkdownSearchMatch? _current;
    private int _origin;
    private bool _refreshQueued;
    private int _revision;

    private MarkdownSearchOptions Options => (this._case.IsChecked == true ? MarkdownSearchOptions.MatchCase : 0)
                                             | (this._word.IsChecked == true ? MarkdownSearchOptions.WholeWord : 0);

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    internal MarkdownFindBar(
        Func<string, MarkdownSearchOptions, IReadOnlyList<MarkdownSearchMatch>> find,
        Func<MarkdownSearchMatch, bool> reveal,
        Func<MarkdownSearchMatch, string, bool>? replace,
        Func<string, string, MarkdownSearchOptions, int>? replaceAll,
        Action returnFocus,
        Func<int> caret)
    {
        this._find = find;
        this._reveal = reveal;
        this._replace = replace;
        this._replaceAll = replaceAll;
        this._returnFocus = returnFocus;
        this._caret = caret;
        this.Visibility = Visibility.Collapsed;
        this.HorizontalAlignment = HorizontalAlignment.Right;
        this.VerticalAlignment = VerticalAlignment.Top;
        this.Margin = new(0, 8, 24, 0);
        this.MaxWidth = 400;
        this.Padding = new(4);
        this.CornerRadius = new(8);
        this.BorderThickness = new(1);
        var styles = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Markdown/Themes/MarkdownFindBarResources.xaml"),
        };
        this.Style = (Style)styles["MarkdownFindBarStyle"];
        this.Shadow = new ThemeShadow();
        this.Translation = new(0, 0, 16);
        AutomationProperties.SetAutomationId(this._query, "MarkdownFindQuery");
        AutomationProperties.SetAutomationId(this._replacement, "MarkdownReplacement");
        AutomationProperties.SetLiveSetting(this._status, AutomationLiveSetting.Polite);
        this._status.Style = (Style)styles["MarkdownFindBarStatusStyle"];

        this._showReplace = this.ActionButton("ShowReplacement", Glyph(0xE76C), () => this.ShowReplacement(!this._replaceShown));
        this._showReplace.Width = 24;
        this._case = this.Toggle("MatchCase", null, "Aa");
        this._word = this.Toggle("WholeWord", null, "ab");
        this._word.Content = new TextBlock { Text = "ab", TextDecorations = Windows.UI.Text.TextDecorations.Underline, FontSize = 13 };
        this._case.Click += (_, _) => this.StartSearch();
        this._word.Click += (_, _) => this.StartSearch();
        this._case.Style = this._word.Style = (Style)styles["MarkdownFindBarToggleButtonStyle"];
        this._previous = this.ActionButton("PreviousMatch", Glyph(0xE70E), () => this.Move(true));
        this._next = this.ActionButton("NextMatch", Glyph(0xE70D), () => this.Move(false));
        var close = this.ActionButton("CloseFind", Glyph(0xE711), this.Close);
        this._one = this.ActionButton("ReplaceMatch", Glyph(0xE8AB), this.ReplaceCurrent);
        this._all = this.ActionButton("ReplaceAll", Glyph(0xE8B3), this.ReplaceEvery);

        // Row 0: [replace toggle] query [status] [Aa] [ab] [prev] [next] [close]
        // Row 1:                  replacement     [one] [all]
        foreach (var width in new[]
                 {
                     GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto,
                     GridLength.Auto, GridLength.Auto, GridLength.Auto
                 })
        {
            this._layout.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        this._layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        this._layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Place(this._showReplace, 0, 0);
        Place(this._query, 0, 1);
        Place(this._status, 0, 2);
        Place(this._case, 0, 3);
        Place(this._word, 0, 4);
        Place(this._previous, 0, 5);
        Place(this._next, 0, 6);
        Place(close, 0, 7);
        Place(this._replacement, 1, 1, 4);
        Place(this._one, 1, 5);
        Place(this._all, 1, 6);
        this.Children.Add(this._layout);
        this._showReplace.Visibility = replace is null ? Visibility.Collapsed : Visibility.Visible;
        this.RefreshStrings();
        WinUIResourceStrings.ObserveChanges(this, this.RefreshStrings);

        this._query.TextChanged += (_, _) => this.StartSearch();
        this._query.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                this.Move(Down(VirtualKey.Shift));
            }
        };
        this._replacement.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                this.ReplaceCurrent();
            }
        };

        void Place(FrameworkElement element, int row, int column, int span = 1)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            Grid.SetColumnSpan(element, span);
            this._layout.Children.Add(element);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Keep the search field usable when an inline result message would crowd it out.
        var width = Math.Min(availableSize.Width, this.MaxWidth);
        this._status.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var below = width - this._status.DesiredSize.Width < 296;
        if (below != (Grid.GetRow(this._status) == 2))
        {
            if (below)
            {
                this._layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            else
            {
                this._layout.RowDefinitions.RemoveAt(2);
            }

            Grid.SetRow(this._status, below ? 2 : 0);
            Grid.SetColumn(this._status, below ? 0 : 2);
            Grid.SetColumnSpan(this._status, below ? this._layout.ColumnDefinitions.Count : 1);
        }

        var desired = base.MeasureOverride(availableSize);
        return new Size(width, desired.Height);
    }

    private void RefreshStrings()
    {
        this._query.PlaceholderText = WinUIResourceStrings.Get("FindText");
        this._replacement.PlaceholderText = WinUIResourceStrings.Get("ReplacementText");
        WinUIResourceStrings.SetDefaultAutomationName(this._query, this._query.PlaceholderText);
        WinUIResourceStrings.SetDefaultAutomationName(this._replacement, this._replacement.PlaceholderText);
        foreach (var (button, key) in this._actions)
        {
            var label = WinUIResourceStrings.Get(key);
            ToolTipService.SetToolTip(button, label);
            WinUIResourceStrings.SetDefaultAutomationName(button, label);
        }

        this.ShowReplacement(this._replaceShown);
        this.RefreshMessage();
    }

    private static string Glyph(int code)
    {
        return ((char)code).ToString();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private static Style? SubtleStyle(string key)
    {
        return Application.Current.Resources.TryGetValue(key, out var value) && value is Style style ? style : null;
    }

    private Button ActionButton(string key, string glyph, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 14 },
            Width = 30,
            Height = 30,
            Padding = new(0),
            VerticalAlignment = VerticalAlignment.Center
        };
        if (SubtleStyle("SubtleButtonStyle") is { } style)
        {
            button.Style = style;
        }

        this._actions.Add((button, key));
        AutomationProperties.SetAutomationId(button, "Markdown" + key);
        button.Click += (_, _) => action();
        return button;
    }

    private ToggleButton Toggle(string key, string? glyph, string? text = null)
    {
        var button = new ToggleButton
        {
            Content = glyph is null ? new TextBlock { Text = text, FontSize = 13 } : new FontIcon { Glyph = glyph, FontSize = 12 },
            Width = 30,
            Height = 30,
            Padding = new(0),
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new(0),
        };
        this._actions.Add((button, key));
        AutomationProperties.SetAutomationId(button, "Markdown" + key);
        return button;
    }

    internal IEnumerable<FrameworkElement> AccessibleChildren()
    {
        return this._layout.Children.OfType<FrameworkElement>()
            .Where(child => child.Visibility == Visibility.Visible && child != this._status).Append(this._status);
    }

    internal void SetReadOnly(bool readOnly)
    {
        this._showReplace.IsEnabled = !readOnly && this._replace is not null;
        if (!this._showReplace.IsEnabled)
        {
            this.ShowReplacement(false);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    private void ShowReplacement(bool show)
    {
        this._replaceShown = show;
        AutomationProperties.SetItemStatus(this._showReplace, WinUIResourceStrings.Get(show ? "ReplacementExpanded" : "ReplacementCollapsed"));
        ((FontIcon)this._showReplace.Content).Glyph = show ? Glyph(0xE70D) : Glyph(0xE76C);
        this._replacement.Visibility = this._one.Visibility = this._all.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Open(bool replace, string seed)
    {
        this._origin = this._caret();
        this.Visibility = Visibility.Visible;
        this.ShowReplacement(replace);
        if (seed.Length is > 0 and <= 256 && !seed.AsSpan().ContainsAny('\r', '\n', '\uFFFC'))
        {
            this._query.Text = seed;
        }

        this.StartSearch();
        this._query.Focus(FocusState.Programmatic);
        this._query.SelectAll();
    }

    internal void Close()
    {
        this.Close(true);
    }

    internal void Close(bool returnFocus)
    {
        if (this.Visibility != Visibility.Visible)
        {
            return;
        }

        this.Visibility = Visibility.Collapsed;
        if (returnFocus)
        {
            this._returnFocus();
        }
    }

    internal void InvalidateMatches()
    {
        this._current = null;
        if (this.Visibility != Visibility.Visible || this._refreshQueued)
        {
            return;
        }

        var revision = this._revision;
        this._refreshQueued = this.DispatcherQueue.TryEnqueue(() =>
        {
            this._refreshQueued = false;
            if (this.Visibility == Visibility.Visible && revision == this._revision)
            {
                this.Describe(this._find(this._query.Text, this.Options));
            }
        });
    }

    private void StartSearch()
    {
        this._current = null;
        if (this.Visibility == Visibility.Visible)
        {
            this.Move(false, fromOrigin: true);
        }
    }

    private void Move(bool previous, bool fromOrigin = false)
    {
        var matches = this._find(this._query.Text, this.Options);
        var selected = MarkdownSearch.Step(matches, this._current, fromOrigin ? this._origin : this._caret(), previous, wrap: true);
        this._current = null;
        if (selected is not null && this._reveal(selected))
        {
            this._current = selected;
        }

        this.Describe(matches);
    }

    private void Describe(IReadOnlyList<MarkdownSearchMatch> matches)
    {
        this._revision++;
        var number = this._current is null
            ? 0
            : Enumerable.Range(0, matches.Count).FirstOrDefault(
                  i => matches[i].SourceStart == this._current.SourceStart && matches[i].Document == this._current.Document, -1)
              + 1;
        this._previous.IsEnabled = this._next.IsEnabled = this._all.IsEnabled = matches.Count > 0;
        this._one.IsEnabled = number > 0;
        this._message = this._query.Text.Length == 0 ? null :
            number > 0 ? ("MatchNumber", [number, matches.Count]) :
            matches.Count == 0 ? ("NoMatches", []) : ("MatchCount", [matches.Count]);
        this.RefreshMessage();
    }

    private void RefreshMessage()
    {
        this._status.Text = this._message is not { } message ? string.Empty :
            message.Arguments.Length == 0 ? WinUIResourceStrings.Get(message.Key) :
            WinUIResourceStrings.FormatDefault(message.Key, message.Arguments);
    }

    private void ReplaceCurrent()
    {
        if (this._current is not { } match || this._replace is null)
        {
            return;
        }

        if (match.Text == this._replacement.Text)
        {
            this.Move(false);
            return;
        }

        if (!this._replace(match, this._replacement.Text))
        {
            this._message = ("CannotReplace", []);
            this.RefreshMessage();
            return;
        }

        this.Move(false);
    }

    private void ReplaceEvery()
    {
        if (this._replaceAll is null)
        {
            return;
        }

        var changed = this._replaceAll(this._query.Text, this._replacement.Text, this.Options);
        this._current = null;
        this.Describe(this._find(this._query.Text, this.Options));
        this._message = ("ReplacedCount", [changed]);
        this.RefreshMessage();
    }

    private static bool Down(VirtualKey key)
    {
        return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }

    // findKeys false leaves Ctrl+F and Ctrl+H to the caller's own shortcut table.
    internal static void Shortcut(KeyRoutedEventArgs e, Func<bool, bool> open, MarkdownFindBar? bar, bool findKeys = true)
    {
        if (e.Handled || Down(VirtualKey.Menu))
        {
            return;
        }

        var control = Down(VirtualKey.Control);
        var shift = Down(VirtualKey.Shift);
        if (control && !shift && e.Key is VirtualKey.F or VirtualKey.H)
        {
            if (findKeys)
            {
                e.Handled = open(e.Key == VirtualKey.H);
            }
        }
        else if (!control && e.Key == VirtualKey.F3)
        {
            if (bar is null || bar._query.Text.Length == 0)
            {
                e.Handled = open(false);
            }
            else
            {
                bar.Move(shift);
                e.Handled = true;
            }
        }
        else if (!control && e.Key == VirtualKey.Escape && bar?.Visibility == Visibility.Visible)
        {
            bar.Close();
            e.Handled = true;
        }
    }
}
