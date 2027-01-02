// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>基于 AutoCAD 原生 Solid3d 扫掠/挤出生成连续 45° 螺旋盘梯实体（含内外梯梁、踏步、双侧扶手、三角架）。</summary>
    internal static class DslTankSpiralStairCad
    {
        private const string Record = "SS_DSL_TANK_SPIRAL_STAIR_V1";

        private static void UniteInto(ref Solid3d acc, Solid3d part)
        {
            if (acc == null)
            {
                acc = part;
                return;
            }
            try { acc.BooleanOperation(BooleanOperationType.BoolUnite, part); }
            finally { part.Dispose(); }
        }

        private static Solid3d MakeOrientedBox(Point3d center, Vector3d xAxis, Vector3d yAxis, Vector3d zAxis, double lx, double ly, double lz)
        {
            var s = new Solid3d();
            try
            {
                s.SetDatabaseDefaults();
                s.CreateBox(lx, ly, lz);
                s.TransformBy(Matrix3d.AlignCoordinateSystem(
                    Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                    center, xAxis, yAxis, zAxis));
                return s;
            }
            catch
            {
                s.Dispose();
                throw;
            }
        }

        private static Solid3d MakeHelixBeam(double radius, double startRad, double sweepRad, int sign, double totalH, double zOffset, double radialWidth, double height)
        {
            // 按弦高误差 <= 0.5 mm 自适应分段（避免大直径储罐 10° 粗弦向罐壁内凹撞上加强角钢），上限 120 段兼顾 ACIS 性能
            double maxChordAngle = radius > 100.0
                ? 2.0 * Math.Acos(Math.Max(0.99, 1.0 - 0.5 / radius))
                : Math.PI / 18.0;
            double stepRad = Math.Min(Math.PI / 18.0, Math.Max(Math.PI / 180.0, maxChordAngle));
            int segs = Math.Min(120, Math.Max(16, (int)Math.Ceiling(sweepRad / stepRad)));
            Solid3d beam = null;
            try
            {
                for (int i = 0; i < segs; i++)
                {
                    double t0 = (double)i / segs;
                    double t1 = (double)(i + 1) / segs;
                    double th0 = startRad + sign * sweepRad * t0;
                    double th1 = startRad + sign * sweepRad * t1;
                    double thM = 0.5 * (th0 + th1);
                    var p0 = new Point3d(radius * Math.Cos(th0), radius * Math.Sin(th0), zOffset + totalH * t0);
                    var p1 = new Point3d(radius * Math.Cos(th1), radius * Math.Sin(th1), zOffset + totalH * t1);
                    var dir = p1 - p0;
                    double segLen = dir.Length;
                    if (segLen < 1e-4) continue;
                    var tan = dir.GetNormal();
                    var rad = new Vector3d(Math.Cos(thM), Math.Sin(thM), 0.0);
                    var up = rad.CrossProduct(tan).GetNormal();
                    if (up.Z < 0) up = -up;
                    var xLocal = tan.CrossProduct(up).GetNormal();
                    var mid = p0 + dir * 0.5;
                    UniteInto(ref beam, MakeOrientedBox(mid, xLocal, tan, up, radialWidth, segLen + 1.0, height));
                }
                return beam;
            }
            catch
            {
                beam?.Dispose();
                throw;
            }
        }

        private static Solid3d MakeTriangularBracket(double rTank, double rOut, double angleRad, double zTop, double depth, double thickness)
        {
            double span = rOut - rTank;
            using (var pl = new Polyline(3))
            {
                pl.AddVertexAt(0, new Point2d(rTank, zTop), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(rOut, zTop), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(rTank, zTop - depth), 0, 0, 0);
                pl.Closed = true;
                using (var col = new DBObjectCollection { pl })
                {
                    var regs = Region.CreateFromCurves(col);
                    if (regs.Count != 1 || !(regs[0] is Region reg))
                    {
                        foreach (DBObject o in regs) o?.Dispose();
                        throw new InvalidOperationException("螺旋盘梯三角架面域创建失败。");
                    }
                    try
                    {
                        var solid = new Solid3d();
                        try
                        {
                            solid.SetDatabaseDefaults();
                            solid.Extrude(reg, thickness, 0.0);
                            // 局部 XY -> (径向, 竖向), 挤出 Z -> 切向（居中）
                            var rad = new Vector3d(Math.Cos(angleRad), Math.Sin(angleRad), 0.0);
                            var up = Vector3d.ZAxis;
                            var tan = rad.CrossProduct(up).GetNormal();
                            var basePt = Point3d.Origin - tan * (thickness * 0.5);
                            solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                                basePt, rad, up, tan));
                            return solid;
                        }
                        catch
                        {
                            solid.Dispose();
                            throw;
                        }
                    }
                    finally { reg.Dispose(); }
                }
            }
        }

        internal static Solid3d Build(CreateTankSpiralStairOp op, double yaw = 0, Vector3d translation = default(Vector3d))
        {
            var s = op.Source.TankSpiralStair;
            var origin = op.Source.Placement.Origin;
            double totalH = s.TotalHeightMm;
            double strH = s.StringerHeightMm ?? 200.0;
            double strT = s.StringerThicknessMm ?? 10.0;
            double treadT = s.TreadThicknessMm ?? 6.0;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            double railD = s.RailDiameterMm ?? 38.0;
            double brkT = s.BracketThicknessMm ?? 10.0;
            double brkDepth = s.BracketDepthMm ?? 450.0;

            Solid3d combined = null;
            try
            {
                // 1. 内外连续螺旋梯梁
                UniteInto(ref combined, MakeHelixBeam(op.InnerRadiusMm + strT * 0.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, -strH * 0.5, strT, strH));
                UniteInto(ref combined, MakeHelixBeam(op.OuterRadiusMm - strT * 0.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, -strH * 0.5, strT, strH));

                // 2. 逐级踏步
                double treadSpanR = (op.OuterRadiusMm - strT) - (op.InnerRadiusMm + strT);
                double rMid = 0.5 * (op.InnerRadiusMm + op.OuterRadiusMm);
                for (int i = 0; i < op.StepCount; i++)
                {
                    double frac = (i + 0.5) / op.StepCount;
                    double th = op.StartAngleRad + op.DirectionSign * op.SweepAngleRad * frac;
                    double zTop = totalH * frac;
                    var rad = new Vector3d(Math.Cos(th), Math.Sin(th), 0.0);
                    var tan = new Vector3d(-Math.Sin(th) * op.DirectionSign, Math.Cos(th) * op.DirectionSign, 0.0);
                    var c = new Point3d(rMid * Math.Cos(th), rMid * Math.Sin(th), zTop - treadT * 0.5);
                    UniteInto(ref combined, MakeOrientedBox(c, rad, tan, Vector3d.ZAxis, treadSpanR, op.TreadDepthMm, treadT));
                }

                // 3. 三角架（底面贴合梯梁底，内端抵达罐壁半径 rTank）
                for (int i = 0; i < op.BracketCount; i++)
                {
                    double frac = op.BracketCount == 1 ? 0.5 : (double)i / (op.BracketCount - 1);
                    double th = op.StartAngleRad + op.DirectionSign * op.SweepAngleRad * frac;
                    double zTop = totalH * frac - strH;
                    UniteInto(ref combined, MakeTriangularBracket(op.TankRadiusMm, op.OuterRadiusMm, th, zTop, brkDepth, brkT));
                }

                // 4. 双侧扶手立柱 + 连续顶杆 + 连续中杆
                double postH = hrH - railD;
                for (int i = 0; i < op.PostCount; i++)
                {
                    double frac = op.PostCount == 1 ? 0.5 : (double)i / (op.PostCount - 1);
                    double th = op.StartAngleRad + op.DirectionSign * op.SweepAngleRad * frac;
                    double zBase = totalH * frac;
                    var rad = new Vector3d(Math.Cos(th), Math.Sin(th), 0.0);
                    var tan = new Vector3d(-Math.Sin(th), Math.Cos(th), 0.0);
                    foreach (double rPost in new[] { op.InnerRadiusMm + railD * 0.5, op.OuterRadiusMm - railD * 0.5 })
                    {
                        var c = new Point3d(rPost * Math.Cos(th), rPost * Math.Sin(th), zBase + postH * 0.5);
                        UniteInto(ref combined, MakeOrientedBox(c, rad, tan, Vector3d.ZAxis, railD, railD, postH));
                    }
                }
                // 顶杆
                UniteInto(ref combined, MakeHelixBeam(op.InnerRadiusMm + railD * 0.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, hrH - railD * 0.5, railD, railD));
                UniteInto(ref combined, MakeHelixBeam(op.OuterRadiusMm - railD * 0.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, hrH - railD * 0.5, railD, railD));
                // 中杆（贴合立柱内侧，零干涉）
                double zMidRail = 0.5 * postH;
                UniteInto(ref combined, MakeHelixBeam(op.InnerRadiusMm + railD * 1.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, zMidRail, railD, railD));
                UniteInto(ref combined, MakeHelixBeam(op.OuterRadiusMm - railD * 1.5, op.StartAngleRad, op.SweepAngleRad, op.DirectionSign, totalH, zMidRail, railD, railD));

                combined.TransformBy(Matrix3d.Displacement(new Vector3d(origin[0], origin[1], origin[2])));
                if (Math.Abs(yaw) > 1e-12)
                    combined.TransformBy(Matrix3d.Rotation(yaw, Vector3d.ZAxis, Point3d.Origin));
                if (translation.Length > 1e-12)
                    combined.TransformBy(Matrix3d.Displacement(translation));
                return combined;
            }
            catch
            {
                combined?.Dispose();
                throw;
            }
        }

        private static List<double> Rotate(List<double> a, double theta)
        {
            double c = Math.Cos(theta), sn = Math.Sin(theta);
            return new List<double> { a[0] * c - a[1] * sn, a[0] * sn + a[1] * c, a[2] };
        }

        internal static DslStructureSpec WorldSpec(CreateTankSpiralStairOp op, double yaw, Vector3d translation)
        {
            var source = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if (yaw != 0 || translation.Length != 0)
            {
                source.Placement.Origin = Rotate(source.Placement.Origin, yaw);
                source.Placement.Origin[0] += translation.X;
                source.Placement.Origin[1] += translation.Y;
                source.Placement.Origin[2] += translation.Z;
                source.TankSpiralStair.StartAngleDeg = (source.TankSpiralStair.StartAngleDeg ?? 0.0) + yaw * 180.0 / Math.PI;
            }
            return source;
        }

        internal static void Persist(Transaction tr, Solid3d solid, CreateTankSpiralStairOp op, double yaw, Vector3d translation)
        {
            var source = WorldSpec(op, yaw, translation);
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(source)));
            var values = new List<TypedValue>();
            for (int i = 0; i < payload.Length; i += 200)
                values.Add(new TypedValue((int)DxfCode.Text, payload.Substring(i, Math.Min(200, payload.Length - i))));
            if (solid.ExtensionDictionary.IsNull) solid.CreateExtensionDictionary();
            var dict = (DBDictionary)tr.GetObject(solid.ExtensionDictionary, OpenMode.ForWrite);
            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                Xrecord rec;
                if (dict.Contains(Record)) rec = (Xrecord)tr.GetObject(dict.GetAt(Record), OpenMode.ForWrite);
                else { rec = new Xrecord(); dict.SetAt(Record, rec); tr.AddNewlyCreatedDBObject(rec, true); }
                rec.Data = buffer;
            }
        }

        internal static bool TryRead(Transaction tr, Entity e, out DslStructureSpec source)
        {
            source = null;
            if (!(e is Solid3d) || e.ExtensionDictionary.IsNull) return false;
            var dict = (DBDictionary)tr.GetObject(e.ExtensionDictionary, OpenMode.ForRead);
            if (!dict.Contains(Record)) return false;
            var rec = (Xrecord)tr.GetObject(dict.GetAt(Record), OpenMode.ForRead);
            using (var b = rec.Data)
                source = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(
                    Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(b.AsArray().Select(v => v.Value as string)))));
            DslTankSpiralStair.Plan(source);
            return true;
        }
    }
}
