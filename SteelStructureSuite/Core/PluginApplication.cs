using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Ribbon;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(SteelStructureSuite.Core.PluginApplication))]

namespace SteelStructureSuite.Core
{
    public class PluginApplication : IExtensionApplication
    {
        private static SteelGripOverrule _gripOverrule;
        private static SteelOsnapOverrule _osnapOverrule;
        private static bool _overrulesRegistered;
        private static bool _doubleClickBound;
        private static bool _ribbonAutoLoaded;

        public static bool IsOverruleEnabled => _overrulesRegistered;

        public void Initialize()
        {
            try
            {
                EnableOverrules();
                SteelContextMenu.RegisterContextMenu();
                BindDoubleClickEditHandler();

                Application.Idle += OnApplicationIdleAutoLoadRibbon;
                ComponentManager.ItemInitialized += OnComponentManagerItemInitialized;
                Application.SystemVariableChanged += OnSystemVariableChanged;
                if (Application.DocumentManager != null)
                {
                    Application.DocumentManager.DocumentCreated += OnDocumentRibbonCheck;
                    Application.DocumentManager.DocumentActivated += OnDocumentRibbonCheck;
                }
                TryLoadRibbonImmediately();
                GitHubUpdateService.StartBackgroundCheckOnLoad();

                Editor ed = Application.DocumentManager.MdiActiveDocument?.Editor;
                ed?.WriteMessage(
                    "\n==================================================================" +
                    "\n[SteelStructureSuite] 参数化钢结构套件已加载 (Ribbon 已自动激活)" +
                    "\n  - 模型管理: SS_MANAGER      截面管理: SS_SECTIONS" +
                    "\n  - 材料统计: SS_BOM          施工详图: SS_DRAWING" +
                    "\n  - 合并图纸: SS_DWGMERGE" +
                    "\n  - 开启复写: SS_OVERRULE_ON  关闭复写: SS_OVERRULE_OFF" +
                    "\n  - 重置设置: SS_RESETSETTINGS  恢复各构件初始预设" +
                    "\n==================================================================\n");
            }
            catch (System.Exception ex)
            {
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 初始化异常: {ex.Message}\n");
            }
        }

        public void Terminate()
        {
            GitHubUpdateService.CancelPendingNotification();
            Application.Idle -= OnApplicationIdleAutoLoadRibbon;
            ComponentManager.ItemInitialized -= OnComponentManagerItemInitialized;
            Application.SystemVariableChanged -= OnSystemVariableChanged;
            if (Application.DocumentManager != null)
            {
                Application.DocumentManager.DocumentCreated -= OnDocumentRibbonCheck;
                Application.DocumentManager.DocumentActivated -= OnDocumentRibbonCheck;
            }
            DisableOverrules();
            SteelContextMenu.UnregisterContextMenu();
        }

        private static void TryLoadRibbonImmediately()
        {
            if (ComponentManager.Ribbon != null && !SteelRibbonBuilder.HasRibbonTab())
            {
                SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                _ribbonAutoLoaded = true;
            }
        }

        private static bool _catalogPrewarmed;

        private static void OnApplicationIdleAutoLoadRibbon(object sender, EventArgs e)
        {
            if (!_catalogPrewarmed)
            {
                _catalogPrewarmed = true;
                try
                {
                    // 空闲时安全预热截面库与标准注册表，加速首次打开参数化窗口（异常隔离不闪退）
                    Services.Catalog.SectionCatalogService.GetByName("HW200x200x8x12");
                    _ = Domain.Standards.ComponentStandardRegistry.AllEntries;
                }
                catch { }
            }

            if (ComponentManager.Ribbon != null)
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                if (!SteelRibbonBuilder.HasRibbonTab())
                {
                    SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                    _ribbonAutoLoaded = true;
                }
            }
        }

        private static void OnComponentManagerItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon != null)
            {
                ComponentManager.ItemInitialized -= OnComponentManagerItemInitialized;
                if (!SteelRibbonBuilder.HasRibbonTab())
                {
                    SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                    _ribbonAutoLoaded = true;
                }
            }
        }

        /// <summary>文档新建/激活或工作空间切换导致功能区重建时，自动补挂插件选项卡。</summary>
        private static void OnDocumentRibbonCheck(object sender, DocumentCollectionEventArgs e)
        {
            if (ComponentManager.Ribbon == null || !SteelRibbonBuilder.HasRibbonTab())
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                Application.Idle += OnApplicationIdleAutoLoadRibbon;
            }
        }

        private static void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (e != null && string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                Application.Idle += OnApplicationIdleAutoLoadRibbon;
            }
        }

        public static void EnableOverrules()
        {
            if (_overrulesRegistered) return;

            _gripOverrule = new SteelGripOverrule();
            Overrule.AddOverrule(RXObject.GetClass(typeof(Solid3d)), _gripOverrule, true);
            Overrule.AddOverrule(RXObject.GetClass(typeof(BlockReference)), _gripOverrule, true);

            _osnapOverrule = new SteelOsnapOverrule();
            Overrule.AddOverrule(RXObject.GetClass(typeof(Solid3d)), _osnapOverrule, true);
            Overrule.AddOverrule(RXObject.GetClass(typeof(BlockReference)), _osnapOverrule, true);

            Overrule.Overruling = true;
            _overrulesRegistered = true;
        }

        public static void DisableOverrules()
        {
            if (!_overrulesRegistered) return;

            if (_gripOverrule != null)
            {
                try { Overrule.RemoveOverrule(RXObject.GetClass(typeof(Solid3d)), _gripOverrule); } catch { }
                try { Overrule.RemoveOverrule(RXObject.GetClass(typeof(BlockReference)), _gripOverrule); } catch { }
                _gripOverrule = null;
            }
            if (_osnapOverrule != null)
            {
                try { Overrule.RemoveOverrule(RXObject.GetClass(typeof(Solid3d)), _osnapOverrule); } catch { }
                try { Overrule.RemoveOverrule(RXObject.GetClass(typeof(BlockReference)), _osnapOverrule); } catch { }
                _osnapOverrule = null;
            }
            _overrulesRegistered = false;
        }

        private static void BindDoubleClickEditHandler()
        {
            if (_doubleClickBound) return;
            Application.BeginDoubleClick += OnBeginDoubleClick;
            _doubleClickBound = true;
        }

        private static void OnBeginDoubleClick(object sender, BeginDoubleClickEventArgs e)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            try
            {
                PromptSelectionResult psr = doc.Editor.SelectImplied();
                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                    return;

                ObjectId id = psr.Value.GetObjectIds()[0];
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent != null &&
                        string.Equals(ent.Layer, Services.Modeling.AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase) &&
                        Services.Modeling.AxisGridStorage.TryReadGridId(ent, out _))
                    {
                        tr.Commit();
                        doc.SendStringToExecute("SS_GRID_EDIT ", true, false, false);
                        return;
                    }

                    if (ent != null && (ent is Solid3d || ent is BlockReference))
                    {
                        bool isConnection = Services.Modeling.ConnectionDataStorage.TryReadConnectionData(tr, ent, out _);
                        bool isBrace = !isConnection && Services.Modeling.BraceDataStorage.TryReadBraceData(tr, ent, out _);
                        bool isSingleStruct = psr.Value.Count == 1 && SteelDataStorage.TryReadParams(ent, out _);
                        if (isConnection || isBrace || isSingleStruct)
                        {
                            doc.SendStringToExecute("SS_EDIT ", true, false, false);
                        }
                    }
                    tr.Commit();
                }
            }
            catch { }
        }
    }
}
