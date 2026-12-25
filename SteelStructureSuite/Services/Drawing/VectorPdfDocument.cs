using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>模型空间图框矩形描述（用于直接从模型空间按图框导出多页 PDF，无需 Layout）。</summary>
    public sealed class PdfSheetFrame
    {
        public string Title { get; set; } = string.Empty;
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double FrameWidth { get; set; }
        public double FrameHeight { get; set; }
        public double PaperWidthMm { get; set; } = 420.0;
        public double PaperHeightMm { get; set; } = 297.0;
    }

    /// <summary>PDF 矢量线型。</summary>
    public enum PdfLineStyle
    {
        Solid = 0,
        Dashed = 1,
        Center = 2
    }

    /// <summary>
    /// 零第三方依赖的纯 C# PDF 1.4 矢量多页文档写入器（兼容 net48 / net8，支持无头单元测试）。
    /// 支持多页独立图幅、线宽、RGB 颜色、虚线/中心线、圆/圆弧、多边形填充及中文 Type0/UniGB-UCS2-H 文本。
    /// </summary>
    public sealed class VectorPdfDocument
    {
        private const double MmToPt = 72.0 / 25.4;

        private sealed class PdfPageBuilder
        {
            public double WidthMm;
            public double HeightMm;
            public double WidthPt => Math.Max(72.0, WidthMm * MmToPt);
            public double HeightPt => Math.Max(72.0, HeightMm * MmToPt);
            public readonly StringBuilder Stream = new StringBuilder(4096);
        }

        private readonly List<PdfPageBuilder> _pages = new List<PdfPageBuilder>();
        private PdfPageBuilder _current;

        public int PageCount => _pages.Count;

        /// <summary>添加一页（默认 A3 横向 420×297 mm）。</summary>
        public void AddPage(double widthMm, double heightMm)
        {
            double w = widthMm > 10.0 ? widthMm : 420.0;
            double h = heightMm > 10.0 ? heightMm : 297.0;
            var page = new PdfPageBuilder { WidthMm = w, HeightMm = h };
            _pages.Add(page);
            _current = page;
        }

        /// <summary>把模型空间图框坐标映射到当前页面坐标（等比例居中，保留页边距）。</summary>
        public static void ComputeFrameTransform(
            PdfSheetFrame frame,
            double marginMm,
            out double scalePtPerModelUnit,
            out double offsetXPt,
            out double offsetYPt)
        {
            double paperW = frame != null && frame.PaperWidthMm > 10.0 ? frame.PaperWidthMm : 420.0;
            double paperH = frame != null && frame.PaperHeightMm > 10.0 ? frame.PaperHeightMm : 297.0;
            double m = Math.Max(0.0, Math.Min(marginMm, Math.Min(paperW, paperH) * 0.25));
            double usableW = Math.Max(1.0, (paperW - 2.0 * m) * MmToPt);
            double usableH = Math.Max(1.0, (paperH - 2.0 * m) * MmToPt);

            double fw = frame != null && frame.FrameWidth > 1e-3 ? frame.FrameWidth : paperW;
            double fh = frame != null && frame.FrameHeight > 1e-3 ? frame.FrameHeight : paperH;
            scalePtPerModelUnit = Math.Min(usableW / fw, usableH / fh);

            double drawnW = fw * scalePtPerModelUnit;
            double drawnH = fh * scalePtPerModelUnit;
            offsetXPt = m * MmToPt + (usableW - drawnW) * 0.5;
            offsetYPt = m * MmToPt + (usableH - drawnH) * 0.5;
        }

        private void EnsurePage()
        {
            if (_current == null) AddPage(420.0, 297.0);
        }

        private void ApplyStrokeStyle(double lineWidthPt, byte r, byte g, byte b, PdfLineStyle style)
        {
            // 白底图纸上将纯白/极浅灰自动反相为深黑，保证 PDF 可打印阅读
            if (r > 235 && g > 235 && b > 235)
            {
                r = 0; g = 0; b = 0;
            }
            var sb = _current.Stream;
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} RG\n", r / 255.0, g / 255.0, b / 255.0);
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} w\n", Math.Max(0.18, lineWidthPt));
            switch (style)
            {
                case PdfLineStyle.Dashed:
                    sb.Append("[4 2.5] 0 d\n");
                    break;
                case PdfLineStyle.Center:
                    sb.Append("[8 2.5 1.5 2.5] 0 d\n");
                    break;
                default:
                    sb.Append("[] 0 d\n");
                    break;
            }
        }

        public void DrawLine(double x1, double y1, double x2, double y2, double lineWidthPt = 0.5, byte r = 0, byte g = 0, byte b = 0, PdfLineStyle style = PdfLineStyle.Solid)
        {
            EnsurePage();
            ApplyStrokeStyle(lineWidthPt, r, g, b, style);
            _current.Stream.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} m {2:0.###} {3:0.###} l S\n", x1, y1, x2, y2);
        }

        public void DrawPolyline(IReadOnlyList<Tuple<double, double>> pts, bool closed, double lineWidthPt = 0.5, byte r = 0, byte g = 0, byte b = 0, PdfLineStyle style = PdfLineStyle.Solid)
        {
            if (pts == null || pts.Count < 2) return;
            EnsurePage();
            ApplyStrokeStyle(lineWidthPt, r, g, b, style);
            var sb = _current.Stream;
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} m\n", pts[0].Item1, pts[0].Item2);
            for (int i = 1; i < pts.Count; i++)
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} l\n", pts[i].Item1, pts[i].Item2);
            }
            sb.Append(closed ? "h S\n" : "S\n");
        }

        public void FillPolygon(IReadOnlyList<Tuple<double, double>> pts, byte r, byte g, byte b)
        {
            if (pts == null || pts.Count < 3) return;
            EnsurePage();
            var sb = _current.Stream;
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} rg\n", r / 255.0, g / 255.0, b / 255.0);
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} m\n", pts[0].Item1, pts[0].Item2);
            for (int i = 1; i < pts.Count; i++)
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} l\n", pts[i].Item1, pts[i].Item2);
            }
            sb.Append("h f\n");
        }

        public void DrawArc(double cx, double cy, double radius, double startRad, double endRad, double lineWidthPt = 0.5, byte r = 0, byte g = 0, byte b = 0, PdfLineStyle style = PdfLineStyle.Solid)
        {
            if (radius <= 1e-4) return;
            double sweep = endRad - startRad;
            while (sweep <= 0.0) sweep += 2.0 * Math.PI;
            if (sweep > 2.0 * Math.PI) sweep = 2.0 * Math.PI;
            int segs = Math.Max(8, Math.Min(96, (int)Math.Ceiling(sweep / (Math.PI / 16.0))));
            var pts = new List<Tuple<double, double>>(segs + 1);
            for (int i = 0; i <= segs; i++)
            {
                double a = startRad + sweep * i / segs;
                pts.Add(Tuple.Create(cx + radius * Math.Cos(a), cy + radius * Math.Sin(a)));
            }
            DrawPolyline(pts, Math.Abs(sweep - 2.0 * Math.PI) < 1e-4, lineWidthPt, r, g, b, style);
        }

        public void DrawCircle(double cx, double cy, double radius, double lineWidthPt = 0.5, byte r = 0, byte g = 0, byte b = 0, PdfLineStyle style = PdfLineStyle.Solid)
        {
            DrawArc(cx, cy, radius, 0.0, 2.0 * Math.PI, lineWidthPt, r, g, b, style);
        }

        public void DrawText(double x, double y, string text, double fontSizePt, double rotationRad = 0.0, byte r = 0, byte g = 0, byte b = 0)
        {
            if (string.IsNullOrEmpty(text)) return;
            EnsurePage();
            if (r > 235 && g > 235 && b > 235)
            {
                r = 0; g = 0; b = 0;
            }
            double fs = Math.Max(2.0, fontSizePt);
            double cos = Math.Cos(rotationRad);
            double sin = Math.Sin(rotationRad);
            string fontKey = ContainsNonAscii(text) ? "F2" : "F1";
            var sb = _current.Stream;
            sb.AppendFormat(CultureInfo.InvariantCulture, "BT\n{0:0.###} {1:0.###} {2:0.###} rg\n/{3} {4:0.###} Tf\n", r / 255.0, g / 255.0, b / 255.0, fontKey, fs);
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.####} {1:0.####} {2:0.####} {3:0.####} {4:0.###} {5:0.###} Tm\n", cos, sin, -sin, cos, x, y);
            if (fontKey == "F1")
            {
                sb.Append('(').Append(EscapePdfAscii(text)).Append(") Tj\n");
            }
            else
            {
                // UTF-16BE 十六进制编码，匹配 Type0/CIDFontType0 + UniGB-UCS2-H（兼容所有现代 PDF 阅读器中文渲染）
                sb.Append('<').Append(ToUtf16BeHex(text)).Append("> Tj\n");
            }
            sb.Append("ET\n");
        }

        /// <summary>序列化为完整 PDF 1.4 字节数组。</summary>
        public byte[] BuildBytes()
        {
            if (_pages.Count == 0) AddPage(420.0, 297.0);

            var objects = new List<byte[]>();
            int AddObj(string body)
            {
                objects.Add(Encoding.ASCII.GetBytes(body));
                return objects.Count;
            }

            // 预留对象号：1=Catalog, 2=Pages, 3=Helvetica(F1), 4=STSong-Light CJK(F2), 5=CIDFont
            AddObj(string.Empty);
            AddObj(string.Empty);
            int fontAsciiId = AddObj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            int fontCjkId = AddObj("<< /Type /Font /Subtype /Type0 /BaseFont /STSong-Light /Encoding /UniGB-UCS2-H /DescendantFonts [5 0 R] >>");
            AddObj("<< /Type /Font /Subtype /CIDFontType0 /BaseFont /STSong-Light /CIDSystemInfo << /Registry (Adobe) /Ordering (GB1) /Supplement 2 >> /DW 1000 >>");

            var pageIds = new List<int>(_pages.Count);
            foreach (PdfPageBuilder page in _pages)
            {
                byte[] streamBytes = Encoding.ASCII.GetBytes(page.Stream.ToString());
                var contentHeader = Encoding.ASCII.GetBytes($"<< /Length {streamBytes.Length} >>\nstream\n");
                var contentFooter = Encoding.ASCII.GetBytes("\nendstream");
                byte[] contentObj = new byte[contentHeader.Length + streamBytes.Length + contentFooter.Length];
                Buffer.BlockCopy(contentHeader, 0, contentObj, 0, contentHeader.Length);
                Buffer.BlockCopy(streamBytes, 0, contentObj, contentHeader.Length, streamBytes.Length);
                Buffer.BlockCopy(contentFooter, 0, contentObj, contentHeader.Length + streamBytes.Length, contentFooter.Length);
                objects.Add(contentObj);
                int contentId = objects.Count;

                string pageDict = string.Format(
                    CultureInfo.InvariantCulture,
                    "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {0:0.###} {1:0.###}] /Resources << /Font << /F1 {2} 0 R /F2 {3} 0 R >> >> /Contents {4} 0 R >>",
                    page.WidthPt,
                    page.HeightPt,
                    fontAsciiId,
                    fontCjkId,
                    contentId);
                pageIds.Add(AddObj(pageDict));
            }

            objects[0] = Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>");
            string kids = string.Join(" ", pageIds.ConvertAll(id => $"{id} 0 R"));
            objects[1] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Count {pageIds.Count} /Kids [{kids}] >>");

            using (var ms = new MemoryStream())
            {
                // 避免非 ASCII 字符被 ASCII 编码替换，使用原始字节写入二进制标记行
                byte[] headerRaw = { (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', (byte)'1', (byte)'.', (byte)'4', (byte)'\n', (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' };
                ms.Write(headerRaw, 0, headerRaw.Length);

                var offsets = new List<long>(objects.Count + 1) { 0 };
                for (int i = 0; i < objects.Count; i++)
                {
                    offsets.Add(ms.Position);
                    byte[] prefix = Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n");
                    byte[] suffix = Encoding.ASCII.GetBytes("\nendobj\n");
                    ms.Write(prefix, 0, prefix.Length);
                    ms.Write(objects[i], 0, objects[i].Length);
                    ms.Write(suffix, 0, suffix.Length);
                }

                long xrefPos = ms.Position;
                var xref = new StringBuilder();
                xref.AppendLine("xref");
                xref.AppendLine($"0 {objects.Count + 1}");
                xref.AppendLine("0000000000 65535 f ");
                for (int i = 1; i <= objects.Count; i++)
                {
                    xref.AppendLine(offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n ");
                }
                xref.AppendLine("trailer");
                xref.AppendLine($"<< /Size {objects.Count + 1} /Root 1 0 R >>");
                xref.AppendLine("startxref");
                xref.AppendLine(xrefPos.ToString(CultureInfo.InvariantCulture));
                xref.AppendLine("%%EOF");
                byte[] tail = Encoding.ASCII.GetBytes(xref.ToString());
                ms.Write(tail, 0, tail.Length);
                return ms.ToArray();
            }
        }

        public void SaveToFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("PDF 输出路径不能为空。", nameof(filePath));
            string full = Path.GetFullPath(filePath);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(full, BuildBytes());
        }

        private static bool ContainsNonAscii(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 127) return true;
            }
            return false;
        }

        private static string EscapePdfAscii(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' || c == '(' || c == ')') sb.Append('\\').Append(c);
                else if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
                else if (c >= 32 && c <= 126) sb.Append(c);
                else sb.Append('?');
            }
            return sb.ToString();
        }

        private static string ToUtf16BeHex(string s)
        {
            byte[] bytes = Encoding.BigEndianUnicode.GetBytes(s);
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
