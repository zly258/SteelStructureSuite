using System;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>Geometry only; dimensions do not certify a stair for construction.</summary>
    public sealed class SpiralStairGeometry
    {
        public const int MaximumSteps = 2000;
        public readonly int Steps, PostIntervals;
        public readonly double OuterRadius, InnerRadius, Height, SweepRad, Rise, MidArcRun, OuterArcRun, TurnClearance;
        public readonly double Depth, Thickness, Lip, AngleLeg, AngleThickness;
        public readonly bool Welded;
        public double Width => OuterRadius - InnerRadius;
        public bool NeedsReview => Rise < 120 || Rise > 220 || OuterArcRun > Depth || Rise <= (Welded ? AngleLeg + Thickness : Lip) || (SweepRad >= 2*Math.PI && TurnClearance < 2000);
        public double AngleIncrement => SweepRad / Steps;
        public double OuterHelixLength => Math.Sqrt(Math.Pow(OuterRadius * SweepRad, 2) + Height * Height);
        public double InnerHelixLength => Math.Sqrt(Math.Pow(InnerRadius * SweepRad, 2) + Height * Height);
        public SpiralStairGeometry(SteelStructureParams p)
        {
            OuterRadius = p.Span / 2; InnerRadius = OuterRadius - p.Length;
            Height = p.Height; SweepRad = p.SubHeight * Math.PI / 180;
            Depth = p.SpiralTreadDepth; Thickness = p.SpiralTreadThickness; Lip = p.SpiralTreadLipHeight;
            AngleLeg = p.SpiralAngleLeg; AngleThickness = p.SpiralAngleThickness;
            Welded = p.SpiralTreadMode == "WeldedAngle";
            if (InnerRadius < 1 || !Positive(InnerRadius) || !Positive(p.Length) || !Positive(Height) || !Positive(SweepRad) ||
                p.SubHeight < 18 || Height < 1 || p.SubHeight > 36000 || !Positive(Depth) || !Positive(Thickness) || !Positive(Lip) ||
                !Positive(AngleLeg) || !Positive(AngleThickness) ||
                Depth <= Math.Max(3 * Math.Max(Thickness, AngleThickness), 2 * AngleLeg) || Lip <= Thickness ||
                AngleLeg <= 2 * AngleThickness ||
                (!Welded && p.SpiralTreadMode != "FoldedPlate") ||
                p.SpiralStepCount < 0 || p.SpiralStepCount > MaximumSteps)
                throw new ArgumentException("盘梯尺寸、踏步形式或踏步数非法。");
            double required = Math.Max(Math.Ceiling(Height / 180.0), Math.Ceiling(OuterRadius * SweepRad / (Depth - 3 * Math.Max(Thickness, Welded ? AngleThickness : Thickness))));
            if (p.SpiralStepCount == 0 && required > MaximumSteps)
                throw new ArgumentException("自动踏步数超过 2000，请分段建模。");
            Steps = p.SpiralStepCount == 0 ? Math.Max(1, (int)required) : p.SpiralStepCount;
            Rise = Height / Steps;
            MidArcRun = (InnerRadius + OuterRadius) * 0.5 * SweepRad / Steps;
            OuterArcRun = OuterRadius * SweepRad / Steps;
            // Approximate vertical free distance between turns; not an engineering verification.
            TurnClearance = Height * 2 * Math.PI / SweepRad - Math.Max(Lip, AngleLeg);
            PostIntervals = Math.Max(1, (int)Math.Ceiling(OuterHelixLength / 1100));
        }
        private static bool Positive(double d) => d > 0 && !double.IsInfinity(d) && !double.IsNaN(d);

        /// <summary>当前踏步构造的真实材料规格说明（仅描述几何采用的名义截面，不作工程认证）。</summary>
        public string TreadSpecification => Welded
            ? $"花纹钢板 t={Thickness:0.#}mm + 2×L{AngleLeg:0.#}×{AngleLeg:0.#}×{AngleThickness:0.#} 角钢焊接"
            : $"花纹钢板 t={Thickness:0.#}mm 折弯，踏面深 {Depth:0.#}mm，上下翻边 {Lip:0.#}mm";

        public static string Describe(SteelStructureParams p)
        {
            try
            {
                var g = new SpiralStairGeometry(p);
                return $"{g.Steps} 级；步高 {g.Rise:0.#}；中线弧向步距 {g.MidArcRun:0.#}；外侧 {g.OuterArcRun:0.#} mm；{g.TreadSpecification}"
                    + (g.NeedsReview ? "（几何尺寸需复核）" : "（非工程验算）");
            }
            catch (ArgumentException ex) { return ex.Message; }
        }
    }
}
