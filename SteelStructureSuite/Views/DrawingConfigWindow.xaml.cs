using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.DatabaseServices;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public partial class DrawingConfigWindow : Window
    {
        private const string BuiltInTitleBlockLabel = "（使用内置标准图签）";

        private sealed class TitleBlockAttrDefInfo
        {
            public string Tag;
            public string Prompt;
            public string DefaultValue;
        }

        private readonly Dictionary<string, List<TitleBlockAttrDefInfo>> _titleBlockDefs =
            new Dictionary<string, List<TitleBlockAttrDefInfo>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TextBox> _dynamicAttrBoxes =
            new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        private string _titleBlockDwgPath = string.Empty;
        private bool _initializingTitleBlocks;

        public DrawingGenerationOptions Options { get; } = new DrawingGenerationOptions();

        private static readonly string[] SheetNames = { "A1", "A2", "A3", "A4" };
        private static readonly double[] ScaleValues = { 1.0, 2.0, 5.0, 10.0, 15.0, 20.0, 25.0, 30.0, 40.0, 50.0, 75.0, 100.0, 150.0, 200.0 };
        private static readonly string[] ScaleLabels =
        {
            "自动匹配标准比例 (推荐)", "1:1", "1:2", "1:5", "1:10", "1:15", "1:20",
            "1:25", "1:30", "1:40", "1:50", "1:75", "1:100", "1:150", "1:200"
        };

        public DrawingConfigWindow(SteelStructureParams targetParams)
            : this(targetParams != null ? new[] { targetParams } : Array.Empty<SteelStructureParams>(), null)
        {
        }

        public DrawingConfigWindow(IList<SteelStructureParams> targetStructures, string groupName = null)
        {
            InitializeComponent();
            Width = Math.Max(Width, 530);
            MinWidth = 490;
            MinHeight = 320;

            var validList = (targetStructures ?? Array.Empty<SteelStructureParams>())
                .Where(x => x != null)
                .ToList();
            SteelStructureParams primary = validList.Count > 0 ? validList[0] : new SteelStructureParams();
            bool isGroup = validList.Count > 1;
            string effectiveGroupName = !string.IsNullOrWhiteSpace(groupName)
                ? groupName.Trim()
                : (!string.IsNullOrWhiteSpace(primary.AssemblyGroupName) ? primary.AssemblyGroupName.Trim() : null);

            Title = isGroup
                ? (string.IsNullOrWhiteSpace(effectiveGroupName)
                    ? $"施工详图出图设置 - [组合详图 (共 {validList.Count} 件)]"
                    : $"施工详图出图设置 - [组合体: {effectiveGroupName} (共 {validList.Count} 件)]")
                : $"施工详图出图设置 - [{primary.Tag}]";

            CmbScale.ItemsSource = ScaleLabels;
            CmbScale.SelectedItem = ScaleLabels[0];

            RestoreLastSettings(primary, isGroup, effectiveGroupName);

            UpdateTargetControlsState();

            UserSettings.RestoreWindowState(this, "DrawingConfigWindow");
            Closed += (s, e) => UserSettings.SaveWindowState(this, "DrawingConfigWindow");
        }

        /// <summary>
        /// 恢复上一次使用的出图设置（图幅、比例、各视图勾选、输出目标等）。
        /// </summary>
        private int GetSheetIndex() => RbSheetA1.IsChecked == true ? 0 : (RbSheetA3.IsChecked == true ? 2 : (RbSheetA4.IsChecked == true ? 3 : 1));
        private int GetScaleIndex()
        {
            string sel = CmbScale?.SelectedItem as string;
            int idx = Array.IndexOf(ScaleLabels, sel);
            return idx >= 0 ? idx : 0;
        }
        private int GetLeaderTargetIndex() => RbLeaderIso.IsChecked == true ? 1 : (RbLeaderPlan.IsChecked == true ? 2 : (RbLeaderFront.IsChecked == true ? 3 : 0));

        private void RestoreLastSettings(SteelStructureParams targetParams, bool isGroup = false, string groupName = null)
        {
            int sheetIdx = UserSettings.GetInt("Drawing.SheetSizeIndex", 1);
            if (sheetIdx == 0) RbSheetA1.IsChecked = true;
            else if (sheetIdx == 2) RbSheetA3.IsChecked = true;
            else if (sheetIdx == 3) RbSheetA4.IsChecked = true;
            else RbSheetA2.IsChecked = true;

            int scaleIdx = UserSettings.GetInt("Drawing.ScaleIndex", 0);
            CmbScale.SelectedItem = (scaleIdx >= 0 && scaleIdx < ScaleLabels.Length) ? ScaleLabels[scaleIdx] : ScaleLabels[0];

            ChkFront.IsChecked = UserSettings.GetBool("Drawing.FrontView", true);
            ChkSide.IsChecked = UserSettings.GetBool("Drawing.SideView", true);
            ChkPlan.IsChecked = UserSettings.GetBool("Drawing.PlanView", true);
            ChkIso.IsChecked = UserSettings.GetBool("Drawing.IsoView", true);
            if (ChkFrontHidden != null) ChkFrontHidden.IsChecked = UserSettings.GetBool("Drawing.FrontHidden", true);
            if (ChkSideHidden != null) ChkSideHidden.IsChecked = UserSettings.GetBool("Drawing.SideHidden", true);
            if (ChkPlanHidden != null) ChkPlanHidden.IsChecked = UserSettings.GetBool("Drawing.PlanHidden", true);
            if (ChkIsoHidden != null) ChkIsoHidden.IsChecked = UserSettings.GetBool("Drawing.IsoHidden", false);
            ChkDim.IsChecked = UserSettings.GetBool("Drawing.Dimensions", true);
            ChkAxisLines.IsChecked = UserSettings.GetBool("Drawing.AxisLines", true);
            ChkGridPlan.IsChecked = UserSettings.GetBool("Drawing.AxisGridInPlan", true);
            ChkLeader.IsChecked = UserSettings.GetBool("Drawing.Leaders", true);
            int leaderModeIdx = UserSettings.GetInt("Drawing.LeaderPlacement", 0);
            if (leaderModeIdx == 1) RbLeaderIso.IsChecked = true;
            else if (leaderModeIdx == 2) RbLeaderPlan.IsChecked = true;
            else if (leaderModeIdx == 3) RbLeaderFront.IsChecked = true;
            else RbLeaderAuto.IsChecked = true;
            ChkBom.IsChecked = UserSettings.GetBool("Drawing.Bom", true);
            if (ChkJoint != null) ChkJoint.IsChecked = UserSettings.GetBool("Drawing.JointDetail", false);
            if (ChkExportPdf != null) ChkExportPdf.IsChecked = UserSettings.GetBool("Drawing.ExportPdf", false);
            if (ChkPdfSplit != null) ChkPdfSplit.IsChecked = UserSettings.GetBool("Drawing.PdfSplit", false);
            if (ChkMonochromePdf != null) ChkMonochromePdf.IsChecked = UserSettings.GetBool("Drawing.MonochromePdf", true);
            UpdateLeaderTargetState();

            if (TxtProjectName != null) TxtProjectName.Text = UserSettings.GetString("Drawing.ProjectName", string.Empty);
            if (TxtDrawingPrefix != null) TxtDrawingPrefix.Text = UserSettings.GetString("Drawing.DrawingNoPrefix", string.Empty);
            if (TxtCustomTitle != null) TxtCustomTitle.Text = UserSettings.GetString("Drawing.CustomSheetTitle", string.Empty);
            if (TxtDesigner != null) TxtDesigner.Text = UserSettings.GetString("Drawing.Designer", string.Empty);
            if (TxtReviewer != null) TxtReviewer.Text = UserSettings.GetString("Drawing.Reviewer", string.Empty);
            if (TxtApprover != null) TxtApprover.Text = UserSettings.GetString("Drawing.Approver", string.Empty);

            InitTitleBlockChoices();

            bool toNewDwg = UserSettings.GetBool("Drawing.OutputToNewDwg", false);
            RadNewDwg.IsChecked = toNewDwg;
            RadCurrentDwg.IsChecked = !toNewDwg;
            ChkOpenAfterSave.IsChecked = UserSettings.GetBool("Drawing.OpenAfterSave", true);

            // 默认文件名：组合体按组名，单件按构件编号 + 类型显示名（标准号里含 "/" 等非法字符，必须净化）
            string fileName;
            if (isGroup)
            {
                string prefix = string.IsNullOrWhiteSpace(groupName) ? targetParams.Tag : groupName;
                fileName = SafeFileNamePart(prefix) + "_组合详图.dwg";
            }
            else
            {
                string displayName = SafeFileNamePart(targetParams.StructureTypeDisplayName);
                fileName = SafeFileNamePart(targetParams.Tag) + "_" + displayName + ".dwg";
            }
            string folder = UserSettings.GetString("Drawing.LastDwgFolder", string.Empty);
            if (string.IsNullOrEmpty(folder))
                folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            TxtNewDwgPath.Text = Path.Combine(folder, fileName);
        }

        /// <summary>
        /// 去除文件名中的 Windows 非法字符（标准号 "HG/T 21543"、"DL/T 5218" 等都含斜杠，
        /// 直接拼进文件名会导致 SaveAs 失败并报 eWrongDatabase）。
        /// </summary>
        private static string SafeFileNamePart(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "详图";
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char ch in text)
            {
                if (char.IsControl(ch)) continue;
                if ("< > : \"/ \\ | ? *".IndexOf(ch) >= 0) continue;
                sb.Append(ch);
            }
            string result = sb.ToString().Trim().TrimEnd('.');
            return result.Length == 0 ? "详图" : result;
        }

        /// <summary>
        /// 保存本次使用的出图设置，供下次打开时恢复。
        /// </summary>
        private void SaveLastSettings()
        {
            UserSettings.SetInt("Drawing.SheetSizeIndex", GetSheetIndex());
            UserSettings.SetInt("Drawing.ScaleIndex", GetScaleIndex());
            UserSettings.SetBool("Drawing.FrontView", ChkFront.IsChecked == true);
            UserSettings.SetBool("Drawing.SideView", ChkSide.IsChecked == true);
            UserSettings.SetBool("Drawing.PlanView", ChkPlan.IsChecked == true);
            UserSettings.SetBool("Drawing.IsoView", ChkIso.IsChecked == true);
            UserSettings.SetBool("Drawing.FrontHidden", ChkFrontHidden?.IsChecked == true);
            UserSettings.SetBool("Drawing.SideHidden", ChkSideHidden?.IsChecked == true);
            UserSettings.SetBool("Drawing.PlanHidden", ChkPlanHidden?.IsChecked == true);
            UserSettings.SetBool("Drawing.IsoHidden", ChkIsoHidden?.IsChecked == true);
            UserSettings.SetBool("Drawing.Dimensions", ChkDim.IsChecked == true);
            UserSettings.SetBool("Drawing.AxisLines", ChkAxisLines.IsChecked == true);
            UserSettings.SetBool("Drawing.AxisGridInPlan", ChkGridPlan.IsChecked == true);
            UserSettings.SetBool("Drawing.Leaders", ChkLeader.IsChecked == true);
            UserSettings.SetInt("Drawing.LeaderPlacement", GetLeaderTargetIndex());
            UserSettings.SetBool("Drawing.Bom", ChkBom.IsChecked == true);
            UserSettings.SetBool("Drawing.JointDetail", ChkJoint?.IsChecked == true);
            UserSettings.SetBool("Drawing.ExportPdf", ChkExportPdf?.IsChecked == true);
            UserSettings.SetBool("Drawing.MonochromePdf", ChkMonochromePdf?.IsChecked != false);
            UserSettings.SetBool("Drawing.PdfSplit", ChkPdfSplit?.IsChecked == true);
            UserSettings.SetBool("Drawing.OutputToNewDwg", RadNewDwg.IsChecked == true);
            UserSettings.SetBool("Drawing.OpenAfterSave", ChkOpenAfterSave.IsChecked == true);
            UserSettings.SetString("Drawing.ProjectName", TxtProjectName?.Text?.Trim() ?? string.Empty);
            UserSettings.SetString("Drawing.DrawingNoPrefix", TxtDrawingPrefix?.Text?.Trim() ?? string.Empty);
            UserSettings.SetString("Drawing.CustomSheetTitle", TxtCustomTitle?.Text?.Trim() ?? string.Empty);
            UserSettings.SetString("Drawing.Designer", TxtDesigner?.Text?.Trim() ?? string.Empty);
            UserSettings.SetString("Drawing.Reviewer", TxtReviewer?.Text?.Trim() ?? string.Empty);
            UserSettings.SetString("Drawing.Approver", TxtApprover?.Text?.Trim() ?? string.Empty);

            string selectedBlock = GetSelectedTitleBlockName();
            UserSettings.SetString("Drawing.TitleBlockName", selectedBlock);
            UserSettings.SetString("Drawing.TitleBlockDwgPath", _titleBlockDwgPath ?? string.Empty);
            if (!string.IsNullOrEmpty(selectedBlock))
            {
                foreach (var kv in _dynamicAttrBoxes)
                {
                    UserSettings.SetString(BuildTitleBlockAttrKey(selectedBlock, kv.Key), kv.Value?.Text?.Trim() ?? string.Empty);
                }
            }

            try
            {
                string folder = Path.GetDirectoryName(TxtNewDwgPath.Text);
                if (!string.IsNullOrEmpty(folder)) UserSettings.SetString("Drawing.LastDwgFolder", folder);
            }
            catch
            {
                // 路径非法时忽略，不影响出图
            }

            UserSettings.Save();
        }

        private void OnOutputTargetChanged(object sender, RoutedEventArgs e)
        {
            UpdateTargetControlsState();
        }

        private void OnViewOptionChanged(object sender, RoutedEventArgs e)
        {
            UpdateLeaderTargetState();
        }

        private void OnLeaderOptionChanged(object sender, RoutedEventArgs e)
        {
            UpdateLeaderTargetState();
        }

        private void UpdateLeaderTargetState()
        {
            if (PanelLeaderTarget == null || ChkLeader == null) return;
            PanelLeaderTarget.IsEnabled = ChkLeader.IsChecked == true;
            // 若用户取消勾选轴测图且当前选的是「仅轴测图」，自动切换为「自动」以免漏标件号
            if (ChkIso != null && ChkIso.IsChecked != true && RbLeaderIso.IsChecked == true)
            {
                RbLeaderAuto.IsChecked = true;
            }
        }

        private void UpdateTargetControlsState()
        {
            if (TxtNewDwgPath == null || BtnBrowseDwg == null || ChkOpenAfterSave == null || BtnOk == null)
                return;

            bool isNewFile = RadNewDwg.IsChecked == true;
            TxtNewDwgPath.IsEnabled = isNewFile;
            BtnBrowseDwg.IsEnabled = isNewFile;
            ChkOpenAfterSave.IsEnabled = isNewFile;
            BtnOk.Content = isNewFile ? "创建新 DWG 文件" : "拾取点生成详图";
        }

        private void OnBrowseNewDwgClick(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog
            {
                Title = "保存独立施工详图 DWG 文件",
                Filter = "AutoCAD 图形 (*.dwg)|*.dwg",
                FileName = Path.GetFileName(TxtNewDwgPath.Text)
            };
            if (sfd.ShowDialog(this) == true)
            {
                TxtNewDwgPath.Text = sfd.FileName;
            }
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            int sIdx = GetSheetIndex();
            Options.SheetSizeName = (sIdx >= 0 && sIdx < SheetNames.Length) ? SheetNames[sIdx] : "A2";
            Options.IncludeFrontView = ChkFront.IsChecked == true;
            Options.IncludeSideView = ChkSide.IsChecked == true;
            Options.IncludePlanView = ChkPlan.IsChecked == true;
            Options.IncludeIsoView = ChkIso.IsChecked == true;
            Options.IncludeHiddenLinesFront = ChkFrontHidden?.IsChecked ?? true;
            Options.IncludeHiddenLinesSide = ChkSideHidden?.IsChecked ?? true;
            Options.IncludeHiddenLinesPlan = ChkPlanHidden?.IsChecked ?? true;
            Options.IncludeHiddenLinesIso = ChkIsoHidden?.IsChecked ?? false;
            Options.IncludeAxisLines = ChkAxisLines.IsChecked == true;
            Options.IncludeAxisGridInPlan = ChkGridPlan.IsChecked == true;
            Options.IncludeAutoDimensions = ChkDim.IsChecked == true;
            Options.IncludeLeaderAnnotations = ChkLeader.IsChecked == true;
            Options.LeaderPlacement = (LeaderPlacementMode)GetLeaderTargetIndex();
            Options.IncludeEmbeddedBomTable = ChkBom.IsChecked == true;
            Options.IncludeJointDetailViews = ChkJoint?.IsChecked == true;
            Options.ExportPdf = ChkExportPdf?.IsChecked == true;
            Options.PdfSplitPerSheet = ChkPdfSplit?.IsChecked == true;
            Options.MonochromePdf = ChkMonochromePdf?.IsChecked != false;

            int scaleIdx = GetScaleIndex();
            Options.AutoScale = scaleIdx <= 0;
            Options.DrawingScale = (scaleIdx >= 1 && scaleIdx - 1 < ScaleValues.Length)
                ? ScaleValues[scaleIdx - 1]
                : 20.0;
            Options.OutputToNewDwgFile = RadNewDwg.IsChecked == true;
            Options.NewDwgFilePath = TxtNewDwgPath.Text?.Trim() ?? string.Empty;
            Options.OpenNewDwgAfterSave = ChkOpenAfterSave.IsChecked == true;
            Options.ProjectName = TxtProjectName?.Text?.Trim() ?? string.Empty;
            Options.DrawingNoPrefix = TxtDrawingPrefix?.Text?.Trim() ?? string.Empty;
            Options.CustomSheetTitle = TxtCustomTitle?.Text?.Trim() ?? string.Empty;
            Options.Designer = TxtDesigner?.Text?.Trim() ?? string.Empty;
            Options.Reviewer = TxtReviewer?.Text?.Trim() ?? string.Empty;
            Options.Approver = TxtApprover?.Text?.Trim() ?? string.Empty;
            Options.TitleBlockName = GetSelectedTitleBlockName();
            Options.TitleBlockDwgPath = _titleBlockDwgPath ?? string.Empty;
            Options.TitleBlockAttributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(Options.TitleBlockName))
            {
                foreach (var kv in _dynamicAttrBoxes)
                {
                    Options.TitleBlockAttributes[kv.Key] = kv.Value?.Text?.Trim() ?? string.Empty;
                }
            }

            SaveLastSettings();

            DialogResult = true;
            Close();
        }

        private void InitTitleBlockChoices()
        {
            if (CmbTitleBlock == null) return;
            _initializingTitleBlocks = true;
            try
            {
                _titleBlockDefs.Clear();
                CmbTitleBlock.Items.Clear();
                CmbTitleBlock.Items.Add(BuiltInTitleBlockLabel);

                _titleBlockDwgPath = UserSettings.GetString("Drawing.TitleBlockDwgPath", string.Empty);
                LoadDrawingAttributeBlocks();
                if (!string.IsNullOrWhiteSpace(_titleBlockDwgPath) && File.Exists(_titleBlockDwgPath))
                {
                    LoadExternalDwgAttributeBlocks(_titleBlockDwgPath);
                }

                foreach (string name in _titleBlockDefs.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
                    CmbTitleBlock.Items.Add(name);

                string savedName = UserSettings.GetString("Drawing.TitleBlockName", string.Empty);
                if (!string.IsNullOrWhiteSpace(savedName) && _titleBlockDefs.ContainsKey(savedName))
                    CmbTitleBlock.SelectedItem = savedName;
                else
                    CmbTitleBlock.SelectedIndex = 0;

                RebuildTitleBlockAttributeForm();
            }
            finally
            {
                _initializingTitleBlocks = false;
            }
        }

        private void OnBrowseTitleBlockDwgClick(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "选择图签模板 DWG 文件",
                Filter = "AutoCAD 图形 (*.dwg)|*.dwg"
            };
            if (!string.IsNullOrWhiteSpace(_titleBlockDwgPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(_titleBlockDwgPath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        ofd.InitialDirectory = dir;
                }
                catch { }
            }

            if (ofd.ShowDialog(this) != true) return;
            _titleBlockDwgPath = ofd.FileName;
            UserSettings.SetString("Drawing.TitleBlockDwgPath", _titleBlockDwgPath);
            UserSettings.Save();

            int added = LoadExternalDwgAttributeBlocks(_titleBlockDwgPath);
            _initializingTitleBlocks = true;
            try
            {
                CmbTitleBlock.Items.Clear();
                CmbTitleBlock.Items.Add(BuiltInTitleBlockLabel);
                foreach (string name in _titleBlockDefs.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
                    CmbTitleBlock.Items.Add(name);

                if (added > 0)
                {
                    string firstExt = _titleBlockDefs.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                    if (!string.IsNullOrEmpty(firstExt))
                        CmbTitleBlock.SelectedItem = firstExt;
                }
                RebuildTitleBlockAttributeForm();
            }
            finally
            {
                _initializingTitleBlocks = false;
            }
        }

        private int LoadExternalDwgAttributeBlocks(string dwgPath)
        {
            int count = 0;
            try
            {
                using (var extDb = new Database(false, true))
                {
                    extDb.ReadDwgFile(dwgPath, FileShare.Read, true, "");
                    count = ReadAttributeBlocksFromDatabase(extDb);
                }
            }
            catch
            {
            }
            return count;
        }

        private void LoadDrawingAttributeBlocks()
        {
            try
            {
                Database db = Autodesk.AutoCAD.ApplicationServices.Application
                    .DocumentManager?.MdiActiveDocument?.Database;
                if (db == null) return;
                ReadAttributeBlocksFromDatabase(db);
            }
            catch
            {
                // 非 AutoCAD 运行上下文时保持仅显示内置图签选项
            }
        }

        private int ReadAttributeBlocksFromDatabase(Database db)
        {
            int added = 0;
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(db.BlockTableId, OpenMode.ForRead) is BlockTable bt)
                {
                    foreach (ObjectId btrId in bt)
                    {
                        var btr = tr.GetObject(btrId, OpenMode.ForRead, false) as BlockTableRecord;
                        if (btr == null || btr.IsErased || btr.IsLayout || btr.IsAnonymous ||
                            btr.IsFromExternalReference || string.IsNullOrWhiteSpace(btr.Name) ||
                            btr.Name.StartsWith("*"))
                            continue;

                        var attrs = new List<TitleBlockAttrDefInfo>();
                        var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (ObjectId entId in btr)
                        {
                            var attDef = tr.GetObject(entId, OpenMode.ForRead, false) as AttributeDefinition;
                            if (attDef == null || attDef.IsErased || attDef.Constant ||
                                string.IsNullOrWhiteSpace(attDef.Tag))
                                continue;
                            if (!seenTags.Add(attDef.Tag)) continue;

                            attrs.Add(new TitleBlockAttrDefInfo
                            {
                                Tag = attDef.Tag.Trim(),
                                Prompt = string.IsNullOrWhiteSpace(attDef.Prompt) ? attDef.Tag.Trim() : attDef.Prompt.Trim(),
                                DefaultValue = attDef.TextString ?? string.Empty
                            });
                        }

                        if (attrs.Count > 0)
                        {
                            _titleBlockDefs[btr.Name] = attrs;
                            added++;
                        }
                    }
                }
                tr.Commit();
            }
            return added;
        }

        private string GetSelectedTitleBlockName()
        {
            string sel = CmbTitleBlock?.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(sel) || string.Equals(sel, BuiltInTitleBlockLabel, StringComparison.Ordinal))
                return string.Empty;
            return sel;
        }

        private static string BuildTitleBlockAttrKey(string blockName, string tag)
            => $"Drawing.TitleBlockAttr.{blockName}.{tag}";

        private void OnTitleBlockSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_initializingTitleBlocks) return;
            RebuildTitleBlockAttributeForm();
        }

        private void RebuildTitleBlockAttributeForm()
        {
            if (BuiltInTitleBlockPanel == null || DynamicTitleBlockGrid == null) return;
            _dynamicAttrBoxes.Clear();
            DynamicTitleBlockGrid.Children.Clear();
            DynamicTitleBlockGrid.RowDefinitions.Clear();
            DynamicTitleBlockGrid.ColumnDefinitions.Clear();

            string blockName = GetSelectedTitleBlockName();
            if (string.IsNullOrEmpty(blockName) || !_titleBlockDefs.TryGetValue(blockName, out var attrs) || attrs.Count == 0)
            {
                BuiltInTitleBlockPanel.Visibility = System.Windows.Visibility.Visible;
                if (DynamicTitleBlockContainer != null)
                    DynamicTitleBlockContainer.Visibility = System.Windows.Visibility.Collapsed;
                return;
            }

            BuiltInTitleBlockPanel.Visibility = System.Windows.Visibility.Collapsed;
            if (DynamicTitleBlockContainer != null)
                DynamicTitleBlockContainer.Visibility = System.Windows.Visibility.Visible;

            // 两列动态表单（每行 2 个属性输入框）
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            DynamicTitleBlockGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int rows = (attrs.Count + 1) / 2;
            for (int r = 0; r < rows; r++)
            {
                if (r > 0)
                    DynamicTitleBlockGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
                DynamicTitleBlockGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (int i = 0; i < attrs.Count; i++)
            {
                TitleBlockAttrDefInfo attr = attrs[i];
                int gridRow = (i / 2) * 2;
                int colOffset = (i % 2) * 4;

                var lbl = new TextBlock
                {
                    Text = attr.Prompt + "：",
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = $"属性标记: {attr.Tag}"
                };
                Grid.SetRow(lbl, gridRow);
                Grid.SetColumn(lbl, colOffset);
                DynamicTitleBlockGrid.Children.Add(lbl);

                string savedVal = UserSettings.GetString(BuildTitleBlockAttrKey(blockName, attr.Tag), null);
                var box = new TextBox
                {
                    Text = savedVal ?? attr.DefaultValue,
                    ToolTip = $"属性标记: {attr.Tag}（默认: {attr.DefaultValue}）"
                };
                Grid.SetRow(box, gridRow);
                Grid.SetColumn(box, colOffset + 2);
                DynamicTitleBlockGrid.Children.Add(box);

                _dynamicAttrBoxes[attr.Tag] = box;
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
