using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;
using SteelStructureSuite.Domain.Standards;

namespace SteelStructureSuite.Ribbon
{
    /// <summary>
    /// 功能区构建器：直接由 <see cref="ComponentStandardRegistry.BuildOptimizedMenuPanels"/>
    /// 动态驱动生成 6 大零冗余面板（模型管理、参数化构件、节点深化、建模辅助、算量出图报告、帮助与规范），
    /// 并在每个按钮与下拉菜单项的 Tooltip 中展示完整的工程说明、权威规范依据与命令名。
    /// </summary>
    public static class SteelRibbonBuilder
    {
        private const string TabId = "STEEL_STRUCTURE_SUITE_TAB";

        /// <summary>功能区显示模式（已统一为 6 面板紧凑分类菜单）。</summary>
        public enum RibbonDisplayMode
        {
            Compact = 1
        }

        /// <summary>当前显示模式（统一使用紧凑分类菜单）。</summary>
        public static RibbonDisplayMode DisplayMode
        {
            get => RibbonDisplayMode.Compact;
            set { }
        }

        /// <summary>检查当前功能区中是否已存在本插件选项卡。</summary>
        public static bool HasRibbonTab()
        {
            RibbonControl ribbon = ComponentManager.Ribbon;
            return ribbon != null && ribbon.FindTab(TabId) != null;
        }

        /// <summary>重建并显示功能区。</summary>
        public static void ToggleDisplayMode()
        {
            BuildOrShowRibbon(activateTab: true);
        }

        /// <summary>
        /// 基于 <see cref="ComponentStandardRegistry"/> 动态构建并显示 AutoCAD 顶部功能区选项卡。
        /// </summary>
        public static void BuildOrShowRibbon(bool activateTab = true)
        {
            RibbonControl ribbon = ComponentManager.Ribbon;
            if (ribbon == null) return;

            RibbonTab existingTab = ribbon.FindTab(TabId);
            if (existingTab != null)
                ribbon.Tabs.Remove(existingTab);

            RibbonTab tab = new RibbonTab
            {
                Title = "参数化钢结构",
                Id = TabId,
                IsVisible = true
            };

            List<RibbonMenuPanelSpec> panelSpecs = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            foreach (RibbonMenuPanelSpec panelSpec in panelSpecs)
            {
                RibbonPanelSource panelSource = CreatePanel(tab, panelSpec.Title);

                // 紧凑快捷入口面板：优先按 RibbonLargeCommands + RibbonSmallCommands 渲染（大按钮 + 小按钮列）；
                // 若同时启用 CompactDropdowns，则在右侧继续渲染紧凑下拉菜单列（如 8 大行业分类下拉），实现一步直达。
                if ((panelSpec.RibbonLargeCommands != null && panelSpec.RibbonLargeCommands.Count > 0) ||
                    (panelSpec.RibbonSmallCommands != null && panelSpec.RibbonSmallCommands.Count > 0))
                {
                    PopulateCompactShortcutPanel(panelSource, panelSpec);
                    if (panelSpec.CompactDropdowns && panelSpec.Groups != null)
                    {
                        List<RibbonMenuGroupSpec> dropdownGroups = panelSpec.Groups
                            .Where(g => g != null
                                        && g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu
                                        && g.Items != null
                                        && g.Items.Count > 0)
                            .ToList();
                        AddCompactDropdownColumns(panelSource, dropdownGroups);
                    }
                    continue;
                }

                // 统一入口面板：只渲染一个“构件库/目录”按钮，具体分类在窗口左侧列表中完成。
                if (!string.IsNullOrWhiteSpace(panelSpec.UnifiedCatalogCommand))
                {
                    RibbonButton catalogButton = CreateCatalogButton(panelSpec.UnifiedCatalogCommand);
                    if (catalogButton != null)
                    {
                        panelSource.Items.Add(catalogButton);
                    }
                    continue;
                }

                PopulatePanel(panelSource, panelSpec);
            }

            ribbon.Tabs.Add(tab);
            if (activateTab)
            {
                tab.IsActive = true;
            }
        }

