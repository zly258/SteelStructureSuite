using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class GaDrawingWindow : Window
    {
        private readonly GaModelSnapshot _snapshot;
        public GaDrawingOptions Options { get; private set; } = new GaDrawingOptions();

        public GaDrawingWindow(GaModelSnapshot snapshot)
        {
            InitializeComponent();
            _snapshot = snapshot ?? new GaModelSnapshot();
            InitChoices();
            PopulateSummaryAndDefaults();
        }

        private void InitChoices()
        {
            CmbSheetSize.ItemsSource = new[] { "A0", "A1", "A2", "A3" };
            string prefSheet = SheetSizeResolver.ResolvePreferredSheetSizeName();
            CmbSheetSize.SelectedItem = (prefSheet == "A4") ? "A2" : prefSheet;
            if (CmbSheetSize.SelectedItem == null) CmbSheetSize.SelectedItem = "A1";

            CmbScale.ItemsSource = new[]
            {
                "自动", "1:20", "1:25", "1:30", "1:40", "1:50",
                "1:60", "1:75", "1:100", "1:125", "1:150", "1:200", "1:250", "1:300", "1:500"
            };
            CmbScale.SelectedItem = "自动";
        }

        private void PopulateSummaryAndDefaults()
        {
            double sx = Math.Max(0, _snapshot.MaxX - _snapshot.MinX);
            double sy = Math.Max(0, _snapshot.MaxY - _snapshot.MinY);
            double sz = Math.Max(0, _snapshot.MaxZ - _snapshot.MinZ);
            string gridSummary;
            if (_snapshot.Grid != null && _snapshot.Grid.HasAxes)
            {
                string xLabels = string.Join(",", _snapshot.Grid.XAxes.Select(a => a.Label));
                string yLabels = string.Join(",", _snapshot.Grid.YAxes.Select(a => a.Label));
                string lvLabels = _snapshot.Grid.Levels.Count > 0
                    ? string.Join(", ", _snapshot.Grid.Levels.Select(l => l.Label))
                    : "无";
                string mode = _snapshot.Grid.IsFrom3DGrid ? "三维轴网" : "平面轴网";
                gridSummary = $"检测到{mode}：X 轴 [{xLabels}]，Y 轴 [{yLabels}]，标高 [{lvLabels}]。";
            }
            else
            {
                gridSummary = "未检测到结构轴网，将按全模型包络自动出总平面、四向立面与默认中剖面。";
            }

            TxtModelSummary.Text =
                $"已扫描全模型：{_snapshot.EntityCount} 个三维对象（其中参数化构件 {_snapshot.ParametricCount} 个），" +
                $"包络 {sx:0} × {sy:0} × {sz:0} mm。\n{gridSummary}";

            ChkLevelPlans.IsEnabled = _snapshot.Grid != null && _snapshot.Grid.IsFrom3DGrid && _snapshot.Grid.Levels.Count > 0;
            if (!ChkLevelPlans.IsEnabled) ChkLevelPlans.IsChecked = false;

            TxtProject.Text = UserSettings.GetString("Drawing.ProjectName", string.Empty);
            TxtDesigner.Text = UserSettings.GetString("Drawing.Designer", string.Empty);
            TxtReviewer.Text = UserSettings.GetString("Drawing.Reviewer", string.Empty);
            TxtApprover.Text = UserSettings.GetString("Drawing.Approver", string.Empty);
            string sharedPrefix = UserSettings.GetString("Drawing.DrawingNoPrefix", string.Empty);
            TxtPrefix.Text = UserSettings.GetString("GaDrawing.NoPrefix", string.IsNullOrWhiteSpace(sharedPrefix) ? "GA-" : sharedPrefix);
        }

        private void OnOutputModeChanged(object sender, RoutedEventArgs e)
        {
            if (PanelNewDwg == null || ChkOpenAfterSave == null) return;
            bool isNew = RbNewDwg.IsChecked == true;
            PanelNewDwg.IsEnabled = isNew;
            ChkOpenAfterSave.IsEnabled = isNew;
            if (ChkSplitDwg != null) ChkSplitDwg.IsEnabled = isNew;
        }

        private void OnBrowseClick(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                Title = "选择全模型总图保存路径",
                Filter = "AutoCAD 图纸 (*.dwg)|*.dwg",
                DefaultExt = ".dwg",
                FileName = "全模型总图.dwg"
            };
            if (sfd.ShowDialog(this) == true)
                TxtNewDwgPath.Text = sfd.FileName;
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            bool anyChecked =
                ChkOverallPlan.IsChecked == true ||
                ChkLevelPlans.IsChecked == true ||
                ChkFront.IsChecked == true ||
                ChkBack.IsChecked == true ||
                ChkLeft.IsChecked == true ||
                ChkRight.IsChecked == true ||
                ChkDefaultMidSections.IsChecked == true ||
                !string.IsNullOrWhiteSpace(TxtSectionXAxes.Text) ||
                !string.IsNullOrWhiteSpace(TxtSectionYAxes.Text) ||
                !string.IsNullOrWhiteSpace(TxtCustomLevels.Text);

            if (!anyChecked)
            {
                MessageBox.Show(this, "请至少选择一种总图视图。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!double.TryParse(TxtPlanCutOffset.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double cutOffset) || cutOffset <= 0)
                cutOffset = 1200.0;

            bool toNew = RbNewDwg.IsChecked == true;
            string dwgPath = (TxtNewDwgPath.Text ?? string.Empty).Trim();
            if (toNew && string.IsNullOrWhiteSpace(dwgPath))
            {
                MessageBox.Show(this, "请选择独立 DWG 输出路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            double scale = 0.0;
            string scaleText = CmbScale.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(scaleText) && scaleText.StartsWith("1:", StringComparison.Ordinal))
            {
                double.TryParse(scaleText.Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
            }

            string prefix = string.IsNullOrWhiteSpace(TxtPrefix.Text) ? "GA-" : TxtPrefix.Text.Trim();
            Options = new GaDrawingOptions
            {
                SheetSizeName = (CmbSheetSize.SelectedItem as string) ?? "A1",
                DrawingScale = scale,
                IncludeOverallPlan = ChkOverallPlan.IsChecked == true,
                IncludeLevelPlans = ChkLevelPlans.IsChecked == true,
                IncludeFrontElevation = ChkFront.IsChecked == true,
                IncludeBackElevation = ChkBack.IsChecked == true,
                IncludeLeftElevation = ChkLeft.IsChecked == true,
                IncludeRightElevation = ChkRight.IsChecked == true,
                IncludeDefaultMidSections = ChkDefaultMidSections.IsChecked == true,
                SectionXAxisLabels = TxtSectionXAxes.Text ?? string.Empty,
                SectionYAxisLabels = TxtSectionYAxes.Text ?? string.Empty,
                CustomSectionLevelsMm = TxtCustomLevels.Text ?? string.Empty,
                LevelPlanCutOffsetMm = cutOffset,
                IncludeDimensions = ChkDims.IsChecked == true,
                IncludeLevelMarks = ChkLevelMarks.IsChecked == true,
                IncludeMemberTags = ChkTags.IsChecked == true,
                IncludeSectionMarksOnPlan = ChkSectionMarks.IsChecked == true,
                IncludeCutHatch = ChkCutHatch.IsChecked == true,
                IncludeHiddenLines = ChkHidden.IsChecked == true,
                IncludeHiddenLinesFront = ChkHidden.IsChecked == true,
                IncludeHiddenLinesSide = ChkHidden.IsChecked == true,
                IncludeHiddenLinesPlan = ChkHidden.IsChecked == true,
                IncludeHiddenLinesIso = ChkHidden.IsChecked == true,
                IncludeAxisLines = ChkAxisLines?.IsChecked ?? true,
                IncludeIndexAndBomSheet = ChkIndexBom.IsChecked == true,
                IncludeMemberDetailTable = ChkMemberDetail?.IsChecked ?? true,
                IncludeBoltSummary = ChkBoltSummary?.IsChecked ?? true,
                MonochromePdf = ChkMonochromePdf?.IsChecked ?? true,
                ExportPdf = ChkExportPdf?.IsChecked == true,
                PdfSplitPerSheet = ChkPdfSplit?.IsChecked == true,
                SplitDwgPerSheet = ChkSplitDwg?.IsChecked == true,
                ProjectName = TxtProject.Text ?? string.Empty,
                DrawingNoPrefix = prefix,
                Designer = TxtDesigner.Text ?? string.Empty,
                Reviewer = TxtReviewer.Text ?? string.Empty,
                Approver = TxtApprover.Text ?? string.Empty,
                OutputToNewDwgFile = toNew,
                NewDwgFilePath = dwgPath,
                OpenNewDwgAfterSave = ChkOpenAfterSave.IsChecked == true
            };

            UserSettings.SetString("Drawing.ProjectName", Options.ProjectName);
            UserSettings.SetString("Drawing.Designer", Options.Designer);
            UserSettings.SetString("Drawing.Reviewer", Options.Reviewer);
            UserSettings.SetString("Drawing.Approver", Options.Approver);
            UserSettings.SetString("GaDrawing.NoPrefix", Options.DrawingNoPrefix);
            UserSettings.SetString("Drawing.DrawingNoPrefix", Options.DrawingNoPrefix);

            DialogResult = true;
        }
    }
}
