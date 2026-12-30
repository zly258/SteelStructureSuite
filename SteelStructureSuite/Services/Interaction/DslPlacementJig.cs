using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// DSL 动态放置单线线框交互器（DrawJig）：
    /// 在拾取插入基点时实时显示绿色单线轮廓预览，支持按 R 旋转 90°、按 E 指定放置标高 Z、直接输入坐标或鼠标落位。
    /// </summary>
    public sealed class DslPlacementJig : DrawJig
    {
        private readonly List<Tuple<Point3d, Point3d>> _localSegments = new List<Tuple<Point3d, Point3d>>();
        private readonly JigPromptPointOptions _promptOpts;
        private Point3d _currentPt = Point3d.Origin;
        private double _rotationRad;
        private double _elevationZ;
        private bool _elevationPinned;
        private Matrix3d _cachedWorldMatrix = Matrix3d.Identity;
        private bool _matrixDirty = true;

        public Point3d PickedOrigin => _currentPt;
        public double RotationRad => _rotationRad;
        public double ElevationZ => _elevationZ;
        public bool ElevationPinned => _elevationPinned;

        /// <summary>根据执行计划预计算局部单线预览线段（拖动期间零克隆、零重复计算）。</summary>
        public DslPlacementJig(ModelingExecutionPlan plan, string displayName = null)
        {
            if (plan?.Operations != null)
            {
                for (int i = 0; i < plan.Operations.Count; i++)
                {
                    AddOpWireframe(plan.Operations[i]);
                }
            }

            // 若无可识别预览线段，绘制默认局部坐标十字标线作为单线提示，确保拖动期间始终可见
            if (_localSegments.Count == 0)
            {
                AddCrosshair(Point3d.Origin, 500.0);
            }

            string label = string.IsNullOrWhiteSpace(displayName) ? "DSL 总成" : displayName;
            _promptOpts = new JigPromptPointOptions($"\n请拾取 [{label}] 插入基点（单线预览）: ")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates
                                  | UserInputControls.GovernedByOrthoMode
                                  | UserInputControls.GovernedByUCSDetect
            };
            _promptOpts.Keywords.Add("R", "R", "旋转90°(R)");
            _promptOpts.Keywords.Add("E", "E", "指定标高(E)");
        }

        private void AddOpWireframe(IModelingIrOp op)
        {
            if (op == null) return;

            if (op is CreateStructureOp st && st.BuildSpec != null)
            {
                SteelStructureParams p = DslCadExecutor.MapBuildSpecToSteelStructureParams(st.BuildSpec);
                List<Tuple<Point3d, Point3d>> segs = SteelStructureBuilder.BuildFastPreviewWireframeLines(p);
                if (segs != null && segs.Count > 0)
                    _localSegments.AddRange(segs);
                return;
            }

            if (op is CreateWeldedGratingOp grate && grate.Source?.WeldedGratingPanel != null)
            {
                var g = grate.Source.WeldedGratingPanel;
                var o = grate.Source.Placement?.Origin;
                double x = o != null && o.Count > 0 ? o[0] : 0;
                double y = o != null && o.Count > 1 ? o[1] : 0;
                double z = o != null && o.Count > 2 ? o[2] : 0;
                double len = Math.Max(1.0, g.LengthMm);
                double wid = Math.Max(1.0, g.WidthMm);
                double h = Math.Max(1.0, g.BearingDepthMm);
                double rot = (grate.Source.Placement?.RotationDeg ?? 0.0) * Math.PI / 180.0;
                AddRotatedBox(new Point3d(x, y, z), len, wid, h, rot);
                return;
            }

            if (op is CreateCircularTubePathOp tube && tube.Source?.CircularTubePath != null)
            {
                var tp = tube.Source.CircularTubePath;
                var o = tube.Source.Placement?.Origin;
                Point3d basePt = ToPt(o);
                if (tp.Points != null && tp.Points.Count >= 2)
                {
                    Vector3d ax = ToVec(tp.AxisX, Vector3d.XAxis);
                    Vector3d ay = ToVec(tp.AxisY, Vector3d.YAxis);
                    double rot = (tube.Source.Placement?.RotationDeg ?? 0.0) * Math.PI / 180.0;
                    Matrix3d rotM = Matrix3d.Rotation(rot, Vector3d.ZAxis, basePt);
                    for (int i = 0; i + 1 < tp.Points.Count; i++)
                    {
                        var p0 = tp.Points[i];
                        var p1 = tp.Points[i + 1];
                        if (p0 == null || p1 == null || p0.Count < 2 || p1.Count < 2) continue;
                        Point3d a = (basePt + ax * p0[0] + ay * p0[1]).TransformBy(rotM);
                        Point3d b = (basePt + ax * p1[0] + ay * p1[1]).TransformBy(rotM);
                        _localSegments.Add(Tuple.Create(a, b));
                    }
                }
                else
                {
                    AddCrosshair(basePt, Math.Max(100.0, tp.OuterDiameterMm * 2.0));
                }
                return;
            }

            if (op is CreateClippedSteelStockOp cs && cs.Source?.ClippedSteelStock != null)
            {
                Point3d a = ToPt(cs.Source.Placement?.Origin);
                double rot = (cs.Source.Placement?.RotationDeg ?? 0.0) * Math.PI / 180.0;
                double span = cs.Source.ClippedSteelStock.SpanMm;
                double dz = cs.Source.ClippedSteelStock.DeltaZMm ?? 0.0;
                Point3d b = a + new Vector3d(span * Math.Cos(rot), span * Math.Sin(rot), dz);
                _localSegments.Add(Tuple.Create(a, b));
                return;
            }

            if (op is CreateProfileExtrusionOp ext && ext.Spec != null)
            {
                if (_localSegments.Count >= 800) return;
                var sp = ext.Spec;
                Point3d a = ToPt(ext.Source?.Placement?.Origin);
                Vector3d dir = ToVec(sp.Direction, Vector3d.ZAxis);
                if (dir.Length < 1e-6) dir = Vector3d.ZAxis;
                dir = dir.GetNormal();
                double len = Math.Max(10.0, sp.LengthMm);
                if (sp.Profile != null && sp.Profile.Count >= 3 && sp.AxisX?.Count >= 3 && sp.AxisY?.Count >= 3)
                {
                    Vector3d ax = ToVec(sp.AxisX, Vector3d.XAxis);
                    Vector3d ay = ToVec(sp.AxisY, Vector3d.YAxis);
                    int n = sp.Profile.Count;
                    int step = Math.Max(1, n / 12);
                    for (int i = 0; i < n; i++)
                    {
                        var p0 = sp.Profile[i];
                        var p1 = sp.Profile[(i + 1) % n];
                        if (p0?.Count < 2 || p1?.Count < 2) continue;
                        Point3d b0 = a + ax * p0[0] + ay * p0[1];
                        Point3d b1 = a + ax * p1[0] + ay * p1[1];
                        _localSegments.Add(Tuple.Create(b0, b1));
                        _localSegments.Add(Tuple.Create(b0 + dir * len, b1 + dir * len));
                        if (i % step == 0) _localSegments.Add(Tuple.Create(b0, b0 + dir * len));
                    }
                }
                else
                {
                    _localSegments.Add(Tuple.Create(a, a + dir * len));
                }
                return;
            }

            if (op is CreateEllipsoidalHeadOp eh && eh.Source?.EllipsoidalHead != null)
            {
                if (_localSegments.Count >= 800) return;
                var s = eh.Source.EllipsoidalHead;
                Point3d c = ToPt(eh.Source.Placement?.Origin);
                Vector3d axis = ToVec(s.Axis, Vector3d.ZAxis).GetNormal();
                AddJigRing(c, axis, s.OuterDiameterMm * 0.5, 0, Math.PI * 2.0, 16);
                return;
            }

            if (op is CreateSphericalJointOp sj && sj.Source?.SphericalJoint != null)
            {
                if (_localSegments.Count >= 800) return;
                Point3d c = ToPt(sj.Source.Placement?.Origin);
                double r = Math.Max(50.0, sj.Source.SphericalJoint.OuterDiameterMm * 0.5);
                AddJigRing(c, Vector3d.ZAxis, r, 0, Math.PI * 2.0, 12);
                AddJigRing(c, Vector3d.XAxis, r, 0, Math.PI * 2.0, 12);
                return;
            }

            if (op is CreateSphericalCapOp cap && cap.Source?.SphericalCap != null)
            {
                if (_localSegments.Count >= 800) return;
                Point3d c = ToPt(cap.Source.Placement?.Origin);
                AddJigRing(c, Vector3d.ZAxis, Math.Max(50.0, cap.Source.SphericalCap.BaseDiameterMm * 0.5), 0, Math.PI * 2.0, 16);
                return;
            }

            if (op is CreateProfileRevolutionOp rev && rev.Source?.ProfileRevolution != null)
            {
                if (_localSegments.Count >= 800) return;
                var rs = rev.Source.ProfileRevolution;
                Point3d c = ToPt(rev.Source.Placement?.Origin);
                Vector3d axis = ToVec(rs.Axis, Vector3d.ZAxis).GetNormal();
                double rBase = rs.RadiusMm;
                double rOut = rs.Profile != null && rs.Profile.Count > 0 ? rs.Profile.Max(pt => rBase + pt[0]) : rBase;
                double z0 = rs.Profile != null && rs.Profile.Count > 0 ? rs.Profile.Min(pt => pt[1]) : 0;
                double z1 = rs.Profile != null && rs.Profile.Count > 0 ? rs.Profile.Max(pt => pt[1]) : 0;
                double sweep = (rs.SweepDeg > 0 && rs.SweepDeg <= 360.0 ? rs.SweepDeg : 360.0) * Math.PI / 180.0;
                AddJigRing(c + axis * z0, axis, Math.Max(50.0, rOut), 0, sweep, 16);
                if (Math.Abs(z1 - z0) > 1.0)
                    AddJigRing(c + axis * z1, axis, Math.Max(50.0, rOut), 0, sweep, 16);
            }
        }

        private void AddJigRing(Point3d center, Vector3d axis, double radius, double axialOffset, double sweepRad, int segs)
        {
            if (radius < 1.0 || segs < 4) return;
            Vector3d refV = Math.Abs(axis.Z) < 0.9 ? Vector3d.ZAxis : Vector3d.XAxis;
            Vector3d u = axis.CrossProduct(refV).GetNormal();
            Vector3d v = axis.CrossProduct(u).GetNormal();
            Point3d o = center + axis * axialOffset;
            Point3d prev = o + u * radius;
            for (int i = 1; i <= segs; i++)
            {
                double ang = sweepRad * i / segs;
                Point3d cur = o + (u * Math.Cos(ang) + v * Math.Sin(ang)) * radius;
                _localSegments.Add(Tuple.Create(prev, cur));
                prev = cur;
            }
        }

        private void AddRotatedBox(Point3d origin, double lenX, double lenY, double heightZ, double rotRad)
        {
            Matrix3d m = Matrix3d.Rotation(rotRad, Vector3d.ZAxis, origin);
            Point3d p0 = origin;
            Point3d p1 = (origin + new Vector3d(lenX, 0, 0)).TransformBy(m);
            Point3d p2 = (origin + new Vector3d(lenX, lenY, 0)).TransformBy(m);
            Point3d p3 = (origin + new Vector3d(0, lenY, 0)).TransformBy(m);
            Point3d q0 = origin + new Vector3d(0, 0, heightZ);
            Point3d q1 = p1 + new Vector3d(0, 0, heightZ);
            Point3d q2 = p2 + new Vector3d(0, 0, heightZ);
            Point3d q3 = p3 + new Vector3d(0, 0, heightZ);
            _localSegments.Add(Tuple.Create(p0, p1));
            _localSegments.Add(Tuple.Create(p1, p2));
            _localSegments.Add(Tuple.Create(p2, p3));
            _localSegments.Add(Tuple.Create(p3, p0));
            _localSegments.Add(Tuple.Create(q0, q1));
            _localSegments.Add(Tuple.Create(q1, q2));
            _localSegments.Add(Tuple.Create(q2, q3));
            _localSegments.Add(Tuple.Create(q3, q0));
            _localSegments.Add(Tuple.Create(p0, q0));
            _localSegments.Add(Tuple.Create(p1, q1));
            _localSegments.Add(Tuple.Create(p2, q2));
            _localSegments.Add(Tuple.Create(p3, q3));
        }

        private void AddCrosshair(Point3d c, double halfLen)
        {
            _localSegments.Add(Tuple.Create(c + new Vector3d(-halfLen, 0, 0), c + new Vector3d(halfLen, 0, 0)));
            _localSegments.Add(Tuple.Create(c + new Vector3d(0, -halfLen, 0), c + new Vector3d(0, halfLen, 0)));
            _localSegments.Add(Tuple.Create(c, c + new Vector3d(0, 0, halfLen)));
        }

        private static Point3d ToPt(IList<double> coords)
        {
            if (coords == null) return Point3d.Origin;
            return new Point3d(
                coords.Count > 0 ? coords[0] : 0.0,
                coords.Count > 1 ? coords[1] : 0.0,
                coords.Count > 2 ? coords[2] : 0.0);
        }

        private static Vector3d ToVec(IList<double> coords, Vector3d fallback)
        {
            if (coords == null || coords.Count < 3) return fallback;
            var v = new Vector3d(coords[0], coords[1], coords[2]);
            return v.Length > 1e-8 ? v.GetNormal() : fallback;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            PromptPointResult res = prompts.AcquirePoint(_promptOpts);
            if (res.Status == PromptStatus.Keyword)
            {
                if (string.Equals(res.StringResult, "R", StringComparison.OrdinalIgnoreCase))
                {
                    _rotationRad = (_rotationRad + Math.PI * 0.5) % (Math.PI * 2.0);
                    _matrixDirty = true;
                    return SamplerStatus.OK;
                }
                if (string.Equals(res.StringResult, "E", StringComparison.OrdinalIgnoreCase))
                {
                    var elevOpts = new JigPromptDistanceOptions("\n输入放置标高 Z (mm): ")
                    {
                        UseBasePoint = false,
                        DefaultValue = _elevationZ
                    };
                    PromptDoubleResult elevRes = prompts.AcquireDistance(elevOpts);
                    if (elevRes.Status == PromptStatus.OK)
                    {
                        _elevationZ = elevRes.Value;
                        _elevationPinned = true;
                        _currentPt = new Point3d(_currentPt.X, _currentPt.Y, _elevationZ);
                        _matrixDirty = true;
                    }
                    return SamplerStatus.OK;
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status != PromptStatus.OK) return SamplerStatus.Cancel;

            if (res.Value.DistanceTo(_currentPt) < 1e-2)
                return SamplerStatus.NoChange;

            AssemblyPlacementMath.ResolveCoordinatesAfterElevation(
                res.Value.X, res.Value.Y, res.Value.Z, _elevationZ, _elevationPinned,
                out double x, out double y, out double z);
            _currentPt = new Point3d(x, y, z);
            _matrixDirty = true;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            short oldColor = draw.SubEntityTraits.Color;
            draw.SubEntityTraits.Color = 3; // 亮绿色单线实时预览

            if (_matrixDirty)
            {
                _cachedWorldMatrix = Matrix3d.Displacement(_currentPt - Point3d.Origin) *
                                     Matrix3d.Rotation(_rotationRad, Vector3d.ZAxis, Point3d.Origin);
                _matrixDirty = false;
            }

            for (int i = 0; i < _localSegments.Count; i++)
            {
                var seg = _localSegments[i];
                draw.Geometry.WorldLine(
                    seg.Item1.TransformBy(_cachedWorldMatrix),
                    seg.Item2.TransformBy(_cachedWorldMatrix));
            }

            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }
}
