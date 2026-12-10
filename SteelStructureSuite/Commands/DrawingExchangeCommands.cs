using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Settings;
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
