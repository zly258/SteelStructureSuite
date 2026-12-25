using System;
using System.Collections.Generic;
using System.Globalization;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>2D 标注框包围盒（用于出图引出线/件号/尺寸标注防重叠求解，零 CAD 依赖）。</summary>
    public sealed class LabelBox2D
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool Fixed { get; set; }

        public double Right => X + Width;
        public double Top => Y + Height;

        public bool Overlaps(LabelBox2D other, double pad = 0.0)
        {
            if (other == null) return false;
            return X < other.Right + pad &&
                   Right + pad > other.X &&
                   Y < other.Top + pad &&
                   Top + pad > other.Y;
        }
    }

    /// <summary>总图深度标注辅助规格（标高符号、坡度与节点索引圈）。</summary>
    public sealed class ElevationAnnotationSpec
    {
        public double ElevationMm { get; set; }
        public string FormattedText { get; set; } = string.Empty;
        public double TriangleHeightMm { get; set; } = 3.0;
    }

    /// <summary>
    /// 零 CAD 依赖的 2D 出图防重叠排布求解器与总图标注格式器。
    /// </summary>
    public static class DrawingLabelLayoutSolver
    {
        /// <summary>
        /// 对一组可移动的标注包围盒执行确定性碰撞避让迭代，避免件号/引出线/标题文字相互重叠或覆盖视图保护区。
        /// 遇到上下边界阻塞时自动向空余一侧翻转，并在必要时使用固定框区间切分重排保证收敛。
        /// </summary>
        public static int Resolve2DLabelOverlaps(
            IList<LabelBox2D> boxes,
            double minGap,
            double minYBound = double.NegativeInfinity,
            double maxYBound = double.PositiveInfinity,
            int maxIterations = 24)
        {
            if (boxes == null || boxes.Count < 2) return 0;
            double gap = Math.Max(0.0, minGap);
            int totalShifts = 0;

            for (int iter = 0; iter < Math.Max(1, maxIterations); iter++)
            {
                bool movedAny = false;
                for (int i = 0; i < boxes.Count; i++)
                {
                    var a = boxes[i];
                    if (a == null) continue;
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        var b = boxes[j];
                        if (b == null) continue;
                        if (a.Fixed && b.Fixed) continue;
                        if (!a.Overlaps(b, gap)) continue;

                        double overlapY = Math.Min(a.Top, b.Top) - Math.Max(a.Y, b.Y) + gap;
                        double shift = Math.Max(overlapY, gap * 0.5);
                        if (a.Fixed)
                        {
                            double prevY = b.Y;
                            PlaceRelativeToFixed(b, a, gap, minYBound, maxYBound);
                            if (Math.Abs(b.Y - prevY) > 1e-6) { movedAny = true; totalShifts++; }
                        }
                        else if (b.Fixed)
                        {
                            double prevY = a.Y;
                            PlaceRelativeToFixed(a, b, gap, minYBound, maxYBound);
                            if (Math.Abs(a.Y - prevY) > 1e-6) { movedAny = true; totalShifts++; }
                        }
                        else
                        {
                            double prevA = a.Y, prevB = b.Y;
                            double half = shift * 0.5;
                            LabelBox2D lower = b.Y >= a.Y ? a : b;
                            LabelBox2D upper = ReferenceEquals(lower, a) ? b : a;
                            lower.Y -= half;
                            upper.Y += half;
                            ClampY(lower, minYBound, maxYBound);
                            ClampY(upper, minYBound, maxYBound);

                            // 若上/下框撞边界导致仍重叠，把剩余推挤量全额转嫁给未撞界的一侧
                            if (lower.Overlaps(upper, gap))
                            {
                                double rem = upper.Top >= lower.Top
                                    ? (lower.Top + gap - upper.Y)
                                    : (upper.Top + gap - lower.Y);
                                bool upperPinned = !double.IsInfinity(maxYBound) && upper.Top >= maxYBound - 1e-6;
                                bool lowerPinned = !double.IsInfinity(minYBound) && lower.Y <= minYBound + 1e-6;
                                if (upperPinned && !lowerPinned)
                                {
                                    lower.Y = upper.Y - gap - lower.Height;
                                    ClampY(lower, minYBound, maxYBound);
                                }
                                else if (lowerPinned && !upperPinned)
                                {
                                    upper.Y = lower.Top + gap;
                                    ClampY(upper, minYBound, maxYBound);
                                }
                                else if (rem > 1e-6)
                                {
                                    upper.Y += rem;
                                    ClampY(upper, minYBound, maxYBound);
                                }
                            }
                            if (Math.Abs(a.Y - prevA) > 1e-6 || Math.Abs(b.Y - prevB) > 1e-6)
                            {
                                movedAny = true;
                                totalShifts++;
                            }
                        }
                    }
                }
                if (!movedAny) break;
            }

            // 有界兜底：若双框成对迭代后仍残留重叠，则在固定框切分出的空闲 Y 区间内按原始顺序重排
            if (HasMovableOverlap(boxes, gap) && !double.IsInfinity(minYBound) && !double.IsInfinity(maxYBound))
            {
                totalShifts += PackMovableBoxesInBounds(boxes, gap, minYBound, maxYBound);
            }
            return totalShifts;
        }

        private static void PlaceRelativeToFixed(LabelBox2D movable, LabelBox2D fixedBox, double gap, double minYBound, double maxYBound)
        {
            double upY = fixedBox.Top + gap;
            double downY = fixedBox.Y - gap - movable.Height;
            bool canUp = double.IsInfinity(maxYBound) || upY + movable.Height <= maxYBound + 1e-6;
            bool canDown = double.IsInfinity(minYBound) || downY >= minYBound - 1e-6;

            if (movable.Y >= fixedBox.Y)
            {
                movable.Y = canUp ? upY : (canDown ? downY : upY);
            }
            else
            {
                movable.Y = canDown ? downY : (canUp ? upY : downY);
            }
            ClampY(movable, minYBound, maxYBound);
        }

        private static bool HasMovableOverlap(IList<LabelBox2D> boxes, double gap)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var a = boxes[i];
                if (a == null) continue;
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    var b = boxes[j];
                    if (b == null || (a.Fixed && b.Fixed)) continue;
                    if (a.Overlaps(b, gap - 1e-6)) return true;
                }
            }
            return false;
        }

        private static int PackMovableBoxesInBounds(IList<LabelBox2D> boxes, double gap, double minYBound, double maxYBound)
        {
            var movable = new List<LabelBox2D>();
            var fixedList = new List<LabelBox2D>();
            foreach (var b in boxes)
            {
                if (b == null) continue;
                if (b.Fixed) fixedList.Add(b);
                else movable.Add(b);
            }
            movable.Sort((a, b) => a.Y.CompareTo(b.Y));
            int shifts = 0;

            foreach (var m in movable)
            {
                var blockers = new List<Tuple<double, double>>();
                foreach (var f in fixedList)
                {
                    if (m.X < f.Right + gap && m.Right + gap > f.X)
                        blockers.Add(Tuple.Create(f.Y - gap, f.Top + gap));
                }
                foreach (var other in movable)
                {
                    if (ReferenceEquals(other, m)) break;
                    if (m.X < other.Right + gap && m.Right + gap > other.X)
                        blockers.Add(Tuple.Create(other.Y - gap, other.Top + gap));
                }
                blockers.Sort((p1, p2) => p1.Item1.CompareTo(p2.Item1));

                // 合并占用区间并求空闲区间 [freeStart, freeEnd]
                double cursor = minYBound;
                double bestY = m.Y;
                double bestDist = double.MaxValue;
                bool found = false;
                void ConsiderSlot(double s0, double s1)
                {
                    if (s1 - s0 + 1e-6 < m.Height) return;
                    double cand = Math.Max(s0, Math.Min(s1 - m.Height, m.Y));
                    double dist = Math.Abs(cand - m.Y);
                    if (!found || dist < bestDist)
                    {
                        found = true;
                        bestDist = dist;
                        bestY = cand;
                    }
                }
                foreach (var blk in blockers)
                {
                    if (blk.Item1 > cursor) ConsiderSlot(cursor, blk.Item1);
                    if (blk.Item2 > cursor) cursor = blk.Item2;
                }
                if (maxYBound > cursor) ConsiderSlot(cursor, maxYBound);

                if (found && Math.Abs(bestY - m.Y) > 1e-6)
                {
                    m.Y = bestY;
                    shifts++;
                }
            }
            return shifts;
        }

        private static void ClampY(LabelBox2D box, double minY, double maxY)
        {
            if (!double.IsInfinity(minY) && box.Y < minY) box.Y = minY;
            if (!double.IsInfinity(maxY) && box.Top > maxY) box.Y = Math.Max(minY, maxY - box.Height);
        }

        /// <summary>生成国标标高标注文字（单位 m，如 ±0.000、+4.500、-0.300）。</summary>
        public static ElevationAnnotationSpec BuildElevationMarkerSpec(double elevationMm, double scale = 1.0)
        {
            double meters = elevationMm * 0.001;
            string text;
            if (Math.Abs(meters) < 0.0005) text = "±0.000";
            else if (meters > 0.0) text = "+" + meters.ToString("0.000", CultureInfo.InvariantCulture);
            else text = meters.ToString("0.000", CultureInfo.InvariantCulture);

            return new ElevationAnnotationSpec
            {
                ElevationMm = elevationMm,
                FormattedText = text,
                TriangleHeightMm = 3.0 * Math.Max(1.0, scale)
            };
        }

        /// <summary>格式化坡度标注（如 5.0% 或 1:20）。</summary>
        public static string FormatSlopeRatio(double riseMm, double runMm, bool asPercent = true)
        {
            if (Math.Abs(runMm) < 1e-6) return asPercent ? "0.0%" : "0";
            double ratio = Math.Abs(riseMm / runMm);
            if (asPercent) return (ratio * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            double inv = ratio > 1e-6 ? 1.0 / ratio : 0.0;
            return $"1:{inv.ToString("0.#", CultureInfo.InvariantCulture)}";
        }
    }
}
