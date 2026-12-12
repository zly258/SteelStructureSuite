using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// 钢桥骨架杆件分段描述（纯 C# 无 AutoCAD 依赖，供三维零件分解、线框预览与单元测试共用）。
    /// </summary>
    public sealed class BridgeMemberSegment
    {
        public string Name { get; set; }
        /// <summary>0 = 柱/竖杆 (colProf), 1 = 主梁/弦杆/系杆 (beamProf), 2 = 斜撑/拱肋/吊杆/横撑 (braceProf)</summary>
        public int ProfileRole { get; set; }
        public double X0 { get; set; }
        public double Y0 { get; set; }
        public double Z0 { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double Z1 { get; set; }

        public double Length3D
        {
            get
            {
                double dx = X1 - X0;
                double dy = Y1 - Y0;
                double dz = Z1 - Z0;
                return Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }
        }
    }

    /// <summary>
    /// 钢桥构件（钢箱梁桥 / 系杆拱桥 / 钢桁梁桥）杆件分解几何计算与 STEEL_EXT_COMP XData 解析工具。
    /// 纯 C# 实现，兼容 net48 与 net8.0-windows，可在单元测试中直接验证。
    /// </summary>
    public static class SteelBridgeGeometryHelper
    {
        public static bool IsSteelBoxGirderBridge(ParametricStructureType type)
        {
            return type == ParametricStructureType.SteelBoxGirderBridge
                || type == ParametricStructureType.SteelBoxGirderBridgeSingleCell
                || type == ParametricStructureType.SteelBoxGirderBridgeMultiCell
                || type == ParametricStructureType.SteelBoxGirderBridgeStreamlined;
        }

        public static bool IsSteelBridge(ParametricStructureType type)
        {
            return IsSteelBoxGirderBridge(type)
                || type == ParametricStructureType.SteelTiedArchBridge
                || type == ParametricStructureType.SteelTrussGirderBridge;
        }

        /// <summary>
        /// 按钢箱梁桥类型与横向格数（GridCountY）解析标准箱室数与腹板道数：
        /// 单室=1室/2腹板；双室=2室/3腹板；多室=3~6室/(n+1)腹板；流线型=3~5室/(n+1)腹板。
        /// </summary>
        public static void ResolveBoxGirderCellAndWebCount(
            ParametricStructureType type,
            int gridCountY,
            out int cellCount,
            out int webCount)
        {
            switch (type)
            {
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    cellCount = 1;
                    webCount = 2;
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    cellCount = (int)Clamp(gridCountY >= 3 ? gridCountY : 4, 3, 6);
                    webCount = cellCount + 1;
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    cellCount = (int)Clamp(gridCountY >= 3 ? gridCountY : 3, 3, 5);
                    webCount = cellCount + 1;
                    break;
                default: // SteelBoxGirderBridge (单箱双室)
                    cellCount = 2;
                    webCount = 3;
                    break;
            }
        }

        /// <summary>
        /// 按钢桥类型生成可用于 DecomposeZoneAssemblyToParams（拆为单件）与线框预览的完整三维杆件列表。
        /// </summary>
        public static List<BridgeMemberSegment> BuildBridgeMemberSegments(
            ParametricStructureType type,
            double spanMm,
            double widthMm,
            double heightMm,
            int bayCount)
        {
            var segs = new List<BridgeMemberSegment>();
            if (!IsSteelBridge(type)) return segs;

            void Add(string name, int role, double x0, double y0, double z0, double x1, double y1, double z1)
            {
                double dx = x1 - x0;
                double dy = y1 - y0;
                double dz = z1 - z0;
                if (Math.Sqrt(dx * dx + dy * dy + dz * dz) < 10.0) return;
                segs.Add(new BridgeMemberSegment
                {
                    Name = name,
                    ProfileRole = role,
                    X0 = x0,
                    Y0 = y0,
                    Z0 = z0,
                    X1 = x1,
                    Y1 = y1,
                    Z1 = z1
                });
            }

            switch (type)
            {
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                {
                    bool isSingle = type == ParametricStructureType.SteelBoxGirderBridgeSingleCell;
                    bool isMulti = type == ParametricStructureType.SteelBoxGirderBridgeMultiCell;
                    bool isStream = type == ParametricStructureType.SteelBoxGirderBridgeStreamlined;
                    double L = Clamp(spanMm > 1000 ? spanMm : (isStream ? 90000.0 : (isMulti ? 45000.0 : 30000.0)), 6000.0, 200000.0);
                    double W = Clamp(widthMm > 1000 ? widthMm : (isStream ? 28000.0 : (isMulti ? 22000.0 : (isSingle ? 10000.0 : 12000.0))), 4000.0, 45000.0);
                    double H = Clamp(heightMm > 400 ? heightMm : (isStream ? 3000.0 : (isMulti ? 2000.0 : (isSingle ? 1400.0 : 1800.0))), 600.0, 6000.0);
                    int bays = (int)Clamp(bayCount > 2 ? bayCount : Math.Round(L / 2500.0), 4, 24);
                    ResolveBoxGirderCellAndWebCount(type, isMulti ? 4 : (isStream ? 3 : 2), out int cellCount, out int webCount);

                    double boxTopRatio = isStream ? 0.78 : (isMulti ? 0.74 : (isSingle ? 0.56 : 0.68));
                    double boxW = W * boxTopRatio;
                    double slopeInset = isStream ? Math.Min(boxW * 0.14, H * 0.85) : Math.Min(boxW * 0.08, H / 5.0);
                    double yLTop = (W - boxW) * 0.5;
                    double yRTop = W - yLTop;
                    double yLBot = yLTop + slopeInset;
                    double yRBot = yRTop - slopeInset;
                    double zBot = 260.0;
                    double zTop = zBot + H;

                    // 各道腹板上下缘纵梁 + 双侧挑檐纵梁
                    Add("桥面左挑檐纵梁", 1, 0, 0, zTop, L, 0, zTop);
                    Add("桥面右挑檐纵梁", 1, 0, W, zTop, L, W, zTop);
                    for (int w = 0; w < webCount; w++)
                    {
                        double frac = (double)w / (webCount - 1);
                        double yt = yLTop + (yRTop - yLTop) * frac;
                        double yb = yLBot + (yRBot - yLBot) * frac;
                        Add($"第{w + 1}道腹板上缘纵梁", 1, 0, yt, zTop, L, yt, zTop);
                        Add($"第{w + 1}道腹板下缘纵梁", 1, 0, yb, zBot, L, yb, zBot);
                    }

                    // 横隔板及悬臂横肋（起点 x=0 保持敞口，从第 1 道内部横隔板开始布置）
                    for (int i = 1; i <= bays; i++)
                    {
                        double x = L * i / bays;
                        Add("横隔板顶横梁", 2, x, 0, zTop, x, W, zTop);
                        Add("横隔板底横梁", 2, x, yLBot, zBot, x, yRBot, zBot);
                        for (int w = 0; w < webCount; w++)
                        {
                            double frac = (double)w / (webCount - 1);
                            double yt = yLTop + (yRTop - yLTop) * frac;
                            double yb = yLBot + (yRBot - yLBot) * frac;
                            Add($"横隔板腹板竖肋{w + 1}", 0, x, yb, zBot, x, yt, zTop);
                        }
                    }
                    break;
                }

                case ParametricStructureType.SteelTiedArchBridge:
                {
                    double L = Clamp(spanMm > 2000 ? spanMm : 80000.0, 16000.0, 200000.0);
                    double W = Clamp(widthMm > 1000 ? widthMm : 12000.0, 4000.0, 40000.0);
                    double f = Clamp(heightMm > 1000 ? heightMm : 16000.0, 2500.0, 45000.0);
                    int hangers = (int)Clamp(bayCount > 2 ? bayCount : 17, 5, 31);
                    double zDeck = 1200.0;

                    // 两侧系杆（纵梁）
                    Add("左侧系杆纵梁", 1, 0, 0, zDeck, L, 0, zDeck);
                    Add("右侧系杆纵梁", 1, 0, W, zDeck, L, W, zDeck);
                    Add("桥面中纵梁", 1, 0, W * 0.5, zDeck, L, W * 0.5, zDeck);

                    // 两片抛物线钢管拱肋（分段近似）
                    int archSegs = Math.Max(12, hangers + 1);
                    for (int i = 0; i < archSegs; i++)
                    {
                        double u0 = (double)i / archSegs;
                        double u1 = (double)(i + 1) / archSegs;
                        double x0 = L * u0;
                        double x1 = L * u1;
                        double z0 = zDeck + 4.0 * f * u0 * (1.0 - u0);
                        double z1 = zDeck + 4.0 * f * u1 * (1.0 - u1);
                        Add("左钢管拱肋段", 1, x0, 0, z0, x1, 0, z1);
                        Add("右钢管拱肋段", 1, x0, W, z0, x1, W, z1);
                    }

                    // 吊杆 + 桥面横梁 + 拱顶风撑
                    int stepBrace = Math.Max(2, hangers / 4);
                    for (int i = 1; i <= hangers; i++)
                    {
                        double u = (double)i / (hangers + 1);
                        double x = L * u;
                        double zArch = zDeck + 4.0 * f * u * (1.0 - u);
                        Add("左竖向吊杆", 0, x, 0, zDeck, x, 0, zArch);
                        Add("右竖向吊杆", 0, x, W, zDeck, x, W, zArch);
                        Add("桥面横梁", 2, x, 0, zDeck, x, W, zDeck);

                        if (zArch - zDeck >= Math.Max(4800.0, f * 0.45) && (i % stepBrace == 0 || i == (hangers + 1) / 2))
                        {
                            Add("拱肋横向风撑", 2, x, 0, zArch, x, W, zArch);
                        }
                    }

                    // 端横梁
                    Add("起点端横梁", 1, 0, 0, zDeck, 0, W, zDeck);
                    Add("终点端横梁", 1, L, 0, zDeck, L, W, zDeck);
                    break;
                }

                case ParametricStructureType.SteelTrussGirderBridge:
                {
                    double L = Clamp(spanMm > 2000 ? spanMm : 60000.0, 12000.0, 160000.0);
                    double W = Clamp(widthMm > 1000 ? widthMm : 10000.0, 4000.0, 36000.0);
                    double H = Clamp(heightMm > 1000 ? heightMm : 8000.0, 2000.0, 20000.0);
                    int bays = (int)Clamp(bayCount > 2 ? bayCount : 8, 4, 24);
                    double zBot = 400.0;
                    double zTop = zBot + H;

                    // 两侧主桁上下弦杆 + 桥面纵梁
                    Add("左主桁下弦杆", 1, 0, 0, zBot, L, 0, zBot);
                    Add("右主桁下弦杆", 1, 0, W, zBot, L, W, zBot);
                    Add("左主桁上弦杆", 1, 0, 0, zTop, L, 0, zTop);
                    Add("右主桁上弦杆", 1, 0, W, zTop, L, W, zTop);
                    Add("桥面左纵梁", 1, 0, W * 0.33, zBot, L, W * 0.33, zBot);
                    Add("桥面右纵梁", 1, 0, W * 0.67, zBot, L, W * 0.67, zBot);

                    for (int i = 0; i <= bays; i++)
                    {
                        double x = L * i / bays;
                        // 竖杆
                        Add("左主桁竖杆", 0, x, 0, zBot, x, 0, zTop);
                        Add("右主桁竖杆", 0, x, W, zBot, x, W, zTop);
                        // 下横梁 + 上平联横撑
                        Add("桥面下横梁", 1, x, 0, zBot, x, W, zBot);
                        Add("上平联横撑", 2, x, 0, zTop, x, W, zTop);

                        if (i < bays)
                        {
                            double xNext = L * (i + 1) / bays;
                            bool rising = (i % 2 == 0);
                            double zA = rising ? zBot : zTop;
                            double zB = rising ? zTop : zBot;
                            Add("左主桁斜腹杆", 2, x, 0, zA, xNext, 0, zB);
                            Add("右主桁斜腹杆", 2, x, W, zA, xNext, W, zB);
                            // 上平联斜撑
                            Add("上平联斜撑", 2, x, 0, zTop, xNext, W, zTop);
                        }
                    }
                    break;
                }
            }

            return segs;
        }

        /// <summary>
        /// 解析 STEEL_EXT_COMP XData 中的 ASCII 键值列表，提取 ComponentId / ComponentType / ComponentName。
        /// 不修改既有 XData 存储格式，完全兼容历史图纸。
        /// </summary>
        public static bool TryParseExtendedComponentXDataValues(
            IEnumerable<string> asciiValues,
            out string componentId,
            out string componentType,
            out string componentName)
        {
            componentId = string.Empty;
            componentType = string.Empty;
            componentName = string.Empty;

            if (asciiValues == null) return false;

            bool matchedAny = false;
            foreach (string raw in asciiValues)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;

                string key = raw.Substring(0, eq).Trim();
                string val = raw.Substring(eq + 1).Trim();

                if (string.Equals(key, "ComponentId", StringComparison.OrdinalIgnoreCase))
                {
                    componentId = val;
                    matchedAny = true;
                }
                else if (string.Equals(key, "ComponentType", StringComparison.OrdinalIgnoreCase))
                {
                    componentType = val;
                    matchedAny = true;
                }
                else if (string.Equals(key, "ComponentName", StringComparison.OrdinalIgnoreCase))
                {
                    componentName = val;
                    matchedAny = true;
                }
            }

            return matchedAny && (!string.IsNullOrWhiteSpace(componentId) || !string.IsNullOrWhiteSpace(componentType));
        }

        private static double Clamp(double val, double min, double max)
        {
            if (double.IsNaN(val) || double.IsInfinity(val)) return min;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
