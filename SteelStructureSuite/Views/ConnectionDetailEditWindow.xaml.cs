using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    /// <summary>节点深化构造参数编辑窗口（左侧分类列表 + 中间三维等轴测示意与选型边界 + 右侧 WpfPropertyGridControl）</summary>
    public partial class ConnectionDetailEditWindow : Window
    {
        private sealed class ConnectionTypeListItem
        {
            public StandardCatalogEntry Entry { get; set; }
            public ConnectionType ConnectionType { get; set; }
            public string DisplayName { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string CommandName { get; set; } = string.Empty;
            public string StandardCode { get; set; } = string.Empty;
        }

        public ConnectionDesignInput DesignInput { get; private set; }
        public ConnectionCalculationResult LatestCalculation { get; private set; }
        private readonly string _linkageStatusNote;
        private readonly List<ConnectionTypeListItem> _typeItems = new List<ConnectionTypeListItem>();
        private ICollectionView _typeView;
        private bool _isInitializing = true;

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

            InitializeConnectionTypeList();

            ParamPropertyGrid.PropertyValueChanged += _ => RefreshPreviewAndWeights();

            BindPropertyGrid();
            UpdateSummaryHeader();
            _isInitializing = false;
            RefreshPreviewAndWeights();
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void InitializeConnectionTypeList()
        {
            _typeItems.Clear();

            List<RibbonMenuPanelSpec> panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            RibbonMenuPanelSpec connPanel = panels.FirstOrDefault(p => p.PanelId == "PANEL_CONNECTION");
            var seen = new HashSet<ConnectionType>();

            if (connPanel != null && connPanel.Groups != null)
            {
                foreach (RibbonMenuGroupSpec grp in connPanel.Groups)
                {
                    if (grp?.Items == null) continue;
                    foreach (StandardCatalogEntry entry in grp.Items)
                    {
                        if (!entry.ConnectionType.HasValue) continue;
                        ConnectionType ct = entry.ConnectionType.Value;
                        if (!seen.Add(ct)) continue;

                        _typeItems.Add(new ConnectionTypeListItem
                        {
                            Entry = entry,
                            ConnectionType = ct,
                            DisplayName = entry.DisplayName ?? ct.ToString(),
                            Category = !string.IsNullOrWhiteSpace(grp.Title)
                                ? grp.Title
                                : (entry.SubGroup ?? entry.Category ?? "钢结构节点"),
                            CommandName = entry.CommandName ?? string.Empty,
                            StandardCode = entry.PrimaryStandardCode ?? string.Empty
                        });
                    }
                }
            }

            foreach (StandardCatalogEntry entry in ComponentStandardRegistry.ConnectionEntries)
            {
                if (!entry.ConnectionType.HasValue) continue;
                ConnectionType ct = entry.ConnectionType.Value;
                if (!seen.Add(ct)) continue;

                _typeItems.Add(new ConnectionTypeListItem
                {
                    Entry = entry,
                    ConnectionType = ct,
                    DisplayName = entry.DisplayName ?? ct.ToString(),
                    Category = entry.SubGroup ?? entry.Category ?? "钢结构节点",
                    CommandName = entry.CommandName ?? string.Empty,
                    StandardCode = entry.PrimaryStandardCode ?? string.Empty
                });
            }

            _typeView = CollectionViewSource.GetDefaultView(_typeItems);
            _typeView.GroupDescriptions.Clear();
            _typeView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ConnectionTypeListItem.Category)));
            _typeView.Filter = FilterConnectionTypeItem;

            LstConnectionTypes.ItemsSource = _typeView;

            ConnectionTypeListItem initial = _typeItems.FirstOrDefault(x => x.ConnectionType == DesignInput.ConnectionType)
                                             ?? _typeItems.FirstOrDefault();
            if (initial != null)
            {
                LstConnectionTypes.SelectedItem = initial;
                LstConnectionTypes.ScrollIntoView(initial);
            }

            UpdateTypeCount();
        }

        private bool FilterConnectionTypeItem(object item)
        {
            if (!(item is ConnectionTypeListItem node)) return false;

            string keyword = (TxtTypeSearch?.Text ?? string.Empty).Trim();
            if (keyword.Length == 0) return true;

            return (node.DisplayName?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (node.Category?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (node.CommandName?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (node.StandardCode?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private void UpdateTypeCount()
        {
            if (TxtTypeCount == null) return;
            int total = _typeItems.Count;
            int visible = _typeView != null ? _typeView.Cast<object>().Count() : total;
            TxtTypeCount.Text = visible == total
                ? $"共 {total} 类"
                : $"显示 {visible} / 共 {total} 类";
        }

        private void OnTypeSearchChanged(object sender, TextChangedEventArgs e)
        {
            if (_typeView == null) return;
            _typeView.Refresh();
            UpdateTypeCount();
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
            if (LstConnectionTypes.SelectedItem is ConnectionTypeListItem selectedItem)
                DesignInput.ConnectionType = selectedItem.ConnectionType;

            StandardCatalogEntry std = ComponentStandardRegistry.GetByConnectionType(DesignInput.ConnectionType);
            if (std != null)
            {
                TxtSelectedNodeTitle.Text = std.DisplayName;
                TxtStandardRef.Text = $"依据：{std.PrimaryStandardCode}（{std.ClauseOrAtlasRef}）";
                DesignInput.NodeLabel = std.DisplayName;
            }
            else
            {
                TxtSelectedNodeTitle.Text = DesignInput.ConnectionType.ToString();
            }

            ConnectionUsageGuidance guidance = ConnectionSchematicGeometry.GetUsageGuidance(DesignInput.ConnectionType);
            TxtApplicableMembers.Text = guidance.ApplicableMembers;
            TxtOrientationRule.Text = guidance.OrientationRule;
            TxtCodeBasis.Text = guidance.CodeBasis;
            TxtForbiddenUsage.Text = guidance.ForbiddenUsage;

            LatestCalculation = ConnectionCalculationService.Calculate(DesignInput);
            TxtKpiPlateWt.Text = $"{LatestCalculation.TotalPlateWeightKg:F2} kg";
            TxtKpiBoltWt.Text = $"{LatestCalculation.TotalBoltWeightKg:F2} kg";

            SchematicView.UpdateSchematic(DesignInput.ConnectionType, DesignInput);
        }

        private void OnConnectionTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            if (LstConnectionTypes.SelectedItem is ConnectionTypeListItem)
                RefreshPreviewAndWeights();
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
