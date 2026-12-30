using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// 8 类工业高频与特种参数化钢结构构件完整工程设计输入参数
    /// 覆盖：空间网架、焊接箱形梁、双肢格构柱、冷弯薄壁檩条、单轨电动葫芦梁、
    /// 自立式钢烟囱、撬装设备底座、圆形钢筒仓与锥形漏斗
    /// </summary>
    public sealed class ParametricComponentDesignInput
    {
        // --- 工程与构件标识 ---
        public string ComponentId { get; set; } = "GJ-01";
        /// <summary>型钢规格 / 截面代号（报告展示用，来自实际参数化截面的 ColumnSection/BeamSection/BraceSection）。</summary>
        public string SectionDesignation { get; set; } = string.Empty;
        public string ComponentName { get; set; } = "焊接箱形截面主梁";
        public string ProjectName { get; set; } = "工业钢结构参数化工程";
        public string Designer { get; set; } = "SteelStructureSuite";
        public string Reviewer { get; set; } = "规范复核引擎";
        public ParametricStructureType ComponentType { get; set; } = ParametricStructureType.BoxGirderBeam;
        public SteelGrade SteelGrade { get; set; } = SteelGrade.Q355;
        // Explicit geometry-only taper; never interpret as a prismatic stock check.
        public double? MemberTaperEndDiameterMm { get; set; }
        public bool IsFoldedPlate90 { get; set; }

        /// <summary>结构重要性系数 γ0（GB 50017-2017 第 3.2.1 条）</summary>
        public double ImportanceFactorGamma0 { get; set; } = 1.0;

        /// <summary>荷载综合分项系数（用于由设计值反推正常使用标准值验算挠度）</summary>
        public double LoadFactorForService { get; set; } = 1.30;

        // --- 主体几何尺寸 (mm) ---
        /// <summary>跨度 / 长度 / 柱高 / 烟囱总高 (mm)</summary>
        public double SpanMm { get; set; } = 12000.0;

        /// <summary>宽度 / 网架Y向跨度 / 格构柱肢距 / 檩距 / 撬块宽 (mm)</summary>
        public double WidthMm { get; set; } = 6000.0;

        /// <summary>高度 / 网架高度 / 筒仓直筒段高度 (mm)</summary>
        public double HeightMm { get; set; } = 1500.0;

        /// <summary>截面高度 h (mm)</summary>
        public double SectionHeightMm { get; set; } = 700.0;

        /// <summary>截面宽度 b (mm)</summary>
        public double SectionWidthMm { get; set; } = 360.0;

        /// <summary>腹板厚度 tw (mm)</summary>
        public double WebThicknessMm { get; set; } = 12.0;

        /// <summary>翼缘厚度 tf (mm)</summary>
        public double FlangeThicknessMm { get; set; } = 18.0;

        /// <summary>壁厚 / 薄壁厚度 / 管壁厚 t (mm)</summary>
        public double WallThicknessMm { get; set; } = 10.0;

        /// <summary>直径 D（烟囱外径 / 筒仓内径 / 网架主弦圆管外径，mm）</summary>
        public double DiameterMm { get; set; } = 2400.0;

        /// <summary>卷边长度 c（冷弯薄壁卷边 C/Z 型钢檩条，mm）</summary>
        public double LipLengthMm { get; set; } = 20.0;

        /// <summary>屋面坡度角 α（度，用于檩条双向受弯分解）</summary>
        public double RoofSlopeDeg { get; set; } = 6.0;

        /// <summary>拉条道数（0=无拉条，1=跨中一道拉条，2=三分点两道拉条）</summary>
        public int SagRodCount { get; set; } = 1;

        /// <summary>锥形漏斗高度 Hh (mm，用于圆形钢筒仓)</summary>
        public double HopperHeightMm { get; set; } = 3600.0;

        /// <summary>漏斗下口直径 Do (mm，用于圆形钢筒仓)</summary>
        public double HopperOutletDiameterMm { get; set; } = 600.0;

        /// <summary>四点起吊主梁悬臂长度 Lc (mm，用于撬装设备底座)</summary>
        public double CantileverLengthMm { get; set; } = 800.0;

        // --- 荷载与介质参数 ---
        /// <summary>线均布荷载设计值 q (kN/m)</summary>
        public double UniformLoadKnPerM { get; set; } = 32.0;

        /// <summary>面均布荷载设计值 qA (kN/m²)</summary>
        public double AreaLoadKnPerM2 { get; set; } = 1.8;

        /// <summary>集中荷载 / 起吊荷载 / 柱轴压设计值 / 设备总重设计值 P 或 N (kN)</summary>
        public double ConcentratedLoadKn { get; set; } = 50.0;

        /// <summary>基本风压 / 风吸力标准值 w0 (kN/m²)</summary>
        public double WindPressureKnPerM2 { get; set; } = 0.55;

        /// <summary>散料重力密度 γ (kN/m³，用于圆形钢筒仓)</summary>
        public double BulkDensityKnPerM3 { get; set; } = 16.0;

        /// <summary>散料内摩擦角 φ (度，用于圆形钢筒仓)</summary>
        public double FrictionAngleDeg { get; set; } = 32.0;

        /// <summary>散料与钢仓壁摩擦系数 μ（一般取 0.35~0.45）</summary>
        public double WallFrictionCoeff { get; set; } = 0.40;

        /// <summary>动力系数 ψ（单轨电动葫芦 1.10~1.25；撬块起吊 1.50）</summary>
        public double DynamicFactor { get; set; } = 1.20;

        /// <summary>电动葫芦小车总轮数（通常为 4 轮，单侧 2 轮）</summary>
        public int WheelCount { get; set; } = 4;

        // --- 网格、加劲肋与连接构造参数 ---
        /// <summary>X 向网格数 / 节间数</summary>
        public int GridCountX { get; set; } = 8;

        /// <summary>Y 向网格数 / 次梁数</summary>
        public int GridCountY { get; set; } = 6;

        /// <summary>加劲肋 / 横隔板 / 缀条节间间距 a (mm)</summary>
        public double StiffenerSpacingMm { get; set; } = 1200.0;

        /// <summary>空间网架是否采用螺栓球节点（false = 焊接空心球，true = 螺栓球）</summary>
        public bool UseBoltedBallNode { get; set; } = false;

        /// <summary>底部锚栓数量（自立式钢烟囱等）</summary>
        public int AnchorBoltCount { get; set; } = 16;

        /// <summary>底部锚栓直径 (mm)</summary>
        public int AnchorBoltDiameterMm { get; set; } = 36;

        /// <summary>底部基础环板宽度 (mm，钢烟囱)</summary>
        public double BaseRingWidthMm { get; set; } = 260.0;

        /// <summary>底部基础环板厚度 (mm，钢烟囱)</summary>
        public double BaseRingThicknessMm { get; set; } = 28.0;

        /// <summary>撬块吊耳板厚度 (mm)</summary>
        public double LiftingLugThicknessMm { get; set; } = 20.0;

        /// <summary>撬块吊耳销轴孔径 (mm)</summary>
        public double LiftingPinDiameterMm { get; set; } = 36.0;

        /// <summary>基础混凝土强度等级</summary>
        public string ConcreteGrade { get; set; } = "C30";

        /// <summary>
        /// 为指定的 8 类新增参数化构件创建合理、可直接通过规范验算的典型工程默认输入
        /// </summary>
        public static ParametricComponentDesignInput CreateDefaultFor(ParametricStructureType type)
        {
            switch (type)
            {
                case ParametricStructureType.SpaceGridTruss:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "WJ-01",
                        ComponentName = "正放四角锥空间网架单元",
                        ComponentType = ParametricStructureType.SpaceGridTruss,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 24000,
                        WidthMm = 18000,
                        HeightMm = 1500,
                        DiameterMm = 114,
                        WallThicknessMm = 4.5,
                        AreaLoadKnPerM2 = 1.8,
                        GridCountX = 8,
                        GridCountY = 6,
                        UseBoltedBallNode = false
                    };

                case ParametricStructureType.BoxGirderBeam:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "XL-01",
                        ComponentName = "焊接箱形截面主梁",
                        ComponentType = ParametricStructureType.BoxGirderBeam,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 15000,
                        SectionHeightMm = 800,
                        SectionWidthMm = 420,
                        WebThicknessMm = 12,
                        FlangeThicknessMm = 20,
                        UniformLoadKnPerM = 36.0,
                        ConcentratedLoadKn = 80.0,
                        StiffenerSpacingMm = 1500
                    };

                case ParametricStructureType.LatticeLacedColumn:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GZ-01",
                        ComponentName = "双肢格构式缀条柱",
                        ComponentType = ParametricStructureType.LatticeLacedColumn,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 9000,
                        WidthMm = 600,
                        SectionHeightMm = 250,
                        SectionWidthMm = 125,
                        WebThicknessMm = 8,
                        FlangeThicknessMm = 12,
                        ConcentratedLoadKn = 1400.0,
                        StiffenerSpacingMm = 750
                    };

                case ParametricStructureType.PurlinGirtSystem:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "LT-01",
                        ComponentName = "冷弯薄壁卷边C型钢檩条与拉条系统",
                        ComponentType = ParametricStructureType.PurlinGirtSystem,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 6000,
                        WidthMm = 1500,
                        SectionHeightMm = 220,
                        SectionWidthMm = 75,
                        LipLengthMm = 20,
                        WallThicknessMm = 2.5,
                        AreaLoadKnPerM2 = 1.2,
                        WindPressureKnPerM2 = 0.55,
                        RoofSlopeDeg = 6.0,
                        SagRodCount = 1
                    };

                case ParametricStructureType.MonorailHoistBeam:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "DG-01",
                        ComponentName = "单轨电动葫芦悬挂工字钢梁",
                        ComponentType = ParametricStructureType.MonorailHoistBeam,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 6000,
                        SectionHeightMm = 360,
                        SectionWidthMm = 136,
                        WebThicknessMm = 10,
                        FlangeThicknessMm = 15.8,
                        ConcentratedLoadKn = 50.0,
                        DynamicFactor = 1.20,
                        WheelCount = 4
                    };

                case ParametricStructureType.SteelChimneyStack:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "YC-01",
                        ComponentName = "自立式工业钢烟囱塔筒",
                        ComponentType = ParametricStructureType.SteelChimneyStack,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 24000,
                        DiameterMm = 1600,
                        WallThicknessMm = 12,
                        WindPressureKnPerM2 = 0.55,
                        AnchorBoltCount = 16,
                        AnchorBoltDiameterMm = 36,
                        BaseRingWidthMm = 260,
                        BaseRingThicknessMm = 28
                    };

                case ParametricStructureType.EquipmentSkidBase:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "QZ-01",
                        ComponentName = "工业撬装设备钢结构底座",
                        ComponentType = ParametricStructureType.EquipmentSkidBase,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 6000,
                        WidthMm = 2600,
                        SectionHeightMm = 300,
                        SectionWidthMm = 150,
                        WebThicknessMm = 8,
                        FlangeThicknessMm = 12,
                        ConcentratedLoadKn = 180.0,
                        DynamicFactor = 1.50,
                        CantileverLengthMm = 800,
                        GridCountY = 5,
                        LiftingLugThicknessMm = 20,
                        LiftingPinDiameterMm = 36
                    };

                case ParametricStructureType.SteelSiloHopper:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "TC-01",
                        ComponentName = "圆形钢筒仓与锥形漏斗",
                        ComponentType = ParametricStructureType.SteelSiloHopper,
                        SteelGrade = SteelGrade.Q355,
                        DiameterMm = 6000,
                        HeightMm = 12000,
                        WallThicknessMm = 8,
                        HopperHeightMm = 3600,
                        HopperOutletDiameterMm = 600,
                        BulkDensityKnPerM3 = 16.0,
                        FrictionAngleDeg = 32.0,
                        WallFrictionCoeff = 0.40
                    };

                // 依据 JTG D64-2015 第 5 章 / JTG/T D64-01-2015 / GB/T 714-2015：
                // 单箱双室钢箱梁桥：桥宽 12~18m（取 12m）、3 道腹板（2 室）、顶板 20mm（含 U 肋加厚）/ 腹板 14mm / 横隔板间距 2.5m
                case ParametricStructureType.SteelBoxGirderBridge:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GXL-01",
                        ComponentName = "单箱双室钢箱梁桥",
                        ComponentType = ParametricStructureType.SteelBoxGirderBridge,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 30000,
                        WidthMm = 12000,
                        HeightMm = 1800,
                        SectionHeightMm = 1800,
                        SectionWidthMm = 8000,
                        WebThicknessMm = 14,
                        FlangeThicknessMm = 20,
                        StiffenerSpacingMm = 2500,
                        UniformLoadKnPerM = 95.0,
                        GridCountX = 12,
                        GridCountY = 2
                    };

                // 依据 JTG D64-2015 第 5 章 / JTG/T D64-01-2015：
                // 单箱单室钢箱梁桥：中小跨径（30m），高跨比 1/21.4 ∈ [1/30, 1/20]，桥宽 10m ∈ [8, 12]m，梁高 1.4m ∈ [1.2, 2.0]m，
                // 2 道斜腹板（倾角约 1:5），顶板 16mm / 底板 14mm / 腹板 14mm / 横隔板间距 2.0m
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GXLS-01",
                        ComponentName = "单箱单室钢箱梁桥",
                        ComponentType = ParametricStructureType.SteelBoxGirderBridgeSingleCell,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 30000,
                        WidthMm = 10000,
                        HeightMm = 1400,
                        SectionHeightMm = 1400,
                        SectionWidthMm = 5600,
                        WebThicknessMm = 14,
                        FlangeThicknessMm = 16,
                        StiffenerSpacingMm = 2000,
                        UniformLoadKnPerM = 75.0,
                        GridCountX = 15,
                        GridCountY = 1
                    };

                // 依据 JTG D64-2015 第 5 章 / JTG/T D64-01-2015：
                // 单箱多室钢箱梁桥：宽桥面 22m ∈ [18, 30]m，跨径 45m，梁高 2.0m（高跨比 1/22.5 ∈ [1/30, 1/20]），
                // GridCountY=4 室（5 道腹板，腹板间距 4.0m ∈ [3, 5]m），顶板 18mm / 腹板 16mm / 横隔板间距 2.5m
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GXLM-01",
                        ComponentName = "单箱多室钢箱梁桥",
                        ComponentType = ParametricStructureType.SteelBoxGirderBridgeMultiCell,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 45000,
                        WidthMm = 22000,
                        HeightMm = 2000,
                        SectionHeightMm = 2000,
                        SectionWidthMm = 16000,
                        WebThicknessMm = 16,
                        FlangeThicknessMm = 18,
                        StiffenerSpacingMm = 2500,
                        UniformLoadKnPerM = 145.0,
                        GridCountX = 18,
                        GridCountY = 4
                    };

                // 依据 JTG D64-2015 / JTG/T D64-01-2015 / 大跨斜拉桥扁平流线型箱梁工程统计（苏通/润扬/港珠澳）：
                // 跨径 90m，桥面宽 28m，梁高 3.0m（高宽比 1/9.33 ∈ [1/12, 1/8]，高跨比 1/30 ∈ [1/35, 1/25]），
                // 双侧流线型风嘴悬臂各 3.0m ∈ [2, 4]m，3 主箱室（4 道腹板），顶板 18mm / 腹板 16mm / 横隔板间距 2.5m
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GXLX-01",
                        ComponentName = "扁平流线型钢箱梁桥",
                        ComponentType = ParametricStructureType.SteelBoxGirderBridgeStreamlined,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 90000,
                        WidthMm = 28000,
                        HeightMm = 3000,
                        SectionHeightMm = 3000,
                        SectionWidthMm = 22000,
                        WebThicknessMm = 16,
                        FlangeThicknessMm = 18,
                        StiffenerSpacingMm = 2500,
                        UniformLoadKnPerM = 160.0,
                        GridCountX = 36,
                        GridCountY = 3
                    };

                case ParametricStructureType.SteelTiedArchBridge:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "XGG-01",
                        ComponentName = "系杆拱桥（钢管拱）",
                        ComponentType = ParametricStructureType.SteelTiedArchBridge,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 80000,
                        WidthMm = 12000,
                        HeightMm = 16000,
                        DiameterMm = 800,
                        WallThicknessMm = 20,
                        SectionHeightMm = 1200,
                        SectionWidthMm = 600,
                        WebThicknessMm = 16,
                        FlangeThicknessMm = 24,
                        GridCountX = 17,
                        GridCountY = 5,
                        UniformLoadKnPerM = 110.0
                    };

                case ParametricStructureType.SteelTrussGirderBridge:
                    return new ParametricComponentDesignInput
                    {
                        ComponentId = "GHL-01",
                        ComponentName = "钢桁梁桥",
                        ComponentType = ParametricStructureType.SteelTrussGirderBridge,
                        SteelGrade = SteelGrade.Q355,
                        SpanMm = 60000,
                        WidthMm = 10000,
                        HeightMm = 8000,
                        SectionHeightMm = 600,
                        SectionWidthMm = 450,
                        WebThicknessMm = 16,
                        FlangeThicknessMm = 24,
                        GridCountX = 8,
                        GridCountY = 2,
                        UniformLoadKnPerM = 105.0
                    };

                default:
                    return SteelStructureSuite.Services.Engineering.ParametricComponentEngineeringService.CreateDefaultInputForRemainingType(type);
            }
        }
    }

    /// <summary>参数化构件零件与材料 BOM 明细项</summary>
    public sealed class ComponentBomItem
    {
        /// <summary>件号（如 UG-1、PL-1、B-1）</summary>
        public string PartMark { get; set; } = string.Empty;

        /// <summary>零件/构件名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>截面/规格型号</summary>
        public string Specification { get; set; } = string.Empty;

        /// <summary>材质牌号</summary>
        public string Material { get; set; } = "Q355B";

        /// <summary>单件长度或几何尺寸说明</summary>
        public string DimensionText { get; set; } = string.Empty;

        /// <summary>数量（件/根/套）</summary>
        public int Quantity { get; set; } = 1;

        /// <summary>单重 (kg)</summary>
        public double UnitWeightKg { get; set; }

        /// <summary>总重 (kg)</summary>
        public double TotalWeightKg { get; set; }

        /// <summary>加工或安装备注</summary>
        public string Remark { get; set; } = string.Empty;
    }

    /// <summary>参数化钢结构构件完整工程计算、复核、BOM、详图与报告结果</summary>
    public sealed class ParametricComponentResult
    {
        public ParametricComponentDesignInput Input { get; set; }
        public DateTime CalculatedAtUtc { get; set; } = DateTime.UtcNow;
        public string ComponentTypeName { get; set; } = string.Empty;
        public string GoverningCode { get; set; } = string.Empty;
        public Dictionary<string, string> DesignSummary { get; set; } = new Dictionary<string, string>();
        public List<CalculationStep> Steps { get; set; } = new List<CalculationStep>();
        public ConnectionReviewResult Review { get; set; } = new ConnectionReviewResult();
        public List<ComponentBomItem> BomItems { get; set; } = new List<ComponentBomItem>();
        public double TotalWeightKg { get; set; }
        public double MaxUtilizationRatio { get; set; }
        public bool IsSafe { get; set; }
        public string SummaryConclusion { get; set; } = string.Empty;
        public ConnectionDrawingSheet DrawingSheet { get; set; } = new ConnectionDrawingSheet();
        public string DxfContent { get; set; } = string.Empty;
        /// <summary>Legacy 内部 Markdown 文本，仅用于兼容旧调用；用户入口统一输出 HTML + 原生 DWG。</summary>
        public string MarkdownReport { get; set; } = string.Empty;
        public string HtmlReport { get; set; } = string.Empty;
    }
}
