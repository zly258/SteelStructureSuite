// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>多圈变壁厚立式储罐罐壁单圈解析参数。</summary>
    public sealed class TankShellCoursePlan
    {
        public int Index { get; set; }
        public double ZBottomMm { get; set; }
        public double ZTopMm { get; set; }
        public double HeightMm { get; set; }
        public double ThicknessMm { get; set; }
        public double InnerRadiusMm { get; set; }
        public double OuterRadiusMm { get; set; }
        public double VolumeMm3 { get; set; }
    }

    /// <summary>多圈变壁厚立式储罐罐壁无头建模 IR 指令（GB 50341 分圈变厚）。</summary>
    public sealed class CreateTankShellOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public string SourceNodeId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateTankShell;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source { get; set; }
        public string DiameterReference { get; set; }
        public double TotalHeightMm { get; set; }
        public double MaxOuterRadiusMm { get; set; }
        public double MinInnerRadiusMm { get; set; }
        public List<TankShellCoursePlan> Courses { get; } = new List<TankShellCoursePlan>();
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
    }

    /// <summary>
    /// 多圈变壁厚立式储罐罐壁原语规划与校验（参考 GB 50341 储罐壁板自下而上分圈减薄）。
    /// 支持内径对齐（inner，内壁齐平）或外径对齐（outer，外壁齐平），各圈连续无缝连接为单个实体。
    /// </summary>
    public static class DslTankShell
    {
        public const string Type = "TankShell";
        private static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Vec(IList<double> v, double limit) => v != null && v.Count == 3 && v.All(x => Fin(x) && Math.Abs(x) <= limit);

        public static CreateTankShellOp Plan(DslStructureSpec node)
        {
            var s = node?.TankShell;
            var p = node?.Placement;
            if (s == null || node.StructureType != Type || p == null || p.Mode != "world" || p.RotationDeg.GetValueOrDefault() != 0 ||
                !Vec(p.Origin, 1e8) || string.IsNullOrWhiteSpace(node.Material) || string.IsNullOrWhiteSpace(s.Role) ||
                node.Geometry != null || node.Options != null || node.Sections != null || node.ProfileExtrusion != null ||
                node.ProfileRevolution != null || node.SphericalCap != null || node.EllipsoidalHead != null ||
                node.SphericalJoint != null || node.WeldedGratingPanel != null || node.CircularTubePath != null ||
                node.ClippedSteelStock != null || node.TankSpiralStair != null || node.TankRoofPlatform != null ||
                node.SaddleSupport != null || node.Engineering != null || node.DecomposeToMembers == true)
            {
                throw new ArgumentException("TankShell 仅支持显式世界坐标几何定义，且须指定材质与角色。");
            }

            double d = s.DiameterMm;
            if (!Fin(d) || d < 500.0 || d > 120000.0)
                throw new DslFieldException("tankShell.diameterMm", "TankShell 罐径须在 500~120000 mm 范围内。");

            string dRef = string.IsNullOrWhiteSpace(s.DiameterReference) ? "inner" : s.DiameterReference.Trim();
            if (!string.Equals(dRef, "inner", StringComparison.Ordinal) &&
                !string.Equals(dRef, "outer", StringComparison.Ordinal))
            {
                throw new DslFieldException("tankShell.diameterReference", "TankShell diameterReference 仅允许 inner 或 outer。");
            }

            var thicknesses = s.CourseThicknessesMm;
            if (thicknesses == null || thicknesses.Count < 2 || thicknesses.Count > 32)
                throw new DslFieldException("tankShell.courseThicknessesMm", "TankShell 分圈数量须满足 2 <= count <= 32。");

            double baseR = d * 0.5;
            for (int i = 0; i < thicknesses.Count; i++)
            {
                double t = thicknesses[i];
                if (!Fin(t) || t < 3.0 || t > 120.0)
                    throw new DslFieldException($"tankShell.courseThicknessesMm[{i}]", "TankShell 单圈壁厚须在 3~120 mm 范围内。");
                if (t >= baseR - 1.0)
                    throw new DslFieldException($"tankShell.courseThicknessesMm[{i}]", "TankShell 壁厚必须严格小于罐体半径（保留 >= 1mm 净半径）。");
                if (i > 0 && t > thicknesses[i - 1] + 1e-9)
                    throw new DslFieldException($"tankShell.courseThicknessesMm[{i}]", "TankShell 壁厚自下而上必须单调不增（GB 50341 分圈减薄原则）。");
            }

            List<double> heights;
            double totalHeight;
            if (s.CourseHeightsMm != null && s.CourseHeightsMm.Count > 0)
            {
                if (s.CourseHeightsMm.Count != thicknesses.Count)
                    throw new DslFieldException("tankShell.courseHeightsMm", "TankShell courseHeightsMm 长度必须与 courseThicknessesMm 一致。");
                heights = new List<double>(s.CourseHeightsMm.Count);
                for (int i = 0; i < s.CourseHeightsMm.Count; i++)
                {
                    double h = s.CourseHeightsMm[i];
                    if (!Fin(h) || h < 300.0 || h > 4000.0)
                        throw new DslFieldException($"tankShell.courseHeightsMm[{i}]", "TankShell 单圈高度须在 300~4000 mm 范围内。");
                    heights.Add(h);
                }
                totalHeight = heights.Sum();
                if (s.TotalHeightMm.HasValue)
                {
                    if (!Fin(s.TotalHeightMm.Value) || Math.Abs(s.TotalHeightMm.Value - totalHeight) > 1.0)
                        throw new DslFieldException("tankShell.totalHeightMm", "TankShell totalHeightMm 与各圈高度之和不一致（允许容差 1mm）。");
                }
            }
            else if (s.TotalHeightMm.HasValue)
            {
                totalHeight = s.TotalHeightMm.Value;
                if (!Fin(totalHeight) || totalHeight < 600.0 || totalHeight > 50000.0)
                    throw new DslFieldException("tankShell.totalHeightMm", "TankShell 总高度须在 600~50000 mm 范围内。");
                double each = totalHeight / thicknesses.Count;
                if (each < 300.0 || each > 4000.0)
                    throw new DslFieldException("tankShell.totalHeightMm", "TankShell 等分后单圈高度超出 300~4000 mm 范围。");
                heights = Enumerable.Repeat(each, thicknesses.Count).ToList();
            }
            else
            {
                throw new DslFieldException("tankShell.totalHeightMm", "TankShell 必须指定 totalHeightMm 或 courseHeightsMm。");
            }

            if (totalHeight < 600.0 || totalHeight > 50000.0)
                throw new DslFieldException("tankShell.totalHeightMm", "TankShell 总高度须在 600~50000 mm 范围内。");

            var op = new CreateTankShellOp
            {
                OpId = "OP-TANK-SHELL-" + node.Id,
                SourceNodeId = node.Id,
                Source = node,
                DiameterReference = dRef,
                TotalHeightMm = totalHeight
            };

            double zCur = 0.0;
            double totalVol = 0.0;
            double maxRo = 0.0;
            double minRi = double.MaxValue;
            for (int i = 0; i < thicknesses.Count; i++)
            {
                double t = thicknesses[i];
                double h = heights[i];
                double ri = dRef == "inner" ? baseR : baseR - t;
                double ro = dRef == "inner" ? baseR + t : baseR;
                if (ri < 1.0)
                    throw new DslFieldException($"tankShell.courseThicknessesMm[{i}]", "TankShell 内半径过小。");
                double v = Math.PI * (ro * ro - ri * ri) * h;
                totalVol += v;
                if (ro > maxRo) maxRo = ro;
                if (ri < minRi) minRi = ri;
                op.Courses.Add(new TankShellCoursePlan
                {
                    Index = i,
                    ZBottomMm = zCur,
                    ZTopMm = zCur + h,
                    HeightMm = h,
                    ThicknessMm = t,
                    InnerRadiusMm = ri,
                    OuterRadiusMm = ro,
                    VolumeMm3 = v
                });
                zCur += h;
            }

            op.MaxOuterRadiusMm = maxRo;
            op.MinInnerRadiusMm = minRi;
            op.VolumeMm3 = totalVol;
            op.Bounds = new[]
            {
                new[] { p.Origin[0] - maxRo, p.Origin[1] - maxRo, p.Origin[2] },
                new[] { p.Origin[0] + maxRo, p.Origin[1] + maxRo, p.Origin[2] + totalHeight }
            };
            return op;
        }
    }
}
