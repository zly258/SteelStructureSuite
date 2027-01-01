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
    /// <summary>基于 AutoCAD 原生 ACIS 弧面挤出 + 布尔通孔生成 JB/T 4712 标准弧顶鞍座实体。</summary>
    internal static class DslSaddleSupportCad
    {
        private const string Record = "SS_DSL_SADDLE_SUPPORT_V1";

        private static void UniteInto(ref Solid3d acc, Solid3d part)
        {
            if (acc == null) { acc = part; return; }
            try { acc.BooleanOperation(BooleanOperationType.BoolUnite, part); }
            finally { part.Dispose(); }
        }

        private static Solid3d MakeWearPlate(CreateSaddleSupportOp op)
        {
            double rv = op.VesselRadiusMm;
            double ro = rv + op.WearPlateThicknessMm;
            double halfWrap = op.WrapAngleRad * 0.5;
            double aStart = -Math.PI * 0.5 - halfWrap;
            double aEnd = -Math.PI * 0.5 + halfWrap;
            var center2d = new Point3d(0.0, op.CenterHeightMm, 0.0);
            var curves = new List<Curve>
            {
                new Arc(center2d, ro, aStart, aEnd),
                new Arc(center2d, rv, aStart, aEnd),
                new Line(new Point3d(rv * Math.Cos(aStart), op.CenterHeightMm + rv * Math.Sin(aStart), 0.0),
                         new Point3d(ro * Math.Cos(aStart), op.CenterHeightMm + ro * Math.Sin(aStart), 0.0)),
                new Line(new Point3d(rv * Math.Cos(aEnd), op.CenterHeightMm + rv * Math.Sin(aEnd), 0.0),
                         new Point3d(ro * Math.Cos(aEnd), op.CenterHeightMm + ro * Math.Sin(aEnd), 0.0))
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
                        throw new InvalidOperationException("鞍座弧形垫板面域创建失败。");
                    }
                    try
                    {
                        var solid = new Solid3d();
                        try
                        {
                            solid.SetDatabaseDefaults();
                            solid.Extrude(reg, op.SaddleWidthMm, 0.0);
                            // 局部 (Y, Z, X) -> 世界 (X, Y, Z): X轴居中 [-saddleW/2, +saddleW/2]
                            solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                                new Point3d(-op.SaddleWidthMm * 0.5, 0.0, 0.0), Vector3d.YAxis, Vector3d.ZAxis, Vector3d.XAxis));
                            return solid;
                        }
                        catch { solid.Dispose(); throw; }
                    }
                    finally { reg.Dispose(); }
                }
            }
            finally { foreach (var c in curves) c?.Dispose(); }
        }

        private static Solid3d MakeCurvedWeb(CreateSaddleSupportOp op)
        {
            double ro = op.VesselRadiusMm + op.WearPlateThicknessMm;
            double halfChord = ro * Math.Sin(op.WrapAngleRad * 0.5);
            double webHalfY = Math.Min(op.BasePlateLengthMm * 0.5, halfChord);
            double alpha = Math.Asin(Math.Min(1.0, webHalfY / ro));
            double aStart = -Math.PI * 0.5 - alpha;
            double aEnd = -Math.PI * 0.5 + alpha;
            double zEnd = op.CenterHeightMm - ro * Math.Cos(alpha);
            double baseT = op.BasePlateThicknessMm;

            var curves = new List<Curve>
            {
                new Arc(new Point3d(0.0, op.CenterHeightMm, 0.0), ro, aStart, aEnd),
                new Line(new Point3d(-webHalfY, baseT, 0.0), new Point3d(webHalfY, baseT, 0.0)),
                new Line(new Point3d(-webHalfY, baseT, 0.0), new Point3d(-webHalfY, zEnd, 0.0)),
                new Line(new Point3d(webHalfY, baseT, 0.0), new Point3d(webHalfY, zEnd, 0.0))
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
                        throw new InvalidOperationException("鞍座弧顶腹板面域创建失败。");
                    }
                    try
                    {
                        var solid = new Solid3d();
                        try
                        {
                            solid.SetDatabaseDefaults();
                            solid.Extrude(reg, op.WebThicknessMm, 0.0);
                            solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                                new Point3d(-op.WebThicknessMm * 0.5, 0.0, 0.0), Vector3d.YAxis, Vector3d.ZAxis, Vector3d.XAxis));
                            return solid;
                        }
                        catch { solid.Dispose(); throw; }
                    }
                    finally { reg.Dispose(); }
                }
            }
            finally { foreach (var c in curves) c?.Dispose(); }
        }

        private static Solid3d MakeBasePlateWithRealAnchorHoles(CreateSaddleSupportOp op)
        {
            var plate = new Solid3d();
            try
            {
                plate.SetDatabaseDefaults();
                plate.CreateBox(op.BasePlateWidthMm, op.BasePlateLengthMm, op.BasePlateThicknessMm);
                plate.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, op.BasePlateThicknessMm * 0.5)));

                // 真实 ACIS 布尔减去圆柱通孔（绝非贴片假孔）
                foreach (var hole in op.AnchorHoles)
                {
                    double r = hole.DiameterMm * 0.5;
                    using (var cyl = new Solid3d())
                    {
                        cyl.SetDatabaseDefaults();
                        cyl.CreateFrustum(op.BasePlateThicknessMm + 4.0, r, r, r);
                        cyl.TransformBy(Matrix3d.Displacement(new Vector3d(hole.XMm, hole.YMm, op.BasePlateThicknessMm * 0.5)));
                        plate.BooleanOperation(BooleanOperationType.BoolSubtract, cyl);
                    }
                }
                return plate;
            }
            catch
            {
                plate.Dispose();
                throw;
            }
        }

        internal static Solid3d Build(CreateSaddleSupportOp op, double yaw = 0, Vector3d translation = default(Vector3d))
        {
            var origin = op.Source.Placement.Origin;
            double ro = op.VesselRadiusMm + op.WearPlateThicknessMm;
            double ribOutX = Math.Min(op.SaddleWidthMm, op.BasePlateWidthMm) * 0.5;
            double ribDepthX = ribOutX - op.WebThicknessMm * 0.5;
            double ribCenterX = op.WebThicknessMm * 0.5 + ribDepthX * 0.5;

            Solid3d combined = null;
            try
            {
                UniteInto(ref combined, MakeBasePlateWithRealAnchorHoles(op));
                UniteInto(ref combined, MakeWearPlate(op));
                UniteInto(ref combined, MakeCurvedWeb(op));

                foreach (double yk in op.RibYPositionsMm)
                {
                    double yInner = Math.Max(0.0, Math.Abs(yk) - op.RibThicknessMm * 0.5);
                    double zTop = op.CenterHeightMm - Math.Sqrt(Math.Max(0.0, ro * ro - yInner * yInner));
                    double ribH = zTop - op.BasePlateThicknessMm;
                    double zMid = op.BasePlateThicknessMm + ribH * 0.5;
                    foreach (double sx in new[] { 1.0, -1.0 })
                    {
                        var rib = new Solid3d();
                        try
                        {
                            rib.SetDatabaseDefaults();
                            rib.CreateBox(ribDepthX, op.RibThicknessMm, ribH);
                            rib.TransformBy(Matrix3d.Displacement(new Vector3d(sx * ribCenterX, yk, zMid)));
                            UniteInto(ref combined, rib);
                        }
                        catch { rib.Dispose(); throw; }
                    }
                }

                combined.TransformBy(Matrix3d.Displacement(new Vector3d(origin[0], origin[1], origin[2])));

                using (var clone = (Solid3d)combined.Clone())
                {
                    var extras = clone.SeparateBody();
                    try
                    {
                        if (extras != null && extras.Length > 0)
                            throw new InvalidOperationException("SaddleSupport 鞍座实体必须为单个连通实体。");
                    }
                    finally
                    {
                        if (extras != null) foreach (var obj in extras) obj?.Dispose();
                    }
                }

                double volume = combined.MassProperties.Volume;
                if (double.IsNaN(volume) || double.IsInfinity(volume) ||
                    Math.Abs(volume - op.VolumeMm3) > Math.Max(5.0, op.VolumeMm3 * 5e-3))
                {
                    throw new InvalidOperationException("SaddleSupport 原生实体体积与解析值（含锚栓通孔扣减）不一致。");
                }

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

        internal static DslStructureSpec WorldSpec(CreateSaddleSupportOp op, double yaw, Vector3d translation)
        {
            var source = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if (yaw != 0 || translation.Length != 0)
            {
                source.Placement.Origin = Rotate(source.Placement.Origin, yaw);
                source.Placement.Origin[0] += translation.X;
                source.Placement.Origin[1] += translation.Y;
                source.Placement.Origin[2] += translation.Z;
            }
            return source;
        }

        internal static void Persist(Transaction tr, Solid3d solid, CreateSaddleSupportOp op, double yaw, Vector3d translation)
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
            DslSaddleSupport.Plan(source);
            return true;
        }
    }
}
