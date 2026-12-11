using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class Array3DWindow : Window
    {
        public List<double> XOffsets { get; private set; } = new List<double> { 0.0 };
        public List<double> YOffsets { get; private set; } = new List<double> { 0.0 };
        public List<double> ZOffsets { get; private set; } = new List<double> { 0.0 };
        public bool AssignNewGroupPerCopy => ChkNewGroupPerCopy?.IsChecked == true;

        private readonly int _sourceCount;
        private readonly bool _hasGroupedSource;
        private bool _isInitializing = true;

        public Array3DWindow(int sourceCount, int groupCount, bool hasGroupedSource)
        {
            InitializeComponent();
            _sourceCount = Math.Max(1, sourceCount);
            _hasGroupedSource = hasGroupedSource;

            TxtSelectionSummary.Text = groupCount > 0
                ? $"已选择 {_sourceCount} 个参数化构件（包含 {groupCount} 个组合体），将按设定方向与间距整体阵列复制。"
                : $"已选择 {_sourceCount} 个参数化构件，将按设定方向与间距整体阵列复制。";

            ChkNewGroupPerCopy.IsEnabled = hasGroupedSource;
            if (!hasGroupedSource) ChkNewGroupPerCopy.IsChecked = false;

            RestoreLastSettings();
            _isInitializing = false;
            UpdateAxisControlsAndPreview();

            UserSettings.RestoreWindowState(this, "Array3DWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "Array3DWindow");
        }

        private static void SetModeRadios(int mode, RadioButton rbNone, RadioButton rbEqual, RadioButton rbCustom)
        {
            if (mode == 1) rbEqual.IsChecked = true;
            else if (mode == 2) rbCustom.IsChecked = true;
            else rbNone.IsChecked = true;
        }

        private static int GetModeIndex(RadioButton rbEqual, RadioButton rbCustom)
            => rbEqual?.IsChecked == true ? 1 : (rbCustom?.IsChecked == true ? 2 : 0);

        private void RestoreLastSettings()
        {
            SetModeRadios(ClampIdx(UserSettings.GetInt("Array3D.XMode", 0), 2), RbXModeNone, RbXModeEqual, RbXModeCustom);
            if (ClampIdx(UserSettings.GetInt("Array3D.XDir", 0), 1) == 1) RbXDirNeg.IsChecked = true; else RbXDirPos.IsChecked = true;
            TxtXCount.Text = UserSettings.GetString("Array3D.XCount", "2");
            TxtXSpacing.Text = UserSettings.GetString("Array3D.XSpacing", "6000");

            SetModeRadios(ClampIdx(UserSettings.GetInt("Array3D.YMode", 1), 2), RbYModeNone, RbYModeEqual, RbYModeCustom);
            if (ClampIdx(UserSettings.GetInt("Array3D.YDir", 0), 1) == 1) RbYDirNeg.IsChecked = true; else RbYDirPos.IsChecked = true;
            TxtYCount.Text = UserSettings.GetString("Array3D.YCount", "2");
            TxtYSpacing.Text = UserSettings.GetString("Array3D.YSpacing", "6000");

            SetModeRadios(ClampIdx(UserSettings.GetInt("Array3D.ZMode", 0), 2), RbZModeNone, RbZModeEqual, RbZModeCustom);
            if (ClampIdx(UserSettings.GetInt("Array3D.ZDir", 0), 1) == 1) RbZDirNeg.IsChecked = true; else RbZDirPos.IsChecked = true;
            TxtZCount.Text = UserSettings.GetString("Array3D.ZCount", "1");
            TxtZSpacing.Text = UserSettings.GetString("Array3D.ZSpacing", "3600");

            if (_hasGroupedSource)
                ChkNewGroupPerCopy.IsChecked = UserSettings.GetBool("Array3D.NewGroupPerCopy", true);
        }

        private void SaveLastSettings()
        {
            UserSettings.SetInt("Array3D.XMode", GetModeIndex(RbXModeEqual, RbXModeCustom));
            UserSettings.SetInt("Array3D.XDir", RbXDirNeg.IsChecked == true ? 1 : 0);
            UserSettings.SetString("Array3D.XCount", TxtXCount.Text ?? "2");
            UserSettings.SetString("Array3D.XSpacing", TxtXSpacing.Text ?? "6000");

            UserSettings.SetInt("Array3D.YMode", GetModeIndex(RbYModeEqual, RbYModeCustom));
            UserSettings.SetInt("Array3D.YDir", RbYDirNeg.IsChecked == true ? 1 : 0);
            UserSettings.SetString("Array3D.YCount", TxtYCount.Text ?? "2");
            UserSettings.SetString("Array3D.YSpacing", TxtYSpacing.Text ?? "6000");

            UserSettings.SetInt("Array3D.ZMode", GetModeIndex(RbZModeEqual, RbZModeCustom));
            UserSettings.SetInt("Array3D.ZDir", RbZDirNeg.IsChecked == true ? 1 : 0);
            UserSettings.SetString("Array3D.ZCount", TxtZCount.Text ?? "1");
            UserSettings.SetString("Array3D.ZSpacing", TxtZSpacing.Text ?? "3600");

            if (_hasGroupedSource)
                UserSettings.SetBool("Array3D.NewGroupPerCopy", ChkNewGroupPerCopy.IsChecked == true);
            UserSettings.Save();
        }

        private static int ClampIdx(int v, int max) => Math.Max(0, Math.Min(max, v));

        private void OnAxisParamChanged(object sender, EventArgs e)
        {
            if (_isInitializing) return;
            UpdateAxisControlsAndPreview();
        }

        private void OnAxisRadioChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            UpdateAxisControlsAndPreview();
        }

        private void UpdateAxisControlsAndPreview()
        {
            if (RbXModeNone == null || TxtPreview == null) return;

            int xMode = GetModeIndex(RbXModeEqual, RbXModeCustom);
            int yMode = GetModeIndex(RbYModeEqual, RbYModeCustom);
            int zMode = GetModeIndex(RbZModeEqual, RbZModeCustom);

            UpdateAxisRowState(xMode, PanelXDir, TxtXCount, LblXSpacing, TxtXSpacing);
            UpdateAxisRowState(yMode, PanelYDir, TxtYCount, LblYSpacing, TxtYSpacing);
            UpdateAxisRowState(zMode, PanelZDir, TxtZCount, LblZSpacing, TxtZSpacing);

            XOffsets = ComputeAxisOffsets(xMode, RbXDirNeg.IsChecked == true ? -1.0 : 1.0, TxtXCount.Text, TxtXSpacing.Text, out string xErr);
            YOffsets = ComputeAxisOffsets(yMode, RbYDirNeg.IsChecked == true ? -1.0 : 1.0, TxtYCount.Text, TxtYSpacing.Text, out string yErr);
            ZOffsets = ComputeAxisOffsets(zMode, RbZDirNeg.IsChecked == true ? -1.0 : 1.0, TxtZCount.Text, TxtZSpacing.Text, out string zErr);

            int totalNodes = XOffsets.Count * YOffsets.Count * ZOffsets.Count;
            int copyPositions = Math.Max(0, totalNodes - 1);
            int totalNewEntities = copyPositions * _sourceCount;

            string err = xErr ?? yErr ?? zErr;
            if (!string.IsNullOrEmpty(err))
            {
                TxtPreview.Text = "输入提示：" + err;
                BtnOk.IsEnabled = false;
                return;
            }

            BtnOk.IsEnabled = copyPositions > 0;
            TxtPreview.Text =
                $"预计新增 {copyPositions} 处阵列位置（共复制生成 {totalNewEntities} 个构件）\n" +
                $"X 偏移: {FormatOffsets(XOffsets)}   |   Y 偏移: {FormatOffsets(YOffsets)}   |   Z 偏移: {FormatOffsets(ZOffsets)}";
        }

        private static void UpdateAxisRowState(int mode, UIElement panelDir, TextBox txtCount, TextBlock lblSpacing, TextBox txtSpacing)
        {
            bool enabled = mode != 0;
            if (panelDir != null) panelDir.IsEnabled = enabled;
            txtSpacing.IsEnabled = enabled;
            txtCount.IsEnabled = mode == 1;
            lblSpacing.Text = mode == 2 ? "离散序列" : "间距(mm)";
        }

        private static string FormatOffsets(List<double> offsets)
        {
            if (offsets == null || offsets.Count == 0) return "0";
            return string.Join(", ", offsets.Select(v => v.ToString("0.#", CultureInfo.InvariantCulture)));
        }

        private static List<double> ComputeAxisOffsets(int mode, double sign, string countText, string spacingText, out string error)
        {
            error = null;
            var result = new List<double> { 0.0 };
            if (mode == 0) return result;

            if (mode == 1)
            {
                if (!int.TryParse((countText ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cnt) || cnt < 1 || cnt > 100)
                {
                    error = "等距数量需为 1~100 的整数";
                    return result;
                }
                if (!double.TryParse((spacingText ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double step) || Math.Abs(step) < 1e-3)
                {
                    error = "等距间距需为有效数值（不能为 0）";
                    return result;
                }
                for (int i = 1; i <= cnt; i++)
                    result.Add(Math.Round(sign * step * i, 3));
                return result;
            }

            // 离散间距序列：如 "200,300,400" -> 累计偏移 0, 200, 500, 900
            string[] tokens = (spacingText ?? string.Empty)
                .Split(new[] { ',', '，', ';', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                error = "请输入离散间距序列，如 200,300,400";
                return result;
            }

            double acc = 0.0;
            foreach (string tk in tokens)
            {
                if (!double.TryParse(tk.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                {
                    error = $"无法识别的离散间距值: {tk}";
                    return new List<double> { 0.0 };
                }
                acc += sign * d;
                result.Add(Math.Round(acc, 3));
            }
            return result;
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            UpdateAxisControlsAndPreview();
            if (!BtnOk.IsEnabled) return;
            SaveLastSettings();
            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
