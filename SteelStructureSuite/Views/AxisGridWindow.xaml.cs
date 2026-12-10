using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 新建结构轴网窗口：左侧动态示意图，右侧属性面板；
    /// 支持二维/三维轴网、数字或字母轴号、自定义轴距、坡度与楼层标高。
    /// </summary>
    public partial class AxisGridWindow : Window
    {
        private readonly AxisGridParams _draft = new AxisGridParams();
        private string _xSpacingsText = "6000 6000 6000";
        private string _ySpacingsText = "6000 6000";
        private string _levelsText = "0 4000 8000";
        private string _levelLabelsText = string.Empty;
        private string _yStartText = "1";
        private bool _ready;
        private bool _rebinding;

        public AxisGridParams Parameters { get; private set; }

        public AxisGridWindow()
        {
            InitializeComponent();

            ParamGrid.PropertyValueChanged += OnPropertyValueChanged;

            RestoreSettings();
            _ready = true;
            RebuildFields();
            RefreshPreview();

            UserSettings.RestoreWindowState(this, "AxisGridWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "AxisGridWindow");
        }

        /// <summary>双击轴网或 SS_GRID_EDIT 时载入既有参数用于整体改参。</summary>
        public AxisGridWindow(AxisGridParams existing) : this()
        {
            if (existing != null)
            {
                Title = "编辑结构轴网";
                LoadParams(existing);
            }
        }

        public AxisGridWindow(AxisGridMode mode) : this()
        {
            _draft.Mode = mode;
            RebuildFields();
            RefreshPreview();
        }

        // ---------------- 属性面板 ----------------

        private void OnPropertyValueChanged(string label)
        {
            if (!_ready || _rebinding) return;

            bool needRebuild = string.Equals(label, "轴网类型", StringComparison.Ordinal) ||
                               string.Equals(label, "编号方式", StringComparison.Ordinal);
            if (!needRebuild)
            {
                RefreshPreview();
                return;
            }

            // 单选按钮的 Checked 事件仍在执行，延后重建以免打断属性面板。
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RebuildFields();
                RefreshPreview();
            }));
        }

        private void RebuildFields()
        {
            if (!_ready || ParamGrid == null) return;

            _rebinding = true;
            try
            {
                ParamGrid.BindFields(BuildFieldSpecs());
            }
            finally
            {
                _rebinding = false;
            }
        }

        private List<StructureParameterModel.FieldSpec> BuildFieldSpecs()
        {
            bool threeD = _draft.Mode == AxisGridMode.ThreeDimensional;
            bool alphabetic = _draft.YLabelMode == AxisGridLabelMode.Alphabetic;

            return new List<StructureParameterModel.FieldSpec>
            {
                // 轴网类型与基点
                new StructureParameterModel.FieldSpec
                {
                    Label = "轴网类型",
                    Category = "轴网类型与基点",
                    ValueType = typeof(AxisGridMode),
                    ConverterType = typeof(AxisGridModeConverter),
                    Description = "二维轴网只绘制平面轴线；三维轴网额外生成竖向轴线、楼层标高与标高引线。",
                    Get = () => _draft.Mode,
                    Set = v => { if (v is AxisGridMode m) _draft.Mode = m; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "X 基点 (mm)",
                    Category = "轴网类型与基点",
                    ValueType = typeof(double),
                    Description = "轴网左下角基准点的 X 坐标。",
                    Get = () => _draft.OriginX,
                    Set = v => _draft.OriginX = ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "Y 基点 (mm)",
                    Category = "轴网类型与基点",
                    ValueType = typeof(double),
                    Description = "轴网左下角基准点的 Y 坐标。",
                    Get = () => _draft.OriginY,
                    Set = v => _draft.OriginY = ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "Z 基点 (mm)",
                    Category = "轴网类型与基点",
                    ValueType = typeof(double),
                    Description = "轴网基准标高；二维轴网按 0 处理。",
                    Get = () => _draft.OriginZ,
                    Set = v => _draft.OriginZ = ToDouble(v)
                },

                // 坡度与三维楼层（三维参数前置，避免在属性面板中过度滚动）
                new StructureParameterModel.FieldSpec
                {
                    Label = "楼层标高 (mm)",
                    Category = "坡度与三维楼层",
                    ValueType = typeof(string),
                    Visible = threeD,
                    Description = "相对 Z 基点的标高序列，可含负值，支持 3*4000 重复写法。",
                    Get = () => _levelsText,
                    Set = v => _levelsText = v as string ?? string.Empty
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "标高标签",
                    Category = "坡度与三维楼层",
                    ValueType = typeof(string),
                    Visible = threeD,
                    Description = "与标高数量一致的标签（如 1F 2F 3F）；留空时自动写为 ±0.000 / +4.000。",
                    Get = () => _levelLabelsText,
                    Set = v => _levelLabelsText = v as string ?? string.Empty
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "坡度 (%)",
                    Category = "坡度与三维楼层",
                    ValueType = typeof(double),
                    Description = "2 表示 2%；0 为水平轴网，负值为反向起坡。",
                    Get = () => _draft.SlopePercent,
                    Set = v => _draft.SlopePercent = ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "坡度方向",
                    Category = "坡度与三维楼层",
                    ValueType = typeof(AxisGridSlopeDirection),
                    ConverterType = typeof(AxisGridSlopeDirectionConverter),
                    Description = "选择沿 X 向或沿 Y 向起坡。",
                    Get = () => _draft.SlopeDirection,
                    Set = v => { if (v is AxisGridSlopeDirection d) _draft.SlopeDirection = d; }
                },

                // X 向
                new StructureParameterModel.FieldSpec
                {
                    Label = "起始编号",
                    Category = "X 向轴号与轴距",
                    ValueType = typeof(int),
                    Description = "X 向数字轴号的起始值，可自行指定（例如 1、10、-2）。",
                    Get = () => _draft.XStartNumber,
                    Set = v => _draft.XStartNumber = ToInt(v, _draft.XStartNumber)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "编号步长",
                    Category = "X 向轴号与轴距",
                    ValueType = typeof(int),
                    Description = "相邻 X 向轴号的数字增量。",
                    Get = () => _draft.XNumberStep,
                    Set = v => _draft.XNumberStep = ToInt(v, _draft.XNumberStep)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "编号位数",
                    Category = "X 向轴号与轴距",
                    ValueType = typeof(int),
                    ConverterType = typeof(AxisGridNumberDigitsConverter),
                    Description = "轴号补零位数：1 位为 1,2,3；2 位为 01,02；3 位为 001,002。",
                    Get = () => _draft.XNumberDigits,
                    Set = v => _draft.XNumberDigits = Math.Max(1, ToInt(v, _draft.XNumberDigits))
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "轴距序列 (mm)",
                    Category = "X 向轴号与轴距",
                    ValueType = typeof(string),
                    Description = "相邻轴线间距，空格或逗号分隔，支持 3*6000 的重复写法。",
                    Get = () => _xSpacingsText,
                    Set = v => _xSpacingsText = v as string ?? string.Empty
                },

                // Y 向
                new StructureParameterModel.FieldSpec
                {
                    Label = "编号方式",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(AxisGridLabelMode),
                    ConverterType = typeof(AxisGridLabelModeConverter),
                    Description = "Y 向轴号可使用数字或字母；字母方式默认跳过 I/O/Z。",
                    Get = () => _draft.YLabelMode,
                    Set = v =>
                    {
                        if (!(v is AxisGridLabelMode m)) return;
                        _draft.YLabelMode = m;
                        string raw = (_yStartText ?? string.Empty).Trim();
                        if (m == AxisGridLabelMode.Alphabetic)
                        {
                            if (raw.Length == 0 || char.IsDigit(raw[0])) _yStartText = "A";
                        }
                        else
                        {
                            if (raw.Length == 0 || char.IsLetter(raw[0])) _yStartText = "1";
                        }
                    }
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = alphabetic ? "起始字母" : "起始编号",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(string),
                    Description = alphabetic
                        ? "字母轴号起始字母（A~Z）。"
                        : "数字轴号起始值，可自行指定。",
                    Get = () => _yStartText,
                    Set = v => _yStartText = v as string ?? string.Empty
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "编号步长",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(int),
                    Description = "相邻 Y 向轴号的数字或字母增量。",
                    Get = () => _draft.YNumberStep,
                    Set = v => _draft.YNumberStep = ToInt(v, _draft.YNumberStep)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "编号位数",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(int),
                    ConverterType = typeof(AxisGridNumberDigitsConverter),
                    Visible = !alphabetic,
                    Description = "数字轴号补零位数；字母轴号不受影响。",
                    Get = () => _draft.YNumberDigits,
                    Set = v => _draft.YNumberDigits = Math.Max(1, ToInt(v, _draft.YNumberDigits))
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "跳过 I/O/Z",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(bool),
                    Visible = alphabetic,
                    Description = "结构制图惯例：字母轴号不使用 I、O、Z，避免与 1、0、2 混淆。",
                    Get = () => _draft.YSkipIoZ,
                    Set = v => _draft.YSkipIoZ = v is bool b && b
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "轴距序列 (mm)",
                    Category = "Y 向轴号与轴距",
                    ValueType = typeof(string),
                    Description = "相邻轴线间距，空格或逗号分隔，支持 2*6000 的重复写法。",
                    Get = () => _ySpacingsText,
                    Set = v => _ySpacingsText = v as string ?? string.Empty
                },

                // 轴号样式
                new StructureParameterModel.FieldSpec
                {
                    Label = "绘制轴号",
                    Category = "轴号绘制样式",
                    ValueType = typeof(bool),
                    Description = "是否绘制轴号气泡与轴号文字。",
                    Get = () => _draft.DrawBubbles,
                    Set = v => _draft.DrawBubbles = v is bool b && b
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "气泡半径 (mm)",
                    Category = "轴号绘制样式",
                    ValueType = typeof(double),
                    Description = "轴号圆圈半径。",
                    Get = () => _draft.BubbleRadius,
                    Set = v => _draft.BubbleRadius = ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "文字高度 (mm)",
                    Category = "轴号绘制样式",
                    ValueType = typeof(double),
                    Description = "轴号与标高文字高度。",
                    Get = () => _draft.LabelTextHeight,
                    Set = v => _draft.LabelTextHeight = ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "外伸长度 (mm)",
                    Category = "轴号绘制样式",
                    ValueType = typeof(double),
                    Description = "轴线超出最外侧轴线的长度，用于放置轴号气泡。",
                    Get = () => _draft.Extension,
                    Set = v => _draft.Extension = ToDouble(v)
                }
            };
        }

        // ---------------- 参数读取与校验 ----------------

        private bool TryBuildParameters(out AxisGridParams parameters, out string error)
        {
            parameters = null;
            error = null;

            if (!AxisGridParams.TryParseSpacings(_xSpacingsText, out List<double> xSpacings, out error))
            {
                error = "X 向轴距：" + error;
                return false;
            }
            if (!AxisGridParams.TryParseSpacings(_ySpacingsText, out List<double> ySpacings, out error))
            {
                error = "Y 向轴距：" + error;
                return false;
            }

            int yStartNumber = 1;
            string yStartLetter = "A";
            string yRaw = (_yStartText ?? string.Empty).Trim();
            if (_draft.YLabelMode == AxisGridLabelMode.Alphabetic)
            {
                if (yRaw.Length == 0 || !char.IsLetter(yRaw[0]))
                {
                    error = "Y 向起始字母请填写 A~Z 中的字母。";
                    return false;
                }
                yStartLetter = yRaw.Substring(0, 1).ToUpperInvariant();
            }
            else if (!int.TryParse(yRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out yStartNumber))
            {
                error = "Y 向起始编号请输入整数。";
                return false;
            }

            var levels = new List<double>();
            if (_draft.Mode == AxisGridMode.ThreeDimensional &&
                !AxisGridParams.TryParseLevels(_levelsText, out levels, out error))
            {
                error = "楼层标高：" + error;
                return false;
            }

            var levelLabels = new List<string>();
            if (!string.IsNullOrWhiteSpace(_levelLabelsText))
            {
                levelLabels.AddRange(_levelLabelsText
                    .Replace('，', ',')
                    .Replace('；', ';')
                    .Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0));
            }

            int yStep = _draft.YNumberStep;
            if (yStep == 0) yStep = 1;

            parameters = new AxisGridParams
            {
                Mode = _draft.Mode,
                OriginX = _draft.OriginX,
                OriginY = _draft.OriginY,
                OriginZ = _draft.OriginZ,
                XStartNumber = _draft.XStartNumber,
                XNumberStep = _draft.XNumberStep,
                XNumberDigits = Math.Max(1, _draft.XNumberDigits),
                XSpacings = xSpacings,
                YLabelMode = _draft.YLabelMode,
                YStartNumber = yStartNumber,
                YNumberDigits = Math.Max(1, _draft.YNumberDigits),
                YStartLetter = yStartLetter,
                YNumberStep = yStep,
                YSkipIoZ = _draft.YSkipIoZ,
                YSpacings = ySpacings,
                Levels = levels,
                LevelLabels = levelLabels,
                SlopePercent = _draft.SlopePercent,
                SlopeDirection = _draft.SlopeDirection,
                DrawBubbles = _draft.DrawBubbles,
                BubbleRadius = _draft.BubbleRadius,
                LabelTextHeight = _draft.LabelTextHeight,
                Extension = _draft.Extension
            };
            return true;
        }

        // ---------------- 示意图与提示 ----------------

        private void RefreshPreview()
        {
            if (SchematicView == null || TxtPreview == null) return;

            if (!TryBuildParameters(out AxisGridParams parameters, out string error))
            {
                SchematicView.ShowMessage("输入待完善：" + error);
                TxtPreview.Text = "输入待完善：" + error;
                return;
            }

            string invalid = parameters.Validate();
            if (invalid != null)
            {
                SchematicView.ShowMessage("输入待完善：" + invalid);
                TxtPreview.Text = "输入待完善：" + invalid;
                return;
            }

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);
            SchematicView.RenderAxisGrid(parameters);

            string slope = Math.Abs(parameters.SlopePercent) < 1e-9
                ? "水平"
                : $"{parameters.SlopePercent:0.###}%（{(parameters.SlopeDirection == AxisGridSlopeDirection.AlongX ? "沿 X 向" : "沿 Y 向")}）";

            string modeText = parameters.Mode == AxisGridMode.ThreeDimensional
                ? $"三维：{parameters.Levels.Count} 层标高，{geometry.VerticalAxisCount} 条竖向轴线"
                : "二维平面轴网";

            TxtPreview.Text =
                $"X 向 {geometry.XLabels.Count} 道轴线（{geometry.XLabels[0]} ~ {geometry.XLabels[geometry.XLabels.Count - 1]}），" +
                $"Y 向 {geometry.YLabels.Count} 道轴线（{geometry.YLabels[0]} ~ {geometry.YLabels[geometry.YLabels.Count - 1]}）；" +
                $"共 {geometry.Segments.Count} 条轴线、{geometry.Bubbles.Count} 个轴号；坡度：{slope}；{modeText}。";
        }

        // ---------------- 编辑既有轴网 ----------------

        private void LoadParams(AxisGridParams p)
        {
            _draft.Mode = p.Mode;
            _draft.OriginX = p.OriginX;
            _draft.OriginY = p.OriginY;
            _draft.OriginZ = p.OriginZ;
            _draft.XStartNumber = p.XStartNumber;
            _draft.XNumberStep = p.XNumberStep;
            _draft.XNumberDigits = p.XNumberDigits;
            _draft.YLabelMode = p.YLabelMode;
            _draft.YStartNumber = p.YStartNumber;
            _draft.YNumberDigits = p.YNumberDigits;
            _draft.YStartLetter = string.IsNullOrWhiteSpace(p.YStartLetter) ? "A" : p.YStartLetter;
            _draft.YNumberStep = p.YNumberStep;
            _draft.YSkipIoZ = p.YSkipIoZ;
            _draft.Levels = p.Levels == null ? new List<double>() : new List<double>(p.Levels);
            _draft.LevelLabels = p.LevelLabels == null ? new List<string>() : new List<string>(p.LevelLabels);
            _draft.SlopePercent = p.SlopePercent;
            _draft.SlopeDirection = p.SlopeDirection;
            _draft.DrawBubbles = p.DrawBubbles;
            _draft.BubbleRadius = p.BubbleRadius;
            _draft.LabelTextHeight = p.LabelTextHeight;
            _draft.Extension = p.Extension;

            _xSpacingsText = JoinDoubles(p.XSpacings);
            _ySpacingsText = JoinDoubles(p.YSpacings);
            _levelsText = JoinDoubles(p.Levels);
            _levelLabelsText = p.LevelLabels == null ? string.Empty : string.Join(" ", p.LevelLabels);
            _yStartText = p.YLabelMode == AxisGridLabelMode.Alphabetic
                ? _draft.YStartLetter
                : p.YStartNumber.ToString(CultureInfo.InvariantCulture);

            if (!_ready) return;
            RebuildFields();
            RefreshPreview();
        }

        // ---------------- 设置持久化 ----------------

        private void RestoreSettings()
        {
            string savedMode = UserSettings.GetString("AxisGrid.Mode", "TwoDimensional");
            _draft.Mode = string.Equals(savedMode, "ThreeDimensional", StringComparison.OrdinalIgnoreCase)
                ? AxisGridMode.ThreeDimensional
                : AxisGridMode.TwoDimensional;

            _draft.OriginX = UserSettings.GetDouble("AxisGrid.OriginX", 0);
            _draft.OriginY = UserSettings.GetDouble("AxisGrid.OriginY", 0);
            _draft.OriginZ = UserSettings.GetDouble("AxisGrid.OriginZ", 0);
            _draft.XStartNumber = UserSettings.GetInt("AxisGrid.XStart", 1);
            _draft.XNumberStep = UserSettings.GetInt("AxisGrid.XStep", 1);
            _draft.XNumberDigits = ParseIntOr(UserSettings.GetString("AxisGrid.XDigits", "1"), 1);
            _xSpacingsText = UserSettings.GetString("AxisGrid.XSpacings", "6000 6000 6000");

            string yMode = UserSettings.GetString("AxisGrid.YMode", "Numeric");
            _draft.YLabelMode = string.Equals(yMode, "Alphabetic", StringComparison.OrdinalIgnoreCase)
                ? AxisGridLabelMode.Alphabetic
                : AxisGridLabelMode.Numeric;
            _yStartText = UserSettings.GetString("AxisGrid.YStart", "1");
            _draft.YNumberStep = UserSettings.GetInt("AxisGrid.YStep", 1);
            _draft.YNumberDigits = ParseIntOr(UserSettings.GetString("AxisGrid.YDigits", "1"), 1);
            _draft.YSkipIoZ = UserSettings.GetBool("AxisGrid.SkipIoZ", true);
            _ySpacingsText = UserSettings.GetString("AxisGrid.YSpacings", "6000 6000");

            _levelsText = UserSettings.GetString("AxisGrid.Levels", "0 4000 8000");
            _levelLabelsText = UserSettings.GetString("AxisGrid.LevelLabels", string.Empty);
            _draft.SlopePercent = UserSettings.GetDouble("AxisGrid.Slope", 0);
            _draft.SlopeDirection = string.Equals(
                UserSettings.GetString("AxisGrid.SlopeDir", "AlongX"), "AlongY", StringComparison.OrdinalIgnoreCase)
                ? AxisGridSlopeDirection.AlongY
                : AxisGridSlopeDirection.AlongX;

            _draft.BubbleRadius = UserSettings.GetDouble("AxisGrid.BubbleRadius", 400);
            _draft.LabelTextHeight = UserSettings.GetDouble("AxisGrid.TextHeight", 250);
            _draft.Extension = UserSettings.GetDouble("AxisGrid.Extension", 1000);
            _draft.DrawBubbles = UserSettings.GetBool("AxisGrid.DrawBubbles", true);
        }

        private void SaveSettings()
        {
            UserSettings.SetString("AxisGrid.Mode", _draft.Mode.ToString());
            UserSettings.SetDouble("AxisGrid.OriginX", _draft.OriginX);
            UserSettings.SetDouble("AxisGrid.OriginY", _draft.OriginY);
            UserSettings.SetDouble("AxisGrid.OriginZ", _draft.OriginZ);
            UserSettings.SetInt("AxisGrid.XStart", _draft.XStartNumber);
            UserSettings.SetInt("AxisGrid.XStep", _draft.XNumberStep);
            UserSettings.SetString("AxisGrid.XDigits", _draft.XNumberDigits.ToString(CultureInfo.InvariantCulture));
            UserSettings.SetString("AxisGrid.XSpacings", _xSpacingsText ?? string.Empty);
            UserSettings.SetString("AxisGrid.YMode", _draft.YLabelMode.ToString());
            UserSettings.SetString("AxisGrid.YStart", _yStartText ?? string.Empty);
            UserSettings.SetInt("AxisGrid.YStep", _draft.YNumberStep);
            UserSettings.SetString("AxisGrid.YDigits", _draft.YNumberDigits.ToString(CultureInfo.InvariantCulture));
            UserSettings.SetBool("AxisGrid.SkipIoZ", _draft.YSkipIoZ);
            UserSettings.SetString("AxisGrid.YSpacings", _ySpacingsText ?? string.Empty);
            UserSettings.SetString("AxisGrid.Levels", _levelsText ?? string.Empty);
            UserSettings.SetString("AxisGrid.LevelLabels", _levelLabelsText ?? string.Empty);
            UserSettings.SetDouble("AxisGrid.Slope", _draft.SlopePercent);
            UserSettings.SetString("AxisGrid.SlopeDir", _draft.SlopeDirection.ToString());
            UserSettings.SetDouble("AxisGrid.BubbleRadius", _draft.BubbleRadius);
            UserSettings.SetDouble("AxisGrid.TextHeight", _draft.LabelTextHeight);
            UserSettings.SetDouble("AxisGrid.Extension", _draft.Extension);
            UserSettings.SetBool("AxisGrid.DrawBubbles", _draft.DrawBubbles);
            UserSettings.Save();
        }

        // ---------------- 按钮 ----------------

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (!TryBuildParameters(out AxisGridParams parameters, out string error))
            {
                MessageBox.Show(this, error, "轴网参数有误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string invalid = parameters.Validate();
            if (invalid != null)
            {
                MessageBox.Show(this, invalid, "轴网参数有误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Parameters = parameters;
            SaveSettings();
            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        // ---------------- 小工具 ----------------

        private static string JoinDoubles(IEnumerable<double> values)
        {
            if (values == null) return string.Empty;
            return string.Join(" ", values.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        private static int ParseIntOr(string text, int fallback)
            => int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
                ? v
                : fallback;

        private static double ToDouble(object value)
        {
            try { return value == null ? 0 : Convert.ToDouble(value, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        private static int ToInt(object value, int fallback)
        {
            try { return value == null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }
    }
}
