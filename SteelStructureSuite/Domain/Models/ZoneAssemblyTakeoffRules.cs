using System;
using System.Collections.Generic;
using System.Globalization;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>区域成套算量单条型钢构件汇总行（纯数据模型，零 CAD 依赖）。</summary>
    public sealed class ZoneTakeoffMemberLine
    {
        public string PartRole { get; set; } = string.Empty;
        public SectionProfile Profile { get; set; }
        public int Count { get; set; }
        public double SingleLengthMm { get; set; }
    }

    /// <summary>区域成套算量单条钢板构件汇总行（纯数据模型，零 CAD 依赖）。</summary>
    public sealed class ZoneTakeoffPlateLine
    {
        public string PartRole { get; set; } = string.Empty;
        public double ThicknessMm { get; set; }
        public double WidthMm { get; set; }
        public double LengthMm { get; set; }
        public int Count { get; set; }
    }

    /// <summary>区域成套（平台 / 管廊 / 走道桥）主体结构算量结果（纯领域输出，零 CAD 依赖）。</summary>
    public sealed class ZoneAssemblyTakeoffResult
    {
        public List<ZoneTakeoffMemberLine> Members { get; } = new List<ZoneTakeoffMemberLine>();
        public List<ZoneTakeoffPlateLine> Plates { get; } = new List<ZoneTakeoffPlateLine>();
        public List<string> Warnings { get; } = new List<string>();
        public int BaysX { get; set; }
        public int BaysY { get; set; }
        public int ActualTierCount { get; set; }
        public double EffectiveTierGapMm { get; set; }
        public bool TierFellBackToAuto { get; set; }
    }

    /// <summary>
    /// 区域成套构件（平台 / 管廊 / 走道桥）共享纯领域规则：
    /// 布局解析、管廊层数与底梁净空判据、支撑模式归一化以及主体结构算量分组汇总。
    /// 三维建模 (<c>ZoneAssemblyBuilder</c>) 与材料算量 (<c>SteelStructureBuilder</c>) 共同复用本类，
    /// 保证建模几何与 BOM 统计口径严格一致，同时支持零 CAD 宿主的无头单元测试。
    /// </summary>
    public static class ZoneAssemblyTakeoffRules
    {
        /// <summary>管廊最底层梁顶最小允许标高 (mm)，与手动/自动层数准入下限保持一致。</summary>
        public const double RackMinTierTopElevationMm = 1200.0;

        /// <summary>浮点标高比较容差 (mm)，避免均分除不尽导致的边界误判。</summary>
        public const double RackElevationToleranceMm = 1e-6;

        /// <summary>解析截面覆盖名称；为空或未找到时回退全局默认截面。</summary>
        public static SectionProfile ResolveSection(string overrideName, SectionProfile fallback)
        {
            if (string.IsNullOrWhiteSpace(overrideName)) return fallback;
            return SectionCatalogService.TryFindByName(overrideName.Trim()) ?? fallback;
        }

        /// <summary>
        /// 归一化管廊支撑布置模式：
        /// <see cref="RackBraceMode.EndBayOnly"/> 历史上与默认 <see cref="RackBraceMode.Both"/> 几何语义完全一致
        /// （均为两端跨双侧 X 型柱间支撑），此处显式将其作为 <see cref="RackBraceMode.Both"/> 的兼容别名归一化，
        /// 不改变默认 <see cref="RackBraceMode.Both"/> 的既有几何行为，同时保证建模与算量语义一致。
        /// </summary>
        public static RackBraceMode NormalizeRackBraceMode(RackBraceMode mode)
        {
            return mode == RackBraceMode.EndBayOnly ? RackBraceMode.Both : mode;
        }

        /// <summary>解析管廊自定义分段跨距（逗号/分号/空格分隔正数）。与总长偏差 &gt;1mm 时按比例缩放。</summary>
        public static List<double> ParseRackBaySpacings(string text, double totalLength, out bool wasScaled)
        {
            wasScaled = false;
            var raw = new List<double>();
            if (string.IsNullOrWhiteSpace(text)) return raw;
            string[] tokens = text.Split(new[] { ',', '，', ';', '；', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                if (double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) &&
                    !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0)
                {
                    raw.Add(v);
                }
            }
            if (raw.Count == 0) return raw;
            if (raw.Count > ZoneBayChain.MaxBayCount) raw.RemoveRange(ZoneBayChain.MaxBayCount, raw.Count - ZoneBayChain.MaxBayCount);

            double sum = 0.0;
            foreach (double v in raw) sum += v;
            if (totalLength > 1500.0 && Math.Abs(sum - totalLength) > 1.0 && sum > 1e-6)
            {
                double scale = totalLength / sum;
                for (int i = 0; i < raw.Count; i++)
                    raw[i] *= scale;
                wasScaled = true;
            }
            return raw;
        }

        /// <summary>
        /// 通用分段布局解析：
        /// 1) chainText 有值 → ZoneBayChain 逐段解析并按比例缩放至 totalLength；
        /// 2) 否则若 legacySpacingsText 有值 → 仅自定义跨距（截面继承默认）；
        /// 3) 否则 → 按 defaultBays 均分。
        /// </summary>
        public static List<ZoneBaySpec> ResolveBayLayout(
            double totalLength,
            int defaultBays,
            string chainText,
            string legacySpacingsText,
            out List<ZoneBaySpec> bays,
            out List<string> warnings)
        {
            warnings = new List<string>();
            bays = new List<ZoneBaySpec>();
            double safeTotal = Math.Max(1.0, totalLength);
            int safeBays = Math.Max(1, Math.Min(ZoneBayChain.MaxBayCount, defaultBays));

            if (!string.IsNullOrWhiteSpace(chainText))
            {
                ZoneBayChain chain = ZoneBayChain.Parse(chainText);
                if (chain.HasBays)
                {
                    chain.ScaleTo(safeTotal);
                    bays = chain.Bays;
                    warnings.AddRange(chain.Warnings);
                    return bays;
                }
                warnings.AddRange(chain.Warnings);
            }

            if (!string.IsNullOrWhiteSpace(legacySpacingsText))
            {
                List<double> legacy = ParseRackBaySpacings(legacySpacingsText, safeTotal, out bool scaled);
                if (legacy.Count > 0)
                {
                    foreach (double len in legacy)
                        bays.Add(new ZoneBaySpec { BayLengthMm = len });
                    if (scaled)
                        warnings.Add($"自定义跨距之和与总长 {safeTotal:0}mm 偏差超过 1mm，已按比例缩放。");
                    return bays;
                }
            }

            double pitch = safeTotal / safeBays;
            for (int i = 0; i < safeBays; i++)
                bays.Add(new ZoneBaySpec { BayLengthMm = pitch });
            return bays;
        }

        /// <summary>构建累计节点坐标数组（长度为 bays.Count + 1，起点为 0）。</summary>
        public static double[] BuildCumulativeCoords(IReadOnlyList<ZoneBaySpec> bays)
        {
            int count = bays?.Count ?? 0;
            double[] coords = new double[count + 1];
            coords[0] = 0.0;
            for (int i = 0; i < count; i++)
                coords[i + 1] = coords[i] + Math.Max(1.0, bays[i].BayLengthMm);
            return coords;
        }

        /// <summary>
        /// 管廊纵向逐跨布局统一解析（三维与算量共用）：
        /// 1) 优先 <paramref name="zoneBaysXText"/>（逐跨跨距 + 柱/梁/支撑截面）；
        /// 2) 其次 <paramref name="preParsedSpacings"/> 或 <paramref name="rackBaySpacingsText"/>（仅自定义跨距）；
        /// 3) 最后按 <paramref name="bayCount"/> 均分（单跨不小于 1800mm，总长 &lt;= 1500mm 时默认每跨 4000mm）。
        /// </summary>
        public static List<ZoneBaySpec> ResolvePipeRackBayLayout(
            double totalLength,
            int bayCount,
            string zoneBaysXText,
            string rackBaySpacingsText,
            IReadOnlyList<double> preParsedSpacings,
            out List<string> warnings)
        {
            warnings = new List<string>();
            int safeBayCount = Math.Max(1, Math.Min(ZoneBayChain.MaxBayCount, bayCount));

            if (!string.IsNullOrWhiteSpace(zoneBaysXText))
            {
                double targetLen = totalLength > 1500.0 ? totalLength : 4000.0 * safeBayCount;
                ResolveBayLayout(targetLen, safeBayCount, zoneBaysXText, rackBaySpacingsText, out List<ZoneBaySpec> parsed, out List<string> w);
                warnings.AddRange(w);
                return parsed;
            }

            IReadOnlyList<double> spacings = preParsedSpacings;
            if ((spacings == null || spacings.Count == 0) && !string.IsNullOrWhiteSpace(rackBaySpacingsText))
            {
                List<double> legacy = ParseRackBaySpacings(rackBaySpacingsText, totalLength, out bool scaled);
                if (scaled)
                    warnings.Add($"自定义跨距之和与总长 {totalLength:0}mm 偏差超过 1mm，已按比例缩放。");
                spacings = legacy;
            }

            if (spacings != null && spacings.Count > 0)
            {
                int count = Math.Min(ZoneBayChain.MaxBayCount, spacings.Count);
                var result = new List<ZoneBaySpec>(count);
                for (int i = 0; i < count; i++)
                    result.Add(new ZoneBaySpec { BayLengthMm = Math.Max(1.0, spacings[i]) });
                return result;
            }

            double bayPitch = Math.Max(1800.0, totalLength > 1500.0 ? totalLength / safeBayCount : 4000.0);
            var uniform = new List<ZoneBaySpec>(safeBayCount);
            for (int i = 0; i < safeBayCount; i++)
                uniform.Add(new ZoneBaySpec { BayLengthMm = bayPitch });
            return uniform;
        }

        /// <summary>计算管廊实际层数与层高；手动层数 2~6 均分总高，若层高 &lt;1200mm 则回退自动。</summary>
        public static int ResolveRackTiers(
            double topH,
            double tierGap,
            int requestedTierCount,
            out double effectiveGap,
            out bool fellBackToAuto)
        {
            fellBackToAuto = false;
            topH = Math.Max(topH, 2400.0);
            if (requestedTierCount > 0)
            {
                int manualTiers = Math.Min(6, Math.Max(2, requestedTierCount));
                double manualGap = topH / manualTiers;
                if (manualGap + RackElevationToleranceMm >= RackMinTierTopElevationMm)
                {
                    effectiveGap = manualGap;
                    return manualTiers;
                }
                fellBackToAuto = true;
            }

            effectiveGap = tierGap > 800.0 && tierGap < topH * 0.75 ? tierGap : topH * 0.42;
            return Math.Max(2, Math.Min(4, (int)Math.Floor((topH - RackMinTierTopElevationMm + RackElevationToleranceMm) / effectiveGap) + 1));
        }

        /// <summary>
        /// 计算管廊实际生成的各层梁中心标高列表（从顶层向下排列）。
        /// 统一以各层梁顶标高 <c>tierTopZ = topH - t * gap &gt;= 1200mm</c> 作为底层净空判据，
        /// 与 <see cref="ResolveRackTiers"/> 的准入条件严格一致，杜绝边界高度（如 2400/2、3600/3、4800/4、6000/5）静默少建一层。
        /// </summary>
        public static List<double> ResolveRackTierBeamCenterElevations(
            double topH,
            double tierGap,
            int requestedTierCount,
            double beamHeightMm,
            out double effectiveGap,
            out bool fellBackToAuto)
        {
            double safeTopH = Math.Max(topH, 2400.0);
            double safeBeamH = Math.Max(0.0, beamHeightMm);
            int tiers = ResolveRackTiers(safeTopH, tierGap, requestedTierCount, out effectiveGap, out fellBackToAuto);

            var centerZs = new List<double>(tiers);
            for (int t = 0; t < tiers; t++)
            {
                double tierTopZ = safeTopH - t * effectiveGap;
                if (tierTopZ + RackElevationToleranceMm < RackMinTierTopElevationMm)
                    break;
                centerZs.Add(tierTopZ - safeBeamH * 0.5);
            }
            return centerZs;
        }

        /// <summary>计算管廊成套主体结构算量（与 <c>ZoneAssemblyBuilder.BuildPipeRackAssembly</c> 保持严格一致）。</summary>
        public static ZoneAssemblyTakeoffResult BuildPipeRackTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double rackWidth,
            double totalLength,
            double topH,
            double tierGap,
            int bayCount,
            string zoneBaysXText,
            string rackBaySpacingsText,
            int rackTierCount,
            RackBraceMode braceMode)
        {
            var result = new ZoneAssemblyTakeoffResult();
            int safeBayCount = Math.Max(2, bayCount);
            List<ZoneBaySpec> xBays = ResolvePipeRackBayLayout(
                totalLength, safeBayCount, zoneBaysXText, rackBaySpacingsText, null, out List<string> layoutWarnings);
            result.Warnings.AddRange(layoutWarnings);

            int bays = xBays.Count;
            result.BaysX = bays;
            result.BaysY = 1;

            double totalX = 0.0;
            bool hasCustomBeam = false;
            for (int i = 0; i < bays; i++)
            {
                totalX += Math.Max(1.0, xBays[i].BayLengthMm);
                if (!string.IsNullOrWhiteSpace(xBays[i].BeamSection))
                    hasCustomBeam = true;
            }

            double safeRackWidth = Math.Max(rackWidth, 400.0);
            double safeTopH = Math.Max(topH, 2400.0);
            List<double> tierCenterZs = ResolveRackTierBeamCenterElevations(
                safeTopH, tierGap, rackTierCount, beam.H, out double gap, out bool fellBackToAuto);
            result.ActualTierCount = tierCenterZs.Count;
            result.EffectiveTierGapMm = gap;
            result.TierFellBackToAuto = fellBackToAuto;

            double colTop = Math.Max(500.0, safeTopH - beam.H);

            // 1) 立柱与柱脚底板（按逐跨 ColumnSection 分组汇总）
            var colGroups = new List<SectionCountBucket>();
            var colIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i <= bays; i++)
            {
                SectionProfile curCol = ResolveSection(xBays[Math.Min(i, bays - 1)].ColumnSection, col);
                AccumulateSectionCount(colGroups, colIndex, curCol, 2);
            }
            foreach (SectionCountBucket g in colGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "管廊立柱",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = colTop
                });
                result.Plates.Add(new ZoneTakeoffPlateLine
                {
                    PartRole = "柱脚底板",
                    ThicknessMm = 22.0,
                    WidthMm = g.Profile.H + 140.0,
                    LengthMm = g.Profile.B + 140.0,
                    Count = g.Count
                });
            }

            // 2) 各层横梁与纵梁（按逐跨 BeamSection 分组汇总）
            var transGroups = new List<SectionCountBucket>();
            var transIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i <= bays; i++)
            {
                SectionProfile curBeam = ResolveSection(xBays[Math.Min(i, bays - 1)].BeamSection, beam);
                AccumulateSectionCount(transGroups, transIndex, curBeam, 1);
            }

            var longGroups = new List<SectionLengthBucket>();
            var longIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (!hasCustomBeam)
            {
                longGroups.Add(new SectionLengthBucket(beam, 2, totalX));
            }
            else
            {
                for (int i = 0; i < bays; i++)
                {
                    SectionProfile curLongBeam = ResolveSection(xBays[i].BeamSection, beam);
                    double segLen = Math.Max(1.0, xBays[i].BayLengthMm);
                    AccumulateSectionLength(longGroups, longIndex, curLongBeam, 2, segLen);
                }
            }

            for (int t = 0; t < tierCenterZs.Count; t++)
            {
                string transRole = $"第{t + 1}层横梁";
                foreach (SectionCountBucket g in transGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = transRole,
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = safeRackWidth
                    });
                }

                string longRole = $"第{t + 1}层纵梁";
                foreach (SectionLengthBucket g in longGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = longRole,
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = g.LengthMm
                    });
                }
            }

            // 3) 端跨纵向柱间支撑（支持逐跨 BraceSection，EndBayOnly 归一化为 Both）
            RackBraceMode normalizedBraceMode = NormalizeRackBraceMode(braceMode);
            if (normalizedBraceMode != RackBraceMode.None)
            {
                int sides = normalizedBraceMode == RackBraceMode.OneSide ? 1 : 2;
                double braceDz = Math.Max(500.0, colTop - 250.0);
                var braceGroups = new List<SectionLengthBucket>();
                var braceIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < bays; i++)
                {
                    if (i != 0 && i != bays - 1) continue;
                    SectionProfile curBrace = ResolveSection(xBays[i].BraceSection, brace);
                    double segLen = Math.Max(1.0, xBays[i].BayLengthMm);
                    double diagLen = Math.Sqrt(segLen * segLen + braceDz * braceDz);
                    AccumulateSectionLength(braceGroups, braceIndex, curBrace, sides * 2, diagLen);
                }
                foreach (SectionLengthBucket g in braceGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = "柱间支撑",
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = g.LengthMm
                    });
                }
            }

            return result;
        }

        /// <summary>计算钢平台成套主体结构算量（立柱、柱脚、柱间支撑、主梁、次梁、花纹钢板）。</summary>
        public static ZoneAssemblyTakeoffResult BuildPlatformStructuralTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double span,
            double len,
            double h,
            int bayCount,
            string zoneBaysXText,
            string zoneBaysYText)
        {
            var result = new ZoneAssemblyTakeoffResult();
            double pSpan = Math.Max(span, 1800.0);
            double pLen = Math.Max(len, 1500.0);
            double pH = Math.Max(h, 1200.0);
            int rawBays = Math.Max(2, bayCount);
            int maxBaysX = Math.Max(1, (int)Math.Floor(pSpan / 2200.0));
            int maxBaysY = Math.Max(1, (int)Math.Floor(pLen / 2200.0));
            int defaultBaysX = Math.Max(1, Math.Min(Math.Min(6, rawBays), maxBaysX));
            int defaultBaysY = Math.Max(1, Math.Min(Math.Min(4, Math.Max(1, rawBays - 1)), maxBaysY));

            ResolveBayLayout(pSpan, defaultBaysX, zoneBaysXText, null, out List<ZoneBaySpec> platXBays, out List<string> xWarn);
            ResolveBayLayout(pLen, defaultBaysY, zoneBaysYText, null, out List<ZoneBaySpec> platYBays, out List<string> yWarn);
            result.Warnings.AddRange(xWarn);
            result.Warnings.AddRange(yWarn);

            int baysX = platXBays.Count;
            int baysY = platYBays.Count;
            result.BaysX = baysX;
            result.BaysY = baysY;

            double colTop = Math.Max(300.0, pH - beam.H);

            // 1) 立柱与柱脚底板（按 X 向逐跨 ColumnSection 分组汇总）
            var colGroups = new List<SectionCountBucket>();
            var colIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int ix = 0; ix <= baysX; ix++)
            {
                SectionProfile curCol = ResolveSection(platXBays[Math.Min(ix, baysX - 1)].ColumnSection, col);
                AccumulateSectionCount(colGroups, colIndex, curCol, baysY + 1);
            }
            foreach (SectionCountBucket g in colGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "平台立柱",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = colTop
                });
                result.Plates.Add(new ZoneTakeoffPlateLine
                {
                    PartRole = "柱脚底板",
                    ThicknessMm = 20.0,
                    WidthMm = g.Profile.H + 100.0,
                    LengthMm = g.Profile.B + 100.0,
                    Count = g.Count
                });
            }

            // 2) 柱间支撑（与三维一致：两侧 X 端取 Y 首跨实际跨距与 BraceSection，Y=0 侧取 X 首跨实际跨距与 BraceSection）
            double braceZ0 = Math.Min(150.0, colTop * 0.08);
            double braceZ1 = Math.Max(braceZ0 + 300.0, colTop - 80.0);
            double braceDz = braceZ1 - braceZ0;
            double firstBayD = Math.Max(1.0, platYBays[0].BayLengthMm);
            double firstBayW = Math.Max(1.0, platXBays[0].BayLengthMm);
            SectionProfile yFirstBrace = ResolveSection(platYBays[0].BraceSection, brace);
            SectionProfile xFirstBrace = ResolveSection(platXBays[0].BraceSection, brace);
            double diagY = Math.Sqrt(firstBayD * firstBayD + braceDz * braceDz);
            double diagX = Math.Sqrt(firstBayW * firstBayW + braceDz * braceDz);
            result.Members.Add(new ZoneTakeoffMemberLine
            {
                PartRole = "柱间支撑",
                Profile = yFirstBrace,
                Count = 4,
                SingleLengthMm = diagY
            });
            result.Members.Add(new ZoneTakeoffMemberLine
            {
                PartRole = "柱间支撑",
                Profile = xFirstBrace,
                Count = 2,
                SingleLengthMm = diagX
            });

            // 3) 平台主梁（X 向与 Y 向按实际逐段跨距与 BeamSection 分组汇总）
            bool hasCustomXBeam = false;
            foreach (ZoneBaySpec b in platXBays)
            {
                if (!string.IsNullOrWhiteSpace(b.BeamSection)) { hasCustomXBeam = true; break; }
            }
            if (!hasCustomXBeam)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "平台主梁",
                    Profile = beam,
                    Count = baysY + 1,
                    SingleLengthMm = pSpan
                });
            }
            else
            {
                var xBeamGroups = new List<SectionLengthBucket>();
                var xBeamIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int ix = 0; ix < baysX; ix++)
                {
                    SectionProfile curBeam = ResolveSection(platXBays[ix].BeamSection, beam);
                    double segLen = Math.Max(1.0, platXBays[ix].BayLengthMm);
                    AccumulateSectionLength(xBeamGroups, xBeamIndex, curBeam, baysY + 1, segLen);
                }
                foreach (SectionLengthBucket g in xBeamGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = "平台主梁",
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = g.LengthMm
                    });
                }
            }

            bool hasCustomYBeam = false;
            bool hasUnequalYBays = false;
            for (int iy = 0; iy < baysY; iy++)
            {
                if (!string.IsNullOrWhiteSpace(platYBays[iy].BeamSection)) hasCustomYBeam = true;
                if (iy > 0 && Math.Abs(platYBays[iy].BayLengthMm - platYBays[0].BayLengthMm) > 1.0) hasUnequalYBays = true;
            }
            if (!hasCustomYBeam && !hasUnequalYBays)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "平台主梁",
                    Profile = beam,
                    Count = baysX + 1,
                    SingleLengthMm = pLen
                });
            }
            else
            {
                var yBeamGroups = new List<SectionLengthBucket>();
                var yBeamIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int iy = 0; iy < baysY; iy++)
                {
                    SectionProfile curBeam = ResolveSection(platYBays[iy].BeamSection, beam);
                    double segLen = Math.Max(1.0, platYBays[iy].BayLengthMm);
                    AccumulateSectionLength(yBeamGroups, yBeamIndex, curBeam, baysX + 1, segLen);
                }
                foreach (SectionLengthBucket g in yBeamGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = "平台主梁",
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = g.LengthMm
                    });
                }
            }

            // 4) 平台次梁（每 Y 跨一道，按逐跨 SecondarySection 分组汇总）
            var secGroups = new List<SectionCountBucket>();
            var secIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int iy = 0; iy < baysY; iy++)
            {
                SectionProfile curSec = ResolveSection(platYBays[iy].SecondarySection, brace);
                AccumulateSectionCount(secGroups, secIndex, curSec, 1);
            }
            foreach (SectionCountBucket g in secGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "平台次梁",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = pSpan
                });
            }

            // 5) 平台花纹钢板
            result.Plates.Add(new ZoneTakeoffPlateLine
            {
                PartRole = "平台花纹钢板",
                ThicknessMm = 8.0,
                WidthMm = pSpan,
                LengthMm = pLen,
                Count = 1
            });

            return result;
        }

        /// <summary>计算走道桥成套主体结构算量（支墩柱、柱脚、横梁、纵梁、次梁、花纹钢板、端跨柱间支撑）。</summary>
        public static ZoneAssemblyTakeoffResult BuildWalkwayStructuralTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double span,
            double len,
            double h,
            int bayCount,
            string zoneBaysXText)
        {
            var result = new ZoneAssemblyTakeoffResult();
            double totX = Math.Max(span, 4000.0);
            double w = Math.Max(len, 1000.0);
            double dH = Math.Max(h, 2000.0);
            int defaultBays = Math.Max(2, Math.Min(12, Math.Max(2, bayCount)));

            ResolveBayLayout(totX, defaultBays, zoneBaysXText, null, out List<ZoneBaySpec> wwXBays, out List<string> xWarn);
            result.Warnings.AddRange(xWarn);

            int bays = wwXBays.Count;
            result.BaysX = bays;
            result.BaysY = 1;
            double colTop = Math.Max(500.0, dH - beam.H);

            // 1) 支墩柱与柱脚底板（按逐跨 ColumnSection 分组汇总）
            var colGroups = new List<SectionCountBucket>();
            var colIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i <= bays; i++)
            {
                SectionProfile curCol = ResolveSection(wwXBays[Math.Min(i, bays - 1)].ColumnSection, col);
                AccumulateSectionCount(colGroups, colIndex, curCol, 2);
            }
            foreach (SectionCountBucket g in colGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "通廊支墩柱",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = colTop
                });
                result.Plates.Add(new ZoneTakeoffPlateLine
                {
                    PartRole = "柱脚底板",
                    ThicknessMm = 20.0,
                    WidthMm = g.Profile.H + 120.0,
                    LengthMm = g.Profile.B + 120.0,
                    Count = g.Count
                });
            }

            // 2) 通廊横梁（按逐跨 BeamSection 分组汇总）
            var transGroups = new List<SectionCountBucket>();
            var transIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i <= bays; i++)
            {
                SectionProfile curBeam = ResolveSection(wwXBays[Math.Min(i, bays - 1)].BeamSection, beam);
                AccumulateSectionCount(transGroups, transIndex, curBeam, 1);
            }
            foreach (SectionCountBucket g in transGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "通廊横梁",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = w
                });
            }

            // 3) 通廊纵梁（有自定义 BeamSection 时按逐跨长度与截面分组，否则整跨 2 根）
            bool hasCustomBeam = false;
            for (int i = 0; i < bays; i++)
            {
                if (!string.IsNullOrWhiteSpace(wwXBays[i].BeamSection)) { hasCustomBeam = true; break; }
            }
            if (!hasCustomBeam)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "通廊纵梁",
                    Profile = beam,
                    Count = 2,
                    SingleLengthMm = totX
                });
            }
            else
            {
                var longGroups = new List<SectionLengthBucket>();
                var longIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < bays; i++)
                {
                    SectionProfile curBeam = ResolveSection(wwXBays[i].BeamSection, beam);
                    double segLen = Math.Max(1.0, wwXBays[i].BayLengthMm);
                    AccumulateSectionLength(longGroups, longIndex, curBeam, 2, segLen);
                }
                foreach (SectionLengthBucket g in longGroups)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine
                    {
                        PartRole = "通廊纵梁",
                        Profile = g.Profile,
                        Count = g.Count,
                        SingleLengthMm = g.LengthMm
                    });
                }
            }

            // 4) 通廊次梁（与三维一致：每跨按 Math.Ceiling(segLen / 1800) 划分，生成 subInBay - 1 道，按 SecondarySection 分组）
            var secGroups = new List<SectionCountBucket>();
            var secIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < bays; i++)
            {
                double segLen = Math.Max(1.0, wwXBays[i].BayLengthMm);
                int subInBay = Math.Max(1, (int)Math.Ceiling(segLen / 1800.0));
                int subCount = Math.Max(0, subInBay - 1);
                if (subCount > 0)
                {
                    SectionProfile curSec = ResolveSection(wwXBays[i].SecondarySection, brace);
                    AccumulateSectionCount(secGroups, secIndex, curSec, subCount);
                }
            }
            foreach (SectionCountBucket g in secGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "通廊次梁",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = w
                });
            }

            // 5) 通廊花纹钢板
            result.Plates.Add(new ZoneTakeoffPlateLine
            {
                PartRole = "通廊花纹钢板",
                ThicknessMm = 8.0,
                WidthMm = totX,
                LengthMm = w,
                Count = 1
            });

            // 6) 端跨柱间支撑（与三维一致：bays==1 时仅 1 跨共 4 根；bays>1 时两端跨共 8 根，使用实际端跨跨距与逐跨 BraceSection）
            double braceDz = Math.Max(500.0, colTop - 250.0);
            var braceGroups = new List<SectionLengthBucket>();
            var braceIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < bays; i++)
            {
                if (i != 0 && i != bays - 1) continue;
                SectionProfile curBrace = ResolveSection(wwXBays[i].BraceSection, brace);
                double segLen = Math.Max(1.0, wwXBays[i].BayLengthMm);
                double diagLen = Math.Sqrt(segLen * segLen + braceDz * braceDz);
                AccumulateSectionLength(braceGroups, braceIndex, curBrace, 4, diagLen);
            }
            foreach (SectionLengthBucket g in braceGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine
                {
                    PartRole = "柱间支撑",
                    Profile = g.Profile,
                    Count = g.Count,
                    SingleLengthMm = g.LengthMm
                });
            }

            return result;
        }

        /// <summary>
        /// 计算多跨连续门式刚架主体算量（复用 ZoneBay 逐跨坐标与柱/梁/隅撑截面，与三维建模严格一致）。
        /// </summary>
        public static ZoneAssemblyTakeoffResult BuildMultiSpanPortalFrameTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double totalSpan,
            double h,
            int bayCount,
            string zoneBaysXText = null)
        {
            var result = new ZoneAssemblyTakeoffResult();
            double safeSpan = Math.Max(250.0, totalSpan);
            double safeH = Math.Max(250.0, h);
            int defaultSpans = Math.Max(2, Math.Min(6, bayCount));
            ResolveBayLayout(safeSpan, defaultSpans, zoneBaysXText, null, out List<ZoneBaySpec> xBays, out List<string> xWarn);
            result.Warnings.AddRange(xWarn);
            int spans = xBays.Count;
            result.BaysX = spans;
            result.BaysY = 1;

            double colLen = Math.Max(200.0, safeH - beam.H - 20.0 + 2.0);
            var edgeCols = new List<SectionCountBucket>();
            var edgeColIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var midCols = new List<SectionCountBucket>();
            var midColIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var plateIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i <= spans; i++)
            {
                SectionProfile curCol = ResolveSection(xBays[Math.Min(i, spans - 1)].ColumnSection, col);
                if (i == 0 || i == spans) AccumulateSectionCount(edgeCols, edgeColIdx, curCol, 1);
                else AccumulateSectionCount(midCols, midColIdx, curCol, 1);

                double pw = curCol.H + 100.0;
                double pl = curCol.B + 100.0;
                string pKey = $"{pw:0}|{pl:0}";
                if (plateIdx.TryGetValue(pKey, out int pi)) result.Plates[pi].Count++;
                else
                {
                    plateIdx[pKey] = result.Plates.Count;
                    result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "柱脚底板", ThicknessMm = 20.0, WidthMm = pw, LengthMm = pl, Count = 1 });
                }
            }
            foreach (SectionCountBucket g in edgeCols)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "边立柱", Profile = g.Profile, Count = g.Count, SingleLengthMm = colLen });
            foreach (SectionCountBucket g in midCols)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "中立柱", Profile = g.Profile, Count = g.Count, SingleLengthMm = colLen });

            bool hasCustomBeam = xBays.Exists(b => !string.IsNullOrWhiteSpace(b.BeamSection));
            if (!hasCustomBeam)
            {
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "连续主梁", Profile = beam, Count = 1, SingleLengthMm = safeSpan + col.H });
            }
            else
            {
                double halfColH = col.H * 0.5;
                var beamGroups = new List<SectionLengthBucket>();
                var beamIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < spans; i++)
                {
                    SectionProfile curBeam = ResolveSection(xBays[i].BeamSection, beam);
                    double segLen = Math.Max(1.0, xBays[i].BayLengthMm);
                    if (i == 0) segLen += halfColH;
                    if (i == spans - 1) segLen += halfColH;
                    AccumulateSectionLength(beamGroups, beamIdx, curBeam, 1, segLen);
                }
                foreach (SectionLengthBucket g in beamGroups)
                    result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "连续主梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = g.LengthMm });
            }

            var braceGroups = new List<SectionLengthBucket>();
            var braceIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < spans; i++)
            {
                SectionProfile curBrace = ResolveSection(xBays[i].BraceSection, brace);
                double knee = Math.Min(xBays[i].BayLengthMm * 0.18, safeH * 0.22);
                double diagLen = Math.Sqrt(2.0) * knee;
                AccumulateSectionLength(braceGroups, braceIdx, curBrace, 2, diagLen);
            }
            foreach (SectionLengthBucket g in braceGroups)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "梁柱隅撑", Profile = g.Profile, Count = g.Count, SingleLengthMm = g.LengthMm });

            return result;
        }

        /// <summary>
        /// 计算装置管廊 + 悬挑走道 + 直跑梯成套主体算量（复用 ZoneBay 逐跨坐标与柱/梁/支撑截面，与三维一致）。
        /// </summary>
        public static ZoneAssemblyTakeoffResult BuildIndustrialCorridorTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double totalLength,
            double rackWidth,
            double topH,
            double walkH,
            int bayCount,
            string zoneBaysXText = null)
        {
            var result = new ZoneAssemblyTakeoffResult();
            double safeLen = Math.Max(totalLength, 8000.0);
            double safeW = Math.Max(rackWidth, 2800.0);
            double safeTopH = Math.Max(topH, 5400.0);
            double safeWalkH = Math.Min(Math.Max(walkH, 2400.0), safeTopH - 1800.0);
            int defaultBays = Math.Max(2, Math.Min(8, bayCount));
            ResolveBayLayout(safeLen, defaultBays, zoneBaysXText, null, out List<ZoneBaySpec> xBays, out List<string> xWarn);
            result.Warnings.AddRange(xWarn);
            int bays = xBays.Count;
            result.BaysX = bays;
            result.BaysY = 1;

            double walkW = 1100.0;
            double railH = 1100.0;
            double basePlateT = 20.0;
            double colLen = Math.Max(500.0, safeTopH - basePlateT);
            double walkBraceLen = Math.Sqrt(950.0 * 950.0 + (walkW * 0.72) * (walkW * 0.72));

            var colGroups = new List<SectionCountBucket>();
            var colIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var beamGroups = new List<SectionCountBucket>();
            var beamIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var walkBeamGroups = new List<SectionCountBucket>();
            var walkBeamIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var walkBraceGroups = new List<SectionCountBucket>();
            var walkBraceIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var plateIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i <= bays; i++)
            {
                ZoneBaySpec refBay = xBays[Math.Min(i, bays - 1)];
                SectionProfile curCol = ResolveSection(refBay.ColumnSection, col);
                SectionProfile curBeam = ResolveSection(refBay.BeamSection, beam);
                SectionProfile curBrace = ResolveSection(refBay.BraceSection, brace);

                AccumulateSectionCount(colGroups, colIdx, curCol, 2);
                AccumulateSectionCount(beamGroups, beamIdx, curBeam, 2);
                AccumulateSectionCount(walkBeamGroups, walkBeamIdx, curBeam, 1);
                AccumulateSectionCount(walkBraceGroups, walkBraceIdx, curBrace, 1);

                double pw = curCol.H + 120.0;
                double pl = curCol.B + 120.0;
                string pKey = $"{pw:0}|{pl:0}";
                if (plateIdx.TryGetValue(pKey, out int pi)) result.Plates[pi].Count += 2;
                else
                {
                    plateIdx[pKey] = result.Plates.Count;
                    result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "管廊柱脚底板", ThicknessMm = basePlateT, WidthMm = pw, LengthMm = pl, Count = 2 });
                }
            }
            foreach (SectionCountBucket g in colGroups)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "管廊立柱", Profile = g.Profile, Count = g.Count, SingleLengthMm = colLen });
            foreach (SectionCountBucket g in beamGroups)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "管廊横梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = safeW });
            foreach (SectionCountBucket g in walkBeamGroups)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "悬挑走道托梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = walkW });
            foreach (SectionCountBucket g in walkBraceGroups)
            {
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "走道斜撑", Profile = g.Profile, Count = g.Count, SingleLengthMm = walkBraceLen });
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "安全护栏立柱", Profile = g.Profile, Count = g.Count, SingleLengthMm = railH });
            }

            double firstBayLen = Math.Max(1.0, xBays[0].BayLengthMm);
            SectionProfile firstBrace = ResolveSection(xBays[0].BraceSection, brace);
            double xBraceDz = Math.Max(200.0, safeWalkH - basePlateT - 80.0);
            double xBraceLen = Math.Sqrt(firstBayLen * firstBayLen + xBraceDz * xBraceDz);
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "管廊纵向系梁", Profile = beam, Count = 4, SingleLengthMm = safeLen });
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "管廊柱间交叉撑", Profile = firstBrace, Count = 4, SingleLengthMm = xBraceLen });
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "走道外边梁", Profile = beam, Count = 1, SingleLengthMm = safeLen });
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "安全护栏扶手", Profile = brace, Count = 2, SingleLengthMm = safeLen });
            result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "走道花纹钢板", ThicknessMm = 8.0, WidthMm = walkW, LengthMm = safeLen, Count = 1 });

            double stairRun = Math.Max(2200.0, safeWalkH * 1.05);
            double stairW = 800.0;
            double stairSlope = Math.Sqrt(stairRun * stairRun + safeWalkH * safeWalkH);
            int steps = Math.Max(6, (int)Math.Round(safeWalkH / 240.0));
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "直跑梯梁", Profile = beam, Count = 2, SingleLengthMm = stairSlope });
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "楼梯扶手", Profile = brace, Count = 2, SingleLengthMm = stairSlope });
            result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "花纹钢踏步板", ThicknessMm = 6.0, WidthMm = 220.0, LengthMm = stairW - 20.0, Count = Math.Max(1, steps - 1) });

            return result;
        }

        /// <summary>
        /// 计算设备框架成套主体算量（复用 X/Y 双向 ZoneBay 逐跨坐标与柱/梁/次梁截面，与三维一致）。
        /// </summary>
        public static ZoneAssemblyTakeoffResult BuildEquipmentFrameTakeoff(
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double span,
            double len,
            double totalH,
            double floorH,
            int bayCount,
            string zoneBaysXText = null,
            string zoneBaysYText = null)
        {
            var result = new ZoneAssemblyTakeoffResult();
            double fSpan = Math.Max(span, 3000.0);
            double fLen = Math.Max(len, 2400.0);
            double totH = Math.Max(totalH, 3600.0);
            double tierH = floorH > 1500.0 && floorH < totH * 0.75 ? floorH : totH * 0.5;
            int floors = Math.Max(2, Math.Min(5, (int)Math.Round(totH / tierH)));
            int defaultBaysX = Math.Max(1, Math.Min(4, Math.Min(Math.Max(2, bayCount), Math.Max(1, (int)Math.Floor(fSpan / 2500.0)))));
            int defaultBaysY = Math.Max(1, Math.Min(3, Math.Max(1, (int)Math.Floor(fLen / 2500.0))));

            ResolveBayLayout(fSpan, defaultBaysX, zoneBaysXText, null, out List<ZoneBaySpec> xBays, out List<string> xWarn);
            ResolveBayLayout(fLen, defaultBaysY, zoneBaysYText, null, out List<ZoneBaySpec> yBays, out List<string> yWarn);
            result.Warnings.AddRange(xWarn);
            result.Warnings.AddRange(yWarn);
            int baysX = xBays.Count;
            int baysY = yBays.Count;
            result.BaysX = baysX;
            result.BaysY = baysY;
            result.ActualTierCount = floors;

            double basePlateT = 22.0;
            double colTop = Math.Max(1000.0, totH - beam.H + 2.0);
            double colLen = Math.Max(500.0, colTop - basePlateT);
            var colGroups = new List<SectionCountBucket>();
            var colIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var plateIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int ix = 0; ix <= baysX; ix++)
            {
                SectionProfile curCol = ResolveSection(xBays[Math.Min(ix, baysX - 1)].ColumnSection, col);
                AccumulateSectionCount(colGroups, colIdx, curCol, baysY + 1);
                double pw = curCol.H + 140.0;
                double pl = curCol.B + 140.0;
                string pKey = $"{pw:0}|{pl:0}";
                if (plateIdx.TryGetValue(pKey, out int pi)) result.Plates[pi].Count += baysY + 1;
                else
                {
                    plateIdx[pKey] = result.Plates.Count;
                    result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "柱脚底板", ThicknessMm = basePlateT, WidthMm = pw, LengthMm = pl, Count = baysY + 1 });
                }
            }
            foreach (SectionCountBucket g in colGroups)
                result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "框架柱", Profile = g.Profile, Count = g.Count, SingleLengthMm = colLen });

            bool hasCustomXBeam = xBays.Exists(b => !string.IsNullOrWhiteSpace(b.BeamSection));
            double halfColH = col.H * 0.5;
            double subLen = Math.Max(100.0, fSpan - beam.B + 4.0);
            for (int f = 1; f <= floors; f++)
            {
                if (!hasCustomXBeam)
                {
                    result.Members.Add(new ZoneTakeoffMemberLine { PartRole = $"第{f}层主梁", Profile = beam, Count = baysY + 1, SingleLengthMm = fSpan + col.H });
                }
                else
                {
                    var xBeamGroups = new List<SectionLengthBucket>();
                    var xBeamIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int ix = 0; ix < baysX; ix++)
                    {
                        SectionProfile curBeam = ResolveSection(xBays[ix].BeamSection, beam);
                        double segLen = Math.Max(1.0, xBays[ix].BayLengthMm);
                        if (ix == 0) segLen += halfColH;
                        if (ix == baysX - 1) segLen += halfColH;
                        AccumulateSectionLength(xBeamGroups, xBeamIdx, curBeam, baysY + 1, segLen);
                    }
                    foreach (SectionLengthBucket g in xBeamGroups)
                        result.Members.Add(new ZoneTakeoffMemberLine { PartRole = $"第{f}层主梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = g.LengthMm });
                }

                var yBeamGroups = new List<SectionLengthBucket>();
                var yBeamIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int iy = 0; iy < baysY; iy++)
                {
                    SectionProfile curYBeam = ResolveSection(yBays[iy].BeamSection, beam);
                    double segLen = Math.Max(40.0, yBays[iy].BayLengthMm - col.B + 4.0);
                    AccumulateSectionLength(yBeamGroups, yBeamIdx, curYBeam, baysX + 1, segLen);
                }
                foreach (SectionLengthBucket g in yBeamGroups)
                    result.Members.Add(new ZoneTakeoffMemberLine { PartRole = $"第{f}层主梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = g.LengthMm });

                var secGroups = new List<SectionCountBucket>();
                var secIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int iy = 0; iy < baysY; iy++)
                {
                    SectionProfile curSec = ResolveSection(yBays[iy].SecondarySection, brace);
                    AccumulateSectionCount(secGroups, secIdx, curSec, 1);
                }
                foreach (SectionCountBucket g in secGroups)
                    result.Members.Add(new ZoneTakeoffMemberLine { PartRole = $"第{f}层次梁", Profile = g.Profile, Count = g.Count, SingleLengthMm = subLen });
            }

            result.Plates.Add(new ZoneTakeoffPlateLine { PartRole = "顶层操作平台板", ThicknessMm = 8.0, WidthMm = fSpan, LengthMm = fLen, Count = 1 });
            double firstYBay = fLen / baysY;
            double diagLen = Math.Sqrt(firstYBay * firstYBay + Math.Pow(Math.Max(400.0, totH / floors - beam.H - 230.0), 2));
            result.Members.Add(new ZoneTakeoffMemberLine { PartRole = "柱间支撑", Profile = brace, Count = 4, SingleLengthMm = diagLen });

            return result;
        }

        private sealed class SectionCountBucket
        {
            public SectionProfile Profile;
            public int Count;

            public SectionCountBucket(SectionProfile profile, int count)
            {
                Profile = profile;
                Count = count;
            }
        }

        private sealed class SectionLengthBucket
        {
            public SectionProfile Profile;
            public int Count;
            public double LengthMm;

            public SectionLengthBucket(SectionProfile profile, int count, double lengthMm)
            {
                Profile = profile;
                Count = count;
                LengthMm = lengthMm;
            }
        }

        private static void AccumulateSectionCount(
            List<SectionCountBucket> buckets,
            Dictionary<string, int> indexMap,
            SectionProfile prof,
            int addCount)
        {
            if (prof == null || addCount <= 0) return;
            string key = prof.Name ?? string.Empty;
            if (indexMap.TryGetValue(key, out int idx))
            {
                buckets[idx].Count += addCount;
            }
            else
            {
                indexMap[key] = buckets.Count;
                buckets.Add(new SectionCountBucket(prof, addCount));
            }
        }

        private static void AccumulateSectionLength(
            List<SectionLengthBucket> buckets,
            Dictionary<string, int> indexMap,
            SectionProfile prof,
            int addCount,
            double lengthMm)
        {
            if (prof == null || addCount <= 0) return;
            string key = string.Concat(
                prof.Name ?? string.Empty,
                "|",
                Math.Round(lengthMm, 0).ToString("0", CultureInfo.InvariantCulture));
            if (indexMap.TryGetValue(key, out int idx))
            {
                buckets[idx].Count += addCount;
            }
            else
            {
                indexMap[key] = buckets.Count;
                buckets.Add(new SectionLengthBucket(prof, addCount, lengthMm));
            }
        }
    }
}
