using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Commands;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>轴网快速建模的统一选项（立柱 / 横梁 / 平台钢板共用）。</summary>
    public sealed class AxisGridSteelOptions
    {
        public string Section { get; set; } = "HW200x200x8x12";
        public string Material { get; set; } = "Q355B";
        public double BaseZ { get; set; }
        public double TopZ { get; set; }
        public double Thickness { get; set; } = 12.0;
        public bool SplitByLevel { get; set; } = true;
        public bool AutoGroup { get; set; } = true;
    }

    /// <summary>
    /// 按结构轴网批量生成参数化型钢：交点立柱、沿轴线横梁，以及由所选立柱包络生成平台钢板。
    /// 复用既有 <see cref="SteelStructureBuilder"/> 参数化构件生成管线。
    /// </summary>
    public static class AxisGridSteelService
    {
        public static double[] BuildCoordinates(double origin, IList<double> spacings)
        {
            if (spacings == null || spacings.Count == 0) return new[] { origin };
            var coords = new double[spacings.Count + 1];
            coords[0] = origin;
            for (int i = 0; i < spacings.Count; i++) coords[i + 1] = coords[i] + spacings[i];
            return coords;
        }

        public static List<double> ResolveLevels(AxisGridParams grid, AxisGridSteelOptions options)
        {
            if (grid.Mode == AxisGridMode.ThreeDimensional && grid.Levels != null && grid.Levels.Count > 0)
                return grid.Levels.Distinct().OrderBy(v => v).ToList();
            return new List<double> { options.BaseZ };
        }

        private static double ZAt(AxisGridParams grid, double x, double y, double level)
        {
            double t = grid.SlopeDirection == AxisGridSlopeDirection.AlongX
                ? x - grid.OriginX
                : y - grid.OriginY;
            return grid.OriginZ + grid.SlopeRatio * t + level;
        }

        public static int GenerateColumns(Database db, AxisGridParams grid, AxisGridSteelOptions options)
        {
            if (db == null || grid == null || options == null) return 0;
            double[] xs = BuildCoordinates(grid.OriginX, grid.XSpacings);
            double[] ys = BuildCoordinates(grid.OriginY, grid.YSpacings);
            List<double> levels = ResolveLevels(grid, options);
            string groupId = options.AutoGroup ? Guid.NewGuid().ToString("N") : string.Empty;
            string groupName = options.AutoGroup ? AssemblyGroupService.SuggestNextGroupName(db) : string.Empty;

            int created = 0;
            foreach (double x in xs)
            {
                foreach (double y in ys)
                {
                    if (grid.Mode == AxisGridMode.ThreeDimensional && options.SplitByLevel && levels.Count >= 2)
                    {
                        for (int i = 0; i < levels.Count - 1; i++)
                        {
                            double z0 = ZAt(grid, x, y, levels[i]);
                            double z1 = ZAt(grid, x, y, levels[i + 1]);
                            created += AppendColumn(db, new Point3d(x, y, z0), z1 - z0, options, groupId, groupName);
                        }
                    }
                    else
                    {
                        double z0 = grid.Mode == AxisGridMode.ThreeDimensional && levels.Count > 0
                            ? ZAt(grid, x, y, levels[0])
                            : ZAt(grid, x, y, options.BaseZ);
                        double zTop = options.TopZ > 1e-6
                            ? ZAt(grid, x, y, options.TopZ)
                            : ZAt(grid, x, y, levels.Count > 0 ? levels[levels.Count - 1] : options.BaseZ + 3600.0);
                        double height = zTop - z0;
                        if (height <= 1.0)
                        {
                            double fallbackTop = options.TopZ > 1e-6 ? zTop : z0 + 3600.0;
                            height = fallbackTop - z0;
                        }
                        created += AppendColumn(db, new Point3d(x, y, z0), height, options, groupId, groupName);
                    }
                }
            }
            return created;
        }

        private static int AppendColumn(
            Database db, Point3d origin, double height,
            AxisGridSteelOptions options, string groupId, string groupName)
        {
            if (height <= 1.0) return 0;
            SteelStructureParams p = ModelingCommands.CreateDefaultParamsForType(
                ParametricStructureType.SteelColumn);
            p.Tag = ModelingCommands.GetNextAutoTag(ParametricStructureType.SteelColumn);
            p.Origin = origin;
            p.Height = Math.Round(height, 1);
            p.ColumnSection = options.Section;
            p.BeamSection = options.Section;
            p.Material = options.Material;
            p.LockBaseElevation = true;
            if (options.AutoGroup)
            {
                p.AssemblyGroupId = groupId;
                p.AssemblyGroupName = groupName;
            }
            return SteelStructureBuilder.AppendToCurrentDatabase(db, p) == ObjectId.Null ? 0 : 1;
        }

        public static int GenerateBeams(Database db, AxisGridParams grid, AxisGridSteelOptions options)
        {
            if (db == null || grid == null || options == null) return 0;
            double[] xs = BuildCoordinates(grid.OriginX, grid.XSpacings);
            double[] ys = BuildCoordinates(grid.OriginY, grid.YSpacings);
            List<double> levels = ResolveLevels(grid, options);
            string groupId = options.AutoGroup ? Guid.NewGuid().ToString("N") : string.Empty;
            string groupName = options.AutoGroup ? AssemblyGroupService.SuggestNextGroupName(db) : string.Empty;

            int created = 0;
            foreach (double level in levels)
            {
                for (int i = 0; i < xs.Length - 1; i++)
                {
                    foreach (double y in ys)
                    {
                        created += AppendBeam(db,
                            new Point3d(xs[i], y, ZAt(grid, xs[i], y, level)),
                            new Point3d(xs[i + 1], y, ZAt(grid, xs[i + 1], y, level)),
                            options, groupId, groupName);
                    }
                }

                for (int j = 0; j < ys.Length - 1; j++)
                {
                    foreach (double x in xs)
                    {
                        created += AppendBeam(db,
                            new Point3d(x, ys[j], ZAt(grid, x, ys[j], level)),
                            new Point3d(x, ys[j + 1], ZAt(grid, x, ys[j + 1], level)),
                            options, groupId, groupName);
                    }
                }
            }
            return created;
        }

        private static int AppendBeam(
            Database db, Point3d a, Point3d b,
            AxisGridSteelOptions options, string groupId, string groupName)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double dz = b.Z - a.Z;
            double horiz = Math.Sqrt(dx * dx + dy * dy);
            if (horiz < 10.0) return 0;

            SteelStructureParams p = ModelingCommands.CreateDefaultParamsForType(
                ParametricStructureType.LinearSteelMember);
            p.Tag = ModelingCommands.GetNextAutoTag(ParametricStructureType.LinearSteelMember);
            p.Origin = a;
            p.Span = Math.Round(horiz, 1);
            p.RotationRad = Math.Atan2(dy, dx);
            p.EndPointOffsetZ = Math.Round(dz, 1);
            p.ColumnSection = options.Section;
            p.BeamSection = options.Section;
            p.Material = options.Material;
            if (options.AutoGroup)
            {
                p.AssemblyGroupId = groupId;
                p.AssemblyGroupName = groupName;
            }
            return SteelStructureBuilder.AppendToCurrentDatabase(db, p) == ObjectId.Null ? 0 : 1;
        }

        /// <summary>按所选立柱的平面包络与最高柱顶生成一整块水平平台钢板。</summary>
        public static int GeneratePlatform(Database db, IList<SteelStructureParams> columns, AxisGridSteelOptions options)
        {
            if (db == null || columns == null || columns.Count < 1) return 0;

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;
            double topZ = double.MinValue;
            foreach (SteelStructureParams c in columns)
            {
                if (c == null) continue;
                minX = Math.Min(minX, c.Origin.X);
                minY = Math.Min(minY, c.Origin.Y);
                maxX = Math.Max(maxX, c.Origin.X);
                maxY = Math.Max(maxY, c.Origin.Y);
                double top = c.Origin.Z + Math.Max(c.Height, 0.0);
                if (top > topZ) topZ = top;
            }

            if (minX == double.MaxValue || maxX - minX < 1.0 || maxY - minY < 1.0) return 0;

            SteelStructureParams plate = ModelingCommands.CreateDefaultParamsForType(
                ParametricStructureType.SteelPlate);
            plate.Tag = ModelingCommands.GetNextAutoTag(ParametricStructureType.SteelPlate);
            plate.Origin = new Point3d(minX, minY, topZ);
            plate.Span = Math.Round(maxX - minX, 1);
            plate.Length = Math.Round(maxY - minY, 1);
            plate.PlateShapeMode = SteelPlateShapeMode.Rectangle;
            plate.PlateOrientation = SteelPlateOrientation.Horizontal;
            plate.PlateSurfaceType = SteelPlateSurfaceType.Plain;
            plate.PlateThickness = options.Thickness;
            plate.Material = options.Material;

            return SteelStructureBuilder.AppendToCurrentDatabase(db, plate) == ObjectId.Null ? 0 : 1;
        }
    }
}
