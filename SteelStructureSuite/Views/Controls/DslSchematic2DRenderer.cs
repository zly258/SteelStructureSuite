// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 通用二维单线 + 工程符号双视图渲染器（左：正立面 X-Z | 右：俯视平面 X-Y）。
    /// 与 Python 端 workbench/workbench/schematic_2d.py 对齐：
    /// 1. 粗实线外轮廓、红色点划线中心对称轴、细虚线内部隐藏特征、#2F6F9F 参数高亮；
    /// 2. 全部线段通过批量 StreamGeometry + Freeze() 压缩为 O(样式桶) 个 Path；
    /// 3. 包含地面填充、标高符号（▽）与基于贪心 AABB 避让的总尺寸标注。
    /// </summary>
    public sealed record Schematic2DHitTarget(
        string ParamKey,
        string Label,
        Rect LabelBounds,
        Point LineStart,
        Point LineEnd);

    internal static class DslSchematic2DRenderer
    {
        private static readonly Brush PrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush AxisBrush = Freeze(new SolidColorBrush(Color.FromRgb(210, 45, 45)));
        private static readonly Brush HiddenBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Color.FromRgb(47, 111, 159)));
        private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush PanelBorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush LabelBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(240, 255, 255, 255)));

        private static Brush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        private sealed class LabelPlacer
        {
            private readonly Rect _bounds;
            private readonly List<Rect> _placed = new List<Rect>();

            public LabelPlacer(Rect bounds)
            {
                _bounds = bounds;
            }

            public Rect Place(double cx, double cy, double w, double h)
            {
                var offsets = new List<Vector> { new Vector(0, 0) };
                for (int step = 1; step <= 6; step++)
                {
                    double dy = step * (h + 4);
                    double dx = step * 18;
                    offsets.Add(new Vector(0, -dy));
                    offsets.Add(new Vector(0, dy));
                    offsets.Add(new Vector(dx, 0));
                    offsets.Add(new Vector(-dx, 0));
                }

                foreach (var off in offsets)
                {
                    double x0 = Math.Max(_bounds.Left + 4, Math.Min(_bounds.Right - w - 4, cx + off.X - w * 0.5));
                    double y0 = Math.Max(_bounds.Top + 4, Math.Min(_bounds.Bottom - h - 4, cy + off.Y - h * 0.5));
                    var r = new Rect(x0, y0, w, h);
                    bool hit = false;
                    foreach (var p in _placed)
                    {
                        var inflated = new Rect(p.X - 3, p.Y - 3, p.Width + 6, p.Height + 6);
                        if (inflated.IntersectsWith(r))
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (!hit)
                    {
                        _placed.Add(r);
                        return r;
                    }
                }

                var fallback = new Rect(
                    Math.Max(_bounds.Left + 4, Math.Min(_bounds.Right - w - 4, cx - w * 0.5)),
                    Math.Max(_bounds.Top + 4, Math.Min(_bounds.Bottom - h - 4, cy - h * 0.5)),
                    w, h);
                _placed.Add(fallback);
                return fallback;
            }
        }

        public static void Render(
            List<UIElement> visuals,
            WireframeModel wireframe,
            double width,
            double height,
            ISet<string> highlightNodeIds,
            string title,
            string selectedParamLabel)
            => Render(visuals, wireframe, width, height, highlightNodeIds, title, selectedParamLabel, null);

        public static void Render(
            List<UIElement> visuals,
            WireframeModel wireframe,
            double width,
            double height,
            ISet<string> highlightNodeIds,
            string title,
            string selectedParamLabel,
            List<Schematic2DHitTarget>? hitTargets)
        {
            if (wireframe == null || wireframe.Segments == null || !wireframe.Bounds.IsValid) return;

            var b = wireframe.Bounds;
            double minX = b.Min.X, minY = b.Min.Y, minZ = b.Min.Z;
            double maxX = b.Max.X, maxY = b.Max.Y, maxZ = b.Max.Z;
            double gap = 10.0;
            double topY = string.IsNullOrWhiteSpace(title) ? 8.0 : 28.0;
            double bottomPad = 24.0;
            double panelW = Math.Max(80.0, (width - 16.0 - gap) * 0.5);
            double panelH = Math.Max(80.0, height - topY - bottomPad);

            if (!string.IsNullOrWhiteSpace(title))
            {
                var header = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(selectedParamLabel)
                        ? $"{title}（二维单线 + 符号）"
                        : $"{title}（高亮：{selectedParamLabel}）",
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = string.IsNullOrWhiteSpace(selectedParamLabel) ? PrimaryBrush : HighlightBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = Math.Max(80.0, width - 16.0)
                };
                Canvas.SetLeft(header, 8);
                Canvas.SetTop(header, 6);
                visuals.Add(header);
            }

            RenderPanel(visuals, wireframe, highlightNodeIds,
                new Rect(8, topY, panelW, panelH), "正立面 ELEVATION (X-Z)",
                minX, maxX, minZ, maxZ, isElevation: true, hitTargets: hitTargets);

            RenderPanel(visuals, wireframe, highlightNodeIds,
                new Rect(8 + panelW + gap, topY, panelW, panelH), "俯视平面 PLAN (X-Y)",
                minX, maxX, minY, maxY, isElevation: false, hitTargets: hitTargets);

            var legend = new TextBlock
            {
                Text = "实线:外轮廓  红点划:中心轴  虚线:隐藏/内特征  蓝线:高亮参数构件",
                FontSize = 9.5,
                Foreground = DimBrush
            };
            Canvas.SetLeft(legend, 10);
            Canvas.SetTop(legend, height - 18);
            visuals.Add(legend);
        }

        private static void RenderPanel(
            List<UIElement> visuals,
            WireframeModel wireframe,
            ISet<string> highlightNodeIds,
            Rect box,
            string label,
            double uMin, double uMax,
            double vMin, double vMax,
            bool isElevation, List<Schematic2DHitTarget>? hitTargets = null)
        {
            var frame = new Rectangle
            {
                Width = box.Width,
                Height = box.Height,
                Stroke = PanelBorderBrush,
                StrokeThickness = 1,
                Fill = Brushes.White,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(frame, box.Left);
            Canvas.SetTop(frame, box.Top);
            visuals.Add(frame);

            var titleTb = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryBrush,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(titleTb, box.Left + 8);
            Canvas.SetTop(titleTb, box.Top + 4);
            visuals.Add(titleTb);

            double padL = isElevation ? 52 : 34;
            double padR = 54;
            double padT = 30;
            double padB = 34;
            double su = Math.Max(1.0, uMax - uMin);
            double sv = Math.Max(1.0, vMax - vMin);
            double vw = Math.Max(20.0, box.Width - padL - padR);
            double vh = Math.Max(20.0, box.Height - padT - padB);
            double sc = Math.Min(vw / su, vh / sv);
            double ox = box.Left + padL + (vw - su * sc) * 0.5;
            double oy = box.Top + padT + (vh - sv * sc) * 0.5;

            Func<double, double, Point> toPx = (u, v) => new Point(ox + (u - uMin) * sc, oy + (vMax - v) * sc);

            // 批量 StreamGeometry 按样式桶收集
            var batches = new Dictionary<(Brush Stroke, double Thick, int DashMode), StreamGeometryContext>();
            var geos = new List<(Brush Stroke, double Thick, int DashMode, StreamGeometry Geo, StreamGeometryContext Ctx)>();

            Action<Point, Point, Brush, double, int> emit = (p1, p2, brush, thick, dashMode) =>
            {
                if ((p1 - p2).Length < 0.3) return;
                var key = (brush, thick, dashMode);
                if (!batches.TryGetValue(key, out var ctx))
                {
                    var g = new StreamGeometry();
                    ctx = g.Open();
                    batches[key] = ctx;
                    geos.Add((brush, thick, dashMode, g, ctx));
                }
                ctx.BeginFigure(p1, false, false);
                ctx.LineTo(p2, true, false);
            };

            try
            {
                // 中心对称轴（红点划线 dashMode = 2）
                double cu = 0.5 * (uMin + uMax);
                double cv = 0.5 * (vMin + vMax);
                var axA = toPx(cu, vMin);
                var axB = toPx(cu, vMax);
                emit(new Point(axA.X, axA.Y + 10), new Point(axB.X, axB.Y - 10), AxisBrush, 1.0, 2);
                if (!isElevation)
                {
                    var hyA = toPx(uMin, cv);
                    var hyB = toPx(uMax, cv);
                    emit(new Point(hyA.X - 10, hyA.Y), new Point(hyB.X + 10, hyB.Y), AxisBrush, 1.0, 2);
                }

                // 几何线段投影
                bool hasHi = highlightNodeIds != null && highlightNodeIds.Count > 0;
                foreach (var seg in wireframe.Segments)
                {
                    bool isHi = hasHi && seg.NodeId != null && highlightNodeIds.Contains(seg.NodeId);
                    Point p1 = isElevation ? toPx(seg.P0.X, seg.P0.Z) : toPx(seg.P0.X, seg.P0.Y);
                    Point p2 = isElevation ? toPx(seg.P1.X, seg.P1.Z) : toPx(seg.P1.X, seg.P1.Y);
                    bool isHidden = seg.NodeId != null &&
                        (seg.NodeId.IndexOf("INNER", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         seg.NodeId.IndexOf("STIFF_RING", StringComparison.OrdinalIgnoreCase) >= 0);

                    if (isHi)
                        emit(p1, p2, HighlightBrush, 2.0, 0);
                    else if (isHidden)
                        emit(p1, p2, HiddenBrush, 0.9, 1);
                    else
                        emit(p1, p2, hasHi ? HiddenBrush : PrimaryBrush, hasHi ? 0.9 : 1.4, 0);
                }

                // 地面填充线（立面视图）
                if (isElevation)
                {
                    var gl = toPx(uMin, vMin);
                    var gr = toPx(uMax, vMin);
                    emit(new Point(gl.X - 16, gl.Y), new Point(gr.X + 16, gl.Y), DimBrush, 1.6, 0);
                    for (double x = gl.X - 12; x < gr.X + 14; x += 8)
                        emit(new Point(x, gl.Y), new Point(x - 5, gl.Y + 6), HiddenBrush, 0.8, 0);
                }

                // 总尺寸链线
                var bl = toPx(uMin, vMin);
                var br = toPx(uMax, vMin);
                var tr = toPx(uMax, vMax);
                double yDim = bl.Y + 18;
                double xDim = br.X + 18;
                emit(bl, new Point(bl.X, yDim + 3), DimBrush, 0.8, 0);
                emit(br, new Point(br.X, yDim + 3), DimBrush, 0.8, 0);
                emit(new Point(bl.X, yDim), new Point(br.X, yDim), DimBrush, 1.0, 0);
                emit(br, new Point(xDim + 3, br.Y), DimBrush, 0.8, 0);
                emit(tr, new Point(xDim + 3, tr.Y), DimBrush, 0.8, 0);
                emit(new Point(xDim, br.Y), new Point(xDim, tr.Y), DimBrush, 1.0, 0);
            }
            finally
            {
                foreach (var item in geos)
                {
                    item.Ctx.Close();
                    item.Geo.Freeze();
                }
            }

            foreach (var item in geos)
            {
                var path = new Path
                {
                    Data = item.Geo,
                    Stroke = item.Stroke,
                    StrokeThickness = item.Thick,
                    StrokeStartLineCap = PenLineCap.Flat,
                    StrokeEndLineCap = PenLineCap.Flat,
                    IsHitTestVisible = false
                };
                if (item.DashMode == 1)
                    path.StrokeDashArray = new DoubleCollection { 4, 3 };
                else if (item.DashMode == 2)
                    path.StrokeDashArray = new DoubleCollection { 8, 3, 1.5, 3 };
                visuals.Add(path);
            }

            // AABB 避让文字标注
            var placer = new LabelPlacer(new Rect(box.Left + 2, box.Top + 18, box.Width - 4, box.Height - 20));
            var rH = AddLabel(visuals, placer, (ox + ox + su * sc) * 0.5, oy + sv * sc + 18, $"{su:0} mm", DimBrush);
            var rV = AddLabel(visuals, placer, ox + su * sc + 28, (oy + oy + sv * sc) * 0.5, $"{sv:0} mm", DimBrush);
            if (hitTargets != null)
            {
                // 优先使用配方标注中匹配轴向的真实参数名，无配方时回退到 Span/Height/Length/Width。
                string keyH = ResolveAxisParamKey(wireframe, isElevation ? "X" : "X", isElevation ? "Span" : "Length");
                string keyV = ResolveAxisParamKey(wireframe, isElevation ? "Z" : "Y", isElevation ? "Height" : "Width");
                hitTargets.Add(new Schematic2DHitTarget(keyH, $"{su:0} mm", rH, new Point(ox, oy + sv * sc + 12), new Point(ox + su * sc, oy + sv * sc + 12)));
                hitTargets.Add(new Schematic2DHitTarget(keyV, $"{sv:0} mm", rV, new Point(ox + su * sc + 12, oy), new Point(ox + su * sc + 12, oy + sv * sc)));
            }
            if (isElevation)
            {
                AddLabel(visuals, placer, ox - 24, oy + sv * sc - 8, FormatElevation(vMin), DimBrush);
                AddLabel(visuals, placer, ox - 24, oy - 8, FormatElevation(vMax), DimBrush);
            }
        }

        private static string FormatElevation(double mm)
        {
            double m = mm / 1000.0;
            if (Math.Abs(mm) < 0.5) return "±0.00";
            return m > 0 ? $"+{m:0.00}" : $"{m:0.00}";
        }

        private static string ResolveAxisParamKey(WireframeModel wireframe, string axisHint, string fallbackKey)
        {
            if (wireframe?.Callouts != null)
            {
                foreach (var c in wireframe.Callouts)
                {
                    if (c == null || string.IsNullOrWhiteSpace(c.ParameterName)) continue;
                    if (string.Equals(c.Axis, axisHint, StringComparison.OrdinalIgnoreCase))
                        return c.ParameterName;
                }
            }
            if (wireframe?.ParameterBindings != null && wireframe.ParameterBindings.Count > 0)
            {
                if (wireframe.ParameterBindings.ContainsKey(fallbackKey))
                    return fallbackKey;
                foreach (var key in wireframe.ParameterBindings.Keys)
                {
                    if (string.Equals(axisHint, "X", StringComparison.OrdinalIgnoreCase) &&
                        (key.IndexOf("Span", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Width", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Diameter", StringComparison.OrdinalIgnoreCase) >= 0))
                        return key;
                    if (string.Equals(axisHint, "Y", StringComparison.OrdinalIgnoreCase) &&
                        (key.IndexOf("Length", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Depth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Width", StringComparison.OrdinalIgnoreCase) >= 0))
                        return key;
                    if (string.Equals(axisHint, "Z", StringComparison.OrdinalIgnoreCase) &&
                        (key.IndexOf("Height", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Rise", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         key.IndexOf("Elevation", StringComparison.OrdinalIgnoreCase) >= 0))
                        return key;
                }
            }
            return fallbackKey;
        }

        private static Rect AddLabel(List<UIElement> visuals, LabelPlacer placer, double cx, double cy, string text, Brush fg)
        {
            var tb = new TextBlock { Text = text, FontSize = 9.5, Foreground = fg };
            var border = new Border { Background = LabelBgBrush, Padding = new Thickness(2, 0, 2, 0), Child = tb, IsHitTestVisible = false };
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var rect = placer.Place(cx, cy, border.DesiredSize.Width, border.DesiredSize.Height);
            Canvas.SetLeft(border, rect.Left);
            Canvas.SetTop(border, rect.Top);
            visuals.Add(border);
            return rect;
        }
    
        public static string? HitTest(IReadOnlyList<Schematic2DHitTarget> targets, Point point, double segmentTolerance = 6.0)
        {
            string? bestKey = null;
            double bestDist = double.MaxValue;
            foreach (var t in targets)
            {
                var expanded = new Rect(
                    t.LabelBounds.Left - 2,
                    t.LabelBounds.Top - 2,
                    t.LabelBounds.Width + 4,
                    t.LabelBounds.Height + 4);
                if (expanded.Contains(point))
                    return t.ParamKey;
                double d = PointToSegmentDistance(point, t.LineStart, t.LineEnd);
                if (d <= segmentTolerance && d < bestDist)
                {
                    bestDist = d;
                    bestKey = t.ParamKey;
                }
            }
            return bestKey;
        }

        private static double PointToSegmentDistance(Point p, Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double l2 = dx * dx + dy * dy;
            if (l2 <= 1e-12)
                return Math.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
            double u = Math.Max(0.0, Math.Min(1.0, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            double qx = a.X + u * dx, qy = a.Y + u * dy;
            return Math.Sqrt((p.X - qx) * (p.X - qx) + (p.Y - qy) * (p.Y - qy));
        }
}
}
