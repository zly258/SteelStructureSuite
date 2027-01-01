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
    /// <summary>基于 AutoCAD 原生 Solid3d 生成罐顶扇形/扇环平台实体（铺板+环向/径向梁+支柱+栏杆）。</summary>
    internal static class DslTankRoofPlatformCad
    {
        private const string Record = "SS_DSL_TANK_ROOF_PLATFORM_V1";

        private static void UniteInto(ref Solid3d acc, Solid3d part)
        {
            if (acc == null) { acc = part; return; }
            try { acc.BooleanOperation(BooleanOperationType.BoolUnite, part); }
            finally { part.Dispose(); }
        }

        private static Solid3d MakeAnnularSector(double rIn, double rOut, double startRad, double sweepRad, bool isFullRing, double zBottom, double height)
        {
            if (isFullRing)
            {
                var outer = new Solid3d();
                var inner = new Solid3d();
                try
                {
                    outer.SetDatabaseDefaults(); outer.CreateFrustum(height, rOut, rOut, rOut);
                    inner.SetDatabaseDefaults(); inner.CreateFrustum(height + 2.0, rIn, rIn, rIn);
                    outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                    outer.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, zBottom + height * 0.5)));
                    return outer;
                }
                catch { outer.Dispose(); throw; }
                finally { inner.Dispose(); }
            }

            double endRad = startRad + sweepRad;
            var curves = new List<Curve>
            {
                new Arc(Point3d.Origin, rOut, startRad, endRad),
                new Arc(Point3d.Origin, rIn, startRad, endRad),
                new Line(new Point3d(rIn * Math.Cos(startRad), rIn * Math.Sin(startRad), 0.0),
                         new Point3d(rOut * Math.Cos(startRad), rOut * Math.Sin(startRad), 0.0)),
                new Line(new Point3d(rIn * Math.Cos(endRad), rIn * Math.Sin(endRad), 0.0),
                         new Point3d(rOut * Math.Cos(endRad), rOut * Math.Sin(endRad), 0.0))
            };
            try
            {
                using (var col = new DBObjectCollection())
                {
                    foreach (var c in curves) col.Add(c);
                    var regs = Region.CreateFromCurves(col);
                    if (regs.Count != 1 || !(regs[0] is Region reg))
                    {
                        foreach (DBObject o in regs) o?.Dispose();
                        throw new InvalidOperationException("扇环面域创建失败。");
                    }
                    try
                    {
                        var s = new Solid3d();
                        try
                        {
                            s.SetDatabaseDefaults();
                            s.Extrude(reg, height, 0.0);
                            s.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, zBottom)));
                            return s;
                        }
                        catch { s.Dispose(); throw; }
                    }
                    finally { reg.Dispose(); }
                }
            }
            finally { foreach (var c in curves) c?.Dispose(); }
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
            catch { s.Dispose(); throw; }
        }

        internal static Solid3d Build(CreateTankRoofPlatformOp op, double yaw = 0, Vector3d translation = default(Vector3d))
        {
            var s = op.Source.TankRoofPlatform;
            var origin = op.Source.Placement.Origin;
            double elev = op.ElevationMm;
            double rIn = op.InnerRadiusMm;
            double rOut = op.OuterRadiusMm;
            double deckT = s.DeckThicknessMm ?? 8.0;
            double radBeamH = s.RadialBeamHeightMm ?? 200.0;
            double radBeamW = s.RadialBeamWidthMm ?? 100.0;
            double ringBeamH = s.RingBeamHeightMm ?? 200.0;
            double ringBeamW = s.RingBeamWidthMm ?? 100.0;
            double supH = s.SupportHeightMm ?? 400.0;
            double supSize = s.SupportSizeMm ?? 100.0;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            double railD = s.RailDiameterMm ?? 38.0;
            double postSpace = s.PostSpacingMm ?? 1200.0;

            Solid3d combined = null;
            try
            {
                // 1. 扇环铺板
                UniteInto(ref combined, MakeAnnularSector(rIn, rOut, op.StartAngleRad, op.SweepAngleRad, op.IsFullRing, elev - deckT, deckT));

                // 2. 内外环向梁
                double zBeamBot = elev - deckT - ringBeamH;
                UniteInto(ref combined, MakeAnnularSector(rIn, rIn + ringBeamW, op.StartAngleRad, op.SweepAngleRad, op.IsFullRing, zBeamBot, ringBeamH));
                UniteInto(ref combined, MakeAnnularSector(rOut - ringBeamW, rOut, op.StartAngleRad, op.SweepAngleRad, op.IsFullRing, zBeamBot, ringBeamH));

                // 3. 径向支撑梁 + 4. 竖向支柱
                double rSpanIn = rIn + ringBeamW;
                double rSpanOut = rOut - ringBeamW;
                double rSpan = rSpanOut - rSpanIn;
                double rMid = 0.5 * (rSpanIn + rSpanOut);
                for (int i = 0; i < op.RadialBeamCount; i++)
                {
                    double frac = op.IsFullRing
                        ? (double)i / op.RadialBeamCount
                        : (op.RadialBeamCount == 1 ? 0.5 : (double)i / (op.RadialBeamCount - 1));
                    double th = op.StartAngleRad + op.SweepAngleRad * frac;
                    var rad = new Vector3d(Math.Cos(th), Math.Sin(th), 0.0);
                    var tan = new Vector3d(-Math.Sin(th), Math.Cos(th), 0.0);
                    UniteInto(ref combined, MakeOrientedBox(
                        new Point3d(rMid * Math.Cos(th), rMid * Math.Sin(th), elev - deckT - radBeamH * 0.5),
                        rad, tan, Vector3d.ZAxis, rSpan, radBeamW, radBeamH));

                    if (supH > 1e-6)
                    {
                        foreach (double rLeg in new[] { rIn + ringBeamW * 0.5, rOut - ringBeamW * 0.5 })
                        {
                            UniteInto(ref combined, MakeOrientedBox(
                                new Point3d(rLeg * Math.Cos(th), rLeg * Math.Sin(th), zBeamBot - supH * 0.5),
                                rad, tan, Vector3d.ZAxis, supSize, supSize, supH));
                        }
                    }
                }

                // 5. 外弧栏杆
                double postH = hrH - railD;
                double rRailMid = rOut - railD * 0.5;
                for (int i = 0; i < op.OuterPostCount; i++)
                {
                    double frac = op.IsFullRing
                        ? (double)i / op.OuterPostCount
                        : (op.OuterPostCount == 1 ? 0.5 : (double)i / (op.OuterPostCount - 1));
                    double th = op.StartAngleRad + op.SweepAngleRad * frac;
                    var rad = new Vector3d(Math.Cos(th), Math.Sin(th), 0.0);
                    var tan = new Vector3d(-Math.Sin(th), Math.Cos(th), 0.0);
                    UniteInto(ref combined, MakeOrientedBox(
                        new Point3d(rRailMid * Math.Cos(th), rRailMid * Math.Sin(th), elev + postH * 0.5),
                        rad, tan, Vector3d.ZAxis, railD, railD, postH));
                }
                UniteInto(ref combined, MakeAnnularSector(rOut - railD, rOut, op.StartAngleRad, op.SweepAngleRad, op.IsFullRing, elev + postH, railD));
                UniteInto(ref combined, MakeAnnularSector(rOut - 2.0 * railD, rOut - railD, op.StartAngleRad, op.SweepAngleRad, op.IsFullRing, elev + postH * 0.5 - railD * 0.5, railD));

                // 6. 非整圆时的两侧径向端边栏杆
                if (!op.IsFullRing)
                {
                    double sideSpan = (rOut - railD) - rIn;
                    int sideMidPosts = Math.Max(1, (int)Math.Ceiling(sideSpan / postSpace));
                    foreach (double th in new[] { op.StartAngleRad, op.StartAngleRad + op.SweepAngleRad })
                    {
                        var rad = new Vector3d(Math.Cos(th), Math.Sin(th), 0.0);
                        var tan = new Vector3d(-Math.Sin(th), Math.Cos(th), 0.0);
                        for (int k = 0; k < sideMidPosts; k++)
                        {
                            double rP = rIn + railD * 0.5 + (sideSpan - railD) * k / Math.Max(1, sideMidPosts);
                            UniteInto(ref combined, MakeOrientedBox(
                                new Point3d(rP * Math.Cos(th), rP * Math.Sin(th), elev + postH * 0.5),
                                rad, tan, Vector3d.ZAxis, railD, railD, postH));
                        }
                        double rSideMid = rIn + sideSpan * 0.5;
                        UniteInto(ref combined, MakeOrientedBox(
                            new Point3d(rSideMid * Math.Cos(th), rSideMid * Math.Sin(th), elev + postH + railD * 0.5),
                            rad, tan, Vector3d.ZAxis, sideSpan, railD, railD));
                        UniteInto(ref combined, MakeOrientedBox(
                            new Point3d(rSideMid * Math.Cos(th), rSideMid * Math.Sin(th), elev + postH * 0.5),
                            rad, tan, Vector3d.ZAxis, sideSpan, railD, railD));
                    }
                }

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

        internal static DslStructureSpec WorldSpec(CreateTankRoofPlatformOp op, double yaw, Vector3d translation)
        {
            var source = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if (yaw != 0 || translation.Length != 0)
            {
                source.Placement.Origin = Rotate(source.Placement.Origin, yaw);
                source.Placement.Origin[0] += translation.X;
                source.Placement.Origin[1] += translation.Y;
                source.Placement.Origin[2] += translation.Z;
                source.TankRoofPlatform.StartAngleDeg = (source.TankRoofPlatform.StartAngleDeg ?? 0.0) + yaw * 180.0 / Math.PI;
            }
            return source;
        }

        internal static void Persist(Transaction tr, Solid3d solid, CreateTankRoofPlatformOp op, double yaw, Vector3d translation)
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
            DslTankRoofPlatform.Plan(source);
            return true;
        }
    }
}
