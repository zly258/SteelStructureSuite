// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 宿主壁面侧向装配约束校验器（如 inner 焊在内壁、outer 焊在外壁），在几何门禁阶段拦截装反问题。
    /// </summary>
    public static class DslHostConstraintValidator
    {
        private sealed class HostRadialProfile
        {
            public List<double> Origin { get; set; }
            public List<double> Axis { get; set; }
            public double InnerRadiusMm { get; set; }
            public double OuterRadiusMm { get; set; }
            public bool IsSpherical { get; set; }
        }

        private static bool TryExtractHost(DslStructureSpec hostNode, IModelingIrOp hostOp, out HostRadialProfile profile)
        {
            profile = null;
            if (hostNode?.Placement?.Origin == null || hostNode.Placement.Origin.Count != 3) return false;

            if (hostOp is CreateProfileRevolutionOp rev && hostNode.ProfileRevolution != null)
            {
                var s = hostNode.ProfileRevolution;
                var axis = DslVectorMath.NormalizeUnit(s.Axis, "profileRevolution.axis");
                double rMin = double.PositiveInfinity, rMax = double.NegativeInfinity;
                if (s.Profile != null && s.Profile.Count > 0)
                {
                    foreach (var pt in s.Profile)
                    {
                        double r = s.RadiusMm + pt[0];
                        rMin = Math.Min(rMin, r);
                        rMax = Math.Max(rMax, r);
                    }
                }
                else if (s.CircularTube != null)
                {
                    double ro = s.CircularTube.OuterDiameterMm * 0.5;
                    rMin = s.RadiusMm - ro;
                    rMax = s.RadiusMm + ro;
                }
                else if (s.CurveSegments != null && s.CurveSegments.Count > 0)
                {
                    foreach (var seg in s.CurveSegments)
                    {
                        if (seg.Start != null && seg.Start.Count == 2) { rMin = Math.Min(rMin, s.RadiusMm + seg.Start[0]); rMax = Math.Max(rMax, s.RadiusMm + seg.Start[0]); }
                        if (seg.End != null && seg.End.Count == 2) { rMin = Math.Min(rMin, s.RadiusMm + seg.End[0]); rMax = Math.Max(rMax, s.RadiusMm + seg.End[0]); }
                        if (seg.Points != null)
                        {
                            foreach (var pt in seg.Points)
                                if (pt != null && pt.Count == 2) { rMin = Math.Min(rMin, s.RadiusMm + pt[0]); rMax = Math.Max(rMax, s.RadiusMm + pt[0]); }
                        }
                    }
                }
                if (double.IsInfinity(rMin) || double.IsInfinity(rMax)) return false;
                profile = new HostRadialProfile
                {
                    Origin = hostNode.Placement.Origin,
                    Axis = axis,
                    InnerRadiusMm = Math.Max(0.0, rMin),
                    OuterRadiusMm = Math.Max(0.0, rMax)
                };
                return true;
            }
            if (hostOp is CreateEllipsoidalHeadOp head)
            {
                profile = new HostRadialProfile
                {
                    Origin = hostNode.Placement.Origin,
                    Axis = DslVectorMath.NormalizeUnit(hostNode.EllipsoidalHead.Axis, "ellipsoidalHead.axis"),
                    InnerRadiusMm = head.InnerRadiusMm,
                    OuterRadiusMm = head.OuterRadiusMm
                };
                return true;
            }
            if (hostOp is CreateSphericalCapOp cap)
            {
                profile = new HostRadialProfile
                {
                    Origin = hostNode.Placement.Origin,
                    Axis = DslVectorMath.NormalizeUnit(hostNode.SphericalCap.Axis, "sphericalCap.axis"),
                    InnerRadiusMm = cap.InnerBaseRadiusMm,
                    OuterRadiusMm = hostNode.SphericalCap.BaseDiameterMm * 0.5
                };
                return true;
            }
            if (hostOp is CreateSphericalJointOp joint && hostNode.SphericalJoint != null)
            {
                double ro = hostNode.SphericalJoint.OuterDiameterMm * 0.5;
                double ri = Math.Max(0.0, ro - hostNode.SphericalJoint.WallThicknessMm);
                profile = new HostRadialProfile
                {
                    Origin = hostNode.Placement.Origin,
                    Axis = DslVectorMath.NormalizeUnit(hostNode.SphericalJoint.BoreAxis, "sphericalJoint.boreAxis"),
                    InnerRadiusMm = ri,
                    OuterRadiusMm = ro,
                    IsSpherical = true
                };
                return true;
            }
            if (hostOp is CreateCircularTubePathOp && hostNode.CircularTubePath != null)
            {
                var tp = hostNode.CircularTubePath;
                if (tp.HelixRadiusMm.HasValue)
                {
                    double ro = tp.OuterDiameterMm * 0.5;
                    profile = new HostRadialProfile
                    {
                        Origin = hostNode.Placement.Origin,
                        Axis = DslVectorMath.Cross(tp.AxisX, tp.AxisY),
                        InnerRadiusMm = Math.Max(0.0, tp.HelixRadiusMm.Value - ro),
                        OuterRadiusMm = tp.HelixRadiusMm.Value + ro
                    };
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetBounds(IModelingIrOp op, out double[][] bounds)
        {
            bounds = null;
            if (op is CreateProfileRevolutionOp rev && rev.Bounds != null) { bounds = rev.Bounds; return true; }
            if (op is CreateProfileExtrusionOp ext && ext.Bounds != null) { bounds = ext.Bounds; return true; }
            if (op is CreateEllipsoidalHeadOp head && head.Bounds != null) { bounds = head.Bounds; return true; }
            if (op is CreateSphericalCapOp cap && cap.Bounds != null) { bounds = cap.Bounds; return true; }
            if (op is CreateSphericalJointOp joint && joint.Bounds != null) { bounds = joint.Bounds; return true; }
            if (op is CreateCircularTubePathOp tube && tube.Bounds != null) { bounds = tube.Bounds; return true; }
            if (op is CreateWeldedGratingOp grating && grating.Bounds != null) { bounds = grating.Bounds; return true; }
            return false;
        }

        private static double RadialDistance(double[] p, HostRadialProfile host)
        {
            double dx = p[0] - host.Origin[0];
            double dy = p[1] - host.Origin[1];
            double dz = p[2] - host.Origin[2];
            if (host.IsSpherical)
                return Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double along = dx * host.Axis[0] + dy * host.Axis[1] + dz * host.Axis[2];
            double rx = dx - along * host.Axis[0];
            double ry = dy - along * host.Axis[1];
            double rz = dz - along * host.Axis[2];
            return Math.Sqrt(rx * rx + ry * ry + rz * rz);
        }

        private static bool TryGetChildRadialRange(DslStructureSpec node, IModelingIrOp op, HostRadialProfile host, out double dMin, out double dMax)
        {
            dMin = double.PositiveInfinity;
            dMax = double.NegativeInfinity;

            // 同轴回转件直接用解析径向区间，比 3D 包围盒角点更精确
            if (op is CreateProfileRevolutionOp && node?.ProfileRevolution != null && !host.IsSpherical)
            {
                var s = node.ProfileRevolution;
                var axis = DslVectorMath.NormalizeUnit(s.Axis, "profileRevolution.axis");
                double dotAxis = Math.Abs(DslVectorMath.Dot(axis, host.Axis));
                double dx = node.Placement.Origin[0] - host.Origin[0];
                double dy = node.Placement.Origin[1] - host.Origin[1];
                double dz = node.Placement.Origin[2] - host.Origin[2];
                double along = dx * host.Axis[0] + dy * host.Axis[1] + dz * host.Axis[2];
                double offX = dx - along * host.Axis[0];
                double offY = dy - along * host.Axis[1];
                double offZ = dz - along * host.Axis[2];
                double axisOffset = Math.Sqrt(offX * offX + offY * offY + offZ * offZ);
                if (dotAxis > 0.9999 && axisOffset < 1.0)
                {
                    if (s.Profile != null && s.Profile.Count > 0)
                    {
                        foreach (var pt in s.Profile)
                        {
                            double r = s.RadiusMm + pt[0];
                            dMin = Math.Min(dMin, r);
                            dMax = Math.Max(dMax, r);
                        }
                        return true;
                    }
                    if (s.CircularTube != null)
                    {
                        double ro = s.CircularTube.OuterDiameterMm * 0.5;
                        dMin = s.RadiusMm - ro;
                        dMax = s.RadiusMm + ro;
                        return true;
                    }
                }
            }

            if (TryGetBounds(op, out var b))
            {
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    double r = RadialDistance(new[] { b[ix][0], b[iy][1], b[iz][2] }, host);
                    dMin = Math.Min(dMin, r);
                    dMax = Math.Max(dMax, r);
                }
                // 同时检查包围盒中心点，避免跨轴包围盒仅角点在外
                double centerR = RadialDistance(new[] { (b[0][0] + b[1][0]) * 0.5, (b[0][1] + b[1][1]) * 0.5, (b[0][2] + b[1][2]) * 0.5 }, host);
                dMin = Math.Min(dMin, centerR);
                return true;
            }
            return false;
        }

        public static void Validate(DslStructureSpec node, DslStructureSpec hostNode, IModelingIrOp op, IModelingIrOp hostOp)
        {
            var hc = node?.HostConstraint;
            if (hc == null) return;
            if (string.IsNullOrWhiteSpace(hc.HostId))
                throw new DslFieldException("hostConstraint.hostId", "hostConstraint.hostId 不能为空。");
            if (hostNode == null)
                throw new DslFieldException("hostConstraint.hostId", $"hostConstraint 引用的宿主 \"{hc.HostId}\" 不存在或未排在当前节点之前。");
            string side = (hc.Side ?? string.Empty).Trim().ToLowerInvariant();
            if (side != "inner" && side != "outer")
                throw new DslFieldException("hostConstraint.side", $"hostConstraint.side 须为 \"inner\" 或 \"outer\"（当前为 \"{hc.Side}\"）。");

            double clearance = hc.ClearanceMm ?? 0.0;
            if (!DslVectorMath.Finite(clearance) || clearance < 0.0 || clearance > 1000.0)
                throw new DslFieldException("hostConstraint.clearanceMm", "hostConstraint.clearanceMm 须在 0~1000 mm 之间。");

            if (!TryExtractHost(hostNode, hostOp, out var hostProfile)) return;
            if (!TryGetChildRadialRange(node, op, hostProfile, out double dMin, out double dMax)) return;

            double tol = Math.Max(1.0, clearance);
            if (side == "inner")
            {
                double limit = hostProfile.InnerRadiusMm > 1e-3 ? hostProfile.InnerRadiusMm : hostProfile.OuterRadiusMm;
                if (dMax > limit + tol)
                {
                    throw new DslFieldException("hostConstraint.side",
                        $"构件 {node.Id} 声明位于宿主 {hostNode.Id} 内壁(inner)，但实际最大径向距离 {dMax:F1}mm 超出宿主内半径 {limit:F1}mm（疑似装反到外壁）。");
                }
            }
            else
            {
                if (dMin < hostProfile.OuterRadiusMm - tol)
                {
                    throw new DslFieldException("hostConstraint.side",
                        $"构件 {node.Id} 声明位于宿主 {hostNode.Id} 外壁(outer)，但实际最小径向距离 {dMin:F1}mm 落入宿主外半径 {hostProfile.OuterRadiusMm:F1}mm 以内（疑似装反到内壁）。");
                }
            }
        }
    }
}
