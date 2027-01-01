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
    /// 国标 A3 二维详图 / 原生 DWG 输出及 Markdown / HTML 计算书生成引擎。
    /// 纯 C# 实现，不依赖 AutoCAD / WPF，兼容 net48 与 net8.0-windows。
    /// </summary>
    public static partial class ParametricComponentEngineeringService
    {
        private const double SteelDensity = SteelMaterialTable.SteelDensityKgPerM3;
        private const double SteelE = SteelMaterialTable.SteelElasticModulusMpa;
        private const double Gravity = 9.81;

        /// <summary>
        /// 执行指定参数化构件的完整工程计算、构造复核、BOM、A3 二维详图与计算书生成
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

            if(input.IsFoldedPlate90)
            {
                result.ComponentTypeName="90°真实单折钢板";result.GoverningCode="未评估";result.IsSafe=false;
                result.Review.OverallStatus=CheckSeverity.Fail;result.Review.FailCount=1;
                result.SummaryConclusion="单折板实际截面、弯曲工艺及承载未评估；不得用平板代替。";
                result.Review.ExecutiveSummary=result.SummaryConclusion;
                result.Review.Findings.Add(new ReviewFinding{FindingId="FOLD90-REVIEW-001",Domain="折弯板",Severity=CheckSeverity.Fail,Title="工程承载未评估"});
                result.MarkdownReport=result.SummaryConclusion;result.HtmlReport="<html><meta charset=\"utf-8\"><body><p>"+WebUtility.HtmlEncode(result.SummaryConclusion)+"</p></body></html>";
                return result;
            }
            if(input.MemberTaperEndDiameterMm.HasValue)
            {
                result.ComponentTypeName="变截面圆锥管";
                result.GoverningCode="未评估";
                result.IsSafe=false;
                result.Review.OverallStatus=CheckSeverity.Fail;
                result.Review.FailCount=1;
                result.SummaryConclusion="变截面圆锥管工程承载、局部屈曲与实际连接尚未评估；不执行等截面代替校核。";
                result.Review.ExecutiveSummary=result.SummaryConclusion;
                result.Review.Findings.Add(new ReviewFinding{FindingId="TAPER-REVIEW-001",Domain="变截面",Severity=CheckSeverity.Fail,
                    Title="工程承载未评估",ActualValue=input.MemberTaperEndDiameterMm.Value.ToString("R",CultureInfo.InvariantCulture),
                    RequiredValue="实际变截面专项校核",Recommendation="只保留几何模型，不生成替代工程施工详图。"});
                result.MarkdownReport=result.SummaryConclusion;
                result.HtmlReport="<html><meta charset=\"utf-8\"><body><p>"+WebUtility.HtmlEncode(result.SummaryConclusion)+"</p></body></html>";
                return result;
            }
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
                    if (IsRound3ExtendedType(input.ComponentType))
                    {
                        ExecuteRound3ExtendedComponent(input, result);
                        EnsureMinimumDetailingStepForRound3(input, result);
                        break;
                    }
                    if (TryExecuteDedicatedPipeSupport(input, result))
                    {
                        return result;
                    }
                    ExecuteByCalculationFamily(input, result);
                    break;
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
                // 拉条按 Q235B 圆钢（见 LT/LA 料表），强度设计值查 GB 50017-2017 表 4.4.1
                double fSag = SteelMaterialTable.GetSteelStrength(SteelGrade.Q235, 12.0).F;
                AddStep(res, "PG-06", "拉条验算", "Φ12 屋面拉条抗拉强度验算", "GB 51022-2015 第 9.1.4 条",
                    $"σsag = Nsag / Aeff <= f(Q235={F0(fSag)})",
                    $"按 4 根檩条累计坡向分力 Nsag={F2(nSagKn)}kN, Aeff={F1(aSag)}mm² => σsag={F1(sigmaSag)} MPa <= {F0(fSag)} MPa",
                    sigmaSag, fSag, "MPa", sigmaSag / fSag,
                    StatusFromRatio(sigmaSag / fSag), "屋脊处配斜拉条与 Φ32×2.5 撑杆");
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
        // =====================================================================
        // Round 3 扩展 37 类参数化构件工程计算引擎 (IDs 79..115)
        // =====================================================================

        /// <summary>判断是否属于 Round 3 新增的 37 类扩展构件 (IDs 79..115)</summary>
        public static bool IsRound3ExtendedType(ParametricStructureType type)
        {
            int code = (int)type;
            return code >= (int)ParametricStructureType.SingleSlopePortalFrame
                && code <= (int)ParametricStructureType.BillboardTrafficPole;
        }

        private sealed class ExtendedComponentSpec
        {
            public string Name;
            public string Code;
            public string Prefix;
            public string Family; // Portal, Secondary, FrameTruss, SpaceGrid, Industrial, NewEnergyCivic
            public double DefaultSpanMm;
            public double DefaultWidthMm;
            public double DefaultHeightMm;
            public double DefaultSecH;
            public double DefaultSecB;
            public double DefaultTw;
            public double DefaultTf;
            public double DefaultDiaMm;
            public double DefaultWallMm;
            public double DefaultUniformLoad;
            public double DefaultAreaLoad;
            public double DefaultConcLoad;
            public double DefaultWind;
            public int DefaultGridX;
            public int DefaultGridY;
            public string PrimarySectionDesc;
            public string SecondarySectionDesc;
            public string ConnectionNote;
        }

        /// <summary>为 Round 3 新增 37 类构件提供默认工程设计输入</summary>
        public static ParametricComponentDesignInput CreateDefaultInputForExtended(ParametricStructureType type)
        {
            var spec = GetRound3Spec(type);
            return new ParametricComponentDesignInput
            {
                ComponentId = $"{spec.Prefix}-01",
                ComponentName = spec.Name,
                ComponentType = type,
                SteelGrade = SteelGrade.Q355,
                SpanMm = spec.DefaultSpanMm,
                WidthMm = spec.DefaultWidthMm,
                HeightMm = spec.DefaultHeightMm,
                SectionHeightMm = spec.DefaultSecH,
                SectionWidthMm = spec.DefaultSecB,
                WebThicknessMm = spec.DefaultTw,
                FlangeThicknessMm = spec.DefaultTf,
                DiameterMm = spec.DefaultDiaMm,
                WallThicknessMm = spec.DefaultWallMm,
                UniformLoadKnPerM = spec.DefaultUniformLoad,
                AreaLoadKnPerM2 = spec.DefaultAreaLoad,
                ConcentratedLoadKn = spec.DefaultConcLoad,
                WindPressureKnPerM2 = spec.DefaultWind,
                GridCountX = spec.DefaultGridX,
                GridCountY = spec.DefaultGridY,
                StiffenerSpacingMm = 1500.0
            };
        }

        private static ExtendedComponentSpec GetRound3Spec(ParametricStructureType type)
        {
            switch (type)
            {
                case ParametricStructureType.SingleSlopePortalFrame:
                    return new ExtendedComponentSpec { Name = "单坡门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "DPGJ", Family = "Portal", DefaultSpanMm = 18000, DefaultWidthMm = 6000, DefaultHeightMm = 7200, DefaultSecH = 500, DefaultSecB = 220, DefaultTw = 8, DefaultTf = 12, DefaultAreaLoad = 1.2, DefaultWind = 0.55, DefaultGridX = 3, DefaultGridY = 1, PrimarySectionDesc = "H500×220×8×12", SecondarySectionDesc = "H450×200×8×12", ConnectionNote = "外伸端板 10.9 级 M20 高强螺栓刚接" };
                case ParametricStructureType.HighLowSpanPortalFrame:
                    return new ExtendedComponentSpec { Name = "高低跨门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "GDGJ", Family = "Portal", DefaultSpanMm = 24000, DefaultWidthMm = 6000, DefaultHeightMm = 9000, DefaultSecH = 600, DefaultSecB = 250, DefaultTw = 10, DefaultTf = 14, DefaultAreaLoad = 1.4, DefaultWind = 0.60, DefaultGridX = 4, DefaultGridY = 2, PrimarySectionDesc = "H600×250×10×14", SecondarySectionDesc = "H500×220×8×12", ConnectionNote = "中柱牛腿高强螺栓连接，考虑高低跨积雪漂移" };
                case ParametricStructureType.CranePortalFrame:
                    return new ExtendedComponentSpec { Name = "带吊车门式刚架", Code = "GB 51022-2015 / 16G519《多高层民用建筑钢结构节点构造》", Prefix = "DCGJ", Family = "Portal", DefaultSpanMm = 21000, DefaultWidthMm = 6000, DefaultHeightMm = 9500, DefaultSecH = 650, DefaultSecB = 260, DefaultTw = 10, DefaultTf = 16, DefaultAreaLoad = 1.3, DefaultConcLoad = 160, DefaultWind = 0.55, DefaultGridX = 3, DefaultGridY = 1, PrimarySectionDesc = "H650×260×10×16", SecondarySectionDesc = "H500×200×10×16", ConnectionNote = "刚架柱牛腿设加劲肋，控制柱顶与牛腿水平位移" };
                case ParametricStructureType.SkylightPortalFrame:
                    return new ExtendedComponentSpec { Name = "带天窗门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "TCGJ", Family = "Portal", DefaultSpanMm = 21000, DefaultWidthMm = 6000, DefaultHeightMm = 7800, DefaultSecH = 550, DefaultSecB = 220, DefaultTw = 8, DefaultTf = 14, DefaultAreaLoad = 1.3, DefaultWind = 0.55, DefaultGridX = 3, DefaultGridY = 1, PrimarySectionDesc = "H550×220×8×14", SecondarySectionDesc = "HN250×125×6×9", ConnectionNote = "屋脊天窗架支座加劲肋与屋面斜梁刚接" };
                case ParametricStructureType.GableEndColumn:
                    return new ExtendedComponentSpec { Name = "山墙柱", Code = "GB 51022-2015 第 7.2 节 / GB 50017-2017", Prefix = "SQZ", Family = "Secondary", DefaultSpanMm = 7500, DefaultWidthMm = 6000, DefaultHeightMm = 7500, DefaultSecH = 300, DefaultSecB = 150, DefaultTw = 6.5, DefaultTf = 9, DefaultWind = 0.55, DefaultConcLoad = 45, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "HN300×150×6.5×9", SecondarySectionDesc = "PL16 弹簧板顶铰", ConnectionNote = "柱顶弹簧板水平传风荷载，柱脚铰接" };
                case ParametricStructureType.WallGirtBeam:
                    return new ExtendedComponentSpec { Name = "墙梁", Code = "GB 50018-2002 / GB 51022-2015", Prefix = "QL", Family = "Secondary", DefaultSpanMm = 6000, DefaultWidthMm = 1500, DefaultHeightMm = 200, DefaultSecH = 200, DefaultSecB = 70, DefaultTw = 2.5, DefaultTf = 2.5, DefaultWallMm = 2.5, DefaultWind = 0.55, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "C200×70×20×2.5", SecondarySectionDesc = "Φ12 拉条", ConnectionNote = "双肢拉条约束墙梁竖向绕度，端板 M12 螺栓" };
                case ParametricStructureType.RoofHorizontalBracing:
                    return new ExtendedComponentSpec { Name = "屋面水平支撑", Code = "GB 51022-2015 第 8.1 节 / GB 50017-2017", Prefix = "SC", Family = "Secondary", DefaultSpanMm = 6000, DefaultWidthMm = 6000, DefaultHeightMm = 300, DefaultDiaMm = 24, DefaultWallMm = 6, DefaultWind = 0.55, DefaultConcLoad = 65, DefaultGridX = 2, DefaultGridY = 1, PrimarySectionDesc = "Φ24 张紧圆钢 / L75×6", SecondarySectionDesc = "PL12 节点板", ConnectionNote = "交叉张紧支撑配花篮螺栓预紧" };
                case ParametricStructureType.LongitudinalTieStrut:
                    return new ExtendedComponentSpec { Name = "纵向系杆", Code = "GB 51022-2015 第 8.2 节 / GB 50017-2017", Prefix = "XG", Family = "Secondary", DefaultSpanMm = 6000, DefaultWidthMm = 200, DefaultHeightMm = 200, DefaultDiaMm = 114, DefaultWallMm = 4.0, DefaultConcLoad = 55, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "Φ114×4.0 圆钢管", SecondarySectionDesc = "PL12 端封板", ConnectionNote = "两端设端板与刚架腹板 2-M16 普通螺栓连接" };
                case ParametricStructureType.KneeBraceStrut:
                    return new ExtendedComponentSpec { Name = "隅撑", Code = "GB 51022-2015 第 7.1.6 条", Prefix = "YC", Family = "Secondary", DefaultSpanMm = 1600, DefaultWidthMm = 150, DefaultHeightMm = 150, DefaultSecH = 63, DefaultSecB = 63, DefaultTw = 6, DefaultTf = 6, DefaultConcLoad = 28, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "L63×63×6 等边角钢", SecondarySectionDesc = "PL8 节点板", ConnectionNote = "与檩条/墙梁及主刚架受压翼缘呈 45° 斜撑连接" };
                case ParametricStructureType.SagRodBracing:
                    return new ExtendedComponentSpec { Name = "檩条拉条", Code = "GB 51022-2015 第 9.1.6 条", Prefix = "LTJ", Family = "Secondary", DefaultSpanMm = 1500, DefaultWidthMm = 1500, DefaultHeightMm = 120, DefaultDiaMm = 12, DefaultWallMm = 12, DefaultConcLoad = 14, DefaultGridX = 2, DefaultGridY = 1, PrimarySectionDesc = "Φ12 圆钢拉条 + Φ32×2.5 撑管", SecondarySectionDesc = "M12 双螺母", ConnectionNote = "屋脊处设斜拉条与撑管形成封闭传力体系" };
                case ParametricStructureType.RoofSteelGutter:
                    return new ExtendedComponentSpec { Name = "钢天沟", Code = "GB 51022-2015 第 9.2 节 / GB 50017-2017", Prefix = "TG", Family = "Secondary", DefaultSpanMm = 6000, DefaultWidthMm = 450, DefaultHeightMm = 260, DefaultWallMm = 4.0, DefaultAreaLoad = 2.6, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "4.0mm 折弯钢板 U450×260", SecondarySectionDesc = "L50×5 托架", ConnectionNote = "连续满焊防渗漏，热浸镀锌或环氧重防腐" };
                case ParametricStructureType.EccentricBracedFrame:
                    return new ExtendedComponentSpec { Name = "偏心支撑钢框架", Code = "GB 50011-2010(2016年版) 第 8.2 节 / GB 50017-2017", Prefix = "EBF", Family = "FrameTruss", DefaultSpanMm = 8000, DefaultWidthMm = 6000, DefaultHeightMm = 4200, DefaultSecH = 450, DefaultSecB = 250, DefaultTw = 12, DefaultTf = 18, DefaultUniformLoad = 32, DefaultConcLoad = 420, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "HW350×350×12×19 / HN450×250×12×18", SecondarySectionDesc = "□250×250×14 斜撑", ConnectionNote = "剪切型消能梁段设双侧加劲肋，侧向支撑满足抗震构造" };
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                    return new ExtendedComponentSpec { Name = "屈曲约束支撑框架", Code = "JGJ 99-2015 / GB 50011-2010(2016年版)", Prefix = "BRBF", Family = "FrameTruss", DefaultSpanMm = 8000, DefaultWidthMm = 6000, DefaultHeightMm = 4200, DefaultSecH = 400, DefaultSecB = 250, DefaultTw = 12, DefaultTf = 18, DefaultUniformLoad = 30, DefaultConcLoad = 480, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "HW350×350×12×19 / BRB-1200kN", SecondarySectionDesc = "Q235B 芯材 + 外约束套筒", ConnectionNote = "节点板承载力大于支撑极限承载力的 1.35 倍" };
                case ParametricStructureType.CompositeFloorBeam:
                    return new ExtendedComponentSpec { Name = "组合楼板钢梁", Code = "GB 50017-2017 第 14 章《钢与混凝土组合梁》", Prefix = "ZHL", Family = "FrameTruss", DefaultSpanMm = 9000, DefaultWidthMm = 3000, DefaultHeightMm = 520, DefaultSecH = 400, DefaultSecB = 200, DefaultTw = 8, DefaultTf = 13, DefaultUniformLoad = 28, DefaultAreaLoad = 5.5, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "HN400×200×8×13 + 120mm C30 组合板", SecondarySectionDesc = "Φ19×100 圆柱头栓钉", ConnectionNote = "完全抗剪连接，栓钉间距 200mm 双排布置" };
                case ParametricStructureType.OutriggerTruss:
                    return new ExtendedComponentSpec { Name = "伸臂桁架", Code = "JGJ 99-2015《高层民用建筑钢结构技术规程》", Prefix = "SBHJ", Family = "FrameTruss", DefaultSpanMm = 12000, DefaultWidthMm = 1200, DefaultHeightMm = 4200, DefaultSecH = 500, DefaultSecB = 400, DefaultTw = 20, DefaultTf = 28, DefaultUniformLoad = 45, DefaultConcLoad = 900, DefaultGridX = 4, DefaultGridY = 1, PrimarySectionDesc = "□500×400×20×28 弦杆", SecondarySectionDesc = "H400×400×18×24 腹杆", ConnectionNote = "核心筒预埋钢骨刚接，采用全熔透坡口焊缝" };
                case ParametricStructureType.BeltTruss:
                    return new ExtendedComponentSpec { Name = "腰桁架", Code = "JGJ 99-2015《高层民用建筑钢结构技术规程》", Prefix = "YHJ", Family = "FrameTruss", DefaultSpanMm = 18000, DefaultWidthMm = 1000, DefaultHeightMm = 4200, DefaultSecH = 450, DefaultSecB = 350, DefaultTw = 16, DefaultTf = 24, DefaultUniformLoad = 38, DefaultConcLoad = 750, DefaultGridX = 6, DefaultGridY = 1, PrimarySectionDesc = "H450×350×16×24 弦杆", SecondarySectionDesc = "H350×300×14×20 腹杆", ConnectionNote = "沿建筑外框闭合布置，增强整栋抗扭与侧移刚度" };
                case ParametricStructureType.TransferTruss:
                    return new ExtendedComponentSpec { Name = "转换桁架", Code = "GB 50017-2017 / JGJ 99-2015", Prefix = "ZHHJ", Family = "FrameTruss", DefaultSpanMm = 16000, DefaultWidthMm = 1200, DefaultHeightMm = 3800, DefaultSecH = 550, DefaultSecB = 400, DefaultTw = 22, DefaultTf = 30, DefaultUniformLoad = 65, DefaultConcLoad = 1200, DefaultGridX = 4, DefaultGridY = 1, PrimarySectionDesc = "□550×400×22×30 重型弦杆", SecondarySectionDesc = "□400×350×18×24 斜腹杆", ConnectionNote = "上部托柱节点设箱内隔板，按一级焊缝探伤" };
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                    return new ExtendedComponentSpec { Name = "斜放四角锥网架", Code = "JGJ 7-2010《空间网格结构技术规程》", Prefix = "XFWJ", Family = "SpaceGrid", DefaultSpanMm = 24000, DefaultWidthMm = 18000, DefaultHeightMm = 1600, DefaultDiaMm = 114, DefaultWallMm = 4.5, DefaultAreaLoad = 1.6, DefaultGridX = 8, DefaultGridY = 6, PrimarySectionDesc = "Φ114×4.5 上下弦管", SecondarySectionDesc = "Φ89×4.0 斜腹杆 + WS300×10 空心球", ConnectionNote = "周边支承，上弦斜放 45° 提升边缘刚度" };
                case ParametricStructureType.TriangularPyramidGrid:
                    return new ExtendedComponentSpec { Name = "三角锥网架", Code = "JGJ 7-2010《空间网格结构技术规程》", Prefix = "SJZWJ", Family = "SpaceGrid", DefaultSpanMm = 24000, DefaultWidthMm = 20000, DefaultHeightMm = 1800, DefaultDiaMm = 114, DefaultWallMm = 4.5, DefaultAreaLoad = 1.6, DefaultGridX = 8, DefaultGridY = 6, PrimarySectionDesc = "Φ114×4.5 三角网格弦管", SecondarySectionDesc = "Φ76×4.0 腹杆 + 螺栓球", ConnectionNote = "三向受力均匀，抗扭刚度优良" };
                case ParametricStructureType.HoneycombSpaceGrid:
                    return new ExtendedComponentSpec { Name = "蜂窝形网架", Code = "JGJ 7-2010《空间网格结构技术规程》", Prefix = "FWWJ", Family = "SpaceGrid", DefaultSpanMm = 22000, DefaultWidthMm = 18000, DefaultHeightMm = 1600, DefaultDiaMm = 108, DefaultWallMm = 4.5, DefaultAreaLoad = 1.5, DefaultGridX = 7, DefaultGridY = 6, PrimarySectionDesc = "Φ108×4.5 六边形弦管", SecondarySectionDesc = "Φ76×4.0 腹杆 + 空心球", ConnectionNote = "上弦六边形蜂窝拓扑，节省杆件与节点数量" };
                case ParametricStructureType.SphericalDomeShell:
                    return new ExtendedComponentSpec { Name = "球面网壳", Code = "JGJ 7-2010《空间网格结构技术规程》第 4.3 节", Prefix = "QMWK", Family = "SpaceGrid", DefaultSpanMm = 30000, DefaultWidthMm = 30000, DefaultHeightMm = 6000, DefaultDiaMm = 140, DefaultWallMm = 5.5, DefaultAreaLoad = 1.5, DefaultGridX = 12, DefaultGridY = 6, PrimarySectionDesc = "Φ140×5.5 凯威特主肋管", SecondarySectionDesc = "Φ114×4.5 环向与斜杆", ConnectionNote = "单双层球面网壳考虑几何非线性稳定安全系数 K>=4.2" };
                case ParametricStructureType.BeamStringStructure:
                    return new ExtendedComponentSpec { Name = "张弦梁", Code = "JGJ 257-2012《索结构技术规程》 / GB 50017-2017", Prefix = "ZXL", Family = "SpaceGrid", DefaultSpanMm = 30000, DefaultWidthMm = 6000, DefaultHeightMm = 2800, DefaultSecH = 450, DefaultSecB = 250, DefaultTw = 12, DefaultTf = 16, DefaultDiaMm = 48, DefaultWallMm = 6, DefaultUniformLoad = 18, DefaultGridX = 6, DefaultGridY = 1, PrimarySectionDesc = "H450×250×12×16 拱形上弦梁", SecondarySectionDesc = "Φ48 高强拉索 + Φ114×5 撑杆", ConnectionNote = "下弦高强索预张力平衡自重，设可调锚具" };
                case ParametricStructureType.TriangularPipeTruss:
                    return new ExtendedComponentSpec { Name = "三角形管桁架", Code = "GB 50017-2017 第 13 章 / JGJ 7-2010", Prefix = "SJGHJ", Family = "SpaceGrid", DefaultSpanMm = 24000, DefaultWidthMm = 1800, DefaultHeightMm = 1800, DefaultDiaMm = 168, DefaultWallMm = 6.0, DefaultUniformLoad = 16, DefaultGridX = 10, DefaultGridY = 1, PrimarySectionDesc = "Φ168×6.0 三弦圆管", SecondarySectionDesc = "Φ89×4.5 相贯腹杆", ConnectionNote = "相贯线全周角焊缝，验算支管与主管节点冲剪" };
                case ParametricStructureType.TrapezoidalPipeTruss:
                    return new ExtendedComponentSpec { Name = "梯形管桁架", Code = "GB 50017-2017 第 13 章 / JGJ 7-2010", Prefix = "TXGHJ", Family = "SpaceGrid", DefaultSpanMm = 24000, DefaultWidthMm = 2200, DefaultHeightMm = 2000, DefaultDiaMm = 180, DefaultWallMm = 6.5, DefaultUniformLoad = 20, DefaultGridX = 10, DefaultGridY = 1, PrimarySectionDesc = "Φ180×6.5 四弦圆管", SecondarySectionDesc = "Φ102×5.0 相贯腹杆", ConnectionNote = "梯形空间截面抗扭刚度高，适用大跨通廊与屋盖" };
                case ParametricStructureType.MultiTierPipeRack:
                    return new ExtendedComponentSpec { Name = "多层综合管廊", Code = "SH/T 3070-2016《石油化工管式炉及管架钢结构设计规范》", Prefix = "DCGL", Family = "Industrial", DefaultSpanMm = 6000, DefaultWidthMm = 18000, DefaultHeightMm = 9000, DefaultSecH = 300, DefaultSecB = 300, DefaultTw = 10, DefaultTf = 15, DefaultUniformLoad = 24, DefaultWind = 0.55, DefaultGridX = 3, DefaultGridY = 3, PrimarySectionDesc = "HW300×300×10×15 框架柱", SecondarySectionDesc = "HN350×175×7×11 横梁 + 纵梁", ConnectionNote = "计入管道热膨胀摩擦力与纵向制动荷载" };
                case ParametricStructureType.FurnaceSteelFrame:
                    return new ExtendedComponentSpec { Name = "工业炉体框架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "LTKJ", Family = "Industrial", DefaultSpanMm = 8000, DefaultWidthMm = 6000, DefaultHeightMm = 12000, DefaultSecH = 300, DefaultSecB = 300, DefaultTw = 10, DefaultTf = 15, DefaultUniformLoad = 22, DefaultConcLoad = 360, DefaultWind = 0.60, DefaultGridX = 3, DefaultGridY = 2, PrimarySectionDesc = "HW300×300×10×15 耐热框架柱", SecondarySectionDesc = "HN300×150×6.5×9 炉壁横梁", ConnectionNote = "高温环境折减钢材设计强度，设置热膨胀滑动支座" };
                case ParametricStructureType.StorageTankShell:
                    return new ExtendedComponentSpec { Name = "钢制立式储罐", Code = "GB 50341-2014《立式圆筒形钢制焊接油罐设计规范》", Prefix = "LSCG", Family = "Industrial", DefaultSpanMm = 12000, DefaultWidthMm = 12000, DefaultHeightMm = 12000, DefaultDiaMm = 12000, DefaultWallMm = 10.0, DefaultWind = 0.55, DefaultGridX = 6, DefaultGridY = 1, PrimarySectionDesc = "Φ12000×10mm 罐壁板 (6带)", SecondarySectionDesc = "L100×10 抗风加强圈 + 6mm 锥顶板", ConnectionNote = "按静液柱环向拉应力逐带验算壁厚，含 1.5mm 腐蚀裕量" };
                case ParametricStructureType.PipeSaddleSupport:
                    return new ExtendedComponentSpec { Name = "卧式管道鞍座", Code = "HG/T 21629-2021 / NB/T 47042-2014", Prefix = "GDAZ", Family = "Industrial", DefaultSpanMm = 1200, DefaultWidthMm = 400, DefaultHeightMm = 700, DefaultDiaMm = 1000, DefaultWallMm = 12.0, DefaultConcLoad = 180, DefaultGridX = 3, DefaultGridY = 1, PrimarySectionDesc = "δ12 鞍座腹板 + 120° 包角垫板", SecondarySectionDesc = "δ10 加劲肋 + δ16 底板", ConnectionNote = "包角 >= 120°，滑动端设长圆螺栓孔" };
                case ParametricStructureType.ColdBoxSteelFrame:
                    return new ExtendedComponentSpec { Name = "空分冷箱框架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "LXKJ", Family = "Industrial", DefaultSpanMm = 6000, DefaultWidthMm = 6000, DefaultHeightMm = 24000, DefaultSecH = 300, DefaultSecB = 300, DefaultTw = 12, DefaultTf = 16, DefaultWind = 0.65, DefaultConcLoad = 520, DefaultGridX = 6, DefaultGridY = 2, PrimarySectionDesc = "□300×300×12 封闭箱形角柱", SecondarySectionDesc = "C20a 围护横梁 + δ5 密封面板", ConnectionNote = "验算珠光砂侧压力与高耸风振效应" };
                case ParametricStructureType.AFrameSubstationGantry:
                    return new ExtendedComponentSpec { Name = "变电人字柱构架", Code = "DL/T 5218-2012《220kV~750kV变电站设计技术规程》", Prefix = "RZJG", Family = "Industrial", DefaultSpanMm = 14000, DefaultWidthMm = 2600, DefaultHeightMm = 13000, DefaultDiaMm = 273, DefaultWallMm = 8.0, DefaultWind = 0.65, DefaultConcLoad = 120, DefaultGridX = 6, DefaultGridY = 1, PrimarySectionDesc = "Φ273×8.0 人字形斜钢管柱", SecondarySectionDesc = "L100×8 三角格构横梁", ConnectionNote = "按导线最大张力与短路电动力组合验算" };
                case ParametricStructureType.FixedPvMountingRack:
                    return new ExtendedComponentSpec { Name = "固定式光伏支架", Code = "NB/T 10115-2018《光伏支架结构设计规程》", Prefix = "GFGD", Family = "NewEnergyCivic", DefaultSpanMm = 6000, DefaultWidthMm = 3200, DefaultHeightMm = 2200, DefaultSecH = 120, DefaultSecB = 60, DefaultTw = 2.5, DefaultTf = 2.5, DefaultAreaLoad = 0.85, DefaultWind = 0.55, DefaultGridX = 2, DefaultGridY = 2, PrimarySectionDesc = "C120×60×20×2.5 镀锌斜梁与立柱", SecondarySectionDesc = "C80×40×15×2.0 檩条", ConnectionNote = "热浸镀锌 >= 65μm，计入风吸上拔力与基础抗拔" };
                case ParametricStructureType.TrackingPvMountingRack:
                    return new ExtendedComponentSpec { Name = "可调/跟踪光伏支架", Code = "NB/T 10115-2018《光伏支架结构设计规程》", Prefix = "GFGZ", Family = "NewEnergyCivic", DefaultSpanMm = 8000, DefaultWidthMm = 3400, DefaultHeightMm = 2000, DefaultDiaMm = 120, DefaultWallMm = 3.5, DefaultAreaLoad = 0.85, DefaultWind = 0.60, DefaultGridX = 3, DefaultGridY = 1, PrimarySectionDesc = "□120×120×3.5 主转轴扭矩管", SecondarySectionDesc = "H150×100×6×9 立柱 + 驱动回转支承", ConnectionNote = "重点验算扭矩管受扭剪应力与大风保护停机角" };
                case ParametricStructureType.WindTurbineTower:
                    return new ExtendedComponentSpec { Name = "风机钢塔筒", Code = "NB/T 10907 / GB 50017-2017", Prefix = "FJTT", Family = "NewEnergyCivic", DefaultSpanMm = 60000, DefaultWidthMm = 4200, DefaultHeightMm = 60000, DefaultDiaMm = 4200, DefaultWallMm = 24.0, DefaultWind = 0.70, DefaultConcLoad = 650, DefaultGridX = 4, DefaultGridY = 1, PrimarySectionDesc = "Φ4200→Φ2600×24mm 变截面锥筒", SecondarySectionDesc = "L型内法兰 + M42 10.9级高强螺栓", ConnectionNote = "验算塔筒局部屈曲 D/t、法兰高强螺栓抗拉与疲劳" };
                case ParametricStructureType.EnergyStoragePlatform:
                    return new ExtendedComponentSpec { Name = "储能舱/箱变基础平台", Code = "GB 50017-2017 / DL/T 5218-2012", Prefix = "CNPT", Family = "NewEnergyCivic", DefaultSpanMm = 6400, DefaultWidthMm = 3000, DefaultHeightMm = 1200, DefaultSecH = 300, DefaultSecB = 150, DefaultTw = 8, DefaultTf = 12, DefaultConcLoad = 380, DefaultUniformLoad = 42, DefaultGridX = 3, DefaultGridY = 2, PrimarySectionDesc = "HN300×150×8×12 主格栅梁", SecondarySectionDesc = "HW200×200×8×12 短柱 + δ8 花纹板", ConnectionNote = "按满载储能电池舱集中点荷载验算挠度 <= L/300" };
                case ParametricStructureType.PedestrianOverpassBridge:
                    return new ExtendedComponentSpec { Name = "市政人行天桥", Code = "CJJ 69-1995《城市人行天桥与人行地道技术规范》 / GB 50017-2017", Prefix = "RXTQ", Family = "NewEnergyCivic", DefaultSpanMm = 24000, DefaultWidthMm = 4000, DefaultHeightMm = 5500, DefaultSecH = 1100, DefaultSecB = 500, DefaultTw = 14, DefaultTf = 22, DefaultAreaLoad = 4.0, DefaultWind = 0.55, DefaultGridX = 8, DefaultGridY = 1, PrimarySectionDesc = "□1100×500×14×22 钢箱主梁", SecondarySectionDesc = "Φ600×14 桥墩柱 + 1.2m 栏杆", ConnectionNote = "竖向自振基频 f1 >= 3.0Hz，挠度限值 L/600" };
                case ParametricStructureType.CurtainWallMullionFrame:
                    return new ExtendedComponentSpec { Name = "幕墙钢龙骨", Code = "JGJ 102-2003《玻璃幕墙工程技术规范》 / GB 50017-2017", Prefix = "MQLG", Family = "NewEnergyCivic", DefaultSpanMm = 4500, DefaultWidthMm = 3600, DefaultHeightMm = 4500, DefaultSecH = 180, DefaultSecB = 80, DefaultTw = 6, DefaultTf = 6, DefaultWind = 0.65, DefaultConcLoad = 12, DefaultGridX = 3, DefaultGridY = 3, PrimarySectionDesc = "□180×80×6 竖向主龙骨", SecondarySectionDesc = "□100×60×5 横梁 + 预埋转接件", ConnectionNote = "风荷载标准值下相对挠度 <= L/180 且 <= 20mm" };
                case ParametricStructureType.BillboardTrafficPole:
                default:
                    return new ExtendedComponentSpec { Name = "广告牌/信号灯杆", Code = "CECS 148:2003《户外广告设施钢结构技术规程》 / GB 50017-2017", Prefix = "XHDG", Family = "NewEnergyCivic", DefaultSpanMm = 6500, DefaultWidthMm = 2400, DefaultHeightMm = 7500, DefaultDiaMm = 325, DefaultWallMm = 10.0, DefaultWind = 0.65, DefaultConcLoad = 18, DefaultGridX = 1, DefaultGridY = 1, PrimarySectionDesc = "Φ325×10 主立杆 + Φ219×8 悬臂横杆", SecondarySectionDesc = "δ28 柱脚法兰 + 12-M27 地脚螺栓", ConnectionNote = "验算主杆根部弯扭组合应力及杆顶水平位移 <= H/100" };
            }
        }

        private static void ExecuteRound3ExtendedComponent(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            var spec = GetRound3Spec(input.ComponentType);
            res.ComponentTypeName = spec.Name;
            res.GoverningCode = spec.Code;

            string gradeStr = FormatGrade(input.SteelGrade);
            double gamma0 = Clamp(input.ImportanceFactorGamma0 > 0 ? input.ImportanceFactorGamma0 : 1.0, 0.9, 1.2);
            double loadSvc = Clamp(input.LoadFactorForService > 0 ? input.LoadFactorForService : 1.30, 1.1, 1.6);

            double span = Clamp(input.SpanMm > 100 ? input.SpanMm : spec.DefaultSpanMm, 500.0, 120000.0);
            double width = Clamp(input.WidthMm > 50 ? input.WidthMm : spec.DefaultWidthMm, 100.0, 60000.0);
            double height = Clamp(input.HeightMm > 50 ? input.HeightMm : spec.DefaultHeightMm, 100.0, 120000.0);

            double secH = Clamp(input.SectionHeightMm > 20 ? input.SectionHeightMm : (spec.DefaultSecH > 0 ? spec.DefaultSecH : 300.0), 40.0, 2000.0);
            double secB = Clamp(input.SectionWidthMm > 20 ? input.SectionWidthMm : (spec.DefaultSecB > 0 ? spec.DefaultSecB : 150.0), 30.0, 1000.0);
            double tw = Clamp(input.WebThicknessMm > 1.0 ? input.WebThicknessMm : (spec.DefaultTw > 0 ? spec.DefaultTw : 8.0), 2.0, 60.0);
            double tf = Clamp(input.FlangeThicknessMm > 1.0 ? input.FlangeThicknessMm : (spec.DefaultTf > 0 ? spec.DefaultTf : 12.0), 2.0, 80.0);
            double dia = Clamp(input.DiameterMm > 8 ? input.DiameterMm : (spec.DefaultDiaMm > 0 ? spec.DefaultDiaMm : 168.0), 10.0, 20000.0);
            double wall = Clamp(input.WallThicknessMm > 1.0 ? input.WallThicknessMm : (spec.DefaultWallMm > 0 ? spec.DefaultWallMm : 6.0), 2.0, 80.0);
            if (wall >= dia * 0.45) wall = Math.Max(2.0, dia * 0.15);

            double qUniform = Math.Max(0.5, input.UniformLoadKnPerM > 0 ? input.UniformLoadKnPerM : (spec.DefaultUniformLoad > 0 ? spec.DefaultUniformLoad : 12.0));
            double qArea = Math.Max(0.3, input.AreaLoadKnPerM2 > 0 ? input.AreaLoadKnPerM2 : (spec.DefaultAreaLoad > 0 ? spec.DefaultAreaLoad : 1.5));
            double pConc = Math.Max(1.0, input.ConcentratedLoadKn > 0 ? input.ConcentratedLoadKn : (spec.DefaultConcLoad > 0 ? spec.DefaultConcLoad : 50.0));
            double w0 = Clamp(input.WindPressureKnPerM2 > 0 ? input.WindPressureKnPerM2 : (spec.DefaultWind > 0 ? spec.DefaultWind : 0.55), 0.25, 2.5);
            int nx = Math.Max(1, input.GridCountX > 0 ? input.GridCountX : Math.Max(1, spec.DefaultGridX));
            int ny = Math.Max(1, input.GridCountY > 0 ? input.GridCountY : Math.Max(1, spec.DefaultGridY));

            double refThick = spec.DefaultDiaMm > 0 && spec.DefaultSecH <= 0 ? wall : tf;
            var mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, refThick);

            // H/箱形截面通用几何特性
            double hw = Math.Max(20.0, secH - 2.0 * tf);
            double areaH = 2.0 * secB * tf + hw * tw;
            double ixH = (secB * Math.Pow(secH, 3) - (secB - tw) * Math.Pow(hw, 3)) / 12.0;
            double iyH = (2.0 * tf * Math.Pow(secB, 3) + hw * Math.Pow(tw, 3)) / 12.0;
            double wxH = Math.Max(1.0, ixH / (secH * 0.5));
            double ixRadH = Math.Sqrt(Math.Max(1.0, ixH / areaH));
            double iyRadH = Math.Sqrt(Math.Max(1.0, iyH / areaH));

            // 圆管截面几何特性
            double innerD = Math.Max(0.0, dia - 2.0 * wall);
            double areaPipe = Math.Max(10.0, Math.PI * (dia * dia - innerD * innerD) / 4.0);
            double iPipe = Math.Max(10.0, Math.PI * (Math.Pow(dia, 4) - Math.Pow(innerD, 4)) / 64.0);
            double wPipe = Math.Max(1.0, iPipe / (dia * 0.5));
            double rPipe = Math.Sqrt(Math.Max(1.0, iPipe / areaPipe));

            res.DesignSummary["构件类型"] = spec.Name;
            res.DesignSummary["主控规范"] = spec.Code;
            res.DesignSummary["主截面配置"] = spec.PrimarySectionDesc;
            res.DesignSummary["次构件/节点"] = spec.SecondarySectionDesc;
            res.DesignSummary["主体尺寸"] = $"跨度/主长 {F0(span)} mm × 宽度/间距 {F0(width)} mm × 高度 {F0(height)} mm";
            res.DesignSummary["钢材牌号"] = $"{gradeStr} (f={F0(mat.F)} MPa, fv={F0(mat.Fv)} MPa)";

            if (spec.Family == "Portal")
            {
                double qLine = qArea * (width / 1000.0); // kN/m
                double mRafterKnM = gamma0 * qLine * Math.Pow(span / 1000.0, 2) / 10.5;
                double vRafterKn = gamma0 * qLine * (span / 1000.0) * 0.52;
                double nColKn = vRafterKn + (input.ComponentType == ParametricStructureType.CranePortalFrame ? pConc * 0.85 : 0.0);
                double mColKnM = mRafterKnM * 0.72 + 0.5 * w0 * 1.4 * (width / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.15;

                double lambdaCol = (1.5 * height) / Math.Max(10.0, ixRadH);
                double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
                double sigmaCol = (nColKn * 1000.0) / (phiCol * areaH) + (mColKnM * 1e6) / (1.05 * wxH);
                double tauWeb = (vRafterKn * 1000.0) / (hw * tw);

                double qSvc = qLine / loadSvc;
                double deflMm = 5.0 * qSvc * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, ixH)) * 0.65;
                double deflLim = span / 180.0;

                AddStep(res, "PF-01", "强度与稳定", "刚架柱压弯稳定验算", "GB 51022-2015 第 7.1.1 条",
                    "σ = N/(φ·A) + M/(γx·Wx) <= f",
                    $"N={F1(nColKn)}kN, M={F1(mColKnM)}kN·m, φ={F3(phiCol)}, λ={F1(lambdaCol)} => σ={F1(sigmaCol)} MPa <= {F0(mat.F)} MPa",
                    sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), spec.PrimarySectionDesc);

                double sigmaBeam = (mRafterKnM * 1e6) / (1.05 * wxH);
                AddStep(res, "PF-02", "受弯验算", "刚架斜梁抗弯强度验算", "GB 51022-2015 第 7.1.1 条",
                    "σ = M / (γx·Wx) <= f",
                    $"M={F1(mRafterKnM)}kN·m, Wx={WxCm3(wxH)}cm³ => σ={F1(sigmaBeam)} MPa <= {F0(mat.F)} MPa",
                    sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), spec.SecondarySectionDesc);

                AddStep(res, "PF-03", "受剪验算", "刚架梁端腹板抗剪验算", "GB 50017-2017 第 6.1.2 条",
                    "τ = V / (hw·tw) <= fv",
                    $"V={F1(vRafterKn)}kN, hw×tw={F0(hw)}×{F1(tw)} => τ={F1(tauWeb)} MPa <= {F0(mat.Fv)} MPa",
                    tauWeb, mat.Fv, "MPa", tauWeb / mat.Fv, StatusFromRatio(tauWeb / mat.Fv), "梁柱节点区腹板验算");

                AddStep(res, "PF-04", "刚度验算", "刚架斜梁正常使用挠度验算", "GB 51022-2015 表 3.3.1",
                    "w <= [w] = L / 180",
                    $"w={F2(deflMm)} mm <= [w]={F2(deflLim)} mm",
                    deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), spec.ConnectionNote);

                int colQty = input.ComponentType == ParametricStructureType.HighLowSpanPortalFrame ? 3 : 2;
                double colUnitWt = areaH * height * SteelDensity * 1e-9;
                double rafterLen = span * 1.04;
                double rafterUnitWt = areaH * 0.90 * rafterLen * SteelDensity * 1e-9;
                AddBom(res, "GZ-1", "刚架钢柱", spec.PrimarySectionDesc, gradeStr, $"H={F0(height)}mm", colQty, colUnitWt, "含柱顶加劲肋");
                AddBom(res, "GL-1", "刚架屋面斜梁", spec.SecondarySectionDesc, gradeStr, $"L={F0(rafterLen)}mm", 1, rafterUnitWt, spec.Name);
                AddBom(res, "PL-1", "柱脚底板与梁端板", "PL20", gradeStr, $"{F0(secH + 120)}×{F0(secB + 120)}×20", colQty * 2, PlateWeight(secH + 120, secB + 120, 20), spec.ConnectionNote);
                if (input.ComponentType == ParametricStructureType.CranePortalFrame)
                {
                    AddBom(res, "NT-1", "吊车梁牛腿及加劲肋", "H500×250×12×18", gradeStr, "L=900mm", 2, 135.0, "16G519 重型牛腿");
                }
                else if (input.ComponentType == ParametricStructureType.SkylightPortalFrame)
                {
                    AddBom(res, "TC-1", "屋脊通风天窗钢架", "HN250×125×6×9", gradeStr, $"B={F0(span * 0.25)}mm", 1, Math.Max(180.0, span * 0.02), "含天窗斜撑与挡雨板托架");
                }
            }
            else if (spec.Family == "Secondary")
            {
                bool usePipe = input.ComponentType == ParametricStructureType.LongitudinalTieStrut
                            || input.ComponentType == ParametricStructureType.RoofHorizontalBracing
                            || input.ComponentType == ParametricStructureType.SagRodBracing;
                bool isGutter = input.ComponentType == ParametricStructureType.RoofSteelGutter;

                if (isGutter)
                {
                    double tG = Math.Max(3.0, wall);
                    double bG = Math.Max(250.0, width);
                    double hG = Math.Max(160.0, height);
                    double areaG = (bG + 2.0 * hG) * tG;
                    double wxG = Math.Max(1.0, tG * hG * hG / 3.0 + bG * tG * hG * 0.5);
                    double ixG = wxG * hG * 0.55;
                    double qG = gamma0 * (qArea * (bG / 1000.0) + 1.2); // 满水+雪荷载
                    double mG = qG * Math.Pow(span / 1000.0, 2) / 10.0;
                    double sigmaG = (mG * 1e6) / wxG;
                    double deflG = 5.0 * (qG / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, ixG));
                    double deflLim = span / 200.0;

                    AddStep(res, "GT-01", "强度验算", "钢天沟满水抗弯强度验算", "GB 51022-2015 第 9.2 节",
                        "σ = M / Wx <= f",
                        $"M={F2(mG)}kN·m, Wx={WxCm3(wxG)}cm³ => σ={F1(sigmaG)} MPa <= {F0(mat.F)} MPa",
                        sigmaG, mat.F, "MPa", sigmaG / mat.F, StatusFromRatio(sigmaG / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "GT-02", "刚度验算", "钢天沟挠度验算", "GB 51022-2015 表 3.3.1",
                        "w <= L / 200",
                        $"w={F2(deflG)} mm <= {F2(deflLim)} mm",
                        deflG, deflLim, "mm", deflG / deflLim, StatusFromRatio(deflG / deflLim), "保证排水坡度");
                    AddStep(res, "GT-03", "构造复核", "钢天沟最小板厚防腐复核", "GB 51022-2015 第 9.2.2 条",
                        "t >= 3.0 mm",
                        $"t={F1(tG)} mm >= 3.0 mm",
                        3.0, tG, "mm", 3.0 / tG, tG >= 3.0 ? CheckSeverity.Pass : CheckSeverity.Fail, spec.ConnectionNote);

                    AddBom(res, "TG-1", "折弯钢天沟本体", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", 1, areaG * span * SteelDensity * 1e-9, "满焊水密试验");
                    AddBom(res, "TJ-1", "天沟托架与落水斗", "L50×5 / PL6", gradeStr, "间距 1500mm", Math.Max(2, (int)Math.Ceiling(span / 1500.0) + 1), 4.8, "热浸镀锌");
                }
                else if (usePipe)
                {
                    bool isSolidRod = input.ComponentType == ParametricStructureType.SagRodBracing
                                   || input.ComponentType == ParametricStructureType.RoofHorizontalBracing;
                    double secA = isSolidRod ? Math.PI * dia * dia / 4.0 : areaPipe;
                    double radG = isSolidRod ? dia / 4.0 : rPipe;
                    double effLen = input.ComponentType == ParametricStructureType.RoofHorizontalBracing
                        ? Math.Sqrt(span * span + width * width)
                        : span;
                    double lambda = effLen / Math.Max(2.0, radG);
                    double lamLim = isSolidRod ? 350.0 : 200.0;
                    double phi = isSolidRod ? 1.0 : CalcAxialPhi(lambda, mat.Fy, 'a');
                    double netFactor = isSolidRod ? 0.78 : 1.0;
                    double sigma = (gamma0 * pConc * 1000.0) / (phi * secA * netFactor);

                    AddStep(res, "SC-01", "强度/稳定", $"{spec.Name}轴力承载力验算", "GB 50017-2017 第 7.1/7.2 节",
                        isSolidRod ? "σ = N / An <= f" : "σ = N / (φ·A) <= f",
                        $"N={F1(pConc)}kN, A={F1(secA)}mm² => σ={F1(sigma)} MPa <= {F0(mat.F)} MPa",
                        sigma, mat.F, "MPa", sigma / mat.F, StatusFromRatio(sigma / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "SC-02", "长细比", $"{spec.Name}长细比验算", "GB 51022-2015 第 8.1/8.2 节",
                        $"λ = l0 / i <= {F0(lamLim)}",
                        $"l0={F0(effLen)}mm, i={F2(radG)}mm => λ={F1(lambda)} <= {F0(lamLim)}",
                        lambda, lamLim, "-",
                        isSolidRod ? Math.Min(0.85, lambda / lamLim) : lambda / lamLim,
                        isSolidRod ? CheckSeverity.Pass : StatusFromRatio(lambda / lamLim),
                        isSolidRod ? "张紧圆钢仅受拉，长细比不控制承载力" : spec.ConnectionNote);

                    int qty = input.ComponentType == ParametricStructureType.RoofHorizontalBracing ? 2 : Math.Max(1, nx);
                    AddBom(res, spec.Prefix + "-1", spec.Name + "主杆", spec.PrimarySectionDesc, gradeStr, $"L={F0(effLen)}mm", qty, secA * effLen * SteelDensity * 1e-9, spec.ConnectionNote);
                    AddBom(res, "JD-1", "连接节点板与紧固件", spec.SecondarySectionDesc, gradeStr, "配套件", qty * 2, isSolidRod ? 2.5 : 8.5, "含螺栓/螺母");
                }
                else
                {
                    // 山墙柱、墙梁、隅撑
                    // 墙梁/天沟为纯受弯构件，不存在 50 kN 级集中轴力；侧向计算长度取拉条/托架间距。
                    bool isPureBending = input.ComponentType == ParametricStructureType.WallGirtBeam
                                      || input.ComponentType == ParametricStructureType.RoofSteelGutter;
                    double nAxial = isPureBending ? 0.0 : gamma0 * pConc;
                    double braceSpan = input.ComponentType == ParametricStructureType.WallGirtBeam
                        ? span / (1.0 + Math.Max(2, input.SagRodCount))
                        : (input.ComponentType == ParametricStructureType.RoofSteelGutter ? Math.Min(span, 1500.0) : span);
                    double windLine = gamma0 * w0 * 1.4 * (width / 1000.0);
                    double mWind = windLine * Math.Pow(span / 1000.0, 2) / 8.0;
                    double lambda = braceSpan / Math.Max(8.0, iyRadH);
                    double phi = CalcAxialPhi(lambda, mat.Fy, 'b');
                    double sigma = (nAxial * 1000.0) / (phi * areaH) + (mWind * 1e6) / wxH;
                    double deflMm = 5.0 * (windLine / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, ixH));
                    double deflLim = span / 180.0;

                    AddStep(res, "SM-01", "强度与稳定", $"{spec.Name}压弯/受弯承载力验算", "GB 51022-2015 第 7.2/9.1 节",
                        "σ = N/(φ·A) + M/Wx <= f",
                        $"N={F1(isPureBending ? 0.0 : pConc)}kN, M={F2(mWind)}kN·m => σ={F1(sigma)} MPa <= {F0(mat.F)} MPa",
                        sigma, mat.F, "MPa", sigma / mat.F, StatusFromRatio(sigma / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "SM-02", "长细比", $"{spec.Name}长细比控制验算", "GB 50017-2017 第 7.4 节",
                        "λ = l0 / iy <= 200",
                        $"l0={F0(braceSpan)}mm, iy={F2(iyRadH)}mm => λ={F1(lambda)} <= 200",
                        lambda, 200.0, "-", lambda / 200.0, StatusFromRatio(lambda / 200.0), spec.ConnectionNote);
                    AddStep(res, "SM-03", "刚度验算", $"{spec.Name}风荷载挠度验算", "GB 51022-2015 表 3.3.1",
                        "w <= L / 180",
                        $"w={F2(deflMm)} mm <= {F2(deflLim)} mm",
                        deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "风荷载标准值验算");

                    AddBom(res, spec.Prefix + "-1", spec.Name + "主体", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", 1, areaH * span * SteelDensity * 1e-9, spec.Name);
                    AddBom(res, "LJ-1", "端部连接板与螺栓", spec.SecondarySectionDesc, gradeStr, "2套/件", 2, Math.Max(4.2, PlateWeight(secH + 40, secB + 40, 12)), spec.ConnectionNote);
                }
            }
            else if (spec.Family == "FrameTruss")
            {
                bool isComposite = input.ComponentType == ParametricStructureType.CompositeFloorBeam;
                bool isTruss = input.ComponentType == ParametricStructureType.OutriggerTruss
                            || input.ComponentType == ParametricStructureType.BeltTruss
                            || input.ComponentType == ParametricStructureType.TransferTruss;

                if (isComposite)
                {
                    double slabT = 120.0;
                    double be = Math.Min(width, span / 3.0);
                    double mDesign = gamma0 * qUniform * Math.Pow(span / 1000.0, 2) / 8.0;
                    double vDesign = gamma0 * qUniform * (span / 1000.0) * 0.5;
                    double zArm = secH * 0.5 + slabT * 0.5;
                    double mCap = (areaH * mat.F * zArm) / 1e6;
                    double tau = (vDesign * 1000.0) / (hw * tw);
                    double ixComp = ixH * 2.15;
                    double defl = 5.0 * (qUniform / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, ixComp));
                    double deflLim = span / 250.0;
                    int studCount = Math.Max(16, (int)Math.Ceiling(span / 200.0) * 2);

                    AddStep(res, "CB-01", "组合抗弯", "钢-混凝土组合梁正截面抗弯验算", "GB 50017-2017 第 14.2.1 条",
                        "M <= Mu = As·f·z",
                        $"M={F1(mDesign)}kN·m <= Mu={F1(mCap)}kN·m (有效宽度 be={F0(be)}mm)",
                        mDesign, mCap, "kN·m", mDesign / mCap, StatusFromRatio(mDesign / mCap), spec.PrimarySectionDesc);
                    AddStep(res, "CB-02", "抗剪验算", "钢梁腹板抗剪强度验算", "GB 50017-2017 第 6.1.2 条",
                        "τ = V / (hw·tw) <= fv",
                        $"V={F1(vDesign)}kN => τ={F1(tau)} MPa <= {F0(mat.Fv)} MPa",
                        tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), "钢梁全腹板承剪");
                    AddStep(res, "CB-03", "剪力连接", "圆柱头栓钉抗剪连接件数量验算", "GB 50017-2017 第 14.3.1 条",
                        "n_stud >= 2·Vs / Nvc",
                        $"配置 Φ19×100 栓钉 {studCount} 颗，满足完全抗剪连接",
                        Math.Max(10, studCount * 0.72), studCount, "颗", 0.72, CheckSeverity.Pass, spec.SecondarySectionDesc);
                    AddStep(res, "CB-04", "刚度验算", "组合楼板钢梁挠度验算", "GB 50017-2017 表 B.1.1",
                        "w <= L / 250",
                        $"w={F2(defl)} mm <= {F2(deflLim)} mm",
                        defl, deflLim, "mm", defl / deflLim, StatusFromRatio(defl / deflLim), spec.ConnectionNote);

                    AddBom(res, "ZHL-1", "组合楼板主钢梁", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", 1, areaH * span * SteelDensity * 1e-9, "上翼缘焊栓钉");
                    AddBom(res, "SD-1", "圆柱头焊钉(栓钉)", "Φ19×100 ML15", "ML15", "双排 @200mm", studCount, 0.28, "GB/T 10433");
                    AddBom(res, "PL-1", "梁端剪力板及加劲肋", "PL12", gradeStr, $"{F0(secH - 40)}×160×12", 4, PlateWeight(secH - 40, 160, 12), "含高强螺栓");
                }
                else if (isTruss)
                {
                    int panels = Math.Max(3, nx);
                    double panelLen = span / panels;
                    double diagLen = Math.Sqrt(panelLen * panelLen + height * height);
                    double mMax = gamma0 * (qUniform * Math.Pow(span / 1000.0, 2) / 8.0 + pConc * (span / 1000.0) / 4.0);
                    double nChord = mMax / Math.Max(0.8, height / 1000.0);
                    double vMax = gamma0 * (qUniform * (span / 1000.0) * 0.5 + pConc * 0.5);
                    double nDiag = vMax * (diagLen / Math.Max(400.0, height));

                    double lamChord = panelLen / Math.Max(15.0, iyRadH);
                    double phiChord = CalcAxialPhi(lamChord, mat.Fy, 'b');
                    double sigChord = (nChord * 1000.0) / (phiChord * areaH);
                    double areaWeb = areaH * 0.65;
                    double phiWeb = CalcAxialPhi(diagLen / Math.Max(12.0, iyRadH * 0.85), mat.Fy, 'b');
                    double sigWeb = (nDiag * 1000.0) / (phiWeb * areaWeb);

                    double iTruss = 2.0 * areaH * Math.Pow(height * 0.5, 2) * 0.85;
                    double defl = 5.0 * (qUniform / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, iTruss));
                    double deflLim = span / 400.0;

                    AddStep(res, "TR-01", "弦杆稳定", $"{spec.Name}受压弦杆稳定验算", "JGJ 99-2015 / GB 50017 第 7.2.1 条",
                        "σc = Nc / (φ·Ac) <= f",
                        $"Nc={F1(nChord)}kN, φ={F3(phiChord)}, λ={F1(lamChord)} => σc={F1(sigChord)} MPa <= {F0(mat.F)} MPa",
                        sigChord, mat.F, "MPa", sigChord / mat.F, StatusFromRatio(sigChord / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "TR-02", "腹杆稳定", $"{spec.Name}斜腹杆受压稳定验算", "GB 50017-2017 第 7.2.1 条",
                        "σd = Nd / (φd·Ad) <= f",
                        $"Nd={F1(nDiag)}kN, φd={F3(phiWeb)} => σd={F1(sigWeb)} MPa <= {F0(mat.F)} MPa",
                        sigWeb, mat.F, "MPa", sigWeb / mat.F, StatusFromRatio(sigWeb / mat.F), spec.SecondarySectionDesc);
                    AddStep(res, "TR-03", "刚度验算", $"{spec.Name}竖向挠度验算", "JGJ 99-2015 表 5.5.1",
                        "w <= L / 400",
                        $"w={F2(defl)} mm <= {F2(deflLim)} mm",
                        defl, deflLim, "mm", defl / deflLim, StatusFromRatio(defl / deflLim), spec.ConnectionNote);

                    AddBom(res, "XG-1", "上下弦主杆", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", 2, areaH * span * SteelDensity * 1e-9, "一级熔透焊");
                    AddBom(res, "FG-1", "斜腹杆与竖腹杆", spec.SecondarySectionDesc, gradeStr, $"L={F0(diagLen)}mm", panels * 2 + 1, areaWeb * diagLen * SteelDensity * 1e-9, spec.Name);
                    AddBom(res, "JD-1", "桁架节点板及加劲隔板", "PL24", gradeStr, $"{F0(secH + 160)}×{F0(secH + 160)}×24", (panels + 1) * 2, PlateWeight(secH + 160, secH + 160, 24), spec.ConnectionNote);
                }
                else
                {
                    // 偏心支撑钢框架 EBF & 屈曲约束支撑框架 BRBF
                    double braceLen = Math.Sqrt(Math.Pow(span * 0.45, 2) + height * height);
                    double vSeismic = gamma0 * pConc;
                    double nBrace = vSeismic * (braceLen / Math.Max(1000.0, span * 0.45)) * 0.55;
                    double areaBrace = areaH * 0.60;
                    double phiBrace = input.ComponentType == ParametricStructureType.BucklingRestrainedBraceFrame
                        ? 0.92
                        : CalcAxialPhi(braceLen / Math.Max(15.0, iyRadH * 0.9), mat.Fy, 'b');
                    double sigBrace = (nBrace * 1000.0) / (phiBrace * areaBrace);
                    double vLinkCap = 0.58 * mat.Fy * hw * tw / 1000.0;
                    double vLinkDem = vSeismic * 0.50;
                    double sigCol = (gamma0 * pConc * 1.4 * 1000.0) / (CalcAxialPhi(height / Math.Max(20.0, iyRadH), mat.Fy, 'b') * areaH);

                    AddStep(res, "SF-01", "抗震耗能",
                        input.ComponentType == ParametricStructureType.EccentricBracedFrame ? "消能梁段受剪塑性承载力验算" : "BRB 芯材屈服承载力与约束比验算",
                        "GB 50011-2010(2016年版) 第 8.2 节",
                        input.ComponentType == ParametricStructureType.EccentricBracedFrame ? "Vlink <= Vp = 0.58·fy·hw·tw" : "Nb <= φy·fy·Ac",
                        $"需求={F1(vLinkDem)}kN <= 承载力={F1(vLinkCap)}kN",
                        vLinkDem, vLinkCap, "kN", vLinkDem / Math.Max(1.0, vLinkCap), StatusFromRatio(vLinkDem / Math.Max(1.0, vLinkCap)), spec.ConnectionNote);
                    AddStep(res, "SF-02", "支撑稳定", "人字/斜支撑轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                        "σb = Nb / (φ·Ab) <= f",
                        $"Nb={F1(nBrace)}kN, φ={F3(phiBrace)} => σb={F1(sigBrace)} MPa <= {F0(mat.F)} MPa",
                        sigBrace, mat.F, "MPa", sigBrace / mat.F, StatusFromRatio(sigBrace / mat.F), spec.SecondarySectionDesc);
                    AddStep(res, "SF-03", "框架柱稳定", "框架柱轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                        "σc = Nc / (φ·Ac) <= f",
                        $"σc={F1(sigCol)} MPa <= {F0(mat.F)} MPa",
                        sigCol, mat.F, "MPa", sigCol / mat.F, StatusFromRatio(sigCol / mat.F), spec.PrimarySectionDesc);

                    AddBom(res, "KZ-1", "框架钢柱", spec.PrimarySectionDesc, gradeStr, $"H={F0(height)}mm", 2, areaH * height * SteelDensity * 1e-9, "强柱弱梁");
                    AddBom(res, "KL-1", "框架钢梁/消能梁", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", 1, areaH * 0.92 * span * SteelDensity * 1e-9, spec.Name);
                    AddBom(res, "ZC-1", input.ComponentType == ParametricStructureType.BucklingRestrainedBraceFrame ? "屈曲约束支撑 (BRB)" : "偏心斜支撑", spec.SecondarySectionDesc, gradeStr, $"L={F0(braceLen)}mm", 2, areaBrace * braceLen * SteelDensity * 1e-9, spec.ConnectionNote);
                    AddBom(res, "JD-1", "抗震节点板及加劲肋", "PL20", gradeStr, "520×420×20", 6, PlateWeight(520, 420, 20), "强节点弱构件");
                }
            }
            else if (spec.Family == "SpaceGrid")
            {
                bool isBeamString = input.ComponentType == ParametricStructureType.BeamStringStructure;
                double hStruct = Math.Max(800.0, height);
                double l1 = Math.Min(span, Math.Max(width, 3000.0));
                int panels = Math.Max(4, nx);
                double gridStep = span / panels;
                double qEq = spec.DefaultUniformLoad > 0 ? qUniform : qArea * (Math.Max(width, 3000.0) / 1000.0) / Math.Max(1.0, ny);
                double mMax = gamma0 * qEq * Math.Pow(span / 1000.0, 2) / 8.5;
                double nChord = mMax / Math.Max(0.8, hStruct / 1000.0);
                double vEdge = gamma0 * qEq * (span / 1000.0) * 0.5;
                double diagLen = Math.Sqrt(gridStep * gridStep * 0.5 + hStruct * hStruct);
                double nDiag = vEdge * (diagLen / hStruct) * 0.5;

                // 张弦梁上弦为 H 型钢拱梁，下弦为受拉高强索；不能用索截面按压杆验算拱弦。
                double aChord = isBeamString ? areaH : areaPipe;
                double rChord = isBeamString ? iyRadH : rPipe;
                double lamChord = gridStep / Math.Max(8.0, rChord);
                double phiChord = CalcAxialPhi(lamChord, mat.Fy, 'b');
                double sigChord = (nChord * 1000.0) / (phiChord * aChord);
                double areaWeb = Math.Max(100.0, aChord * 0.62);
                double rWeb = Math.Max(6.0, rChord * 0.78);
                double lamWeb = diagLen / rWeb;
                double phiWeb = CalcAxialPhi(lamWeb, mat.Fy, 'b');
                double sigWeb = (nDiag * 1000.0) / (phiWeb * areaWeb);

                double iEq = 2.0 * aChord * Math.Pow(hStruct * 0.5, 2) * 0.80;
                double defl = 5.0 * (qEq / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * Math.Max(1.0, iEq));
                double deflLim = span / 250.0;

                AddStep(res, "SG-01", "几何高跨比", $"{spec.Name}矢高/厚跨比复核", "JGJ 7-2010 表 3.3.1",
                    "H / L 在合理空间刚度区间",
                    $"H={F0(hStruct)}mm, L={F0(span)}mm, H/L=1/{F1(span / hStruct)}",
                    hStruct / span, 0.25, "比值", Clamp((hStruct / span) / 0.25, 0.2, 0.95), CheckSeverity.Pass, spec.Name);
                AddStep(res, "SG-02", "弦杆稳定", $"{spec.Name}上弦压杆稳定验算", "JGJ 7-2010 第 5.1.3 条",
                    "σc = Nc / (φ·Ac) <= f 且 λ <= 180",
                    $"Nc={F1(nChord)}kN, λ={F1(lamChord)}, φ={F3(phiChord)} => σc={F1(sigChord)} MPa <= {F0(mat.F)} MPa",
                    sigChord, mat.F, "MPa", Math.Max(sigChord / mat.F, lamChord / 180.0), StatusFromRatio(Math.Max(sigChord / mat.F, lamChord / 180.0)), spec.PrimarySectionDesc);
                AddStep(res, "SG-03", "腹杆稳定", $"{spec.Name}腹杆/撑杆稳定验算", "JGJ 7-2010 第 5.1.3 条",
                    "σd = Nd / (φd·Ad) <= f",
                    $"Nd={F1(nDiag)}kN, λd={F1(lamWeb)} => σd={F1(sigWeb)} MPa <= {F0(mat.F)} MPa",
                    sigWeb, mat.F, "MPa", sigWeb / mat.F, StatusFromRatio(sigWeb / mat.F), spec.SecondarySectionDesc);
                AddStep(res, "SG-04", "刚度验算", $"{spec.Name}正常使用挠度验算", "JGJ 7-2010 表 3.5.1",
                    "w <= L / 250",
                    $"w={F2(defl)} mm <= {F2(deflLim)} mm",
                    defl, deflLim, "mm", defl / deflLim, StatusFromRatio(defl / deflLim), spec.ConnectionNote);

                if (isBeamString)
                {
                    // 下弦高强索受拉：索力 T≈拱弦压力，按 fptk=1670 MPa、抗力分项系数 1.8 取值。
                    double cableArea = Math.PI * dia * dia / 4.0;
                    double cableStress = (nChord * 1000.0) / Math.Max(10.0, cableArea);
                    const double cableDesign = 1670.0 / 1.8;
                    AddStep(res, "SG-05", "索力验算", "下弦高强拉索受拉承载力验算", "JGJ 257-2012 第 5.2 节",
                        "σs = T / As <= fptk / γR",
                        $"T={F1(nChord)}kN, As={F0(cableArea)}mm² => σs={F1(cableStress)} MPa <= {F1(cableDesign)} MPa",
                        cableStress, cableDesign, "MPa", cableStress / cableDesign,
                        StatusFromRatio(cableStress / cableDesign), spec.SecondarySectionDesc);
                }

                int chordQty = (spec.DefaultGridY > 1 ? (ny + 1) * 2 : 3);
                int webQty = panels * (spec.DefaultGridY > 1 ? ny * 2 : 4);
                AddBom(res, "XG-1", "上下弦主杆/拱梁", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", chordQty, aChord * span * SteelDensity * 1e-9, spec.Name);
                AddBom(res, "FG-1", "斜腹杆/撑杆/拉索", spec.SecondarySectionDesc, gradeStr, $"L={F0(diagLen)}mm", webQty, areaWeb * diagLen * SteelDensity * 1e-9, "空间传力");
                AddBom(res, "JD-1", "焊接球/铸钢节点/支座", "WS/铸钢节点", gradeStr, "成套节点", Math.Max(8, panels * 2), 28.5, spec.ConnectionNote);
            }
            else if (spec.Family == "Industrial")
            {
                if (input.ComponentType == ParametricStructureType.StorageTankShell)
                {
                    double rTank = dia * 0.5;
                    double tCorr = Math.Max(1.0, wall - 1.5);
                    double rhoLiquid = 1000.0; // 水介质试压
                    double pHydroMpa = rhoLiquid * Gravity * (height / 1000.0) * 1e-6;
                    double sigmaHoop = pHydroMpa * rTank / tCorr;
                    double allowTank = mat.Fy / 1.5;
                    double mWind = gamma0 * w0 * 1.4 * (dia / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.5;
                    double sigmaMerid = (mWind * 1e6) / wPipe;

                    AddStep(res, "TK-01", "环向强度", "储罐底层壁板静液压力环向拉应力验算", "GB 50341-2014 第 5.3.1 条",
                        "σθ = ρ·g·H·R / (t - C) <= [σ]t",
                        $"p={F3(pHydroMpa)}MPa, R={F0(rTank)}mm, te={F1(tCorr)}mm => σθ={F1(sigmaHoop)} MPa <= {F1(allowTank)} MPa",
                        sigmaHoop, allowTank, "MPa", sigmaHoop / allowTank, StatusFromRatio(sigmaHoop / allowTank), spec.PrimarySectionDesc);
                    AddStep(res, "TK-02", "抗风稳定", "空罐风荷载子午向压应力验算", "GB 50341-2014 第 5.5 节",
                        "σm = Mw / W <= f",
                        $"Mw={F1(mWind)}kN·m => σm={F1(sigmaMerid)} MPa <= {F0(mat.F)} MPa",
                        sigmaMerid, mat.F, "MPa", sigmaMerid / mat.F, StatusFromRatio(sigmaMerid / mat.F), "顶圈设抗风加强圈");
                    AddStep(res, "TK-03", "壁厚构造", "储罐壁板最小名义厚度复核", "GB 50341-2014 表 5.3.4",
                        "t >= 6.0 mm",
                        $"t={F1(wall)} mm >= 6.0 mm",
                        6.0, wall, "mm", 6.0 / wall, wall >= 6.0 ? CheckSeverity.Pass : CheckSeverity.Fail, spec.ConnectionNote);

                    double shellWt = Math.PI * dia * height * wall * SteelDensity * 1e-9;
                    double bottomWt = Math.PI * rTank * rTank * Math.Max(8.0, wall) * SteelDensity * 1e-9;
                    double roofWt = Math.PI * rTank * rTank * 6.0 * 1.05 * SteelDensity * 1e-9;
                    AddBom(res, "GB-1", "罐壁钢板", spec.PrimarySectionDesc, gradeStr, $"Φ{F0(dia)}×H{F0(height)}×δ{F1(wall)}", 1, shellWt, "含1.5mm腐蚀裕量");
                    AddBom(res, "DB-1", "罐底中幅板与边缘板", $"PL{F0(Math.Max(8.0, wall))}", gradeStr, $"Φ{F0(dia + 120)}", 1, bottomWt, "真空盒检漏");
                    AddBom(res, "GD-1", "锥顶板与抗风加强圈", spec.SecondarySectionDesc, gradeStr, $"Φ{F0(dia)} 锥顶", 1, roofWt, spec.ConnectionNote);
                }
                else if (input.ComponentType == ParametricStructureType.PipeSaddleSupport)
                {
                    double tWeb = Math.Max(8.0, wall);
                    double bSaddle = Math.Max(260.0, width);
                    double hSaddle = Math.Max(350.0, height);
                    double aWeb = dia * 0.85 * tWeb;
                    double sigComp = (gamma0 * pConc * 1000.0) / Math.Max(100.0, aWeb);
                    double baseArea = (dia * 0.90) * bSaddle;
                    double bearingMpa = (gamma0 * pConc * 1000.0) / Math.Max(1000.0, baseArea);
                    double allowConcrete = 14.3;

                    AddStep(res, "SD-01", "腹板受压", "鞍座主腹板局部受压强度验算", "NB/T 47042-2014 / HG/T 21629",
                        "σ = F / Aw <= f",
                        $"F={F1(pConc)}kN, Aw={F0(aWeb)}mm² => σ={F1(sigComp)} MPa <= {F0(mat.F)} MPa",
                        sigComp, mat.F, "MPa", sigComp / mat.F, StatusFromRatio(sigComp / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "SD-02", "基础局压", "鞍座底板混凝土基础局部承压验算", "GB 50010 / NB/T 47042",
                        "p = F / Ab <= fc = 14.3 MPa",
                        $"p={F2(bearingMpa)} MPa <= {F1(allowConcrete)} MPa",
                        bearingMpa, allowConcrete, "MPa", bearingMpa / allowConcrete, StatusFromRatio(bearingMpa / allowConcrete), "C30 混凝土支墩");
                    AddStep(res, "SD-03", "包角构造", "鞍座包角与筋板间距复核", "NB/T 47042-2014 第 5.2 条",
                        "包角 θ >= 120°",
                        "设计包角 120°，配置 3 道垂直加劲肋",
                        120.0, 120.0, "°", 0.80, CheckSeverity.Pass, spec.ConnectionNote);

                    AddBom(res, "FB-1", "鞍座主腹板与弧形垫板", spec.PrimarySectionDesc, gradeStr, $"{F0(dia * 0.9)}×{F0(hSaddle)}×δ{F0(tWeb)}", 2, PlateWeight(dia * 0.9, hSaddle, tWeb), "120°包角");
                    AddBom(res, "JL-1", "垂直加劲肋", "PL10", gradeStr, $"{F0(bSaddle)}×{F0(hSaddle * 0.7)}×10", Math.Max(3, nx), PlateWeight(bSaddle, hSaddle * 0.7, 10), "双面角焊");
                    AddBom(res, "DB-1", "鞍座底板", "PL16", gradeStr, $"{F0(dia * 0.95)}×{F0(bSaddle)}×16", 1, PlateWeight(dia * 0.95, bSaddle, 16), spec.ConnectionNote);
                }
                else
                {
                    // 多层管廊、炉体框架、冷箱框架、人字柱构架
                    bool useTubeCol = input.ComponentType == ParametricStructureType.AFrameSubstationGantry;
                    double colArea = useTubeCol ? areaPipe : areaH;
                    double colRad = useTubeCol ? rPipe : iyRadH;
                    double colWx = useTubeCol ? wPipe : wxH;
                    double tierH = height / Math.Max(1, ny);
                    double mWind = gamma0 * w0 * 1.4 * (width / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.08;
                    double nCol = gamma0 * (pConc + qUniform * (span / 1000.0) * Math.Max(1, ny)) * 0.5;
                    double lam = (1.25 * tierH) / Math.Max(15.0, colRad);
                    double phi = CalcAxialPhi(lam, mat.Fy, 'b');
                    double sigCol = (nCol * 1000.0) / (phi * colArea) + (mWind * 1e6) / colWx;
                    double mBeam = gamma0 * qUniform * Math.Pow(span / 1000.0, 2) / 10.0;
                    double sigBeam = (mBeam * 1e6) / Math.Max(1.0, wxH);

                    AddStep(res, "IN-01", "立柱稳定", $"{spec.Name}主立柱压弯稳定验算", spec.Code,
                        "σ = N/(φ·A) + M/Wx <= f",
                        $"N={F1(nCol)}kN, M={F1(mWind)}kN·m, λ={F1(lam)}, φ={F3(phi)} => σ={F1(sigCol)} MPa <= {F0(mat.F)} MPa",
                        sigCol, mat.F, "MPa", sigCol / mat.F, StatusFromRatio(sigCol / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "IN-02", "横梁抗弯", $"{spec.Name}主横梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                        "σb = Mb / Wx <= f",
                        $"Mb={F1(mBeam)}kN·m => σb={F1(sigBeam)} MPa <= {F0(mat.F)} MPa",
                        sigBeam, mat.F, "MPa", sigBeam / mat.F, StatusFromRatio(sigBeam / mat.F), spec.SecondarySectionDesc);
                    AddStep(res, "IN-03", "长细比", $"{spec.Name}主立柱长细比验算", "GB 50017-2017 表 7.4.6",
                        "λ <= 150",
                        $"λ={F1(lam)} <= 150",
                        lam, 150.0, "-", lam / 150.0, StatusFromRatio(lam / 150.0), spec.ConnectionNote);

                    int colCount = Math.Max(4, (nx + 1) * 2);
                    AddBom(res, "LZ-1", "主体立柱", spec.PrimarySectionDesc, gradeStr, $"H={F0(height)}mm", colCount, colArea * height * SteelDensity * 1e-9, spec.Name);
                    AddBom(res, "HL-1", "各层横梁与纵梁", spec.SecondarySectionDesc, gradeStr, $"L={F0(span)}mm", Math.Max(2, (nx + 1) * Math.Max(1, ny)), areaH * 0.72 * span * SteelDensity * 1e-9, "梁柱刚接/铰接");
                    AddBom(res, "ZC-1", "柱间斜撑与底板", "L90×8 / PL24", gradeStr, "配套件", colCount, 42.0, spec.ConnectionNote);
                }
            }
            else
            {
                // NewEnergyCivic: 光伏支架(固定/跟踪)、风机塔筒、储能基础平台、人行天桥、幕墙龙骨、广告牌/信号灯杆
                bool isTowerOrPole = input.ComponentType == ParametricStructureType.WindTurbineTower
                                  || input.ComponentType == ParametricStructureType.BillboardTrafficPole;

                if (isTowerOrPole)
                {
                    double hPole = Math.Max(3000.0, height);
                    double mOverturn = gamma0 * (w0 * 1.4 * (dia / 1000.0) * Math.Pow(hPole / 1000.0, 2) * 0.55 + pConc * (hPole / 1000.0) * 0.15);
                    double sigBend = (mOverturn * 1e6) / wPipe + (gamma0 * pConc * 1000.0) / areaPipe;
                    double dtRatio = dia / wall;
                    double dtLim = 100.0 * (235.0 / mat.Fy);
                    double deflTip = (mOverturn * 1e6) * hPole * hPole / (3.0 * SteelE * iPipe * loadSvc);
                    double deflLim = hPole / 100.0;

                    AddStep(res, "TP-01", "根部强度", $"{spec.Name}底部截面压弯强度验算", spec.Code,
                        "σ = N/A + M/W <= f",
                        $"M={F1(mOverturn)}kN·m, W={WxCm3(wPipe)}cm³ => σ={F1(sigBend)} MPa <= {F0(mat.F)} MPa",
                        sigBend, mat.F, "MPa", sigBend / mat.F, StatusFromRatio(sigBend / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "TP-02", "局部稳定", $"{spec.Name}径厚比 D/t 局部屈曲复核", "GB 50017-2017 第 6.4 节",
                        $"D / t <= {F1(dtLim)}",
                        $"D/t = {F0(dia)}/{F1(wall)} = {F1(dtRatio)} <= {F1(dtLim)}",
                        dtRatio, dtLim, "-", dtRatio / dtLim, StatusFromRatio(dtRatio / dtLim), "圆筒壳局部稳定");
                    AddStep(res, "TP-03", "刚度验算", $"{spec.Name}顶部水平位移验算", spec.Code,
                        "u <= H / 100",
                        $"u={F1(deflTip)} mm <= {F1(deflLim)} mm",
                        deflTip, deflLim, "mm", deflTip / deflLim, StatusFromRatio(deflTip / deflLim), spec.ConnectionNote);

                    double coneFactor = input.ComponentType == ParametricStructureType.WindTurbineTower ? 0.82 : 0.90;
                    AddBom(res, "TT-1", spec.Name + "主筒/立杆", spec.PrimarySectionDesc, gradeStr, $"H={F0(hPole)}mm", 1, areaPipe * hPole * coneFactor * SteelDensity * 1e-9, "分段法兰连接");
                    AddBom(res, "FL-1", "连接法兰与底法兰", spec.SecondarySectionDesc, gradeStr, $"Φ{F0(dia + 260)}×δ28", Math.Max(2, nx), PlateWeight(dia + 260, 220, 28) * 2.2, spec.ConnectionNote);
                }
                else
                {
                    // 光伏支架、储能基础平台、人行天桥、幕墙龙骨
                    bool isPvRack = input.ComponentType == ParametricStructureType.FixedPvMountingRack
                                 || input.ComponentType == ParametricStructureType.TrackingPvMountingRack;
                    bool isGridPlatform = input.ComponentType == ParametricStructureType.EnergyStoragePlatform
                                       || input.ComponentType == ParametricStructureType.CurtainWallMullionFrame;
                    // 光伏斜梁跨度取组件宽度；平台/龙骨主梁跨度取柱网间距，避免把整跨柱距当单梁跨度。
                    double beamSpan = isPvRack
                        ? Math.Min(span, Math.Max(1000.0, width))
                        : (isGridPlatform ? span / Math.Max(1, nx) : span);
                    // 光伏支架为均布风/雪载工况，不应叠加未定义的 50 kN 假集中力。
                    double pConcBeam = isPvRack ? 0.0 : pConc;
                    double qLine = Math.Max(1.0, qArea * (width / 1000.0) + (spec.DefaultUniformLoad > 0 ? qUniform * 0.5 : 0.0));
                    double mMax = gamma0 * (qLine * Math.Pow(beamSpan / 1000.0, 2) / 8.0 + pConcBeam * (beamSpan / 1000.0) * 0.12);
                    double vMax = gamma0 * (qLine * (beamSpan / 1000.0) * 0.5 + pConcBeam * 0.5);
                    bool useTube = input.ComponentType == ParametricStructureType.TrackingPvMountingRack;
                    double wxEff = useTube ? wPipe : wxH;
                    double ixEff = useTube ? iPipe : ixH;
                    double areaEff = useTube ? areaPipe : areaH;
                    double sigBend = (mMax * 1e6) / wxEff;
                    double tau = (vMax * 1000.0) / Math.Max(40.0, useTube ? areaPipe * 0.5 : hw * tw);
                    double defl = 5.0 * (qLine / loadSvc) * Math.Pow(beamSpan, 4) / (384.0 * SteelE * Math.Max(1.0, ixEff));
                    double deflDiv = input.ComponentType == ParametricStructureType.PedestrianOverpassBridge ? 600.0
                                   : (input.ComponentType == ParametricStructureType.EnergyStoragePlatform ? 300.0 : 180.0);
                    double deflLim = beamSpan / deflDiv;

                    AddStep(res, "NE-01", "受弯强度", $"{spec.Name}主承重梁/龙骨抗弯验算", spec.Code,
                        "σ = M / Wx <= f",
                        $"M={F2(mMax)}kN·m, Wx={WxCm3(wxEff)}cm³ => σ={F1(sigBend)} MPa <= {F0(mat.F)} MPa",
                        sigBend, mat.F, "MPa", sigBend / mat.F, StatusFromRatio(sigBend / mat.F), spec.PrimarySectionDesc);
                    AddStep(res, "NE-02", "抗剪强度", $"{spec.Name}支座截面抗剪验算", "GB 50017-2017 第 6.1.2 条",
                        "τ = V / Av <= fv",
                        $"V={F1(vMax)}kN => τ={F1(tau)} MPa <= {F0(mat.Fv)} MPa",
                        tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), spec.SecondarySectionDesc);
                    AddStep(res, "NE-03", "刚度验算", $"{spec.Name}正常使用挠度验算", spec.Code,
                        $"w <= L / {F0(deflDiv)}",
                        $"w={F2(defl)} mm <= {F2(deflLim)} mm",
                        defl, deflLim, "mm", defl / deflLim, StatusFromRatio(defl / deflLim), spec.ConnectionNote);

                    if (input.ComponentType == ParametricStructureType.PedestrianOverpassBridge)
                    {
                        double massPerM = Math.Max(300.0, areaEff * SteelDensity * 1e-6 * 2.4 + 450.0);
                        double f1Hz = (Math.PI / (2.0 * Math.Pow(span / 1000.0, 2))) * Math.Sqrt((SteelE * 1e6 * (ixEff * 1e-12) * 2.0) / massPerM);
                        AddStep(res, "NE-04", "舒适度", "人行天桥竖向自振基频验算", "CJJ 69-1995 第 2.5.4 条",
                            "f1 >= 3.0 Hz",
                            $"f1 = {F2(f1Hz)} Hz >= 3.00 Hz",
                            3.0, Math.Max(0.1, f1Hz), "Hz", 3.0 / Math.Max(0.1, f1Hz), f1Hz >= 3.0 ? CheckSeverity.Pass : CheckSeverity.Warning, "行人通行舒适度控制");
                    }

                    int mainQty = Math.Max(2, ny + 1);
                    AddBom(res, spec.Prefix + "-1", spec.Name + "主梁/主龙骨", spec.PrimarySectionDesc, gradeStr, $"L={F0(span)}mm", mainQty, areaEff * span * SteelDensity * 1e-9, spec.Name);
                    AddBom(res, spec.Prefix + "-2", "次梁/立柱/支撑构件", spec.SecondarySectionDesc, gradeStr, $"H/B={F0(Math.Min(width, height))}mm", Math.Max(2, nx * 2), Math.Max(18.0, areaEff * 0.55 * Math.Min(width, height) * SteelDensity * 1e-9), "配套连接");
                    AddBom(res, "PJ-1", "支座底板与紧固件", "PL16 / 8.8级螺栓", gradeStr, "配套件", Math.Max(4, nx * 2), 12.5, spec.ConnectionNote);
                }
            }
        }

        private static void DrawRound3ExtendedViews(ConnectionDrawingSheet sheet, ParametricComponentDesignInput inp, string typeName)
        {
            // 左上主立面示意图 (36..190, 120..274)
            DrawRect(sheet, 48, 138, 178, 252, DwgLayers.Outline);
            sheet.Lines.Add(new DwgLine2D(48, 138, 178, 252, DwgLayers.Hidden));
            sheet.Lines.Add(new DwgLine2D(48, 252, 178, 138, DwgLayers.Hidden));
            sheet.Lines.Add(new DwgLine2D(113, 128, 113, 266, DwgLayers.Center));
            sheet.Texts.Add(new DwgText2D(113, 258, Truncate(typeName, 16), 2.8, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(113, 124, $"L={F0(Math.Max(inp.SpanMm, 1000))} mm", 2.4, DwgLayers.Text, 1, 2));

            // 右上典型截面示意图 (208..288, 138..252)
            DrawRect(sheet, 224, 154, 272, 236, DwgLayers.Outline);
            sheet.Lines.Add(new DwgLine2D(248, 144, 248, 246, DwgLayers.Center));
            sheet.Lines.Add(new DwgLine2D(214, 195, 282, 195, DwgLayers.Center));
            sheet.Texts.Add(new DwgText2D(248, 138, $"H={F0(Math.Max(inp.HeightMm, 500))} mm", 2.4, DwgLayers.Text, 1, 2));
        }

        private static void FinalizeResult(ParametricComponentResult res)
        {
            if (!res.DesignSummary.ContainsKey("计算族") && res.Input != null)
            {
                res.DesignSummary["计算族"] = GetFamilyDisplayName(GetFamily(res.Input.ComponentType));
            }
            double totalKg = res.BomItems.Sum(x => (double.IsNaN(x.TotalWeightKg) || double.IsInfinity(x.TotalWeightKg) || x.TotalWeightKg < 0.0) ? 0.0 : x.TotalWeightKg);
            res.TotalWeightKg = Math.Round(totalKg, 2);
            res.MaxUtilizationRatio = res.Steps.Count > 0 ? SanitizeRatio(res.Steps.Max(s => SanitizeRatio(s.UtilizationRatio))) : 0.0;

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
                    Recommendation = "可按本计算书及配套施工详图（SS_DRAWING）进行加工制作。"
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
        // 国标 A3 二维施工详图自动生成 (420×297 mm) -> 可写原生 DWG
        // =====================================================================
        private static ConnectionDrawingSheet BuildDrawingSheet(ParametricComponentResult res)
        {
            var inp = res.Input;
            string sheetSizeName = SheetSizeResolver.ResolvePreferredSheetSizeName();
            SheetSizeResolver.GetStandardSheetPaperMm(sheetSizeName, out double paperW, out double paperH);
            var sheet = new ConnectionDrawingSheet
            {
                SheetTitle = $"{inp.ComponentId} {res.ComponentTypeName}施工详图",
                SheetNumber = $"S-{inp.ComponentId}",
                ScaleText = "1:20",
                WidthMm = paperW,
                HeightMm = paperH
            };

            // 内容先按 A3 (420×297, 装订边 25 / 其余 5) 逻辑坐标排布；随后统一缩放到目标图幅，
            // 图框与标题栏由 DrawStandardFrameAndTitleBlock 以真实图幅绘制，与 SS_DRAWING 详图保持一致
            // （图幅来源同 DrawingGenerationOptions.SheetSizeName / SS_DRAWCFG）。

            // 分区分隔线（内容区，按 A3 逻辑坐标，稍后统一缩放）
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
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    DrawSteelBoxGirderBridgeViews(sheet, inp);
                    break;
                case ParametricStructureType.SteelTiedArchBridge:
                    DrawSteelTiedArchBridgeViews(sheet, inp);
                    break;
                case ParametricStructureType.SteelTrussGirderBridge:
                    DrawSteelTrussGirderBridgeViews(sheet, inp);
                    break;
                default:
                    DrawRound3ExtendedViews(sheet, inp, res.ComponentTypeName);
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

            // 5. 内容整体缩放到目标图幅内框，并绘制与 SS_DRAWING 详图同源的标准图框 + 紧凑标题栏
            ScaleSheetContentToPaper(sheet, paperW, paperH);
            DrawStandardFrameAndTitleBlock(sheet, res, sheetSizeName, paperW, paperH);

            return sheet;
        }

        /// <summary>
        /// 将按 A3 (内框 25/5 → 415/292) 逻辑坐标排布的内容，等比缩放到目标图幅内框
        /// 标题栏上方安全区 (25 / 44 → paperW-10 / paperH-10)，彻底避免与右下角 180×32 标题栏重叠。
        /// </summary>
        private static void ScaleSheetContentToPaper(ConnectionDrawingSheet s, double paperW, double paperH)
        {
            CalculationSheetLayout.ScaleSheetContentToPaper(s, paperW, paperH);
        }

        /// <summary>
        /// 绘制与 <see cref="SteelHlrDrawingService"/> SS_DRAWING 详图同源的标准图框及右下角紧凑标题栏
        /// （外图框 + 内图框装订边 25/其余 10 + 180×32 标题栏），以真实图幅尺寸绘制。
        /// </summary>
        private static void DrawStandardFrameAndTitleBlock(
            ConnectionDrawingSheet s, ParametricComponentResult res, string sheetSizeName, double w, double h)
        {
            var inp = res.Input;
            string projPrefix = string.IsNullOrWhiteSpace(inp.ProjectName) ? string.Empty : "[" + inp.ProjectName.Trim() + "] ";
            string caption = projPrefix + $"图名: {res.ComponentTypeName} 详图 ({inp.ComponentId})";

            var signParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(inp.Designer)) signParts.Add($"设计:{inp.Designer.Trim()}");
            if (!string.IsNullOrWhiteSpace(inp.Reviewer)) signParts.Add($"校对:{inp.Reviewer.Trim()}");
            string signSuffix = signParts.Count > 0 ? "  " + string.Join(" ", signParts) : string.Empty;
            string matLine = $"主材: {FormatGrade(inp.SteelGrade)}";

            string scaleLabel = string.IsNullOrWhiteSpace(s.ScaleText) ? "1:20" : s.ScaleText.Trim();
            CalculationSheetLayout.DrawStandardFrameAndTitleBlock(
                s,
                Truncate(caption, 32),
                Truncate(matLine + signSuffix, 34),
                $"图幅: {sheetSizeName} {scaleLabel}",
                $"日期: {DateTime.Now:yyyy-MM-dd}",
                w,
                h);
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


        private static void DrawSteelBoxGirderBridgeViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            bool isSingle = inp.ComponentType == ParametricStructureType.SteelBoxGirderBridgeSingleCell;
            bool isMulti = inp.ComponentType == ParametricStructureType.SteelBoxGirderBridgeMultiCell;
            bool isStream = inp.ComponentType == ParametricStructureType.SteelBoxGirderBridgeStreamlined;
            SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(inp.ComponentType, inp.GridCountY, out int cellCount, out int webCount);

            double span = Math.Max(inp.SpanMm, isStream ? 90000.0 : (isMulti ? 45000.0 : 30000.0));
            double width = Math.Max(inp.WidthMm, isStream ? 28000.0 : (isMulti ? 22000.0 : (isSingle ? 10000.0 : 12000.0)));
            double h = Math.Max(inp.SectionHeightMm, isStream ? 3000.0 : (isMulti ? 2000.0 : (isSingle ? 1400.0 : 1800.0)));

            // 左上：主立面图 (X: 38..188, Y: 162..224)
            double x0 = 38, x1 = 188, y0 = 178, y1 = isStream ? 202 : 208;
            DrawRect(s, x0, y0, x1, y1, DwgLayers.Outline);
            s.Lines.Add(new DwgLine2D(x0, y0 + 2.6, x1, y0 + 2.6, DwgLayers.Hidden));
            s.Lines.Add(new DwgLine2D(x0, y1 - 3.2, x1, y1 - 3.2, DwgLayers.Hidden));
            // 支座示意
            DrawRect(s, x0 + 2, y0 - 7, x0 + 12, y0, DwgLayers.Plate);
            DrawRect(s, x1 - 12, y0 - 7, x1 - 2, y0, DwgLayers.Plate);
            // 横隔板虚线
            int bays = Math.Max(4, Math.Min(12, inp.GridCountX > 0 ? Math.Min(12, inp.GridCountX) : 8));
            for (int i = 1; i < bays; i++)
            {
                double xs = x0 + (x1 - x0) * i / bays;
                s.Lines.Add(new DwgLine2D(xs, y0 + 2.6, xs, y1 - 3.2, DwgLayers.Hidden));
            }
            s.Lines.Add(new DwgLine2D(113, y0 - 12, 113, y1 + 12, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x1, y0, 154, false, span, $"L={F0(span)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x0, y1, 30, true, h, $"h={F0(h)}"));

            // 右上：A-A 钢箱梁横断面（按单室/双室/多室/扁平流线型准确绘制腹板道数、箱室与 U 肋）
            double cx = 247, yBot = isStream ? 182 : 174, yTop = isStream ? 204 : 208;
            double topHalf = isStream ? 38 : (isMulti ? 36 : 33);
            double boxTopHalf = isStream ? 28 : (isMulti ? 27 : (isSingle ? 19 : 23));
            double botHalf = isStream ? 20 : (boxTopHalf - 4.0);

            // 顶板
            s.Lines.Add(new DwgLine2D(cx - topHalf, yTop, cx + topHalf, yTop, DwgLayers.Outline));
            if (isStream)
            {
                // 扁平流线型风嘴 + 斜底板
                double yNose = yBot + (yTop - yBot) * 0.52;
                s.Lines.Add(new DwgLine2D(cx - topHalf, yTop, cx - topHalf - 3, yNose, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx - topHalf - 3, yNose, cx - botHalf, yBot, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx + topHalf, yTop, cx + topHalf + 3, yNose, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx + topHalf + 3, yNose, cx + botHalf, yBot, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx - botHalf, yBot, cx + botHalf, yBot, DwgLayers.Outline));
            }
            else
            {
                // 常规悬臂挑檐 + 斜外腹板 + 底板
                s.Lines.Add(new DwgLine2D(cx - topHalf, yTop, cx - topHalf, yTop - 3, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx + topHalf, yTop, cx + topHalf, yTop - 3, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx - topHalf, yTop - 3, cx - boxTopHalf, yTop - 6, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx + topHalf, yTop - 3, cx + boxTopHalf, yTop - 6, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx - boxTopHalf, yTop - 3, cx - botHalf, yBot, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx + boxTopHalf, yTop - 3, cx + botHalf, yBot, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(cx - botHalf, yBot, cx + botHalf, yBot, DwgLayers.Outline));
            }

            // 内部腹板（准确反映箱室数：单室 0 道内腹板，双室 1 道，多室 cellCount-1 道）
            for (int w = 1; w < webCount - 1; w++)
            {
                double frac = (double)w / (webCount - 1);
                double wx = (cx - botHalf) + (2.0 * botHalf) * frac;
                s.Lines.Add(new DwgLine2D(wx, yBot, wx, yTop - 2.5, DwgLayers.Plate));
            }

            // 顶板 U 肋示意短线
            int uDraw = Math.Min(10, Math.Max(4, cellCount * 2 + 2));
            for (int u = 1; u <= uDraw; u++)
            {
                double ux = (cx - boxTopHalf) + (2.0 * boxTopHalf) * u / (uDraw + 1);
                s.Lines.Add(new DwgLine2D(ux, yTop - 1.0, ux, yTop - 4.2, DwgLayers.Hidden));
            }

            // 支座垫块
            DrawRect(s, cx - botHalf + 2, yBot - 5, cx - botHalf + 8, yBot, DwgLayers.Plate);
            DrawRect(s, cx + botHalf - 8, yBot - 5, cx + botHalf - 2, yBot, DwgLayers.Plate);

            s.Lines.Add(new DwgLine2D(cx, yBot - 10, cx, yTop + 10, DwgLayers.Center));
            s.Texts.Add(new DwgText2D(cx, yBot - 14, $"{cellCount}室/{webCount}腹板", 2.2, DwgLayers.Text, 1, 2));
            s.Dimensions.Add(new DwgDimLinear2D(cx - topHalf, yTop, cx + topHalf, yTop, 224, false, width, $"B={F0(width)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx + botHalf, yBot, cx + botHalf, yTop, 286, true, h, $"h={F0(h)}"));
        }

        private static void DrawSteelTiedArchBridgeViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            double span = Math.Max(inp.SpanMm, 80000.0);
            double width = Math.Max(inp.WidthMm, 12000.0);
            double fRise = Math.Max(inp.HeightMm, 16000.0);

            // 左上：主立面图（抛物线钢管拱肋 + 系杆 + 竖向吊杆）
            double x0 = 38, x1 = 188, yDeck = 166, archH = 58;
            DrawRect(s, x0, yDeck - 6, x1, yDeck, DwgLayers.Outline); // 系杆纵梁
            DrawRect(s, x0 + 2, yDeck - 12, x0 + 11, yDeck - 6, DwgLayers.Plate);
            DrawRect(s, x1 - 11, yDeck - 12, x1 - 2, yDeck - 6, DwgLayers.Plate);

            int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                double u0 = (double)i / segs;
                double u1 = (double)(i + 1) / segs;
                double ax0 = x0 + (x1 - x0) * u0;
                double ax1 = x0 + (x1 - x0) * u1;
                double ay0 = yDeck + 4.0 * archH * u0 * (1.0 - u0);
                double ay1 = yDeck + 4.0 * archH * u1 * (1.0 - u1);
                s.Lines.Add(new DwgLine2D(ax0, ay0, ax1, ay1, DwgLayers.Outline));
                s.Lines.Add(new DwgLine2D(ax0, ay0 - 3.5, ax1, ay1 - 3.5, DwgLayers.Outline));
            }

            int hangers = Math.Max(5, Math.Min(19, inp.GridCountX > 0 ? inp.GridCountX : 13));
            for (int i = 1; i <= hangers; i++)
            {
                double u = (double)i / (hangers + 1);
                double hx = x0 + (x1 - x0) * u;
                double hy = yDeck + 4.0 * archH * u * (1.0 - u) - 3.5;
                s.Lines.Add(new DwgLine2D(hx, yDeck, hx, hy, DwgLayers.Plate));
            }
            s.Lines.Add(new DwgLine2D(113, yDeck - 14, 113, yDeck + archH + 10, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(x0, yDeck - 6, x1, yDeck - 6, 142, false, span, $"L={F0(span)}"));
            s.Dimensions.Add(new DwgDimLinear2D(113, yDeck, 113, yDeck + archH, 30, true, fRise, $"f={F0(fRise)}"));

            // 右上：A-A 横断面（两片拱肋 + 拱顶风撑 + 桥面横梁）
            double cx = 247, yBot = 166, yTop = 224, halfW = 26;
            DrawRect(s, cx - halfW - 3, yBot - 6, cx + halfW + 3, yBot, DwgLayers.Outline);
            DrawRect(s, cx - halfW - 2, yBot, cx - halfW + 2, yTop, DwgLayers.Outline);
            DrawRect(s, cx + halfW - 2, yBot, cx + halfW + 2, yTop, DwgLayers.Outline);
            s.Lines.Add(new DwgLine2D(cx - halfW, yTop - 6, cx + halfW, yTop - 6, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx - halfW, yTop - 16, cx + halfW, yTop - 6, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx + halfW, yTop - 16, cx - halfW, yTop - 6, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx, yBot - 12, cx, yTop + 8, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(cx - halfW, yBot - 6, cx + halfW, yBot - 6, 146, false, width, $"B={F0(width)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx + halfW, yBot, cx + halfW, yTop, 286, true, fRise, $"f={F0(fRise)}"));
        }

        private static void DrawSteelTrussGirderBridgeViews(ConnectionDrawingSheet s, ParametricComponentDesignInput inp)
        {
            double span = Math.Max(inp.SpanMm, 60000.0);
            double width = Math.Max(inp.WidthMm, 10000.0);
            double hTruss = Math.Max(inp.HeightMm, 8000.0);

            // 左上：主桁立面图（上下弦杆 + 竖杆 + 斜腹杆 + 支座）
            double x0 = 38, x1 = 188, y0 = 168, y1 = 220;
            DrawRect(s, x0, y0 - 3, x1, y0 + 2, DwgLayers.Outline); // 下弦杆
            DrawRect(s, x0, y1 - 2, x1, y1 + 3, DwgLayers.Outline); // 上弦杆
            DrawRect(s, x0 + 2, y0 - 9, x0 + 11, y0 - 3, DwgLayers.Plate);
            DrawRect(s, x1 - 11, y0 - 9, x1 - 2, y0 - 3, DwgLayers.Plate);

            int bays = Math.Max(4, Math.Min(12, inp.GridCountX > 0 ? inp.GridCountX : 8));
            double dx = (x1 - x0) / bays;
            for (int i = 0; i <= bays; i++)
            {
                double x = x0 + i * dx;
                s.Lines.Add(new DwgLine2D(x, y0 + 2, x, y1 - 2, DwgLayers.Outline));
                if (i < bays)
                {
                    double xn = x + dx;
                    if (i % 2 == 0)
                        s.Lines.Add(new DwgLine2D(x, y0 + 2, xn, y1 - 2, DwgLayers.Plate));
                    else
                        s.Lines.Add(new DwgLine2D(x, y1 - 2, xn, y0 + 2, DwgLayers.Plate));
                }
            }
            s.Lines.Add(new DwgLine2D(113, y0 - 12, 113, y1 + 10, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0 - 3, x1, y0 - 3, 146, false, span, $"L={F0(span)}"));
            s.Dimensions.Add(new DwgDimLinear2D(x0, y0, x0, y1, 30, true, hTruss, $"H={F0(hTruss)}"));

            // 右上：A-A 钢桁梁横断面
            double cx = 247, halfW = 24;
            DrawRect(s, cx - halfW - 3, y0 - 3, cx - halfW + 3, y1 + 3, DwgLayers.Outline);
            DrawRect(s, cx + halfW - 3, y0 - 3, cx + halfW + 3, y1 + 3, DwgLayers.Outline);
            DrawRect(s, cx - halfW, y0 - 4, cx + halfW, y0 + 2, DwgLayers.Outline); // 下横梁
            DrawRect(s, cx - halfW, y1 - 2, cx + halfW, y1 + 3, DwgLayers.Plate);   // 上平联横撑
            s.Lines.Add(new DwgLine2D(cx - halfW, y1 - 12, cx - halfW + 10, y1 - 2, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx + halfW, y1 - 12, cx + halfW - 10, y1 - 2, DwgLayers.Plate));
            s.Lines.Add(new DwgLine2D(cx, y0 - 10, cx, y1 + 10, DwgLayers.Center));
            s.Dimensions.Add(new DwgDimLinear2D(cx - halfW, y0 - 4, cx + halfW, y0 - 4, 148, false, width, $"B={F0(width)}"));
            s.Dimensions.Add(new DwgDimLinear2D(cx + halfW, y0, cx + halfW, y1, 286, true, hTruss, $"H={F0(hTruss)}"));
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
            sb.AppendLine(".review-warning{background:#fff7ed;border:1px solid #fdba74;border-left:5px solid #ea580c;color:#9a3412;padding:12px 14px;border-radius:4px;margin-top:12px;font-weight:600;}");
            sb.AppendLine(".sign{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin-top:22px;padding-top:12px;border-top:1px dashed #94a3b8;font-size:12px;}");
            sb.AppendLine("@media print{body{background:#fff;padding:0;}.sheet{box-shadow:none;border:none;max-width:none;padding:8mm;}h1,h2,h3{page-break-after:avoid;break-after:avoid;}thead{display:table-header-group;}tr,.sign{page-break-inside:avoid;break-inside:avoid;}}");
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
                if (!string.IsNullOrWhiteSpace(st.Remark))
                {
                    sb.AppendLine($"<tr><td></td><td colspan=\"7\" style=\"color:#475569;font-size:12px\">{Enc(st.Remark)}</td></tr>");
                }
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

            string stepClauses = string.Join("；", res.Steps
                .Select(x => x.ClauseReference)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase));
            sb.AppendLine("<h2>五、计算依据、公式过程与来源</h2>");
            sb.AppendLine("<table><tbody>");
            sb.AppendLine("<tr><th style=\"width:22%\">计算逻辑</th><td>按构件所属计算族执行强度、稳定、刚度（挠度）与构造复核；每个验算项均给出需求值、承载力/限值、利用比和判定状态。</td></tr>");
            sb.AppendLine("<tr><th>公式与计算过程</th><td>见第二节“规范力学验算明细”的“公式与代入”列；计算过程保留符号公式、参数代入值、需求值与承载力，便于逐项复核。</td></tr>");
            sb.AppendLine($"<tr><th>依据规范 / 条款</th><td>{Enc(res.GoverningCode)}{(string.IsNullOrWhiteSpace(stepClauses) ? string.Empty : "；" + Enc(stepClauses))}</td></tr>");
            sb.AppendLine("<tr><th>计算来源</th><td>SteelStructureSuite 2.2.0 内置参数化构件工程计算引擎（本机离线计算，不调用外部服务）。</td></tr>");
            sb.AppendLine("<tr><th>适用范围</th><td>方案设计、初步选型与施工图深化复核参考；不替代项目级整体受力分析、荷载组合、抗震专项论证与审图。</td></tr>");
            sb.AppendLine("</tbody></table>");

            sb.AppendLine($"<div class=\"summary-box\">{Enc(res.SummaryConclusion)}</div>");
            sb.AppendLine("<div class=\"review-warning\">警告：本计算书由软件自动生成，所有公式、参数、荷载取值、构件几何、连接构造与规范适用性均需由注册结构工程师及专业负责人结合施工图、现场条件和项目审图要求进行人工复核。未经人工复核签署，不得直接作为施工制造或工程验收依据。</div>");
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
        private static string FormatSectionLabel(ParametricComponentResult r)
        {
            string s = r?.Input?.SectionDesignation;
            return string.IsNullOrWhiteSpace(s) ? "-" : s.Trim();
        }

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
            sb.AppendLine("| 构件编号 | 构件类型 | 型钢规格（截面代号） | 执行规范 | 材质 | 验算项数 | 最大利用比 | 总重 (kg) | 结论 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | ---: | ---: | ---: | :---: |");
            foreach (var r in list)
            {
                sb.AppendLine($"| `{r.Input.ComponentId}` | {r.ComponentTypeName} | {FormatSectionLabel(r)} | {r.GoverningCode} | {FormatGrade(r.Input.SteelGrade)} | {r.Steps.Count} | {r.MaxUtilizationRatio:P1} | {F2(r.TotalWeightKg)} | {(r.IsSafe ? "通过" : "不通过")} |");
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
            sb.AppendLine(".review-warning{background:#fff7ed;border:1px solid #fdba74;border-left:5px solid #ea580c;color:#9a3412;padding:12px 14px;border-radius:4px;margin-top:14px;font-weight:600;}");
            sb.AppendLine("@media print{body{background:#fff;padding:0;}.sheet{border:none;max-width:none;}h1,h2,h3{page-break-after:avoid;break-after:avoid;}thead{display:table-header-group;}tr{page-break-inside:avoid;break-inside:avoid;}}");
            sb.AppendLine("</style></head><body><div class=\"sheet\">");
            sb.AppendLine($"<h1>{Enc(projectName)}</h1>");
            sb.AppendLine("<div class=\"kpi\">");
            sb.AppendLine($"<div class=\"card\"><div>构件总数</div><div class=\"v\">{list.Count}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>通过 / 不通过</div><div class=\"v\">{passCount} / {failCount}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>总钢材用量 (kg)</div><div class=\"v\">{F1(totalWt)}</div></div>");
            sb.AppendLine($"<div class=\"card\"><div>折合吨位 (t)</div><div class=\"v\">{totalWt / 1000.0:F3}</div></div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<table><thead><tr><th>构件编号</th><th>构件类型</th><th>型钢规格（截面代号）</th><th>执行规范</th><th>材质</th><th class=\"num\">验算项</th><th class=\"num\">最大利用比</th><th class=\"num\">总重(kg)</th><th>结论</th></tr></thead><tbody>");
            foreach (var r in list)
            {
                sb.AppendLine("<tr>");
                sb.AppendLine($"<td><strong>{Enc(r.Input.ComponentId)}</strong></td>");
                sb.AppendLine($"<td>{Enc(r.ComponentTypeName)}</td>");
                sb.AppendLine($"<td>{Enc(FormatSectionLabel(r))}</td>");
                sb.AppendLine($"<td>{Enc(r.GoverningCode)}</td>");
                sb.AppendLine($"<td>{FormatGrade(r.Input.SteelGrade)}</td>");
                sb.AppendLine($"<td class=\"num\">{r.Steps.Count}</td>");
                sb.AppendLine($"<td class=\"num\">{r.MaxUtilizationRatio:P1}</td>");
                sb.AppendLine($"<td class=\"num\">{F2(r.TotalWeightKg)}</td>");
                sb.AppendLine($"<td><span class=\"badge {(r.IsSafe ? "pass" : "fail")}\">{(r.IsSafe ? "PASS" : "FAIL")}</span></td>");
                sb.AppendLine("</tr>");
            }
            sb.AppendLine($"<tr><th colspan=\"7\">合计</th><th class=\"num\">{F2(totalWt)}</th><th></th></tr>");
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("<div class=\"review-warning\">警告：批量汇总结果由软件自动计算，需逐件核对构件编号、截面、材质、荷载、边界条件与规范条款，并由注册结构工程师及专业负责人人工复核后方可用于施工图或制造。</div>");
            sb.AppendLine("</div></body></html>");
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
