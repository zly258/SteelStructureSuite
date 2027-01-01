using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
using SteelStructureSuite.Services.Modeling;
using Exception = System.Exception;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DslBatchTestCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>Batch native CAD execution of component/connection DSL JSON files. No CLI,
    /// default-parameter substitutes, nor model-space writes to the current drawing.</summary>
    public sealed class DslBatchTestCommands
    {
        private const int PairBudget = 2000;
        private const double VolumeTolerance = 0.001;
        private static bool _running;

        [CommandMethod("SS_DSL_BATCH_TEST", CommandFlags.Modal)]
        public static void Run() => RunMode(false);

        [CommandMethod("SS_DSL_BATCH_GEOMETRY_TEST", CommandFlags.Modal)]
        public static void RunGeometry() => RunMode(true);

        /// <summary>手动批量测试入口：弹出 UI 选择 DSL 目录与结果目录，支持实时进度、导出所有 PNG 与错误日志。</summary>
        [CommandMethod("SS_DSL_MANUAL_BATCH_TEST", CommandFlags.Modal)]
        public static void RunManualUi()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null || _running) return;
            var dlg = new SteelStructureSuite.Views.DslBatchTestWindow(doc.Editor);
            SteelStructureSuite.Services.Settings.UserSettings.ShowModalWindowOnAutoCad(dlg);
        }

        private static void RunMode(bool geometryOnly)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null || _running) return;
            Editor ed = doc.Editor;
            string source = null;
            string envSource = Environment.GetEnvironmentVariable("SSS_DSL_BATCH_TEST_DIR");
            if (!string.IsNullOrWhiteSpace(envSource))
            {
                source = Path.GetFullPath(envSource.Trim().Trim('"'));
                if (!Directory.Exists(source))
                {
                    ed.WriteMessage($"\n[DSL 批量测试] 环境变量 SSS_DSL_BATCH_TEST_DIR 指向的目录不存在：{source}");
                    return;
                }
            }
            else
            {
                using (var folder = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择包含原生构件 DSL JSON 文件的目录（含子目录）",
                    ShowNewFolderButton = false
                })
                {
                    if (folder.ShowDialog(SteelStructureSuite.Services.Settings.UserSettings.GetWin32Owner()) != System.Windows.Forms.DialogResult.OK) return;
                    source = Path.GetFullPath(folder.SelectedPath);
                }
            }
            string parent = Path.GetDirectoryName(source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            // Use a sibling output directory; report JSON files cannot accidentally become
            // input during a later scan of the chosen DSL directory.
            if (string.IsNullOrEmpty(parent))
            { ed.WriteMessage("\n[DSL 批量测试] 请选择普通 DSL 文件夹，而非磁盘根目录。"); return; }
            string envRoot = Environment.GetEnvironmentVariable("SSS_DSL_BATCH_TEST_OUT");
            string root = !string.IsNullOrWhiteSpace(envRoot)
                ? Path.GetFullPath(envRoot.Trim().Trim('"'))
                : Path.Combine(parent, "DslNativeTest_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) +
                    "_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            RunTests(ed, source, root, geometryOnly);
        }

        internal static void RunTests(
            Editor ed,
            string source,
            string root,
            bool geometryOnly,
            Action<int, int, string, string, string> progressCallback = null,
            bool savePng = false,
            Func<bool> cancelRequested = null)
        {
            bool oldStrict = SectionCatalogService.ThrowOnMissingSection;
            var oldBuildWarnings = SteelStructureBuilder.LastBuildWarnings.ToArray();
            var oldZoneWarnings = ZoneAssemblyBuilder.LastBuildWarnings.ToArray();
            var reports = new List<CaseReport>();
            var errorLogLines = new List<string>();
            _running = true;
            try
            {
                string prefix = source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                string[] dslOnly = Directory.GetFiles(source, "*.dsl.json", SearchOption.AllDirectories)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
                string[] files = dslOnly.Length > 0
                    ? dslOnly
                    : Directory.GetFiles(source, "*.json", SearchOption.AllDirectories)
                        .Where(f => !f.EndsWith(".parameters.json", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
                if (files.Length == 0)
                { ed.WriteMessage("\n[DSL 批量测试] 未找到 .dsl.json 文件。"); return; }
                Directory.CreateDirectory(Path.Combine(root, "dwg"));
                Directory.CreateDirectory(Path.Combine(root, "reports"));
                if (savePng) Directory.CreateDirectory(Path.Combine(root, "png"));
                WriteSummary(root, files.Length, reports);
                SectionCatalogService.ThrowOnMissingSection = true;
                for (int i = 0; i < files.Length; i++)
                {
                    if (cancelRequested != null && cancelRequested())
                    {
                        ed.WriteMessage("\n[DSL 批量测试] 用户已取消。");
                        break;
                    }
                    string relative = files[i].Substring(prefix.Length).Replace('\\', '/');
                    string name = Path.GetFileNameWithoutExtension(files[i]);
                    if (name.Length > 80) name = name.Substring(0, 80);
                    string id = (i + 1).ToString("D4", CultureInfo.InvariantCulture) + "_" + name;
                    CaseReport report = ExecuteCase(files[i], relative, id, root, geometryOnly);
                    reports.Add(report);
                    WriteJson(Path.Combine(root, "reports", id + ".json"), report);
                    WriteSummary(root, files.Length, reports);

                    if (savePng)
                    {
                        TryExportPreviewPng(files[i], Path.Combine(root, "png", id + ".png"), relative);
                    }

                    string detail = report.Errors.Count > 0 ? report.Errors[0] : string.Empty;
                    if (report.Status != "pass")
                    {
                        errorLogLines.Add($"[{i + 1}/{files.Length}] [{report.Status}] {relative}");
                        foreach (var err in report.Errors) errorLogLines.Add("  ERROR: " + err);
                        foreach (var finding in report.GateFindings.Where(x => x.StartsWith("Fail:", StringComparison.OrdinalIgnoreCase)))
                            errorLogLines.Add("  GATE:  " + finding);
                    }
                    File.WriteAllLines(Path.Combine(root, "errors.log"), errorLogLines, Encoding.UTF8);

                    progressCallback?.Invoke(i + 1, files.Length, relative, report.Status, detail);
                    ed.WriteMessage($"\n[DSL 批量测试 {i + 1}/{files.Length}] {relative} => {report.Status}"
                        + (report.Errors.Count > 0 ? " | " + report.Errors[0] : string.Empty));
                }
                ed.WriteMessage($"\n[DSL 批量测试] 已完成 {reports.Count}/{files.Length}，"
                    + $"pass={reports.Count(r => r.Status == "pass")}, review={reports.Count(r => r.Status == "review")}, fail={reports.Count(r => r.Status == "fail")}。"
                    + $"\n报告目录：{root}\n未修改当前图纸；review 需人工核实，几何检查不构成工程认证。");
            }
            catch (Exception ex) { ed.WriteMessage("\n[DSL 批量测试] 中断（已完成报告保留）：" + ErrorText(ex)); }
            finally
            {
                SectionCatalogService.ThrowOnMissingSection = oldStrict;
                SteelStructureBuilder.LastBuildWarnings.Clear();
                SteelStructureBuilder.LastBuildWarnings.AddRange(oldBuildWarnings);
                ZoneAssemblyBuilder.LastBuildWarnings.Clear();
                ZoneAssemblyBuilder.LastBuildWarnings.AddRange(oldZoneWarnings);
                SectionSolidBuilder.ClearTemplateCache();
                _running = false;
            }
        }

        private static void TryExportPreviewPng(string dslPath, string pngOutPath, string title)
        {
            try
            {
                string json = File.ReadAllText(dslPath, Encoding.UTF8);
                DslGeometryGate.DryRun(json, out var plan);
                if (plan == null || plan.Operations.Count == 0) return;

                const int w = 800, h = 600;
                var ctrl = new SteelStructureSuite.Views.Controls.DslSchematicControl
                {
                    Width = w,
                    Height = h
                };
                ctrl.RenderPlan(plan, null, title);
                ctrl.Measure(new System.Windows.Size(w, h));
                ctrl.Arrange(new System.Windows.Rect(0, 0, w, h));
                ctrl.UpdateLayout();

                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(ctrl);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (var fs = new FileStream(pngOutPath, FileMode.Create, FileAccess.Write))
                    enc.Save(fs);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("[DSL 批量测试] 导出 PNG 失败: " + ex.Message);
            }
        }

        private static CaseReport ExecuteCase(string file, string relative, string id, string root, bool geometryOnly)
        {
            var report = new CaseReport { Id = id, File = relative };
            var sw = Stopwatch.StartNew();
            try
            {
                string json = File.ReadAllText(file, Encoding.UTF8);
                report.Sha256 = DslTraceSerializer.ComputeSha256Hex(json);
                // Production parser, schema semantics/hydration, compiler and engineering gate.
                // No rewrite, auto-repair, or policy weakening of the source file.
                ModelingExecutionPlan plan;
                DslValidationReport gate = geometryOnly ? DslGeometryGate.DryRun(json, out plan) : DslEngineeringGate.DryRun(json, out plan);
                report.Policy = gate.PolicyMode;
                report.EngineeringReviewStatus = gate.EngineeringReviewStatus;
                report.GatePass = gate.PassCount;
                report.GateWarning = gate.WarningCount + (plan == null ? 0 : gate.Diagnostics.Count(d => d.Severity == CheckSeverity.Warning));
                report.GateFail = gate.FailCount;
                report.PlanOps = plan?.Operations.Count ?? 0;
                report.GateFindings.AddRange(gate.Diagnostics.Select(d =>
                    $"{d.Severity}:{d.Code}:{d.Path}:{d.Message}"));
                foreach (var node in gate.NodeResults)
                    report.GateFindings.AddRange(node.Findings.Where(f => f.Severity != CheckSeverity.Pass)
                        .Select(f => $"{node.NodeId}:{f.Severity}:{f.FindingId}:{f.Title}:{f.ActualValue}:{f.RequiredValue}"));
                if (!(geometryOnly ? gate.CanExecuteGeometry : gate.CanExecute) || gate.FailCount > 0 || plan == null ||
                    gate.Diagnostics.Any(d => d.Severity == CheckSeverity.Fail))
                    throw new InvalidOperationException(geometryOnly ? "原生 DSL 几何门禁未通过。" : "原生 DSL 校验/工程门禁未通过。");
                if (!geometryOnly && (!string.Equals(plan.Policy?.Mode ?? "strict", "strict", StringComparison.OrdinalIgnoreCase) ||
                    plan.Policy?.EnforceConstructionBounds == false || plan.Policy?.EnforceEngineeringReview == false ||
                    plan.Policy?.AllowSectionFallback == true))
                    throw new InvalidOperationException("测试要求 strict 完整构造及工程复核门禁，且禁止截面回退。");

                using (var db = new Database(true, true))
                using (WorkingDatabaseScope.Use(db))
                {
                    db.Measurement = MeasurementValue.Metric;
                    db.Insunits = UnitsValue.Millimeters;
                    db.TileMode = true;
                    // The same production structure and connection operation bodies are used
                    // by the normal DSL command and the detached native regression pathway.
                    DslExecutionResult exec = DslCadExecutor.ExecuteDetachedComponentTest(db, plan, json, report.BuildWarnings);
                    report.ExecutedOps = exec.ExecutedOpCount;
                    report.CreatedStructureCount = exec.CreatedStructureCount;
                    report.CreatedConnectionCount = exec.CreatedConnectionCount;
                    report.FailedOpId = exec.FailedOpId;
                    report.EntityCount = exec.CreatedEntityCount;
                    if (!exec.Success)
                        throw new InvalidOperationException("CAD 建模失败：" + exec.ErrorMessage);
                    if (report.ExecutedOps != report.PlanOps || report.EntityCount == 0)
                        throw new InvalidOperationException("CAD 执行指令数量不完整或未生成实体。");

                    MeasureModel(db, plan, exec, report);
                    if (report.SolidCount == 0) report.Errors.Add("未生成可测量的 Solid3d 实体。");
                    if (report.Bounds != null)
                    {
                        try { SaveViews(db, report.Bounds); }
                        catch (Exception ex) { report.BuildWarnings.Add("命名视图设置失败：" + ErrorText(ex)); }
                        db.UpdateExt(true);
                        SteelHlrDrawingService.SaveDatabaseToDwg(db, Path.Combine(root, "dwg", report.Id + ".dwg"));
                        report.Dwg = "dwg/" + report.Id + ".dwg";
                    }
                }
            }
            catch (Exception ex) { report.Errors.Add(ErrorText(ex)); }
            finally
            {
                SectionSolidBuilder.ClearTemplateCache();
                SteelStructureBuilder.LastBuildWarnings.Clear();
                ZoneAssemblyBuilder.LastBuildWarnings.Clear();
                report.ElapsedMs = sw.ElapsedMilliseconds;
                report.Status = report.Errors.Count > 0 ? "fail"
                    : (geometryOnly || report.GateWarning > 0 || report.BuildWarnings.Count > 0 || report.NonSolidCount > 0 ||
                       report.InterferenceCount > 0 || report.InterferenceErrors > 0 || report.InterferenceTruncated)
                        ? "review" : "pass";
            }
            return report;
        }

        private static void MeasureModel(Database db, ModelingExecutionPlan plan, DslExecutionResult exec, CaseReport report)
        {
            var measured = new List<MeasuredSolid>();
            var clones = new List<Solid3d>();
            var bolts=new Dictionary<CreateThroughBoltOp,List<ThroughBoltStored>>();
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    var top = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
                    foreach (ObjectId id in ms)
                    {
                        if (id.IsNull || id.IsErased) continue;
                        top[id.Handle.ToString()] = id;
                        int before = measured.Count;
                        CollectSolids(tr, id, Matrix3d.Identity, id.Handle.ToString(), new HashSet<ObjectId>(),
                            measured, clones, report, 0);
                        if (measured.Count == before)
                            report.Errors.Add(id.Handle + ": 原生实体/节点块未包含有效 Solid3d。");
                    }
                    report.ModelSpaceEntityCount = top.Count;
                    if (top.Count != exec.CreatedEntityCount)
                        report.Errors.Add("原生执行器返回实体数与模型空间实际数量不一致。");
                    foreach (IModelingIrOp op in plan.Operations)
                    {
                        var handles = exec.SymbolTable.GetHandles(op.SourceNodeId);
                        if (handles.Count == 0)
                        { report.Errors.Add(op.SourceNodeId + ": 缺少实际 CAD 句柄。"); continue; }
                        foreach (string h in handles)
                        {
                            if (!top.TryGetValue(h, out ObjectId id))
                            { report.Errors.Add(op.SourceNodeId + ": 句柄不存在：" + h); continue; }
                            var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                            if (op is CreateStructureOp st &&
                                (entity == null || !SteelDataStorage.TryReadPersistedParams(tr, entity, out var saved) ||
                                 saved.StructureType != st.StructureType || saved.Tag != (st.BuildSpec.Tag ?? "ST-01") || saved.GeometryOnlyUnreviewed != plan.GeometryOnlyUnreviewed ||
                                 saved.MemberTaperEndDiameterMm != st.BuildSpec.MemberTaperEndDiameterMm ||
                                 (FoldedPlate90Geometry.IsFold(st.BuildSpec.PlateContourSerialized)&&
                                  (saved.PlateContourSerialized!=st.BuildSpec.PlateContourSerialized||saved.PlateThickness!=st.BuildSpec.PlateThicknessMm||saved.Height!=st.BuildSpec.Height)) ||
                                 (saved.MemberTaperEndDiameterMm.HasValue &&
                                  (saved.StartCutYawDeg!=(st.BuildSpec.StartCutYawDeg??0)||saved.StartCutPitchDeg!=(st.BuildSpec.StartCutPitchDeg??0)||
                                   saved.EndCutYawDeg!=(st.BuildSpec.EndCutYawDeg??0)||saved.EndCutPitchDeg!=(st.BuildSpec.EndCutPitchDeg??0)||
                                   saved.SectionRollDeg!=st.BuildSpec.SectionRollDeg))))
                                report.Errors.Add(op.SourceNodeId + ": 原生构件参数回读不一致。");
                            if (op is CreateConnectionOp cn &&
                                (entity == null || !ConnectionDataStorage.TryReadConnectionData(tr, entity, out var savedConnection) ||
                                 savedConnection.Input.ConnectionType != cn.ConnectionType))
                                report.Errors.Add(op.SourceNodeId + ": 原生节点 XRecord 回读不一致。");
                            if(op is CreateTankShellOp tankShell &&
                                (entity==null||!DslTankShellCad.TryRead(tr,entity,out var savedTankShell)||
                                DslJsonCodec.SerializeWithDataContract(savedTankShell)!=DslJsonCodec.SerializeWithDataContract(tankShell.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit tank shell source XRecord differs.");
                            if(op is CreateTankSpiralStairOp tankStair &&
                                (entity==null||!DslTankSpiralStairCad.TryRead(tr,entity,out var savedTankStair)||
                                DslJsonCodec.SerializeWithDataContract(savedTankStair)!=DslJsonCodec.SerializeWithDataContract(tankStair.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit tank spiral stair source XRecord differs.");
                            if(op is CreateTankRoofPlatformOp tankPlatform &&
                                (entity==null||!DslTankRoofPlatformCad.TryRead(tr,entity,out var savedTankPlatform)||
                                DslJsonCodec.SerializeWithDataContract(savedTankPlatform)!=DslJsonCodec.SerializeWithDataContract(tankPlatform.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit tank roof platform source XRecord differs.");
                            if(op is CreateSaddleSupportOp saddle &&
                                (entity==null||!DslSaddleSupportCad.TryRead(tr,entity,out var savedSaddle)||
                                DslJsonCodec.SerializeWithDataContract(savedSaddle)!=DslJsonCodec.SerializeWithDataContract(saddle.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit saddle support source XRecord differs.");
                            if(op is CreateEllipsoidalHeadOp head &&
                                (entity==null||!DslEllipsoidalHeadCad.TryRead(tr,entity,out var savedHead)||
                                DslJsonCodec.SerializeWithDataContract(savedHead)!=DslJsonCodec.SerializeWithDataContract(head.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit ellipsoidal head source XRecord differs.");
                            if(op is CreateSphericalCapOp cap &&
                                (entity==null||!DslSphericalCapCad.TryRead(tr,entity,out var savedCap)||
                                DslJsonCodec.SerializeWithDataContract(savedCap)!=DslJsonCodec.SerializeWithDataContract(cap.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit spherical cap source XRecord differs.");
                            if(op is CreateSphericalJointOp joint &&
                                (entity==null||!DslSphericalJointCad.TryRead(tr,entity,out var savedJoint)||
                                DslJsonCodec.SerializeWithDataContract(savedJoint)!=DslJsonCodec.SerializeWithDataContract(joint.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit spherical joint source XRecord differs.");
                            if(op is CreateClippedSteelStockOp clipped &&
                                (entity==null||!DslClippedSteelStockCad.TryRead(tr,entity,out var savedClipped)||
                                DslJsonCodec.SerializeWithDataContract(savedClipped)!=DslJsonCodec.SerializeWithDataContract(clipped.Source)))
                                report.Errors.Add(op.SourceNodeId+": clipped steel stock source XRecord differs.");
                            if(op is CreateCircularTubePathOp tube &&
                                (entity==null||!DslCircularTubePathCad.TryRead(tr,entity,out var savedTube)||
                                DslJsonCodec.SerializeWithDataContract(savedTube)!=DslJsonCodec.SerializeWithDataContract(tube.Source)))
                                report.Errors.Add(op.SourceNodeId+": circular tube path source XRecord differs.");
                            if(op is CreateWeldedGratingOp grating &&
                                (entity==null||!DslWeldedGratingCad.TryRead(tr,entity,out var savedGrating)||
                                DslJsonCodec.SerializeWithDataContract(savedGrating)!=DslJsonCodec.SerializeWithDataContract(grating.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit grating source XRecord differs.");
                            if(op is CreateProfileRevolutionOp arc &&
                                (entity==null||!DslProfileRevolutionCad.TryRead(tr,entity,out var savedArc)||
                                DslJsonCodec.SerializeWithDataContract(savedArc)!=DslJsonCodec.SerializeWithDataContract(arc.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit revolution source XRecord differs.");
                            if(op is CreateProfileExtrusionOp profile &&
                                (entity==null||!DslProfileExtrusionCad.TryRead(tr,entity,out var savedProfile)||
                                DslJsonCodec.SerializeWithDataContract(savedProfile)!=DslJsonCodec.SerializeWithDataContract(profile.Source)))
                                report.Errors.Add(op.SourceNodeId+": explicit profile source XRecord differs.");
                            if(op is CreateThroughBoltOp bolt)
                            {
                                if(entity==null||!DslThroughBoltCad.TryRead(tr,entity,out var savedBolt)||
                                    DslJsonCodec.SerializeWithDataContract(savedBolt.Spec)!=DslJsonCodec.SerializeWithDataContract(bolt.Source))
                                    report.Errors.Add(op.SourceNodeId+": ThroughBolt 原生实体/参数回读不一致。");
                                else
                                {
                                    if(!bolts.TryGetValue(bolt,out var items))bolts[bolt]=items=new List<ThroughBoltStored>();
                                    items.Add(savedBolt);
                                }
                            }
                        }
                    }
                    tr.Commit();
                }
                foreach(var pair in bolts)DslThroughBoltCad.VerifyReadBack(db,pair.Key,pair.Value);
                report.SolidCount = measured.Count;
                report.Bounds = CombineBounds(measured);
                report.VolumeMm3 = measured.Sum(m => m.Report.VolumeMm3);
                CheckInterference(measured, report);
            }
            finally { foreach (var clone in clones) clone.Dispose(); }
        }

        private static void CollectSolids(Transaction tr, ObjectId id, Matrix3d transform, string role,
            HashSet<ObjectId> stack, List<MeasuredSolid> measured, List<Solid3d> clones, CaseReport report, int depth)
        {
            var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (entity is Solid3d solid)
            {
                var clone = (Solid3d)solid.Clone();
                clones.Add(clone);
                clone.TransformBy(transform);
                Measure(clone, role + ":" + entity.Layer, null, report, measured);
            }
            else if (entity is BlockReference block)
            {
                if (depth >= 32 || !stack.Add(block.BlockTableRecord))
                    throw new InvalidOperationException("节点块递归或嵌套超限。");
                var def = (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead);
                Matrix3d world = transform * block.BlockTransform;
                foreach (ObjectId child in def)
                    if (!child.IsNull && !child.IsErased)
                        CollectSolids(tr, child, world, role + "/" + child.Handle, stack, measured, clones, report, depth + 1);
                stack.Remove(block.BlockTableRecord);
            }
            else
            {
                report.NonSolidCount++;
                report.BuildWarnings.Add(role + ": 非 Solid3d/块实体 " + (entity?.GetType().Name ?? "null"));
            }
        }

        private sealed class MeasuredSolid
        {
            public Solid3d Solid;
            public PartReport Report;
        }

        private static void Measure(Solid3d solid, string role, string section, CaseReport report,
            List<MeasuredSolid> target, bool savePart = true)
        {
            try
            {
                if (solid == null) throw new InvalidOperationException("不是 Solid3d 或为空。");
                var ext = solid.GeometricExtents;
                double[] b = { ext.MinPoint.X, ext.MinPoint.Y, ext.MinPoint.Z,
                    ext.MaxPoint.X, ext.MaxPoint.Y, ext.MaxPoint.Z };
                double volume = solid.MassProperties.Volume;
                if (!b.All(IsFinite) || b[3] <= b[0] || b[4] <= b[1] || b[5] <= b[2] ||
                    !IsFinite(volume) || volume <= VolumeTolerance)
                    throw new InvalidOperationException("包络或实体体积无效。");
                var item = new PartReport { Role = role, Section = section ?? "", Bounds = b, VolumeMm3 = volume };
                target.Add(new MeasuredSolid { Solid = solid, Report = item });
                if (savePart) report.Parts.Add(item);
            }
            catch (Exception ex)
            {
                report.InvalidSolidCount++;
                report.Errors.Add(role + "：" + ErrorText(ex));
            }
        }

        private static double[] CombineBounds(List<MeasuredSolid> parts)
        {
            if (parts.Count == 0) return null;
            return Enumerable.Range(0, 6).Select(i => i < 3
                ? parts.Min(p => p.Report.Bounds[i]) : parts.Max(p => p.Report.Bounds[i])).ToArray();
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        internal static bool BoundsHavePositiveOverlap(double[] a, double[] b)
        {
            for (int axis = 0; axis < 3; axis++)
                if (Math.Min(a[axis + 3], b[axis + 3]) - Math.Max(a[axis], b[axis]) <= 1e-6)
                    return false;
            return true;
        }

        private static void CheckInterference(List<MeasuredSolid> parts, CaseReport report)
        {
            // Sort by X-min to avoid quadratic full pair generation on large frames.
            var sorted = parts.OrderBy(p => p.Report.Bounds[0]).ToArray();
            for (int i = 0; i < sorted.Length; i++)
            for (int j = i + 1; j < sorted.Length; j++)
            {
                var a = sorted[i]; var b = sorted[j];
                if (b.Report.Bounds[0] >= a.Report.Bounds[3] - 1e-6) break;
                if (!BoundsHavePositiveOverlap(a.Report.Bounds, b.Report.Bounds)) continue;
                if (report.CheckedInterferencePairs >= PairBudget)
                { report.InterferenceTruncated = true; return; }
                report.CheckedInterferencePairs++;
                try
                {
                    // CheckInterference does not mutate the input. Boolean intersect is only
                    // performed on disposable clones; touching faces are not a volume clash.
                    if (!a.Solid.CheckInterference(b.Solid)) continue;
                    using (var intersection = (Solid3d)a.Solid.Clone())
                    using (var cutter = (Solid3d)b.Solid.Clone())
                    {
                        intersection.BooleanOperation(BooleanOperationType.BoolIntersect, cutter);
                        double volume = intersection.MassProperties.Volume;
                        if (!IsFinite(volume)) throw new InvalidOperationException("干涉体积无效。");
                        if (volume > VolumeTolerance)
                        {
                            report.InterferenceCount++;
                            report.Interferences.Add(new InterferenceReport
                            { First = a.Report.Role, Second = b.Report.Role, VolumeMm3 = volume });
                        }
                    }
                }
                catch (Exception ex)
                {
                    report.InterferenceErrors++;
                    // A failed Boolean is UNKNOWN, never interpreted as zero overlap.
                    if (report.InterferenceErrors <= 30)
                        report.BuildWarnings.Add("干涉未知：" + a.Report.Role + " / " + b.Report.Role + "：" + ErrorText(ex));
                }
            }
        }

        private static void SaveViews(Database db, double[] bounds)
        {
            var target = new Point3d((bounds[0] + bounds[3]) / 2, (bounds[1] + bounds[4]) / 2,
                (bounds[2] + bounds[5]) / 2);
            double diagonal = new Vector3d(bounds[3] - bounds[0], bounds[4] - bounds[1], bounds[5] - bounds[2]).Length;
            double size = Math.Max(1, diagonal * 1.2);
            var directions = new[] { new Vector3d(1, -1, 1), Vector3d.ZAxis, -Vector3d.YAxis, Vector3d.XAxis };
            string[] names = { "SS_ISO", "SS_TOP", "SS_FRONT", "SS_RIGHT" };
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var table = (ViewTable)tr.GetObject(db.ViewTableId, OpenMode.ForWrite);
                for (int i = 0; i < names.Length; i++)
                {
                    var view = new ViewTableRecord
                    {
                        Name = names[i], Target = target, ViewDirection = directions[i],
                        CenterPoint = Point2d.Origin, Height = size, Width = size
                    };
                    table.Add(view);
                    tr.AddNewlyCreatedDBObject(view, true);
                }
                // Set only the detached DB's active model-space viewport; never touch the
                // editor's current view or system variables.
                var vports = (ViewportTable)tr.GetObject(db.ViewportTableId, OpenMode.ForRead);
                foreach (ObjectId id in vports)
                {
                    var view = (ViewportTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!string.Equals(view.Name, "*Active", StringComparison.OrdinalIgnoreCase)) continue;
                    view.UpgradeOpen();
                    view.Target = target; view.ViewDirection = directions[0];
                    view.CenterPoint = Point2d.Origin; view.Height = size; view.Width = size;
                }
                tr.Commit();
            }
        }

        private static string ErrorText(Exception ex) => ex.GetType().Name + ": " + ex.Message;
        private static string Csv(object value)
        {
            string s = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private static void WriteSummary(string root, int planned, List<CaseReport> reports)
        {
            var sb = new StringBuilder("id,file,sha256,status,policy,engineeringReviewStatus,gatePass,gateWarning,gateFail,planOps,executedOps,structures,connections,entityCount,modelSpaceEntities,solids,invalidSolids,nonSolids,volumeMm3,boundsMm,pairs,interferences,interferenceErrors,interferenceTruncated,elapsedMs,dwg,failedOp,errors,warnings\n");
            foreach (var r in reports)
            {
                object[] fields = {r.Id,r.File,r.Sha256,r.Status,r.Policy,r.EngineeringReviewStatus,r.GatePass,r.GateWarning,r.GateFail,r.PlanOps,r.ExecutedOps,
                    r.CreatedStructureCount,r.CreatedConnectionCount,r.EntityCount,r.ModelSpaceEntityCount,r.SolidCount,
                    r.InvalidSolidCount,r.NonSolidCount,r.VolumeMm3,
                    r.Bounds == null ? "" : string.Join(";", r.Bounds.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
                    r.CheckedInterferencePairs,r.InterferenceCount,r.InterferenceErrors,r.InterferenceTruncated,
                    r.ElapsedMs,r.Dwg,r.FailedOpId,string.Join(" | ",r.Errors),string.Join(" | ",r.BuildWarnings)};
                sb.AppendLine(string.Join(",", fields.Select(Csv)));
            }
            File.WriteAllText(Path.Combine(root,"summary.csv"),sb.ToString(),new UTF8Encoding(true));
            WriteJson(Path.Combine(root,"summary.json"),new RunReport {
                Planned=planned, Completed=reports.Count, Pass=reports.Count(r=>r.Status=="pass"),
                Review=reports.Count(r=>r.Status=="review"), Fail=reports.Count(r=>r.Status=="fail"),
                Cases=reports.Select(r=>"reports/"+r.Id+".json").ToArray()
            });
        }
        private static void WriteJson<T>(string path,T value)
        {
            using(var stream=File.Create(path)) new DataContractJsonSerializer(typeof(T)).WriteObject(stream,value);
        }

        [DataContract]
        public sealed class CaseReport
        {
            [DataMember] public string Id {get;set;}
            [DataMember] public string File {get;set;}
            [DataMember] public string Sha256 {get;set;}
            [DataMember] public string Policy {get;set;}
            [DataMember] public string EngineeringReviewStatus {get;set;}
            [DataMember] public string Status {get;set;}
            [DataMember] public string FailedOpId {get;set;}
            [DataMember] public int GatePass {get;set;}
            [DataMember] public int GateWarning {get;set;}
            [DataMember] public int GateFail {get;set;}
            [DataMember] public int PlanOps {get;set;}
            [DataMember] public int ExecutedOps {get;set;}
            [DataMember] public int CreatedStructureCount {get;set;}
            [DataMember] public int CreatedConnectionCount {get;set;}
            [DataMember] public int EntityCount {get;set;}
            [DataMember] public int ModelSpaceEntityCount {get;set;}
            [DataMember] public int SolidCount {get;set;}
            [DataMember] public int InvalidSolidCount {get;set;}
            [DataMember] public int NonSolidCount {get;set;}
            [DataMember] public long ElapsedMs {get;set;}
            [DataMember] public double VolumeMm3 {get;set;}
            [DataMember] public double[] Bounds {get;set;}
            [DataMember] public int CheckedInterferencePairs {get;set;}
            [DataMember] public int InterferenceCount {get;set;}
            [DataMember] public int InterferenceErrors {get;set;}
            [DataMember] public bool InterferenceTruncated {get;set;}
            [DataMember] public string Dwg {get;set;}
            [DataMember] public List<string> Errors {get;set;} = new List<string>();
            [DataMember] public List<string> BuildWarnings {get;set;} = new List<string>();
            [DataMember] public List<string> GateFindings {get;set;} = new List<string>();
            [DataMember] public List<PartReport> Parts {get;set;} = new List<PartReport>();
            [DataMember] public List<InterferenceReport> Interferences {get;set;} = new List<InterferenceReport>();
        }
        [DataContract]
        public sealed class PartReport
        {
            [DataMember] public string Role { get; set; }
            [DataMember] public string Section { get; set; }
            [DataMember] public double VolumeMm3 { get; set; }
            [DataMember] public double[] Bounds { get; set; }
        }

        [DataContract]
        public sealed class InterferenceReport
        {
            [DataMember] public string First { get; set; }
            [DataMember] public string Second { get; set; }
            [DataMember] public double VolumeMm3 { get; set; }
        }

        [DataContract]
        public sealed class RunReport
        {
            [DataMember] public int Planned {get;set;}
            [DataMember] public int Completed {get;set;}
            [DataMember] public int Pass {get;set;}
            [DataMember] public int Review {get;set;}
            [DataMember] public int Fail {get;set;}
            [DataMember] public string[] Cases {get;set;}
        }
    }
}
