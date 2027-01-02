using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Autodesk.AutoCAD.Geometry;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 标准正交剖面出图设置窗口（XOY / YOZ / XOZ + 正反向 + 中心偏移/图面拾取 +
    /// 图幅比例 + 标注开关 + 标题栏信息 + 独立 DWG/PDF 输出 + 批量剖面）。
    /// </summary>
    public partial class SectionCutWindow : Window
    {
        private readonly Point3d _bboxCenter;
        private readonly int _entityCount;
        private readonly string _initialAxisLabel;
        private readonly string _initialBatchAxes;
        private bool _suppressEvents;
        private Point3d _modelMin;
        private Point3d _modelMax;
        private bool _hasModelExtents;

        public SectionCutPlaneKind SelectedPlane { get; private set; } = SectionCutPlaneKind.XOZ;
        public bool PositiveDirection { get; private set; } = true;
        public double OffsetMm { get; private set; }
        public string SectionLabel { get; private set; } = "A";
        public string AxisLabel { get; private set; } = string.Empty;
        public string BatchAxisText { get; private set; } = string.Empty;
        public bool RequestPickPosition { get; private set; }
        public bool UseLegacyLineMode { get; private set; }

        /// <summary>完整出图设置（命令层使用）。</summary>
        public SectionCutDrawingOptions Options { get; private set; } = new SectionCutDrawingOptions();

        public SectionCutWindow(
            int entityCount,
            Point3d bboxCenter,
            SectionCutPlaneKind initialPlane,
            bool initialPositive,
            double initialOffsetMm,
            string initialLabel = "A",
            string initialAxisLabel = "",
            string initialBatchAxes = "",
            SectionCutDrawingOptions initialOptions = null,
            Point3d? modelMin = null,
            Point3d? modelMax = null)
        {
            _entityCount = entityCount;
            _bboxCenter = bboxCenter;
            _initialAxisLabel = initialAxisLabel ?? string.Empty;
            _initialBatchAxes = initialBatchAxes ?? string.Empty;
            if (modelMin.HasValue && modelMax.HasValue)
            {
                _modelMin = modelMin.Value;
                _modelMax = modelMax.Value;
                _hasModelExtents = true;
            }

            InitializeComponent();
            UserSettings.AlignWindowToAutoCadScreen(this, "SectionCutWindow");
            Closing += (s, e) => UserSettings.SaveWindowState(this, "SectionCutWindow");

            _suppressEvents = true;
            try
            {
                TxtSelectionSummary.Text =
                    $"已选 {_entityCount} 个实体｜包围盒中心：X={_bboxCenter.X:0.#}, Y={_bboxCenter.Y:0.#}, Z={_bboxCenter.Z:0.#} mm";

                RbPlaneXoy.IsChecked = initialPlane == SectionCutPlaneKind.XOY;
                RbPlaneYoz.IsChecked = initialPlane == SectionCutPlaneKind.YOZ;
                RbPlaneXoz.IsChecked = initialPlane == SectionCutPlaneKind.XOZ;

                RbDirPositive.IsChecked = initialPositive;
                RbDirNegative.IsChecked = !initialPositive;

                TxtOffsetMm.Text = Math.Round(initialOffsetMm, 1).ToString("0.#", CultureInfo.InvariantCulture);
                TxtSectionLabel.Text = string.IsNullOrWhiteSpace(initialLabel) ? "A" : initialLabel.Trim().ToUpperInvariant();
                TxtAxisLabel.Text = _initialAxisLabel;
                TxtBatchAxes.Text = _initialBatchAxes;

                InitChoices();
                LoadTitleBlockFields();
                ApplyOptions(initialOptions);
            }
            finally
            {
                _suppressEvents = false;
            }

            RefreshDirectionAndCoordLabels();
            CmbSheetSize.SelectionChanged += (s, e) => RefreshPreview();
            CmbScale.SelectionChanged += (s, e) => RefreshPreview();
            ChkMemberTable.Checked += (s, e) => RefreshPreview();
            ChkMemberTable.Unchecked += (s, e) => RefreshPreview();
            RefreshPreview();
        }

        private void InitChoices()
        {
            CmbSheetSize.ItemsSource = new[] { "A0", "A1", "A2", "A3" };
            // 统一复用 SS_DRAWCFG 保存的默认图幅（SheetSizeResolver），避免剖面/详图两套配置
            string prefSheet = SheetSizeResolver.ResolvePreferredSheetSizeName();
            prefSheet = SteelHlrDrawingService.NormalizeSheetSizeName(prefSheet, "A2");
            if (prefSheet == "A4") prefSheet = "A3";
            CmbSheetSize.SelectedItem = prefSheet;
            if (CmbSheetSize.SelectedItem == null) CmbSheetSize.SelectedItem = "A2";

            CmbScale.ItemsSource = new[]
            {
                "自动", "1:20", "1:25", "1:30", "1:40", "1:50",
                "1:75", "1:100", "1:150", "1:200", "1:250", "1:500"
            };
            CmbScale.SelectedItem = "自动";
        }

        private void ApplyOptions(SectionCutDrawingOptions o)
        {
            if (o == null) return;
            if (!string.IsNullOrWhiteSpace(o.SheetSizeName))
                CmbSheetSize.SelectedItem = SteelHlrDrawingService.NormalizeSheetSizeName(o.SheetSizeName, "A2");
            if (o.DrawingScale > 0.1)
            {
                string label = "1:" + o.DrawingScale.ToString("0.#", CultureInfo.InvariantCulture);
                var scaleItems = CmbScale.ItemsSource as string[];
                if (scaleItems != null && Array.IndexOf(scaleItems, label) >= 0) CmbScale.SelectedItem = label;
            }
            ChkAxisLines.IsChecked = o.IncludeAxisLines;
            ChkDims.IsChecked = o.IncludeDimensions;
            ChkLevelMarks.IsChecked = o.IncludeLevelMarks;
            ChkTags.IsChecked = o.IncludeMemberTags;
            ChkCutHatch.IsChecked = o.IncludeCutHatch;
            ChkHidden.IsChecked = o.IncludeHiddenLines;
            ChkMemberTable.IsChecked = o.IncludeMemberTable;
            ChkRealHlr.IsChecked = o.UseRealHlrBackground;
            ChkMonochromePdf.IsChecked = o.MonochromePdf;
            if (!string.IsNullOrWhiteSpace(o.ProjectName)) TxtProject.Text = o.ProjectName;
            if (!string.IsNullOrWhiteSpace(o.DrawingNoPrefix)) TxtPrefix.Text = o.DrawingNoPrefix;
            if (!string.IsNullOrWhiteSpace(o.Designer)) TxtDesigner.Text = o.Designer;
            if (!string.IsNullOrWhiteSpace(o.Reviewer)) TxtReviewer.Text = o.Reviewer;
            if (!string.IsNullOrWhiteSpace(o.Approver)) TxtApprover.Text = o.Approver;
            if (o.OutputToNewDwgFile)
            {
                RbNewDwg.IsChecked = true;
                TxtNewDwgPath.Text = o.NewDwgFilePath ?? string.Empty;
                ChkOpenAfterSave.IsChecked = o.OpenNewDwgAfterSave;
                ChkSplitDwg.IsChecked = o.SplitDwgPerSheet;
            }
            ChkExportPdf.IsChecked = o.ExportPdf;
            ChkPdfSplit.IsChecked = o.PdfSplitPerSheet;
            OnOutputModeChanged(null, null);
        }

        private void LoadTitleBlockFields()
        {
            TxtProject.Text = UserSettings.GetString("Drawing.ProjectName", string.Empty);
            TxtDesigner.Text = UserSettings.GetString("Drawing.Designer", string.Empty);
            TxtReviewer.Text = UserSettings.GetString("Drawing.Reviewer", string.Empty);
            TxtApprover.Text = UserSettings.GetString("Drawing.Approver", string.Empty);
            string prefix = UserSettings.GetString("Drawing.DrawingNoPrefix", string.Empty);
            TxtPrefix.Text = string.IsNullOrWhiteSpace(prefix) ? "SS-" : prefix;
        }

        private SectionCutPlaneKind ReadPlaneFromUi()
        {
            if (RbPlaneXoy?.IsChecked == true) return SectionCutPlaneKind.XOY;
            if (RbPlaneYoz?.IsChecked == true) return SectionCutPlaneKind.YOZ;
            return SectionCutPlaneKind.XOZ;
        }

        private void RefreshDirectionAndCoordLabels()
        {
            if (RbDirPositive == null || RbDirNegative == null || TxtActualCoord == null) return;

            SectionCutPlaneKind plane = ReadPlaneFromUi();
            string axis = SectionCutPlaneHelper.GetNormalAxisName(plane);
            RbDirPositive.Content = $"正向 (+{axis})";
            RbDirNegative.Content = $"反向 (-{axis})";
            if (TxtBatchHint != null)
            {
                TxtBatchHint.Text = plane == SectionCutPlaneKind.XOY
                    ? "如 3500,7200"
                    : (plane == SectionCutPlaneKind.XOZ ? "如 A,B" : "如 1,2");
            }

            double offset = ParseDouble(TxtOffsetMm?.Text, 0.0);
            double baseVal = plane == SectionCutPlaneKind.XOY
                ? _bboxCenter.Z
                : (plane == SectionCutPlaneKind.YOZ ? _bboxCenter.X : _bboxCenter.Y);
            double actual = baseVal + offset;
            string elevHint = plane == SectionCutPlaneKind.XOY
                ? $"（标高 {(actual / 1000.0):+0.000;-0.000;0.000} m）"
                : string.Empty;
            TxtActualCoord.Text = $"{axis} = {actual:0.#} mm{elevHint}";
        }

        private void OnPlaneOrDirChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents) return;
            RefreshDirectionAndCoordLabels();
            RefreshPreview();
        }

        private void RefreshPreview()
        {
            if (PreviewCanvas == null) return;
            PreviewCanvas.Children.Clear();
            const double cw = 550.0, ch = 150.0;
            string sheet = (CmbSheetSize != null ? CmbSheetSize.SelectedItem as string : null) ?? "A2";
            double paperW, paperH;
            SheetSizeResolver.GetStandardSheetPaperMm(sheet, out paperW, out paperH);
            if (paperW < paperH) { double t = paperW; paperW = paperH; paperH = t; }
            double pad = 8.0;
            double fit = Math.Min((cw - pad * 2) / paperW, (ch - pad * 2) / paperH);
            double pw = paperW * fit, ph = paperH * fit;
            double ox = (cw - pw) * 0.5, oy = (ch - ph) * 0.5;

            var accent = new SolidColorBrush(Color.FromRgb(47, 111, 159));
            var slate = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            var paper = new Rectangle
            {
                Width = pw, Height = ph,
                Stroke = accent, StrokeThickness = 1.2,
                Fill = new SolidColorBrush(Color.FromRgb(255, 255, 255))
            };
            Canvas.SetLeft(paper, ox); Canvas.SetTop(paper, oy);
            PreviewCanvas.Children.Add(paper);

            double bl = 25.0 * fit, bo = 10.0 * fit;
            var inner = new Rectangle
            {
                Width = Math.Max(1.0, pw - bl - bo),
                Height = Math.Max(1.0, ph - bo * 2),
                Stroke = accent, StrokeThickness = 0.7
            };
            Canvas.SetLeft(inner, ox + bl); Canvas.SetTop(inner, oy + bo);
            PreviewCanvas.Children.Add(inner);

            double tbW = Math.Min(Math.Max(1.0, pw - bl - bo), 180.0 * fit);
            double tbH = 32.0 * fit;
            var tb = new Rectangle { Width = tbW, Height = tbH, Stroke = slate, StrokeThickness = 0.8 };
            Canvas.SetLeft(tb, ox + pw - bo - tbW); Canvas.SetTop(tb, oy + ph - bo - tbH);
            PreviewCanvas.Children.Add(tb);

            double tableH = 0.0;
            if (ChkMemberTable != null && ChkMemberTable.IsChecked == true)
            {
                tableH = Math.Min(52.0 * fit, Math.Max(0.0, (ph - bo * 2 - tbH) * 0.30));
                if (tableH > 2.0)
                {
                    var tableRect = new Rectangle
                    {
                        Width = tbW, Height = tableH,
                        Stroke = slate, StrokeThickness = 0.8,
                        StrokeDashArray = new System.Windows.Media.DoubleCollection { 3, 2 }
                    };
                    Canvas.SetLeft(tableRect, ox + pw - bo - tbW);
                    Canvas.SetTop(tableRect, oy + ph - bo - tbH - tableH);
                    PreviewCanvas.Children.Add(tableRect);
                }
            }

            if (!_hasModelExtents)
            {
                var hint = new TextBlock
                {
                    Text = "选择模型后显示图面示意",
                    Foreground = slate, FontSize = 10
                };
                Canvas.SetLeft(hint, ox + bl + 4); Canvas.SetTop(hint, oy + bo + 4);
                PreviewCanvas.Children.Add(hint);
                return;
            }

            double spanX = Math.Max(100.0, _modelMax.X - _modelMin.X);
            double spanY = Math.Max(100.0, _modelMax.Y - _modelMin.Y);
            double spanZ = Math.Max(100.0, _modelMax.Z - _modelMin.Z);
            SectionCutPlaneKind plane = ReadPlaneFromUi();
            double viewW = plane == SectionCutPlaneKind.XOY ? spanX : (plane == SectionCutPlaneKind.YOZ ? spanY : spanX);
            double viewH = plane == SectionCutPlaneKind.XOY ? spanY : spanZ;

            double scale = 0.0;
            string scaleText = CmbScale != null ? CmbScale.SelectedItem as string : null;
            if (!string.IsNullOrWhiteSpace(scaleText) && scaleText.StartsWith("1:", StringComparison.Ordinal))
                double.TryParse(scaleText.Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);

            double areaX0 = ox + bl + 30.0 * fit;
            double areaX1 = ox + pw - bo - 16.0 * fit;
            double areaY0 = oy + bo + tbH + tableH + 30.0 * fit;
            double areaY1 = oy + ph - bo - 26.0 * fit;
            double availW = Math.Max(20.0, areaX1 - areaX0);
            double availH = Math.Max(20.0, areaY1 - areaY0);
            if (scale <= 0.1)
            {
                double raw = Math.Max(1.0, Math.Max(viewW / Math.Max(20.0, paperW - 81.0),
                    viewH / Math.Max(30.0, paperH - 32.0 - 100.0)));
                double[] std = { 1, 2, 5, 10, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 250, 500 };
                scale = std[std.Length - 1];
                foreach (double sc in std)
                {
                    if (sc >= raw - 1e-6) { scale = sc; break; }
                }
            }
            double vw = Math.Min(availW, Math.Max(8.0, viewW / scale * fit));
            double vh = Math.Min(availH, Math.Max(8.0, viewH / scale * fit));
            double vx = areaX0 + (availW - vw) * 0.5;
            double vy = areaY0 + (availH - vh) * 0.5;
            var view = new Rectangle
            {
                Width = vw, Height = vh,
                Stroke = accent, StrokeThickness = 1.4,
                Fill = new SolidColorBrush(Color.FromArgb(20, 47, 111, 159))
            };
            Canvas.SetLeft(view, vx); Canvas.SetTop(view, vy);
            PreviewCanvas.Children.Add(view);

            var axisBrush = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            for (int i = 1; i <= 4; i++)
            {
                double ax = vx + vw * i / 5.0;
                var ln = new Line
                {
                    X1 = ax, Y1 = vy - 4, X2 = ax, Y2 = vy + vh + 9,
                    Stroke = axisBrush, StrokeThickness = 0.6,
                    StrokeDashArray = new System.Windows.Media.DoubleCollection { 4, 2, 1, 2 }
                };
                PreviewCanvas.Children.Add(ln);
            }

            var info = new TextBlock
            {
                Text = sheet + "  1:" + scale.ToString("0.#", CultureInfo.InvariantCulture),
                Foreground = slate, FontSize = 10
            };
            Canvas.SetLeft(info, ox + bl + 4); Canvas.SetTop(info, oy + 2);
            PreviewCanvas.Children.Add(info);
        }

        private void OnOffsetTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressEvents) return;
            RefreshDirectionAndCoordLabels();
        }

        private void OnOutputModeChanged(object sender, RoutedEventArgs e)
        {
            if (PanelNewDwg == null || ChkOpenAfterSave == null) return;
            bool isNew = RbNewDwg != null && RbNewDwg.IsChecked == true;
            PanelNewDwg.IsEnabled = isNew;
            ChkOpenAfterSave.IsEnabled = isNew;
            if (ChkSplitDwg != null) ChkSplitDwg.IsEnabled = isNew;
        }

        private void OnBrowseClick(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                Title = "选择剖面图独立 DWG 保存路径",
                Filter = "AutoCAD 图纸 (*.dwg)|*.dwg",
                DefaultExt = ".dwg",
                FileName = "剖面图.dwg"
            };
            if (sfd.ShowDialog(this) == true)
                TxtNewDwgPath.Text = sfd.FileName;
        }

        private void CaptureFields()
        {
            SelectedPlane = ReadPlaneFromUi();
            PositiveDirection = RbDirPositive?.IsChecked != false;
            OffsetMm = ParseDouble(TxtOffsetMm?.Text, 0.0);
            string lbl = (TxtSectionLabel?.Text ?? "A").Trim().ToUpperInvariant();
            SectionLabel = string.IsNullOrEmpty(lbl) ? "A" : lbl;
            AxisLabel = (TxtAxisLabel?.Text ?? string.Empty).Trim();
            BatchAxisText = (TxtBatchAxes?.Text ?? string.Empty).Trim();
        }

        private void BtnPickPosition_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            Options = BuildOptionsFromUi();
            RequestPickPosition = true;
            DialogResult = true;
            Close();
        }

        private void BtnLegacyLine_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            Options = BuildOptionsFromUi();
            UseLegacyLineMode = true;
            DialogResult = true;
            Close();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            bool toNew = RbNewDwg != null && RbNewDwg.IsChecked == true;
            string dwgPath = (TxtNewDwgPath?.Text ?? string.Empty).Trim();
            if (toNew && string.IsNullOrWhiteSpace(dwgPath))
            {
                MessageBox.Show(this, "请选择独立 DWG 输出路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            double scale = 0.0;
            string scaleText = CmbScale.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(scaleText) && scaleText.StartsWith("1:", StringComparison.Ordinal))
                double.TryParse(scaleText.Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);

            Options = BuildOptionsFromUi();

            UserSettings.SetString("Drawing.DrawingNoPrefix", Options.DrawingNoPrefix);
            UserSettings.SetString("Drawing.ProjectName", Options.ProjectName);
            UserSettings.SetString("Drawing.Designer", Options.Designer);
            UserSettings.SetString("Drawing.Reviewer", Options.Reviewer);
            UserSettings.SetString("Drawing.Approver", Options.Approver);

            DialogResult = true;
            Close();
        }

        private SectionCutDrawingOptions BuildOptionsFromUi()
        {
            bool toNew = RbNewDwg != null && RbNewDwg.IsChecked == true;
            string dwgPath = (TxtNewDwgPath?.Text ?? string.Empty).Trim();
            double scale = 0.0;
            string scaleText = CmbScale.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(scaleText) && scaleText.StartsWith("1:", StringComparison.Ordinal))
                double.TryParse(scaleText.Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);

            string prefix = string.IsNullOrWhiteSpace(TxtPrefix.Text) ? "SS-" : TxtPrefix.Text.Trim();
            return new SectionCutDrawingOptions
            {
                SheetSizeName = (CmbSheetSize.SelectedItem as string) ?? "A2",
                DrawingScale = scale,
                IncludeAxisLines = ChkAxisLines.IsChecked == true,
                IncludeDimensions = ChkDims.IsChecked == true,
                IncludeLevelMarks = ChkLevelMarks.IsChecked == true,
                IncludeMemberTags = ChkTags.IsChecked == true,
                IncludeCutHatch = ChkCutHatch.IsChecked == true,
                IncludeMemberTable = ChkMemberTable.IsChecked == true,
                IncludeHiddenLines = ChkHidden.IsChecked == true,
                UseRealHlrBackground = ChkRealHlr.IsChecked == true,
                MonochromePdf = ChkMonochromePdf.IsChecked == true,
                OutputToNewDwgFile = toNew,
                NewDwgFilePath = dwgPath,
                OpenNewDwgAfterSave = ChkOpenAfterSave.IsChecked == true,
                SplitDwgPerSheet = ChkSplitDwg.IsChecked == true,
                SplitDwgDirectory = string.Empty,
                ExportPdf = ChkExportPdf.IsChecked == true,
                PdfSplitPerSheet = ChkPdfSplit.IsChecked == true,
                PdfOutputPath = string.Empty,
                ProjectName = (TxtProject.Text ?? string.Empty).Trim(),
                DrawingNoPrefix = prefix,
                Designer = (TxtDesigner.Text ?? string.Empty).Trim(),
                Reviewer = (TxtReviewer.Text ?? string.Empty).Trim(),
                Approver = (TxtApprover.Text ?? string.Empty).Trim()
            };
        }

        private static double ParseDouble(string text, double fallback)
            => double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }
}
