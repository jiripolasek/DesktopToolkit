// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class SankeyChartRenderer
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public static void Draw(SankeyChart owner, FlowChartPresenter presenter, Rect bounds)
    {
        if (owner.EffectiveData is not { Layers.Length: > 0 } data)
        {
            return;
        }

        var inNode = owner.NodeLabelPlacement == SankeyNodeLabelPlacement.InNode;
        var nodes = owner.NodeLabel ?? owner.DataLabel ?? (inNode ? new ChartLabel { Mode = ChartLabelMode.Label } : null);
        var links = owner.LinkLabel ?? owner.DataLabel;
        var mode = ChartLabel.AutomaticMode(nodes, ChartLabelMode.Label);
        var fontSize = nodes?.Size(owner) ?? owner.FontSize;
        var lines = mode == ChartLabelMode.LabelAndValue ? 2 : 1;
        var inside = mode != ChartLabelMode.None && owner.NodeLabelPlacement == SankeyNodeLabelPlacement.BetweenNodes;
        var reserveSides = (!inNode && !inside && mode != ChartLabelMode.None)
                           || !inNode && nodes is { Visible: true, Position: ChartLabelPosition.Left or ChartLabelPosition.Right };
        var labelWidth = reserveSides && bounds.Width >= 160 ? Math.Min(130, bounds.Width * 0.19) : 0;
        var gutter = labelWidth + 3;
        var layout = presenter.Layout(
            data, new Rect(gutter, 4, bounds.Width - 2 * gutter, bounds.Height - 8), owner.NodeWidth, owner.NodeSpacing,
            owner.FeedbackLinkPlacement);
        var fills = data.Nodes.Select((node, index) => presenter.Fill(index, node.Fill, node.Brush, key: node.Key)).ToArray();
        var modeForLinks = presenter.HighContrast ? SankeyLinkFillMode.Source : owner.LinkFillMode;
        var opacity = owner.EffectiveLinkOpacity;
        var endpoint = owner.LinkEndpointOpacity is >= 0 and <= 1 ? owner.LinkEndpointOpacity : 1;
        var selectedLinks = new HashSet<int>();
        var selectedNodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var point in ChartSelection.VisiblePoints(owner))
        {
            if (point.Context.Item is SankeyChartLink link && point.Index is int linkIndex)
            {
                selectedLinks.Add(linkIndex);
                selectedNodes.Add(link.SourceKey);
                selectedNodes.Add(link.TargetKey);
            }
            else if (point.Context.Item is SankeyChartNode node)
            {
                selectedNodes.Add(node.Key);
            }
        }

        var fade = !presenter.HighContrast && owner.LinkOpacityMode == SankeyLinkOpacityMode.FadeMiddle;
        var compose = layout.Ribbons.Length >= 64 && layout.Ribbons.All(ribbon => ribbon.Thickness > 0)
                      && !presenter.HighContrast && !fade && selectedNodes.Count == 0
                      && modeForLinks != SankeyLinkFillMode.Gradient && ChartPalette.GetAppearance(owner) is null
                      && ChartPalette.GetHollowWidth(owner, false) == 0 && ChartPalette.GetOutline(owner, false).Brush is null
                      && data.Nodes.All(node => node.Brush is null)
                      && data.Edges.All(edge => edge.Link.Brush is null && edge.Link.Fill is null && !edge.IsFeedback
                          && ChartSelection.Outline(owner, edge.Source, false) is null)
                      && fills.All(brush => brush is SolidColorBrush);
        var shapes = compose ? presenter.PrepareRibbons(layout.Ribbons.Length) : null;
        for (var index = 0; index < layout.Ribbons.Length; index++)
        {
            var ribbon = layout.Ribbons[index];
            if (ribbon.Thickness <= 0)
            {
                continue;
            }

            var edge = data.Edges[index];
            var point = presenter.LinkPoint(data, edge);
            var automatic = edge.Link.Fill is null && edge.Link.Brush is null;
            var fill = automatic
                ? SankeyLinkBrush.Resolve(modeForLinks, fills, layout, edge, ribbon)
                : presenter.Fill(edge.Source, edge.Link.Fill, edge.Link.Brush);
            var faded = fade ? SankeyLinkBrush.FadeMiddle(fill, opacity, endpoint) : null;
            if (ribbon.Feedback is not null)
            {
                if (automatic && modeForLinks == SankeyLinkFillMode.Gradient && !ReferenceEquals(fill, fills[edge.Source]))
                {
                    SankeyLinkBrush.AlignFeedback(fill, ribbon);
                }

                if (faded is not null)
                {
                    SankeyLinkBrush.AlignFeedback(faded, ribbon);
                }
            }

            var value = ChartInspectorPresenter.FormatValue(edge.Link.Value, owner.ValueFormat);
            var shape = shapes?[index];
            shape?.Update(ribbon, (SolidColorBrush)fill);
            presenter.AddMark(
                shape is null ? CreateRibbon(ribbon) : shape.Bounds, ribbon.Bounds, fill,
                new ChartInspectionItem(ribbon.Anchor, WinUIResourceStrings.FormatDefault("LabelValueFormat", point.Context.Label, value))
                    .WithSwatch(fill), point.Context, opacity, ribbon.Contains, edge.Source, faded, point,
                selectedNodes.Count == 0 ? null : selectedLinks.Contains(edge.Index),
                shape);
        }

        for (var layerIndex = 0; layerIndex < data.Layers.Length; layerIndex++)
        {
            var layer = data.Layers[layerIndex];
            foreach (var index in layer)
            {
                var rect = layout.Nodes[index];
                if (rect.Height <= 0)
                {
                    continue;
                }

                var node = data.Nodes[index];
                var incoming = data.IncomingTotals[index];
                var outgoing = data.OutgoingTotals[index];
                var value = Math.Max(incoming, outgoing);
                var middle = rect.Top + rect.Height / 2;
                var fill = fills[index];
                var rows = new List<ChartInspectionRow>
                {
                    new(
                        WinUIResourceStrings.FormatDefault(
                            "LabelValueFormat", node.Label, ChartInspectorPresenter.FormatValue(value, owner.ValueFormat)), fill),
                };
                if (incoming > 0 && outgoing > 0 && incoming != outgoing)
                {
                    rows.Add(
                        new(
                            WinUIResourceStrings.FormatDefault(
                                "SankeyInflowFormat", ChartInspectorPresenter.FormatValue(incoming, owner.ValueFormat))));
                    rows.Add(
                        new(
                            WinUIResourceStrings.FormatDefault(
                                "SankeyOutflowFormat", ChartInspectorPresenter.FormatValue(outgoing, owner.ValueFormat))));
                }

                var visual = shapes is null ? null : presenter.PrepareNode(rect);
                presenter.AddMark(
                    visual?.Data ?? new RectangleGeometry { Rect = rect }, rect, fill, new ChartInspectionItem(new Point(rect.Right, middle), rows),
                    new ChartContextValue(node.Label, value, node), series: index, point: presenter.NodePoint(data, index),
                    selected: selectedNodes.Count == 0 ? null : selectedNodes.Contains(node.Key), node: visual);
                if (nodes is { Visible: true } && (inNode || nodes.Position != ChartLabelPosition.Auto))
                {
                    presenter.AddDataLabel(
                        nodes, rect, bounds,
                        nodes.Format(node.Label, value, owner.ValueFormat, nodes.Formatter is null ? null : presenter.NodePoint(data, index)), fill,
                        inside: inNode);
                }
                else if ((inside || labelWidth > 0) && rect.Height >= fontSize * 1.4 * lines)
                {
                    var caption = nodes?.Format(
                                      node.Label, value, owner.ValueFormat, nodes.Formatter is null ? null : presenter.NodePoint(data, index))
                                  ?? node.Label;
                    if (inside && data.Layers.Length == 1)
                    {
                        presenter.AddLabel(
                            caption, rect.Right + 6, middle, bounds.Right - rect.Right - 12, TextAlignment.Left, fontSize, lines,
                            backdrop: true, availableHeight: rect.Height, options: nodes);
                    }
                    else if (inside)
                    {
                        // Facing captions share the gap so neither can run into the opposite node or label.
                        var last = data.Layers.Length - 1;
                        var right = layerIndex <= last / 2;
                        var neighbor = right ? layerIndex + 1 : layerIndex - 1;
                        var other = layout.Nodes[data.Layers[neighbor][0]];
                        var gap = right ? other.Left - rect.Right : rect.Left - other.Right;
                        var shared = right != (neighbor <= last / 2);
                        var width = (shared ? gap / 2 : gap) - 12;
                        presenter.AddLabel(
                            caption, right ? rect.Right + 6 : rect.Left - 6 - width, middle, width,
                            right ? TextAlignment.Left : TextAlignment.Right, fontSize, lines,
                            backdrop: nodes is null or { ContrastMode: ChartLabelContrastMode.Auto } || presenter.HighContrast,
                            availableHeight: rect.Height, options: nodes);
                    }
                    else if (layerIndex == 0)
                    {
                        presenter.AddLabel(
                            caption, 0, middle, Math.Min(labelWidth, rect.Left - 7), TextAlignment.Right, fontSize, lines, options: nodes);
                    }
                    else
                    {
                        var nextX = layerIndex + 1 < data.Layers.Length ? layout.Nodes[data.Layers[layerIndex + 1][0]].Left : bounds.Right;
                        presenter.AddLabel(
                            caption, Math.Max(rect.Right + 7, layerIndex == data.Layers.Length - 1 ? bounds.Right - labelWidth : 0), middle,
                            Math.Min(labelWidth, nextX - rect.Right - 10), TextAlignment.Left, fontSize, lines, options: nodes);
                    }
                }
            }
        }

        if (links is { Visible: true })
        {
            for (var index = 0; index < layout.Ribbons.Length; index++)
            {
                var ribbon = layout.Ribbons[index];
                if (ribbon.Thickness > 0)
                {
                    var edge = data.Edges[index];
                    var name = WinUIResourceStrings.FormatDefault(
                        "SankeyLinkFormat", data.Nodes[edge.Source].Label, data.Nodes[edge.Target].Label);
                    var anchor = ribbon.Anchor;
                    presenter.AddDataLabel(
                        links, new Rect(anchor.X, anchor.Y, 0, 0), bounds,
                        links.Format(
                            name, edge.Link.Value, owner.ValueFormat, links.Formatter is null ? null : presenter.LinkPoint(data, edge)), null);
                }
            }
        }
    }

    internal static PathGeometry CreateRibbon(SankeyRibbon ribbon)
    {
        if (ribbon.Feedback is { } path)
        {
            var outline = new PolyLineSegment();
            for (var i = 1; i < path.Points.Length; i++)
            {
                outline.Points.Add(path.Points[i]);
            }

            return new PathGeometry
            {
                Figures = { new PathFigure { StartPoint = path.Points[0], IsClosed = true, Segments = { outline } } },
            };
        }

        var third = (ribbon.TargetX - ribbon.SourceX) / 3;
        var firstX = ribbon.SourceX + third;
        var lastX = ribbon.TargetX - third;
        var sourceBottom = ribbon.SourceTop + ribbon.Thickness;
        var targetBottom = ribbon.TargetTop + ribbon.Thickness;
        return new PathGeometry
        {
            Figures =
            {
                new PathFigure
                {
                    StartPoint = new Point(ribbon.SourceX, ribbon.SourceTop),
                    IsClosed = true,
                    Segments =
                    {
                        new BezierSegment
                        {
                            Point1 = new Point(firstX, ribbon.SourceTop),
                            Point2 = new Point(lastX, ribbon.TargetTop),
                            Point3 = new Point(ribbon.TargetX, ribbon.TargetTop),
                        },
                        new LineSegment { Point = new Point(ribbon.TargetX, targetBottom) },
                        new BezierSegment
                        {
                            Point1 = new Point(lastX, targetBottom),
                            Point2 = new Point(firstX, sourceBottom),
                            Point3 = new Point(ribbon.SourceX, sourceBottom),
                        },
                    },
                },
            },
        };
    }
}
