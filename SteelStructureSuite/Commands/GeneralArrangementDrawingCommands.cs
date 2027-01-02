using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.GeneralArrangementDrawingCommands))]

namespace SteelStructureSuite.Commands
{
    public sealed class GeneralArrangementDrawingCommands
    {
        [CommandMethod("SS_GA_DRAW", CommandFlags.Modal)]
        public void GenerateGeneralArrangementDrawings()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                GaModelSnapshot snapshot = GeneralArrangementDrawingService.ScanModel(db);
                if (!snapshot.HasModel)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 当前图纸未检测到可出图的三维钢结构实体（3DSOLID / 参数化块）。\n");
                    return;
                }

                var win = new GaDrawingWindow(snapshot);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;
                GaDrawingOptions options = win.Options;

                Point3d insertOrigin = Point3d.Origin;
                if (!options.OutputToNewDwgFile)
                {
                    double autoX = snapshot.MaxX + Math.Max(8000.0, (snapshot.MaxX - snapshot.MinX) * 0.25);
                    var ppo = new PromptPointOptions(
                        $"\n请拾取总图图框左下角插入点 [回车自动排布在模型右侧 ({autoX:0},{snapshot.MinY:0})]: ")
                    {
                        AllowNone = true
                    };
                    PromptPointResult ppr = ed.GetPoint(ppo);
                    if (ppr.Status == PromptStatus.Cancel) return;
                    insertOrigin = ppr.Status == PromptStatus.OK
                        ? ppr.Value
                        : new Point3d(autoX, snapshot.MinY, 0);
                }

                GaDrawingResult res;
                using (DocumentLock dl = doc.LockDocument())
                {
                    res = GeneralArrangementDrawingService.Generate(db, snapshot, options, insertOrigin);
                }

                ed.Regen();
                string hlrText = res.UsedNativeHlr ? "原生 AsdkHlrApi 精确消隐" : "轮廓投影回退";
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] 全模型总图已生成：{res.SheetCount} 张图" +
                    $"（扫描 {res.ModelEntityCount} 个三维对象，{hlrText}" +
                    (res.HasAxisGrid ? "，已联动结构轴网" : "，无轴网按包络标注") + "）。\n");
                foreach (var s in res.Sheets)
                {
                    ed.WriteMessage($"  - {s.DrawingNo} {s.Title} ({s.SheetSizeName} 1:{s.Scale:0.#}, 投影 {s.ProjectedCount} 件, 剖切轮廓 {s.CutLoopCount} 组)\n");
                }
                foreach (var w in res.Warnings)
                {
                    ed.WriteMessage($"  警告：{w}\n");
                }
                foreach (string p in res.OutputPaths.Where(p => p != res.OutputPath))
                {
                    ed.WriteMessage($"  已写入：{p}\n");
                }
                foreach (string pdf in res.PdfOutputPaths)
                {
                    ed.WriteMessage($"  已导出 PDF：{pdf}\n");
                }
                if (!string.IsNullOrEmpty(res.OutputPath))
                {
                    ed.WriteMessage($"  已写入：{res.OutputPath}\n");
                    if (options.OpenNewDwgAfterSave && File.Exists(res.OutputPath))
                    {
                        try { Application.DocumentManager.Open(res.OutputPath, false); }
                        catch (System.Exception ex) { ed.WriteMessage($"  打开新 DWG 失败：{ex.Message}\n"); }
                    }
                }
                else if (res.OutputPaths.Count > 0 && options.OpenNewDwgAfterSave && File.Exists(res.OutputPaths[0]))
                {
                    try { Application.DocumentManager.Open(res.OutputPaths[0], false); }
                    catch (System.Exception ex) { ed.WriteMessage($"  打开新 DWG 失败：{ex.Message}\n"); }
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("GeneralArrangementDrawingCommands.SS_GA_DRAW", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_GA_DRAW 执行异常：{ex.Message}\n");
            }
        }
    }
}
