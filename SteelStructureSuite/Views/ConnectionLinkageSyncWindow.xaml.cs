using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>节点参数化联动监测与同件归并编号管理窗口</summary>
    public partial class ConnectionLinkageSyncWindow : Window
    {
        private readonly ConnectionLinkageManager _manager;
        private readonly IDictionary<string, MemberSnapshot> _currentMembers;

        public ConnectionLinkageSyncWindow(
            ConnectionLinkageManager manager,
            IDictionary<string, MemberSnapshot> currentMembers,
            int initialTabIndex = 0)
        {
            InitializeComponent();
            _manager = manager ?? new ConnectionLinkageManager();
            _currentMembers = currentMembers ?? new Dictionary<string, MemberSnapshot>();

            if (MainTabs != null && initialTabIndex >= 0 && initialTabIndex < MainTabs.Items.Count)
            {
                MainTabs.SelectedIndex = initialTabIndex;
            }

            RefreshView();
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void RefreshView()
        {
            var report = _manager.DetectChanges(_currentMembers);
            var records = _manager.Records.ToList();
            DgLinks.ItemsSource = records;
            TxtSyncSummary.Text =
                $"已跟踪节点：{report.TotalTracked} 个 ｜ 已同步：{report.SyncedCount} ｜ 待更新(Stale)：{report.StaleCount} ｜ 孤立(Orphaned)：{report.OrphanedCount}";
        }

        private void OnSyncAllClick(object sender, RoutedEventArgs e)
        {
            var sync = _manager.SynchronizeStaleConnections(_currentMembers);
            RefreshView();
            MessageBox.Show(this,
                $"已完成联动刷新 {sync.RefreshedIds.Count} 个节点。\n" + string.Join("\n", sync.ChangeLogs),
                "联动刷新完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OnRenumberClick(object sender, RoutedEventArgs e)
        {
            var pkgs = _manager.Records
                .Where(r => r.LatestPackage != null)
                .Select(r => r.LatestPackage)
                .ToList();

            var summary = UnifiedNumberingService.AssignConnectionAndPartNumbers(pkgs, "JD", "PL");
            DgMergedPlates.ItemsSource = summary.MergedParts;
            RefreshView();
            MessageBox.Show(this,
                $"统一顺号完成：{summary.TotalConnections} 个节点，{summary.TotalPlatePartInstances} 件钢板归并为 {summary.UniquePlatePartTypes} 种唯一件号（节省重复零件图 {summary.MergedDuplicateInstances} 份）。",
                "同件归并编号完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}
