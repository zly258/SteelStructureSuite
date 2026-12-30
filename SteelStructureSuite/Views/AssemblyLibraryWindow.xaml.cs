using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Templates;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 独立「组合库」管理与放置窗口（SS_ASSEMBLY_LIBRARY）。
    /// 读写既有 AssemblyTemplates.json，支持放置、重命名、删除、导入、导出、刷新与备注就地编辑。
    /// </summary>
    public partial class AssemblyLibraryWindow : Window
    {
        public AssemblyTemplate SelectedAssemblyTemplateToPlace { get; private set; }

        private sealed class AssemblyRow
        {
            public AssemblyTemplate Assembly { get; set; }

            public string Name => Assembly?.Name ?? string.Empty;

            public string MemberCountText => $"{Assembly?.Members?.Count ?? 0} 件";

            public string DimensionsText { get; set; }

            public string MainSection => string.IsNullOrWhiteSpace(Assembly?.MainSectionSummary)
                ? "-"
                : Assembly.MainSectionSummary;

            public string MaterialSummary { get; set; }

            public string Note
            {
                get => Assembly?.Note ?? string.Empty;
                set
                {
                    if (Assembly == null) return;
                    string v = (value ?? string.Empty).Trim();
                    if (string.Equals(Assembly.Note, v, StringComparison.Ordinal)) return;
                    Assembly.Note = v;
                }
            }

            public string UpdatedAtText
            {
                get
                {
                    DateTime dt = Assembly != null && Assembly.UpdatedAt > DateTime.MinValue
                        ? Assembly.UpdatedAt
                        : (Assembly?.CreatedAt ?? DateTime.MinValue);
                    return dt > DateTime.MinValue ? dt.ToString("yyyy-MM-dd HH:mm") : "-";
                }
            }

            public static AssemblyRow FromTemplate(AssemblyTemplate tpl)
            {
                AssemblyTemplate.ComputeBoundingDimensionsMm(tpl, out double lenX, out double widY, out double hgtZ);
                string dimText = $"{Math.Round(lenX):0}×{Math.Round(widY):0}×{Math.Round(hgtZ):0} mm";

                var mats = (tpl?.Members ?? new List<AssemblyTemplateMember>())
                    .Select(m => m?.Material)
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                string matText = mats.Count == 0
                    ? "-"
                    : (mats.Count <= 2 ? string.Join("/", mats) : string.Join("/", mats.Take(2)) + " 等");

                return new AssemblyRow
                {
                    Assembly = tpl,
                    DimensionsText = dimText,
                    MaterialSummary = matText
                };
            }
        }

        private List<AssemblyRow> _allRows = new List<AssemblyRow>();
        private bool _hasLoaded;

        public AssemblyLibraryWindow()
        {
            InitializeComponent();
            UserSettings.RestoreWindowState(this, "AssemblyLibraryWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "AssemblyLibraryWindow");
            SetStatus(string.Empty);

            // 先显示界面与加载提示，再后台读取组合模板文件，避免打开卡顿。
            Loaded += async (s, e) =>
            {
                if (_hasLoaded) return;
                _hasLoaded = true;
                try
                {
                    var rows = await System.Threading.Tasks.Task.Run(() =>
                        AssemblyTemplateStore.GetAll().Select(AssemblyRow.FromTemplate).ToList());
                    _allRows = rows;
                    ApplyFilter();
                }
                catch (Exception ex)
                {
                    SetStatus("加载组合库失败：" + ex.Message);
                }
                finally
                {
                    if (LoadingPanel != null) LoadingPanel.Visibility = Visibility.Collapsed;
                }
            };
        }

        private void SetStatus(string text)
        {
            if (TxtStatus != null)
                TxtStatus.Text = text ?? string.Empty;
        }

        private void ReloadList(string selectId = null)
        {
            _allRows = AssemblyTemplateStore.GetAll()
                .Select(AssemblyRow.FromTemplate)
                .ToList();
            ApplyFilter(selectId);
        }

        private void ApplyFilter(string selectId = null)
        {
            IEnumerable<AssemblyRow> rows = _allRows;
            string key = (TxtFilter?.Text ?? string.Empty).Trim();
            if (key.Length > 0)
            {
                rows = rows.Where(r =>
                    Contains(r.Name, key) ||
                    Contains(r.MainSection, key) ||
                    Contains(r.MaterialSummary, key) ||
                    Contains(r.Note, key) ||
                    Contains(r.DimensionsText, key));
            }

            var list = rows.ToList();
            DgAssemblies.ItemsSource = list;
            TxtCount.Text = $"{list.Count} 个组合";

            if (!string.IsNullOrWhiteSpace(selectId))
            {
                var target = list.FirstOrDefault(r => string.Equals(r.Assembly?.Id, selectId, StringComparison.OrdinalIgnoreCase));
                if (target != null)
                {
                    DgAssemblies.SelectedItem = target;
                    UpdateActionButtons();
                    return;
                }
            }

            if (list.Count > 0 && DgAssemblies.SelectedItem == null)
                DgAssemblies.SelectedIndex = 0;
            UpdateActionButtons();
        }

        private static bool Contains(string source, string key)
            => !string.IsNullOrEmpty(source) &&
               source.IndexOf(key, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private void UpdateActionButtons()
        {
            bool hasSel = DgAssemblies?.SelectedItem is AssemblyRow;
            if (BtnPlace != null) BtnPlace.IsEnabled = hasSel;
            if (BtnRename != null) BtnRename.IsEnabled = hasSel;
            if (BtnDelete != null) BtnDelete.IsEnabled = hasSel;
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

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateActionButtons();
            DgAssemblies.ToolTip = null;
            if (DgAssemblies.SelectedItem is AssemblyRow row)
            {
                DgAssemblies.ToolTip = $"组合「{row.Name}」｜{row.MemberCountText}｜外形 {row.DimensionsText}｜{row.MainSection}｜{row.MaterialSummary}";
            }
        }

        private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DgAssemblies.CurrentColumn != null && !DgAssemblies.CurrentColumn.IsReadOnly)
                return; // 备注列双击用于进入文本编辑
            if (DgAssemblies.SelectedItem is AssemblyRow)
                OnPlaceClick(sender, e);
        }

        private void OnPlaceClick(object sender, RoutedEventArgs e)
        {
            if (!(DgAssemblies.SelectedItem is AssemblyRow row) || row.Assembly == null)
            {
                SetStatus("请先选择一个组合体");
                return;
            }
            SelectedAssemblyTemplateToPlace = row.Assembly;
            UserSettings.Save();
            DialogResult = true;
            Close();
        }

        private void OnRenameClick(object sender, RoutedEventArgs e)
        {
            if (!(DgAssemblies.SelectedItem is AssemblyRow row) || row.Assembly == null)
            {
                SetStatus("请先选择一个组合体");
                return;
            }

            string newName = PromptForNewName(row.Name);
            if (string.IsNullOrWhiteSpace(newName)) return;
            newName = newName.Trim();
            if (string.Equals(newName, row.Name, StringComparison.Ordinal)) return;

            var duplicate = _allRows.FirstOrDefault(r =>
                !string.Equals(r.Assembly.Id, row.Assembly.Id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.Name, newName, StringComparison.CurrentCultureIgnoreCase));
            if (duplicate != null)
            {
                if (MessageBox.Show(
                        this,
                        $"组合库中已存在名为「{newName}」的组合体，是否覆盖？",
                        "确认覆盖",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning) != MessageBoxResult.Yes)
                {
                    return;
                }
                AssemblyTemplateStore.Delete(duplicate.Assembly.Id);
            }

            if (AssemblyTemplateStore.Rename(row.Assembly.Id, newName))
            {
                ReloadList(row.Assembly.Id);
                SetStatus($"已重命名为「{newName}」");
            }
        }

        private string PromptForNewName(string currentName)
        {
            var dlg = new Window
            {
                Title = "重命名组合体",
                Width = 380,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Owner = this
            };
            var grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var lbl = new TextBlock { Text = "请输入新的组合名称：", Margin = new Thickness(0, 0, 0, 6) };
            Grid.SetRow(lbl, 0);
            var txt = new TextBox { Text = currentName ?? string.Empty, Margin = new Thickness(0, 0, 0, 12) };
            txt.SelectAll();
            Grid.SetRow(txt, 1);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = "确定", Width = 76, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var btnCancel = new Button { Content = "取消", Width = 76, IsCancel = true };
            btnOk.Click += (s, ev) =>
            {
                if (string.IsNullOrWhiteSpace(txt.Text))
                {
                    MessageBox.Show(dlg, "名称不能为空。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                dlg.DialogResult = true;
                dlg.Close();
            };
            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            Grid.SetRow(btnPanel, 2);

            grid.Children.Add(lbl);
            grid.Children.Add(txt);
            grid.Children.Add(btnPanel);
            dlg.Content = grid;
            dlg.Loaded += (s, ev) => txt.Focus();

            return UserSettings.ShowModalChildWindow(this, dlg) == true ? txt.Text : null;
        }

        private void OnCellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction != DataGridEditAction.Commit) return;
            if (!(e.Row.Item is AssemblyRow row) || row.Assembly == null) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    AssemblyTemplateStore.SaveOrUpdate(row.Assembly);
                    SetStatus($"已保存「{row.Name}」的备注");
                }
                catch (Exception ex)
                {
                    ReloadList(row.Assembly.Id);
                    SetStatus("保存失败：" + ex.Message);
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (!(DgAssemblies.SelectedItem is AssemblyRow row) || row.Assembly == null)
            {
                SetStatus("请先选择一个组合体");
                return;
            }

            if (MessageBox.Show(
                    this,
                    $"确定删除组合「{row.Name}」（{row.MemberCountText}）吗？删除后无法恢复。",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            AssemblyTemplateStore.Delete(row.Assembly.Id);
            ReloadList();
            SetStatus($"已删除组合「{row.Name}」");
        }

        private void OnExportClick(object sender, RoutedEventArgs e)
        {
            if (_allRows.Count == 0)
            {
                SetStatus("当前组合库为空，请先对编组后的构件运行 SS_SAVETEMPLATE 存入组合库");
                return;
            }

            var dlg = new SaveFileDialog
            {
                Title = "导出组合库",
                Filter = "组合库文件 (*.json)|*.json",
                DefaultExt = ".json",
                FileName = $"钢结构组合库_{DateTime.Now:yyyyMMdd}.json"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                AssemblyTemplateStore.ExportTo(dlg.FileName);
                SetStatus($"已导出 {_allRows.Count} 个组合体到 {Path.GetFileName(dlg.FileName)}");
            }
            catch (Exception ex)
            {
                SetStatus("导出失败：" + ex.Message);
            }
        }

        private void OnImportClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "导入组合库",
                Filter = "组合库文件 (*.json)|*.json",
                DefaultExt = ".json"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                int conflictCount = AssemblyTemplateStore.CountImportConflicts(dlg.FileName);
                bool overwrite = false;
                if (conflictCount > 0)
                {
                    MessageBoxResult res = MessageBox.Show(
                        this,
                        $"导入文件中有 {conflictCount} 个组合体与现有组合库重名。\n点击「是」覆盖已有同名组合，点击「否」跳过同名项，点击「取消」中止导入。",
                        "发现同名组合体",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);
                    if (res == MessageBoxResult.Cancel) return;
                    overwrite = res == MessageBoxResult.Yes;
                }

                int added = AssemblyTemplateStore.ImportFrom(
                    dlg.FileName,
                    overwriteExisting: overwrite,
                    out int overwrittenCount,
                    out int skippedCount);
                ReloadList();
                SetStatus($"导入完成：新增 {added} 个、覆盖 {overwrittenCount} 个、跳过 {skippedCount} 个");
            }
            catch (Exception ex)
            {
                SetStatus("导入失败：" + ex.Message);
            }
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            string prevId = (DgAssemblies.SelectedItem as AssemblyRow)?.Assembly?.Id;
            AssemblyTemplateStore.Reload();
            ReloadList(prevId);
            SetStatus($"已刷新组合库（共 {_allRows.Count} 个组合体）");
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            UserSettings.Save();
            DialogResult = false;
            Close();
        }
    }
}
