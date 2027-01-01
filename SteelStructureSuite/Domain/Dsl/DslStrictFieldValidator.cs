using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// 严格字段白名单校验：在反序列化前扫描原始 JSON 键名，拒绝未知/重复/不兼容字段，
    /// 防止拼写错误或旧版字段被静默忽略。所有路径与字段名精确回报（DSL-SCHEMA-001）。
    /// </summary>
    public static class DslStrictFieldValidator
    {
        private sealed class AllowedKeys
        {
            public readonly HashSet<string> Keys;
            public AllowedKeys(params string[] keys)
            {
                Keys = new HashSet<string>(keys, StringComparer.Ordinal);
            }
            public bool Contains(string key) => Keys.Contains(key);
        }

        private static AllowedKeys A(params string[] keys) => new AllowedKeys(keys);

        private static readonly AllowedKeys RootKeys = A(
            "$schema", "dslVersion", "minSuiteVersion", "metadata", "validationPolicy",
            "axisGrids", "gridModelings", "structures", "connections", "assemblyGroups", "customSections");
        private static readonly AllowedKeys PolicyKeys = A(
            "mode", "enforceConstructionBounds", "enforceEngineeringReview", "allowSectionFallback");
        private static readonly AllowedKeys UnitsKeys = A("length", "angle", "force", "moment");
        private static readonly AllowedKeys AxisGridKeys = A(
            "id", "name", "mode", "origin", "xAxis", "yAxis", "levels", "levelLabels", "slopePercent",
            "slopeDirection", "drawBubbles", "bubbleRadius", "labelTextHeight", "extension");
        private static readonly AllowedKeys AxisXKeys = A("labelMode", "startNumber", "step", "digits", "spacings");
        private static readonly AllowedKeys AxisYKeys = A(
            "labelMode", "startNumber", "digits", "startLetter", "step", "skipIoZ", "spacings");
        private static readonly AllowedKeys GridModelingKeys = A("id", "gridId", "kind", "options");
        private static readonly AllowedKeys GridModelingOptionKeys = A(
            "defaultHeightMm", "segmentedByStory", "sectionName", "cornerSectionName", "edgeSectionName",
            "primarySectionName", "secondarySectionName", "handrailSectionName", "material", "tagPrefix",
            "direction", "pattern", "xIndices", "yIndices", "levelIndices", "includeSecondaryBeams",
            "secondarySubdivisions", "thicknessMm", "includeHandrails");
        private static readonly AllowedKeys StructureKeys = A(
            "id", "tag", "structureType", "placement", "geometry", "profileExtrusion", "profileRevolution",
            "sphericalCap", "ellipsoidalHead", "sphericalJoint", "weldedGratingPanel", "circularTubePath",
            "clippedSteelStock", "tankShell", "tankSpiralStair", "tankRoofPlatform", "saddleSupport", "sections", "material", "decomposeToMembers", "options", "engineering",
            "trimToHost", "hostConstraint", "pattern");
        private static readonly AllowedKeys PlacementKeys = A(
            "mode", "origin", "gridId", "xAxis", "yAxis", "level", "levelLabel", "offset", "rotationDeg");
        private static readonly AllowedKeys GeometryKeys = A(
            "span", "length", "height", "subHeight", "bayCount", "wallThicknessMm", "diameterMm", "plateThicknessMm");
        private static readonly AllowedKeys SectionsKeys = A("columnSection", "beamSection", "braceSection", "customSection");
        private static readonly AllowedKeys CustomSectionKeys = A(
            "name", "shapeType", "H", "B", "Tw", "Tf", "rootRadiusMm", "outerCornerRadiusMm", "innerCornerRadiusMm");
        private static readonly AllowedKeys OptionKeys = A(
            "sectionAlign", "sectionOrientation", "sectionRollDeg", "memberMachining", "memberTaperEndDiameterMm",
            "planAlign", "baseType", "stairLayout", "supportRoot", "pipeClamp", "pipeNominalDia", "pipeCount",
            "zoneBaysXText", "zoneBaysYText", "rackTierCount", "rackBaySpacingsText", "rackBraceMode",
            "pipeSpecsText", "pipeSpacingsText", "endPointOffsetZ", "startCutYawDeg", "startCutPitchDeg",
            "endCutYawDeg", "endCutPitchDeg", "supportInverted", "skipStartPost", "stairTurnLeft", "stairWellGap",
            "spiralStepCount", "spiralTreadMode", "spiralTreadDepth", "spiralTreadThickness", "spiralTreadLipHeight",
            "spiralAngleLeg", "spiralAngleThickness", "plateShapeMode", "plateOrientation", "plateSurfaceType",
            "plateContourSerialized", "plateBoltEnabled", "plateBoltRows", "plateBoltColumns", "plateBoltDiameter",
            "plateBoltLength", "plateBoltDesignation", "plateBoltGrade", "plateBoltEdgeMargin", "basePlateThickness",
            "basePlateMargin", "baseStiffenerHeight", "anchorBoltDia", "anchorBoltCount", "pedestalWidth",
            "pedestalLength", "pedestalDepth", "plateBottomWidth", "plateBottomLength", "plateWeirNotchWidth",
            "plateWeirNotchDepth", "plateWeirNotchCount");
        private static readonly AllowedKeys EngineeringKeys = A(
            "steelGrade", "importanceFactorGamma0", "uniformLoadKnPerM", "areaLoadKnPerM2",
            "concentratedLoadKn", "windPressureKnPerM2");
        private static readonly AllowedKeys PatternKeys = A(
            "type", "axisOrigin", "axis", "count", "totalAngleDeg", "stepAngleDeg", "direction",
            "spacingMm", "planePoint", "planeNormal", "keepSource");
        private static readonly AllowedKeys HostConstraintKeys = A("hostId", "side", "clearanceMm");
        private static readonly AllowedKeys ConnectionKeys = A(
            "id", "connectionId", "nodeLabel", "connectionType", "placement", "frame", "members", "loads", "detailing");
        private static readonly AllowedKeys ConnectionFrameKeys = A("mainAxis", "secondaryAxis");
        private static readonly AllowedKeys ConnectionMembersKeys = A(
            "mainRef", "secondaryRef", "mainSection", "secondarySection", "mainSteelGrade",
            "secondarySteelGrade", "plateSteelGrade", "intersectionAngleDeg");
        private static readonly AllowedKeys ConnectionLoadsKeys = A(
            "shearKn", "momentKnM", "axialKn", "seismicIntensity", "importanceFactorGamma0", "seismicFactorGammaRE");
        private static readonly AllowedKeys ConnectionDetailingKeys = A(
            "plateThicknessMm", "plateWidthMm", "plateHeightMm", "isExtendedEndPlate", "endPlateTopExtensionMm",
            "endPlateBottomExtensionMm", "hasColumnWebStiffener", "columnStiffenerThicknessMm", "hasEndPlateStiffener",
            "endPlateStiffenerThicknessMm", "boltKind", "boltGrade", "boltDesignation", "boltDiameterMm",
            "boltLengthMm", "washerBoreMm", "nutAcrossFlatsMm", "boltRows", "boltColumns", "boltPitchMm",
            "boltGaugeMm", "edgeDistanceMm", "endDistanceMm", "weldElectrode", "weldQualityGrade",
            "isFlangeFullPenetrationWeld", "webFilletLegMm", "flangeFilletLegMm", "isRectangularTubularJoint",
            "tubularGapMm", "kkOutOfPlaneAngleDeg", "kkLongitudinalGapMm", "kkTransverseGapMm", "castLegCount",
            "castTransitionRadiusMm", "damperPinDiameterMm", "damperPinHoleDiameterMm", "damperEarEndDistMm",
            "uRibCutoutKind", "deckPlateThicknessMm", "uRibCutoutRadiusMm", "xBraceCrossingClearanceMm",
            "xBraceCrossingAngleDeg");
        private static readonly AllowedKeys AssemblyGroupKeys = A("groupName", "memberRefs");
        private static readonly AllowedKeys ProfileExtrusionKeys = A(
            "profile", "profileBulges", "holes", "trimAgainst", "trimTubeOuterEnvelopeAgainst", "sphereFitAgainst",
            "clipPlanes", "transverseBores", "axisX", "axisY", "direction", "lengthMm", "role", "sourceId");
        private static readonly AllowedKeys ProfileRevolutionKeys = A(
            "profile", "circularTube", "curveSegments", "allowAxisTouch", "helixRiseMm", "axis",
            "radialDirection", "radiusMm", "sweepDeg", "role", "sourceId");
        private static readonly AllowedKeys SphericalCapKeys = A(
            "baseDiameterMm", "riseMm", "wallThicknessMm", "axis", "role");
        private static readonly AllowedKeys EllipsoidalHeadKeys = A(
            "outerDiameterMm", "riseMm", "wallThicknessMm", "straightFlangeMm", "axis", "role", "sourceId");
        private static readonly AllowedKeys SphericalJointKeys = A(
            "outerDiameterMm", "wallThicknessMm", "boreDiameterMm", "boreAxis", "role", "sourceId");
        private static readonly AllowedKeys WeldedGratingKeys = A(
            "role", "lengthMm", "widthMm", "bearingDepthMm", "bearingThicknessMm", "bearingPitchMm",
            "crossbarShape", "crossbarDiameterMm", "crossbarDepthMm", "crossbarThicknessMm", "crossbarPitchMm",
            "bandThicknessMm", "noseProjectionMm", "noseThicknessMm", "bearingCount", "crossbarCount");
        private static readonly AllowedKeys CircularTubePathKeys = A(
            "axisX", "axisY", "points", "cornerRadiiMm", "helixRadiusMm", "helixRiseMm", "helixSweepDeg",
            "outerDiameterMm", "wallThicknessMm", "startCapMm", "endCapMm", "role");
        private static readonly AllowedKeys ClippedSteelStockKeys = A(
            "section", "spanMm", "deltaZMm", "sectionRollDeg", "memberMachining", "clipPlanes", "role");
        private static readonly AllowedKeys TankShellKeys = A(
            "diameterMm", "diameterReference", "totalHeightMm", "courseThicknessesMm", "courseHeightsMm", "role", "sourceId");
        private static readonly AllowedKeys TankSpiralStairKeys = A(
            "tankDiameterMm", "totalHeightMm", "startAngleDeg", "clockwise", "slopeDeg", "stairWidthMm",
            "innerClearanceMm", "stepRiseMm", "treadThicknessMm", "stringerHeightMm", "stringerThicknessMm",
            "handrailHeightMm", "railDiameterMm", "postSpacingMm", "bracketSpacingMm", "bracketThicknessMm",
            "bracketDepthMm", "role", "sourceId");
        private static readonly AllowedKeys TankRoofPlatformKeys = A(
            "tankDiameterMm", "elevationMm", "innerRadiusMm", "outerRadiusMm", "startAngleDeg", "sweepAngleDeg",
            "deckThicknessMm", "radialBeamHeightMm", "radialBeamWidthMm", "radialBeamCount", "ringBeamHeightMm",
            "ringBeamWidthMm", "supportHeightMm", "supportSizeMm", "handrailHeightMm", "postSpacingMm",
            "railDiameterMm", "role", "sourceId");
        private static readonly AllowedKeys SaddleSupportKeys = A(
            "vesselOuterDiameterMm", "wrapAngleDeg", "centerHeightMm", "saddleWidthMm", "webThicknessMm",
            "wearPlateThicknessMm", "basePlateLengthMm", "basePlateWidthMm", "basePlateThicknessMm",
            "ribCount", "ribThicknessMm", "anchorBoltDiameterMm", "anchorBoltCount", "anchorBoltSpacingYmm",
            "anchorBoltEdgeDistanceMm", "standardModel", "role", "sourceId");
        private static readonly AllowedKeys PlaneKeys = A("point", "normal");
        private static readonly AllowedKeys BoreKeys = A(
            "center", "axis", "diameterMm", "depthMm", "expectedRemovedVolumeMm3");
        private static readonly AllowedKeys CurveSegmentKeys = A(
            "type", "start", "end", "mid", "center", "semiAxisR", "semiAxisZ",
            "startAngleDeg", "endAngleDeg", "points");

        private static readonly Dictionary<string, string> ExplicitTypeProperty = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "ProfileExtrusion", "profileExtrusion" },
            { "ProfileRevolution", "profileRevolution" },
            { "SphericalCap", "sphericalCap" },
            { "EllipsoidalHead", "ellipsoidalHead" },
            { "SphericalJoint", "sphericalJoint" },
            { "WeldedGratingPanel", "weldedGratingPanel" },
            { "CircularTubePath", "circularTubePath" },
            { "ClippedSteelStock", "clippedSteelStock" },
            { "TankShell", "tankShell" },
            { "TankSpiralStair", "tankSpiralStair" },
            { "TankRoofPlatform", "tankRoofPlatform" },
            { "SaddleSupport", "saddleSupport" }
        };

        /// <summary>校验原始 JSON 键名白名单；成功无诊断返回，否则追加 DSL-SCHEMA-001 / DSL-FIELD-DUP。</summary>
        public static void Validate(string json, List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(json) || diagnostics == null) return;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                using (var reader = JsonReaderWriterFactory.CreateJsonReader(bytes,
                    new XmlDictionaryReaderQuotas { MaxDepth = 64, MaxArrayLength = 1000000, MaxStringContentLength = 20000000, MaxBytesPerRead = 4096, MaxNameTableCharCount = 1000000 }))
                {
                    var xml = new XmlDocument { XmlResolver = null };
                    xml.Load(reader);
                    var root = xml.DocumentElement;
                    if (root == null) return;
                    CheckObject(root, RootKeys, "$", diagnostics, null);
                    CheckObject(Child(root, "validationPolicy"), PolicyKeys, "$.validationPolicy", diagnostics, null);
                    var metadata = Child(root, "metadata");
                    if (metadata != null)
                    {
                        var units = Child(metadata, "units");
                        CheckObject(units, UnitsKeys, "$.metadata.units", diagnostics, null);
                    }
                    foreach (var (el, idx) in ObjectArray(root, "axisGrids"))
                        ValidateAxisGrid(el, $"$.axisGrids[{idx}]", diagnostics);
                    foreach (var (el, idx) in ObjectArray(root, "gridModelings"))
                        ValidateGridModeling(el, $"$.gridModelings[{idx}]", diagnostics);
                    foreach (var (el, idx) in ObjectArray(root, "structures"))
                        ValidateStructure(el, $"$.structures[{idx}]", diagnostics);
                    foreach (var (el, idx) in ObjectArray(root, "connections"))
                        ValidateConnection(el, $"$.connections[{idx}]", diagnostics);
                    foreach (var (el, idx) in ObjectArray(root, "assemblyGroups"))
                        CheckObject(el, AssemblyGroupKeys, $"$.assemblyGroups[{idx}]", diagnostics, null);
                    foreach (var (el, idx) in ObjectArray(root, "customSections"))
                        CheckObject(el, CustomSectionKeys, $"$.customSections[{idx}]", diagnostics, null);
                }
            }
            catch (Exception ex)
            {
                // JSON 语法错误由现有 DSL-PARSE-002 处理，这里只保证键名校验不二次抛出。
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-SCHEMA-001",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "严格字段校验失败：" + ex.Message
                });
            }
        }

        private static void ValidateAxisGrid(XmlElement el, string path, List<DslDiagnostic> diagnostics)
        {
            CheckObject(el, AxisGridKeys, path, diagnostics, null);
            CheckObject(Child(el, "xAxis"), AxisXKeys, path + ".xAxis", diagnostics, null);
            CheckObject(Child(el, "yAxis"), AxisYKeys, path + ".yAxis", diagnostics, null);
        }

        private static void ValidateGridModeling(XmlElement el, string path, List<DslDiagnostic> diagnostics)
        {
            CheckObject(el, GridModelingKeys, path, diagnostics, null);
            CheckObject(Child(el, "options"), GridModelingOptionKeys, path + ".options", diagnostics, null);
        }

        /// <summary>供能力导出器生成 dsl-validation-contract.json：按作用域导出全部严格键白名单。</summary>
        public static Dictionary<string, List<string>> BuildAllowedKeyMap()
        {
            var map = new Dictionary<string, AllowedKeys>(StringComparer.Ordinal)
            {
                { "root", RootKeys },
                { "validationPolicy", PolicyKeys },
                { "metadataUnits", UnitsKeys },
                { "axisGrid", AxisGridKeys },
                { "axisGridXAxis", AxisXKeys },
                { "axisGridYAxis", AxisYKeys },
                { "gridModeling", GridModelingKeys },
                { "gridModelingOptions", GridModelingOptionKeys },
                { "structure", StructureKeys },
                { "placement", PlacementKeys },
                { "geometry", GeometryKeys },
                { "sections", SectionsKeys },
                { "customSection", CustomSectionKeys },
                { "options", OptionKeys },
                { "engineering", EngineeringKeys },
                { "pattern", PatternKeys },
                { "hostConstraint", HostConstraintKeys },
                { "connection", ConnectionKeys },
                { "connectionFrame", ConnectionFrameKeys },
                { "connectionMembers", ConnectionMembersKeys },
                { "connectionLoads", ConnectionLoadsKeys },
                { "connectionDetailing", ConnectionDetailingKeys },
                { "assemblyGroup", AssemblyGroupKeys },
                { "profileExtrusion", ProfileExtrusionKeys },
                { "profileRevolution", ProfileRevolutionKeys },
                { "sphericalCap", SphericalCapKeys },
                { "ellipsoidalHead", EllipsoidalHeadKeys },
                { "sphericalJoint", SphericalJointKeys },
                { "weldedGratingPanel", WeldedGratingKeys },
                { "circularTubePath", CircularTubePathKeys },
                { "clippedSteelStock", ClippedSteelStockKeys },
                { "tankShell", TankShellKeys },
                { "tankSpiralStair", TankSpiralStairKeys },
                { "tankRoofPlatform", TankRoofPlatformKeys },
                { "saddleSupport", SaddleSupportKeys },
                { "clipPlane", PlaneKeys },
                { "transverseBore", BoreKeys },
                { "curveSegment", CurveSegmentKeys }
            };
            var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var pair in map)
            {
                var keys = pair.Value.Keys.ToList();
                keys.Sort(StringComparer.Ordinal);
                result[pair.Key] = keys;
            }
            return result;
        }

        /// <summary>供契约导出：显式几何类型与其专属字段的映射。</summary>
        public static Dictionary<string, string> BuildExplicitTypePropertyMap()
            => new Dictionary<string, string>(ExplicitTypeProperty, StringComparer.Ordinal);

        private static void ValidateStructure(XmlElement el, string path, List<DslDiagnostic> diagnostics)
        {
            string stype = JsonScalar(Child(el, "structureType")) ?? string.Empty;
            var decompose = Child(el, "decomposeToMembers");
            if (decompose != null && string.Equals(JsonScalar(decompose), "true", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-CONTRACT-001",
                    Severity = CheckSeverity.Fail,
                    Path = path + ".decomposeToMembers",
                    Message = "禁止使用 decomposeToMembers=true：几何/工作台入口不执行自动拆分，请改为显式独立构件节点。"
                });
            }
            ExplicitTypeProperty.TryGetValue(stype, out string explicitKey);
            // 统一白名单：允许空 geometry/sections/options/engineering 以保持水合往返无损；
            // 显式几何与原生字段的混用由语义/几何门禁继续严格拦截。
            CheckObject(el, StructureKeys, path, diagnostics, null);
            CheckObject(Child(el, "placement"), PlacementKeys, path + ".placement", diagnostics, null);
            CheckObject(Child(el, "geometry"), GeometryKeys, path + ".geometry", diagnostics, null);
            CheckObject(Child(el, "sections"), SectionsKeys, path + ".sections", diagnostics, null);
            CheckObject(Child(Child(el, "sections"), "customSection"), CustomSectionKeys, path + ".sections.customSection", diagnostics, null);
            CheckObject(Child(el, "options"), OptionKeys, path + ".options", diagnostics, null);
            CheckObject(Child(el, "engineering"), EngineeringKeys, path + ".engineering", diagnostics, null);
            CheckObject(Child(el, "pattern"), PatternKeys, path + ".pattern", diagnostics, null);
            CheckObject(Child(el, "hostConstraint"), HostConstraintKeys, path + ".hostConstraint", diagnostics, null);
            ValidateExplicitBody(el, stype, explicitKey, path, diagnostics);
        }

        private static void ValidateExplicitBody(XmlElement el, string stype, string explicitKey, string path, List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrEmpty(explicitKey)) return;
            var spec = Child(el, explicitKey);
            if (spec == null) return;
            string spath = path + "." + explicitKey;
            if (stype == "ProfileExtrusion")
            {
                CheckObject(spec, ProfileExtrusionKeys, spath, diagnostics, null);
                foreach (var plane in ObjectArray(spec, "clipPlanes"))
                    CheckObject(plane.Item1, PlaneKeys, spath + ".clipPlanes[" + plane.Item2 + "]", diagnostics, null);
                foreach (var bore in ObjectArray(spec, "transverseBores"))
                    CheckObject(bore.Item1, BoreKeys, spath + ".transverseBores[" + bore.Item2 + "]", diagnostics, null);
            }
            else if (stype == "ProfileRevolution")
            {
                CheckObject(spec, ProfileRevolutionKeys, spath, diagnostics, null);
                foreach (var seg in ObjectArray(spec, "curveSegments"))
                    CheckObject(seg.Item1, CurveSegmentKeys, spath + ".curveSegments[" + seg.Item2 + "]", diagnostics, null);
            }
            else if (stype == "SphericalCap") CheckObject(spec, SphericalCapKeys, spath, diagnostics, null);
            else if (stype == "EllipsoidalHead") CheckObject(spec, EllipsoidalHeadKeys, spath, diagnostics, null);
            else if (stype == "SphericalJoint") CheckObject(spec, SphericalJointKeys, spath, diagnostics, null);
            else if (stype == "WeldedGratingPanel") CheckObject(spec, WeldedGratingKeys, spath, diagnostics, null);
            else if (stype == "CircularTubePath") CheckObject(spec, CircularTubePathKeys, spath, diagnostics, null);
            else if (stype == "TankShell") CheckObject(spec, TankShellKeys, spath, diagnostics, null);
            else if (stype == "TankSpiralStair") CheckObject(spec, TankSpiralStairKeys, spath, diagnostics, null);
            else if (stype == "TankRoofPlatform") CheckObject(spec, TankRoofPlatformKeys, spath, diagnostics, null);
            else if (stype == "SaddleSupport") CheckObject(spec, SaddleSupportKeys, spath, diagnostics, null);
            else if (stype == "ClippedSteelStock")
            {
                CheckObject(spec, ClippedSteelStockKeys, spath, diagnostics, null);
                foreach (var plane in ObjectArray(spec, "clipPlanes"))
                    CheckObject(plane.Item1, PlaneKeys, spath + ".clipPlanes[" + plane.Item2 + "]", diagnostics, null);
            }
        }

        private static void ValidateConnection(XmlElement el, string path, List<DslDiagnostic> diagnostics)
        {
            CheckObject(el, ConnectionKeys, path, diagnostics, null);
            CheckObject(Child(el, "placement"), PlacementKeys, path + ".placement", diagnostics, null);
            CheckObject(Child(el, "frame"), ConnectionFrameKeys, path + ".frame", diagnostics, null);
            CheckObject(Child(el, "members"), ConnectionMembersKeys, path + ".members", diagnostics, null);
            CheckObject(Child(el, "loads"), ConnectionLoadsKeys, path + ".loads", diagnostics, null);
            CheckObject(Child(el, "detailing"), ConnectionDetailingKeys, path + ".detailing", diagnostics, null);
        }

        private static IEnumerable<XmlElement> Children(XmlElement e) =>
            e == null ? Enumerable.Empty<XmlElement>() : e.ChildNodes.OfType<XmlElement>();
        private static string Name(XmlElement e) => e.HasAttribute("item") ? e.GetAttribute("item") : e.LocalName;
        private static XmlElement Child(XmlElement e, string key) => Children(e).FirstOrDefault(x => Name(x) == key);

        private static IEnumerable<Tuple<XmlElement, int>> ObjectArray(XmlElement e, string key)
        {
            var array = Child(e, key);
            int index = 0;
            foreach (var item in Children(array))
            {
                yield return Tuple.Create(item, index);
                index++;
            }
        }

        private static string JsonScalar(XmlElement e)
        {
            if (e == null) return null;
            if (e.HasAttribute("item")) return e.GetAttribute("item");
            return e.InnerText;
        }

        private static void CheckObject(XmlElement e, AllowedKeys allowed, string path, List<DslDiagnostic> diagnostics, HashSet<string> overrides)
        {
            if (e == null) return;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in Children(e))
            {
                string name = Name(child);
                if (!seen.Add(name))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-FIELD-DUP",
                        Severity = CheckSeverity.Fail,
                        Path = path + "." + name,
                        Message = $"字段重复：{path}.{name}。"
                    });
                    continue;
                }
                if (overrides != null)
                {
                    if (!overrides.Contains(name))
                        AddUnknown(diagnostics, path + "." + name, $"未知或不兼容字段：{path}.{name}。");
                }
                else if (allowed != null && !allowed.Contains(name))
                {
                    AddUnknown(diagnostics, path + "." + name, $"未知或不兼容字段：{path}.{name}。");
                }
            }
        }

        private static void AddUnknown(List<DslDiagnostic> diagnostics, string path, string message)
        {
            diagnostics.Add(new DslDiagnostic
            {
                Code = "DSL-SCHEMA-001",
                Severity = CheckSeverity.Fail,
                Path = path,
                Message = message + " 请对照 dsl-v1.0.schema.json 修正字段名或移除该字段。"
            });
        }
    }
}
