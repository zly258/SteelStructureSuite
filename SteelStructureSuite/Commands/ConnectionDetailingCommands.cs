using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.ConnectionDetailingCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// 节点深化、工业管道支吊架、特种参数化构件与工程协同命令入口（兼容 AutoCAD / ZWCAD）：
    /// 1. 12 类深化节点：SS_CONN_DETAIL 总入口 + 12 类直达命令（WPF 实时调参 → 三维 Solid3d 建模 → 联动登记 → DXF/计算书导出）
    /// 2. 8 类新增工业管道支吊架：SS_PS_SPRING/CONSTSPRING/GUIDE/ANCHOR/PTFE/CRYO/RISER/SWAY(SS_PS_SWAYBRACE)（三维 Solid3d + DXF + 计算书）
    /// 3. 8 类新增特种参数化构件：SS_COMP_GRID/BOXBEAM/LATTICE/PURLIN/MONORAIL/CHIMNEY/SKID/SILO（三维 Solid3d + DXF + 计算书）
    /// 4. 联动、编号、批量报告/出图与规范速查：SS_CONN_SYNC / SS_CONN_RENUMBER / SS_CONN_REPORT / SS_CONN_DXF / SS_STANDARDS
    /// </summary>
    public class ConnectionDetailingCommands
    {
        private static int _nodeSeq = 1;
        private static int _pipeSupportSeq = 1;
        private static int _componentSeq = 1;

        private static readonly ConnectionLinkageManager LinkageManager = new ConnectionLinkageManager();
        private static readonly Dictionary<string, MemberSnapshot> SessionMemberSnapshots =
            new Dictionary<string, MemberSnapshot>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ConnectionDetailingPackage> SessionConnectionPackages =
            new List<ConnectionDetailingPackage>();
        private static readonly List<PipeSupportEngineeringResult> SessionPipeSupports =
            new List<PipeSupportEngineeringResult>();
        private static readonly List<ParametricComponentResult> SessionComponents =
            new List<ParametricComponentResult>();

        private static string RootExportDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "SteelStructureSuite_Engineering");

        // =====================================================================
        // 一、12 类深化节点命令（总入口 + 12 类直达命令，兼容简写与 Ribbon 菜单名）
        // =====================================================================

        [CommandMethod("SS_CONN_DETAIL", CommandFlags.Modal)]
        public void RunConnectionDetailing()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            var pko = new PromptKeywordOptions(
                "\n请选择深化节点类型 [端板刚接(EP)/栓焊刚接(WB)/剪力板(SP)/支撑节点板(GP)/梁拼接(BS)/外露柱脚(CB)/双角钢(DA)/柱拼接(CS)/屋脊端板(RG)/悬臂牛腿(CR)/相贯管(KT)/埋入柱脚(EB)] <EP>: ");
            string[] keys = { "EP", "WB", "SP", "GP", "BS", "CB", "DA", "CS", "RG", "CR", "KT", "EB" };
            foreach (string k in keys) pko.Keywords.Add(k);
            pko.AllowNone = true;

            PromptResult pr = ed.GetKeywords(pko);
            if (pr.Status == PromptStatus.Cancel) return;

            string key = string.IsNullOrEmpty(pr.StringResult) ? "EP" : pr.StringResult.ToUpperInvariant();
            ExecuteConnectionCommand(key);
        }

        [CommandMethod("SS_CONN_EP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_ENDPLATE", CommandFlags.Modal)]
        public void RunConnEndPlate() => ExecuteConnectionCommand("EP");

        [CommandMethod("SS_CONN_WB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_WELDBOLT", CommandFlags.Modal)]
        public void RunConnWeldedBolted() => ExecuteConnectionCommand("WB");

        [CommandMethod("SS_CONN_SP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_SHEARPLATE", CommandFlags.Modal)]
        public void RunConnShearPlate() => ExecuteConnectionCommand("SP");

        [CommandMethod("SS_CONN_GP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_GUSSET", CommandFlags.Modal)]
        public void RunConnGussetPlate() => ExecuteConnectionCommand("GP");

        [CommandMethod("SS_CONN_BS", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_BEAMSPLICE", CommandFlags.Modal)]
        public void RunConnBeamSplice() => ExecuteConnectionCommand("BS");

        [CommandMethod("SS_CONN_CB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_BASEPLATE", CommandFlags.Modal)]
        public void RunConnColumnBase() => ExecuteConnectionCommand("CB");

        [CommandMethod("SS_CONN_DA", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_DBLANGLE", CommandFlags.Modal)]
        public void RunConnDoubleAngle() => ExecuteConnectionCommand("DA");

        [CommandMethod("SS_CONN_CS", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_COLSPLICE", CommandFlags.Modal)]
        public void RunConnColumnSplice() => ExecuteConnectionCommand("CS");

        [CommandMethod("SS_CONN_RG", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_RIDGE", CommandFlags.Modal)]
        public void RunConnPortalRidge() => ExecuteConnectionCommand("RG");

        [CommandMethod("SS_CONN_CR", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_CORBEL", CommandFlags.Modal)]
        public void RunConnCorbel() => ExecuteConnectionCommand("CR");

        [CommandMethod("SS_CONN_KT", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_KTJOINT", CommandFlags.Modal)]
        public void RunConnTubularKT() => ExecuteConnectionCommand("KT");

        [CommandMethod("SS_CONN_EB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_EMBEDBASE", CommandFlags.Modal)]
        public void RunConnEmbeddedBase() => ExecuteConnectionCommand("EB");

        private void ExecuteConnectionCommand(string key)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 弹出 WPF 节点深化调参窗口，支持实时力学复核与板件预览
                ConnectionDesignInput defaultInput = CreateDefaultConnectionInput(key, assignSequenceId: true);
                var win = new ConnectionDetailEditWindow(defaultInput);
                bool? dialogResult = Application.ShowModalWindow(win);
                if (dialogResult != true)
                {
                    ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消节点深化操作。\n");
                    return;
                }

                ConnectionDesignInput input = win.DesignInput ?? defaultInput;
                ConnectionDetailingPackage pkg = win.LatestPackage ?? ConnectionDetailingPipeline.Execute(input);

                // 2. 在模型空间拾取三维节点插入点，并支持可选拾取主/次构件获取 Handle
                if (!TryPickInsertionPoint(ed, "\n请拾取深化节点插入点（回车默认原点 0,0,0）: ", out Point3d origin))
                    return;

                string pickedMainHandle = TryPickOptionalMemberHandle(ed, "\n可选：拾取主构件实体以绑定联动句柄（回车跳过）: ");
                string pickedSecondaryHandle = TryPickOptionalMemberHandle(ed, "\n可选：拾取次构件实体以绑定联动句柄（回车跳过）: ");
                string mainHandle = string.IsNullOrWhiteSpace(pickedMainHandle) ? $"M-{input.ConnectionId}" : pickedMainHandle;
                string secondaryHandle = string.IsNullOrWhiteSpace(pickedSecondaryHandle) ? $"S-{input.ConnectionId}" : pickedSecondaryHandle;

                // 3. 开启事务，将三维节点钢板与高强螺栓 Solid3d 实体写入当前 DWG 模型空间
                List<ObjectId> createdSolidIds;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    createdSolidIds = Connection3DSolidBuilder.BuildConnectionSolids(
                        db,
                        tr,
                        ms,
                        origin,
                        Vector3d.ZAxis,
                        Vector3d.XAxis,
                        input,
                        pkg.Calculation,
                        mainHandle,
                        secondaryHandle);

                    tr.Commit();
                }

                // 4. 登记进入会话级 ConnectionLinkageManager，供 SS_CONN_SYNC / SS_CONN_RENUMBER 联动与顺号
                RegisterConnectionIntoSession(input, pkg, origin, mainHandle, secondaryHandle);

                // 5. 自动导出 DXF 施工详图与 HTML / Markdown 计算书
                string outDir = Path.Combine(RootExportDir, "Connections");
                var (dxfPath, htmlPath, mdPath) = ConnectionDetailingPipeline.ExportPackageToDirectory(pkg, outDir);

                StandardCatalogEntry stdEntry = ComponentStandardRegistry.GetByConnectionType(input.ConnectionType);
                string standardsSummary = stdEntry != null
                    ? $"{stdEntry.PrimaryStandardCode} ({stdEntry.ClauseOrAtlasRef})"
                    : SummarizeClauseReferences(pkg.Calculation.Steps);

                int solidCount = createdSolidIds?.Count ?? 0;
                ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 节点 {input.ConnectionId} ({input.NodeLabel}) 完成：");
                ed.WriteMessage($"\n  插入点坐标: ({origin.X:F1}, {origin.Y:F1}, {origin.Z:F1}) mm | 已写入三维实体: {solidCount} 个 (图层 {Connection3DSolidBuilder.PlateLayerName}/{Connection3DSolidBuilder.BoltLayerName})");
                ed.WriteMessage($"\n  绑定构件句柄: 主构件={mainHandle} / 次构件={secondaryHandle}（已登记至联动管理器，共 {LinkageManager.Records.Count} 个节点）");
                ed.WriteMessage($"\n  最大应力比 η_max = {pkg.Calculation.MaxUtilizationRatio:F3} | 承载力安全: {(pkg.Calculation.IsStrengthSafe ? "通过" : "不满足")}");
                ed.WriteMessage($"\n  规范复核: 通过 {pkg.Review.PassCount} 项 / 警告 {pkg.Review.WarningCount} 项 / 不通过 {pkg.Review.FailCount} 项 ({pkg.Review.OverallStatus})");
                ed.WriteMessage($"\n  规范依据: {standardsSummary}");
                ed.WriteMessage($"\n  钢板总重: {pkg.Calculation.TotalPlateWeightKg:F2} kg ({pkg.Calculation.PlateParts.Count} 种零件) | 螺栓总重: {pkg.Calculation.TotalBoltWeightKg:F2} kg");
                ed.WriteMessage($"\n  已输出 DXF 详图: {dxfPath}");
                ed.WriteMessage($"\n  已输出 HTML 报告: {htmlPath}");
                ed.WriteMessage($"\n  已输出 Markdown 计算书: {mdPath}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 执行失败 ({key}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 二、8 类新增工业管道支吊架命令（HG/T 21629 / GB/T 17116 / SH/T 3073）
        // =====================================================================

        [CommandMethod("SS_PS_SPRING", CommandFlags.Modal)]
        public void RunPipeSupportSpring() => ExecutePipeSupportCommand(ParametricStructureType.PipeSpringHanger);

        [CommandMethod("SS_PS_CONSTSPRING", CommandFlags.Modal)]
        public void RunPipeSupportConstSpring() => ExecutePipeSupportCommand(ParametricStructureType.PipeConstantSpringHanger);

        [CommandMethod("SS_PS_GUIDE", CommandFlags.Modal)]
        public void RunPipeSupportGuide() => ExecutePipeSupportCommand(ParametricStructureType.PipeGuideStopSupport);

        [CommandMethod("SS_PS_ANCHOR", CommandFlags.Modal)]
        public void RunPipeSupportAnchor() => ExecutePipeSupportCommand(ParametricStructureType.PipeAnchorFixedSupport);

        [CommandMethod("SS_PS_PTFE", CommandFlags.Modal)]
        public void RunPipeSupportPtfe() => ExecutePipeSupportCommand(ParametricStructureType.PipeSlidingPtfeShoe);

        [CommandMethod("SS_PS_CRYO", CommandFlags.Modal)]
        public void RunPipeSupportCryo() => ExecutePipeSupportCommand(ParametricStructureType.PipeCryogenicInsulatedSupport);

        [CommandMethod("SS_PS_RISER", CommandFlags.Modal)]
        public void RunPipeSupportRiser() => ExecutePipeSupportCommand(ParametricStructureType.PipeRiserClampSupport);

        [CommandMethod("SS_PS_SWAY", CommandFlags.Modal)]
        [CommandMethod("SS_PS_SWAYBRACE", CommandFlags.Modal)]
        public void RunPipeSupportSway() => ExecutePipeSupportCommand(ParametricStructureType.PipeSwayBraceSnubber);

        private void ExecutePipeSupportCommand(ParametricStructureType supportType)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                if (!TryPickInsertionPoint(ed, "\n请拾取管道支吊架插入点（回车默认原点 0,0,0）: ", out Point3d origin))
                    return;

                PipeSupportDesignInput input = CreateDefaultPipeSupportInput(supportType, assignSequenceId: true);
                PipeSupportEngineeringResult result = PipeSupportEngineeringService.Execute(input);

                // 开启事务，在模型空间中同步生成三维管道支吊架 Solid3d 实体
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    Extended3DSolidBuilders.BuildPipeSupport3D(db, tr, ms, origin, input, result);

                    tr.Commit();
                }

                string outDir = Path.Combine(RootExportDir, "PipeSupports");
                var (dxfPath, htmlPath, mdPath) = ExportPipeSupportPackage(result, outDir);

                SessionPipeSupports.Add(result);

                ed.WriteMessage($"\n[SteelStructureSuite 管道支吊架] {input.SupportId} ({result.SupportTypeName}) 完成：");
                ed.WriteMessage($"\n  插入点坐标: ({origin.X:F1}, {origin.Y:F1}, {origin.Z:F1}) mm | 已在模型空间生成三维 Solid3d 实体 | 手册选型代号: {result.SelectedModelCode}");
                ed.WriteMessage($"\n  最大应力比 η_max = {result.MaxUtilizationRatio:F3} | 综合安全: {(result.IsSafe ? "合格" : "不合格")}");
                ed.WriteMessage($"\n  规范复核: 通过 {result.Review.PassCount} 项 / 警告 {result.Review.WarningCount} 项 / 不通过 {result.Review.FailCount} 项 ({result.Review.OverallStatus})");
                ed.WriteMessage($"\n  适用规范: {result.ApplicableStandardsSummary}");
                ed.WriteMessage($"\n  BOM 项数: {result.Parts.Count} 项 | 组件总重: {result.TotalWeightKg:F2} kg");
                ed.WriteMessage($"\n  已输出 DXF 详图: {dxfPath}");
                ed.WriteMessage($"\n  已输出 HTML 报告: {htmlPath}");
                ed.WriteMessage($"\n  已输出 Markdown 计算书: {mdPath}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 管道支吊架] 执行失败 ({supportType}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 三、8 类新增特种与工业参数化构件命令（兼容 SS_COMP_* 与 Ribbon 命令名）
        // =====================================================================

        [CommandMethod("SS_COMP_GRID", CommandFlags.Modal)]
        [CommandMethod("SS_SPACEGRID", CommandFlags.Modal)]
        public void RunCompSpaceGrid() => ExecuteParametricComponentCommand(ParametricStructureType.SpaceGridTruss);

        [CommandMethod("SS_COMP_BOXBEAM", CommandFlags.Modal)]
        [CommandMethod("SS_BOXGIRDER", CommandFlags.Modal)]
        public void RunCompBoxBeam() => ExecuteParametricComponentCommand(ParametricStructureType.BoxGirderBeam);

        [CommandMethod("SS_COMP_LATTICE", CommandFlags.Modal)]
        [CommandMethod("SS_LATTICECOL", CommandFlags.Modal)]
        public void RunCompLatticeColumn() => ExecuteParametricComponentCommand(ParametricStructureType.LatticeLacedColumn);

        [CommandMethod("SS_COMP_PURLIN", CommandFlags.Modal)]
        [CommandMethod("SS_PURLIN", CommandFlags.Modal)]
        public void RunCompPurlinGirt() => ExecuteParametricComponentCommand(ParametricStructureType.PurlinGirtSystem);

        [CommandMethod("SS_COMP_MONORAIL", CommandFlags.Modal)]
        [CommandMethod("SS_MONORAIL", CommandFlags.Modal)]
        public void RunCompMonorailHoist() => ExecuteParametricComponentCommand(ParametricStructureType.MonorailHoistBeam);

        [CommandMethod("SS_COMP_CHIMNEY", CommandFlags.Modal)]
        [CommandMethod("SS_CHIMNEY", CommandFlags.Modal)]
        public void RunCompChimneyStack() => ExecuteParametricComponentCommand(ParametricStructureType.SteelChimneyStack);

        [CommandMethod("SS_COMP_SKID", CommandFlags.Modal)]
        [CommandMethod("SS_SKID", CommandFlags.Modal)]
        public void RunCompEquipmentSkid() => ExecuteParametricComponentCommand(ParametricStructureType.EquipmentSkidBase);

        [CommandMethod("SS_COMP_SILO", CommandFlags.Modal)]
        [CommandMethod("SS_SILO", CommandFlags.Modal)]
        public void RunCompSteelSilo() => ExecuteParametricComponentCommand(ParametricStructureType.SteelSiloHopper);

        private void ExecuteParametricComponentCommand(ParametricStructureType componentType)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                if (!TryPickInsertionPoint(ed, "\n请拾取参数化构件插入点（回车默认原点 0,0,0）: ", out Point3d origin))
                    return;

                ParametricComponentDesignInput input = CreateDefaultComponentInput(componentType, assignSequenceId: true);
                ParametricComponentResult result = ParametricComponentEngineeringService.Execute(input);

                // 开启事务，在模型空间中同步生成特种参数化构件三维 Solid3d 实体
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    Extended3DSolidBuilders.BuildParametricComponent3D(db, tr, ms, origin, input, result);

                    tr.Commit();
                }

                string outDir = Path.Combine(RootExportDir, "ParametricComponents");
                var (dxfPath, htmlPath, mdPath) = ExportComponentPackage(result, outDir);

                SessionComponents.Add(result);

                ed.WriteMessage($"\n[SteelStructureSuite 特种参数化构件] {input.ComponentId} ({result.ComponentTypeName}) 完成：");
                ed.WriteMessage($"\n  插入点坐标: ({origin.X:F1}, {origin.Y:F1}, {origin.Z:F1}) mm | 已在模型空间生成三维 Solid3d 实体");
                ed.WriteMessage($"\n  最大应力比 η_max = {result.MaxUtilizationRatio:F3} | 综合安全: {(result.IsSafe ? "通过" : "不通过")}");
                ed.WriteMessage($"\n  规范复核: 通过 {result.Review.PassCount} 项 / 警告 {result.Review.WarningCount} 项 / 不通过 {result.Review.FailCount} 项 ({result.Review.OverallStatus})");
                ed.WriteMessage($"\n  执行规范: {result.GoverningCode}");
                ed.WriteMessage($"\n  BOM 项数: {result.BomItems.Count} 项 | 钢材总重: {result.TotalWeightKg:F2} kg");
                ed.WriteMessage($"\n  已输出 DXF 详图: {dxfPath}");
                ed.WriteMessage($"\n  已输出 HTML 报告: {htmlPath}");
                ed.WriteMessage($"\n  已输出 Markdown 计算书: {mdPath}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 特种参数化构件] 执行失败 ({componentType}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 四、联动刷新、统一归并编号、批量报告、批量 DXF 与规范速查命令
        // =====================================================================

        /// <summary>节点主次构件联动检测与一键刷新（打开 ConnectionLinkageSyncWindow 管理窗口）</summary>
        [CommandMethod("SS_CONN_SYNC", CommandFlags.Modal)]
        public void RunConnectionLinkageSync()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                EnsureSessionConnectionsInitialized();

                var win = new ConnectionLinkageSyncWindow(LinkageManager, SessionMemberSnapshots);
                Application.ShowModalWindow(win);

                SyncSessionPackagesFromLinkageManager();

                LinkageSyncReport statusReport = LinkageManager.DetectChanges(SessionMemberSnapshots);
                double maxEta = SessionConnectionPackages.Count > 0
                    ? SessionConnectionPackages.Max(p => p.Calculation?.MaxUtilizationRatio ?? 0.0)
                    : 0.0;

                ed.WriteMessage("\n[SteelStructureSuite 节点联动] 联动监测与刷新窗口已关闭：");
                ed.WriteMessage($"\n  当前追踪节点: {statusReport.TotalTracked} 个 | 已同步(Synced): {statusReport.SyncedCount} 个 | 待刷新(Stale): {statusReport.StaleCount} 个 | 孤立(Orphaned): {statusReport.OrphanedCount} 个 | 全项目 η_max = {maxEta:F3}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 节点联动] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>节点与钢板零件同规格归并统一顺号（打开 ConnectionLinkageSyncWindow 管理窗口）</summary>
        [CommandMethod("SS_CONN_RENUMBER", CommandFlags.Modal)]
        public void RunConnectionUnifiedRenumber()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                EnsureSessionConnectionsInitialized();

                var win = new ConnectionLinkageSyncWindow(LinkageManager, SessionMemberSnapshots);
                Application.ShowModalWindow(win);

                SyncSessionPackagesFromLinkageManager();

                ed.WriteMessage($"\n[SteelStructureSuite 统一归并编号] 联动与归并编号窗口已关闭（当前会话共 {SessionConnectionPackages.Count} 个节点记录）。\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 统一归并编号] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>批量导出全项目节点/支吊架/构件 HTML 与 Markdown 汇总计算书</summary>
        [CommandMethod("SS_CONN_REPORT", CommandFlags.Modal)]
        public void RunBatchEngineeringReports()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string reportRoot = Path.Combine(RootExportDir, "BatchReports");
                string connDir = Path.Combine(reportRoot, "01_Connections");
                string pipeDir = Path.Combine(reportRoot, "02_PipeSupports");
                string compDir = Path.Combine(reportRoot, "03_ParametricComponents");
                Directory.CreateDirectory(connDir);
                Directory.CreateDirectory(pipeDir);
                Directory.CreateDirectory(compDir);

                // 1. 节点汇总计算书（会话为空时默认全套 12 类标准节点）
                List<ConnectionDesignInput> connInputs = SessionConnectionPackages.Count > 0
                    ? SessionConnectionPackages.Select(p => p.Input).ToList()
                    : BuildAllTwelveDefaultConnectionInputs();
                var (connHtmlPath, connMdPath, _) = ConnectionDetailingPipeline.ExecuteBatchAndExport(
                    "SteelStructureSuite 全项目钢结构深化节点汇总计算书",
                    connInputs,
                    connDir);

                // 2. 工业管道支吊架汇总计算书（会话为空时默认全套 8 类）
                List<PipeSupportEngineeringResult> pipeResults = SessionPipeSupports.Count > 0
                    ? SessionPipeSupports.ToList()
                    : BuildAllEightDefaultPipeSupportInputs().Select(PipeSupportEngineeringService.Execute).ToList();
                string pipeHtmlPath = Path.Combine(pipeDir, "工业管道支吊架汇总计算书与复核报告.html");
                string pipeMdPath = Path.Combine(pipeDir, "工业管道支吊架汇总计算书与复核报告.md");
                File.WriteAllText(
                    pipeHtmlPath,
                    PipeSupportEngineeringService.GenerateBatchHtmlReport(pipeResults, "SteelStructureSuite 工业管道支吊架汇总计算书"),
                    new UTF8Encoding(true));
                File.WriteAllText(
                    pipeMdPath,
                    PipeSupportEngineeringService.GenerateBatchMarkdownReport(pipeResults, "SteelStructureSuite 工业管道支吊架汇总计算书"),
                    new UTF8Encoding(true));

                // 3. 特种参数化构件汇总计算书（会话为空时默认全套 8 类）
                List<ParametricComponentResult> compResults = SessionComponents.Count > 0
                    ? SessionComponents.ToList()
                    : BuildAllEightDefaultComponentInputs().Select(ParametricComponentEngineeringService.Execute).ToList();
                string compHtmlPath = Path.Combine(compDir, "特种参数化构件汇总计算书与复核报告.html");
                string compMdPath = Path.Combine(compDir, "特种参数化构件汇总计算书与复核报告.md");
                File.WriteAllText(
                    compHtmlPath,
                    ParametricComponentEngineeringService.GenerateBatchHtmlReport(compResults, "SteelStructureSuite 特种参数化构件汇总计算书"),
                    new UTF8Encoding(true));
                File.WriteAllText(
                    compMdPath,
                    ParametricComponentEngineeringService.GenerateBatchMarkdownReport(compResults, "SteelStructureSuite 特种参数化构件汇总计算书"),
                    new UTF8Encoding(true));

                ed.WriteMessage("\n[SteelStructureSuite 批量汇总计算书] 全项目 HTML 与 Markdown 汇总报告导出完成：");
                ed.WriteMessage($"\n  [深化节点] 共 {connInputs.Count} 项 -> HTML: {connHtmlPath}");
                ed.WriteMessage($"\n                         -> MD:   {connMdPath}");
                ed.WriteMessage($"\n  [管道支吊架] 共 {pipeResults.Count} 项 -> HTML: {pipeHtmlPath}");
                ed.WriteMessage($"\n                           -> MD:   {pipeMdPath}");
                ed.WriteMessage($"\n  [特种构件] 共 {compResults.Count} 项 -> HTML: {compHtmlPath}");
                ed.WriteMessage($"\n                         -> MD:   {compMdPath}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 批量汇总计算书] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>批量导出深化 DXF 施工详图（节点 + 管道支吊架 + 特种参数化构件）</summary>
        [CommandMethod("SS_CONN_DXF", CommandFlags.Modal)]
        public void RunBatchExportDxf()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string dxfRoot = Path.Combine(RootExportDir, "BatchDxf");
                string connDir = Path.Combine(dxfRoot, "01_Connections");
                string pipeDir = Path.Combine(dxfRoot, "02_PipeSupports");
                string compDir = Path.Combine(dxfRoot, "03_ParametricComponents");
                Directory.CreateDirectory(connDir);
                Directory.CreateDirectory(pipeDir);
                Directory.CreateDirectory(compDir);

                var utf8NoBom = new UTF8Encoding(false);

                // 1. 深化节点 DXF
                List<ConnectionDesignInput> connInputs = SessionConnectionPackages.Count > 0
                    ? SessionConnectionPackages.Select(p => p.Input).ToList()
                    : BuildAllTwelveDefaultConnectionInputs();
                var (_, _, connDxfs) = ConnectionDetailingPipeline.ExecuteBatchAndExport(
                    "SteelStructureSuite 深化节点批量出图",
                    connInputs,
                    connDir);

                // 2. 工业管道支吊架 DXF
                List<PipeSupportEngineeringResult> pipeResults = SessionPipeSupports.Count > 0
                    ? SessionPipeSupports.ToList()
                    : BuildAllEightDefaultPipeSupportInputs().Select(PipeSupportEngineeringService.Execute).ToList();
                int pipeDxfCount = 0;
                foreach (PipeSupportEngineeringResult r in pipeResults)
                {
                    string safeId = SanitizeFileName(r.Input?.SupportId ?? $"PS-{pipeDxfCount + 1:D2}");
                    string dxfPath = Path.Combine(pipeDir, $"{safeId}_支吊架施工详图.dxf");
                    File.WriteAllText(dxfPath, r.DxfContent, utf8NoBom);
                    pipeDxfCount++;
                }

                // 3. 特种参数化构件 DXF
                List<ParametricComponentResult> compResults = SessionComponents.Count > 0
                    ? SessionComponents.ToList()
                    : BuildAllEightDefaultComponentInputs().Select(ParametricComponentEngineeringService.Execute).ToList();
                int compDxfCount = 0;
                foreach (ParametricComponentResult r in compResults)
                {
                    string safeId = SanitizeFileName(r.Input?.ComponentId ?? $"GJ-{compDxfCount + 1:D2}");
                    string dxfPath = Path.Combine(compDir, $"{safeId}_构件施工详图.dxf");
                    File.WriteAllText(dxfPath, r.DxfContent, utf8NoBom);
                    compDxfCount++;
                }

                int totalDxf = connDxfs.Count + pipeDxfCount + compDxfCount;
                ed.WriteMessage($"\n[SteelStructureSuite 批量 DXF 详图] 共成功导出 {totalDxf} 份国标 A3 施工详图 (AC1015)：");
                ed.WriteMessage($"\n  深化节点 DXF: {connDxfs.Count} 份 -> {connDir}");
                ed.WriteMessage($"\n  管道支吊架 DXF: {pipeDxfCount} 份 -> {pipeDir}");
                ed.WriteMessage($"\n  特种参数化构件 DXF: {compDxfCount} 份 -> {compDir}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n[SteelStructureSuite 批量 DXF 详图] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>打开帮助与规范速查窗口（HTML 目录视图；窗口内可阅读、默认浏览器打开与导出 HTML）</summary>
        [CommandMethod("SS_STANDARDS", CommandFlags.Modal)]
        public void RunOpenStandardsHandbook()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                Application.ShowModalWindow(new HelpManualWindow());
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\n[SteelStructureSuite 帮助与规范] 执行失败: {ex.Message}\n");
            }
        }

        // =====================================================================
        // 五、交互、台账注册与输出辅助方法
        // =====================================================================

        private static bool TryPickInsertionPoint(Editor ed, string prompt, out Point3d point)
        {
            point = Point3d.Origin;
            var ppo = new PromptPointOptions(prompt)
            {
                AllowNone = true
            };
            PromptPointResult ppr = ed.GetPoint(ppo);
            if (ppr.Status == PromptStatus.Cancel)
                return false;
            if (ppr.Status == PromptStatus.OK)
                point = ppr.Value;
            return true;
        }

        private static string TryPickOptionalMemberHandle(Editor ed, string prompt)
        {
            var peo = new PromptEntityOptions(prompt)
            {
                AllowNone = true
            };
            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status == PromptStatus.OK && !per.ObjectId.IsNull)
                return per.ObjectId.Handle.ToString();
            return string.Empty;
        }

        private static void RegisterConnectionIntoSession(
            ConnectionDesignInput input,
            ConnectionDetailingPackage pkg,
            Point3d insertPt,
            string mainHandle = null,
            string secondaryHandle = null)
        {
            string resolvedMainHandle = string.IsNullOrWhiteSpace(mainHandle) ? $"M-{input.ConnectionId}" : mainHandle;
            string resolvedSecHandle = string.IsNullOrWhiteSpace(secondaryHandle) ? $"S-{input.ConnectionId}" : secondaryHandle;

            MemberSnapshot mainSnap = CreateMemberSnapshot(resolvedMainHandle, input.MainSection, input.MainSteelGrade, insertPt.Z);
            MemberSnapshot secSnap = CreateMemberSnapshot(resolvedSecHandle, input.SecondarySection, input.SecondarySteelGrade, insertPt.Z);

            SessionMemberSnapshots[resolvedMainHandle] = mainSnap;
            SessionMemberSnapshots[resolvedSecHandle] = secSnap;

            LinkageManager.RegisterConnection(input, mainSnap, secSnap, pkg);
            SyncSessionPackagesFromLinkageManager();
        }

        private static void SyncSessionPackagesFromLinkageManager()
        {
            SessionConnectionPackages.Clear();
            foreach (ConnectionLinkRecord rec in LinkageManager.Records)
            {
                if (rec.LatestPackage != null)
                    SessionConnectionPackages.Add(rec.LatestPackage);
            }
        }

        private static MemberSnapshot CreateMemberSnapshot(string handle, SectionProfile section, SteelGrade grade, double elevationMm)
        {
            return new MemberSnapshot
            {
                Handle = handle,
                SectionName = section?.Name ?? "HW300x300x10x15",
                H = section?.H ?? 300,
                B = section?.B ?? 300,
                Tw = section?.Tw ?? 10,
                Tf = section?.Tf ?? 15,
                SteelGrade = grade,
                ElevationMm = elevationMm
            };
        }

        private static void EnsureSessionConnectionsInitialized()
        {
            if (LinkageManager.Records.Count > 0)
            {
                SyncSessionPackagesFromLinkageManager();
                return;
            }

            foreach (ConnectionDesignInput input in BuildAllTwelveDefaultConnectionInputs())
            {
                ConnectionDetailingPackage pkg = ConnectionDetailingPipeline.Execute(input);
                RegisterConnectionIntoSession(input, pkg, Point3d.Origin);
            }
        }

        private static (string DxfPath, string HtmlPath, string MarkdownPath) ExportPipeSupportPackage(
            PipeSupportEngineeringResult result,
            string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            string safeId = SanitizeFileName(result.Input?.SupportId ?? "PS-01");
            string dxfPath = Path.Combine(outputDirectory, $"{safeId}_支吊架施工详图.dxf");
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");
            string mdPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.md");

            File.WriteAllText(dxfPath, result.DxfContent, new UTF8Encoding(false));
            File.WriteAllText(htmlPath, result.HtmlReport, new UTF8Encoding(true));
            File.WriteAllText(mdPath, result.MarkdownReport, new UTF8Encoding(true));
            return (dxfPath, htmlPath, mdPath);
        }

        private static (string DxfPath, string HtmlPath, string MarkdownPath) ExportComponentPackage(
            ParametricComponentResult result,
            string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            string safeId = SanitizeFileName(result.Input?.ComponentId ?? "GJ-01");
            string dxfPath = Path.Combine(outputDirectory, $"{safeId}_构件施工详图.dxf");
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");
            string mdPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.md");

            File.WriteAllText(dxfPath, result.DxfContent, new UTF8Encoding(false));
            File.WriteAllText(htmlPath, result.HtmlReport, new UTF8Encoding(true));
            File.WriteAllText(mdPath, result.MarkdownReport, new UTF8Encoding(true));
            return (dxfPath, htmlPath, mdPath);
        }

        private static string SummarizeClauseReferences(IEnumerable<CalculationStep> steps)
        {
            if (steps == null) return "GB 50017-2017";
            List<string> refs = steps
                .Select(s => s?.ClauseReference)
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .ToList();
            return refs.Count > 0 ? string.Join("；", refs) : "GB 50017-2017 / 16G519";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "ITEM-01";
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }

        // =====================================================================
        // 六、12 类深化节点 / 8 类管道支吊架 / 8 类参数化构件典型工程默认输入
        // =====================================================================

        private static List<ConnectionDesignInput> BuildAllTwelveDefaultConnectionInputs()
        {
            string[] keys = { "EP", "WB", "SP", "GP", "BS", "CB", "DA", "CS", "RG", "CR", "KT", "EB" };
            return keys.Select(k => CreateDefaultConnectionInput(k, assignSequenceId: false)).ToList();
        }

        private static ConnectionDesignInput CreateDefaultConnectionInput(string key, bool assignSequenceId)
        {
            string k = (key ?? "EP").Trim().ToUpperInvariant();
            string seqSuffix = assignSequenceId ? $"{_nodeSeq++:D2}" : "01";

            switch (k)
            {
                case "WB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-WB{seqSuffix}",
                        NodeLabel = "梁柱栓焊混合刚接节点",
                        ConnectionType = ConnectionType.BeamColumnWeldedBoltedMoment,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 220,
                        MomentKnM = 240,
                        AxialKn = 0,
                        PlateThicknessMm = 12,
                        PlateWidthMm = 120,
                        PlateHeightMm = 310,
                        EndClearanceMm = 10,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 16,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 0,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 42,
                        WeldQualityGrade = WeldQualityGrade.Grade1,
                        IsFlangeFullPenetrationWeld = true,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8,
                        WeldAccessHoleRadiusMm = 25
                    };

                case "SP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-SP{seqSuffix}",
                        NodeLabel = "主次梁剪力板高强螺栓铰接节点",
                        ConnectionType = ConnectionType.BeamToBeamShearPlate,
                        MainSection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN350x175x7x11", Shape = SectionShapeType.HBeam, H = 350, B = 175, Tw = 7, Tf = 11 },
                        SeismicIntensity = 0,
                        SeismicFactorGammaRE = 1.0,
                        ShearKn = 135,
                        MomentKnM = 0,
                        AxialKn = 0,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 120,
                        PlateHeightMm = 300,
                        EndClearanceMm = 10,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 70,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        WebFilletLegMm = 6,
                        HasTopCope = true,
                        TopCopeLengthMm = 120,
                        TopCopeDepthMm = 25,
                        CopeFilletRadiusMm = 15
                    };

                case "GP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-GP{seqSuffix}",
                        NodeLabel = "支撑节点板高强螺栓连接节点",
                        ConnectionType = ConnectionType.BraceGussetPlate,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HM150x150x7x10", Shape = SectionShapeType.HBeam, H = 150, B = 150, Tw = 7, Tf = 10 },
                        IntersectionAngleDeg = 45.0,
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = 360,
                        ShearKn = 0,
                        MomentKnM = 0,
                        PlateThicknessMm = 14,
                        PlateWidthMm = 360,
                        PlateHeightMm = 420,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 80,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        WebFilletLegMm = 8
                    };

                case "BS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BS{seqSuffix}",
                        NodeLabel = "钢梁现场高强螺栓拼接节点",
                        ConnectionType = ConnectionType.BeamSpliceBolted,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 180,
                        MomentKnM = 190,
                        AxialKn = 30,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 220,
                        PlateHeightMm = 320,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 70,
                        BoltGaugeMm = 75,
                        FrictionFacesCount = 2
                    };

                case "CB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CB{seqSuffix}",
                        NodeLabel = "外露式钢柱脚深化节点",
                        ConnectionType = ConnectionType.ColumnBasePlate,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        AxialKn = -1200,
                        ShearKn = 120,
                        MomentKnM = 90,
                        PlateThicknessMm = 28,
                        PlateWidthMm = 500,
                        PlateHeightMm = 500,
                        HasShearKey = true,
                        ConcreteGrade = "C30",
                        AnchorBoltDiameterMm = 24,
                        AnchorBoltCount = 4
                    };

                case "DA":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-DA{seqSuffix}",
                        NodeLabel = "梁柱双角钢高强螺栓铰接节点",
                        ConnectionType = ConnectionType.BeamColumnDoubleAngleShear,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 180,
                        MomentKnM = 0,
                        AxialKn = 0,
                        DoubleAngleLegMm = 100,
                        DoubleAngleThicknessMm = 10,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 100,
                        PlateHeightMm = 290,
                        EndClearanceMm = 10,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 70,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 40,
                        FrictionFacesCount = 2
                    };

                case "CS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CS{seqSuffix}",
                        NodeLabel = "钢柱现场翼缘+腹板高强螺栓拼接节点",
                        ConnectionType = ConnectionType.ColumnSpliceBolted,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = -1200,
                        ShearKn = 120,
                        MomentKnM = 140,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 240,
                        PlateHeightMm = 440,
                        ColumnSpliceFillerThicknessMm = 0,
                        FlangeSplicePlateThicknessMm = 16,
                        FlangeSplicePlateWidthMm = 320,
                        FlangeSplicePlateLengthMm = 920,
                        FlangeBoltRowsPerSide = 5,
                        FlangeBoltColumns = 2,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 120,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 2
                    };

                case "RG":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-RG{seqSuffix}",
                        NodeLabel = "门式刚架屋脊双坡外伸端板拼接节点",
                        ConnectionType = ConnectionType.PortalFrameRidgeEndPlate,
                        MainSection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        RoofSlopeRatio = 0.10,
                        MomentKnM = 150,
                        ShearKn = 85,
                        AxialKn = -60,
                        PlateThicknessMm = 22,
                        PlateWidthMm = 220,
                        PlateHeightMm = 610,
                        IsExtendedEndPlate = true,
                        EndPlateTopExtensionMm = 80,
                        EndPlateBottomExtensionMm = 80,
                        HasEndPlateStiffener = true,
                        EndPlateStiffenerThicknessMm = 10,
                        BoltRows = 6,
                        BoltColumns = 2,
                        BoltPitchMm = 80,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 55,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 8,
                        WebFilletLegMm = 8
                    };

                case "CR":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CR{seqSuffix}",
                        NodeLabel = "钢柱悬臂牛腿托座深化节点",
                        ConnectionType = ConnectionType.CantileverCorbelBracket,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 320,
                        MomentKnM = 0,
                        AxialKn = 0,
                        CorbelCantileverLengthMm = 550,
                        CorbelRootDepthMm = 500,
                        CorbelTipDepthMm = 300,
                        PlateThicknessMm = 14,
                        PlateWidthMm = 220,
                        PlateHeightMm = 500,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 16,
                        WeldQualityGrade = WeldQualityGrade.Grade1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 10,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8
                    };

                case "KT":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-KT{seqSuffix}",
                        NodeLabel = "圆管直接相贯焊接K/T型管节点",
                        ConnectionType = ConnectionType.TubularKTJointWelded,
                        MainSection = new SectionProfile { Name = "P299x12", Shape = SectionShapeType.PipeTube, H = 299, B = 299, Tw = 12, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "P168x8", Shape = SectionShapeType.PipeTube, H = 168, B = 168, Tw = 8, Tf = 8 },
                        IntersectionAngleDeg = 45.0,
                        TubularGapMm = 45.0,
                        IsRectangularTubularJoint = false,
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = 260,
                        ShearKn = 0,
                        MomentKnM = 0,
                        WebFilletLegMm = 8
                    };

                case "EB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-EB{seqSuffix}",
                        NodeLabel = "埋入式钢柱脚深化节点",
                        ConnectionType = ConnectionType.ColumnBaseEmbedded,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = -1600,
                        ShearKn = 180,
                        MomentKnM = 220,
                        PlateThicknessMm = 26,
                        PlateWidthMm = 500,
                        PlateHeightMm = 500,
                        EmbeddedDepthMm = 950,
                        EmbeddedConcreteCoverMm = 300,
                        ConcreteGrade = "C35",
                        FoundationWidthMm = 1200,
                        FoundationLengthMm = 1200,
                        FlangeFilletLegMm = 10,
                        WebFilletLegMm = 10
                    };

                default: // "EP"
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-EP{seqSuffix}",
                        NodeLabel = "梁柱外伸端板高强螺栓刚接节点",
                        ConnectionType = ConnectionType.BeamColumnEndPlateMoment,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 160,
                        MomentKnM = 150,
                        AxialKn = 20,
                        PlateThicknessMm = 24,
                        PlateWidthMm = 220,
                        PlateHeightMm = 560,
                        IsExtendedEndPlate = true,
                        EndPlateTopExtensionMm = 80,
                        EndPlateBottomExtensionMm = 80,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 14,
                        HasEndPlateStiffener = true,
                        EndPlateStiffenerThicknessMm = 10,
                        BoltRows = 6,
                        BoltColumns = 2,
                        BoltPitchMm = 80,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 55,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 8,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8
                    };
            }
        }

        private static List<PipeSupportDesignInput> BuildAllEightDefaultPipeSupportInputs()
        {
            ParametricStructureType[] types =
            {
                ParametricStructureType.PipeSpringHanger,
                ParametricStructureType.PipeConstantSpringHanger,
                ParametricStructureType.PipeGuideStopSupport,
                ParametricStructureType.PipeAnchorFixedSupport,
                ParametricStructureType.PipeSlidingPtfeShoe,
                ParametricStructureType.PipeCryogenicInsulatedSupport,
                ParametricStructureType.PipeRiserClampSupport,
                ParametricStructureType.PipeSwayBraceSnubber
            };
            return types.Select(t => CreateDefaultPipeSupportInput(t, assignSequenceId: false)).ToList();
        }

        private static PipeSupportDesignInput CreateDefaultPipeSupportInput(ParametricStructureType supportType, bool assignSequenceId)
        {
            string seq = assignSequenceId ? $"{_pipeSupportSeq++:D2}" : "01";
            switch (supportType)
            {
                case ParametricStructureType.PipeSpringHanger:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-VS{seq}",
                        SupportType = ParametricStructureType.PipeSpringHanger,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        VerticalLoadKn = 22.0,
                        ThermalDispZMm = -18.0,
                        SpringRateNPerMm = 140.0,
                        RodDiameterMm = 20,
                        SpanOrCantileverMm = 1400
                    };
                case ParametricStructureType.PipeConstantSpringHanger:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-PH{seq}",
                        SupportType = ParametricStructureType.PipeConstantSpringHanger,
                        PipeDnMm = 300,
                        PipeOuterDiaMm = 323.9,
                        VerticalLoadKn = 38.0,
                        ThermalDispZMm = -65.0,
                        RodDiameterMm = 24,
                        SpanOrCantileverMm = 1800
                    };
                case ParametricStructureType.PipeGuideStopSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-GD{seq}",
                        SupportType = ParametricStructureType.PipeGuideStopSupport,
                        PipeDnMm = 250,
                        PipeOuterDiaMm = 273.0,
                        VerticalLoadKn = 26.0,
                        LateralForceKn = 14.0,
                        AxialForceKn = 8.0,
                        ThermalDispXMm = 45.0,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeAnchorFixedSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-AN{seq}",
                        SupportType = ParametricStructureType.PipeAnchorFixedSupport,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        VerticalLoadKn = 30.0,
                        AxialForceKn = 45.0,
                        LateralForceKn = 18.0,
                        MomentKnM = 6.5,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-PT{seq}",
                        SupportType = ParametricStructureType.PipeSlidingPtfeShoe,
                        PipeDnMm = 300,
                        PipeOuterDiaMm = 323.9,
                        VerticalLoadKn = 42.0,
                        ThermalDispXMm = 60.0,
                        ThermalDispYMm = 5.0,
                        FrictionCoeff = 0.08,
                        SupportHeightMm = 150,
                        ShoeLengthMm = 400,
                        PlateThicknessMm = 14
                    };
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-CR{seq}",
                        SupportType = ParametricStructureType.PipeCryogenicInsulatedSupport,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        OperatingTempC = -104.0,
                        InsulationThicknessMm = 140.0,
                        VerticalLoadKn = 18.0,
                        CryoBlockAllowableMpa = 1.2,
                        SupportHeightMm = 200,
                        ShoeLengthMm = 350
                    };
                case ParametricStructureType.PipeRiserClampSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-RS{seq}",
                        SupportType = ParametricStructureType.PipeRiserClampSupport,
                        PipeDnMm = 250,
                        PipeOuterDiaMm = 273.0,
                        VerticalLoadKn = 34.0,
                        MomentKnM = 1.5,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeSwayBraceSnubber:
                default:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-SW{seq}",
                        SupportType = ParametricStructureType.PipeSwayBraceSnubber,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        AxialForceKn = 24.0,
                        LateralForceKn = 18.0,
                        RodDiameterMm = 24,
                        SpanOrCantileverMm = 1500
                    };
            }
        }

        private static List<ParametricComponentDesignInput> BuildAllEightDefaultComponentInputs()
        {
            ParametricStructureType[] types =
            {
                ParametricStructureType.SpaceGridTruss,
                ParametricStructureType.BoxGirderBeam,
                ParametricStructureType.LatticeLacedColumn,
                ParametricStructureType.PurlinGirtSystem,
                ParametricStructureType.MonorailHoistBeam,
                ParametricStructureType.SteelChimneyStack,
                ParametricStructureType.EquipmentSkidBase,
                ParametricStructureType.SteelSiloHopper
            };
            return types.Select(t => CreateDefaultComponentInput(t, assignSequenceId: false)).ToList();
        }

        private static ParametricComponentDesignInput CreateDefaultComponentInput(ParametricStructureType type, bool assignSequenceId)
        {
            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(type);
            if (assignSequenceId)
            {
                string prefix = input.ComponentId;
                int dashIdx = prefix.IndexOf('-');
                if (dashIdx > 0) prefix = prefix.Substring(0, dashIdx);
                input.ComponentId = $"{prefix}-{_componentSeq++:D2}";
            }
            return input;
        }
    }
}
