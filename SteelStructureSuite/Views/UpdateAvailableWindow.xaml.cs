using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class UpdateAvailableWindow : Window
    {
        private readonly GitHubUpdateService.ReleaseUpdateInfo _info;

        public UpdateAvailableWindow(GitHubUpdateService.ReleaseUpdateInfo info)
        {
            InitializeComponent();
            _info = info ?? throw new ArgumentNullException(nameof(info));

            TxtHeadline.Text = string.IsNullOrWhiteSpace(_info.Title)
                ? "检测到 SteelStructureSuite 新版本"
                : _info.Title;
            TxtCurrentVersion.Text = "v" + (_info.CurrentVersion ?? string.Empty).TrimStart('v', 'V');
            TxtLatestVersion.Text = _info.LatestTag;

            string html = string.IsNullOrWhiteSpace(_info.ReleaseNotesHtml)
                ? GitHubUpdateService.BuildReleaseNotesDocumentHtml(null)
                : _info.ReleaseNotesHtml;
            try
            {
                WebNotes.NavigateToString(html);
            }
            catch
            {
                // 内嵌浏览器初始化异常时静默忽略，仍可通过「前往下载」查看说明
            }

            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void OnWebNotesNavigating(object sender, NavigatingCancelEventArgs e)
        {
            // NavigateToString 首次加载时 e.Uri 为 null，放行本地 HTML 渲染
            if (e.Uri == null) return;

            string scheme = e.Uri.Scheme ?? string.Empty;
            if (string.Equals(scheme, "http", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(scheme, "https", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(scheme, "mailto", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                try
                {
                    Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "无法打开链接：" + ex.Message, "打开链接失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                return;
            }

            // 仅允许页内锚点（about:blank#...），阻止其他非预期导航
            if (!string.Equals(scheme, "about", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
            }
        }

        private void OnOpenDownloadClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string url = string.IsNullOrWhiteSpace(_info.HtmlUrl)
                    ? GitHubUpdateService.ReleasesPageUrl
                    : _info.HtmlUrl;
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开浏览器：" + ex.Message, "打开下载页失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            Close();
        }

        private void OnSkipVersionClick(object sender, RoutedEventArgs e)
        {
            GitHubUpdateService.SkipVersion(_info.LatestTag);
            Close();
        }

        private void OnRemindLaterClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