        private static void PopulateCompactShortcutPanel(RibbonPanelSource panelSource, RibbonMenuPanelSpec panelSpec)
        {
            if (panelSpec.RibbonLargeCommands != null)
            {
                foreach (string cmd in panelSpec.RibbonLargeCommands)
                {
                    StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand(cmd);
                    if (entry != null)
                    {
                        panelSource.Items.Add(CreateLargeButton(entry));
                    }
                }
            }

            if (panelSpec.RibbonSmallCommands != null && panelSpec.RibbonSmallCommands.Count > 0)
            {
                List<StandardCatalogEntry> smallEntries = panelSpec.RibbonSmallCommands
                    .Select(ComponentStandardRegistry.GetByCommand)
                    .Where(e => e != null)
                    .ToList();
                AddSmallButtonColumns(panelSource, smallEntries, maxRows: 3);
            }
        }

        /// <summary>按分组呈现方式将规范模型渲染为对应 Ribbon 控件。</summary>
        private static void PopulatePanel(RibbonPanelSource panelSource, RibbonMenuPanelSpec panelSpec)
        {
            if (panelSource == null || panelSpec?.Groups == null) return;

            // 紧凑面板：把多个下拉菜单压成多列小号下拉按钮（每列最多 3 行），避免功能区横向溢出。
            if (panelSpec.CompactDropdowns)
            {
                List<RibbonMenuGroupSpec> dropdownGroups = panelSpec.Groups
                    .Where(g => g != null
                                && g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu
                                && g.Items != null
                                && g.Items.Count > 0)
                    .ToList();
                AddCompactDropdownColumns(panelSource, dropdownGroups);
            }

            foreach (RibbonMenuGroupSpec group in panelSpec.Groups)
            {
                if (group?.Items == null || group.Items.Count == 0) continue;
                if (panelSpec.CompactDropdowns && group.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu)
                    continue;

                switch (group.DisplayStyle)
                {
                    case RibbonGroupDisplayStyle.DropdownMenu:
                        panelSource.Items.Add(CreateDropdownMenu(group, compact: false));
                        break;

                    case RibbonGroupDisplayStyle.LargeButtons:
                        foreach (StandardCatalogEntry entry in group.Items)
                        {
                            panelSource.Items.Add(CreateLargeButton(entry));
                        }
                        break;

                    case RibbonGroupDisplayStyle.SmallButtonColumns:
                        AddSmallButtonColumns(panelSource, group.Items, group.MaxRows > 0 ? group.MaxRows : 3);
                        break;
                }
            }
        }

        /// <summary>把多个下拉菜单分组压成多列小号下拉按钮（每列最多 3 行）。</summary>
        private static void AddCompactDropdownColumns(
            RibbonPanelSource panel,
            IList<RibbonMenuGroupSpec> groups,
            int maxRows = 3)
        {
            if (groups == null || groups.Count == 0) return;

            for (int start = 0; start < groups.Count; start += maxRows)
            {
                var col = new RibbonRowPanel();
                int end = Math.Min(start + maxRows, groups.Count);
                for (int i = start; i < end; i++)
                {
                    if (i > start) col.Items.Add(CreateRowBreak());
                    col.Items.Add(CreateDropdownMenu(groups[i], compact: true));
                }
                panel.Items.Add(col);
            }
        }

        /// <summary>把一个大类分组构建为下拉菜单按钮；compact=true 时使用小图标小字号，供多列紧凑排布。</summary>
        private static RibbonMenuButton CreateDropdownMenu(RibbonMenuGroupSpec group, bool compact)
        {
            string standardsPreview = string.Join(
                " / ",
                group.Items
                    .Select(i => i.PrimaryStandardCode)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(4));

            string groupTip = string.IsNullOrWhiteSpace(standardsPreview)
                ? $"展开选择具体功能（共 {group.Items.Count} 项）"
                : $"展开选择具体功能（共 {group.Items.Count} 项）\n【主要规范】{standardsPreview}";

            var menu = new RibbonMenuButton
            {
                Text = group.Title,
                ShowText = true,
                ShowImage = true,
                Size = compact ? RibbonItemSize.Standard : RibbonItemSize.Large,
                Orientation = compact ? Orientation.Horizontal : Orientation.Vertical,
                LargeImage = compact ? null : RibbonIconFactory.Create(32, group.Glyph),
                Image = RibbonIconFactory.Create(16, group.Glyph),
                IsSplit = false,
                ToolTip = new RibbonToolTip
                {
                    Title = group.Title,
                    Content = groupTip
                }
            };

            foreach (StandardCatalogEntry entry in group.Items)
            {
                menu.Items.Add(new RibbonMenuItem
                {
                    Text = entry.DisplayName,
                    Image = RibbonIconFactory.Create(16, entry.Glyph),
                    ShowImage = true,
                    CommandParameter = FormatCommandParameter(entry.CommandName),
                    CommandHandler = new CadRibbonCommandHandler(),
                    ToolTip = CreateToolTip(entry)
                });
            }

            return menu;
        }

