using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Takeoff;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DrawingExchangeCommands))]

namespace SteelStructureSuite.Commands
{
    public class DrawingExchangeCommands
    {
        [CommandMethod("SS_DWGMERGE", CommandFlags.Modal)]
        public void MergeDwgs()
        {
            try
            {
                if (Application.DocumentManager.MdiActiveDocument == null) return;
                var window = new DwgMergeWindow();
                UserSettings.ShowModelessWindowOnAutoCad(window);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DrawingExchangeCommands.SS_DWGMERGE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_DWGMERGE 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>
        /// 模型空间图框一键导出多页矢量 PDF（不依赖 Layout 与打印机驱动）。
        /// 自动识别图框或支持用户框选区域导出。
        /// </summary>
        [CommandMethod("SS_EXPORT_PDF", CommandFlags.Modal)]
        public void ExportModelSpaceFramesToPdf()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            try
            {
                List<PdfSheetFrame> frames = ModelSpacePdfExporter.FindSheetFramesInModelSpace(doc.Database);
                if (frames.Count == 0)
                {
                    var p1 = ed.GetPoint("\n未自动检测到图框，请指定导出区域左下角点: ");
                    if (p1.Status != PromptStatus.OK) return;
                    var p2 = ed.GetCorner("\n请指定导出区域右上角点: ", p1.Value);
                    if (p2.Status != PromptStatus.OK) return;
                    double minX = Math.Min(p1.Value.X, p2.Value.X);
                    double minY = Math.Min(p1.Value.Y, p2.Value.Y);
                    double w = Math.Abs(p2.Value.X - p1.Value.X);
                    double h = Math.Abs(p2.Value.Y - p1.Value.Y);
                    if (w < 10.0 || h < 10.0)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 导出区域过小，已取消。\n");
                        return;
                    }
                    frames.Add(new PdfSheetFrame
                    {
                        Title = "ExportedWindow",
                        OriginX = minX,
                        OriginY = minY,
                        FrameWidth = w,
                        FrameHeight = h,
                        PaperWidthMm = w >= h ? 420.0 : 297.0,
                        PaperHeightMm = w >= h ? 297.0 : 420.0
                    });
                }

                var dlg = new SaveFileDialog
                {
                    Title = $"导出模型空间图框为 PDF（检测到 {frames.Count} 张）",
                    Filter = "PDF 文件 (*.pdf)|*.pdf",
                    DefaultExt = "pdf",
                    FileName = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(doc.Name) ? "SteelDrawing" : doc.Name) + ".pdf"
                };
                using (SteelStructureSuite.Services.Settings.UserSettings.BeginHostModalScope())
                {
                    if (dlg.ShowDialog() != true) return;
                }

                var splitOpt = new PromptKeywordOptions("\n多图输出方式 [合并单文件(M)/逐图拆分(S)] <M>: ", "Merge Split")
                {
                    AllowNone = true
                };
                var splitRes = ed.GetKeywords(splitOpt);
                bool split = splitRes.Status == PromptStatus.OK && string.Equals(splitRes.StringResult, "Split", StringComparison.OrdinalIgnoreCase);

                List<string> saved = ModelSpacePdfExporter.ExportFramesToPdf(doc.Database, frames, dlg.FileName, split);
                ed.WriteMessage($"\n[SteelStructureSuite] 已导出 {saved.Count} 个 PDF 文件（共 {frames.Count} 页图框）：{saved.FirstOrDefault()}\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DrawingExchangeCommands.SS_EXPORT_PDF", ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 SS_EXPORT_PDF 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>
        /// 2D 钢板套料并按板厚分目录导出 1:1 切割 DXF 与汇总 CSV。
        /// </summary>
        [CommandMethod("SS_PLATE_NEST", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ExportPlateNestingDxf()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            try
            {
                var ids = new List<ObjectId>();
                var implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null)
                {
                    ids.AddRange(implied.Value.GetObjectIds());
                }
                else
                {
                    var sel = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\n请选择钢板构件（直接回车则扫描全图）: " });
                    if (sel.Status == PromptStatus.OK && sel.Value != null)
                        ids.AddRange(sel.Value.GetObjectIds());
                }

                var parts = new List<PlatePartSpec>();
                int skippedComplexCount = 0;
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    IEnumerable<ObjectId> scan = ids;
                    if (ids.Count == 0)
                    {
                        var bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                        var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                        var allIds = new List<ObjectId>();
                        foreach (ObjectId id in ms) allIds.Add(id);
                        scan = allIds;
                    }

                    var seenHandles = new HashSet<long>();
                    foreach (ObjectId id in scan)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead, false) is DBObject obj)) continue;
                        if (!seenHandles.Add(obj.Handle.Value)) continue;
                        if (!SteelDataStorage.TryReadParams(obj, out SteelStructureParams p) || p == null) continue;
                        if (p.StructureType != ParametricStructureType.SteelPlate) continue;

                        double t = Math.Max(1.0, p.PlateThickness);
                        string mark = string.IsNullOrWhiteSpace(p.Tag) ? $"PL-{obj.Handle.Value:X}" : p.Tag;
                        string mat = string.IsNullOrWhiteSpace(p.Material) ? "Q355B" : p.Material;

                        if (p.PlateShapeMode == SteelPlateShapeMode.Polygon)
                        {
                            var contour = p.GetPlateContourPoints();
                            if (contour == null || contour.Count < 3)
                            {
                                skippedComplexCount++;
                                continue;
                            }
                            double minX = contour.Min(pt => pt.X);
                            double maxX = contour.Max(pt => pt.X);
                            double minY = contour.Min(pt => pt.Y);
                            double maxY = contour.Max(pt => pt.Y);
                            parts.Add(new PlatePartSpec
                            {
                                PartMark = mark,
                                Material = mat,
                                ThicknessMm = t,
                                WidthMm = Math.Max(10.0, maxY - minY),
                                LengthMm = Math.Max(10.0, maxX - minX),
                                Quantity = 1,
                                ContourPoints = contour.Select(pt => Tuple.Create(pt.X, pt.Y)).ToList()
                            });
                            continue;
                        }

                        if (p.PlateShapeMode != SteelPlateShapeMode.Rectangle)
                        {
                            // 水槽/泥斗/三角堰/路径折板等非平板需展开后再套料，避免错误压扁为矩形
                            skippedComplexCount++;
                            continue;
                        }

                        double w = p.PlateOrientation == SteelPlateOrientation.Vertical
                            ? Math.Max(10.0, p.Height)
                            : Math.Max(10.0, p.Length);
                        double l = Math.Max(10.0, p.Span);
                        parts.Add(new PlatePartSpec
                        {
                            PartMark = mark,
                            Material = mat,
                            ThicknessMm = t,
                            WidthMm = w,
                            LengthMm = l,
                            Quantity = 1
                        });
                    }
                    tr.Commit();
                }

