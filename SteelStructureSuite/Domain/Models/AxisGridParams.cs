using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>轴网类型：二维平面轴网 / 三维空间轴网（含竖向轴线与楼层标高）。</summary>
    public enum AxisGridMode
    {
        TwoDimensional = 0,
        ThreeDimensional = 1
    }

    /// <summary>坡度方向：沿 X 轴或沿 Y 轴起坡。</summary>
    public enum AxisGridSlopeDirection
    {
        AlongX = 0,
        AlongY = 1
    }

    /// <summary>Y 向轴号编号方式：数字或字母。</summary>
    public enum AxisGridLabelMode
    {
        Numeric = 0,
        Alphabetic = 1
    }

    /// <summary>
    /// 轴网参数：结构专用轴网的全部输入项。
    /// 该类型不引用 AutoCAD 程序集，可在单元测试中直接验证轴号、坡度和三维轴线的生成规则。
    /// </summary>
    public sealed class AxisGridParams
    {
        public AxisGridMode Mode { get; set; } = AxisGridMode.TwoDimensional;

        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double OriginZ { get; set; }

        /// <summary>X 向起始轴号（数字，可自行指定）。</summary>
        public int XStartNumber { get; set; } = 1;
        /// <summary>X 向编号步长。</summary>
        public int XNumberStep { get; set; } = 1;
        /// <summary>X 向编号位数（1=1,2,3；2=01,02,03；3=001,002,003）。</summary>
        public int XNumberDigits { get; set; } = 1;
        /// <summary>X 向轴距序列（相邻轴线间距，mm）。</summary>
        public List<double> XSpacings { get; set; } = new List<double> { 6000, 6000, 6000 };

        public AxisGridLabelMode YLabelMode { get; set; } = AxisGridLabelMode.Numeric;
        public int YStartNumber { get; set; } = 1;
        /// <summary>Y 向数字编号位数（字母编号不受影响）。</summary>
        public int YNumberDigits { get; set; } = 1;
        /// <summary>Y 向字母编号起始字母（如 A）。</summary>
        public string YStartLetter { get; set; } = "A";
        public int YNumberStep { get; set; } = 1;
        /// <summary>字母编号是否跳过 I/O/Z（结构制图惯例）。</summary>
        public bool YSkipIoZ { get; set; } = true;
        public List<double> YSpacings { get; set; } = new List<double> { 6000, 6000 };

        /// <summary>三维轴网的楼层标高（相对基点，mm），从低到高可含负值。</summary>
        public List<double> Levels { get; set; } = new List<double> { 0, 4000, 8000 };
        /// <summary>楼层标高标签，数量与标高一致；为空时按 ±0.000 / +4.000 自动格式化。</summary>
        public List<string> LevelLabels { get; set; } = new List<string>();

        /// <summary>坡度（百分数，2 表示 2%）。</summary>
        public double SlopePercent { get; set; }
        public AxisGridSlopeDirection SlopeDirection { get; set; } = AxisGridSlopeDirection.AlongX;

        public bool DrawBubbles { get; set; } = true;
        public double BubbleRadius { get; set; } = 400;
        public double LabelTextHeight { get; set; } = 250;
        /// <summary>轴网外伸长度（轴线超出最外侧轴线用于放置轴号气泡）。</summary>
        public double Extension { get; set; } = 1000;

        public double SlopeRatio => SlopePercent / 100.0;

        public string Validate()
        {
            if (XSpacings == null || XSpacings.Count == 0) return "X 向轴距序列不能为空。";
            if (YSpacings == null || YSpacings.Count == 0) return "Y 向轴距序列不能为空。";
            if (XSpacings.Any(v => v <= 1e-6)) return "X 向轴距必须全部大于 0。";
            if (YSpacings.Any(v => v <= 1e-6)) return "Y 向轴距必须全部大于 0。";
            if (XNumberDigits < 1 || XNumberDigits > 6) return "X 向编号位数应在 1~6 之间。";
            if (YNumberDigits < 1 || YNumberDigits > 6) return "Y 向编号位数应在 1~6 之间。";
            if (Mode == AxisGridMode.ThreeDimensional)
            {
                if (Levels == null || Levels.Count == 0) return "三维轴网的楼层标高不能为空。";
                if (Levels.Distinct().Count() != Levels.Count) return "楼层标高序列存在重复值。";
            }
            if (BubbleRadius <= 1e-6) return "轴号气泡半径必须大于 0。";
            if (LabelTextHeight <= 1e-6) return "轴号文字高度必须大于 0。";
            if (Extension < 0) return "轴网外伸长度不能为负数。";
            return null;
        }

        /// <summary>解析轴距序列，支持 "6000 6000"、"6000,6000" 与 "3*6000,3000"。要求全部大于 0。</summary>
        public static bool TryParseSpacings(string text, out List<double> spacings, out string error)
        {
            spacings = new List<double>();
            return TryParseLengths(text, allowZero: false, values: spacings, error: out error);
        }

        /// <summary>解析标高序列，允许 0 与负值，写法同轴距。</summary>
        public static bool TryParseLevels(string text, out List<double> levels, out string error)
        {
            levels = new List<double>();
            return TryParseLengths(text, allowZero: true, values: levels, error: out error);
        }

        private static bool TryParseLengths(string text, bool allowZero, List<double> values, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                error = "序列不能为空。";
                return false;
            }

            string[] tokens = text
                .Replace('，', ',')
                .Replace('；', ';')
                .Replace('、', ',')
                .Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                if (token.Length == 0) continue;

                int repeat = 1;
                string valueToken = token;
                int star = token.IndexOf('*');
                if (star > 0)
                {
                    if (!int.TryParse(token.Substring(0, star), NumberStyles.Integer, CultureInfo.InvariantCulture, out repeat) ||
                        repeat < 1 || repeat > 500)
                    {
                        error = $"重复次数无效：{token}。";
                        return false;
                    }
                    valueToken = token.Substring(star + 1);
                }

                if (!double.TryParse(valueToken, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                {
                    error = $"无法识别的数值：{token}。";
                    return false;
                }

                if (!allowZero && value <= 1e-6)
                {
                    error = $"轴距必须大于 0：{token}。";
                    return false;
                }

                for (int i = 0; i < repeat; i++) values.Add(value);
            }

            if (values.Count == 0)
            {
                error = "序列不能为空。";
                return false;
            }
            return true;
        }

        public static string FormatNumber(int value, int digits)
        {
            string text = value.ToString(CultureInfo.InvariantCulture);
            if (digits <= 1) return text;

            bool negative = text.StartsWith("-", StringComparison.Ordinal);
            string body = negative ? text.Substring(1) : text;
            if (body.Length < digits) body = body.PadLeft(digits, '0');
            return (negative ? "-" : string.Empty) + body;
        }

        /// <summary>按起始字母与步长生成字母轴号；可选跳过 I/O/Z。</summary>
        public static List<string> BuildLetterLabels(string startLetter, int step, bool skipIoZ, int count)
        {
            var labels = new List<string>(count);
            if (count <= 0) return labels;
            if (step == 0) step = 1;

            int index = LetterToIndex(string.IsNullOrWhiteSpace(startLetter) ? 'A' : startLetter.Trim()[0]);
            if (index < 0) index = 0;

            int guard = 0;
            int cursor = index;
            while (labels.Count < count && guard++ < 5000)
            {
                string label = IndexToLetter(cursor);
                if (!skipIoZ || (label != "I" && label != "O" && label != "Z"))
                {
                    labels.Add(label);
                }
                cursor += Math.Abs(step);
            }
            return labels;
        }

        public static string FormatElevation(double millimeters)
        {
            if (Math.Abs(millimeters) < 1e-6) return "±0.000";
            string sign = millimeters > 0 ? "+" : "-";
            double meters = Math.Abs(millimeters) / 1000.0;
            return sign + meters.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static int LetterToIndex(char c)
        {
            char upper = char.ToUpperInvariant(c);
            if (upper < 'A' || upper > 'Z') return -1;
            return upper - 'A';
        }

        private static string IndexToLetter(int index)
        {
            var sb = new StringBuilder();
            int n = Math.Max(0, index);
            do
            {
                sb.Insert(0, (char)('A' + n % 26));
                n = n / 26 - 1;
            } while (n >= 0);
            return sb.ToString();
        }
    }

    /// <summary>轴网计算得到的空间点（mm）。</summary>
    public struct AxisGridPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public AxisGridPoint(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public sealed class AxisGridSegment
    {
        public AxisGridPoint Start { get; set; }
        public AxisGridPoint End { get; set; }
    }

    public sealed class AxisGridBubble
    {
        public AxisGridPoint Center { get; set; }
        public double Radius { get; set; }
        public string Text { get; set; }
    }

    public sealed class AxisGridLevelLabel
    {
        public AxisGridPoint Position { get; set; }
        /// <summary>标高文字引线起点（轴线外伸端），仅三维轴网使用。</summary>
        public AxisGridPoint LeaderStart { get; set; }
        public bool HasLeader { get; set; }
        public string Text { get; set; }
    }

    /// <summary>轴网几何结果（供绘制服务与单元测试共同使用）。</summary>
    public sealed class AxisGridGeometry
    {
        public List<AxisGridSegment> Segments { get; } = new List<AxisGridSegment>();
        public List<AxisGridBubble> Bubbles { get; } = new List<AxisGridBubble>();
        public List<AxisGridLevelLabel> LevelLabels { get; } = new List<AxisGridLevelLabel>();
        public List<string> XLabels { get; } = new List<string>();
        public List<string> YLabels { get; } = new List<string>();
        public double TextHeight { get; set; }
        public int VerticalAxisCount => Segments.Count(s => IsVertical(s));

        private static bool IsVertical(AxisGridSegment s)
        {
            return Math.Abs(s.Start.X - s.End.X) < 1e-6 && Math.Abs(s.Start.Y - s.End.Y) < 1e-6;
        }
    }

    /// <summary>
    /// 轴网几何规划器：根据轴距、编号规则、坡度与楼层标高，生成轴线、轴号气泡与标高标签。
    /// 纯计算、无 AutoCAD 依赖。
    /// </summary>
    public static class AxisGridPlanner
    {
        public static AxisGridGeometry Build(AxisGridParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var geometry = new AxisGridGeometry { TextHeight = p.LabelTextHeight };

            int xCount = p.XSpacings.Count + 1;
            int yCount = p.YSpacings.Count + 1;
            double[] xs = BuildCoordinates(p.OriginX, p.XSpacings);
            double[] ys = BuildCoordinates(p.OriginY, p.YSpacings);

            for (int i = 0; i < xCount; i++)
            {
                geometry.XLabels.Add(AxisGridParams.FormatNumber(
                    p.XStartNumber + i * p.XNumberStep, p.XNumberDigits));
            }

            if (p.YLabelMode == AxisGridLabelMode.Alphabetic)
            {
                geometry.YLabels.AddRange(AxisGridParams.BuildLetterLabels(
                    p.YStartLetter, p.YNumberStep, p.YSkipIoZ, yCount));
            }
            else
            {
                for (int i = 0; i < yCount; i++)
                {
                    geometry.YLabels.Add(AxisGridParams.FormatNumber(
                        p.YStartNumber + i * p.YNumberStep, p.YNumberDigits));
                }
            }

            var levels = p.Mode == AxisGridMode.ThreeDimensional
                ? p.Levels.OrderBy(v => v).ToList()
                : new List<double> { 0.0 };
            double minLevel = levels[0];
            double maxLevel = levels[levels.Count - 1];

            double ext = p.Extension;
            double xMin = p.OriginX;
            double xMax = xs[xs.Length - 1];
            double yMin = p.OriginY;
            double yMax = ys[ys.Length - 1];

            bool alongX = p.SlopeDirection == AxisGridSlopeDirection.AlongX;
            double k = p.SlopeRatio;
            double baseX = p.OriginX;
            double baseY = p.OriginY;

            double ZAt(double x, double y)
            {
                double t = alongX ? x - baseX : y - baseY;
                return p.OriginZ + k * t;
            }

            foreach (double level in levels)
            {
                // 沿 X 方向的轴线（位于各 Y 轴号处），超过最外侧轴线外伸 ext
                foreach (double y in ys)
                {
                    geometry.Segments.Add(new AxisGridSegment
                    {
                        Start = new AxisGridPoint(xMin - ext, y, ZAt(xMin - ext, y) + level),
                        End = new AxisGridPoint(xMax + ext, y, ZAt(xMax + ext, y) + level)
                    });
                }

                // 沿 Y 方向的轴线（位于各 X 轴号处）
                foreach (double x in xs)
                {
                    geometry.Segments.Add(new AxisGridSegment
                    {
                        Start = new AxisGridPoint(x, yMin - ext, ZAt(x, yMin - ext) + level),
                        End = new AxisGridPoint(x, yMax + ext, ZAt(x, yMax + ext) + level)
                    });
                }
            }

            if (p.Mode == AxisGridMode.ThreeDimensional)
            {
                // 三维轴网：在轴线交点生成贯通各层标高的竖向轴线
                foreach (double x in xs)
                {
                    foreach (double y in ys)
                    {
                        double z = ZAt(x, y);
                        geometry.Segments.Add(new AxisGridSegment
                        {
                            Start = new AxisGridPoint(x, y, z + minLevel),
                            End = new AxisGridPoint(x, y, z + maxLevel)
                        });
                    }
                }
            }

            if (p.DrawBubbles)
            {
                double bubbleLevel = minLevel;
                for (int i = 0; i < xs.Length; i++)
                {
                    double x = xs[i];
                    double y = yMin - ext - p.BubbleRadius;
                    geometry.Bubbles.Add(new AxisGridBubble
                    {
                        Center = new AxisGridPoint(x, y, ZAt(x, y) + bubbleLevel),
                        Radius = p.BubbleRadius,
                        Text = geometry.XLabels[i]
                    });
                }

                for (int i = 0; i < ys.Length; i++)
                {
                    double y = ys[i];
                    double x = xMin - ext - p.BubbleRadius;
                    geometry.Bubbles.Add(new AxisGridBubble
                    {
                        Center = new AxisGridPoint(x, y, ZAt(x, y) + bubbleLevel),
                        Radius = p.BubbleRadius,
                        Text = geometry.YLabels[i]
                    });
                }
            }

            if (p.Mode == AxisGridMode.ThreeDimensional)
            {
                for (int i = 0; i < levels.Count; i++)
                {
                    string text = i < p.LevelLabels.Count && !string.IsNullOrWhiteSpace(p.LevelLabels[i])
                        ? p.LevelLabels[i].Trim()
                        : AxisGridParams.FormatElevation(levels[i]);
                    // 标高文字放在轴网右前方，并保留足够长的引线，避免与轴线挤在一起。
                    double x = xMax + ext * 1.15;
                    double y = yMin - ext * 2.1;
                    double labelZ = ZAt(x, y) + levels[i];
                    geometry.LevelLabels.Add(new AxisGridLevelLabel
                    {
                        Position = new AxisGridPoint(x, y, labelZ),
                        LeaderStart = new AxisGridPoint(x, yMin, labelZ),
                        HasLeader = true,
                        Text = text
                    });
                }
            }

            return geometry;
        }

        private static double[] BuildCoordinates(double origin, IList<double> spacings)
        {
            var coords = new double[spacings.Count + 1];
            coords[0] = origin;
            for (int i = 0; i < spacings.Count; i++)
            {
                coords[i + 1] = coords[i] + spacings[i];
            }
            return coords;
        }
    }
}
