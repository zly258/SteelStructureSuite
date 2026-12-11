using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    public enum AxisGridModelingMode
    {
        Columns = 0,
        Beams = 1,
        Platform = 2,
        Braces = 3
    }

    /// <summary>
    /// 轴网快速结构建模模态窗口：支持轴网生柱、轴网生梁、轴网生平台与轴网生斜撑 4 种模式切换，
    /// 并实时预览规划生成的构件数量与拓扑范围。
    /// </summary>
    public partial class AxisGridModelingWindow : Window
    {
        private readonly AxisGridParams _gridParams;
        private bool _ready;

        public AxisGridModelingMode SelectedMode { get; private set; }
        public AxisGridColumnOptions ColumnOptions { get; private set; } = new AxisGridColumnOptions();
        public AxisGridBeamOptions BeamOptions { get; private set; } = new AxisGridBeamOptions();
        public AxisGridPlatformOptions PlatformOptions { get; private set; } = new AxisGridPlatformOptions();
        public AxisGridBraceOptions BraceOptions { get; private set; } = new AxisGridBraceOptions();

        public AxisGridModelingWindow(
            AxisGridParams gridParams,
            AxisGridModelingMode initialMode = AxisGridModelingMode.Columns)
        {
            InitializeComponent();
            _gridParams = gridParams ?? new AxisGridParams();

            List<string> materials = MaterialCatalogService.GetMaterialNames();
            BindMaterialCombo(CmbColMaterial, materials, "Q355B");
            BindMaterialCombo(CmbBeamMaterial, materials, "Q355B");
            BindMaterialCombo(CmbPlatMaterial, materials, "Q235B");
            BindMaterialCombo(CmbBraceMaterial, materials, "Q235B");

            // 三维轴网生梁默认标高偏移为 0（直接采用楼层标高）；二维轴网默认 4000mm
            TxtBeamElevOffset.Text = _gridParams.Mode == AxisGridMode.ThreeDimensional ? "0" : "4000";

            UpdateGridInfoBanner();
            SetActiveMode(initialMode);

            _ready = true;
            RefreshPreview();

            UserSettings.RestoreWindowState(this, "AxisGridModelingWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "AxisGridModelingWindow");
        }

        private void UpdateGridInfoBanner()
        {
            int xCount = (_gridParams.XSpacings?.Count ?? 0) + 1;
            int yCount = (_gridParams.YSpacings?.Count ?? 0) + 1;
            double totalX = _gridParams.XSpacings?.Sum() ?? 0.0;
            double totalY = _gridParams.YSpacings?.Sum() ?? 0.0;
            string modeDesc = _gridParams.Mode == AxisGridMode.ThreeDimensional
                ? string.Format(CultureInfo.InvariantCulture, "三维轴网（{0} 层标高）", _gridParams.Levels?.Count ?? 0)
                : "二维轴网";
            string slopeDesc = Math.Abs(_gridParams.SlopePercent) > 1e-6
                ? string.Format(CultureInfo.InvariantCulture, "，坡度 {0:0.##}%", _gridParams.SlopePercent)
                : string.Empty;

            TxtGridInfo.Text = string.Format(
                CultureInfo.InvariantCulture,
                "当前轴网：{0} | X 向 {1} 轴（总跨 {2:0} mm） × Y 向 {3} 轴（总长 {4:0} mm）{5}",
                modeDesc, xCount, totalX, yCount, totalY, slopeDesc);
        }

        private void SetActiveMode(AxisGridModelingMode mode)
        {
            SelectedMode = mode;
            RadColumns.IsChecked = mode == AxisGridModelingMode.Columns;
            RadBeams.IsChecked = mode == AxisGridModelingMode.Beams;
            RadPlatform.IsChecked = mode == AxisGridModelingMode.Platform;
            RadBraces.IsChecked = mode == AxisGridModelingMode.Braces;
            UpdateVisiblePanel();
        }

        private void UpdateVisiblePanel()
        {
            if (PanelColumns == null) return;
            PanelColumns.Visibility = SelectedMode == AxisGridModelingMode.Columns ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            PanelBeams.Visibility = SelectedMode == AxisGridModelingMode.Beams ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            PanelPlatform.Visibility = SelectedMode == AxisGridModelingMode.Platform ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            PanelBraces.Visibility = SelectedMode == AxisGridModelingMode.Braces ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }

        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            if (RadColumns.IsChecked == true) SelectedMode = AxisGridModelingMode.Columns;
            else if (RadBeams.IsChecked == true) SelectedMode = AxisGridModelingMode.Beams;
            else if (RadPlatform.IsChecked == true) SelectedMode = AxisGridModelingMode.Platform;
            else if (RadBraces.IsChecked == true) SelectedMode = AxisGridModelingMode.Braces;

            UpdateVisiblePanel();
            if (_ready) RefreshPreview();
        }

        private void OnInputChanged(object sender, RoutedEventArgs e)
        {
            if (_ready) RefreshPreview();
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_ready) RefreshPreview();
        }

        private void RefreshPreview()
        {
            if (TxtSummary == null) return;
            try
            {
                switch (SelectedMode)
                {
                    case AxisGridModelingMode.Columns:
                    {
                        AxisGridColumnOptions opt = BuildColumnOptions();
                        List<PlannedGridColumn> cols = AxisGridModelingPlanner.PlanColumns(_gridParams, opt);
                        int corners = cols.Count(c => c.IsCorner);
                        int edges = cols.Count(c => c.IsEdge);
                        int interior = cols.Count - corners - edges;
                        TxtSummary.Text = string.Format(
                            CultureInfo.InvariantCulture,
                            "预计生成/同步立柱 {0} 根（角柱 {1}、边柱 {2}、中柱 {3}）。",
                            cols.Count, corners, edges, interior);
                        break;
                    }
                    case AxisGridModelingMode.Beams:
                    {
                        AxisGridBeamOptions opt = BuildBeamOptions();
                        List<PlannedGridBeam> beams = AxisGridModelingPlanner.PlanBeams(_gridParams, opt);
                        int primary = beams.Count(b => !b.IsSecondary);
                        int secondary = beams.Count(b => b.IsSecondary);
                        TxtSummary.Text = string.Format(
                            CultureInfo.InvariantCulture,
                            "预计生成/同步钢梁 {0} 根（主梁 {1} 根、次梁 {2} 根，梁顶齐平 TOS）。",
                            beams.Count, primary, secondary);
                        break;
                    }
                    case AxisGridModelingMode.Platform:
                    {
                        AxisGridPlatformOptions opt = BuildPlatformOptions();
                        PlannedGridPlatform plat = AxisGridModelingPlanner.PlanPlatform(_gridParams, opt);
                        TxtSummary.Text = string.Format(
                            CultureInfo.InvariantCulture,
                            "预计生成/同步平台钢板 1 块（{0:0} × {1:0} × {2:0.#} mm）及周边护栏 {3} 段。",
                            plat.Span, plat.Length, plat.Thickness, plat.OptionalHandrailSegments.Count);
                        break;
                    }
                    case AxisGridModelingMode.Braces:
                    {
                        AxisGridBraceOptions opt = BuildBraceOptions();
                        List<PlannedGridBrace> braces = AxisGridModelingPlanner.PlanBraces(_gridParams, opt);
                        TxtSummary.Text = string.Format(
                            CultureInfo.InvariantCulture,
                            "预计生成/同步柱间斜撑 {0} 组（需先在当前轴网生成托管立柱）。",
                            braces.Count);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                TxtSummary.Text = "参数待修正：" + ex.Message;
            }
        }

        private AxisGridColumnOptions BuildColumnOptions()
        {
            return new AxisGridColumnOptions
            {
                SectionName = string.IsNullOrWhiteSpace(PicColSection.SelectedSectionName)
                    ? "HW250x250x9x14" : PicColSection.SelectedSectionName.Trim(),
                CornerSectionName = (PicColCornerSection.SelectedSectionName ?? string.Empty).Trim(),
                EdgeSectionName = (PicColEdgeSection.SelectedSectionName ?? string.Empty).Trim(),
                Material = GetSelectedMaterial(CmbColMaterial, "Q355B"),
                DefaultHeightMm = ParseDouble(TxtColHeight.Text, 4000.0, 200.0),
                BaseElevationOffsetMm = ParseDouble(TxtColBaseOffset.Text, 0.0, -100000.0),
                SegmentedByStory = ChkColSegmented.IsChecked == true,
                XIndices = ParseIndexList(TxtColXIndices.Text),
                YIndices = ParseIndexList(TxtColYIndices.Text)
            };
        }

        private AxisGridBeamOptions BuildBeamOptions()
        {
            return new AxisGridBeamOptions
            {
                Direction = ParsePanelEnumTag(PanelBeamDirection, AxisGridBeamDirection.Both),
                PrimarySectionName = string.IsNullOrWhiteSpace(PicBeamPrimary.SelectedSectionName)
                    ? "HN350x175x7x11" : PicBeamPrimary.SelectedSectionName.Trim(),
                SecondarySectionName = string.IsNullOrWhiteSpace(PicBeamSecondary.SelectedSectionName)
                    ? "HN250x125x6x9" : PicBeamSecondary.SelectedSectionName.Trim(),
                Material = GetSelectedMaterial(CmbBeamMaterial, "Q355B"),
                ElevationOffsetMm = ParseDouble(TxtBeamElevOffset.Text, 0.0, -100000.0),
                AutoFlushTrimToColumns = ChkBeamAutoTrim.IsChecked == true,
                IncludeSecondaryBeams = ChkBeamSecondary.IsChecked == true,
                SecondarySubdivisions = ParsePanelIntTag(PanelBeamSubdivisions, 2),
                SecondaryBeamDirection = ParsePanelEnumTag(PanelBeamSecDir, AxisGridBeamDirection.XOnly)
            };
        }

        private AxisGridPlatformOptions BuildPlatformOptions()
        {
            return new AxisGridPlatformOptions
            {
                ElevationRef = ParsePanelEnumTag(PanelPlatElevRef, AxisGridPlatformElevationRef.ColumnTop),
                ElevationOffsetMm = ParseDouble(TxtPlatElevOffset.Text, 0.0, -100000.0),
                OverhangMarginMm = ParseDouble(TxtPlatOverhang.Text, 150.0, 0.0),
                ThicknessMm = ParseDouble(TxtPlatThickness.Text, 8.0, 2.0),
                SurfaceType = ParsePanelEnumTag(PanelPlatSurface, AxisGridPlatformSurface.Checkered),
                Material = GetSelectedMaterial(CmbPlatMaterial, "Q235B"),
                XStartIndex = ParseInt(TxtPlatXStart.Text, 0),
                XEndIndex = ParseInt(TxtPlatXEnd.Text, -1),
                YStartIndex = ParseInt(TxtPlatYStart.Text, 0),
                YEndIndex = ParseInt(TxtPlatYEnd.Text, -1),
                IncludeHandrails = ChkPlatHandrails.IsChecked == true,
                HandrailHeightMm = ParseDouble(TxtPlatHandrailHeight.Text, 1100.0, 1050.0),
                HandrailSectionName = string.IsNullOrWhiteSpace(PicPlatHandrailSec.SelectedSectionName)
                    ? "P48x3.5" : PicPlatHandrailSec.SelectedSectionName.Trim()
            };
        }

        private AxisGridBraceOptions BuildBraceOptions()
        {
            return new AxisGridBraceOptions
            {
                Direction = ParsePanelEnumTag(PanelBraceDir, AxisGridBraceDirection.AlongX),
                Pattern = ParsePanelIntTag(PanelBracePattern, 4),
                SectionName = string.IsNullOrWhiteSpace(PicBraceSection.SelectedSectionName)
                    ? "L75x75x6" : PicBraceSection.SelectedSectionName.Trim(),
                Material = GetSelectedMaterial(CmbBraceMaterial, "Q235B"),
                BottomOffsetMm = ParseDouble(TxtBraceBotOffset.Text, 150.0, 0.0),
                TopOffsetMm = ParseDouble(TxtBraceTopOffset.Text, 150.0, 0.0),
                AutoTrimToColumns = ChkBraceAutoTrim.IsChecked == true,
                SegmentedByStory = ChkBraceSegmented.IsChecked == true
            };
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            ColumnOptions = BuildColumnOptions();
            BeamOptions = BuildBeamOptions();
            PlatformOptions = BuildPlatformOptions();
            BraceOptions = BuildBraceOptions();
            DialogResult = true;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private static void BindMaterialCombo(SearchableComboBox combo, List<string> materials, string defaultMaterial)
        {
            if (combo == null) return;
            combo.ItemsSource = materials;
            combo.SelectedItem = materials.FirstOrDefault(m => string.Equals(m, defaultMaterial, StringComparison.OrdinalIgnoreCase))
                                 ?? materials.FirstOrDefault()
                                 ?? defaultMaterial;
        }

        private static string GetSelectedMaterial(SearchableComboBox combo, string fallback)
        {
            string text = combo?.SelectedItem as string;
            return !string.IsNullOrWhiteSpace(text) ? text.Trim() : fallback;
        }

        private static string GetCheckedRadioTag(Panel panel)
        {
            if (panel == null) return null;
            foreach (UIElement child in panel.Children)
            {
                if (child is RadioButton rb && rb.IsChecked == true)
                    return rb.Tag as string;
            }
            return null;
        }

        private static TEnum ParsePanelEnumTag<TEnum>(Panel panel, TEnum fallback) where TEnum : struct
        {
            string tag = GetCheckedRadioTag(panel);
            if (!string.IsNullOrWhiteSpace(tag) && Enum.TryParse(tag, true, out TEnum parsed))
                return parsed;
            return fallback;
        }

        private static int ParsePanelIntTag(Panel panel, int fallback)
        {
            string tag = GetCheckedRadioTag(panel);
            if (!string.IsNullOrWhiteSpace(tag) &&
                int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static double ParseDouble(string text, double fallback, double min)
        {
            if (double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return Math.Max(min, v);
            return fallback;
        }

        private static int ParseInt(string text, int fallback)
        {
            if (int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                return v;
            return fallback;
        }

        private static List<int> ParseIndexList(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] tokens = text
                .Replace('，', ',')
                .Replace('；', ',')
                .Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<int>();
            foreach (string t in tokens)
            {
                if (int.TryParse(t.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) && idx >= 0)
                    list.Add(idx);
            }
            return list.Count > 0 ? list : null;
        }
    }
}
