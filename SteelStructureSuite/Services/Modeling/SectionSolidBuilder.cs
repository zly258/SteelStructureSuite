using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 极速型钢三维实体构建器：
    /// 1. 圆钢调用 ACIS 原生 CreateFrustum 原语；圆管在有效壁厚下按外圆减内圆生成真实空心管。
    /// 2. 扁钢、方钢调用 ACIS 原生 CreateBox 原语；方矩管、焊接箱型在有效壁厚下按外箱减内腔生成真实空心箱体。
    /// 3. H/I/T/C/Z/L/十字/卷边/帽型/双拼/吊车轨/蜂窝梁/波纹腹板等截面采用精确轮廓面域挤出（含特征建模）+ 线程级模板实体克隆缓存。
    /// </summary>
    public static class SectionSolidBuilder
    {
        private const double MinMemberLengthMm = 10.0;

        [ThreadStatic]
        private static Dictionary<string, Solid3d> _templateCache;

        public static void ClearTemplateCache()
        {
            if (_templateCache == null) return;
            foreach (var kv in _templateCache)
            {
                try { kv.Value?.Dispose(); } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent1.Message); }
            }
            _templateCache.Clear();
        }

        public static Solid3d BuildVerticalMember(SectionProfile sec, double length)
        {
            double len = Math.Max(MinMemberLengthMm, length);
            if (sec == null)
            {
                return CreateOrientedBox(100.0, 100.0, len, new Vector3d(0, 0, len * 0.5));
            }

            if(sec.HasRoundedTube) return BuildRoundedTubeSolid(sec,len);
            if (sec.HasTaperedChannel) TaperedChannelProfile.Create(sec);

            // 1. 圆钢管（空心，扣除内腔）/ 实心圆钢
            if (sec.Shape == SectionShapeType.PipeTube || sec.Shape == SectionShapeType.RoundBar)
            {
                return CreateCylinderOrPipeSolid(sec, len);
            }

            // 2. 方管 / 矩形管 / 焊接箱型（空心，扣除内腔）/ 扁钢 / 方钢（保持实心）
            if (sec.Shape == SectionShapeType.RectTube ||
                sec.Shape == SectionShapeType.SquareTube ||
                sec.Shape == SectionShapeType.WeldedBox ||
                sec.Shape == SectionShapeType.FlatBar ||
                sec.Shape == SectionShapeType.SquareBar)
            {
                return CreateBoxOrHollowBoxSolid(sec, len);
            }

            // 3. 其余异形/开口/双拼型钢：检查线程级模板缓存，命中时直接 Clone()
            if (_templateCache == null)
                _templateCache = new Dictionary<string, Solid3d>(StringComparer.Ordinal);

            double qLen = len;
            string cacheKey = FormattableString.Invariant($"{(int)sec.Shape}_{sec.H:R}_{sec.B:R}_{sec.Tw:R}_{sec.Tf:R}_{sec.B2:R}_{sec.Tf2:R}_{sec.Lip:R}_{sec.Gap:R}_{sec.FlangeSlopeDeg:R}_{sec.RootRadiusMm:R}_{sec.ToeRadiusMm:R}_{sec.FlangeThicknessGaugeMm:R}_{qLen:R}");
            if (_templateCache.TryGetValue(cacheKey, out Solid3d cached) && cached != null && !cached.IsDisposed)
            {
                try
                {
                    if (cached.Clone() is Solid3d cloned)
                        return cloned;
                }
                catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent2.Message); }
            }

            Solid3d built = BuildExtrudedOrFallbackMember(sec, qLen);
            if (built != null && _templateCache.Count < 128)
            {
                try
                {
                    if (built.Clone() is Solid3d cachedCopy)
                        _templateCache[cacheKey] = cachedCopy;
                }
                catch (System.Exception exSilent3) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent3.Message); }
            }

            return built;
        }

        private static Solid3d BuildExtrudedOrFallbackMember(SectionProfile sec, double len)
        {
            if(sec.HasTaperedChannel)
            {
                using(Region region=CreateTaperedChannelRegion(sec))
                {
                    var solid=new Solid3d();
                    try
                    {
                        solid.SetDatabaseDefaults();
                        solid.CreateExtrudedSolid(region,new Vector3d(0,0,len),new SweepOptions());
                        double volume=TaperedChannelProfile.Create(sec).AreaMm2*len;
                        if(Math.Abs(solid.MassProperties.Volume-volume)>Math.Max(.01,volume*1e-7))
                            throw new InvalidOperationException("Explicit analytic flange solid volume mismatch.");
                        return solid;
                    }
                    catch{solid.Dispose();throw;}
                }
            }
            if (sec.Shape == SectionShapeType.CorrugatedWebHBeam)
            {
                Solid3d corrugated = TryBuildCorrugatedWebHBeamSolid(sec, len);
                if (corrugated != null) return corrugated;
            }

            try
            {
                var polygons = GetProfilePolygons(sec);
                if (polygons != null && polygons.Count > 0)
                {
                    Solid3d combined = null;
                    foreach (var pts in polygons)
                    {
                        using (Region region = CreateRegionFromPolygon(pts))
                        {
                            if (region == null) continue;
                            Solid3d part = new Solid3d();
                            part.SetDatabaseDefaults();
                            part.CreateExtrudedSolid(region, new Vector3d(0, 0, len), new SweepOptions());
                            if (combined == null)
                            {
                                combined = part;
                            }
                            else
                            {
                                combined.BooleanOperation(BooleanOperationType.BoolUnite, part);
                                part.Dispose();
                            }
                        }
                    }

                    if (combined != null)
                    {
                        if (sec.Shape == SectionShapeType.CastellatedHBeam)
                            TryApplyCastellatedOpenings(combined, sec, len);
                        return combined;
                    }
                }

                using (Region region = CreateProfileRegion(sec))
                {
                    if (region != null)
                    {
                        Solid3d solid = new Solid3d();
                        solid.SetDatabaseDefaults();
                        solid.CreateExtrudedSolid(region, new Vector3d(0, 0, len), new SweepOptions());
                        if (sec.Shape == SectionShapeType.CastellatedHBeam)
                            TryApplyCastellatedOpenings(solid, sec, len);
                        return solid;
                    }
                }
            }
            catch
            {
                // 面域挤出失败时退回箱体组合，保证任何截面都能生成实体
            }

            return BuildFallbackMember(sec, len);
        }

        public static Solid3d CreateMemberSolid(SectionProfile sec, Point3d p1, Point3d p2)
            => BuildMemberBetweenPoints(sec, p1, p2, null);

        public static Solid3d CreateMemberSolid(SectionProfile sec, Point3d p1, Point3d p2, Vector3d? preferredXDir)
            => BuildMemberBetweenPoints(sec, p1, p2, preferredXDir);

        public static Solid3d CreateMemberSolid(SectionProfile sec, Point3d p1, Point3d p2, SectionPlacementOrientation orientation)
            => BuildMemberBetweenPoints(sec, p1, p2, GetPreferredXDirForOrientation(p2 - p1, orientation));

        public static Solid3d BuildMemberBetweenPoints(SectionProfile sec, Point3d p1, Point3d p2)
            => BuildMemberBetweenPoints(sec, p1, p2, null);

        public static Solid3d BuildMemberBetweenPoints(SectionProfile sec, Point3d p1, Point3d p2, SectionPlacementOrientation orientation)
            => BuildMemberBetweenPoints(sec, p1, p2, GetPreferredXDirForOrientation(p2 - p1, orientation));

        public static Solid3d BuildMemberBetweenPoints(SectionProfile sec, Point3d p1, Point3d p2, Vector3d? preferredXDir)
        {
            Vector3d vec = p2 - p1;
            double length = vec.Length;
            if (length < MinMemberLengthMm) length = MinMemberLengthMm;

            Solid3d member = BuildVerticalMember(sec, length);

            GetMemberAxes(vec, preferredXDir, out Vector3d xDir, out Vector3d yDir, out Vector3d zDir);

            Matrix3d alignMatrix = Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                p1, xDir, yDir, zDir);

            member.TransformBy(alignMatrix);
            return member;
        }

        /// <summary>
        /// 计算杆件局部坐标系：截面高度方向 (X) 尽量保持竖直，截面宽度方向 (Y) 保持水平。
        /// 避免水平梁的 H/B 方向被旋转 90°。
        /// </summary>
        /// <summary>返回型钢放置方向对应的绕纵轴旋转角（弧度）。</summary>
        public static double GetOrientationRollRad(SectionPlacementOrientation orientation)
        {
            switch (orientation)
            {
                case SectionPlacementOrientation.Flat90: return Math.PI * 0.5;
                case SectionPlacementOrientation.Vertical180: return Math.PI;
                case SectionPlacementOrientation.Flat270: return Math.PI * 1.5;
                default: return 0.0;
            }
        }

        /// <summary>判断是否为平放姿态（90° 或 270°，此时高度与宽度互换）。</summary>
        public static bool IsFlatOrientation(SectionPlacementOrientation orientation)
            => orientation == SectionPlacementOrientation.Flat90 || orientation == SectionPlacementOrientation.Flat270;

        /// <summary>根据型钢放置姿态计算截面高度方向参考向量 preferredXDir；默认侧立 0° 返回 null。</summary>
        public static Vector3d? GetPreferredXDirForOrientation(Vector3d axis, SectionPlacementOrientation orientation)
        {
            return GetPreferredXDirForRoll(axis, GetOrientationRollRad(orientation));
        }

        public static double GetEffectiveRollRad(SteelStructureParams p)
            => p.SectionRollDeg.HasValue ? p.SectionRollDeg.Value * Math.PI / 180.0
                : p.StructureType == ParametricStructureType.SteelColumn ? 0.0 : GetOrientationRollRad(p.SectionOrientation);

        public static Vector3d? GetPreferredXDirForParams(Vector3d axis, SteelStructureParams p)
            => GetPreferredXDirForRoll(axis, GetEffectiveRollRad(p));

        public static Vector3d? GetPreferredXDirForRoll(Vector3d axis, double roll)
        {
            if (roll == 0.0) return null;
            if (double.IsNaN(roll)||double.IsInfinity(roll)) throw new ArgumentException("Invalid section roll.");
            if (axis.Length < 1e-6) axis = Vector3d.XAxis;
            GetMemberAxes(axis, (Vector3d?)null, out Vector3d x0, out Vector3d y0, out _);
            return (x0 * Math.Cos(roll) + y0 * Math.Sin(roll)).GetNormal();
        }

        public static void GetMemberAxes(Vector3d axis, out Vector3d xDir, out Vector3d yDir, out Vector3d zDir)
            => GetMemberAxes(axis, (Vector3d?)null, out xDir, out yDir, out zDir);

        public static void GetMemberAxes(Vector3d axis, SectionPlacementOrientation orientation, out Vector3d xDir, out Vector3d yDir, out Vector3d zDir)
            => GetMemberAxes(axis, GetPreferredXDirForOrientation(axis, orientation), out xDir, out yDir, out zDir);

        /// <summary>
        /// 计算杆件局部坐标系，支持指定截面高度方向参考向量 <paramref name="preferredXDir"/>（例如屋面坡面法向、柱强轴朝向、对称槽钢朝向）。
        /// </summary>
        public static void GetMemberAxes(Vector3d axis, Vector3d? preferredXDir, out Vector3d xDir, out Vector3d yDir, out Vector3d zDir)
        {
            // 法向兜底：零长/非有限轴线退化为 +X，避免 GetNormal 抛 eZeroVector 导致闪退
            double axisLen = axis.Length;
            if (double.IsNaN(axisLen) || double.IsInfinity(axisLen) || axisLen < 1e-9)
                axis = Vector3d.XAxis;
            zDir = axis.GetNormal();

            if (preferredXDir.HasValue && preferredXDir.Value.Length > 1e-6 &&
                !double.IsNaN(preferredXDir.Value.Length) && !double.IsInfinity(preferredXDir.Value.Length))
            {
                Vector3d proj = preferredXDir.Value - zDir * preferredXDir.Value.DotProduct(zDir);
                if (proj.Length > 1e-6)
                {
                    xDir = proj.GetNormal();
                    yDir = zDir.CrossProduct(xDir).GetNormal();
                    return;
                }
            }

            if (Math.Abs(zDir.Z) > 0.99999)
            {
                xDir = (Vector3d.XAxis - zDir * zDir.X).GetNormal();
                yDir = zDir.CrossProduct(xDir).GetNormal();
                return;
            }

            Vector3d vertical = Vector3d.ZAxis - zDir * zDir.DotProduct(Vector3d.ZAxis);
            if (vertical.Length < 1e-6)
            {
                xDir = Vector3d.XAxis;
                yDir = zDir.CrossProduct(xDir).GetNormal();
                return;
            }

            xDir = vertical.GetNormal();
            yDir = zDir.CrossProduct(xDir).GetNormal();
        }

        /// <summary>
        /// 由二维轮廓多边形挤出厚度为 <paramref name="thickness"/> 的异形钢板（如梯形加劲肋、三角形加腋板、弧形切口鞍座腹板）。
        /// 轮廓在局部 XY 平面定义，沿局部 +Z 挤出（居中偏移 -thickness/2）。
        /// </summary>
        public static Solid3d CreateExtrudedPolygonPlate(
            IList<Point2d> polygon2D,
            double thickness,
            Point3d origin,
            Vector3d xAxis,
            Vector3d yAxis,
            double minimumThickness = 4.0)
        {
            if (polygon2D == null || polygon2D.Count < 3) return null;
            double th = Math.Max(minimumThickness, thickness);
            Vector3d x = xAxis.GetNormal();
            Vector3d y = (yAxis - x * yAxis.DotProduct(x)).GetNormal();
            Vector3d z = x.CrossProduct(y).GetNormal();

            try
            {
                using (Region region = CreateRegionFromPolygon(polygon2D))
                {
                    if (region == null) return null;
                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.CreateExtrudedSolid(region, new Vector3d(0, 0, th), new SweepOptions());
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, -th * 0.5)));
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                        Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        origin, x, y, z));
                    return solid;
                }
            }
            catch
            {
                return null;
            }
        }

        // Do not tessellate the curved plate into polygon facets: ACIS
        // receives the exact bulged contour, then an exact Region extrusion.
        internal static Solid3d CreateExtrudedCurvedPlate(
            List<PlateContourHoles.PathEdge> outline,double thickness,Point3d origin,Vector3d xAxis,Vector3d yAxis)
        {
            var curve=new Polyline();
            curve.SetDatabaseDefaults();
            for(int i=0;i<outline.Count;i++)
            {
                var e=outline[i];
                curve.AddVertexAt(i,new Point2d(e.Start[0],e.Start[1]),e.Bulge,0,0);
            }
            curve.Closed=true;
            double area=PlateContourHoles.ExactArea(outline);
            using(Region region=CreateRegionFromCurves(new List<Curve>{curve}))
            {
                if(region==null||Math.Abs(region.Area-area)>Math.Max(.001,area*1e-7))
                    throw new InvalidOperationException("弯板解析圆弧面域生成失败或面积不符。");
                Solid3d solid=new Solid3d();
                try
                {
                    solid.SetDatabaseDefaults();
                    solid.CreateExtrudedSolid(region,new Vector3d(0,0,thickness),new SweepOptions());
                    Vector3d x=xAxis.GetNormal();
                    Vector3d y=(yAxis-x*yAxis.DotProduct(x)).GetNormal();
                    Vector3d z=x.CrossProduct(y).GetNormal();
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,-thickness*.5)));
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,origin,x,y,z));
                    double volume=area*thickness;
                    if(Math.Abs(solid.MassProperties.Volume-volume)>Math.Max(.01,volume*1e-7))
                        throw new InvalidOperationException("弯板解析圆弧实体体积不符。");
                    return solid;
                }
                catch {solid.Dispose();throw;}
            }
        }

        /// <summary>
        /// 创建截面封闭面域（XY 平面，Z=0），供直杆挤出与曲线扫掠使用。
        /// </summary>
        private static Region CreateRoundedTubeRegion(SectionProfile sec)
        {
            var profile=RoundedTubeProfile.Create(sec);
            Region Loop(bool inner)
            {
                var contour=profile.Loop(inner);var pl=new Polyline();
                pl.SetDatabaseDefaults();
                for(int i=0;i<contour.Count;i++)
                {
                    var e=contour[i];pl.AddVertexAt(i,new Point2d(e.Start.X,e.Start.Y),e.Bulge,0,0);
                }
                pl.Closed=true;
                return CreateRegionFromCurves(new List<Curve>{pl});
            }
            Region outer=Loop(false);
            if(outer==null)throw new InvalidOperationException("Rounded tube outer contour failed.");
            try
            {
                using(Region inner=Loop(true))
                {
                    if(inner==null)throw new InvalidOperationException("Rounded tube inner contour failed.");
                    outer.BooleanOperation(BooleanOperationType.BoolSubtract,inner);
                }
                if(Math.Abs(outer.Area-profile.AreaMm2)>Math.Max(.001,profile.AreaMm2*1e-7))
                    throw new InvalidOperationException("Rounded tube region area mismatch.");
                return outer;
            }
            catch{outer.Dispose();throw;}
        }
        private static Solid3d BuildRoundedTubeSolid(SectionProfile sec,double len)
        {
            using(Region region=CreateRoundedTubeRegion(sec))
            {
                var solid=new Solid3d();
                try
                {
                    solid.SetDatabaseDefaults();
                    solid.CreateExtrudedSolid(region,new Vector3d(0,0,len),new SweepOptions());
                    double volume=RoundedTubeProfile.Create(sec).AreaMm2*len;
                    if(Math.Abs(solid.MassProperties.Volume-volume)>Math.Max(.01,volume*1e-7))
                        throw new InvalidOperationException("Rounded tube volume mismatch.");
                    return solid;
                }
                catch{solid.Dispose();throw;}
            }
        }
        private static List<Point2d> RoundedLoop(SectionProfile sec,bool inner)
        {
            var result=new List<Point2d>();
            foreach(var p in RoundedTubeProfile.Create(sec).Sample(inner))result.Add(new Point2d(p.X,p.Y));
            return result;
        }

        private static Region CreateTaperedChannelRegion(SectionProfile sec)
        {
            var profile=TaperedChannelProfile.Create(sec);
            var curve=new Polyline();
            curve.SetDatabaseDefaults();
            for(int i=0;i<profile.Edges.Count;i++)
            {
                var e=profile.Edges[i];
                curve.AddVertexAt(i,new Point2d(e.Start.X,e.Start.Y),e.Bulge,0,0);
            }
            curve.Closed=true;
            Region region=CreateRegionFromCurves(new List<Curve>{curve});
            if(region==null||Math.Abs(region.Area-profile.AreaMm2)>Math.Max(.001,profile.AreaMm2*1e-7))
            {
                region?.Dispose();
                throw new InvalidOperationException("Explicit analytic flange region area mismatch.");
            }
            return region;
        }

        internal static Region CreateProfileRegion(SectionProfile sec)
        {
            if (sec == null) return null;
            if(sec.HasRoundedTube)return CreateRoundedTubeRegion(sec);
            if (sec.HasTaperedChannel) return CreateTaperedChannelRegion(sec);

            if (sec.Shape == SectionShapeType.PipeTube || sec.Shape == SectionShapeType.RoundBar)
            {
                bool isHollow = TryGetPipeRadii(sec, out double rOut, out double rIn);
                Region outerReg = CreateRegionFromCurves(new List<Curve> { CreateCircle(rOut) });
                if (outerReg != null && isHollow)
                {
                    using (Region innerReg = CreateRegionFromCurves(new List<Curve> { CreateCircle(rIn) }))
                    {
                        if (innerReg != null)
                        {
                            try { outerReg.BooleanOperation(BooleanOperationType.BoolSubtract, innerReg); }
                            catch (System.Exception exSilent4) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent4.Message); }
                        }
                    }
                }
                return outerReg;
            }

            if (sec.Shape == SectionShapeType.RectTube ||
                sec.Shape == SectionShapeType.SquareTube ||
                sec.Shape == SectionShapeType.WeldedBox)
            {
                bool isHollow = TryGetHollowBoxDimensions(sec, out double bh, out double bb, out double innerH, out double innerB);
                double ohx = bh * 0.5, oby = bb * 0.5;
                Region outerReg = CreateRegionFromPolygon(new List<Point2d>
                {
                    new Point2d(-ohx, -oby), new Point2d(ohx, -oby),
                    new Point2d(ohx, oby), new Point2d(-ohx, oby)
                });
                if (outerReg != null && isHollow)
                {
                    double ihx = innerH * 0.5, iby = innerB * 0.5;
                    using (Region innerReg = CreateRegionFromPolygon(new List<Point2d>
                    {
                        new Point2d(-ihx, -iby), new Point2d(ihx, -iby),
                        new Point2d(ihx, iby), new Point2d(-ihx, iby)
                    }))
                    {
                        if (innerReg != null)
                        {
                            try { outerReg.BooleanOperation(BooleanOperationType.BoolSubtract, innerReg); }
                            catch (System.Exception exSilent5) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent5.Message); }
                        }
                    }
                }
                return outerReg;
            }

            var polygons = GetProfilePolygons(sec);
            if (polygons == null || polygons.Count == 0) return null;

            Region combined = null;
            foreach (var pts in polygons)
            {
                Region reg = CreateRegionFromPolygon(pts);
                if (reg == null) continue;
                if (combined == null)
                {
                    combined = reg;
                }
                else
                {
                    try
                    {
                        combined.BooleanOperation(BooleanOperationType.BoolUnite, reg);
                    }
                    catch (System.Exception exSilent6) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent6.Message); }
                    reg.Dispose();
                }
            }
            return combined;
        }

        /// <summary>
        /// 返回截面外轮廓点（局部 X=截面高度方向，Y=截面宽度方向），供出图轮廓投影使用。
        /// </summary>
        public static List<Point2d> GetProfileOuterPoints(SectionProfile sec)
        {
            if (sec == null) return new List<Point2d>();
            if(sec.HasRoundedTube)return RoundedLoop(sec,false);
            if(sec.HasTaperedChannel) return GetProfilePolygons(sec)[0];

            if (sec.Shape == SectionShapeType.PipeTube || sec.Shape == SectionShapeType.RoundBar)
            {
                double r = Math.Max(3.0, sec.H * 0.5);
                var pts = new List<Point2d>(12);
                for (int i = 0; i < 12; i++)
                {
                    double a = 2.0 * Math.PI * i / 12.0;
                    pts.Add(new Point2d(r * Math.Cos(a), r * Math.Sin(a)));
                }
                return pts;
            }

            var polygons = GetProfilePolygons(sec);
            if (polygons != null && polygons.Count == 1)
                return polygons[0];

            // 双拼截面取外包络矩形以简化出图投影
            double h = Math.Max(10.0, sec.H);
            double b = Math.Max(10.0, sec.B);
            double gap = Math.Max(0.0, sec.Gap);
            double totalB = (sec.Shape == SectionShapeType.DoubleAngle || sec.Shape == SectionShapeType.DoubleChannel)
                ? 2.0 * b + gap
                : b;
            double hx = h * 0.5, by = totalB * 0.5;
            return new List<Point2d>
            {
                new Point2d(-hx, -by), new Point2d(hx, -by),
                new Point2d(hx, by), new Point2d(-hx, by)
            };
        }

        /// <summary>
        /// 返回截面精确多轮廓外环集合（双拼角钢/槽钢返回真实双轮廓，不再简化为外包络矩形），
        /// 供二维消隐投影与施工详图输出使用。
        /// </summary>
        public static List<List<Point2d>> GetProfileOuterLoops(SectionProfile sec)
        {
            if (sec == null) return new List<List<Point2d>>();

            var polygons = GetProfilePolygons(sec);
            if (polygons != null && polygons.Count > 0)
                return polygons;
            return new List<List<Point2d>> { GetProfileOuterPoints(sec) };
        }

        /// <summary>
        /// 返回截面的精确 2D 闭合轮廓环集合（含空心管内壁与双拼截面双轮廓），
        /// 供 CAD 动态预览与 WPF 轴测示意图共用。局部坐标：X 为截面高度 H 方向，Y 为宽度 B 方向。
        /// </summary>
        public static List<List<Point2d>> GetProfilePreviewLoops(SectionProfile sec)
        {
            if(sec!=null&&sec.HasRoundedTube)return new List<List<Point2d>>{RoundedLoop(sec,false),RoundedLoop(sec,true)};
            if(sec!=null&&sec.HasTaperedChannel) return GetProfilePolygons(sec);
            var loops = new List<List<Point2d>>();
            if (sec == null) return loops;

            if (sec.Shape == SectionShapeType.PipeTube || sec.Shape == SectionShapeType.RoundBar)
            {
                double rOut = Math.Max(3.0, sec.H * 0.5);
                const int segs = 24;
                var outer = new List<Point2d>(segs);
                for (int i = 0; i < segs; i++)
                {
                    double a = 2.0 * Math.PI * i / segs;
                    outer.Add(new Point2d(rOut * Math.Cos(a), rOut * Math.Sin(a)));
                }
                loops.Add(outer);

                if (sec.Shape == SectionShapeType.PipeTube)
                {
                    double t = Math.Max(1.0, sec.Tw);
                    double rIn = rOut - t;
                    if (rIn > 1.5)
                    {
                        var inner = new List<Point2d>(segs);
                        for (int i = 0; i < segs; i++)
                        {
                            double a = 2.0 * Math.PI * i / segs;
                            inner.Add(new Point2d(rIn * Math.Cos(a), rIn * Math.Sin(a)));
                        }
                        loops.Add(inner);
                    }
                }
                return loops;
            }

            if (sec.Shape == SectionShapeType.RectTube ||
                sec.Shape == SectionShapeType.SquareTube ||
                sec.Shape == SectionShapeType.WeldedBox ||
                sec.Shape == SectionShapeType.FlatBar ||
                sec.Shape == SectionShapeType.SquareBar)
            {
                double h = Math.Max(4.0, sec.H);
                double b = (sec.Shape == SectionShapeType.SquareTube || sec.Shape == SectionShapeType.SquareBar)
                    ? h
                    : Math.Max(4.0, sec.B);
                double hx = h * 0.5, by = b * 0.5;
                loops.Add(new List<Point2d>
                {
                    new Point2d(-hx, -by), new Point2d(hx, -by),
                    new Point2d(hx, by), new Point2d(-hx, by)
                });

                bool hollow = sec.Shape == SectionShapeType.RectTube ||
                              sec.Shape == SectionShapeType.SquareTube ||
                              sec.Shape == SectionShapeType.WeldedBox;
                if (hollow)
                {
                    double tw = Math.Max(1.0, sec.Tw);
                    double tf = sec.Tf > 0.5 ? sec.Tf : tw;
                    double ihx = hx - tf;
                    double iby = by - tw;
                    if (ihx > 1.5 && iby > 1.5)
                    {
                        loops.Add(new List<Point2d>
                        {
                            new Point2d(-ihx, -iby), new Point2d(ihx, -iby),
                            new Point2d(ihx, iby), new Point2d(-ihx, iby)
                        });
                    }
                }
                return loops;
            }

            var polys = GetProfilePolygons(sec);
            if (polys != null && polys.Count > 0)
                return polys;

            double fallbackH = Math.Max(10.0, sec.H) * 0.5;
            double fallbackB = Math.Max(10.0, sec.B) * 0.5;
            loops.Add(new List<Point2d>
            {
                new Point2d(-fallbackH, -fallbackB), new Point2d(fallbackH, -fallbackB),
                new Point2d(fallbackH, fallbackB), new Point2d(-fallbackH, fallbackB)
            });
            return loops;
        }

        /// <summary>
        /// 获取截面的一个或多个封闭多边形轮廓（局部坐标：X 为高度方向，Y 为宽度方向）
        /// </summary>
        internal static List<List<Point2d>> GetProfilePolygons(SectionProfile sec)
        {
            if (sec == null) return new List<List<Point2d>>();
            if(sec.HasRoundedTube)return SinglePoly(RoundedLoop(sec,false));
            if (sec.HasTaperedChannel)
            {
                var points=new List<Point2d>();
                foreach(var p in TaperedChannelProfile.Create(sec).Sample()) points.Add(new Point2d(p.X,p.Y));
                return SinglePoly(points);
            }

            double h = Math.Max(6.0, sec.H);
            double b = (sec.Shape == SectionShapeType.SquareTube || sec.Shape == SectionShapeType.SquareBar)
                ? h
                : Math.Max(4.0, sec.B);
            double tw = Math.Max(1.0, Math.Min(sec.Tw > 0 ? sec.Tw : 4.0, Math.Min(h, b) * 0.42));
            double tf = Math.Max(1.0, Math.Min(sec.Tf > 0 ? sec.Tf : tw, h * 0.42));
            double hx = h * 0.5;
            double by = b * 0.5;

            switch (sec.Shape)
            {
                case SectionShapeType.HBeam:
                case SectionShapeType.IBeam:
                case SectionShapeType.WeldedHBeam:
                case SectionShapeType.CastellatedHBeam:
                case SectionShapeType.CorrugatedWebHBeam:
                {
                    double halfWeb = tw * 0.5;
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(-hx, by),
                        new Point2d(-hx + tf, by),
                        new Point2d(-hx + tf, halfWeb),
                        new Point2d(hx - tf, halfWeb),
                        new Point2d(hx - tf, by),
                        new Point2d(hx, by),
                        new Point2d(hx, -by),
                        new Point2d(hx - tf, -by),
                        new Point2d(hx - tf, -halfWeb),
                        new Point2d(-hx + tf, -halfWeb),
                        new Point2d(-hx + tf, -by)
                    });
                }

                case SectionShapeType.WeldedHBeamUnequal:
                {
                    double b2 = sec.B2 > 0 ? Math.Max(10.0, sec.B2) : b;
                    double tf2 = Math.Max(1.0, Math.Min(sec.Tf2 > 0 ? sec.Tf2 : tf, h * 0.42));
                    double by1 = b * 0.5;   // 上翼缘 (+hx)
                    double by2 = b2 * 0.5;  // 下翼缘 (-hx)
                    double halfWeb = Math.Min(tw * 0.5, Math.Min(by1, by2) * 0.8);
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by2),
                        new Point2d(-hx, by2),
                        new Point2d(-hx + tf2, by2),
                        new Point2d(-hx + tf2, halfWeb),
                        new Point2d(hx - tf, halfWeb),
                        new Point2d(hx - tf, by1),
                        new Point2d(hx, by1),
                        new Point2d(hx, -by1),
                        new Point2d(hx - tf, -by1),
                        new Point2d(hx - tf, -halfWeb),
                        new Point2d(-hx + tf2, -halfWeb),
                        new Point2d(-hx + tf2, -by2)
                    });
                }

                case SectionShapeType.TBeam:
                case SectionShapeType.WeldedTBeam:
                {
                    double halfWeb = tw * 0.5;
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(hx, -by),
                        new Point2d(hx, by),
                        new Point2d(hx - tf, by),
                        new Point2d(hx - tf, halfWeb),
                        new Point2d(-hx, halfWeb),
                        new Point2d(-hx, -halfWeb),
                        new Point2d(hx - tf, -halfWeb),
                        new Point2d(hx - tf, -by)
                    });
                }

                case SectionShapeType.WeldedCross:
                {
                    // 十字截面：两根正交对称 H 型钢（高度 H、翼缘宽 B、腹板厚 Tw、翼缘厚 Tf）
                    double halfWeb = tw * 0.5;
                    double bf = Math.Max(halfWeb + 1.0, b * 0.5);
                    if (bf >= hx - tf - 0.5)
                    {
                        // 宽翼缘十字截面：单多边形在翼缘角部会自交，拆分为两根正交 H 轮廓并集，保留完整翼缘宽 B 不静默截短
                        var hPolyX = new List<Point2d>
                        {
                            new Point2d(-hx, -bf),
                            new Point2d(-hx, bf),
                            new Point2d(-hx + tf, bf),
                            new Point2d(-hx + tf, halfWeb),
                            new Point2d(hx - tf, halfWeb),
                            new Point2d(hx - tf, bf),
                            new Point2d(hx, bf),
                            new Point2d(hx, -bf),
                            new Point2d(hx - tf, -bf),
                            new Point2d(hx - tf, -halfWeb),
                            new Point2d(-hx + tf, -halfWeb),
                            new Point2d(-hx + tf, -bf)
                        };
                        var hPolyY = new List<Point2d>
                        {
                            new Point2d(-bf, -hx),
                            new Point2d(bf, -hx),
                            new Point2d(bf, -hx + tf),
                            new Point2d(halfWeb, -hx + tf),
                            new Point2d(halfWeb, hx - tf),
                            new Point2d(bf, hx - tf),
                            new Point2d(bf, hx),
                            new Point2d(-bf, hx),
                            new Point2d(-bf, hx - tf),
                            new Point2d(-halfWeb, hx - tf),
                            new Point2d(-halfWeb, -hx + tf),
                            new Point2d(-bf, -hx + tf)
                        };
                        return new List<List<Point2d>> { hPolyX, hPolyY };
                    }
                    return SinglePoly(new List<Point2d>
                    {
                        // 顶翼缘 (+X)
                        new Point2d(hx, -bf),
                        new Point2d(hx, bf),
                        new Point2d(hx - tf, bf),
                        new Point2d(hx - tf, halfWeb),
                        // 右腹板到右翼缘 (+Y)
                        new Point2d(halfWeb, halfWeb),
                        new Point2d(halfWeb, hx - tf),
                        new Point2d(bf, hx - tf),
                        new Point2d(bf, hx),
                        new Point2d(-bf, hx),
                        new Point2d(-bf, hx - tf),
                        new Point2d(-halfWeb, hx - tf),
                        // 下腹板到底翼缘 (-X)
                        new Point2d(-halfWeb, halfWeb),
                        new Point2d(-hx + tf, halfWeb),
                        new Point2d(-hx + tf, bf),
                        new Point2d(-hx, bf),
                        new Point2d(-hx, -bf),
                        new Point2d(-hx + tf, -bf),
                        new Point2d(-hx + tf, -halfWeb),
                        // 左腹板到左翼缘 (-Y)
                        new Point2d(-halfWeb, -halfWeb),
                        new Point2d(-halfWeb, -hx + tf),
                        new Point2d(-bf, -hx + tf),
                        new Point2d(-bf, -hx),
                        new Point2d(bf, -hx),
                        new Point2d(bf, -hx + tf),
                        new Point2d(halfWeb, -hx + tf),
                        new Point2d(halfWeb, -halfWeb),
                        new Point2d(hx - tf, -halfWeb),
                        new Point2d(hx - tf, -bf)
                    });
                }

                case SectionShapeType.Channel:
                case SectionShapeType.ColdFormedU:
                {
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(hx, -by),
                        new Point2d(hx, by),
                        new Point2d(hx - tf, by),
                        new Point2d(hx - tf, -by + tw),
                        new Point2d(-hx + tf, -by + tw),
                        new Point2d(-hx + tf, by),
                        new Point2d(-hx, by)
                    });
                }

                case SectionShapeType.Angle:
                case SectionShapeType.UnequalAngle:
                {
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(hx, -by),
                        new Point2d(hx, -by + tw),
                        new Point2d(-hx + tw, -by + tw),
                        new Point2d(-hx + tw, by),
                        new Point2d(-hx, by)
                    });
                }

                case SectionShapeType.DoubleAngle:
                {
                    // 背靠背双角钢（T形拼装，中间留 Gap 节点板间隙）
                    double halfGap = Math.Max(0.0, sec.Gap) * 0.5;
                    var rightAngle = new List<Point2d>
                    {
                        new Point2d(-hx, halfGap),
                        new Point2d(hx, halfGap),
                        new Point2d(hx, halfGap + tw),
                        new Point2d(-hx + tw, halfGap + tw),
                        new Point2d(-hx + tw, halfGap + b),
                        new Point2d(-hx, halfGap + b)
                    };
                    var leftAngle = new List<Point2d>
                    {
                        new Point2d(-hx, -halfGap - b),
                        new Point2d(-hx + tw, -halfGap - b),
                        new Point2d(-hx + tw, -halfGap - tw),
                        new Point2d(hx, -halfGap - tw),
                        new Point2d(hx, -halfGap),
                        new Point2d(-hx, -halfGap)
                    };
                    return new List<List<Point2d>> { leftAngle, rightAngle };
                }

                case SectionShapeType.DoubleChannel:
                {
                    // 背靠背双槽钢（中间留 Gap 间隙）
                    double halfGap = Math.Max(0.0, sec.Gap) * 0.5;
                    var rightChan = new List<Point2d>
                    {
                        new Point2d(-hx, halfGap),
                        new Point2d(hx, halfGap),
                        new Point2d(hx, halfGap + b),
                        new Point2d(hx - tf, halfGap + b),
                        new Point2d(hx - tf, halfGap + tw),
                        new Point2d(-hx + tf, halfGap + tw),
                        new Point2d(-hx + tf, halfGap + b),
                        new Point2d(-hx, halfGap + b)
                    };
                    var leftChan = new List<Point2d>
                    {
                        new Point2d(-hx, -halfGap - b),
                        new Point2d(-hx + tf, -halfGap - b),
                        new Point2d(-hx + tf, -halfGap - tw),
                        new Point2d(hx - tf, -halfGap - tw),
                        new Point2d(hx - tf, -halfGap - b),
                        new Point2d(hx, -halfGap - b),
                        new Point2d(hx, -halfGap),
                        new Point2d(-hx, -halfGap)
                    };
                    return new List<List<Point2d>> { leftChan, rightChan };
                }

                case SectionShapeType.ColdFormedC:
                {
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double lip = Math.Max(t * 2.0, Math.Min(sec.Lip > 0 ? sec.Lip : 15.0, hx - t * 1.5));
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(hx, -by),
                        new Point2d(hx, by),
                        new Point2d(hx - lip, by),
                        new Point2d(hx - lip, by - t),
                        new Point2d(hx - t, by - t),
                        new Point2d(hx - t, -by + t),
                        new Point2d(-hx + t, -by + t),
                        new Point2d(-hx + t, by - t),
                        new Point2d(-hx + lip, by - t),
                        new Point2d(-hx + lip, by),
                        new Point2d(-hx, by)
                    });
                }

                case SectionShapeType.ZBeam:
                {
                    double halfWeb = tw * 0.5;
                    double flangeOut = Math.Max(tw + 2.0, b);
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -flangeOut + halfWeb),
                        new Point2d(-hx, halfWeb),
                        new Point2d(hx - tf, halfWeb),
                        new Point2d(hx - tf, flangeOut - halfWeb),
                        new Point2d(hx, flangeOut - halfWeb),
                        new Point2d(hx, -halfWeb),
                        new Point2d(-hx + tf, -halfWeb),
                        new Point2d(-hx + tf, -flangeOut + halfWeb)
                    });
                }

                case SectionShapeType.ColdFormedZ:
                {
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double halfT = t * 0.5;
                    double lip = Math.Max(t * 2.0, Math.Min(sec.Lip > 0 ? sec.Lip : 15.0, hx - t * 1.5));
                    double flangeOut = Math.Max(t * 3.0, b);
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx + lip, -flangeOut + halfT),
                        new Point2d(-hx, -flangeOut + halfT),
                        new Point2d(-hx, halfT),
                        new Point2d(hx - t, halfT),
                        new Point2d(hx - t, flangeOut - halfT - t),
                        new Point2d(hx - lip, flangeOut - halfT - t),
                        new Point2d(hx - lip, flangeOut - halfT),
                        new Point2d(hx, flangeOut - halfT),
                        new Point2d(hx, -halfT),
                        new Point2d(-hx + t, -halfT),
                        new Point2d(-hx + t, -flangeOut + halfT + t),
                        new Point2d(-hx + lip, -flangeOut + halfT + t)
                    });
                }

                case SectionShapeType.CraneRail:
                {
                    ComputeCraneRailGeometry(
                        h, b, tw, tf,
                        out double headW, out double headH,
                        out double baseEdgeH, out double baseRootH,
                        out double headShoulder);
                    double halfWeb = tw * 0.5;
                    double halfHead = headW * 0.5;
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(-hx + baseEdgeH, -by),
                        new Point2d(-hx + baseRootH, -halfWeb),
                        new Point2d(hx - headH, -halfWeb),
                        new Point2d(hx - headH + headShoulder, -halfHead),
                        new Point2d(hx, -halfHead),
                        new Point2d(hx, halfHead),
                        new Point2d(hx - headH + headShoulder, halfHead),
                        new Point2d(hx - headH, halfWeb),
                        new Point2d(-hx + baseRootH, halfWeb),
                        new Point2d(-hx + baseEdgeH, by),
                        new Point2d(-hx, by)
                    });
                }

                case SectionShapeType.HatSection:
                {
                    // 帽型钢：顶宽 B (+hx)，两腹板向下高 H (-hx)，底部两侧外翻边 Lip
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double lip = Math.Max(t * 2.0, sec.Lip > 0 ? sec.Lip : 20.0);
                    double innerBy = Math.Max(t, by - t);
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by - lip),
                        new Point2d(-hx + t, -by - lip),
                        new Point2d(-hx + t, -by),
                        new Point2d(hx, -by),
                        new Point2d(hx, by),
                        new Point2d(-hx + t, by),
                        new Point2d(-hx + t, by + lip),
                        new Point2d(-hx, by + lip),
                        new Point2d(-hx, innerBy),
                        new Point2d(hx - t, innerBy),
                        new Point2d(hx - t, -innerBy),
                        new Point2d(-hx, -innerBy)
                    });
                }

                default:
                {
                    return SinglePoly(new List<Point2d>
                    {
                        new Point2d(-hx, -by),
                        new Point2d(hx, -by),
                        new Point2d(hx, by),
                        new Point2d(-hx, by)
                    });
                }
            }
        }

        private static List<List<Point2d>> SinglePoly(List<Point2d> pts)
        {
            return new List<List<Point2d>> { pts };
        }

        private static Region CreateRegionFromPolygon(IList<Point2d> pts)
        {
            if (pts == null || pts.Count < 3) return null;
            return CreateRegionFromCurves(new List<Curve> { CreateClosedPolyline(pts) });
        }

        private static Polyline CreateClosedPolyline(IList<Point2d> pts)
        {
            Polyline pl = new Polyline(pts.Count);
            pl.SetDatabaseDefaults();
            pl.Normal = Vector3d.ZAxis;
            for (int i = 0; i < pts.Count; i++)
            {
                pl.AddVertexAt(i, pts[i], 0.0, 0.0, 0.0);
            }
            pl.Closed = true;
            return pl;
        }

        private static Circle CreateCircle(double radius)
        {
            Circle circle = new Circle(Point3d.Origin, Vector3d.ZAxis, Math.Max(1.0, radius));
            circle.SetDatabaseDefaults();
            return circle;
        }

        private static Region CreateRegionFromCurves(List<Curve> curves)
        {
            if (curves == null || curves.Count == 0) return null;

            DBObjectCollection input = new DBObjectCollection();
            foreach (Curve c in curves) input.Add(c);

            DBObjectCollection output = null;
            try
            {
                output = Region.CreateFromCurves(input);
                Region region = null;
                if (output != null && output.Count > 0)
                {
                    region = output[0] as Region;
                    for (int i = 1; i < output.Count; i++) output[i]?.Dispose();
                }
                return region;
            }
            catch
            {
                return null;
            }
            finally
            {
                foreach (Curve c in curves) c?.Dispose();
                if (output != null)
                {
                    foreach (DBObject obj in output)
                    {
                        if (!(obj is Region)) obj?.Dispose();
                    }
                }
            }
        }

        private static bool TryGetPipeRadii(SectionProfile sec, out double rOut, out double rIn)
        {
            rOut = Math.Max(3.0, sec.H * 0.5);
            rIn = 0.0;
            if (sec.Shape != SectionShapeType.PipeTube) return false;

            double t = Math.Max(1.0, sec.Tw);
            double candidateIn = rOut - t;
            if (candidateIn > 1.5)
            {
                rIn = candidateIn;
                return true;
            }
            return false;
        }

        private static bool TryGetHollowBoxDimensions(
            SectionProfile sec,
            out double h,
            out double b,
            out double innerH,
            out double innerB)
        {
            h = Math.Max(4.0, sec.H);
            b = (sec.Shape == SectionShapeType.SquareTube || sec.Shape == SectionShapeType.SquareBar)
                ? h
                : Math.Max(4.0, sec.B);
            innerH = 0.0;
            innerB = 0.0;

            bool isHollowShape = sec.Shape == SectionShapeType.RectTube ||
                                 sec.Shape == SectionShapeType.SquareTube ||
                                 sec.Shape == SectionShapeType.WeldedBox;
            if (!isHollowShape) return false;

            double tw = Math.Max(1.0, sec.Tw);
            double tf = sec.Tf > 0.5 ? sec.Tf : tw;
            double candH = h - 2.0 * tf;
            double candB = b - 2.0 * tw;
            if (candH > 3.0 && candB > 3.0)
            {
                innerH = candH;
                innerB = candB;
                return true;
            }
            return false;
        }

        private static Solid3d CreateCylinderOrPipeSolid(SectionProfile sec, double len)
        {
            bool isHollow = TryGetPipeRadii(sec, out double rOut, out double rIn);
            double halfZ = len * 0.5;

            Solid3d outerCyl = new Solid3d();
            outerCyl.SetDatabaseDefaults();
            outerCyl.CreateFrustum(len, rOut, rOut, rOut);
            outerCyl.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, halfZ)));

            if (isHollow)
            {
                using (Solid3d innerCyl = new Solid3d())
                {
                    innerCyl.SetDatabaseDefaults();
                    innerCyl.CreateFrustum(len + 2.0, rIn, rIn, rIn);
                    innerCyl.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, halfZ)));
                    try
                    {
                        outerCyl.BooleanOperation(BooleanOperationType.BoolSubtract, innerCyl);
                    }
                    catch (System.Exception exSilent7) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent7.Message); }
                }
            }
            return outerCyl;
        }

        private static Solid3d CreateBoxOrHollowBoxSolid(SectionProfile sec, double len)
        {
            bool isHollow = TryGetHollowBoxDimensions(sec, out double h, out double b, out double innerH, out double innerB);
            double halfZ = len * 0.5;
            Solid3d outerBox = CreateOrientedBox(h, b, len, new Vector3d(0, 0, halfZ));

            if (isHollow)
            {
                using (Solid3d innerBox = CreateOrientedBox(innerH, innerB, len + 2.0, new Vector3d(0, 0, halfZ)))
                {
                    try
                    {
                        outerBox.BooleanOperation(BooleanOperationType.BoolSubtract, innerBox);
                    }
                    catch (System.Exception exSilent8) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent8.Message); }
                }
            }
            return outerBox;
        }

        /// <summary>
        /// 按 YB/T 5055（QU70~QU120，Tw/B>=0.18）与 GB/T 2585（P24~P60，Tw/B&lt;0.18）比例计算吊车轨轮廓尺寸，
        /// 保证 3D 截面与目录理论截面积偏差控制在 ±5% 以内。
        /// </summary>
        private static void ComputeCraneRailGeometry(
            double h,
            double b,
            double tw,
            double tf,
            out double headW,
            out double headH,
            out double baseEdgeH,
            out double baseRootH,
            out double headShoulder)
        {
            bool isQuSeries = (tw / Math.Max(1.0, b)) >= 0.18;
            if (isQuSeries)
            {
                headW = Math.Max(tw * 2.2, Math.Min(b * 0.72, tw * 2.75));
                headH = Math.Max(tf * 1.6, h * 0.345);
                baseEdgeH = Math.Max(4.0, tf * 0.85);
                baseRootH = Math.Max(baseEdgeH + 4.0, tf * 1.68);
                headShoulder = headH * 0.16;
            }
            else
            {
                headW = Math.Min(b * 0.62, Math.Max(tw * 4.85, b * 0.48));
                headH = Math.Max(tf * 1.5, h * 0.285);
                baseEdgeH = Math.Max(4.0, tf * 0.62);
                baseRootH = Math.Max(baseEdgeH + 4.0, tf * 1.55);
                headShoulder = headH * 0.22;
            }

            headW = Math.Min(b, Math.Max(tw + 2.0, headW));
            if (baseRootH + headH > h - 4.0)
            {
                double scale = Math.Max(0.1, (h - 4.0) / (baseRootH + headH));
                baseRootH *= scale;
                baseEdgeH = Math.Min(baseEdgeH, baseRootH * 0.8);
                headH *= scale;
                headShoulder = Math.Min(headShoulder, headH * 0.5);
            }
        }

        /// <summary>
        /// 蜂窝梁腹板六边形开孔布尔差集（沿杆件 Z 轴均匀布置，两端保留实腹剪力区）。
        /// </summary>
        private static void TryApplyCastellatedOpenings(Solid3d beamSolid, SectionProfile sec, double len)
        {
            if (beamSolid == null || sec == null) return;
            double h = Math.Max(6.0, sec.H);
            double b = Math.Max(4.0, sec.B);
            double tw = Math.Max(1.0, Math.Min(sec.Tw > 0 ? sec.Tw : 4.0, Math.Min(h, b) * 0.42));
            double tf = Math.Max(1.0, Math.Min(sec.Tf > 0 ? sec.Tf : tw, h * 0.42));

            double webClear = h - 2.0 * tf;
            double holeH = Math.Min(webClear * 0.66, h * 0.55);
            if (holeH < 40.0 || len < holeH * 1.6) return;

            double rH = holeH * 0.5;
            double flatLen = holeH * 0.55;
            double slopeZ = holeH * 0.28;
            double holeZ = flatLen + 2.0 * slopeZ;
            double pitch = Math.Max(holeZ * 1.38, holeH * 1.50);
            double endMargin = Math.Max(holeZ * 0.65, 120.0);
            double usable = len - 2.0 * endMargin;
            if (usable < holeZ) return;

            int count = (int)Math.Floor((usable - holeZ) / pitch) + 1;
            if (count <= 0) return;
            if (count > 48)
            {
                count = 48;
                pitch = (usable - holeZ) / Math.Max(1, count - 1);
            }

            double totalSpan = (count - 1) * pitch + holeZ;
            double firstCenterZ = (len - totalSpan) * 0.5 + holeZ * 0.5;
            double cutterThickness = tw + 20.0;

            var hexPts = new List<Point2d>
            {
                new Point2d(-rH, -flatLen * 0.5),
                new Point2d(0.0, -holeZ * 0.5),
                new Point2d(rH, -flatLen * 0.5),
                new Point2d(rH, flatLen * 0.5),
                new Point2d(0.0, holeZ * 0.5),
                new Point2d(-rH, flatLen * 0.5)
            };

            for (int i = 0; i < count; i++)
            {
                double zCenter = firstCenterZ + i * pitch;
                using (Solid3d cutter = CreateExtrudedPolygonPlate(
                    hexPts, cutterThickness, new Point3d(0, 0, zCenter), Vector3d.XAxis, Vector3d.ZAxis))
                {
                    if (cutter == null) continue;
                    try
                    {
                        beamSolid.BooleanOperation(BooleanOperationType.BoolSubtract, cutter);
                    }
                    catch (System.Exception exSilent9) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent9.Message); }
                }
            }
        }

        /// <summary>
        /// 波纹腹板 H 型钢：单次挤出梯形折板波纹腹板带 + 上下翼缘布尔合并。
        /// </summary>
        private static Solid3d TryBuildCorrugatedWebHBeamSolid(SectionProfile sec, double len)
        {
            if (sec == null) return null;
            double h = Math.Max(6.0, sec.H);
            double b = Math.Max(4.0, sec.B);
            double tw = Math.Max(1.0, Math.Min(sec.Tw > 0 ? sec.Tw : 4.0, Math.Min(h, b) * 0.42));
            double tf = Math.Max(1.0, Math.Min(sec.Tf > 0 ? sec.Tf : tw, h * 0.42));
            double webH = h - 2.0 * tf;
            if (webH < 20.0) return null;

            double amp = Math.Min(Math.Max(18.0, b * 0.14), Math.Max(8.0, (b - tw) * 0.35));
            double halfWave = Math.Max(140.0, Math.Min(260.0, h * 0.45));
            if (len < halfWave * 1.5 || amp <= tw) return null;

            int halfWaves = (int)Math.Round(len / halfWave);
            halfWaves = Math.Max(2, Math.Min(60, halfWaves));
            double stepZ = len / halfWaves;
            double flatFrac = 0.55;
            double foldFrac = (1.0 - flatFrac) * 0.5;
            double halfT = tw * 0.5;

            var centerPts = new List<Point2d>(halfWaves * 3 + 2);
            centerPts.Add(new Point2d(0.0, 0.0));
            for (int i = 0; i < halfWaves; i++)
            {
                double z0 = i * stepZ;
                double sign = (i % 2 == 0) ? 1.0 : -1.0;
                double yVal = sign * amp;
                centerPts.Add(new Point2d(z0 + stepZ * foldFrac, yVal));
                centerPts.Add(new Point2d(z0 + stepZ * (1.0 - foldFrac), yVal));
            }
            centerPts.Add(new Point2d(len, 0.0));

            var ribbon = new List<Point2d>(centerPts.Count * 2);
            for (int i = 0; i < centerPts.Count; i++)
                ribbon.Add(new Point2d(centerPts[i].X, centerPts[i].Y + halfT));
            for (int i = centerPts.Count - 1; i >= 0; i--)
                ribbon.Add(new Point2d(centerPts[i].X, centerPts[i].Y - halfT));

            try
            {
                double embed = Math.Min(2.0, tf * 0.5);
                Solid3d web = CreateExtrudedPolygonPlate(
                    ribbon, webH + embed, Point3d.Origin, Vector3d.ZAxis, Vector3d.YAxis);
                if (web == null) return null;

                double halfZ = len * 0.5;
                double flangeOffsetX = (h - tf) * 0.5;
                using (Solid3d f1 = CreateOrientedBox(tf, b, len, new Vector3d(-flangeOffsetX, 0, halfZ)))
                using (Solid3d f2 = CreateOrientedBox(tf, b, len, new Vector3d(flangeOffsetX, 0, halfZ)))
                {
                    web.BooleanOperation(BooleanOperationType.BoolUnite, f1);
                    web.BooleanOperation(BooleanOperationType.BoolUnite, f2);
                }
                return web;
            }
            catch
            {
                return null;
            }
        }

        private static void UniteAndDispose(Solid3d target, Solid3d addition)
        {
            if (target == null || addition == null) return;
            try
            {
                target.BooleanOperation(BooleanOperationType.BoolUnite, addition);
            }
            catch (System.Exception exSilent10) { System.Diagnostics.Trace.TraceWarning("[SectionSolidBuilder] " + exSilent10.Message); }
            finally
            {
                addition.Dispose();
            }
        }

        private static Solid3d BuildFallbackMember(SectionProfile sec, double len)
        {
            if(sec.HasTaperedChannel||sec.HasRoundedTube) throw new InvalidOperationException("Explicit curved section fallback is prohibited.");
            double h = Math.Max(10.0, sec.H);
            double b = (sec.Shape == SectionShapeType.SquareTube || sec.Shape == SectionShapeType.SquareBar)
                ? h
                : Math.Max(10.0, sec.B);
            double tw = Math.Max(2.0, Math.Min(sec.Tw > 0 ? sec.Tw : 4.0, Math.Min(h, b) * 0.35));
            double tf = Math.Max(2.0, Math.Min(sec.Tf > 0 ? sec.Tf : tw, h * 0.35));
            double halfZ = len * 0.5;

            switch (sec.Shape)
            {
                case SectionShapeType.HBeam:
                case SectionShapeType.IBeam:
                case SectionShapeType.WeldedHBeam:
                case SectionShapeType.CastellatedHBeam:
                case SectionShapeType.CorrugatedWebHBeam:
                {
                    double webH = Math.Max(6.0, h - 2.0 * tf);
                    double flangeOffsetX = (h - tf) * 0.5;

                    Solid3d web = CreateOrientedBox(webH, tw, len, new Vector3d(0, 0, halfZ));
                    UniteAndDispose(web, CreateOrientedBox(tf, b, len, new Vector3d(-flangeOffsetX, 0, halfZ)));
                    UniteAndDispose(web, CreateOrientedBox(tf, b, len, new Vector3d(flangeOffsetX, 0, halfZ)));
                    if (sec.Shape == SectionShapeType.CastellatedHBeam)
                        TryApplyCastellatedOpenings(web, sec, len);
                    return web;
                }

                case SectionShapeType.WeldedHBeamUnequal:
                {
                    double b2 = sec.B2 > 0 ? Math.Max(10.0, sec.B2) : b;
                    double tf2 = Math.Max(2.0, Math.Min(sec.Tf2 > 0 ? sec.Tf2 : tf, h * 0.35));
                    double webH = Math.Max(6.0, h - tf - tf2);
                    double webCenterX = (tf2 - tf) * 0.5;

                    Solid3d web = CreateOrientedBox(webH, tw, len, new Vector3d(webCenterX, 0, halfZ));
                    UniteAndDispose(web, CreateOrientedBox(tf, b, len, new Vector3d((h - tf) * 0.5, 0, halfZ)));
                    UniteAndDispose(web, CreateOrientedBox(tf2, b2, len, new Vector3d(-(h - tf2) * 0.5, 0, halfZ)));
                    return web;
                }

                case SectionShapeType.CraneRail:
                {
                    ComputeCraneRailGeometry(
                        h, b, tw, tf,
                        out double headW, out double headH,
                        out double baseEdgeH, out double baseRootH,
                        out double headShoulder);
                    double baseAvgH = Math.Max(4.0, 0.5 * (baseEdgeH + baseRootH));
                    double headAvgH = Math.Max(4.0, headH - 0.5 * headShoulder);
                    double webH = Math.Max(4.0, h - baseAvgH - headAvgH);
                    double hx = h * 0.5;

                    Solid3d web = CreateOrientedBox(webH, tw, len, new Vector3d(-hx + baseAvgH + webH * 0.5, 0, halfZ));
                    UniteAndDispose(web, CreateOrientedBox(baseAvgH, b, len, new Vector3d(-hx + baseAvgH * 0.5, 0, halfZ)));
                    UniteAndDispose(web, CreateOrientedBox(headAvgH, headW, len, new Vector3d(hx - headAvgH * 0.5, 0, halfZ)));
                    return web;
                }

                case SectionShapeType.TBeam:
                case SectionShapeType.WeldedTBeam:
                {
                    double webH = Math.Max(6.0, h - tf);
                    Solid3d flange = CreateOrientedBox(tf, b, len, new Vector3d((h - tf) * 0.5, 0, halfZ));
                    UniteAndDispose(flange, CreateOrientedBox(webH, tw, len, new Vector3d(-tf * 0.5, 0, halfZ)));
                    return flange;
                }

                case SectionShapeType.WeldedCross:
                {
                    double webH = Math.Max(6.0, h - 2.0 * tf);
                    double flangeOff = (h - tf) * 0.5;

                    Solid3d solid = CreateOrientedBox(webH, tw, len, new Vector3d(0, 0, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(-flangeOff, 0, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(flangeOff, 0, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tw, webH, len, new Vector3d(0, 0, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(b, tf, len, new Vector3d(0, -flangeOff, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(b, tf, len, new Vector3d(0, flangeOff, halfZ)));
                    return solid;
                }

                case SectionShapeType.Channel:
                case SectionShapeType.ColdFormedU:
                {
                    double webH = Math.Max(6.0, h - 2.0 * tf);
                    double flangeOffsetX = (h - tf) * 0.5;
                    double webOffsetY = -(b - tw) * 0.5;

                    Solid3d web = CreateOrientedBox(webH, tw, len, new Vector3d(0, webOffsetY, halfZ));
                    UniteAndDispose(web, CreateOrientedBox(tf, b, len, new Vector3d(-flangeOffsetX, 0, halfZ)));
                    UniteAndDispose(web, CreateOrientedBox(tf, b, len, new Vector3d(flangeOffsetX, 0, halfZ)));
                    return web;
                }

                case SectionShapeType.Angle:
                case SectionShapeType.UnequalAngle:
                {
                    Solid3d leg1 = CreateOrientedBox(h, tw, len, new Vector3d(0, -(b - tw) * 0.5, halfZ));
                    double leg2Width = Math.Max(4.0, b - tw);
                    UniteAndDispose(leg1, CreateOrientedBox(tw, leg2Width, len, new Vector3d(-(h - tw) * 0.5, tw * 0.5, halfZ)));
                    return leg1;
                }

                case SectionShapeType.DoubleAngle:
                {
                    double halfGap = Math.Max(0.0, sec.Gap) * 0.5;
                    double leg2Width = Math.Max(4.0, b - tw);
                    Solid3d solid = CreateOrientedBox(h, tw, len, new Vector3d(0, halfGap + tw * 0.5, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(tw, leg2Width, len, new Vector3d(-(h - tw) * 0.5, halfGap + tw + leg2Width * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(h, tw, len, new Vector3d(0, -halfGap - tw * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tw, leg2Width, len, new Vector3d(-(h - tw) * 0.5, -halfGap - tw - leg2Width * 0.5, halfZ)));
                    return solid;
                }

                case SectionShapeType.DoubleChannel:
                {
                    double halfGap = Math.Max(0.0, sec.Gap) * 0.5;
                    double webH = Math.Max(6.0, h - 2.0 * tf);
                    double flangeOff = (h - tf) * 0.5;
                    double cy = halfGap + b * 0.5;

                    Solid3d solid = CreateOrientedBox(webH, tw, len, new Vector3d(0, halfGap + tw * 0.5, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(-flangeOff, cy, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(flangeOff, cy, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(webH, tw, len, new Vector3d(0, -halfGap - tw * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(-flangeOff, -cy, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tf, b, len, new Vector3d(flangeOff, -cy, halfZ)));
                    return solid;
                }

                case SectionShapeType.ColdFormedC:
                {
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double hx = h * 0.5, by = b * 0.5;
                    double lip = Math.Max(t * 2.0, Math.Min(sec.Lip > 0 ? sec.Lip : 15.0, hx - t * 1.5));

                    Solid3d solid = CreateOrientedBox(h, t, len, new Vector3d(0, -by + t * 0.5, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(t, b, len, new Vector3d(-hx + t * 0.5, 0, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(t, b, len, new Vector3d(hx - t * 0.5, 0, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(lip, t, len, new Vector3d(-hx + lip * 0.5, by - t * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(lip, t, len, new Vector3d(hx - lip * 0.5, by - t * 0.5, halfZ)));
                    return solid;
                }

                case SectionShapeType.ZBeam:
                {
                    double halfWeb = tw * 0.5;
                    double flangeOut = Math.Max(tw + 2.0, b);
                    double hx = h * 0.5;
                    double webH = Math.Max(6.0, h - 2.0 * tf);

                    Solid3d solid = CreateOrientedBox(webH, tw, len, new Vector3d(0, 0, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(tf, flangeOut, len, new Vector3d(hx - tf * 0.5, (flangeOut - tw) * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(tf, flangeOut, len, new Vector3d(-hx + tf * 0.5, -(flangeOut - tw) * 0.5, halfZ)));
                    return solid;
                }

                case SectionShapeType.ColdFormedZ:
                {
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double hx = h * 0.5;
                    double lip = Math.Max(t * 2.0, Math.Min(sec.Lip > 0 ? sec.Lip : 15.0, hx - t * 1.5));
                    double flangeOut = Math.Max(t * 3.0, b);

                    Solid3d solid = CreateOrientedBox(h, t, len, new Vector3d(0, 0, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(t, flangeOut, len, new Vector3d(hx - t * 0.5, (flangeOut - t) * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(t, flangeOut, len, new Vector3d(-hx + t * 0.5, -(flangeOut - t) * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(lip, t, len, new Vector3d(hx - lip * 0.5, flangeOut - t, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(lip, t, len, new Vector3d(-hx + lip * 0.5, -(flangeOut - t), halfZ)));
                    return solid;
                }

                case SectionShapeType.HatSection:
                {
                    double t = Math.Max(1.0, Math.Min(tw, Math.Min(h, b) * 0.25));
                    double hx = h * 0.5, by = b * 0.5;
                    double lip = Math.Max(t * 2.0, sec.Lip > 0 ? sec.Lip : 20.0);

                    Solid3d solid = CreateOrientedBox(t, b, len, new Vector3d(hx - t * 0.5, 0, halfZ));
                    UniteAndDispose(solid, CreateOrientedBox(h, t, len, new Vector3d(0, -by + t * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(h, t, len, new Vector3d(0, by - t * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(t, lip, len, new Vector3d(-hx + t * 0.5, -by - lip * 0.5, halfZ)));
                    UniteAndDispose(solid, CreateOrientedBox(t, lip, len, new Vector3d(-hx + t * 0.5, by + lip * 0.5, halfZ)));
                    return solid;
                }

                case SectionShapeType.RectTube:
                case SectionShapeType.SquareTube:
                case SectionShapeType.WeldedBox:
                case SectionShapeType.FlatBar:
                case SectionShapeType.SquareBar:
                    return CreateBoxOrHollowBoxSolid(sec, len);

                case SectionShapeType.PipeTube:
                case SectionShapeType.RoundBar:
                    return CreateCylinderOrPipeSolid(sec, len);

                default:
                    return CreateOrientedBox(h, b, len, new Vector3d(0, 0, halfZ));
            }
        }

        private static Solid3d CreateOrientedBox(double sizeX, double sizeY, double sizeZ, Vector3d offset)
        {
            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(sizeX, sizeY, sizeZ);
            box.TransformBy(Matrix3d.Displacement(offset));
            return box;
        }

        public static Solid3d SweepAlongPath(SectionProfile sec, IList<Point3d> path, bool smooth, bool closed)
        {
            if (sec == null || path == null || path.Count < 2) return null;
            if (!closed && path.Count == 2)
                return BuildMemberBetweenPoints(sec, path[0], path[1]);
            return CurveSweepService.SweepAlongPath(sec, path, smooth, closed);
        }
    }
}