        /// <summary>
        /// 把一组小按钮按「每列最多 maxRows 行」分列排布，保证面板高度紧凑整齐。
        /// </summary>
        private static void AddSmallButtonColumns(
            RibbonPanelSource panel,
            IList<StandardCatalogEntry> items,
            int maxRows = 3)
        {
            if (items == null || items.Count == 0) return;

            for (int start = 0; start < items.Count; start += maxRows)
            {
                var col = new RibbonRowPanel();
                int end = Math.Min(start + maxRows, items.Count);
                for (int i = start; i < end; i++)
                {
                    if (i > start) col.Items.Add(CreateRowBreak());
                    col.Items.Add(CreateSmallButton(items[i]));
                }
                panel.Items.Add(col);
            }
        }

        private static RibbonPanelSource CreatePanel(RibbonTab tab, string title)
        {
            RibbonPanelSource source = new RibbonPanelSource { Title = title };
            RibbonPanel panel = new RibbonPanel { Source = source };
            tab.Panels.Add(panel);
            return source;
        }

        private static RibbonButton CreateLargeButton(StandardCatalogEntry entry)
        {
            return new RibbonButton
            {
                Text = entry.DisplayName,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Large,
                Orientation = Orientation.Vertical,
                LargeImage = RibbonIconFactory.Create(32, entry.Glyph),
                Image = RibbonIconFactory.Create(16, entry.Glyph),
                CommandParameter = FormatCommandParameter(entry.CommandName),
                CommandHandler = new CadRibbonCommandHandler(),
                ToolTip = CreateToolTip(entry)
            };
        }

        private static RibbonButton CreateCatalogButton(string commandName)
        {
            StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand(commandName);
            return entry == null ? null : CreateLargeButton(entry);
        }

        private static RibbonButton CreateSmallButton(StandardCatalogEntry entry, bool active = false)
        {
            return new RibbonButton
            {
                Text = entry.DisplayName,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Standard,
                Orientation = Orientation.Horizontal,
                Image = RibbonIconFactory.Create(16, entry.Glyph, active),
                CommandParameter = FormatCommandParameter(entry.CommandName),
                CommandHandler = new CadRibbonCommandHandler(),
                ToolTip = CreateToolTip(entry)
            };
        }

        private static RibbonToolTip CreateToolTip(StandardCatalogEntry entry)
        {
            return new RibbonToolTip
            {
                Title = entry.DisplayName,
                Content = entry.FullTooltip,
                Command = (entry.CommandName ?? string.Empty).Trim()
            };
        }

        private static string FormatCommandParameter(string commandName)
        {
            string trimmed = (commandName ?? string.Empty).Trim();
            return string.IsNullOrEmpty(trimmed) ? string.Empty : trimmed + " ";
        }

        private static RibbonRowBreak CreateRowBreak() => new RibbonRowBreak();

        private class CadRibbonCommandHandler : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object parameter) => true;

            public void Execute(object parameter)
            {
                string cmd = (parameter as RibbonCommandItem)?.CommandParameter as string ?? parameter as string;
                if (string.IsNullOrWhiteSpace(cmd)) return;

                Document doc = Application.DocumentManager.MdiActiveDocument;
                doc?.SendStringToExecute(cmd, true, false, true);
            }
        }
    }
}
