using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 详图轴网读取服务：从模型空间读取 SS_AXIS_GRID 图层上的轴线与轴号文字，
    /// 判断构件附近是否存在轴网，并把轴线裁剪、变换到详图平面视图坐标系。
    /// </summary>
    public static class AxisGridDetailService
    {
        /// <summary>
        /// 读取构件平面范围附近的轴网。无有效轴线时返回 null。
        /// </summary>
        public static AxisGridDetailPlan ReadNearbyPlan(
            Database sourceDb,
            double minX, double maxX, double minY, double maxY,
            double pad,
            double nearMargin = AxisGridDetailPlanner.DefaultNearMargin)
        {
            if (sourceDb == null) return null;

            var sourceLines = new List<AxisGridSourceLine>();
            var sourceTexts = new List<AxisGridSourceText>();

            try
            {
                using (Transaction tr = sourceDb.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(sourceDb.BlockTableId, OpenMode.ForRead);
                    if (!bt.Has(BlockTableRecord.ModelSpace)) return null;
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(
                        bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity)) continue;
                        if (!string.Equals(entity.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (entity is Line line)
                        {
                            double dx = line.EndPoint.X - line.StartPoint.X;
                            double dy = line.EndPoint.Y - line.StartPoint.Y;
                            if (Math.Sqrt(dx * dx + dy * dy) < 0.5) continue;

                            sourceLines.Add(new AxisGridSourceLine
                            {
                                X1 = line.StartPoint.X,
                                Y1 = line.StartPoint.Y,
                                X2 = line.EndPoint.X,
                                Y2 = line.EndPoint.Y
                            });
                        }
                        else if (entity is DBText text && !string.IsNullOrWhiteSpace(text.TextString))
                        {
                            sourceTexts.Add(new AxisGridSourceText
                            {
                                X = text.Position.X,
                                Y = text.Position.Y,
                                Text = text.TextString
                            });
                        }
                    }

                    tr.Commit();
                }
            }
            catch
            {
                return null;
            }

            return AxisGridDetailPlanner.Build(
                sourceLines, sourceTexts,
                minX, maxX, minY, maxY,
                pad, nearMargin);
        }

        /// <summary>把世界坐标轴网变换到详图平面视图坐标（单件详图为局部坐标）。</summary>
        public static AxisGridDetailPlan Transform(AxisGridDetailPlan plan, Matrix3d matrix)
        {
            if (plan == null || plan.IsEmpty) return plan;

            var result = new AxisGridDetailPlan();
            foreach (AxisGridDetailLine line in plan.Lines)
            {
                Point3d a = new Point3d(line.X1, line.Y1, 0).TransformBy(matrix);
                Point3d b = new Point3d(line.X2, line.Y2, 0).TransformBy(matrix);
                result.Lines.Add(new AxisGridDetailLine
                {
                    X1 = a.X,
                    Y1 = a.Y,
                    X2 = b.X,
                    Y2 = b.Y,
                    IsVertical = line.IsVertical,
                    Text = line.Text
                });
            }
            result.RecalculateBounds();
            return result;
        }
    }
}
