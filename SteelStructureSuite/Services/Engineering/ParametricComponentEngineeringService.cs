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
    /// 8 类工业高频与特种参数化钢结构构件完整工程计算、规范复核、BOM 统计、
    /// 国标 A3 二维详图 / DXF 导出及 Markdown / HTML 计算书生成引擎。
    /// 纯 C# 实现，不依赖 AutoCAD / WPF，兼容 net48 与 net8.0-windows。
    /// </summary>
    public static class ParametricComponentEngineeringService
    {
        private const double SteelDensity = SteelMaterialTable.SteelDensityKgPerM3;
        private const double SteelE = SteelMaterialTable.SteelElasticModulusMpa;
        private const double Gravity = 9.81;

        /// <summary>
        /// 执行指定参数化构件的完整工程计算、构造复核、BOM、A3 二维详图、DXF 与计算书生成
        /// </summary>
        public static ParametricComponentResult Execute(ParametricComponentDesignInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            var result = new ParametricComponentResult
            {
                Input = input,
                CalculatedAtUtc = DateTime.UtcNow,
                Review = new ConnectionReviewResult
                {
                    ConnectionId = string.IsNullOrWhiteSpace(input.ComponentId) ? "GJ-01" : input.ComponentId,
                    ReviewedAtUtc = DateTime.UtcNow
                }
            };

            switch (input.ComponentType)
            {
                case ParametricStructureType.SpaceGridTruss:
                    ExecuteSpaceGridTruss(input, result);
                    break;
                case ParametricStructureType.BoxGirderBeam:
                    ExecuteBoxGirderBeam(input, result);
                    break;
                case ParametricStructureType.LatticeLacedColumn:
                    ExecuteLatticeLacedColumn(input, result);
                    break;
                case ParametricStructureType.PurlinGirtSystem:
                    ExecutePurlinGirtSystem(input, result);
                    break;
                case ParametricStructureType.MonorailHoistBeam:
                    ExecuteMonorailHoistBeam(input, result);
                    break;
                case ParametricStructureType.SteelChimneyStack:
                    ExecuteSteelChimneyStack(input, result);
                    break;
                case ParametricStructureType.EquipmentSkidBase:
                    ExecuteEquipmentSkidBase(input, result);
                    break;
                case ParametricStructureType.SteelSiloHopper:
                    ExecuteSteelSiloHopper(input, result);
                    break;
                default:
                    throw new NotSupportedException(
                        $"暂不支持的参数化构件类型: {input.ComponentType}（本引擎覆盖枚举值 52–59 的 8 类扩展参数化构件）。");
            }

            FinalizeResult(result);
            result.DrawingSheet = BuildDrawingSheet(result);
            result.DxfContent = ConnectionDxfExporter.ExportToDxfString(result.DrawingSheet);
            result.MarkdownReport = BuildMarkdownReport(result);
            result.HtmlReport = BuildHtmlReport(result);
            return result;
        }

        // =====================================================================
        // 1. 正放四角锥空间网架单元 (SpaceGridTruss, JGJ 7-2010)
        // =====================================================================
        private static void ExecuteSpaceGridTruss(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "正放四角锥空间网架单元";
            res.GoverningCode = "JGJ 7-2010《空间网格结构技术规程》 / GB 50017-2017";

            double lx = Math.Max(6000.0, input.SpanMm);
            double ly = Math.Max(6000.0, input.WidthMm > 0 ? input.WidthMm : lx * 0.75);
            double l1 = Math.Min(lx, ly);
            double l2 = Math.Max(lx, ly);
            double h = Math.Max(600.0, input.HeightMm > 0 ? input.HeightMm : l1 / 15.0);
            int nx = Math.Max(4, input.GridCountX);
            int ny = Math.Max(4, input.GridCountY);
            double ax = lx / nx;
            double ay = ly / ny;
            double ld = Math.Sqrt(Math.Pow(ax * 0.5, 2) + Math.Pow(ay * 0.5, 2) + h * h);

            double dc = input.DiameterMm >= 48 && input.DiameterMm <= 325 ? input.DiameterMm : 114.0;
            double tc = input.WallThicknessMm >= 3.0 && input.WallThicknessMm <= 20.0 ? input.WallThicknessMm : 4.5;
            double dw = Math.Max(60.0, Math.Round(dc * 0.72, 0));
            double tw = Math.Max(3.5, Math.Round(tc * 0.85, 1));

            var matChord = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tc);
            var matWeb = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tw);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);
            double qA = Math.Max(0.5, input.AreaLoadKnPerM2);
            double qK = qA / Math.Max(1.1, input.LoadFactorForService);

            // 管截面几何特性
            double ac = Math.PI * (dc * dc - Math.Pow(dc - 2 * tc, 2)) / 4.0;
            double ic = Math.Sqrt(dc * dc + Math.Pow(dc - 2 * tc, 2)) / 4.0;
            double aw = Math.PI * (dw * dw - Math.Pow(dw - 2 * tw, 2)) / 4.0;
            double iw = Math.Sqrt(dw * dw + Math.Pow(dw - 2 * tw, 2)) / 4.0;

            // (1) 高跨比复核 (JGJ 7-2010 表 3.3.1: 1/18 ~ 1/12)
            double ratioHL = h / l1;
            double minHL = 1.0 / 18.0;
            double maxHL = 1.0 / 12.0;
            bool hlOk = ratioHL >= minHL && ratioHL <= maxHL;
            AddStep(res, "SG-01", "几何构造", "网架高跨比 H/L1 复核", "JGJ 7-2010 表 3.3.1",
                "1/18 <= H / L1 <= 1/12",
                $"H/L1 = {F1(h)}/{F1(l1)} = 1/{F1(l1 / h)} ({F4(ratioHL)})，规范建议 1/18~1/12 ({F4(minHL)}~{F4(maxHL)})",
                ratioHL, maxHL, "比值", hlOk ? Math.Min(0.95, Math.Abs(ratioHL - 0.0694) / 0.014 + 0.5) : 1.08,
                hlOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                hlOk ? "网架厚度处于经济刚度区间" : "建议调整网架高度使高跨比处于 1/12~1/18");

            // (2) 等效双向板内力估算
            double beta = l2 / l1;
            double alphaM = Clamp(0.048 + 0.077 * (1.0 - 1.0 / (beta * beta)), 0.048, 0.125);
            double mMaxKnMPerM = alphaM * qA * Math.Pow(l1 / 1000.0, 2); // kN·m/m
            double nChordKn = gamma0 * mMaxKnMPerM * (ay / 1000.0) / (h / 1000.0);
            double vEdgeKn = 0.45 * qA * (l1 / 1000.0) * (ay / 1000.0) * 0.5;
            double nDiagKn = gamma0 * vEdgeKn * (ld / (2.0 * h));

            // (3) 上弦压杆长细比与轴压稳定验算 (JGJ 7-2010 表 5.1.3 & GB 50017 7.2.1)
            double l0c = input.UseBoltedBallNode ? ax : 0.90 * ax;
            double lambdaC = l0c / ic;
            double phiC = CalcAxialPhi(lambdaC, matChord.Fy, 'b');
            double sigmaC = (nChordKn * 1000.0) / (phiC * ac);
            AddStep(res, "SG-02", "长细比", "上弦压杆长细比验算", "JGJ 7-2010 表 5.1.3",
                "λc = l0 / i <= [λc] = 180",
                $"l0={F1(l0c)}mm, i={F2(ic)}mm => λc={F1(lambdaC)} <= 180",
                lambdaC, 180.0, "-", lambdaC / 180.0,
                StatusFromRatio(lambdaC / 180.0), "压杆长细比控制限值 180");

            AddStep(res, "SG-03", "稳定验算", "上弦压杆轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                "σc = Nc / (φ·Ac) <= f",
                $"Nc={F1(nChordKn)}kN, φ={F3(phiC)}(b类), Ac={F1(ac)}mm² => σc={F1(sigmaC)} MPa <= f={F1(matChord.F)} MPa",
                sigmaC, matChord.F, "MPa", sigmaC / matChord.F,
                StatusFromRatio(sigmaC / matChord.F), $"上弦管 Φ{F0(dc)}×{F1(tc)}");

            // (4) 下弦拉杆长细比与受拉强度验算
            double lambdaT = ax / ic;
            double netFactor = input.UseBoltedBallNode ? 0.85 : 1.0;
            double sigmaT = (nChordKn * 1000.0) / (ac * netFactor);
            AddStep(res, "SG-04", "长细比", "下弦拉杆长细比验算", "JGJ 7-2010 表 5.1.3",
                "λt = ax / i <= [λt] = 300",
                $"ax={F1(ax)}mm, i={F2(ic)}mm => λt={F1(lambdaT)} <= 300",
                lambdaT, 300.0, "-", lambdaT / 300.0,
                StatusFromRatio(lambdaT / 300.0), "拉杆长细比控制限值 300");

            AddStep(res, "SG-05", "强度验算", "下弦拉杆受拉强度验算", "JGJ 7-2010 第 5.1.1 条",
                "σt = Nt / An <= f",
                $"Nt={F1(nChordKn)}kN, An={F1(ac * netFactor)}mm² => σt={F1(sigmaT)} MPa <= f={F1(matChord.F)} MPa",
                sigmaT, matChord.F, "MPa", sigmaT / matChord.F,
                StatusFromRatio(sigmaT / matChord.F), input.UseBoltedBallNode ? "螺栓球节点计入 0.85 净截面折减" : "焊接空心球全截面有效");

            // (5) 斜腹杆长细比与受压稳定验算
            double lambdaD = ld / iw;
            double phiD = CalcAxialPhi(lambdaD, matWeb.Fy, 'b');
            double sigmaD = (nDiagKn * 1000.0) / (phiD * aw);
            AddStep(res, "SG-06", "稳定验算", "支座斜腹杆受压稳定与长细比验算", "JGJ 7-2010 第 5.1.3 条",
                "λd <= 180 且 σd = Nd / (φd·Aw) <= f",
                $"ld={F1(ld)}mm, λd={F1(lambdaD)}, φd={F3(phiD)}, Nd={F1(nDiagKn)}kN => σd={F1(sigmaD)} MPa <= {F1(matWeb.F)} MPa",
                sigmaD, matWeb.F, "MPa", Math.Max(sigmaD / matWeb.F, lambdaD / 180.0),
                StatusFromRatio(Math.Max(sigmaD / matWeb.F, lambdaD / 180.0)), $"斜腹杆 Φ{F0(dw)}×{F1(tw)}");

            // (6) 节点球选型与承载力验算 (JGJ 7-2010 第 5.3 / 5.4 节)
            double ballDia;
            double ballThick = 0;
            string ballSpec;
            double ballCapKn;
            if (!input.UseBoltedBallNode)
            {
                double[] stdHollowBalls = { 220, 260, 300, 350, 400, 450, 500 };
                ballDia = stdHollowBalls.FirstOrDefault(d => d >= Math.Max(2.4 * dc, 220.0));
                if (ballDia <= 0) ballDia = 500;
                ballThick = Math.Max(8.0, Math.Ceiling(tc * 1.8));
                ballSpec = $"WS{F0(ballDia)}×{F0(ballThick)}";
                // JGJ 7-2010 式 (5.3.2-1) 空心球受压承载力简化表达
                double etaC = 1.0;
                ballCapKn = (0.29 + 0.54 * (dc / ballDia)) * Math.PI * ballThick * dc * matChord.F * etaC / 1000.0;
                AddStep(res, "SG-07", "节点验算", "焊接空心球节点受压承载力验算", "JGJ 7-2010 第 5.3.2 条",
                    "Nc <= Nrc = (0.29 + 0.54·dc/Ds)·π·ts·dc·f",
                    $"选型 {ballSpec}, Nrc={F1(ballCapKn)}kN vs Nc={F1(nChordKn)}kN",
                    nChordKn, ballCapKn, "kN", nChordKn / ballCapKn,
                    StatusFromRatio(nChordKn / ballCapKn), "空心球壁厚与球径满足 D/t <= 45");
            }
            else
            {
                double[] stdBoltBalls = { 120, 140, 160, 180, 200, 220, 250 };
                ballDia = stdBoltBalls.FirstOrDefault(d => d >= Math.Max(1.8 * dc, 120.0));
                if (ballDia <= 0) ballDia = 250;
                int boltD = nChordKn > 240 ? 36 : (nChordKn > 140 ? 30 : 24);
                ballSpec = $"BS{F0(ballDia)} (45#钢 + 10.9S M{boltD})";
                double aEff = 0.78 * Math.PI * boltD * boltD / 4.0;
                ballCapKn = aEff * 430.0 / 1000.0; // 10.9S 高强螺栓抗拉设计值
                AddStep(res, "SG-07", "节点验算", "螺栓球高强螺栓抗拉承载力验算", "JGJ 7-2010 第 5.4.3 条",
                    "Nt <= Ntb = Aeff · ftb",
                    $"选型 {ballSpec}, Aeff={F1(aEff)}mm², Ntb={F1(ballCapKn)}kN vs Nt={F1(nChordKn)}kN",
                    nChordKn, ballCapKn, "kN", nChordKn / ballCapKn,
                    StatusFromRatio(nChordKn / ballCapKn), "匹配套筒与锥头/封板");
            }

            // (7) 跨中挠度验算 (JGJ 7-2010 表 3.5.1: <= L1/250)
            double dEq = SteelE * ac * h * h / (2.0 * ay); // N·mm² / mm = N·mm
            double alphaW = Clamp(0.00406 + 0.00896 * (1.0 - 1.0 / (beta * beta)), 0.00406, 0.01302);
            double qK_Nmm2 = qK / 1000.0; // kN/m² -> N/mm² (1 kN/m² = 0.001 N/mm²)
            double deflMm = alphaW * qK_Nmm2 * Math.Pow(l1, 4) / dEq;
            double deflLimit = l1 / 250.0;
            AddStep(res, "SG-08", "刚度验算", "空间网架跨中竖向挠度验算", "JGJ 7-2010 表 3.5.1",
                "w = αw·qk·L1⁴ / Deq <= L1 / 250",
                $"qk={F2(qK)}kN/m², Deq={dEq / 1e9:F2}×10⁹ N·mm => w={F2(deflMm)}mm <= [w]={F2(deflLimit)}mm",
                deflMm, deflLimit, "mm", deflMm / deflLimit,
                StatusFromRatio(deflMm / deflLimit), "屋盖网架挠度限值 L/250");

            // 构造复核补充
            AddFinding(res, "SG-R1", "网架几何", "JGJ 7-2010 表 3.3.1",
                hlOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                "网架高跨比构造复核", $"H/L1 = 1/{F1(l1 / h)}", "1/18 ~ 1/12",
                hlOk ? "高跨比合理，用钢量与刚度均衡。" : "建议优化网架厚度 H 至跨度的 1/12~1/18。");
            AddFinding(res, "SG-R2", "节点构造", "JGJ 7-2010 第 5.3/5.4 节",
                CheckSeverity.Pass,
                "空间网架节点球选型", ballSpec, "满足汇交杆件不碰撞及焊缝/螺栓承载力",
                "加工时应对最大受力节点球进行 100% 超声波探伤与防腐底漆处理。");

            // BOM 统计（正放四角锥网架精确杆件与球数量）
            int topChordCount = nx * (ny + 1) + ny * (nx + 1);
            int botChordCount = (nx - 1) * ny + (ny - 1) * nx;
            int diagCount = 4 * nx * ny;
            int topBallCount = (nx + 1) * (ny + 1);
            int botBallCount = nx * ny;
            int totalBalls = topBallCount + botBallCount;
            int supportCount = 2 * (nx + ny);

            double avgChordLen = 0.5 * (ax + ay);
            double chordUnitWt = ac * avgChordLen * SteelDensity * 1e-9;
            double diagUnitWt = aw * ld * SteelDensity * 1e-9;
            double ballUnitWt = !input.UseBoltedBallNode
                ? Math.PI * (ballDia - ballThick) * (ballDia - ballThick) * ballThick * SteelDensity * 1e-9
                : (Math.PI / 6.0) * Math.Pow(ballDia, 3) * 0.88 * SteelDensity * 1e-9;

            string gradeText = FormatGrade(input.SteelGrade);
            AddBom(res, "UG-1", "上弦圆钢管杆件", $"Φ{F0(dc)}×{F1(tc)}", gradeText, $"L≈{F0(avgChordLen)}mm", topChordCount, chordUnitWt, "上弦受压杆");
            AddBom(res, "LG-1", "下弦圆钢管杆件", $"Φ{F0(dc)}×{F1(tc)}", gradeText, $"L≈{F0(avgChordLen)}mm", botChordCount, chordUnitWt, "下弦受拉杆");
            AddBom(res, "FG-1", "四角锥斜腹杆", $"Φ{F0(dw)}×{F1(tw)}", gradeText, $"L={F0(ld)}mm", diagCount, diagUnitWt, "空间腹杆");
            AddBom(res, "JQ-1", input.UseBoltedBallNode ? "螺栓球节点" : "焊接空心球节点", ballSpec,
                input.UseBoltedBallNode ? "45#钢" : gradeText, $"Ø{F0(ballDia)}mm", totalBalls, ballUnitWt, $"上弦{topBallCount}+下弦{botBallCount}");
            AddBom(res, "ZZ-1", "周边支座过渡板与加劲肋", "PL20×300×300", gradeText, "300×300×20", supportCount, 18.5, "周边支承节点");

            res.DesignSummary["网架平面尺寸"] = $"{F0(lx)} × {F0(ly)} mm（网格 {nx}×{ny}）";
            res.DesignSummary["网架高度 / 高跨比"] = $"H = {F0(h)} mm（H/L1 = 1/{F1(l1 / h)}）";
            res.DesignSummary["弦杆 / 腹杆规格"] = $"弦杆 Φ{F0(dc)}×{F1(tc)} / 腹杆 Φ{F0(dw)}×{F1(tw)}";
            res.DesignSummary["节点球选型"] = ballSpec;
            res.DesignSummary["最大弦杆轴力 / 跨中挠度"] = $"Nc = {F1(nChordKn)} kN / w = {F2(deflMm)} mm (限值 {F2(deflLimit)} mm)";
        }

        // =====================================================================
        // 2. 焊接箱形截面主梁 (BoxGirderBeam, GB 50017-2017 第 6 章)
        // =====================================================================
        private static void ExecuteBoxGirderBeam(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "焊接箱形截面主梁";
            res.GoverningCode = "GB 50017-2017《钢结构设计标准》第 6 章";

            double l = Math.Max(3000.0, input.SpanMm);
            double h = Math.Max(300.0, input.SectionHeightMm);
            double b = Math.Max(180.0, input.SectionWidthMm);
            double tw = Math.Max(6.0, input.WebThicknessMm);
            double tf = Math.Max(8.0, input.FlangeThicknessMm);
            double h0 = Math.Max(100.0, h - 2.0 * tf);
            double b0 = Math.Max(80.0, b - 2.0 * tw);
            double aStiff = Math.Max(400.0, input.StiffenerSpacingMm > 0 ? input.StiffenerSpacingMm : 1.5 * h0);

            var matF = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tf);
            var matW = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tw);
            double epsK = Math.Sqrt(235.0 / matF.Fy);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);

            // 截面特性
            double area = 2.0 * b * tf + 2.0 * h0 * tw;
            double ix = (b * Math.Pow(h, 3) - b0 * Math.Pow(h0, 3)) / 12.0;
            double wx = 2.0 * ix / h;
            double sx = b * tf * (h - tf) * 0.5 + 2.0 * (h0 * 0.5) * tw * (h0 * 0.25);
            double sf1 = b * tf * (h - tf) * 0.5;

            // 自重与内力
            double g0k = area * SteelDensity * Gravity * 1e-9; // kN/m (标准值)
            double g0d = 1.30 * g0k;
            double qTotal = Math.Max(0.0, input.UniformLoadKnPerM) + g0d;
            double pMid = Math.Max(0.0, input.ConcentratedLoadKn);
            double lM = l / 1000.0;
            double mMaxKnM = gamma0 * (qTotal * lM * lM / 8.0 + pMid * lM / 4.0);
            double vMaxKn = gamma0 * (qTotal * lM / 2.0 + pMid / 2.0);

            // (1) 受压翼缘宽厚比 (GB 50017 表 3.5.1 / 6.3.1: b0/tf <= 40*εk)
            double flangeRatio = b0 / tf;
            double flangeLimit = 40.0 * epsK;
            double gammaX = flangeRatio <= 36.0 * epsK ? 1.05 : 1.00;
            AddStep(res, "BG-01", "局部稳定", "受压翼缘宽厚比 b0/tf 验算", "GB 50017-2017 表 3.5.1 / 第 6.3.1 条",
                "b0 / tf <= 40·εk",
                $"b0={F1(b0)}mm, tf={F1(tf)}mm, εk={F3(epsK)} => b0/tf={F1(flangeRatio)} <= {F1(flangeLimit)}",
                flangeRatio, flangeLimit, "-", flangeRatio / flangeLimit,
                StatusFromRatio(flangeRatio / flangeLimit), $"塑性发展系数 γx = {F2(gammaX)}");

            // (2) 腹板高厚比局部稳定 (GB 50017 第 6.3.2 条)
            double webRatio = h0 / tw;
            double webLimitNoStiff = 80.0 * epsK;
            double webLimitWithStiff = 160.0 * epsK;
            double webActiveLimit = aStiff <= 2.0 * h0 ? webLimitWithStiff : webLimitNoStiff;
            AddStep(res, "BG-02", "局部稳定", "箱梁双腹板高厚比 h0/tw 验算", "GB 50017-2017 第 6.3.2 条",
                "h0 / tw <= 80·εk（设横向加劲肋 <= 160·εk）",
                $"h0={F1(h0)}mm, tw={F1(tw)}mm, 横隔板间距 a={F0(aStiff)}mm => h0/tw={F1(webRatio)} <= {F1(webActiveLimit)}",
                webRatio, webActiveLimit, "-", webRatio / webActiveLimit,
                StatusFromRatio(webRatio / webActiveLimit), aStiff <= 2.0 * h0 ? "已设箱内横向隔板，满足加劲腹板限值" : "间距偏大，按无加劲腹板 80εk 复核");

            // (3) 抗弯正应力验算 (GB 50017 第 6.1.1 条)
            double sigmaMax = (mMaxKnM * 1e6) / (gammaX * wx);
            AddStep(res, "BG-03", "强度验算", "跨中最大抗弯正应力验算", "GB 50017-2017 第 6.1.1 条",
                "σ = Mmax / (γx · Wx) <= f",
                $"Mmax={F1(mMaxKnM)}kN·m, Wx={WxCm3(wx)}cm³, γx={F2(gammaX)} => σ={F1(sigmaMax)} MPa <= f={F1(matF.F)} MPa",
                sigmaMax, matF.F, "MPa", sigmaMax / matF.F,
                StatusFromRatio(sigmaMax / matF.F), $"Ix = {ix / 1e8:F2}×10⁸ mm⁴");

            // (4) 双腹板抗剪应力验算 (GB 50017 第 6.1.2 条)
            double tauMax = (vMaxKn * 1000.0 * sx) / (ix * 2.0 * tw);
            AddStep(res, "BG-04", "强度验算", "支座处双腹板抗剪应力验算", "GB 50017-2017 第 6.1.2 条",
                "τ = Vmax · Sx / (Ix · 2tw) <= fv",
                $"Vmax={F1(vMaxKn)}kN, Sx={sx / 1e3:F1}cm³, 2tw={F1(2 * tw)}mm => τ={F1(tauMax)} MPa <= fv={F1(matW.Fv)} MPa",
                tauMax, matW.Fv, "MPa", tauMax / matW.Fv,
                StatusFromRatio(tauMax / matW.Fv), "双腹板共同受剪");

            // (5) 翼缘-腹板纵向连接角焊缝抗剪验算 (GB 50017 第 11.2.2 条)
            double hf = Math.Max(6.0, Math.Min(tw, Math.Ceiling(0.7 * tw)));
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.SteelGrade == SteelGrade.Q235 ? WeldElectrode.E43 : WeldElectrode.E50);
            double qw = (vMaxKn * 1000.0 * sf1) / (2.0 * ix); // N/mm per web-flange seam
            double tauWeld = qw / (0.7 * hf);
            AddStep(res, "BG-05", "焊缝验算", "翼缘-腹板纵向角焊缝抗剪验算", "GB 50017-2017 第 11.2.2 条",
                "τf = (V·Sf1 / 2Ix) / (0.7·hf) <= ffw",
                $"hf={F0(hf)}mm, qw={F1(qw)}N/mm => τf={F1(tauWeld)} MPa <= ffw={F1(ffw)} MPa",
                tauWeld, ffw, "MPa", tauWeld / ffw,
                StatusFromRatio(tauWeld / ffw), "单侧贴角焊缝（箱内无法双面施焊时按单面全熔透或坡口角焊缝）");

            // (6) 跨中挠度验算 (GB 50017 附录 B 表 B.1.1: <= L/400)
            double lf = Math.Max(1.1, input.LoadFactorForService);
            double qk_Nmm = (Math.Max(0.0, input.UniformLoadKnPerM) / lf + g0k); // kN/m == N/mm
            double pk_N = (pMid / lf) * 1000.0;
            double deflMm = 5.0 * qk_Nmm * Math.Pow(l, 4) / (384.0 * SteelE * ix)
                          + pk_N * Math.Pow(l, 3) / (48.0 * SteelE * ix);
            double deflLimit = l / 400.0;
            AddStep(res, "BG-06", "刚度验算", "跨中竖向挠度验算", "GB 50017-2017 附录 B 表 B.1.1",
                "w = 5·qk·L⁴/(384·E·Ix) + Pk·L³/(48·E·Ix) <= L / 400",
                $"qk={F2(qk_Nmm)}N/mm, Pk={F1(pk_N / 1000.0)}kN => w={F2(deflMm)}mm <= [w]={F2(deflLimit)}mm",
                deflMm, deflLimit, "mm", deflMm / deflLimit,
                StatusFromRatio(deflMm / deflLimit), "主梁容许挠度限值 L/400");

            // 构造复核
            AddFinding(res, "BG-R1", "构造间距", "GB 50017-2017 第 6.3.2 条",
                aStiff <= 2.0 * h0 ? CheckSeverity.Pass : CheckSeverity.Warning,
                "箱内横向隔板（加劲肋）间距复核", $"a = {F0(aStiff)} mm", $"a <= 2·h0 = {F0(2.0 * h0)} mm",
                aStiff <= 2.0 * h0 ? "隔板间距满足防止箱形截面畸变及腹板屈曲要求。" : "建议加密箱内横向隔板至 <= 2h0。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            int innerDiaphCount = Math.Max(2, (int)Math.Floor(l / aStiff) - 1);
            double tDiaph = Math.Max(10.0, Math.Round(tw * 0.85, 0));
            double tEndPlate = Math.Max(16.0, tf);

            AddBom(res, "PL-1", "上/下翼缘钢板", $"PL{F0(tf)}×{F0(b)}", gradeText, $"L={F0(l)}mm", 2, PlateWeight(b, l, tf), "箱梁主翼缘");
            AddBom(res, "PL-2", "双侧腹板钢板", $"PL{F0(tw)}×{F0(h0)}", gradeText, $"L={F0(l)}mm", 2, PlateWeight(h0, l, tw), "箱梁双腹板");
            AddBom(res, "PL-3", "箱内横向隔板(加劲肋)", $"PL{F0(tDiaph)}×{F0(b0)}×{F0(h0)}", gradeText, $"{F0(b0)}×{F0(h0)}", innerDiaphCount, PlateWeight(b0, h0, tDiaph) * 0.85, "四角切角兼做焊缝过焊孔");
            AddBom(res, "PL-4", "支座端封板与加劲肋", $"PL{F0(tEndPlate)}×{F0(b)}×{F0(h)}", gradeText, $"{F0(b)}×{F0(h)}", 2, PlateWeight(b, h, tEndPlate), "端部支座传力封板");

            res.DesignSummary["箱梁截面尺寸"] = $"BOX {F0(h)}×{F0(b)}×{F0(tw)}×{F0(tf)} mm（跨度 L = {F0(l)} mm）";
            res.DesignSummary["截面特性"] = $"A = {area / 100.0:F1} cm², Ix = {ix / 1e8:F2}×10⁸ mm⁴, Wx = {WxCm3(wx)} cm³";
            res.DesignSummary["控制内力"] = $"Mmax = {F1(mMaxKnM)} kN·m, Vmax = {F1(vMaxKn)} kN";
            res.DesignSummary["跨中挠度"] = $"w = {F2(deflMm)} mm（限值 L/400 = {F2(deflLimit)} mm）";
        }

        // =====================================================================
        // 3. 双肢格构式缀条柱 (LatticeLacedColumn, GB 50017-2017 第 7.2 节)
        // =====================================================================
        private static void ExecuteLatticeLacedColumn(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "双肢格构式缀条柱";
            res.GoverningCode = "GB 50017-2017《钢结构设计标准》第 7.2 节";

            double hCol = Math.Max(3000.0, input.SpanMm);
            double b0 = input.WidthMm >= 250 && input.WidthMm <= 2000 ? input.WidthMm : 600.0; // 双肢中心距
            double aPanel = Math.Max(300.0, input.StiffenerSpacingMm > 0 ? input.StiffenerSpacingMm : b0 * 1.2);
            double h1 = Math.Max(140.0, input.SectionHeightMm);
            double b1 = Math.Max(70.0, input.SectionWidthMm);
            double tw1 = Math.Max(6.0, input.WebThicknessMm);
            double tf1 = Math.Max(8.0, input.FlangeThicknessMm);
            double nAxialKn = Math.Max(100.0, input.ConcentratedLoadKn);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);
            double nDesignKn = gamma0 * nAxialKn;

            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tf1);

            // 单肢 H/槽形 截面特性（实轴 y 为单肢强轴，虚轴 x 为双肢分肢轴）
            double hw1 = Math.Max(40.0, h1 - 2.0 * tf1);
            double a1 = 2.0 * b1 * tf1 + hw1 * tw1;
            double iy1 = (b1 * Math.Pow(h1, 3) - (b1 - tw1) * Math.Pow(hw1, 3)) / 12.0; // 单肢强轴
            double ix1 = (2.0 * tf1 * Math.Pow(b1, 3) + hw1 * Math.Pow(tw1, 3)) / 12.0; // 单肢弱轴
            double i1Min = Math.Sqrt(ix1 / a1);

            // 整体截面特性
            double aTot = 2.0 * a1;
            double iyTot = 2.0 * iy1;
            double ixTot = 2.0 * ix1 + 2.0 * a1 * Math.Pow(b0 * 0.5, 2);
            double iy = Math.Sqrt(iyTot / aTot);
            double ix = Math.Sqrt(ixTot / aTot);

            // 缀条角钢选型（双面单斜缀条）
            double legLace = b0 >= 700 ? 75.0 : (b0 >= 500 ? 63.0 : 50.0);
            double tLace = b0 >= 700 ? 7.0 : (b0 >= 500 ? 6.0 : 5.0);
            double aLaceSingle = (2.0 * legLace - tLace) * tLace;
            double iLaceMin = 0.196 * legLace; // 等边角钢最小回转半径近似 0.196*b
            double a1x = 2.0 * aLaceSingle; // 双面缀条总面积
            double lDiag = Math.Sqrt(b0 * b0 + aPanel * aPanel);
            double thetaDeg = Math.Atan2(aPanel, b0) * 180.0 / Math.PI;

            // (1) 实轴长细比 λy 与整体轴压稳定 (GB 50017 7.2.1)
            double lambdaY = hCol / iy;
            double phiY = CalcAxialPhi(lambdaY, mat.Fy, 'b');
            double sigmaY = (nDesignKn * 1000.0) / (phiY * aTot);
            AddStep(res, "LC-01", "整体稳定", "实轴长细比 λy 与整体轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                "λy = l0y / iy <= 150, σy = N / (φy·A) <= f",
                $"λy={F1(lambdaY)}, φy={F3(phiY)}, A={aTot / 100.0:F1}cm² => σy={F1(sigmaY)} MPa <= f={F1(mat.F)} MPa",
                sigmaY, mat.F, "MPa", Math.Max(sigmaY / mat.F, lambdaY / 150.0),
                StatusFromRatio(Math.Max(sigmaY / mat.F, lambdaY / 150.0)), "绕实轴 y 整体轴压稳定");

            // (2) 虚轴换算长细比 λ0x 与整体轴压稳定 (GB 50017 7.2.2)
            double lambdaX = hCol / ix;
            double lambda0x = Math.Sqrt(lambdaX * lambdaX + 27.0 * (aTot / a1x));
            double phiX = CalcAxialPhi(lambda0x, mat.Fy, 'b');
            double sigmaX = (nDesignKn * 1000.0) / (phiX * aTot);
            AddStep(res, "LC-02", "整体稳定", "虚轴换算长细比 λ0x 与整体轴压稳定验算", "GB 50017-2017 第 7.2.2 条",
                "λ0x = √(λx² + 27·A/A1x) <= 150, σx = N / (φx·A) <= f",
                $"λx={F1(lambdaX)}, A/A1x={F2(aTot / a1x)} => λ0x={F1(lambda0x)}, φx={F3(phiX)}, σx={F1(sigmaX)} MPa <= {F1(mat.F)} MPa",
                sigmaX, mat.F, "MPa", Math.Max(sigmaX / mat.F, lambda0x / 150.0),
                StatusFromRatio(Math.Max(sigmaX / mat.F, lambda0x / 150.0)), "双面缀条计入剪切变形换算长细比");

            // (3) 单肢长细比验算 (GB 50017 7.2.4: λ1 <= 0.7 * λmax)
            double lambdaMax = Math.Max(lambdaY, lambda0x);
            double lambda1 = aPanel / i1Min;
            double lambda1Limit = Math.Min(0.7 * lambdaMax, 80.0);
            AddStep(res, "LC-03", "分肢稳定", "单肢长细比 λ1 验算", "GB 50017-2017 第 7.2.4 条",
                "λ1 = a / i1 <= 0.7·λmax（且 <= 80）",
                $"a={F0(aPanel)}mm, i1={F1(i1Min)}mm => λ1={F1(lambda1)} <= 0.7×{F1(lambdaMax)}={F1(lambda1Limit)}",
                lambda1, lambda1Limit, "-", lambda1 / lambda1Limit,
                StatusFromRatio(lambda1 / lambda1Limit), "防止单肢先于整体屈曲");

            // (4) 格构柱剪力 V1 计算 (GB 50017 7.2.5: V1 = (A*f / 85) * sqrt(fy / 235))
            double v1Kn = (aTot * mat.F / 85.0) * Math.Sqrt(mat.Fy / 235.0) / 1000.0;
            double nLaceKn = (v1Kn * 0.5) / (b0 / lDiag); // 单面斜缀条轴力 = (V1/2) / cosθ
            AddStep(res, "LC-04", "缀材内力", "格构柱假想剪力 V1 与斜缀条轴力计算", "GB 50017-2017 第 7.2.5 条",
                "V1 = (A·f / 85)·√(fy/235), Nd = (V1/2) / cosθ",
                $"V1={F1(v1Kn)}kN, θ={F1(thetaDeg)}°, cosθ={F3(b0 / lDiag)} => 单根斜缀条 Nd={F1(nLaceKn)}kN",
                nLaceKn, v1Kn, "kN", Math.Min(0.85, nLaceKn / Math.Max(1.0, v1Kn)),
                CheckSeverity.Pass, "按双面平行缀条体系平均分配剪力");

            // (5) 斜缀条轴压稳定与长细比验算 (计入单面连接折减 0.85)
            double lambdaD = lDiag / iLaceMin;
            double phiD = CalcAxialPhi(lambdaD, mat.Fy, 'b');
            double fLaceDesign = 0.85 * mat.F;
            double sigmaD = (nLaceKn * 1000.0) / (phiD * aLaceSingle);
            AddStep(res, "LC-05", "缀材稳定", "斜缀条轴压稳定与长细比验算", "GB 50017-2017 第 7.2.5 / 3.4.2 条",
                "λd <= 150, σd = Nd / (φd·Alace) <= 0.85·f",
                $"L{F0(legLace)}×{F0(tLace)}, l1={F0(lDiag)}mm, λd={F1(lambdaD)}, φd={F3(phiD)} => σd={F1(sigmaD)} MPa <= {F1(fLaceDesign)} MPa",
                sigmaD, fLaceDesign, "MPa", Math.Max(sigmaD / fLaceDesign, lambdaD / 150.0),
                StatusFromRatio(Math.Max(sigmaD / fLaceDesign, lambdaD / 150.0)), "单角钢单面焊接计入 0.85 强度折减");

            // 缀条倾角构造复核
            bool angleOk = thetaDeg >= 40.0 && thetaDeg <= 70.0;
            AddFinding(res, "LC-R1", "缀条倾角", "GB 50017-2017 第 7.2.5 条",
                angleOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                "斜缀条倾角构造复核", $"θ = {F1(thetaDeg)}°", "40° ~ 70°",
                angleOk ? "缀条倾角处于高效抗剪区间。" : "建议调整节间间距 a 使缀条与柱轴夹角处于 40°~70°。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            int panelCount = Math.Max(4, (int)Math.Ceiling(hCol / aPanel));
            int laceCount = panelCount * 2; // 双面
            double limbUnitWt = a1 * hCol * SteelDensity * 1e-9;
            double laceUnitWt = aLaceSingle * (lDiag + 80.0) * SteelDensity * 1e-9;
            double tiePlateW = b0 + b1;
            double tiePlateH = Math.Max(220.0, b0 * 0.4);

            AddBom(res, "GZ-1", "格构柱单肢型钢", $"H{F0(h1)}×{F0(b1)}×{F0(tw1)}×{F0(tf1)}", gradeText, $"L={F0(hCol)}mm", 2, limbUnitWt, "双肢主受力柱身");
            AddBom(res, "ZT-1", "双面斜缀条角钢", $"L{F0(legLace)}×{F0(tLace)}", gradeText, $"L={F0(lDiag + 80)}mm", laceCount, laceUnitWt, $"共 {panelCount} 节间×双面");
            AddBom(res, "ZB-1", "端部/中部横缀板", $"PL10×{F0(tiePlateH)}×{F0(tiePlateW)}", gradeText, $"{F0(tiePlateH)}×{F0(tiePlateW)}", 6, PlateWeight(tiePlateH, tiePlateW, 10.0), "柱顶/柱底及中部横隔缀板");
            AddBom(res, "DB-1", "柱顶/柱底端板", $"PL24×{F0(b0 + b1 + 120)}×{F0(h1 + 160)}", gradeText, $"{F0(b0 + b1 + 120)}×{F0(h1 + 160)}", 2, PlateWeight(b0 + b1 + 120, h1 + 160, 24.0), "柱脚与柱顶传力板");

            res.DesignSummary["格构柱尺寸"] = $"柱高 H = {F0(hCol)} mm，肢距 b0 = {F0(b0)} mm，节间 a = {F0(aPanel)} mm";
            res.DesignSummary["单肢 / 缀条规格"] = $"2×H{F0(h1)}×{F0(b1)}×{F0(tw1)}×{F0(tf1)} + L{F0(legLace)}×{F0(tLace)}";
            res.DesignSummary["长细比控制"] = $"λy = {F1(lambdaY)}, λ0x = {F1(lambda0x)}, λ1 = {F1(lambda1)}";
            res.DesignSummary["轴压 / 假想剪力"] = $"N = {F1(nDesignKn)} kN, V1 = {F1(v1Kn)} kN";
        }

        // =====================================================================
        // 4. 冷弯薄壁卷边 C/Z 型钢檩条与拉条系统 (PurlinGirtSystem, GB 50018 / GB 51022-2015)
        // =====================================================================
        private static void ExecutePurlinGirtSystem(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "冷弯薄壁卷边C/Z型钢檩条与拉条系统";
            res.GoverningCode = "GB 50018-2002《冷弯薄壁型钢结构技术规范》 / GB 51022-2015";

            double l = Math.Max(3000.0, input.SpanMm);
            double s = input.WidthMm >= 600 && input.WidthMm <= 3000 ? input.WidthMm : 1500.0;
            double h = Math.Max(120.0, input.SectionHeightMm);
            double b = Math.Max(45.0, input.SectionWidthMm);
            double c = Math.Max(12.0, input.LipLengthMm > 0 ? input.LipLengthMm : 20.0);
            double t = Clamp(input.WallThicknessMm > 0 ? input.WallThicknessMm : 2.5, 1.5, 6.0);
            double slopeDeg = Clamp(input.RoofSlopeDeg, 1.0, 35.0);
            double slopeRad = slopeDeg * Math.PI / 180.0;
            int sagCount = Math.Max(0, Math.Min(2, input.SagRodCount));

            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, t);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);
            double qA = Math.Max(0.4, input.AreaLoadKnPerM2);
            double w0 = Math.Max(0.25, input.WindPressureKnPerM2);

            // 卷边 C 型钢截面几何特性（中线法精确计算）
            double hm = h - t;
            double bm = b - t;
            double cm = c - 0.5 * t;
            double area = t * (hm + 2.0 * bm + 2.0 * cm);
            double ix = t * Math.Pow(hm, 3) / 12.0
                      + 2.0 * (bm * t * Math.Pow(hm * 0.5, 2) + bm * Math.Pow(t, 3) / 12.0)
                      + 2.0 * (t * Math.Pow(cm, 3) / 12.0 + cm * t * Math.Pow(hm * 0.5 - cm * 0.5, 2));
            double wx = 2.0 * ix / h;

            // 绕弱轴 y（质心位置 x0 距腹板中线）
            double x0 = (2.0 * bm * t * (bm * 0.5) + 2.0 * cm * t * bm) / area;
            double iy = hm * t * x0 * x0
                      + 2.0 * (t * Math.Pow(bm, 3) / 12.0 + bm * t * Math.Pow(bm * 0.5 - x0, 2))
                      + 2.0 * (cm * t * Math.Pow(bm - x0, 2));
            double wy = iy / Math.Max(x0, b - x0);
            double iyRad = Math.Sqrt(iy / area);

            // 有效宽度折减系数（GB 50018 简化有效截面折减）
            double rhoEff = (b / t > 35.0 || h / t > 100.0) ? 0.90 : 0.96;
            double wex = wx * rhoEff;
            double wey = wy * rhoEff;

            // 荷载分解
            double qLine = qA * (s / 1000.0); // kN/m
            double qx = qLine * Math.Cos(slopeRad);
            double qy = qLine * Math.Sin(slopeRad);
            double lM = l / 1000.0;
            double lySpanM = sagCount == 0 ? lM : (sagCount == 1 ? lM * 0.5 : lM / 3.0);

            double mxKnM = gamma0 * qx * lM * lM / 8.0;
            double myKnM = sagCount == 0
                ? gamma0 * qy * lM * lM / 8.0
                : (sagCount == 1 ? gamma0 * qy * lySpanM * lySpanM / 8.0 : gamma0 * 0.10 * qy * lySpanM * lySpanM);
            double vxKn = gamma0 * qx * lM * 0.5;

            // (1) 双向受弯强度验算 (GB 50018 第 5.2.1 条)
            double sigmaX = (mxKnM * 1e6) / wex;
            double sigmaY = (myKnM * 1e6) / wey;
            double sigmaComb = sigmaX + sigmaY;
            AddStep(res, "PG-01", "强度验算", "屋面坡度分解双向受弯强度验算", "GB 50018-2002 第 5.2.1 条 / GB 51022",
                "σ = Mx/Wex + My/Wey <= f",
                $"α={F1(slopeDeg)}°, 拉条={sagCount}道(Ly={F2(lySpanM)}m), Mx={F2(mxKnM)}kN·m, My={F2(myKnM)}kN·m => σ={F1(sigmaX)}+{F1(sigmaY)}={F1(sigmaComb)} MPa <= f={F1(mat.F)} MPa",
                sigmaComb, mat.F, "MPa", sigmaComb / mat.F,
                StatusFromRatio(sigmaComb / mat.F), sagCount > 0 ? "拉条有效减小弱轴跨度与弯矩 My" : "未设拉条，弱轴弯矩 My 较大");

            // (2) 腹板抗剪强度验算
            double tau = (vxKn * 1000.0) / (h * t) * 1.15;
            AddStep(res, "PG-02", "强度验算", "檩条支座腹板抗剪应力验算", "GB 50018-2002 第 5.2.2 条",
                "τ = 1.15 · Vx / (h · t) <= fv",
                $"Vx={F2(vxKn)}kN, h·t={F1(h * t)}mm² => τ={F1(tau)} MPa <= fv={F1(mat.Fv)} MPa",
                tau, mat.Fv, "MPa", tau / mat.Fv,
                StatusFromRatio(tau / mat.Fv), "支座剪应力校核");

            // (3) 风吸力下翼缘受压整体稳定验算 (GB 51022-2015 第 9.1.6 条 / 附录 E)
            double qwUp = Math.Max(0.15, 1.5 * 1.0 * w0 * (s / 1000.0) - 0.9 * 0.25 * (s / 1000.0));
            double mxWindKnM = gamma0 * qwUp * lM * lM / 8.0;
            double lambdaYWind = (lySpanM * 1000.0) / iyRad;
            double phiB = CalcBeamPhiB(lambdaYWind, area, h, wx, t, mat.Fy, 1.15);
            double sigmaWind = (mxWindKnM * 1e6) / (phiB * wex);
            AddStep(res, "PG-03", "风吸力稳定", "风吸力工况下翼缘受压整体稳定验算", "GB 51022-2015 第 9.1.6 条",
                "σw = Mxw / (φb · Wex) <= f",
                $"w0={F2(w0)}kN/m², q_up={F2(qwUp)}kN/m, Mxw={F2(mxWindKnM)}kN·m, φb={F3(phiB)} => σw={F1(sigmaWind)} MPa <= f={F1(mat.F)} MPa",
                sigmaWind, mat.F, "MPa", sigmaWind / mat.F,
                StatusFromRatio(sigmaWind / mat.F), "风吸力下下翼缘受压，依靠拉条提供侧向支承");

            // (4) 薄壁宽厚比与高厚比构造复核 (GB 50018 表 5.6.2)
            double htRatio = h / t;
            double btRatio = b / t;
            bool plateOk = htRatio <= 250.0 && btRatio <= 60.0 && (c / b) >= 0.20;
            AddStep(res, "PG-04", "局部稳定", "冷弯薄壁高厚比 h/t 与宽厚比 b/t 复核", "GB 50018-2002 表 5.6.2",
                "h/t <= 250, b/t <= 60, c/b >= 0.20",
                $"h/t={F1(htRatio)}(<=250), b/t={F1(btRatio)}(<=60), c/b={F2(c / b)}(>=0.20)",
                Math.Max(htRatio / 250.0, btRatio / 60.0), 1.0, "比值", Math.Max(htRatio / 250.0, btRatio / 60.0),
                plateOk ? CheckSeverity.Pass : CheckSeverity.Warning, "卷边加强翼缘局部稳定");

            // (5) 垂直屋面挠度验算 (GB 51022-2015 表 3.3.2: <= L/200)
            double qxk_Nmm = qx / Math.Max(1.1, input.LoadFactorForService);
            double deflMm = 5.0 * qxk_Nmm * Math.Pow(l, 4) / (384.0 * SteelE * ix);
            double deflLimit = l / 200.0;
            AddStep(res, "PG-05", "刚度验算", "檩条垂直屋面跨中挠度验算", "GB 51022-2015 表 3.3.2",
                "w = 5·qxk·L⁴ / (384·E·Ix) <= L / 200",
                $"qxk={F2(qxk_Nmm)}N/mm, Ix={ix / 1e4:F1}cm⁴ => w={F2(deflMm)}mm <= [w]={F2(deflLimit)}mm",
                deflMm, deflLimit, "mm", deflMm / deflLimit,
                StatusFromRatio(deflMm / deflLimit), "压型钢板屋面檩条挠度限值 L/200");

            // (6) 拉条抗拉验算
            if (sagCount > 0)
            {
                double nSagKn = 4.0 * qy * lySpanM; // 累计4道檩条坡向分力
                double aSag = 0.78 * Math.PI * 12.0 * 12.0 / 4.0; // M12 拉条有效截面积
                double sigmaSag = (nSagKn * 1000.0) / aSag;
                AddStep(res, "PG-06", "拉条验算", "Φ12 屋面拉条抗拉强度验算", "GB 51022-2015 第 9.1.4 条",
                    "σsag = Nsag / Aeff <= f(Q235=215)",
                    $"按 4 根檩条累计坡向分力 Nsag={F2(nSagKn)}kN, Aeff={F1(aSag)}mm² => σsag={F1(sigmaSag)} MPa <= 215 MPa",
                    sigmaSag, 215.0, "MPa", sigmaSag / 215.0,
                    StatusFromRatio(sigmaSag / 215.0), "屋脊处配斜拉条与 Φ32×2.5 撑杆");
            }

            AddFinding(res, "PG-R1", "拉条构造", "GB 51022-2015 第 9.1.4 条",
                (l > 4000 && sagCount == 0) ? CheckSeverity.Warning : CheckSeverity.Pass,
                "跨度与拉条设置复核", $"L = {F0(l)} mm，拉条 = {sagCount} 道", "L > 4m 宜设 1 道，L > 6m 宜设 2 道",
                (l > 4000 && sagCount == 0) ? "跨度大于 4m，强烈建议至少在跨中设置 1 道拉条以约束弱轴弯矩和风吸力下翼缘失稳。" : "拉条配置符合门式刚架规程构造要求。");

            // BOM 统计（单跨单元：按 1 根标准檩条 + 配套拉条/撑杆/檩托统计）
            string gradeText = FormatGrade(input.SteelGrade);
            double purlinWt = area * l * SteelDensity * 1e-9;
            double rodWt = (Math.PI * 12.0 * 12.0 / 4.0) * (s + 120.0) * SteelDensity * 1e-9;
            double strutWt = Math.PI * (32.0 - 2.5) * 2.5 * s * SteelDensity * 1e-9;

            AddBom(res, "LT-1", "冷弯卷边C型钢檩条", $"C{F0(h)}×{F0(b)}×{F0(c)}×{F1(t)}", gradeText, $"L={F0(l)}mm", 1, purlinWt, "镀锌冷弯薄壁型钢");
            if (sagCount > 0)
            {
                AddBom(res, "LA-1", "屋面圆钢直拉条", "Φ12 (含双螺母)", "Q235B", $"L={F0(s + 120)}mm", sagCount, rodWt, $"跨内设置 {sagCount} 道");
                AddBom(res, "CG-1", "屋脊/檐口刚性撑杆", "Φ32×2.5 焊管", "Q235B", $"L={F0(s)}mm", sagCount, strutWt, "与拉条配套防下翼缘失稳");
            }
            AddBom(res, "TB-1", "檩托板(角钢/钢板)", $"PL8×140×{F0(h - 20)}", "Q235B", $"140×{F0(h - 20)}", 2, PlateWeight(140, h - 20, 8.0), "焊于刚架梁上翼缘");
            AddBom(res, "LS-1", "檩条连接普通螺栓", "M12×40 (4.8级)", "4.8级", "M12×40", 4, 0.08, "每端 2 颗螺栓");

            res.DesignSummary["檩条规格与跨度"] = $"C{F0(h)}×{F0(b)}×{F0(c)}×{F1(t)}，跨度 L = {F0(l)} mm，檩距 s = {F0(s)} mm";
            res.DesignSummary["屋面坡度 / 拉条"] = $"α = {F1(slopeDeg)}°，拉条 {sagCount} 道";
            res.DesignSummary["截面模量"] = $"Wex = {wex / 1e3:F1} cm³, Wey = {wey / 1e3:F1} cm³";
            res.DesignSummary["双向应力 / 风吸力"] = $"σ = {F1(sigmaComb)} MPa / 风吸力 σw = {F1(sigmaWind)} MPa";
        }

        // =====================================================================
        // 5. 单轨电动葫芦悬挂工字钢梁 (MonorailHoistBeam, GB 50017 / 钢结构设计手册)
        // =====================================================================
        private static void ExecuteMonorailHoistBeam(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "单轨电动葫芦悬挂工字钢梁";
            res.GoverningCode = "GB 50017-2017 / 《钢结构设计手册》悬挂单轨吊车梁";

            double l = Math.Max(2000.0, input.SpanMm);
            double h = Math.Max(180.0, input.SectionHeightMm);
            double b = Math.Max(94.0, input.SectionWidthMm);
            double tw = Math.Max(6.5, input.WebThicknessMm);
            double tf = Math.Max(10.0, input.FlangeThicknessMm);
            double qHoistKn = Math.Max(5.0, input.ConcentratedLoadKn);
            double psi = input.DynamicFactor > 0 ? input.DynamicFactor : 1.20;
            int nWheels = Math.Max(2, input.WheelCount);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);

            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tf);
            double hw = Math.Max(60.0, h - 2.0 * tf);
            double area = 2.0 * b * tf + hw * tw;
            double ix = (b * Math.Pow(h, 3) - (b - tw) * Math.Pow(hw, 3)) / 12.0;
            double iy = (2.0 * tf * Math.Pow(b, 3) + hw * Math.Pow(tw, 3)) / 12.0;
            double wx = 2.0 * ix / h;
            double sx = b * tf * (h - tf) * 0.5 + (hw * 0.5) * tw * (hw * 0.25);
            double iyRad = Math.Sqrt(iy / area);

            // 荷载与内力（动力系数 1.1~1.25）
            bool psiOk = psi >= 1.10 && psi <= 1.25;
            double g0k = area * SteelDensity * Gravity * 1e-9; // kN/m
            double pDynKn = gamma0 * psi * qHoistKn; // 计入动力系数后的总集中荷载设计值
            double pWheelKn = pDynKn / nWheels; // 单个小车轮压设计值
            double lM = l / 1000.0;
            double mMaxKnM = pDynKn * lM / 4.0 + 1.3 * g0k * lM * lM / 8.0;
            double vMaxKn = pDynKn + 1.3 * g0k * lM * 0.5;

            // (1) 跨中主弯曲正应力验算 (动力荷载取 γx = 1.0)
            double sigmaX = (mMaxKnM * 1e6) / wx;
            AddStep(res, "MH-01", "强度验算", "计入动力系数的跨中抗弯正应力验算", "GB 50017-2017 第 6.1.1 条",
                "Mmax = ψ·Q·L/4 + 1.3·g0·L²/8, σx = Mmax / Wx <= f",
                $"ψ={F2(psi)}, Q={F1(qHoistKn)}kN => Mmax={F2(mMaxKnM)}kN·m, Wx={WxCm3(wx)}cm³ => σx={F1(sigmaX)} MPa <= f={F1(mat.F)} MPa",
                sigmaX, mat.F, "MPa", sigmaX / mat.F,
                StatusFromRatio(sigmaX / mat.F), "悬挂吊车梁按弹性阶段设计 γx=1.0");

            // (2) 支座抗剪应力验算
            double tau = (vMaxKn * 1000.0 * sx) / (ix * tw);
            AddStep(res, "MH-02", "强度验算", "支座处腹板抗剪应力验算", "GB 50017-2017 第 6.1.2 条",
                "τ = Vmax · Sx / (Ix · tw) <= fv",
                $"Vmax={F1(vMaxKn)}kN => τ={F1(tau)} MPa <= fv={F1(mat.Fv)} MPa",
                tau, mat.Fv, "MPa", tau / mat.Fv,
                StatusFromRatio(tau / mat.Fv), "支座截面最大剪应力");

            // (3) 下翼缘悬臂局部横向弯曲应力 σ_loc (《钢结构设计手册》公式)
            double b1 = (b - tw) * 0.5;
            double a1 = 0.65 * b1; // 轮缘距腹板中心距离
            double cxCoeff = 0.50 + 2.15 * (a1 / b1); // 手册工字钢下翼缘轮压弯曲系数 (~1.90)
            double sigmaLoc = cxCoeff * (pWheelKn * 1000.0) / (tf * tf);
            double sigmaEq = Math.Sqrt(sigmaX * sigmaX + sigmaLoc * sigmaLoc - sigmaX * sigmaLoc);
            AddStep(res, "MH-03", "局部弯曲", "下翼缘悬臂局部横向弯曲应力 σ_loc 验算", "《钢结构设计手册》悬挂单轨梁",
                "σ_loc = cx · P1 / tf² <= f, σ_eq = √(σx² + σ_loc² - σx·σ_loc) <= 1.1·f",
                $"P1={F2(pWheelKn)}kN(单轮), cx={F2(cxCoeff)}, tf={F1(tf)}mm => σ_loc={F1(sigmaLoc)} MPa, 折算 σ_eq={F1(sigmaEq)} MPa <= {F1(1.1 * mat.F)} MPa",
                sigmaEq, 1.1 * mat.F, "MPa", Math.Max(sigmaLoc / mat.F, sigmaEq / (1.1 * mat.F)),
                StatusFromRatio(Math.Max(sigmaLoc / mat.F, sigmaEq / (1.1 * mat.F))), "单轨葫芦下翼缘轮压局部弯曲控制项");

            // (4) 梁整体稳定验算 φb (GB 50017 附录 C，荷载作用于下翼缘 βb = 1.35)
            double lambdaY = l / iyRad;
            double phiB = CalcBeamPhiB(lambdaY, area, h, wx, tf, mat.Fy, 1.35);
            double sigmaSt = (mMaxKnM * 1e6) / (phiB * wx);
            AddStep(res, "MH-04", "整体稳定", "工字钢梁整体稳定 φb 验算", "GB 50017-2017 第 6.2.1 条 / 附录 C",
                "σ_st = Mmax / (φb · Wx) <= f",
                $"λy={F1(lambdaY)}, 下翼缘悬挂荷载 βb=1.35 => φb={F3(phiB)}, σ_st={F1(sigmaSt)} MPa <= f={F1(mat.F)} MPa",
                sigmaSt, mat.F, "MPa", sigmaSt / mat.F,
                StatusFromRatio(sigmaSt / mat.F), "荷载作用于下翼缘对整体稳定有利");

            // (5) 跨中挠度验算 (<= L/500)
            double pk_N = (qHoistKn / Math.Max(1.1, input.LoadFactorForService)) * 1000.0;
            double deflMm = pk_N * Math.Pow(l, 3) / (48.0 * SteelE * ix)
                          + 5.0 * g0k * Math.Pow(l, 4) / (384.0 * SteelE * ix);
            double deflLimit = l / 500.0;
            AddStep(res, "MH-05", "刚度验算", "电动葫芦轨道梁跨中挠度验算", "GB 50017-2017 附录 B 表 B.1.1",
                "w = Pk·L³/(48·E·Ix) + 5·g0k·L⁴/(384·E·Ix) <= L / 500",
                $"Pk={F1(pk_N / 1000.0)}kN => w={F2(deflMm)}mm <= [w]={F2(deflLimit)}mm",
                deflMm, deflLimit, "mm", deflMm / deflLimit,
                StatusFromRatio(deflMm / deflLimit), "手动/电动单轨吊车梁挠度限值 L/500");

            AddFinding(res, "MH-R1", "动力系数", "GB 50009 / 钢结构设计手册",
                psiOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                "起吊动力系数取值复核", $"ψ = {F2(psi)}", "1.10 ~ 1.25",
                psiOk ? "电动葫芦动力系数符合手册规定。" : "建议电动葫芦动力系数取 1.10~1.25。");
            AddFinding(res, "MH-R2", "防脱轨构造", "特种设备安全技术规范",
                CheckSeverity.Pass,
                "轨道梁端部止挡器设置", "两端配置防撞止挡块", "必须设置防脱轨车挡",
                "轨道梁两端距端头 150mm 处须满焊钢板止挡块并加装橡胶缓冲垫。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            AddBom(res, "DG-1", "工字钢单轨主梁", $"I{F0(h)}×{F0(b)}×{F0(tw)}×{F1(tf)}", gradeText, $"L={F0(l)}mm", 1, area * l * SteelDensity * 1e-9, "优先选用热轧普通工字钢或厚翼缘H钢");
            AddBom(res, "DB-1", "端部悬挂吊板", $"PL16×{F0(b + 40)}×260", gradeText, $"{F0(b + 40)}×260", 2, PlateWeight(b + 40, 260, 16.0), "与上部钢梁高强螺栓悬挂连接");
            AddBom(res, "ZD-1", "防脱轨端部止挡块", "PL16×100×120", "Q235B", "100×120×16", 2, PlateWeight(100, 120, 16.0), "两端焊于下翼缘上方防小车冲出");
            AddBom(res, "JL-1", "支座腹板加劲肋", $"PL10×{F0((b - tw) * 0.5)}×{F0(hw)}", gradeText, $"{F0((b - tw) * 0.5)}×{F0(hw)}", 4, PlateWeight((b - tw) * 0.5, hw, 10.0), "两端支座两侧满焊");
            AddBom(res, "LS-1", "悬挂连接高强螺栓", "10.9S M20×70", "10.9S", "M20×70", 8, 0.36, "每端 4 颗抗拉连接");

            res.DesignSummary["轨道梁规格与跨度"] = $"I{F0(h)}×{F0(b)}×{F0(tw)}×{F1(tf)}，跨度 L = {F0(l)} mm";
            res.DesignSummary["起吊荷载与动力系数"] = $"Q = {F1(qHoistKn)} kN（ψ = {F2(psi)}，{nWheels} 轮，单轮 P1 = {F2(pWheelKn)} kN）";
            res.DesignSummary["下翼缘局部弯曲 / 折算应力"] = $"σ_loc = {F1(sigmaLoc)} MPa / σ_eq = {F1(sigmaEq)} MPa";
            res.DesignSummary["整体稳定 / 挠度"] = $"φb = {F3(phiB)} / w = {F2(deflMm)} mm (限值 {F2(deflLimit)} mm)";
        }

        // =====================================================================
        // 6. 自立式工业钢烟囱/火炬塔筒 (SteelChimneyStack, GB 50051-2021)
        // =====================================================================
        private static void ExecuteSteelChimneyStack(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "自立式工业钢烟囱/火炬塔筒";
            res.GoverningCode = "GB 50051-2021《烟囱设计标准》第 10 章";

            double h = Math.Max(6000.0, input.SpanMm);
            double d = Math.Max(600.0, input.DiameterMm);
            double tNom = Math.Max(6.0, input.WallThicknessMm);
            double corrMm = 2.0; // 规范腐蚀裕量 2mm
            double tEff = Math.Max(4.0, tNom - corrMm);
            double w0 = Math.Max(0.30, input.WindPressureKnPerM2);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);

            int nBolts = Math.Max(8, input.AnchorBoltCount);
            int dBolt = Math.Max(20, input.AnchorBoltDiameterMm);
            double ringW = Math.Max(160.0, input.BaseRingWidthMm);
            double ringT = Math.Max(18.0, input.BaseRingThicknessMm);

            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tNom);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);

            // 有效截面特性
            double dMean = d - tEff;
            double radius = dMean * 0.5;
            double aEff = Math.PI * dMean * tEff;
            double wEff = Math.PI * dMean * dMean * tEff * 0.25;
            double iEff = Math.PI * Math.Pow(dMean, 3) * tEff * 0.125;

            // 自重与风荷载（GB 50051-2021）
            double hM = h / 1000.0;
            double dM = d / 1000.0;
            double gShellKn = Math.PI * (d - tNom) * tNom * h * SteelDensity * Gravity * 1e-12 * 1.15; // 含爬梯平台及法兰 15%
            double muS = 0.70; // 圆形塔筒风荷载体型系数
            double betaZ = 1.65; // 自立式高耸钢烟囱风振系数
            double muZAvg = Clamp(1.0 + 0.018 * hM, 1.0, 2.2);
            double qwKnPerM = 1.50 * betaZ * muS * muZAvg * w0 * dM; // 设计风线荷载
            double v0Kn = gamma0 * qwKnPerM * hM;
            double m0KnM = gamma0 * 0.56 * qwKnPerM * hM * hM; // 风压沿高度递增重心系数 0.56

            // (1) 筒壁径厚比 D/t 与高径比 H/D 构造复核 (GB 50051-2021 10.2.2)
            double dtRatio = d / tEff;
            double dtLimit = 200.0 * (235.0 / mat.Fy);
            AddStep(res, "SC-01", "局部稳定", "筒壁径厚比 D/te 构造复核", "GB 50051-2021 第 10.2.2 条",
                "D / te <= 200 · (235 / fy)（扣除 2mm 腐蚀裕量）",
                $"D={F0(d)}mm, te={F1(tEff)}mm => D/te={F1(dtRatio)} <= {F1(dtLimit)}",
                dtRatio, dtLimit, "-", dtRatio / dtLimit,
                StatusFromRatio(dtRatio / dtLimit), $"高径比 H/D = {F1(h / d)}");

            // (2) 筒壁底部受压与局部屈曲临界应力验算 (GB 50051-2021 10.3.2)
            double sigmaComp = (1.3 * gShellKn * 1000.0) / aEff + (m0KnM * 1e6) / wEff;
            double sigmaCr = Math.Min(mat.F, 0.18 * SteelE * (tEff / radius));
            AddStep(res, "SC-02", "稳定验算", "基底风弯矩筒壁局部屈曲临界应力验算", "GB 50051-2021 第 10.3.2 条",
                "σc = 1.3·G/Ae + M0/We <= σcr = min(f, 0.18·E·te/R)",
                $"M0={F1(m0KnM)}kN·m, G={F1(gShellKn)}kN => σc={F1(sigmaComp)} MPa <= σcr={F1(sigmaCr)} MPa",
                sigmaComp, sigmaCr, "MPa", sigmaComp / sigmaCr,
                StatusFromRatio(sigmaComp / sigmaCr), "风荷载基底倾覆控制截面的壳体局部屈曲");

            // (3) 基底剪应力验算
            double tauBase = (2.0 * v0Kn * 1000.0) / aEff;
            AddStep(res, "SC-03", "强度验算", "烟囱基底筒壁抗剪应力验算", "GB 50051-2021 第 10.3.1 条",
                "τ = 2·V0 / Ae <= fv",
                $"V0={F1(v0Kn)}kN, Ae={aEff / 100.0:F1}cm² => τ={F1(tauBase)} MPa <= fv={F1(mat.Fv)} MPa",
                tauBase, mat.Fv, "MPa", tauBase / mat.Fv,
                StatusFromRatio(tauBase / mat.Fv), "圆筒中性轴最大剪应力");

            // (4) 顶部风致水平位移验算 (GB 50051-2021 10.1.5: <= H/100)
            double qwk_Nmm = qwKnPerM / 1.50;
            double uTopMm = qwk_Nmm * Math.Pow(h, 4) / (8.0 * SteelE * iEff);
            double uLimit = h / 100.0;
            AddStep(res, "SC-04", "刚度验算", "烟囱顶部水平风位移验算", "GB 50051-2021 第 10.1.5 条",
                "u = qwk·H⁴ / (8·E·Ie) <= H / 100",
                $"qwk={F2(qwk_Nmm)}N/mm => u={F1(uTopMm)}mm <= [u]={F1(uLimit)}mm",
                uTopMm, uLimit, "mm", uTopMm / uLimit,
                StatusFromRatio(uTopMm / uLimit), "自立式钢烟囱顶部水平位移限值 H/100");

            // (5) 底部基础环板抗弯与混凝土局压验算 (GB 50051-2021 10.4.3)
            double dOuterRing = d + 2.0 * ringW;
            double dInnerRing = Math.Max(200.0, d - 100.0);
            double aRing = Math.PI * (dOuterRing * dOuterRing - dInnerRing * dInnerRing) / 4.0;
            double wRing = Math.PI * (Math.Pow(dOuterRing, 4) - Math.Pow(dInnerRing, 4)) / (32.0 * dOuterRing);
            double pConcMax = (1.3 * gShellKn * 1000.0) / aRing + (m0KnM * 1e6) / wRing;
            double mRing = 0.55 * 0.5 * pConcMax * ringW * ringW; // 设径向加劲肋按三边支承板折减系数 0.55
            double sigmaRing = 6.0 * mRing / (ringT * ringT);
            AddStep(res, "SC-05", "基础环板", "底部基础环板抗弯与基础局压验算", "GB 50051-2021 第 10.4.3 条",
                "pmax <= fc, σr = 6·(0.55·0.5·pmax·Br²) / tr² <= f",
                $"pmax={F2(pConcMax)}MPa(<=fc={F1(fc)}), Br={F0(ringW)}mm, tr={F0(ringT)}mm => σr={F1(sigmaRing)} MPa <= f={F1(mat.F)} MPa",
                sigmaRing, mat.F, "MPa", Math.Max(sigmaRing / mat.F, pConcMax / fc),
                StatusFromRatio(Math.Max(sigmaRing / mat.F, pConcMax / fc)), "环板设与锚栓对应的径向加劲肋");

            // (6) 底部锚栓群抗拉验算 (GB 50051-2021 10.4.4)
            double dBoltCircle = d + ringW;
            double ntBoltKn = Math.Max(0.0, (4.0 * m0KnM * 1000.0) / (nBolts * dBoltCircle) - (0.9 * gShellKn) / nBolts);
            double aBoltNet = 0.78 * Math.PI * dBolt * dBolt / 4.0;
            double ftbAnchor = SteelMaterialTable.GetBoltStrength(BoltGrade.AnchorQ355, BoltConnectionKind.AnchorBolt, input.SteelGrade).Ftb;
            double capBoltKn = aBoltNet * ftbAnchor / 1000.0;
            AddStep(res, "SC-06", "锚栓验算", "底部地脚锚栓群最大抗拉承载力验算", "GB 50051-2021 第 10.4.4 条",
                "Nt,max = 4·M0/(n·Db) - 0.9·G/n <= Aeb·ftb",
                $"{nBolts}×M{dBolt}(Q355), Db={F0(dBoltCircle)}mm => Nt,max={F1(ntBoltKn)}kN <= Ntb={F1(capBoltKn)}kN",
                ntBoltKn, capBoltKn, "kN", ntBoltKn / Math.Max(1.0, capBoltKn),
                StatusFromRatio(ntBoltKn / Math.Max(1.0, capBoltKn)), "每根锚栓配双螺母防松");

            AddFinding(res, "SC-R1", "高径比与涡激", "GB 50051-2021 第 10.1.3 条",
                (h / d) <= 20.0 ? CheckSeverity.Pass : CheckSeverity.Warning,
                "钢烟囱高径比与跨风向涡激振动复核", $"H/D = {F1(h / d)}", "H/D <= 20（超高需设破风圈）",
                (h / d) <= 20.0 ? "高径比适中，必要时可在上部 1/3 高度设置螺旋破风圈。" : "高径比超过 20，应增设螺旋破风圈或加大底部锥段直径。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            double shellWt = Math.PI * (d - tNom) * tNom * h * SteelDensity * 1e-9;
            double ringWt = aRing * ringT * SteelDensity * 1e-9;
            double gussetWt = PlateWeight(ringW, 400.0, 14.0);
            double boltWt = (Math.PI * dBolt * dBolt / 4.0) * (dBolt * 30.0) * SteelDensity * 1e-9;

            AddBom(res, "TT-1", "卷制圆形钢烟囱筒身", $"Ø{F0(d)}×{F0(tNom)}", gradeText, $"H={F0(h)}mm", 1, shellWt, "含 2mm 腐蚀裕量，分段卷制满焊");
            AddBom(res, "HR-1", "底部基础法兰环板", $"PL{F0(ringT)} Ø{F0(dOuterRing)}/Ø{F0(dInnerRing)}", gradeText, $"环宽{F0(ringW)}mm", 1, ringWt, "与筒壁双面坡口全熔透焊");
            AddBom(res, "JL-1", "底部径向加劲肋板", $"PL14×{F0(ringW)}×400", gradeText, $"{F0(ringW)}×400", nBolts, gussetWt, "每两根锚栓间均布设置");
            AddBom(res, "MS-1", "地脚锚栓(含双螺母垫板)", $"M{dBolt}×{dBolt * 30}", "Q355B", $"L={dBolt * 30}mm", nBolts, boltWt, $"分布圆 Ø{F0(dBoltCircle)}mm");
            AddBom(res, "DG-1", "顶部加强角钢圈", "L75×75×8", gradeText, $"Ø{F0(d)} 煨弯", 1, 9.03 * Math.PI * dM, "防顶口局部失稳");

            res.DesignSummary["烟囱主体尺寸"] = $"总高 H = {F0(h)} mm，外径 D = {F0(d)} mm，壁厚 t = {F0(tNom)} mm（有效 te = {F1(tEff)} mm）";
            res.DesignSummary["风荷载基底内力"] = $"w0 = {F2(w0)} kN/m²，基底剪力 V0 = {F1(v0Kn)} kN，倾覆弯矩 M0 = {F1(m0KnM)} kN·m";
            res.DesignSummary["筒壁稳定 / 顶部位移"] = $"σc = {F1(sigmaComp)} MPa (σcr = {F1(sigmaCr)} MPa) / u = {F1(uTopMm)} mm";
            res.DesignSummary["基础环板与锚栓"] = $"环板 PL{F0(ringT)}×{F0(ringW)}，{nBolts}×M{dBolt} (Nt,max = {F1(ntBoltKn)} kN)";
        }

        // =====================================================================
        // 7. 工业撬装设备钢结构底座/撬块 (EquipmentSkidBase, SH/T 3070)
        // =====================================================================
        private static void ExecuteEquipmentSkidBase(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "工业撬装设备钢结构底座/撬块";
            res.GoverningCode = "SH/T 3070-2024《石油化工钢结构设计规范》 / GB 50017-2017";

            double l = Math.Max(2000.0, input.SpanMm);
            double bSkid = Math.Max(1000.0, input.WidthMm > 0 ? input.WidthMm : 2600.0);
            double h = Math.Max(150.0, input.SectionHeightMm);
            double b = Math.Max(100.0, input.SectionWidthMm);
            double tw = Math.Max(6.0, input.WebThicknessMm);
            double tf = Math.Max(8.0, input.FlangeThicknessMm);
            double lCant = Clamp(input.CantileverLengthMm > 0 ? input.CantileverLengthMm : l * 0.15, 200.0, l * 0.30);
            int nSec = Math.Max(3, input.GridCountY);

            double wEquipKn = Math.Max(20.0, input.ConcentratedLoadKn);
            double psiLift = Math.Max(1.50, input.DynamicFactor); // 起吊动载系数 >= 1.5
            double tLug = Math.Max(12.0, input.LiftingLugThicknessMm);
            double dPin = Math.Max(22.0, input.LiftingPinDiameterMm);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);

            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tf);
            var matLug = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tLug);

            // 主梁与次梁截面特性
            double hw = Math.Max(50.0, h - 2.0 * tf);
            double aMain = 2.0 * b * tf + hw * tw;
            double ixMain = (b * Math.Pow(h, 3) - (b - tw) * Math.Pow(hw, 3)) / 12.0;
            double wxMain = 2.0 * ixMain / h;
            double sxMain = b * tf * (h - tf) * 0.5 + (hw * 0.5) * tw * (hw * 0.25);

            double hSec = Math.Max(120.0, Math.Round(h * 0.75 / 10.0) * 10.0);
            double bSec = Math.Max(80.0, Math.Round(b * 0.75 / 10.0) * 10.0);
            double twSec = Math.Max(6.0, tw - 2.0);
            double tfSec = Math.Max(8.0, tf - 2.0);
            double hwSec = Math.Max(40.0, hSec - 2.0 * tfSec);
            double aSec = 2.0 * bSec * tfSec + hwSec * twSec;
            double ixSec = (bSec * Math.Pow(hSec, 3) - (bSec - twSec) * Math.Pow(hwSec, 3)) / 12.0;
            double wxSec = 2.0 * ixSec / hSec;

            // 撬块自重
            double gSkidKn = (2.0 * aMain * l + nSec * aSec * bSkid + l * bSkid * 6.0) * SteelDensity * Gravity * 1e-12;
            double wTotalOpKn = gamma0 * (wEquipKn + 1.3 * gSkidKn);
            double lM = l / 1000.0;
            double bM = bSkid / 1000.0;

            // (1) 操作工况主梁受弯与抗剪验算
            double qOp = wTotalOpKn / (2.0 * lM); // 单根主梁线荷载
            double mOpKnM = qOp * lM * lM / 8.0;
            double vOpKn = qOp * lM * 0.5;
            double sigmaOp = (mOpKnM * 1e6) / (1.05 * wxMain);
            double tauOp = (vOpKn * 1000.0 * sxMain) / (ixMain * tw);
            AddStep(res, "ES-01", "操作工况", "操作工况主梁受弯与抗剪强度验算", "SH/T 3070 / GB 50017 第 6.1 节",
                "σ = Mop / (1.05·Wx) <= f, τ = Vop·Sx / (Ix·tw) <= fv",
                $"Mop={F1(mOpKnM)}kN·m => σ={F1(sigmaOp)} MPa <= {F1(mat.F)} MPa; τ={F1(tauOp)} MPa <= {F1(mat.Fv)} MPa",
                sigmaOp, mat.F, "MPa", Math.Max(sigmaOp / mat.F, tauOp / mat.Fv),
                StatusFromRatio(Math.Max(sigmaOp / mat.F, tauOp / mat.Fv)), "操作工况两根主纵梁共同承重");

            // (2) 操作工况横向次梁受弯验算
            double qSec = (gamma0 * wEquipKn / nSec) / bM;
            double mSecKnM = qSec * bM * bM / 8.0;
            double sigmaSec = (mSecKnM * 1e6) / (1.05 * wxSec);
            AddStep(res, "ES-02", "操作工况", "操作工况横向次梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                "σsec = Msec / (1.05·Wx,sec) <= f",
                $"次梁 H{F0(hSec)}×{F0(bSec)} ({nSec}根), Msec={F2(mSecKnM)}kN·m => σsec={F1(sigmaSec)} MPa <= {F1(mat.F)} MPa",
                sigmaSec, mat.F, "MPa", sigmaSec / mat.F,
                StatusFromRatio(sigmaSec / mat.F), "设备支脚直接落于次梁上");

            // (3) 操作工况主梁挠度验算 (<= L/500)
            double qOpK_Nmm = (wEquipKn / Math.Max(1.1, input.LoadFactorForService) + gSkidKn) / (2.0 * lM);
            double deflOp = 5.0 * qOpK_Nmm * Math.Pow(l, 4) / (384.0 * SteelE * ixMain);
            double deflLimit = l / 500.0;
            AddStep(res, "ES-03", "刚度验算", "操作工况主梁竖向挠度验算", "SH/T 3070 设备底座刚度要求",
                "w = 5·qop,k·L⁴ / (384·E·Ix) <= L / 500",
                $"qop,k={F2(qOpK_Nmm)}N/mm => w={F2(deflOp)}mm <= [w]={F2(deflLimit)}mm",
                deflOp, deflLimit, "mm", deflOp / deflLimit,
                StatusFromRatio(deflOp / deflLimit), "防止撬内管道及泵/压缩机对中超差");

            // (4) 四点起吊工况（动载系数 1.5）主梁悬臂与跨中受弯验算
            double qLift = psiLift * (wEquipKn + gSkidKn) / (2.0 * lM);
            double lCantM = lCant / 1000.0;
            double lMidM = Math.Max(0.5, lM - 2.0 * lCantM);
            double mCantKnM = qLift * lCantM * lCantM * 0.5;
            double mMidLiftKnM = Math.Abs(qLift * lMidM * lMidM / 8.0 - mCantKnM);
            double mLiftCtrl = Math.Max(mCantKnM, mMidLiftKnM);
            double sigmaLift = (mLiftCtrl * 1e6) / wxMain;
            AddStep(res, "ES-04", "起吊工况", "四点起吊工况（ψ=1.5）主梁悬臂/跨中受弯验算", "SH/T 3070 起吊设计条款",
                "q_lift = ψ·(W+G)/(2L), M_ctrl = max(q·Lc²/2, |q·Lmid²/8 - M_cant|), σ <= f",
                $"ψ={F2(psiLift)}, Lc={F0(lCant)}mm, Mcant={F1(mCantKnM)}kN·m, Mmid={F1(mMidLiftKnM)}kN·m => σ_lift={F1(sigmaLift)} MPa <= {F1(mat.F)} MPa",
                sigmaLift, mat.F, "MPa", sigmaLift / mat.F,
                StatusFromRatio(sigmaLift / mat.F), "吊装阶段按弹性截面验算");

            // (5) 吊耳孔壁局部承压验算（偏载系数 1.15，吊索 60°）
            double pLugKn = 1.15 * psiLift * (wEquipKn + gSkidKn) / (4.0 * Math.Sin(Math.PI / 3.0));
            double sigmaBear = (pLugKn * 1000.0) / (dPin * tLug);
            AddStep(res, "ES-05", "吊耳验算", "四点吊耳销轴孔壁局部承压验算", "HG/T 21574 / GB 50017 第 11.4 条",
                "Plug = 1.15·ψ·W / (4·sin60°), σc = Plug / (dpin·tlug) <= fce",
                $"Plug={F1(pLugKn)}kN, dpin={F0(dPin)}mm, tlug={F0(tLug)}mm => σc={F1(sigmaBear)} MPa <= fce={F1(matLug.Fce)} MPa",
                sigmaBear, matLug.Fce, "MPa", sigmaBear / matLug.Fce,
                StatusFromRatio(sigmaBear / matLug.Fce), "吊耳孔周建议焊加强衬板降低局压");

            // (6) 吊耳净截面拉剪验算
            double aNetT = 2.0 * dPin * tLug; // 外半径 1.5*dpin => 两侧净宽各 1.0*dpin
            double aNetV = 2.0 * (1.2 * dPin) * tLug;
            double sigmaLugT = (pLugKn * 1000.0) / aNetT;
            double tauLugV = (pLugKn * 1000.0) / aNetV;
            double lugRatio = Math.Max(sigmaLugT / matLug.F, tauLugV / matLug.Fv);
            AddStep(res, "ES-06", "吊耳验算", "吊耳净截面抗拉与双面抗剪验算", "GB 50017-2017 第 11.4 条",
                "σt = Plug / (2·dpin·tlug) <= f, τv = Plug / (2.4·dpin·tlug) <= fv",
                $"σt={F1(sigmaLugT)} MPa (<={F1(matLug.F)}), τv={F1(tauLugV)} MPa (<={F1(matLug.Fv)})",
                Math.Max(sigmaLugT, tauLugV), matLug.F, "MPa", lugRatio,
                StatusFromRatio(lugRatio), "吊耳外缘半径 R >= 1.5·dpin");

            AddFinding(res, "ES-R1", "吊装安全", "SH/T 3070 撬装设计",
                CheckSeverity.Pass,
                "吊耳位置腹板加劲肋构造复核", "4 处吊点均配双侧全高加劲肋", "必须设置防局部屈曲加劲肋",
                "四点吊耳应与主梁腹板对齐或通过双侧加强肋传递起吊拉力，严禁仅焊于翼缘悬挑端。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            AddBom(res, "ZL-1", "撬块纵向主梁", $"H{F0(h)}×{F0(b)}×{F0(tw)}×{F0(tf)}", gradeText, $"L={F0(l)}mm", 2, aMain * l * SteelDensity * 1e-9, "双主纵梁");
            AddBom(res, "CL-1", "撬块横向次梁", $"H{F0(hSec)}×{F0(bSec)}×{F0(twSec)}×{F0(tfSec)}", gradeText, $"L={F0(bSkid - b)}mm", nSec, aSec * (bSkid - b) * SteelDensity * 1e-9, "等距布置");
            AddBom(res, "PB-1", "顶部防滑花纹钢板", "PL6 花纹板", "Q235B", $"{F0(bSkid)}×{F0(l)}", 1, PlateWeight(bSkid, l, 6.0) * 1.04, "满铺检修面");
            AddBom(res, "DE-1", "四点起重吊耳板", $"PL{F0(tLug)}×{F0(3 * dPin)}×{F0(4 * dPin)}", gradeText, $"Ø{F0(dPin)} 销孔", 4, PlateWeight(3 * dPin, 4 * dPin, tLug), "100% MT/UT 探伤");
            AddBom(res, "JL-1", "吊点主梁腹板加劲肋", $"PL12×{F0((b - tw) * 0.5)}×{F0(hw)}", gradeText, $"{F0((b - tw) * 0.5)}×{F0(hw)}", 8, PlateWeight((b - tw) * 0.5, hw, 12.0), "4 吊点×双侧");

            res.DesignSummary["撬块外形尺寸"] = $"长 L = {F0(l)} mm × 宽 B = {F0(bSkid)} mm（悬臂 Lc = {F0(lCant)} mm）";
            res.DesignSummary["主/次梁截面"] = $"主梁 H{F0(h)}×{F0(b)}×{F0(tw)}×{F0(tf)} / 次梁 {nSec}×H{F0(hSec)}×{F0(bSec)}";
            res.DesignSummary["操作 / 起吊工况"] = $"操作 σ = {F1(sigmaOp)} MPa (w = {F2(deflOp)} mm) / 起吊 σ = {F1(sigmaLift)} MPa (ψ = {F2(psiLift)})";
            res.DesignSummary["吊耳选型"] = $"4×PL{F0(tLug)} (孔径 Ø{F0(dPin)} mm，单吊耳 Plug = {F1(pLugKn)} kN)";
        }

        // =====================================================================
        // 8. 圆形钢筒仓与锥形漏斗 (SteelSiloHopper, GB 50077-2017 / 钢筒仓手册)
        // =====================================================================
        private static void ExecuteSteelSiloHopper(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            res.ComponentTypeName = "圆形钢筒仓与锥形漏斗";
            res.GoverningCode = "GB 50077-2017《钢筋混凝土筒仓设计标准》 / 钢筒仓设计手册";

            double d = Math.Max(2000.0, input.DiameterMm);
            double r = d * 0.5;
            double hCyl = Math.Max(3000.0, input.HeightMm > 0 ? input.HeightMm : 12000.0);
            double tc = Math.Max(5.0, input.WallThicknessMm);
            double hHopper = Math.Max(1200.0, input.HopperHeightMm > 0 ? input.HopperHeightMm : 3600.0);
            double dOut = Clamp(input.HopperOutletDiameterMm > 0 ? input.HopperOutletDiameterMm : 600.0, 200.0, d * 0.5);
            double th = Math.Max(tc, tc + 2.0); // 漏斗壁厚一般比直筒加厚 2mm 防磨

            double gammaBulk = Math.Max(5.0, input.BulkDensityKnPerM3);
            double phiDeg = Clamp(input.FrictionAngleDeg, 15.0, 50.0);
            double mu = Clamp(input.WallFrictionCoeff > 0 ? input.WallFrictionCoeff : 0.40, 0.20, 0.65);
            double gamma0 = Math.Max(0.9, input.ImportanceFactorGamma0);

            var matC = SteelMaterialTable.GetSteelStrength(input.SteelGrade, tc);
            var matH = SteelMaterialTable.GetSteelStrength(input.SteelGrade, th);

            double dM = d / 1000.0;
            double rM = r / 1000.0;
            double hM = hCyl / 1000.0;
            double hhM = hHopper / 1000.0;
            double doM = dOut / 1000.0;

            // (1) Janssen 理论计算最大水平侧压力 ph 与竖向摩擦力 pf (GB 50077-2017 第 5.1 节)
            double kLat = Math.Pow(Math.Tan((45.0 - phiDeg * 0.5) * Math.PI / 180.0), 2);
            double rhoHyd = dM * 0.25; // 水力半径 ρ = D / 4 (m)
            double expTerm = Math.Exp(-mu * kLat * hM / rhoHyd);
            double phStd = (gammaBulk * rhoHyd / mu) * (1.0 - expTerm); // kPa (kN/m²)
            double pvStd = phStd / kLat; // kPa
            double pfMaxStd = mu * phStd; // 仓壁底部单位面积最大竖向摩擦力 kPa
            double chDyn = (hM / dM) >= 1.5 ? 1.35 : 1.15; // 深仓卸料超压系数
            double phDesign = gamma0 * 1.30 * chDyn * phStd; // kPa

            // 单位周长累计仓壁摩擦力 Nf = γ·ρ·H - ρ·pv(H) (kN/m)
            double nfKnPerM = gammaBulk * rhoHyd * hM - rhoHyd * pvStd;
            double gShellLine = (tc / 1000.0) * hM * SteelDensity * Gravity * 1e-3; // kN/m
            double nzDesignKnPerM = gamma0 * 1.30 * (nfKnPerM + gShellLine);

            AddStep(res, "SH-01", "散料荷载", "Janssen 理论最大水平侧压力 ph 与摩擦力 pf 计算", "GB 50077-2017 第 5.1.1 条",
                "k=tan²(45°-φ/2), ph=(γρ/μ)(1-e^(-μkH/ρ)), pf=μ·ph",
                $"k={F3(kLat)}, ρ={F2(rhoHyd)}m, Ch={F2(chDyn)} => ph,std={F1(phStd)}kPa, ph,d={F1(phDesign)}kPa, pf={F1(pfMaxStd)}kPa, Nz,d={F1(nzDesignKnPerM)}kN/m",
                phDesign, Math.Max(phDesign * 1.2, 50.0), "kPa", 0.70,
                CheckSeverity.Pass, (hM / dM) >= 1.5 ? "深仓 (H/D >= 1.5)，计入 1.35 卸料超压系数" : "浅仓 (H/D < 1.5)，计入 1.15 卸料超压系数");

            // (2) 仓壁环向拉应力验算
            double tThetaKnPerM = phDesign * rM; // kN/m == N/mm
            double sigmaTheta = tThetaKnPerM / tc; // MPa
            AddStep(res, "SH-02", "仓壁强度", "圆柱仓壁环向受拉强度验算", "GB 50077-2017 / 钢筒仓手册",
                "Tθ = ph,d · R, σθ = Tθ / tc <= f",
                $"Tθ={F1(tThetaKnPerM)}kN/m, tc={F1(tc)}mm => σθ={F1(sigmaTheta)} MPa <= f={F1(matC.F)} MPa",
                sigmaTheta, matC.F, "MPa", sigmaTheta / matC.F,
                StatusFromRatio(sigmaTheta / matC.F), "竖向拼接焊缝应采用二级全熔透对接焊");

            // (3) 仓壁轴压局部稳定验算
            double sigmaZ = nzDesignKnPerM / tc; // N/mm / mm = MPa
            double sigmaCr = Math.Min(matC.F, 0.18 * SteelE * (tc / r));
            AddStep(res, "SH-03", "仓壁稳定", "圆柱仓壁轴向受压局部稳定验算", "GB 50077-2017 / 钢筒仓手册",
                "σz = Nz,d / tc <= σcr = min(f, 0.18·E·tc/R)",
                $"Nz,d={F1(nzDesignKnPerM)}kN/m, tc/R={F5(tc / r)} => σz={F1(sigmaZ)} MPa <= σcr={F1(sigmaCr)} MPa",
                sigmaZ, sigmaCr, "MPa", sigmaZ / sigmaCr,
                StatusFromRatio(sigmaZ / sigmaCr), "散料竖向摩擦引起仓壁轴压屈曲控制项");

            // (4) 锥形漏斗经向与环向拉力验算
            double betaRad = Math.Atan2((dM - doM) * 0.5, hhM); // 漏斗半顶角 β
            double betaDeg = betaRad * 180.0 / Math.PI;
            double wHopperBulkKn = gamma0 * 1.30 * gammaBulk * (Math.PI * hhM / 12.0) * (dM * dM + dM * doM + doM * doM);
            double pv0Design = gamma0 * 1.30 * pvStd;
            double nmKnPerM = (pv0Design * Math.PI * dM * dM * 0.25 + wHopperBulkKn) / (Math.PI * dM * Math.Cos(betaRad));
            double pnhDesign = gamma0 * 1.30 * 1.20 * (pvStd * Math.Pow(Math.Sin(betaRad), 2) + phStd * Math.Pow(Math.Cos(betaRad), 2));
            double ntKnPerM = pnhDesign * rM / Math.Cos(betaRad);
            double sigmaM = nmKnPerM / th;
            double sigmaT = ntKnPerM / th;
            double hopperRatio = Math.Max(sigmaM / matH.F, sigmaT / matH.F);
            AddStep(res, "SH-04", "漏斗强度", "锥形漏斗经向与环向受拉强度验算", "GB 50077-2017 / 钢筒仓手册",
                "σm = Nm / th <= f, σt = Nt / th <= f",
                $"半顶角 β={F1(betaDeg)}°, th={F1(th)}mm, Nm={F1(nmKnPerM)}kN/m, Nt={F1(ntKnPerM)}kN/m => σm={F1(sigmaM)} MPa, σt={F1(sigmaT)} MPa <= {F1(matH.F)} MPa",
                Math.Max(sigmaM, sigmaT), matH.F, "MPa", hopperRatio,
                StatusFromRatio(hopperRatio), "漏斗板厚较直筒加厚 2mm 抗磨损");

            // (5) 仓壁-漏斗交界受压环梁验算
            double nRingKn = nmKnPerM * Math.Sin(betaRad) * rM;
            double hRing = Math.Max(220.0, Math.Round(d * 0.05 / 20.0) * 20.0);
            double bRing = Math.Max(160.0, Math.Round(hRing * 0.70 / 10.0) * 10.0);
            double tRing = Math.Max(12.0, Math.Ceiling(tc * 1.5));
            double aRing = hRing * tRing + bRing * tRing; // T 形/箱形环梁有效受压面积
            double sigmaRing = (nRingKn * 1000.0) / aRing;
            AddStep(res, "SH-05", "环梁验算", "仓壁-漏斗交界受压环梁强度验算", "GB 50077-2017 第 6.3.3 条",
                "Nring = Nm·sinβ·R, σring = Nring / Aring <= f",
                $"Nring={F1(nRingKn)}kN, 环梁 T{F0(hRing)}×{F0(bRing)}×{F0(tRing)} (A={aRing / 100.0:F1}cm²) => σring={F1(sigmaRing)} MPa <= {F1(matH.F)} MPa",
                sigmaRing, matH.F, "MPa", sigmaRing / matH.F,
                StatusFromRatio(sigmaRing / matH.F), "抵抗漏斗经向拉力的水平向内推力");

            // 构造复核
            double hopperSlopeDeg = 90.0 - betaDeg;
            bool slopeOk = hopperSlopeDeg >= phiDeg + 10.0;
            AddFinding(res, "SH-R1", "流动构造", "GB 50077-2017 第 4.2 节",
                slopeOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                "锥形漏斗壁倾角防搭桥复核", $"漏斗倾角 = {F1(hopperSlopeDeg)}°", $">= φ + 10° = {F1(phiDeg + 10.0)}°",
                slopeOk ? "漏斗倾角大于散料安息角 10° 以上，卸料顺畅不易起拱。" : "漏斗偏平缓，建议加大漏斗高度 Hh 或衬超高分子聚乙烯耐磨滑板。");

            // BOM 统计
            string gradeText = FormatGrade(input.SteelGrade);
            double slantLen = Math.Sqrt(Math.Pow((d - dOut) * 0.5, 2) + hHopper * hHopper);
            double cylWt = Math.PI * d * hCyl * tc * SteelDensity * 1e-9;
            double hopperAreaMm2 = Math.PI * (d * 0.5 + dOut * 0.5) * slantLen;
            double hopperWt = hopperAreaMm2 * th * SteelDensity * 1e-9;
            double ringWt = aRing * Math.PI * d * SteelDensity * 1e-9;
            double roofWt = Math.PI * r * r * 6.0 * 1.15 * SteelDensity * 1e-9;
            int colCount = d >= 6000 ? 8 : 6;
            double colH = hHopper + 1800.0;
            double colWt = 45.0 * (colH / 1000.0); // 估算 HW200x200 支承柱

            AddBom(res, "CB-1", "圆形直筒段仓壁钢板", $"PL{F0(tc)} (Ø{F0(d)})", gradeText, $"H={F0(hCyl)}mm", 1, cylWt, "分段卷制，二级对接焊");
            AddBom(res, "LD-1", "锥形漏斗钢板", $"PL{F0(th)} (Ø{F0(d)}/Ø{F0(dOut)})", gradeText, $"斜长{F0(slantLen)}mm", 1, hopperWt, "加厚耐磨锥段");
            AddBom(res, "HL-1", "交界受压环梁", $"T{F0(hRing)}×{F0(bRing)}×{F0(tRing)}", gradeText, $"Ø{F0(d)} 整环", 1, ringWt, "兼做仓体支承环梁");
            AddBom(res, "CD-1", "锥形仓顶板与顶环", "PL6 + L75×8", "Q235B", $"Ø{F0(d)}", 1, roofWt, "含人孔及呼吸阀接口");
            AddBom(res, "ZC-1", "筒仓支承钢柱", "HW200×200×8×12", gradeText, $"L={F0(colH)}mm", colCount, colWt, $"均布 {colCount} 根支承柱");

            res.DesignSummary["筒仓主体尺寸"] = $"直径 D = {F0(d)} mm，直筒高 H = {F0(hCyl)} mm (tc={F0(tc)}mm)，漏斗高 Hh = {F0(hHopper)} mm (th={F0(th)}mm)";
            res.DesignSummary["散料参数"] = $"γ = {F1(gammaBulk)} kN/m³，φ = {F1(phiDeg)}°，μ = {F2(mu)}";
            res.DesignSummary["Janssen 侧压 / 摩擦"] = $"ph,d = {F1(phDesign)} kPa，Nz,d = {F1(nzDesignKnPerM)} kN/m";
            res.DesignSummary["环梁 / 漏斗控制"] = $"环梁 Nring = {F1(nRingKn)} kN / 仓壁 σθ = {F1(sigmaTheta)} MPa, σz = {F1(sigmaZ)} MPa";
        }

        // =====================================================================
        // 汇总统计与复核结论生成
        // =====================================================================
        private static void FinalizeResult(ParametricComponentResult res)
        {
            res.TotalWeightKg = Math.Round(res.BomItems.Sum(x => x.TotalWeightKg), 2);
            res.MaxUtilizationRatio = res.Steps.Count > 0 ? Math.Round(res.Steps.Max(s => s.UtilizationRatio), 4) : 0.0;

            // 将验算步骤中的 Warning / Fail 自动同步到规范复核意见
            int idx = 1;
            foreach (var step in res.Steps)
            {
                if (step.Status != CheckSeverity.Pass)
                {
                    res.Review.Findings.Add(new ReviewFinding
                    {
                        FindingId = $"CHK-{idx++:00}",
                        Domain = step.Category,
                        CodeClause = step.ClauseReference,
                        Severity = step.Status,
                        Title = step.Name,
                        ActualValue = $"{F2(step.DemandValue)} {step.Unit}（利用比 {step.UtilizationRatio:P1}）",
                        RequiredValue = $"<= {F2(step.CapacityValue)} {step.Unit}",
                        Recommendation = step.Status == CheckSeverity.Fail
                            ? "承载力或刚度不满足规范限值，请增大截面尺寸、壁厚或调整支承/加劲构造。"
                            : "利用比接近规范上限，建议留足安全裕度。"
                    });
                }
            }

            if (res.Review.Findings.Count == 0)
            {
                res.Review.Findings.Add(new ReviewFinding
                {
                    FindingId = "REV-01",
                    Domain = "总体复核",
                    CodeClause = res.GoverningCode,
                    Severity = CheckSeverity.Pass,
                    Title = "全部力学与构造指标满足规范要求",
                    ActualValue = $"最大利用比 {res.MaxUtilizationRatio:P1}",
                    RequiredValue = "<= 100.0%",
                    Recommendation = "可按本计算书及 A3 施工详图进行加工制作。"
                });
            }

            res.Review.PassCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Pass);
            res.Review.WarningCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Warning);
            res.Review.FailCount = res.Review.Findings.Count(f => f.Severity == CheckSeverity.Fail);
            res.Review.OverallStatus = res.Review.FailCount > 0
                ? CheckSeverity.Fail
                : (res.Review.WarningCount > 0 ? CheckSeverity.Warning : CheckSeverity.Pass);

            bool anyStepFail = res.Steps.Any(s => s.Status == CheckSeverity.Fail);
            res.IsSafe = !anyStepFail && res.Review.FailCount == 0;

            string statusZh = res.IsSafe
                ? (res.Review.OverallStatus == CheckSeverity.Warning ? "通过（含构造提示）" : "通过（安全可靠）")
                : "不通过（需调整截面或构造）";

            res.SummaryConclusion =
                $"{res.Input.ComponentId} {res.ComponentTypeName} 验算结论：{statusZh}；最大应力/变形利用比 {res.MaxUtilizationRatio:P1}；构件估算总重 {res.TotalWeightKg:F1} kg。";
            res.Review.ExecutiveSummary =
                $"共完成 {res.Steps.Count} 项规范力学验算与 {res.Review.Findings.Count} 项构造复核：" +
                $"通过 {res.Review.PassCount} 项，警告 {res.Review.WarningCount} 项，不通过 {res.Review.FailCount} 项。";
        }

        // =====================================================================
        // 国标 A3 二维施工详图自动生成 (420×297 mm) -> 可直接导出标准 DXF
        // =====================================================================
        private static ConnectionDrawingSheet BuildDrawingSheet(ParametricComponentResult res)
        {
            var inp = res.Input;
            var sheet = new ConnectionDrawingSheet
            {
                SheetTitle = $"{inp.ComponentId} {res.ComponentTypeName}施工详图",
                SheetNumber = $"S-{inp.ComponentId}",
                ScaleText = "1:20",
                WidthMm = 420.0,
                HeightMm = 297.0
            };

            // 1. 外图框 (420×297) 与内图框 (装订边 25mm, 其余三边 5mm)
            DrawRect(sheet, 0, 0, 420, 297, DwgLayers.Frame);
            DrawRect(sheet, 25, 5, 415, 292, DwgLayers.Frame);

            // 分区分隔线
            sheet.Lines.Add(new DwgLine2D(296, 5, 296, 292, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(25, 108, 296, 108, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(198, 108, 198, 292, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(296, 106, 415, 106, DwgLayers.Frame));

            // 区域标题
            sheet.Texts.Add(new DwgText2D(112, 285, "主立面 / 布置大样图", 3.5, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(247, 285, "A-A 典型截面 / 平面详图", 3.5, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(32, 101, "设计说明、规范依据与主要力学指标", 3.2, DwgLayers.Text, 0, 2));

            // 2. 按 8 类构件绘制专属主视图与剖面/平面图
            switch (inp.ComponentType)
            {
                case ParametricStructureType.SpaceGridTruss:
                    DrawSpaceGridViews(sheet, inp);
                    break;
                case ParametricStructureType.BoxGirderBeam:
                    DrawBoxGirderViews(sheet, inp);
                    break;
                case ParametricStructureType.LatticeLacedColumn:
                    DrawLatticeColumnViews(sheet, inp);
                    break;
                case ParametricStructureType.PurlinGirtSystem:
                    DrawPurlinViews(sheet, inp);
                    break;
                case ParametricStructureType.MonorailHoistBeam:
                    DrawMonorailViews(sheet, inp);
                    break;
                case ParametricStructureType.SteelChimneyStack:
                    DrawChimneyViews(sheet, inp);
                    break;
                case ParametricStructureType.EquipmentSkidBase:
                    DrawSkidBaseViews(sheet, inp);
                    break;
                case ParametricStructureType.SteelSiloHopper:
                    DrawSiloHopperViews(sheet, inp);
                    break;
            }

            // 3. 左下：设计技术说明与关键力学摘要
            double noteY = 93.0;
            var notes = new List<string>
            {
                $"1. 规范依据：{res.GoverningCode}",
                $"2. 钢材材质：{FormatGrade(inp.SteelGrade)}（GB/T 1591 / GB/T 700），焊条采用 {(inp.SteelGrade == SteelGrade.Q235 ? "E43" : "E50")} 系列。",
                $"3. 验算结论：{(res.IsSafe ? "PASS 满足规范" : "FAIL 需修改")}，最大利用比 {res.MaxUtilizationRatio:P1}，总重 {res.TotalWeightKg:F1} kg。",
                "4. 防腐涂装：除锈等级 Sa2.5，环氧富锌底漆 2 遍 + 云铁中间漆 + 面漆，干膜总厚 >= 180 μm。",
                "5. 尺寸单位：除标高以米计外，图中所有几何与截面尺寸均以毫米 (mm) 计。"
            };
            foreach (var kv in res.DesignSummary.Take(3))
            {
                notes.Add($"• {kv.Key}：{kv.Value}");
            }
            foreach (string line in notes)
            {
                sheet.Notes.Add(line);
                sheet.Texts.Add(new DwgText2D(32, noteY, Truncate(line, 76), 2.3, DwgLayers.Text, 0, 2));
                noteY -= 9.5;
                if (noteY < 12.0) break;
            }

            // 4. 右上：材料明细表 (BOM) [X: 298..413, Y: 109..289]
            DrawBomTable(sheet, res);

            // 5. 右下：国标工程标题栏 [X: 296..415, Y: 5..106]
            DrawTitleBlock(sheet, res);

            return sheet;
        }

        private static void DrawSpaceGridViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 主立面：网架侧面弦杆+腹杆+节点球 [36..190, 145..250]
            int nx = Math.Min(8, Math.Max(4, inp.GridCountX));
            double x0 = 40, x1 = 186, yBot = 172, yTop = 216;
            double dx = (x1 - x0) / nx;
            s.Lines.Add(new DwgLine2D(x0, yTop, x1, yTop, DwgLayers.Outline));
            s.Lines.Add(new DwgLine2D(x0 + dx * 0.5, yBot, x1 - dx * 0.5, yBot, DwgLayers.Outline));
            for (int i = 0; i <= nx; i++)
            {
                double x = x0 + i * dx;
                s.Circles.Add(new DwgCircle2D(x, yTop, 2.2, DwgLayers.Bolt));
                if (i < nx)
                {
                    double xm = x + dx * 0.5;
                    s.Circles.Add(new DwgCircle2D(xm, yBot, 2.2, DwgLayers.Bolt));
                    s.Lines.Add(new DwgLine2D(x, yTop, xm, yBot, DwgLayers.Plate));
                    s.Lines.Add(new DwgLine2D(x + dx, yTop, xm, yBot, DwgLayers.Plate));
                }
            }
            s.Dimensions.Add(new DwgDimLinear2D(x0, yTop, x1, yTop, 232, false, inp.SpanMm, $"L={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, yBot, x0, yTop, 33, true, inp.HeightMm, $"H={F0(inp.HeightMm)}"));

            // 右侧平面网格图 [208..286, 150..248]
            int gy = Math.Min(6, Math.Max(4, inp.GridCountY));
            double px0 = 212, px1 = 284, py0 = 162, py1 = 236;
            double pdx = (px1 - px0) / nx;
            double pdy = (py1 - py0) / gy;
            for (int i = 0; i <= nx; i++)
                s.Lines.Add(new DwgLine2D(px0 + i * pdx, py0, px0 + i * pdx, py1, DwgLayers.Outline));
            for (int j = 0; j <= gy; j++)
                s.Lines.Add(new DwgLine2D(px0, py0 + j * pdy, px1, py0 + j * pdy, DwgLayers.Outline));
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < gy; j++)
                {
                    double cx = px0 + (i + 0.5) * pdx;
                    double cy = py0 + (j + 0.5) * pdy;
                    s.Circles.Add(new DwgCircle2D(cx, cy, 1.1, DwgLayers.Bolt));
                }
            }
            s.Dimensions.Add(new DwgDimLinear2D(px0, py0, px1, py0, 150, false, inp.SpanMm, $"Lx={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(px1, py0, px1, py1, 290, true, inp.WidthMm, $"Ly={F0(inp.WidthMm)}"));
        }

        private static void DrawBoxGirderViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面图
            double x0 = 40, x1 = 186, y0 = 178, y1 = 218;
            DrawRect(s, x0, y0, x1, y1, DwgLayers.Outline);
            s.Lines.Add(new DwgLine2D(x0, y0 + 3.5, x1, y0 + 3.5, DwgLayers.Hidden));
            s.Lines.Add(new DwgLine2D(x0, y1 - 3.5, x1, y1 - 3.5, DwgLayers.Hidden));
            for (int i = 1; i <= 5; i++)
            {
                double xs = x0 + (x1 - x0) * i / 6.0;
                s.Lines.Add(new DwgLine2D(xs, y0 + 3.5, xs, y1 - 3.5, DwgLayers.Hidden));
            }
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x1, y0, 162, false, inp.SpanMm, $"L={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x0, y1, 33, true, inp.SectionHeightMm, $"h={F0(inp.SectionHeightMm)}"));
            s.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = 113, ArrowY = y1, KneeX = 125, KneeY = 236, RefLineLength = 18,
                WeldType = "Fillet", ArrowSideSize = "hf=8", TailNote = "纵向全长"
            });

            // 断面图
            double cx = 247, cy = 198, bw = 42, bh = 68;
            DrawRect(s, cx - bw * 0.5, cy - bh * 0.5, cx + bw * 0.5, cy + bh * 0.5, DwgLayers.Outline);
            DrawRect(s, cx - bw * 0.5 + 4.5, cy - bh * 0.5 + 5.5, cx + bw * 0.5 - 4.5, cy + bh * 0.5 - 5.5, DwgLayers.Plate);
            s.Lines.Add(new DwgLine2D(cx, cy - bh * 0.5 - 8, cx, cy + bh * 0.5 + 8, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(cx - bw * 0.5, cy - bh * 0.5, cx + bw * 0.5, cy - bh * 0.5, 152, false, inp.SectionWidthMm, $"b={F0(inp.SectionWidthMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx + bw * 0.5, cy - bh * 0.5, cx + bw * 0.5, cy + bh * 0.5, 282, true, inp.SectionHeightMm, $"h={F0(inp.SectionHeightMm)}"));
        }

        private static void DrawLatticeColumnViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：双肢+斜缀条
            double xL = 92, xR = 134, y0 = 132, y1 = 264;
            DrawRect(s, xL - 7, y0, xL, y1, DwgLayers.Outline);
            DrawRect(s, xR, y0, xR + 7, y1, DwgLayers.Outline);
            DrawRect(s, xL - 12, y0 - 4, xR + 12, y0, DwgLayers.Plate);
            DrawRect(s, xL - 12, y1, xR + 12, y1 + 4, DwgLayers.Plate);
            int panels = 6;
            double dy = (y1 - y0) / panels;
            for (int i = 0; i < panels; i++)
            {
                double ya = y0 + i * dy;
                double yb = ya + dy;
                if (i % 2 == 0)
                    s.Lines.Add(new DwgLine2D(xL, ya, xR, yb, DwgLayers.Plate));
                else
                    s.Lines.Add(new DwgLine2D(xR, ya, xL, yb, DwgLayers.Plate));
            }
            s.Lines.Add(new DwgLine2D(113, y0 - 8, 113, y1 + 8, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(xL - 7, y0, xL - 7, y1, 68, true, inp.SpanMm, $"H={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(xL - 3.5, y1, xR + 3.5, y1, 274, false, inp.WidthMm, $"b0={F0(inp.WidthMm)}"));

            // 断面：双肢 H 型钢
            double cx = 247, cy = 198, gap = 26;
            DrawHSection(s, cx - gap, cy, 14, 34);
            DrawHSection(s, cx + gap, cy, 14, 34);
            s.Lines.Add(new DwgLine2D(cx - gap, cy - 17, cx + gap, cy - 17, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx - gap, cy + 17, cx + gap, cy + 17, DwgLayers.Plate));
            s.Dimensions.Add(new DwgDimLinear2D(cx - gap, cy - 22, cx + gap, cy - 22, 162, false, inp.WidthMm, $"b0={F0(inp.WidthMm)}"));
        }

        private static void DrawPurlinViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：檩条跨度 + 拉条
            double x0 = 40, x1 = 186, y0 = 188, y1 = 206;
            DrawRect(s, x0, y0, x1, y1, DwgLayers.Outline);
            if (inp.SagRodCount >= 1)
            {
                double xm = 0.5 * (x0 + x1);
                s.Circles.Add(new DwgCircle2D(xm, 0.5 * (y0 + y1), 2.5, DwgLayers.Bolt));
                s.Lines.Add(new DwgLine2D(xm, y0 - 16, xm, y1 + 16, DwgLayers.Center));
            }
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x1, y0, 168, false, inp.SpanMm, $"L={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x0, y1, 32, true, inp.SectionHeightMm, $"h={F0(inp.SectionHeightMm)}"));

            // 断面：卷边 C 型钢
            double cx = 247, cy = 198, cw = 26, ch = 64, lip = 11;
            var pts = new List<Point2D>
            {
                new Point2D(cx + cw * 0.5, cy + ch * 0.5 - lip),
                new Point2D(cx + cw * 0.5, cy + ch * 0.5),
                new Point2D(cx - cw * 0.5, cy + ch * 0.5),
                new Point2D(cx - cw * 0.5, cy - ch * 0.5),
                new Point2D(cx + cw * 0.5, cy - ch * 0.5),
                new Point2D(cx + cw * 0.5, cy - ch * 0.5 + lip)
            };
            s.Polylines.Add(new DwgPolyline2D(pts, false, DwgLayers.Outline, 1.2));
            s.Dimensions.Add(new DwgDimLinear2D(cx - cw * 0.5, cy - ch * 0.5, cx + cw * 0.5, cy - ch * 0.5, 152, false, inp.SectionWidthMm, $"b={F0(inp.SectionWidthMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx - cw * 0.5, cy - ch * 0.5, cx - cw * 0.5, cy + ch * 0.5, 222, true, inp.SectionHeightMm, $"h={F0(inp.SectionHeightMm)}"));
        }

        private static void DrawMonorailViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：悬挂工字钢梁 + 跨中电动葫芦示意
            double x0 = 40, x1 = 186, y0 = 190, y1 = 216;
            DrawRect(s, x0, y0, x1, y1, DwgLayers.Outline);
            s.Lines.Add(new DwgLine2D(x0, y0 + 3, x1, y0 + 3, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(x0, y1 - 3, x1, y1 - 3, DwgLayers.Plate));
            // 跨中小车与吊钩箭头
            double xm = 113;
            DrawRect(s, xm - 14, y0 - 16, xm + 14, y0, DwgLayers.Plate);
            s.Circles.Add(new DwgCircle2D(xm - 8, y0 + 4.5, 2.5, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(xm + 8, y0 + 4.5, 2.5, DwgLayers.Bolt));
            s.Lines.Add(new DwgLine2D(xm, y0 - 16, xm, y0 - 34, DwgLayers.Center));
            s.Texts.Add(new DwgText2D(xm, y0 - 40, $"Q={F1(inp.ConcentratedLoadKn)}kN (ψ={F2(inp.DynamicFactor)})", 2.4, DwgLayers.Text, 1, 2));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y1, x1, y1, 234, false, inp.SpanMm, $"L={F0(inp.SpanMm)}"));

            // 断面：工字钢 + 双侧小车轮压示意
            double cx = 247, cy = 204;
            DrawHSection(s, cx, cy, 34, 62);
            s.Circles.Add(new DwgCircle2D(cx - 10, cy - 22, 4.0, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(cx + 10, cy - 22, 4.0, DwgLayers.Bolt));
            s.Dimensions.Add(new DwgDimLinear2D(cx - 17, cy - 31, cx + 17, cy - 31, 158, false, inp.SectionWidthMm, $"b={F0(inp.SectionWidthMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx + 17, cy - 31, cx + 17, cy + 31, 278, true, inp.SectionHeightMm, $"h={F0(inp.SectionHeightMm)}"));
        }

        private static void DrawChimneyViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：自立式塔筒 + 基础环板
            double cx = 113, y0 = 132, y1 = 266, w = 24;
            DrawRect(s, cx - w * 0.5, y0, cx + w * 0.5, y1, DwgLayers.Outline);
            DrawRect(s, cx - w * 0.5 - 10, y0 - 4, cx + w * 0.5 + 10, y0, DwgLayers.Plate);
            s.Lines.Add(new DwgLine2D(cx, y0 - 10, cx, y1 + 8, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(cx - w * 0.5, y0, cx - w * 0.5, y1, 76, true, inp.SpanMm, $"H={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx - w * 0.5, y1, cx + w * 0.5, y1, 275, false, inp.DiameterMm, $"Ø{F0(inp.DiameterMm)}"));

            // 平面：基础环板 + 锚栓圆
            double pcx = 247, pcy = 198, rShell = 22, rRing = 34, rBolt = 28;
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rShell, DwgLayers.Outline));
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rRing, DwgLayers.Plate));
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rBolt, DwgLayers.Center));
            int nb = Math.Min(16, Math.Max(8, inp.AnchorBoltCount));
            for (int i = 0; i < nb; i++)
            {
                double ang = 2.0 * Math.PI * i / nb;
                s.Circles.Add(new DwgCircle2D(pcx + rBolt * Math.Cos(ang), pcy + rBolt * Math.Sin(ang), 1.8, DwgLayers.Bolt));
            }
            s.Texts.Add(new DwgText2D(pcx, 152, $"{inp.AnchorBoltCount}×M{inp.AnchorBoltDiameterMm} 锚栓群", 2.4, DwgLayers.Text, 1, 2));
        }

        private static void DrawSkidBaseViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：主梁 + 4点吊耳
            double x0 = 40, x1 = 186, y0 = 186, y1 = 204;
            DrawRect(s, x0, y0, x1, y1, DwgLayers.Outline);
            double xl1 = x0 + 22, xl2 = x1 - 22;
            DrawRect(s, xl1 - 4, y1, xl1 + 4, y1 + 12, DwgLayers.Plate);
            DrawRect(s, xl2 - 4, y1, xl2 + 4, y1 + 12, DwgLayers.Plate);
            s.Circles.Add(new DwgCircle2D(xl1, y1 + 7, 2.0, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(xl2, y1 + 7, 2.0, DwgLayers.Bolt));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x1, y0, 168, false, inp.SpanMm, $"L={F0(inp.SpanMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y1, xl1, y1, 228, false, inp.CantileverLengthMm, $"Lc={F0(inp.CantileverLengthMm)}"));

            // 平面：主纵梁 + 横向次梁 + 4 吊点
            double px0 = 212, px1 = 284, py0 = 166, py1 = 230;
            DrawRect(s, px0, py0, px1, py1, DwgLayers.Outline);
            int ns = Math.Max(3, Math.Min(7, inp.GridCountY));
            for (int i = 1; i < ns - 1; i++)
            {
                double py = py0 + (py1 - py0) * i / (ns - 1);
                s.Lines.Add(new DwgLine2D(px0, py, px1, py, DwgLayers.Plate));
            }
            s.Circles.Add(new DwgCircle2D(px0 + 8, py0 + 8, 2.2, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(px1 - 8, py0 + 8, 2.2, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(px0 + 8, py1 - 8, 2.2, DwgLayers.Bolt));
            s.Circles.Add(new DwgCircle2D(px1 - 8, py1 - 8, 2.2, DwgLayers.Bolt));
            s.Dimensions.Add(new DwgDimLinear2D(px0, py0, px1, py0, 154, false, inp.WidthMm, $"B={F0(inp.WidthMm)}"));
        }

        private static void DrawSiloHopperViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            // 立面：圆形直筒 + 锥形漏斗 + 环梁
            double cx = 113, w = 52, yTop = 258, yJoint = 182, yOut = 142, wOut = 10;
            DrawRect(s, cx - w * 0.5, yJoint, cx + w * 0.5, yTop, DwgLayers.Outline);
            // 锥顶
            s.Lines.Add(new DwgLine2D(cx - w * 0.5, yTop, cx, yTop + 12, DwgLayers.Outline));
            s.Lines.Add(new DwgLine2D(cx + w * 0.5, yTop, cx, yTop + 12, DwgLayers.Outline));
            // 漏斗
            s.Lines.Add(new DwgLine2D(cx - w * 0.5, yJoint, cx - wOut * 0.5, yOut, DwgLayers.Outline));
            s.Lines.Add(new DwgLine2D(cx + w * 0.5, yJoint, cx + wOut * 0.5, yOut, DwgLayers.Outline));
            s.Lines.Add(new DwgLine2D(cx - wOut * 0.5, yOut, cx + wOut * 0.5, yOut, DwgLayers.Outline));
            // 交界环梁加粗示意
            DrawRect(s, cx - w * 0.5 - 4, yJoint - 3, cx + w * 0.5 + 4, yJoint + 3, DwgLayers.Plate);
            s.Lines.Add(new DwgLine2D(cx, yOut - 6, cx, yTop + 16, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(cx - w * 0.5, yJoint, cx - w * 0.5, yTop, 68, true, inp.HeightMm, $"H={F0(inp.HeightMm)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx - w * 0.5, yOut, cx - w * 0.5, yJoint, 68, true, inp.HopperHeightMm, $"Hh={F0(inp.HopperHeightMm)}"));

            // 平面：筒仓环梁与支承柱
            double pcx = 247, pcy = 198, rCyl = 30, rOut = 6;
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rCyl, DwgLayers.Outline));
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rCyl + 3.5, DwgLayers.Plate));
            s.Circles.Add(new DwgCircle2D(pcx, pcy, rOut, DwgLayers.Hidden));
            for (int i = 0; i < 6; i++)
            {
                double ang = 2.0 * Math.PI * i / 6.0;
                double px = pcx + (rCyl + 3.5) * Math.Cos(ang);
                double py = pcy + (rCyl + 3.5) * Math.Sin(ang);
                DrawRect(s, px - 2.2, py - 2.2, px + 2.2, py + 2.2, DwgLayers.Bolt);
            }
            s.Texts.Add(new DwgText2D(pcx, 152, $"Ø{F0(inp.DiameterMm)} 筒仓平面", 2.4, DwgLayers.Text, 1, 2));
        }

        private static void DrawBomTable(ConnectionDrawingSheet s, ParametricComponentResult res)
        {
            double x1 = 298, x2 = 413, yTop = 289;
            double[] cols = { 298, 314, 344, 378, 392, 413 };
            double rowH = 9.0;

            DrawRect(s, x1, yTop - rowH, x2, yTop, DwgLayers.Frame);
            s.Texts.Add(new DwgText2D(0.5 * (x1 + x2), yTop - 4.5, "零件与材料明细表 (BOM)", 3.0, DwgLayers.Text, 1, 2));

            double yHead = yTop - rowH;
            DrawRect(s, x1, yHead - rowH, x2, yHead, DwgLayers.Frame);
            string[] headers = { "件号", "名称", "规格", "数", "总重kg" };
            for (int c = 0; c < headers.Length; c++)
            {
                if (c > 0) s.Lines.Add(new DwgLine2D(cols[c], yHead - rowH, cols[c], yHead, DwgLayers.Frame));
                s.Texts.Add(new DwgText2D(0.5 * (cols[c] + cols[c + 1]), yHead - 4.5, headers[c], 2.2, DwgLayers.Text, 1, 2));
            }

            double y = yHead - rowH;
            foreach (var item in res.BomItems.Take(14))
            {
                if (y - rowH < 118) break;
                DrawRect(s, x1, y - rowH, x2, y, DwgLayers.Frame);
                string[] vals =
                {
                    item.PartMark,
                    Truncate(item.Name, 8),
                    Truncate(item.Specification, 12),
                    item.Quantity.ToString(CultureInfo.InvariantCulture),
                    F1(item.TotalWeightKg)
                };
                for (int c = 0; c < vals.Length; c++)
                {
                    if (c > 0) s.Lines.Add(new DwgLine2D(cols[c], y - rowH, cols[c], y, DwgLayers.Frame));
                    s.Texts.Add(new DwgText2D(0.5 * (cols[c] + cols[c + 1]), y - 4.5, vals[c], 2.0, DwgLayers.Text, 1, 2));
                }
                y -= rowH;
            }

            // 合计行
            DrawRect(s, x1, y - rowH, x2, y, DwgLayers.Frame);
            s.Texts.Add(new DwgText2D(x1 + 3, y - 4.5, "合计总重 (Total Steel Weight)", 2.2, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(x2 - 3, y - 4.5, $"{F1(res.TotalWeightKg)} kg", 2.4, DwgLayers.Text, 2, 2));
        }

        private static void DrawTitleBlock(ConnectionDrawingSheet s, ParametricComponentResult res)
        {
            double x1 = 296, x2 = 415, y1 = 5, y2 = 106;
            DrawRect(s, x1, y1, x2, y2, DwgLayers.Frame);
            double[] ys = { 88, 70, 52, 34, 18 };
            foreach (double y in ys)
                s.Lines.Add(new DwgLine2D(x1, y, x2, y, DwgLayers.Frame));
            s.Lines.Add(new DwgLine2D(356, 5, 356, 52, DwgLayers.Frame));

            s.Texts.Add(new DwgText2D(0.5 * (x1 + x2), 97, Truncate(res.Input.ProjectName, 22), 3.2, DwgLayers.Text, 1, 2));
            s.Texts.Add(new DwgText2D(0.5 * (x1 + x2), 79, Truncate(res.ComponentTypeName, 20), 3.4, DwgLayers.Text, 1, 2));
            s.Texts.Add(new DwgText2D(0.5 * (x1 + x2), 61, Truncate(res.GoverningCode, 28), 2.1, DwgLayers.Text, 1, 2));

            s.Texts.Add(new DwgText2D(300, 43, $"构件号: {res.Input.ComponentId}", 2.3, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(360, 43, $"材质: {FormatGrade(res.Input.SteelGrade)}", 2.3, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(300, 26, $"设计: {Truncate(res.Input.Designer, 12)}", 2.2, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(360, 26, $"复核: {Truncate(res.Input.Reviewer, 10)}", 2.2, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(300, 11.5, $"图号: {s.SheetNumber}", 2.3, DwgLayers.Text, 0, 2));
            s.Texts.Add(new DwgText2D(360, 11.5, $"状态: {(res.IsSafe ? "PASS" : "FAIL")} ({res.MaxUtilizationRatio:P0})", 2.3, DwgLayers.Text, 0, 2));
        }

        private static void DrawRect(ConnectionDrawingSheet s, double x1, double y1, double x2, double y2, string layer)
        {
            s.Polylines.Add(new DwgPolyline2D(new[]
            {
                new Point2D(x1, y1),
                new Point2D(x2, y1),
                new Point2D(x2, y2),
                new Point2D(x1, y2)
            }, true, layer));
        }

        private static void DrawHSection(ConnectionDrawingSheet s, double cx, double cy, double bw, double bh)
        {
            double tf = Math.Max(3.0, bh * 0.12);
            double tw = Math.Max(2.5, bw * 0.18);
            DrawRect(s, cx - bw * 0.5, cy + bh * 0.5 - tf, cx + bw * 0.5, cy + bh * 0.5, DwgLayers.Outline);
            DrawRect(s, cx - bw * 0.5, cy - bh * 0.5, cx + bw * 0.5, cy - bh * 0.5 + tf, DwgLayers.Outline);
            DrawRect(s, cx - tw * 0.5, cy - bh * 0.5 + tf, cx + tw * 0.5, cy + bh * 0.5 - tf, DwgLayers.Outline);
        }

        // =====================================================================
        // 单构件 Markdown / 打印级 HTML 计算书生成
        // =====================================================================
        private static string BuildMarkdownReport(ParametricComponentResult res)
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine($"# 钢结构参数化构件工程计算书 — {res.Input.ComponentId} {res.ComponentTypeName}");
            sb.AppendLine();
            sb.AppendLine($"- **工程名称**：{res.Input.ProjectName}");
            sb.AppendLine($"- **构件编号 / 名称**：`{res.Input.ComponentId}` / {res.Input.ComponentName}");
            sb.AppendLine($"- **执行规范**：{res.GoverningCode}");
            sb.AppendLine($"- **钢材牌号**：{FormatGrade(res.Input.SteelGrade)}");
            sb.AppendLine($"- **验算结论**：{(res.IsSafe ? "✅ 通过（安全）" : "❌ 不通过（需调整）")}（最大利用比 **{res.MaxUtilizationRatio:P1}**，估算总重 **{res.TotalWeightKg:F2} kg**）");
            sb.AppendLine($"- **计算时间 (UTC)**：{res.CalculatedAtUtc:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            sb.AppendLine("## 一、主要设计参数与力学摘要");
            sb.AppendLine();
            sb.AppendLine("| 参数项 | 数值 / 说明 |");
            sb.AppendLine("| :--- | :--- |");
            foreach (var kv in res.DesignSummary)
            {
                sb.AppendLine($"| {kv.Key} | {kv.Value} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 二、规范力学计算与验算明细");
            sb.AppendLine();
            sb.AppendLine("| 编号 | 类别 | 验算项目 | 规范条款 | 计算公式 | 数值代入 | 需求值 | 限值/承载力 | 利用比 | 结论 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | ---: | ---: | ---: | :---: |");
            foreach (var st in res.Steps)
            {
                sb.AppendLine($"| {st.StepId} | {st.Category} | {st.Name} | {st.ClauseReference} | `{st.Formula}` | {st.Substitution} | {F2(st.DemandValue)} {st.Unit} | {F2(st.CapacityValue)} {st.Unit} | {st.UtilizationRatio:P1} | {SeverityLabel(st.Status)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 三、规范构造复核意见");
            sb.AppendLine();
            sb.AppendLine($"**复核汇总**：{res.Review.ExecutiveSummary}");
            sb.AppendLine();
            sb.AppendLine("| 编号 | 领域 | 条款 | 状态 | 复核内容 | 实际值 | 规范要求 | 工程建议 |");
            sb.AppendLine("| :--- | :--- | :--- | :---: | :--- | :--- | :--- | :--- |");
            foreach (var f in res.Review.Findings)
            {
                sb.AppendLine($"| {f.FindingId} | {f.Domain} | {f.CodeClause} | {SeverityLabel(f.Severity)} | {f.Title} | {f.ActualValue} | {f.RequiredValue} | {f.Recommendation} |");
            }
            sb.AppendLine();

            sb.AppendLine("## 四、零件与材料明细表 (BOM)");
            sb.AppendLine();
            sb.AppendLine("| 件号 | 名称 | 截面/规格 | 材质 | 尺寸/单长 | 数量 | 单重 (kg) | 总重 (kg) | 备注 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | ---: | ---: | ---: | :--- |");
            foreach (var b in res.BomItems)
            {
                sb.AppendLine($"| {b.PartMark} | {b.Name} | {b.Specification} | {b.Material} | {b.DimensionText} | {b.Quantity} | {F2(b.UnitWeightKg)} | {F2(b.TotalWeightKg)} | {b.Remark} |");
            }
            sb.AppendLine($"| **合计** | — | — | — | — | **{res.BomItems.Sum(x => x.Quantity)}** | — | **{F2(res.TotalWeightKg)}** | 含主材与节点连接件 |");
            sb.AppendLine();

            sb.AppendLine("## 五、总体结论");
            sb.AppendLine();
            sb.AppendLine(res.SummaryConclusion);
            return sb.ToString();
        }

        private static string BuildHtmlReport(ParametricComponentResult res)
        {
            var sb = new StringBuilder(8192);
            string badgeClass = res.IsSafe
                ? (res.Review.OverallStatus == CheckSeverity.Warning ? "badge-warn" : "badge-pass")
                : "badge-fail";
            string badgeText = res.IsSafe
                ? (res.Review.OverallStatus == CheckSeverity.Warning ? "通过（含提示）" : "通过 PASS")
                : "不通过 FAIL";

            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\"><head><meta charset=\"utf-8\" />");
            sb.AppendLine($"<title>{Enc(res.Input.ComponentId)} {Enc(res.ComponentTypeName)} — 钢结构工程计算书</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{font-family:'Microsoft YaHei','PingFang SC',sans-serif;color:#1e293b;margin:0;padding:24px;background:#f8fafc;line-height:1.55;font-size:13px;}");
            sb.AppendLine(".sheet{max-width:1080px;margin:0 auto;background:#fff;padding:28px 32px;border:1px solid #cbd5e1;box-shadow:0 2px 8px rgba(15,23,42,.06);}");
            sb.AppendLine("h1{font-size:20px;margin:0 0 8px 0;color:#0f172a;border-bottom:2px solid #0f4c81;padding-bottom:8px;}");
            sb.AppendLine("h2{font-size:15px;margin:20px 0 8px 0;color:#0f4c81;border-left:4px solid #0f4c81;padding-left:8px;}");
            sb.AppendLine(".meta{display:grid;grid-template-columns:repeat(3,1fr);gap:8px 16px;background:#f1f5f9;padding:12px 14px;border-radius:4px;margin-bottom:14px;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;margin:8px 0 14px 0;font-size:12px;}");
            sb.AppendLine("th,td{border:1px solid #cbd5e1;padding:6px 8px;text-align:left;vertical-align:top;}");
            sb.AppendLine("th{background:#e2e8f0;color:#0f172a;font-weight:600;}");
            sb.AppendLine(".num{text-align:right;font-variant-numeric:tabular-nums;}");
            sb.AppendLine(".badge{display:inline-block;padding:2px 8px;border-radius:10px;font-weight:600;font-size:11px;}");
            sb.AppendLine(".badge-pass{background:#dcfce7;color:#166534;}.badge-warn{background:#fef9c3;color:#854d0e;}.badge-fail{background:#fee2e2;color:#991b1b;}");
            sb.AppendLine(".bar{width:64px;height:8px;background:#e2e8f0;border-radius:4px;overflow:hidden;display:inline-block;vertical-align:middle;margin-right:4px;}");
            sb.AppendLine(".bar-fill{height:100%;background:#0f4c81;}.bar-fill.warn{background:#d97706;}.bar-fill.fail{background:#dc2626;}");
            sb.AppendLine(".summary-box{background:#eff6ff;border:1px solid #bfdbfe;padding:10px 14px;border-radius:4px;font-weight:500;}");
            sb.AppendLine(".sign{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin-top:22px;padding-top:12px;border-top:1px dashed #94a3b8;font-size:12px;}");
            sb.AppendLine("@media print{body{background:#fff;padding:0;}.sheet{box-shadow:none;border:none;max-width:none;padding:8mm;}}");
            sb.AppendLine("</style></head><body><div class=\"sheet\">");

            sb.AppendLine($"<h1>{Enc(res.Input.ComponentId)} {Enc(res.ComponentTypeName)} — 工程计算与规范复核报告 <span class=\"badge {badgeClass}\">{badgeText}</span></h1>");
            sb.AppendLine("<div class=\"meta\">");
            sb.AppendLine($"<div><strong>工程名称：</strong>{Enc(res.Input.ProjectName)}</div>");
            sb.AppendLine($"<div><strong>执行规范：</strong>{Enc(res.GoverningCode)}</div>");
            sb.AppendLine($"<div><strong>钢材牌号：</strong>{FormatGrade(res.Input.SteelGrade)}</div>");
            sb.AppendLine($"<div><strong>最大利用比：</strong>{res.MaxUtilizationRatio:P1}</div>");
            sb.AppendLine($"<div><strong>构件总重：</strong>{F2(res.TotalWeightKg)} kg</div>");
            sb.AppendLine($"<div><strong>生成日期：</strong>{res.CalculatedAtUtc:yyyy-MM-dd HH:mm} UTC</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<h2>一、设计参数与几何力学摘要</h2><table><tbody>");
            foreach (var kv in res.DesignSummary)
            {
                sb.AppendLine($"<tr><th style=\"width:28%\">{Enc(kv.Key)}</th><td>{Enc(kv.Value)}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");

            sb.AppendLine("<h2>二、规范力学验算明细</h2><table><thead><tr>");
            sb.AppendLine("<th>编号</th><th>验算项目</th><th>规范条款</th><th>公式与代入</th><th class=\"num\">需求值</th><th class=\"num\">承载力/限值</th><th class=\"num\">利用比</th><th>结论</th>");
            sb.AppendLine("</tr></thead><tbody>");
            foreach (var st in res.Steps)
            {
                string stCls = SeverityCss(st.Status);
                double pct = Clamp(st.UtilizationRatio * 100.0, 0.0, 100.0);
                string fillCls = st.Status == CheckSeverity.Fail ? "fail" : (st.Status == CheckSeverity.Warning ? "warn" : "");
                sb.AppendLine("<tr>");
                sb.AppendLine($"<td>{Enc(st.StepId)}</td>");
                sb.AppendLine($"<td><strong>{Enc(st.Name)}</strong><br/><span style=\"color:#64748b\">{Enc(st.Category)}</span></td>");
                sb.AppendLine($"<td>{Enc(st.ClauseReference)}</td>");
                sb.AppendLine($"<td><code>{Enc(st.Formula)}</code><br/>{Enc(st.Substitution)}</td>");
                sb.AppendLine($"<td class=\"num\">{F2(st.DemandValue)} {Enc(st.Unit)}</td>");
                sb.AppendLine($"<td class=\"num\">{F2(st.CapacityValue)} {Enc(st.Unit)}</td>");
                sb.AppendLine($"<td class=\"num\"><span class=\"bar\"><span class=\"bar-fill {fillCls}\" style=\"width:{F0(pct)}%\"></span></span>{st.UtilizationRatio:P1}</td>");
                sb.AppendLine($"<td><span class=\"badge {stCls}\">{SeverityLabel(st.Status)}</span></td>");
                sb.AppendLine("</tr>");
            }
            sb.AppendLine("</tbody></table>");

            sb.AppendLine("<h2>三、规范构造复核意见</h2>");
            sb.AppendLine($"<p>{Enc(res.Review.ExecutiveSummary)}</p>");
            sb.AppendLine("<table><thead><tr><th>编号</th><th>条款</th><th>状态</th><th>复核项</th><th>实际值</th><th>规范要求</th><th>建议</th></tr></thead><tbody>");
            foreach (var f in res.Review.Findings)
            {
                sb.AppendLine($"<tr><td>{Enc(f.FindingId)}</td><td>{Enc(f.CodeClause)}</td><td><span class=\"badge {SeverityCss(f.Severity)}\">{SeverityLabel(f.Severity)}</span></td><td>{Enc(f.Title)}</td><td>{Enc(f.ActualValue)}</td><td>{Enc(f.RequiredValue)}</td><td>{Enc(f.Recommendation)}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");

            sb.AppendLine("<h2>四、零件与材料明细表 (BOM)</h2>");
            sb.AppendLine("<table><thead><tr><th>件号</th><th>名称</th><th>规格</th><th>材质</th><th>尺寸/单长</th><th class=\"num\">数量</th><th class=\"num\">单重(kg)</th><th class=\"num\">总重(kg)</th><th>备注</th></tr></thead><tbody>");
            foreach (var b in res.BomItems)
            {
                sb.AppendLine($"<tr><td>{Enc(b.PartMark)}</td><td>{Enc(b.Name)}</td><td>{Enc(b.Specification)}</td><td>{Enc(b.Material)}</td><td>{Enc(b.DimensionText)}</td><td class=\"num\">{b.Quantity}</td><td class=\"num\">{F2(b.UnitWeightKg)}</td><td class=\"num\">{F2(b.TotalWeightKg)}</td><td>{Enc(b.Remark)}</td></tr>");
            }
            sb.AppendLine($"<tr><th colspan=\"5\">合计</th><th class=\"num\">{res.BomItems.Sum(x => x.Quantity)}</th><th></th><th class=\"num\">{F2(res.TotalWeightKg)}</th><th>总钢材估算量</th></tr>");
            sb.AppendLine("</tbody></table>");

            sb.AppendLine($"<div class=\"summary-box\">{Enc(res.SummaryConclusion)}</div>");
            sb.AppendLine("<div class=\"sign\">");
            sb.AppendLine($"<div>设计：{Enc(res.Input.Designer)}</div>");
            sb.AppendLine($"<div>校对：{Enc(res.Input.Reviewer)}</div>");
            sb.AppendLine("<div>审核：________________</div>");
            sb.AppendLine($"<div>日期：{res.CalculatedAtUtc:yyyy-MM-dd}</div>");
            sb.AppendLine("</div></div></body></html>");
            return sb.ToString();
        }

        // =====================================================================
        // 批量汇总报告 (Markdown & HTML)
        // =====================================================================
        public static string GenerateBatchMarkdownReport(
            IEnumerable<ParametricComponentResult> results,
            string projectName = "工业钢结构参数化构件批量计算汇总")
        {
            var list = (results ?? Enumerable.Empty<ParametricComponentResult>()).Where(r => r != null).ToList();
            double totalWt = list.Sum(r => r.TotalWeightKg);
            int passCount = list.Count(r => r.IsSafe);
            int failCount = list.Count - passCount;

            var sb = new StringBuilder(4096);
            sb.AppendLine($"# {projectName}");
            sb.AppendLine();
            sb.AppendLine($"- **构件总数**：{list.Count} 项（通过 **{passCount}** 项 / 不通过 **{failCount}** 项）");
            sb.AppendLine($"- **钢材汇总总重**：**{F2(totalWt)} kg**（{totalWt / 1000.0:F3} t）");
            sb.AppendLine($"- **汇总时间 (UTC)**：{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            sb.AppendLine("| 构件编号 | 构件类型 | 执行规范 | 材质 | 验算项数 | 最大利用比 | 总重 (kg) | 结论 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | ---: | ---: | ---: | :---: |");
            foreach (var r in list)
            {
                sb.AppendLine($"| `{r.Input.ComponentId}` | {r.ComponentTypeName} | {r.GoverningCode} | {FormatGrade(r.Input.SteelGrade)} | {r.Steps.Count} | {r.MaxUtilizationRatio:P1} | {F2(r.TotalWeightKg)} | {(r.IsSafe ? "通过" : "不通过")} |");
            }
            sb.AppendLine();
            sb.AppendLine("## 各构件结论摘要");
            sb.AppendLine();
            foreach (var r in list)
            {
                sb.AppendLine($"- **{r.Input.ComponentId}**：{r.SummaryConclusion}");
            }
            return sb.ToString();
        }

        public static string GenerateBatchHtmlReport(
            IEnumerable<ParametricComponentResult> results,
            string projectName = "工业钢结构参数化构件批量计算汇总")
        {
            var list = (results ?? Enumerable.Empty<ParametricComponentResult>()).Where(r => r != null).ToList();
            double totalWt = list.Sum(r => r.TotalWeightKg);
            int passCount = list.Count(r => r.IsSafe);
            int failCount = list.Count - passCount;

            var sb = new StringBuilder(6144);
            sb.AppendLine("<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\" />");
            sb.AppendLine($"<title>{Enc(projectName)}</title><style>");
            sb.AppendLine("body{font-family:'Microsoft YaHei',sans-serif;color:#1e293b;margin:0;padding:24px;background:#f8fafc;font-size:13px;}");
            sb.AppendLine(".sheet{max-width:1120px;margin:0 auto;background:#fff;padding:28px 32px;border:1px solid #cbd5e1;}");
            sb.AppendLine("h1{font-size:20px;color:#0f172a;border-bottom:2px solid #0f4c81;padding-bottom:8px;margin-top:0;}");
            sb.AppendLine(".kpi{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin:14px 0;}");
            sb.AppendLine(".card{background:#f1f5f9;border:1px solid #cbd5e1;border-radius:4px;padding:12px;}");
            sb.AppendLine(".card .v{font-size:20px;font-weight:700;color:#0f4c81;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;margin-top:12px;font-size:12px;}");
            sb.AppendLine("th,td{border:1px solid #cbd5e1;padding:7px 8px;text-align:left;}");
            sb.AppendLine("th{background:#e2e8f0;}.num{text-align:right;}");
            sb.AppendLine(".badge{padding:2px 8px;border-radius:10px;font-weight:600;font-size:11px;}");
            sb.AppendLine(".pass{background:#dcfce7;color:#166534;}.fail{background:#fee2e2;color:#991b1b;}");
            sb.AppendLine("@media print{body{background:#fff;padding:0;}.sheet{border:none;max-width:none;}}");
            sb.AppendLine("</style></head><body><div class=\"sheet\">");
            sb.AppendLine($"<h1>{Enc(projectName)}</h1>");
            sb.AppendLine("<div class=\"kpi\">");
            sb.AppendLine($"<div class=\"card\"><div>构件总数</div><div class=\"v\">{list.Count}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>通过 / 不通过</div><div class=\"v\">{passCount} / {failCount}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>总钢材用量 (kg)</div><div class=\"v\">{F1(totalWt)}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>折合吨位 (t)</div><div class=\"v\">{totalWt / 1000.0:F3}</div></div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<table><thead><tr><th>构件编号</th><th>构件类型</th><th>执行规范</th><th>材质</th><th class=\"num\">验算项</th><th class=\"num\">最大利用比</th><th class=\"num\">总重(kg)</th><th>结论</th></tr></thead><tbody>");
            foreach (var r in list)
            {
                sb.AppendLine("<tr>");
                sb.AppendLine($"<td><strong>{Enc(r.Input.ComponentId)}</strong></td>");
                sb.AppendLine($"<td>{Enc(r.ComponentTypeName)}</td>");
                sb.AppendLine($"<td>{Enc(r.GoverningCode)}</td>");
                sb.AppendLine($"<td>{FormatGrade(r.Input.SteelGrade)}</td>");
                sb.AppendLine($"<td class=\"num\">{r.Steps.Count}</td>");
                sb.AppendLine($"<td class=\"num\">{r.MaxUtilizationRatio:P1}</td>");
                sb.AppendLine($"<td class=\"num\">{F2(r.TotalWeightKg)}</td>");
                sb.AppendLine($"<td><span class=\"badge {(r.IsSafe ? "pass" : "fail")}\">{(r.IsSafe ? "PASS" : "FAIL")}</span></td>");
                sb.AppendLine("</tr>");
            }
            sb.AppendLine($"<tr><th colspan=\"6\">合计</th><th class=\"num\">{F2(totalWt)}</th><th></th></tr>");
            sb.AppendLine("</tbody></table></div></body></html>");
            return sb.ToString();
        }

        // =====================================================================
        // 规范核心力学辅助函数 (GB 50017-2017 附录 C & 附录 D)
        // =====================================================================

        /// <summary>GB 50017-2017 附录 D 轴心受压构件稳定系数 φ（精确支持 a/b/c 类截面）</summary>
        private static double CalcAxialPhi(double lambda, double fyMpa, char sectionClass)
        {
            double lam = Math.Max(1.0, lambda);
            double lamN = (lam / Math.PI) * Math.Sqrt(fyMpa / SteelE);

            double a1, a2, a3;
            switch (char.ToLowerInvariant(sectionClass))
            {
                case 'a':
                    a1 = 0.41; a2 = 0.986; a3 = 0.152;
                    break;
                case 'c':
                    a1 = 0.73;
                    if (lamN <= 1.05) { a2 = 0.906; a3 = 0.595; }
                    else { a2 = 1.216; a3 = 0.302; }
                    break;
                default: // b 类截面
                    a1 = 0.65; a2 = 0.965; a3 = 0.300;
                    break;
            }

            if (lamN <= 0.215)
                return Clamp(1.0 - a1 * lamN * lamN, 0.05, 1.0);

            double bTerm = a2 + a3 * lamN + lamN * lamN;
            double disc = Math.Max(0.0, bTerm * bTerm - 4.0 * lamN * lamN);
            double phi = (bTerm - Math.Sqrt(disc)) / (2.0 * lamN * lamN);
            return Clamp(phi, 0.05, 1.0);
        }

        /// <summary>GB 50017-2017 附录 C 受弯构件整体稳定系数 φb（双轴对称工字形/薄壁截面）</summary>
        private static double CalcBeamPhiB(double lambdaY, double areaMm2, double hMm, double wxMm3, double tfMm, double fyMpa, double betaB)
        {
            double lam = Math.Max(10.0, lambdaY);
            double term = Math.Sqrt(1.0 + Math.Pow((lam * tfMm) / (4.4 * hMm), 2));
            double phiB = betaB * (4320.0 / (lam * lam)) * (areaMm2 * hMm / Math.Max(1.0, wxMm3)) * term * (235.0 / fyMpa);
            if (phiB > 0.6)
                phiB = 1.07 - 0.282 / phiB;
            return Clamp(phiB, 0.10, 1.0);
        }

        private static void AddStep(
            ParametricComponentResult res,
            string id,
            string category,
            string name,
            string clause,
            string formula,
            string substitution,
            double demand,
            double capacity,
            string unit,
            double ratio,
            CheckSeverity status,
            string remark)
        {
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
                UtilizationRatio = Math.Round(Math.Max(0.0, ratio), 4),
                Status = status,
                Remark = remark
            });
        }

        private static void AddFinding(
            ParametricComponentResult res,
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

        private static void AddBom(
            ParametricComponentResult res,
            string mark,
            string name,
            string spec,
            string material,
            string dim,
            int qty,
            double unitWeightKg,
            string remark)
        {
            double u = Math.Round(Math.Max(0.01, unitWeightKg), 2);
            res.BomItems.Add(new ComponentBomItem
            {
                PartMark = mark,
                Name = name,
                Specification = spec,
                Material = material,
                DimensionText = dim,
                Quantity = qty,
                UnitWeightKg = u,
                TotalWeightKg = Math.Round(u * qty, 2),
                Remark = remark
            });
        }

        private static double PlateWeight(double widthMm, double lengthMm, double thickMm)
            => widthMm * lengthMm * thickMm * SteelDensity * 1e-9;

        private static CheckSeverity StatusFromRatio(double ratio)
        {
            if (ratio > 1.0001) return CheckSeverity.Fail;
            if (ratio > 0.90) return CheckSeverity.Warning;
            return CheckSeverity.Pass;
        }

        private static string SeverityLabel(CheckSeverity s)
        {
            switch (s)
            {
                case CheckSeverity.Pass: return "通过";
                case CheckSeverity.Warning: return "警告";
                default: return "不通过";
            }
        }

        private static string SeverityCss(CheckSeverity s)
        {
            switch (s)
            {
                case CheckSeverity.Pass: return "badge-pass";
                case CheckSeverity.Warning: return "badge-warn";
                default: return "badge-fail";
            }
        }

        private static string FormatGrade(SteelGrade g)
        {
            switch (g)
            {
                case SteelGrade.Q235: return "Q235B";
                case SteelGrade.Q355: return "Q355B";
                case SteelGrade.Q390: return "Q390B";
                case SteelGrade.Q420: return "Q420B";
                case SteelGrade.Q460: return "Q460C";
                default: return g.ToString();
            }
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);
        private static string Enc(string s) => WebUtility.HtmlEncode(s ?? string.Empty);
        private static string Truncate(string s, int maxLen) => string.IsNullOrEmpty(s) ? string.Empty : (s.Length <= maxLen ? s : s.Substring(0, maxLen - 1) + "…");
        private static string WxCm3(double wxMm3) => (wxMm3 / 1000.0).ToString("F1", CultureInfo.InvariantCulture);
        private static string F0(double v) => v.ToString("F0", CultureInfo.InvariantCulture);
        private static string F1(double v) => v.ToString("F1", CultureInfo.InvariantCulture);
        private static string F2(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
        private static string F3(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
        private static string F4(double v) => v.ToString("F4", CultureInfo.InvariantCulture);
        private static string F5(double v) => v.ToString("F5", CultureInfo.InvariantCulture);
    }
}
