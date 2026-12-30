using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// 参数化夹点复写规则（二维/三维线框极速动态预览 + 落位后一次性生成三维实体）：
    /// - 拖拽拉伸过程中（瞬态克隆实体 solid.Id.IsNull）：绝不直接重生成三维布尔实体！
    ///   而是将瞬态克隆实体清空，并在 ParamGrip.ViewportDraw 中以 1000+ FPS 实时绘制亮绿色二维/三维结构线框预览 (BuildFastPreviewWireframeLines)！
    /// - 鼠标点击落位完成拉伸时（!solid.Id.IsNull 或 GripEnd 提交）：才一次性生成最终的三维 Solid3d 实体！
    /// - Kind 0: 基准原点平移夹点（正方形黄色，直接矩阵位移，0 延迟）
    /// - Kind 1: 跨度/长度/外径正交拉伸夹点（红色箭头，沿构件 X 轴正交投影，只改 Span）
    /// - Kind 2: 高度正交拉伸夹点（绿色菱形，沿 Z 轴正交投影，只改 Height）
    /// - Kind 3: 宽度/进深正交拉伸夹点（品红圆形，沿构件 Y 轴正交投影，只改 Length）
    /// </summary>
    public class SteelGripOverrule : GripOverrule
    {
        private static readonly Dictionary<long, SteelStructureParams> GripBaseline =
            new Dictionary<long, SteelStructureParams>();
        private static readonly Dictionary<long, Point3d> LastEntityOrigin =
            new Dictionary<long, Point3d>();
        private static readonly HashSet<long> ClearedDragClonePtrs =
            new HashSet<long>();
        private static readonly HashSet<Document> HookedDocs = new HashSet<Document>();
        private const int PipeClampGripKindBase = 100;

        private sealed class ParamGrip : GripData
        {
            public int Kind;
            public Vector3d Axis;
            public long SourceHandle;
            public SteelStructureParams BaselineSnapshot;

            // 复用夹点多边形绘制缓冲与拖拽线框缓存，避免每帧 ViewportDraw 重复分配
            private readonly Point3dCollection _glyphPolyBuf = new Point3dCollection();
            private SteelStructureParams _cachedDragParamsRef;
            private List<Tuple<Point3d, Point3d>> _cachedDragWireframe;

            private static readonly Point2d[] ShapePipeClamp =
            {
                new Point2d(-1.15, 0),
                new Point2d(-0.35, -0.78),
                new Point2d(0.35, -0.78),
                new Point2d(1.15, 0),
                new Point2d(0.35, 0.78),
                new Point2d(-0.35, 0.78)
            };

            private static readonly Point2d[] ShapeArrow =
            {
                new Point2d(-1.05, -0.72),
                new Point2d(0.05, -0.72),
                new Point2d(0.05, -0.28),
                new Point2d(1.15, 0),
                new Point2d(0.05, 0.28),
                new Point2d(0.05, 0.72),
                new Point2d(-1.05, 0.72)
            };

            private static readonly Point2d[] ShapeDiamond =
            {
                new Point2d(0, -1.2),
                new Point2d(0.85, 0),
                new Point2d(0, 1.2),
                new Point2d(-0.85, 0)
            };

            private static readonly Point2d[] ShapeCircle10 = Circle(10);

            private static readonly Point2d[] ShapeSquare =
            {
                new Point2d(-1, -1),
                new Point2d(1, -1),
                new Point2d(1, 1),
                new Point2d(-1, 1)
            };

            public ParamGrip()
            {
                DrawAtDragImageGripPoint = true;
            }

            public override bool ViewportDraw(
                ViewportDraw worldDraw,
                ObjectId entityId,
                DrawType type,
                Point3d? imageGripPoint,
                int gripSizeInPixels)
            {
                try
                {
                    // 在夹点拉伸拖拽过程中（DragImageGrip），复用未变更参数的线框缓存，零重复计算与零每帧分配
                    if (type == DrawType.DragImageGrip)
                    {
                        SteelStructureParams dragParams = SteelDataStorage.GetActiveTransientDragParams();
                        if (dragParams != null)
                        {
                            if (!ReferenceEquals(dragParams, _cachedDragParamsRef) || _cachedDragWireframe == null)
                            {
                                _cachedDragParamsRef = dragParams;
                                _cachedDragWireframe = SteelStructureBuilder.BuildFastPreviewWireframeLines(dragParams);
                            }
                            short prevColor = worldDraw.SubEntityTraits.Color;
                            worldDraw.SubEntityTraits.Color = 3; // 亮绿色快速预览线
                            for (int i = 0; i < _cachedDragWireframe.Count; i++)
                            {
                                var seg = _cachedDragWireframe[i];
                                worldDraw.Geometry.WorldLine(seg.Item1, seg.Item2);
                            }
                            worldDraw.SubEntityTraits.Color = prevColor;
                        }
                    }

                    DrawGlyph(worldDraw, type, imageGripPoint, gripSizeInPixels);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            public override void OnGripStatusChanged(ObjectId entityId, Status newStatus)
            {
                if (newStatus == Status.GripStart && BaselineSnapshot != null)
                {
                    if (SourceHandle != 0)
                        GripBaseline[SourceHandle] = BaselineSnapshot.Clone();
                    SteelDataStorage.SetActiveTransientDragParams(BaselineSnapshot);
                }
                else if (newStatus == Status.GripEnd || newStatus == Status.GripAbort)
                {
                    Document doc = Application.DocumentManager.MdiActiveDocument;
                    if (newStatus == Status.GripEnd && doc != null)
                    {
                        SteelDataStorage.FlushPendingEdits(doc.Database);
                    }
                    else if (newStatus == Status.GripAbort)
                    {
                        SteelDataStorage.DiscardPendingEdits();
                    }
                    GripBaseline.Clear();
                    LastEntityOrigin.Clear();
                    ClearedDragClonePtrs.Clear();
                }
                base.OnGripStatusChanged(entityId, newStatus);
            }

            private void DrawGlyph(
                ViewportDraw draw,
                DrawType type,
                Point3d? imageGripPoint,
                int gripSizeInPixels)
            {
                Point3d center = (type == DrawType.DragImageGrip && imageGripPoint.HasValue)
                    ? imageGripPoint.Value
                    : GripPoint;

                Vector3d view = draw.Viewport.ViewDirection;
                if (view.Length < 1e-8) view = Vector3d.ZAxis;
                Vector3d into = view.GetNormal();
                Vector3d xAxis = Axis.Length > 1e-6 ? Axis : Vector3d.XAxis;
                xAxis = xAxis - into * xAxis.DotProduct(into);
                if (xAxis.Length < 1e-6)
                {
                    xAxis = into.CrossProduct(Vector3d.ZAxis);
                    if (xAxis.Length < 1e-6) xAxis = Vector3d.XAxis;
                }
                xAxis = xAxis.GetNormal();
                Vector3d yAxis = xAxis.CrossProduct(into).GetNormal();

                Point2d pixels = draw.Viewport.GetNumPixelsInUnitSquare(center);
                double pixelsPerUnit = Math.Max(Math.Abs(pixels.X), 1e-6);
                bool active = type == DrawType.HotGrip || type == DrawType.HoverGrip || type == DrawType.DragImageGrip;
                int px = Math.Max(gripSizeInPixels, 6);
                double half = px * (active ? 0.65 : 0.50) / pixelsPerUnit;

                short fill = Kind >= PipeClampGripKindBase ? (short)4
                    : Kind == 0 ? (short)2 : Kind == 1 ? (short)1 : Kind == 2 ? (short)3 : (short)6;
                if (type == DrawType.HotGrip || type == DrawType.DragImageGrip) fill = 30;
                else if (type == DrawType.HoverGrip) fill = 2;

                Fill(draw, center, xAxis, yAxis, half, fill);
            }

            private void Fill(
                ViewportDraw draw,
                Point3d center,
                Vector3d xAxis,
                Vector3d yAxis,
                double half,
                short color)
            {
                draw.SubEntityTraits.Color = color;
                draw.SubEntityTraits.FillType = FillType.FillAlways;
                _glyphPolyBuf.Clear();
                Point2d[] shape = Shape(Kind);
                for (int i = 0; i < shape.Length; i++)
                {
                    Point2d local = shape[i];
                    _glyphPolyBuf.Add(center + xAxis * (local.X * half) + yAxis * (local.Y * half));
                }
                if (_glyphPolyBuf.Count >= 3)
                    draw.Geometry.Polygon(_glyphPolyBuf);
            }

            private static Point2d[] Shape(int kind)
            {
                if (kind >= PipeClampGripKindBase)
                    return ShapePipeClamp;
                switch (kind)
                {
                    case 1: return ShapeArrow;
                    case 2: return ShapeDiamond;
                    case 3: return ShapeCircle10;
                    default: return ShapeSquare;
                }
            }

            private static Point2d[] Circle(int segs)
            {
                var pts = new Point2d[segs];
                for (int i = 0; i < segs; i++)
                {
                    double a = Math.PI * 2.0 * i / segs;
                    pts[i] = new Point2d(Math.Cos(a), Math.Sin(a));
                }
                return pts;
            }
        }

        public override bool IsApplicable(RXObject overruledSubject)
        {
            if (overruledSubject is Solid3d || overruledSubject is BlockReference)
                return SteelDataStorage.IsParametricEntityFast((DBObject)overruledSubject);
            return false;
        }

        public override void GetGripPoints(
            Entity entity,
            GripDataCollection grips,
            double curViewUnitSize,
            int gripSize,
            Vector3d curViewDir,
            GetGripPointsFlags bitFlags)
        {
            if (!TryCollectGrips(entity, out SteelStructureParams p, out long handle, out Point3d origin, out Point3d spanPt, out bool hasHeight, out Point3d heightPt, out bool hasWidth, out Point3d widthPt))
            {
                base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
                return;
            }

            Vector3d dirX;
            Vector3d dirY;
            Vector3d dirZ = Vector3d.ZAxis;
            if (p.UseCurveFrame && p.FrameZ.Length > 1e-6)
            {
                dirZ = p.FrameZ.GetNormal();
                dirX = p.FrameX - dirZ * p.FrameX.DotProduct(dirZ);
                if (dirX.Length < 1e-6) dirX = Vector3d.XAxis;
                dirX = dirX.GetNormal();
                dirY = dirZ.CrossProduct(dirX).GetNormal();
            }
            else
            {
                dirX = new Vector3d(Math.Cos(p.RotationRad), Math.Sin(p.RotationRad), 0);
                dirY = new Vector3d(-Math.Sin(p.RotationRad), Math.Cos(p.RotationRad), 0);
            }
            Vector3d spanDir = p.StructureType == ParametricStructureType.SpiralSteelMember
                ? dirZ
                : (p.StructureType == ParametricStructureType.PipeRackAssembly ? dirY : dirX);
            Vector3d widthDir = (p.StructureType == ParametricStructureType.SpiralSteelMember ||
                                 p.StructureType == ParametricStructureType.PipeRackAssembly)
                ? dirX
                : dirY;

            grips.Add(MakeGrip(0, origin, dirX, handle, p));
            if (HasSpanGrip(p))
                grips.Add(MakeGrip(1, spanPt, spanDir, handle, p));
            if (hasHeight) grips.Add(MakeGrip(2, heightPt, Vector3d.ZAxis, handle, p));
            if (hasWidth) grips.Add(MakeGrip(3, widthPt, widthDir, handle, p));

            List<Point3d> clampMidPts = PipeSupportBuilder.GetPipeClampLocalMidpoints(p, out _, out _);
            for (int ci = 0; ci < clampMidPts.Count; ci++)
            {
                Point3d lp = clampMidPts[ci];
                grips.Add(MakeGrip(PipeClampGripKindBase + ci, ToWorld(p, lp.X, lp.Y, lp.Z), dirX, handle, p));
            }
        }

        public override void GetGripPoints(
            Entity entity,
            Point3dCollection gripPoints,
            IntegerCollection snapModes,
            IntegerCollection geometryIds)
        {
            if (!TryCollectGrips(entity, out SteelStructureParams p, out _, out Point3d origin, out Point3d spanPt, out bool hasHeight, out Point3d heightPt, out bool hasWidth, out Point3d widthPt))
            {
                base.GetGripPoints(entity, gripPoints, snapModes, geometryIds);
                return;
            }

            gripPoints.Add(origin);
            if (HasSpanGrip(p)) gripPoints.Add(spanPt);
            if (hasHeight) gripPoints.Add(heightPt);
            if (hasWidth) gripPoints.Add(widthPt);
            List<Point3d> clampMidPts = PipeSupportBuilder.GetPipeClampLocalMidpoints(p, out _, out _);
            foreach (Point3d lp in clampMidPts)
                gripPoints.Add(ToWorld(p, lp.X, lp.Y, lp.Z));
        }

        public override void MoveGripPointsAt(
            Entity entity,
            GripDataCollection grips,
            Vector3d offset,
            MoveGripPointsFlags bitFlags)
        {
            if (grips == null || grips.Count == 0)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            var kinds = new IntegerCollection();
            long fallbackHandle = 0;
            SteelStructureParams fallbackBaseline = null;

            foreach (GripData grip in grips)
            {
                if (grip is ParamGrip paramGrip)
                {
                    kinds.Add(paramGrip.Kind);
                    if (fallbackHandle == 0 && paramGrip.SourceHandle != 0)
                        fallbackHandle = paramGrip.SourceHandle;
                    if (fallbackBaseline == null && paramGrip.BaselineSnapshot != null)
                        fallbackBaseline = paramGrip.BaselineSnapshot;
                }
            }

            if (kinds.Count == 0)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            SteelStructureParams updatedParams = ApplyGripMove(entity, kinds, offset, fallbackHandle, fallbackBaseline);
            if (updatedParams != null)
            {
                ComputeGripPositionsForParams(updatedParams, out Point3d newOrigin, out Point3d newSpanPt, out _, out Point3d newHeightPt, out _, out Point3d newWidthPt);
                List<Point3d> newClampPts = PipeSupportBuilder.GetPipeClampLocalMidpoints(updatedParams, out _, out _);
                foreach (GripData grip in grips)
                {
                    if (grip is ParamGrip pg)
                    {
                        if (pg.Kind == 0) pg.GripPoint = newOrigin;
                        else if (pg.Kind == 1) pg.GripPoint = newSpanPt;
                        else if (pg.Kind == 2) pg.GripPoint = newHeightPt;
                        else if (pg.Kind == 3) pg.GripPoint = newWidthPt;
                        else if (pg.Kind >= PipeClampGripKindBase)
                        {
                            int ci = pg.Kind - PipeClampGripKindBase;
                            if (ci >= 0 && ci < newClampPts.Count)
                            {
                                Point3d lp = newClampPts[ci];
                                pg.GripPoint = ToWorld(updatedParams, lp.X, lp.Y, lp.Z);
                            }
                        }
                    }
                }
            }
        }

        public override void MoveGripPointsAt(
            Entity entity,
            IntegerCollection indices,
            Vector3d offset)
        {
            if (indices == null || indices.Count == 0 ||
                !SteelDataStorage.TryReadParams(entity, out SteelStructureParams p))
            {
                base.MoveGripPointsAt(entity, indices, offset);
                return;
            }

            DescribeGrips(p, out bool hasHeight, out bool hasWidth);
            bool hasSpan = HasSpanGrip(p);
            var kinds = new IntegerCollection();
            if (!hasSpan)
            {
                int baseGripCount = 1 + (hasHeight ? 1 : 0) + (hasWidth ? 1 : 0);
                foreach (int idx in indices)
                {
                    if (idx == 0) kinds.Add(0);
                    else if (idx >= baseGripCount) kinds.Add(PipeClampGripKindBase + (idx - baseGripCount));
                    else if (hasHeight && idx == 1) kinds.Add(2);
                    else if (hasWidth) kinds.Add(3);
                }
            }
            else
            {
                int baseGripCount = 2 + (hasHeight ? 1 : 0) + (hasWidth ? 1 : 0);
                foreach (int idx in indices)
                {
                    if (idx >= baseGripCount)
                    {
                        kinds.Add(PipeClampGripKindBase + (idx - baseGripCount));
                        continue;
                    }
                    int kind = idx;
                    if (!hasHeight && idx >= 2) kind++;
                    if (!hasWidth && kind >= 3) continue;
                    kinds.Add(kind);
                }
            }

            if (kinds.Count == 0)
            {
                base.MoveGripPointsAt(entity, indices, offset);
                return;
            }

            long h = 0;
            try { h = entity.Handle.Value; } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent1.Message); }
            ApplyGripMove(entity, kinds, offset, h, p);
        }

        private static void HookDocument(Database db)
        {
            if (db == null) return;
            Document doc = null;
            try { doc = Application.DocumentManager.GetDocument(db); } catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent2.Message); }
            if (doc == null || !HookedDocs.Add(doc)) return;
            doc.CommandEnded += OnGripCommandFinished;
            doc.CommandCancelled += OnGripCommandCancelled;
            doc.CommandFailed += OnGripCommandCancelled;
            doc.BeginDocumentClose += OnDocumentClosing;
        }

        private static void OnDocumentClosing(object sender, DocumentBeginCloseEventArgs e)
        {
            if (sender is Document doc)
            {
                HookedDocs.Remove(doc);
                SteelDataStorage.ClearShortLivedCache(doc.Database);
            }
        }

        private static void OnGripCommandFinished(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                SteelDataStorage.FlushPendingEdits(doc.Database);
                SteelDataStorage.ClearShortLivedCache(doc.Database);
            }
            GripBaseline.Clear();
            LastEntityOrigin.Clear();
            ClearedDragClonePtrs.Clear();
        }

        private static void OnGripCommandCancelled(object sender, CommandEventArgs e)
        {
            SteelDataStorage.DiscardPendingEdits();
            if (sender is Document doc)
                SteelDataStorage.ClearShortLivedCache(doc.Database);
            GripBaseline.Clear();
            LastEntityOrigin.Clear();
            ClearedDragClonePtrs.Clear();
        }

        private static ParamGrip MakeGrip(int kind, Point3d point, Vector3d axis, long handle, SteelStructureParams snapshot)
        {
            if (axis.Length > 1e-8) axis = axis.GetNormal();
            return new ParamGrip
            {
                Kind = kind,
                GripPoint = point,
                Axis = axis,
                SourceHandle = handle,
                BaselineSnapshot = snapshot?.Clone()
            };
        }

        private static bool TryCollectGrips(
            Entity entity,
            out SteelStructureParams p,
            out long handle,
            out Point3d origin,
            out Point3d spanPt,
            out bool hasHeight,
            out Point3d heightPt,
            out bool hasWidth,
            out Point3d widthPt)
        {
            p = null;
            handle = 0;
            origin = Point3d.Origin;
            spanPt = Point3d.Origin;
            heightPt = Point3d.Origin;
            widthPt = Point3d.Origin;
            hasHeight = false;
            hasWidth = false;

            if (!SteelDataStorage.TryReadParams(entity, out p) || p == null)
                return false;

            try { handle = entity.Handle.Value; } catch (System.Exception exSilent3) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent3.Message); }
            SteelDataStorage.CacheParamsByHandle(entity, p);
            HookDocument(entity.Database);

            ComputeGripPositionsForParams(p, out origin, out spanPt, out hasHeight, out heightPt, out hasWidth, out widthPt);
            return true;
        }

        private static void ComputeGripPositionsForParams(
            SteelStructureParams p,
            out Point3d origin,
            out Point3d spanPt,
            out bool hasHeight,
            out Point3d heightPt,
            out bool hasWidth,
            out Point3d widthPt)
        {
            DescribeGrips(p, out hasHeight, out hasWidth);

            double span = Math.Max(p.Span, 200.0);
            double len = Math.Max(p.Length, 150.0);
            double h = Math.Max(p.Height, 200.0);
            double sub = Math.Max(p.SubHeight, 80.0);
            double dz = p.EndPointOffsetZ;

            origin = ToWorld(p, 0, 0, 0);
            spanPt = ToWorld(p, span, 0, 0);
            heightPt = ToWorld(p, 0, 0, h);
            widthPt = ToWorld(p, 0, len, 0);

            switch (p.StructureType)
            {
                case ParametricStructureType.LinearSteelMember:
                    spanPt = ToWorld(p, p.Span, 0, dz);
                    break;
                case ParametricStructureType.SteelColumn:
                    spanPt = ToWorld(p, 0, 0, p.Height);
                    heightPt = spanPt;
                    break;
                case ParametricStructureType.SteelPlate:
                    if (p.PlateShapeMode == SteelPlateShapeMode.Rectangle &&
                        p.PlateOrientation == SteelPlateOrientation.Vertical)
                    {
                        spanPt = ToWorld(p, p.Span, 0, 0);
                        heightPt = ToWorld(p, 0, 0, p.Height);
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.Rectangle &&
                             p.PlateOrientation == SteelPlateOrientation.Horizontal)
                    {
                        // 水平矩形钢板：支持长度（Span）与宽度（Length）双方向边中点直拖调整
                        spanPt = ToWorld(p, span, len * 0.5, 0);
                        widthPt = ToWorld(p, span * 0.5, len, 0);
                        heightPt = origin;
                    }
                    else
                    {
                        spanPt = origin;
                        heightPt = origin;
                    }
                    break;
                case ParametricStructureType.PipeTFrameSupport:
                    spanPt = ToWorld(p, span * 0.5, 0, p.SupportInverted ? 0.0 : h);
                    heightPt = ToWorld(p, 0, 0, h);
                    break;
                case ParametricStructureType.PipeCantileverSupport:
                    spanPt = ToWorld(p, span, 0, 0);
                    break;
                case ParametricStructureType.PipeTriangularSupport:
                case ParametricStructureType.PipeLFrameSupport:
                case ParametricStructureType.PipePortalSupport:
                case ParametricStructureType.PipeDoubleRodHanger:
                    spanPt = ToWorld(p, span, 0, p.SupportInverted || p.StructureType == ParametricStructureType.PipeDoubleRodHanger ? 0.0 : h);
                    heightPt = ToWorld(p, 0, 0, h);
                    break;
                case ParametricStructureType.PipeSingleRodHanger:
                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                    spanPt = ToWorld(p, 0, 0, h);
                    heightPt = spanPt;
                    break;
                case ParametricStructureType.PipeRackAssembly:
                    // 管廊：totalLength (Length) 沿 X 向，rackWidth (Span) 沿 Y 向
                    spanPt = ToWorld(p, 0, span, 0);
                    widthPt = ToWorld(p, len, 0, 0);
                    heightPt = ToWorld(p, 0, 0, h);
                    break;
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                {
                    // 弹簧吊架仅垂直高度有效（Span 未参与几何，Length 实控弹簧箱高度）
                    double totalH = Math.Max(600.0, h);
                    heightPt = ToWorld(p, 0, 0, totalH);
                    spanPt = heightPt;
                    break;
                }
                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                {
                    // 底板型支座均以原点居中（±baseW/2 × ±shoeL/2），夹点落于半宽/半长边中点
                    bool isShoe = p.StructureType == ParametricStructureType.PipeSlidingPtfeShoe;
                    double od = PipeSupportBuilder.ResolvePipeOuterDiameter(Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0));
                    double baseW = Math.Max(isShoe ? od * 1.15 : od + 160.0, span);
                    double shoeL = Math.Max(isShoe ? 260.0 : 220.0, p.Length > 100.0 ? p.Length : (isShoe ? 420.0 : 360.0));
                    double shoeH = Math.Max(isShoe ? 120.0 : 100.0, h);
                    spanPt = ToWorld(p, baseW * 0.5, 0, 0);
                    widthPt = ToWorld(p, 0, shoeL * 0.5, 0);
                    heightPt = ToWorld(p, 0, 0, shoeH);
                    break;
                }
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                {
                    var g = PipeSupportBuilder.ResolveCryogenicGeometry(p);
                    spanPt = ToWorld(p, g.BaseWidth/2, 0, 0);
                    widthPt = ToWorld(p, 0, g.Length/2, 0);
                    heightPt = ToWorld(p, 0, 0, g.Height);
                    break;
                }
                case ParametricStructureType.PipeRiserClampSupport:
                {
                    // 立管管夹两侧耳板关于原点对称（±clampW/2），Z 高度夹紧至 [80, 220]
                    double od = PipeSupportBuilder.ResolvePipeOuterDiameter(Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0));
                    double clampW = Math.Max(od + 280.0, span);
                    double clampH = Math.Max(80.0, Math.Min(220.0, h));
                    spanPt = ToWorld(p, clampW * 0.5, 0, clampH * 0.5);
                    heightPt = ToWorld(p, 0, 0, clampH);
                    break;
                }
                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    // 刚性拉撑仅沿 +X 的 Span 长度有效（Length 与 Height 未参与几何）
                    double braceL = Math.Max(500.0, span);
                    spanPt = ToWorld(p, braceL, 0, 0);
                    break;
                }
                case ParametricStructureType.SpiralSteelMember:
                    spanPt = ToWorld(p, 0, 0, Math.Max(p.Span, 1.0));
                    widthPt = ToWorld(p, Math.Max(p.Length, 1.0), 0, 0);
                    break;
                case ParametricStructureType.ArcSteelMember:
                    spanPt = ToWorld(p, Math.Max(p.Span, 20.0), 0, 0);
                    break;
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.TankRoofHandrail:
                    spanPt = ToWorld(p, span * 0.5, 0, 0);
                    heightPt = ToWorld(p, 0, 0, h);
                    if (p.StructureType == ParametricStructureType.TowerCircularPlatform)
                        widthPt = ToWorld(p, 0, span * 0.5 + len, h);
                    break;
                case ParametricStructureType.StraightStair:
                    spanPt = ToWorld(p, span, 0, h);
                    widthPt = ToWorld(p, 0, len, 0);
                    heightPt = ToWorld(p, 0, len * 0.5, h);
                    break;
                case ParametricStructureType.SafetyCagedLadder:
                    spanPt = ToWorld(p, span, 0, 0);
                    heightPt = ToWorld(p, 0, 0, h + 1100.0);
                    break;
                case ParametricStructureType.RoofTruss:
                    heightPt = ToWorld(p, span * 0.5, 0, h + sub);
                    break;
                case ParametricStructureType.CantileverWalkway:
                {
                    double knee = Math.Min(len * 0.65, Math.Max(h * 0.4, 450.0));
                    double rail = Math.Max(sub, 1050.0);
                    origin = ToWorld(p, 0, 0, h - knee);
                    spanPt = ToWorld(p, span, 0, h);
                    widthPt = ToWorld(p, 0, len, h);
                    heightPt = ToWorld(p, 0, len, h + rail);
                    break;
                }
            }
        }

        private static bool HasSpanGrip(SteelStructureParams p)
        {
            return p != null &&
                   p.StructureType != ParametricStructureType.SteelColumn &&
                   p.StructureType != ParametricStructureType.PipeSpringHanger &&
                   p.StructureType != ParametricStructureType.PipeConstantSpringHanger;
        }

        private static void DescribeGrips(SteelStructureParams p, out bool hasHeight, out bool hasWidth)
        {
            hasHeight = p.StructureType != ParametricStructureType.LinearSteelMember &&
                        p.StructureType != ParametricStructureType.ArcSteelMember &&
                        p.StructureType != ParametricStructureType.SpiralSteelMember &&
                        p.StructureType != ParametricStructureType.PipeCantileverSupport &&
                        p.StructureType != ParametricStructureType.PipeSwayBraceSnubber &&
                        !(p.StructureType == ParametricStructureType.SteelPlate &&
                          (p.PlateShapeMode == SteelPlateShapeMode.Polygon ||
                           p.PlateOrientation == SteelPlateOrientation.Horizontal));
            hasWidth = p.StructureType == ParametricStructureType.SpiralSteelMember ||
                       p.StructureType == ParametricStructureType.SpacePlatform ||
                       p.StructureType == ParametricStructureType.PlatformAssembly ||
                       p.StructureType == ParametricStructureType.PipeRackAssembly ||
                       p.StructureType == ParametricStructureType.WalkwayBridgeAssembly ||
                       p.StructureType == ParametricStructureType.IndustrialCorridorAssembly ||
                       p.StructureType == ParametricStructureType.EquipmentFrameAssembly ||
                       p.StructureType == ParametricStructureType.PipeGuideStopSupport ||
                       p.StructureType == ParametricStructureType.PipeAnchorFixedSupport ||
                       p.StructureType == ParametricStructureType.PipeSlidingPtfeShoe ||
                       p.StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport ||
                       (p.StructureType == ParametricStructureType.SteelPlate &&
                        p.PlateShapeMode == SteelPlateShapeMode.Rectangle &&
                        p.PlateOrientation == SteelPlateOrientation.Horizontal) ||
                       p.StructureType == ParametricStructureType.CantileverWalkway ||
                       p.StructureType == ParametricStructureType.MultiBaySpaceFrame ||
                       p.StructureType == ParametricStructureType.PipeBridgeTruss ||
                       p.StructureType == ParametricStructureType.StraightStair ||
                       p.StructureType == ParametricStructureType.TowerCircularPlatform ||
                       p.StructureType == ParametricStructureType.SubstationGantryFrame ||
                       p.StructureType == ParametricStructureType.CableTrenchSupport ||
                       p.StructureType == ParametricStructureType.CraneRunwayGirder;
        }

        private static Point3d ToWorld(SteelStructureParams p, double x, double y, double z)
        {
            Point3d local = new Point3d(x, y, z - SteelStructureBuilder.GetBaseOffsetZ(p));
            return local.TransformBy(SteelStructureBuilder.GetPlacementMatrix(p));
        }

        private static SteelStructureParams ApplyGripMove(
            Entity entity,
            IntegerCollection kinds,
            Vector3d offset,
            long fallbackHandle,
            SteelStructureParams fallbackBaseline)
        {
            if (!(entity is Entity ent) || kinds == null || kinds.Count == 0)
                return null;

            long handle = 0;
            try { handle = ent.Handle.Value; } catch (System.Exception exSilent4) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent4.Message); }
            if (handle == 0) handle = fallbackHandle;

            SteelStructureParams origParams = null;
            if (handle != 0 && GripBaseline.TryGetValue(handle, out SteelStructureParams savedBase) && savedBase != null)
            {
                origParams = savedBase.Clone();
            }
            else if (fallbackBaseline != null)
            {
                origParams = fallbackBaseline.Clone();
                if (handle != 0) GripBaseline[handle] = origParams.Clone();
            }
            else if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams readP) && readP != null)
            {
                origParams = readP.Clone();
                if (handle != 0) GripBaseline[handle] = origParams.Clone();
            }

            if (origParams == null) return null;

            HookDocument(ent.Database);
            SteelStructureParams p = origParams.Clone();

            Vector3d dirX;
            Vector3d dirY;
            Vector3d dirZ;
            if (p.UseCurveFrame && p.FrameZ.Length > 1e-6)
            {
                dirZ = p.FrameZ.GetNormal();
                dirX = p.FrameX - dirZ * p.FrameX.DotProduct(dirZ);
                if (dirX.Length < 1e-6) dirX = Vector3d.XAxis;
                dirX = dirX.GetNormal();
                dirY = dirZ.CrossProduct(dirX).GetNormal();
            }
            else
            {
                dirX = new Vector3d(Math.Cos(p.RotationRad), Math.Sin(p.RotationRad), 0.0);
                dirY = new Vector3d(-Math.Sin(p.RotationRad), Math.Cos(p.RotationRad), 0.0);
                dirZ = Vector3d.ZAxis;
            }

            bool originMovedOnly = true;
            foreach (int kind in kinds)
            {
                if (kind == 0)
                {
                    p.Origin = p.Origin + offset;
                }
                else if (kind == 1)
                {
                    originMovedOnly = false;
                    double dSpan = offset.DotProduct(p.StructureType == ParametricStructureType.PipeRackAssembly ? dirY : dirX);
                    if (p.StructureType == ParametricStructureType.SpiralStair ||
                        p.StructureType == ParametricStructureType.VesselSupport ||
                        p.StructureType == ParametricStructureType.TowerCircularPlatform ||
                        p.StructureType == ParametricStructureType.VerticalVesselSkirt ||
                        p.StructureType == ParametricStructureType.PipeShoeSupport ||
                        p.StructureType == ParametricStructureType.TankRoofHandrail ||
                        p.StructureType == ParametricStructureType.PipeRiserClampSupport ||
                        p.StructureType == ParametricStructureType.PipeGuideStopSupport ||
                        p.StructureType == ParametricStructureType.PipeAnchorFixedSupport ||
                        p.StructureType == ParametricStructureType.PipeSlidingPtfeShoe ||
                        p.StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport)
                    {
                        p.Span = Math.Max(300.0, Math.Round(p.Span + dSpan * 2.0, 0));
                    }
                    else if (p.StructureType == ParametricStructureType.ArcSteelMember)
                    {
                        p.Span = Math.Max(20.0, Math.Round(p.Span + offset.DotProduct(dirX), 0));
                    }
                    else if (p.StructureType == ParametricStructureType.SpiralSteelMember)
                    {
                        p.Span = Math.Max(1.0, Math.Round(p.Span + offset.DotProduct(dirZ), 0));
                    }
                    else
                    {
                        p.Span = Math.Max(200.0, Math.Round(p.Span + dSpan, 0));
                        if (p.StructureType == ParametricStructureType.LinearSteelMember)
                            p.EndPointOffsetZ = Math.Round(p.EndPointOffsetZ + offset.Z, 0);
                    }
                }
                else if (kind == 2)
                {
                    originMovedOnly = false;
                    p.Height = Math.Max(200.0, Math.Round(p.Height + offset.Z, 0));
                }
                else if (kind == 3)
                {
                    originMovedOnly = false;
                    Vector3d lenAxis = (p.StructureType == ParametricStructureType.SpiralSteelMember ||
                                        p.StructureType == ParametricStructureType.PipeRackAssembly) ? dirX : dirY;
                    double dLen = offset.DotProduct(lenAxis);
                    if (p.StructureType == ParametricStructureType.PipeGuideStopSupport ||
                        p.StructureType == ParametricStructureType.PipeAnchorFixedSupport ||
                        p.StructureType == ParametricStructureType.PipeSlidingPtfeShoe ||
                        p.StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport)
                    {
                        dLen *= 2.0;
                    }
                    double minLen = p.StructureType == ParametricStructureType.SpiralSteelMember ? 1.0 : 150.0;
                    p.Length = Math.Max(minLen, Math.Round(p.Length + dLen, 0));
                    if (p.StructureType == ParametricStructureType.SpiralSteelMember && p.TopRadius > 1.0)
                        p.TopRadius = p.Length;
                }
                else if (kind >= PipeClampGripKindBase)
                {
                    originMovedOnly = false;
                    int clampIdx = kind - PipeClampGripKindBase;
                    List<Point3d> localClamps = PipeSupportBuilder.GetPipeClampLocalMidpoints(p, out double xMin, out double xMax);
                    if (clampIdx >= 0 && clampIdx < localClamps.Count)
                    {
                        double dx = offset.DotProduct(dirX);
                        var xs = new List<double>(localClamps.Count);
                        for (int ci = 0; ci < localClamps.Count; ci++) xs.Add(localClamps[ci].X);
                        xs[clampIdx] = Math.Round(Math.Max(xMin, Math.Min(xMax, xs[clampIdx] + dx)), 1);
                        p.PipeClampPositionsSerialized = PipeSupportBuilder.FormatPipeClampPositions(xs);
                    }
                }
            }

            long entPtrKey = 0;
            try { entPtrKey = ent.UnmanagedObject.ToInt64(); } catch { entPtrKey = handle; }

            bool isDragPreviewClone = ent.Id.IsNull || ent.Database == null;

            if (originMovedOnly)
            {
                if (!LastEntityOrigin.TryGetValue(entPtrKey, out Point3d prevOrg))
                    prevOrg = origParams.Origin;
                Vector3d deltaMove = p.Origin - prevOrg;
                if (deltaMove.Length > 1e-4)
                {
                    ent.TransformBy(Matrix3d.Displacement(deltaMove));
                    LastEntityOrigin[entPtrKey] = p.Origin;
                }
                if (!isDragPreviewClone && handle != 0)
                    SteelDataStorage.MarkPendingGeometryRebuilt(handle);
            }
            else if (isDragPreviewClone)
            {
                if (entPtrKey != 0 && ClearedDragClonePtrs.Add(entPtrKey))
                {
                    try
                    {
                        if (ent is Solid3d solid)
                        {
                            using (Solid3d empty = new Solid3d())
                            {
                                empty.SetDatabaseDefaults();
                                solid.CopyFrom(empty);
                            }
                        }
                        else
                        {
                            ent.Visible = false;
                        }
                    }
                    catch (System.Exception exSilent5) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent5.Message); }
                }
            }
            else if (ent is Solid3d solid)
            {
                using (Solid3d updated = SteelStructureBuilder.BuildCombinedSolid(p))
                {
                    if (updated != null)
                    {
                        SteelStructureBuilder.CopySolidKeepingLook(solid, updated);
                        if (handle != 0)
                            SteelDataStorage.MarkPendingGeometryRebuilt(handle);
                    }
                }
            }
            else if (ent is BlockReference br)
            {
                if (SteelStructureBuilder.RewriteWireframe(br, p) && handle != 0)
                    SteelDataStorage.MarkPendingGeometryRebuilt(handle);
            }

            SteelDataStorage.SetPendingEdit(ent, p, handle);

            if (!isDragPreviewClone && ent.Database != null)
            {
                try
                {
                    Transaction topTr = ent.Database.TransactionManager.TopTransaction;
                    if (topTr != null && ent.IsWriteEnabled)
                        SteelDataStorage.WriteParams(topTr, ent, p);
                }
                catch (System.Exception exSilent6) { System.Diagnostics.Trace.TraceWarning("[SteelGripOverrule] " + exSilent6.Message); }
            }

            return p;
        }
    }
}
