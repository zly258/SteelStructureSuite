using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Reflection;
using SteelStructureSuite.Services.Settings;
using AcadApp = ZwSoft.ZwCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Views
{
    /// <summary>通用关于窗口：版本/链接/下载渠道/启动提示开关/赞助信息（柔和原生风格）。</summary>
    public partial class AboutWindow : Window
    {
        private static readonly SolidColorBrush LinkBrush =
            new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));

        public AboutWindow()
        {
            InitializeComponent();
            KeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape) Close();
            };
            ApplyContent();

            try { UserSettings.AlignWindowToAutoCadScreen(this); } catch { }
        }

        private static bool Zh { get { return true; } }

        private void ApplyContent()
        {
            bool zh = Zh;
            string version = typeof(AboutWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(AboutWindow).Assembly.GetName().Version?.ToString() ?? "2.5.0";
            Title = "关于 参数化钢结构套件";
            AppNameText.Text = "SteelStructureSuite";
            VersionText.Text = "v" + version;
            SubtitleText.Text = zh ? "参数化钢结构套件 · ZWCAD 2026 / AutoCAD (x64)" : "SteelStructureSuite";
            DescriptionText.Text = zh
                ? "面向 AutoCAD / ZWCAD (x64) 的参数化钢结构三维建模、材料统计与施工详图套件。"
                : "Parametric steel structure modeling, material takeoff and detailing suite for AutoCAD / ZWCAD.";

            LblHome.Text = zh ? "项目主页" : "Homepage";
            LblGitee.Text = zh ? "Gitee 镜像" : "Gitee mirror";
            LblLicense.Text = zh ? "开源协议" : "License";
            LblFeedback.Text = zh ? "问题反馈" : "Feedback";
            LblDownloads.Text = zh ? "下载渠道" : "Downloads";

            string github = "https://github.com/zly258/SteelStructureSuite";
            string gitee = "https://gitee.com/zhangly1403/SteelStructureSuite";
            string email = "zhangly1403@qq.com";
            SetLinks(ValHome, (github.Replace("https://", ""), github));
            SetLinks(ValGitee, (gitee.Replace("https://", ""), gitee));
            SetLinks(ValLicense, ("GPL-3.0 License", "https://www.gnu.org/licenses/gpl-3.0.html"));
            SetLinks(ValFeedback, (email, "mailto:" + email));
            SetLinks(ValDownloads,
                ("GitHub Releases", github + "/releases"),
                (" ｜ ", null),
                (zh ? "百度网盘（提取码 dnwm）" : "Baidu Netdisk (code: dnwm)",
                 StartupNotice.Config.BaiduUrl));

            PrefHeadText.Text = zh ? "启动提示与更新" : "Startup notices & updates";
            ChkUpdate.Content = zh ? "启动时检查更新（发现新版本时提示）" : "Check for updates on startup";
            ChkSponsor.Content = zh ? "显示赞助提示（每 7 天最多一次）" : "Show sponsor prompt (at most once a week)";
            CheckNowButton.Content = zh ? "立即检查更新" : "Check now";
            PrefHintText.Text = zh
                ? "关闭自动提示后，可随时在此重新开启或手动检查更新。启动窗口的「不再显示」仅关闭赞助提示，更新仍会提示。"
                : "Turn prompts back on or check manually here anytime. The startup checkbox only hides sponsor prompts; update notices still appear.";

            ChkUpdate.IsChecked = StartupNotice.UpdateCheckEnabled;
            ChkSponsor.IsChecked = !StartupNotice.SponsorDontShow;
            ChkUpdate.Checked += delegate { StartupNotice.UpdateCheckEnabled = true; };
            ChkUpdate.Unchecked += delegate { StartupNotice.UpdateCheckEnabled = false; };
            ChkSponsor.Checked += delegate { StartupNotice.SponsorDontShow = false; };
            ChkSponsor.Unchecked += delegate { StartupNotice.SponsorDontShow = true; };

            UpdateCheckStatus();

            SponsorHeadText.Text = zh ? "赞助支持" : "Sponsor";
            SponsorBodyText.Text = zh
                ? "如果这个工具有用，欢迎赞助支持作者持续维护。完全自愿，不影响任何功能。"
                : "If this tool is useful, consider sponsoring the author. Completely voluntary.";
            AlipayCaptionText.Text = zh ? "支付宝扫码赞助" : "Scan with Alipay to sponsor";
            SponsorButton.Content = zh ? "♥  爱发电赞助" : "♥  Sponsor via Afdian";
            SetLinks(CreatorText, (zh ? "爱发电创作者主页" : "Afdian creator page", StartupNotice.Config.CreatorUrl));
            CopyrightText.Text = "© 2026 zly258 (zhangly1403) · " + email;
            CloseButton.Content = zh ? "关闭" : "Close";

            LoadQrImage();
        }

        private void UpdateCheckStatus(string custom = null)
        {
            if (custom != null)
            {
                CheckStatusText.Text = custom;
                return;
            }
            long last = StartupNotice.GetLastCheckUtc();
            bool zh = Zh;
            if (last <= 0)
                CheckStatusText.Text = zh ? "尚未检查" : "Never checked";
            else
                CheckStatusText.Text = (zh ? "上次检查：" : "Last check: ")
                    + DateTimeOffset.FromUnixTimeSeconds(last).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }

        private void CheckNow_Click(object sender, RoutedEventArgs e)
        {
            bool zh = Zh;
            CheckNowButton.IsEnabled = false;
            UpdateCheckStatus(zh ? "正在检查更新…" : "Checking for updates…");
            StartupNotice.CheckNowAsync(delegate(bool ok, NoticeUpdateInfo info)
            {
                bool invoke = false;
                try
                {
                    invoke = true;
                }
                catch { }
                if (!invoke) return;

                EventHandler onIdle = null;
                onIdle = delegate(object s, EventArgs args)
                {
                    try { AcadApp.Idle -= onIdle; } catch { }
                    try
                    {
                        CheckNowButton.IsEnabled = true;
                        if (info != null)
                        {
                            UpdateCheckStatus(zh ? "发现新版本 v" + info.Version : "New version v" + info.Version + " found");
                            Window win = StartupNotice.BuildNoticeWindow(info, !StartupNotice.SponsorDontShow, zh);
                            UserSettings.AlignWindowToAutoCadScreen(win);
                            UserSettings.ShowModelessWindowOnAutoCad(win);
                        }
                        else if (ok)
                        {
                            UpdateCheckStatus(zh ? "当前已是最新版本 v" + GitHubUpdateService.GetCurrentVersionString()
                                                 : "You are up to date (v" + GitHubUpdateService.GetCurrentVersionString() + ")");
                        }
                        else
                        {
                            UpdateCheckStatus(zh ? "检查失败（网络不可用或请求受限）" : "Check failed (offline or rate-limited)");
                        }
                    }
                    catch { }
                };
                try { AcadApp.Idle += onIdle; } catch { }
            });
        }

        private void LoadQrImage()
        {
            try
            {
                string baseDir = Path.GetDirectoryName(typeof(AboutWindow).Assembly.Location)
                                 ?? AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates =
                {
                    Path.Combine(baseDir, "Resources", "alipay_qr.png"),
                    Path.Combine(baseDir, "alipay_qr.png"),
                };
                foreach (string path in candidates)
                {
                    if (!File.Exists(path)) continue;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    QrImage.Source = bmp;
                    return;
                }
            }
            catch { }
        }

        private static void SetLinks(System.Windows.Controls.TextBlock target,
            params (string text, string url)[] parts)
        {
            target.Inlines.Clear();
            foreach (var (text, url) in parts)
            {
                if (url == null)
                {
                    target.Inlines.Add(new Run(text));
                    continue;
                }
                var link = new Hyperlink(new Run(text))
                {
                    NavigateUri = new Uri(url),
                    Foreground = LinkBrush,
                    TextDecorations = null,
                    Cursor = System.Windows.Input.Cursors.Hand,
                };
                link.RequestNavigate += OnLinkNavigate;
                target.Inlines.Add(link);
            }
        }

        private static void OnLinkNavigate(object sender, RequestNavigateEventArgs e)
        {
            OpenUrl(e.Uri.AbsoluteUri);
            e.Handled = true;
        }

        private static void OpenUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        private void Sponsor_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl(StartupNotice.Config.SponsorUrl);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
