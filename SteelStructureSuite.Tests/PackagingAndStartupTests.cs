using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SteelStructureSuite.Services.Settings;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class PackagingAndStartupTests
    {
        private static string TryLocateRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "README.md")) &&
                    Directory.Exists(Path.Combine(dir, "SteelStructureSuite")) &&
                    Directory.Exists(Path.Combine(dir, "installer")))
                {
                    return dir;
                }
                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent == null ? null : parent.FullName;
            }
            return null;
        }

        private static HashSet<string> ExtractSourceCommandMethods(string repoRoot)
        {
            string commandsDir = Path.Combine(repoRoot, "SteelStructureSuite", "Commands");
            Assert.True(Directory.Exists(commandsDir), "Missing Commands directory: " + commandsDir);

            var constMap = new Dictionary<string, string>(StringComparer.Ordinal);
            var constSources = new List<string>(Directory.GetFiles(commandsDir, "*.cs", SearchOption.TopDirectoryOnly));
            string dslCtx = Path.Combine(repoRoot, "SteelStructureSuite", "Services", "Dsl", "DslExecutionContext.cs");
            if (File.Exists(dslCtx)) constSources.Add(dslCtx);

            var classRe = new Regex(@"\bclass\s+(\w+)", RegexOptions.Compiled);
            var constRe = new Regex(@"\bconst\s+string\s+(\w+)\s*=\s*""([^""]+)""\s*;", RegexOptions.Compiled);

            foreach (string src in constSources)
            {
                string curClass = null;
                foreach (string line in File.ReadAllLines(src, Encoding.UTF8))
                {
                    Match cm = classRe.Match(line);
                    if (cm.Success) curClass = cm.Groups[1].Value;
                    Match m = constRe.Match(line);
                    if (m.Success)
                    {
                        string k = m.Groups[1].Value;
                        string v = m.Groups[2].Value;
                        constMap[k] = v;
                        if (!string.IsNullOrEmpty(curClass))
                            constMap[curClass + "." + k] = v;
                    }
                }
            }

            var attrRe = new Regex(@"\[CommandMethod\(\s*(?:""([A-Z0-9_]+)""|([A-Za-z_][A-Za-z0-9_.]*))", RegexOptions.Compiled);
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(commandsDir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                foreach (Match m in attrRe.Matches(text))
                {
                    if (m.Groups[1].Success)
                    {
                        names.Add(m.Groups[1].Value);
                    }
                    else if (m.Groups[2].Success)
                    {
                        string ident = m.Groups[2].Value;
                        Assert.True(constMap.ContainsKey(ident),
                            $"Unresolved CommandMethod constant '{ident}' in {Path.GetFileName(file)}");
                        names.Add(constMap[ident]);
                    }
                }
            }

            return names;
        }

        private static List<string> ExtractIssCommands(string issText)
        {
            Match block = Regex.Match(issText, @"\{ BEGIN_ZW_COMMANDS \}([\s\S]*?)\{ END_ZW_COMMANDS \}");
            if (!block.Success)
                block = Regex.Match(issText, @"ZwCommandList\s*:=([\s\S]*?);");
            Assert.True(block.Success, "Failed to locate ZwCommandList block in SteelStructureSuite-Zwcad.iss");

            var list = new List<string>();
            foreach (Match m in Regex.Matches(block.Groups[1].Value, @"'([^']*)'"))
            {
                string[] tokens = m.Groups[1].Value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                list.AddRange(tokens);
            }
            return list;
        }

        // ==================== DEF-08: ZWCAD 命令清单同步与 LOADCTRLS ====================

        [Fact]
        public void ZwcadInstaller_CommandList_MatchesAllSourceCommandMethodsExactly()
        {
            string root = TryLocateRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Failed to locate repository root.");

            string issPath = Path.Combine(root, "installer", "SteelStructureSuite-Zwcad.iss");
            Assert.True(File.Exists(issPath), "Missing installer script: " + issPath);

            // Inno Setup 中文脚本需保留 UTF-8 BOM
            byte[] rawBytes = File.ReadAllBytes(issPath);
            Assert.True(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF,
                "SteelStructureSuite-Zwcad.iss must retain UTF-8 BOM for Inno Setup Chinese strings.");

            string issText = File.ReadAllText(issPath, Encoding.UTF8);
            HashSet<string> sourceCommands = ExtractSourceCommandMethods(root);
            List<string> issCommandsList = ExtractIssCommands(issText);
            var issCommands = new HashSet<string>(issCommandsList, StringComparer.Ordinal);

            // 无重复项
            Assert.Equal(issCommands.Count, issCommandsList.Count);
            // 源码命令数大于 300 且包含 DSL 常量命令
            Assert.True(sourceCommands.Count >= 320, $"Expected >= 320 commands, got {sourceCommands.Count}");
            Assert.Contains("SS_DSL_APPLY", sourceCommands);
            Assert.Contains("SS_DSL_DRYRUN", sourceCommands);
            Assert.Contains("SS_DSL_EXPORT_CAP", sourceCommands);
            Assert.Contains("SS_DSL_EXPORT_SELECTION", sourceCommands);

            // 已剔除失效命令
            Assert.DoesNotContain("SS_APPLYTEMPLATE", issCommands);
            Assert.DoesNotContain("SS_RIBBONMODE", issCommands);

            // 双向完全一致
            List<string> missingInIss = sourceCommands.Where(c => !issCommands.Contains(c)).OrderBy(c => c).ToList();
            List<string> extraInIss = issCommands.Where(c => !sourceCommands.Contains(c)).OrderBy(c => c).ToList();

            Assert.True(missingInIss.Count == 0,
                $"Missing {missingInIss.Count} commands in SteelStructureSuite-Zwcad.iss: {string.Join(", ", missingInIss.Take(10))}");
            Assert.True(extraInIss.Count == 0,
                $"Extra {extraInIss.Count} stale commands in SteelStructureSuite-Zwcad.iss: {string.Join(", ", extraInIss)}");
        }

        [Fact]
        public void ZwcadPackagingScripts_ContainSyncChecks_AndValidLoadCtrls()
        {
            string root = TryLocateRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Failed to locate repository root.");

            string issText = File.ReadAllText(Path.Combine(root, "installer", "SteelStructureSuite-Zwcad.iss"), Encoding.UTF8);
            string psText = File.ReadAllText(Path.Combine(root, "tools", "Publish-Zwcad.ps1"), Encoding.UTF8);

            // LOADCTRLS = 14 (0x0E = 2 启动时加载 + 4 调用命令时加载 + 8 按需请求加载)
            Assert.Contains("RegWriteDWordValue(HKLM, AppPath, 'LOADCTRLS', 14);", issText);
            Assert.Contains("RegWriteDWordValue(HKCU, AppPath, 'LOADCTRLS', 14);", issText);
            Assert.DoesNotContain("'LOADCTRLS', 13", issText);

            Assert.Contains("SetValue('LOADCTRLS', 14,", psText);
            Assert.DoesNotContain("SetValue('LOADCTRLS', 13,", psText);

            // Publish-Zwcad.ps1 包含同步与一致性校验逻辑
            Assert.Contains("[switch]$SyncCommands", psText);
            Assert.Contains("function Sync-IssCommands", psText);
            Assert.Contains("function Assert-IssCommandsInSync", psText);
        }

        // ==================== DEF-09: alipay_qr.png 打包与路径解析 ====================

        [Fact]
        public void ZwcadPackagingScripts_PackageAlipayQrImage()
        {
            string root = TryLocateRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Failed to locate repository root.");

            string qrFile = Path.Combine(root, "SteelStructureSuite", "Resources", "alipay_qr.png");
            Assert.True(File.Exists(qrFile), "Missing source alipay_qr.png");

            string issText = File.ReadAllText(Path.Combine(root, "installer", "SteelStructureSuite-Zwcad.iss"), Encoding.UTF8);
            Assert.Contains(@"SteelStructureSuite\Resources\alipay_qr.png", issText);
            Assert.Contains(@"{code:ZwCADDir}\SteelStructureSuite\Resources", issText);

            string psText = File.ReadAllText(Path.Combine(root, "tools", "Publish-Zwcad.ps1"), Encoding.UTF8);
            Assert.Contains(@"SteelStructureSuite\Resources\alipay_qr.png", psText);
            Assert.Contains("'Data', 'Help', 'Resources'", psText);
        }

        [Fact]
        public void ResolveQrImagePath_CoversZwcadAndAutoCadLayouts()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "sss-qr-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                // 1. ZWCAD 安装布局：<ZWCAD Dir>/SteelStructureSuite/Resources/alipay_qr.png
                string zwcadDir = Path.Combine(tempRoot, "zwcad");
                string zwcadQr = Path.Combine(zwcadDir, "SteelStructureSuite", "Resources", "alipay_qr.png");
                Directory.CreateDirectory(Path.GetDirectoryName(zwcadQr));
                File.WriteAllBytes(zwcadQr, new byte[] { 0x89, 0x50, 0x4E, 0x47 });

                Assert.Equal(zwcadQr, StartupNotice.ResolveQrImagePath(null, zwcadDir));

                // 2. AutoCAD / 开发输出布局：<Dir>/Resources/alipay_qr.png 优先于 ZWCAD 子目录
                string acadDir = Path.Combine(tempRoot, "acad");
                string acadQr = Path.Combine(acadDir, "Resources", "alipay_qr.png");
                Directory.CreateDirectory(Path.GetDirectoryName(acadQr));
                File.WriteAllBytes(acadQr, new byte[] { 0x89, 0x50, 0x4E, 0x47 });

                Assert.Equal(acadQr, StartupNotice.ResolveQrImagePath(null, acadDir));

                // 3. 显式 QrPath 优先
                string explicitQr = Path.Combine(tempRoot, "custom.png");
                File.WriteAllBytes(explicitQr, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
                Assert.Equal(explicitQr, StartupNotice.ResolveQrImagePath(explicitQr, zwcadDir));

                // 4. 显式 QrPath 不存在时回退到目录候选
                Assert.Equal(zwcadQr, StartupNotice.ResolveQrImagePath(Path.Combine(tempRoot, "missing.png"), zwcadDir));

                // 5. 均不存在时返回空字符串
                string emptyDir = Path.Combine(tempRoot, "empty");
                Directory.CreateDirectory(emptyDir);
                Assert.Equal("", StartupNotice.ResolveQrImagePath(null, emptyDir));
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        // ==================== DEF-12: StartupNotice 纯逻辑与线程安全状态读写 ====================

        [Theory]
        [InlineData("2.5.1", "2.5.0", true)]
        [InlineData("v2.6.0", "2.5.0", true)]
        [InlineData("3.0.0", "2.9.9", true)]
        [InlineData("2.5.0", "2.5.0-beta.1", true)]
        [InlineData("2.5.0-beta.2", "2.5.0-beta.1", true)]
        [InlineData("2.5.0", "2.5.0", false)]
        [InlineData("2.4.9", "2.5.0", false)]
        [InlineData("2.5.0-beta.1", "2.5.0", false)]
        [InlineData("", "2.5.0", false)]
        [InlineData("invalid", "2.5.0", false)]
        public void StartupNotice_IsNewerVersion_HandlesSemVerCases(string remote, string local, bool expected)
        {
            Assert.Equal(expected, StartupNotice.IsNewerVersion(remote, local));
        }

        [Fact]
        public void StartupNotice_CleanReleaseNotes_StripsMarkupAndBilingualHeaders()
        {
            string raw = @"
## 简体中文
简体中文 / English
- **新增** ZWCAD 安装包 [自动同步脚本](https://example.com)
1. 修复 `AboutWindow` 版本号显示问题
| 列1 | 列2 | 列3 |
| --- | --- | --- |
| A | B | C |
<p>优化 <b>StartupNotice</b> 状态读写锁</p>
- **新增** ZWCAD 安装包 [自动同步脚本](https://example.com)
English
---
```csharp
code();
```
";
            List<string> notes = StartupNotice.CleanReleaseNotes(raw);
            Assert.Contains("新增 ZWCAD 安装包 自动同步脚本", notes);
            Assert.Contains("修复 AboutWindow 版本号显示问题", notes);
            Assert.Contains("优化 StartupNotice 状态读写锁", notes);
            // 去重后上述三条各只出现一次
            Assert.Equal(1, notes.Count(n => n == "新增 ZWCAD 安装包 自动同步脚本"));
            // 过滤掉中英文标题与表格
            Assert.DoesNotContain(notes, n => n.Equals("简体中文", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(notes, n => n.Equals("English", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(notes, n => n.Contains("|"));
        }

        [Fact]
        public void StartupNotice_ShouldShowSponsor_EnforcesSevenDayThrottle()
        {
            long baseNow = 1_700_000_000L;
            var empty = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Assert.True(StartupNotice.ShouldShowSponsor(empty, baseNow));

            // 6 天前：节流中
            var recent = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [StartupNotice.LastSponsorShownKey] = (baseNow - 6L * 86400L).ToString()
            };
            Assert.False(StartupNotice.ShouldShowSponsor(recent, baseNow));

            // 满 7 天：可再次展示
            var due = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [StartupNotice.LastSponsorShownKey] = (baseNow - 7L * 86400L).ToString()
            };
            Assert.True(StartupNotice.ShouldShowSponsor(due, baseNow));

            // 永久关闭：即使满 7 天也不展示
            due[StartupNotice.SponsorDontShowKey] = "true";
            Assert.False(StartupNotice.ShouldShowSponsor(due, baseNow));

            // 时钟回拨（now < last）：允许展示
            var futureLast = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [StartupNotice.LastSponsorShownKey] = (baseNow + 3600L).ToString()
            };
            Assert.True(StartupNotice.ShouldShowSponsor(futureLast, baseNow));
        }

        [Fact]
        public async Task StartupNotice_StatePersistence_PreventsLostUpdatesUnderSyncRoot()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "sss-notice-state-" + Guid.NewGuid().ToString("N"));
            try
            {
                StartupNotice.StateFolderOverride = tempDir;

                long now = 1_750_000_000L;
                Assert.True(StartupNotice.ShouldFetchOnStartup(now));

                // 模拟：后台网络请求进行期间，用户在 UI 线程关闭了更新检查与赞助提示
                StartupNotice.UpdateCheckEnabled = false;
                StartupNotice.SponsorDontShow = true;
                StartupNotice.SkipVersion("2.6.0");

                // 后台网络请求返回，调用 EvaluateStartupAfterFetch 合并状态
                var fetched = new NoticeUpdateInfo { Version = "2.6.0", Title = "v2.6.0" };
                StartupNotice.EvaluateStartupAfterFetch(true, true, fetched, now + 5, out NoticeUpdateInfo showUpdate, out bool showSponsor);

                // UI 线程的修改不能被覆盖，且本次不应弹窗
                Assert.Null(showUpdate);
                Assert.False(showSponsor);
                Assert.False(StartupNotice.UpdateCheckEnabled);
                Assert.True(StartupNotice.SponsorDontShow);
                Assert.Equal(now + 5, StartupNotice.GetLastCheckUtc());

                // 并发压力测试：多线程同时读写状态文件不抛异常、不损坏 JSON
                var tasks = new List<Task>();
                for (int i = 0; i < 8; i++)
                {
                    int idx = i;
                    tasks.Add(Task.Run(() =>
                    {
                        for (int step = 0; step < 25; step++)
                        {
                            StartupNotice.RecordCheckResult(true, now + idx * 100 + step);
                            StartupNotice.SkipVersion("2.6." + (step % 3));
                            _ = StartupNotice.GetLastCheckUtc();
                            _ = StartupNotice.UpdateCheckEnabled;
                            _ = StartupNotice.SponsorDontShow;
                        }
                    }, TestContext.Current.CancellationToken));
                }
                await Task.WhenAll(tasks);

                Assert.True(File.Exists(StartupNotice.GetStateFilePath()));
                Assert.True(StartupNotice.GetLastCheckUtc() >= now);
            }
            finally
            {
                StartupNotice.StateFolderOverride = null;
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void AboutWindow_SourceInvariants_GuardClosedThrottleAndVersion()
        {
            string root = TryLocateRepoRoot();
            Assert.False(string.IsNullOrEmpty(root), "Failed to locate repository root.");

            string aboutPath = Path.Combine(root, "SteelStructureSuite", "Views", "AboutWindow.xaml.cs");
            string aboutText = File.ReadAllText(aboutPath, Encoding.UTF8);

            // 1. 标记窗口关闭并在异步回调与 Idle 回调中守卫
            Assert.Contains("_isClosed", aboutText);
            Assert.Contains("Closed +=", aboutText);
            Assert.Contains("if (_isClosed) return;", aboutText);

            // 2. 手动检查发现新版本时不绕过 7 天赞助提示节流（只展示更新区）
            Assert.Contains("StartupNotice.BuildNoticeWindow(info, false, zh)", aboutText);
            Assert.DoesNotContain("StartupNotice.BuildNoticeWindow(info, !StartupNotice.SponsorDontShow", aboutText);

            // 3. 版本号复用 GitHubUpdateService.GetCurrentVersionString()
            Assert.Contains("GitHubUpdateService.GetCurrentVersionString()", aboutText);
            Assert.DoesNotContain("AssemblyInformationalVersionAttribute", aboutText);

            // 4. 二维码查找复用 StartupNotice.ResolveQrImagePath
            Assert.Contains("StartupNotice.ResolveQrImagePath", aboutText);
        }
    }
}
