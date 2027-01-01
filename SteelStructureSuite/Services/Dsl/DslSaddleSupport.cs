// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>JB/T 4712 弧顶鞍座锚栓孔坐标定义（底板局部 XY 平面）。</summary>
    public sealed class SaddleAnchorHolePlan
    {
        public double XMm { get; set; }
        public double YMm { get; set; }
        public double DiameterMm { get; set; }
    }

    /// <summary>JB/T 4712 标准弧顶鞍座无头建模 IR 指令。</summary>
    public sealed class CreateSaddleSupportOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public string SourceNodeId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateSaddleSupport;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source { get; set; }
        public double VesselRadiusMm { get; set; }
        public double WrapAngleRad { get; set; }
        public double CenterHeightMm { get; set; }
        public double SaddleWidthMm { get; set; }
        public double WebThicknessMm { get; set; }
        public double WearPlateThicknessMm { get; set; }
        public double BasePlateLengthMm { get; set; }
        public double BasePlateWidthMm { get; set; }
        public double BasePlateThicknessMm { get; set; }
        public int RibCount { get; set; }
        public double RibThicknessMm { get; set; }
        public double AnchorBoltDiameterMm { get; set; }
        public List<double> RibYPositionsMm { get; } = new List<double>();
        public List<SaddleAnchorHolePlan> AnchorHoles { get; } = new List<SaddleAnchorHolePlan>();
        public double AnchorHolesVolumeMm3 { get; set; }
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
    }

    /// <summary>
    /// JB/T 4712.1 标准弧顶鞍座原语规划与校验（真实圆柱弧顶垫板 + 弧顶腹板 + 竖向加劲肋 + 带真实布尔通孔底板）。
    /// 坐标系约定：容器轴线沿局部 X 轴，鞍座跨向沿局部 Y 轴，竖向沿局部 Z 轴；底板底面位于 z = origin.Z，容器中心位于 z = origin.Z + centerHeightMm。
    /// </summary>
    public static class DslSaddleSupport
    {
        public const string Type = "SaddleSupport";
        private static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Vec(IList<double> v, double limit) => v != null && v.Count == 3 && v.All(x => Fin(x) && Math.Abs(x) <= limit);

        public static CreateSaddleSupportOp Plan(DslStructureSpec node)
        {
            var s = node?.SaddleSupport;
            var p = node?.Placement;
            if (s == null || node.StructureType != Type || p == null || p.Mode != "world" || p.RotationDeg.GetValueOrDefault() != 0 ||
                !Vec(p.Origin, 1e8) || string.IsNullOrWhiteSpace(node.Material) || string.IsNullOrWhiteSpace(s.Role) ||
                node.Geometry != null || node.Options != null || node.Sections != null || node.ProfileExtrusion != null ||
                node.ProfileRevolution != null || node.SphericalCap != null || node.EllipsoidalHead != null ||
                node.SphericalJoint != null || node.WeldedGratingPanel != null || node.CircularTubePath != null ||
                node.ClippedSteelStock != null || node.TankShell != null || node.TankSpiralStair != null ||
                node.TankRoofPlatform != null || node.Engineering != null || node.DecomposeToMembers == true)
            {
                throw new ArgumentException("SaddleSupport 仅支持显式世界坐标几何定义，且须指定材质与角色。");
            }

            double dVessel = s.VesselOuterDiameterMm;
            double wrapDeg = s.WrapAngleDeg ?? 120.0;
            double centerH = s.CenterHeightMm;
            double saddleW = s.SaddleWidthMm;
            double webT = s.WebThicknessMm ?? 12.0;
            double wearT = s.WearPlateThicknessMm ?? 12.0;
            double baseT = s.BasePlateThicknessMm ?? 20.0;
            int ribCount = s.RibCount ?? 4;
            double ribT = s.RibThicknessMm ?? 10.0;
            double boltD = s.AnchorBoltDiameterMm ?? 24.0;
            int boltCount = s.AnchorBoltCount ?? 4;
            double edgeDist = s.AnchorBoltEdgeDistanceMm ?? 60.0;

            if (!Fin(dVessel) || dVessel < 400.0 || dVessel > 12000.0)
                throw new DslFieldException("saddleSupport.vesselOuterDiameterMm", "SaddleSupport 容器外径须在 400~12000 mm 范围内。");
            if (!Fin(wrapDeg) || wrapDeg < 120.0 || wrapDeg > 150.0)
                throw new DslFieldException("saddleSupport.wrapAngleDeg", "SaddleSupport 包角须满足 JB/T 4712 范围 120~150°。");
            double rv = dVessel * 0.5;
            double rOuterArc = rv + wearT;
            if (!Fin(wearT) || wearT < 6.0 || wearT > 40.0)
                throw new DslFieldException("saddleSupport.wearPlateThicknessMm", "SaddleSupport 弧形垫板厚度须在 6~40 mm 范围内。");
            if (!Fin(baseT) || baseT < 10.0 || baseT > 60.0)
                throw new DslFieldException("saddleSupport.basePlateThicknessMm", "SaddleSupport 底板厚度须在 10~60 mm 范围内。");
            if (!Fin(centerH) || centerH < rOuterArc + baseT + 50.0 || centerH > 8000.0)
                throw new DslFieldException("saddleSupport.centerHeightMm", "SaddleSupport 中心高须大于容器外半径+垫板厚+底板厚+50mm 且 <= 8000mm。");
            if (!Fin(saddleW) || saddleW < 100.0 || saddleW > 1000.0)
                throw new DslFieldException("saddleSupport.saddleWidthMm", "SaddleSupport 鞍座宽度须在 100~1000 mm 范围内。");
            if (!Fin(webT) || webT < 6.0 || webT > 50.0 || webT >= saddleW - 20.0)
                throw new DslFieldException("saddleSupport.webThicknessMm", "SaddleSupport 腹板厚度须在 6~50 mm 且小于鞍座宽度。");

            double wrapRad = wrapDeg * Math.PI / 180.0;
            double halfChord = rOuterArc * Math.Sin(wrapRad * 0.5);
            double baseL = s.BasePlateLengthMm ?? Math.Round(halfChord * 2.0, 2);
            double baseW = s.BasePlateWidthMm ?? saddleW;

            if (!Fin(baseL) || baseL < halfChord * 1.6 || baseL > dVessel * 1.15)
                throw new DslFieldException("saddleSupport.basePlateLengthMm", "SaddleSupport 底板长度须与包角弦长匹配。");
            if (!Fin(baseW) || baseW < saddleW * 0.8 || baseW > 1200.0 || baseW <= webT + 40.0)
                throw new DslFieldException("saddleSupport.basePlateWidthMm", "SaddleSupport 底板宽度须大于腹板厚+40mm 且 <= 1200mm。");
            if (ribCount < 2 || ribCount > 16)
                throw new DslFieldException("saddleSupport.ribCount", "SaddleSupport 加劲肋数量须在 2~16 范围内。");
            if (!Fin(ribT) || ribT < 6.0 || ribT > 40.0)
                throw new DslFieldException("saddleSupport.ribThicknessMm", "SaddleSupport 加劲肋厚度须在 6~40 mm 范围内。");
            if (!Fin(boltD) || boltD < 14.0 || boltD > 64.0)
                throw new DslFieldException("saddleSupport.anchorBoltDiameterMm", "SaddleSupport 锚栓孔径须在 14~64 mm 范围内。");
            if (boltCount < 2 || boltCount > 16 || (boltCount % 2) != 0)
                throw new DslFieldException("saddleSupport.anchorBoltCount", "SaddleSupport 锚栓孔数须为 2~16 之间的偶数。");
            if (!Fin(edgeDist) || edgeDist < boltD * 0.6 + 5.0 || edgeDist > baseL * 0.35)
                throw new DslFieldException("saddleSupport.anchorBoltEdgeDistanceMm", "SaddleSupport 锚栓边距不满足最小净距要求。");

            double spacingY = s.AnchorBoltSpacingYmm ?? (baseL - 2.0 * edgeDist);
            if (!Fin(spacingY) || spacingY < boltD * 2.0 || spacingY > baseL - boltD - 10.0)
                throw new DslFieldException("saddleSupport.anchorBoltSpacingYmm", "SaddleSupport 锚栓纵向总跨距超出底板有效范围。");

            // 锚栓孔布置：沿 X 方向分布在腹板两侧对称两排（x = ±xHole），沿 Y 方向均匀分布 boltCount/2 列
            double ribWing = (baseW - webT) * 0.5;
            if (ribWing < boltD + 16.0)
                throw new DslFieldException("saddleSupport.basePlateWidthMm", "SaddleSupport 底板单侧翼宽不足以容纳锚栓通孔。");
            double xHole = webT * 0.5 + ribWing * 0.5;
            int colsPerSide = boltCount / 2;

            // 腹板宽度取 min(baseL, 2 * halfChord) 使顶部完全落于弧形垫板外弧下
            double webHalfY = Math.Min(baseL * 0.5, halfChord);
            // 加劲肋沿 Y 方向分布（首尾靠近腹板两端，其余等分）
            double ribSpanHalf = webHalfY - ribT * 0.5;
            var ribYs = new List<double>(ribCount);
            for (int i = 0; i < ribCount; i++)
            {
                double frac = ribCount == 1 ? 0.5 : (double)i / (ribCount - 1);
                ribYs.Add(-ribSpanHalf + 2.0 * ribSpanHalf * frac);
            }

            var holes = new List<SaddleAnchorHolePlan>(boltCount);
            for (int c = 0; c < colsPerSide; c++)
            {
                double yHole = colsPerSide == 1
                    ? 0.0
                    : -spacingY * 0.5 + spacingY * c / (colsPerSide - 1);
                if (Math.Abs(yHole) + boltD * 0.5 > baseL * 0.5 - 5.0)
                    throw new DslFieldException("saddleSupport.anchorBoltSpacingYmm", "SaddleSupport 锚栓孔超出底板边缘安全边距。");
                holes.Add(new SaddleAnchorHolePlan { XMm = xHole, YMm = yHole, DiameterMm = boltD });
                holes.Add(new SaddleAnchorHolePlan { XMm = -xHole, YMm = yHole, DiameterMm = boltD });
            }

            // 解析体积计算（零干涉各零件精确求和）
            // 1. 弧形垫板（圆柱壳圆环弧段）
            double volWear = 0.5 * (rOuterArc * rOuterArc - rv * rv) * wrapRad * saddleW;

            // 2. 弧顶腹板：y in [-webHalfY, +webHalfY]，底 z = baseT，顶 z = centerH - sqrt(rOuterArc^2 - y^2)
            // 精确积分 ∫_{-a}^{a} (centerH - baseT - sqrt(R^2 - y^2)) dy
            // = 2*a*(centerH - baseT) - [a*sqrt(R^2 - a^2) + R^2 * asin(a/R)]
            double a = webHalfY;
            double R = rOuterArc;
            double underArcIntegral = a * Math.Sqrt(Math.Max(0.0, R * R - a * a)) + R * R * Math.Asin(Math.Min(1.0, a / R));
            double webArea = 2.0 * a * (centerH - baseT) - underArcIntegral;
            double volWeb = webArea * webT;

            // 3. 加劲肋（每道肋在腹板两侧各 1 块矩形板，从 z = baseT 贴合至弧形垫板外弧下缘 zArc(y_k)）
            // 宽 = min(saddleW, baseW)/2 - webT/2，保证完全在弧形垫板宽度内且不与腹板重叠
            double ribOutX = Math.Min(saddleW, baseW) * 0.5;
            double ribDepthX = ribOutX - webT * 0.5;
            double volRibs = 0.0;
            foreach (double yk in ribYs)
            {
                // 取肋厚两边缘中较低一侧的弧高，确保肋顶完全贴合垫板下弧且不穿透垫板
                double yInner = Math.Max(0.0, Math.Abs(yk) - ribT * 0.5);
                double zTop = centerH - Math.Sqrt(Math.Max(0.0, R * R - yInner * yInner));
                double ribH = zTop - baseT;
                if (ribH <= 1.0)
                    throw new DslFieldException("saddleSupport.centerHeightMm", "SaddleSupport 加劲肋净高度不足。");
                volRibs += 2.0 * ribDepthX * ribT * ribH;
            }

            // 4. 带真实锚栓通孔的底板
            double holeVol = boltCount * Math.PI * (boltD * 0.5) * (boltD * 0.5) * baseT;
            double volBase = baseL * baseW * baseT - holeVol;
            double totalVol = volWear + volWeb + volRibs + volBase;

            double maxHalfX = Math.Max(saddleW, baseW) * 0.5;
            double maxHalfY = Math.Max(baseL * 0.5, halfChord);
            double topZ = centerH - rv * Math.Cos(wrapRad * 0.5);

            var op = new CreateSaddleSupportOp
            {
                OpId = "OP-SADDLE-SUPPORT-" + node.Id,
                SourceNodeId = node.Id,
                Source = node,
                VesselRadiusMm = rv,
                WrapAngleRad = wrapRad,
                CenterHeightMm = centerH,
                SaddleWidthMm = saddleW,
                WebThicknessMm = webT,
                WearPlateThicknessMm = wearT,
                BasePlateLengthMm = baseL,
                BasePlateWidthMm = baseW,
                BasePlateThicknessMm = baseT,
                RibCount = ribCount,
                RibThicknessMm = ribT,
                AnchorBoltDiameterMm = boltD,
                AnchorHolesVolumeMm3 = holeVol,
                VolumeMm3 = totalVol,
                Bounds = new[]
                {
                    new[] { p.Origin[0] - maxHalfX, p.Origin[1] - maxHalfY, p.Origin[2] },
                    new[] { p.Origin[0] + maxHalfX, p.Origin[1] + maxHalfY, p.Origin[2] + topZ }
                }
            };
            op.RibYPositionsMm.AddRange(ribYs);
            op.AnchorHoles.AddRange(holes);
            return op;
        }
    }
}
