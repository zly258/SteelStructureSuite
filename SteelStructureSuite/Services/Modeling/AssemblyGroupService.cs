using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 自由组合体逻辑编组服务：
    /// 保持立柱、横杆、斜撑等构件作为独立参数化实体，仅通过扩展字典中的
    /// AssemblyGroupId 与 AssemblyGroupName 建立逻辑编组关系，支持整体出详图、
    /// 批量出图归并、单根独立编辑与随时解散/增删成员。
    /// </summary>
    public static class AssemblyGroupService
    {
        public sealed class GroupInfo
        {
            public string GroupId { get; set; } = string.Empty;
            public string GroupName { get; set; } = string.Empty;
            public List<ObjectId> MemberIds { get; } = new List<ObjectId>();
            public List<SteelStructureParams> Members { get; } = new List<SteelStructureParams>();
            public int Count => Members.Count;
        }

        /// <summary>扫描当前模型空间中所有已编组的组合体。</summary>
        public static List<GroupInfo> ScanAllGroups(Database db)
        {
            var result = new List<GroupInfo>();
            if (db == null) return result;

            var byId = new Dictionary<string, GroupInfo>(StringComparer.OrdinalIgnoreCase);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null &&
                        !string.IsNullOrWhiteSpace(p.AssemblyGroupId))
                    {
                        if (!byId.TryGetValue(p.AssemblyGroupId, out GroupInfo grp))
                        {
                            grp = new GroupInfo
                            {
                                GroupId = p.AssemblyGroupId,
                                GroupName = string.IsNullOrWhiteSpace(p.AssemblyGroupName)
                                    ? "ZH-001"
                                    : p.AssemblyGroupName.Trim()
                            };
                            byId[p.AssemblyGroupId] = grp;
                            result.Add(grp);
                        }
                        grp.MemberIds.Add(id);
                        grp.Members.Add(p);
                    }
                }
                tr.Commit();
            }

            return result
                .OrderBy(g => g.GroupName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static readonly Regex ZhGroupNameRegex =
            new Regex(@"^ZH-(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>自动生成不重复的下一个组合体独立编号（如 ZH-001、ZH-002）。</summary>
        public static string SuggestNextGroupName(Database db)
        {
            List<GroupInfo> existing = ScanAllGroups(db);
            int maxNum = 0;

            foreach (GroupInfo g in existing)
            {
                Match m = ZhGroupNameRegex.Match(g.GroupName ?? string.Empty);
                if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
                {
                    if (num > maxNum) maxNum = num;
                }
            }

            var usedNames = new HashSet<string>(
                existing.Select(g => g.GroupName ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);

            int next = maxNum + 1;
            while (true)
            {
                string candidate = $"ZH-{next:000}";
                if (!usedNames.Contains(candidate))
                    return candidate;
                next++;
            }
        }

        /// <summary>按组合体编号/名称查找已有编组（不区分大小写）。</summary>
        public static GroupInfo FindGroupByName(Database db, string groupName)
        {
            if (db == null || string.IsNullOrWhiteSpace(groupName)) return null;
            string target = groupName.Trim();
            return ScanAllGroups(db)
                .FirstOrDefault(g => string.Equals(g.GroupName, target, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>根据组合体 ID 收集模型空间内全部成员参数。</summary>
        public static List<SteelStructureParams> CollectGroupMembers(Database db, string groupId)
        {
            var members = new List<SteelStructureParams>();
            if (db == null || string.IsNullOrWhiteSpace(groupId)) return members;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null &&
                        string.Equals(p.AssemblyGroupId, groupId, StringComparison.OrdinalIgnoreCase))
                    {
                        members.Add(p);
                    }
                }
                tr.Commit();
            }

            return members;
        }

        /// <summary>为指定的一组实体分配编组标识与组合体编号，返回实际更新的构件数量。</summary>
        public static int AssignGroup(Database db, IEnumerable<ObjectId> entityIds, string groupId, string groupName)
        {
            if (db == null || entityIds == null || string.IsNullOrWhiteSpace(groupId)) return 0;

            string safeName = string.IsNullOrWhiteSpace(groupName) ? SuggestNextGroupName(db) : groupName.Trim();
            int updated = 0;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in entityIds.Distinct())
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForWrite, false) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null)
                    {
                        p.AssemblyGroupId = groupId;
                        p.AssemblyGroupName = safeName;
                        SteelDataStorage.WriteParams(tr, ent, p);
                        updated++;
                    }
                }
                tr.Commit();
            }

            return updated;
        }

        /// <summary>重命名指定组合体的编号/名称，返回实际更新的构件数量。</summary>
        public static int RenameGroup(Database db, string groupId, string newGroupName)
        {
            if (db == null || string.IsNullOrWhiteSpace(groupId) || string.IsNullOrWhiteSpace(newGroupName))
                return 0;

            string trimmed = newGroupName.Trim();
            int updated = 0;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null &&
                        string.Equals(p.AssemblyGroupId, groupId, StringComparison.OrdinalIgnoreCase))
                    {
                        ent.UpgradeOpen();
                        p.AssemblyGroupName = trimmed;
                        SteelDataStorage.WriteParams(tr, ent, p);
                        updated++;
                    }
                }
                tr.Commit();
            }

            return updated;
        }

        /// <summary>
        /// 取消编组：
        /// dissolveEntireGroup=true 时解散选中构件所属的整个组合体；
        /// dissolveEntireGroup=false 时仅将选中的构件移出各自组合体。
        /// </summary>
        public static int ClearGroup(Database db, IEnumerable<ObjectId> entityIds, bool dissolveEntireGroup)
        {
            if (db == null || entityIds == null) return 0;

            var selectedIds = entityIds.Where(id => id.IsValid && !id.IsErased).Distinct().ToList();
            if (selectedIds.Count == 0) return 0;

            int cleared = 0;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var targetGroupIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (ObjectId id in selectedIds)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null &&
                        !string.IsNullOrWhiteSpace(p.AssemblyGroupId))
                    {
                        if (dissolveEntireGroup)
                        {
                            targetGroupIds.Add(p.AssemblyGroupId);
                        }
                        else
                        {
                            ent.UpgradeOpen();
                            p.AssemblyGroupId = string.Empty;
                            p.AssemblyGroupName = string.Empty;
                            SteelDataStorage.WriteParams(tr, ent, p);
                            cleared++;
                        }
                    }
                }

                if (dissolveEntireGroup && targetGroupIds.Count > 0)
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                            p != null &&
                            !string.IsNullOrWhiteSpace(p.AssemblyGroupId) &&
                            targetGroupIds.Contains(p.AssemblyGroupId))
                        {
                            ent.UpgradeOpen();
                            p.AssemblyGroupId = string.Empty;
                            p.AssemblyGroupName = string.Empty;
                            SteelDataStorage.WriteParams(tr, ent, p);
                            cleared++;
                        }
                    }
                }

                tr.Commit();
            }

            return cleared;
        }
    }
}
