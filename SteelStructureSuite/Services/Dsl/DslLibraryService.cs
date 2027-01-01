using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>单个 DSL 构件/组合库条目（纯数据模型，零 CAD/WPF 依赖）。</summary>
    public sealed class DslLibraryEntry
    {
        public string FilePath { get; set; } = string.Empty;
        public string RelativePath { get; set; } = string.Empty;
        /// <summary>一级分组显示名（如"国标图集系列"、"通用参数化钢结构库"）。</summary>
        public string TopGroup { get; set; } = string.Empty;
        /// <summary>完整层级分类路径（以 '/' 分隔，用于左侧 TreeView 前缀筛选）。</summary>
        public string CategoryPath { get; set; } = "未分类";
        /// <summary>是否检测到同名 .parameters.json 参数化定义文件。</summary>
        public bool IsParametric { get; set; }
        public string Category { get; set; } = "未分类";
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Complexity { get; set; } = "中等";
        public string Source { get; set; } = "内置";
        public List<string> Tags { get; } = new List<string>();
        public int GridCount { get; set; }
        public int StructureCount { get; set; }
        public int ConnectionCount { get; set; }
        public bool HasAssemblyGroup { get; set; }
        public string LoadError { get; set; } = string.Empty;
        public string ThumbnailPath { get; set; }
        public string TagsText => Tags == null || Tags.Count == 0 ? string.Empty : string.Join(" · ", Tags);
        /// <summary>Only an explicit provenance tag chooses the independent geometry route.
        /// This does not authorize execution; DslGeometryGate must still pass.</summary>
        public bool IsGeometryReference => Tags.Any(t=>string.Equals(t?.Trim(),"geometry-reference",StringComparison.OrdinalIgnoreCase));
        public bool HasNominalInterfaceReview => Tags.Any(t=>string.Equals(t?.Trim(),"nominal-interface-review",StringComparison.OrdinalIgnoreCase));
        /// <summary>声明了真实来源图纸的策展案例（real-drawing）。只有这类条目才有可复现的
        /// 离线几何证据（geometry_QA.json / native_gate_report.json）可供核对；
        /// 图集派生条目没有源图纸可比对，由 DslGeometryGate 门禁负责。</summary>
        public bool HasSourceEvidence => Tags.Any(t=>string.Equals(t?.Trim(),"real-drawing",StringComparison.OrdinalIgnoreCase));
        public string ReviewScopeText => IsGeometryReference ? (HasNominalInterfaceReview?"几何参考 · 接口待复核 · 未校核":"几何参考 · 未经工程校核") : "几何放置 · 不自动工程校核";

        public string BrowseToolTip
        {
            get
            {
                string paramText = IsParametric ? "参数化" : "固定/绝对坐标";
                string catText = !string.IsNullOrWhiteSpace(CategoryPath) && CategoryPath != "未分类" ? CategoryPath : Category;
                var lines = new List<string> { Name, $"{catText} · {paramText} · {Complexity} · {Source}", ReviewScopeText };
                if (!string.IsNullOrWhiteSpace(Description)) lines.Add(Description);
                if (!string.IsNullOrWhiteSpace(TagsText)) lines.Add("标签：" + TagsText);
                if (!string.IsNullOrWhiteSpace(LoadError)) lines.Add("解析失败：" + LoadError);
                return string.Join(Environment.NewLine, lines);
            }
        }

        public string CompositionText
        {
            get
            {
                if (!string.IsNullOrEmpty(LoadError)) return "解析失败";
                var parts = new List<string>();
                if (GridCount > 0) parts.Add($"轴网{GridCount}");
                if (StructureCount > 0) parts.Add($"构件{StructureCount}");
                if (ConnectionCount > 0) parts.Add($"节点{ConnectionCount}");
                if (HasAssemblyGroup) parts.Add("含编组");
                return parts.Count > 0 ? string.Join(" / ", parts) : "空";
            }
        }
    }

    public sealed class DslLibraryScanProgress
    {
        public string Source { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }
    }

    /// <summary>案例库左侧分类树节点（纯数据模型，零 WPF 依赖）。</summary>
    public sealed class DslLibraryCategoryNode
    {
        public string DisplayName { get; set; } = string.Empty;
        /// <summary>层级前缀路径（如 "国标图集系列/15J401 钢梯"）；"全部"节点为空字符串。</summary>
        public string CategoryPath { get; set; } = string.Empty;
        public int Count { get; set; }
        public bool IsAll { get; set; }
        public bool IsExpanded { get; set; }
        public List<DslLibraryCategoryNode> Children { get; } = new List<DslLibraryCategoryNode>();
        public string Label => $"{DisplayName} ({Count})";
    }

    /// <summary>
    /// 分类 DSL 构件库扫描服务：
    /// 1. 内置库：程序集目录下 Library\Dsl\（兼容 ZWCAD 安装布局与 AutoCAD Bundle 布局）；
    /// 2. 用户扩展库：默认 %LocalAppData%\SteelStructureSuite\DslLibrary\，也可选择其他分类目录。
    /// </summary>
    public static class DslLibraryService
    {
        public static string GetBuiltInLibraryRoot()
        {
            string assemblyDirectory = null;
            try
            {
                string location = typeof(DslLibraryService).Assembly.Location;
                if (!string.IsNullOrWhiteSpace(location))
                    assemblyDirectory = Path.GetDirectoryName(location);
            }
            catch
            {
                // 单文件或受限加载环境下忽略 Assembly.Location
            }
            return ResolveBuiltInLibraryRoot(AppContext.BaseDirectory, assemblyDirectory);
        }

        /// <summary>
        /// 源码检出使用仓库根 dsl/；已安装插件优先程序集附近 Library/Dsl。
        /// 仅有空目录、索引或缩略图的迁移残留不能遮挡实际构件库。
        /// </summary>
        public const string BuiltInManifestName = "library-root.txt";

        public static string ResolveBuiltInLibraryRoot(string applicationDirectory, string assemblyDirectory)
        {
            var sourceCandidates = new List<string>();
            var installedCandidates = new List<string>();

            // AutoCAD 的 AppContext.BaseDirectory 指向宿主，不一定是插件位置。
            // 按程序集所在目录、宿主目录的次序检查，保留原安装布局兼容。
            foreach (string origin in new[] { assemblyDirectory, applicationDirectory }
                .Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                DirectoryInfo current = new DirectoryInfo(origin);
                for (int depth = 0; depth < 8 && current != null; depth++, current = current.Parent)
                {
                    if (File.Exists(Path.Combine(current.FullName, "SteelStructureSuite.sln")))
                        sourceCandidates.Add(Path.Combine(current.FullName, "dsl"));
                    installedCandidates.Add(Path.Combine(current.FullName, "Library", "Dsl"));
                    installedCandidates.Add(Path.Combine(current.FullName, "SteelStructureSuite", "Library", "Dsl"));
                }
            }

            var candidates = sourceCandidates.Concat(installedCandidates)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            // 第一轮要求实际 JSON 构件文件；即使旧目录非空（只有图片或索引），
            // 也不会挡住有效的源库。第二轮保留旧版本找不到库时的路径回退行为。
            return candidates.FirstOrDefault(p => File.Exists(Path.Combine(p, BuiltInManifestName)))
                ?? candidates.FirstOrDefault(ContainsLibraryFiles)
                ?? candidates.FirstOrDefault(Directory.Exists)
                ?? candidates.FirstOrDefault()
                ?? Path.Combine(".", "Library", "Dsl");
        }

        private static bool IsLibraryFile(string file)
        {
            string name = Path.GetFileName(file);
            return !string.Equals(name, "index.json", StringComparison.OrdinalIgnoreCase) &&
                   !name.EndsWith(".schema.json", StringComparison.OrdinalIgnoreCase) &&
                   !name.EndsWith(".parameters.json", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsLibraryFiles(string directory)
        {
            if (!Directory.Exists(directory)) return false;
            try
            {
                return Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories)
                    .Any(IsLibraryFile);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                return false;
            }
        }

        public static string GetUserLibraryRoot()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SteelStructureSuite",
                "DslLibrary");
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            catch
            {
                // 受限环境允许读取失败时不阻断内置库浏览
            }
            return dir;
        }

        /// <summary>解析用户选定的现有目录。无效或暂不可访问时使用默认目录，且不创建用户输入的路径。</summary>
        public static string ResolveUserLibraryRoot(string configuredRoot, string defaultRoot, out bool usingFallback)
        {
            usingFallback = false;
            if (string.IsNullOrWhiteSpace(configuredRoot)) return defaultRoot;
            if (TryGetExistingLibraryRoot(configuredRoot, out string normalized))
                return normalized;
            usingFallback = true;
            return defaultRoot;
        }

        public static bool TryGetExistingLibraryRoot(string path, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                if (!Path.IsPathRooted(path)) return false;
                string full = Path.GetFullPath(path);
                if (!Directory.Exists(full)) return false;
                // Force the first enumeration to catch an inaccessible root.
                using (var enumerator = Directory.EnumerateFileSystemEntries(full).GetEnumerator())
                    enumerator.MoveNext();
                normalized = full;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                return false;
            }
        }

        public static bool SameDirectory(string left, string right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
            return string.Equals(
                Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }

        public static List<DslLibraryEntry> LoadAll(string builtInRootOverride = null, string userRootOverride = null)
            => LoadAllCancellable(builtInRootOverride, userRootOverride, CancellationToken.None);

        public static List<DslLibraryEntry> LoadAllCancellable(string builtInRootOverride, string userRootOverride,
            CancellationToken cancellationToken, IProgress<DslLibraryScanProgress> progress = null)
        {
            var entries = new List<DslLibraryEntry>();
            string builtIn = builtInRootOverride ?? GetBuiltInLibraryRoot();
            string user = userRootOverride ?? GetUserLibraryRoot();

            cancellationToken.ThrowIfCancellationRequested();
            ScanDirectory(builtIn, "内置", entries, cancellationToken, progress);
            if (!SameDirectory(builtIn, user))
                ScanDirectory(user, "用户", entries, cancellationToken, progress);
            cancellationToken.ThrowIfCancellationRequested();

            return entries
                .OrderBy(e => e.Category, StringComparer.CurrentCulture)
                .ThenBy(e => ComplexityRank(e.Complexity))
                .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static int ComplexityRank(string c)
        {
            if (string.Equals(c, "简单", StringComparison.Ordinal)) return 0;
            if (string.Equals(c, "中等", StringComparison.Ordinal)) return 1;
            if (string.Equals(c, "复杂", StringComparison.Ordinal)) return 2;
            return 3;
        }

        private static void ScanDirectory(string rootDir, string sourceLabel, List<DslLibraryEntry> target,
            CancellationToken token, IProgress<DslLibraryScanProgress> progress)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return;
            progress?.Report(new DslLibraryScanProgress { Source=sourceLabel, Total=-1 });

            List<string> files;
            try
            {
                string manifestPath = Path.Combine(rootDir, BuiltInManifestName);
                if (sourceLabel == "内置" && File.Exists(manifestPath))
                {
                    // Explicit allow-list: legacy installed files cannot reappear in the curated library.
                    string root = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        + Path.DirectorySeparatorChar;
                    var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string raw in File.ReadLines(manifestPath, Encoding.UTF8))
                    {
                        token.ThrowIfCancellationRequested();
                        string relative = raw.Trim();
                        if (relative.Length == 0 || relative.StartsWith("#", StringComparison.Ordinal)
                            || Path.IsPathRooted(relative) || !relative.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase))
                            continue;
                        string full = Path.GetFullPath(Path.Combine(root, relative));
                        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                            listed.Add(full);
                    }
                    files = listed.ToList();
                }
                else
                    files = EnumerateLibraryFiles(rootDir, token);
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                return;
            }

            int completed = 0;
            progress?.Report(new DslLibraryScanProgress { Source=sourceLabel, Total=files.Count });
            foreach (string file in files)
            {
                token.ThrowIfCancellationRequested();
                string folderCategory = InferCategoryFromPath(rootDir, file);
                string categoryPath = InferCategoryPath(rootDir, file, out string topGroup, out string relFilePath);
                string stem = Path.GetFileNameWithoutExtension(file).Replace(".dsl", string.Empty);
                bool isParametric = file.EndsWith(".dsl.json", StringComparison.OrdinalIgnoreCase) &&
                                    File.Exists(DslAssemblyParameters.SidecarPath(file));
                var entry = new DslLibraryEntry
                {
                    FilePath = file,
                    RelativePath = relFilePath,
                    TopGroup = topGroup,
                    CategoryPath = categoryPath,
                    Category = folderCategory,
                    IsParametric = isParametric,
                    Name = stem,
                    Source = sourceLabel
                };
                // 真实轴测缩略图：优先 Library\Dsl\Thumbnails\<stem>.png，其次同分类目录 <stem>.png
                string[] thumbCandidates =
                {
                    Path.Combine(rootDir, "Thumbnails", stem + ".png"),
                    Path.Combine(Path.GetDirectoryName(file) ?? rootDir, stem + ".png"),
                    Path.Combine(Path.GetDirectoryName(file) ?? rootDir, "Thumbnails", stem + ".png")
                };
                // Project / downloaded gallery layout: dsl/<category>/<name>.dsl.json
                // and images/<category>/<name>.png. Never substitute another model image.
                if (string.Equals(Path.GetFileName(rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                    "dsl", StringComparison.OrdinalIgnoreCase))
                {
                    string fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string relFile = Path.GetFullPath(file).Substring(fullRoot.Length + 1);
                    string sibling = Path.Combine(Path.GetDirectoryName(fullRoot) ?? fullRoot, "images",
                        Path.GetDirectoryName(relFile) ?? string.Empty, stem + ".png");
                    thumbCandidates = thumbCandidates.Concat(new[] { sibling }).ToArray();
                }
                foreach (string thumb in thumbCandidates)
                {
                    if (File.Exists(thumb)) { entry.ThumbnailPath = thumb; break; }
                }

                try
                {
                    string json = File.ReadAllText(file, Encoding.UTF8);
                    DslParseResult parsed = DslDocumentParser.Parse(json);
                    if (!parsed.IsSuccess || parsed.Document == null)
                    {
                        entry.LoadError = parsed.Diagnostics.FirstOrDefault()?.Message ?? "JSON 解析失败";
                    }
                    else
                    {
                        DslDocument doc = parsed.Document;
                        // 分类优先与目录层级树保持一致；仅根目录散落文件回退到 metadata.Category
                        if (string.IsNullOrWhiteSpace(entry.CategoryPath) || entry.CategoryPath == "通用")
                        {
                            if (!string.IsNullOrWhiteSpace(doc.Metadata?.Category))
                            {
                                entry.Category = doc.Metadata.Category.Trim();
                                entry.CategoryPath = entry.Category;
                            }
                        }
                        else
                        {
                            int slash = entry.CategoryPath.LastIndexOf('/');
                            entry.Category = slash >= 0 ? entry.CategoryPath.Substring(slash + 1) : entry.CategoryPath;
                        }
                        if (!string.IsNullOrWhiteSpace(doc.Metadata?.DisplayName))
                            entry.Name = doc.Metadata.DisplayName.Trim();
                        else if (!string.IsNullOrWhiteSpace(doc.Metadata?.ProjectName))
                            entry.Name = doc.Metadata.ProjectName.Trim();
                        if (!string.IsNullOrWhiteSpace(doc.Metadata?.Description))
                            entry.Description = doc.Metadata.Description.Trim();
                        if (!string.IsNullOrWhiteSpace(doc.Metadata?.Complexity))
                            entry.Complexity = doc.Metadata.Complexity.Trim();
                        if (doc.Metadata?.Tags != null)
                        {
                            foreach (string t in doc.Metadata.Tags)
                            {
                                if (!string.IsNullOrWhiteSpace(t))
                                    entry.Tags.Add(t.Trim());
                            }
                        }
                        entry.GridCount = doc.AxisGrids?.Count ?? 0;
                        entry.StructureCount = doc.Structures?.Count ?? 0;
                        if (sourceLabel == "内置" && string.IsNullOrEmpty(entry.ThumbnailPath) && entry.StructureCount == 1 &&
                            DslSemanticValidator.TryParseEnumStrict(doc.Structures[0]?.StructureType,
                                out SteelStructureSuite.Domain.Enums.ParametricStructureType type))
                        {
                            // The root library names previews by native structure type.
                            string typeImage = type + ".png";
                            string installed = Path.Combine(rootDir, "Thumbnails", typeImage);
                            string source = Path.Combine(Path.GetDirectoryName(rootDir) ?? rootDir, "images", typeImage);
                            if (File.Exists(installed)) entry.ThumbnailPath = installed;
                            else if (File.Exists(source)) entry.ThumbnailPath = source;
                        }
                        entry.ConnectionCount = doc.Connections?.Count ?? 0;
                        entry.HasAssemblyGroup = doc.AssemblyGroups != null && doc.AssemblyGroups.Count > 0;
                    }
                }
                catch (Exception ex)
                {
                    entry.LoadError = ex.Message;
                }

                target.Add(entry);
                completed++;
                // Do not enqueue one Dispatcher callback for every file in a large library.
                if (completed == 1 || completed == files.Count || completed % 25 == 0)
                    progress?.Report(new DslLibraryScanProgress { Source=sourceLabel, Completed=completed, Total=files.Count });
            }
            token.ThrowIfCancellationRequested();
        }

        private static List<string> EnumerateLibraryFiles(string root, CancellationToken token)
        {
            var files = new List<string>();
            var dirs = new Stack<string>();
            dirs.Push(root);
            while (dirs.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string dir = dirs.Pop();
                try
                {
                    foreach (string file in Directory.EnumerateFiles(dir, "*.json", SearchOption.TopDirectoryOnly))
                    {
                        token.ThrowIfCancellationRequested();
                        if (IsLibraryFile(file)) files.Add(file);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
                try
                {
                    foreach (string sub in Directory.EnumerateDirectories(dir))
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            // Never follow a junction/symlink into a loop or unrelated library.
                            if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) dirs.Push(sub);
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
            }
            return files;
        }

        private static string InferCategoryFromPath(string rootDir, string filePath)
        {
            string dir = Path.GetDirectoryName(filePath) ?? rootDir;
            if (string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(rootDir).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return "通用";
            string folder = Path.GetFileName(dir) ?? "通用";
            int under = folder.IndexOf('_');
            if (under > 0 && under <= 3 && folder.Substring(0, under).All(char.IsDigit))
                folder = folder.Substring(under + 1);
            return string.IsNullOrWhiteSpace(folder) ? "通用" : folder.Trim();
        }

        /// <summary>将目录名映射为中文友好分类显示名（兼容标准图集目录与通用工程库目录）。</summary>
        private static string FormatFolderDisplayName(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return "通用";
            switch (folder.Trim())
            {
                case "15J401_钢梯": return "15J401 钢梯";
                case "22J403-1_楼梯栏杆栏板": return "22J403-1 楼梯栏杆栏板";
                case "02J331_地沟及盖板": return "02J331 地沟及盖板";
                case "05G511_梯形钢屋架": return "05G511 梯形钢屋架";
                case "05G512_钢天窗架": return "05G512 钢天窗架";
                case "05G513_钢托架": return "05G513 钢托架";
                case "05G525_吊车轨道与车挡": return "05G525 吊车轨道与车挡";
                case "06CG08_悬挂轨道": return "06CG08 悬挂轨道";
                default: return folder.Trim();
            }
        }

        private static string InferCategoryPath(string rootDir, string filePath, out string topGroup, out string relativeFile)
        {
            topGroup = "通用";
            string fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullFile = Path.GetFullPath(filePath);
            relativeFile = fullFile.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
                ? fullFile.Substring(fullRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/')
                : Path.GetFileName(fullFile);

            string relDir = Path.GetDirectoryName(relativeFile)?.Replace('\\', '/').Trim('/') ?? string.Empty;
            if (string.IsNullOrEmpty(relDir))
                return "通用";

            string[] parts = relDir.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(FormatFolderDisplayName)
                .ToArray();
            topGroup = parts[0];
            return string.Join("/", parts);
        }

        /// <summary>判断条目是否属于指定分类树节点（前缀匹配，点击父节点可查看所有子项）。</summary>
        public static bool MatchesCategoryPath(DslLibraryEntry entry, string selectedCategoryPath)
        {
            if (string.IsNullOrEmpty(selectedCategoryPath)) return true;
            string ep = entry?.CategoryPath ?? string.Empty;
            return string.Equals(ep, selectedCategoryPath, StringComparison.CurrentCulture) ||
                   ep.StartsWith(selectedCategoryPath + "/", StringComparison.CurrentCulture);
        }

        /// <summary>依据已加载条目的 CategoryPath 构建左侧 TreeView 分类树，含"全部 (N)"根节点及每级准确计数。</summary>
        public static List<DslLibraryCategoryNode> BuildCategoryTree(IEnumerable<DslLibraryEntry> entries)
        {
            var list = (entries ?? Enumerable.Empty<DslLibraryEntry>()).ToList();
            var allNode = new DslLibraryCategoryNode
            {
                DisplayName = "全部",
                CategoryPath = string.Empty,
                Count = list.Count,
                IsAll = true,
                IsExpanded = true
            };

            var nodeMap = new Dictionary<string, DslLibraryCategoryNode>(StringComparer.CurrentCulture);
            foreach (var entry in list)
            {
                string path = string.IsNullOrWhiteSpace(entry.CategoryPath) ? "未分类" : entry.CategoryPath.Trim('/');
                string[] parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                DslLibraryCategoryNode parent = allNode;
                string accum = string.Empty;
                for (int i = 0; i < parts.Length; i++)
                {
                    accum = i == 0 ? parts[i] : accum + "/" + parts[i];
                    if (!nodeMap.TryGetValue(accum, out var child))
                    {
                        child = new DslLibraryCategoryNode
                        {
                            DisplayName = parts[i],
                            CategoryPath = accum,
                            IsExpanded = i == 0
                        };
                        nodeMap[accum] = child;
                        parent.Children.Add(child);
                    }
                    child.Count++;
                    parent = child;
                }
            }

            // 稳定排序：一级分组按"国标图集系列"优先，子级按显示名顺序排列
            SortCategoryChildren(allNode.Children, isTopLevel: true);
            return new List<DslLibraryCategoryNode> { allNode };
        }

        private static void SortCategoryChildren(List<DslLibraryCategoryNode> nodes, bool isTopLevel)
        {
            nodes.Sort((a, b) =>
            {
                if (isTopLevel)
                {
                    int rankA = a.DisplayName == "国标图集系列" ? 0 : (a.DisplayName == "通用参数化钢结构库" ? 1 : 2);
                    int rankB = b.DisplayName == "国标图集系列" ? 0 : (b.DisplayName == "通用参数化钢结构库" ? 1 : 2);
                    if (rankA != rankB) return rankA.CompareTo(rankB);
                }
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCulture);
            });
            foreach (var child in nodes)
                SortCategoryChildren(child.Children, isTopLevel: false);
        }
    }
}
