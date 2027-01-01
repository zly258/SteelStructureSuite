using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// SteelStructureDSL v1.0 顶层文档模型（纯领域 DTO，零 AutoCAD/WPF 依赖，同时兼容 System.Text.Json 与 DataContractJsonSerializer）。
    /// </summary>
    [DataContract]
    public sealed class DslDocument
    {
        [DataMember(Name = "$schema", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("$schema")]
#endif
        public string Schema { get; set; }

        [DataMember(Name = "dslVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslVersion")]
#endif
        public string DslVersion { get; set; }

        [DataMember(Name = "minSuiteVersion", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("minSuiteVersion")]
#endif
        public string MinSuiteVersion { get; set; }

        [DataMember(Name = "metadata", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("metadata")]
#endif
        public DslMetadata Metadata { get; set; }

        [DataMember(Name = "validationPolicy", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("validationPolicy")]
#endif
        public DslValidationPolicy ValidationPolicy { get; set; }

        [DataMember(Name = "axisGrids", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisGrids")]
#endif
        public List<DslAxisGridSpec> AxisGrids { get; set; } = new List<DslAxisGridSpec>();

        [DataMember(Name = "gridModelings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridModelings")]
#endif
        public List<DslGridModelingSpec> GridModelings { get; set; } = new List<DslGridModelingSpec>();

        [DataMember(Name = "structures", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structures")]
#endif
        public List<DslStructureSpec> Structures { get; set; } = new List<DslStructureSpec>();

        [DataMember(Name = "connections", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connections")]
#endif
        public List<DslConnectionSpec> Connections { get; set; } = new List<DslConnectionSpec>();

        [DataMember(Name = "assemblyGroups", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("assemblyGroups")]
#endif
        public List<DslAssemblyGroupSpec> AssemblyGroups { get; set; } = new List<DslAssemblyGroupSpec>();

        [DataMember(Name = "customSections", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("customSections")]
#endif
        public List<DslCustomSectionSpec> CustomSections { get; set; } = new List<DslCustomSectionSpec>();
    }

    [DataContract]
    public sealed class DslMetadata
    {
        [DataMember(Name = "projectName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("projectName")]
#endif
        public string ProjectName { get; set; } = "工业钢结构参数化工程";

        [DataMember(Name = "designer", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designer")]
#endif
        public string Designer { get; set; } = "SteelStructureSuite";

        [DataMember(Name = "units", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("units")]
#endif
        public DslUnitsSpec Units { get; set; }

        [DataMember(Name = "category", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("category")]
#endif
        public string Category { get; set; }

        [DataMember(Name = "displayName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("displayName")]
#endif
        public string DisplayName { get; set; }

        [DataMember(Name = "description", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("description")]
#endif
        public string Description { get; set; }

        [DataMember(Name = "complexity", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("complexity")]
#endif
        public string Complexity { get; set; }

        [DataMember(Name = "tags", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tags")]
#endif
        public List<string> Tags { get; set; }
    }

    [DataContract]
    public sealed class DslUnitsSpec
    {
        [DataMember(Name = "length", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("length")]
#endif
        public string Length { get; set; } = "mm";

        [DataMember(Name = "angle", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("angle")]
#endif
        public string Angle { get; set; } = "deg";

        [DataMember(Name = "force", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("force")]
#endif
        public string Force { get; set; } = "kN";

        [DataMember(Name = "moment", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("moment")]
#endif
        public string Moment { get; set; } = "kN*m";
    }

    [DataContract]
    public sealed class DslValidationPolicy
    {
        /// <summary>"strict"（任一 Fail 阻断）或 "warn"（告警放行）。</summary>
        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; } = "strict";

        [DataMember(Name = "enforceConstructionBounds", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enforceConstructionBounds")]
#endif
        public bool? EnforceConstructionBounds { get; set; }

        [DataMember(Name = "enforceEngineeringReview", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enforceEngineeringReview")]
#endif
        public bool? EnforceEngineeringReview { get; set; }

        [DataMember(Name = "allowSectionFallback", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("allowSectionFallback")]
#endif
        public bool? AllowSectionFallback { get; set; }
    }

    [DataContract]
    public sealed class DslAxisGridSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "name", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("name")]
#endif
        public string Name { get; set; }

        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; }

        [DataMember(Name = "origin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("origin")]
#endif
        public List<double> Origin { get; set; }

        [DataMember(Name = "xAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xAxis")]
#endif
        public DslAxisXSpec XAxis { get; set; }

        [DataMember(Name = "yAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yAxis")]
#endif
        public DslAxisYSpec YAxis { get; set; }

        [DataMember(Name = "levels", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levels")]
#endif
        public List<double> Levels { get; set; }

        [DataMember(Name = "levelLabels", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelLabels")]
#endif
        public List<string> LevelLabels { get; set; }

        [DataMember(Name = "slopePercent", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("slopePercent")]
#endif
        public double? SlopePercent { get; set; }

        [DataMember(Name = "slopeDirection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("slopeDirection")]
#endif
        public string SlopeDirection { get; set; }

        [DataMember(Name = "drawBubbles", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("drawBubbles")]
#endif
        public bool? DrawBubbles { get; set; }

        [DataMember(Name = "bubbleRadius", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bubbleRadius")]
#endif
        public double? BubbleRadius { get; set; }

        [DataMember(Name = "labelTextHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("labelTextHeight")]
#endif
        public double? LabelTextHeight { get; set; }

        [DataMember(Name = "extension", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("extension")]
#endif
        public double? Extension { get; set; }
    }

    [DataContract]
    public sealed class DslAxisXSpec
    {
        [DataMember(Name = "labelMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("labelMode")]
#endif
        public string LabelMode { get; set; }

        [DataMember(Name = "startNumber", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startNumber")]
#endif
        public int? StartNumber { get; set; }

        [DataMember(Name = "step", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("step")]
#endif
        public int? Step { get; set; }

        [DataMember(Name = "digits", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("digits")]
#endif
        public int? Digits { get; set; }

        [DataMember(Name = "spacings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spacings")]
#endif
        public List<double> Spacings { get; set; }
    }

    [DataContract]
    public sealed class DslAxisYSpec
    {
        [DataMember(Name = "labelMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("labelMode")]
#endif
        public string LabelMode { get; set; }

        [DataMember(Name = "startNumber", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startNumber")]
#endif
        public int? StartNumber { get; set; }

        [DataMember(Name = "digits", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("digits")]
#endif
        public int? Digits { get; set; }

        [DataMember(Name = "startLetter", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startLetter")]
#endif
        public string StartLetter { get; set; }

        [DataMember(Name = "step", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("step")]
#endif
        public int? Step { get; set; }

        [DataMember(Name = "skipIoZ", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("skipIoZ")]
#endif
        public bool? SkipIoZ { get; set; }

        [DataMember(Name = "spacings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spacings")]
#endif
        public List<double> Spacings { get; set; }
    }

    [DataContract]
    public sealed class DslGridModelingSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "gridId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridId")]
#endif
        public string GridId { get; set; }

        /// <summary>"Columns" | "Beams" | "Platform" | "Braces"</summary>
        [DataMember(Name = "kind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kind")]
#endif
        public string Kind { get; set; }

        [DataMember(Name = "options", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("options")]
#endif
        public DslGridModelingOptionsSpec Options { get; set; }
    }

    [DataContract]
    public sealed class DslGridModelingOptionsSpec
    {
        [DataMember(Name = "defaultHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("defaultHeightMm")]
#endif
        public double? DefaultHeightMm { get; set; }

        [DataMember(Name = "segmentedByStory", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("segmentedByStory")]
#endif
        public bool? SegmentedByStory { get; set; }

        [DataMember(Name = "sectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionName")]
#endif
        public string SectionName { get; set; }

        [DataMember(Name = "cornerSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("cornerSectionName")]
#endif
        public string CornerSectionName { get; set; }

        [DataMember(Name = "edgeSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("edgeSectionName")]
#endif
        public string EdgeSectionName { get; set; }

        [DataMember(Name = "primarySectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("primarySectionName")]
#endif
        public string PrimarySectionName { get; set; }

        [DataMember(Name = "secondarySectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySectionName")]
#endif
        public string SecondarySectionName { get; set; }

        [DataMember(Name = "handrailSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("handrailSectionName")]
#endif
        public string HandrailSectionName { get; set; }

        [DataMember(Name = "material", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("material")]
#endif
        public string Material { get; set; }

        [DataMember(Name = "tagPrefix", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tagPrefix")]
#endif
        public string TagPrefix { get; set; }

        [DataMember(Name = "direction", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("direction")]
#endif
        public string Direction { get; set; }

        [DataMember(Name = "pattern", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pattern")]
#endif
        public int? Pattern { get; set; }

        [DataMember(Name = "xIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xIndices")]
#endif
        public List<int> XIndices { get; set; }

        [DataMember(Name = "yIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yIndices")]
#endif
        public List<int> YIndices { get; set; }

        [DataMember(Name = "levelIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelIndices")]
#endif
        public List<int> LevelIndices { get; set; }

        [DataMember(Name = "includeSecondaryBeams", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("includeSecondaryBeams")]
#endif
        public bool? IncludeSecondaryBeams { get; set; }

        [DataMember(Name = "secondarySubdivisions", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySubdivisions")]
#endif
        public int? SecondarySubdivisions { get; set; }

        [DataMember(Name = "thicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("thicknessMm")]
#endif
        public double? ThicknessMm { get; set; }

        [DataMember(Name = "includeHandrails", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("includeHandrails")]
#endif
        public bool? IncludeHandrails { get; set; }
    }

    [DataContract]
    public sealed class DslPlacementSpec
    {
        /// <summary>"world" | "gridIntersection"</summary>
        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; } = "world";

        [DataMember(Name = "origin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("origin")]
#endif
        public List<double> Origin { get; set; }

        [DataMember(Name = "gridId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridId")]
#endif
        public string GridId { get; set; }

        [DataMember(Name = "xAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xAxis")]
#endif
        public string XAxis { get; set; }

        [DataMember(Name = "yAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yAxis")]
#endif
        public string YAxis { get; set; }

        [DataMember(Name = "level", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("level")]
#endif
        public double? Level { get; set; }

        [DataMember(Name = "levelLabel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelLabel")]
#endif
        public string LevelLabel { get; set; }

        [DataMember(Name = "offset", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("offset")]
#endif
        public List<double> Offset { get; set; }

        [DataMember(Name = "rotationDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rotationDeg")]
#endif
        public double? RotationDeg { get; set; }
    }

    [DataContract]
    public sealed class DslStructureSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "tag", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tag")]
#endif
        public string Tag { get; set; }

        [DataMember(Name = "structureType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structureType")]
#endif
        public string StructureType { get; set; }

        [DataMember(Name = "placement", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("placement")]
#endif
        public DslPlacementSpec Placement { get; set; }

        [DataMember(Name = "geometry", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("geometry")]
#endif
        public DslStructureGeometrySpec Geometry { get; set; }

        [DataMember(Name = "profileExtrusion", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("profileExtrusion")]
#endif
        public DslProfileExtrusionSpec ProfileExtrusion { get; set; }
        [DataMember(Name = "profileRevolution", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("profileRevolution")]
#endif
        public DslProfileRevolutionSpec ProfileRevolution { get; set; }
        [DataMember(Name = "sphericalCap", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sphericalCap")]
#endif
        public DslSphericalCapSpec SphericalCap { get; set; }
        [DataMember(Name = "ellipsoidalHead", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("ellipsoidalHead")]
#endif
        public DslEllipsoidalHeadSpec EllipsoidalHead { get; set; }

        [DataMember(Name = "tankShell", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tankShell")]
#endif
        public DslTankShellSpec TankShell { get; set; }

        [DataMember(Name = "tankSpiralStair", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tankSpiralStair")]
#endif
        public DslTankSpiralStairSpec TankSpiralStair { get; set; }

        [DataMember(Name = "tankRoofPlatform", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tankRoofPlatform")]
#endif
        public DslTankRoofPlatformSpec TankRoofPlatform { get; set; }

        [DataMember(Name = "saddleSupport", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("saddleSupport")]
#endif
        public DslSaddleSupportSpec SaddleSupport { get; set; }
        [DataMember(Name = "sphericalJoint", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sphericalJoint")]
#endif
        public DslSphericalJointSpec SphericalJoint { get; set; }
        [DataMember(Name = "weldedGratingPanel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("weldedGratingPanel")]
#endif
        public DslWeldedGratingSpec WeldedGratingPanel { get; set; }
        [DataMember(Name = "circularTubePath", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("circularTubePath")]
#endif
        public DslCircularTubePathSpec CircularTubePath { get; set; }
        [DataMember(Name = "clippedSteelStock", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("clippedSteelStock")]
#endif
        public DslClippedSteelStockSpec ClippedSteelStock { get; set; }




        [DataMember(Name = "sections", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sections")]
#endif
        public DslStructureSectionsSpec Sections { get; set; }

        [DataMember(Name = "material", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("material")]
#endif
        public string Material { get; set; }

        [DataMember(Name = "decomposeToMembers", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("decomposeToMembers")]
#endif
        public bool? DecomposeToMembers { get; set; }

        [DataMember(Name = "options", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("options")]
#endif
        public DslStructureOptionsSpec Options { get; set; }

        [DataMember(Name = "engineering", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("engineering")]
#endif
        public DslStructureEngineeringSpec Engineering { get; set; }

        [DataMember(Name = "trimToHost", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("trimToHost")]
#endif
        public List<string> TrimToHost { get; set; }

        [DataMember(Name = "hostConstraint", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hostConstraint")]
#endif
        public DslHostConstraintSpec HostConstraint { get; set; }

        [DataMember(Name = "pattern", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pattern")]
#endif
        public DslPatternSpec Pattern { get; set; }
    }

    [DataContract]
    public sealed class DslClippedSteelStockSpec
    {
        [DataMember(Name = "section", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("section")]
#endif
        public string Section { get; set; }
        [DataMember(Name = "spanMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spanMm")]
#endif
        public double SpanMm { get; set; }
        [DataMember(Name = "deltaZMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("deltaZMm")]
#endif
        public double? DeltaZMm { get; set; }
        [DataMember(Name = "sectionRollDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionRollDeg")]
#endif
        public double? SectionRollDeg { get; set; }
        [DataMember(Name = "memberMachining", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberMachining")]
#endif
        public string MemberMachining { get; set; }
        [DataMember(Name = "clipPlanes", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("clipPlanes")]
#endif
        public List<DslPlaneClipSpec> ClipPlanes { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
    }

    [DataContract]
    public sealed class DslCircularTubePathSpec
    {
        [DataMember(Name = "helixRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("helixRadiusMm")]
#endif
        public double? HelixRadiusMm { get; set; }

        [DataMember(Name = "helixRiseMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("helixRiseMm")]
#endif
        public double? HelixRiseMm { get; set; }

        [DataMember(Name = "helixSweepDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("helixSweepDeg")]
#endif
        public double? HelixSweepDeg { get; set; }

        [DataMember(Name = "axisX", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisX")]
#endif
        public List<double> AxisX { get; set; }
        [DataMember(Name = "axisY", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisY")]
#endif
        public List<double> AxisY { get; set; }
        [DataMember(Name = "points", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("points")]
#endif
        public List<List<double>> Points { get; set; }
        [DataMember(Name = "cornerRadiiMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("cornerRadiiMm")]
#endif
        public List<double> CornerRadiiMm { get; set; }
        [DataMember(Name = "outerDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerDiameterMm")]
#endif
        public double OuterDiameterMm { get; set; }
        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double WallThicknessMm { get; set; }
        [DataMember(Name = "startCapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startCapMm")]
#endif
        public double? StartCapMm { get; set; }
        [DataMember(Name = "endCapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endCapMm")]
#endif
        public double? EndCapMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
    }

    [DataContract]
    public sealed class DslTransverseBoreSpec
    {
        [DataMember(Name = "center")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("center")]
#endif
        public List<double> Center { get; set; }
        [DataMember(Name = "axis")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axis")]
#endif
        public List<double> Axis { get; set; }
        [DataMember(Name = "diameterMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public double DiameterMm { get; set; }
        [DataMember(Name = "depthMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("depthMm")]
#endif
        public double DepthMm { get; set; }
        [DataMember(Name = "expectedRemovedVolumeMm3")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("expectedRemovedVolumeMm3")]
#endif
        public double ExpectedRemovedVolumeMm3 { get; set; }
    }

    [DataContract]
    public sealed class DslPlaneClipSpec
    {
        [DataMember(Name = "point")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("point")]
#endif
        public List<double> Point { get; set; }
        [DataMember(Name = "normal")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("normal")]
#endif
        public List<double> Normal { get; set; }
    }

    [DataContract]
    public sealed class DslSphericalCapSpec
    {
        [DataMember(Name = "baseDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("baseDiameterMm")]
#endif
        public double BaseDiameterMm { get; set; }
        [DataMember(Name = "riseMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("riseMm")]
#endif
        public double RiseMm { get; set; }
        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double WallThicknessMm { get; set; }
        [DataMember(Name = "axis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axis")]
#endif
        public List<double> Axis { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
    }

    /// <summary>解析椭球封头规格定义（单位：mm）。</summary>
    [DataContract]
    public sealed class DslEllipsoidalHeadSpec
    {
        [DataMember(Name = "outerDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerDiameterMm")]
#endif
        public double OuterDiameterMm { get; set; }
        [DataMember(Name = "riseMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("riseMm")]
#endif
        public double RiseMm { get; set; }
        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double WallThicknessMm { get; set; }
        [DataMember(Name = "straightFlangeMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("straightFlangeMm")]
#endif
        public double StraightFlangeMm { get; set; }
        [DataMember(Name = "axis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axis")]
#endif
        public List<double> Axis { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    /// <summary>多圈变壁厚立式储罐罐壁规格定义（GB 50341 分圈变厚，单位：mm）。</summary>
    [DataContract]
    public sealed class DslTankShellSpec
    {
        [DataMember(Name = "diameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public double DiameterMm { get; set; }
        [DataMember(Name = "diameterReference", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterReference")]
#endif
        public string DiameterReference { get; set; }
        [DataMember(Name = "totalHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalHeightMm")]
#endif
        public double? TotalHeightMm { get; set; }
        [DataMember(Name = "courseThicknessesMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("courseThicknessesMm")]
#endif
        public List<double> CourseThicknessesMm { get; set; }
        [DataMember(Name = "courseHeightsMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("courseHeightsMm")]
#endif
        public List<double> CourseHeightsMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    /// <summary>连续 45° 螺旋盘梯规格定义（含三角架与双侧扶手，单位：mm/deg）。</summary>
    [DataContract]
    public sealed class DslTankSpiralStairSpec
    {
        [DataMember(Name = "tankDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tankDiameterMm")]
#endif
        public double TankDiameterMm { get; set; }
        [DataMember(Name = "totalHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalHeightMm")]
#endif
        public double TotalHeightMm { get; set; }
        [DataMember(Name = "startAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startAngleDeg")]
#endif
        public double? StartAngleDeg { get; set; }
        [DataMember(Name = "clockwise", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("clockwise")]
#endif
        public bool? Clockwise { get; set; }
        [DataMember(Name = "slopeDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("slopeDeg")]
#endif
        public double? SlopeDeg { get; set; }
        [DataMember(Name = "stairWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stairWidthMm")]
#endif
        public double? StairWidthMm { get; set; }
        [DataMember(Name = "innerClearanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("innerClearanceMm")]
#endif
        public double? InnerClearanceMm { get; set; }
        [DataMember(Name = "stepRiseMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stepRiseMm")]
#endif
        public double? StepRiseMm { get; set; }
        [DataMember(Name = "treadThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("treadThicknessMm")]
#endif
        public double? TreadThicknessMm { get; set; }
        [DataMember(Name = "stringerHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stringerHeightMm")]
#endif
        public double? StringerHeightMm { get; set; }
        [DataMember(Name = "stringerThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stringerThicknessMm")]
#endif
        public double? StringerThicknessMm { get; set; }
        [DataMember(Name = "handrailHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("handrailHeightMm")]
#endif
        public double? HandrailHeightMm { get; set; }
        [DataMember(Name = "railDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("railDiameterMm")]
#endif
        public double? RailDiameterMm { get; set; }
        [DataMember(Name = "postSpacingMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("postSpacingMm")]
#endif
        public double? PostSpacingMm { get; set; }
        [DataMember(Name = "bracketSpacingMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bracketSpacingMm")]
#endif
        public double? BracketSpacingMm { get; set; }
        [DataMember(Name = "bracketThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bracketThicknessMm")]
#endif
        public double? BracketThicknessMm { get; set; }
        [DataMember(Name = "bracketDepthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bracketDepthMm")]
#endif
        public double? BracketDepthMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    /// <summary>罐顶扇形/扇环平台规格定义（铺板+径向/环向梁+支柱+栏杆，单位：mm/deg）。</summary>
    [DataContract]
    public sealed class DslTankRoofPlatformSpec
    {
        [DataMember(Name = "tankDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tankDiameterMm")]
#endif
        public double TankDiameterMm { get; set; }
        [DataMember(Name = "elevationMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("elevationMm")]
#endif
        public double? ElevationMm { get; set; }
        [DataMember(Name = "innerRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("innerRadiusMm")]
#endif
        public double InnerRadiusMm { get; set; }
        [DataMember(Name = "outerRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerRadiusMm")]
#endif
        public double OuterRadiusMm { get; set; }
        [DataMember(Name = "startAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startAngleDeg")]
#endif
        public double? StartAngleDeg { get; set; }
        [DataMember(Name = "sweepAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sweepAngleDeg")]
#endif
        public double SweepAngleDeg { get; set; }
        [DataMember(Name = "deckThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("deckThicknessMm")]
#endif
        public double? DeckThicknessMm { get; set; }
        [DataMember(Name = "radialBeamHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("radialBeamHeightMm")]
#endif
        public double? RadialBeamHeightMm { get; set; }
        [DataMember(Name = "radialBeamWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("radialBeamWidthMm")]
#endif
        public double? RadialBeamWidthMm { get; set; }
        [DataMember(Name = "radialBeamCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("radialBeamCount")]
#endif
        public int? RadialBeamCount { get; set; }
        [DataMember(Name = "ringBeamHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("ringBeamHeightMm")]
#endif
        public double? RingBeamHeightMm { get; set; }
        [DataMember(Name = "ringBeamWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("ringBeamWidthMm")]
#endif
        public double? RingBeamWidthMm { get; set; }
        [DataMember(Name = "supportHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("supportHeightMm")]
#endif
        public double? SupportHeightMm { get; set; }
        [DataMember(Name = "supportSizeMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("supportSizeMm")]
#endif
        public double? SupportSizeMm { get; set; }
        [DataMember(Name = "handrailHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("handrailHeightMm")]
#endif
        public double? HandrailHeightMm { get; set; }
        [DataMember(Name = "postSpacingMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("postSpacingMm")]
#endif
        public double? PostSpacingMm { get; set; }
        [DataMember(Name = "railDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("railDiameterMm")]
#endif
        public double? RailDiameterMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    /// <summary>JB/T 4712 标准弧顶鞍座规格定义（弧形垫板+弧顶腹板+加劲肋+真锚栓孔，单位：mm/deg）。</summary>
    [DataContract]
    public sealed class DslSaddleSupportSpec
    {
        [DataMember(Name = "vesselOuterDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("vesselOuterDiameterMm")]
#endif
        public double? VesselOuterDiameterMm { get; set; }
        [DataMember(Name = "wrapAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wrapAngleDeg")]
#endif
        public double? WrapAngleDeg { get; set; }
        [DataMember(Name = "centerHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("centerHeightMm")]
#endif
        public double? CenterHeightMm { get; set; }
        [DataMember(Name = "saddleWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("saddleWidthMm")]
#endif
        public double? SaddleWidthMm { get; set; }
        [DataMember(Name = "webThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("webThicknessMm")]
#endif
        public double? WebThicknessMm { get; set; }
        [DataMember(Name = "wearPlateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wearPlateThicknessMm")]
#endif
        public double? WearPlateThicknessMm { get; set; }
        [DataMember(Name = "basePlateLengthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basePlateLengthMm")]
#endif
        public double? BasePlateLengthMm { get; set; }
        [DataMember(Name = "basePlateWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basePlateWidthMm")]
#endif
        public double? BasePlateWidthMm { get; set; }
        [DataMember(Name = "basePlateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basePlateThicknessMm")]
#endif
        public double? BasePlateThicknessMm { get; set; }
        [DataMember(Name = "ribCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("ribCount")]
#endif
        public int? RibCount { get; set; }
        [DataMember(Name = "ribThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("ribThicknessMm")]
#endif
        public double? RibThicknessMm { get; set; }
        [DataMember(Name = "anchorBoltDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltDiameterMm")]
#endif
        public double? AnchorBoltDiameterMm { get; set; }
        [DataMember(Name = "anchorBoltCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltCount")]
#endif
        public int? AnchorBoltCount { get; set; }
        [DataMember(Name = "anchorBoltSpacingYmm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltSpacingYmm")]
#endif
        public double? AnchorBoltSpacingYmm { get; set; }
        [DataMember(Name = "anchorBoltEdgeDistanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltEdgeDistanceMm")]
#endif
        public double? AnchorBoltEdgeDistanceMm { get; set; }
        [DataMember(Name = "standardModel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("standardModel")]
#endif
        public string StandardModel { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    /// <summary>光顺回转曲线段定义（用于 ProfileRevolution.curveSegments）。</summary>
    [DataContract]
    public sealed class DslRevolutionCurveSegment
    {
        [DataMember(Name = "type", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("type")]
#endif
        public string Type { get; set; }
        [DataMember(Name = "start", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("start")]
#endif
        public List<double> Start { get; set; }
        [DataMember(Name = "end", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("end")]
#endif
        public List<double> End { get; set; }
        [DataMember(Name = "mid", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mid")]
#endif
        public List<double> Mid { get; set; }
        [DataMember(Name = "center", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("center")]
#endif
        public List<double> Center { get; set; }
        [DataMember(Name = "semiAxisR", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("semiAxisR")]
#endif
        public double? SemiAxisR { get; set; }
        [DataMember(Name = "semiAxisZ", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("semiAxisZ")]
#endif
        public double? SemiAxisZ { get; set; }
        [DataMember(Name = "startAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startAngleDeg")]
#endif
        public double? StartAngleDeg { get; set; }
        [DataMember(Name = "endAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endAngleDeg")]
#endif
        public double? EndAngleDeg { get; set; }
        [DataMember(Name = "points", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("points")]
#endif
        public List<List<double>> Points { get; set; }
    }

    /// <summary>宿主壁面侧向装配约束（防止加强角钢圈等附属件装反到错误一侧）。</summary>
    [DataContract]
    public sealed class DslHostConstraintSpec
    {
        [DataMember(Name = "hostId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hostId")]
#endif
        public string HostId { get; set; }
        [DataMember(Name = "side", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("side")]
#endif
        public string Side { get; set; }
        [DataMember(Name = "clearanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("clearanceMm")]
#endif
        public double? ClearanceMm { get; set; }
    }

    /// <summary>原生阵列与镜像定义（polarArray / linearArray / mirror）。</summary>
    [DataContract]
    public sealed class DslPatternSpec
    {
        [DataMember(Name = "type", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("type")]
#endif
        public string Type { get; set; }
        [DataMember(Name = "axisOrigin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisOrigin")]
#endif
        public List<double> AxisOrigin { get; set; }
        [DataMember(Name = "axis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axis")]
#endif
        public List<double> Axis { get; set; }
        [DataMember(Name = "count", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("count")]
#endif
        public int? Count { get; set; }
        [DataMember(Name = "totalAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalAngleDeg")]
#endif
        public double? TotalAngleDeg { get; set; }
        [DataMember(Name = "stepAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stepAngleDeg")]
#endif
        public double? StepAngleDeg { get; set; }
        [DataMember(Name = "direction", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("direction")]
#endif
        public List<double> Direction { get; set; }
        [DataMember(Name = "spacingMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spacingMm")]
#endif
        public double? SpacingMm { get; set; }
        [DataMember(Name = "planePoint", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("planePoint")]
#endif
        public List<double> PlanePoint { get; set; }
        [DataMember(Name = "planeNormal", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("planeNormal")]
#endif
        public List<double> PlaneNormal { get; set; }
        [DataMember(Name = "keepSource", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("keepSource")]
#endif
        public bool? KeepSource { get; set; }
    }

    [DataContract]
    public sealed class DslSphericalJointSpec
    {
        [DataMember(Name = "outerDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerDiameterMm")]
#endif
        public double OuterDiameterMm { get; set; }
        [DataMember(Name = "wallThicknessMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double WallThicknessMm { get; set; }
        [DataMember(Name = "boreDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boreDiameterMm")]
#endif
        public double BoreDiameterMm { get; set; }
        [DataMember(Name = "boreAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boreAxis")]
#endif
        public List<double> BoreAxis { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    [DataContract]
    public sealed class DslCircularTubeSpec
    {
        [DataMember(Name = "outerDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerDiameterMm")]
#endif
        public double OuterDiameterMm { get; set; }
        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double WallThicknessMm { get; set; }
    }

    [DataContract]
    public sealed class DslProfileRevolutionSpec
    {
        [DataMember(Name = "profile", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("profile")]
#endif
        public List<List<double>> Profile { get; set; }
        [DataMember(Name = "circularTube", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("circularTube")]
#endif
        public DslCircularTubeSpec CircularTube { get; set; }
        [DataMember(Name = "curveSegments", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("curveSegments")]
#endif
        public List<DslRevolutionCurveSegment> CurveSegments { get; set; }
        [DataMember(Name = "allowAxisTouch", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("allowAxisTouch")]
#endif
        public bool? AllowAxisTouch { get; set; }
        [DataMember(Name = "helixRiseMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("helixRiseMm")]
#endif
        public double? HelixRiseMm { get; set; }
        [DataMember(Name = "axis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axis")]
#endif
        public List<double> Axis { get; set; }
        [DataMember(Name = "radialDirection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("radialDirection")]
#endif
        public List<double> RadialDirection { get; set; }
        [DataMember(Name = "radiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("radiusMm")]
#endif
        public double RadiusMm { get; set; }
        [DataMember(Name = "sweepDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sweepDeg")]
#endif
        public double SweepDeg { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    [DataContract]
    public sealed class DslWeldedGratingSpec
    {
        [DataMember(Name = "noseProjectionMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("noseProjectionMm")]
#endif
        public double? NoseProjectionMm { get; set; }
        [DataMember(Name = "noseThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("noseThicknessMm")]
#endif
        public double? NoseThicknessMm { get; set; }
        [DataMember(Name = "bearingCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bearingCount")]
#endif
        public int? BearingCount { get; set; }
        [DataMember(Name = "crossbarCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarCount")]
#endif
        public int? CrossbarCount { get; set; }
        [DataMember(Name = "lengthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("lengthMm")]
#endif
        public double LengthMm { get; set; }
        [DataMember(Name = "widthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("widthMm")]
#endif
        public double WidthMm { get; set; }
        [DataMember(Name = "bearingDepthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bearingDepthMm")]
#endif
        public double BearingDepthMm { get; set; }
        [DataMember(Name = "bearingThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bearingThicknessMm")]
#endif
        public double BearingThicknessMm { get; set; }
        [DataMember(Name = "bearingPitchMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bearingPitchMm")]
#endif
        public double BearingPitchMm { get; set; }
        [DataMember(Name = "crossbarShape", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarShape")]
#endif
        public string CrossbarShape { get; set; }
        [DataMember(Name = "crossbarDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarDiameterMm")]
#endif
        public double? CrossbarDiameterMm { get; set; }
        [DataMember(Name = "crossbarDepthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarDepthMm")]
#endif
        public double? CrossbarDepthMm { get; set; }
        [DataMember(Name = "crossbarThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarThicknessMm")]
#endif
        public double? CrossbarThicknessMm { get; set; }
        [DataMember(Name = "crossbarPitchMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("crossbarPitchMm")]
#endif
        public double CrossbarPitchMm { get; set; }
        [DataMember(Name = "bandThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bandThicknessMm")]
#endif
        public double BandThicknessMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
    }

    [DataContract]
    public sealed class DslProfileExtrusionSpec
    {
        [DataMember(Name = "profile", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("profile")]
#endif
        public List<List<double>> Profile { get; set; }
        [DataMember(Name = "profileBulges", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("profileBulges")]
#endif
        public List<double> ProfileBulges { get; set; }
        [DataMember(Name = "holes", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("holes")]
#endif
        public List<List<double>> Holes { get; set; }
        [DataMember(Name = "trimAgainst", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("trimAgainst")]
#endif
        public List<string> TrimAgainst { get; set; }
        [DataMember(Name = "trimTubeOuterEnvelopeAgainst", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("trimTubeOuterEnvelopeAgainst")]
#endif
        public List<string> TrimTubeOuterEnvelopeAgainst { get; set; }
        [DataMember(Name = "sphereFitAgainst", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sphereFitAgainst")]
#endif
        public List<string> SphereFitAgainst { get; set; }

        [DataMember(Name = "clipPlanes", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("clipPlanes")]
#endif
        public List<DslPlaneClipSpec> ClipPlanes { get; set; }
        [DataMember(Name = "transverseBores", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("transverseBores")]
#endif
        public List<DslTransverseBoreSpec> TransverseBores { get; set; }




        [DataMember(Name = "axisX", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisX")]
#endif
        public List<double> AxisX { get; set; }
        [DataMember(Name = "axisY", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisY")]
#endif
        public List<double> AxisY { get; set; }
        [DataMember(Name = "direction", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("direction")]
#endif
        public List<double> Direction { get; set; }
        [DataMember(Name = "lengthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("lengthMm")]
#endif
        public double LengthMm { get; set; }
        [DataMember(Name = "role", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("role")]
#endif
        public string Role { get; set; }
        [DataMember(Name = "sourceId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceId")]
#endif
        public string SourceId { get; set; }
    }

    [DataContract]
    public sealed class DslStructureGeometrySpec
    {
        [DataMember(Name = "span", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("span")]
#endif
        public double? Span { get; set; }

        [DataMember(Name = "length", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("length")]
#endif
        public double? Length { get; set; }

        [DataMember(Name = "height", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("height")]
#endif
        public double? Height { get; set; }

        [DataMember(Name = "subHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("subHeight")]
#endif
        public double? SubHeight { get; set; }

        [DataMember(Name = "bayCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bayCount")]
#endif
        public int? BayCount { get; set; }

        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double? WallThicknessMm { get; set; }

        [DataMember(Name = "diameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public double? DiameterMm { get; set; }

        [DataMember(Name = "plateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateThicknessMm")]
#endif
        public double? PlateThicknessMm { get; set; }
    }

    [DataContract]
    public sealed class DslStructureSectionsSpec
    {
        [DataMember(Name = "columnSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("columnSection")]
#endif
        public string ColumnSection { get; set; }

        [DataMember(Name = "beamSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("beamSection")]
#endif
        public string BeamSection { get; set; }

        [DataMember(Name = "braceSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("braceSection")]
#endif
        public string BraceSection { get; set; }

        /// <summary>Optional inline custom welded/built-up section override for this single member instance (does not pollute global catalog).</summary>
        [DataMember(Name = "customSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("customSection")]
#endif
        public DslCustomSectionSpec CustomSection { get; set; }
    }

    /// <summary>Inline or document-level custom steel section profile (metric mm).</summary>
    [DataContract]
    public sealed class DslCustomSectionSpec
    {
        [DataMember(Name = "name", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("name")]
#endif
        public string Name { get; set; }

        /// <summary>HBeam, IBeam, Channel, Angle, BoxTube, PipeTube, RoundBar, FlatBar, TBeam, etc.</summary>
        [DataMember(Name = "shapeType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("shapeType")]
#endif
        public string ShapeType { get; set; }

        [DataMember(Name = "H")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("H")]
#endif
        public double H { get; set; }

        [DataMember(Name = "B")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("B")]
#endif
        public double B { get; set; }

        [DataMember(Name = "Tw")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("Tw")]
#endif
        public double Tw { get; set; }

        [DataMember(Name = "Tf")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("Tf")]
#endif
        public double Tf { get; set; }

        [DataMember(Name = "rootRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rootRadiusMm")]
#endif
        public double? RootRadiusMm { get; set; }

        [DataMember(Name = "outerCornerRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("outerCornerRadiusMm")]
#endif
        public double? OuterCornerRadiusMm { get; set; }

        [DataMember(Name = "innerCornerRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("innerCornerRadiusMm")]
#endif
        public double? InnerCornerRadiusMm { get; set; }
    }

    [DataContract]
    public sealed class DslStructureOptionsSpec
    {
        [DataMember(Name = "sectionAlign", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionAlign")]
#endif
        public string SectionAlign { get; set; }

        [DataMember(Name = "sectionOrientation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionOrientation")]
#endif
        public string SectionOrientation { get; set; }

        [DataMember(Name = "sectionRollDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionRollDeg")]
#endif
        public double? SectionRollDeg { get; set; }

        [DataMember(Name = "memberMachining", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberMachining")]
#endif
        public string MemberMachining { get; set; }
        [DataMember(Name = "memberTaperEndDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberTaperEndDiameterMm")]
#endif
        public double? MemberTaperEndDiameterMm { get; set; }

        [DataMember(Name = "planAlign", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("planAlign")]
#endif
        public string PlanAlign { get; set; }

        [DataMember(Name = "baseType", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("baseType")]
#endif
        public string BaseType { get; set; }

        [DataMember(Name = "stairLayout", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stairLayout")]
#endif
        public string StairLayout { get; set; }

        [DataMember(Name = "supportRoot", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("supportRoot")]
#endif
        public string SupportRoot { get; set; }

        [DataMember(Name = "pipeClamp", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeClamp")]
#endif
        public string PipeClamp { get; set; }

        [DataMember(Name = "pipeNominalDia", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeNominalDia")]
#endif
        public double? PipeNominalDia { get; set; }

        [DataMember(Name = "pipeCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeCount")]
#endif
        public int? PipeCount { get; set; }

        [DataMember(Name = "zoneBaysXText", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("zoneBaysXText")]
#endif
        public string ZoneBaysXText { get; set; }

        [DataMember(Name = "zoneBaysYText", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("zoneBaysYText")]
#endif
        public string ZoneBaysYText { get; set; }

        [DataMember(Name = "rackTierCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rackTierCount")]
#endif
        public int? RackTierCount { get; set; }

        [DataMember(Name = "rackBaySpacingsText", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rackBaySpacingsText")]
#endif
        public string RackBaySpacingsText { get; set; }

        [DataMember(Name = "rackBraceMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rackBraceMode")]
#endif
        public string RackBraceMode { get; set; }

        [DataMember(Name = "pipeSpecsText", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeSpecsText")]
#endif
        public string PipeSpecsText { get; set; }

        [DataMember(Name = "pipeSpacingsText", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeSpacingsText")]
#endif
        public string PipeSpacingsText { get; set; }

        [DataMember(Name = "endPointOffsetZ", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPointOffsetZ")]
#endif
        public double? EndPointOffsetZ { get; set; }

        [DataMember(Name = "startCutYawDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startCutYawDeg")]
#endif
        public double? StartCutYawDeg { get; set; }

        [DataMember(Name = "startCutPitchDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startCutPitchDeg")]
#endif
        public double? StartCutPitchDeg { get; set; }

        [DataMember(Name = "endCutYawDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endCutYawDeg")]
#endif
        public double? EndCutYawDeg { get; set; }

        [DataMember(Name = "endCutPitchDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endCutPitchDeg")]
#endif
        public double? EndCutPitchDeg { get; set; }


        [DataMember(Name = "supportInverted", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("supportInverted")]
#endif
        public bool? SupportInverted { get; set; }

        [DataMember(Name = "skipStartPost", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("skipStartPost")]
#endif
        public bool? SkipStartPost { get; set; }

        [DataMember(Name = "stairTurnLeft", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stairTurnLeft")]
#endif
        public bool? StairTurnLeft { get; set; }

        [DataMember(Name = "stairWellGap", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stairWellGap")]
#endif
        public double? StairWellGap { get; set; }

        [DataMember(Name = "spiralStepCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralStepCount")]
#endif
        public int? SpiralStepCount { get; set; }

        [DataMember(Name = "spiralTreadMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralTreadMode")]
#endif
        public string SpiralTreadMode { get; set; }

        [DataMember(Name = "spiralTreadDepth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralTreadDepth")]
#endif
        public double? SpiralTreadDepth { get; set; }

        [DataMember(Name = "spiralTreadThickness", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralTreadThickness")]
#endif
        public double? SpiralTreadThickness { get; set; }

        [DataMember(Name = "spiralTreadLipHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralTreadLipHeight")]
#endif
        public double? SpiralTreadLipHeight { get; set; }

        [DataMember(Name = "spiralAngleLeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralAngleLeg")]
#endif
        public double? SpiralAngleLeg { get; set; }

        [DataMember(Name = "spiralAngleThickness", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spiralAngleThickness")]
#endif
        public double? SpiralAngleThickness { get; set; }


        [DataMember(Name = "plateShapeMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateShapeMode")]
#endif
        public string PlateShapeMode { get; set; }

        [DataMember(Name = "plateOrientation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateOrientation")]
#endif
        public string PlateOrientation { get; set; }

        [DataMember(Name = "plateSurfaceType", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateSurfaceType")]
#endif
        public string PlateSurfaceType { get; set; }

        [DataMember(Name = "plateContourSerialized", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateContourSerialized")]
#endif
        public string PlateContourSerialized { get; set; }

        [DataMember(Name = "plateBoltEnabled", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltEnabled")]
#endif
        public bool? PlateBoltEnabled { get; set; }

        [DataMember(Name = "plateBoltRows", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltRows")]
#endif
        public int? PlateBoltRows { get; set; }

        [DataMember(Name = "plateBoltColumns", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltColumns")]
#endif
        public int? PlateBoltColumns { get; set; }

        [DataMember(Name = "plateBoltDiameter", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltDiameter")]
#endif
        public double? PlateBoltDiameter { get; set; }

        [DataMember(Name = "plateBoltLength", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltLength")]
#endif
        public double? PlateBoltLength { get; set; }

        [DataMember(Name = "plateBoltDesignation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltDesignation")]
#endif
        public string PlateBoltDesignation { get; set; }

        [DataMember(Name = "plateBoltGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltGrade")]
#endif
        public string PlateBoltGrade { get; set; }

        [DataMember(Name = "plateBoltEdgeMargin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBoltEdgeMargin")]
#endif
        public double? PlateBoltEdgeMargin { get; set; }

        [DataMember(Name = "basePlateThickness", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basePlateThickness")]
#endif
        public double? BasePlateThickness { get; set; }

        [DataMember(Name = "basePlateMargin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basePlateMargin")]
#endif
        public double? BasePlateMargin { get; set; }

        [DataMember(Name = "baseStiffenerHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("baseStiffenerHeight")]
#endif
        public double? BaseStiffenerHeight { get; set; }

        [DataMember(Name = "anchorBoltDia", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltDia")]
#endif
        public double? AnchorBoltDia { get; set; }

        [DataMember(Name = "anchorBoltCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("anchorBoltCount")]
#endif
        public int? AnchorBoltCount { get; set; }

        [DataMember(Name = "pedestalWidth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pedestalWidth")]
#endif
        public double? PedestalWidth { get; set; }

        [DataMember(Name = "pedestalLength", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pedestalLength")]
#endif
        public double? PedestalLength { get; set; }

        [DataMember(Name = "pedestalDepth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pedestalDepth")]
#endif
        public double? PedestalDepth { get; set; }

        [DataMember(Name = "plateBottomWidth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBottomWidth")]
#endif
        public double? PlateBottomWidth { get; set; }

        [DataMember(Name = "plateBottomLength", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateBottomLength")]
#endif
        public double? PlateBottomLength { get; set; }

        [DataMember(Name = "plateWeirNotchWidth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateWeirNotchWidth")]
#endif
        public double? PlateWeirNotchWidth { get; set; }

        [DataMember(Name = "plateWeirNotchDepth", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateWeirNotchDepth")]
#endif
        public double? PlateWeirNotchDepth { get; set; }

        [DataMember(Name = "plateWeirNotchCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateWeirNotchCount")]
#endif
        public int? PlateWeirNotchCount { get; set; }
    }

    [DataContract]
    public sealed class DslStructureEngineeringSpec
    {
        [DataMember(Name = "steelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("steelGrade")]
#endif
        public string SteelGrade { get; set; }

        [DataMember(Name = "importanceFactorGamma0", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("importanceFactorGamma0")]
#endif
        public double? ImportanceFactorGamma0 { get; set; }

        [DataMember(Name = "uniformLoadKnPerM", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uniformLoadKnPerM")]
#endif
        public double? UniformLoadKnPerM { get; set; }

        [DataMember(Name = "areaLoadKnPerM2", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("areaLoadKnPerM2")]
#endif
        public double? AreaLoadKnPerM2 { get; set; }

        [DataMember(Name = "concentratedLoadKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("concentratedLoadKn")]
#endif
        public double? ConcentratedLoadKn { get; set; }

        [DataMember(Name = "windPressureKnPerM2", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("windPressureKnPerM2")]
#endif
        public double? WindPressureKnPerM2 { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "connectionId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionId")]
#endif
        public string ConnectionId { get; set; }

        [DataMember(Name = "nodeLabel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("nodeLabel")]
#endif
        public string NodeLabel { get; set; }

        [DataMember(Name = "connectionType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionType")]
#endif
        public string ConnectionType { get; set; }

        [DataMember(Name = "placement", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("placement")]
#endif
        public DslPlacementSpec Placement { get; set; }

        [DataMember(Name = "frame", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("frame")]
#endif
        public DslConnectionFrameSpec Frame { get; set; }

        [DataMember(Name = "members", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("members")]
#endif
        public DslConnectionMembersSpec Members { get; set; }

        [DataMember(Name = "loads", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("loads")]
#endif
        public DslConnectionLoadsSpec Loads { get; set; }

        [DataMember(Name = "detailing", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("detailing")]
#endif
        public DslConnectionDetailingSpec Detailing { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionFrameSpec
    {
        [DataMember(Name = "mainAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainAxis")]
#endif
        public List<double> MainAxis { get; set; }

        [DataMember(Name = "secondaryAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondaryAxis")]
#endif
        public List<double> SecondaryAxis { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionMembersSpec
    {
        [DataMember(Name = "mainRef", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainRef")]
#endif
        public string MainRef { get; set; }

        [DataMember(Name = "secondaryRef", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondaryRef")]
#endif
        public string SecondaryRef { get; set; }

        [DataMember(Name = "mainSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainSection")]
#endif
        public string MainSection { get; set; }

        [DataMember(Name = "secondarySection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySection")]
#endif
        public string SecondarySection { get; set; }

        [DataMember(Name = "mainSteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainSteelGrade")]
#endif
        public string MainSteelGrade { get; set; }

        [DataMember(Name = "secondarySteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySteelGrade")]
#endif
        public string SecondarySteelGrade { get; set; }

        [DataMember(Name = "plateSteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateSteelGrade")]
#endif
        public string PlateSteelGrade { get; set; }

        [DataMember(Name = "intersectionAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("intersectionAngleDeg")]
#endif
        public double? IntersectionAngleDeg { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionLoadsSpec
    {
        [DataMember(Name = "shearKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("shearKn")]
#endif
        public double? ShearKn { get; set; }

        [DataMember(Name = "momentKnM", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("momentKnM")]
#endif
        public double? MomentKnM { get; set; }

        [DataMember(Name = "axialKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axialKn")]
#endif
        public double? AxialKn { get; set; }

        [DataMember(Name = "seismicIntensity", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("seismicIntensity")]
#endif
        public int? SeismicIntensity { get; set; }

        [DataMember(Name = "importanceFactorGamma0", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("importanceFactorGamma0")]
#endif
        public double? ImportanceFactorGamma0 { get; set; }

        [DataMember(Name = "seismicFactorGammaRE", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("seismicFactorGammaRE")]
#endif
        public double? SeismicFactorGammaRE { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionDetailingSpec
    {
        [DataMember(Name = "plateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateThicknessMm")]
#endif
        public double? PlateThicknessMm { get; set; }

        [DataMember(Name = "plateWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateWidthMm")]
#endif
        public double? PlateWidthMm { get; set; }

        [DataMember(Name = "plateHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateHeightMm")]
#endif
        public double? PlateHeightMm { get; set; }

        [DataMember(Name = "isExtendedEndPlate", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isExtendedEndPlate")]
#endif
        public bool? IsExtendedEndPlate { get; set; }

        [DataMember(Name = "endPlateTopExtensionMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateTopExtensionMm")]
#endif
        public double? EndPlateTopExtensionMm { get; set; }

        [DataMember(Name = "endPlateBottomExtensionMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateBottomExtensionMm")]
#endif
        public double? EndPlateBottomExtensionMm { get; set; }

        [DataMember(Name = "hasColumnWebStiffener", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasColumnWebStiffener")]
#endif
        public bool? HasColumnWebStiffener { get; set; }

        [DataMember(Name = "columnStiffenerThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("columnStiffenerThicknessMm")]
#endif
        public double? ColumnStiffenerThicknessMm { get; set; }

        [DataMember(Name = "hasEndPlateStiffener", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasEndPlateStiffener")]
#endif
        public bool? HasEndPlateStiffener { get; set; }

        [DataMember(Name = "endPlateStiffenerThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateStiffenerThicknessMm")]
#endif
        public double? EndPlateStiffenerThicknessMm { get; set; }

        [DataMember(Name = "boltKind", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltKind")]
#endif
        public string BoltKind { get; set; }

        [DataMember(Name = "boltGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltGrade")]
#endif
        public string BoltGrade { get; set; }

        [DataMember(Name = "boltDesignation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltDesignation")]
#endif
        public string BoltDesignation { get; set; }

        [DataMember(Name = "boltDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltDiameterMm")]
#endif
        public int? BoltDiameterMm { get; set; }

        [DataMember(Name = "boltLengthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltLengthMm")]
#endif
        public double? BoltLengthMm { get; set; }

        [DataMember(Name = "washerBoreMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("washerBoreMm")]
#endif
        public double? WasherBoreMm { get; set; }

        [DataMember(Name = "nutAcrossFlatsMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("nutAcrossFlatsMm")]
#endif
        public double? NutAcrossFlatsMm { get; set; }

        [DataMember(Name = "boltRows", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltRows")]
#endif
        public int? BoltRows { get; set; }

        [DataMember(Name = "boltColumns", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltColumns")]
#endif
        public int? BoltColumns { get; set; }

        [DataMember(Name = "boltPitchMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltPitchMm")]
#endif
        public double? BoltPitchMm { get; set; }

        [DataMember(Name = "boltGaugeMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltGaugeMm")]
#endif
        public double? BoltGaugeMm { get; set; }

        [DataMember(Name = "edgeDistanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("edgeDistanceMm")]
#endif
        public double? EdgeDistanceMm { get; set; }

        [DataMember(Name = "endDistanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endDistanceMm")]
#endif
        public double? EndDistanceMm { get; set; }

        [DataMember(Name = "weldElectrode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("weldElectrode")]
#endif
        public string WeldElectrode { get; set; }

        [DataMember(Name = "weldQualityGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("weldQualityGrade")]
#endif
        public string WeldQualityGrade { get; set; }

        [DataMember(Name = "isFlangeFullPenetrationWeld", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isFlangeFullPenetrationWeld")]
#endif
        public bool? IsFlangeFullPenetrationWeld { get; set; }

        [DataMember(Name = "webFilletLegMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("webFilletLegMm")]
#endif
        public double? WebFilletLegMm { get; set; }

        [DataMember(Name = "flangeFilletLegMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("flangeFilletLegMm")]
#endif
        public double? FlangeFilletLegMm { get; set; }

        // --- 2.4.0 高阶节点与相贯管节点专题参数 ---

        [DataMember(Name = "isRectangularTubularJoint", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isRectangularTubularJoint")]
#endif
        public bool? IsRectangularTubularJoint { get; set; }

        [DataMember(Name = "tubularGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tubularGapMm")]
#endif
        public double? TubularGapMm { get; set; }

        [DataMember(Name = "kkOutOfPlaneAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkOutOfPlaneAngleDeg")]
#endif
        public double? KkOutOfPlaneAngleDeg { get; set; }

        [DataMember(Name = "kkLongitudinalGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkLongitudinalGapMm")]
#endif
        public double? KkLongitudinalGapMm { get; set; }

        [DataMember(Name = "kkTransverseGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkTransverseGapMm")]
#endif
        public double? KkTransverseGapMm { get; set; }

        [DataMember(Name = "castLegCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("castLegCount")]
#endif
        public int? CastLegCount { get; set; }

        [DataMember(Name = "castTransitionRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("castTransitionRadiusMm")]
#endif
        public double? CastTransitionRadiusMm { get; set; }

        [DataMember(Name = "damperPinDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperPinDiameterMm")]
#endif
        public double? DamperPinDiameterMm { get; set; }

        [DataMember(Name = "damperPinHoleDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperPinHoleDiameterMm")]
#endif
        public double? DamperPinHoleDiameterMm { get; set; }

        [DataMember(Name = "damperEarEndDistMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperEarEndDistMm")]
#endif
        public double? DamperEarEndDistMm { get; set; }

        [DataMember(Name = "uRibCutoutKind", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uRibCutoutKind")]
#endif
        public string URibCutoutKind { get; set; }

        [DataMember(Name = "deckPlateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("deckPlateThicknessMm")]
#endif
        public double? DeckPlateThicknessMm { get; set; }

        [DataMember(Name = "uRibCutoutRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uRibCutoutRadiusMm")]
#endif
        public double? URibCutoutRadiusMm { get; set; }

        [DataMember(Name = "xBraceCrossingClearanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xBraceCrossingClearanceMm")]
#endif
        public double? XBraceCrossingClearanceMm { get; set; }

        [DataMember(Name = "xBraceCrossingAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xBraceCrossingAngleDeg")]
#endif
        public double? XBraceCrossingAngleDeg { get; set; }
    }

    [DataContract]
    public sealed class DslAssemblyGroupSpec
    {
        [DataMember(Name = "groupName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("groupName")]
#endif
        public string GroupName { get; set; }

        [DataMember(Name = "memberRefs")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberRefs")]
#endif
        public List<string> MemberRefs { get; set; } = new List<string>();
    }

    /// <summary>DSL 解析/语义/门禁通用诊断条目。</summary>
    public sealed class DslDiagnostic
    {
        public string Code { get; set; } = string.Empty;
        public CheckSeverity Severity { get; set; } = CheckSeverity.Fail;
        public string NodeId { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Suggestion { get; set; } = string.Empty;
    }

    /// <summary>DSL 解析阶段输出。</summary>
    public sealed class DslParseResult
    {
        public DslDocument Document { get; set; }
        public List<DslDiagnostic> Diagnostics { get; } = new List<DslDiagnostic>();
        public bool IsSuccess => Document != null && !HasErrors;
        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == CheckSeverity.Fail) return true;
                }
                return false;
            }
        }
    }
}
