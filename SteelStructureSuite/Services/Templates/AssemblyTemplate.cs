using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Templates
{
    /// <summary>
    /// 自由组合体模板中的单个成员快照（相对组合体基点的局部坐标与参数）。
    /// </summary>
    [DataContract]
    public sealed class AssemblyTemplateMember
    {
        [DataMember(Order = 1)] public ParametricStructureType StructureType { get; set; }
        [DataMember(Order = 2)] public double RelX { get; set; }
        [DataMember(Order = 3)] public double RelY { get; set; }
        [DataMember(Order = 4)] public double RelZ { get; set; }
        [DataMember(Order = 5)] public double RotationRad { get; set; }
        [DataMember(Order = 6)] public double Span { get; set; }
        [DataMember(Order = 7)] public double Length { get; set; }
        [DataMember(Order = 8)] public double Height { get; set; }
        [DataMember(Order = 9)] public double SubHeight { get; set; }
        [DataMember(Order = 10)] public double EndPointOffsetZ { get; set; }
        [DataMember(Order = 11)] public int BayCount { get; set; } = 2;
        [DataMember(Order = 12)] public string ColumnSection { get; set; }
        [DataMember(Order = 13)] public string BeamSection { get; set; }
        [DataMember(Order = 14)] public string BraceSection { get; set; }
        [DataMember(Order = 15)] public string Material { get; set; } = "Q355B";
        [DataMember(Order = 16)] public SectionAlignment SectionAlign { get; set; }
        [DataMember(Order = 17)] public ColumnBaseType BaseType { get; set; }
        [DataMember(Order = 18)] public double BasePlateThickness { get; set; } = 20.0;
        [DataMember(Order = 19)] public double BasePlateMargin { get; set; } = 120.0;
        [DataMember(Order = 20)] public double BaseStiffenerHeight { get; set; } = 180.0;
        [DataMember(Order = 21)] public double AnchorBoltDia { get; set; } = 24.0;
        [DataMember(Order = 22)] public int AnchorBoltCount { get; set; } = 4;
        [DataMember(Order = 23)] public double PedestalWidth { get; set; } = 600.0;
        [DataMember(Order = 24)] public double PedestalLength { get; set; } = 600.0;
        [DataMember(Order = 25)] public double PedestalDepth { get; set; } = 600.0;
        [DataMember(Order = 26)] public double TopRadius { get; set; }
        [DataMember(Order = 27)] public bool HelixCounterClockwise { get; set; } = true;
        [DataMember(Order = 28)] public SupportRootType SupportRoot { get; set; } = SupportRootType.WallExpansionPlate;
        [DataMember(Order = 29)] public bool SupportInverted { get; set; }
        [DataMember(Order = 30)] public PipeClampType PipeClamp { get; set; } = PipeClampType.UBolt;
        [DataMember(Order = 31)] public double PipeNominalDia { get; set; } = 100.0;
        [DataMember(Order = 32)] public int PipeCount { get; set; } = 1;
        [DataMember(Order = 33)] public double PipeSpacing { get; set; }
        [DataMember(Order = 34)] public SectionPlacementOrientation SectionOrientation { get; set; }
        [DataMember(Order = 35)] public PlanBaselineAlignment PlanAlign { get; set; }
        [DataMember(Order = 36, EmitDefaultValue = false)] public SteelPlateShapeMode PlateShapeMode { get; set; }
        [DataMember(Order = 37, EmitDefaultValue = false)] public SteelPlateOrientation PlateOrientation { get; set; }
        [DataMember(Order = 38, EmitDefaultValue = false)] public SteelPlateSurfaceType PlateSurfaceType { get; set; }
        [DataMember(Order = 39, EmitDefaultValue = false)] public double PlateThickness { get; set; }
        [DataMember(Order = 40, EmitDefaultValue = false)] public string PlateContourSerialized { get; set; }
        [DataMember(Order = 41, EmitDefaultValue = false)] public bool PlateBoltEnabled { get; set; }
        [DataMember(Order = 42, EmitDefaultValue = false)] public int PlateBoltRows { get; set; }
        [DataMember(Order = 43, EmitDefaultValue = false)] public int PlateBoltColumns { get; set; }
        [DataMember(Order = 44, EmitDefaultValue = false)] public double PlateBoltDiameter { get; set; }
        [DataMember(Order = 45, EmitDefaultValue = false)] public double PlateBoltLength { get; set; }
        [DataMember(Order = 46, EmitDefaultValue = false)] public double PlateWaveHeight { get; set; }
        [DataMember(Order = 47, EmitDefaultValue = false)] public double PlateWaveLength { get; set; }
        [DataMember(Order = 48, EmitDefaultValue = false)] public double PlateWeirNotchWidth { get; set; }
        [DataMember(Order = 49, EmitDefaultValue = false)] public double PlateWeirNotchDepth { get; set; }
        [DataMember(Order = 50, EmitDefaultValue = false)] public int PlateWeirNotchCount { get; set; }
        [DataMember(Order = 51, EmitDefaultValue = false)] public double PlateBottomWidth { get; set; }
        [DataMember(Order = 52, EmitDefaultValue = false)] public double PlateBottomLength { get; set; }
        [DataMember(Order = 53, EmitDefaultValue = false)] public string PipeClampPositionsSerialized { get; set; }
        [DataMember(Order = 54, EmitDefaultValue = false)] public string PipeSpecsText { get; set; }
        [DataMember(Order = 55, EmitDefaultValue = false)] public string PipeSpacingsText { get; set; }
        [DataMember(Order = 56, EmitDefaultValue = false)] public int RackTierCount { get; set; }
        [DataMember(Order = 57, EmitDefaultValue = false)] public string RackBaySpacingsText { get; set; }
        [DataMember(Order = 58, EmitDefaultValue = false)] public RackBraceMode RackBraceMode { get; set; }
        [DataMember(Order = 59, EmitDefaultValue = false)] public string ZoneBaysXText { get; set; }
        [DataMember(Order = 60, EmitDefaultValue = false)] public string ZoneBaysYText { get; set; }
        [DataMember(Order = 61, EmitDefaultValue = false)] public bool SkipStartPost { get; set; }
        [DataMember(Order = 62, EmitDefaultValue = false)] public StairLayoutMode StairLayout { get; set; }
        [DataMember(Order = 63, EmitDefaultValue = false)] public bool StairTurnLeft { get; set; }
        [DataMember(Order = 64, EmitDefaultValue = false)] public double StairWellGap { get; set; }
        [DataMember(Order = 76, EmitDefaultValue = false)] public int? SpiralStepCount { get; set; }
        [DataMember(Order = 77, EmitDefaultValue = false)] public string SpiralTreadMode { get; set; }
        [DataMember(Order = 78, EmitDefaultValue = false)] public double? SpiralTreadDepth { get; set; }
        [DataMember(Order = 79, EmitDefaultValue = false)] public double? SpiralTreadThickness { get; set; }
        [DataMember(Order = 80, EmitDefaultValue = false)] public double? SpiralTreadLipHeight { get; set; }
        [DataMember(Order = 81, EmitDefaultValue = false)] public double? SpiralAngleLeg { get; set; }
        [DataMember(Order = 82, EmitDefaultValue = false)] public double? SpiralAngleThickness { get; set; }
        [DataMember(Order = 65, EmitDefaultValue = false)] public string PlateBoltDesignation { get; set; }
        [DataMember(Order = 66, EmitDefaultValue = false)] public string PlateBoltGrade { get; set; }
        [DataMember(Order = 67, EmitDefaultValue = false)] public double PlateBoltEdgeMargin { get; set; }
        [DataMember(Order = 68, EmitDefaultValue = false)] public bool LockBaseElevation { get; set; }
        [DataMember(Order = 69, EmitDefaultValue = false)] public double StartCutYawDeg { get; set; }
        [DataMember(Order = 70, EmitDefaultValue = false)] public double StartCutPitchDeg { get; set; }
        [DataMember(Order = 71, EmitDefaultValue = false)] public double EndCutYawDeg { get; set; }
        [DataMember(Order = 72, EmitDefaultValue = false)] public double EndCutPitchDeg { get; set; }
        [DataMember(Order = 73, EmitDefaultValue = false)] public bool GeometryOnlyUnreviewed { get; set; }
        [DataMember(Order = 74, EmitDefaultValue = false)] public double? SectionRollDeg { get; set; }
        [DataMember(Order = 75, EmitDefaultValue = false)] public string MemberMachining { get; set; }
        [DataMember(Order = 83, EmitDefaultValue = false)] public double? MemberTaperEndDiameterMm { get; set; }

        public static AssemblyTemplateMember FromParams(SteelStructureParams p, Point3d baseOrigin)
        {
            return new AssemblyTemplateMember
            {
                StructureType = p.StructureType,
                RelX = Math.Round(p.Origin.X - baseOrigin.X, 3),
                RelY = Math.Round(p.Origin.Y - baseOrigin.Y, 3),
                RelZ = Math.Round(p.Origin.Z - baseOrigin.Z, 3),
                RotationRad = p.RotationRad,
                Span = p.Span,
                Length = p.Length,
                Height = p.Height,
                SubHeight = p.SubHeight,
                EndPointOffsetZ = p.EndPointOffsetZ,
                StartCutYawDeg = p.StartCutYawDeg,
                StartCutPitchDeg = p.StartCutPitchDeg,
                EndCutYawDeg = p.EndCutYawDeg,
                EndCutPitchDeg = p.EndCutPitchDeg,
                GeometryOnlyUnreviewed = p.GeometryOnlyUnreviewed,
                BayCount = p.BayCount,
                ColumnSection = p.ColumnSection,
                BeamSection = p.BeamSection,
                BraceSection = p.BraceSection,
                Material = p.Material,
                SectionAlign = p.SectionAlign,
                BaseType = p.BaseType,
                BasePlateThickness = p.BasePlateThickness,
                BasePlateMargin = p.BasePlateMargin,
                BaseStiffenerHeight = p.BaseStiffenerHeight,
                AnchorBoltDia = p.AnchorBoltDia,
                AnchorBoltCount = p.AnchorBoltCount,
                PedestalWidth = p.PedestalWidth,
                PedestalLength = p.PedestalLength,
                PedestalDepth = p.PedestalDepth,
                TopRadius = p.TopRadius,
                HelixCounterClockwise = p.HelixCounterClockwise,
                SupportRoot = p.SupportRoot,
                SupportInverted = p.SupportInverted,
                PipeClamp = p.PipeClamp,
                PipeNominalDia = p.PipeNominalDia,
                PipeCount = p.PipeCount,
                PipeSpacing = p.PipeSpacing,
                SectionOrientation = p.SectionOrientation,
                SectionRollDeg = p.SectionRollDeg,
                MemberMachining = p.MemberMachining,
                MemberTaperEndDiameterMm=p.MemberTaperEndDiameterMm,
                PlanAlign = p.PlanAlign,
                PlateShapeMode = p.PlateShapeMode,
                PlateOrientation = p.PlateOrientation,
                PlateSurfaceType = p.PlateSurfaceType,
                PlateThickness = p.PlateThickness,
                PlateContourSerialized = p.PlateContourSerialized,
                PlateBoltEnabled = p.PlateBoltEnabled,
                PlateBoltRows = p.PlateBoltRows,
                PlateBoltColumns = p.PlateBoltColumns,
                PlateBoltDiameter = p.PlateBoltDiameter,
                PlateBoltLength = p.PlateBoltLength,
                PlateWaveHeight = p.PlateWaveHeight,
                PlateWaveLength = p.PlateWaveLength,
                PlateWeirNotchWidth = p.PlateWeirNotchWidth,
                PlateWeirNotchDepth = p.PlateWeirNotchDepth,
                PlateWeirNotchCount = p.PlateWeirNotchCount,
                PlateBottomWidth = p.PlateBottomWidth,
                PlateBottomLength = p.PlateBottomLength,
                PipeClampPositionsSerialized = p.PipeClampPositionsSerialized,
                PipeSpecsText = p.PipeSpecsText ?? string.Empty,
                PipeSpacingsText = p.PipeSpacingsText ?? string.Empty,
                RackTierCount = p.RackTierCount,
                RackBaySpacingsText = p.RackBaySpacingsText ?? string.Empty,
                RackBraceMode = p.RackBraceMode,
                ZoneBaysXText = p.ZoneBaysXText ?? string.Empty,
                ZoneBaysYText = p.ZoneBaysYText ?? string.Empty,
                SkipStartPost = p.SkipStartPost,
                StairLayout = p.StairLayout,
                StairTurnLeft = p.StairTurnLeft,
                StairWellGap = p.StairWellGap,
                SpiralStepCount = p.SpiralStepCount,
                SpiralTreadMode = p.SpiralTreadMode,
                SpiralTreadDepth = p.SpiralTreadDepth,
                SpiralTreadThickness = p.SpiralTreadThickness,
                SpiralTreadLipHeight = p.SpiralTreadLipHeight,
                SpiralAngleLeg = p.SpiralAngleLeg,
                SpiralAngleThickness = p.SpiralAngleThickness,

                PlateBoltDesignation = p.PlateBoltDesignation,
                PlateBoltGrade = string.IsNullOrWhiteSpace(p.PlateBoltGrade) ? "10.9S" : p.PlateBoltGrade,
                PlateBoltEdgeMargin = p.PlateBoltEdgeMargin,
                LockBaseElevation = p.LockBaseElevation
            };
        }

        private static TEnum SanitizeEnum<TEnum>(TEnum value, TEnum defaultValue) where TEnum : struct
        {
            return Enum.IsDefined(typeof(TEnum), value) ? value : defaultValue;
        }

        public SteelStructureParams ToParams(Point3d targetOrigin, double groupRotationRad)
        {
            double cos = Math.Cos(groupRotationRad);
            double sin = Math.Sin(groupRotationRad);
            double rx = RelX * cos - RelY * sin;
            double ry = RelX * sin + RelY * cos;

            var result = new SteelStructureParams
            {
                StructureType = SanitizeEnum(StructureType, ParametricStructureType.PortalFrame),
                Origin = new Point3d(targetOrigin.X + rx, targetOrigin.Y + ry, targetOrigin.Z + RelZ),
                RotationRad = RotationRad + groupRotationRad,
                Span = Span,
                Length = Length,
                Height = Height,
                SubHeight = SubHeight,
                EndPointOffsetZ = EndPointOffsetZ,
                StartCutYawDeg = StartCutYawDeg,
                StartCutPitchDeg = StartCutPitchDeg,
                EndCutYawDeg = EndCutYawDeg,
                EndCutPitchDeg = EndCutPitchDeg,
                GeometryOnlyUnreviewed = GeometryOnlyUnreviewed,
                BayCount = BayCount,
                ColumnSection = ColumnSection ?? "HW200x200x8x12",
                BeamSection = BeamSection ?? "HW200x200x8x12",
                BraceSection = BraceSection ?? "L100x100x8",
                Material = Material ?? "Q355B",
                SectionAlign = SanitizeEnum(SectionAlign, SectionAlignment.Center),
                BaseType = SanitizeEnum(BaseType, ColumnBaseType.None),
                BasePlateThickness = BasePlateThickness,
                BasePlateMargin = BasePlateMargin,
                BaseStiffenerHeight = BaseStiffenerHeight,
                AnchorBoltDia = AnchorBoltDia,
                AnchorBoltCount = AnchorBoltCount,
                PedestalWidth = PedestalWidth,
                PedestalLength = PedestalLength,
                PedestalDepth = PedestalDepth,
                TopRadius = TopRadius,
                HelixCounterClockwise = HelixCounterClockwise,
                SupportRoot = SanitizeEnum(SupportRoot, SupportRootType.WallExpansionPlate),
                SupportInverted = SupportInverted,
                PipeClamp = SanitizeEnum(
                    PipeClamp,
                    SteelStructureSuite.Domain.Engineering.PipeSupportPanelRules.SupportsBeamClamp(
                        SanitizeEnum(StructureType, ParametricStructureType.PortalFrame))
                        ? PipeClampType.UBolt
                        : PipeClampType.None),
                PipeNominalDia = PipeNominalDia,
                PipeCount = PipeCount,
                PipeSpacing = PipeSpacing,
                SectionOrientation = SanitizeEnum(SectionOrientation, SectionPlacementOrientation.Vertical),
                SectionRollDeg = SectionRollDeg,
                MemberMachining = MemberMachining ?? string.Empty,
                MemberTaperEndDiameterMm=MemberTaperEndDiameterMm,
                PlanAlign = SanitizeEnum(PlanAlign, PlanBaselineAlignment.Center),
                PlateShapeMode = SanitizeEnum(PlateShapeMode, SteelPlateShapeMode.Rectangle),
                PlateOrientation = SanitizeEnum(PlateOrientation, SteelPlateOrientation.Horizontal),
                PlateSurfaceType = SanitizeEnum(PlateSurfaceType, SteelPlateSurfaceType.Plain),
                PlateThickness = PlateThickness > 0.5 ? PlateThickness : 12.0,
                PlateContourSerialized = PlateContourSerialized ?? string.Empty,
                PlateBoltEnabled = PlateBoltEnabled,
                PlateBoltRows = PlateBoltRows > 0 ? PlateBoltRows : 2,
                PlateBoltColumns = PlateBoltColumns > 0 ? PlateBoltColumns : 2,
                PlateBoltDiameter = PlateBoltDiameter > 0.5 ? PlateBoltDiameter : 20.0,
                PlateBoltLength = PlateBoltLength,
                PlateWaveHeight = PlateWaveHeight,
                PlateWaveLength = PlateWaveLength > 5.0 ? PlateWaveLength : 160.0,
                PlateWeirNotchWidth = PlateWeirNotchWidth > 10.0 ? PlateWeirNotchWidth : 120.0,
                PlateWeirNotchDepth = PlateWeirNotchDepth > 10.0 ? PlateWeirNotchDepth : 60.0,
                PlateWeirNotchCount = PlateWeirNotchCount > 0 ? PlateWeirNotchCount : 4,
                PlateBottomWidth = PlateBottomWidth > 10.0 ? PlateBottomWidth : 300.0,
                PlateBottomLength = PlateBottomLength > 10.0 ? PlateBottomLength : 300.0,
                PipeClampPositionsSerialized = PipeClampPositionsSerialized ?? string.Empty,
                PipeSpecsText = PipeSpecsText ?? string.Empty,
                PipeSpacingsText = PipeSpacingsText ?? string.Empty,
                RackTierCount = RackTierCount > 0 ? RackTierCount : 0,
                RackBaySpacingsText = RackBaySpacingsText ?? string.Empty,
                RackBraceMode = SanitizeEnum(RackBraceMode, RackBraceMode.Both),
                ZoneBaysXText = ZoneBaysXText ?? string.Empty,
                ZoneBaysYText = ZoneBaysYText ?? string.Empty,
                SkipStartPost = SkipStartPost,
                StairLayout = SanitizeEnum(StairLayout, StairLayoutMode.SingleFlight),
                StairTurnLeft = StairTurnLeft,
                StairWellGap = StairWellGap > 0.0 ? StairWellGap : 0.0,
                SpiralStepCount = SpiralStepCount ?? 0,
                SpiralTreadMode = SpiralTreadMode ?? "FoldedPlate",
                SpiralTreadDepth = SpiralTreadDepth ?? 280.0,
                SpiralTreadThickness = SpiralTreadThickness ?? 4.0,
                SpiralTreadLipHeight = SpiralTreadLipHeight ?? 40.0,
                SpiralAngleLeg = SpiralAngleLeg ?? 50.0,
                SpiralAngleThickness = SpiralAngleThickness ?? 5.0,

                PlateBoltGrade = string.IsNullOrWhiteSpace(PlateBoltGrade) ? "10.9S" : PlateBoltGrade,
                PlateBoltEdgeMargin = PlateBoltEdgeMargin > 0.5 ? PlateBoltEdgeMargin : 50.0,
                LockBaseElevation = LockBaseElevation
            };

            if (!string.IsNullOrWhiteSpace(PlateBoltDesignation))
            {
                result.PlateBoltDesignation = PlateBoltDesignation;
            }

            return result;
        }
    }

    /// <summary>
    /// 自由组合体模板：保存由多个立柱、横杆、斜撑等组成的组合体，支持跨图纸一键动态放置。
    /// </summary>
    [DataContract]
    public sealed class AssemblyTemplate
    {
        [DataMember(Order = 1)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
        [DataMember(Order = 2)] public string Name { get; set; } = string.Empty;
        [DataMember(Order = 3)] public string Note { get; set; } = string.Empty;
        [DataMember(Order = 4)] public DateTime CreatedAt { get; set; } = DateTime.Now;
        [DataMember(Order = 5)] public DateTime UpdatedAt { get; set; } = DateTime.Now;
        [DataMember(Order = 6)] public double ApproxSpan { get; set; }
        [DataMember(Order = 7)] public double ApproxHeight { get; set; }
        [DataMember(Order = 8)] public string MainSectionSummary { get; set; } = string.Empty;
        [DataMember(Order = 9)] public List<AssemblyTemplateMember> Members { get; set; } = new List<AssemblyTemplateMember>();

        public static AssemblyTemplate CreateFromStructures(string name, string note, IList<SteelStructureParams> structures)
        {
            var valid = (structures ?? Array.Empty<SteelStructureParams>()).Where(s => s != null).ToList();
            if (valid.Count == 0) return null;

            // 通过各成员真实三维线框包围盒计算组合体整体范围与插入基点
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            double minZ = double.MaxValue, maxZ = double.MinValue;

            void IncludePt(Point3d pt)
            {
                if (pt.X < minX) minX = pt.X;
                if (pt.X > maxX) maxX = pt.X;
                if (pt.Y < minY) minY = pt.Y;
                if (pt.Y > maxY) maxY = pt.Y;
                if (pt.Z < minZ) minZ = pt.Z;
                if (pt.Z > maxZ) maxZ = pt.Z;
            }

            foreach (SteelStructureParams s in valid)
            {
                IncludePt(s.Origin);
                List<Tuple<Point3d, Point3d>> segs = null;
                try { segs = SteelStructureBuilder.BuildFastPreviewWireframeLines(s); } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[AssemblyTemplate] " + exSilent1.Message); }
                if (segs != null && segs.Count > 0)
                {
                    foreach (var seg in segs)
                    {
                        IncludePt(seg.Item1);
                        IncludePt(seg.Item2);
                    }
                }
                else
                {
                    double cos = Math.Cos(s.RotationRad);
                    double sin = Math.Sin(s.RotationRad);
                    double sx = Math.Max(0.0, s.Span);
                    double sy = Math.Max(0.0, s.Length);
                    double sz = Math.Max(Math.Max(0.0, s.Height), Math.Abs(s.EndPointOffsetZ));
                    IncludePt(new Point3d(s.Origin.X + sx * cos - sy * sin, s.Origin.Y + sx * sin + sy * cos, s.Origin.Z + sz));
                }
            }

            if (minX > maxX) { minX = maxX = 0.0; minY = maxY = 0.0; minZ = maxZ = 0.0; }
            Point3d baseOrigin = new Point3d(minX, minY, minZ);

            var secs = valid
                .Select(s => s.PrimarySectionDisplayName)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            double spanXY = Math.Max(Math.Max(0.0, maxX - minX), Math.Max(0.0, maxY - minY));
            var tpl = new AssemblyTemplate
            {
                Name = (name ?? "组合体模板").Trim(),
                Note = (note ?? string.Empty).Trim(),
                ApproxSpan = Math.Round(spanXY, 0),
                ApproxHeight = Math.Round(Math.Max(0.0, maxZ - minZ), 0),
                MainSectionSummary = secs.Count <= 2 ? string.Join(" / ", secs) : string.Join(" / ", secs.Take(2)) + " 等"
            };

            foreach (SteelStructureParams s in valid)
            {
                tpl.Members.Add(AssemblyTemplateMember.FromParams(s, baseOrigin));
            }
            return tpl;
        }

        /// <summary>
        /// 按成员相对坐标与几何尺寸动态计算组合体外形尺寸（长×宽×高，单位 mm），
        /// 不修改 AssemblyTemplates.json 持久化字段结构，确保旧模板无损兼容。
        /// </summary>
        public static void ComputeBoundingDimensionsMm(
            AssemblyTemplate tpl,
            out double lengthX,
            out double widthY,
            out double heightZ)
        {
            lengthX = 0.0;
            widthY = 0.0;
            heightZ = 0.0;
            if (tpl == null) return;

            if (tpl.Members == null || tpl.Members.Count == 0)
            {
                lengthX = Math.Max(0.0, tpl.ApproxSpan);
                heightZ = Math.Max(0.0, tpl.ApproxHeight);
                return;
            }

            var members = new List<AssemblyBoundingMember>(tpl.Members.Count);
            foreach (AssemblyTemplateMember m in tpl.Members)
            {
                if (m == null) continue;
                members.Add(new AssemblyBoundingMember
                {
                    RelX = m.RelX,
                    RelY = m.RelY,
                    RelZ = m.RelZ,
                    RotationRad = m.RotationRad,
                    Span = m.Span,
                    Length = m.Length,
                    Height = m.Height,
                    EndPointOffsetZ = m.EndPointOffsetZ,
                });
            }

            AssemblyBoundingCalculator.Compute(
                members, tpl.ApproxSpan, tpl.ApproxHeight, out lengthX, out widthY, out heightZ);
        }
    }
}
