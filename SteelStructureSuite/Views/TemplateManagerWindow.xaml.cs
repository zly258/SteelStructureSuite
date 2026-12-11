using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Templates;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 参数模板管理窗口（左侧构件分类树 + 右侧模板列表与模糊检索）。
    /// 名称与备注可在表格内直接双击编辑，删除走 MessageBox 确认，支持 JSON 导入导出。
    /// </summary>
    public partial class TemplateManagerWindow : Window
    {
        public AssemblyTemplate SelectedAssemblyTemplateToPlace { get; private set; }

        private enum TreeFilterKind
        {
            All,
            Generic,
            AssemblyTemplates,
            Category,
            StructureType
        }

        private sealed class TreeNodeTag
        {
            public TreeFilterKind Kind { get; set; }
            public string CategoryName { get; set; }
            public ParametricStructureType StructureType { get; set; }
            public string DisplayTitle { get; set; }
            public string Key { get; set; }
        }

        private sealed class TemplateRow
        {
            public StructureTemplate Template { get; set; }
            public AssemblyTemplate Assembly { get; set; }
            public bool IsAssembly => Assembly != null;

            public string Name
            {
                get => IsAssembly ? Assembly.Name : Template.Name;
                set
                {
                    string v = (value ?? string.Empty).Trim();
                    if (IsAssembly)
                    {
                        if (string.Equals(Assembly.Name, v, StringComparison.Ordinal)) return;
                        Assembly.Name = v;
                    }
                    else
                    {
                        if (string.Equals(Template.Name, v, StringComparison.Ordinal)) return;
                        Template.Name = v;
                    }
                }
            }

            public string Note
            {
                get => IsAssembly ? Assembly.Note : Template.Note;
                set
                {
                    string v = (value ?? string.Empty).Trim();
                    if (IsAssembly)
                    {
                        if (string.Equals(Assembly.Note, v, StringComparison.Ordinal)) return;
                        Assembly.Note = v;
                    }
                    else
                    {
                        if (string.Equals(Template.Note, v, StringComparison.Ordinal)) return;
                        Template.Note = v;
                    }
                }
            }

            public string CategoryName => IsAssembly
                ? "自由组合体模板"
                : (Template.IsGeneric
                    ? "通用"
                    : (Template.StructureType.HasValue
                        ? new SteelStructureParams { StructureType = Template.StructureType.Value }.CategoryName
                        : "其他结构"));

            public string TypeDisplay => IsAssembly
                ? $"自由组合体 ({Assembly.Members?.Count ?? 0}件)"
                : (Template.IsGeneric
                    ? "通用"
                    : (Template.StructureType.HasValue
                        ? new SteelStructureParams { StructureType = Template.StructureType.Value }.StructureTypeDisplayName
                        : "-"));

            public string SpanText => IsAssembly
                ? Assembly.ApproxSpan.ToString("0.#")
                : (Template.Parameters?.Span.ToString("0.#") ?? "-");

            public string HeightText => IsAssembly
                ? Assembly.ApproxHeight.ToString("0.#")
                : (Template.Parameters?.Height.ToString("0.#") ?? "-");

            public string ColumnSection => IsAssembly
                ? (Assembly.MainSectionSummary ?? "-")
                : (Template.Parameters?.PrimarySectionDisplayName ?? "-");

            public string Material => IsAssembly
                ? (Assembly.Members?.FirstOrDefault()?.Material ?? string.Empty)
                : (Template.Parameters?.Material ?? string.Empty);
        }

        private static readonly string[] OrderedCategoryNames =
        {
            "单根型钢构件",
            "厂房与装置框架",
            "平台梯道与栏杆",
            "化工设备标准件",
            "电力与冶金标准件",
            "管道支吊架",
            "区域组合构件"
        };

        private List<TemplateRow> _allRows = new List<TemplateRow>();
        private TreeNodeTag _currentFilter = new TreeNodeTag { Kind = TreeFilterKind.All, DisplayTitle = "全部模板", Key = "ALL" };
        private bool _suppressTreeEvent;
        private readonly bool _allowPlaceAssembly;

        public TemplateManagerWindow(bool allowPlaceAssembly = true)
        {
            _allowPlaceAssembly = allowPlaceAssembly;
            InitializeComponent();
            if (!_allowPlaceAssembly && BtnPlaceAssembly != null)
            {
                BtnPlaceAssembly.IsEnabled = false;
                BtnPlaceAssembly.ToolTip = "请通过 Ribbon「模板管理」或命令 SS_TEMPLATES 放置自由组合体模板";
            }

            UserSettings.RestoreWindowState(this, "TemplateManagerWindow");
            Closed += (s, e) =>
            {
                UserSettings.SetString("TemplateMgr.LastTreeNode", _currentFilter?.Key ?? "ALL");
                UserSettings.SaveWindowState(this, "TemplateManagerWindow");
            };

            string lastKey = UserSettings.GetString("TemplateMgr.LastTreeNode", "ALL");
            ReloadAll(lastKey);
            int initSingle = _allRows.Count(r => !r.IsAssembly);
            int initAsm = _allRows.Count(r => r.IsAssembly);
            SetStatus($"共 {_allRows.Count} 个自定义模板（单构件 {initSingle} 个，自由组合体 {initAsm} 个）");
        }

        private void SetStatus(string text)
        {
            TxtStatus.Text = text ?? string.Empty;
        }

        private void ReloadAll(string selectKey = null)
        {
            _allRows = StructureTemplateStore.GetAll()
                .Select(t => new TemplateRow { Template = t })
                .Concat(AssemblyTemplateStore.GetAll().Select(a => new TemplateRow { Assembly = a }))
                .ToList();
            RebuildCategoryTree(selectKey ?? _currentFilter?.Key ?? "ALL");
            ApplyFilter();
        }

        private void RebuildCategoryTree(string selectKey)
        {
            _suppressTreeEvent = true;
            TreeCategories.Items.Clear();

            var rootItem = new TreeViewItem
            {
                Header = $"全部模板 ({_allRows.Count})",
                IsExpanded = true,
                Tag = new TreeNodeTag { Kind = TreeFilterKind.All, DisplayTitle = "全部模板", Key = "ALL" }
            };
            TreeViewItem itemToSelect = rootItem;

            int genericCount = _allRows.Count(r => !r.IsAssembly && r.Template.IsGeneric);
            var genericItem = new TreeViewItem
            {
                Header = $"通用模板 ({genericCount})",
                Tag = new TreeNodeTag { Kind = TreeFilterKind.Generic, DisplayTitle = "通用模板", Key = "GENERIC" }
            };
            if (string.Equals(selectKey, "GENERIC", StringComparison.OrdinalIgnoreCase))
                itemToSelect = genericItem;
            rootItem.Items.Add(genericItem);

            int asmCount = _allRows.Count(r => r.IsAssembly);
            var asmItem = new TreeViewItem
            {
                Header = $"自由组合体模板 ({asmCount})",
                Tag = new TreeNodeTag { Kind = TreeFilterKind.AssemblyTemplates, DisplayTitle = "自由组合体模板", Key = "ASM_TPL" }
            };
            if (string.Equals(selectKey, "ASM_TPL", StringComparison.OrdinalIgnoreCase))
                itemToSelect = asmItem;
            rootItem.Items.Add(asmItem);

            var allTypes = Enum.GetValues(typeof(ParametricStructureType))
                .Cast<ParametricStructureType>()
                .Select(t => new SteelStructureParams { StructureType = t })
                .ToList();

            foreach (string catName in OrderedCategoryNames)
            {
                int catCount = _allRows.Count(r => !r.IsAssembly && !r.Template.IsGeneric && r.CategoryName == catName);
                string catKey = "CAT_" + catName;
                var catItem = new TreeViewItem
                {
                    Header = $"{catName} ({catCount})",
                    IsExpanded = catCount > 0,
                    Tag = new TreeNodeTag
                    {
                        Kind = TreeFilterKind.Category,
                        CategoryName = catName,
                        DisplayTitle = catName,
                        Key = catKey
                    }
                };
                if (string.Equals(selectKey, catKey, StringComparison.OrdinalIgnoreCase))
                    itemToSelect = catItem;

                foreach (var probe in allTypes.Where(x => x.CategoryName == catName))
                {
                    ParametricStructureType st = probe.StructureType;
                    int typeCount = _allRows.Count(r => !r.IsAssembly && r.Template.StructureType == st);
                    string typeKey = $"TYPE_{(int)st}";
                    var typeItem = new TreeViewItem
                    {
                        Header = $"{probe.StructureTypeDisplayName} ({typeCount})",
                        Tag = new TreeNodeTag
                        {
                            Kind = TreeFilterKind.StructureType,
                            CategoryName = catName,
                            StructureType = st,
                            DisplayTitle = probe.StructureTypeDisplayName,
                            Key = typeKey
                        }
                    };
                    if (string.Equals(selectKey, typeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        catItem.IsExpanded = true;
                        itemToSelect = typeItem;
                    }
                    catItem.Items.Add(typeItem);
                }

                rootItem.Items.Add(catItem);
            }

            TreeCategories.Items.Add(rootItem);
            if (itemToSelect != null)
            {
                itemToSelect.IsSelected = true;
                _currentFilter = itemToSelect.Tag as TreeNodeTag ?? _currentFilter;
            }
            _suppressTreeEvent = false;
        }

        private void OnTreeCategorySelected(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (_suppressTreeEvent) return;
            if (e.NewValue is TreeViewItem item && item.Tag is TreeNodeTag tag)
            {
                _currentFilter = tag;
                ApplyFilter();
            }
        }

        private void ApplyFilter()
        {
            IEnumerable<TemplateRow> rows = _allRows;

            switch (_currentFilter?.Kind ?? TreeFilterKind.All)
            {
                case TreeFilterKind.Generic:
                    rows = rows.Where(r => !r.IsAssembly && r.Template.IsGeneric);
                    break;
                case TreeFilterKind.AssemblyTemplates:
                    rows = rows.Where(r => r.IsAssembly);
                    break;
                case TreeFilterKind.Category:
                    rows = rows.Where(r => !r.IsAssembly && !r.Template.IsGeneric && r.CategoryName == _currentFilter.CategoryName);
                    break;
                case TreeFilterKind.StructureType:
                    rows = rows.Where(r => !r.IsAssembly && r.Template.StructureType == _currentFilter.StructureType);
                    break;
            }

            string key = (TxtFilter?.Text ?? string.Empty).Trim();
            if (key.Length > 0)
            {
                rows = rows.Where(r =>
                    Contains(r.Name, key) ||
                    Contains(r.Note, key) ||
                    Contains(r.TypeDisplay, key) ||
                    Contains(r.CategoryName, key) ||
                    Contains(r.ColumnSection, key) ||
                    Contains(r.Material, key));
            }

            var list = rows.ToList();
            DgTemplates.ItemsSource = list;
            TxtCurrentCategory.Text = _currentFilter?.DisplayTitle ?? "全部模板";
            if ((_currentFilter?.Kind ?? TreeFilterKind.All) == TreeFilterKind.All)
            {
                int sc = list.Count(r => !r.IsAssembly);
                int ac = list.Count(r => r.IsAssembly);
                TxtCount.Text = $"单构件 {sc} / 组合体 {ac}";
            }
            else
            {
                TxtCount.Text = $"{list.Count} 个模板";
            }

            if (list.Count > 0 && DgTemplates.SelectedItem == null)
                DgTemplates.SelectedIndex = 0;
        }

        private static bool Contains(string source, string key)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(key, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void OnFilterChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        private void OnClearFilterClick(object sender, RoutedEventArgs e)
        {
            TxtFilter.Text = string.Empty;
            TxtFilter.Focus();
        }

        private void OnTemplateSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(DgTemplates.SelectedItem is TemplateRow row))
            {
                if (BtnPlaceAssembly != null) BtnPlaceAssembly.IsEnabled = false;
                return;
            }

            if (BtnPlaceAssembly != null) BtnPlaceAssembly.IsEnabled = _allowPlaceAssembly && row.IsAssembly;

            if (row.IsAssembly)
            {
                SetStatus($"组合体模板「{row.Name}」｜共 {row.Assembly.Members?.Count ?? 0} 件｜约 {row.SpanText}×{row.HeightText} mm｜{row.ColumnSection}");
                return;
            }

            SteelStructureParams p = row.Template.Parameters;
            if (p == null) return;

            SetStatus($"{row.TypeDisplay}｜跨度 {p.Span:0.#}　高 {p.Height:0.#}　" +
                      (p.StructureType == ParametricStructureType.SteelPlate
                          ? $"{p.PrimarySectionDisplayName}　{p.Material}"
                          : $"柱 {p.ColumnSection}　梁 {p.BeamSection}　{p.Material}"));
        }

        private void OnPlaceAssemblyClick(object sender, RoutedEventArgs e)
        {
            if (!(DgTemplates.SelectedItem is TemplateRow row) || !row.IsAssembly)
            {
                SetStatus("请先选择一个自由组合体模板");
                return;
            }
            SelectedAssemblyTemplateToPlace = row.Assembly;
            UserSettings.Save();
            DialogResult = true;
            Close();
        }

        /// <summary>表格内编辑结束：写回存储。</summary>
        private void OnCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction != DataGridEditAction.Commit) return;
            if (!(e.Row.Item is TemplateRow row)) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                string name = (row.Name ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    ReloadAll();
                    SetStatus("名称不能为空，已还原");
                    return;
                }

                try
                {
                    if (row.IsAssembly)
                        AssemblyTemplateStore.SaveOrUpdate(row.Assembly);
                    else
                        StructureTemplateStore.Save(row.Template);
                    SetStatus($"已保存「{row.Name}」");
                }
                catch (Exception ex)
                {
                    ReloadAll();
                    SetStatus("保存失败：" + ex.Message);
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!(DgTemplates.SelectedItem is TemplateRow row))
            {
                SetStatus("请先选中一个模板");
                return;
            }

            if (MessageBox.Show(
                    this,
                    $"确定删除模板「{row.Name}」吗？删除后无法恢复。",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            if (row.IsAssembly)
                AssemblyTemplateStore.Delete(row.Assembly.Id);
            else
                StructureTemplateStore.Delete(row.Template.Id);
            SetStatus($"已删除「{row.Name}」");
            ReloadAll();
        }

        private void OnImportClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "导入参数模板（支持单构件与自由组合体模板）",
                Filter = "模板文件 (*.json)|*.json",
                DefaultExt = ".json"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                StructureTemplateStore.ImportBundleFrom(
                    dlg.FileName,
                    out int addedSingle,
                    out int addedAsm,
                    out int skippedSingle,
                    out int skippedAsm);
                ReloadAll();
                int totalSkipped = skippedSingle + skippedAsm;
                SetStatus(totalSkipped > 0
                    ? $"导入完成：新增单构件 {addedSingle} 个、组合体 {addedAsm} 个，跳过重复 {totalSkipped} 个"
                    : $"导入完成：新增单构件 {addedSingle} 个、组合体 {addedAsm} 个");
            }
            catch (Exception ex)
            {
                SetStatus("导入失败：" + ex.Message);
            }
        }

        private void OnExportClick(object sender, RoutedEventArgs e)
        {
            if (_allRows.Count == 0)
            {
                SetStatus("当前没有可导出的自定义模板，请先在建模窗口点击「存为模板」或运行 SS_SAVETEMPLATE");
                return;
            }

            var dlg = new SaveFileDialog
            {
                Title = "导出全部参数模板（含单构件与自由组合体）",
                Filter = "模板文件 (*.json)|*.json",
                DefaultExt = ".json",
                FileName = $"钢结构参数模板_{DateTime.Now:yyyyMMdd}.json"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                StructureTemplateStore.ExportBundleTo(dlg.FileName, out int singleCount, out int asmCount);
                SetStatus($"已导出单构件 {singleCount} 个、自由组合体 {asmCount} 个模板到 " + Path.GetFileName(dlg.FileName));
            }
            catch (Exception ex)
            {
                SetStatus("导出失败：" + ex.Message);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            UserSettings.Save();
            DialogResult = true;
            Close();
        }
    }
}
