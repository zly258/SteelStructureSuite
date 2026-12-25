using System;
using System.Collections.Generic;
using System.Globalization;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// 横梁管卡圆心与半径定位规格（供夹点、Jig 预览与三维构建共用，零 CAD 依赖）。
    /// </summary>
    public readonly struct PipeClampCircleSpec
    {
        public double CenterX { get; }
        public double CenterZ { get; }
        public double Radius { get; }
        public double NominalDia { get; }

        public PipeClampCircleSpec(double centerX, double centerZ, double radius, double nominalDia)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            Radius = radius;
            NominalDia = nominalDia;
        }
    }

    /// <summary>
    /// 管道支吊架与属性面板纯领域规则（零 CAD 宿主依赖，供建模、算量、属性面板、命令默认值与单元测试共用）。
    /// </summary>
    public static class PipeSupportPanelRules
    {
        public const int MaxMultiPipeCount = 12;

        /// <summary>
        /// 唯一事实来源：判断指定构件类型是否在三维建模中于横梁上布置配套管卡
        /// （与 PipeSupportBuilder.TryGetClampBeamRange / AddClampsOnBeam 调用点严格一致）。
        /// </summary>
        public static bool SupportsBeamClamp(ParametricStructureType type)
        {
            switch (type)
            {
                case ParametricStructureType.PipeCantileverSupport:
                case ParametricStructureType.PipeTriangularSupport:
                case ParametricStructureType.PipeLFrameSupport:
                case ParametricStructureType.PipeTFrameSupport:
                case ParametricStructureType.PipePortalSupport:
                case ParametricStructureType.PipeDoubleRodHanger:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断属性面板是否应显示「X 向分段」参数（与三维建模/算量实际消费类型一致）。</summary>
        public static bool SupportsZoneBaysX(ParametricStructureType type)
        {
            return type == ParametricStructureType.PlatformAssembly ||
                   type == ParametricStructureType.PipeRackAssembly ||
                   type == ParametricStructureType.WalkwayBridgeAssembly ||
                   type == ParametricStructureType.IndustrialCorridorAssembly ||
                   type == ParametricStructureType.EquipmentFrameAssembly ||
                   type == ParametricStructureType.MultiSpanPortalFrame;
        }

        /// <summary>判断属性面板是否应显示「Y 向分段」参数（平台成套与设备框架成套在三维与算量中消费 ZoneBaysYText）。</summary>
        public static bool SupportsZoneBaysY(ParametricStructureType type)
        {
            return type == ParametricStructureType.PlatformAssembly ||
                   type == ParametricStructureType.EquipmentFrameAssembly;
        }

        /// <summary>判断属性面板是否应显示「管廊层数 (RackTierCount)」参数（仅 PipeRackAssembly 实际消费）。</summary>
        public static bool SupportsRackTierCount(ParametricStructureType type)
        {
            return type == ParametricStructureType.PipeRackAssembly;
        }

        /// <summary>根据公称直径 DN (mm) 返回常用钢管外径 OD (mm)。</summary>
        public static double ResolvePipeOuterDiameter(double dn)
        {
            double d = Math.Max(15.0, dn);
            if (d <= 15) return 21.3;
            if (d <= 20) return 26.9;
            if (d <= 25) return 33.7;
            if (d <= 32) return 42.4;
            if (d <= 40) return 48.3;
            if (d <= 50) return 60.3;
            if (d <= 65) return 76.1;
            if (d <= 80) return 88.9;
            if (d <= 100) return 114.3;
            if (d <= 125) return 141.3;
            if (d <= 150) return 168.3;
            if (d <= 200) return 219.1;
            if (d <= 250) return 273.0;
            if (d <= 300) return 323.9;
            if (d <= 350) return 355.6;
            if (d <= 400) return 406.4;
            if (d <= 450) return 457.0;
            if (d <= 500) return 508.0;
            if (d <= 600) return 610.0;
            return d + 16.0;
        }

        /// <summary>根据公称直径 DN 推荐 U 型管卡圆钢直径 (mm)。</summary>
        public static double ResolveUBoltDia(double dn)
        {
            if (dn <= 50) return 8.0;
            if (dn <= 100) return 10.0;
            if (dn <= 200) return 12.0;
            if (dn <= 350) return 16.0;
            return 20.0;
        }

        /// <summary>解析多管逐位规格文本（如 "DN100,DN150,DN150"），数量不足时循环复用最后一个；为空时返回 defaultDn。</summary>
        public static List<double> ParsePipeSpecs(string text, int count, double defaultDn)
        {
            int n = Math.Max(1, Math.Min(MaxMultiPipeCount, count));
            double fallback = Math.Max(15.0, defaultDn);
            var parsed = new List<double>();
            if (!string.IsNullOrWhiteSpace(text))
            {
                string[] tokens = text.Split(new[] { ',', '，', ';', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string raw in tokens)
                {
                    string s = raw.Trim();
                    if (s.StartsWith("DN", StringComparison.OrdinalIgnoreCase))
                        s = s.Substring(2).Trim();
                    if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) &&
                        !double.IsNaN(v) && !double.IsInfinity(v) && v >= 15.0 && v <= 2000.0)
                    {
                        parsed.Add(v);
                    }
                }
            }
            var result = new List<double>(n);
            for (int i = 0; i < n; i++)
            {
                if (parsed.Count == 0) result.Add(fallback);
                else result.Add(i < parsed.Count ? parsed[i] : parsed[parsed.Count - 1]);
            }
            return result;
        }

        /// <summary>
        /// 按横梁上各管局部 X 坐标与 PipeSpecsText 计算每道管卡的圆心 (CenterX, beamTopZ + r_i) 与半径 r_i。
        /// 数量上限锁定为 12，与三维 AddClampsOnBeam 保持完全一致。
        /// </summary>
        public static List<PipeClampCircleSpec> ComputeClampCircleSpecs(
            IReadOnlyList<double> xs,
            double beamTopZ,
            string pipeSpecsText,
            double defaultPipeNominalDia)
        {
            var result = new List<PipeClampCircleSpec>();
            if (xs == null || xs.Count == 0) return result;

            int count = Math.Min(MaxMultiPipeCount, xs.Count);
            List<double> dns = ParsePipeSpecs(pipeSpecsText, count, defaultPipeNominalDia);
            for (int i = 0; i < count; i++)
            {
                double dn = dns[i];
                double r = ResolvePipeOuterDiameter(dn) * 0.5;
                result.Add(new PipeClampCircleSpec(xs[i], beamTopZ + r, r, dn));
            }
            return result;
        }

        /// <summary>
        /// 为带横梁管卡的支吊架追加配套管卡算量行；非横梁管卡类型（如单杆吊架、耳轴、可调架及 8 类工业支吊架）不追加。
        /// </summary>
        public static void AppendBeamClampBillItems(
            List<MemberPartBillItem> list,
            ParametricStructureType structureType,
            PipeClampType pipeClamp,
            int pipeCount,
            string pipeSpecsText,
            double pipeNominalDia,
            double beamH,
            double beamB,
            string parentTag,
            string material,
            ref int seq)
        {
            if (list == null) return;
            if (!SupportsBeamClamp(structureType) || pipeClamp == PipeClampType.None)
                return;

            int n = Math.Max(1, Math.Min(MaxMultiPipeCount, pipeCount));
            List<double> dns = ParsePipeSpecs(pipeSpecsText, n, pipeNominalDia);
            var dnGroups = new Dictionary<int, int>();
            foreach (double d in dns)
            {
                int key = (int)Math.Round(d);
                dnGroups[key] = dnGroups.TryGetValue(key, out int c) ? c + 1 : 1;
            }

            foreach (var kv in dnGroups)
            {
                double dn = kv.Key;
                int cnt = kv.Value;
                double od = ResolvePipeOuterDiameter(dn);
                double rodDia = ResolveUBoltDia(dn);

                if (pipeClamp == PipeClampType.UBolt)
                {
                    double rodLen = Math.PI * (od * 0.5 + rodDia) + (beamH + 55.0) * 2.0;
                    double kgPerM = rodDia * rodDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = parentTag,
                        PartNo = seq++,
                        PartRole = "U型管卡",
                        SectionName = $"U型管卡 DN{dn:0} (M{rodDia:0})",
                        ShapeTypeName = "管道管卡",
                        Material = "Q235B",
                        Count = cnt,
                        SingleLengthMm = Math.Round(rodLen, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(cnt * rodLen * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                }
                else if (pipeClamp == PipeClampType.DoubleBoltClamp)
                {
                    double bandLen = Math.PI * od + 160.0;
                    double bandT = Math.Max(4.0, rodDia * 0.5);
                    double bandW = Math.Max(25.0, rodDia * 2.6);
                    double singleKg = bandLen * bandW * bandT * 7.85e-6;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = parentTag,
                        PartNo = seq++,
                        PartRole = "双螺栓管夹",
                        SectionName = $"双螺栓管夹 DN{dn:0}",
                        ShapeTypeName = "管道管卡",
                        Material = "Q235B",
                        Count = cnt,
                        SingleLengthMm = Math.Round(bandLen, 0),
                        UnitWeightKgPerM = Math.Round(singleKg / Math.Max(bandLen * 0.001, 0.1), 3),
                        TotalWeightKg = Math.Round(cnt * singleKg, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                }
                else if (pipeClamp == PipeClampType.GuideStop)
                {
                    double stopH = Math.Min(100.0, Math.Max(45.0, od * 0.28));
                    double wMm = Math.Max(beamB, 60.0);
                    double lMm = stopH;
                    double thickMm = 10.0;
                    int plateCnt = cnt * 2;
                    double singleWeight = (thickMm * wMm * lMm) * 7.85e-6;
                    double area = (wMm * lMm * 2.0 + 2.0 * (wMm + lMm) * thickMm) * 1e-6;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = parentTag,
                        PartNo = seq++,
                        PartRole = "导向限位块",
                        SectionName = $"PL{thickMm:0}x{wMm:0}x{lMm:0}",
                        ShapeTypeName = "钢板",
                        Material = string.IsNullOrWhiteSpace(material) ? "Q235B" : material,
                        Count = plateCnt,
                        SingleLengthMm = Math.Round(lMm, 0),
                        UnitWeightKgPerM = Math.Round(singleWeight / Math.Max(lMm * 0.001, 0.01), 3),
                        TotalWeightKg = Math.Round(singleWeight * plateCnt, 2),
                        TotalSurfaceAreaM2 = Math.Round(area * plateCnt, 3)
                    });
                }
            }
        }
    }
}
