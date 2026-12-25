using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>单张待排版钢板零件（纯数据模型，支持矩形及可选二维异形轮廓）。</summary>
    public sealed class PlatePartSpec
    {
        public string PartMark { get; set; } = string.Empty;
        public string Material { get; set; } = "Q355B";
        public double ThicknessMm { get; set; } = 12.0;
        public double WidthMm { get; set; }
        public double LengthMm { get; set; }
        public int Quantity { get; set; } = 1;
        /// <summary>可选局部二维闭合轮廓点（以左下角为基准，空则按矩形 WidthMm×LengthMm）。</summary>
        public List<Tuple<double, double>> ContourPoints { get; set; }
    }

    /// <summary>标准原料钢板规格。</summary>
    public sealed class StockPlateSheetSpec
    {
        public double WidthMm { get; set; } = 1500.0;
        public double LengthMm { get; set; } = 6000.0;

        public StockPlateSheetSpec() { }

        public StockPlateSheetSpec(double widthMm, double lengthMm)
        {
            WidthMm = widthMm;
            LengthMm = lengthMm;
        }
    }

    /// <summary>2D 钢板排版套料参数。</summary>
    public sealed class PlateNestingOptions
    {
        public List<StockPlateSheetSpec> StockSheets { get; } = new List<StockPlateSheetSpec>
        {
            new StockPlateSheetSpec(1500.0, 6000.0),
            new StockPlateSheetSpec(2000.0, 6000.0)
        };
        public double KerfMm { get; set; } = 4.0;
        public double EdgeMarginMm { get; set; } = 15.0;
        public bool AllowRotate90 { get; set; } = true;
    }

    /// <summary>单件钢板在原板上的摆放结果。</summary>
    public sealed class PlacedPlatePart
    {
        public string PartMark { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double PlacedWidthMm { get; set; }
        public double PlacedLengthMm { get; set; }
        public bool Rotated90 { get; set; }
        public List<Tuple<double, double>> WorldContourPoints { get; } = new List<Tuple<double, double>>();
    }

    /// <summary>单张原料钢板的排版方案。</summary>
    public sealed class PlateNestingSheetPlan
    {
        public int SheetIndex { get; set; }
        public double ThicknessMm { get; set; }
        public string Material { get; set; } = "Q355B";
        public double StockWidthMm { get; set; }
        public double StockLengthMm { get; set; }
        public List<PlacedPlatePart> Placements { get; } = new List<PlacedPlatePart>();
        public double UsedAreaMm2 { get; set; }
        public double UtilizationPercent =>
            StockWidthMm * StockLengthMm > 1e-6
                ? Math.Min(100.0, Math.Round(UsedAreaMm2 / (StockWidthMm * StockLengthMm) * 100.0, 1))
                : 0.0;
    }

    /// <summary>2D 钢板套料整体结果。</summary>
    public sealed class PlateNestingResult
    {
        public List<PlateNestingSheetPlan> Sheets { get; } = new List<PlateNestingSheetPlan>();
        public List<string> OversizeParts { get; } = new List<string>();
        public int TotalPartCount { get; set; }
        public double OverallUtilizationPercent
        {
            get
            {
                double used = Sheets.Sum(s => s.UsedAreaMm2);
                double total = Sheets.Sum(s => s.StockWidthMm * s.StockLengthMm);
                return total > 1e-6 ? Math.Min(100.0, Math.Round(used / total * 100.0, 1)) : 0.0;
            }
        }
    }

    /// <summary>
    /// 零第三方/CAD 依赖的 2D 钢板套料与按板厚切割 DXF 导出器（Shelf/FFDH 算法，支持 90° 旋转、锯缝与边距）。
    /// </summary>
    public static class PlateNestingExporter
    {
        private sealed class ShelfRow
        {
            public double Y;
            public double Height;
            public double NextX;
        }

        private sealed class SheetWork
        {
            public PlateNestingSheetPlan Plan;
            public List<ShelfRow> Shelves = new List<ShelfRow>();
            public double NextY;
        }

        private sealed class NormalizedPart
        {
            public PlatePartSpec Source;
            public double EffectiveWidthMm;
            public double EffectiveLengthMm;
        }

        public static PlateNestingResult OptimizePlates(
            IEnumerable<PlatePartSpec> parts,
            PlateNestingOptions options = null)
        {
            var result = new PlateNestingResult();
            if (parts == null) return result;

            options = options ?? new PlateNestingOptions();
            double kerf = Math.Max(0.0, options.KerfMm);
            double margin = Math.Max(0.0, options.EdgeMarginMm);
            var stockCandidates = (options.StockSheets != null && options.StockSheets.Count > 0)
                ? options.StockSheets.Where(s => s != null && s.WidthMm > 50.0 && s.LengthMm > 50.0).OrderBy(s => s.WidthMm * s.LengthMm).ToList()
                : new List<StockPlateSheetSpec> { new StockPlateSheetSpec(1500.0, 6000.0) };

            var normalized = new List<NormalizedPart>();
            foreach (var p in parts)
            {
                if (p == null || p.Quantity <= 0 || p.ThicknessMm <= 0.1) continue;
                double effW = p.WidthMm;
                double effL = p.LengthMm;
                if (p.ContourPoints != null && p.ContourPoints.Count >= 3)
                {
                    // 以实际二维轮廓包围盒为准，杜绝旋转 90° 后轮廓越界或错位
                    double minX = p.ContourPoints.Min(pt => pt.Item1);
                    double maxX = p.ContourPoints.Max(pt => pt.Item1);
                    double minY = p.ContourPoints.Min(pt => pt.Item2);
                    double maxY = p.ContourPoints.Max(pt => pt.Item2);
                    effL = maxX - minX;
                    effW = maxY - minY;
                }
                if (effW <= 1.0 || effL <= 1.0) continue;
                normalized.Add(new NormalizedPart { Source = p, EffectiveWidthMm = effW, EffectiveLengthMm = effL });
            }

            var groups = normalized
                .GroupBy(n => new
                {
                    Thick = Math.Round(n.Source.ThicknessMm, 1),
                    Mat = string.IsNullOrWhiteSpace(n.Source.Material) ? "Q355B" : n.Source.Material.Trim()
                })
                .OrderBy(g => g.Key.Thick)
                .ThenBy(g => g.Key.Mat, StringComparer.OrdinalIgnoreCase);

            int sheetCounter = 1;
            foreach (var g in groups)
            {
                var expanded = new List<NormalizedPart>();
                foreach (var n in g)
                {
                    for (int i = 0; i < n.Source.Quantity; i++) expanded.Add(n);
                }
                result.TotalPartCount += expanded.Count;

                // 按最长边降序排列（FFDH 核心）
                expanded.Sort((a, b) =>
                {
                    double maxA = Math.Max(a.EffectiveWidthMm, a.EffectiveLengthMm);
                    double maxB = Math.Max(b.EffectiveWidthMm, b.EffectiveLengthMm);
                    int cmp = maxB.CompareTo(maxA);
                    return cmp != 0 ? cmp : (b.EffectiveWidthMm * b.EffectiveLengthMm).CompareTo(a.EffectiveWidthMm * a.EffectiveLengthMm);
                });

                var openSheets = new List<SheetWork>();
                foreach (var part in expanded)
                {
                    if (TryPlaceOnOpenSheets(openSheets, part, kerf, margin, options.AllowRotate90))
                        continue;

                    // 选择能放下该件且面积最小的原料板
                    StockPlateSheetSpec chosenStock = null;
                    bool rotateForNew = false;
                    foreach (var s in stockCandidates)
                    {
                        double uw = s.LengthMm - 2.0 * margin;
                        double uh = s.WidthMm - 2.0 * margin;
                        if (part.EffectiveLengthMm <= uw + 1e-6 && part.EffectiveWidthMm <= uh + 1e-6)
                        {
                            chosenStock = s; rotateForNew = false; break;
                        }
                        if (options.AllowRotate90 && part.EffectiveWidthMm <= uw + 1e-6 && part.EffectiveLengthMm <= uh + 1e-6)
                        {
                            chosenStock = s; rotateForNew = true; break;
                        }
                    }

                    if (chosenStock == null)
                    {
                        result.OversizeParts.Add($"{part.Source.PartMark} (PL{g.Key.Thick:0.#} {part.EffectiveWidthMm:0}x{part.EffectiveLengthMm:0})");
                        continue;
                    }

                    var work = new SheetWork
                    {
                        Plan = new PlateNestingSheetPlan
                        {
                            SheetIndex = sheetCounter++,
                            ThicknessMm = g.Key.Thick,
                            Material = g.Key.Mat,
                            StockWidthMm = chosenStock.WidthMm,
                            StockLengthMm = chosenStock.LengthMm
                        },
                        NextY = margin
                    };
                    openSheets.Add(work);
                    result.Sheets.Add(work.Plan);

                    double pw = rotateForNew ? part.EffectiveWidthMm : part.EffectiveLengthMm;
                    double ph = rotateForNew ? part.EffectiveLengthMm : part.EffectiveWidthMm;
                    var shelf = new ShelfRow { Y = work.NextY, Height = ph, NextX = margin + pw + kerf };
                    work.Shelves.Add(shelf);
                    work.NextY += ph + kerf;
                    AddPlacement(work.Plan, part, margin, shelf.Y, pw, ph, rotateForNew);
                }
            }

            return result;
        }

        private static bool TryPlaceOnOpenSheets(
            List<SheetWork> openSheets,
            NormalizedPart part,
            double kerf,
            double margin,
            bool allowRotate)
        {
            foreach (var work in openSheets)
            {
                double maxX = work.Plan.StockLengthMm - margin;
                double maxY = work.Plan.StockWidthMm - margin;

                foreach (var shelf in work.Shelves)
                {
                    if (TryPlaceOnShelf(work.Plan, shelf, part, maxX, kerf, false)) return true;
                    if (allowRotate && TryPlaceOnShelf(work.Plan, shelf, part, maxX, kerf, true)) return true;
                }

                // 新开一行 Shelf
                bool[] rots = allowRotate ? new[] { false, true } : new[] { false };
                foreach (bool rot in rots)
                {
                    double pw = rot ? part.EffectiveWidthMm : part.EffectiveLengthMm;
                    double ph = rot ? part.EffectiveLengthMm : part.EffectiveWidthMm;
                    if (margin + pw <= maxX + 1e-6 && work.NextY + ph <= maxY + 1e-6)
                    {
                        var shelf = new ShelfRow { Y = work.NextY, Height = ph, NextX = margin + pw + kerf };
                        work.Shelves.Add(shelf);
                        work.NextY += ph + kerf;
                        AddPlacement(work.Plan, part, margin, shelf.Y, pw, ph, rot);
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool TryPlaceOnShelf(
            PlateNestingSheetPlan plan,
            ShelfRow shelf,
            NormalizedPart part,
            double maxX,
            double kerf,
            bool rotate90)
        {
            double pw = rotate90 ? part.EffectiveWidthMm : part.EffectiveLengthMm;
            double ph = rotate90 ? part.EffectiveLengthMm : part.EffectiveWidthMm;
            if (ph > shelf.Height + 1e-6) return false;
            if (shelf.NextX + pw > maxX + 1e-6) return false;
            double x = shelf.NextX;
            shelf.NextX += pw + kerf;
            AddPlacement(plan, part, x, shelf.Y, pw, ph, rotate90);
            return true;
        }

        private static void AddPlacement(
            PlateNestingSheetPlan plan,
            NormalizedPart normPart,
            double x,
            double y,
            double placedLenX,
            double placedWidY,
            bool rotated90)
        {
            PlatePartSpec part = normPart.Source;
            var placement = new PlacedPlatePart
            {
                PartMark = part.PartMark ?? string.Empty,
                X = Math.Round(x, 2),
                Y = Math.Round(y, 2),
                PlacedLengthMm = Math.Round(placedLenX, 2),
                PlacedWidthMm = Math.Round(placedWidY, 2),
                Rotated90 = rotated90
            };

            if (part.ContourPoints != null && part.ContourPoints.Count >= 3)
            {
                double minX = part.ContourPoints.Min(p => p.Item1);
                double minY = part.ContourPoints.Min(p => p.Item2);
                double cLen = normPart.EffectiveLengthMm;
                foreach (var pt in part.ContourPoints)
                {
                    double lx = pt.Item1 - minX;
                    double ly = pt.Item2 - minY;
                    double wx = rotated90 ? x + ly : x + lx;
                    double wy = rotated90 ? y + (cLen - lx) : y + ly;
                    placement.WorldContourPoints.Add(Tuple.Create(Math.Round(wx, 2), Math.Round(wy, 2)));
                }
                plan.UsedAreaMm2 += ComputePolygonArea(placement.WorldContourPoints);
            }
            else
            {
                placement.WorldContourPoints.Add(Tuple.Create(placement.X, placement.Y));
                placement.WorldContourPoints.Add(Tuple.Create(placement.X + placement.PlacedLengthMm, placement.Y));
                placement.WorldContourPoints.Add(Tuple.Create(placement.X + placement.PlacedLengthMm, placement.Y + placement.PlacedWidthMm));
                placement.WorldContourPoints.Add(Tuple.Create(placement.X, placement.Y + placement.PlacedWidthMm));
                plan.UsedAreaMm2 += placedLenX * placedWidY;
            }

            plan.Placements.Add(placement);
        }

        private static double ComputePolygonArea(IReadOnlyList<Tuple<double, double>> pts)
        {
            double sum = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                sum += a.Item1 * b.Item2 - b.Item1 * a.Item2;
            }
            return Math.Abs(sum) * 0.5;
        }

        /// <summary>生成单张套料原板的 1:1 mm 标准 AutoCAD 2000 (AC1015) DXF 内容（含完整句柄、AcDb 子类标记与最小合法对象图）。</summary>
        public static string BuildSheetDxfContent(PlateNestingSheetPlan sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            double width = Math.Max(1.0, sheet.StockLengthMm);
            double height = Math.Max(1.0, sheet.StockWidthMm);
            long nextHandle = 0x100;
            string NextH() => (nextHandle++).ToString("X", CultureInfo.InvariantCulture);

            const string hVport = "2", hLtype = "5", hLayer = "3", hStyle = "4", hView = "6", hUcs = "7",
                hAppId = "9", hDimStyle = "A", hBlockRec = "1",
                hRootDict = "C", hGroupDict = "D", hPlotDict = "E", hPlotNormal = "F",
                hMsRec = "1F", hMsBlk = "20", hMsEnd = "21", hPsRec = "1B", hPsBlk = "1C", hPsEnd = "1D";

            var tables = new StringBuilder(4096);
            P(tables, 0, "SECTION"); P(tables, 2, "TABLES");
            WriteTableHead(tables, "VPORT", hVport, 1);
            P(tables, 0, "VPORT"); P(tables, 5, NextH()); P(tables, 330, hVport);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbViewportTableRecord");
            P(tables, 2, "*ACTIVE"); P(tables, 70, 0);
            P(tables, 10, "0"); P(tables, 20, "0"); P(tables, 11, "1"); P(tables, 21, "1");
            P(tables, 12, F(width * 0.5)); P(tables, 22, F(height * 0.5));
            P(tables, 13, "0"); P(tables, 23, "0"); P(tables, 14, "10"); P(tables, 24, "10");
            P(tables, 15, "10"); P(tables, 25, "10"); P(tables, 16, "0"); P(tables, 26, "0"); P(tables, 36, "1");
            P(tables, 17, "0"); P(tables, 27, "0"); P(tables, 37, "0");
            P(tables, 40, F(height * 1.08)); P(tables, 41, F(width / height)); P(tables, 42, "50");
            P(tables, 43, "0"); P(tables, 44, "0"); P(tables, 50, "0"); P(tables, 51, "0");
            P(tables, 71, 0); P(tables, 72, 1000); P(tables, 73, 1); P(tables, 74, 3);
            P(tables, 75, 0); P(tables, 76, 0); P(tables, 77, 0); P(tables, 78, 0);
            P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "LTYPE", hLtype, 3);
            WriteLtype(tables, NextH(), hLtype, "BYBLOCK", "");
            WriteLtype(tables, NextH(), hLtype, "BYLAYER", "");
            WriteLtype(tables, NextH(), hLtype, "CONTINUOUS", "Solid line");
            P(tables, 0, "ENDTAB");

            var layers = new[] { ("0", 7), ("STOCK_BORDER", 8), ("PLATE_OUTLINE", 7), ("PART_LABEL", 3) };
            WriteTableHead(tables, "LAYER", hLayer, layers.Length);
            foreach (var lyr in layers)
            {
                P(tables, 0, "LAYER"); P(tables, 5, NextH()); P(tables, 330, hLayer);
                P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbLayerTableRecord");
                P(tables, 2, lyr.Item1); P(tables, 70, 0); P(tables, 62, lyr.Item2);
                P(tables, 6, "CONTINUOUS"); P(tables, 290, 1); P(tables, 370, -3); P(tables, 390, hPlotNormal);
            }
            P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "STYLE", hStyle, 1);
            P(tables, 0, "STYLE"); P(tables, 5, NextH()); P(tables, 330, hStyle);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbTextStyleTableRecord");
            P(tables, 2, "STANDARD"); P(tables, 70, 0); P(tables, 40, "0"); P(tables, 41, "1");
            P(tables, 50, "0"); P(tables, 71, 0); P(tables, 42, "2.5"); P(tables, 3, "txt.shx"); P(tables, 4, "gbcbig.shx");
            P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "VIEW", hView, 0); P(tables, 0, "ENDTAB");
            WriteTableHead(tables, "UCS", hUcs, 0); P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "APPID", hAppId, 1);
            P(tables, 0, "APPID"); P(tables, 5, NextH()); P(tables, 330, hAppId);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbRegAppTableRecord");
            P(tables, 2, "ACAD"); P(tables, 70, 0);
            P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "DIMSTYLE", hDimStyle, 1);
            P(tables, 100, "AcDbDimStyleTable"); P(tables, 71, 1);
            P(tables, 0, "DIMSTYLE"); P(tables, 105, NextH()); P(tables, 330, hDimStyle);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbDimStyleTableRecord");
            P(tables, 2, "STANDARD"); P(tables, 70, 0);
            P(tables, 0, "ENDTAB");

            WriteTableHead(tables, "BLOCK_RECORD", hBlockRec, 2);
            P(tables, 0, "BLOCK_RECORD"); P(tables, 5, hMsRec); P(tables, 330, hBlockRec);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbBlockTableRecord"); P(tables, 2, "*Model_Space");
            P(tables, 0, "BLOCK_RECORD"); P(tables, 5, hPsRec); P(tables, 330, hBlockRec);
            P(tables, 100, "AcDbSymbolTableRecord"); P(tables, 100, "AcDbBlockTableRecord"); P(tables, 2, "*Paper_Space");
            P(tables, 0, "ENDTAB");
            P(tables, 0, "ENDSEC");

            var entities = new StringBuilder(4096);
            P(entities, 0, "SECTION"); P(entities, 2, "ENTITIES");
            AppendLwPolyline(entities, NextH(), hMsRec, "STOCK_BORDER", new[]
            {
                Tuple.Create(0.0, 0.0),
                Tuple.Create(sheet.StockLengthMm, 0.0),
                Tuple.Create(sheet.StockLengthMm, sheet.StockWidthMm),
                Tuple.Create(0.0, sheet.StockWidthMm)
            }, true);

            foreach (var p in sheet.Placements)
            {
                AppendLwPolyline(entities, NextH(), hMsRec, "PLATE_OUTLINE", p.WorldContourPoints, true);
                double cx = p.X + p.PlacedLengthMm * 0.5;
                double cy = p.Y + p.PlacedWidthMm * 0.5;
                double th = Math.Max(12.0, Math.Min(48.0, Math.Min(p.PlacedLengthMm, p.PlacedWidthMm) * 0.22));
                string label = string.IsNullOrWhiteSpace(p.PartMark)
                    ? "PL"
                    : p.PartMark.Replace("\r", " ").Replace("\n", " ").Trim();
                P(entities, 0, "TEXT"); P(entities, 5, NextH()); P(entities, 330, hMsRec);
                P(entities, 100, "AcDbEntity"); P(entities, 8, "PART_LABEL");
                P(entities, 100, "AcDbText");
                P(entities, 10, F(cx)); P(entities, 20, F(cy)); P(entities, 30, "0");
                P(entities, 40, F(th)); P(entities, 1, label);
                P(entities, 7, "STANDARD");
                P(entities, 100, "AcDbText");
            }
            P(entities, 0, "ENDSEC");

            string handSeed = (nextHandle + 16).ToString("X", CultureInfo.InvariantCulture);
            var sb = new StringBuilder(tables.Length + entities.Length + 2048);
            P(sb, 0, "SECTION"); P(sb, 2, "HEADER");
            P(sb, 9, "$ACADVER"); P(sb, 1, "AC1015");
            P(sb, 9, "$DWGCODEPAGE"); P(sb, 3, "ANSI_936");
            P(sb, 9, "$EXTMIN"); P(sb, 10, "0"); P(sb, 20, "0"); P(sb, 30, "0");
            P(sb, 9, "$EXTMAX"); P(sb, 10, F(width)); P(sb, 20, F(height)); P(sb, 30, "0");
            P(sb, 9, "$MEASUREMENT"); P(sb, 70, 1);
            P(sb, 9, "$INSUNITS"); P(sb, 70, 4);
            P(sb, 9, "$HANDSEED"); P(sb, 5, handSeed);
            P(sb, 0, "ENDSEC");

            P(sb, 0, "SECTION"); P(sb, 2, "CLASSES"); P(sb, 0, "ENDSEC");
            sb.Append(tables);

            P(sb, 0, "SECTION"); P(sb, 2, "BLOCKS");
            WriteEmptyBlock(sb, hMsBlk, hMsRec, hMsEnd, "*Model_Space");
            WriteEmptyBlock(sb, hPsBlk, hPsRec, hPsEnd, "*Paper_Space");
            P(sb, 0, "ENDSEC");

            sb.Append(entities);

            P(sb, 0, "SECTION"); P(sb, 2, "OBJECTS");
            P(sb, 0, "DICTIONARY"); P(sb, 5, hRootDict); P(sb, 330, "0");
            P(sb, 100, "AcDbDictionary"); P(sb, 281, 1);
            P(sb, 3, "ACAD_GROUP"); P(sb, 350, hGroupDict);
            P(sb, 3, "ACAD_PLOTSTYLENAME"); P(sb, 350, hPlotDict);
            P(sb, 0, "DICTIONARY"); P(sb, 5, hGroupDict); P(sb, 330, hRootDict);
            P(sb, 100, "AcDbDictionary"); P(sb, 281, 1);
            P(sb, 0, "ACDBDICTIONARYWDFLT"); P(sb, 5, hPlotDict); P(sb, 330, hRootDict);
            P(sb, 100, "AcDbDictionary"); P(sb, 281, 1);
            P(sb, 3, "Normal"); P(sb, 350, hPlotNormal);
            P(sb, 100, "AcDbDictionaryWithDefault"); P(sb, 340, hPlotNormal);
            P(sb, 0, "ACDBPLACEHOLDER"); P(sb, 5, hPlotNormal); P(sb, 330, hPlotDict);
            P(sb, 0, "ENDSEC");

            P(sb, 0, "EOF");
            return sb.ToString();
        }

        /// <summary>按板厚分目录导出 DXF 切割包与 UTF-8 BOM 汇总 CSV。</summary>
        public static List<string> ExportPerThicknessDxfPackage(PlateNestingResult result, string outputDir)
        {
            var written = new List<string>();
            if (result == null) return written;
            if (string.IsNullOrWhiteSpace(outputDir))
                throw new ArgumentException("导出目录不能为空。", nameof(outputDir));
            Directory.CreateDirectory(outputDir);

            var csv = new StringBuilder();
            csv.AppendLine("SheetIndex,ThicknessMm,Material,StockLengthMm,StockWidthMm,PartCount,UtilizationPercent,DxfRelativePath");
            Encoding dxfEnc = ResolveDxfEncoding();

            foreach (var sheet in result.Sheets)
            {
                string folderName = $"PL{sheet.ThicknessMm.ToString("0.#", CultureInfo.InvariantCulture)}";
                string subDir = Path.Combine(outputDir, folderName);
                Directory.CreateDirectory(subDir);
                string safeMat = SanitizeFileToken(sheet.Material, "Q355B");
                string fileName = $"{folderName}_{safeMat}_S{sheet.SheetIndex:D2}.dxf";
                string fullPath = Path.Combine(subDir, fileName);
                File.WriteAllText(fullPath, BuildSheetDxfContent(sheet), dxfEnc);
                written.Add(fullPath);

                csv.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0},{1:0.#},{2},{3:0},{4:0},{5},{6:0.0},{7}",
                    sheet.SheetIndex, sheet.ThicknessMm, EscapeCsv(sheet.Material),
                    sheet.StockLengthMm, sheet.StockWidthMm,
                    sheet.Placements.Count, sheet.UtilizationPercent, EscapeCsv($"{folderName}/{fileName}")));
            }

            string summaryPath = Path.Combine(outputDir, "PlateNestingSummary.csv");
            File.WriteAllText(summaryPath, csv.ToString(), new UTF8Encoding(true));
            written.Add(summaryPath);
            return written;
        }

        private static string SanitizeFileToken(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw.Trim())
            {
                bool bad = ch == '/' || ch == '\\' || ch == ':' || ch == '*' || ch == '?' ||
                           ch == '"' || ch == '<' || ch == '>' || ch == '|' || Array.IndexOf(invalid, ch) >= 0;
                sb.Append(bad ? '_' : ch);
            }
            return sb.Length > 0 ? sb.ToString() : fallback;
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private static Encoding ResolveDxfEncoding()
        {
            try
            {
                Type providerType = Type.GetType("System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages", false);
                object instance = providerType?.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null);
                if (instance is EncodingProvider provider) Encoding.RegisterProvider(provider);
                return Encoding.GetEncoding(936);
            }
            catch
            {
                return new UTF8Encoding(false);
            }
        }

        private static void P(StringBuilder sb, int code, string value)
        {
            sb.Append(code).Append('\n').Append(value).Append('\n');
        }

        private static void P(StringBuilder sb, int code, int value)
        {
            sb.Append(code).Append('\n').Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        private static void WriteTableHead(StringBuilder sb, string name, string handle, int count)
        {
            P(sb, 0, "TABLE"); P(sb, 2, name); P(sb, 5, handle); P(sb, 330, "0");
            P(sb, 100, "AcDbSymbolTable"); P(sb, 70, count);
        }

        private static void WriteLtype(StringBuilder sb, string handle, string owner, string name, string desc)
        {
            P(sb, 0, "LTYPE"); P(sb, 5, handle); P(sb, 330, owner);
            P(sb, 100, "AcDbSymbolTableRecord"); P(sb, 100, "AcDbLinetypeTableRecord");
            P(sb, 2, name); P(sb, 70, 0); P(sb, 3, desc); P(sb, 72, 65); P(sb, 73, 0); P(sb, 40, "0");
        }

        private static void WriteEmptyBlock(StringBuilder sb, string blkHandle, string ownerHandle, string endHandle, string name)
        {
            P(sb, 0, "BLOCK"); P(sb, 5, blkHandle); P(sb, 330, ownerHandle);
            P(sb, 100, "AcDbEntity"); P(sb, 8, "0"); P(sb, 100, "AcDbBlockBegin");
            P(sb, 2, name); P(sb, 70, 0); P(sb, 10, "0"); P(sb, 20, "0"); P(sb, 30, "0");
            P(sb, 3, name); P(sb, 1, "");
            P(sb, 0, "ENDBLK"); P(sb, 5, endHandle); P(sb, 330, ownerHandle);
            P(sb, 100, "AcDbEntity"); P(sb, 8, "0"); P(sb, 100, "AcDbBlockEnd");
        }

        private static void AppendLwPolyline(StringBuilder sb, string handle, string owner, string layer, IReadOnlyList<Tuple<double, double>> pts, bool closed)
        {
            if (pts == null || pts.Count < 2) return;
            P(sb, 0, "LWPOLYLINE"); P(sb, 5, handle); P(sb, 330, owner);
            P(sb, 100, "AcDbEntity"); P(sb, 8, layer);
            P(sb, 100, "AcDbPolyline");
            P(sb, 90, pts.Count);
            P(sb, 70, closed ? 1 : 0);
            for (int i = 0; i < pts.Count; i++)
            {
                P(sb, 10, F(pts[i].Item1));
                P(sb, 20, F(pts[i].Item2));
            }
        }

        private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
