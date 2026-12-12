using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ExtendedEngineeringSuiteTests
    {
        // =====================================================================
        // 一、新增 6 类深化节点（总计 12 类全覆盖）
        // =====================================================================

        public static List<ConnectionDesignInput> BuildExtendedSixNodeCases()
        {
            return new List<ConnectionDesignInput>
            {
                // 节点 7：梁-柱双角钢高强螺栓铰接（16G519 / GB 50017）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-07",
                    NodeLabel = "梁柱双角钢高强螺栓铰接",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.BeamColumnDoubleAngleShear,
                    MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                    SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    ShearKn = 180,
                    MomentKnM = 0,
                    AxialKn = 0,
                    DoubleAngleLegMm = 100,
                    DoubleAngleThicknessMm = 10,
                    PlateThicknessMm = 10,
                    PlateWidthMm = 100,
                    PlateHeightMm = 290,
                    EndClearanceMm = 10,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 1,
                    BoltPitchMm = 70,
                    BoltGaugeMm = 110,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 40,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 2
                },

                // 节点 8：钢柱现场高强螺栓拼接（16G519 / GB 50017 第 12.2 节）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-08",
                    NodeLabel = "钢柱现场翼缘+腹板高强螺栓拼接",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.ColumnSpliceBolted,
                    MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    AxialKn = -1200,
                    ShearKn = 120,
                    MomentKnM = 140,
                    PlateThicknessMm = 10,
                    PlateWidthMm = 240,
                    PlateHeightMm = 440,
                    ColumnSpliceFillerThicknessMm = 0,
                    FlangeSplicePlateThicknessMm = 16,
                    FlangeSplicePlateWidthMm = 320,
                    FlangeSplicePlateLengthMm = 920,
                    FlangeBoltRowsPerSide = 5,
                    FlangeBoltColumns = 2,
                    BoltKind = BoltConnectionKind.HighStrengthFriction,
                    BoltGrade = BoltGrade.Grade10_9S,
                    BoltDiameterMm = 20,
                    BoltRows = 4,
                    BoltColumns = 2,
                    BoltPitchMm = 75,
                    BoltGaugeMm = 120,
                    EdgeDistanceMm = 45,
                    EndDistanceMm = 45,
                    SurfaceTreatment = SurfaceTreatment.Sandblasted,
                    FrictionFacesCount = 2
                },

                // 节点 9：门式刚架屋脊双坡外伸端板拼接（GB 51022-2015 第 10.2 节）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-09",
                    NodeLabel = "门式刚架屋脊双坡外伸端板拼接",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.PortalFrameRidgeEndPlate,
                    MainSection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                    SecondarySection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    RoofSlopeRatio = 0.10,
                    MomentKnM = 150,
                    ShearKn = 85,
                    AxialKn = -60,
                    PlateThicknessMm = 22,
                    PlateWidthMm = 220,
                    PlateHeightMm = 610,
                    IsExtendedEndPlate = true,
                    EndPlateTopExtensionMm = 80,
                    EndPlateBottomExtensionMm = 80,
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
                    WebFilletLegMm = 8
                },

                // 节点 10：钢柱悬臂牛腿深化节点（GB 50017 / 16G519）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-10",
                    NodeLabel = "钢柱悬臂牛腿托座深化节点",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.CantileverCorbelBracket,
                    MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    SecondarySection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    ShearKn = 320,
                    MomentKnM = 0,
                    AxialKn = 0,
                    CorbelCantileverLengthMm = 550,
                    CorbelRootDepthMm = 500,
                    CorbelTipDepthMm = 300,
                    PlateThicknessMm = 14,
                    PlateWidthMm = 220,
                    PlateHeightMm = 500,
                    HasColumnWebStiffener = true,
                    ColumnStiffenerThicknessMm = 16,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade1,
                    IsFlangeFullPenetrationWeld = true,
                    FlangeFilletLegMm = 10,
                    WebFilletLegMm = 8,
                    StiffenerFilletLegMm = 8
                },

                // 节点 11：圆管直接相贯焊接 K/T 节点（GB 50017-2017 第 13 章）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-11",
                    NodeLabel = "圆管直接相贯焊接K型管节点",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.TubularKTJointWelded,
                    MainSection = new SectionProfile { Name = "P299x12", Shape = SectionShapeType.PipeTube, H = 299, B = 299, Tw = 12, Tf = 12 },
                    SecondarySection = new SectionProfile { Name = "P168x8", Shape = SectionShapeType.PipeTube, H = 168, B = 168, Tw = 8, Tf = 8 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    IntersectionAngleDeg = 45.0,
                    TubularGapMm = 45.0,
                    IsRectangularTubularJoint = false,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    AxialKn = 260,
                    ShearKn = 0,
                    MomentKnM = 0,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    WebFilletLegMm = 8
                },

                // 节点 12：埋入式钢柱脚深化节点（GB 50017 第 12.7 节 / JGJ 99）
                new ConnectionDesignInput
                {
                    ConnectionId = "JD-12",
                    NodeLabel = "埋入式钢柱脚深化节点",
                    ProjectName = "工业钢结构全扩展深化工程",
                    ConnectionType = ConnectionType.ColumnBaseEmbedded,
                    MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                    MainSteelGrade = SteelGrade.Q355,
                    SecondarySteelGrade = SteelGrade.Q355,
                    PlateSteelGrade = SteelGrade.Q355,
                    SeismicIntensity = 7,
                    ImportanceFactorGamma0 = 1.0,
                    SeismicFactorGammaRE = 0.85,
                    AxialKn = -1600,
                    ShearKn = 180,
                    MomentKnM = 220,
                    PlateThicknessMm = 26,
                    PlateWidthMm = 500,
                    PlateHeightMm = 500,
                    EmbeddedDepthMm = 950,
                    EmbeddedConcreteCoverMm = 300,
                    ConcreteGrade = "C35",
                    FoundationWidthMm = 1200,
                    FoundationLengthMm = 1200,
                    WeldElectrode = WeldElectrode.E50,
                    WeldQualityGrade = WeldQualityGrade.Grade2,
                    FlangeFilletLegMm = 10,
                    WebFilletLegMm = 10
                }
            };
        }

        [Fact]
        public void ExtendedSixConnections_FullPipeline_AllPassAndExport()
        {
            var cases = BuildExtendedSixNodeCases();
            foreach (var input in cases)
            {
                var pkg = ConnectionDetailingPipeline.Execute(input);
                Assert.NotNull(pkg.Calculation);
                Assert.NotEmpty(pkg.Calculation.Steps);
                Assert.All(pkg.Calculation.Steps, s =>
                {
                    Assert.False(double.IsNaN(s.UtilizationRatio), $"{input.ConnectionId}:{s.Name} NaN");
                    Assert.False(double.IsInfinity(s.UtilizationRatio), $"{input.ConnectionId}:{s.Name} Inf");
                    Assert.False(string.IsNullOrWhiteSpace(s.ClauseReference));
                });
                Assert.True(pkg.Calculation.IsStrengthSafe, $"{input.ConnectionId} 承载力应安全, η_max={pkg.Calculation.MaxUtilizationRatio:F3}");
                Assert.True(pkg.Review.FailCount == 0,
                    $"{input.ConnectionId} FailCount={pkg.Review.FailCount}: " +
                    string.Join("; ", pkg.Review.Findings.Where(f => f.Severity == CheckSeverity.Fail).Select(f => $"[{f.CodeClause}] {f.Title}: {f.ActualValue} vs {f.RequiredValue}")));
                Assert.Contains("AC1015", pkg.DxfContent);
                Assert.Contains("EOF", pkg.DxfContent);
                Assert.DoesNotContain("NaN", pkg.DxfContent);
            }
        }

        [Fact]
        public void TubularKTJoint_OutOfGB50017Scope_FlaggedByReview()
        {
            var input = BuildExtendedSixNodeCases()[4]; // JD-11 相贯管节点
            input.IntersectionAngleDeg = 20.0; // < 30° 违反 GB 50017 表 13.1.2
            input.TubularGapMm = 5.0;          // < t1 + t2 违反间隙要求
            var calc = ConnectionCalculationService.Calculate(input);
            var rev = ConnectionReviewService.Review(input, calc);
            Assert.Equal(CheckSeverity.Fail, rev.OverallStatus);
            Assert.Contains(rev.Findings, f => f.Severity == CheckSeverity.Fail && f.CodeClause.Contains("13."));
        }

        [Fact]
        public void EmbeddedColumnBase_ShallowEmbedment_FlaggedByReview()
        {
            var input = BuildExtendedSixNodeCases()[5]; // JD-12 埋入式柱脚
            input.EmbeddedDepthMm = 400.0; // < 2.5 * 350 = 875mm
            input.ConcreteGrade = "C20";   // < C30
            var calc = ConnectionCalculationService.Calculate(input);
            var rev = ConnectionReviewService.Review(input, calc);
            Assert.Equal(CheckSeverity.Fail, rev.OverallStatus);
            Assert.True(rev.FailCount >= 2);
        }

        // =====================================================================
        // 二、新增 8 类工业管道支吊架（HG/T 21629 / GB/T 17116 / SH/T 3073）
        // =====================================================================

        public static List<PipeSupportDesignInput> BuildAllEightPipeSupportCases()
        {
            return new List<PipeSupportDesignInput>
            {
                new PipeSupportDesignInput { SupportId = "PS-01", SupportType = ParametricStructureType.PipeSpringHanger, PipeDnMm = 200, PipeOuterDiaMm = 219.1, VerticalLoadKn = 22.0, ThermalDispZMm = -18.0, SpringRateNPerMm = 140.0, RodDiameterMm = 20, SpanOrCantileverMm = 1400 },
                new PipeSupportDesignInput { SupportId = "PS-02", SupportType = ParametricStructureType.PipeConstantSpringHanger, PipeDnMm = 300, PipeOuterDiaMm = 323.9, VerticalLoadKn = 38.0, ThermalDispZMm = -65.0, RodDiameterMm = 24, SpanOrCantileverMm = 1800 },
                new PipeSupportDesignInput { SupportId = "PS-03", SupportType = ParametricStructureType.PipeGuideStopSupport, PipeDnMm = 250, PipeOuterDiaMm = 273.0, VerticalLoadKn = 26.0, LateralForceKn = 14.0, AxialForceKn = 8.0, ThermalDispXMm = 45.0, SupportHeightMm = 150 },
                new PipeSupportDesignInput { SupportId = "PS-04", SupportType = ParametricStructureType.PipeAnchorFixedSupport, PipeDnMm = 200, PipeOuterDiaMm = 219.1, VerticalLoadKn = 30.0, AxialForceKn = 45.0, LateralForceKn = 18.0, MomentKnM = 6.5, SupportHeightMm = 150 },
                new PipeSupportDesignInput { SupportId = "PS-05", SupportType = ParametricStructureType.PipeSlidingPtfeShoe, PipeDnMm = 300, PipeOuterDiaMm = 323.9, VerticalLoadKn = 42.0, ThermalDispXMm = 60.0, ThermalDispYMm = 5.0, FrictionCoeff = 0.08, SupportHeightMm = 150, ShoeLengthMm = 400, PlateThicknessMm = 14 },
                new PipeSupportDesignInput { SupportId = "PS-06", SupportType = ParametricStructureType.PipeCryogenicInsulatedSupport, PipeDnMm = 200, PipeOuterDiaMm = 219.1, OperatingTempC = -104.0, InsulationThicknessMm = 140.0, VerticalLoadKn = 18.0, CryoBlockAllowableMpa = 1.2, SupportHeightMm = 200, ShoeLengthMm = 350 },
                new PipeSupportDesignInput { SupportId = "PS-07", SupportType = ParametricStructureType.PipeRiserClampSupport, PipeDnMm = 250, PipeOuterDiaMm = 273.0, VerticalLoadKn = 34.0, MomentKnM = 1.5, SupportHeightMm = 150 },
                new PipeSupportDesignInput { SupportId = "PS-08", SupportType = ParametricStructureType.PipeSwayBraceSnubber, PipeDnMm = 200, PipeOuterDiaMm = 219.1, AxialForceKn = 24.0, LateralForceKn = 18.0, RodDiameterMm = 24, SpanOrCantileverMm = 1500 }
            };
        }

        [Fact]
        public void AllEightPipeSupports_ExecuteAndVerify()
        {
            var cases = BuildAllEightPipeSupportCases();
            foreach (var input in cases)
            {
                var res = PipeSupportEngineeringService.Execute(input);
                Assert.NotNull(res);
                Assert.NotEmpty(res.Steps);
                Assert.All(res.Steps, s =>
                {
                    Assert.False(double.IsNaN(s.UtilizationRatio), $"{input.SupportId}:{s.Name} NaN");
                    Assert.False(double.IsInfinity(s.UtilizationRatio), $"{input.SupportId}:{s.Name} Inf");
                    Assert.False(string.IsNullOrWhiteSpace(s.ClauseReference));
                });
                Assert.True(res.IsSafe, $"{input.SupportId} ({input.SupportType}) 应安全, η_max={res.MaxUtilizationRatio:F3}");
                Assert.True(res.Review.FailCount == 0,
                    $"{input.SupportId} FailCount={res.Review.FailCount}: " +
                    string.Join("; ", res.Review.Findings.Where(f => f.Severity == CheckSeverity.Fail).Select(f => $"[{f.CodeClause}] {f.Title}: {f.ActualValue}")));
                Assert.NotEmpty(res.Parts);
                Assert.True(res.TotalWeightKg > 0);
                Assert.Contains("AC1015", res.DxfContent);
                Assert.Contains("EOF", res.DxfContent);
                Assert.DoesNotContain("NaN", res.DxfContent);
                Assert.Contains("<html", res.HtmlReport, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("计算依据、公式过程与来源", res.HtmlReport);
                Assert.Contains("人工复核", res.HtmlReport);
            }
        }

        [Fact]
        public void SpringHanger_ExcessiveLoadVariation_Flagged()
        {
            var input = BuildAllEightPipeSupportCases()[0];
            input.VerticalLoadKn = 10.0;
            input.ThermalDispZMm = -45.0;
            input.SpringRateNPerMm = 250.0; // ΔF = 11.25 kN -> 变化率 112.5% >> 25%
            var res = PipeSupportEngineeringService.Execute(input);
            Assert.False(res.IsSafe);
            Assert.Equal(CheckSeverity.Fail, res.Review.OverallStatus);
        }

        // =====================================================================
        // 三、新增 8 类工业与特种参数化钢结构构件（JGJ 7 / GB 50017 / GB 50051 / GB 50077）
        // =====================================================================

        public static List<ParametricComponentDesignInput> BuildAllEightParametricComponentCases()
        {
            return new List<ParametricComponentDesignInput>
            {
                new ParametricComponentDesignInput { ComponentId = "GJ-01", ComponentName = "正放四角锥空间网架单元", ComponentType = ParametricStructureType.SpaceGridTruss, SteelGrade = SteelGrade.Q355, SpanMm = 18000, WidthMm = 12000, HeightMm = 1400, GridCountX = 9, GridCountY = 6, AreaLoadKnPerM2 = 1.6, DiameterMm = 114, WallThicknessMm = 5.0 },
                new ParametricComponentDesignInput { ComponentId = "GJ-02", ComponentName = "焊接箱形截面主梁", ComponentType = ParametricStructureType.BoxGirderBeam, SteelGrade = SteelGrade.Q355, SpanMm = 12000, SectionHeightMm = 750, SectionWidthMm = 380, WebThicknessMm = 12, FlangeThicknessMm = 20, UniformLoadKnPerM = 36.0, StiffenerSpacingMm = 1200 },
                new ParametricComponentDesignInput { ComponentId = "GJ-03", ComponentName = "双肢格构式缀条柱", ComponentType = ParametricStructureType.LatticeLacedColumn, SteelGrade = SteelGrade.Q355, SpanMm = 9000, WidthMm = 600, SectionHeightMm = 250, SectionWidthMm = 125, WebThicknessMm = 8, FlangeThicknessMm = 12, ConcentratedLoadKn = 1200, StiffenerSpacingMm = 900 },
                new ParametricComponentDesignInput { ComponentId = "GJ-04", ComponentName = "冷弯卷边C型钢屋面檩条系统", ComponentType = ParametricStructureType.PurlinGirtSystem, SteelGrade = SteelGrade.Q355, SpanMm = 6000, WidthMm = 1500, SectionHeightMm = 220, SectionWidthMm = 75, LipLengthMm = 20, WallThicknessMm = 2.5, RoofSlopeDeg = 6.0, SagRodCount = 2, AreaLoadKnPerM2 = 1.1, WindPressureKnPerM2 = 0.45 },
                new ParametricComponentDesignInput { ComponentId = "GJ-05", ComponentName = "单轨电动葫芦悬挂工字钢梁", ComponentType = ParametricStructureType.MonorailHoistBeam, SteelGrade = SteelGrade.Q355, SpanMm = 6000, SectionHeightMm = 360, SectionWidthMm = 140, WebThicknessMm = 10, FlangeThicknessMm = 16, ConcentratedLoadKn = 50, DynamicFactor = 1.20, WheelCount = 4 },
                new ParametricComponentDesignInput { ComponentId = "GJ-06", ComponentName = "自立式工业钢烟囱塔筒", ComponentType = ParametricStructureType.SteelChimneyStack, SteelGrade = SteelGrade.Q355, SpanMm = 30000, DiameterMm = 2000, WallThicknessMm = 18, WindPressureKnPerM2 = 0.55, AnchorBoltCount = 16 },
                new ParametricComponentDesignInput { ComponentId = "GJ-07", ComponentName = "工业撬装设备钢结构底座", ComponentType = ParametricStructureType.EquipmentSkidBase, SteelGrade = SteelGrade.Q355, SpanMm = 6000, WidthMm = 2800, SectionHeightMm = 250, SectionWidthMm = 250, WebThicknessMm = 9, FlangeThicknessMm = 14, ConcentratedLoadKn = 140, CantileverLengthMm = 750, DynamicFactor = 1.50, GridCountY = 5 },
                new ParametricComponentDesignInput { ComponentId = "GJ-08", ComponentName = "圆形钢筒仓与锥形漏斗", ComponentType = ParametricStructureType.SteelSiloHopper, SteelGrade = SteelGrade.Q355, DiameterMm = 6000, HeightMm = 10000, HopperHeightMm = 3600, HopperOutletDiameterMm = 600, WallThicknessMm = 10, BulkDensityKnPerM3 = 15.0, FrictionAngleDeg = 32.0, WallFrictionCoeff = 0.40 }
            };
        }

        [Fact]
        public void AllEightParametricComponents_ExecuteAndVerify()
        {
            var cases = BuildAllEightParametricComponentCases();
            foreach (var input in cases)
            {
                var res = ParametricComponentEngineeringService.Execute(input);
                Assert.NotNull(res);
                Assert.NotEmpty(res.Steps);
                Assert.All(res.Steps, s =>
                {
                    Assert.False(double.IsNaN(s.UtilizationRatio), $"{input.ComponentId}:{s.Name} NaN");
                    Assert.False(double.IsInfinity(s.UtilizationRatio), $"{input.ComponentId}:{s.Name} Inf");
                    Assert.False(string.IsNullOrWhiteSpace(s.ClauseReference));
                });
                Assert.True(res.IsSafe, $"{input.ComponentId} ({input.ComponentType}) 应安全, η_max={res.MaxUtilizationRatio:F3}");
                Assert.True(res.Review.FailCount == 0,
                    $"{input.ComponentId} FailCount={res.Review.FailCount}: " +
                    string.Join("; ", res.Review.Findings.Where(f => f.Severity == CheckSeverity.Fail).Select(f => $"[{f.CodeClause}] {f.Title}: {f.ActualValue}")));
                Assert.NotEmpty(res.BomItems);
                Assert.True(res.TotalWeightKg > 0);
                Assert.Contains("AC1015", res.DxfContent);
                Assert.Contains("EOF", res.DxfContent);
                Assert.DoesNotContain("NaN", res.DxfContent);
                Assert.Contains("<html", res.HtmlReport, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("计算依据、公式过程与来源", res.HtmlReport);
                Assert.Contains("人工复核", res.HtmlReport);
            }
        }

        [Fact]
        public void SteelChimney_ExcessiveWindAndThinWall_FailsVerification()
        {
            var input = BuildAllEightParametricComponentCases()[5]; // GJ-06 钢烟囱
            input.SpanMm = 45000;
            input.WallThicknessMm = 4.0; // D/t = 500 严重局部失稳
            input.WindPressureKnPerM2 = 1.2;
            var res = ParametricComponentEngineeringService.Execute(input);
            Assert.False(res.IsSafe);
            Assert.Equal(CheckSeverity.Fail, res.Review.OverallStatus);
        }

        // =====================================================================
        // 四、全套 28 项（12 节点 + 8 支吊架 + 8 参数化构件）汇总成果一键导出
        // =====================================================================

        [Fact]
        public void EndToEnd_ExportAll28ExpandedDeliverables()
        {
            string rootOut = Path.Combine(Path.GetTempPath(), "SteelStructureSuite_Tests", "expanded_suite_demo");
            string connDir = Path.Combine(rootOut, "01_connections_12");
            string pipeDir = Path.Combine(rootOut, "02_pipe_supports_8");
            string compDir = Path.Combine(rootOut, "03_parametric_components_8");
            Directory.CreateDirectory(connDir);
            Directory.CreateDirectory(pipeDir);
            Directory.CreateDirectory(compDir);
            foreach (string dir in new[] { connDir, pipeDir, compDir })
            {
                foreach (string old in Directory.GetFiles(dir))
                    File.Delete(old);
            }

            // 1. 12 类深化节点
            var all12Nodes = new List<ConnectionDesignInput>();
            all12Nodes.AddRange(ConnectionDetailingTests.BuildStandardSixNodeCases());
            all12Nodes.AddRange(BuildExtendedSixNodeCases());
            string connHtml = ConnectionDetailingPipeline.ExportBatchHtmlToFile(
                "SteelStructureSuite 12类钢结构深化节点汇总工程",
                all12Nodes,
                Path.Combine(connDir, "节点深化汇总计算书与复核报告.html"));
            Assert.True(File.Exists(connHtml));
            Assert.False(File.Exists(Path.Combine(connDir, "节点深化汇总计算书与复核报告.md")));
            Assert.Contains("人工复核警告", File.ReadAllText(connHtml));
            Assert.Empty(Directory.GetFiles(connDir, "*.dxf"));

            // 2. 8 类新增工业管道支吊架
            var pipeResults = new List<PipeSupportEngineeringResult>();
            foreach (var p in BuildAllEightPipeSupportCases())
            {
                var r = PipeSupportEngineeringService.Execute(p);
                pipeResults.Add(r);
                File.WriteAllText(Path.Combine(pipeDir, $"{p.SupportId}_计算与复核报告.html"), r.HtmlReport, new UTF8Encoding(true));
            }
            string pipeBatchHtml = PipeSupportEngineeringService.GenerateBatchHtmlReport(pipeResults, "SteelStructureSuite 8类扩展管道支吊架汇总报告");
            File.WriteAllText(Path.Combine(pipeDir, "管道支吊架汇总计算书与复核报告.html"), pipeBatchHtml, new UTF8Encoding(true));
            Assert.Contains("人工复核", pipeBatchHtml);
            Assert.False(Directory.Exists(pipeDir) && Directory.GetFiles(pipeDir, "*.md").Length > 0);
            Assert.Empty(Directory.GetFiles(pipeDir, "*.dxf"));

            // 3. 8 类新增特种与工业参数化构件
            var compResults = new List<ParametricComponentResult>();
            foreach (var c in BuildAllEightParametricComponentCases())
            {
                var r = ParametricComponentEngineeringService.Execute(c);
                compResults.Add(r);
                File.WriteAllText(Path.Combine(compDir, $"{c.ComponentId}_计算与复核报告.html"), r.HtmlReport, new UTF8Encoding(true));
            }
            string compBatchHtml = ParametricComponentEngineeringService.GenerateBatchHtmlReport(compResults, "SteelStructureSuite 8类扩展参数化构件汇总报告");
            File.WriteAllText(Path.Combine(compDir, "参数化构件汇总计算书与复核报告.html"), compBatchHtml, new UTF8Encoding(true));
            Assert.Contains("人工复核", compBatchHtml);
            Assert.False(Directory.Exists(compDir) && Directory.GetFiles(compDir, "*.md").Length > 0);
            Assert.Empty(Directory.GetFiles(compDir, "*.dxf"));
        }
    }
}
