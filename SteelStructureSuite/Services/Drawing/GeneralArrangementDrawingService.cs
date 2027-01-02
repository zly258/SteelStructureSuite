using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Takeoff;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>全模型扫描快照（供 UI 弹窗提前展示构件数、包络与轴网状态）。</summary>
    public sealed class GaModelSnapshot
    {
        public int EntityCount { get; set; }
        public int ParametricCount { get; set; }
        public double MinX { get; set; }
        public double MaxX { get; set; }
        public double MinY { get; set; }
        public double MaxY { get; set; }
        public double MinZ { get; set; }
        public double MaxZ { get; set; }
        public GaGridInfo Grid { get; set; } = new GaGridInfo();
        public List<ObjectId> EntityIds { get; } = new List<ObjectId>();
        public bool HasModel => EntityCount > 0;
    }

    /// <summary>
    /// 全模型总图出图服务：
    /// 统一生成「总平面布置图 / 按标高平面布置图 / 四向立面图 / 轴向剖面图 / 自定义标高剖切图」。
    /// 复用既有图层、文字样式、标注样式、标准图框标题栏、AsdkHlrNativeClient 精确消隐与真实 ACIS 截面提取。
    /// 严禁修改源模型实体与 AxisGridBuilder / AxisGridStorage。
    /// </summary>
    public static class GeneralArrangementDrawingService
    {
        /// <summary>只读扫描模型空间中的 SS_AXIS_GRID 参数/线文字，返回结构轴网（供剖面、详图复用）。</summary>
        public static GaGridInfo ReadAxisGrid(Database db)
        {
            var grid = new GaGridInfo();
            if (db == null) return grid;
            AxisGridParams foundGridParams = null;
            var fallbackLines = new List<AxisGridSourceLine>();
            var fallbackTexts = new List<AxisGridSourceText>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (bt.Has(BlockTableRecord.ModelSpace))
                {
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (ent == null) continue;
                        if (!string.Equals(ent.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (foundGridParams == null &&
                            AxisGridStorage.TryReadPlacedParams(tr, ent, out AxisGridParams gp, out _) &&
                            gp != null)
                        {
                            foundGridParams = gp;
                        }
                        if (ent is Line ln)
                        {
                            fallbackLines.Add(new AxisGridSourceLine
                            {
                                X1 = ln.StartPoint.X,
                                Y1 = ln.StartPoint.Y,
                                X2 = ln.EndPoint.X,
                                Y2 = ln.EndPoint.Y
                            });
                        }
                        else if (ent is DBText txt && !string.IsNullOrWhiteSpace(txt.TextString))
                        {
                            fallbackTexts.Add(new AxisGridSourceText
                            {
                                X = txt.Position.X,
                                Y = txt.Position.Y,
                                Text = txt.TextString
                            });
                        }
                    }
                }
                tr.Commit();
            }
            if (foundGridParams != null)
                grid = GaDrawingPlanner.ExtractGridInfo(foundGridParams);
            else if (fallbackLines.Count > 0)
                grid = GaDrawingPlanner.BuildFallbackGridFromLines(fallbackLines, fallbackTexts, 0.0, 0.0);
            return grid;
        }


        private struct ViewFrame
        {
            public Point3d Origin;
            public Vector3d Right;
            public Vector3d Up;
            /// <summary>指向观察者（相机）的单位向量，匹配 AsdkHlrNativeClient 约定。</summary>
            public Vector3d ViewDir;
            public Func<Point3d, Point2d> Project2d;
            public Func<Point3d, double> DepthFromCut;
        }

        private sealed class CollectedMember
        {
            public ObjectId EntityId;
            public Extents3d Extents;
            public SteelStructureParams Params;
            public string DisplayTag;
            public string SectionText;
            public int LabelPriority;
        }

        /// <summary>扫描当前数据库中全部三维钢结构实体（Solid3d 与参数化 INSERT）及结构轴网。</summary>
        public static GaModelSnapshot ScanModel(Database db)
        {
            var snap = new GaModelSnapshot();
            if (db == null) return snap;

            var disp = UserSettings.GetCadDisplaySettings();
            var skipLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                AxisGridBuilder.LayerName,
                disp.LayerVisible,
                disp.LayerHidden,
                disp.LayerAxis,
                disp.LayerDim,
                disp.LayerFrame
            };

            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            double minZ = double.MaxValue, maxZ = double.MinValue;

            AxisGridParams foundGridParams = null;
            var fallbackLines = new List<AxisGridSourceLine>();
            var fallbackTexts = new List<AxisGridSourceText>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (!bt.Has(BlockTableRecord.ModelSpace)) return snap;
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;

                    // 1. 读取结构轴网（只读调用 AxisGridStorage，不改动轴网实体）
                    if (string.Equals(ent.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (foundGridParams == null &&
                            AxisGridStorage.TryReadPlacedParams(tr, ent, out AxisGridParams gp, out _) &&
                            gp != null)
                        {
                            foundGridParams = gp;
                        }
                        if (ent is Line ln)
                        {
                            fallbackLines.Add(new AxisGridSourceLine
                            {
                                X1 = ln.StartPoint.X,
                                Y1 = ln.StartPoint.Y,
                                X2 = ln.EndPoint.X,
                                Y2 = ln.EndPoint.Y
                            });
                        }
                        else if (ent is DBText txt && !string.IsNullOrWhiteSpace(txt.TextString))
                        {
                            fallbackTexts.Add(new AxisGridSourceText
                            {
                                X = txt.Position.X,
                                Y = txt.Position.Y,
                                Text = txt.TextString
                            });
                        }
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(ent.Layer) && skipLayers.Contains(ent.Layer))
                        continue;

                    // 2. 收集全部三维实体与参数化块引用
                    bool isSolid = ent is Solid3d;
                    bool isInsert = ent is BlockReference;
                    if (!isSolid && !isInsert) continue;

                    bool hasParam = SteelDataStorage.TryReadParams(ent, out SteelStructureParams prm) && prm != null;
                    if (isInsert && !hasParam) continue;

                    Extents3d ext;
                    try
                    {
                        ext = ent.GeometricExtents;
                    }
                    catch
                    {
                        continue;
                    }

                    if (ext.MaxPoint.X <= ext.MinPoint.X + 0.1 &&
                        ext.MaxPoint.Y <= ext.MinPoint.Y + 0.1 &&
                        ext.MaxPoint.Z <= ext.MinPoint.Z + 0.1)
                        continue;

                    snap.EntityIds.Add(id);
                    snap.EntityCount++;
                    if (hasParam) snap.ParametricCount++;

                    minX = Math.Min(minX, ext.MinPoint.X);
                    maxX = Math.Max(maxX, ext.MaxPoint.X);
                    minY = Math.Min(minY, ext.MinPoint.Y);
                    maxY = Math.Max(maxY, ext.MaxPoint.Y);
                    minZ = Math.Min(minZ, ext.MinPoint.Z);
                    maxZ = Math.Max(maxZ, ext.MaxPoint.Z);
                }
                tr.Commit();
            }

            if (snap.EntityCount > 0)
            {
                snap.MinX = minX; snap.MaxX = maxX;
                snap.MinY = minY; snap.MaxY = maxY;
                snap.MinZ = minZ; snap.MaxZ = maxZ;
            }

            if (foundGridParams != null)
            {
                snap.Grid = GaDrawingPlanner.ExtractGridInfo(foundGridParams);
            }
            else if (fallbackLines.Count > 0)
            {
                snap.Grid = GaDrawingPlanner.BuildFallbackGridFromLines(
                    fallbackLines, fallbackTexts, snap.MinZ, snap.MaxZ);
            }

            // 无三维轴网标高时，若模型有高度则补齐底/顶标高便于立面图标高符号输出
            if (snap.EntityCount > 0 && !snap.Grid.HasLevels && snap.MaxZ > snap.MinZ + 50.0)
            {
                snap.Grid.Levels.Add(new GaLevelMark
                {
                    ElevationMm = snap.MinZ,
                    Label = GaDrawingPlanner.FormatElevationLabel(snap.MinZ)
                });
                snap.Grid.Levels.Add(new GaLevelMark
                {
                    ElevationMm = snap.MaxZ,
                    Label = GaDrawingPlanner.FormatElevationLabel(snap.MaxZ)
                });
            }

            return snap;
        }

        /// <summary>执行全模型总图出图（写入当前 DWG 或新建独立 DWG 文件）。</summary>
        public static GaDrawingResult Generate(
            Database sourceDb,
            GaModelSnapshot snapshot,
            GaDrawingOptions options,
            Point3d insertOrigin)
        {
            var result = new GaDrawingResult();
            if (sourceDb == null || snapshot == null || !snapshot.HasModel)
            {
                result.Warnings.Add("当前图纸未检测到可出图的三维钢结构实体。");
                return result;
            }
            if (options == null) options = new GaDrawingOptions();

            List<GaSheetRequest> requests = GaDrawingPlanner.BuildSheetPlan(
                options, snapshot.Grid,
                snapshot.MinX, snapshot.MaxX,
                snapshot.MinY, snapshot.MaxY,
                snapshot.MinZ, snapshot.MaxZ);

            if (requests.Count == 0)
            {
                result.Warnings.Add("未勾选任何总图视图，已取消出图。");
                return result;
            }

            result.ModelEntityCount = snapshot.EntityCount;
            result.HasAxisGrid = snapshot.Grid != null && snapshot.Grid.HasAxes;

            bool toNewDwg = options.OutputToNewDwgFile && !string.IsNullOrWhiteSpace(options.NewDwgFilePath);
            string targetPath = toNewDwg ? SteelHlrDrawingService.NormalizeDwgPath(options.NewDwgFilePath) : string.Empty;

            if (toNewDwg && options.SplitDwgPerSheet)
            {
                GenerateSplitPerSheetDwgFiles(sourceDb, snapshot, options, requests, targetPath, result);
                return result;
            }

            if (toNewDwg)
            {
                using (Database outDb = new Database(true, true))
                using (WorkingDatabaseScope.Use(outDb))
                {
                    SteelHlrDrawingService.EnsureMetricDatabase(outDb);
                    GenerateIntoDatabase(sourceDb, outDb, snapshot, options, requests, Point3d.Origin, result);
                    string dir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                    SteelHlrDrawingService.SaveDatabaseToDwg(outDb, targetPath);
                    if (options.ExportPdf && result.Sheets.Count > 0)
                    {
                        TryExportGaPdf(outDb, result.Sheets, options, targetPath, result);
                    }
                }
                result.OutputPath = targetPath;
                result.OutputPaths.Add(targetPath);
            }
            else
            {
                GenerateIntoDatabase(sourceDb, sourceDb, snapshot, options, requests, insertOrigin, result);
                if (options.ExportPdf && result.Sheets.Count > 0)
                {
                    string pdfPath = !string.IsNullOrWhiteSpace(options.PdfOutputPath)
                        ? options.PdfOutputPath
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SteelStructureSuite_GA.pdf");
                    TryExportGaPdf(sourceDb, result.Sheets, options, pdfPath, result);
                }
            }

            return result;
        }

        private static void TryExportGaPdf(
            Database db,
            List<GaSheetSummary> sheets,
            GaDrawingOptions options,
            string pdfPath,
            GaDrawingResult result)
        {
            try
            {
                var frames = new List<PdfSheetFrame>();
                foreach (GaSheetSummary s in sheets)
                {
                    SteelHlrDrawingService.GetStandardSheetPaperMm(
                        SteelHlrDrawingService.NormalizeSheetSizeName(s.SheetSizeName, options.SheetSizeName),
                        out double pw, out double ph);
                    frames.Add(new PdfSheetFrame
                    {
                        Title = s.DrawingNo + " " + s.Title,
                        OriginX = s.OriginX,
                        OriginY = s.OriginY,
                        FrameWidth = s.FrameWidth,
                        FrameHeight = s.FrameHeight,
                        PaperWidthMm = pw,
                        PaperHeightMm = ph
                    });
                }
                if (frames.Count == 0) return;
                result.PdfOutputPaths.AddRange(ModelSpacePdfExporter.ExportFramesToPdf(
                    db, frames, pdfPath, options.PdfSplitPerSheet, 4.0, options.MonochromePdf));
            }
            catch (Exception ex)
            {
                result.Warnings.Add("导出 PDF 失败：" + ex.Message);
            }
        }

        private static void GenerateSplitPerSheetDwgFiles(
            Database sourceDb,
            GaModelSnapshot snapshot,
            GaDrawingOptions options,
            List<GaSheetRequest> requests,
            string targetPath,
            GaDrawingResult result)
        {
            string dir = !string.IsNullOrWhiteSpace(options.SplitDwgDirectory)
                ? options.SplitDwgDirectory.Trim()
                : (Path.GetDirectoryName(targetPath) ?? string.Empty);
            if (string.IsNullOrWhiteSpace(dir))
                dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            Directory.CreateDirectory(dir);

            foreach (GaSheetRequest req in requests)
            {
                string fileName = SteelHlrDrawingService.SanitizeFileName(req.DrawingNo + "_" + req.Title, "总图") + ".dwg";
                string sheetPath = Path.Combine(dir, fileName);
                using (Database outDb = new Database(true, true))
                using (WorkingDatabaseScope.Use(outDb))
                {
                    SteelHlrDrawingService.EnsureMetricDatabase(outDb);
                    GenerateIntoDatabase(sourceDb, outDb, snapshot, options,
                        new List<GaSheetRequest> { req }, Point3d.Origin, result,
                        allRequestsForMarks: requests, renderIndexAndBom: false);
                    SteelHlrDrawingService.SaveDatabaseToDwg(outDb, sheetPath);
                    if (options.ExportPdf)
                    {
                        var last = result.Sheets.Count > 0 ? result.Sheets[result.Sheets.Count - 1] : null;
                        if (last != null)
                            TryExportGaPdf(outDb, new List<GaSheetSummary> { last }, options,
                                Path.ChangeExtension(sheetPath, ".pdf"), result);
                    }
                }
                result.OutputPaths.Add(sheetPath);
            }

            if (options.IncludeIndexAndBomSheet && result.Sheets.Count > 0)
            {
                string indexPath = Path.Combine(dir, "GA-INDEX.dwg");
                using (Database outDb = new Database(true, true))
                using (WorkingDatabaseScope.Use(outDb))
                {
                    SteelHlrDrawingService.EnsureMetricDatabase(outDb);
                    GenerateIntoDatabase(sourceDb, outDb, snapshot, options,
                        new List<GaSheetRequest>(), Point3d.Origin, result,
                        allRequestsForMarks: requests, renderIndexAndBom: true);
                    SteelHlrDrawingService.SaveDatabaseToDwg(outDb, indexPath);
                }
                result.OutputPaths.Add(indexPath);
            }
            result.OutputPath = dir;
        }

        private static void GenerateIntoDatabase(
            Database sourceDb,
            Database targetDb,
            GaModelSnapshot snapshot,
            GaDrawingOptions options,
            List<GaSheetRequest> requests,
            Point3d origin,
            GaDrawingResult result,
            IList<GaSheetRequest> allRequestsForMarks = null,
            bool renderIndexAndBom = true)
        {
            SteelHlrDrawingService.EnsureDrawingLayers(targetDb);
            ObjectId textStyleId = SteelHlrDrawingService.EnsureSimSunTextStyle(targetDb);
            EnsureGridLayerInTarget(targetDb);

            // 尝试初始化原生 AsdkHlrApi（AutoCAD R23/R24/R25 精确 ACIS 消隐）
            AsdkHlrNativeClient nativeHlr = null;
            if (AsdkHlrNativeClient.TryCreate(out AsdkHlrNativeClient hlrClient, out string hlrErr))
            {
                nativeHlr = hlrClient;
                result.UsedNativeHlr = true;
            }
            else if (!string.IsNullOrWhiteSpace(hlrErr))
            {
                result.Warnings.Add($"原生 HLR 消隐不可用，已回退至轮廓投影模式：{hlrErr}");
            }

            // 预读成员信息（避免每张图纸重复读扩展字典）
            List<CollectedMember> members = ReadMembers(sourceDb, snapshot.EntityIds);
            SteelHlrDrawingService.GetStandardSheetPaperMm(
                SteelHlrDrawingService.NormalizeSheetSizeName(options.SheetSizeName, "A1"),
                out double paperW, out double paperH);

            double curX = origin.X;
            double maxScale = 20.0;

            using (Transaction srcTr = sourceDb.TransactionManager.StartTransaction())
            {
                // 打开源实体只读列表供原生 HLR 与剖切共享
                var sourceEntities = new Dictionary<ObjectId, Entity>();
                foreach (var mem in members)
                {
                    if (mem.EntityId.IsNull || mem.EntityId.IsErased) continue;
                    Entity ent = srcTr.GetObject(mem.EntityId, OpenMode.ForRead, false) as Entity;
                    if (ent != null) sourceEntities[mem.EntityId] = ent;
                }

                // 收集本次生成的竖向剖面索引（供总平面/标高平面图画剖切线与编号气泡）
                List<GaSheetRequest> verticalSections = (allRequestsForMarks ?? requests)
                    .Where(r => r.ViewKind == GaViewKind.SectionAxisX || r.ViewKind == GaViewKind.SectionAxisY)
                    .ToList();

                for (int i = 0; i < requests.Count; i++)
                {
                    GaSheetRequest req = requests[i];
                    var sheetOrigin = new Point3d(curX, origin.Y, 0);

                    GaSheetSummary summary = RenderSingleSheet(
                        targetDb,
                        snapshot,
                        members,
                        sourceEntities,
                        req,
                        verticalSections,
                        options,
                        sheetOrigin,
                        paperW,
                        paperH,
                        textStyleId,
                        nativeHlr,
                        result.Warnings);

                    if (summary != null)
                    {
                        result.Sheets.Add(summary);
                        maxScale = Math.Max(maxScale, summary.Scale);
                        curX += summary.FrameWidth + Math.Max(3000.0, summary.FrameWidth * 0.08);
                    }
                }

                // 可选：在最右侧追加图纸目录与钢材构件汇总表
                if (renderIndexAndBom && options.IncludeIndexAndBomSheet && result.Sheets.Count > 0)
                {
                    RenderIndexAndBomSheet(
                        targetDb,
                        sourceDb,
                        snapshot,
                        members,
                        result.Sheets,
                        options,
                        new Point3d(curX, origin.Y, 0),
                        paperW,
                        paperH,
                        maxScale,
                        textStyleId);
                }

                srcTr.Commit();
            }

            // 清理原生 HLR 内部缓存
            if (nativeHlr != null)
            {
                try { nativeHlr.CleanCache(); } catch { /* 忽略清理异常 */ }
            }
        }

        private static List<CollectedMember> ReadMembers(Database sourceDb, IList<ObjectId> ids)
        {
            var list = new List<CollectedMember>();
            using (Transaction tr = sourceDb.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;
                    Extents3d ext;
                    try { ext = ent.GeometricExtents; } catch { continue; }

                    SteelStructureParams prm = null;
                    SteelDataStorage.TryReadParams(ent, out prm);
                    string tag = prm != null && !string.IsNullOrWhiteSpace(prm.Tag) ? prm.Tag.Trim() : string.Empty;
                    string sec = prm != null ? (prm.PrimarySectionDisplayName ?? string.Empty).Trim() : string.Empty;
                    int prio = 1;
                    if (prm != null)
                    {
                        string tname = prm.StructureType.ToString();
                        if (tname.Contains("Column")) prio = 4;
                        else if (tname.Contains("Beam") || tname.Contains("Rafter") || tname.Contains("Truss")) prio = 3;
                        else if (tname.Contains("Plate")) prio = 0;
                        else prio = 2;
                    }

                    list.Add(new CollectedMember
                    {
                        EntityId = id,
                        Extents = ext,
                        Params = prm,
                        DisplayTag = tag,
                        SectionText = sec,
                        LabelPriority = prio
                    });
                }
                tr.Commit();
            }
            return list;
        }

        private static GaSheetSummary RenderSingleSheet(
            Database targetDb,
            GaModelSnapshot snapshot,
            List<CollectedMember> members,
            Dictionary<ObjectId, Entity> sourceEntities,
            GaSheetRequest req,
            List<GaSheetRequest> verticalSections,
            GaDrawingOptions options,
            Point3d sheetOrigin,
            double paperW,
            double paperH,
            ObjectId textStyleId,
            AsdkHlrNativeClient nativeHlr,
            List<string> warnings)
        {
            var disp = UserSettings.GetCadDisplaySettings();
            ViewFrame vf = BuildViewFrame(req, snapshot);

            // 筛选当前视图/剖切板带内可见的实体
            var filtered = new List<CollectedMember>();
            var filteredEntities = new List<Entity>();
            foreach (var mem in members)
            {
                if (!sourceEntities.TryGetValue(mem.EntityId, out Entity ent)) continue;
                if (!IsMemberInViewSlab(mem, req, vf)) continue;
                filtered.Add(mem);
                filteredEntities.Add(ent);
            }

            // 计算视图真实 2D 包络（合并模型投影与相关轴网/标高范围）
            ComputeViewBounds(snapshot, filtered, req, vf, out double minU, out double maxU, out double minV, out double maxV);
            double viewW = Math.Max(500.0, maxU - minU);
            double viewH = Math.Max(500.0, maxV - minV);

            // 预留图框内边距、双道尺寸、轴号气泡、标高符号与标题栏空间
            double borderLeft = 25.0;
            double borderOther = 10.0;
            double padLeftPaper = 32.0;
            double padRightPaper = 28.0;
            double padBottomPaper = 48.0;
            double padTopPaper = 22.0;
            double availPaperW = Math.Max(80.0, paperW - borderLeft - borderOther - padLeftPaper - padRightPaper);
            double availPaperH = Math.Max(60.0, paperH - borderOther * 2.0 - padBottomPaper - padTopPaper - 12.0);

            double scale = options.AutoScale
                ? GaDrawingPlanner.PickStandardScale(viewW, viewH, availPaperW, availPaperH)
                : Math.Max(1.0, options.DrawingScale);

            double frameW = paperW * scale;
            double frameH = paperH * scale;
            double textH = Math.Max(2.5, disp.BaseTextHeightMm) * scale;
            double dimStep = 2.6 * textH;

            // 让视图几何居中落在可绘区域（左侧留轴号/标高/尺寸，底部留轴号/双道尺寸，右下留标题栏）
            double plotMinX = sheetOrigin.X + (borderLeft + padLeftPaper) * scale;
            double plotMaxX = sheetOrigin.X + frameW - (borderOther + padRightPaper) * scale;
            double plotMinY = sheetOrigin.Y + (borderOther + padBottomPaper) * scale;
            double plotMaxY = sheetOrigin.Y + frameH - (borderOther + padTopPaper) * scale;
            double plotCx = 0.5 * (plotMinX + plotMaxX);
            double plotCy = 0.5 * (plotMinY + plotMaxY) + 4.0 * scale;

            double viewCx = 0.5 * (minU + maxU);
            double viewCy = 0.5 * (minV + maxV);
            var offset2d = new Point2d(plotCx - viewCx, plotCy - viewCy);

            // 1. 提取剖切面真实 ACIS 截面轮廓（仅限标高平面图与剖面/水平剖切图）
            var cutLoops = new List<List<Point2d>>();
            var cutOpenSegs = new List<Tuple<Point2d, Point2d>>();
            if (req.IsSectionCut)
            {
                Vector3d cutNormal = -vf.ViewDir; // 沿观察方向（从剖面切向后方）
                Plane cutPlane = new Plane(vf.Origin, cutNormal);
                foreach (var mem in filtered)
                {
                    if (!sourceEntities.TryGetValue(mem.EntityId, out Entity ent)) continue;
                    try
                    {
                        if (ent is Solid3d s3d)
                        {
                            SteelHlrDrawingService.ExtractSolidSectionLoops(s3d, cutPlane, vf.Project2d, cutLoops, cutOpenSegs);
                        }
                        else if (mem.Params != null)
                        {
                            using (Solid3d temp = SteelStructureBuilder.BuildCombinedSolid(mem.Params))
                            {
                                if (temp != null)
                                    SteelHlrDrawingService.ExtractSolidSectionLoops(temp, cutPlane, vf.Project2d, cutLoops, cutOpenSegs);
                            }
                        }
                    }
                    catch
                    {
                        // 单个构件无法求交时不中断整张总图
                    }
                }
            }

            using (Transaction tr = targetDb.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(targetDb.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                // 2. 投影全模型（或板带内）构件：优先原生 AsdkHlrApi 精确消隐
                int hlrVisibleCount = 0;
                if (nativeHlr != null && filteredEntities.Count > 0)
                {
                    try
                    {
                        // 对平面/剖面/立面：将 Solid3d 直接交由原生 HLR 投影；参数化 BlockReference 用独立 Solid 副本
                        var hlrInputs = new List<Entity>();
                        var tempSolids = new List<Solid3d>();
                        foreach (var mem in filtered)
                        {
                            if (!sourceEntities.TryGetValue(mem.EntityId, out Entity ent)) continue;
                            if (ent is Solid3d s3d)
                            {
                                hlrInputs.Add(s3d);
                            }
                            else if (mem.Params != null)
                            {
                                Solid3d tmp = null;
                                try
                                {
                                    tmp = SteelStructureBuilder.BuildCombinedSolid(mem.Params);
                                    if (tmp != null)
                                    {
                                        tempSolids.Add(tmp);
                                        hlrInputs.Add(tmp);
                                    }
                                }
                                catch
                                {
                                    tmp?.Dispose();
                                }
                            }
                        }

                        if (hlrInputs.Count > 0)
                        {
                            var hlrRes = nativeHlr.ProjectSolidsToBlock(
                                ms,
                                hlrInputs,
                                vf.Origin,
                                vf.ViewDir,
                                vf.Up,
                                offset2d,
                                options.IncludeHiddenLines || IsHiddenEnabledForView(options, req.ViewKind),
                                disp.LayerVisible,
                                disp.LayerHidden,
                                hideTangents: true,
                                uniteSolids: false);
                            hlrVisibleCount = hlrRes.VisibleCount;
                        }

                        foreach (var tmp in tempSolids)
                        {
                            try { tmp.Dispose(); } catch { }
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings.Add($"{req.DrawingNo} 原生 HLR 投影失败，已回退轮廓投影：{ex.Message}");
                    }
                }

                // 回退：若原生 HLR 不可用或无可见输出，用真实包围盒投影轮廓保证总图完整可读
                if (hlrVisibleCount == 0 && filtered.Count > 0)
                {
                    foreach (var mem in filtered)
                    {
                        DrawProjectedExtentsOutline(tr, ms, mem.Extents, vf.Project2d, offset2d, disp.LayerVisible);
                    }
                }

                // 3. 叠加剖切截面轮廓（加粗主线 + 可选 ANSI31 剖面填充）
                if (cutLoops.Count > 0 || cutOpenSegs.Count > 0)
                {
                    DrawSectionCutOverlay(tr, ms, cutLoops, cutOpenSegs, offset2d, disp.LayerVisible, options.IncludeCutHatch, scale);
                }

                // 4. 绘制结构轴网线 + 轴号气泡
                double drawMinX = minU + offset2d.X;
                double drawMaxX = maxU + offset2d.X;
                double drawMinY = minV + offset2d.Y;
                double drawMaxY = maxV + offset2d.Y;
                if (options.IncludeAxisLines)
                {
                    DrawSheetAxesAndBubbles(
                        tr, ms, snapshot.Grid, req, vf, offset2d,
                        drawMinX, drawMaxX, drawMinY, drawMaxY,
                        textStyleId, textH, dimStep, scale);
                }

                // 5. 绘制剖切索引符号（仅在平面布置图上标注本次生成的轴向剖面线）
                if (options.IncludeSectionMarksOnPlan &&
                    (req.ViewKind == GaViewKind.PlanOverall || req.ViewKind == GaViewKind.PlanLevel) &&
                    verticalSections.Count > 0)
                {
                    DrawSectionMarksOnPlan(
                        tr, ms, verticalSections, vf, offset2d,
                        drawMinX, drawMaxX, drawMinY, drawMaxY,
                        textStyleId, textH, disp.LayerAxis, dimStep, scale);
                }

                // 6. 绘制国标尺寸（开间/进深链式 + 轴线总尺寸 + 外包总尺寸；立面/剖面补层高 + 总高）
                if (options.IncludeDimensions)
                {
                    DrawSheetDimensions(
                        tr, ms, snapshot.Grid, req, vf, offset2d,
                        drawMinX, drawMaxX, drawMinY, drawMaxY,
                        textH, dimStep, disp.LayerDim, disp.DimStyleName);
                }

                // 7. 绘制国标标高符号（立面图与竖向剖面图）
                if (options.IncludeLevelMarks && IsElevationOrVerticalSection(req.ViewKind))
                {
                    DrawLevelMarkers(
                        tr, ms, snapshot.Grid, vf, offset2d,
                        drawMinX, drawMaxX,
                        textStyleId, textH, disp.LayerDim, scale);
                }

                // 8. 构件位号与截面标注（真实包围盒防重叠 + 避让钢构件轮廓与左侧尺寸链）
                if (options.IncludeMemberTags)
                {
                    DrawMemberTags(
                        tr, ms, filtered, vf, offset2d,
                        drawMinX, drawMaxX, drawMinY, drawMaxY,
                        textStyleId, textH * 0.62, disp.LayerDim);
                }

                // 9. 视图标题与比例（紧贴轴号气泡下方）
                string viewTitleText = $"{req.Title}  1:{scale:0.#}";
                double titleY = drawMinY - (options.IncludeDimensions ? dimStep * 3.15 : dimStep * 1.4) - textH * 2.6;
                SteelHlrDrawingService.AppendCenteredSimSunText(
                    tr, ms,
                    new Point3d(plotCx, Math.Max(sheetOrigin.Y + borderOther * scale + textH * 1.5, titleY), 0),
                    viewTitleText, textStyleId, textH * 1.15, disp.LayerFrame);

                // 10. 标准图框与标题栏（复用 SteelHlrDrawingService 统一规范）
                var frameMeta = new SteelStructureParams
                {
                    Tag = req.DrawingNo,
                    Material = "Q355B"
                };
                var frameOpts = new DrawingGenerationOptions
                {
                    SheetSizeName = options.SheetSizeName,
                    ProjectName = options.ProjectName,
                    DrawingNoPrefix = string.Empty,
                    Designer = options.Designer,
                    Reviewer = options.Reviewer,
                    Approver = options.Approver,
                    CustomSheetTitle = req.Title
                };
                SteelHlrDrawingService.DrawStandardSheetFrameAndTitleBlock(
                    tr, ms, frameMeta, sheetOrigin,
                    SteelHlrDrawingService.NormalizeSheetSizeName(options.SheetSizeName, "A1"),
                    frameW, frameH, borderLeft * scale, borderOther * scale,
                    textStyleId, textH, scale,
                    req.Title,
                    $"共 {filtered.Count} 件",
                    frameOpts);

                tr.Commit();
            }

            return new GaSheetSummary
            {
                DrawingNo = req.DrawingNo,
                Title = req.Title,
                SheetSizeName = SteelHlrDrawingService.NormalizeSheetSizeName(options.SheetSizeName, "A1"),
                Scale = scale,
                ProjectedCount = filtered.Count,
                CutLoopCount = cutLoops.Count + cutOpenSegs.Count,
                OriginX = sheetOrigin.X,
                OriginY = sheetOrigin.Y,
                FrameWidth = frameW,
                FrameHeight = frameH
            };
        }

        private static ViewFrame BuildViewFrame(GaSheetRequest req, GaModelSnapshot snapshot)
        {
            double cx = 0.5 * (snapshot.MinX + snapshot.MaxX);
            double cy = 0.5 * (snapshot.MinY + snapshot.MaxY);
            double cz = 0.5 * (snapshot.MinZ + snapshot.MaxZ);

            Point3d origin;
            Vector3d right;
            Vector3d up;
            Vector3d viewDir;

            switch (req.ViewKind)
            {
                case GaViewKind.PlanOverall:
                case GaViewKind.PlanLevel:
                case GaViewKind.SectionLevelZ:
                    origin = new Point3d(cx, cy, req.CutPlaneCoordMm);
                    right = Vector3d.XAxis;
                    up = Vector3d.YAxis;
                    viewDir = Vector3d.ZAxis;
                    break;
                case GaViewKind.ElevationFront:
                    origin = new Point3d(cx, snapshot.MinY, cz);
                    right = Vector3d.XAxis;
                    up = Vector3d.ZAxis;
                    viewDir = -Vector3d.YAxis;
                    break;
                case GaViewKind.ElevationBack:
                    origin = new Point3d(cx, snapshot.MaxY, cz);
                    right = -Vector3d.XAxis;
                    up = Vector3d.ZAxis;
                    viewDir = Vector3d.YAxis;
                    break;
                case GaViewKind.ElevationLeft:
                    origin = new Point3d(snapshot.MinX, cy, cz);
                    right = -Vector3d.YAxis;
                    up = Vector3d.ZAxis;
                    viewDir = -Vector3d.XAxis;
                    break;
                case GaViewKind.ElevationRight:
                    origin = new Point3d(snapshot.MaxX, cy, cz);
                    right = Vector3d.YAxis;
                    up = Vector3d.ZAxis;
                    viewDir = Vector3d.XAxis;
                    break;
                case GaViewKind.SectionAxisX:
                    origin = new Point3d(req.CutPlaneCoordMm, cy, cz);
                    right = Vector3d.YAxis;
                    up = Vector3d.ZAxis;
                    viewDir = Vector3d.XAxis;
                    break;
                case GaViewKind.SectionAxisY:
                default:
                    origin = new Point3d(cx, req.CutPlaneCoordMm, cz);
                    right = Vector3d.XAxis;
                    up = Vector3d.ZAxis;
                    viewDir = -Vector3d.YAxis;
                    break;
            }

            Point3d o = origin;
            Vector3d r = right;
            Vector3d u = up;
            Vector3d v = viewDir;
            return new ViewFrame
            {
                Origin = o,
                Right = r,
                Up = u,
                ViewDir = v,
                Project2d = pt =>
                {
                    Vector3d d = pt - o;
                    return new Point2d(d.DotProduct(r), d.DotProduct(u));
                },
                // 正深度表示位于剖切面后方（视线延伸方向 -viewDir）
                DepthFromCut = pt => (pt - o).DotProduct(-v)
            };
        }

        private static bool IsMemberInViewSlab(CollectedMember mem, GaSheetRequest req, ViewFrame vf)
        {
            if (req.ViewKind == GaViewKind.PlanOverall ||
                req.ViewKind == GaViewKind.ElevationFront ||
                req.ViewKind == GaViewKind.ElevationBack ||
                req.ViewKind == GaViewKind.ElevationLeft ||
                req.ViewKind == GaViewKind.ElevationRight)
            {
                return true;
            }

            Extents3d e = mem.Extents;
            if (req.ViewKind == GaViewKind.PlanLevel || req.ViewKind == GaViewKind.SectionLevelZ)
            {
                return e.MaxPoint.Z >= req.SlabLowMm && e.MinPoint.Z <= req.SlabHighMm;
            }

            // 竖向剖面：仅保留位于剖切面及视线后方 LookDepthMm 内的构件
            double dMin = double.MaxValue, dMax = double.MinValue;
            Point3d[] cs = GetBoxCorners(e);
            foreach (var c in cs)
            {
                double d = vf.DepthFromCut(c);
                if (d < dMin) dMin = d;
                if (d > dMax) dMax = d;
            }
            return dMax >= -50.0 && dMin <= Math.Max(1000.0, req.LookDepthMm);
        }

        private static void ComputeViewBounds(
            GaModelSnapshot snap,
            List<CollectedMember> members,
            GaSheetRequest req,
            ViewFrame vf,
            out double minU, out double maxU,
            out double minV, out double maxV)
        {
            minU = double.MaxValue; maxU = double.MinValue;
            minV = double.MaxValue; maxV = double.MinValue;

            var sourceBoxes = members.Count > 0
                ? members.Select(m => m.Extents)
                : new[] { new Extents3d(new Point3d(snap.MinX, snap.MinY, snap.MinZ), new Point3d(snap.MaxX, snap.MaxY, snap.MaxZ)) };

            foreach (var ext in sourceBoxes)
            {
                foreach (var c in GetBoxCorners(ext))
                {
                    Point2d p = vf.Project2d(c);
                    if (p.X < minU) minU = p.X;
                    if (p.X > maxU) maxU = p.X;
                    if (p.Y < minV) minV = p.Y;
                    if (p.Y > maxV) maxV = p.Y;
                }
            }

            // 合并相关轴网坐标，确保所有轴线完整落在图框范围内
            if (snap.Grid != null && snap.Grid.HasAxes)
            {
                bool isPlan = IsPlanLike(req.ViewKind);
                bool usesX = isPlan || req.ViewKind == GaViewKind.ElevationFront || req.ViewKind == GaViewKind.ElevationBack || req.ViewKind == GaViewKind.SectionAxisY;
                bool usesY = isPlan || req.ViewKind == GaViewKind.ElevationLeft || req.ViewKind == GaViewKind.ElevationRight || req.ViewKind == GaViewKind.SectionAxisX;

                if (usesX && snap.Grid.XAxes.Count > 0)
                {
                    foreach (var ax in snap.Grid.XAxes)
                    {
                        double u = vf.Project2d(new Point3d(ax.CoordMm, snap.MinY, snap.MinZ)).X;
                        if (u < minU) minU = u;
                        if (u > maxU) maxU = u;
                    }
                }
                if (usesY && snap.Grid.YAxes.Count > 0)
                {
                    foreach (var ax in snap.Grid.YAxes)
                    {
                        Point2d p = vf.Project2d(new Point3d(snap.MinX, ax.CoordMm, snap.MinZ));
                        if (isPlan)
                        {
                            if (p.Y < minV) minV = p.Y;
                            if (p.Y > maxV) maxV = p.Y;
                        }
                        else
                        {
                            if (p.X < minU) minU = p.X;
                            if (p.X > maxU) maxU = p.X;
                        }
                    }
                }
            }
        }

        private static void DrawProjectedExtentsOutline(
            Transaction tr,
            BlockTableRecord ms,
            Extents3d ext,
            Func<Point3d, Point2d> proj,
            Point2d offset,
            string layer)
        {
            Point3d[] c = GetBoxCorners(ext);
            int[,] edges =
            {
                {0,1},{1,3},{3,2},{2,0},
                {4,5},{5,7},{7,6},{6,4},
                {0,4},{1,5},{2,6},{3,7}
            };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < edges.GetLength(0); i++)
            {
                Point2d a = proj(c[edges[i, 0]]);
                Point2d b = proj(c[edges[i, 1]]);
                if (a.GetDistanceTo(b) < 0.5) continue;
                string key = MakeSegKey(a, b);
                if (!seen.Add(key)) continue;
                SteelHlrDrawingService.AppendLine2D(tr, ms, new Point3d(offset.X, offset.Y, 0), a.X, a.Y, b.X, b.Y, layer);
            }
        }

        private static string MakeSegKey(Point2d a, Point2d b)
        {
            bool swap = a.X > b.X + 1e-3 || (Math.Abs(a.X - b.X) <= 1e-3 && a.Y > b.Y);
            Point2d p1 = swap ? b : a;
            Point2d p2 = swap ? a : b;
            return $"{Math.Round(p1.X, 1)},{Math.Round(p1.Y, 1)}-{Math.Round(p2.X, 1)},{Math.Round(p2.Y, 1)}";
        }

        private static void DrawSectionCutOverlay(
            Transaction tr,
            BlockTableRecord ms,
            List<List<Point2d>> closedLoops,
            List<Tuple<Point2d, Point2d>> openSegs,
            Point2d offset,
            string layer,
            bool addHatch,
            double scale)
        {
            Point3d basePt = new Point3d(offset.X, offset.Y, 0);
            foreach (var loop in closedLoops)
            {
                if (loop == null || loop.Count < 3) continue;
                var pl = new Polyline(loop.Count);
                for (int i = 0; i < loop.Count; i++)
                    pl.AddVertexAt(i, new Point2d(loop[i].X + offset.X, loop[i].Y + offset.Y), 0, 0, 0);
                pl.Closed = true;
                pl.SetDatabaseDefaults(ms.Database);
                pl.Layer = layer;
                pl.Color = Color.FromColorIndex(ColorMethod.ByAci, 1); // 剖切主轮廓红/粗线醒目区分
                pl.LineWeight = LineWeight.LineWeight050;
                ms.AppendEntity(pl);
                tr.AddNewlyCreatedDBObject(pl, true);

                if (addHatch && pl.Area > 20.0 && pl.Area < 5.0e7)
                {
                    try
                    {
                        var hatch = new Hatch();
                        hatch.SetDatabaseDefaults(ms.Database);
                        hatch.Layer = layer;
                        hatch.Color = Color.FromColorIndex(ColorMethod.ByAci, 8);
                        hatch.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31");
                        hatch.PatternScale = Math.Max(0.5, 0.35 * scale);
                        ms.AppendEntity(hatch);
                        tr.AddNewlyCreatedDBObject(hatch, true);
                        var ids = new ObjectIdCollection { pl.ObjectId };
                        hatch.AppendLoop(HatchLoopTypes.Outermost, ids);
                        hatch.EvaluateHatch(true);
                    }
                    catch
                    {
                        // 复杂/自交环跳过填充，保留真实轮廓
                    }
                }
            }

            foreach (var seg in openSegs)
            {
                SteelHlrDrawingService.AppendLine2D(tr, ms, basePt, seg.Item1.X, seg.Item1.Y, seg.Item2.X, seg.Item2.Y, layer);
            }
        }

        private static void DrawSheetAxesAndBubbles(
            Transaction tr,
            BlockTableRecord ms,
            GaGridInfo grid,
            GaSheetRequest req,
            ViewFrame vf,
            Point2d offset,
            double drawMinX, double drawMaxX,
            double drawMinY, double drawMaxY,
            ObjectId textStyleId,
            double textH,
            double dimStep,
            double scale)
        {
            if (grid == null || !grid.HasAxes) return;

            double radius = 2.0 * textH;
            double labelH = textH * 0.9;
            double extPad = dimStep * 2.4;
            bool isPlan = IsPlanLike(req.ViewKind);
            string layer = AxisGridBuilder.LayerName;

            double axisTol = Math.Max(textH * 2.5, (drawMaxX - drawMinX) * 0.02);
            if (isPlan)
            {
                // X 向竖轴线（上下双端气泡），仅绘制落在当前视图范围内的轴网
                foreach (var ax in grid.XAxes)
                {
                    double sx = vf.Project2d(new Point3d(ax.CoordMm, 0, 0)).X + offset.X;
                    if (sx < drawMinX - axisTol || sx > drawMaxX + axisTol) continue;
                    double y0 = drawMinY - extPad;
                    double y1 = drawMaxY + dimStep * 1.1;
                    AppendAxisLine(tr, ms, sx, y0, sx, y1, layer, scale);
                    DrawAxisBubble(tr, ms, sx, y0 - radius, radius, ax.Label, textStyleId, labelH, layer);
                    DrawAxisBubble(tr, ms, sx, y1 + radius, radius, ax.Label, textStyleId, labelH, layer);
                }
                // Y 向横轴线（左右双端气泡）
                foreach (var ay in grid.YAxes)
                {
                    double sy = vf.Project2d(new Point3d(0, ay.CoordMm, 0)).Y + offset.Y;
                    if (sy < drawMinY - axisTol || sy > drawMaxY + axisTol) continue;
                    double x0 = drawMinX - extPad;
                    double x1 = drawMaxX + dimStep * 1.1;
                    AppendAxisLine(tr, ms, x0, sy, x1, sy, layer, scale);
                    DrawAxisBubble(tr, ms, x0 - radius, sy, radius, ay.Label, textStyleId, labelH, layer);
                    DrawAxisBubble(tr, ms, x1 + radius, sy, radius, ay.Label, textStyleId, labelH, layer);
                }
            }
            else
            {
                bool useXAxes = req.ViewKind == GaViewKind.ElevationFront ||
                                req.ViewKind == GaViewKind.ElevationBack ||
                                req.ViewKind == GaViewKind.SectionAxisY;
                List<GaAxisLine> axes = useXAxes ? grid.XAxes : grid.YAxes;
                foreach (var ax in axes)
                {
                    Point3d refPt = useXAxes
                        ? new Point3d(ax.CoordMm, 0, 0)
                        : new Point3d(0, ax.CoordMm, 0);
                    double sx = vf.Project2d(refPt).X + offset.X;
                    if (sx < drawMinX - axisTol || sx > drawMaxX + axisTol) continue;
                    double y0 = drawMinY - extPad;
                    double y1 = drawMaxY + dimStep * 1.0;
                    AppendAxisLine(tr, ms, sx, y0, sx, y1, layer, scale);
                    DrawAxisBubble(tr, ms, sx, y0 - radius, radius, ax.Label, textStyleId, labelH, layer);
                    DrawAxisBubble(tr, ms, sx, y1 + radius, radius, ax.Label, textStyleId, labelH, layer);
                }
            }
        }

        private static void DrawSectionMarksOnPlan(
            Transaction tr,
            BlockTableRecord ms,
            List<GaSheetRequest> verticalSections,
            ViewFrame vf,
            Point2d offset,
            double drawMinX, double drawMaxX,
            double drawMinY, double drawMaxY,
            ObjectId textStyleId,
            double textH,
            string layer,
            double dimStep,
            double scale)
        {
            // 下/左剖切箭头控制在第一道尺寸线以内，避免压盖尺寸数字
            double innerGap = Math.Min(dimStep * 0.42, 3.0 * textH);
            double outerGap = 2.6 * textH;
            double tickLen = Math.Min(2.4 * textH, Math.Max(textH * 1.2, innerGap * 0.85));
            foreach (var sec in verticalSections)
            {
                if (sec.ViewKind == GaViewKind.SectionAxisX)
                {
                    double sx = vf.Project2d(new Point3d(sec.CutPlaneCoordMm, 0, 0)).X + offset.X;
                    double yBot = drawMinY - innerGap;
                    double yTop = drawMaxY + outerGap;
                    AppendBoldCutLine(tr, ms, sx, yBot, sx, yBot + tickLen, layer);
                    AppendBoldCutLine(tr, ms, sx, yTop - tickLen, sx, yTop, layer);
                    // 箭头向 +X 方向（对应 SectionAxisX 视向）
                    AppendBoldCutLine(tr, ms, sx, yBot, sx + tickLen * 0.75, yBot, layer);
                    AppendBoldCutLine(tr, ms, sx, yTop, sx + tickLen * 0.75, yTop, layer);
                    SteelHlrDrawingService.AppendCenteredSimSunText(tr, ms, new Point3d(sx + textH * 1.25, yBot + tickLen * 0.35, 0), sec.SectionSymbol, textStyleId, textH * 0.9, layer);
                    SteelHlrDrawingService.AppendCenteredSimSunText(tr, ms, new Point3d(sx + textH * 1.25, yTop - tickLen * 0.25, 0), sec.SectionSymbol, textStyleId, textH * 0.9, layer);
                }
                else if (sec.ViewKind == GaViewKind.SectionAxisY)
                {
                    double sy = vf.Project2d(new Point3d(0, sec.CutPlaneCoordMm, 0)).Y + offset.Y;
                    double xLeft = drawMinX - innerGap;
                    double xRight = drawMaxX + outerGap;
                    AppendBoldCutLine(tr, ms, xLeft, sy, xLeft + tickLen, sy, layer);
                    AppendBoldCutLine(tr, ms, xRight - tickLen, sy, xRight, sy, layer);
                    AppendBoldCutLine(tr, ms, xLeft, sy, xLeft, sy + tickLen * 0.75, layer);
                    AppendBoldCutLine(tr, ms, xRight, sy, xRight, sy + tickLen * 0.75, layer);
                    SteelHlrDrawingService.AppendCenteredSimSunText(tr, ms, new Point3d(xLeft + tickLen * 0.55, sy + textH * 1.05, 0), sec.SectionSymbol, textStyleId, textH * 0.9, layer);
                    SteelHlrDrawingService.AppendCenteredSimSunText(tr, ms, new Point3d(xRight - tickLen * 0.35, sy + textH * 1.05, 0), sec.SectionSymbol, textStyleId, textH * 0.9, layer);
                }
            }
            _ = scale;
        }

        private static void DrawSheetDimensions(
            Transaction tr,
            BlockTableRecord ms,
            GaGridInfo grid,
            GaSheetRequest req,
            ViewFrame vf,
            Point2d offset,
            double drawMinX, double drawMaxX,
            double drawMinY, double drawMaxY,
            double textH,
            double dimStep,
            string dimLayer,
            string dimStyleName)
        {
            ObjectId dimStyleId = EnsureDimStyle(tr, ms.Database, dimStyleName, textH);
            bool isPlan = IsPlanLike(req.ViewKind);

            // 1. 横向尺寸（轴距链 + 总宽）
            List<double> xCoords = new List<double>();
            if (grid != null && grid.HasAxes)
            {
                bool useX = isPlan || req.ViewKind == GaViewKind.ElevationFront || req.ViewKind == GaViewKind.ElevationBack || req.ViewKind == GaViewKind.SectionAxisY;
                foreach (var ax in (useX ? grid.XAxes : grid.YAxes))
                {
                    Point3d refPt = useX ? new Point3d(ax.CoordMm, 0, 0) : new Point3d(0, ax.CoordMm, 0);
                    xCoords.Add(vf.Project2d(refPt).X + offset.X);
                }
                xCoords.Sort();
            }
            if (xCoords.Count < 2)
            {
                xCoords = new List<double> { drawMinX, drawMaxX };
            }
            double dimY1 = drawMinY - dimStep * 0.9;
            double dimY2 = drawMinY - dimStep * 1.85;
            if (xCoords.Count >= 2)
            {
                for (int i = 0; i < xCoords.Count - 1; i++)
                {
                    if (xCoords[i + 1] - xCoords[i] < 10.0) continue;
                    AddRotatedDim(tr, ms, new Point3d(xCoords[i], drawMinY, 0), new Point3d(xCoords[i + 1], drawMinY, 0),
                        new Point3d(0.5 * (xCoords[i] + xCoords[i + 1]), dimY1, 0), 0.0, dimLayer, dimStyleId, textH * 0.85);
                }
                if (xCoords.Count > 2)
                {
                    AddRotatedDim(tr, ms, new Point3d(xCoords[0], drawMinY, 0), new Point3d(xCoords[xCoords.Count - 1], drawMinY, 0),
                        new Point3d(0.5 * (xCoords[0] + xCoords[xCoords.Count - 1]), dimY2, 0), 0.0, dimLayer, dimStyleId, textH * 0.85);
                }
                // 第三道：外包总尺寸（构件/基础超出轴线范围时补标）
                double axisSpan = xCoords[xCoords.Count - 1] - xCoords[0];
                if (Math.Abs((drawMaxX - drawMinX) - axisSpan) >= Math.Max(35.0, textH * 0.5))
                {
                    double dimY3 = drawMinY - dimStep * 2.8;
                    AddRotatedDim(tr, ms, new Point3d(drawMinX, drawMinY, 0), new Point3d(drawMaxX, drawMinY, 0),
                        new Point3d(0.5 * (drawMinX + drawMaxX), dimY3, 0), 0.0, dimLayer, dimStyleId, textH * 0.85);
                }
            }

            // 2. 竖向尺寸（平面为 Y 轴距 + 总深；立面/剖面为层高 + 总高）
            List<double> yCoords = new List<double>();
            if (isPlan && grid != null && grid.YAxes.Count >= 2)
            {
                foreach (var ay in grid.YAxes)
                    yCoords.Add(vf.Project2d(new Point3d(0, ay.CoordMm, 0)).Y + offset.Y);
                yCoords.Sort();
            }
            else if (!isPlan && grid != null && grid.Levels.Count >= 2)
            {
                foreach (var lv in grid.Levels)
                    yCoords.Add(vf.Project2d(new Point3d(0, 0, lv.ElevationMm)).Y + offset.Y);
                yCoords.Sort();
            }
            if (yCoords.Count < 2)
            {
                yCoords = new List<double> { drawMinY, drawMaxY };
            }
            double dimX1 = drawMinX - dimStep * 0.9;
            double dimX2 = drawMinX - dimStep * 1.85;
            for (int i = 0; i < yCoords.Count - 1; i++)
            {
                if (yCoords[i + 1] - yCoords[i] < 10.0) continue;
                AddRotatedDim(tr, ms, new Point3d(drawMinX, yCoords[i], 0), new Point3d(drawMinX, yCoords[i + 1], 0),
                    new Point3d(dimX1, 0.5 * (yCoords[i] + yCoords[i + 1]), 0), Math.PI * 0.5, dimLayer, dimStyleId, textH * 0.85);
            }
            if (yCoords.Count > 2)
            {
                AddRotatedDim(tr, ms, new Point3d(drawMinX, yCoords[0], 0), new Point3d(drawMinX, yCoords[yCoords.Count - 1], 0),
                    new Point3d(dimX2, 0.5 * (yCoords[0] + yCoords[yCoords.Count - 1]), 0), Math.PI * 0.5, dimLayer, dimStyleId, textH * 0.85);
            }
            double yAxisSpan = yCoords[yCoords.Count - 1] - yCoords[0];
            if (Math.Abs((drawMaxY - drawMinY) - yAxisSpan) >= Math.Max(35.0, textH * 0.5))
            {
                double dimX3 = drawMinX - dimStep * 2.8;
                AddRotatedDim(tr, ms, new Point3d(drawMinX, drawMinY, 0), new Point3d(drawMinX, drawMaxY, 0),
                    new Point3d(dimX3, 0.5 * (drawMinY + drawMaxY), 0), Math.PI * 0.5, dimLayer, dimStyleId, textH * 0.85);
            }
        }

        private static void DrawLevelMarkers(
            Transaction tr,
            BlockTableRecord ms,
            GaGridInfo grid,
            ViewFrame vf,
            Point2d offset,
            double drawMinX,
            double drawMaxX,
            ObjectId textStyleId,
            double textH,
            string layer,
            double scale)
        {
            if (grid == null || grid.Levels.Count == 0) return;

            double triH = textH * 1.0;
            double barLen = textH * 5.2;
            double anchorX = drawMaxX + textH * 2.2;
            foreach (var lv in grid.Levels)
            {
                double sy = vf.Project2d(new Point3d(0, 0, lv.ElevationMm)).Y + offset.Y;
                // 国标倒三角标高符号（tip 在精确标高 y=sy 上）
                var tip = new Point3d(anchorX, sy, 0);
                var leftTop = new Point3d(anchorX - triH, sy + triH, 0);
                var rightTop = new Point3d(anchorX + triH, sy + triH, 0);
                var barEnd = new Point3d(anchorX + barLen, sy + triH, 0);

                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tip.X, tip.Y, leftTop.X, leftTop.Y, layer);
                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tip.X, tip.Y, rightTop.X, rightTop.Y, layer);
                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, leftTop.X, leftTop.Y, barEnd.X, barEnd.Y, layer);
                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, drawMaxX, sy, anchorX, sy, layer);

                var txt = new DBText
                {
                    Position = new Point3d(anchorX + triH * 1.2, sy + triH + textH * 0.25, 0),
                    TextString = lv.Label,
                    Height = textH * 0.85,
                    TextStyleId = textStyleId,
                    Layer = layer
                };
                txt.SetDatabaseDefaults(ms.Database);
                ms.AppendEntity(txt);
                tr.AddNewlyCreatedDBObject(txt, true);
            }
            _ = drawMinX;
            _ = scale;
        }

        private static string CompactSectionLabel(string rawSection)
        {
            if (string.IsNullOrWhiteSpace(rawSection)) return string.Empty;
            string s = rawSection.Trim();
            // 例：HN400x200x8x13 -> HN400x200，保留型号与主截面外廓，完整规格见图纸目录汇总表
            string[] parts = s.Split(new[] { 'x', 'X', '×' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 4)
                return $"{parts[0]}x{parts[1]}";
            return s;
        }

        private static double EstimateGaTextWidth(string text, double height)
        {
            if (string.IsNullOrEmpty(text)) return 0.0;
            double w = 0.0;
            foreach (char c in text)
                w += (c > 127 ? 0.80 : 0.50) * height;
            return w;
        }

        private static void ProjectMemberExtents2d(
            Extents3d ext,
            ViewFrame vf,
            out double minU, out double maxU,
            out double minV, out double maxV)
        {
            minU = double.PositiveInfinity;
            maxU = double.NegativeInfinity;
            minV = double.PositiveInfinity;
            maxV = double.NegativeInfinity;
            double[] xs = { ext.MinPoint.X, ext.MaxPoint.X };
            double[] ys = { ext.MinPoint.Y, ext.MaxPoint.Y };
            double[] zs = { ext.MinPoint.Z, ext.MaxPoint.Z };
            foreach (double x in xs)
                foreach (double y in ys)
                    foreach (double z in zs)
                    {
                        Point2d p = vf.Project2d(new Point3d(x, y, z));
                        if (p.X < minU) minU = p.X;
                        if (p.X > maxU) maxU = p.X;
                        if (p.Y < minV) minV = p.Y;
                        if (p.Y > maxV) maxV = p.Y;
                    }
        }

        private sealed class PlacedTag
        {
            public string Text;
            public double TextW;
            public double MemberMinX;
            public double MemberMaxX;
            public double MemberMinY;
            public double MemberMaxY;
            public LabelBox2D Box;
        }

        private static void DrawMemberTags(
            Transaction tr,
            BlockTableRecord ms,
            List<CollectedMember> members,
            ViewFrame vf,
            Point2d offset,
            double drawMinX, double drawMaxX,
            double drawMinY, double drawMaxY,
            ObjectId textStyleId,
            double tagTextH,
            string layer)
        {
            // 按优先级从高到低布置真实包围盒标签；先候选布局，再统一用 DrawingLabelLayoutSolver 防重叠，
            // 最后带引线绘制，避免标签悬空或压盖轴线/尺寸/其他标签。
            var ordered = members
                .Where(m => !string.IsNullOrWhiteSpace(m.DisplayTag) || !string.IsNullOrWhiteSpace(m.SectionText))
                .OrderByDescending(m => m.LabelPriority)
                .ThenBy(m => m.DisplayTag)
                .ToList();

            var placedBoxes = new List<Tuple<double, double, double, double>>();
            double padX = tagTextH * 0.45;
            double padY = tagTextH * 0.35;
            double clampLeft = drawMinX - tagTextH * 1.5;
            double clampRight = drawMaxX + tagTextH * 3.5;
            double clampBottom = drawMinY - tagTextH * 0.2;
            double clampTop = drawMaxY + tagTextH * 2.0;
            int placedCount = 0;
            var tags = new List<PlacedTag>();

            bool TryPlaceLabel(string text, double leftX, double bottomY, out Tuple<double, double, double, double> box)
            {
                double w = EstimateGaTextWidth(text, tagTextH);
                if (leftX < clampLeft) leftX = clampLeft;
                if (leftX + w > clampRight) leftX = clampRight - w;
                if (leftX < clampLeft) { box = null; return false; }
                if (bottomY < clampBottom) bottomY = clampBottom;
                if (bottomY + tagTextH > clampTop) bottomY = clampTop - tagTextH;
                box = Tuple.Create(leftX - padX, bottomY - padY, leftX + w + padX, bottomY + tagTextH + padY);
                foreach (var b in placedBoxes)
                {
                    if (box.Item1 < b.Item3 && box.Item3 > b.Item1 &&
                        box.Item2 < b.Item4 && box.Item4 > b.Item2)
                        return false;
                }
                return true;
            }

            foreach (var mem in ordered)
            {
                if (placedCount >= 70) break;
                ProjectMemberExtents2d(mem.Extents, vf, out double minU, out double maxU, out double minV, out double maxV);
                double u0 = minU + offset.X, u1 = maxU + offset.X;
                double v0 = minV + offset.Y, v1 = maxV + offset.Y;
                double cx = 0.5 * (u0 + u1);
                double spanU = Math.Max(0.0, u1 - u0);
                double spanV = Math.Max(0.0, v1 - v0);

                string shortSec = CompactSectionLabel(mem.SectionText);
                var labelChoices = new List<string>();
                if (!string.IsNullOrWhiteSpace(mem.DisplayTag) && !string.IsNullOrWhiteSpace(shortSec))
                    labelChoices.Add($"{mem.DisplayTag} {shortSec}");
                if (!string.IsNullOrWhiteSpace(mem.DisplayTag))
                    labelChoices.Add(mem.DisplayTag);
                else if (!string.IsNullOrWhiteSpace(shortSec))
                    labelChoices.Add(shortSec);

                bool isHorizontal = spanU > spanV * 1.4;
                bool isVertical = spanV > spanU * 1.4;

                bool didPlace = false;
                foreach (string txt in labelChoices)
                {
                    double w = EstimateGaTextWidth(txt, tagTextH);
                    var anchors = new List<Point2d>();
                    if (isHorizontal)
                    {
                        anchors.Add(new Point2d(cx - w * 0.5, v1 + tagTextH * 0.55));
                        anchors.Add(new Point2d(cx - w * 0.5, v0 - tagTextH * 1.55));
                        anchors.Add(new Point2d(u1 + tagTextH * 0.45, 0.5 * (v0 + v1) - tagTextH * 0.5));
                        anchors.Add(new Point2d(u0 - w - tagTextH * 0.45, 0.5 * (v0 + v1) - tagTextH * 0.5));
                    }
                    else if (isVertical)
                    {
                        anchors.Add(new Point2d(u1 + tagTextH * 0.45, v0 + spanV * 0.28));
                        anchors.Add(new Point2d(u1 + tagTextH * 0.45, v0 + spanV * 0.72));
                        anchors.Add(new Point2d(u1 + tagTextH * 0.45, v0 + spanV * 0.5));
                        anchors.Add(new Point2d(u0 - w - tagTextH * 0.45, v0 + spanV * 0.5));
                    }
                    else
                    {
                        anchors.Add(new Point2d(u1 + tagTextH * 0.40, v1 + tagTextH * 0.35));
                        anchors.Add(new Point2d(u1 + tagTextH * 0.40, v0 - tagTextH * 1.25));
                        anchors.Add(new Point2d(u0 - w - tagTextH * 0.4, v1 + tagTextH * 0.35));
                        anchors.Add(new Point2d(cx - w * 0.5, v1 + tagTextH * 0.55));
                    }

                    foreach (var pt in anchors)
                    {
                        if (TryPlaceLabel(txt, pt.X, pt.Y, out var box))
                        {
                            placedBoxes.Add(box);
                            tags.Add(new PlacedTag
                            {
                                Text = txt,
                                TextW = w,
                                MemberMinX = u0,
                                MemberMaxX = u1,
                                MemberMinY = v0,
                                MemberMaxY = v1,
                                Box = new LabelBox2D
                                {
                                    Id = mem.DisplayTag ?? string.Empty,
                                    X = box.Item1 + padX,
                                    Y = box.Item2 + padY,
                                    Width = w,
                                    Height = tagTextH
                                }
                            });
                            placedCount++;
                            didPlace = true;
                            break;
                        }
                    }
                    if (didPlace) break;
                }
            }

            // 统一接入项目防重叠求解器，消除候选锚点造成的残余压盖
            var solverBoxes = tags.Select(t => t.Box).ToList();
            if (solverBoxes.Count > 1)
            {
                DrawingLabelLayoutSolver.Resolve2DLabelOverlaps(
                    solverBoxes, tagTextH * 0.25, clampBottom, clampTop, 30);
            }

            foreach (var tag in tags)
            {
                LabelBox2D b = tag.Box;
                // 二次横向钳制，保证不越过图框/标题栏方向
                if (b.X < clampLeft) b.X = clampLeft;
                if (b.Right > clampRight) b.X = Math.Max(clampLeft, clampRight - b.Width);
                SteelHlrDrawingService.AppendSimSunText(
                    tr, ms, new Point3d(b.X, b.Y, 0),
                    tag.Text, textStyleId, tagTextH, layer);

                // 标签离开构件轮廓时补引线，明确归属
                double lbCx = b.X + b.Width * 0.5;
                double lbCy = b.Y + tagTextH * 0.5;
                double anchorX = Math.Max(tag.MemberMinX, Math.Min(tag.MemberMaxX, lbCx));
                double anchorY = Math.Max(tag.MemberMinY, Math.Min(tag.MemberMaxY, lbCy));
                double endX = Math.Max(b.X, Math.Min(b.Right, anchorX));
                double endY = Math.Max(b.Y, Math.Min(b.Top, anchorY));
                if (Math.Abs(endX - anchorX) > tagTextH * 0.15 || Math.Abs(endY - anchorY) > tagTextH * 0.15)
                {
                    SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, anchorX, anchorY, endX, endY, layer);
                }
            }
            _ = drawMinY;
            _ = drawMaxY;
        }

        private sealed class GaBomGroup
        {
            public string Section;
            public string Material;
            public int Count;
            public double TotalLengthM;
            public double TotalWeightKg;
        }

        private sealed class GaMemberRow
        {
            public string Tag = string.Empty;
            public string TypeName = string.Empty;
            public string Section = string.Empty;
            public string Material = string.Empty;
            public int PartCount;
            public double WeightKg;
        }

        private sealed class GaBoltRow
        {
            public string Spec = string.Empty;
            public string Grade = string.Empty;
            public string Kind = string.Empty;
            public int Count;
            public double SingleLengthMm;
            public double WeightKg;
        }

        private static void RenderIndexAndBomSheet(
            Database targetDb,
            Database sourceDb,
            GaModelSnapshot snapshot,
            List<CollectedMember> members,
            List<GaSheetSummary> sheets,
            GaDrawingOptions options,
            Point3d sheetOrigin,
            double paperW,
            double paperH,
            double scale,
            ObjectId textStyleId)
        {
            var disp = UserSettings.GetCadDisplaySettings();
            double frameW = paperW * scale;
            double frameH = paperH * scale;
            double textH = Math.Max(2.5, disp.BaseTextHeightMm) * scale;
            double borderLeft = 25.0 * scale;
            double borderOther = 10.0 * scale;
            double rowH = textH * 2.3;
            int maxTableRows = Math.Max(8, (int)((frameH - borderOther * 2.0 - 48.0 * scale) / rowH) - 1);
            int maxDataRows = Math.Max(4, maxTableRows - 2);

            // 汇总截面规格 + 材质 + 件数 + 总长 + 总重（按全模型零件明细汇总）
            var groupMap = new Dictionary<string, GaBomGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in members)
            {
                if (string.IsNullOrWhiteSpace(m.SectionText)) continue;
                string material = m.Params?.Material ?? "Q355B";
                string key = m.SectionText + "|" + material;
                if (!groupMap.TryGetValue(key, out GaBomGroup g))
                {
                    g = new GaBomGroup { Section = m.SectionText, Material = material };
                    groupMap[key] = g;
                }
                g.Count++;
                if (m.Params != null)
                {
                    try
                    {
                        foreach (var item in SteelStructureBuilder.CalculatePartBillItems(m.Params))
                        {
                            g.TotalLengthM += item.SingleLengthMm * Math.Max(1, item.Count) / 1000.0;
                            g.TotalWeightKg += item.TotalWeightKg;
                        }
                    }
                    catch { }
                }
            }
            List<GaBomGroup> bomGroups = groupMap.Values
                .OrderByDescending(g => g.TotalWeightKg)
                .ThenByDescending(g => g.Count)
                .ToList();

            // 位号级构件明细表
            var memberRows = new List<GaMemberRow>();
            foreach (var m in members)
            {
                if (m.Params == null && string.IsNullOrWhiteSpace(m.DisplayTag)) continue;
                double w = 0.0;
                int partCount = 0;
                if (m.Params != null)
                {
                    try
                    {
                        foreach (var item in SteelStructureBuilder.CalculatePartBillItems(m.Params))
                        {
                            w += item.TotalWeightKg;
                            partCount += Math.Max(1, item.Count);
                        }
                    }
                    catch { }
                }
                memberRows.Add(new GaMemberRow
                {
                    Tag = string.IsNullOrWhiteSpace(m.DisplayTag) ? "—" : m.DisplayTag.Trim(),
                    TypeName = m.Params != null ? m.Params.StructureTypeDisplayName : "实体",
                    Section = CompactSectionLabel(m.SectionText),
                    Material = m.Params != null ? (m.Params.Material ?? string.Empty) : string.Empty,
                    PartCount = partCount,
                    WeightKg = w
                });
            }
            memberRows = memberRows
                .OrderBy(r => r.Tag, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TypeName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // 深化节点螺栓/锚栓汇总（无节点数据时自动不生成该页）
            var boltRows = new List<GaBoltRow>();
            if (options.IncludeBoltSummary && sourceDb != null)
            {
                try
                {
                    List<MemberPartBillItem> hardware = MaterialTakeoffService.CollectConnectionHardwareItems(sourceDb, snapshot != null ? snapshot.EntityIds : null);
                    foreach (var item in hardware)
                    {
                        string role = item.PartRole ?? string.Empty;
                        string shape = item.ShapeTypeName ?? string.Empty;
                        bool isBolt = role.Contains("螺栓") || role.Contains("锚栓") || shape.Contains("螺栓") || shape.Contains("锚栓");
                        if (!isBolt) continue;
                        boltRows.Add(new GaBoltRow
                        {
                            Spec = item.SectionName ?? string.Empty,
                            Grade = item.Material ?? string.Empty,
                            Kind = shape,
                            Count = item.Count,
                            SingleLengthMm = item.SingleLengthMm,
                            WeightKg = item.TotalWeightKg
                        });
                    }
                    boltRows = boltRows
                        .GroupBy(r => (r.Spec ?? string.Empty) + "|" + (r.Grade ?? string.Empty) + "|" + (r.Kind ?? string.Empty), StringComparer.OrdinalIgnoreCase)
                        .Select(g => new GaBoltRow
                        {
                            Spec = g.First().Spec,
                            Grade = g.First().Grade,
                            Kind = g.First().Kind,
                            Count = g.Sum(x => x.Count),
                            SingleLengthMm = g.Max(x => x.SingleLengthMm),
                            WeightKg = g.Sum(x => x.WeightKg)
                        })
                        .OrderBy(r => r.Kind, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(r => r.Spec, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
                catch { }
            }

            int idxPages = Math.Max(1, (sheets.Count + maxDataRows - 1) / maxDataRows);
            int bomPages = bomGroups.Count == 0 ? 0 : Math.Max(1, (bomGroups.Count + maxDataRows - 1) / maxDataRows);
            int memberPages = options.IncludeMemberDetailTable && memberRows.Count > 0
                ? Math.Max(1, (memberRows.Count + maxDataRows - 1) / maxDataRows) : 0;
            int boltPages = boltRows.Count > 0
                ? Math.Max(1, (boltRows.Count + maxDataRows - 1) / maxDataRows) : 0;
            int totalPages = idxPages + bomPages + memberPages + boltPages;
            string prefix = string.IsNullOrWhiteSpace(options.DrawingNoPrefix) ? "GA-" : options.DrawingNoPrefix.Trim();
            Point3d pageOrigin = sheetOrigin;
            double pageGap = Math.Max(3000.0, frameW * 0.08);

            using (Transaction tr = targetDb.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(targetDb.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                int pageNo = 0;

                for (int p = 0; p < idxPages; p++)
                {
                    pageNo++;
                    int start = p * maxDataRows;
                    int count = Math.Min(maxDataRows, sheets.Count - start);
                    double tblX = pageOrigin.X + borderLeft + 12.0 * scale;
                    double tblTopY = pageOrigin.Y + frameH - borderOther - 18.0 * scale;
                    double col0 = 28.0 * scale;
                    double col1 = 76.0 * scale;
                    double col2 = 24.0 * scale;
                    double col3 = 26.0 * scale;
                    double idxW = col0 + col1 + col2 + col3;

                    SteelHlrDrawingService.AppendFittedSimSunText(
                        tr, ms, new Point3d(tblX, tblTopY + textH * 0.8, 0),
                        totalPages > 1 ? $"总图图纸目录（第 {pageNo}/{totalPages} 页）" : "总图图纸目录",
                        textStyleId, textH * 1.2, disp.LayerFrame, idxW);

                    int idxRows = count + 2;
                    SteelHlrDrawingService.DrawRectangle2D(tr, ms, Point3d.Origin, tblX, tblTopY - idxRows * rowH, tblX + idxW, tblTopY, disp.LayerFrame);
                    for (int r = 1; r < idxRows; r++)
                        SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tblX, tblTopY - r * rowH, tblX + idxW, tblTopY - r * rowH, disp.LayerFrame);
                    foreach (double cxOff in new[] { col0, col0 + col1, col0 + col1 + col2 })
                        SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tblX + cxOff, tblTopY - idxRows * rowH, tblX + cxOff, tblTopY, disp.LayerFrame);

                    WriteTableCell(tr, ms, tblX, tblTopY - rowH * 0.5, col0, "图号", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, tblX + col0, tblTopY - rowH * 0.5, col1, "图名", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, tblX + col0 + col1, tblTopY - rowH * 0.5, col2, "图幅", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, tblX + col0 + col1 + col2, tblTopY - rowH * 0.5, col3, "比例", textStyleId, textH * 0.85, disp.LayerFrame);

                    for (int i = 0; i < count; i++)
                    {
                        double cy = tblTopY - (i + 1.5) * rowH;
                        var s = sheets[start + i];
                        WriteTableCell(tr, ms, tblX, cy, col0, s.DrawingNo, textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, tblX + col0, cy, col1, s.Title, textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, tblX + col0 + col1, cy, col2, s.SheetSizeName, textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, tblX + col0 + col1 + col2, cy, col3, $"1:{s.Scale:0.#}", textStyleId, textH * 0.8, disp.LayerFrame);
                    }
                    double totalY = tblTopY - (count + 1.5) * rowH;
                    WriteTableCell(tr, ms, tblX, totalY, col0, "合计", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, tblX + col0, totalY, col1, $"本页 {count} 张 / 全册 {sheets.Count} 张", textStyleId, textH * 0.8, disp.LayerFrame);

                    DrawGaInfoSheetFrame(tr, ms, targetDb, options, pageOrigin, frameW, frameH,
                        borderLeft, borderOther, textH, scale, textStyleId,
                        $"总图图纸目录与汇总表（第 {pageNo}/{totalPages} 页）",
                        $"共 {sheets.Count} 张图 / {members.Count} 件", prefix);
                    pageOrigin = new Point3d(pageOrigin.X + frameW + pageGap, pageOrigin.Y, 0);
                }

                for (int p = 0; p < bomPages; p++)
                {
                    pageNo++;
                    int start = p * maxDataRows;
                    int count = Math.Min(maxDataRows, bomGroups.Count - start);
                    double bomX = pageOrigin.X + borderLeft + 12.0 * scale;
                    double bomTopY = pageOrigin.Y + frameH - borderOther - 18.0 * scale;
                    double b0 = 52.0 * scale;
                    double b1 = 24.0 * scale;
                    double b2 = 18.0 * scale;
                    double b3 = 26.0 * scale;
                    double b4 = 28.0 * scale;
                    double bomW = b0 + b1 + b2 + b3 + b4;

                    SteelHlrDrawingService.AppendFittedSimSunText(
                        tr, ms, new Point3d(bomX, bomTopY + textH * 0.8, 0),
                        totalPages > 1 ? $"全模型构件汇总表（第 {pageNo}/{totalPages} 页）" : "全模型构件汇总表",
                        textStyleId, textH * 1.2, disp.LayerFrame, bomW);
                    int bRows = count + 2;
                    SteelHlrDrawingService.DrawRectangle2D(tr, ms, Point3d.Origin, bomX, bomTopY - bRows * rowH, bomX + bomW, bomTopY, disp.LayerFrame);
                    for (int r = 1; r < bRows; r++)
                        SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, bomX, bomTopY - r * rowH, bomX + bomW, bomTopY - r * rowH, disp.LayerFrame);
                    double[] cols = { b0, b1, b2, b3, b4 };
                    double cxAcc = bomX;
                    for (int c = 0; c < cols.Length - 1; c++)
                    {
                        cxAcc += cols[c];
                        SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, cxAcc, bomTopY - bRows * rowH, cxAcc, bomTopY, disp.LayerFrame);
                    }
                    WriteTableCell(tr, ms, bomX, bomTopY - rowH * 0.5, b0, "截面规格", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0, bomTopY - rowH * 0.5, b1, "材质", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1, bomTopY - rowH * 0.5, b2, "件数", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1 + b2, bomTopY - rowH * 0.5, b3, "总长(m)", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1 + b2 + b3, bomTopY - rowH * 0.5, b4, "总重(kg)", textStyleId, textH * 0.85, disp.LayerFrame);

                    int pageCount = 0;
                    double pageLen = 0.0, pageWeight = 0.0;
                    for (int i = 0; i < count; i++)
                    {
                        GaBomGroup g = bomGroups[start + i];
                        double cy = bomTopY - (i + 1.5) * rowH;
                        WriteTableCell(tr, ms, bomX, cy, b0, g.Section, textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, bomX + b0, cy, b1, g.Material, textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, bomX + b0 + b1, cy, b2, g.Count.ToString(CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, bomX + b0 + b1 + b2, cy, b3, g.TotalLengthM.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);
                        WriteTableCell(tr, ms, bomX + b0 + b1 + b2 + b3, cy, b4, g.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);
                        pageCount += g.Count;
                        pageLen += g.TotalLengthM;
                        pageWeight += g.TotalWeightKg;
                    }
                    double sumY = bomTopY - (count + 1.5) * rowH;
                    WriteTableCell(tr, ms, bomX, sumY, b0, "本页合计", textStyleId, textH * 0.85, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1, sumY, b2, pageCount.ToString(CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1 + b2, sumY, b3, pageLen.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);
                    WriteTableCell(tr, ms, bomX + b0 + b1 + b2 + b3, sumY, b4, pageWeight.ToString("0.00", CultureInfo.InvariantCulture), textStyleId, textH * 0.8, disp.LayerFrame);

                    DrawGaInfoSheetFrame(tr, ms, targetDb, options, pageOrigin, frameW, frameH,
                        borderLeft, borderOther, textH, scale, textStyleId,
                        $"总图图纸目录与汇总表（第 {pageNo}/{totalPages} 页）",
                        $"共 {sheets.Count} 张图 / {members.Count} 件", prefix);
                    pageOrigin = new Point3d(pageOrigin.X + frameW + pageGap, pageOrigin.Y, 0);
                }

                // 位号级构件明细表（分页）
                if (memberPages > 0)
                {
                    string[] memberHeaders = { "序号", "位号", "构件类型", "主要截面规格", "材质", "零件数", "总重(kg)" };
                    double[] memberRatios = { 0.07, 0.13, 0.20, 0.27, 0.11, 0.09, 0.13 };
                    for (int p = 0; p < memberPages; p++)
                    {
                        pageNo++;
                        int start = p * maxDataRows;
                        int count = Math.Min(maxDataRows, memberRows.Count - start);
                        var rows = new List<string[]>();
                        double pageWeight = 0.0;
                        int pageParts = 0;
                        for (int i = 0; i < count; i++)
                        {
                            GaMemberRow r = memberRows[start + i];
                            rows.Add(new[]
                            {
                                (start + i + 1).ToString(CultureInfo.InvariantCulture),
                                r.Tag,
                                r.TypeName,
                                r.Section,
                                r.Material,
                                r.PartCount.ToString(CultureInfo.InvariantCulture),
                                r.WeightKg.ToString("0.00", CultureInfo.InvariantCulture)
                            });
                            pageWeight += r.WeightKg;
                            pageParts += r.PartCount;
                        }
                        var footer = new[]
                        {
                            "本页合计",
                            string.Empty,
                            string.Empty,
                            string.Empty,
                            string.Empty,
                            pageParts.ToString(CultureInfo.InvariantCulture),
                            pageWeight.ToString("0.00", CultureInfo.InvariantCulture)
                        };
                        string caption = totalPages > 1
                            ? $"位号级构件明细表（第 {pageNo}/{totalPages} 页）"
                            : "位号级构件明细表";
                        RenderGaTablePage(tr, ms, targetDb, options, ref pageOrigin, frameW, frameH,
                            borderLeft, borderOther, textH, scale, rowH, pageGap, textStyleId,
                            caption, memberHeaders, memberRatios, rows, footer,
                            $"共 {memberRows.Count} 件 / {sheets.Count} 张图", prefix);
                    }
                }

                // 螺栓/锚栓汇总表（分页）
                if (boltPages > 0)
                {
                    string[] boltHeaders = { "序号", "规格", "等级/材质", "类别", "数量", "单长(mm)", "总重(kg)" };
                    double[] boltRatios = { 0.07, 0.19, 0.14, 0.17, 0.09, 0.14, 0.20 };
                    for (int p = 0; p < boltPages; p++)
                    {
                        pageNo++;
                        int start = p * maxDataRows;
                        int count = Math.Min(maxDataRows, boltRows.Count - start);
                        var rows = new List<string[]>();
                        int pageCount = 0;
                        double pageWeight = 0.0;
                        for (int i = 0; i < count; i++)
                        {
                            GaBoltRow r = boltRows[start + i];
                            rows.Add(new[]
                            {
                                (start + i + 1).ToString(CultureInfo.InvariantCulture),
                                r.Spec,
                                r.Grade,
                                r.Kind,
                                r.Count.ToString(CultureInfo.InvariantCulture),
                                r.SingleLengthMm.ToString("0", CultureInfo.InvariantCulture),
                                r.WeightKg.ToString("0.00", CultureInfo.InvariantCulture)
                            });
                            pageCount += r.Count;
                            pageWeight += r.WeightKg;
                        }
                        var footer = new[]
                        {
                            "本页合计",
                            string.Empty,
                            string.Empty,
                            string.Empty,
                            pageCount.ToString(CultureInfo.InvariantCulture),
                            string.Empty,
                            pageWeight.ToString("0.00", CultureInfo.InvariantCulture)
                        };
                        string caption = totalPages > 1
                            ? $"螺栓/锚栓汇总表（第 {pageNo}/{totalPages} 页）"
                            : "螺栓/锚栓汇总表";
                        RenderGaTablePage(tr, ms, targetDb, options, ref pageOrigin, frameW, frameH,
                            borderLeft, borderOther, textH, scale, rowH, pageGap, textStyleId,
                            caption, boltHeaders, boltRatios, rows, footer,
                            $"共 {boltRows.Sum(r => r.Count)} 套 / {sheets.Count} 张图", prefix);
                    }
                }

                tr.Commit();
            }
        }

        private static void RenderGaTablePage(
            Transaction tr,
            BlockTableRecord ms,
            Database targetDb,
            GaDrawingOptions options,
            ref Point3d pageOrigin,
            double frameW,
            double frameH,
            double borderLeft,
            double borderOther,
            double textH,
            double scale,
            double rowH,
            double pageGap,
            ObjectId textStyleId,
            string caption,
            string[] headers,
            double[] ratios,
            IList<string[]> rows,
            string[] footer,
            string frameSubtitle,
            string prefix)
        {
            var disp = UserSettings.GetCadDisplaySettings();
            double tableX = pageOrigin.X + borderLeft + 12.0 * scale;
            double tableTopY = pageOrigin.Y + frameH - borderOther - 18.0 * scale;
            double totalW = Math.Max(80.0 * scale, frameW - borderLeft - borderOther - 24.0 * scale);

            SteelHlrDrawingService.AppendFittedSimSunText(
                tr, ms, new Point3d(tableX, tableTopY + textH * 0.8, 0),
                caption, textStyleId, textH * 1.2, disp.LayerFrame, totalW);

            int dataCount = rows == null ? 0 : rows.Count;
            int gridRows = dataCount + 2;
            double[] colX = new double[ratios.Length + 1];
            for (int c = 0; c < ratios.Length; c++)
                colX[c + 1] = colX[c] + totalW * ratios[c];
            colX[ratios.Length] = totalW;

            SteelHlrDrawingService.DrawRectangle2D(tr, ms, Point3d.Origin, tableX, tableTopY - gridRows * rowH, tableX + totalW, tableTopY, disp.LayerFrame);
            for (int r = 1; r < gridRows; r++)
                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tableX, tableTopY - r * rowH, tableX + totalW, tableTopY - r * rowH, disp.LayerFrame);
            for (int c = 1; c < ratios.Length; c++)
                SteelHlrDrawingService.AppendLine2D(tr, ms, Point3d.Origin, tableX + colX[c], tableTopY - gridRows * rowH, tableX + colX[c], tableTopY, disp.LayerFrame);

            for (int c = 0; c < headers.Length && c < ratios.Length; c++)
            {
                double cx = tableX + 0.5 * (colX[c] + colX[c + 1]);
                SteelHlrDrawingService.AppendCenteredSimSunText(
                    tr, ms, new Point3d(cx, tableTopY - rowH * 0.5, 0), headers[c], textStyleId, textH * 0.85, disp.LayerFrame);
            }
            for (int i = 0; i < dataCount; i++)
            {
                double cy = tableTopY - (i + 1.5) * rowH;
                string[] vals = rows[i];
                for (int c = 0; c < ratios.Length; c++)
                {
                    string v = c < vals.Length ? (vals[c] ?? string.Empty) : string.Empty;
                    double cx = tableX + 0.5 * (colX[c] + colX[c + 1]);
                    double maxW = Math.Max(1.0, (colX[c + 1] - colX[c]) - textH * 0.5);
                    SteelHlrDrawingService.AppendFittedSimSunText(
                        tr, ms, new Point3d(tableX + colX[c] + textH * 0.25, cy, 0),
                        v, textStyleId, textH * 0.8, disp.LayerFrame, maxW);
                }
            }
            if (footer != null)
            {
                double fy = tableTopY - (dataCount + 1.5) * rowH;
                for (int c = 0; c < ratios.Length && c < footer.Length; c++)
                {
                    if (string.IsNullOrEmpty(footer[c])) continue;
                    double cx = tableX + 0.5 * (colX[c] + colX[c + 1]);
                    SteelHlrDrawingService.AppendCenteredSimSunText(
                        tr, ms, new Point3d(cx, fy, 0), footer[c], textStyleId, textH * 0.85, disp.LayerFrame);
                }
            }

            DrawGaInfoSheetFrame(tr, ms, targetDb, options, pageOrigin, frameW, frameH,
                borderLeft, borderOther, textH, scale, textStyleId,
                "总图图纸目录与汇总表" + (string.IsNullOrEmpty(frameSubtitle) ? string.Empty : "（" + frameSubtitle + "）"),
                frameSubtitle, prefix);
            pageOrigin = new Point3d(pageOrigin.X + frameW + pageGap, pageOrigin.Y, 0);
        }

        private static void DrawGaInfoSheetFrame(
            Transaction tr,
            BlockTableRecord ms,
            Database targetDb,
            GaDrawingOptions options,
            Point3d pageOrigin,
            double frameW,
            double frameH,
            double borderLeft,
            double borderOther,
            double textH,
            double scale,
            ObjectId textStyleId,
            string title,
            string subtitle,
            string prefix)
        {
            var meta = new SteelStructureParams { Tag = $"{prefix}00", Material = "Q355B" };
            var fopts = new DrawingGenerationOptions
            {
                SheetSizeName = options.SheetSizeName,
                ProjectName = options.ProjectName,
                Designer = options.Designer,
                Reviewer = options.Reviewer,
                Approver = options.Approver,
                CustomSheetTitle = title
            };
            SteelHlrDrawingService.DrawStandardSheetFrameAndTitleBlock(
                tr, ms, meta, pageOrigin,
                SteelHlrDrawingService.NormalizeSheetSizeName(options.SheetSizeName, "A1"),
                frameW, frameH, borderLeft, borderOther,
                textStyleId, textH, scale,
                title, subtitle, fopts);
        }

        private static void WriteTableCell(
            Transaction tr, BlockTableRecord ms, double x, double cy, double w,
            string text, ObjectId textStyleId, double textH, string layer)
        {
            SteelHlrDrawingService.AppendFittedSimSunText(
                tr, ms, new Point3d(x + textH * 0.5, cy - textH * 0.5, 0),
                text ?? string.Empty, textStyleId, textH, layer, Math.Max(textH, w - textH));
        }

        private static void AppendAxisLine(Transaction tr, BlockTableRecord ms, double x1, double y1, double x2, double y2, string layer, double scale)
        {
            var ln = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
            ln.SetDatabaseDefaults(ms.Database);
            ln.Layer = layer;
            ln.LinetypeScale = Math.Max(1.0, 0.5 * scale);
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void AppendBoldCutLine(Transaction tr, BlockTableRecord ms, double x1, double y1, double x2, double y2, string layer)
        {
            var ln = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
            ln.SetDatabaseDefaults(ms.Database);
            ln.Layer = layer;
            ln.Linetype = "Continuous";
            ln.LineWeight = LineWeight.LineWeight050;
            ms.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void DrawAxisBubble(
            Transaction tr, BlockTableRecord ms, double cx, double cy, double radius,
            string label, ObjectId textStyleId, double labelH, string layer)
        {
            var circle = new Circle(new Point3d(cx, cy, 0), Vector3d.ZAxis, radius);
            circle.SetDatabaseDefaults(ms.Database);
            circle.Layer = layer;
            circle.Linetype = "Continuous";
            ms.AppendEntity(circle);
            tr.AddNewlyCreatedDBObject(circle, true);
            SteelHlrDrawingService.AppendCenteredSimSunText(
                tr, ms, new Point3d(cx, cy, 0), label, textStyleId, labelH, layer);
        }

        private static void AddRotatedDim(
            Transaction tr, BlockTableRecord ms,
            Point3d p1, Point3d p2, Point3d dimLinePt, double rotRad,
            string layer, ObjectId dimStyleId, double textH)
        {
            var dim = new RotatedDimension(rotRad, p1, p2, dimLinePt, string.Empty, dimStyleId);
            dim.SetDatabaseDefaults(ms.Database);
            dim.Layer = layer;
            dim.Dimtxt = textH;
            dim.Dimasz = textH * 0.75;
            dim.Dimexe = textH * 0.6;
            dim.Dimexo = textH * 0.4;
            dim.Dimgap = textH * 0.35;
            dim.Dimdec = 0;
            dim.Dimlfac = 1.0;
            dim.Dimscale = 1.0;
            ms.AppendEntity(dim);
            tr.AddNewlyCreatedDBObject(dim, true);
        }

        private static ObjectId EnsureDimStyle(Transaction tr, Database db, string dimStyleName, double textH)
        {
            DimStyleTable dst = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            if (!string.IsNullOrWhiteSpace(dimStyleName) && dst.Has(dimStyleName))
                return dst[dimStyleName];
            if (string.IsNullOrWhiteSpace(dimStyleName))
                return db.Dimstyle;
            dst.UpgradeOpen();
            var rec = new DimStyleTableRecord
            {
                Name = dimStyleName,
                Dimtxt = Math.Max(1.0, textH * 0.85),
                Dimasz = Math.Max(0.7, textH * 0.65),
                Dimexe = Math.Max(0.5, textH * 0.5),
                Dimexo = Math.Max(0.3, textH * 0.35),
                Dimgap = Math.Max(0.3, textH * 0.3),
                Dimdec = 0,
                Dimlfac = 1.0,
                Dimscale = 1.0,
                Dimtad = 1,
                Dimtih = false,
                Dimtoh = false
            };
            ObjectId id = dst.Add(rec);
            tr.AddNewlyCreatedDBObject(rec, true);
            return id;
        }

        private static bool IsHiddenEnabledForView(GaDrawingOptions options, GaViewKind kind)
        {
            switch (kind)
            {
                case GaViewKind.PlanOverall:
                case GaViewKind.PlanLevel:
                case GaViewKind.SectionLevelZ:
                    return options.IncludeHiddenLinesPlan;
                case GaViewKind.ElevationFront:
                case GaViewKind.ElevationBack:
                    return options.IncludeHiddenLinesFront;
                case GaViewKind.ElevationLeft:
                case GaViewKind.ElevationRight:
                case GaViewKind.SectionAxisX:
                case GaViewKind.SectionAxisY:
                    return options.IncludeHiddenLinesSide;
                default:
                    return options.IncludeHiddenLines;
            }
        }

        private static void EnsureGridLayerInTarget(Database db)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (!lt.Has(AxisGridBuilder.LayerName))
                {
                    lt.UpgradeOpen();
                    var ltr = new LayerTableRecord
                    {
                        Name = AxisGridBuilder.LayerName,
                        Color = Color.FromColorIndex(ColorMethod.ByAci, 8)
                    };
                    lt.Add(ltr);
                    tr.AddNewlyCreatedDBObject(ltr, true);
                }
                tr.Commit();
            }
        }

        private static bool IsPlanLike(GaViewKind kind)
        {
            return kind == GaViewKind.PlanOverall || kind == GaViewKind.PlanLevel || kind == GaViewKind.SectionLevelZ;
        }

        private static bool IsElevationOrVerticalSection(GaViewKind kind)
        {
            return kind == GaViewKind.ElevationFront ||
                   kind == GaViewKind.ElevationBack ||
                   kind == GaViewKind.ElevationLeft ||
                   kind == GaViewKind.ElevationRight ||
                   kind == GaViewKind.SectionAxisX ||
                   kind == GaViewKind.SectionAxisY;
        }

        private static Point3d[] GetBoxCorners(Extents3d e)
        {
            return new[]
            {
                new Point3d(e.MinPoint.X, e.MinPoint.Y, e.MinPoint.Z),
                new Point3d(e.MaxPoint.X, e.MinPoint.Y, e.MinPoint.Z),
                new Point3d(e.MinPoint.X, e.MaxPoint.Y, e.MinPoint.Z),
                new Point3d(e.MaxPoint.X, e.MaxPoint.Y, e.MinPoint.Z),
                new Point3d(e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.Z),
                new Point3d(e.MaxPoint.X, e.MinPoint.Y, e.MaxPoint.Z),
                new Point3d(e.MinPoint.X, e.MaxPoint.Y, e.MaxPoint.Z),
                new Point3d(e.MaxPoint.X, e.MaxPoint.Y, e.MaxPoint.Z)
            };
        }
    }
}
