using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>节点深化参数编辑与实时规范复核窗口</summary>
    public partial class ConnectionDetailEditWindow : Window
    {
        public ConnectionDesignInput DesignInput { get; private set; }
        public ConnectionDetailingPackage LatestPackage { get; private set; }

        public ConnectionDetailEditWindow(ConnectionDesignInput initialInput = null)
        {
            InitializeComponent();
            DesignInput = initialInput ?? new ConnectionDesignInput();
            var connEntries = ComponentStandardRegistry.ConnectionEntries.ToList();
            CmbConnectionType.ItemsSource = connEntries;
            CmbConnectionType.SelectedItem = connEntries.FirstOrDefault(c => c.ConnectionType == DesignInput.ConnectionType)
                                             ?? connEntries.FirstOrDefault();

            LoadInputToControls();
            RunCalculationAndRefreshUi();
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void LoadInputToControls()
        {
            TxtConnectionId.Text = DesignInput.ConnectionId;
            TxtShear.Text = DesignInput.ShearKn.ToString("F1");
            TxtMoment.Text = DesignInput.MomentKnM.ToString("F1");
            TxtAxial.Text = DesignInput.AxialKn.ToString("F1");
            TxtSeismic.Text = DesignInput.SeismicIntensity.ToString();
            TxtPlateT.Text = DesignInput.PlateThicknessMm.ToString("F0");
            TxtPlateW.Text = DesignInput.PlateWidthMm.ToString("F0");
            TxtPlateH.Text = DesignInput.PlateHeightMm.ToString("F0");
            TxtBoltDia.Text = DesignInput.BoltDiameterMm.ToString();
            TxtBoltRows.Text = DesignInput.BoltRows.ToString();
            TxtBoltCols.Text = DesignInput.BoltColumns.ToString();
            TxtPitch.Text = DesignInput.BoltPitchMm.ToString("F0");
            TxtGauge.Text = DesignInput.BoltGaugeMm.ToString("F0");
            TxtEdge.Text = DesignInput.EdgeDistanceMm.ToString("F0");
            TxtEnd.Text = DesignInput.EndDistanceMm.ToString("F0");
            TxtWeldLeg.Text = DesignInput.WebFilletLegMm.ToString("F0");
            ChkStiffener.IsChecked = DesignInput.HasColumnWebStiffener;
            ChkFullPen.IsChecked = DesignInput.IsFlangeFullPenetrationWeld;
        }

        private void ReadControlsToInput()
        {
            if (CmbConnectionType.SelectedItem is StandardCatalogEntry selectedEntry && selectedEntry.ConnectionType.HasValue)
                DesignInput.ConnectionType = selectedEntry.ConnectionType.Value;
            DesignInput.ConnectionId = string.IsNullOrWhiteSpace(TxtConnectionId.Text) ? "JD-01" : TxtConnectionId.Text.Trim();
            if (double.TryParse(TxtShear.Text, out double v)) DesignInput.ShearKn = v;
            if (double.TryParse(TxtMoment.Text, out double m)) DesignInput.MomentKnM = m;
            if (double.TryParse(TxtAxial.Text, out double n)) DesignInput.AxialKn = n;
            if (int.TryParse(TxtSeismic.Text, out int s)) DesignInput.SeismicIntensity = s;
            if (double.TryParse(TxtPlateT.Text, out double pt)) DesignInput.PlateThicknessMm = pt;
            if (double.TryParse(TxtPlateW.Text, out double pw)) DesignInput.PlateWidthMm = pw;
            if (double.TryParse(TxtPlateH.Text, out double ph)) DesignInput.PlateHeightMm = ph;
            if (int.TryParse(TxtBoltDia.Text, out int bd)) DesignInput.BoltDiameterMm = bd;
            if (int.TryParse(TxtBoltRows.Text, out int br)) DesignInput.BoltRows = br;
            if (int.TryParse(TxtBoltCols.Text, out int bc)) DesignInput.BoltColumns = bc;
            if (double.TryParse(TxtPitch.Text, out double p)) DesignInput.BoltPitchMm = p;
            if (double.TryParse(TxtGauge.Text, out double g)) DesignInput.BoltGaugeMm = g;
            if (double.TryParse(TxtEdge.Text, out double e1)) DesignInput.EdgeDistanceMm = e1;
            if (double.TryParse(TxtEnd.Text, out double e2)) DesignInput.EndDistanceMm = e2;
            if (double.TryParse(TxtWeldLeg.Text, out double hf)) DesignInput.WebFilletLegMm = hf;
            DesignInput.HasColumnWebStiffener = ChkStiffener.IsChecked == true;
            DesignInput.IsFlangeFullPenetrationWeld = ChkFullPen.IsChecked == true;
        }

        private void RunCalculationAndRefreshUi()
        {
            ReadControlsToInput();
            var std = ComponentStandardRegistry.GetByConnectionType(DesignInput.ConnectionType);
            if (std != null)
            {
                TxtStandardRef.Text = $"依据：{std.PrimaryStandardCode}（{std.ClauseOrAtlasRef}）";
                DesignInput.NodeLabel = std.DisplayName;
            }

            LatestPackage = ConnectionDetailingPipeline.Execute(DesignInput);
            var calc = LatestPackage.Calculation;
            var rev = LatestPackage.Review;

            var accentBrush = (Brush)FindResource("Brush.Accent");
            var dangerBrush = (Brush)FindResource("Brush.Danger");

            TxtKpiEta.Text = calc.MaxUtilizationRatio.ToString("F3");
            TxtKpiEta.Foreground = calc.IsStrengthSafe ? accentBrush : dangerBrush;
            TxtKpiReview.Text = $"{rev.OverallStatus} ({rev.PassCount}/{rev.WarningCount}/{rev.FailCount})";
            TxtKpiReview.Foreground = rev.OverallStatus == CheckSeverity.Fail ? dangerBrush : accentBrush;
            TxtKpiPlateWt.Text = $"{calc.TotalPlateWeightKg:F2} kg";
            TxtKpiBoltWt.Text = $"{calc.TotalBoltWeightKg:F2} kg";

            DgCalcSteps.ItemsSource = calc.Steps;
            DgReviewFindings.ItemsSource = rev.Findings;

            if (rev.FailCount > 0)
            {
                BannerStatus.Background = SystemColors.ControlBrush;
                BannerStatus.BorderBrush = dangerBrush;
                TxtStatusBanner.Foreground = dangerBrush;
                var firstFail = rev.Findings.First(f => f.Severity == CheckSeverity.Fail);
                TxtStatusBanner.Text = $"复核不通过（{rev.FailCount} 项）：[{firstFail.CodeClause}] {firstFail.Title} — {firstFail.Recommendation}";
            }
            else if (rev.WarningCount > 0)
            {
                BannerStatus.Background = SystemColors.ControlBrush;
                BannerStatus.BorderBrush = accentBrush;
                TxtStatusBanner.Foreground = SystemColors.ControlTextBrush;
                TxtStatusBanner.Text = $"复核通过（含 {rev.WarningCount} 项低储备提醒），最大应力比 η_max = {calc.MaxUtilizationRatio:F3}。";
            }
            else
            {
                BannerStatus.Background = SystemColors.ControlBrush;
                BannerStatus.BorderBrush = SystemColors.ControlDarkBrush;
                TxtStatusBanner.Foreground = SystemColors.ControlTextBrush;
                TxtStatusBanner.Text = $"复核全部通过（{rev.PassCount} 项），最大应力比 η_max = {calc.MaxUtilizationRatio:F3}。";
            }

            RenderPlatePreview();
        }

        private void RenderPlatePreview()
        {
            CanvasPreview.Children.Clear();
            var plate = LatestPackage?.Calculation?.PlateParts?.FirstOrDefault();
            if (plate == null || plate.WidthMm <= 0 || plate.LengthMm <= 0) return;

            double cw = CanvasPreview.ActualWidth > 40 ? CanvasPreview.ActualWidth : 380;
            double ch = CanvasPreview.ActualHeight > 40 ? CanvasPreview.ActualHeight : 340;
            double scale = Math.Min((cw - 60) / plate.WidthMm, (ch - 60) / plate.LengthMm);
            double ox = (cw - plate.WidthMm * scale) * 0.5;
            double oy = (ch - plate.LengthMm * scale) * 0.5;

            var rect = new Rectangle
            {
                Width = plate.WidthMm * scale,
                Height = plate.LengthMm * scale,
                Stroke = (Brush)FindResource("Brush.Accent"),
                StrokeThickness = 1.8,
                Fill = new SolidColorBrush(Color.FromRgb(243, 246, 250))
            };
            Canvas.SetLeft(rect, ox);
            Canvas.SetTop(rect, oy);
            CanvasPreview.Children.Add(rect);

            foreach (var h in plate.Holes)
            {
                double r = Math.Max(3.0, h.DiameterMm * 0.5 * scale);
                var circle = new Ellipse
                {
                    Width = r * 2,
                    Height = r * 2,
                    Stroke = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                    StrokeThickness = 1.5,
                    Fill = Brushes.White
                };
                Canvas.SetLeft(circle, ox + h.X * scale - r);
                Canvas.SetTop(circle, oy + (plate.LengthMm - h.Y) * scale - r);
                CanvasPreview.Children.Add(circle);
            }
        }

        private void OnConnectionTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) RunCalculationAndRefreshUi();
        }

        private void OnCalculateClick(object sender, RoutedEventArgs e) => RunCalculationAndRefreshUi();

        private void OnExportDxfClick(object sender, RoutedEventArgs e)
        {
            RunCalculationAndRefreshUi();
            var dlg = new SaveFileDialog { Filter = "AutoCAD DXF (*.dxf)|*.dxf", FileName = $"{DesignInput.ConnectionId}_节点深化详图.dxf" };
            if (dlg.ShowDialog(this) == true)
                File.WriteAllText(dlg.FileName, LatestPackage.DxfContent, new UTF8Encoding(false));
        }

        private void OnExportReportClick(object sender, RoutedEventArgs e)
        {
            RunCalculationAndRefreshUi();
            var dlg = new SaveFileDialog { Filter = "HTML 计算书 (*.html)|*.html", FileName = $"{DesignInput.ConnectionId}_计算书与复核报告.html" };
            if (dlg.ShowDialog(this) == true)
                File.WriteAllText(dlg.FileName, LatestPackage.HtmlReport, new UTF8Encoding(true));
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            RunCalculationAndRefreshUi();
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
