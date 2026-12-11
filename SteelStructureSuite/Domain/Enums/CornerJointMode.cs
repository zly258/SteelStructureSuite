using System;

namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>连续绘制与转角自动连接方式。</summary>
    public enum CornerJointMode
    {
        /// <summary>圆弧连接（默认，兼容既有行为）。</summary>
        Arc = 0,
        /// <summary>自动切分为多段折线型钢连接。</summary>
        AutoSplit = 1,
        /// <summary>直接直角/折角相接（不插入过渡圆弧段）。</summary>
        RightAngle = 2
    }

    /// <summary>自动切分转角的切分计算方式。</summary>
    public enum CornerSplitMethod
    {
        /// <summary>按固定等分段数切分。</summary>
        EqualSegments = 0,
        /// <summary>按单段最大弦长 (mm) 自动计算段数。</summary>
        MaxChordLength = 1,
        /// <summary>按单段最大转角角度 (°) 自动计算段数。</summary>
        TurnAngle = 2
    }

    /// <summary>连续绘制与 SS_CORNER_JOINT 共用的自动连接持久化配置。</summary>
    public sealed class CornerJointSettings
    {
        public CornerJointMode Mode { get; set; } = CornerJointMode.Arc;

        /// <summary>圆弧中心线半径 (mm)；0 表示自动按 max(200, 1.5×截面尺寸) 计算。</summary>
        public double ArcRadiusMm { get; set; } = 0.0;

        public CornerSplitMethod SplitMethod { get; set; } = CornerSplitMethod.EqualSegments;

        /// <summary>等分方式下的折线段数（2~32，默认 4）。</summary>
        public int SplitSegments { get; set; } = 4;

        /// <summary>按最大弦长切分时的最大单段弦长 (mm，20~2000，默认 150)。</summary>
        public double MaxChordLengthMm { get; set; } = 150.0;

        /// <summary>按转角角度切分时的单段最大转角 (°，2~60，默认 15)。</summary>
        public double TurnAngleDeg { get; set; } = 15.0;

        public static CornerJointSettings CreateDefault() => new CornerJointSettings();

        /// <summary>
        /// 按当前切分方式计算转角圆弧对应的折线段数（始终返回 2~32 之间的整数）。
        /// </summary>
        public int ComputeSplitSegmentCount(double sweepDeg, double radiusMm)
        {
            double clampedSweep = Math.Max(1.0, Math.Min(175.0, Math.Abs(sweepDeg)));
            double clampedRadius = Math.Max(10.0, radiusMm);
            int n;
            switch (SplitMethod)
            {
                case CornerSplitMethod.MaxChordLength:
                    double maxChord = Math.Max(20.0, Math.Min(2000.0, MaxChordLengthMm));
                    double ratio = Math.Min(0.999999, maxChord / (2.0 * clampedRadius));
                    double maxStepRad = 2.0 * Math.Asin(ratio);
                    double sweepRad = clampedSweep * Math.PI / 180.0;
                    n = maxStepRad > 1e-6 ? (int)Math.Ceiling(sweepRad / maxStepRad) : 2;
                    break;

                case CornerSplitMethod.TurnAngle:
                    double maxDeg = Math.Max(2.0, Math.Min(60.0, TurnAngleDeg));
                    n = (int)Math.Ceiling(clampedSweep / maxDeg);
                    break;

                case CornerSplitMethod.EqualSegments:
                default:
                    n = SplitSegments;
                    break;
            }

            if (n < 2) n = 2;
            if (n > 32) n = 32;
            return n;
        }
    }
}
