using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>归并后的唯一钢板零件汇总项（参照 T/CSCS 015-2021 第 4.11 节）</summary>
    public sealed class MergedPlatePartSummary
    {
        public string PartMark { get; set; } = string.Empty;
        public string GeometrySignature { get; set; } = string.Empty;
        public string RepresentativeRole { get; set; } = string.Empty;
        public SteelGrade SteelGrade { get; set; } = SteelGrade.Q355;
        public double ThicknessMm { get; set; }
        public double WidthMm { get; set; }
        public double LengthMm { get; set; }
        public int HoleCount { get; set; }
        public int TotalQuantity { get; set; }
        public double SingleNetWeightKg { get; set; }
        public double TotalNetWeightKg { get; set; }
        public double TotalGrossWeightKg { get; set; }
        public List<string> UsedByConnectionIds { get; set; } = new List<string>();
    }

    /// <summary>统一编号与同件归并汇总报告</summary>
    public sealed class NumberingSummary
    {
        public int TotalConnections { get; set; }
        public int TotalPlatePartInstances { get; set; }
        public int UniquePlatePartTypes { get; set; }
        public int MergedDuplicateInstances => Math.Max(0, TotalPlatePartInstances - UniquePlatePartTypes);
        public Dictionary<string, string> ConnectionIdMapping { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
        public List<MergedPlatePartSummary> MergedParts { get; set; } = new List<MergedPlatePartSummary>();
    }

    /// <summary>
    /// 钢结构深化统一编号与同规格钢板自动归并引擎（参照 T/CSCS 015-2021 第 4.11 节）。
    /// 纯 C# 实现，不依赖 AutoCAD/WPF。
    /// </summary>
    public static class UnifiedNumberingService
    {
        /// <summary>
        /// 按节点类型与顺序统一重编节点号（如 JD-01, JD-02, ...），
        /// 并对所有节点内的钢板零件按几何签名自动归并，复用同一零件编号（如 PL-101, PL-102, ...）。
        /// </summary>
        public static NumberingSummary AssignConnectionAndPartNumbers(
            IList<ConnectionDetailingPackage> packages,
            string connPrefix = "JD",
            string platePrefix = "PL")
        {
            if (packages == null)
                throw new ArgumentNullException(nameof(packages));

            string safeConnPrefix = string.IsNullOrWhiteSpace(connPrefix) ? "JD" : connPrefix.Trim();
            string safePlatePrefix = string.IsNullOrWhiteSpace(platePrefix) ? "PL" : platePrefix.Trim();

            var summary = new NumberingSummary
            {
                TotalConnections = packages.Count
            };

            if (packages.Count == 0)
                return summary;

            // 1. 按节点类型枚举值与原始顺序排序，保证同类节点编号连续且确定性可复现
            var orderedEntries = packages
                .Select((pkg, idx) => new { Package = pkg, OriginalIndex = idx })
                .Where(x => x.Package != null)
                .OrderBy(x => x.Package.Input != null ? (int)x.Package.Input.ConnectionType : int.MaxValue)
                .ThenBy(x => x.OriginalIndex)
                .ToList();

            int padWidth = orderedEntries.Count >= 100 ? 3 : 2;
            string connNumberFormat = new string('0', padWidth);

            var signatureToSummary = new Dictionary<string, MergedPlatePartSummary>(StringComparer.Ordinal);
            int nextPlateSeq = 101;
            int connSeq = 1;

            foreach (var entry in orderedEntries)
            {
                var pkg = entry.Package;
                string oldConnId = pkg.Input?.ConnectionId ?? $"RAW-{entry.OriginalIndex + 1}";
                string newConnId = $"{safeConnPrefix}-{connSeq.ToString(connNumberFormat, CultureInfo.InvariantCulture)}";
                connSeq++;

                if (pkg.Input != null)
                    pkg.Input.ConnectionId = newConnId;
                if (pkg.Calculation?.Input != null && !ReferenceEquals(pkg.Calculation.Input, pkg.Input))
                    pkg.Calculation.Input.ConnectionId = newConnId;
                if (pkg.Review != null)
                    pkg.Review.ConnectionId = newConnId;

                string mappingKey = summary.ConnectionIdMapping.ContainsKey(oldConnId)
                    ? $"{oldConnId}#{entry.OriginalIndex + 1}"
                    : oldConnId;
                summary.ConnectionIdMapping[mappingKey] = newConnId;

                var plateParts = pkg.Calculation?.PlateParts;
                if (plateParts == null || plateParts.Count == 0)
                    continue;

                foreach (var part in plateParts)
                {
                    if (part == null) continue;

                    int qty = Math.Max(1, part.Quantity);
                    summary.TotalPlatePartInstances += qty;

                    string signature = ComputePlateGeometrySignature(part);
                    if (!signatureToSummary.TryGetValue(signature, out MergedPlatePartSummary merged))
                    {
                        string mark = $"{safePlatePrefix}-{nextPlateSeq.ToString(CultureInfo.InvariantCulture)}";
                        nextPlateSeq++;

                        double singleNet = qty > 0 ? part.NetWeightKg / qty : part.NetWeightKg;
                        merged = new MergedPlatePartSummary
                        {
                            PartMark = mark,
                            GeometrySignature = signature,
                            RepresentativeRole = part.Role ?? string.Empty,
                            SteelGrade = part.SteelGrade,
                            ThicknessMm = Math.Round(part.ThicknessMm, 1),
                            WidthMm = Math.Round(part.WidthMm, 1),
                            LengthMm = Math.Round(part.LengthMm, 1),
                            HoleCount = part.Holes?.Count ?? 0,
                            TotalQuantity = 0,
                            SingleNetWeightKg = Math.Round(singleNet, 3),
                            TotalNetWeightKg = 0.0,
                            TotalGrossWeightKg = 0.0
                        };

                        signatureToSummary[signature] = merged;
                        summary.MergedParts.Add(merged);
                    }

                    part.PartMark = merged.PartMark;
                    merged.TotalQuantity += qty;
                    merged.TotalNetWeightKg = Math.Round(merged.TotalNetWeightKg + part.NetWeightKg, 3);
                    merged.TotalGrossWeightKg = Math.Round(merged.TotalGrossWeightKg + part.GrossWeightKg, 3);

                    if (!merged.UsedByConnectionIds.Contains(newConnId))
                        merged.UsedByConnectionIds.Add(newConnId);
                }
            }

            summary.UniquePlatePartTypes = summary.MergedParts.Count;
            return summary;
        }

        /// <summary>
        /// 计算钢板零件几何签名：
        /// SteelGrade + ThicknessMm + WidthMm + LengthMm + HoleCount + SortedHoleCoords
        /// </summary>
        public static string ComputePlateGeometrySignature(ConnectionPlatePart part)
        {
            if (part == null)
                throw new ArgumentNullException(nameof(part));

            var sb = new StringBuilder();
            sb.Append(part.SteelGrade.ToString());
            sb.Append('|');
            sb.AppendFormat(CultureInfo.InvariantCulture, "T={0:F1}|W={1:F1}|L={2:F1}",
                Math.Round(part.ThicknessMm, 1),
                Math.Round(part.WidthMm, 1),
                Math.Round(part.LengthMm, 1));

            var holes = part.Holes ?? new List<BoltHole2D>();
            sb.AppendFormat(CultureInfo.InvariantCulture, "|HC={0}", holes.Count);

            if (holes.Count > 0)
            {
                var sortedHoles = holes
                    .Select(h => new
                    {
                        X = Math.Round(h.X, 1),
                        Y = Math.Round(h.Y, 1),
                        D = Math.Round(h.DiameterMm, 1)
                    })
                    .OrderBy(h => h.X)
                    .ThenBy(h => h.Y)
                    .ThenBy(h => h.D);

                sb.Append("|H=");
                bool first = true;
                foreach (var h in sortedHoles)
                {
                    if (!first) sb.Append(';');
                    first = false;
                    sb.AppendFormat(CultureInfo.InvariantCulture, "({0:F1},{1:F1},D{2:F1})", h.X, h.Y, h.D);
                }
            }

            return sb.ToString();
        }
    }

    /// <summary>主次构件参数快照（用于主次构件变更联动监测）</summary>
    public sealed class MemberSnapshot
    {
        public string Handle { get; set; } = string.Empty;
        public string SectionName { get; set; } = string.Empty;
        public double H { get; set; }
        public double B { get; set; }
        public double Tw { get; set; }
        public double Tf { get; set; }
        public SteelGrade SteelGrade { get; set; } = SteelGrade.Q355;
        public double ElevationMm { get; set; }

        /// <summary>生成构件几何与材料状态签名</summary>
        public string ComputeSignature()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}|H={1:F1}|B={2:F1}|Tw={3:F1}|Tf={4:F1}|G={5}|Z={6:F1}",
                (SectionName ?? string.Empty).Trim(),
                Math.Round(H, 1),
                Math.Round(B, 1),
                Math.Round(Tw, 1),
                Math.Round(Tf, 1),
                SteelGrade,
                Math.Round(ElevationMm, 1));
        }

        public MemberSnapshot Clone()
        {
            return new MemberSnapshot
            {
                Handle = Handle,
                SectionName = SectionName,
                H = H,
                B = B,
                Tw = Tw,
                Tf = Tf,
                SteelGrade = SteelGrade,
                ElevationMm = ElevationMm
            };
        }

        internal void ApplyToSectionProfile(SectionProfile target)
        {
            if (target == null) return;
            if (target.HasRoundedTube||SteelStructureSuite.Services.Catalog.SectionCatalogService.TryFindByName(SectionName)?.HasRoundedTube==true||target.HasTaperedChannel||SteelStructureSuite.Services.Catalog.SectionCatalogService.TryFindByName(SectionName)?.HasTaperedChannel==true)
                throw new NotSupportedException("显式曲线截面连接联动尚不支持，不得从H/B/Tw/Tf快照恢复直边几何。");
            if (!string.IsNullOrWhiteSpace(SectionName))
                target.Name = SectionName;
            if (H > 0) target.H = H;
            if (B > 0) target.B = B;
            if (Tw > 0) target.Tw = Tw;
            if (Tf > 0) target.Tf = Tf;
        }
    }

    /// <summary>节点与主次构件的联动同步状态</summary>
    public enum ConnectionLinkStatus
    {
        /// <summary>已同步：主次构件与当前节点深化结果完全一致</summary>
        Synced = 0,

        /// <summary>已过期：主次构件截面、钢号或标高发生变化，需要联动刷新</summary>
        Stale = 1,

        /// <summary>孤立：关联的主构件或次构件句柄在当前模型中缺失</summary>
        Orphaned = 2
    }

    /// <summary>单节点主次构件联动追踪记录</summary>
    public sealed class ConnectionLinkRecord
    {
        public string ConnectionId { get; set; } = string.Empty;
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public string LastMainSignature { get; set; } = string.Empty;
        public string LastSecondarySignature { get; set; } = string.Empty;
        public ConnectionLinkStatus Status { get; set; } = ConnectionLinkStatus.Synced;
        public string ChangeReason { get; set; } = string.Empty;
        public DateTime LastSyncedUtc { get; set; } = DateTime.UtcNow;
        public ConnectionDesignInput DesignInput { get; set; }
        public ConnectionDetailingPackage LatestPackage { get; set; }

        internal MemberSnapshot LastMainSnapshot { get; set; }
        internal MemberSnapshot LastSecondarySnapshot { get; set; }
    }

    /// <summary>主次构件变更检测与联动刷新汇总报告</summary>
    public sealed class LinkageSyncReport
    {
        public int TotalTracked { get; set; }
        public int SyncedCount { get; set; }
        public int StaleCount { get; set; }
        public int OrphanedCount { get; set; }
        public List<string> RefreshedIds { get; set; } = new List<string>();
        public List<string> ChangeLogs { get; set; } = new List<string>();
    }

    /// <summary>
    /// 主次构件变更联动引擎：
    /// 追踪节点与主/次构件句柄及参数快照的映射关系，自动识别截面/钢号/标高变化或句柄缺失，
    /// 并在构件变更后自动回填设计输入、重算节点深化流水线与记录前后对比日志。
    /// </summary>
    public sealed class ConnectionLinkageManager
    {
        private readonly Dictionary<string, ConnectionLinkRecord> _records =
            new Dictionary<string, ConnectionLinkRecord>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyCollection<ConnectionLinkRecord> Records => _records.Values;

        public bool TryGetRecord(string connectionId, out ConnectionLinkRecord record)
        {
            if (string.IsNullOrWhiteSpace(connectionId))
            {
                record = null;
                return false;
            }
            return _records.TryGetValue(connectionId.Trim(), out record);
        }

        /// <summary>
        /// 注册一个节点及其关联的主/次构件快照。
        /// 若未传入 <paramref name="initialPackage"/>，将自动执行一次 <see cref="ConnectionDetailingPipeline.Execute"/>。
        /// </summary>
        public ConnectionLinkRecord RegisterConnection(
            ConnectionDesignInput designInput,
            MemberSnapshot mainMember,
            MemberSnapshot secondaryMember = null,
            ConnectionDetailingPackage initialPackage = null)
        {
            if (designInput == null)
                throw new ArgumentNullException(nameof(designInput));
            if (mainMember == null)
                throw new ArgumentNullException(nameof(mainMember));
            if (string.IsNullOrWhiteSpace(mainMember.Handle))
                throw new ArgumentException("主构件句柄不能为空。", nameof(mainMember));

            string connId = string.IsNullOrWhiteSpace(designInput.ConnectionId)
                ? $"JD-{_records.Count + 1:D2}"
                : designInput.ConnectionId.Trim();
            designInput.ConnectionId = connId;

            if (designInput.MainSection == null)
                designInput.MainSection = new SectionProfile();
            mainMember.ApplyToSectionProfile(designInput.MainSection);
            designInput.MainSteelGrade = mainMember.SteelGrade;

            string secondaryHandle = string.Empty;
            string secondarySig = string.Empty;
            if (secondaryMember != null && !string.IsNullOrWhiteSpace(secondaryMember.Handle))
            {
                secondaryHandle = secondaryMember.Handle.Trim();
                secondarySig = secondaryMember.ComputeSignature();

                if (designInput.SecondarySection == null)
                    designInput.SecondarySection = new SectionProfile();
                secondaryMember.ApplyToSectionProfile(designInput.SecondarySection);
                designInput.SecondarySteelGrade = secondaryMember.SteelGrade;
            }

            var pkg = initialPackage ?? ConnectionDetailingPipeline.Execute(designInput);

            var record = new ConnectionLinkRecord
            {
                ConnectionId = connId,
                MainHandle = mainMember.Handle.Trim(),
                SecondaryHandle = secondaryHandle,
                LastMainSignature = mainMember.ComputeSignature(),
                LastSecondarySignature = secondarySig,
                Status = ConnectionLinkStatus.Synced,
                ChangeReason = string.Empty,
                LastSyncedUtc = DateTime.UtcNow,
                DesignInput = designInput,
                LatestPackage = pkg,
                LastMainSnapshot = mainMember.Clone(),
                LastSecondarySnapshot = secondaryMember?.Clone()
            };

            _records[connId] = record;
            return record;
        }

        /// <summary>
        /// 扫描所有已注册节点，对照当前模型主次构件快照集合：
        /// 句柄缺失判定为 <see cref="ConnectionLinkStatus.Orphaned"/>；
        /// 截面、钢号或标高变化判定为 <see cref="ConnectionLinkStatus.Stale"/>；
        /// 完全一致判定为 <see cref="ConnectionLinkStatus.Synced"/>。
        /// </summary>
        public LinkageSyncReport DetectChanges(IDictionary<string, MemberSnapshot> currentMembers)
        {
            var members = currentMembers ?? new Dictionary<string, MemberSnapshot>(StringComparer.OrdinalIgnoreCase);
            var report = new LinkageSyncReport
            {
                TotalTracked = _records.Count
            };

            foreach (var record in _records.Values)
            {
                var reasons = new List<string>();
                bool isOrphaned = false;

                MemberSnapshot curMain = null;
                if (string.IsNullOrWhiteSpace(record.MainHandle) ||
                    !members.TryGetValue(record.MainHandle, out curMain) ||
                    curMain == null)
                {
                    isOrphaned = true;
                    reasons.Add($"主构件句柄({record.MainHandle})缺失");
                }

                bool hasSecondary = !string.IsNullOrWhiteSpace(record.SecondaryHandle);
                MemberSnapshot curSec = null;
                if (hasSecondary &&
                    (!members.TryGetValue(record.SecondaryHandle, out curSec) || curSec == null))
                {
                    isOrphaned = true;
                    reasons.Add($"次构件句柄({record.SecondaryHandle})缺失");
                }

                if (isOrphaned)
                {
                    record.Status = ConnectionLinkStatus.Orphaned;
                    record.ChangeReason = string.Join("；", reasons);
                    report.OrphanedCount++;
                    report.ChangeLogs.Add($"[{record.ConnectionId}] 孤立(Orphaned)：{record.ChangeReason}");
                    continue;
                }

                string curMainSig = curMain.ComputeSignature();
                if (!string.Equals(curMainSig, record.LastMainSignature, StringComparison.Ordinal))
                {
                    reasons.Add(DescribeMemberDiff("主构件", record.LastMainSnapshot, curMain));
                }

                if (hasSecondary && curSec != null)
                {
                    string curSecSig = curSec.ComputeSignature();
                    if (!string.Equals(curSecSig, record.LastSecondarySignature, StringComparison.Ordinal))
                    {
                        reasons.Add(DescribeMemberDiff("次构件", record.LastSecondarySnapshot, curSec));
                    }
                }

                if (reasons.Count > 0)
                {
                    record.Status = ConnectionLinkStatus.Stale;
                    record.ChangeReason = string.Join("；", reasons);
                    report.StaleCount++;
                    report.ChangeLogs.Add($"[{record.ConnectionId}] 待联动刷新(Stale)：{record.ChangeReason}");
                }
                else
                {
                    record.Status = ConnectionLinkStatus.Synced;
                    record.ChangeReason = string.Empty;
                    report.SyncedCount++;
                }
            }

            return report;
        }

        /// <summary>
        /// 自动检测并联动刷新所有 <see cref="ConnectionLinkStatus.Stale"/> 节点：
        /// 将最新主/次构件截面与钢号回填至 <see cref="ConnectionDesignInput"/>，
        /// 重新执行 <see cref="ConnectionDetailingPipeline.Execute"/> 更新计算、复核、详图数据与报告，
        /// 并输出更新前后 η_max 与复核状态变化日志。
        /// </summary>
        public LinkageSyncReport SynchronizeStaleConnections(IDictionary<string, MemberSnapshot> currentMembers)
        {
            var members = currentMembers ?? new Dictionary<string, MemberSnapshot>(StringComparer.OrdinalIgnoreCase);
            DetectChanges(members);

            var syncReport = new LinkageSyncReport
            {
                TotalTracked = _records.Count
            };

            foreach (var record in _records.Values)
            {
                if (record.Status == ConnectionLinkStatus.Orphaned)
                {
                    syncReport.OrphanedCount++;
                    syncReport.ChangeLogs.Add($"[{record.ConnectionId}] 跳过刷新(Orphaned)：{record.ChangeReason}");
                    continue;
                }

                if (record.Status != ConnectionLinkStatus.Stale)
                {
                    syncReport.SyncedCount++;
                    continue;
                }

                string changeReason = record.ChangeReason;
                double etaBefore = record.LatestPackage?.Calculation?.MaxUtilizationRatio ?? 0.0;
                CheckSeverity reviewBefore = record.LatestPackage?.Review?.OverallStatus ?? CheckSeverity.Pass;

                var curMain = members[record.MainHandle];
                if (record.DesignInput.MainSection == null)
                    record.DesignInput.MainSection = new SectionProfile();
                curMain.ApplyToSectionProfile(record.DesignInput.MainSection);
                record.DesignInput.MainSteelGrade = curMain.SteelGrade;

                MemberSnapshot curSec = null;
                if (!string.IsNullOrWhiteSpace(record.SecondaryHandle) &&
                    members.TryGetValue(record.SecondaryHandle, out curSec) &&
                    curSec != null)
                {
                    if (record.DesignInput.SecondarySection == null)
                        record.DesignInput.SecondarySection = new SectionProfile();
                    curSec.ApplyToSectionProfile(record.DesignInput.SecondarySection);
                    record.DesignInput.SecondarySteelGrade = curSec.SteelGrade;
                }

                var refreshedPkg = ConnectionDetailingPipeline.Execute(record.DesignInput);
                double etaAfter = refreshedPkg.Calculation?.MaxUtilizationRatio ?? 0.0;
                CheckSeverity reviewAfter = refreshedPkg.Review?.OverallStatus ?? CheckSeverity.Pass;

                record.LatestPackage = refreshedPkg;
                record.LastMainSignature = curMain.ComputeSignature();
                record.LastMainSnapshot = curMain.Clone();
                if (curSec != null)
                {
                    record.LastSecondarySignature = curSec.ComputeSignature();
                    record.LastSecondarySnapshot = curSec.Clone();
                }

                record.Status = ConnectionLinkStatus.Synced;
                record.ChangeReason = string.Empty;
                record.LastSyncedUtc = DateTime.UtcNow;

                syncReport.SyncedCount++;
                syncReport.RefreshedIds.Add(record.ConnectionId);
                syncReport.ChangeLogs.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] 联动刷新完成：{1} | η_max: {2:F3} -> {3:F3} | 复核状态: {4} -> {5}",
                    record.ConnectionId,
                    changeReason,
                    etaBefore,
                    etaAfter,
                    reviewBefore,
                    reviewAfter));
            }

            syncReport.StaleCount = _records.Values.Count(r => r.Status == ConnectionLinkStatus.Stale);
            return syncReport;
        }

        private static string DescribeMemberDiff(string roleLabel, MemberSnapshot oldSnap, MemberSnapshot newSnap)
        {
            if (oldSnap == null)
                return $"{roleLabel}参数变更({newSnap.SectionName}/{newSnap.SteelGrade})";

            var diffs = new List<string>();
            bool secChanged =
                !string.Equals(oldSnap.SectionName, newSnap.SectionName, StringComparison.Ordinal) ||
                Math.Abs(oldSnap.H - newSnap.H) > 0.05 ||
                Math.Abs(oldSnap.B - newSnap.B) > 0.05 ||
                Math.Abs(oldSnap.Tw - newSnap.Tw) > 0.05 ||
                Math.Abs(oldSnap.Tf - newSnap.Tf) > 0.05;

            if (secChanged)
            {
                diffs.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "截面({0} [{1:0.#}x{2:0.#}x{3:0.#}x{4:0.#}] -> {5} [{6:0.#}x{7:0.#}x{8:0.#}x{9:0.#}])",
                    oldSnap.SectionName, oldSnap.H, oldSnap.B, oldSnap.Tw, oldSnap.Tf,
                    newSnap.SectionName, newSnap.H, newSnap.B, newSnap.Tw, newSnap.Tf));
            }

            if (oldSnap.SteelGrade != newSnap.SteelGrade)
            {
                diffs.Add($"钢号({oldSnap.SteelGrade} -> {newSnap.SteelGrade})");
            }

            if (Math.Abs(oldSnap.ElevationMm - newSnap.ElevationMm) > 0.05)
            {
                diffs.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "标高({0:F1}mm -> {1:F1}mm)",
                    oldSnap.ElevationMm,
                    newSnap.ElevationMm));
            }

            if (diffs.Count == 0)
                return $"{roleLabel}签名变更";

            return $"{roleLabel}{string.Join("、", diffs)}变更";
        }
    }
}
