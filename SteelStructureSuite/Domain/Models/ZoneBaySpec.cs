using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>
    /// 区域成套构件（平台 / 管廊 / 走道桥）单段逐跨规格定义（纯数据模型，零 AutoCAD 依赖）。
    /// 截面字段留空表示继承构件全局默认截面。
    /// </summary>
    public sealed class ZoneBaySpec
    {
        /// <summary>本段跨距 (mm)。</summary>
        public double BayLengthMm { get; set; }

        /// <summary>本段立柱截面（空=继承全局默认）。</summary>
        public string ColumnSection { get; set; } = string.Empty;

        /// <summary>本段主梁截面（空=继承全局默认）。</summary>
        public string BeamSection { get; set; } = string.Empty;

        /// <summary>本段次梁截面（空=继承全局默认）。</summary>
        public string SecondarySection { get; set; } = string.Empty;

        /// <summary>本段支撑截面（空=继承全局默认）。</summary>
        public string BraceSection { get; set; } = string.Empty;

        /// <summary>本段是否指定了至少一个自定义截面。</summary>
        public bool HasCustomSections =>
            !string.IsNullOrWhiteSpace(ColumnSection) ||
            !string.IsNullOrWhiteSpace(BeamSection) ||
            !string.IsNullOrWhiteSpace(SecondarySection) ||
            !string.IsNullOrWhiteSpace(BraceSection);

        public ZoneBaySpec Clone()
        {
            return new ZoneBaySpec
            {
                BayLengthMm = BayLengthMm,
                ColumnSection = ColumnSection ?? string.Empty,
                BeamSection = BeamSection ?? string.Empty,
                SecondarySection = SecondarySection ?? string.Empty,
                BraceSection = BraceSection ?? string.Empty
            };
        }
    }

    /// <summary>
    /// 区域成套构件逐段规格链（纯函数解析 / 序列化 / 比例缩放，零 AutoCAD 依赖）。
    /// 文本格式：分号分隔各段，每段内逗号分隔 5 个字段：跨距,柱,梁,次,撑（留空继承默认）。
    /// 示例：6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,
    /// </summary>
    public sealed class ZoneBayChain
    {
        public const int MaxBayCount = 20;

        public List<ZoneBaySpec> Bays { get; set; } = new List<ZoneBaySpec>();
        public int ErrorCount { get; set; }
        public List<string> Warnings { get; set; } = new List<string>();

        public bool HasBays => Bays != null && Bays.Count > 0;

        /// <summary>解析逐段规格文本。非法字段记为空并计数，不抛异常。</summary>
        public static ZoneBayChain Parse(string text)
        {
            var chain = new ZoneBayChain();
            if (string.IsNullOrWhiteSpace(text)) return chain;

            string[] rawSegments = text.Split(new[] { ';', '；', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int segIdx = 0; segIdx < rawSegments.Length; segIdx++)
            {
                string seg = rawSegments[segIdx].Trim();
                if (string.IsNullOrEmpty(seg)) continue;

                if (chain.Bays.Count >= MaxBayCount)
                {
                    chain.Warnings.Add($"分段数量超过上限 {MaxBayCount}，已截断多余分段。");
                    break;
                }

                string[] fields = seg.Split(new[] { ',', '，' });
                string lenToken = fields.Length > 0 ? fields[0].Trim() : string.Empty;
                if (!double.TryParse(lenToken, NumberStyles.Float, CultureInfo.InvariantCulture, out double bayLen) ||
                    double.IsNaN(bayLen) || double.IsInfinity(bayLen) || bayLen <= 0.0)
                {
                    chain.ErrorCount++;
                    chain.Warnings.Add($"第{segIdx + 1}段跨距 \"{lenToken}\" 无效，已跳过。");
                    continue;
                }

                if (fields.Length > 5)
                {
                    chain.ErrorCount++;
                    chain.Warnings.Add($"第{segIdx + 1}段包含超过 5 个字段，多余字段已忽略。");
                }

                chain.Bays.Add(new ZoneBaySpec
                {
                    BayLengthMm = bayLen,
                    ColumnSection = fields.Length > 1 ? fields[1].Trim() : string.Empty,
                    BeamSection = fields.Length > 2 ? fields[2].Trim() : string.Empty,
                    SecondarySection = fields.Length > 3 ? fields[3].Trim() : string.Empty,
                    BraceSection = fields.Length > 4 ? fields[4].Trim() : string.Empty
                });
            }

            return chain;
        }

        /// <summary>可逆序列化为 XData/模板文本（格式：跨距,柱,梁,次,撑;...）。</summary>
        public string Serialize()
        {
            if (Bays == null || Bays.Count == 0) return string.Empty;
            var segs = new List<string>(Bays.Count);
            foreach (ZoneBaySpec b in Bays)
            {
                if (b == null || b.BayLengthMm <= 0.0) continue;
                string lenStr = Math.Round(b.BayLengthMm, 1).ToString("0.#", CultureInfo.InvariantCulture);
                segs.Add(string.Join(",",
                    lenStr,
                    (b.ColumnSection ?? string.Empty).Trim(),
                    (b.BeamSection ?? string.Empty).Trim(),
                    (b.SecondarySection ?? string.Empty).Trim(),
                    (b.BraceSection ?? string.Empty).Trim()));
            }
            return string.Join(";", segs);
        }

        /// <summary>当各段跨距之和与总长偏差超过 1mm 时按比例缩放至 totalLength。</summary>
        public bool ScaleTo(double totalLength)
        {
            if (Bays == null || Bays.Count == 0 || totalLength <= 0.0) return false;
            double sum = 0.0;
            foreach (ZoneBaySpec b in Bays)
                sum += Math.Max(0.0, b.BayLengthMm);
            if (sum <= 1e-6 || Math.Abs(sum - totalLength) <= 1.0) return false;

            double scale = totalLength / sum;
            foreach (ZoneBaySpec b in Bays)
                b.BayLengthMm *= scale;
            Warnings.Add($"分段总长 {sum:0}mm 与目标总长 {totalLength:0}mm 偏差超过 1mm，已按比例缩放。");
            return true;
        }

        /// <summary>构建累计节点坐标数组（长度为 Bays.Count + 1，起点为 0）。</summary>
        public double[] BuildCumulativeCoords()
        {
            int count = Bays?.Count ?? 0;
            double[] coords = new double[count + 1];
            coords[0] = 0.0;
            for (int i = 0; i < count; i++)
                coords[i + 1] = coords[i] + Math.Max(1.0, Bays[i].BayLengthMm);
            return coords;
        }

        /// <summary>生成单行只读解析摘要，供属性面板实时提示。</summary>
        public string FormatSummary(string axisLabel)
        {
            if (Bays == null || Bays.Count == 0)
            {
                return ErrorCount > 0
                    ? $"{axisLabel}向解析失败 ({ErrorCount}处错误)，回退均分"
                    : "未设置（均分+全局截面）";
            }

            string lens = string.Join(", ", Bays.Select(b => Math.Round(b.BayLengthMm, 0).ToString("0", CultureInfo.InvariantCulture)));
            int customCount = Bays.Count(b => b.HasCustomSections);
            string summary = $"{Bays.Count}段 [{lens}]mm";
            if (customCount > 0) summary += $" | {customCount}段自定义截面";
            if (ErrorCount > 0) summary += $" | {ErrorCount}处格式警告";
            return summary;
        }
    }
}
