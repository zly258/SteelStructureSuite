// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>连续 45° 螺旋盘梯无头建模 IR 指令。</summary>
    public sealed class CreateTankSpiralStairOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public string SourceNodeId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateTankSpiralStair;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source { get; set; }
        public double TankRadiusMm { get; set; }
        public double InnerRadiusMm { get; set; }
        public double OuterRadiusMm { get; set; }
        public double MidRadiusMm { get; set; }
        public double SlopeDeg { get; set; }
        public double StartAngleRad { get; set; }
        public double SweepAngleRad { get; set; }
        public int DirectionSign { get; set; }
        public int StepCount { get; set; }
        public double StepRiseMm { get; set; }
        public double TreadDepthMm { get; set; }
        public int PostCount { get; set; }
        public int BracketCount { get; set; }
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
    }

    /// <summary>
    /// 连续 45° 螺旋盘梯原语规划与校验（含内外螺旋梯梁、逐级踏步、双侧扶手及贴壁三角架）。
    /// 坡度约定：slopeDeg（默认 45°）为沿盘梯中线半径 R_mid 展开的爬升角 alpha，
    /// 满足 tan(alpha) = totalHeightMm / L_arc，总包角 sweepAngleRad = L_arc / R_mid。
    /// </summary>
    public static class DslTankSpiralStair
    {
        public const string Type = "TankSpiralStair";
        private static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Vec(IList<double> v, double limit) => v != null && v.Count == 3 && v.All(x => Fin(x) && Math.Abs(x) <= limit);

        public static CreateTankSpiralStairOp Plan(DslStructureSpec node)
        {
            var s = node?.TankSpiralStair;
            var p = node?.Placement;
            if (s == null || node.StructureType != Type || p == null || p.Mode != "world" || p.RotationDeg.GetValueOrDefault() != 0 ||
                !Vec(p.Origin, 1e8) || string.IsNullOrWhiteSpace(node.Material) || string.IsNullOrWhiteSpace(s.Role) ||
                node.Geometry != null || node.Options != null || node.Sections != null || node.ProfileExtrusion != null ||
                node.ProfileRevolution != null || node.SphericalCap != null || node.EllipsoidalHead != null ||
                node.SphericalJoint != null || node.WeldedGratingPanel != null || node.CircularTubePath != null ||
                node.ClippedSteelStock != null || node.TankShell != null || node.TankRoofPlatform != null ||
                node.SaddleSupport != null || node.Engineering != null || node.DecomposeToMembers == true)
            {
                throw new ArgumentException("TankSpiralStair 仅支持显式世界坐标几何定义，且须指定材质与角色。");
            }

            double tankD = s.TankDiameterMm;
            double totalH = s.TotalHeightMm;
            double startDeg = s.StartAngleDeg ?? 0.0;
            bool cw = s.Clockwise ?? false;
            double slopeDeg = s.SlopeDeg ?? 45.0;
            double stairW = s.StairWidthMm ?? 800.0;
            double innerClear = s.InnerClearanceMm ?? 50.0;
            double targetRise = s.StepRiseMm ?? 200.0;
            double treadT = s.TreadThicknessMm ?? 6.0;
            double strH = s.StringerHeightMm ?? 200.0;
            double strT = s.StringerThicknessMm ?? 10.0;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            double railD = s.RailDiameterMm ?? 38.0;
            double postSpace = s.PostSpacingMm ?? 1200.0;
            double brkSpace = s.BracketSpacingMm ?? 2400.0;
            double brkT = s.BracketThicknessMm ?? 10.0;
            double brkDepth = s.BracketDepthMm ?? 450.0;

            if (!Fin(tankD) || tankD < 2000.0 || tankD > 120000.0)
                throw new DslFieldException("tankSpiralStair.tankDiameterMm", "TankSpiralStair 罐径须在 2000~120000 mm 范围内。");
            if (!Fin(totalH) || totalH < 1000.0 || totalH > 40000.0)
                throw new DslFieldException("tankSpiralStair.totalHeightMm", "TankSpiralStair 总升高须在 1000~40000 mm 范围内。");
            if (!Fin(startDeg) || startDeg < -360.0 || startDeg > 360.0)
                throw new DslFieldException("tankSpiralStair.startAngleDeg", "TankSpiralStair 起始角须在 -360~360 度范围内。");
            if (!Fin(slopeDeg) || slopeDeg < 30.0 || slopeDeg > 55.0)
                throw new DslFieldException("tankSpiralStair.slopeDeg", "TankSpiralStair 坡度须在 30~55 度范围内（推荐 45°）。");
            if (!Fin(stairW) || stairW < 600.0 || stairW > 1500.0)
                throw new DslFieldException("tankSpiralStair.stairWidthMm", "TankSpiralStair 梯宽须在 600~1500 mm 范围内。");
            if (!Fin(innerClear) || innerClear < 0.0 || innerClear > 300.0)
                throw new DslFieldException("tankSpiralStair.innerClearanceMm", "TankSpiralStair 离壁间隙须在 0~300 mm 范围内。");
            if (!Fin(targetRise) || targetRise < 150.0 || targetRise > 260.0)
                throw new DslFieldException("tankSpiralStair.stepRiseMm", "TankSpiralStair 踏步高须在 150~260 mm 范围内。");
            if (!Fin(treadT) || treadT < 4.0 || treadT > 25.0)
                throw new DslFieldException("tankSpiralStair.treadThicknessMm", "TankSpiralStair 踏步板厚须在 4~25 mm 范围内。");
            if (!Fin(strH) || strH < 120.0 || strH > 350.0)
                throw new DslFieldException("tankSpiralStair.stringerHeightMm", "TankSpiralStair 梯梁高度须在 120~350 mm 范围内。");
            if (!Fin(strT) || strT < 6.0 || strT > 25.0 || strT * 2.0 >= stairW - 100.0)
                throw new DslFieldException("tankSpiralStair.stringerThicknessMm", "TankSpiralStair 梯梁厚度须在 6~25 mm 范围内。");
            if (!Fin(hrH) || hrH < 900.0 || hrH > 1300.0)
                throw new DslFieldException("tankSpiralStair.handrailHeightMm", "TankSpiralStair 扶手高度须在 900~1300 mm 范围内。");
            if (!Fin(railD) || railD < 25.0 || railD > 60.0)
                throw new DslFieldException("tankSpiralStair.railDiameterMm", "TankSpiralStair 扶手管径须在 25~60 mm 范围内。");
            if (!Fin(postSpace) || postSpace < 600.0 || postSpace > 2000.0)
                throw new DslFieldException("tankSpiralStair.postSpacingMm", "TankSpiralStair 立柱间距须在 600~2000 mm 范围内。");
            if (!Fin(brkSpace) || brkSpace < 1200.0 || brkSpace > 4500.0)
                throw new DslFieldException("tankSpiralStair.bracketSpacingMm", "TankSpiralStair 三角架间距须在 1200~4500 mm 范围内。");
            if (!Fin(brkT) || brkT < 6.0 || brkT > 25.0)
                throw new DslFieldException("tankSpiralStair.bracketThicknessMm", "TankSpiralStair 三角架厚度须在 6~25 mm 范围内。");
            if (!Fin(brkDepth) || brkDepth < 250.0 || brkDepth > 900.0)
                throw new DslFieldException("tankSpiralStair.bracketDepthMm", "TankSpiralStair 三角架贴壁竖向高度须在 250~900 mm 范围内。");

            double rTank = tankD * 0.5;
            double rIn = rTank + innerClear;
            double rOut = rIn + stairW;
            double rMid = 0.5 * (rIn + rOut);

            double slopeRad = slopeDeg * Math.PI / 180.0;
            double arcLenMid = totalH / Math.Tan(slopeRad);
            double sweepRad = arcLenMid / rMid;
            if (!Fin(sweepRad) || sweepRad < 0.05 || sweepRad > Math.PI * 12.0)
                throw new DslFieldException("tankSpiralStair.totalHeightMm", "TankSpiralStair 总螺旋包角超出合理范围（0.05 rad ~ 6 圈）。");

            int stepCount = Math.Max(2, (int)Math.Round(totalH / targetRise));
            double actualRise = totalH / stepCount;
            double treadSpanR = stairW - 2.0 * strT;
            double treadDepth = Math.Min(320.0, Math.Max(160.0, arcLenMid / stepCount * 0.92));

            int postCount = Math.Max(2, (int)Math.Ceiling(arcLenMid / postSpace) + 1);
            int bracketCount = Math.Max(2, (int)Math.Ceiling(arcLenMid / brkSpace) + 1);

            // 解析体积汇总（各零组件贴面零干涉接触，精确求和）
            double lenIn = Math.Sqrt(Math.Pow(rIn * sweepRad, 2.0) + totalH * totalH);
            double lenOut = Math.Sqrt(Math.Pow(rOut * sweepRad, 2.0) + totalH * totalH);
            double volStringers = (lenIn + lenOut) * strT * strH;
            double volTreads = stepCount * treadSpanR * treadDepth * treadT;

            // 三角架：每个三角架为从 rTank 到 rOut 的直角三角形板（水平顶边=rOut-rTank，贴壁竖边=brkDepth）
            double brkSpan = rOut - rTank;
            double volBrackets = bracketCount * (0.5 * brkSpan * brkDepth * brkT);

            // 双侧扶手：立柱（内外两侧）+ 顶部扶手 + 中间横杆（截面取方形 railD x railD 或等面积圆管，双方统一用方管 railD x railD / 圆管）
            // C# 与 Manifold 统一使用圆形横截面圆管（立柱、顶杆、中杆均取外径 railD 实心/壁厚等效，为确保两端体积严格一致，采用直径 railD 的连续圆杆/方杆）
            // 这里立柱与扶手统一采用外径 railD 的实心圆杆（或边长 railD 方杆，此处立柱与连续扶手采用直径 railD 圆柱/圆管路径）：
            double postH = hrH - railD;
            double postArea = railD * railD; // 方管外形截面积（C# 与 Manifold 严格一致）
            double volPosts = 2.0 * postCount * postArea * postH;
            // 顶部扶手 + 中间横杆（内外两侧各 2 根连续螺旋方杆）
            double volRails = 2.0 * (lenIn + lenOut) * (railD * railD);
            double totalVol = volStringers + volTreads + volBrackets + volPosts + volRails;

            // 3D 包围盒（按起止角及极值方位采样）
            double startRad = startDeg * Math.PI / 180.0;
            int sign = cw ? -1 : 1;
            double rMax = rOut + railD * 0.5;
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            int samples = Math.Max(32, (int)Math.Ceiling(sweepRad / (Math.PI / 18.0)) + 1);
            for (int i = 0; i <= samples; i++)
            {
                double th = startRad + sign * sweepRad * i / samples;
                double c = Math.Cos(th), sn = Math.Sin(th);
                foreach (double r in new[] { rTank, rMax })
                {
                    double x = p.Origin[0] + r * c;
                    double y = p.Origin[1] + r * sn;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            double minZ = p.Origin[2] - strH - brkDepth;
            double maxZ = p.Origin[2] + totalH + hrH;

            return new CreateTankSpiralStairOp
            {
                OpId = "OP-TANK-SPIRAL-STAIR-" + node.Id,
                SourceNodeId = node.Id,
                Source = node,
                TankRadiusMm = rTank,
                InnerRadiusMm = rIn,
                OuterRadiusMm = rOut,
                MidRadiusMm = rMid,
                SlopeDeg = slopeDeg,
                StartAngleRad = startRad,
                SweepAngleRad = sweepRad,
                DirectionSign = sign,
                StepCount = stepCount,
                StepRiseMm = actualRise,
                TreadDepthMm = treadDepth,
                PostCount = postCount,
                BracketCount = bracketCount,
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
