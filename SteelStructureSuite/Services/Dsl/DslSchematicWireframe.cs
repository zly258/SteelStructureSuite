using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 线框线段语义分类（纯几何层，无 WPF/AutoCAD 依赖）。
    /// </summary>
    public enum WireSegmentKind
    {
        Primary = 0,
        Secondary = 1,
        Plate = 2,
        Brace = 3,
        Connection = 4,
        AxisGrid = 5,
        Grating = 6,
        CutPlane = 7,
        GroupBounds = 8,
        Bolt = 9,
        Reference = 10
    }

    public sealed class WirePoint3
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public WirePoint3()
        {
        }

        public WirePoint3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool IsFinite()
        {
            return !double.IsNaN(X) && !double.IsInfinity(X)
                && !double.IsNaN(Y) && !double.IsInfinity(Y)
                && !double.IsNaN(Z) && !double.IsInfinity(Z);
        }
    }

    public sealed class WireBounds3
    {
        public WirePoint3 Min { get; set; } = new WirePoint3();
        public WirePoint3 Max { get; set; } = new WirePoint3();
        public bool IsValid { get; set; }

        public double SizeX { get { return IsValid ? Math.Max(0.0, Max.X - Min.X) : 0.0; } }
        public double SizeY { get { return IsValid ? Math.Max(0.0, Max.Y - Min.Y) : 0.0; } }
        public double SizeZ { get { return IsValid ? Math.Max(0.0, Max.Z - Min.Z) : 0.0; } }

        public void Expand(WirePoint3 p)
        {
            if (p == null || !p.IsFinite()) return;
            if (!IsValid)
            {
                Min = new WirePoint3(p.X, p.Y, p.Z);
                Max = new WirePoint3(p.X, p.Y, p.Z);
                IsValid = true;
                return;
            }
            if (p.X < Min.X) Min.X = p.X;
            if (p.Y < Min.Y) Min.Y = p.Y;
            if (p.Z < Min.Z) Min.Z = p.Z;
            if (p.X > Max.X) Max.X = p.X;
            if (p.Y > Max.Y) Max.Y = p.Y;
            if (p.Z > Max.Z) Max.Z = p.Z;
        }

        public void ExpandBounds(WireBounds3 other)
        {
            if (other == null || !other.IsValid) return;
            Expand(other.Min);
            Expand(other.Max);
        }
    }

    public sealed class WireSegment
    {
        public WirePoint3 P0 { get; set; } = new WirePoint3();
        public WirePoint3 P1 { get; set; } = new WirePoint3();
        public WireSegmentKind Kind { get; set; } = WireSegmentKind.Primary;
        public string NodeId { get; set; } = string.Empty;
        public int Layer { get; set; } = 2;
        public bool Dashed { get; set; }
        public double Thickness { get; set; } = 1.6;
        public bool IsHidden { get; set; }
        public bool Visible
        {
            get { return !IsHidden; }
            set { IsHidden = !value; }
        }
    }

    public sealed class DimCallout
    {
        public string NodeId { get; set; } = string.Empty;
        public List<string> AffectedNodeIds { get; set; } = new List<string>();
        public string ParameterName { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string ValueText { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Axis { get; set; } = string.Empty;
        public int AffectedCount { get; set; } = 1;
        public WirePoint3 AnchorPoint { get; set; } = new WirePoint3();
        public WirePoint3 AnchorEndPoint { get; set; } = new WirePoint3();
        public WirePoint3 OffsetPoint { get; set; } = new WirePoint3();
        public WirePoint3 OffsetEndPoint { get; set; } = new WirePoint3();
        public bool IsDimensionSpan { get; set; }
        public bool IsHighlighted { get; set; }

        /// <summary>参数允许范围（来自 .parameters.json 的 min/max），用于填写指引。</summary>
        public double? MinValue { get; set; }
        public double? MaxValue { get; set; }
        /// <summary>范围显示文本，如 "1500~4500"。</summary>
        public string RangeText { get; set; } = string.Empty;
        /// <summary>当前填写值是否超出允许范围。</summary>
        public bool IsOutOfRange { get; set; }

        public string BuildDisplayText()
        {
            string valPart = string.IsNullOrWhiteSpace(ValueText) ? string.Empty : ValueText.Trim();
            string unitPart = string.IsNullOrWhiteSpace(Unit) ? string.Empty : Unit.Trim();
            string body = string.IsNullOrWhiteSpace(Label) ? ParameterName : Label.Trim();
            if (!string.IsNullOrEmpty(valPart))
            {
                bool alreadyHasUnit = !string.IsNullOrEmpty(unitPart) && valPart.EndsWith(unitPart, StringComparison.OrdinalIgnoreCase);
                body = string.IsNullOrEmpty(body)
                    ? (alreadyHasUnit ? valPart : (valPart + (string.IsNullOrEmpty(unitPart) ? string.Empty : " " + unitPart)))
                    : (body + " " + valPart + (alreadyHasUnit || string.IsNullOrEmpty(unitPart) ? string.Empty : " " + unitPart));
            }
            if (AffectedCount > 1)
                body = body + " (" + AffectedCount.ToString(CultureInfo.InvariantCulture) + " 处)";
            return body ?? string.Empty;
        }

        /// <summary>填写指引：把参数允许范围显示为 "范围 1500~4500 mm"（无范围时返回空串）。</summary>
        public string BuildRangeDisplayText()
        {
            if (string.IsNullOrWhiteSpace(RangeText)) return string.Empty;
            string unit = string.IsNullOrWhiteSpace(Unit) ? string.Empty : (" " + Unit.Trim());
            return "范围 " + RangeText.Trim() + unit;
        }
    }

    public sealed class AxisTriadHint
    {
        public string Axis { get; set; } = string.Empty;
        public WirePoint3 Direction { get; set; } = new WirePoint3();
        public string Label { get; set; } = string.Empty;
    }

    public sealed class ParameterGeometryBindingInfo
    {
        public string ParameterName { get; set; } = string.Empty;
        public string DisplayLabel { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public double? Min { get; set; }
        public double? Max { get; set; }
        public string DefaultValue { get; set; } = string.Empty;
        public List<string> NodeIds { get; set; } = new List<string>();
        public List<string> Targets { get; set; } = new List<string>();
        public bool AffectsGeometry { get; set; }
    }

    public sealed class WireframeModel
    {
        public string Title { get; set; } = string.Empty;
        public int MemberCount { get; set; }
        public List<WireSegment> Segments { get; set; } = new List<WireSegment>();
        public List<DimCallout> Callouts { get; set; } = new List<DimCallout>();
        public List<AxisTriadHint> Triad { get; set; } = new List<AxisTriadHint>();
        public WireBounds3 Bounds { get; set; } = new WireBounds3();
        public bool IsSingleLine { get; set; }
        public bool HlrApplied { get; set; }
        public double HlrYawRad { get; internal set; } = double.NaN;
        public double HlrPitchRad { get; internal set; } = double.NaN;
        public int HlrComputeCount { get; internal set; }
        internal int HlrSegmentCount { get; set; } = -1;
        internal Dictionary<string, WireBounds3> NodeBounds { get; set; } = new Dictionary<string, WireBounds3>(StringComparer.Ordinal);
        internal Dictionary<string, double> NodeYawRad { get; set; } = new Dictionary<string, double>(StringComparer.Ordinal);
        internal List<DimCallout> DefaultGeometryCallouts { get; set; } = new List<DimCallout>();
        public Dictionary<string, ParameterGeometryBindingInfo> ParameterBindings { get; set; } = new Dictionary<string, ParameterGeometryBindingInfo>(StringComparer.Ordinal);

        public string ToJson()
        {
            return WireframeJsonCodec.Serialize(this);
        }

        public static WireframeModel FromJson(string json)
        {
            return WireframeJsonCodec.Deserialize(json);
        }
    }

    /// <summary>
    /// 纯 C# 参数化示意图线框生成器（零 WPF / AutoCAD 依赖，双目标兼容 net48 与 net8.0-windows）。
    /// </summary>
    public static class DslSchematicWireframe
    {
        private sealed class GridInfo
        {
            public List<double> Xs = new List<double>();
            public List<double> Ys = new List<double>();
            public double Z0;
            public List<string> XLabels = new List<string>();
            public List<string> YLabels = new List<string>();
        }

        private sealed class BuildContext
        {
            public readonly WireframeModel Model;
            public readonly Dictionary<string, WireBounds3> NodeBounds;
            public readonly Dictionary<string, double> NodeYawRad;
            public readonly Dictionary<string, GridInfo> Grids = new Dictionary<string, GridInfo>(StringComparer.OrdinalIgnoreCase);
            public readonly List<DimCallout> GeometryCallouts;
            public string CurrentNodeId = string.Empty;

            public BuildContext()
            {
                Model = new WireframeModel();
                NodeBounds = Model.NodeBounds;
                NodeYawRad = Model.NodeYawRad;
                GeometryCallouts = Model.DefaultGeometryCallouts;
            }

            public BuildContext(WireframeModel existing)
            {
                Model = existing ?? new WireframeModel();
                if (Model.NodeBounds == null) Model.NodeBounds = new Dictionary<string, WireBounds3>(StringComparer.Ordinal);
                if (Model.NodeYawRad == null) Model.NodeYawRad = new Dictionary<string, double>(StringComparer.Ordinal);
                if (Model.DefaultGeometryCallouts == null) Model.DefaultGeometryCallouts = new List<DimCallout>();
                NodeBounds = Model.NodeBounds;
                NodeYawRad = Model.NodeYawRad;
                GeometryCallouts = Model.DefaultGeometryCallouts;
            }

            private bool _hasYaw;
            private double _yawOriginX;
            private double _yawOriginY;
            private double _yawCos = 1.0;
            private double _yawSin = 0.0;

            public void SetYawTransform(double originX, double originY, double yawRad)
            {
                if (double.IsNaN(yawRad) || double.IsInfinity(yawRad) || Math.Abs(yawRad) < 1e-12)
                {
                    ClearYawTransform();
                    return;
                }
                _hasYaw = true;
                _yawOriginX = originX;
                _yawOriginY = originY;
                _yawCos = Math.Cos(yawRad);
                _yawSin = Math.Sin(yawRad);
                if (!string.IsNullOrEmpty(CurrentNodeId))
                    NodeYawRad[CurrentNodeId] = yawRad;
            }

            public void ClearYawTransform()
            {
                _hasYaw = false;
                _yawOriginX = 0.0;
                _yawOriginY = 0.0;
                _yawCos = 1.0;
                _yawSin = 0.0;
            }

            public WirePoint3 TransformPoint(WirePoint3 p)
            {
                if (p == null) return null;
                if (!_hasYaw) return new WirePoint3(p.X, p.Y, p.Z);
                double dx = p.X - _yawOriginX;
                double dy = p.Y - _yawOriginY;
                return new WirePoint3(
                    _yawOriginX + dx * _yawCos - dy * _yawSin,
                    _yawOriginY + dx * _yawSin + dy * _yawCos,
                    p.Z);
            }

            public void AddLine(WirePoint3 a, WirePoint3 b, WireSegmentKind kind, double thickness, bool dashed, int layer)
            {
                if (a == null || b == null || !a.IsFinite() || !b.IsFinite()) return;
                var pa = TransformPoint(a);
                var pb = TransformPoint(b);
                var seg = new WireSegment
                {
                    P0 = pa,
                    P1 = pb,
                    Kind = kind,
                    NodeId = CurrentNodeId ?? string.Empty,
                    Layer = layer,
                    Dashed = dashed,
                    Thickness = thickness
                };
                Model.Segments.Add(seg);
                Model.Bounds.Expand(seg.P0);
                Model.Bounds.Expand(seg.P1);
                if (!string.IsNullOrEmpty(seg.NodeId))
                {
                    WireBounds3 nb;
                    if (!NodeBounds.TryGetValue(seg.NodeId, out nb))
                    {
                        nb = new WireBounds3();
                        NodeBounds[seg.NodeId] = nb;
                    }
                    nb.Expand(seg.P0);
                    nb.Expand(seg.P1);
                }
            }

            public void AddLine(double x0, double y0, double z0, double x1, double y1, double z1,
                WireSegmentKind kind, double thickness, bool dashed, int layer)
            {
                AddLine(new WirePoint3(x0, y0, z0), new WirePoint3(x1, y1, z1), kind, thickness, dashed, layer);
            }

            public void AddBox(double x0, double y0, double z0, double x1, double y1, double z1,
                WireSegmentKind kind, double thickness, bool dashed, int layer)
            {
                var p000 = new WirePoint3(x0, y0, z0);
                var p100 = new WirePoint3(x1, y0, z0);
                var p110 = new WirePoint3(x1, y1, z0);
                var p010 = new WirePoint3(x0, y1, z0);
                var p001 = new WirePoint3(x0, y0, z1);
                var p101 = new WirePoint3(x1, y0, z1);
                var p111 = new WirePoint3(x1, y1, z1);
                var p011 = new WirePoint3(x0, y1, z1);

                AddLine(p000, p100, kind, thickness, dashed, layer);
                AddLine(p100, p110, kind, thickness, dashed, layer);
                AddLine(p110, p010, kind, thickness, dashed, layer);
                AddLine(p010, p000, kind, thickness, dashed, layer);

                AddLine(p001, p101, kind, thickness, dashed, layer);
                AddLine(p101, p111, kind, thickness, dashed, layer);
                AddLine(p111, p011, kind, thickness, dashed, layer);
                AddLine(p011, p001, kind, thickness, dashed, layer);

                AddLine(p000, p001, kind, thickness, dashed, layer);
                AddLine(p100, p101, kind, thickness, dashed, layer);
                AddLine(p110, p111, kind, thickness, dashed, layer);
                AddLine(p010, p011, kind, thickness, dashed, layer);
            }

            public void AddRing(WirePoint3 center, WirePoint3 axis, WirePoint3 u, WirePoint3 v,
                double radius, double axial, double sweepRad, int segCount,
                WireSegmentKind kind, double thickness, bool dashed, int layer)
            {
                if (radius <= 1e-6 || segCount < 3) return;
                WirePoint3 prev = RingPoint(center, axis, u, v, radius, axial, 0.0);
                for (int i = 1; i <= segCount; i++)
                {
                    WirePoint3 cur = RingPoint(center, axis, u, v, radius, axial, sweepRad * i / segCount);
                    AddLine(prev, cur, kind, thickness, dashed, layer);
                    prev = cur;
                }
            }

            public void AddBoltMark(WirePoint3 center, WirePoint3 u, WirePoint3 v, double radius)
            {
                double r = Math.Max(4.0, radius);
                AddLine(
                    new WirePoint3(center.X - u.X * r, center.Y - u.Y * r, center.Z - u.Z * r),
                    new WirePoint3(center.X + u.X * r, center.Y + u.Y * r, center.Z + u.Z * r),
                    WireSegmentKind.Bolt, 1.1, false, 3);
                AddLine(
                    new WirePoint3(center.X - v.X * r, center.Y - v.Y * r, center.Z - v.Z * r),
                    new WirePoint3(center.X + v.X * r, center.Y + v.Y * r, center.Z + v.Z * r),
                    WireSegmentKind.Bolt, 1.1, false, 3);
            }
        }

        /// <summary>
        /// 将内置参数化构件模型 SteelStructureParams 适配为无 AutoCAD 依赖的 DslStructureBuildSpec（完整覆盖同名与枚举字段）。
        /// </summary>
        public static DslStructureBuildSpec ToBuildSpec(SteelStructureParams p)
        {
            if (p == null) return new DslStructureBuildSpec();

            string baseTypeStr = p.BaseType.ToString();

            var spec = new DslStructureBuildSpec
            {
                Tag = string.IsNullOrWhiteSpace(p.Tag) ? "ST-01" : p.Tag,
                StructureType = p.StructureType,
                Origin = new DslWorldPoint
                {
                    X = p.OriginX,
                    Y = p.OriginY,
                    Z = p.OriginZ,
                    RotationRad = p.RotationRad
                },
                Span = p.Span,
                Length = p.Length,
                Height = p.Height,
                SubHeight = p.SubHeight,
                BayCount = p.BayCount,
                ColumnSection = p.ColumnSection ?? string.Empty,
                BeamSection = p.BeamSection ?? string.Empty,
                BraceSection = p.BraceSection ?? string.Empty,
                Material = p.Material ?? "Q355B",
                SectionAlign = p.SectionAlign.ToString(),
                SectionOrientation = p.SectionOrientation.ToString(),
                SectionRollDeg = p.SectionRollDeg,
                MemberMachining = p.MemberMachining ?? string.Empty,
                MemberTaperEndDiameterMm = p.MemberTaperEndDiameterMm,
                PlanAlign = p.PlanAlign.ToString(),
                PlateThicknessMm = p.PlateThickness > 0 ? p.PlateThickness : 12.0,
                BaseType = baseTypeStr,
                StairLayout = p.StairLayout.ToString(),
                SupportRoot = p.SupportRoot.ToString(),
                PipeClamp = p.PipeClamp.ToString(),
                PipeNominalDia = p.PipeNominalDia > 0 ? (double?)p.PipeNominalDia : null,
                PipeCount = p.PipeCount > 0 ? (int?)p.PipeCount : null,
                ZoneBaysXText = p.ZoneBaysXText ?? string.Empty,
                ZoneBaysYText = p.ZoneBaysYText ?? string.Empty,
                RackTierCount = p.RackTierCount,
                RackBaySpacingsText = p.RackBaySpacingsText ?? string.Empty,
                RackBraceMode = p.RackBraceMode.ToString(),
                PipeSpecsText = p.PipeSpecsText ?? string.Empty,
                PipeSpacingsText = p.PipeSpacingsText ?? string.Empty,
                EndPointOffsetZ = p.EndPointOffsetZ,
                StartCutYawDeg = p.StartCutYawDeg,
                StartCutPitchDeg = p.StartCutPitchDeg,
                EndCutYawDeg = p.EndCutYawDeg,
                EndCutPitchDeg = p.EndCutPitchDeg,
                SupportInverted = p.SupportInverted,
                SkipStartPost = p.SkipStartPost,
                StairTurnLeft = p.StairTurnLeft,
                StairWellGap = p.StairWellGap > 0 ? (double?)p.StairWellGap : null,
                SpiralStepCount = p.SpiralStepCount > 0 ? (int?)p.SpiralStepCount : null,
                SpiralTreadMode = p.SpiralTreadMode,
                SpiralTreadDepth = p.SpiralTreadDepth > 0 ? (double?)p.SpiralTreadDepth : null,
                SpiralTreadThickness = p.SpiralTreadThickness > 0 ? (double?)p.SpiralTreadThickness : null,
                SpiralTreadLipHeight = p.SpiralTreadLipHeight > 0 ? (double?)p.SpiralTreadLipHeight : null,
                SpiralAngleLeg = p.SpiralAngleLeg > 0 ? (double?)p.SpiralAngleLeg : null,
                SpiralAngleThickness = p.SpiralAngleThickness > 0 ? (double?)p.SpiralAngleThickness : null,
                PlateShapeMode = p.PlateShapeMode.ToString(),
                PlateOrientation = p.PlateOrientation.ToString(),
                PlateSurfaceType = p.PlateSurfaceType.ToString(),
                PlateContourSerialized = p.PlateContourSerialized,
                PlateBoltEnabled = p.PlateBoltEnabled,
                PlateBoltRows = p.PlateBoltEnabled && p.PlateBoltRows > 0 ? (int?)p.PlateBoltRows : null,
                PlateBoltColumns = p.PlateBoltEnabled && p.PlateBoltColumns > 0 ? (int?)p.PlateBoltColumns : null,
                PlateBoltDiameter = p.PlateBoltEnabled && p.PlateBoltDiameter > 0 ? (double?)p.PlateBoltDiameter : null,
                PlateBoltLength = p.PlateBoltEnabled && p.PlateBoltLength > 0 ? (double?)p.PlateBoltLength : null,
                PlateBoltDesignation = p.PlateBoltEnabled ? p.PlateBoltDesignation : null,
                PlateBoltGrade = p.PlateBoltEnabled ? p.PlateBoltGrade : null,
                PlateBoltEdgeMargin = p.PlateBoltEnabled && p.PlateBoltEdgeMargin > 0 ? (double?)p.PlateBoltEdgeMargin : null,
                PlateBottomWidth = p.PlateBottomWidth > 0 ? (double?)p.PlateBottomWidth : null,
                PlateBottomLength = p.PlateBottomLength > 0 ? (double?)p.PlateBottomLength : null,
                PlateWeirNotchWidth = p.PlateWeirNotchWidth > 0 ? (double?)p.PlateWeirNotchWidth : null,
                PlateWeirNotchDepth = p.PlateWeirNotchDepth > 0 ? (double?)p.PlateWeirNotchDepth : null,
                PlateWeirNotchCount = p.PlateWeirNotchCount > 0 ? (int?)p.PlateWeirNotchCount : null
            };

            if (p.BasePlateThickness > 0) spec.BasePlateThickness = p.BasePlateThickness;
            if (p.BasePlateMargin > 0) spec.BasePlateMargin = p.BasePlateMargin;
            if (p.BaseStiffenerHeight > 0) spec.BaseStiffenerHeight = p.BaseStiffenerHeight;
            if (p.AnchorBoltDia > 0) spec.AnchorBoltDia = p.AnchorBoltDia;
            if (p.AnchorBoltCount > 0) spec.AnchorBoltCount = p.AnchorBoltCount;
            if (p.PedestalWidth > 0) spec.PedestalWidth = p.PedestalWidth;
            if (p.PedestalLength > 0) spec.PedestalLength = p.PedestalLength;
            if (p.PedestalDepth > 0) spec.PedestalDepth = p.PedestalDepth;

            return spec;
        }

        /// <summary>
        /// 将内置参数化构件包装为仅含单个 CreateStructureOp 的 ModelingExecutionPlan，交由统一线框引擎处理。
        /// </summary>
        public static ModelingExecutionPlan ToExecutionPlan(SteelStructureParams p, bool focusOnColumnBase = false)
        {
            var spec = ToBuildSpec(p);
            if (focusOnColumnBase)
            {
                double stubH = Math.Max(450.0, (spec.BaseStiffenerHeight ?? 180.0) * 2.5);
                if (spec.Height <= 0 || spec.Height > stubH)
                    spec.Height = stubH;
                if (string.IsNullOrWhiteSpace(spec.BaseType)
                    || string.Equals(spec.BaseType, "None", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(spec.BaseType, "NoBase", StringComparison.OrdinalIgnoreCase))
                {
                    spec.BaseType = "ExposedPinned";
                }
            }

            var plan = new ModelingExecutionPlan();
            bool isZone = !string.IsNullOrWhiteSpace(spec.ZoneBaysXText)
                || !string.IsNullOrWhiteSpace(spec.ZoneBaysYText)
                || spec.StructureType.ToString().IndexOf("HallAssembly", StringComparison.OrdinalIgnoreCase) >= 0;
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-BUILTIN-01",
                SourceNodeId = string.IsNullOrWhiteSpace(spec.Tag) ? "builtin_01" : spec.Tag,
                StructureType = spec.StructureType,
                IsZoneAssembly = isZone,
                BuildSpec = spec
            });
            return plan;
        }

        /// <summary>
        /// 统一入口（内置参数化构件重载）：支持单线简化与纯 C# HLR 消隐。
        /// </summary>
        public static WireframeModel Build(
            SteelStructureParams p,
            bool singleLine = true,
            bool applyHlr = true,
            bool focusOnColumnBase = false,
            string title = null,
            double hlrYawRad = Math.PI * 0.25,
            double hlrPitchRad = Math.PI * 0.196)
        {
            var plan = ToExecutionPlan(p, focusOnColumnBase);
            string resolvedTitle = !string.IsNullOrWhiteSpace(title)
                ? title
                : (p != null ? p.StructureType.ToString() : "参数化构件");
            var model = Build(plan, null, null, null, resolvedTitle, null);
            if (singleLine)
                model = SimplifyToSingleLine(model);
            if (applyHlr)
                ApplyHlr(model, hlrYawRad, hlrPitchRad);
            return model;
        }

        /// <summary>
        /// 将线框简化为单线工程示意图（杆件折叠为单根中心线、薄板/方盒保留单面外轮廓、去除重复平行边），保持原始三维 Bounds 不变。
        /// </summary>
        public static WireframeModel SimplifyToSingleLine(WireframeModel model)
        {
            if (model == null || model.Segments == null || model.Segments.Count == 0)
                return model;

            var byNode = new Dictionary<string, List<WireSegment>>(StringComparer.Ordinal);
            var nodeOrder = new List<string>();
            for (int i = 0; i < model.Segments.Count; i++)
            {
                var seg = model.Segments[i];
                if (seg == null || seg.P0 == null || seg.P1 == null) continue;
                string nid = seg.NodeId ?? string.Empty;
                List<WireSegment> list;
                if (!byNode.TryGetValue(nid, out list))
                {
                    list = new List<WireSegment>();
                    byNode[nid] = list;
                    nodeOrder.Add(nid);
                }
                list.Add(seg);
            }

            var simplified = new List<WireSegment>(model.Segments.Count);
            for (int ni = 0; ni < nodeOrder.Count; ni++)
            {
                var segs = byNode[nodeOrder[ni]];
                SimplifyNodeSegments(segs, simplified);
            }

            var result = new WireframeModel
            {
                Title = model.Title,
                MemberCount = model.MemberCount,
                Bounds = model.Bounds != null
                    ? new WireBounds3
                    {
                        Min = new WirePoint3(model.Bounds.Min.X, model.Bounds.Min.Y, model.Bounds.Min.Z),
                        Max = new WirePoint3(model.Bounds.Max.X, model.Bounds.Max.Y, model.Bounds.Max.Z),
                        IsValid = model.Bounds.IsValid
                    }
                    : new WireBounds3(),
                IsSingleLine = true,
                HlrApplied = false
            };

            var finalSegs = simplified.Count > 0 ? simplified : model.Segments;
            for (int i = 0; i < finalSegs.Count; i++)
            {
                var s = finalSegs[i];
                if (s == null || s.P0 == null || s.P1 == null) continue;
                result.Segments.Add(new WireSegment
                {
                    P0 = new WirePoint3(s.P0.X, s.P0.Y, s.P0.Z),
                    P1 = new WirePoint3(s.P1.X, s.P1.Y, s.P1.Z),
                    Kind = s.Kind,
                    NodeId = s.NodeId,
                    Layer = s.Layer,
                    Dashed = s.Dashed,
                    IsHidden = false,
                    Thickness = s.Thickness
                });
            }

            if (model.Callouts != null)
            {
                for (int i = 0; i < model.Callouts.Count; i++)
                    result.Callouts.Add(model.Callouts[i]);
            }
            if (model.ParameterBindings != null)
            {
                foreach (var kv in model.ParameterBindings)
                    result.ParameterBindings[kv.Key] = kv.Value;
            }
            if (model.Triad != null)
            {
                for (int i = 0; i < model.Triad.Count; i++)
                    result.Triad.Add(model.Triad[i]);
            }
            if (model.NodeBounds != null)
            {
                foreach (var kv in model.NodeBounds)
                    result.NodeBounds[kv.Key] = kv.Value;
            }
            if (model.NodeYawRad != null)
            {
                foreach (var kv in model.NodeYawRad)
                    result.NodeYawRad[kv.Key] = kv.Value;
            }
            if (model.DefaultGeometryCallouts != null)
            {
                for (int i = 0; i < model.DefaultGeometryCallouts.Count; i++)
                    result.DefaultGeometryCallouts.Add(model.DefaultGeometryCallouts[i]);
            }

            return result;
        }

        private static void SimplifyNodeSegments(List<WireSegment> segs, List<WireSegment> output)
        {
            if (segs == null || segs.Count == 0) return;

            var consumed = new bool[segs.Count];

            // 1) 将带中心线的型钢构件（柱/梁/线性杆件：4 条棱边 + 8 条端框 + 2 条腹板 + 1 条 Reference 中心线）折叠为 1 条单线 Primary
            var centerIndices = new List<int>();
            for (int i = 0; i < segs.Count; i++)
            {
                var s = segs[i];
                if (s.Kind == WireSegmentKind.Reference && SegLength(s) > 1.0)
                    centerIndices.Add(i);
            }

            var promotedCenters = new List<WireSegment>();
            for (int ci = 0; ci < centerIndices.Count; ci++)
            {
                int idx = centerIndices[ci];
                if (consumed[idx]) continue;
                var c = segs[idx];
                double cLen = SegLength(c);
                double cdx = (c.P1.X - c.P0.X) / cLen;
                double cdy = (c.P1.Y - c.P0.Y) / cLen;
                double cdz = (c.P1.Z - c.P0.Z) / cLen;
                double maxOffset = Math.Max(450.0, Math.Min(1200.0, cLen * 0.45));

                var matchedFlanges = new List<int>();
                for (int j = 0; j < segs.Count; j++)
                {
                    if (j == idx || consumed[j]) continue;
                    var o = segs[j];
                    if (o.Kind != WireSegmentKind.Primary && o.Kind != WireSegmentKind.Secondary && o.Kind != WireSegmentKind.Brace)
                        continue;
                    double oLen = SegLength(o);
                    if (oLen < 1.0) continue;
                    if (Math.Abs(oLen - cLen) > Math.Max(40.0, cLen * 0.25)) continue;
                    double odx = (o.P1.X - o.P0.X) / oLen;
                    double ody = (o.P1.Y - o.P0.Y) / oLen;
                    double odz = (o.P1.Z - o.P0.Z) / oLen;
                    double dot = Math.Abs(cdx * odx + cdy * ody + cdz * odz);
                    if (dot < 0.985) continue;

                    double midDist = PointToSegmentDistance(MidPoint(o), c.P0, c.P1);
                    if (midDist <= maxOffset)
                        matchedFlanges.Add(j);
                }

                if (matchedFlanges.Count >= 2)
                {
                    WireSegmentKind promotedKind = segs[matchedFlanges[0]].Kind;
                    consumed[idx] = true;
                    double maxFlangeDist = 0.0;
                    for (int k = 0; k < matchedFlanges.Count; k++)
                    {
                        int fj = matchedFlanges[k];
                        consumed[fj] = true;
                        double d = PointToSegmentDistance(MidPoint(segs[fj]), c.P0, c.P1);
                        if (d > maxFlangeDist) maxFlangeDist = d;
                    }

                    // 同步移除该杆件两端的截面端框与腹板短边
                    double capRadius = Math.Max(30.0, maxFlangeDist * 1.45);
                    for (int j = 0; j < segs.Count; j++)
                    {
                        if (consumed[j]) continue;
                        var o = segs[j];
                        if (o.Kind != WireSegmentKind.Primary && o.Kind != WireSegmentKind.Secondary) continue;
                        double oLen = SegLength(o);
                        if (oLen > capRadius * 2.2) continue;
                        double d0 = Math.Min(PointDist(o.P0, c.P0), PointDist(o.P0, c.P1));
                        double d1 = Math.Min(PointDist(o.P1, c.P0), PointDist(o.P1, c.P1));
                        if (d0 <= capRadius && d1 <= capRadius)
                            consumed[j] = true;
                    }

                    promotedCenters.Add(new WireSegment
                    {
                        P0 = new WirePoint3(c.P0.X, c.P0.Y, c.P0.Z),
                        P1 = new WirePoint3(c.P1.X, c.P1.Y, c.P1.Z),
                        Kind = promotedKind,
                        NodeId = c.NodeId,
                        Layer = promotedKind == WireSegmentKind.Primary ? 3 : 2,
                        Dashed = false,
                        Thickness = promotedKind == WireSegmentKind.Primary ? 1.8 : 1.4
                    });
                }
            }

            // 1b) 将成对平行的双翼缘主构件（如门式刚架斜梁上下翼缘）合并为 1 条单线中轴
            for (int i = 0; i < segs.Count; i++)
            {
                if (consumed[i]) continue;
                var a = segs[i];
                if (a.Kind != WireSegmentKind.Primary) continue;
                double lenA = SegLength(a);
                if (lenA < 500.0) continue;
                double adx = (a.P1.X - a.P0.X) / lenA;
                double ady = (a.P1.Y - a.P0.Y) / lenA;
                double adz = (a.P1.Z - a.P0.Z) / lenA;
                double maxPairDist = Math.Min(500.0, lenA * 0.12);

                int bestJ = -1;
                double bestDist = double.PositiveInfinity;
                for (int j = i + 1; j < segs.Count; j++)
                {
                    if (consumed[j]) continue;
                    var b = segs[j];
                    if (b.Kind != WireSegmentKind.Primary) continue;
                    double lenB = SegLength(b);
                    if (Math.Abs(lenA - lenB) > Math.Max(20.0, lenA * 0.02)) continue;
                    double bdx = (b.P1.X - b.P0.X) / lenB;
                    double bdy = (b.P1.Y - b.P0.Y) / lenB;
                    double bdz = (b.P1.Z - b.P0.Z) / lenB;
                    double dot = adx * bdx + ady * bdy + adz * bdz;
                    if (Math.Abs(dot) < 0.995) continue;
                    WirePoint3 bp0 = dot >= 0 ? b.P0 : b.P1;
                    WirePoint3 bp1 = dot >= 0 ? b.P1 : b.P0;
                    double d0 = PointDist(a.P0, bp0);
                    double d1 = PointDist(a.P1, bp1);
                    if (d0 > 1.0 && d0 <= maxPairDist && d1 > 1.0 && d1 <= maxPairDist && Math.Abs(d0 - d1) <= Math.Max(25.0, d0 * 0.25))
                    {
                        double avg = (d0 + d1) * 0.5;
                        if (avg < bestDist)
                        {
                            bestDist = avg;
                            bestJ = j;
                        }
                    }
                }

                if (bestJ >= 0)
                {
                    var b = segs[bestJ];
                    double lenB = SegLength(b);
                    double dot = adx * ((b.P1.X - b.P0.X) / lenB) + ady * ((b.P1.Y - b.P0.Y) / lenB) + adz * ((b.P1.Z - b.P0.Z) / lenB);
                    WirePoint3 bp0 = dot >= 0 ? b.P0 : b.P1;
                    WirePoint3 bp1 = dot >= 0 ? b.P1 : b.P0;
                    consumed[i] = true;
                    consumed[bestJ] = true;
                    promotedCenters.Add(new WireSegment
                    {
                        P0 = new WirePoint3((a.P0.X + bp0.X) * 0.5, (a.P0.Y + bp0.Y) * 0.5, (a.P0.Z + bp0.Z) * 0.5),
                        P1 = new WirePoint3((a.P1.X + bp1.X) * 0.5, (a.P1.Y + bp1.Y) * 0.5, (a.P1.Z + bp1.Z) * 0.5),
                        Kind = WireSegmentKind.Primary,
                        NodeId = a.NodeId,
                        Layer = Math.Max(a.Layer, b.Layer),
                        Dashed = false,
                        Thickness = Math.Max(a.Thickness, b.Thickness)
                    });
                }
            }

            // 2) 将未消费的 12 边薄板/底板/方盒棱柱简化为单面 4 边外轮廓
            var remaining = new List<WireSegment>();
            for (int i = 0; i < segs.Count; i++)
            {
                if (!consumed[i]) remaining.Add(segs[i]);
            }

            if (remaining.Count >= 12 && remaining.Count <= 20)
            {
                var plateSegs = remaining.Where(x => x.Kind == WireSegmentKind.Plate || x.Kind == WireSegmentKind.Primary).ToList();
                if (plateSegs.Count == 12 && IsAxisAlignedBoxEdges(plateSegs, out double bx0, out double by0, out double bz0, out double bx1, out double by1, out double bz1))
                {
                    double sx = bx1 - bx0, sy = by1 - by0, sz = bz1 - bz0;
                    var nonPlate = remaining.Where(x => x.Kind != WireSegmentKind.Plate && x.Kind != WireSegmentKind.Primary && x.Kind != WireSegmentKind.Reference).ToList();
                    var simplifiedFace = BuildSingleFaceOutline(bx0, by0, bz0, bx1, by1, bz1, sx, sy, sz, plateSegs[0].Kind, plateSegs[0].NodeId, plateSegs[0].Layer);
                    remaining = simplifiedFace;
                    remaining.AddRange(nonPlate);
                }
            }

            // 3) 合并提升的单线中心线与剩余线段，并去重近重合线段
            var merged = new List<WireSegment>(promotedCenters.Count + remaining.Count);
            merged.AddRange(promotedCenters);
            merged.AddRange(remaining);

            var dedup = new List<WireSegment>(merged.Count);
            for (int i = 0; i < merged.Count; i++)
            {
                var s = merged[i];
                if (SegLength(s) <= 1e-3) continue;
                bool dup = false;
                for (int j = 0; j < dedup.Count; j++)
                {
                    if (AreSegmentsEquivalent(s, dedup[j], 1.0))
                    {
                        if (s.Layer > dedup[j].Layer) dedup[j] = s;
                        dup = true;
                        break;
                    }
                }
                if (!dup) dedup.Add(s);
            }

            output.AddRange(dedup);
        }

        private static bool IsAxisAlignedBoxEdges(List<WireSegment> segs, out double minX, out double minY, out double minZ, out double maxX, out double maxY, out double maxZ)
        {
            minX = minY = minZ = double.PositiveInfinity;
            maxX = maxY = maxZ = double.NegativeInfinity;
            for (int i = 0; i < segs.Count; i++)
            {
                var p0 = segs[i].P0;
                var p1 = segs[i].P1;
                int diffAxes = (Math.Abs(p1.X - p0.X) > 1e-3 ? 1 : 0)
                    + (Math.Abs(p1.Y - p0.Y) > 1e-3 ? 1 : 0)
                    + (Math.Abs(p1.Z - p0.Z) > 1e-3 ? 1 : 0);
                if (diffAxes != 1) return false;
                if (p0.X < minX) minX = p0.X; if (p0.X > maxX) maxX = p0.X;
                if (p0.Y < minY) minY = p0.Y; if (p0.Y > maxY) maxY = p0.Y;
                if (p0.Z < minZ) minZ = p0.Z; if (p0.Z > maxZ) maxZ = p0.Z;
                if (p1.X < minX) minX = p1.X; if (p1.X > maxX) maxX = p1.X;
                if (p1.Y < minY) minY = p1.Y; if (p1.Y > maxY) maxY = p1.Y;
                if (p1.Z < minZ) minZ = p1.Z; if (p1.Z > maxZ) maxZ = p1.Z;
            }
            return (maxX - minX) > 1e-3 && (maxY - minY) > 1e-3 && (maxZ - minZ) > 1e-3;
        }

        private static List<WireSegment> BuildSingleFaceOutline(
            double x0, double y0, double z0, double x1, double y1, double z1,
            double sx, double sy, double sz, WireSegmentKind kind, string nodeId, int layer)
        {
            var list = new List<WireSegment>(4);
            Action<WirePoint3, WirePoint3> add = delegate (WirePoint3 a, WirePoint3 b)
            {
                list.Add(new WireSegment { P0 = a, P1 = b, Kind = kind, NodeId = nodeId, Layer = layer, Thickness = 1.4, Dashed = false });
            };
            if (sz <= sx && sz <= sy)
            {
                double zm = (z0 + z1) * 0.5;
                var a = new WirePoint3(x0, y0, zm); var b = new WirePoint3(x1, y0, zm);
                var c = new WirePoint3(x1, y1, zm); var d = new WirePoint3(x0, y1, zm);
                add(a, b); add(b, c); add(c, d); add(d, a);
            }
            else if (sy <= sx && sy <= sz)
            {
                double ym = (y0 + y1) * 0.5;
                var a = new WirePoint3(x0, ym, z0); var b = new WirePoint3(x1, ym, z0);
                var c = new WirePoint3(x1, ym, z1); var d = new WirePoint3(x0, ym, z1);
                add(a, b); add(b, c); add(c, d); add(d, a);
            }
            else
            {
                double xm = (x0 + x1) * 0.5;
                var a = new WirePoint3(xm, y0, z0); var b = new WirePoint3(xm, y1, z0);
                var c = new WirePoint3(xm, y1, z1); var d = new WirePoint3(xm, y0, z1);
                add(a, b); add(b, c); add(c, d); add(d, a);
            }
            return list;
        }

        private sealed class ProjectedOccluder
        {
            public string SourceNodeId;
            public double UMin, UMax, VMin, VMax;
            public double FrontDepth;
        }

        /// <summary>
        /// 纯 C# 确定性简易消隐（HLR）：按当前轴测相机方向计算前景遮挡体，将位于其后方且投影落入其内部的线段标记 IsHidden = true。
        /// 零外部进程、零 WPF/AutoCAD 依赖，同一输入与视角多次调用结果完全一致。
        /// </summary>
        public static WireframeModel ApplyHlr(
            WireframeModel model,
            double yawRad = Math.PI * 0.25,
            double pitchRad = Math.PI * 0.196)
        {
            if (model == null || model.Segments == null || model.Segments.Count == 0 || model.Bounds == null || !model.Bounds.IsValid)
                return model;

            if (model.HlrApplied &&
                model.HlrSegmentCount == model.Segments.Count &&
                !double.IsNaN(model.HlrYawRad) &&
                !double.IsNaN(model.HlrPitchRad) &&
                Math.Abs(model.HlrYawRad - yawRad) <= 1e-9 &&
                Math.Abs(model.HlrPitchRad - pitchRad) <= 1e-9)
            {
                return model;
            }

            double cx = (model.Bounds.Min.X + model.Bounds.Max.X) * 0.5;
            double cy = (model.Bounds.Min.Y + model.Bounds.Max.Y) * 0.5;
            double cz = (model.Bounds.Min.Z + model.Bounds.Max.Z) * 0.5;
            double diag = Math.Max(10.0, Math.Max(model.Bounds.SizeX, Math.Max(model.Bounds.SizeY, model.Bounds.SizeZ)));
            double cyaw = Math.Cos(yawRad), syaw = Math.Sin(yawRad);
            double cp = Math.Cos(pitchRad), sp = Math.Sin(pitchRad);

            int n = model.Segments.Count;
            var u0 = new double[n]; var v0 = new double[n]; var d0 = new double[n];
            var u1 = new double[n]; var v1 = new double[n]; var d1 = new double[n];
            double minDepth = double.PositiveInfinity, maxDepth = double.NegativeInfinity;
            double allUMin = double.PositiveInfinity, allUMax = double.NegativeInfinity;
            double allVMin = double.PositiveInfinity, allVMax = double.NegativeInfinity;

            var nodeIndices = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var nodeKeys = new List<string>();

            for (int i = 0; i < n; i++)
            {
                var s = model.Segments[i];
                if (s == null) continue;
                s.IsHidden = false;
                if (s.P0 == null || s.P1 == null) continue;

                ProjectCamera(s.P0, cx, cy, cz, cyaw, syaw, cp, sp, out u0[i], out v0[i], out d0[i]);
                ProjectCamera(s.P1, cx, cy, cz, cyaw, syaw, cp, sp, out u1[i], out v1[i], out d1[i]);

                double dLo = Math.Min(d0[i], d1[i]), dHi = Math.Max(d0[i], d1[i]);
                if (dLo < minDepth) minDepth = dLo;
                if (dHi > maxDepth) maxDepth = dHi;
                if (u0[i] < allUMin) allUMin = u0[i]; if (u0[i] > allUMax) allUMax = u0[i];
                if (u1[i] < allUMin) allUMin = u1[i]; if (u1[i] > allUMax) allUMax = u1[i];
                if (v0[i] < allVMin) allVMin = v0[i]; if (v0[i] > allVMax) allVMax = v0[i];
                if (v1[i] < allVMin) allVMin = v1[i]; if (v1[i] > allVMax) allVMax = v1[i];

                string nid = s.NodeId ?? string.Empty;
                List<int> idxs;
                if (!nodeIndices.TryGetValue(nid, out idxs))
                {
                    idxs = new List<int>();
                    nodeIndices[nid] = idxs;
                    nodeKeys.Add(nid);
                }
                idxs.Add(i);
            }

            double depthSpan = maxDepth - minDepth;
            if (depthSpan <= 1e-3 || (allUMax - allUMin) <= 1e-3 || (allVMax - allVMin) <= 1e-3)
            {
                model.HlrApplied = true;
                model.HlrYawRad = yawRad;
                model.HlrPitchRad = pitchRad;
                model.HlrSegmentCount = model.Segments.Count;
                model.HlrComputeCount++;
                return model;
            }

            double depthEps = Math.Max(2.0, depthSpan * 0.04);
            var occluders = new List<ProjectedOccluder>();

            // 1) 多节点装配：为每个具有投影面积的前景节点生成近似遮挡盒
            if (nodeKeys.Count >= 2)
            {
                for (int ki = 0; ki < nodeKeys.Count; ki++)
                {
                    string nid = nodeKeys[ki];
                    var idxs = nodeIndices[nid];
                    double nu0 = double.PositiveInfinity, nu1 = double.NegativeInfinity;
                    double nv0 = double.PositiveInfinity, nv1 = double.NegativeInfinity;
                    double ndMax = double.NegativeInfinity;
                    int geomCount = 0;
                    for (int j = 0; j < idxs.Count; j++)
                    {
                        int idx = idxs[j];
                        var kind = model.Segments[idx].Kind;
                        if (kind == WireSegmentKind.AxisGrid || kind == WireSegmentKind.GroupBounds || kind == WireSegmentKind.CutPlane)
                            continue;
                        geomCount++;
                        if (u0[idx] < nu0) nu0 = u0[idx]; if (u0[idx] > nu1) nu1 = u0[idx];
                        if (u1[idx] < nu0) nu0 = u1[idx]; if (u1[idx] > nu1) nu1 = u1[idx];
                        if (v0[idx] < nv0) nv0 = v0[idx]; if (v0[idx] > nv1) nv1 = v0[idx];
                        if (v1[idx] < nv0) nv0 = v1[idx]; if (v1[idx] > nv1) nv1 = v1[idx];
                        double dMid = (d0[idx] + d1[idx]) * 0.5;
                        if (dMid > ndMax) ndMax = dMid;
                    }
                    double uw = nu1 - nu0, vh = nv1 - nv0;
                    if (geomCount >= 2 && uw > diag * 0.02 && vh > diag * 0.02)
                    {
                        double mu = uw * 0.03, mv = vh * 0.03;
                        occluders.Add(new ProjectedOccluder
                        {
                            SourceNodeId = nid,
                            UMin = nu0 + mu,
                            UMax = nu1 - mu,
                            VMin = nv0 + mv,
                            VMax = nv1 - mv,
                            FrontDepth = ndMax
                        });
                    }
                }
            }

            // 2) 单节点或大型三维结构：基于前向 38% 深度切面生成前景遮挡包络（向内缩进 2% 以保留外轮廓实线）
            double frontCutoff = minDepth + depthSpan * 0.62;
            double fu0 = double.PositiveInfinity, fu1 = double.NegativeInfinity;
            double fv0 = double.PositiveInfinity, fv1 = double.NegativeInfinity;
            int frontCount = 0;
            for (int i = 0; i < n; i++)
            {
                var s = model.Segments[i];
                if (s == null || s.Kind == WireSegmentKind.AxisGrid || s.Kind == WireSegmentKind.GroupBounds || s.Kind == WireSegmentKind.CutPlane)
                    continue;
                double dMid = (d0[i] + d1[i]) * 0.5;
                if (dMid >= frontCutoff)
                {
                    frontCount++;
                    if (u0[i] < fu0) fu0 = u0[i]; if (u0[i] > fu1) fu1 = u0[i];
                    if (u1[i] < fu0) fu0 = u1[i]; if (u1[i] > fu1) fu1 = u1[i];
                    if (v0[i] < fv0) fv0 = v0[i]; if (v0[i] > fv1) fv1 = v0[i];
                    if (v1[i] < fv0) fv0 = v1[i]; if (v1[i] > fv1) fv1 = v1[i];
                }
            }
            if (frontCount >= 2 && (fu1 - fu0) > diag * 0.05 && (fv1 - fv0) > diag * 0.05)
            {
                double mu = (fu1 - fu0) * 0.02;
                double mv = (fv1 - fv0) * 0.02;
                occluders.Add(new ProjectedOccluder
                {
                    SourceNodeId = null,
                    UMin = fu0 + mu,
                    UMax = fu1 - mu,
                    VMin = fv0 + mv,
                    VMax = fv1 - mv,
                    FrontDepth = frontCutoff
                });
            }

            // 3) 逐线段判定可见性
            for (int i = 0; i < n; i++)
            {
                var s = model.Segments[i];
                if (s == null || s.P0 == null || s.P1 == null) continue;
                if (s.Kind == WireSegmentKind.AxisGrid || s.Kind == WireSegmentKind.GroupBounds || s.Kind == WireSegmentKind.CutPlane)
                    continue;

                double um = (u0[i] + u1[i]) * 0.5;
                double vm = (v0[i] + v1[i]) * 0.5;
                double dm = (d0[i] + d1[i]) * 0.5;
                double dMaxSeg = Math.Max(d0[i], d1[i]);

                for (int oi = 0; oi < occluders.Count; oi++)
                {
                    var occ = occluders[oi];
                    if (occ.SourceNodeId != null && string.Equals(occ.SourceNodeId, s.NodeId, StringComparison.Ordinal))
                        continue;

                    bool behind = occ.SourceNodeId != null
                        ? (occ.FrontDepth > dm + depthEps)
                        : (occ.FrontDepth > dMaxSeg + depthEps || (occ.FrontDepth > dm + depthEps && dm < minDepth + depthSpan * 0.45));

                    if (!behind) continue;
                    if (um > occ.UMin && um < occ.UMax && vm > occ.VMin && vm < occ.VMax)
                    {
                        s.IsHidden = true;
                        break;
                    }
                }
            }

            model.HlrApplied = true;
            model.HlrYawRad = yawRad;
            model.HlrPitchRad = pitchRad;
            model.HlrSegmentCount = model.Segments.Count;
            model.HlrComputeCount++;
            return model;
        }

        /// <summary>
        /// 重置线框模型的消隐状态（关闭 HLR 或强制重算时使用）。
        /// </summary>
        public static void ResetHlrState(WireframeModel model)
        {
            if (model == null) return;
            if (model.Segments != null)
            {
                for (int i = 0; i < model.Segments.Count; i++)
                {
                    if (model.Segments[i] != null)
                        model.Segments[i].IsHidden = false;
                }
            }
            model.HlrApplied = false;
            model.HlrYawRad = double.NaN;
            model.HlrPitchRad = double.NaN;
            model.HlrSegmentCount = -1;
        }

        /// <summary>
        /// 在已缓存的线框模型上增量刷新选中/悬停参数的引线与尺寸标注，
        /// 不重建任何几何线段，也不重算 HLR 消隐。
        /// </summary>
        public static WireframeModel ApplySelectionOverlay(
            WireframeModel model,
            AssemblyParameterRecipe recipe,
            IReadOnlyDictionary<string, string> parameterValues,
            string selectedParameterName)
        {
            if (model == null) return null;

            if (model.NodeBounds == null)
                model.NodeBounds = new Dictionary<string, WireBounds3>(StringComparer.Ordinal);
            if (model.NodeBounds.Count == 0 && model.Segments != null && model.Segments.Count > 0)
            {
                for (int i = 0; i < model.Segments.Count; i++)
                {
                    var s = model.Segments[i];
                    if (s == null || string.IsNullOrEmpty(s.NodeId)) continue;
                    WireBounds3 nb;
                    if (!model.NodeBounds.TryGetValue(s.NodeId, out nb))
                    {
                        nb = new WireBounds3();
                        model.NodeBounds[s.NodeId] = nb;
                    }
                    if (s.P0 != null) nb.Expand(s.P0);
                    if (s.P1 != null) nb.Expand(s.P1);
                }
            }

            if (model.Callouts == null)
                model.Callouts = new List<DimCallout>();
            else
                model.Callouts.Clear();

            var ctx = new BuildContext(model);
            if (recipe != null && model.ParameterBindings != null && model.ParameterBindings.Count > 0)
            {
                BuildRecipeCallouts(ctx, recipe, parameterValues, selectedParameterName);
            }
            else if (model.DefaultGeometryCallouts != null && model.DefaultGeometryCallouts.Count > 0)
            {
                int maxGeo = Math.Min(6, model.DefaultGeometryCallouts.Count);
                for (int i = 0; i < maxGeo; i++)
                    model.Callouts.Add(model.DefaultGeometryCallouts[i]);
            }

            return model;
        }

        /// <summary>
        /// 后台一次性构建完整线框（Build + 可选单线简化 + 可选 HLR），供异步调度管线直接产出就绪模型。
        /// </summary>
        public static WireframeModel BuildPrepared(
            ModelingExecutionPlan plan,
            AssemblyParameterRecipe recipe = null,
            IReadOnlyDictionary<string, string> parameterValues = null,
            string selectedParameterName = null,
            string title = null,
            Func<AssemblyParameterDefinition, string> labelFormatter = null,
            bool singleLineMode = true,
            bool enableHlr = true,
            double yawRad = Math.PI * 0.25,
            double pitchRad = Math.PI * 0.196)
        {
            if (plan == null) return null;
            var wf = Build(plan, recipe, parameterValues, selectedParameterName, title, labelFormatter);
            if (wf != null && singleLineMode)
                wf = SimplifyToSingleLine(wf);
            if (wf != null && enableHlr)
                ApplyHlr(wf, yawRad, pitchRad);
            return wf;
        }

        private static void ProjectCamera(
            WirePoint3 p, double cx, double cy, double cz,
            double cyaw, double syaw, double cp, double sp,
            out double u, out double v, out double depth)
        {
            double rx = p.X - cx, ry = p.Y - cy, rz = p.Z - cz;
            double x1 = rx * cyaw - ry * syaw;
            double y1 = rx * syaw + ry * cyaw;
            u = x1;
            v = y1 * sp - rz * cp;
            depth = y1 * cp + rz * sp;
        }

        private static double SegLength(WireSegment s)
        {
            if (s == null || s.P0 == null || s.P1 == null) return 0.0;
            return PointDist(s.P0, s.P1);
        }

        private static double PointDist(WirePoint3 a, WirePoint3 b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static WirePoint3 MidPoint(WireSegment s)
        {
            return new WirePoint3((s.P0.X + s.P1.X) * 0.5, (s.P0.Y + s.P1.Y) * 0.5, (s.P0.Z + s.P1.Z) * 0.5);
        }

        private static double PointToSegmentDistance(WirePoint3 p, WirePoint3 a, WirePoint3 b)
        {
            double abx = b.X - a.X, aby = b.Y - a.Y, abz = b.Z - a.Z;
            double len2 = abx * abx + aby * aby + abz * abz;
            if (len2 < 1e-9) return PointDist(p, a);
            double t = ((p.X - a.X) * abx + (p.Y - a.Y) * aby + (p.Z - a.Z) * abz) / len2;
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            var proj = new WirePoint3(a.X + abx * t, a.Y + aby * t, a.Z + abz * t);
            return PointDist(p, proj);
        }

        private static bool AreSegmentsEquivalent(WireSegment a, WireSegment b, double tol)
        {
            bool same = PointDist(a.P0, b.P0) <= tol && PointDist(a.P1, b.P1) <= tol;
            if (same) return true;
            return PointDist(a.P0, b.P1) <= tol && PointDist(a.P1, b.P0) <= tol;
        }

        /// <summary>
        /// 从编译后的执行计划与可选配方构建完整三维线框及参数→几何标注模型。
        /// </summary>
        public static WireframeModel Build(
            ModelingExecutionPlan plan,
            AssemblyParameterRecipe recipe = null,
            IReadOnlyDictionary<string, string> parameterValues = null,
            string selectedParameterName = null,
            string title = null,
            Func<AssemblyParameterDefinition, string> labelFormatter = null)
        {
            var ctx = new BuildContext();
            ctx.Model.Title = title ?? string.Empty;
            ctx.Model.Triad.Add(new AxisTriadHint { Axis = "X", Direction = new WirePoint3(1, 0, 0), Label = "X" });
            ctx.Model.Triad.Add(new AxisTriadHint { Axis = "Y", Direction = new WirePoint3(0, 1, 0), Label = "Y" });
            ctx.Model.Triad.Add(new AxisTriadHint { Axis = "Z", Direction = new WirePoint3(0, 0, 1), Label = "Z" });

            if (recipe != null)
            {
                ctx.Model.ParameterBindings = BuildParameterBindingsMap(recipe, labelFormatter);
            }

            if (plan == null || plan.Operations == null || plan.Operations.Count == 0)
            {
                return ctx.Model;
            }

            var deferredGroups = new List<AssignAssemblyGroupOp>();

            foreach (var op in plan.Operations)
            {
                if (op == null) continue;
                ctx.CurrentNodeId = !string.IsNullOrWhiteSpace(op.SourceNodeId) ? op.SourceNodeId : (op.OpId ?? string.Empty);

                if (op is CreateAxisGridOp gridOp)
                {
                    ctx.Model.MemberCount++;
                    AddAxisGridOp(ctx, gridOp);
                }
                else if (op is GenerateGridMembersOp gmOp)
                {
                    ctx.Model.MemberCount++;
                    AddGenerateGridMembersOp(ctx, gmOp);
                }
                else if (op is CreateStructureOp sop)
                {
                    ctx.Model.MemberCount++;
                    AddStructureOp(ctx, sop);
                }
                else if (op is CreateConnectionOp cnop)
                {
                    ctx.Model.MemberCount++;
                    AddConnectionOp(ctx, cnop);
                }
                else if (op is AssignAssemblyGroupOp grpOp)
                {
                    deferredGroups.Add(grpOp);
                }
                else if (op is CreateProfileExtrusionOp eop)
                {
                    ctx.Model.MemberCount++;
                    AddExtrusionOp(ctx, eop);
                }
                else if (op is CreateProfileRevolutionOp rop)
                {
                    ctx.Model.MemberCount++;
                    AddRevolutionOp(ctx, rop);
                }
                else if (op is CreateEllipsoidalHeadOp hop)
                {
                    ctx.Model.MemberCount++;
                    AddEllipsoidalHeadOp(ctx, hop);
                }
                else if (op is CreateTankShellOp tsop)
                {
                    ctx.Model.MemberCount++;
                    AddTankShellOp(ctx, tsop);
                }
                else if (op is CreateTankSpiralStairOp ssop)
                {
                    ctx.Model.MemberCount++;
                    AddTankSpiralStairOp(ctx, ssop);
                }
                else if (op is CreateTankRoofPlatformOp rpop)
                {
                    ctx.Model.MemberCount++;
                    AddTankRoofPlatformOp(ctx, rpop);
                }
                else if (op is CreateSaddleSupportOp sdop)
                {
                    ctx.Model.MemberCount++;
                    AddSaddleSupportOp(ctx, sdop);
                }
                else if (op is CreateSphericalCapOp cop)
                {
                    ctx.Model.MemberCount++;
                    AddSphericalCapOp(ctx, cop);
                }
                else if (op is CreateSphericalJointOp jop)
                {
                    ctx.Model.MemberCount++;
                    AddSphericalJointOp(ctx, jop);
                }
                else if (op is CreateCircularTubePathOp top)
                {
                    ctx.Model.MemberCount++;
                    AddCircularTubePathOp(ctx, top);
                }
                else if (op is CreateWeldedGratingOp wgop)
                {
                    ctx.Model.MemberCount++;
                    AddWeldedGratingOp(ctx, wgop);
                }
                else if (op is CreateClippedSteelStockOp csop)
                {
                    ctx.Model.MemberCount++;
                    AddClippedSteelStockOp(ctx, csop);
                }
            }

            foreach (var grp in deferredGroups)
            {
                ctx.CurrentNodeId = !string.IsNullOrWhiteSpace(grp.SourceNodeId) ? grp.SourceNodeId : (grp.OpId ?? string.Empty);
                AddAssignAssemblyGroupOp(ctx, grp);
            }

            // 生成参数绑定引线标注或默认几何标注
            if (recipe != null && ctx.Model.ParameterBindings.Count > 0)
            {
                BuildRecipeCallouts(ctx, recipe, parameterValues, selectedParameterName);
            }
            else if (ctx.GeometryCallouts.Count > 0)
            {
                int maxGeo = Math.Min(6, ctx.GeometryCallouts.Count);
                for (int i = 0; i < maxGeo; i++)
                {
                    ctx.Model.Callouts.Add(ctx.GeometryCallouts[i]);
                }
            }

            return ctx.Model;
        }

        /// <summary>
        /// 解析配方中的 bindings（以及容错读取 repeats / holeArrays），建立 参数名 → 受影响 nodeId 集合与 target 集合 映射。
        /// </summary>
        public static Dictionary<string, ParameterGeometryBindingInfo> BuildParameterBindingsMap(
            AssemblyParameterRecipe recipe,
            Func<AssemblyParameterDefinition, string> labelFormatter = null)
        {
            var result = new Dictionary<string, ParameterGeometryBindingInfo>(StringComparer.Ordinal);
            if (recipe == null) return result;

            var nodeSets = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var targetSets = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var nodeOrders = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var targetOrders = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            if (recipe.Parameters != null)
            {
                foreach (var p in recipe.Parameters)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Name)) continue;
                    string key = p.Name.Trim();
                    string label = labelFormatter != null
                        ? labelFormatter(p)
                        : (!string.IsNullOrWhiteSpace(p.Label) ? p.Label.Trim()
                            : (!string.IsNullOrWhiteSpace(p.DisplayName) ? p.DisplayName.Trim() : key));
                    string pType = (p.Type ?? string.Empty).ToLowerInvariant();
                    string unit = !string.IsNullOrWhiteSpace(p.Unit)
                        ? p.Unit.Trim()
                        : (pType == "length" ? "mm" : pType == "angle" ? "°" : string.Empty);

                    result[key] = new ParameterGeometryBindingInfo
                    {
                        ParameterName = key,
                        DisplayLabel = label,
                        Unit = unit,
                        Type = p.Type ?? string.Empty,
                        Min = p.Min,
                        Max = p.Max,
                        DefaultValue = p.DefaultValue ?? string.Empty,
                        AffectsGeometry = false
                    };
                    nodeSets[key] = new HashSet<string>(StringComparer.Ordinal);
                    targetSets[key] = new HashSet<string>(StringComparer.Ordinal);
                    nodeOrders[key] = new List<string>();
                    targetOrders[key] = new List<string>();
                }
            }

            Action<string, string, string> recordRef = delegate (string paramName, string nodeId, string target)
            {
                if (string.IsNullOrWhiteSpace(paramName)) return;
                string key = paramName.Trim();
                ParameterGeometryBindingInfo info;
                if (!result.TryGetValue(key, out info))
                {
                    info = new ParameterGeometryBindingInfo
                    {
                        ParameterName = key,
                        DisplayLabel = key,
                        Unit = string.Empty,
                        AffectsGeometry = false
                    };
                    result[key] = info;
                    nodeSets[key] = new HashSet<string>(StringComparer.Ordinal);
                    targetSets[key] = new HashSet<string>(StringComparer.Ordinal);
                    nodeOrders[key] = new List<string>();
                    targetOrders[key] = new List<string>();
                }

                if (!string.IsNullOrWhiteSpace(nodeId))
                {
                    string nid = nodeId.Trim();
                    if (nodeSets[key].Add(nid))
                        nodeOrders[key].Add(nid);
                }
                if (!string.IsNullOrWhiteSpace(target))
                {
                    string tgt = target.Trim();
                    if (targetSets[key].Add(tgt))
                        targetOrders[key].Add(tgt);
                }
                info.AffectsGeometry = true;
            };

            if (recipe.Bindings != null)
            {
                foreach (var b in recipe.Bindings)
                {
                    if (b == null) continue;
                    string nid = b.NodeId ?? string.Empty;
                    string tgt = b.Target ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(b.Parameter))
                    {
                        recordRef(b.Parameter, nid, tgt);
                    }
                    if (b.Terms != null)
                    {
                        foreach (var t in b.Terms)
                        {
                            if (t != null && !string.IsNullOrWhiteSpace(t.Parameter))
                            {
                                recordRef(t.Parameter, nid, tgt);
                            }
                        }
                    }

                    // 容错支持 op / args 中嵌套的参数引用（通过反射读取，避免跨版本编译依赖）
                    object argsObj = GetPropValue(b, "Args");
                    CollectParamRefsFromObject(argsObj, nid, tgt, recordRef, 0);
                }
            }

            // 容错支持 schema 中的 repeats 与 holeArrays（有则解析，无则跳过）
            object repeatsObj = GetPropValue(recipe, "Repeats");
            CollectOptionalRuleRefs(repeatsObj, "repeat", recordRef);

            object holeArraysObj = GetPropValue(recipe, "HoleArrays");
            CollectOptionalRuleRefs(holeArraysObj, "holeArray", recordRef);

            foreach (var kv in result)
            {
                kv.Value.NodeIds = nodeOrders[kv.Key];
                kv.Value.Targets = targetOrders[kv.Key];
                if (kv.Value.NodeIds.Count > 0 || kv.Value.Targets.Count > 0)
                    kv.Value.AffectsGeometry = true;
            }

            return result;
        }

        private static void CollectOptionalRuleRefs(object listObj, string defaultTarget, Action<string, string, string> recordRef)
        {
            var enumerable = listObj as IEnumerable;
            if (enumerable == null || listObj is string) return;
            foreach (var item in enumerable)
            {
                if (item == null) continue;
                string nid = GetStringProp(item, "NodeId") ?? GetStringProp(item, "TemplateNodeId") ?? GetStringProp(item, "SourceNodeId") ?? string.Empty;
                string tgt = GetStringProp(item, "Target") ?? defaultTarget;
                CollectParamRefsFromObject(item, nid, tgt, recordRef, 0);
            }
        }

        private static void CollectParamRefsFromObject(object obj, string nodeId, string target, Action<string, string, string> recordRef, int depth)
        {
            if (obj == null || depth > 5) return;
            if (obj is string) return;

            var enumerable = obj as IEnumerable;
            if (enumerable != null)
            {
                foreach (var elem in enumerable)
                {
                    CollectParamRefsFromObject(elem, nodeId, target, recordRef, depth + 1);
                }
                return;
            }

            string pName = GetStringProp(obj, "Parameter");
            if (!string.IsNullOrWhiteSpace(pName))
            {
                string localNode = GetStringProp(obj, "NodeId");
                string localTarget = GetStringProp(obj, "Target");
                recordRef(pName, !string.IsNullOrWhiteSpace(localNode) ? localNode : nodeId,
                    !string.IsNullOrWhiteSpace(localTarget) ? localTarget : target);
            }

            string countParam = GetStringProp(obj, "CountParameter");
            if (!string.IsNullOrWhiteSpace(countParam))
                recordRef(countParam, nodeId, target);

            string spacingParam = GetStringProp(obj, "SpacingParameter");
            if (!string.IsNullOrWhiteSpace(spacingParam))
                recordRef(spacingParam, nodeId, target);

            object terms = GetPropValue(obj, "Terms");
            if (terms != null)
                CollectParamRefsFromObject(terms, nodeId, target, recordRef, depth + 1);

            object args = GetPropValue(obj, "Args");
            if (args != null)
                CollectParamRefsFromObject(args, nodeId, target, recordRef, depth + 1);
        }

        private static void BuildRecipeCallouts(
            BuildContext ctx,
            AssemblyParameterRecipe recipe,
            IReadOnlyDictionary<string, string> parameterValues,
            string selectedParameterName)
        {
            if (!ctx.Model.Bounds.IsValid) return;

            double diag = Math.Max(100.0, Math.Max(ctx.Model.Bounds.SizeX, Math.Max(ctx.Model.Bounds.SizeY, ctx.Model.Bounds.SizeZ)));
            double baseOffset = Math.Max(80.0, diag * 0.14);

            bool hasSelected = !string.IsNullOrWhiteSpace(selectedParameterName)
                && ctx.Model.ParameterBindings.ContainsKey(selectedParameterName.Trim());

            var defsByName = new Dictionary<string, AssemblyParameterDefinition>(StringComparer.Ordinal);
            if (recipe.Parameters != null)
            {
                foreach (var p in recipe.Parameters)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Name)) continue;
                    string key = p.Name.Trim();
                    if (!defsByName.ContainsKey(key)) defsByName[key] = p;
                }
            }

            var orderedInfos = new List<ParameterGeometryBindingInfo>();
            if (recipe.Parameters != null)
            {
                foreach (var p in recipe.Parameters)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Name)) continue;
                    ParameterGeometryBindingInfo info;
                    if (ctx.Model.ParameterBindings.TryGetValue(p.Name.Trim(), out info) && info.AffectsGeometry)
                    {
                        orderedInfos.Add(info);
                    }
                }
            }
            foreach (var kv in ctx.Model.ParameterBindings)
            {
                if (kv.Value.AffectsGeometry && !orderedInfos.Any(x => string.Equals(x.ParameterName, kv.Key, StringComparison.Ordinal)))
                {
                    orderedInfos.Add(kv.Value);
                }
            }

            if (hasSelected)
            {
                var selInfo = ctx.Model.ParameterBindings[selectedParameterName.Trim()];
                if (selInfo.AffectsGeometry)
                {
                    string val = ResolveParamValue(parameterValues, recipe, selInfo.ParameterName);
                    var targets = selInfo.Targets.Count > 0 ? selInfo.Targets : new List<string> { "geometry" };
                    for (int ti = 0; ti < targets.Count; ti++)
                    {
                        AssemblyParameterDefinition selDef;
                        defsByName.TryGetValue(selInfo.ParameterName, out selDef);
                        var callout = CreateCalloutForParameterTarget(ctx, selInfo, targets[ti], val, baseOffset * (1.0 + ti * 0.35), true, ti, selDef);
                        if (callout != null) ctx.Model.Callouts.Add(callout);
                    }
                }
                return;
            }

            // 未选中参数时：为每个有绑定的主要几何参数（最多 6 个）生成不重叠的主标注，点击即可定位到属性行
            int slot = 0;
            foreach (var info in orderedInfos)
            {
                if (slot >= 6) break;
                string primaryTarget = PickPrimaryTarget(info.Targets);
                string val = ResolveParamValue(parameterValues, recipe, info.ParameterName);
                AssemblyParameterDefinition defInfo;
                defsByName.TryGetValue(info.ParameterName, out defInfo);
                var callout = CreateCalloutForParameterTarget(ctx, info, primaryTarget, val, baseOffset * (0.9 + (slot % 3) * 0.28), false, slot, defInfo);
                if (callout != null)
                {
                    ctx.Model.Callouts.Add(callout);
                    slot++;
                }
            }
        }

        private static string FormatParameterRange(double? min, double? max)
        {
            if (min.HasValue && max.HasValue)
                return min.Value.ToString("0.###", CultureInfo.InvariantCulture) + "~" + max.Value.ToString("0.###", CultureInfo.InvariantCulture);
            if (min.HasValue)
                return "≥" + min.Value.ToString("0.###", CultureInfo.InvariantCulture);
            if (max.HasValue)
                return "≤" + max.Value.ToString("0.###", CultureInfo.InvariantCulture);
            return string.Empty;
        }

        private static string PickPrimaryTarget(List<string> targets)
        {
            if (targets == null || targets.Count == 0) return "geometry";
            string[] priority = new string[]
            {
                "height", "span", "length", "gratingLengthMm", "gratingWidthMm",
                "profileExtrusion.lengthMm", "profileRevolution.radiusMm",
                "plateThicknessMm", "endPointOffsetZ", "columnSection",
                "originX", "originY", "originZ"
            };
            for (int i = 0; i < priority.Length; i++)
            {
                for (int j = 0; j < targets.Count; j++)
                {
                    if (string.Equals(targets[j], priority[i], StringComparison.OrdinalIgnoreCase))
                        return targets[j];
                }
            }
            return targets[0];
        }

        private static string ResolveParamValue(IReadOnlyDictionary<string, string> values, AssemblyParameterRecipe recipe, string paramName)
        {
            if (values != null && values.TryGetValue(paramName, out string v) && !string.IsNullOrWhiteSpace(v))
                return v.Trim();
            if (recipe?.Parameters != null)
            {
                var def = recipe.Parameters.FirstOrDefault(p => p != null && string.Equals(p.Name, paramName, StringComparison.Ordinal));
                if (def != null && !string.IsNullOrWhiteSpace(def.DefaultValue))
                    return def.DefaultValue.Trim();
            }
            return string.Empty;
        }

        private static DimCallout CreateCalloutForParameterTarget(
            BuildContext ctx,
            ParameterGeometryBindingInfo info,
            string target,
            string valueText,
            double offsetDist,
            bool highlighted,
            int slotIndex,
            AssemblyParameterDefinition def = null)
        {
            var groupBounds = new WireBounds3();
            var matchedNodes = new List<string>();
            foreach (var nid in info.NodeIds)
            {
                if (ctx.NodeBounds.TryGetValue(nid, out var nb) && nb.IsValid)
                {
                    groupBounds.ExpandBounds(nb);
                    matchedNodes.Add(nid);
                }
            }
            if (!groupBounds.IsValid)
            {
                groupBounds.ExpandBounds(ctx.Model.Bounds);
            }
            if (!groupBounds.IsValid) return null;

            double minX = groupBounds.Min.X, maxX = groupBounds.Max.X;
            double minY = groupBounds.Min.Y, maxY = groupBounds.Max.Y;
            double minZ = groupBounds.Min.Z, maxZ = groupBounds.Max.Z;
            double midX = (minX + maxX) * 0.5;
            double midY = (minY + maxY) * 0.5;
            double midZ = (minZ + maxZ) * 0.5;

            var c = new DimCallout
            {
                NodeId = matchedNodes.Count > 0 ? matchedNodes[0] : (info.NodeIds.Count > 0 ? info.NodeIds[0] : string.Empty),
                AffectedNodeIds = new List<string>(info.NodeIds),
                ParameterName = info.ParameterName,
                Target = target ?? string.Empty,
                Label = info.DisplayLabel,
                ValueText = valueText ?? string.Empty,
                Unit = info.Unit ?? string.Empty,
                AffectedCount = Math.Max(1, info.NodeIds.Count),
                IsHighlighted = highlighted,
                MinValue = def != null ? def.Min : info.Min,
                MaxValue = def != null ? def.Max : info.Max,
                RangeText = FormatParameterRange(def != null ? def.Min : info.Min, def != null ? def.Max : info.Max)
            };

            if (c.MinValue.HasValue || c.MaxValue.HasValue)
            {
                double cur;
                if (!string.IsNullOrWhiteSpace(valueText) &&
                    double.TryParse(valueText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out cur))
                {
                    if ((c.MinValue.HasValue && cur < c.MinValue.Value - 1e-9) ||
                        (c.MaxValue.HasValue && cur > c.MaxValue.Value + 1e-9))
                    {
                        c.IsOutOfRange = true;
                    }
                }
            }

            string t = (target ?? string.Empty).ToLowerInvariant();
            double stagger = (slotIndex % 3) * offsetDist * 0.32;

            bool swapPlanAxes = false;
            if (matchedNodes.Count > 0 && (t == "span" || t == "length" || t == "gratinglengthmm" || t == "gratingwidthmm"))
            {
                bool allRotatedQuarterTurn = true;
                for (int mi = 0; mi < matchedNodes.Count; mi++)
                {
                    double nyaw;
                    if (!ctx.NodeYawRad.TryGetValue(matchedNodes[mi], out nyaw) || Math.Abs(Math.Sin(nyaw)) <= Math.Abs(Math.Cos(nyaw)))
                    {
                        allRotatedQuarterTurn = false;
                        break;
                    }
                }
                swapPlanAxes = allRotatedQuarterTurn;
            }

            bool isWorldXSpan = (!swapPlanAxes && (t == "span" || t == "gratinglengthmm"))
                || (swapPlanAxes && (t == "length" || t == "gratingwidthmm"))
                || t == "originx";
            bool isWorldYSpan = (!swapPlanAxes && (t == "length" || t == "gratingwidthmm"))
                || (swapPlanAxes && (t == "span" || t == "gratinglengthmm"))
                || t == "originy";

            if (isWorldXSpan)
            {
                c.Axis = "X";
                if (maxX - minX > 1.0)
                {
                    c.IsDimensionSpan = true;
                    c.AnchorPoint = new WirePoint3(minX, minY, minZ);
                    c.AnchorEndPoint = new WirePoint3(maxX, minY, minZ);
                    c.OffsetPoint = new WirePoint3(minX, minY - offsetDist - stagger, minZ);
                    c.OffsetEndPoint = new WirePoint3(maxX, minY - offsetDist - stagger, minZ);
                }
                else
                {
                    c.IsDimensionSpan = false;
                    c.AnchorPoint = new WirePoint3(midX, minY, midZ);
                    c.OffsetPoint = new WirePoint3(midX - offsetDist * 0.6, minY - offsetDist, midZ);
                }
            }
            else if (isWorldYSpan)
            {
                c.Axis = "Y";
                if (maxY - minY > 1.0)
                {
                    c.IsDimensionSpan = true;
                    c.AnchorPoint = new WirePoint3(maxX, minY, minZ);
                    c.AnchorEndPoint = new WirePoint3(maxX, maxY, minZ);
                    c.OffsetPoint = new WirePoint3(maxX + offsetDist + stagger, minY, minZ);
                    c.OffsetEndPoint = new WirePoint3(maxX + offsetDist + stagger, maxY, minZ);
                }
                else
                {
                    c.IsDimensionSpan = false;
                    c.AnchorPoint = new WirePoint3(maxX, midY, midZ);
                    c.OffsetPoint = new WirePoint3(maxX + offsetDist, midY + offsetDist * 0.4, midZ);
                }
            }
            else if (t == "height" || t == "endpointoffsetz" || t == "originz" || t == "profileextrusion.lengthmm")
            {
                c.Axis = "Z";
                if (maxZ - minZ > 1.0)
                {
                    c.IsDimensionSpan = true;
                    c.AnchorPoint = new WirePoint3(maxX, maxY, minZ);
                    c.AnchorEndPoint = new WirePoint3(maxX, maxY, maxZ);
                    c.OffsetPoint = new WirePoint3(maxX + offsetDist + stagger, maxY + offsetDist * 0.25, minZ);
                    c.OffsetEndPoint = new WirePoint3(maxX + offsetDist + stagger, maxY + offsetDist * 0.25, maxZ);
                }
                else
                {
                    c.IsDimensionSpan = false;
                    c.AnchorPoint = new WirePoint3(maxX, maxY, midZ);
                    c.OffsetPoint = new WirePoint3(maxX + offsetDist, maxY + offsetDist * 0.3, midZ + offsetDist * 0.3);
                }
            }
            else if (t == "platethicknessmm")
            {
                c.Axis = "Z";
                c.IsDimensionSpan = false;
                c.AnchorPoint = new WirePoint3(maxX, minY, maxZ);
                c.OffsetPoint = new WirePoint3(maxX + offsetDist * 0.85, minY - offsetDist * 0.5, maxZ + offsetDist * 0.4);
            }
            else if (t == "profilerevolution.radiusmm")
            {
                c.Axis = "R";
                c.IsDimensionSpan = false;
                c.AnchorPoint = new WirePoint3(maxX, midY, midZ);
                c.OffsetPoint = new WirePoint3(maxX + offsetDist, midY, midZ + offsetDist * 0.35);
            }
            else
            {
                // columnSection 等截面/属性引线标注：指向代表性节点中点
                c.Axis = "S";
                c.IsDimensionSpan = false;
                WireBounds3 rep = groupBounds;
                if (matchedNodes.Count > 0 && ctx.NodeBounds.TryGetValue(matchedNodes[matchedNodes.Count / 2], out var midNodeBounds) && midNodeBounds.IsValid)
                    rep = midNodeBounds;
                double rx = (rep.Min.X + rep.Max.X) * 0.5;
                double ry = (rep.Min.Y + rep.Max.Y) * 0.5;
                double rz = (rep.Min.Z + rep.Max.Z) * 0.5;
                double signX = (slotIndex % 2 == 0) ? -1.0 : 1.0;
                c.AnchorPoint = new WirePoint3(rx, ry, rz);
                c.OffsetPoint = new WirePoint3(
                    (signX < 0 ? ctx.Model.Bounds.Min.X : ctx.Model.Bounds.Max.X) + signX * (offsetDist + stagger),
                    ry,
                    rz + offsetDist * 0.2);
            }

            return c;
        }

        // =========================================================================
        // 1. CreateAxisGridOp — 轴网轴线、轴号圈与总尺寸链
        // =========================================================================
        private static void AddAxisGridOp(BuildContext ctx, CreateAxisGridOp op)
        {
            var gp = op.GridParams;
            var xs = ExtractAxisPositions(gp, true);
            var ys = ExtractAxisPositions(gp, false);
            double ox = 0.0, oy = 0.0, oz = 0.0;
            ExtractOrigin(gp, ref ox, ref oy, ref oz);

            for (int i = 0; i < xs.Count; i++) xs[i] += ox;
            for (int i = 0; i < ys.Count; i++) ys[i] += oy;

            double minX = xs[0], maxX = xs[xs.Count - 1];
            double minY = ys[0], maxY = ys[ys.Count - 1];
            double ext = Math.Max(400.0, Math.Max(maxX - minX, maxY - minY) * 0.08);
            double bubbleR = Math.Max(160.0, ext * 0.35);

            var info = new GridInfo { Xs = xs, Ys = ys, Z0 = oz };
            for (int i = 0; i < xs.Count; i++) info.XLabels.Add((i + 1).ToString(CultureInfo.InvariantCulture));
            for (int j = 0; j < ys.Count; j++) info.YLabels.Add(((char)('A' + (j % 26))).ToString());
            if (!string.IsNullOrWhiteSpace(op.GridId))
                ctx.Grids[op.GridId] = info;

            var axisZ = new WirePoint3(0, 0, 1);
            var uX = new WirePoint3(1, 0, 0);
            var vY = new WirePoint3(0, 1, 0);

            // 沿 Y 向延伸的 X 轴线 + 两端轴号圈
            for (int i = 0; i < xs.Count; i++)
            {
                double x = xs[i];
                ctx.AddLine(x, minY - ext, oz, x, maxY + ext, oz, WireSegmentKind.AxisGrid, 1.1, true, 0);
                ctx.AddRing(new WirePoint3(x, minY - ext - bubbleR, oz), axisZ, uX, vY, bubbleR, 0.0, Math.PI * 2.0, 10, WireSegmentKind.AxisGrid, 1.1, false, 0);
                ctx.AddRing(new WirePoint3(x, maxY + ext + bubbleR, oz), axisZ, uX, vY, bubbleR, 0.0, Math.PI * 2.0, 10, WireSegmentKind.AxisGrid, 1.1, false, 0);
            }

            // 沿 X 向延伸的 Y 轴线 + 两端轴号圈
            for (int j = 0; j < ys.Count; j++)
            {
                double y = ys[j];
                ctx.AddLine(minX - ext, y, oz, maxX + ext, y, oz, WireSegmentKind.AxisGrid, 1.1, true, 0);
                ctx.AddRing(new WirePoint3(minX - ext - bubbleR, y, oz), axisZ, uX, vY, bubbleR, 0.0, Math.PI * 2.0, 10, WireSegmentKind.AxisGrid, 1.1, false, 0);
                ctx.AddRing(new WirePoint3(maxX + ext + bubbleR, y, oz), axisZ, uX, vY, bubbleR, 0.0, Math.PI * 2.0, 10, WireSegmentKind.AxisGrid, 1.1, false, 0);
            }

            // 总尺寸链线
            double chainY = minY - ext * 0.65;
            ctx.AddLine(minX, chainY, oz, maxX, chainY, oz, WireSegmentKind.Reference, 1.0, false, 0);
            for (int i = 0; i < xs.Count; i++)
            {
                ctx.AddLine(xs[i], chainY - bubbleR * 0.35, oz, xs[i], chainY + bubbleR * 0.35, oz, WireSegmentKind.Reference, 1.0, false, 0);
            }

            double chainX = minX - ext * 0.65;
            ctx.AddLine(chainX, minY, oz, chainX, maxY, oz, WireSegmentKind.Reference, 1.0, false, 0);
            for (int j = 0; j < ys.Count; j++)
            {
                ctx.AddLine(chainX - bubbleR * 0.35, ys[j], oz, chainX + bubbleR * 0.35, ys[j], oz, WireSegmentKind.Reference, 1.0, false, 0);
            }

            AddGeometrySpanCallout(ctx, "轴网总长", maxX - minX, "X",
                new WirePoint3(minX, minY, oz), new WirePoint3(maxX, minY, oz),
                new WirePoint3(minX, minY - ext * 1.4, oz), new WirePoint3(maxX, minY - ext * 1.4, oz));
            AddGeometrySpanCallout(ctx, "轴网总宽", maxY - minY, "Y",
                new WirePoint3(maxX, minY, oz), new WirePoint3(maxX, maxY, oz),
                new WirePoint3(maxX + ext * 1.4, minY, oz), new WirePoint3(maxX + ext * 1.4, maxY, oz));
        }

        // =========================================================================
        // 2. GenerateGridMembersOp — 基于轴网画柱列、梁格、平台板与斜撑
        // =========================================================================
        private static void AddGenerateGridMembersOp(BuildContext ctx, GenerateGridMembersOp op)
        {
            GridInfo grid;
            if (string.IsNullOrWhiteSpace(op.GridId) || !ctx.Grids.TryGetValue(op.GridId, out grid))
            {
                grid = new GridInfo
                {
                    Xs = new List<double> { 0.0, 6000.0, 12000.0 },
                    Ys = new List<double> { 0.0, 6000.0 },
                    Z0 = 0.0
                };
            }

            string mkRaw = (op.MemberKind ?? string.Empty).Trim();
            bool drawCols = op.ColumnOptions != null;
            bool drawBeams = op.BeamOptions != null;
            bool drawPlatform = op.PlatformOptions != null;
            bool drawBraces = op.BraceOptions != null;

            if (string.IsNullOrEmpty(mkRaw))
            {
                drawCols = true;
                drawBeams = true;
                drawPlatform = true;
                drawBraces = true;
            }
            else
            {
                string[] mkTokens = mkRaw.Split(new char[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int ti = 0; ti < mkTokens.Length; ti++)
                {
                    string tok = mkTokens[ti].Trim().ToLowerInvariant();
                    if (tok == "all" || tok == "allmembers")
                    {
                        drawCols = true;
                        drawBeams = true;
                        drawPlatform = true;
                        drawBraces = true;
                    }
                    else
                    {
                        if (tok.IndexOf("col", StringComparison.OrdinalIgnoreCase) >= 0) drawCols = true;
                        if (tok.IndexOf("beam", StringComparison.OrdinalIgnoreCase) >= 0 || tok.IndexOf("girder", StringComparison.OrdinalIgnoreCase) >= 0) drawBeams = true;
                        if (tok.IndexOf("plat", StringComparison.OrdinalIgnoreCase) >= 0 || tok.IndexOf("deck", StringComparison.OrdinalIgnoreCase) >= 0 || tok.IndexOf("grating", StringComparison.OrdinalIgnoreCase) >= 0) drawPlatform = true;
                        if (tok.IndexOf("brace", StringComparison.OrdinalIgnoreCase) >= 0) drawBraces = true;
                    }
                }
            }

            if (!drawCols && !drawBeams && !drawPlatform && !drawBraces)
            {
                drawCols = true;
                drawBeams = true;
            }

            double colH = GetPositiveDouble(op.ColumnOptions, new string[] { "Height", "ColumnHeight", "TopElevation", "Length" }, 4500.0);
            double beamZ = GetPositiveDouble(op.BeamOptions, new string[] { "Elevation", "Height", "TopElevation", "Z" }, grid.Z0 + colH);
            if (beamZ <= grid.Z0 + 10.0) beamZ = grid.Z0 + colH;
            double platZ = GetPositiveDouble(op.PlatformOptions, new string[] { "Elevation", "Height", "TopElevation", "Z" }, beamZ);
            if (platZ <= grid.Z0 + 10.0) platZ = beamZ;

            // 柱列（含双翼缘与柱脚底板）
            if (drawCols)
            {
                foreach (double x in grid.Xs)
                {
                    foreach (double y in grid.Ys)
                    {
                        DrawSectionColumn(ctx, x, y, grid.Z0, colH, 200.0, 200.0, 0.0, true, 16.0, 80.0, 0.0, 4, 0.0, 0.0, 0.0);
                    }
                }
            }

            // 梁格（主梁沿 X/Y + 次梁细分）
            if (drawBeams)
            {
                for (int j = 0; j < grid.Ys.Count; j++)
                {
                    for (int i = 0; i < grid.Xs.Count - 1; i++)
                    {
                        DrawSectionBeam(ctx, new WirePoint3(grid.Xs[i], grid.Ys[j], beamZ), new WirePoint3(grid.Xs[i + 1], grid.Ys[j], beamZ), 260.0, 140.0, WireSegmentKind.Primary);
                    }
                }
                for (int i = 0; i < grid.Xs.Count; i++)
                {
                    for (int j = 0; j < grid.Ys.Count - 1; j++)
                    {
                        DrawSectionBeam(ctx, new WirePoint3(grid.Xs[i], grid.Ys[j], beamZ), new WirePoint3(grid.Xs[i], grid.Ys[j + 1], beamZ), 240.0, 120.0, WireSegmentKind.Secondary);
                    }
                }
                // 次梁线位
                for (int i = 0; i < grid.Xs.Count - 1; i++)
                {
                    double xMid = (grid.Xs[i] + grid.Xs[i + 1]) * 0.5;
                    for (int j = 0; j < grid.Ys.Count - 1; j++)
                    {
                        ctx.AddLine(xMid, grid.Ys[j], beamZ, xMid, grid.Ys[j + 1], beamZ, WireSegmentKind.Secondary, 1.2, false, 1);
                    }
                }
            }

            // 平台板（边界 + 格栅铺板）
            if (drawPlatform && grid.Xs.Count >= 2 && grid.Ys.Count >= 2)
            {
                double x0 = grid.Xs[0], x1 = grid.Xs[grid.Xs.Count - 1];
                double y0 = grid.Ys[0], y1 = grid.Ys[grid.Ys.Count - 1];
                DrawGratingPanel(ctx, x0, y0, platZ, x1, y1, platZ + 30.0, 600.0, 600.0);
            }

            // 斜撑（端跨 X 形柱间支撑）
            if (drawBraces && grid.Xs.Count >= 2 && grid.Ys.Count >= 1)
            {
                double zTop = beamZ;
                double yFront = grid.Ys[0];
                ctx.AddLine(grid.Xs[0], yFront, grid.Z0, grid.Xs[1], yFront, zTop, WireSegmentKind.Brace, 1.6, false, 2);
                ctx.AddLine(grid.Xs[1], yFront, grid.Z0, grid.Xs[0], yFront, zTop, WireSegmentKind.Brace, 1.6, false, 2);
                if (grid.Ys.Count >= 2)
                {
                    double yBack = grid.Ys[grid.Ys.Count - 1];
                    int last = grid.Xs.Count - 1;
                    ctx.AddLine(grid.Xs[last - 1], yBack, grid.Z0, grid.Xs[last], yBack, zTop, WireSegmentKind.Brace, 1.6, false, 2);
                    ctx.AddLine(grid.Xs[last], yBack, grid.Z0, grid.Xs[last - 1], yBack, zTop, WireSegmentKind.Brace, 1.6, false, 2);
                }
            }
        }

        // =========================================================================
        // 3. CreateStructureOp / CreateZoneAssemblyOp — 参数化真实线框（零立方体兜底）
        // =========================================================================
        private static double ResolveOriginYawRad(DslWorldPoint origin)
        {
            if (origin == null) return 0.0;
            double rad = origin.RotationRad;
            if (!double.IsNaN(rad) && !double.IsInfinity(rad) && Math.Abs(rad) > 1e-12)
                return rad;
            double? fallbackDeg = GetNullableDouble(origin, new string[] { "RotationDeg", "YawDeg", "AngleDeg" });
            if (fallbackDeg.HasValue && !double.IsNaN(fallbackDeg.Value) && !double.IsInfinity(fallbackDeg.Value))
                return fallbackDeg.Value * Math.PI / 180.0;
            return 0.0;
        }

        private static bool HasExplicitColumnBase(DslStructureBuildSpec s)
        {
            if (s == null) return false;
            if (!string.IsNullOrWhiteSpace(s.BaseType))
            {
                string bt = s.BaseType.Trim();
                if (string.Equals(bt, "None", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(bt, "NoBase", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(bt, "无", StringComparison.Ordinal))
                {
                    return false;
                }
                return true;
            }
            if (s.BasePlateThickness.HasValue && s.BasePlateThickness.Value > 0.0) return true;
            if (s.BasePlateMargin.HasValue && s.BasePlateMargin.Value > 0.0) return true;
            if (s.AnchorBoltCount.HasValue && s.AnchorBoltCount.Value > 0) return true;
            if (s.PedestalWidth.HasValue && s.PedestalWidth.Value > 0.0) return true;
            return false;
        }

        private static void AddStructureOp(BuildContext ctx, CreateStructureOp op)
        {
            var s = op.BuildSpec;
            if (s == null) return;

            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double yawRad = ResolveOriginYawRad(s.Origin);
            ctx.SetYawTransform(ox, oy, yawRad);
            try
            {
                AddStructureOpLocal(ctx, op, s, ox, oy, oz);
            }
            finally
            {
                ctx.ClearYawTransform();
            }
        }

        private static bool IsPortalFrameFamily(ParametricStructureType structureType)
        {
            string lower = structureType.ToString().ToLowerInvariant();
            return ContainsAny(lower, "portal", "rigidframe", "gable", "bent", "warehouse", "factory", "workshop", "canopy", "shed");
        }

        private static void AddStructureOpLocal(BuildContext ctx, CreateStructureOp op, DslStructureBuildSpec s, double ox, double oy, double oz)
        {
            if (op.IsZoneAssembly || !string.IsNullOrWhiteSpace(s.ZoneBaysXText) || !string.IsNullOrWhiteSpace(s.ZoneBaysYText))
            {
                if (IsPortalFrameFamily(s.StructureType))
                {
                    DrawPortalFrame(ctx, s);
                    return;
                }
                DrawZoneAssembly(ctx, s);
                return;
            }

            double span = s.Span > 0 ? s.Span : 0.0;
            double len = s.Length > 0 ? s.Length : 0.0;
            double h = s.Height > 0 ? s.Height : 0.0;
            double subH = s.SubHeight > 0 ? s.SubHeight : 0.0;
            int bays = Math.Max(1, s.BayCount);

            // 1) 已证实的精确枚举匹配
            switch (s.StructureType)
            {
                case ParametricStructureType.SteelColumn:
                    {
                        double colH = h > 0 ? h : 3600.0;
                        double secH, secB;
                        ParseSectionDims(s.ColumnSection, out secH, out secB, 200.0, 200.0);
                        bool hasBase = HasExplicitColumnBase(s);
                        DrawSectionColumn(ctx, ox, oy, oz, colH, secH, secB, s.SectionRollDeg ?? 0.0,
                            hasBase, s.BasePlateThickness ?? 16.0, s.BasePlateMargin ?? 60.0,
                            s.BaseStiffenerHeight ?? 0.0, s.AnchorBoltCount ?? 0,
                            s.PedestalWidth ?? 0.0, s.PedestalLength ?? 0.0, s.PedestalDepth ?? 0.0);
                        return;
                    }
                case ParametricStructureType.LinearSteelMember:
                    {
                        double mLen = span > 0 ? span : (len > 0 ? len : 1500.0);
                        double dz = s.EndPointOffsetZ ?? 0.0;
                        double secH, secB;
                        ParseSectionDims(!string.IsNullOrWhiteSpace(s.BeamSection) && s.BeamSection != "HN300x150x6.5x9" ? s.BeamSection : s.ColumnSection, out secH, out secB, 100.0, 50.0);
                        DrawLinearMember(ctx, ox, oy, oz, mLen, dz, 0.0, s.SectionRollDeg ?? 0.0, secH, secB,
                            s.StartCutYawDeg ?? 0.0, s.StartCutPitchDeg ?? 0.0, s.EndCutYawDeg ?? 0.0, s.EndCutPitchDeg ?? 0.0);
                        return;
                    }
                case ParametricStructureType.ArcSteelMember:
                    DrawArcMember(ctx, ox, oy, oz, span > 0 ? span : 3000.0, h > 0 ? h : 600.0, len > 0 ? len : 150.0);
                    return;
                case ParametricStructureType.SpiralSteelMember:
                    DrawSpiralMember(ctx, ox, oy, oz, span > 0 ? span : 1200.0, h > 0 ? h : 3000.0, s.SpiralStepCount ?? 16);
                    return;
                case ParametricStructureType.SteelPlate:
                    DrawSteelPlate(ctx, s);
                    return;
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.StairAssembly:
                    DrawStair(ctx, s, false);
                    return;
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.SlabSpiralStair:
                    DrawStair(ctx, s, true);
                    return;
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.RoofAccessLadder:
                case ParametricStructureType.GantryAccessLadder500kV:
                    DrawLadder(ctx, s, true);
                    return;
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.TankRoofHandrail:
                    DrawHandrail(ctx, s);
                    return;
            }

            // 2) 全 174+ 枚举族字符串语义分类 + 字段驱动绘制（零立方体兜底）
            string name = s.StructureType.ToString();
            string lower = name.ToLowerInvariant();

            if (ContainsAny(lower, "spiralstair"))
            {
                DrawStair(ctx, s, true);
            }
            else if (ContainsAny(lower, "stair"))
            {
                DrawStair(ctx, s, false);
            }
            else if (ContainsAny(lower, "ladder"))
            {
                bool caged = ContainsAny(lower, "cage", "safety", "roof", "gantry", "guard");
                DrawLadder(ctx, s, caged);
            }
            else if (ContainsAny(lower, "handrail", "guardrail", "railing", "fence", "balustrade"))
            {
                DrawHandrail(ctx, s);
            }
            else if (ContainsAny(lower, "truss", "conveyor", "gallery"))
            {
                DrawTruss(ctx, s, ContainsAny(lower, "roof", "gable", "pitched"));
            }
            else if (IsPortalFrameFamily(s.StructureType))
            {
                DrawPortalFrame(ctx, s);
            }
            else if (ContainsAny(lower, "brace", "bracing", "chevron", "strut"))
            {
                DrawBracingSystem(ctx, s);
            }
            else if (ContainsAny(lower, "platform", "walkway", "catwalk", "mezzanine", "bridge", "deck", "corridor", "crossover"))
            {
                DrawPlatformOrWalkway(ctx, s);
            }
            else if (ContainsAny(lower, "piperack", "trestle", "pipebridge") || s.RackTierCount > 0 || !string.IsNullOrWhiteSpace(s.PipeSpecsText))
            {
                DrawPipeRack(ctx, s);
            }
            else if (ContainsAny(lower, "pipesupport", "support", "bracket", "cantilever", "hanger", "anchor", "guide"))
            {
                DrawPipeSupport(ctx, s, lower);
            }
            else if (ContainsAny(lower, "tower", "mast", "chimney", "derrick", "pylon", "flare", "monopole"))
            {
                DrawTower(ctx, s);
            }
            else if (ContainsAny(lower, "saddle", "skirt", "vessel", "tank", "silo", "hopper", "bunker", "bin", "drum", "legsupport"))
            {
                DrawVesselOrSaddle(ctx, s, lower);
            }
            else if (ContainsAny(lower, "trench", "gutter", "grating", "drain", "cover", "manhole"))
            {
                double gx = span > 0 ? span : 1000.0;
                double gy = len > 0 ? len : 600.0;
                double gt = s.PlateThicknessMm > 0 ? s.PlateThicknessMm : 32.0;
                DrawGratingPanel(ctx, ox, oy, oz, ox + gx, oy + gy, oz + gt, Math.Max(40.0, gx / 12.0), Math.Max(40.0, gy / 8.0));
            }
            else if (ContainsAny(lower, "crane", "runway", "bumper", "stop", "monorail", "hoist", "jib"))
            {
                DrawCraneOrStop(ctx, s, lower);
            }
            else if (ContainsAny(lower, "solar", "photovoltaic", "pv"))
            {
                DrawSolarRack(ctx, s);
            }
            else if (ContainsAny(lower, "rack", "shelf", "storage", "pallet", "shelving"))
            {
                DrawStorageRack(ctx, s);
            }
            else if (ContainsAny(lower, "coldformed", "cfs", "lightgauge", "stud", "wallpanel", "keel", "partition", "purlin"))
            {
                DrawColdFormedSystem(ctx, s);
            }
            else if (ContainsAny(lower, "equipment", "frame", "skid", "module", "cage", "stand", "baseframe"))
            {
                DrawEquipmentFrame(ctx, s);
            }
            else if (ContainsAny(lower, "plate", "gusset", "flange", "weir", "baffle", "fin", "stiffener", "embed"))
            {
                DrawSteelPlate(ctx, s);
            }
            else if (ContainsAny(lower, "column", "post", "stanchion", "pillar", "pedestal"))
            {
                double colH = h > 0 ? h : 3600.0;
                double secH, secB;
                ParseSectionDims(s.ColumnSection, out secH, out secB, 200.0, 200.0);
                DrawSectionColumn(ctx, ox, oy, oz, colH, secH, secB, s.SectionRollDeg ?? 0.0, HasExplicitColumnBase(s) || string.IsNullOrWhiteSpace(s.BaseType),
                    s.BasePlateThickness ?? 16.0, s.BasePlateMargin ?? 60.0,
                    s.BaseStiffenerHeight ?? 120.0, s.AnchorBoltCount ?? 4,
                    s.PedestalWidth ?? 0.0, s.PedestalLength ?? 0.0, s.PedestalDepth ?? 0.0);
            }
            else if (ContainsAny(lower, "beam", "girder", "rafter", "lintel", "joist", "member", "bar", "rod", "tie"))
            {
                double mLen = span > 0 ? span : (len > 0 ? len : 3000.0);
                double secH, secB;
                ParseSectionDims(s.BeamSection, out secH, out secB, 300.0, 150.0);
                DrawLinearMember(ctx, ox, oy, oz, mLen, s.EndPointOffsetZ ?? 0.0, 0.0, s.SectionRollDeg ?? 0.0, secH, secB,
                    s.StartCutYawDeg ?? 0.0, s.StartCutPitchDeg ?? 0.0, s.EndCutYawDeg ?? 0.0, s.EndCutPitchDeg ?? 0.0);
            }
            else
            {
                // 未知类型智能形态族推断（严格禁止 12 边立方体兜底！）
                DrawInferredStructuralFamily(ctx, s);
            }
        }

        private static void DrawInferredStructuralFamily(BuildContext ctx, DslStructureBuildSpec s)
        {
            double span = s.Span > 0 ? s.Span : 3000.0;
            double len = s.Length > 0 ? s.Length : 1500.0;
            double h = s.Height > 0 ? s.Height : 3600.0;

            if (h > Math.Max(span, len) * 1.5)
            {
                DrawTower(ctx, s);
            }
            else if (span > h * 1.8)
            {
                DrawTruss(ctx, s, false);
            }
            else if (h <= Math.Max(span, len) * 0.15 && s.PlateThicknessMm > 0)
            {
                DrawSteelPlate(ctx, s);
            }
            else
            {
                DrawEquipmentFrame(ctx, s);
            }
        }

        private static void DrawSectionColumn(
            BuildContext ctx,
            double ox, double oy, double oz, double height,
            double secH, double secB, double rotDeg,
            bool drawBasePlate, double baseThk, double baseMargin,
            double stiffH, int boltCount,
            double pedW, double pedL, double pedD)
        {
            double h = Math.Max(50.0, height);
            double hx = Math.Max(6.0, secH * 0.5);
            double hy = Math.Max(6.0, secB * 0.5);
            double rad = rotDeg * Math.PI / 180.0;
            double cr = Math.Cos(rad), sr = Math.Sin(rad);

            Func<double, double, double, WirePoint3> pt = delegate (double lx, double ly, double lz)
            {
                return new WirePoint3(ox + lx * cr - ly * sr, oy + lx * sr + ly * cr, oz + lz);
            };

            // 四条纵向翼缘棱边 + 腹板中心线 + 顶底截面框（共 14+ 条线）
            var b0 = pt(-hx, -hy, 0); var b1 = pt(hx, -hy, 0); var b2 = pt(hx, hy, 0); var b3 = pt(-hx, hy, 0);
            var t0 = pt(-hx, -hy, h); var t1 = pt(hx, -hy, h); var t2 = pt(hx, hy, h); var t3 = pt(-hx, hy, h);

            ctx.AddLine(b0, t0, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(b1, t1, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(b2, t2, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(b3, t3, WireSegmentKind.Primary, 1.8, false, 3);

            ctx.AddLine(b0, b1, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(b1, b2, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(b2, b3, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(b3, b0, WireSegmentKind.Primary, 1.4, false, 2);

            ctx.AddLine(t0, t1, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(t1, t2, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(t2, t3, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddLine(t3, t0, WireSegmentKind.Primary, 1.4, false, 2);

            // 腹板中线与中心轴线
            ctx.AddLine(pt(-hx, 0, 0), pt(hx, 0, 0), WireSegmentKind.Secondary, 1.1, false, 2);
            ctx.AddLine(pt(-hx, 0, h), pt(hx, 0, h), WireSegmentKind.Secondary, 1.1, false, 2);
            ctx.AddLine(pt(0, 0, 0), pt(0, 0, h), WireSegmentKind.Reference, 1.0, true, 1);

            if (drawBasePlate)
            {
                double bpX = hx + Math.Max(20.0, baseMargin);
                double bpY = hy + Math.Max(20.0, baseMargin);
                double bpT = Math.Max(6.0, baseThk);
                ctx.AddBox(ox - bpX, oy - bpY, oz - bpT, ox + bpX, oy + bpY, oz, WireSegmentKind.Plate, 1.3, false, 1);

                if (stiffH > 5.0)
                {
                    ctx.AddLine(ox + hx, oy, oz, ox + bpX, oy, oz, WireSegmentKind.Plate, 1.2, false, 2);
                    ctx.AddLine(ox + bpX, oy, oz, ox + hx, oy, oz + stiffH, WireSegmentKind.Plate, 1.2, false, 2);
                    ctx.AddLine(ox - hx, oy, oz, ox - bpX, oy, oz, WireSegmentKind.Plate, 1.2, false, 2);
                    ctx.AddLine(ox - bpX, oy, oz, ox - hx, oy, oz + stiffH, WireSegmentKind.Plate, 1.2, false, 2);
                }

                int bolts = boltCount > 0 ? Math.Min(16, boltCount) : 4;
                var u = new WirePoint3(1, 0, 0);
                var v = new WirePoint3(0, 1, 0);
                double bx = bpX * 0.72, by = bpY * 0.72;
                ctx.AddBoltMark(new WirePoint3(ox - bx, oy - by, oz), u, v, 10.0);
                ctx.AddBoltMark(new WirePoint3(ox + bx, oy - by, oz), u, v, 10.0);
                ctx.AddBoltMark(new WirePoint3(ox + bx, oy + by, oz), u, v, 10.0);
                ctx.AddBoltMark(new WirePoint3(ox - bx, oy + by, oz), u, v, 10.0);
                if (bolts >= 6)
                {
                    ctx.AddBoltMark(new WirePoint3(ox, oy - by, oz), u, v, 10.0);
                    ctx.AddBoltMark(new WirePoint3(ox, oy + by, oz), u, v, 10.0);
                }
            }

            if (pedW > 10.0 && pedL > 10.0 && pedD > 10.0)
            {
                double bpT = drawBasePlate ? Math.Max(6.0, baseThk) : 0.0;
                ctx.AddBox(ox - pedW * 0.5, oy - pedL * 0.5, oz - bpT - pedD, ox + pedW * 0.5, oy + pedL * 0.5, oz - bpT,
                    WireSegmentKind.Reference, 1.1, true, 0);
            }
        }

        private static void DrawSectionBeam(BuildContext ctx, WirePoint3 a, WirePoint3 b, double secH, double secB, WireSegmentKind kind)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-3) return;
            var dir = new WirePoint3(dx / len, dy / len, dz / len);
            WirePoint3 u, v;
            BuildOrthoBasis(dir, out u, out v);

            double hh = Math.Max(12.0, secH * 0.5);
            double hb = Math.Max(8.0, secB * 0.5);
            Func<WirePoint3, double, double, WirePoint3> off = delegate (WirePoint3 p, double cu, double cv)
            {
                return new WirePoint3(p.X + u.X * cu + v.X * cv, p.Y + u.Y * cu + v.Y * cv, p.Z + u.Z * cu + v.Z * cv);
            };

            ctx.AddLine(off(a, -hb, -hh), off(b, -hb, -hh), kind, 1.6, false, 2);
            ctx.AddLine(off(a, hb, -hh), off(b, hb, -hh), kind, 1.6, false, 2);
            ctx.AddLine(off(a, hb, hh), off(b, hb, hh), kind, 1.6, false, 2);
            ctx.AddLine(off(a, -hb, hh), off(b, -hb, hh), kind, 1.6, false, 2);
            ctx.AddLine(off(a, -hb, -hh), off(a, hb, -hh), kind, 1.2, false, 2);
            ctx.AddLine(off(a, -hb, hh), off(a, hb, hh), kind, 1.2, false, 2);
            ctx.AddLine(off(b, -hb, -hh), off(b, hb, -hh), kind, 1.2, false, 2);
            ctx.AddLine(off(b, -hb, hh), off(b, hb, hh), kind, 1.2, false, 2);
            ctx.AddLine(a, b, WireSegmentKind.Reference, 0.9, true, 1);
        }

        private static void DrawLinearMember(
            BuildContext ctx, double ox, double oy, double oz, double length, double deltaZ,
            double rotDeg, double rollDeg, double secH, double secB,
            double startYaw, double startPitch, double endYaw, double endPitch)
        {
            double l = Math.Max(30.0, length);
            double rad = rotDeg * Math.PI / 180.0;
            var p0 = new WirePoint3(ox, oy, oz);
            var p1 = new WirePoint3(ox + l * Math.Cos(rad), oy + l * Math.Sin(rad), oz + deltaZ);

            double dx = p1.X - p0.X, dy = p1.Y - p0.Y, dz = p1.Z - p0.Z;
            double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (dist < 1e-3) return;
            var dir = new WirePoint3(dx / dist, dy / dist, dz / dist);
            WirePoint3 u0, v0;
            BuildOrthoBasis(dir, out u0, out v0);
            double rRad = rollDeg * Math.PI / 180.0;
            double cr = Math.Cos(rRad), sr = Math.Sin(rRad);
            var u = new WirePoint3(u0.X * cr + v0.X * sr, u0.Y * cr + v0.Y * sr, u0.Z * cr + v0.Z * sr);
            var v = new WirePoint3(-u0.X * sr + v0.X * cr, -u0.Y * sr + v0.Y * cr, -u0.Z * sr + v0.Z * cr);

            double hh = Math.Max(6.0, secH * 0.5);
            double hb = Math.Max(4.0, secB * 0.5);
            double sCut = (Math.Abs(startYaw) + Math.Abs(startPitch)) > 0.5 ? Math.Min(dist * 0.15, hh * Math.Tan(Math.Min(60.0, Math.Abs(startYaw) + Math.Abs(startPitch)) * Math.PI / 180.0)) : 0.0;
            double eCut = (Math.Abs(endYaw) + Math.Abs(endPitch)) > 0.5 ? Math.Min(dist * 0.15, hh * Math.Tan(Math.Min(60.0, Math.Abs(endYaw) + Math.Abs(endPitch)) * Math.PI / 180.0)) : 0.0;

            Func<WirePoint3, double, double, double, WirePoint3> pt = delegate (WirePoint3 basePt, double axial, double cu, double cv)
            {
                return new WirePoint3(
                    basePt.X + dir.X * axial + u.X * cu + v.X * cv,
                    basePt.Y + dir.Y * axial + u.Y * cu + v.Y * cv,
                    basePt.Z + dir.Z * axial + u.Z * cu + v.Z * cv);
            };

            var a0 = pt(p0, 0, -hb, -hh); var a1 = pt(p0, 0, hb, -hh);
            var a2 = pt(p0, sCut, hb, hh); var a3 = pt(p0, sCut, -hb, hh);
            var b0 = pt(p1, 0, -hb, -hh); var b1 = pt(p1, 0, hb, -hh);
            var b2 = pt(p1, -eCut, hb, hh); var b3 = pt(p1, -eCut, -hb, hh);

            // 4 条纵向边 + 两端截面框 + 腹板线 + 中心轴线（15 条线）
            ctx.AddLine(a0, b0, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(a1, b1, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(a2, b2, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(a3, b3, WireSegmentKind.Primary, 1.8, false, 3);

            ctx.AddLine(a0, a1, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(a1, a2, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(a2, a3, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(a3, a0, WireSegmentKind.Primary, 1.3, false, 2);

            ctx.AddLine(b0, b1, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(b1, b2, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(b2, b3, WireSegmentKind.Primary, 1.3, false, 2);
            ctx.AddLine(b3, b0, WireSegmentKind.Primary, 1.3, false, 2);

            ctx.AddLine(pt(p0, sCut * 0.5, 0, -hh), pt(p0, sCut * 0.5, 0, hh), WireSegmentKind.Secondary, 1.1, false, 2);
            ctx.AddLine(pt(p1, -eCut * 0.5, 0, -hh), pt(p1, -eCut * 0.5, 0, hh), WireSegmentKind.Secondary, 1.1, false, 2);
            ctx.AddLine(p0, p1, WireSegmentKind.Reference, 1.0, true, 1);

            if (sCut > 1.0)
                ctx.AddLine(a0, a2, WireSegmentKind.CutPlane, 1.3, true, 3);
            if (eCut > 1.0)
                ctx.AddLine(b0, b2, WireSegmentKind.CutPlane, 1.3, true, 3);
        }

        private static void DrawArcMember(BuildContext ctx, double ox, double oy, double oz, double span, double rise, double width)
        {
            int segs = 16;
            double hw = Math.Max(20.0, width * 0.5);
            double ribH = Math.Max(40.0, rise * 0.14);
            WirePoint3 prevTop = null, prevBot = null;
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                double x = ox + span * t;
                double arch = 4.0 * rise * t * (1.0 - t);
                var pTop = new WirePoint3(x, oy, oz + arch);
                var pBot = new WirePoint3(x, oy + hw, oz + Math.Max(0.0, arch - ribH));
                if (prevTop != null)
                {
                    ctx.AddLine(prevTop, pTop, WireSegmentKind.Primary, 2.0, false, 3);
                    ctx.AddLine(prevBot, pBot, WireSegmentKind.Secondary, 1.5, false, 2);
                }
                if (i % 2 == 0)
                    ctx.AddLine(pTop, pBot, WireSegmentKind.Brace, 1.1, false, 2);
                prevTop = pTop;
                prevBot = pBot;
            }
        }

        private static void DrawSpiralMember(BuildContext ctx, double ox, double oy, double oz, double diameter, double height, int turnsSteps)
        {
            double rOut = Math.Max(150.0, diameter * 0.5);
            double rIn = Math.Max(40.0, rOut * 0.72);
            int segs = Math.Max(16, Math.Min(48, turnsSteps * 2));
            WirePoint3 prevO = null, prevI = null;
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                double ang = Math.PI * 2.0 * t;
                var pO = new WirePoint3(ox + rOut * Math.Cos(ang), oy + rOut * Math.Sin(ang), oz + height * t);
                var pI = new WirePoint3(ox + rIn * Math.Cos(ang), oy + rIn * Math.Sin(ang), oz + height * t);
                if (prevO != null)
                {
                    ctx.AddLine(prevO, pO, WireSegmentKind.Primary, 1.8, false, 3);
                    ctx.AddLine(prevI, pI, WireSegmentKind.Secondary, 1.4, false, 2);
                }
                if (i % 2 == 0)
                    ctx.AddLine(pI, pO, WireSegmentKind.Brace, 1.1, false, 2);
                prevO = pO;
                prevI = pI;
            }
        }

        private static void DrawSteelPlate(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double px = Math.Max(20.0, s.Span > 0 ? s.Span : 200.0);
            double py = Math.Max(20.0, s.Length > 0 ? s.Length : 200.0);
            double ph = Math.Max(20.0, s.Height > 0 ? s.Height : py);
            double pt = Math.Max(4.0, s.PlateThicknessMm > 0 ? s.PlateThicknessMm : 12.0);
            string orient = (s.PlateOrientation ?? "Horizontal").ToLowerInvariant();
            string shape = (s.PlateShapeMode ?? "Rectangle").ToLowerInvariant();

            // 1) 序列化轮廓（支持 | 孔洞分隔、XZ: 竖向平面前缀、A: 圆弧采样及 PathExtruded 开放路径）
            bool isXzContour;
            var contour = ParseContourPoints(s.PlateContourSerialized, out isXzContour);
            bool isPathExtruded = shape.IndexOf("path", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isPathExtruded && contour.Count >= 2)
            {
                double halfT = pt * 0.5;
                int segCount = contour.Count - 1;
                int ribStride = Math.Max(1, segCount / 12);
                for (int i = 0; i < segCount; i++)
                {
                    var a = contour[i];
                    var b = contour[i + 1];
                    double du = b[0] - a[0];
                    double dv = b[1] - a[1];
                    double segLen = Math.Sqrt(du * du + dv * dv);
                    double nu = segLen > 1e-6 ? (-dv / segLen) * halfT : 0.0;
                    double nv = segLen > 1e-6 ? (du / segLen) * halfT : 0.0;

                    WirePoint3 aL0, aR0, aL1, aR1, bL0, bR0, bL1, bR1;
                    if (isXzContour)
                    {
                        double y0 = oy - ph * 0.5;
                        double y1 = oy + ph * 0.5;
                        aL0 = new WirePoint3(ox + a[0] - nu, y0, oz + a[1] - nv);
                        aR0 = new WirePoint3(ox + a[0] + nu, y0, oz + a[1] + nv);
                        aL1 = new WirePoint3(ox + a[0] - nu, y1, oz + a[1] - nv);
                        aR1 = new WirePoint3(ox + a[0] + nu, y1, oz + a[1] + nv);
                        bL0 = new WirePoint3(ox + b[0] - nu, y0, oz + b[1] - nv);
                        bR0 = new WirePoint3(ox + b[0] + nu, y0, oz + b[1] + nv);
                        bL1 = new WirePoint3(ox + b[0] - nu, y1, oz + b[1] - nv);
                        bR1 = new WirePoint3(ox + b[0] + nu, y1, oz + b[1] + nv);
                    }
                    else
                    {
                        double z0 = oz;
                        double z1 = oz + ph;
                        aL0 = new WirePoint3(ox + a[0] - nu, oy + a[1] - nv, z0);
                        aR0 = new WirePoint3(ox + a[0] + nu, oy + a[1] + nv, z0);
                        aL1 = new WirePoint3(ox + a[0] - nu, oy + a[1] - nv, z1);
                        aR1 = new WirePoint3(ox + a[0] + nu, oy + a[1] + nv, z1);
                        bL0 = new WirePoint3(ox + b[0] - nu, oy + b[1] - nv, z0);
                        bR0 = new WirePoint3(ox + b[0] + nu, oy + b[1] + nv, z0);
                        bL1 = new WirePoint3(ox + b[0] - nu, oy + b[1] - nv, z1);
                        bR1 = new WirePoint3(ox + b[0] + nu, oy + b[1] + nv, z1);
                    }

                    ctx.AddLine(aL0, bL0, WireSegmentKind.Plate, 1.4, false, 2);
                    ctx.AddLine(aR0, bR0, WireSegmentKind.Plate, 1.4, false, 2);
                    ctx.AddLine(aL1, bL1, WireSegmentKind.Plate, 1.4, false, 2);
                    ctx.AddLine(aR1, bR1, WireSegmentKind.Plate, 1.4, false, 2);

                    if (i == 0)
                    {
                        ctx.AddLine(aL0, aR0, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(aL1, aR1, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(aL0, aL1, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(aR0, aR1, WireSegmentKind.Plate, 1.2, false, 2);
                    }
                    else if (i % ribStride == 0)
                    {
                        ctx.AddLine(aL0, aL1, WireSegmentKind.Plate, 1.0, false, 1);
                        ctx.AddLine(aR0, aR1, WireSegmentKind.Plate, 1.0, false, 1);
                    }
                    if (i == segCount - 1)
                    {
                        ctx.AddLine(bL0, bR0, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(bL1, bR1, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(bL0, bL1, WireSegmentKind.Plate, 1.2, false, 2);
                        ctx.AddLine(bR0, bR1, WireSegmentKind.Plate, 1.2, false, 2);
                    }
                }
                return;
            }
            if (contour.Count >= 3)
            {
                int n = contour.Count;
                bool useVertPlane = isXzContour || orient.IndexOf("vert", StringComparison.OrdinalIgnoreCase) >= 0;
                double halfT = pt * 0.5;
                for (int i = 0; i < n; i++)
                {
                    var a = contour[i];
                    var b = contour[(i + 1) % n];
                    WirePoint3 a0, b0, a1, b1;
                    if (useVertPlane)
                    {
                        a0 = new WirePoint3(ox + a[0], oy - halfT, oz + a[1]);
                        b0 = new WirePoint3(ox + b[0], oy - halfT, oz + b[1]);
                        a1 = new WirePoint3(ox + a[0], oy + halfT, oz + a[1]);
                        b1 = new WirePoint3(ox + b[0], oy + halfT, oz + b[1]);
                    }
                    else
                    {
                        a0 = new WirePoint3(ox + a[0], oy + a[1], oz);
                        b0 = new WirePoint3(ox + b[0], oy + b[1], oz);
                        a1 = new WirePoint3(ox + a[0], oy + a[1], oz + pt);
                        b1 = new WirePoint3(ox + b[0], oy + b[1], oz + pt);
                    }
                    ctx.AddLine(a0, b0, WireSegmentKind.Plate, 1.5, false, 2);
                    ctx.AddLine(a1, b1, WireSegmentKind.Plate, 1.5, false, 2);
                    ctx.AddLine(a0, a1, WireSegmentKind.Plate, 1.1, false, 1);
                }
                return;
            }

            // 2) 圆形钢板
            if (shape.IndexOf("circ", StringComparison.OrdinalIgnoreCase) >= 0 || shape.IndexOf("round", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double r = Math.Max(px, py) * 0.5;
                var axis = orient.IndexOf("vert", StringComparison.OrdinalIgnoreCase) >= 0 ? new WirePoint3(0, 1, 0) : new WirePoint3(0, 0, 1);
                WirePoint3 u, v;
                BuildOrthoBasis(axis, out u, out v);
                var c0 = new WirePoint3(ox, oy, oz);
                ctx.AddRing(c0, axis, u, v, r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Plate, 1.5, false, 2);
                ctx.AddRing(c0, axis, u, v, r, pt, Math.PI * 2.0, 20, WireSegmentKind.Plate, 1.5, false, 2);
                for (int k = 0; k < 6; k++)
                {
                    double ang = Math.PI * 2.0 * k / 6.0;
                    ctx.AddLine(RingPoint(c0, axis, u, v, r, 0.0, ang), RingPoint(c0, axis, u, v, r, pt, ang), WireSegmentKind.Plate, 1.1, false, 1);
                }
                return;
            }

            // 3) 梯形或矩形钢板（支持竖向/水平、加劲/对角线、螺栓阵列、堰口缺口）
            if (orient.IndexOf("vert", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double bw = s.PlateBottomWidth.HasValue && s.PlateBottomWidth.Value > 0 ? s.PlateBottomWidth.Value : px;
                double x0b = ox, x1b = ox + bw;
                double x0t = ox + (bw - px) * 0.5, x1t = x0t + px;
                var f0 = new WirePoint3(x0b, oy, oz); var f1 = new WirePoint3(x1b, oy, oz);
                var f2 = new WirePoint3(x1t, oy, oz + ph); var f3 = new WirePoint3(x0t, oy, oz + ph);
                var r0 = new WirePoint3(x0b, oy + pt, oz); var r1 = new WirePoint3(x1b, oy + pt, oz);
                var r2 = new WirePoint3(x1t, oy + pt, oz + ph); var r3 = new WirePoint3(x0t, oy + pt, oz + ph);

                ctx.AddLine(f0, f1, WireSegmentKind.Plate, 1.5, false, 2);
                ctx.AddLine(f1, f2, WireSegmentKind.Plate, 1.5, false, 2);
                ctx.AddLine(f2, f3, WireSegmentKind.Plate, 1.5, false, 2);
                ctx.AddLine(f3, f0, WireSegmentKind.Plate, 1.5, false, 2);
                ctx.AddLine(r0, r1, WireSegmentKind.Plate, 1.4, false, 1);
                ctx.AddLine(r1, r2, WireSegmentKind.Plate, 1.4, false, 1);
                ctx.AddLine(r2, r3, WireSegmentKind.Plate, 1.4, false, 1);
                ctx.AddLine(r3, r0, WireSegmentKind.Plate, 1.4, false, 1);
                ctx.AddLine(f0, r0, WireSegmentKind.Plate, 1.1, false, 1);
                ctx.AddLine(f1, r1, WireSegmentKind.Plate, 1.1, false, 1);
                ctx.AddLine(f2, r2, WireSegmentKind.Plate, 1.1, false, 1);
                ctx.AddLine(f3, r3, WireSegmentKind.Plate, 1.1, false, 1);
                // 表面十字中心线（区分于空心立方体）
                ctx.AddLine(new WirePoint3((x0b + x1b) * 0.5, oy, oz), new WirePoint3((x0t + x1t) * 0.5, oy, oz + ph), WireSegmentKind.Reference, 0.9, true, 1);
                ctx.AddLine(new WirePoint3(x0b, oy, oz + ph * 0.5), new WirePoint3(x1b, oy, oz + ph * 0.5), WireSegmentKind.Reference, 0.9, true, 1);

                // 堰口锯齿
                if (s.PlateWeirNotchCount.HasValue && s.PlateWeirNotchCount.Value > 0)
                {
                    int nc = Math.Min(12, s.PlateWeirNotchCount.Value);
                    double nd = s.PlateWeirNotchDepth ?? (ph * 0.18);
                    double step = px / nc;
                    for (int k = 0; k < nc; k++)
                    {
                        double nx0 = x0t + k * step;
                        double nxm = nx0 + step * 0.5;
                        double nx1 = nx0 + step;
                        ctx.AddLine(nx0, oy, oz + ph, nxm, oy, oz + ph - nd, WireSegmentKind.CutPlane, 1.2, false, 3);
                        ctx.AddLine(nxm, oy, oz + ph - nd, nx1, oy, oz + ph, WireSegmentKind.CutPlane, 1.2, false, 3);
                    }
                }
                DrawPlateBolts(ctx, ox + bw * 0.5, oy, oz + ph * 0.5, bw, ph, new WirePoint3(1, 0, 0), new WirePoint3(0, 0, 1), s);
            }
            else
            {
                double x0 = ox - px * 0.5, x1 = ox + px * 0.5;
                double y0 = oy - py * 0.5, y1 = oy + py * 0.5;
                ctx.AddBox(x0, y0, oz, x1, y1, oz + pt, WireSegmentKind.Plate, 1.4, false, 2);
                // 顶面中心十字与对角线
                ctx.AddLine(x0, oy, oz + pt, x1, oy, oz + pt, WireSegmentKind.Reference, 0.9, true, 1);
                ctx.AddLine(ox, y0, oz + pt, ox, y1, oz + pt, WireSegmentKind.Reference, 0.9, true, 1);
                DrawPlateBolts(ctx, ox, oy, oz + pt, px, py, new WirePoint3(1, 0, 0), new WirePoint3(0, 1, 0), s);
            }
        }

        private static void DrawPlateBolts(BuildContext ctx, double cx, double cy, double cz, double w, double h, WirePoint3 u, WirePoint3 v, DslStructureBuildSpec s)
        {
            if (s.PlateBoltEnabled != true)
                return;
            int rows = Math.Max(1, Math.Min(8, s.PlateBoltRows ?? 2));
            int cols = Math.Max(1, Math.Min(8, s.PlateBoltColumns ?? 2));
            double margin = s.PlateBoltEdgeMargin ?? Math.Min(w, h) * 0.18;
            double usableW = Math.Max(10.0, w - 2.0 * margin);
            double usableH = Math.Max(10.0, h - 2.0 * margin);
            double br = Math.Max(6.0, (s.PlateBoltDiameter ?? 16.0) * 0.5);

            for (int r = 0; r < rows; r++)
            {
                double tv = rows == 1 ? 0.0 : (-0.5 + (double)r / (rows - 1));
                for (int c = 0; c < cols; c++)
                {
                    double tu = cols == 1 ? 0.0 : (-0.5 + (double)c / (cols - 1));
                    var bp = new WirePoint3(
                        cx + u.X * (tu * usableW) + v.X * (tv * usableH),
                        cy + u.Y * (tu * usableW) + v.Y * (tv * usableH),
                        cz + u.Z * (tu * usableW) + v.Z * (tv * usableH));
                    ctx.AddBoltMark(bp, u, v, br);
                }
            }
        }

        private static void DrawStair(BuildContext ctx, DslStructureBuildSpec s, bool isSpiral)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double rise = Math.Max(400.0, s.Height > 0 ? s.Height : 3000.0);

            if (isSpiral)
            {
                double outerR = Math.Max(600.0, (s.Span > 0 ? s.Span : 1800.0) * 0.5);
                double innerR = Math.Max(80.0, outerR * 0.14);
                int steps = Math.Max(8, Math.Min(32, s.SpiralStepCount ?? (int)Math.Round(rise / 200.0)));
                double totalAngle = Math.PI * 2.0 * (s.StairTurnLeft == true ? -1.0 : 1.0);
                double railH = 1050.0;

                // 中心柱
                var axisZ = new WirePoint3(0, 0, 1);
                var uX = new WirePoint3(1, 0, 0);
                var vY = new WirePoint3(0, 1, 0);
                ctx.AddRing(new WirePoint3(ox, oy, oz), axisZ, uX, vY, innerR, 0.0, Math.PI * 2.0, 12, WireSegmentKind.Primary, 1.6, false, 3);
                ctx.AddRing(new WirePoint3(ox, oy, oz), axisZ, uX, vY, innerR, rise + railH * 0.4, Math.PI * 2.0, 12, WireSegmentKind.Primary, 1.6, false, 3);
                for (int k = 0; k < 4; k++)
                {
                    double a = Math.PI * 0.5 * k;
                    ctx.AddLine(ox + innerR * Math.Cos(a), oy + innerR * Math.Sin(a), oz,
                        ox + innerR * Math.Cos(a), oy + innerR * Math.Sin(a), oz + rise + railH * 0.4,
                        WireSegmentKind.Primary, 1.5, false, 3);
                }

                WirePoint3 prevHandrail = null;
                double dAng = totalAngle / steps;
                for (int i = 0; i < steps; i++)
                {
                    double a0 = totalAngle * i / steps;
                    double a1 = a0 + dAng * 0.85;
                    double z = oz + rise * (i + 1) / steps;
                    var i0 = new WirePoint3(ox + innerR * Math.Cos(a0), oy + innerR * Math.Sin(a0), z);
                    var o0 = new WirePoint3(ox + outerR * Math.Cos(a0), oy + outerR * Math.Sin(a0), z);
                    var o1 = new WirePoint3(ox + outerR * Math.Cos(a1), oy + outerR * Math.Sin(a1), z);
                    var i1 = new WirePoint3(ox + innerR * Math.Cos(a1), oy + innerR * Math.Sin(a1), z);
                    ctx.AddLine(i0, o0, WireSegmentKind.Secondary, 1.4, false, 2);
                    ctx.AddLine(o0, o1, WireSegmentKind.Secondary, 1.4, false, 2);
                    ctx.AddLine(o1, i1, WireSegmentKind.Secondary, 1.2, false, 2);

                    var hr = new WirePoint3(o0.X, o0.Y, z + railH);
                    if (i % 2 == 0)
                        ctx.AddLine(o0, hr, WireSegmentKind.Secondary, 1.1, false, 2);
                    if (prevHandrail != null)
                        ctx.AddLine(prevHandrail, hr, WireSegmentKind.Primary, 1.5, false, 3);
                    prevHandrail = hr;
                }
                return;
            }

            string layout = (s.StairLayout ?? string.Empty).ToLowerInvariant();
            bool isDouble = layout.IndexOf("double", StringComparison.OrdinalIgnoreCase) >= 0
                || layout.IndexOf("u", StringComparison.OrdinalIgnoreCase) == 0
                || (s.StairWellGap.HasValue && s.StairWellGap.Value > 10.0);

            double run = Math.Max(600.0, s.Span > 0 ? s.Span : 3000.0);
            double wid = Math.Max(600.0, s.Length > 0 ? s.Length : 1000.0);
            double railHeight = 1050.0;

            if (isDouble)
            {
                double gap = s.StairWellGap ?? 200.0;
                double flightW = Math.Max(400.0, (wid - gap) * 0.5);
                double landingLen = Math.Max(flightW, run * 0.28);
                double flightRun = Math.Max(400.0, run - landingLen);
                double midZ = oz + rise * 0.5;

                DrawStairFlight(ctx, ox, oy, oz, flightRun, flightW, rise * 0.5, railHeight, true);
                // 中间休息平台
                ctx.AddBox(ox + flightRun, oy, midZ - 120.0, ox + run, oy + wid, midZ, WireSegmentKind.Plate, 1.5, false, 2);
                // 回跑
                DrawStairFlight(ctx, ox + flightRun, oy + flightW + gap, midZ, -flightRun, flightW, rise * 0.5, railHeight, true);
            }
            else
            {
                DrawStairFlight(ctx, ox, oy, oz, run, wid, rise, railHeight, true);
            }
        }

        private static void DrawStairFlight(BuildContext ctx, double ox, double oy, double oz, double run, double wid, double rise, double railH, bool withHandrails)
        {
            double strDepth = Math.Min(180.0, rise * 0.08);
            double effRailH = Math.Min(railH, rise * 0.25);
            // 双侧梯梁（上下翼缘，严格位于 [oz, oz + rise] 内）
            for (int side = 0; side < 2; side++)
            {
                double y = oy + (side == 0 ? 0.0 : wid);
                ctx.AddLine(ox, y, oz, ox + run, y, oz + rise, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, y, oz + strDepth, ox + run, y, oz + rise, WireSegmentKind.Primary, 1.3, false, 2);
                ctx.AddLine(ox, y, oz, ox, y, oz + strDepth, WireSegmentKind.Primary, 1.2, false, 2);

                if (withHandrails)
                {
                    double topRailZ = oz + rise;
                    ctx.AddLine(ox, y, oz + effRailH, ox + run, y, topRailZ, WireSegmentKind.Secondary, 1.5, false, 2);
                    for (int p = 0; p <= 3; p++)
                    {
                        double tp = (double)p / 3.0;
                        double zBase = oz + rise * tp;
                        double zTop = Math.Min(topRailZ, zBase + effRailH);
                        ctx.AddLine(ox + run * tp, y, zBase, ox + run * tp, y, zTop, WireSegmentKind.Secondary, 1.2, false, 2);
                    }
                }
            }

            // 踏步板（前缘 + 后缘）
            int steps = Math.Max(4, Math.Min(18, (int)Math.Round(rise / 200.0)));
            double treadD = run / steps;
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                double xFront = ox + run * t - treadD;
                double xBack = ox + run * t;
                double z = oz + rise * t;
                ctx.AddLine(xFront, oy, z, xFront, oy + wid, z, WireSegmentKind.Secondary, 1.3, false, 2);
                ctx.AddLine(xBack, oy, z, xBack, oy + wid, z, WireSegmentKind.Secondary, 1.1, false, 2);
            }
        }

        private static void DrawLadder(BuildContext ctx, DslStructureBuildSpec s, bool withCage)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double wid = Math.Max(350.0, s.Span > 0 ? s.Span : 500.0);
            double h = Math.Max(1000.0, s.Height > 0 ? s.Height : 3600.0);
            double depth = Math.Max(180.0, s.Length > 0 ? s.Length : 200.0);

            // 左右梯梁 + 顶部弯折
            ctx.AddLine(ox, oy, oz, ox, oy, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
            ctx.AddLine(ox + wid, oy, oz, ox + wid, oy, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
            ctx.AddLine(ox, oy, oz + h, ox, oy - depth, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(ox + wid, oy, oz + h, ox + wid, oy - depth, oz + h, WireSegmentKind.Primary, 1.8, false, 3);

            // 踏棍
            int rungs = Math.Max(4, Math.Min(28, (int)Math.Round(h / 300.0)));
            for (int i = 1; i < rungs; i++)
            {
                double z = oz + h * i / rungs;
                ctx.AddLine(ox, oy, z, ox + wid, oy, z, WireSegmentKind.Secondary, 1.4, false, 2);
            }

            // 附墙撑臂
            for (int k = 0; k < 3; k++)
            {
                double z = oz + h * (0.12 + k * 0.35);
                ctx.AddLine(ox, oy, z, ox, oy - depth, z, WireSegmentKind.Plate, 1.3, false, 2);
                ctx.AddLine(ox + wid, oy, z, ox + wid, oy - depth, z, WireSegmentKind.Plate, 1.3, false, 2);
            }

            // 护笼圆环与竖向扁钢
            if (withCage)
            {
                double cageStart = oz + Math.Min(2100.0, h * 0.42);
                double cageR = Math.Max(350.0, wid * 0.72);
                var axisZ = new WirePoint3(0, 0, 1);
                var uX = new WirePoint3(1, 0, 0);
                var vY = new WirePoint3(0, 1, 0);
                var cageCenter = new WirePoint3(ox + wid * 0.5, oy + cageR * 0.75, 0.0);
                int hoops = Math.Max(3, Math.Min(8, (int)Math.Ceiling((oz + h - cageStart) / 900.0)));
                for (int i = 0; i <= hoops; i++)
                {
                    double z = cageStart + (oz + h - cageStart) * i / hoops;
                    ctx.AddRing(new WirePoint3(cageCenter.X, cageCenter.Y, z), axisZ, uX, vY, cageR, 0.0, Math.PI * 2.0, 14, WireSegmentKind.Brace, 1.2, false, 2);
                }
                for (int sIdx = 0; sIdx < 5; sIdx++)
                {
                    double ang = -Math.PI * 0.15 + Math.PI * 1.3 * sIdx / 4.0;
                    double sx = cageCenter.X + cageR * Math.Cos(ang);
                    double sy = cageCenter.Y + cageR * Math.Sin(ang);
                    ctx.AddLine(sx, sy, cageStart, sx, sy, oz + h, WireSegmentKind.Brace, 1.1, false, 2);
                }
            }
        }

        private static void DrawHandrail(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double rLen = Math.Max(300.0, s.Span > 0 ? s.Span : (s.Length > 0 ? s.Length : 3000.0));
            double rH = Math.Max(500.0, s.Height > 0 ? s.Height : 1100.0);
            int posts = Math.Max(2, Math.Min(16, (int)Math.Ceiling(rLen / 1200.0) + 1));

            // 顶杆、中杆、踢脚板上下边
            ctx.AddLine(ox, oy, oz + rH, ox + rLen, oy, oz + rH, WireSegmentKind.Primary, 2.0, false, 3);
            ctx.AddLine(ox, oy, oz + rH * 0.55, ox + rLen, oy, oz + rH * 0.55, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox, oy, oz + 100.0, ox + rLen, oy, oz + 100.0, WireSegmentKind.Plate, 1.3, false, 2);
            ctx.AddLine(ox, oy, oz, ox + rLen, oy, oz, WireSegmentKind.Plate, 1.2, false, 1);

            int startIdx = s.SkipStartPost == true ? 1 : 0;
            for (int i = startIdx; i < posts; i++)
            {
                double x = ox + rLen * i / (posts - 1);
                ctx.AddLine(x, oy, oz, x, oy, oz + rH, WireSegmentKind.Primary, 1.6, false, 2);
                ctx.AddLine(x - 40.0, oy - 40.0, oz, x + 40.0, oy + 40.0, oz, WireSegmentKind.Plate, 1.1, false, 1);
                ctx.AddLine(x - 40.0, oy + 40.0, oz, x + 40.0, oy - 40.0, oz, WireSegmentKind.Plate, 1.1, false, 1);
            }
        }

        private static void DrawTruss(BuildContext ctx, DslStructureBuildSpec s, bool pitchedRoof)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(1000.0, s.Span > 0 ? s.Span : 9000.0);
            double depth = Math.Max(300.0, s.Height > 0 ? s.Height : 1200.0);
            double wid = s.Length > 100.0 ? s.Length : 0.0;
            int panels = Math.Max(4, Math.Min(16, s.BayCount >= 4 ? s.BayCount : 6));
            int planes = wid > 100.0 ? 2 : 1;

            for (int pl = 0; pl < planes; pl++)
            {
                double y = oy + (pl == 0 ? 0.0 : wid);
                WirePoint3 prevTop = null, prevBot = null;
                for (int i = 0; i <= panels; i++)
                {
                    double t = (double)i / panels;
                    double x = ox + span * t;
                    double localH = pitchedRoof ? (depth * (0.45 + 0.55 * (1.0 - Math.Abs(2.0 * t - 1.0)))) : depth;
                    var pBot = new WirePoint3(x, y, oz);
                    var pTop = new WirePoint3(x, y, oz + localH);

                    ctx.AddLine(pBot, pTop, WireSegmentKind.Secondary, 1.4, false, 2);
                    if (prevTop != null)
                    {
                        ctx.AddLine(prevTop, pTop, WireSegmentKind.Primary, 2.0, false, 3);
                        ctx.AddLine(prevBot, pBot, WireSegmentKind.Primary, 2.0, false, 3);
                        // 腹杆斜撑
                        if (i <= panels / 2)
                            ctx.AddLine(prevBot, pTop, WireSegmentKind.Brace, 1.4, false, 2);
                        else
                            ctx.AddLine(prevTop, pBot, WireSegmentKind.Brace, 1.4, false, 2);
                    }
                    prevTop = pTop;
                    prevBot = pBot;
                }
            }

            if (planes == 2)
            {
                for (int i = 0; i <= panels; i++)
                {
                    double t = (double)i / panels;
                    double x = ox + span * t;
                    double localH = pitchedRoof ? (depth * (0.45 + 0.55 * (1.0 - Math.Abs(2.0 * t - 1.0)))) : depth;
                    ctx.AddLine(x, oy, oz, x, oy + wid, oz, WireSegmentKind.Secondary, 1.2, false, 2);
                    ctx.AddLine(x, oy, oz + localH, x, oy + wid, oz + localH, WireSegmentKind.Secondary, 1.2, false, 2);
                }
            }
        }

        private static void DrawPortalFrame(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(2000.0, s.Span > 0 ? s.Span : 12000.0);
            double length = Math.Max(2000.0, s.Length > 0 ? s.Length : 18000.0);
            // 真实门式刚架规则（与 native_zone.py BuildPortalHallAssembly 一致）：
            // Height = 檐口高度 eaveH；SubHeight = 屋脊抬高 ridgeRise（保底 span * 0.06）
            double eaveH = Math.Max(1500.0, s.Height > 0 ? s.Height : 6000.0);
            double ridgeRise = Math.Max(s.SubHeight > 0 ? s.SubHeight : 0.0, span * 0.06);
            double ridgeH = eaveH + ridgeRise;
            double beamH, beamB;
            ParseSectionDims(s.BeamSection, out beamH, out beamB, 300.0, 150.0);
            double rafterHalfH = Math.Min(Math.Max(60.0, beamH * 0.5), Math.Max(100.0, ridgeRise * 0.25));
            double eaveTopH = eaveH + rafterHalfH;
            double ridgeTopH = ridgeH + rafterHalfH;
            int bays = Math.Max(2, Math.Min(10, s.BayCount > 1 ? s.BayCount : 3));

            for (int i = 0; i <= bays; i++)
            {
                double y = oy + length * i / bays;
                // 左右柱
                ctx.AddLine(ox, y, oz, ox, y, oz + eaveTopH, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox + span, y, oz, ox + span, y, oz + eaveTopH, WireSegmentKind.Primary, 2.0, false, 3);
                // 双坡斜梁下翼缘与上翼缘
                ctx.AddLine(ox, y, oz + eaveH, ox + span * 0.5, y, oz + ridgeH, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox + span * 0.5, y, oz + ridgeH, ox + span, y, oz + eaveH, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, y, oz + eaveTopH, ox + span * 0.5, y, oz + ridgeTopH, WireSegmentKind.Primary, 1.4, false, 2);
                ctx.AddLine(ox + span * 0.5, y, oz + ridgeTopH, ox + span, y, oz + eaveTopH, WireSegmentKind.Primary, 1.4, false, 2);
            }

            // 纵向檐口系杆、屋脊檩条与中间檩条
            ctx.AddLine(ox, oy, oz + eaveH, ox, oy + length, oz + eaveH, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox + span, oy, oz + eaveH, ox + span, oy + length, oz + eaveH, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox + span * 0.5, oy, oz + ridgeTopH, ox + span * 0.5, oy + length, oz + ridgeTopH, WireSegmentKind.Secondary, 1.4, false, 2);
            double midRoofZ = oz + (eaveTopH + ridgeTopH) * 0.5;
            ctx.AddLine(ox + span * 0.25, oy, midRoofZ, ox + span * 0.25, oy + length, midRoofZ, WireSegmentKind.Reference, 1.0, false, 1);
            ctx.AddLine(ox + span * 0.75, oy, midRoofZ, ox + span * 0.75, oy + length, midRoofZ, WireSegmentKind.Reference, 1.0, false, 1);

            // 首跨柱间支撑
            double y1 = oy + length / bays;
            ctx.AddLine(ox, oy, oz, ox, y1, oz + eaveH, WireSegmentKind.Brace, 1.3, false, 2);
            ctx.AddLine(ox, y1, oz, ox, oy, oz + eaveH, WireSegmentKind.Brace, 1.3, false, 2);
            ctx.AddLine(ox + span, oy, oz, ox + span, y1, oz + eaveH, WireSegmentKind.Brace, 1.3, false, 2);
            ctx.AddLine(ox + span, y1, oz, ox + span, oy, oz + eaveH, WireSegmentKind.Brace, 1.3, false, 2);
        }

        private static void DrawBracingSystem(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(800.0, s.Span > 0 ? s.Span : 4000.0);
            double h = Math.Max(800.0, s.Height > 0 ? s.Height : 3600.0);
            int bays = Math.Max(1, Math.Min(6, s.BayCount));

            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, oz, x, oy, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
            }
            ctx.AddLine(ox, oy, oz, ox + span, oy, oz, WireSegmentKind.Primary, 1.6, false, 2);
            ctx.AddLine(ox, oy, oz + h, ox + span, oy, oz + h, WireSegmentKind.Primary, 1.6, false, 2);

            for (int i = 0; i < bays; i++)
            {
                double x0 = ox + span * i / bays;
                double x1 = ox + span * (i + 1) / bays;
                ctx.AddLine(x0, oy, oz, x1, oy, oz + h, WireSegmentKind.Brace, 1.8, false, 3);
                ctx.AddLine(x1, oy, oz, x0, oy, oz + h, WireSegmentKind.Brace, 1.8, false, 3);
                // 中心节点板示意
                double xm = (x0 + x1) * 0.5, zm = oz + h * 0.5;
                ctx.AddLine(xm - 80, oy, zm - 80, xm + 80, oy, zm - 80, WireSegmentKind.Plate, 1.2, false, 2);
                ctx.AddLine(xm + 80, oy, zm - 80, xm + 80, oy, zm + 80, WireSegmentKind.Plate, 1.2, false, 2);
                ctx.AddLine(xm + 80, oy, zm + 80, xm - 80, oy, zm + 80, WireSegmentKind.Plate, 1.2, false, 2);
                ctx.AddLine(xm - 80, oy, zm + 80, xm - 80, oy, zm - 80, WireSegmentKind.Plate, 1.2, false, 2);
            }
        }

        private static void DrawPlatformOrWalkway(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(800.0, s.Span > 0 ? s.Span : 4000.0);
            double len = Math.Max(600.0, s.Length > 0 ? s.Length : 2000.0);
            double h = Math.Max(500.0, s.Height > 0 ? s.Height : 3000.0);
            int bays = Math.Max(1, Math.Min(8, s.BayCount));
            double railH = Math.Min(1050.0, h * 0.28);
            double deckZ = oz + h - railH;
            double topZ = oz + h;
            double grateT = Math.Min(30.0, Math.Max(6.0, railH * 0.1));

            // 立柱
            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, oz, x, oy, deckZ, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(x, oy + len, oz, x, oy + len, deckZ, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(x, oy, deckZ, x, oy + len, deckZ, WireSegmentKind.Primary, 1.6, false, 2);
            }
            // 纵梁
            ctx.AddLine(ox, oy, deckZ, ox + span, oy, deckZ, WireSegmentKind.Primary, 2.0, false, 3);
            ctx.AddLine(ox, oy + len, deckZ, ox + span, oy + len, deckZ, WireSegmentKind.Primary, 2.0, false, 3);
            // 平台铺板栅格
            DrawGratingPanel(ctx, ox, oy, deckZ - grateT, ox + span, oy + len, deckZ, Math.Max(200.0, span / 8.0), Math.Max(200.0, len / 4.0));
            // 周边栏杆
            ctx.AddLine(ox, oy, topZ, ox + span, oy, topZ, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox, oy + len, topZ, ox + span, oy + len, topZ, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox, oy, topZ, ox, oy + len, topZ, WireSegmentKind.Secondary, 1.4, false, 2);
            ctx.AddLine(ox + span, oy, topZ, ox + span, oy + len, topZ, WireSegmentKind.Secondary, 1.4, false, 2);
            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, deckZ, x, oy, topZ, WireSegmentKind.Secondary, 1.2, false, 2);
                ctx.AddLine(x, oy + len, deckZ, x, oy + len, topZ, WireSegmentKind.Secondary, 1.2, false, 2);
            }
        }

        private static void DrawPipeRack(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(1000.0, s.Span > 0 ? s.Span : 4000.0);
            double len = Math.Max(2000.0, s.Length > 0 ? s.Length : 12000.0);
            double h = Math.Max(1500.0, s.Height > 0 ? s.Height : 5400.0);
            int tiers = Math.Max(1, Math.Min(6, s.RackTierCount > 0 ? s.RackTierCount : 2));
            var bayList = ParseSpacingList(s.RackBaySpacingsText);
            var yCoords = new List<double> { oy };
            if (bayList.Count > 0)
            {
                double acc = oy;
                foreach (var b in bayList) { acc += b; yCoords.Add(acc); }
            }
            else
            {
                int bays = Math.Max(2, Math.Min(8, s.BayCount > 1 ? s.BayCount : 3));
                for (int i = 1; i <= bays; i++) yCoords.Add(oy + len * i / bays);
            }
            double yEnd = yCoords[yCoords.Count - 1];

            // 双排柱
            foreach (double y in yCoords)
            {
                ctx.AddLine(ox, y, oz, ox, y, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox + span, y, oz, ox + span, y, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
                for (int t = 1; t <= tiers; t++)
                {
                    double z = oz + h * (0.45 + 0.55 * t / tiers);
                    ctx.AddLine(ox, y, z, ox + span, y, z, WireSegmentKind.Primary, 1.8, false, 3);
                }
            }
            // 纵向联系梁
            for (int t = 1; t <= tiers; t++)
            {
                double z = oz + h * (0.45 + 0.55 * t / tiers);
                ctx.AddLine(ox, oy, z, ox, yEnd, z, WireSegmentKind.Secondary, 1.4, false, 2);
                ctx.AddLine(ox + span, oy, z, ox + span, yEnd, z, WireSegmentKind.Secondary, 1.4, false, 2);
            }
            // 纵向柱间支撑
            if (yCoords.Count >= 2)
            {
                double z1 = oz + h * 0.72;
                ctx.AddLine(ox, yCoords[0], oz, ox, yCoords[1], z1, WireSegmentKind.Brace, 1.3, false, 2);
                ctx.AddLine(ox, yCoords[1], oz, ox, yCoords[0], z1, WireSegmentKind.Brace, 1.3, false, 2);
                ctx.AddLine(ox + span, yCoords[0], oz, ox + span, yCoords[1], z1, WireSegmentKind.Brace, 1.3, false, 2);
                ctx.AddLine(ox + span, yCoords[1], oz, ox + span, yCoords[0], z1, WireSegmentKind.Brace, 1.3, false, 2);
            }
            // 管道示意线
            int pipeCount = Math.Max(2, Math.Min(8, s.PipeCount ?? 3));
            double topZ = oz + h;
            for (int p = 0; p < pipeCount; p++)
            {
                double px = ox + span * (p + 1) / (pipeCount + 1);
                ctx.AddLine(px, oy, topZ, px, yEnd, topZ, WireSegmentKind.Reference, 1.2, true, 1);
            }
        }

        private static void DrawPipeSupport(BuildContext ctx, DslStructureBuildSpec s, string lowerName)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(300.0, s.Span > 0 ? s.Span : 1200.0);
            double h = Math.Max(300.0, s.Height > 0 ? s.Height : 1200.0);
            double inv = s.SupportInverted == true ? -1.0 : 1.0;

            if (ContainsAny(lowerName, "portal", "u", "gate", "double"))
            {
                ctx.AddLine(ox, oy, oz, ox, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox + span, oy, oz, ox + span, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, oy, oz + h * inv, ox + span, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddBox(ox - 80, oy - 80, oz - 12, ox + 80, oy + 80, oz, WireSegmentKind.Plate, 1.2, false, 1);
                ctx.AddBox(ox + span - 80, oy - 80, oz - 12, ox + span + 80, oy + 80, oz, WireSegmentKind.Plate, 1.2, false, 1);
            }
            else if (ContainsAny(lowerName, "t_", "tee", "tshape"))
            {
                ctx.AddLine(ox, oy, oz, ox, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox - span * 0.5, oy, oz + h * inv, ox + span * 0.5, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, oy, oz + h * 0.55 * inv, ox - span * 0.35, oy, oz + h * inv, WireSegmentKind.Brace, 1.4, false, 2);
                ctx.AddLine(ox, oy, oz + h * 0.55 * inv, ox + span * 0.35, oy, oz + h * inv, WireSegmentKind.Brace, 1.4, false, 2);
                ctx.AddBox(ox - 90, oy - 90, oz - 12, ox + 90, oy + 90, oz, WireSegmentKind.Plate, 1.2, false, 1);
            }
            else
            {
                // L 型 / 三角 / 悬臂支架
                ctx.AddLine(ox, oy, oz, ox, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, oy, oz + h * inv, ox + span, oy, oz + h * inv, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, oy, oz + h * 0.2 * inv, ox + span * 0.8, oy, oz + h * inv, WireSegmentKind.Brace, 1.6, false, 2);
                ctx.AddBox(ox - 12, oy - 90, oz, ox, oy + 90, oz + h * inv, WireSegmentKind.Plate, 1.2, false, 1);
            }

            // 管卡圆环示意
            double pipeR = Math.Max(40.0, (s.PipeNominalDia ?? 150.0) * 0.5);
            int pCount = Math.Max(1, Math.Min(4, s.PipeCount ?? 1));
            for (int p = 0; p < pCount; p++)
            {
                double px = ox + span * (p + 1) / (pCount + 1);
                ctx.AddRing(new WirePoint3(px, oy, oz + h * inv + pipeR * inv),
                    new WirePoint3(0, 1, 0), new WirePoint3(1, 0, 0), new WirePoint3(0, 0, 1),
                    pipeR, 0.0, Math.PI * 2.0, 12, WireSegmentKind.Secondary, 1.3, false, 2);
            }
        }

        private static void DrawZoneAssembly(BuildContext ctx, DslStructureBuildSpec s)
        {
            if (IsPortalFrameFamily(s.StructureType))
            {
                DrawPortalFrame(ctx, s);
                return;
            }
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            var bx = ParseSpacingList(s.ZoneBaysXText);
            var by = ParseSpacingList(s.ZoneBaysYText);
            if (bx.Count == 0)
            {
                int nb = Math.Max(2, s.BayCount);
                double bSpan = Math.Max(1500.0, (s.Span > 0 ? s.Span : 6000.0) / nb);
                for (int i = 0; i < nb; i++) bx.Add(bSpan);
            }
            if (by.Count == 0)
            {
                double bLen = Math.Max(1500.0, s.Length > 0 ? s.Length : 4000.0);
                by.Add(bLen);
            }

            var xs = new List<double> { ox };
            foreach (double v in bx) xs.Add(xs[xs.Count - 1] + v);
            var ys = new List<double> { oy };
            foreach (double v in by) ys.Add(ys[ys.Count - 1] + v);

            int tiers = Math.Max(1, Math.Min(8, s.RackTierCount > 0 ? s.RackTierCount : 2));
            double totalH = Math.Max(1500.0, s.Height > 0 ? s.Height : tiers * 3000.0);

            // 柱网
            foreach (double x in xs)
            {
                foreach (double y in ys)
                {
                    ctx.AddLine(x, y, oz, x, y, oz + totalH, WireSegmentKind.Primary, 1.9, false, 3);
                }
            }
            // 各层梁网
            for (int t = 1; t <= tiers; t++)
            {
                double z = oz + totalH * t / tiers;
                for (int j = 0; j < ys.Count; j++)
                    ctx.AddLine(xs[0], ys[j], z, xs[xs.Count - 1], ys[j], z, WireSegmentKind.Primary, 1.6, false, 2);
                for (int i = 0; i < xs.Count; i++)
                    ctx.AddLine(xs[i], ys[0], z, xs[i], ys[ys.Count - 1], z, WireSegmentKind.Secondary, 1.4, false, 2);
            }
            // 端跨斜撑
            if (xs.Count >= 2)
            {
                double z1 = oz + totalH / tiers;
                ctx.AddLine(xs[0], ys[0], oz, xs[1], ys[0], z1, WireSegmentKind.Brace, 1.3, false, 2);
                ctx.AddLine(xs[1], ys[0], oz, xs[0], ys[0], z1, WireSegmentKind.Brace, 1.3, false, 2);
            }
        }

        private static void DrawEquipmentFrame(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(600.0, s.Span > 0 ? s.Span : 3000.0);
            double len = Math.Max(600.0, s.Length > 0 ? s.Length : 2000.0);
            double h = Math.Max(600.0, s.Height > 0 ? s.Height : 3600.0);
            int tiers = Math.Max(2, Math.Min(5, s.RackTierCount > 0 ? s.RackTierCount : 2));
            int bays = Math.Max(1, Math.Min(6, s.BayCount));

            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, oz, x, oy, oz + h, WireSegmentKind.Primary, 1.9, false, 3);
                ctx.AddLine(x, oy + len, oz, x, oy + len, oz + h, WireSegmentKind.Primary, 1.9, false, 3);
            }
            for (int t = 0; t <= tiers; t++)
            {
                double z = oz + h * t / tiers;
                ctx.AddLine(ox, oy, z, ox + span, oy, z, WireSegmentKind.Primary, 1.6, false, 2);
                ctx.AddLine(ox, oy + len, z, ox + span, oy + len, z, WireSegmentKind.Primary, 1.6, false, 2);
                for (int i = 0; i <= bays; i++)
                {
                    double x = ox + span * i / bays;
                    ctx.AddLine(x, oy, z, x, oy + len, z, WireSegmentKind.Secondary, 1.3, false, 2);
                }
            }
            // 立面交叉支撑 + 顶部次梁
            double x1 = ox + span / bays;
            ctx.AddLine(ox, oy, oz, x1, oy, oz + h, WireSegmentKind.Brace, 1.3, false, 2);
            ctx.AddLine(x1, oy, oz, ox, oy, oz + h, WireSegmentKind.Brace, 1.3, false, 2);
            ctx.AddLine(ox, oy + len * 0.5, oz + h, ox + span, oy + len * 0.5, oz + h, WireSegmentKind.Secondary, 1.2, false, 2);
        }

        private static void DrawTower(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double wBot = Math.Max(600.0, s.Span > 0 ? s.Span : 2400.0);
            double lBot = Math.Max(600.0, s.Length > 0 ? s.Length : wBot);
            double h = Math.Max(2000.0, s.Height > 0 ? s.Height : 9000.0);
            int segs = Math.Max(3, Math.Min(8, s.BayCount > 2 ? s.BayCount : 4));
            double cx = ox + wBot * 0.5, cy = oy + lBot * 0.5;

            Func<double, WirePoint3[]> levelCorners = delegate (double t)
            {
                double scale = 1.0 - 0.55 * t;
                double hx = wBot * 0.5 * scale, hy = lBot * 0.5 * scale;
                double z = oz + h * t;
                return new WirePoint3[]
                {
                    new WirePoint3(cx - hx, cy - hy, z),
                    new WirePoint3(cx + hx, cy - hy, z),
                    new WirePoint3(cx + hx, cy + hy, z),
                    new WirePoint3(cx - hx, cy + hy, z)
                };
            };

            var prev = levelCorners(0.0);
            for (int c = 0; c < 4; c++)
                ctx.AddLine(prev[c], prev[(c + 1) % 4], WireSegmentKind.Primary, 1.6, false, 2);

            for (int i = 1; i <= segs; i++)
            {
                var cur = levelCorners((double)i / segs);
                for (int c = 0; c < 4; c++)
                {
                    int nc = (c + 1) % 4;
                    ctx.AddLine(prev[c], cur[c], WireSegmentKind.Primary, 2.0, false, 3);
                    ctx.AddLine(cur[c], cur[nc], WireSegmentKind.Secondary, 1.4, false, 2);
                    ctx.AddLine(prev[c], cur[nc], WireSegmentKind.Brace, 1.1, false, 2);
                    ctx.AddLine(prev[nc], cur[c], WireSegmentKind.Brace, 1.1, false, 2);
                }
                prev = cur;
            }
        }

        private static void DrawVesselOrSaddle(BuildContext ctx, DslStructureBuildSpec s, string lowerName)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(600.0, s.Span > 0 ? s.Span : 2000.0);
            double len = Math.Max(400.0, s.Length > 0 ? s.Length : 1200.0);
            double h = Math.Max(600.0, s.Height > 0 ? s.Height : 2400.0);

            if (ContainsAny(lowerName, "saddle"))
            {
                double r = Math.Min(span * 0.5, h * 0.45);
                double cz = oz + h - r;
                double cx = ox + span * 0.5;
                // 底板 + 竖腹板
                ctx.AddBox(ox, oy, oz, ox + span, oy + len, oz + Math.Min(20.0, h * 0.05), WireSegmentKind.Plate, 1.4, false, 1);
                for (int k = 0; k <= 3; k++)
                {
                    double x = ox + span * k / 3.0;
                    double dx = x - cx;
                    double arcZ = Math.Max(oz + 20.0, cz - Math.Sqrt(Math.Max(0.0, r * r - dx * dx * 0.5)));
                    ctx.AddLine(x, oy, oz + 20.0, x, oy, arcZ, WireSegmentKind.Plate, 1.4, false, 2);
                    ctx.AddLine(x, oy + len, oz + 20.0, x, oy + len, arcZ, WireSegmentKind.Plate, 1.4, false, 2);
                }
                // 鞍座弧线与上方卧式筒体轮廓（严格在 [oz, oz+h] 内）
                var axisY = new WirePoint3(0, 1, 0);
                var uX = new WirePoint3(1, 0, 0);
                var vZ = new WirePoint3(0, 0, 1);
                ctx.AddRing(new WirePoint3(cx, oy, cz), axisY, uX, vZ, r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Primary, 1.6, false, 3);
                ctx.AddRing(new WirePoint3(cx, oy + len, cz), axisY, uX, vZ, r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Primary, 1.6, false, 3);
                return;
            }

            // 立式容器/裙座/料仓
            double rad = Math.Max(300.0, Math.Min(span, len) * 0.5);
            var c = new WirePoint3(ox + span * 0.5, oy + len * 0.5, oz);
            var az = new WirePoint3(0, 0, 1);
            var ux = new WirePoint3(1, 0, 0);
            var vy = new WirePoint3(0, 1, 0);
            ctx.AddRing(c, az, ux, vy, rad, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddRing(c, az, ux, vy, rad * 0.92, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Plate, 1.3, false, 2);
            ctx.AddRing(c, az, ux, vy, rad, h * 0.5, Math.PI * 2.0, 20, WireSegmentKind.Secondary, 1.2, false, 2);
            ctx.AddRing(c, az, ux, vy, rad, h, Math.PI * 2.0, 20, WireSegmentKind.Primary, 1.8, false, 3);
            for (int k = 0; k < 8; k++)
            {
                double ang = Math.PI * 2.0 * k / 8.0;
                ctx.AddLine(RingPoint(c, az, ux, vy, rad, 0.0, ang), RingPoint(c, az, ux, vy, rad, h, ang), WireSegmentKind.Primary, 1.4, false, 2);
            }
        }

        private static void DrawCraneOrStop(BuildContext ctx, DslStructureBuildSpec s, string lowerName)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(600.0, s.Span > 0 ? s.Span : 6000.0);
            double len = Math.Max(200.0, s.Length > 0 ? s.Length : 400.0);
            double h = Math.Max(300.0, s.Height > 0 ? s.Height : 800.0);

            if (ContainsAny(lowerName, "stop", "bumper"))
            {
                // 车挡三角形斜撑架 + 缓冲板
                ctx.AddBox(ox, oy, oz, ox + span, oy + len, oz + 20.0, WireSegmentKind.Plate, 1.3, false, 1);
                ctx.AddLine(ox, oy, oz + 20.0, ox + span * 0.25, oy, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox, oy + len, oz + 20.0, ox + span * 0.25, oy + len, oz + h, WireSegmentKind.Primary, 2.0, false, 3);
                ctx.AddLine(ox + span * 0.25, oy, oz + h, ox + span, oy, oz + 20.0, WireSegmentKind.Brace, 1.8, false, 3);
                ctx.AddLine(ox + span * 0.25, oy + len, oz + h, ox + span, oy + len, oz + 20.0, WireSegmentKind.Brace, 1.8, false, 3);
                ctx.AddLine(ox + span * 0.25, oy, oz + h, ox + span * 0.25, oy + len, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
                return;
            }

            // 吊车梁：箱形/工字梁 + 顶部钢轨 + 竖向加劲肋
            DrawSectionBeam(ctx, new WirePoint3(ox, oy + len * 0.5, oz + h * 0.5), new WirePoint3(ox + span, oy + len * 0.5, oz + h * 0.5), h * 0.85, len, WireSegmentKind.Primary);
            ctx.AddLine(ox, oy + len * 0.5, oz + h, ox + span, oy + len * 0.5, oz + h, WireSegmentKind.Secondary, 2.2, false, 3);
            int stiffs = Math.Max(3, Math.Min(10, s.BayCount + 2));
            for (int i = 0; i <= stiffs; i++)
            {
                double x = ox + span * i / stiffs;
                ctx.AddLine(x, oy, oz, x, oy, oz + h * 0.9, WireSegmentKind.Plate, 1.1, false, 2);
                ctx.AddLine(x, oy + len, oz, x, oy + len, oz + h * 0.9, WireSegmentKind.Plate, 1.1, false, 2);
            }
        }

        private static void DrawSolarRack(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(1500.0, s.Span > 0 ? s.Span : 6000.0);
            double depth = Math.Max(1000.0, s.Length > 0 ? s.Length : 2400.0);
            double hRear = Math.Max(1000.0, s.Height > 0 ? s.Height : 2200.0);
            double hFront = Math.Max(400.0, s.SubHeight > 0 ? s.SubHeight : hRear * 0.55);
            int bays = Math.Max(2, Math.Min(8, s.BayCount > 1 ? s.BayCount : 3));

            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, oz, x, oy, oz + hFront, WireSegmentKind.Primary, 1.8, false, 3);
                ctx.AddLine(x, oy + depth, oz, x, oy + depth, oz + hRear, WireSegmentKind.Primary, 1.8, false, 3);
                ctx.AddLine(x, oy, oz + hFront, x, oy + depth, oz + hRear, WireSegmentKind.Primary, 1.8, false, 3);
                ctx.AddLine(x, oy, oz + hFront * 0.4, x, oy + depth, oz + hRear * 0.7, WireSegmentKind.Brace, 1.2, false, 2);
            }
            // 斜面檩条与组件分格
            for (int r = 0; r <= 3; r++)
            {
                double t = (double)r / 3.0;
                double y = oy + depth * t;
                double z = oz + hFront + (hRear - hFront) * t;
                ctx.AddLine(ox, y, z, ox + span, y, z, WireSegmentKind.Secondary, 1.4, false, 2);
            }
        }

        private static void DrawStorageRack(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(1200.0, s.Span > 0 ? s.Span : 4800.0);
            double depth = Math.Max(500.0, s.Length > 0 ? s.Length : 1000.0);
            double h = Math.Max(1800.0, s.Height > 0 ? s.Height : 4500.0);
            int bays = Math.Max(2, Math.Min(8, s.BayCount > 1 ? s.BayCount : 2));
            int tiers = Math.Max(3, Math.Min(8, s.RackTierCount > 0 ? s.RackTierCount : 4));

            for (int i = 0; i <= bays; i++)
            {
                double x = ox + span * i / bays;
                ctx.AddLine(x, oy, oz, x, oy, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
                ctx.AddLine(x, oy + depth, oz, x, oy + depth, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
                for (int t = 0; t < tiers; t++)
                {
                    double z0 = oz + h * t / tiers;
                    double z1 = oz + h * (t + 1) / tiers;
                    ctx.AddLine(x, oy, z0, x, oy + depth, z1, WireSegmentKind.Brace, 1.1, false, 2);
                }
            }
            for (int t = 1; t <= tiers; t++)
            {
                double z = oz + h * t / tiers;
                ctx.AddLine(ox, oy, z, ox + span, oy, z, WireSegmentKind.Secondary, 1.6, false, 2);
                ctx.AddLine(ox, oy + depth, z, ox + span, oy + depth, z, WireSegmentKind.Secondary, 1.6, false, 2);
            }
        }

        private static void DrawColdFormedSystem(BuildContext ctx, DslStructureBuildSpec s)
        {
            double ox = s.Origin != null ? s.Origin.X : 0.0;
            double oy = s.Origin != null ? s.Origin.Y : 0.0;
            double oz = s.Origin != null ? s.Origin.Z : 0.0;
            double span = Math.Max(1000.0, s.Span > 0 ? s.Span : 3600.0);
            double depth = Math.Max(80.0, s.Length > 0 ? s.Length : 140.0);
            double h = Math.Max(1200.0, s.Height > 0 ? s.Height : 3000.0);
            int studs = Math.Max(4, Math.Min(14, (int)Math.Ceiling(span / 600.0) + 1));

            // 上下导轨
            ctx.AddLine(ox, oy, oz, ox + span, oy, oz, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(ox, oy + depth, oz, ox + span, oy + depth, oz, WireSegmentKind.Primary, 1.5, false, 2);
            ctx.AddLine(ox, oy, oz + h, ox + span, oy, oz + h, WireSegmentKind.Primary, 1.8, false, 3);
            ctx.AddLine(ox, oy + depth, oz + h, ox + span, oy + depth, oz + h, WireSegmentKind.Primary, 1.5, false, 2);
            // 中间水平拉条
            ctx.AddLine(ox, oy, oz + h * 0.5, ox + span, oy, oz + h * 0.5, WireSegmentKind.Secondary, 1.2, false, 2);
            // 竖向龙骨
            for (int i = 0; i < studs; i++)
            {
                double x = ox + span * i / (studs - 1);
                ctx.AddLine(x, oy, oz, x, oy, oz + h, WireSegmentKind.Primary, 1.5, false, 2);
                ctx.AddLine(x, oy + depth, oz, x, oy + depth, oz + h, WireSegmentKind.Secondary, 1.1, false, 1);
            }
            // 斜向抗剪钢带
            ctx.AddLine(ox, oy, oz, ox + span, oy, oz + h, WireSegmentKind.Brace, 1.2, true, 2);
            ctx.AddLine(ox + span, oy, oz, ox, oy, oz + h, WireSegmentKind.Brace, 1.2, true, 2);
        }

        // =========================================================================
        // 4. CreateConnectionOp — 连接板 + 螺栓阵列 + 主次构件轴线（不再是固定方块）
        // =========================================================================
        private static void AddConnectionOp(BuildContext ctx, CreateConnectionOp op)
        {
            double ox = op.Origin != null ? op.Origin.X : 0.0;
            double oy = op.Origin != null ? op.Origin.Y : 0.0;
            double oz = op.Origin != null ? op.Origin.Z : 0.0;
            var origin = new WirePoint3(ox, oy, oz);

            var mainDir = NormalizeVec(op.MainAxis, new WirePoint3(0, 0, 1));
            var secDir = NormalizeVec(op.SecondaryAxis, new WirePoint3(1, 0, 0));
            // 构造与主轴正交的板面基向量
            double dot = mainDir.X * secDir.X + mainDir.Y * secDir.Y + mainDir.Z * secDir.Z;
            var secOrtho = new WirePoint3(secDir.X - mainDir.X * dot, secDir.Y - mainDir.Y * dot, secDir.Z - mainDir.Z * dot);
            double soLen = Math.Sqrt(secOrtho.X * secOrtho.X + secOrtho.Y * secOrtho.Y + secOrtho.Z * secOrtho.Z);
            if (soLen < 1e-4)
            {
                WirePoint3 tmpV;
                BuildOrthoBasis(mainDir, out secOrtho, out tmpV);
            }
            else
            {
                secOrtho = new WirePoint3(secOrtho.X / soLen, secOrtho.Y / soLen, secOrtho.Z / soLen);
            }
            var normal = Cross(mainDir, secOrtho);

            double plateH = GetPositiveDouble(op.DesignInput, new string[] { "PlateHeight", "EndPlateHeight", "Height", "GussetHeight" }, 320.0);
            double plateW = GetPositiveDouble(op.DesignInput, new string[] { "PlateWidth", "EndPlateWidth", "Width", "GussetWidth" }, 220.0);
            double plateT = GetPositiveDouble(op.DesignInput, new string[] { "PlateThickness", "EndPlateThickness", "Thickness" }, 16.0);
            int rows = Math.Max(2, Math.Min(6, (int)Math.Round(GetPositiveDouble(op.DesignInput, new string[] { "BoltRows", "Rows" }, 3.0))));
            int cols = Math.Max(2, Math.Min(4, (int)Math.Round(GetPositiveDouble(op.DesignInput, new string[] { "BoltColumns", "Cols", "Columns" }, 2.0))));

            double stub = Math.Max(plateH, plateW) * 1.1;
            // 主次构件轴线
            ctx.AddLine(
                new WirePoint3(ox - mainDir.X * stub, oy - mainDir.Y * stub, oz - mainDir.Z * stub),
                new WirePoint3(ox + mainDir.X * stub, oy + mainDir.Y * stub, oz + mainDir.Z * stub),
                WireSegmentKind.Primary, 2.0, false, 3);
            ctx.AddLine(
                origin,
                new WirePoint3(ox + secDir.X * stub * 1.2, oy + secDir.Y * stub * 1.2, oz + secDir.Z * stub * 1.2),
                WireSegmentKind.Secondary, 1.8, false, 3);

            // 连接板双面轮廓
            Func<double, double, double, WirePoint3> pt = delegate (double cm, double cs, double cn)
            {
                return new WirePoint3(
                    ox + mainDir.X * cm + secOrtho.X * cs + normal.X * cn,
                    oy + mainDir.Y * cm + secOrtho.Y * cs + normal.Y * cn,
                    oz + mainDir.Z * cm + secOrtho.Z * cs + normal.Z * cn);
            };

            double hm = plateH * 0.5, hs = plateW * 0.5, hn = plateT * 0.5;
            var f0 = pt(-hm, 0, -hn); var f1 = pt(hm, 0, -hn); var f2 = pt(hm, plateW, -hn); var f3 = pt(-hm, plateW, -hn);
            var b0 = pt(-hm, 0, hn); var b1 = pt(hm, 0, hn); var b2 = pt(hm, plateW, hn); var b3 = pt(-hm, plateW, hn);
            ctx.AddLine(f0, f1, WireSegmentKind.Connection, 1.6, false, 3);
            ctx.AddLine(f1, f2, WireSegmentKind.Connection, 1.6, false, 3);
            ctx.AddLine(f2, f3, WireSegmentKind.Connection, 1.6, false, 3);
            ctx.AddLine(f3, f0, WireSegmentKind.Connection, 1.6, false, 3);
            ctx.AddLine(b0, b1, WireSegmentKind.Connection, 1.3, false, 2);
            ctx.AddLine(b1, b2, WireSegmentKind.Connection, 1.3, false, 2);
            ctx.AddLine(b2, b3, WireSegmentKind.Connection, 1.3, false, 2);
            ctx.AddLine(b3, b0, WireSegmentKind.Connection, 1.3, false, 2);
            ctx.AddLine(f0, b0, WireSegmentKind.Connection, 1.1, false, 2);
            ctx.AddLine(f1, b1, WireSegmentKind.Connection, 1.1, false, 2);
            ctx.AddLine(f2, b2, WireSegmentKind.Connection, 1.1, false, 2);
            ctx.AddLine(f3, b3, WireSegmentKind.Connection, 1.1, false, 2);

            // 螺栓阵列
            for (int r = 0; r < rows; r++)
            {
                double cm = -hm * 0.65 + (hm * 1.3) * r / Math.Max(1, rows - 1);
                for (int c = 0; c < cols; c++)
                {
                    double cs = plateW * (0.25 + 0.55 * c / Math.Max(1, cols - 1));
                    ctx.AddBoltMark(pt(cm, cs, hn), mainDir, secOrtho, 12.0);
                }
            }
        }

        // =========================================================================
        // 5. CreateProfileExtrusionOp — 真实多边形轮廓 + 截面/拉伸长度标注
        // =========================================================================
        private static void AddExtrusionOp(BuildContext ctx, CreateProfileExtrusionOp op)
        {
            var spec = op.Spec;
            if (spec != null && spec.Profile != null && spec.Profile.Count >= 3 && op.Origin != null && op.Origin.Count >= 3 &&
                spec.AxisX != null && spec.AxisX.Count >= 3 && spec.AxisY != null && spec.AxisY.Count >= 3 && spec.Direction != null && spec.Direction.Count >= 3)
            {
                Func<double, double, double, WirePoint3> map = delegate (double u, double v, double w)
                {
                    return new WirePoint3(
                        op.Origin[0] + spec.AxisX[0] * u + spec.AxisY[0] * v + spec.Direction[0] * w,
                        op.Origin[1] + spec.AxisX[1] * u + spec.AxisY[1] * v + spec.Direction[1] * w,
                        op.Origin[2] + spec.AxisX[2] * u + spec.AxisY[2] * v + spec.Direction[2] * w);
                };

                int n = spec.Profile.Count;
                double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
                double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
                for (int i = 0; i < n; i++)
                {
                    var a = spec.Profile[i];
                    var b = spec.Profile[(i + 1) % n];
                    if (a == null || a.Count < 2 || b == null || b.Count < 2) continue;
                    if (a[0] < minU) minU = a[0]; if (a[0] > maxU) maxU = a[0];
                    if (a[1] < minV) minV = a[1]; if (a[1] > maxV) maxV = a[1];
                    var a0 = map(a[0], a[1], 0.0);
                    var b0 = map(b[0], b[1], 0.0);
                    var a1 = map(a[0], a[1], spec.LengthMm);
                    var b1 = map(b[0], b[1], spec.LengthMm);
                    ctx.AddLine(a0, b0, WireSegmentKind.Plate, 1.5, false, 2);
                    ctx.AddLine(a1, b1, WireSegmentKind.Plate, 1.5, false, 2);
                    ctx.AddLine(a0, a1, WireSegmentKind.Plate, 1.1, false, 1);
                }

                // 拉伸长度与截面标注
                if (!double.IsInfinity(minU))
                {
                    double midU = (minU + maxU) * 0.5, midV = (minV + maxV) * 0.5;
                    var p0 = map(maxU, midV, 0.0);
                    var p1 = map(maxU, midV, spec.LengthMm);
                    var o0 = map(maxU + Math.Max(30.0, (maxU - minU) * 0.35), midV, 0.0);
                    var o1 = map(maxU + Math.Max(30.0, (maxU - minU) * 0.35), midV, spec.LengthMm);
                    AddGeometrySpanCallout(ctx, "拉伸长度", Math.Abs(spec.LengthMm), "Z", p0, p1, o0, o1);
                }
                return;
            }
            if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Plate);
        }

        // =========================================================================
        // 6. CreateProfileRevolutionOp — 母线、壁厚、直径标注
        // =========================================================================
        private static void AddRevolutionOp(BuildContext ctx, CreateProfileRevolutionOp op)
        {
            var rev = op.Source != null ? op.Source.ProfileRevolution : null;
            var ori = op.Source != null && op.Source.Placement != null ? op.Source.Placement.Origin : null;
            if (rev == null || ori == null || ori.Count < 3 || rev.Axis == null || rev.Axis.Count < 3)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            double axLen = Math.Sqrt(rev.Axis[0] * rev.Axis[0] + rev.Axis[1] * rev.Axis[1] + rev.Axis[2] * rev.Axis[2]);
            if (axLen < 1e-6) return;
            var axis = new WirePoint3(rev.Axis[0] / axLen, rev.Axis[1] / axLen, rev.Axis[2] / axLen);
            WirePoint3 u, v;
            BuildOrthoBasis(axis, out u, out v);
            var o = new WirePoint3(ori[0], ori[1], ori[2]);

            double rBase = rev.RadiusMm;
            double rOut = rBase, rIn = rBase;
            double z0 = 0.0, z1 = 100.0;
            if (rev.Profile != null && rev.Profile.Count > 0)
            {
                rOut = rev.Profile.Max(pt => rBase + pt[0]);
                rIn = rev.Profile.Min(pt => rBase + pt[0]);
                z0 = rev.Profile.Min(pt => pt[1]);
                z1 = rev.Profile.Max(pt => pt[1]);
            }
            double sweep = (rev.SweepDeg > 0 && rev.SweepDeg <= 360.0 ? rev.SweepDeg : 360.0) * Math.PI / 180.0;

            ctx.AddRing(o, axis, u, v, rOut, z0, sweep, 24, WireSegmentKind.Primary, 1.7, false, 3);
            if (Math.Abs(z1 - z0) > 1e-3)
            {
                ctx.AddRing(o, axis, u, v, rOut, z1, sweep, 24, WireSegmentKind.Primary, 1.7, false, 3);
                if (rIn > 1e-3 && Math.Abs(rOut - rIn) > 1.0)
                {
                    ctx.AddRing(o, axis, u, v, rIn, z0, sweep, 20, WireSegmentKind.Secondary, 1.1, true, 1);
                    ctx.AddRing(o, axis, u, v, rIn, z1, sweep, 20, WireSegmentKind.Secondary, 1.1, true, 1);
                }
                for (int k = 0; k < 8; k++)
                {
                    double ang = sweep * k / 8.0;
                    ctx.AddLine(RingPoint(o, axis, u, v, rOut, z0, ang), RingPoint(o, axis, u, v, rOut, z1, ang), WireSegmentKind.Secondary, 1.2, false, 2);
                }
            }

            // 直径与壁厚标注
            AddGeometrySpanCallout(ctx, "外径", rOut * 2.0, "X",
                RingPoint(o, axis, u, v, rOut, z0, Math.PI), RingPoint(o, axis, u, v, rOut, z0, 0.0),
                RingPoint(o, axis, u, v, rOut * 1.2, z0, Math.PI), RingPoint(o, axis, u, v, rOut * 1.2, z0, 0.0));
            if (Math.Abs(rOut - rIn) > 1.0)
            {
                AddGeometryLeaderCallout(ctx, "壁厚", (rOut - rIn).ToString("0.#", CultureInfo.InvariantCulture), "mm", "R",
                    RingPoint(o, axis, u, v, rOut, (z0 + z1) * 0.5, 0.0),
                    RingPoint(o, axis, u, v, rOut * 1.35, (z0 + z1) * 0.5, 0.0));
            }
        }

        // =========================================================================
        // 7. CreateEllipsoidalHeadOp / CreateSphericalCapOp / CreateSphericalJointOp
        // =========================================================================
        private static void AddTankShellOp(BuildContext ctx, CreateTankShellOp op)
        {
            var ori = op.Source?.Placement?.Origin;
            if (ori == null || ori.Count < 3 || op.Courses.Count == 0)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            var o = new WirePoint3(ori[0], ori[1], ori[2]);
            var zAxis = new WirePoint3(0, 0, 1);
            var u = new WirePoint3(1, 0, 0);
            var v = new WirePoint3(0, 1, 0);
            foreach (var c in op.Courses)
            {
                ctx.AddRing(o, zAxis, u, v, c.OuterRadiusMm, c.ZBottomMm, Math.PI * 2.0, 28, WireSegmentKind.Primary, 1.5, false, 3);
                ctx.AddRing(o, zAxis, u, v, c.OuterRadiusMm, c.ZTopMm, Math.PI * 2.0, 28, WireSegmentKind.Primary, 1.5, false, 3);
                ctx.AddRing(o, zAxis, u, v, c.InnerRadiusMm, c.ZTopMm, Math.PI * 2.0, 24, WireSegmentKind.Reference, 1.0, true, 1);
            }
            for (int k = 0; k < 8; k++)
            {
                double ang = Math.PI * 2.0 * k / 8.0;
                foreach (var c in op.Courses)
                {
                    ctx.AddLine(RingPoint(o, zAxis, u, v, c.OuterRadiusMm, c.ZBottomMm, ang),
                                RingPoint(o, zAxis, u, v, c.OuterRadiusMm, c.ZTopMm, ang),
                                WireSegmentKind.Secondary, 1.1, false, 2);
                }
            }
        }

        private static void AddTankSpiralStairOp(BuildContext ctx, CreateTankSpiralStairOp op)
        {
            var ori = op.Source?.Placement?.Origin;
            var s = op.Source?.TankSpiralStair;
            if (ori == null || ori.Count < 3 || s == null)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            double ox = ori[0], oy = ori[1], oz = ori[2];
            double totalH = s.TotalHeightMm;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            double strH = s.StringerHeightMm ?? 200.0;
            double brkDepth = s.BracketDepthMm ?? 450.0;
            int segs = Math.Max(20, (int)Math.Ceiling(op.SweepAngleRad / (Math.PI / 16.0)));
            foreach (var rPair in new[] { Tuple.Create(op.InnerRadiusMm, 0.0), Tuple.Create(op.OuterRadiusMm, 0.0), Tuple.Create(op.InnerRadiusMm, hrH), Tuple.Create(op.OuterRadiusMm, hrH) })
            {
                WirePoint3 prev = default(WirePoint3);
                for (int i = 0; i <= segs; i++)
                {
                    double frac = (double)i / segs;
                    double th = op.StartAngleRad + op.DirectionSign * op.SweepAngleRad * frac;
                    var cur = new WirePoint3(ox + rPair.Item1 * Math.Cos(th), oy + rPair.Item1 * Math.Sin(th), oz + totalH * frac + rPair.Item2);
                    if (i > 0) ctx.AddLine(prev, cur, rPair.Item2 > 0 ? WireSegmentKind.Secondary : WireSegmentKind.Primary, 1.4, false, 2);
                    prev = cur;
                }
            }
            for (int i = 0; i < op.BracketCount; i++)
            {
                double frac = op.BracketCount == 1 ? 0.5 : (double)i / (op.BracketCount - 1);
                double th = op.StartAngleRad + op.DirectionSign * op.SweepAngleRad * frac;
                double zTop = oz + totalH * frac - strH;
                var pTank = new WirePoint3(ox + op.TankRadiusMm * Math.Cos(th), oy + op.TankRadiusMm * Math.Sin(th), zTop);
                var pOut = new WirePoint3(ox + op.OuterRadiusMm * Math.Cos(th), oy + op.OuterRadiusMm * Math.Sin(th), zTop);
                var pBot = new WirePoint3(ox + op.TankRadiusMm * Math.Cos(th), oy + op.TankRadiusMm * Math.Sin(th), zTop - brkDepth);
                ctx.AddLine(pTank, pOut, WireSegmentKind.Secondary, 1.1, false, 2);
                ctx.AddLine(pTank, pBot, WireSegmentKind.Secondary, 1.1, false, 2);
                ctx.AddLine(pBot, pOut, WireSegmentKind.Secondary, 1.1, false, 2);
            }
        }

        private static void AddTankRoofPlatformOp(BuildContext ctx, CreateTankRoofPlatformOp op)
        {
            var ori = op.Source?.Placement?.Origin;
            var s = op.Source?.TankRoofPlatform;
            if (ori == null || ori.Count < 3 || s == null)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            double ox = ori[0], oy = ori[1], oz = ori[2] + op.ElevationMm;
            double hrH = s.HandrailHeightMm ?? 1050.0;
            int segs = Math.Max(16, (int)Math.Ceiling(op.SweepAngleRad / (Math.PI / 18.0)));
            foreach (var spec in new[] { Tuple.Create(op.InnerRadiusMm, 0.0, WireSegmentKind.Primary), Tuple.Create(op.OuterRadiusMm, 0.0, WireSegmentKind.Primary), Tuple.Create(op.OuterRadiusMm, hrH, WireSegmentKind.Secondary) })
            {
                WirePoint3 prev = default(WirePoint3);
                for (int i = 0; i <= segs; i++)
                {
                    double th = op.StartAngleRad + op.SweepAngleRad * i / segs;
                    var cur = new WirePoint3(ox + spec.Item1 * Math.Cos(th), oy + spec.Item1 * Math.Sin(th), oz + spec.Item2);
                    if (i > 0) ctx.AddLine(prev, cur, spec.Item3, 1.4, false, 2);
                    prev = cur;
                }
            }
            for (int i = 0; i < op.RadialBeamCount; i++)
            {
                double frac = op.IsFullRing ? (double)i / op.RadialBeamCount : (op.RadialBeamCount == 1 ? 0.5 : (double)i / (op.RadialBeamCount - 1));
                double th = op.StartAngleRad + op.SweepAngleRad * frac;
                ctx.AddLine(new WirePoint3(ox + op.InnerRadiusMm * Math.Cos(th), oy + op.InnerRadiusMm * Math.Sin(th), oz),
                            new WirePoint3(ox + op.OuterRadiusMm * Math.Cos(th), oy + op.OuterRadiusMm * Math.Sin(th), oz),
                            WireSegmentKind.Primary, 1.3, false, 2);
            }
        }

        private static void AddSaddleSupportOp(BuildContext ctx, CreateSaddleSupportOp op)
        {
            var ori = op.Source?.Placement?.Origin;
            if (ori == null || ori.Count < 3)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            double ox = ori[0], oy = ori[1], oz = ori[2];
            double hw = op.BasePlateWidthMm * 0.5, hl = op.BasePlateLengthMm * 0.5;
            double sw = op.SaddleWidthMm * 0.5;
            // 底板矩形轮廓
            var p1 = new WirePoint3(ox - hw, oy - hl, oz);
            var p2 = new WirePoint3(ox + hw, oy - hl, oz);
            var p3 = new WirePoint3(ox + hw, oy + hl, oz);
            var p4 = new WirePoint3(ox - hw, oy + hl, oz);
            ctx.AddLine(p1, p2, WireSegmentKind.Primary, 1.5, false, 3);
            ctx.AddLine(p2, p3, WireSegmentKind.Primary, 1.5, false, 3);
            ctx.AddLine(p3, p4, WireSegmentKind.Primary, 1.5, false, 3);
            ctx.AddLine(p4, p1, WireSegmentKind.Primary, 1.5, false, 3);
            // 弧顶接触曲线（前后两缘）
            double halfWrap = op.WrapAngleRad * 0.5;
            int segs = 16;
            foreach (double dx in new[] { -sw, sw })
            {
                WirePoint3 prev = default(WirePoint3);
                for (int i = 0; i <= segs; i++)
                {
                    double a = -halfWrap + op.WrapAngleRad * i / segs;
                    double y = op.VesselRadiusMm * Math.Sin(a);
                    double z = op.CenterHeightMm - op.VesselRadiusMm * Math.Cos(a);
                    var cur = new WirePoint3(ox + dx, oy + y, oz + z);
                    if (i > 0) ctx.AddLine(prev, cur, WireSegmentKind.Primary, 1.6, false, 3);
                    prev = cur;
                }
            }
            // 锚栓孔圆圈示意
            var zAxis = new WirePoint3(0, 0, 1);
            var u = new WirePoint3(1, 0, 0);
            var v = new WirePoint3(0, 1, 0);
            foreach (var h in op.AnchorHoles)
            {
                ctx.AddRing(new WirePoint3(ox + h.XMm, oy + h.YMm, oz + op.BasePlateThicknessMm),
                    zAxis, u, v, h.DiameterMm * 0.5, 0.0, Math.PI * 2.0, 12, WireSegmentKind.Reference, 1.0, false, 1);
            }
        }

        private static void AddEllipsoidalHeadOp(BuildContext ctx, CreateEllipsoidalHeadOp op)
        {
            var s = op.Source != null ? op.Source.EllipsoidalHead : null;
            var ori = op.Source != null && op.Source.Placement != null ? op.Source.Placement.Origin : null;
            if (s == null || ori == null || ori.Count < 3 || s.Axis == null || s.Axis.Count < 3)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            double axLen = Math.Sqrt(s.Axis[0] * s.Axis[0] + s.Axis[1] * s.Axis[1] + s.Axis[2] * s.Axis[2]);
            if (axLen < 1e-6) return;
            var axis = new WirePoint3(s.Axis[0] / axLen, s.Axis[1] / axLen, s.Axis[2] / axLen);
            WirePoint3 u, v;
            BuildOrthoBasis(axis, out u, out v);
            var o = new WirePoint3(ori[0], ori[1], ori[2]);
            double r = s.OuterDiameterMm * 0.5;
            double h = s.RiseMm;
            double wallT = GetPositiveDouble(s, new string[] { "WallThicknessMm", "ThicknessMm" }, 0.0);

            ctx.AddRing(o, axis, u, v, r, 0.0, Math.PI * 2.0, 24, WireSegmentKind.Primary, 1.7, false, 3);
            ctx.AddRing(o, axis, u, v, r * Math.Cos(Math.PI * 0.25), h * Math.Sin(Math.PI * 0.25), Math.PI * 2.0, 20, WireSegmentKind.Secondary, 1.1, false, 2);
            if (wallT > 0.5 && r > wallT)
                ctx.AddRing(o, axis, u, v, r - wallT, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Reference, 1.0, true, 1);

            for (int k = 0; k < 6; k++)
            {
                double ang = Math.PI * 2.0 * k / 6.0;
                WirePoint3 prev = RingPoint(o, axis, u, v, r, 0.0, ang);
                for (int i = 1; i <= 8; i++)
                {
                    double t = Math.PI * 0.5 * i / 8.0;
                    WirePoint3 cur = RingPoint(o, axis, u, v, r * Math.Cos(t), h * Math.Sin(t), ang);
                    ctx.AddLine(prev, cur, WireSegmentKind.Secondary, 1.2, false, 2);
                    prev = cur;
                }
            }

            AddGeometrySpanCallout(ctx, "封头直径", s.OuterDiameterMm, "X",
                RingPoint(o, axis, u, v, r, 0, Math.PI), RingPoint(o, axis, u, v, r, 0, 0),
                RingPoint(o, axis, u, v, r, -r * 0.25, Math.PI), RingPoint(o, axis, u, v, r, -r * 0.25, 0));
            AddGeometrySpanCallout(ctx, "封头高度", h, "Z",
                RingPoint(o, axis, u, v, r, 0, 0), RingPoint(o, axis, u, v, r, h, 0),
                RingPoint(o, axis, u, v, r * 1.25, 0, 0), RingPoint(o, axis, u, v, r * 1.25, h, 0));
            if (wallT > 0.5)
                AddGeometryLeaderCallout(ctx, "壁厚", wallT.ToString("0.#", CultureInfo.InvariantCulture), "mm", "R",
                    RingPoint(o, axis, u, v, r, 0, Math.PI * 0.25), RingPoint(o, axis, u, v, r * 1.35, 0, Math.PI * 0.25));
        }

        private static void AddSphericalCapOp(BuildContext ctx, CreateSphericalCapOp op)
        {
            var s = op.Source != null ? op.Source.SphericalCap : null;
            var ori = op.Source != null && op.Source.Placement != null ? op.Source.Placement.Origin : null;
            if (s == null || ori == null || ori.Count < 3)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Secondary);
                return;
            }
            var o = new WirePoint3(ori[0], ori[1], ori[2]);
            var axis = new WirePoint3(0, 0, 1);
            WirePoint3 u, v;
            BuildOrthoBasis(axis, out u, out v);
            double r = s.BaseDiameterMm * 0.5;
            double h = s.RiseMm;
            double wallT = GetPositiveDouble(s, new string[] { "WallThicknessMm", "ThicknessMm" }, 0.0);

            ctx.AddRing(o, axis, u, v, r, 0.0, Math.PI * 2.0, 24, WireSegmentKind.Primary, 1.7, false, 3);
            ctx.AddRing(o, axis, u, v, r * Math.Cos(Math.PI * 0.25), h * Math.Sin(Math.PI * 0.25), Math.PI * 2.0, 20, WireSegmentKind.Secondary, 1.1, false, 2);
            if (wallT > 0.5 && r > wallT)
                ctx.AddRing(o, axis, u, v, r - wallT, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Reference, 1.0, true, 1);

            for (int k = 0; k < 6; k++)
            {
                double ang = Math.PI * 2.0 * k / 6.0;
                WirePoint3 prev = RingPoint(o, axis, u, v, r, 0.0, ang);
                for (int i = 1; i <= 8; i++)
                {
                    double t = Math.PI * 0.5 * i / 8.0;
                    WirePoint3 cur = RingPoint(o, axis, u, v, r * Math.Cos(t), h * Math.Sin(t), ang);
                    ctx.AddLine(prev, cur, WireSegmentKind.Secondary, 1.2, false, 2);
                    prev = cur;
                }
            }

            AddGeometrySpanCallout(ctx, "球冠直径", s.BaseDiameterMm, "X",
                new WirePoint3(o.X - r, o.Y, o.Z), new WirePoint3(o.X + r, o.Y, o.Z),
                new WirePoint3(o.X - r, o.Y - r * 0.3, o.Z), new WirePoint3(o.X + r, o.Y - r * 0.3, o.Z));
            AddGeometrySpanCallout(ctx, "矢高", h, "Z",
                new WirePoint3(o.X + r, o.Y, o.Z), new WirePoint3(o.X + r, o.Y, o.Z + h),
                new WirePoint3(o.X + r * 1.25, o.Y, o.Z), new WirePoint3(o.X + r * 1.25, o.Y, o.Z + h));
        }

        private static void AddSphericalJointOp(BuildContext ctx, CreateSphericalJointOp op)
        {
            var sj = op.Source != null ? op.Source.SphericalJoint : null;
            var oArr = op.Source != null && op.Source.Placement != null ? op.Source.Placement.Origin : null;
            if (sj == null || oArr == null || oArr.Count < 3)
            {
                if (op.Bounds != null) AddBoundsPrism(ctx, op.Bounds, WireSegmentKind.Primary);
                return;
            }
            var o = new WirePoint3(oArr[0], oArr[1], oArr[2]);
            double r = sj.OuterDiameterMm * 0.5;
            double wallT = GetPositiveDouble(sj, new string[] { "WallThicknessMm", "ThicknessMm" }, 0.0);

            ctx.AddRing(o, new WirePoint3(0, 0, 1), new WirePoint3(1, 0, 0), new WirePoint3(0, 1, 0), r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Primary, 1.6, false, 3);
            ctx.AddRing(o, new WirePoint3(1, 0, 0), new WirePoint3(0, 1, 0), new WirePoint3(0, 0, 1), r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Secondary, 1.2, false, 2);
            ctx.AddRing(o, new WirePoint3(0, 1, 0), new WirePoint3(1, 0, 0), new WirePoint3(0, 0, 1), r, 0.0, Math.PI * 2.0, 20, WireSegmentKind.Secondary, 1.2, false, 2);
            if (wallT > 0.5 && r > wallT)
                ctx.AddRing(o, new WirePoint3(0, 0, 1), new WirePoint3(1, 0, 0), new WirePoint3(0, 1, 0), r - wallT, 0.0, Math.PI * 2.0, 16, WireSegmentKind.Reference, 1.0, true, 1);

            AddGeometrySpanCallout(ctx, "球节点外径", sj.OuterDiameterMm, "X",
                new WirePoint3(o.X - r, o.Y, o.Z), new WirePoint3(o.X + r, o.Y, o.Z),
                new WirePoint3(o.X - r, o.Y - r * 0.4, o.Z), new WirePoint3(o.X + r, o.Y - r * 0.4, o.Z));
        }

        // =========================================================================
        // 8. CreateCircularTubePathOp — 螺旋 + 直线段 + 圆弧段全覆盖
        // =========================================================================
        private static void AddCircularTubePathOp(BuildContext ctx, CreateCircularTubePathOp op)
        {
            var tp = op.Source != null ? op.Source.CircularTubePath : null;
            var ori = op.Source != null && op.Source.Placement != null ? op.Source.Placement.Origin : null;
            double ox = (ori != null && ori.Count >= 3) ? ori[0] : 0.0;
            double oy = (ori != null && ori.Count >= 3) ? ori[1] : 0.0;
            double oz = (ori != null && ori.Count >= 3) ? ori[2] : 0.0;
            double tubeR = GetPositiveDouble(tp, new string[] { "OuterDiameterMm", "DiameterMm", "PipeDiameterMm" }, 60.0) * 0.5;
            bool drew = false;

            if (tp != null)
            {
                // 分支 A：螺旋路径
                if (tp.HelixRadiusMm.HasValue && tp.HelixRadiusMm.Value > 0 && tp.HelixSweepDeg.HasValue)
                {
                    double r = tp.HelixRadiusMm.Value;
                    double rise = tp.HelixRiseMm ?? 0.0;
                    double sweep = tp.HelixSweepDeg.Value * Math.PI / 180.0;
                    int segs = 28;
                    WirePoint3 prev = new WirePoint3(ox + r, oy, oz);
                    WirePoint3 prevUp = new WirePoint3(ox + r, oy, oz + tubeR);
                    for (int i = 1; i <= segs; i++)
                    {
                        double t = (double)i / segs;
                        double cx = ox + r * Math.Cos(sweep * t);
                        double cy = oy + r * Math.Sin(sweep * t);
                        double cz = oz + rise * t;
                        var cur = new WirePoint3(cx, cy, cz);
                        var curUp = new WirePoint3(cx, cy, cz + tubeR);
                        ctx.AddLine(prev, cur, WireSegmentKind.Primary, 1.7, false, 3);
                        ctx.AddLine(prevUp, curUp, WireSegmentKind.Secondary, 1.0, false, 2);
                        prev = cur;
                        prevUp = curUp;
                    }
                    drew = true;
                }

                // 分支 B：分段路径集合（Segments / PathSegments / Items，支持直线与圆弧段）
                object segListObj = GetPropValue(tp, "Segments") ?? GetPropValue(tp, "PathSegments") ?? GetPropValue(tp, "Items");
                var segEnum = segListObj as IEnumerable;
                if (segEnum != null && !(segListObj is string))
                {
                    foreach (var seg in segEnum)
                    {
                        if (seg == null) continue;
                        if (DrawTubeSegmentObject(ctx, seg, ox, oy, oz, tubeR))
                            drew = true;
                    }
                }

                // 分支 C：点列（Points / Waypoints / PathPoints）
                object ptsObj = GetPropValue(tp, "Points") ?? GetPropValue(tp, "Waypoints") ?? GetPropValue(tp, "PathPoints");
                var pts = ExtractPointList(ptsObj, ox, oy, oz);
                if (pts.Count >= 2)
                {
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        DrawTubeStraightSegment(ctx, pts[i], pts[i + 1], tubeR);
                    }
                    drew = true;
                }

                // 分支 D：直接挂载在 CircularTubePath 上的单圆弧或单直线属性
                if (!drew)
                {
                    if (DrawTubeSegmentObject(ctx, tp, ox, oy, oz, tubeR))
                        drew = true;
                }
            }

            // 兜底：若有 Bounds，沿主轴画圆管直段（端面圆环 + 4 条母线，非立方体）
            if (!drew && op.Bounds != null && op.Bounds.Length == 2 && op.Bounds[0] != null && op.Bounds[1] != null)
            {
                double x0 = op.Bounds[0][0], y0 = op.Bounds[0][1], z0 = op.Bounds[0][2];
                double x1 = op.Bounds[1][0], y1 = op.Bounds[1][1], z1 = op.Bounds[1][2];
                double dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
                double xm = (x0 + x1) * 0.5, ym = (y0 + y1) * 0.5, zm = (z0 + z1) * 0.5;
                if (dx >= dy && dx >= dz)
                    DrawTubeStraightSegment(ctx, new WirePoint3(x0, ym, zm), new WirePoint3(x1, ym, zm), Math.Max(10.0, Math.Min(dy, dz) * 0.5));
                else if (dy >= dx && dy >= dz)
                    DrawTubeStraightSegment(ctx, new WirePoint3(xm, y0, zm), new WirePoint3(xm, y1, zm), Math.Max(10.0, Math.Min(dx, dz) * 0.5));
                else
                    DrawTubeStraightSegment(ctx, new WirePoint3(xm, ym, z0), new WirePoint3(xm, ym, z1), Math.Max(10.0, Math.Min(dx, dy) * 0.5));
                drew = true;
            }

            if (!drew)
            {
                DrawTubeStraightSegment(ctx, new WirePoint3(ox, oy, oz), new WirePoint3(ox + 1000.0, oy, oz), tubeR);
            }
        }

        private static bool DrawTubeSegmentObject(BuildContext ctx, object seg, double ox, double oy, double oz, double tubeR)
        {
            string kind = (GetStringProp(seg, "Kind") ?? GetStringProp(seg, "Type") ?? GetStringProp(seg, "SegmentType") ?? string.Empty).ToLowerInvariant();
            double? arcR = GetNullableDouble(seg, new string[] { "ArcRadiusMm", "RadiusMm", "BendRadiusMm", "Radius" });
            double? arcSweep = GetNullableDouble(seg, new string[] { "ArcSweepDeg", "SweepDeg", "AngleDeg" });

            // 圆弧段
            if (kind.IndexOf("arc", StringComparison.OrdinalIgnoreCase) >= 0 || (arcR.HasValue && arcR.Value > 0 && arcSweep.HasValue && Math.Abs(arcSweep.Value) > 1e-3))
            {
                double r = arcR.HasValue && arcR.Value > 0 ? arcR.Value : 300.0;
                double sweepRad = (arcSweep ?? 90.0) * Math.PI / 180.0;
                double startRad = (GetNullableDouble(seg, new string[] { "StartAngleDeg", "ArcStartDeg" }) ?? 0.0) * Math.PI / 180.0;
                var center = ExtractPoint3Prop(seg, new string[] { "Center", "ArcCenter" }, ox, oy, oz) ?? new WirePoint3(ox, oy, oz);
                var normal = ExtractVector3Prop(seg, new string[] { "Normal", "Axis", "ArcNormal" }) ?? new WirePoint3(0, 0, 1);
                WirePoint3 u, v;
                BuildOrthoBasis(NormalizeVec(new double[] { normal.X, normal.Y, normal.Z }, new WirePoint3(0, 0, 1)), out u, out v);

                int steps = 16;
                WirePoint3 prevC = null, prevOut = null, prevIn = null;
                for (int i = 0; i <= steps; i++)
                {
                    double ang = startRad + sweepRad * i / steps;
                    var pC = RingPoint(center, normal, u, v, r, 0.0, ang);
                    var pO = RingPoint(center, normal, u, v, r + tubeR, 0.0, ang);
                    var pI = RingPoint(center, normal, u, v, Math.Max(1.0, r - tubeR), 0.0, ang);
                    if (prevC != null)
                    {
                        ctx.AddLine(prevC, pC, WireSegmentKind.Reference, 1.0, true, 1);
                        ctx.AddLine(prevOut, pO, WireSegmentKind.Primary, 1.7, false, 3);
                        ctx.AddLine(prevIn, pI, WireSegmentKind.Primary, 1.7, false, 3);
                    }
                    prevC = pC; prevOut = pO; prevIn = pI;
                }
                return true;
            }

            // 直线段
            var pStart = ExtractPoint3Prop(seg, new string[] { "Start", "StartPoint", "From", "P0" }, ox, oy, oz);
            var pEnd = ExtractPoint3Prop(seg, new string[] { "End", "EndPoint", "To", "P1" }, ox, oy, oz);
            if (pStart != null && pEnd != null)
            {
                DrawTubeStraightSegment(ctx, pStart, pEnd, tubeR);
                return true;
            }

            double? lineLen = GetNullableDouble(seg, new string[] { "LengthMm", "LineLengthMm", "Length", "SpanMm" });
            if (lineLen.HasValue && lineLen.Value > 1.0)
            {
                var dir = ExtractVector3Prop(seg, new string[] { "Direction", "Axis" }) ?? new WirePoint3(1, 0, 0);
                dir = NormalizeVec(new double[] { dir.X, dir.Y, dir.Z }, new WirePoint3(1, 0, 0));
                DrawTubeStraightSegment(ctx, new WirePoint3(ox, oy, oz),
                    new WirePoint3(ox + dir.X * lineLen.Value, oy + dir.Y * lineLen.Value, oz + dir.Z * lineLen.Value), tubeR);
                return true;
            }

            return false;
        }

        private static void DrawTubeStraightSegment(BuildContext ctx, WirePoint3 a, WirePoint3 b, double radius)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-3) return;
            var axis = new WirePoint3(dx / len, dy / len, dz / len);
            WirePoint3 u, v;
            BuildOrthoBasis(axis, out u, out v);
            double r = Math.Max(4.0, radius);

            ctx.AddLine(a, b, WireSegmentKind.Reference, 1.0, true, 1);
            ctx.AddRing(a, axis, u, v, r, 0.0, Math.PI * 2.0, 12, WireSegmentKind.Primary, 1.4, false, 2);
            ctx.AddRing(b, axis, u, v, r, 0.0, Math.PI * 2.0, 12, WireSegmentKind.Primary, 1.4, false, 2);
            for (int k = 0; k < 4; k++)
            {
                double ang = Math.PI * 0.5 * k;
                ctx.AddLine(RingPoint(a, axis, u, v, r, 0.0, ang), RingPoint(b, axis, u, v, r, 0.0, ang), WireSegmentKind.Primary, 1.6, false, 3);
            }
        }

        // =========================================================================
        // 9. CreateWeldedGratingOp — 按 Bounds 与格栅参数画栅格线与包边
        // =========================================================================
        private static void AddWeldedGratingOp(BuildContext ctx, CreateWeldedGratingOp op)
        {
            double x0 = 0.0, y0 = 0.0, z0 = 0.0, x1 = 1000.0, y1 = 1000.0, z1 = 32.0;
            if (op.Bounds != null && op.Bounds.Length == 2 && op.Bounds[0] != null && op.Bounds[1] != null)
            {
                x0 = op.Bounds[0][0]; y0 = op.Bounds[0][1]; z0 = op.Bounds[0][2];
                x1 = op.Bounds[1][0]; y1 = op.Bounds[1][1]; z1 = op.Bounds[1][2];
            }
            else
            {
                object src = GetPropValue(op, "Source");
                object panel = GetPropValue(src, "WeldedGratingPanel");
                double w = GetPositiveDouble(panel, new string[] { "WidthMm", "GratingWidthMm" }, 1000.0);
                double l = GetPositiveDouble(panel, new string[] { "LengthMm", "GratingLengthMm" }, 1000.0);
                double t = GetPositiveDouble(panel, new string[] { "ThicknessMm", "BearingBarHeightMm" }, 32.0);
                x1 = x0 + l; y1 = y0 + w; z1 = z0 + t;
            }
            double pitchX = Math.Max(40.0, (x1 - x0) / 10.0);
            double pitchY = Math.Max(40.0, (y1 - y0) / 10.0);
            DrawGratingPanel(ctx, x0, y0, z0, x1, y1, z1, pitchX, pitchY);
        }

        private static void DrawGratingPanel(BuildContext ctx, double x0, double y0, double z0, double x1, double y1, double z1, double pitchX, double pitchY)
        {
            double dx = Math.Max(10.0, x1 - x0);
            double dy = Math.Max(10.0, y1 - y0);
            double dz = Math.Max(4.0, z1 - z0);

            // 包边扁钢上下框与四角竖棱
            ctx.AddBox(x0, y0, z0, x0 + dx, y0 + dy, z0 + dz, WireSegmentKind.Primary, 1.5, false, 2);

            // 承载扁钢（沿 X 方向，按 Y 间距排列）
            int nx = Math.Max(3, Math.Min(16, (int)Math.Round(dx / Math.Max(20.0, pitchX))));
            int ny = Math.Max(3, Math.Min(16, (int)Math.Round(dy / Math.Max(20.0, pitchY))));
            for (int i = 1; i < nx; i++)
            {
                double x = x0 + dx * i / nx;
                ctx.AddLine(x, y0, z0 + dz, x, y0 + dy, z0 + dz, WireSegmentKind.Grating, 1.0, false, 1);
            }
            for (int j = 1; j < ny; j++)
            {
                double y = y0 + dy * j / ny;
                ctx.AddLine(x0, y, z0 + dz, x0 + dx, y, z0 + dz, WireSegmentKind.Grating, 1.0, false, 1);
            }
        }

        // =========================================================================
        // 10. CreateClippedSteelStockOp — 型钢本体 + 端部斜切口示意
        // =========================================================================
        private static void AddClippedSteelStockOp(BuildContext ctx, CreateClippedSteelStockOp op)
        {
            var s = op.Source != null ? op.Source.ClippedSteelStock : null;
            var p = op.Source != null ? op.Source.Placement : null;
            double ox = (p != null && p.Origin != null && p.Origin.Count >= 3) ? p.Origin[0] : 0.0;
            double oy = (p != null && p.Origin != null && p.Origin.Count >= 3) ? p.Origin[1] : 0.0;
            double oz = (p != null && p.Origin != null && p.Origin.Count >= 3) ? p.Origin[2] : 0.0;
            double rotDeg = (p != null && p.RotationDeg.HasValue) ? p.RotationDeg.Value : 0.0;

            double span = s != null && s.SpanMm > 0 ? s.SpanMm : 2000.0;
            double dz = (s != null && s.DeltaZMm.HasValue) ? s.DeltaZMm.Value : 0.0;
            double rollDeg = (s != null && s.SectionRollDeg.HasValue) ? s.SectionRollDeg.Value : 0.0;
            double secH = op.Section != null && op.Section.H > 0 ? op.Section.H : 160.0;
            double secB = op.Section != null && op.Section.B > 0 ? op.Section.B : 63.0;

            DrawLinearMember(ctx, ox, oy, oz, span, dz, rotDeg, rollDeg, secH, secB, 0.0, 0.0, 0.0, 0.0);

            // 示意每个保留/截断切口平面（ClipPlanes）
            if (s != null && s.ClipPlanes != null && s.ClipPlanes.Count > 0)
            {
                double rad = rotDeg * Math.PI / 180.0;
                double cr = Math.Cos(rad), sr = Math.Sin(rad);
                double cutSize = Math.Max(secH, secB) * 0.75;
                foreach (var plane in s.ClipPlanes)
                {
                    if (plane == null || plane.Point == null || plane.Point.Count < 3 || plane.Normal == null || plane.Normal.Count < 3)
                        continue;
                    double lx = plane.Point[0], ly = plane.Point[1], lz = plane.Point[2];
                    var worldPt = new WirePoint3(ox + lx * cr - ly * sr, oy + lx * sr + ly * cr, oz + lz);
                    double nx = plane.Normal[0] * cr - plane.Normal[1] * sr;
                    double ny = plane.Normal[0] * sr + plane.Normal[1] * cr;
                    double nz = plane.Normal[2];
                    var n = NormalizeVec(new double[] { nx, ny, nz }, new WirePoint3(1, 0, 0));
                    WirePoint3 u, v;
                    BuildOrthoBasis(n, out u, out v);

                    var c0 = new WirePoint3(worldPt.X - u.X * cutSize - v.X * cutSize, worldPt.Y - u.Y * cutSize - v.Y * cutSize, worldPt.Z - u.Z * cutSize - v.Z * cutSize);
                    var c1 = new WirePoint3(worldPt.X + u.X * cutSize - v.X * cutSize, worldPt.Y + u.Y * cutSize - v.Y * cutSize, worldPt.Z + u.Z * cutSize - v.Z * cutSize);
                    var c2 = new WirePoint3(worldPt.X + u.X * cutSize + v.X * cutSize, worldPt.Y + u.Y * cutSize + v.Y * cutSize, worldPt.Z + u.Z * cutSize + v.Z * cutSize);
                    var c3 = new WirePoint3(worldPt.X - u.X * cutSize + v.X * cutSize, worldPt.Y - u.Y * cutSize + v.Y * cutSize, worldPt.Z - u.Z * cutSize + v.Z * cutSize);
                    ctx.AddLine(c0, c1, WireSegmentKind.CutPlane, 1.4, true, 3);
                    ctx.AddLine(c1, c2, WireSegmentKind.CutPlane, 1.4, true, 3);
                    ctx.AddLine(c2, c3, WireSegmentKind.CutPlane, 1.4, true, 3);
                    ctx.AddLine(c3, c0, WireSegmentKind.CutPlane, 1.4, true, 3);
                    ctx.AddLine(c0, c2, WireSegmentKind.CutPlane, 1.1, true, 3);
                }
            }
        }

        // =========================================================================
        // 11. AssignAssemblyGroupOp — 编组虚线框与编号标注
        // =========================================================================
        private static void AddAssignAssemblyGroupOp(BuildContext ctx, AssignAssemblyGroupOp op)
        {
            var gb = new WireBounds3();
            if (op.MemberNodeIds != null)
            {
                foreach (var nid in op.MemberNodeIds)
                {
                    if (!string.IsNullOrWhiteSpace(nid) && ctx.NodeBounds.TryGetValue(nid, out var nb) && nb.IsValid)
                        gb.ExpandBounds(nb);
                }
            }
            if (!gb.IsValid)
            {
                if (ctx.Model.Bounds.IsValid)
                    gb.ExpandBounds(ctx.Model.Bounds);
                else
                {
                    gb.Expand(new WirePoint3(0, 0, 0));
                    gb.Expand(new WirePoint3(1000, 1000, 1000));
                }
            }

            double pad = Math.Max(40.0, Math.Max(gb.SizeX, Math.Max(gb.SizeY, gb.SizeZ)) * 0.05);
            ctx.AddBox(gb.Min.X - pad, gb.Min.Y - pad, gb.Min.Z - pad,
                gb.Max.X + pad, gb.Max.Y + pad, gb.Max.Z + pad,
                WireSegmentKind.GroupBounds, 1.2, true, 0);

            string grpName = !string.IsNullOrWhiteSpace(op.GroupName) ? op.GroupName.Trim() : (op.OpId ?? "编组");
            AddGeometryLeaderCallout(ctx, "编组", grpName, string.Empty, "S",
                new WirePoint3(gb.Max.X + pad, gb.Max.Y + pad, gb.Max.Z + pad),
                new WirePoint3(gb.Max.X + pad * 2.8, gb.Max.Y + pad * 1.8, gb.Max.Z + pad * 2.0));
        }

        // =========================================================================
        // 几何与辅助工具方法
        // =========================================================================
        private static void AddBoundsPrism(BuildContext ctx, double[][] bounds, WireSegmentKind kind)
        {
            if (bounds == null || bounds.Length < 2 || bounds[0] == null || bounds[0].Length < 3 || bounds[1] == null || bounds[1].Length < 3)
                return;
            double x0 = bounds[0][0], y0 = bounds[0][1], z0 = bounds[0][2];
            double x1 = bounds[1][0], y1 = bounds[1][1], z1 = bounds[1][2];
            ctx.AddBox(x0, y0, z0, x1, y1, z1, kind, 1.4, false, 1);
            ctx.AddLine(x0, y0, z0, x1, y1, z1, WireSegmentKind.Reference, 0.9, true, 1);
        }

        private static void AddGeometrySpanCallout(BuildContext ctx, string label, double mm, string axis,
            WirePoint3 a, WirePoint3 b, WirePoint3 oa, WirePoint3 ob)
        {
            if (mm <= 1.0) return;
            ctx.GeometryCallouts.Add(new DimCallout
            {
                NodeId = ctx.CurrentNodeId ?? string.Empty,
                AffectedNodeIds = string.IsNullOrEmpty(ctx.CurrentNodeId) ? new List<string>() : new List<string> { ctx.CurrentNodeId },
                ParameterName = string.Empty,
                Target = axis,
                Label = label,
                ValueText = mm.ToString("0.#", CultureInfo.InvariantCulture),
                Unit = "mm",
                Axis = axis,
                AffectedCount = 1,
                AnchorPoint = ctx.TransformPoint(a),
                AnchorEndPoint = ctx.TransformPoint(b),
                OffsetPoint = ctx.TransformPoint(oa),
                OffsetEndPoint = ctx.TransformPoint(ob),
                IsDimensionSpan = true,
                IsHighlighted = false
            });
        }

        private static void AddGeometryLeaderCallout(BuildContext ctx, string label, string valueText, string unit, string axis,
            WirePoint3 anchor, WirePoint3 offset)
        {
            ctx.GeometryCallouts.Add(new DimCallout
            {
                NodeId = ctx.CurrentNodeId ?? string.Empty,
                AffectedNodeIds = string.IsNullOrEmpty(ctx.CurrentNodeId) ? new List<string>() : new List<string> { ctx.CurrentNodeId },
                ParameterName = string.Empty,
                Target = axis,
                Label = label,
                ValueText = valueText,
                Unit = unit,
                Axis = axis,
                AffectedCount = 1,
                AnchorPoint = ctx.TransformPoint(anchor),
                OffsetPoint = ctx.TransformPoint(offset),
                IsDimensionSpan = false,
                IsHighlighted = false
            });
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void ParseSectionDims(string sectionName, out double h, out double b, double defH, double defB)
        {
            h = defH;
            b = defB;
            if (string.IsNullOrWhiteSpace(sectionName)) return;
            string trimmed = sectionName.Trim();
            // 识别美标/国标钢筋型号 RE<N>（如 RE6_A706 -> #6 钢筋直径 6/8" = 19.05mm），避免将牌号数字误判为截面宽
            var rebarMatch = Regex.Match(trimmed, @"^RE(\d+)(?:_|$)", RegexOptions.IgnoreCase);
            if (rebarMatch.Success)
            {
                int barNo;
                if (int.TryParse(rebarMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out barNo) && barNo > 0)
                {
                    double dia = barNo * 25.4 / 8.0;
                    h = dia;
                    b = dia;
                    return;
                }
            }
            // 去掉下划线后的钢号/材质后缀（如 _A706 / _Q355B）再解析几何尺寸
            int underIdx = trimmed.IndexOf('_');
            string dimPart = underIdx > 0 ? trimmed.Substring(0, underIdx) : trimmed;
            var matches = Regex.Matches(dimPart, @"\d+(?:\.\d+)?");
            if (matches.Count >= 2)
            {
                double v0, v1;
                if (double.TryParse(matches[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v0) &&
                    double.TryParse(matches[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v1))
                {
                    if (v0 > 0) h = v0;
                    if (v1 > 0) b = v1;
                    return;
                }
            }
            if (matches.Count == 1)
            {
                double v0;
                if (double.TryParse(matches[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v0) && v0 > 0)
                {
                    h = v0;
                    b = v0;
                }
            }
        }

        private static List<double> ParseSpacingList(string text)
        {
            var list = new List<double>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            string[] tokens = text.Split(new char[] { ',', ';', ' ', '\t', '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in tokens)
            {
                string tok = raw.Trim();
                int mulIdx = tok.IndexOf('@');
                if (mulIdx < 0) mulIdx = tok.IndexOf('*');
                if (mulIdx < 0) mulIdx = tok.IndexOf('x');
                if (mulIdx < 0) mulIdx = tok.IndexOf('X');
                if (mulIdx > 0 && mulIdx < tok.Length - 1)
                {
                    int cnt;
                    double val;
                    if (int.TryParse(tok.Substring(0, mulIdx), NumberStyles.Integer, CultureInfo.InvariantCulture, out cnt) &&
                        double.TryParse(tok.Substring(mulIdx + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out val) &&
                        cnt > 0 && cnt <= 30 && val > 0)
                    {
                        for (int k = 0; k < cnt; k++) list.Add(val);
                        continue;
                    }
                }
                double single;
                if (double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out single) && single > 0)
                    list.Add(single);
            }
            return list;
        }

        private static List<double[]> ParseContourPoints(string serialized, out bool isXzPlane)
        {
            isXzPlane = false;
            var pts = new List<double[]>();
            if (string.IsNullOrWhiteSpace(serialized)) return pts;

            // 仅取 '|' 之前的外轮廓（'|' 之后为孔洞/开孔特征）
            string outer = serialized;
            int pipeIdx = outer.IndexOf('|');
            if (pipeIdx >= 0)
                outer = outer.Substring(0, pipeIdx);
            outer = outer.Trim();
            if (string.IsNullOrEmpty(outer)) return pts;

            if (outer.StartsWith("XZ:", StringComparison.OrdinalIgnoreCase))
            {
                isXzPlane = true;
                outer = outer.Substring(3).Trim();
            }

            string[] tokens = outer.Split(new char[] { ';', (char)10 }, StringSplitOptions.RemoveEmptyEntries);
            for (int ti = 0; ti < tokens.Length; ti++)
            {
                if (pts.Count >= 2048) break;
                string tok = tokens[ti].Trim();
                if (string.IsNullOrEmpty(tok)) continue;

                if (tok.StartsWith("A:", StringComparison.OrdinalIgnoreCase))
                {
                    string[] ap = tok.Substring(2).Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (ap.Length < 5) continue;
                    double cx, cy, r, startDeg, sweepDeg;
                    if (!double.TryParse(ap[0], NumberStyles.Float, CultureInfo.InvariantCulture, out cx) ||
                        !double.TryParse(ap[1], NumberStyles.Float, CultureInfo.InvariantCulture, out cy) ||
                        !double.TryParse(ap[2], NumberStyles.Float, CultureInfo.InvariantCulture, out r) ||
                        !double.TryParse(ap[3], NumberStyles.Float, CultureInfo.InvariantCulture, out startDeg) ||
                        !double.TryParse(ap[4], NumberStyles.Float, CultureInfo.InvariantCulture, out sweepDeg))
                        continue;

                    if (Math.Abs(cx) > 1e6 || Math.Abs(cy) > 1e6 || r < 0.1 || r > 1e6) continue;
                    if (Math.Abs(startDeg) > 360.0 || Math.Abs(sweepDeg) < 1e-6 || Math.Abs(sweepDeg) >= 360.0) continue;

                    double tol = Math.Min(0.05, r * 0.5);
                    double ratio = Math.Max(-1.0, Math.Min(1.0, 1.0 - tol / r));
                    double step = ratio < 1.0 ? 2.0 * Math.Acos(ratio) : (10.0 * Math.PI / 180.0);
                    int nByDeg = (int)Math.Ceiling(Math.Abs(sweepDeg) / 10.0);
                    int nBySag = (int)Math.Ceiling((Math.Abs(sweepDeg) * Math.PI / 180.0) / Math.Max(step, 1e-4));
                    int nArc = Math.Max(1, Math.Min(128, Math.Max(nByDeg, nBySag)));

                    for (int ai = 0; ai <= nArc; ai++)
                    {
                        if (pts.Count >= 2048) break;
                        double ang = (startDeg + sweepDeg * ai / nArc) * Math.PI / 180.0;
                        double px = cx + r * Math.Cos(ang);
                        double py = cy + r * Math.Sin(ang);
                        if (pts.Count > 0)
                        {
                            var prev = pts[pts.Count - 1];
                            double dx = px - prev[0], dy = py - prev[1];
                            if (dx * dx + dy * dy <= 1e-12) continue;
                        }
                        pts.Add(new double[] { px, py });
                    }
                }
                else
                {
                    string[] xy = tok.Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (xy.Length < 2) continue;
                    double x, y;
                    if (!double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                        !double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                        continue;
                    if (Math.Abs(x) > 1e6 || Math.Abs(y) > 1e6) continue;
                    if (pts.Count > 0)
                    {
                        var prev = pts[pts.Count - 1];
                        double dx = x - prev[0], dy = y - prev[1];
                        if (dx * dx + dy * dy <= 1e-16) continue;
                    }
                    pts.Add(new double[] { x, y });
                }
            }

            if (pts.Count >= 2)
            {
                var first = pts[0];
                var last = pts[pts.Count - 1];
                double dx = last[0] - first[0], dy = last[1] - first[1];
                if (dx * dx + dy * dy <= 1e-16)
                    pts.RemoveAt(pts.Count - 1);
            }

            return pts;
        }

        private static List<double> ExtractAxisPositions(object gridParams, bool isX)
        {
            var spacings = new List<double>();
            if (gridParams != null)
            {
                string[] listNames = isX
                    ? new string[] { "XSpacings", "SpacingsX", "XBaySpacings", "BaysX", "SpansX" }
                    : new string[] { "YSpacings", "SpacingsY", "YBaySpacings", "BaysY", "SpansY" };
                for (int i = 0; i < listNames.Length; i++)
                {
                    object val = GetPropValue(gridParams, listNames[i]);
                    if (val is string str)
                    {
                        spacings = ParseSpacingList(str);
                        if (spacings.Count > 0) break;
                    }
                    else if (val is IEnumerable en)
                    {
                        foreach (var elem in en)
                        {
                            double d;
                            if (TryToDouble(elem, out d) && d > 0) spacings.Add(d);
                        }
                        if (spacings.Count > 0) break;
                    }
                }

                if (spacings.Count == 0)
                {
                    string[] textNames = isX
                        ? new string[] { "XSpacingsText", "BaysXText", "XBayText" }
                        : new string[] { "YSpacingsText", "BaysYText", "YBayText" };
                    for (int i = 0; i < textNames.Length; i++)
                    {
                        string t = GetStringProp(gridParams, textNames[i]);
                        spacings = ParseSpacingList(t);
                        if (spacings.Count > 0) break;
                    }
                }
            }

            if (spacings.Count == 0)
            {
                spacings = isX
                    ? new List<double> { 6000.0, 6000.0, 6000.0 }
                    : new List<double> { 6000.0, 6000.0 };
            }

            var coords = new List<double> { 0.0 };
            double acc = 0.0;
            foreach (double sp in spacings)
            {
                acc += sp;
                coords.Add(acc);
            }
            return coords;
        }

        private static void ExtractOrigin(object obj, ref double ox, ref double oy, ref double oz)
        {
            if (obj == null) return;
            object ori = GetPropValue(obj, "Origin") ?? GetPropValue(obj, "BasePoint");
            if (ori != null)
            {
                double? x = GetNullableDouble(ori, new string[] { "X" });
                double? y = GetNullableDouble(ori, new string[] { "Y" });
                double? z = GetNullableDouble(ori, new string[] { "Z" });
                if (x.HasValue) ox = x.Value;
                if (y.HasValue) oy = y.Value;
                if (z.HasValue) oz = z.Value;
            }
            double? elev = GetNullableDouble(obj, new string[] { "Elevation", "OriginZ", "Z" });
            if (elev.HasValue) oz = elev.Value;
        }

        private static List<WirePoint3> ExtractPointList(object listObj, double ox, double oy, double oz)
        {
            var res = new List<WirePoint3>();
            var en = listObj as IEnumerable;
            if (en == null || listObj is string) return res;
            foreach (var item in en)
            {
                var p = ConvertToPoint3(item, ox, oy, oz);
                if (p != null) res.Add(p);
            }
            return res;
        }

        private static WirePoint3 ExtractPoint3Prop(object obj, string[] names, double ox, double oy, double oz)
        {
            for (int i = 0; i < names.Length; i++)
            {
                object v = GetPropValue(obj, names[i]);
                if (v != null)
                {
                    var p = ConvertToPoint3(v, ox, oy, oz);
                    if (p != null) return p;
                }
            }
            return null;
        }

        private static WirePoint3 ExtractVector3Prop(object obj, string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                object v = GetPropValue(obj, names[i]);
                if (v != null)
                {
                    var p = ConvertToPoint3(v, 0.0, 0.0, 0.0);
                    if (p != null) return p;
                }
            }
            return null;
        }

        private static WirePoint3 ConvertToPoint3(object v, double ox, double oy, double oz)
        {
            if (v == null) return null;
            if (v is IList list && list.Count >= 3)
            {
                double x, y, z;
                if (TryToDouble(list[0], out x) && TryToDouble(list[1], out y) && TryToDouble(list[2], out z))
                    return new WirePoint3(ox + x, oy + y, oz + z);
            }
            double? px = GetNullableDouble(v, new string[] { "X" });
            double? py = GetNullableDouble(v, new string[] { "Y" });
            double? pz = GetNullableDouble(v, new string[] { "Z" });
            if (px.HasValue && py.HasValue)
                return new WirePoint3(ox + px.Value, oy + py.Value, oz + (pz ?? 0.0));
            return null;
        }

        private static object GetPropValue(object obj, string propName)
        {
            if (obj == null || string.IsNullOrEmpty(propName)) return null;
            try
            {
                var pi = obj.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                return pi != null && pi.GetIndexParameters().Length == 0 ? pi.GetValue(obj, null) : null;
            }
            catch
            {
                return null;
            }
        }

        private static string GetStringProp(object obj, string propName)
        {
            object v = GetPropValue(obj, propName);
            return v != null ? v.ToString() : null;
        }

        private static double? GetNullableDouble(object obj, string[] propNames)
        {
            if (obj == null) return null;
            for (int i = 0; i < propNames.Length; i++)
            {
                object v = GetPropValue(obj, propNames[i]);
                double d;
                if (TryToDouble(v, out d)) return d;
            }
            return null;
        }

        private static double GetPositiveDouble(object obj, string[] propNames, double fallback)
        {
            double? d = GetNullableDouble(obj, propNames);
            return d.HasValue && d.Value > 0 ? d.Value : fallback;
        }

        private static bool TryToDouble(object v, out double result)
        {
            result = 0.0;
            if (v == null) return false;
            if (v is double d) { result = d; return !double.IsNaN(d) && !double.IsInfinity(d); }
            if (v is float f) { result = f; return !float.IsNaN(f) && !float.IsInfinity(f); }
            if (v is int i) { result = i; return true; }
            if (v is long l) { result = l; return true; }
            if (v is decimal m) { result = (double)m; return true; }
            return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                && !double.IsNaN(result) && !double.IsInfinity(result);
        }

        private static WirePoint3 NormalizeVec(double[] arr, WirePoint3 fallback)
        {
            if (arr == null || arr.Length < 3) return fallback;
            double l = Math.Sqrt(arr[0] * arr[0] + arr[1] * arr[1] + arr[2] * arr[2]);
            if (l < 1e-6 || double.IsNaN(l) || double.IsInfinity(l)) return fallback;
            return new WirePoint3(arr[0] / l, arr[1] / l, arr[2] / l);
        }

        private static WirePoint3 Cross(WirePoint3 a, WirePoint3 b)
        {
            return new WirePoint3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        private static void BuildOrthoBasis(WirePoint3 axis, out WirePoint3 u, out WirePoint3 v)
        {
            WirePoint3 refV = Math.Abs(axis.Z) < 0.9 ? new WirePoint3(0, 0, 1) : new WirePoint3(1, 0, 0);
            u = Cross(axis, refV);
            double ul = Math.Sqrt(u.X * u.X + u.Y * u.Y + u.Z * u.Z);
            if (ul < 1e-6) { u = new WirePoint3(1, 0, 0); ul = 1.0; }
            u = new WirePoint3(u.X / ul, u.Y / ul, u.Z / ul);
            v = Cross(axis, u);
        }

        private static WirePoint3 RingPoint(WirePoint3 o, WirePoint3 axis, WirePoint3 u, WirePoint3 v, double r, double axial, double ang)
        {
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            return new WirePoint3(
                o.X + axis.X * axial + (u.X * ca + v.X * sa) * r,
                o.Y + axis.Y * axial + (u.Y * ca + v.Y * sa) * r,
                o.Z + axis.Z * axial + (u.Z * ca + v.Z * sa) * r);
        }
    }

    /// <summary>
    /// 零外部依赖的 WireframeModel JSON 编解码器（完全兼容 net48 与 net8.0-windows）。
    /// </summary>
    internal static class WireframeJsonCodec
    {
        public static string Serialize(WireframeModel m)
        {
            if (m == null) return "null";
            var sb = new StringBuilder(4096);
            sb.Append('{');
            WriteProp(sb, "title", m.Title, true);
            sb.Append(",\"memberCount\":").Append(m.MemberCount.ToString(CultureInfo.InvariantCulture));

            sb.Append(",\"bounds\":{");
            sb.Append("\"isValid\":").Append(m.Bounds != null && m.Bounds.IsValid ? "true" : "false");
            sb.Append(",\"min\":"); WritePt(sb, m.Bounds != null ? m.Bounds.Min : null);
            sb.Append(",\"max\":"); WritePt(sb, m.Bounds != null ? m.Bounds.Max : null);
            sb.Append('}');

            sb.Append(",\"segments\":[");
            if (m.Segments != null)
            {
                for (int i = 0; i < m.Segments.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var s = m.Segments[i];
                    sb.Append('{');
                    sb.Append("\"p0\":"); WritePt(sb, s.P0);
                    sb.Append(",\"p1\":"); WritePt(sb, s.P1);
                    sb.Append(",\"kind\":"); WriteStr(sb, s.Kind.ToString());
                    sb.Append(",\"nodeId\":"); WriteStr(sb, s.NodeId);
                    sb.Append(",\"layer\":").Append(s.Layer.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"dashed\":").Append(s.Dashed ? "true" : "false");
                    sb.Append(",\"thickness\":").Append(FmtD(s.Thickness));
                    sb.Append(",\"isHidden\":").Append(s.IsHidden ? "true" : "false");
                    sb.Append('}');
                }
            }
            sb.Append(']');

            sb.Append(",\"callouts\":[");
            if (m.Callouts != null)
            {
                for (int i = 0; i < m.Callouts.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var c = m.Callouts[i];
                    sb.Append('{');
                    WriteProp(sb, "nodeId", c.NodeId, true);
                    sb.Append(",\"affectedNodeIds\":"); WriteStrList(sb, c.AffectedNodeIds);
                    WriteProp(sb, "parameterName", c.ParameterName, false);
                    WriteProp(sb, "target", c.Target, false);
                    WriteProp(sb, "label", c.Label, false);
                    WriteProp(sb, "valueText", c.ValueText, false);
                    WriteProp(sb, "unit", c.Unit, false);
                    WriteProp(sb, "axis", c.Axis, false);
                    sb.Append(",\"affectedCount\":").Append(c.AffectedCount.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"anchorPoint\":"); WritePt(sb, c.AnchorPoint);
                    sb.Append(",\"anchorEndPoint\":"); WritePt(sb, c.AnchorEndPoint);
                    sb.Append(",\"offsetPoint\":"); WritePt(sb, c.OffsetPoint);
                    sb.Append(",\"offsetEndPoint\":"); WritePt(sb, c.OffsetEndPoint);
                    sb.Append(",\"isDimensionSpan\":").Append(c.IsDimensionSpan ? "true" : "false");
                    sb.Append(",\"isHighlighted\":").Append(c.IsHighlighted ? "true" : "false");
                    WriteProp(sb, "rangeText", c.RangeText, false);
                    sb.Append(",\"isOutOfRange\":").Append(c.IsOutOfRange ? "true" : "false");
                    sb.Append('}');
                }
            }
            sb.Append(']');

            sb.Append(",\"triad\":[");
            if (m.Triad != null)
            {
                for (int i = 0; i < m.Triad.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var t = m.Triad[i];
                    sb.Append('{');
                    WriteProp(sb, "axis", t.Axis, true);
                    sb.Append(",\"direction\":"); WritePt(sb, t.Direction);
                    WriteProp(sb, "label", t.Label, false);
                    sb.Append('}');
                }
            }
            sb.Append(']');

            sb.Append(",\"parameterBindings\":{");
            if (m.ParameterBindings != null)
            {
                bool first = true;
                foreach (var kv in m.ParameterBindings)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteStr(sb, kv.Key);
                    sb.Append(":{");
                    WriteProp(sb, "parameterName", kv.Value.ParameterName, true);
                    WriteProp(sb, "displayLabel", kv.Value.DisplayLabel, false);
                    WriteProp(sb, "unit", kv.Value.Unit, false);
                    sb.Append(",\"nodeIds\":"); WriteStrList(sb, kv.Value.NodeIds);
                    sb.Append(",\"targets\":"); WriteStrList(sb, kv.Value.Targets);
                    sb.Append(",\"affectsGeometry\":").Append(kv.Value.AffectsGeometry ? "true" : "false");
                    sb.Append('}');
                }
            }
            sb.Append("}}");
            return sb.ToString();
        }

        public static WireframeModel Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new WireframeModel();
            var parser = new MiniJsonParser(json);
            var root = parser.ParseValue() as Dictionary<string, object>;
            if (root == null) return new WireframeModel();

            var m = new WireframeModel
            {
                Title = GetStr(root, "title"),
                MemberCount = GetInt(root, "memberCount")
            };

            var bDict = GetObj(root, "bounds");
            if (bDict != null)
            {
                m.Bounds = new WireBounds3
                {
                    IsValid = GetBool(bDict, "isValid"),
                    Min = ReadPt(GetObj(bDict, "min")),
                    Max = ReadPt(GetObj(bDict, "max"))
                };
            }

            var segs = GetArr(root, "segments");
            if (segs != null)
            {
                foreach (var item in segs)
                {
                    var d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    WireSegmentKind kind = WireSegmentKind.Primary;
                    string ks = GetStr(d, "kind");
                    if (!string.IsNullOrEmpty(ks))
                    {
                        WireSegmentKind parsed;
                        if (Enum.TryParse(ks, true, out parsed)) kind = parsed;
                    }
                    m.Segments.Add(new WireSegment
                    {
                        P0 = ReadPt(GetObj(d, "p0")),
                        P1 = ReadPt(GetObj(d, "p1")),
                        Kind = kind,
                        NodeId = GetStr(d, "nodeId"),
                        Layer = GetInt(d, "layer"),
                        Dashed = GetBool(d, "dashed"),
                        Thickness = GetDouble(d, "thickness"),
                        IsHidden = GetBool(d, "isHidden")
                    });
                }
            }

            var callouts = GetArr(root, "callouts");
            if (callouts != null)
            {
                foreach (var item in callouts)
                {
                    var d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    m.Callouts.Add(new DimCallout
                    {
                        NodeId = GetStr(d, "nodeId"),
                        AffectedNodeIds = ReadStrList(GetArr(d, "affectedNodeIds")),
                        ParameterName = GetStr(d, "parameterName"),
                        Target = GetStr(d, "target"),
                        Label = GetStr(d, "label"),
                        ValueText = GetStr(d, "valueText"),
                        Unit = GetStr(d, "unit"),
                        Axis = GetStr(d, "axis"),
                        AffectedCount = GetInt(d, "affectedCount"),
                        AnchorPoint = ReadPt(GetObj(d, "anchorPoint")),
                        AnchorEndPoint = ReadPt(GetObj(d, "anchorEndPoint")),
                        OffsetPoint = ReadPt(GetObj(d, "offsetPoint")),
                        OffsetEndPoint = ReadPt(GetObj(d, "offsetEndPoint")),
                        IsDimensionSpan = GetBool(d, "isDimensionSpan"),
                        IsHighlighted = GetBool(d, "isHighlighted"),
                        RangeText = GetStr(d, "rangeText"),
                        IsOutOfRange = GetBool(d, "isOutOfRange")
                    });
                }
            }

            var triad = GetArr(root, "triad");
            if (triad != null)
            {
                foreach (var item in triad)
                {
                    var d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    m.Triad.Add(new AxisTriadHint
                    {
                        Axis = GetStr(d, "axis"),
                        Direction = ReadPt(GetObj(d, "direction")),
                        Label = GetStr(d, "label")
                    });
                }
            }

            var pb = GetObj(root, "parameterBindings");
            if (pb != null)
            {
                foreach (var kv in pb)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d == null) continue;
                    m.ParameterBindings[kv.Key] = new ParameterGeometryBindingInfo
                    {
                        ParameterName = GetStr(d, "parameterName"),
                        DisplayLabel = GetStr(d, "displayLabel"),
                        Unit = GetStr(d, "unit"),
                        NodeIds = ReadStrList(GetArr(d, "nodeIds")),
                        Targets = ReadStrList(GetArr(d, "targets")),
                        AffectsGeometry = GetBool(d, "affectsGeometry")
                    };
                }
            }

            return m;
        }

        private static void WriteProp(StringBuilder sb, string name, string val, bool first)
        {
            if (!first) sb.Append(',');
            WriteStr(sb, name);
            sb.Append(':');
            WriteStr(sb, val);
        }

        private static void WritePt(StringBuilder sb, WirePoint3 p)
        {
            double x = p != null && p.IsFinite() ? p.X : 0.0;
            double y = p != null && p.IsFinite() ? p.Y : 0.0;
            double z = p != null && p.IsFinite() ? p.Z : 0.0;
            sb.Append("{\"x\":").Append(FmtD(x)).Append(",\"y\":").Append(FmtD(y)).Append(",\"z\":").Append(FmtD(z)).Append('}');
        }

        private static void WriteStrList(StringBuilder sb, List<string> list)
        {
            sb.Append('[');
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteStr(sb, list[i]);
                }
            }
            sb.Append(']');
        }

        private static string FmtD(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("G15", CultureInfo.InvariantCulture);
        }

        private static void WriteStr(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(s))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\b') sb.Append("\\b");
                    else if (c == '\f') sb.Append("\\f");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                }
            }
            sb.Append('"');
        }

        private static string GetStr(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v != null ? v.ToString() : string.Empty;
        }

        private static int GetInt(Dictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return 0;
            if (v is double dv) return (int)Math.Round(dv);
            int n;
            return int.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private static double GetDouble(Dictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return 0.0;
            if (v is double dv) return dv;
            double r;
            return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : 0.0;
        }

        private static bool GetBool(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) && v is bool b && b;
        }

        private static Dictionary<string, object> GetObj(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null;
        }

        private static List<object> GetArr(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v as List<object> : null;
        }

        private static WirePoint3 ReadPt(Dictionary<string, object> d)
        {
            if (d == null) return new WirePoint3();
            return new WirePoint3(GetDouble(d, "x"), GetDouble(d, "y"), GetDouble(d, "z"));
        }

        private static List<string> ReadStrList(List<object> arr)
        {
            var res = new List<string>();
            if (arr != null)
            {
                foreach (var item in arr)
                    if (item != null) res.Add(item.ToString());
            }
            return res;
        }

        private sealed class MiniJsonParser
        {
            private readonly string _s;
            private int _pos;

            public MiniJsonParser(string s)
            {
                _s = s ?? string.Empty;
                _pos = 0;
            }

            public object ParseValue()
            {
                SkipWs();
                if (_pos >= _s.Length) return null;
                char c = _s[_pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') { _pos += 4; return true; }
                if (c == 'f') { _pos += 5; return false; }
                if (c == 'n') { _pos += 4; return null; }
                return ParseNumber();
            }

            private Dictionary<string, object> ParseObject()
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                _pos++; // '{'
                SkipWs();
                if (_pos < _s.Length && _s[_pos] == '}') { _pos++; return d; }
                while (_pos < _s.Length)
                {
                    SkipWs();
                    string key = ParseString();
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ':') _pos++;
                    object val = ParseValue();
                    d[key] = val;
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ',') { _pos++; continue; }
                    if (_pos < _s.Length && _s[_pos] == '}') { _pos++; break; }
                    break;
                }
                return d;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _pos++; // '['
                SkipWs();
                if (_pos < _s.Length && _s[_pos] == ']') { _pos++; return list; }
                while (_pos < _s.Length)
                {
                    list.Add(ParseValue());
                    SkipWs();
                    if (_pos < _s.Length && _s[_pos] == ',') { _pos++; continue; }
                    if (_pos < _s.Length && _s[_pos] == ']') { _pos++; break; }
                    break;
                }
                return list;
            }

            private string ParseString()
            {
                var sb = new StringBuilder();
                if (_pos < _s.Length && _s[_pos] == '"') _pos++;
                while (_pos < _s.Length)
                {
                    char c = _s[_pos++];
                    if (c == '"') break;
                    if (c == '\\' && _pos < _s.Length)
                    {
                        char e = _s[_pos++];
                        if (e == '"' || e == '\\' || e == '/') sb.Append(e);
                        else if (e == 'b') sb.Append('\b');
                        else if (e == 'f') sb.Append('\f');
                        else if (e == 'n') sb.Append('\n');
                        else if (e == 'r') sb.Append('\r');
                        else if (e == 't') sb.Append('\t');
                        else if (e == 'u' && _pos + 4 <= _s.Length)
                        {
                            string hex = _s.Substring(_pos, 4);
                            _pos += 4;
                            int code;
                            if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                sb.Append((char)code);
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private double ParseNumber()
            {
                int start = _pos;
                while (_pos < _s.Length)
                {
                    char c = _s[_pos];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                        _pos++;
                    else
                        break;
                }
                double val;
                return double.TryParse(_s.Substring(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out val) ? val : 0.0;
            }

            private void SkipWs()
            {
                while (_pos < _s.Length && char.IsWhiteSpace(_s[_pos])) _pos++;
            }
        }
    }
}
