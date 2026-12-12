using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 标准 AutoCAD 2000 (AC1015) DXF 导出器
    /// 纯 C# 实现，不依赖任何 AutoCAD/WPF 程序集，输出可直接由 AutoCAD / ZWCAD / LibreCAD 打开
    /// </summary>
    public static class ConnectionDxfExporter
    {
        // 固定系统对象句柄（AC1015 必需的最小合法对象图）
        private const string HandleVportTable = "2";
        private const string HandleLtypeTable = "5";
        private const string HandleLayerTable = "3";
        private const string HandleStyleTable = "4";
        private const string HandleViewTable = "6";
        private const string HandleUcsTable = "7";
        private const string HandleAppIdTable = "9";
        private const string HandleDimStyleTable = "A";
        private const string HandleBlockRecordTable = "1";

        private const string HandleRootDict = "C";
        private const string HandleGroupDict = "D";
        private const string HandlePlotStyleDict = "E";
        private const string HandlePlotStyleNormal = "F";

        private const string HandleModelSpaceRecord = "1F";
        private const string HandleModelSpaceBlock = "20";
        private const string HandleModelSpaceEndBlk = "21";
        private const string HandlePaperSpaceRecord = "1B";
        private const string HandlePaperSpaceBlock = "1C";
        private const string HandlePaperSpaceEndBlk = "1D";

        private sealed class LayerDefinition
        {
            public string Name { get; }
            public int ColorIndex { get; }
            public string LineType { get; }
            public int LineWeight { get; }

            public LayerDefinition(string name, int colorIndex, string lineType, int lineWeight)
            {
                Name = name;
                ColorIndex = colorIndex;
                LineType = lineType;
                LineWeight = lineWeight;
            }
        }

        private static readonly LayerDefinition[] StandardLayers =
        {
            new LayerDefinition("0", 7, "CONTINUOUS", -3),
            new LayerDefinition(DwgLayers.Outline, 7, "CONTINUOUS", 50),
            new LayerDefinition(DwgLayers.Plate, 4, "CONTINUOUS", 35),
            new LayerDefinition(DwgLayers.Bolt, 2, "CONTINUOUS", 25),
            new LayerDefinition(DwgLayers.Center, 1, "CENTER", 18),
            new LayerDefinition(DwgLayers.Axis, 1, "CENTER", 18),
            new LayerDefinition(DwgLayers.Hidden, 8, "DASHED", 18),
            new LayerDefinition(DwgLayers.Dim, 3, "CONTINUOUS", 18),
            new LayerDefinition(DwgLayers.Text, 7, "CONTINUOUS", 25),
            new LayerDefinition(DwgLayers.Weld, 6, "CONTINUOUS", 25),
            new LayerDefinition(DwgLayers.Frame, 7, "CONTINUOUS", 50)
        };

        private sealed class HandleGenerator
        {
            private long _next;

            public HandleGenerator(long startHex)
            {
                _next = startHex;
            }

            public string Next()
            {
                string h = _next.ToString("X", CultureInfo.InvariantCulture);
                _next++;
                return h;
            }

            public string PeekSeed() => (_next + 16).ToString("X", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 将二维详图对象导出为标准 AC1015 (AutoCAD 2000) DXF 字符串
        /// </summary>
        public static string ExportToDxfString(ConnectionDrawingSheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));

            double width = sheet.WidthMm > 0 ? sheet.WidthMm : 420.0;
            double height = sheet.HeightMm > 0 ? sheet.HeightMm : 297.0;

            var handles = new HandleGenerator(0x100);

            // 先生成 TABLES、BLOCKS、ENTITIES、OBJECTS，以便最后回填准确的 $HANDSEED
            var tablesSb = new StringBuilder(8192);
            WriteTablesSection(tablesSb, handles, width, height);

            var blocksSb = new StringBuilder(1024);
            WriteBlocksSection(blocksSb);

            var entitiesSb = new StringBuilder(65536);
            WriteEntitiesSection(entitiesSb, handles, sheet);

            var objectsSb = new StringBuilder(2048);
            WriteObjectsSection(objectsSb);

            var full = new StringBuilder(tablesSb.Length + blocksSb.Length + entitiesSb.Length + objectsSb.Length + 4096);
            WriteHeaderSection(full, width, height, handles.PeekSeed());
            WriteClassesSection(full);
            full.Append(tablesSb);
            full.Append(blocksSb);
            full.Append(entitiesSb);
            full.Append(objectsSb);
            Pair(full, 0, "EOF");

            return full.ToString();
        }

        private static Encoding _dxfWriteEncoding;

        /// <summary>
        /// DXF 文本写出编码：必须与 HEADER 中的 $DWGCODEPAGE (ANSI_936 / GBK) 一致，
        /// 否则 AutoCAD 会按 GBK 解读 UTF-8 字节，导致中文“乱码”。
        /// - net48（AutoCAD 2019/2021）：.NET Framework 原生支持 936 代码页。
        /// - net8（AutoCAD 2026）：在 Windows 上通过注册 CodePagesEncodingProvider
        ///   （System.Text.Encoding.CodePages，随 .NET 运行时提供）启用 936。
        /// 若均不可用则退回 UTF-8，保证仍能写出文件。
        /// </summary>
        public static Encoding GetDxfWriteEncoding()
        {
            if (_dxfWriteEncoding != null) return _dxfWriteEncoding;

            try
            {
                Type providerType = Type.GetType(
                    "System.Text.CodePagesEncodingProvider, System.Text.Encoding.CodePages", throwOnError: false);
                if (providerType == null)
                {
                    // 某些托管环境不会在默认上下文直接解析到该程序集，显式按名称加载一次
                    providerType = Assembly.Load("System.Text.Encoding.CodePages")?
                        .GetType("System.Text.CodePagesEncodingProvider");
                }
                object instance = providerType?
                    .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?
                    .GetValue(null);
                if (instance is EncodingProvider provider)
                {
                    Encoding.RegisterProvider(provider);
                }
            }
            catch
            {
                // 忽略：部分宿主不允许注册提供程序，退回原生 936 / UTF-8。
            }

            try
            {
                _dxfWriteEncoding = Encoding.GetEncoding(936);
            }
            catch
            {
                _dxfWriteEncoding = new UTF8Encoding(false);
            }
            return _dxfWriteEncoding;
        }

        /// <summary>
        /// 将已生成的 DXF 字符串按 GBK(936) 写入文件（与 $DWGCODEPAGE 一致，消除中文乱码）。
        /// </summary>
        public static void WriteDxfFile(string dxfContent, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("DXF 输出路径不能为空。", nameof(filePath));

            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(filePath, dxfContent ?? string.Empty, GetDxfWriteEncoding());
        }

        /// <summary>
        /// 将二维详图导出为标准 AC1015 DXF 文件（GBK / ANSI_936 编码，中文不乱码）
        /// </summary>
        public static void ExportToDxfFile(ConnectionDrawingSheet sheet, string filePath)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("DXF 输出路径不能为空。", nameof(filePath));

            string dxfContent = ExportToDxfString(sheet);
            WriteDxfFile(dxfContent, filePath);
        }

        // =========================================================================
        // HEADER / CLASSES / TABLES / BLOCKS / OBJECTS
        // =========================================================================

        private static void WriteHeaderSection(StringBuilder sb, double width, double height, string handSeed)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "HEADER");

            Pair(sb, 9, "$ACADVER");
            Pair(sb, 1, "AC1015");

            Pair(sb, 9, "$DWGCODEPAGE");
            Pair(sb, 3, "ANSI_936");

            Pair(sb, 9, "$INSBASE");
            Pair(sb, 10, Fmt(0.0));
            Pair(sb, 20, Fmt(0.0));
            Pair(sb, 30, Fmt(0.0));

            Pair(sb, 9, "$EXTMIN");
            Pair(sb, 10, Fmt(0.0));
            Pair(sb, 20, Fmt(0.0));
            Pair(sb, 30, Fmt(0.0));

            Pair(sb, 9, "$EXTMAX");
            Pair(sb, 10, Fmt(width));
            Pair(sb, 20, Fmt(height));
            Pair(sb, 30, Fmt(0.0));

            Pair(sb, 9, "$LIMMIN");
            Pair(sb, 10, Fmt(0.0));
            Pair(sb, 20, Fmt(0.0));

            Pair(sb, 9, "$LIMMAX");
            Pair(sb, 10, Fmt(width));
            Pair(sb, 20, Fmt(height));

            Pair(sb, 9, "$LTSCALE");
            Pair(sb, 40, Fmt(1.0));

            Pair(sb, 9, "$MEASUREMENT");
            Pair(sb, 70, 1);

            Pair(sb, 9, "$INSUNITS");
            Pair(sb, 70, 4); // 4 = 毫米

            Pair(sb, 9, "$TEXTSTYLE");
            Pair(sb, 7, "SS_CN");

            Pair(sb, 9, "$CLAYER");
            Pair(sb, 8, "0");

            Pair(sb, 9, "$HANDSEED");
            Pair(sb, 5, handSeed);

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteClassesSection(StringBuilder sb)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "CLASSES");
            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteTablesSection(StringBuilder sb, HandleGenerator handles, double width, double height)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "TABLES");

            // 1. VPORT 表
            WriteTableHeader(sb, "VPORT", HandleVportTable, 1);
            Pair(sb, 0, "VPORT");
            Pair(sb, 5, handles.Next());
            Pair(sb, 330, HandleVportTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbViewportTableRecord");
            Pair(sb, 2, "*ACTIVE");
            Pair(sb, 70, 0);
            Pair(sb, 10, Fmt(0.0));
            Pair(sb, 20, Fmt(0.0));
            Pair(sb, 11, Fmt(1.0));
            Pair(sb, 21, Fmt(1.0));
            Pair(sb, 12, Fmt(width * 0.5));
            Pair(sb, 22, Fmt(height * 0.5));
            Pair(sb, 13, Fmt(0.0));
            Pair(sb, 23, Fmt(0.0));
            Pair(sb, 14, Fmt(10.0));
            Pair(sb, 24, Fmt(10.0));
            Pair(sb, 15, Fmt(10.0));
            Pair(sb, 25, Fmt(10.0));
            Pair(sb, 16, Fmt(0.0));
            Pair(sb, 26, Fmt(0.0));
            Pair(sb, 36, Fmt(1.0));
            Pair(sb, 17, Fmt(0.0));
            Pair(sb, 27, Fmt(0.0));
            Pair(sb, 37, Fmt(0.0));
            Pair(sb, 40, Fmt(height * 1.08));
            Pair(sb, 41, Fmt(width / Math.Max(1.0, height)));
            Pair(sb, 42, Fmt(50.0));
            Pair(sb, 43, Fmt(0.0));
            Pair(sb, 44, Fmt(0.0));
            Pair(sb, 50, Fmt(0.0));
            Pair(sb, 51, Fmt(0.0));
            Pair(sb, 71, 0);
            Pair(sb, 72, 1000);
            Pair(sb, 73, 1);
            Pair(sb, 74, 3);
            Pair(sb, 75, 0);
            Pair(sb, 76, 0);
            Pair(sb, 77, 0);
            Pair(sb, 78, 0);
            Pair(sb, 0, "ENDTAB");

            // 2. LTYPE 线型表（BYBLOCK / BYLAYER / CONTINUOUS / CENTER / DASHED）
            WriteTableHeader(sb, "LTYPE", HandleLtypeTable, 5);
            WriteLtypeRecord(sb, handles.Next(), "BYBLOCK", "", Array.Empty<double>());
            WriteLtypeRecord(sb, handles.Next(), "BYLAYER", "", Array.Empty<double>());
            WriteLtypeRecord(sb, handles.Next(), "CONTINUOUS", "Solid line", Array.Empty<double>());
            WriteLtypeRecord(sb, handles.Next(), "CENTER", "Center ____ _ ____ _ ____", new[] { 10.0, -2.0, 2.0, -2.0 });
            WriteLtypeRecord(sb, handles.Next(), "DASHED", "Dashed __ __ __ __ __", new[] { 4.0, -2.0 });
            Pair(sb, 0, "ENDTAB");

            // 3. LAYER 图层表（标准钢结构深化图层体系）
            WriteTableHeader(sb, "LAYER", HandleLayerTable, StandardLayers.Length);
            foreach (var layer in StandardLayers)
            {
                Pair(sb, 0, "LAYER");
                Pair(sb, 5, handles.Next());
                Pair(sb, 330, HandleLayerTable);
                Pair(sb, 100, "AcDbSymbolTableRecord");
                Pair(sb, 100, "AcDbLayerTableRecord");
                Pair(sb, 2, layer.Name);
                Pair(sb, 70, 0);
                Pair(sb, 62, layer.ColorIndex);
                Pair(sb, 6, layer.LineType);
                Pair(sb, 290, 1);
                Pair(sb, 370, layer.LineWeight);
                Pair(sb, 390, HandlePlotStyleNormal);
            }
            Pair(sb, 0, "ENDTAB");

            // 4. STYLE 文字样式表（支持简体中文大字体 gbcbig.shx）
            WriteTableHeader(sb, "STYLE", HandleStyleTable, 2);
            WriteStyleRecord(sb, handles.Next(), "STANDARD", "txt.shx", "gbcbig.shx", 1.0);
            WriteStyleRecord(sb, handles.Next(), "SS_CN", "simplex.shx", "gbcbig.shx", 0.75);
            Pair(sb, 0, "ENDTAB");

            // 5. VIEW 表
            WriteTableHeader(sb, "VIEW", HandleViewTable, 0);
            Pair(sb, 0, "ENDTAB");

            // 6. UCS 表
            WriteTableHeader(sb, "UCS", HandleUcsTable, 0);
            Pair(sb, 0, "ENDTAB");

            // 7. APPID 表
            WriteTableHeader(sb, "APPID", HandleAppIdTable, 1);
            Pair(sb, 0, "APPID");
            Pair(sb, 5, handles.Next());
            Pair(sb, 330, HandleAppIdTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbRegAppTableRecord");
            Pair(sb, 2, "ACAD");
            Pair(sb, 70, 0);
            Pair(sb, 0, "ENDTAB");

            // 8. DIMSTYLE 表
            WriteTableHeader(sb, "DIMSTYLE", HandleDimStyleTable, 1);
            Pair(sb, 100, "AcDbDimStyleTable");
            Pair(sb, 71, 1);
            Pair(sb, 0, "DIMSTYLE");
            Pair(sb, 105, handles.Next());
            Pair(sb, 330, HandleDimStyleTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbDimStyleTableRecord");
            Pair(sb, 2, "STANDARD");
            Pair(sb, 70, 0);
            Pair(sb, 40, Fmt(1.0));
            Pair(sb, 41, Fmt(2.0));
            Pair(sb, 42, Fmt(1.0));
            Pair(sb, 43, Fmt(5.0));
            Pair(sb, 44, Fmt(1.5));
            Pair(sb, 140, Fmt(2.2));
            Pair(sb, 147, Fmt(0.8));
            Pair(sb, 0, "ENDTAB");

            // 9. BLOCK_RECORD 表
            WriteTableHeader(sb, "BLOCK_RECORD", HandleBlockRecordTable, 2);
            WriteBlockRecord(sb, HandleModelSpaceRecord, "*Model_Space");
            WriteBlockRecord(sb, HandlePaperSpaceRecord, "*Paper_Space");
            Pair(sb, 0, "ENDTAB");

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteTableHeader(StringBuilder sb, string name, string handle, int count)
        {
            Pair(sb, 0, "TABLE");
            Pair(sb, 2, name);
            Pair(sb, 5, handle);
            Pair(sb, 330, "0");
            Pair(sb, 100, "AcDbSymbolTable");
            Pair(sb, 70, count);
        }

        private static void WriteLtypeRecord(StringBuilder sb, string handle, string name, string description, double[] pattern)
        {
            double totalLen = 0.0;
            for (int i = 0; i < pattern.Length; i++) totalLen += Math.Abs(pattern[i]);

            Pair(sb, 0, "LTYPE");
            Pair(sb, 5, handle);
            Pair(sb, 330, HandleLtypeTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbLinetypeTableRecord");
            Pair(sb, 2, name);
            Pair(sb, 70, 0);
            Pair(sb, 3, description);
            Pair(sb, 72, 65);
            Pair(sb, 73, pattern.Length);
            Pair(sb, 40, Fmt(totalLen));
            for (int i = 0; i < pattern.Length; i++)
            {
                Pair(sb, 49, Fmt(pattern[i]));
                Pair(sb, 74, 0);
            }
        }

        private static void WriteStyleRecord(StringBuilder sb, string handle, string name, string fontFile, string bigFontFile, double widthFactor)
        {
            Pair(sb, 0, "STYLE");
            Pair(sb, 5, handle);
            Pair(sb, 330, HandleStyleTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbTextStyleTableRecord");
            Pair(sb, 2, name);
            Pair(sb, 70, 0);
            Pair(sb, 40, Fmt(0.0));
            Pair(sb, 41, Fmt(widthFactor));
            Pair(sb, 50, Fmt(0.0));
            Pair(sb, 71, 0);
            Pair(sb, 42, Fmt(2.5));
            Pair(sb, 3, fontFile);
            Pair(sb, 4, bigFontFile);
        }

        private static void WriteBlockRecord(StringBuilder sb, string handle, string name)
        {
            Pair(sb, 0, "BLOCK_RECORD");
            Pair(sb, 5, handle);
            Pair(sb, 330, HandleBlockRecordTable);
            Pair(sb, 100, "AcDbSymbolTableRecord");
            Pair(sb, 100, "AcDbBlockTableRecord");
            Pair(sb, 2, name);
        }

        private static void WriteBlocksSection(StringBuilder sb)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "BLOCKS");

            WriteEmptySpaceBlock(sb, HandleModelSpaceBlock, HandleModelSpaceRecord, HandleModelSpaceEndBlk, "*Model_Space");
            WriteEmptySpaceBlock(sb, HandlePaperSpaceBlock, HandlePaperSpaceRecord, HandlePaperSpaceEndBlk, "*Paper_Space");

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteEmptySpaceBlock(StringBuilder sb, string blockHandle, string ownerHandle, string endHandle, string name)
        {
            Pair(sb, 0, "BLOCK");
            Pair(sb, 5, blockHandle);
            Pair(sb, 330, ownerHandle);
            Pair(sb, 100, "AcDbEntity");
            Pair(sb, 8, "0");
            Pair(sb, 100, "AcDbBlockBegin");
            Pair(sb, 2, name);
            Pair(sb, 70, 0);
            Pair(sb, 10, Fmt(0.0));
            Pair(sb, 20, Fmt(0.0));
            Pair(sb, 30, Fmt(0.0));
            Pair(sb, 3, name);
            Pair(sb, 1, "");

            Pair(sb, 0, "ENDBLK");
            Pair(sb, 5, endHandle);
            Pair(sb, 330, ownerHandle);
            Pair(sb, 100, "AcDbEntity");
            Pair(sb, 8, "0");
            Pair(sb, 100, "AcDbBlockEnd");
        }

        private static void WriteObjectsSection(StringBuilder sb)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "OBJECTS");

            // 根字典
            Pair(sb, 0, "DICTIONARY");
            Pair(sb, 5, HandleRootDict);
            Pair(sb, 330, "0");
            Pair(sb, 100, "AcDbDictionary");
            Pair(sb, 281, 1);
            Pair(sb, 3, "ACAD_GROUP");
            Pair(sb, 350, HandleGroupDict);
            Pair(sb, 3, "ACAD_PLOTSTYLENAME");
            Pair(sb, 350, HandlePlotStyleDict);

            // ACAD_GROUP 空字典
            Pair(sb, 0, "DICTIONARY");
            Pair(sb, 5, HandleGroupDict);
            Pair(sb, 330, HandleRootDict);
            Pair(sb, 100, "AcDbDictionary");
            Pair(sb, 281, 1);

            // 打印样式默认字典
            Pair(sb, 0, "ACDBDICTIONARYWDFLT");
            Pair(sb, 5, HandlePlotStyleDict);
            Pair(sb, 330, HandleRootDict);
            Pair(sb, 100, "AcDbDictionary");
            Pair(sb, 281, 1);
            Pair(sb, 3, "Normal");
            Pair(sb, 350, HandlePlotStyleNormal);
            Pair(sb, 100, "AcDbDictionaryWithDefault");
            Pair(sb, 340, HandlePlotStyleNormal);

            // Normal 打印样式占位对象
            Pair(sb, 0, "ACDBPLACEHOLDER");
            Pair(sb, 5, HandlePlotStyleNormal);
            Pair(sb, 330, HandlePlotStyleDict);

            Pair(sb, 0, "ENDSEC");
        }

        // =========================================================================
        // ENTITIES 段写出（LINE / CIRCLE / LWPOLYLINE / TEXT / 尺寸标注 / 国标焊缝符号）
        // =========================================================================

        private static void WriteEntitiesSection(StringBuilder sb, HandleGenerator handles, ConnectionDrawingSheet sheet)
        {
            Pair(sb, 0, "SECTION");
            Pair(sb, 2, "ENTITIES");

            if (sheet.Lines != null)
            {
                foreach (var line in sheet.Lines)
                {
                    if (line == null) continue;
                    WriteLine(sb, handles, line.X1, line.Y1, line.X2, line.Y2, line.Layer, line.LineType, line.ColorIndex);
                }
            }

            if (sheet.Circles != null)
            {
                foreach (var circle in sheet.Circles)
                {
                    if (circle == null || circle.Radius <= 1e-6) continue;
                    WriteCircle(sb, handles, circle.CenterX, circle.CenterY, circle.Radius, circle.Layer, circle.LineType, circle.ColorIndex);
                }
            }

            if (sheet.Polylines != null)
            {
                foreach (var poly in sheet.Polylines)
                {
                    if (poly == null || poly.Points == null || poly.Points.Count < 2) continue;
                    WriteLwPolyline(sb, handles, poly.Points, poly.IsClosed, poly.Layer, poly.ConstantWidth, poly.LineType, poly.ColorIndex);
                }
            }

            if (sheet.Texts != null)
            {
                foreach (var txt in sheet.Texts)
                {
                    if (txt == null || string.IsNullOrEmpty(txt.Text)) continue;
                    WriteText(sb, handles, txt.X, txt.Y, txt.Text, txt.Height, txt.RotationDeg, txt.Layer, txt.HorizontalAlignment, txt.VerticalAlignment, txt.ColorIndex);
                }
            }

            if (sheet.Dimensions != null)
            {
                foreach (var dim in sheet.Dimensions)
                {
                    if (dim == null) continue;
                    WriteLinearDimensionEntities(sb, handles, dim);
                }
            }

            if (sheet.WeldSymbols != null)
            {
                foreach (var weld in sheet.WeldSymbols)
                {
                    if (weld == null) continue;
                    WriteWeldSymbolEntities(sb, handles, weld);
                }
            }

            Pair(sb, 0, "ENDSEC");
        }

        private static void WriteEntityCommon(StringBuilder sb, HandleGenerator handles, string entityType, string layer, string lineType, int colorIndex)
        {
            string safeLayer = string.IsNullOrWhiteSpace(layer) ? "0" : layer;
            Pair(sb, 0, entityType);
            Pair(sb, 5, handles.Next());
            Pair(sb, 330, HandleModelSpaceRecord);
            Pair(sb, 100, "AcDbEntity");
            Pair(sb, 8, safeLayer);
            if (!string.IsNullOrWhiteSpace(lineType) && !string.Equals(lineType, "BYLAYER", StringComparison.OrdinalIgnoreCase))
            {
                Pair(sb, 6, lineType);
            }
            if (colorIndex > 0 && colorIndex < 256)
            {
                Pair(sb, 62, colorIndex);
            }
        }

        private static void WriteLine(StringBuilder sb, HandleGenerator handles, double x1, double y1, double x2, double y2, string layer, string lineType = "BYLAYER", int colorIndex = 256)
        {
            WriteEntityCommon(sb, handles, "LINE", layer, lineType, colorIndex);
            Pair(sb, 100, "AcDbLine");
            Pair(sb, 10, Fmt(x1));
            Pair(sb, 20, Fmt(y1));
            Pair(sb, 30, Fmt(0.0));
            Pair(sb, 11, Fmt(x2));
            Pair(sb, 21, Fmt(y2));
            Pair(sb, 31, Fmt(0.0));
        }

        private static void WriteCircle(StringBuilder sb, HandleGenerator handles, double cx, double cy, double radius, string layer, string lineType = "BYLAYER", int colorIndex = 256)
        {
            WriteEntityCommon(sb, handles, "CIRCLE", layer, lineType, colorIndex);
            Pair(sb, 100, "AcDbCircle");
            Pair(sb, 10, Fmt(cx));
            Pair(sb, 20, Fmt(cy));
            Pair(sb, 30, Fmt(0.0));
            Pair(sb, 40, Fmt(radius));
        }

        private static void WriteLwPolyline(StringBuilder sb, HandleGenerator handles, IList<Point2D> points, bool isClosed, string layer, double constantWidth = 0.0, string lineType = "BYLAYER", int colorIndex = 256)
        {
            WriteEntityCommon(sb, handles, "LWPOLYLINE", layer, lineType, colorIndex);
            Pair(sb, 100, "AcDbPolyline");
            Pair(sb, 90, points.Count);
            Pair(sb, 70, isClosed ? 1 : 0);
            if (constantWidth > 1e-6)
            {
                Pair(sb, 43, Fmt(constantWidth));
            }
            for (int i = 0; i < points.Count; i++)
            {
                Pair(sb, 10, Fmt(points[i].X));
                Pair(sb, 20, Fmt(points[i].Y));
            }
        }

        private static void WriteText(
            StringBuilder sb,
            HandleGenerator handles,
            double x,
            double y,
            string text,
            double height,
            double rotationDeg,
            string layer,
            int horizAlign = 0,
            int vertAlign = 0,
            int colorIndex = 256)
        {
            string cleanText = SanitizeDxfText(text);
            double h = height > 0.2 ? height : 2.2;

            WriteEntityCommon(sb, handles, "TEXT", layer, "BYLAYER", colorIndex);
            Pair(sb, 100, "AcDbText");
            Pair(sb, 10, Fmt(x));
            Pair(sb, 20, Fmt(y));
            Pair(sb, 30, Fmt(0.0));
            Pair(sb, 40, Fmt(h));
            Pair(sb, 1, cleanText);
            if (Math.Abs(rotationDeg) > 1e-6)
            {
                Pair(sb, 50, Fmt(rotationDeg));
            }
            Pair(sb, 41, Fmt(0.75));
            Pair(sb, 7, "SS_CN");

            if (horizAlign != 0 || vertAlign != 0)
            {
                Pair(sb, 72, horizAlign);
                Pair(sb, 11, Fmt(x));
                Pair(sb, 21, Fmt(y));
                Pair(sb, 31, Fmt(0.0));
                Pair(sb, 100, "AcDbText");
                Pair(sb, 73, vertAlign);
            }
            else
            {
                Pair(sb, 100, "AcDbText");
            }
        }

        /// <summary>
        /// 写出符合 GB/T 50105-2010 的建筑/钢结构线性尺寸标注（尺寸界线 + 尺寸线 + 45°斜短起止符 + 标注文字）
        /// </summary>
        private static void WriteLinearDimensionEntities(StringBuilder sb, HandleGenerator handles, DwgDimLinear2D dim)
        {
            string layer = string.IsNullOrWhiteSpace(dim.Layer) ? DwgLayers.Dim : dim.Layer;
            const double extGap = 0.8;
            const double extOvershoot = 1.5;
            const double tickHalf = 0.85;
            double textH = dim.TextHeight > 0.5 ? dim.TextHeight : 2.1;
            string label = string.IsNullOrWhiteSpace(dim.TextOverride)
                ? Math.Round(dim.MeasuredModelValueMm, 0).ToString("0", CultureInfo.InvariantCulture)
                : dim.TextOverride;

            if (!dim.IsVertical)
            {
                // 水平标注
                double dy = dim.DimLineY;
                double sign1 = dy >= dim.Y1 ? 1.0 : -1.0;
                double sign2 = dy >= dim.Y2 ? 1.0 : -1.0;

                // 两条尺寸界线
                WriteLine(sb, handles, dim.X1, dim.Y1 + sign1 * extGap, dim.X1, dy + sign1 * extOvershoot, layer);
                WriteLine(sb, handles, dim.X2, dim.Y2 + sign2 * extGap, dim.X2, dy + sign2 * extOvershoot, layer);

                // 尺寸线（两端略微超出 1.2mm）
                double minX = Math.Min(dim.X1, dim.X2);
                double maxX = Math.Max(dim.X1, dim.X2);
                WriteLine(sb, handles, minX - 1.2, dy, maxX + 1.2, dy, layer);

                // 两端 45° 国标加粗起止斜短线
                WriteLwPolyline(sb, handles, new[] { new Point2D(minX - tickHalf, dy - tickHalf), new Point2D(minX + tickHalf, dy + tickHalf) }, false, layer, 0.30);
                WriteLwPolyline(sb, handles, new[] { new Point2D(maxX - tickHalf, dy - tickHalf), new Point2D(maxX + tickHalf, dy + tickHalf) }, false, layer, 0.30);

                // 标注文字（尺寸线上方居中）
                WriteText(sb, handles, 0.5 * (minX + maxX), dy + 0.9, label, textH, 0.0, layer, 1, 1);
            }
            else
            {
                // 竖直标注
                double dx = dim.DimLineX;
                double sign1 = dx >= dim.X1 ? 1.0 : -1.0;
                double sign2 = dx >= dim.X2 ? 1.0 : -1.0;

                // 两条尺寸界线
                WriteLine(sb, handles, dim.X1 + sign1 * extGap, dim.Y1, dx + sign1 * extOvershoot, dim.Y1, layer);
                WriteLine(sb, handles, dim.X2 + sign2 * extGap, dim.Y2, dx + sign2 * extOvershoot, dim.Y2, layer);

                // 尺寸线
                double minY = Math.Min(dim.Y1, dim.Y2);
                double maxY = Math.Max(dim.Y1, dim.Y2);
                WriteLine(sb, handles, dx, minY - 1.2, dx, maxY + 1.2, layer);

                // 两端 45° 国标加粗起止斜短线
                WriteLwPolyline(sb, handles, new[] { new Point2D(dx - tickHalf, minY - tickHalf), new Point2D(dx + tickHalf, minY + tickHalf) }, false, layer, 0.30);
                WriteLwPolyline(sb, handles, new[] { new Point2D(dx - tickHalf, maxY - tickHalf), new Point2D(dx + tickHalf, maxY + tickHalf) }, false, layer, 0.30);

                // 标注文字（字头朝左，旋转 90° 置于尺寸线左侧居中）
                WriteText(sb, handles, dx - 0.9, 0.5 * (minY + maxY), label, textH, 90.0, layer, 1, 1);
            }
        }

        /// <summary>
        /// 写出符合 GB/T 324-2008 的国标焊缝符号（指引箭头 + 实线/虚线基准线 + 基本焊缝符号 + 焊脚尺寸 + 现场焊缝小旗 + 尾部说明）
        /// </summary>
        private static void WriteWeldSymbolEntities(StringBuilder sb, HandleGenerator handles, DwgWeldSymbol2D weld)
        {
            string layer = string.IsNullOrWhiteSpace(weld.Layer) ? DwgLayers.Weld : weld.Layer;
            double refLen = Math.Abs(weld.RefLineLength) < 6.0 ? 15.0 : Math.Abs(weld.RefLineLength);
            double dir = weld.RefLineLength >= 0.0 ? 1.0 : -1.0;

            double ax = weld.ArrowX;
            double ay = weld.ArrowY;
            double kx = weld.KneeX;
            double ky = weld.KneeY;
            double endX = kx + dir * refLen;

            // 1. 指引线与箭头
            WriteLine(sb, handles, ax, ay, kx, ky, layer);
            double vx = kx - ax;
            double vy = ky - ay;
            double vLen = Math.Sqrt(vx * vx + vy * vy);
            if (vLen > 1e-4)
            {
                double ux = vx / vLen;
                double uy = vy / vLen;
                double px = -uy;
                double py = ux;
                const double arrowL = 2.4;
                const double arrowW = 0.65;
                var arrowPts = new[]
                {
                    new Point2D(ax, ay),
                    new Point2D(ax + ux * arrowL + px * arrowW, ay + uy * arrowL + py * arrowW),
                    new Point2D(ax + ux * arrowL - px * arrowW, ay + uy * arrowL - py * arrowW)
                };
                WriteLwPolyline(sb, handles, arrowPts, true, layer, 0.20);
            }

            // 2. 基准线：上方实线 + 下方平行虚线（GB/T 324-2008 4.1.2）
            WriteLine(sb, handles, kx, ky, endX, ky, layer, "CONTINUOUS");
            WriteLine(sb, handles, kx, ky - 1.2, endX, ky - 1.2, layer, "DASHED");

            // 3. 焊缝基本符号绘制位置（位于基准线中段）
            double symX = kx + dir * (refLen * 0.45);
            const double symH = 2.6;
            const double symW = 2.6;
            string weldType = weld.WeldType ?? "Fillet";

            // 箭头侧（实线基准线上方）
            DrawBasicWeldGlyph(sb, handles, layer, weldType, symX, ky, symW, symH, +1.0);

            // 非箭头侧（双面焊时，绘于虚线基准线下方）
            if (weld.IsDoubleSided || string.Equals(weldType, "DoubleFillet", StringComparison.OrdinalIgnoreCase))
            {
                DrawBasicWeldGlyph(sb, handles, layer, weldType, symX, ky - 1.2, symW, symH, -1.0);
            }

            // 4. 焊脚/尺寸文字（紧邻基本符号左侧）
            double sizeTextX = symX - 1.0;
            if (!string.IsNullOrWhiteSpace(weld.ArrowSideSize))
            {
                WriteText(sb, handles, sizeTextX, ky + 0.5, weld.ArrowSideSize, 1.85, 0.0, layer, 2, 1);
            }
            if ((weld.IsDoubleSided || string.Equals(weldType, "DoubleFillet", StringComparison.OrdinalIgnoreCase))
                && !string.IsNullOrWhiteSpace(weld.OtherSideSize))
            {
                WriteText(sb, handles, sizeTextX, ky - 3.6, weld.OtherSideSize, 1.85, 0.0, layer, 2, 1);
            }

            // 5. 现场焊缝小旗（GB/T 324-2008 4.2.2：位于折点处的涂黑三角形小旗）
            if (weld.IsFieldWeld)
            {
                WriteLine(sb, handles, kx, ky, kx, ky + 4.2, layer);
                var flagPts = new[]
                {
                    new Point2D(kx, ky + 4.2),
                    new Point2D(kx + dir * 2.8, ky + 3.2),
                    new Point2D(kx, ky + 2.2)
                };
                WriteLwPolyline(sb, handles, flagPts, true, layer, 0.35);
                // 内部加强线形成实体黑旗视觉效果
                WriteLine(sb, handles, kx, ky + 3.2, kx + dir * 2.4, ky + 3.2, layer);
            }

            // 6. 周围焊缝圆圈（GB/T 324-2008 4.2.1）
            if (weld.IsAllAround)
            {
                WriteCircle(sb, handles, kx, ky, 1.35, layer);
            }

            // 7. 尾部 V 形分叉及补充说明（如焊缝质量等级、焊条型号）
            if (!string.IsNullOrWhiteSpace(weld.TailNote))
            {
                WriteLine(sb, handles, endX, ky, endX + dir * 2.0, ky + 1.8, layer);
                WriteLine(sb, handles, endX, ky, endX + dir * 2.0, ky - 1.8, layer);
                int align = dir >= 0.0 ? 0 : 2;
                WriteText(sb, handles, endX + dir * 2.5, ky, weld.TailNote, 1.85, 0.0, layer, align, 2);
            }
        }

        private static void DrawBasicWeldGlyph(
            StringBuilder sb,
            HandleGenerator handles,
            string layer,
            string weldType,
            double x,
            double baseY,
            double w,
            double h,
            double ySign)
        {
            if (string.Equals(weldType, "BevelGroove", StringComparison.OrdinalIgnoreCase)
                || string.Equals(weldType, "FullPenetration", StringComparison.OrdinalIgnoreCase))
            {
                // 单边 V 形坡口符号：左侧竖线 + 右斜 45° 线
                WriteLine(sb, handles, x, baseY, x, baseY + ySign * h, layer);
                WriteLine(sb, handles, x, baseY, x + w * 0.9, baseY + ySign * h, layer);
            }
            else if (string.Equals(weldType, "VGroove", StringComparison.OrdinalIgnoreCase))
            {
                // V 形坡口符号
                WriteLine(sb, handles, x + w * 0.5, baseY, x, baseY + ySign * h, layer);
                WriteLine(sb, handles, x + w * 0.5, baseY, x + w, baseY + ySign * h, layer);
            }
            else
            {
                // 角焊缝直角三角形符号（GB/T 324-2008 规定垂直边始终在左侧）
                WriteLwPolyline(sb, handles, new[]
                {
                    new Point2D(x, baseY),
                    new Point2D(x, baseY + ySign * h),
                    new Point2D(x + w, baseY)
                }, true, layer, 0.15);
            }
        }

        // =========================================================================
        // 底层 DXF 组码格式化工具（严格 InvariantCulture）
        // =========================================================================

        private static string Fmt(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "0";
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string SanitizeDxfText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
        }

        private static void Pair(StringBuilder sb, int code, string value)
        {
            sb.Append(code.ToString(CultureInfo.InvariantCulture).PadLeft(3));
            sb.Append("\r\n");
            sb.Append(value ?? string.Empty);
            sb.Append("\r\n");
        }

        private static void Pair(StringBuilder sb, int code, int value)
        {
            sb.Append(code.ToString(CultureInfo.InvariantCulture).PadLeft(3));
            sb.Append("\r\n");
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
            sb.Append("\r\n");
        }
    }
}
