// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly HandleButton _blockHandle;
    private readonly DispatcherTimer _dragScroll = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private CanvasBlock? _hoverQuote;
    private Point? _hoverViewport;
    private CanvasParagraph? _hoverPart;
    private CanvasBlockPreview? _hoverPreview;
    private CanvasBlock? _pressedBlock;
    private HandleButton? _openHandle;
    private HandleButton? _heldHandle;
    private HandleButton? _pointedGrip;
    private CanvasBlock? _movingBlock;
    private CanvasBlock? _dropParent;
    private int _dropIndex = -1;
    private MarkdownCanvasSession.BlockMove? _blockMove;
    private MarkdownCanvasDocument? _handleDocument;
    private Rect? _handleDropMark;
    private Point? _dragViewport;
    private Point? _dragOrigin;

    private bool _suppressCaretReveal;

    internal Button RowHandle { get; }

    internal Button ColumnHandle { get; }

    internal Button BlockHandle => this._blockHandle;

    internal Button[] Handles { get; }

    internal Rect? HandleDropMark => this._handleDropMark;

    // The chain of blocks under the hovered row, outermost first.
    private IReadOnlyList<CanvasBlock>? HoverScopes => (this._hoverPreview?.Owner ?? this._hoverPart?.Block)?.Scopes;

    private void UpdateCompactPresentation()
    {
        if (this.IsCompact)
        {
            this.DismissHandles();
        }

        this.ResetLayout();
    }

    private void DismissHandles()
    {
        if (this._pressedBlock is not null)
        {
            this.CancelSelectionGesture();
            this._extent.ReleasePointerCaptures();
        }

        this._heldHandle?.Cancel();
        this._openHandle?.Flyout.Hide();
        this._pointedGrip = null;
    }

    private void ConnectHandles()
    {
        this._scroll.AddHandler(
            PointerMovedEvent, new PointerEventHandler((_, e) =>
            {
                if (this._heldHandle is null && this._pointer is null && e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
                {
                    this.HoverDocument(e.GetCurrentPoint(this._extent).Position);
                }
            }), true);
        this._scroll.PointerExited += (_, e) =>
        {
            if (!this.InViewport(e.GetCurrentPoint(this._scroll).Position))
            {
                this.HoverDocument(null);
            }
        };
        this._crumbDelay.Tick += (_, _) =>
        {
            this._crumbDelay.Stop();
            if (!this._crumbsEngaged)
            {
                return;
            }

            this._crumbsOpen = true;
            this.UpdateCrumbs();
            this._canvas?.Invalidate();
        };
        this._dragScroll.Tick += (_, _) => this.ScrollTowardEdge();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private HandleButton CreateHandle(TablePart axis, string id)
    {
        var row = axis == TablePart.Row;
        var block = axis == TablePart.Table;
        var icon = (FrameworkElement)((DataTemplate)this.Resources[
            block ? "MarkdownEditorBlockGripTemplate" : "MarkdownEditorEllipsisGripTemplate"]).LoadContent();
        if (row)
        {
            icon.RenderTransformOrigin = new(.5, .5);
            icon.RenderTransform = new RotateTransform { Angle = 90 };
        }

        var handle = new HandleButton(this, axis)
        {
            Style = (Style)this.Resources[block ? "MarkdownEditorBlockGripStyle" : "MarkdownEditorGripStyle"],
            Content = icon,
            Width = block ? MarkdownCanvasLayout.BlockGripWidth : axis == TablePart.Column ? 32 : MarkdownCanvasLayout.GripSize,
            Height = row ? 26 : MarkdownCanvasLayout.GripSize,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new(0),
            Visibility = Visibility.Collapsed,
            IsTabStop = false,
        };
        if (block)
        {
            handle.PointerEntered += (_, _) =>
            {
                this._pointedGrip = handle;
                this._canvas?.Invalidate();
            };
            handle.PointerExited += (_, _) =>
            {
                if (this._pointedGrip == handle)
                {
                    this._pointedGrip = null;
                    this._canvas?.Invalidate();
                }
            };
        }

        AutomationProperties.SetAutomationId(handle, id);
        if (!block)
        {
            ToolTipService.SetToolTip(handle, WinUIResourceStrings.Get("TableEdgeHelp"));
        }

        handle.Flyout = this.CreateHandleMenu(handle, axis);
        this._extent.Children.Add(handle);
        return handle;
    }

    private MenuFlyout CreateHandleMenu(HandleButton handle, TablePart axis)
    {
        var block = axis == TablePart.Table;
        var menu = this.CreateEditorMenu();
        menu.Opening += (_, _) =>
        {
            this._openHandle = handle;
            menu.Items.Clear();
            if (handle.Block is { } group && this._hoverPart?.Block is { } owner)
            {
                this.AddBlockActions(menu.Items, group);
                if (this._hoverPart?.Quote == group)
                {
                    this.AddAlertTypeMenu(menu.Items, this._hoverPart);
                }

                this.AddBlockScopeMenus(menu.Items, this._hoverPreview?.Owner ?? owner, group);
            }
            else if (this._hoverPart is { } cell && !block)
            {
                this.AddTableActions(menu.Items, cell, axis);
            }
        };
        menu.Closed += (_, _) =>
        {
            if (this._openHandle == handle)
            {
                this._openHandle = null;
                this.RefreshHandles(true);
            }
        };
        return menu;
    }

    internal void HoverDocument(Point? point)
    {
        this._hoverViewport = point is { } p ? new(p.X, p.Y - this.ScrollOffset) : null;
        this.RefreshHandles();
        this.EngageCrumbs(point);
    }

    private bool InViewport(Point point)
    {
        return point.X >= 0 && point.X < this._width && point.Y >= 0 && point.Y < this._scroll.ViewportHeight;
    }


    // The (+) itself plus the strip between it and the table edge.
    private bool NearInsertHandle(Point point)
    {
        return this.RowInsertHandle.Visibility == Visibility.Visible && this._rowInsertReach.Contains(point)
               || this.ColumnInsertHandle.Visibility == Visibility.Visible && this._columnInsertReach.Contains(point);
    }

    private bool OnGrip(Point point)
    {
        return this._blockHandle is { Visibility: Visibility.Visible } grip
               && new Rect(Canvas.GetLeft(grip), Canvas.GetTop(grip), grip.Width, grip.Height).Contains(point);
    }

    private CanvasBlock? BlockGestureAt(Point point)
    {
        return this._layout?.BlockGestureAt(point);
    }

    // Each click selects the next enclosing block of the hovered chain, then wraps back to its innermost block.
    internal void WidenSelection(CanvasBlock block)
    {
        if (this.IsReadOnly || block.Document != this.Session.Document)
        {
            return;
        }

        var scopes = this.HoverScopes is { } chain && chain.Contains(block) ? chain : block.Scopes;
        var selected = this.Session.SelectedBlock;
        var at = selected is not null && this.Session.Selection == selected.Selection ? scopes.ToList().IndexOf(selected) : -1;
        this.Pick(at < 0 ? block : at > 0 ? scopes[at - 1] : scopes[^1]);
    }

    // Selects one level of the breadcrumb.
    internal void PickScope(CanvasBlock block)
    {
        if (this.IsReadOnly || block.Document != this.Session.Document)
        {
            return;
        }

        this.Pick(block);
    }

    // The grip and an open breadcrumb stay under the pointer; only their target changes.
    private void Pick(CanvasBlock block)
    {
        this._holdHandles = true;
        try
        {
            this.SelectBlock(block);
            if (this._hoverPart?.Block?.Document == this._arranged)
            {
                this.PositionHandles(this._hoverPart);
            }
        }
        finally
        {
            this._holdHandles = false;
        }

        this._canvas?.Invalidate();
    }

    private void NameGrip(CanvasBlock group)
    {
        var handle = this._blockHandle;
        if (handle.Block == group)
        {
            return;
        }

        handle.Block = group;
        var name = group.IsTable ? WinUIResourceStrings.Get("MoveTable") : WinUIResourceStrings.FormatDefault("BlockGripName", group.Name);
        AutomationProperties.SetName(handle, name);
        ToolTipService.SetToolTip(handle, name + ". " + WinUIResourceStrings.Get("BlockGripHelp"));
    }


    private void RefreshHandles(bool reflow = false)
    {
        if (!this.IsCompact && !this.IsReadOnly && (this._openHandle is not null || this._heldHandle is not null))
        {
            return;
        }

        var layout = this._layout;
        CanvasParagraph? part = null;
        CanvasBlockPreview? preview = null;
        CanvasBlock? quote = null;
        var point = default(Point);
        if (!this.IsCompact
            && !this.IsReadOnly
            && this._arranged == this.Session.Document
            && layout is not null
            && this._hoverViewport is { } viewport
            && this.InViewport(viewport))
        {
            point = new Point(viewport.X, viewport.Y + this.ScrollOffset);
            // A (+) keeps its place while the pointer crosses the gap to it from the table edge.
            if (!reflow && this._hoverPart?.Block?.Document == this._arranged && this.NearInsertHandle(point))
            {
                return;
            }

            // The breadcrumb overlaps the block above, so over it the hovered block stays, even on reflow.
            if (this._hoverPart?.Block?.Document == this._arranged && this.NearCrumbs(point))
            {
                if (reflow)
                {
                    this.PositionHandles(this._hoverPart);
                }

                return;
            }

            if (this._hoverPart?.Block?.Document == this._arranged)
            {
                if (reflow)
                {
                    this.PositionHandles(this._hoverPart);
                }

                foreach (var handle in this.Handles)
                {
                    if (handle.Visibility == Visibility.Visible
                        && new Rect(Canvas.GetLeft(handle), Canvas.GetTop(handle), handle.Width, handle.Height).Contains(point))
                    {
                        return;
                    }
                }
            }

            preview = layout.PreviewAt(point, includeGutter: true);
            part = preview is null ? layout.HoverAt(point, includeBlockGaps: true) : this._arranged.Parts[preview.Owner.First];
            quote = layout.AlertTitleAt(point) is { } alert && (preview?.Owner ?? part?.Block)?.Scopes.Contains(alert) == true
                ? alert
                : null;
        }

        if (part == this._hoverPart && preview == this._hoverPreview && quote == this._hoverQuote && !reflow)
        {
            // Within one cell the (+) follows the nearer boundary.
            if (part?.Table is not null && this._hoverPreview is null)
            {
                this.PositionInsertHandles(part);
            }

            return;
        }

        this._hoverQuote = quote;
        this._hoverPart = part;
        this._hoverPreview = preview;
        this.PositionHandles(part);
    }

    private void PositionHandles(CanvasParagraph? part)
    {
        this.PositionTableHandles(this._hoverPreview is null ? part : null);
        var handle = this._blockHandle;
        if (part?.Block is not { } owner || owner.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock || this._layout is not { } layout)
        {
            handle.Block = null;
            handle.Visibility = Visibility.Collapsed;
            this.PositionInsertHandles(this._hoverPreview is null ? part : null);
            this.UpdateCrumbs();
            return;
        }

        // An alert's title row targets the alert; elsewhere the grip takes the selected or innermost block.
        var scopes = owner.Scopes;
        var group = this._hoverPreview?.Owner
                    ?? this._hoverQuote
                    ?? (this.Session.SelectedBlock is { Preview: null } selected && scopes.Contains(selected) ? selected : scopes[^1]);
        this.NameGrip(group);
        if (!this._holdHandles || handle.Visibility != Visibility.Visible)
        {
            var anchor = layout.BlockGripPosition(part, group);
            Canvas.SetLeft(handle, anchor.X);
            Canvas.SetTop(handle, group.Syntax is QuoteBlock ? Math.Max(anchor.Y, this.ScrollOffset) : anchor.Y);
        }

        handle.Visibility = Visibility.Visible;
        // Placed last so the (+) can step aside from the grips.
        this.PositionInsertHandles(this._hoverPreview is null ? part : null);
        this.UpdateCrumbs();
    }

    private void AddBlockScopeMenus(IList<MenuFlyoutItemBase> items, CanvasBlock owner, CanvasBlock? active = null)
    {
        if (owner.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            return;
        }

        var scopes = owner.Scopes;
        if (active is not null && scopes.Count == 1)
        {
            return;
        }

        items.Add(new MenuFlyoutSeparator());
        if (active is null && scopes.Count > 0)
        {
            var blockActions = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("BlockActions") };
            this.AddBlockActions(blockActions.Items, scopes[^1]);
            items.Add(blockActions);
            if (scopes.Count == 1)
            {
                return;
            }

            blockActions.Items.Add(new MenuFlyoutSeparator());
            items = blockActions.Items;
            active = scopes[^1];
        }

        for (var i = scopes.Count - 1; i >= 0; i--)
        {
            var scope = scopes[i];
            if (scope == active)
            {
                continue;
            }

            var actions = new MenuFlyoutSubItem { Text = scope.Name };
            this.AddBlockActions(actions.Items, scope);
            items.Add(actions);
        }
    }

    private void AddBlockActions(IList<MenuFlyoutItemBase> items, CanvasBlock group)
    {
        if (this.IsReadOnly || group.Document != this.Session.Document)
        {
            return;
        }

        Add(group.IsTable ? "SelectTable" : "SelectBlock", true, () => this.SelectBlock(group));
        if (group.IsItem && group.Parent is { IsList: true } list)
        {
            Add("SelectEntireList", true, () => this.SelectBlock(list));
        }

        if (group.Table?.Cells.FirstOrDefault() is { } cell)
        {
            Add("CopyTable", true, () => this.CopyTableScope(cell, TablePart.Table));
        }

        Add(
            group.IsTable ? "MoveTableUp" : "MoveBlockUp",
            group.Index > 0 && group.Siblings[group.Index - 1].Syntax is not Markdig.Extensions.Yaml.YamlFrontMatterBlock,
            () => this.MoveBlock(group, group.Index - 1));
        Add(
            group.IsTable ? "MoveTableDown" : "MoveBlockDown", group.Index + 1 < group.Siblings.Count,
            () => this.MoveBlock(group, group.Index + 1));

        void Add(string key, bool enabled, Action action)
        {
            var item = new MenuFlyoutItem { Text = WinUIResourceStrings.Get(key), IsEnabled = enabled };
            AutomationProperties.SetAutomationId(item, key);
            item.Click += (_, _) =>
            {
                if (!this.IsReadOnly && group.Document == this.Session.Document)
                {
                    action();
                }
            };
            items.Add(item);
        }
    }

    private void SelectBlock(CanvasBlock group)
    {
        this._suppressCaretReveal = true;
        try
        {
            var selection = group.Selection;
            this.Session.Select(selection.Anchor, selection.Active, block: group);
            this.RefreshHandles(true);
            this.FocusDocument();
        }
        finally
        {
            this._suppressCaretReveal = false;
        }
    }

    private bool BeginBlockGesture(CanvasBlock group, Point point)
    {
        this.HoverDocument(point);
        if (!this.BeginHandleDrag(this._blockHandle, group, point))
        {
            return false;
        }

        this._selectionPress = point;
        this._pressedBlock = group;
        this._mouseClick = null;
        return true;
    }

    private void MoveBlock(CanvasBlock group, int index)
    {
        if (!this.IsReadOnly && this.Session.MoveBlock(group, index))
        {
            this.FocusDocument();
        }
    }

    private bool DropBlock(MarkdownCanvasSession.BlockMove move)
    {
        this._suppressCaretReveal = true;
        try
        {
            if (!this.Session.ApplyBlockMove(move))
            {
                return false;
            }

            this.FocusDocument();
            return true;
        }
        finally
        {
            this._suppressCaretReveal = false;
        }
    }

    internal (CanvasBlock? Parent, int Index, Rect Mark)? BlockDropAt(CanvasBlock group, Point point)
    {
        if (this._layout is not { } layout
            || this._arranged != group.Document
            || this.IsReadOnly
            || this.IsCompact
            || !this.InViewport(new(this.ItemDrag(group) ? 0 : point.X, point.Y - this.ScrollOffset)))
        {
            return null;
        }

        // A dragged item hit-tests at its own shifted position; the grip sits in the gutter.
        var shift = this.ItemDrag(group) && this._dragOrigin is { } origin ? point.X - origin.X : (double?)null;
        if (shift is { } dx)
        {
            point = new(layout.Bounds(group.Document.Parts[group.First]).Left + 8 + dx, point.Y);
        }

        CanvasBlock? parent = null;
        var children = group.Document.Blocks;
        while (true)
        {
            CanvasBlock? inside = null;
            var boundary = 0;
            foreach (var child in children)
            {
                var bounds = layout.BlockBounds(child);
                if (point.Y < bounds.Top)
                {
                    break;
                }

                if (point.Y <= bounds.Bottom)
                {
                    if (child == group && shift is null)
                    {
                        return null;
                    }

                    if (child != group && CanEnter(child, bounds))
                    {
                        inside = child;
                    }

                    if (point.Y >= bounds.Top + bounds.Height / 2)
                    {
                        boundary++;
                    }

                    break;
                }

                boundary++;
            }

            if (inside is not null)
            {
                parent = inside;
                children = parent.Children;
                continue;
            }

            // A list item's first paragraph carries its marker.
            if (parent?.Syntax is ListItemBlock && children.Count > 0)
            {
                boundary = Math.Max(1, boundary);
            }

            if (shift is { } offset
                && children.Count > 0
                && ItemLevel(layout, group, parent, children, boundary, offset) is { Parent: { } levelParent } level
                && (levelParent != parent || level.Boundary != boundary))
            {
                var at = level.Boundary;
                if (levelParent == group.Parent && at > group.Index)
                {
                    at--;
                }

                if (levelParent == group.Parent && at == group.Index)
                {
                    return null;
                }

                var edge = boundary == children.Count
                    ? layout.BlockBounds(children[^1]).Bottom
                    : layout.BlockBounds(children[boundary]).Top;
                var right = layout.BlockBounds(levelParent).Right;
                return (levelParent, at, new(level.Left, edge - 1, Math.Max(8, right - level.Left), 2));
            }

            var index = boundary;
            if (parent == group.Parent)
            {
                if (boundary > group.Index)
                {
                    index--;
                }

                if (index == group.Index)
                {
                    return null;
                }
            }

            var reference = children.Count == 0 ? parent! : children[Math.Min(boundary, children.Count - 1)];
            var rect = layout.BlockBounds(reference);
            var y = boundary == children.Count ? rect.Bottom : rect.Top;
            var inset = parent is null ? 0 : Math.Min(12, rect.Width / 4);
            return (parent, index, new(rect.Left + inset, y - 1, rect.Width - inset, 2));
        }

        bool CanEnter(CanvasBlock target, Rect bounds)
        {
            if (target.IsPipeCellContent || target.IsTable)
            {
                return false;
            }

            if (target.IsItem && group.IsItem)
            {
                return target.Children.Any(c =>
                    c.IsList
                    && layout.BlockBounds(c) is var list
                    && list.Contains(point)
                    && (c == group.Parent || point.Y > list.Top + 3 && point.Y < list.Bottom - 3));
            }

            // In the gutter or on the outer edge, drop beside a container instead.
            for (var ancestor = group.Parent; ancestor is not null; ancestor = ancestor.Parent)
            {
                if (target == ancestor)
                {
                    return point.X >= bounds.Left - 2;
                }
            }

            // A dragged item over another list joins it, however far its container indents it; the shift then picks the level.
            if (shift is not null && (target.IsList || ListAt(target)) && point.Y > bounds.Top + 3 && point.Y < bounds.Bottom - 3)
            {
                return true;
            }

            if (point.X < bounds.Left + 8 || point.Y < bounds.Top + 3 || point.Y > bounds.Bottom - 3)
            {
                return false;
            }

            if (target.IsList)
            {
                if (group.IsItem)
                {
                    return true;
                }

                if (target.Preview is { } header && point.Y < bounds.Top + header.Height)
                {
                    return false;
                }

                return target.Children.Any(item => layout.BlockBounds(item).Contains(point));
            }

            return target.AcceptsMarkdown;
        }

        bool ListAt(CanvasBlock container)
        {
            return !container.IsItem
                   && container.Children.Any(child =>
                       layout.BlockBounds(child) is var area
                       && point.Y > area.Top + 3
                       && point.Y < area.Bottom - 3
                       && (child.IsList || ListAt(child)));
        }
    }

    // Picks the list level for a dragged item from its horizontal shift: indent under the item above, or outdent past list ends.
    private static (CanvasBlock? Parent, int Boundary, double Left)? ItemLevel(
        MarkdownCanvasLayout layout,
        CanvasBlock group,
        CanvasBlock? parent,
        List<CanvasBlock> children,
        int boundary,
        double shift)
    {
        var doc = group.Document;

        double Left(CanvasBlock block)
        {
            return layout.Bounds(doc.Parts[block.First]).Left;
        }

        CanvasBlock? Skip(List<CanvasBlock> list, int i, int step)
        {
            while (i >= 0 && i < list.Count && list[i] == group)
            {
                i += step;
            }

            return i >= 0 && i < list.Count ? list[i] : null;
        }

        var levels = new List<(CanvasBlock? Parent, int Boundary, double Left)>();
        var above = Skip(children, boundary - 1, -1);
        CanvasBlock? item;
        if (parent?.Syntax is ListBlock)
        {
            levels.Add((parent, boundary, Left(children[0])));
            item = above;
            var below = Skip(children, boundary, 1);
            for (var list = parent;
                 below is null
                 && list.Parent is { Syntax: ListItemBlock } owner
                 && owner.Children[^1] == list
                 && owner.Parent is { Syntax: ListBlock } outer;
                 list = outer)
            {
                levels.Add((outer, owner.Index + 1, Left(owner)));
                below = Skip(outer.Children, owner.Index + 1, 1);
            }
        }
        else if (LastList(above) is { } list)
        {
            // Below a list, the item joins it rather than starting an adjacent list; below a quote ending in one, a left shift stays outside.
            levels.Add((list, list.Children.Count, Left(list.Children[0])));
            if (list != above)
            {
                levels.Add((parent, boundary, layout.BlockBounds(above!).Left));
            }

            item = Skip(list.Children, list.Children.Count - 1, -1);
        }
        else
        {
            return null;
        }

        while (item is { Syntax: ListItemBlock, Children.Count: > 0 })
        {
            if (item.Children[^1] is { Syntax: ListBlock } sub)
            {
                levels.Add((sub, sub.Children.Count, Left(sub.Children[0])));
                item = Skip(sub.Children, sub.Children.Count - 1, -1);
                continue;
            }

            levels.Add((item, item.Children.Count, Left(item) + MarkdownCanvasLayout.NestingIndent));
            break;
        }

        // Lists in quotes start further right, so the shift counts from the start of each list tree.
        double Root(CanvasBlock block)
        {
            var list = block.Syntax is ListBlock ? block : block.Parent;
            while (list?.Parent is { Syntax: ListItemBlock } owner && owner.Parent is { Syntax: ListBlock } outer)
            {
                list = outer;
            }

            return list is { Children.Count: > 0 } root ? Left(root.Children[0]) : Left(block);
        }

        var target = Left(group) + shift - Root(group) + Root(levels[0].Parent!);
        return levels.MinBy(level => Math.Abs(level.Left - target));

        static CanvasBlock? LastList(CanvasBlock? block)
        {
            return block is null ? null :
                block.IsList ? block :
                block.Syntax is QuoteBlock && block.Children.Count > 0 ? LastList(block.Children[^1]) : null;
        }
    }

    // Items dragged from a known press choose their level horizontally, so only the vertical position must be in view.
    private bool ItemDrag(CanvasBlock group)
    {
        return this._dragOrigin is not null && group.Syntax is ListItemBlock;
    }

    private (int Index, Rect Mark)? HandleDropAt(Point point)
    {
        if (this._handleDocument != this.Session.Document
            || !this.InViewport(new(this._movingBlock is { } moving && this.ItemDrag(moving) ? 0 : point.X, point.Y - this.ScrollOffset)))
        {
            return null;
        }

        if (this._movingBlock is not { } group)
        {
            return this.TableDropAt(point);
        }

        if (this.BlockDropAt(group, point) is not { } target)
        {
            return null;
        }

        if (target.Parent != this._dropParent
            || target.Index != this._dropIndex
            || this._blockMove is { } move && move.Before != this.Session.Selection)
        {
            this._dropParent = target.Parent;
            this._dropIndex = target.Index;
            this._blockMove = this.Session.PrepareBlockMove(group, target.Parent, target.Index);
        }

        return this._blockMove is null ? null : (target.Index, target.Mark);
    }

    internal bool BeginHandleDrag(Button button, CanvasBlock? gestureBlock = null, Point? origin = null)
    {
        this.FlushInput();
        if (this.IsCompact
            || this.IsReadOnly
            || this._heldHandle is not null
            || button is not HandleButton { Visibility: Visibility.Visible } handle
            || this._hoverPart is not { } part
            || this._arranged != this.Session.Document)
        {
            return false;
        }

        if ((gestureBlock ?? handle.Block) is { } group && group.Document == this.Session.Document)
        {
            this._movingBlock = group;
        }
        else if (handle.Axis != TablePart.Table && part.Table is { } table)
        {
            var model = new MarkdownCanvasTableEdit(this.Session.Document, table);
            if (model.CanMove(handle.Axis, handle.Axis == TablePart.Row ? part.Row : part.Column))
            {
                this._tableDrag = (part, handle.Axis, model);
            }
        }
        else
        {
            return false;
        }

        this._heldHandle = handle;
        this._handleDocument = this.Session.Document;
        this._dragOrigin = origin;
        return true;
    }

    internal void UpdateHandleDrag(Point viewport, bool mouse = true)
    {
        if (this._heldHandle is not { } handle || this._movingBlock is null && this._tableDrag is null)
        {
            return;
        }

        if (this._dragViewport is null && mouse)
        {
            handle.SetMoveCursor(true);
        }

        this._dragViewport = viewport;
        this._handleDropMark = this.HandleDropAt(this.ClampToViewport(new(viewport.X, viewport.Y + this.ScrollOffset)))?.Mark;
        this.TrackEdgeScroll(viewport);
        this._canvas?.Invalidate();
    }

    internal bool FinishHandleDrag(Point point, bool moved)
    {
        var target = moved ? this.HandleDropAt(this.ClampToViewport(point)) : null;
        var move = this._blockMove;
        var table = this._tableDrag;
        this.EndHandleDrag();
        if (target is null)
        {
            return false;
        }

        if (move is not null)
        {
            return this.DropBlock(move);
        }

        return table is { } edge && this.EditTable(edge.Cell, edge.Axis, TableChange.Move, target.Value.Index);
    }

    private void EndHandleDrag()
    {
        this.TrackEdgeScroll(null);
        if (this._heldHandle is { } handle)
        {
            handle.SetMoveCursor(false);
            handle.IsTabStop = false;
        }

        this._heldHandle = null;
        this._movingBlock = null;
        this._dropParent = null;
        this._dropIndex = -1;
        this._blockMove = null;
        this._handleDocument = null;
        this._dragOrigin = null;
        this._dragViewport = null;
        this._tableDrag = null;
        this._handleDropMark = null;
        this.UpdateCrumbs();
        this._canvas?.Invalidate();
    }

    private sealed partial class HandleButton(MarkdownEditor editor, TablePart axis) : Button
    {
        private uint? _pointer;
        private Point _press;
        private bool _moved;
        private InputSystemCursor? _moveCursor;

        internal TablePart Axis => axis;

        internal CanvasBlock? Block { get; set; }

        internal bool IsCrumb { get; init; }

        internal void SetMoveCursor(bool moving)
        {
            if (moving == (this._moveCursor is not null))
            {
                return;
            }

            var previous = this._moveCursor;
            this._moveCursor = moving
                ? InputSystemCursor.Create(
                    axis == TablePart.Column ? InputSystemCursorShape.SizeWestEast : InputSystemCursorShape.SizeNorthSouth)
                : null;
            this.ProtectedCursor = this._moveCursor;
            previous?.Dispose();
        }

        protected override void OnPointerPressed(PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(editor._extent);
            if (this._pointer is not null || !point.Properties.IsLeftButtonPressed || editor.IsReadOnly)
            {
                base.OnPointerPressed(e);
                return;
            }

            if (!this.CapturePointer(e.Pointer))
            {
                return;
            }

            if (!editor.BeginHandleDrag(this, origin: point.Position))
            {
                this.ReleasePointerCapture(e.Pointer);
                return;
            }

            this._pointer = e.Pointer.PointerId;
            this._press = point.Position;
            this._moved = false;
            this.IsTabStop = true;
            this.Focus(FocusState.Pointer);
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerRoutedEventArgs e)
        {
            if (this._pointer != e.Pointer.PointerId)
            {
                base.OnPointerMoved(e);
                return;
            }

            var point = e.GetCurrentPoint(editor._extent).Position;
            this._moved |= Math.Max(Math.Abs(point.X - this._press.X), Math.Abs(point.Y - this._press.Y)) >= 4;
            if (this._moved)
            {
                editor.UpdateHandleDrag(
                    new(point.X, point.Y - editor.ScrollOffset), e.Pointer.PointerDeviceType == PointerDeviceType.Mouse);
            }

            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerRoutedEventArgs e)
        {
            if (this._pointer != e.Pointer.PointerId)
            {
                base.OnPointerReleased(e);
                return;
            }

            var point = e.GetCurrentPoint(editor._extent).Position;
            var open = !this._moved && !editor.IsReadOnly && editor.Session.Document == editor._handleDocument;
            this._pointer = null;
            editor.FinishHandleDrag(point, this._moved);
            this.ReleasePointerCapture(e.Pointer);
            // A block grip click selects and widens, a breadcrumb click selects its level; commands open on right-click or from the keyboard.
            if (open && axis == TablePart.Table && this.Block is { } block)
            {
                if (this.IsCrumb)
                {
                    editor.PickScope(block);
                }
                else
                {
                    editor.WidenSelection(block);
                }
            }
            else if (open)
            {
                this.Flyout.ShowAt(this);
            }

            editor.HoverDocument(point);
            e.Handled = true;
        }

        protected override void OnRightTapped(RightTappedRoutedEventArgs e)
        {
            if (axis == TablePart.Table && !editor.IsReadOnly)
            {
                this.Flyout.ShowAt(this);
                e.Handled = true;
            }
            else
            {
                base.OnRightTapped(e);
            }
        }

        internal void Cancel()
        {
            this._pointer = null;
            editor.EndHandleDrag();
            this.ReleasePointerCaptures();
            editor.RefreshHandles(true);
        }

        protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
        {
            if (this._pointer == e.Pointer.PointerId)
            {
                this.Cancel();
            }

            base.OnPointerCaptureLost(e);
        }

        protected override void OnPointerCanceled(PointerRoutedEventArgs e)
        {
            if (this._pointer == e.Pointer.PointerId)
            {
                this.Cancel();
            }

            base.OnPointerCanceled(e);
        }

        protected override void OnKeyDown(KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape && this._pointer is not null)
            {
                this.Cancel();
                editor.FocusDocument();
                e.Handled = true;
            }
            else
            {
                base.OnKeyDown(e);
            }
        }
    }
}
