// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private const double SelectionDragThreshold = 4;
    private readonly Windows.UI.ViewManagement.UISettings _clickSettings = new();
    private (CanvasParagraph Part, Point Point, long Time, int Count)? _mouseClick;
    private (MarkdownCanvasDocument Document, CanvasSelection Range, bool Paragraph)? _selectionUnit;
    private bool _suppressFocusReveal;
    private bool _resettingInput;
    private bool _compositionEnding;
    private int _inputGeneration;
    private uint? _pointer;
    private Point? _mouseViewport;
    private UIElement? _modifierKeyRoot;
    private KeyEventHandler? _modifierKeyHandler;
    private double? _preferredX;
    private Point? _selectionPress;
    private Point? _selectionDragViewport;
    private MarkdownCanvasDocument? _dragDocument;
    private CanvasSelection _dragSelection;
    private (int Position, bool Trailing)? _selectionDrop;

    private InfoBar? _pasteNotice;

    internal MarkdownCanvasLayout.LinkHover? HoveredLink { get; private set; }

    private static bool Down(VirtualKey key)
    {
        return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }

    private void FocusWithoutCaretReveal(FocusState state)
    {
        this._suppressFocusReveal = true;
        var focused = state == FocusState.Programmatic ? this.FocusDocument() : this._input.Focus(state);
        if (!focused)
        {
            this._suppressFocusReveal = false;
        }
    }

    private void ConnectInput()
    {
        this.ConnectImageImport();
        // Several queued GotFocus events can arrive for the same focus change.
        this._input.GotFocus += (_, _) => this.OnSelectionChanged(!this._suppressFocusReveal);
        this._input.LosingFocus += (_, _) => this._suppressFocusReveal = false;
        // WinUI can also ask an outer scroller to reveal the hidden input after focus returns.
        this.BringIntoViewRequested += (_, args) =>
        {
            if (this._suppressFocusReveal && args.TargetElement == this._input)
            {
                args.Handled = true;
            }
        };
        this._input.LostFocus += (_, _) =>
        {
            this._mouseClick = null;
            this.FlushInput();
            if (this._layout?.EditingMath is not null)
            {
                this.ArrangeDocument();
            }

            this._blink.Stop();
            this._canvas?.Invalidate();
        };
        this._input.PreviewKeyDown += this.InputKeyDown;
        this._input.PreviewKeyUp += (_, args) =>
        {
            if (!Down(VirtualKey.Control) && (args.Key == VirtualKey.Application || args.Key == VirtualKey.F10 && Down(VirtualKey.Shift)))
            {
                args.Handled = true;
            }
        };
        this._input.ContextFlyout = null;
        this._input.SelectionFlyout = null;
        this._input.ContextRequested += (_, args) => args.Handled = true;
        this._input.RegisterPropertyChangedCallback(
            TextBox.TextProperty, (_, _) =>
            {
                if (this._resettingInput || this.IsReadOnly || this._input.Text.Length == 0 && !this.Session.IsComposing)
                {
                    return;
                }

                if (this.Session.IsComposing && !this._compositionEnding)
                {
                    this.Session.Compose(this._input.Text, false);
                }
                else
                {
                    this.QueueCommit();
                }
            });
        this._input.TextCompositionStarted += (_, _) =>
        {
            if (this.IsReadOnly)
            {
                return;
            }

            if (this._compositionEnding)
            {
                this.FlushInput();
            }

            this._inputGeneration++;
            this._compositionEnding = false;
            this.Session.BeginComposition();
        };
        this._input.TextCompositionChanged += (_, _) =>
        {
            if (this.Session.IsComposing)
            {
                this.Session.Compose(this._input.Text, false);
            }
        };
        this._input.TextCompositionEnded += (_, _) =>
        {
            this._compositionEnding = true;
            this.QueueCommit();
        };
        this._extent.PointerEntered += this.TrackMouseCursor;
        this._extent.AddHandler(PointerMovedEvent, new PointerEventHandler(this.TrackMouseCursor), true);
        this._extent.PointerExited += (_, e) =>
        {
            if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
            {
                return;
            }

            this.UpdateMousePosition(null);
        };
        this.PreviewKeyDown += this.CursorModifierChanged;
        this.PreviewKeyUp += this.CursorModifierChanged;
        this._extent.PointerPressed += this.PointerDown;
        this._extent.PointerWheelChanged += this.CodePointerWheelChanged;
        this._extent.PointerMoved += this.PointerMove;
        this._extent.PointerReleased += this.PointerUp;
        this._extent.PointerCaptureLost += (_, e) =>
        {
            if (this._pointer == e.Pointer.PointerId)
            {
                this.CancelSelectionGesture();
            }
        };
        this._extent.PointerCanceled += (_, e) =>
        {
            if (this._pointer == e.Pointer.PointerId)
            {
                this.CancelSelectionGesture();
            }
        };
        this._extent.DoubleTapped += (_, e) =>
        {
            if (this._layout is not { } layout)
            {
                return;
            }

            var point = e.GetPosition(this._extent);
            if (this.SelectedImageBounds() is { } image && image.Contains(point))
            {
                this.CancelSelectionGesture();
                this._extent.ReleasePointerCaptures();
                if (!this.IsReadOnly)
                {
                    _ = this.EditImageAsync();
                }
            }
            else if (e.PointerDeviceType != PointerDeviceType.Mouse)
            {
                this.SelectUnit(layout.Hit(point), paragraph: false);
            }

            e.Handled = true;
        };
        this._extent.RightTapped += (_, e) =>
        {
            var point = e.GetPosition(this._extent);
            this.ShowContextMenu(point, false);
            e.Handled = true;
        };
    }

    private void TrackMouseCursor(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
        {
            return;
        }

        this.UpdateMousePosition(this._extent.Equals(e.OriginalSource) ? e.GetCurrentPoint(this._scroll).Position : null);
    }

    internal void UpdateMousePosition(Point? viewport)
    {
        this._mouseViewport = viewport;
        if (viewport is null || this._selectionDragViewport is null)
        {
            this.RefreshPointerCursor();
        }
    }

    private void ObserveModifierKeys(UIElement? root)
    {
        if (this._modifierKeyRoot == root)
        {
            return;
        }

        if (this._modifierKeyRoot is { } previous)
        {
            previous.RemoveHandler(KeyDownEvent, this._modifierKeyHandler!);
            previous.RemoveHandler(KeyUpEvent, this._modifierKeyHandler!);
        }

        this._modifierKeyRoot = root;
        if (root is not null)
        {
            var handler = this._modifierKeyHandler ??= this.CursorModifierChanged;
            root.AddHandler(KeyDownEvent, handler, true);
            root.AddHandler(KeyUpEvent, handler, true);
        }
    }

    private void CursorModifierChanged(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl)
        {
            this.RefreshPointerCursor();
        }
    }

    private void RefreshPointerCursor()
    {
        this.RefreshPointerCursor(Down(VirtualKey.Control));
    }

    internal void RefreshPointerCursor(bool control)
    {
        this.ObserveModifierKeys(this.IsLoaded && !this.IsReadOnly && this._mouseViewport.HasValue ? this.XamlRoot?.Content : null);
        if (this._pressedBlock is not null && this._dragViewport is not null)
        {
            this.HideInlineHint();
            this.SetHoveredLink(null);
            this._extent.SetPointerCursor(InputSystemCursorShape.SizeNorthSouth);
            return;
        }

        if (this._selectionDragViewport is { } drag && this._layout is { } layout)
        {
            this.HideInlineHint();
            this.SetHoveredLink(null);
            var hit = layout.Hit(new(drag.X, drag.Y + this.ScrollOffset));
            var allowed = this.InViewport(drag) && this.Session.CanDropSelection(hit.Position, control);
            (int Position, bool Trailing)? target = allowed ? (hit.Position, hit.Trailing) : null;
            if (this._selectionDrop != target)
            {
                this._selectionDrop = target;
                this._canvas?.Invalidate();
            }

            this._extent.SetPointerCursor(allowed ? InputSystemCursorShape.Arrow : InputSystemCursorShape.UniversalNo);
            if (allowed)
            {
                this.ShowSelectionDragBadge(drag, control);
                return;
            }
        }
        else
        {
            MarkdownCanvasLayout.LinkHover? hover = null;
            CanvasMarkup hint = default;
            var shape = this._mouseViewport is { } point && this.InViewport(point)
                ? this.CursorAt(new(point.X, point.Y + this.ScrollOffset), this.IsReadOnly || control, out hover, out hint)
                : null;
            this.UpdateInlineHint(hint);
            this.SetHoveredLink(this._layout?.HasLinkHoverEffects == true ? hover : null);
            this._extent.SetPointerCursor(shape);
        }

        this.SelectionDragBadge.Visibility = Visibility.Collapsed;
    }

    private void SetHoveredLink(MarkdownCanvasLayout.LinkHover? hover)
    {
        if (this.HoveredLink != hover)
        {
            this.HoveredLink = hover;
            this._canvas?.Invalidate();
        }
    }

    private void ShowSelectionDragBadge(Point point, bool copy)
    {
        var glyph = copy ? "\uE710" : "\uE72A";
        var badge = this.SelectionDragBadge;
        if (badge.Visibility != Visibility.Visible || this.DragGlyph.Glyph != glyph)
        {
            this.DragGlyph.Glyph = glyph;
            this.DragLabel.Text = WinUIResourceStrings.Get(copy ? "CanvasCopy" : "CanvasMove");
            badge.Visibility = Visibility.Visible;
            badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        var size = badge.DesiredSize;
        this.DragBadgeOffset.X = Math.Max(0, point.X + 16 + size.Width <= this._width ? point.X + 16 : point.X - size.Width - 8);
        this.DragBadgeOffset.Y = Math.Max(
            0, point.Y + 20 + size.Height <= this._scroll.ViewportHeight ? point.Y + 20 : point.Y - size.Height - 8);
    }

    internal InputSystemCursorShape? CursorAt(Point point, bool followLinks)
    {
        return this.CursorAt(point, followLinks, out _);
    }

    internal InputSystemCursorShape? CursorAt(Point point, bool followLinks, out MarkdownCanvasLayout.LinkHover? hover)
    {
        return this.CursorAt(point, followLinks, out hover, out _);
    }

    private InputSystemCursorShape? CursorAt(
        Point point,
        bool followLinks,
        out MarkdownCanvasLayout.LinkHover? hover,
        out CanvasMarkup hint)
    {
        hover = null;
        hint = default;
        if (this._layout is not { Boxes.Count: > 0 } layout)
        {
            return null;
        }

        InputSystemCursorShape? background = this.IsReadOnly ? null : InputSystemCursorShape.IBeam;
        if (layout.BlockGestureAt(point) is not null)
        {
            return this.IsReadOnly || this.IsCompact ? null : InputSystemCursorShape.Arrow;
        }

        if (layout.HoverAt(point) is not { } part)
        {
            return background;
        }

        var box = layout.BoxFor(part);
        if (box.CodeMaximum > 0 && box.CodeScrollBounds.Contains(point) || box.CodeGutterWidth > 0 && box.CodeGutter.Contains(point))
        {
            return InputSystemCursorShape.Arrow;
        }

        if (box.IsReplacement || !box.Bounds.Contains(point))
        {
            return background;
        }

        if (part.Kind == CanvasParagraphKind.Rule)
        {
            return null;
        }

        var summary = this.IsReadOnly && part.IsSummary;

        if (part.TableRoot?.IsFrontMatter == true && (part.MetadataScalar is null || !this.Session.CanAuthor(MarkdownFeatures.FrontMatter)))
        {
            background = null;
        }

        var task = !this.IsReadOnly && part.TaskOffset >= 0;
        var backLink = followLinks && part is { Kind: CanvasParagraphKind.Footnote, Marker.Length: > 0, Footnote.Links.Count: > 0 };
        if ((task || backLink) && HitMarker(box, point))
        {
            return InputSystemCursorShape.Hand;
        }

        if (layout.CharacterAt(box, point) is not { } hit)
        {
            return summary ? InputSystemCursorShape.Hand : background;
        }

        if ((this._pointer is null || this._dragDocument is not null) && this.IsDraggableCharacter(hit.Position))
        {
            return InputSystemCursorShape.Arrow;
        }

        hint = LinkMarkupAt(part, hit.Position, false);
        if (followLinks && hint.ActivationAddress is not null)
        {
            hover = new(part, hint);
            return InputSystemCursorShape.Hand;
        }

        if (summary || followLinks && FootnoteAt(part, hit.Position, false) is not null)
        {
            return InputSystemCursorShape.Hand;
        }

        return hit.Picture ? null : InputSystemCursorShape.IBeam;
    }

    private bool IsDraggableCharacter(int position)
    {
        return !this.IsReadOnly && this.Session.Selection.Start <= position && position < this.Session.Selection.End;
    }

    private bool OverDragSelection(Point point)
    {
        return !this.IsReadOnly
               && !this.Session.Selection.Empty
               && this._layout is { } layout
               && layout.HoverAt(point) is { } part
               && layout.CharacterAt(layout.BoxFor(part), point) is { } hit
               && this.IsDraggableCharacter(hit.Position);
    }

    private static bool HitMarker(MarkdownCanvasLayout.Box box, Point point)
    {
        return box.Bounds.Contains(point)
               && point.X < box.Origin.X
               && point.Y >= box.Origin.Y
               && point.Y < box.Origin.Y + box.Layout.GetLineMetrics()[0].Height;
    }

    private static bool WithinClickDistance(Point first, Point second)
    {
        return Math.Abs(first.X - second.X) < SelectionDragThreshold && Math.Abs(first.Y - second.Y) < SelectionDragThreshold;
    }

    private CanvasSelection UnitAt((int Position, bool Trailing, CanvasParagraph Part) hit, bool paragraph)
    {
        var part = hit.Part;
        if (paragraph)
        {
            if (part.Kind != CanvasParagraphKind.Code)
            {
                return new(part.Start, part.End);
            }

            var offset = hit.Position - part.Start;
            var start = part.Text.AsSpan(0, offset).LastIndexOf('\n') + 1;
            var next = part.Text.IndexOf('\n', offset);
            return new(part.Start + start, next < 0 ? part.End : part.Start + next);
        }

        var at = (hit.Trailing || hit.Position == part.End) && hit.Position > part.Start
            ? this.Session.Step(hit.Position, false)
            : hit.Position;
        var local = at - part.Start;
        if (part.HasTokens && part.RunsIn(local, local + 1).FirstOrDefault() is { Token: not null } token)
        {
            return new(part.Start + token.Start, part.Start + token.Start + token.Text.Length);
        }

        var left = Math.Clamp(this.Session.Step(this.Session.Step(at, true), false, true), part.Start, part.End);
        var right = Math.Min(part.End, this.Session.Step(left, true, true));
        while (right > left && char.IsWhiteSpace(this.Session.Document.Text[right - 1]))
        {
            right--;
        }

        return new(left, right);
    }

    private void SelectUnit((int Position, bool Trailing, CanvasParagraph Part) hit, bool paragraph)
    {
        var range = this.UnitAt(hit, paragraph);
        this._dragDocument = null;
        this._selectionDragViewport = null;
        this._selectionDrop = null;
        this._selectionUnit = this._selectionPress.HasValue ? (this.Session.Document, range, paragraph) : null;
        var block = paragraph
                    && !this.IsReadOnly
                    && !this.IsCompact
                    && hit.Part.Block is { Syntax: ParagraphBlock, Parent.Syntax: QuoteBlock } child
            ? child
            : null;
        this._suppressCaretReveal = true;
        try
        {
            this.Session.Select(range.Start, range.End, block: block);
        }
        finally
        {
            this._suppressCaretReveal = false;
        }
    }

    private void ShowContextMenu(Point point, bool keyboard)
    {
        var menu = this.ContextMenuAt(point, keyboard);
        if (menu is null)
        {
            return;
        }

        if (!keyboard)
        {
            this._input.Focus(FocusState.Pointer);
        }

        menu.ShowAt(this._extent, point);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(MenuFlyoutSeparator))]
    internal MenuFlyout? ContextMenuAt(Point point, bool keyboard = false)
    {
        this.HideInlineHint();
        this.FlushInput();
        if (this._layout is not { } layout)
        {
            return null;
        }

        var menuDocument = this.Session.Document;
        var blockTarget = keyboard ? this.Session.SelectedBlock?.Preview?.Owner : layout.PreviewAt(point)?.Owner;
        if (blockTarget is not null)
        {
            if (this.IsReadOnly || this.IsCompact)
            {
                return null;
            }

            var blockMenu = this.CreateEditorMenu();
            this.AddBlockActions(blockMenu.Items, blockTarget);
            this.AddBlockScopeMenus(blockMenu.Items, blockTarget, blockTarget);
            return blockMenu;
        }

        var hit = layout.Hit(point);
        if (!keyboard)
        {
            if (layout.BoxFor(hit.Part).IsReplacement)
            {
                return null;
            }

            var image = hit.Part.Runs.FirstOrDefault(r =>
                r.Image is not null && layout.ImageBounds(hit.Part, r.Start) is { } box && box.Contains(point));
            if (image is not null)
            {
                this.Session.Select(hit.Part.Start + image.Start, hit.Part.Start + image.Start + 1);
            }
            else if (hit.Position < this.Session.Selection.Start
                     || hit.Position > this.Session.Selection.End
                     || this.Session.Selection.Empty)
            {
                this.SelectPoint(point, false);
            }
        }

        var selected = this.Session.Selection;
        var actionPart = keyboard ? this.Session.Document.PartAt(selected.Active) : hit.Part;
        var picture = this.SelectedImageBounds() is { } bounds && (keyboard || bounds.Contains(point));
        var menu = this.CreateEditorMenu();
        if (!this.IsReadOnly)
        {
            Command("Undo", this.Session.CanUndo, () => this.Undo(), "Ctrl+Z", Symbol.Undo);
            Command("Redo", this.Session.CanRedo, () => this.Redo(), "Ctrl+Y", Symbol.Redo);
            menu.Items.Add(new MenuFlyoutSeparator());
            Command("CanvasCut", !selected.Empty, () => this.CopySelection(true), "Ctrl+X", Symbol.Cut);
        }

        Command("CanvasCopy", !selected.Empty, () => this.CopySelection(), "Ctrl+C", Symbol.Copy);
        if (!this.IsReadOnly)
        {
            Command("CanvasPaste", true, () => _ = this.PasteAsync(), "Ctrl+V", Symbol.Paste);
        }

        Command(
            "CanvasSelectAll", this.Session.Document.Text.Length > 0,
            () => this.Session.Select(0, this.Session.Document.Text.Length, entireDocument: true), "Ctrl+A");
        menu.Items.Add(new MenuFlyoutSeparator());
        if (actionPart.Quote is not null)
        {
            this.AddAlertTypeMenu(menu.Items, actionPart);
        }

        if (this.CanPickCodeLanguage(actionPart))
        {
            var target = this.Session.Document;
            Command(
                "CodeLanguage", true, () =>
                {
                    if (this.Session.Document == target)
                    {
                        this.ShowCodeLanguage(actionPart, this._extent, point);
                    }
                });
        }

        this.AddTaskCommand(menu.Items, actionPart);
        if (!this.IsReadOnly && actionPart.Block?.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            var editable = this.Session.CanAuthor(MarkdownFeatures.FrontMatter);
            if (actionPart.Cell is { } metadataCell)
            {
                while (metadataCell.Table.ParentCell is { } parent)
                {
                    metadataCell = parent;
                }

                Command(
                    "AddMetadataField", editable, () =>
                    {
                        if (!this.IsReadOnly)
                        {
                            this.Session.ChangeMetadataField(actionPart, true);
                        }
                    });
                var label = metadataCell.Table.Cells.Count == 2
                    ? WinUIResourceStrings.Get("RemoveMetadata")
                    : WinUIResourceStrings.FormatDefault(
                        "RemoveMetadataField", metadataCell.Table.CellAt(metadataCell.Row, 0)!.FirstPart.Text);
                var remove = new MenuFlyoutItem { Text = label, IsEnabled = editable };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(remove, "RemoveMetadataField");
                remove.Click += (_, _) =>
                {
                    if (!this.IsReadOnly)
                    {
                        this.Session.ChangeMetadataField(actionPart, false);
                    }
                };
                menu.Items.Add(remove);
            }

            Command("EditMetadataSource", editable, () => _ = this.EditFrontMatterAsync(), "F2");
        }

        if ((actionPart.Cell ?? actionPart.CaptionFor?.Cells.FirstOrDefault()) is { Table.Root.IsFrontMatter: false } activeCell)
        {
            var items = menu.Items;
            for (var current = activeCell; current is not null; current = current.Table.ParentCell)
            {
                var cell = current;
                if (cell != activeCell)
                {
                    var containing = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("ContainingTable") };
                    items.Add(containing);
                    items = containing.Items;
                }

                Command("CopyTable", true, () => this.CopyTableScope(cell, TablePart.Table), items: items);
                if (!this.IsReadOnly && this.Session.CanAddCellParagraph(cell))
                {
                    Command("AddCellParagraph", true, () => this.Session.AddCellParagraph(cell), items: items);
                }

                foreach (var axis in new[] { TablePart.Row, TablePart.Column })
                {
                    var label = axis == TablePart.Row
                        ? cell.Row == 0 && cell.Table.HasHeaderRow
                            ? WinUIResourceStrings.Get("HeaderRowActions")
                            : WinUIResourceStrings.FormatDefault("RowActions", cell.Row)
                        : WinUIResourceStrings.FormatDefault("ColumnActions", cell.Column + 1);
                    var submenu = new MenuFlyoutSubItem { Text = label };
                    this.AddTableActions(submenu.Items, actionPart, axis, cell);
                    items.Add(submenu);
                }
            }
        }

        void Command(
            string resource,
            bool enabled,
            Action click,
            string shortcut = "",
            Symbol? icon = null,
            IList<MenuFlyoutItemBase>? items = null)
        {
            var item = new MenuFlyoutItem
            {
                Text = WinUIResourceStrings.Get(resource), IsEnabled = enabled, KeyboardAcceleratorTextOverride = shortcut
            };
            if (icon.HasValue)
            {
                item.Icon = new SymbolIcon(icon.Value);
            }

            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, resource);
            item.Click += (_, _) =>
            {
                try
                {
                    click();
                }
                catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
                {
                    this.Recovery.Report(MarkdownFailureStage.Command, resource, MarkdownRecovery.Skipped, error);
                }
            };
            (items ?? menu.Items).Add(item);
        }

        if (picture)
        {
            var document = this.Session.Document;

            bool StillSelected()
            {
                return this.Session.Document == document && this.Session.Selection == selected;
            }

            var target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, this.Session);
            if (target.Picture is { } image && this.IsImageUnavailable(image))
            {
                Command(
                    "RecoveryRetry", true, () =>
                    {
                        if (StillSelected())
                        {
                            this.RetryImage(image);
                        }
                    }, icon: Symbol.Refresh);
            }

            if (!this.IsReadOnly)
            {
                Command(
                    "ImageProperties", true, () =>
                    {
                        if (StillSelected())
                        {
                            _ = this.EditImageAsync();
                        }
                    });
                Command(
                    "ResetImageSize", target.Picture is { } img && (img.Width.Length != 0 || img.Height.Length != 0), () =>
                    {
                        if (StillSelected())
                        {
                            this.ResetImageSize();
                        }
                    });
            }

            foreach (var (key, action) in MarkdownClipboard.Commands(
                         target, this.DocumentUri, this.Document.ReadFeatures, this.Configuration, this))
            {
                Command(key, true, action);
            }
        }

        var actionOffset = picture ? selected.Start : keyboard ? selected.Active : hit.Position;
        var trailing = !picture && (keyboard ? this._trailing : hit.Trailing);
        var local = actionOffset - actionPart.Start - (trailing ? 1 : 0);
        var artwork = actionPart.Runs.FirstOrDefault(r =>
            r.EmojiArtwork is not null
            && (keyboard
                ? r.Start <= local && local < r.Start + r.Text.Length
                : layout.ImageBounds(actionPart, r.Start) is { } area && area.Contains(point)));
        if (artwork?.EmojiArtwork?.EmojiShortcode is { } shortcode)
        {
            Command("CopyEmojiShortcode", true, () => MarkdownClipboard.CopyText(shortcode));
            actionOffset = actionPart.Start + artwork.Start;
            trailing = false;
        }

        var actionBox = layout.BoxFor(actionPart);
        var linkPosition = keyboard ? actionOffset - (trailing ? 1 : 0) : layout.CharacterAt(actionBox, point)?.Position;
        var link = !actionBox.IsReplacement && linkPosition is { } position ? LinkMarkupAt(actionPart, position, false) : default;
        if (keyboard
            && !selected.Empty
            && !actionBox.IsReplacement
            && LinkMarkupAt(actionPart, selected.Start, false) is { End: > 0 } selectedLink
            && selectedLink.Start + actionPart.Start == selected.Start
            && selectedLink.End + actionPart.Start == selected.End)
        {
            link = selectedLink;
        }

        if (link.ActivationAddress is { } address)
        {
            Command(
                "CanvasOpenLink", true, () =>
                {
                    if (menuDocument == this.Session.Document)
                    {
                        this.OpenLink(link);
                    }
                });
            Command(
                "CanvasCopyAddress", this.Configuration?.ResourceTransfer?.Contains(address) != true, () =>
                {
                    if (this.Configuration?.ResourceTransfer?.Contains(address) != true)
                    {
                        MarkdownClipboard.CopyText(address);
                    }
                });
        }

        if (link.Address is not null || link.Token is not null)
        {
            this.AddInlineContextMenuItems(menu.Items, actionPart, link);
            if (this._layout != layout || this.Session.Document != menuDocument)
            {
                return null;
            }
        }

        var reference = FootnoteAt(actionPart, keyboard ? selected.Active : hit.Position, keyboard ? this._trailing : hit.Trailing);
        if (reference is not null)
        {
            Command("GoToFootnote", true, () => this.GoToFootnote(reference.Footnote));
        }

        if (actionPart.Footnote is { Links.Count: > 0 } note)
        {
            foreach (var origin in note.Links)
            {
                var index = origin.Index - note.Links[0].Index + 1;
                var back = new MenuFlyoutItem { Text = WinUIResourceStrings.FormatDefault("ReturnToFootnoteReference", note.Order, index) };
                back.Click += (_, _) => this.SetCaretFromSourceOffset(origin.Span.Start);
                menu.Items.Add(back);
            }
        }

        if (!picture && actionPart.Block?.Syntax is not Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            if (!this.IsReadOnly && this.Formatting.AvailableFormats != MarkdownTextFormat.None)
            {
                var formats = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("TextFormatting") };
                this.AddInlineFormats(formats.Items);
                menu.Items.Add(formats);
            }

            if (!this.IsReadOnly)
            {
                if (CanStyle(actionPart) || actionPart.Definition is not null || this.Session.CanAlignBlock())
                {
                    var styles = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("ParagraphStyle") };
                    this.AddParagraphStyles(styles.Items, includeAlertTypes: actionPart.Quote is null);
                    menu.Items.Add(styles);
                }

                var insert = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("Insert") };
                Command(
                    "Link", true, () => _ = this.EditLinkAsync(), this.Shortcuts.GetText(MarkdownEditorCommand.Link), items: insert.Items);
                Command("Image", true, () => _ = this.EditImageAsync(), items: insert.Items);
                Command("Table", this.Session.CanAuthor(MarkdownFeatures.PipeTables), () => this.InsertTable(), items: insert.Items);
                Command("InsertFootnote", this.Session.CanInsertFootnote(), () => this.InsertFootnote(), items: insert.Items);
                if (this.Session.Document.ShowFrontMatter)
                {
                    Command("FrontMatter", this.Session.CanInsertFrontMatter, () => this.InsertFrontMatter(), items: insert.Items);
                }

                Command(
                    "CollapsibleSection", this.Session.CanAuthor(MarkdownFeatures.Html), () => this.InsertCollapsibleSection(),
                    items: insert.Items);
                if (this.Session.CanWrapDiv(actionPart))
                {
                    Command("WrapDiv", true, () => this.Session.ChangeDiv(false), items: insert.Items);
                }

                menu.Items.Add(insert);
                if (this.Session.CanAuthor(MarkdownFeatures.Html) && this.Session.Document.HtmlBlockAt(selected, divOnly: true) is not null)
                {
                    Command("UnwrapDiv", true, () => this.Session.ChangeDiv(true));
                }

                if (this.Session.CanAuthor(MarkdownFeatures.Html)
                    && actionPart.Block is { } part
                    && this.Session.DisclosureAround(part.From) is { } details)
                {
                    var open = new ToggleMenuFlyoutItem
                    {
                        Text = WinUIResourceStrings.Get("OpenByDefault"), IsChecked = details.InitiallyOpen
                    };
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(open, "OpenByDefault");
                    open.Click += (_, _) =>
                    {
                        this.FlushInput();
                        this.Session.SetDisclosureDefault(details, !details.InitiallyOpen);
                    };
                    menu.Items.Add(open);
                }
            }
        }

        if (!this.IsCompact && !this.IsReadOnly && actionPart.Block is { } owner)
        {
            this.AddBlockScopeMenus(menu.Items, owner);
        }

        if (menu.Items[^1] is MenuFlyoutSeparator)
        {
            menu.Items.RemoveAt(menu.Items.Count - 1);
        }

        return menu;
    }

    private void QueueCommit()
    {
        var generation = ++this._inputGeneration;
        this.DispatcherQueue.TryEnqueue(
            DispatcherQueuePriority.Normal, () =>
            {
                if (generation == this._inputGeneration && (!this.Session.IsComposing || this._compositionEnding))
                {
                    this.FlushInput();
                }
            });
    }

    private void ResetInput()
    {
        this._inputGeneration++;
        this._compositionEnding = false;
        this._resettingInput = true;
        try
        {
            this._input.Text = string.Empty;
        }
        finally
        {
            this._resettingInput = false;
        }
    }

    internal void FlushInput(bool acceptPending = false)
    {
        if (this._resettingInput)
        {
            return;
        }

        var text = this._input.Text;
        try
        {
            if (this.Session.IsComposing)
            {
                this.Session.Compose(text, true);
            }
            else if ((!this.IsReadOnly || acceptPending) && text.Length != 0)
            {
                this.Session.Replace(text, typing: true);
            }
        }
        finally
        {
            this.ResetInput();
        }
    }

    private void PointerDown(object sender, PointerRoutedEventArgs e)
    {
        this.HideInlineHint();
        var pointer = e.GetCurrentPoint(this._extent);
        var point = pointer.Position;
        var left = pointer.Properties.IsLeftButtonPressed;
        if (this._pointer is { } active && active != e.Pointer.PointerId)
        {
            return;
        }

        var mouseClick = left && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && e.KeyModifiers == VirtualKeyModifiers.None;
        if (!mouseClick)
        {
            this._mouseClick = null;
        }

        this.HoverDocument(point);
        if (this._layout is null || !left)
        {
            return;
        }

        this.FlushInput();
        if (this.BlockGestureAt(point) is not null)
        {
            if (this.IsReadOnly || this.IsCompact || !this._extent.CapturePointer(e.Pointer))
            {
                return;
            }

            this._pointer = e.Pointer.PointerId;
            this.BeginSelectionGesture(point, false);
            e.Handled = true;
            return;
        }

        var hit = this._layout.Hit(point);
        var box = this._layout.BoxFor(hit.Part);
        if (box.IsReplacement)
        {
            return;
        }

        if (this.TryToggleTaskMarker(box, point))
        {
            e.Handled = true;
            return;
        }

        this._input.Focus(FocusState.Pointer);
        if (this.IsReadOnly
            && hit.Part.IsSummary
            && box.Bounds.Contains(point)
            && LinkMarkupAt(hit.Part, hit.Position, hit.Trailing).ActivationAddress is null)
        {
            var disclosure = hit.Part.Disclosure!;
            this.Session.SetDisclosure(disclosure, !disclosure.Expanded);
            e.Handled = true;
            return;
        }

        var followLinks = (this.IsReadOnly || (e.KeyModifiers & VirtualKeyModifiers.Control) != 0) && !this.OverDragSelection(point);
        if (followLinks
            && FootnoteAt(hit.Part, hit.Position, hit.Trailing) is { } reference
            && this._layout.Rectangles(hit.Part.Start, hit.Part.End).Any(r => r.Contains(point)))
        {
            this.GoToFootnote(reference.Footnote);
            e.Handled = true;
            return;
        }

        if (followLinks
            && hit.Part is { Kind: CanvasParagraphKind.Footnote, Marker.Length: > 0, Footnote.Links.Count: > 0 }
            && HitMarker(box, point))
        {
            this.SetCaretFromSourceOffset(hit.Part.Footnote.Links[0].Span.Start);
            e.Handled = true;
            return;
        }

        if (followLinks
            && LinkMarkupAt(hit.Part, hit.Position, hit.Trailing) is { ActivationAddress: not null } link
            && this._layout.Rectangles(hit.Part.Start, hit.Part.End).Any(r => r.Contains(point)))
        {
            this.OpenLink(link);
            e.Handled = true;
            return;
        }

        var captured = this._extent.CapturePointer(e.Pointer);
        if (captured)
        {
            this._pointer = e.Pointer.PointerId;
        }

        this.BeginSelectionGesture(
            point, (e.KeyModifiers & VirtualKeyModifiers.Shift) != 0, mouseClick ? (long)(pointer.Timestamp / 1000) : null);
        if (!captured)
        {
            this.EndSelectionGesture(point, false);
        }

        e.Handled = true;
    }

    internal bool TryToggleTaskMarker(MarkdownCanvasLayout.Box box, Point point)
    {
        if (this.IsReadOnly || box.Part.TaskOffset < 0 || !HitMarker(box, point))
        {
            return false;
        }

        var document = this.Session.Document;
        this.FocusWithoutCaretReveal(FocusState.Pointer);
        if (this.IsReadOnly || this.Session.Document != document)
        {
            return true;
        }

        // The edit keeps the existing selection, which can be several screens away.
        var previous = this._suppressCaretReveal;
        this._suppressCaretReveal = true;
        try
        {
            this.Session.ToggleTask(box.Part);
            return true;
        }
        finally
        {
            this._suppressCaretReveal = previous;
        }
    }

    internal void BeginSelectionGesture(Point point, bool extend, long? mouseTime = null)
    {
        if (this._layout is not { } layout)
        {
            return;
        }

        if (this.BlockGestureAt(point) is { } block)
        {
            this.BeginBlockGesture(block, point);
            return;
        }

        if (!extend
            && this.Session.SelectedBlock is { } selected
            && (selected.Preview is not null || selected.Syntax is QuoteBlock || selected.IsList)
            && this.OverDragSelection(point)
            && this.BeginBlockGesture(selected, point))
        {
            return;
        }

        var hit = layout.Hit(point);
        var image = extend ? null : ImageAt(layout, hit.Part, point);
        var clicks = 1;
        if (!extend
            && image is null
            && mouseTime is { } now
            && this._mouseClick is { } last
            && last.Part == hit.Part
            && now >= last.Time
            && now - last.Time <= this._clickSettings.DoubleClickTime
            && WithinClickDistance(point, last.Point))
        {
            clicks = last.Count + 1;
        }

        this._selectionPress = point;
        if (clicks > 1)
        {
            this.SelectUnit(hit, paragraph: clicks == 3);
        }
        else
        {
            var move = !extend && this.OverDragSelection(point);
            if (!move)
            {
                this.SelectHit(hit.Position, hit.Trailing, extend, image);
            }

            if (!this.IsReadOnly && (move || image.HasValue))
            {
                this._dragDocument = this.Session.Document;
                this._dragSelection = this.Session.Selection;
            }
        }

        this._mouseClick = !extend && image is null && clicks < 3 && mouseTime is { } time ? (hit.Part, point, time, clicks) : null;
        this.RefreshPointerCursor();
    }

    private static int? ImageAt(MarkdownCanvasLayout layout, CanvasParagraph part, Point point)
    {
        foreach (var run in part.Runs)
        {
            if (run.Image is not null && layout.ImageBounds(part, run.Start) is { } bounds && bounds.Contains(point))
            {
                return part.Start + run.Start;
            }
        }

        return null;
    }

    internal void SelectPoint(Point point, bool extend)
    {
        if (this._layout is not { } layout)
        {
            return;
        }

        var hit = layout.Hit(point);
        this.SelectHit(hit.Position, hit.Trailing, extend, extend ? null : ImageAt(layout, hit.Part, point));
    }

    private void SelectHit(int position, bool trailing, bool extend, int? image)
    {
        this._preferredX = null;
        this._trailing = trailing;
        if (image is { } start)
        {
            this.Session.Select(start, start + 1);
        }
        else
        {
            this.Session.Select(extend ? this.Session.Selection.Anchor : position, position);
        }
    }

    private void PointerMove(object sender, PointerRoutedEventArgs e)
    {
        if (this._pointer != e.Pointer.PointerId)
        {
            return;
        }

        var pointer = e.GetCurrentPoint(this._extent);
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !pointer.Properties.IsLeftButtonPressed)
        {
            return;
        }

        this.UpdateSelectionGesture(pointer.Position, (e.KeyModifiers & VirtualKeyModifiers.Control) != 0);
        e.Handled = true;
    }

    internal void UpdateSelectionGesture(Point point, bool control = false)
    {
        if (this._selectionPress is not { } pressed || this._layout is not { } layout)
        {
            return;
        }

        var nearPress = WithinClickDistance(point, pressed);
        if (!nearPress)
        {
            this._mouseClick = null;
        }

        // Once the pointer really drags, the edges scroll; past an edge the gesture uses the nearest visible point.
        var raw = point;
        this._edgeArmed |= !nearPress;
        if (this._edgeArmed && this._pressedBlock is null)
        {
            this.TrackEdgeScroll(new(point.X, point.Y - this.ScrollOffset));
        }

        point = this.ClampToViewport(point);
        if (this._pressedBlock is { } pressedBlock)
        {
            if (!nearPress || this._dragViewport is not null)
            {
                if (pressedBlock.Document != this.Session.Document || this.IsReadOnly)
                {
                    this.CancelSelectionGesture();
                    return;
                }

                if (this.Session.SelectedBlock != pressedBlock)
                {
                    this.SelectBlock(pressedBlock);
                }

                this.UpdateHandleDrag(new(raw.X, raw.Y - this.ScrollOffset));
                this.RefreshPointerCursor();
            }

            return;
        }

        if (this._selectionUnit is { } unit)
        {
            var origin = unit.Range;
            var target = nearPress ? origin : this.UnitAt(layout.Hit(point), unit.Paragraph);
            if (target.End <= origin.Start)
            {
                this.Session.Select(origin.End, target.Start);
            }
            else if (target.Start >= origin.End)
            {
                this.Session.Select(origin.Start, target.End);
            }
            else if (this.Session.Selection != origin)
            {
                this.Session.Select(origin.Start, origin.End);
            }

            return;
        }

        if (this._dragDocument is null)
        {
            if (!nearPress || this._mouseClick is null)
            {
                this.SelectPoint(point, true);
            }

            return;
        }

        if (this._selectionDragViewport is null && nearPress)
        {
            return;
        }

        this._selectionDragViewport = new(point.X, point.Y - this.ScrollOffset);
        this.RefreshPointerCursor(control);
    }

    private void PointerUp(object sender, PointerRoutedEventArgs e)
    {
        if (this._pointer != e.Pointer.PointerId)
        {
            return;
        }

        this.EndSelectionGesture(e.GetCurrentPoint(this._extent).Position, (e.KeyModifiers & VirtualKeyModifiers.Control) != 0);
        this._extent.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    internal void EndSelectionGesture(Point point, bool copy)
    {
        if (this._pressedBlock is { } block)
        {
            var moved = this._dragViewport is not null;
            var onBlock = this._selectionPress is { } press && this.BlockGestureAt(press) == block;
            this._pressedBlock = null;
            this.FinishHandleDrag(point, moved);
            this.CancelSelectionGesture();
            if (moved)
            {
                this.HoverDocument(point);
            }
            else if (!this.IsReadOnly && block.Document == this.Session.Document)
            {
                if (onBlock)
                {
                    this.SelectBlock(block);
                }
                else
                {
                    this.SelectPoint(point, false);
                }
            }

            return;
        }

        var current = !this.IsReadOnly && this._dragDocument == this.Session.Document && this._dragSelection == this.Session.Selection;
        var dragged = this._selectionDragViewport is not null;
        var click = this._mouseClick;
        this.CancelSelectionGesture();
        if (current && !dragged)
        {
            this.SelectPoint(point, false);
        }
        else if (current && this._layout is { } layout && this.InViewport(new(point.X, point.Y - this.ScrollOffset)))
        {
            var hit = layout.Hit(point);
            this.Session.MoveSelection(hit.Position, hit.Trailing, copy);
        }

        if (click is { } last && WithinClickDistance(point, last.Point))
        {
            this._mouseClick = last;
        }
    }

    private void CancelSelectionGesture()
    {
        if (this._pressedBlock is not null)
        {
            this._pressedBlock = null;
            this.EndHandleDrag();
        }

        this._edgeArmed = false;
        this.TrackEdgeScroll(null);
        this._pointer = null;
        this._mouseClick = null;
        this._selectionUnit = null;
        this._selectionPress = null;
        this._selectionDragViewport = null;
        this._selectionDrop = null;
        this._dragDocument = null;
        this.RefreshPointerCursor();
        this._canvas?.Invalidate();
    }

    private bool SelectViewerLink(bool previous)
    {
        if (this._layout is not { } layout || this._arranged != this.Session.Document)
        {
            return false;
        }

        var doc = this.Session.Document;
        var edge = previous ? this.Session.Selection.Start : this.Session.Selection.End;
        var index = doc.Parts.IndexOf(doc.PartAt(edge));
        for (; index >= 0 && index < doc.Parts.Count; index += previous ? -1 : 1)
        {
            var part = doc.Parts[index];
            if (layout.BoxFor(part).IsReplacement)
            {
                continue;
            }

            var links = previous ? part.Markup.AsEnumerable().Reverse() : part.Markup;
            foreach (var link in links)
            {
                var start = part.Start + link.Start;
                var end = part.Start + link.End;
                if (link.ActivationAddress is null || end <= start || (previous ? end > edge : start < edge))
                {
                    continue;
                }

                this.Session.Select(start, end);
                this.Reveal(start);
                return true;
            }
        }

        return false;
    }

    private static CanvasMarkup LinkMarkupAt(CanvasParagraph part, int position, bool trailing)
    {
        var at = position - part.Start - (trailing ? 1 : 0);
        return part.LinksIn(at, at + 1, includeTokens: true).FirstOrDefault();
    }

    private void AddInlineContextMenuItems(IList<MenuFlyoutItemBase> items, CanvasParagraph part, CanvasMarkup link)
    {
        var configuration = this.Configuration;
        var addLinkItems = configuration?.AddLinkContextMenuItems;
        var addTokenItems = configuration?.AddTokenContextMenuItems;
        if (configuration is null || (link.Token is null ? addLinkItems is null : addTokenItems is null))
        {
            return;
        }

        var layout = this._layout;
        var document = this.Session.Document;

        bool IsCurrent()
        {
            return this._layout == layout
                   && this.Session.Document == document
                   && this.Configuration == configuration
                   && configuration.AddLinkContextMenuItems == addLinkItems
                   && configuration.AddTokenContextMenuItems == addTokenItems;
        }

        try
        {
            var customItems = new List<MenuFlyoutItemBase>();
            if (link.Token is not null)
            {
                if (!this.CanUseToken(link, configuration) || !IsCurrent())
                {
                    return;
                }

                addTokenItems!(new(link, document.Source), customItems);
            }
            else if (MarkdownMedia.LinkRequest(link.Address!, this.DocumentUri, configuration, this.Recovery, this.ResourceOwnerId) is
                         { } request
                     && IsCurrent())
            {
                addLinkItems!(request, part.LinkLabel(link), customItems);
            }

            if (!IsCurrent())
            {
                return;
            }

            foreach (var item in customItems)
            {
                items.Add(item);
            }
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            var operation = link.Token is null
                ? nameof(configuration.AddLinkContextMenuItems)
                : nameof(configuration.AddTokenContextMenuItems);
            this.Recovery.Report(MarkdownFailureStage.Host, operation, MarkdownRecovery.Skipped, error);
        }
    }

    private bool CanUseToken(CanvasMarkup link, MarkdownConfiguration configuration)
    {
        return configuration.ResourceTransfer is not { } transfer
               || (link.TokenTarget is not { } target || transfer.CanRead(this.ResourceOwnerId, target))
               && (link.LinkAddress is not { } original
                   || original == link.TokenTarget
                   || transfer.CanRead(this.ResourceOwnerId, original));
    }

    internal void OpenLink(CanvasMarkup link)
    {
        if (link.ActivationAddress is not { } address)
        {
            return;
        }

        if (link.Token is not null && this.Configuration is { } configuration)
        {
            var document = this.Session.Document;
            if (!this.CanUseToken(link, configuration)
                || this.Session.Document != document
                || this.Configuration != configuration
                || configuration.InvokeToken(link, document.Source, this.Recovery)
                || this.Session.Document != document
                || this.Configuration != configuration)
            {
                return;
            }
        }

        this.OpenLink(address);
    }

    internal async void OpenLink(string address)
    {
        await MarkdownMedia.ActivateLinkAsync(
            address, this.DocumentUri, this.Configuration, this.FollowFragment, this.Recovery, this.ResourceOwnerId);
    }

    private void FollowFragment(string address)
    {
        this.NavigateToFragment(address);
    }

    private void InputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = Down(VirtualKey.Control);
        var shift = Down(VirtualKey.Shift);
        var alt = Down(VirtualKey.Menu);
        // AltGr arrives as Ctrl+RightAlt and types characters, so only Ctrl+LeftAlt reaches shortcuts.
        if (alt && (!control || AltGrDown()))
        {
            return;
        }

        if (this.Session.IsComposing && !this._compositionEnding)
        {
            return;
        }

        if (this.HandleKey(e.Key, control, shift, alt))
        {
            e.Handled = true;
        }
    }

    internal bool HandleKey(VirtualKey key, bool control, bool shift, bool alt = false)
    {
        try
        {
            return this.HandleKeyCore(key, control, shift, alt);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery.Report(MarkdownFailureStage.Command, "HandleKey", MarkdownRecovery.Skipped, error);
            return true;
        }
    }

    private bool HandleKeyCore(VirtualKey key, bool control, bool shift, bool alt)
    {
        if (key == VirtualKey.Escape && this._hintTarget is not null)
        {
            var wasOpen = this._inlineHint?.IsOpen == true;
            this.HideInlineHint();
            if (wasOpen)
            {
                return true;
            }
        }

        // Find and Replace are handled by the editor's preview handler, before the input box sees the key.
        if (this.PressedCommand(key, control, shift, alt) is { } command
                and not (MarkdownEditorCommand.Find or MarkdownEditorCommand.Replace)
            && this.ExecuteCommand(command))
        {
            return true;
        }

        if (alt)
        {
            return false;
        }

        if (key == VirtualKey.Escape && this._pressedBlock is null && this._heldHandle is { } handle)
        {
            handle.Cancel();
            return true;
        }

        if (key == VirtualKey.Escape && this._resize is not null)
        {
            this.EndImageResize(false);
            return true;
        }

        if (key == VirtualKey.Escape && this._selectionPress is not null)
        {
            this.CancelSelectionGesture();
            this._extent.ReleasePointerCaptures();
            return true;
        }

        if (!control && (key == VirtualKey.Application || key == VirtualKey.F10 && shift))
        {
            if (this._layout is not { } layout)
            {
                return false;
            }

            var rect = this.SelectedImageBounds() ?? layout.Caret(this.Session.Document, this.Session.Selection.Active);
            this.ShowContextMenu(new(rect.X + Math.Min(4, rect.Width / 2), rect.Y + Math.Min(4, rect.Height / 2)), true);
            return true;
        }

        if (control)
        {
            switch (key)
            {
                case VirtualKey.A when !shift:
                    this.FlushInput();
                    this.Session.Select(0, this.Session.Document.Text.Length, entireDocument: true);
                    return true;
                case VirtualKey.C when !shift:
                    this.CopySelection();
                    return true;
                case VirtualKey.Insert when !shift:
                    this.CopySelection();
                    return true;
                case VirtualKey.X when !shift && !this.IsReadOnly:
                    this.CopySelection(true);
                    return true;
                case VirtualKey.V when !this.IsReadOnly:
                    _ = (shift ? this.PastePlainTextAsync() : this.PasteAsync());
                    return true;
                case VirtualKey.Z when !this.IsReadOnly:
                    if (shift)
                    {
                        this.Redo();
                    }
                    else
                    {
                        this.Undo();
                    }

                    return true;
                case VirtualKey.Y when !shift && !this.IsReadOnly:
                    this.Redo();
                    return true;
            }
        }

        if (this.IsReadOnly && (key is VirtualKey.Back or VirtualKey.Delete or VirtualKey.Insert || control && key == VirtualKey.Enter))
        {
            return false;
        }

        if (shift && !control && key is VirtualKey.Insert or VirtualKey.Delete)
        {
            if (!this.IsReadOnly)
            {
                if (key == VirtualKey.Insert)
                {
                    _ = this.PasteAsync();
                }
                else
                {
                    this.CopySelection(true);
                }
            }

            return true;
        }

        if (key is not (VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down or VirtualKey.Home or VirtualKey.End
            or VirtualKey.PageUp or VirtualKey.PageDown or VirtualKey.Back or VirtualKey.Delete or VirtualKey.Enter or VirtualKey.Tab))
        {
            return false;
        }

        this.FlushInput();
        var doc = this.Session.Document;
        var selection = this.Session.Selection;
        var at = selection.Active;
        var part = doc.PartAt(at);
        var next = at;
        if (key is not (VirtualKey.Up or VirtualKey.Down or VirtualKey.PageUp or VirtualKey.PageDown))
        {
            this._preferredX = null;
        }

        switch (key)
        {
            case VirtualKey.Tab:
                if (this.IsViewerSurface && !control)
                {
                    return this.SelectViewerLink(shift);
                }

                if (this.IsCompact)
                {
                    return false;
                }

                var first = selection.Empty ? part : doc.PartAt(selection.Start);
                if (!control && !this.IsReadOnly && (first.Kind == CanvasParagraphKind.Code || part.Kind == CanvasParagraphKind.Code))
                {
                    return this.Session.IndentCodeBlock(first, shift, this.CodeTabSize);
                }

                if (!control && !this.IsReadOnly && first.Table is null && (first.Item is not null || first.HtmlItem is not null))
                {
                    return this.Session.IndentList(first, shift);
                }

                if (part.TableRoot is null || control)
                {
                    return false;
                }

                if (doc.NextCell(part, shift) is { } adjacent)
                {
                    next = adjacent.Start;
                }
                else if (!shift && !this.IsReadOnly)
                {
                    this.ParagraphAfter(part);
                    return true;
                }
                else
                {
                    return false;
                }

                shift = false;
                break;
            case VirtualKey.Enter:
                if (this.IsViewerSurface
                    && !shift
                    && !control
                    && this._arranged == doc
                    && this._layout?.BoxFor(part).IsReplacement == false)
                {
                    var position = selection.Empty ? at : selection.Start;
                    var link = LinkMarkupAt(part, position, false);
                    if (link.ActivationAddress is null && selection.Empty && this._trailing)
                    {
                        link = LinkMarkupAt(part, at, true);
                    }

                    if (link.ActivationAddress is not null)
                    {
                        this.OpenLink(link);
                        return true;
                    }

                    if (FootnoteAt(part, position, false) is { } reference)
                    {
                        this.GoToFootnote(reference.Footnote);
                        return true;
                    }
                }

                if (part.IsSummary && !shift && !control && selection.Empty)
                {
                    var group = part.Disclosure!;
                    if (this.IsReadOnly)
                    {
                        this.Session.SetDisclosure(group, !group.Expanded);
                    }
                    else
                    {
                        var start = group.HtmlTag!.From;
                        this.Session.SetDisclosure(group, true);
                        var current = this.Session.Document.Disclosures.First(g => g.HtmlTag!.From == start);
                        var body = this.Session.Document.Parts[Math.Min(current.First + 1, current.Last)];
                        this.Session.Select(body.Start, body.Start);
                    }

                    return true;
                }

                if (!this.IsReadOnly)
                {
                    if (control)
                    {
                        this.ParagraphAfter(part);
                    }
                    else if (part.Kind == CanvasParagraphKind.Code)
                    {
                        this.Session.BreakText(shift);
                    }
                    else if (!shift && part.CaptionFor is { Cells.Count: > 0 } captioned)
                    {
                        var firstCell = captioned.Cells[0].FirstPart;
                        this.Session.Select(firstCell.Start, firstCell.Start);
                    }
                    else if (!shift
                             && part.Kind is (CanvasParagraphKind.Quote or CanvasParagraphKind.Alert)
                             && this.Session.ExitEmptyBlock(part))
                    {
                    }
                    else if (!shift
                             && part.Table?.Syntax is not null
                             && part.HtmlItem is not null
                             && this.Session.CanAuthor(MarkdownPipeCellBlocks.Features))
                    {
                        this.Session.BreakText(false);
                    }
                    else if (!shift && part.Table is { } table)
                    {
                        var below = table.CellAt(part.Row + part.RowSpan, part.Column)?.FirstPart;
                        if (below is null && table.ParentCell is { } parentCell)
                        {
                            var after = doc.Parts.IndexOf(table.LastPart) + 1;
                            if (after < doc.Parts.Count && doc.Parts[after].Cell == parentCell)
                            {
                                below = doc.Parts[after];
                            }
                            else if (this.Session.AddCellParagraph(parentCell))
                            {
                                return true;
                            }
                        }

                        if (below is null)
                        {
                            this.ParagraphAfter(part);
                        }
                        else
                        {
                            this.Session.Select(below.Start, below.Start);
                        }
                    }
                    else if (!shift && this.Session.ContinueList(part))
                    {
                    }
                    else if (!shift
                             && part.Table is null
                             && part.Kind is (CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading)
                             && at == part.End
                             && selection.Empty)
                    {
                        this.Session.SplitAfter(part, wholeBlock: part.Disclosure is null && part.IsHtml);
                    }
                    else
                    {
                        this.Session.BreakText(shift);
                    }
                }

                return true;
            case VirtualKey.Back:
            case VirtualKey.Delete:
                if (!this.IsReadOnly)
                {
                    this.Session.Delete(key == VirtualKey.Delete, control);
                }

                return true;
            case VirtualKey.Left:
            case VirtualKey.Right:
                var right = key == VirtualKey.Right;
                next = !shift && !selection.Empty ? right ? selection.End : selection.Start : this.Session.Step(at, right, control);
                this._trailing = right;
                break;
            case VirtualKey.Home:
            case VirtualKey.End:
                var end = key == VirtualKey.End;
                if (control)
                {
                    next = end ? doc.Text.Length : 0;
                }
                else if (!this.WrapCodeLines && part.Kind == CanvasParagraphKind.Code && part.Table is null)
                {
                    var index = Math.Clamp(at - part.Start, 0, part.Text.Length);
                    if (end)
                    {
                        var newline = part.Text.IndexOf('\n', index);
                        next = newline < 0 ? part.End : part.Start + newline;
                    }
                    else
                    {
                        next = part.Start + part.Text.AsSpan(0, index).LastIndexOf('\n') + 1;
                    }
                }
                else if (this._layout is { } homeLayout)
                {
                    var c = homeLayout.Caret(doc, at, this._trailing);
                    var b = homeLayout.Boxes.First(x => x.Part == part).Bounds;
                    next = homeLayout.Hit(new(end ? b.Right - .1 : b.Left + .1, c.Y + c.Height / 2)).Position;
                }

                break;
            case VirtualKey.Up:
            case VirtualKey.Down:
            case VirtualKey.PageUp:
            case VirtualKey.PageDown:
                if (this._layout is not { } layout)
                {
                    return false;
                }

                var caret = layout.Caret(doc, at, this._trailing);
                var codeOffset = layout.ScrolledCode(part)?.CodeOffset ?? 0;
                this._preferredX ??= caret.X + codeOffset;
                var preferredX = this._preferredX.Value - codeOffset;
                if (key is VirtualKey.PageUp or VirtualKey.PageDown)
                {
                    var distance = Math.Max(caret.Height, this._scroll.ViewportHeight - caret.Height);
                    var y = caret.Y + caret.Height / 2 + (key == VirtualKey.PageDown ? distance : -distance);
                    var page = layout.Hit(new(preferredX, Math.Clamp(y, 0, layout.Height)));
                    this._preferredX = preferredX + (layout.ScrolledCode(page.Part)?.CodeOffset ?? 0);
                    next = page.Position;
                    this._trailing = page.Trailing;
                    var offset = Math.Clamp(
                        this.ScrollOffset + (key == VirtualKey.PageDown ? distance : -distance), 0, this._scroll.ScrollableHeight);
                    if (this._viewerScrollHost is null || Math.Abs(offset - this.ScrollOffset) >= .5)
                    {
                        this.ChangeScrollOffset(offset);
                    }

                    break;
                }

                var down = key == VirtualKey.Down;
                if (layout.Vertical(doc, at, this._trailing, preferredX, down) is { } target)
                {
                    this._preferredX = preferredX + (layout.ScrolledCode(target.Part)?.CodeOffset ?? 0);
                    next = target.Position;
                    this._trailing = target.Trailing;
                }
                else if (down && !shift && !this.IsReadOnly && (part.Table is not null || part.Kind == CanvasParagraphKind.Code))
                {
                    this.ParagraphAfter(part);
                    return true;
                }

                break;
        }

        if (!this.Session.Select(shift ? selection.Anchor : next, next) && this._layout?.ScrolledCode(part) is not null)
        {
            this.Reveal(next);
        }

        return true;
    }

    private void ParagraphAfter(CanvasParagraph part)
    {
        if (this.IsReadOnly || !this.Session.Document.Parts.Contains(part))
        {
            return;
        }

        this.Session.SplitAfter(part, wholeBlock: true);
        this.FocusDocument();
    }

    internal bool CopySelection(bool cut = false)
    {
        this.FlushInput();
        var block = this.Session.SelectedBlock;
        var fragment
            = block?.Document == this.Session.Document
              && block.Selection == this.Session.Selection
              && block.Table?.Cells.FirstOrDefault() is { } cell
                ? MarkdownTableClipboard.Scope(block.Document, cell, TablePart.Table)
                : this.Session.Copy();
        return fragment is not null && this.WriteClipboard(fragment, cut);
    }

    private bool WriteClipboard(MarkdownClipboard fragment, bool cut = false)
    {
        var document = this.Session.Document;
        var selection = this.Session.Selection;
        var version = this._transferVersion;
        var ownerId = this.ResourceOwnerId;

        void CutIfCurrent()
        {
            if (cut
                && version == this._transferVersion
                && !this.IsReadOnly
                && this.Session.Document == document
                && this.Session.Selection == selection)
            {
                this.Session.Replace(string.Empty);
            }
        }

        fragment = fragment.ForTheme(this.ActualTheme);
        if (fragment.ImageAddress is not null && this.Configuration?.ResourceTransfer?.Contains(fragment.ImageAddress) != true)
        {
            CopyImage();
            return true;
        }

        try
        {
            var package = fragment.Package(
                this.DocumentUri, this.Document.ReadFeatures, this.Document.EmojiProvider, this.Configuration, ownerId);
            if (version != this._transferVersion || !MarkdownClipboard.Write(package))
            {
                return false;
            }
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            return false;
        }

        CutIfCurrent();
        return true;

        async void CopyImage()
        {
            try
            {
                var data = await fragment.PackageAsync(this.DocumentUri, this.Document.ReadFeatures, this.Configuration, ownerId: ownerId);
                if (version == this._transferVersion && MarkdownClipboard.Write(data))
                {
                    CutIfCurrent();
                }
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
            }
        }
    }

    internal async Task<bool> PasteAsync(DataPackageView? supplied, bool plainText = false)
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        this.InvalidateTransfers();
        var version = this._transferVersion;
        if (this._pasteNotice is not null)
        {
            this._pasteNotice.IsOpen = false;
        }

        var session = this.Session;
        var document = session.Document;
        var selection = session.Selection;
        var configuration = this.Configuration;
        var location = this.DocumentUri;
        var features = session.AuthoringFeatures;
        var ownerId = this.ResourceOwnerId;
        var policy = configuration?.ResourceTransfer;
        var options = configuration?.PasteOptions ?? MarkdownPasteOptions.All;
        var part = document.PartAt(selection.Start);
        var metadata = part.TableRoot?.IsFrontMatter == true
                       && !(selection.Start == 0 && selection.End == document.Text.Length && !selection.Empty);
        var math = session.IsInsideEquation(part);
        var rich = !plainText
                   && !math
                   && !metadata
                   && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source)
                   && !this.Formatting.ActiveFormats.HasFlag(MarkdownTextFormat.InlineCode);

        bool Current()
        {
            return version == this._transferVersion
                   && !this.IsReadOnly
                   && document == session.Document
                   && selection == session.Selection
                   && configuration == this.Configuration
                   && location == this.DocumentUri
                   && features == session.AuthoringFeatures
                   && options == (configuration?.PasteOptions ?? MarkdownPasteOptions.All);
        }

        try
        {
            var data = supplied ?? Clipboard.GetContent();
            if (rich && data.Contains(MarkdownClipboard.TransferFormat))
            {
                if (ownerId is not { } target || policy?.ImportAsync is not { } import)
                {
                    return false;
                }

                var handle = await MarkdownClipboard.ReadFormatAsync(data, MarkdownClipboard.TransferFormat);
                if (!Current() || string.IsNullOrWhiteSpace(handle) || handle.Length > 1024 || policy.Contains(handle))
                {
                    return false;
                }

                using var pending = new CancellationTokenSource();
                this._resourceImport = pending;
                try
                {
                    var imported = await import(new(target, handle), pending.Token);
                    if (Current()
                        && !string.IsNullOrEmpty(imported)
                        && policy.Accepts(target, this.Document.WithText(imported))
                        && Current())
                    {
                        this._resourceImport = null;
                        return session.Paste(imported, markdown: true);
                    }
                }
                finally
                {
                    if (this._resourceImport == pending)
                    {
                        this._resourceImport = null;
                    }
                }

                return false;
            }

            var content = await MarkdownPasteContent.ReadAsync(
                data, rich, part.Cell is not null && options.HasFlag(MarkdownPasteOptions.TableRanges));
            if (!Current())
            {
                return false;
            }

            Func<string, bool>? shouldLink = configuration?.ShouldLinkOnPaste is { } decide
                ? address => decide(MarkdownMedia.Request(address, location, configuration, recovery: this.Recovery, ownerId: ownerId))
                : null;
            if (content.Markdown is { } own)
            {
                if (policy?.Accepts(ownerId, this.Document.WithText(own)) != false && Current())
                {
                    return session.Paste(own, markdown: true, shouldLink: shouldLink);
                }

                return false;
            }

            if (rich && content.IsTabular)
            {
                if (part.Cell is not null && options.HasFlag(MarkdownPasteOptions.TableRanges))
                {
                    if (content.Grid() is { } grid && session.PasteGrid(grid, options.HasFlag(MarkdownPasteOptions.ExpandPipeTables)))
                    {
                        return true;
                    }

                    this.ShowRangePasteNotice();
                    return false;
                }

                if (part.Cell is null
                    && options.HasFlag(MarkdownPasteOptions.CreatePipeTables)
                    && (content.SpreadsheetFormat || content.Html?.Table is not null)
                    && content.Grid() is { } range
                    && (range.Columns > 1 || range.Rows.Count > 1)
                    && session.PasteNewTable(range))
                {
                    return true;
                }
            }

            if (rich && !content.IsTabular && (content.Html is null || content.Html.IsPicture))
            {
                var result = await this.TryImportImageAsync(data, null, this._trailing);
                if (result != ImageImportResult.Unsupported)
                {
                    return result == ImageImportResult.Inserted;
                }
            }

            if (!Current())
            {
                return false;
            }

            var text = content.PlainText;

            if (math)
            {
                var value = MarkdownCanvasSession.EquationPasteText(text ?? "");
                return value.Length > 0 && session.Paste(value, markdown: false, plainText: true);
            }

            if (rich && text is not null && !content.IsTabular && session.ShouldPasteMathText(part, text, content.Html))
            {
                return session.Paste(text.TrimEnd('\r', '\n'), markdown: false, plainText: true);
            }

            if (rich
                && options.HasFlag(MarkdownPasteOptions.BrowserFormatting)
                && content.Html is { } fragment
                && !content.IsTabular
                && !(part.IsHtml && !session.CanAuthor(MarkdownFeatures.Html)))
            {
                string markdown;
                try
                {
                    markdown = session.BrowserMarkup(fragment, configuration, ownerId);
                }
                catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
                {
                    if (!Current())
                    {
                        return false;
                    }

                    var recovered = text is not null && session.Replace(text, literalPaste: true);
                    this.Recovery.Report(
                        MarkdownFailureStage.Paste, "BrowserMarkup", recovered ? MarkdownRecovery.LiteralText : MarkdownRecovery.Rejected,
                        error);
                    return recovered;
                }

                if (!Current())
                {
                    return false;
                }

                if (markdown.Length > 0)
                {
                    if (!selection.Empty && text is not null && fragment.IsAddress(text))
                    {
                        return session.Paste(text, markdown: false, shouldLink: shouldLink);
                    }

                    return session.PasteBrowserMarkup(markdown, fragment.ContainsLink, text);
                }
            }

            return text is not null && session.Paste(text, markdown: false, plainText: plainText, shouldLink: shouldLink);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            if (Current())
            {
                this.Recovery.Report(MarkdownFailureStage.Paste, "Paste", MarkdownRecovery.Rejected, error);
            }

            return false;
        }
    }

    private void ShowRangePasteNotice()
    {
        if (this._pasteNotice is null)
        {
            this._pasteNotice = new InfoBar
            {
                Severity = InfoBarSeverity.Informational,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Message = WinUIResourceStrings.Get("RangePasteHelp"),
                IsClosable = true
            };
            this.DocumentSurface.Children.Add(this._pasteNotice);
        }

        this._pasteNotice.IsOpen = true;
    }

    private sealed partial class DocumentCanvas : Canvas
    {
        private InputSystemCursor? _cursor;

        internal void SetPointerCursor(InputSystemCursorShape? shape)
        {
            if (this._cursor?.CursorShape == shape)
            {
                return;
            }

            var previous = this._cursor;
            this._cursor = shape is { } value ? InputSystemCursor.Create(value) : null;
            this.ProtectedCursor = this._cursor;
            previous?.Dispose();
        }
    }
}
