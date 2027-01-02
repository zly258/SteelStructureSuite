using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Services.Drawing
{
    public static class SteelHlrDrawingService
    {
        [ThreadStatic]
        private static double _activeSheetScale;

        private static double ResolveUniformLinetypeScale(double explicitScale = 0)
        {
            if (explicitScale > 0.1) return explicitScale;
            double s = _activeSheetScale > 0.1 ? _activeSheetScale : 20.0;
            // 配合 acadiso.lin 按出图比例统一节距，避免短线段与长线段虚线/点划线疏密不一致
            return Math.Max(0.5, 0.5 * s);
        }

        private static string LayerVisible => UserSettings.GetCadDisplaySettings().LayerVisible;
        private static string LayerHidden => UserSettings.GetCadDisplaySettings().LayerHidden;
        private static string LayerAxis => UserSettings.GetCadDisplaySettings().LayerAxis;
        private static string LayerDim => UserSettings.GetCadDisplaySettings().LayerDim;
        internal static string LayerFrame => UserSettings.GetCadDisplaySettings().LayerFrame;
        private static string TextStyleName => UserSettings.GetCadDisplaySettings().TextStyleName;
        private static string DimStyleName => UserSettings.GetCadDisplaySettings().DimStyleName;

        private class ProjectedPart2D
        {
            public SteelStructureBuilder.SolidMemberPart SourcePart;
            public string RoleName;
            public string SectionName;
            public int PartNo;
            public bool IsPlate;
            public double MinX;
            public double MaxX;
            public double MinY;
            public double MaxY;
            public double MinDepth;
            public double MaxDepth;
            public bool ThinPlate;
            public List<Point2d> Hull = new List<Point2d>();
        }

        private class IsoPart2D
        {
            public SteelStructureBuilder.SolidMemberPart SourcePart;
            public int PartNo;
            public List<Point2d> Hull;
            public Point2d Anchor2D;
            public bool NearEndExposed;
            public double MinX;
            public double MaxX;
            public double MinY;
            public double MaxY;
            public double Depth;
        }

        private class ViewBounds
        {
            public double MinX;
            public double MaxX;
            public double MinY;
            public double MaxY;
            public double Width => Math.Max(1.0, MaxX - MinX);
            public double Height => Math.Max(1.0, MaxY - MinY);
        }

        private static readonly double[] StandardScales =
        {
            1, 2, 5, 10, 15, 20, 25, 30, 40, 50, 60, 75, 80, 100, 125, 150, 200, 250, 300, 400, 500
        };

        private struct SheetLayoutMetrics
        {
            public double TextH;
            public double DimGapStep;
            public double Margin;
            public double ZoneGap;
            public double DimPad;
            public double BelowOrtho;
            public double OrthoColGap;
            public double LeaderSideReserve;
            public double IsoFloorReserve;
            public double IsoCeilReserve;
            public double OrthoLeaderRightReserve;
            public double OrthoLeaderTopReserve;
            public double TitleW;
            public double TitleH;
            public double BomRowH;
            public double BomHeaderH;
            public double BomH;

            public static SheetLayoutMetrics Create(double scale, bool hasIso, bool hasBom, int billCount)
            {
                double baseTextH = UserSettings.GetCadDisplaySettings().BaseTextHeightMm;
                double textH = baseTextH * scale;
                // 国标尺寸线间距 7~10mm（2.45 * 3.5 = 8.575mm），紧凑清晰不空旷
                double dimGapStep = 2.45 * textH;
                double margin = 7.0 * scale;
                double zoneGap = 10.0 * scale;
                // 左侧三道尺寸最外层位于 2.90 * dimGapStep，加上字高留白共 3.05 * dimGapStep + 0.8 * textH
                double dimPad = dimGapStep * 3.05 + 0.8 * textH;
                // 底部三道尺寸 + 视图标题行
                double belowOrtho = dimGapStep * 3.05 + 3.6 * textH;
                // 正立面与侧立面之间仅需清晰净距（侧立面自身已包含左侧 dimPad，避免重复叠加）
                double orthoColGap = zoneGap;
                // 轴测图单段短引线 + 圆圈件号安全留白
                double leaderSideReserve = hasIso ? 5.2 * textH : 0.0;
                double isoFloorReserve = hasIso ? 4.6 * textH : 0.0;
                double isoCeilReserve = hasIso ? 3.0 * textH : 0.0;
                double orthoLeaderRightReserve = 4.8 * textH;
                double orthoLeaderTopReserve = 2.6 * textH;

                double titleW = 180.0 * scale;
                double titleH = 32.0 * scale;
                double bomRowH = textH * 2.05;
                double bomHeaderH = textH * 2.45;
                double bomH = hasBom ? bomHeaderH + (billCount + 2) * bomRowH : 0.0;

                return new SheetLayoutMetrics
                {
                    TextH = textH,
                    DimGapStep = dimGapStep,
                    Margin = margin,
                    ZoneGap = zoneGap,
                    DimPad = dimPad,
                    BelowOrtho = belowOrtho,
                    OrthoColGap = orthoColGap,
                    LeaderSideReserve = leaderSideReserve,
                    IsoFloorReserve = isoFloorReserve,
                    IsoCeilReserve = isoCeilReserve,
                    OrthoLeaderRightReserve = orthoLeaderRightReserve,
                    OrthoLeaderTopReserve = orthoLeaderTopReserve,
                    TitleW = titleW,
                    TitleH = titleH,
                    BomRowH = bomRowH,
                    BomHeaderH = bomHeaderH,
                    BomH = bomH
                };
            }
        }

        private class LeaderRequest
        {
            public Point3d AnchorPt;
            public string LabelText;
            public int Side; // 0 左列, 1 右列
        }

        /// <summary>
        /// 视图线段收集器：先收集一个视图的全部线段，统一处理后一次性落笔。
        /// 作用：
        /// 1. 合并共线重叠线段，消除同一位置反复叠线；
        /// 2. 按“前方构件轮廓”逐段判断遮挡，被挡住的段落直接画成虚线；
        /// 3. 去掉被可见线完全覆盖的重复隐藏线。
        /// </summary>
        private class LineBatch
        {
            private struct Seg
            {
                public Point2d A;
                public Point2d B;
                public bool Hidden;
            }

            private struct ArcItem
            {
                public Point2d Center;
                public double Radius;
                public double StartAngle;
                public double EndAngle;
                public bool IsFullCircle;
                public bool Hidden;
            }

            private readonly List<Seg> _segments = new List<Seg>();
            private readonly List<ArcItem> _arcs = new List<ArcItem>();

            /// <summary>当前构件的遮挡轮廓（由近到远，只包含严格位于其前方的构件）。</summary>
            public List<List<Point2d>> Occluders { get; } = new List<List<Point2d>>();

            // 2D 均匀空间哈希网格 + 预计算 AABB + O(1) 圆弧去重哈希桶（保持 public API 100% 兼容）
            private const double OccluderCellInv = 1.0 / 300.0;
            private const double ArcCellInv = 1.0 / 2.0;
            private int _indexedCount;
            private List<Point2d> _indexedFirst;
            private List<Point2d> _indexedLast;
            private readonly List<(double MinX, double MinY, double MaxX, double MaxY)> _occBounds = new List<(double, double, double, double)>();
            private readonly Dictionary<long, List<int>> _occGrid = new Dictionary<long, List<int>>(256);
            private readonly Dictionary<long, List<int>> _arcGrid = new Dictionary<long, List<int>>(256);

            private static long PackCellKey(int gx, int gy) => ((long)gx << 32) | (uint)gy;

            private void EnsureOccluderIndex()
            {
                int count = Occluders.Count;
                if (count == 0)
                {
                    if (_indexedCount != 0)
                    {
                        _indexedCount = 0;
                        _indexedFirst = null;
                        _indexedLast = null;
                        _occBounds.Clear();
                        _occGrid.Clear();
                    }
                    return;
                }

                List<Point2d> first = Occluders[0];
                List<Point2d> last = Occluders[count - 1];
                bool canIncrementalAppend =
                    _indexedCount > 0 &&
                    count >= _indexedCount &&
                    ReferenceEquals(_indexedFirst, first) &&
                    ReferenceEquals(_indexedLast, Occluders[_indexedCount - 1]);

                int startIdx;
                if (canIncrementalAppend)
                {
                    if (count == _indexedCount) return;
                    startIdx = _indexedCount;
                }
                else
                {
                    _occBounds.Clear();
                    _occGrid.Clear();
                    startIdx = 0;
                }

                for (int idx = startIdx; idx < count; idx++)
                {
                    List<Point2d> hull = Occluders[idx];
                    if (hull == null || hull.Count < 3)
                    {
                        _occBounds.Add((double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity));
                        continue;
                    }
                    double minX = double.MaxValue, minY = double.MaxValue;
                    double maxX = double.MinValue, maxY = double.MinValue;
                    for (int k = 0; k < hull.Count; k++)
                    {
                        Point2d p = hull[k];
                        if (p.X < minX) minX = p.X;
                        if (p.X > maxX) maxX = p.X;
                        if (p.Y < minY) minY = p.Y;
                        if (p.Y > maxY) maxY = p.Y;
                    }
                    _occBounds.Add((minX, minY, maxX, maxY));

                    int gx0 = (int)Math.Floor(minX * OccluderCellInv);
                    int gx1 = (int)Math.Floor(maxX * OccluderCellInv);
                    int gy0 = (int)Math.Floor(minY * OccluderCellInv);
                    int gy1 = (int)Math.Floor(maxY * OccluderCellInv);
                    for (int gx = gx0; gx <= gx1; gx++)
                    {
                        for (int gy = gy0; gy <= gy1; gy++)
                        {
                            long key = PackCellKey(gx, gy);
                            if (!_occGrid.TryGetValue(key, out List<int> bucket))
                            {
                                bucket = new List<int>(4);
                                _occGrid[key] = bucket;
                            }
                            bucket.Add(idx);
                        }
                    }
                }

                _indexedCount = count;
                _indexedFirst = first;
                _indexedLast = last;
            }

            private bool IsPointOccludedFast(Point2d pt)
            {
                int gx = (int)Math.Floor(pt.X * OccluderCellInv);
                int gy = (int)Math.Floor(pt.Y * OccluderCellInv);
                if (!_occGrid.TryGetValue(PackCellKey(gx, gy), out List<int> bucket))
                    return false;

                for (int i = 0; i < bucket.Count; i++)
                {
                    int idx = bucket[i];
                    var b = _occBounds[idx];
                    if (pt.X >= b.MinX && pt.X <= b.MaxX && pt.Y >= b.MinY && pt.Y <= b.MaxY &&
                        PointInPolygon(pt, Occluders[idx]))
                    {
                        return true;
                    }
                }
                return false;
            }

            public double ComputeHullCoveredRatioFast(IList<Point2d> hull)
            {
                if (hull == null || hull.Count < 3 || Occluders.Count == 0) return 0.0;
                EnsureOccluderIndex();
                int total = hull.Count * 2 + 1;
                int hit = 0;
                double cx = 0.0, cy = 0.0;
                for (int i = 0; i < hull.Count; i++)
                {
                    Point2d pt = hull[i];
                    cx += pt.X;
                    cy += pt.Y;
                    if (IsPointOccludedFast(pt)) hit++;
                }
                if (IsPointOccludedFast(new Point2d(cx / hull.Count, cy / hull.Count))) hit++;
                for (int i = 0; i < hull.Count; i++)
                {
                    Point2d a = hull[i];
                    Point2d b = hull[(i + 1) % hull.Count];
                    if (IsPointOccludedFast(new Point2d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5))) hit++;
                }
                return (double)hit / total;
            }

            public void Add(Point2d a, Point2d b)
            {
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                // 过滤极短毛刺碎线（C# 兜底去噪）
                if (len < 0.25) return;

                bool hidden = Occluders.Count > 0 && IsMostlyOccluded(a, b, len);
                _segments.Add(new Seg { A = a, B = b, Hidden = hidden });
            }

            public void AddPolyline(IList<Point2d> pts, bool closed)
            {
                if (pts == null || pts.Count < 2) return;
                for (int i = 0; i + 1 < pts.Count; i++)
                    Add(pts[i], pts[i + 1]);
                if (closed && pts.Count >= 3)
                    Add(pts[pts.Count - 1], pts[0]);
            }

            public void AddArc(Point2d center, double radius, double startAngle, double endAngle, bool isFullCircle)
            {
                if (radius < 0.15) return;
                bool hidden = Occluders.Count > 0 && IsArcMostlyOccluded(center, radius, startAngle, endAngle, isFullCircle);
                // O(1) 3x3 邻域空间哈希去重，消除多孔视图下 O(A²) 重复圆孔叠线扫描
                int gx = (int)Math.Floor(center.X * ArcCellInv);
                int gy = (int)Math.Floor(center.Y * ArcCellInv);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (!_arcGrid.TryGetValue(PackCellKey(gx + dx, gy + dy), out List<int> bucket)) continue;
                        for (int k = 0; k < bucket.Count; k++)
                        {
                            int idx = bucket[k];
                            var ex = _arcs[idx];
                            if (Math.Abs(ex.Center.X - center.X) <= 0.3 &&
                                Math.Abs(ex.Center.Y - center.Y) <= 0.3 &&
                                Math.Abs(ex.Radius - radius) <= 0.3 &&
                                ex.IsFullCircle == isFullCircle &&
                                (isFullCircle || (Math.Abs(ex.StartAngle - startAngle) <= 0.02 && Math.Abs(ex.EndAngle - endAngle) <= 0.02)))
                            {
                                if (ex.Hidden && !hidden)
                                {
                                    ex.Hidden = false;
                                    _arcs[idx] = ex;
                                }
                                return;
                            }
                        }
                    }
                }
                int newIdx = _arcs.Count;
                _arcs.Add(new ArcItem
                {
                    Center = center,
                    Radius = radius,
                    StartAngle = startAngle,
                    EndAngle = endAngle,
                    IsFullCircle = isFullCircle,
                    Hidden = hidden
                });
                long cellKey = PackCellKey(gx, gy);
                if (!_arcGrid.TryGetValue(cellKey, out List<int> homeBucket))
                {
                    homeBucket = new List<int>(4);
                    _arcGrid[cellKey] = homeBucket;
                }
                homeBucket.Add(newIdx);
            }

            private bool IsArcMostlyOccluded(Point2d center, double radius, double startAngle, double endAngle, bool isFullCircle)
            {
                double sweep = isFullCircle ? Math.PI * 2.0 : NormalizePosAngle(endAngle - startAngle);
                if (sweep < 1e-4) return false;
                EnsureOccluderIndex();
                int samples = 12;
                int threshold = (int)Math.Ceiling(samples * 0.6);
                int hits = 0;
                for (int i = 0; i < samples; i++)
                {
                    double a = startAngle + sweep * (i + 0.5) / samples;
                    var pt = new Point2d(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a));
                    if (IsPointOccludedFast(pt) && ++hits >= threshold) return true;
                    if (hits + (samples - 1 - i) < threshold) return false;
                }
                return hits >= threshold;
            }

            private bool IsMostlyOccluded(Point2d a, Point2d b, double len)
            {
                EnsureOccluderIndex();
                int samples = Math.Max(4, Math.Min(24, (int)(len / 40.0) + 1));
                int threshold = (int)Math.Ceiling(samples * 0.6);
                int hits = 0;
                for (int i = 0; i < samples; i++)
                {
                    double t = (i + 0.5) / samples;
                    var pt = new Point2d(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                    if (IsPointOccludedFast(pt) && ++hits >= threshold) return true;
                    if (hits + (samples - 1 - i) < threshold) return false;
                }
                return hits >= threshold;
            }

            /// <summary>合并共线重叠线段并输出原生圆弧/整圆后落笔（兜底优化：放宽共线合并与短隐藏线去噪）。</summary>
            public void Emit(Transaction tr, BlockTableRecord ms, Point3d basePt, double textH, List<ObjectId> createdIds = null)
            {
                if (_segments.Count == 0 && _arcs.Count == 0) return;

                double tol = 0.25;
                List<Seg> visible = Merge(_segments.Where(s => !s.Hidden), tol);
                List<Seg> hidden = Merge(_segments.Where(s => s.Hidden), tol);
                hidden = RemoveCovered(hidden, visible, tol)
                    .Where(s => s.A.GetDistanceTo(s.B) >= 0.8)
                    .ToList();

                foreach (Seg seg in visible)
                    EmitSegment(tr, ms, basePt, seg, LayerVisible, createdIds);
                foreach (Seg seg in hidden)
                    EmitSegment(tr, ms, basePt, seg, LayerHidden, createdIds);

                foreach (ArcItem arc in _arcs)
                    EmitArcItem(tr, ms, basePt, arc, arc.Hidden ? LayerHidden : LayerVisible, createdIds);
            }

            private readonly struct LineKeyStruct : IEquatable<LineKeyStruct>
            {
                public readonly byte Kind; // 0=H, 1=V, 2=D
                public readonly long OffsetBin;
                public readonly int NxScaled;
                public readonly int NyScaled;

                public LineKeyStruct(byte kind, long offsetBin, int nxScaled = 0, int nyScaled = 0)
                {
                    Kind = kind;
                    OffsetBin = offsetBin;
                    NxScaled = nxScaled;
                    NyScaled = nyScaled;
                }

                public bool Equals(LineKeyStruct other) =>
                    Kind == other.Kind && OffsetBin == other.OffsetBin &&
                    NxScaled == other.NxScaled && NyScaled == other.NyScaled;

                public override bool Equals(object obj) => obj is LineKeyStruct other && Equals(other);

                public override int GetHashCode()
                {
                    unchecked
                    {
                        int h = Kind;
                        h = (h * 397) ^ OffsetBin.GetHashCode();
                        h = (h * 397) ^ NxScaled;
                        h = (h * 397) ^ NyScaled;
                        return h;
                    }
                }
            }

            private static List<Seg> Merge(IEnumerable<Seg> src, double tol)
            {
                var groups = new Dictionary<LineKeyStruct, List<(double T0, double T1, Seg Seg)>>();
                foreach (Seg seg in src)
                {
                    double t0, t1;
                    LineKeyStruct key = LineKey(seg.A, seg.B, tol, out t0, out t1);
                    if (!groups.TryGetValue(key, out List<(double T0, double T1, Seg Seg)> list))
                    {
                        list = new List<(double, double, Seg)>(4);
                        groups[key] = list;
                    }
                    list.Add((Math.Min(t0, t1), Math.Max(t0, t1), seg));
                }

                var result = new List<Seg>(groups.Count);
                foreach (var kv in groups)
                {
                    List<(double T0, double T1, Seg Seg)> list = kv.Value;
                    if (list.Count == 1)
                    {
                        result.Add(list[0].Seg);
                        continue;
                    }
                    list.Sort((x, y) => x.T0.CompareTo(y.T0));

                    Seg rep = list[0].Seg;
                    double start = list[0].T0;
                    double end = list[0].T1;
                    bool mergedAny = false;
                    for (int i = 1; i < list.Count; i++)
                    {
                        if (list[i].T0 <= end + tol)
                        {
                            end = Math.Max(end, list[i].T1);
                            mergedAny = true;
                            continue;
                        }
                        result.Add(mergedAny ? Rebuild(rep, start, end, kv.Key) : rep);
                        rep = list[i].Seg;
                        start = list[i].T0;
                        end = list[i].T1;
                        mergedAny = false;
                    }
                    result.Add(mergedAny ? Rebuild(rep, start, end, kv.Key) : rep);
                }
                return result;
            }

            private static Seg Rebuild(Seg source, double t0, double t1, LineKeyStruct key)
            {
                Point2d a, b;

                if (key.Kind == 0)
                {
                    double y = (source.A.Y + source.B.Y) * 0.5;
                    a = new Point2d(t0, y);
                    b = new Point2d(t1, y);
                }
                else if (key.Kind == 1)
                {
                    double x = (source.A.X + source.B.X) * 0.5;
                    a = new Point2d(x, t0);
                    b = new Point2d(x, t1);
                }
                else
                {
                    double dx = source.B.X - source.A.X;
                    double dy = source.B.Y - source.A.Y;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    double nx = len > 1e-9 ? dx / len : key.NxScaled * 1e-5;
                    double ny = len > 1e-9 ? dy / len : key.NyScaled * 1e-5;
                    if (nx < -1e-9 || (Math.Abs(nx) <= 1e-9 && ny < 0)) { nx = -nx; ny = -ny; }
                    double off = nx * source.A.Y - ny * source.A.X;
                    a = new Point2d(t0 * nx - off * ny, t0 * ny + off * nx);
                    b = new Point2d(t1 * nx - off * ny, t1 * ny + off * nx);
                }
                return new Seg { A = a, B = b, Hidden = source.Hidden };
            }

            private static LineKeyStruct LineKey(Point2d a, Point2d b, double tol, out double t0, out double t1)
            {
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                double bucket = tol * 2.0;

                if (len > 1e-6 && Math.Abs(dy) <= len * 1e-3 && Math.Abs(dy) <= 0.05)
                {
                    t0 = Math.Min(a.X, b.X);
                    t1 = Math.Max(a.X, b.X);
                    double y = (a.Y + b.Y) * 0.5;
                    return new LineKeyStruct(0, (long)Math.Round(y / bucket));
                }
                if (len > 1e-6 && Math.Abs(dx) <= len * 1e-3 && Math.Abs(dx) <= 0.05)
                {
                    t0 = Math.Min(a.Y, b.Y);
                    t1 = Math.Max(a.Y, b.Y);
                    double x = (a.X + b.X) * 0.5;
                    return new LineKeyStruct(1, (long)Math.Round(x / bucket));
                }

                double nx = dx / len, ny = dy / len;
                if (nx < -1e-9 || (Math.Abs(nx) <= 1e-9 && ny < 0))
                {
                    nx = -nx; ny = -ny;
                    Point2d tmp = a; a = b; b = tmp;
                }
                double off = nx * a.Y - ny * a.X;
                t0 = a.X * nx + a.Y * ny;
                t1 = b.X * nx + b.Y * ny;
                if (t0 > t1) { double tmp = t0; t0 = t1; t1 = tmp; }
                return new LineKeyStruct(
                    2,
                    (long)Math.Round(off / bucket),
                    (int)Math.Round(nx * 1e5),
                    (int)Math.Round(ny * 1e5));
            }

            private static List<Seg> RemoveCovered(List<Seg> hidden, List<Seg> visible, double tol)
            {
                if (hidden.Count == 0 || visible.Count == 0) return hidden;

                var visGroups = new Dictionary<LineKeyStruct, List<(double S, double E)>>();
                foreach (Seg seg in visible)
                {
                    double t0, t1;
                    LineKeyStruct key = LineKey(seg.A, seg.B, tol, out t0, out t1);
                    if (!visGroups.TryGetValue(key, out List<(double S, double E)> list))
                    {
                        list = new List<(double, double)>(4);
                        visGroups[key] = list;
                    }
                    list.Add((Math.Min(t0, t1), Math.Max(t0, t1)));
                }

                var kept = new List<Seg>(hidden.Count);
                foreach (Seg seg in hidden)
                {
                    double t0, t1;
                    LineKeyStruct key = LineKey(seg.A, seg.B, tol, out t0, out t1);
                    if (!visGroups.TryGetValue(key, out List<(double S, double E)> list))
                    {
                        kept.Add(seg);
                        continue;
                    }
                    double s = Math.Min(t0, t1), e = Math.Max(t0, t1);
                    bool covered = false;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].S - tol <= s && list[i].E + tol >= e)
                        {
                            covered = true;
                            break;
                        }
                    }
                    if (!covered) kept.Add(seg);
                }
                return kept;
            }

            private static void EmitSegment(
                Transaction tr,
                BlockTableRecord ms,
                Point3d basePt,
                Seg seg,
                string layer,
                List<ObjectId> createdIds = null)
            {
                Line ln = new Line(
                    new Point3d(basePt.X + seg.A.X, basePt.Y + seg.A.Y, basePt.Z),
                    new Point3d(basePt.X + seg.B.X, basePt.Y + seg.B.Y, basePt.Z));
                ln.SetDatabaseDefaults(ms.Database);
                ln.Layer = layer;
                ln.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                if (layer == LayerHidden)
                {
                    ln.LinetypeScale = ResolveUniformLinetypeScale();
                }
                ObjectId id = ms.AppendEntity(ln);
                tr.AddNewlyCreatedDBObject(ln, true);
                createdIds?.Add(id);
            }

            private static void EmitArcItem(
                Transaction tr,
                BlockTableRecord ms,
                Point3d basePt,
                ArcItem item,
                string layer,
                List<ObjectId> createdIds = null)
            {
                Point3d center = new Point3d(basePt.X + item.Center.X, basePt.Y + item.Center.Y, basePt.Z);
                Entity ent;
                double arcLen;
                if (item.IsFullCircle)
                {
                    ent = new Circle(center, Vector3d.ZAxis, item.Radius);
                    arcLen = Math.PI * 2.0 * item.Radius;
                }
                else
                {
                    ent = new Arc(center, Vector3d.ZAxis, item.Radius, item.StartAngle, item.EndAngle);
                    arcLen = NormalizePosAngle(item.EndAngle - item.StartAngle) * item.Radius;
                }
                ent.SetDatabaseDefaults(ms.Database);
                ent.Layer = layer;
                ent.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                if (layer == LayerHidden)
                {
                    ent.LinetypeScale = ResolveUniformLinetypeScale();
                }
                ObjectId id = ms.AppendEntity(ent);
                tr.AddNewlyCreatedDBObject(ent, true);
                createdIds?.Add(id);
            }
        }

        private static bool PointInPolygon(Point2d pt, IList<Point2d> poly)
        {
            if (poly == null || poly.Count < 3) return false;
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > pt.Y) != (poly[j].Y > pt.Y)) &&
                    (pt.X < (poly[j].X - poly[i].X) * (pt.Y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>估算一个轮廓有多大比例被遮挡：取顶点、边中点和形心作为采样点。</summary>
        private static double HullCoveredRatio(IList<Point2d> hull, IList<List<Point2d>> occluders)
        {
            if (hull == null || hull.Count < 3 || occluders == null || occluders.Count == 0) return 0.0;

            var samples = new List<Point2d>();
            double cx = 0.0, cy = 0.0;
            foreach (Point2d pt in hull) { samples.Add(pt); cx += pt.X; cy += pt.Y; }
            cx /= hull.Count;
            cy /= hull.Count;
            samples.Add(new Point2d(cx, cy));
            for (int i = 0; i < hull.Count; i++)
            {
                Point2d a = hull[i];
                Point2d b = hull[(i + 1) % hull.Count];
                samples.Add(new Point2d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5));
            }

            int hit = 0;
            foreach (Point2d pt in samples)
            {
                foreach (List<Point2d> hull2 in occluders)
                {
                    if (PointInPolygon(pt, hull2)) { hit++; break; }
                }
            }
            return (double)hit / samples.Count;
        }


        public static void GenerateDetailDrawingToNewDwgFile(
            SteelStructureParams p,
            string saveDwgPath,
            DrawingGenerationOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(saveDwgPath))
                throw new ArgumentException("新 DWG 文件路径不能为空。");

            string normalizedPath = NormalizeDwgPath(saveDwgPath);

            using (Database newDb = new Database(true, true))
            using (WorkingDatabaseScope.Use(newDb))
            {
                EnsureMetricDatabase(newDb);
                SheetLayoutResult layout = GenerateDetailDrawingSheetWithBounds(
                    newDb, new[] { p }, Point3d.Origin, options, null);
                SaveDatabaseToDwg(newDb, normalizedPath);
                TryExportDetailPdf(newDb, layout, options, normalizedPath);
            }
        }

        /// <summary>单件详图生成后按选项导出矢量 PDF（模型空间图框直出，不依赖 Layout）。</summary>
        internal static void TryExportDetailPdf(
            Database db, SheetLayoutResult layout, DrawingGenerationOptions options, string dwgPath)
        {
            if (db == null || layout == null || options == null || !options.ExportPdf) return;
            try
            {
                GetStandardSheetPaperMm(options.SheetSizeName, out double pw, out double ph);
                var frame = new PdfSheetFrame
                {
                    Title = options.CustomSheetTitle,
                    OriginX = 0,
                    OriginY = 0,
                    FrameWidth = layout.FrameWidth,
                    FrameHeight = layout.FrameHeight,
                    PaperWidthMm = pw,
                    PaperHeightMm = ph
                };
                string pdfPath = !string.IsNullOrWhiteSpace(options.PdfOutputPath)
                    ? options.PdfOutputPath
                    : (!string.IsNullOrWhiteSpace(dwgPath)
                        ? Path.ChangeExtension(dwgPath, ".pdf")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SteelStructureSuite_Detail.pdf"));
                ModelSpacePdfExporter.ExportFramesToPdf(db, new List<PdfSheetFrame> { frame }, pdfPath, false, 4.0, options.MonochromePdf);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] 导出 PDF 失败: " + ex.Message);
            }
        }

        public static void GetStandardSheetPaperMm(string sheetName, out double paperW, out double paperH)
        {
            SheetSizeResolver.GetStandardSheetPaperMm(sheetName, out paperW, out paperH);
        }

        /// <summary>
        /// 规范化图幅名称（大小写/空白容错，非法值回退至 fallback，默认 A2）。
        /// </summary>
        public static string NormalizeSheetSizeName(string name, string fallback = "A2")
        {
            return SheetSizeResolver.NormalizeSheetSizeName(name, fallback);
        }

        /// <summary>
        /// 读取出图配置（SS_DRAWCFG）里保存的默认图幅，全项目唯一默认图幅入口。
        /// </summary>
        public static string ResolvePreferredSheetSizeName()
        {
            return SheetSizeResolver.ResolvePreferredSheetSizeName((key, def) => UserSettings.GetInt(key, def));
        }

        /// <summary>
        /// 兼容旧内部入口，转发至 <see cref="ResolvePreferredSheetSizeName"/>。
        /// </summary>
        internal static string GetPreferredSheetSizeName()
        {
            return ResolvePreferredSheetSizeName();
        }

        public static void GenerateDetailDrawingSheet(
            Database db,
            SteelStructureParams p,
            Point3d sheetOrigin,
            DrawingGenerationOptions options = null)
        {
            if (p == null) return;
            GenerateDetailDrawingSheet(db, new[] { p }, sheetOrigin, options);
        }

        /// <summary>
        /// 生成单件详图，并指定标题栏图名（批量出图用于标注「共 N 件」等信息）。
        /// </summary>
        public static void GenerateDetailDrawingSheet(
            Database db,
            IList<SteelStructureParams> structures,
            Point3d sheetOrigin,
            DrawingGenerationOptions options,
            string sheetCaption)
        {
            if (structures == null || structures.Count == 0) return;
            GenerateDetailDrawingSheetCore(db, structures, sheetOrigin, options, sheetCaption);
        }

        public static void GenerateDetailDrawingToNewDwgFile(
            IList<SteelStructureParams> structures,
            string saveDwgPath,
            DrawingGenerationOptions options = null)
        {
            if (structures == null || structures.Count == 0)
                throw new ArgumentException("没有可出图的钢结构。");
            if (string.IsNullOrWhiteSpace(saveDwgPath))
                throw new ArgumentException("新 DWG 文件路径不能为空。");

            string normalizedPath = NormalizeDwgPath(saveDwgPath);

            using (Database newDb = new Database(true, true))
            using (WorkingDatabaseScope.Use(newDb))
            {
                EnsureMetricDatabase(newDb);
                SheetLayoutResult layout = GenerateDetailDrawingSheetWithBounds(
                    newDb, structures, Point3d.Origin, options, null);
                SaveDatabaseToDwg(newDb, normalizedPath);
                TryExportDetailPdf(newDb, layout, options, normalizedPath);
            }
        }

        /// <summary>
        /// 规范化待保存的 DWG 路径：
        ///   1. 去掉非法文件名字符（Windows 保留字符 &lt; &gt; : " / \ | ? * 以及控制字符）；
        ///   2. 缺少扩展名时补 .dwg；
        ///   3. 返回绝对路径，避免因相对路径造成"另存为"落到错误目录。
        /// </summary>
        public static string NormalizeDwgPath(string saveDwgPath)
        {
            if (string.IsNullOrWhiteSpace(saveDwgPath))
                throw new ArgumentException("新 DWG 文件路径不能为空。");

            string raw = saveDwgPath.Trim().Trim('"');
            string dir = Path.GetDirectoryName(raw);
            string file = Path.GetFileName(raw);

            if (string.IsNullOrEmpty(file))
                throw new ArgumentException("新 DWG 文件路径缺少文件名：" + saveDwgPath);

            var sb = new System.Text.StringBuilder(file.Length);
            foreach (char ch in file)
            {
                if (char.IsControl(ch)) continue;
                if ("< > : \"/ \\ | ? *".IndexOf(ch) >= 0) continue;
                sb.Append(ch);
            }

            file = sb.ToString().Trim().TrimEnd('.');
            if (file.Length == 0)
                throw new ArgumentException("新 DWG 文件名全部由非法字符组成：" + saveDwgPath);
            if (!file.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
                file += ".dwg";

            string full = string.IsNullOrEmpty(dir)
                ? file
                : Path.Combine(dir, file);
            try
            {
                full = Path.GetFullPath(full);
            }
            catch
            {
                // 路径含非法字符时退回拼接结果
            }
            return full;
        }

        /// <summary>
        /// 保存独立 DWG 文件。
        ///
        /// 之前的实现直接 newDb.SaveAs(path, DwgVersion.Current)，在以下情况会抛出
        /// eWrongDatabase：
        ///   · 文件名里含有 "/" 等 Windows 非法字符（例如把标准号 "HG/T 21543" 直接拼进文件名）；
        ///   · 目标文件已存在时 SaveAs 覆盖失败；
        ///   · 当前 CAD 的 DwgVersion.Current 与目标写入版本不匹配。
        /// 这里统一做净化 + 覆盖前删除 + 版本回退，并给出可读的错误信息。
        /// </summary>
        /// <summary>
        /// 统一新建 DWG 的公制环境：毫米单位、公制线型/标注环境，避免沿用英制模板导致标注/线型比例异常。
        /// </summary>
        internal static void EnsureMetricDatabase(Database db)
        {
            if (db == null) return;
            try { db.Measurement = MeasurementValue.Metric; } catch { }
            try { db.Insunits = UnitsValue.Millimeters; } catch { }
            try { db.Ltscale = 1.0; } catch { }
        }

        /// <summary>把图号/图名转换为安全的 DWG/PDF 文件名片段。</summary>
        internal static string SanitizeFileName(string text, string fallback = "图纸")
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char ch in text.Trim())
            {
                if (char.IsControl(ch)) continue;
                if ("< > : \"/ \\ | ? *".IndexOf(ch) >= 0) continue;
                sb.Append(ch);
            }
            string result = sb.ToString().Trim().TrimEnd('.');
            return result.Length == 0 ? fallback : result;
        }

        internal static void SaveDatabaseToDwg(Database db, string saveDwgPath)
        {
            string dir = Path.GetDirectoryName(saveDwgPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            Exception lastError = null;
            DwgVersion[] versions = { DwgVersion.Current, DwgVersion.AC1032, DwgVersion.AC1027, DwgVersion.AC1024 };

            foreach (DwgVersion version in versions)
            {
                try
                {
                    if (File.Exists(saveDwgPath))
                        File.Delete(saveDwgPath);

                    db.SaveAs(saveDwgPath, true, version, db.SecurityParameters);

                    if (File.Exists(saveDwgPath))
                    {
                        var info = new FileInfo(saveDwgPath);
                        if (info.Length > 0) return;
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex;
                }
            }

            throw new IOException(
                "保存 DWG 失败：" + saveDwgPath + "（" + (lastError == null ? "未知错误" : lastError.Message) + "）",
                lastError);
        }

        public sealed class SheetLayoutResult
        {
            public double FrameWidth { get; set; }
            public double FrameHeight { get; set; }
            public double UsedScale { get; set; }
        }

        public static void GenerateDetailDrawingSheet(
            Database db,
            IList<SteelStructureParams> structures,
            Point3d sheetOrigin,
            DrawingGenerationOptions options = null)
        {
            GenerateDetailDrawingSheetCore(db, structures, sheetOrigin, options, null);
        }

        public static SheetLayoutResult GenerateDetailDrawingSheetWithBounds(
            Database db,
            IList<SteelStructureParams> structures,
            Point3d sheetOrigin,
            DrawingGenerationOptions options = null,
            string explicitCaption = null)
        {
            return GenerateDetailDrawingSheetCore(db, structures, sheetOrigin, options, explicitCaption);
        }

        private static SheetLayoutResult GenerateDetailDrawingSheetCore(
            Database db,
            IList<SteelStructureParams> structures,
            Point3d sheetOrigin,
            DrawingGenerationOptions options,
            string explicitCaption)
        {
            if (structures == null || structures.Count == 0) return null;
            if (options == null) options = new DrawingGenerationOptions();

            SteelStructureParams p = structures[0];
            bool groupSheet = structures.Count > 1;
            string resolvedGroupName = ResolveCommonAssemblyGroupName(structures);
            string sheetCaption = !string.IsNullOrWhiteSpace(explicitCaption)
                ? explicitCaption
                : (groupSheet
                    ? (string.IsNullOrWhiteSpace(resolvedGroupName)
                        ? $"组合详图({structures.Count}件)"
                        : $"{resolvedGroupName}({structures.Count}件)")
                    : $"{p.StructureTypeDisplayName} {p.Tag}");
            if (structures.Any(item => item != null && item.GeometryOnlyUnreviewed))
                sheetCaption = "[参考] " + sheetCaption;
            string bomCaptionTag = groupSheet
                ? (string.IsNullOrWhiteSpace(resolvedGroupName) ? $"组合 {structures.Count}件" : resolvedGroupName)
                : p.Tag;
            string materialSummary = BuildTitleBlockMaterialSummary(structures);

            GetStandardSheetPaperMm(options.SheetSizeName, out double paperWMm, out double paperHMm);

            EnsureDrawingLayers(db);
            List<SteelStructureBuilder.SolidMemberPart> parts3d = new List<SteelStructureBuilder.SolidMemberPart>();
            List<MemberPartBillItem> billItems = new List<MemberPartBillItem>();
            foreach (SteelStructureParams item in structures)
            {
                if (item == null) continue;
                parts3d.AddRange(groupSheet ? PlaceStructureInWorld(item) : SteelStructureBuilder.BuildDetailedParts(item));
                billItems.AddRange(SteelStructureBuilder.CalculatePartBillItems(item));
            }
            billItems = billItems
                .OrderBy(x => x.ParentTag ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.PartNo)
                .ThenBy(x => x.PartRole ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // 相同“截面规格 + 材质 + 单长”的零件合并成一行并重新连续编号（不再显示部位）。
            // 合并后的件号会回写到源明细，轴测图引线据此一一对应。
            List<MemberPartBillItem> bomRows = MergeBillItems(billItems);

            Dictionary<string, int> roleToPartNo = MapRoleToPartNo(parts3d, billItems);

            // 可选：收集斜接/切割接头节点，在图框左下预留条带绘制接头局部放大示意图
            List<JointDetailDrawingService.JointNode> jointNodes = options.IncludeJointDetailViews
                ? JointDetailDrawingService.CollectJointNodes(parts3d)
                : new List<JointDetailDrawingService.JointNode>();
            bool hasJointBand = jointNodes.Count > 0;


            bool hasFront = options.IncludeFrontView;
            bool hasSide = options.IncludeSideView;
            bool hasPlan = options.IncludePlanView;
            bool hasIso = options.IncludeIsoView;
            bool hasBom = options.IncludeEmbeddedBomTable;
            LeaderPlacementMode leaderTarget = ResolveEffectiveLeaderTarget(options, hasFront, hasPlan, hasIso);
            bool leaderOnFront = options.IncludeLeaderAnnotations && leaderTarget == LeaderPlacementMode.FrontView && hasFront;
            bool leaderOnPlan = options.IncludeLeaderAnnotations && leaderTarget == LeaderPlacementMode.PlanView && hasPlan;
            bool leaderOnIso = options.IncludeLeaderAnnotations && leaderTarget == LeaderPlacementMode.IsoView && hasIso;

            Func<Point3d, Point2d> frontProj = pt => new Point2d(pt.X, pt.Z);
            Func<Point3d, Point2d> sideProj = pt => new Point2d(pt.Y, pt.Z);
            Func<Point3d, Point2d> planProj = pt => new Point2d(pt.X, pt.Y);
            Func<Point3d, Point2d> isoProj = IsoProject;

            ViewBounds frontBounds = hasFront ? ComputeProjectedBounds(parts3d, frontProj) : new ViewBounds();
            ViewBounds sideBounds = hasSide ? ComputeProjectedBounds(parts3d, sideProj) : new ViewBounds();
            ViewBounds planBounds = hasPlan ? ComputeProjectedBounds(parts3d, planProj) : new ViewBounds();
            ViewBounds isoBounds = hasIso ? ComputeProjectedBounds(parts3d, isoProj) : new ViewBounds();

            // 构件附近确有结构轴网时，把轴网裁剪后并入平面图范围，布局与缩放一并按含轴网后的包络计算。
            AxisGridDetailPlan axisGridPlan = null;
            if (hasPlan && options.IncludeAxisGridInPlan && planBounds.Width > 1.0 && planBounds.Height > 1.0)
            {
                Database gridSourceDb = ResolveAxisGridSourceDatabase(db);
                ViewBounds worldBounds = planBounds;
                Matrix3d worldToView = Matrix3d.Identity;
                if (!groupSheet)
                {
                    Matrix3d placement = SteelStructureBuilder.GetPlacementMatrix(p);
                    worldBounds = TransformBounds(planBounds, placement);
                    worldToView = placement.Inverse();
                }

                double gridPad = Math.Max(180.0, Math.Min(1500.0,
                    0.10 * Math.Max(worldBounds.Width, worldBounds.Height)));
                axisGridPlan = AxisGridDetailService.ReadNearbyPlan(
                    gridSourceDb,
                    worldBounds.MinX, worldBounds.MaxX,
                    worldBounds.MinY, worldBounds.MaxY,
                    gridPad);

                if (axisGridPlan != null)
                {
                    if (!groupSheet) axisGridPlan = AxisGridDetailService.Transform(axisGridPlan, worldToView);
                    planBounds.MinX = Math.Min(planBounds.MinX, axisGridPlan.MinX);
                    planBounds.MaxX = Math.Max(planBounds.MaxX, axisGridPlan.MaxX);
                    planBounds.MinY = Math.Min(planBounds.MinY, axisGridPlan.MinY);
                    planBounds.MaxY = Math.Max(planBounds.MaxY, axisGridPlan.MaxY);
                }
            }

            double scale = SelectBestScale(options, paperWMm, paperHMm, bomRows.Count,
                hasFront, frontBounds, hasSide, sideBounds, hasPlan, planBounds, hasIso, isoBounds, hasBom);

            SheetLayoutMetrics m = SheetLayoutMetrics.Create(scale, hasIso, hasBom, bomRows.Count);
            double textH = m.TextH;
            double dimGapStep = m.DimGapStep;
            double jointBandH = hasJointBand ? 12.0 * textH : 0.0;

            double frameW = paperWMm * scale;
            double frameH = paperHMm * scale;
            double borderLeft = 25.0 * scale;  // 国标装订边 25mm
            double borderOther = 10.0 * scale; // 国标其余留边 10mm

            ObjectId simSunTextStyleId = EnsureSimSunTextStyle(db);
            ObjectId simSunDimStyleId = EnsureSimSunDimStyle(db, simSunTextStyleId, textH);

            AsdkHlrNativeClient nativeHlr = null;
            List<Entity> sourceSolids = parts3d
                .Where(item => item?.Solid != null && !item.Solid.IsDisposed)
                .Select(item => (Entity)item.Solid)
                .ToList();

            double prevActiveSheetScale = _activeSheetScale;
            _activeSheetScale = Math.Max(1.0, scale);
            try
            {
                if (AsdkHlrNativeClient.TryCreate(out AsdkHlrNativeClient createdHlr, out string nativeErr))
                {
                    nativeHlr = createdHlr;
                    LogHlrEngine($"[HLR] 引擎: AutoCAD 原生 AsdkHlrApi R{nativeHlr.LoadedArxMajor} ({Path.GetFileName(nativeHlr.LoadedDllPath)}) | 图号: {p?.Tag}");
                }
                else
                {
                    LogHlrEngine($"[HLR] 引擎: C# LineBatch (兜底) | 原因: {nativeErr ?? "未知"} | 图号: {p?.Tag}");
                }

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    double innerX0 = sheetOrigin.X + borderLeft;
                    double innerY0 = sheetOrigin.Y + borderOther;
                    double innerX1 = sheetOrigin.X + frameW - borderOther;
                    double innerY1 = sheetOrigin.Y + frameH - borderOther;
                    double innerW = innerX1 - innerX0;
                    double innerH = innerY1 - innerY0;

                    double margin = m.Margin;
                    double gap = m.ZoneGap;
                    double dimPad = m.DimPad;
                    double belowOrtho = m.BelowOrtho;
                    double colGap = m.OrthoColGap;

                    double titleW = m.TitleW;
                    double titleH = m.TitleH;
                    double titleTop = innerY0 + titleH;
                    double bomRowH = m.BomRowH;
                    double bomHeaderH = m.BomHeaderH;
                    double bomH = m.BomH;
                    double rightTableTop = titleTop + bomH;

                    double frontW = hasFront ? frontBounds.Width : 0.0;
                    double sideW = hasSide ? sideBounds.Width : 0.0;
                    double planW = hasPlan ? planBounds.Width : 0.0;
                    double isoW = hasIso ? isoBounds.Width : 0.0;
                    double frontH = hasFront ? frontBounds.Height : 0.0;
                    double sideH = hasSide ? sideBounds.Height : 0.0;
                    double planH = hasPlan ? planBounds.Height : 0.0;
                    double isoH = hasIso ? isoBounds.Height : 0.0;

                    double orthoH = Math.Max(
                        hasFront ? frontH + (leaderOnFront ? m.OrthoLeaderTopReserve : 0.0) : 0.0,
                        hasSide ? sideH : 0.0);
                    double leaderSideReserve = m.LeaderSideReserve;
                    double frontRightReserve = leaderOnFront ? m.OrthoLeaderRightReserve : 0.0;
                    double planRightReserve = leaderOnPlan ? m.OrthoLeaderRightReserve : 0.0;
                    double planTopReserve = leaderOnPlan ? m.OrthoLeaderTopReserve : 0.0;

                    double orthoRowW = (hasFront ? dimPad + frontW + frontRightReserve : 0.0)
                                     + (hasFront && hasSide ? colGap : 0.0)
                                     + (hasSide ? dimPad + sideW : 0.0);
                    double planRowW = hasPlan ? dimPad + planW + planRightReserve : 0.0;
                    double leftZoneW = Math.Max(orthoRowW, planRowW);
                    double rightZoneW = Math.Max(
                        hasIso ? isoW + leaderSideReserve * 2.0 : 0.0,
                        titleW);

                    double availW = innerW - margin * 2.0;
                    double availH = innerH - margin * 2.0 - jointBandH;
                    double rightTableH = titleH + bomH;
                    double lowerPlanH = hasPlan ? planH + belowOrtho + planTopReserve : 0.0;

                    // 无轴测图且存在正/侧立面时，启用 L 形空间绕排：上半区全宽给正/侧立面，左下角给平面图，避开右下角标题栏+BOM
                    bool useNoIsoLShape = !hasIso && orthoH > 0 &&
                        (orthoRowW + gap + titleW > availW || availW - titleW - gap < orthoRowW) &&
                        orthoRowW <= availW &&
                        planRowW + gap + titleW <= availW &&
                        (orthoH + belowOrtho) + gap + Math.Max(lowerPlanH, rightTableH) <= availH;

                    // 即使传统双区能放下，若无轴测图且上排偏宽，也优先用全宽居中让三视图更饱满
                    if (!hasIso && !useNoIsoLShape && orthoH > 0 &&
                        orthoRowW <= availW &&
                        planRowW + gap + titleW <= availW &&
                        (orthoH + belowOrtho) + gap + Math.Max(lowerPlanH, rightTableH) <= availH &&
                        availW - orthoRowW > 0)
                    {
                        useNoIsoLShape = true;
                    }

                    double freeW = useNoIsoLShape
                        ? Math.Max(0.0, availW - orthoRowW)
                        : Math.Max(0.0, availW - leftZoneW - rightZoneW - (leftZoneW > 0 && rightZoneW > 0 ? gap : 0.0));
                    double extraColGap = freeW * (useNoIsoLShape ? 0.35 : 0.30);
                    double leftStartX = innerX0 + margin + freeW * (useNoIsoLShape ? 0.25 : 0.16);

                    // 竖向均衡排布（正/侧立面在上，平面图在下）
                    double leftStackH = (orthoH > 0 ? orthoH + belowOrtho : 0.0) + lowerPlanH;
                    double leftFreeH = useNoIsoLShape
                        ? Math.Max(0.0, availH - (orthoH + belowOrtho) - Math.Max(lowerPlanH, rightTableH))
                        : Math.Max(0.0, availH - leftStackH);
                    double orthoTop = innerY1 - margin - leftFreeH * 0.30;
                    double orthoBottom = orthoTop - orthoH;

                    double cursorX = leftStartX;

                    if (hasFront)
                    {
                        double frontX = cursorX + dimPad;
                        double slotY = orthoBottom + (orthoH - frontH) * 0.5;
                        Point3d viewBase = new Point3d(frontX - frontBounds.MinX, slotY - frontBounds.MinY, 0);
                        DrawOrthographicHlrView(
                            tr, ms, p, parts3d, roleToPartNo, viewBase,
                            frontProj, pt => pt.Y, "正立面图",
                            new Vector3d(0, -1, 0),
                            frontBounds.Width, frontBounds.Height,
                            isFrontView: true, isSideView: false, isPlanView: false,
                            options, simSunTextStyleId, simSunDimStyleId, textH, dimGapStep, groupSheet,
                            bomRows, leaderOnFront, null, null,
                            nativeHlr, sourceSolids, new Vector3d(0, 0, 1), options.IncludeHiddenLinesFront);
                        cursorX = frontX + frontW + frontRightReserve + colGap + extraColGap * 0.45;
                    }

                    if (hasSide)
                    {
                        double sideX = cursorX + dimPad;
                        double slotY = orthoBottom + (orthoH - sideH) * 0.5;
                        Point3d viewBase = new Point3d(sideX - sideBounds.MinX, slotY - sideBounds.MinY, 0);
                        DrawOrthographicHlrView(
                            tr, ms, p, parts3d, roleToPartNo, viewBase,
                            sideProj, pt => pt.X, "侧立面图",
                            new Vector3d(1, 0, 0),
                            sideBounds.Width, sideBounds.Height,
                            isFrontView: false, isSideView: true, isPlanView: false,
                            options, simSunTextStyleId, simSunDimStyleId, textH, dimGapStep, groupSheet,
                            bomRows, drawPartLeaders: false, axisGridPlan: null, manifoldView: null,
                            nativeHlr: nativeHlr, sourceSolids: sourceSolids, upDir: new Vector3d(0, 0, 1), includeHidden: options.IncludeHiddenLinesSide);
                        cursorX = sideX + sideW + gap;
                    }

                    if (hasPlan)
                    {
                        double planZoneW = useNoIsoLShape ? Math.Max(planRowW, availW - titleW - gap) : leftZoneW;
                        double planLeft = useNoIsoLShape
                            ? innerX0 + margin + Math.Max(0.0, (planZoneW - planRowW) * 0.35) + dimPad
                            : leftStartX + dimPad;
                        double planBottom = (orthoH > 0 ? orthoBottom - belowOrtho - planTopReserve - leftFreeH * 0.25 : innerY1 - margin - planTopReserve) - planH;
                        double minPlanBottom = innerY0 + margin + belowOrtho + jointBandH;
                        if (planBottom < minPlanBottom) planBottom = minPlanBottom;
                        Point3d planBase = new Point3d(planLeft - planBounds.MinX, planBottom - planBounds.MinY, 0);
                        DrawOrthographicHlrView(
                            tr, ms, p, parts3d, roleToPartNo, planBase,
                            planProj, pt => pt.Z, "平面图",
                            new Vector3d(0, 0, 1),
                            planBounds.Width, planBounds.Height,
                            isFrontView: false, isSideView: false, isPlanView: true,
                            options, simSunTextStyleId, simSunDimStyleId, textH, dimGapStep, groupSheet,
                            bomRows, leaderOnPlan, axisGridPlan, null,
                            nativeHlr, sourceSolids, new Vector3d(0, 1, 0), options.IncludeHiddenLinesPlan);
                    }

                    // 右上区：西南等轴测图（严格控制在 [rightTableTop + IsoFloorReserve, innerY1 - margin - IsoCeilReserve] 与左右引线安全边距内，绝不穿出图框！）
                    if (hasIso)
                    {
                        double rightZoneLeft = Math.Max(cursorX, innerX1 - margin - rightZoneW);
                        double rightZoneRight = innerX1 - margin;
                        double availIsoW = Math.Max(isoW, (rightZoneRight - rightZoneLeft) - leaderSideReserve * 2.0);
                        double isoLeft = rightZoneLeft + leaderSideReserve + Math.Max(0.0, (availIsoW - isoW) * 0.5);
                        if (isoLeft + isoW + leaderSideReserve > innerX1 - margin * 0.6)
                        {
                            isoLeft = (innerX1 - margin * 0.6) - leaderSideReserve - isoW;
                        }

                        double isoFloorY = rightTableTop + m.IsoFloorReserve;
                        double isoCeilY = innerY1 - margin - m.IsoCeilReserve;
                        double isoFreeY = Math.Max(0.0, (isoCeilY - isoFloorY) - isoH);
                        double isoBottom = isoFloorY + isoFreeY * 0.50;
                        if (isoBottom + isoH > isoCeilY)
                        {
                            isoBottom = isoCeilY - isoH;
                        }

                        Point3d isoBase = new Point3d(isoLeft - isoBounds.MinX, isoBottom - isoBounds.MinY, 0);
                        DrawIsometricHlrView(
                            tr, ms, p, parts3d, bomRows, roleToPartNo, isoBase,
                            options, simSunTextStyleId, textH, leaderOnIso, null,
                            nativeHlr, sourceSolids, options.IncludeHiddenLinesIso);
                    }

                    // 国标 A1~A4 标准图框与右下角紧凑标题栏
                    DrawStandardSheetFrameAndTitleBlock(
                        tr, ms, p, sheetOrigin,
                        options.SheetSizeName ?? "A2",
                        frameW, frameH, borderLeft, borderOther,
                        simSunTextStyleId, textH, scale, sheetCaption, materialSummary, options);

                    // 标题栏正上方：零缝隙、左右边框 100% 共线对齐的国标构件材料明细表（件号 1, 2... 与轴测图引线一一对应）
                    if (hasBom)
                    {
                        Point3d bomBottomLeft = new Point3d(innerX1 - titleW, titleTop, 0);
                        AppendDetailedPartBomTable(
                            tr, ms, p, bomRows,
                            bomBottomLeft, titleW, bomRowH, bomHeaderH,
                            simSunTextStyleId, textH, bomCaptionTag);
                    }

                    // 接头局部放大示意图（左下预留条带，避免压盖平面图/标题栏/明细表）
                    if (hasJointBand)
                    {
                        double bandX = innerX0 + margin;
                        double bandW = Math.Max(120.0, innerX1 - titleW - bandX - margin);
                        double smallTextH = textH * 0.55;
                        double cellW = Math.Max(smallTextH * 14.0, 26.0) + smallTextH * 3.0;
                        int fitCount = Math.Max(1, (int)(bandW / Math.Max(1.0, cellW)));
                        var shownNodes = jointNodes.Take(fitCount).ToList();
                        JointDetailDrawingService.DrawJointDetails(
                            tr, ms, shownNodes,
                            new Point3d(bandX, innerY0 + margin * 0.5, 0),
                            bandW, simSunTextStyleId, smallTextH, LayerFrame);
                    }

                    tr.Commit();
                }

                return new SheetLayoutResult
                {
                    FrameWidth = frameW,
                    FrameHeight = frameH,
                    UsedScale = scale
                };
            }
            finally
            {
                _activeSheetScale = prevActiveSheetScale;
                try
                {
                    nativeHlr?.CleanCache();
                }
                catch (Exception exClean)
                {
                    System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] CleanCache 失败: " + exClean.Message);
                }

                foreach (var item in parts3d)
                {
                    item.Solid?.Dispose();
                }
            }
        }

        private static Point2d IsoProject(Point3d pt)
        {
            const double cos30 = 0.8660254037844386;
            return new Point2d((pt.X - pt.Y) * cos30, (pt.X + pt.Y) * 0.5 + pt.Z);
        }

        private static double SelectBestScale(
            DrawingGenerationOptions options,
            double paperW,
            double paperH,
            int billCount,
            bool hasFront, ViewBounds front,
            bool hasSide, ViewBounds side,
            bool hasPlan, ViewBounds plan,
            bool hasIso, ViewBounds iso,
            bool hasBom)
        {
            double start = options.AutoScale ? 1.0 : Math.Max(1.0, options.DrawingScale);
            LeaderPlacementMode leaderTarget = ResolveEffectiveLeaderTarget(options, hasFront, hasPlan, hasIso);
            bool leaderOnFront = options.IncludeLeaderAnnotations && leaderTarget == LeaderPlacementMode.FrontView && hasFront;
            bool leaderOnPlan = options.IncludeLeaderAnnotations && leaderTarget == LeaderPlacementMode.PlanView && hasPlan;
            foreach (double s in StandardScales)
            {
                if (s + 1e-6 < start) continue;
                if (FitsSheetWithLeaders(s, paperW, paperH, billCount, hasFront, front, hasSide, side, hasPlan, plan, hasIso, iso, hasBom, leaderOnFront, leaderOnPlan))
                    return s;
            }
            return StandardScales[StandardScales.Length - 1];
        }

        private static LeaderPlacementMode ResolveEffectiveLeaderTarget(
            DrawingGenerationOptions options,
            bool hasFront,
            bool hasPlan,
            bool hasIso)
        {
            if (options == null || !options.IncludeLeaderAnnotations)
                return LeaderPlacementMode.IsoView;

            switch (options.LeaderPlacement)
            {
                case LeaderPlacementMode.IsoView:
                    if (hasIso) return LeaderPlacementMode.IsoView;
                    if (hasPlan) return LeaderPlacementMode.PlanView;
                    return hasFront ? LeaderPlacementMode.FrontView : LeaderPlacementMode.IsoView;
                case LeaderPlacementMode.PlanView:
                    if (hasPlan) return LeaderPlacementMode.PlanView;
                    if (hasFront) return LeaderPlacementMode.FrontView;
                    return LeaderPlacementMode.IsoView;
                case LeaderPlacementMode.FrontView:
                    if (hasFront) return LeaderPlacementMode.FrontView;
                    if (hasPlan) return LeaderPlacementMode.PlanView;
                    return LeaderPlacementMode.IsoView;
                case LeaderPlacementMode.Auto:
                default:
                    if (hasIso) return LeaderPlacementMode.IsoView;
                    if (hasPlan) return LeaderPlacementMode.PlanView;
                    if (hasFront) return LeaderPlacementMode.FrontView;
                    return LeaderPlacementMode.IsoView;
            }
        }

        private static bool FitsSheet(
            double scale, double paperW, double paperH, int billCount,
            bool hasFront, ViewBounds front,
            bool hasSide, ViewBounds side,
            bool hasPlan, ViewBounds plan,
            bool hasIso, ViewBounds iso,
            bool hasBom)
        {
            return FitsSheetWithLeaders(scale, paperW, paperH, billCount,
                hasFront, front, hasSide, side, hasPlan, plan, hasIso, iso, hasBom, false, false);
        }

        private static bool FitsSheetWithLeaders(
            double scale, double paperW, double paperH, int billCount,
            bool hasFront, ViewBounds front,
            bool hasSide, ViewBounds side,
            bool hasPlan, ViewBounds plan,
            bool hasIso, ViewBounds iso,
            bool hasBom,
            bool leaderOnFront,
            bool leaderOnPlan)
        {
            SheetLayoutMetrics m = SheetLayoutMetrics.Create(scale, hasIso, hasBom, billCount);

            double frontR = leaderOnFront ? m.OrthoLeaderRightReserve : 0.0;
            double frontT = leaderOnFront ? m.OrthoLeaderTopReserve : 0.0;
            double planR = leaderOnPlan ? m.OrthoLeaderRightReserve : 0.0;
            double planT = leaderOnPlan ? m.OrthoLeaderTopReserve : 0.0;

            double orthoRowW = (hasFront ? m.DimPad + front.Width + frontR : 0.0)
                             + (hasFront && hasSide ? m.OrthoColGap : 0.0)
                             + (hasSide ? m.DimPad + side.Width : 0.0);
            double planRowW = hasPlan ? m.DimPad + plan.Width + planR : 0.0;
            double leftZoneW = Math.Max(orthoRowW, planRowW);

            double rightZoneW = Math.Max(
                hasIso ? iso.Width + m.LeaderSideReserve * 2.0 : 0.0,
                m.TitleW);

            double orthoH = Math.Max(hasFront ? front.Height + frontT : 0.0, hasSide ? side.Height : 0.0);
            double lowerPlanH = hasPlan ? plan.Height + m.BelowOrtho + planT : 0.0;
            double leftZoneH = (orthoH > 0 ? orthoH + m.BelowOrtho : 0.0) + lowerPlanH;

            double rightZoneH = m.TitleH + m.BomH + (hasIso ? iso.Height + m.IsoFloorReserve + m.IsoCeilReserve : 0.0);

            double innerW = (paperW - 35.0) * scale;
            double innerH = (paperH - 20.0) * scale;
            double availW = innerW - m.Margin * 2.0;
            double availH = innerH - m.Margin * 2.0;

            // 模式 A：标准左右分区
            double requiredW = m.Margin * 2.0 + leftZoneW + (leftZoneW > 0 && rightZoneW > 0 ? m.ZoneGap : 0.0) + rightZoneW;
            double requiredH = m.Margin * 2.0 + Math.Max(leftZoneH, rightZoneH);
            if (requiredW <= innerW && requiredH <= innerH)
                return true;

            // 模式 B：无轴测图时的 L 形空间绕排（上排正/侧立面占满全宽，左下角放平面图，避开右下角标题栏+BOM）
            if (!hasIso && orthoH > 0)
            {
                bool upperFits = orthoRowW <= availW;
                bool lowerFits = planRowW + (planRowW > 0 ? m.ZoneGap : 0.0) + m.TitleW <= availW;
                bool heightFits = (orthoH + m.BelowOrtho) + m.ZoneGap + Math.Max(lowerPlanH, m.TitleH + m.BomH) <= availH;
                if (upperFits && lowerFits && heightFits)
                    return true;
            }

            return false;
        }

        private static ViewBounds ComputeProjectedBounds(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Func<Point3d, Point2d> proj)
        {
            ViewBounds bounds = new ViewBounds
            {
                MinX = double.MaxValue,
                MaxX = double.MinValue,
                MinY = double.MaxValue,
                MaxY = double.MinValue
            };

            foreach (var part in parts)
            {
                List<Point2d> pts = GetPartProjectedSamplePoints(part, proj);
                foreach (Point2d pt in pts)
                {
                    if (pt.X < bounds.MinX) bounds.MinX = pt.X;
                    if (pt.X > bounds.MaxX) bounds.MaxX = pt.X;
                    if (pt.Y < bounds.MinY) bounds.MinY = pt.Y;
                    if (pt.Y > bounds.MaxY) bounds.MaxY = pt.Y;
                }
            }

            if (bounds.MinX > bounds.MaxX || bounds.MinY > bounds.MaxY)
            {
                bounds.MinX = 0; bounds.MaxX = 1000;
                bounds.MinY = 0; bounds.MaxY = 1000;
            }

            return bounds;
        }

        private static List<Point2d> GetPartProjectedSamplePoints(
            SteelStructureBuilder.SolidMemberPart part,
            Func<Point3d, Point2d> proj)
        {
            try
            {
                return GetPartCornerPoints(part).ConvertAll(pt => proj(pt));
            }
            catch
            {
                return new List<Point2d>();
            }
        }

        private static List<Point2d> GetPartHull(
            SteelStructureBuilder.SolidMemberPart part,
            Func<Point3d, Point2d> proj)
        {
            try
            {
                return ConvexHull(GetPartCornerPoints(part).ConvertAll(pt => proj(pt)));
            }
            catch
            {
                return new List<Point2d>();
            }
        }

        private static List<Point3d> GetPartCornerPoints(SteelStructureBuilder.SolidMemberPart part)
        {
            if (part.ArcMeta != null)
            {
                var arcPts = SampleArcMeta3dBoundaryPoints(part.ArcMeta, 24);
                if (arcPts.Count >= 4) return arcPts;
            }

            if (part.Section != null && !part.IsPlate &&
                part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                List<Point2d> outline = GetDrawingOutlinePoints(part.Section);
                var curved = new List<Point3d>(part.PathPoints.Count * outline.Count);
                IList<Point3d> path = part.PathPoints;
                int step = Math.Max(1, path.Count / 32);
                for (int i = 0; i < path.Count; i += step)
                {
                    Vector3d tangent = i < path.Count - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1];
                    if (tangent.Length < 1e-3) continue;
                    SectionSolidBuilder.GetMemberAxes(tangent, out Vector3d xDir, out Vector3d yDir, out _);
                    foreach (Point2d p2 in outline)
                        curved.Add(path[i] + xDir * p2.X + yDir * p2.Y);
                }
                if (curved.Count >= 4) return curved;
            }

            Vector3d axis = part.EndPt - part.StartPt;
            if (part.Section != null && !part.IsPlate && axis.Length > 1.0)
            {
                SectionSolidBuilder.GetMemberAxes(axis, part.PreferredXDir, out Vector3d xDir, out Vector3d yDir, out _);

                List<Point2d> outline = GetDrawingOutlinePoints(part.Section);
                var pts = new List<Point3d>(outline.Count * 2);
                foreach (Point3d center in new[] { part.StartPt, part.EndPt })
                {
                    foreach (Point2d p2 in outline)
                    {
                        pts.Add(center + xDir * p2.X + yDir * p2.Y);
                    }
                }
                return pts;
            }

            Extents3d ext = part.Solid.GeometricExtents;
            Point3d min = ext.MinPoint;
            Point3d max = ext.MaxPoint;
            return new List<Point3d>
            {
                new Point3d(min.X, min.Y, min.Z),
                new Point3d(max.X, min.Y, min.Z),
                new Point3d(max.X, max.Y, min.Z),
                new Point3d(min.X, max.Y, min.Z),
                new Point3d(min.X, min.Y, max.Z),
                new Point3d(max.X, min.Y, max.Z),
                new Point3d(max.X, max.Y, max.Z),
                new Point3d(min.X, max.Y, max.Z)
            };
        }

        /// <summary>
        /// 出图用截面外轮廓：圆管/圆钢用 64 边形高精度逼近，保证投影端面圆滑无锯齿。
        /// </summary>
        private static List<Point2d> GetDrawingOutlinePoints(SectionProfile sec)
        {
            if (sec == null) return new List<Point2d>();

            if (sec.Shape == SectionShapeType.PipeTube || sec.Shape == SectionShapeType.RoundBar)
            {
                double r = Math.Max(6.0, sec.H * 0.5);
                const int segments = 64;
                var pts = new List<Point2d>(segments);
                for (int i = 0; i < segments; i++)
                {
                    double a = 2.0 * Math.PI * i / segments;
                    pts.Add(new Point2d(r * Math.Cos(a), r * Math.Sin(a)));
                }
                return pts;
            }

            return SectionSolidBuilder.GetProfileOuterPoints(sec);
        }

        private static List<Point2d> ConvexHull(List<Point2d> points)
        {
            if (points == null || points.Count <= 2) return points ?? new List<Point2d>();

            var sorted = points
                .OrderBy(p => p.X)
                .ThenBy(p => p.Y)
                .ToList();

            var lower = new List<Point2d>();
            foreach (Point2d pt in sorted)
            {
                while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], pt) <= 0)
                    lower.RemoveAt(lower.Count - 1);
                lower.Add(pt);
            }

            var upper = new List<Point2d>();
            for (int i = sorted.Count - 1; i >= 0; i--)
            {
                Point2d pt = sorted[i];
                while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], pt) <= 0)
                    upper.RemoveAt(upper.Count - 1);
                upper.Add(pt);
            }

            lower.RemoveAt(lower.Count - 1);
            upper.RemoveAt(upper.Count - 1);
            lower.AddRange(upper);
            return lower;
        }

        private static double Cross(Point2d o, Point2d a, Point2d b)
        {
            return (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        }

        private static string PartKey(SteelStructureBuilder.SolidMemberPart part)
        {
            if (part == null) return string.Empty;
            string lenKey = part.IsPlate
                ? "P"
                : Math.Round(EstimatePartLengthMm(part), 0).ToString("0", CultureInfo.InvariantCulture);
            return (part.ParentTag ?? string.Empty) + "|" +
                   (part.RoleName ?? string.Empty) + "|" +
                   (part.SectionName ?? string.Empty) + "|" +
                   lenKey;
        }

        private static List<SteelStructureBuilder.SolidMemberPart> PlaceStructureInWorld(SteelStructureParams p)
        {
            var parts = SteelStructureBuilder.BuildDetailedParts(p);
            Matrix3d xf = SteelStructureBuilder.GetPlacementMatrix(p);
            foreach (var part in parts)
            {
                part.Solid?.TransformBy(xf);
                part.StartPt = part.StartPt.TransformBy(xf);
                part.EndPt = part.EndPt.TransformBy(xf);
                if (part.PreferredXDir.HasValue && part.PreferredXDir.Value.Length > 1e-6)
                    part.PreferredXDir = part.PreferredXDir.Value.TransformBy(xf).GetNormal();
                if (part.PathPoints != null)
                {
                    for (int i = 0; i < part.PathPoints.Count; i++)
                        part.PathPoints[i] = part.PathPoints[i].TransformBy(xf);
                }
                if (part.ArcMeta != null)
                {
                    part.ArcMeta.Center = part.ArcMeta.Center.TransformBy(xf);
                    part.ArcMeta.AxisNormal = part.ArcMeta.AxisNormal.TransformBy(xf).GetNormal();
                    part.ArcMeta.ZeroAngleDir = part.ArcMeta.ZeroAngleDir.TransformBy(xf).GetNormal();
                }
            }
            return parts;
        }

        /// <summary>
        /// 把“截面规格 + 材质 + 单长”完全相同的零件合并为一行：数量、重量累加，
        /// 并重新连续编号。合并后的件号会同步回写到源明细，供轴测图引线映射。
        /// </summary>
        private static List<MemberPartBillItem> MergeBillItems(List<MemberPartBillItem> source)
        {
            var rows = new List<MemberPartBillItem>();
            if (source == null || source.Count == 0) return rows;

            Func<MemberPartBillItem, string> keyOf = x =>
                (x.SectionName ?? string.Empty).Trim().ToUpperInvariant() + "|" +
                (x.Material ?? string.Empty).Trim().ToUpperInvariant() + "|" +
                Math.Round(x.SingleLengthMm, 0).ToString("0", CultureInfo.InvariantCulture)+"|"+(x.FabricationKey??string.Empty);

            var groups = source.GroupBy(keyOf, StringComparer.Ordinal).ToList();
            for (int i = 0; i < groups.Count; i++)
            {
                List<MemberPartBillItem> group = groups[i].ToList();
                MemberPartBillItem first = group[0];
                int partNo = i + 1;

                rows.Add(new MemberPartBillItem
                {
                    ParentTag = first.ParentTag,
                    PartNo = partNo,
                    PartRole = null,
                    FabricationKey=first.FabricationKey,
                    MachiningInstructions=first.MachiningInstructions,
                    SectionName = first.SectionName,
                    ShapeTypeName = first.ShapeTypeName,
                    Material = first.Material,
                    Count = group.Sum(x => x.Count),
                    SingleLengthMm = Math.Round(first.SingleLengthMm, 0),
                    UnitWeightKgPerM = first.UnitWeightKgPerM,
                    TotalWeightKg = Math.Round(group.Sum(x => x.TotalWeightKg), 2),
                    TotalSurfaceAreaM2 = Math.Round(group.Sum(x => x.TotalSurfaceAreaM2), 2)
                });

                foreach (MemberPartBillItem item in group)
                {
                    item.PartNo = partNo;
                }
            }

            return rows;
        }

        private static Dictionary<string, int> MapRoleToPartNo(
            List<SteelStructureBuilder.SolidMemberPart> parts3d,
            List<MemberPartBillItem> billItems)
        {
            var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (billItems == null || billItems.Count == 0) return dict;

            foreach (var part in parts3d)
            {
                string key = PartKey(part);
                if (string.IsNullOrEmpty(part.RoleName) || dict.ContainsKey(key))
                    continue;

                var candidates = billItems
                    .Where(b => string.Equals(b.ParentTag ?? "", part.ParentTag ?? "", StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(b.SectionName, part.SectionName, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (candidates.Count == 0)
                {
                    candidates = billItems
                        .Where(b => string.Equals(b.ParentTag ?? "", part.ParentTag ?? "", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                MemberPartBillItem best = null;
                int bestScore = int.MinValue;

                foreach (var b in candidates)
                {
                    int score = 0;
                    if (!string.IsNullOrEmpty(b.PartRole))
                    {
                        if (string.Equals(b.PartRole, part.RoleName, StringComparison.OrdinalIgnoreCase)) score += 12;
                        else if (part.RoleName.IndexOf(b.PartRole, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 b.PartRole.IndexOf(part.RoleName, StringComparison.OrdinalIgnoreCase) >= 0) score += 8;
                    }

                    score += CategoryScore(part.RoleName, b.PartRole);
                    if (string.Equals(b.SectionName, part.SectionName, StringComparison.OrdinalIgnoreCase)) score += 3;

                    // 同一截面可能有多种下料长度，按实测长度再校正一次，避免合并后件号串行。
                    if (!part.IsPlate && b.SingleLengthMm > 1.0)
                    {
                        double partLen = EstimatePartLengthMm(part);
                        if (partLen > 1.0 &&
                            Math.Abs(partLen - b.SingleLengthMm) <= Math.Max(5.0, partLen * 0.02))
                        {
                            score += 6;
                        }
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = b;
                    }
                }

                if (best != null && bestScore >= 2)
                {
                    dict[key] = best.PartNo;
                }
            }

            return dict;
        }

        private static double EstimatePartLengthMm(SteelStructureBuilder.SolidMemberPart part)
        {
            if (part == null) return 0.0;
            if (part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                double sum = 0.0;
                for (int i = 1; i < part.PathPoints.Count; i++)
                    sum += part.PathPoints[i].DistanceTo(part.PathPoints[i - 1]);
                return sum;
            }
            return part.StartPt.DistanceTo(part.EndPt);
        }

        private static int CategoryScore(string partRole, string billRole)
        {
            if (string.IsNullOrEmpty(partRole) || string.IsNullOrEmpty(billRole)) return 0;

            string[] categories =
            {
                "柱", "梁", "撑", "弦", "腹杆", "次梁", "踏板", "踏步", "踏棍", "扶手", "栏杆", "横杆",
                "护笼", "底板", "腹板", "肋", "钢板", "锚固板", "裙座", "鞍", "托", "牛腿", "轨道", "钢轨", "系杆"
            };
            foreach (string cat in categories)
            {
                if (partRole.IndexOf(cat, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    billRole.IndexOf(cat, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return 3;
                }
            }
            return 0;
        }

        /// <summary>
        /// 正立面、侧立面、平面消隐图：绘制真实截面轮廓、翼缘线、中心轴线，并标注准确的设计轴网尺寸（绝不标引线）
        /// </summary>
        /// <summary>
        /// 将 SteelHlrCli.exe 输出的精确二维外形图元（直线/原生圆/圆弧/椭圆）按当前视图包围盒对齐后落笔到 CAD 图层。
        /// 任一异常或空数据安全返回 false，交由原 C# LineBatch 兜底。
        /// </summary>
        private static bool EmitManifoldHlrView(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            ManifoldHlrCliClient.HlrView2D view,
            double minViewX,
            double maxViewX,
            double minViewY,
            double maxViewY)
        {
            if (view == null) return false;
            int total = view.Visible.Count + view.Hidden.Count +
                        view.VisibleArcs.Count + view.HiddenArcs.Count +
                        view.VisibleEllipses.Count + view.HiddenEllipses.Count;
            if (total == 0) return false;

            try
            {
                double cliW = view.MaxX - view.MinX;
                double cliH = view.MaxY - view.MinY;
                double targetW = maxViewX - minViewX;
                double targetH = maxViewY - minViewY;
                if (cliW <= 1e-3 || cliH <= 1e-3 || targetW <= 1e-3 || targetH <= 1e-3)
                    return false;

                double sx = targetW / cliW;
                double sy = targetH / cliH;
                double scale = Math.Abs(sx - sy) / Math.Max(sx, sy) < 0.12 ? (sx + sy) * 0.5 : Math.Min(sx, sy);
                double cliCx = (view.MinX + view.MaxX) * 0.5;
                double cliCy = (view.MinY + view.MaxY) * 0.5;
                double dstCx = viewBase.X + (minViewX + maxViewX) * 0.5;
                double dstCy = viewBase.Y + (minViewY + maxViewY) * 0.5;

                Point3d MapPt(double x, double y) => new Point3d(dstCx + (x - cliCx) * scale, dstCy + (y - cliCy) * scale, 0);

                void EmitSegs(IEnumerable<ManifoldHlrCliClient.HlrSegment2D> segs, string layer)
                {
                    foreach (var s in segs)
                    {
                        var p0 = MapPt(s.X0, s.Y0);
                        var p1 = MapPt(s.X1, s.Y1);
                        if (p0.DistanceTo(p1) < 0.05) continue;
                        var ln = new Line(p0, p1) { Layer = layer };
                        ms.AppendEntity(ln);
                        tr.AddNewlyCreatedDBObject(ln, true);
                    }
                }

                void EmitArcs(IEnumerable<ManifoldHlrCliClient.HlrArc2D> arcs, string layer)
                {
                    foreach (var a in arcs)
                    {
                        double r = a.Radius * scale;
                        if (r < 0.05) continue;
                        var center = MapPt(a.Cx, a.Cy);
                        if (a.IsFullCircle)
                        {
                            var cir = new Circle(center, Vector3d.ZAxis, r) { Layer = layer };
                            ms.AppendEntity(cir);
                            tr.AddNewlyCreatedDBObject(cir, true);
                        }
                        else
                        {
                            double sa = a.StartDeg * Math.PI / 180.0;
                            double ea = a.EndDeg * Math.PI / 180.0;
                            var arc = new Arc(center, Vector3d.ZAxis, r, sa, ea) { Layer = layer };
                            ms.AppendEntity(arc);
                            tr.AddNewlyCreatedDBObject(arc, true);
                        }
                    }
                }

                void EmitEllipses(IEnumerable<ManifoldHlrCliClient.HlrEllipse2D> ellipses, string layer)
                {
                    foreach (var e in ellipses)
                    {
                        double majLen = Math.Sqrt(e.MajorDx * e.MajorDx + e.MajorDy * e.MajorDy) * scale;
                        if (majLen < 0.05 || e.Ratio <= 1e-4 || e.Ratio > 1.0) continue;
                        var center = MapPt(e.Cx, e.Cy);
                        var majVec = new Vector3d(e.MajorDx * scale, e.MajorDy * scale, 0);
                        var ell = new Ellipse(center, Vector3d.ZAxis, majVec, e.Ratio, e.StartParam, e.EndParam) { Layer = layer };
                        ms.AppendEntity(ell);
                        tr.AddNewlyCreatedDBObject(ell, true);
                    }
                }

                EmitSegs(view.Visible, LayerVisible);
                EmitSegs(view.Hidden, LayerHidden);
                EmitArcs(view.VisibleArcs, LayerVisible);
                EmitArcs(view.HiddenArcs, LayerHidden);
                EmitEllipses(view.VisibleEllipses, LayerVisible);
                EmitEllipses(view.HiddenEllipses, LayerHidden);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] EmitManifoldHlrView 回退 C#: " + ex.Message);
                return false;
            }
        }

        private static bool EmitNativeHlrView(
            Transaction tr,
            BlockTableRecord ms,
            AsdkHlrNativeClient hlr,
            List<Entity> sourceSolids,
            Point3d viewBase,
            Vector3d viewDir,
            Vector3d upDir,
            bool includeHidden,
            string viewName,
            string tag,
            double postScale = 1.0)
        {
            if (hlr == null || sourceSolids == null || sourceSolids.Count == 0)
                return false;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                int beforeCount = 0;
                foreach (ObjectId _ in ms)
                    beforeCount++;

                bool needPostTransform = Math.Abs(postScale - 1.0) > 1e-6;
                Point2d offset2d = needPostTransform
                    ? Point2d.Origin
                    : new Point2d(viewBase.X, viewBase.Y);

                AsdkHlrNativeClient.HlrRunResult res = hlr.ProjectSolidsToBlock(
                    ms,
                    sourceSolids,
                    Point3d.Origin,
                    viewDir,
                    upDir,
                    offset2d,
                    includeHidden,
                    visibleLayer: LayerVisible,
                    hiddenLayer: LayerHidden,
                    hideTangents: true,
                    uniteSolids: false);

                Matrix3d postMat = Matrix3d.Identity;
                if (needPostTransform)
                {
                    postMat = Matrix3d.Displacement(new Vector3d(viewBase.X, viewBase.Y, viewBase.Z))
                            * Matrix3d.Scaling(postScale, Point3d.Origin);
                }

                string hiddenLayer = LayerHidden;
                double uniformLtScale = ResolveUniformLinetypeScale();
                double minNoiseLen = Math.Max(0.25, 0.3 * Math.Max(1.0, _activeSheetScale));
                int filteredNoiseCount = 0;
                int idx = 0;
                foreach (ObjectId id in ms)
                {
                    if (idx++ < beforeCount) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity;
                    if (ent == null || ent.IsErased) continue;

                    if (needPostTransform)
                        ent.TransformBy(postMat);

                    // 轻量过滤极短碎线，提升复杂节点详图整洁度
                    double len = EstimateCurveLength(ent);
                    if (len < minNoiseLen)
                    {
                        ent.Erase();
                        filteredNoiseCount++;
                        continue;
                    }

                    ent.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                    if (string.Equals(ent.Layer, hiddenLayer, StringComparison.OrdinalIgnoreCase))
                    {
                        ent.LinetypeScale = uniformLtScale;
                    }
                }

                sw.Stop();
                string noiseNote = filteredNoiseCount > 0 ? $" | 滤噪: {filteredNoiseCount}" : string.Empty;
                LogHlrEngine($"[HLR] 引擎: AsdkHlrApi R{hlr.LoadedArxMajor} | 视图: {viewName} | 可见: {res.VisibleCount} | 隐藏: {res.HiddenCount} (开关={(includeHidden ? "开" : "关")}){noiseNote} | 耗时: {sw.ElapsedMilliseconds} ms | 图号: {tag}");
                return (res.VisibleCount + res.HiddenCount) > 0;
            }
            catch (Exception ex)
            {
                sw.Stop();
                LogHlrEngine($"[HLR] 原生消隐失败，回退 C# 兜底 | 视图: {viewName} | 原因: {ex.Message} | 图号: {tag}");
                return false;
            }
        }

        private static double EstimateCurveLength(Entity ent)
        {
            if (ent is Curve curve)
            {
                try
                {
                    return curve.GetDistanceAtParameter(curve.EndParam) - curve.GetDistanceAtParameter(curve.StartParam);
                }
                catch
                {
                    // 部分样条/椭圆异常时回退包围盒对角线
                }
            }
            try
            {
                Extents3d ext = ent.GeometricExtents;
                return ext.MinPoint.DistanceTo(ext.MaxPoint);
            }
            catch
            {
                return 80.0;
            }
        }

        private static void DrawOrthographicHlrView(
            Transaction tr,
            BlockTableRecord ms,
            SteelStructureParams p,
            List<SteelStructureBuilder.SolidMemberPart> parts3d,
            Dictionary<string, int> roleToPartNo,
            Point3d viewBase,
            Func<Point3d, Point2d> proj2d,
            Func<Point3d, double> depthFunc,
            string viewTitle,
            Vector3d towardCamera,
            double nominalW,
            double nominalH,
            bool isFrontView,
            bool isSideView,
            bool isPlanView,
            DrawingGenerationOptions options,
            ObjectId textStyleId,
            ObjectId dimStyleId,
            double textH,
            double dimGapStep,
            bool overallOnly = false,
            List<MemberPartBillItem> billItems = null,
            bool drawPartLeaders = false,
            AxisGridDetailPlan axisGridPlan = null,
            ManifoldHlrCliClient.HlrView2D manifoldView = null,
            AsdkHlrNativeClient nativeHlr = null,
            List<Entity> sourceSolids = null,
            Vector3d? upDir = null,
            bool includeHidden = true)
        {
            var boxes = new List<ProjectedPart2D>();
            double minViewX = double.MaxValue, maxViewX = double.MinValue;
            double minViewY = double.MaxValue, maxViewY = double.MinValue;

            foreach (var part in parts3d)
            {
                if (part.Solid == null) continue;
                try
                {
                    List<Point2d> samplePts = GetPartProjectedSamplePoints(part, proj2d);
                    if (samplePts.Count < 3) continue;
                    List<Point2d> hull = ConvexHull(samplePts);
                    if (hull.Count < 3) continue;

                    double minX = samplePts.Min(pt => pt.X);
                    double maxX = samplePts.Max(pt => pt.X);
                    double minY = samplePts.Min(pt => pt.Y);
                    double maxY = samplePts.Max(pt => pt.Y);

                    Extents3d ext = part.Solid.GeometricExtents;
                    double d1 = depthFunc(ext.MinPoint);
                    double d2 = depthFunc(ext.MaxPoint);

                    // 板厚在图面上不足 0.22 字高时按单线符号表达，避免两条几乎重合的板边糊成一片。
                    bool thinPlate = Math.Min(maxX - minX, maxY - minY) < 0.22 * textH;

                    minViewX = Math.Min(minViewX, minX);
                    maxViewX = Math.Max(maxViewX, maxX);
                    minViewY = Math.Min(minViewY, minY);
                    maxViewY = Math.Max(maxViewY, maxY);

                    int partNo = roleToPartNo.TryGetValue(PartKey(part), out int no) ? no : 0;
                    boxes.Add(new ProjectedPart2D
                    {
                        SourcePart = part,
                        RoleName = part.RoleName,
                        SectionName = part.SectionName,
                        PartNo = partNo,
                        IsPlate = part.IsPlate,
                        MinX = minX,
                        MaxX = maxX,
                        MinY = minY,
                        MaxY = maxY,
                        MinDepth = Math.Min(d1, d2),
                        MaxDepth = Math.Max(d1, d2),
                        ThinPlate = part.IsPlate && part.ArcMeta == null && thinPlate,
                        Hull = hull
                    });
                }
                catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent1.Message); }
            }

            if (boxes.Count == 0)
            {
                minViewX = 0; maxViewX = nominalW;
                minViewY = 0; maxViewY = nominalH;
            }

            // 二维工程符号出图：构件本体用真实截面/双线符号绘制。
            // 每个构件绘制前先登记"严格位于其前方的构件轮廓"，逐段判断遮挡并自动转虚线。
            var sorted = isPlanView
                ? boxes.OrderByDescending(b => b.MaxDepth).ToList()
                : boxes.OrderBy(b => b.MinDepth).ToList();

            var batch = new LineBatch();
            for (int i = 0; i < sorted.Count; i++)
            {
                var cur = sorted[i];

                batch.Occluders.Clear();
                for (int j = 0; j < i; j++)
                {
                    var front = sorted[j];
                    bool strictlyBehind = isPlanView
                        ? (front.MinDepth > cur.MaxDepth + 5.0)
                        : (front.MaxDepth < cur.MinDepth - 5.0);
                    if (strictlyBehind && front.Hull != null && front.Hull.Count >= 3)
                        batch.Occluders.Add(front.Hull);
                }

                // 完全被前方构件遮住的内部钢板不再出线，避免接头处堆叠无意义的矩形。
                if (cur.IsPlate && batch.Occluders.Count > 0 && batch.ComputeHullCoveredRatioFast(cur.Hull) >= 0.92)
                    continue;

                DrawOrthographicPart2D(batch, cur, proj2d, towardCamera);
            }

            if (isPlanView && axisGridPlan != null && !axisGridPlan.IsEmpty)
            {
                DrawAxisGridPlan(tr, ms, viewBase, axisGridPlan, textH, textStyleId);
            }

            Vector3d resolvedUpDir = upDir ?? (isPlanView ? new Vector3d(0, 1, 0) : new Vector3d(0, 0, 1));
            bool emittedNative = EmitNativeHlrView(
                tr, ms, nativeHlr, sourceSolids, viewBase, towardCamera, resolvedUpDir,
                includeHidden, viewTitle, p?.Tag);
            if (!emittedNative && !EmitManifoldHlrView(tr, ms, viewBase, manifoldView, minViewX, maxViewX, minViewY, maxViewY))
            {
                batch.Emit(tr, ms, viewBase, textH);
            }

            // 非轴测图仅在用户指定（或无轴测图自动回退）时才在当前视图安全避让区标注件号
            if (drawPartLeaders && boxes.Count > 0)
            {
                AppendOrthographicPartLeaders(
                    tr, ms, boxes, billItems, roleToPartNo, viewBase,
                    proj2d, minViewX, maxViewX, minViewY, maxViewY,
                    textStyleId, textH);
            }

            GetDesignDimensionTicks(
                p, parts3d, proj2d, minViewX, maxViewX, minViewY, maxViewY,
                isFrontView, isSideView, isPlanView, overallOnly, textH,
                out List<double> xTicks, out List<double> yTicks);

            // 结构中心轴线（红点划线，伸出构件边缘 1.6 * textH，不再画左下角 L 型包框）
            if (options.IncludeAxisLines)
            {
                DrawStructuralAxisLines(
                    tr, ms, viewBase,
                    minViewX, maxViewX, minViewY, maxViewY,
                    xTicks, yTicks, isPlanView, textH, textStyleId);
            }

            // 标准工程尺寸标注（详细分跨/分层轴线尺寸 + 总轴距 + 总外包尺寸，排列整齐）
            if (options.IncludeAutoDimensions)
            {
                AddAccurateDimensions(
                    tr, ms, viewBase,
                    minViewX, maxViewX, minViewY, maxViewY,
                    xTicks, yTicks,
                    dimStyleId, textH, dimGapStep);
            }

            // 视图名称居中放置于最外层尺寸线下方
            double titleY = minViewY - dimGapStep * 3.05 - 2.2 * textH;
            double titleHalfW = EstimateSimSunTextWidth(viewTitle, textH * 1.12) * 0.5;
            Point3d titlePt = new Point3d(viewBase.X + (minViewX + maxViewX) * 0.5 - titleHalfW, viewBase.Y + titleY, 0);
            AppendSimSunText(tr, ms, titlePt, viewTitle, textStyleId, textH * 1.12, LayerFrame);
        }

        /// <summary>
        /// 绘制正投影单个构件：支持曲线路径扫掠构件、端视真实型钢截面（H/C/L/Box/Pipe）以及侧视翼缘厚度线
        /// </summary>
        private static void DrawOrthographicPart2D(
            LineBatch batch,
            ProjectedPart2D projPart,
            Func<Point3d, Point2d> proj2d,
            Vector3d towardCamera)
        {
            var part = projPart.SourcePart;
            if (part == null)
            {
                batch.AddPolyline(projPart.Hull, true);
                return;
            }

            if(part.Section!=null && (part.Section.HasTaperedChannel||part.Section.HasRoundedTube))
            {
                // This service is a schematic hull-based HLR, not an ACIS hidden-line kernel.
                // Real end-view profile is supported below; other views must not use a false Tf feature line.
                var a=part.EndPt-part.StartPt;
                var a2=proj2d(part.EndPt)-proj2d(part.StartPt);
                if((part.PathPoints!=null&&part.PathPoints.Count>=2)||a.Length<1||a2.Length>=4)
                    throw new NotSupportedException("显式曲线截面仅支持真实截面端视；侧视/斜视需实体消隐，禁止直边示意替代。");
            }

            // 0. 旋转弧形卡箍/抱箍/弧形托板：正投影生成原生圆弧/整圆，侧视/斜视按真实三维弧面投影
            if (part.ArcMeta != null)
            {
                DrawArcMetaOrthographic(batch, part.ArcMeta, proj2d, towardCamera);
                return;
            }

            // 薄板在视图里按单线符号表达（制图惯例），比画出两条几乎重合的板边更清晰。
            if (projPart.ThinPlate)
            {
                double midX = (projPart.MinX + projPart.MaxX) * 0.5;
                double midY = (projPart.MinY + projPart.MaxY) * 0.5;
                if (projPart.MaxX - projPart.MinX >= projPart.MaxY - projPart.MinY)
                    batch.Add(new Point2d(projPart.MinX, midY), new Point2d(projPart.MaxX, midY));
                else
                    batch.Add(new Point2d(midX, projPart.MinY), new Point2d(midX, projPart.MaxY));
                return;
            }

            bool isPipe = part.Section != null && part.Section.Shape == SectionShapeType.PipeTube;
            if (isPipe && part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                DrawSweptPathMember2D(batch, part, proj2d);
                return;
            }


            // 1. 连续多段/曲线扫掠杆件（如螺旋盘梯、环形平台、弧形桁架、连续栏杆转角）：沿路径绘制双边轮廓线，绝不画全局凸包
            if (part.Section != null && !part.IsPlate &&
                part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                DrawSweptPathMember2D(batch, part, proj2d);
                return;
            }

            // 2. 直杆型钢构件：判断是否为端视截面或侧视带翼缘厚度线
            if (part.Section != null && !part.IsPlate)
            {
                Point2d s2 = proj2d(part.StartPt);
                Point2d e2 = proj2d(part.EndPt);
                Vector2d axis2d = e2 - s2;
                Vector3d axis3d = part.EndPt - part.StartPt;

                if (axis3d.Length > 1.0 && axis2d.Length < 4.0)
                {
                    // 端视截面（例如平面图中的立柱、立面图中的垂直横梁）：直接绘制真实型钢外轮廓（H型钢工字形、槽钢C形等）
                    SectionSolidBuilder.GetMemberAxes(axis3d, part.PreferredXDir, out Vector3d xDir, out Vector3d yDir, out _);
                    List<Point2d> outline = GetDrawingOutlinePoints(part.Section);
                    var endProfile2d = new List<Point2d>(outline.Count);
                    foreach (Point2d p2 in outline)
                    {
                        Point3d worldPt = part.StartPt + xDir * p2.X + yDir * p2.Y;
                        endProfile2d.Add(proj2d(worldPt));
                    }
                    batch.AddPolyline(endProfile2d, true);
                    if(part.Section.HasRoundedTube)
                    {
                        var inner=SectionSolidBuilder.GetProfilePreviewLoops(part.Section)[1];
                        var hole=new List<Point2d>();
                        foreach(var point in inner)hole.Add(proj2d(part.StartPt+xDir*point.X+yDir*point.Y));
                        batch.AddPolyline(hole,true);
                    }
                    return;
                }

                // 侧视/斜视直杆：绘制外轮廓 + 翼缘厚度特征线（展现真实 H 型钢 / 槽钢双翼缘线）
                batch.AddPolyline(projPart.Hull, true);

                if (axis3d.Length > 20.0 && axis2d.Length > 20.0 &&
                    (part.Section.ShapeType == SectionShapeType.HBeam ||
                     part.Section.ShapeType == SectionShapeType.Channel))
                {
                    SectionSolidBuilder.GetMemberAxes(axis3d, part.PreferredXDir, out Vector3d xDir, out Vector3d yDir, out _);
                    Vector2d yDir2d = proj2d(Point3d.Origin + yDir) - proj2d(Point3d.Origin);
                    if (yDir2d.Length > 0.65)
                    {
                        double halfInner = Math.Max(4.0, part.Section.H * 0.5 - part.Section.Tf);
                        foreach (double sign in new[] { -1.0, 1.0 })
                        {
                            Point2d a = proj2d(part.StartPt + yDir * (sign * halfInner));
                            Point2d b = proj2d(part.EndPt + yDir * (sign * halfInner));
                            batch.Add(a, b);
                        }
                    }
                }
                return;
            }

            // 3. 钢板与其它实心件
            batch.AddPolyline(projPart.Hull, true);
        }

        private static double NormalizePosAngle(double rad)
        {
            double twoPi = Math.PI * 2.0;
            double v = rad % twoPi;
            return v < 0.0 ? v + twoPi : v;
        }

        private static void GetArcMetaFrame(
            SteelStructureBuilder.ArcCurveMeta meta,
            out Vector3d x, out Vector3d y, out Vector3d z)
        {
            z = meta.AxisNormal.Length > 1e-6 ? meta.AxisNormal.GetNormal() : -Vector3d.YAxis;
            Vector3d rawX = meta.ZeroAngleDir.Length > 1e-6 ? meta.ZeroAngleDir : Vector3d.XAxis;
            Vector3d orthoX = rawX - z * rawX.DotProduct(z);
            if (orthoX.Length < 1e-6)
                orthoX = Math.Abs(z.Z) < 0.9 ? z.CrossProduct(Vector3d.ZAxis) : z.CrossProduct(Vector3d.XAxis);
            x = orthoX.GetNormal();
            y = z.CrossProduct(x).GetNormal();
        }

        private static List<Point3d> SampleArcMeta3dBoundaryPoints(SteelStructureBuilder.ArcCurveMeta meta, int steps)
        {
            GetArcMetaFrame(meta, out Vector3d x, out Vector3d y, out Vector3d z);
            double halfW = Math.Max(1.0, meta.WidthAlongAxis * 0.5);
            int n = Math.Max(8, steps);
            var pts = new List<Point3d>((n + 1) * 4);
            for (int i = 0; i <= n; i++)
            {
                double a = meta.StartAngleRad + meta.SweepAngleRad * i / n;
                Vector3d dir = x * Math.Cos(a) + y * Math.Sin(a);
                Point3d pOut = meta.Center + dir * meta.OuterRadius;
                Point3d pIn = meta.Center + dir * meta.InnerRadius;
                pts.Add(pOut + z * halfW);
                pts.Add(pOut - z * halfW);
                pts.Add(pIn + z * halfW);
                pts.Add(pIn - z * halfW);
            }
            return pts;
        }

        private static void DrawArcMetaOrthographic(
            LineBatch batch,
            SteelStructureBuilder.ArcCurveMeta meta,
            Func<Point3d, Point2d> proj2d,
            Vector3d towardCamera)
        {
            GetArcMetaFrame(meta, out Vector3d x, out Vector3d y, out Vector3d z);
            Vector3d cam = towardCamera.Length > 1e-6 ? towardCamera.GetNormal() : Vector3d.ZAxis;
            double align = Math.Abs(z.DotProduct(cam));

            // 1. 正对弧面（如门式/悬臂/单杆支架正立面）：按建模半径直接输出原生 AutoCAD Arc/Circle
            if (align > 0.96)
            {
                Point2d c2 = proj2d(meta.Center);
                if (meta.IsFullCircle)
                {
                    batch.AddArc(c2, meta.OuterRadius, 0.0, Math.PI * 2.0, true);
                    batch.AddArc(c2, meta.InnerRadius, 0.0, Math.PI * 2.0, true);
                    return;
                }

                double aStart = meta.StartAngleRad;
                double aMid = meta.StartAngleRad + meta.SweepAngleRad * 0.5;
                double aEnd = meta.StartAngleRad + meta.SweepAngleRad;

                Point2d p0 = proj2d(meta.Center + (x * Math.Cos(aStart) + y * Math.Sin(aStart)) * meta.OuterRadius);
                Point2d pMid = proj2d(meta.Center + (x * Math.Cos(aMid) + y * Math.Sin(aMid)) * meta.OuterRadius);
                Point2d p1 = proj2d(meta.Center + (x * Math.Cos(aEnd) + y * Math.Sin(aEnd)) * meta.OuterRadius);

                double ang0 = Math.Atan2(p0.Y - c2.Y, p0.X - c2.X);
                double angMid = Math.Atan2(pMid.Y - c2.Y, pMid.X - c2.X);
                double ang1 = Math.Atan2(p1.Y - c2.Y, p1.X - c2.X);

                double ccwMid = NormalizePosAngle(angMid - ang0);
                double ccwEnd = NormalizePosAngle(ang1 - ang0);
                double sa = ccwMid <= ccwEnd ? ang0 : ang1;
                double ea = ccwMid <= ccwEnd ? ang1 : ang0;

                batch.AddArc(c2, meta.OuterRadius, sa, ea, false);
                batch.AddArc(c2, meta.InnerRadius, sa, ea, false);

                Point2d p0In = proj2d(meta.Center + (x * Math.Cos(aStart) + y * Math.Sin(aStart)) * meta.InnerRadius);
                Point2d p1In = proj2d(meta.Center + (x * Math.Cos(aEnd) + y * Math.Sin(aEnd)) * meta.InnerRadius);
                batch.Add(p0In, p0);
                batch.Add(p1In, p1);
                return;
            }

            // 2. 侧面/俯视垂直于弧面（如侧立面/平面图）：沿实际宽度与弧径包络绘制干净的带状投影
            if (align < 0.05)
            {
                double halfW = Math.Max(1.0, meta.WidthAlongAxis * 0.5);
                Point2d c0 = proj2d(meta.Center);
                Point2d cz = proj2d(meta.Center + z * halfW);
                Vector2d z2 = cz - c0;
                if (z2.Length > 1e-4)
                {
                    Vector2d zDir = z2 / z2.Length;
                    Vector2d uDir = new Vector2d(-zDir.Y, zDir.X);
                    double minU = double.MaxValue, maxU = double.MinValue;
                    const int samples = 36;
                    for (int i = 0; i <= samples; i++)
                    {
                        double a = meta.StartAngleRad + meta.SweepAngleRad * i / samples;
                        Vector3d dir = x * Math.Cos(a) + y * Math.Sin(a);
                        foreach (double rr in new[] { meta.OuterRadius, meta.InnerRadius })
                        {
                            Point2d q = proj2d(meta.Center + dir * rr);
                            double u = (q - c0).DotProduct(uDir);
                            if (u < minU) minU = u;
                            if (u > maxU) maxU = u;
                        }
                    }
                    if (maxU > minU + 1e-3)
                    {
                        Point2d pA = c0 + uDir * minU - z2;
                        Point2d pB = c0 + uDir * maxU - z2;
                        Point2d pC = c0 + uDir * maxU + z2;
                        Point2d pD = c0 + uDir * minU + z2;
                        batch.AddPolyline(new[] { pA, pB, pC, pD }, true);
                        return;
                    }
                }
            }

            // 3. 斜交正投影：按三维双面弧线平滑投影
            DrawArcMetaIsometric(batch, meta, proj2d);
        }

        private static void DrawArcMetaIsometric(
            LineBatch batch,
            SteelStructureBuilder.ArcCurveMeta meta,
            Func<Point3d, Point2d> proj2d)
        {
            GetArcMetaFrame(meta, out Vector3d x, out Vector3d y, out Vector3d z);
            int segs = meta.IsFullCircle ? 48 : 32;

            if (meta.IsCircularTube)
            {
                double midR = (meta.InnerRadius + meta.OuterRadius) * 0.5;
                double tubeR = Math.Max(1.0, (meta.OuterRadius - meta.InnerRadius) * 0.5);
                var center2d = new List<Point2d>(segs + 1);
                for (int i = 0; i <= segs; i++)
                {
                    double a = meta.StartAngleRad + meta.SweepAngleRad * i / segs;
                    Point3d p3 = meta.Center + (x * Math.Cos(a) + y * Math.Sin(a)) * midR;
                    center2d.Add(proj2d(p3));
                }

                var leftEdge = new List<Point2d>(center2d.Count);
                var rightEdge = new List<Point2d>(center2d.Count);
                for (int i = 0; i < center2d.Count; i++)
                {
                    Vector2d dir;
                    if (i == 0) dir = center2d[1] - center2d[0];
                    else if (i == center2d.Count - 1) dir = center2d[i] - center2d[i - 1];
                    else dir = center2d[i + 1] - center2d[i - 1];

                    Vector2d n = dir.Length > 1e-4
                        ? new Vector2d(-dir.Y / dir.Length, dir.X / dir.Length)
                        : new Vector2d(0, 1);
                    leftEdge.Add(center2d[i] + n * tubeR);
                    rightEdge.Add(center2d[i] - n * tubeR);
                }

                batch.AddPolyline(leftEdge, meta.IsFullCircle);
                batch.AddPolyline(rightEdge, meta.IsFullCircle);
                if (!meta.IsFullCircle && leftEdge.Count >= 2)
                {
                    batch.Add(leftEdge[0], rightEdge[0]);
                    int last = leftEdge.Count - 1;
                    batch.Add(leftEdge[last], rightEdge[last]);
                }
                return;
            }

            double halfW = Math.Max(1.0, meta.WidthAlongAxis * 0.5);
            var frontOut = new List<Point2d>(segs + 1);
            var backOut = new List<Point2d>(segs + 1);
            var frontIn = new List<Point2d>(segs + 1);
            var backIn = new List<Point2d>(segs + 1);

            for (int i = 0; i <= segs; i++)
            {
                double a = meta.StartAngleRad + meta.SweepAngleRad * i / segs;
                Vector3d dir = x * Math.Cos(a) + y * Math.Sin(a);
                Point3d pOut = meta.Center + dir * meta.OuterRadius;
                Point3d pIn = meta.Center + dir * meta.InnerRadius;
                frontOut.Add(proj2d(pOut + z * halfW));
                backOut.Add(proj2d(pOut - z * halfW));
                frontIn.Add(proj2d(pIn + z * halfW));
                backIn.Add(proj2d(pIn - z * halfW));
            }

            batch.AddPolyline(frontOut, meta.IsFullCircle);
            batch.AddPolyline(backOut, meta.IsFullCircle);
            batch.AddPolyline(frontIn, meta.IsFullCircle);
            batch.AddPolyline(backIn, meta.IsFullCircle);

            if (!meta.IsFullCircle && frontOut.Count >= 2)
            {
                int last = frontOut.Count - 1;
                batch.Add(frontIn[0], frontOut[0]);
                batch.Add(backIn[0], backOut[0]);
                batch.Add(frontOut[0], backOut[0]);
                batch.Add(frontIn[0], backIn[0]);

                batch.Add(frontIn[last], frontOut[last]);
                batch.Add(backIn[last], backOut[last]);
                batch.Add(frontOut[last], backOut[last]);
                batch.Add(frontIn[last], backIn[last]);
            }
        }

        private static void DrawSweptPathMember2D(
            LineBatch batch,
            SteelStructureBuilder.SolidMemberPart part,
            Func<Point3d, Point2d> proj2d)
        {
            IList<Point3d> path = part.PathPoints;
            if (path == null || path.Count < 2) return;

            double halfR = Math.Max(12.0, Math.Max(part.Section.H, part.Section.B) * 0.5);
            var center2d = new List<Point2d>(path.Count);
            foreach (Point3d pt in path)
                center2d.Add(proj2d(pt));

            var leftEdge = new List<Point2d>(center2d.Count);
            var rightEdge = new List<Point2d>(center2d.Count);

            for (int i = 0; i < center2d.Count; i++)
            {
                Vector2d dir;
                if (i == 0) dir = center2d[1] - center2d[0];
                else if (i == center2d.Count - 1) dir = center2d[i] - center2d[i - 1];
                else dir = center2d[i + 1] - center2d[i - 1];

                Vector2d n = dir.Length > 1e-3
                    ? new Vector2d(-dir.Y / dir.Length, dir.X / dir.Length)
                    : new Vector2d(0, 1);

                leftEdge.Add(center2d[i] + n * halfR);
                rightEdge.Add(center2d[i] - n * halfR);
            }

            batch.AddPolyline(leftEdge, false);
            batch.AddPolyline(rightEdge, false);
            if (leftEdge.Count >= 2)
            {
                batch.Add(leftEdge[0], rightEdge[0]);
                int last = leftEdge.Count - 1;
                batch.Add(leftEdge[last], rightEdge[last]);
            }
        }

        /// <summary>
        /// 计算正立面、侧立面、平面图的设计轴线与构件详细刻度（涵盖柱距、分层标高、护栏、斜梯与区域组合，排列整齐不省略）。
        /// </summary>
        private static void GetDesignDimensionTicks(
            SteelStructureParams p,
            List<SteelStructureBuilder.SolidMemberPart> parts3d,
            Func<Point3d, Point2d> proj2d,
            double minViewX, double maxViewX,
            double minViewY, double maxViewY,
            bool isFrontView, bool isSideView, bool isPlanView,
            bool overallOnly,
            double textH,
            out List<double> xTicks,
            out List<double> yTicks)
        {
            xTicks = new List<double>();
            yTicks = new List<double>();

            // 1. 从三维主构件中自动提取真实的柱轴线与梁/平台标高刻度（保证组合体、区域组合及各类复杂构件尺寸详尽无遗漏）
            if (parts3d != null && parts3d.Count > 0 && proj2d != null)
            {
                foreach (var part in parts3d)
                {
                    if (part == null) continue;
                    string role = part.RoleName ?? string.Empty;
                    bool isRailOrStep = role.Contains("踏步") || role.Contains("梯扶手") || role.Contains("梯中横杆") || role.Contains("护栏立柱");
                    if (isRailOrStep) continue;

                    Vector3d axis = part.EndPt - part.StartPt;
                    double axisLen = axis.Length;
                    if (!part.IsPlate && axisLen > 120.0)
                    {
                        Point2d p0 = proj2d(part.StartPt);
                        Point2d p1 = proj2d(part.EndPt);
                        // 视图内竖直杆件（如立柱）提供精确 X 轴刻度
                        if (Math.Abs(p1.X - p0.X) < 15.0 && Math.Abs(p1.Y - p0.Y) > 150.0)
                        {
                            xTicks.Add(Math.Round((p0.X + p1.X) * 0.5));
                            if (!isPlanView)
                            {
                                yTicks.Add(Math.Round(Math.Min(p0.Y, p1.Y)));
                                yTicks.Add(Math.Round(Math.Max(p0.Y, p1.Y)));
                            }
                        }
                        // 视图内水平杆件（如主梁、横梁、吊车梁、扶手顶杆）提供精确 Y 标高/轴线刻度
                        if (Math.Abs(p1.Y - p0.Y) < 15.0 && Math.Abs(p1.X - p0.X) > 150.0)
                        {
                            yTicks.Add(Math.Round((p0.Y + p1.Y) * 0.5));
                            xTicks.Add(Math.Round(Math.Min(p0.X, p1.X)));
                            xTicks.Add(Math.Round(Math.Max(p0.X, p1.X)));
                        }
                    }
                    else if (part.IsPlate && (role.Contains("平台") || role.Contains("花纹")))
                    {
                        Point2d pc = proj2d(part.EndPt);
                        if (!isPlanView) yTicks.Add(Math.Round(pc.Y));
                    }
                }
            }

            if (overallOnly || p == null)
            {
                // 组合体模式：跳过单构件参数回退，但保留下方 CleanSortedTicks 排序与容差去重！
                // 仅当提取的轴线刻度不足 2 条时才回退为外包边线，绝不把外包边线混入已有轴网中。
                double minTickGapOverall = Math.Max(80.0, textH * 1.45);
                xTicks = CleanSortedTicks(xTicks, minViewX, maxViewX, minTickGapOverall);
                yTicks = CleanSortedTicks(yTicks, minViewY, maxViewY, minTickGapOverall);
                return;
            }

            double span = Math.Max(p.Span, 250.0);
            double len = Math.Max(p.Length, 200.0);
            double h = Math.Max(p.Height, 250.0);
            double subH = Math.Max(p.SubHeight, 80.0);

            // 判断是否为以原点 (0,0) 为中心的回转/对称构件
            bool isCenteredXY =
                p.StructureType == ParametricStructureType.SpiralStair ||
                p.StructureType == ParametricStructureType.VesselSupport ||
                p.StructureType == ParametricStructureType.TowerCircularPlatform ||
                p.StructureType == ParametricStructureType.VerticalVesselSkirt ||
                p.StructureType == ParametricStructureType.PipeShoeSupport ||
                p.StructureType == ParametricStructureType.TankRoofHandrail;

            // 2. 补充精确设计轴网刻度 (xTicks)
            if (isFrontView || isPlanView)
            {
                if (isCenteredXY)
                {
                    double halfW = Math.Round((maxViewX - minViewX) * 0.5);
                    if (p.StructureType == ParametricStructureType.VerticalVesselSkirt ||
                        p.StructureType == ParametricStructureType.TankRoofHandrail ||
                        p.StructureType == ParametricStructureType.SpiralStair)
                    {
                        halfW = Math.Round(span * 0.5);
                    }
                    else if (p.StructureType == ParametricStructureType.TowerCircularPlatform)
                    {
                        halfW = Math.Round(span * 0.5 + len);
                    }
                    xTicks.Add(-halfW);
                    xTicks.Add(0.0);
                    xTicks.Add(halfW);
                }
                else
                {
                    int bays = 1;
                    if (p.StructureType == ParametricStructureType.MultiSpanPortalFrame)
                        bays = Math.Max(2, Math.Min(6, p.BayCount));
                    else if (p.StructureType == ParametricStructureType.PipeBridgeTruss)
                        bays = Math.Max(3, (int)Math.Round(span / Math.Max(h, 1500.0)));
                    else if (p.StructureType == ParametricStructureType.BracedFrame ||
                             p.StructureType == ParametricStructureType.RoofTruss)
                        bays = 2;

                    if (p.StructureType != ParametricStructureType.ColumnRowAssembly &&
                        p.StructureType != ParametricStructureType.PipeRackAssembly &&
                        p.StructureType != ParametricStructureType.StairAssembly)
                    {
                        for (int i = 0; i <= bays; i++)
                            xTicks.Add(Math.Round(i * (span / bays)));
                    }
                }
            }
            else if (isSideView)
            {
                if (isCenteredXY)
                {
                    double halfD = Math.Round((maxViewX - minViewX) * 0.5);
                    if (p.StructureType == ParametricStructureType.VerticalVesselSkirt ||
                        p.StructureType == ParametricStructureType.TankRoofHandrail ||
                        p.StructureType == ParametricStructureType.SpiralStair)
                    {
                        halfD = Math.Round(span * 0.5);
                    }
                    else if (p.StructureType == ParametricStructureType.VesselSupport ||
                             p.StructureType == ParametricStructureType.PipeShoeSupport)
                    {
                        halfD = Math.Round(len * 0.5);
                    }
                    xTicks.Add(-halfD);
                    xTicks.Add(halfD);
                }
                else if (p.StructureType == ParametricStructureType.SubstationGantryFrame)
                {
                    double halfSpread = Math.Max(len * 0.5, 650.0);
                    xTicks.Add(-Math.Round(halfSpread));
                    xTicks.Add(0.0);
                    xTicks.Add(Math.Round(halfSpread));
                }
                else if (maxViewX - minViewX > Math.Max(len * 0.65, 450.0) && minViewX >= -400.0 && maxViewX >= len * 0.8)
                {
                    if (p.StructureType == ParametricStructureType.MultiBaySpaceFrame)
                    {
                        xTicks.Add(0.0);
                        xTicks.Add(Math.Round(len * 0.5));
                        xTicks.Add(Math.Round(len));
                    }
                    else if (p.StructureType == ParametricStructureType.SpacePlatform)
                    {
                        xTicks.Add(0.0);
                        xTicks.Add(Math.Round(len / 3.0));
                        xTicks.Add(Math.Round(len * 2.0 / 3.0));
                        xTicks.Add(Math.Round(len));
                    }
                    else
                    {
                        xTicks.Add(0.0);
                        xTicks.Add(Math.Round(len));
                    }
                }
                else if (xTicks.Count < 2)
                {
                    xTicks.Add(Math.Round(minViewX));
                    xTicks.Add(Math.Round(maxViewX));
                }
            }

            // 3. 补充竖向设计轴网刻度 (yTicks)
            if (isPlanView)
            {
                if (isCenteredXY)
                {
                    double halfD = Math.Round((maxViewY - minViewY) * 0.5);
                    if (p.StructureType == ParametricStructureType.VerticalVesselSkirt ||
                        p.StructureType == ParametricStructureType.TankRoofHandrail ||
                        p.StructureType == ParametricStructureType.SpiralStair)
                    {
                        halfD = Math.Round(span * 0.5);
                    }
                    else if (p.StructureType == ParametricStructureType.TowerCircularPlatform)
                    {
                        halfD = Math.Round(span * 0.5 + len);
                    }
                    yTicks.Add(-halfD);
                    yTicks.Add(0.0);
                    yTicks.Add(halfD);
                }
                else if (p.StructureType == ParametricStructureType.SubstationGantryFrame)
                {
                    double halfSpread = Math.Max(len * 0.5, 650.0);
                    yTicks.Add(-Math.Round(halfSpread));
                    yTicks.Add(Math.Round(halfSpread));
                }
                else if (maxViewY - minViewY > Math.Max(len * 0.65, 450.0) && minViewY >= -400.0 && maxViewY >= len * 0.8)
                {
                    if (p.StructureType == ParametricStructureType.MultiBaySpaceFrame)
                    {
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(len * 0.5));
                        yTicks.Add(Math.Round(len));
                    }
                    else if (p.StructureType == ParametricStructureType.SpacePlatform)
                    {
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(len / 3.0));
                        yTicks.Add(Math.Round(len * 2.0 / 3.0));
                        yTicks.Add(Math.Round(len));
                    }
                    else if (yTicks.Count < 2)
                    {
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(len));
                    }
                }
                else if (yTicks.Count < 2)
                {
                    yTicks.Add(Math.Round(minViewY));
                    yTicks.Add(Math.Round(maxViewY));
                }
            }
            else
            {
                // 立面高度刻度（Z 方向）
                switch (p.StructureType)
                {
                    case ParametricStructureType.DoubleTierFrame:
                    case ParametricStructureType.MultiBaySpaceFrame:
                    case ParametricStructureType.BracedFrame:
                    case ParametricStructureType.CrossBracingFrame:
                    case ParametricStructureType.ColumnRowAssembly:
                    {
                        double midZ = Math.Round(Math.Min(Math.Max(subH, 400.0), h - 300.0));
                        yTicks.Add(0.0);
                        if (midZ > 150.0 && midZ < h - 150.0) yTicks.Add(midZ);
                        yTicks.Add(Math.Round(h));
                        break;
                    }
                    case ParametricStructureType.RoofTruss:
                    {
                        double rise = Math.Max(subH, 600.0);
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(h));
                        yTicks.Add(Math.Round(h + rise));
                        break;
                    }
                    case ParametricStructureType.SpacePlatform:
                    case ParametricStructureType.PlatformAssembly:
                    case ParametricStructureType.CantileverWalkway:
                    case ParametricStructureType.StraightStair:
                    case ParametricStructureType.StairAssembly:
                    {
                        double railH = Math.Max(subH, 1000.0);
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(h));
                        yTicks.Add(Math.Round(h + railH));
                        break;
                    }
                    case ParametricStructureType.SafetyCagedLadder:
                    {
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(h));
                        yTicks.Add(Math.Round(h + 1100.0));
                        break;
                    }
                    case ParametricStructureType.SpiralStair:
                    {
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(h));
                        yTicks.Add(Math.Round(h + 1050.0));
                        break;
                    }
                    case ParametricStructureType.SubstationGantryFrame:
                    {
                        double rodH = Math.Max(subH, 1500.0);
                        yTicks.Add(0.0);
                        yTicks.Add(Math.Round(h));
                        yTicks.Add(Math.Round(h + rodH));
                        break;
                    }
                    default:
                    {
                        if (Math.Abs(minViewY) < 80.0 && Math.Abs(maxViewY - h) < 200.0)
                        {
                            yTicks.Add(0.0);
                            yTicks.Add(Math.Round(h));
                        }
                        else if (yTicks.Count < 2)
                        {
                            yTicks.Add(Math.Round(minViewY));
                            yTicks.Add(Math.Round(maxViewY));
                        }
                        break;
                    }
                }
            }

            // 过滤过近刻度，确保相邻尺寸数字排列整齐、互不重叠
            double minTickGap = Math.Max(80.0, textH * 1.45);
            xTicks = CleanSortedTicks(xTicks, minViewX, maxViewX, minTickGap);
            yTicks = CleanSortedTicks(yTicks, minViewY, maxViewY, minTickGap);
        }

        private static List<double> CleanSortedTicks(List<double> raw, double minBound, double maxBound, double minGap)
        {
            double pad = 25.0;
            var sorted = raw
                .Where(v => v >= minBound - pad && v <= maxBound + pad)
                .OrderBy(v => v)
                .ToList();
            if (sorted.Count < 2)
            {
                return new List<double> { Math.Round(minBound), Math.Round(maxBound) };
            }

            var clean = new List<double> { sorted[0] };
            double lastVal = sorted[sorted.Count - 1];
            for (int i = 1; i < sorted.Count - 1; i++)
            {
                double v = sorted[i];
                if (v - clean[clean.Count - 1] >= minGap && lastVal - v >= minGap)
                    clean.Add(v);
            }
            if (lastVal - clean[clean.Count - 1] >= 20.0)
                clean.Add(lastVal);

            if (clean.Count < 2)
            {
                clean.Clear();
                clean.Add(Math.Round(minBound));
                clean.Add(Math.Round(maxBound));
            }
            return clean;
        }

        /// <summary>
        /// 平面图轴网：仅在构件附近确有轴网时，按裁剪结果绘制轴线，并在上端/右端绘制轴号气泡。
        /// </summary>
        private static void DrawAxisGridPlan(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            AxisGridDetailPlan plan,
            double textH,
            ObjectId textStyleId)
        {
            if (plan == null || plan.IsEmpty) return;

            double span = Math.Max(plan.MaxX - plan.MinX, plan.MaxY - plan.MinY);
            double radius = Math.Min(2.2 * textH, Math.Max(textH * 0.9, span * 0.08));
            double labelHeight = textH * 0.82;

            foreach (AxisGridDetailLine line in plan.Lines)
            {
                AppendLine2D(
                    tr, ms, viewBase,
                    line.X1, line.Y1, line.X2, line.Y2,
                    AxisGridBuilder.LayerName);

                if (string.IsNullOrWhiteSpace(line.Text)) continue;

                var centers = new List<Tuple<double, double>>();
                if (line.IsVertical)
                {
                    double topY = Math.Max(line.Y1, line.Y2) - radius;
                    double bottomY = Math.Min(line.Y1, line.Y2) + radius;
                    centers.Add(Tuple.Create(line.X1, topY));
                    if (Math.Abs(topY - bottomY) > radius * 1.2)
                        centers.Add(Tuple.Create(line.X1, bottomY));
                }
                else
                {
                    double rightX = Math.Max(line.X1, line.X2) - radius;
                    double leftX = Math.Min(line.X1, line.X2) + radius;
                    centers.Add(Tuple.Create(rightX, line.Y1));
                    if (Math.Abs(rightX - leftX) > radius * 1.2)
                        centers.Add(Tuple.Create(leftX, line.Y1));
                }

                foreach (var center in centers)
                {
                    double cx = center.Item1;
                    double cy = center.Item2;
                    var circle = new Circle(
                        new Point3d(viewBase.X + cx, viewBase.Y + cy, 0),
                        Vector3d.ZAxis,
                        radius);
                    circle.SetDatabaseDefaults(ms.Database);
                    circle.Layer = AxisGridBuilder.LayerName;
                    circle.ColorIndex = 256;
                    // 轴号圆圈按国标应为细实线，不随轴网点划线断开
                    circle.Linetype = "Continuous";
                    ms.AppendEntity(circle);
                    tr.AddNewlyCreatedDBObject(circle, true);

                    AppendCenteredSimSunText(
                        tr, ms,
                        new Point3d(viewBase.X + cx, viewBase.Y + cy, 0),
                        line.Text,
                        textStyleId, labelHeight, AxisGridBuilder.LayerName);
                }
            }
        }

        /// <summary>新 DWG / 批量出图时，轴网仍从当前模型空间数据库读取。</summary>
        private static Database ResolveAxisGridSourceDatabase(Database fallback)
        {
            Database active = Autodesk.AutoCAD.ApplicationServices.Application
                .DocumentManager.MdiActiveDocument?.Database;
            return active ?? fallback;
        }

        private static ViewBounds TransformBounds(ViewBounds bounds, Matrix3d matrix)
        {
            var result = new ViewBounds
            {
                MinX = double.MaxValue,
                MaxX = double.MinValue,
                MinY = double.MaxValue,
                MaxY = double.MinValue
            };

            Point3d[] corners =
            {
                new Point3d(bounds.MinX, bounds.MinY, 0),
                new Point3d(bounds.MaxX, bounds.MinY, 0),
                new Point3d(bounds.MinX, bounds.MaxY, 0),
                new Point3d(bounds.MaxX, bounds.MaxY, 0)
            };
            foreach (Point3d corner in corners)
            {
                Point3d p = corner.TransformBy(matrix);
                result.MinX = Math.Min(result.MinX, p.X);
                result.MaxX = Math.Max(result.MaxX, p.X);
                result.MinY = Math.Min(result.MinY, p.Y);
                result.MaxY = Math.Max(result.MaxY, p.Y);
            }
            return result;
        }

        private static void DrawStructuralAxisLines(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            double minViewX, double maxViewX,
            double minViewY, double maxViewY,
            List<double> xTicks,
            List<double> yTicks,
            bool isPlanView,
            double textH,
            ObjectId textStyleId)
        {
            double ext = 1.6 * textH;
            double bubbleR = 1.5 * textH;
            double bubbleLabelH = textH * 0.72;

            // 竖向结构柱中心轴线（若仅有一根单柱外包线，仅画中心单条红轴线避免左右外边线重影）
            if (xTicks != null && xTicks.Count >= 2)
            {
                bool isSingleMemberBounds = xTicks.Count == 2 &&
                    (xTicks[1] - xTicks[0]) < 450.0 &&
                    Math.Abs((maxViewX - minViewX) - (xTicks[1] - xTicks[0])) < 35.0;
                if (isSingleMemberBounds)
                {
                    double midX = (xTicks[0] + xTicks[1]) * 0.5;
                    AppendLine2D(tr, ms, viewBase, midX, minViewY - ext, midX, maxViewY + ext, LayerAxis);
                    DrawDetailAxisBubble(tr, ms, viewBase, midX, maxViewY + ext + bubbleR, bubbleR,
                        "1", textStyleId, bubbleLabelH);
                }
                else
                {
                    for (int i = 0; i < xTicks.Count; i++)
                    {
                        double x = xTicks[i];
                        AppendLine2D(tr, ms, viewBase, x, minViewY - ext, x, maxViewY + ext, LayerAxis);
                        // 轴号气泡置于顶部，避开底部三道尺寸链
                        DrawDetailAxisBubble(tr, ms, viewBase, x, maxViewY + ext + bubbleR, bubbleR,
                            (i + 1).ToString(CultureInfo.InvariantCulture), textStyleId, bubbleLabelH);
                    }
                }
            }

            // 水平标高轴线 / 平面横向轴线
            if (yTicks != null && yTicks.Count >= 2)
            {
                if (isPlanView)
                {
                    for (int i = 0; i < yTicks.Count; i++)
                    {
                        double y = yTicks[i];
                        AppendLine2D(tr, ms, viewBase, minViewX - ext, y, maxViewX + ext, y, LayerAxis);
                        // 平面横向轴号气泡置于右侧，避开左侧竖向尺寸链
                        string lbl = i < 26 ? ((char)('A' + i)).ToString() : ("A" + (i + 1).ToString(CultureInfo.InvariantCulture));
                        DrawDetailAxisBubble(tr, ms, viewBase, maxViewX + ext + bubbleR, y, bubbleR,
                            lbl, textStyleId, bubbleLabelH);
                    }
                }
                else
                {
                    // 立面图绘制地面基准线与中间层标高中心线
                    AppendLine2D(tr, ms, viewBase, minViewX - ext, yTicks[0], maxViewX + ext, yTicks[0], LayerAxis);
                    for (int i = 1; i < yTicks.Count - 1; i++)
                    {
                        AppendLine2D(tr, ms, viewBase, minViewX - ext * 0.6, yTicks[i], maxViewX + ext * 0.6, yTicks[i], LayerAxis);
                    }
                }
            }
        }

        private static void DrawDetailAxisBubble(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            double cx, double cy, double radius,
            string label,
            ObjectId textStyleId,
            double labelH)
        {
            var circle = new Circle(new Point3d(viewBase.X + cx, viewBase.Y + cy, 0), Vector3d.ZAxis, radius);
            circle.SetDatabaseDefaults(ms.Database);
            circle.Layer = LayerAxis;
            circle.Linetype = "Continuous";
            ms.AppendEntity(circle);
            tr.AddNewlyCreatedDBObject(circle, true);
            AppendCenteredSimSunText(
                tr, ms,
                new Point3d(viewBase.X + cx, viewBase.Y + cy, 0),
                label ?? string.Empty, textStyleId, labelH, LayerAxis);
        }

        private static void AddAccurateDimensions(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            double minViewX, double maxViewX,
            double minViewY, double maxViewY,
            List<double> xTicks,
            List<double> yTicks,
            ObjectId dimStyleId,
            double textH,
            double dimGapStep)
        {
            // 1. 底部水平尺寸标注（三道等距整齐排列：第一道分跨链式尺寸；第二道轴线总跨；第三道外包总宽）
            if (xTicks != null && xTicks.Count >= 2 && (xTicks[xTicks.Count - 1] - xTicks[0]) >= 5.0)
            {
                double yAnchor = minViewY;
                double yTier1 = viewBase.Y + minViewY - dimGapStep * 1.0;
                double yTier2 = viewBase.Y + minViewY - dimGapStep * 1.95;
                double yTier3 = viewBase.Y + minViewY - dimGapStep * 2.90;
                bool hasSubBays = xTicks.Count > 2 && (xTicks[xTicks.Count - 1] - xTicks[0]) >= textH * 4.5;

                if (hasSubBays)
                {
                    for (int i = 0; i < xTicks.Count - 1; i++)
                    {
                        double x0 = xTicks[i];
                        double x1 = xTicks[i + 1];
                        AppendLinearDim(tr, ms,
                            new Point3d(viewBase.X + x0, viewBase.Y + yAnchor, 0),
                            new Point3d(viewBase.X + x1, viewBase.Y + yAnchor, 0),
                            new Point3d(viewBase.X + (x0 + x1) * 0.5, yTier1, 0),
                            0.0, dimStyleId, textH);
                    }
                }

                double xStart = xTicks[0];
                double xEnd = xTicks[xTicks.Count - 1];
                double totalY = hasSubBays ? yTier2 : yTier1;
                AppendLinearDim(tr, ms,
                    new Point3d(viewBase.X + xStart, viewBase.Y + yAnchor, 0),
                    new Point3d(viewBase.X + xEnd, viewBase.Y + yAnchor, 0),
                    new Point3d(viewBase.X + (xStart + xEnd) * 0.5, totalY, 0),
                    0.0, dimStyleId, textH);

                // 若外包总宽明显大于轴线总宽（如悬挑梁、底板、斜梯），增标最外层总外包尺寸
                if (Math.Abs((maxViewX - minViewX) - (xEnd - xStart)) >= 35.0)
                {
                    double outerY = hasSubBays ? yTier3 : yTier2;
                    AppendLinearDim(tr, ms,
                        new Point3d(viewBase.X + minViewX, viewBase.Y + yAnchor, 0),
                        new Point3d(viewBase.X + maxViewX, viewBase.Y + yAnchor, 0),
                        new Point3d(viewBase.X + (minViewX + maxViewX) * 0.5, outerY, 0),
                        0.0, dimStyleId, textH);
                }
            }

            // 2. 左侧竖向尺寸标注（三道等距整齐排列：第一道分层/分跨链式尺寸；第二道轴线总高/深；第三道外包总高/深）
            if (yTicks != null && yTicks.Count >= 2 && (yTicks[yTicks.Count - 1] - yTicks[0]) >= 5.0)
            {
                double xAnchor = minViewX;
                double xTier1 = viewBase.X + minViewX - dimGapStep * 1.0;
                double xTier2 = viewBase.X + minViewX - dimGapStep * 1.95;
                double xTier3 = viewBase.X + minViewX - dimGapStep * 2.90;
                bool hasSubTiers = yTicks.Count > 2;

                if (hasSubTiers)
                {
                    for (int i = 0; i < yTicks.Count - 1; i++)
                    {
                        double y0 = yTicks[i];
                        double y1 = yTicks[i + 1];
                        AppendLinearDim(tr, ms,
                            new Point3d(viewBase.X + xAnchor, viewBase.Y + y0, 0),
                            new Point3d(viewBase.X + xAnchor, viewBase.Y + y1, 0),
                            new Point3d(xTier1, viewBase.Y + (y0 + y1) * 0.5, 0),
                            Math.PI * 0.5, dimStyleId, textH);
                    }
                }

                double yStart = yTicks[0];
                double yEnd = yTicks[yTicks.Count - 1];
                double totalX = hasSubTiers ? xTier2 : xTier1;
                AppendLinearDim(tr, ms,
                    new Point3d(viewBase.X + xAnchor, viewBase.Y + yStart, 0),
                    new Point3d(viewBase.X + xAnchor, viewBase.Y + yEnd, 0),
                    new Point3d(totalX, viewBase.Y + (yStart + yEnd) * 0.5, 0),
                    Math.PI * 0.5, dimStyleId, textH);

                if (Math.Abs((maxViewY - minViewY) - (yEnd - yStart)) >= 35.0)
                {
                    double outerX = hasSubTiers ? xTier3 : xTier2;
                    AppendLinearDim(tr, ms,
                        new Point3d(viewBase.X + xAnchor, viewBase.Y + minViewY, 0),
                        new Point3d(viewBase.X + xAnchor, viewBase.Y + maxViewY, 0),
                        new Point3d(outerX, viewBase.Y + (minViewY + maxViewY) * 0.5, 0),
                        Math.PI * 0.5, dimStyleId, textH);
                }
            }
        }

        /// <summary>
        /// 西南等轴测三维特征图：全实线清晰展现三维棱边与曲线路径，且仅在左右两侧标注水平件号引线 (1, 2...)，与材料表 100% 对应！
        /// </summary>
        private static void DrawIsometricHlrView(
            Transaction tr,
            BlockTableRecord ms,
            SteelStructureParams p,
            List<SteelStructureBuilder.SolidMemberPart> parts3d,
            List<MemberPartBillItem> billItems,
            Dictionary<string, int> roleToPartNo,
            Point3d isoBase,
            DrawingGenerationOptions options,
            ObjectId textStyleId,
            double textH,
            bool drawLeaders = true,
            ManifoldHlrCliClient.HlrView2D manifoldView = null,
            AsdkHlrNativeClient nativeHlr = null,
            List<Entity> sourceSolids = null,
            bool includeHidden = false)
        {
            Func<Point3d, Point2d> isoProj = IsoProject;

            double minIsoX = double.MaxValue, maxIsoX = double.MinValue;
            double minIsoY = double.MaxValue, maxIsoY = double.MinValue;

            var isoParts = new List<IsoPart2D>();
            var partExtents = new List<KeyValuePair<SteelStructureBuilder.SolidMemberPart, Extents3d>>();
            foreach (var item in parts3d)
            {
                if (item?.Solid == null || item.Solid.IsDisposed) continue;
                try { partExtents.Add(new KeyValuePair<SteelStructureBuilder.SolidMemberPart, Extents3d>(item, item.Solid.GeometricExtents)); }
                catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent2.Message); }
            }

            foreach (var part in parts3d)
            {
                if (part.Solid == null) continue;
                try
                {
                    List<Point2d> samplePts = GetPartProjectedSamplePoints(part, isoProj);
                    if (samplePts.Count < 3) continue;
                    List<Point2d> hull = ConvexHull(samplePts);
                    if (hull.Count < 3) continue;

                    double minX = samplePts.Min(pt => pt.X);
                    double maxX = samplePts.Max(pt => pt.X);
                    double minY = samplePts.Min(pt => pt.Y);
                    double maxY = samplePts.Max(pt => pt.Y);

                    Extents3d ext = part.Solid.GeometricExtents;
                    Point3d center = ext.MinPoint + (ext.MaxPoint - ext.MinPoint) * 0.5;
                    // 观察者在 (-X,-Y,+Z) 方向：数值越小越远，按由远到近绘制。
                    double depth = TowardCameraDepth(center);

                    Point3d anchor3d;
                    if (part.PathPoints != null && part.PathPoints.Count >= 2)
                    {
                        anchor3d = part.PathPoints[part.PathPoints.Count / 2];
                    }
                    else
                    {
                        anchor3d = part.StartPt + (part.EndPt - part.StartPt) * 0.5;
                    }
                    Point2d anchor2d = isoProj(anchor3d);

                    int partNo = roleToPartNo.TryGetValue(PartKey(part), out int no) ? no : 0;
                    isoParts.Add(new IsoPart2D
                    {
                        SourcePart = part,
                        PartNo = partNo,
                        Hull = hull,
                        Anchor2D = anchor2d,
                        NearEndExposed = part.Section != null && !part.IsPlate &&
                            IsEndExposed(partExtents, part,
                                TowardCameraDepth(part.StartPt) >= TowardCameraDepth(part.EndPt)
                                    ? part.StartPt
                                    : part.EndPt),
                        MinX = minX,
                        MaxX = maxX,
                        MinY = minY,
                        MaxY = maxY,
                        Depth = depth
                    });

                    minIsoX = Math.Min(minIsoX, minX);
                    maxIsoX = Math.Max(maxIsoX, maxX);
                    minIsoY = Math.Min(minIsoY, minY);
                    maxIsoY = Math.Max(maxIsoY, maxY);
                }
                catch (System.Exception exSilent3) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent3.Message); }
            }

            if (isoParts.Count == 0)
            {
                minIsoX = 0; maxIsoX = p.Span;
                minIsoY = 0; maxIsoY = p.Height;
            }

            // 三维模型 → 轴测投影 → 平面压平：由远到近逐件入列，最后统一合并落笔。
            var isoBatch = new LineBatch();
            Vector3d isoCamera = new Vector3d(-1, -1, 1).GetNormal();
            foreach (IsoPart2D cur in isoParts.OrderBy(x => x.Depth))
            {
                DrawIsoMember2D(isoBatch, cur, isoProj, isoCamera);
            }
            // IsoProject 对 Z 轴保持 1:1 比例，相对正交等轴测投影恰好均匀放大 sqrt(3/2)
            double isoScaleToMatchProj = Math.Sqrt(1.5);
            bool emittedNativeIso = EmitNativeHlrView(
                tr, ms, nativeHlr, sourceSolids, isoBase, isoCamera, new Vector3d(0, 0, 1),
                includeHidden, "西南等轴测图", p?.Tag, postScale: isoScaleToMatchProj);
            if (!emittedNativeIso && !EmitManifoldHlrView(tr, ms, isoBase, manifoldView, minIsoX, maxIsoX, minIsoY, maxIsoY))
            {
                isoBatch.Emit(tr, ms, isoBase, textH);
            }

            if (drawLeaders && options.IncludeLeaderAnnotations && isoParts.Count > 0)
            {
                var allLocalPts = new List<Point2d>();
                foreach (var ip in isoParts)
                {
                    if (ip.Hull != null) allLocalPts.AddRange(ip.Hull);
                }
                List<Point2d> viewHullLocal = ConvexHull(allLocalPts);

                var leaderReqs = new List<LeaderRequest>();
                double cx = (minIsoX + maxIsoX) * 0.5;
                double diag = Math.Max(1.0, Math.Sqrt(
                    (maxIsoX - minIsoX) * (maxIsoX - minIsoX) +
                    (maxIsoY - minIsoY) * (maxIsoY - minIsoY)));

                // 收集所有已映射 PartNo 的构件组，同时补齐未直接命中但存在于 billItems 的件号
                var groupedByNo = isoParts
                    .Where(x => x.PartNo > 0)
                    .GroupBy(x => x.PartNo)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var targetPartNos = new SortedSet<int>(groupedByNo.Keys);
                if (billItems != null)
                {
                    foreach (var bi in billItems)
                    {
                        if (bi.PartNo > 0) targetPartNos.Add(bi.PartNo);
                    }
                }

                // 候选数少的件号优先选点，避免多根同类构件（如立柱/斜撑/主梁）全部扎堆到同一端跨
                var orderedPartNos = targetPartNos
                    .OrderBy(no => groupedByNo.TryGetValue(no, out var list) ? list.Count : int.MaxValue)
                    .ThenBy(no => no)
                    .ToList();

                double minDepth = isoParts.Min(x => x.Depth);
                double maxDepth = isoParts.Max(x => x.Depth);
                double depthSpan = Math.Max(1.0, maxDepth - minDepth);
                var chosenAnchors = new List<Point2d>();

                foreach (int partNo in orderedPartNos)
                {
                    IsoPart2D rep = null;
                    if (groupedByNo.TryGetValue(partNo, out List<IsoPart2D> candidates) && candidates.Count > 0)
                    {
                        double bestScore = double.NegativeInfinity;
                        foreach (var cand in candidates)
                        {
                            // 1) 离外包轮廓越近，引线越短且越不易穿越其它杆件
                            double distToEdge = DistanceToHullBoundary(cand.Anchor2D, viewHullLocal);
                            // 2) 与已选锚点保持分散，避免多条引线挤在同一区域
                            double minSep = chosenAnchors.Count == 0
                                ? diag * 0.25
                                : Math.Min(diag * 0.28, chosenAnchors.Min(a => a.GetDistanceTo(cand.Anchor2D)));
                            // 3) 优先选靠近观察者、外露清晰的构件
                            double depthNorm = (cand.Depth - minDepth) / depthSpan;

                            double score = minSep * 1.15 - distToEdge * 1.35 + depthNorm * (diag * 0.08);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                rep = cand;
                            }
                        }
                    }
                    else
                    {
                        rep = isoParts[(partNo - 1) % isoParts.Count];
                    }

                    chosenAnchors.Add(rep.Anchor2D);
                    int side = rep.Anchor2D.X >= cx ? 1 : 0;
                    leaderReqs.Add(new LeaderRequest
                    {
                        AnchorPt = new Point3d(isoBase.X + rep.Anchor2D.X, isoBase.Y + rep.Anchor2D.Y, 0),
                        LabelText = partNo.ToString(CultureInfo.InvariantCulture),
                        Side = side
                    });
                }

                var viewHullWorld = viewHullLocal
                    .Select(pt => new Point2d(isoBase.X + pt.X, isoBase.Y + pt.Y))
                    .ToList();

                PlaceCollisionFreeLeaders(
                    tr, ms, leaderReqs, viewHullWorld,
                    isoBase.X + minIsoX,
                    isoBase.X + maxIsoX,
                    isoBase.Y + minIsoY,
                    isoBase.Y + maxIsoY,
                    textStyleId, textH);
            }

            string isoTitle = "轴测图 (仅标件号)";
            double titleHalfW = EstimateSimSunTextWidth(isoTitle, textH * 1.12) * 0.5;
            Point3d titlePt = new Point3d(
                isoBase.X + (minIsoX + maxIsoX) * 0.5 - titleHalfW,
                isoBase.Y + minIsoY - 3.2 * textH,
                0);
            AppendSimSunText(
                tr, ms, titlePt,
                isoTitle,
                textStyleId, textH * 1.12, LayerFrame);
        }

        /// <summary>
        /// 绘制轴测图中单个三维构件的外轮廓、端部截面及纵向三维棱线
        /// </summary>
        private static void DrawIsoMember2D(
            LineBatch batch,
            IsoPart2D isoPart,
            Func<Point3d, Point2d> isoProj,
            Vector3d towardCamera)
        {
            var part = isoPart.SourcePart;
            if (part == null)
            {
                batch.AddPolyline(isoPart.Hull, true);
                return;
            }

            if (part.ArcMeta != null)
            {
                DrawArcMetaIsometric(batch, part.ArcMeta, isoProj);
                return;
            }

            bool isPipe = part.Section != null && part.Section.Shape == SectionShapeType.PipeTube;
            if (isPipe && part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                DrawSweptPathMember2D(batch, part, isoProj);
                return;
            }


            // 1. 曲线/多段扫掠构件：沿路径绘制平滑双轨轮廓
            if (part.Section != null && !part.IsPlate &&
                part.PathPoints != null && part.PathPoints.Count >= 2)
            {
                DrawSweptPathMember2D(batch, part, isoProj);
                return;
            }

            // 2. 直杆型钢构件：绘制外包轮廓 + 端部截面
            Vector3d axis = part.EndPt - part.StartPt;
            if (part.Section != null && !part.IsPlate && axis.Length > 1.0)
            {
                batch.AddPolyline(isoPart.Hull, true);

                // 圆钢管：轴测投影就是“两条外切母线 + 两端平滑圆弧”，只保留这一条纯净外轮廓。
                // 不再产生任何棱柱母线、端面切片圆环或相切接缝。
                if (part.Section.Shape == SectionShapeType.PipeTube) return;

                // 端部埋进其他构件（焊接接头）时不画端面，避免接头处堆叠出不存在的截面线。
                if (!isoPart.NearEndExposed) return;

                SectionSolidBuilder.GetMemberAxes(axis, part.PreferredXDir, out Vector3d xDir, out Vector3d yDir, out _);

                // 只画靠近观察者的那个端面，并且用真实型钢截面（H 形 / C 形 / 角钢 / 方矩管）而不是包围盒四边形
                Point3d nearEnd = TowardCameraDepth(part.StartPt) >= TowardCameraDepth(part.EndPt)
                    ? part.StartPt
                    : part.EndPt;

                List<Point2d> outline = GetDrawingOutlinePoints(part.Section);
                var endProfile = new List<Point2d>(outline.Count);
                foreach (Point2d p2 in outline)
                    endProfile.Add(isoProj(nearEnd + xDir * p2.X + yDir * p2.Y));
                batch.AddPolyline(endProfile, true);
                return;
            }

            // 3. 钢板与其它实心构件
            batch.AddPolyline(isoPart.Hull, true);
        }

        private static double TowardCameraDepth(Point3d pt) => -pt.X - pt.Y + pt.Z;

        /// <summary>
        /// 判断杆件端部是否真正外露：若端点落在其他构件的包围盒内，说明是焊接接头，不画端面轮廓。
        /// </summary>
        private static bool IsEndExposed(
            List<KeyValuePair<SteelStructureBuilder.SolidMemberPart, Extents3d>> partExtents,
            SteelStructureBuilder.SolidMemberPart self,
            Point3d endPt)
        {
            const double eps = 6.0;
            foreach (var kv in partExtents)
            {
                if (ReferenceEquals(kv.Key, self)) continue;
                Extents3d ext = kv.Value;

                if (endPt.X >= ext.MinPoint.X - eps && endPt.X <= ext.MaxPoint.X + eps &&
                    endPt.Y >= ext.MinPoint.Y - eps && endPt.Y <= ext.MaxPoint.Y + eps &&
                    endPt.Z >= ext.MinPoint.Z - eps && endPt.Z <= ext.MaxPoint.Z + eps)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 单段直线箭头件号引线：沿轴测图实际外包凸包就近向外引出（不拉到包围盒远角），
        /// 经圆圈防重叠排斥与 2-opt 去交叉后，直接绘制「单段箭头直线 + 圆圈件号文字」。
        /// </summary>
        private static void AppendOrthographicPartLeaders(
            Transaction tr,
            BlockTableRecord ms,
            List<ProjectedPart2D> boxes,
            List<MemberPartBillItem> billItems,
            Dictionary<string, int> roleToPartNo,
            Point3d viewBase,
            Func<Point3d, Point2d> proj2d,
            double minViewX,
            double maxViewX,
            double minViewY,
            double maxViewY,
            ObjectId textStyleId,
            double textH)
        {
            if (boxes == null || boxes.Count == 0) return;

            var allLocalPts = new List<Point2d>();
            var groupedByNo = new Dictionary<int, List<Tuple<Point2d, double>>>();

            foreach (ProjectedPart2D box in boxes)
            {
                if (box?.Hull != null) allLocalPts.AddRange(box.Hull);
                var part = box?.SourcePart;
                if (part == null) continue;

                int partNo = roleToPartNo != null && roleToPartNo.TryGetValue(PartKey(part), out int no) ? no : 0;
                if (partNo <= 0) continue;

                Point3d anchor3d = (part.PathPoints != null && part.PathPoints.Count >= 2)
                    ? part.PathPoints[part.PathPoints.Count / 2]
                    : (part.StartPt + (part.EndPt - part.StartPt) * 0.5);
                Point2d anchor2d = proj2d(anchor3d);

                if (!groupedByNo.TryGetValue(partNo, out var list))
                {
                    list = new List<Tuple<Point2d, double>>();
                    groupedByNo[partNo] = list;
                }
                list.Add(Tuple.Create(anchor2d, box.MaxDepth));
            }

            if (groupedByNo.Count == 0) return;

            List<Point2d> viewHullLocal = ConvexHull(allLocalPts);
            double diag = Math.Max(1.0, Math.Sqrt(
                (maxViewX - minViewX) * (maxViewX - minViewX) +
                (maxViewY - minViewY) * (maxViewY - minViewY)));

            var targetPartNos = new SortedSet<int>(groupedByNo.Keys);
            if (billItems != null)
            {
                foreach (var bi in billItems)
                {
                    if (bi.PartNo > 0) targetPartNos.Add(bi.PartNo);
                }
            }

            var orderedPartNos = targetPartNos
                .OrderBy(no => groupedByNo.TryGetValue(no, out var list) ? list.Count : int.MaxValue)
                .ThenBy(no => no)
                .ToList();

            var chosenAnchors = new List<Point2d>();
            var leaderReqs = new List<LeaderRequest>();

            foreach (int partNo in orderedPartNos)
            {
                if (!groupedByNo.TryGetValue(partNo, out var candidates) || candidates.Count == 0)
                    continue;

                Point2d bestAnchor = candidates[0].Item1;
                double bestScore = double.NegativeInfinity;

                foreach (var cand in candidates)
                {
                    Point2d a = cand.Item1;
                    // 优先选择靠近右侧/上方安全区、且与已选锚点分散的构件
                    double rightRatio = (a.X - minViewX) / Math.Max(1.0, maxViewX - minViewX);
                    double topRatio = (a.Y - minViewY) / Math.Max(1.0, maxViewY - minViewY);
                    double distToEdge = DistanceToHullBoundary(a, viewHullLocal);
                    double minSep = chosenAnchors.Count == 0
                        ? diag * 0.25
                        : Math.Min(diag * 0.28, chosenAnchors.Min(x => x.GetDistanceTo(a)));

                    double score = minSep * 1.15 - distToEdge * 1.10 + (rightRatio * 0.6 + topRatio * 0.4) * (diag * 0.12);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestAnchor = a;
                    }
                }

                chosenAnchors.Add(bestAnchor);
                leaderReqs.Add(new LeaderRequest
                {
                    AnchorPt = new Point3d(viewBase.X + bestAnchor.X, viewBase.Y + bestAnchor.Y, 0),
                    LabelText = partNo.ToString(CultureInfo.InvariantCulture),
                    Side = 1
                });
            }

            if (leaderReqs.Count == 0) return;

            var viewHullWorld = viewHullLocal
                .Select(pt => new Point2d(viewBase.X + pt.X, viewBase.Y + pt.Y))
                .ToList();

            PlaceCollisionFreeLeaders(
                tr, ms, leaderReqs, viewHullWorld,
                viewBase.X + minViewX,
                viewBase.X + maxViewX,
                viewBase.Y + minViewY,
                viewBase.Y + maxViewY,
                textStyleId, textH,
                avoidLeftAndBottom: true);
        }

        private static void PlaceCollisionFreeLeaders(
            Transaction tr,
            BlockTableRecord ms,
            List<LeaderRequest> requests,
            List<Point2d> viewHull,
            double viewMinX,
            double viewMaxX,
            double viewMinY,
            double viewMaxY,
            ObjectId textStyleId,
            double textH,
            bool avoidLeftAndBottom = false)
        {
            if (requests == null || requests.Count == 0) return;

            List<LeaderRequest> valid = requests
                .Where(x => x != null && !string.IsNullOrEmpty(x.LabelText))
                .ToList();
            if (valid.Count == 0) return;

            int n = valid.Count;
            double[] radii = new double[n];
            Point2d[] anchors = new Point2d[n];
            Point2d[] centers = new Point2d[n];

            double viewCx = (viewMinX + viewMaxX) * 0.5;
            double maxSideOut = 4.6 * textH;
            double maxTopOut = 2.6 * textH;
            double titleSafeY = avoidLeftAndBottom ? (viewMinY + 0.6 * textH) : (viewMinY - 0.6 * textH);
            double minXBound = avoidLeftAndBottom ? (viewMinX + 0.6 * textH) : (viewMinX - maxSideOut);
            double maxXBound = viewMaxX + maxSideOut;
            double maxYBound = viewMaxY + maxTopOut;

            double baseClearance = 2.4 * textH;
            double minHullGap = 1.6 * textH;

            // 1. 逐件按就近外法向在凸包外侧生成紧凑圆心位置
            for (int i = 0; i < n; i++)
            {
                string label = valid[i].LabelText ?? string.Empty;
                double textW = EstimateSimSunTextWidth(label, textH * 0.92);
                double r = Math.Max(0.90 * textH, textW * 0.58 + 0.28 * textH);
                radii[i] = r;
                anchors[i] = new Point2d(valid[i].AnchorPt.X, valid[i].AnchorPt.Y);

                double desiredClearance = baseClearance + r;
                FindBestHullExit(
                    anchors[i], viewHull, viewCx, titleSafeY, desiredClearance,
                    out Point2d exitPt, out Vector2d outDir);

                if (avoidLeftAndBottom)
                {
                    // 正交视图避开左侧和底部尺寸区：强制向右侧或上方安全区引出
                    if (outDir.X < 0.0 && outDir.Y <= 0.15)
                        outDir = new Vector2d(Math.Abs(outDir.X), Math.Max(0.25, outDir.Y)).GetNormal();
                    else if (outDir.Y < 0.0)
                        outDir = new Vector2d(Math.Max(0.45, Math.Abs(outDir.X)), 0.35).GetNormal();
                    exitPt = new Point2d(
                        Math.Max(viewMinX + 0.8 * textH, exitPt.X),
                        Math.Max(viewMinY + 0.8 * textH, exitPt.Y));
                }

                Point2d c = exitPt + outDir * desiredClearance;
                // 保证箭头直线长度足够清晰（至少 2.0 * textH + r）
                Vector2d fromAnchor = c - anchors[i];
                double minLen = 2.0 * textH + r;
                if (fromAnchor.Length < minLen)
                {
                    Vector2d dir = fromAnchor.Length > 1e-6 ? fromAnchor.GetNormal() : outDir;
                    c = anchors[i] + dir * minLen;
                }

                centers[i] = ClampBalloonCenter(c, minXBound, maxXBound, titleSafeY, maxYBound);
            }

            // 2. 迭代松弛：圆圈间防重叠 + 保持严格位于视图凸包外侧
            for (int iter = 0; iter < 32; iter++)
            {
                bool moved = false;

                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        double minDist = radii[i] + radii[j] + 0.95 * textH;
                        Vector2d delta = centers[j] - centers[i];
                        double d = delta.Length;
                        if (d < minDist)
                        {
                            Vector2d pushDir = d > 1e-6 ? delta / d : new Vector2d(0, 1);
                            double shift = (minDist - d) * 0.52;
                            centers[i] -= pushDir * shift;
                            centers[j] += pushDir * shift;
                            moved = true;
                        }
                    }
                }

                for (int i = 0; i < n; i++)
                {
                    Point2d pushed = EnsureOutsideHull(centers[i], viewHull, viewCx, minHullGap + radii[i]);
                    pushed = ClampBalloonCenter(pushed, minXBound, maxXBound, titleSafeY, maxYBound);
                    if (pushed.GetDistanceTo(centers[i]) > 1e-3)
                    {
                        centers[i] = pushed;
                        moved = true;
                    }
                }

                if (!moved) break;
            }

            // 3. 2-opt 去交叉：若两条引线线段相交，交换目标圆心（三角不等式保证总长严格缩短且必收敛）
            int maxPasses = n * n + 4;
            for (int pass = 0; pass < maxPasses; pass++)
            {
                bool swapped = false;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        if (SegmentsProperlyIntersect(anchors[i], centers[i], anchors[j], centers[j]))
                        {
                            Point2d tmp = centers[i];
                            centers[i] = centers[j];
                            centers[j] = tmp;
                            swapped = true;
                        }
                    }
                }
                if (!swapped) break;
            }

            // 3.5 2-opt 交换后再次松弛，确保交换后的圆圈不重新压盖，并保持在视图凸包外侧与安全边界内
            for (int iter = 0; iter < 12; iter++)
            {
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        double minDist = radii[i] + radii[j] + 0.95 * textH;
                        Vector2d delta = centers[j] - centers[i];
                        double d = delta.Length;
                        if (d < minDist)
                        {
                            Vector2d pushDir = d > 1e-6 ? delta / d : new Vector2d(0, 1);
                            double shift = (minDist - d) * 0.52;
                            centers[i] -= pushDir * shift;
                            centers[j] += pushDir * shift;
                            moved = true;
                        }
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    Point2d pushed = EnsureOutsideHull(centers[i], viewHull, viewCx, minHullGap + radii[i]);
                    pushed = ClampBalloonCenter(pushed, minXBound, maxXBound, titleSafeY, maxYBound);
                    if (pushed.GetDistanceTo(centers[i]) > 1e-3)
                    {
                        centers[i] = pushed;
                        moved = true;
                    }
                }
                if (!moved) break;
            }

            // 4. 落笔绘制：单段直线 + 标准扁平箭头 + 圆圈 + 居中件号文字（无两段折线、无缺口）
            for (int i = 0; i < n; i++)
            {
                Point3d anchor = new Point3d(anchors[i].X, anchors[i].Y, 0);
                Point3d center = new Point3d(centers[i].X, centers[i].Y, 0);
                double balloonR = radii[i];

                Vector3d toCenter = center - anchor;
                double dist = toCenter.Length;
                if (dist > balloonR + 1e-3)
                {
                    Point3d edgePt = center - toCenter.GetNormal() * balloonR;
                    AddLeaderLine(tr, ms, anchor, edgePt, LayerDim);
                    AddLeaderArrow(tr, ms, anchor, edgePt, textH, LayerDim);
                }

                var circle = new Circle(center, Vector3d.ZAxis, balloonR);
                circle.SetDatabaseDefaults(ms.Database);
                circle.Layer = LayerDim;
                ms.AppendEntity(circle);
                tr.AddNewlyCreatedDBObject(circle, true);

                AppendCenteredSimSunText(tr, ms, center, valid[i].LabelText, textStyleId, textH * 0.92, LayerDim);
            }
        }

        private static double DistanceToHullBoundary(Point2d pt, List<Point2d> hull)
        {
            if (hull == null || hull.Count < 2) return 0.0;
            double best = double.MaxValue;
            for (int i = 0; i < hull.Count; i++)
            {
                Point2d a = hull[i];
                Point2d b = hull[(i + 1) % hull.Count];
                Point2d proj = ProjectPointToSegment2d(pt, a, b);
                double d = pt.GetDistanceTo(proj);
                if (d < best) best = d;
            }
            return best;
        }

        private static Point2d ProjectPointToSegment2d(Point2d p, Point2d a, Point2d b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-9) return a;
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2;
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            return new Point2d(a.X + t * dx, a.Y + t * dy);
        }

        private static bool IsInsideCcwHull(Point2d p, List<Point2d> hull)
        {
            if (hull == null || hull.Count < 3) return false;
            for (int i = 0; i < hull.Count; i++)
            {
                Point2d a = hull[i];
                Point2d b = hull[(i + 1) % hull.Count];
                if (Cross(a, b, p) < -1e-6) return false;
            }
            return true;
        }

        private static void FindBestHullExit(
            Point2d anchor,
            List<Point2d> hull,
            double viewCx,
            double titleSafeY,
            double clearance,
            out Point2d exitPt,
            out Vector2d outDir)
        {
            exitPt = anchor;
            outDir = new Vector2d(anchor.X < viewCx ? -1.0 : 1.0, 0.25).GetNormal();
            if (hull == null || hull.Count < 3) return;

            double bestSafeDist = double.MaxValue;
            Point2d bestSafeExit = exitPt;
            Vector2d bestSafeDir = outDir;

            double bestAnyDist = double.MaxValue;
            Point2d bestAnyExit = exitPt;
            Vector2d bestAnyDir = outDir;

            for (int i = 0; i < hull.Count; i++)
            {
                Point2d a = hull[i];
                Point2d b = hull[(i + 1) % hull.Count];
                double ex = b.X - a.X;
                double ey = b.Y - a.Y;
                double len = Math.Sqrt(ex * ex + ey * ey);
                if (len < 1e-6) continue;

                // CCW 凸包边的右手外法向
                Vector2d normal = new Vector2d(ey / len, -ex / len);
                Point2d proj = ProjectPointToSegment2d(anchor, a, b);
                double d = anchor.GetDistanceTo(proj);

                if (d < bestAnyDist)
                {
                    bestAnyDist = d;
                    bestAnyExit = proj;
                    bestAnyDir = normal;
                }

                // 避开视图正下方标题区域（轴测图 (仅标件号)）
                Point2d testCenter = proj + normal * clearance;
                if (testCenter.Y >= titleSafeY && d < bestSafeDist)
                {
                    bestSafeDist = d;
                    bestSafeExit = proj;
                    bestSafeDir = normal;
                }
            }

            if (bestSafeDist < double.MaxValue)
            {
                exitPt = bestSafeExit;
                outDir = bestSafeDir;
            }
            else
            {
                exitPt = bestAnyExit;
                outDir = new Vector2d(anchor.X < viewCx ? -1.0 : 1.0, Math.Max(0.0, bestAnyDir.Y)).GetNormal();
            }
        }

        private static Point2d EnsureOutsideHull(Point2d pt, List<Point2d> hull, double viewCx, double minMargin)
        {
            if (hull == null || hull.Count < 3) return pt;

            bool inside = IsInsideCcwHull(pt, hull);
            double bestDist = double.MaxValue;
            Point2d bestProj = pt;
            Vector2d bestNormal = new Vector2d(pt.X < viewCx ? -1.0 : 1.0, 0.0);

            for (int i = 0; i < hull.Count; i++)
            {
                Point2d a = hull[i];
                Point2d b = hull[(i + 1) % hull.Count];
                double ex = b.X - a.X;
                double ey = b.Y - a.Y;
                double len = Math.Sqrt(ex * ex + ey * ey);
                if (len < 1e-6) continue;

                Point2d proj = ProjectPointToSegment2d(pt, a, b);
                double d = pt.GetDistanceTo(proj);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestProj = proj;
                    bestNormal = new Vector2d(ey / len, -ex / len);
                }
            }

            if (inside)
            {
                return bestProj + bestNormal * minMargin;
            }

            if (bestDist < minMargin)
            {
                Vector2d away = pt - bestProj;
                Vector2d dir = away.Length > 1e-6 ? away.GetNormal() : bestNormal;
                return bestProj + dir * minMargin;
            }

            return pt;
        }

        private static Point2d ClampBalloonCenter(Point2d pt, double minX, double maxX, double minY, double maxY)
        {
            double x = Math.Max(minX, Math.Min(maxX, pt.X));
            double y = Math.Max(minY, Math.Min(maxY, pt.Y));
            return new Point2d(x, y);
        }

        private static bool SegmentsProperlyIntersect(Point2d a1, Point2d a2, Point2d b1, Point2d b2)
        {
            double d1 = Cross(a1, a2, b1);
            double d2 = Cross(a1, a2, b2);
            double d3 = Cross(b1, b2, a1);
            double d4 = Cross(b1, b2, a2);
            return ((d1 > 1e-6 && d2 < -1e-6) || (d1 < -1e-6 && d2 > 1e-6)) &&
                   ((d3 > 1e-6 && d4 < -1e-6) || (d3 < -1e-6 && d4 > 1e-6));
        }

        private static void AddLeaderLine(Transaction tr, BlockTableRecord ms, Point3d a, Point3d b, string layer)
        {
            var ln = new Line(a, b);
            ln.SetDatabaseDefaults(ms.Database);
            ln.Layer = layer;
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        /// <summary>扁平标准箭头（长宽比约 3.2:1，符合国标机械/钢结构制图标准）。</summary>
        private static void AddLeaderArrow(Transaction tr, BlockTableRecord ms, Point3d tip, Point3d toward, double textH, string layer)
        {
            double length = Math.Min(1.25 * textH, tip.DistanceTo(toward) * 0.45);
            if (length < 1e-6) return;

            Vector3d dir = toward - tip;
            if (dir.Length < 1e-9) return;
            dir = dir.GetNormal();

            Vector3d perp = dir.CrossProduct(Vector3d.ZAxis);
            if (perp.Length < 1e-9) perp = new Vector3d(0, 1, 0);
            // 扁平标准箭头：半宽 = 0.16 * length（全宽约 1/3 箭长）
            perp = perp.GetNormal() * (length * 0.16);

            Point3d b1 = tip + dir * length + perp;
            Point3d b2 = tip + dir * length - perp;
            var arrow = new Solid(tip, b1, b2, b2);
            arrow.SetDatabaseDefaults(ms.Database);
            arrow.Layer = layer;
            ms.AppendEntity(arrow);
            tr.AddNewlyCreatedDBObject(arrow, true);
        }

        /// <summary>
        /// 在标题栏正上方绘制国标构件材料明细表（采用确定性网格与居中文字，与 180*scale 标题栏零缝隙、左右边框 100% 严格共线对齐）
        /// </summary>
        private static void AppendDetailedPartBomTable(
            Transaction tr,
            BlockTableRecord ms,
            SteelStructureParams p,
            List<MemberPartBillItem> billItems,
            Point3d bottomLeft,
            double totalWidth,
            double rowH,
            double titleRowH,
            ObjectId textStyleId,
            double textH,
            string captionTag = null)
        {
            if (billItems == null) billItems = new List<MemberPartBillItem>();

            int dataRows = billItems.Count;
            int gridRows = dataRows + 2; // 表头行 + 明细行 + 合计行
            double gridH = gridRows * rowH;
            double totalH = gridH + titleRowH;

            // 外框与右下角标题栏及内图框完全共线（宽度严格等于 totalWidth = 180 * scale，底边严格等于 titleTop）
            DrawRectangle2D(tr, ms, bottomLeft, 0, 0, totalWidth, totalH, LayerFrame);

            // 顶部表名通栏分隔线
            AppendLine2D(tr, ms, bottomLeft, 0, gridH, totalWidth, gridH, LayerFrame);
            string displayTag = string.IsNullOrWhiteSpace(captionTag) ? p.Tag : captionTag;
            AppendCenteredSimSunText(
                tr, ms,
                new Point3d(bottomLeft.X + totalWidth * 0.5, bottomLeft.Y + gridH + titleRowH * 0.5, 0),
                $"材料明细表 ({displayTag})",
                textStyleId, textH * 1.05, LayerFrame);

            // 各列宽度比例（总和严格等于 1.00）：件号 / 截面规格 / 材质 / 数量 / 单长 / 单重(kg) / 总重(kg)
            double[] ratios = { 0.08, 0.27, 0.11, 0.08, 0.12, 0.15, 0.19 };
            double[] colX = new double[ratios.Length + 1];
            colX[0] = 0.0;
            for (int c = 0; c < ratios.Length; c++)
            {
                colX[c + 1] = colX[c] + totalWidth * ratios[c];
            }
            colX[ratios.Length] = totalWidth;

            // 内部竖向列分隔线
            for (int c = 1; c < ratios.Length; c++)
            {
                AppendLine2D(tr, ms, bottomLeft, colX[c], 0, colX[c], gridH, LayerFrame);
            }

            // 内部水平行分隔线
            for (int r = 1; r < gridRows; r++)
            {
                double y = r * rowH;
                AppendLine2D(tr, ms, bottomLeft, 0, y, totalWidth, y, LayerFrame);
            }

            // 表头行（位于 gridH - rowH .. gridH）
            string[] headers = { "件号", "截面规格", "材质", "数量", "单长", "单重(kg)", "重(kg)" };
            double headerCenterY = bottomLeft.Y + gridH - rowH * 0.5;
            for (int c = 0; c < headers.Length; c++)
            {
                double cx = bottomLeft.X + (colX[c] + colX[c + 1]) * 0.5;
                AppendCenteredSimSunText(tr, ms, new Point3d(cx, headerCenterY, 0), headers[c], textStyleId, textH, LayerFrame);
            }

            // 构件明细数据行（从上往下排）
            double sumKg = 0.0;
            for (int i = 0; i < dataRows; i++)
            {
                var item = billItems[i];
                double rowCenterY = bottomLeft.Y + (gridRows - 1 - i) * rowH - rowH * 0.5;
                double singleWeight = item.Count > 0 ? item.TotalWeightKg / item.Count : item.TotalWeightKg;
                string[] vals =
                {
                    item.PartNo.ToString(CultureInfo.InvariantCulture),
                    item.SectionName ?? string.Empty,
                    item.Material ?? string.Empty,
                    item.Count.ToString(CultureInfo.InvariantCulture),
                    item.SingleLengthMm.ToString("0", CultureInfo.InvariantCulture),
                    singleWeight.ToString("0.00", CultureInfo.InvariantCulture),
                    item.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture)
                };

                for (int c = 0; c < vals.Length; c++)
                {
                    double cx = bottomLeft.X + (colX[c] + colX[c + 1]) * 0.5;
                    AppendCenteredSimSunText(tr, ms, new Point3d(cx, rowCenterY, 0), vals[c], textStyleId, textH * 0.96, LayerFrame);
                }
                sumKg += item.TotalWeightKg;
            }

            // 底部合计行（位于 0 .. rowH）
            double totalRowCenterY = bottomLeft.Y + rowH * 0.5;
            AppendCenteredSimSunText(
                tr, ms,
                new Point3d(bottomLeft.X + (colX[0] + colX[1]) * 0.5, totalRowCenterY, 0),
                "合计", textStyleId, textH, LayerFrame);
            AppendCenteredSimSunText(
                tr, ms,
                new Point3d(bottomLeft.X + (colX[1] + colX[3]) * 0.5, totalRowCenterY, 0),
                $"总重: {sumKg:0.00} kg", textStyleId, textH * 0.96, LayerFrame);
            AppendCenteredSimSunText(
                tr, ms,
                new Point3d(bottomLeft.X + (colX[6] + colX[7]) * 0.5, totalRowCenterY, 0),
                sumKg.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.96, LayerFrame);
        }

        private static void LogHlrEngine(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            System.Diagnostics.Trace.TraceInformation(message);
            try
            {
                var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager?.MdiActiveDocument;
                doc?.Editor?.WriteMessage($"\n{message}\n");
            }
            catch
            {
            }
        }

        /// <summary>
        /// 绘制标准国家制图图框 (A1 / A2 / A3 / A4) 及右下角 3 行清晰分格标题栏（防文字重叠）
        /// </summary>
        public static void DrawStandardSheetFrameAndTitleBlock(
            Transaction tr,
            BlockTableRecord ms,
            SteelStructureParams p,
            Point3d origin,
            string sheetSizeName,
            double frameW,
            double frameH,
            double borderLeft,
            double borderOther,
            ObjectId textStyleId,
            double textH,
            double scale,
            string sheetCaption = null,
            string materialSummary = null,
            DrawingGenerationOptions options = null)
        {
            // 外图框（细实线）
            DrawRectangle2D(tr, ms, origin, 0, 0, frameW, frameH, LayerFrame);
            // 内图框（装订边 25mm，其余 10mm）
            DrawRectangle2D(tr, ms, origin, borderLeft, borderOther, frameW - borderOther, frameH - borderOther, LayerFrame);

            // 若用户选择了自定义图签块（带属性），优先按块+属性插入并右对齐至内图框右下角；失败时无缝回退内置标准图签
            if (!string.IsNullOrWhiteSpace(options?.TitleBlockName) &&
                TryInsertTitleBlockWithAttributes(
                    tr, ms, p, origin, sheetSizeName, frameW, frameH, borderOther,
                    scale, sheetCaption, materialSummary, options))
            {
                return;
            }

            // 国标右下角紧凑标题栏 (180mm x 32mm * scale，保持与上方材料明细表零缝隙共线对齐)
            double tbW = 180.0 * scale;
            double tbH = 32.0 * scale;
            double splitX = tbW * 0.64;
            double row1Y = tbH * 0.32;
            double row2Y = tbH * 0.64;
            Point3d tbMin = origin + new Vector3d(frameW - borderOther - tbW, borderOther, 0);

            DrawRectangle2D(tr, ms, tbMin, 0, 0, tbW, tbH, LayerFrame);
            // 三行横向分隔线
            AppendLine2D(tr, ms, tbMin, 0, row1Y, tbW, row1Y, LayerFrame);
            AppendLine2D(tr, ms, tbMin, 0, row2Y, tbW, row2Y, LayerFrame);
            // 主竖向分隔线（左 64% / 右 36%）
            AppendLine2D(tr, ms, tbMin, splitX, 0, splitX, tbH, LayerFrame);
            // 下左行 3 格独立签字栏分隔线（设计 / 校对 / 审核）
            double signW = splitX / 3.0;
            AppendLine2D(tr, ms, tbMin, signW, 0, signW, row1Y, LayerFrame);
            AppendLine2D(tr, ms, tbMin, signW * 2.0, 0, signW * 2.0, row1Y, LayerFrame);

            double padX = Math.Min(0.9 * textH, tbW * 0.022);
            double leftMaxW = Math.Max(18.0 * scale, splitX - padX * 2.0);
            double rightMaxW = Math.Max(14.0 * scale, (tbW - splitX) - padX * 2.0);
            double signMaxW = Math.Max(10.0 * scale, signW - padX * 1.6);

            double r0TextH = textH * 0.80;
            double r1TextH = textH * 0.82;
            double r2TextH = textH * 0.92;
            double yRow2 = row2Y + ((tbH - row2Y) - r2TextH) * 0.5;
            double yRow1 = row1Y + ((row2Y - row1Y) - r1TextH) * 0.5;
            double yRow0 = (row1Y - r0TextH) * 0.5;

            // 上行：图名（支持自定义模板，自动截短避免过长） | 图号
            string rawCaption = !string.IsNullOrWhiteSpace(options?.CustomSheetTitle)
                ? ExpandTitleBlockTemplate(options.CustomSheetTitle.Trim(), p, sheetSizeName, scale, sheetCaption, materialSummary, options)
                : StripCaptionPrefix(sheetCaption ?? $"{p.StructureTypeDisplayName} {p.Tag}");
            string projShort = !string.IsNullOrWhiteSpace(options?.ProjectName)
                ? TruncateTitleBlockText(options.ProjectName.Trim(), 10)
                : string.Empty;
            string captionLine = string.IsNullOrEmpty(projShort)
                ? TruncateTitleBlockText(rawCaption, 24)
                : TruncateTitleBlockText($"{projShort} {rawCaption}", 28);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(padX, yRow2, 0),
                captionLine, textStyleId, r2TextH, LayerFrame, leftMaxW);

            string drawNo = !string.IsNullOrWhiteSpace(options?.DrawingNoPrefix)
                ? $"{options.DrawingNoPrefix.Trim()}{p.Tag}"
                : (p?.Tag ?? string.Empty);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(splitX + padX, yRow2, 0),
                TruncateTitleBlockText(drawNo, 18), textStyleId, r1TextH, LayerFrame, rightMaxW);

            // 中行：主材 | 图幅与比例
            string defaultMat = p.StructureType == ParametricStructureType.SteelPlate
                ? $"{p.PrimarySectionDisplayName} ({p.Material})"
                : BuildSingleMemberMaterialSummary(p);
            string matLine = string.IsNullOrWhiteSpace(materialSummary) ? defaultMat : materialSummary;
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(padX, yRow1, 0),
                TruncateTitleBlockText(matLine, 26), textStyleId, r1TextH, LayerFrame, leftMaxW);

            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(splitX + padX, yRow1, 0),
                $"{sheetSizeName}  1:{scale:0.#}", textStyleId, r1TextH, LayerFrame, rightMaxW);

            // 下行：设计 / 校对 / 审核（独立分格，互不重叠） | 日期
            string designer = string.IsNullOrWhiteSpace(options?.Designer) ? "-" : TruncateTitleBlockText(options.Designer.Trim(), 6);
            string reviewer = string.IsNullOrWhiteSpace(options?.Reviewer) ? "-" : TruncateTitleBlockText(options.Reviewer.Trim(), 6);
            string approver = string.IsNullOrWhiteSpace(options?.Approver) ? "-" : TruncateTitleBlockText(options.Approver.Trim(), 6);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(padX * 0.8, yRow0, 0),
                $"设计:{designer}", textStyleId, r0TextH, LayerFrame, signMaxW);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(signW + padX * 0.8, yRow0, 0),
                $"校对:{reviewer}", textStyleId, r0TextH, LayerFrame, signMaxW);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(signW * 2.0 + padX * 0.8, yRow0, 0),
                $"审核:{approver}", textStyleId, r0TextH, LayerFrame, signMaxW);
            AppendFittedSimSunText(tr, ms, tbMin + new Vector3d(splitX + padX, yRow0, 0),
                DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), textStyleId, r0TextH, LayerFrame, rightMaxW);
        }

        private static bool TryInsertTitleBlockWithAttributes(
            Transaction tr,
            BlockTableRecord ms,
            SteelStructureParams p,
            Point3d origin,
            string sheetSizeName,
            double frameW,
            double frameH,
            double borderOther,
            double scale,
            string sheetCaption,
            string materialSummary,
            DrawingGenerationOptions options)
        {
            string blockName = options?.TitleBlockName?.Trim();
            if (string.IsNullOrWhiteSpace(blockName)) return false;

            try
            {
                Database db = ms.Database;
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                ObjectId btrId = bt.Has(blockName) ? bt[blockName] : ObjectId.Null;

                // 后台新建 DWG 模式（new Database()）或当前库无此块时，优先从外部图签 DWG 导入，其次从活动图纸克隆
                if (btrId.IsNull && !string.IsNullOrWhiteSpace(options?.TitleBlockDwgPath) && File.Exists(options.TitleBlockDwgPath))
                {
                    btrId = CloneBlockFromDwgFile(options.TitleBlockDwgPath, db, blockName);
                }
                if (btrId.IsNull)
                {
                    Database srcDb = Autodesk.AutoCAD.ApplicationServices.Application
                        .DocumentManager?.MdiActiveDocument?.Database;
                    if (srcDb != null && srcDb != db)
                    {
                        btrId = CloneBlockFromSourceDatabase(srcDb, db, blockName);
                    }
                }
                if (btrId.IsNull) return false;

                var btr = tr.GetObject(btrId, OpenMode.ForRead, false) as BlockTableRecord;
                if (btr == null || btr.IsErased) return false;

                // 计算图签块原始几何包围盒，将其右下角严格贴合内图框右下角
                double maxX = 0.0, minY = 0.0;
                bool hasExt = false;
                foreach (ObjectId entId in btr)
                {
                    if (!(tr.GetObject(entId, OpenMode.ForRead, false) is Entity ent) || ent.IsErased)
                        continue;
                    if (ent is AttributeDefinition) continue;
                    try
                    {
                        Extents3d ext = ent.GeometricExtents;
                        if (!hasExt)
                        {
                            maxX = ext.MaxPoint.X;
                            minY = ext.MinPoint.Y;
                            hasExt = true;
                        }
                        else
                        {
                            maxX = Math.Max(maxX, ext.MaxPoint.X);
                            minY = Math.Min(minY, ext.MinPoint.Y);
                        }
                    }
                    catch
                    {
                    }
                }

                double s = Math.Max(0.01, scale);
                Point3d targetRightBottom = origin + new Vector3d(frameW - borderOther, borderOther, 0);
                Point3d insertPt = hasExt
                    ? new Point3d(targetRightBottom.X - maxX * s, targetRightBottom.Y - minY * s, targetRightBottom.Z)
                    : targetRightBottom;

                var blkRef = new BlockReference(insertPt, btrId)
                {
                    ScaleFactors = new Scale3d(s, s, s)
                };
                blkRef.SetDatabaseDefaults(db);
                blkRef.Layer = LayerFrame;
                ms.AppendEntity(blkRef);
                tr.AddNewlyCreatedDBObject(blkRef, true);

                foreach (ObjectId entId in btr)
                {
                    var attDef = tr.GetObject(entId, OpenMode.ForRead, false) as AttributeDefinition;
                    if (attDef == null || attDef.IsErased || attDef.Constant) continue;

                    var attRef = new AttributeReference();
                    attRef.SetAttributeFromBlock(attDef, blkRef.BlockTransform);
                    attRef.Position = attDef.Position.TransformBy(blkRef.BlockTransform);
                    attRef.TextString = ResolveTitleBlockAttributeValue(
                        attDef.Tag, attDef.TextString, p, sheetSizeName, scale,
                        sheetCaption, materialSummary, options);
                    blkRef.AttributeCollection.AppendAttribute(attRef);
                    tr.AddNewlyCreatedDBObject(attRef, true);
                }

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] 插入自定义图签块失败，回退内置图签: " + ex.Message);
                return false;
            }
        }

        private static ObjectId CloneBlockFromDwgFile(string dwgPath, Database destDb, string blockName)
        {
            if (string.IsNullOrWhiteSpace(dwgPath) || !File.Exists(dwgPath)) return ObjectId.Null;
            try
            {
                using (var extDb = new Database(false, true))
                {
                    extDb.ReadDwgFile(dwgPath, FileShare.Read, true, "");
                    return CloneBlockFromSourceDatabase(extDb, destDb, blockName);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] 从外部 DWG 读取图签块失败: " + ex.Message);
                return ObjectId.Null;
            }
        }

        private static ObjectId CloneBlockFromSourceDatabase(Database srcDb, Database destDb, string blockName)
        {
            try
            {
                ObjectId srcBtrId = ObjectId.Null;
                using (Transaction srcTr = srcDb.TransactionManager.StartOpenCloseTransaction())
                {
                    if (srcTr.GetObject(srcDb.BlockTableId, OpenMode.ForRead) is BlockTable srcBt &&
                        srcBt.Has(blockName))
                    {
                        srcBtrId = srcBt[blockName];
                    }
                    srcTr.Commit();
                }
                if (srcBtrId.IsNull) return ObjectId.Null;

                var ids = new ObjectIdCollection { srcBtrId };
                var idMap = new IdMapping();
                srcDb.WblockCloneObjects(ids, destDb.BlockTableId, idMap, DuplicateRecordCloning.Replace, false);
                return idMap.Contains(srcBtrId) ? idMap[srcBtrId].Value : ObjectId.Null;
            }
            catch
            {
                return ObjectId.Null;
            }
        }

        private static string StripCaptionPrefix(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            if (s.StartsWith("图名:", StringComparison.Ordinal) || s.StartsWith("图名：", StringComparison.Ordinal))
                s = s.Substring(3).Trim();
            return s;
        }

        private static string TruncateTitleBlockText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || maxChars <= 1) return text ?? string.Empty;
            string s = text.Trim();
            if (s.Length <= maxChars) return s;
            return s.Substring(0, maxChars - 1) + "…";
        }

        private static string ExpandTitleBlockTemplate(
            string template,
            SteelStructureParams p,
            string sheetSizeName,
            double scale,
            string sheetCaption,
            string materialSummary,
            DrawingGenerationOptions options)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;
            string tag = p?.Tag ?? string.Empty;
            string name = p?.StructureTypeDisplayName ?? string.Empty;
            string drawNo = !string.IsNullOrWhiteSpace(options?.DrawingNoPrefix)
                ? $"{options.DrawingNoPrefix.Trim()}{tag}"
                : tag;
            string section = p?.ColumnSection ?? p?.PrimarySectionDisplayName ?? string.Empty;
            string material = !string.IsNullOrWhiteSpace(materialSummary) ? materialSummary : (p?.Material ?? string.Empty);

            return template
                .Replace("{Tag}", tag)
                .Replace("{tag}", tag)
                .Replace("{Name}", name)
                .Replace("{name}", name)
                .Replace("{DrawNo}", drawNo)
                .Replace("{drawno}", drawNo)
                .Replace("{Section}", section)
                .Replace("{section}", section)
                .Replace("{Material}", material)
                .Replace("{material}", material)
                .Replace("{Scale}", $"1:{scale:0.#}")
                .Replace("{scale}", $"1:{scale:0.#}")
                .Replace("{Sheet}", sheetSizeName ?? string.Empty)
                .Replace("{sheet}", sheetSizeName ?? string.Empty)
                .Replace("{Date}", DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Replace("{Project}", options?.ProjectName?.Trim() ?? string.Empty)
                .Replace("{project}", options?.ProjectName?.Trim() ?? string.Empty)
                .Replace("{Designer}", options?.Designer?.Trim() ?? string.Empty)
                .Replace("{Reviewer}", options?.Reviewer?.Trim() ?? string.Empty)
                .Replace("{Approver}", options?.Approver?.Trim() ?? string.Empty)
                .Replace("{Caption}", StripCaptionPrefix(sheetCaption));
        }

        private static string ResolveTitleBlockAttributeValue(
            string tag,
            string defaultValue,
            SteelStructureParams p,
            string sheetSizeName,
            double scale,
            string sheetCaption,
            string materialSummary,
            DrawingGenerationOptions options)
        {
            string key = (tag ?? string.Empty).Trim();
            if (options?.TitleBlockAttributes != null &&
                options.TitleBlockAttributes.TryGetValue(key, out string userVal) &&
                !string.IsNullOrEmpty(userVal))
            {
                string expanded = ExpandTitleBlockTemplate(
                    userVal, p, sheetSizeName, scale, sheetCaption, materialSummary, options);
                return TruncateTitleBlockText(expanded, 28);
            }

            string upper = key.ToUpperInvariant();
            if (upper == "图号" || upper == "DRAWNO" || upper == "DWGNO" || upper == "NO")
            {
                string drawNo = !string.IsNullOrWhiteSpace(options?.DrawingNoPrefix)
                    ? $"{options.DrawingNoPrefix.Trim()}{p?.Tag}"
                    : (p?.Tag ?? defaultValue ?? string.Empty);
                return TruncateTitleBlockText(drawNo, 18);
            }
            if (upper == "图名" || upper == "TITLE" || upper == "NAME" || upper == "DWGTITLE")
            {
                string raw = !string.IsNullOrWhiteSpace(options?.CustomSheetTitle)
                    ? ExpandTitleBlockTemplate(options.CustomSheetTitle.Trim(), p, sheetSizeName, scale, sheetCaption, materialSummary, options)
                    : StripCaptionPrefix(sheetCaption ?? $"{p?.StructureTypeDisplayName} {p?.Tag}");
                return TruncateTitleBlockText(raw, 24);
            }
            if (upper == "项目" || upper == "项目名称" || upper == "PROJECT")
                return TruncateTitleBlockText(!string.IsNullOrWhiteSpace(options?.ProjectName) ? options.ProjectName.Trim() : (defaultValue ?? string.Empty), 18);
            if (upper == "比例" || upper == "SCALE")
                return $"1:{scale:0.#}";
            if (upper == "图幅" || upper == "SHEET" || upper == "SIZE")
                return sheetSizeName ?? defaultValue ?? string.Empty;
            if (upper == "日期" || upper == "DATE")
                return DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (upper == "设计" || upper == "DESIGNER")
                return TruncateTitleBlockText(!string.IsNullOrWhiteSpace(options?.Designer) ? options.Designer.Trim() : (defaultValue ?? string.Empty), 10);
            if (upper == "校对" || upper == "REVIEWER" || upper == "CHECKER")
                return TruncateTitleBlockText(!string.IsNullOrWhiteSpace(options?.Reviewer) ? options.Reviewer.Trim() : (defaultValue ?? string.Empty), 10);
            if (upper == "审核" || upper == "APPROVER")
                return TruncateTitleBlockText(!string.IsNullOrWhiteSpace(options?.Approver) ? options.Approver.Trim() : (defaultValue ?? string.Empty), 10);
            if (upper == "主材" || upper == "材质" || upper == "MATERIAL")
                return TruncateTitleBlockText(!string.IsNullOrWhiteSpace(materialSummary) ? materialSummary : (p?.Material ?? defaultValue ?? string.Empty), 24);

            return TruncateTitleBlockText(defaultValue ?? string.Empty, 28);
        }

        private static string ResolveCommonAssemblyGroupName(IList<SteelStructureParams> structures)
        {
            if (structures == null || structures.Count <= 1) return null;
            string gid = null;
            string gname = null;
            foreach (SteelStructureParams s in structures)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.AssemblyGroupId))
                    return null;
                if (gid == null)
                {
                    gid = s.AssemblyGroupId;
                    gname = string.IsNullOrWhiteSpace(s.AssemblyGroupName) ? "ZH-001" : s.AssemblyGroupName.Trim();
                }
                else if (!string.Equals(gid, s.AssemblyGroupId, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }
            return gname;
        }

        private static string BuildSingleMemberMaterialSummary(SteelStructureParams p)
        {
            if (p == null) return string.Empty;
            string col = (p.ColumnSection ?? string.Empty).Trim();
            string beam = (p.BeamSection ?? string.Empty).Trim();
            string mat = string.IsNullOrWhiteSpace(p.Material) ? "Q355B" : p.Material.Trim();
            if (string.IsNullOrEmpty(col) && string.IsNullOrEmpty(beam))
                return mat;
            if (string.IsNullOrEmpty(beam) || string.Equals(col, beam, StringComparison.OrdinalIgnoreCase))
                return $"{(string.IsNullOrEmpty(col) ? beam : col)} ({mat})";
            if (string.IsNullOrEmpty(col))
                return $"{beam} ({mat})";
            return $"{col}/{beam} ({mat})";
        }

        private static string BuildTitleBlockMaterialSummary(IList<SteelStructureParams> structures)
        {
            if (structures == null || structures.Count == 0) return string.Empty;
            if (structures.Count == 1)
                return BuildSingleMemberMaterialSummary(structures[0]);

            var sections = structures
                .Where(s => s != null)
                .Select(s => s.ColumnSection)
                .Where(sec => !string.IsNullOrWhiteSpace(sec))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var mats = structures
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Material))
                .Select(s => s.Material.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            string secText = sections.Count <= 2
                ? string.Join("/", sections)
                : string.Join("/", sections.Take(2)) + "等";
            string matText = mats.Count == 0
                ? "Q355B"
                : (mats.Count <= 2 ? string.Join("/", mats) : string.Join("/", mats.Take(2)) + "等");
            return string.IsNullOrEmpty(secText) ? matText : $"{secText} ({matText})";
        }

        internal static void DrawRectangle2D(
            Transaction tr,
            BlockTableRecord ms,
            Point3d basePt,
            double minX,
            double minY,
            double maxX,
            double maxY,
            string layer)
        {
            Autodesk.AutoCAD.DatabaseServices.Polyline pl = new Autodesk.AutoCAD.DatabaseServices.Polyline(4);
            pl.SetDatabaseDefaults();
            pl.Layer = layer;
            pl.AddVertexAt(0, new Point2d(basePt.X + minX, basePt.Y + minY), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(basePt.X + maxX, basePt.Y + minY), 0, 0, 0);
            pl.AddVertexAt(2, new Point2d(basePt.X + maxX, basePt.Y + maxY), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(basePt.X + minX, basePt.Y + maxY), 0, 0, 0);
            pl.Closed = true;
            ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
        }

        private static void DrawClosedPolyline2D(
            Transaction tr,
            BlockTableRecord ms,
            Point3d basePt,
            List<Point2d> hull,
            string layer)
        {
            if (hull == null || hull.Count < 3) return;

            Autodesk.AutoCAD.DatabaseServices.Polyline pl =
                new Autodesk.AutoCAD.DatabaseServices.Polyline(hull.Count);
            pl.SetDatabaseDefaults();
            pl.Layer = layer;
            for (int i = 0; i < hull.Count; i++)
            {
                pl.AddVertexAt(i, new Point2d(basePt.X + hull[i].X, basePt.Y + hull[i].Y), 0, 0, 0);
            }
            pl.Closed = true;
            ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
        }

        private static void DrawOpenPolyline2D(
            Transaction tr,
            BlockTableRecord ms,
            Point3d basePt,
            List<Point2d> pts,
            string layer)
        {
            if (pts == null || pts.Count < 2) return;

            Autodesk.AutoCAD.DatabaseServices.Polyline pl =
                new Autodesk.AutoCAD.DatabaseServices.Polyline(pts.Count);
            pl.SetDatabaseDefaults();
            pl.Layer = layer;
            for (int i = 0; i < pts.Count; i++)
            {
                pl.AddVertexAt(i, new Point2d(basePt.X + pts[i].X, basePt.Y + pts[i].Y), 0, 0, 0);
            }
            pl.Closed = false;
            ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
        }

        internal static void AppendLine2D(
            Transaction tr,
            BlockTableRecord ms,
            Point3d basePt,
            double x1,
            double y1,
            double x2,
            double y2,
            string layer,
            double linetypeScale = 0)
        {
            Line ln = new Line(
                new Point3d(basePt.X + x1, basePt.Y + y1, 0),
                new Point3d(basePt.X + x2, basePt.Y + y2, 0));
            ln.SetDatabaseDefaults(ms.Database);
            ln.Layer = layer;
            ln.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
            if (layer == LayerHidden)
            {
                ln.LinetypeScale = ResolveUniformLinetypeScale(linetypeScale);
            }
            else if (layer == LayerAxis || string.Equals(layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
            {
                ln.LinetypeScale = ResolveUniformLinetypeScale(linetypeScale);
            }
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void AppendLinearDim(
            Transaction tr,
            BlockTableRecord ms,
            Point3d pt1,
            Point3d pt2,
            Point3d dimLinePt,
            double rotRad,
            ObjectId dimStyleId,
            double textH)
        {
            if (pt1.DistanceTo(pt2) < 1.0) return;

            RotatedDimension dim = new RotatedDimension(
                rotRad, pt1, pt2, dimLinePt, string.Empty, dimStyleId);
            dim.SetDatabaseDefaults();
            dim.Layer = LayerDim;
            dim.Dimtxt = textH;
            dim.Dimasz = textH * 0.65;
            dim.Dimgap = textH * 0.28;
            dim.Dimexe = textH * 0.42;
            dim.Dimexo = textH * 0.35;
            dim.Dimdec = 0;
            dim.Dimlfac = 1.0;
            dim.Dimscale = 1.0;
            dim.Dimtad = 1;
            dim.Dimtih = false;
            dim.Dimtoh = false;
            dim.Dimtmove = 2;
            ms.AppendEntity(dim);
            tr.AddNewlyCreatedDBObject(dim, true);
        }

        private static ObjectId AppendLinearDimWithId(
            Transaction tr,
            BlockTableRecord ms,
            Point3d pt1,
            Point3d pt2,
            Point3d dimLinePt,
            double rotRad,
            ObjectId dimStyleId,
            double textH)
        {
            if (pt1.DistanceTo(pt2) < 1.0) return ObjectId.Null;

            RotatedDimension dim = new RotatedDimension(
                rotRad, pt1, pt2, dimLinePt, string.Empty, dimStyleId);
            dim.SetDatabaseDefaults();
            dim.Layer = LayerDim;
            dim.Dimtxt = textH;
            dim.Dimasz = textH * 0.65;
            dim.Dimgap = textH * 0.28;
            dim.Dimexe = textH * 0.42;
            dim.Dimexo = textH * 0.35;
            dim.Dimdec = 0;
            dim.Dimlfac = 1.0;
            dim.Dimscale = 1.0;
            dim.Dimtad = 1;
            dim.Dimtih = false;
            dim.Dimtoh = false;
            dim.Dimtmove = 2;
            ObjectId id = ms.AppendEntity(dim);
            tr.AddNewlyCreatedDBObject(dim, true);
            return id;
        }

        internal static void AppendSimSunText(
            Transaction tr,
            BlockTableRecord ms,
            Point3d pos,
            string content,
            ObjectId textStyleId,
            double height,
            string layer)
        {
            DBText txt = new DBText();
            txt.SetDatabaseDefaults();
            txt.Layer = layer;
            txt.TextStyleId = textStyleId;
            txt.Position = pos;
            txt.Height = height;
            txt.WidthFactor = 0.8;
            txt.TextString = content ?? string.Empty;
            ms.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }

        internal static void AppendFittedSimSunText(
            Transaction tr,
            BlockTableRecord ms,
            Point3d pos,
            string content,
            ObjectId textStyleId,
            double height,
            string layer,
            double maxWidth)
        {
            string text = content ?? string.Empty;
            double estW = EstimateSimSunTextWidth(text, height);
            double wf = 0.80;
            double fitH = height;
            if (maxWidth > 1.0 && estW > maxWidth)
            {
                double ratio = maxWidth / estW;
                if (ratio >= 0.60)
                {
                    wf = Math.Max(0.45, 0.80 * ratio);
                }
                else
                {
                    wf = 0.50;
                    fitH = Math.Max(height * 0.35, height * (maxWidth / Math.Max(1.0, estW * (wf / 0.80))));
                    double reEst = EstimateSimSunTextWidth(text, fitH) * (wf / 0.80);
                    if (reEst > maxWidth)
                        wf = Math.Max(0.32, wf * (maxWidth / reEst));
                }
            }
            DBText txt = new DBText();
            txt.SetDatabaseDefaults();
            txt.Layer = layer;
            txt.TextStyleId = textStyleId;
            txt.Position = pos;
            txt.Height = fitH;
            txt.WidthFactor = wf;
            txt.TextString = text;
            ms.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }

        private static double EstimateSimSunTextWidth(string content, double height)
        {
            if (string.IsNullOrEmpty(content)) return 0.0;
            double width = 0.0;
            foreach (char c in content)
            {
                width += (c > 127 ? 0.80 : 0.50) * height;
            }
            return width;
        }

        internal static void AppendCenteredSimSunText(
            Transaction tr,
            BlockTableRecord ms,
            Point3d centerPt,
            string content,
            ObjectId textStyleId,
            double height,
            string layer)
        {
            string s = content ?? string.Empty;
            double w = EstimateSimSunTextWidth(s, height);
            Point3d pos = new Point3d(centerPt.X - w * 0.5, centerPt.Y - height * 0.38, 0);
            AppendSimSunText(tr, ms, pos, s, textStyleId, height, layer);
        }

        public static ObjectId EnsureSimSunTextStyle(Database db)
        {
            var cfg = UserSettings.GetCadDisplaySettings();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                TextStyleTable tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                ObjectId styleId;
                if (tst.Has(cfg.TextStyleName))
                {
                    styleId = tst[cfg.TextStyleName];
                    TextStyleTableRecord existing = (TextStyleTableRecord)tr.GetObject(styleId, OpenMode.ForWrite);
                    existing.Font = new FontDescriptor(cfg.TextFontName, false, false, 134, 0);
                    existing.XScale = cfg.TextWidthFactor;
                }
                else
                {
                    tst.UpgradeOpen();
                    TextStyleTableRecord rec = new TextStyleTableRecord
                    {
                        Name = cfg.TextStyleName,
                        Font = new FontDescriptor(cfg.TextFontName, false, false, 134, 0),
                        XScale = cfg.TextWidthFactor
                    };
                    styleId = tst.Add(rec);
                    tr.AddNewlyCreatedDBObject(rec, true);
                }
                tr.Commit();
                return styleId;
            }
        }

        private static ObjectId EnsureSimSunDimStyle(Database db, ObjectId textStyleId, double textH)
        {
            var cfg = UserSettings.GetCadDisplaySettings();
            double scale = textH / Math.Max(0.5, cfg.BaseTextHeightMm);
            double arrowSize = cfg.DimArrowSizeMm * scale;
            double extExceed = cfg.DimExtExceedMm * scale;
            Color dimLineCol = Color.FromColorIndex(cfg.DimLineColor == 256 ? ColorMethod.ByLayer : ColorMethod.ByAci, cfg.DimLineColor);
            Color dimTextCol = Color.FromColorIndex(cfg.DimTextColor == 256 ? ColorMethod.ByLayer : ColorMethod.ByAci, cfg.DimTextColor);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                DimStyleTable dst = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
                ObjectId dimStyleId;
                if (dst.Has(cfg.DimStyleName))
                {
                    dimStyleId = dst[cfg.DimStyleName];
                    DimStyleTableRecord rec = (DimStyleTableRecord)tr.GetObject(dimStyleId, OpenMode.ForWrite);
                    rec.Dimtxsty = textStyleId;
                    rec.Dimtxt = textH;
                    rec.Dimasz = arrowSize;
                    rec.Dimexe = extExceed;
                    rec.Dimclrd = dimLineCol;
                    rec.Dimclre = dimLineCol;
                    rec.Dimclrt = dimTextCol;
                    rec.Dimdec = 0;
                    rec.Dimlfac = 1.0;
                    rec.Dimscale = 1.0;
                    rec.Dimtad = 1;
                    rec.Dimtih = false;
                    rec.Dimtoh = false;
                }
                else
                {
                    dst.UpgradeOpen();
                    DimStyleTableRecord rec = new DimStyleTableRecord
                    {
                        Name = cfg.DimStyleName,
                        Dimtxsty = textStyleId,
                        Dimtxt = textH,
                        Dimasz = arrowSize,
                        Dimexe = extExceed,
                        Dimclrd = dimLineCol,
                        Dimclre = dimLineCol,
                        Dimclrt = dimTextCol,
                        Dimdec = 0,
                        Dimlfac = 1.0,
                        Dimscale = 1.0,
                        Dimtad = 1,
                        Dimtih = false,
                        Dimtoh = false
                    };
                    dimStyleId = dst.Add(rec);
                    tr.AddNewlyCreatedDBObject(rec, true);
                }
                tr.Commit();
                return dimStyleId;
            }
        }

        internal static void EnsureDrawingLayers(Database db)
        {
            var cfg = UserSettings.GetCadDisplaySettings();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                LinetypeTable ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);

                ObjectId ltVisibleId = EnsureLinetype(db, tr, ltt, cfg.LinetypeVisible);
                ObjectId ltHiddenId = EnsureLinetype(db, tr, ltt, cfg.LinetypeHidden);
                ObjectId ltAxisId = EnsureLinetype(db, tr, ltt, cfg.LinetypeAxis);
                ObjectId ltDimId = EnsureLinetype(db, tr, ltt, cfg.LinetypeDim);
                ObjectId ltFrameId = EnsureLinetype(db, tr, ltt, cfg.LinetypeFrame);

                CreateOrUpdateLayer(tr, lt, cfg.LayerVisible, cfg.ColorVisible, ltVisibleId, LineWeight.LineWeight030);
                CreateOrUpdateLayer(tr, lt, cfg.LayerHidden, cfg.ColorHidden, ltHiddenId, LineWeight.LineWeight015);
                CreateOrUpdateLayer(tr, lt, cfg.LayerAxis, cfg.ColorAxis, ltAxisId, LineWeight.LineWeight013);
                CreateOrUpdateLayer(tr, lt, cfg.LayerDim, cfg.ColorDim, ltDimId, LineWeight.LineWeight018);
                CreateOrUpdateLayer(tr, lt, cfg.LayerFrame, cfg.ColorFrame, ltFrameId, LineWeight.LineWeight025);
                CreateOrUpdateLayer(tr, lt, AxisGridBuilder.LayerName, 8, ltAxisId, LineWeight.LineWeight013);

                tr.Commit();
            }
        }

        private static ObjectId EnsureLinetype(Database db, Transaction tr, LinetypeTable ltt, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return db.ContinuousLinetype;
            if (ltt.Has(name)) return ltt[name];
            // 公制中文 AutoCAD 优先加载 acadiso.lin（国标点划线/虚线比例更合理），缺失时回退 acad.lin
            foreach (string linFile in new[] { "acadiso.lin", "acad.lin" })
            {
                try
                {
                    db.LoadLineTypeFile(name, linFile);
                    if (ltt.Has(name)) return ltt[name];
                }
                catch (System.Exception exSilent4)
                {
                    System.Diagnostics.Trace.TraceWarning($"[SteelHlrDrawingService] 从 {linFile} 加载线型 {name} 失败: {exSilent4.Message}");
                }
            }
            return db.ContinuousLinetype;
        }

        private static void CreateOrUpdateLayer(
            Transaction tr,
            LayerTable lt,
            string name,
            short colorIndex,
            ObjectId linetypeId,
            LineWeight lw)
        {
            if (lt.Has(name))
            {
                LayerTableRecord existing = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForWrite);
                existing.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex);
                existing.LineWeight = lw;
                if (!linetypeId.IsNull) existing.LinetypeObjectId = linetypeId;
                return;
            }
            lt.UpgradeOpen();
            LayerTableRecord ltr = new LayerTableRecord
            {
                Name = name,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex),
                LineWeight = lw
            };
            if (!linetypeId.IsNull) ltr.LinetypeObjectId = linetypeId;
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }
        /// <summary>
        /// 切面出图：沿两点剖切线构建竖直剖切面，对所选三维钢板/参数化钢结构执行真实 ACIS 截面剖切，
        /// <summary>
        /// 计算所选实体的三维合并包围盒及中心点（供标准剖切平面默认居中定位使用）。
        /// </summary>
        public static bool ComputeSelectionBounds(
            Database db,
            IList<ObjectId> entityIds,
            out Point3d minPt,
            out Point3d maxPt,
            out Point3d centerPt)
        {
            minPt = Point3d.Origin;
            maxPt = Point3d.Origin;
            centerPt = Point3d.Origin;
            if (db == null || entityIds == null || entityIds.Count == 0) return false;

            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            bool hasAny = false;

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in entityIds)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;
                    try
                    {
                        Extents3d ext = ent.GeometricExtents;
                        if (ext.MinPoint.X < minX) minX = ext.MinPoint.X;
                        if (ext.MinPoint.Y < minY) minY = ext.MinPoint.Y;
                        if (ext.MinPoint.Z < minZ) minZ = ext.MinPoint.Z;
                        if (ext.MaxPoint.X > maxX) maxX = ext.MaxPoint.X;
                        if (ext.MaxPoint.Y > maxY) maxY = ext.MaxPoint.Y;
                        if (ext.MaxPoint.Z > maxZ) maxZ = ext.MaxPoint.Z;
                        hasAny = true;
                    }
                    catch (System.Exception exSilent5) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent5.Message); }
                }
                tr.Commit();
            }

            if (!hasAny || minX > maxX) return false;
            minPt = new Point3d(minX, minY, minZ);
            maxPt = new Point3d(maxX, maxY, maxZ);
            centerPt = new Point3d(
                (minX + maxX) * 0.5,
                (minY + maxY) * 0.5,
                (minZ + maxZ) * 0.5);
            return true;
        }

        /// <summary>
        /// 标准正交剖面出图（XOY 水平剖 / YOZ 法向 X / XOZ 法向 Y）。
        /// 在模型空间插入单个命名块 SS_SECTION_MARK，并输出带完整标注（总长、总高、关键分段尺寸、
        /// 板厚 t=xx、标高、材质、比例、图名、构件位号及剖切符号对应关系）的标准图幅二维图纸（图幅跟随 SS_DRAWCFG）。
        /// </summary>
        public static int GenerateStandardSectionCutDrawing(
            Database db,
            IList<ObjectId> entityIds,
            SectionCutPlaneKind planeKind,
            bool positiveDirection,
            double offsetMm,
            Point3d insertPt,
            string sectionLabel = "A")
        {
            var options = new SectionCutDrawingOptions
            {
                OutputToNewDwgFile = false,
                ExportPdf = false
            };
            var req = new SectionCutDrawingRequest
            {
                PlaneKind = planeKind,
                PositiveDirection = positiveDirection,
                OffsetMm = offsetMm,
                SectionLabel = sectionLabel
            };
            SectionCutBatchResult batch = GenerateStandardSectionCutDrawings(db, entityIds, new List<SectionCutDrawingRequest> { req }, insertPt, options);
            return batch == null ? 0 : batch.CutLoopCount;
        }

        /// <summary>
        /// 标准正交剖面批量出图：支持多剖面、真实图幅自动选比例/居中排版、轴网轴号轴距、
        /// 规范尺寸与标高、标注避让、自动构件材料表、独立 DWG / PDF 输出。
        /// </summary>
        public static SectionCutBatchResult GenerateStandardSectionCutDrawings(
            Database sourceDb,
            IList<ObjectId> entityIds,
            IList<SectionCutDrawingRequest> requests,
            Point3d insertOrigin,
            SectionCutDrawingOptions options)
        {
            var batch = new SectionCutBatchResult();
            if (sourceDb == null || entityIds == null || entityIds.Count == 0 || requests == null || requests.Count == 0)
                return batch;
            if (options == null) options = new SectionCutDrawingOptions();

            GaGridInfo grid = GeneralArrangementDrawingService.ReadAxisGrid(sourceDb);
            bool toNew = options.OutputToNewDwgFile && !string.IsNullOrWhiteSpace(options.NewDwgFilePath);
            string targetPath = toNew ? NormalizeDwgPath(options.NewDwgFilePath) : string.Empty;

            if (toNew && options.SplitDwgPerSheet)
            {
                string dir = !string.IsNullOrWhiteSpace(options.SplitDwgDirectory)
                    ? options.SplitDwgDirectory.Trim()
                    : (Path.GetDirectoryName(targetPath) ?? string.Empty);
                if (string.IsNullOrWhiteSpace(dir))
                    dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                Directory.CreateDirectory(dir);
                string baseName = Path.GetFileNameWithoutExtension(targetPath);
                foreach (SectionCutDrawingRequest req in requests)
                {
                    using (Database outDb = new Database(true, true))
                    using (WorkingDatabaseScope.Use(outDb))
                    {
                        EnsureMetricDatabase(outDb);
                        SectionCutDrawingResult one = RenderSectionSheetCore(sourceDb, outDb, entityIds, req, options, grid, Point3d.Origin, false, batch.Warnings);
                        if (one == null || one.CutLoopCount == 0)
                            continue;
                        string fileBase = baseName + "_" + SanitizeFileName(one.DrawingNo, one.SectionLabel + "-" + one.SectionLabel);
                        string sheetPath = Path.Combine(dir, fileBase + ".dwg");
                        SaveDatabaseToDwg(outDb, sheetPath);
                        one.OutputPath = sheetPath;
                        batch.Sheets.Add(one);
                        batch.OutputPaths.Add(sheetPath);
                        batch.CutEntityCount += one.CutEntityCount;
                        batch.CutLoopCount += one.CutLoopCount;
                        batch.UsedNativeHlr |= one.UsedNativeHlr;
                        if (options.ExportPdf)
                        {
                            string pdf = Path.ChangeExtension(sheetPath, ".pdf");
                            TryExportSectionPdf(outDb, new List<SectionCutDrawingResult> { one }, options, pdf, batch.PdfOutputPaths, batch.Warnings);
                        }
                    }
                }
                batch.OutputPath = dir;
                return batch;
            }

            if (toNew)
            {
                using (Database outDb = new Database(true, true))
                using (WorkingDatabaseScope.Use(outDb))
                {
                    EnsureMetricDatabase(outDb);
                    Point3d pos = insertOrigin;
                    foreach (SectionCutDrawingRequest req in requests)
                    {
                        SectionCutDrawingResult one = RenderSectionSheetCore(sourceDb, outDb, entityIds, req, options, grid, pos, false, batch.Warnings);
                        if (one == null || one.CutLoopCount == 0)
                            continue;
                        batch.Sheets.Add(one);
                        batch.CutEntityCount += one.CutEntityCount;
                        batch.CutLoopCount += one.CutLoopCount;
                        batch.UsedNativeHlr |= one.UsedNativeHlr;
                        pos = new Point3d(pos.X + one.FrameWidth + Math.Max(3000.0, one.FrameWidth * 0.08), pos.Y, 0);
                    }
                    if (batch.Sheets.Count > 0)
                    {
                        string dir = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                        SaveDatabaseToDwg(outDb, targetPath);
                        batch.OutputPath = targetPath;
                        batch.OutputPaths.Add(targetPath);
                        if (options.ExportPdf)
                        {
                            string pdfPath = !string.IsNullOrWhiteSpace(options.PdfOutputPath)
                                ? options.PdfOutputPath
                                : Path.ChangeExtension(targetPath, ".pdf");
                            TryExportSectionPdf(outDb, batch.Sheets, options, pdfPath, batch.PdfOutputPaths, batch.Warnings);
                        }
                    }
                }
                return batch;
            }

            // 写入当前 DWG：按顺序横向排布，单张时精确落在拾取点
            Point3d currentPos = insertOrigin;
            foreach (SectionCutDrawingRequest req in requests)
            {
                SectionCutDrawingResult one = RenderSectionSheetCore(sourceDb, sourceDb, entityIds, req, options, grid, currentPos, true, batch.Warnings);
                if (one == null || one.CutLoopCount == 0)
                    continue;
                batch.Sheets.Add(one);
                batch.CutEntityCount += one.CutEntityCount;
                batch.CutLoopCount += one.CutLoopCount;
                batch.UsedNativeHlr |= one.UsedNativeHlr;
                currentPos = new Point3d(currentPos.X + one.FrameWidth + Math.Max(3000.0, one.FrameWidth * 0.08), currentPos.Y, 0);
            }
            if (options.ExportPdf && batch.Sheets.Count > 0)
            {
                string pdfPath = !string.IsNullOrWhiteSpace(options.PdfOutputPath)
                    ? options.PdfOutputPath
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SteelStructureSuite_Section.pdf");
                TryExportSectionPdf(sourceDb, batch.Sheets, options, pdfPath, batch.PdfOutputPaths, batch.Warnings);
            }
            return batch;
        }

        internal static void TryExportSectionPdf(
            Database db,
            IList<SectionCutDrawingResult> sheets,
            SectionCutDrawingOptions options,
            string pdfPath,
            List<string> pdfOutputs,
            List<string> warnings)
        {
            if (db == null || sheets == null || sheets.Count == 0 || options == null || !options.ExportPdf) return;
            try
            {
                var frames = new List<PdfSheetFrame>();
                foreach (SectionCutDrawingResult s in sheets)
                {
                    GetStandardSheetPaperMm(NormalizeSheetSizeName(s.SheetSizeName, options.SheetSizeName), out double pw, out double ph);
                    frames.Add(new PdfSheetFrame
                    {
                        Title = s.DrawingNo + " " + s.Title,
                        OriginX = s.SheetOriginX,
                        OriginY = s.SheetOriginY,
                        FrameWidth = s.FrameWidth,
                        FrameHeight = s.FrameHeight,
                        PaperWidthMm = pw,
                        PaperHeightMm = ph
                    });
                }
                List<string> outputs = ModelSpacePdfExporter.ExportFramesToPdf(
                    db, frames, pdfPath, options.PdfSplitPerSheet, 4.0, options.MonochromePdf);
                if (pdfOutputs != null) pdfOutputs.AddRange(outputs);
            }
            catch (Exception ex)
            {
                if (warnings != null) warnings.Add("导出 PDF 失败：" + ex.Message);
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] 剖面导出 PDF 失败: " + ex.Message);
            }
        }

        private sealed class SectionBomRow
        {
            public string Tag = string.Empty;
            public string Section = string.Empty;
            public string Material = string.Empty;
            public int Count;
            public double SingleLengthMm;
            public double TotalWeightKg;
        }

        private static void AccumulateSectionBom(
            Dictionary<string, SectionBomRow> map,
            SteelStructureParams prm)
        {
            if (map == null || prm == null) return;
            try
            {
                foreach (MemberPartBillItem item in SteelStructureBuilder.CalculatePartBillItems(prm))
                {
                    if (item == null) continue;
                    string tag = string.IsNullOrWhiteSpace(prm.Tag) ? "—" : prm.Tag.Trim();
                    string secName = item.SectionName ?? string.Empty;
                    string mat = item.Material ?? prm.Material ?? string.Empty;
                    long len = (long)Math.Round(item.SingleLengthMm, 0);
                    string key = tag + "|" + secName + "|" + mat + "|" + len.ToString(CultureInfo.InvariantCulture);
                    SectionBomRow row;
                    if (!map.TryGetValue(key, out row))
                    {
                        row = new SectionBomRow
                        {
                            Tag = tag,
                            Section = secName,
                            Material = mat,
                            SingleLengthMm = item.SingleLengthMm
                        };
                        map[key] = row;
                    }
                    row.Count += Math.Max(1, item.Count);
                    row.TotalWeightKg += item.TotalWeightKg;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] 剖面构件表汇总失败: " + ex.Message);
            }
        }

        private static List<SectionBomRow> BuildSectionBomRows(
            Dictionary<string, SectionBomRow> detailMap,
            int maxRows)
        {
            var rows = detailMap == null
                ? new List<SectionBomRow>()
                : detailMap.Values
                    .OrderBy(r => r.Tag, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.Section, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.SingleLengthMm)
                    .ToList();
            if (rows.Count <= maxRows) return rows;

            // 明细行过多时按「截面+材质」汇总压缩，保证表格不溢出图框
            var merged = new Dictionary<string, SectionBomRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                string key = r.Section + "|" + r.Material;
                SectionBomRow m;
                if (!merged.TryGetValue(key, out m))
                {
                    m = new SectionBomRow { Tag = "—", Section = r.Section, Material = r.Material };
                    merged[key] = m;
                }
                m.Count += r.Count;
                m.TotalWeightKg += r.TotalWeightKg;
                m.SingleLengthMm = Math.Max(m.SingleLengthMm, r.SingleLengthMm);
            }
            var result = merged.Values
                .OrderByDescending(r => r.TotalWeightKg)
                .Take(Math.Max(1, maxRows - 1))
                .ToList();
            int shownWeightCount = result.Sum(r => r.Count);
            int totalCount = rows.Sum(r => r.Count);
            if (rows.Count > maxRows)
            {
                result.Add(new SectionBomRow
                {
                    Tag = "其余",
                    Section = "余 " + Math.Max(0, totalCount - shownWeightCount) + " 件",
                    Material = "详见汇总表",
                    Count = Math.Max(0, totalCount - shownWeightCount),
                    TotalWeightKg = Math.Max(0.0, rows.Sum(r => r.TotalWeightKg) - result.Sum(r => r.TotalWeightKg))
                });
            }
            return result;
        }

        private static SectionCutDrawingResult RenderSectionSheetCore(
            Database sourceDb,
            Database targetDb,
            IList<ObjectId> entityIds,
            SectionCutDrawingRequest request,
            SectionCutDrawingOptions options,
            GaGridInfo grid,
            Point3d insertPt,
            bool insertSectionMark,
            List<string> warnings)
        {
            var result = new SectionCutDrawingResult();
            if (sourceDb == null || targetDb == null || entityIds == null || entityIds.Count == 0 || request == null)
                return result;
            if (options == null) options = new SectionCutDrawingOptions();
            if (!ComputeSelectionBounds(sourceDb, entityIds, out Point3d bboxMin, out Point3d bboxMax, out Point3d bboxCenter))
                return result;

            SectionCutPlaneKind planeKind = request.PlaneKind;
            bool positiveDirection = request.PositiveDirection;
            double offsetMm = request.OffsetMm;

            SectionCutPlaneHelper.GetOrthonormalBasis(
                planeKind, positiveDirection,
                out double ux, out double uy, out double uz,
                out double vx, out double vy, out double vz,
                out double nx, out double ny, out double nz);

            Vector3d cutX = new Vector3d(ux, uy, uz);
            Vector3d cutY = new Vector3d(vx, vy, vz);
            Vector3d viewNormal = new Vector3d(nx, ny, nz);

            Vector3d axisUnit = planeKind == SectionCutPlaneKind.XOY
                ? Vector3d.ZAxis
                : (planeKind == SectionCutPlaneKind.YOZ ? Vector3d.XAxis : Vector3d.YAxis);
            Point3d cutOrigin = bboxCenter + axisUnit * offsetMm;

            double spanX = Math.Max(300.0, bboxMax.X - bboxMin.X);
            double spanY = Math.Max(300.0, bboxMax.Y - bboxMin.Y);
            double spanZ = Math.Max(300.0, bboxMax.Z - bboxMin.Z);
            double cutLineHalfSpan = planeKind == SectionCutPlaneKind.YOZ
                ? spanY * 0.58 + 200.0
                : spanX * 0.58 + 200.0;
            double maxBgDepth = planeKind == SectionCutPlaneKind.XOY
                ? Math.Max(1500.0, spanZ * 0.85)
                : (planeKind == SectionCutPlaneKind.YOZ ? Math.Max(1500.0, spanX * 0.85) : Math.Max(1500.0, spanY * 0.85));

            Plane cutPlane = new Plane(cutOrigin, viewNormal);
            Func<Point3d, Point2d> toCut2d = pt =>
            {
                Vector3d v = pt - cutOrigin;
                return new Point2d(v.DotProduct(cutX), v.DotProduct(cutY));
            };
            Func<Point3d, double> toDepth = pt => (pt - cutOrigin).DotProduct(viewNormal);

            var cutLoops = new List<List<Point2d>>();
            var cutOpenSegments = new List<Tuple<Point2d, Point2d>>();
            var bgPolys = new List<List<Point2d>>();
            var matList = new List<string>();
            var specList = new List<string>();
            var memberTags = new List<string>();
            var thicknessNotes = new List<string>();
            var memberCallouts = new List<Tuple<Point2d, string>>();
            var bomMap = new Dictionary<string, SectionBomRow>(StringComparer.OrdinalIgnoreCase);
            var hlrInputs = new List<Entity>();
            var tempSolids = new List<Solid3d>();
            SteelStructureParams firstParams = null;
            int cutEntityCount = 0;

            using (Transaction srcTr = sourceDb.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in entityIds)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = srcTr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;

                    bool hasParam = SteelDataStorage.TryReadParams(ent, out SteelStructureParams prm) && prm != null;
                    if (hasParam)
                    {
                        if (firstParams == null) firstParams = prm;
                        if (!string.IsNullOrWhiteSpace(prm.Material) && !matList.Contains(prm.Material))
                            matList.Add(prm.Material);
                        string spec = $"{prm.PrimarySectionDisplayName} ({prm.Material})";
                        if (!specList.Contains(spec)) specList.Add(spec);
                        if (!string.IsNullOrWhiteSpace(prm.Tag) && !memberTags.Contains(prm.Tag))
                            memberTags.Add(prm.Tag);
                        AccumulateSectionBom(bomMap, prm);
                    }

                    int beforeLoops = cutLoops.Count;
                    int beforeSegs = cutOpenSegments.Count;
                    if (ent is Solid3d solid)
                    {
                        ExtractSolidSectionLoops(solid, cutPlane, toCut2d, cutLoops, cutOpenSegments);
                    }
                    else if (hasParam)
                    {
                        using (Solid3d temp = SteelStructureBuilder.BuildCombinedSolid(prm))
                        {
                            if (temp != null)
                                ExtractSolidSectionLoops(temp, cutPlane, toCut2d, cutLoops, cutOpenSegments);
                        }
                    }

                    bool entityWasSliced = (cutLoops.Count > beforeLoops) || (cutOpenSegments.Count > beforeSegs);
                    if (entityWasSliced)
                    {
                        cutEntityCount++;
                        string thickText = ResolveThicknessLabel(prm);
                        if (!string.IsNullOrWhiteSpace(thickText) && !thicknessNotes.Contains(thickText))
                            thicknessNotes.Add(thickText);

                        if (TryComputeLoopsAnchor(cutLoops, beforeLoops, cutLoops.Count, out Point2d anchorPt))
                        {
                            string tagPart = hasParam && !string.IsNullOrWhiteSpace(prm.Tag) ? prm.Tag : string.Empty;
                            string callout = !string.IsNullOrWhiteSpace(tagPart) && !string.IsNullOrWhiteSpace(thickText)
                                ? tagPart + " (" + thickText + ")"
                                : (!string.IsNullOrWhiteSpace(tagPart) ? tagPart : thickText);
                            if (!string.IsNullOrWhiteSpace(callout))
                                memberCallouts.Add(Tuple.Create(anchorPt, callout));
                        }
                    }

                    // 计算实体整体深度范围，决定是否加入背景投影
                    bool entityInDepth = false;
                    bool entityStraddles = false;
                    try
                    {
                        Extents3d ext = ent.GeometricExtents;
                        double eMin = double.MaxValue, eMax = double.MinValue;
                        Point3d[] cs = GetBoxCorners(ext);
                        foreach (Point3d c in cs)
                        {
                            double d = toDepth(c);
                            if (d < eMin) eMin = d;
                            if (d > eMax) eMax = d;
                        }
                        entityStraddles = eMin <= 5.0 && eMax >= -5.0;
                        entityInDepth = eMax >= -5.0 && eMin <= maxBgDepth;
                    }
                    catch { }

                    bool includeBackground = entityInDepth && !(entityStraddles && entityWasSliced);
                    if (includeBackground && options.UseRealHlrBackground)
                    {
                        if (ent is Solid3d sEnt && !entityWasSliced)
                        {
                            hlrInputs.Add(sEnt);
                        }
                        else if (hasParam)
                        {
                            try
                            {
                                Solid3d built = SteelStructureBuilder.BuildCombinedSolid(prm);
                                if (built != null)
                                {
                                    tempSolids.Add(built);
                                    hlrInputs.Add(built);
                                }
                            }
                            catch { }
                        }
                    }

                    if (hasParam)
                    {
                        var worldParts = PlaceStructureInWorld(prm);
                        foreach (var part in worldParts)
                        {
                            if (part.Solid == null) continue;
                            try
                            {
                                Extents3d ext = part.Solid.GeometricExtents;
                                double dMin = double.MaxValue, dMax = double.MinValue;
                                Point3d[] corners = GetBoxCorners(ext);
                                foreach (Point3d c in corners)
                                {
                                    double d = toDepth(c);
                                    if (d < dMin) dMin = d;
                                    if (d > dMax) dMax = d;
                                }

                                bool straddlesCut = (dMin <= 5.0 && dMax >= -5.0);
                                if (straddlesCut && entityWasSliced) continue;
                                if (dMax < -5.0 || dMin > maxBgDepth) continue;

                                List<Point2d> samples = GetPartProjectedSamplePoints(part, toCut2d);
                                if (samples.Count >= 3)
                                {
                                    List<Point2d> hull = ConvexHull(samples);
                                    if (hull.Count >= 3) bgPolys.Add(hull);
                                }
                            }
                            catch (System.Exception exSilent6) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent6.Message); }
                            finally
                            {
                                try { part.Solid.Dispose(); } catch (System.Exception exSilent7) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent7.Message); }
                            }
                        }
                    }
                }

                if (cutLoops.Count == 0 && cutOpenSegments.Count == 0 && bgPolys.Count == 0 && hlrInputs.Count == 0)
                {
                    srcTr.Commit();
                    return result;
                }

                double minU = double.MaxValue, maxU = double.MinValue;
                double minV = double.MaxValue, maxV = double.MinValue;
                foreach (var loop in cutLoops)
                {
                    foreach (Point2d pt in loop)
                    {
                        if (pt.X < minU) minU = pt.X;
                        if (pt.X > maxU) maxU = pt.X;
                        if (pt.Y < minV) minV = pt.Y;
                        if (pt.Y > maxV) maxV = pt.Y;
                    }
                }
                foreach (var seg in cutOpenSegments)
                {
                    minU = Math.Min(minU, Math.Min(seg.Item1.X, seg.Item2.X));
                    maxU = Math.Max(maxU, Math.Max(seg.Item1.X, seg.Item2.X));
                    minV = Math.Min(minV, Math.Min(seg.Item1.Y, seg.Item2.Y));
                    maxV = Math.Max(maxV, Math.Max(seg.Item1.Y, seg.Item2.Y));
                }
                foreach (var poly in bgPolys)
                {
                    foreach (Point2d pt in poly)
                    {
                        if (pt.X < minU) minU = pt.X;
                        if (pt.X > maxU) maxU = pt.X;
                        if (pt.Y < minV) minV = pt.Y;
                        if (pt.Y > maxV) maxV = pt.Y;
                    }
                }
                if (minU > maxU || minV > maxV) { minU = -500; maxU = 500; minV = -500; maxV = 500; }

                double viewW = Math.Max(100.0, maxU - minU);
                double viewH = Math.Max(100.0, maxV - minV);

                string tag = string.IsNullOrWhiteSpace(request.SectionLabel) ? "A" : request.SectionLabel.Trim().ToUpperInvariant();
                string sheetSizeName = NormalizeSheetSizeName(options.SheetSizeName, ResolvePreferredSheetSizeName());
                GetStandardSheetPaperMm(sheetSizeName, out double paperW, out double paperH);
                var disp = UserSettings.GetCadDisplaySettings();
                double baseTextH = Math.Max(2.5, disp.BaseTextHeightMm);
                double borderLeftMm = 25.0;
                double borderOtherMm = 10.0;
                double tbWmm = 180.0;
                double tbHmm = 32.0;
                const double leftDimReserveMm = 30.0;
                const double rightReserveMm = 16.0;
                const double bottomDimTitleReserveMm = 60.0;
                const double tableTitleRowFactor = 1.5;

                int maxTableRows = Math.Max(4, Math.Min(14, (int)Math.Floor((paperH - tbHmm - 110.0) / (2.3 * baseTextH))));
                List<SectionBomRow> bomRows = options.IncludeMemberTable ? BuildSectionBomRows(bomMap, maxTableRows) : new List<SectionBomRow>();
                bool hasTable = bomRows.Count > 0;
                double tableBandMm = hasTable ? (bomRows.Count + 3) * 2.3 * baseTextH + 2.0 : 0.0;

                // 顶部标签预留行数（位号引线分布）+ 真实可用区选比例
                int labelCount = memberCallouts.Count;
                int estimatedLabelRows = labelCount <= 0 ? 0 : Math.Max(1, Math.Min(4, (int)Math.Ceiling(labelCount / 7.0)));
                double topLabelReserveMm = (estimatedLabelRows + 1) * (baseTextH * 2.0) + 12.0;
                double availPaperW = Math.Max(60.0, paperW - borderLeftMm - borderOtherMm - leftDimReserveMm - rightReserveMm);
                double availPaperH = Math.Max(50.0, paperH - borderOtherMm * 2.0 - tbHmm - tableBandMm - bottomDimTitleReserveMm - topLabelReserveMm);
                double scale;
                if (options.AutoScale)
                {
                    double rawScale = Math.Max(1.0, Math.Max(viewW / availPaperW, viewH / availPaperH));
                    scale = SectionCutPlaneHelper.NormalizeEngineeringScale(rawScale);
                }
                else
                {
                    scale = Math.Max(1.0, options.DrawingScale);
                }
                double textH = Math.Max(3.5 * scale, 18.0);
                double dimStep = textH * 2.45;
                double borderLeft = borderLeftMm * scale;
                double borderOther = borderOtherMm * scale;
                double frameW = paperW * scale;
                double frameH = paperH * scale;
                double tbW = tbWmm * scale;
                double tbH = tbHmm * scale;
                double tableW = tbW;
                double tableRowH = textH * 2.3;
                double tableTitleH = textH * tableTitleRowFactor;
                double tableGridH = hasTable ? (bomRows.Count + 2) * tableRowH : 0.0;
                double tableH = hasTable ? tableGridH + tableTitleH : 0.0;
                double tableBottomY = insertPt.Y + borderOther + tbH;

                // 让图形居中落在真实图幅可用区：扣除左侧尺寸/轴号、下方尺寸+图名、右下表格与顶部位号带
                double areaX0 = insertPt.X + borderLeft + leftDimReserveMm * scale;
                double areaX1 = insertPt.X + frameW - borderOther - rightReserveMm * scale;
                double areaY0 = insertPt.Y + borderOther + tbH + tableH + (hasTable ? 6.0 * scale : 4.0 * scale) + bottomDimTitleReserveMm * scale;
                double areaY1 = insertPt.Y + frameH - borderOther - (topLabelReserveMm + 4.0) * scale;
                if (areaY1 <= areaY0 + viewH + dimStep * 4.0)
                {
                    // 极端情况下保证基本绘图区可容纳视图
                    areaY0 = insertPt.Y + borderOther + tbH + tableH + 4.0 * scale;
                    areaY1 = insertPt.Y + frameH - borderOther - 18.0 * scale;
                }
                double plotCx = 0.5 * (areaX0 + areaX1);
                double plotCy = 0.5 * (areaY0 + areaY1);
                double viewCx = 0.5 * (minU + maxU);
                double viewCy = 0.5 * (minV + maxV);
                Point3d viewBase = new Point3d(plotCx - viewCx, plotCy - viewCy, 0.0);
                double drawMinX = viewBase.X + minU;
                double drawMaxX = viewBase.X + maxU;
                double drawMinY = viewBase.Y + minV;
                double drawMaxY = viewBase.Y + maxV;

                string planeShort = planeKind.ToString();
                string dirDisplay = SectionCutPlaneHelper.GetDirectionDisplayName(planeKind, positiveDirection);
                string axisName = SectionCutPlaneHelper.GetNormalAxisName(planeKind);
                double actualCoord = planeKind == SectionCutPlaneKind.XOY
                    ? cutOrigin.Z
                    : (planeKind == SectionCutPlaneKind.YOZ ? cutOrigin.X : cutOrigin.Y);

                string drawingNo = string.IsNullOrWhiteSpace(options.DrawingNoPrefix)
                    ? tag + "-" + tag
                    : options.DrawingNoPrefix.Trim() + tag + "-" + tag;
                if (!string.IsNullOrWhiteSpace(request.AxisLabel))
                    drawingNo = (string.IsNullOrWhiteSpace(options.DrawingNoPrefix) ? string.Empty : options.DrawingNoPrefix.Trim())
                        + SanitizeFileName(request.AxisLabel.Trim(), tag) + "-" + tag;

                string titleCore = !string.IsNullOrWhiteSpace(options.CustomSheetTitle)
                    ? options.CustomSheetTitle.Trim()
                    : tag + "-" + tag + " 剖面图" + (string.IsNullOrWhiteSpace(request.AxisLabel) ? string.Empty : "（" + request.AxisLabel.Trim() + " 轴）");
                string caption = titleCore;

                SteelStructureParams sheetParams = firstParams ?? new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Tag = drawingNo
                };
                string sectionSummary = specList.Count > 0
                    ? (specList.Count <= 2 ? string.Join(" / ", specList) : specList[0] + " 等 " + specList.Count + " 种")
                    : (firstParams != null ? sheetParams.PrimarySectionDisplayName + " (" + sheetParams.Material + ")" : "见设计文件");
                string materialSummary = hasTable ? "详见构件材料表" : sectionSummary;

                EnsureDrawingLayers(targetDb);
                ObjectId textStyleId = EnsureSimSunTextStyle(targetDb);
                ObjectId dimStyleId = EnsureSimSunDimStyle(targetDb, textStyleId, textH);

                bool hlrUsed = false;
                using (Transaction tr = targetDb.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(targetDb.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    // 1. 剖切符号块只写入源模型（独立 DWG 中不保留三维剖切块，避免孤立）
                    if (insertSectionMark && ReferenceEquals(sourceDb, targetDb))
                    {
                        AppendSectionMarkBlockReference(
                            tr, targetDb, bt, ms, cutOrigin, cutX, viewNormal,
                            cutLineHalfSpan, tag, textStyleId, Math.Max(textH, 40.0));
                    }

                    // 2. 标准图框与标题栏（图名/图号/比例/工程名称等规范填写）
                    var frameOpts = new DrawingGenerationOptions
                    {
                        SheetSizeName = sheetSizeName,
                        ProjectName = options.ProjectName ?? string.Empty,
                        DrawingNoPrefix = string.Empty,
                        Designer = options.Designer ?? string.Empty,
                        Reviewer = options.Reviewer ?? string.Empty,
                        Approver = options.Approver ?? string.Empty,
                        CustomSheetTitle = caption
                    };
                    var frameMeta = new SteelStructureParams
                    {
                        StructureType = ParametricStructureType.SteelPlate,
                        Tag = drawingNo,
                        Material = firstParams != null ? firstParams.Material : "Q355B",
                        ColumnSection = firstParams != null ? firstParams.ColumnSection : null
                    };
                    DrawStandardSheetFrameAndTitleBlock(
                        tr, ms, frameMeta, insertPt, sheetSizeName, frameW, frameH,
                        borderLeft, borderOther, textStyleId, textH, scale,
                        caption, materialSummary, frameOpts);

                    // 3. 背景投影：优先真实 HLR 消隐，不可用时回退轮廓投影
                    if (options.UseRealHlrBackground && hlrInputs.Count > 0)
                    {
                        if (AsdkHlrNativeClient.TryCreate(out AsdkHlrNativeClient hlr, out _))
                        {
                            try
                            {
                                Vector3d hlrViewDir = cutX.CrossProduct(cutY);
                                if (hlrViewDir.Length < 1e-6) hlrViewDir = -viewNormal;
                                else hlrViewDir = hlrViewDir.GetNormal();
                                // HLR 约定：right = up × viewDir，此处由 cutX/cutY 显式构造，保证与 toCut2d 完全同向
                                int beforeHlr = 0;
                                foreach (ObjectId _ in ms) beforeHlr++;
                                AsdkHlrNativeClient.HlrRunResult hr = hlr.ProjectSolidsToBlock(
                                    ms, hlrInputs, cutOrigin, hlrViewDir, cutY,
                                    new Point2d(viewBase.X, viewBase.Y),
                                    options.IncludeHiddenLines, LayerVisible, LayerHidden,
                                    hideTangents: true, uniteSolids: false);
                                hlrUsed = (hr.VisibleCount + hr.HiddenCount) > 0;
                                if (hlrUsed)
                                {
                                    int seen = 0;
                                    foreach (ObjectId oid in ms)
                                    {
                                        if (seen++ < beforeHlr) continue;
                                        Entity he = tr.GetObject(oid, OpenMode.ForWrite, false) as Entity;
                                        if (he == null || he.IsErased) continue;
                                        he.LinetypeScale = ResolveUniformLinetypeScale(scale);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                if (warnings != null) warnings.Add($"原生 HLR 背景投影失败，已回退轮廓投影：{ex.Message}");
                            }
                            finally
                            {
                                try { hlr.CleanCache(); } catch { }
                            }
                        }
                    }
                    if (!hlrUsed)
                    {
                        foreach (var poly in bgPolys)
                            DrawClosedPolyline2D(tr, ms, viewBase, poly, LayerVisible);
                    }

                    // 4. 真实剖切闭合轮廓（粗实线 0.50mm）+ ANSI31 填充
                    double hatchScale = Math.Max(1.0, Math.Min(50.0, Math.Max(viewW, viewH) / 260.0));
                    foreach (var loop in cutLoops)
                    {
                        ObjectId loopId = AppendClosedSectionPolyline(tr, ms, viewBase, loop, LayerVisible);
                        if (!loopId.IsNull)
                        {
                            try
                            {
                                Entity loopEnt = tr.GetObject(loopId, OpenMode.ForWrite, false) as Entity;
                                if (loopEnt != null) loopEnt.LineWeight = LineWeight.LineWeight050;
                            }
                            catch { }
                            if (options.IncludeCutHatch)
                                TryAppendSectionHatch(tr, ms, loopId, LayerFrame, hatchScale);
                        }
                    }
                    foreach (var seg in cutOpenSegments)
                    {
                        AppendLine2D(tr, ms, viewBase, seg.Item1.X, seg.Item1.Y, seg.Item2.X, seg.Item2.Y, LayerVisible);
                    }

                    // 5. 轴网：轴号气泡 + 轴线（XOZ 用 X 轴，YOZ 用 Y 轴，XOY 双向）
                    var verticalAxisEntries = new List<Tuple<double, string>>();
                    var horizontalAxisEntries = new List<Tuple<double, string>>();
                    bool hasAxes = options.IncludeAxisLines && grid != null && grid.HasAxes;
                    if (hasAxes)
                    {
                        double axisTol = Math.Max(textH * 2.5, (maxU - minU) * 0.02);
                        if (planeKind != SectionCutPlaneKind.XOY)
                        {
                            bool useX = planeKind == SectionCutPlaneKind.XOZ;
                            var axes = useX ? grid.XAxes : grid.YAxes;
                            foreach (GaAxisLine ax in axes)
                            {
                                Point3d refPt = useX ? new Point3d(ax.CoordMm, 0, 0) : new Point3d(0, ax.CoordMm, 0);
                                double u = toCut2d(refPt).X;
                                if (u < minU - axisTol || u > maxU + axisTol) continue;
                                if (!verticalAxisEntries.Any(e => Math.Abs(e.Item1 - u) < 1.0))
                                    verticalAxisEntries.Add(Tuple.Create(u, ax.Label));
                            }
                            verticalAxisEntries.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                        }
                        else
                        {
                            double axisTolX = Math.Max(textH * 2.5, (maxU - minU) * 0.02);
                            double axisTolY = Math.Max(textH * 2.5, (maxV - minV) * 0.02);
                            foreach (GaAxisLine ax in grid.XAxes)
                            {
                                double u = toCut2d(new Point3d(ax.CoordMm, cutOrigin.Y, cutOrigin.Z)).X;
                                if (u < minU - axisTolX || u > maxU + axisTolX) continue;
                                if (!verticalAxisEntries.Any(e => Math.Abs(e.Item1 - u) < 1.0))
                                    verticalAxisEntries.Add(Tuple.Create(u, ax.Label));
                            }
                            foreach (GaAxisLine ay in grid.YAxes)
                            {
                                double v = toCut2d(new Point3d(cutOrigin.X, ay.CoordMm, cutOrigin.Z)).Y;
                                if (v < minV - axisTolY || v > maxV + axisTolY) continue;
                                if (!horizontalAxisEntries.Any(e => Math.Abs(e.Item1 - v) < 1.0))
                                    horizontalAxisEntries.Add(Tuple.Create(v, ay.Label));
                            }
                            verticalAxisEntries.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                            horizontalAxisEntries.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                        }
                    }

                    // 6. 尺寸标注：轴距链 + 总尺寸 + 外包尺寸（无轴网时回退关键断点）
                    int uDimRows = 0;
                    int vDimRows = 0;
                    double bottomMostDimY = drawMinY;
                    if (options.IncludeDimensions)
                    {
                        List<double> uCoords = new List<double>();
                        if (verticalAxisEntries.Count >= 2)
                        {
                            foreach (var e in verticalAxisEntries) uCoords.Add(viewBase.X + e.Item1);
                        }
                        else
                        {
                            List<double> breaks = CollectKeyBreakpoints(cutLoops, minU, maxU, isHorizontal: true, viewW);
                            foreach (double u in breaks) uCoords.Add(viewBase.X + u);
                        }
                        uCoords.Sort();
                        uCoords = uCoords.Where((v, i) => i == 0 || Math.Abs(v - uCoords[i - 1]) > 1.0).ToList();
                        double uLeft = drawMinX;
                        double uRight = drawMaxX;
                        if (uCoords.Count >= 2)
                        {
                            uDimRows = 1;
                            for (int i = 0; i < uCoords.Count - 1; i++)
                            {
                                if (uCoords[i + 1] - uCoords[i] < 1.0) continue;
                                AppendLinearDim(tr, ms,
                                    new Point3d(uCoords[i], drawMinY, 0),
                                    new Point3d(uCoords[i + 1], drawMinY, 0),
                                    new Point3d(0.5 * (uCoords[i] + uCoords[i + 1]), drawMinY - dimStep, 0),
                                    0.0, dimStyleId, textH);
                            }
                            double spanAxis = uCoords[uCoords.Count - 1] - uCoords[0];
                            if (uCoords.Count > 2)
                            {
                                uDimRows = 2;
                                AppendLinearDim(tr, ms,
                                    new Point3d(uCoords[0], drawMinY, 0),
                                    new Point3d(uCoords[uCoords.Count - 1], drawMinY, 0),
                                    new Point3d(0.5 * (uCoords[0] + uCoords[uCoords.Count - 1]), drawMinY - dimStep * 2.0, 0),
                                    0.0, dimStyleId, textH);
                            }
                            if (Math.Abs((uRight - uLeft) - spanAxis) >= Math.Max(textH * 0.8, 20.0))
                            {
                                uDimRows = Math.Max(uDimRows, 2) + 1;
                                AppendLinearDim(tr, ms,
                                    new Point3d(uLeft, drawMinY, 0),
                                    new Point3d(uRight, drawMinY, 0),
                                    new Point3d(0.5 * (uLeft + uRight), drawMinY - dimStep * uDimRows, 0),
                                    0.0, dimStyleId, textH);
                            }
                        }
                        else
                        {
                            uDimRows = 1;
                            AppendLinearDim(tr, ms,
                                new Point3d(uLeft, drawMinY, 0), new Point3d(uRight, drawMinY, 0),
                                new Point3d(0.5 * (uLeft + uRight), drawMinY - dimStep, 0),
                                0.0, dimStyleId, textH);
                        }
                        bottomMostDimY = drawMinY - dimStep * Math.Max(1, uDimRows);

                        // 竖向尺寸：有三维轴网标高用层高链，否则用剖切关键断点
                        List<double> vCoords = new List<double>();
                        if (planeKind != SectionCutPlaneKind.XOY && grid != null && grid.Levels.Count >= 2)
                        {
                            foreach (GaLevelMark lv in grid.Levels)
                            {
                                double v = toCut2d(new Point3d(cutOrigin.X, cutOrigin.Y, lv.ElevationMm)).Y;
                                if (v < minV - Math.Max(textH * 2.0, viewH * 0.05) || v > maxV + Math.Max(textH * 2.0, viewH * 0.05)) continue;
                                vCoords.Add(viewBase.Y + v);
                            }
                        }
                        if (vCoords.Count < 2)
                        {
                            List<double> vBreaks = CollectKeyBreakpoints(cutLoops, minV, maxV, isHorizontal: false, viewH);
                            foreach (double v in vBreaks) vCoords.Add(viewBase.Y + v);
                        }
                        vCoords.Sort();
                        vCoords = vCoords.Where((v, i) => i == 0 || Math.Abs(v - vCoords[i - 1]) > 1.0).ToList();
                        if (vCoords.Count >= 2)
                        {
                            vDimRows = 1;
                            for (int i = 0; i < vCoords.Count - 1; i++)
                            {
                                AppendLinearDim(tr, ms,
                                    new Point3d(drawMinX, vCoords[i], 0),
                                    new Point3d(drawMinX, vCoords[i + 1], 0),
                                    new Point3d(drawMinX - dimStep, 0.5 * (vCoords[i] + vCoords[i + 1]), 0),
                                    Math.PI * 0.5, dimStyleId, textH);
                            }
                            double spanV = vCoords[vCoords.Count - 1] - vCoords[0];
                            if (vCoords.Count > 2)
                            {
                                vDimRows = 2;
                                AppendLinearDim(tr, ms,
                                    new Point3d(drawMinX, vCoords[0], 0),
                                    new Point3d(drawMinX, vCoords[vCoords.Count - 1], 0),
                                    new Point3d(drawMinX - dimStep * 2.0, 0.5 * (vCoords[0] + vCoords[vCoords.Count - 1]), 0),
                                    Math.PI * 0.5, dimStyleId, textH);
                            }
                            if (Math.Abs((drawMaxY - drawMinY) - spanV) >= Math.Max(textH * 0.8, 20.0))
                            {
                                vDimRows = Math.Max(vDimRows, 2) + 1;
                                AppendLinearDim(tr, ms,
                                    new Point3d(drawMinX, drawMinY, 0),
                                    new Point3d(drawMinX, drawMaxY, 0),
                                    new Point3d(drawMinX - dimStep * vDimRows, 0.5 * (drawMinY + drawMaxY), 0),
                                    Math.PI * 0.5, dimStyleId, textH);
                            }
                        }
                        else
                        {
                            vDimRows = 1;
                            AppendLinearDim(tr, ms,
                                new Point3d(drawMinX, drawMinY, 0), new Point3d(drawMinX, drawMaxY, 0),
                                new Point3d(drawMinX - dimStep, 0.5 * (drawMinY + drawMaxY), 0),
                                Math.PI * 0.5, dimStyleId, textH);
                        }
                    }

                    // 7. 轴线圈与轴号气泡（竖向轴线在底部最外侧，水平轴线在右侧）
                    double axisLineTop = drawMaxY + textH * 1.2;
                    double axisBubbleRadius = 1.5 * textH;
                    double axisBubbleLabelH = textH * 0.9;
                    double bottomMostY = bottomMostDimY;
                    if (verticalAxisEntries.Count > 0)
                    {
                        double bubbleY = bottomMostDimY - dimStep * 0.95 - axisBubbleRadius;
                        foreach (var e in verticalAxisEntries)
                        {
                            double sx = viewBase.X + e.Item1;
                            AppendSectionAxisLine(tr, ms, sx, bubbleY + axisBubbleRadius, sx, axisLineTop, LayerAxis, scale);
                            DrawSectionAxisBubble(tr, ms, sx, bubbleY, axisBubbleRadius, e.Item2, textStyleId, axisBubbleLabelH, LayerAxis);
                        }
                        bottomMostY = bubbleY - axisBubbleRadius;
                    }
                    if (horizontalAxisEntries.Count > 0)
                    {
                        double bubbleX = drawMaxX + dimStep * 1.1 + axisBubbleRadius;
                        foreach (var e in horizontalAxisEntries)
                        {
                            double sy = viewBase.Y + e.Item1;
                            AppendSectionAxisLine(tr, ms, drawMinX - dimStep * 0.6, sy, bubbleX - axisBubbleRadius, sy, LayerAxis, scale);
                            DrawSectionAxisBubble(tr, ms, bubbleX, sy, axisBubbleRadius, e.Item2, textStyleId, axisBubbleLabelH, LayerAxis);
                        }
                    }

                    // 8. 标高符号（立面剖面；优先三维轴网楼层标高，无轴网取视图底/顶）
                    bool hasLevelMarkers = false;
                    if (options.IncludeLevelMarks && planeKind != SectionCutPlaneKind.XOY)
                    {
                        var levelYs = new List<Tuple<double, double>>();
                        if (grid != null && grid.HasLevels)
                        {
                            foreach (GaLevelMark lv in grid.Levels)
                            {
                                double v = toCut2d(new Point3d(cutOrigin.X, cutOrigin.Y, lv.ElevationMm)).Y;
                                if (v < minV - textH * 0.6 || v > maxV + textH * 0.6) continue;
                                levelYs.Add(Tuple.Create(v, lv.ElevationMm));
                            }
                        }
                        if (levelYs.Count == 0)
                        {
                            double elevBottom = cutOrigin.Z + minV;
                            double elevTop = cutOrigin.Z + maxV;
                            levelYs.Add(Tuple.Create(minV, elevBottom));
                            if (maxV - minV > textH * 2.5)
                                levelYs.Add(Tuple.Create(maxV, elevTop));
                        }
                        levelYs = levelYs
                            .GroupBy(t => Math.Round(t.Item1, 1))
                            .Select(g => g.First())
                            .OrderBy(t => t.Item1)
                            .ToList();
                        double markerX = drawMaxX + textH * 2.2;
                        foreach (var lv in levelYs)
                        {
                            AppendElevationMarker(tr, ms, markerX, viewBase.Y + lv.Item1, lv.Item2, textStyleId, textH);
                        }
                        hasLevelMarkers = levelYs.Count > 0;
                    }

                    // 9. 构件位号引线与标注（避让：顶部成行排布 + 碰撞求解 + 避开右侧标高符号）
                    if (options.IncludeMemberTags && memberCallouts.Count > 0)
                    {
                        double labelH = textH * 0.86;
                        double labelGap = textH * 0.55;
                        double rowStep = labelH * 2.0;
                        var dedupCallouts = new Dictionary<string, Tuple<Point2d, string>>(StringComparer.OrdinalIgnoreCase);
                        foreach (var c in memberCallouts)
                        {
                            if (!dedupCallouts.ContainsKey(c.Item2)) dedupCallouts[c.Item2] = c;
                        }
                        var calloutList = dedupCallouts.Values
                            .OrderBy(c => viewBase.X + c.Item1.X)
                            .ToList();

                        double labelMaxX = hasLevelMarkers ? drawMaxX - textH : drawMaxX;
                        double labelMinX = drawMinX;
                        double startY = drawMaxY + labelH * 2.2;
                        double maxLabelY = insertPt.Y + frameH - borderOther - textH * 1.2;
                        var boxes = new List<LabelBox2D>();
                        for (int i = 0; i < calloutList.Count; i++)
                        {
                            string txt = calloutList[i].Item2;
                            double w = EstimateLabelTextWidth(txt, labelH) + labelH * 0.9;
                            double h = labelH * 1.25;
                            double desiredX = viewBase.X + calloutList[i].Item1.X - w * 0.5;
                            double x = desiredX;
                            double y = startY;
                            if (i > 0)
                            {
                                // 依次向右排布；超出右边界则换上一行
                                LabelBox2D prev = boxes[i - 1];
                                if (Math.Abs(y - prev.Y) < 1.0)
                                {
                                    if (x < prev.X + prev.Width + labelGap)
                                        x = prev.X + prev.Width + labelGap;
                                    if (x + w > labelMaxX)
                                    {
                                        y = prev.Y + rowStep;
                                        x = Math.Max(labelMinX, desiredX);
                                    }
                                }
                            }
                            if (x + w > labelMaxX) x = Math.Max(labelMinX, labelMaxX - w);
                            if (x < labelMinX) x = labelMinX;
                            if (y + h > maxLabelY) y = Math.Max(startY, maxLabelY - h);
                            boxes.Add(new LabelBox2D
                            {
                                Id = "L" + i,
                                X = x,
                                Y = y,
                                Width = w,
                                Height = h
                            });
                        }
                        DrawingLabelLayoutSolver.Resolve2DLabelOverlaps(boxes, labelGap * 0.5, startY, maxLabelY + rowStep * 4.0);
                        for (int i = 0; i < calloutList.Count && i < boxes.Count; i++)
                        {
                            LabelBox2D box = boxes[i];
                            string txt = calloutList[i].Item2;
                            Point2d anchor2d = calloutList[i].Item1;
                            Point3d anchor = new Point3d(viewBase.X + anchor2d.X, viewBase.Y + anchor2d.Y, 0);
                            double attachX = Math.Max(box.X + labelH * 0.3, Math.Min(box.X + box.Width - labelH * 0.3, anchor.X));
                            double shelfY = box.Y - labelH * 0.28;
                            Point3d knee = new Point3d(attachX, shelfY, 0);
                            Point3d shelfL = new Point3d(box.X, shelfY, 0);
                            Point3d shelfR = new Point3d(box.X + box.Width, shelfY, 0);
                            AppendLineEntity(tr, ms, anchor, knee, LayerDim);
                            AppendLineEntity(tr, ms, shelfL, shelfR, LayerDim);
                            AppendSimSunText(tr, ms, new Point3d(box.X + labelH * 0.45, shelfY + labelH * 0.32, 0),
                                txt, textStyleId, labelH, LayerDim);
                        }
                    }

                    // 10. 图名（双下划线）与说明
                    double titleY = bottomMostY - textH * 2.2;
                    double minTitleY = insertPt.Y + borderOther + tbH + tableH + textH * 1.4;
                    if (titleY < minTitleY) titleY = minTitleY;
                    double titleCenterX = 0.5 * (drawMinX + drawMaxX);
                    string titleText = titleCore + "  比例 1:" + scale.ToString("0.#", CultureInfo.InvariantCulture);
                    AppendCenteredSimSunText(tr, ms, new Point3d(titleCenterX, titleY, 0), titleText, textStyleId, textH * 1.1, LayerFrame);
                    double ulHalf = Math.Max(textH * 5.0, EstimateLabelTextWidth(titleText, textH * 1.05) * 0.5);
                    AppendLineEntity(tr, ms,
                        new Point3d(titleCenterX - ulHalf, titleY - textH * 0.72, 0),
                        new Point3d(titleCenterX + ulHalf, titleY - textH * 0.72, 0), LayerFrame);
                    AppendLineEntity(tr, ms,
                        new Point3d(titleCenterX - ulHalf, titleY - textH * 0.96, 0),
                        new Point3d(titleCenterX + ulHalf, titleY - textH * 0.96, 0), LayerFrame);

                    // 说明（左下方，不占用右下标题栏/构件表区域）
                    double noteX = insertPt.X + borderLeft + textH * 1.2;
                    double noteY = insertPt.Y + borderOther + textH * 1.2;
                    double noteH = textH * 0.82;
                    double noteStep = noteH * 1.85;
                    var notes = new List<string>
                    {
                        "说明：",
                        "1. 本图尺寸以毫米(mm)计，标高以米(m)计。",
                        "2. 剖切平面：" + planeShort + " 平面，" + axisName + "=" + actualCoord.ToString("0.#", CultureInfo.InvariantCulture) + "mm；视向：" + dirDisplay + "。",
                        hasTable
                            ? "3. 构件规格、材质及数量详见构件材料表。"
                            : ("3. 主要构件：" + (memberTags.Count > 0 ? string.Join("、", memberTags.Take(6)) : "见模型实体")
                                + "；材质：" + (matList.Count > 0 ? string.Join("/", matList.Take(3)) : "见设计文件") + "。"),
                        "4. 图中未注明者按现行国家标准《钢结构工程施工质量验收标准》GB 50205 及《钢结构焊接规范》GB 50661 执行。"
                    };
                    double noteMaxX = insertPt.X + frameW - borderOther - tbW - textH * 2.0;
                    for (int i = 0; i < notes.Count; i++)
                    {
                        string nt = notes[i];
                        double availNoteW = Math.Max(40.0 * scale, noteMaxX - noteX);
                        while (EstimateLabelTextWidth(nt, noteH) > availNoteW && nt.Length > 6)
                            nt = nt.Substring(0, nt.Length - 2);
                        AppendSimSunText(tr, ms, new Point3d(noteX, noteY + i * noteStep, 0), nt, textStyleId, i == 0 ? noteH * 1.05 : noteH, LayerFrame);
                    }

                    // 11. 构件材料表（标题栏正上方，同宽 180mm 共线）
                    if (hasTable)
                    {
                        DrawSectionBomTable(
                            tr, ms, bomRows,
                            new Point3d(insertPt.X + frameW - borderOther - tableW, tableBottomY, 0),
                            tableW, tableRowH, tableTitleH, textStyleId, textH);
                    }

                    tr.Commit();
                }

                result.DrawingNo = drawingNo;
                result.Title = titleCore;
                result.SectionLabel = tag;
                result.SheetSizeName = sheetSizeName;
                result.Scale = scale;
                result.FrameWidth = frameW;
                result.FrameHeight = frameH;
                result.SheetOriginX = insertPt.X;
                result.SheetOriginY = insertPt.Y;
                result.CutEntityCount = cutEntityCount;
                result.CutLoopCount = cutLoops.Count + cutOpenSegments.Count;
                result.UsedNativeHlr = hlrUsed;
                result.BomRowCount = bomRows.Count;
                srcTr.Commit();
            }

            foreach (var ts in tempSolids)
            {
                try { ts.Dispose(); } catch { }
            }
            return result;
        }

        private static void AppendSectionAxisLine(
            Transaction tr,
            BlockTableRecord ms,
            double x1, double y1, double x2, double y2,
            string layer,
            double scale)
        {
            var ln = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
            ln.SetDatabaseDefaults(ms.Database);
            ln.Layer = layer;
            ln.LinetypeScale = ResolveUniformLinetypeScale(scale);
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void DrawSectionAxisBubble(
            Transaction tr,
            BlockTableRecord ms,
            double cx, double cy, double radius,
            string label,
            ObjectId textStyleId,
            double labelH,
            string layer)
        {
            var circle = new Circle(new Point3d(cx, cy, 0), Vector3d.ZAxis, radius);
            circle.SetDatabaseDefaults(ms.Database);
            circle.Layer = layer;
            circle.Linetype = "Continuous";
            ms.AppendEntity(circle);
            tr.AddNewlyCreatedDBObject(circle, true);
            AppendCenteredSimSunText(tr, ms, new Point3d(cx, cy, 0), label ?? string.Empty, textStyleId, labelH, layer);
        }

        private static double EstimateLabelTextWidth(string text, double height)
        {
            if (string.IsNullOrEmpty(text)) return 0.0;
            double w = 0.0;
            foreach (char ch in text)
            {
                if (ch > 0x2E80) w += height * 0.95;
                else if (ch == ' ') w += height * 0.35;
                else w += height * 0.56;
            }
            return w;
        }

        private static void DrawSectionBomTable(
            Transaction tr,
            BlockTableRecord ms,
            List<SectionBomRow> rows,
            Point3d bottomLeft,
            double totalWidth,
            double rowH,
            double titleRowH,
            ObjectId textStyleId,
            double textH)
        {
            if (rows == null || rows.Count == 0) return;
            int gridRows = rows.Count + 2; // 表头 + 数据 + 合计
            double gridH = gridRows * rowH;
            double totalH = gridH + titleRowH;
            DrawRectangle2D(tr, ms, bottomLeft, 0, 0, totalWidth, totalH, LayerFrame);
            AppendLine2D(tr, ms, bottomLeft, 0, gridH, totalWidth, gridH, LayerFrame);
            AppendCenteredSimSunText(tr, ms,
                new Point3d(bottomLeft.X + totalWidth * 0.5, bottomLeft.Y + gridH + titleRowH * 0.5, 0),
                "构件材料表", textStyleId, textH * 1.05, LayerFrame);

            double[] ratios = { 0.07, 0.14, 0.26, 0.11, 0.08, 0.14, 0.20 };
            double[] colX = new double[ratios.Length + 1];
            for (int c = 0; c < ratios.Length; c++)
                colX[c + 1] = colX[c] + totalWidth * ratios[c];
            colX[ratios.Length] = totalWidth;
            for (int c = 1; c < ratios.Length; c++)
                AppendLine2D(tr, ms, bottomLeft, colX[c], 0, colX[c], gridH, LayerFrame);
            for (int r = 1; r < gridRows; r++)
                AppendLine2D(tr, ms, bottomLeft, 0, r * rowH, totalWidth, r * rowH, LayerFrame);

            string[] headers = { "序号", "位号", "截面规格", "材质", "数量", "单长(mm)", "总重(kg)" };
            double headerY = bottomLeft.Y + gridH - rowH * 0.5;
            for (int c = 0; c < headers.Length; c++)
            {
                double cx = bottomLeft.X + 0.5 * (colX[c] + colX[c + 1]);
                AppendCenteredSimSunText(tr, ms, new Point3d(cx, headerY, 0), headers[c], textStyleId, textH * 0.92, LayerFrame);
            }

            double sumKg = 0.0;
            int sumCount = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                SectionBomRow row = rows[i];
                double cy = bottomLeft.Y + (gridRows - 1 - i) * rowH - rowH * 0.5;
                string[] vals =
                {
                    (i + 1).ToString(CultureInfo.InvariantCulture),
                    FitCellText(row.Tag, colX[2] - colX[1], textH * 0.86),
                    FitCellText(row.Section, colX[3] - colX[2], textH * 0.86),
                    FitCellText(row.Material, colX[4] - colX[3], textH * 0.86),
                    row.Count.ToString(CultureInfo.InvariantCulture),
                    row.SingleLengthMm.ToString("0", CultureInfo.InvariantCulture),
                    row.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture)
                };
                for (int c = 0; c < vals.Length; c++)
                {
                    double cx = bottomLeft.X + 0.5 * (colX[c] + colX[c + 1]);
                    AppendCenteredSimSunText(tr, ms, new Point3d(cx, cy, 0), vals[c], textStyleId, textH * 0.86, LayerFrame);
                }
                sumKg += row.TotalWeightKg;
                sumCount += row.Count;
            }

            double totalY = bottomLeft.Y + rowH * 0.5;
            AppendCenteredSimSunText(tr, ms,
                new Point3d(bottomLeft.X + 0.5 * (colX[0] + colX[3]), totalY, 0),
                "合计", textStyleId, textH * 0.9, LayerFrame);
            AppendCenteredSimSunText(tr, ms,
                new Point3d(bottomLeft.X + 0.5 * (colX[4] + colX[5]), totalY, 0),
                sumCount.ToString(CultureInfo.InvariantCulture), textStyleId, textH * 0.86, LayerFrame);
            AppendCenteredSimSunText(tr, ms,
                new Point3d(bottomLeft.X + 0.5 * (colX[6] + colX[7]), totalY, 0),
                sumKg.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.86, LayerFrame);
        }

        private static string FitCellText(string text, double cellWidth, double textH)
        {
            string s = text ?? string.Empty;
            if (cellWidth <= 1.0 || string.IsNullOrEmpty(s)) return s;
            int maxChars = Math.Max(1, (int)Math.Floor(cellWidth / Math.Max(1.0, textH * 0.62)));
            if (s.Length <= maxChars) return s;
            if (maxChars <= 1) return s.Substring(0, 1);
            return s.Substring(0, maxChars - 1) + "…";
        }

        private static Point3d[] GetBoxCorners(Extents3d ext)
        {
            Point3d min = ext.MinPoint;
            Point3d max = ext.MaxPoint;
            return new[]
            {
                new Point3d(min.X, min.Y, min.Z),
                new Point3d(max.X, min.Y, min.Z),
                new Point3d(min.X, max.Y, min.Z),
                new Point3d(max.X, max.Y, min.Z),
                new Point3d(min.X, min.Y, max.Z),
                new Point3d(max.X, min.Y, max.Z),
                new Point3d(min.X, max.Y, max.Z),
                new Point3d(max.X, max.Y, max.Z)
            };
        }

        private static string ResolveThicknessLabel(SteelStructureParams prm)
        {
            if (prm == null) return string.Empty;
            if (prm.StructureType == ParametricStructureType.SteelPlate && prm.PlateThickness > 0.1)
                return $"t={prm.PlateThickness:0.#}";

            string secName = prm.PrimarySectionDisplayName;
            if (!string.IsNullOrWhiteSpace(secName))
            {
                SectionProfile prof = SectionCatalogService.TryFindByName(secName);
                if (prof != null)
                {
                    if (prof.Tw > 0.1 && prof.Tf > 0.1 && Math.Abs(prof.Tw - prof.Tf) > 0.2)
                        return $"t={prof.Tw:0.#}/{prof.Tf:0.#}";
                    double t = prof.Tw > 0.1 ? prof.Tw : prof.Tf;
                    if (t > 0.1) return $"t={t:0.#}";
                }
            }

            if (prm.BasePlateThickness > 0.1 && prm.BaseType != ColumnBaseType.None)
                return $"t={prm.BasePlateThickness:0.#}";
            return string.Empty;
        }

        private static bool TryComputeLoopsAnchor(
            List<List<Point2d>> loops,
            int startIndex,
            int endIndex,
            out Point2d anchor)
        {
            anchor = Point2d.Origin;
            if (loops == null || startIndex >= endIndex) return false;
            double minU = double.MaxValue, maxU = double.MinValue, maxV = double.MinValue;
            bool any = false;
            for (int i = startIndex; i < endIndex; i++)
            {
                foreach (Point2d pt in loops[i])
                {
                    if (pt.X < minU) minU = pt.X;
                    if (pt.X > maxU) maxU = pt.X;
                    if (pt.Y > maxV) maxV = pt.Y;
                    any = true;
                }
            }
            if (!any) return false;
            anchor = new Point2d((minU + maxU) * 0.5, maxV);
            return true;
        }

        private static List<double> CollectKeyBreakpoints(
            List<List<Point2d>> loops,
            double minVal,
            double maxVal,
            bool isHorizontal,
            double totalSpan)
        {
            var raw = new List<double> { minVal, maxVal };
            double mergeTol = Math.Max(18.0, totalSpan * 0.03);
            foreach (var loop in loops)
            {
                if (loop == null || loop.Count == 0) continue;
                double lo = double.MaxValue, hi = double.MinValue;
                foreach (Point2d pt in loop)
                {
                    double v = isHorizontal ? pt.X : pt.Y;
                    if (v < lo) lo = v;
                    if (v > hi) hi = v;
                }
                if (lo <= hi)
                {
                    raw.Add(lo);
                    raw.Add(hi);
                }
            }
            raw.Sort();

            var merged = new List<double>();
            foreach (double v in raw)
            {
                if (merged.Count == 0 || v - merged[merged.Count - 1] > mergeTol)
                    merged.Add(v);
            }
            if (merged.Count > 0 && Math.Abs(merged[merged.Count - 1] - maxVal) > 1.0)
                merged[merged.Count - 1] = maxVal;

            // 最多保留 6 段以保证尺寸清晰不重叠
            if (merged.Count > 7)
                return new List<double> { minVal, maxVal };
            return merged;
        }

        private static void AppendElevationMarker(
            Transaction tr,
            BlockTableRecord ms,
            double x,
            double y,
            double elevationMm,
            ObjectId textStyleId,
            double textH)
        {
            double triH = textH * 0.9;
            double triW = textH * 0.9;
            var pTip = new Point3d(x, y, 0);
            var pLeft = new Point3d(x - triW, y + triH, 0);
            var pRight = new Point3d(x + triW, y + triH, 0);
            var pTail = new Point3d(x + triW + textH * 4.2, y + triH, 0);

            AppendLineEntity(tr, ms, pTip, pLeft, LayerDim);
            AppendLineEntity(tr, ms, pTip, pRight, LayerDim);
            AppendLineEntity(tr, ms, pLeft, pTail, LayerDim);

            string elevText = (elevationMm / 1000.0).ToString("+0.000;-0.000;±0.000", CultureInfo.InvariantCulture);
            AppendSimSunText(tr, ms, new Point3d(x + triW * 1.1, y + triH + textH * 0.25, 0),
                elevText, textStyleId, textH * 0.88, LayerDim);
        }

        private static void AppendLineEntity(
            Transaction tr,
            BlockTableRecord ms,
            Point3d p1,
            Point3d p2,
            string layer)
        {
            if (p1.DistanceTo(p2) < 1e-3) return;
            Line ln = new Line(p1, p2);
            ln.Layer = layer;
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        /// <summary>
        /// 在 ModelSpace 插入单个命名剖切符号块（主名 SS_SECTION_MARK，重复调用时自动避免覆盖已有块定义）。
        /// 块内包含剖切线、两端加粗端线、实心方向箭头与剖切代号字母，方向与剖切面和投影方向完全一致。
        /// </summary>
        private static string AppendSectionMarkBlockReference(
            Transaction tr,
            Database db,
            BlockTable bt,
            BlockTableRecord ms,
            Point3d cutCenter,
            Vector3d cutX,
            Vector3d viewNormal,
            double halfSpan,
            string tag,
            ObjectId textStyleId,
            double letterHeight)
        {
            const string baseName = "SS_SECTION_MARK";
            string blockName = baseName;
            if (bt.Has(blockName))
            {
                int suffix = 2;
                while (bt.Has($"{baseName}_{suffix}"))
                    suffix++;
                blockName = $"{baseName}_{suffix}";
            }

            double hs = Math.Max(200.0, halfSpan);
            double arrowLen = Math.Max(140.0, Math.Min(420.0, hs * 0.24));
            double headLen = arrowLen * 0.34;
            double headHalfW = headLen * 0.32;
            double tickLen = Math.Max(80.0, Math.Min(220.0, hs * 0.14));

            bt.UpgradeOpen();
            BlockTableRecord btr = new BlockTableRecord
            {
                Name = blockName,
                Origin = Point3d.Origin
            };
            ObjectId btrId = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            // 剖切中心线（X 轴 -hs .. +hs）
            Line cutLine = new Line(new Point3d(-hs, 0, 0), new Point3d(hs, 0, 0));
            cutLine.SetDatabaseDefaults(db);
            cutLine.Layer = LayerAxis;
            btr.AppendEntity(cutLine);
            tr.AddNewlyCreatedDBObject(cutLine, true);

            // 两端加粗剖切位置线、投影方向箭杆、实心三角形箭头与剖切字母
            foreach (double sx in new[] { -hs, hs })
            {
                double innerDir = sx < 0 ? 1.0 : -1.0;
                Line endTick = new Line(new Point3d(sx, 0, 0), new Point3d(sx + innerDir * tickLen, 0, 0));
                endTick.SetDatabaseDefaults(db);
                endTick.Layer = LayerVisible;
                endTick.LineWeight = LineWeight.LineWeight050;
                btr.AppendEntity(endTick);
                tr.AddNewlyCreatedDBObject(endTick, true);

                Line stem = new Line(new Point3d(sx, 0, 0), new Point3d(sx, arrowLen, 0));
                stem.SetDatabaseDefaults(db);
                stem.Layer = LayerVisible;
                btr.AppendEntity(stem);
                tr.AddNewlyCreatedDBObject(stem, true);

                // 实心三角箭头（指向 +Y = viewNormal）
                Point3d tip = new Point3d(sx, arrowLen, 0);
                Point3d baseL = new Point3d(sx - headHalfW, arrowLen - headLen, 0);
                Point3d baseR = new Point3d(sx + headHalfW, arrowLen - headLen, 0);
                Solid arrowHead = new Solid(tip, baseL, baseR, baseR);
                arrowHead.SetDatabaseDefaults(db);
                arrowHead.Layer = LayerVisible;
                btr.AppendEntity(arrowHead);
                tr.AddNewlyCreatedDBObject(arrowHead, true);

                DBText lbl = new DBText();
                lbl.SetDatabaseDefaults(db);
                lbl.Layer = LayerVisible;
                lbl.TextStyleId = textStyleId;
                lbl.Height = letterHeight;
                lbl.TextString = tag;
                lbl.HorizontalMode = TextHorizontalMode.TextCenter;
                lbl.VerticalMode = TextVerticalMode.TextVerticalMid;
                Point3d txtPos = new Point3d(sx, arrowLen + letterHeight * 0.9, 0);
                lbl.Position = txtPos;
                lbl.AlignmentPoint = txtPos;
                btr.AppendEntity(lbl);
                tr.AddNewlyCreatedDBObject(lbl, true);
            }

            Vector3d xUnit = cutX.Length > 1e-6 ? cutX.GetNormal() : Vector3d.XAxis;
            Vector3d yUnit = viewNormal.Length > 1e-6 ? viewNormal.GetNormal() : Vector3d.YAxis;
            Vector3d zUnit = xUnit.CrossProduct(yUnit);
            if (zUnit.Length < 1e-6)
                zUnit = Vector3d.ZAxis;
            else
                zUnit = zUnit.GetNormal();
            yUnit = zUnit.CrossProduct(xUnit).GetNormal();

            BlockReference br = new BlockReference(Point3d.Origin, btrId);
            br.SetDatabaseDefaults(db);
            br.Layer = LayerVisible;
            br.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                cutCenter, xUnit, yUnit, zUnit));
            ms.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);

            return blockName;
        }

        /// 叠加剖切面后方背景投影轮廓，并输出带 A-A 剖切符号、总尺寸标注与国标图框的二维图纸。
        /// </summary>
        public static int GenerateSectionCutDrawing(
            Database db,
            IList<ObjectId> entityIds,
            Point3d cutP1,
            Point3d cutP2,
            Point3d insertPt,
            string sectionLabel = "A")
        {
            if (db == null || entityIds == null || entityIds.Count == 0) return 0;

            Vector3d cutDir = new Vector3d(cutP2.X - cutP1.X, cutP2.Y - cutP1.Y, 0.0);
            if (cutDir.Length < 1.0)
                cutDir = cutP2 - cutP1;
            if (cutDir.Length < 1.0) return 0;

            Vector3d cutX = cutDir.GetNormal();
            Vector3d cutY = Vector3d.ZAxis;
            Vector3d cutNormal = cutX.CrossProduct(cutY);
            if (cutNormal.Length < 1e-6)
                cutNormal = Vector3d.YAxis;
            else
                cutNormal = cutNormal.GetNormal();

            Plane cutPlane = new Plane(cutP1, cutNormal);
            Func<Point3d, Point2d> toCut2d = pt =>
            {
                Vector3d v = pt - cutP1;
                return new Point2d(v.DotProduct(cutX), v.DotProduct(cutY));
            };
            Func<Point3d, double> toDepth = pt => (pt - cutP1).DotProduct(cutNormal);

            var cutLoops = new List<List<Point2d>>();
            var cutOpenSegments = new List<Tuple<Point2d, Point2d>>();
            var bgPolys = new List<List<Point2d>>();
            var matTags = new List<string>();
            SteelStructureParams firstParams = null;
            int cutEntityCount = 0;
            double maxBgDepth = Math.Max(1200.0, cutP1.DistanceTo(cutP2) * 0.55);

            EnsureDrawingLayers(db);
            ObjectId textStyleId = EnsureSimSunTextStyle(db);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in entityIds)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;

                    bool hasParam = SteelDataStorage.TryReadParams(ent, out SteelStructureParams prm) && prm != null;
                    if (hasParam)
                    {
                        if (firstParams == null) firstParams = prm;
                        string spec = $"{prm.PrimarySectionDisplayName} ({prm.Material})";
                        if (!matTags.Contains(spec)) matTags.Add(spec);
                    }

                    int beforeLoops = cutLoops.Count;
                    int beforeSegs = cutOpenSegments.Count;
                    if (ent is Solid3d solid)
                    {
                        ExtractSolidSectionLoops(solid, cutPlane, toCut2d, cutLoops, cutOpenSegments);
                    }
                    else if (hasParam)
                    {
                        using (Solid3d temp = SteelStructureBuilder.BuildCombinedSolid(prm))
                        {
                            if (temp != null)
                                ExtractSolidSectionLoops(temp, cutPlane, toCut2d, cutLoops, cutOpenSegments);
                        }
                    }

                    bool entityWasSliced = (cutLoops.Count > beforeLoops) || (cutOpenSegments.Count > beforeSegs);
                    if (entityWasSliced)
                        cutEntityCount++;

                    // 仅投影严格位于剖切面后方且邻近视深范围内的次要构件轮廓，避免用粗大包围盒覆盖已剖切实体
                    if (hasParam)
                    {
                        var worldParts = PlaceStructureInWorld(prm);
                        foreach (var part in worldParts)
                        {
                            if (part.Solid == null) continue;
                            try
                            {
                                Extents3d ext = part.Solid.GeometricExtents;
                                double dMin = double.MaxValue, dMax = double.MinValue;
                                Point3d[] corners =
                                {
                                    new Point3d(ext.MinPoint.X, ext.MinPoint.Y, ext.MinPoint.Z),
                                    new Point3d(ext.MaxPoint.X, ext.MinPoint.Y, ext.MinPoint.Z),
                                    new Point3d(ext.MinPoint.X, ext.MaxPoint.Y, ext.MinPoint.Z),
                                    new Point3d(ext.MaxPoint.X, ext.MaxPoint.Y, ext.MinPoint.Z),
                                    new Point3d(ext.MinPoint.X, ext.MinPoint.Y, ext.MaxPoint.Z),
                                    new Point3d(ext.MaxPoint.X, ext.MinPoint.Y, ext.MaxPoint.Z),
                                    new Point3d(ext.MinPoint.X, ext.MaxPoint.Y, ext.MaxPoint.Z),
                                    new Point3d(ext.MaxPoint.X, ext.MaxPoint.Y, ext.MaxPoint.Z)
                                };
                                foreach (Point3d c in corners)
                                {
                                    double d = toDepth(c);
                                    if (d < dMin) dMin = d;
                                    if (d > dMax) dMax = d;
                                }

                                // 若构件本身已被剖切面切中且已有闭合切口，不再叠加粗包围盒遮挡真实剖面
                                bool straddlesCut = (dMin <= 5.0 && dMax >= -5.0);
                                if (straddlesCut && entityWasSliced) continue;
                                if (dMax < -5.0 || dMin > maxBgDepth) continue;

                                List<Point2d> samples = GetPartProjectedSamplePoints(part, toCut2d);
                                if (samples.Count >= 3)
                                {
                                    List<Point2d> hull = ConvexHull(samples);
                                    if (hull.Count >= 3) bgPolys.Add(hull);
                                }
                            }
                            catch (System.Exception exSilent8) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent8.Message); }
                            finally
                            {
                                try { part.Solid.Dispose(); } catch (System.Exception exSilent9) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent9.Message); }
                            }
                        }
                    }
                }
                tr.Commit();
            }

            if (cutLoops.Count == 0 && cutOpenSegments.Count == 0 && bgPolys.Count == 0)
                return 0;

            double minU = double.MaxValue, maxU = double.MinValue;
            double minV = double.MaxValue, maxV = double.MinValue;
            foreach (var loop in cutLoops)
            {
                foreach (Point2d pt in loop)
                {
                    if (pt.X < minU) minU = pt.X;
                    if (pt.X > maxU) maxU = pt.X;
                    if (pt.Y < minV) minV = pt.Y;
                    if (pt.Y > maxV) maxV = pt.Y;
                }
            }
            foreach (var seg in cutOpenSegments)
            {
                minU = Math.Min(minU, Math.Min(seg.Item1.X, seg.Item2.X));
                maxU = Math.Max(maxU, Math.Max(seg.Item1.X, seg.Item2.X));
                minV = Math.Min(minV, Math.Min(seg.Item1.Y, seg.Item2.Y));
                maxV = Math.Max(maxV, Math.Max(seg.Item1.Y, seg.Item2.Y));
            }
            foreach (var poly in bgPolys)
            {
                foreach (Point2d pt in poly)
                {
                    if (pt.X < minU) minU = pt.X;
                    if (pt.X > maxU) maxU = pt.X;
                    if (pt.Y < minV) minV = pt.Y;
                    if (pt.Y > maxV) maxV = pt.Y;
                }
            }

            double viewW = Math.Max(100.0, maxU - minU);
            double viewH = Math.Max(100.0, maxV - minV);
            double scale = Math.Max(1.0, Math.Max(viewW / 320.0, viewH / 190.0));
            double textH = Math.Max(3.5 * scale, 18.0);
            ObjectId dimStyleId = EnsureSimSunDimStyle(db, textStyleId, textH);

            string sheetSizeName = ResolvePreferredSheetSizeName();
            GetStandardSheetPaperMm(sheetSizeName, out double paperW, out double paperH);
            double borderLeft = 25.0 * scale;
            double borderOther = 10.0 * scale;
            double pad = Math.Max(textH * 5.0, Math.Max(viewW, viewH) * 0.16);
            double frameW = Math.Max(paperW * scale, viewW + pad * 2.0 + borderLeft + borderOther);
            double frameH = Math.Max(paperH * scale, viewH + pad * 2.6 + borderOther * 2.0 + 38.0 * scale);

            Point3d viewBase = new Point3d(
                insertPt.X + borderLeft + pad - minU,
                insertPt.Y + borderOther + 38.0 * scale + pad - minV,
                0.0);

            string tag = string.IsNullOrWhiteSpace(sectionLabel) ? "A" : sectionLabel.Trim().ToUpperInvariant();
            SteelStructureParams sheetParams = firstParams ?? new SteelStructureParams
            {
                StructureType = ParametricStructureType.SteelPlate,
                Tag = $"{tag}-{tag}"
            };
            string matSummary = matTags.Count > 0
                ? string.Join(" / ", matTags.Take(2))
                : $"{sheetParams.PrimarySectionDisplayName} ({sheetParams.Material})";

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                Point3d cutMid = new Point3d(
                    (cutP1.X + cutP2.X) * 0.5,
                    (cutP1.Y + cutP2.Y) * 0.5,
                    (cutP1.Z + cutP2.Z) * 0.5);
                AppendSectionMarkBlockReference(
                    tr, db, bt, ms, cutMid, cutX, cutNormal,
                    cutP1.DistanceTo(cutP2) * 0.5, tag, textStyleId, Math.Max(textH, 40.0));

                DrawStandardSheetFrameAndTitleBlock(
                    tr, ms, sheetParams, insertPt, sheetSizeName, frameW, frameH, borderLeft, borderOther,
                    textStyleId, textH, scale, $"剖面 {tag}-{tag}（{cutEntityCount} 项）", matSummary);

                // 1. 邻近背景构件轮廓（虚线/细线）
                foreach (var poly in bgPolys)
                    DrawClosedPolyline2D(tr, ms, viewBase, poly, LayerHidden);

                // 2. 真实剖切闭合轮廓 + ANSI31 金属剖面填充
                double hatchScale = Math.Max(1.0, Math.Min(50.0, Math.Max(viewW, viewH) / 260.0));
                foreach (var loop in cutLoops)
                {
                    ObjectId loopId = AppendClosedSectionPolyline(tr, ms, viewBase, loop, LayerVisible);
                    if (!loopId.IsNull)
                    {
                        TryAppendSectionHatch(tr, ms, loopId, LayerFrame, hatchScale);
                    }
                }

                // 3. 残留非闭合切线（兜底保证无几何缺失）
                foreach (var seg in cutOpenSegments)
                    AppendLine2D(tr, ms, viewBase, seg.Item1.X, seg.Item1.Y, seg.Item2.X, seg.Item2.Y, LayerVisible);

                double dimOff = textH * 2.4;
                AppendLinearDim(tr, ms,
                    new Point3d(viewBase.X + minU, viewBase.Y + minV, 0),
                    new Point3d(viewBase.X + maxU, viewBase.Y + minV, 0),
                    new Point3d(viewBase.X + (minU + maxU) * 0.5, viewBase.Y + minV - dimOff, 0),
                    0.0, dimStyleId, textH);

                AppendLinearDim(tr, ms,
                    new Point3d(viewBase.X + minU, viewBase.Y + minV, 0),
                    new Point3d(viewBase.X + minU, viewBase.Y + maxV, 0),
                    new Point3d(viewBase.X + minU - dimOff, viewBase.Y + (minV + maxV) * 0.5, 0),
                    Math.PI * 0.5, dimStyleId, textH);

                AppendCenteredSimSunText(tr, ms,
                    new Point3d(viewBase.X + (minU + maxU) * 0.5, viewBase.Y + minV - dimOff - textH * 2.2, 0),
                    $"{tag}-{tag} 剖面图", textStyleId, textH * 1.10, LayerFrame);

                tr.Commit();
            }

            return cutLoops.Count + cutOpenSegments.Count;
        }

        internal static void ExtractSolidSectionLoops(
            Solid3d solid,
            Plane cutPlane,
            Func<Point3d, Point2d> toCut2d,
            List<List<Point2d>> closedLoops,
            List<Tuple<Point2d, Point2d>> openSegments)
        {
            var rawSegs = new List<Tuple<Point2d, Point2d>>();
            ExtractSolidSectionSegments(solid, cutPlane, toCut2d, rawSegs);
            if (rawSegs.Count == 0) return;
            ChainSegmentsIntoClosedLoops(rawSegs, closedLoops, openSegments);
        }

        private static void ChainSegmentsIntoClosedLoops(
            List<Tuple<Point2d, Point2d>> segs,
            List<List<Point2d>> closedLoops,
            List<Tuple<Point2d, Point2d>> openSegments)
        {
            const double snapTol = 1.5;
            bool[] used = new bool[segs.Count];

            for (int i = 0; i < segs.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                var chain = new List<Point2d> { segs[i].Item1, segs[i].Item2 };
                var usedIndices = new List<int> { i };

                bool extended = true;
                while (extended)
                {
                    extended = false;
                    Point2d tail = chain[chain.Count - 1];
                    Point2d head = chain[0];
                    if (chain.Count >= 4 && tail.GetDistanceTo(head) <= snapTol)
                        break;

                    int bestIdx = -1;
                    bool flip = false;
                    double bestDist = snapTol;
                    for (int j = 0; j < segs.Count; j++)
                    {
                        if (used[j]) continue;
                        double d1 = tail.GetDistanceTo(segs[j].Item1);
                        if (d1 < bestDist)
                        {
                            bestDist = d1;
                            bestIdx = j;
                            flip = false;
                        }
                        double d2 = tail.GetDistanceTo(segs[j].Item2);
                        if (d2 < bestDist)
                        {
                            bestDist = d2;
                            bestIdx = j;
                            flip = true;
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        used[bestIdx] = true;
                        usedIndices.Add(bestIdx);
                        Point2d nextPt = flip ? segs[bestIdx].Item1 : segs[bestIdx].Item2;
                        if (nextPt.GetDistanceTo(tail) > 0.2)
                            chain.Add(nextPt);
                        extended = true;
                    }
                }

                if (chain.Count >= 4 && chain[chain.Count - 1].GetDistanceTo(chain[0]) <= snapTol)
                {
                    chain.RemoveAt(chain.Count - 1);
                    if (ComputeLoopSignedArea2D(chain) > 1.0)
                    {
                        closedLoops.Add(chain);
                        continue;
                    }
                }

                foreach (int idx in usedIndices)
                    openSegments.Add(segs[idx]);
            }
        }

        private static double ComputeLoopSignedArea2D(List<Point2d> pts)
        {
            if (pts == null || pts.Count < 3) return 0.0;
            double area2 = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                Point2d a = pts[i];
                Point2d b = pts[(i + 1) % pts.Count];
                area2 += (a.X * b.Y - b.X * a.Y);
            }
            return Math.Abs(area2) * 0.5;
        }

        private static ObjectId AppendClosedSectionPolyline(
            Transaction tr,
            BlockTableRecord ms,
            Point3d viewBase,
            List<Point2d> loop,
            string layer)
        {
            if (loop == null || loop.Count < 3) return ObjectId.Null;
            Autodesk.AutoCAD.DatabaseServices.Polyline pl =
                new Autodesk.AutoCAD.DatabaseServices.Polyline(loop.Count);
            pl.SetDatabaseDefaults();
            pl.Layer = layer;
            for (int i = 0; i < loop.Count; i++)
            {
                pl.AddVertexAt(i, new Point2d(viewBase.X + loop[i].X, viewBase.Y + loop[i].Y), 0.0, 0.0, 0.0);
            }
            pl.Closed = true;
            ObjectId id = ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
            return id;
        }

        private static void TryAppendSectionHatch(
            Transaction tr,
            BlockTableRecord ms,
            ObjectId boundaryLoopId,
            string layer,
            double patternScale)
        {
            if (boundaryLoopId.IsNull) return;
            try
            {
                Hatch hatch = new Hatch();
                hatch.SetDatabaseDefaults();
                hatch.Layer = layer;
                hatch.ColorIndex = 8;
                hatch.PatternScale = Math.Max(0.5, patternScale);
                try
                {
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31");
                }
                catch
                {
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                }
                ms.AppendEntity(hatch);
                tr.AddNewlyCreatedDBObject(hatch, true);
                hatch.Associative = false;
                hatch.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { boundaryLoopId });
                hatch.EvaluateHatch(true);
            }
            catch (System.Exception exSilent10) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent10.Message); }
        }

        private static void ExtractSolidSectionSegments(
            Solid3d solid,
            Plane cutPlane,
            Func<Point3d, Point2d> toCut2d,
            List<Tuple<Point2d, Point2d>> output)
        {
            if (solid == null || cutPlane == null) return;
            Region sectionRegion = null;
            try
            {
                sectionRegion = solid.GetSection(cutPlane);
                if (sectionRegion == null) return;
                CollectEntitySegmentsRecursive(sectionRegion, toCut2d, output, 0);
            }
            catch (System.Exception exSilent11) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent11.Message); }
            finally
            {
                try { sectionRegion?.Dispose(); } catch (System.Exception exSilent12) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent12.Message); }
            }
        }

        private static void CollectEntitySegmentsRecursive(
            Entity ent,
            Func<Point3d, Point2d> toCut2d,
            List<Tuple<Point2d, Point2d>> output,
            int depth)
        {
            if (ent == null || depth > 4) return;
            if (ent is Line ln)
            {
                Point2d a = toCut2d(ln.StartPoint);
                Point2d b = toCut2d(ln.EndPoint);
                if (a.GetDistanceTo(b) > 0.2)
                    output.Add(Tuple.Create(a, b));
                return;
            }
            if (ent is Curve cv)
            {
                try
                {
                    double sp = cv.StartParam;
                    double ep = cv.EndParam;
                    int segs = (cv is Arc || cv is Circle || cv is Ellipse || cv is Spline) ? 24 : 8;
                    Point2d prev = toCut2d(cv.GetPointAtParameter(sp));
                    for (int i = 1; i <= segs; i++)
                    {
                        double pr = sp + (ep - sp) * i / segs;
                        Point2d cur = toCut2d(cv.GetPointAtParameter(pr));
                        if (prev.GetDistanceTo(cur) > 0.2)
                        {
                            output.Add(Tuple.Create(prev, cur));
                            prev = cur;
                        }
                    }
                }
                catch (System.Exception exSilent13) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent13.Message); }
                return;
            }
            if (ent is Region reg)
            {
                var objs = new DBObjectCollection();
                try
                {
                    reg.Explode(objs);
                    foreach (DBObject obj in objs)
                    {
                        if (obj is Entity sub)
                            CollectEntitySegmentsRecursive(sub, toCut2d, output, depth + 1);
                        try { obj.Dispose(); } catch (System.Exception exSilent14) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent14.Message); }
                    }
                }
                catch (System.Exception exSilent15) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent15.Message); }
            }
        }

        /// <summary>
        /// 三维管道支吊架原位转俯视二维图（SS_SUPPORT_TO_2D）：
        /// 在支吊架原世界坐标 XY 与底标高处生成消隐俯视二维线、圆弧/圆管卡投影、对齐尺寸标注及编号文字，并编入命名 AutoCAD 组。
        /// </summary>
        public static List<ObjectId> GenerateSupportInPlacePlan2D(
            Database db,
            SteelStructureParams p,
            out ObjectId primaryAnchorId)
        {
            primaryAnchorId = ObjectId.Null;
            var createdIds = new List<ObjectId>();
            if (db == null || p == null) return createdIds;

            EnsureDrawingLayers(db);

            List<SteelStructureBuilder.SolidMemberPart> parts3d = PlaceStructureInWorld(p);
            if (parts3d == null || parts3d.Count == 0) return createdIds;

            Func<Point3d, Point2d> planProj = pt => new Point2d(pt.X, pt.Y);
            double rotRad = p.RotationDeg * Math.PI / 180.0;
            Vector3d localX = new Vector3d(Math.Cos(rotRad), Math.Sin(rotRad), 0.0);
            Vector3d localY = new Vector3d(-Math.Sin(rotRad), Math.Cos(rotRad), 0.0);
            Point3d originWorld = new Point3d(p.OriginX, p.OriginY, p.OriginZ);

            double minU = double.MaxValue, maxU = double.MinValue;
            double minV = double.MaxValue, maxV = double.MinValue;
            var boxes = new List<ProjectedPart2D>();

            foreach (var part in parts3d)
            {
                if (part.Solid == null) continue;
                try
                {
                    List<Point2d> samplePts = GetPartProjectedSamplePoints(part, planProj);
                    if (samplePts.Count < 3) continue;
                    List<Point2d> hull = ConvexHull(samplePts);
                    if (hull.Count < 3) continue;

                    double minX = samplePts.Min(pt => pt.X);
                    double maxX = samplePts.Max(pt => pt.X);
                    double minY = samplePts.Min(pt => pt.Y);
                    double maxY = samplePts.Max(pt => pt.Y);
                    Extents3d ext = part.Solid.GeometricExtents;

                    foreach (Point2d sp in samplePts)
                    {
                        Vector3d rel = new Vector3d(sp.X - originWorld.X, sp.Y - originWorld.Y, 0.0);
                        double u = rel.DotProduct(localX);
                        double v = rel.DotProduct(localY);
                        if (u < minU) minU = u;
                        if (u > maxU) maxU = u;
                        if (v < minV) minV = v;
                        if (v > maxV) maxV = v;
                    }

                    boxes.Add(new ProjectedPart2D
                    {
                        SourcePart = part,
                        RoleName = part.RoleName,
                        SectionName = part.SectionName,
                        PartNo = 0,
                        IsPlate = part.IsPlate,
                        Hull = hull,
                        MinX = minX,
                        MaxX = maxX,
                        MinY = minY,
                        MaxY = maxY,
                        MinDepth = ext.MinPoint.Z,
                        MaxDepth = ext.MaxPoint.Z,
                        ThinPlate = part.IsPlate && part.ArcMeta == null && (maxX - minX < 35.0 || maxY - minY < 35.0)
                    });
                }
                catch (System.Exception exSilent16) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent16.Message); }
            }

            if (boxes.Count == 0 || minU >= maxU || minV >= maxV)
            {
                foreach (var pt in parts3d) { try { pt.Solid?.Dispose(); } catch (System.Exception exSilent17) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent17.Message); } }
                return createdIds;
            }

            boxes.Sort((a, b) => a.MaxDepth.CompareTo(b.MaxDepth));
            double spanU = Math.Max(50.0, maxU - minU);
            double spanV = Math.Max(50.0, maxV - minV);
            double refDim = Math.Max(spanU, spanV);
            double textH = Math.Max(22.0, Math.Min(65.0, refDim * 0.045));
            double dimOffset = Math.Max(90.0, textH * 2.8);

            var batch = new LineBatch();
            for (int i = 0; i < boxes.Count; i++)
            {
                ProjectedPart2D cur = boxes[i];
                batch.Occluders.Clear();
                for (int j = 0; j < i; j++)
                {
                    ProjectedPart2D front = boxes[j];
                    if (front.MaxDepth < cur.MinDepth - 8.0 && front.Hull != null && front.Hull.Count >= 3)
                    {
                        batch.Occluders.Add(front.Hull);
                    }
                }
                DrawOrthographicPart2D(batch, cur, planProj, Vector3d.ZAxis);
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                ObjectId textStyleId = EnsureSimSunTextStyle(db);
                ObjectId dimStyleId = EnsureSimSunDimStyle(db, textStyleId, textH);

                // 1. 输出原位俯视消隐线与圆弧/圆（位于支吊架原标高 Z = p.OriginZ）
                Point3d basePt = new Point3d(0.0, 0.0, p.OriginZ);
                batch.Emit(tr, ms, basePt, textH, createdIds);

                // 2. 补充管道卡箍平面定位圆弧/中心十字线（保证管位在俯视图一目了然）
                List<Point3d> clampMids = PipeSupportBuilder.GetPipeClampLocalMidpoints(p, out _, out _);
                if (clampMids.Count > 0)
                {
                    double pipeR = Math.Max(15.0, PipeSupportBuilder.ResolvePipeOuterDiameter(p.PipeNominalDia) * 0.5);
                    double crossHalf = pipeR + 20.0;
                    foreach (Point3d localMid in clampMids)
                    {
                        Point3d worldMid = originWorld + localX * localMid.X + localY * localMid.Y;
                        Point3d cPt = new Point3d(worldMid.X, worldMid.Y, p.OriginZ);
                        // 沿局部 Y 向绘制两段对称卡箍示意圆弧
                        Arc arc1 = new Arc(cPt, Vector3d.ZAxis, pipeR, rotRad - Math.PI * 0.28, rotRad + Math.PI * 0.28);
                        arc1.SetDatabaseDefaults(db);
                        arc1.Layer = LayerVisible;
                        createdIds.Add(ms.AppendEntity(arc1));
                        tr.AddNewlyCreatedDBObject(arc1, true);

                        Arc arc2 = new Arc(cPt, Vector3d.ZAxis, pipeR, rotRad + Math.PI * 0.72, rotRad + Math.PI * 1.28);
                        arc2.SetDatabaseDefaults(db);
                        arc2.Layer = LayerVisible;
                        createdIds.Add(ms.AppendEntity(arc2));
                        tr.AddNewlyCreatedDBObject(arc2, true);

                        Line cx = new Line(cPt - localX * crossHalf, cPt + localX * crossHalf);
                        cx.SetDatabaseDefaults(db);
                        cx.Layer = LayerDim;
                        createdIds.Add(ms.AppendEntity(cx));
                        tr.AddNewlyCreatedDBObject(cx, true);

                        Line cy = new Line(cPt - localY * crossHalf, cPt + localY * crossHalf);
                        cy.SetDatabaseDefaults(db);
                        cy.Layer = LayerDim;
                        createdIds.Add(ms.AppendEntity(cy));
                        tr.AddNewlyCreatedDBObject(cy, true);
                    }
                }

                // 3. 沿支吊架局部 X/Y 方向输出原位总尺寸标注
                Point3d p00 = originWorld + localX * minU + localY * minV;
                Point3d p10 = originWorld + localX * maxU + localY * minV;
                Point3d p11 = originWorld + localX * maxU + localY * maxV;

                if (spanU >= 20.0)
                {
                    Point3d dimPtX = originWorld + localX * ((minU + maxU) * 0.5) + localY * (minV - dimOffset);
                    ObjectId d1 = AppendLinearDimWithId(tr, ms, p00, p10, dimPtX, rotRad, dimStyleId, textH);
                    if (!d1.IsNull) createdIds.Add(d1);
                }
                if (spanV >= 20.0)
                {
                    Point3d dimPtY = originWorld + localX * (maxU + dimOffset) + localY * ((minV + maxV) * 0.5);
                    ObjectId d2 = AppendLinearDimWithId(tr, ms, p10, p11, dimPtY, rotRad + Math.PI * 0.5, dimStyleId, textH);
                    if (!d2.IsNull) createdIds.Add(d2);
                }

                // 4. 支吊架编号与规格说明文字
                Point3d labelPt = originWorld + localX * minU + localY * (maxV + textH * 0.9);
                string labelText = $"{p.Tag} {p.BuildSpecSummary()}";
                DBText txt = new DBText();
                txt.SetDatabaseDefaults(db);
                txt.TextStyleId = textStyleId;
                txt.Height = textH;
                txt.Layer = LayerDim;
                txt.Position = labelPt;
                txt.Rotation = rotRad;
                txt.TextString = labelText;
                createdIds.Add(ms.AppendEntity(txt));
                tr.AddNewlyCreatedDBObject(txt, true);

                // 5. 将所有二维图元编入命名 Group，便于整体选择与移动
                if (createdIds.Count > 0)
                {
                    primaryAnchorId = createdIds[0];
                    try
                    {
                        DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
                        string safeTag = string.IsNullOrWhiteSpace(p.Tag) ? "SUP" : p.Tag.Replace(" ", "_");
                        string grpName = $"SS_SUP2D_{safeTag}_{DateTime.Now.Ticks % 1000000}";
                        if (!groupDict.Contains(grpName))
                        {
                            var grp = new Group($"管道支吊架原位平面图 {p.Tag}", true);
                            groupDict.SetAt(grpName, grp);
                            tr.AddNewlyCreatedDBObject(grp, true);
                            var idCol = new ObjectIdCollection();
                            foreach (ObjectId cid in createdIds)
                            {
                                if (!cid.IsNull) idCol.Add(cid);
                            }
                            grp.Append(idCol);
                        }
                    }
                    catch (System.Exception exSilent18) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent18.Message); }
                }

                tr.Commit();
            }

            foreach (var pt in parts3d) { try { pt.Solid?.Dispose(); } catch (System.Exception exSilent19) { System.Diagnostics.Trace.TraceWarning("[SteelHlrDrawingService] " + exSilent19.Message); } }
            return createdIds;
        }

    }

    /// <summary>
    /// 把指定数据库临时设为当前工作数据库。
    /// 在 new Database 上建实体、装线型、SaveAs 都必须处于这个作用域内，否则抛 eWrongDatabase。
    /// </summary>
    internal sealed class WorkingDatabaseScope : System.IDisposable
    {
        private readonly Database _previous;
        private bool _disposed;

        private WorkingDatabaseScope(Database db)
        {
            _previous = HostApplicationServices.WorkingDatabase;
            HostApplicationServices.WorkingDatabase = db;
        }

        public static WorkingDatabaseScope Use(Database db)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            return new WorkingDatabaseScope(db);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            HostApplicationServices.WorkingDatabase = _previous;
        }
    }

}
