// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>罐顶扇形平台无头建模 IR 指令。</summary>
    public sealed class CreateTankRoofPlatformOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public string SourceNodeId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateTankRoofPlatform;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source { get; set; }
        public double ElevationMm { get; set; }
        public double InnerRadiusMm { get; set; }
        public double OuterRadiusMm { get; set; }
        public double StartAngleRad { get; set; }
        public double SweepAngleRad { get; set; }
        public bool IsFullRing { get; set; }
        public int RadialBeamCount { get; set; }
        public int SupportLegCount { get; set; }
        public int OuterPostCount { get; set; }
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
    }

    /// <summary>
    /// 罐顶扇形/扇环平台原语规划与校验（扇形铺板 + 径向/环向支撑梁 + 支柱 + 周边栏杆）。
    /// 标高约定：elevationMm 为平台铺板顶面相对节点 placement.origin[2]（罐顶基准）的标高。
    /// </summary>
    public static class DslTankRoofPlatform
    {
        public const string Type = "TankRoofPlatform";
        private static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Vec(IList<double> v, double limit) => v != null && v.Count == 3 && v.All(x => Fin(x) && Math.Abs(x) <= limit);

        public static CreateTankRoofPlatformOp Plan(DslStructureSpec node)
        {
            var s = node?.TankRoofPlatform;
            var p = node?.Placement;
            if (s == null || node.StructureType != Type || p == null || p.Mode != "world" || p.RotationDeg.GetValueOrDefault() != 0 ||
                !Vec(p.Origin, 1e8) || string.IsNullOrWhiteSpace(node.Material) || string.IsNullOrWhiteSpace(s.Role) ||
                node.Geometry != null || node.Options != null || node.Sections != null || node.ProfileExtrusion != null ||
                node.ProfileRevolution != null || node.SphericalCap != null || node.EllipsoidalHead != null ||
                node.SphericalJoint != null || node.WeldedGratingPanel != null || node.CircularTubePath != null ||
                node.ClippedSteelStock != null || node.TankShell != null || node.TankSpiralStair != null ||
                node.SaddleSupport != null || node.Engineering != null || node.DecomposeToMembers == true)
            {
                throw new ArgumentException("TankRoofPlatform 仅支持显式世界坐标几何定义，且须指定材质与角色。");
            }

            double tankD = s.TankDiameterMm;
            double elev = s.ElevationMm ?? 0.0;
            double rIn = s.InnerRadiusMm;
            double rOut = s.OuterRadiusMm;
            double startDeg = s.StartAngleDeg ?? 0.0;
            double sweepDeg = s.SweepAngleDeg;
            double deckT = s.DeckThicknessMm ?? 8.0;
            double radBeamH = s.RadialBeamHeightMm ?? 200.0;
            double radBeamW = s.RadialBeamWidthMm ?? 100.0;
            int radBeamCount = s.RadialBeamCount ?? 3;
            double ringBeamH = s.RingBeamHeightMm ?? 200.0;
            double ringBeamW = s.RingBeamWidthMm ?? 100.0;
            double supH = s.SupportHeightMm ?? 400.0;
            double supSize = s.SupportSizeMm ?? 100.0;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            double postSpace = s.PostSpacingMm ?? 1200.0;
            double railD = s.RailDiameterMm ?? 38.0;

            if (!Fin(tankD) || tankD < 2000.0 || tankD > 120000.0)
                throw new DslFieldException("tankRoofPlatform.tankDiameterMm", "TankRoofPlatform 罐径须在 2000~120000 mm 范围内。");
            if (!Fin(elev) || elev < -5000.0 || elev > 50000.0)
                throw new DslFieldException("tankRoofPlatform.elevationMm", "TankRoofPlatform 标高须在 -5000~50000 mm 范围内。");
            if (!Fin(rIn) || rIn < 200.0 || rIn > 59500.0)
                throw new DslFieldException("tankRoofPlatform.innerRadiusMm", "TankRoofPlatform 内半径须在 200~59500 mm 范围内。");
            if (!Fin(rOut) || rOut < 500.0 || rOut > 60000.0 || rOut - rIn < 400.0)
                throw new DslFieldException("tankRoofPlatform.outerRadiusMm", "TankRoofPlatform 外半径须满足 outerRadiusMm - innerRadiusMm >= 400 mm。");
            if (!Fin(startDeg) || startDeg < -360.0 || startDeg > 360.0)
                throw new DslFieldException("tankRoofPlatform.startAngleDeg", "TankRoofPlatform 起始角须在 -360~360 度范围内。");
            if (!Fin(sweepDeg) || sweepDeg < 15.0 || sweepDeg > 360.0)
                throw new DslFieldException("tankRoofPlatform.sweepAngleDeg", "TankRoofPlatform 扇形包角须在 15~360 度范围内。");
            if (!Fin(deckT) || deckT < 4.0 || deckT > 30.0)
                throw new DslFieldException("tankRoofPlatform.deckThicknessMm", "TankRoofPlatform 铺板厚度须在 4~30 mm 范围内。");
            if (!Fin(radBeamH) || radBeamH < 100.0 || radBeamH > 500.0)
                throw new DslFieldException("tankRoofPlatform.radialBeamHeightMm", "TankRoofPlatform 径向梁高度须在 100~500 mm 范围内。");
            if (!Fin(radBeamW) || radBeamW < 50.0 || radBeamW > 250.0)
                throw new DslFieldException("tankRoofPlatform.radialBeamWidthMm", "TankRoofPlatform 径向梁宽度须在 50~250 mm 范围内。");
            if (radBeamCount < 2 || radBeamCount > 36)
                throw new DslFieldException("tankRoofPlatform.radialBeamCount", "TankRoofPlatform 径向梁数量须在 2~36 范围内。");
            if (!Fin(ringBeamH) || ringBeamH < 100.0 || ringBeamH > 500.0)
                throw new DslFieldException("tankRoofPlatform.ringBeamHeightMm", "TankRoofPlatform 环向梁高度须在 100~500 mm 范围内。");
            if (!Fin(ringBeamW) || ringBeamW < 50.0 || ringBeamW > 250.0 || ringBeamW * 2.0 >= (rOut - rIn) - 100.0)
                throw new DslFieldException("tankRoofPlatform.ringBeamWidthMm", "TankRoofPlatform 环向梁宽度超出扇环径向净宽。");
            if (!Fin(supH) || supH < 0.0 || supH > 5000.0)
                throw new DslFieldException("tankRoofPlatform.supportHeightMm", "TankRoofPlatform 支柱高度须在 0~5000 mm 范围内。");
            if (!Fin(supSize) || supSize < 60.0 || supSize > 250.0 || supSize > ringBeamW + 1e-6)
                throw new DslFieldException("tankRoofPlatform.supportSizeMm", "TankRoofPlatform 支柱截面尺寸须在 60~250 mm 且不超过环向梁宽度。");
            if (!Fin(hrH) || hrH < 900.0 || hrH > 1300.0)
                throw new DslFieldException("tankRoofPlatform.handrailHeightMm", "TankRoofPlatform 栏杆高度须在 900~1300 mm 范围内。");
            if (!Fin(postSpace) || postSpace < 600.0 || postSpace > 2000.0)
                throw new DslFieldException("tankRoofPlatform.postSpacingMm", "TankRoofPlatform 栏杆立柱间距须在 600~2000 mm 范围内。");
            if (!Fin(railD) || railD < 25.0 || railD > 60.0)
                throw new DslFieldException("tankRoofPlatform.railDiameterMm", "TankRoofPlatform 栏杆管径须在 25~60 mm 范围内。");

            double startRad = startDeg * Math.PI / 180.0;
            double sweepRad = sweepDeg * Math.PI / 180.0;
            bool isFullRing = sweepDeg >= 359.999;

            // 解析体积汇总（零干涉贴面装配）
            // 1. 扇环铺板
            double deckArea = 0.5 * (rOut * rOut - rIn * rIn) * sweepRad;
            double volDeck = deckArea * deckT;

            // 2. 内外环向梁（位于铺板底面之下，零重叠）
            double rInRingOut = rIn + ringBeamW;
            double rOutRingIn = rOut - ringBeamW;
            double volInnerRing = 0.5 * (rInRingOut * rInRingOut - rIn * rIn) * sweepRad * ringBeamH;
            double volOuterRing = 0.5 * (rOut * rOut - rOutRingIn * rOutRingIn) * sweepRad * ringBeamH;

            // 3. 径向支撑梁（严格位于内外环向梁净距之间，贴面零重叠）
            double radClearSpan = rOutRingIn - rInRingOut;
            double volRadBeams = radBeamCount * radClearSpan * radBeamW * radBeamH;

            // 4. 竖向支柱（位于内外环向梁底面之下，每根径向梁两端各 1 根）
            int legCount = supH > 1e-6 ? radBeamCount * 2 : 0;
            double volLegs = legCount * supSize * supSize * supH;

            // 5. 外弧栏杆（立柱 + 顶杆 + 中杆）
            double rRail = rOut - railD * 0.5;
            double outerArcLen = rRail * sweepRad;
            int outerPostCount = Math.Max(2, (int)Math.Ceiling(outerArcLen / postSpace) + (isFullRing ? 0 : 1));
            double postH = hrH - railD;
            double volOuterPosts = outerPostCount * (railD * railD) * postH;
            // 顶杆与中杆（外弧顶杆位于立柱正上方，中杆位于立柱内侧贴面零重叠）
            double volOuterTopRail = 0.5 * (rOut * rOut - Math.Pow(rOut - railD, 2.0)) * sweepRad * railD;
            double volOuterMidRail = 0.5 * (Math.Pow(rOut - railD, 2.0) - Math.Pow(rOut - 2.0 * railD, 2.0)) * sweepRad * railD;

            // 6. 非整圆时的两侧径向端边栏杆
            double volSideRails = 0.0;
            if (!isFullRing)
            {
                double sideSpan = (rOut - railD) - rIn;
                int sideMidPosts = Math.Max(1, (int)Math.Ceiling(sideSpan / postSpace)); // 含内端立柱（不含外角共用立柱）
                volSideRails += 2.0 * sideMidPosts * (railD * railD) * postH;
                volSideRails += 2.0 * sideSpan * (railD * railD) * 2.0; // 顶杆 + 内侧贴面中杆
            }

            double totalVol = volDeck + volInnerRing + volOuterRing + volRadBeams + volLegs + volOuterPosts + volOuterTopRail + volOuterMidRail + volSideRails;

            // 包围盒
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            int samples = Math.Max(36, (int)Math.Ceiling(sweepDeg / 5.0));
            for (int i = 0; i <= samples; i++)
            {
                double th = startRad + sweepRad * i / samples;
                double c = Math.Cos(th), sn = Math.Sin(th);
                foreach (double r in new[] { rIn, rOut })
                {
                    double x = p.Origin[0] + r * c;
                    double y = p.Origin[1] + r * sn;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            double beamMaxH = Math.Max(ringBeamH, radBeamH);
            double minZ = p.Origin[2] + elev - deckT - (supH > 1e-6 ? ringBeamH + supH : beamMaxH);
            double maxZ = p.Origin[2] + elev + hrH;

            return new CreateTankRoofPlatformOp
            {
                OpId = "OP-TANK-ROOF-PLATFORM-" + node.Id,
                SourceNodeId = node.Id,
                Source = node,
                ElevationMm = elev,
                InnerRadiusMm = rIn,
                OuterRadiusMm = rOut,
                StartAngleRad = startRad,
                SweepAngleRad = sweepRad,
                IsFullRing = isFullRing,
                RadialBeamCount = radBeamCount,
                SupportLegCount = legCount,
                OuterPostCount = outerPostCount,
                VolumeMm3 = totalVol,
                Bounds = new[]
                {
                    new[] { minX, minY, minZ },
                    new[] { maxX, maxY, maxZ }
                }
            };
        }
    }
}
