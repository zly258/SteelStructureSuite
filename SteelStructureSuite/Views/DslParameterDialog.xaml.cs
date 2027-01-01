using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 参数化 DSL 参数输入对话框：
    /// 统一复用项目封装的 <see cref="WpfPropertyGridControl"/>（可折叠分组、底部说明区、可搜索两级截面选择器）。
    /// 优先读取 .parameters.json 中定义的 label / description / group / order 元数据，旧配方自动回退内置中文词典。
    /// </summary>
    public partial class DslParameterDialog : Window
    {
        private static readonly Dictionary<string, string> ExactLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "LadderHeight", "梯高" },
            { "ClearWidth", "净宽" },
            { "StileSection", "梯梁截面" },
            { "RungSection", "踏棍截面" },
            { "StringerSection", "梯梁截面" },
            { "StairWidth", "梯宽" },
            { "StairRun", "水平投影长度" },
            { "StairRise", "楼梯总高" },
            { "BasePlateThickness", "底板厚度" },
            { "BasePlateLength", "底板长度" },
            { "BasePlateWidth", "底板宽度" },
            { "BearingPlateThickness", "支座板厚度" },
            { "PlateThickness", "钢板厚度" },
            { "PlateWidth", "钢板宽度" },
            { "PlateLength", "钢板长度" },
            { "ColumnSection", "钢柱截面" },
            { "ColSection", "钢柱截面" },
            { "BeamSection", "主梁截面" },
            { "GirderSection", "主梁截面" },
            { "BraceSection", "支撑截面" },
            { "ChordSection", "弦杆截面" },
            { "ChordBeamSection", "弦杆/主梁截面" },
            { "ChordBeamSectionAlt1", "次弦杆/副梁截面" },
            { "TopChordSection", "上弦杆截面" },
            { "BottomChordSection", "下弦杆截面" },
            { "WebSection", "腹杆截面" },
            { "WebBraceSection", "腹杆/斜撑截面" },
            { "WebBraceSectionAlt1", "次腹杆/斜撑截面" },
            { "ColumnSectionAlt1", "副柱截面" },
            { "DiagSection", "斜腹杆截面" },
            { "TieSection", "系杆截面" },
            { "PostSection", "立柱截面" },
            { "LegSection", "支腿截面" },
            { "RailSection", "栏杆/扶手截面" },
            { "HandrailSection", "扶手截面" },
            { "CurbSection", "护边/踢脚截面" },
            { "TubeSection", "管材截面" },
            { "ColumnHeight", "柱高" },
            { "PostHeight", "立柱高度" },
            { "RailHeight", "栏杆高度" },
            { "PlatformHeight", "平台高度" },
            { "EaveHeight", "檐口高度" },
            { "RidgeHeight", "屋脊高度" },
            { "BaySpan", "开间跨度" },
            { "BayLength", "开间长度" },
            { "BayCount", "开间数量" },
            { "PortalSpan", "刚架跨度" },
            { "TrussSpan", "屋架/桁架跨度" },
            { "TrenchWidth", "地沟宽度" },
            { "FrameWidth", "框架宽度" },
            { "SkidWidth", "撬块宽度" },
            { "ModuleLength", "模块长度" },
            { "BeamStubLength", "梁端悬伸长度" },
            { "ColumnStubHeight", "柱段高度" },
            { "OriginOffsetX", "X 方向偏移" },
            { "OriginOffsetY", "Y 方向偏移" },
            { "ElevationOffsetZ", "Z 标高偏移" },
            { "ReferenceSpan", "参考跨度" },
            { "ReferenceHeight", "参考高度" },
            { "SpanMm", "跨度" },
            { "HeightMm", "高度" },
            { "LengthMm", "长度" },
            { "WidthMm", "宽度" },
            { "Span", "跨度" },
            { "Length", "长度" },
            { "Height", "高度" },
            { "Width", "宽度" },
            { "Depth", "深度" },
            { "Spacing", "间距" },
            { "Radius", "半径" },
            { "Angle", "角度" },
            { "RungPitch", "踏棍间距" },
            { "LowerMountCenter", "下部安装中心高" },
            { "UpperMountCenter", "上部安装中心高" },
            { "RafterSection", "屋面斜梁截面" },
            { "RafterRise", "斜梁抬高" },
            { "RowDepth", "排架进深" },
            { "FrontHeight", "前柱高度" },
            { "RearHeight", "后柱高度" },
            { "PurlinYaw", "檩条偏转角" },
            { "GirderElev", "主梁标高" }
        };

        private static readonly Dictionary<string, string> TokenLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "section", "截面" }, { "height", "高度" }, { "width", "宽度" }, { "length", "长度" },
            { "span", "跨度" }, { "depth", "深度" }, { "thickness", "厚度" }, { "thick", "厚度" },
            { "offset", "偏移" }, { "origin", "原点" }, { "elevation", "标高" }, { "elev", "标高" },
            { "reference", "参考" }, { "base", "底部" }, { "baseplate", "底板" }, { "plate", "钢板" },
            { "chord", "弦杆" }, { "top", "上" }, { "bottom", "下" }, { "upper", "上部" }, { "lower", "下部" },
            { "beam", "梁" }, { "girder", "主梁" }, { "column", "柱" }, { "col", "柱" }, { "post", "立柱" },
            { "brace", "支撑" }, { "web", "腹杆" }, { "diag", "斜撑" }, { "tie", "系杆" }, { "leg", "支腿" },
            { "rail", "栏杆" }, { "handrail", "扶手" }, { "stair", "楼梯" }, { "ladder", "直梯" },
            { "stringer", "梯梁" }, { "stile", "梯梁" }, { "rung", "踏棍" }, { "step", "踏步" },
            { "tread", "踏步" }, { "clear", "净" }, { "rise", "总高" }, { "run", "投影长" },
            { "bay", "开间" }, { "pitch", "间距" }, { "spacing", "间距" }, { "count", "数量" },
            { "radius", "半径" }, { "diameter", "直径" }, { "dia", "直径" }, { "angle", "角度" },
            { "yaw", "偏转角" }, { "slope", "坡度" }, { "stub", "悬伸" }, { "platform", "平台" },
            { "landing", "休息平台" }, { "frame", "框架" }, { "portal", "门架" }, { "truss", "桁架" },
            { "pipe", "管道" }, { "tube", "管" }, { "channel", "槽钢" }, { "box", "箱形" },
            { "curb", "护边" }, { "bearing", "支座" }, { "saddle", "鞍座" }, { "skid", "撬块" },
            { "trench", "地沟" }, { "ridge", "屋脊" }, { "eave", "檐口" }, { "rafter", "斜梁" },
            { "purlin", "檩条" }, { "module", "模块" }, { "rod", "拉杆" }, { "flight", "梯跑" },
            { "bridge", "桥" }, { "deck", "桥面/铺板" }, { "main", "主" }, { "stop", "车挡" },
            { "hanger", "吊架" }, { "shaft", "轴" }, { "boom", "悬臂" }, { "arm", "悬臂" },
            { "stand", "支架" }, { "rim", "边缘" }, { "front", "前" }, { "rear", "后" },
            { "row", "排" }, { "left", "左" }, { "right", "右" }, { "alt", "备选" },
            { "x", "X" }, { "y", "Y" }, { "z", "Z" }, { "mm", "" }
        };

        private static string FormatParameterDisplayName(AssemblyParameterDefinition def)
        {
            if (def == null) return "参数";
            string rawLabel = !string.IsNullOrWhiteSpace(def.Label)
                ? def.Label.Trim()
                : (!string.IsNullOrWhiteSpace(def.DisplayName) ? def.DisplayName.Trim() : null);
            if (!string.IsNullOrWhiteSpace(rawLabel))
            {
                // 去除标签末尾自带的单位括号，避免与独立单位列重复显示 (mm)
                return Regex.Replace(rawLabel, @"\s*[（(]\s*(?:mm|cm|m|°|deg|度|个|根|层|道)\s*[）)]\s*$", string.Empty, RegexOptions.IgnoreCase).Trim();
            }
            string rawName = def.Name;
            if (string.IsNullOrWhiteSpace(rawName)) return "参数";
            string trimmed = rawName.Trim();
            if (ExactLabels.TryGetValue(trimmed, out string exact)) return exact;

            var parts = Regex.Matches(trimmed, @"[A-Z]+(?=[A-Z][a-z]|\d|$)|[A-Z]?[a-z]+|\d+")
                .Cast<Match>()
                .Select(m => m.Value)
                .ToList();
            if (parts.Count == 0) return trimmed;

            var mapped = new List<string>();
            bool anyChinese = false;
            foreach (var part in parts)
            {
                if (TokenLabels.TryGetValue(part, out string zh))
                {
                    if (!string.IsNullOrEmpty(zh))
                    {
                        mapped.Add(zh);
                        if (zh.Any(c => c > 127)) anyChinese = true;
                    }
                }
                else
                {
                    mapped.Add(part);
                }
            }
            return anyChinese ? string.Join(string.Empty, mapped) : trimmed;
        }

        private static string InferGroup(AssemblyParameterDefinition def)
        {
            if (!string.IsNullOrWhiteSpace(def?.Group)) return def.Group.Trim();
            switch ((def?.Type ?? string.Empty).ToLowerInvariant())
            {
                case "section": return "截面规格";
                case "length":
                case "angle": return "几何尺寸";
                case "integer": return "数量与构造";
                default: return "基本参数";
            }
        }

        private static string BuildDescription(AssemblyParameterDefinition def, string displayLabel)
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(def.Description))
                lines.Add(def.Description.Trim());
            else if (string.Equals(def.Type, "section", StringComparison.OrdinalIgnoreCase))
                lines.Add($"{displayLabel}：左侧选择型钢分类，右侧搜索选择具体规格。");
            else if (def.Min.HasValue && def.Max.HasValue)
            {
                string unit = def.Type == "length" ? " mm" : def.Type == "angle" ? " °" : string.Empty;
                lines.Add($"{displayLabel}：允许范围 {def.Min:G}～{def.Max:G}{unit}。");
            }

            if (string.Equals(def.Type, "section", StringComparison.OrdinalIgnoreCase) && def.Choices != null && def.Choices.Count > 0)
                lines.Add("推荐规格：" + string.Join(" / ", def.Choices));
            lines.Add($"参数键：{def.Name}");
            return string.Join(" ", lines);
        }

        private readonly string _sourceJson;
        private readonly string _recipeJson;
        private readonly AssemblyParameterRecipe _recipe;
        private readonly string _focusGroup;
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, ParameterGeometryBindingInfo> _paramBindings;
        private string _selectedParamName;
        private bool _applyingPreset;
        private readonly WpfSchematicPreviewHost<DslPreviewRequest, DslPreviewResult> _previewHost;
        private bool _hasRenderedValidSchematic;
        private string _lastCondMask = string.Empty;
        private bool _defaultCollapseApplied;

        private sealed class DslPreviewRequest
        {
            public Dictionary<string, string> Values;
            public string SelectedParamName;
            public bool SingleLineMode;
            public bool EnableHlr;
            public double YawRad;
            public double PitchRad;
            public bool NeedFallbackIfInvalid;
        }

        private sealed class DslPreviewResult
        {
            public Dictionary<string, string> Values;
            public ModelingExecutionPlan Plan;
            public WireframeModel Wireframe;
            public bool CanExecute;
            public string ErrorMessage;
            public bool IsFallbackWireframe;
        }

        public Dictionary<string, string> SelectedValues { get; private set; }
        public string ResolvedJson { get; private set; }
        public string EffectiveRecipeJson { get; private set; }
        public bool PlaceAtOriginalOrigin => RbOriginalOrigin?.IsChecked == true;

        public DslParameterDialog(
            string modelName,
            string sourceJson,
            string recipeJson,
            IReadOnlyDictionary<string, string> initialValues = null,
            bool isEditMode = false,
            string focusGroup = null,
            bool allowOriginalOrigin = true)
        {
            InitializeComponent();
            _sourceJson = sourceJson ?? throw new ArgumentNullException(nameof(sourceJson));
            _recipeJson = recipeJson ?? throw new ArgumentNullException(nameof(recipeJson));
            _recipe = DslAssemblyParameters.ReadRecipe(_recipeJson);
            _focusGroup = focusGroup;
            _paramBindings = DslSchematicWireframe.BuildParameterBindingsMap(_recipe, FormatParameterDisplayName);

            Title = isEditMode ? "编辑总成参数" : "参数设置";
            TxtModelName.Text = string.IsNullOrWhiteSpace(modelName) ? "参数化 DSL 总成" : modelName;
            if (isEditMode)
            {
                string grpHint = !string.IsNullOrWhiteSpace(focusGroup) ? $"（已定位分组：{focusGroup}）" : string.Empty;
                TxtSubtitle.Text = $"修改参数后点击确定执行整体事务重建{grpHint}（未经工程校核）。";
                BtnOk.Content = "确定重建";
                PlacementModePanel.Visibility = Visibility.Collapsed;
            }
            else if (!allowOriginalOrigin)
            {
                PlacementModePanel.Visibility = Visibility.Collapsed;
            }

            _previewHost = new WpfSchematicPreviewHost<DslPreviewRequest, DslPreviewResult>(
                Dispatcher,
                debounceMs: 180,
                buildFunc: BuildDslPreview,
                onApplied: ApplyDslPreview,
                onFailed: OnDslPreviewFailed);
            Closed += (_, __) => _previewHost?.Dispose();

            BindPresets();
            ResetValues(initialValues);
            BindPropertyGrid();
            PropGrid.PropertyValueChanged += _ => ScheduleLiveRefresh();
            PropGrid.PropertySelected += OnPropertySelected;
            PropGrid.PropertyHovered += OnPropertyHovered;
            if (SchematicView != null)
                SchematicView.CalloutClicked += OnSchematicCalloutClicked;
            OnLiveParameterChanged();
        }

        private void ScheduleLiveRefresh()
        {
            RequestLivePreview(immediate: false);
        }

        private string ResolveParameterKey(string keyOrLabel)
        {
            if (string.IsNullOrWhiteSpace(keyOrLabel)) return null;
            string token = keyOrLabel.Trim();
            if (_paramBindings != null && _paramBindings.ContainsKey(token))
                return token;
            if (_recipe?.Parameters != null)
            {
                foreach (var p in _recipe.Parameters)
                {
                    if (p == null || string.IsNullOrWhiteSpace(p.Name)) continue;
                    if (string.Equals(p.Name, token, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(FormatParameterDisplayName(p), token, StringComparison.OrdinalIgnoreCase))
                        return p.Name;
                }
            }
            return null;
        }

        private void OnPropertySelected(string keyOrLabel)
        {
            string key = ResolveParameterKey(keyOrLabel);
            _selectedParamName = key;
            UpdateParamBindingHint(key);
            SchematicView?.SetSelectedParameter(key, ResolveHighlightNodeIds());
        }

        private void OnPropertyHovered(string keyOrLabel)
        {
            if (string.IsNullOrWhiteSpace(keyOrLabel))
            {
                UpdateParamBindingHint(_selectedParamName);
                SchematicView?.SetSelectedParameter(_selectedParamName, ResolveHighlightNodeIds());
                return;
            }
            string key = ResolveParameterKey(keyOrLabel);
            UpdateParamBindingHint(key);
            SchematicView?.SetSelectedParameter(key, ResolveHighlightNodeIds());
        }

        private void OnSchematicCalloutClicked(string paramName)
        {
            if (string.IsNullOrWhiteSpace(paramName)) return;
            _selectedParamName = paramName;
            if (!PropGrid.FocusField(paramName) && TxtParamFilter != null && !string.IsNullOrEmpty(TxtParamFilter.Text))
            {
                TxtParamFilter.Text = string.Empty;
                PropGrid.FocusField(paramName);
            }
            UpdateParamBindingHint(paramName);
            SchematicView?.SetSelectedParameter(paramName, ResolveHighlightNodeIds());
        }

        private string BuildRangeHint(string paramName, double? min, double? max, string unit, out bool outOfRange, out string currentText)
        {
            outOfRange = false;
            currentText = string.Empty;
            if (min == null && max == null) return string.Empty;
            string u = string.IsNullOrWhiteSpace(unit) ? string.Empty : (" " + unit.Trim());
            string range = (min.HasValue && max.HasValue)
                ? min.Value.ToString("0.###", CultureInfo.InvariantCulture) + "~" + max.Value.ToString("0.###", CultureInfo.InvariantCulture)
                : (min.HasValue ? "≥" + min.Value.ToString("0.###", CultureInfo.InvariantCulture) : "≤" + max.Value.ToString("0.###", CultureInfo.InvariantCulture));
            string raw;
            if (_values.TryGetValue(paramName, out raw) && !string.IsNullOrWhiteSpace(raw))
            {
                double cur;
                if (double.TryParse(raw, System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out cur))
                {
                    currentText = raw.Trim() + u;
                    if ((min.HasValue && cur < min.Value - 1e-9) || (max.HasValue && cur > max.Value + 1e-9))
                        outOfRange = true;
                }
            }
            return range + u;
        }

        private void UpdateParamBindingHint(string paramName)
        {
            if (ParamBindingHintBar == null || TxtParamBindingHint == null) return;
            if (string.IsNullOrWhiteSpace(paramName))
            {
                ParamBindingHintBar.Visibility = Visibility.Collapsed;
                return;
            }
            ParameterGeometryBindingInfo info;
            if (_paramBindings != null && _paramBindings.TryGetValue(paramName, out info))
            {
                ParamBindingHintBar.Visibility = Visibility.Visible;
                if (!info.AffectsGeometry)
                {
                    TxtParamBindingHint.Text = "提示：「" + info.DisplayLabel + "」该参数不影响当前几何。";
                }
                else
                {
                    string targetSummary = info.Targets != null && info.Targets.Count > 0 ? string.Join(" / ", info.Targets) : "几何";
                    int count = info.NodeIds != null ? info.NodeIds.Count : 0;
                    string rangeHint = BuildRangeHint(paramName, info.Min, info.Max, info.Unit, out bool outOfRange, out string curText);
                    string msg = "当前参数「" + info.DisplayLabel + "」控制 " + count.ToString(CultureInfo.InvariantCulture) + " 处几何（" + targetSummary + "）";
                    if (curText.Length > 0) msg += "；当前值 " + curText;
                    if (rangeHint.Length > 0) msg += "；允许范围 " + rangeHint;
                    msg += outOfRange ? "（已超范围）" : "。";
                    TxtParamBindingHint.Text = msg;
                }
                return;
            }
            ParamBindingHintBar.Visibility = Visibility.Visible;
            TxtParamBindingHint.Text = "提示：「" + paramName + "」该参数不影响当前几何。";
        }

        private HashSet<string> ResolveHighlightNodeIds()
        {
            if (string.IsNullOrWhiteSpace(_focusGroup) || _recipe?.Parameters == null || _recipe.Bindings == null)
                return null;
            var groupParams = new HashSet<string>(
                _recipe.Parameters
                    .Where(p => p != null && string.Equals(InferGroup(p), _focusGroup, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Name),
                StringComparer.Ordinal);
            if (groupParams.Count == 0) return null;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var b in _recipe.Bindings)
            {
                if (b == null || string.IsNullOrWhiteSpace(b.NodeId)) continue;
                if ((!string.IsNullOrWhiteSpace(b.Parameter) && groupParams.Contains(b.Parameter)) ||
                    (b.Terms != null && b.Terms.Any(t => t != null && groupParams.Contains(t.Parameter))))
                {
                    ids.Add(b.NodeId);
                }
            }
            return ids.Count > 0 ? ids : null;
        }

        private void BindPresets()
        {
            var presets = _recipe?.Presets;
            if (presets == null || presets.Count == 0)
            {
                PresetBar.Visibility = Visibility.Collapsed;
                return;
            }
            PresetBar.Visibility = Visibility.Visible;
            CmbPreset.Items.Clear();
            CmbPreset.Items.Add(new PresetItem { Display = "当前 / 自定义", Preset = null });
            foreach (var pr in presets)
            {
                if (pr == null || string.IsNullOrWhiteSpace(pr.Name)) continue;
                string disp = string.IsNullOrWhiteSpace(pr.Label) ? pr.Name : pr.Label;
                if (!string.IsNullOrWhiteSpace(pr.Description))
                    disp = $"{disp} — {pr.Description}";
                CmbPreset.Items.Add(new PresetItem { Display = disp, Preset = pr });
            }
            CmbPreset.DisplayMemberPath = nameof(PresetItem.Display);
            CmbPreset.SelectedIndex = 0;
        }

        private sealed class PresetItem
        {
            public string Display { get; set; }
            public AssemblyParameterPreset Preset { get; set; }
            public override string ToString() => Display ?? string.Empty;
        }

        private void OnPresetChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_applyingPreset) return;
            var item = CmbPreset.SelectedItem as PresetItem;
            if (item?.Preset?.Values == null) return;
            _applyingPreset = true;
            try
            {
                foreach (var kv in item.Preset.Values)
                {
                    if (_values.ContainsKey(kv.Key) && kv.Value != null)
                        _values[kv.Key] = kv.Value.Trim();
                }
                BindPropertyGrid();
                OnLiveParameterChanged();
            }
            finally
            {
                _applyingPreset = false;
            }
        }

        private void OnParamFilterChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            BindPropertyGrid();
        }

        private string ComputeConditionMask()
        {
            if (_recipe?.Parameters == null) return string.Empty;
            var sb = new System.Text.StringBuilder();
            foreach (var p in _recipe.Parameters)
            {
                if (p == null) continue;
                bool vis = DslAssemblyParameters.EvaluateCondition(p.VisibleWhen, _values);
                bool en = DslAssemblyParameters.EvaluateCondition(p.EnabledWhen, _values);
                sb.Append(vis ? '1' : '0').Append(en ? '1' : '0');
            }
            return sb.ToString();
        }

        private void OnLiveParameterChanged()
        {
            RequestLivePreview(immediate: true);
        }

        private void RequestLivePreview(bool immediate)
        {
            string mask = ComputeConditionMask();
            if (!string.Equals(mask, _lastCondMask, StringComparison.Ordinal))
            {
                BindPropertyGrid();
            }

            var values = new Dictionary<string, string>(_values, StringComparer.Ordinal);
            bool singleLine = SchematicView != null ? SchematicView.SingleLineMode : true;
            bool enableHlr = SchematicView != null ? SchematicView.EnableHlr : true;
            var req = new DslPreviewRequest
            {
                Values = values,
                SelectedParamName = _selectedParamName,
                SingleLineMode = singleLine,
                EnableHlr = enableHlr,
                YawRad = SchematicView != null ? SchematicView.CameraYawRad : Math.PI * 0.25,
                PitchRad = SchematicView != null ? SchematicView.CameraPitchRad : Math.PI * 0.196,
                NeedFallbackIfInvalid = !_hasRenderedValidSchematic
            };
            string signature = SchematicInputSignature.ForParameterMap(values, singleLine, enableHlr);
            _previewHost?.Request(req, signature, immediate);
        }

        private DslPreviewResult BuildDslPreview(DslPreviewRequest req, System.Threading.CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string effectiveRecipe = BuildEffectiveRecipeJson(req.Values);
            token.ThrowIfCancellationRequested();
            string candidateJson = DslAssemblyParameters.Resolve(_sourceJson, effectiveRecipe, req.Values);
            token.ThrowIfCancellationRequested();
            var report = DslGeometryGate.DryRun(candidateJson, out var plan);
            token.ThrowIfCancellationRequested();

            if (report != null && report.CanExecuteGeometry)
            {
                var wf = DslSchematicWireframe.BuildPrepared(
                    plan,
                    _recipe,
                    req.Values,
                    req.SelectedParamName,
                    "DSL 交互示意（拖拽旋转 / 滚轮缩放）",
                    FormatParameterDisplayName,
                    req.SingleLineMode,
                    req.EnableHlr,
                    req.YawRad,
                    req.PitchRad);
                token.ThrowIfCancellationRequested();
                return new DslPreviewResult
                {
                    Values = req.Values,
                    Plan = plan,
                    Wireframe = wf,
                    CanExecute = true
                };
            }

            WireframeModel fallbackWf = null;
            ModelingExecutionPlan fallbackPlan = plan;
            if (req.NeedFallbackIfInvalid)
            {
                if (fallbackPlan == null)
                    DslGeometryGate.DryRun(_sourceJson, out fallbackPlan);
                if (fallbackPlan != null)
                {
                    fallbackWf = DslSchematicWireframe.BuildPrepared(
                        fallbackPlan,
                        _recipe,
                        req.Values,
                        req.SelectedParamName,
                        "DSL 示意（当前参数待修正）",
                        FormatParameterDisplayName,
                        req.SingleLineMode,
                        req.EnableHlr,
                        req.YawRad,
                        req.PitchRad);
                }
            }

            return new DslPreviewResult
            {
                Values = req.Values,
                Plan = fallbackPlan,
                Wireframe = fallbackWf,
                CanExecute = false,
                ErrorMessage = DslDisplayText.FailureSummary(report, true),
                IsFallbackWireframe = fallbackWf != null
            };
        }

        private void ApplyDslPreview(DslPreviewResult res)
        {
            if (res == null) return;
            UpdateLiveSummary(res.Plan);
            if (res.CanExecute)
            {
                TxtError.Visibility = Visibility.Collapsed;
                BtnOk.IsEnabled = true;
                _hasRenderedValidSchematic = true;
                SchematicView?.ApplyPreparedWireframe(
                    res.Plan,
                    res.Wireframe,
                    _recipe,
                    res.Values,
                    _selectedParamName,
                    "DSL 交互示意（拖拽旋转 / 滚轮缩放）",
                    ResolveHighlightNodeIds(),
                    FormatParameterDisplayName);
            }
            else
            {
                ShowError(res.ErrorMessage);
                BtnOk.IsEnabled = false;
                // 若已有上次有效示意图，则保留不覆盖；仅首次即无效时展示源模型回退示意
                if (!_hasRenderedValidSchematic && res.IsFallbackWireframe)
                {
                    SchematicView?.ApplyPreparedWireframe(
                        res.Plan,
                        res.Wireframe,
                        _recipe,
                        res.Values,
                        _selectedParamName,
                        "DSL 示意（当前参数待修正）",
                        ResolveHighlightNodeIds(),
                        FormatParameterDisplayName);
                }
            }
        }

        private void OnDslPreviewFailed(Exception ex)
        {
            ShowError(DslDisplayText.OneLine(ex != null ? ex.Message : "参数预览失败"));
            BtnOk.IsEnabled = false;
            if (TxtLiveSummary != null) TxtLiveSummary.Text = string.Empty;
            // 保留上次有效示意图，不清空已有画布
            if (!_hasRenderedValidSchematic)
            {
                try
                {
                    DslGeometryGate.DryRun(_sourceJson, out var fallbackPlan);
                    SchematicView?.RenderPlan(fallbackPlan, _recipe, _values, _selectedParamName, "DSL 示意（当前参数待修正）", ResolveHighlightNodeIds(), FormatParameterDisplayName);
                }
                catch
                {
                    SchematicView?.RenderPlan(null, null, "DSL 自动示意");
                }
            }
        }

        private void UpdateLiveSummary(ModelingExecutionPlan plan)
        {
            if (TxtLiveSummary == null) return;
            if (plan?.Operations == null || plan.Operations.Count == 0)
            {
                TxtLiveSummary.Text = string.Empty;
                return;
            }

            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
            double totalSolidMm3 = 0.0;
            bool hasBounds = false;

            foreach (var op in plan.Operations)
            {
                double[][] b = null;
                double vol = 0.0;
                if (op is CreateProfileExtrusionOp pe) { b = pe.Bounds; vol = pe.VolumeMm3; }
                else if (op is CreateSphericalCapOp sc) { b = sc.Bounds; vol = sc.VolumeMm3; }
                else if (op is CreateEllipsoidalHeadOp eh) { b = eh.Bounds; vol = eh.VolumeMm3; }
                else if (op is CreateSphericalJointOp sj) { b = sj.Bounds; vol = sj.VolumeMm3; }
                else if (op is CreateProfileRevolutionOp pr) { b = pr.Bounds; vol = pr.VolumeMm3; }
                else if (op is CreateCircularTubePathOp ct) { b = ct.Bounds; vol = ct.VolumeMm3; }
                else if (op is CreateClippedSteelStockOp cs) { vol = cs.BeforeClipVolumeMm3; }
                else if (op is CreateWeldedGratingOp wg) { b = wg.Bounds; vol = wg.VolumeMm3; }
                else if (op is CreateTankShellOp ts) { b = ts.Bounds; vol = ts.VolumeMm3; }
                else if (op is CreateTankSpiralStairOp ss) { b = ss.Bounds; vol = ss.VolumeMm3; }
                else if (op is CreateTankRoofPlatformOp rp) { b = rp.Bounds; vol = rp.VolumeMm3; }
                else if (op is CreateSaddleSupportOp sd) { b = sd.Bounds; vol = sd.VolumeMm3; }

                if (vol > 0 && !double.IsNaN(vol) && !double.IsInfinity(vol))
                    totalSolidMm3 += vol;

                if (b != null && b.Length == 2 && b[0]?.Length == 3 && b[1]?.Length == 3)
                {
                    minX = Math.Min(minX, b[0][0]); minY = Math.Min(minY, b[0][1]); minZ = Math.Min(minZ, b[0][2]);
                    maxX = Math.Max(maxX, b[1][0]); maxY = Math.Max(maxY, b[1][1]); maxZ = Math.Max(maxZ, b[1][2]);
                    hasBounds = true;
                }
            }

            var parts = new List<string>();
            if (totalSolidMm3 > 1.0)
            {
                double kg = totalSolidMm3 * 1e-9 * 7850.0;
                parts.Add(kg >= 1000.0 ? $"估算总重：{kg / 1000.0:0.00} t" : $"估算总重：{kg:0.0} kg");
            }
            if (hasBounds)
            {
                double dx = Math.Max(0.0, maxX - minX) / 1000.0;
                double dy = Math.Max(0.0, maxY - minY) / 1000.0;
                double dz = Math.Max(0.0, maxZ - minZ) / 1000.0;
                parts.Add($"外廓：{dx:0.00}×{dy:0.00}×{dz:0.00} m");
                if (dx > 0.01 && dy > 0.01 && dz > 0.01)
                    parts.Add($"包络容积：{dx * dy * dz:0.00} m³");
            }
            parts.Add($"构件：{plan.Operations.Count} 项");
            TxtLiveSummary.Text = string.Join("  |  ", parts);
        }

        private void ResetValues(IReadOnlyDictionary<string, string> initialValues)
        {
            _values.Clear();
            foreach (var def in _recipe.Parameters ?? new List<AssemblyParameterDefinition>())
            {
                if (def == null || string.IsNullOrWhiteSpace(def.Name)) continue;
                string val = initialValues != null && initialValues.TryGetValue(def.Name, out string oldVal) && !string.IsNullOrWhiteSpace(oldVal)
                    ? oldVal.Trim()
                    : (def.DefaultValue ?? string.Empty).Trim();
                _values[def.Name] = val;
            }
        }

        private void BindPropertyGrid()
        {
            _lastCondMask = ComputeConditionMask();
            string filter = (TxtParamFilter?.Text ?? string.Empty).Trim();
            int totalCount = (_recipe.Parameters ?? new List<AssemblyParameterDefinition>()).Count(p => p != null);
            if (SearchBar != null)
                SearchBar.Visibility = (totalCount > 6 || !string.IsNullOrEmpty(filter)) ? Visibility.Visible : Visibility.Collapsed;

            var ordered = (_recipe.Parameters ?? new List<AssemblyParameterDefinition>())
                .Select((p, idx) => new { Param = p, Index = idx })
                .Where(x => x.Param != null && !string.IsNullOrWhiteSpace(x.Param.Name))
                .Where(x => DslAssemblyParameters.EvaluateCondition(x.Param.VisibleWhen, _values))
                .OrderBy(x => !string.IsNullOrWhiteSpace(_focusGroup) && string.Equals(InferGroup(x.Param), _focusGroup, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(x => x.Param.Order ?? int.MaxValue)
                .ThenBy(x => x.Index)
                .ToList();

            var specs = new List<StructureParameterModel.FieldSpec>();
            var groupOrder = new List<string>();
            foreach (var item in ordered)
            {
                var def = item.Param;
                string key = def.Name;
                string label = FormatParameterDisplayName(def);
                string group = InferGroup(def);
                if (!string.IsNullOrEmpty(filter))
                {
                    bool hit = label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                            || key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                            || group.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }

                if (!groupOrder.Contains(group)) groupOrder.Add(group);
                string desc = BuildDescription(def, label);
                ParameterGeometryBindingInfo bindInfo;
                if (_paramBindings == null || !_paramBindings.TryGetValue(key, out bindInfo) || !bindInfo.AffectsGeometry)
                {
                    desc = "该参数不影响当前几何。 " + desc;
                }
                string pType = (def.Type ?? string.Empty).ToLowerInvariant();
                bool isEnabled = DslAssemblyParameters.EvaluateCondition(def.EnabledWhen, _values);
                string unit = !string.IsNullOrWhiteSpace(def.Unit)
                    ? def.Unit.Trim()
                    : (pType == "length" ? "mm" : pType == "angle" ? "°" : string.Empty);

                if (pType == "section")
                {
                    specs.Add(new StructureParameterModel.FieldSpec
                    {
                        Label = label,
                        Category = group,
                        Description = desc,
                        Unit = unit,
                        ReadOnly = !isEnabled,
                        ValueType = typeof(string),
                        IsSection = true,
                        Get = () => _values.TryGetValue(key, out string v) ? v : string.Empty,
                        Set = v => _values[key] = (v as string ?? string.Empty).Trim()
                    });
                }
                else if (pType == "integer")
                {
                    specs.Add(new StructureParameterModel.FieldSpec
                    {
                        Label = label,
                        Category = group,
                        Description = desc,
                        Unit = unit,
                        ReadOnly = !isEnabled,
                        ValueType = typeof(int),
                        Get = () => _values.TryGetValue(key, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0,
                        Set = v => _values[key] = Convert.ToInt32(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)
                    });
                }
                else
                {
                    specs.Add(new StructureParameterModel.FieldSpec
                    {
                        Label = label,
                        Category = group,
                        Description = desc,
                        Unit = unit,
                        ReadOnly = !isEnabled,
                        ValueType = typeof(double),
                        Get = () => _values.TryGetValue(key, out string v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0.0,
                        Set = v => _values[key] = Convert.ToDouble(v, CultureInfo.InvariantCulture).ToString("G15", CultureInfo.InvariantCulture)
                    });
                }
            }

            // 首次绑定时自动折叠低频分组（含 高级/偏移/定位/参考/辅助/其他/构造，或超过 3 组时默认收起第 3 组起）
            if (!_defaultCollapseApplied)
            {
                _defaultCollapseApplied = true;
                for (int gi = 0; gi < groupOrder.Count; gi++)
                {
                    string g = groupOrder[gi];
                    bool isFocused = !string.IsNullOrWhiteSpace(_focusGroup) && string.Equals(g, _focusGroup, StringComparison.OrdinalIgnoreCase);
                    bool isLowFreq = Regex.IsMatch(g, "高级|偏移|定位|参考|辅助|其他|构造");
                    if (!isFocused && (isLowFreq || (groupOrder.Count > 3 && gi >= 2)))
                        PropGrid.SetDefaultGroupExpanded(g, false);
                }
            }

            PropGrid.BindFields(specs);
        }

        private string BuildEffectiveRecipeJson(IReadOnlyDictionary<string, string> values)
        {
            // 若用户从完整截面库选择了原侧车 choices 外的合法规格，仅在内存副本中放行该规格，不改写源 DSL 文件。
            bool changed = false;
            var cloned = DslAssemblyParameters.ReadRecipe(_recipeJson);
            if (cloned?.Parameters != null)
            {
                foreach (var p in cloned.Parameters)
                {
                    if (p == null || !string.Equals(p.Type, "section", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!values.TryGetValue(p.Name, out string chosen) || string.IsNullOrWhiteSpace(chosen)) continue;
                    if (SectionCatalogService.TryFindByName(chosen) == null) continue;
                    if (p.Choices == null) p.Choices = new List<string>();
                    if (!p.Choices.Any(c => string.Equals(c, chosen, StringComparison.OrdinalIgnoreCase)))
                    {
                        p.Choices.Add(chosen);
                        changed = true;
                    }
                }
            }
            return changed ? DslJsonCodec.SerializeWithDataContract(cloned) : _recipeJson;
        }

        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            TxtError.Visibility = Visibility.Collapsed;
            ResetValues(null);
            BindPropertyGrid();
            OnLiveParameterChanged();
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var values = new Dictionary<string, string>(_values, StringComparer.Ordinal);
                string effectiveRecipe = BuildEffectiveRecipeJson(values);
                string resolved = DslAssemblyParameters.Resolve(_sourceJson, effectiveRecipe, values);
                var report = DslGeometryGate.DryRun(resolved, out _);
                if (!report.CanExecuteGeometry)
                {
                    ShowError(DslDisplayText.FailureSummary(report, true));
                    return;
                }

                SelectedValues = values;
                ResolvedJson = resolved;
                EffectiveRecipeJson = effectiveRecipe;
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(DslDisplayText.OneLine(ex.Message));
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ShowError(string message)
        {
            TxtError.Text = message;
            TxtError.Visibility = Visibility.Visible;
        }
    }
}
