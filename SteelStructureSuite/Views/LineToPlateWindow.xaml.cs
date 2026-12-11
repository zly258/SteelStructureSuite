using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class LineToPlateWindow : Window
    {
        public string Material { get; private set; } = MaterialCatalogService.DefaultMaterialName;
        public double PlateThickness { get; private set; } = 10.0;
        public double PlateHeight { get; private set; } = 1000.0;
        public double BaseElevation { get; private set; } = 0.0;
        public PlanBaselineAlignment PlanAlign { get; private set; } = PlanBaselineAlignment.Center;
        public bool EnableCorrugation { get; private set; }
        public double WaveHeight { get; private set; } = 0.0;
        public double WaveLength { get; private set; } = 0.0;
        public bool AutoGroupAsAssembly { get; private set; } = true;
        public bool DeleteSourceLines { get; private set; }

        private readonly List<string> _materials;

        public LineToPlateWindow(int totalCount, int lineCount, int polyCount, int arcCount, double detectedElevation)
        {
            InitializeComponent();
            TxtSummary.Text =
                $"共识别 {totalCount} 条有效平面路径：直线 {lineCount} 条，多段线 {polyCount} 条，圆弧 {arcCount} 条。";

            _materials = MaterialCatalogService.GetMaterialNames();
            CmbMaterial.ItemsSource = _materials;

            RestoreSettings(detectedElevation);
            UpdateCorrugatedState();

            UserSettings.RestoreWindowState(this, "LineToPlateWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "LineToPlateWindow");
        }

        private void RestoreSettings(double detectedElevation)
        {
            string savedMat = MaterialCatalogService.ResolveOrDefault(UserSettings.GetString("Line2Plate.Material", MaterialCatalogService.DefaultMaterialName)).Name;
            CmbMaterial.SelectedItem = _materials.FirstOrDefault(x => string.Equals(x, savedMat, StringComparison.OrdinalIgnoreCase)) ?? _materials.FirstOrDefault();

            TxtThickness.Text = UserSettings.GetString("Line2Plate.Thickness", "10");
            TxtHeight.Text = UserSettings.GetString("Line2Plate.Height", "1000");
            string defaultEl = Math.Abs(detectedElevation) > 1e-3
                ? Math.Round(detectedElevation, 1).ToString("0.#", CultureInfo.InvariantCulture)
                : UserSettings.GetString("Line2Plate.BaseElevation", "0");
            TxtBaseElevation.Text = defaultEl;
            int alignIdx = UserSettings.GetInt("Line2Plate.PlanAlign", 0);
            if (alignIdx == 1) RbPlanLeft.IsChecked = true;
            else if (alignIdx == 2) RbPlanRight.IsChecked = true;
            else RbPlanCenter.IsChecked = true;

            ChkCorrugated.IsChecked = UserSettings.GetBool("Line2Plate.Corrugated", false);
            TxtWaveHeight.Text = UserSettings.GetString("Line2Plate.WaveHeight", "50");
            TxtWaveLength.Text = UserSettings.GetString("Line2Plate.WaveLength", "200");
            ChkAutoGroup.IsChecked = UserSettings.GetBool("Line2Plate.AutoGroup", true);
            ChkDeleteSourceLines.IsChecked = UserSettings.GetBool("Line2Plate.DeleteSource", false);
        }

        private int GetPlanAlignIndex() => RbPlanLeft.IsChecked == true ? 1 : (RbPlanRight.IsChecked == true ? 2 : 0);

        private void SaveSettings()
        {
            UserSettings.SetString("Line2Plate.Material", Material);
            UserSettings.SetString("Line2Plate.Thickness", PlateThickness.ToString("0.#", CultureInfo.InvariantCulture));
            UserSettings.SetString("Line2Plate.Height", PlateHeight.ToString("0.#", CultureInfo.InvariantCulture));
            UserSettings.SetString("Line2Plate.BaseElevation", BaseElevation.ToString("0.#", CultureInfo.InvariantCulture));
            UserSettings.SetInt("Line2Plate.PlanAlign", GetPlanAlignIndex());
            UserSettings.SetBool("Line2Plate.Corrugated", EnableCorrugation);
            UserSettings.SetString("Line2Plate.WaveHeight", (TxtWaveHeight.Text ?? "50").Trim());
            UserSettings.SetString("Line2Plate.WaveLength", (TxtWaveLength.Text ?? "200").Trim());
            UserSettings.SetBool("Line2Plate.AutoGroup", AutoGroupAsAssembly);
            UserSettings.SetBool("Line2Plate.DeleteSource", DeleteSourceLines);
            UserSettings.Save();
        }

        private void OnCorrugatedChanged(object sender, RoutedEventArgs e)
        {
            UpdateCorrugatedState();
        }

        private void UpdateCorrugatedState()
        {
            if (TxtWaveHeight == null || TxtWaveLength == null) return;
            bool on = ChkCorrugated.IsChecked == true;
            TxtWaveHeight.IsEnabled = on;
            TxtWaveLength.IsEnabled = on;
        }

        private static bool TryParsePositive(string text, double minVal, out double value)
        {
            if (double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                !double.IsNaN(value) && !double.IsInfinity(value) && value >= minVal)
                return true;
            value = minVal;
            return false;
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (!TryParsePositive(TxtThickness.Text, 2.0, out double th))
            {
                MessageBox.Show(this, "请输入有效的钢板厚度（不小于 2 mm）。", "参数校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!TryParsePositive(TxtHeight.Text, 10.0, out double h))
            {
                MessageBox.Show(this, "请输入有效的钢板高度（不小于 10 mm）。", "参数校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!double.TryParse((TxtBaseElevation.Text ?? "0").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double el) ||
                double.IsNaN(el) || double.IsInfinity(el))
            {
                MessageBox.Show(this, "请输入有效的底标高数值（mm）。", "参数校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool corrugated = ChkCorrugated.IsChecked == true;
            double wh = 0.0;
            double wl = 0.0;
            if (corrugated)
            {
                if (!TryParsePositive(TxtWaveHeight.Text, 4.0, out wh) || !TryParsePositive(TxtWaveLength.Text, 20.0, out wl))
                {
                    MessageBox.Show(this, "启用瓦楞/折板时，请输入有效的波高（>= 4 mm）与波长（>= 20 mm）。", "参数校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            string matSel = CmbMaterial.SelectedItem as string;
            Material = MaterialCatalogService.ResolveOrDefault(matSel).Name;
            PlateThickness = Math.Round(th, 2);
            PlateHeight = Math.Round(h, 1);
            BaseElevation = Math.Round(el, 1);
            switch (GetPlanAlignIndex())
            {
                case 1: PlanAlign = PlanBaselineAlignment.Left; break;
                case 2: PlanAlign = PlanBaselineAlignment.Right; break;
                default: PlanAlign = PlanBaselineAlignment.Center; break;
            }
            EnableCorrugation = corrugated;
            WaveHeight = corrugated ? Math.Round(wh, 1) : 0.0;
            WaveLength = corrugated ? Math.Round(wl, 1) : 0.0;
            AutoGroupAsAssembly = ChkAutoGroup.IsChecked == true;
            DeleteSourceLines = ChkDeleteSourceLines.IsChecked == true;

            SaveSettings();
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
