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
    /// <summary>基于 AutoCAD 原生解析回转/布尔生成多圈变壁厚立式储罐罐壁实体（GB 50341）。</summary>
    internal static class DslTankShellCad
    {
        private const string Record = "SS_DSL_TANK_SHELL_V1";

        private static Solid3d MakeHollowCylinder(double ri, double ro, double zBottom, double height)
        {
            var outer = new Solid3d();
            var inner = new Solid3d();
            try
            {
                outer.SetDatabaseDefaults();
                outer.CreateFrustum(height, ro, ro, ro);
                inner.SetDatabaseDefaults();
                inner.CreateFrustum(height + 2.0, ri, ri, ri);
                outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                outer.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, zBottom + height * 0.5)));
                return outer;
            }
            catch
            {
                outer.Dispose();
                throw;
            }
            finally
            {
                inner.Dispose();
            }
        }

        internal static Solid3d Build(CreateTankShellOp op, double yaw = 0, Vector3d translation = default(Vector3d))
        {
            var origin = op.Source.Placement.Origin;
            Solid3d combined = null;
            try
            {
                foreach (var course in op.Courses)
                {
                    var ring = MakeHollowCylinder(course.InnerRadiusMm, course.OuterRadiusMm, course.ZBottomMm, course.HeightMm);
                    if (combined == null)
                    {
                        combined = ring;
                    }
                    else
                    {
                        try { combined.BooleanOperation(BooleanOperationType.BoolUnite, ring); }
                        finally { ring.Dispose(); }
                    }
                }
                if (combined == null)
                    throw new InvalidOperationException("TankShell 未生成任何罐壁实体。");

                combined.TransformBy(Matrix3d.Displacement(new Vector3d(origin[0], origin[1], origin[2])));

                using (var clone = (Solid3d)combined.Clone())
                {
                    var extras = clone.SeparateBody();
                    try
                    {
                        if (extras != null && extras.Length > 0)
                            throw new InvalidOperationException("TankShell 罐壁必须为单个连通实体。");
                    }
                    finally
                    {
                        if (extras != null) foreach (var obj in extras) obj?.Dispose();
                    }
                }

                double volume = combined.MassProperties.Volume;
                var box = combined.GeometricExtents;
                var actual = new[]
                {
                    new[] { box.MinPoint.X, box.MinPoint.Y, box.MinPoint.Z },
                    new[] { box.MaxPoint.X, box.MaxPoint.Y, box.MaxPoint.Z }
                };
                if (double.IsNaN(volume) || double.IsInfinity(volume) ||
                    Math.Abs(volume - op.VolumeMm3) > Math.Max(1.0, op.VolumeMm3 * 1e-4) ||
                    Enumerable.Range(0, 2).Any(i => Enumerable.Range(0, 3).Any(j => Math.Abs(actual[i][j] - op.Bounds[i][j]) > 0.5)))
                {
                    throw new InvalidOperationException("TankShell 原生实体体积或包围盒与解析值不一致。");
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

        internal static DslStructureSpec WorldSpec(CreateTankShellOp op, double yaw, Vector3d translation)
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

        internal static void Persist(Transaction tr, Solid3d solid, CreateTankShellOp op, double yaw, Vector3d translation)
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
            DslTankShell.Plan(source);
            return true;
        }
    }
}
