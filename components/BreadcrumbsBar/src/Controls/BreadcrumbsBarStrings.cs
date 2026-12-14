// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Labels and formats used by the breadcrumb bar and its menus.</summary>
/// <remarks>Blank overrides use toolkit resources. Formats use the current culture.</remarks>
public sealed partial class BreadcrumbsBarStrings
{
    private readonly string? _rootLocations;
    private readonly string? _hiddenAncestors;
    private readonly string? _childrenOf;
    private readonly string? _currentLocation;
    private readonly string? _loadingLocations;
    private readonly string? _noLocations;
    private readonly string? _noMatchingLocations;
    private readonly string? _locationsUnavailable;
    private readonly string? _filterLocations;
    private readonly string? _matchingLocations;

    /// <summary>Gets the default localized strings.</summary>
    public static BreadcrumbsBarStrings Default { get; } = new();

    /// <summary>Gets the name of the root locations button and menu.</summary>
    public string RootLocations
    {
        get => WinUIResourceStrings.GetOverride(this._rootLocations, nameof(RootLocations));
        init => this._rootLocations = value;
    }

    /// <summary>Gets the name of the overflow button and menu.</summary>
    public string HiddenAncestors
    {
        get => WinUIResourceStrings.GetOverride(this._hiddenAncestors, nameof(HiddenAncestors));
        init => this._hiddenAncestors = value;
    }

    /// <summary>Gets the child button and menu label format. The {0} argument is the parent label.</summary>
    public string ChildrenOf
    {
        get => WinUIResourceStrings.GetOverride(this._childrenOf, nameof(ChildrenOf));
        init => this._childrenOf = value;
    }

    /// <summary>Gets the accessible status of the last trail segment.</summary>
    public string CurrentLocation
    {
        get => WinUIResourceStrings.GetOverride(this._currentLocation, nameof(CurrentLocation));
        init => this._currentLocation = value;
    }

    /// <summary>Gets the message shown while the child provider is running.</summary>
    public string LoadingLocations
    {
        get => WinUIResourceStrings.GetOverride(this._loadingLocations, nameof(LoadingLocations));
        init => this._loadingLocations = value;
    }

    /// <summary>Gets the message shown when the provider returns no locations.</summary>
    public string NoLocations
    {
        get => WinUIResourceStrings.GetOverride(this._noLocations, nameof(NoLocations));
        init => this._noLocations = value;
    }

    /// <summary>Gets the message shown when a filter has no matches.</summary>
    public string NoMatchingLocations
    {
        get => WinUIResourceStrings.GetOverride(this._noMatchingLocations, nameof(NoMatchingLocations));
        init => this._noMatchingLocations = value;
    }

    /// <summary>Gets the message shown when the child provider fails.</summary>
    public string LocationsUnavailable
    {
        get => WinUIResourceStrings.GetOverride(this._locationsUnavailable, nameof(LocationsUnavailable));
        init => this._locationsUnavailable = value;
    }

    /// <summary>Gets an optional failure message format. The {0} argument is the provider's error message.</summary>
    public string? LocationsUnavailableFormat { get; init; }

    /// <summary>Gets the accessible name and placeholder of the menu filter.</summary>
    public string FilterLocations
    {
        get => WinUIResourceStrings.GetOverride(this._filterLocations, nameof(FilterLocations));
        init => this._filterLocations = value;
    }

    /// <summary>Gets the result count format. The {0} argument is the number of matching locations.</summary>
    public string MatchingLocations
    {
        get => WinUIResourceStrings.GetOverride(this._matchingLocations, nameof(MatchingLocations));
        init => this._matchingLocations = value;
    }

    internal string FormatChildrenOf(string label) => WinUIResourceStrings.Format(this._childrenOf, nameof(ChildrenOf), label);

    internal string FormatLocationsUnavailable(string? detail) =>
        string.IsNullOrWhiteSpace(this.LocationsUnavailableFormat) || string.IsNullOrEmpty(detail)
            ? this.LocationsUnavailable
            : WinUIResourceStrings.Format(this.LocationsUnavailableFormat, nameof(LocationsUnavailable), detail);
}
