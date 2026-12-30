using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>
    /// 纯 C# 原生 Microsoft Excel (.xlsx) 导出器（基于 OpenXML 标准与 System.IO.Compression，零外部第三方依赖）
    /// 生成包含【1_型钢材料汇总表】与【2_构件分项下料明细表】双工作表的带样式 .xlsx 工作簿
    /// </summary>
    public static class ExcelOpenXmlExporter
    {
        public static void ExportToXlsx(
            string filePath,
            List<MemberPartBillItem> detailedItems,
            List<SectionSummaryRow> summaryRows,
            List<AssemblySummaryRow> assemblyRows = null,
            List<CuttingStockSummaryRow> cuttingRows = null,
            bool includeDeepeningSheet = false,
            CostPricingOptions pricing = null)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            bool hasAssembly = assemblyRows != null && assemblyRows.Count > 0;
            bool hasCutting = cuttingRows != null && cuttingRows.Count > 0;
            using (FileStream fs = new FileStream(filePath, FileMode.CreateNew, FileAccess.ReadWrite))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                AddZipEntry(archive, "[Content_Types].xml", BuildContentTypesXml(hasAssembly, hasCutting, includeDeepeningSheet));
                AddZipEntry(archive, "_rels/.rels", BuildRootRelsXml());
                AddZipEntry(archive, "xl/workbook.xml", BuildWorkbookXml(hasAssembly, hasCutting, includeDeepeningSheet));
                AddZipEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml(hasAssembly, hasCutting, includeDeepeningSheet));
                AddZipEntry(archive, "xl/styles.xml", BuildStylesXml());
                AddZipEntry(archive, "xl/worksheets/sheet1.xml", BuildSummarySheetXml(summaryRows));
                AddZipEntry(archive, "xl/worksheets/sheet2.xml", BuildDetailedSheetXml(detailedItems));
                int nextSheet = 3;
                if (hasAssembly)
                {
                    AddZipEntry(archive, $"xl/worksheets/sheet{nextSheet}.xml", BuildAssemblySheetXml(assemblyRows));
                    nextSheet++;
                }
                if (hasCutting)
                {
                    AddZipEntry(archive, $"xl/worksheets/sheet{nextSheet}.xml", BuildCuttingSheetXml(cuttingRows));
                    nextSheet++;
                }
                if (includeDeepeningSheet)
                {
                    AddZipEntry(archive, $"xl/worksheets/sheet{nextSheet}.xml", BuildDeepeningSheetXml(detailedItems, pricing));
                }
            }
        }

        private static void AddZipEntry(ZipArchive archive, string entryPath, string xmlContent)
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
            using (Stream s = entry.Open())
            using (StreamWriter sw = new StreamWriter(s, new UTF8Encoding(false)))
            {
                sw.Write(xmlContent);
            }
        }

        private static string BuildContentTypesXml(bool hasAssembly, bool hasCutting, bool hasDeepening)
        {
            var extra = new StringBuilder();
            int nextSheet = 3;
            if (hasAssembly)
            {
                extra.Append($"\n  <Override PartName=\"/xl/worksheets/sheet{nextSheet}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                nextSheet++;
            }
            if (hasCutting)
            {
                extra.Append($"\n  <Override PartName=\"/xl/worksheets/sheet{nextSheet}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                nextSheet++;
            }
            if (hasDeepening)
            {
                extra.Append($"\n  <Override PartName=\"/xl/worksheets/sheet{nextSheet}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            }
            return $@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml"" ContentType=""application/xml""/>
  <Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/>
  <Override PartName=""/xl/styles.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml""/>
  <Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>
  <Override PartName=""/xl/worksheets/sheet2.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/>{extra}
</Types>";
        }

        private static string BuildRootRelsXml()
        {
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""xl/workbook.xml""/>
</Relationships>";
        }

        private static string BuildWorkbookXml(bool hasAssembly, bool hasCutting, bool hasDeepening)
        {
            var extra = new StringBuilder();
            int nextId = 3;
            if (hasAssembly)
            {
                extra.Append($"\n    <sheet name=\"3_组合体分项汇总表\" sheetId=\"{nextId}\" r:id=\"rId{nextId}\"/>");
                nextId++;
            }
            if (hasCutting)
            {
                extra.Append($"\n    <sheet name=\"4_定尺套材采购清单\" sheetId=\"{nextId}\" r:id=\"rId{nextId}\"/>");
                nextId++;
            }
            if (hasDeepening)
            {
                extra.Append($"\n    <sheet name=\"{nextId}_紧固件焊材与造价\" sheetId=\"{nextId}\" r:id=\"rId{nextId}\"/>");
            }
            return $@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships"">
  <sheets>
    <sheet name=""1_型钢材料汇总表"" sheetId=""1"" r:id=""rId1""/>
    <sheet name=""2_构件分项下料明细表"" sheetId=""2"" r:id=""rId2""/>{extra}
  </sheets>
</workbook>";
        }

        private static string BuildWorkbookRelsXml(bool hasAssembly, bool hasCutting, bool hasDeepening)
        {
            var extra = new StringBuilder();
            int nextId = 3;
            if (hasAssembly)
            {
                extra.Append($"\n  <Relationship Id=\"rId{nextId}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{nextId}.xml\"/>");
                nextId++;
            }
            if (hasCutting)
            {
                extra.Append($"\n  <Relationship Id=\"rId{nextId}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{nextId}.xml\"/>");
                nextId++;
            }
            if (hasDeepening)
            {
                extra.Append($"\n  <Relationship Id=\"rId{nextId}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{nextId}.xml\"/>");
                nextId++;
            }
            string styleId = $"rId{nextId}";
            return $@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/>
  <Relationship Id=""rId2"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet2.xml""/>{extra}
  <Relationship Id=""{styleId}"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"" Target=""styles.xml""/>
</Relationships>";
        }

        private static string BuildStylesXml()
        {
            // Style 0: Default
            // Style 1: Title Banner (14pt Bold, #0F172A)
            // Style 2: Table Header (11pt Bold White on #0F6CBD Fluent Blue, thin border)
            // Style 3: Data Text Cell (10pt, thin border, center)
            // Style 4: Data Number Cell (10pt, 0.00 format, thin border, right)
            // Style 5: Total Summary Row (11pt Bold on #EFF6FF soft blue, thin border)
            return @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<styleSheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
  <numFmts count=""1"">
    <numFmt numFmtId=""164"" formatCode=""#,##0.00""/>
  </numFmts>
  <fonts count=""4"">
    <font><sz val=""10""/><name val=""Microsoft YaHei UI""/></font>
    <font><b/><sz val=""13""/><color rgb=""FF0F172A""/><name val=""Microsoft YaHei UI""/></font>
    <font><b/><sz val=""10""/><color rgb=""FFFFFFFF""/><name val=""Microsoft YaHei UI""/></font>
    <font><b/><sz val=""10""/><color rgb=""FF0F6CBD""/><name val=""Microsoft YaHei UI""/></font>
  </fonts>
  <fills count=""4"">
    <fill><patternFill patternType=""none""/></fill>
    <fill><patternFill patternType=""gray125""/></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FF0F6CBD""/></patternFill></fill>
    <fill><patternFill patternType=""solid""><fgColor rgb=""FFEFF6FF""/></patternFill></fill>
  </fills>
  <borders count=""2"">
    <border><left/><right/><top/><bottom/><diagonal/></border>
    <border>
      <left style=""thin""><color rgb=""FFCBD5E1""/></left>
      <right style=""thin""><color rgb=""FFCBD5E1""/></right>
      <top style=""thin""><color rgb=""FFCBD5E1""/></top>
      <bottom style=""thin""><color rgb=""FFCBD5E1""/></bottom>
      <diagonal/>
    </border>
  </borders>
  <cellStyleXfs count=""1"">
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/>
  </cellStyleXfs>
  <cellXfs count=""6"">
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0""/>
    <xf numFmtId=""0"" fontId=""1"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1""><alignment vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""2"" fillId=""2"" borderId=""1"" xfId=""0"" applyFont=""1"" applyFill=""1"" applyBorder=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyBorder=""1""><alignment horizontal=""center"" vertical=""center""/></xf>
    <xf numFmtId=""164"" fontId=""0"" fillId=""0"" borderId=""1"" xfId=""0"" applyNumberFormat=""1"" applyBorder=""1""><alignment horizontal=""right"" vertical=""center""/></xf>
    <xf numFmtId=""164"" fontId=""3"" fillId=""3"" borderId=""1"" xfId=""0"" applyNumberFormat=""1"" applyFont=""1"" applyFill=""1"" applyBorder=""1""><alignment horizontal=""right"" vertical=""center""/></xf>
  </cellXfs>
</styleSheet>";
        }

        private static string BuildCuttingSheetXml(List<CuttingStockSummaryRow> rows)
        {
            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.Append(@"<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">");
            sb.Append(@"<cols>");
            sb.Append(@"<col min=""1"" max=""1"" width=""10"" customWidth=""1""/>");
            sb.Append(@"<col min=""2"" max=""2"" width=""24"" customWidth=""1""/>");
            sb.Append(@"<col min=""3"" max=""8"" width=""14"" customWidth=""1""/>");
            sb.Append(@"<col min=""9"" max=""9"" width=""46"" customWidth=""1""/>");
            sb.Append(@"</cols>");
            sb.Append(@"<sheetData>");

            sb.Append(@"<row r=""1"" ht=""28"" customHeight=""1"">");
            sb.Append(MakeStringCell("A1", "型钢定尺套材采购与下料方案表 (SteelStructureSuite)", 1));
            sb.Append(@"</row>");

            string[] headers = { "序号", "截面规格", "材质", "需切件数", "净长合计(m)", "原材定尺(mm)", "采购根数", "利用率(%)", "套材切割方案摘要" };
            sb.Append(@"<row r=""2"" ht=""24"" customHeight=""1"">");
            for (int c = 0; c < headers.Length; c++)
            {
                sb.Append(MakeStringCell(ColLetter(c) + "2", headers[c], 2));
            }
            sb.Append(@"</row>");

            int rIdx = 3;
            int totalPieces = 0, totalBars = 0;
            double totalNetM = 0.0, totalStockM = 0.0;
            foreach (var r in rows)
            {
                sb.AppendFormat(@"<row r=""{0}"" ht=""20"" customHeight=""1"">", rIdx);
                sb.Append(MakeNumberCell("A" + rIdx, r.Index, 3));
                sb.Append(MakeStringCell("B" + rIdx, r.SectionName ?? string.Empty, 3));
                sb.Append(MakeStringCell("C" + rIdx, r.Material ?? string.Empty, 3));
                sb.Append(MakeNumberCell("D" + rIdx, r.PieceCount, 3));
                sb.Append(MakeNumberCell("E" + rIdx, r.NetLengthM, 4));
                sb.Append(MakeNumberCell("F" + rIdx, r.StockLengthMm, 3));
                sb.Append(MakeNumberCell("G" + rIdx, r.StockBarCount, 3));
                sb.Append(MakeNumberCell("H" + rIdx, r.UtilizationPercent, 4));
                sb.Append(MakeStringCell("I" + rIdx, r.CuttingPlanSummary ?? string.Empty, 3));
                sb.Append(@"</row>");

                totalPieces += r.PieceCount;
                totalBars += r.StockBarCount;
                totalNetM += r.NetLengthM;
                totalStockM += r.StockTotalLengthM;
                rIdx++;
            }

            double avgUtil = totalStockM > 1e-6 ? Math.Min(100.0, Math.Round((totalNetM / totalStockM) * 100.0, 1)) : 0.0;
            sb.AppendFormat(@"<row r=""{0}"" ht=""22"" customHeight=""1"">", rIdx);
            sb.Append(MakeStringCell("A" + rIdx, "合计", 5));
            sb.Append(MakeStringCell("B" + rIdx, "-", 5));
            sb.Append(MakeStringCell("C" + rIdx, "-", 5));
            sb.Append(MakeNumberCell("D" + rIdx, totalPieces, 5));
            sb.Append(MakeNumberCell("E" + rIdx, Math.Round(totalNetM, 2), 5));
            sb.Append(MakeStringCell("F" + rIdx, "-", 5));
            sb.Append(MakeNumberCell("G" + rIdx, totalBars, 5));
            sb.Append(MakeNumberCell("H" + rIdx, avgUtil, 5));
            sb.Append(MakeStringCell("I" + rIdx, $"原材总长 {totalStockM:0.00} m", 5));
            sb.Append(@"</row>");

            sb.Append(@"</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string BuildAssemblySheetXml(List<AssemblySummaryRow> rows)
        {
            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.Append(@"<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">");
            sb.Append(@"<cols>");
            sb.Append(@"<col min=""1"" max=""1"" width=""10"" customWidth=""1""/>");
            sb.Append(@"<col min=""2"" max=""2"" width=""24"" customWidth=""1""/>");
            sb.Append(@"<col min=""3"" max=""3"" width=""12"" customWidth=""1""/>");
            sb.Append(@"<col min=""4"" max=""4"" width=""32"" customWidth=""1""/>");
            sb.Append(@"<col min=""5"" max=""9"" width=""16"" customWidth=""1""/>");
            sb.Append(@"</cols>");
            sb.Append(@"<sheetData>");

            sb.Append(@"<row r=""1"" ht=""28"" customHeight=""1"">");
            sb.Append(MakeStringCell("A1", "钢结构组合体分项汇总表 (SteelStructureSuite)", 1));
            sb.Append(@"</row>");
            string[] headers = { "序号", "组合体编号", "构件数", "主要规格", "零件总件数", "总长度(m)", "总重量(kg)", "刷漆面积(m²)", "混凝土体积(m³)" };
            sb.Append(@"<row r=""2"" ht=""24"" customHeight=""1"">");
            for (int c = 0; c < headers.Length; c++)
            {
                sb.Append(MakeStringCell(ColLetter(c) + "2", headers[c], 2));
            }
            sb.Append(@"</row>");

            int rIdx = 3;
            double totalKg = 0.0, totalArea = 0.0, totalVol = 0.0;
            int totalParts = 0, totalStructs = 0;
            foreach (var r in rows)
            {
                sb.AppendFormat(@"<row r=""{0}"" ht=""20"" customHeight=""1"">", rIdx);
                sb.Append(MakeNumberCell("A" + rIdx, r.Index, 3));
                sb.Append(MakeStringCell("B" + rIdx, r.GroupName ?? string.Empty, 3));
                sb.Append(MakeNumberCell("C" + rIdx, r.StructureCount, 3));
                sb.Append(MakeStringCell("D" + rIdx, r.MainSpecs ?? string.Empty, 3));
                sb.Append(MakeNumberCell("E" + rIdx, r.TotalPartCount, 3));
                sb.Append(MakeNumberCell("F" + rIdx, r.TotalLengthM, 4));
                sb.Append(MakeNumberCell("G" + rIdx, r.TotalWeightKg, 4));
                sb.Append(MakeNumberCell("H" + rIdx, r.TotalSurfaceAreaM2, 4));
                sb.Append(MakeNumberCell("I" + rIdx, r.TotalVolumeM3, 4));
                sb.Append(@"</row>");

                totalStructs += r.StructureCount;
                totalParts += r.TotalPartCount;
                totalKg += r.TotalWeightKg;
                totalArea += r.TotalSurfaceAreaM2;
                totalVol += r.TotalVolumeM3;
                rIdx++;
            }

            sb.AppendFormat(@"<row r=""{0}"" ht=""22"" customHeight=""1"">", rIdx);
            sb.Append(MakeStringCell("A" + rIdx, "合计", 5));
            sb.Append(MakeStringCell("B" + rIdx, "-", 5));
            sb.Append(MakeNumberCell("C" + rIdx, totalStructs, 5));
            sb.Append(MakeStringCell("D" + rIdx, "-", 5));
            sb.Append(MakeNumberCell("E" + rIdx, totalParts, 5));
            sb.Append(MakeStringCell("F" + rIdx, "-", 5));
            sb.Append(MakeNumberCell("G" + rIdx, Math.Round(totalKg, 2), 5));
            sb.Append(MakeNumberCell("H" + rIdx, Math.Round(totalArea, 2), 5));
            sb.Append(MakeNumberCell("I" + rIdx, Math.Round(totalVol, 3), 5));
            sb.Append(@"</row>");

            sb.Append(@"</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string BuildSummarySheetXml(List<SectionSummaryRow> rows)
        {
            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.Append(@"<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">");
            sb.Append(@"<cols>");
            sb.Append(@"<col min=""1"" max=""1"" width=""10"" customWidth=""1""/>");
            sb.Append(@"<col min=""2"" max=""2"" width=""24"" customWidth=""1""/>");
            sb.Append(@"<col min=""3"" max=""4"" width=""14"" customWidth=""1""/>");
            sb.Append(@"<col min=""5"" max=""5"" width=""12"" customWidth=""1""/>");
            sb.Append(@"<col min=""6"" max=""10"" width=""18"" customWidth=""1""/>");
            sb.Append(@"</cols>");
            sb.Append(@"<sheetData>");

            // Row 1: Title
            sb.Append(@"<row r=""1"" ht=""28"" customHeight=""1"">");
            sb.Append(MakeStringCell("A1", "钢结构型钢材料分类汇总表 (Material Takeoff Summary)", 1));
            sb.Append(@"</row>");

            // Row 2: Headers
            string[] headers = { "序号", "截面规格", "型钢类别", "钢材材质", "总件数", "合计总长 (m)", "理论单重 (kg/m)", "合计总重 (kg)", "防腐面积 (m²)", "混凝土体积 (m³)" };
            sb.Append(@"<row r=""2"" ht=""24"" customHeight=""1"">");
            for (int c = 0; c < headers.Length; c++)
            {
                sb.Append(MakeStringCell(ColLetter(c) + "2", headers[c], 2));
            }
            sb.Append(@"</row>");

            double grandWeight = 0;
            double grandArea = 0;
            double grandVolume = 0;
            int rowIdx = 3;

            foreach (var r in rows)
            {
                sb.AppendFormat(@"<row r=""{0}"" ht=""20"" customHeight=""1"">", rowIdx);
                sb.Append(MakeNumberCell("A" + rowIdx, r.Index, 3));
                sb.Append(MakeStringCell("B" + rowIdx, r.SectionName, 3));
                sb.Append(MakeStringCell("C" + rowIdx, r.ShapeTypeName, 3));
                sb.Append(MakeStringCell("D" + rowIdx, r.Material, 3));
                sb.Append(MakeNumberCell("E" + rowIdx, r.TotalCount, 3));
                sb.Append(MakeNumberCell("F" + rowIdx, r.TotalLengthM, 4));
                sb.Append(MakeNumberCell("G" + rowIdx, r.UnitWeightKgPerM, 4));
                sb.Append(MakeNumberCell("H" + rowIdx, r.TotalWeightKg, 4));
                sb.Append(MakeNumberCell("I" + rowIdx, r.TotalSurfaceAreaM2, 4));
                sb.Append(MakeNumberCell("J" + rowIdx, r.TotalVolumeM3, 4));
                sb.Append(@"</row>");

                grandWeight += r.TotalWeightKg;
                grandArea += r.TotalSurfaceAreaM2;
                grandVolume += r.TotalVolumeM3;
                rowIdx++;
            }

            // Total Row
            sb.AppendFormat(@"<row r=""{0}"" ht=""22"" customHeight=""1"">", rowIdx);
            sb.Append(MakeStringCell("A" + rowIdx, "合计", 5));
            sb.Append(MakeStringCell("B" + rowIdx, $"共 {rows.Count} 种规格", 5));
            sb.Append(MakeStringCell("C" + rowIdx, "-", 5));
            sb.Append(MakeStringCell("D" + rowIdx, "-", 5));
            sb.Append(MakeStringCell("E" + rowIdx, "-", 5));
            sb.Append(MakeStringCell("F" + rowIdx, "-", 5));
            sb.Append(MakeStringCell("G" + rowIdx, "-", 5));
            sb.Append(MakeNumberCell("H" + rowIdx, grandWeight, 5));
            sb.Append(MakeNumberCell("I" + rowIdx, grandArea, 5));
            sb.Append(MakeNumberCell("J" + rowIdx, grandVolume, 5));
            sb.Append(@"</row>");

            sb.Append(@"</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string BuildDetailedSheetXml(List<MemberPartBillItem> items)
        {
            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.Append(@"<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">");
            sb.Append(@"<cols>");
            sb.Append(@"<col min=""1"" max=""1"" width=""14"" customWidth=""1""/>");
            sb.Append(@"<col min=""2"" max=""2"" width=""10"" customWidth=""1""/>");
            sb.Append(@"<col min=""3"" max=""3"" width=""18"" customWidth=""1""/>");
            sb.Append(@"<col min=""4"" max=""4"" width=""24"" customWidth=""1""/>");
            sb.Append(@"<col min=""5"" max=""6"" width=""14"" customWidth=""1""/>");
            sb.Append(@"<col min=""7"" max=""12"" width=""16"" customWidth=""1""/>");
            sb.Append(@"<col min=""13"" max=""13"" width=""64"" customWidth=""1""/>");
            sb.Append(@"</cols>");
            sb.Append(@"<sheetData>");

            sb.Append(@"<row r=""1"" ht=""28"" customHeight=""1"">");
            sb.Append(MakeStringCell("A1", "钢结构构件分项下料明细表 (Detailed Part Cutting List)", 1));
            sb.Append(@"</row>");

            string[] headers = { "构件位号", "件号", "零件部位", "截面规格", "型钢类别", "钢材材质", "件数", "单件长 (mm)", "单重 (kg/m)", "小计重 (kg)", "防腐面积 (m²)", "混凝土体积 (m³)", "型钢加工孔槽（型钢重为毛坯，局部坐标）" };
            sb.Append(@"<row r=""2"" ht=""24"" customHeight=""1"">");
            for (int c = 0; c < headers.Length; c++)
            {
                sb.Append(MakeStringCell(ColLetter(c) + "2", headers[c], 2));
            }
            sb.Append(@"</row>");

            int rowIdx = 3;
            foreach (var item in items)
            {
                sb.AppendFormat(@"<row r=""{0}"" ht=""20"" customHeight=""1"">", rowIdx);
                sb.Append(MakeStringCell("A" + rowIdx, item.ParentTag, 3));
                sb.Append(MakeStringCell("B" + rowIdx, "#" + item.PartNo, 3));
                sb.Append(MakeStringCell("C" + rowIdx, item.PartRole, 3));
                sb.Append(MakeStringCell("D" + rowIdx, item.SectionName, 3));
                sb.Append(MakeStringCell("E" + rowIdx, item.ShapeTypeName, 3));
                sb.Append(MakeStringCell("F" + rowIdx, item.Material, 3));
                sb.Append(MakeNumberCell("G" + rowIdx, item.Count, 3));
                sb.Append(MakeNumberCell("H" + rowIdx, item.SingleLengthMm, 4));
                sb.Append(MakeNumberCell("I" + rowIdx, item.UnitWeightKgPerM, 4));
                sb.Append(MakeNumberCell("J" + rowIdx, item.TotalWeightKg, 4));
                sb.Append(MakeNumberCell("K" + rowIdx, item.TotalSurfaceAreaM2, 4));
                sb.Append(MakeNumberCell("L" + rowIdx, TakeoffDeepeningRules.IsConcreteItem(item) ? item.TotalVolumeM3 : 0.0, 4));
                sb.Append(MakeStringCell("M" + rowIdx, item.MachiningInstructions??string.Empty,3));
                sb.Append(@"</row>");
                rowIdx++;
            }

            sb.Append(@"</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string BuildDeepeningSheetXml(List<MemberPartBillItem> items, CostPricingOptions pricing)
        {
            pricing = pricing ?? new CostPricingOptions();
            List<FastenerPackRow> fasteners = TakeoffDeepeningRules.BuildFastenerPackingList(items, pricing.FastenerWastagePercent);
            WeldConsumableEstimate est = TakeoffDeepeningRules.EstimateWeldAndConsumables(items);
            CostSummaryResult cost = TakeoffDeepeningRules.BuildCostSummary(items, pricing);

            var sb = new StringBuilder();
            sb.Append(@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>");
            sb.Append(@"<worksheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main""><sheetData>");
            sb.Append(@"<row r=""1"" ht=""26"" customHeight=""1"">");
            sb.Append(MakeStringCell("A1", "紧固件打包、焊材估算与参考造价汇总", 1));
            sb.Append(@"</row>");

            string[] headers = { "规格", "等级", "净数量(套)", "采购数量(含损耗)", "螺母(个)", "垫片(个)", "损耗(%)" };
            sb.Append(@"<row r=""2"" ht=""22"" customHeight=""1"">");
            for (int c = 0; c < headers.Length; c++)
                sb.Append(MakeStringCell(ColLetter(c) + "2", headers[c], 2));
            sb.Append(@"</row>");

            int r = 3;
            foreach (var f in fasteners)
            {
                sb.AppendFormat(@"<row r=""{0}"">", r);
                sb.Append(MakeStringCell("A" + r, f.Designation, 3));
                sb.Append(MakeStringCell("B" + r, f.Grade, 3));
                sb.Append(MakeNumberCell("C" + r, f.NetBoltCount, 3));
                sb.Append(MakeNumberCell("D" + r, f.OrderBoltCount, 3));
                sb.Append(MakeNumberCell("E" + r, f.NutCount, 3));
                sb.Append(MakeNumberCell("F" + r, f.WasherCount, 3));
                sb.Append(MakeNumberCell("G" + r, f.WastagePercent, 4));
                sb.Append(@"</row>");
                r++;
            }

            r++;
            sb.AppendFormat(@"<row r=""{0}"">", r);
            sb.Append(MakeStringCell("A" + r, "估算项", 2));
            sb.Append(MakeStringCell("B" + r, "数值", 2));
            sb.Append(MakeStringCell("C" + r, "单位", 2));
            sb.Append(@"</row>");
            r++;
            var summary = new (string Label, double Val, string Unit)[]
            {
                ("钢构总重", est.TotalSteelWeightKg, "kg"),
                ("估算焊缝长度", est.EstimatedWeldLengthM, "m"),
                ("估算焊材用量", est.EstimatedFillerMetalKg, "kg"),
                ("防火涂装面积", est.FireproofCoatingAreaM2, "m²"),
                ("钢材费估算", cost.SteelMaterialCost, "元"),
                ("制作费估算", cost.FabricationCost, "元"),
                ("防腐涂装费", cost.CorrosionPaintCost, "元"),
                ("防火涂装费", cost.FireproofCost, "元"),
                ("紧固件费估算", cost.FastenerCost, "元"),
                ("参考合计造价", cost.TotalEstimatedCost, "元")
            };
            foreach (var row in summary)
            {
                sb.AppendFormat(@"<row r=""{0}"">", r);
                sb.Append(MakeStringCell("A" + r, row.Label, 3));
                sb.Append(MakeNumberCell("B" + r, row.Val, 4));
                sb.Append(MakeStringCell("C" + r, row.Unit, 3));
                sb.Append(@"</row>");
                r++;
            }
            sb.Append(@"</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string MakeStringCell(string cellRef, string text, int styleIndex)
        {
            string safe = SecurityElement.Escape(text ?? string.Empty);
            return $@"<c r=""{cellRef}"" s=""{styleIndex}"" t=""inlineStr""><is><t>{safe}</t></is></c>";
        }

        private static string MakeNumberCell(string cellRef, double val, int styleIndex)
        {
            string numStr = val.ToString("0.##", CultureInfo.InvariantCulture);
            return $@"<c r=""{cellRef}"" s=""{styleIndex}""><v>{numStr}</v></c>";
        }

        private static string ColLetter(int zeroBasedCol)
        {
            return ((char)('A' + zeroBasedCol)).ToString();
        }
    }
}
