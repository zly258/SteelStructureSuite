using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.LayoutCommands))]

namespace SteelStructureSuite.Commands
{
    public class LayoutCommands
    {
        [CommandMethod("SS_ALIGN", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AlignSteelStructures()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            List<ObjectId> targetIds = CollectSelectedEntities(ed, "\n请框选需要移动对齐的钢结构构件: ");
            if (targetIds.Count == 0)
            {
                ed.WriteMessage("\n未选择任何可对齐的钢结构构件。\n");
                return;
            }

            PromptKeywordOptions pko = new PromptKeywordOptions(
                "\n请选择对齐基准 [左XMin(XMIN)/右XMax(XMAX)/前YMin(YMIN)/后YMax(YMAX)/底ZMin(ZMIN)/顶ZMax(ZMAX)/中心(CENTER)] <ZMIN>: ",
                "XMIN XMAX YMIN YMAX ZMIN ZMAX CENTER");
            pko.Keywords.Default = "ZMIN";
            PromptResult pkr = ed.GetKeywords(pko);
            if (pkr.Status != PromptStatus.OK) return;
            string mode = pkr.StringResult;

            // 明确拾取基准：可单击基准构件，或按 P 拾取空间基准点（支持中心捕捉）
            PromptEntityOptions peo = new PromptEntityOptions(
                "\n请单击对齐基准构件 [或输入 P 拾取空间基准点(P)] <使用首件为基准>: ");
            peo.Keywords.Add("P", "P", "拾取点(P)");
            peo.AllowNone = true;
            PromptEntityResult per = ed.GetEntity(peo);

            bool usePointRef = false;
            Point3d refPoint = Point3d.Origin;
            ObjectId refEntityId = ObjectId.Null;

            if (per.Status == PromptStatus.Keyword &&
                string.Equals(per.StringResult, "P", StringComparison.OrdinalIgnoreCase))
            {
                PromptPointResult ppr = ed.GetPoint("\n请拾取目标对齐基准点（可捕捉构件中心）: ");
                if (ppr.Status != PromptStatus.OK) return;
                usePointRef = true;
                refPoint = ppr.Value;
            }
            else if (per.Status == PromptStatus.OK)
            {
                refEntityId = per.ObjectId;
            }
            else if (per.Status == PromptStatus.None)
            {
                if (targetIds.Count < 2)
                {
                    ed.WriteMessage("\n只选择了 1 个构件时，请指定基准构件或按 P 拾取基准点。\n");
                    return;
                }
                refEntityId = targetIds[0];
            }
            else
            {
                return;
            }

            int movedCount = 0;
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Extents3d refExt = default;
                if (!usePointRef)
                {
                    if (!(tr.GetObject(refEntityId, OpenMode.ForRead) is Entity refEnt))
                    {
                        ed.WriteMessage("\n基准对象无效。\n");
                        return;
                    }
                    refExt = refEnt.GeometricExtents;
                }

                foreach (ObjectId id in targetIds)
                {
                    if (!usePointRef && id == refEntityId) continue;
                    if (!(tr.GetObject(id, OpenMode.ForWrite) is Entity ent)) continue;

                    Extents3d curExt = ent.GeometricExtents;
                    Point3d refTargetMin = usePointRef ? refPoint : refExt.MinPoint;
                    Point3d refTargetMax = usePointRef ? refPoint : refExt.MaxPoint;
                    Point3d refTargetCenter = usePointRef
                        ? refPoint
                        : new Point3d(
                            (refExt.MinPoint.X + refExt.MaxPoint.X) * 0.5,
                            (refExt.MinPoint.Y + refExt.MaxPoint.Y) * 0.5,
                            (refExt.MinPoint.Z + refExt.MaxPoint.Z) * 0.5);

                    Vector3d disp = new Vector3d(0, 0, 0);
                    switch (mode)
                    {
                        case "XMIN": disp = new Vector3d(refTargetMin.X - curExt.MinPoint.X, 0, 0); break;
                        case "XMAX": disp = new Vector3d(refTargetMax.X - curExt.MaxPoint.X, 0, 0); break;
                        case "YMIN": disp = new Vector3d(0, refTargetMin.Y - curExt.MinPoint.Y, 0); break;
                        case "YMAX": disp = new Vector3d(0, refTargetMax.Y - curExt.MaxPoint.Y, 0); break;
                        case "ZMIN": disp = new Vector3d(0, 0, refTargetMin.Z - curExt.MinPoint.Z); break;
                        case "ZMAX": disp = new Vector3d(0, 0, refTargetMax.Z - curExt.MaxPoint.Z); break;
                        case "CENTER":
                            Point3d curCenter = new Point3d(
                                (curExt.MinPoint.X + curExt.MaxPoint.X) * 0.5,
                                (curExt.MinPoint.Y + curExt.MaxPoint.Y) * 0.5,
                                (curExt.MinPoint.Z + curExt.MaxPoint.Z) * 0.5);
                            disp = refTargetCenter - curCenter;
                            break;
                    }

                    if (disp.Length > 1e-6)
                    {
                        ent.TransformBy(Matrix3d.Displacement(disp));
                        if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams p))
                        {
                            p.Origin = p.Origin + disp;
                            SteelDataStorage.WriteParams(tr, ent, p);
                        }
                        movedCount++;
                    }
                }

