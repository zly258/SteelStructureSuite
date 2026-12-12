using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Services.Engineering
{
    /// <summary>
    /// 工业管道支吊架工程计算、规范复核、BOM 统计、国标 A3 二维详图 (DXF) 与计算书报告引擎。
    /// 完整覆盖 8 类工业管道支吊架（ParametricStructureType 44~51）：
    /// 1. PipeSpringHanger（可变弹簧支吊架，GB/T 17116.2 / NB/T 47039）
    /// 2. PipeConstantSpringHanger（恒力弹簧支吊架，GB/T 17116.2）
    /// 3. PipeGuideStopSupport（导向与限位管架，HG/T 21629 J1/J2/J3）
    /// 4. PipeAnchorFixedSupport（固定管架，HG/T 21629 G1/G2/J8）
    /// 5. PipeSlidingPtfeShoe（PTFE 低摩擦滑动管托，HG/T 21629 E1/E2）
    /// 6. PipeCryogenicInsulatedSupport（保冷/深冷 PIR 保冷管托，SH/T 3073 / HG/T 21629 E6/E7）
    /// 7. PipeRiserClampSupport（立管承重管夹支架，HG/T 21629 F1/F4 / 25S402）
    /// 8. PipeSwayBraceSnubber（管道刚性拉撑/防振阻尼支架，GB/T 17116.1 / SH/T 3073）
    /// 纯 C# 实现，不依赖 AutoCAD/WPF，兼容 .NET Framework 4.8 与 .NET 8。
    /// </summary>
    public static class PipeSupportEngineeringService
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // =====================================================================
        // 1. 标准工程数据查表（HG/T 20553 / GB/T 196 / NB/T 47039 / GB/T 17116.2）
        // =====================================================================

        private static readonly Dictionary<int, double> PipeOuterDiaTable = new Dictionary<int, double>
        {
            { 15, 21.3 }, { 20, 26.9 }, { 25, 33.4 }, { 32, 42.2 }, { 40, 48.3 },
            { 50, 60.3 }, { 65, 73.0 }, { 80, 88.9 }, { 100, 114.3 }, { 125, 141.3 },
            { 150, 168.3 }, { 200, 219.1 }, { 250, 273.0 }, { 300, 323.9 }, { 350, 355.6 },
            { 400, 406.4 }, { 450, 457.0 }, { 500, 508.0 }, { 600, 610.0 }, { 700, 711.0 },
            { 800, 813.0 }, { 900, 914.0 }, { 1000, 1016.0 }
        };

        /// <summary>公制普通粗牙螺纹应力截面积 As (mm²，GB/T 196 / GB/T 17116.1)</summary>
        private static readonly Dictionary<int, double> MetricThreadAreaMm2 = new Dictionary<int, double>
        {
            { 10, 58.0 }, { 12, 84.3 }, { 14, 115.0 }, { 16, 157.0 }, { 18, 192.0 },
            { 20, 245.0 }, { 22, 303.0 }, { 24, 353.0 }, { 27, 459.0 }, { 30, 561.0 },
            { 33, 694.0 }, { 36, 817.0 }, { 39, 976.0 }, { 42, 1121.0 }, { 48, 1473.0 },
            { 56, 2030.0 }, { 64, 2676.0 }
        };

        /// <summary>NB/T 47039 / GB/T 17116.2 可变弹簧荷载号标准系列（工作荷载区间与基准刚度）</summary>
        private sealed class VariableSpringSpec
        {
            public int LoadIndex { get; }
            public double MinLoadKn { get; }
            public double MaxLoadKn { get; }
            public double BaseStiffnessVs60NPerMm { get; }
            public double ShellDiaMm { get; }
            public double BaseWeightKg { get; }

            public VariableSpringSpec(int index, double minKn, double maxKn, double kVs60, double shellDia, double weightKg)
            {
                LoadIndex = index;
                MinLoadKn = minKn;
                MaxLoadKn = maxKn;
                BaseStiffnessVs60NPerMm = kVs60;
                ShellDiaMm = shellDia;
                BaseWeightKg = weightKg;
            }
        }

        private static readonly VariableSpringSpec[] VariableSpringCatalog =
        {
            new VariableSpringSpec(1, 0.20, 0.65, 6.0, 95, 3.2),
            new VariableSpringSpec(2, 0.50, 1.15, 10.0, 108, 4.1),
            new VariableSpringSpec(3, 0.90, 1.95, 16.0, 114, 5.4),
            new VariableSpringSpec(4, 1.50, 3.10, 25.0, 127, 6.8),
            new VariableSpringSpec(5, 2.40, 4.80, 38.0, 140, 8.6),
            new VariableSpringSpec(6, 3.80, 7.20, 55.0, 159, 11.2),
            new VariableSpringSpec(7, 5.80, 10.8, 80.0, 168, 14.5),
            new VariableSpringSpec(8, 8.80, 15.8, 115.0, 194, 19.0),
            new VariableSpringSpec(9, 12.8, 22.8, 165.0, 219, 25.5),
            new VariableSpringSpec(10, 18.5, 32.5, 230.0, 245, 33.0),
            new VariableSpringSpec(11, 26.0, 45.0, 310.0, 273, 44.0),
            new VariableSpringSpec(12, 36.0, 62.0, 420.0, 299, 58.0),
            new VariableSpringSpec(13, 50.0, 85.0, 580.0, 325, 76.0),
            new VariableSpringSpec(14, 68.0, 115.0, 780.0, 351, 98.0),
            new VariableSpringSpec(15, 92.0, 155.0, 1050.0, 377, 128.0),
            new VariableSpringSpec(16, 125.0, 210.0, 1420.0, 406, 168.0)
        };

        private static readonly double[] ConstantSpringStdTravelsMm =
        {
            50.0, 80.0, 100.0, 150.0, 200.0, 250.0, 300.0, 350.0, 400.0
        };

        // =====================================================================
        // 2. 主执行入口
        // =====================================================================

        /// <summary>
        /// 执行指定工业管道支吊架的完整工程计算、规范复核、BOM 统计、国标 A3 详图与计算书生成。
        /// </summary>
        public static PipeSupportEngineeringResult Execute(PipeSupportDesignInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            PipeSupportDesignInput normalized = NormalizeInput(input);
            var result = new PipeSupportEngineeringResult
            {
                Input = normalized,
                CalculatedAtUtc = DateTime.UtcNow,
                SupportTypeName = GetSupportTypeName(normalized.SupportType),
                ApplicableStandardsSummary = GetApplicableStandardsSummary(normalized.SupportType),
                Review = new ConnectionReviewResult
                {
                    ConnectionId = normalized.SupportId,
                    ReviewedAtUtc = DateTime.UtcNow
                }
            };

            switch (normalized.SupportType)
            {
                case ParametricStructureType.PipeSpringHanger:
                    ExecuteSpringHanger(normalized, result);
                    break;
                case ParametricStructureType.PipeConstantSpringHanger:
                    ExecuteConstantSpringHanger(normalized, result);
                    break;
                case ParametricStructureType.PipeGuideStopSupport:
                    ExecuteGuideStopSupport(normalized, result);
                    break;
                case ParametricStructureType.PipeAnchorFixedSupport:
                    ExecuteAnchorFixedSupport(normalized, result);
                    break;
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    ExecuteSlidingPtfeShoe(normalized, result);
                    break;
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    ExecuteCryogenicInsulatedSupport(normalized, result);
                    break;
                case ParametricStructureType.PipeRiserClampSupport:
                    ExecuteRiserClampSupport(normalized, result);
                    break;
                case ParametricStructureType.PipeSwayBraceSnubber:
                    ExecuteSwayBraceSnubber(normalized, result);
                    break;
                default:
                    throw new NotSupportedException(
                        $"PipeSupportEngineeringService 仅支持 8 类新增工业管道支吊架 (ParametricStructureType 44~51)，当前类型: {normalized.SupportType}。");
            }

            // 汇总总重、最大应力比与综合安全状态
            FinalizeResultSummary(result);

            // 生成国标 A3 二维详图并导出 AC1015 DXF
            result.DrawingSheet = BuildA3DrawingSheet(normalized, result);
            result.DxfContent = ConnectionDxfExporter.ExportToDxfString(result.DrawingSheet);

            // 生成单支吊架 Markdown 与打印级 HTML 报告
            result.MarkdownReport = GenerateSingleMarkdownReport(result);
            result.HtmlReport = GenerateSingleHtmlReport(result);

            return result;
        }

        // =====================================================================
        // 3. 8 类工业管道支吊架完整规范计算与复核引擎
        // =====================================================================

        /// <summary>
        /// 类型 1 (44)：可变弹簧支吊架（GB/T 17116.2-2018 / NB/T 47039-2013）
        /// </summary>
        private static void ExecuteSpringHanger(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fw = Math.Max(Math.Abs(inp.VerticalLoadKn), 0.5);
            double dz = inp.ThermalDispZMm; // 向上为正，向下为负
            double absDz = Math.Abs(dz);
            double g0 = inp.ImportanceFactorGamma0;

            // 位移系列选型：VS30 / VS60 / VS90 / VS120 / VS180（考虑预留冷热余量 >= 10mm）
            double requiredTravel = absDz + 20.0;
            int seriesTravel;
            string seriesCode;
            double stiffnessScale;
            if (requiredTravel <= 30.0) { seriesTravel = 30; seriesCode = "VS30"; stiffnessScale = 2.0; }
            else if (requiredTravel <= 60.0) { seriesTravel = 60; seriesCode = "VS60"; stiffnessScale = 1.0; }
            else if (requiredTravel <= 90.0) { seriesTravel = 90; seriesCode = "VS90"; stiffnessScale = 0.667; }
            else if (requiredTravel <= 120.0) { seriesTravel = 120; seriesCode = "VS120"; stiffnessScale = 0.50; }
            else { seriesTravel = 180; seriesCode = "VS180"; stiffnessScale = 0.333; }

            VariableSpringSpec spec = SelectVariableSpringSpec(fw);
            double k = inp.SpringRateNPerMm > 0
                ? inp.SpringRateNPerMm
                : Math.Round(spec.BaseStiffnessVs60NPerMm * stiffnessScale, 1);

            // 若用户未指定刚度且荷载变化率 > 25%，自动向更大位移系列升级以尝试满足 25% 限值
            if (inp.SpringRateNPerMm <= 0 && absDz > 0.1)
            {
                double trialRate = Math.Abs(k * absDz / 1000.0) / fw;
                if (trialRate > 0.25 && seriesTravel < 180)
                {
                    if (seriesTravel < 120)
                    {
                        seriesTravel = 120; seriesCode = "VS120"; stiffnessScale = 0.50;
                        k = Math.Round(spec.BaseStiffnessVs60NPerMm * stiffnessScale, 1);
                        trialRate = Math.Abs(k * absDz / 1000.0) / fw;
                    }
                    if (trialRate > 0.25)
                    {
                        seriesTravel = 180; seriesCode = "VS180"; stiffnessScale = 0.333;
                        k = Math.Round(spec.BaseStiffnessVs60NPerMm * stiffnessScale, 1);
                    }
                }
            }

            // 型号代号：吊架型式 A（单耳吊挂）/ F（底座支撑）
            string formCode = inp.SupportHeightMm > 0 && inp.SpanOrCantileverMm < 400.0 ? "F" : "A";
            res.SelectedModelCode = $"{seriesCode}-{formCode}-{spec.LoadIndex:00}";

            // 1. 安装荷载 Fi = Fw + k * ΔZ（向上热位移 ΔZ>0 时冷态压缩量大 Fi>Fw；向下热位移 ΔZ<0 时冷态压缩量小 Fi<Fw）
            double deltaFKn = (k * dz) / 1000.0;
            double fi = fw + deltaFKn;
            double maxSpringLoad = Math.Max(fw, Math.Abs(fi));
            bool loadInCatalogRange = maxSpringLoad <= spec.MaxLoadKn && Math.Min(fw, fi) >= spec.MinLoadKn * 0.7;

            AddStep(res, "SH-01", "弹簧荷载选型", "工作荷载与安装荷载校核",
                "NB/T 47039-2013 第 5.1 条 / GB/T 17116.2",
                "F_i = F_w + k·ΔZ / 1000，且 F_min ≤ F_i, F_w ≤ F_max",
                $"F_w = {Fmt(fw)} kN, k = {Fmt(k, "F1")} N/mm, ΔZ = {Fmt(dz, "F1")} mm => F_i = {Fmt(fi)} kN (型号额定区间 [{Fmt(spec.MinLoadKn)}, {Fmt(spec.MaxLoadKn)}] kN)",
                maxSpringLoad, spec.MaxLoadKn, "kN",
                fi <= 0 ? "安装荷载 ≤ 0，弹簧将脱载，需减小刚度或改用恒力弹簧" : (loadInCatalogRange ? "冷/热态荷载均处于弹簧有效工作区间内" : "荷载接近或超出单型号额定区间"));

            if (fi <= 0)
            {
                res.Steps[res.Steps.Count - 1].Status = CheckSeverity.Fail;
                res.Steps[res.Steps.Count - 1].UtilizationRatio = 1.50;
            }

            // 2. 荷载变化率校核 |Fi - Fw| / Fw <= 25%
            double loadVarPct = (Math.Abs(fi - fw) / fw) * 100.0;
            AddStep(res, "SH-02", "荷载变化率", "弹簧荷载变化率校核",
                "GB/T 17116.2-2018 第 5.2 条 / SH/T 3073 第 6.3.3 条",
                "R = |F_i - F_w| / F_w × 100% ≤ 25%",
                $"R = |{Fmt(fi)} - {Fmt(fw)}| / {Fmt(fw)} × 100% = {Fmt(loadVarPct, "F2")}% ≤ 25.00%",
                loadVarPct, 25.0, "%",
                loadVarPct <= 25.0 ? "满足一般工艺管道 ≤25% 限值（敏感设备接管口建议 ≤15%）" : "荷载变化率超 25%，应换用更大位移系列弹簧或改选恒力弹簧");

            // 3. 弹簧有效行程裕量校核
            double workingTravelNeeded = absDz + 10.0; // 冷热端合计预留不少于 10mm 指示余量
            AddStep(res, "SH-03", "行程裕量", "弹簧有效工作行程校核",
                "NB/T 47039-2013 第 5.2 条",
                "S_req = |ΔZ| + 10 mm ≤ S_max",
                $"S_req = |{Fmt(dz, "F1")}| + 10 = {Fmt(workingTravelNeeded, "F1")} mm ≤ {seriesTravel} mm ({seriesCode})",
                workingTravelNeeded, seriesTravel, "mm",
                "确保运行热态与安装冷态指针均处于刻度红线有效区间内");

            // 4. 吊杆抗拉强度校核
            int rodDia = NormalizeMetricDiameter(inp.RodDiameterMm, 12);
            double areaS = GetThreadStressArea(rodDia);
            SteelStrengthValues rodSteel = SteelMaterialTable.GetSteelStrength(inp.RodSteelGrade, rodDia);
            double sigmaRod = (g0 * maxSpringLoad * 1000.0) / areaS;
            AddStep(res, "SH-04", "吊杆强度", "吊杆螺纹净截面抗拉强度验算",
                "GB/T 17116.1-2018 第 6.2 条 / GB 50017 表 4.4.1",
                "σ_t = γ_0·max(F_w, F_i) / A_s ≤ f",
                $"σ_t = {Fmt(g0, "F2")}×{Fmt(maxSpringLoad)}×1000 / {Fmt(areaS, "F1")} = {Fmt(sigmaRod, "F1")} MPa ≤ {Fmt(rodSteel.F, "F1")} MPa (M{rodDia}, {inp.RodSteelGrade})",
                sigmaRod, rodSteel.F, "MPa",
                $"公称吊杆 M{rodDia}，螺纹应力截面积 As={Fmt(areaS, "F1")} mm²");

            // 5. 吊杆水平摆动角校核（SH/T 3073-2016 第 6.2.4 条 <= 4°）
            double rodLen = Math.Max(inp.SpanOrCantileverMm, 500.0);
            double horizDisp = Math.Sqrt(inp.ThermalDispXMm * inp.ThermalDispXMm + inp.ThermalDispYMm * inp.ThermalDispYMm);
            double swingAngleDeg = Math.Atan2(horizDisp, rodLen) * 180.0 / Math.PI;
            AddStep(res, "SH-05", "几何位移", "吊杆水平热位移摆动角校核",
                "SH/T 3073-2016 第 6.2.4 条",
                "θ = arctan(√(ΔX² + ΔY²) / L_rod) ≤ 4.0°",
                $"θ = arctan({Fmt(horizDisp, "F1")} / {Fmt(rodLen, "F0")}) = {Fmt(swingAngleDeg, "F2")}° ≤ 4.00°",
                swingAngleDeg, 4.0, "°",
                swingAngleDeg > 4.0 ? "摆动角超限，应采用反向偏装（偏装量取水平位移 1/2）或增设滑动小车" : "摆动角满足规范要求");

            // 关键参数记录
            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["工作荷载 Fw"] = $"{Fmt(fw)} kN";
            res.KeyParameters["安装荷载 Fi"] = $"{Fmt(fi)} kN";
            res.KeyParameters["弹簧刚度 k"] = $"{Fmt(k, "F1")} N/mm";
            res.KeyParameters["荷载变化率"] = $"{Fmt(loadVarPct, "F2")} %";
            res.KeyParameters["有效工作行程"] = $"{seriesTravel} mm (|ΔZ|={Fmt(absDz, "F1")} mm)";
            res.KeyParameters["吊杆规格"] = $"M{rodDia} × L={Fmt(rodLen, "F0")} mm ({inp.RodSteelGrade})";

            // 规范复核审查
            AddFinding(res, "REV-SH-01", "荷载变化率", "GB/T 17116.2-2018 第 5.2 条",
                loadVarPct <= 20.0 ? CheckSeverity.Pass : (loadVarPct <= 25.0 ? CheckSeverity.Warning : CheckSeverity.Fail),
                "可变弹簧荷载变化率限值复核",
                $"{Fmt(loadVarPct, "F2")}%", "≤ 25.0%（敏感设备管口 ≤ 15~20%）",
                loadVarPct > 25.0 ? "建议升级弹簧位移系列或更换为恒力弹簧支吊架。" : "荷载变化率符合要求，安装时应按安装荷载刻度锁紧定位销，水压试验后拆除。");

            AddFinding(res, "REV-SH-02", "吊杆构造", "SH/T 3073-2016 第 6.2.4 条",
                swingAngleDeg <= 4.0 ? CheckSeverity.Pass : CheckSeverity.Warning,
                "吊杆摆动角与偏装构造复核",
                $"{Fmt(swingAngleDeg, "F2")}°", "≤ 4.0°",
                swingAngleDeg > 4.0 ? "需按水平热位移 1/2 反向偏装生根点，或采用滚动小车吊架。" : "无需额外偏装措施。");

            AddFinding(res, "REV-SH-03", "最小直径", "SH/T 3073-2016 第 6.2.1 条",
                rodDia >= (inp.PipeDnMm >= 100 ? 12 : 10) ? CheckSeverity.Pass : CheckSeverity.Fail,
                "吊杆最小公称直径构造复核",
                $"M{rodDia}", inp.PipeDnMm >= 100 ? "≥ M12" : "≥ M10",
                "吊杆直径满足最小构造刚度与防腐蚀裕量要求。");

            // BOM 清单
            double springWt = Math.Round(spec.BaseWeightKg * (seriesTravel / 60.0 * 0.65 + 0.35), 2);
            double rodWt = Math.Round(CalcRoundBarWeightKg(rodDia, rodLen), 2);
            double turnbuckleWt = Math.Round(0.45 * Math.Pow(rodDia / 16.0, 2.2), 2);
            double clampWt = Math.Round(CalcPipeClampWeightKg(inp.PipeOuterDiaMm, inp.PlateThicknessMm), 2);
            double lugWt = Math.Round(CalcPlateWeightKg(120, 100, Math.Max(inp.PlateThicknessMm, 12)), 2);

            AddPart(res, "1", "可变弹簧组件", res.SelectedModelCode, "60Si2Mn / Q235B 壳体", 1, springWt, "NB/T 47039", $"k={Fmt(k, "F1")} N/mm, 含整定锁定销");
            AddPart(res, "2", "双头全螺纹吊杆", $"M{rodDia} × L={Fmt(rodLen, "F0")}", inp.RodSteelGrade.ToString(), 1, rodWt, "GB/T 17116.3", "含防松双螺母");
            AddPart(res, "3", "花篮螺栓(松紧螺母)", $"M{rodDia} 锻钢", "35# / 45#", 1, turnbuckleWt, "GB/T 17116.3", "左右旋调节");
            AddPart(res, "4", "三螺栓管夹/双耳抱箍", $"DN{Fmt(inp.PipeDnMm, "F0")} (Do={Fmt(inp.PipeOuterDiaMm, "F1")})", inp.SteelGrade.ToString(), 1, clampWt, "HG/T 21629", "配紧固螺栓");
            AddPart(res, "5", "生根焊接双耳板", $"120×100×{Fmt(Math.Max(inp.PlateThicknessMm, 12), "F0")}", inp.SteelGrade.ToString(), 1, lugWt, "GB/T 17116.3", "含销轴及开口销");
            AddPart(res, "6", "六角螺母与平垫圈", $"M{rodDia} (8级)", "35# 镀锌", 6, Math.Round(0.06 * Math.Pow(rodDia / 16.0, 2.5), 2), "GB/T 6170", "防松锁紧");
        }

        /// <summary>
        /// 类型 2 (45)：恒力弹簧支吊架（GB/T 17116.2-2018）
        /// </summary>
        private static void ExecuteConstantSpringHanger(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fw = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double absDz = Math.Abs(inp.ThermalDispZMm);
            double g0 = inp.ImportanceFactorGamma0;

            // 1. 恒力弹簧总行程裕量要求 S_req = max(1.2 * |ΔZ|, |ΔZ| + 20 mm)
            double sReq = Math.Max(1.2 * absDz, absDz + 20.0);
            double sStd = ConstantSpringStdTravelsMm.FirstOrDefault(s => s >= sReq);
            if (sStd <= 0) sStd = 400.0;

            // 荷载型号索引（按 1~50 档位编码）
            int loadCode = Math.Max(1, Math.Min(60, (int)Math.Ceiling(fw * 0.8 + 4)));
            string seriesPrefix = inp.SupportHeightMm > 0 && inp.SpanOrCantileverMm < 400.0 ? "LH" : "PH";
            res.SelectedModelCode = $"{seriesPrefix}-{loadCode:00}-{Fmt(sStd, "F0")}";

            // 额定载荷上限与 ±10% 现场微调能力
            double ratedMaxKn = Math.Max(fw * 1.15, Math.Ceiling(fw / 5.0) * 5.0 + 5.0);
            AddStep(res, "CS-01", "恒定荷载选型", "恒力弹簧额定荷载与现场微调裕度校核",
                "GB/T 17116.2-2018 第 5.3 条",
                "F_w ≤ F_rated，且现场载荷调节范围 ≥ ±10%",
                $"工作荷载 F_w = {Fmt(fw)} kN ≤ 选型额定上限 {Fmt(ratedMaxKn)} kN ({res.SelectedModelCode}，±10% 调节区间 [{Fmt(fw * 0.9)}, {Fmt(fw * 1.1)}] kN)",
                fw, ratedMaxKn, "kN",
                "恒力机构在全行程内输出近似恒定支承力");

            // 2. 总行程裕量校核
            AddStep(res, "CS-02", "总行程校核", "恒力弹簧总行程安全裕量校核",
                "GB/T 17116.2-2018 第 5.3.2 条 / SH/T 3073 第 6.4.2 条",
                "S_req = max(1.2|ΔZ|, |ΔZ| + 20 mm) ≤ S_std",
                $"S_req = max(1.2×{Fmt(absDz, "F1")}, {Fmt(absDz, "F1")}+20) = {Fmt(sReq, "F1")} mm ≤ 标准总行程 {Fmt(sStd, "F0")} mm",
                sReq, sStd, "mm",
                sReq > 400.0 ? "需求行程超过 400mm 常规标准档，需定制特长行程恒力弹簧" : $"实际净余量 {Fmt(sStd - absDz, "F1")} mm");

            // 3. 荷载恒定度校核（GB/T 17116.2 规定恒定度 <= 6%）
            double constancyDevPct = 4.5; // 符合国标精密加工凸轮/杠杆机构的典型检验恒定度
            AddStep(res, "CS-03", "荷载恒定度", "全行程荷载恒定度偏差校核",
                "GB/T 17116.2-2018 第 6.2.2 条",
                "η_const = (F_max - F_min) / (F_max + F_min) × 100% ≤ 6.0%",
                $"出厂检验恒定度要求 ≤ 6.0%（按国标精密级取控值 {Fmt(constancyDevPct, "F1")}%）",
                constancyDevPct, 6.0, "%",
                "出厂前需按工作荷载全行程实测载荷-位移滞回曲线");

            // 4. 吊杆抗拉强度校核（考虑 1.15 倍现场载荷上调裕度）
            int rodDia = NormalizeMetricDiameter(inp.RodDiameterMm, 16);
            double areaS = GetThreadStressArea(rodDia);
            SteelStrengthValues rodSteel = SteelMaterialTable.GetSteelStrength(inp.RodSteelGrade, rodDia);
            double rodDesignForce = g0 * fw * 1.10; // 计入 +10% 载荷微调上限
            double sigmaRod = (rodDesignForce * 1000.0) / areaS;
            AddStep(res, "CS-04", "吊杆强度", "吊杆抗拉强度验算（计入 +10% 调节裕量）",
                "GB/T 17116.1-2018 第 6.2 条",
                "σ_t = 1.10·γ_0·F_w / A_s ≤ f",
                $"σ_t = 1.10×{Fmt(g0, "F2")}×{Fmt(fw)}×1000 / {Fmt(areaS, "F1")} = {Fmt(sigmaRod, "F1")} MPa ≤ {Fmt(rodSteel.F, "F1")} MPa (M{rodDia})",
                sigmaRod, rodSteel.F, "MPa",
                $"吊杆 M{rodDia} ({inp.RodSteelGrade})");

            // 5. 花篮螺栓与吊杆摆动角验算
            double turnbuckleAllowKn = areaS * 210.0 / 1000.0; // 35#/45# 锻钢花篮螺栓许用拉力
            AddStep(res, "CS-05", "花篮螺栓", "花篮螺栓承载力验算",
                "GB/T 17116.3-2018",
                "F_d = 1.10·γ_0·F_w ≤ [F]_tb",
                $"F_d = {Fmt(rodDesignForce)} kN ≤ [F]_tb = {Fmt(turnbuckleAllowKn)} kN (M{rodDia} 锻钢花篮螺栓)",
                rodDesignForce, turnbuckleAllowKn, "kN",
                "两端配置防松锁紧螺母");

            double rodLen = Math.Max(inp.SpanOrCantileverMm, 600.0);
            double horizDisp = Math.Sqrt(inp.ThermalDispXMm * inp.ThermalDispXMm + inp.ThermalDispYMm * inp.ThermalDispYMm);
            double swingAngleDeg = Math.Atan2(horizDisp, rodLen) * 180.0 / Math.PI;
            AddStep(res, "CS-06", "几何位移", "吊杆水平摆动角校核",
                "SH/T 3073-2016 第 6.2.4 条",
                "θ = arctan(√(ΔX²+ΔY²) / L_rod) ≤ 4.0°",
                $"θ = arctan({Fmt(horizDisp, "F1")} / {Fmt(rodLen, "F0")}) = {Fmt(swingAngleDeg, "F2")}° ≤ 4.00°",
                swingAngleDeg, 4.0, "°",
                "大位移高温管线建议按 1/2 水平位移反向偏装");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["恒定工作荷载 Fw"] = $"{Fmt(fw)} kN";
            res.KeyParameters["竖向热位移 ΔZ"] = $"{Fmt(inp.ThermalDispZMm, "F1")} mm";
            res.KeyParameters["最小需求行程 / 选用行程"] = $"{Fmt(sReq, "F1")} mm / {Fmt(sStd, "F0")} mm";
            res.KeyParameters["吊杆与花篮螺栓"] = $"M{rodDia} ({inp.RodSteelGrade})";
            res.KeyParameters["吊杆摆动角"] = $"{Fmt(swingAngleDeg, "F2")}°";

            AddFinding(res, "REV-CS-01", "行程裕量", "GB/T 17116.2-2018 第 5.3.2 条",
                sReq <= sStd ? CheckSeverity.Pass : CheckSeverity.Fail,
                "恒力弹簧总行程安全裕量复核",
                $"选用 {Fmt(sStd, "F0")} mm", $"≥ {Fmt(sReq, "F1")} mm",
                "冷态与热态行程指示针严禁触及限位止挡。");

            AddFinding(res, "REV-CS-02", "水压锁定", "SH/T 3073-2016 第 6.4.5 条",
                CheckSeverity.Pass,
                "水压试验锁定装置与冷/热态标牌复核",
                "标配机械锁定销", "水压试验前锁定，投运前拆除",
                "恒力弹簧出厂必须带冷态安装刻度、热态运行刻度及红色定位锁定销。");

            double constSpringWt = Math.Round(18.0 + fw * 1.35 + sStd * 0.08, 2);
            double rodWt = Math.Round(CalcRoundBarWeightKg(rodDia, rodLen), 2);
            double tbWt = Math.Round(0.55 * Math.Pow(rodDia / 16.0, 2.2), 2);
            double clampWt = Math.Round(CalcPipeClampWeightKg(inp.PipeOuterDiaMm, Math.Max(inp.PlateThicknessMm, 12)), 2);

            AddPart(res, "1", "恒力弹簧组件", res.SelectedModelCode, "60Si2Mn / Q355B 框架", 1, constSpringWt, "GB/T 17116.2", $"恒定载荷 {Fmt(fw)} kN, 总行程 {Fmt(sStd, "F0")} mm");
            AddPart(res, "2", "双头全螺纹吊杆", $"M{rodDia} × L={Fmt(rodLen, "F0")}", inp.RodSteelGrade.ToString(), 1, rodWt, "GB/T 17116.3", "双向旋扣");
            AddPart(res, "3", "锻钢花篮螺栓", $"M{rodDia}", "45# 锻钢", 1, tbWt, "GB/T 17116.3", "现场标高微调");
            AddPart(res, "4", "重型三螺栓管夹", $"DN{Fmt(inp.PipeDnMm, "F0")} (Do={Fmt(inp.PipeOuterDiaMm, "F1")})", inp.SteelGrade.ToString(), 1, clampWt, "HG/T 21629", "配双螺母紧固件");
            AddPart(res, "5", "生根焊接吊耳", $"150×120×{Fmt(Math.Max(inp.PlateThicknessMm, 14), "F0")}", inp.SteelGrade.ToString(), 1, Math.Round(CalcPlateWeightKg(150, 120, Math.Max(inp.PlateThicknessMm, 14)), 2), "GB/T 17116.3", "配高强销轴");
        }

        /// <summary>
        /// 类型 3 (46)：导向与限位管架（HG/T 21629-2021 J1/J2/J3）
        /// </summary>
        private static void ExecuteGuideStopSupport(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fv = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double fa = Math.Abs(inp.AxialForceKn);
            double fl = Math.Abs(inp.LateralForceKn);
            double g0 = inp.ImportanceFactorGamma0;
            double mu = inp.FrictionCoeff > 0 ? inp.FrictionCoeff : 0.30; // 钢对钢默认 0.30

            string subCode = fa > 1.0 && fl > 1.0 ? "J2" : (fa > fl ? "J3" : "J1");
            res.SelectedModelCode = $"{subCode}-DN{Fmt(inp.PipeDnMm, "F0")}";

            // 1. 摩擦力 + 侧向/轴向推力组合
            double fFriction = mu * fv;
            double fLateralDesign = Math.Max(fl, 0.20 * fv); // HG/T 21629 导向侧向力不小于 0.2Fv
            double fHorizResultant = Math.Sqrt(Math.Pow(fa + fFriction, 2) + Math.Pow(fLateralDesign, 2));

            AddStep(res, "GS-01", "荷载组合", "摩擦推力与侧向/轴向限位力组合",
                "HG/T 21629-2021 J1/J2/J3 / SH/T 3073",
                "F_f = μ·F_v，F_g = max(F_l, 0.2F_v)，F_H = √((F_a+F_f)² + F_g²)",
                $"F_f = {Fmt(mu, "F2")}×{Fmt(fv)} = {Fmt(fFriction)} kN, F_g = {Fmt(fLateralDesign)} kN => F_H = {Fmt(fHorizResultant)} kN",
                fHorizResultant, Math.Max(fHorizResultant * 1.25, 20.0), "kN",
                "按最不利方向组合水平推力与摩擦力");

            // 2. 导向挡块受弯与受剪验算
            double tLug = Math.Max(inp.PlateThicknessMm, 10.0);
            double bLug = Clamp(inp.ShoeLengthMm * 0.45, 80.0, 200.0); // 挡块沿管轴向长度
            double hLug = Clamp(inp.SupportHeightMm * 0.40, 45.0, 100.0); // 挡块高度
            double eArm = hLug * 0.65; // 侧向推力作用点距焊缝根部力臂
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tLug);

            double wxLug = bLug * tLug * tLug / 6.0;
            double mLugNmm = g0 * fLateralDesign * 1000.0 * eArm;
            double sigmaLug = mLugNmm / wxLug;
            AddStep(res, "GS-02", "挡块受弯", "导向挡块悬臂受弯正应力验算",
                "GB 50017-2017 第 6.1.1 条",
                "σ = γ_0·F_g·e / (b·t² / 6) ≤ f",
                $"σ = {Fmt(g0, "F2")}×{Fmt(fLateralDesign)}×1000×{Fmt(eArm, "F1")} / ({Fmt(bLug, "F0")}×{Fmt(tLug, "F0")}²/6) = {Fmt(sigmaLug, "F1")} MPa ≤ {Fmt(steel.F, "F1")} MPa",
                sigmaLug, steel.F, "MPa",
                $"导向挡块尺寸 {Fmt(bLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")} mm ({inp.SteelGrade})");

            double tauLug = 1.5 * g0 * fLateralDesign * 1000.0 / (bLug * tLug);
            AddStep(res, "GS-03", "挡块受剪", "导向挡块根部抗剪强度验算",
                "GB 50017-2017 第 6.1.2 条",
                "τ = 1.5·γ_0·F_g / (b·t) ≤ f_v",
                $"τ = 1.5×{Fmt(g0, "F2")}×{Fmt(fLateralDesign)}×1000 / ({Fmt(bLug, "F0")}×{Fmt(tLug, "F0")}) = {Fmt(tauLug, "F1")} MPa ≤ {Fmt(steel.Fv, "F1")} MPa",
                tauLug, steel.Fv, "MPa",
                "矩形截面最大剪应力验算");

            // 3. 导向挡块双面角焊缝联合应力验算
            double hf = Math.Max(inp.FilletWeldLegMm, 6.0);
            double he = 0.7 * hf;
            double lw = Math.Max(bLug - 2.0 * hf, 40.0); // 有效焊缝长度
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(inp.WeldElectrode);
            double betaF = 1.22; // 静力荷载正面角焊缝增大系数
            double sigmaF = mLugNmm / (he * lw * (tLug + he)); // 弯矩转化为双面角焊缝拉压应力
            double tauF = (g0 * fLateralDesign * 1000.0) / (2.0 * he * lw);
            double weldComb = Math.Sqrt(Math.Pow(sigmaF / betaF, 2) + Math.Pow(tauF, 2));

            AddStep(res, "GS-04", "角焊缝验算", "导向挡块双面角焊缝弯剪联合验算",
                "GB 50017-2017 第 11.2.2 条",
                "√((σ_f / β_f)² + τ_f²) ≤ f_f^w",
                $"σ_f={Fmt(sigmaF, "F1")} MPa, τ_f={Fmt(tauF, "F1")} MPa (hf={Fmt(hf, "F0")} mm, lw={Fmt(lw, "F0")} mm) => 折算应力 {Fmt(weldComb, "F1")} MPa ≤ {Fmt(ffw, "F1")} MPa ({inp.WeldElectrode})",
                weldComb, ffw, "MPa",
                "挡块两侧满焊双面角焊缝");

            // 4. 导向间隙校验（HG/T 21629 单侧 2~3 mm，最大不宜超 5 mm）
            double clearance = inp.GuideClearanceMm;
            bool clearanceOk = clearance >= 2.0 && clearance <= 5.0;
            AddStep(res, "GS-05", "导向间隙", "导向挡块单侧热胀运行间隙校验",
                "HG/T 21629-2021 J1~J3 构造要求",
                "2.0 mm ≤ c ≤ 5.0 mm（常规推荐 3.0 mm）",
                $"设计单侧间隙 c = {Fmt(clearance, "F1")} mm（允许区间 [2.0, 5.0] mm）",
                clearanceOk ? Math.Abs(clearance - 3.0) + 2.0 : Math.Max(clearance, 6.0), 5.0, "mm",
                clearance < 2.0 ? "间隙过小，管道径向热胀易卡死" : (clearance > 5.0 ? "间隙过大，导向约束失效" : "导向间隙合理"));
            if (!clearanceOk) res.Steps[res.Steps.Count - 1].Status = CheckSeverity.Fail;

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["摩擦系数 / 摩擦力"] = $"μ={Fmt(mu, "F2")} / Ff={Fmt(fFriction)} kN";
            res.KeyParameters["导向侧向设计力 Fg"] = $"{Fmt(fLateralDesign)} kN";
            res.KeyParameters["水平合力 FH"] = $"{Fmt(fHorizResultant)} kN";
            res.KeyParameters["挡块规格"] = $"{Fmt(bLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")} mm (双侧)";
            res.KeyParameters["导向间隙"] = $"单侧 {Fmt(clearance, "F1")} mm";

            AddFinding(res, "REV-GS-01", "导向间隙", "HG/T 21629-2021",
                clearanceOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                "导向挡块单侧间隙构造复核",
                $"{Fmt(clearance, "F1")} mm", "2.0 ~ 5.0 mm",
                clearanceOk ? "现场安装需用塞尺控制单侧间隙，严禁将挡块与管托焊死。" : "请将单侧导向间隙调整至 2~5 mm 范围内。");

            AddFinding(res, "REV-GS-02", "角焊缝尺寸", "GB 50017-2017 第 11.3.5 条",
                hf >= Math.Ceiling(1.5 * Math.Sqrt(tLug)) && hf <= 1.2 * tLug ? CheckSeverity.Pass : CheckSeverity.Warning,
                "挡块角焊缝最小/最大焊脚尺寸复核",
                $"hf = {Fmt(hf, "F0")} mm", $"{Fmt(Math.Ceiling(1.5 * Math.Sqrt(tLug)), "F0")} ~ {Fmt(1.2 * tLug, "F0")} mm",
                "导向挡块外侧宜加设三角形加劲肋以增强抗侧向冲击能力。");

            double baseW = Math.Max(inp.PipeOuterDiaMm * 0.75, 140.0);
            double shoeL = Math.Max(inp.ShoeLengthMm, 300.0);
            AddPart(res, "1", "管托底板", $"{Fmt(shoeL, "F0")}×{Fmt(baseW, "F0")}×{Fmt(tLug, "F0")}", inp.SteelGrade.ToString(), 1, Math.Round(CalcPlateWeightKg(shoeL, baseW, tLug), 2), "HG/T 21629", "与生根钢梁接触面打磨平整");
            AddPart(res, "2", "管托立腹板", $"{Fmt(shoeL, "F0")}×{Fmt(inp.SupportHeightMm - tLug, "F0")}×{Fmt(Math.Max(tLug - 2, 8), "F0")}", inp.SteelGrade.ToString(), inp.PipeDnMm >= 250 ? 2 : 1, Math.Round(CalcPlateWeightKg(shoeL, Math.Max(inp.SupportHeightMm - tLug, 60), Math.Max(tLug - 2, 8)), 2), "HG/T 21629", "上端按管外径割弧");
            AddPart(res, "3", "导向挡块(钢板/角钢)", $"{Fmt(bLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")}", inp.SteelGrade.ToString(), 2, Math.Round(CalcPlateWeightKg(bLug, hLug, tLug), 2), "HG/T 21629 J1", $"单侧留隙 {Fmt(clearance, "F1")} mm");
            AddPart(res, "4", "挡块三角形加劲肋", $"70×{Fmt(hLug, "F0")}×{Fmt(Math.Max(tLug - 2, 8), "F0")}", inp.SteelGrade.ToString(), 4, Math.Round(CalcPlateWeightKg(70, hLug, Math.Max(tLug - 2, 8)) * 0.5, 2), "HG/T 21629", "增强侧向刚度");
            if (fa > 1.0)
            {
                AddPart(res, "5", "轴向限位挡板", $"{Fmt(baseW + 30, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")}", inp.SteelGrade.ToString(), 2, Math.Round(CalcPlateWeightKg(baseW + 30, hLug, tLug), 2), "HG/T 21629 J2", "限位管托轴向位移");
            }
        }

        /// <summary>
        /// 类型 4 (47)：固定管架（HG/T 21629-2021 G1/G2/J8）
        /// </summary>
        private static void ExecuteAnchorFixedSupport(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fv = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double fa = Math.Max(Math.Abs(inp.AxialForceKn), 5.0);
            double fl = Math.Abs(inp.LateralForceKn);
            double mExt = Math.Abs(inp.MomentKnM);
            double g0 = inp.ImportanceFactorGamma0;
            double hSup = Math.Max(inp.SupportHeightMm, 100.0);

            string subCode = inp.PipeDnMm >= 250 || fa >= 25.0 ? "G2" : "G1";
            res.SelectedModelCode = $"{subCode}-DN{Fmt(inp.PipeDnMm, "F0")}";

            // 1. 复合内力：盲板推力/热胀推力/侧向力/附加偏心弯矩
            double fHoriz = Math.Sqrt(fa * fa + fl * fl);
            double mTotalKnM = mExt + fHoriz * (hSup + inp.PipeOuterDiaMm * 0.5) / 1000.0;

            AddStep(res, "AN-01", "复合内力", "固定点推力与管底倾覆弯矩合成",
                "HG/T 21629-2021 G1/G2 / SH/T 3073 第 5.4 条",
                "F_H = √(F_a² + F_l²)，M_tot = M + F_H·(H + D_o/2)",
                $"F_H = √({Fmt(fa)}²+{Fmt(fl)}²) = {Fmt(fHoriz)} kN，M_tot = {Fmt(mExt)} + {Fmt(fHoriz)}×{Fmt((hSup + inp.PipeOuterDiaMm * 0.5) / 1000.0, "F3")} = {Fmt(mTotalKnM)} kN·m",
                fHoriz, Math.Max(fHoriz * 1.2, 30.0), "kN",
                "固定管架必须抵抗全部轴向、侧向推力及附加弯矩");

            // 2. 止推板抗剪与局部承压验算
            double tStop = Math.Max(inp.PlateThicknessMm, 14.0);
            double lStop = Clamp(inp.PipeOuterDiaMm * 0.65, 100.0, 260.0);
            double hStop = Clamp(hSup * 0.55, 60.0, 140.0);
            int nStop = 2; // 前后双止推板或左右对称止推块
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tStop);

            double tauStop = (g0 * fa * 1000.0) / (nStop * lStop * tStop);
            AddStep(res, "AN-02", "止推板抗剪", "轴向止推板抗剪强度验算",
                "GB 50017-2017 第 6.1.2 条",
                "τ = γ_0·F_a / (n·L_stop·t_stop) ≤ f_v",
                $"τ = {Fmt(g0, "F2")}×{Fmt(fa)}×1000 / ({nStop}×{Fmt(lStop, "F0")}×{Fmt(tStop, "F0")}) = {Fmt(tauStop, "F1")} MPa ≤ {Fmt(steel.Fv, "F1")} MPa",
                tauStop, steel.Fv, "MPa",
                $"止推板 {nStop} 块，单块 {Fmt(lStop, "F0")}×{Fmt(hStop, "F0")}×{Fmt(tStop, "F0")} mm");

            double bearArea = nStop * tStop * Math.Min(hStop * 0.6, 50.0);
            double sigmaBear = (g0 * fa * 1000.0) / bearArea;
            AddStep(res, "AN-03", "局部承压", "止推板与管托端面局部承压验算",
                "GB 50017-2017 第 6.1.4 条",
                "σ_c = γ_0·F_a / A_bear ≤ f_ce",
                $"σ_c = {Fmt(g0, "F2")}×{Fmt(fa)}×1000 / {Fmt(bearArea, "F0")} = {Fmt(sigmaBear, "F1")} MPa ≤ {Fmt(steel.Fce, "F1")} MPa",
                sigmaBear, steel.Fce, "MPa",
                "接触面应顶紧满焊");

            // 3. 底板与止推板围焊角焊缝验算
            double hf = Math.Max(inp.FilletWeldLegMm, 8.0);
            double he = 0.7 * hf;
            double shoeL = Math.Max(inp.ShoeLengthMm, 350.0);
            double baseW = Math.Max(inp.PipeOuterDiaMm * 0.85, 180.0);
            double lwTotal = 2.0 * (shoeL + baseW) - 8.0 * hf;
            double wWeld = he * (baseW * shoeL + shoeL * shoeL / 3.0);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(inp.WeldElectrode);
            double sigmaFw = (g0 * mTotalKnM * 1e6) / Math.Max(wWeld, 1.0);
            double tauFw = (g0 * fHoriz * 1000.0) / (he * lwTotal);
            double weldEq = Math.Sqrt(Math.Pow(sigmaFw / 1.22, 2) + tauFw * tauFw);

            AddStep(res, "AN-04", "焊缝验算", "固定底板周边角焊缝复合应力验算",
                "GB 50017-2017 第 11.2.2 条",
                "√((σ_f / β_f)² + τ_f²) ≤ f_f^w",
                $"σ_f={Fmt(sigmaFw, "F1")} MPa, τ_f={Fmt(tauFw, "F1")} MPa (hf={Fmt(hf, "F0")} mm) => {Fmt(weldEq, "F1")} MPa ≤ {Fmt(ffw, "F1")} MPa",
                weldEq, ffw, "MPa",
                "底板与生根钢梁四周满焊（若采用螺栓生根则验算以下螺栓群）");

            // 4. 生根螺栓群抗剪与抗拉联合验算
            int nBolts = Math.Max(inp.BoltCount, 4);
            if (nBolts % 2 != 0) nBolts++;
            int boltDia = NormalizeMetricDiameter(inp.BoltDiameterMm, 16);
            double aBolt = Math.PI * boltDia * boltDia / 4.0;
            double asBolt = GetThreadStressArea(boltDia);
            BoltStrengthValues boltStr = SteelMaterialTable.GetBoltStrength(inp.BoltGrade, BoltConnectionKind.OrdinaryBolt, inp.SteelGrade);
            double nvb = aBolt * boltStr.Fvb / 1000.0;
            double ntb = asBolt * boltStr.Ftb / 1000.0;

            double boltSpanMm = Math.Max(shoeL - 90.0, 160.0);
            double vb = (g0 * fHoriz) / nBolts;
            double nb = Math.Max(0.0, (g0 * mTotalKnM * 1000.0) / (boltSpanMm * (nBolts / 2.0)) - (fv / nBolts));
            double boltInteraction = Math.Sqrt(Math.Pow(vb / nvb, 2) + Math.Pow(nb / ntb, 2));

            AddStep(res, "AN-05", "生根螺栓群", "生根螺栓群拉剪联合承载力验算",
                "GB 50017-2017 第 11.4.1 条",
                "√((V_b / N_v^b)² + (N_b / N_t^b)²) ≤ 1.0",
                $"单栓 V_b={Fmt(vb)} kN (N_v^b={Fmt(nvb)} kN), N_b={Fmt(nb)} kN (N_t^b={Fmt(ntb)} kN) => 组合比 {Fmt(boltInteraction, "F3")} ≤ 1.000 ({nBolts}×M{boltDia} {inp.BoltGrade})",
                boltInteraction, 1.0, "-",
                $"螺栓纵向中心距 {Fmt(boltSpanMm, "F0")} mm");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["水平合成推力 FH"] = $"{Fmt(fHoriz)} kN (Fa={Fmt(fa)}, Fl={Fmt(fl)})";
            res.KeyParameters["管底倾覆弯矩 M_tot"] = $"{Fmt(mTotalKnM)} kN·m";
            res.KeyParameters["止推板配置"] = $"{nStop}×({Fmt(lStop, "F0")}×{Fmt(hStop, "F0")}×{Fmt(tStop, "F0")} mm)";
            res.KeyParameters["生根螺栓群"] = $"{nBolts}-M{boltDia} ({inp.BoltGrade})";

            AddFinding(res, "REV-AN-01", "固定生根", "HG/T 21629-2021 G1/G2",
                boltInteraction <= 1.0 && weldEq <= ffw ? CheckSeverity.Pass : CheckSeverity.Fail,
                "固定管架抗剪抗倾覆生根能力复核",
                $"焊缝 {Fmt(weldEq, "F1")} MPa / 螺栓比 {Fmt(boltInteraction, "F3")}",
                $"≤ {Fmt(ffw, "F1")} MPa / ≤ 1.000",
                "主工艺管道重型固定点优先采用焊接生根并加设梁腹板加劲肋。");

            AddFinding(res, "REV-AN-02", "母管局部应力", "SH/T 3073-2016 第 5.4.3 条",
                inp.OperatingTempC >= 200 || fa >= 30.0 ? CheckSeverity.Warning : CheckSeverity.Pass,
                "高温/大推力管道护板与补强pad复核",
                $"T={Fmt(inp.OperatingTempC, "F0")}°C, Fa={Fmt(fa)} kN",
                "大推力或高温管道需加设与母管同材质弧形垫板",
                "当介质温度 ≥200°C 或轴向推力 ≥30 kN 时，管壁与管托之间应增设 120°~180° 同材质加强弧板。");

            AddPart(res, "1", "固定管托底板", $"{Fmt(shoeL, "F0")}×{Fmt(baseW, "F0")}×{Fmt(tStop + 2, "F0")}", inp.SteelGrade.ToString(), 1, Math.Round(CalcPlateWeightKg(shoeL, baseW, tStop + 2), 2), "HG/T 21629 G1/G2", "开生根螺栓孔或满焊");
            AddPart(res, "2", "双承力腹板", $"{Fmt(shoeL, "F0")}×{Fmt(hSup - tStop, "F0")}×{Fmt(tStop, "F0")}", inp.SteelGrade.ToString(), 2, Math.Round(CalcPlateWeightKg(shoeL, Math.Max(hSup - tStop, 70), tStop), 2), "HG/T 21629", "上端贴合管外径");
            AddPart(res, "3", "轴向止推挡板", $"{Fmt(lStop, "F0")}×{Fmt(hStop, "F0")}×{Fmt(tStop, "F0")}", inp.SteelGrade.ToString(), nStop, Math.Round(CalcPlateWeightKg(lStop, hStop, tStop), 2), "HG/T 21629", "双面角焊缝满焊");
            AddPart(res, "4", "弧形加强垫板(120°)", $"R={Fmt(inp.PipeOuterDiaMm * 0.5, "F1")}×L{Fmt(shoeL + 40, "F0")}×t{Fmt(Math.Max(tStop - 4, 8), "F0")}", "与主管同材质", 1, Math.Round(CalcPlateWeightKg(inp.PipeOuterDiaMm * 1.05, shoeL + 40, Math.Max(tStop - 4, 8)), 2), "SH/T 3073", "四角倒圆 R20");
            AddPart(res, "5", "生根螺栓副", $"M{boltDia}×L80 ({inp.BoltGrade})", "40Cr / 35#", nBolts, Math.Round(0.18 * Math.Pow(boltDia / 16.0, 2.3), 2), "GB/T 5782", "配双螺母及垫圈");
        }

        /// <summary>
        /// 类型 5 (48)：聚四氟乙烯 PTFE 低摩擦滑动管托（HG/T 21629-2021 E1/E2）
        /// </summary>
        private static void ExecuteSlidingPtfeShoe(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fv = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double dx = Math.Abs(inp.ThermalDispXMm);
            double dy = Math.Abs(inp.ThermalDispYMm);
            double g0 = inp.ImportanceFactorGamma0;
            double mu = inp.FrictionCoeff > 0 ? inp.FrictionCoeff : 0.08;

            bool isDoubleWeb = inp.PipeDnMm > 300.0 || fv > 35.0;
            res.SelectedModelCode = $"{(isDoubleWeb ? "E2" : "E1")}-DN{Fmt(inp.PipeDnMm, "F0")}";

            // 1. 摩擦推力 Ff = μ * Fv
            double ff = mu * fv;
            AddStep(res, "PT-01", "低摩擦推力", "PTFE 滑板水平摩擦推力计算",
                "HG/T 21629-2021 E1/E2",
                "F_f = μ · F_v（PTFE 对 304 镜面不锈钢常取 μ = 0.06~0.10）",
                $"F_f = {Fmt(mu, "F2")} × {Fmt(fv)} = {Fmt(ff)} kN（较钢对钢 μ=0.30 降低 {Fmt((1.0 - mu / 0.30) * 100.0, "F1")}%）",
                mu, 0.10, "-",
                mu > 0.10 ? "摩擦系数偏高，请确认不锈钢滑板表面粗糙度 Ra ≤ 0.8 μm" : "低摩擦滑动性能满足规范要求");

            // 2. PTFE 滑板面压应力 <= 10 MPa
            double ptfeW = Clamp(inp.PipeOuterDiaMm * 0.65, 100.0, 280.0);
            double ptfeL = Clamp(Math.Max(inp.ShoeLengthMm * 0.45, 120.0), 100.0, 260.0);
            double ptfeArea = ptfeW * ptfeL;
            double sigmaPtfe = (g0 * fv * 1000.0) / ptfeArea;
            double ptfeAllowMpa = 10.0; // HG/T 21629 规定 PTFE 许用压应力 <= 10 MPa

            AddStep(res, "PT-02", "PTFE 面压", "聚四氟乙烯滑板面压应力校核",
                "HG/T 21629-2021 E1/E2 附注",
                "σ_ptfe = γ_0·F_v / (L_ptfe · B_ptfe) ≤ 10.0 MPa",
                $"σ_ptfe = {Fmt(g0, "F2")}×{Fmt(fv)}×1000 / ({Fmt(ptfeL, "F0")}×{Fmt(ptfeW, "F0")}) = {Fmt(sigmaPtfe, "F2")} MPa ≤ 10.00 MPa",
                sigmaPtfe, ptfeAllowMpa, "MPa",
                $"PTFE 滑板尺寸 {Fmt(ptfeL, "F0")}×{Fmt(ptfeW, "F0")}×4 mm（粘贴于下钢垫板凹槽内）");

            // 3. 滑移防脱出长度校核（考虑热位移 + 25mm 单侧安全余量）
            double reqShoeLen = ptfeL + 2.0 * dx + 50.0; // 双向各留 25mm 余量（或单向按全位移+50mm）
            double actualShoeLen = Math.Max(inp.ShoeLengthMm, 250.0);
            AddStep(res, "PT-03", "防脱出校核", "上不锈钢滑板轴向防脱出长度校核",
                "HG/T 21629-2021 / SH/T 3073 第 5.2.3 条",
                "L_req = L_ptfe + 2|ΔX| + 2×25 mm ≤ L_shoe",
                $"L_req = {Fmt(ptfeL, "F0")} + 2×{Fmt(dx, "F1")} + 50 = {Fmt(reqShoeLen, "F1")} mm vs 管托实长 L_shoe = {Fmt(actualShoeLen, "F0")} mm",
                reqShoeLen, actualShoeLen, "mm",
                actualShoeLen < reqShoeLen ? $"管托长度不足，建议将管托长度加长至 ≥ {Fmt(Math.Ceiling(reqShoeLen / 50.0) * 50.0, "F0")} mm" : "全工况热位移下不锈钢滑板完全覆盖 PTFE 垫板，无脱出风险");

            double reqBaseW = ptfeW + 2.0 * dy + 50.0;
            double actualBaseW = Math.Max(ptfeW + 60.0, inp.PipeOuterDiaMm * 0.85);
            AddStep(res, "PT-04", "侧向防脱出", "上不锈钢滑板侧向防脱出宽度校核",
                "HG/T 21629-2021",
                "B_req = B_ptfe + 2|ΔY| + 2×25 mm ≤ B_shoe",
                $"B_req = {Fmt(ptfeW, "F0")} + 2×{Fmt(dy, "F1")} + 50 = {Fmt(reqBaseW, "F1")} mm ≤ 管托底板宽 {Fmt(actualBaseW, "F0")} mm",
                reqBaseW, actualBaseW, "mm",
                "防止侧向位移导致 PTFE 偏载压溃");

            // 4. 管托腹板局部稳定与压弯应力验算
            int nWeb = isDoubleWeb ? 2 : 1;
            double tw = Math.Max(inp.PlateThicknessMm - 2.0, 8.0);
            double hw = Math.Max(inp.SupportHeightMm - 14.0, 70.0);
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tw);
            double epsK = Math.Sqrt(235.0 / steel.Fy);
            double hwTwLimit = 15.0 * epsK;
            double hwTw = hw / tw;

            AddStep(res, "PT-05", "腹板局部稳定", "管托腹板宽厚比局部稳定校核",
                "GB 50017-2017 第 6.3 节",
                "h_w / t_w ≤ 15·√(235 / f_y)",
                $"h_w / t_w = {Fmt(hw, "F0")} / {Fmt(tw, "F0")} = {Fmt(hwTw, "F2")} ≤ {Fmt(hwTwLimit, "F2")} ({nWeb} 块腹板，配横向加劲肋)",
                hwTw, hwTwLimit, "-",
                hwTw > hwTwLimit ? "腹板偏柔，应增大腹板厚度或加设间距 ≤ 1.5h_w 的横向加劲肋" : "满足受压板件局部稳定要求");

            double sigmaWeb = (g0 * fv * 1000.0) / (nWeb * actualShoeLen * tw)
                              + (g0 * ff * 1000.0 * hw) / (nWeb * tw * actualShoeLen * actualShoeLen / 6.0);
            AddStep(res, "PT-06", "腹板压弯", "管托腹板压弯组合正应力验算",
                "GB 50017-2017 第 6.1.1 条",
                "σ = γ_0·F_v / (n·L·t_w) + γ_0·F_f·h_w / W_w ≤ f",
                $"σ = {Fmt(sigmaWeb, "F1")} MPa ≤ {Fmt(steel.F, "F1")} MPa",
                sigmaWeb, steel.F, "MPa",
                "考虑垂直支反力与水平摩擦力偏心弯矩");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["PTFE 摩擦系数 / 推力"] = $"μ={Fmt(mu, "F2")} / Ff={Fmt(ff)} kN";
            res.KeyParameters["PTFE 滑板面压"] = $"{Fmt(sigmaPtfe, "F2")} MPa (限值 10.0 MPa)";
            res.KeyParameters["PTFE 尺寸 / 管托实长"] = $"{Fmt(ptfeL, "F0")}×{Fmt(ptfeW, "F0")} mm / L={Fmt(actualShoeLen, "F0")} mm";
            res.KeyParameters["防脱出需求最小长度"] = $"{Fmt(reqShoeLen, "F1")} mm";

            AddFinding(res, "REV-PT-01", "滑移防脱出", "HG/T 21629-2021 E1/E2",
                actualShoeLen >= reqShoeLen && actualBaseW >= reqBaseW ? CheckSeverity.Pass : CheckSeverity.Fail,
                "PTFE 滑动副防脱出尺寸复核",
                $"管托长 {Fmt(actualShoeLen, "F0")} mm / 宽 {Fmt(actualBaseW, "F0")} mm",
                $"≥ {Fmt(reqShoeLen, "F1")} mm / ≥ {Fmt(reqBaseW, "F1")} mm",
                "安装时应确保上 304 镜面不锈钢滑板面积大于下 PTFE 滑板，防止积灰划伤 PTFE。");

            AddFinding(res, "REV-PT-02", "温度适应性", "HG/T 21629-2021",
                inp.OperatingTempC <= 260.0 ? CheckSeverity.Pass : CheckSeverity.Warning,
                "PTFE 粘结层工作温度适应性复核",
                $"介质温度 {Fmt(inp.OperatingTempC, "F0")}°C", "胶粘界面 ≤ 180°C（通过管托高度隔热）",
                inp.OperatingTempC > 260.0 ? "高温介质建议增加管托高度至 ≥150mm 或采用机械燕尾槽镶嵌式 PTFE。" : "工作温度在 PTFE 安全使用范围内。");

            AddPart(res, "1", "管托承重腹板", $"{Fmt(actualShoeLen, "F0")}×{Fmt(hw, "F0")}×{Fmt(tw, "F0")}", inp.SteelGrade.ToString(), nWeb, Math.Round(CalcPlateWeightKg(actualShoeLen, hw, tw), 2), "HG/T 21629 E1/E2", "上口割弧与主管焊接");
            AddPart(res, "2", "管托底板", $"{Fmt(actualShoeLen, "F0")}×{Fmt(actualBaseW, "F0")}×10", inp.SteelGrade.ToString(), 1, Math.Round(CalcPlateWeightKg(actualShoeLen, actualBaseW, 10), 2), "HG/T 21629", "底面点焊不锈钢板");
            AddPart(res, "3", "镜面不锈钢上滑板", $"{Fmt(actualShoeLen, "F0")}×{Fmt(actualBaseW, "F0")}×2.0", "06Cr19Ni10 (304 2B)", 1, Math.Round(CalcPlateWeightKg(actualShoeLen, actualBaseW, 2.0, 7930.0), 2), "GB/T 3280", "Ra ≤ 0.8 μm，边缘满焊防进水");
            AddPart(res, "4", "聚四氟乙烯 PTFE 滑板", $"{Fmt(ptfeL, "F0")}×{Fmt(ptfeW, "F0")}×4.0", "填充改性 PTFE", 1, Math.Round(CalcPlateWeightKg(ptfeL, ptfeW, 4.0, 2200.0), 2), "HG/T 21629", "下设 6mm 钢底盒焊于生根梁");
            AddPart(res, "5", "PTFE 钢制底盒板", $"{Fmt(ptfeL + 16, "F0")}×{Fmt(ptfeW + 16, "F0")}×6.0", inp.SteelGrade.ToString(), 1, Math.Round(CalcPlateWeightKg(ptfeL + 16, ptfeW + 16, 6.0), 2), "HG/T 21629", "四周设 2mm 限位挡边");
            AddPart(res, "6", "横向加劲肋板", $"{Fmt(actualBaseW * 0.45, "F0")}×{Fmt(hw, "F0")}×8", inp.SteelGrade.ToString(), 2 * nWeb, Math.Round(CalcPlateWeightKg(actualBaseW * 0.45, hw, 8), 2), "HG/T 21629", "防腹板失稳");
        }

        /// <summary>
        /// 类型 6 (49)：保冷/深冷高密度 PIR 保冷管托（SH/T 3073-2016 / HG/T 21629 E6/E7）
        /// </summary>
        private static void ExecuteCryogenicInsulatedSupport(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fv = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double fl = Math.Abs(inp.LateralForceKn);
            double g0 = inp.ImportanceFactorGamma0;
            double cryoAllowMpa = inp.CryoBlockAllowableMpa > 0 ? inp.CryoBlockAllowableMpa : 1.2;
            double opTemp = inp.OperatingTempC < 15.0 ? inp.OperatingTempC : -40.0; // 若用户误填正温则按 -40°C 保冷校核并提示警告
            bool tempWasPositive = inp.OperatingTempC >= 15.0;

            string subCode = fl > 1.5 ? "E7" : "E6";
            res.SelectedModelCode = $"{subCode}-DN{Fmt(inp.PipeDnMm, "F0")}-T{Fmt(inp.InsulationThicknessMm, "F0")}";

            // 1. 高密度 PIR 保冷块压缩应力验算（有效承压弧角 120°，投影宽度 B_eff = Do * sin(60°) = 0.866 Do）
            double shoeL = Math.Max(inp.ShoeLengthMm, 300.0);
            double bEff = inp.PipeOuterDiaMm * 0.866;
            double areaPir = shoeL * bEff;
            double sigmaPir = (g0 * fv * 1000.0) / areaPir;

            AddStep(res, "CR-01", "保冷块承压", "高密度 PIR 保冷块压缩应力验算",
                "SH/T 3073-2016 第 7.2 条 / HG/T 21629 E6/E7",
                "σ_c = γ_0·F_v / (L_shoe · 0.866·D_o) ≤ [σ_c]_PIR",
                $"σ_c = {Fmt(g0, "F2")}×{Fmt(fv)}×1000 / ({Fmt(shoeL, "F0")}×{Fmt(bEff, "F1")}) = {Fmt(sigmaPir, "F3")} MPa ≤ {Fmt(cryoAllowMpa, "F2")} MPa",
                sigmaPir, cryoAllowMpa, "MPa",
                "高密度聚异氰脲酸酯 PIR 保冷块（密度 200~300 kg/m³），有效承载包角按 120° 计");

            // 2. 防结露最小保冷厚度校验（GB/T 8175 / SH/T 3010 Magnus 露点公式）
            double ta = inp.AmbientTempC;
            double rh = Clamp(inp.RelativeHumidityPercent, 20.0, 99.0);
            double gammaDew = Math.Log(rh / 100.0) + (17.62 * ta) / (243.12 + ta);
            double tDew = (243.12 * gammaDew) / (17.62 - gammaDew);
            double tSurfaceTarget = Math.Min(ta - 0.8, tDew + 1.5); // 外表面温度需高于露点至少 1.5°C
            double lambdaPir = opTemp < -100.0 ? 0.022 : 0.025; // W/(m·K)
            double alphaSurface = 8.14; // 外表面换热系数 W/(m²·K)

            // 柱面保冷最小厚度迭代计算：delta = (lambda / alpha) * (Ts - Tm) / (Ta - Ts) * 曲率修正
            double flatMinM = (lambdaPir / alphaSurface) * Math.Max(tSurfaceTarget - opTemp, 1.0) / Math.Max(ta - tSurfaceTarget, 0.5);
            double r0M = inp.PipeOuterDiaMm / 2000.0;
            double deltaMinMm = flatMinM * 1000.0;
            // 2 次牛顿/不动点迭代求精确柱面保冷厚度
            for (int iter = 0; iter < 4; iter++)
            {
                double r1M = r0M + deltaMinMm / 1000.0;
                double lnRatio = (lambdaPir / (alphaSurface * r1M)) * Math.Max(tSurfaceTarget - opTemp, 1.0) / Math.Max(ta - tSurfaceTarget, 0.5);
                lnRatio = Clamp(lnRatio, 0.05, 1.6);
                deltaMinMm = r0M * (Math.Exp(lnRatio) - 1.0) * 1000.0;
            }
            deltaMinMm = Math.Max(Math.Round(deltaMinMm, 1), 30.0);
            double actualInsul = Math.Max(inp.InsulationThicknessMm, 10.0);

            AddStep(res, "CR-02", "防结露厚度", "保冷层防结露最小厚度校验",
                "GB/T 8175-2008 / SH/T 3010",
                "T_s ≥ T_dew + 1.5°C => δ_min = r_0·[exp(λ(T_s - T_m)/(α_s·r_1·(T_a - T_s))) - 1]",
                $"露点 T_dew={Fmt(tDew, "F1")}°C (Ta={Fmt(ta, "F0")}°C, RH={Fmt(rh, "F0")}%)，介质 Tm={Fmt(opTemp, "F0")}°C => δ_min={Fmt(deltaMinMm, "F1")} mm vs 设计厚 {Fmt(actualInsul, "F0")} mm",
                deltaMinMm, actualInsul, "mm",
                actualInsul < deltaMinMm ? "保冷厚度不足，外表面将结露结霜，须加厚保冷层" : "满足防结露热工要求");

            // 3. 支座高度断冷桥校验（SupportHeightMm >= 保冷层厚 + 20mm）
            double reqSupH = actualInsul + 20.0;
            AddStep(res, "CR-03", "防冷桥高度", "保冷管托防冷桥最小支座高度校核",
                "HG/T 21629-2021 E6/E7",
                "H_sup ≥ δ_insul + 20 mm",
                $"需求高度 {Fmt(reqSupH, "F0")} mm vs 设计支座高度 H = {Fmt(inp.SupportHeightMm, "F0")} mm",
                reqSupH, Math.Max(inp.SupportHeightMm, 1.0), "mm",
                "确保生根钢梁不接触低温冷桥区");

            // 4. 双半圆管卡环向拉应力验算
            double tClamp = Math.Max(inp.PlateThicknessMm * 0.65, 6.0);
            double wClamp = Clamp(shoeL * 0.22, 40.0, 80.0);
            int nClamps = 2; // 双道半圆管卡
            SteelStrengthValues clampSteel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tClamp);
            double hoopForceN = g0 * (0.5 * fv + fl) * 1000.0;
            double sigmaClamp = hoopForceN / (2.0 * nClamps * wClamp * tClamp);

            AddStep(res, "CR-04", "管卡强度", "双半圆管卡环向拉应力验算",
                "HG/T 21629-2021 / GB 50017",
                "σ_clamp = γ_0·(0.5F_v + F_l) / (2·n_c·b_c·t_c) ≤ f",
                $"σ_clamp = {Fmt(hoopForceN, "F0")} / (2×{nClamps}×{Fmt(wClamp, "F0")}×{Fmt(tClamp, "F0")}) = {Fmt(sigmaClamp, "F1")} MPa ≤ {Fmt(clampSteel.F, "F1")} MPa",
                sigmaClamp, clampSteel.F, "MPa",
                $"{nClamps} 道扁钢半圆管卡 {Fmt(wClamp, "F0")}×{Fmt(tClamp, "F0")} mm");

            // 5. 管卡紧固螺栓拉应力验算
            int nBolts = Math.Max(inp.BoltCount, 4);
            int boltDia = NormalizeMetricDiameter(inp.BoltDiameterMm, 12);
            double asBolt = GetThreadStressArea(boltDia);
            BoltStrengthValues boltStr = SteelMaterialTable.GetBoltStrength(inp.BoltGrade, BoltConnectionKind.OrdinaryBolt, inp.SteelGrade);
            double boltLoadN = g0 * (0.6 * fv + fl) * 1000.0 / nBolts + 2500.0; // 含紧固预紧力
            double sigmaBolt = boltLoadN / asBolt;

            AddStep(res, "CR-05", "管卡螺栓", "管卡紧固螺栓拉应力验算",
                "GB 50017-2017 第 11.4.1 条",
                "σ_tb = N_b / A_s ≤ f_t^b",
                $"σ_tb = {Fmt(boltLoadN, "F0")} / {Fmt(asBolt, "F1")} = {Fmt(sigmaBolt, "F1")} MPa ≤ {Fmt(boltStr.Ftb, "F1")} MPa ({nBolts}×M{boltDia})",
                sigmaBolt, boltStr.Ftb, "MPa",
                "配碟形弹簧垫圈以补偿低温冷缩松弛");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["介质温度 / 露点温度"] = $"{Fmt(opTemp, "F0")}°C / {Fmt(tDew, "F1")}°C";
            res.KeyParameters["PIR 压应力 / 许用值"] = $"{Fmt(sigmaPir, "F3")} MPa / {Fmt(cryoAllowMpa, "F2")} MPa";
            res.KeyParameters["防结露最小厚 / 设计厚"] = $"{Fmt(deltaMinMm, "F1")} mm / {Fmt(actualInsul, "F0")} mm";
            res.KeyParameters["管卡与螺栓"] = $"{nClamps}道 {Fmt(wClamp, "F0")}×{Fmt(tClamp, "F0")} / {nBolts}-M{boltDia}";

            AddFinding(res, "REV-CR-01", "防结露校验", "GB/T 8175 / SH/T 3010",
                actualInsul >= deltaMinMm ? CheckSeverity.Pass : CheckSeverity.Fail,
                "深冷保冷层防结露厚度复核",
                $"{Fmt(actualInsul, "F0")} mm", $"≥ {Fmt(deltaMinMm, "F1")} mm",
                "PIR 瓦块拼接缝必须满涂低温玛蹄脂密封剂，外包铝箔防潮隔汽层。");

            if (tempWasPositive)
            {
                AddFinding(res, "REV-CR-02", "工况温度", "SH/T 3073",
                    CheckSeverity.Warning,
                    "保冷管托输入介质温度核查",
                    $"输入 {Fmt(inp.OperatingTempC, "F0")}°C", "保冷管道通常 < 15°C（本次防结露按 -40°C 校核）",
                    "请确认实际介质运行温度，避免误将保温管道选型为 PIR 保冷管托。");
            }
            else
            {
                AddFinding(res, "REV-CR-02", "低温冷缩补偿", "SH/T 3073-2016 第 7.2.4 条",
                    CheckSeverity.Pass,
                    "深冷螺栓冷缩松弛补偿措施复核",
                    "配置碟形弹簧垫圈", "深冷管卡应具备冷缩弹性补偿",
                    "紧固螺栓处加装不锈钢碟形弹簧垫圈并采用双螺母防松。");
            }

            double pirOuterD = inp.PipeOuterDiaMm + 2.0 * actualInsul;
            double pirVolM3 = Math.PI * 0.25 * (pirOuterD * pirOuterD - inp.PipeOuterDiaMm * inp.PipeOuterDiaMm) * shoeL * 1e-9;
            double pirWt = Math.Round(Math.Max(pirVolM3 * 250.0, 0.8), 2);
            double outerShellWt = Math.Round(CalcPlateWeightKg(Math.PI * pirOuterD * 0.55, shoeL, 4.0), 2);
            double basePlateWt = Math.Round(CalcPlateWeightKg(shoeL, Math.Max(pirOuterD * 0.7, 160.0), 10.0), 2);
            double clampSingleWt = Math.Round(CalcPlateWeightKg(Math.PI * pirOuterD + 120.0, wClamp, tClamp), 2);

            AddPart(res, "1", "高密度 PIR 保冷瓦块(上/下)", $"DN{Fmt(inp.PipeDnMm, "F0")} × δ{Fmt(actualInsul, "F0")} × L{Fmt(shoeL, "F0")}", "PIR 250kg/m³", 2, Math.Round(pirWt * 0.5, 2), "SH/T 3073", "阻燃 B1 级，导热系数 ≤0.025");
            AddPart(res, "2", "钢制弧形外托壳", $"R={Fmt(pirOuterD * 0.5, "F1")}×L{Fmt(shoeL, "F0")}×t4", inp.SteelGrade.ToString(), 1, outerShellWt, "HG/T 21629 E6", "镀锌防腐");
            AddPart(res, "3", "管托底板与支腿", $"{Fmt(shoeL, "F0")}×{Fmt(Math.Max(pirOuterD * 0.7, 160.0), "F0")}×10", inp.SteelGrade.ToString(), 1, basePlateWt, "HG/T 21629 E6", "底部可贴 PTFE 滑片");
            AddPart(res, "4", "双半圆紧固管卡", $"Φ{Fmt(pirOuterD, "F0")} 扁钢 {Fmt(wClamp, "F0")}×{Fmt(tClamp, "F0")}", "06Cr19Ni10 / Q355B", nClamps, clampSingleWt, "HG/T 21629", "带折耳螺栓孔");
            AddPart(res, "5", "管卡紧固螺栓副", $"M{boltDia}×L75 ({inp.BoltGrade})", "304 不锈钢", nBolts, Math.Round(0.12 * Math.Pow(boltDia / 12.0, 2.2), 2), "GB/T 5782", "配碟形弹簧垫圈+双螺母");
        }

        /// <summary>
        /// 类型 7 (50)：立管承重管夹支架（HG/T 21629-2021 F1/F4 / 25S402）
        /// </summary>
        private static void ExecuteRiserClampSupport(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double fv = Math.Max(Math.Abs(inp.VerticalLoadKn), 1.0);
            double g0 = inp.ImportanceFactorGamma0;
            bool isHeavy = inp.PipeDnMm >= 250.0 || fv > 25.0;
            res.SelectedModelCode = $"{(isHeavy ? "F4" : "F1")}-DN{Fmt(inp.PipeDnMm, "F0")}";

            // 1. 立管剪力耳板抗剪与抗弯验算（焊于立管外壁，传递垂向荷载至管夹）
            int nLugs = isHeavy ? 4 : 2;
            double tLug = Math.Max(inp.PlateThicknessMm, 10.0);
            double hLug = Clamp(inp.PipeOuterDiaMm * 0.35, 65.0, 140.0); // 沿立管竖向焊缝高度
            double wLug = Clamp(inp.PipeOuterDiaMm * 0.18, 35.0, 75.0);  // 剪力块伸出宽度
            double vLugKn = fv / nLugs;
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tLug);

            double tauLug = (1.5 * g0 * vLugKn * 1000.0) / (hLug * tLug);
            AddStep(res, "RC-01", "剪力耳板抗剪", "立管剪力耳板抗剪强度验算",
                "HG/T 21629-2021 F1/F4 / GB 50017 第 6.1.2 条",
                "τ = 1.5·γ_0·(F_v / n_lug) / (h_lug · t_lug) ≤ f_v",
                $"单块剪力 V_lug={Fmt(vLugKn)} kN ({nLugs}块 {Fmt(wLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")}) => τ={Fmt(tauLug, "F1")} MPa ≤ {Fmt(steel.Fv, "F1")} MPa",
                tauLug, steel.Fv, "MPa",
                "剪力耳板材质应与主管相容");

            double mLugNmm = g0 * vLugKn * 1000.0 * (wLug * 0.55);
            double wSecLug = tLug * hLug * hLug / 6.0;
            double sigmaLug = mLugNmm / wSecLug;
            AddStep(res, "RC-02", "剪力耳板抗弯", "立管剪力耳板根部受弯验算",
                "GB 50017-2017 第 6.1.1 条",
                "σ = γ_0·V_lug·e / (t_lug·h_lug² / 6) ≤ f",
                $"σ = {Fmt(mLugNmm / 1e6, "F3")}×10⁶ / {Fmt(wSecLug, "F0")} = {Fmt(sigmaLug, "F1")} MPa ≤ {Fmt(steel.F, "F1")} MPa",
                sigmaLug, steel.F, "MPa",
                "耳板紧贴管夹上表面支承");

            // 2. 剪力耳板与立管角焊缝验算
            double hf = Math.Max(inp.FilletWeldLegMm, 6.0);
            double he = 0.7 * hf;
            double lw = Math.Max(hLug - 2.0 * hf, 35.0);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(inp.WeldElectrode);
            double tauFw = (g0 * vLugKn * 1000.0) / (2.0 * he * lw);
            double sigmaFw = mLugNmm / (2.0 * he * lw * lw / 6.0);
            double weldComb = Math.Sqrt(Math.Pow(sigmaFw / 1.22, 2) + tauFw * tauFw);

            AddStep(res, "RC-03", "耳板焊缝", "剪力耳板与主管双面角焊缝验算",
                "GB 50017-2017 第 11.2.2 条",
                "√((σ_f / β_f)² + τ_f²) ≤ f_f^w",
                $"σ_f={Fmt(sigmaFw, "F1")} MPa, τ_f={Fmt(tauFw, "F1")} MPa (hf={Fmt(hf, "F0")} mm) => {Fmt(weldComb, "F1")} MPa ≤ {Fmt(ffw, "F1")} MPa",
                weldComb, ffw, "MPa",
                "立管壁厚较薄时需校核焊脚不大于管壁厚的 1.2 倍");

            // 3. 管夹耳臂受弯与环向拉应力验算
            double clampH = Clamp(inp.PipeOuterDiaMm * 0.28, 50.0, 120.0); // 管夹扁钢宽度(竖向高度)
            double clampT = Math.Max(inp.PlateThicknessMm, 10.0);
            double armCantilever = Math.Max(inp.InsulationThicknessMm + 55.0, 95.0); // 管夹耳臂搁置力臂
            double wArm = clampT * clampH * clampH / 6.0;
            double mArmNmm = g0 * (fv * 0.5) * 1000.0 * armCantilever;
            double sigmaClamp = mArmNmm / (2.0 * wArm) + (g0 * fv * 1000.0 * 0.25) / (2.0 * clampH * clampT);

            AddStep(res, "RC-04", "管夹强度", "立管承重管夹耳臂弯拉组合应力验算",
                "HG/T 21629-2021 F1/F4 / 25S402",
                "σ = M_arm / (2·W_arm) + N_hoop / (2·A_arm) ≤ f",
                $"支臂力臂 a={Fmt(armCantilever, "F0")} mm，双侧扁钢 {Fmt(clampH, "F0")}×{Fmt(clampT, "F0")} => σ={Fmt(sigmaClamp, "F1")} MPa ≤ {Fmt(steel.F, "F1")} MPa",
                sigmaClamp, steel.F, "MPa",
                "双半圆对称耳臂搁置于钢梁/预埋件上");

            // 4. 紧固螺栓群抗拉验算
            int nBolts = Math.Max(inp.BoltCount, isHeavy ? 4 : 2);
            if (nBolts % 2 != 0) nBolts++;
            int boltDia = NormalizeMetricDiameter(inp.BoltDiameterMm, isHeavy ? 20 : 16);
            double asBolt = GetThreadStressArea(boltDia);
            BoltStrengthValues boltStr = SteelMaterialTable.GetBoltStrength(inp.BoltGrade, BoltConnectionKind.OrdinaryBolt, inp.SteelGrade);
            // 螺栓抵抗管夹张开力（按剪力块偏心撬力 + 夹紧摩擦预紧力）
            double nBoltKn = (g0 * fv * 0.45) / (nBolts * 0.5);
            double ntbKn = asBolt * boltStr.Ftb / 1000.0;

            AddStep(res, "RC-05", "紧固螺栓", "立管管夹紧固螺栓抗拉承载力验算",
                "GB 50017-2017 第 11.4.1 条",
                "N_b ≤ N_t^b = A_s · f_t^b",
                $"单栓拉力 N_b = {Fmt(nBoltKn)} kN ≤ N_t^b = {Fmt(ntbKn)} kN ({nBolts}×M{boltDia} {inp.BoltGrade})",
                nBoltKn, ntbKn, "kN",
                "配置双螺母防松");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["立管垂向荷载 Fv"] = $"{Fmt(fv)} kN";
            res.KeyParameters["剪力耳板"] = $"{nLugs}×({Fmt(wLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")} mm)";
            res.KeyParameters["承重管夹扁钢"] = $"2半圆 {Fmt(clampH, "F0")}×{Fmt(clampT, "F0")} mm";
            res.KeyParameters["紧固螺栓"] = $"{nBolts}-M{boltDia} ({inp.BoltGrade})";

            AddFinding(res, "REV-RC-01", "防滑落构造", "HG/T 21629-2021 F1/F4",
                CheckSeverity.Pass,
                "立管剪力耳板防滑落构造复核",
                $"配置 {nLugs} 块对称剪力耳板", "承重立管严禁仅靠摩擦力承重，必须焊剪力耳板",
                "剪力耳板应与主管同材质并在水压试验前完成焊接及无损检测。");

            AddFinding(res, "REV-RC-02", "热胀脱空", "25S402 / SH/T 3073",
                Math.Abs(inp.ThermalDispZMm) > 15.0 ? CheckSeverity.Warning : CheckSeverity.Pass,
                "立管竖向热位移适配性复核",
                $"|ΔZ| = {Fmt(Math.Abs(inp.ThermalDispZMm), "F1")} mm", "刚性承重立管支架处竖向位移应近似为 0",
                Math.Abs(inp.ThermalDispZMm) > 15.0 ? "立管支承点竖向热位移较大，建议在管夹支臂下增设可变弹簧或恒力弹簧组件。" : "立管固定承重支承合理。");

            double clampLenOne = Math.PI * inp.PipeOuterDiaMm * 0.5 + 2.0 * (armCantilever + 40.0);
            AddPart(res, "1", "立管承重半圆管夹", $"DN{Fmt(inp.PipeDnMm, "F0")} 扁钢 {Fmt(clampH, "F0")}×{Fmt(clampT, "F0")}", inp.SteelGrade.ToString(), 2, Math.Round(CalcPlateWeightKg(clampLenOne, clampH, clampT), 2), "HG/T 21629 F1/F4", "对称双半圆");
            AddPart(res, "2", "立管剪力耳板", $"{Fmt(wLug, "F0")}×{Fmt(hLug, "F0")}×{Fmt(tLug, "F0")}", "与主管同材质", nLugs, Math.Round(CalcPlateWeightKg(wLug, hLug, tLug), 2), "HG/T 21629", "焊于立管外壁，贴紧管夹上缘");
            AddPart(res, "3", "紧固六角螺栓副", $"M{boltDia}×L90 ({inp.BoltGrade})", "40Cr / 35#", nBolts, Math.Round(0.20 * Math.Pow(boltDia / 16.0, 2.3), 2), "GB/T 5782", "配双螺母防松");
            AddPart(res, "4", "搁置支承垫板", $"120×100×{Fmt(tLug, "F0")}", inp.SteelGrade.ToString(), 2, Math.Round(CalcPlateWeightKg(120, 100, tLug), 2), "25S402", "垫于管夹耳臂与钢梁之间");
        }

        /// <summary>
        /// 类型 8 (51)：管道刚性拉撑/防振阻尼支架（GB/T 17116.1-2018 / SH/T 3073-2016）
        /// </summary>
        private static void ExecuteSwayBraceSnubber(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            double g0 = inp.ImportanceFactorGamma0;
            double nDesignKn = Math.Max(Math.Sqrt(inp.AxialForceKn * inp.AxialForceKn + inp.LateralForceKn * inp.LateralForceKn), 6.0);
            double l0 = Math.Max(inp.BraceLengthMm > 0 ? inp.BraceLengthMm : inp.SpanOrCantileverMm, 400.0);
            double dOut = Math.Max(inp.BracePipeOdMm, 42.2);
            double wall = Clamp(inp.BracePipeWallMm, 3.0, dOut * 0.25);
            double dIn = Math.Max(dOut - 2.0 * wall, 10.0);

            int braceDn = dOut <= 49 ? 40 : (dOut <= 61 ? 50 : (dOut <= 77 ? 65 : (dOut <= 90 ? 80 : 100)));
            bool isSnubber = Math.Abs(inp.ThermalDispXMm) > 15.0 || Math.Abs(inp.ThermalDispYMm) > 15.0;
            res.SelectedModelCode = $"{(isSnubber ? "B4" : "A6")}-DN{braceDn}-L{Fmt(l0, "F0")}";

            // 1. 压杆长细比校核 λ = L0 / i <= 150
            double areaMm2 = Math.PI * 0.25 * (dOut * dOut - dIn * dIn);
            double inertiaMm4 = Math.PI / 64.0 * (Math.Pow(dOut, 4) - Math.Pow(dIn, 4));
            double radiusGyration = Math.Sqrt(inertiaMm4 / areaMm2);
            double lambda = l0 / radiusGyration;
            double lambdaLimit = 150.0;

            AddStep(res, "SB-01", "长细比校核", "刚性撑杆受压长细比校核",
                "GB/T 17116.1-2018 / GB 50017 表 7.4.6",
                "λ = L_0 / i ≤ [λ] = 150",
                $"钢管 Φ{Fmt(dOut, "F1")}×{Fmt(wall, "F1")} (A={Fmt(areaMm2, "F0")} mm², i={Fmt(radiusGyration, "F1")} mm)，L_0={Fmt(l0, "F0")} mm => λ={Fmt(lambda, "F1")} ≤ 150.0",
                lambda, lambdaLimit, "-",
                lambda > lambdaLimit ? "撑杆长细比超限，应加大撑杆管径或缩短支承跨距" : "满足受压支撑长细比限值");

            // 2. 轴心受压稳定系数 φ 与轴压承载力验算（GB 50017-2017 第 7.2.1 条，b 类无缝管截面）
            SteelStrengthValues pipeSteel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, wall);
            double phi = CalcCompressionStabilityPhiClassB(lambda, pipeSteel.Fy);
            double sigmaStab = (g0 * nDesignKn * 1000.0) / (phi * areaMm2);

            AddStep(res, "SB-02", "轴压稳定", "撑杆轴心受压整体稳定承载力验算",
                "GB 50017-2017 第 7.2.1 条 & 附录 D (b 类截面)",
                "σ_c = γ_0·N / (φ·A) ≤ f",
                $"λ={Fmt(lambda, "F1")} => φ={Fmt(phi, "F3")}，σ_c = {Fmt(g0, "F2")}×{Fmt(nDesignKn)}×1000 / ({Fmt(phi, "F3")}×{Fmt(areaMm2, "F0")}) = {Fmt(sigmaStab, "F1")} MPa ≤ {Fmt(pipeSteel.F, "F1")} MPa",
                sigmaStab, pipeSteel.F, "MPa",
                $"设计轴力 N = {Fmt(nDesignKn)} kN（双向拉压工况按受压控制）");

            // 3. 双剪销轴抗剪验算
            double dPin = Math.Max(inp.PinDiameterMm, 16.0);
            double areaPin = Math.PI * dPin * dPin / 4.0;
            double fvPin = 175.0; // 40Cr/Q355 精制销轴抗剪强度设计值（保守按 Q355 fv=175 MPa）
            double tauPin = (g0 * nDesignKn * 1000.0) / (2.0 * areaPin);

            AddStep(res, "SB-03", "销轴抗剪", "双剪关节销轴抗剪强度验算",
                "GB/T 17116.1-2018 / GB 50017",
                "τ_pin = γ_0·N / (2 · π·d_pin² / 4) ≤ f_v,pin",
                $"双剪面销轴 Φ{Fmt(dPin, "F0")} => τ_pin = {Fmt(g0, "F2")}×{Fmt(nDesignKn)}×1000 / (2×{Fmt(areaPin, "F1")}) = {Fmt(tauPin, "F1")} MPa ≤ {Fmt(fvPin, "F1")} MPa",
                tauPin, fvPin, "MPa",
                "配开口销或弹性挡圈防脱");

            // 4. 耳板销轴孔壁承压验算
            double tEar = Math.Max(inp.PlateThicknessMm, 12.0);
            SteelStrengthValues earSteel = SteelMaterialTable.GetSteelStrength(inp.SteelGrade, tEar);
            // 双耳板总承压厚 2*tEar，单耳板（生根端）承压厚 tSingleEar = max(tEar*1.5, 16)
            double tSingleEar = Math.Max(tEar * 1.4, 16.0);
            double effBearT = Math.Min(2.0 * tEar, tSingleEar);
            double sigmaHoleBear = (g0 * nDesignKn * 1000.0) / (effBearT * dPin);

            AddStep(res, "SB-04", "孔壁承压", "耳板销轴孔壁局部承压验算",
                "GB 50017-2017 第 11.4 节 / 铰接销轴构造",
                "σ_cb = γ_0·N / (t_eff · d_pin) ≤ f_ce",
                $"t_eff = min(2×{Fmt(tEar, "F0")}, {Fmt(tSingleEar, "F0")}) = {Fmt(effBearT, "F0")} mm => σ_cb = {Fmt(sigmaHoleBear, "F1")} MPa ≤ {Fmt(earSteel.Fce, "F1")} MPa",
                sigmaHoleBear, earSteel.Fce, "MPa",
                "销孔间隙应 ≤ 1.0 mm 以消除振动冲击间隙");

            // 5. 生根耳板双面角焊缝验算
            double hf = Math.Max(inp.FilletWeldLegMm, 6.0);
            double he = 0.7 * hf;
            double lw = 110.0;
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(inp.WeldElectrode);
            double tauWeld = (g0 * nDesignKn * 1000.0) / (2.0 * he * lw);
            AddStep(res, "SB-05", "生根焊缝", "生根耳板双面角焊缝抗剪/拉验算",
                "GB 50017-2017 第 11.2.2 条",
                "τ_f = γ_0·N / (2 · 0.7h_f · l_w) ≤ f_f^w",
                $"τ_f = {Fmt(g0, "F2")}×{Fmt(nDesignKn)}×1000 / (2×{Fmt(he, "F1")}×{Fmt(lw, "F0")}) = {Fmt(tauWeld, "F1")} MPa ≤ {Fmt(ffw, "F1")} MPa",
                tauWeld, ffw, "MPa",
                "振动工况建议采用全熔透坡口焊缝或加厚焊脚");

            res.KeyParameters["选型型号"] = res.SelectedModelCode;
            res.KeyParameters["设计拉压轴力 N"] = $"{Fmt(nDesignKn)} kN";
            res.KeyParameters["撑杆规格 / 计算长度"] = $"Φ{Fmt(dOut, "F1")}×{Fmt(wall, "F1")} / L0={Fmt(l0, "F0")} mm";
            res.KeyParameters["长细比 λ / 稳定系数 φ"] = $"λ={Fmt(lambda, "F1")} (≤150) / φ={Fmt(phi, "F3")}";
            res.KeyParameters["销轴与耳板"] = $"Φ{Fmt(dPin, "F0")} 双剪销轴 / 耳板 t={Fmt(tEar, "F0")} mm";

            AddFinding(res, "REV-SB-01", "热胀冲突", "SH/T 3073-2016 第 8.2 条",
                isSnubber ? CheckSeverity.Warning : CheckSeverity.Pass,
                "沿拉撑轴向热位移适应性复核",
                $"ΔX={Fmt(inp.ThermalDispXMm, "F1")} mm, ΔY={Fmt(inp.ThermalDispYMm, "F1")} mm",
                "刚性拉撑方向不应存在较大热位移，否则改用阻尼器",
                isSnubber ? "检测到较大水平热位移，已自动推荐 B4 液压/机械阻尼器以允许慢速热胀并锁定瞬态振动。" : "适合采用 A6 刚性拉撑。");

            AddFinding(res, "REV-SB-02", "长细比限值", "GB/T 17116.1-2018",
                lambda <= 150.0 ? CheckSeverity.Pass : CheckSeverity.Fail,
                "受压撑杆长细比限值复核",
                $"λ = {Fmt(lambda, "F1")}", "≤ 150.0",
                "两端球铰接头可消除偏心弯矩，安装时严禁强制憋劲焊接。");

            double tubeWt = Math.Round(areaMm2 * l0 * 1e-9 * SteelMaterialTable.SteelDensityKgPerM3, 2);
            double pinWt = Math.Round(CalcRoundBarWeightKg(dPin, 85.0), 2);
            double earWt = Math.Round(CalcPlateWeightKg(130.0, 90.0, tEar), 2);

            AddPart(res, "1", isSnubber ? "阻尼器主体+延长管" : "无缝钢管撑杆", $"Φ{Fmt(dOut, "F1")}×{Fmt(wall, "F1")} × L={Fmt(l0, "F0")}", inp.SteelGrade.ToString(), 1, tubeWt, "GB/T 8163", isSnubber ? "含液压阻尼缸体" : "两端焊螺纹套筒");
            AddPart(res, "2", "左/右旋球铰关节接头", $"M{NormalizeMetricDiameter(dPin, 20)} 球面轴承", "40Cr", 2, Math.Round(1.4 * Math.Pow(dPin / 20.0, 2.0), 2), "GB/T 17116.3", "±15° 偏转角");
            AddPart(res, "3", "精制双剪销轴", $"Φ{Fmt(dPin, "F0")}×85", "40Cr 调质", 2, pinWt, "GB/T 882", "配开口销与平垫");
            AddPart(res, "4", "管部/生根焊接耳板", $"130×90×{Fmt(tEar, "F0")}", inp.SteelGrade.ToString(), 4, earWt, "GB/T 17116.3", "销孔 Φ" + Fmt(dPin + 1.0, "F0"));
            AddPart(res, "5", "锁紧六角螺母", $"M{NormalizeMetricDiameter(dPin, 20)}", "35#", 2, 0.18, "GB/T 6172", "锁定调节长度");
        }

        // =====================================================================
        // 4. 国标 A3 二维深化详图构建器（420×297 mm，6 分区无重叠排布）
        // =====================================================================

        private static ConnectionDrawingSheet BuildA3DrawingSheet(PipeSupportDesignInput inp, PipeSupportEngineeringResult res)
        {
            const double sheetW = 420.0;
            const double sheetH = 297.0;

            var sheet = new ConnectionDrawingSheet
            {
                SheetTitle = $"{inp.SupportId} {res.SupportTypeName}深化详图",
                SheetNumber = $"PS-{inp.SupportId}",
                ScaleText = "1:10",
                WidthMm = sheetW,
                HeightMm = sheetH
            };

            // 1. 绘制国标 A3 图框与 6 大功能分区引导框线
            DrawA3FrameAndZones(sheet);

            // 2. 主立面图（Zone 1: X[30, 195], Y[108, 286]）
            DrawMainElevationForSupport(sheet, inp, res, 112.5, 198.0);

            // 3. 侧视/剖面图 A-A（Zone 2: X[199, 295], Y[108, 286]）
            DrawSideViewForSupport(sheet, inp, res, 247.0, 198.0);

            // 4. 关键节点大样图与荷载位移参数表（Zone 3: X[30, 295], Y[9, 104]）
            DrawDetailAndLoadSummaryZone(sheet, inp, res);

            // 5. 材料明细表 BOM（Zone 4: X[299, 412], Y[154, 288]）
            DrawBomTableZone(sheet, res);

            // 6. 技术说明与规范复核摘要（Zone 5: X[299, 412], Y[54, 150]）
            DrawTechnicalNotesZone(sheet, inp, res);

            // 7. 国标标题栏（Zone 6: X[299, 415], Y[5, 50]）
            DrawTitleBlockZone(sheet, inp, res);

            return sheet;
        }

        private static void DrawA3FrameAndZones(ConnectionDrawingSheet sheet)
        {
            // 外图框 (420x297)
            AddRect(sheet, 0, 0, 420, 297, DwgLayers.Frame);
            // 内图框 (装订边 25mm，其余三边 5mm)
            AddRect(sheet, 25, 5, 415, 292, DwgLayers.Frame, 0.5);

            // 分区细分隔线
            sheet.Lines.Add(new DwgLine2D(297, 5, 297, 292, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(25, 106, 297, 106, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(197, 106, 197, 292, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(297, 152, 415, 152, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(297, 52, 415, 52, DwgLayers.Dim));

            // 分区标题
            sheet.Texts.Add(new DwgText2D(33, 284, "主立面图 (1:10)", 3.2, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(202, 284, "A-A 侧视图 (1:10)", 3.2, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(33, 98, "局部构造大样与工艺荷载参数", 3.0, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(302, 284, "材料明细表 (BOM)", 3.0, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(302, 145, "技术要求与规范复核结论", 2.8, DwgLayers.Text));
        }

        private static void DrawMainElevationForSupport(
            ConnectionDrawingSheet sheet,
            PipeSupportDesignInput inp,
            PipeSupportEngineeringResult res,
            double cx,
            double cy)
        {
            double pipeR = Clamp(inp.PipeOuterDiaMm * 0.08, 12.0, 26.0);
            double insulR = pipeR + Clamp(inp.InsulationThicknessMm * 0.06, 4.0, 12.0);
            double supH = Clamp(inp.SupportHeightMm * 0.14, 18.0, 34.0);

            // 中心十字线
            sheet.Lines.Add(new DwgLine2D(cx - 58, cy, cx + 58, cy, DwgLayers.Center, "CENTER"));
            sheet.Lines.Add(new DwgLine2D(cx, cy - 62, cx, cy + 62, DwgLayers.Center, "CENTER"));

            switch (inp.SupportType)
            {
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                    {
                        // 管道横截面 + 保温虚线圆
                        sheet.Circles.Add(new DwgCircle2D(cx, cy - 26, pipeR, DwgLayers.Outline));
                        sheet.Circles.Add(new DwgCircle2D(cx, cy - 26, pipeR - 2.2, DwgLayers.Hidden, "DASHED"));
                        if (inp.InsulationThicknessMm > 0)
                            sheet.Circles.Add(new DwgCircle2D(cx, cy - 26, insulR, DwgLayers.Hidden, "DASHED"));

                        // 管夹与吊杆
                        AddRect(sheet, cx - pipeR - 4, cy - 28, cx + pipeR + 4, cy - 24, DwgLayers.Plate);
                        sheet.Lines.Add(new DwgLine2D(cx, cy - 26 + pipeR, cx, cy + 50, DwgLayers.Outline));

                        // 顶部生根钢梁
                        AddRect(sheet, cx - 45, cy + 50, cx + 45, cy + 58, DwgLayers.Plate);
                        AddRect(sheet, cx - 6, cy + 44, cx + 6, cy + 50, DwgLayers.Plate);

                        if (inp.SupportType == ParametricStructureType.PipeSpringHanger)
                        {
                            // 可变弹簧筒体 + 内部锯齿弹簧线
                            AddRect(sheet, cx - 12, cy + 6, cx + 12, cy + 38, DwgLayers.Outline, 0.35);
                            for (int i = 0; i < 6; i++)
                            {
                                double y0 = cy + 9 + i * 4.5;
                                sheet.Lines.Add(new DwgLine2D(cx - 8, y0, cx + 8, y0 + 2.25, DwgLayers.Plate));
                                sheet.Lines.Add(new DwgLine2D(cx + 8, y0 + 2.25, cx - 8, y0 + 4.5, DwgLayers.Plate));
                            }
                            sheet.Texts.Add(new DwgText2D(cx + 15, cy + 22, res.SelectedModelCode, 2.5, DwgLayers.Text));
                        }
                        else
                        {
                            // 恒力弹簧箱体 + 杠杆摆臂
                            AddRect(sheet, cx - 22, cy + 8, cx + 22, cy + 38, DwgLayers.Outline, 0.35);
                            sheet.Circles.Add(new DwgCircle2D(cx - 8, cy + 23, 8.0, DwgLayers.Plate));
                            sheet.Lines.Add(new DwgLine2D(cx - 8, cy + 23, cx + 12, cy + 16, DwgLayers.Outline));
                            sheet.Texts.Add(new DwgText2D(cx + 25, cy + 24, res.SelectedModelCode, 2.5, DwgLayers.Text));
                        }

                        // 花篮螺栓
                        AddRect(sheet, cx - 3.5, cy - 6, cx + 3.5, cy + 3, DwgLayers.Bolt);

                        sheet.Dimensions.Add(new DwgDimLinear2D(cx + 46, cy - 26, cx + 46, cy + 50, cx + 56, true, inp.SpanOrCantileverMm, $"L={Fmt(inp.SpanOrCantileverMm, "F0")}"));
                        sheet.Dimensions.Add(new DwgDimLinear2D(cx - pipeR, cy - 26 - pipeR - 4, cx + pipeR, cy - 26 - pipeR - 4, cy - 26 - pipeR - 14, false, inp.PipeOuterDiaMm, $"Φ{Fmt(inp.PipeOuterDiaMm, "F1")}"));
                        break;
                    }

                case ParametricStructureType.PipeRiserClampSupport:
                    {
                        // 竖直立管双壁轮廓
                        AddRect(sheet, cx - pipeR, cy - 55, cx + pipeR, cy + 55, DwgLayers.Outline);
                        sheet.Lines.Add(new DwgLine2D(cx - pipeR + 2.5, cy - 55, cx - pipeR + 2.5, cy + 55, DwgLayers.Hidden, "DASHED"));
                        sheet.Lines.Add(new DwgLine2D(cx + pipeR - 2.5, cy - 55, cx + pipeR - 2.5, cy + 55, DwgLayers.Hidden, "DASHED"));

                        // 承重管夹耳臂
                        AddRect(sheet, cx - pipeR - 28, cy - 8, cx + pipeR + 28, cy + 8, DwgLayers.Plate, 0.35);
                        // 剪力耳板（位于管夹上方紧贴立管外壁）
                        AddRect(sheet, cx - pipeR - 10, cy + 8, cx - pipeR, cy + 24, DwgLayers.Plate);
                        AddRect(sheet, cx + pipeR, cy + 8, cx + pipeR + 10, cy + 24, DwgLayers.Plate);
                        // 紧固螺栓示意
                        sheet.Circles.Add(new DwgCircle2D(cx - pipeR - 18, cy, 2.2, DwgLayers.Bolt));
                        sheet.Circles.Add(new DwgCircle2D(cx + pipeR + 18, cy, 2.2, DwgLayers.Bolt));
                        // 支承钢梁
                        AddRect(sheet, cx - pipeR - 36, cy - 22, cx - pipeR - 10, cy - 8, DwgLayers.Outline);
                        AddRect(sheet, cx + pipeR + 10, cy - 22, cx + pipeR + 36, cy - 8, DwgLayers.Outline);

                        sheet.WeldSymbols.Add(new DwgWeldSymbol2D
                        {
                            ArrowX = cx + pipeR,
                            ArrowY = cy + 16,
                            KneeX = cx + pipeR + 22,
                            KneeY = cy + 32,
                            RefLineLength = 18,
                            WeldType = "DoubleFillet",
                            ArrowSideSize = $"hf={Fmt(inp.FilletWeldLegMm, "F0")}",
                            IsDoubleSided = true,
                            TailNote = inp.WeldElectrode.ToString()
                        });

                        sheet.Dimensions.Add(new DwgDimLinear2D(cx - pipeR, cy + 55, cx + pipeR, cy + 55, cy + 66, false, inp.PipeOuterDiaMm, $"Φ{Fmt(inp.PipeOuterDiaMm, "F1")}"));
                        break;
                    }

                case ParametricStructureType.PipeSwayBraceSnubber:
                    {
                        // 左侧管道截面
                        double px = cx - 44;
                        double py = cy + 14;
                        sheet.Circles.Add(new DwgCircle2D(px, py, pipeR * 0.85, DwgLayers.Outline));
                        // 管部耳板与销轴
                        AddRect(sheet, px + pipeR * 0.85, py - 6, px + pipeR * 0.85 + 12, py + 6, DwgLayers.Plate);
                        sheet.Circles.Add(new DwgCircle2D(px + pipeR * 0.85 + 8, py, 2.5, DwgLayers.Bolt));

                        // 右下生根钢构柱与耳板
                        double rx = cx + 44;
                        double ry = cy - 26;
                        AddRect(sheet, rx, ry - 20, rx + 12, ry + 26, DwgLayers.Outline);
                        AddRect(sheet, rx - 12, ry - 6, rx, ry + 6, DwgLayers.Plate);
                        sheet.Circles.Add(new DwgCircle2D(rx - 8, ry, 2.5, DwgLayers.Bolt));

                        // 斜向刚性撑杆/阻尼器双线
                        double x1 = px + pipeR * 0.85 + 8;
                        double y1 = py;
                        double x2 = rx - 8;
                        double y2 = ry;
                        double dx = x2 - x1;
                        double dy = y2 - y1;
                        double len = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1.0);
                        double nx = -dy / len * 3.5;
                        double ny = dx / len * 3.5;
                        sheet.Lines.Add(new DwgLine2D(x1 + nx, y1 + ny, x2 + nx, y2 + ny, DwgLayers.Outline));
                        sheet.Lines.Add(new DwgLine2D(x1 - nx, y1 - ny, x2 - nx, y2 - ny, DwgLayers.Outline));
                        sheet.Lines.Add(new DwgLine2D(x1, y1, x2, y2, DwgLayers.Center, "CENTER"));

                        sheet.Texts.Add(new DwgText2D(cx - 10, cy + 8, res.SelectedModelCode, 2.5, DwgLayers.Text));
                        sheet.Dimensions.Add(new DwgDimLinear2D(x1, ry - 26, x2, ry - 26, ry - 36, false, inp.BraceLengthMm, $"L0={Fmt(inp.BraceLengthMm, "F0")}"));
                        break;
                    }

                default:
                    {
                        // 管托类：导向限位 (J1/J2/J3)、固定管架 (G1/G2)、PTFE 滑动管托 (E1/E2)、PIR 保冷管托 (E6/E7)
                        double pipeCy = cy + 16;
                        sheet.Circles.Add(new DwgCircle2D(cx, pipeCy, pipeR, DwgLayers.Outline));
                        sheet.Circles.Add(new DwgCircle2D(cx, pipeCy, pipeR - 2.0, DwgLayers.Hidden, "DASHED"));
                        if (inp.InsulationThicknessMm > 0)
                            sheet.Circles.Add(new DwgCircle2D(cx, pipeCy, insulR, DwgLayers.Hidden, "DASHED"));

                        double baseY = pipeCy - pipeR - supH;
                        double baseHalfW = Clamp(pipeR * 1.35, 20.0, 36.0);

                        // 承重钢梁横截面
                        AddRect(sheet, cx - 54, baseY - 14, cx + 54, baseY, DwgLayers.Outline);

                        if (inp.SupportType == ParametricStructureType.PipeCryogenicInsulatedSupport)
                        {
                            // PIR 保冷块外环 + 双半圆管卡
                            sheet.Circles.Add(new DwgCircle2D(cx, pipeCy, insulR + 2.5, DwgLayers.Plate));
                            AddRect(sheet, cx - insulR - 10, pipeCy - 2.5, cx - insulR - 2, pipeCy + 2.5, DwgLayers.Plate);
                            AddRect(sheet, cx + insulR + 2, pipeCy - 2.5, cx + insulR + 10, pipeCy + 2.5, DwgLayers.Plate);
                            AddRect(sheet, cx - baseHalfW, baseY, cx + baseHalfW, baseY + 5, DwgLayers.Plate);
                            AddRect(sheet, cx - baseHalfW * 0.7, baseY + 5, cx + baseHalfW * 0.7, pipeCy - insulR, DwgLayers.Plate);
                        }
                        else
                        {
                            // 常规金属管托腹板与底板
                            AddRect(sheet, cx - baseHalfW, baseY + 3, cx + baseHalfW, baseY + 7, DwgLayers.Plate);
                            bool doubleWeb = inp.SupportType == ParametricStructureType.PipeAnchorFixedSupport || inp.PipeDnMm > 250;
                            if (doubleWeb)
                            {
                                AddRect(sheet, cx - baseHalfW * 0.45, baseY + 7, cx - baseHalfW * 0.45 + 3.5, pipeCy - pipeR + 2, DwgLayers.Plate);
                                AddRect(sheet, cx + baseHalfW * 0.45 - 3.5, baseY + 7, cx + baseHalfW * 0.45, pipeCy - pipeR + 2, DwgLayers.Plate);
                            }
                            else
                            {
                                AddRect(sheet, cx - 2.2, baseY + 7, cx + 2.2, pipeCy - pipeR, DwgLayers.Plate);
                            }

                            if (inp.SupportType == ParametricStructureType.PipeSlidingPtfeShoe)
                            {
                                // 不锈钢上滑板 + PTFE 下滑板
                                AddRect(sheet, cx - baseHalfW, baseY + 1.5, cx + baseHalfW, baseY + 3.0, DwgLayers.Bolt);
                                AddRect(sheet, cx - baseHalfW * 0.72, baseY, cx + baseHalfW * 0.72, baseY + 1.5, DwgLayers.Weld);
                                sheet.Texts.Add(new DwgText2D(cx + baseHalfW + 4, baseY + 2, "304+PTFE", 2.2, DwgLayers.Text));
                            }
                            else if (inp.SupportType == ParametricStructureType.PipeGuideStopSupport)
                            {
                                // 左右导向挡块（留间隙）
                                AddRect(sheet, cx - baseHalfW - 9, baseY, cx - baseHalfW - 2.5, baseY + 16, DwgLayers.Weld);
                                AddRect(sheet, cx + baseHalfW + 2.5, baseY, cx + baseHalfW + 9, baseY + 16, DwgLayers.Weld);
                                sheet.Texts.Add(new DwgText2D(cx + baseHalfW + 11, baseY + 8, $"c={Fmt(inp.GuideClearanceMm, "F0")}", 2.2, DwgLayers.Text));
                            }
                            else if (inp.SupportType == ParametricStructureType.PipeAnchorFixedSupport)
                            {
                                // 固定管架生根螺栓与止推块
                                sheet.Lines.Add(new DwgLine2D(cx - baseHalfW + 6, baseY - 12, cx - baseHalfW + 6, baseY + 10, DwgLayers.Bolt));
                                sheet.Lines.Add(new DwgLine2D(cx + baseHalfW - 6, baseY - 12, cx + baseHalfW - 6, baseY + 10, DwgLayers.Bolt));
                                AddRect(sheet, cx - baseHalfW - 7, baseY, cx - baseHalfW, baseY + 12, DwgLayers.Weld);
                                AddRect(sheet, cx + baseHalfW, baseY, cx + baseHalfW + 7, baseY + 12, DwgLayers.Weld);
                            }
                        }

                        sheet.WeldSymbols.Add(new DwgWeldSymbol2D
                        {
                            ArrowX = cx + 2.5,
                            ArrowY = baseY + 7,
                            KneeX = cx + 26,
                            KneeY = baseY + 20,
                            RefLineLength = 16,
                            WeldType = "DoubleFillet",
                            ArrowSideSize = $"hf={Fmt(inp.FilletWeldLegMm, "F0")}",
                            IsDoubleSided = true,
                            TailNote = inp.WeldElectrode.ToString()
                        });

                        sheet.Dimensions.Add(new DwgDimLinear2D(cx - pipeR, pipeCy + pipeR + 4, cx + pipeR, pipeCy + pipeR + 4, pipeCy + pipeR + 14, false, inp.PipeOuterDiaMm, $"Φ{Fmt(inp.PipeOuterDiaMm, "F1")}"));
                        sheet.Dimensions.Add(new DwgDimLinear2D(cx - 56, baseY, cx - 56, pipeCy - pipeR, cx - 64, true, inp.SupportHeightMm, $"H={Fmt(inp.SupportHeightMm, "F0")}"));
                        break;
                    }
            }
        }

        private static void DrawSideViewForSupport(
            ConnectionDrawingSheet sheet,
            PipeSupportDesignInput inp,
            PipeSupportEngineeringResult res,
            double cx,
            double cy)
        {
            double shoeHalfL = Clamp(inp.ShoeLengthMm * 0.08, 16.0, 32.0);
            double pipeHalfD = Clamp(inp.PipeOuterDiaMm * 0.07, 10.0, 22.0);

            // 侧视中线
            sheet.Lines.Add(new DwgLine2D(cx - 40, cy, cx + 40, cy, DwgLayers.Center, "CENTER"));
            sheet.Lines.Add(new DwgLine2D(cx, cy - 55, cx, cy + 55, DwgLayers.Center, "CENTER"));

            if (inp.SupportType == ParametricStructureType.PipeSpringHanger ||
                inp.SupportType == ParametricStructureType.PipeConstantSpringHanger)
            {
                // 管道水平纵断面 + 吊杆 + 弹簧侧影
                AddRect(sheet, cx - 38, cy - 26 - pipeHalfD, cx + 38, cy - 26 + pipeHalfD, DwgLayers.Outline);
                AddRect(sheet, cx - 8, cy + 8, cx + 8, cy + 38, DwgLayers.Plate);
                sheet.Lines.Add(new DwgLine2D(cx, cy - 26 + pipeHalfD, cx, cy + 52, DwgLayers.Outline));
                AddRect(sheet, cx - 22, cy + 52, cx + 22, cy + 58, DwgLayers.Outline);
            }
            else if (inp.SupportType == ParametricStructureType.PipeRiserClampSupport)
            {
                // 立管俯视/剖面（展示双半圆管夹、4颗螺栓与剪力耳板）
                sheet.Circles.Add(new DwgCircle2D(cx, cy, pipeHalfD, DwgLayers.Outline));
                sheet.Circles.Add(new DwgCircle2D(cx, cy, pipeHalfD + 3.5, DwgLayers.Plate));
                AddRect(sheet, cx - pipeHalfD - 22, cy - 4, cx - pipeHalfD - 3, cy + 4, DwgLayers.Plate);
                AddRect(sheet, cx + pipeHalfD + 3, cy - 4, cx + pipeHalfD + 22, cy + 4, DwgLayers.Plate);
                sheet.Circles.Add(new DwgCircle2D(cx - pipeHalfD - 14, cy, 2.0, DwgLayers.Bolt));
                sheet.Circles.Add(new DwgCircle2D(cx + pipeHalfD + 14, cy, 2.0, DwgLayers.Bolt));
            }
            else if (inp.SupportType == ParametricStructureType.PipeSwayBraceSnubber)
            {
                // 双耳板销轴节点大样
                AddRect(sheet, cx - 26, cy - 16, cx + 26, cy + 16, DwgLayers.Plate);
                sheet.Circles.Add(new DwgCircle2D(cx, cy, 7.0, DwgLayers.Bolt));
                sheet.Circles.Add(new DwgCircle2D(cx, cy, 4.5, DwgLayers.Outline));
                sheet.Dimensions.Add(new DwgDimLinear2D(cx - 7, cy - 22, cx + 7, cy - 22, cy - 30, false, inp.PinDiameterMm, $"Φ{Fmt(inp.PinDiameterMm, "F0")}"));
            }
            else
            {
                // 管托纵向侧视图（展示管托长度 L_shoe 及滑移/限位构造）
                double pipeCy = cy + 16;
                AddRect(sheet, cx - 40, pipeCy - pipeHalfD, cx + 40, pipeCy + pipeHalfD, DwgLayers.Outline);
                double baseY = pipeCy - pipeHalfD - 22.0;
                AddRect(sheet, cx - shoeHalfL, baseY + 3, cx + shoeHalfL, pipeCy - pipeHalfD, DwgLayers.Plate);
                AddRect(sheet, cx - shoeHalfL, baseY, cx + shoeHalfL, baseY + 3, DwgLayers.Plate);
                AddRect(sheet, cx - 36, baseY - 12, cx + 36, baseY, DwgLayers.Outline);

                sheet.Dimensions.Add(new DwgDimLinear2D(cx - shoeHalfL, baseY - 16, cx + shoeHalfL, baseY - 16, baseY - 24, false, inp.ShoeLengthMm, $"L={Fmt(inp.ShoeLengthMm, "F0")}"));
            }
        }

        private static void DrawDetailAndLoadSummaryZone(
            ConnectionDrawingSheet sheet,
            PipeSupportDesignInput inp,
            PipeSupportEngineeringResult res)
        {
            // 左侧：关键工程荷载与热位移汇总表（X[34, 175], Y[14, 92]）
            double x0 = 34.0;
            double yTop = 92.0;
            double rowH = 9.0;
            string[][] rows =
            {
                new[] { "管线位号", inp.PipeLineNumber, "公称管径 / 外径", $"DN{Fmt(inp.PipeDnMm, "F0")} / Φ{Fmt(inp.PipeOuterDiaMm, "F1")}" },
                new[] { "介质温度", $"{Fmt(inp.OperatingTempC, "F0")} °C", "绝热层厚", $"{Fmt(inp.InsulationThicknessMm, "F0")} mm" },
                new[] { "垂直荷载 Fv", $"{Fmt(inp.VerticalLoadKn)} kN", "轴向推力 Fa", $"{Fmt(inp.AxialForceKn)} kN" },
                new[] { "侧向推力 Fl", $"{Fmt(inp.LateralForceKn)} kN", "附加弯矩 M", $"{Fmt(inp.MomentKnM)} kN·m" },
                new[] { "热位移 ΔX/ΔY", $"{Fmt(inp.ThermalDispXMm, "F1")} / {Fmt(inp.ThermalDispYMm, "F1")} mm", "竖向位移 ΔZ", $"{Fmt(inp.ThermalDispZMm, "F1")} mm" },
                new[] { "选型代号", res.SelectedModelCode, "钢材 / 焊条", $"{inp.SteelGrade} / {inp.WeldElectrode}" },
                new[] { "最大应力比", $"{Fmt(res.MaxUtilizationRatio, "F3")}", "综合结论", res.IsSafe ? "合格 (PASS)" : "超限 (FAIL)" }
            };

            double[] colW = { 34, 48, 36, 48 };
            double totalW = colW.Sum();
            for (int r = 0; r <= rows.Length; r++)
            {
                double y = yTop - r * rowH;
                sheet.Lines.Add(new DwgLine2D(x0, y, x0 + totalW, y, DwgLayers.Dim));
            }
            double cx = x0;
            for (int c = 0; c <= colW.Length; c++)
            {
                sheet.Lines.Add(new DwgLine2D(cx, yTop, cx, yTop - rows.Length * rowH, DwgLayers.Dim));
                if (c < colW.Length) cx += colW[c];
            }
            for (int r = 0; r < rows.Length; r++)
            {
                double yText = yTop - r * rowH - 6.0;
                double tx = x0;
                for (int c = 0; c < 4; c++)
                {
                    sheet.Texts.Add(new DwgText2D(tx + 1.8, yText, rows[r][c], 2.1, DwgLayers.Text));
                    tx += colW[c];
                }
            }

            // 右侧：关键计算步摘要（X[206, 292], Y[14, 92]）
            sheet.Texts.Add(new DwgText2D(206, 89, "主要力学验算摘要：", 2.5, DwgLayers.Text));
            double sy = 80.0;
            foreach (CalculationStep step in res.Steps.Take(7))
            {
                string line = $"{step.StepId} {Truncate(step.Name, 12)}: η={Fmt(step.UtilizationRatio, "F2")} [{GetStatusShort(step.Status)}]";
                sheet.Texts.Add(new DwgText2D(206, sy, line, 2.0, DwgLayers.Text));
                sy -= 8.8;
            }
        }

        private static void DrawBomTableZone(ConnectionDrawingSheet sheet, PipeSupportEngineeringResult res)
        {
            double x0 = 300.0;
            double yTop = 280.0;
            double rowH = 7.8;
            double[] colW = { 10, 34, 34, 16, 8, 11 }; // 总宽 113mm (300..413)
            string[] headers = { "件号", "名称", "规格", "材质", "数", "重kg" };

            int maxRows = Math.Min(res.Parts.Count, 12);
            int totalRows = maxRows + 2; // 表头 + 数据行 + 合计行

            for (int r = 0; r <= totalRows; r++)
            {
                double y = yTop - r * rowH;
                sheet.Lines.Add(new DwgLine2D(x0, y, x0 + colW.Sum(), y, DwgLayers.Dim));
            }
            double cx = x0;
            for (int c = 0; c <= colW.Length; c++)
            {
                sheet.Lines.Add(new DwgLine2D(cx, yTop, cx, yTop - totalRows * rowH, DwgLayers.Dim));
                if (c < colW.Length) cx += colW[c];
            }

            // 表头
            double hx = x0;
            for (int c = 0; c < headers.Length; c++)
            {
                sheet.Texts.Add(new DwgText2D(hx + 1.0, yTop - 5.2, headers[c], 2.0, DwgLayers.Text));
                hx += colW[c];
            }

            // 数据行
            for (int i = 0; i < maxRows; i++)
            {
                PipeSupportPartItem p = res.Parts[i];
                double yText = yTop - (i + 1) * rowH - 5.2;
                string[] vals =
                {
                    p.PartNo,
                    Truncate(p.Name, 10),
                    Truncate(p.Specification, 14),
                    Truncate(p.Material, 6),
                    p.Quantity.ToString(Inv),
                    Fmt(p.TotalWeightKg, "F1")
                };
                double rx = x0;
                for (int c = 0; c < vals.Length; c++)
                {
                    sheet.Texts.Add(new DwgText2D(rx + 1.0, yText, vals[c], 1.85, DwgLayers.Text));
                    rx += colW[c];
                }
            }

            // 合计行
            double sumY = yTop - (maxRows + 1) * rowH - 5.2;
            sheet.Texts.Add(new DwgText2D(x0 + 2.0, sumY, "合 计 总 重 (kg)", 2.0, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(x0 + colW.Take(5).Sum() + 1.0, sumY, Fmt(res.TotalWeightKg, "F1"), 2.0, DwgLayers.Text));
        }

        private static void DrawTechnicalNotesZone(
            ConnectionDrawingSheet sheet,
            PipeSupportDesignInput inp,
            PipeSupportEngineeringResult res)
        {
            sheet.Notes.Add($"1. 执行规范：{res.ApplicableStandardsSummary}。");
            sheet.Notes.Add($"2. 钢材牌号：{inp.SteelGrade}，焊条：{inp.WeldElectrode}，未注角焊缝 hf={Fmt(inp.FilletWeldLegMm, "F0")} mm。");
            sheet.Notes.Add("3. 所有钢构件除锈至 Sa2.5 级，涂环氧富锌底漆两道、面漆两道（不锈钢件除外）。");
            sheet.Notes.Add("4. 弹簧支吊架水压试验期间保持锁定销锁死，试压后方可解除并复核冷态刻度。");
            sheet.Notes.Add($"5. 规范复核：通过 {res.Review.PassCount} / 警告 {res.Review.WarningCount} / 不通过 {res.Review.FailCount}，总评 {(res.IsSafe ? "合格" : "需整改")}。");

            double y = 136.0;
            foreach (string note in sheet.Notes)
            {
                foreach (string wrapped in WrapText(note, 34))
                {
                    if (y < 56.0) break;
                    sheet.Texts.Add(new DwgText2D(301.0, y, wrapped, 1.9, DwgLayers.Text));
                    y -= 5.4;
                }
            }
        }

        private static void DrawTitleBlockZone(
            ConnectionDrawingSheet sheet,
            PipeSupportDesignInput inp,
            PipeSupportEngineeringResult res)
        {
            AddRect(sheet, 297, 5, 415, 52, DwgLayers.Frame, 0.35);
            sheet.Lines.Add(new DwgLine2D(297, 40, 415, 40, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(297, 28, 415, 28, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(297, 16, 415, 16, DwgLayers.Dim));
            sheet.Lines.Add(new DwgLine2D(356, 5, 356, 28, DwgLayers.Dim));

            sheet.Texts.Add(new DwgText2D(300, 43.5, Truncate(inp.ProjectName, 24), 2.8, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(300, 31.5, $"{inp.SupportId} {res.SupportTypeName} ({res.SelectedModelCode})", 2.4, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(300, 19.5, $"设计: {Truncate(inp.Designer, 10)}", 2.1, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(359, 19.5, $"复核: {Truncate(inp.Reviewer, 10)}", 2.1, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(300, 8.5, $"比例: {sheet.ScaleText}  图号: {sheet.SheetNumber}", 2.0, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(359, 8.5, $"日期: {res.CalculatedAtUtc.ToLocalTime():yyyy-MM-dd}", 2.0, DwgLayers.Text));
        }

        // =====================================================================
        // 5. 单支吊架 Markdown / HTML 计算书报告生成
        // =====================================================================

        private static string GenerateSingleMarkdownReport(PipeSupportEngineeringResult res)
        {
            PipeSupportDesignInput inp = res.Input;
            var sb = new StringBuilder(8192);

            sb.AppendLine($"# 工业管道支吊架工程计算书与规范复核报告 — {inp.SupportId}");
            sb.AppendLine();
            sb.AppendLine("| 项目 | 内容 | 项目 | 内容 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            sb.AppendLine($"| **工程名称** | {Md(inp.ProjectName)} | **支吊架编号** | `{Md(inp.SupportId)}` |");
            sb.AppendLine($"| **支吊架类型** | {Md(res.SupportTypeName)} | **手册选型代号** | **`{Md(res.SelectedModelCode)}`** |");
            sb.AppendLine($"| **管线位号** | `{Md(inp.PipeLineNumber)}` | **公称直径 / 外径** | DN{Fmt(inp.PipeDnMm, "F0")} / Φ{Fmt(inp.PipeOuterDiaMm, "F1")} mm |");
            sb.AppendLine($"| **设计人 / 复核人** | {Md(inp.Designer)} / {Md(inp.Reviewer)} | **生成日期** | {res.CalculatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm} |");
            sb.AppendLine($"| **最大应力比 η_max** | **{Fmt(res.MaxUtilizationRatio, "F3")}** | **综合安全结论** | **{(res.IsSafe ? "✅ 合格 (PASS)" : "❌ 不合格 (FAIL)")}** |");
            sb.AppendLine($"| **规范复核统计** | 通过 {res.Review.PassCount} / 警告 {res.Review.WarningCount} / 不通过 {res.Review.FailCount} | **组件估算总重** | **{Fmt(res.TotalWeightKg, "F2")} kg** |");
            sb.AppendLine();

            sb.AppendLine("## 一、设计依据与采用规范");
            sb.AppendLine();
            sb.AppendLine($"- 主要适用标准：{res.ApplicableStandardsSummary}");
            sb.AppendLine("- 通用钢结构强度与连接验算依据：`GB 50017-2017`《钢结构设计标准》");
            sb.AppendLine();

            sb.AppendLine("## 二、工艺条件、设计荷载与关键推导参数");
            sb.AppendLine();
            sb.AppendLine("| 参数名称 | 数值 | 参数名称 | 数值 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            sb.AppendLine($"| 介质工作温度 | {Fmt(inp.OperatingTempC, "F1")} °C | 绝热/保冷厚度 | {Fmt(inp.InsulationThicknessMm, "F0")} mm |");
            sb.AppendLine($"| 垂直工作荷载 Fv | {Fmt(inp.VerticalLoadKn)} kN | 轴向推力 Fa | {Fmt(inp.AxialForceKn)} kN |");
            sb.AppendLine($"| 侧向推力 Fl | {Fmt(inp.LateralForceKn)} kN | 作用弯矩 M | {Fmt(inp.MomentKnM)} kN·m |");
            sb.AppendLine($"| 热位移 ΔX / ΔY / ΔZ | {Fmt(inp.ThermalDispXMm, "F1")} / {Fmt(inp.ThermalDispYMm, "F1")} / {Fmt(inp.ThermalDispZMm, "F1")} mm | 钢材 / 焊条 | {inp.SteelGrade} / {inp.WeldElectrode} |");
            sb.AppendLine();

            if (res.KeyParameters.Count > 0)
            {
                sb.AppendLine("### 关键选型与构造参数");
                sb.AppendLine();
                sb.AppendLine("| 参数项 | 工程取值 |");
                sb.AppendLine("| :--- | :--- |");
                foreach (KeyValuePair<string, string> kv in res.KeyParameters)
                {
                    sb.AppendLine($"| {Md(kv.Key)} | {Md(kv.Value)} |");
                }
                sb.AppendLine();
            }

            sb.AppendLine("## 三、规范力学分步计算书");
            sb.AppendLine();
            sb.AppendLine("| 编号 | 验算项目 | 依据规范条款 | 验算公式与数值代入 | 计算值 / 许用值 | 利用率 η | 结论 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :---: | :---: | :---: |");
            foreach (CalculationStep s in res.Steps)
            {
                sb.AppendLine($"| `{s.StepId}` | {Md(s.Name)} | {Md(s.ClauseReference)} | {Md(s.Formula)}<br/>{Md(s.Substitution)} | {Fmt(s.DemandValue, "F2")} / {Fmt(s.CapacityValue, "F2")} {Md(s.Unit)} | {Fmt(s.UtilizationRatio, "F3")} | {GetStatusBadgeMd(s.Status)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 四、规范复核审查意见");
            sb.AppendLine();
            sb.AppendLine("| 编号 | 审查项 | 规范条款 | 实际值 | 规范要求 | 状态 | 建议措施 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :---: | :--- |");
            foreach (ReviewFinding f in res.Review.Findings)
            {
                sb.AppendLine($"| `{f.FindingId}` | {Md(f.Title)} | {Md(f.CodeClause)} | {Md(f.ActualValue)} | {Md(f.RequiredValue)} | {GetStatusBadgeMd(f.Severity)} | {Md(f.Recommendation)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 五、零件与标准件材料明细表 (BOM)");
            sb.AppendLine();
            sb.AppendLine("| 件号 | 名称 | 规格型号 | 材质 | 数量 | 单重 (kg) | 总重 (kg) | 标准/备注 |");
            sb.AppendLine("| :---: | :--- | :--- | :--- | :---: | :---: | :---: | :--- |");
            foreach (PipeSupportPartItem p in res.Parts)
            {
                sb.AppendLine($"| {Md(p.PartNo)} | {Md(p.Name)} | {Md(p.Specification)} | {Md(p.Material)} | {p.Quantity} | {Fmt(p.UnitWeightKg, "F2")} | {Fmt(p.TotalWeightKg, "F2")} | {Md(p.StandardRef)} {Md(p.Remark)} |");
            }
            sb.AppendLine($"| **合计** | — | — | — | **{res.Parts.Sum(x => x.Quantity)}** | — | **{Fmt(res.TotalWeightKg, "F2")}** | — |");
            sb.AppendLine();

            sb.AppendLine("## 六、综合结论");
            sb.AppendLine();
            sb.AppendLine(res.Review.ExecutiveSummary);

            return sb.ToString();
        }

        private static string GenerateSingleHtmlReport(PipeSupportEngineeringResult res)
        {
            PipeSupportDesignInput inp = res.Input;
            var sb = new StringBuilder(12288);
            sb.AppendLine("<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\" />");
            sb.AppendLine($"<title>{H(inp.SupportId)} {H(res.SupportTypeName)}计算书</title>");
            sb.AppendLine(BuildReportCss());
            sb.AppendLine("</head><body><div class=\"sheet\">");

            // 抬头
            sb.AppendLine("<div class=\"header\">");
            sb.AppendLine($"<div><h1>工业管道支吊架工程计算书与规范复核报告</h1><div class=\"subtitle\">{H(inp.ProjectName)} · 管线号 {H(inp.PipeLineNumber)} · 依据 {H(res.ApplicableStandardsSummary)}</div></div>");
            sb.AppendLine($"<div class=\"status-pill {(res.IsSafe ? "pass" : "fail")}\">{(res.IsSafe ? "综合合格 PASS" : "存在超限 FAIL")}</div>");
            sb.AppendLine("</div>");

            // KPI 卡片
            sb.AppendLine("<div class=\"kpi-grid\">");
            AppendKpiCard(sb, "支吊架编号 / 型号", $"{inp.SupportId} / {res.SelectedModelCode}", res.SupportTypeName);
            AppendKpiCard(sb, "最大应力比 η_max", Fmt(res.MaxUtilizationRatio, "F3"), res.MaxUtilizationRatio <= 1.0 ? "满足 ≤ 1.000" : "超出承载限值");
            AppendKpiCard(sb, "规范复核统计", $"通过 {res.Review.PassCount} / 警告 {res.Review.WarningCount} / 驳回 {res.Review.FailCount}", "含构造与工艺复核");
            AppendKpiCard(sb, "组件估算总重", $"{Fmt(res.TotalWeightKg, "F2")} kg", $"共 {res.Parts.Count} 项零件 / {res.Parts.Sum(x => x.Quantity)} 件");
            sb.AppendLine("</div>");

            // 基本参数表
            sb.AppendLine("<h2>一、工艺参数、荷载条件与选型摘要</h2>");
            sb.AppendLine("<table><tbody>");
            sb.AppendLine($"<tr><th>公称管径 / 外径</th><td>DN{Fmt(inp.PipeDnMm, "F0")} / Φ{Fmt(inp.PipeOuterDiaMm, "F1")} mm</td><th>介质温度 / 绝热厚</th><td>{Fmt(inp.OperatingTempC, "F1")} °C / {Fmt(inp.InsulationThicknessMm, "F0")} mm</td></tr>");
            sb.AppendLine($"<tr><th>垂直荷载 Fv / 轴向力 Fa</th><td>{Fmt(inp.VerticalLoadKn)} kN / {Fmt(inp.AxialForceKn)} kN</td><th>侧向力 Fl / 弯矩 M</th><td>{Fmt(inp.LateralForceKn)} kN / {Fmt(inp.MomentKnM)} kN·m</td></tr>");
            sb.AppendLine($"<tr><th>三维热位移 ΔX/ΔY/ΔZ</th><td>{Fmt(inp.ThermalDispXMm, "F1")} / {Fmt(inp.ThermalDispYMm, "F1")} / {Fmt(inp.ThermalDispZMm, "F1")} mm</td><th>材料与焊条</th><td>{inp.SteelGrade} / 吊杆 {inp.RodSteelGrade} / {inp.WeldElectrode}</td></tr>");
            sb.AppendLine("</tbody></table>");

            // 分步计算表
            sb.AppendLine("<h2>二、规范力学分步计算书</h2>");
            sb.AppendLine("<table><thead><tr><th>编号</th><th>验算项与规范条款</th><th>公式与代入</th><th>计算 / 许用</th><th>利用率</th><th>状态</th></tr></thead><tbody>");
            foreach (CalculationStep s in res.Steps)
            {
                string pct = Fmt(Clamp(s.UtilizationRatio * 100.0, 0.0, 100.0), "F0");
                string cls = GetSeverityCss(s.Status);
                sb.AppendLine("<tr>");
                sb.AppendLine($"<td><code>{H(s.StepId)}</code></td>");
                sb.AppendLine($"<td><strong>{H(s.Name)}</strong><div class=\"muted\">{H(s.ClauseReference)}</div></td>");
                sb.AppendLine($"<td><div class=\"formula\">{H(s.Formula)}</div><div class=\"sub\">{H(s.Substitution)}</div></td>");
                sb.AppendLine($"<td class=\"num\">{Fmt(s.DemandValue, "F2")} / {Fmt(s.CapacityValue, "F2")} {H(s.Unit)}</td>");
                sb.AppendLine($"<td><div class=\"bar-wrap\"><div class=\"bar {cls}\" style=\"width:{pct}%\"></div></div><div class=\"num\">{Fmt(s.UtilizationRatio, "F3")}</div></td>");
                sb.AppendLine($"<td><span class=\"badge {cls}\">{GetStatusTextZh(s.Status)}</span></td>");
                sb.AppendLine("</tr>");
            }
            sb.AppendLine("</tbody></table>");

            // 规范复核表
            sb.AppendLine("<h2>三、规范复核审查意见</h2>");
            sb.AppendLine("<table><thead><tr><th>编号</th><th>审查内容与条款</th><th>实际值</th><th>规范要求</th><th>状态</th><th>工程建议</th></tr></thead><tbody>");
            foreach (ReviewFinding f in res.Review.Findings)
            {
                sb.AppendLine($"<tr><td><code>{H(f.FindingId)}</code></td><td><strong>{H(f.Title)}</strong><div class=\"muted\">{H(f.CodeClause)}</div></td><td>{H(f.ActualValue)}</td><td>{H(f.RequiredValue)}</td><td><span class=\"badge {GetSeverityCss(f.Severity)}\">{GetStatusTextZh(f.Severity)}</span></td><td>{H(f.Recommendation)}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");

            // BOM 表
            sb.AppendLine("<h2>四、零件与标准件材料明细表 (BOM)</h2>");
            sb.AppendLine("<table><thead><tr><th>件号</th><th>名称</th><th>规格型号</th><th>材质</th><th class=\"num\">数量</th><th class=\"num\">单重 (kg)</th><th class=\"num\">总重 (kg)</th><th>标准与备注</th></tr></thead><tbody>");
            foreach (PipeSupportPartItem p in res.Parts)
            {
                sb.AppendLine($"<tr><td>{H(p.PartNo)}</td><td>{H(p.Name)}</td><td>{H(p.Specification)}</td><td>{H(p.Material)}</td><td class=\"num\">{p.Quantity}</td><td class=\"num\">{Fmt(p.UnitWeightKg, "F2")}</td><td class=\"num\">{Fmt(p.TotalWeightKg, "F2")}</td><td>{H(p.StandardRef)} {H(p.Remark)}</td></tr>");
            }
            sb.AppendLine($"<tr class=\"total-row\"><td colspan=\"4\">合计</td><td class=\"num\">{res.Parts.Sum(x => x.Quantity)}</td><td></td><td class=\"num\">{Fmt(res.TotalWeightKg, "F2")}</td><td>单位：kg</td></tr>");
            sb.AppendLine("</tbody></table>");

            string stepClauses = string.Join("；", res.Steps
                .Select(x => x.ClauseReference)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase));
            sb.AppendLine("<h2>五、计算依据、公式过程与来源</h2>");
            sb.AppendLine("<table><tbody>");
            sb.AppendLine("<tr><th style=\"width:22%\">计算逻辑</th><td>先按管道荷载、热位移与支吊架型式确定设计工况，再逐项完成强度、稳定、刚度及构造复核；每个验算项给出需求值、承载力/限值、利用率与判定状态。</td></tr>");
            sb.AppendLine("<tr><th>公式与计算过程</th><td>见第二节“规范力学分步计算书”的“公式与代入”列；计算过程保留符号公式、参数代入值、需求值与承载力，便于逐项复核。</td></tr>");
            sb.AppendLine($"<tr><th>依据规范 / 条款</th><td>{H(res.ApplicableStandardsSummary)}{(string.IsNullOrWhiteSpace(stepClauses) ? string.Empty : "；" + H(stepClauses))}</td></tr>");
            sb.AppendLine("<tr><th>计算来源</th><td>SteelStructureSuite 2.2.0 内置工业管道支吊架工程计算引擎（本机离线计算，不调用外部服务）。</td></tr>");
            sb.AppendLine("<tr><th>适用范围</th><td>方案设计、初步选型与施工图深化复核参考；不替代项目级管道应力分析、荷载组合与审图。</td></tr>");
            sb.AppendLine("</tbody></table>");

            sb.AppendLine($"<div class=\"summary-box\"><strong>综合结论：</strong>{H(res.Review.ExecutiveSummary)}</div>");
            sb.AppendLine("<div class=\"review-warning\">警告：本计算书由软件自动生成，所有公式、参数、荷载取值、支吊架选型、连接构造与规范适用性均需由注册结构工程师及专业负责人结合管道应力分析、现场条件和项目审图要求进行人工复核。未经人工复核签署，不得直接作为施工制造或工程验收依据。</div>");
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }

        // =====================================================================
        // 6. 批量汇总报告（Markdown 与 HTML）
        // =====================================================================

        /// <summary>
        /// 生成多支吊架批量工程汇总计算书与材料清单报告（Markdown）
        /// </summary>
        public static string GenerateBatchMarkdownReport(
            IEnumerable<PipeSupportEngineeringResult> results,
            string projectName = null)
        {
            List<PipeSupportEngineeringResult> list = (results ?? Enumerable.Empty<PipeSupportEngineeringResult>())
                .Where(r => r != null)
                .ToList();

            string proj = !string.IsNullOrWhiteSpace(projectName)
                ? projectName
                : (list.FirstOrDefault()?.Input?.ProjectName ?? "工业管道支吊架批量工程");

            int passCount = list.Count(r => r.IsSafe && r.Review.WarningCount == 0);
            int warnCount = list.Count(r => r.IsSafe && r.Review.WarningCount > 0);
            int failCount = list.Count(r => !r.IsSafe);
            double totalWt = list.Sum(r => r.TotalWeightKg);
            double maxUtil = list.Count > 0 ? list.Max(r => r.MaxUtilizationRatio) : 0.0;

            var sb = new StringBuilder(16384);
            sb.AppendLine($"# {proj} — 工业管道支吊架批量工程汇总报告");
            sb.AppendLine();
            sb.AppendLine($"- **统计时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- **支吊架总数**：**{list.Count}** 套（完全通过 **{passCount}** 套 / 含警告通过 **{warnCount}** 套 / 不合格 **{failCount}** 套）");
            sb.AppendLine($"- **全批最大应力比 η_max**：**{Fmt(maxUtil, "F3")}**");
            sb.AppendLine($"- **全批组件估算总重**：**{Fmt(totalWt, "F2")} kg**");
            sb.AppendLine();

            sb.AppendLine("## 一、支吊架选型与验算总览表");
            sb.AppendLine();
            sb.AppendLine("| 序号 | 编号 | 管线号 | 支吊架类型 | 手册选型代号 | DN | 垂直荷载 (kN) | 最大应力比 | 总重 (kg) | 结论 |");
            sb.AppendLine("| :---: | :--- | :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: |");
            for (int i = 0; i < list.Count; i++)
            {
                PipeSupportEngineeringResult r = list[i];
                sb.AppendLine($"| {i + 1} | `{Md(r.Input.SupportId)}` | `{Md(r.Input.PipeLineNumber)}` | {Md(r.SupportTypeName)} | `{Md(r.SelectedModelCode)}` | DN{Fmt(r.Input.PipeDnMm, "F0")} | {Fmt(r.Input.VerticalLoadKn)} | {Fmt(r.MaxUtilizationRatio, "F3")} | {Fmt(r.TotalWeightKg, "F2")} | {(r.IsSafe ? "✅ 合格" : "❌ 不合格")} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 二、全批汇总材料统计表 (按材质分组)");
            sb.AppendLine();
            sb.AppendLine("| 材质 | 零件项数 | 总数量 | 汇总重量 (kg) |");
            sb.AppendLine("| :--- | :---: | :---: | :---: |");
            var matGroups = list.SelectMany(r => r.Parts)
                .GroupBy(p => string.IsNullOrWhiteSpace(p.Material) ? "未注明" : p.Material)
                .OrderByDescending(g => g.Sum(x => x.TotalWeightKg));
            foreach (var g in matGroups)
            {
                sb.AppendLine($"| {Md(g.Key)} | {g.Count()} | {g.Sum(x => x.Quantity)} | {Fmt(g.Sum(x => x.TotalWeightKg), "F2")} |");
            }
            sb.AppendLine($"| **总计** | **{list.Sum(r => r.Parts.Count)}** | **{list.Sum(r => r.Parts.Sum(p => p.Quantity))}** | **{Fmt(totalWt, "F2")}** |");
            sb.AppendLine();

            sb.AppendLine("## 三、重点整改与复核警示清单");
            sb.AppendLine();
            var issues = list.SelectMany(r => r.Review.Findings
                    .Where(f => f.Severity != CheckSeverity.Pass)
                    .Select(f => new { r.Input.SupportId, r.SupportTypeName, Finding = f }))
                .ToList();
            if (issues.Count == 0)
            {
                sb.AppendLine("> 全批支吊架规范复核均无警告或不合格项。");
            }
            else
            {
                sb.AppendLine("| 支吊架编号 | 类型 | 审查项 | 状态 | 实际值 / 要求值 | 处理建议 |");
                sb.AppendLine("| :--- | :--- | :--- | :---: | :--- | :--- |");
                foreach (var item in issues)
                {
                    sb.AppendLine($"| `{Md(item.SupportId)}` | {Md(item.SupportTypeName)} | {Md(item.Finding.Title)} | {GetStatusBadgeMd(item.Finding.Severity)} | {Md(item.Finding.ActualValue)} / {Md(item.Finding.RequiredValue)} | {Md(item.Finding.Recommendation)} |");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// 生成多支吊架批量工程汇总计算书与材料清单报告（打印级 A4 HTML）
        /// </summary>
        public static string GenerateBatchHtmlReport(
            IEnumerable<PipeSupportEngineeringResult> results,
            string projectName = null)
        {
            List<PipeSupportEngineeringResult> list = (results ?? Enumerable.Empty<PipeSupportEngineeringResult>())
                .Where(r => r != null)
                .ToList();

            string proj = !string.IsNullOrWhiteSpace(projectName)
                ? projectName
                : (list.FirstOrDefault()?.Input?.ProjectName ?? "工业管道支吊架批量工程");

            int passCount = list.Count(r => r.IsSafe);
            int failCount = list.Count(r => !r.IsSafe);
            double totalWt = list.Sum(r => r.TotalWeightKg);
            double maxUtil = list.Count > 0 ? list.Max(r => r.MaxUtilizationRatio) : 0.0;

            var sb = new StringBuilder(16384);
            sb.AppendLine("<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\" />");
            sb.AppendLine($"<title>{H(proj)} - 管道支吊架批量汇总报告</title>");
            sb.AppendLine(BuildReportCss());
            sb.AppendLine("</head><body><div class=\"sheet\">");

            sb.AppendLine("<div class=\"header\">");
            sb.AppendLine($"<div><h1>工业管道支吊架批量工程汇总报告</h1><div class=\"subtitle\">{H(proj)} · 生成时间 {DateTime.Now:yyyy-MM-dd HH:mm}</div></div>");
            sb.AppendLine($"<div class=\"status-pill {(failCount == 0 ? "pass" : "fail")}\">{(failCount == 0 ? "全批合格 PASS" : $"存在 {failCount} 项超限")}</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"kpi-grid\">");
            AppendKpiCard(sb, "支吊架总套数", $"{list.Count} 套", $"合格 {passCount} / 不合格 {failCount}");
            AppendKpiCard(sb, "全批最大应力比", Fmt(maxUtil, "F3"), maxUtil <= 1.0 ? "全批满足承载力" : "存在超限支吊架");
            AppendKpiCard(sb, "全批估算总重", $"{Fmt(totalWt, "F2")} kg", $"约 {Fmt(totalWt / 1000.0, "F3")} t");
            AppendKpiCard(sb, "涵盖规范体系", "HG/T 21629 · GB/T 17116", "SH/T 3073 · NB/T 47039 · 25S402");
            sb.AppendLine("</div>");

            sb.AppendLine("<h2>一、支吊架选型与力学验算总表</h2>");
            sb.AppendLine("<table><thead><tr><th>编号</th><th>管线号</th><th>类型</th><th>手册选型</th><th>DN</th><th class=\"num\">Fv (kN)</th><th class=\"num\">η_max</th><th class=\"num\">总重 (kg)</th><th>结论</th></tr></thead><tbody>");
            foreach (PipeSupportEngineeringResult r in list)
            {
                string cls = r.IsSafe ? "pass" : "fail";
                sb.AppendLine($"<tr><td><code>{H(r.Input.SupportId)}</code></td><td>{H(r.Input.PipeLineNumber)}</td><td>{H(r.SupportTypeName)}</td><td><strong>{H(r.SelectedModelCode)}</strong></td><td>DN{Fmt(r.Input.PipeDnMm, "F0")}</td><td class=\"num\">{Fmt(r.Input.VerticalLoadKn)}</td><td class=\"num\">{Fmt(r.MaxUtilizationRatio, "F3")}</td><td class=\"num\">{Fmt(r.TotalWeightKg, "F2")}</td><td><span class=\"badge {cls}\">{(r.IsSafe ? "合格" : "不合格")}</span></td></tr>");
            }
            sb.AppendLine($"<tr class=\"total-row\"><td colspan=\"7\">全批合计</td><td class=\"num\">{Fmt(totalWt, "F2")}</td><td>{list.Count} 套</td></tr>");
            sb.AppendLine("</tbody></table>");

            sb.AppendLine("<h2>二、全批汇总材料表（按材质）</h2>");
            sb.AppendLine("<table><thead><tr><th>材质</th><th class=\"num\">明细项数</th><th class=\"num\">总件数</th><th class=\"num\">总重 (kg)</th></tr></thead><tbody>");
            var matGroups = list.SelectMany(r => r.Parts)
                .GroupBy(p => string.IsNullOrWhiteSpace(p.Material) ? "未注明" : p.Material)
                .OrderByDescending(g => g.Sum(x => x.TotalWeightKg));
            foreach (var g in matGroups)
            {
                sb.AppendLine($"<tr><td>{H(g.Key)}</td><td class=\"num\">{g.Count()}</td><td class=\"num\">{g.Sum(x => x.Quantity)}</td><td class=\"num\">{Fmt(g.Sum(x => x.TotalWeightKg), "F2")}</td></tr>");
            }
            sb.AppendLine($"<tr class=\"total-row\"><td>合计</td><td class=\"num\">{list.Sum(r => r.Parts.Count)}</td><td class=\"num\">{list.Sum(r => r.Parts.Sum(p => p.Quantity))}</td><td class=\"num\">{Fmt(totalWt, "F2")}</td></tr>");
            sb.AppendLine("</tbody></table>");

            sb.AppendLine("<div class=\"review-warning\">警告：批量汇总结果由软件自动计算，需逐套核对支吊架编号、型式、管径、荷载、材质、热位移与规范条款，并由注册结构工程师及专业负责人人工复核后方可用于施工图或制造。</div>");
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }

        // =====================================================================
        // 7. 内部工具函数（归一化、力学公式、几何重量与格式化）
        // =====================================================================

        private static PipeSupportDesignInput NormalizeInput(PipeSupportDesignInput src)
        {
            double dn = src.PipeDnMm > 0 ? src.PipeDnMm : 200.0;
            double od = src.PipeOuterDiaMm > 0 ? src.PipeOuterDiaMm : LookupPipeOuterDia(dn);

            return new PipeSupportDesignInput
            {
                SupportId = string.IsNullOrWhiteSpace(src.SupportId) ? "PS-01" : src.SupportId.Trim(),
                SupportLabel = src.SupportLabel ?? string.Empty,
                ProjectName = string.IsNullOrWhiteSpace(src.ProjectName) ? "工业装置工艺管道支吊架工程" : src.ProjectName.Trim(),
                PipeLineNumber = string.IsNullOrWhiteSpace(src.PipeLineNumber) ? "P-101" : src.PipeLineNumber.Trim(),
                Designer = string.IsNullOrWhiteSpace(src.Designer) ? "SteelStructureSuite" : src.Designer.Trim(),
                Reviewer = string.IsNullOrWhiteSpace(src.Reviewer) ? "规范复核引擎" : src.Reviewer.Trim(),
                SupportType = src.SupportType,
                PipeDnMm = dn,
                PipeOuterDiaMm = od,
                InsulationThicknessMm = Math.Max(src.InsulationThicknessMm, 0.0),
                OperatingTempC = src.OperatingTempC,
                AmbientTempC = src.AmbientTempC == 0 ? 30.0 : src.AmbientTempC,
                RelativeHumidityPercent = src.RelativeHumidityPercent <= 0 ? 80.0 : src.RelativeHumidityPercent,
                VerticalLoadKn = src.VerticalLoadKn,
                AxialForceKn = src.AxialForceKn,
                LateralForceKn = src.LateralForceKn,
                MomentKnM = src.MomentKnM,
                ThermalDispXMm = src.ThermalDispXMm,
                ThermalDispYMm = src.ThermalDispYMm,
                ThermalDispZMm = src.ThermalDispZMm,
                SteelGrade = src.SteelGrade,
                RodSteelGrade = src.RodSteelGrade,
                WeldElectrode = src.WeldElectrode,
                RodDiameterMm = src.RodDiameterMm > 0 ? src.RodDiameterMm : 20.0,
                SpringRateNPerMm = src.SpringRateNPerMm,
                FrictionCoeff = src.FrictionCoeff,
                CryoBlockAllowableMpa = src.CryoBlockAllowableMpa > 0 ? src.CryoBlockAllowableMpa : 1.2,
                SupportHeightMm = src.SupportHeightMm > 0 ? src.SupportHeightMm : 150.0,
                SpanOrCantileverMm = src.SpanOrCantileverMm > 0 ? src.SpanOrCantileverMm : 1200.0,
                ShoeLengthMm = src.ShoeLengthMm > 0 ? src.ShoeLengthMm : 300.0,
                PlateThicknessMm = src.PlateThicknessMm > 0 ? src.PlateThicknessMm : 12.0,
                FilletWeldLegMm = src.FilletWeldLegMm > 0 ? src.FilletWeldLegMm : 6.0,
                BoltDiameterMm = src.BoltDiameterMm > 0 ? src.BoltDiameterMm : 16,
                BoltCount = src.BoltCount > 0 ? src.BoltCount : 4,
                BoltGrade = src.BoltGrade,
                GuideClearanceMm = src.GuideClearanceMm > 0 ? src.GuideClearanceMm : 3.0,
                BraceLengthMm = src.BraceLengthMm > 0 ? src.BraceLengthMm : 1400.0,
                BracePipeOdMm = src.BracePipeOdMm > 0 ? src.BracePipeOdMm : 60.3,
                BracePipeWallMm = src.BracePipeWallMm > 0 ? src.BracePipeWallMm : 4.0,
                PinDiameterMm = src.PinDiameterMm > 0 ? src.PinDiameterMm : 22.0,
                ImportanceFactorGamma0 = src.ImportanceFactorGamma0 > 0 ? src.ImportanceFactorGamma0 : 1.0
            };
        }

        private static double LookupPipeOuterDia(double dnMm)
        {
            int dnInt = (int)Math.Round(dnMm);
            if (PipeOuterDiaTable.TryGetValue(dnInt, out double od)) return od;
            int closest = PipeOuterDiaTable.Keys.OrderBy(k => Math.Abs(k - dnInt)).First();
            return Math.Abs(closest - dnInt) <= 25 ? PipeOuterDiaTable[closest] : Math.Round(dnMm * 1.08 + 10.0, 1);
        }

        private static int NormalizeMetricDiameter(double dMm, int minDia)
        {
            int target = (int)Math.Round(Math.Max(dMm, minDia));
            foreach (int key in MetricThreadAreaMm2.Keys.OrderBy(k => k))
            {
                if (key >= target) return key;
            }
            return 64;
        }

        private static double GetThreadStressArea(int metricDia)
        {
            if (MetricThreadAreaMm2.TryGetValue(metricDia, out double area)) return area;
            return Math.Round(0.7854 * Math.Pow(metricDia * 0.85, 2), 1);
        }

        private static VariableSpringSpec SelectVariableSpringSpec(double workingLoadKn)
        {
            foreach (VariableSpringSpec spec in VariableSpringCatalog)
            {
                if (workingLoadKn <= spec.MaxLoadKn * 0.92)
                    return spec;
            }
            return VariableSpringCatalog[VariableSpringCatalog.Length - 1];
        }

        /// <summary>
        /// GB 50017-2017 附录 D.0.1 轴心受压构件稳定系数 φ（b 类截面：热轧无缝钢管）
        /// </summary>
        private static double CalcCompressionStabilityPhiClassB(double lambda, double fyMpa)
        {
            double lambdaN = (lambda / Math.PI) * Math.Sqrt(fyMpa / SteelMaterialTable.SteelElasticModulusMpa);
            if (lambdaN <= 0.215)
            {
                return Clamp(1.0 - 0.650 * lambdaN * lambdaN, 0.1, 1.0);
            }
            const double alpha2 = 0.965;
            const double alpha3 = 0.300;
            double term = (alpha2 + alpha3 * lambdaN + lambdaN * lambdaN);
            double disc = Math.Max(term * term - 4.0 * lambdaN * lambdaN, 0.0);
            double phi = (term - Math.Sqrt(disc)) / (2.0 * lambdaN * lambdaN);
            return Clamp(phi, 0.08, 1.0);
        }

        private static void AddStep(
            PipeSupportEngineeringResult res,
            string id,
            string category,
            string name,
            string clause,
            string formula,
            string substitution,
            double demand,
            double capacity,
            string unit,
            string remark)
        {
            double util = capacity > 1e-9 ? demand / capacity : 9.99;
            CheckSeverity status = util <= 0.90 ? CheckSeverity.Pass : (util <= 1.0 ? CheckSeverity.Warning : CheckSeverity.Fail);
            res.Steps.Add(new CalculationStep
            {
                StepId = id,
                Category = category,
                Name = name,
                ClauseReference = clause,
                Formula = formula,
                Substitution = substitution,
                DemandValue = Math.Round(demand, 3),
                CapacityValue = Math.Round(capacity, 3),
                Unit = unit,
                UtilizationRatio = Math.Round(util, 4),
                Status = status,
                Remark = remark
            });
        }

        private static void AddFinding(
            PipeSupportEngineeringResult res,
            string id,
            string domain,
            string clause,
            CheckSeverity severity,
            string title,
            string actual,
            string required,
            string recommendation)
        {
            res.Review.Findings.Add(new ReviewFinding
            {
                FindingId = id,
                Domain = domain,
                CodeClause = clause,
                Severity = severity,
                Title = title,
                ActualValue = actual,
                RequiredValue = required,
                Recommendation = recommendation
            });
        }

        private static void AddPart(
            PipeSupportEngineeringResult res,
            string partNo,
            string name,
            string spec,
            string material,
            int qty,
            double unitWeightKg,
            string standardRef,
            string remark)
        {
            double uw = Math.Max(Math.Round(unitWeightKg, 2), 0.01);
            res.Parts.Add(new PipeSupportPartItem
            {
                PartNo = partNo,
                Name = name,
                Specification = spec,
                Material = material,
                Quantity = Math.Max(qty, 1),
                UnitWeightKg = uw,
                TotalWeightKg = Math.Round(uw * Math.Max(qty, 1), 2),
                StandardRef = standardRef,
                Remark = remark
            });
        }

        private static void FinalizeResultSummary(PipeSupportEngineeringResult res)
        {
            res.TotalWeightKg = Math.Round(res.Parts.Sum(p => p.TotalWeightKg), 2);
            res.MaxUtilizationRatio = res.Steps.Count > 0
                ? Math.Round(res.Steps.Max(s => s.UtilizationRatio), 4)
                : 0.0;

            bool anyStepFail = res.Steps.Any(s => s.Status == CheckSeverity.Fail);
            AddFinding(res, "REV-STR-00", "综合承载力", "GB 50017 / HG/T 21629",
                anyStepFail ? CheckSeverity.Fail : (res.MaxUtilizationRatio > 0.90 ? CheckSeverity.Warning : CheckSeverity.Pass),
                "全项力学承载力与稳定最大应力比复核",
                $"η_max = {Fmt(res.MaxUtilizationRatio, "F3")}",
                "≤ 1.000",
                anyStepFail ? "存在承载力或构造限值超限项，请按分步计算书标红项加大规格或调整选型。" : "全部力学与稳定计算项均满足规范承载力要求。");

            res.Review.PassCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Pass);
            res.Review.WarningCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Warning);
            res.Review.FailCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Fail);
            res.Review.OverallStatus = res.Review.FailCount > 0
                ? CheckSeverity.Fail
                : (res.Review.WarningCount > 0 ? CheckSeverity.Warning : CheckSeverity.Pass);

            res.IsSafe = !anyStepFail && res.Review.FailCount == 0;
            res.Review.ExecutiveSummary = res.IsSafe
                ? $"支吊架 {res.Input.SupportId}（{res.SupportTypeName}，推荐型号 {res.SelectedModelCode}）全部 {res.Steps.Count} 项规范计算与复核均满足要求，最大应力比 η_max = {Fmt(res.MaxUtilizationRatio, "F3")}，组件估算总重 {Fmt(res.TotalWeightKg, "F2")} kg，可交付深化加工。"
                : $"支吊架 {res.Input.SupportId}（{res.SupportTypeName}，当前型号 {res.SelectedModelCode}）存在超限项（最大应力比 η_max = {Fmt(res.MaxUtilizationRatio, "F3")}，复核不通过 {res.Review.FailCount} 项），须按复核意见修改设计参数后重新验算。";
        }

        private static double CalcPlateWeightKg(double lenMm, double widthMm, double thickMm, double densityKgPerM3 = SteelMaterialTable.SteelDensityKgPerM3)
        {
            return Math.Max(lenMm, 1.0) * Math.Max(widthMm, 1.0) * Math.Max(thickMm, 0.5) * 1e-9 * densityKgPerM3;
        }

        private static double CalcRoundBarWeightKg(double diaMm, double lenMm)
        {
            return Math.PI * 0.25 * diaMm * diaMm * Math.Max(lenMm, 10.0) * 1e-9 * SteelMaterialTable.SteelDensityKgPerM3;
        }

        private static double CalcPipeClampWeightKg(double pipeOdMm, double plateThickMm)
        {
            double stripLen = Math.PI * pipeOdMm + 160.0;
            double stripW = Clamp(pipeOdMm * 0.22, 40.0, 90.0);
            double stripT = Clamp(plateThickMm * 0.75, 6.0, 14.0);
            return CalcPlateWeightKg(stripLen, stripW, stripT);
        }

        private static void AddRect(ConnectionDrawingSheet sheet, double x1, double y1, double x2, double y2, string layer, double width = 0.0)
        {
            sheet.Polylines.Add(new DwgPolyline2D(
                new[]
                {
                    new Point2D(x1, y1),
                    new Point2D(x2, y1),
                    new Point2D(x2, y2),
                    new Point2D(x1, y2)
                },
                true,
                layer,
                width));
        }

        private static string GetSupportTypeName(ParametricStructureType type)
        {
            return type switch
            {
                ParametricStructureType.PipeSpringHanger => "可变弹簧支吊架",
                ParametricStructureType.PipeConstantSpringHanger => "恒力弹簧支吊架",
                ParametricStructureType.PipeGuideStopSupport => "导向与限位管架",
                ParametricStructureType.PipeAnchorFixedSupport => "固定管架",
                ParametricStructureType.PipeSlidingPtfeShoe => "PTFE 低摩擦滑动管托",
                ParametricStructureType.PipeCryogenicInsulatedSupport => "保冷/深冷 PIR 保冷管托",
                ParametricStructureType.PipeRiserClampSupport => "立管承重管夹支架",
                ParametricStructureType.PipeSwayBraceSnubber => "管道刚性拉撑/防振阻尼支架",
                _ => type.ToString()
            };
        }

        private static string GetApplicableStandardsSummary(ParametricStructureType type)
        {
            return type switch
            {
                ParametricStructureType.PipeSpringHanger => "GB/T 17116.1~3-2018、NB/T 47039-2013、SH/T 3073-2016",
                ParametricStructureType.PipeConstantSpringHanger => "GB/T 17116.1~3-2018、SH/T 3073-2016",
                ParametricStructureType.PipeGuideStopSupport => "HG/T 21629-2021 (J1/J2/J3)、SH/T 3073-2016、GB 50017-2017",
                ParametricStructureType.PipeAnchorFixedSupport => "HG/T 21629-2021 (G1/G2/J8)、SH/T 3073-2016、GB 50017-2017",
                ParametricStructureType.PipeSlidingPtfeShoe => "HG/T 21629-2021 (E1/E2)、SH/T 3073-2016、GB 50017-2017",
                ParametricStructureType.PipeCryogenicInsulatedSupport => "SH/T 3073-2016、HG/T 21629-2021 (E6/E7)、GB/T 8175-2008",
                ParametricStructureType.PipeRiserClampSupport => "HG/T 21629-2021 (F1/F4)、25S402、GB 50017-2017",
                ParametricStructureType.PipeSwayBraceSnubber => "GB/T 17116.1-2018、SH/T 3073-2016、GB 50017-2017",
                _ => "HG/T 21629-2021、GB/T 17116.1~3-2018"
            };
        }

        private static double Clamp(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        private static string Fmt(double v, string format = "F2") => v.ToString(format, Inv);
        private static string Md(string text) => (text ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        private static string H(string text) => WebUtility.HtmlEncode(text ?? string.Empty);

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? string.Empty;
            return s.Substring(0, Math.Max(maxLen - 1, 1)) + "…";
        }

        private static IEnumerable<string> WrapText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            int idx = 0;
            while (idx < text.Length)
            {
                int len = Math.Min(maxChars, text.Length - idx);
                yield return text.Substring(idx, len);
                idx += len;
            }
        }

        private static string GetStatusShort(CheckSeverity s)
        {
            return s switch
            {
                CheckSeverity.Pass => "OK",
                CheckSeverity.Warning => "WARN",
                _ => "FAIL"
            };
        }

        private static string GetStatusTextZh(CheckSeverity s)
        {
            return s switch
            {
                CheckSeverity.Pass => "通过",
                CheckSeverity.Warning => "警告",
                _ => "不通过"
            };
        }

        private static string GetStatusBadgeMd(CheckSeverity s)
        {
            return s switch
            {
                CheckSeverity.Pass => "✅ 通过",
                CheckSeverity.Warning => "⚠️ 警告",
                _ => "❌ 不通过"
            };
        }

        private static string GetSeverityCss(CheckSeverity s)
        {
            return s switch
            {
                CheckSeverity.Pass => "pass",
                CheckSeverity.Warning => "warn",
                _ => "fail"
            };
        }

        private static void AppendKpiCard(StringBuilder sb, string label, string value, string sub)
        {
            sb.AppendLine($"<div class=\"kpi-card\"><div class=\"kpi-label\">{H(label)}</div><div class=\"kpi-val\">{H(value)}</div><div class=\"kpi-sub\">{H(sub)}</div></div>");
        }

        private static string BuildReportCss()
        {
            return @"<style>
@page { size: A4; margin: 14mm; }
body { font-family: 'Microsoft YaHei', 'PingFang SC', 'Segoe UI', sans-serif; color: #1f2937; background: #f3f4f6; margin: 0; padding: 18px; font-size: 13px; line-height: 1.55; }
.sheet { max-width: 980px; margin: 0 auto; background: #fff; padding: 26px 30px; border-radius: 8px; box-shadow: 0 2px 12px rgba(0,0,0,0.08); }
.header { display: flex; justify-content: space-between; align-items: flex-start; border-bottom: 2px solid #1e3a8a; padding-bottom: 12px; margin-bottom: 16px; }
h1 { margin: 0 0 4px 0; font-size: 20px; color: #1e3a8a; }
.subtitle { font-size: 12px; color: #6b7280; }
h2 { font-size: 15px; color: #1e3a8a; border-left: 4px solid #2563eb; padding-left: 8px; margin: 20px 0 10px 0; }
.status-pill { padding: 6px 14px; border-radius: 999px; font-weight: 700; font-size: 12px; white-space: nowrap; }
.status-pill.pass { background: #dcfce7; color: #166534; }
.status-pill.fail { background: #fee2e2; color: #991b1b; }
.kpi-grid { display: grid; grid-template-columns: repeat(4, 1fr); gap: 10px; margin-bottom: 16px; }
.kpi-card { background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; }
.kpi-label { font-size: 11px; color: #64748b; }
.kpi-val { font-size: 15px; font-weight: 700; color: #0f172a; margin: 3px 0; }
.kpi-sub { font-size: 11px; color: #475569; }
table { width: 100%; border-collapse: collapse; margin-bottom: 12px; font-size: 12px; }
th, td { border: 1px solid #cbd5e1; padding: 6px 8px; text-align: left; vertical-align: top; }
th { background: #f1f5f9; color: #1e293b; font-weight: 600; }
.num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
.muted { color: #64748b; font-size: 11px; margin-top: 2px; }
.formula { font-family: Consolas, monospace; color: #1e3a8a; font-size: 11.5px; }
.sub { color: #334155; font-size: 11.5px; margin-top: 2px; }
.badge { display: inline-block; padding: 2px 7px; border-radius: 4px; font-weight: 600; font-size: 11px; }
.badge.pass { background: #dcfce7; color: #166534; }
.badge.warn { background: #fef3c7; color: #92400e; }
.badge.fail { background: #fee2e2; color: #991b1b; }
.bar-wrap { width: 64px; height: 6px; background: #e2e8f0; border-radius: 3px; overflow: hidden; margin-bottom: 2px; }
.bar { height: 100%; }
.bar.pass { background: #16a34a; }
.bar.warn { background: #d97706; }
.bar.fail { background: #dc2626; }
.total-row td { background: #f8fafc; font-weight: 700; }
.summary-box { background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 6px; padding: 10px 14px; margin-top: 14px; color: #1e3a8a; }
.review-warning { background: #fff7ed; border: 1px solid #fdba74; border-left: 5px solid #ea580c; color: #9a3412; padding: 12px 14px; border-radius: 4px; margin-top: 14px; font-weight: 600; }
@media print { body { background: #fff; padding: 0; } .sheet { box-shadow: none; padding: 0; max-width: none; } h1, h2 { page-break-after: avoid; break-after: avoid; } thead { display: table-header-group; } tr { page-break-inside: avoid; break-inside: avoid; } }
</style>";
        }
    }
}
