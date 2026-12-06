using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Microsoft.Win32;
using SteelStructureSuite.Commands;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Views
{
    public partial class StructureManagerWindow : Window
    {
        private sealed class AssemblyGroupTreeTag
        {
            public string GroupId { get; set; }
            public string GroupName { get; set; }
        }

        private List<StructureRecordItem> _allRecords = new List<StructureRecordItem>();
        private List<StoredConnectionRecord> _allConnections = new List<StoredConnectionRecord>();
        private ObjectId _lastHighlightedId = ObjectId.Null;
        private object _currentTreeTag = "ALL";

        public StructureManagerWindow()
        {
            InitializeComponent();
            Width = Math.Max(Width, 960);
            Height = Math.Max(Height, 560);
            MinWidth = 820;
            MinHeight = 420;
            if (DgStructures != null)
            {
                DgStructures.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                DgStructures.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                foreach (var col in DgStructures.Columns)
                {
                    if (col.MinWidth < 65) col.MinWidth = 65;
                }
            }
            ReloadAllStructures();

            UserSettings.RestoreWindowState(this, "StructureManagerWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "StructureManagerWindow");
        }

        /// <summary>在窗口底部状态栏就地提示，替代一次性弹窗。</summary>
        private void SetStatus(string text)
        {
            if (TxtStatus != null) TxtStatus.Text = text ?? string.Empty;
        }

        private void ReloadAllStructures()
        {
            _allRecords.Clear();
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Database db = doc.Database;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p))
                    {
                        var bill = SteelStructureBuilder.CalculatePartBillItems(p);
                        double kg = bill.Sum(x => x.TotalWeightKg);
                        _allRecords.Add(new StructureRecordItem
                        {
                            EntityId = id,
                            Params = p,
                            WeightKg = Math.Round(kg, 2)
                        });
                    }
                }
                tr.Commit();
            }

            _allRecords = _allRecords
                .OrderBy(r => r.Params.CategoryOrder)
                .ThenBy(r => r.Params.StructureType)
                .ThenBy(r => r.Tag)
                .ToList();

            // 加载图面全部深化节点，并入统一管理器
            _allConnections = ConnectionDataStorage.CollectConnections(db);
            foreach (var conn in _allConnections.OrderBy(c => c.Input.ConnectionId))
            {
                var calc = ConnectionCalculationService.Calculate(conn.Input);
                var rev = ConnectionReviewService.Review(conn.Input, calc);
                double totalWt = Math.Round(calc.TotalPlateWeightKg + calc.TotalBoltWeightKg, 2);
                string statusTxt = rev.FailCount == 0 ? "通过" : $"不通过({rev.FailCount})";

                _allRecords.Add(new StructureRecordItem
                {
                    EntityId = conn.MemberEntityIds.FirstOrDefault(),
                    IsConnection = true,
                    ConnectionGroupName = conn.GroupName ?? string.Empty,
                    CustomTag = conn.Input.ConnectionId,
                    CustomTypeName = conn.Input.NodeLabel,
                    CustomSizeSummary = $"η={calc.MaxUtilizationRatio:F3} · {statusTxt}",
                    CustomMainSection = $"{conn.Input.MainSection?.Name ?? "-"} / {conn.Input.SecondarySection?.Name ?? "-"}",
                    CustomMaterial = conn.Input.PlateSteelGrade.ToString(),
                    WeightKg = totalWt,
                    CustomPositionStr = $"({conn.Origin.X:0}, {conn.Origin.Y:0}, {conn.Origin.Z:0})",
                    CustomGroupDisplay = "深化节点"
                });
            }

            RebuildTree();
            ApplyFiltersAndBindGrid();

            double totalWeight = _allRecords.Sum(x => x.WeightKg);
            int structCount = _allRecords.Count(r => !r.IsConnection);
            TxtStatus.Text = $"共 {structCount} 座构件、{_allConnections.Count} 个深化节点  |  总重: {totalWeight:0.00} kg";
        }

        private void RebuildTree()
        {
            TreeStructures.Items.Clear();

            TreeViewItem rootNode = new TreeViewItem
            {
                Header = $"全部钢结构 ({_allRecords.Count})",
                Tag = "ALL",
                IsExpanded = true
            };

            foreach (var cat in _allRecords.Where(r => !r.IsConnection).GroupBy(r => r.Params.CategoryName))
            {
                TreeViewItem catNode = new TreeViewItem
                {
                    Header = $"{cat.Key} ({cat.Count()})",
                    Tag = cat.Key,
                    IsExpanded = true
                };
                foreach (var grp in cat.GroupBy(r => r.Params.StructureType))
                {
                    string typeName = grp.First().TypeName;
                    TreeViewItem typeNode = new TreeViewItem
                    {
                        Header = $"{typeName} ({grp.Count()})",
                        Tag = grp.Key,
                        IsExpanded = true
                    };
                    foreach (var item in grp)
                    {
                        typeNode.Items.Add(new TreeViewItem
                        {
                            Header = $"{item.Tag} [{item.MainSection}]",
                            Tag = item
                        });
                    }
                    catNode.Items.Add(typeNode);
                }
                rootNode.Items.Add(catNode);
            }

            TreeStructures.Items.Add(rootNode);

            // 独立分枝：自由组合体分组
            var grouped = _allRecords
                .Where(r => !string.IsNullOrWhiteSpace(r.AssemblyGroupId))
                .GroupBy(r => r.AssemblyGroupId, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.First().AssemblyGroupName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (grouped.Count > 0)
            {
                TreeViewItem asmRoot = new TreeViewItem
                {
                    Header = $"自由组合体 ({grouped.Count})",
                    Tag = "ASM_ALL",
                    IsExpanded = true
                };
                foreach (var g in grouped)
                {
                    string gName = string.IsNullOrWhiteSpace(g.First().AssemblyGroupName)
                        ? "ZH-001"
                        : g.First().AssemblyGroupName.Trim();
                    var gNode = new TreeViewItem
                    {
                        Header = $"{gName} ({g.Count()}件)",
                        Tag = new AssemblyGroupTreeTag { GroupId = g.Key, GroupName = gName },
                        IsExpanded = false
                    };
                    foreach (var item in g)
                    {
                        gNode.Items.Add(new TreeViewItem
                        {
                            Header = $"{item.Tag} [{item.TypeName}]",
                            Tag = item
                        });
                    }
                    asmRoot.Items.Add(gNode);
                }
                TreeStructures.Items.Add(asmRoot);
            }

            // 独立分枝：深化节点分组
            var connItems = _allRecords.Where(r => r.IsConnection).ToList();
            if (connItems.Count > 0)
            {
                TreeViewItem connRoot = new TreeViewItem
                {
                    Header = $"深化节点 ({connItems.Count})",
                    Tag = "CONN_ALL",
                    IsExpanded = true
                };
                foreach (var g in connItems.GroupBy(c => c.TypeName))
                {
                    var gNode = new TreeViewItem
                    {
                        Header = $"{g.Key} ({g.Count()})",
                        Tag = "CONN_TYPE:" + g.Key,
                        IsExpanded = true
                    };
                    foreach (var item in g)
                    {
                        gNode.Items.Add(new TreeViewItem
                        {
                            Header = $"{item.Tag} [{item.SizeSummary}]",
                            Tag = item
                        });
                    }
                    connRoot.Items.Add(gNode);
                }
                TreeStructures.Items.Add(connRoot);
            }
        }

        private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (!(TreeStructures.SelectedItem is TreeViewItem node)) return;
            _currentTreeTag = node.Tag ?? "ALL";
            ApplyFiltersAndBindGrid(selectRecord: node.Tag as StructureRecordItem);
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFiltersAndBindGrid();
        }

        private void OnClearSearchClick(object sender, RoutedEventArgs e)
        {
            TxtSearch.Text = string.Empty;
            TxtSearch.Focus();
        }

        private void ApplyFiltersAndBindGrid(StructureRecordItem selectRecord = null)
        {
            IEnumerable<StructureRecordItem> query = _allRecords;

            if (_currentTreeTag is string s && s == "ALL")
            {
                // 全部构件与节点
            }
            else if (_currentTreeTag is string sc && sc == "CONN_ALL")
            {
                query = query.Where(r => r.IsConnection);
            }
            else if (_currentTreeTag is string sct && sct.StartsWith("CONN_TYPE:", StringComparison.Ordinal))
            {
                string typeName = sct.Substring("CONN_TYPE:".Length);
                query = query.Where(r => r.IsConnection && string.Equals(r.TypeName, typeName, StringComparison.Ordinal));
            }
            else if (_currentTreeTag is string sa && sa == "ASM_ALL")
            {
                query = query.Where(r => !r.IsConnection && !string.IsNullOrWhiteSpace(r.AssemblyGroupId));
            }
            else if (_currentTreeTag is AssemblyGroupTreeTag asmTag)
            {
                query = query.Where(r => !r.IsConnection && string.Equals(r.AssemblyGroupId, asmTag.GroupId, StringComparison.OrdinalIgnoreCase));
            }
            else if (_currentTreeTag is string category)
            {
                query = query.Where(r => !r.IsConnection && r.Params.CategoryName == category);
            }
            else if (_currentTreeTag is ParametricStructureType st)
            {
                query = query.Where(r => !r.IsConnection && r.Params.StructureType == st);
            }
            else if (_currentTreeTag is StructureRecordItem rec)
            {
                query = rec.IsConnection
                    ? query.Where(r => r.IsConnection && string.Equals(r.ConnectionGroupName, rec.ConnectionGroupName, StringComparison.OrdinalIgnoreCase))
                    : query.Where(r => !r.IsConnection && r.Params.StructureType == rec.Params.StructureType);
            }

            string keyword = TxtSearch?.Text?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                query = query.Where(r =>
                    (r.Tag != null && r.Tag.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.AssemblyGroupName != null && r.AssemblyGroupName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.TypeName != null && r.TypeName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.MainSection != null && r.MainSection.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.Material != null && r.Material.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.SizeSummary != null && r.SizeSummary.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.PositionStr != null && r.PositionStr.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var list = query.ToList();
            DgStructures.ItemsSource = list;
            if (TxtFilterCount != null)
            {
                TxtFilterCount.Text = $"{list.Count} 项";
            }

            if (selectRecord != null && list.Contains(selectRecord))
            {
                DgStructures.SelectedItem = selectRecord;
                DgStructures.ScrollIntoView(selectRecord);
            }
        }

        private StructureRecordItem GetSelectedRecord()
        {
            if (DgStructures.SelectedItem is StructureRecordItem r) return r;
            if (TreeStructures.SelectedItem is TreeViewItem node && node.Tag is StructureRecordItem tr) return tr;
            return null;
        }

        private void OnLocateAndHighlightClick(object sender, RoutedEventArgs e)
        {
            StructureRecordItem rec = GetSelectedRecord();
            if (rec == null)
            {
                SetStatus("请先选择构件");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    if (!_lastHighlightedId.IsNull && _lastHighlightedId.IsValid && !_lastHighlightedId.IsErased)
                    {
                        if (tr.GetObject(_lastHighlightedId, OpenMode.ForRead) is Entity prevEnt)
                        {
                            try { prevEnt.Unhighlight(); } catch { }
                        }
                    }

                    ObjectId[] selectIds = new ObjectId[] { rec.EntityId };
                    if (rec.IsConnection)
                    {
                        var connRec = FindConnectionForRecord(rec);
                        if (connRec != null && connRec.MemberEntityIds.Count > 0)
                            selectIds = connRec.MemberEntityIds.ToArray();
                    }

                    Extents3d? combinedExt = null;
                    foreach (ObjectId sid in selectIds)
                    {
                        if (sid.IsNull || sid.IsErased) continue;
                        if (tr.GetObject(sid, OpenMode.ForRead) is Entity ent)
                        {
                            try
                            {
                                Extents3d eExt = ent.GeometricExtents;
                                if (!combinedExt.HasValue) combinedExt = eExt;
                                else
                                {
                                    var merged = combinedExt.Value;
                                    merged.AddExtents(eExt);
                                    combinedExt = merged;
                                }
                                ent.Highlight();
                                _lastHighlightedId = sid;
                            }
                            catch { }
                        }
                    }

                    if (combinedExt.HasValue)
                    {
                        ZoomViewportToExtents(ed, combinedExt.Value, 2.2);
                    }
                    tr.Commit();

                    ed.SetImpliedSelection(selectIds);
                }

                ed.UpdateScreen();
                TxtStatus.Text = $"已定位并高亮: [{rec.Tag}] {rec.TypeName} {rec.PositionStr}";
            }
            catch (Exception ex)
            {
                SetStatus("定位失败：" + ex.Message);
            }
        }

        private static void ZoomViewportToExtents(Editor ed, Extents3d ext, double marginFactor)
        {
            Point3d minPt = ext.MinPoint;
            Point3d maxPt = ext.MaxPoint;

            using (ViewTableRecord view = ed.GetCurrentView())
            {
                Matrix3d worldToEye = Matrix3d.WorldToPlane(view.ViewDirection) *
                                      Matrix3d.Displacement(Point3d.Origin - view.Target) *
                                      Matrix3d.Rotation(view.ViewTwist, view.ViewDirection, view.Target);

                Point3d eyeMin = minPt.TransformBy(worldToEye);
                Point3d eyeMax = maxPt.TransformBy(worldToEye);

                double w = Math.Max(Math.Abs(eyeMax.X - eyeMin.X), 1200.0) * marginFactor;
                double h = Math.Max(Math.Abs(eyeMax.Y - eyeMin.Y), 1200.0) * marginFactor;

                view.CenterPoint = new Point2d(
                    (eyeMin.X + eyeMax.X) * 0.5,
                    (eyeMin.Y + eyeMax.Y) * 0.5);
                view.Width = w;
                view.Height = h;
                ed.SetCurrentView(view);
            }
        }

        private void OnEditSelectedClick(object sender, RoutedEventArgs e)
        {
            StructureRecordItem rec = GetSelectedRecord();
            if (rec == null)
            {
                SetStatus("请先选择要编辑的构件或节点");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            if (rec.IsConnection)
            {
                if (ConnectionDetailingCommands.EditConnectionEntity(doc.Database, doc.Editor, rec.EntityId))
                {
                    ReloadAllStructures();
                }
                return;
            }

            var editWin = new StructureEditWindow(rec.Params, isEditMode: true, lockStructureType: true);
            if (editWin.ShowDialog() == true)
            {
                using (DocumentLock dl = doc.LockDocument())
                {
                    SteelStructureBuilder.UpdateStructureInDatabase(doc.Database, rec.EntityId, editWin.Data);
                    LinkageReconcileService.ReconcileAfterMemberUpdated(doc.Database, rec.EntityId);
                }
                doc.Editor.Regen();
                ReloadAllStructures();
            }
        }

        private List<StructureRecordItem> GetSelectedRecords()
        {
            var list = DgStructures.SelectedItems
                .OfType<StructureRecordItem>()
                .ToList();
            if (list.Count == 0 && TreeStructures.SelectedItem is TreeViewItem node)
            {
                if (node.Tag is StructureRecordItem tr)
                    list.Add(tr);
                else if (node.Tag is AssemblyGroupTreeTag asmTag)
                    list.AddRange(_allRecords.Where(r => string.Equals(r.AssemblyGroupId, asmTag.GroupId, StringComparison.OrdinalIgnoreCase)));
            }
            return list;
        }

        private void OnGroupSelectedClick(object sender, RoutedEventArgs e)
        {
            List<StructureRecordItem> selected = GetSelectedRecords();
            if (selected.Count == 0)
            {
                SetStatus("请在右侧列表中选择一个或多个构件后再编组（按住 Ctrl/Shift 可多选）");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            string suggested = AssemblyGroupService.SuggestNextGroupName(doc.Database);
            string inputName = PromptInputText("组合体编组", "请输入组合体编号/名称（输入已有编号可追加成员）：", suggested);
            if (string.IsNullOrWhiteSpace(inputName)) return;

            string targetName = inputName.Trim();
            AssemblyGroupService.GroupInfo existing = AssemblyGroupService.FindGroupByName(doc.Database, targetName);
            string groupId = existing != null ? existing.GroupId : Guid.NewGuid().ToString("N");

            using (DocumentLock dl = doc.LockDocument())
            {
                int count = AssemblyGroupService.AssignGroup(doc.Database, selected.Select(r => r.EntityId), groupId, targetName);
                SetStatus($"已将 {count} 根构件编入组合体 [{targetName}]");
            }
            ReloadAllStructures();
        }

        private void OnRenameGroupClick(object sender, RoutedEventArgs e)
        {
            string targetGroupId = null;
            string currentName = null;

            if (TreeStructures.SelectedItem is TreeViewItem node && node.Tag is AssemblyGroupTreeTag asmTag)
            {
                targetGroupId = asmTag.GroupId;
                currentName = asmTag.GroupName;
            }
            else
            {
                StructureRecordItem rec = GetSelectedRecord();
                if (rec != null && !string.IsNullOrWhiteSpace(rec.AssemblyGroupId))
                {
                    targetGroupId = rec.AssemblyGroupId;
                    currentName = rec.AssemblyGroupName;
                }
            }

            if (string.IsNullOrWhiteSpace(targetGroupId))
            {
                SetStatus("请先选择已编组的组合体节点或组内构件");
                return;
            }

            string newName = PromptInputText("重命名组合体", "请输入新的组合体编号/名称：", currentName ?? "ZH-001");
            if (string.IsNullOrWhiteSpace(newName) || string.Equals(newName.Trim(), currentName, StringComparison.Ordinal))
                return;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            using (DocumentLock dl = doc.LockDocument())
            {
                int updated = AssemblyGroupService.RenameGroup(doc.Database, targetGroupId, newName.Trim());
                SetStatus($"已将组合体 [{currentName}] 重命名为 [{newName.Trim()}]（更新 {updated} 根构件）");
            }
            ReloadAllStructures();
        }

        private void OnUngroupSelectedClick(object sender, RoutedEventArgs e)
        {
            List<StructureRecordItem> selected = GetSelectedRecords();
            if (selected.Count == 0 || selected.All(r => string.IsNullOrWhiteSpace(r.AssemblyGroupId)))
            {
                SetStatus("请先选择已编组的组合体或组内构件");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            using (DocumentLock dl = doc.LockDocument())
            {
                int cleared = AssemblyGroupService.ClearGroup(doc.Database, selected.Select(r => r.EntityId), dissolveEntireGroup: true);
                SetStatus($"已解散组合体编组（共解除 {cleared} 根构件）");
            }
            ReloadAllStructures();
        }

        private string PromptInputText(string title, string prompt, string defaultValue)
        {
            var dlg = new Window
            {
                Title = title,
                Width = 380,
                Height = 155,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize
            };
            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var lbl = new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(lbl, 0);

            var tb = new TextBox { Text = defaultValue ?? string.Empty, Margin = new Thickness(0, 0, 0, 12) };
            tb.SelectAll();
            Grid.SetRow(tb, 1);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var okBtn = new Button { Content = "确定", Width = 75, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancelBtn = new Button { Content = "取消", Width = 75, IsCancel = true };
            okBtn.Click += (_, __) => { dlg.DialogResult = true; dlg.Close(); };
            btnPanel.Children.Add(okBtn);
            btnPanel.Children.Add(cancelBtn);
            Grid.SetRow(btnPanel, 2);

            root.Children.Add(lbl);
            root.Children.Add(tb);
            root.Children.Add(btnPanel);
            dlg.Content = root;
            tb.Focus();

            return dlg.ShowDialog() == true ? tb.Text : null;
        }

        private void OnDrawSelectedClick(object sender, RoutedEventArgs e)
        {
            List<StructureRecordItem> selected = GetSelectedRecords();
            if (selected.Count == 0)
            {
                SetStatus("请先选择要出图的构件或组合体");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            // 若选中的是深化节点，走原生 DWG 节点详图（单张或合并+验算汇总表）
            if (selected.All(r => r.IsConnection))
            {
                var connRecords = selected.Select(FindConnectionForRecord).Where(c => c != null).ToList();
                if (connRecords.Count == 0) return;
                DrawConnectionsViaConfigWindow(doc, connRecords);
                return;
            }

            selected = selected.Where(r => !r.IsConnection && r.Params != null).ToList();
            if (selected.Count == 0) return;

            // 若选中的是单个已编组构件，自动展开为整组所有构件
            List<SteelStructureParams> targets;
            string groupName = null;
            if (selected.Count == 1 && !string.IsNullOrWhiteSpace(selected[0].AssemblyGroupId))
            {
                string gid = selected[0].AssemblyGroupId;
                groupName = selected[0].AssemblyGroupName;
                targets = _allRecords
                    .Where(r => string.Equals(r.AssemblyGroupId, gid, StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.Params.Clone())
                    .ToList();
            }
            else
            {
                targets = selected.Select(r => r.Params.Clone()).ToList();
                var gids = selected.Select(r => r.AssemblyGroupId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (gids.Count == 1 && selected.All(r => string.Equals(r.AssemblyGroupId, gids[0], StringComparison.OrdinalIgnoreCase)))
                    groupName = selected[0].AssemblyGroupName;
            }

            var cfgWin = new DrawingConfigWindow(targets, groupName);
            if (cfgWin.ShowDialog() != true) return;

            DrawingGenerationOptions options = cfgWin.Options;
            string caption = targets.Count > 1 && !string.IsNullOrWhiteSpace(groupName)
                ? $"图名: {groupName} 组合详图 ({targets.Count}件)"
                : null;

            if (options.OutputToNewDwgFile)
            {
                string savePath = SteelHlrDrawingService.NormalizeDwgPath(options.NewDwgFilePath);
                RunInCommandContext(doc, () =>
                {
                    SteelHlrDrawingService.GenerateDetailDrawingToNewDwgFile(targets, savePath, options);
                    if (options.OpenNewDwgAfterSave && File.Exists(savePath))
                        Application.DocumentManager.Open(savePath, false);
                    SetStatus("已生成新 DWG 详图：" + System.IO.Path.GetFileName(savePath));
                });
            }
            else
            {
                Hide();
                PromptPointResult ppr;
                try
                {
                    ppr = doc.Editor.GetPoint("\n请拾取详图图框插入点: ");
                }
                finally
                {
                    Show();
                    Activate();
                }
                if (ppr == null || ppr.Status != PromptStatus.OK) return;
                Point3d insertPt = ppr.Value;
                RunInCommandContext(doc, () =>
                {
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelHlrDrawingService.GenerateDetailDrawingSheet(doc.Database, targets, insertPt, options, caption);
                    }
                    doc.Editor.WriteMessage("\n[SteelStructureSuite] 详图已写入当前图。\n");
                }, SetStatus);
            }
        }

        private static void RunInCommandContext(Document doc, Action action, Action<string> report = null)
        {
            if (doc != null && !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                action();
                return;
            }

            Application.DocumentManager.ExecuteInCommandContextAsync(_ =>
            {
                try
                {
                    action();
                }
                catch (System.Exception ex)
                {
                    try
                    {
                        doc.Editor.WriteMessage("\n[SteelStructureSuite] " + ex.Message + "\n");
                    }
                    catch
                    {
                    }
                    report?.Invoke("出图失败：" + ex.Message);
                }
                return System.Threading.Tasks.Task.CompletedTask;
            }, null);
        }

        private void OnDeleteSelectedClick(object sender, RoutedEventArgs e)
        {
            StructureRecordItem rec = GetSelectedRecord();
            if (rec == null) return;

            if (MessageBox.Show($"确定删除 [{rec.Tag}] ({rec.TypeName}) 吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                if (rec.IsConnection)
                {
                    var connRec = FindConnectionForRecord(rec);
                    if (connRec != null)
                        ConnectionDataStorage.DeleteConnectionGroup(doc.Database, tr, connRec);
                }
                else if (tr.GetObject(rec.EntityId, OpenMode.ForWrite) is Entity ent)
                {
                    ent.Erase();
                }
                tr.Commit();
            }

            doc.Editor.Regen();
            ReloadAllStructures();
        }

        private StoredConnectionRecord FindConnectionForRecord(StructureRecordItem item)
        {
            if (item == null || !item.IsConnection) return null;
            return _allConnections.FirstOrDefault(c =>
                (!string.IsNullOrEmpty(item.ConnectionGroupName) &&
                 string.Equals(c.GroupName, item.ConnectionGroupName, StringComparison.OrdinalIgnoreCase)) ||
                c.MemberEntityIds.Contains(item.EntityId));
        }

        private void OnRenumberConnectionClick(object sender, RoutedEventArgs e)
        {
            var selectedConns = GetSelectedRecords()
                .Where(r => r.IsConnection)
                .Select(FindConnectionForRecord)
                .Where(c => c != null)
                .ToList();
            if (selectedConns.Count == 0)
            {
                SetStatus("请先在列表中选择一个或多个深化节点");
                return;
            }

            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            if (selectedConns.Count == 1)
            {
                var c = selectedConns[0];
                string newId = PromptInputText("节点改号", "请输入新的节点编号：", c.Input.ConnectionId);
                if (string.IsNullOrWhiteSpace(newId)) return;
                c.Input.ConnectionId = newId.Trim();
                RebuildConnectionMetadataOnly(doc, c);
                SetStatus($"已将节点编号更新为 [{c.Input.ConnectionId}]");
            }
            else
            {
                string prefix = PromptInputText("批量顺号", "请输入节点编号前缀（将按 01, 02... 顺号）：", "JD-");
                if (string.IsNullOrWhiteSpace(prefix)) return;
                int idx = 1;
                foreach (var c in selectedConns)
                {
                    c.Input.ConnectionId = $"{prefix.Trim()}{idx++:D2}";
                    RebuildConnectionMetadataOnly(doc, c);
                }
                SetStatus($"已完成 {selectedConns.Count} 个节点的批量顺号");
            }

            ReloadAllStructures();
        }

        private static void RebuildConnectionMetadataOnly(Document doc, StoredConnectionRecord record)
        {
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                ConnectionDataStorage.DeleteConnectionGroup(doc.Database, tr, record);
                var calc = ConnectionCalculationService.Calculate(record.Input);
                BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                    doc.Database, tr, ms, record.Origin, record.MainAxis, record.SecondaryAxis,
                    record.Input, calc, record.MainHandle, record.SecondaryHandle, record.GroupName);
                tr.Commit();
            }
        }

        private void OnExportConnectionHtmlClick(object sender, RoutedEventArgs e)
        {
            var selectedConns = GetSelectedRecords()
                .Where(r => r.IsConnection)
                .Select(FindConnectionForRecord)
                .Where(c => c != null)
                .ToList();
            if (selectedConns.Count == 0)
                selectedConns = _allConnections.ToList();

            if (selectedConns.Count == 0)
            {
                SetStatus("当前图纸暂无可导出报告的深化节点");
                return;
            }

            var dlg = new SaveFileDialog
            {
                Title = "选择 HTML 节点验算报告保存位置",
                Filter = "HTML 报告 (*.html)|*.html",
                FileName = selectedConns.Count == 1
                    ? $"{selectedConns[0].Input.ConnectionId}_节点验算报告.html"
                    : "钢结构深化节点汇总验算报告.html"
            };
            if (dlg.ShowDialog(this) != true) return;

            var inputs = selectedConns.Select(c => c.Input).ToList();
            string path = ConnectionDetailingPipeline.ExportBatchHtmlToFile(
                "钢结构深化节点计算与规范复核报告", inputs, dlg.FileName);
            SetStatus($"已导出 HTML 验算报告：{System.IO.Path.GetFileName(path)}");

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch { }
        }

        private void DrawConnectionsViaConfigWindow(Document doc, List<StoredConnectionRecord> connRecords)
        {
            var dummyTargets = new List<SteelStructureParams>
            {
                new SteelStructureParams
                {
                    Tag = connRecords.Count == 1 ? connRecords[0].Input.ConnectionId : $"JD({connRecords.Count}个)",
                    ColumnSection = connRecords[0].Input.MainSection?.Name ?? "HW300x300"
                }
            };
            var cfgWin = new DrawingConfigWindow(dummyTargets, connRecords.Count > 1 ? "深化节点汇总" : null);
            if (cfgWin.ShowDialog() != true) return;

            var sheets = new List<ConnectionDrawingSheet>();
            var verifyItems = new List<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)>();
            foreach (var rec in connRecords)
            {
                var pkg = ConnectionDetailingPipeline.Execute(rec.Input);
                sheets.Add(pkg.DrawingSheet);
                verifyItems.Add((pkg.Input, pkg.Calculation, pkg.Review));
            }

            DrawingGenerationOptions options = cfgWin.Options;
            if (options.OutputToNewDwgFile)
            {
                string savePath = SteelHlrDrawingService.NormalizeDwgPath(options.NewDwgFilePath);
                RunInCommandContext(doc, () =>
                {
                    string saved = ConnectionDwgDrawingService.ExportSheetsToNewDwgFile(savePath, sheets, verifyItems);
                    if (options.OpenNewDwgAfterSave && File.Exists(saved))
                        Application.DocumentManager.Open(saved, false);
                    SetStatus($"已生成原生 DWG 节点详图：{System.IO.Path.GetFileName(saved)}");
                });
            }
            else
            {
                Hide();
                PromptPointResult ppr;
                try
                {
                    ppr = doc.Editor.GetPoint("\n请拾取节点详图图框插入点: ");
                }
                finally
                {
                    Show();
                    Activate();
                }
                if (ppr == null || ppr.Status != PromptStatus.OK) return;
                Point3d insertPt = ppr.Value;
                RunInCommandContext(doc, () =>
                {
                    ConnectionDwgDrawingService.InsertSheetsIntoCurrentDwg(doc.Database, insertPt, sheets, verifyItems);
                    doc.Editor.Regen();
                    SetStatus($"已将 {sheets.Count} 张节点详图及验算汇总表写入当前图纸");
                }, SetStatus);
            }
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            ReloadAllStructures();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

