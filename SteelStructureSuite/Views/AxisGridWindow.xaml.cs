using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 新建结构轴网窗口：二维/三维轴网、数字或字母轴号、可自定义轴距与坡度。
    /// </summary>
    public partial class AxisGridWindow : Window
    {
        private bool _ready;

        public AxisGridParams Parameters { get; private set; }

        public AxisGridWindow() : this(AxisGridMode.TwoDimensional) { }

        /// <summary>双击轴网或 SS_GRID_EDIT 时载入既有参数用于整体改参。</summary>
        public AxisGridWindow(AxisGridParams existing) : this(existing?.Mode ?? AxisGridMode.TwoDimensional)
        {
            if (existing != null)
            {
                Title = "编辑结构轴网";
                LoadParams(existing);
            }
        }

        public AxisGridWindow(AxisGridMode mode)
        {
            InitializeComponent();

            RestoreSettings();
            Rdo2D.IsChecked = mode == AxisGridMode.TwoDimensional;
            Rdo3D.IsChecked = mode == AxisGridMode.ThreeDimensional;
            _ready = true;
            UpdateModeState();
            RefreshPreview();

            UserSettings.RestoreWindowState(this, "AxisGridWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "AxisGridWindow");
        }

        private void LoadParams(AxisGridParams p)
        {
            Rdo2D.IsChecked = p.Mode == AxisGridMode.TwoDimensional;
            Rdo3D.IsChecked = p.Mode == AxisGridMode.ThreeDimensional;

            TxtOriginX.Text = p.OriginX.ToString("0.###", CultureInfo.InvariantCulture);
            TxtOriginY.Text = p.OriginY.ToString("0.###", CultureInfo.InvariantCulture);
            TxtOriginZ.Text = p.OriginZ.ToString("0.###", CultureInfo.InvariantCulture);

            TxtXStart.Text = p.XStartNumber.ToString(CultureInfo.InvariantCulture);
            TxtXStep.Text = p.XNumberStep.ToString(CultureInfo.InvariantCulture);
            SelectByTag(CmbXDigits, p.XNumberDigits.ToString(CultureInfo.InvariantCulture));
            TxtXSpacings.Text = JoinDoubles(p.XSpacings);

            SelectByTag(CmbYMode, p.YLabelMode == AxisGridLabelMode.Alphabetic ? "Alphabetic" : "Numeric");
            TxtYStart.Text = p.YLabelMode == AxisGridLabelMode.Alphabetic
                ? (string.IsNullOrWhiteSpace(p.YStartLetter) ? "A" : p.YStartLetter)
                : p.YStartNumber.ToString(CultureInfo.InvariantCulture);
            TxtYStep.Text = p.YNumberStep.ToString(CultureInfo.InvariantCulture);
            SelectByTag(CmbYDigits, p.YNumberDigits.ToString(CultureInfo.InvariantCulture));
            ChkSkipIoZ.IsChecked = p.YSkipIoZ;
            TxtYSpacings.Text = JoinDoubles(p.YSpacings);

            TxtLevels.Text = JoinDoubles(p.Levels);
            TxtLevelLabels.Text = p.LevelLabels == null ? string.Empty : string.Join(" ", p.LevelLabels);
            TxtSlope.Text = p.SlopePercent.ToString("0.###", CultureInfo.InvariantCulture);
            SelectByTag(CmbSlopeDir, p.SlopeDirection == AxisGridSlopeDirection.AlongY ? "AlongY" : "AlongX");

            TxtBubbleRadius.Text = p.BubbleRadius.ToString("0.###", CultureInfo.InvariantCulture);
            TxtTextHeight.Text = p.LabelTextHeight.ToString("0.###", CultureInfo.InvariantCulture);
            TxtExtension.Text = p.Extension.ToString("0.###", CultureInfo.InvariantCulture);
            ChkDrawBubbles.IsChecked = p.DrawBubbles;

            UpdateModeState();
            RefreshPreview();
        }

        private static string JoinDoubles(IEnumerable<double> values)
        {
            if (values == null) return string.Empty;
            return string.Join(" ", values.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        private AxisGridMode CurrentMode =>
            Rdo3D.IsChecked == true ? AxisGridMode.ThreeDimensional : AxisGridMode.TwoDimensional;

        private bool IsAlphabetic =>
            string.Equals((CmbYMode.SelectedItem as ComboBoxItem)?.Tag as string, "Alphabetic",
                StringComparison.OrdinalIgnoreCase);

        private void RestoreSettings()
        {
            TxtOriginX.Text = UserSettings.GetDouble("AxisGrid.OriginX", 0).ToString("0.###", CultureInfo.InvariantCulture);
            TxtOriginY.Text = UserSettings.GetDouble("AxisGrid.OriginY", 0).ToString("0.###", CultureInfo.InvariantCulture);
            TxtOriginZ.Text = UserSettings.GetDouble("AxisGrid.OriginZ", 0).ToString("0.###", CultureInfo.InvariantCulture);
            TxtXStart.Text = UserSettings.GetInt("AxisGrid.XStart", 1).ToString(CultureInfo.InvariantCulture);
            TxtXStep.Text = UserSettings.GetInt("AxisGrid.XStep", 1).ToString(CultureInfo.InvariantCulture);
            SelectByTag(CmbXDigits, UserSettings.GetInt("AxisGrid.XDigits", 1).ToString(CultureInfo.InvariantCulture));
            TxtXSpacings.Text = UserSettings.GetString("AxisGrid.XSpacings", "6000 6000 6000");

            SelectByTag(CmbYMode, UserSettings.GetString("AxisGrid.YMode", "Numeric"));
            TxtYStart.Text = UserSettings.GetString("AxisGrid.YStart", "1");
            TxtYStep.Text = UserSettings.GetInt("AxisGrid.YStep", 1).ToString(CultureInfo.InvariantCulture);
            SelectByTag(CmbYDigits, UserSettings.GetInt("AxisGrid.YDigits", 1).ToString(CultureInfo.InvariantCulture));
            ChkSkipIoZ.IsChecked = UserSettings.GetBool("AxisGrid.SkipIoZ", true);
            TxtYSpacings.Text = UserSettings.GetString("AxisGrid.YSpacings", "6000 6000");

            TxtLevels.Text = UserSettings.GetString("AxisGrid.Levels", "0 4000 8000");
            TxtLevelLabels.Text = UserSettings.GetString("AxisGrid.LevelLabels", string.Empty);
            TxtSlope.Text = UserSettings.GetDouble("AxisGrid.Slope", 0).ToString("0.###", CultureInfo.InvariantCulture);
            SelectByTag(CmbSlopeDir, UserSettings.GetString("AxisGrid.SlopeDir", "AlongX"));

            TxtBubbleRadius.Text = UserSettings.GetDouble("AxisGrid.BubbleRadius", 400).ToString("0.###", CultureInfo.InvariantCulture);
            TxtTextHeight.Text = UserSettings.GetDouble("AxisGrid.TextHeight", 250).ToString("0.###", CultureInfo.InvariantCulture);
            TxtExtension.Text = UserSettings.GetDouble("AxisGrid.Extension", 1000).ToString("0.###", CultureInfo.InvariantCulture);
            ChkDrawBubbles.IsChecked = UserSettings.GetBool("AxisGrid.DrawBubbles", true);
        }

        private void SaveSettings()
        {
            UserSettings.SetString("AxisGrid.Mode", CurrentMode.ToString());
            UserSettings.SetDouble("AxisGrid.OriginX", ParseDoubleOr(TxtOriginX.Text, 0));
            UserSettings.SetDouble("AxisGrid.OriginY", ParseDoubleOr(TxtOriginY.Text, 0));
            UserSettings.SetDouble("AxisGrid.OriginZ", ParseDoubleOr(TxtOriginZ.Text, 0));
            UserSettings.SetInt("AxisGrid.XStart", ParseIntOr(TxtXStart.Text, 1));
            UserSettings.SetInt("AxisGrid.XStep", ParseIntOr(TxtXStep.Text, 1));
            UserSettings.SetString("AxisGrid.XDigits", GetTag(CmbXDigits) ?? "1");
            UserSettings.SetString("AxisGrid.XSpacings", TxtXSpacings.Text ?? string.Empty);
            UserSettings.SetString("AxisGrid.YMode", GetTag(CmbYMode) ?? "Numeric");
            UserSettings.SetString("AxisGrid.YStart", TxtYStart.Text ?? string.Empty);
            UserSettings.SetInt("AxisGrid.YStep", ParseIntOr(TxtYStep.Text, 1));
            UserSettings.SetString("AxisGrid.YDigits", GetTag(CmbYDigits) ?? "1");
            UserSettings.SetBool("AxisGrid.SkipIoZ", ChkSkipIoZ.IsChecked == true);
            UserSettings.SetString("AxisGrid.YSpacings", TxtYSpacings.Text ?? string.Empty);
            UserSettings.SetString("AxisGrid.Levels", TxtLevels.Text ?? string.Empty);
            UserSettings.SetString("AxisGrid.LevelLabels", TxtLevelLabels.Text ?? string.Empty);
            UserSettings.SetDouble("AxisGrid.Slope", ParseDoubleOr(TxtSlope.Text, 0));
            UserSettings.SetString("AxisGrid.SlopeDir", GetTag(CmbSlopeDir) ?? "AlongX");
            UserSettings.SetDouble("AxisGrid.BubbleRadius", ParseDoubleOr(TxtBubbleRadius.Text, 400));
            UserSettings.SetDouble("AxisGrid.TextHeight", ParseDoubleOr(TxtTextHeight.Text, 250));
            UserSettings.SetDouble("AxisGrid.Extension", ParseDoubleOr(TxtExtension.Text, 1000));
            UserSettings.SetBool("AxisGrid.DrawBubbles", ChkDrawBubbles.IsChecked == true);
            UserSettings.Save();
        }

        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            UpdateModeState();
            RefreshPreview();
        }

        private void OnYModeChanged(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;

            string current = (TxtYStart.Text ?? string.Empty).Trim();
            if (IsAlphabetic)
            {
                LblYStart.Text = "起始字母";
                if (current.Length == 0 || char.IsDigit(current[0])) TxtYStart.Text = "A";
            }
            else
            {
                LblYStart.Text = "起始编号";
                if (current.Length == 0 || char.IsLetter(current[0])) TxtYStart.Text = "1";
            }
            ChkSkipIoZ.IsEnabled = IsAlphabetic;
            CmbYDigits.IsEnabled = !IsAlphabetic;
            RefreshPreview();
        }

        private void OnAnyChanged(object sender, RoutedEventArgs e)
        {
            if (!_ready) return;
            RefreshPreview();
        }

        private void UpdateModeState()
        {
            bool threeD = CurrentMode == AxisGridMode.ThreeDimensional;
            TxtLevels.IsEnabled = threeD;
            TxtLevelLabels.IsEnabled = threeD;
            LblLevels.IsEnabled = threeD;
            LblLevelLabels.IsEnabled = threeD;
            LblLevelHint.IsEnabled = threeD;
            ChkSkipIoZ.IsEnabled = IsAlphabetic;
            CmbYDigits.IsEnabled = !IsAlphabetic;
        }

        private void RefreshPreview()
        {
            if (TxtPreview == null) return;

            if (!TryBuildParameters(out AxisGridParams parameters, out string error))
            {
                TxtPreview.Text = "输入待完善：" + error;
                return;
            }

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);
            TxtXSummary.Text = $"X 向共 {geometry.XLabels.Count} 道轴线（{geometry.XLabels[0]} ~ {geometry.XLabels[geometry.XLabels.Count - 1]}）";
            TxtYSummary.Text = $"Y 向共 {geometry.YLabels.Count} 道轴线（{geometry.YLabels[0]} ~ {geometry.YLabels[geometry.YLabels.Count - 1]}）";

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

        private bool TryBuildParameters(out AxisGridParams parameters, out string error)
        {
            parameters = null;
            error = null;

            if (!TryDouble(TxtOriginX.Text, "X 基点", out double originX, out error)) return false;
            if (!TryDouble(TxtOriginY.Text, "Y 基点", out double originY, out error)) return false;
            if (!TryDouble(TxtOriginZ.Text, "Z 基点", out double originZ, out error)) return false;

            if (!TryInt(TxtXStart.Text, "X 向起始编号", out int xStart, out error)) return false;
            if (!TryInt(TxtXStep.Text, "X 向编号步长", out int xStep, out error)) return false;
            int xDigits = Math.Max(1, ParseIntOr(GetTag(CmbXDigits), 1));

            if (!AxisGridParams.TryParseSpacings(TxtXSpacings.Text, out List<double> xSpacings, out error))
            {
                error = "X 向轴距：" + error;
                return false;
            }
            if (!AxisGridParams.TryParseSpacings(TxtYSpacings.Text, out List<double> ySpacings, out error))
            {
                error = "Y 向轴距：" + error;
                return false;
            }

            if (!TryInt(TxtYStep.Text, "Y 向编号步长", out int yStep, out error)) return false;
            if (yStep == 0) yStep = 1;

            int yStartNumber = 1;
            string yStartLetter = "A";
            int yDigits = Math.Max(1, ParseIntOr(GetTag(CmbYDigits), 1));
            if (IsAlphabetic)
            {
                string raw = (TxtYStart.Text ?? string.Empty).Trim();
                if (raw.Length == 0 || !char.IsLetter(raw[0]))
                {
                    error = "Y 向起始字母请填写 A~Z 中的字母。";
                    return false;
                }
                yStartLetter = raw.Substring(0, 1).ToUpperInvariant();
            }
            else if (!TryInt(TxtYStart.Text, "Y 向起始编号", out yStartNumber, out error))
            {
                return false;
            }

            var levels = new List<double>();
            if (CurrentMode == AxisGridMode.ThreeDimensional &&
                !AxisGridParams.TryParseLevels(TxtLevels.Text, out levels, out error))
            {
                error = "楼层标高：" + error;
                return false;
            }

            var levelLabels = new List<string>();
            string labelText = TxtLevelLabels.Text ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(labelText))
            {
                levelLabels.AddRange(labelText
                    .Replace('，', ',')
                    .Replace('；', ';')
                    .Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0));
            }

            if (!TryDouble(TxtSlope.Text, "坡度", out double slope, out error)) return false;
            if (!TryDouble(TxtBubbleRadius.Text, "轴号气泡半径", out double radius, out error)) return false;
            if (!TryDouble(TxtTextHeight.Text, "轴号文字高度", out double textHeight, out error)) return false;
            if (!TryDouble(TxtExtension.Text, "轴网外伸长度", out double extension, out error)) return false;

            parameters = new AxisGridParams
            {
                Mode = CurrentMode,
                OriginX = originX,
                OriginY = originY,
                OriginZ = originZ,
                XStartNumber = xStart,
                XNumberStep = xStep,
                XNumberDigits = xDigits,
                XSpacings = xSpacings,
                YLabelMode = IsAlphabetic ? AxisGridLabelMode.Alphabetic : AxisGridLabelMode.Numeric,
                YStartNumber = yStartNumber,
                YNumberDigits = yDigits,
                YStartLetter = yStartLetter,
                YNumberStep = yStep,
                YSkipIoZ = ChkSkipIoZ.IsChecked == true,
                YSpacings = ySpacings,
                Levels = levels,
                LevelLabels = levelLabels,
                SlopePercent = slope,
                SlopeDirection = string.Equals(GetTag(CmbSlopeDir), "AlongY", StringComparison.OrdinalIgnoreCase)
                    ? AxisGridSlopeDirection.AlongY
                    : AxisGridSlopeDirection.AlongX,
                DrawBubbles = ChkDrawBubbles.IsChecked == true,
                BubbleRadius = radius,
                LabelTextHeight = textHeight,
                Extension = extension
            };
            return true;
        }

        private static bool TryDouble(string text, string fieldName, out double value, out string error)
        {
            error = null;
            if (double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                return true;
            error = $"{fieldName}请输入有效数值。";
            return false;
        }

        private static bool TryInt(string text, string fieldName, out int value, out string error)
        {
            error = null;
            if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;
            error = $"{fieldName}请输入整数。";
            return false;
        }

        private static double ParseDoubleOr(string text, double fallback)
            => double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                ? v
                : fallback;

        private static int ParseIntOr(string text, int fallback)
            => int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
                ? v
                : fallback;

        private static string GetTag(System.Windows.Controls.ComboBox combo)
            => (combo?.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag as string;

        private static void SelectByTag(System.Windows.Controls.ComboBox combo, string tag)
        {
            if (combo == null || string.IsNullOrWhiteSpace(tag)) return;
            foreach (object item in combo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem &&
                    string.Equals(comboItem.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = comboItem;
                    return;
                }
            }
        }
    }
}
