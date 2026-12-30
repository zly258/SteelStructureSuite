// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>解析椭球封头无头建模 IR 指令。</summary>
    public sealed class CreateEllipsoidalHeadOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public string SourceNodeId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateEllipsoidalHead;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source { get; set; }
        public double OuterRadiusMm { get; set; }
        public double OuterRiseMm { get; set; }
        public double InnerRadiusMm { get; set; }
        public double InnerRiseMm { get; set; }
        public double StraightFlangeMm { get; set; }
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
    }

    /// <summary>解析椭球封头原语规划与校验（支持标准 2:1、碟形高比及可选直边段）。</summary>
    public static class DslEllipsoidalHead
    {
        public const string Type = "EllipsoidalHead";
        private static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Vec(IList<double> v, double limit) => v != null && v.Count == 3 && v.All(x => Fin(x) && Math.Abs(x) <= limit);

        public static CreateEllipsoidalHeadOp Plan(DslStructureSpec node)
        {
            var s = node?.EllipsoidalHead;
            var p = node?.Placement;
            if (s == null || node.StructureType != Type || p == null || p.Mode != "world" || p.RotationDeg.GetValueOrDefault() != 0 ||
                !Vec(p.Origin, 1e8) || string.IsNullOrWhiteSpace(node.Material) || string.IsNullOrWhiteSpace(s.Role) ||
                node.Geometry != null || node.Options != null || node.Sections != null || node.ProfileExtrusion != null ||
                node.ProfileRevolution != null || node.SphericalCap != null || node.SphericalJoint != null ||
                node.WeldedGratingPanel != null || node.CircularTubePath != null || node.ClippedSteelStock != null ||
                node.Engineering != null || node.DecomposeToMembers == true)
            {
                throw new ArgumentException("EllipsoidalHead 仅支持显式世界坐标几何定义，且须指定材质与角色。");
            }

            double d = s.OuterDiameterMm;
            double rise = s.RiseMm;
            double t = s.WallThicknessMm;
            double h1 = s.StraightFlangeMm;
            if (!Fin(d) || !Fin(rise) || !Fin(t) || !Fin(h1) ||
                d < 10.0 || d > 20000.0 || rise < 1.0 || rise > 10000.0 ||
                h1 < 0.0 || h1 > 5000.0)
            {
                throw new DslFieldException("ellipsoidalHead.outerDiameterMm", "EllipsoidalHead 参数超出合法范围。");
            }
            s.Axis = DslVectorMath.NormalizeUnit(s.Axis, "ellipsoidalHead.axis");

            double ao = d * 0.5;
            double bo = rise;
            double minSemi = Math.Min(ao, bo);
            if (t < 0.2 || t > minSemi - 0.2)
            {
                throw new ArgumentException("EllipsoidalHead 壁厚须满足 0.2 <= wallThicknessMm <= min(a, b) - 0.2。");
            }

            double ai = ao - t;
            double bi = bo - t;
            // 解析体积 = 半椭球壳体积 + 直边圆筒体积
            double volume = (2.0 / 3.0) * Math.PI * (ao * ao * bo - ai * ai * bi)
                            + Math.PI * (ao * ao - ai * ai) * h1;
            if (!Fin(volume) || volume <= 0.001)
            {
                throw new ArgumentException("EllipsoidalHead 解析体积无效。");
            }

            // 基于支持函数的精确 3D 包围盒
            double Support(double un)
            {
                double up = Math.Sqrt(Math.Max(0.0, 1.0 - un * un));
                double ellipSupport = un >= 0.0
                    ? Math.Sqrt(ao * ao * up * up + bo * bo * un * un)
                    : ao * up;
                double rimSupport = -h1 * un + ao * up;
                return Math.Max(ellipSupport, rimSupport);
            }

            var bounds = new[] { new double[3], new double[3] };
            for (int i = 0; i < 3; i++)
            {
                bounds[0][i] = p.Origin[i] - Support(-s.Axis[i]);
                bounds[1][i] = p.Origin[i] + Support(s.Axis[i]);
            }

            return new CreateEllipsoidalHeadOp
            {
                OpId = "OP-ELLIPSOIDAL-HEAD-" + node.Id,
                SourceNodeId = node.Id,
                Source = node,
                OuterRadiusMm = ao,
                OuterRiseMm = bo,
                InnerRadiusMm = ai,
                InnerRiseMm = bi,
                StraightFlangeMm = h1,
                VolumeMm3 = volume,
                Bounds = bounds
            };
        }
    }
}
