using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 型钢截面库管理窗口（左侧分类树 + 右侧规格表格 + 动态参数编辑与 2D 实时预览）
    /// </summary>
    public partial class SectionCatalogWindow : Window
    {
        /// <summary>在底部状态栏就地显示提示，替代一次性成功/失败弹窗。</summary>
        private void SetStatus(string text)
        {
            if (TxtStorageInfo != null) TxtStorageInfo.Text = text ?? string.Empty;
        }

        private enum TreeFilterKind
        {
            All,
            Category,
            ShapeType
        }

        private sealed class TreeNodeTag
        {
            public TreeFilterKind Kind { get; set; }
            public SectionCategory Category { get; set; }
            public SectionShapeType ShapeType { get; set; }
            public string Key { get; set; }
        }

        private sealed class ShapeTypeComboItem
        {
            public SectionShapeType ShapeType { get; set; }
            public string DisplayText { get; set; }
            public override string ToString() => DisplayText;
        }

        private sealed class BoltKindOption
        {
            public string Code { get; set; }
            public string DisplayText { get; set; }
            public override string ToString() => DisplayText;
        }

        private bool _isSuppressingBoltEvents;
        private bool _isSuppressingMaterialEvents;
        private readonly List<ShapeTypeComboItem> _shapeTypeItems = new List<ShapeTypeComboItem>();

        private TreeNodeTag _currentFilter = new TreeNodeTag { Kind = TreeFilterKind.All, Key = "ALL" };
        private bool _isSuppressingEvents;
        private bool _isManualMetricsActive;
        private string _editingOriginalName;

        public SectionCatalogWindow()
        {
            InitializeComponent();

            InitEditTypeCombo();
            RebuildCategoryTree(UserSettings.GetString("Catalog.LastTreeNode", "ALL"));
            RefreshTableAndSummary();
            UpdateParameterFieldLayout(GetSelectedEditShapeType());
            UpdateLivePreview();
            TxtStorageInfo.Text = "本地截面库（UTF-8 CSV，可用 Excel 编辑）";

            InitBoltTab();
            InitMaterialTab();

            UserSettings.RestoreWindowState(this, "SectionCatalogWindow");
            Closed += (s, e) =>
            {
                UserSettings.SetString("Catalog.LastTreeNode", _currentFilter?.Key ?? "ALL");
                UserSettings.Save();
                UserSettings.SaveWindowState(this, "SectionCatalogWindow");
            };
        }

        private void InitEditTypeCombo()
        {
            _isSuppressingEvents = true;
            _shapeTypeItems.Clear();
            foreach (SectionShapeType st in SectionCatalogService.OrderedShapeTypes)
            {
                _shapeTypeItems.Add(new ShapeTypeComboItem
                {
                    ShapeType = st,
                    DisplayText = SectionProfile.GetShapeDisplayName(st)
                });
            }
            CmbType.ItemsSource = _shapeTypeItems;
            if (_shapeTypeItems.Count > 0)
            {
                CmbType.SelectedItem = _shapeTypeItems[0];
            }
            _isSuppressingEvents = false;
        }

        private void RebuildCategoryTree(string selectKey)
        {
            _isSuppressingEvents = true;
            TreeCategories.Items.Clear();

            var allSections = SectionCatalogService.GetAllSections();
            TreeViewItem rootItem = new TreeViewItem
            {
                Header = $"全部截面 ({allSections.Count})",
                IsExpanded = true,
                Tag = new TreeNodeTag { Kind = TreeFilterKind.All, Key = "ALL" }
            };

            TreeViewItem itemToSelect = rootItem;

            foreach (SectionCategory cat in SectionCatalogService.OrderedCategories)
            {
                var catSections = SectionCatalogService.GetByCategory(cat);
                string catKey = $"CAT_{(int)cat}";
                TreeViewItem catItem = new TreeViewItem
                {
                    Header = $"{SectionProfile.GetCategoryDisplayName(cat)} ({catSections.Count})",
                    IsExpanded = true,
                    Tag = new TreeNodeTag { Kind = TreeFilterKind.Category, Category = cat, Key = catKey }
                };

                if (string.Equals(selectKey, catKey, StringComparison.OrdinalIgnoreCase))
                {
                    itemToSelect = catItem;
                }

                foreach (SectionShapeType st in SectionCatalogService.GetShapeTypesByCategory(cat))
                {
                    var shapeSections = SectionCatalogService.GetByShapeType(st);
                    string shapeKey = $"SHAPE_{(int)st}";
                    TreeViewItem shapeItem = new TreeViewItem
                    {
                        Header = $"{SectionProfile.GetShapeDisplayName(st)} ({shapeSections.Count})",
                        Tag = new TreeNodeTag
                        {
                            Kind = TreeFilterKind.ShapeType,
                            Category = cat,
                            ShapeType = st,
                            Key = shapeKey
                        }
                    };

                    if (string.Equals(selectKey, shapeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        itemToSelect = shapeItem;
                    }

                    catItem.Items.Add(shapeItem);
                }

                rootItem.Items.Add(catItem);
            }

            TreeCategories.Items.Add(rootItem);
            if (itemToSelect != null)
            {
                itemToSelect.IsSelected = true;
                _currentFilter = itemToSelect.Tag as TreeNodeTag ?? _currentFilter;
            }
            _isSuppressingEvents = false;
        }

        private void RefreshTableAndSummary()
        {
            var all = SectionCatalogService.GetAllSections();
            TxtSummary.Text = $"共 {SectionCatalogService.OrderedCategories.Length} 大类 {SectionCatalogService.OrderedShapeTypes.Length} 种截面类型，合计 {all.Count} 条规格";

            List<SectionProfile> source;
            switch (_currentFilter.Kind)
            {
                case TreeFilterKind.Category:
                    source = SectionCatalogService.GetByCategory(_currentFilter.Category);
                    TxtCurrentCategory.Text = SectionProfile.GetCategoryDisplayName(_currentFilter.Category);
                    break;
                case TreeFilterKind.ShapeType:
                    source = SectionCatalogService.GetByShapeType(_currentFilter.ShapeType);
                    TxtCurrentCategory.Text = SectionProfile.GetShapeDisplayName(_currentFilter.ShapeType);
                    break;
                default:
                    source = all;
                    TxtCurrentCategory.Text = "全部截面";
                    break;
            }

            string keyword = TxtSearch?.Text?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                source = source.Where(s =>
                    (s.Name != null && s.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (s.ShapeTypeDisplayName != null && s.ShapeTypeDisplayName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (s.CategoryDisplayName != null && s.CategoryDisplayName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                ).ToList();
            }

            GridSections.ItemsSource = null;
            GridSections.ItemsSource = source;
            TxtFilteredCount.Text = $"{source.Count} 项";
            BtnDelete.IsEnabled = GridSections.SelectedItem is SectionProfile;
        }

        private void OnTreeCategorySelected(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (_isSuppressingEvents) return;
            if (e.NewValue is TreeViewItem item && item.Tag is TreeNodeTag tag)
            {
                _currentFilter = tag;
                RefreshTableAndSummary();

                // 选中具体截面类型节点时，联动切换下方编辑框的目标类型
                if (tag.Kind == TreeFilterKind.ShapeType)
                {
                    SelectEditComboShape(tag.ShapeType);
                    var list = SectionCatalogService.GetByShapeType(tag.ShapeType);
                    if (list.Count > 0)
                    {
                        FillFormFromProfile(list[0]);
                    }
                }
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSuppressingEvents) return;
            RefreshTableAndSummary();
        }

        private void OnClearSearchClick(object sender, RoutedEventArgs e)
        {
            TxtSearch.Text = string.Empty;
            TxtSearch.Focus();
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            BtnDelete.IsEnabled = GridSections.SelectedItem is SectionProfile;
            if (GridSections.SelectedItem is SectionProfile sel)
            {
                _editingOriginalName = sel.Name;
                FillFormFromProfile(sel);
            }
            else
            {
                _editingOriginalName = null;
            }
        }

        private void FillFormFromProfile(SectionProfile sec)
        {
            if (sec == null) return;
            _isSuppressingEvents = true;
            SelectEditComboShape(sec.Shape);
            TxtName.Text = sec.Name;
            TxtH.Text = sec.H.ToString(sec.HasRoundedTube?"R":"0.##", CultureInfo.InvariantCulture);
            TxtB.Text = sec.B.ToString(sec.HasRoundedTube?"R":"0.##", CultureInfo.InvariantCulture);
            TxtTw.Text = sec.Tw.ToString(sec.HasRoundedTube?"R":"0.##", CultureInfo.InvariantCulture);
            TxtTf.Text = sec.Tf.ToString(sec.HasRoundedTube?"R":"0.##", CultureInfo.InvariantCulture);
            TxtB2.Text = (sec.B2 > 0 ? sec.B2 : sec.B).ToString("0.##", CultureInfo.InvariantCulture);
            TxtTf2.Text = (sec.Tf2 > 0 ? sec.Tf2 : sec.Tf).ToString("0.##", CultureInfo.InvariantCulture);
            TxtLip.Text = (sec.Lip > 0 ? sec.Lip : 20.0).ToString("0.##", CultureInfo.InvariantCulture);
            TxtGap.Text = (sec.Gap > 0 ? sec.Gap : 10.0).ToString("0.##", CultureInfo.InvariantCulture);

            TxtOuterCorner.Text=sec.OuterCornerRadiusMm.ToString("R",CultureInfo.InvariantCulture);
            TxtInnerCorner.Text=sec.InnerCornerRadiusMm.ToString("R",CultureInfo.InvariantCulture);
            TxtSlope.Text=sec.FlangeSlopeDeg.ToString("R",CultureInfo.InvariantCulture);
            TxtRoot.Text=sec.RootRadiusMm.ToString("R",CultureInfo.InvariantCulture);
            TxtToe.Text=sec.ToeRadiusMm.ToString("R",CultureInfo.InvariantCulture);
            TxtGauge.Text=sec.FlangeThicknessGaugeMm.ToString("R",CultureInfo.InvariantCulture);

            _isManualMetricsActive = sec.HasManualProperties;
            TxtArea.Text = sec.AreaCm2.ToString("0.00", CultureInfo.InvariantCulture);
            TxtWeight.Text = sec.UnitWeightKgPerM.ToString("0.00", CultureInfo.InvariantCulture);
            TxtSurface.Text = sec.PerimeterMPerM.ToString("0.000", CultureInfo.InvariantCulture);
            TxtMetricSource.Text = sec.PropertySourceDisplayName;
            _isSuppressingEvents = false;

            UpdateParameterFieldLayout(sec.Shape);
            UpdateLivePreview(refreshAutoMetrics: false);
        }

        private void SelectEditComboShape(SectionShapeType shapeType)
        {
            var found = _shapeTypeItems.FirstOrDefault(x => x.ShapeType == shapeType);
            if (found != null)
            {
                CmbType.SelectedItem = found;
            }
        }

        private SectionShapeType GetSelectedEditShapeType()
        {
            if (CmbType.SelectedItem is ShapeTypeComboItem item)
                return item.ShapeType;
            return SectionShapeType.HBeam;
        }

        private void OnEditTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSuppressingEvents) return;
            _isManualMetricsActive = false;
            SectionShapeType shape = GetSelectedEditShapeType();
            UpdateParameterFieldLayout(shape);
            UpdateLivePreview(refreshAutoMetrics: true);
        }

        /// <summary>
        /// 按截面类型动态调整参数输入框的标签名称与显隐状态，减少误输入
        /// </summary>
        private void UpdateParameterFieldLayout(SectionShapeType shape)
        {
            // 先重置默认状态
            PanelH.Visibility = Visibility.Visible;
            PanelB.Visibility = Visibility.Visible;
            PanelTw.Visibility = Visibility.Visible;
            PanelTf.Visibility = Visibility.Visible;
            PanelB2.Visibility = Visibility.Collapsed;
            PanelTf2.Visibility = Visibility.Collapsed;
            PanelLip.Visibility = Visibility.Collapsed;
            PanelGap.Visibility = Visibility.Collapsed;
            PanelOuterCorner.Visibility=PanelInnerCorner.Visibility=(shape==SectionShapeType.RectTube||shape==SectionShapeType.SquareTube)?Visibility.Visible:Visibility.Collapsed;
            PanelSlope.Visibility=PanelToe.Visibility=PanelGauge.Visibility=
                (shape==SectionShapeType.Channel||shape==SectionShapeType.IBeam)?Visibility.Visible:Visibility.Collapsed;
            PanelRoot.Visibility=(shape==SectionShapeType.HBeam||shape==SectionShapeType.Channel||shape==SectionShapeType.IBeam||shape==SectionShapeType.ColdFormedC||shape==SectionShapeType.ColdFormedZ)?Visibility.Visible:Visibility.Collapsed;

            LblH.Text = "高度 H";
            LblB.Text = "宽度 B";
            LblTw.Text = "腹板 tw";
            LblTf.Text = "翼缘 tf";

            switch (shape)
            {
                case SectionShapeType.WeldedHBeamUnequal:
                    LblB.Text = "上翼缘宽 B";
                    LblTf.Text = "上翼缘厚 tf";
                    PanelB2.Visibility = Visibility.Visible;
                    PanelTf2.Visibility = Visibility.Visible;
                    break;

                case SectionShapeType.Angle:
                case SectionShapeType.UnequalAngle:
                    LblH.Text = "长肢 H";
                    LblB.Text = shape == SectionShapeType.Angle ? "肢宽 B" : "短肢 B";
                    LblTw.Text = "肢厚 t";
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.DoubleAngle:
                    LblH.Text = "肢高 H";
                    LblB.Text = "肢宽 B";
                    LblTw.Text = "肢厚 t";
                    PanelTf.Visibility = Visibility.Collapsed;
                    PanelGap.Visibility = Visibility.Visible;
                    break;

                case SectionShapeType.DoubleChannel:
                    PanelGap.Visibility = Visibility.Visible;
                    break;

                case SectionShapeType.ColdFormedC:
                case SectionShapeType.ColdFormedZ:
                    LblTw.Text = "壁厚 t";
                    PanelTf.Visibility = Visibility.Collapsed;
                    LblLip.Text = "卷边高度 C";
                    PanelLip.Visibility = Visibility.Visible;
                    if(shape==SectionShapeType.ColdFormedZ) PanelB2.Visibility=Visibility.Visible;
                    break;

                case SectionShapeType.HatSection:
                    LblB.Text = "顶宽 B";
                    LblTw.Text = "壁厚 t";
                    PanelTf.Visibility = Visibility.Collapsed;
                    LblLip.Text = "外翻边 C";
                    PanelLip.Visibility = Visibility.Visible;
                    break;

                case SectionShapeType.ZBeam:
                case SectionShapeType.ColdFormedU:
                    LblTw.Text = "壁厚 t";
                    LblTf.Text = "翼缘厚 tf";
                    break;

                case SectionShapeType.SquareTube:
                    LblH.Text = "边长 H";
                    LblTw.Text = "壁厚 t";
                    PanelB.Visibility = Visibility.Collapsed;
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.RectTube:
                    LblTw.Text = "壁厚 t";
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.PipeTube:
                    LblH.Text = "外径 D";
                    LblTw.Text = "壁厚 t";
                    PanelB.Visibility = Visibility.Collapsed;
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.FlatBar:
                    LblH.Text = "板宽 H";
                    LblB.Text = "板厚 t";
                    PanelTw.Visibility = Visibility.Collapsed;
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.RoundBar:
                    LblH.Text = "直径 D";
                    PanelB.Visibility = Visibility.Collapsed;
                    PanelTw.Visibility = Visibility.Collapsed;
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;

                case SectionShapeType.SquareBar:
                    LblH.Text = "边长 a";
                    PanelB.Visibility = Visibility.Collapsed;
                    PanelTw.Visibility = Visibility.Collapsed;
                    PanelTf.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        private void OnParamInputChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSuppressingEvents) return;
            UpdateLivePreview(refreshAutoMetrics: !_isManualMetricsActive);
        }

        private void OnManualMetricChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSuppressingEvents) return;
            bool allEmpty = string.IsNullOrWhiteSpace(TxtArea.Text)
                         && string.IsNullOrWhiteSpace(TxtWeight.Text)
                         && string.IsNullOrWhiteSpace(TxtSurface.Text);
            _isManualMetricsActive = !allEmpty;
            if (TxtMetricSource != null)
            {
                TxtMetricSource.Text = _isManualMetricsActive ? "手册/自定义" : "公式计算";
            }
        }

        private void OnRecalcMetricsClick(object sender, RoutedEventArgs e)
        {
            _isManualMetricsActive = false;
            UpdateLivePreview(refreshAutoMetrics: true);
        }

        private bool TryBuildProfileFromForm(out SectionProfile profile, bool requireName)
        {
            profile = null;
            string name = TxtName.Text?.Trim();
            if (requireName && string.IsNullOrEmpty(name))
                return false;

            SectionShapeType shape = GetSelectedEditShapeType();
            if (!TryParseVal(TxtH.Text, out double h) || h <= 0)
                return false;

            double b = h;
            if (PanelB.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtB.Text, out b) || b <= 0) return false;
            }

            double tw = b;
            if (PanelTw.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtTw.Text, out tw) || tw <= 0) return false;
            }

            double tf = tw;
            if (PanelTf.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtTf.Text, out tf) || tf <= 0) return false;
            }

            double b2 = 0.0, tf2 = 0.0, lip = 0.0, gap = 0.0;
            if (PanelB2.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtB2.Text, out b2) || b2 < 0 || (b2==0&&shape!=SectionShapeType.ColdFormedZ)) return false;
            }
            if (PanelTf2.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtTf2.Text, out tf2) || tf2 <= 0) return false;
            }
            if (PanelLip.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtLip.Text, out lip) || lip < 0) return false;
            }
            if (PanelGap.Visibility == Visibility.Visible)
            {
                if (!TryParseVal(TxtGap.Text, out gap) || gap < 0) return false;
            }

            profile = new SectionProfile(
                string.IsNullOrEmpty(name) ? "PREVIEW" : name,
                shape, h, b, tw, tf, b2, tf2, lip, gap);

            if(shape==SectionShapeType.RectTube||shape==SectionShapeType.SquareTube)
            {
                if(!TryParseVal(TxtOuterCorner.Text,out double ro)||!TryParseVal(TxtInnerCorner.Text,out double ri))return false;
                profile.OuterCornerRadiusMm=ro;profile.InnerCornerRadiusMm=ri;
                try{if(profile.HasRoundedTube)RoundedTubeProfile.Create(profile);}catch(ArgumentException){return false;}
            }
            if(shape==SectionShapeType.HBeam||shape==SectionShapeType.ColdFormedC||shape==SectionShapeType.ColdFormedZ)
            {
                if(!TryParseVal(TxtRoot.Text,out double root))return false;
                profile.RootRadiusMm=root;
                try{if(profile.HasTaperedChannel)TaperedChannelProfile.Create(profile);}catch(ArgumentException){return false;}
            }
            if(shape==SectionShapeType.Channel||shape==SectionShapeType.IBeam)
            {
                if(!TryParseVal(TxtSlope.Text,out double slope)||!TryParseVal(TxtRoot.Text,out double root)
                    ||!TryParseVal(TxtToe.Text,out double toe)||!TryParseVal(TxtGauge.Text,out double gauge))return false;
                profile.FlangeSlopeDeg=slope;profile.RootRadiusMm=root;profile.ToeRadiusMm=toe;profile.FlangeThicknessGaugeMm=gauge;
                try{if(profile.HasTaperedChannel)TaperedChannelProfile.Create(profile);}catch(ArgumentException){return false;}
            }

            if (_isManualMetricsActive)
            {
                if (TryParseVal(TxtArea.Text, out double mArea) && mArea > 0)
                    profile.ManualAreaCm2 = mArea;
                if (TryParseVal(TxtWeight.Text, out double mWeight) && mWeight > 0)
                    profile.ManualUnitWeightKgPerM = mWeight;
                if (TryParseVal(TxtSurface.Text, out double mSurface) && mSurface > 0)
                    profile.ManualUnitSurfaceM2PerM = mSurface;
            }

            return true;
        }

        private void UpdateLivePreview(bool refreshAutoMetrics = true)
        {
            if (PreviewControl == null || TxtMetricSource == null) return;
            if (TryBuildProfileFromForm(out SectionProfile sec, requireName: false))
            {
                PreviewControl.Profile = sec;
                if (refreshAutoMetrics)
                {
                    _isSuppressingEvents = true;
                    TxtArea.Text = sec.GetCalculatedAreaCm2().ToString("0.00", CultureInfo.InvariantCulture);
                    TxtWeight.Text = sec.GetCalculatedUnitWeightKgPerM().ToString("0.00", CultureInfo.InvariantCulture);
                    TxtSurface.Text = sec.GetCalculatedUnitSurfaceM2PerM().ToString("0.000", CultureInfo.InvariantCulture);
                    TxtMetricSource.Text = "公式计算";
                    _isSuppressingEvents = false;
                }
                else
                {
                    TxtMetricSource.Text = _isManualMetricsActive ? "手册/自定义" : "公式计算";
                }
            }
        }

        private static bool TryParseVal(string text, out double val)
        {
            return double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        private void OnAddSectionClick(object sender, RoutedEventArgs e)
        {
            string name = TxtName.Text?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                SetStatus("请输入截面代号。");
                MessageBox.Show(this, "请输入截面代号！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtName.Focus();
                return;
            }

            if (!TryBuildProfileFromForm(out SectionProfile profile, requireName: true))
            {
                SetStatus("截面尺寸参数必须为有效数值。");
                MessageBox.Show(this, "截面尺寸参数必须为有效数值！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 仅当当前表格确实选中了同名截面时，允许原地更新；否则若名称已存在则禁止重复
            string selectedName = (GridSections.SelectedItem is SectionProfile curSel) ? curSel.Name : null;
            string editingKey = string.Equals(selectedName, name, StringComparison.OrdinalIgnoreCase)
                ? selectedName
                : null;

            if (!SectionCatalogService.TryAddOrUpdate(profile, editingKey, out string dupErr))
            {
                SetStatus(dupErr);
                MessageBox.Show(this, dupErr, "截面名称重复", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtName.Focus();
                TxtName.SelectAll();
                return;
            }

            bool wasUpdate = editingKey != null;
            _editingOriginalName = profile.Name;
            string targetNodeKey = $"SHAPE_{(int)profile.Shape}";
            RebuildCategoryTree(targetNodeKey);
            RefreshTableAndSummary();

            // 选中刚新增或更新的行
            if (GridSections.ItemsSource is IEnumerable<SectionProfile> list)
            {
                var added = list.FirstOrDefault(x => string.Equals(x.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
                if (added != null)
                {
                    GridSections.SelectedItem = added;
                    GridSections.ScrollIntoView(added);
                }
            }

            SetStatus(wasUpdate
                ? $"已更新截面「{profile.Name}」（{profile.ShapeDisplayName}）"
                : $"已新增截面「{profile.Name}」（{profile.ShapeDisplayName}）");
        }

        private void OnDeleteSectionClick(object sender, RoutedEventArgs e)
        {
            if (GridSections.SelectedItem is SectionProfile sel)
            {
                if (MessageBox.Show(
                        this,
                        $"确定删除截面「{sel.Name}」（{sel.ShapeDisplayName}）吗？",
                        "确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                if (!SectionCatalogService.Remove(sel.Name))
                {
                    MessageBox.Show(this, "该截面类型至少需保留 1 条默认规格，无法删除最后一条。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                _editingOriginalName = null;
                RebuildCategoryTree(_currentFilter?.Key ?? "ALL");
                RefreshTableAndSummary();
                SetStatus($"已删除截面「{sel.Name}」");
            }
            else
            {
                MessageBox.Show(this, "请先在表格中选中要删除的规格行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>统一导出入口：按扩展名自动选择 Excel 或 CSV。</summary>
        private void OnExportClick(object sender, RoutedEventArgs e)
        {
            var sfd = new SaveFileDialog
            {
                Title = "导出型钢截面库",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 文件 (*.csv)|*.csv",
                DefaultExt = ".xlsx",
                FileName = $"钢结构型钢截面库_{DateTime.Now:yyyyMMdd_HHmm}"
            };
            if (sfd.ShowDialog(this) != true) return;

            bool csv = sfd.FilterIndex == 2 ||
                       sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
            try
            {
                if (csv)
                {
                    SectionCatalogService.ExportCatalogToCsv(sfd.FileName);
                    SetStatus("已导出 CSV：" + System.IO.Path.GetFileName(sfd.FileName));
                }
                else
                {
                    SectionCatalogService.ExportCatalogToXlsx(sfd.FileName);
                    SetStatus("已导出 Excel：" + System.IO.Path.GetFileName(sfd.FileName));
                }
            }
            catch (Exception ex)
            {
                SetStatus("导出失败：" + ex.Message);
            }
        }

        private void OnImportClick(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "导入型钢截面库 (.xlsx / .csv)",
                Filter = "Excel 或 CSV (*.xlsx;*.csv)|*.xlsx;*.csv"
            };

            if (ofd.ShowDialog(this) == true)
            {
                try
                {
                    int count = SectionCatalogService.ImportCatalogFromFile(ofd.FileName, replaceExisting: false);
                    RebuildCategoryTree(_currentFilter?.Key ?? "ALL");
                    RefreshTableAndSummary();
                    SetStatus($"已导入/更新 {count} 条截面规格");
                }
                catch (Exception ex)
                {
                    SetStatus("导入失败：" + ex.Message);
                }
            }
        }

        private void OnResetDefaultClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "确定恢复默认国标与工程截面库吗？当前自定义修改将被覆盖。", "确认", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                SectionCatalogService.ResetToDefaults();
                RebuildCategoryTree(_currentFilter?.Key ?? "ALL");
                RefreshTableAndSummary();
            }
        }

        private void OnOpenStorageFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string filePath = SectionCatalogService.CatalogFilePath;
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                if (File.Exists(filePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                }
                else if (!string.IsNullOrEmpty(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                SetStatus("无法打开目录：" + ex.Message);
            }
        }

        private void OnSaveCloseClick(object sender, RoutedEventArgs e)
        {
            SectionCatalogService.SaveCatalog();
            DialogResult = true;
            Close();
        }

        // ==================== Tab 2: 螺栓标准件库管理 ====================

        private void SetBoltStatus(string text)
        {
            if (TxtBoltStorageInfo != null) TxtBoltStorageInfo.Text = text ?? string.Empty;
        }

        private void InitBoltTab()
        {
            _isSuppressingBoltEvents = true;
            try
            {
                if (RbBoltFilterAll != null) RbBoltFilterAll.IsChecked = true;
                if (RbBoltKindHighHex != null) RbBoltKindHighHex.IsChecked = true;
            }
            finally
            {
                _isSuppressingBoltEvents = false;
            }

            RefreshBoltTable();
            SetBoltStatus($"本地螺栓库（UTF-8 CSV）：{BoltCatalogService.GetUserCatalogPath()}");
        }

        private string GetSelectedBoltFilterCode()
        {
            if (RbBoltFilterHighHex?.IsChecked == true) return "HighStrengthHex";
            if (RbBoltFilterTorshear?.IsChecked == true) return "Torshear";
            if (RbBoltFilterOrdinary?.IsChecked == true) return "OrdinaryHex";
            if (RbBoltFilterAnchor?.IsChecked == true) return "Anchor";
            return "ALL";
        }

        private string GetSelectedBoltKindCode()
        {
            if (RbBoltKindTorshear?.IsChecked == true) return "Torshear";
            if (RbBoltKindOrdinary?.IsChecked == true) return "OrdinaryHex";
            if (RbBoltKindAnchor?.IsChecked == true) return "Anchor";
            return "HighStrengthHex";
        }

        private void RefreshBoltTable(string selectDesignation = null)
        {
            if (GridBolts == null) return;

            var all = BoltCatalogService.GetAll();
            if (TxtBoltSummary != null)
                TxtBoltSummary.Text = $"共 {all.Count} 条标准螺栓规格";

            string kindCode = GetSelectedBoltFilterCode();
            IEnumerable<BoltCatalogItem> filtered = all;
            if (!string.Equals(kindCode, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(b =>
                    string.Equals(b.BoltKind, kindCode, StringComparison.OrdinalIgnoreCase));
            }

            string keyword = TxtBoltSearch?.Text?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = filtered.Where(b =>
                    (b.Designation != null && b.Designation.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (b.Standard != null && b.Standard.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (b.BoltKindDisplay != null && b.BoltKindDisplay.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var list = filtered.ToList();
            GridBolts.ItemsSource = null;
            GridBolts.ItemsSource = list;

            if (TxtBoltFilteredCount != null)
                TxtBoltFilteredCount.Text = $"{list.Count} 项";

            if (!string.IsNullOrWhiteSpace(selectDesignation))
            {
                var target = list.FirstOrDefault(b =>
                    string.Equals(b.Designation, selectDesignation, StringComparison.OrdinalIgnoreCase));
                if (target != null)
                {
                    GridBolts.SelectedItem = target;
                    GridBolts.ScrollIntoView(target);
                }
            }
            else if (list.Count > 0 && string.IsNullOrWhiteSpace(TxtBoltDesignation?.Text))
            {
                FillBoltForm(list[0]);
            }

            if (BtnDeleteBolt != null)
                BtnDeleteBolt.IsEnabled = GridBolts.SelectedItem is BoltCatalogItem;
        }

        private void OnBoltFilterRadioChecked(object sender, RoutedEventArgs e)
        {
            if (_isSuppressingBoltEvents) return;
            RefreshBoltTable();
        }

        private void OnBoltSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSuppressingBoltEvents) return;
            RefreshBoltTable();
        }

        private void OnClearBoltSearchClick(object sender, RoutedEventArgs e)
        {
            if (TxtBoltSearch != null)
            {
                TxtBoltSearch.Text = string.Empty;
                TxtBoltSearch.Focus();
            }
        }

        private void OnBoltGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (BtnDeleteBolt != null)
                BtnDeleteBolt.IsEnabled = GridBolts.SelectedItem is BoltCatalogItem;

            if (GridBolts.SelectedItem is BoltCatalogItem sel)
            {
                FillBoltForm(sel);
            }
        }

        private void FillBoltForm(BoltCatalogItem bolt)
        {
            if (bolt == null) return;
            var inv = CultureInfo.InvariantCulture;
            TxtBoltDesignation.Text = bolt.Designation ?? string.Empty;
            TxtBoltStandard.Text = bolt.Standard ?? string.Empty;
            SelectBoltKindCombo(bolt.BoltKind);
            TxtBoltDiameter.Text = bolt.DiameterMm.ToString(inv);
            TxtBoltHoleDiameter.Text = bolt.HoleDiameterMm.ToString("0.##", inv);
            TxtBoltEffectiveArea.Text = bolt.EffectiveAreaMm2.ToString("0.##", inv);
            TxtBoltPreload10_9.Text = bolt.Preload10_9Kn.ToString("0.##", inv);
            TxtBoltPreload8_8.Text = bolt.Preload8_8Kn.ToString("0.##", inv);
            TxtBoltHeadAcrossFlats.Text = bolt.HeadAcrossFlatsMm.ToString("0.##", inv);
            TxtBoltWasherOuterDia.Text = bolt.WasherOuterDiaMm.ToString("0.##", inv);
            TxtBoltNutHeight.Text = bolt.NutHeightMm.ToString("0.##", inv);
            TxtBoltHeadHeight.Text = bolt.HeadHeightMm.ToString("0.##", inv);
            TxtBoltWasherThickness.Text = bolt.WasherThicknessMm.ToString("0.##", inv);
            TxtBoltUnitWeightBase.Text = bolt.UnitWeightBaseKg.ToString("0.####", inv);
            TxtBoltWeightPer10Mm.Text = bolt.WeightPer10MmKg.ToString("0.####", inv);
        }

        private void SelectBoltKindCombo(string boltKind)
        {
            if (string.Equals(boltKind, "Torshear", StringComparison.OrdinalIgnoreCase))
            {
                if (RbBoltKindTorshear != null) RbBoltKindTorshear.IsChecked = true;
            }
            else if (string.Equals(boltKind, "OrdinaryHex", StringComparison.OrdinalIgnoreCase))
            {
                if (RbBoltKindOrdinary != null) RbBoltKindOrdinary.IsChecked = true;
            }
            else if (string.Equals(boltKind, "Anchor", StringComparison.OrdinalIgnoreCase))
            {
                if (RbBoltKindAnchor != null) RbBoltKindAnchor.IsChecked = true;
            }
            else
            {
                if (RbBoltKindHighHex != null) RbBoltKindHighHex.IsChecked = true;
            }
        }

        private bool TryBuildBoltFromForm(out BoltCatalogItem bolt, out string errorMsg)
        {
            bolt = null;
            errorMsg = null;

            string desig = TxtBoltDesignation.Text?.Trim();
            if (string.IsNullOrEmpty(desig))
            {
                errorMsg = "请输入螺栓规格代号（如 M20、M16C）。";
                return false;
            }

            if (!int.TryParse(TxtBoltDiameter.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int dia) || dia <= 0)
            {
                errorMsg = "公称直径必须为正整数（mm）。";
                return false;
            }

            if (!TryParseVal(TxtBoltHoleDiameter.Text, out double hole) || hole <= 0)
            {
                errorMsg = "标准孔径必须为正数（mm）。";
                return false;
            }

            double ParseNonNeg(string s, double defVal = 0.0) =>
                TryParseVal(s, out double v) && v >= 0 ? v : defVal;

            string kindCode = GetSelectedBoltKindCode();
            string standard = TxtBoltStandard.Text?.Trim();
            if (string.IsNullOrEmpty(standard))
            {
                switch (kindCode)
                {
                    case "Torshear": standard = "GB/T 3632-2008"; break;
                    case "OrdinaryHex": standard = "GB/T 5780-2016"; break;
                    case "Anchor": standard = "GB/T 799-2020"; break;
                    default: standard = "GB/T 1228-2006"; break;
                }
            }

            bolt = new BoltCatalogItem
            {
                Designation = desig,
                Standard = standard,
                BoltKind = kindCode,
                DiameterMm = dia,
                HoleDiameterMm = hole,
                EffectiveAreaMm2 = ParseNonNeg(TxtBoltEffectiveArea.Text),
                Preload10_9Kn = ParseNonNeg(TxtBoltPreload10_9.Text),
                Preload8_8Kn = ParseNonNeg(TxtBoltPreload8_8.Text),
                HeadAcrossFlatsMm = ParseNonNeg(TxtBoltHeadAcrossFlats.Text, Math.Round(dia * 1.6)),
                WasherOuterDiaMm = ParseNonNeg(TxtBoltWasherOuterDia.Text, Math.Round(dia * 2.0)),
                NutHeightMm = ParseNonNeg(TxtBoltNutHeight.Text, dia),
                HeadHeightMm = ParseNonNeg(TxtBoltHeadHeight.Text, kindCode == "Anchor" ? 0 : Math.Round(dia * 0.65)),
                WasherThicknessMm = ParseNonNeg(TxtBoltWasherThickness.Text, dia >= 27 ? 5 : 4),
                WrenchClearanceMm = Math.Round(dia * 1.8),
                UnitWeightBaseKg = ParseNonNeg(TxtBoltUnitWeightBase.Text),
                WeightPer10MmKg = ParseNonNeg(TxtBoltWeightPer10Mm.Text)
            };
            return true;
        }

        private void OnAddOrUpdateBoltClick(object sender, RoutedEventArgs e)
        {
            if (!TryBuildBoltFromForm(out BoltCatalogItem bolt, out string err))
            {
                SetBoltStatus(err);
                MessageBox.Show(this, err, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool existed = BoltCatalogService.GetByDesignation(bolt.Designation) != null;
            BoltCatalogService.AddOrUpdate(bolt);
            RefreshBoltTable(bolt.Designation);
            SetBoltStatus(existed
                ? $"已更新螺栓规格「{bolt.Designation}」（{bolt.BoltKindDisplay}）"
                : $"已新增螺栓规格「{bolt.Designation}」（{bolt.BoltKindDisplay}）");
        }

        private void OnDeleteBoltClick(object sender, RoutedEventArgs e)
        {
            if (GridBolts.SelectedItem is BoltCatalogItem sel)
            {
                if (MessageBox.Show(
                        this,
                        $"确定删除螺栓规格「{sel.Designation}」（{sel.BoltKindDisplay}）吗？",
                        "确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                if (!BoltCatalogService.Delete(sel.Designation))
                {
                    MessageBox.Show(this, "螺栓库至少需保留 1 条规格，无法删除最后一条。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                RefreshBoltTable();
                SetBoltStatus($"已删除螺栓规格「{sel.Designation}」");
            }
            else
            {
                MessageBox.Show(this, "请先在表格中选中要删除的螺栓规格行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnResetDefaultBoltsClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    this,
                    "确定恢复默认国标螺栓库吗？当前自定义修改将被覆盖。",
                    "确认恢复默认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                BoltCatalogService.ResetToDefault();
                RefreshBoltTable();
                SetBoltStatus("已恢复默认国标螺栓库");
            }
        }

        private void OnOpenBoltStorageFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string filePath = BoltCatalogService.GetUserCatalogPath();
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                if (File.Exists(filePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                }
                else if (!string.IsNullOrEmpty(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                SetBoltStatus("无法打开目录：" + ex.Message);
            }
        }
        // ==================== Tab 3: 材质库管理 ====================

        private void SetMaterialStatus(string text)
        {
            if (TxtMatStorageInfo != null) TxtMatStorageInfo.Text = text ?? string.Empty;
        }

        private void InitMaterialTab()
        {
            RefreshMaterialTable();
            SetMaterialStatus($"本地材质库（UTF-8 CSV）：{MaterialCatalogService.GetUserCatalogPath()}");
        }

        private void RefreshMaterialTable(string selectName = null)
        {
            if (GridMaterials == null) return;

            var all = MaterialCatalogService.GetAll();
            if (TxtMatSummary != null)
                TxtMatSummary.Text = $"共 {all.Count} 种钢材材质（碳钢 7850 / 不锈钢 7930 kg/m³）";

            IEnumerable<MaterialCatalogItem> filtered = all;
            string keyword = TxtMatSearch?.Text?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = filtered.Where(m =>
                    (m.Name != null && m.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (m.Category != null && m.Category.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (m.Standard != null && m.Standard.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (m.Remark != null && m.Remark.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var list = filtered.ToList();
            GridMaterials.ItemsSource = null;
            GridMaterials.ItemsSource = list;

            if (TxtMatFilteredCount != null)
                TxtMatFilteredCount.Text = $"{list.Count} 项";

            if (!string.IsNullOrWhiteSpace(selectName))
            {
                var target = list.FirstOrDefault(m =>
                    string.Equals(m.Name, selectName, StringComparison.OrdinalIgnoreCase));
                if (target != null)
                {
                    GridMaterials.SelectedItem = target;
                    GridMaterials.ScrollIntoView(target);
                }
            }
            else if (list.Count > 0 && string.IsNullOrWhiteSpace(TxtMatName?.Text))
            {
                FillMaterialForm(list[0]);
            }

            if (BtnDeleteMaterial != null)
                BtnDeleteMaterial.IsEnabled = GridMaterials.SelectedItem is MaterialCatalogItem;
        }

        private void OnMaterialSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSuppressingMaterialEvents) return;
            RefreshMaterialTable();
        }

        private void OnClearMaterialSearchClick(object sender, RoutedEventArgs e)
        {
            if (TxtMatSearch != null)
            {
                TxtMatSearch.Text = string.Empty;
                TxtMatSearch.Focus();
            }
        }

        private void OnMaterialGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (BtnDeleteMaterial != null)
                BtnDeleteMaterial.IsEnabled = GridMaterials.SelectedItem is MaterialCatalogItem;

            if (GridMaterials.SelectedItem is MaterialCatalogItem sel)
                FillMaterialForm(sel);
        }

        private void FillMaterialForm(MaterialCatalogItem mat)
        {
            if (mat == null) return;
            var inv = CultureInfo.InvariantCulture;
            _isSuppressingMaterialEvents = true;
            try
            {
                TxtMatName.Text = mat.Name ?? string.Empty;
                TxtMatCategory.Text = mat.Category ?? string.Empty;
                TxtMatStandard.Text = mat.Standard ?? string.Empty;
                TxtMatDensity.Text = mat.DensityKgPerM3.ToString("0.##", inv);
                TxtMatModulus.Text = mat.ElasticModulusMpa.ToString("0.##", inv);
                TxtMatPoisson.Text = mat.PoissonRatio.ToString("0.###", inv);
                TxtMatStress.Text = mat.AllowableStressMpa.ToString("0.##", inv);
                TxtMatRemark.Text = mat.Remark ?? string.Empty;
            }
            finally
            {
                _isSuppressingMaterialEvents = false;
            }
        }

        private bool TryBuildMaterialFromForm(out MaterialCatalogItem mat, out string errorMsg)
        {
            mat = null;
            errorMsg = null;

            string name = TxtMatName.Text?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                errorMsg = "请输入材质名称（如 Q355B、S30408）。";
                return false;
            }

            if (!TryParseVal(TxtMatDensity.Text, out double density) || density <= 0)
            {
                errorMsg = "密度必须为正数（kg/m³，如 7850 或 7930）。";
                return false;
            }

            if (!TryParseVal(TxtMatModulus.Text, out double modulus) || modulus <= 0)
            {
                errorMsg = "弹性模量必须为正数（MPa，如 206000）。";
                return false;
            }

            if (!TryParseVal(TxtMatPoisson.Text, out double poisson) || poisson <= 0 || poisson >= 0.5)
            {
                errorMsg = "泊松比必须在 (0, 0.5) 范围内（如 0.30）。";
                return false;
            }

            if (!TryParseVal(TxtMatStress.Text, out double stress) || stress <= 0)
            {
                errorMsg = "许用应力必须为正数（MPa）。";
                return false;
            }

            mat = new MaterialCatalogItem
            {
                Name = name,
                Category = string.IsNullOrWhiteSpace(TxtMatCategory.Text) ? "自定义钢材" : TxtMatCategory.Text.Trim(),
                DensityKgPerM3 = density,
                ElasticModulusMpa = modulus,
                PoissonRatio = poisson,
                AllowableStressMpa = stress,
                Standard = (TxtMatStandard.Text ?? string.Empty).Trim(),
                Remark = (TxtMatRemark.Text ?? string.Empty).Trim()
            };
            return true;
        }

        private void OnAddOrUpdateMaterialClick(object sender, RoutedEventArgs e)
        {
            if (!TryBuildMaterialFromForm(out MaterialCatalogItem mat, out string err))
            {
                SetMaterialStatus(err);
                MessageBox.Show(this, err, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool existed = MaterialCatalogService.GetByName(mat.Name) != null;
            MaterialCatalogService.AddOrUpdate(mat);
            RefreshMaterialTable(mat.Name);
            SetMaterialStatus(existed
                ? $"已更新材质「{mat.Name}」（密度 {mat.DensityKgPerM3:0.#} kg/m³）"
                : $"已新增材质「{mat.Name}」（密度 {mat.DensityKgPerM3:0.#} kg/m³）");
        }

        private void OnDeleteMaterialClick(object sender, RoutedEventArgs e)
        {
            if (GridMaterials.SelectedItem is MaterialCatalogItem sel)
            {
                if (MessageBox.Show(
                        this,
                        $"确定删除材质「{sel.Name}」吗？旧图若引用此材质，读取时将自动回退至 {MaterialCatalogService.DefaultMaterialName}。",
                        "确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                if (!MaterialCatalogService.Delete(sel.Name))
                {
                    MessageBox.Show(this, "材质库至少需保留 1 条记录，无法删除最后一条。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                RefreshMaterialTable();
                SetMaterialStatus($"已删除材质「{sel.Name}」");
            }
            else
            {
                MessageBox.Show(this, "请先在表格中选中要删除的材质行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnResetDefaultMaterialsClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    this,
                    "确定恢复默认钢材材质库吗？当前自定义修改将被覆盖。",
                    "确认恢复默认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                MaterialCatalogService.ResetToDefault();
                RefreshMaterialTable();
                SetMaterialStatus("已恢复默认钢材材质库");
            }
        }

        private void OnOpenMaterialStorageFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string filePath = MaterialCatalogService.GetUserCatalogPath();
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                if (File.Exists(filePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                }
                else if (!string.IsNullOrEmpty(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                SetMaterialStatus("无法打开目录：" + ex.Message);
            }
        }
    }
}
