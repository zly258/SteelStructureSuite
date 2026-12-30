using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.BoundaryRepresentation;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// AutoCAD Solid3d 与独立 SteelHlrCli.exe（Manifold 精确消隐内核）之间的安全桥接层：
    /// 负责将真实 Solid3d 离散为三角网格并单次调用 CLI 提取四视图外形（直线/圆/圆弧/椭圆）。
    /// 任何环节不可用或异常均安全返回 false，交由上层无感回退原 C# HLR 兜底。
    /// </summary>
    internal static class ManifoldHlrAdapter
    {
        public static bool TryComputeFourViews(
            IReadOnlyList<SteelStructureBuilder.SolidMemberPart> parts,
            string title,
            out Dictionary<string, ManifoldHlrCliClient.HlrView2D> viewsByName,
            out string statusReason,
            ManifoldHlrCliClient.HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            viewsByName = null;
            statusReason = null;
            try
            {
                var client = ManifoldHlrCliClient.TryCreateDefault();
                if (client == null || !client.IsAvailable)
                {
                    statusReason = "未找到 SteelHlrCli.exe";
                    return false;
                }

                if (!TryExtractMeshParts(parts, out var meshParts) || meshParts.Count == 0)
                {
                    statusReason = "Solid3d 网格化为空";
                    return false;
                }

                var opts = options ?? new ManifoldHlrCliClient.HlrViewOptions
                {
                    FrontHidden = true,
                    SideHidden = true,
                    PlanHidden = true,
                    IsoHidden = false,
                    CreaseAngleDeg = 38.0,
                    FitCurves = true
                };

                if (!client.TryComputeFromMeshParts(
                    meshParts,
                    title ?? "Model",
                    out var views,
                    out string error,
                    viewsCsv: "front,side,plan,iso",
                    optionalOutDxfPath: null,
                    options: opts,
                    timeoutMs: timeoutMs))
                {
                    statusReason = "CLI 执行失败: " + error;
                    System.Diagnostics.Trace.TraceWarning("[ManifoldHlrAdapter] CLI 提取失败，将回退 C# 兜底: " + error);
                    return false;
                }

                viewsByName = new Dictionary<string, ManifoldHlrCliClient.HlrView2D>(StringComparer.OrdinalIgnoreCase);
                foreach (var v in views)
                {
                    if (v != null && !string.IsNullOrWhiteSpace(v.Name))
                        viewsByName[v.Name] = v;
                }
                if (viewsByName.Count == 0)
                {
                    statusReason = "CLI 返回空视图";
                    return false;
                }
                statusReason = "ok";
                return true;
            }
            catch (System.Exception ex)
            {
                statusReason = "异常: " + ex.Message;
                System.Diagnostics.Trace.TraceWarning("[ManifoldHlrAdapter] 异常，将回退 C# 兜底: " + ex.Message);
                viewsByName = null;
                return false;
            }
        }

        private static bool TryExtractMeshParts(
            IReadOnlyList<SteelStructureBuilder.SolidMemberPart> parts,
            out List<ManifoldHlrCliClient.HlrMeshPart> meshParts)
        {
            meshParts = new List<ManifoldHlrCliClient.HlrMeshPart>();
            if (parts == null || parts.Count == 0) return false;

            var ctrl = new Mesh2dControl
            {
                ElementShape = Element2dShape.AllTriangles,
                MaxSubdivisions = 24
            };
            var filter = new Mesh2dFilter();

            foreach (var part in parts)
            {
                if (part?.Solid == null || part.Solid.IsDisposed) continue;
                try
                {
                    var mp = new ManifoldHlrCliClient.HlrMeshPart();
                    var vertIndexMap = new Dictionary<string, int>(StringComparer.Ordinal);

                    int GetOrAddVertex(Point3d pt)
                    {
                        string key = string.Concat(
                            Math.Round(pt.X, 4).ToString("G12", System.Globalization.CultureInfo.InvariantCulture), ",",
                            Math.Round(pt.Y, 4).ToString("G12", System.Globalization.CultureInfo.InvariantCulture), ",",
                            Math.Round(pt.Z, 4).ToString("G12", System.Globalization.CultureInfo.InvariantCulture));
                        if (vertIndexMap.TryGetValue(key, out int existing))
                            return existing;
                        int idx = mp.Vertices.Count;
                        mp.Vertices.Add(new[] { pt.X, pt.Y, pt.Z });
                        vertIndexMap[key] = idx;
                        return idx;
                    }

                    using (var brep = new Brep(part.Solid))
                    {
                        filter.Insert(brep, ctrl);
                        using (var mesh = new Mesh2d(filter))
                        {
                            foreach (Element2d elem in mesh.Element2ds)
                            {
                                var nodes = elem.Nodes.ToList();
                                if (nodes.Count < 3) continue;
                                int i0 = GetOrAddVertex(nodes[0].Point);
                                for (int i = 1; i + 1 < nodes.Count; i++)
                                {
                                    int i1 = GetOrAddVertex(nodes[i].Point);
                                    int i2 = GetOrAddVertex(nodes[i + 1].Point);
                                    if (i0 != i1 && i1 != i2 && i0 != i2)
                                        mp.Triangles.Add(new[] { i0, i1, i2 });
                                }
                            }
                        }
                    }

                    if (mp.Vertices.Count >= 4 && mp.Triangles.Count >= 4)
                        meshParts.Add(mp);
                }
                catch (System.Exception ex)
                {
                    System.Diagnostics.Trace.TraceWarning("[ManifoldHlrAdapter] 单个实体网格化跳过: " + ex.Message);
                }
            }

            return meshParts.Count > 0;
        }
    }
}
