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
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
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

            try
            {
                string filePath = PickOpenDslFile("选择要执行的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                PrintValidationSummary(ed, filePath, report, plan);

                if (!report.CanExecute || plan == null)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 工程门禁未通过（strict 模式存在 Fail 项），已阻止建模。\n");
                    return;
                }

                DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json);
                if (exec.Success)
                {
                    ed.WriteMessage(
                        $"\n[SteelStructureSuite] DSL 建模完成：执行指令 {exec.ExecutedOpCount} 条，" +
                        $"轴网 {exec.CreatedGridCount} 套、轴网联动构件 {exec.CreatedGridMemberCount} 个、" +
                        $"参数化构件 {exec.CreatedStructureCount} 个、深化节点 {exec.CreatedConnectionCount} 个、" +
                        $"编组 {exec.AssignedGroupCount} 组（共生成图元 {exec.CreatedEntityCount} 个）。\n" +
                        $"[SteelStructureSuite] 溯源已写入 NOD/{DslCommandNames.NodTraceDictionaryName}（PlanId={exec.PlanId}，SHA256={exec.DslSha256.Substring(0, 12)}...）。\n");
                }
                else
                {
                    ed.WriteMessage(
                        $"\n[SteelStructureSuite] DSL 建模失败（Op={exec.FailedOpId}）：{exec.ErrorMessage}\n" +
                        $"[SteelStructureSuite] 原子回滚状态：{(exec.RolledBack ? "已完整回滚" : "回滚存在异常")}。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Apply, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.Apply} 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod(DslCommandNames.CheckGeometry, CommandFlags.Modal)]
        public void CheckGeometryDsl() => RunGeometryDsl(false);

        [CommandMethod(DslCommandNames.ApplyGeometry, CommandFlags.Modal)]
        public void ApplyGeometryDsl() => RunGeometryDsl(true);

        /// <summary>打开一个 DSL，使用文件定义的绝对世界坐标与方向直接建立几何，不拾点或自动工程校核。</summary>
        [CommandMethod(DslCommandNames.Build, CommandFlags.Modal)]
        public void BuildDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            try
            {
                string filePath = PickOpenDslFile("选择要直接创建的 SteelStructureDSL 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;
                string json = File.ReadAllText(filePath, Encoding.UTF8);
                var report = DslGeometryGate.DryRun(json, out var plan);
                PrintValidationSummary(ed, filePath, report, plan);
                if (!report.CanExecuteGeometry || plan == null)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 几何预检未通过，未创建任何图元。\n");
                    return;
                }

                // For a supported parameter recipe, direct creation also preserves
                // the whole assembly's editable dimensions and member identity.
                if (filePath.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase))
                {
                    var recipePath = DslAssemblyParameters.SidecarPath(filePath);
                    if (File.Exists(recipePath))
                    {
                        var recipe = File.ReadAllText(recipePath, Encoding.UTF8);
                        using (doc.LockDocument())
                            DslParametricAssemblyCad.Place(doc.Database, json, recipe, null, Point3d.Origin, 0.0);
                        ed.Regen();
                        ed.WriteMessage("\n[SteelStructureSuite] 已按 DSL 绝对位置创建整体，可使用 SS_DSL_EDIT_PARAMETRIC 编辑尺寸与截面及受支持的重复数量。声明接口仅完成包围盒分离筛选，原生实际贴合待核验。未经工程校核。\n");
                        return;
                    }
                }

                // The file already specifies absolute world positions and orientations.
                // Do not offset or rotate them a second time, or prompt for a placement transform.
                var exec = DslCadExecutor.Execute(doc, plan, json, transform: null);
                ed.WriteMessage(exec.Success
                    ? $"\n[SteelStructureSuite] 已创建 {exec.CreatedStructureCount} 个构件、{exec.CreatedEntityCount} 个图元（未经工程校核）。\n"
                    : $"\n[SteelStructureSuite] 创建失败（Op={exec.FailedOpId}）：{exec.ErrorMessage}（回滚：{(exec.RolledBack ? "完成" : "异常")}）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Build, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] {DslCommandNames.Build} 执行异常：{ex.Message}\n");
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
                string json=File.ReadAllText(file,Encoding.UTF8);
                var report=DslGeometryGate.DryRun(json,out var plan);
                PrintValidationSummary(ed,file,report,plan);
                if(!report.CanExecuteGeometry||plan==null||!apply)return;
                var confirm=new PromptKeywordOptions("\n仅建立几何，未执行任何荷载、承载力或结构规范审查。继续 [Yes/No] <No>: ","Yes No"){AllowNone=true};
                var selected=ed.GetKeywords(confirm);
                if(selected.Status!=PromptStatus.OK||!string.Equals(selected.StringResult,"Yes",StringComparison.OrdinalIgnoreCase))return;
                var exec=DslCadExecutor.Execute(doc,plan,json);
                ed.WriteMessage(exec.Success
                    ? $"\n[SteelStructureSuite] 已创建 {exec.CreatedStructureCount} 个未经工程校核的几何构件；图纸和溯源已标记，待独立审查。\n"
                    : $"\n[SteelStructureSuite] 几何建模失败：{exec.ErrorMessage}（回滚：{exec.RolledBack}）。\n");
            }
            catch(System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands.Geometry",ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 几何命令异常：{ex.Message}\n");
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

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                PrintValidationSummary(ed, filePath, report, plan);
                ed.WriteMessage("\n[SteelStructureSuite] Dry-Run 预检完成（未修改当前图形）。\n");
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
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.Library} 执行异常：{ex.Message}\n");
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
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.Place} 执行异常：{ex.Message}\n");
            }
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
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            ModelingExecutionPlan plan;
            DslValidationReport report = geometryOnly ? DslGeometryGate.DryRun(json, out plan) : DslEngineeringGate.DryRun(json, out plan);
            PrintValidationSummary(ed, filePath, report, plan);

            if (!(geometryOnly ? report.CanExecuteGeometry : report.CanExecute) || plan == null)
            {
                ed.WriteMessage(geometryOnly
                    ? "\n[SteelStructureSuite] 几何预检未通过，已阻止放置；请修正实际几何或参数。\n"
                    : "\n[SteelStructureSuite] 工程门禁未通过，已阻止工程放置。若仅需真实几何，请使用图库的“放置”或 SS_DSL_APPLY_GEOMETRY 单独核验。\n");
                return;
            }

            if (geometryOnly)
                ed.WriteMessage("\n[SteelStructureSuite] 几何预检通过，未计算工程承载力。\n");
            PromptPointResult ptRes = ed.GetPoint("\n请指定插入基点: ");
            if (ptRes.Status != PromptStatus.OK) return;

            var angOpt = new PromptAngleOptions("\n请指定旋转角 (度) <0>: ")
            {
                BasePoint = ptRes.Value,
                UseBasePoint = true,
                AllowNone = true,
                DefaultValue = 0.0
            };
            PromptDoubleResult angRes = ed.GetAngle(angOpt);
            if (angRes.Status != PromptStatus.OK && angRes.Status != PromptStatus.None) return;
            double rotRad = angRes.Status == PromptStatus.OK ? angRes.Value : 0.0;

            var transform = new DslPlacementTransform
            {
                BaseOriginX = ptRes.Value.X,
                BaseOriginY = ptRes.Value.Y,
                BaseOriginZ = ptRes.Value.Z,
                BaseRotationRad = rotRad,
                AssignGroups = assignGroups,
                AutoUniqueTag = true
            };

            DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json, transform);
            if (exec.Success)
            {
                string grpText = assignGroups ? $"编组 {exec.AssignedGroupCount} 组" : "散件模式（未编组）";
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] DSL 放置完成（{grpText}，{(geometryOnly ? "未经工程校核" : "工程门禁已执行")}）：构件 {exec.CreatedStructureCount} 个、节点 {exec.CreatedConnectionCount} 个、轴网 {exec.CreatedGridCount} 套（共 {exec.CreatedEntityCount} 个图元）。\n");
            }
            else
            {
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] DSL 放置失败（Op={exec.FailedOpId}）：{exec.ErrorMessage}（回滚：{(exec.RolledBack ? "完成" : "异常")}）\n");
            }
        }

        private static string PickOpenDslFile(string title)
        {
            var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = "SteelStructureDSL JSON (*.json)|*.json|所有文件 (*.*)|*.*",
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
                    DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                    gateOk = report.CanExecute && report.FailCount == 0 && plan != null;

                    if (plan != null && report.CanExecute)
                    {
                        var transform = new DslPlacementTransform
                        {
                            AssignGroups = true,
                            AutoUniqueTag = true,
                            UniqueSuffix = $"V{idx:D2}"
                        };
                        DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json, transform);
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

        private static void PrintValidationSummary(
            Editor ed,
            string filePath,
            DslValidationReport report,
            ModelingExecutionPlan plan)
        {
            ed.WriteMessage(
                $"\n[SteelStructureSuite] DSL 文件：{filePath}\n" +
                $"  策略模式：{report.PolicyMode} | 工程门禁可执行：{(report.CanExecute ? "是" : "否")} | 几何入口可执行：{(report.CanExecuteGeometry ? "是" : "否")} | 工程审查：{report.EngineeringReviewStatus} | " +
                $"Pass={report.PassCount}, Warning={report.WarningCount}, Fail={report.FailCount} | " +
                $"IR 指令数={(plan?.Operations.Count ?? 0)}\n");

            for (int i = 0; i < report.Diagnostics.Count; i++)
            {
                var d = report.Diagnostics[i];
                ed.WriteMessage($"  [{d.Severity}] {d.Code} ({d.Path}): {d.Message}\n");
            }

            foreach (var nr in report.NodeResults)
            {
                var nonPass = nr.Findings.Where(f => f.Severity != CheckSeverity.Pass).ToList();
                if (nonPass.Count == 0) continue;
                ed.WriteMessage($"  节点 {nr.NodeId}（{nr.TypeName}）状态={nr.Status}：\n");
                for (int i = 0; i < nonPass.Count; i++)
                {
                    var f = nonPass[i];
                    ed.WriteMessage($"    - [{f.Severity}] {f.FindingId} {f.Title}：{f.ActualValue}（要求：{f.RequiredValue}）\n");
                }
            }
        }
    }
}
