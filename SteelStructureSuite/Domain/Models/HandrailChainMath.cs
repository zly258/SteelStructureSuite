using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>
    /// 栏杆与罐顶栏杆连续绘制交点立柱排布与去重纯数学计算（零 AutoCAD 依赖，兼容 net48 / net8.0-windows）。
    /// </summary>
    public static class HandrailChainMath
    {
        /// <summary>
        /// 计算单段栏杆沿长度方向的立柱偏移位置（mm）。
        /// </summary>
        /// <param name="lengthMm">栏杆段长度或弧长（mm）。</param>
        /// <param name="maxSpacingMm">允许最大立柱间距（mm）。</param>
        /// <param name="skipStartPost">为 true 时跳过起始位置（i = 0）立柱与底板，用于连续绘制第 2 段及以后交点去重。</param>
        public static List<double> ComputePostOffsets(double lengthMm, double maxSpacingMm, bool skipStartPost)
        {
            double safeLength = lengthMm > 0.0 ? lengthMm : 0.0;
            double safeSpacing = maxSpacingMm > 0.0 ? maxSpacingMm : 1100.0;

            int intervals = Math.Max(1, (int)Math.Ceiling(safeLength / safeSpacing));
            double step = safeLength / intervals;

            int startIndex = skipStartPost ? 1 : 0;
            var offsets = new List<double>(intervals - startIndex + 1);
            for (int i = startIndex; i <= intervals; i++)
            {
                offsets.Add(i * step);
            }

            return offsets;
        }

        /// <summary>
        /// 计算首尾相连多段栏杆的合并去重总立柱数：第 0 段首尾均布柱，第 1..k 段跳过起始交点立柱。
        /// </summary>
        public static int ComputeChainedTotalPostCount(IReadOnlyList<double> segmentLengthsMm, double maxSpacingMm)
        {
            if (segmentLengthsMm == null || segmentLengthsMm.Count == 0)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < segmentLengthsMm.Count; i++)
            {
                bool skipStartPost = i > 0;
                total += ComputePostOffsets(segmentLengthsMm[i], maxSpacingMm, skipStartPost).Count;
            }

            return total;
        }

        /// <summary>
        /// 判断构件类型是否属于支持连续绘制交点立柱去重的栏杆类型。
        /// </summary>
        public static bool IsHandrailChainDedupeType(ParametricStructureType type)
        {
            return type == ParametricStructureType.HandrailGuardrail ||
                   type == ParametricStructureType.TankRoofHandrail;
        }
    }
}
