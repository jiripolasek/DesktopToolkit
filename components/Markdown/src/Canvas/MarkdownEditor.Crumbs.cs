// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

// A breadcrumb above the grip names every block under the hovered row; a level selects on click and moves on drag.
public sealed partial class MarkdownEditor
{
    private static readonly string CrumbSeparator = ((char)0x203A).ToString();
    private readonly DispatcherTimer _crumbDelay = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly List<HandleButton> _crumbs = [];
    private readonly List<HandleButton> _crumbPool = [];
    private Border? _crumbBar;
    private StackPanel? _crumbRow;
    private Style? _crumbStyle;
    private Style? _activeCrumbStyle;
    private IReadOnlyList<CanvasBlock>? _crumbChain;
    private bool _crumbsEngaged;
    private bool _crumbsOpen;
    private bool _holdHandles;
    private Rect _crumbReach = Rect.Empty;

    internal bool CrumbsShown => this._crumbBar is { Visibility: Visibility.Visible };

    internal IReadOnlyList<Button> ScopeCrumbs => this.CrumbsShown ? this._crumbs : [];

    internal Rect CrumbBarBounds => this._crumbBar is { Visibility: Visibility.Visible } bar
        ? new(Canvas.GetLeft(bar), Canvas.GetTop(bar), bar.DesiredSize.Width, bar.DesiredSize.Height)
        : Rect.Empty;

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void CreateCrumbBar()
    {
        this._crumbStyle = (Style)this.Resources["MarkdownEditorCrumbStyle"];
        this._activeCrumbStyle = (Style)this.Resources["MarkdownEditorCrumbActiveStyle"];
        this._crumbRow = new StackPanel { Orientation = Orientation.Horizontal };
        this._crumbBar = new Border
        {
            Style = (Style)this.Resources["MarkdownEditorCrumbBarStyle"], Child = this._crumbRow, Visibility = Visibility.Collapsed
        };
        this._extent.Children.Add(this._crumbBar);
    }

    // Opens after a short rest on the grip or in the grip column, so passing through does not flash it.
    private void EngageCrumbs(Point? point)
    {
        var engaged = point is { } at
                      && !this.IsReadOnly
                      && !this.IsCompact
                      && !this.NearInsertHandle(at)
                      && (this._layout?.InRailGutter(at.X) == true || this.OnGrip(at) || this.NearCrumbs(at));
        if (engaged == this._crumbsEngaged)
        {
            return;
        }

        this._crumbsEngaged = engaged;
        if (engaged)
        {
            this._crumbDelay.Start();
            return;
        }

        this._crumbDelay.Stop();
        if (!this._crumbsOpen)
        {
            return;
        }

        this._crumbsOpen = false;
        this.UpdateCrumbs();
        this._canvas?.Invalidate();
    }

    private bool NearCrumbs(Point point)
    {
        return this.CrumbsShown && this._crumbReach.Contains(point);
    }

    private void UpdateCrumbs()
    {
        if (this._crumbBar is not { } bar)
        {
            return;
        }

        // A breadcrumb being dragged keeps its pointer capture, so it stays put until the drop.
        if (this._heldHandle is { IsCrumb: true })
        {
            return;
        }

        var grip = this._blockHandle;
        var chain = !this.IsReadOnly
                    && !this.IsCompact
                    && grip is { Visibility: Visibility.Visible, Block: { } active }
                    && this.HoverScopes is { Count: > 1 } scopes
                    && scopes.Contains(active)
            ? scopes
            : null;
        if (chain is null || !this._crumbsOpen || this._heldHandle is not null)
        {
            bar.Visibility = Visibility.Collapsed;
            this._crumbReach = Rect.Empty;
            return;
        }

        if (!ReferenceEquals(chain, this._crumbChain))
        {
            this.FillCrumbs(chain);
        }

        foreach (var crumb in this._crumbs)
        {
            crumb.Style = crumb.Block == grip.Block ? this._activeCrumbStyle : this._crumbStyle;
        }

        var wasOpen = bar.Visibility == Visibility.Visible;
        bar.Visibility = Visibility.Visible;
        if (this._holdHandles && wasOpen)
        {
            return;
        }

        bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = bar.DesiredSize;
        var left = Canvas.GetLeft(grip);
        var top = Canvas.GetTop(grip) - size.Height - 2;
        // At the top of the view it sits beside the grip instead.
        if (top < this.ScrollOffset)
        {
            top = Canvas.GetTop(grip);
            left += grip.Width + 2;
        }

        Canvas.SetLeft(bar, left);
        Canvas.SetTop(bar, top);
        this._crumbReach = new Rect(left - 4, top - 4, size.Width + 8, size.Height + 8);
    }

    private void FillCrumbs(IReadOnlyList<CanvasBlock> chain)
    {
        this._crumbChain = chain;
        var row = this._crumbRow!;
        row.Children.Clear();
        this._crumbs.Clear();
        for (var i = 0; i < chain.Count; i++)
        {
            if (i > 0)
            {
                row.Children.Add(
                    new TextBlock
                    {
                        Text = CrumbSeparator,
                        Opacity = .6,
                        Margin = new(1, 0, 1, 1),
                        VerticalAlignment = VerticalAlignment.Center,
                        IsHitTestVisible = false,
                    });
            }

            var crumb = i < this._crumbPool.Count ? this._crumbPool[i] : this.CreateCrumb();
            var name = chain[i].IsTable ? WinUIResourceStrings.Get("Table") : chain[i].Name;
            crumb.Block = chain[i];
            crumb.Content = name;
            AutomationProperties.SetName(crumb, name);
            ToolTipService.SetToolTip(crumb, name + ". " + WinUIResourceStrings.Get("BlockScopeHelp"));
            this._crumbs.Add(crumb);
            row.Children.Add(crumb);
        }
    }

    private HandleButton CreateCrumb()
    {
        var crumb = new HandleButton(this, TablePart.Table) { IsCrumb = true, Style = this._crumbStyle, IsTabStop = false };
        AutomationProperties.SetAutomationId(crumb, "CanvasBlockScope");
        crumb.PointerEntered += (_, _) =>
        {
            this._pointedGrip = crumb;
            this._canvas?.Invalidate();
        };
        crumb.PointerExited += (_, _) =>
        {
            if (this._pointedGrip == crumb)
            {
                this._pointedGrip = null;
                this._canvas?.Invalidate();
            }
        };
        crumb.Flyout = this.CreateHandleMenu(crumb, TablePart.Table);
        this._crumbPool.Add(crumb);
        return crumb;
    }
}