                tr.Commit();
            }

            ed.WriteMessage($"\n[SteelStructureSuite] 已完成 {movedCount} 个构件的 [{mode}] 对齐。\n");
        }

        [CommandMethod("SS_DROPZ0", CommandFlags.Modal)]
        public void DropStructuresToZeroElevation()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            PromptSelectionResult psr = ed.GetSelection();
            if (psr.Status != PromptStatus.OK) return;

            int count = 0;
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in psr.Value.GetObjectIds())
                {
                    if (!(tr.GetObject(id, OpenMode.ForWrite) is Entity ent)) continue;
                    Extents3d ext = ent.GeometricExtents;
                    Vector3d dz = new Vector3d(0, 0, -ext.MinPoint.Z);
                    ent.TransformBy(Matrix3d.Displacement(dz));

                    if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams p))
                    {
                        p.Origin = new Point3d(p.Origin.X, p.Origin.Y, 0.0);
                        SteelDataStorage.WriteParams(tr, ent, p);
                    }
                    count++;
                }
                tr.Commit();
            }

            ed.WriteMessage($"\n[SteelStructureSuite] 已将 {count} 个钢结构构件底部标高归零至 Z = 0.000。\n");
        }

        [CommandMethod("SS_ARRAY", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void LinearArrayStructures()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            List<ObjectId> selectedIds = CollectSelectedEntities(ed, "\n请框选要三维阵列复制的参数化钢结构构件（支持多选/组合体）: ");
            if (selectedIds.Count == 0)
            {
                ed.WriteMessage("\n未选择任何构件。\n");
                return;
            }

            var sourceList = new List<SteelStructureParams>();
            var groupIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in selectedIds)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null)
                    {
                        sourceList.Add(p);
                        if (!string.IsNullOrWhiteSpace(p.AssemblyGroupId))
                            groupIds.Add(p.AssemblyGroupId);
                    }
                }
                tr.Commit();
            }

            if (sourceList.Count == 0)
            {
                ed.WriteMessage("\n所选对象中没有参数化钢结构构件。\n");
                return;
            }

            var win = new Array3DWindow(sourceList.Count, groupIds.Count, groupIds.Count > 0);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            bool newGroupPerCopy = win.AssignNewGroupPerCopy && groupIds.Count > 0;
            int copyIndex = 0;
            int totalCreated = 0;

            // 循环外预先读取已有组合体名称并解析起始编号，避免在循环内重复全库扫描
            var usedGroupNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int nextGroupSeq = 1;
            if (newGroupPerCopy)
            {
                List<AssemblyGroupService.GroupInfo> existingGroups = AssemblyGroupService.ScanAllGroups(db);
                foreach (var g in existingGroups)
                {
                    if (!string.IsNullOrWhiteSpace(g.GroupName))
                        usedGroupNames.Add(g.GroupName.Trim());
                }
                string firstSuggested = AssemblyGroupService.SuggestNextGroupName(db);
                if (firstSuggested.StartsWith("ZH-", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(firstSuggested.Substring(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    nextGroupSeq = parsed;
                }
            }

            using (DocumentLock dl = doc.LockDocument())
            {
                foreach (double dz in win.ZOffsets)
                {
                    foreach (double dy in win.YOffsets)
                    {
                        foreach (double dx in win.XOffsets)
                        {
                            if (Math.Abs(dx) < 1e-6 && Math.Abs(dy) < 1e-6 && Math.Abs(dz) < 1e-6)
                                continue;

                            copyIndex++;
                            Vector3d offset = new Vector3d(dx, dy, dz);

                            // 若勾选独立编组，为当前副本位置上的每个源组合体分配全新组号
                            var copyGroupMap = new Dictionary<string, Tuple<string, string>>(StringComparer.OrdinalIgnoreCase);
                            if (newGroupPerCopy)
                            {
                                foreach (string srcGid in groupIds)
                                {
                                    string newGid = Guid.NewGuid().ToString("N");
                                    string newGname;
                                    do
                                    {
                                        newGname = $"ZH-{nextGroupSeq:000}";
                                        nextGroupSeq++;
                                    }
                                    while (!usedGroupNames.Add(newGname));
                                    copyGroupMap[srcGid] = Tuple.Create(newGid, newGname);
                                }
                            }

                            foreach (SteelStructureParams src in sourceList)
                            {
                                SteelStructureParams copy = src.Clone();
                                copy.Tag = $"{src.Tag}-{copyIndex + 1}";
                                copy.Origin = src.Origin + offset;

                                if (newGroupPerCopy &&
                                    !string.IsNullOrWhiteSpace(src.AssemblyGroupId) &&
                                    copyGroupMap.TryGetValue(src.AssemblyGroupId, out var newGrp))
                                {
                                    copy.AssemblyGroupId = newGrp.Item1;
                                    copy.AssemblyGroupName = newGrp.Item2;
                                }

                                SteelStructureBuilder.AppendToCurrentDatabase(db, copy);
                                totalCreated++;
                            }
                        }
                    }
                }
            }

            ed.WriteMessage($"\n[SteelStructureSuite] 三维阵列完成：共在 {copyIndex} 处偏移位置生成 {totalCreated} 个构件。\n");
        }

        // ==================== 结构轴网 ====================

        [CommandMethod("SS_GRID", CommandFlags.Modal)]
        public void CreateAxisGrid() => OpenAxisGridWindow(AxisGridMode.TwoDimensional);

        [CommandMethod("SS_GRID2D", CommandFlags.Modal)]
        public void CreateAxisGrid2D() => OpenAxisGridWindow(AxisGridMode.TwoDimensional);

        [CommandMethod("SS_GRID3D", CommandFlags.Modal)]
        public void CreateAxisGrid3D() => OpenAxisGridWindow(AxisGridMode.ThreeDimensional);

        private static void OpenAxisGridWindow(AxisGridMode mode)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var win = new AxisGridWindow(mode);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            try
            {
                int created = AxisGridBuilder.Draw(doc, win.Parameters);
                AxisGridGeometry geometry = AxisGridPlanner.Build(win.Parameters);
                string modeText = win.Parameters.Mode == AxisGridMode.ThreeDimensional
                    ? $"三维（{win.Parameters.Levels.Count} 层标高、{geometry.VerticalAxisCount} 条竖向轴线）"
                    : "二维";
                doc.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] {modeText}轴网已生成：X 向 {geometry.XLabels.Count} 道、" +
                    $"Y 向 {geometry.YLabels.Count} 道轴线，共写入 {created} 个图元（图层 {AxisGridBuilder.LayerName}）。\n");
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite] 轴网生成失败：" + ex.Message + "\n");
            }
        }

        [CommandMethod("SS_GRID_EDIT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EditExistingAxisGrid()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            if (!TryPickAxisGrid(doc, ed, out ObjectId targetId, out AxisGridParams current, out string gridId))
            {
                ed.WriteMessage("\n未识别到结构轴网，请选择 SS_AXIS_GRID 图层上的轴网图元。\n");
                return;
            }

            var win = new AxisGridWindow(current);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            try
            {
                int erased = AxisGridBuilder.EraseGrid(doc, gridId);
                int created = AxisGridBuilder.Draw(doc, win.Parameters, gridId);
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] 结构轴网已整体更新：擦除旧图元 {erased} 个，重绘 {created} 个（整体标识 {gridId.Substring(0, Math.Min(8, gridId.Length))}）。\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 轴网更新失败：" + ex.Message + "\n");
            }
        }

        [CommandMethod("SS_GRID_COLUMNS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GenerateColumnsFromAxisGrid()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            if (!TryPickAxisGrid(doc, ed, out _, out AxisGridParams grid, out _))
            {
                ed.WriteMessage("\n未识别到结构轴网，请先选择 SS_AXIS_GRID 图层上的轴网图元。\n");
                return;
            }

            AxisGridGeometry geometry = AxisGridPlanner.Build(grid);
            int intersections = geometry.XLabels.Count * geometry.YLabels.Count;
            var win = new AxisGridSteelWindow(
                AxisGridSteelMode.Columns,
                $"当前轴网 X 向 {geometry.XLabels.Count} 道、Y 向 {geometry.YLabels.Count} 道，共 {intersections} 个交点。将在每个交点批量生成立柱。");
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            try
            {
                int created;
                using (DocumentLock dl = doc.LockDocument())
                {
                    created = AxisGridSteelService.GenerateColumns(doc.Database, grid, win.Options);
                }
                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite] 已按轴网批量生成立柱：共 {created} 根。\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 批量生柱失败：" + ex.Message + "\n");
            }
        }

        [CommandMethod("SS_GRID_BEAMS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GenerateBeamsFromAxisGrid()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            if (!TryPickAxisGrid(doc, ed, out _, out AxisGridParams grid, out _))
            {
                ed.WriteMessage("\n未识别到结构轴网，请先选择 SS_AXIS_GRID 图层上的轴网图元。\n");
                return;
            }

            AxisGridGeometry geometry = AxisGridPlanner.Build(grid);
            int spansX = Math.Max(0, geometry.XLabels.Count - 1) * geometry.YLabels.Count;
            int spansY = Math.Max(0, geometry.YLabels.Count - 1) * geometry.XLabels.Count;
            var win = new AxisGridSteelWindow(
                AxisGridSteelMode.Beams,
                $"当前轴网每层可生成 X 向横梁 {spansX} 根、Y 向横梁 {spansY} 根；三维轴网按全部楼层标高逐层生成。");
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            try
            {
                int created;
                using (DocumentLock dl = doc.LockDocument())
                {
                    created = AxisGridSteelService.GenerateBeams(doc.Database, grid, win.Options);
                }
                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite] 已按轴网批量生成横梁：共 {created} 根。\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 批量生梁失败：" + ex.Message + "\n");
            }
        }

        [CommandMethod("SS_GRID_PLATFORM", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GeneratePlatformFromColumns()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            var columns = new List<SteelStructureParams>();
            List<ObjectId> ids = CollectSelectedEntities(ed, "\n请框选用于生成平台钢板的型钢立柱（至少 2 根）: ");
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids.Distinct())
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                    if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null && p.StructureType == ParametricStructureType.SteelColumn)
                    {
                        columns.Add(p);
                    }
                }
                tr.Commit();
            }

            if (columns.Count < 2)
            {
                ed.WriteMessage("\n未选到足够的型钢立柱（至少 2 根），无法生成平台钢板。\n");
                return;
            }

            var win = new AxisGridSteelWindow(
                AxisGridSteelMode.Platform,
                $"已选择 {columns.Count} 根立柱，平台钢板将按其平面包络生成，厚度与材质如下。");
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            try
            {
                int created;
                using (DocumentLock dl = doc.LockDocument())
                {
                    created = AxisGridSteelService.GeneratePlatform(db, columns, win.Options);
                }
                ed.Regen();
                ed.WriteMessage(created > 0
                    ? "\n[SteelStructureSuite] 已由所选立柱生成整块平台钢板。\n"
                    : "\n[SteelStructureSuite] 平台钢板生成失败：立柱平面包络不足。\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 平台钢板生成失败：" + ex.Message + "\n");
            }
        }

        private static bool TryPickAxisGrid(
            Document doc, Editor ed,
            out ObjectId targetId, out AxisGridParams parameters, out string gridId)
        {
            targetId = ObjectId.Null;
            parameters = null;
            gridId = string.Empty;

            var ids = new List<ObjectId>();
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                ids.AddRange(implied.Value.GetObjectIds());
            }
            else
            {
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请选择结构轴网图元（轴线 / 轴号 / 标高）: "
                };
                PromptSelectionResult psr = ed.GetSelection(pso);
                if (psr.Status != PromptStatus.OK || psr.Value == null) return false;
                ids.AddRange(psr.Value.GetObjectIds());
            }

            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                    if (!string.Equals(ent.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (AxisGridStorage.TryReadParams(ent, out parameters, out gridId) && parameters != null)
                    {
                        targetId = id;
                        break;
                    }
                }
                tr.Commit();
            }

            return targetId.IsValid && parameters != null;
        }

        private static List<ObjectId> CollectSelectedEntities(Editor ed, string promptMessage)
        {
            var ids = new List<ObjectId>();
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                ids.AddRange(implied.Value.GetObjectIds());
                return ids;
            }

            PromptSelectionOptions pso = new PromptSelectionOptions
            {
                MessageForAdding = promptMessage
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status == PromptStatus.OK && psr.Value != null)
            {
                ids.AddRange(psr.Value.GetObjectIds());
            }
            return ids;
        }
    }
}
