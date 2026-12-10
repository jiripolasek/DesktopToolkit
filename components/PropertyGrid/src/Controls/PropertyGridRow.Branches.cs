// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays one property and its editor.</summary>
public sealed partial class PropertyGridRow
{
    private const double LevelIndent = 18;
    private const double GuideGap = 12;
    private Grid? _branchGrid;
    private bool[] _followingSiblings = [];
    private bool _showsChildren;
    private (double Origin, double Gutter, bool Chevron)? _guideLayout;

    internal void SetBranchGuides(IReadOnlyList<bool> followingSiblings, bool showsChildren)
    {
        if (this._showsChildren == showsChildren && this._followingSiblings.SequenceEqual(followingSiblings))
        {
            return;
        }

        this._followingSiblings = followingSiblings.ToArray();
        this._showsChildren = showsChildren;
        this._guideLayout = null;
        this.UpdateBranchGuides();
    }

    private void OnGuideSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateBranchGuides();
    }

    private void UpdateBranchGuides()
    {
        if (this._branchGrid?.RowDefinitions.Count != 2 || this._layout is null || this._labelPanel is null)
        {
            return;
        }

        if (this._followingSiblings.Length == 0 && !this._showsChildren)
        {
            if (this._branchGrid.Children.Count != 0)
            {
                this._branchGrid.Children.Clear();
            }

            return;
        }

        if (this._labelPanel.ActualHeight > 0)
        {
            var half = new GridLength(Math.Floor(this._layout.Padding.Top + this._labelPanel.ActualHeight / 2));
            if (this._branchGrid.RowDefinitions[0].Height != half)
            {
                this._branchGrid.RowDefinitions[0].Height = half;
            }
        }

        var gutter = this._labelPanel.ColumnDefinitions.FirstOrDefault()?.Width ?? GridLength.Auto;
        var gutterWidth = gutter.IsAbsolute ? gutter.Value : 0;
        var origin = Math.Floor(this._layout.Padding.Left + gutterWidth / 2);
        var chevron = this._expand?.Visibility == Visibility.Visible;
        var layout = (origin, gutterWidth, chevron);
        if (this._guideLayout == layout)
        {
            return;
        }

        this._guideLayout = layout;

        this._branchGrid.Children.Clear();
        for (var level = 0; level + 1 < this._followingSiblings.Length; level++)
        {
            if (!this._followingSiblings[level])
            {
                continue;
            }

            var rail = origin + level * LevelIndent;
            this.AddBranch(rail, 1, new Thickness(1, 0, 0, 0), span: 2);
        }

        var node = origin + this._followingSiblings.Length * LevelIndent;
        if (this._followingSiblings.Length > 0)
        {
            var rail = node - LevelIndent;
            var tip = node + (chevron ? 0 : gutterWidth / 2) - GuideGap;
            if (this._followingSiblings[^1])
            {
                this.AddBranch(rail, 1, new Thickness(1, 0, 0, 0), span: 2);
                this.AddBranch(rail, tip - rail, new Thickness(0, 0, 0, 1));
            }
            else
            {
                this.AddBranch(rail, tip - rail, new Thickness(1, 0, 0, 1), radius: new CornerRadius(0, 0, 0, 3));
            }
        }

        if (this._showsChildren)
        {
            this.AddBranch(node, 1, new Thickness(1, 0, 0, 0), row: 1, top: chevron ? GuideGap : 0);
        }
    }

    private void AddBranch(
        double x,
        double width,
        Thickness stroke,
        int row = 0,
        int span = 1,
        double top = 0,
        CornerRadius radius = default)
    {
        var guide = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = width,
            Margin = new Thickness(x, top, 0, 0),
            BorderThickness = stroke,
            CornerRadius = radius
        };
        Grid.SetRow(guide, row);
        Grid.SetRowSpan(guide, span);
        this._branchGrid!.Children.Add(guide);
    }
}
