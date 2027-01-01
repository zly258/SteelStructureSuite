using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>无头建模 IR 指令类型（按拓扑阶段排序）。</summary>
    public enum ModelingIrOpKind
    {
        CreateAxisGrid = 0,
        GenerateGridMembers = 1,
        CreateStructure = 2,
        CreateZoneAssembly = 3,
        CreateConnection = 4,
        AssignAssemblyGroup = 5,
        CreateProfileExtrusion = 6,
        CreateProfileRevolution = 7,
        CreateSphericalJoint = 8,
        CreateWeldedGrating = 9,
        CreateCircularTubePath = 10,
        CreateClippedSteelStock = 11,
        CreateSphericalCap = 12,
        CreateEllipsoidalHead = 13,
        CreateTankShell = 14,
        CreateTankSpiralStair = 15,
        CreateTankRoofPlatform = 16,
        CreateSaddleSupport = 17
    }

    /// <summary>无头建模 IR 单步指令接口。</summary>
    public interface IModelingIrOp
    {
        string OpId { get; }
        ModelingIrOpKind Kind { get; }
        string SourceNodeId { get; }
        IReadOnlyList<string> DependsOn { get; }
    }

    /// <summary>1. 创建结构轴网 IR（对应 AxisGridBuilder.Draw）。</summary>
    public sealed class CreateAxisGridOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateAxisGrid;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GridId { get; set; }
        public AxisGridParams GridParams { get; set; }
    }

    /// <summary>2. 基于轴网联动生成柱/梁/平台/支撑 IR（对应 AxisGridModelingService.Generate*）。</summary>
    public sealed class GenerateGridMembersOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.GenerateGridMembers;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GridId { get; set; }
        public string MemberKind { get; set; }
        public AxisGridColumnOptions ColumnOptions { get; set; }
        public AxisGridBeamOptions BeamOptions { get; set; }
        public AxisGridPlatformOptions PlatformOptions { get; set; }
        public AxisGridBraceOptions BraceOptions { get; set; }
    }

    /// <summary>
    /// 与 SteelStructureParams 一一对应的无 AutoCAD 依赖构建参数包（供 Phase 2 DslCadExecutor 直接映射到 SteelStructureParams）。
    /// </summary>
    public sealed class DslStructureBuildSpec
    {
        public string Tag { get; set; } = "ST-01";
        public ParametricStructureType StructureType { get; set; }
        public DslWorldPoint Origin { get; set; } = new DslWorldPoint();
        public double Span { get; set; } = 3000.0;
        public double Length { get; set; } = 1500.0;
        public double Height { get; set; } = 3600.0;
        public double SubHeight { get; set; } = 1800.0;
        public int BayCount { get; set; } = 2;
        public string ColumnSection { get; set; } = "HW200x200x8x12";
        public string BeamSection { get; set; } = "HN300x150x6.5x9";
        public string BraceSection { get; set; } = "L100x100x8";
        public string Material { get; set; } = "Q355B";
        public string SectionAlign { get; set; } = "Center";
        public string SectionOrientation { get; set; } = "Vertical";
        public double? SectionRollDeg { get; set; }
        public string MemberMachining { get; set; }
        public double? MemberTaperEndDiameterMm { get; set; }
        public string PlanAlign { get; set; } = "Center";
        public double PlateThicknessMm { get; set; } = 12.0;
        public string BaseType { get; set; }
        public string StairLayout { get; set; }
        public string SupportRoot { get; set; }
        public string PipeClamp { get; set; }
        public double? PipeNominalDia { get; set; }
        public int? PipeCount { get; set; }
        public string ZoneBaysXText { get; set; } = string.Empty;
        public string ZoneBaysYText { get; set; } = string.Empty;
        public int RackTierCount { get; set; } = 0;
        public string RackBaySpacingsText { get; set; } = string.Empty;
        public string RackBraceMode { get; set; } = "Both";
        public string PipeSpecsText { get; set; } = string.Empty;
        public string PipeSpacingsText { get; set; } = string.Empty;
        public double? EndPointOffsetZ { get; set; }
        public double? StartCutYawDeg { get; set; }
        public double? StartCutPitchDeg { get; set; }
        public double? EndCutYawDeg { get; set; }
        public double? EndCutPitchDeg { get; set; }
        public bool? SupportInverted { get; set; }
        public bool? SkipStartPost { get; set; }
        public bool? StairTurnLeft { get; set; }
        public double? StairWellGap { get; set; }
        public int? SpiralStepCount { get; set; }
        public string SpiralTreadMode { get; set; }
        public double? SpiralTreadDepth { get; set; }
        public double? SpiralTreadThickness { get; set; }
        public double? SpiralTreadLipHeight { get; set; }
        public double? SpiralAngleLeg { get; set; }
        public double? SpiralAngleThickness { get; set; }

        public string PlateShapeMode { get; set; }
        public string PlateOrientation { get; set; }
        public string PlateSurfaceType { get; set; }
        public string PlateContourSerialized { get; set; }
        public bool? PlateBoltEnabled { get; set; }
        public int? PlateBoltRows { get; set; }
        public int? PlateBoltColumns { get; set; }
        public double? PlateBoltDiameter { get; set; }
        public double? PlateBoltLength { get; set; }
        public string PlateBoltDesignation { get; set; }
        public string PlateBoltGrade { get; set; }
        public double? PlateBoltEdgeMargin { get; set; }
        public double? BasePlateThickness { get; set; }
        public double? BasePlateMargin { get; set; }
        public double? BaseStiffenerHeight { get; set; }
        public double? AnchorBoltDia { get; set; }
        public int? AnchorBoltCount { get; set; }
        public double? PedestalWidth { get; set; }
        public double? PedestalLength { get; set; }
        public double? PedestalDepth { get; set; }
        public double? PlateBottomWidth { get; set; }
        public double? PlateBottomLength { get; set; }
        public double? PlateWeirNotchWidth { get; set; }
        public double? PlateWeirNotchDepth { get; set; }
        public int? PlateWeirNotchCount { get; set; }
    }

    /// <summary>3. 创建参数化构件或区域成套装配 IR。</summary>
    public sealed class CreateStructureOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => IsZoneAssembly ? ModelingIrOpKind.CreateZoneAssembly : ModelingIrOpKind.CreateStructure;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public ParametricStructureType StructureType { get; set; }
        public bool IsZoneAssembly { get; set; }
        public bool DecomposeToMembers { get; set; }
        public DslStructureBuildSpec BuildSpec { get; set; }
        public ParametricComponentDesignInput EngineeringInput { get; set; }
    }

    /// <summary>4. 创建深化节点 IR（对应 Connection3DSolidBuilder.BuildAndPersistConnectionGroup）。</summary>
    public sealed class CreateConnectionOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateConnection;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public ConnectionType ConnectionType { get; set; }
        public ConnectionDesignInput DesignInput { get; set; }
        public DslWorldPoint Origin { get; set; } = new DslWorldPoint();
        public double[] MainAxis { get; set; } = new double[] { 0, 0, 1 };
        public double[] SecondaryAxis { get; set; } = new double[] { 1, 0, 0 };
        public string MainRefNodeId { get; set; }
        public string SecondaryRefNodeId { get; set; }
    }

    /// <summary>5. 自由组合编组 IR（对应 AssemblyGroupService.AssignGroup）。</summary>
    public sealed class AssignAssemblyGroupOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.AssignAssemblyGroup;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GroupName { get; set; }
        public List<string> MemberNodeIds { get; set; } = new List<string>();
    }
}
