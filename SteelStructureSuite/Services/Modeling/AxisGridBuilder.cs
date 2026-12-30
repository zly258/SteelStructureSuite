using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Models;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 结构轴网绘制服务：把 <see cref="AxisGridPlanner"/> 计算出的轴线、轴号气泡与标高标签写入模型空间。
    /// 全部图元放在独立图层 SS_AXIS_GRID，并写入同一轴网整体标识，双击任一图元即可整体改参。
    /// </summary>
    public static class AxisGridBuilder
    {
        public const string LayerName = "SS_AXIS_GRID";
        private const string TextStyleName = "SS_AXIS_GRID_TXT";

        /// <summary>最近一次绘制的轴网整体标识，供命令回显编组与后续引用。</summary>
        public static string LastGridId { get; private set; } = string.Empty;

        public static int Draw(Document doc, AxisGridParams parameters)
            => Draw(doc, parameters, null);

        public static int Draw(Document doc, AxisGridParams parameters, string gridId)
        {
            if (doc == null || parameters == null) return 0;
            string invalid = parameters.Validate();
            if (invalid != null) throw new InvalidOperationException(invalid);

            string resolvedId = string.IsNullOrWhiteSpace(gridId)
                ? Guid.NewGuid().ToString("N")
                : gridId.Trim();
            LastGridId = resolvedId;

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);
            Database db = doc.Database;
            int created = 0;

            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                // 不改变当前图层与文字样式，仅把本功能图元显式指定到专用图层/样式
                ObjectId textStyleId = EnsureTextStyle(db, tr);
                EnsureLayer(db, tr);

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(
                    bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                var entityIds = new List<ObjectId>();

                void AppendNew(Entity entity)
                {
                    entity.Layer = LayerName;
                    entity.ColorIndex = 8;
                    ObjectId id = ms.AppendEntity(entity);
                    tr.AddNewlyCreatedDBObject(entity, true);
                    entityIds.Add(id);
                    created++;
                }

                foreach (AxisGridSegment segment in geometry.Segments)
                {
                    AppendNew(new Line(ToPoint(segment.Start), ToPoint(segment.End)));
                }

                foreach (AxisGridBubble bubble in geometry.Bubbles)
                {
                    AppendNew(new Circle(ToPoint(bubble.Center), Vector3d.ZAxis, bubble.Radius));

                    AxisGridPoint center = bubble.Center;
                    AppendNew(new DBText
                    {
                        TextString = bubble.Text ?? string.Empty,
                        Height = geometry.TextHeight,
                        TextStyleId = textStyleId,
                        Position = ToPoint(center),
                        HorizontalMode = TextHorizontalMode.TextCenter,
                        VerticalMode = TextVerticalMode.TextVerticalMid,
                        AlignmentPoint = ToPoint(center),
                        WidthFactor = 0.8
                    });
                }

                foreach (AxisGridLevelLabel label in geometry.LevelLabels)
                {
                    if (label.HasLeader)
                    {
                        AppendNew(new Line(ToPoint(label.LeaderStart), ToPoint(label.Position)));
                    }

                    AppendNew(new DBText
                    {
                        TextString = label.Text ?? string.Empty,
                        Height = geometry.TextHeight * 0.9,
                        TextStyleId = textStyleId,
                        Position = ToPoint(label.Position)
                    });
                }

                // 为每个轴网图元写入同一整体标识与参数，支持双击整体改参与联动擦除
                int paramsWritten = 0;
                foreach (ObjectId id in entityIds)
                {
                    if (tr.GetObject(id, OpenMode.ForWrite, false) is DBObject obj)
                    {
                        AxisGridStorage.WriteParams(tr, obj, parameters, resolvedId);
                        if (obj is Entity gridEntity &&
                            AxisGridStorage.TryGetEntityAnchor(gridEntity, out Point3d anchor))
                        {
                            AxisGridStorage.WriteAnchor(tr, obj, anchor);
                        }
                        paramsWritten++;
                    }
                }
                if (paramsWritten != entityIds.Count)
                {
                    throw new InvalidOperationException(
                        $"轴网参数写入不一致：应写入 {entityIds.Count} 个图元，实际写入 {paramsWritten} 个，已中止事务以避免残留无参数图元。");
                }

                CreateMemberGroup(tr, db, resolvedId, entityIds);

                tr.Commit();
            }

            return created;
        }

        /// <summary>整体擦除指定标识的结构轴网（含成员编组），返回擦除图元数量。</summary>
        public static int EraseGrid(Document doc, string gridId)
        {
            if (doc == null || string.IsNullOrWhiteSpace(gridId)) return 0;
            Database db = doc.Database;
            int erased = 0;

            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                EraseMemberGroup(tr, db, gridId);

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (bt.Has(BlockTableRecord.ModelSpace))
                {
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(
                        bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                    var targets = new List<ObjectId>();
                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity)) continue;
                        if (!string.Equals(entity.Layer, LayerName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (AxisGridStorage.TryReadGridId(entity, out string idOfEntity) &&
                            string.Equals(idOfEntity, gridId, StringComparison.OrdinalIgnoreCase))
                        {
                            targets.Add(id);
                        }
                    }

                    foreach (ObjectId id in targets)
                    {
                        if (tr.GetObject(id, OpenMode.ForWrite, false) is Entity entity && !entity.IsErased)
                        {
                            entity.Erase(true);
                            erased++;
                        }
                    }
                }

                tr.Commit();
            }

            return erased;
        }

        private static string GroupName(string gridId)
            => "SSGRID-" + (gridId.Length > 12 ? gridId.Substring(0, 12) : gridId);

        private static void CreateMemberGroup(Transaction tr, Database db, string gridId, List<ObjectId> entityIds)
        {
            if (entityIds == null || entityIds.Count == 0) return;
            try
            {
                var dict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                dict.UpgradeOpen();

                string name = GroupName(gridId);
                if (dict.Contains(name))
                {
                    var old = (Group)tr.GetObject(dict.GetAt(name), OpenMode.ForWrite);
                    old.Erase();
                }

                var group = new Group(name, true);
                foreach (ObjectId id in entityIds) group.Append(id);
                dict.SetAt(name, group);
                tr.AddNewlyCreatedDBObject(group, true);
            }
            catch
            {
                // 编组失败不影响轴网可用性：双击仍按整体标识批量处理
            }
        }

        private static void EraseMemberGroup(Transaction tr, Database db, string gridId)
        {
            try
            {
                var dict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                string name = GroupName(gridId);
                if (!dict.Contains(name)) return;

                dict.UpgradeOpen();
                var group = (Group)tr.GetObject(dict.GetAt(name), OpenMode.ForWrite);
                group.Erase();
            }
            catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[AxisGridBuilder] " + exSilent1.Message); }
        }

        private static Point3d ToPoint(AxisGridPoint p) => new Point3d(p.X, p.Y, p.Z);

        private static void EnsureLayer(Database db, Transaction tr)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(LayerName)) return;

            lt.UpgradeOpen();
            var record = new LayerTableRecord
            {
                Name = LayerName,
                Color = Color.FromColorIndex(ColorMethod.ByAci, 8)
            };
            lt.Add(record);
            tr.AddNewlyCreatedDBObject(record, true);
        }

        private static ObjectId EnsureTextStyle(Database db, Transaction tr)
        {
            TextStyleTable st = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (st.Has(TextStyleName)) return st[TextStyleName];

            st.UpgradeOpen();
            var record = new TextStyleTableRecord
            {
                Name = TextStyleName,
                Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor("宋体", false, false, 134, 2)
            };
            ObjectId id = st.Add(record);
            tr.AddNewlyCreatedDBObject(record, true);
            return id;
        }
    }
}
