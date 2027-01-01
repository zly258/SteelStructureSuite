// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// DSL 原生阵列与镜像展开器：支持 polarArray（环形阵列）、linearArray（线性阵列）、mirror（平面镜像），
    /// 避免大罐加强筋、托架、角钢圈、对称构件手工展开成上千个静态节点。
    /// </summary>
    public static class DslPatternExpander
    {
        private static DslStructureSpec CloneSpec(DslStructureSpec source)
        {
            string json = DslJsonCodec.SerializeWithDataContract(source);
            var copy = DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(json);
            copy.Pattern = null;
            return copy;
        }

        private static void TransformSpecPointsAndVectors(
            DslStructureSpec spec,
            Func<IList<double>, List<double>> mapPoint,
            Func<IList<double>, List<double>> mapVector,
            double? zRotationDegDelta,
            bool isMirror)
        {
            if (spec.Placement?.Origin != null && spec.Placement.Origin.Count == 3)
                spec.Placement.Origin = mapPoint(spec.Placement.Origin);
            if (zRotationDegDelta.HasValue && spec.Placement != null &&
                spec.ProfileExtrusion == null && spec.ProfileRevolution == null &&
                spec.SphericalCap == null && spec.EllipsoidalHead == null &&
                spec.TankShell == null && spec.TankSpiralStair == null &&
                spec.TankRoofPlatform == null && spec.SaddleSupport == null &&
                spec.SphericalJoint == null && spec.CircularTubePath == null)
            {
                spec.Placement.RotationDeg = spec.Placement.RotationDeg.GetValueOrDefault() + zRotationDegDelta.Value;
            }

            if (spec.ProfileExtrusion != null)
            {
                var pe = spec.ProfileExtrusion;
                pe.AxisX = mapVector(pe.AxisX);
                pe.AxisY = mapVector(pe.AxisY);
                pe.Direction = mapVector(pe.Direction);
                if (isMirror)
                {
                    // 镜像后保持右手系与正挤出体积：翻转 AxisY 并逆序 Profile（同时取反 Bulge）
                    pe.AxisY = new List<double> { -pe.AxisY[0], -pe.AxisY[1], -pe.AxisY[2] };
                    if (pe.Profile != null && pe.Profile.Count > 0)
                    {
                        var rev = new List<List<double>>(pe.Profile.Count);
                        for (int i = pe.Profile.Count - 1; i >= 0; i--)
                            rev.Add(new List<double> { pe.Profile[i][0], -pe.Profile[i][1] });
                        pe.Profile = rev;
                    }
                    if (pe.ProfileBulges != null && pe.ProfileBulges.Count > 0)
                    {
                        var revB = new List<double>(pe.ProfileBulges.Count);
                        for (int i = pe.ProfileBulges.Count - 1; i >= 0; i--)
                            revB.Add(-pe.ProfileBulges[i]);
                        pe.ProfileBulges = revB;
                    }
                    if (pe.Holes != null)
                    {
                        foreach (var hole in pe.Holes)
                            if (hole != null && hole.Count >= 2) hole[1] = -hole[1];
                    }
                }
                if (pe.ClipPlanes != null)
                {
                    foreach (var cp in pe.ClipPlanes)
                    {
                        cp.Point = mapPoint(cp.Point);
                        cp.Normal = mapVector(cp.Normal);
                    }
                }
                if (pe.TransverseBores != null)
                {
                    foreach (var b in pe.TransverseBores)
                    {
                        b.Center = mapPoint(b.Center);
                        b.Axis = mapVector(b.Axis);
                    }
                }
            }

            if (spec.ProfileRevolution != null)
            {
                var pr = spec.ProfileRevolution;
                pr.Axis = mapVector(pr.Axis);
                pr.RadialDirection = mapVector(pr.RadialDirection);
                if (isMirror)
                {
                    pr.SweepDeg = -pr.SweepDeg;
                }
            }

            if (spec.EllipsoidalHead != null)
                spec.EllipsoidalHead.Axis = mapVector(spec.EllipsoidalHead.Axis);

            if (spec.SphericalCap != null)
                spec.SphericalCap.Axis = mapVector(spec.SphericalCap.Axis);

            if (spec.SphericalJoint != null)
                spec.SphericalJoint.BoreAxis = mapVector(spec.SphericalJoint.BoreAxis);

            if (spec.CircularTubePath != null)
            {
                var tp = spec.CircularTubePath;
                tp.AxisX = mapVector(tp.AxisX);
                tp.AxisY = mapVector(tp.AxisY);
                if (isMirror)
                {
                    tp.AxisY = new List<double> { -tp.AxisY[0], -tp.AxisY[1], -tp.AxisY[2] };
                    if (tp.Points != null)
                    {
                        foreach (var pt in tp.Points)
                            if (pt != null && pt.Count == 2) pt[1] = -pt[1];
                    }
                    if (tp.HelixSweepDeg.HasValue)
                        tp.HelixSweepDeg = -tp.HelixSweepDeg.Value;
                }
            }

            if (spec.ClippedSteelStock != null && spec.ClippedSteelStock.ClipPlanes != null)
            {
                foreach (var cp in spec.ClippedSteelStock.ClipPlanes)
                {
                    cp.Point = mapPoint(cp.Point);
                    cp.Normal = mapVector(cp.Normal);
                }
            }
        }

        private static bool IsFiniteVec3(IList<double> v) =>
            v != null && v.Count == 3 && v.All(DslVectorMath.Finite);

        private static void Fail(DslValidationReport report, string nodeId, string path, string message)
        {
            report.Diagnostics.Add(new DslDiagnostic
            {
                Code = "DSL-GEOM-001",
                Severity = CheckSeverity.Fail,
                NodeId = nodeId ?? string.Empty,
                Path = path,
                Message = message
            });
        }

        public static List<DslStructureSpec> ExpandStructures(List<DslStructureSpec> structures, DslValidationReport report)
        {
            if (structures == null) return new List<DslStructureSpec>();
            var output = new List<DslStructureSpec>(structures.Count);
            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int idx = 0; idx < structures.Count; idx++)
            {
                var src = structures[idx];
                if (src == null) continue;
                string basePath = $"$.structures[{idx}].pattern";
                if (src.Pattern == null)
                {
                    output.Add(src);
                    if (!string.IsNullOrWhiteSpace(src.Id)) usedIds.Add(src.Id);
                    continue;
                }

                var pat = src.Pattern;
                string type = (pat.Type ?? string.Empty).Trim();
                try
                {
                    if (type == "polarArray")
                    {
                        int count = pat.Count ?? 0;
                        if (count < 2 || count > 512)
                            throw new DslFieldException("pattern.count", "polarArray count 须在 2~512 之间。");
                        if (!IsFiniteVec3(pat.AxisOrigin))
                            throw new DslFieldException("pattern.axisOrigin", "polarArray axisOrigin 须为 3 个有限坐标。");
                        var axis = DslVectorMath.NormalizeUnit(pat.Axis, "pattern.axis");
                        double stepDeg = pat.StepAngleDeg.HasValue
                            ? pat.StepAngleDeg.Value
                            : (pat.TotalAngleDeg.HasValue ? pat.TotalAngleDeg.Value / count : 360.0 / count);
                        if (!DslVectorMath.Finite(stepDeg) || Math.Abs(stepDeg) < 1e-4)
                            throw new DslFieldException("pattern.stepAngleDeg", "polarArray 角度步长须为非零有限值。");
                        bool pureZAxis = Math.Abs(axis[0]) < 1e-4 && Math.Abs(axis[1]) < 1e-4 && Math.Abs(Math.Abs(axis[2]) - 1.0) < 1e-4;

                        for (int i = 0; i < count; i++)
                        {
                            var item = CloneSpec(src);
                            item.Id = i == 0 ? src.Id : $"{src.Id}__P{i}";
                            if (i > 0)
                            {
                                double angDeg = stepDeg * i;
                                double angRad = angDeg * Math.PI / 180.0;
                                TransformSpecPointsAndVectors(
                                    item,
                                    pt => DslVectorMath.RotatePoint(pt, pat.AxisOrigin, axis, angRad),
                                    vec => DslVectorMath.RotateVector(vec, axis, angRad),
                                    pureZAxis ? (double?)(angDeg * Math.Sign(axis[2])) : null,
                                    isMirror: false);
                            }
                            output.Add(item);
                            usedIds.Add(item.Id);
                        }
                    }
                    else if (type == "linearArray")
                    {
                        int count = pat.Count ?? 0;
                        if (count < 2 || count > 512)
                            throw new DslFieldException("pattern.count", "linearArray count 须在 2~512 之间。");
                        var dir = DslVectorMath.NormalizeUnit(pat.Direction, "pattern.direction");
                        double spacing = pat.SpacingMm ?? 0.0;
                        if (!DslVectorMath.Finite(spacing) || spacing <= 0.0 || spacing > 1e6)
                            throw new DslFieldException("pattern.spacingMm", "linearArray spacingMm 须为大于 0 的有限值。");

                        for (int i = 0; i < count; i++)
                        {
                            var item = CloneSpec(src);
                            item.Id = i == 0 ? src.Id : $"{src.Id}__P{i}";
                            if (i > 0)
                            {
                                double d = spacing * i;
                                double dx = dir[0] * d, dy = dir[1] * d, dz = dir[2] * d;
                                TransformSpecPointsAndVectors(
                                    item,
                                    pt => new List<double> { pt[0] + dx, pt[1] + dy, pt[2] + dz },
                                    vec => new List<double> { vec[0], vec[1], vec[2] },
                                    null,
                                    isMirror: false);
                            }
                            output.Add(item);
                            usedIds.Add(item.Id);
                        }
                    }
                    else if (type == "mirror")
                    {
                        if (!IsFiniteVec3(pat.PlanePoint))
                            throw new DslFieldException("pattern.planePoint", "mirror planePoint 须为 3 个有限坐标。");
                        var normal = DslVectorMath.NormalizeUnit(pat.PlaneNormal, "pattern.planeNormal");
                        bool keepSource = pat.KeepSource ?? true;
                        if (keepSource)
                        {
                            var orig = CloneSpec(src);
                            output.Add(orig);
                            usedIds.Add(orig.Id);
                        }
                        var mirrored = CloneSpec(src);
                        mirrored.Id = keepSource ? $"{src.Id}__M" : src.Id;
                        TransformSpecPointsAndVectors(
                            mirrored,
                            pt => DslVectorMath.MirrorPoint(pt, pat.PlanePoint, normal),
                            vec => DslVectorMath.MirrorVector(vec, normal),
                            null,
                            isMirror: true);
                        output.Add(mirrored);
                        usedIds.Add(mirrored.Id);
                    }
                    else
                    {
                        throw new DslFieldException("pattern.type", $"不支持的阵列/镜像类型 \"{type}\"，仅支持 polarArray / linearArray / mirror。");
                    }
                }
                catch (DslFieldException fex)
                {
                    Fail(report, src.Id, $"$.structures[{idx}].{fex.FieldPath}", fex.Message);
                    output.Add(CloneSpec(src));
                }
                catch (Exception ex)
                {
                    Fail(report, src.Id, basePath, ex.Message);
                    output.Add(CloneSpec(src));
                }
            }
            return output;
        }
    }
}
