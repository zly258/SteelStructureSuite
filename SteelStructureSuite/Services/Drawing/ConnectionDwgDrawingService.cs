using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 原生 DWG 节点详图生成器：
    /// 复用参数化构件的统一标准图框（A0–A4）、比例与标题栏配置（DrawingGenerationOptions），
    /// 直接通过 AutoCAD/ZWCAD Database API 生成原生实体与中文宋体样式，纯详图输出（不附带验算报告）。
    /// </summary>
    public static class ConnectionDwgDrawingService
    {
        private const string CnTextStyleName = "SS_CN";

        public static void InsertSheetsIntoCurrentDwg(
            Database db,
            Point3d basePoint,
            IList<ConnectionDrawingSheet> sheets,
            IList<ConnectionDesignInput> inputs = null,
            DrawingGenerationOptions options = null)
        {
            if (db == null || sheets == null || sheets.Count == 0) return;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            using (DocumentLock dl = doc?.LockDocument())
            {
                RenderSheetsIntoDatabase(db, basePoint, sheets, inputs, options);
            }
        }

        public static string ExportSheetsToNewDwgFile(
            string filePath,
            IList<ConnectionDrawingSheet> sheets,
            IList<ConnectionDesignInput> inputs = null,
            DrawingGenerationOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("DWG 输出路径不能为空。", nameof(filePath));
            if (sheets == null || sheets.Count == 0)
                throw new ArgumentException("详图列表不能为空。", nameof(sheets));

            string normalized = filePath.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)
                ? filePath
                : filePath + ".dwg";

            string dir = Path.GetDirectoryName(normalized);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            using (var newDb = new Database(true, true))
            {
                RenderSheetsIntoDatabase(newDb, Point3d.Origin, sheets, inputs, options);
                newDb.SaveAs(normalized, DwgVersion.Current);
            }

            return normalized;
        }

        /// <summary>
        /// 将一套已完成排布（含自身图框/标题栏/BOM 边框，坐标为图纸毫米）的
        /// <see cref="ConnectionDrawingSheet"/> 原样写为原生 DWG（1:1，不再二次缩放、不重绘图框）。
        /// 供计算书详图输出使用：DWG 以 Unicode 存储中文，彻底规避代码页乱码。
        /// </summary>
        public static string ExportComposedSheetToDwgFile(string filePath, ConnectionDrawingSheet sheet)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("DWG 输出路径不能为空。", nameof(filePath));
            if (sheet == null)
                throw new ArgumentNullException(nameof(sheet));

            string normalized = filePath.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)
                ? filePath
                : filePath + ".dwg";

            string dir = Path.GetDirectoryName(normalized);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            using (var newDb = new Database(true, true))
            {
                Database prevDb = HostApplicationServices.WorkingDatabase;
                HostApplicationServices.WorkingDatabase = newDb;
                try
                {
                    // 侧数据库默认英制/英寸，且默认标注样式不含中文字体；统一为公制并复用 SS_CN 文字样式
                    newDb.Measurement = MeasurementValue.Metric;
                    newDb.Insunits = UnitsValue.Millimeters;
                    newDb.Limmin = new Point2d(0, 0);
                    newDb.Limmax = new Point2d(
                        sheet.WidthMm > 0 ? sheet.WidthMm : 420.0,
                        sheet.HeightMm > 0 ? sheet.HeightMm : 297.0);

                    using (Transaction tr = newDb.TransactionManager.StartTransaction())
                    {
                        EnsureStandardLayers(newDb, tr);
                        ObjectId cnStyleId = EnsureChineseTextStyle(newDb, tr);
                        newDb.Dimtxsty = cnStyleId;

                        BlockTable bt = (BlockTable)tr.GetObject(newDb.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                        RenderSingleSheet(tr, ms, sheet, new Vector3d(0, 0, 0), 1.0, cnStyleId,
                            newDb.Dimstyle, includeAxisLines: true, skipFrameLayer: false);

                        tr.Commit();
                    }

                    newDb.UpdateExt(true);
                    newDb.SaveAs(normalized, DwgVersion.Current);
                }
                finally
                {
                    HostApplicationServices.WorkingDatabase = prevDb;
                }
            }

            return normalized;
        }

        private static void RenderSheetsIntoDatabase(
            Database db,
            Point3d basePoint,
            IList<ConnectionDrawingSheet> sheets,
            IList<ConnectionDesignInput> inputs,
            DrawingGenerationOptions options)
        {
            options = options ?? new DrawingGenerationOptions();
            string resolvedSheetSize = ResolveConnectionSheetSize(options.SheetSizeName);
            GetSheetDimensions(resolvedSheetSize, out double rawW, out double rawH);
            double scale = Math.Max(1.0, options.DrawingScale);
            double frameW = rawW * scale;
            double frameH = rawH * scale;
            double borderLeft = 25.0 * scale;
            double borderOther = 10.0 * scale;
            double textH = 2.6 * scale;
            double stepX = frameW + 40.0 * scale;
            double stepY = frameH + 40.0 * scale;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                EnsureStandardLayers(db, tr);
                ObjectId cnStyleId = EnsureChineseTextStyle(db, tr);

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                int cols = sheets.Count == 1 ? 1 : Math.Min(3, sheets.Count);
                for (int i = 0; i < sheets.Count; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    Point3d sheetOrigin = new Point3d(
                        basePoint.X + col * stepX,
                        basePoint.Y - row * stepY,
                        basePoint.Z);

                    ConnectionDesignInput input = (inputs != null && i < inputs.Count) ? inputs[i] : null;
                    string caption = input != null
                        ? $"图名: {input.NodeLabel} 详图 ({input.ConnectionId})"
                        : (sheets[i]?.SheetTitle ?? "钢结构节点详图");
                    string matSummary = input != null
                        ? $"材质: {input.PlateSteelGrade} | {input.MainSection?.Name ?? "-"}"
                        : string.Empty;

                    // 共用参数化标准图框与标题栏
                    var dummyParam = new SteelStructureParams
                    {
                        Tag = input?.ConnectionId ?? $"JD-{i + 1:D2}"
                    };
                    SteelHlrDrawingService.DrawStandardSheetFrameAndTitleBlock(
                        tr, ms, dummyParam, sheetOrigin,
                        resolvedSheetSize,
                        frameW, frameH, borderLeft, borderOther,
                        cnStyleId, textH, scale,
                        caption, matSummary, options);

                    // 将 420x297 节点详图内容按比例缩放到当前选定图框内
                    double contentScale = Math.Min(rawW / 420.0, rawH / 297.0) * scale;
                    Vector3d offset = new Vector3d(sheetOrigin.X, sheetOrigin.Y, sheetOrigin.Z);
                    RenderSingleSheet(tr, ms, sheets[i], offset, contentScale, cnStyleId,
                        db.Dimstyle, options.IncludeAxisLines);
                }

                tr.Commit();
            }
        }

        private static string ResolveConnectionSheetSize(string sheetSize)
        {
            string preferred = SteelHlrDrawingService.ResolvePreferredSheetSizeName();
            if (string.IsNullOrWhiteSpace(sheetSize))
                return preferred;
            string trimmed = sheetSize.Trim().ToUpperInvariant();
            if (trimmed == "A0")
                return "A0";
            return SteelHlrDrawingService.NormalizeSheetSizeName(trimmed, preferred);
        }

        private static void GetSheetDimensions(string sheetSize, out double widthMm, out double heightMm)
        {
            string resolved = ResolveConnectionSheetSize(sheetSize);
            if (resolved == "A0")
            {
                widthMm = 1189.0;
                heightMm = 841.0;
                return;
            }
            SteelHlrDrawingService.GetStandardSheetPaperMm(resolved, out widthMm, out heightMm);
        }

        private static void RenderSingleSheet(
            Transaction tr,
            BlockTableRecord ms,
            ConnectionDrawingSheet sheet,
            Vector3d offset,
            double s,
            ObjectId cnStyleId,
            ObjectId dimStyleId,
            bool includeAxisLines,
            bool skipFrameLayer = true)
        {
            if (sheet == null) return;

            if (sheet.Lines != null)
            {
                foreach (var l in sheet.Lines)
                {
                    if (!includeAxisLines &&
                        string.Equals(l.Layer, DwgLayers.Axis, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (skipFrameLayer && string.Equals(l.Layer, DwgLayers.Frame, StringComparison.OrdinalIgnoreCase)) continue;
                    var line = new Line(
                        new Point3d(l.X1 * s + offset.X, l.Y1 * s + offset.Y, offset.Z),
                        new Point3d(l.X2 * s + offset.X, l.Y2 * s + offset.Y, offset.Z))
                    {
                        Layer = SafeLayer(l.Layer),
                        ColorIndex = NormalizeColor(l.ColorIndex)
                    };
                    ms.AppendEntity(line);
                    tr.AddNewlyCreatedDBObject(line, true);
                }
            }

            if (sheet.Circles != null)
            {
                foreach (var c in sheet.Circles)
                {
                    if (!includeAxisLines &&
                        string.Equals(c.Layer, DwgLayers.Axis, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (c.Radius <= 1e-4) continue;
                    var circle = new Circle(
                        new Point3d(c.CenterX * s + offset.X, c.CenterY * s + offset.Y, offset.Z),
                        Vector3d.ZAxis,
                        c.Radius * s)
                    {
                        Layer = SafeLayer(c.Layer),
                        ColorIndex = NormalizeColor(c.ColorIndex)
                    };
                    ms.AppendEntity(circle);
                    tr.AddNewlyCreatedDBObject(circle, true);
                }
            }

            if (sheet.Polylines != null)
            {
                foreach (var p in sheet.Polylines)
                {
                    if (!includeAxisLines &&
                        string.Equals(p.Layer, DwgLayers.Axis, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (skipFrameLayer && string.Equals(p.Layer, DwgLayers.Frame, StringComparison.OrdinalIgnoreCase)) continue;
                    if (p.Points == null || p.Points.Count < 2) continue;
                    var pl = new Polyline(p.Points.Count)
                    {
                        Layer = SafeLayer(p.Layer),
                        ColorIndex = NormalizeColor(p.ColorIndex),
                        Closed = p.IsClosed
                    };
                    for (int idx = 0; idx < p.Points.Count; idx++)
                    {
                        pl.AddVertexAt(idx, new Point2d(p.Points[idx].X * s + offset.X, p.Points[idx].Y * s + offset.Y), 0.0, p.ConstantWidth * s, p.ConstantWidth * s);
                    }
                    ms.AppendEntity(pl);
                    tr.AddNewlyCreatedDBObject(pl, true);
                }
            }

            if (sheet.Texts != null)
            {
                foreach (var t in sheet.Texts)
                {
                    if (!includeAxisLines &&
                        string.Equals(t.Layer, DwgLayers.Axis, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (string.IsNullOrEmpty(t.Text)) continue;
                    if (skipFrameLayer && string.Equals(t.Layer, DwgLayers.Frame, StringComparison.OrdinalIgnoreCase)) continue;
                    var pt = new Point3d(t.X * s + offset.X, t.Y * s + offset.Y, offset.Z);
                    var dbText = new DBText
                    {
                        TextString = t.Text,
                        Height = Math.Max(0.8 * s, t.Height * s),
                        Rotation = t.RotationDeg * Math.PI / 180.0,
                        Layer = SafeLayer(t.Layer),
                        ColorIndex = NormalizeColor(t.ColorIndex),
                        TextStyleId = cnStyleId,
                        Position = pt
                    };

                    if (t.HorizontalAlignment != 0 || t.VerticalAlignment != 0)
                    {
                        dbText.HorizontalMode = t.HorizontalAlignment switch
                        {
                            1 => TextHorizontalMode.TextCenter,
                            2 => TextHorizontalMode.TextRight,
                            _ => TextHorizontalMode.TextLeft
                        };
                        dbText.VerticalMode = t.VerticalAlignment switch
                        {
                            1 => TextVerticalMode.TextBottom,
                            2 => TextVerticalMode.TextVerticalMid,
                            3 => TextVerticalMode.TextTop,
                            _ => TextVerticalMode.TextBase
                        };
                        dbText.AlignmentPoint = pt;
                    }

                    ms.AppendEntity(dbText);
                    tr.AddNewlyCreatedDBObject(dbText, true);
                }
            }

            if (sheet.Dimensions != null)
            {
                foreach (var d in sheet.Dimensions)
                {
                    if (!includeAxisLines &&
                        string.Equals(d.Layer, DwgLayers.Axis, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var p1 = new Point3d(d.X1 * s + offset.X, d.Y1 * s + offset.Y, offset.Z);
                    var p2 = new Point3d(d.X2 * s + offset.X, d.Y2 * s + offset.Y, offset.Z);
                    var dimPt = new Point3d(d.DimLineX * s + offset.X, d.DimLineY * s + offset.Y, offset.Z);
                    double rot = d.IsVertical ? Math.PI * 0.5 : 0.0;

                    var dim = new RotatedDimension(rot, p1, p2, dimPt, d.TextOverride ?? string.Empty, dimStyleId)
                    {
                        Layer = SafeLayer(d.Layer),
                        Dimtxt = Math.Max(1.2 * s, d.TextHeight * s)
                    };
                    ms.AppendEntity(dim);
                    tr.AddNewlyCreatedDBObject(dim, true);
                }
            }

            if (sheet.WeldSymbols != null)
            {
                foreach (var w in sheet.WeldSymbols)
                {
                    RenderWeldSymbol(tr, ms, w, offset, s, cnStyleId);
                }
            }
        }

        private static void RenderWeldSymbol(
            Transaction tr,
            BlockTableRecord ms,
            DwgWeldSymbol2D weld,
            Vector3d offset,
            double s,
            ObjectId cnStyleId)
        {
            string layer = SafeLayer(weld.Layer);
            double refLen = (Math.Abs(weld.RefLineLength) < 6.0 ? 15.0 : Math.Abs(weld.RefLineLength)) * s;
            double dir = weld.RefLineLength >= 0.0 ? 1.0 : -1.0;

            double ax = weld.ArrowX * s + offset.X;
            double ay = weld.ArrowY * s + offset.Y;
            double kx = weld.KneeX * s + offset.X;
            double ky = weld.KneeY * s + offset.Y;
            double endX = kx + dir * refLen;

            AddLine(tr, ms, ax, ay, kx, ky, offset.Z, layer);
            AddLine(tr, ms, kx, ky, endX, ky, offset.Z, layer);
            AddLine(tr, ms, kx, ky - 1.2 * s, endX, ky - 1.2 * s, offset.Z, layer);

            double symX = kx + dir * (refLen * 0.45);
            if (!string.IsNullOrWhiteSpace(weld.ArrowSideSize))
            {
                AddText(tr, ms, symX - 1.0 * s, ky + 0.5 * s, offset.Z, weld.ArrowSideSize, 1.85 * s, layer, cnStyleId);
            }
            if (!string.IsNullOrWhiteSpace(weld.TailNote))
            {
                AddLine(tr, ms, endX, ky, endX + dir * 2.0 * s, ky + 1.8 * s, offset.Z, layer);
                AddLine(tr, ms, endX, ky, endX + dir * 2.0 * s, ky - 1.8 * s, offset.Z, layer);
                AddText(tr, ms, endX + dir * 2.5 * s, ky - 0.8 * s, offset.Z, weld.TailNote, 1.85 * s, layer, cnStyleId);
            }
        }

        private static void AddLine(Transaction tr, BlockTableRecord ms, double x1, double y1, double x2, double y2, double z, string layer)
        {
            var line = new Line(new Point3d(x1, y1, z), new Point3d(x2, y2, z)) { Layer = layer };
            ms.AppendEntity(line);
            tr.AddNewlyCreatedDBObject(line, true);
        }

        private static void AddText(Transaction tr, BlockTableRecord ms, double x, double y, double z, string text, double height, string layer, ObjectId styleId)
        {
            var t = new DBText
            {
                Position = new Point3d(x, y, z),
                TextString = text,
                Height = height,
                Layer = layer,
                TextStyleId = styleId
            };
            ms.AppendEntity(t);
            tr.AddNewlyCreatedDBObject(t, true);
        }

        private static void EnsureStandardLayers(Database db, Transaction tr)
        {
            EnsureLayer(db, tr, DwgLayers.Outline, 7);
            EnsureLayer(db, tr, DwgLayers.Plate, 4);
            EnsureLayer(db, tr, DwgLayers.Bolt, 2);
            EnsureLayer(db, tr, DwgLayers.Center, 1);
            EnsureLayer(db, tr, DwgLayers.Axis, 1);
            EnsureLayer(db, tr, DwgLayers.Hidden, 8);
            EnsureLayer(db, tr, DwgLayers.Dim, 3);
            EnsureLayer(db, tr, DwgLayers.Text, 7);
            EnsureLayer(db, tr, DwgLayers.Weld, 6);
            EnsureLayer(db, tr, DwgLayers.Frame, 7);
            EnsureLayer(db, tr, SteelHlrDrawingService.LayerFrame, 7);
        }

        private static void EnsureLayer(Database db, Transaction tr, string name, short colorIndex)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(name)) return;
            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = name,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static ObjectId EnsureChineseTextStyle(Database db, Transaction tr)
        {
            TextStyleTable st = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (st.Has(CnTextStyleName))
                return st[CnTextStyleName];

            st.UpgradeOpen();
            var tsr = new TextStyleTableRecord
            {
                Name = CnTextStyleName,
                Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor("宋体", false, false, 134, 2)
            };
            ObjectId id = st.Add(tsr);
            tr.AddNewlyCreatedDBObject(tsr, true);
            return id;
        }

        private static string SafeLayer(string layer)
            => string.IsNullOrWhiteSpace(layer) ? DwgLayers.Outline : layer;

        private static int NormalizeColor(int colorIndex)
            => (colorIndex > 0 && colorIndex < 256) ? colorIndex : 256;
    }
}
