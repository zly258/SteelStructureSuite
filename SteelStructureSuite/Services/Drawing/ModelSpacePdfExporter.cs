using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 模型空间图框直接导出矢量多页 PDF 服务（不依赖 Layout/图纸空间，不依赖打印机驱动 .pc3/.pc5）。
    /// 支持单文件多页合并导出，或按图框拆分为多份独立 PDF。
    /// </summary>
    public static class ModelSpacePdfExporter
    {
        /// <summary>
        /// 将指定模型空间图框矩形集合导出为一个多页 PDF（或按 splitPerSheet 拆分）。
        /// 返回实际写出的 PDF 文件路径列表。
        /// </summary>
        public static List<string> ExportFramesToPdf(
            Database db,
            IReadOnlyList<PdfSheetFrame> frames,
            string pdfPath,
            bool splitPerSheet = false,
            double marginMm = 4.0,
            bool monochrome = false)
        {
            var outputs = new List<string>();
            if (db == null || frames == null || frames.Count == 0)
                return outputs;
            if (string.IsNullOrWhiteSpace(pdfPath))
                throw new ArgumentException("PDF 输出路径不能为空。", nameof(pdfPath));

            string fullPath = Path.GetFullPath(pdfPath);
            if (!fullPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                fullPath += ".pdf";

            var cadCfg = UserSettings.GetCadDisplaySettings();
            string hiddenLayer = cadCfg?.LayerHidden ?? "SS_HIDDEN";
            string axisLayer = cadCfg?.LayerAxis ?? "SS_AXIS";
            Dictionary<string, LayerPdfStyle> layerStyles = BuildLayerStyleMap(db);

            if (!splitPerSheet || frames.Count == 1)
            {
                var doc = new VectorPdfDocument();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    var cachedEntities = CollectModelEntities(tr, ms);
                    for (int i = 0; i < frames.Count; i++)
                    {
                        RenderFrameToPage(doc, cachedEntities, frames[i], hiddenLayer, axisLayer, marginMm, layerStyles, monochrome);
                    }
                    tr.Commit();
                }
                doc.SaveToFile(fullPath);
                outputs.Add(fullPath);
                return outputs;
            }

            string dir = Path.GetDirectoryName(fullPath) ?? ".";
            string baseName = Path.GetFileNameWithoutExtension(fullPath);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var cachedEntities = CollectModelEntities(tr, ms);
                for (int i = 0; i < frames.Count; i++)
                {
                    var single = new VectorPdfDocument();
                    RenderFrameToPage(single, cachedEntities, frames[i], hiddenLayer, axisLayer, marginMm, layerStyles, monochrome);
                    string sheetFile = Path.Combine(dir, $"{baseName}_{i + 1:D2}.pdf");
                    single.SaveToFile(sheetFile);
                    outputs.Add(sheetFile);
                }
                tr.Commit();
            }
            return outputs;
        }

        /// <summary>
        /// 自动扫描模型空间中的标准矩形图框闭合多段线（按从左到右、从上到下排序）。
        /// </summary>
        public static List<PdfSheetFrame> FindSheetFramesInModelSpace(Database db)
        {
            var result = new List<PdfSheetFrame>();
            if (db == null) return result;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var dedicated = new List<PdfSheetFrame>();
                var visibleFallback = new List<PdfSheetFrame>();
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead, false) is Polyline pl) || !pl.Closed || pl.NumberOfVertices < 4)
                        continue;
                    if (pl.NumberOfVertices > 6) continue;

                    string layer = pl.Layer ?? string.Empty;
                    bool isDedicatedFrameLayer =
                        layer.IndexOf("FRAME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        layer.IndexOf("BORDER", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        layer.IndexOf("图框", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isVisibleFallbackLayer = layer.IndexOf("VISIBLE", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isDedicatedFrameLayer && !isVisibleFallbackLayer) continue;

                    Extents3d ext;
                    try { ext = pl.GeometricExtents; } catch { continue; }
                    double w = ext.MaxPoint.X - ext.MinPoint.X;
                    double h = ext.MaxPoint.Y - ext.MinPoint.Y;
                    if (w < 200.0 || h < 150.0) continue;
                    double ratio = Math.Max(w / h, h / w);
                    if (ratio < 1.15 || ratio > 1.85) continue;

                    var targetList = isDedicatedFrameLayer ? dedicated : visibleFallback;
                    targetList.Add(new PdfSheetFrame
                    {
                        Title = $"Sheet_{targetList.Count + 1}",
                        OriginX = ext.MinPoint.X,
                        OriginY = ext.MinPoint.Y,
                        FrameWidth = w,
                        FrameHeight = h,
                        PaperWidthMm = w >= h ? 420.0 : 297.0,
                        PaperHeightMm = w >= h ? 297.0 : 420.0
                    });
                }
                result.AddRange(dedicated.Count > 0 ? dedicated : visibleFallback);
                tr.Commit();
            }

            // 过滤掉被其他候选图框完全包含的内框（例如标题栏/内图框）
            var outer = new List<PdfSheetFrame>();
            foreach (var cand in result)
            {
                bool isNested = result.Any(other =>
                    !ReferenceEquals(other, cand) &&
                    other.OriginX <= cand.OriginX + 1.0 &&
                    other.OriginY <= cand.OriginY + 1.0 &&
                    other.OriginX + other.FrameWidth >= cand.OriginX + cand.FrameWidth - 1.0 &&
                    other.OriginY + other.FrameHeight >= cand.OriginY + cand.FrameHeight - 1.0 &&
                    (other.FrameWidth * other.FrameHeight) > (cand.FrameWidth * cand.FrameHeight) * 1.05);
                if (!isNested) outer.Add(cand);
            }

            return outer
                .OrderByDescending(f => Math.Round(f.OriginY / 100.0))
                .ThenBy(f => f.OriginX)
                .ToList();
        }

        private sealed class CachedEntity
        {
            public Entity Entity;
            public Extents3d Extents;
        }

        private static List<CachedEntity> CollectModelEntities(Transaction tr, BlockTableRecord ms)
        {
            var list = new List<CachedEntity>();
            foreach (ObjectId id in ms)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead, false) is Entity ent)) continue;
                if (!ent.Visible) continue;
                try
                {
                    Extents3d ext = ent.GeometricExtents;
                    list.Add(new CachedEntity { Entity = ent, Extents = ext });
                }
                catch
                {
                    // 跳过无几何包围盒的辅助实体
                }
            }
            return list;
        }

        private static void RenderFrameToPage(
            VectorPdfDocument doc,
            IReadOnlyList<CachedEntity> entities,
            PdfSheetFrame frame,
            string hiddenLayer,
            string axisLayer,
            double marginMm,
            Dictionary<string, LayerPdfStyle> layerStyles,
            bool monochrome)
        {
            doc.AddPage(frame.PaperWidthMm, frame.PaperHeightMm);
            VectorPdfDocument.ComputeFrameTransform(frame, marginMm, out double scale, out double offX, out double offY);
            double minX = frame.OriginX;
            double maxX = frame.OriginX + frame.FrameWidth;
            double minY = frame.OriginY;
            double maxY = frame.OriginY + frame.FrameHeight;
            double tol = Math.Max(frame.FrameWidth, frame.FrameHeight) * 0.01;

            Tuple<double, double> Map(double wx, double wy) =>
                Tuple.Create(offX + (wx - minX) * scale, offY + (wy - minY) * scale);

            for (int i = 0; i < entities.Count; i++)
            {
                Extents3d ext = entities[i].Extents;
                if (ext.MaxPoint.X < minX - tol || ext.MinPoint.X > maxX + tol ||
                    ext.MaxPoint.Y < minY - tol || ext.MinPoint.Y > maxY + tol)
                    continue;

                EmitEntity(doc, entities[i].Entity, scale, Map, hiddenLayer, axisLayer, 0, layerStyles, monochrome);
            }
        }

        private static void EmitEntity(
            VectorPdfDocument doc,
            Entity ent,
            double scale,
            Func<double, double, Tuple<double, double>> map,
            string hiddenLayer,
            string axisLayer,
            int depth,
            Dictionary<string, LayerPdfStyle> layerStyles,
            bool monochrome)
        {
            if (ent == null || depth > 2) return;

            ResolveStyle(ent, hiddenLayer, axisLayer, layerStyles, monochrome, out byte r, out byte g, out byte b, out PdfLineStyle style, out double lwPt);

            if (ent is Line line)
            {
                var p1 = map(line.StartPoint.X, line.StartPoint.Y);
                var p2 = map(line.EndPoint.X, line.EndPoint.Y);
                doc.DrawLine(p1.Item1, p1.Item2, p2.Item1, p2.Item2, lwPt, r, g, b, style);
            }
            else if (ent is Polyline pl)
            {
                int n = pl.NumberOfVertices;
                if (n < 2) return;
                var pts = new List<Tuple<double, double>>(n * 2);
                for (int i = 0; i < n; i++)
                {
                    Point2d cur = pl.GetPoint2dAt(i);
                    pts.Add(map(cur.X, cur.Y));
                    double bulge = pl.GetBulgeAt(i);
                    if (Math.Abs(bulge) > 1e-4 && (i < n - 1 || pl.Closed))
                    {
                        Point2d next = pl.GetPoint2dAt((i + 1) % n);
                        AppendBulgeSamples(cur, next, bulge, pts, map);
                    }
                }
                doc.DrawPolyline(pts, pl.Closed, lwPt, r, g, b, style);
            }
            else if (ent is Circle cir)
            {
                var c = map(cir.Center.X, cir.Center.Y);
                doc.DrawCircle(c.Item1, c.Item2, cir.Radius * scale, lwPt, r, g, b, style);
            }
            else if (ent is Arc arc)
            {
                var c = map(arc.Center.X, arc.Center.Y);
                doc.DrawArc(c.Item1, c.Item2, arc.Radius * scale, arc.StartAngle, arc.EndAngle, lwPt, r, g, b, style);
            }
            else if (ent is DBText txt)
            {
                var p = map(txt.Position.X, txt.Position.Y);
                double fs = Math.Max(3.0, txt.Height * scale * 1.15);
                doc.DrawText(p.Item1, p.Item2, txt.TextString, fs, txt.Rotation, r, g, b);
            }
            else if (ent is MText mt)
            {
                string raw = StripMTextCodes(mt.Text);
                string[] lines = raw.Split(new[] { '\n' }, StringSplitOptions.None);
                double fs = Math.Max(3.0, mt.TextHeight * scale * 1.15);
                double lineStep = fs * 1.32;
                double sin = Math.Sin(mt.Rotation);
                double cos = Math.Cos(mt.Rotation);
                var basePt = map(mt.Location.X, mt.Location.Y);
                for (int i = 0; i < lines.Length; i++)
                {
                    double dy = -(i + 0.85) * lineStep;
                    double lx = basePt.Item1 - dy * sin;
                    double ly = basePt.Item2 + dy * cos;
                    doc.DrawText(lx, ly, lines[i], fs, mt.Rotation, r, g, b);
                }
            }
            else if (ent is Solid sol)
            {
                var pts = new List<Tuple<double, double>>(4)
                {
                    map(sol.GetPointAt(0).X, sol.GetPointAt(0).Y),
                    map(sol.GetPointAt(1).X, sol.GetPointAt(1).Y),
                    map(sol.GetPointAt(3).X, sol.GetPointAt(3).Y),
                    map(sol.GetPointAt(2).X, sol.GetPointAt(2).Y)
                };
                doc.FillPolygon(pts, r, g, b);
            }
            else if (ent is Dimension || ent is Hatch || ent is Region || ent is Table || ent is BlockReference || ent is Leader)
            {
                var exploded = new DBObjectCollection();
                try
                {
                    ent.Explode(exploded);
                    foreach (DBObject obj in exploded)
                    {
                        if (obj is Entity subEnt)
                        {
                            EmitEntity(doc, subEnt, scale, map, hiddenLayer, axisLayer, depth + 1, layerStyles, monochrome);
                        }
                        obj.Dispose();
                    }
                }
                catch
                {
                    foreach (DBObject obj in exploded)
                    {
                        try { obj.Dispose(); } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[ModelSpacePdfExporter] " + exSilent1.Message); }
                    }
                }
            }
        }

        private static void AppendBulgeSamples(
            Point2d a,
            Point2d b,
            double bulge,
            List<Tuple<double, double>> target,
            Func<double, double, Tuple<double, double>> map)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double chord = Math.Sqrt(dx * dx + dy * dy);
            if (chord < 1e-6) return;
            double theta = 4.0 * Math.Atan(bulge);
            double sinHalf = Math.Sin(theta * 0.5);
            if (Math.Abs(sinHalf) < 1e-6) return;
            double radius = Math.Abs(chord / (2.0 * sinHalf));
            double midX = (a.X + b.X) * 0.5;
            double midY = (a.Y + b.Y) * 0.5;
            double d = Math.Sqrt(Math.Max(0.0, radius * radius - chord * chord * 0.25));
            double nx = -dy / chord;
            double ny = dx / chord;
            double sign = bulge > 0 ? (Math.Abs(theta) < Math.PI ? 1.0 : -1.0) : (Math.Abs(theta) < Math.PI ? -1.0 : 1.0);
            double cx = midX + sign * d * nx;
            double cy = midY + sign * d * ny;
            double a0 = Math.Atan2(a.Y - cy, a.X - cx);
            int segs = Math.Max(4, Math.Min(24, (int)Math.Ceiling(Math.Abs(theta) / (Math.PI / 12.0))));
            for (int s = 1; s < segs; s++)
            {
                double ang = a0 + theta * s / segs;
                target.Add(map(cx + radius * Math.Cos(ang), cy + radius * Math.Sin(ang)));
            }
        }

        private sealed class LayerPdfStyle
        {
            public byte R;
            public byte G;
            public byte B;
            public double LineWeightPt;
            public string Linetype = string.Empty;
        }

        private static Dictionary<string, LayerPdfStyle> BuildLayerStyleMap(Database db)
        {
            var map = new Dictionary<string, LayerPdfStyle>(StringComparer.OrdinalIgnoreCase);
            if (db == null) return map;
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt)
                    {
                        LayerTableRecord rec = tr.GetObject(id, OpenMode.ForRead, false) as LayerTableRecord;
                        if (rec == null || rec.IsErased) continue;
                        byte r = 0, g = 0, b = 0;
                        try
                        {
                            Color c = rec.Color;
                            if (c.IsByAci && c.ColorIndex == 7) { r = 0; g = 0; b = 0; }
                            else
                            {
                                var dc = c.ColorValue;
                                r = dc.R; g = dc.G; b = dc.B;
                            }
                        }
                        catch { }
                        double lw = 0.55;
                        try
                        {
                            int lwi = (int)rec.LineWeight;
                            if (lwi > 0) lw = Math.Max(0.18, Math.Min(1.6, lwi / 100.0 * 72.0 / 25.4));
                        }
                        catch { }
                        string ltName = string.Empty;
                        try
                        {
                            LinetypeTable ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                            if (!rec.LinetypeObjectId.IsNull)
                            {
                                LinetypeTableRecord ltr = tr.GetObject(rec.LinetypeObjectId, OpenMode.ForRead, false) as LinetypeTableRecord;
                                if (ltr != null) ltName = ltr.Name ?? string.Empty;
                            }
                        }
                        catch { }
                        map[rec.Name] = new LayerPdfStyle { R = r, G = g, B = b, LineWeightPt = lw, Linetype = ltName };
                    }
                    tr.Commit();
                }
            }
            catch { }
            return map;
        }

        private static void ResolveStyle(
            Entity ent,
            string hiddenLayer,
            string axisLayer,
            Dictionary<string, LayerPdfStyle> layerStyles,
            bool monochrome,
            out byte r,
            out byte g,
            out byte b,
            out PdfLineStyle style,
            out double lwPt)
        {
            string layer = ent.Layer ?? string.Empty;
            string lt = ent.Linetype ?? string.Empty;
            LayerPdfStyle layerStyle = null;
            if (layerStyles != null) layerStyles.TryGetValue(layer, out layerStyle);
            if (string.IsNullOrEmpty(lt) && layerStyle != null) lt = layerStyle.Linetype ?? string.Empty;

            if (string.Equals(layer, hiddenLayer, StringComparison.OrdinalIgnoreCase) ||
                lt.IndexOf("HID", StringComparison.OrdinalIgnoreCase) >= 0 ||
                lt.IndexOf("DASH", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                style = PdfLineStyle.Dashed;
                lwPt = 0.30;
            }
            else if (string.Equals(layer, axisLayer, StringComparison.OrdinalIgnoreCase) ||
                     layer.IndexOf("AXIS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     layer.IndexOf("轴", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     lt.IndexOf("CENTER", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                style = PdfLineStyle.Center;
                lwPt = 0.25;
            }
            else
            {
                style = PdfLineStyle.Solid;
                lwPt = 0.50;
            }

            // 线宽：优先实体自身显式线宽（1/100 mm），否则使用图层线宽
            try
            {
                int entLw = (int)ent.LineWeight;
                if (entLw > 0)
                    lwPt = Math.Max(0.18, Math.Min(1.6, entLw / 100.0 * 72.0 / 25.4));
                else if (layerStyle != null && layerStyle.LineWeightPt > 0.1)
                    lwPt = layerStyle.LineWeightPt;
            }
            catch { }

            if (monochrome)
            {
                r = 0; g = 0; b = 0;
                return;
            }

            try
            {
                var c = ent.Color;
                if (c.IsByLayer)
                {
                    if (layerStyle != null) { r = layerStyle.R; g = layerStyle.G; b = layerStyle.B; }
                    else { r = 0; g = 0; b = 0; }
                }
                else if (c.IsByAci && c.ColorIndex == 7)
                {
                    r = 0; g = 0; b = 0;
                }
                else
                {
                    var dc = c.ColorValue;
                    r = dc.R; g = dc.G; b = dc.B;
                }
            }
            catch
            {
                if (layerStyle != null) { r = layerStyle.R; g = layerStyle.G; b = layerStyle.B; }
                else { r = 0; g = 0; b = 0; }
            }
        }

        private static string StripMTextCodes(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string s = text.Replace("\\P", "\n").Replace("\\p", "\n").Replace("\\~", " ");
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch == '\\' && i + 1 < s.Length)
                {
                    char next = s[i + 1];
                    if (next == '\\' || next == '{' || next == '}')
                    {
                        sb.Append(next); i++; continue;
                    }
                    // 无分号的单字符开关控制码（下划线/上划线/删除线/换行对齐）
                    if (next == 'L' || next == 'l' || next == 'O' || next == 'o' ||
                        next == 'K' || next == 'k' || next == 'X')
                    {
                        i++; continue;
                    }
                    // 堆叠文字 \S1/2; / \S1#2; / \S+0.1^-0.1; 保留正文内容
                    if (next == 'S' || next == 's')
                    {
                        int endS = s.IndexOf(';', i + 2);
                        if (endS > i + 1)
                        {
                            string stacked = s.Substring(i + 2, endS - (i + 2)).Replace('^', '/').Replace('#', '/');
                            sb.Append(stacked);
                            i = endS;
                            continue;
                        }
                    }
                    // 跳过其余带分号格式控制序列（例如 \fSimSun|...; 或 \H1.2x;，不设硬编码 64 字符上限）
                    int semi = s.IndexOf(';', i + 1);
                    if (semi > i) { i = semi; continue; }
                }
                if (ch == '{' || ch == '}') continue;
                sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}
