using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// 参数化钢结构中心点捕捉重写器：
    /// 为型钢立柱、直线型钢等三维实体向 AutoCAD 原生 OSNAP 注入截面中心端点与中心线中点，
    /// 解决实体棱角多、难以直接捕捉截面形心的问题（支持圆心/节点/端点/中点捕捉）。
    /// </summary>
    public class SteelOsnapOverrule : OsnapOverrule
    {
        public SteelOsnapOverrule()
        {
            SetCustomFilter();
        }

        public override bool IsApplicable(RXObject overruledSubject)
        {
            if (overruledSubject is Entity ent)
            {
                return SteelDataStorage.TryReadParamsFast(ent, out _);
            }
            return false;
        }

        public override void GetObjectSnapPoints(
            Entity entity,
            ObjectSnapModes snapMode,
            IntPtr gsSelectionMark,
            Point3d pickPoint,
            Point3d lastPoint,
            Matrix3d viewTransform,
            Point3dCollection snapPoints,
            IntegerCollection geometryIds)
        {
            // 先保留原有实体捕捉点（翼缘角点、边线等）
            try
            {
                base.GetObjectSnapPoints(
                    entity, snapMode, gsSelectionMark, pickPoint, lastPoint, viewTransform, snapPoints, geometryIds);
            }
            catch
            {
            }

            if (entity == null || snapPoints == null) return;

            bool wantEnd = (snapMode & (ObjectSnapModes.ModeEnd | ObjectSnapModes.ModeCenter | ObjectSnapModes.ModeNode)) != 0;
            bool wantMid = (snapMode & (ObjectSnapModes.ModeMid | ObjectSnapModes.ModeCenter | ObjectSnapModes.ModeNode)) != 0;
            if (!wantEnd && !wantMid) return;

            if (!SteelDataStorage.TryReadParamsFast(entity, out SteelStructureParams p) || p == null)
                return;

            SteelStructureBuilder.GetCenterSnapPoints(p, out List<Point3d> endCenters, out List<Point3d> midCenters);

            if (wantEnd && endCenters != null)
            {
                foreach (Point3d pt in endCenters)
                {
                    snapPoints.Add(pt);
                }
            }
            if (wantMid && midCenters != null)
            {
                foreach (Point3d pt in midCenters)
                {
                    snapPoints.Add(pt);
                }
            }
        }
    }
}
