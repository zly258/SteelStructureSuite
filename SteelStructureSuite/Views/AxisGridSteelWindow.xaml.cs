using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public enum AxisGridSteelMode
    {
        Columns = 0,
        Beams = 1,
        Platform = 2
    }

    /// <summary>
    /// 轴网快速建模参数窗口：交点生柱、沿轴生梁、柱生平台板共用一个紧凑参数面板。
    /// </summary>
    public partial class AxisGridSteelWindow : Window
    {
        private readonly AxisGridSteelMode _mode;

        public AxisGridSteelOptions Options { get; private set; }

        public AxisGridSteelWindow(AxisGridSteelMode mode, string summary)
        {
            InitializeComponent();
            _mode = mode;

            List<string> sections = SectionCatalogService.GetAllNames();
            foreach (string s in sections)
            {
                CmbSection.Items.Add(s);
            }
            foreach (string mat in new[] { "Q355B", "Q235B", "Q345B", "Q390B", "304", "316L" })
            {
                CmbMaterial.Items.Add(mat);
            }

            CmbSection.Text = "HW200x200x8x12";
            CmbMaterial.Text = "Q355B";
            TxtSummary.Text = summary ?? string.Empty;

            ApplyMode();

            UserSettings.RestoreWindowState(this, "AxisGridSteelWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "AxisGridSteelWindow");
        }

        private void ApplyMode()
        {
            bool isPlatform = _mode == AxisGridSteelMode.Platform;
            bool isBeam = _mode == AxisGridSteelMode.Beams;

            Title = isPlatform ? "由立柱快速生成平台钢板"
                : isBeam ? "由轴网批量生成横梁"
                : "由轴网批量生成立柱";

            LblThickness.IsEnabled = isPlatform;
            TxtThickness.IsEnabled = isPlatform;
            LblThickness.Visibility = isPlatform ? Visibility.Visible : Visibility.Collapsed;
            TxtThickness.Visibility = isPlatform ? Visibility.Visible : Visibility.Collapsed;

            ChkSplitLevel.IsEnabled = _mode == AxisGridSteelMode.Columns && !isPlatform;
            ChkSplitLevel.Visibility = _mode == AxisGridSteelMode.Columns ? Visibility.Visible : Visibility.Collapsed;

            LblTopZ.Text = isBeam ? "横梁标高 (mm)" : "顶部标高 (mm)";
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (!TryDouble(TxtBaseZ.Text, "起始标高", out double baseZ, out string error) ||
                !TryDouble(TxtTopZ.Text, "顶部/横梁标高", out double topZ, out error) ||
                !TryDouble(TxtThickness.Text, "板厚", out double thickness, out error))
            {
                MessageBox.Show(this, error, "参数有误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string section = (CmbSection.Text ?? string.Empty).Trim();
            if (section.Length == 0)
            {
                MessageBox.Show(this, "请填写截面规格。", "参数有误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Options = new AxisGridSteelOptions
            {
                Section = section,
                Material = (CmbMaterial.Text ?? "Q355B").Trim(),
                BaseZ = baseZ,
                TopZ = topZ,
                Thickness = Math.Max(2.0, thickness),
                SplitByLevel = ChkSplitLevel.IsChecked == true,
                AutoGroup = ChkAutoGroup.IsChecked == true
            };
            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private static bool TryDouble(string text, string fieldName, out double value, out string error)
        {
            error = null;
            if (double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value))
            {
                return true;
            }
            error = $"{fieldName}请输入有效数值。";
            return false;
        }
    }
}
