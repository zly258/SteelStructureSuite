using System;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 计算书二维图纸通用排版工具：将按 A3 逻辑坐标排布的内容等比缩放到目标图幅，
    /// 并以真实图幅尺寸绘制与 SS_DRAWING 详图同源的标准图框与紧凑标题栏。
    /// 供参数化构件与管道支吊架计算书共用，确保图幅来源统一为 SS_DRAWCFG。
    /// </summary>
    internal static class CalculationSheetLayout
    {
        /// <summary>
        /// 将按 A3 (内框 25/5 → 415/292) 逻辑坐标排布的内容，等比缩放到目标图幅内框，
        /// 标题栏上方安全区 (25 / 44 → paperW-10 / paperH-10)，避免与右下角 180×32 标题栏重叠。
        /// </summary>
        internal static void ScaleSheetContentToPaper(ConnectionDrawingSheet s, double paperW, double paperH)
        {
            const double srcLeft = 25.0, srcBottom = 5.0, srcRight = 415.0, srcTop = 292.0;
            const double borderLeft = 25.0, borderOther = 10.0, titleBlockH = 32.0, titleGap = 2.0;
            const double minReadableTextMm = 1.8;

            double dstLeft = borderLeft;
            double dstBottom = borderOther + titleBlockH + titleGap; // 44.0mm：完全避开 180×32 标题栏
            double dstRight = paperW - 10.0, dstTop = paperH - 10.0;
            if (dstTop <= dstBottom + 10.0) dstBottom = borderOther;

            double sx = (dstRight - dstLeft) / (srcRight - srcLeft);
            double sy = (dstTop - dstBottom) / (srcTop - srcBottom);
            double k = Math.Min(sx, sy);
            if (double.IsNaN(k) || double.IsInfinity(k) || k <= 0.0) return;

            // 水平居中，消除右侧不对称留白
            double scaledW = (srcRight - srcLeft) * k;
            double ox = dstLeft + ((dstRight - dstLeft) - scaledW) * 0.5 - srcLeft * k;
            double oy = dstBottom - srcBottom * k;
            double Fx(double x) => ox + x * k;
            double Fy(double y) => oy + y * k;

            foreach (DwgLine2D ln in s.Lines)
            {
                ln.X1 = Fx(ln.X1); ln.Y1 = Fy(ln.Y1);
                ln.X2 = Fx(ln.X2); ln.Y2 = Fy(ln.Y2);
            }
            foreach (DwgCircle2D c in s.Circles)
            {
                c.CenterX = Fx(c.CenterX); c.CenterY = Fy(c.CenterY); c.Radius *= k;
            }
            foreach (DwgPolyline2D pl in s.Polylines)
            {
                foreach (Point2D p in pl.Points) { p.X = Fx(p.X); p.Y = Fy(p.Y); }
                pl.ConstantWidth *= k;
            }
            foreach (DwgText2D t in s.Texts)
            {
                t.X = Fx(t.X); t.Y = Fy(t.Y); t.Height = Math.Max(t.Height * k, minReadableTextMm);
            }
            foreach (DwgDimLinear2D d in s.Dimensions)
            {
                d.X1 = Fx(d.X1); d.Y1 = Fy(d.Y1);
                d.X2 = Fx(d.X2); d.Y2 = Fy(d.Y2);
                d.DimLineX = Fx(d.DimLineX); d.DimLineY = Fy(d.DimLineY);
                d.TextHeight = Math.Max(d.TextHeight * k, minReadableTextMm);
            }
            foreach (DwgWeldSymbol2D w in s.WeldSymbols)
            {
                w.ArrowX = Fx(w.ArrowX); w.ArrowY = Fy(w.ArrowY);
                w.KneeX = Fx(w.KneeX); w.KneeY = Fy(w.KneeY);
                w.RefLineLength *= k;
            }
        }

        /// <summary>
        /// 绘制与 SS_DRAWING 详图同源的标准图框及右下角紧凑标题栏
        /// （外图框 + 内图框装订边 25/其余 10 + 180×32 标题栏），以真实图幅尺寸绘制。
        /// </summary>
        internal static void DrawStandardFrameAndTitleBlock(
            ConnectionDrawingSheet s,
            string caption,
            string subLine,
            string rightTop,
            string rightBottom,
            double w,
            double h)
        {
            const double borderLeft = 25.0;
            const double borderOther = 10.0;

            DrawRect(s, 0, 0, w, h, DwgLayers.Frame);
            DrawRect(s, borderLeft, borderOther, w - borderOther, h - borderOther, DwgLayers.Frame);

            double tbW = 180.0, tbH = 32.0;
            double tx = w - borderOther - tbW;
            double ty = borderOther;
            DrawRect(s, tx, ty, tx + tbW, ty + tbH, DwgLayers.Frame);
            s.Lines.Add(new DwgLine2D(tx, ty + tbH * 0.5, tx + tbW, ty + tbH * 0.5, DwgLayers.Frame));
            s.Lines.Add(new DwgLine2D(tx + tbW * 0.64, ty, tx + tbW * 0.64, ty + tbH, DwgLayers.Frame));

            s.Texts.Add(new DwgText2D(tx + 2.0, ty + tbH * 0.70, caption ?? string.Empty, 2.8, DwgLayers.Text, 0, 0));
            s.Texts.Add(new DwgText2D(tx + 2.0, ty + tbH * 0.28, subLine ?? string.Empty, 2.2, DwgLayers.Text, 0, 0));

            double rightX = tx + tbW * 0.64 + 2.0;
            s.Texts.Add(new DwgText2D(rightX, ty + tbH * 0.70, rightTop ?? string.Empty, 2.4, DwgLayers.Text, 0, 0));
            s.Texts.Add(new DwgText2D(rightX, ty + tbH * 0.28, rightBottom ?? string.Empty, 2.2, DwgLayers.Text, 0, 0));
        }

        private static void DrawRect(ConnectionDrawingSheet s, double x1, double y1, double x2, double y2, string layer)
        {
            s.Polylines.Add(new DwgPolyline2D(new[]
            {
                new Point2D(x1, y1),
                new Point2D(x2, y1),
                new Point2D(x2, y2),
                new Point2D(x1, y2)
            }, true, layer));
        }
    }
}
