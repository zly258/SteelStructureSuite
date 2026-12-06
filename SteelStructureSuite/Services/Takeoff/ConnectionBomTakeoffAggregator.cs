using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>
    /// 从实体 STEEL_CONN XData 中解析出的单个深化节点汇总记录（纯 C#，零 AutoCAD/WPF 依赖）。
    /// </summary>
    public sealed class ConnectionXDataRecord
    {
        public string ConnectionId { get; set; } = string.Empty;
        public string ConnectionType { get; set; } = string.Empty;
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public string PlateGrade { get; set; } = string.Empty;
        public double PlateThicknessMm { get; set; }
        public double PlateWeightKg { get; set; }
        public string BoltSpec { get; set; } = string.Empty;
        public int BoltCount { get; set; }
        public double BoltWeightKg { get; set; }
        public double MaxEta { get; set; }
    }

    /// <summary>
    /// 深化节点钢板与螺栓/锚栓材料统计汇总结果，可直接并入 SS_BOM 明细表与 Excel 导出。
    /// </summary>
    public sealed class ConnectionBomSummary
    {
        public int TotalConnectionCount { get; set; }
        public double TotalPlateWeightKg { get; set; }
        public double TotalBoltWeightKg { get; set; }
        public List<MemberPartBillItem> PlateBillItems { get; set; } = new List<MemberPartBillItem>();
        public List<MemberPartBillItem> BoltBillItems { get; set; } = new List<MemberPartBillItem>();

        /// <summary>返回合并后的全部节点五金（钢板 + 螺栓/锚栓）清单。</summary>
        public List<MemberPartBillItem> GetAllBillItems()
        {
            var items = new List<MemberPartBillItem>(PlateBillItems.Count + BoltBillItems.Count);
            items.AddRange(PlateBillItems);
            items.AddRange(BoltBillItems);
            return items;
        }
    }

    /// <summary>
    /// 深化节点材料统计纯 C# 汇总核心（无 AutoCAD / WPF 依赖，可直接用于 .NET 8 单元测试与 SS_BOM 集成）。
    /// </summary>
    public static class ConnectionBomTakeoffAggregator
    {
        public const string XDataAppName = "STEEL_CONN";
        private const string DefaultPlateGrade = "Q355";
        private const string DefaultConnectionParentTag = "节点汇总";
        private const double SteelDensityKgPerM2PerMm = 7.85;

        private static readonly Regex BoltDimRegex = new Regex(
            @"[Mm]\s*(\d+)\s*[xX×\*]\s*(\d+)",
            RegexOptions.Compiled);

        private static readonly Regex BoltDiaOnlyRegex = new Regex(
            @"[Mm]\s*(\d+)",
            RegexOptions.Compiled);

        /// <summary>
        /// 从 STEEL_CONN XData 字符串列表安全解析出 <see cref="ConnectionXDataRecord"/>。
        /// 兼容 Connection3DSolidBuilder 写入的键值对格式（ConnectionId=...、ConnectionType=...、MainHandle=...、SecondaryHandle=...、MaxEta=...）
        /// 及扩展的板件/螺栓汇总字段。
        /// </summary>
        public static ConnectionXDataRecord ParseXDataTokens(IList<string> tokens)
        {
            if (tokens == null || tokens.Count == 0)
                return null;

            var record = new ConnectionXDataRecord();
            bool hasRecognizedField = false;
            bool hasExplicitEta = false;

            for (int i = 0; i < tokens.Count; i++)
            {
                string raw = tokens[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                string trimmed = raw.Trim();
                if (string.Equals(trimmed, XDataAppName, StringComparison.OrdinalIgnoreCase))
                    continue;

                int eqIndex = trimmed.IndexOf('=');
                if (eqIndex > 0)
                {
                    string key = trimmed.Substring(0, eqIndex).Trim();
                    string val = trimmed.Substring(eqIndex + 1).Trim();

                    if (EqualsAny(key, "ConnectionId", "ConnId", "Id"))
                    {
                        record.ConnectionId = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "ConnectionType", "ConnType", "Type"))
                    {
                        record.ConnectionType = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "MainHandle"))
                    {
                        record.MainHandle = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "SecondaryHandle"))
                    {
                        record.SecondaryHandle = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "PlateGrade", "Material", "SteelGrade"))
                    {
                        record.PlateGrade = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "PlateThicknessMm", "PlateThickness", "ThicknessMm"))
                    {
                        if (TryParseNonNegativeDouble(val, out double thickness))
                            record.PlateThicknessMm = thickness;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "PlateWeightKg", "PlateWeight"))
                    {
                        if (TryParseNonNegativeDouble(val, out double plateWt))
                            record.PlateWeightKg = plateWt;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "BoltSpec", "BoltSpecification"))
                    {
                        record.BoltSpec = val;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "BoltCount", "BoltQty", "BoltQuantity"))
                    {
                        if (TryParseNonNegativeInt(val, out int boltCount))
                            record.BoltCount = boltCount;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "BoltWeightKg", "BoltWeight"))
                    {
                        if (TryParseNonNegativeDouble(val, out double boltWt))
                            record.BoltWeightKg = boltWt;
                        hasRecognizedField = true;
                    }
                    else if (EqualsAny(key, "MaxEta", "Eta", "Utilization", "MaxUtilizationRatio"))
                    {
                        if (TryParseNonNegativeDouble(val, out double eta))
                        {
                            record.MaxEta = eta;
                            hasExplicitEta = true;
                        }
                        hasRecognizedField = true;
                    }
                }
                else if (!hasExplicitEta && TryParseNonNegativeDouble(trimmed, out double bareEta))
                {
                    // 兼容 Connection3DSolidBuilder 末尾直接写入的 ExtendedDataReal (MaxEta)
                    record.MaxEta = bareEta;
                }
            }

            if (!hasRecognizedField)
                return null;

            return record;
        }

        /// <summary>
        /// 从深化节点计算结果集合汇总钢板与螺栓/锚栓 BOM：
        /// 钢板按 (材质, 板厚) 汇总，螺栓/锚栓按 (规格, 等级, 长度) 汇总为标准 <see cref="MemberPartBillItem"/> 列表。
        /// </summary>
        public static ConnectionBomSummary AggregateFromPackages(IList<ConnectionCalculationResult> calcResults)
        {
            var summary = new ConnectionBomSummary();
            if (calcResults == null || calcResults.Count == 0)
                return summary;

            var validResults = calcResults.Where(r => r != null).ToList();
            if (validResults.Count == 0)
                return summary;

            summary.TotalConnectionCount = validResults.Count;

            var plateEntries = new List<PlateEntry>();
            var boltEntries = new List<BoltEntry>();

            foreach (var calc in validResults)
            {
                if (calc.PlateParts != null)
                {
                    foreach (var part in calc.PlateParts)
                    {
                        if (part == null) continue;
                        int qty = Math.Max(1, part.Quantity);
                        double thickness = Math.Round(Math.Max(0.0, part.ThicknessMm), 1);
                        string grade = NormalizeSteelGrade(part.SteelGrade.ToString());
                        double weightKg = ResolvePlateWeightKg(part, qty);
                        double surfaceAreaM2 = ResolvePlateSurfaceAreaM2(part, qty, thickness, weightKg);

                        if (weightKg <= 0.0 && thickness <= 0.0) continue;

                        plateEntries.Add(new PlateEntry
                        {
                            Material = grade,
                            ThicknessMm = thickness,
                            Count = qty,
                            WeightKg = weightKg,
                            SurfaceAreaM2 = surfaceAreaM2
                        });
                    }
                }

                if (calc.BoltBillItems != null)
                {
                    foreach (var bolt in calc.BoltBillItems)
                    {
                        if (bolt == null) continue;
                        int qty = Math.Max(0, bolt.Quantity);
                        double weightKg = bolt.TotalWeightKg > 0.0
                            ? bolt.TotalWeightKg
                            : Math.Max(0.0, bolt.UnitWeightKg) * qty;

                        if (qty <= 0 && weightKg <= 0.0) continue;

                        string gradeDisplay = FormatBoltGrade(bolt.Grade);
                        bool isAnchor = IsAnchorBoltGrade(bolt.Grade) || ContainsAnchorKeyword(bolt.Specification);
                        int lengthMm = Math.Max(0, bolt.LengthMm);
                        string specDisplay = ResolveBoltSpecDisplay(bolt);

                        boltEntries.Add(new BoltEntry
                        {
                            Specification = specDisplay,
                            Grade = gradeDisplay,
                            LengthMm = lengthMm,
                            IsAnchor = isAnchor,
                            Count = qty,
                            WeightKg = weightKg
                        });
                    }
                }
            }

            PopulateSummaryItems(summary, plateEntries, boltEntries);
            return summary;
        }

        /// <summary>
        /// 从 STEEL_CONN XData 记录列表汇总钢板与螺栓/锚栓 BOM（自动按 ConnectionId 去重）：
        /// 钢板按 (材质, 板厚) 汇总，螺栓/锚栓按 (规格, 等级, 长度) 汇总为标准 <see cref="MemberPartBillItem"/> 列表。
        /// </summary>
        public static ConnectionBomSummary AggregateFromXDataRecords(IList<ConnectionXDataRecord> records)
        {
            var summary = new ConnectionBomSummary();
            if (records == null || records.Count == 0)
                return summary;

            var deduplicated = DeduplicateRecords(records);
            if (deduplicated.Count == 0)
                return summary;

            summary.TotalConnectionCount = deduplicated.Count;

            var plateEntries = new List<PlateEntry>();
            var boltEntries = new List<BoltEntry>();

            foreach (var rec in deduplicated)
            {
                if (rec.PlateWeightKg > 0.0 || rec.PlateThicknessMm > 0.0)
                {
                    double thickness = Math.Round(Math.Max(0.0, rec.PlateThicknessMm), 1);
                    double weightKg = Math.Max(0.0, rec.PlateWeightKg);
                    string grade = NormalizeSteelGrade(rec.PlateGrade);
                    double surfaceAreaM2 = thickness > 0.0 && weightKg > 0.0
                        ? 2.0 * weightKg / (SteelDensityKgPerM2PerMm * thickness)
                        : 0.0;

                    plateEntries.Add(new PlateEntry
                    {
                        Material = grade,
                        ThicknessMm = thickness,
                        Count = 1,
                        WeightKg = weightKg,
                        SurfaceAreaM2 = surfaceAreaM2
                    });
                }

                if (rec.BoltCount > 0 || rec.BoltWeightKg > 0.0)
                {
                    ParseBoltSpec(
                        rec.BoltSpec,
                        out string specDisplay,
                        out string gradeDisplay,
                        out int lengthMm,
                        out bool isAnchor);

                    boltEntries.Add(new BoltEntry
                    {
                        Specification = specDisplay,
                        Grade = gradeDisplay,
                        LengthMm = lengthMm,
                        IsAnchor = isAnchor,
                        Count = Math.Max(0, rec.BoltCount),
                        WeightKg = Math.Max(0.0, rec.BoltWeightKg)
                    });
                }
            }

            PopulateSummaryItems(summary, plateEntries, boltEntries);
            return summary;
        }

        private static List<ConnectionXDataRecord> DeduplicateRecords(IList<ConnectionXDataRecord> records)
        {
            var result = new List<ConnectionXDataRecord>();
            var indexByConnId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var rec in records)
            {
                if (rec == null) continue;
                string connId = (rec.ConnectionId ?? string.Empty).Trim();

                if (string.IsNullOrEmpty(connId))
                {
                    result.Add(rec);
                    continue;
                }

                if (!indexByConnId.TryGetValue(connId, out int existingIndex))
                {
                    indexByConnId[connId] = result.Count;
                    result.Add(rec);
                }
                else
                {
                    // 若同一 ConnectionId 的后续实体携带了更完整的硬件汇总信息，则优先保留信息更丰富者
                    if (GetRichnessScore(rec) > GetRichnessScore(result[existingIndex]))
                    {
                        result[existingIndex] = rec;
                    }
                }
            }

            return result;
        }

        private static int GetRichnessScore(ConnectionXDataRecord rec)
        {
            int score = 0;
            if (!string.IsNullOrWhiteSpace(rec.PlateGrade)) score++;
            if (rec.PlateThicknessMm > 0.0) score++;
            if (rec.PlateWeightKg > 0.0) score += 2;
            if (!string.IsNullOrWhiteSpace(rec.BoltSpec)) score++;
            if (rec.BoltCount > 0) score += 2;
            if (rec.BoltWeightKg > 0.0) score += 2;
            return score;
        }

        private static void PopulateSummaryItems(
            ConnectionBomSummary summary,
            List<PlateEntry> plateEntries,
            List<BoltEntry> boltEntries)
        {
            int partNo = 1;

            var plateGroups = plateEntries
                .GroupBy(e => new { e.Material, e.ThicknessMm })
                .OrderBy(g => g.Key.Material, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.ThicknessMm)
                .ToList();

            foreach (var g in plateGroups)
            {
                string sectionName = g.Key.ThicknessMm > 0.0
                    ? $"PL{g.Key.ThicknessMm.ToString("0.#", CultureInfo.InvariantCulture)}"
                    : "PL节点板";

                summary.PlateBillItems.Add(new MemberPartBillItem
                {
                    ParentTag = DefaultConnectionParentTag,
                    PartNo = partNo++,
                    PartRole = "节点钢板",
                    SectionName = sectionName,
                    ShapeTypeName = "钢板",
                    Material = g.Key.Material,
                    Count = g.Sum(x => x.Count),
                    SingleLengthMm = 0.0,
                    UnitWeightKgPerM = 0.0,
                    TotalWeightKg = Math.Round(g.Sum(x => x.WeightKg), 2),
                    TotalSurfaceAreaM2 = Math.Round(g.Sum(x => x.SurfaceAreaM2), 2),
                    TotalVolumeM3 = 0.0
                });
            }

            var boltGroups = boltEntries
                .GroupBy(e => new { e.Specification, e.Grade, e.LengthMm, e.IsAnchor })
                .OrderBy(g => g.Key.IsAnchor ? 1 : 0)
                .ThenBy(g => g.Key.Specification, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Grade, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.LengthMm)
                .ToList();

            foreach (var g in boltGroups)
            {
                summary.BoltBillItems.Add(new MemberPartBillItem
                {
                    ParentTag = DefaultConnectionParentTag,
                    PartNo = partNo++,
                    PartRole = g.Key.IsAnchor ? "节点锚栓" : "节点高强螺栓",
                    SectionName = g.Key.Specification,
                    ShapeTypeName = g.Key.IsAnchor ? "地脚螺栓" : "高强螺栓",
                    Material = g.Key.Grade,
                    Count = g.Sum(x => x.Count),
                    SingleLengthMm = g.Key.LengthMm,
                    UnitWeightKgPerM = 0.0,
                    TotalWeightKg = Math.Round(g.Sum(x => x.WeightKg), 2),
                    TotalSurfaceAreaM2 = 0.0,
                    TotalVolumeM3 = 0.0
                });
            }

            summary.TotalPlateWeightKg = Math.Round(summary.PlateBillItems.Sum(x => x.TotalWeightKg), 2);
            summary.TotalBoltWeightKg = Math.Round(summary.BoltBillItems.Sum(x => x.TotalWeightKg), 2);
        }

        private static double ResolvePlateWeightKg(ConnectionPlatePart part, int qty)
        {
            if (part.GrossWeightKg > 0.0) return part.GrossWeightKg;
            if (part.NetWeightKg > 0.0) return part.NetWeightKg;
            if (part.ThicknessMm > 0.0 && part.WidthMm > 0.0 && part.LengthMm > 0.0)
                return part.ThicknessMm * part.WidthMm * part.LengthMm * 7.85e-6 * qty;
            return 0.0;
        }

        private static double ResolvePlateSurfaceAreaM2(ConnectionPlatePart part, int qty, double thicknessMm, double weightKg)
        {
            if (part.NetAreaMm2 > 0.0)
                return 2.0 * part.NetAreaMm2 * qty / 1e6;
            if (part.WidthMm > 0.0 && part.LengthMm > 0.0)
                return 2.0 * part.WidthMm * part.LengthMm * qty / 1e6;
            if (thicknessMm > 0.0 && weightKg > 0.0)
                return 2.0 * weightKg / (SteelDensityKgPerM2PerMm * thicknessMm);
            return 0.0;
        }

        private static string ResolveBoltSpecDisplay(ConnectionBoltBillItem bolt)
        {
            if (bolt.DiameterMm > 0 && bolt.LengthMm > 0)
            {
                string prefix = IsAnchorBoltGrade(bolt.Grade) || ContainsAnchorKeyword(bolt.Specification)
                    ? "锚栓 "
                    : string.Empty;
                return $"{prefix}M{bolt.DiameterMm}x{bolt.LengthMm}";
            }

            if (!string.IsNullOrWhiteSpace(bolt.Specification))
                return bolt.Specification.Trim();

            return bolt.DiameterMm > 0 ? $"M{bolt.DiameterMm}" : "M20";
        }

        private static void ParseBoltSpec(
            string rawSpec,
            out string specDisplay,
            out string gradeDisplay,
            out int lengthMm,
            out bool isAnchor)
        {
            string text = (rawSpec ?? string.Empty).Trim();
            isAnchor = ContainsAnchorKeyword(text);
            lengthMm = 0;

            gradeDisplay = ExtractBoltGradeFromSpec(text, isAnchor);

            Match dimMatch = BoltDimRegex.Match(text);
            if (dimMatch.Success &&
                int.TryParse(dimMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dia) &&
                int.TryParse(dimMatch.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int len))
            {
                lengthMm = len;
                specDisplay = isAnchor ? $"锚栓 M{dia}x{len}" : $"M{dia}x{len}";
                return;
            }

            Match diaMatch = BoltDiaOnlyRegex.Match(text);
            if (diaMatch.Success &&
                int.TryParse(diaMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int diaOnly))
            {
                specDisplay = isAnchor ? $"锚栓 M{diaOnly}" : $"M{diaOnly}";
                return;
            }

            specDisplay = string.IsNullOrEmpty(text)
                ? (isAnchor ? "节点锚栓" : "节点螺栓")
                : text;
        }

        private static string ExtractBoltGradeFromSpec(string text, bool isAnchor)
        {
            if (string.IsNullOrWhiteSpace(text))
                return isAnchor ? "Q355" : "10.9S";

            if (text.IndexOf("10.9S", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Grade10_9S", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("10.9", StringComparison.OrdinalIgnoreCase) >= 0)
                return "10.9S";

            if (text.IndexOf("8.8S", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Grade8_8S", StringComparison.OrdinalIgnoreCase) >= 0)
                return "8.8S";

            if (text.IndexOf("Grade8_8", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("8.8", StringComparison.OrdinalIgnoreCase) >= 0)
                return "8.8级";

            if (text.IndexOf("Grade4_8", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("4.8", StringComparison.OrdinalIgnoreCase) >= 0)
                return "4.8级";

            if (text.IndexOf("Grade4_6", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("4.6", StringComparison.OrdinalIgnoreCase) >= 0)
                return "4.6级";

            if (text.IndexOf("AnchorQ235", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Q235", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Q235";

            if (text.IndexOf("AnchorQ355", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Q355", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Q355";

            return isAnchor ? "Q355" : "10.9S";
        }

        private static string FormatBoltGrade(BoltGrade grade)
        {
            switch (grade)
            {
                case BoltGrade.Grade10_9S: return "10.9S";
                case BoltGrade.Grade8_8S: return "8.8S";
                case BoltGrade.Grade4_6: return "4.6级";
                case BoltGrade.Grade4_8: return "4.8级";
                case BoltGrade.Grade8_8: return "8.8级";
                case BoltGrade.AnchorQ235: return "Q235";
                case BoltGrade.AnchorQ355: return "Q355";
                default: return grade.ToString();
            }
        }

        private static bool IsAnchorBoltGrade(BoltGrade grade)
        {
            return grade == BoltGrade.AnchorQ235 || grade == BoltGrade.AnchorQ355;
        }

        private static bool ContainsAnchorKeyword(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return text.IndexOf("锚栓", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("Anchor", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string NormalizeSteelGrade(string rawGrade)
        {
            if (string.IsNullOrWhiteSpace(rawGrade))
                return DefaultPlateGrade;
            return rawGrade.Trim().ToUpperInvariant();
        }

        private static bool EqualsAny(string key, params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (string.Equals(key, candidates[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool TryParseNonNegativeDouble(string raw, out double value)
        {
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) &&
                !double.IsNaN(parsed) &&
                !double.IsInfinity(parsed))
            {
                value = Math.Max(0.0, parsed);
                return true;
            }
            value = 0.0;
            return false;
        }

        private static bool TryParseNonNegativeInt(string raw, out int value)
        {
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                value = Math.Max(0, parsed);
                return true;
            }
            value = 0;
            return false;
        }

        private sealed class PlateEntry
        {
            public string Material { get; set; }
            public double ThicknessMm { get; set; }
            public int Count { get; set; }
            public double WeightKg { get; set; }
            public double SurfaceAreaM2 { get; set; }
        }

        private sealed class BoltEntry
        {
            public string Specification { get; set; }
            public string Grade { get; set; }
            public int LengthMm { get; set; }
            public bool IsAnchor { get; set; }
            public int Count { get; set; }
            public double WeightKg { get; set; }
        }
    }
}
