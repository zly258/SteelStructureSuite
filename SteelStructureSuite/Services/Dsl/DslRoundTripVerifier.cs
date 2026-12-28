using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>无头 Round-Trip 往返一致性校验报告。</summary>
    public sealed class DslRoundTripReport
    {
        public bool IsLossless { get; set; }
        public int DifferenceCount { get; set; }
        public string OriginalJsonSha256 { get; set; } = string.Empty;
        public string RoundTrippedJsonSha256 { get; set; } = string.Empty;
        public List<string> Differences { get; } = new List<string>();
    }

    /// <summary>
    /// DSL 反向导出无头映射工具与 Round-Trip 参数级一致性校验器：
    /// 1. Verify：序列化 → 解析 → 字段级 Diff，验证零参数丢失；
    /// 2. FromAxisGridParams / FromConnectionInput：供 CAD 反向导出器复用，将领域对象无损转为标准 DSL v1.0 节点。
    /// </summary>
    public static class DslRoundTripVerifier
    {
        public static DslRoundTripReport Verify(DslDocument source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            DslDocument hydratedSource = DslDefaultHydrator.Hydrate(source);
            string json1 = DslJsonCodec.SerializeDocument(hydratedSource);
            var parse = DslDocumentParser.Parse(json1);

            var report = new DslRoundTripReport
            {
                OriginalJsonSha256 = DslTraceSerializer.ComputeSha256Hex(json1)
            };

            if (!parse.IsSuccess || parse.Document == null)
            {
                report.IsLossless = false;
                foreach (var d in parse.Diagnostics)
                    report.Differences.Add($"PARSE_FAIL[{d.Code}] {d.Path}: {d.Message}");
                report.DifferenceCount = report.Differences.Count;
                return report;
            }

            DslDocument hydratedRoundTripped = DslDefaultHydrator.Hydrate(parse.Document);
            string json2 = DslJsonCodec.SerializeDocument(hydratedRoundTripped);
            report.RoundTrippedJsonSha256 = DslTraceSerializer.ComputeSha256Hex(json2);

            DslDiffResult diff = DslDocumentDiffer.Diff(hydratedSource, hydratedRoundTripped);
            foreach (var c in diff.Changes)
            {
                string fields = c.ChangedFields.Count > 0 ? string.Join(", ", c.ChangedFields) : c.ChangeKind.ToString();
                report.Differences.Add($"{c.Category}/{c.NodeId} ({c.ChangeKind}): {fields}");
            }

            report.DifferenceCount = report.Differences.Count;
            report.IsLossless = report.DifferenceCount == 0;
            return report;
        }

        public static DslAxisGridSpec FromAxisGridParams(string gridId, AxisGridParams p)
        {
            if (p == null) return null;
            return new DslAxisGridSpec
            {
                Id = string.IsNullOrWhiteSpace(gridId) ? "GRID-EXPORT-01" : gridId.Trim(),
                Mode = p.Mode.ToString(),
                Origin = new List<double> { p.OriginX, p.OriginY, p.OriginZ },
                XAxis = new DslAxisXSpec
                {
                    StartNumber = p.XStartNumber,
                    Step = p.XNumberStep,
                    Digits = p.XNumberDigits,
                    Spacings = p.XSpacings != null ? new List<double>(p.XSpacings) : new List<double>()
                },
                YAxis = new DslAxisYSpec
                {
                    LabelMode = p.YLabelMode.ToString(),
                    StartNumber = p.YStartNumber,
                    Digits = p.YNumberDigits,
                    StartLetter = p.YStartLetter,
                    Step = p.YNumberStep,
                    SkipIoZ = p.YSkipIoZ,
                    Spacings = p.YSpacings != null ? new List<double>(p.YSpacings) : new List<double>()
                },
                Levels = p.Levels != null ? new List<double>(p.Levels) : new List<double>(),
                LevelLabels = p.LevelLabels != null ? new List<string>(p.LevelLabels) : new List<string>(),
                SlopePercent = p.SlopePercent,
                SlopeDirection = p.SlopeDirection.ToString(),
                DrawBubbles = p.DrawBubbles,
                BubbleRadius = p.BubbleRadius,
                LabelTextHeight = p.LabelTextHeight,
                Extension = p.Extension
            };
        }

        public static DslConnectionSpec FromConnectionInput(
            string nodeId,
            ConnectionDesignInput input,
            double originX,
            double originY,
            double originZ,
            double[] mainAxis,
            double[] secondaryAxis,
            string mainRefNodeId = null,
            string secondaryRefNodeId = null)
        {
            if (input == null) return null;
            return new DslConnectionSpec
            {
                Id = string.IsNullOrWhiteSpace(nodeId) ? "CN-EXPORT-01" : nodeId.Trim(),
                ConnectionId = input.ConnectionId,
                NodeLabel = input.NodeLabel,
                ConnectionType = input.ConnectionType.ToString(),
                Placement = new DslPlacementSpec
                {
                    Mode = "world",
                    Origin = new List<double> { originX, originY, originZ }
                },
                Frame = new DslConnectionFrameSpec
                {
                    MainAxis = mainAxis != null && mainAxis.Length == 3 ? mainAxis.ToList() : new List<double> { 0, 0, 1 },
                    SecondaryAxis = secondaryAxis != null && secondaryAxis.Length == 3 ? secondaryAxis.ToList() : new List<double> { 1, 0, 0 }
                },
                Members = new DslConnectionMembersSpec
                {
                    MainRef = string.IsNullOrWhiteSpace(mainRefNodeId) ? null : mainRefNodeId,
                    SecondaryRef = string.IsNullOrWhiteSpace(secondaryRefNodeId) ? null : secondaryRefNodeId,
                    MainSection = input.MainSection?.Name,
                    SecondarySection = input.SecondarySection?.Name,
                    MainSteelGrade = input.MainSteelGrade.ToString(),
                    SecondarySteelGrade = input.SecondarySteelGrade.ToString(),
                    PlateSteelGrade = input.PlateSteelGrade.ToString(),
                    IntersectionAngleDeg = input.IntersectionAngleDeg
                },
                Loads = new DslConnectionLoadsSpec
                {
                    ShearKn = input.ShearKn,
                    MomentKnM = input.MomentKnM,
                    AxialKn = input.AxialKn,
                    SeismicIntensity = input.SeismicIntensity,
                    ImportanceFactorGamma0 = input.ImportanceFactorGamma0,
                    SeismicFactorGammaRE = input.SeismicFactorGammaRE
                },
                Detailing = new DslConnectionDetailingSpec
                {
                    PlateThicknessMm = input.PlateThicknessMm,
                    PlateWidthMm = input.PlateWidthMm,
                    PlateHeightMm = input.PlateHeightMm,
                    IsExtendedEndPlate = input.IsExtendedEndPlate,
                    EndPlateTopExtensionMm = input.EndPlateTopExtensionMm,
                    EndPlateBottomExtensionMm = input.EndPlateBottomExtensionMm,
                    HasColumnWebStiffener = input.HasColumnWebStiffener,
                    ColumnStiffenerThicknessMm = input.ColumnStiffenerThicknessMm,
                    HasEndPlateStiffener = input.HasEndPlateStiffener,
                    EndPlateStiffenerThicknessMm = input.EndPlateStiffenerThicknessMm,
                    BoltKind = input.BoltKind.ToString(),
                    BoltGrade = input.BoltGrade.ToString(),
                    BoltDesignation = $"M{input.BoltDiameterMm}",
                    BoltDiameterMm = input.BoltDiameterMm,
                    BoltRows = input.BoltRows,
                    BoltColumns = input.BoltColumns,
                    BoltPitchMm = input.BoltPitchMm,
                    BoltGaugeMm = input.BoltGaugeMm,
                    EdgeDistanceMm = input.EdgeDistanceMm,
                    EndDistanceMm = input.EndDistanceMm,
                    WeldElectrode = input.WeldElectrode.ToString(),
                    WeldQualityGrade = input.WeldQualityGrade.ToString(),
                    IsFlangeFullPenetrationWeld = input.IsFlangeFullPenetrationWeld,
                    WebFilletLegMm = input.WebFilletLegMm,
                    FlangeFilletLegMm = input.FlangeFilletLegMm,
                    IsRectangularTubularJoint = input.IsRectangularTubularJoint,
                    TubularGapMm = input.TubularGapMm,
                    KkOutOfPlaneAngleDeg = input.KkOutOfPlaneAngleDeg,
                    KkLongitudinalGapMm = input.KkLongitudinalGapMm,
                    KkTransverseGapMm = input.KkTransverseGapMm,
                    CastLegCount = input.CastLegCount,
                    CastTransitionRadiusMm = input.CastTransitionRadiusMm,
                    DamperPinDiameterMm = input.DamperPinDiameterMm,
                    DamperPinHoleDiameterMm = input.DamperPinHoleDiameterMm,
                    DamperEarEndDistMm = input.DamperEarEndDistMm,
                    URibCutoutKind = input.URibCutoutKind.ToString(),
                    DeckPlateThicknessMm = input.DeckPlateThicknessMm,
                    URibCutoutRadiusMm = input.URibCutoutRadiusMm,
                    XBraceCrossingClearanceMm = input.XBraceCrossingClearanceMm,
                    XBraceCrossingAngleDeg = input.XBraceCrossingAngleDeg
                }
            };
        }

        /// <summary>
        /// 构造构件 DSL 选项段：空文本、默认管廊层数（0）与默认支撑模式（Both）保持为 null 以省略序列化输出。
        /// 供 CAD 反向导出器与无头往返测试共享，保证双向映射语义单一事实来源。
        /// </summary>
        public static DslStructureOptionsSpec BuildStructureOptions(
            string sectionAlign,
            string sectionOrientation,
            string planAlign,
            string zoneBaysXText = null,
            string zoneBaysYText = null,
            int rackTierCount = 0,
            string rackBaySpacingsText = null,
            RackBraceMode rackBraceMode = RackBraceMode.Both,
            string pipeSpecsText = null,
            string pipeSpacingsText = null,
            string baseType = null,
            string stairLayout = null,
            string supportRoot = null,
            string pipeClamp = null,
            double? pipeNominalDia = null,
            int? pipeCount = null,
            double? endPointOffsetZ = null,
            bool? supportInverted = null,
            bool? skipStartPost = null,
            bool? stairTurnLeft = null,
            double? stairWellGap = null,
            string plateShapeMode = null,
            string plateOrientation = null,
            string plateSurfaceType = null,
            string plateContourSerialized = null,
            bool? plateBoltEnabled = null,
            int? plateBoltRows = null,
            int? plateBoltColumns = null,
            double? plateBoltDiameter = null,
            double? plateBoltLength = null,
            string plateBoltDesignation = null,
            string plateBoltGrade = null,
            double? plateBoltEdgeMargin = null,
            double? basePlateThickness = null,
            double? basePlateMargin = null,
            double? baseStiffenerHeight = null,
            double? anchorBoltDia = null,
            int? anchorBoltCount = null,
            double? pedestalWidth = null,
            double? pedestalLength = null,
            double? pedestalDepth = null,
            double? plateBottomWidth = null,
            double? plateBottomLength = null,
            double? plateWeirNotchWidth = null,
            double? plateWeirNotchDepth = null,
            int? plateWeirNotchCount = null,
            double? startCutYawDeg = null,
            double? startCutPitchDeg = null,
            double? endCutYawDeg = null,
            double? endCutPitchDeg = null,
            double? sectionRollDeg = null,
            string memberMachining = null,
            int? spiralStepCount = null,
            string spiralTreadMode = null,
            double? spiralTreadDepth = null,
            double? spiralTreadThickness = null,
            double? spiralTreadLipHeight = null,
            double? spiralAngleLeg = null,
            double? spiralAngleThickness = null, double? memberTaperEndDiameterMm = null)
        {
            return new DslStructureOptionsSpec
            {
                SectionAlign = string.IsNullOrWhiteSpace(sectionAlign) ? "Center" : sectionAlign.Trim(),
                SectionOrientation = string.IsNullOrWhiteSpace(sectionOrientation) ? "Vertical" : sectionOrientation.Trim(),
                PlanAlign = string.IsNullOrWhiteSpace(planAlign) ? "Center" : planAlign.Trim(),
                BaseType = NormalizeOptionalText(baseType),
                StairLayout = NormalizeOptionalText(stairLayout),
                SupportRoot = NormalizeOptionalText(supportRoot),
                PipeClamp = NormalizeOptionalText(pipeClamp),
                PipeNominalDia = pipeNominalDia,
                PipeCount = pipeCount,
                ZoneBaysXText = NormalizeOptionalText(zoneBaysXText),
                ZoneBaysYText = NormalizeOptionalText(zoneBaysYText),
                RackTierCount = rackTierCount > 0 ? rackTierCount : (int?)null,
                RackBaySpacingsText = NormalizeOptionalText(rackBaySpacingsText),
                RackBraceMode = rackBraceMode == RackBraceMode.Both ? null : rackBraceMode.ToString(),
                PipeSpecsText = NormalizeOptionalText(pipeSpecsText),
                PipeSpacingsText = NormalizeOptionalText(pipeSpacingsText),
                EndPointOffsetZ = endPointOffsetZ,
                StartCutYawDeg = startCutYawDeg,
                StartCutPitchDeg = startCutPitchDeg,
                EndCutYawDeg = endCutYawDeg,
                EndCutPitchDeg = endCutPitchDeg,
                SectionRollDeg = sectionRollDeg,
                MemberMachining = NormalizeOptionalText(memberMachining),
                MemberTaperEndDiameterMm=memberTaperEndDiameterMm,
                SupportInverted = supportInverted,
                SkipStartPost = skipStartPost,
                StairTurnLeft = stairTurnLeft,
                StairWellGap = stairWellGap,
                SpiralStepCount = spiralStepCount,
                SpiralTreadMode = spiralTreadMode,
                SpiralTreadDepth = spiralTreadDepth,
                SpiralTreadThickness = spiralTreadThickness,
                SpiralTreadLipHeight = spiralTreadLipHeight,
                SpiralAngleLeg = spiralAngleLeg,
                SpiralAngleThickness = spiralAngleThickness,

                PlateShapeMode = NormalizeOptionalText(plateShapeMode),
                PlateOrientation = NormalizeOptionalText(plateOrientation),
                PlateSurfaceType = NormalizeOptionalText(plateSurfaceType),
                PlateContourSerialized = NormalizeOptionalText(plateContourSerialized),
                PlateBoltEnabled = plateBoltEnabled,
                PlateBoltRows = plateBoltRows,
                PlateBoltColumns = plateBoltColumns,
                PlateBoltDiameter = plateBoltDiameter,
                PlateBoltLength = plateBoltLength,
                PlateBoltDesignation = NormalizeOptionalText(plateBoltDesignation),
                PlateBoltGrade = NormalizeOptionalText(plateBoltGrade),
                PlateBoltEdgeMargin = plateBoltEdgeMargin,
                BasePlateThickness = basePlateThickness,
                BasePlateMargin = basePlateMargin,
                BaseStiffenerHeight = baseStiffenerHeight,
                AnchorBoltDia = anchorBoltDia,
                AnchorBoltCount = anchorBoltCount,
                PedestalWidth = pedestalWidth,
                PedestalLength = pedestalLength,
                PedestalDepth = pedestalDepth,
                PlateBottomWidth = plateBottomWidth,
                PlateBottomLength = plateBottomLength,
                PlateWeirNotchWidth = plateWeirNotchWidth,
                PlateWeirNotchDepth = plateWeirNotchDepth,
                PlateWeirNotchCount = plateWeirNotchCount
            };
        }

        /// <summary>从无头构建参数包反向构造标准 DSL 构件节点（保留 v2.5.0 全部 7 个扩展字段）。</summary>
        public static DslStructureSpec FromStructureBuildSpec(string nodeId, DslStructureBuildSpec spec)
        {
            if (spec == null) return null;
            string resolvedId = string.IsNullOrWhiteSpace(nodeId) ? "ST-EXPORT-01" : nodeId.Trim();
            RackBraceMode braceMode = RackBraceMode.Both;
            if (!string.IsNullOrWhiteSpace(spec.RackBraceMode) &&
                Enum.TryParse(spec.RackBraceMode.Trim(), true, out RackBraceMode parsedBrace) &&
                Enum.IsDefined(typeof(RackBraceMode), parsedBrace))
            {
                braceMode = parsedBrace;
            }

            double originX = spec.Origin != null ? spec.Origin.X : 0.0;
            double originY = spec.Origin != null ? spec.Origin.Y : 0.0;
            double originZ = spec.Origin != null ? spec.Origin.Z : 0.0;
            double rotationDeg = spec.Origin != null ? spec.Origin.RotationRad * 180.0 / Math.PI : 0.0;

            return new DslStructureSpec
            {
                Id = resolvedId,
                Tag = string.IsNullOrWhiteSpace(spec.Tag) ? resolvedId : spec.Tag.Trim(),
                StructureType = spec.StructureType.ToString(),
                Placement = new DslPlacementSpec
                {
                    Mode = "world",
                    Origin = new List<double> { originX, originY, originZ },
                    RotationDeg = rotationDeg
                },
                Geometry = new DslStructureGeometrySpec
                {
                    Span = spec.Span,
                    Length = spec.Length,
                    Height = spec.Height,
                    SubHeight = spec.SubHeight,
                    BayCount = spec.BayCount
                },
                Sections = new DslStructureSectionsSpec
                {
                    ColumnSection = spec.ColumnSection,
                    BeamSection = spec.BeamSection,
                    BraceSection = spec.BraceSection
                },
                Material = spec.Material,
                Options = BuildStructureOptions(
                    spec.SectionAlign,
                    spec.SectionOrientation,
                    spec.PlanAlign,
                    spec.ZoneBaysXText,
                    spec.ZoneBaysYText,
                    spec.RackTierCount,
                    spec.RackBaySpacingsText,
                    braceMode,
                    spec.PipeSpecsText,
                    spec.PipeSpacingsText,
                    spec.BaseType,
                    spec.StairLayout,
                    spec.SupportRoot,
                    spec.PipeClamp,
                    spec.PipeNominalDia,
                    spec.PipeCount,
                    spec.EndPointOffsetZ,
                    spec.SupportInverted,
                    spec.SkipStartPost,
                    spec.StairTurnLeft,
                    spec.StairWellGap,
                    spec.PlateShapeMode,
                    spec.PlateOrientation,
                    spec.PlateSurfaceType,
                    spec.PlateContourSerialized,
                    spec.PlateBoltEnabled,
                    spec.PlateBoltRows,
                    spec.PlateBoltColumns,
                    spec.PlateBoltDiameter,
                    spec.PlateBoltLength,
                    spec.PlateBoltDesignation,
                    spec.PlateBoltGrade,
                    spec.PlateBoltEdgeMargin,
                    spec.BasePlateThickness,
                    spec.BasePlateMargin,
                    spec.BaseStiffenerHeight,
                    spec.AnchorBoltDia,
                    spec.AnchorBoltCount,
                    spec.PedestalWidth,
                    spec.PedestalLength,
                    spec.PedestalDepth,
                    spec.PlateBottomWidth,
                    spec.PlateBottomLength,
                    spec.PlateWeirNotchWidth,
                    spec.PlateWeirNotchDepth,
                    spec.PlateWeirNotchCount,
                    spec.StartCutYawDeg,
                    spec.StartCutPitchDeg,
                    spec.EndCutYawDeg,
                    spec.EndCutPitchDeg,
                    spec.SectionRollDeg,
                    spec.MemberMachining,
                    spec.SpiralStepCount,
                    spec.SpiralTreadMode,
                    spec.SpiralTreadDepth,
                    spec.SpiralTreadThickness,
                    spec.SpiralTreadLipHeight,
                    spec.SpiralAngleLeg,
                    spec.SpiralAngleThickness, spec.MemberTaperEndDiameterMm)
            };
        }

        private static string NormalizeOptionalText(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
    }
}
