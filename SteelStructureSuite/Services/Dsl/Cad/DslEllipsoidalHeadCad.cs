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
    /// <summary>基于 AutoCAD 原生解析 Ellipse + Line 回转生成无棱纹椭球封头实体。</summary>
    internal static class DslEllipsoidalHeadCad
    {
        private const string Record = "SS_DSL_ELLIPSOIDAL_HEAD_V1";
        private static Vector3d V(IList<double> v) => new Vector3d(v[0], v[1], v[2]);

        private static Curve CreateQuarterEllipse(double semiR, double semiZ)
        {
            if (semiR >= semiZ)
            {
                return new Ellipse(
                    Point3d.Origin,
                    Vector3d.ZAxis,
                    new Vector3d(semiR, 0.0, 0.0),
                    semiZ / semiR,
                    0.0,
                    Math.PI * 0.5);
            }
            return new Ellipse(
                Point3d.Origin,
                Vector3d.ZAxis,
                new Vector3d(0.0, semiZ, 0.0),
                semiR / semiZ,
                -Math.PI * 0.5,
                0.0);
        }

        private static Region MakeProfileRegion(CreateEllipsoidalHeadOp op)
        {
            double ao = op.OuterRadiusMm;
            double bo = op.OuterRiseMm;
            double ai = op.InnerRadiusMm;
            double bi = op.InnerRiseMm;
            double h1 = op.StraightFlangeMm;
            var curves = new List<Curve>();
            try
            {
                curves.Add(CreateQuarterEllipse(ao, bo));
                curves.Add(CreateQuarterEllipse(ai, bi));
                // 顶部极点壁厚封闭线
                curves.Add(new Line(new Point3d(0.0, bi, 0.0), new Point3d(0.0, bo, 0.0)));
                if (h1 > 1e-6)
                {
                    curves.Add(new Line(new Point3d(ao, -h1, 0.0), new Point3d(ao, 0.0, 0.0)));
                    curves.Add(new Line(new Point3d(ai, 0.0, 0.0), new Point3d(ai, -h1, 0.0)));
                    curves.Add(new Line(new Point3d(ai, -h1, 0.0), new Point3d(ao, -h1, 0.0)));
                }
                else
                {
                    curves.Add(new Line(new Point3d(ai, 0.0, 0.0), new Point3d(ao, 0.0, 0.0)));
                }

                using (var col = new DBObjectCollection())
                {
                    foreach (var c in curves) col.Add(c);
                    var regions = Region.CreateFromCurves(col);
                    if (regions.Count == 1 && regions[0] is Region reg)
                        return reg;
                    foreach (DBObject obj in regions) obj?.Dispose();
                    throw new InvalidOperationException("椭球封头子午线剖面必须生成单个闭合面域。");
                }
            }
            finally
            {
                foreach (var c in curves) c?.Dispose();
            }
        }

        internal static Solid3d Build(CreateEllipsoidalHeadOp op, double yaw = 0, Vector3d translation = default(Vector3d))
        {
            var node = op.Source;
            var s = node.EllipsoidalHead;
            var origin = node.Placement.Origin;
            var center = new Point3d(origin[0], origin[1], origin[2]);
            var axis = V(s.Axis);

            using (var region = MakeProfileRegion(op))
            {
                var solid = new Solid3d();
                try
                {
                    solid.SetDatabaseDefaults();
                    solid.CreateRevolvedSolid(region, Point3d.Origin, Vector3d.YAxis, Math.PI * 2.0, 0.0, new RevolveOptions());
                    var x = axis.GetPerpendicularVector().GetNormal();
                    // 局部 Y 轴对齐到封头轴向 axis
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                        Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        center, x, axis, x.CrossProduct(axis)));

                    using (var clone = (Solid3d)solid.Clone())
                    {
                        var extras = clone.SeparateBody();
                        try
                        {
                            if (extras != null && extras.Length > 0)
                                throw new InvalidOperationException("椭球封头实体必须为单个连通实体。");
                        }
                        finally
                        {
                            if (extras != null) foreach (var obj in extras) obj?.Dispose();
                        }
                    }

                    double volume = solid.MassProperties.Volume;
                    var box = solid.GeometricExtents;
                    var actual = new[]
                    {
                        new[] { box.MinPoint.X, box.MinPoint.Y, box.MinPoint.Z },
                        new[] { box.MaxPoint.X, box.MaxPoint.Y, box.MaxPoint.Z }
                    };
                    if (double.IsNaN(volume) || double.IsInfinity(volume) ||
                        Math.Abs(volume - op.VolumeMm3) > Math.Max(0.05, op.VolumeMm3 * 1e-5) ||
                        Enumerable.Range(0, 2).Any(i => Enumerable.Range(0, 3).Any(j => Math.Abs(actual[i][j] - op.Bounds[i][j]) > 0.05)))
                    {
                        throw new InvalidOperationException("椭球封头原生实体体积或包围盒与解析值不一致。");
                    }

                    if (Math.Abs(yaw) > 1e-12)
                        solid.TransformBy(Matrix3d.Rotation(yaw, Vector3d.ZAxis, Point3d.Origin));
                    if (translation.Length > 1e-12)
                        solid.TransformBy(Matrix3d.Displacement(translation));
                    return solid;
                }
                catch
                {
                    solid.Dispose();
                    throw;
                }
            }
        }

        private static List<double> Rotate(List<double> a, double theta)
        {
            double c = Math.Cos(theta), sn = Math.Sin(theta);
            return new List<double> { a[0] * c - a[1] * sn, a[0] * sn + a[1] * c, a[2] };
        }

        internal static DslStructureSpec WorldSpec(CreateEllipsoidalHeadOp op, double yaw, Vector3d translation)
        {
            var source = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if (yaw != 0 || translation.Length != 0)
            {
                source.Placement.Origin = Rotate(source.Placement.Origin, yaw);
                source.Placement.Origin[0] += translation.X;
                source.Placement.Origin[1] += translation.Y;
                source.Placement.Origin[2] += translation.Z;
                source.EllipsoidalHead.Axis = Rotate(source.EllipsoidalHead.Axis, yaw);
            }
            return source;
        }

        internal static void Persist(Transaction tr, Solid3d solid, CreateEllipsoidalHeadOp op, double yaw, Vector3d translation)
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
            DslEllipsoidalHead.Plan(source);
            return true;
        }
    }
}
