using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 参数化构件库选型窗口：
    /// 左侧为「常用收藏 + 8 大行业分类树 + 关键字搜索」，
    /// 右侧为「紧凑图文卡片网格（小图适当裁剪 + 名称）+ 底部精简详情条」，
    /// 双击卡片或点击“下一步”进入对应构件的参数设置面板。
    /// </summary>
    public partial class ParametricCatalogWindow : Window
    {
        private sealed class CatalogCardItem
        {
            public StandardCatalogEntry Entry { get; set; }
            public string DisplayName => Entry?.DisplayName ?? string.Empty;
            public string BrowseToolTip => Entry == null ? string.Empty :
                $"{DisplayName}\n{Entry.PrimaryStandardCode}（{Entry.ClauseOrAtlasRef}）\n{Entry.EngineeringSummary}";
            public ImageSource Thumbnail { get; set; }
            public bool IsFavorite { get; set; }
            public System.Windows.Visibility HasImageVisibility => Thumbnail != null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            public System.Windows.Visibility FallbackSchematicVisibility => Thumbnail == null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            public System.Windows.Visibility FavoriteStarVisibility => IsFavorite ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }

        private static readonly ConcurrentDictionary<string, ImageSource> ThumbnailCache =
            new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly object CatalogCacheLock = new object();
        private static List<RibbonMenuGroupSpec> _cachedCatalogGroups;

        private const string LastGroupSettingKey = "Catalog.Parametric.LastGroupId";
        private const string LastCommandSettingKey = "Catalog.Parametric.LastCommand";

        private readonly string _initialGroupId;
        private readonly HashSet<string> _favorites;
        private List<RibbonMenuGroupSpec> _catalogGroups = new List<RibbonMenuGroupSpec>();
        private StandardCatalogEntry _selectedEntry;
        private string _activeGroupId;
        private string _pendingSelectCommand;
        private bool _hasLoaded;
        private bool _suppressSelectionSave;

        public ParametricStructureType? SelectedStructureType { get; private set; }
        public string SelectedCommandName { get; private set; }

        public ParametricCatalogWindow(string initialGroupId = null)
        {
            InitializeComponent();
            _initialGroupId = initialGroupId;
            _favorites = UserSettings.GetFavoriteStructureTypes();
            string savedGroup = UserSettings.GetString(LastGroupSettingKey, "ALL");
            _activeGroupId = !string.IsNullOrWhiteSpace(_initialGroupId)
                ? _initialGroupId
                : (string.IsNullOrWhiteSpace(savedGroup) ? "ALL" : savedGroup);
            _pendingSelectCommand = UserSettings.GetString(LastCommandSettingKey, string.Empty);
            UserSettings.AlignWindowToAutoCadScreen(this);

            // 命中内存缓存时直接秒开；首次打开时先显示窗口与加载提示，再异步构建目录与缓存。
            Loaded += async (s, e) =>
            {
                if (_hasLoaded) return;
                _hasLoaded = true;
                try
                {
                    List<RibbonMenuGroupSpec> cached = GetCachedGroupsOrNull();
                    if (cached != null)
                    {
                        _catalogGroups = cached;
                        RebuildTreeAndCards();
                        if (LoadingPanel != null) LoadingPanel.Visibility = Visibility.Collapsed;
                        return;
                    }

                    var groups = await System.Threading.Tasks.Task.Run(LoadCatalogGroups);
                    _catalogGroups = groups;
                    await Dispatcher.BeginInvoke(new Action(() =>
                    {
                        RebuildTreeAndCards();
                        if (LoadingPanel != null) LoadingPanel.Visibility = Visibility.Collapsed;
                    }), System.Windows.Threading.DispatcherPriority.Background);
                }
                catch
                {
                    if (LoadingPanel != null) LoadingPanel.Visibility = Visibility.Collapsed;
                }
            };
        }

        private static List<RibbonMenuGroupSpec> GetCachedGroupsOrNull()
        {
            lock (CatalogCacheLock)
            {
                return _cachedCatalogGroups;
            }
        }

        private static List<RibbonMenuGroupSpec> LoadCatalogGroups()
        {
            lock (CatalogCacheLock)
            {
                if (_cachedCatalogGroups != null)
                    return _cachedCatalogGroups;

                List<RibbonMenuPanelSpec> panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
                RibbonMenuPanelSpec paramPanel = panels.FirstOrDefault(p => p.PanelId == "PANEL_PARAMETRIC");
                _cachedCatalogGroups = (paramPanel?.Groups ?? new List<RibbonMenuGroupSpec>())
                    .Select(g => new RibbonMenuGroupSpec
                    {
                        GroupId = g.GroupId,
                        Title = g.Title,
                        Glyph = g.Glyph,
                        Items = (g.Items ?? new List<StandardCatalogEntry>())
                            .Where(it => it.StructureType.HasValue)
                            .ToList()
                    })
                    .Where(g => g.Items.Count > 0)
                    .ToList();
                return _cachedCatalogGroups;
            }
        }

        private void RebuildTreeAndCards()
        {
            string query = (TxtSearch.Text ?? string.Empty).Trim();
            bool favoritesOnly = ChkFavoritesOnly.IsChecked == true;

            TreeCatalog.Items.Clear();

            List<StandardCatalogEntry> allEntries = _catalogGroups
                .SelectMany(g => g.Items)
                .GroupBy(e => e.CommandName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            List<StandardCatalogEntry> favMatched = allEntries
                .Where(e => IsFavorite(e) && MatchesQuery(e, query))
                .ToList();

            List<StandardCatalogEntry> allMatched = allEntries
                .Where(e => (!favoritesOnly || IsFavorite(e)) && MatchesQuery(e, query))
                .ToList();

            TreeViewItem nodeToSelect = null;

            // 1. 全部构件节点
            var allNode = new TreeViewItem
            {
                Header = $"全部构件（{allMatched.Count}）",
                Tag = "ALL",
                IsExpanded = true,
                FontWeight = FontWeights.SemiBold
            };
            TreeCatalog.Items.Add(allNode);
            if (_activeGroupId == "ALL" && !favoritesOnly) nodeToSelect = allNode;

            // 2. 常用收藏节点
            var favNode = new TreeViewItem
            {
                Header = $"常用收藏（{favMatched.Count}）",
                Tag = "FAV",
                FontWeight = FontWeights.SemiBold
            };
            TreeCatalog.Items.Add(favNode);
            if (favoritesOnly || _activeGroupId == "FAV") nodeToSelect = favNode;

            // 3. 各行业分类分组节点
            if (!favoritesOnly)
            {
                foreach (RibbonMenuGroupSpec group in _catalogGroups)
                {
                    List<StandardCatalogEntry> matched = group.Items
                        .Where(e => MatchesQuery(e, query))
                        .ToList();
                    if (matched.Count == 0) continue;

                    var groupNode = new TreeViewItem
                    {
                        Header = $"{group.Title}（{matched.Count}）",
                        Tag = group.GroupId,
                        FontWeight = FontWeights.SemiBold
                    };

                    // 当行业分组内包含多个细分子分类（如管道支吊架 5 大子分类）时，自动挂接二级子分类树节点
                    var subBuckets = matched
                        .GroupBy(e => ComponentStandardRegistry.ExtractSubCategoryLabel(e.SubGroup, group.Title), StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (subBuckets.Count > 1)
                    {
                        foreach (var bucket in subBuckets)
                        {
                            string subTag = "SUB:" + group.GroupId + "|" + bucket.Key;
                            var subNode = new TreeViewItem
                            {
                                Header = $"{bucket.Key}（{bucket.Count()}）",
                                Tag = subTag,
                                FontWeight = FontWeights.Normal
                            };
                            groupNode.Items.Add(subNode);
                            if (string.Equals(_activeGroupId, subTag, StringComparison.OrdinalIgnoreCase))
                            {
                                groupNode.IsExpanded = true;
                                nodeToSelect = subNode;
                            }
                        }
                    }

                    allNode.Items.Add(groupNode);
                    if (string.Equals(_activeGroupId, group.GroupId, StringComparison.OrdinalIgnoreCase))
                    {
                        groupNode.IsExpanded = true;
                        nodeToSelect = groupNode;
                    }
                }
            }

            TxtCatalogStats.Text = $"共 {allMatched.Count} 项 · 收藏 {_favorites.Count} 项";

            if (nodeToSelect == null) nodeToSelect = allNode;
            bool searchFocused = TxtSearch != null && TxtSearch.IsKeyboardFocusWithin;
            nodeToSelect.IsSelected = true;
            if (!searchFocused) nodeToSelect.BringIntoView();
            RefreshCardsForActiveGroup();
            if (searchFocused) TxtSearch.Focus();
        }

        private void RefreshCardsForActiveGroup()
        {
            string query = (TxtSearch.Text ?? string.Empty).Trim();
            bool favoritesOnly = ChkFavoritesOnly.IsChecked == true;

            IEnumerable<StandardCatalogEntry> source;
            if (favoritesOnly || _activeGroupId == "FAV")
            {
                source = _catalogGroups
                    .SelectMany(g => g.Items)
                    .Where(IsFavorite)
                    .GroupBy(e => e.CommandName, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First());
            }
            else if (string.IsNullOrEmpty(_activeGroupId) || _activeGroupId == "ALL")
            {
                source = _catalogGroups
                    .SelectMany(g => g.Items)
                    .GroupBy(e => e.CommandName, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First());
            }
            else if (_activeGroupId.StartsWith("SUB:", StringComparison.OrdinalIgnoreCase))
            {
                string payload = _activeGroupId.Substring(4);
                int sep = payload.IndexOf('|');
                if (sep > 0 && sep + 1 < payload.Length)
                {
                    string grpId = payload.Substring(0, sep);
                    string subLabel = payload.Substring(sep + 1);
                    RibbonMenuGroupSpec grp = _catalogGroups.FirstOrDefault(
                        g => string.Equals(g.GroupId, grpId, StringComparison.OrdinalIgnoreCase));
                    source = (grp?.Items ?? Enumerable.Empty<StandardCatalogEntry>())
                        .Where(e => string.Equals(
                            ComponentStandardRegistry.ExtractSubCategoryLabel(e.SubGroup, grp?.Title),
                            subLabel,
                            StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    source = Enumerable.Empty<StandardCatalogEntry>();
                }
            }
            else
            {
                RibbonMenuGroupSpec grp = _catalogGroups.FirstOrDefault(
                    g => string.Equals(g.GroupId, _activeGroupId, StringComparison.OrdinalIgnoreCase));
                source = grp?.Items ?? Enumerable.Empty<StandardCatalogEntry>();
            }

            List<CatalogCardItem> cards = source
                .Where(e => MatchesQuery(e, query))
                .Select(e => new CatalogCardItem
                {
                    Entry = e,
                    Thumbnail = LoadCachedThumbnail(e),
                    IsFavorite = IsFavorite(e)
                })
                .ToList();

            LstCards.ItemsSource = cards;
            if (cards.Count > 0)
            {
                string wantCmd = _selectedEntry?.CommandName ?? _pendingSelectCommand;
                CatalogCardItem keep = !string.IsNullOrWhiteSpace(wantCmd)
                    ? cards.FirstOrDefault(c => string.Equals(c.Entry.CommandName, wantCmd, StringComparison.OrdinalIgnoreCase))
                    : null;
                _pendingSelectCommand = null;
                _suppressSelectionSave = true;
                try
                {
                    LstCards.SelectedItem = keep ?? cards[0];
                    if (keep != null) LstCards.ScrollIntoView(keep);
                }
                finally
                {
                    _suppressSelectionSave = false;
                }
            }
            else
            {
                UpdateSelectedDetail(null);
            }
        }

        private static bool MatchesQuery(StandardCatalogEntry entry, string query)
        {
            if (entry == null) return false;
            if (string.IsNullOrWhiteSpace(query)) return true;

            return (entry.DisplayName?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (entry.Category?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (entry.SubGroup?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (entry.PrimaryStandardCode?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (entry.CommandName?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (entry.EngineeringSummary?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private bool IsFavorite(StandardCatalogEntry entry) =>
            entry != null && _favorites.Contains(GetFavoriteKey(entry));

        private static string GetFavoriteKey(StandardCatalogEntry entry) =>
            entry.StructureType.HasValue ? entry.StructureType.Value.ToString() : entry.CommandName;

        private void UpdateSelectedDetail(StandardCatalogEntry entry)
        {
            _selectedEntry = entry;
            if (entry == null)
            {
                TxtSelectedTitle.Text = "请选择构件卡片";
                TxtSelectedTitle.ToolTip = null;
                BtnToggleFavorite.IsEnabled = false;
                BtnNextParams.IsEnabled = false;
                return;
            }

            BtnToggleFavorite.IsEnabled = true;
            BtnNextParams.IsEnabled = true;
            BtnToggleFavorite.Content = IsFavorite(entry) ? "取消收藏" : "收藏";
            BtnNextParams.Content = entry.StructureType.HasValue ? "配置参数" : "绘图";

            TxtSelectedTitle.Text = entry.DisplayName;
            string secondary = (entry.SecondaryStandardCodes != null && entry.SecondaryStandardCodes.Count > 0)
                ? " | " + string.Join(" / ", entry.SecondaryStandardCodes)
                : string.Empty;
            TxtSelectedTitle.ToolTip = $"{entry.DisplayName}\n{entry.PrimaryStandardCode}（{entry.ClauseOrAtlasRef}）{secondary}\n{entry.EngineeringSummary}";
        }

        private static ImageSource LoadCachedThumbnail(StandardCatalogEntry entry)
        {
            string imagePath = ResolveComponentImagePath(entry);
            if (string.IsNullOrEmpty(imagePath)) return null;

            return ThumbnailCache.GetOrAdd(imagePath, path =>
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.DecodePixelWidth = 360;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch
                {
                    return null;
                }
            });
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
                Path.GetFullPath(Path.Combine(asmDir, "..", "images", "components", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "images", "components", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "docs", "images", "components", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "docs", "images", "components", fileName))
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        private void OnCardSchematicLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is StructureSchematicControl ctrl &&
                ctrl.DataContext is CatalogCardItem card &&
                card.Entry?.StructureType != null &&
                card.Thumbnail == null)
            {
                var sample = new SteelStructureParams { StructureType = card.Entry.StructureType.Value };
                ctrl.RenderSchematic(sample);
            }
        }

        private void OnSearchPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                RebuildTreeAndCards();
            }
        }

        private void OnFilterChanged(object sender, RoutedEventArgs e) => RebuildTreeAndCards();

        private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is TreeViewItem item && item.Tag is string grpId)
            {
                _activeGroupId = grpId;
                if (string.IsNullOrWhiteSpace(_initialGroupId))
                {
                    UserSettings.SetString(LastGroupSettingKey, grpId);
                }
                RefreshCardsForActiveGroup();
            }
        }

        private void OnCardSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LstCards.SelectedItem is CatalogCardItem card)
            {
                UpdateSelectedDetail(card.Entry);
                if (!_suppressSelectionSave && card.Entry != null && !string.IsNullOrWhiteSpace(card.Entry.CommandName))
                {
                    UserSettings.SetString(LastCommandSettingKey, card.Entry.CommandName);
                }
            }
            else
            {
                UpdateSelectedDetail(null);
            }
        }

        private void OnCardMouseDoubleClick(object sender, MouseButtonEventArgs e)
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
            RebuildTreeAndCards();
        }

        private void OnOpenHelpClick(object sender, RoutedEventArgs e)
        {
            var help = new HelpManualWindow();
            UserSettings.ShowModalChildWindow(this, help);
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e) => ConfirmSelection();

        private void ConfirmSelection()
        {
            if (_selectedEntry == null) return;
            SelectedStructureType = _selectedEntry.StructureType;
            SelectedCommandName = _selectedEntry.CommandName;
            if (!string.IsNullOrWhiteSpace(_activeGroupId))
                UserSettings.SetString(LastGroupSettingKey, _activeGroupId);
            if (!string.IsNullOrWhiteSpace(_selectedEntry.CommandName))
                UserSettings.SetString(LastCommandSettingKey, _selectedEntry.CommandName);
            UserSettings.Save();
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
