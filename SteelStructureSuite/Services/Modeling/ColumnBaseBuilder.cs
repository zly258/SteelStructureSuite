using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 单根型钢柱脚/垫板基础构建器。
    /// 独立于框架柱脚逻辑，既服务 SteelColumn，也服务落地/斜向 LinearSteelMember。
    /// </summary>
    public static class ColumnBaseBuilder
    {
        public static double GetEffectivePlateThickness(SteelStructureParams p)
        {
            if (p == null || p.BaseType == ColumnBaseType.None) return 0.0;
            return Math.Max(10.0, p.BasePlateThickness);
        }

        public static double GetEffectiveMargin(SteelStructureParams p)
        {
            if (p == null) return 120.0;
            return Math.Max(40.0, p.BasePlateMargin);
        }

        public static void AddColumnBase(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d basePt,
            SectionProfile colProf,
            SteelStructureParams p)
        {
            if (parts == null || colProf == null || p == null || p.BaseType == ColumnBaseType.None)
                return;

            double th = GetEffectivePlateThickness(p);
            double margin = GetEffectiveMargin(p);
            double sizeX = Math.Max(colProf.H + margin * 2.0, 200.0);
            double sizeY = Math.Max(colProf.B + margin * 2.0, 200.0);

            if (p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                AddConcretePedestal(parts, basePt, p, sizeX, sizeY);
            }

            SteelStructureBuilder.AddBasePlate(parts, GetPlateRole(p.BaseType), basePt, sizeX, sizeY, th);
            Point3d plateTop = basePt + new Vector3d(0, 0, th);

            switch (p.BaseType)
            {
                case ColumnBaseType.SimplePadPlate:
                    break;

                case ColumnBaseType.HingedBasePlate:
                    AddAnchorBolts(parts, basePt, sizeX, sizeY, th, p, 4);
                    break;

                case ColumnBaseType.RigidStiffenedBase:
                case ColumnBaseType.ConcretePedestalBase:
                    AddStiffenerRibs(parts, plateTop, colProf, p, margin, sizeY);
                    AddAnchorBolts(parts, basePt, sizeX, sizeY, th, p, 4);
                    break;

                case ColumnBaseType.ShoeBoxBase:
                    AddShoeBox(parts, plateTop, sizeX, sizeY, p);
                    AddAnchorBolts(parts, basePt, sizeX, sizeY, th, p, 4);
                    break;
            }
        }

        private static string GetPlateRole(ColumnBaseType type)
        {
            switch (type)
            {
                case ColumnBaseType.SimplePadPlate: return "柱脚垫板";
                case ColumnBaseType.ShoeBoxBase: return "靴座底板";
                case ColumnBaseType.ConcretePedestalBase: return "柱脚底板(混凝土墩顶)";
                default: return "柱脚底板";
            }
        }

        private static void AddConcretePedestal(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d basePt,
            SteelStructureParams p,
            double plateX,
            double plateY)
        {
            double w = Math.Max(p.PedestalLength, plateX);
            double d = Math.Max(p.PedestalWidth, plateY);
            double depth = Math.Max(100.0, p.PedestalDepth);

            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(w, d, depth);
            box.TransformBy(Matrix3d.Displacement(basePt + new Vector3d(0, 0, -depth * 0.5) - Point3d.Origin));

            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = box,
                RoleName = "混凝土基础墩",
                SectionName = $"C30 {w:0}x{d:0}x{depth:0}",
                Section = null,
                IsPlate = false,
                IsConcrete = true,
                StartPt = basePt + new Vector3d(0, 0, -depth),
                EndPt = basePt
            });
        }

        private static void AddStiffenerRibs(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d plateTop,
            SectionProfile colProf,
            SteelStructureParams p,
            double margin,
            double sizeY)
        {
            double ribH = Math.Min(
                Math.Max(p.BaseStiffenerHeight, 100.0),
                Math.Max(140.0, colProf.H * 1.1));
            double reach = Math.Max(50.0, Math.Min(margin * 0.85, 220.0));
            double ribT = 12.0;
            double topW = Math.Max(20.0, reach * 0.30);

            AddRibPair(parts, plateTop, colProf.H * 0.5, Vector3d.XAxis, Vector3d.YAxis, ribH, reach, topW, ribT);
            AddRibPair(parts, plateTop, colProf.B * 0.5, Vector3d.YAxis, Vector3d.XAxis, ribH, Math.Min(reach, Math.Max(50.0, (sizeY - colProf.B) * 0.4)), topW, ribT);
        }

        private static void AddRibPair(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d plateTop,
            double halfSection,
            Vector3d outwardAxis,
            Vector3d thicknessAxis,
            double ribH,
            double reach,
            double topW,
            double ribT)
        {
            foreach (double sign in new[] { -1.0, 1.0 })
            {
                Point3d origin = plateTop + outwardAxis * (sign * halfSection);
                var poly = new List<Point2d>
                {
                    new Point2d(0, 0),
                    new Point2d(sign * reach, 0),
                    new Point2d(sign * reach, 20.0),
                    new Point2d(sign * topW, ribH),
                    new Point2d(0, ribH)
                };
                Solid3d rib = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                    poly, ribT, origin, outwardAxis, Vector3d.ZAxis);
                if (rib == null) continue;

                // CreateExtrudedPolygonPlate 沿 outward × Z 方向挤出；再按需求对齐厚度轴。
                parts.Add(new SteelStructureBuilder.SolidMemberPart
                {
                    Solid = rib,
                    RoleName = "柱脚加劲肋",
                    SectionName = $"PL{ribT:0}x{reach:0}x{ribH:0}",
                    IsPlate = true,
                    StartPt = origin,
                    EndPt = origin + new Vector3d(0, 0, ribH)
                });
            }
        }

        private static void AddShoeBox(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d plateTop,
            double sizeX,
            double sizeY,
            SteelStructureParams p)
        {
            double shoeH = Math.Max(p.BaseStiffenerHeight, 180.0);
            double shoeT = 14.0;
            double shoeLen = Math.Max(sizeY * 0.9, 240.0);
            double halfX = Math.Max(120.0, sizeX * 0.5 - 30.0);

            foreach (double sign in new[] { -1.0, 1.0 })
            {
                AddBox(parts, "靴座侧板", $"PL{shoeT:0}x{shoeLen:0}x{shoeH:0}",
                    new Point3d(sign * halfX, 0, plateTop.Z + shoeH * 0.5),
                    shoeT, shoeLen, shoeH, true);
            }

            AddBox(parts, "靴座顶压板", $"PL14x{sizeX:0}x{sizeY:0}",
                new Point3d(0, 0, plateTop.Z + shoeH + 7.0),
                sizeX, sizeY, 14.0, true);
        }

        private static void AddAnchorBolts(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d basePt,
            double sizeX,
            double sizeY,
            double plateT,
            SteelStructureParams p,
            int minimumCount)
        {
            int count = Math.Max(minimumCount, p.AnchorBoltCount);
            count = Math.Min(count, 12);
            double dia = Math.Max(12.0, p.AnchorBoltDia);
            double insetX = Math.Max(45.0, sizeX * 0.5 - Math.Min(70.0, sizeX * 0.15));
            double insetY = Math.Max(45.0, sizeY * 0.5 - Math.Min(70.0, sizeY * 0.15));
            double shaftLen = Math.Max(260.0, plateT + 220.0);
            double topZ = basePt.Z + plateT + 90.0;
            double bottomZ = topZ - shaftLen;

            foreach (Point2d xy in BoltLayout(count, insetX, insetY))
            {
                AddBolt(parts, new Point3d(basePt.X + xy.X, basePt.Y + xy.Y, bottomZ), shaftLen, dia);
            }
        }

        private static IEnumerable<Point2d> BoltLayout(int count, double ix, double iy)
        {
            var pts = new List<Point2d>
            {
                new Point2d(-ix, -iy),
                new Point2d(ix, -iy),
                new Point2d(ix, iy),
                new Point2d(-ix, iy)
            };

            if (count >= 6)
            {
                pts.Add(new Point2d(0, -iy));
                pts.Add(new Point2d(0, iy));
            }
            if (count >= 8)
            {
                pts.Add(new Point2d(-ix, 0));
                pts.Add(new Point2d(ix, 0));
            }
            if (count >= 10)
            {
                pts.Add(new Point2d(-ix * 0.5, -iy));
                pts.Add(new Point2d(ix * 0.5, -iy));
            }

            int take = Math.Min(count, pts.Count);
            for (int i = 0; i < take; i++) yield return pts[i];
        }

        private static void AddBolt(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d bottomCenter,
            double length,
            double dia)
        {
            double r = dia * 0.5;
            Solid3d shaft = new Solid3d();
            shaft.SetDatabaseDefaults();
            shaft.CreateFrustum(length, r, r, r);
            shaft.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, length * 0.5)));
            shaft.TransformBy(Matrix3d.Displacement(bottomCenter - Point3d.Origin));

            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = shaft,
                RoleName = "地脚螺栓",
                SectionName = $"M{dia:0}x{length:0}",
                IsPlate = false,
                StartPt = bottomCenter,
                EndPt = bottomCenter + new Vector3d(0, 0, length)
            });

            AddBox(parts, "螺母垫片", $"PL{dia * 3:0}x{dia * 3:0}x{dia * 0.6:0}",
                new Point3d(bottomCenter.X, bottomCenter.Y, bottomCenter.Z + length - dia * 0.3),
                dia * 3.0, dia * 3.0, Math.Max(8.0, dia * 0.8), true);
        }

        private static void AddBox(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            string role,
            string sectionName,
            Point3d center,
            double sx,
            double sy,
            double sz,
            bool isPlate)
        {
            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(Math.Max(sx, 4.0), Math.Max(sy, 4.0), Math.Max(sz, 4.0));
            box.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));

            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = box,
                RoleName = role,
                SectionName = sectionName,
                IsPlate = isPlate,
                StartPt = center + new Vector3d(0, 0, -sz * 0.5),
                EndPt = center + new Vector3d(0, 0, sz * 0.5)
            });
        }
    }
}
