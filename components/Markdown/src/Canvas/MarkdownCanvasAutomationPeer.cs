// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Automation.Text;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new MarkdownCanvasAutomationPeer(this);
    }

    private void QueueImageAutomation(MarkdownImageSource? image = null)
    {
        if (FrameworkElementAutomationPeer.FromElement(this) is MarkdownCanvasAutomationPeer peer)
        {
            peer.QueueImageStatus(image);
        }
    }

    private void RaiseTextAutomation(bool text)
    {
        if (FrameworkElementAutomationPeer.FromElement(this) is not MarkdownCanvasAutomationPeer peer)
        {
            return;
        }

        if (text)
        {
            peer.DocumentChanged();
        }

        var kind = text ? AutomationEvents.TextPatternOnTextChanged : AutomationEvents.TextPatternOnTextSelectionChanged;
        if (AutomationPeer.ListenerExists(kind))
        {
            peer.RaiseAutomationEvent(kind);
        }
    }

    private sealed partial class DocumentInput : Microsoft.UI.Xaml.Controls.TextBox
    {
        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new DocumentInputPeer(this);
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            this.ContextFlyout = null;
            this.SelectionFlyout = null;
        }
    }

    private sealed partial class DocumentInputPeer(DocumentInput input) : TextBoxAutomationPeer(input)
    {
        internal MarkdownCanvasAutomationPeer? DocumentPeer { get; set; }

        protected override object GetPatternCore(PatternInterface pattern)
        {
            return pattern switch
            {
                PatternInterface.Text or PatternInterface.Text2 when this.DocumentPeer is { } document => document,
                PatternInterface.Value => null!,
                _ => base.GetPatternCore(pattern),
            };
        }
    }
}

