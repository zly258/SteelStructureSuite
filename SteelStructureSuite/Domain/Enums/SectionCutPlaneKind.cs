using System;

namespace SteelStructureSuite.Domain.Enums
{
    /// <summary>
    /// 标准正交剖切平面类型（任务 B）。
    /// </summary>
    public enum SectionCutPlaneKind
    {
        /// <summary>水平剖面（法向 Z）。</summary>
        XOY = 0,

        /// <summary>立面剖面（法向 X）。</summary>
        YOZ = 1,

        /// <summary>立面剖面（法向 Y）。</summary>
        XOZ = 2
    }

    /// <summary>
    /// 标准正交剖切平面的纯几何基矢与语义辅助（不依赖 AutoCAD，便于单元测试）。
    /// </summary>
    public static class SectionCutPlaneHelper
    {
        public static string GetPlaneDisplayName(SectionCutPlaneKind plane)
        {
            switch (plane)
            {
                case SectionCutPlaneKind.XOY: return "XOY（水平剖，法向 Z）";
                case SectionCutPlaneKind.YOZ: return "YOZ（法向 X）";
                case SectionCutPlaneKind.XOZ: return "XOZ（法向 Y）";
                default: return "XOZ（法向 Y）";
            }
        }

        public static string GetNormalAxisName(SectionCutPlaneKind plane)
        {
            switch (plane)
            {
                case SectionCutPlaneKind.XOY: return "Z";
                case SectionCutPlaneKind.YOZ: return "X";
                case SectionCutPlaneKind.XOZ: return "Y";
                default: return "Y";
            }
        }

        public static string GetDirectionDisplayName(SectionCutPlaneKind plane, bool positiveDirection)
        {
            string axis = GetNormalAxisName(plane);
            return positiveDirection ? $"正向 (+{axis})" : $"反向 (-{axis})";
        }

        /// <summary>
        /// 计算标准正交剖切平面的局部 2D 投影基矢 (cutX, cutY) 与投影观察法向 (viewNormal)。
        /// 保证对 YOZ/XOZ 竖向轴始终为 +Z，且三个基矢两两正交为单位向量。
        /// </summary>
        public static void GetOrthonormalBasis(
            SectionCutPlaneKind plane,
            bool positiveDirection,
            out double ux, out double uy, out double uz,
            out double vx, out double vy, out double vz,
            out double nx, out double ny, out double nz)
        {
            double s = positiveDirection ? 1.0 : -1.0;
            switch (plane)
            {
                case SectionCutPlaneKind.XOY:
                    // 水平剖面：法向 ±Z，横向 ±X，纵向 +Y
                    ux = s; uy = 0.0; uz = 0.0;
                    vx = 0.0; vy = 1.0; vz = 0.0;
                    nx = 0.0; ny = 0.0; nz = s;
                    break;
                case SectionCutPlaneKind.YOZ:
                    // 法向 ±X：横向 ±Y，竖向 +Z
                    ux = 0.0; uy = s; uz = 0.0;
                    vx = 0.0; vy = 0.0; vz = 1.0;
                    nx = s; ny = 0.0; nz = 0.0;
                    break;
                case SectionCutPlaneKind.XOZ:
                default:
                    // 法向 ±Y：横向 ±X，竖向 +Z
                    ux = s; uy = 0.0; uz = 0.0;
                    vx = 0.0; vy = 0.0; vz = 1.0;
                    nx = 0.0; ny = s; nz = 0.0;
                    break;
            }
        }

        /// <summary>
        /// 规范化工程常用出图比例分母（1:N）。
        /// </summary>
        public static double NormalizeEngineeringScale(double rawScale)
        {
            double[] standards = { 1, 2, 5, 10, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 250, 500 };
            double clamped = Math.Max(1.0, rawScale);
            foreach (double s in standards)
            {
                if (s >= clamped - 1e-6) return s;
            }
            return Math.Ceiling(clamped / 50.0) * 50.0;
        }
    }
}
