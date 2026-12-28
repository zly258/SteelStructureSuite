using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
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
    public enum DslLibraryAction
    {
        None = 0,
        PlaceScatter = 1,
        PlaceGrouped = 2,
        PlaceGeometry = 3
    }

    /// <summary>
    /// 扩展模型库（DSL）浏览与放置窗口（SS_DSL_LIBRARY）：轴测图卡片 + 名称/分类/标签/说明 + 检索。
    /// 保持纯文字、白底 #FFFFFF / 边框 #E2E8F0 / 强调色 #2F6F9F 既有规范。
    /// </summary>
    public partial class DslLibraryWindow : Window
    {
        public DslLibraryEntry SelectedEntry { get; private set; }
        public DslLibraryAction ChosenAction { get; private set; } = DslLibraryAction.None;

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
                : "保存的目录不可访问，临时使用默认库 | ";
            TxtStatus.Text = $"{fallbackTip}内置目录：{_builtInLibraryRoot} | 共 {_allEntries.Count} 项{errTip}";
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
            bool reference=ok&&sel.IsGeometryReference;
            if (BtnPlaceScatter != null) BtnPlaceScatter.IsEnabled = ok&&!reference;
            if (BtnPlaceGrouped != null) BtnPlaceGrouped.IsEnabled = ok&&!reference;
            if(ok&&TxtStatus!=null)
                TxtStatus.Text=reference?"几何参考：双击或直接选择几何放置，工程校核独立。":"工程模式：双击进行工程门禁放置，也可独立几何预检。";
            if (BtnDryRun != null) BtnDryRun.IsEnabled = ok;
            if (BtnGeometryCheck != null) BtnGeometryCheck.IsEnabled = ok;
            if (BtnPlaceGeometry != null) BtnPlaceGeometry.IsEnabled = ok;
        }

        private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();

        private void OnClearFilterClick(object sender, RoutedEventArgs e)
        {
            _updatingFilters = true;
            CmbCategory.SelectedIndex = 0;
            CmbSource.SelectedIndex = 0;
            TxtFilter.Text = string.Empty;
            _updatingFilters = false;
            ApplyFilter();
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && !string.IsNullOrEmpty(sel.LoadError))
                TxtStatus.Text = $"解析失败：{sel.LoadError}";
        }

        private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && string.IsNullOrEmpty(sel.LoadError))
                ConfirmAction(sel,sel.IsGeometryReference?DslLibraryAction.PlaceGeometry:DslLibraryAction.PlaceScatter);
        }

        private void OnPlaceScatterClick(object sender, RoutedEventArgs e)
        {
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && string.IsNullOrEmpty(sel.LoadError))
                ConfirmAction(sel, DslLibraryAction.PlaceScatter);
        }

        private void OnPlaceGroupedClick(object sender, RoutedEventArgs e)
        {
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && string.IsNullOrEmpty(sel.LoadError))
                ConfirmAction(sel, DslLibraryAction.PlaceGrouped);
        }

        private void ConfirmAction(DslLibraryEntry sel, DslLibraryAction action)
        {
            if (_isLoading || _closed || (sel.IsGeometryReference&&action!=DslLibraryAction.PlaceGeometry)) return;
            SelectedEntry = sel;
            ChosenAction = action;
            DialogResult = true;
        }

        private void OnPlaceGeometryClick(object sender, RoutedEventArgs e)
        {
            if (LstEntries?.SelectedItem is DslLibraryEntry sel && string.IsNullOrEmpty(sel.LoadError))
                ConfirmAction(sel, DslLibraryAction.PlaceGeometry);
        }

        private void OnDryRunClick(object sender, RoutedEventArgs e) => ShowGate(false);
        private void OnGeometryCheckClick(object sender, RoutedEventArgs e) => ShowGate(true);

        private void ShowGate(bool geometryOnly)
        {
            if (!(LstEntries?.SelectedItem is DslLibraryEntry sel) || !File.Exists(sel.FilePath)) return;
            try
            {
                string json = File.ReadAllText(sel.FilePath, Encoding.UTF8);
                ModelingExecutionPlan plan;
                DslValidationReport report = geometryOnly ? DslGeometryGate.DryRun(json, out plan) : DslEngineeringGate.DryRun(json, out plan);
                bool pass = geometryOnly ? report.CanExecuteGeometry : report.CanExecute;
                var sb = new StringBuilder();
                sb.AppendLine($"条目：{sel.Name}");
                sb.AppendLine($"可执行：{(pass ? "是" : "否")} | 策略：{report.PolicyMode} | 工程审查：{report.EngineeringReviewStatus}");
                sb.AppendLine($"统计：Pass={report.PassCount}, Warning={report.WarningCount}, Fail={report.FailCount}, 指令数={plan?.Operations.Count ?? 0}");
                foreach (var d in report.Diagnostics.Take(10))
                    sb.AppendLine($"- [{d.Severity}] {d.Code}: {d.Message}");
                MessageBox.Show(this, sb.ToString().TrimEnd(), "DSL 预检结果", MessageBoxButton.OK,
                    pass ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "DSL 预检失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void OnChooseUserFolderClick(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "选择 DSL 用户模型库目录（含分类子目录）";
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrWhiteSpace(_userLibraryRoot)) dlg.SelectedPath = _userLibraryRoot;
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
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

        private void OnOpenUserFolderClick(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            try
            {
                string dir = _userLibraryRoot;
                if (!Directory.Exists(dir))
                {
                    TxtStatus.Text = "当前用户库目录不存在或不可访问，请刷新或选择目录。";
                    return;
                }
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "打开用户目录失败：" + ex.Message;
            }
        }

        private async void OnRefreshClick(object sender, RoutedEventArgs e) => await ReloadEntriesAsync();

        private void OnCloseClick(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