                if (parts.Count == 0)
                {
                    ed.WriteMessage(skippedComplexCount > 0
                        ? $"\n[SteelStructureSuite] 未找到可直接套料的平板钢板（已跳过 {skippedComplexCount} 件非平板异形/折弯钢板）。\n"
                        : "\n[SteelStructureSuite] 未找到参数化钢板构件（SteelPlate）。\n");
                    return;
                }

                string outDir = Path.Combine(
                    Path.GetDirectoryName(string.IsNullOrWhiteSpace(doc.Name) ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : doc.Name) ?? ".",
                    "SteelPlateNesting_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                var result = PlateNestingExporter.OptimizePlates(parts);
                List<string> files = PlateNestingExporter.ExportPerThicknessDxfPackage(result, outDir);
                string skipNote = skippedComplexCount > 0 ? $"，已跳过 {skippedComplexCount} 件非平板异形/折弯钢板" : string.Empty;
                ed.WriteMessage($"\n[SteelStructureSuite] 2D 钢板套料完成：{result.TotalPartCount} 件 -> {result.Sheets.Count} 张原板（综合利用率 {result.OverallUtilizationPercent:0.0}%），超尺 {result.OversizeParts.Count} 件{skipNote}，已输出 {files.Count} 个文件至 {outDir}\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DrawingExchangeCommands.SS_PLATE_NEST", ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 SS_PLATE_NEST 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>
        /// 内部命令：执行 MainThreadDispatcher 队列里的 CAD 作业。
        /// 由窗口通过 SendStringToExecute 触发，保证在 AutoCAD 主线程上运行。
        /// </summary>
        [CommandMethod("SS_INTERNAL_RUN", CommandFlags.Modal)]
        public void RunPendingTasks()
        {
            try
            {
                MainThreadDispatcher.RunPending();
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DrawingExchangeCommands.SS_INTERNAL_RUN", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_INTERNAL_RUN 执行异常：{ex.Message}\n");
            }
        }
    }
}
