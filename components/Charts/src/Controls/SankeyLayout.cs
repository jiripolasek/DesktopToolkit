// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed record SankeyLayout(Rect[] Nodes, SankeyRibbon[] Ribbons)
{
    public static SankeyLayout Create(
        SankeyChartData data,
        Rect bounds,
        double requestedWidth,
        double requestedSpacing,
        SankeyFeedbackLinkPlacement placement)
    {
        var layers = data.Layers;
        var span = bounds.Width / layers.Length;
        var width = Math.Clamp(double.IsFinite(requestedWidth) ? requestedWidth : 16, 0, span * 0.6);
        var mostNodes = layers.Max(layer => layer.Length);
        var spacing = Math.Clamp(double.IsFinite(requestedSpacing) ? requestedSpacing : 14, 0, bounds.Height / mostNodes / 2);
        var maximum = data.Edges.Max(edge => edge.Link.Value);

        double Weight(int index)
        {
            return Math.Max(data.IncomingTotals[index], data.OutgoingTotals[index]) / maximum;
        }

        var feedback = data.Edges.Any(edge => edge.IsFeedback) ? new SankeyFeedbackLayout(data, bounds, width, maximum, placement) : null;
        var scale = layers.Min(layer => feedback?.Scale(layer.Sum(Weight), (layer.Length - 1) * spacing)
                                        ?? (bounds.Height - (layer.Length - 1) * spacing) / layer.Sum(Weight));
        if (feedback is not null)
        {
            bounds = feedback.Arrange(data, bounds, width, Thickness);
        }

        var nodes = new Rect[data.Nodes.Count];

        for (var column = 0; column < layers.Length; column++)
        {
            var layer = layers[column];
            var x = feedback?.ColumnStarts[column] ?? bounds.Left + column * (bounds.Width - width) / (layers.Length - 1);
            var layerHeight = layer.Sum(Weight) * scale + (layer.Length - 1) * spacing;
            var y = bounds.Top + (bounds.Height - layerHeight) / 2;
            foreach (var index in layer)
            {
                var height = Weight(index) * scale;
                nodes[index] = new Rect(x, y, width, height);
                y += height + spacing;
            }
        }

        var sourceY = new double[data.Edges.Length];
        var targetY = new double[data.Edges.Length];
        PlaceLinks(sourceY, incoming: false);
        PlaceLinks(targetY, incoming: true);
        var ribbons = new SankeyRibbon[data.Edges.Length];
        for (var index = 0; index < ribbons.Length; index++)
        {
            var edge = data.Edges[index];
            var ribbon = new SankeyRibbon(
                nodes[edge.Source].Right, nodes[edge.Target].Left, sourceY[index], targetY[index], Thickness(index));
            if (edge.IsFeedback)
            {
                ribbon = ribbon with { Feedback = SankeyFeedbackPath.Create(ribbon, bounds, feedback!.Turns[index]) };
            }

            ribbons[index] = ribbon;
        }

        return new(nodes, ribbons);

        double Thickness(int index)
        {
            return data.Edges[index].Link.Value / maximum * scale;
        }

        void PlaceLinks(double[] positions, bool incoming)
        {
            var groups = Enumerable.Range(0, data.Edges.Length)
                .GroupBy(index => incoming ? data.Edges[index].Target : data.Edges[index].Source);
            foreach (var group in groups)
            {
                var rect = nodes[group.Key];
                var y = rect.Top + (rect.Height - group.Sum(Thickness)) / 2;

                double OtherTop(int index)
                {
                    return nodes[incoming ? data.Edges[index].Source : data.Edges[index].Target].Top;
                }

                var ordered = feedback is null
                    ? group.OrderBy(OtherTop)
                    : group.OrderBy(index => feedback.Turns[index].Order).ThenBy(OtherTop);

                foreach (var index in ordered)
                {
                    positions[index] = y;
                    y += Thickness(index);
                }
            }
        }
    }
}

internal readonly record struct SankeyRibbon(double SourceX, double TargetX, double SourceTop, double TargetTop, double Thickness)
{
    public SankeyFeedbackPath? Feedback { get; init; }

    public Rect Bounds => this.Feedback?.Bounds
                          ?? new Rect(
                              this.SourceX, Math.Min(this.SourceTop, this.TargetTop), this.TargetX - this.SourceX,
                              Math.Abs(this.SourceTop - this.TargetTop) + this.Thickness);

    public Point Anchor => this.Feedback?.Anchor
                           ?? new Point((this.SourceX + this.TargetX) / 2, (this.SourceTop + this.TargetTop + this.Thickness) / 2);

    public bool Contains(Point point)
    {
        if (this.Feedback is not null)
        {
            return this.Feedback.Contains(point);
        }

        var t = (point.X - this.SourceX) / (this.TargetX - this.SourceX);
        var top = this.SourceTop + (this.TargetTop - this.SourceTop) * t * t * (3 - 2 * t);
        return point.Y >= top && point.Y <= top + this.Thickness;
    }
}
