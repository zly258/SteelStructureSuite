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
            // 廉价类型早退 + 短生命周期正负缓存，避免对非参数化实体或重复悬停反复开启事务
            if (overruledSubject is Solid3d || overruledSubject is BlockReference)
            {
                return SteelDataStorage.IsParametricEntityFast((DBObject)overruledSubject);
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
            // 先保留原有实体捕捉点（翼缘角点、边线等），确保原有捕捉优先级与结果完全一致
            try
            {
                base.GetObjectSnapPoints(
                    entity, snapMode, gsSelectionMark, pickPoint, lastPoint, viewTransform, snapPoints, geometryIds);
            }
            catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[SteelOsnapOverrule] " + exSilent1.Message); }

            if (entity == null || snapPoints == null) return;
            if (!(entity is Solid3d || entity is BlockReference)) return;

            bool wantEnd = (snapMode & (ObjectSnapModes.ModeEnd | ObjectSnapModes.ModeCenter | ObjectSnapModes.ModeNode)) != 0;
            bool wantMid = (snapMode & (ObjectSnapModes.ModeMid | ObjectSnapModes.ModeCenter | ObjectSnapModes.ModeNode)) != 0;
            if (!wantEnd && !wantMid) return;

            // 同命令/同事务内复用缓存的截面中心捕捉点数组，零 XData 重复反序列化与零每帧 List 分配
            if (!SteelDataStorage.TryGetOrComputeSnapPoints(entity, out Point3d[] endCenters, out Point3d[] midCenters))
                return;

            if (wantEnd && endCenters != null)
            {
                for (int i = 0; i < endCenters.Length; i++)
                {
                    snapPoints.Add(endCenters[i]);
                }
            }
            if (wantMid && midCenters != null)
            {
                for (int i = 0; i < midCenters.Length; i++)
                {
                    snapPoints.Add(midCenters[i]);
                }
            }
        }
    }
}
