using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>节点深化构造参数编辑窗口（仅保留构造参数与二维预览，报告在放置完成后一键生成）</summary>
    public partial class ConnectionDetailEditWindow : Window
    {
        public ConnectionDesignInput DesignInput { get; private set; }
        public ConnectionCalculationResult LatestCalculation { get; private set; }
        private readonly string _linkageStatusNote;

        public ConnectionDetailEditWindow(
            ConnectionDesignInput initialInput = null,
            bool isEditMode = false,
            string linkageStatusNote = "")
        {
            InitializeComponent();
            DesignInput = initialInput ?? new ConnectionDesignInput();
            _linkageStatusNote = linkageStatusNote ?? string.Empty;
            if (isEditMode)
            {
                Title = $"修改节点参数 - {DesignInput.ConnectionId}";
                BtnConfirm.Content = "保存并更新节点";
            }

            var connEntries = ComponentStandardRegistry.ConnectionEntries.ToList();
            CmbConnectionType.ItemsSource = connEntries;
            CmbConnectionType.SelectedItem = connEntries.FirstOrDefault(c => c.ConnectionType == DesignInput.ConnectionType)
                                             ?? connEntries.FirstOrDefault();

            LoadInputToControls();
            RefreshPreviewAndWeights();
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

            string mainName = DesignInput.MainSection?.Name ?? "未指定";
            string secName = DesignInput.SecondarySection?.Name ?? "未指定";
            TxtMemberSummary.Text = string.IsNullOrWhiteSpace(_linkageStatusNote)
                ? $"主构件：{mainName} | 次构件：{secName}"
                : $"主构件：{mainName} | 次构件：{secName}\n{_linkageStatusNote}";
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

        private void RefreshPreviewAndWeights()
        {
            ReadControlsToInput();
            var std = ComponentStandardRegistry.GetByConnectionType(DesignInput.ConnectionType);
            if (std != null)
            {
                TxtStandardRef.Text = $"依据：{std.PrimaryStandardCode}（{std.ClauseOrAtlasRef}）";
                DesignInput.NodeLabel = std.DisplayName;
            }

            LatestCalculation = ConnectionCalculationService.Calculate(DesignInput);
            TxtKpiPlateWt.Text = $"{LatestCalculation.TotalPlateWeightKg:F2} kg";
            TxtKpiBoltWt.Text = $"{LatestCalculation.TotalBoltWeightKg:F2} kg";

            RenderPlatePreview();
        }

        private void RenderPlatePreview()
        {
            CanvasPreview.Children.Clear();
            var plate = LatestCalculation?.PlateParts?.FirstOrDefault();
            if (plate == null || plate.WidthMm <= 0 || plate.LengthMm <= 0) return;

            double cw = CanvasPreview.ActualWidth > 40 ? CanvasPreview.ActualWidth : 310;
            double ch = CanvasPreview.ActualHeight > 40 ? CanvasPreview.ActualHeight : 280;
            double scale = Math.Min((cw - 48) / plate.WidthMm, (ch - 48) / plate.LengthMm);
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

            double minX = plate.OutlinePolygon != null && plate.OutlinePolygon.Count > 0
                ? plate.OutlinePolygon.Min(pt => pt.X)
                : -plate.WidthMm * 0.5;
            double minY = plate.OutlinePolygon != null && plate.OutlinePolygon.Count > 0
                ? plate.OutlinePolygon.Min(pt => pt.Y)
                : -plate.LengthMm * 0.5;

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
                double localX = h.X - minX;
                double localY = h.Y - minY;
                Canvas.SetLeft(circle, ox + localX * scale - r);
                Canvas.SetTop(circle, oy + (plate.LengthMm - localY) * scale - r);
                CanvasPreview.Children.Add(circle);
            }
        }

        private void OnConnectionTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) RefreshPreviewAndWeights();
        }

        private void OnCalculateClick(object sender, RoutedEventArgs e) => RefreshPreviewAndWeights();

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            RefreshPreviewAndWeights();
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
