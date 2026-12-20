// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class SankeyFeedbackLayout
{
    private readonly int[] _columns;
    private readonly int[] _ordered;
    private readonly double _gap;
    private readonly double _radius;
    private readonly double _weight;
    private readonly double _height;
    private readonly double _maxScale;

    public double[] ColumnStarts { get; }

    public Turn[] Turns { get; }

    public SankeyFeedbackLayout(SankeyChartData data, Rect bounds, double width, double maximum, SankeyFeedbackLinkPlacement placement)
    {
        this.ColumnStarts = new double[data.Layers.Length];
        this.Turns = new Turn[data.Edges.Length];
        this._columns = new int[data.Nodes.Count];
        for (var column = 0; column < data.Layers.Length; column++)
        {
            foreach (var node in data.Layers[column])
            {
                this._columns[node] = column;
            }
        }

        // Short loops sit inside longer loops. Keep the original edge indices for selection.
        this._ordered = Enumerable.Range(0, data.Edges.Length).Where(i => data.Edges[i].IsFeedback)
            .OrderBy(i => this._columns[data.Edges[i].Source] - this._columns[data.Edges[i].Target]).ToArray();
        var above = 0d;
        var below = 0d;
        for (var i = 0; i < this._ordered.Length; i++)
        {
            var index = this._ordered[i];
            var weight = data.Edges[index].Link.Value / maximum;
            var top = placement == SankeyFeedbackLinkPlacement.Above
                || placement != SankeyFeedbackLinkPlacement.Below && above <= below;
            this.Turns[index] = new Turn(top ? i - this._ordered.Length : this._ordered.Length - i);
            if (top)
            {
                above += weight;
            }
            else
            {
                below += weight;
            }
        }

        // Each return needs one horizontal band and two vertical legs. Scale them with the nodes.
        var count = this._ordered.Length;
        var spare = bounds.Width - width * data.Layers.Length;
        var available = spare - Math.Min(spare / 2, 24 * (data.Layers.Length - 1));
        this._gap = Math.Min(6, Math.Min(bounds.Height / (4 * (count + 8)), available / (12 * count)));
        this._radius = this._gap * 2;
        this._weight = above + below;
        var sides = this.Turns.Any(t => t.Order < 0) && this.Turns.Any(t => t.Order > 0) ? 2 : 1;
        this._height = bounds.Height - count * this._gap - 2 * this._radius * sides;
        this._maxScale = (available / 2 - count * (this._gap + this._radius)) / this._weight;
    }

    public double Scale(double weight, double spacing) =>
        Math.Min(this._maxScale, (this._height - spacing) / (weight + this._weight));

    public Rect Arrange(SankeyChartData data, Rect bounds, double width, Func<int, double> thickness)
    {
        var before = new double[data.Layers.Length];
        var after = new double[data.Layers.Length];
        var top = 0d;
        var bottom = 0d;
        foreach (var index in this._ordered)
        {
            var edge = data.Edges[index];
            var source = this._columns[edge.Source];
            var target = this._columns[edge.Target];
            var size = thickness(index);
            var order = this.Turns[index].Order;
            ref var offset = ref (order < 0 ? ref top : ref bottom);
            var lane = Math.Max(offset, 2 * this._radius) + this._gap;
            var start = after[source] + this._gap + this._radius;
            var end = before[target] + this._gap + this._radius;
            this.Turns[index] = new Turn(order, start, end, lane, this._radius);
            offset = lane + size;
            after[source] = start + size;
            before[target] = end + size;
        }

        var area = new Rect(bounds.Left, bounds.Top + top, bounds.Width, bounds.Height - top - bottom);
        var remaining = bounds.Width - before.Sum() - after.Sum() - width * data.Layers.Length;
        var gap = remaining / Math.Max(1, data.Layers.Length - 1);
        var x = bounds.Left + (data.Layers.Length == 1 ? remaining / 2 : 0);
        for (var i = 0; i < data.Layers.Length; i++)
        {
            this.ColumnStarts[i] = x + before[i];
            x = this.ColumnStarts[i] + width + after[i] + gap;
        }

        return area;
    }

    internal readonly record struct Turn(int Order, double Start = 0, double End = 0, double Lane = 0, double Radius = 0);
}
