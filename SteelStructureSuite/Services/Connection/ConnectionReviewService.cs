using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>
    /// 钢结构节点深化规范复核审查引擎
    /// 严格依据 GB 50017-2017、GB 51022-2015、JGJ 82-2011、GB 50661-2011、
    /// GB 55006-2021、GB 50205-2020、GB 50755-2012、JGJ 99-2015 与 16G519 执行四维审查。
    /// 纯 C# 实现，不依赖 AutoCAD / WPF 程序集，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ConnectionReviewService
    {
        private const string DomainDetailing = "构造规范复核";
        private const string DomainStrength = "承载力计算复核";
        private const string DomainSeismic = "抗震与强节点复核";
        private const string DomainFabrication = "施工与加工工艺复核";

        /// <summary>
        /// 执行节点深化全维度规范复核审查
        /// </summary>
        /// <param name="input">节点深化设计输入参数</param>
        /// <param name="calcResult">节点承载力计算结果（可选；非空时逐条复核应力比与安全储备）</param>
        /// <returns>完整规范复核结果</returns>
        public static ConnectionReviewResult Review(ConnectionDesignInput input, ConnectionCalculationResult calcResult = null)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if(input.MainSection?.HasTaperedChannel==true||input.SecondarySection?.HasTaperedChannel==true||input.MainSection?.HasRoundedTube==true||input.SecondarySection?.HasRoundedTube==true)
                throw new NotSupportedException("显式曲线截面连接需专用接触/厚度规则，禁止按平行翼缘校核或出节点。");
            if (ExtendedConnectionCalculationService.CanHandle(input.ConnectionType))
                return ExtendedConnectionReviewService.Review(input, calcResult);

            SectionProfile mainSection = input.MainSection ?? new SectionProfile
            {
                Name = "HW300x300x10x15",
                H = 300.0,
                B = 300.0,
                Tw = 10.0,
                Tf = 15.0
            };

            SectionProfile secondarySection = input.SecondarySection ?? new SectionProfile
            {
                Name = "HN400x200x8x13",
                H = 400.0,
                B = 200.0,
                Tw = 8.0,
                Tf = 13.0
            };

            bool isColumnBase = input.ConnectionType == ConnectionType.ColumnBasePlate;
            bool isAnchor = isColumnBase || input.BoltKind == BoltConnectionKind.AnchorBolt;
            int activeBoltDia = isColumnBase ? input.AnchorBoltDiameterMm : input.BoltDiameterMm;
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(activeBoltDia, 12), isAnchor);

            var findings = new List<ReviewFinding>();

            // 1. 构造规范复核
            ReviewDetailing(input, mainSection, secondarySection, bolt, calcResult, findings);

            // 2. 承载力计算复核（仅当传入 calcResult 非空时执行）
            if (calcResult != null)
            {
                ReviewCalculationSteps(input, calcResult, findings);
            }

            // 3. 抗震与强节点复核（SeismicIntensity >= 6 时触发）
            if (input.SeismicIntensity >= 6)
            {
                ReviewSeismicRequirements(input, mainSection, secondarySection, findings);
            }

            // 4. 施工与加工工艺复核
            ReviewFabricationAndErection(input, mainSection, secondarySection, bolt, calcResult, findings);

            // 汇总统计与总评
            int passCount = findings.Count(f => f.Severity == CheckSeverity.Pass);
            int warningCount = findings.Count(f => f.Severity == CheckSeverity.Warning);
            int failCount = findings.Count(f => f.Severity == CheckSeverity.Fail);

            CheckSeverity overallStatus;
            if (failCount > 0)
                overallStatus = CheckSeverity.Fail;
            else if (warningCount > 0)
                overallStatus = CheckSeverity.Warning;
            else
                overallStatus = CheckSeverity.Pass;

            var result = new ConnectionReviewResult
            {
                ConnectionId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-01" : input.ConnectionId,
                ReviewedAtUtc = DateTime.UtcNow,
                OverallStatus = overallStatus,
                PassCount = passCount,
                WarningCount = warningCount,
                FailCount = failCount,
                Findings = findings,
                ExecutiveSummary = BuildExecutiveSummary(input, mainSection, secondarySection, calcResult, findings, overallStatus, passCount, warningCount, failCount)
            };

            return result;
        }

        #region 1. 构造规范复核

        private static void ReviewDetailing(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings)
        {
            double d0 = bolt.HoleDiameterMm;
            double tOuter = GetOuterThinnerPlateThicknessMm(input, main, sec);
            bool isColumnBase = input.ConnectionType == ConnectionType.ColumnBasePlate;
            bool isCompressionDominant = input.AxialKn < -1e-6
                || input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment
                || input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment
                || input.ConnectionType == ConnectionType.BeamSpliceBolted;

            // --- DET-01: 螺栓中心距 p ---
            ReviewBoltPitch(input, bolt, d0, tOuter, isColumnBase, isCompressionDominant, findings);

            // --- DET-02: 螺栓横向距 g ---
            ReviewBoltGauge(input, main, sec, bolt, d0, tOuter, isColumnBase, isCompressionDominant, findings);

            // --- DET-03: 螺栓端距 e2 ---
            ReviewBoltEndDistance(input, d0, tOuter, isColumnBase, findings);

            // --- DET-04: 螺栓边距 e1 ---
            ReviewBoltEdgeDistance(input, d0, tOuter, isColumnBase, findings);

            // --- DET-05: 扳手施拧空间校核 ---
            ReviewWrenchClearance(input, main, sec, bolt, isColumnBase, findings);

            // --- DET-06: 孔群几何包络校核 ---
            ReviewBoltGroupEnvelope(input, main, sec, bolt, calcResult, isColumnBase, findings);

            // --- DET-07 ~ DET-09: 角焊缝焊脚尺寸上下限校核 ---
            ReviewFilletWeldSizes(input, main, sec, findings);

            // --- DET-10: 主连接板厚度与构造合理性 ---
            ReviewPlateThickness(input, main, sec, findings);

            // --- DET-11: 柱腹板加劲肋 / 端板加劲肋厚度 ---
            ReviewStiffenerThickness(input, main, sec, findings);

            // --- DET-12: 切角圆角半径与过焊孔（工艺孔）半径 ---
            ReviewCopeAndWeldAccessHole(input, main, sec, findings);
        }

        private static void ReviewBoltPitch(
            ConnectionDesignInput input,
            BoltCatalogItem bolt,
            double d0,
            double tOuter,
            bool isColumnBase,
            bool isCompressionDominant,
            List<ReviewFinding> findings)
        {
            double p = input.BoltPitchMm;
            double pMin = Math.Round(3.0 * d0, 1);
            double pMaxComp = Math.Round(Math.Min(12.0 * d0, 18.0 * tOuter), 1);
            double pMaxTens = Math.Round(Math.Min(16.0 * d0, 24.0 * tOuter), 1);
            double pMaxCode = isCompressionDominant ? pMaxComp : pMaxTens;

            if (isColumnBase)
            {
                int anchorRows = input.AnchorBoltCount >= 4 ? Math.Max(2, input.BoltRows) : 1;
                if (anchorRows <= 1)
                {
                    findings.Add(new ReviewFinding
                    {
                        FindingId = "DET-01",
                        Domain = DomainDetailing,
                        CodeClause = "GB 50017-2017 表 11.5.2 / GB 51022-2015",
                        Severity = CheckSeverity.Pass,
                        Title = "锚栓纵向中心距 p",
                        ActualValue = Fmt("单排锚栓（锚栓数={0}），p={1:0.#} mm", input.AnchorBoltCount, p),
                        RequiredValue = Fmt("多排布置时 p ≥ 3d0 = {0:0.#} mm", pMin),
                        Recommendation = "单排锚栓不涉及排间中心距，建议核对柱脚抗弯方向是否需双排对称布置。"
                    });
                    return;
                }

                double anchorMinPitch = Math.Max(pMin, 4.0 * bolt.DiameterMm);
                CheckSeverity sev = p < pMin ? CheckSeverity.Fail : (p < anchorMinPitch ? CheckSeverity.Warning : CheckSeverity.Pass);
                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-01",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 表 11.5.2 / 16G519",
                    Severity = sev,
                    Title = "柱脚锚栓纵向中心距 p",
                    ActualValue = Fmt("p = {0:0.#} mm（{1}，d0 = {2:0.#} mm）", p, bolt.Designation, d0),
                    RequiredValue = Fmt("p ≥ 3d0 = {0:0.#} mm（锚栓工程建议 ≥ 4d = {1:0.#} mm）", pMin, anchorMinPitch),
                    Recommendation = sev == CheckSeverity.Pass
                        ? "锚栓纵向间距满足规范及混凝土局部承压构造要求。"
                        : Fmt("请将锚栓纵向中心距增大至不小于 {0:0.#} mm，避免混凝土锚固锥体相互重叠削弱抗拔力。", Math.Ceiling(anchorMinPitch / 5.0) * 5.0)
                });
                return;
            }

            if (input.BoltRows <= 1)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-01",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 表 11.5.2",
                    Severity = CheckSeverity.Pass,
                    Title = "螺栓顺力方向中心距 p",
                    ActualValue = Fmt("单排螺栓（BoltRows = {0}）", input.BoltRows),
                    RequiredValue = Fmt("多排布置时最小 3d0 = {0:0.#} mm，最大 {1:0.#} mm", pMin, pMaxCode),
                    Recommendation = "单排螺栓布置不涉及行距限制；主要受力节点建议核实单排螺栓抗剪/抗扭稳定性。"
                });
                return;
            }

            CheckSeverity pitchSeverity;
            string pitchRec;
            string modeLabel = isCompressionDominant ? "受压/弯矩区" : "受拉区";

            if (p < pMin)
            {
                pitchSeverity = CheckSeverity.Fail;
                pitchRec = Fmt("螺栓中心距 p={0:0.#} mm 小于最小容许值 3d0={1:0.#} mm，易造成板件孔间撕裂且难以施拧；请将 p 调大至 {2:0.#} mm 以上。",
                    p, pMin, Math.Ceiling(pMin / 5.0) * 5.0);
            }
            else if (p > pMaxCode)
            {
                pitchSeverity = CheckSeverity.Fail;
                pitchRec = Fmt("螺栓中心距 p={0:0.#} mm 超出{1}最大容许值 {2:0.#} mm，板件间易产生局部鼓曲或张口锈蚀；请缩小 p 至 {3:0.#} mm 以内或增厚外层较薄板件（当前 t={4:0.#} mm）。",
                    p, modeLabel, pMaxCode, Math.Floor(pMaxCode / 5.0) * 5.0, tOuter);
            }
            else if (p > 150.0)
            {
                pitchSeverity = CheckSeverity.Warning;
                pitchRec = Fmt("螺栓中心距 p={0:0.#} mm 虽满足表 11.5.2 上限 {1:0.#} mm，但超过常用紧凑限值 150 mm，建议优化孔群排布使 p ≤ 150 mm 以减少板件翘曲与节点尺寸。",
                    p, pMaxCode);
            }
            else
            {
                pitchSeverity = CheckSeverity.Pass;
                pitchRec = "螺栓中心距 p 处于规范容许区间，传力均匀且构造紧凑。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = pitchSeverity,
                Title = "螺栓中心距 p（顺力/竖向间距）",
                ActualValue = Fmt("p = {0:0.#} mm（{1}，d0 = {2:0.#} mm，外层较薄板厚 t = {3:0.#} mm）", p, bolt.Designation, d0, tOuter),
                RequiredValue = Fmt("最小 3d0 = {0:0.#} mm；{1}最大 {2:0.#} mm（受压 min(12d0,18t)={3:0.#} / 受拉 min(16d0,24t)={4:0.#}，宜 ≤ 150 mm）",
                    pMin, modeLabel, pMaxCode, pMaxComp, pMaxTens),
                Recommendation = pitchRec
            });
        }

        private static void ReviewBoltGauge(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            double d0,
            double tOuter,
            bool isColumnBase,
            bool isCompressionDominant,
            List<ReviewFinding> findings)
        {
            double g = input.BoltGaugeMm;
            double gMin = Math.Round(3.0 * d0, 1);
            double gMaxComp = Math.Round(Math.Min(12.0 * d0, 18.0 * tOuter), 1);
            double gMaxTens = Math.Round(Math.Min(16.0 * d0, 24.0 * tOuter), 1);
            double gMaxCode = isCompressionDominant ? gMaxComp : gMaxTens;

            if (!isColumnBase && input.BoltColumns <= 1)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-02",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 表 11.5.2",
                    Severity = CheckSeverity.Pass,
                    Title = "螺栓横向距 g",
                    ActualValue = Fmt("单列螺栓（BoltColumns = {0}）", input.BoltColumns),
                    RequiredValue = Fmt("多列布置时最小 3d0 = {0:0.#} mm，最大 {1:0.#} mm", gMin, gMaxCode),
                    Recommendation = "单列布置无横向列距约束，满足构造要求。"
                });
                return;
            }

            if (isColumnBase)
            {
                double minAcrossCol = Math.Max(gMin, main.B + 2.0 * bolt.WrenchClearanceMm);
                CheckSeverity sev = g < gMin ? CheckSeverity.Fail : CheckSeverity.Pass;
                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-02",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 表 11.5.2 / 16G519",
                    Severity = sev,
                    Title = "柱脚锚栓横向距 g",
                    ActualValue = Fmt("g = {0:0.#} mm（柱宽 B = {1:0.#} mm，d0 = {2:0.#} mm）", g, main.B, d0),
                    RequiredValue = Fmt("g ≥ 3d0 = {0:0.#} mm（若跨柱翼缘外侧布置，建议 g ≥ {1:0.#} mm）", gMin, minAcrossCol),
                    Recommendation = sev == CheckSeverity.Pass
                        ? "柱脚锚栓横向距满足最小孔距要求。"
                        : Fmt("锚栓横向距小于 3d0，请调大至 ≥ {0:0.#} mm。", Math.Ceiling(gMin / 5.0) * 5.0)
                });
                return;
            }

            CheckSeverity gaugeSeverity;
            string gaugeRec;

            if (g < gMin)
            {
                gaugeSeverity = CheckSeverity.Fail;
                gaugeRec = Fmt("螺栓横向距 g={0:0.#} mm 小于最小容许值 3d0={1:0.#} mm，请将 g 增大至不小于 {2:0.#} mm。",
                    g, gMin, Math.Ceiling(gMin / 5.0) * 5.0);
            }
            else if (g > gMaxCode)
            {
                // 对于梁柱端板刚接，两列螺栓跨梁腹板布置，若超出 18t 但不超过 24t 且未超 200mm 给警告
                if (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment && g <= Math.Max(gMaxTens, 200.0))
                {
                    gaugeSeverity = CheckSeverity.Warning;
                    gaugeRec = Fmt("端板螺栓横向距 g={0:0.#} mm 超出受压限值 {1:0.#} mm，端板弯曲撬力增大，建议适当缩小 g 或增厚端板并设置端板加劲肋。",
                        g, gMaxCode);
                }
                else
                {
                    gaugeSeverity = CheckSeverity.Fail;
                    gaugeRec = Fmt("螺栓横向距 g={0:0.#} mm 超出最大容许值 {1:0.#} mm，板件间贴合不严密；请缩小 g 至 {2:0.#} mm 以内或增大外层板厚（当前 t={3:0.#} mm）。",
                        g, gMaxCode, Math.Floor(gMaxCode / 5.0) * 5.0, tOuter);
                }
            }
            else if (g > 150.0 && input.ConnectionType != ConnectionType.BeamColumnEndPlateMoment && input.ConnectionType != ConnectionType.BeamSpliceBolted)
            {
                gaugeSeverity = CheckSeverity.Warning;
                gaugeRec = Fmt("螺栓横向距 g={0:0.#} mm 偏大（> 150 mm），建议紧凑布置以提高连接板刚度。", g);
            }
            else
            {
                gaugeSeverity = CheckSeverity.Pass;
                gaugeRec = "螺栓横向距 g 满足 GB 50017-2017 表 11.5.2 容许范围要求。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = gaugeSeverity,
                Title = "螺栓横向距 g（垂直受力方向间距）",
                ActualValue = Fmt("g = {0:0.#} mm（{1}，d0 = {2:0.#} mm，外层较薄板厚 t = {3:0.#} mm）", g, bolt.Designation, d0, tOuter),
                RequiredValue = Fmt("最小 3d0 = {0:0.#} mm；最大 {1:0.#} mm（受压 min(12d0,18t)={2:0.#} / 受拉 min(16d0,24t)={3:0.#}）",
                    gMin, gMaxCode, gMaxComp, gMaxTens),
                Recommendation = gaugeRec
            });
        }

        private static void ReviewBoltEndDistance(
            ConnectionDesignInput input,
            double d0,
            double tOuter,
            bool isColumnBase,
            List<ReviewFinding> findings)
        {
            double e2 = input.EndDistanceMm;
            double minFactor = input.IsShearedEdge ? 2.0 : 1.5;
            double e2Min = Math.Round(minFactor * d0, 1);
            double e2Max = Math.Round(Math.Min(4.0 * d0, 8.0 * tOuter), 1);
            string edgeTypeText = input.IsShearedEdge ? "剪切/手工气割边（≥2.0d0）" : "轧制/自动气割边（≥1.5d0）";

            CheckSeverity sev;
            string rec;
            if (e2 < e2Min)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("端距 e2={0:0.#} mm 小于{1}最小容许值 {2:0.#} mm，板端易冲剪撕裂；请将 e2 增大至 ≥ {3:0.#} mm（或改用自动气割/锯切边后核实）。",
                    e2, edgeTypeText, e2Min, Math.Ceiling(e2Min / 5.0) * 5.0);
            }
            else if (e2 > e2Max)
            {
                sev = isColumnBase ? CheckSeverity.Warning : CheckSeverity.Fail;
                rec = Fmt("端距 e2={0:0.#} mm 超出最大容许值 min(4d0, 8t)={1:0.#} mm，板端易翘曲进水锈蚀；请减小端距至 ≤ {2:0.#} mm 或增厚外层板件。",
                    e2, e2Max, Math.Floor(e2Max / 5.0) * 5.0);
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = "螺栓端距 e2 满足规范最小抗冲剪与最大防翘曲要求。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-03",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = sev,
                Title = "螺栓端距 e2（顺力方向至板端距离）",
                ActualValue = Fmt("e2 = {0:0.#} mm（{1}，d0 = {2:0.#} mm，t = {3:0.#} mm）", e2, edgeTypeText, d0, tOuter),
                RequiredValue = Fmt("最小 {0:0.#}d0 = {1:0.#} mm；最大 min(4d0, 8t) = {2:0.#} mm", minFactor, e2Min, e2Max),
                Recommendation = rec
            });
        }

        private static void ReviewBoltEdgeDistance(
            ConnectionDesignInput input,
            double d0,
            double tOuter,
            bool isColumnBase,
            List<ReviewFinding> findings)
        {
            double e1 = input.EdgeDistanceMm;
            double e1Min = Math.Round(1.5 * d0, 1);
            double e1Max = Math.Round(Math.Min(4.0 * d0, 8.0 * tOuter), 1);

            CheckSeverity sev;
            string rec;
            if (e1 < e1Min)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("边距 e1={0:0.#} mm 小于最小容许值 1.5d0={1:0.#} mm，存在板边撕裂风险；请增大边距至 ≥ {2:0.#} mm 并同步核对板宽。",
                    e1, e1Min, Math.Ceiling(e1Min / 5.0) * 5.0);
            }
            else if (e1 > e1Max)
            {
                sev = isColumnBase ? CheckSeverity.Warning : CheckSeverity.Fail;
                rec = Fmt("边距 e1={0:0.#} mm 超出最大容许值 min(4d0, 8t)={1:0.#} mm，板边悬挑过大易翘曲锈蚀；请缩小边距至 ≤ {2:0.#} mm。",
                    e1, e1Max, Math.Floor(e1Max / 5.0) * 5.0);
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = "螺栓边距 e1 满足 GB 50017-2017 表 11.5.2 构造要求。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-04",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = sev,
                Title = "螺栓边距 e1（垂直受力方向至板边距离）",
                ActualValue = Fmt("e1 = {0:0.#} mm（d0 = {1:0.#} mm，外层较薄板厚 t = {2:0.#} mm）", e1, d0, tOuter),
                RequiredValue = Fmt("最小 1.5d0 = {0:0.#} mm；最大 min(4d0, 8t) = {1:0.#} mm", e1Min, e1Max),
                Recommendation = rec
            });
        }

        private static void ReviewWrenchClearance(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            bool isColumnBase,
            List<ReviewFinding> findings)
        {
            double reqClear = bolt.WrenchClearanceMm;
            double actualClear;
            string positionDesc;
            double weldAllowance = input.WebFilletLegMm;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                {
                    double clearToWeb = (input.BoltGaugeMm - sec.Tw) * 0.5;
                    double clearToFlange = double.MaxValue;
                    if (input.IsExtendedEndPlate)
                    {
                        double minExt = Math.Min(input.EndPlateTopExtensionMm, input.EndPlateBottomExtensionMm);
                        clearToFlange = minExt - input.EndDistanceMm;
                    }
                    else if (input.BoltRows >= 2)
                    {
                        double boltSpan = (input.BoltRows - 1) * input.BoltPitchMm;
                        clearToFlange = (sec.H - 2.0 * sec.Tf - boltSpan) * 0.5;
                    }

                    if (clearToFlange < clearToWeb)
                    {
                        actualClear = clearToFlange;
                        positionDesc = "螺栓中心至梁翼缘表面净距";
                        weldAllowance = input.IsFlangeFullPenetrationWeld ? 4.0 : input.FlangeFilletLegMm;
                    }
                    else
                    {
                        actualClear = clearToWeb;
                        positionDesc = Fmt("螺栓中心至梁腹板表面净距（(g - tw)/2 = ({0:0.#} - {1:0.#})/2）", input.BoltGaugeMm, sec.Tw);
                        weldAllowance = input.WebFilletLegMm;
                    }
                    break;
                }

                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                {
                    // 首列螺栓至主构件面距离（安装间隙 + 端距/边距），以及上下最外排螺栓至次梁翼缘净距
                    double clearToMainFace = input.EndClearanceMm + input.EndDistanceMm;
                    double topCopeDrop = input.HasTopCope ? input.TopCopeDepthMm : sec.Tf;
                    double botCopeRise = input.HasBottomCope ? input.BottomCopeDepthMm : sec.Tf;
                    double usableWebH = sec.H - topCopeDrop - botCopeRise;
                    double boltGroupH = Math.Max(0, input.BoltRows - 1) * input.BoltPitchMm;
                    double clearToBeamFlange = (usableWebH - boltGroupH) * 0.5;

                    if (clearToBeamFlange < clearToMainFace)
                    {
                        actualClear = clearToBeamFlange;
                        positionDesc = "最外排螺栓中心至梁翼缘/切角边净距";
                    }
                    else
                    {
                        actualClear = clearToMainFace;
                        positionDesc = "首列螺栓中心至主构件腹板/翼缘面净距";
                    }
                    break;
                }

                case ConnectionType.BeamSpliceBolted:
                {
                    double clearToWeb = (input.BoltGaugeMm - sec.Tw) * 0.5;
                    double boltGroupH = Math.Max(0, input.BoltRows - 1) * input.BoltPitchMm;
                    double clearToFlange = (sec.H - 2.0 * sec.Tf - boltGroupH) * 0.5;
                    if (clearToFlange < clearToWeb)
                    {
                        actualClear = clearToFlange;
                        positionDesc = "腹板拼接外排螺栓中心至梁翼缘净距";
                    }
                    else
                    {
                        actualClear = clearToWeb;
                        positionDesc = "翼缘拼接螺栓中心至梁腹板表面净距";
                    }
                    break;
                }

                case ConnectionType.BraceGussetPlate:
                {
                    actualClear = Math.Min(input.EdgeDistanceMm, input.BoltColumns > 1 ? input.BoltGaugeMm * 0.5 : input.EdgeDistanceMm);
                    positionDesc = "支撑螺栓中心至肢背/焊趾净距";
                    break;
                }

                case ConnectionType.ColumnBasePlate:
                default:
                {
                    // 锚栓一般布置于柱截面外侧（翼缘外侧或腹板两侧）
                    double clearOutsideB = (input.BoltGaugeMm - main.B) * 0.5;
                    double clearOutsideH = (input.BoltPitchMm - main.H) * 0.5;
                    double clearToWebInside = (input.BoltGaugeMm - main.Tw) * 0.5;

                    if (clearOutsideB >= 0 || clearOutsideH >= 0)
                    {
                        actualClear = Math.Max(clearOutsideB, clearOutsideH);
                        positionDesc = "锚栓中心至柱外轮廓表面净距";
                    }
                    else
                    {
                        actualClear = clearToWebInside;
                        positionDesc = "柱内侧锚栓中心至柱腹板表面净距";
                    }
                    weldAllowance = input.FlangeFilletLegMm;
                    break;
                }
            }

            double recommendedWithWeld = reqClear + Math.Max(0.0, weldAllowance);
            CheckSeverity sev;
            string rec;

            if (actualClear < reqClear)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("{0}仅 {1:0.#} mm，小于 {2} 螺栓最小扳手施拧空间 {3:0.#} mm，电动/扭矩扳手套筒将与构件打架无法终拧！请增大横向距 g、端板外伸量或调整孔群位置使净距 ≥ {4:0.#} mm。",
                    positionDesc, actualClear, bolt.Designation, reqClear, Math.Ceiling(recommendedWithWeld / 5.0) * 5.0);
            }
            else if (actualClear < recommendedWithWeld)
            {
                sev = CheckSeverity.Warning;
                rec = Fmt("{0}为 {1:0.#} mm，满足基本扳手空间 {2:0.#} mm，但扣除焊脚/圆角（约 {3:0.#} mm）后余量偏紧，建议增加至 ≥ {4:0.#} mm 以方便现场高强螺栓电动扳手作业。",
                    positionDesc, actualClear, reqClear, weldAllowance, Math.Ceiling(recommendedWithWeld / 5.0) * 5.0);
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = Fmt("{0}满足 {1} 螺栓电动/手动扳手施拧空间要求，无打架干涉风险。", positionDesc, bolt.Designation);
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-05",
                Domain = DomainDetailing,
                CodeClause = "JGJ 82-2011 第 5.3.1 条 / 16G519",
                Severity = sev,
                Title = "扳手施拧空间与防干涉校核",
                ActualValue = Fmt("{0} = {1:0.#} mm（{2}，扳手套筒半径需求 = {3:0.#} mm）", positionDesc, actualClear, bolt.Designation, reqClear),
                RequiredValue = Fmt("净距 ≥ WrenchClearance = {0:0.#} mm（含焊脚余量建议 ≥ {1:0.#} mm）", reqClear, recommendedWithWeld),
                Recommendation = rec
            });
        }

        private static void ReviewBoltGroupEnvelope(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            ConnectionCalculationResult calcResult,
            bool isColumnBase,
            List<ReviewFinding> findings)
        {
            int rows = Math.Max(1, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);

            if (isColumnBase && input.AnchorBoltCount >= 2)
            {
                cols = Math.Max(2, cols);
                rows = Math.Max(1, (int)Math.Ceiling((double)input.AnchorBoltCount / cols));
            }

            double reqWidth = (cols - 1) * input.BoltGaugeMm + 2.0 * input.EdgeDistanceMm;
            double reqHeight = (rows - 1) * input.BoltPitchMm + 2.0 * input.EndDistanceMm;

            bool widthOk = input.PlateWidthMm + 1e-6 >= reqWidth;
            bool heightOk = input.PlateHeightMm + 1e-6 >= reqHeight;

            // 额外校核：端板刚接时板高应包络梁高及外伸段；剪力板高不应撞击次梁翼缘
            bool extraClash = false;
            string extraNote = string.Empty;

            if (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment)
            {
                double reqEndPlateH = sec.H + (input.IsExtendedEndPlate ? (input.EndPlateTopExtensionMm + input.EndPlateBottomExtensionMm) : 0.0);
                if (input.PlateHeightMm + 1e-6 < reqEndPlateH)
                {
                    extraClash = true;
                    extraNote = Fmt("端板总高 {0:0.#} mm 小于梁高与外伸段之和 {1:0.#} mm。", input.PlateHeightMm, reqEndPlateH);
                }
            }
            else if (input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment || input.ConnectionType == ConnectionType.BeamToBeamShearPlate)
            {
                double maxClearWebH = sec.H - 2.0 * sec.Tf - 10.0;
                if (input.PlateHeightMm > maxClearWebH + 1e-6)
                {
                    extraClash = true;
                    extraNote = Fmt("剪力板高度 {0:0.#} mm 超出梁腹板净高（预留焊脚/圆角后约 {1:0.#} mm），将与梁翼缘根部碰撞。", input.PlateHeightMm, maxClearWebH);
                }
            }

            // 若计算结果已生成零件孔位，补充逐孔坐标包络校验
            bool holeCoordOverflow = false;
            string holeOverflowDetail = string.Empty;
            if (calcResult != null && calcResult.PlateParts != null)
            {
                foreach (ConnectionPlatePart part in calcResult.PlateParts)
                {
                    if (part == null || part.Holes == null || part.Holes.Count == 0)
                        continue;

                    bool usesCenteredCoords = part.Holes.Any(h => h.X < -1e-6 || h.Y < -1e-6);
                    double minX = usesCenteredCoords ? -part.WidthMm * 0.5 : 0.0;
                    double maxX = usesCenteredCoords ? part.WidthMm * 0.5 : part.WidthMm;
                    double minY = usesCenteredCoords ? -part.LengthMm * 0.5 : 0.0;
                    double maxY = usesCenteredCoords ? part.LengthMm * 0.5 : part.LengthMm;

                    foreach (BoltHole2D hole in part.Holes)
                    {
                        double r = (hole.DiameterMm > 0 ? hole.DiameterMm : bolt.HoleDiameterMm) * 0.5;
                        if (hole.X - r < minX - 1e-6 || hole.X + r > maxX + 1e-6 ||
                            hole.Y - r < minY - 1e-6 || hole.Y + r > maxY + 1e-6)
                        {
                            holeCoordOverflow = true;
                            holeOverflowDetail = Fmt("零件 {0}({1:0.#}×{2:0.#}) 存在越界孔位 ({3:0.#}, {4:0.#})。",
                                part.PartMark, part.WidthMm, part.LengthMm, hole.X, hole.Y);
                            break;
                        }
                    }

                    if (holeCoordOverflow)
                        break;
                }
            }

            CheckSeverity sev;
            string rec;
            if (!widthOk || !heightOk || holeCoordOverflow)
            {
                sev = CheckSeverity.Fail;
                var sb = new StringBuilder();
                if (!widthOk)
                    sb.AppendFormat(CultureInfo.InvariantCulture, "板宽不足（缺口 {0:0.#} mm），请将板宽增大至 ≥ {1:0.#} mm；",
                        reqWidth - input.PlateWidthMm, Math.Ceiling(reqWidth / 5.0) * 5.0);
                if (!heightOk)
                    sb.AppendFormat(CultureInfo.InvariantCulture, "板高不足（缺口 {0:0.#} mm），请将板高增大至 ≥ {1:0.#} mm；",
                        reqHeight - input.PlateHeightMm, Math.Ceiling(reqHeight / 5.0) * 5.0);
                if (holeCoordOverflow)
                    sb.Append(holeOverflowDetail);
                if (extraClash)
                    sb.Append(extraNote);
                rec = sb.ToString().TrimEnd('；') + "。";
            }
            else if (extraClash)
            {
                sev = CheckSeverity.Warning;
                rec = extraNote + "请复核连接板与主次构件翼缘/外伸段的装配几何关系。";
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = "所有螺栓孔位及边距、端距均完整落在主连接板轮廓之内，无越界冲突。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-06",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 11.5.2 条 / 16G519",
                Severity = sev,
                Title = "孔群几何包络与连接板尺寸校核",
                ActualValue = Fmt("板件尺寸 {0:0.#} × {1:0.#} mm（{2}排 × {3}列，p={4:0.#}，g={5:0.#}，e1={6:0.#}，e2={7:0.#}）",
                    input.PlateWidthMm, input.PlateHeightMm, rows, cols, input.BoltPitchMm, input.BoltGaugeMm, input.EdgeDistanceMm, input.EndDistanceMm),
                RequiredValue = Fmt("所需最小包络尺寸 {0:0.#} × {1:0.#} mm", reqWidth, reqHeight),
                Recommendation = rec
            });
        }

        private static void ReviewFilletWeldSizes(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            // 1) 主连接板 / 腹板角焊缝（所有带焊接的连接均校核，纯螺栓拼接仅在 WebFilletLegMm > 0 时校核）
            if (input.ConnectionType != ConnectionType.BeamSpliceBolted)
            {
                double t1;
                double t2;
                string weldDesc;

                switch (input.ConnectionType)
                {
                    case ConnectionType.BeamColumnEndPlateMoment:
                        t1 = sec.Tw;
                        t2 = input.PlateThicknessMm;
                        weldDesc = "梁腹板与端板连接角焊缝";
                        break;
                    case ConnectionType.BeamColumnWeldedBoltedMoment:
                        t1 = input.PlateThicknessMm;
                        t2 = main.Tf;
                        weldDesc = "剪力板与柱翼缘连接角焊缝";
                        break;
                    case ConnectionType.BeamToBeamShearPlate:
                        t1 = input.PlateThicknessMm;
                        t2 = main.Tw;
                        weldDesc = "剪力板与主梁腹板连接角焊缝";
                        break;
                    case ConnectionType.BraceGussetPlate:
                        t1 = input.PlateThicknessMm;
                        t2 = main.Tf;
                        weldDesc = "节点板与主构件连接角焊缝";
                        break;
                    case ConnectionType.ColumnBasePlate:
                        t1 = main.Tw;
                        t2 = input.PlateThicknessMm;
                        weldDesc = "柱腹板与柱脚底板连接角焊缝";
                        break;
                    default:
                        t1 = sec.Tw;
                        t2 = input.PlateThicknessMm;
                        weldDesc = "腹板连接角焊缝";
                        break;
                }

                AddFilletWeldFinding("DET-07", weldDesc, input.WebFilletLegMm, t1, t2, findings);
            }

            // 2) 翼缘角焊缝（非全熔透对接焊，或柱脚柱翼缘与底板角焊缝）
            bool checkFlangeFillet = input.ConnectionType == ConnectionType.ColumnBasePlate
                || (!input.IsFlangeFullPenetrationWeld &&
                    (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment
                     || input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment));

            if (checkFlangeFillet)
            {
                double tFlange = input.ConnectionType == ConnectionType.ColumnBasePlate ? main.Tf : sec.Tf;
                string desc = input.ConnectionType == ConnectionType.ColumnBasePlate
                    ? "柱翼缘与柱脚底板连接角焊缝"
                    : "梁翼缘与端板/柱翼缘连接角焊缝";
                AddFilletWeldFinding("DET-08", desc, input.FlangeFilletLegMm, tFlange, input.PlateThicknessMm, findings);
            }

            // 3) 加劲肋角焊缝
            if (input.HasColumnWebStiffener || input.HasEndPlateStiffener)
            {
                double tStiff = input.HasColumnWebStiffener ? input.ColumnStiffenerThicknessMm : input.EndPlateStiffenerThicknessMm;
                double tHost = input.ConnectionType == ConnectionType.ColumnBasePlate
                    ? input.PlateThicknessMm
                    : (input.HasColumnWebStiffener ? main.Tw : input.PlateThicknessMm);
                AddFilletWeldFinding("DET-09", "加劲肋连接角焊缝", input.StiffenerFilletLegMm, tStiff, tHost, findings);
            }
        }

        private static void AddFilletWeldFinding(
            string findingId,
            string weldTitle,
            double hf,
            double tA,
            double tB,
            List<ReviewFinding> findings)
        {
            double tMax = Math.Max(tA, tB);
            double tMin = Math.Min(tA, tB);
            // GB 50017-2017 第 11.3.5 条：hf,min = 1.5*sqrt(t_max)，对较薄板件不大于 t_min；hf,max <= 1.2*t_min
            double hfMinRaw = Math.Round(1.5 * Math.Sqrt(Math.Max(tMax, 1.0)), 1);
            double hfMax = Math.Round(1.2 * Math.Max(tMin, 1.0), 1);
            double hfMinEff = Math.Min(hfMinRaw, hfMax);

            CheckSeverity sev;
            string rec;
            if (hf < hfMinEff - 1e-6)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("焊脚尺寸 hf={0:0.#} mm 小于规范下限 1.5√tmax={1:0.#} mm，焊缝冷却过快易产生冷裂纹；请增大焊脚至 ≥ {2:0.#} mm。",
                    hf, hfMinEff, Math.Ceiling(hfMinEff));
            }
            else if (hf > hfMax + 1e-6)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("焊脚尺寸 hf={0:0.#} mm 超出规范上限 1.2tmin={1:0.#} mm，易导致较薄板件（{2:0.#} mm）过热烧穿与焊接变形增大；请将 hf 减小至 ≤ {3:0.#} mm。",
                    hf, hfMax, tMin, Math.Floor(hfMax));
            }
            else if (hf < 4.0 && tMax >= 4.0)
            {
                sev = CheckSeverity.Warning;
                rec = "焊脚尺寸小于 4 mm，一般承重钢结构角焊缝建议 hf ≥ 4 mm。";
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = "角焊缝焊脚尺寸处于规范上下限区间内，焊接工艺与热输入合理。";
            }

            findings.Add(new ReviewFinding
            {
                FindingId = findingId,
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 11.3.5 条",
                Severity = sev,
                Title = weldTitle + "焊脚尺寸校核",
                ActualValue = Fmt("hf = {0:0.#} mm（连接板厚 t1={1:0.#} mm，t2={2:0.#} mm）", hf, tA, tB),
                RequiredValue = Fmt("下限 hf,min = 1.5√tmax = {0:0.#} mm；上限 hf,max = 1.2tmin = {1:0.#} mm", hfMinEff, hfMax),
                Recommendation = rec
            });
        }

        private static void ReviewPlateThickness(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            CheckSeverity sev = CheckSeverity.Pass;
            string title;
            string clause;
            string required;
            string rec;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                {
                    title = "刚接端板厚度构造校核";
                    clause = "GB 51022-2015 第 10.2.9 条 / 16G519";
                    double recMin = Math.Max(16.0, sec.Tf);
                    required = Fmt("端板厚 tp ≥ 16 mm 且不宜小于梁翼缘厚 tf = {0:0.#} mm（建议 ≥ {1:0.#} mm）", sec.Tf, recMin);

                    if (tp < 16.0 - 1e-6)
                    {
                        sev = CheckSeverity.Fail;
                        rec = Fmt("刚接端板厚度 {0:0.#} mm 小于规范最小限值 16 mm，易产生过大端板弯曲变形及撬力；请增厚至 ≥ {1:0.#} mm。", tp, recMin);
                    }
                    else if (tp < sec.Tf - 1e-6)
                    {
                        sev = CheckSeverity.Warning;
                        rec = Fmt("端板厚度 {0:0.#} mm 虽 ≥ 16 mm，但小于梁翼缘厚度 {1:0.#} mm，建议增厚至 ≥ {2:0.#} mm 以保证节点刚度与传力可靠。", tp, sec.Tf, Math.Ceiling(sec.Tf / 2.0) * 2.0);
                    }
                    else
                    {
                        rec = "端板厚度满足最小 16 mm 且不小于梁翼缘厚度的刚接构造要求。";
                    }
                    break;
                }

                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                {
                    title = "腹板剪力板厚度构造校核";
                    clause = "GB 50017-2017 第 11.5 节 / 16G519";
                    double reqMin = Math.Max(6.0, sec.Tw);
                    required = Fmt("剪力板厚 tp ≥ 6 mm 且 tp ≥ 梁腹板厚 tw = {0:0.#} mm（即 ≥ {1:0.#} mm）", sec.Tw, reqMin);

                    if (tp < reqMin - 1e-6)
                    {
                        sev = CheckSeverity.Fail;
                        rec = Fmt("剪力板厚度 {0:0.#} mm 不足（要求 ≥ max(6, tw) = {1:0.#} mm），请将剪力板厚度增大至 ≥ {2:0.#} mm。", tp, reqMin, Math.Ceiling(reqMin / 2.0) * 2.0);
                    }
                    else
                    {
                        rec = "剪力板厚度满足不小于 6 mm 且不小于梁腹板厚度的构造要求。";
                    }
                    break;
                }

                case ConnectionType.BraceGussetPlate:
                {
                    title = "支撑节点板厚度构造校核";
                    clause = "GB 50017-2017 第 12.6.1 条 / 16G519";
                    required = Fmt("节点板厚 tp ≥ 8 mm（且不宜小于支撑肢/腹板厚 {0:0.#} mm）", sec.Tw);

                    if (tp < 8.0 - 1e-6)
                    {
                        sev = CheckSeverity.Fail;
                        rec = Fmt("支撑节点板厚度 {0:0.#} mm 小于最小构造厚度 8 mm，平面外稳定性不足；请增厚至 ≥ {1:0.#} mm。", tp, Math.Max(8.0, Math.Ceiling(sec.Tw / 2.0) * 2.0));
                    }
                    else if (tp < sec.Tw - 1e-6)
                    {
                        sev = CheckSeverity.Warning;
                        rec = Fmt("节点板厚度 {0:0.#} mm 小于支撑腹板/肢厚 {1:0.#} mm，建议增厚至 ≥ {1:0.#} mm 并复核惠特莫尔有效宽度稳定性。", tp, sec.Tw);
                    }
                    else
                    {
                        rec = "支撑节点板厚度满足最小 8 mm 及与支撑构件匹配的构造要求。";
                    }
                    break;
                }

                case ConnectionType.BeamSpliceBolted:
                {
                    title = "梁拼接板厚度构造校核";
                    clause = "GB 50017-2017 第 11.5 节 / 16G519";
                    double webSpliceReq = Math.Max(6.0, sec.Tw * 0.5);
                    double flgSpliceReq = Math.Max(8.0, sec.Tf * 0.6);
                    required = Fmt("双面腹板拼接板单侧厚 ≥ max(6, 0.5tw) = {0:0.#} mm；翼缘拼接板厚 ≥ max(8, 0.6tf) = {1:0.#} mm", webSpliceReq, flgSpliceReq);

                    if (tp < webSpliceReq - 1e-6 || input.FlangeSplicePlateThicknessMm < flgSpliceReq - 1e-6)
                    {
                        sev = CheckSeverity.Fail;
                        rec = Fmt("拼接板厚度偏薄（当前腹板拼接板 {0:0.#} mm、翼缘拼接板 {1:0.#} mm），请确保腹板拼接板 ≥ {2:0.#} mm 且翼缘拼接板 ≥ {3:0.#} mm。",
                            tp, input.FlangeSplicePlateThicknessMm, Math.Ceiling(webSpliceReq / 2.0) * 2.0, Math.Ceiling(flgSpliceReq / 2.0) * 2.0);
                    }
                    else
                    {
                        rec = "腹板与翼缘拼接板厚度均满足等强拼接最小板厚构造要求。";
                    }
                    break;
                }

                case ConnectionType.ColumnBasePlate:
                default:
                {
                    title = "柱脚底板厚度构造校核";
                    clause = "GB 51022-2015 第 10.2.15 条 / 16G519";
                    required = "外露式柱脚底板厚度 tp ≥ 16 mm（重型柱脚宜 ≥ 20 mm）";

                    if (tp < 16.0 - 1e-6)
                    {
                        sev = CheckSeverity.Fail;
                        rec = Fmt("柱脚底板厚度 {0:0.#} mm 小于最小构造厚度 16 mm，底板抗弯刚度不足易产生不均匀压应力；请增厚至 ≥ 16 mm（或增设加劲靴板）。", tp);
                    }
                    else
                    {
                        rec = "柱脚底板厚度满足不小于 16 mm 的构造要求。";
                    }
                    break;
                }
            }

            string actualStr = input.ConnectionType == ConnectionType.BeamSpliceBolted
                ? Fmt("腹板拼接板 tp = {0:0.#} mm，翼缘拼接板 tfp = {1:0.#} mm", tp, input.FlangeSplicePlateThicknessMm)
                : Fmt("主连接板厚 tp = {0:0.#} mm", tp);

            findings.Add(new ReviewFinding
            {
                FindingId = "DET-10",
                Domain = DomainDetailing,
                CodeClause = clause,
                Severity = sev,
                Title = title,
                ActualValue = actualStr,
                RequiredValue = required,
                Recommendation = rec
            });
        }

        private static void ReviewStiffenerThickness(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            if (input.HasColumnWebStiffener)
            {
                bool isColumnBase = input.ConnectionType == ConnectionType.ColumnBasePlate;
                double reqStiff = isColumnBase ? Math.Max(10.0, main.Tw) : sec.Tf;
                double ts = input.ColumnStiffenerThicknessMm;

                CheckSeverity sev = ts < reqStiff - 1e-6 ? CheckSeverity.Fail : CheckSeverity.Pass;
                string title = isColumnBase ? "柱脚加劲肋厚度构造校核" : "柱腹板横向加劲肋厚度校核";
                string reqDesc = isColumnBase
                    ? Fmt("柱脚加劲肋厚度 ts ≥ max(10, 柱腹板厚 tw) = {0:0.#} mm", reqStiff)
                    : Fmt("柱腹板加劲肋厚度 ts ≥ 梁翼缘厚 tf = {0:0.#} mm", reqStiff);
                string rec = sev == CheckSeverity.Pass
                    ? "加劲肋厚度满足传力与局部稳定构造要求。"
                    : Fmt("当前加劲肋厚度 {0:0.#} mm 小于要求值 {1:0.#} mm，请增厚至 ≥ {2:0.#} mm 以保证翼缘压力有效传递。", ts, reqStiff, Math.Ceiling(reqStiff / 2.0) * 2.0);

                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-11",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 第 12.3.3 条 / 16G519",
                    Severity = sev,
                    Title = title,
                    ActualValue = Fmt("加劲肋厚度 ts = {0:0.#} mm", ts),
                    RequiredValue = reqDesc,
                    Recommendation = rec
                });
            }
        }

        private static void ReviewCopeAndWeldAccessHole(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            // 切角圆角半径校核
            if (input.HasTopCope || input.HasBottomCope)
            {
                double rCope = input.CopeFilletRadiusMm;
                CheckSeverity sev;
                string rec;

                if (rCope < 10.0 - 1e-6)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("切角转角圆角半径 R={0:0.#} mm 小于最小限值 10 mm，尖角处应力集中严重极易开裂；请将圆角半径增大至 ≥ 15 mm（最小 10 mm）并要求打磨光滑。", rCope);
                }
                else if (rCope < 15.0 - 1e-6)
                {
                    sev = CheckSeverity.Warning;
                    rec = Fmt("切角圆角半径 R={0:0.#} mm 满足最小 10 mm 要求，工程深化建议取 15~20 mm 以进一步降低缺口应力集中。", rCope);
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "梁翼缘切角圆角半径满足防应力集中构造要求。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-12",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 第 11.5 节 / 16G519",
                    Severity = sev,
                    Title = "梁翼缘切角圆角半径校核",
                    ActualValue = Fmt("R = {0:0.#} mm（上切角={1}，下切角={2}）",
                        rCope,
                        input.HasTopCope ? Fmt("{0:0.#}×{1:0.#}", input.TopCopeLengthMm, input.TopCopeDepthMm) : "无",
                        input.HasBottomCope ? Fmt("{0:0.#}×{1:0.#}", input.BottomCopeLengthMm, input.BottomCopeDepthMm) : "无"),
                    RequiredValue = "切角转角圆角半径 R ≥ 10 mm（建议 15~20 mm）",
                    Recommendation = rec
                });
            }

            // 过焊孔（工艺孔）半径校核（GB 50661-2011）
            bool requiresAccessHole = input.IsFlangeFullPenetrationWeld
                || input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment
                || input.HasColumnWebStiffener;

            if (requiresAccessHole)
            {
                double rHole = input.WeldAccessHoleRadiusMm;
                CheckSeverity sev;
                string rec;

                if (rHole < 20.0 - 1e-6)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("过焊孔（工艺孔）半径 R={0:0.#} mm 小于 GB 50661-2011 最小要求 20 mm，易引起三向焊缝交汇残余应力及引弧缺陷；请将过焊孔半径增大至 25~35 mm（不小于 20 mm）。", rHole);
                }
                else if (rHole > 35.0 + 1e-6)
                {
                    sev = CheckSeverity.Warning;
                    rec = Fmt("过焊孔半径 R={0:0.#} mm 偏大（> 35 mm），可能过度削弱腹板端部抗剪净截面，建议控制在 20~35 mm 之间。", rHole);
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "过焊孔（工艺孔）半径满足 GB 50661-2011 焊接工艺与防三向焊缝交汇要求。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "DET-13",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50661-2011 第 5.6.1 条 / 16G519",
                    Severity = sev,
                    Title = "过焊孔（工艺孔）半径校核",
                    ActualValue = Fmt("过焊孔半径 R = {0:0.#} mm", rHole),
                    RequiredValue = "R ≥ 20 mm（常用推荐 25~35 mm）",
                    Recommendation = rec
                });
            }
        }

        #endregion

        #region 2. 承载力计算复核

        private static void ReviewCalculationSteps(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings)
        {
            if (calcResult.Steps == null || calcResult.Steps.Count == 0)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "STR-00",
                    Domain = DomainStrength,
                    CodeClause = "GB 50017-2017 第 11 章",
                    Severity = CheckSeverity.Warning,
                    Title = "承载力计算明细完整性",
                    ActualValue = "计算结果 Steps 为空（0 项）",
                    RequiredValue = "应包含完整的螺栓、焊缝、连接板件及节点域承载力验算步骤",
                    Recommendation = "请先运行节点承载力计算引擎生成完整验算步骤后再执行复核。"
                });
                return;
            }

            int idx = 1;
            foreach (CalculationStep step in calcResult.Steps)
            {
                if (step == null)
                    continue;

                double eta = step.UtilizationRatio;
                if (eta <= 0.0 && step.CapacityValue > 1e-9 && step.DemandValue > 0.0)
                {
                    eta = step.DemandValue / step.CapacityValue;
                }

                CheckSeverity sev;
                if (eta > 1.0 + 1e-6)
                    sev = CheckSeverity.Fail;
                else if (eta > 0.90 + 1e-6)
                    sev = CheckSeverity.Warning;
                else
                    sev = CheckSeverity.Pass;

                string clause = string.IsNullOrWhiteSpace(step.ClauseReference)
                    ? "GB 50017-2017 第 11 章"
                    : step.ClauseReference;

                string title = string.IsNullOrWhiteSpace(step.Name)
                    ? Fmt("承载力验算项 #{0}", idx)
                    : step.Name;

                string unitText = string.IsNullOrWhiteSpace(step.Unit) ? string.Empty : (" " + step.Unit);
                string actual = Fmt("需求={0:0.##}{1}，承载力={2:0.##}{1}，应力比 η={3:0.000}",
                    step.DemandValue, unitText, step.CapacityValue, eta);

                string required = "η ≤ 1.000（工程安全储备推荐 η ≤ 0.900）";
                string rec = BuildStrengthRecommendation(input, step, eta, sev);

                findings.Add(new ReviewFinding
                {
                    FindingId = Fmt("STR-{0:00}", idx),
                    Domain = DomainStrength,
                    CodeClause = clause,
                    Severity = sev,
                    Title = title,
                    ActualValue = actual,
                    RequiredValue = required,
                    Recommendation = rec
                });

                idx++;
            }
        }

        private static string BuildStrengthRecommendation(
            ConnectionDesignInput input,
            CalculationStep step,
            double eta,
            CheckSeverity severity)
        {
            if (severity == CheckSeverity.Pass)
                return Fmt("应力比 η={0:0.000} ≤ 0.900，承载力充足且具备 ≥ 10% 安全储备。", eta);

            string combined = (step.Category ?? string.Empty) + " " + (step.Name ?? string.Empty) + " " + (step.Remark ?? string.Empty);
            string advice;

            if (ContainsAny(combined, "锚栓", "Anchor", "基础", "混凝土", "局压"))
            {
                advice = "建议增大柱脚底板平面尺寸以降低混凝土局压应力，或提高锚栓直径/数量（如升级至 M27/M30 或 Q355 锚栓）、增大锚栓埋深与混凝土强度等级。";
            }
            else if (ContainsAny(combined, "螺栓", "抗剪", "抗拉", "滑移", "拉剪", "Bolt"))
            {
                advice = Fmt("建议增加螺栓排数（当前 {0} 排）、提高螺栓直径（当前 M{1}）或升级为 10.9S 级摩擦型高强螺栓，并对摩擦面采用喷砂（丸）处理以提高抗滑移系数 μ。",
                    input.BoltRows, input.BoltDiameterMm);
            }
            else if (ContainsAny(combined, "焊缝", "角焊", "对接焊", "Weld"))
            {
                advice = Fmt("建议适当增大焊脚尺寸（当前翼缘 hf={0:0.#} mm、腹板 hf={1:0.#} mm，须满足 ≤1.2tmin）、增加有效焊缝长度、提高焊条等级或改用全熔透坡口对接焊缝。",
                    input.FlangeFilletLegMm, input.WebFilletLegMm);
            }
            else if (ContainsAny(combined, "节点域", "柱腹板", "加劲肋", "Panel"))
            {
                advice = "建议增设或加厚柱腹板横向加劲肋，必要时在节点域增设斜向加劲肋或贴焊腹板补强板（Doubler Plate）。";
            }
            else if (ContainsAny(combined, "端板", "底板", "剪力板", "节点板", "拼接板", "板件", "承压", "冲剪", "块剪", "抗弯", "Plate"))
            {
                advice = Fmt("建议增大连接板厚度（当前 tp={0:0.#} mm）、增设加劲肋，或将连接板钢号提升至 Q355/Q390 并校核净截面削弱。", input.PlateThicknessMm);
            }
            else
            {
                advice = "建议综合增大关键连接板厚、增加螺栓数量/规格或加大焊脚尺寸以降低应力比。";
            }

            if (severity == CheckSeverity.Fail)
                return Fmt("【承载力超限】应力比 η={0:0.000} > 1.000，不满足规范承载力要求。{1}", eta, advice);

            return Fmt("【安全储备偏低】应力比 η={0:0.000} 介于 0.90~1.00 之间，余量小于 10%。{1}", eta, advice);
        }

        #endregion

        #region 3. 抗震与强节点复核

        private static void ReviewSeismicRequirements(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            bool isMomentJoint = input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment
                || input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment;
            bool isColumnBase = input.ConnectionType == ConnectionType.ColumnBasePlate;

            // --- SEI-01: 全熔透对接焊缝质量等级 ---
            if (input.IsFlangeFullPenetrationWeld || isMomentJoint)
            {
                CheckSeverity sev;
                string rec;

                if (input.WeldQualityGrade == WeldQualityGrade.Grade3)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("当前抗震设防烈度为 {0} 度，承受拉弯作用的全熔透对接焊缝严禁采用三级！请将焊缝质量等级提高至二级（8 度及以上梁柱刚接翼缘全熔透焊缝应采用一级并 100% UT 探伤）。",
                        input.SeismicIntensity);
                }
                else if (input.WeldQualityGrade == WeldQualityGrade.Grade2 && input.SeismicIntensity >= 8 && input.IsFlangeFullPenetrationWeld)
                {
                    sev = CheckSeverity.Warning;
                    rec = "8 度及以上高烈度抗震区，梁翼缘与柱翼缘全熔透对接焊缝建议提升为一级质量等级并进行 100% 超声波探伤检验。";
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "全熔透对接焊缝质量等级满足抗震设防节点要求，施工图应明确无损探伤比例。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "SEI-01",
                    Domain = DomainSeismic,
                    CodeClause = "GB 50017-2017 第 17.2.4 条 / GB 55006-2021 第 6.3.2 条",
                    Severity = sev,
                    Title = "抗震节点全熔透对接焊缝质量等级",
                    ActualValue = Fmt("焊缝质量等级 = {0}（设防烈度 {1} 度，全熔透={2}）",
                        FormatWeldGrade(input.WeldQualityGrade), input.SeismicIntensity, input.IsFlangeFullPenetrationWeld ? "是" : "否"),
                    RequiredValue = input.SeismicIntensity >= 8 ? "一级或二级（8 度及以上翼缘全熔透宜为一级）" : "一级或二级（严禁三级）",
                    Recommendation = rec
                });
            }

            // --- SEI-02: 刚接节点柱腹板加劲肋设置 ---
            if (isMomentJoint)
            {
                CheckSeverity sev;
                string rec;
                if (!input.HasColumnWebStiffener)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("抗震设防烈度 {0} 度下的梁柱刚接节点，必须在柱腹板对应梁上下翼缘处设置横向加劲肋（厚度 ≥ 梁翼缘厚 {1:0.#} mm），以保证强节点弱构件传力并防止柱翼缘局部屈曲。",
                        input.SeismicIntensity, sec.Tf);
                }
                else if (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment && input.IsExtendedEndPlate && !input.HasEndPlateStiffener && input.SeismicIntensity >= 8)
                {
                    sev = CheckSeverity.Warning;
                    rec = "已设置柱腹板横向加劲肋；但在 8 度及以上高烈度区，外伸端板建议同步设置端板外伸三角加劲肋以提高节点塑性转动与抗震延性。";
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "柱腹板对应梁翼缘位置已设置横向加劲肋，满足强节点构造要求。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "SEI-02",
                    Domain = DomainSeismic,
                    CodeClause = "GB 50017-2017 第 17.2.9 条 / JGJ 99-2015 第 8.2.2 条",
                    Severity = sev,
                    Title = "抗震刚接节点柱腹板加劲肋设置",
                    ActualValue = Fmt("柱腹板加劲肋={0}（厚 {1:0.#} mm），端板加劲肋={2}",
                        input.HasColumnWebStiffener ? "已设置" : "未设置",
                        input.ColumnStiffenerThicknessMm,
                        input.HasEndPlateStiffener ? "已设置" : "未设置"),
                    RequiredValue = "抗震刚接节点必须设置柱腹板横向加劲肋",
                    Recommendation = rec
                });
            }

            // --- SEI-03: 抗震连接螺栓类型 ---
            if (!isColumnBase)
            {
                CheckSeverity sev;
                string rec;
                if (input.BoltKind == BoltConnectionKind.OrdinaryBolt)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("抗震设防烈度 {0} 度下的主要受力钢结构连接不得采用普通螺栓；请改用 10.9S 或 8.8S 级摩擦型高强度螺栓。", input.SeismicIntensity);
                }
                else if (input.BoltKind == BoltConnectionKind.HighStrengthBearing && input.SeismicIntensity >= 8)
                {
                    sev = CheckSeverity.Warning;
                    rec = "8 度及以上高烈度抗震区或承受反复地震弯剪作用的连接，建议优先采用摩擦型高强螺栓，防止罕遇地震下孔壁承压滑移造成刚度退化。";
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "已采用高强度螺栓连接，满足抗震设防区紧固件选型要求。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "SEI-03",
                    Domain = DomainSeismic,
                    CodeClause = "GB 50017-2017 第 17.2.4 条 / JGJ 82-2011 第 3.1.2 条",
                    Severity = sev,
                    Title = "抗震节点高强螺栓选型校核",
                    ActualValue = Fmt("螺栓连接类型 = {0}（性能等级 {1}）", FormatBoltKind(input.BoltKind), FormatBoltGrade(input.BoltGrade)),
                    RequiredValue = "抗震受力连接应采用高强度螺栓（8 度及以上宜优先采用摩擦型）",
                    Recommendation = rec
                });
            }
            else
            {
                // 抗震柱脚锚栓数量下限（至少4根对称布置）
                CheckSeverity sev = input.AnchorBoltCount < 4 ? CheckSeverity.Fail : CheckSeverity.Pass;
                findings.Add(new ReviewFinding
                {
                    FindingId = "SEI-03",
                    Domain = DomainSeismic,
                    CodeClause = "GB 50017-2017 第 17.2.10 条 / GB 51022-2015",
                    Severity = sev,
                    Title = "抗震外露式柱脚锚栓布置校核",
                    ActualValue = Fmt("锚栓数量 = {0} 根（M{1}，{2}）", input.AnchorBoltCount, input.AnchorBoltDiameterMm, FormatBoltGrade(input.AnchorBoltGrade)),
                    RequiredValue = "抗震柱脚锚栓数量 ≥ 4 根并对称布置",
                    Recommendation = sev == CheckSeverity.Pass
                        ? "柱脚锚栓数量满足抗震双向抗弯对称布置要求，建议按 GB 50017 第 17.2.10 条核实柱脚极限受弯承载力。"
                        : "抗震设防区外露式柱脚锚栓数量不应少于 4 根，请增至至少 4 根对称布置。"
                });
            }

            // --- SEI-04: 承载力抗震调整系数 γRE 合理性 ---
            double gammaRE = input.SeismicFactorGammaRE;
            CheckSeverity gammaSev;
            string gammaRec;

            if (gammaRE < 0.70 || gammaRE > 1.0 + 1e-6)
            {
                gammaSev = CheckSeverity.Fail;
                gammaRec = Fmt("当前 γRE={0:0.00} 超出规范合理范围（0.75~1.00）；依据 GB 50017-2017 表 17.1.4，螺栓与焊缝连接承载力抗震调整系数宜取 0.85 或 0.90。", gammaRE);
            }
            else if (gammaRE >= 0.999)
            {
                gammaSev = CheckSeverity.Warning;
                gammaRec = Fmt("当前处于 {0} 度抗震设防区但 γRE={1:0.00}（按非抗震组合取值）；若输入内力包含地震作用组合，请按 GB 50017-2017 表 17.1.4 将连接 γRE 设为 0.85（节点域/普通连接）或 0.90（高强螺栓/焊缝连接）。",
                    input.SeismicIntensity, gammaRE);
            }
            else if (gammaRE > 0.90 + 1e-6)
            {
                gammaSev = CheckSeverity.Warning;
                gammaRec = Fmt("当前 γRE={0:0.00} 略高于连接常用值 0.85~0.90，请核对是否与所选抗震组合及连接类型一致。", gammaRE);
            }
            else
            {
                gammaSev = CheckSeverity.Pass;
                gammaRec = Fmt("承载力抗震调整系数 γRE={0:0.00} 符合 GB 50017-2017 表 17.1.4 连接抗震取值要求。", gammaRE);
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "SEI-04",
                Domain = DomainSeismic,
                CodeClause = "GB 50017-2017 表 17.1.4 / GB 55006-2021",
                Severity = gammaSev,
                Title = "承载力抗震调整系数 γRE 合理性校核",
                ActualValue = Fmt("γRE = {0:0.00}（设防烈度 {1} 度，γ0 = {2:0.00}）", gammaRE, input.SeismicIntensity, input.ImportanceFactorGamma0),
                RequiredValue = "抗震组合下连接 γRE 宜取 0.85~0.90（合理范围 0.75~1.00）",
                Recommendation = gammaRec
            });

            // --- SEI-05: 强节点钢材牌号匹配 ---
            SteelGrade memberGrade = isColumnBase ? input.MainSteelGrade : input.SecondarySteelGrade;
            CheckSeverity gradeSev = input.PlateSteelGrade < memberGrade ? CheckSeverity.Warning : CheckSeverity.Pass;
            findings.Add(new ReviewFinding
            {
                FindingId = "SEI-05",
                Domain = DomainSeismic,
                CodeClause = "GB 50017-2017 第 17.2.8 条 / GB 55006-2021 第 6.3.1 条",
                Severity = gradeSev,
                Title = "强节点连接板钢号匹配校核",
                ActualValue = Fmt("连接板钢号 = {0}，被连接构件钢号 = {1}", input.PlateSteelGrade, memberGrade),
                RequiredValue = Fmt("连接板钢号不宜低于被连接构件钢号（≥ {0}）", memberGrade),
                Recommendation = gradeSev == CheckSeverity.Pass
                    ? "连接板钢号不低于被连接构件钢号，有利于实现“强节点弱构件”屈服机制。"
                    : Fmt("连接板钢号（{0}）低于被连接构件钢号（{1}），建议将连接板提升至 {1} 以防节点先于构件进入塑性破坏。", input.PlateSteelGrade, memberGrade)
            });
        }

        #endregion

        #region 4. 施工与加工工艺复核

        private static void ReviewFabricationAndErection(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings)
        {
            bool isColumnBase = input.ConnectionType == ConnectionType.ColumnBasePlate;

            // --- FAB-01: 梁端安装间隙 ---
            bool hasBeamEndClearance = input.ConnectionType == ConnectionType.BeamColumnWeldedBoltedMoment
                || input.ConnectionType == ConnectionType.BeamToBeamShearPlate
                || input.ConnectionType == ConnectionType.BeamSpliceBolted;

            if (hasBeamEndClearance)
            {
                double gap = input.EndClearanceMm;
                CheckSeverity sev;
                string rec;

                if (gap < 8.0 - 1e-6)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("梁端安装间隙 {0:0.#} mm 偏小（< 8 mm），现场吊装就位困难且易受加工负偏差影响顶死；请调整至 10 mm（规范推荐 8~15 mm）。", gap);
                }
                else if (gap > 15.0 + 1e-6)
                {
                    sev = CheckSeverity.Warning;
                    rec = Fmt("梁端安装间隙 {0:0.#} mm 偏大（> 15 mm），会增大剪力板/拼接板偏心距并削弱局部稳定性；建议控制在 8~15 mm 范围内。", gap);
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "梁端安装间隙处于 8~15 mm 合理区间，兼顾现场吊装容差与传力偏心控制。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "FAB-01",
                    Domain = DomainFabrication,
                    CodeClause = "GB 50755-2012 第 10.3.3 条 / 16G519",
                    Severity = sev,
                    Title = "梁端安装间隙校核",
                    ActualValue = Fmt("EndClearance = {0:0.#} mm", gap),
                    RequiredValue = "宜为 8~15 mm（常用 10 mm）",
                    Recommendation = rec
                });
            }

            // --- FAB-02: 摩擦型高强螺栓表面处理与钢号匹配 ---
            if (!isColumnBase && input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                SteelGrade lowerSteel = (SteelGrade)Math.Min((int)input.PlateSteelGrade, (int)input.SecondarySteelGrade);
                double mu = SteelMaterialTable.GetFrictionCoefficient(input.SurfaceTreatment, lowerSteel);
                CheckSeverity sev;
                string rec;

                if (input.SurfaceTreatment == SurfaceTreatment.WireBrushed)
                {
                    sev = CheckSeverity.Warning;
                    rec = Fmt("当前摩擦面采用“钢丝刷除浮锈/未处理轧制表面”，对 {0} 钢材抗滑移系数仅 μ={1:0.00}；建议改用喷砂（丸）处理（μ={2:0.00}）或喷砂后涂无机富锌漆，并严格按 GB 50205-2020 第 6.3.1 条在出厂前及工地现场分别进行抗滑移系数复验。",
                        lowerSteel, mu, SteelMaterialTable.GetFrictionCoefficient(SurfaceTreatment.Sandblasted, lowerSteel));
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = Fmt("摩擦面处理方式（{0}）与 {1} 钢材匹配良好，设计抗滑移系数 μ={2:0.00}；加工详图须标注“摩擦面严禁涂刷普通底漆、防锈油，并按批进行抗滑移系数复验”。",
                        FormatSurfaceTreatment(input.SurfaceTreatment), lowerSteel, mu);
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "FAB-02",
                    Domain = DomainFabrication,
                    CodeClause = "GB 50205-2020 第 6.3.1 条 / JGJ 82-2011 第 4.4 节",
                    Severity = sev,
                    Title = "摩擦型高强螺栓摩擦面处理与抗滑移系数 μ",
                    ActualValue = Fmt("{0} + {1} 钢材 → μ = {2:0.00}", FormatSurfaceTreatment(input.SurfaceTreatment), lowerSteel, mu),
                    RequiredValue = "重要节点宜采用喷砂/抛丸处理（μ ≥ 0.40~0.45）并进行出厂及现场复验",
                    Recommendation = rec
                });
            }

            // --- FAB-03: 柱脚锚栓埋深与双螺母防松 ---
            if (isColumnBase || input.BoltKind == BoltConnectionKind.AnchorBolt)
            {
                int dAnchor = Math.Max(input.AnchorBoltDiameterMm, 12);
                double embed = input.AnchorEmbedDepthMm;
                double minEmbed = 20.0 * dAnchor;
                double seismicRecEmbed = 25.0 * dAnchor;

                CheckSeverity sev;
                string rec;

                if (embed < minEmbed - 1e-6)
                {
                    sev = CheckSeverity.Fail;
                    rec = Fmt("锚栓埋深 {0:0.#} mm 小于 20d = {1:0.#} mm，存在拔出滑移风险！请增大锚栓埋深至 ≥ {1:0.#} mm（端部带弯钩或锚板），且柱脚安装必须配置双螺母防松并配厚垫板与底板点焊锁紧。",
                        embed, minEmbed);
                }
                else if (input.SeismicIntensity >= 7 && embed < seismicRecEmbed - 1e-6)
                {
                    sev = CheckSeverity.Warning;
                    rec = Fmt("锚栓埋深 {0:0.#} mm 满足最小 20d（{1:0.#} mm），但 {2} 度抗震区建议取 ≥ 25d（{3:0.#} mm）并设直钩/锚板；同时图纸须注明配置双螺母防松、垫板点焊锁紧及无收缩细石混凝土二次灌浆。",
                        embed, minEmbed, input.SeismicIntensity, seismicRecEmbed);
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "锚栓埋深满足 ≥ 20d 要求；施工图应注明采用双螺母防松、加厚垫板与底板点焊固定，并采用无收缩微膨胀细石混凝土二次灌浆。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = "FAB-03",
                    Domain = DomainFabrication,
                    CodeClause = "GB 51022-2015 第 10.2.15 条 / GB 50205-2020 / 16G519",
                    Severity = sev,
                    Title = "柱脚锚栓埋深与双螺母防松工艺校核",
                    ActualValue = Fmt("埋深 = {0:0.#} mm（锚栓 M{1}，埋深比 = {2:0.1}d）", embed, dAnchor, embed / dAnchor),
                    RequiredValue = Fmt("埋深 ≥ 20d = {0:0.#} mm，且须配置双螺母防松及垫板点焊", minEmbed),
                    Recommendation = rec
                });
            }

            // --- FAB-04: 焊条型号与母材钢号匹配校验 ---
            ReviewWeldElectrodeMatch(input, findings);

            // --- FAB-05: 螺栓公称长度与施工终拧工艺 ---
            if (!isColumnBase)
            {
                double estGrip = EstimateGripThicknessMm(input, main, sec);
                int stdLen = BoltCatalogService.ComputeStandardBoltLengthMm(bolt, estGrip);
                int? calcLen = (calcResult != null && calcResult.RecommendedBoltLengthMm > 0)
                    ? (int?)calcResult.RecommendedBoltLengthMm
                    : null;

                CheckSeverity lenSev = (calcLen.HasValue && calcLen.Value < stdLen) ? CheckSeverity.Warning : CheckSeverity.Pass;
                string actualLenText = calcLen.HasValue
                    ? Fmt("计算选配长度 L={0} mm（估算夹紧厚 L'={1:0.#} mm，标准计算长度 {2} mm）", calcLen.Value, estGrip, stdLen)
                    : Fmt("估算夹紧厚 L'={0:0.#} mm → 推荐标准公称长度 L={1} mm（{2}）", estGrip, stdLen, bolt.Designation);

                string lenRec = lenSev == CheckSeverity.Pass
                    ? Fmt("推荐采购 {0}×{1} 连接副（{2}），现场按 JGJ 82-2011 执行初拧（50%扭矩）与终拧（100%扭矩），终拧后螺栓外露丝扣应为 2~3 扣。",
                        bolt.Designation, stdLen, bolt.Standard)
                    : Fmt("计算推荐螺栓长度 {0} mm 短于按夹紧厚度 {1:0.#} mm 估算的标准长度 {2} mm，可能导致终拧后外露丝扣不足 2 扣，请核实夹紧总厚并调长至 {2} mm。",
                        calcLen.Value, estGrip, stdLen);

                findings.Add(new ReviewFinding
                {
                    FindingId = "FAB-05",
                    Domain = DomainFabrication,
                    CodeClause = "JGJ 82-2011 第 6.3 节 / GB 50205-2020 第 6.3.2 条",
                    Severity = lenSev,
                    Title = "螺栓公称长度与终拧丝扣外露工艺校核",
                    ActualValue = actualLenText,
                    RequiredValue = Fmt("L ≥ {0} mm（保证终拧后外露 2~3 扣丝）", stdLen),
                    Recommendation = lenRec
                });
            }
        }

        private static void ReviewWeldElectrodeMatch(ConnectionDesignInput input, List<ReviewFinding> findings)
        {
            // 按 GB 50661-2011 第 4.0.2 条：异种钢焊接按强度较低一侧母材选配焊材
            SteelGrade governingSteel;
            if (input.ConnectionType == ConnectionType.ColumnBasePlate)
            {
                governingSteel = (SteelGrade)Math.Min((int)input.MainSteelGrade, (int)input.PlateSteelGrade);
            }
            else if (input.ConnectionType == ConnectionType.BeamSpliceBolted)
            {
                governingSteel = (SteelGrade)Math.Min((int)input.SecondarySteelGrade, (int)input.PlateSteelGrade);
            }
            else
            {
                int minJoined = Math.Min((int)input.PlateSteelGrade, Math.Min((int)input.MainSteelGrade, (int)input.SecondarySteelGrade));
                governingSteel = (SteelGrade)minJoined;
            }

            WeldElectrode recommended;
            switch (governingSteel)
            {
                case SteelGrade.Q235:
                    recommended = WeldElectrode.E43;
                    break;
                case SteelGrade.Q355:
                    recommended = WeldElectrode.E50;
                    break;
                case SteelGrade.Q390:
                case SteelGrade.Q420:
                case SteelGrade.Q460:
                default:
                    recommended = WeldElectrode.E55;
                    break;
            }

            CheckSeverity sev;
            string rec;

            if (input.WeldElectrode < recommended)
            {
                sev = CheckSeverity.Fail;
                rec = Fmt("焊条型号 {0} 低于控制母材 {1} 要求的等强匹配型号 {2}，焊缝强度不足！请将焊条升级为 {2}（Q235→E43、Q355→E50、Q390/Q420→E55）。",
                    input.WeldElectrode, governingSteel, recommended);
            }
            else if (governingSteel == SteelGrade.Q460 && input.WeldElectrode == WeldElectrode.E55)
            {
                sev = CheckSeverity.Warning;
                rec = "母材为 Q460 高强钢，当前选用 E55 级焊条略偏低强匹配，建议对重要受拉对接焊缝采用 E60 级焊材或经工艺评定确认等强。";
            }
            else if (input.WeldElectrode > recommended)
            {
                sev = CheckSeverity.Warning;
                rec = Fmt("焊条型号 {0} 高于控制母材 {1} 的常规匹配型号 {2}（超强匹配），虽满足强度但可能增大焊接残余应力与冷裂倾向，建议改用 {2} 型焊条。",
                    input.WeldElectrode, governingSteel, recommended);
            }
            else
            {
                sev = CheckSeverity.Pass;
                rec = Fmt("焊条型号 {0} 与母材 {1} 实现等强匹配，符合 GB 50017-2017 与 GB 50661-2011 选材要求。", input.WeldElectrode, governingSteel);
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "FAB-04",
                Domain = DomainFabrication,
                CodeClause = "GB 50017-2017 表 4.4.5 / GB 50661-2011 第 4.0.2 条",
                Severity = sev,
                Title = "焊条型号与母材钢号匹配性校核",
                ActualValue = Fmt("焊条 = {0}；母材（主={1}，次={2}，板={3}，控制钢号={4}）",
                    input.WeldElectrode, input.MainSteelGrade, input.SecondarySteelGrade, input.PlateSteelGrade, governingSteel),
                RequiredValue = Fmt("Q235→E43，Q355→E50，Q390/Q420→E55（当前推荐 {0}）", recommended),
                Recommendation = rec
            });
        }

        #endregion

        #region 辅助计算与报告汇总

        private static double GetOuterThinnerPlateThicknessMm(ConnectionDesignInput input, SectionProfile main, SectionProfile sec)
        {
            double tp = Math.Max(input.PlateThicknessMm, 1.0);
            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                    return Math.Min(tp, Math.Max(main.Tf, 1.0));
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                    return Math.Min(tp, Math.Max(sec.Tw, 1.0));
                case ConnectionType.BraceGussetPlate:
                    return Math.Min(tp, Math.Max(sec.Tw > 0 ? sec.Tw : tp, 1.0));
                case ConnectionType.BeamSpliceBolted:
                    return Math.Min(tp, Math.Max(sec.Tw, 1.0));
                case ConnectionType.ColumnBasePlate:
                default:
                    return tp;
            }
        }

        private static double EstimateGripThicknessMm(ConnectionDesignInput input, SectionProfile main, SectionProfile sec)
        {
            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                    return input.PlateThicknessMm + main.Tf;
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                    return input.PlateThicknessMm + sec.Tw;
                case ConnectionType.BraceGussetPlate:
                    return input.PlateThicknessMm + Math.Max(sec.Tw, 6.0);
                case ConnectionType.BeamSpliceBolted:
                    return 2.0 * input.PlateThicknessMm + sec.Tw;
                case ConnectionType.ColumnBasePlate:
                default:
                    return input.PlateThicknessMm;
            }
        }

        private static string BuildExecutiveSummary(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings,
            CheckSeverity overallStatus,
            int passCount,
            int warningCount,
            int failCount)
        {
            var sb = new StringBuilder();
            string statusText;
            switch (overallStatus)
            {
                case CheckSeverity.Fail:
                    statusText = "【审查不通过】存在违反规范强制性或承载力条款项，须修改后复审";
                    break;
                case CheckSeverity.Warning:
                    statusText = "【有条件通过】无硬性不通过项，但存在需关注的构造/工艺/安全储备警告项";
                    break;
                default:
                    statusText = "【审查全部通过】构造、承载力、抗震及施工工艺均满足现行国标规范";
                    break;
            }

            sb.AppendFormat(CultureInfo.InvariantCulture,
                "节点 {0}（{1}，类型：{2}；主构件 {3} / 次构件 {4}；抗震设防：{5}）规范复核结论：{6}。",
                string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-01" : input.ConnectionId,
                string.IsNullOrWhiteSpace(input.NodeLabel) ? FormatConnectionType(input.ConnectionType) : input.NodeLabel,
                FormatConnectionType(input.ConnectionType),
                main.Name,
                sec.Name,
                input.SeismicIntensity >= 6 ? Fmt("{0} 度", input.SeismicIntensity) : "非抗震",
                statusText);

            sb.AppendFormat(CultureInfo.InvariantCulture,
                " 共执行 {0} 项复核：通过 {1} 项，警告 {2} 项，不通过 {3} 项。",
                findings.Count, passCount, warningCount, failCount);

            if (calcResult != null)
            {
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    " 承载力计算最大控制应力比 η_max = {0:0.000}。",
                    calcResult.MaxUtilizationRatio);
            }
            else
            {
                sb.Append("（本次未传入承载力计算结果，仅执行构造、抗震与工艺审查。）");
            }

            var failedItems = findings.Where(f => f.Severity == CheckSeverity.Fail).ToList();
            if (failedItems.Count > 0)
            {
                sb.Append(" 关键不通过项：");
                sb.Append(string.Join("；", failedItems.Select(f => Fmt("[{0}] {1}（{2}）", f.FindingId, f.Title, f.CodeClause))));
                sb.Append("。");
            }

            var warnItems = findings.Where(f => f.Severity == CheckSeverity.Warning).ToList();
            if (warnItems.Count > 0)
            {
                sb.Append(" 重点提示项：");
                sb.Append(string.Join("；", warnItems.Select(f => Fmt("[{0}] {1}", f.FindingId, f.Title))));
                sb.Append("。");
            }

            return sb.ToString();
        }

        private static bool ContainsAny(string text, params string[] keywords)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            foreach (string kw in keywords)
            {
                if (text.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string FormatConnectionType(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnEndPlateMoment: return "梁-柱端板高强螺栓刚接";
                case ConnectionType.BeamColumnWeldedBoltedMoment: return "梁-柱栓焊混合刚接";
                case ConnectionType.BeamToBeamShearPlate: return "主次梁剪力板铰接";
                case ConnectionType.BraceGussetPlate: return "支撑节点板连接";
                case ConnectionType.BeamSpliceBolted: return "梁现场高强螺栓拼接";
                case ConnectionType.ColumnBasePlate: return "外露式柱脚节点";
                default: return type.ToString();
            }
        }

        private static string FormatWeldGrade(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级";
                case WeldQualityGrade.Grade2: return "二级";
                case WeldQualityGrade.Grade3: return "三级";
                default: return grade.ToString();
            }
        }

        private static string FormatBoltKind(BoltConnectionKind kind)
        {
            switch (kind)
            {
                case BoltConnectionKind.HighStrengthFriction: return "高强螺栓摩擦型";
                case BoltConnectionKind.HighStrengthBearing: return "高强螺栓承压型";
                case BoltConnectionKind.OrdinaryBolt: return "普通螺栓";
                case BoltConnectionKind.AnchorBolt: return "柱脚锚栓";
                default: return kind.ToString();
            }
        }

        private static string FormatBoltGrade(BoltGrade grade)
        {
            switch (grade)
            {
                case BoltGrade.Grade10_9S: return "10.9S";
                case BoltGrade.Grade8_8S: return "8.8S";
                case BoltGrade.Grade4_6: return "4.6 级";
                case BoltGrade.Grade4_8: return "4.8 级";
                case BoltGrade.Grade8_8: return "8.8 级";
                case BoltGrade.AnchorQ235: return "Q235 锚栓";
                case BoltGrade.AnchorQ355: return "Q355 锚栓";
                default: return grade.ToString();
            }
        }

        private static string FormatSurfaceTreatment(SurfaceTreatment treatment)
        {
            switch (treatment)
            {
                case SurfaceTreatment.Sandblasted: return "喷砂（丸）";
                case SurfaceTreatment.SandblastedZincRich: return "喷砂（丸）后涂无机富锌漆";
                case SurfaceTreatment.SandblastedRust: return "喷砂（丸）后生赤锈";
                case SurfaceTreatment.WireBrushed: return "钢丝刷除浮锈/未处理轧制面";
                default: return treatment.ToString();
            }
        }

        private static string Fmt(string format, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, format, args);
        }

        #endregion
    }
}
