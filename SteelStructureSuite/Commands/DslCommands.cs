using System;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DslCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// AI 建模 DSL 命令入口（Phase 2）：
    /// - SS_DSL_APPLY：选择 DSL JSON 文件 → 解析与工程门禁 → 原子事务执行建模
    /// - SS_DSL_DRYRUN：仅执行解析、语义校验与工程规范门禁，不修改图形
    /// - SS_DSL_EXPORT_CAP：导出最新能力清单与 JSON Schema 到用户选定目录
    /// </summary>
    public class DslCommands
    {
        [CommandMethod(DslCommandNames.Apply, CommandFlags.Modal)]
        public void ApplyDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            string filePath = null;
            try
            {
                filePath = PickOpenDslFile("选择要执行的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                using (var loading = DslLoadingOverlay.ShowFor("正在读取 DSL 文件…"))
                {
                    loading.Report("正在读取 DSL 文件…");
                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    loading.Report("正在执行工程校核与语义验证…");
                    DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                    if (!CheckForCreation(ed, filePath, report, plan, geometryOnly: false)) return;

                    loading.Report("正在创建三维模型…", 0, Math.Max(1, plan.Operations.Count));
                    DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json,
                        progress: (text, done, total) => loading.Report(text, done, total));
                    PrintExecutionResult(ed, exec, "DSL 建模", geometryOnly: false, warning: DslDisplayText.HasActionableWarning(report));
                }
            }
            catch (System.Exception ex)
            {
                string tag = string.IsNullOrWhiteSpace(filePath) ? "" : $"[{Path.GetFileName(filePath)}] ";
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Apply, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] {tag}DSL 建模失败：{DslDisplayText.OneLine(ex.Message)}\n");
            }
        }

        [CommandMethod(DslCommandNames.CheckGeometry, CommandFlags.Modal)]
        public void CheckGeometryDsl() => RunGeometryDsl(false);

        [CommandMethod(DslCommandNames.ApplyGeometry, CommandFlags.Modal)]
        public void ApplyGeometryDsl() => RunGeometryDsl(true);

        /// <summary>打开一个 DSL：若存在同名 .parameters.json 则弹出参数设置与交互放置/原坐标选项；否则按原坐标直接建立几何。</summary>
        [CommandMethod(DslCommandNames.Build, CommandFlags.Modal)]
        public void BuildDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            string filePath = null;
            try
            {
                filePath = PickOpenDslFile("选择要创建的 SteelStructureDSL 模型文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                // 防呆：若用户通过手动输入路径误选了 *.parameters.json 侧车文件，自动切换至同名 *.dsl.json
                if (filePath.EndsWith(".parameters.json", StringComparison.OrdinalIgnoreCase))
                {
                    string pairedDsl = filePath.Substring(0, filePath.Length - ".parameters.json".Length) + ".dsl.json";
                    if (File.Exists(pairedDsl))
                    {
                        ed.WriteMessage($"\n[SteelStructureSuite] 检测到选择了参数文件，已自动切换至对应模型：{Path.GetFileName(pairedDsl)}\n");
                        filePath = pairedDsl;
                    }
                    else
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 所选为 .parameters.json 参数侧车文件，请改选对应的 .dsl.json 模型文件。\n");
                        return;
                    }
                }

                // 若存在配对的 .parameters.json，优先拉起 DslParameterDialog（支持预设、局部改参、交互拾点/原坐标放置）
                if (filePath.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase))
                {
                    var recipePath = DslAssemblyParameters.SidecarPath(filePath);
                    if (File.Exists(recipePath))
                    {
                        DslParametricAssemblyCommands.PlaceInteractive(doc, ed, filePath, allowOriginalOrigin: true);
                        return;
                    }
                }

                using (var loading = DslLoadingOverlay.ShowFor("正在读取 DSL 文件…"))
                {
                    loading.Report("正在读取 DSL 文件…");
                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    loading.Report("正在执行几何预检…");
                    var report = DslGeometryGate.DryRun(json, out var plan, text => loading.Report(text));
                    if (!CheckForCreation(ed, filePath, report, plan, geometryOnly: true)) return;

                    // The file already specifies absolute world positions and orientations.
                    // Do not offset or rotate them a second time, or prompt for a placement transform.
                    // 碰撞仅告警不回滚：避免微小贴合/弦差导致整座模型整体回滚。
                    loading.Report("正在创建三维模型…", 0, Math.Max(1, plan.Operations.Count));
                    var exec = DslCadExecutor.Execute(doc, plan, json, transform: null, collisionWarnOnly: true,
                        progress: (text, done, total) => loading.Report(text, done, total));
                    PrintExecutionResult(ed, exec, "DSL 创建", geometryOnly: true, warning: DslDisplayText.HasActionableWarning(report));
                }
            }
            catch (System.Exception ex)
            {
                string tag = string.IsNullOrWhiteSpace(filePath) ? "" : $"[{Path.GetFileName(filePath)}] ";
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Build, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] {tag}DSL 创建失败：{DslDisplayText.OneLine(ex.Message)}\n");
            }
        }

        private static void RunGeometryDsl(bool apply)
        {
            Document doc=Application.DocumentManager.MdiActiveDocument;
            if(doc==null)return;
            Editor ed=doc.Editor;
            try
            {
                string file=PickOpenDslFile(apply?"选择真实图纸 DSL（几何建模，未经工程校核）":"选择 DSL 几何预检");
                if(string.IsNullOrWhiteSpace(file))return;
                DslValidationReport report;
                ModelingExecutionPlan plan;
                string json;
                using (var loading = DslLoadingOverlay.ShowFor("正在读取 DSL 文件…"))
                {
                    loading.Report("正在读取 DSL 文件…");
                    json=File.ReadAllText(file,Encoding.UTF8);
                    loading.Report("正在执行几何预检…");
                    report=DslGeometryGate.DryRun(json,out plan, text => loading.Report(text));
                }
                if (!apply)
                {
                    PrintValidationSummary(ed, file, report, plan);
                    return;
                }
                if (!CheckForCreation(ed, file, report, plan, geometryOnly: true)) return;
                var confirm=new PromptKeywordOptions("\n仅建立几何，未执行任何荷载、承载力或结构规范审查。继续 [Yes/No] <No>: ","Yes No"){AllowNone=true};
                var selected=ed.GetKeywords(confirm);
                if(selected.Status!=PromptStatus.OK||!string.Equals(selected.StringResult,"Yes",StringComparison.OrdinalIgnoreCase))return;
                using (var loading = DslLoadingOverlay.ShowFor("正在创建三维模型…"))
                {
                    var exec=DslCadExecutor.Execute(doc,plan,json, collisionWarnOnly:true,
                        progress: (text, done, total) => loading.Report(text, done, total));
                    PrintExecutionResult(ed, exec, "几何创建", geometryOnly: true, warning: DslDisplayText.HasActionableWarning(report));
                }
            }
            catch(System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands.Geometry",ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 几何操作失败：{DslDisplayText.OneLine(ex.Message)}\n");
            }
        }

        [CommandMethod(DslCommandNames.DryRun, CommandFlags.Modal)]
        public void DryRunDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string filePath = PickOpenDslFile("选择要预检（Dry-Run）的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                using (var loading = DslLoadingOverlay.ShowFor("正在读取 DSL 文件…"))
                {
                    loading.Report("正在读取 DSL 文件…");
                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    loading.Report("正在执行工程校核与语义验证…");
                    DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                    PrintValidationSummary(ed, filePath, report, plan);
                    ed.WriteMessage("\n[SteelStructureSuite] Dry-Run 预检完成（未修改当前图形）。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.DryRun, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.DryRun} 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod(DslCommandNames.ExportCapability, CommandFlags.Modal)]
        public void ExportDslCapabilityCatalog()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string outputDir = PickExportDirectory();
                if (string.IsNullOrWhiteSpace(outputDir)) return;

                DslCatalogExportSummary summary = DslCapabilityCatalogExporter.ExportAllToDirectory(outputDir);
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] DSL 能力清单导出完成：{outputDir}\n" +
                    $"  - capability-index.json（构件 {summary.StructureCount} 类 / 节点 {summary.ConnectionCount} 类）\n" +
                    $"  - catalog-sections.compact.json（型钢截面 {summary.SectionCount} 条）\n" +
                    $"  - catalog-bolts.compact.json（标准螺栓 {summary.BoltCount} 条）\n" +
                    $"  - dsl-v1.0.schema.json（JSON Schema Draft 2020-12）\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.ExportCapability, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.ExportCapability} 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>打开分类 DSL 扩展构件库浏览窗口，选中后独立几何预检、交互选点/旋转放置；不自动工程验算。</summary>
        [CommandMethod(DslCommandNames.Library, CommandFlags.Modal)]
        public void OpenDslLibrary()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                var win = new DslLibraryWindow();
                bool? ok = UserSettings.ShowModalWindowOnAutoCad(win);
                if (ok != true || win.SelectedEntry == null)
                    return;

                // The gallery is solely for geometry placement. Structural verification
                // remains an explicit separate command using actual design inputs.
                PlaceDslFileInteractive(doc, ed, win.SelectedEntry.FilePath, assignGroups:false, geometryOnly:true);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Library, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] DSL 放置失败：{DslDisplayText.OneLine(ex.Message)}\n");
            }
        }

        /// <summary>选择任意 DSL JSON 文件，交互式拾取插入点与旋转角并选择散件/编组放置。</summary>
        [CommandMethod(DslCommandNames.Place, CommandFlags.Modal)]
        public void PlaceDslInteractive()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string filePath = PickOpenDslFile("选择要放置的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                var modeOpt = new PromptKeywordOptions("\n放置模式 [散件(S)/编组(G)] <S>: ", "Scatter Group")
                {
                    AllowNone = true
                };
                PromptResult modeRes = ed.GetKeywords(modeOpt);
                if (modeRes.Status != PromptStatus.OK && modeRes.Status != PromptStatus.None) return;
                bool assignGroups = string.Equals(modeRes.StringResult, "Group", StringComparison.OrdinalIgnoreCase);

                PlaceDslFileInteractive(doc, ed, filePath, assignGroups);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Place, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] DSL 放置失败：{DslDisplayText.OneLine(ex.Message)}\n");
            }
        }

        /// <summary>True when every structure declares mode="world" with 3 explicit origin coordinates.</summary>
        private static bool IsExplicitAbsoluteWorldDsl(string json)
        {
            var parsed = DslDocumentParser.Parse(json);
            if (!parsed.IsSuccess || parsed.Document?.Structures == null || parsed.Document.Structures.Count == 0)
                return false;
            return parsed.Document.Structures.All(s =>
                s?.Placement != null &&
                string.Equals(s.Placement.Mode ?? "world", "world", StringComparison.OrdinalIgnoreCase) &&
                s.Placement.Origin != null && s.Placement.Origin.Count == 3);
        }

        private static void PlaceDslFileInteractive(Document doc, Editor ed, string filePath, bool assignGroups, bool geometryOnly = false)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                ed.WriteMessage("\n[SteelStructureSuite] DSL 文件不存在。\n");
                return;
            }

            if (geometryOnly && filePath.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(DslAssemblyParameters.SidecarPath(filePath)))
            {
                DslParametricAssemblyCommands.PlaceInteractive(doc, ed, filePath);
                return;
            }
            string json;
            ModelingExecutionPlan plan;
            DslValidationReport report;
            using (var loading = DslLoadingOverlay.ShowFor("正在读取 DSL 文件…"))
            {
                loading.Report("正在读取 DSL 文件…");
                json = File.ReadAllText(filePath, Encoding.UTF8);
                loading.Report("正在执行 DSL 预检…");
                report = geometryOnly
                    ? DslGeometryGate.DryRun(json, out plan, text => loading.Report(text))
                    : DslEngineeringGate.DryRun(json, out plan);
            }
            if (!CheckForCreation(ed, filePath, report, plan, geometryOnly)) return;

            // 智能分流：非参数化且全部显式声明绝对世界坐标的 DSL 直接按源坐标生成，不再提示选点/转角。
            bool hasAbsoluteWorldCoords = IsExplicitAbsoluteWorldDsl(json);
            if (hasAbsoluteWorldCoords && geometryOnly)
            {
                using (var loading = DslLoadingOverlay.ShowFor("正在创建三维模型…"))
                {
                    var execDirect = DslCadExecutor.Execute(doc, plan, json, transform: null, collisionWarnOnly: true,
                        progress: (text, done, total) => loading.Report(text, done, total));
                    PrintExecutionResult(ed, execDirect, "DSL 创建", geometryOnly: true, warning: DslDisplayText.HasActionableWarning(report));
                }
                return;
            }

            // 使用单线预览 DrawJig 动态拾取插入基点与旋转角（支持 R 旋转 90°、E 指定标高）。
            string displayName = Path.GetFileNameWithoutExtension(filePath).Replace(".dsl", string.Empty);
            var jig = new DslPlacementJig(plan, displayName);
            PromptResult dragRes = ed.Drag(jig);
            if (dragRes.Status != PromptStatus.OK) return;

            var transform = new DslPlacementTransform
            {
                BaseOriginX = jig.PickedOrigin.X,
                BaseOriginY = jig.PickedOrigin.Y,
                BaseOriginZ = jig.PickedOrigin.Z,
                BaseRotationRad = jig.RotationRad,
                AssignGroups = assignGroups,
                AutoUniqueTag = true
            };

            using (var loading = DslLoadingOverlay.ShowFor("正在创建三维模型…"))
            {
                DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json, transform,
                    progress: (text, done, total) => loading.Report(text, done, total));
                PrintExecutionResult(ed, exec, "DSL 放置", geometryOnly, warning: DslDisplayText.HasActionableWarning(report));
            }
        }

        private static string PickOpenDslFile(string title)
        {
            var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = "DSL 模型 (*.dsl.json)|*.dsl.json",
                CheckFileExists = true,
                Multiselect = false
            };
            using (SteelStructureSuite.Services.Settings.UserSettings.BeginHostModalScope())
                return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        private static string PickExportDirectory()
        {
            var dlg = new SaveFileDialog
            {
                Title = "选择能力清单导出目录（保存至所选文件夹）",
                Filter = "DSL 能力索引 (capability-index.json)|*.json",
                FileName = "capability-index.json",
                OverwritePrompt = false
            };
            using (SteelStructureSuite.Services.Settings.UserSettings.BeginHostModalScope())
                return dlg.ShowDialog() == true ? Path.GetDirectoryName(dlg.FileName) : null;
        }

        /// <summary>
        /// 供 tools/Verify-DslLibrary.ps1 脚本逐份驱动的无弹窗 DSL 自动建模验收步骤：
        /// 从环境变量 SS_DSL_VERIFY_OUT 读取队列与索引，清空模型空间后执行校验与建模，
        /// 并向 dsl_verify_results.tsv 追加一行包络尺寸与执行结果记录。
        /// </summary>
        [CommandMethod(DslCommandNames.VerifyStep, CommandFlags.Modal | CommandFlags.Session)]
        public void VerifyDslStep()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            string outDir = Environment.GetEnvironmentVariable("SS_DSL_VERIFY_OUT");
            if (string.IsNullOrWhiteSpace(outDir))
                outDir = Path.Combine(AppContext.BaseDirectory, "_gallery", "dsl_verify");
            Directory.CreateDirectory(outDir);

            string listPath = Path.Combine(outDir, "dsl_verify_list.txt");
            string indexPath = Path.Combine(outDir, "dsl_verify_index.txt");
            string resultPath = Path.Combine(outDir, "dsl_verify_results.tsv");

            if (!File.Exists(listPath))
            {
                ed.WriteMessage($"\n[SteelStructureSuite] 未找到 DSL 验证队列：{listPath}\n");
                return;
            }

            string[] files = File.ReadAllLines(listPath, Encoding.UTF8)
                .Select(l => l.Trim())
                .Where(l => !string.IsNullOrEmpty(l))
                .ToArray();

            int idx = 0;
            if (File.Exists(indexPath))
                int.TryParse(File.ReadAllText(indexPath, Encoding.UTF8).Trim(), out idx);
            File.WriteAllText(indexPath, (idx + 1).ToString(), Encoding.UTF8);

            if (idx < 0 || idx >= files.Length) return;

            string filePath = files[idx];
            bool gateOk = false;
            bool execOk = false;
            int grids = 0, structs = 0, conns = 0, entities = 0;
            double minX = 0, minY = 0, minZ = 0, maxX = 0, maxY = 0, maxZ = 0;
            string errorMsg = string.Empty;

            try
            {
                ClearModelSpaceForVerify(doc);

                if (!File.Exists(filePath))
                {
                    errorMsg = "文件不存在";
                }
                else
                {
                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    DslValidationReport report = DslGeometryGate.DryRun(json, out ModelingExecutionPlan plan);
                    gateOk = report.CanExecuteGeometry && plan != null;

                    if (plan != null && report.CanExecuteGeometry)
                    {
                        var transform = new DslPlacementTransform
                        {
                            AssignGroups = true,
                            AutoUniqueTag = true,
                            UniqueSuffix = $"V{idx:D2}"
                        };
                        DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json, transform, collisionWarnOnly: true);
                        execOk = exec.Success;
                        grids = exec.CreatedGridCount;
                        structs = exec.CreatedStructureCount;
                        conns = exec.CreatedConnectionCount;
                        entities = exec.CreatedEntityCount;
                        if (!exec.Success)
                            errorMsg = exec.ErrorMessage ?? "建模失败";
                    }
                    else
                    {
                        var failMsgs = report.Diagnostics
                            .Where(d => d.Severity == CheckSeverity.Fail)
                            .Select(d => $"{d.Code}:{d.Message}")
                            .Concat(report.NodeResults.SelectMany(r => r.Findings)
                                .Where(f => f.Severity == CheckSeverity.Fail)
                                .Select(f => $"{f.FindingId}:{f.Title}"))
                            .Take(4);
                        errorMsg = string.Join(" | ", failMsgs);
                    }

                    TryComputeModelSpaceExtents(doc.Database, out bool hasExt,
                        out minX, out minY, out minZ, out maxX, out maxY, out maxZ);
                    if (!hasExt && execOk && entities > 0)
                        errorMsg = "建模完成但未能读取模型空间三维包围盒";
                }
            }
            catch (System.Exception ex)
            {
                errorMsg = ex.Message;
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.VerifyStep, ex);
            }

            double dx = Math.Max(0.0, maxX - minX);
            double dy = Math.Max(0.0, maxY - minY);
            double dz = Math.Max(0.0, maxZ - minZ);
            string safeErr = (errorMsg ?? string.Empty).Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");

            if (!File.Exists(resultPath))
            {
                File.WriteAllText(resultPath,
                    "Index\tFilePath\tGateOk\tExecOk\tGrids\tStructures\tConnections\tEntities\tMinX\tMinY\tMinZ\tMaxX\tMaxY\tMaxZ\tSizeX\tSizeY\tSizeZ\tError\r\n",
                    new UTF8Encoding(true));
            }
            string row = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8:0.0}\t{9:0.0}\t{10:0.0}\t{11:0.0}\t{12:0.0}\t{13:0.0}\t{14:0.0}\t{15:0.0}\t{16:0.0}\t{17}\r\n",
                idx, filePath, gateOk ? "1" : "0", execOk ? "1" : "0",
                grids, structs, conns, entities,
                minX, minY, minZ, maxX, maxY, maxZ, dx, dy, dz, safeErr);
            File.AppendAllText(resultPath, row, new UTF8Encoding(true));

            ed.WriteMessage($"\n[SteelStructureSuite] DSL 验收 [{idx + 1}/{files.Length}] {Path.GetFileName(filePath)}: Gate={gateOk}, Exec={execOk}, Entities={entities}, Size={dx:0}x{dy:0}x{dz:0}mm\n");
        }

        private static void ClearModelSpaceForVerify(Document doc)
        {
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForWrite, false, true) as Entity;
                    if (ent != null) ent.Erase(true);
                }
                tr.Commit();
            }
        }

        private static void TryComputeModelSpaceExtents(
            Database db,
            out bool hasExt,
            out double minX, out double minY, out double minZ,
            out double maxX, out double maxY, out double maxZ)
        {
            hasExt = false;
            minX = minY = minZ = 0;
            maxX = maxY = maxZ = 0;
            Extents3d acc = default(Extents3d);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;
                    try
                    {
                        Extents3d ex = ent.GeometricExtents;
                        if (double.IsNaN(ex.MinPoint.X) || double.IsNaN(ex.MaxPoint.X) ||
                            double.IsInfinity(ex.MinPoint.X) || double.IsInfinity(ex.MaxPoint.X))
                            continue;
                        if (!hasExt)
                        {
                            acc = ex;
                            hasExt = true;
                        }
                        else
                        {
                            acc.AddExtents(ex);
                        }
                    }
                    catch
                    {
                        // 忽略无有效包围盒的辅助图元（如空文字或退化点）
                    }
                }
                tr.Commit();
            }

            if (hasExt)
            {
                minX = acc.MinPoint.X; minY = acc.MinPoint.Y; minZ = acc.MinPoint.Z;
                maxX = acc.MaxPoint.X; maxY = acc.MaxPoint.Y; maxZ = acc.MaxPoint.Z;
            }
        }

        private static bool CheckForCreation(Editor ed, string filePath, DslValidationReport report,
            ModelingExecutionPlan plan, bool geometryOnly)
        {
            bool allowed = (geometryOnly ? report.CanExecuteGeometry : report.CanExecute) && plan != null;
            // Detailed diagnostic history stays in the log, not the interactive command window.
            if (!allowed || DslDisplayText.HasActionableWarning(report))
                PluginDiagnosticsLog.LogWarning("DslCommands.Validation", DslDisplayText.ValidationDetails(filePath, report, plan));
            if (!allowed)
                ed.WriteMessage("\n[SteelStructureSuite] " + DslDisplayText.FailureSummary(report, geometryOnly) + "\n");
            return allowed;
        }

        private static void PrintExecutionResult(Editor ed, DslExecutionResult result, string action, bool geometryOnly, bool warning)
        {
            if (!result.Success)
                PluginDiagnosticsLog.LogWarning("DslCommands.Execution", $"Op={result.FailedOpId}; RolledBack={result.RolledBack}; {result.ErrorMessage}");
            if (result.Warnings != null && result.Warnings.Count > 0)
                PluginDiagnosticsLog.LogWarning("DslCommands.Warnings", string.Join(" | ", result.Warnings.Take(10)));
            string warningSuffix = result.Warnings != null && result.Warnings.Count > 0
                ? $" 碰撞/几何告警 {result.Warnings.Count} 条（仅告警未回滚）。"
                : string.Empty;
            ed.WriteMessage("\n[SteelStructureSuite] " + DslDisplayText.ExecutionSummary(result, action, geometryOnly) + (result.Success && warning ? " 有警告，详见诊断日志。" : "") + warningSuffix + "\n");
        }

        private static void PrintValidationSummary(Editor ed, string filePath, DslValidationReport report, ModelingExecutionPlan plan)
        {
            ed.WriteMessage("\n" + DslDisplayText.ValidationDetails(filePath, report, plan));
        }
    }
}
