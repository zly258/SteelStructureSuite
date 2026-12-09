using System;
using System.Collections.Generic;
using System.Linq;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>模型空间轴网源线段（仅使用平面 X/Y）。</summary>
    public struct AxisGridSourceLine
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
    }

    /// <summary>模型空间轴号文字源（平面位置 + 轴号文本）。</summary>
    public struct AxisGridSourceText
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; }
    }

    /// <summary>详图平面视图中裁剪后的轴网线段。</summary>
    public sealed class AxisGridDetailLine
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public bool IsVertical { get; set; }
        public string Text { get; set; } = string.Empty;

        public AxisGridDetailLine Clone()
        {
            return new AxisGridDetailLine
            {
                X1 = X1,
                Y1 = Y1,
                X2 = X2,
                Y2 = Y2,
                IsVertical = IsVertical,
                Text = Text
            };
        }
    }

    /// <summary>构件附近轴网在详图平面视图中的裁剪结果。</summary>
    public sealed class AxisGridDetailPlan
    {
        public List<AxisGridDetailLine> Lines { get; } = new List<AxisGridDetailLine>();
        public double MinX { get; private set; }
        public double MaxX { get; private set; }
        public double MinY { get; private set; }
        public double MaxY { get; private set; }
        public bool IsEmpty => Lines.Count == 0;

        public void RecalculateBounds()
        {
            if (Lines.Count == 0)
            {
                MinX = MaxX = MinY = MaxY = 0.0;
                return;
            }

            MinX = Lines.Min(l => Math.Min(l.X1, l.X2));
            MaxX = Lines.Max(l => Math.Max(l.X1, l.X2));
            MinY = Lines.Min(l => Math.Min(l.Y1, l.Y2));
            MaxY = Lines.Max(l => Math.Max(l.Y1, l.Y2));
        }
    }

    /// <summary>
    /// 详图轴网规划器：
    /// 1. 仅在轴网线段进入构件平面范围外扩 nearMargin 时判定“构件附近确实有轴网”；
    /// 2. 把附近轴线裁剪到构件范围外扩 pad 的窗口，避免轴线铺满整张图纸；
    /// 3. 按轴线位置匹配模型空间轴号文字，并判断竖/横轴线，供详图在端点绘制气泡。
    /// 纯计算、无 AutoCAD 依赖。
    /// </summary>
    public static class AxisGridDetailPlanner
    {
        public const double DefaultNearMargin = 6000.0;

        public static AxisGridDetailPlan Build(
            IList<AxisGridSourceLine> sourceLines,
            IList<AxisGridSourceText> sourceTexts,
            double minX, double maxX, double minY, double maxY,
            double pad,
            double nearMargin = DefaultNearMargin)
        {
            if (sourceLines == null || sourceLines.Count == 0) return null;
            pad = Math.Max(50.0, pad);
            nearMargin = Math.Max(0.0, nearMargin);

            var nearRect = new Rect2
            {
                MinX = minX - nearMargin,
                MaxX = maxX + nearMargin,
                MinY = minY - nearMargin,
                MaxY = maxY + nearMargin
            };
            var clipRect = new Rect2
            {
                MinX = minX - pad,
                MaxX = maxX + pad,
                MinY = minY - pad,
                MaxY = maxY + pad
            };

            var result = new AxisGridDetailPlan();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            double labelTolerance = Math.Max(120.0, pad * 0.25);

            foreach (AxisGridSourceLine src in sourceLines)
            {
                if (!SegmentIntersectsRect(src.X1, src.Y1, src.X2, src.Y2, nearRect))
                    continue;
                if (!ClipSegment(src.X1, src.Y1, src.X2, src.Y2, clipRect,
                        out double x1, out double y1, out double x2, out double y2))
                    continue;

                double len = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                if (len < 1.0) continue;

                bool vertical = Math.Abs(x2 - x1) <= Math.Abs(y2 - y1);
                string key = vertical
                    ? $"V|{Math.Round(x1)}|{Math.Round(Math.Min(y1, y2))}"
                    : $"H|{Math.Round(y1)}|{Math.Round(Math.Min(x1, x2))}";
                if (!seen.Add(key)) continue;

                var line = new AxisGridDetailLine
                {
                    X1 = x1,
                    Y1 = y1,
                    X2 = x2,
                    Y2 = y2,
                    IsVertical = vertical
                };
                line.Text = FindAxisText(line, sourceTexts, labelTolerance);
                result.Lines.Add(line);
            }

            if (result.Lines.Count == 0) return null;
            result.RecalculateBounds();
            return result;
        }

        private static string FindAxisText(
            AxisGridDetailLine line,
            IList<AxisGridSourceText> texts,
            double tolerance)
        {
            if (texts == null || texts.Count == 0) return string.Empty;

            AxisGridSourceText? best = null;
            double bestDistance = double.MaxValue;
            foreach (AxisGridSourceText text in texts)
            {
                if (string.IsNullOrWhiteSpace(text.Text) || text.Text.Trim().Length > 8) continue;

                double distance;
                if (line.IsVertical)
                {
                    if (Math.Abs(text.X - line.X1) > tolerance) continue;
                    distance = Math.Abs(text.Y - Math.Min(line.Y1, line.Y2));
                }
                else
                {
                    if (Math.Abs(text.Y - line.Y1) > tolerance) continue;
                    distance = Math.Abs(text.X - Math.Min(line.X1, line.X2));
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = text;
                }
            }

            return best.HasValue ? best.Value.Text.Trim() : string.Empty;
        }

        private struct Rect2
        {
            public double MinX, MaxX, MinY, MaxY;
        }

        private static bool SegmentIntersectsRect(double x1, double y1, double x2, double y2, Rect2 r)
        {
            return ClipSegment(x1, y1, x2, y2, r, out _, out _, out _, out _);
        }

        /// <summary>Liang-Barsky 线段裁剪：全部在矩形外返回 false。</summary>
        private static bool ClipSegment(
            double x1, double y1, double x2, double y2,
            Rect2 r,
            out double cx1, out double cy1, out double cx2, out double cy2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double t0 = 0.0, t1 = 1.0;

            if (!ClipTest(-dx, x1 - r.MinX, ref t0, ref t1) ||
                !ClipTest(dx, r.MaxX - x1, ref t0, ref t1) ||
                !ClipTest(-dy, y1 - r.MinY, ref t0, ref t1) ||
                !ClipTest(dy, r.MaxY - y1, ref t0, ref t1))
            {
                cx1 = cy1 = cx2 = cy2 = 0.0;
                return false;
            }

            cx1 = x1 + t0 * dx;
            cy1 = y1 + t0 * dy;
            cx2 = x1 + t1 * dx;
            cy2 = y1 + t1 * dy;
            return true;
        }

        private static bool ClipTest(double p, double q, ref double t0, ref double t1)
        {
            if (Math.Abs(p) < 1e-12)
                return q >= 0.0;

            double r = q / p;
            if (p < 0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }
    }
}
