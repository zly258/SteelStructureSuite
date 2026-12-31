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
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 节点库选型窗口：左侧为 5 大节点分类树，右侧为 32 类节点真实图片卡片。
    /// 选定后返回对应节点命令，由调用方在 CAD 中继续拾取主/次构件。
    /// </summary>
    public partial class ConnectionCatalogWindow : Window
    {
        private sealed class CatalogCardItem
        {
            public StandardCatalogEntry Entry { get; set; }
            public string DisplayName => Entry?.DisplayName ?? string.Empty;
            public string BrowseToolTip => Entry == null ? string.Empty :
                $"{DisplayName}\n{Entry.PrimaryStandardCode}（{Entry.ClauseOrAtlasRef}）\n{Entry.EngineeringSummary}";
            public ImageSource Thumbnail { get; set; }
            public Visibility HasImageVisibility => Thumbnail != null ? Visibility.Visible : Visibility.Collapsed;
            public Visibility MissingImageVisibility => Thumbnail == null ? Visibility.Visible : Visibility.Collapsed;
        }

        private static readonly ConcurrentDictionary<string, ImageSource> ThumbnailCache =
            new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly object CatalogCacheLock = new object();
        private static List<RibbonMenuGroupSpec> _cachedCatalogGroups;

        private const string LastGroupSettingKey = "Catalog.Connection.LastGroupId";
        private const string LastCommandSettingKey = "Catalog.Connection.LastCommand";

        private readonly HashSet<string> _favorites;
        private List<RibbonMenuGroupSpec> _catalogGroups = new List<RibbonMenuGroupSpec>();
        private StandardCatalogEntry _selectedEntry;
        private string _activeGroupId = "ALL";
        private string _pendingSelectCommand;
        private bool _hasLoaded;
        private bool _suppressSelectionSave;

        public ConnectionType? SelectedConnectionType { get; private set; }
        public string SelectedCommandName { get; private set; }

        public ConnectionCatalogWindow()
        {
            InitializeComponent();
            _favorites = UserSettings.GetFavoriteConnectionTypes();
            string savedGroup = UserSettings.GetString(LastGroupSettingKey, "ALL");
            _activeGroupId = string.IsNullOrWhiteSpace(savedGroup) ? "ALL" : savedGroup;
            _pendingSelectCommand = UserSettings.GetString(LastCommandSettingKey, string.Empty);
            UserSettings.AlignWindowToAutoCadScreen(this);

            // 命中内存缓存时直接秒开；首次打开时先显示界面与加载提示，再异步构建目录并缓存。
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
                RibbonMenuPanelSpec connectionPanel = panels.FirstOrDefault(p => p.PanelId == "PANEL_CONNECTION");
                _cachedCatalogGroups = (connectionPanel?.Groups ?? new List<RibbonMenuGroupSpec>())
                    .Select(g => new RibbonMenuGroupSpec
                    {
                        GroupId = g.GroupId,
                        Title = g.Title,
                        Glyph = g.Glyph,
                        Items = (g.Items ?? new List<StandardCatalogEntry>())
                            .Where(it => it.ConnectionType.HasValue)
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

            List<StandardCatalogEntry> allMatched = allEntries
                .Where(e => (!favoritesOnly || IsFavorite(e)) && MatchesQuery(e, query))
                .ToList();

            TreeViewItem nodeToSelect = null;
            var allNode = new TreeViewItem
            {
                Header = $"全部节点（{allMatched.Count}）",
                Tag = "ALL",
                IsExpanded = true,
                FontWeight = FontWeights.SemiBold
            };
            TreeCatalog.Items.Add(allNode);
            if (_activeGroupId == "ALL" && !favoritesOnly) nodeToSelect = allNode;

            List<StandardCatalogEntry> favMatched = allEntries
                .Where(e => IsFavorite(e) && MatchesQuery(e, query))
                .ToList();
            var favNode = new TreeViewItem
            {
                Header = $"常用收藏（{favMatched.Count}）",
                Tag = "FAV",
                FontWeight = FontWeights.SemiBold
            };
            TreeCatalog.Items.Add(favNode);
            if (favoritesOnly || string.Equals(_activeGroupId, "FAV", StringComparison.OrdinalIgnoreCase))
                nodeToSelect = favNode;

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
                    allNode.Items.Add(groupNode);
                    if (string.Equals(_activeGroupId, group.GroupId, StringComparison.OrdinalIgnoreCase))
                        nodeToSelect = groupNode;
                }
            }

            TxtCatalogStats.Text = $"共 {allMatched.Count} 类节点 · 收藏 {_favorites.Count} 类";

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
            if (favoritesOnly || string.Equals(_activeGroupId, "FAV", StringComparison.OrdinalIgnoreCase))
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
                    Thumbnail = LoadCachedThumbnail(e)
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

        private bool IsFavorite(StandardCatalogEntry entry) =>
            entry != null && _favorites.Contains(GetFavoriteKey(entry));

        private static string GetFavoriteKey(StandardCatalogEntry entry) =>
            entry.ConnectionType.HasValue ? entry.ConnectionType.Value.ToString() : entry.CommandName;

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

        private void UpdateSelectedDetail(StandardCatalogEntry entry)
        {
            _selectedEntry = entry;
            if (entry == null)
            {
                TxtSelectedTitle.Text = "请选择节点卡片";
                TxtSelectedTitle.ToolTip = null;
                TxtApplicableMembers.Text = string.Empty;
                TxtOrientationRule.Text = string.Empty;
                TxtCodeBasis.Text = string.Empty;
                TxtForbiddenUsage.Text = string.Empty;
                BtnExecute.IsEnabled = false;
                BtnToggleFavorite.IsEnabled = false;
                BtnToggleFavorite.Content = "收藏";
                return;
            }

            BtnExecute.IsEnabled = true;
            BtnToggleFavorite.IsEnabled = true;
            BtnToggleFavorite.Content = IsFavorite(entry) ? "取消收藏" : "收藏";
            TxtSelectedTitle.Text = entry.DisplayName;
            string secondary = (entry.SecondaryStandardCodes != null && entry.SecondaryStandardCodes.Count > 0)
                ? " | " + string.Join(" / ", entry.SecondaryStandardCodes)
                : string.Empty;
            TxtSelectedTitle.ToolTip = $"{entry.DisplayName}\n{entry.PrimaryStandardCode}（{entry.ClauseOrAtlasRef}）{secondary}\n{entry.EngineeringSummary}";

            if (entry.ConnectionType.HasValue)
            {
                ConnectionUsageGuidance guidance = ConnectionSchematicGeometry.GetUsageGuidance(entry.ConnectionType.Value);
                TxtApplicableMembers.Text = guidance.ApplicableMembers;
                TxtOrientationRule.Text = guidance.OrientationRule;
                TxtCodeBasis.Text = guidance.CodeBasis;
                TxtForbiddenUsage.Text = guidance.ForbiddenUsage;
            }
            else
            {
                TxtApplicableMembers.Text = string.Empty;
                TxtOrientationRule.Text = string.Empty;
                TxtCodeBasis.Text = string.Empty;
                TxtForbiddenUsage.Text = string.Empty;
            }
        }

        private static ImageSource LoadCachedThumbnail(StandardCatalogEntry entry)
        {
            string imagePath = ResolveConnectionImagePath(entry);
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

        internal static string ResolveConnectionImagePath(StandardCatalogEntry entry)
        {
            if (entry?.ConnectionType == null) return null;
            string fileName = entry.ConnectionType.Value + ".png";
            string asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;

            string[] candidates =
            {
                Path.Combine(asmDir, "images", "connections", fileName),
                Path.Combine(asmDir, "docs", "images", "connections", fileName),
                Path.GetFullPath(Path.Combine(asmDir, "..", "images", "connections", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "images", "connections", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "docs", "images", "connections", fileName)),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "docs", "images", "connections", fileName)),
                Path.Combine(Environment.CurrentDirectory, "docs", "images", "connections", fileName)
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        private void OnSearchPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                RebuildTreeAndCards();
            }
        }

        private void OnFavoritesFilterChanged(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            RebuildTreeAndCards();
        }

        private void OnToggleFavoriteClick(object sender, RoutedEventArgs e)
        {
            if (_selectedEntry == null) return;
            string key = GetFavoriteKey(_selectedEntry);
            if (_favorites.Contains(key)) _favorites.Remove(key);
            else _favorites.Add(key);

            UserSettings.SetFavoriteConnectionTypes(_favorites);
            RebuildTreeAndCards();
        }

        private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is TreeViewItem item && item.Tag is string grpId)
            {
                _activeGroupId = grpId;
                UserSettings.SetString(LastGroupSettingKey, grpId);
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

        private void OnOpenHelpClick(object sender, RoutedEventArgs e)
        {
            var help = new HelpManualWindow();
            UserSettings.ShowModalChildWindow(this, help);
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e) => ConfirmSelection();

        private void ConfirmSelection()
        {
            if (_selectedEntry == null) return;
            SelectedConnectionType = _selectedEntry.ConnectionType;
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
