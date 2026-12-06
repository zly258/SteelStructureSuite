using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ConnectionDetailingTests
    {
        // =====================================================================
        // 1. 国标基础数据表校验（GB 50017-2017 / GB/T 1228 / JGJ 82）
        // =====================================================================

        [Fact]
        public void BoltCatalog_ExactGBValues_ForM20AndM24()
        {
            var m20 = BoltCatalogService.GetByDiameter(20);
            Assert.Equal(22.0, m20.HoleDiameterMm);
            Assert.Equal(245.0, m20.EffectiveAreaMm2);
            Assert.Equal(155.0, BoltCatalogService.GetPreloadKn(m20, BoltGrade.Grade10_9S));
            Assert.Equal(125.0, BoltCatalogService.GetPreloadKn(m20, BoltGrade.Grade8_8S));

            var m24 = BoltCatalogService.GetByDiameter(24);
            Assert.Equal(26.0, m24.HoleDiameterMm);
            Assert.Equal(353.0, m24.EffectiveAreaMm2);
            Assert.Equal(225.0, BoltCatalogService.GetPreloadKn(m24, BoltGrade.Grade10_9S));

            // JGJ 82 螺栓长度圆整到 5mm 级差：grip=35 + nut=20 + 2*4 + 8 = 71 -> 75mm
            int len = BoltCatalogService.ComputeStandardBoltLengthMm(m20, 35.0);
            Assert.Equal(75, len);
        }

        [Fact]
        public void SteelMaterialTable_GB50017_ThicknessGroupsAndFriction()
        {
            Assert.Equal(215.0, SteelMaterialTable.GetSteelStrength(SteelGrade.Q235, 16).F);
            Assert.Equal(205.0, SteelMaterialTable.GetSteelStrength(SteelGrade.Q235, 24).F);
            Assert.Equal(305.0, SteelMaterialTable.GetSteelStrength(SteelGrade.Q355, 14).F);
            Assert.Equal(295.0, SteelMaterialTable.GetSteelStrength(SteelGrade.Q355, 25).F);
            Assert.Equal(290.0, SteelMaterialTable.GetSteelStrength(SteelGrade.Q355, 50).F);

            Assert.Equal(160.0, SteelMaterialTable.GetFilletWeldStrengthMpa(WeldElectrode.E43));
            Assert.Equal(200.0, SteelMaterialTable.GetFilletWeldStrengthMpa(WeldElectrode.E50));
            Assert.Equal(220.0, SteelMaterialTable.GetFilletWeldStrengthMpa(WeldElectrode.E55));

            Assert.Equal(0.45, SteelMaterialTable.GetFrictionCoefficient(SurfaceTreatment.Sandblasted, SteelGrade.Q355));
            Assert.Equal(0.40, SteelMaterialTable.GetFrictionCoefficient(SurfaceTreatment.Sandblasted, SteelGrade.Q235));
            Assert.Equal(14.3, SteelMaterialTable.GetConcreteFcMpa("C30"));
        }

        // =====================================================================
        // 2. 全部 6 类节点正向算例：计算 + 复核 + 详图 + DXF + 报告全链路验证
        // =====================================================================

        public static List<ConnectionDesignInput> BuildStandardSixNodeCases()
        {
            return new List<ConnectionDesignInput>
            {
                // 节点 1：梁-柱外伸端板高强螺栓刚接（GB 51022 / 16G519）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-01",
                    NodeLabel = "梁柱外伸端板高强螺栓刚接",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.BeamColumnEndPlateMoment,
                    MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                    SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    ShearKn = 160,
                    MomentKnM = 150,
                    AxialKn = 20,
                    PlateThicknessMm = 24,
                    PlateWidthMm = 220,
                    PlateHeightMm = 560,
                    IsExtendedEndPlate = true,
                    EndPlateTopExtensionMm = 80,
                    EndPlateBottomExtensionMm = 80,
                    HasColumnWebStiffener = true,
                    ColumnStiffenerThicknessMm = 14,
                    HasEndPlateStiffener = true,
                    EndPlateStiffenerThicknessMm = 10,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 6,
                    BoltColumns = 2,
                    BoltPitchMm = 80,
                    BoltGaugeMm = 110,
                    EdgeDistanceMm = 55,
                    EndDistanceMm = 45,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 1,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    IsFlangeFullPenetrationWeld = true,
                    FlangeFilletLegMm = 8,
                    WebFilletLegMm = 8,
                    StiffenerFilletLegMm = 8
                },

                // 节点 2：梁-柱栓焊混合刚接（16G519 / GB 50017）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-02",
                    NodeLabel = "梁柱栓焊混合刚接",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.BeamColumnWeldedBoltedMoment,
                    MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    ShearKn = 220,
                    MomentKnM = 240,
                    AxialKn = 0,
                    PlateThicknessMm = 12,
                    PlateWidthMm = 120,
                    PlateHeightMm = 310,
                    EndClearanceMm = 10,
                    HasColumnWebStiffener = true,
                    ColumnStiffenerThicknessMm = 16,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 1,
                    BoltPitchMm = 75,
                    BoltGaugeMm = 0,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 42,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 1,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade1,
                    IsFlangeFullPenetrationWeld = true,
                    WebFilletLegMm = 8,
                    StiffenerFilletLegMm = 8,
                    WeldAccessHoleRadiusMm = 25
                },

                // 节点 3：主梁-次梁剪力板高强螺栓铰接（含上翼缘切角）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-03",
                    NodeLabel = "主次梁剪力板高强螺栓铰接",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.BeamToBeamShearPlate,
                    MainSection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                    SecondarySection = new SectionProfile { Name = "HN350x175x7x11", Shape = SectionShapeType.HBeam, H = 350, B = 175, Tw = 7, Tf = 11 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 0,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 1.0,
                    ShearKn = 135,
                    MomentKnM = 0,
                    AxialKn = 0,
                    PlateThicknessMm = 10,
                    PlateWidthMm = 120,
                    PlateHeightMm = 300,
                    EndClearanceMm = 10,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 1,
                    BoltPitchMm = 70,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 45,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 1,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    WebFilletLegMm = 6,
                    HasTopCope = true,
                    TopCopeLengthMm = 120,
                    TopCopeDepthMm = 25,
                    CopeFilletRadiusMm = 15
                },

                // 节点 4：支撑节点板高强螺栓连接
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-04",
                    NodeLabel = "立面斜撑节点板高强螺栓连接",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.BraceGussetPlate,
                    MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                    SecondarySection = new SectionProfile { Name = "HM150x150x7x10", Shape = SectionShapeType.HBeam, H = 150, B = 150, Tw = 7, Tf = 10 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    IntersectionAngleDeg = 45.0,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    AxialKn = 360,
                    ShearKn = 0,
                    MomentKnM = 0,
                    PlateThicknessMm = 14,
                    PlateWidthMm = 360,
                    PlateHeightMm = 420,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 2,
                    BoltPitchMm = 75,
                    BoltGaugeMm = 80,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 45,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 1,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    WebFilletLegMm = 8
                },

                // 节点 5：钢梁现场高强螺栓拼接节点
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-05",
                    NodeLabel = "钢梁翼缘+腹板高强螺栓拼接",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.BeamSpliceBolted,
                    MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                    SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    ShearKn = 180,
                    MomentKnM = 190,
                    AxialKn = 30,
                    PlateThicknessMm = 10,
                    PlateWidthMm = 220,
                    PlateHeightMm = 320,
                    EndClearanceMm = 10,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 2,
                    BoltPitchMm = 75,
                    BoltGaugeMm = 100,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 45,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 2,
                    FlangeSplicePlateThicknessMm = 14,
                    FlangeSplicePlateWidthMm = 200,
                    FlangeSplicePlateLengthMm = 540,
                    FlangeBoltRowsPerSide = 3,
                    FlangeBoltColumns = 2
                },

                // 节点 6：外露式柱脚底板、加劲肋、抗剪键与锚栓深化节点
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-06",
                    NodeLabel = "外露式钢柱脚深化节点",
                    ProjectName = "某工业厂房钢结构节点深化工程",
                    ConnectionType = ConnectionType.ColumnBasePlate,
                    MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                    SecondarySection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    AxialKn = -1100,
                    ShearKn = 140,
                    MomentKnM = 85,
                    PlateThicknessMm = 36,
                    PlateWidthMm = 560,
                    PlateHeightMm = 560,
                    HasColumnWebStiffener = true,
                    ColumnStiffenerThicknessMm = 14,
                    HasShearKey = true,
                    ShearKeyHeightMm = 140,
                    ShearKeyThicknessMm = 16,
                    ConcreteGrade = "C30",
                    FoundationWidthMm = 960,
                    FoundationLengthMm = 960,
                    BoltRows = 2,
                    BoltColumns = 2,
                    BoltPitchMm = 420,
                    BoltGaugeMm = 420,
                    EdgeDistanceMm = 70,
                    EndDistanceMm = 70,
                    AnchorBoltDiameterMm = 24,
                    AnchorBoltCount = 4,
                    AnchorBoltGrade = BoltGrade.AnchorQ355,
                    AnchorEmbedDepthMm = 650,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    FlangeFilletLegMm = 10,
                    WebFilletLegMm = 10,
                    StiffenerFilletLegMm = 10
                }
            };
        }

        [Fact]
        public void AllSixConnectionTypes_FullPipeline_CalculateReviewDrawReport()
        {
            var cases = BuildStandardSixNodeCases();
            foreach (var input in cases)
            {
                var pkg = ConnectionDetailingPipeline.Execute(input);

                // 1. 力学计算结果完整且无 NaN/Infinity
                Assert.NotNull(pkg.Calculation);
                Assert.NotEmpty(pkg.Calculation.Steps);
                Assert.All(pkg.Calculation.Steps, s =>
                {
                    Assert.False(double.IsNaN(s.UtilizationRatio), $"{input.ConnectionId}:{s.Name} 出现 NaN");
                    Assert.False(double.IsInfinity(s.UtilizationRatio), $"{input.ConnectionId}:{s.Name} 出现 Infinity");
                    Assert.False(string.IsNullOrWhiteSpace(s.ClauseReference), $"{input.ConnectionId}:{s.Name} 缺少规范条款");
                    Assert.False(string.IsNullOrWhiteSpace(s.Formula), $"{input.ConnectionId}:{s.Name} 缺少公式");
                });
                Assert.True(pkg.Calculation.IsStrengthSafe, $"{input.ConnectionId} 正向标准算例应满足承载力要求，当前 η_max={pkg.Calculation.MaxUtilizationRatio:F3}");
                Assert.NotEmpty(pkg.Calculation.PlateParts);
                Assert.NotEmpty(pkg.Calculation.BoltBillItems);
                Assert.True(pkg.Calculation.TotalPlateWeightKg > 0);
                Assert.True(pkg.Calculation.TotalBoltWeightKg > 0);

                // 2. 规范复核结果完整
                Assert.NotNull(pkg.Review);
                Assert.NotEmpty(pkg.Review.Findings);
                Assert.True(pkg.Review.PassCount > 0);
                Assert.True(pkg.Review.FailCount == 0, $"{input.ConnectionId} FailCount={pkg.Review.FailCount}: " + string.Join("; ", pkg.Review.Findings.Where(f => f.Severity == CheckSeverity.Fail).Select(f => $"[{f.CodeClause}] {f.Title}: 实测={f.ActualValue}, 要求={f.RequiredValue}")));

                // 3. 二维详图与 DXF 合规性校验
                Assert.NotNull(pkg.DrawingSheet);
                Assert.NotEmpty(pkg.DrawingSheet.Lines);
                Assert.NotEmpty(pkg.DrawingSheet.Texts);
                Assert.Contains("AC1015", pkg.DxfContent);
                Assert.Contains("SECTION", pkg.DxfContent);
                Assert.Contains("ENTITIES", pkg.DxfContent);
                Assert.Contains("SS_PLATE", pkg.DxfContent);
                Assert.Contains("SS_BOLT", pkg.DxfContent);
                Assert.Contains("EOF", pkg.DxfContent);
                Assert.DoesNotContain("NaN", pkg.DxfContent);
                Assert.DoesNotContain("Infinity", pkg.DxfContent);

                // 4. Markdown 与 HTML 报告完整
                Assert.Contains(input.ConnectionId, pkg.MarkdownReport);
                Assert.Contains("GB 50017", pkg.MarkdownReport);
                Assert.Contains("<html", pkg.HtmlReport, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("<svg", pkg.HtmlReport, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(input.ConnectionId, pkg.HtmlReport);
            }
        }

        // =====================================================================
        // 3. 反向算例：超载破坏、构造违规与抗震缺陷必须被精准拦截
        // =====================================================================

        [Fact]
        public void OverloadedEndPlate_FailsStrengthAndReview()
        {
            var input = BuildStandardSixNodeCases()[0];
            input.MomentKnM = 950.0; // 严重超载弯矩
            input.ShearKn = 650.0;
            input.PlateThicknessMm = 12.0; // 端板过薄

            var calc = ConnectionCalculationService.Calculate(input);
            var review = ConnectionReviewService.Review(input, calc);

            Assert.False(calc.IsStrengthSafe);
            Assert.True(calc.MaxUtilizationRatio > 1.0);
            Assert.Equal(CheckSeverity.Fail, review.OverallStatus);
            Assert.True(review.FailCount >= 2); // 承载力不满足 + 端板构造厚度不足
        }

        [Fact]
        public void BoltSpacingViolation_DetectedByReviewEngine()
        {
            var input = BuildStandardSixNodeCases()[2]; // 主次梁剪力板
            input.BoltPitchMm = 45.0; // < 3 * d0 = 3 * 22 = 66mm，违反 GB 50017 表 11.5.2
            input.EdgeDistanceMm = 20.0; // < 1.5 * 22 = 33mm
            input.EndDistanceMm = 22.0; // < 1.5 * 22 = 33mm
            input.WebFilletLegMm = 3.0; // < 1.5 * sqrt(10) = 4.74mm
            input.CopeFilletRadiusMm = 4.0; // < 10mm

            var calc = ConnectionCalculationService.Calculate(input);
            var review = ConnectionReviewService.Review(input, calc);

            Assert.Equal(CheckSeverity.Fail, review.OverallStatus);
            Assert.True(review.FailCount >= 4, $"应至少拦截 4 项构造违规，实际仅拦截 {review.FailCount} 项");
            Assert.Contains(review.Findings, f => f.Severity == CheckSeverity.Fail && f.CodeClause.Contains("11.5.2"));
            Assert.Contains(review.Findings, f => f.Severity == CheckSeverity.Fail && f.CodeClause.Contains("11.3.5"));
        }

        [Fact]
        public void SeismicMomentConnection_MissingStiffenerAndLowWeldGrade_Flagged()
        {
            var input = BuildStandardSixNodeCases()[1]; // 梁柱栓焊混合刚接
            input.SeismicIntensity = 8;
            input.WeldQualityGrade = WeldQualityGrade.Grade3; // 抗震全熔透对接焊缝严禁三级
            input.HasColumnWebStiffener = false; // 抗震刚接缺少柱腹板加劲肋
            input.WeldAccessHoleRadiusMm = 12.0; // 小于 20mm

            var calc = ConnectionCalculationService.Calculate(input);
            var review = ConnectionReviewService.Review(input, calc);

            Assert.Equal(CheckSeverity.Fail, review.OverallStatus);
            Assert.Contains(review.Findings, f => f.Severity == CheckSeverity.Fail && f.Domain.Contains("抗震"));
        }

        [Fact]
        public void ColumnBasePlate_UpliftAndShallowAnchor_Flagged()
        {
            var input = BuildStandardSixNodeCases()[5]; // 柱脚
            input.AxialKn = 650.0; // 强拉拔轴力
            input.MomentKnM = 320.0;
            input.AnchorEmbedDepthMm = 200.0; // < 20 * 24 = 480mm

            var calc = ConnectionCalculationService.Calculate(input);
            var review = ConnectionReviewService.Review(input, calc);

            Assert.False(calc.IsStrengthSafe);
            Assert.Equal(CheckSeverity.Fail, review.OverallStatus);
            Assert.Contains(review.Findings, f => f.Severity == CheckSeverity.Fail && f.Title.Contains("锚栓"));
        }

        [Fact]
        public void BatchReport_GeneratesConsolidatedHtmlAndMarkdown()
        {
            var cases = BuildStandardSixNodeCases();
            var items = new List<(ConnectionDesignInput, ConnectionCalculationResult, ConnectionReviewResult)>();
            foreach (var c in cases)
            {
                var calc = ConnectionCalculationService.Calculate(c);
                var rev = ConnectionReviewService.Review(c, calc);
                items.Add((c, calc, rev));
            }

            string html = ConnectionReportService.GenerateBatchHtmlReport("工业厂房钢结构节点深化汇总报告", items);
            string md = ConnectionReportService.GenerateBatchMarkdownReport("工业厂房钢结构节点深化汇总报告", items);

            foreach (var c in cases)
            {
                Assert.Contains(c.ConnectionId, html);
                Assert.Contains(c.ConnectionId, md);
            }
            Assert.Contains("<!DOCTYPE html>", html, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@media print", html);
        }

        [Fact]
        public void EndToEnd_ExportAllSixNodes_DeliverablesToArtifacts()
        {
            string outDir = "/working_dir/c_2944f4cb13df0555/artifacts/file_generation/ttl=63d/output/connection_detailing_demo";
            var cases = BuildStandardSixNodeCases();
            var (batchHtmlPath, batchMdPath, dxfPaths) = ConnectionDetailingPipeline.ExecuteBatchAndExport(
                "某工业厂房钢结构节点深化工程（6类典型节点）",
                cases,
                outDir);

            Assert.True(File.Exists(batchHtmlPath));
            Assert.True(File.Exists(batchMdPath));
            Assert.Equal(6, dxfPaths.Count);
            foreach (var dxf in dxfPaths)
            {
                Assert.True(File.Exists(dxf));
                Assert.True(new FileInfo(dxf).Length > 2000);
            }
        }
    }
}
