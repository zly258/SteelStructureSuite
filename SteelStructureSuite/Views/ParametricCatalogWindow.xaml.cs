using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 参数化构件库选型窗口：
    /// 左侧为「常用收藏 + 8 大行业分类树 + 关键字搜索」，右侧为「AutoCAD 真实三维预览图 + 规范与功能摘要」，
    /// 选定后进入对应构件的参数设置面板。
    /// </summary>
    public partial class ParametricCatalogWindow : Window
    {
        private readonly string _initialGroupId;
        private readonly HashSet<string> _favorites;
        private readonly List<RibbonMenuGroupSpec> _catalogGroups;
        private StandardCatalogEntry _selectedEntry;

        public ParametricStructureType? SelectedStructureType { get; private set; }
        public string SelectedCommandName { get; private set; }

        public ParametricCatalogWindow(string initialGroupId = null)
        {
            InitializeComponent();
            _initialGroupId = initialGroupId;
            _favorites = UserSettings.GetFavoriteStructureTypes();

            List<RibbonMenuPanelSpec> panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            RibbonMenuPanelSpec paramPanel = panels.FirstOrDefault(p => p.PanelId == "PANEL_PARAMETRIC");
            _catalogGroups = paramPanel?.Groups ?? new List<RibbonMenuGroupSpec>();

            RebuildTree(_initialGroupId);
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void RebuildTree(string preferredGroupId = null)
        {
            string query = (TxtSearch.Text ?? string.Empty).Trim();
            bool favoritesOnly = ChkFavoritesOnly.IsChecked == true;

            TreeCatalog.Items.Clear();

            // 1. 常用收藏分组
            List<StandardCatalogEntry> favEntries = _catalogGroups
                .SelectMany(g => g.Items)
                .Where(e => IsFavorite(e) && MatchesQuery(e, query))
                .GroupBy(e => e.CommandName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            if (favEntries.Count > 0 || favoritesOnly)
            {
                var favNode = new TreeViewItem
                {
                    Header = $"★ 常用收藏（{favEntries.Count}）",
                    IsExpanded = true,
                    FontWeight = FontWeights.SemiBold
                };
                foreach (StandardCatalogEntry entry in favEntries)
                {
                    favNode.Items.Add(CreateLeafNode(entry));
                }
                TreeCatalog.Items.Add(favNode);
            }

            if (favoritesOnly)
            {
                TxtCatalogStats.Text = $"收藏夹：{favEntries.Count} 项";
                SelectFirstLeaf();
                return;
            }

            // 2. 行业/专业分类分组
            int totalShown = 0;
            TreeViewItem preferredGroupNode = null;

            foreach (RibbonMenuGroupSpec group in _catalogGroups)
            {
                List<StandardCatalogEntry> matched = group.Items
                    .Where(e => MatchesQuery(e, query))
                    .ToList();
                if (matched.Count == 0) continue;

                totalShown += matched.Count;
                bool isPreferred = !string.IsNullOrEmpty(preferredGroupId) &&
                                   string.Equals(group.GroupId, preferredGroupId, StringComparison.OrdinalIgnoreCase);

                var groupNode = new TreeViewItem
                {
                    Header = $"{group.Title}（{matched.Count}）",
                    IsExpanded = isPreferred || !string.IsNullOrEmpty(query) || string.IsNullOrEmpty(preferredGroupId),
                    FontWeight = FontWeights.SemiBold
                };

                foreach (StandardCatalogEntry entry in matched)
                {
                    groupNode.Items.Add(CreateLeafNode(entry));
                }

                TreeCatalog.Items.Add(groupNode);
                if (isPreferred) preferredGroupNode = groupNode;
            }

            TxtCatalogStats.Text = $"已显示 {totalShown} 项构件 · 收藏 {_favorites.Count} 项";

            if (preferredGroupNode != null && preferredGroupNode.Items.Count > 0)
            {
                if (preferredGroupNode.Items[0] is TreeViewItem firstLeaf)
                {
                    firstLeaf.IsSelected = true;
                    firstLeaf.BringIntoView();
                    return;
                }
            }

            SelectFirstLeaf();
        }

        private TreeViewItem CreateLeafNode(StandardCatalogEntry entry)
        {
            string star = IsFavorite(entry) ? "★ " : string.Empty;
            string std = string.IsNullOrWhiteSpace(entry.PrimaryStandardCode)
                ? string.Empty
                : $" [{entry.PrimaryStandardCode}]";
            return new TreeViewItem
            {
                Header = $"{star}{entry.DisplayName}{std}",
                Tag = entry,
                FontWeight = FontWeights.Normal
            };
        }

        private void SelectFirstLeaf()
        {
            foreach (object obj in TreeCatalog.Items)
            {
                if (obj is TreeViewItem groupNode && groupNode.Items.Count > 0 && groupNode.Items[0] is TreeViewItem leaf)
                {
                    leaf.IsSelected = true;
                    return;
                }
            }
            UpdatePreview(null);
        }

        private static bool MatchesQuery(StandardCatalogEntry entry, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return (entry.DisplayName?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (entry.Category?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (entry.SubGroup?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (entry.PrimaryStandardCode?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (entry.EngineeringSummary?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private string GetFavoriteKey(StandardCatalogEntry entry)
        {
            if (entry == null) return string.Empty;
            return entry.StructureType.HasValue ? entry.StructureType.Value.ToString() : (entry.CommandName ?? string.Empty);
        }

        private bool IsFavorite(StandardCatalogEntry entry)
        {
            string key = GetFavoriteKey(entry);
            return !string.IsNullOrEmpty(key) && _favorites.Contains(key);
        }

        private void UpdatePreview(StandardCatalogEntry entry)
        {
            _selectedEntry = entry;
            if (entry == null)
            {
                TxtSelectedTitle.Text = "请选择左侧构件";
                TxtSelectedCategory.Text = string.Empty;
                TxtStandardLine.Text = string.Empty;
                TxtSummary.Text = string.Empty;
                TxtCapabilities.Text = string.Empty;
                BtnToggleFavorite.IsEnabled = false;
                BtnNextParams.IsEnabled = false;
                ImgPreview.Source = null;
                TxtNoPreview.Visibility = Visibility.Visible;
                return;
            }

            BtnToggleFavorite.IsEnabled = true;
            BtnNextParams.IsEnabled = true;
            BtnToggleFavorite.Content = IsFavorite(entry) ? "★ 已收藏" : "☆ 收藏";
            BtnNextParams.Content = entry.StructureType.HasValue ? "下一步：配置参数并建模" : "执行绘图命令";

            TxtSelectedTitle.Text = entry.DisplayName;
            TxtSelectedCategory.Text = $"{entry.Category} / {entry.SubGroup}  ({entry.CommandName})";

            string secondary = (entry.SecondaryStandardCodes != null && entry.SecondaryStandardCodes.Count > 0)
                ? "  |  关联：" + string.Join(" / ", entry.SecondaryStandardCodes)
                : string.Empty;
            TxtStandardLine.Text = $"规范依据：{entry.PrimaryStandardCode}（{entry.ClauseOrAtlasRef}）{secondary}";
            TxtSummary.Text = entry.EngineeringSummary;

            var caps = new List<string> { "三维参数化实体" };
            if (entry.HasCalculationEngine) caps.Add("国标计算复核");
            if (entry.HasDxfDetailEngine) caps.Add("DXF 详图引擎");
            TxtCapabilities.Text = "内置能力：" + string.Join(" + ", caps);

            LoadRealComponentImage(entry);
        }

        private void LoadRealComponentImage(StandardCatalogEntry entry)
        {
            string imagePath = ResolveComponentImagePath(entry);
            if (!string.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(imagePath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    ImgPreview.Source = bmp;
                    TxtNoPreview.Visibility = Visibility.Collapsed;
                    return;
                }
                catch
                {
                    // 图片读取异常时退回占位提示
                }
            }

            ImgPreview.Source = null;
            TxtNoPreview.Visibility = Visibility.Visible;
        }

        public static string ResolveComponentImagePath(StandardCatalogEntry entry)
        {
            if (entry?.StructureType == null) return null;
            string fileName = entry.StructureType.Value + ".png";
            string asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;

            string[] candidates =
            {
                Path.Combine(asmDir, "images", "components", fileName),
                Path.Combine(asmDir, "docs", "images", "components", fileName),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "docs", "images", "components", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "docs", "images", "components", fileName)),
                Path.Combine(@"D:\workspace\inventor\SteelStructureSuite\docs\images\components", fileName)
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => RebuildTree();

        private void OnFilterChanged(object sender, RoutedEventArgs e) => RebuildTree();

        private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is TreeViewItem item && item.Tag is StandardCatalogEntry entry)
            {
                UpdatePreview(entry);
            }
            else
            {
                UpdatePreview(null);
            }
        }

        private void OnTreeMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_selectedEntry != null)
            {
                ConfirmSelection();
            }
        }

        private void OnToggleFavoriteClick(object sender, RoutedEventArgs e)
        {
            if (_selectedEntry == null) return;
            string key = GetFavoriteKey(_selectedEntry);
            if (_favorites.Contains(key)) _favorites.Remove(key);
            else _favorites.Add(key);

            UserSettings.SetFavoriteStructureTypes(_favorites);
            StandardCatalogEntry keep = _selectedEntry;
            RebuildTree();
            SelectEntryInTree(keep);
        }

        private void SelectEntryInTree(StandardCatalogEntry target)
        {
            if (target == null) return;
            foreach (object obj in TreeCatalog.Items)
            {
                if (obj is TreeViewItem groupNode)
                {
                    foreach (object child in groupNode.Items)
                    {
                        if (child is TreeViewItem leaf && ReferenceEquals(leaf.Tag, target))
                        {
                            leaf.IsSelected = true;
                            leaf.BringIntoView();
                            return;
                        }
                    }
                }
            }
        }

        private void OnOpenHelpClick(object sender, RoutedEventArgs e)
        {
            var help = new HelpManualWindow();
            help.ShowDialog();
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e) => ConfirmSelection();

        private void ConfirmSelection()
        {
            if (_selectedEntry == null) return;
            SelectedStructureType = _selectedEntry.StructureType;
            SelectedCommandName = _selectedEntry.CommandName;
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
