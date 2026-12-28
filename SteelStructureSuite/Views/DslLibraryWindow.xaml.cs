using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 扩展模型库（DSL）浏览与放置窗口（SS_DSL_LIBRARY）：轴测图卡片 + 名称/分类/标签/说明 + 检索。
    /// 保持纯文字、白底 #FFFFFF / 边框 #E2E8F0 / 强调色 #2F6F9F 既有规范。
    /// </summary>
    public partial class DslLibraryWindow : Window
    {
        public DslLibraryEntry SelectedEntry { get; private set; }

        private List<DslLibraryEntry> _allEntries = new List<DslLibraryEntry>();
        private bool _updatingFilters;
        private const string UserLibraryPathKey = "DslLibrary.UserDirectory";
        private string _userLibraryRoot;
        private string _unavailableUserLibraryRoot;
        private string _builtInLibraryRoot;
        private bool _closed;
        private bool _hasLoaded;
        private bool _isLoading;
        private CancellationTokenSource _reloadCts;
        private CancellationTokenSource _thumbnailCts;
        private readonly SemaphoreSlim _thumbnailSlots = new SemaphoreSlim(3);
        private const int PageSize = 24;
        private List<DslLibraryEntry> _filteredEntries = new List<DslLibraryEntry>();
        private int _pageIndex;
        private int _folderChoiceVersion;

        public DslLibraryWindow()
        {
            InitializeComponent();
            UserSettings.RestoreWindowState(this, "DslLibraryWindow");
            Loaded += async (s, e) =>
            {
                if (_hasLoaded || _closed) return;
                _hasLoaded = true;
                await ReloadEntriesAsync();
            };
            Closed += (s, e) =>
            {
                _closed = true;
                _reloadCts?.Cancel();
                _thumbnailCts?.Cancel();
                UserSettings.SaveWindowState(this, "DslLibraryWindow");
            };
        }

        private async Task ReloadEntriesAsync()
        {
            if (_closed) return;
            var previous = _reloadCts;
            var current = new CancellationTokenSource();
            _reloadCts = current;
            previous?.Cancel();
            var token = current.Token;
            string prevCat = CmbCategory?.SelectedItem as string;
            string configured = UserSettings.GetString(UserLibraryPathKey, string.Empty);
            _updatingFilters = true;
            _isLoading = true;
            _allEntries = new List<DslLibraryEntry>();
            _filteredEntries = new List<DslLibraryEntry>();
            _pageIndex = 0;
            if(PaginationPanel!=null)PaginationPanel.Visibility=Visibility.Collapsed;
            _thumbnailCts?.Cancel();
            LstEntries.ItemsSource = null;
            TxtCount.Text = "加载中";
            TxtPage.Text = "0 / 0";
            TxtLoading.Text = "正在扫描模型库…";
            TxtStatus.Text = "后台扫描 DSL 文件；可取消或切换目录。";
            LoadingPanel.Visibility = Visibility.Visible;
            LoadingBar.IsIndeterminate = true;
            BtnPrevPage.IsEnabled = BtnNextPage.IsEnabled = false;
            UpdateButtons();
            var progress = new Progress<DslLibraryScanProgress>(p =>
            {
                if (_closed || !ReferenceEquals(_reloadCts,current) || !_isLoading || token.IsCancellationRequested) return;
                LoadingBar.IsIndeterminate = p.Total <= 0;
                if (p.Total > 0)
                {
                    LoadingBar.Maximum = p.Total;
                    LoadingBar.Value = p.Completed;
                }
                TxtLoading.Text = p.Total < 0 ? $"正在扫描{p.Source}库目录…"
                    : $"正在加载{p.Source}库… {p.Completed} / {p.Total}";
            });
            try
            {
                // No AutoCAD API or WPF objects are touched by the worker.
                var result = await Task.Run(() =>
                {
                    token.ThrowIfCancellationRequested();
                    string builtIn = DslLibraryService.GetBuiltInLibraryRoot();
                    string user = DslLibraryService.ResolveUserLibraryRoot(configured,
                        DslLibraryService.GetUserLibraryRoot(), out bool fallback);
                    var entries = DslLibraryService.LoadAllCancellable(builtIn, user, token, progress);
                    return new { BuiltIn = builtIn, User = user, Fallback = fallback, Entries = entries };
                }, token);
                if (_closed || token.IsCancellationRequested || !ReferenceEquals(_reloadCts,current)) return;
                _builtInLibraryRoot = result.BuiltIn;
                _userLibraryRoot = result.User;
                _unavailableUserLibraryRoot = result.Fallback ? configured : null;
                TxtUserLibraryPath.Text = _userLibraryRoot;
                TxtUserLibraryLabel.Text = result.Fallback ? "用户库目录（临时默认）" : "用户库目录";
                TxtUserLibraryPath.ToolTip = result.Fallback
                    ? $"保存的目录不可访问：{configured}\n当前临时目录：{_userLibraryRoot}" : _userLibraryRoot;
                BtnResetUserFolder.IsEnabled = !string.IsNullOrWhiteSpace(configured);
                _allEntries = result.Entries;
                var cats = new List<string> { "全部分类" };
                cats.AddRange(_allEntries.Select(e => e.Category).Where(c => !string.IsNullOrWhiteSpace(c))
                    .Distinct(StringComparer.CurrentCulture).OrderBy(c => c, StringComparer.CurrentCulture));
                CmbCategory.ItemsSource = cats;
                CmbCategory.SelectedItem = !string.IsNullOrEmpty(prevCat) && cats.Contains(prevCat) ? prevCat : "全部分类";
                _updatingFilters = false;
                _isLoading = false;
                ApplyFilter();
            }
            catch (OperationCanceledException)
            {
                if (!_closed && ReferenceEquals(_reloadCts,current))
                {
                    TxtStatus.Text = "已取消加载；点击刷新重新扫描。";
                    TxtCount.Text = "已取消";
                }
            }
            catch (Exception ex)
            {
                if (!_closed && ReferenceEquals(_reloadCts,current))
                {
                    TxtStatus.Text = "加载模型库失败：" + ex.Message;
                    TxtCount.Text = "加载失败";
                }
            }
            finally
            {
                if (ReferenceEquals(_reloadCts,current))
                {
                    _reloadCts = null;
                    if (!_closed)
                    {
                        _isLoading = false;
                        _updatingFilters = false;
                        LoadingPanel.Visibility = Visibility.Collapsed;
                        UpdateButtons();
                    }
                }
                current.Dispose();
            }
        }

        private void OnCancelLoadClick(object sender, RoutedEventArgs e)
        {
            // Detach the old generation immediately even if a remote filesystem
            // is blocked in an OS read; it can no longer update this window.
            var cancelled = _reloadCts;
            _reloadCts = null;
            cancelled?.Cancel();
            _isLoading = false;
            _updatingFilters = false;
            LoadingPanel.Visibility = Visibility.Collapsed;
            TxtStatus.Text = "已取消加载；点击刷新重新扫描。";
            TxtCount.Text = "已取消";
            UpdateButtons();
        }

        private void ApplyFilter()
        {
            if (_updatingFilters || _isLoading || _closed || LstEntries == null) return;
            IEnumerable<DslLibraryEntry> rows = _allEntries;

            string cat = CmbCategory?.SelectedItem as string;
            if (!string.IsNullOrEmpty(cat) && cat != "全部分类")
                rows = rows.Where(e => string.Equals(e.Category, cat, StringComparison.CurrentCulture));

            string src = (CmbSource?.SelectedItem as ComboBoxItem)?.Content as string;
            if (src == "内置" || src == "用户")
                rows = rows.Where(e => string.Equals(e.Source, src, StringComparison.Ordinal));

            string key = (TxtFilter?.Text ?? string.Empty).Trim();
            if (key.Length > 0)
            {
                rows = rows.Where(e =>
                    Contains(e.Name, key) ||
                    Contains(e.Category, key) ||
                    Contains(e.Description, key) ||
                    e.Tags.Any(t => Contains(t, key)));
            }

            _filteredEntries = rows.ToList();
            _pageIndex = 0;
            TxtCount.Text = $"{_filteredEntries.Count} 项";
            ShowCurrentPage();
            int bad = _allEntries.Count(e => !string.IsNullOrEmpty(e.LoadError));
            string errTip = bad > 0 ? $"（另有 {bad} 个文件解析失败）" : string.Empty;
            string fallbackTip = _unavailableUserLibraryRoot == null ? string.Empty
                : "用户目录不可访问，使用默认库。";
            TxtStatus.Text = $"{fallbackTip}共 {_allEntries.Count} 项{errTip}";
            UpdateButtons();
        }

        private void ShowCurrentPage()
        {
            if (_isLoading || _closed) return;
            int pages = Math.Max(1, (_filteredEntries.Count + PageSize - 1) / PageSize);
            _pageIndex = Math.Max(0, Math.Min(_pageIndex, pages - 1));
            var old = _thumbnailCts;
            _thumbnailCts = new CancellationTokenSource();
            if (old != null) { old.Cancel(); old.Dispose(); }
            LstEntries.ItemsSource = _filteredEntries.Skip(_pageIndex * PageSize).Take(PageSize).ToList();
            LstEntries.SelectedIndex = -1;
            TxtPage.Text = $"{_pageIndex+1} / {pages}";
            BtnPrevPage.IsEnabled = _pageIndex > 0;
            BtnNextPage.IsEnabled = _pageIndex + 1 < pages;
            PaginationPanel.Visibility = pages>1?Visibility.Visible:Visibility.Collapsed;
            UpdateButtons();
        }

        private void OnPrevPageClick(object sender, RoutedEventArgs e) { _pageIndex--; ShowCurrentPage(); }
        private void OnNextPageClick(object sender, RoutedEventArgs e) { _pageIndex++; ShowCurrentPage(); }

        private async void OnThumbnailLoaded(object sender, RoutedEventArgs e)
        {
            if (!(sender is Image image) || !(image.DataContext is DslLibraryEntry entry)
                || string.IsNullOrWhiteSpace(entry.ThumbnailPath) || _thumbnailCts == null || _closed) return;
            var token = _thumbnailCts.Token;
            bool slot = false;
            try
            {
                await _thumbnailSlots.WaitAsync(token);
                slot = true;
                var bitmap = await Task.Run(() =>
                {
                    token.ThrowIfCancellationRequested();
                    using (var stream = File.OpenRead(entry.ThumbnailPath))
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.DecodePixelWidth = 320;
                        bmp.StreamSource = stream;
                        bmp.EndInit();
                        bmp.Freeze();
                        return bmp;
                    }
                }, token);
                if (!token.IsCancellationRequested && !_closed && image.IsLoaded &&
                    ReferenceEquals(image.DataContext,entry)) image.Source = bitmap;
            }
            catch (OperationCanceledException) { }
            catch (Exception) { /* unreadable/missing image gets a blank preview */ }
            finally { if (slot) _thumbnailSlots.Release(); }
        }

        private static bool Contains(string src, string key) =>
            !string.IsNullOrEmpty(src) && src.IndexOf(key, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private void UpdateButtons()
        {
            var sel = LstEntries?.SelectedItem as DslLibraryEntry;
            bool ok = !_isLoading && !_closed && sel != null && string.IsNullOrEmpty(sel.LoadError);
            if (BtnPlace != null) BtnPlace.IsEnabled = ok;
            if (ok && TxtStatus != null)
                TxtStatus.Text = sel.HasNominalInterfaceReview
                    ? "几何参考：图纸名义接口待复核；未计算承载力。"
                    : "几何放置：自动检查模型，未计算承载力。";
        }

        private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();

        private void OnFilterPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ApplyFilter();
            }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && !string.IsNullOrEmpty(sel.LoadError))
                TxtStatus.Text = $"解析失败：{sel.LoadError}";
        }

        private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e) => SelectForPlacement();

        private void OnPlaceClick(object sender, RoutedEventArgs e) => SelectForPlacement();

        private void SelectForPlacement()
        {
            if (_isLoading || _closed || !(LstEntries?.SelectedItem is DslLibraryEntry sel) || !string.IsNullOrEmpty(sel.LoadError))return;
            SelectedEntry = sel;
            DialogResult = true;
        }

        private async void OnChooseUserFolderClick(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "选择 DSL 用户模型库目录（含分类子目录）";
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrWhiteSpace(_userLibraryRoot)) dlg.SelectedPath = _userLibraryRoot;
                if (dlg.ShowDialog(SteelStructureSuite.Services.Settings.UserSettings.GetWin32Owner(this)) != System.Windows.Forms.DialogResult.OK) return;
                string selected = dlg.SelectedPath;
                int choiceVersion = ++_folderChoiceVersion;
                string path = await Task.Run(() =>
                {
                    return DslLibraryService.TryGetExistingLibraryRoot(selected, out string normalized) ? normalized : null;
                });
                if (_closed || choiceVersion != _folderChoiceVersion) return;
                if (path == null)
                {
                    MessageBox.Show(this, "所选目录不存在或不可访问，当前库保持不变。", "DSL 模型库", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                UserSettings.SetString(UserLibraryPathKey, path);
                UserSettings.Save();
                ResetDirectoryFilters(userOnly: !DslLibraryService.SameDirectory(path, _builtInLibraryRoot));
                await ReloadEntriesAsync();
            }
        }

        private async void OnResetUserFolderClick(object sender, RoutedEventArgs e)
        {
            ++_folderChoiceVersion;
            UserSettings.SetString(UserLibraryPathKey, null);
            UserSettings.Save();
            ResetDirectoryFilters(userOnly: false);
            await ReloadEntriesAsync();
        }

        private void ResetDirectoryFilters(bool userOnly)
        {
            _updatingFilters = true;
            try
            {
                CmbCategory.SelectedIndex = 0;
                CmbSource.SelectedIndex = userOnly ? 2 : 0;
                TxtFilter.Text = string.Empty;
            }
            finally { _updatingFilters = false; }
        }

        private async void OnRefreshClick(object sender, RoutedEventArgs e) => await ReloadEntriesAsync();

        private void OnCloseClick(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
