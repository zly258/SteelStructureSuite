using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Standards;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 原生 DWG 节点详图与验算汇总表生成器：
    /// 直接通过 AutoCAD/ZWCAD Database API 生成原生图形实体与中文文字样式，
    /// 支持插入当前 DWG 或保存为新建 DWG（单张或网格合并+验算汇总表），彻底杜绝 DXF 乱码。
    /// </summary>
    public static class ConnectionDwgDrawingService
    {
        private const string CnTextStyleName = "SS_CN";
        private const double SheetStepX = 460.0;
        private const double SheetStepY = 340.0;

        public static void InsertSheetsIntoCurrentDwg(
            Database db,
            Point3d basePoint,
            IList<ConnectionDrawingSheet> sheets,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> verificationItems = null)
        {
            if (db == null || sheets == null || sheets.Count == 0) return;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            using (DocumentLock dl = doc?.LockDocument())
            {
                RenderSheetsIntoDatabase(db, basePoint, sheets, verificationItems);
            }
        }

        public static string ExportSheetsToNewDwgFile(
            string filePath,
            IList<ConnectionDrawingSheet> sheets,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> verificationItems = null)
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
                RenderSheetsIntoDatabase(newDb, Point3d.Origin, sheets, verificationItems);
                newDb.SaveAs(normalized, DwgVersion.Current);
            }

            return normalized;
        }

        private static void RenderSheetsIntoDatabase(
            Database db,
            Point3d basePoint,
            IList<ConnectionDrawingSheet> sheets,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> verificationItems)
        {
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
                    Vector3d offset = new Vector3d(
                        basePoint.X + col * SheetStepX,
                        basePoint.Y - row * SheetStepY,
                        basePoint.Z);

                    RenderSingleSheet(tr, ms, sheets[i], offset, cnStyleId);
                }

                if (verificationItems != null && verificationItems.Count > 0)
                {
                    int totalRows = (sheets.Count + cols - 1) / cols;
                    Point3d tableOrigin = new Point3d(
                        basePoint.X,
                        basePoint.Y - totalRows * SheetStepY - 10.0,
                        basePoint.Z);
                    InsertVerificationSummaryTable(db, tr, ms, tableOrigin, verificationItems, cnStyleId);
                }

                tr.Commit();
            }
        }

        private static void RenderSingleSheet(
            Transaction tr,
            BlockTableRecord ms,
            ConnectionDrawingSheet sheet,
            Vector3d offset,
            ObjectId cnStyleId)
        {
            if (sheet == null) return;

            if (sheet.Lines != null)
            {
                foreach (var l in sheet.Lines)
                {
                    var line = new Line(
                        new Point3d(l.X1 + offset.X, l.Y1 + offset.Y, offset.Z),
                        new Point3d(l.X2 + offset.X, l.Y2 + offset.Y, offset.Z))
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
                    if (c.Radius <= 1e-4) continue;
                    var circle = new Circle(
                        new Point3d(c.CenterX + offset.X, c.CenterY + offset.Y, offset.Z),
                        Vector3d.ZAxis,
                        c.Radius)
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
                    if (p.Points == null || p.Points.Count < 2) continue;
                    var pl = new Polyline(p.Points.Count)
                    {
                        Layer = SafeLayer(p.Layer),
                        ColorIndex = NormalizeColor(p.ColorIndex),
                        Closed = p.IsClosed
                    };
                    for (int idx = 0; idx < p.Points.Count; idx++)
                    {
                        pl.AddVertexAt(idx, new Point2d(p.Points[idx].X + offset.X, p.Points[idx].Y + offset.Y), 0.0, p.ConstantWidth, p.ConstantWidth);
                    }
                    ms.AppendEntity(pl);
                    tr.AddNewlyCreatedDBObject(pl, true);
                }
            }

            if (sheet.Texts != null)
            {
                foreach (var t in sheet.Texts)
                {
                    if (string.IsNullOrEmpty(t.Text)) continue;
                    var pt = new Point3d(t.X + offset.X, t.Y + offset.Y, offset.Z);
                    var dbText = new DBText
                    {
                        TextString = t.Text,
                        Height = Math.Max(0.8, t.Height),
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
                    var p1 = new Point3d(d.X1 + offset.X, d.Y1 + offset.Y, offset.Z);
                    var p2 = new Point3d(d.X2 + offset.X, d.Y2 + offset.Y, offset.Z);
                    var dimPt = new Point3d(d.DimLineX + offset.X, d.DimLineY + offset.Y, offset.Z);
                    double rot = d.IsVertical ? Math.PI * 0.5 : 0.0;

                    var dim = new RotatedDimension(rot, p1, p2, dimPt, d.TextOverride ?? string.Empty, ObjectId.Null)
                    {
                        Layer = SafeLayer(d.Layer),
                        Dimtxt = Math.Max(1.2, d.TextHeight)
                    };
                    ms.AppendEntity(dim);
                    tr.AddNewlyCreatedDBObject(dim, true);
                }
            }

            if (sheet.WeldSymbols != null)
            {
                foreach (var w in sheet.WeldSymbols)
                {
                    RenderWeldSymbol(tr, ms, w, offset, cnStyleId);
                }
            }
        }

        private static void RenderWeldSymbol(
            Transaction tr,
            BlockTableRecord ms,
            DwgWeldSymbol2D weld,
            Vector3d offset,
            ObjectId cnStyleId)
        {
            string layer = SafeLayer(weld.Layer);
            double refLen = Math.Abs(weld.RefLineLength) < 6.0 ? 15.0 : Math.Abs(weld.RefLineLength);
            double dir = weld.RefLineLength >= 0.0 ? 1.0 : -1.0;

            double ax = weld.ArrowX + offset.X;
            double ay = weld.ArrowY + offset.Y;
            double kx = weld.KneeX + offset.X;
            double ky = weld.KneeY + offset.Y;
            double endX = kx + dir * refLen;

            AddLine(tr, ms, ax, ay, kx, ky, offset.Z, layer);
            AddLine(tr, ms, kx, ky, endX, ky, offset.Z, layer);
            AddLine(tr, ms, kx, ky - 1.2, endX, ky - 1.2, offset.Z, layer);

            double symX = kx + dir * (refLen * 0.45);
            if (!string.IsNullOrWhiteSpace(weld.ArrowSideSize))
            {
                AddText(tr, ms, symX - 1.0, ky + 0.5, offset.Z, weld.ArrowSideSize, 1.85, layer, cnStyleId);
            }
            if (!string.IsNullOrWhiteSpace(weld.TailNote))
            {
                AddLine(tr, ms, endX, ky, endX + dir * 2.0, ky + 1.8, offset.Z, layer);
                AddLine(tr, ms, endX, ky, endX + dir * 2.0, ky - 1.8, offset.Z, layer);
                AddText(tr, ms, endX + dir * 2.5, ky - 0.8, offset.Z, weld.TailNote, 1.85, layer, cnStyleId);
            }
        }

        private static void InsertVerificationSummaryTable(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d insertPt,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items,
            ObjectId cnStyleId)
        {
            int colCount = 7;
            int rowCount = items.Count + 2;
            double textH = 3.2;

            Table tb = new Table();
            tb.SetDatabaseDefaults(db);
            tb.TableStyle = db.Tablestyle;
            tb.Position = insertPt;
            tb.SetSize(rowCount, colCount);
            tb.SetRowHeight(textH * 2.4);

            double[] widths = { 32, 60, 82, 74, 36, 56, 36 };
            for (int c = 0; c < colCount; c++)
                tb.Columns[c].Width = widths[c];

            tb.Cells[0, 0].TextString = "钢结构深化节点力学计算与规范复核汇总表";
            tb.Cells[0, 0].TextStyleId = cnStyleId;
            tb.Cells[0, 0].TextHeight = textH * 1.15;
            tb.Cells[0, 0].Alignment = CellAlignment.MiddleCenter;

            string[] headers = { "节点编号", "节点类型", "主 / 次构件截面", "连接板与螺栓", "最大应力比 η", "规范依据", "验算结论" };
            for (int c = 0; c < colCount; c++)
            {
                tb.Cells[1, c].TextString = headers[c];
                tb.Cells[1, c].TextStyleId = cnStyleId;
                tb.Cells[1, c].TextHeight = textH;
                tb.Cells[1, c].Alignment = CellAlignment.MiddleCenter;
            }

            for (int i = 0; i < items.Count; i++)
            {
                var (input, calc, review) = items[i];
                var std = ComponentStandardRegistry.GetByConnectionType(input.ConnectionType);
                int r = i + 2;
                string[] vals =
                {
                    input.ConnectionId,
                    input.NodeLabel,
                    $"{input.MainSection?.Name ?? "-"} / {input.SecondarySection?.Name ?? "-"}",
                    $"t={input.PlateThicknessMm:F0} / {input.BoltRows}x{input.BoltColumns} M{input.BoltDiameterMm}",
                    calc.MaxUtilizationRatio.ToString("F3"),
                    std?.PrimaryStandardCode ?? "GB 50017-2017",
                    review.FailCount == 0 ? "通过" : $"不通过({review.FailCount})"
                };

                for (int c = 0; c < colCount; c++)
                {
                    tb.Cells[r, c].TextString = vals[c];
                    tb.Cells[r, c].TextStyleId = cnStyleId;
                    tb.Cells[r, c].TextHeight = textH * 0.9;
                    tb.Cells[r, c].Alignment = CellAlignment.MiddleCenter;
                }
            }

            tb.GenerateLayout();
            ms.AppendEntity(tb);
            tr.AddNewlyCreatedDBObject(tb, true);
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
            EnsureLayer(db, tr, DwgLayers.Hidden, 8);
            EnsureLayer(db, tr, DwgLayers.Dim, 3);
            EnsureLayer(db, tr, DwgLayers.Text, 7);
            EnsureLayer(db, tr, DwgLayers.Weld, 6);
            EnsureLayer(db, tr, DwgLayers.Frame, 7);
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