internal sealed partial class MarkdownCanvasAutomationPeer(MarkdownEditor editor)
    : FrameworkElementAutomationPeer(editor), ITextProvider, ITextProvider2
{
    private readonly List<WeakReference<MarkdownCanvasTextRange>> _ranges = [];
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher = editor.DispatcherQueue;
    private string _observed = editor.Session.Document.Text;
    private List<Node>? _nodes;
    private Dictionary<MarkdownImageSource, List<Node>>? _imageNodes;
    private HashSet<MarkdownImageSource>? _pendingImageStatuses;

    internal MarkdownEditor Editor => editor;

    internal MarkdownCanvasDocument Document => editor.Session.Document;

    internal List<Node> Nodes
    {
        get
        {
            if (this._nodes is not null)
            {
                return this._nodes;
            }

            var nodes = new List<Node>();
            Dictionary<MarkdownImageSource, List<Node>>? imageNodes = null;
            var entries = new Dictionary<CanvasBlock, Node>();
            var fields = new Dictionary<CanvasDefinitionField, Node>();
            var tables = new Dictionary<CanvasTable, Node>();
            var cells = new Dictionary<CanvasTableCell, Node>();
            foreach (var p in this.Document.Parts)
            {
                Node? cell = null;
                Node? fieldNode = null;
                if (p.Definition is { } definition)
                {
                    if (!entries.TryGetValue(definition.Entry, out var entry))
                    {
                        var first = this.Document.Parts[definition.Entry.First];
                        entry = new(
                            this, null, first, first.Start, this.Document.Parts[definition.Entry.Last].End, AutomationControlType.Group,
                            first.Text.Length == 0 ? WinUIResourceStrings.Get("DefinitionEntry") : first.Text);
                        nodes.Add(entry);
                        entries.Add(definition.Entry, entry);
                    }

                    if (!fields.TryGetValue(definition, out fieldNode))
                    {
                        var label = WinUIResourceStrings.Get(definition.Term ? "DefinitionTerm" : "DefinitionDescription");
                        fieldNode = new(
                            this, entry, p, p.Start, p.End, AutomationControlType.Text, p.Text.Length == 0 ? label : label + ", " + p.Text);
                        fields.Add(definition, fieldNode);
                        nodes.Add(fieldNode);
                    }

                    fieldNode.End = p.End;
                }

                if (p.Cell is { } owner)
                {
                    cell = CellNode(owner, fieldNode);
                }

                if (p.CaptionFor is { } caption)
                {
                    fieldNode = TableNode(caption, fieldNode);
                }

                if (p.Heading > 0)
                {
                    nodes.Add(
                        new(this, cell ?? fieldNode, p, p.Start, p.End, AutomationControlType.Text, p.AccessibleText, heading: p.Heading));
                }

                foreach (var group in p.Markup.Where(g => g.ActivationAddress is not null || g.Token is not null))
                {
                    nodes.Add(
                        new(
                            this, cell ?? fieldNode, p, p.Start + group.Start, p.Start + group.End,
                            group.ActivationAddress is null ? AutomationControlType.Text : AutomationControlType.Hyperlink,
                            p.LinkLabel(group), group));
                }

                foreach (var r in p.Runs)
                {
                    if ((r.Image ?? r.EmojiArtwork) is not { } image)
                    {
                        continue;
                    }

                    var node = new Node(
                        this, cell ?? fieldNode, p, p.Start + r.Start, p.Start + r.Start + r.Text.Length, AutomationControlType.Image,
                        image.Label.Length > 0 ? image.Label : WinUIResourceStrings.Get("Image"), image: image);
                    nodes.Add(node);
                    imageNodes ??= [];
                    if (!imageNodes.TryGetValue(image, out var occurrences))
                    {
                        imageNodes.Add(image, occurrences = []);
                    }

                    occurrences.Add(node);
                }
            }

            this._imageNodes = imageNodes;
            return this._nodes = nodes;

            Node TableNode(CanvasTable table, Node? enclosing)
            {
                if (tables.TryGetValue(table, out var found))
                {
                    return found;
                }

                var parent = table.ParentCell is { } owner ? CellNode(owner, enclosing) : enclosing;
                var p = table.FirstPart;
                var node = new Node(
                    this, parent, p, p.Start, table.LastPart.End, AutomationControlType.Table,
                    table.Caption is { Text.Length: > 0 } label ? label.Text : WinUIResourceStrings.Get("CanvasTable"));
                nodes.Add(node);
                tables.Add(table, node);
                return node;
            }

            Node CellNode(CanvasTableCell cell, Node? enclosing)
            {
                if (cells.TryGetValue(cell, out var found))
                {
                    return found;
                }

                var parent = TableNode(cell.Table, enclosing);
                var p = cell.FirstPart;
                var end = cell.LastPart.End;
                var label = cell.HeaderCell
                    ? WinUIResourceStrings.FormatDefault("HeaderCell", cell.Column + 1)
                    : WinUIResourceStrings.FormatDefault("BodyCell", cell.Row + 1, cell.Column + 1);
                var name = label + ", " + this.Document.Text[p.Start..end];
                var node = new Node(this, parent, p, p.Start, end, AutomationControlType.DataItem, name, tableCell: cell);
                nodes.Add(node);
                cells.Add(cell, node);
                return node;
            }
        }
    }

    public SupportedTextSelection SupportedTextSelection => SupportedTextSelection.Single;

    public ITextRangeProvider DocumentRange => this.OnUI(() => this.Range(0, this.Document.Text.Length));

    public ITextRangeProvider[] GetSelection()
    {
        return this.OnUI<ITextRangeProvider[]>(() => [this.Range(editor.Session.Selection.Start, editor.Session.Selection.End)]);
    }

    public ITextRangeProvider[] GetVisibleRanges()
    {
        return this.OnUI<ITextRangeProvider[]>(() =>
        {
            var visible = editor.Layout?.VisibleBoxes(editor.ScrollOffset, editor.ScrollOffset + editor.ViewportElement.ActualHeight)
                .ToArray();
            return visible is { Length: > 0 } ? [this.Range(visible[0].Part.Start, visible[^1].Part.End)] : [];
        });
    }

    public ITextRangeProvider RangeFromPoint(Point screenLocation)
    {
        return this.OnUI(() =>
        {
            var bounds = this.GetBoundingRectangle();
            var scale = editor.XamlRoot?.RasterizationScale ?? 1;
            var hit = editor.Layout?.Hit(
                          new(
                              (screenLocation.X - bounds.X) / scale,
                              (screenLocation.Y - bounds.Y) / scale
                              - editor.ViewportElement.TransformToVisual(editor).TransformPoint(default).Y
                              + editor.ScrollOffset)).Position
                      ?? 0;
            return this.Range(hit, hit);
        });
    }

    public ITextRangeProvider RangeFromChild(IRawElementProviderSimple childElement)
    {
        return this.OnUI(() => this.PeerFromProvider(childElement) is Node child && child.Root == this
            ? this.Range(child.Start, child.End)
            : throw new ArgumentException(nameof(childElement)));
    }

    public ITextRangeProvider GetCaretRange(out bool isActive)
    {
        var caret = this.OnUI(() => (Active: editor.Input.FocusState != FocusState.Unfocused,
            Range: this.Range(editor.Session.Selection.Active, editor.Session.Selection.Active)));
        isActive = caret.Active;
        return caret.Range;
    }

    public ITextRangeProvider RangeFromAnnotation(IRawElementProviderSimple annotationElement)
    {
        return null!;
    }

    internal T OnUI<T>(Func<T> read)
    {
        T Read()
        {
            try
            {
                editor.Recovery.Probe?.Invoke("Automation", null);
                return read();
            }
            catch (Exception error) when (error is not ArgumentException && MarkdownRecoveryLog.CanRecover(error))
            {
                editor.Recovery.Report(MarkdownFailureStage.Automation, "Automation", MarkdownRecovery.Skipped, error);
                throw Unavailable();
            }
        }

        if (this._dispatcher.HasThreadAccess)
        {
            return Read();
        }

        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (this._dispatcher.TryEnqueue(() =>
            {
                if (result.Task.IsCompleted)
                {
                    return;
                }

                try
                {
                    result.TrySetResult(Read());
                }
                catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
                {
                    result.TrySetException(error);
                }
            }))
        {
            try
            {
                return result.Task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            }
            catch (TimeoutException)
            {
                result.TrySetCanceled();
            }
        }

        throw Unavailable();

        static System.Runtime.InteropServices.COMException Unavailable()
        {
            return new("The document window is unavailable.", unchecked((int)0x80040201));
        }
    }

    internal void OnUI(Action change)
    {
        this.OnUI(() =>
        {
            change();
            return true;
        });
    }

    internal IRawElementProviderSimple Provider(AutomationPeer peer)
    {
        return this.ProviderFromPeer(peer);
    }

    protected override string GetClassNameCore()
    {
        return editor.IsViewerSurface ? nameof(MarkdownViewer) : nameof(MarkdownEditor);
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return editor.IsViewerSurface ? AutomationControlType.Document : AutomationControlType.Edit;
    }

    protected override string GetNameCore()
    {
        return this.OnUI(() => base.GetNameCore() is { Length: > 0 } name ? name : WinUIResourceStrings.Get("CanvasEditorName"));
    }

    protected override object GetPatternCore(PatternInterface patternInterface)
    {
        return patternInterface is PatternInterface.Text or PatternInterface.Text2
            ? this
            : this.OnUI(() => base.GetPatternCore(patternInterface));
    }

    protected override bool IsKeyboardFocusableCore()
    {
        return this.OnUI(() => editor.IsEnabled && editor.IsLoaded && editor.Visibility == Visibility.Visible);
    }

    protected override void SetFocusCore()
    {
        this.OnUI(() => editor.Input.Focus(FocusState.Programmatic));
    }

    protected override bool HasKeyboardFocusCore()
    {
        return this.OnUI(() => editor.Input.FocusState != FocusState.Unfocused);
    }

    protected override IList<AutomationPeer> GetChildrenCore()
    {
        return this.OnUI(this.ChildrenOnUI);
    }

    private IList<AutomationPeer> ChildrenOnUI()
    {
        var peers = this.Nodes.Where(n => n.ParentNode is null).Cast<AutomationPeer>().ToList();
        foreach (var control in editor.FindControls)
        {
            if (CreatePeerForElement(control) is { } findControl)
            {
                peers.Add(findControl);
            }
        }

        if (editor.Layout is { } layout)
        {
            foreach (var (preview, caption) in layout.ContainerCaptions)
            {
                if (preview.Owner.Document != this.Document)
                {
                    continue;
                }

                var part = this.Document.Parts[preview.Owner.First];
                peers.Add(
                    new Node(this, null, part, part.Start, part.Start, AutomationControlType.Text, caption.Part.Text, caption: preview));
            }
        }

        foreach (var element in editor.PreviewElements)
        {
            if (CreatePeerForElement(element) is { } preview)
            {
                peers.Add(preview);
            }
        }

        foreach (var header in editor.CodeHeaders)
        {
            if (header.LanguageButton.Visibility == Visibility.Visible)
            {
                if (CreatePeerForElement(header.LanguageButton) is { } button)
                {
                    peers.Add(button);
                }
            }
            else if (header.LanguageLabel.Text.Length > 0 && CreatePeerForElement(header.LanguageLabel) is { } label)
            {
                peers.Add(label);
            }

            if (header.CopyButton.Visibility == Visibility.Visible && CreatePeerForElement(header.CopyButton) is { } copy)
            {
                peers.Add(copy);
            }

            if (header.OverflowButton.Visibility == Visibility.Visible && CreatePeerForElement(header.OverflowButton) is { } more)
            {
                peers.Add(more);
            }
        }

        foreach (var bar in editor.CodeScrollBars)
        {
            if (bar.Visibility == Visibility.Visible && CreatePeerForElement(bar) is { } scroll)
            {
                peers.Add(scroll);
            }
        }

        foreach (var button in editor.AlertTypeButtons.Concat(editor.DisclosureButtons).Concat(editor.ImageRetryButtons))
        {
            if (CreatePeerForElement(button) is { } peer)
            {
                peers.Add(peer);
            }
        }

        if (editor.ImagePropertiesButton.Visibility == Visibility.Visible
            && CreatePeerForElement(editor.ImagePropertiesButton) is { } properties)
        {
            peers.Add(properties);
        }

        foreach (var handle in editor.Handles.Concat(editor.InsertHandles).Concat(editor.ScopeCrumbs))
        {
            if (handle.Visibility == Visibility.Visible && CreatePeerForElement(handle) is { } peer)
            {
                peers.Add(peer);
            }
        }

        return peers;
    }

    internal MarkdownCanvasTextRange Range(int start, int end)
    {
        var range = new MarkdownCanvasTextRange(this, start, end);
        if (this._ranges.Count % 32 == 0)
        {
            this._ranges.RemoveAll(r => !r.TryGetTarget(out _));
        }

        this._ranges.Add(new(range));
        return range;
    }

    internal void DocumentChanged()
    {
        var value = this.Document.Text;
        if (this._ranges.Count > 0 && this._observed != value)
        {
            var from = this._observed.AsSpan().CommonPrefixLength(value);
            var suffix = 0;
            var limit = Math.Min(this._observed.Length, value.Length) - from;
            while (suffix < limit && this._observed[^(suffix + 1)] == value[^(suffix + 1)])
            {
                suffix++;
            }

            foreach (var weak in this._ranges)
            {
                if (weak.TryGetTarget(out var range))
                {
                    range.Rebase(from, this._observed.Length - suffix, value.Length - suffix);
                }
            }

            this._ranges.RemoveAll(r => !r.TryGetTarget(out _));
        }

        this._observed = value;
        this._nodes = null;
        this._imageNodes = null;
        this._pendingImageStatuses?.Clear();
    }

    internal void QueueImageStatus(MarkdownImageSource? image)
    {
        if (this._imageNodes is not { } nodes || image is not null && !nodes.ContainsKey(image))
        {
            return;
        }

        // Coalesce demand and load changes outside the draw callback.
        if (this._pendingImageStatuses is null && !this._dispatcher.TryEnqueue(this.RefreshImageStatuses))
        {
            return;
        }

        this._pendingImageStatuses ??= [];
        if (image is null)
        {
            this._pendingImageStatuses.UnionWith(nodes.Keys);
        }
        else
        {
            this._pendingImageStatuses.Add(image);
        }
    }

    private void RefreshImageStatuses()
    {
        var pending = this._pendingImageStatuses!;
        this._pendingImageStatuses = null;
        var notify = editor.IsLoaded && ListenerExists(AutomationEvents.PropertyChanged);
        foreach (var image in pending)
        {
            if (this._imageNodes?.TryGetValue(image, out var nodes) == true)
            {
                var status = editor.ImageItemStatus(image);
                foreach (var node in nodes)
                {
                    node.UpdateImageStatus(status, notify);
                }
            }
        }
    }

    internal Rect Screen(Rect r)
    {
        var bounds = this.GetBoundingRectangle();
        var scale = editor.XamlRoot?.RasterizationScale ?? 1;
        return new(
            bounds.X + r.X * scale,
            bounds.Y + (editor.ViewportElement.TransformToVisual(editor).TransformPoint(default).Y + r.Y - editor.ScrollOffset) * scale,
            r.Width * scale, r.Height * scale);
    }

    internal IEnumerable<Rect> VisibleRects(int from, int to)
    {
        if (editor.Layout is not { } layout)
        {
            yield break;
        }

        var top = editor.ScrollOffset;
        var bottom = top + editor.ViewportElement.ActualHeight;
        var part = this.Document.PartAt(from);
        var regions = to == from + 1 && layout.ImageBounds(part, from - part.Start) is { } picture ? new[] { picture } :
            from == to ? new[] { layout.VisibleCaret(this.Document, from) } : layout.Rectangles(from, to, top, bottom);
        foreach (var r in regions)
        {
            var y = Math.Max(top, r.Top);
            var h = Math.Min(bottom, r.Bottom) - y;
            if (h > 0)
            {
                yield return this.Screen(new(r.X, y, r.Width, h));
            }
        }
    }

    internal sealed partial class Node(
        MarkdownCanvasAutomationPeer root,
        Node? parent,
        CanvasParagraph part,
        int start,
        int end,
        AutomationControlType kind,
        string name,
        CanvasMarkup? link = null,
        MarkdownImageSource? image = null,
        CanvasTableCell? tableCell = null,
        int heading = 0,
        CanvasBlockPreview? caption = null) : AutomationPeer, ITextChildProvider, IGridProvider, IGridItemProvider, IInvokeProvider
    {
        internal MarkdownCanvasAutomationPeer Root => root;

        internal Node? ParentNode => parent;

        internal int Start => start;

        internal int End { get; set; } = end;

        internal AutomationControlType Kind => kind;

        internal string LastImageStatus { get; private set; } = image is null ? string.Empty : root.Editor.ImageItemStatus(image);

        internal void UpdateImageStatus(string status, bool notify)
        {
            var previous = this.LastImageStatus;
            this.LastImageStatus = status;
            if (notify && previous != status)
            {
                this.RaisePropertyChangedEvent(AutomationElementIdentifiers.ItemStatusProperty, previous, status);
            }
        }

        private bool Current => root.Document.Parts.Contains(part);

        private IEnumerable<Node> GridCells => root.Nodes.Where(n => n.ParentNode == this && n.Kind == AutomationControlType.DataItem);

        public int Row => tableCell?.Row ?? part.Row;

        public int Column => tableCell?.Column ?? part.Column;

        public int RowSpan => tableCell?.RowSpan ?? part.RowSpan;

        public int ColumnSpan => tableCell?.ColumnSpan ?? part.ColumnSpan;

        public IRawElementProviderSimple ContainingGrid => root.OnUI(() => root.Provider(parent!));

        public int RowCount => root.OnUI(() => this.GridCells.Select(n => n.Row + n.RowSpan).DefaultIfEmpty().Max());

        public int ColumnCount => root.OnUI(() => this.GridCells.Select(n => n.Column + n.ColumnSpan).DefaultIfEmpty().Max());

        public IRawElementProviderSimple GetItem(int row, int column)
        {
            return root.OnUI(() => root.Provider(
                this.GridCells.First(n =>
                    row >= n.Row && row < n.Row + n.RowSpan && column >= n.Column && column < n.Column + n.ColumnSpan)));
        }

        public void Invoke()
        {
            if (link is { ActivationAddress: not null } mark)
            {
                root._dispatcher.TryEnqueue(() =>
                {
                    if (this.Current)
                    {
                        root.Editor.OpenLink(mark);
                    }
                });
            }
        }

        public ITextRangeProvider TextRange => root.OnUI(() =>
            this.Current
                ? root.Range(start, this.End)
                : throw new System.Runtime.InteropServices.COMException(
                    "The document element is unavailable.", unchecked((int)0x80040201)));

        public IRawElementProviderSimple TextContainer => root.OnUI(() => root.Provider(root));

        protected override object GetPatternCore(PatternInterface patternInterface)
        {
            return patternInterface switch
            {
                PatternInterface.TextChild => this,
                PatternInterface.Invoke when kind == AutomationControlType.Hyperlink => this,
                PatternInterface.Grid when kind == AutomationControlType.Table => this,
                PatternInterface.GridItem when kind == AutomationControlType.DataItem => this,
                _ => null!,
            };
        }

        protected override string GetClassNameCore()
        {
            return kind.ToString();
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return kind;
        }

        protected override string GetNameCore()
        {
            return name;
        }

        protected override string GetHelpTextCore()
        {
            return root.OnUI(() => link?.Hint(root.Editor.Configuration, accessible: true) ?? string.Empty);
        }

        protected override AutomationHeadingLevel GetHeadingLevelCore()
        {
            return (AutomationHeadingLevel)heading;
        }

        protected override string GetItemStatusCore()
        {
            return root.OnUI(() => image is null ? string.Empty : root.Editor.ImageItemStatus(image));
        }

        protected override bool IsContentElementCore()
        {
            return true;
        }

        protected override bool IsControlElementCore()
        {
            return true;
        }

        protected override bool IsEnabledCore()
        {
            return root.OnUI(() => root.Editor.IsEnabled);
        }

        protected override bool IsKeyboardFocusableCore()
        {
            return false;
        }

        protected override IList<AutomationPeer> GetChildrenCore()
        {
            return root.OnUI(() => root.Nodes.Where(n => n.ParentNode == this).Cast<AutomationPeer>().ToList());
        }

        protected override Rect GetBoundingRectangleCore()
        {
            return root.OnUI(() =>
            {
                if (!this.Current)
                {
                    return default;
                }

                if (caption is not null)
                {
                    var box = root.Editor.Layout?.ContainerCaptions.Find(c => c.Preview == caption).Caption;
                    if (box is null)
                    {
                        return default;
                    }

                    var visible = box.Bounds;
                    visible.Intersect(
                        new Rect(visible.X, root.Editor.ScrollOffset, visible.Width, root.Editor.ViewportElement.ActualHeight));
                    return visible.IsEmpty ? default : root.Screen(visible);
                }

                var regions = root.VisibleRects(start, this.End).ToArray();
                if (regions.Length == 0)
                {
                    return default;
                }

                var r = regions[0];
                foreach (var next in regions.Skip(1))
                {
                    r.Union(next);
                }

                return r;
            });
        }

        protected override bool IsOffscreenCore()
        {
            return this.GetBoundingRectangleCore().Height <= 0;
        }
    }
}
