using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// 参数化钢结构右键快捷菜单（借鉴手册第 12 页：选中模型后右键直接弹出“修改钢结构参数(M)”等快捷项）
    /// </summary>
    public static class SteelContextMenu
    {
        private static ContextMenuExtension _menuExt;

        public static void RegisterContextMenu()
        {
            if (_menuExt != null) return;

            _menuExt = new ContextMenuExtension
            {
                Title = "参数化钢结构操作"
            };

            MenuItem itemEdit = new MenuItem("修改钢结构参数(M)...");
            itemEdit.Click += (s, e) => SendCommand("SS_EDIT ");
            _menuExt.MenuItems.Add(itemEdit);

            MenuItem itemBase = new MenuItem("添加/修改底部基础(F)...");
            itemBase.Click += (s, e) => SendCommand("SS_ADDBASE ");
            _menuExt.MenuItems.Add(itemBase);

            MenuItem itemDraw = new MenuItem("生成 HLR 消隐与自动标注详图(D)...");
            itemDraw.Click += (s, e) => SendCommand("SS_DRAWING ");
            _menuExt.MenuItems.Add(itemDraw);

            MenuItem itemGroup = new MenuItem("编组为组合体(G)...");
            itemGroup.Click += (s, e) => SendCommand("SS_GROUP ");
            _menuExt.MenuItems.Add(itemGroup);

            MenuItem itemUngroup = new MenuItem("解散编组(U)");
            itemUngroup.Click += (s, e) => SendCommand("SS_UNGROUP ");
            _menuExt.MenuItems.Add(itemUngroup);

            MenuItem itemExplodeZone = new MenuItem("拆为单件(X)");
            itemExplodeZone.Click += (s, e) => SendCommand("SS_EXPLODE_ZONE ");
            _menuExt.MenuItems.Add(itemExplodeZone);

            MenuItem itemDetach = new MenuItem("脱离轴网托管(L)");
            itemDetach.Click += (s, e) => SendCommand("SS_GRID_DETACH ");
            _menuExt.MenuItems.Add(itemDetach);

            MenuItem itemBom = new MenuItem("材料统计与导出 Excel .xlsx (B)...");
            itemBom.Click += (s, e) => SendCommand("SS_BOM ");
            _menuExt.MenuItems.Add(itemBom);

            RXClass targetClass = RXObject.GetClass(typeof(Solid3d));
            Application.AddObjectContextMenuExtension(targetClass, _menuExt);
        }

        public static void UnregisterContextMenu()
        {
            if (_menuExt == null) return;
            try
            {
                RXClass targetClass = RXObject.GetClass(typeof(Solid3d));
                Application.RemoveObjectContextMenuExtension(targetClass, _menuExt);
            }
            catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[SteelContextMenu] " + exSilent1.Message); }
            _menuExt = null;
        }

        private static void SendCommand(string cmd)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            doc?.SendStringToExecute(cmd, true, false, true);
        }
    }
}
