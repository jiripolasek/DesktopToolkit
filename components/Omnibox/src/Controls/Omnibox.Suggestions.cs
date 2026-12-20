// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class Omnibox
{
    private readonly OmniboxSuggestionRows _rows = new(null);
    private readonly HashSet<OmniboxSuggestionGroup> _expandedGroups = [];
    private readonly HashSet<ICommand> _observedCommands = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyList<OmniboxSuggestion> _results = [];
    private OmniboxSuggestionRows[] _groups = [];
    private ICollectionView? _groupView;
    private ListView? _suggestionsList;
    private OmniboxSuggestion? _preview;
    private (string Draft, bool Backwards)? _pendingTab;
    private bool _rowsCurrent;
    private bool _invokingSuggestion;

    private CancellationTokenSource? _submission;
    private CancellationTokenSource? _actionRequest;
    private MenuFlyout? _actionMenu;
    private VirtualKey? _actionKey;

    private string? PreviewText => this._preview?.Scope?.Keyword ?? (this._preview is { } preview ? preview.Text ?? preview.Label : null);

    private string InputText => this._input?.Text ?? this._editor?.Text ?? this._draft;

    private bool HasCurrentRows => this._rowsCurrent && (this.InputText == this._draft || this.InputText == this.PreviewText);

    private bool IsResultListOpen =>
        (this._suggestionPanel?.Visibility == Visibility.Visible) || this._editor?.IsSuggestionListOpen == true;

    private async Task RequestSuggestionsAsync(OmniboxSuggestionReason reason)
    {
        this.CancelSuggestionRequest();
        if (this._editor is null || !this.HasFocus(this._editorHost))
        {
            return;
        }

        var query = new OmniboxQuery(this._draft, this._activeScope) { Reason = reason };
        if (reason != OmniboxSuggestionReason.Opened && query.Scope is null && query.Text.Length > 0)
        {
            var scopes = this.Scopes.Where(scope => MatchesScopePrefix(scope, query.Text)).Select(scope =>
                new OmniboxSuggestion(scope.Keyword)
                {
                    Scope = scope, Description = scope.PlaceholderText, SecondaryText = scope.Alias, IconSource = scope.IconSource,
                }).ToArray();
            if (scopes.Length > 0)
            {
                this.SetSuggestions(scopes);
                return;
            }
        }

        if (this.SuggestionProvider is not { } provider)
        {
            this.SetSuggestions([]);
            return;
        }

        using var request = new CancellationTokenSource();
        this._suggestionsRequest = request;
        var loading = this.DispatcherQueue.CreateTimer();
        loading.Interval = TimeSpan.FromMilliseconds(600);
        loading.IsRepeating = false;
        loading.Tick += (_, _) =>
        {
            if (ReferenceEquals(this._suggestionsRequest, request))
            {
                this.AnnounceSuggestions(this.Strings.LoadingSuggestions);
            }
        };
        loading.Start();
        try
        {
            if (reason == OmniboxSuggestionReason.Input && query.Scope is null)
            {
                await Task.Delay(120, request.Token);
            }

            var items = await provider(query, request.Token);
            if (ReferenceEquals(this._suggestionsRequest, request)
                && this.IsEditing
                && this.HasFocus(this._editorHost)
                && this.InputText == query.Text)
            {
                this.SetSuggestions(items);
            }
        }
        catch (Exception exception)
        {
            if (ReferenceEquals(this._suggestionsRequest, request))
            {
                this.ClearSuggestions();
                this.AnnounceSuggestions(this.Strings.SuggestionsUnavailable);
                this.SuggestionsFailed?.Invoke(this, exception);
            }
        }
        finally
        {
            loading.Stop();
            if (ReferenceEquals(this._suggestionsRequest, request))
            {
                this._suggestionsRequest = null;
            }
        }
    }

    private void CancelSuggestionRequest()
    {
        var request = this._suggestionsRequest;
        this._suggestionsRequest = null;
        foreach (var command in this._observedCommands)
        {
            command.CanExecuteChanged -= this.OnCanExecuteChanged;
        }

        this._observedCommands.Clear();
        this.SetRowsCurrent(false);
        request?.Cancel();
    }

    private void ClearSuggestions()
    {
        this.CancelSuggestionRequest();
        this._preview = null;
        this._pendingTab = null;
        this._results = [];
        this._expandedGroups.Clear();
        this.SetSuggestionListOpen(false);
        this.UpdateSuggestionRows();
    }

    private void SetSuggestions(IReadOnlyList<OmniboxSuggestion> items)
    {
        if (items.Count == 0 && this._activeScope?.EmptyMessage is { Length: > 0 } empty)
        {
            items = new[] { new OmniboxSuggestion(empty) { IsStatus = true } };
        }

        this._results = items.ToArray();
        foreach (var item in this._results)
        {
            if (item.Command is { } command && this._observedCommands.Add(command))
            {
                command.CanExecuteChanged += this.OnCanExecuteChanged;
            }
        }

        this.UpdateSuggestionHint();
        this._expandedGroups.Clear();
        this.UpdateSuggestionRows();
        this.SetRowsCurrent(true);
        this.SetSuggestionListOpen(this._results.Count > 0);
        if (this._results.Count > 0 || this.SuggestionProvider is not null)
        {
            this.AnnounceSuggestions(
                this._results is [{ IsStatus: true } status] ? status.Label : this.Strings.FormatSuggestionCount(this._results.Count));
        }

        if (this._pendingTab is { } pending)
        {
            this._pendingTab = null;
            if (pending.Draft == this._draft && pending.Draft == this.InputText && this.HasFocus(this._input))
            {
                if (!this.NavigateByTab(pending.Backwards))
                {
                    // The original Tab was handled while waiting for results.
                    FocusManager.TryMoveFocus(pending.Backwards ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next);
                }
            }
        }
    }

    private void RefreshSuggestionLabels()
    {
        this._presentationResources?.RefreshActionLabels();
        if (!this._rowsCurrent)
        {
            this.UpdateSuggestionTemplate(grouped: false);
            return;
        }

        var selected = this._suggestionsList?.SelectedIndex ?? -1;
        this.UpdateSuggestionRows();
        if (selected >= 0 && this._suggestionsList is { } list && selected < list.Items.Count)
        {
            list.SelectedIndex = selected;
        }
    }

    private void OnTabCompletionChanged()
    {
        this._pendingTab = null;
        this.UpdateSuggestionHint();
    }

    private void UpdateSuggestionHint()
    {
        if (this.UseWindowedPresentation && this._editor is { } editor)
        {
            var strings = this.Strings;
            editor.Description = this._results switch
            {
                [{ IsStatus: true }] => strings.DismissSuggestionsHint,
                [{ Scope: not null }] when this.IsTabCompletionEnabled => strings.ScopeCompletionHint,
                _ => this._activeScope?.SuggestionHint ?? strings.GetSuggestionHint(this.IsTabCompletionEnabled),
            };
        }
    }

    private void UpdateSuggestionTemplate(bool grouped)
    {
        if (this._editor is { } editor)
        {
            editor.ItemTemplate
                = this.UseWindowedPresentation || grouped || this._results.Any(item => item.HasActions || item.SecondaryText is not null)
                    ? null
                    : this.SuggestionItemTemplate ?? this._defaultSuggestionTemplate;
        }
    }

    private void UpdateSuggestionIconColumn()
    {
        this._presentationResources?.UpdateIconColumn(
            this.SuggestionIconColumnMode switch
            {
                OmniboxSuggestionIconColumnMode.Always => true,
                OmniboxSuggestionIconColumnMode.Never => false,
                _ => this._groups.Length == 0
                    ? this._results.Any(item => item.IconSource is not null)
                    : this._groups.Any(group => group.Any(item => item.IconSource is not null)),
            });
    }

    private void UpdateSuggestionRows()
    {
        if (this._editor is not { } editor)
        {
            return;
        }

        var grouped = this._results.Any(item => item.Group is not null);
        this.UpdateSuggestionTemplate(grouped);
        if (grouped)
        {
            var previous = this._groups.ToLookup(group => group.Key);
            var groups = this._results.GroupBy(item => item.Group)
                .Select(group => this.UpdateGroup(group, previous[group.Key].FirstOrDefault())).ToArray();
            if (!this._groups.SequenceEqual(groups))
            {
                this._groups = groups;
                this._groupView = null;
            }

            this.UpdateSuggestionIconColumn();
            if (this._suggestionPanel is not null)
            {
                this._groupView ??= new CollectionViewSource { IsSourceGrouped = true, Source = this._groups }.View;
                this.SetItemsSource(this._groupView);
                return;
            }

            this._rows.Update(
                groups.SelectMany(group =>
                    group.Label.Length > 0 ? group.Prepend(new OmniboxSuggestion(group.Label) { IsStatus = true }) : group).ToArray());
        }
        else
        {
            this._groups = [];
            this._groupView = null;
            this.UpdateSuggestionIconColumn();
            this._rows.Update(this._results);
        }

        if (!ReferenceEquals(editor.ItemsSource, this._rows))
        {
            editor.ItemsSource = this._rows;
        }

        if (this._suggestionsList is { } list && !ReferenceEquals(list.ItemsSource, this._rows))
        {
            list.ItemsSource = this._rows;
        }
    }

    private OmniboxSuggestionRows UpdateGroup(IGrouping<OmniboxSuggestionGroup?, OmniboxSuggestion> grouping, OmniboxSuggestionRows? group)
    {
        var key = grouping.Key;
        group ??= new OmniboxSuggestionRows(key);
        var items = grouping.ToArray();
        if (key?.PreviewCount is { } count && count >= 0 && count < items.Length && !this._expandedGroups.Contains(key))
        {
            var more = new OmniboxSuggestion(key.Label)
            {
                Group = key,
                FirstHiddenResult = items[count],
                AutomationLabel = this.Strings.FormatShowMore(key.Label),
                StatusLabel = this.Strings.ShowMore,
            };
            group.Label = string.Empty;
            group.Update((OmniboxSuggestion[])[more, .. items.Take(count)]);
        }
        else
        {
            group.Label = key?.Label ?? string.Empty;
            group.Update(items);
        }

        return group;
    }

    private void SetItemsSource(ICollectionView source)
    {
        if (this._editor is { } editor && !ReferenceEquals(editor.ItemsSource, source))
        {
            editor.ItemsSource = source;
        }

        if (this._suggestionsList is { } list && !ReferenceEquals(list.ItemsSource, source))
        {
            list.ItemsSource = source;
        }
    }

    private void SetRowsCurrent(bool current)
    {
        this._invokingSuggestion = false;
        this._rowsCurrent = current;
        if (this._suggestionsList is { } list)
        {
            list.SelectionMode = current ? ListViewSelectionMode.Single : ListViewSelectionMode.None;
            list.IsItemClickEnabled = current;
            list.SelectedIndex = -1;
        }
    }

    private void SetSuggestionListOpen(bool open)
    {
        if (this._editor is { } editor)
        {
            editor.IsSuggestionListOpen = open;
        }

        if (this._suggestionPanel is { } panel)
        {
            panel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    internal void ExpandSuggestionGroup(OmniboxSuggestion header)
    {
        if (!this.HasCurrentRows
            || header is not { Group: { } group, FirstHiddenResult: { } firstHidden }
            || !this._expandedGroups.Add(group))
        {
            return;
        }

        if (this.HasFocus(this._suggestionsList))
        {
            this._input?.Focus(FocusState.Programmatic);
        }

        this.UpdateSuggestionRows();
        this.SetSuggestionListOpen(true);
        var results = this._results;
        this.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (ReferenceEquals(this._results, results) && this.HasCurrentRows && this._suggestionsList is { } list)
                {
                    var index = list.Items.IndexOf(firstHidden);
                    list.SelectedIndex = index >= 0 && this.IsSelectable(firstHidden) ? index : -1;
                }
            });
    }

    private void OnSuggestionChosen(AutoSuggestBox editor, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if ((this.IsDisplayModeEnabled || this.IsTabCompletionEnabled)
            && this._activeScope is null
            && this.HasCurrentRows
            && args.SelectedItem is OmniboxSuggestion { IsStatus: false, FirstHiddenResult: null } item
            && this.IsSelectable(item))
        {
            this._preview = item;
            editor.Text = this.PreviewText!;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void HandleSuggestionKeys(KeyRoutedEventArgs args)
    {
        var list = this._suggestionsList;
        var focusedRow
            = list is not null
              && args.OriginalSource is DependencyObject source
              && OmniboxEditorResources.FindSuggestionRow(source) is { } row
              && list.IndexFromContainer(row) >= 0
                ? row
                : null;
        if (args.Key is VirtualKey.Up or VirtualKey.Down
            && this.IsResultListOpen
            && !NavigationVisuals.HasNavigationModifier()
            && list is not null)
        {
            args.Handled = !this.HasCurrentRows || this.MoveSelection(list, args.Key == VirtualKey.Up, wrap: true, focusedRow);
        }
        else if (args.Key == VirtualKey.Enter && focusedRow?.Content is OmniboxSuggestion focusedItem)
        {
            args.Handled = true;
            if (this.HasCurrentRows)
            {
                this.SubmitSelection(focusedItem);
            }
        }
        else if (args.Key == VirtualKey.Enter && list?.SelectedItem is OmniboxSuggestion { FirstHiddenResult: not null } header)
        {
            this.ExpandSuggestionGroup(header);
            args.Handled = true;
        }
        else if (args.Key == VirtualKey.Enter
                 && this.HasCurrentRows
                 && this.IsResultListOpen
                 && list?.SelectedItem is OmniboxSuggestion { IsStatus: false } selected)
        {
            args.Handled = true;
            this.SubmitSelection(selected);
        }
        else if (args.Key == VirtualKey.Z
                 && list is not null
                 && this.IsResultListOpen
                 && this.PreviewText == this.InputText
                 && this.HasFocus(this._input)
                 && NavigationVisuals.IsKeyDown(VirtualKey.Control)
                 && !NavigationVisuals.IsKeyDown(VirtualKey.Shift)
                 && !NavigationVisuals.IsKeyDown(VirtualKey.Menu))
        {
            this.RestoreDraft(list);
            args.Handled = true;
        }
        else if (args.Key == VirtualKey.Tab
                 && this.HasFocus(this._input)
                 && !NavigationVisuals.IsKeyDown(VirtualKey.Control)
                 && !NavigationVisuals.IsKeyDown(VirtualKey.Menu))
        {
            var backwards = NavigationVisuals.IsKeyDown(VirtualKey.Shift);
            if (!this.IsTabCompletionEnabled)
            {
                args.Handled = this.MoveFocusFromEditor(backwards);
                return;
            }

            var draft = this.InputText == this.PreviewText ? this._draft : this.InputText;
            if (!backwards && this._activeScope is null && draft.Length > 0 && this.FindCompletionScope(draft) is { } scope)
            {
                this.ChangeScope(scope, string.Empty);
                args.Handled = true;
            }
            else if (this._suggestionsRequest is not null || draft != this._draft)
            {
                this._pendingTab = (draft, backwards);
                args.Handled = true;
            }
            else
            {
                args.Handled = this.NavigateByTab(backwards);
            }
        }
    }

    private OmniboxScope? FindCompletionScope(string text)
    {
        return this.FindScope(text)
               ?? (this.Scopes.Where(scope => MatchesScopePrefix(scope, text)).Take(2).ToArray() is [var match] ? match : null);
    }

    private static bool MatchesScopePrefix(OmniboxScope scope, string text)
    {
        return text.Length > 0
               && (scope.Keyword.StartsWith(text, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(scope.Alias, text, StringComparison.OrdinalIgnoreCase));
    }

    private bool NavigateByTab(bool backwards)
    {
        if (this._suggestionsList is { } list
            && this.IsResultListOpen
            && this.HasCurrentRows
            && this.MoveSelection(list, backwards, wrap: false))
        {
            return true;
        }

        return this.MoveFocusFromEditor(backwards);
    }

    private bool MoveFocusFromEditor(bool backwards)
    {
        if (!this.IsDisplayModeEnabled)
        {
            this.ClearSuggestions();
            return false;
        }

        if (this._editButton is not null && this.XamlRoot?.Content is { } root)
        {
            var popup = this._editorPopup is { IsOpen: true } open ? open : null;
            var edit = 0;
            if (popup is not null)
            {
                popup.Closed += OnPopupClosed;
            }

            this.ResetEditor(restoreFocus: false);
            edit = this._focusRequest;
            return popup is not null || QueueFocus();

            void OnPopupClosed(object? sender, object args)
            {
                popup!.Closed -= OnPopupClosed;
                QueueFocus();
            }

            bool QueueFocus()
            {
                return this.DispatcherQueue.TryEnqueue(
                    Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                    {
                        if (edit != this._focusRequest || !this.IsLoaded || this._editButton is not { } target)
                        {
                            return;
                        }

                        this.UpdateLayout();
                        if (target.Focus(FocusState.Keyboard))
                        {
                            FocusManager.TryMoveFocus(
                                backwards ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next,
                                new FindNextElementOptions { SearchRoot = root });
                        }
                    });
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private bool MoveSelection(ListView list, bool backwards, bool wrap, ListViewItem? focusedRow = null)
    {
        var step = backwards ? -1 : 1;
        var count = list.Items.Count;
        var edge = backwards ? count - 1 : 0;
        var current = focusedRow is null ? list.SelectedIndex : list.IndexFromContainer(focusedRow);
        var index = current < 0 ? edge : current + step;
        for (var visited = 0; visited < count; visited++, index += step)
        {
            if (index < 0 || index >= count)
            {
                if (!wrap)
                {
                    break;
                }

                index = edge;
            }

            if (list.Items[index] is OmniboxSuggestion item && this.IsSelectable(item))
            {
                list.SelectedIndex = index;
                list.ScrollIntoView(item);
                if (focusedRow is not null)
                {
                    list.UpdateLayout();
                    (list.ContainerFromIndex(index) as Control)?.Focus(FocusState.Keyboard);
                }
                else if (this._input is { } input && this.HasFocus(input))
                {
                    var label = item.FirstHiddenResult is not null ? item.AutomationLabel : item.Label;
                    NavigationVisuals.Announce(input, label, "OmniboxSuggestions");
                }

                return true;
            }
        }

        if (current >= 0)
        {
            this.RestoreDraft(list);
            return true;
        }

        return wrap;
    }

    private void RestoreDraft(ListView list)
    {
        this._preview = null;
        list.SelectedIndex = -1;
        if (this._editor is { } editor)
        {
            editor.Text = this._draft;
        }

        this._input?.Select(this._draft.Length, 0);
    }

    private bool IsSelectable(OmniboxSuggestion item)
    {
        try
        {
            return !item.IsStatus && (item.Command?.CanExecute(item.CommandParameter) ?? true);
        }
        catch (Exception exception)
        {
            this.InteractionFailed?.Invoke(this, exception);
            return false;
        }
    }

    private void OnCanExecuteChanged(object? sender, EventArgs args)
    {
        if (this.DispatcherQueue.HasThreadAccess)
        {
            this.RefreshCommandRows();
        }
        else
        {
            this.DispatcherQueue.TryEnqueue(this.RefreshCommandRows);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void RefreshCommandRows()
    {
        if (!this._rowsCurrent || this._suggestionsList is not { } list)
        {
            return;
        }

        for (var index = 0; index < list.Items.Count; index++)
        {
            if (list.Items[index] is not OmniboxSuggestion { Command: not null } item)
            {
                continue;
            }

            var row = list.ContainerFromIndex(index) as ListViewItem;
            if (row is null && index != list.SelectedIndex)
            {
                continue;
            }

            var enabled = this.IsSelectable(item);
            if (row is not null)
            {
                row.IsEnabled = enabled;
            }

            if (!enabled && index == list.SelectedIndex)
            {
                this.RestoreDraft(list);
            }
        }
    }

    private void OnSuggestionItemClick(object sender, ItemClickEventArgs args)
    {
        // Closing the list can move focus before AutoSuggestBox raises QuerySubmitted.
        this._invokingSuggestion = this.HasCurrentRows && args.ClickedItem is OmniboxSuggestion;
    }

    private async void OnEditorQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        this._invokingSuggestion = false;
        await this.SubmitAsync(args.ChosenSuggestion as OmniboxSuggestion);
    }

    private async void SubmitSelection(OmniboxSuggestion selected)
    {
        await this.SubmitAsync(selected);
    }

    private async Task SubmitAsync(OmniboxSuggestion? selected)
    {
        if (this._submission is not null)
        {
            return;
        }

        var chosen = this.HasCurrentRows ? selected : null;
        if (chosen is { FirstHiddenResult: not null })
        {
            this.DispatcherQueue.TryEnqueue(() => this.ExpandSuggestionGroup(chosen));
            return;
        }

        if (chosen is { IsStatus: true })
        {
            return;
        }

        var draft = this._preview is null || chosen is null ? this.InputText : this._draft;
        if (this._activeScope is null && (chosen?.Scope ?? (chosen is null ? this.FindScope(draft) : null)) is { } scope)
        {
            this.ChangeScope(scope, string.Empty);
            return;
        }

        if (chosen is null && this._activeScope is null && this.Scopes.Any(candidate => MatchesScopePrefix(candidate, draft)))
        {
            this.ClearSuggestions();
            return;
        }

        if (chosen is null
            && this.HasCurrentRows
            && this._activeScope is { SelectFirstOnSubmit: true }
            && !string.IsNullOrWhiteSpace(draft))
        {
            chosen = this._results.FirstOrDefault(this.IsSelectable);
        }

        var command = chosen?.Command;
        if (chosen is not null && !this.IsSelectable(chosen))
        {
            return;
        }

        var submission = new OmniboxQuerySubmittedEventArgs(new OmniboxQuery(draft, this._activeScope), chosen);
        var edit = this._focusRequest;
        try
        {
            this.QuerySubmitted?.Invoke(this, submission);
        }
        catch (Exception exception)
        {
            this.InteractionFailed?.Invoke(this, exception);
            return;
        }

        if (submission.Cancel || edit != this._focusRequest)
        {
            return;
        }

        var preview = this.PreviewText;
        this.ClearSuggestions();
        string? text = submission.UpdateText ? submission.Text : null;
        if (this.SubmissionHandler is { } handle)
        {
            using var request = new CancellationTokenSource();
            this._submission = request;
            try
            {
                var result = await handle(submission, request.Token);
                if (!ReferenceEquals(this._submission, request))
                {
                    return;
                }

                if (!result.Accepted)
                {
                    this.FinishRejectedSubmission(preview);
                    return;
                }

                text = result.Text;
            }
            catch (Exception exception)
            {
                if (ReferenceEquals(this._submission, request))
                {
                    this.FinishRejectedSubmission(preview);
                    this.InteractionFailed?.Invoke(this, exception);
                }

                return;
            }
            finally
            {
                if (ReferenceEquals(this._submission, request))
                {
                    this._submission = null;
                }
            }
        }

        if (chosen is not null && !this.IsSelectable(chosen))
        {
            this.FinishRejectedSubmission(preview);
            return;
        }

        this._committing = true;
        try
        {
            if (text is not null)
            {
                this.Text = text;
            }
        }
        finally
        {
            this._committing = false;
        }

        this.ResetEditor(restoreFocus: true);
        if (command is not null && this.IsSelectable(chosen!))
        {
            try
            {
                command.Execute(chosen!.CommandParameter);
            }
            catch (Exception exception)
            {
                this.InteractionFailed?.Invoke(this, exception);
            }
        }
    }

    private void FinishRejectedSubmission(string? preview)
    {
        if (this.IsDisplayModeEnabled && !this.HasEditorFocus)
        {
            this.ResetEditor(restoreFocus: false);
        }
        else if (this.InputText == preview && this._suggestionsList is { } list)
        {
            this.RestoreDraft(list);
        }
    }

    private void CancelSubmission()
    {
        var request = this._submission;
        this._submission = null;
        request?.Cancel();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void OnEditorKeyUp(object sender, KeyRoutedEventArgs args)
    {
        if (this._actionKey == args.Key)
        {
            this._actionKey = null;
            if (this._suggestionsList is { SelectedItem: OmniboxSuggestion selected } list
                && list.ContainerFromIndex(list.SelectedIndex) is FrameworkElement row)
            {
                this.ShowSuggestionActions(row, selected);
            }

            args.Handled = true;
        }
    }

    private void OnActionAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (this.HasCurrentRows
            && this.SuggestionActionProvider is not null
            && this._suggestionsList?.SelectedItem is OmniboxSuggestion { HasActions: true })
        {
            this._actionKey = sender.Key;
            args.Handled = true;
        }
    }

    internal bool ShowSuggestionActions(FrameworkElement row, OmniboxSuggestion item)
    {
        if (this._actionMenu is not null
            || !this.HasCurrentRows
            || this.SuggestionActionProvider is not { } provider
            || !this.IsSelectable(item))
        {
            return false;
        }

        IReadOnlyList<OmniboxSuggestionAction> actions;
        try
        {
            actions = provider(item);
        }
        catch (Exception exception)
        {
            this.InteractionFailed?.Invoke(this, exception);
            return false;
        }

        if (actions is not { Count: > 0 })
        {
            return false;
        }

        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        OmniboxSuggestionAction? chosen = null;
        foreach (var action in actions)
        {
            var entry = new MenuFlyoutItem { Text = action.Label };
            entry.Click += (_, _) => chosen = action;
            menu.Items.Add(entry);
        }

        this._actionMenu = menu;
        menu.Closed += async (_, _) =>
        {
            if (!ReferenceEquals(this._actionMenu, menu))
            {
                return;
            }

            try
            {
                if (chosen is { } action)
                {
                    await this.RunSuggestionActionAsync(menu, action);
                }
            }
            finally
            {
                if (ReferenceEquals(this._actionMenu, menu))
                {
                    this._actionMenu = null;
                    this._input?.Focus(FocusState.Programmatic);
                }
            }
        };
        menu.ShowAt(row);
        if (!menu.IsOpen)
        {
            this._actionMenu = null;
            return false;
        }

        return true;
    }

    private async Task RunSuggestionActionAsync(MenuFlyout menu, OmniboxSuggestionAction action)
    {
        if (action.CloseEditor)
        {
            this._actionMenu = null;
            this.ResetEditor(restoreFocus: false);
        }
        else
        {
            this.SetSuggestionListOpen(false);
            this.SuspendEditorPopup();
        }

        using var request = new CancellationTokenSource();
        this._actionRequest = request;
        try
        {
            await action.ExecuteAsync(request.Token);
        }
        catch (Exception exception)
        {
            if (!request.IsCancellationRequested)
            {
                this.InteractionFailed?.Invoke(this, exception);
            }
        }
        finally
        {
            if (ReferenceEquals(this._actionRequest, request))
            {
                this._actionRequest = null;
            }
        }

        if (!request.IsCancellationRequested && ReferenceEquals(this._actionMenu, menu))
        {
            this.UpdateWindowedPresentation();
            if (this._suggestionsList is { } list)
            {
                this.RestoreDraft(list);
            }

            this.QueueEditorFocus(selectAll: false, showSuggestions: true, OmniboxSuggestionReason.ActionCompleted);
        }
    }

    private void CloseSuggestionActions()
    {
        var action = this._actionRequest;
        this._actionRequest = null;
        action?.Cancel();
        var menu = this._actionMenu;
        this._actionMenu = null;
        this._actionKey = null;
        menu?.Hide();
    }
}

[WinRT.GeneratedWinRTExposedType]
internal sealed partial class OmniboxSuggestionRows(OmniboxSuggestionGroup? key) : ObservableCollection<OmniboxSuggestion>
{
    private string _label = key?.Label ?? string.Empty;

    internal OmniboxSuggestionGroup? Key { get; } = key;

    public string Label
    {
        get => this._label;
        set
        {
            if (this._label != value)
            {
                this._label = value;
                this.OnPropertyChanged(new PropertyChangedEventArgs(nameof(this.Label)));
            }
        }
    }

    internal void Update(IReadOnlyList<OmniboxSuggestion> next)
    {
        // Keep small changes incremental and bound the work for large reorders.
        const int maxChanges = 32;
        var common = Math.Min(this.Count, next.Count);
        var changes = Math.Abs(this.Count - next.Count);
        for (var i = 0; i < common && changes <= maxChanges; i++)
        {
            if (!ReferenceEquals(this[i], next[i]))
            {
                changes++;
            }
        }

        if (changes == 0)
        {
            return;
        }

        if (changes > maxChanges)
        {
            this.CheckReentrancy();
            this.Items.Clear();
            foreach (var item in next)
            {
                this.Items.Add(item);
            }

            this.OnPropertyChanged(new(nameof(this.Count)));
            this.OnPropertyChanged(new("Item[]"));
            this.OnCollectionChanged(new(NotifyCollectionChangedAction.Reset));
            return;
        }

        for (var i = 0; i < common; i++)
        {
            if (!ReferenceEquals(this[i], next[i]))
            {
                this[i] = next[i];
            }
        }

        while (this.Count > next.Count)
        {
            this.RemoveAt(this.Count - 1);
        }

        for (var i = common; i < next.Count; i++)
        {
            this.Add(next[i]);
        }
    }
}

internal sealed partial class OmniboxSuggestionTemplateSelector : DataTemplateSelector
{
    public DataTemplate Result { get; set; } = null!;

    public DataTemplate PreviewHeader { get; set; } = null!;

    internal DataTemplate? Override { get; set; }

    protected override DataTemplate SelectTemplateCore(object item)
    {
        return item is OmniboxSuggestion { FirstHiddenResult: not null } ? this.PreviewHeader : this.Override ?? this.Result;
    }

    protected override DataTemplate SelectTemplateCore(object item, DependencyObject container)
    {
        return this.SelectTemplateCore(item);
    }
}
