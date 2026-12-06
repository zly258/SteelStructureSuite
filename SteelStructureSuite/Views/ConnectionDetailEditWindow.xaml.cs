using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    /// <summary>节点深化构造参数编辑窗口（与参数化构件共用 WpfPropertyGridControl，报告在放置后单独生成）</summary>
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

            ParamPropertyGrid.PropertyValueChanged += _ => RefreshPreviewAndWeights();

            BindPropertyGrid();
            UpdateSummaryHeader();
            RefreshPreviewAndWeights();
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void BindPropertyGrid()
        {
            var fields = new List<StructureParameterModel.FieldSpec>
            {
                new StructureParameterModel.FieldSpec
                {
                    Category = "基本参数",
                    Label = "节点编号",
                    ValueType = typeof(string),
                    Get = () => DesignInput.ConnectionId,
                    Set = v => DesignInput.ConnectionId = string.IsNullOrWhiteSpace(v?.ToString()) ? "JD-01" : v.ToString().Trim()
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "板件构造 (mm)",
                    Label = "主板厚 t",
                    ValueType = typeof(double),
                    Get = () => DesignInput.PlateThicknessMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.PlateThicknessMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "板件构造 (mm)",
                    Label = "主板宽 W",
                    ValueType = typeof(double),
                    Get = () => DesignInput.PlateWidthMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.PlateWidthMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "板件构造 (mm)",
                    Label = "主板高 H",
                    ValueType = typeof(double),
                    Get = () => DesignInput.PlateHeightMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.PlateHeightMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "板件构造 (mm)",
                    Label = "外伸端板",
                    ValueType = typeof(bool),
                    Get = () => DesignInput.IsExtendedEndPlate,
                    Set = v => { if (v is bool b) DesignInput.IsExtendedEndPlate = b; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "板件构造 (mm)",
                    Label = "柱腹板加劲肋",
                    ValueType = typeof(bool),
                    Get = () => DesignInput.HasColumnWebStiffener,
                    Set = v => { if (v is bool b) DesignInput.HasColumnWebStiffener = b; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "螺栓直径 M (mm)",
                    ValueType = typeof(int),
                    Get = () => DesignInput.BoltDiameterMm,
                    Set = v => { if (TryI(v, out int n) && n >= 8) DesignInput.BoltDiameterMm = n; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "螺栓排数",
                    ValueType = typeof(int),
                    Get = () => DesignInput.BoltRows,
                    Set = v => { if (TryI(v, out int n) && n >= 1) DesignInput.BoltRows = n; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "螺栓列数",
                    ValueType = typeof(int),
                    Get = () => DesignInput.BoltColumns,
                    Set = v => { if (TryI(v, out int n) && n >= 1) DesignInput.BoltColumns = n; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "螺栓间距 p (mm)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.BoltPitchMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.BoltPitchMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "横向距 g (mm)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.BoltGaugeMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.BoltGaugeMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "边距 e1 (mm)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.EdgeDistanceMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.EdgeDistanceMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "端距 e2 (mm)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.EndDistanceMm,
                    Set = v => { if (TryD(v, out double d) && d > 0) DesignInput.EndDistanceMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "腹板焊脚 hf (mm)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.WebFilletLegMm,
                    Set = v => { if (TryD(v, out double d) && d >= 0) DesignInput.WebFilletLegMm = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "螺栓与焊缝",
                    Label = "翼缘全熔透焊",
                    ValueType = typeof(bool),
                    Get = () => DesignInput.IsFlangeFullPenetrationWeld,
                    Set = v => { if (v is bool b) DesignInput.IsFlangeFullPenetrationWeld = b; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "设计内力 (供报告)",
                    Label = "剪力 V (kN)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.ShearKn,
                    Set = v => { if (TryD(v, out double d)) DesignInput.ShearKn = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "设计内力 (供报告)",
                    Label = "弯矩 M (kN·m)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.MomentKnM,
                    Set = v => { if (TryD(v, out double d)) DesignInput.MomentKnM = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "设计内力 (供报告)",
                    Label = "轴力 N (kN)",
                    ValueType = typeof(double),
                    Get = () => DesignInput.AxialKn,
                    Set = v => { if (TryD(v, out double d)) DesignInput.AxialKn = d; }
                },
                new StructureParameterModel.FieldSpec
                {
                    Category = "设计内力 (供报告)",
                    Label = "抗震设防烈度",
                    ValueType = typeof(int),
                    Get = () => DesignInput.SeismicIntensity,
                    Set = v => { if (TryI(v, out int n)) DesignInput.SeismicIntensity = n; }
                }
            };

            ParamPropertyGrid.BindFields(fields);
        }

        private void UpdateSummaryHeader()
        {
            string mainName = DesignInput.MainSection?.Name ?? "未指定";
            string secName = DesignInput.SecondarySection?.Name ?? "未指定";
            TxtMemberSummary.Text = string.IsNullOrWhiteSpace(_linkageStatusNote)
                ? $"主构件：{mainName} | 次构件：{secName}"
                : $"主构件：{mainName} | 次构件：{secName}\n{_linkageStatusNote}";
        }

        private void RefreshPreviewAndWeights()
        {
            if (CmbConnectionType.SelectedItem is StandardCatalogEntry selectedEntry && selectedEntry.ConnectionType.HasValue)
                DesignInput.ConnectionType = selectedEntry.ConnectionType.Value;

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

        private static bool TryD(object v, out double result)
        {
            result = 0;
            if (v is double d) { result = d; return true; }
            return double.TryParse(v?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }

        private static bool TryI(object v, out int result)
        {
            result = 0;
            if (v is int i) { result = i; return true; }
            return int.TryParse(v?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }
    }
}
