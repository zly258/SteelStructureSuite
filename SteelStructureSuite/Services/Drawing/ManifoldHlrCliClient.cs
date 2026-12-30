// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 进程外调用独立打包的 SteelHlrCli.exe（基于 Manifold3D 精确消隐内核，运行时零 Python 依赖），
    /// 仅负责提取二维外形图元（直线/圆/圆弧/椭圆，支持分视图隐藏线开关），标注仍由 AutoCAD/ZWCAD 端完成。
    /// 兼容 .NET Framework 4.8（AutoCAD 2019-2024 / ZWCAD）与 .NET 8（AutoCAD 2025-2026）。
    /// </summary>
    public sealed class ManifoldHlrCliClient
    {
        public sealed class HlrViewOptions
        {
            public bool FrontHidden { get; set; } = true;
            public bool SideHidden { get; set; } = true;
            public bool PlanHidden { get; set; } = true;
            public bool IsoHidden { get; set; } = false;
            public double CreaseAngleDeg { get; set; } = 38.0;
            public bool FitCurves { get; set; } = true;

            public string ToHiddenViewsArg()
            {
                var list = new List<string>();
                if (FrontHidden) list.Add("front");
                if (SideHidden) list.Add("side");
                if (PlanHidden) list.Add("plan");
                if (IsoHidden) list.Add("iso");
                return list.Count == 0 ? "none" : string.Join(",", list);
            }
        }

        public sealed class HlrMeshPart
        {
            public List<double[]> Vertices { get; } = new List<double[]>();
            public List<int[]> Triangles { get; } = new List<int[]>();
        }

        public sealed class HlrSegment2D
        {
            public double X0 { get; set; }
            public double Y0 { get; set; }
            public double X1 { get; set; }
            public double Y1 { get; set; }
        }

        public sealed class HlrArc2D
        {
            public double Cx { get; set; }
            public double Cy { get; set; }
            public double Radius { get; set; }
            public double StartDeg { get; set; }
            public double EndDeg { get; set; }
            public bool IsFullCircle { get; set; }
        }

        public sealed class HlrEllipse2D
        {
            public double Cx { get; set; }
            public double Cy { get; set; }
            public double MajorDx { get; set; }
            public double MajorDy { get; set; }
            public double Ratio { get; set; }
            public double StartParam { get; set; }
            public double EndParam { get; set; }
            public bool IsFull { get; set; }
        }

        public sealed class HlrView2D
        {
            public string Name { get; set; }
            public string Title { get; set; }
            public double MinX { get; set; }
            public double MinY { get; set; }
            public double MaxX { get; set; }
            public double MaxY { get; set; }
            public List<HlrSegment2D> Visible { get; } = new List<HlrSegment2D>();
            public List<HlrSegment2D> Hidden { get; } = new List<HlrSegment2D>();
            public List<HlrArc2D> VisibleArcs { get; } = new List<HlrArc2D>();
            public List<HlrArc2D> HiddenArcs { get; } = new List<HlrArc2D>();
            public List<HlrEllipse2D> VisibleEllipses { get; } = new List<HlrEllipse2D>();
            public List<HlrEllipse2D> HiddenEllipses { get; } = new List<HlrEllipse2D>();
        }

        private readonly string _cliExePath;

        public string CliExePath => _cliExePath;

        public bool IsAvailable => !string.IsNullOrWhiteSpace(_cliExePath) && File.Exists(_cliExePath);

        public ManifoldHlrCliClient(string cliExePath)
        {
            if (string.IsNullOrWhiteSpace(cliExePath))
                throw new ArgumentException("SteelHlrCli.exe 路径不能为空。", nameof(cliExePath));
            _cliExePath = cliExePath;
        }

        /// <summary>
        /// 按标准部署顺序自动定位独立打包的 SteelHlrCli.exe（插件目录、Contents 上级目录、仓库 dist 目录）。
        /// </summary>
        public static string TryResolveDefaultExePath()
        {
            try
            {
                string asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
                var candidates = new List<string>
                {
                    Path.Combine(asmDir, "SteelHlrCli", "SteelHlrCli.exe"),
                    Path.Combine(asmDir, "SteelHlrCli.exe"),
                    Path.Combine(asmDir, "..", "SteelHlrCli", "SteelHlrCli.exe"),
                    Path.Combine(asmDir, "..", "..", "SteelHlrCli", "SteelHlrCli.exe"),
                    Path.Combine(asmDir, "..", "..", "..", "dist", "SteelHlrCli", "SteelHlrCli.exe"),
                    Path.Combine(asmDir, "..", "..", "..", "..", "dist", "SteelHlrCli", "SteelHlrCli.exe")
                };

                foreach (string c in candidates)
                {
                    string full = Path.GetFullPath(c);
                    if (File.Exists(full))
                        return full;
                }
            }
            catch (Exception ex)
            {
                Trace.TraceWarning("[ManifoldHlrCliClient] 定位 SteelHlrCli.exe 失败: " + ex.Message);
            }
            return null;
        }

        /// <summary>
        /// 创建使用默认定位路径的客户端实例；未部署时返回 null。
        /// </summary>
        public static ManifoldHlrCliClient TryCreateDefault()
        {
            string exe = TryResolveDefaultExePath();
            return string.IsNullOrWhiteSpace(exe) ? null : new ManifoldHlrCliClient(exe);
        }

        public bool TryComputeFromMeshParts(
            IReadOnlyList<HlrMeshPart> parts,
            string title,
            out List<HlrView2D> views,
            out string error,
            string viewsCsv = "front,side,plan,iso",
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            views = null;
            error = null;
            try
            {
                views = ComputeFromMeshParts(parts, title, viewsCsv, optionalOutDxfPath, options, timeoutMs);
                return views != null && views.Count > 0;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Trace.TraceWarning("[ManifoldHlrCliClient] Mesh HLR 失败: " + ex.Message);
                return false;
            }
        }

        public List<HlrView2D> ComputeFromMeshParts(
            IReadOnlyList<HlrMeshPart> parts,
            string title = null,
            string viewsCsv = "front,side,plan,iso",
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            if (parts == null || parts.Count == 0)
                throw new ArgumentException("网格零件列表不能为空。", nameof(parts));

            options = options ?? new HlrViewOptions();
            string workDir = CreateWorkDir();
            try
            {
                string meshFile = Path.Combine(workDir, "mesh.json");
                string outJsonFile = Path.Combine(workDir, "hlr_result.json");
                WriteMeshJson(meshFile, title ?? "Model", parts);

                var sb = new StringBuilder();
                sb.Append("--mesh-json ").Append(Quote(meshFile));
                if (!string.IsNullOrWhiteSpace(viewsCsv))
                    sb.Append(" --views ").Append(Quote(viewsCsv));
                sb.Append(" --hidden-views ").Append(Quote(options.ToHiddenViewsArg()));
                sb.Append(" --crease-angle ").Append(options.CreaseAngleDeg.ToString(CultureInfo.InvariantCulture));
                if (!options.FitCurves) sb.Append(" --no-fit-curves");
                sb.Append(" --out-json ").Append(Quote(outJsonFile));
                if (!string.IsNullOrWhiteSpace(optionalOutDxfPath))
                    sb.Append(" --out-dxf ").Append(Quote(optionalOutDxfPath));

                RunCli(sb.ToString(), timeoutMs);
                return ParseResultJson(File.ReadAllText(outJsonFile, Encoding.UTF8));
            }
            finally
            {
                SafeDeleteDirectory(workDir);
            }
        }

        public bool TryComputeFromParametricType(
            string structureTypeKey,
            string paramsJson,
            out List<HlrView2D> views,
            out string error,
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            views = null;
            error = null;
            try
            {
                views = ComputeFromParametricType(structureTypeKey, paramsJson, optionalOutDxfPath, options, timeoutMs);
                return views != null && views.Count > 0;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Trace.TraceWarning("[ManifoldHlrCliClient] 参数化类型 HLR 失败: " + ex.Message);
                return false;
            }
        }

        public List<HlrView2D> ComputeFromParametricType(
            string structureTypeKey,
            string paramsJson,
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            options = options ?? new HlrViewOptions();
            string workDir = CreateWorkDir();
            try
            {
                string paramsFile = Path.Combine(workDir, "params.json");
                string outJsonFile = Path.Combine(workDir, "hlr_result.json");
                File.WriteAllText(paramsFile, string.IsNullOrWhiteSpace(paramsJson) ? "{}" : paramsJson, Encoding.UTF8);

                var sb = new StringBuilder();
                sb.Append("--type ").Append(Quote(structureTypeKey));
                sb.Append(" --params ").Append(Quote(paramsFile));
                sb.Append(" --hidden-views ").Append(Quote(options.ToHiddenViewsArg()));
                sb.Append(" --crease-angle ").Append(options.CreaseAngleDeg.ToString(CultureInfo.InvariantCulture));
                if (!options.FitCurves) sb.Append(" --no-fit-curves");
                sb.Append(" --out-json ").Append(Quote(outJsonFile));
                if (!string.IsNullOrWhiteSpace(optionalOutDxfPath))
                    sb.Append(" --out-dxf ").Append(Quote(optionalOutDxfPath));

                RunCli(sb.ToString(), timeoutMs);
                return ParseResultJson(File.ReadAllText(outJsonFile, Encoding.UTF8));
            }
            finally
            {
                SafeDeleteDirectory(workDir);
            }
        }

        public bool TryComputeFromDslFile(
            string dslJsonPath,
            out List<HlrView2D> views,
            out string error,
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            views = null;
            error = null;
            try
            {
                views = ComputeFromDslFile(dslJsonPath, optionalOutDxfPath, options, timeoutMs);
                return views != null && views.Count > 0;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Trace.TraceWarning("[ManifoldHlrCliClient] DSL HLR 失败: " + ex.Message);
                return false;
            }
        }

        public List<HlrView2D> ComputeFromDslFile(
            string dslJsonPath,
            string optionalOutDxfPath = null,
            HlrViewOptions options = null,
            int timeoutMs = 60000)
        {
            options = options ?? new HlrViewOptions();
            string workDir = CreateWorkDir();
            try
            {
                string outJsonFile = Path.Combine(workDir, "hlr_result.json");
                var sb = new StringBuilder();
                sb.Append("--dsl ").Append(Quote(dslJsonPath));
                sb.Append(" --hidden-views ").Append(Quote(options.ToHiddenViewsArg()));
                sb.Append(" --crease-angle ").Append(options.CreaseAngleDeg.ToString(CultureInfo.InvariantCulture));
                if (!options.FitCurves) sb.Append(" --no-fit-curves");
                sb.Append(" --out-json ").Append(Quote(outJsonFile));
                if (!string.IsNullOrWhiteSpace(optionalOutDxfPath))
                    sb.Append(" --out-dxf ").Append(Quote(optionalOutDxfPath));

                RunCli(sb.ToString(), timeoutMs);
                return ParseResultJson(File.ReadAllText(outJsonFile, Encoding.UTF8));
            }
            finally
            {
                SafeDeleteDirectory(workDir);
            }
        }

        private static void WriteMeshJson(string path, string title, IReadOnlyList<HlrMeshPart> parts)
        {
            var inv = CultureInfo.InvariantCulture;
            using (var sw = new StreamWriter(path, false, new UTF8Encoding(false)))
            {
                sw.Write("{\"title\":\"");
                sw.Write(EscapeJson(title));
                sw.Write("\",\"parts\":[");
                for (int p = 0; p < parts.Count; p++)
                {
                    if (p > 0) sw.Write(',');
                    var part = parts[p];
                    sw.Write("{\"verts\":[");
                    for (int i = 0; i < part.Vertices.Count; i++)
                    {
                        if (i > 0) sw.Write(',');
                        var v = part.Vertices[i];
                        sw.Write('[');
                        sw.Write(v[0].ToString("G12", inv));
                        sw.Write(',');
                        sw.Write(v[1].ToString("G12", inv));
                        sw.Write(',');
                        sw.Write(v[2].ToString("G12", inv));
                        sw.Write(']');
                    }
                    sw.Write("],\"tris\":[");
                    for (int i = 0; i < part.Triangles.Count; i++)
                    {
                        if (i > 0) sw.Write(',');
                        var t = part.Triangles[i];
                        sw.Write('[');
                        sw.Write(t[0].ToString(inv));
                        sw.Write(',');
                        sw.Write(t[1].ToString(inv));
                        sw.Write(',');
                        sw.Write(t[2].ToString(inv));
                        sw.Write(']');
                    }
                    sw.Write("]}");
                }
                sw.Write("]}");
            }
        }

        private void RunCli(string arguments, int timeoutMs)
        {
            if (!File.Exists(_cliExePath))
                throw new FileNotFoundException("未找到 SteelHlrCli.exe，请先执行 tools/build_hlr_cli.ps1 打包。", _cliExePath);

            var psi = new ProcessStartInfo
            {
                FileName = _cliExePath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(_cliExePath) ?? Environment.CurrentDirectory
            };

            using (var proc = new Process { StartInfo = psi })
            {
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();
                proc.OutputDataReceived += (s, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                if (!proc.WaitForExit(timeoutMs))
                {
                    try { proc.Kill(); } catch { }
                    throw new TimeoutException($"SteelHlrCli 执行超时（>{timeoutMs}ms）。");
                }

                if (proc.ExitCode != 0)
                {
                    string err = stderr.ToString().Trim();
                    if (string.IsNullOrEmpty(err)) err = stdout.ToString().Trim();
                    throw new InvalidOperationException($"SteelHlrCli 返回错误码 {proc.ExitCode}：{err}");
                }
            }
        }

        private string CreateWorkDir()
        {
            string runId = Guid.NewGuid().ToString("N");
            string tempCandidate = Path.Combine(Path.GetTempPath(), "SteelStructureSuite_HLR", runId);
            try
            {
                Directory.CreateDirectory(tempCandidate);
                string probe = Path.Combine(tempCandidate, ".probe");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                return tempCandidate;
            }
            catch
            {
                string cliDir = Path.GetDirectoryName(_cliExePath) ?? Environment.CurrentDirectory;
                string fallback = Path.Combine(cliDir, "_hlr_tmp", runId);
                Directory.CreateDirectory(fallback);
                return fallback;
            }
        }

        private static void SafeDeleteDirectory(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch
            {
            }
        }

        private static string EscapeJson(string s)
            => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");

        private static string Quote(string s) => "\"" + (s ?? string.Empty).Replace("\"", "\\\"") + "\"";

        private static List<HlrView2D> ParseResultJson(string json)
        {
            var views = new List<HlrView2D>();
            if (string.IsNullOrWhiteSpace(json)) return views;

            var viewMatches = Regex.Matches(
                json,
                "\"name\"\\s*:\\s*\"(?<name>[^\"]+)\"\\s*,\\s*\"title\"\\s*:\\s*\"(?<title>[^\"]*)\"\\s*,\\s*\"bounds\"\\s*:\\s*\\[(?<bounds>[^\\]]+)\\]\\s*,\\s*\"visible\"\\s*:\\s*\\[(?<vis>.*?)\\]\\s*,\\s*\"hidden\"\\s*:\\s*\\[(?<hid>.*?)\\]\\s*,\\s*\"visible_arcs\"\\s*:\\s*\\[(?<varcs>.*?)\\]\\s*,\\s*\"hidden_arcs\"\\s*:\\s*\\[(?<harcs>.*?)\\]\\s*,\\s*\"visible_ellipses\"\\s*:\\s*\\[(?<vells>.*?)\\]\\s*,\\s*\"hidden_ellipses\"\\s*:\\s*\\[(?<hells>.*?)\\]\\s*,\\s*\"stats\"",
                RegexOptions.Singleline);

            foreach (Match m in viewMatches)
            {
                var v = new HlrView2D { Name = m.Groups["name"].Value, Title = m.Groups["title"].Value };
                var bNums = ParseDoubles(m.Groups["bounds"].Value);
                if (bNums.Count >= 4) { v.MinX = bNums[0]; v.MinY = bNums[1]; v.MaxX = bNums[2]; v.MaxY = bNums[3]; }

                FillSegments(m.Groups["vis"].Value, v.Visible);
                FillSegments(m.Groups["hid"].Value, v.Hidden);
                FillArcs(m.Groups["varcs"].Value, v.VisibleArcs);
                FillArcs(m.Groups["harcs"].Value, v.HiddenArcs);
                FillEllipses(m.Groups["vells"].Value, v.VisibleEllipses);
                FillEllipses(m.Groups["hells"].Value, v.HiddenEllipses);
                views.Add(v);
            }
            return views;
        }

        private static void FillSegments(string body, List<HlrSegment2D> target)
        {
            var nums = ParseDoubles(body);
            for (int i = 0; i + 3 < nums.Count; i += 4)
                target.Add(new HlrSegment2D { X0 = nums[i], Y0 = nums[i + 1], X1 = nums[i + 2], Y1 = nums[i + 3] });
        }

        private static void FillArcs(string body, List<HlrArc2D> target)
        {
            foreach (Match m in Regex.Matches(body, "\\{[^\\}]+\\}"))
            {
                string obj = m.Value;
                target.Add(new HlrArc2D
                {
                    Cx = ReadNum(obj, "cx"),
                    Cy = ReadNum(obj, "cy"),
                    Radius = ReadNum(obj, "r"),
                    StartDeg = ReadNum(obj, "start_deg"),
                    EndDeg = ReadNum(obj, "end_deg"),
                    IsFullCircle = obj.Contains("\"full\": true") || obj.Contains("\"full\":true")
                });
            }
        }

        private static void FillEllipses(string body, List<HlrEllipse2D> target)
        {
            foreach (Match m in Regex.Matches(body, "\\{[^\\}]+\\}"))
            {
                string obj = m.Value;
                target.Add(new HlrEllipse2D
                {
                    Cx = ReadNum(obj, "cx"),
                    Cy = ReadNum(obj, "cy"),
                    MajorDx = ReadNum(obj, "major_dx"),
                    MajorDy = ReadNum(obj, "major_dy"),
                    Ratio = ReadNum(obj, "ratio"),
                    StartParam = ReadNum(obj, "start_param"),
                    EndParam = ReadNum(obj, "end_param"),
                    IsFull = obj.Contains("\"full\": true") || obj.Contains("\"full\":true")
                });
            }
        }

        private static double ReadNum(string obj, string key)
        {
            Match m = Regex.Match(obj, "\"" + key + "\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?(?:[eE][+-]?\\d+)?)");
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
        }

        private static List<double> ParseDoubles(string text)
        {
            var res = new List<double>();
            foreach (Match m in Regex.Matches(text, "-?\\d+(?:\\.\\d+)?(?:[eE][+-]?\\d+)?"))
            {
                if (double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                    res.Add(val);
            }
            return res;
        }
    }
}
