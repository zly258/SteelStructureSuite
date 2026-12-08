using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class MenuStandardsAndLinkageTests
    {
        [Fact]
        public void RibbonMenuArchitecture_ZeroDuplicates_100PercentCoverage_AllWithStandards()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"菜单审计未通过: Duplicate=[{string.Join(",", audit.DuplicateCommands)}], " +
                $"UncoveredStruct=[{string.Join(",", audit.UncoveredStructureTypes)}], " +
                $"UncoveredConn=[{string.Join(",", audit.UncoveredConnectionTypes)}], " +
                $"MissingCitations=[{string.Join(",", audit.MissingStandardCitations)}]");

            Assert.Equal(6, audit.TotalPanels);
            Assert.Empty(audit.DuplicateCommands);
            Assert.Empty(audit.UncoveredStructureTypes);
            Assert.Empty(audit.UncoveredConnectionTypes);
            Assert.Empty(audit.MissingStandardCitations);
            Assert.Equal(79, ComponentStandardRegistry.StructureEntries.Count);
            Assert.Equal(12, ComponentStandardRegistry.ConnectionEntries.Count);

            // 验证用户指出的冗余已彻底消除：SS_LINEAR_CHAIN 与 SS_LINE2STEEL 归入「型钢绘制」，SS_PIPESHOE 归入「管道支吊架」
            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var memberPanel = panels.First(p => p.Title == "参数化构件");
            Assert.True(memberPanel.CompactDropdowns, "参数化构件面板应启用紧凑多列下拉，避免功能区横向溢出。");
            Assert.Equal("SS_PARAM_CATALOG", memberPanel.UnifiedCatalogCommand);
            Assert.True(panels.First(p => p.Title == "节点深化").CompactDropdowns,
                "节点深化面板应启用紧凑多列下拉，避免功能区横向溢出。");
            var drawGroup = memberPanel.Groups.First(g => g.Title == "型钢绘制");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_LINEAR_CHAIN");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_LINE2STEEL");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_MEMBER");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_PLATE");

            var pipeGroup = memberPanel.Groups.First(g => g.Title == "管道支吊架");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PIPESHOE");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PS_SPRING");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PS_PTFE");

            // 帮助手册与规范速查已合并为单一入口：功能区只保留 SS_HELP，不再单独出现 SS_STANDARDS
            var helpPanel = panels.First(p => p.Title == "帮助与规范");
            var helpCommands = helpPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Contains("SS_HELP", helpCommands);
            Assert.DoesNotContain("SS_STANDARDS", helpCommands);

            // 验证所有条目的 FullTooltip 均含规范依据
            Assert.All(ComponentStandardRegistry.AllEntries, e =>
            {
                Assert.Contains("【规范依据】", e.FullTooltip);
            });
        }

        [Fact]
        public void UnifiedNumbering_MergesIdenticalSteelPlatesAcrossConnections()
        {
            var cases = ConnectionDetailingTests.BuildStandardSixNodeCases();
            var ep1 = ConnectionDetailingPipeline.Execute(cases[0]);
            var ep2 = ConnectionDetailingPipeline.Execute(cases[0]); // 与 ep1 完全相同的端板节点
            var sp1 = ConnectionDetailingPipeline.Execute(cases[2]); // 主次梁剪力板节点

            var summary = UnifiedNumberingService.AssignConnectionAndPartNumbers(
                new List<ConnectionDetailingPackage> { ep1, ep2, sp1 }, "JD", "PL");

            Assert.Equal(3, summary.TotalConnections);
            Assert.True(summary.MergedDuplicateInstances > 0, "相同几何的钢板零件应自动归并复用件号");
            Assert.True(summary.UniquePlatePartTypes < summary.TotalPlatePartInstances);
            Assert.Contains(summary.MergedParts, m => m.UsedByConnectionIds.Count >= 2);
        }

        [Fact]
        public void ConnectionLinkageManager_DetectsStaleAndOrphaned_AndRefreshesAutomatically()
        {
            var mgr = new ConnectionLinkageManager();
            var input = ConnectionDetailingTests.BuildStandardSixNodeCases()[0]; // 梁柱端板刚接
            var pkg = ConnectionDetailingPipeline.Execute(input);

            var mainSnap = new MemberSnapshot
            {
                Handle = "H_COL_101",
                SectionName = input.MainSection.Name,
                H = input.MainSection.H,
                B = input.MainSection.B,
                Tw = input.MainSection.Tw,
                Tf = input.MainSection.Tf,
                SteelGrade = input.MainSteelGrade,
                ElevationMm = 0
            };
            var secSnap = new MemberSnapshot
            {
                Handle = "H_BEAM_201",
                SectionName = input.SecondarySection.Name,
                H = input.SecondarySection.H,
                B = input.SecondarySection.B,
                Tw = input.SecondarySection.Tw,
                Tf = input.SecondarySection.Tf,
                SteelGrade = input.SecondarySteelGrade,
                ElevationMm = 4500
            };

            mgr.RegisterConnection(input, mainSnap, secSnap, pkg);

            // 1. 初始未变更时应全部 Synced
            var initialMap = new Dictionary<string, MemberSnapshot>
            {
                [mainSnap.Handle] = mainSnap.Clone(),
                [secSnap.Handle] = secSnap.Clone()
            };
            var detect0 = mgr.DetectChanges(initialMap);
            Assert.Equal(1, detect0.SyncedCount);
            Assert.Equal(0, detect0.StaleCount);

            // 2. 修改次梁截面高度与钢号 -> 必须识别为 Stale
            var updatedSec = secSnap.Clone();
            updatedSec.SectionName = "HN450x200x9x14";
            updatedSec.H = 450;
            updatedSec.Tw = 9;
            updatedSec.Tf = 14;
            updatedSec.SteelGrade = SteelGrade.Q235;
            var changedMap = new Dictionary<string, MemberSnapshot>
            {
                [mainSnap.Handle] = mainSnap.Clone(),
                [updatedSec.Handle] = updatedSec
            };

            var detect1 = mgr.DetectChanges(changedMap);
            Assert.Equal(1, detect1.StaleCount);
            Assert.Equal(0, detect1.SyncedCount);

            // 3. 一键联动刷新 -> 自动重算并恢复 Synced
            var syncReport = mgr.SynchronizeStaleConnections(changedMap);
            Assert.Single(syncReport.RefreshedIds);
            Assert.Equal(1, syncReport.SyncedCount);
            Assert.Equal(0, syncReport.StaleCount);
            Assert.NotEmpty(syncReport.ChangeLogs);

            // 4. 删除主柱句柄 -> 必须识别为 Orphaned
            var orphanMap = new Dictionary<string, MemberSnapshot>
            {
                [updatedSec.Handle] = updatedSec
            };
            var detect2 = mgr.DetectChanges(orphanMap);
            Assert.Equal(1, detect2.OrphanedCount);
        }

        [Fact]
        public void StandardsReferenceHandbook_GeneratesHtmlWithToc()
        {
            string html = ComponentStandardRegistry.GenerateStandardsReferenceHtml();

            Assert.Contains("<html", html, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("目录", html);
            Assert.Contains("GB 50017-2017", html);
            Assert.Contains("HG/T 21629", html);
            Assert.Contains("16G519", html);
            Assert.Contains("JGJ 7-2010", html);
            Assert.Contains("GB 50051-2021", html);
        }
    }
}
