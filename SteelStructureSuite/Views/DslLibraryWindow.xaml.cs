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
    /// 案例库浏览与放置窗口（SS_DSL_LIBRARY）：轴测图与名称卡片；其余元数据移至提示，检索不变。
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
        private List<DslLibraryEntry> _filteredEntries = new List<DslLibraryEntry>();
        private int _folderChoiceVersion;
        private string _scanNotice = string.Empty;
        private string _selectedCategoryPath = string.Empty;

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
            _thumbnailCts?.Cancel();
            LstEntries.ItemsSource = null;
            if (TvCategories != null) TvCategories.ItemsSource = null;
            TxtCount.Text = "加载中";
            TxtLoading.Text = "正在扫描案例库…";
            _scanNotice = string.Empty;
            TxtStatus.Text = string.Empty;
            LoadingPanel.Visibility = Visibility.Visible;
            LoadingBar.IsIndeterminate = true;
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
                if (BtnOpenUserFolder != null)
                {
                    BtnOpenUserFolder.ToolTip = result.Fallback
                        ? $"保存的目录不可访问：{configured}\n当前打开目录：{_userLibraryRoot}"
                        : $"在资源管理器中打开用户案例库目录：{_userLibraryRoot}";
                }
                _allEntries = result.Entries;
                var treeNodes = DslLibraryService.BuildCategoryTree(_allEntries);
                if (TvCategories != null) TvCategories.ItemsSource = treeNodes;
                var catOptions = new List<DslLibraryCategoryNode>();
                void FlattenTree(IEnumerable<DslLibraryCategoryNode> nodes)
                {
                    foreach (var n in nodes)
                    {
                        catOptions.Add(n);
                        if (n.Children.Count > 0) FlattenTree(n.Children);
                    }
                }
                FlattenTree(treeNodes);
                CmbCategory.DisplayMemberPath = "Label";
                CmbCategory.SelectedValuePath = "CategoryPath";
                CmbCategory.ItemsSource = catOptions;
                CmbCategory.SelectedIndex = 0;
                _selectedCategoryPath = string.Empty;
                _updatingFilters = false;
                _isLoading = false;
                ApplyFilter();
            }
            catch (OperationCanceledException)
            {
                if (!_closed && ReferenceEquals(_reloadCts,current))
                {
                    _scanNotice = "已取消加载；点击刷新重新扫描。";
                    TxtStatus.Text = _scanNotice;
                    TxtCount.Text = "已取消";
                }
            }
            catch (Exception ex)
            {
                if (!_closed && ReferenceEquals(_reloadCts,current))
                {
                    _scanNotice = "加载案例库失败：" + ex.Message;
                    TxtStatus.Text = _scanNotice;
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
            _scanNotice = "已取消加载；点击刷新重新扫描。";
            TxtStatus.Text = _scanNotice;
            TxtCount.Text = "已取消";
            UpdateButtons();
        }

        private void ApplyFilter()
        {
            if (_updatingFilters || _isLoading || _closed || LstEntries == null) return;
            IEnumerable<DslLibraryEntry> rows = _allEntries;

            if (!string.IsNullOrEmpty(_selectedCategoryPath))
                rows = rows.Where(e => DslLibraryService.MatchesCategoryPath(e, _selectedCategoryPath));

            string src = (CmbSource?.SelectedItem as ComboBoxItem)?.Content as string;
            if (src == "内置" || src == "用户")
                rows = rows.Where(e => string.Equals(e.Source, src, StringComparison.Ordinal));

            string key = (TxtFilter?.Text ?? string.Empty).Trim();
            if (key.Length > 0)
            {
                rows = rows.Where(e =>
                    Contains(e.Name, key) ||
                    Contains(e.Category, key) ||
                    Contains(e.CategoryPath, key) ||
                    Contains(e.Description, key) ||
                    e.Tags.Any(t => Contains(t, key)));
            }

            _filteredEntries = rows.ToList();
            if (TxtListHeader != null)
            {
                string title = string.IsNullOrEmpty(_selectedCategoryPath)
                    ? "模型列表（双击创建）"
                    : $"模型列表 · {_selectedCategoryPath.Replace("/", " / ")}（双击创建）";
                TxtListHeader.Text = title;
            }
            TxtCount.Text = $"{_filteredEntries.Count} 项";
            TxtCount.ToolTip = $"案例库共 {_allEntries.Count} 项";
            BindFilteredEntries();
        }

        private void BindFilteredEntries()
        {
            if (_isLoading || _closed) return;
            var old = _thumbnailCts;
            _thumbnailCts = new CancellationTokenSource();
            if (old != null) { old.Cancel(); old.Dispose(); }
            LstEntries.ItemsSource = _filteredEntries;
            LstEntries.SelectedIndex = -1;
            UpdateButtons();
        }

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
            catch (OperationCanceledException exSilent1) { System.Diagnostics.Trace.TraceWarning("[DslLibraryWindow.xaml] " + exSilent1.Message); }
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
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (TxtStatus == null || _isLoading || _closed) return;
            var selected = LstEntries?.SelectedItem as DslLibraryEntry;
            var notices = new List<string>();
            if (!string.IsNullOrEmpty(_scanNotice)) notices.Add(_scanNotice);
            if (_unavailableUserLibraryRoot != null) notices.Add("用户目录不可访问，使用默认库。");
            if (selected != null && !string.IsNullOrEmpty(selected.LoadError))
                notices.Add("解析失败：" + selected.LoadError);
            else
            {
                int bad = _allEntries.Count(e => !string.IsNullOrEmpty(e.LoadError));
                if (bad > 0) notices.Add($"{bad} 个文件解析失败");
                if (_filteredEntries.Count == 0 && string.IsNullOrEmpty(_scanNotice))
                    notices.Add("没有匹配模型");
                notices.Add(selected?.HasNominalInterfaceReview == true
                    ? "接口待复核；未经工程校核" : "未经工程校核");
            }
            TxtStatus.Text = string.Join(" · ", notices);
        }

        private void OnCategoryTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (_updatingFilters || _isLoading || _closed) return;
            var node = e.NewValue as DslLibraryCategoryNode;
            _selectedCategoryPath = node == null || node.IsAll ? string.Empty : (node.CategoryPath ?? string.Empty);
            // 与顶部「分类」下拉框双向同步，保持单一筛选口径
            _updatingFilters = true;
            try
            {
                if (CmbCategory != null && CmbCategory.Items.Count > 0)
                    CmbCategory.SelectedValue = _selectedCategoryPath;
            }
            finally { _updatingFilters = false; }
            ApplyFilter();
        }

        private void OnFilterChanged(object sender, EventArgs e)
        {
            if (_updatingFilters) return;
            if (ReferenceEquals(sender, CmbCategory))
            {
                var node = CmbCategory?.SelectedItem as DslLibraryCategoryNode;
                _selectedCategoryPath = node == null || node.IsAll ? string.Empty : (node.CategoryPath ?? string.Empty);
            }
            ApplyFilter();
        }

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
        }

        private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e) => SelectForPlacement();

        private void OnPlaceClick(object sender, RoutedEventArgs e) => SelectForPlacement();

        private void SelectForPlacement()
        {
            if (_isLoading || _closed || !(LstEntries?.SelectedItem is DslLibraryEntry sel) || !string.IsNullOrEmpty(sel.LoadError))return;
            SelectedEntry = sel;
            DialogResult = true;
        }

        private void OnOpenUserFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = !string.IsNullOrWhiteSpace(_userLibraryRoot)
                    ? _userLibraryRoot
                    : DslLibraryService.GetUserLibraryRoot();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "无法打开用户目录：" + ex.Message;
            }
        }

        private async void OnChooseUserFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.Description = "选择 用户案例库目录（含分类子目录）";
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
                        MessageBox.Show(this, "所选目录不存在或不可访问，当前库保持不变。", "案例库", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    UserSettings.SetString(UserLibraryPathKey, path);
                    UserSettings.Save();
                    ResetDirectoryFilters(userOnly: !DslLibraryService.SameDirectory(path, _builtInLibraryRoot));
                    await ReloadEntriesAsync();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!_closed) TxtStatus.Text = "切换用户目录失败：" + ex.Message;
            }
        }

        private async void OnResetUserFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                ++_folderChoiceVersion;
                UserSettings.SetString(UserLibraryPathKey, null);
                UserSettings.Save();
                ResetDirectoryFilters(userOnly: false);
                await ReloadEntriesAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!_closed) TxtStatus.Text = "重置用户目录失败：" + ex.Message;
            }
        }

        private void ResetDirectoryFilters(bool userOnly)
        {
            _updatingFilters = true;
            try
            {
                _selectedCategoryPath = string.Empty;
                CmbCategory.SelectedIndex = 0;
                CmbSource.SelectedIndex = userOnly ? 2 : 0;
                TxtFilter.Text = string.Empty;
            }
            finally { _updatingFilters = false; }
        }

        private async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            try
            {
                await ReloadEntriesAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!_closed) TxtStatus.Text = "刷新案例库失败：" + ex.Message;
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
