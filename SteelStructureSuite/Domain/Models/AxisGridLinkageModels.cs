using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>轴网托管构件类型。</summary>
    public enum AxisGridMemberKind
    {
        Column = 0,
        BeamX = 1,
        BeamY = 2,
        SecondaryBeam = 3,
        Platform = 4,
        Brace = 5
    }

    /// <summary>轴网构件所有权：Managed 由轴网托管同步，Detached 已脱离托管不再被同步覆盖或删除。</summary>
    public enum AxisGridMemberOwnership
    {
        Managed = 0,
        Detached = 1
    }

    /// <summary>轴网生梁方向。</summary>
    public enum AxisGridBeamDirection
    {
        XOnly = 0,
        YOnly = 1,
        Both = 2
    }

    /// <summary>轴网平台标高参考基准。</summary>
    public enum AxisGridPlatformElevationRef
    {
        ColumnTop = 0,
        BeamTop = 1,
        GridLevel = 2
    }

    /// <summary>平台钢板表面型式（纯领域枚举，与 SteelPlateSurfaceType 对应）。</summary>
    public enum AxisGridPlatformSurface
    {
        Plain = 0,
        Checkered = 1
    }

    /// <summary>柱间斜撑布置方向。</summary>
    public enum AxisGridBraceDirection
    {
        AlongX = 0,
        AlongY = 1,
        Both = 2
    }

    /// <summary>写入实体扩展字典 V2 的轴网溯源元数据。</summary>
    public sealed class AxisGridSourceMetadata
    {
        public string GridId { get; set; } = string.Empty;
        public AxisGridMemberKind Kind { get; set; } = AxisGridMemberKind.Column;
        public string SlotKey { get; set; } = string.Empty;
        public AxisGridMemberOwnership Ownership { get; set; } = AxisGridMemberOwnership.Managed;
        public string OptionsSnapshot { get; set; } = string.Empty;
        public int SchemaVersion { get; set; } = 2;
    }

    /// <summary>NOD 账本中的单条槽位记录。</summary>
    public sealed class AxisGridLedgerEntry
    {
        public string SlotKey { get; set; } = string.Empty;
        public string HandleHex { get; set; } = string.Empty;
        public AxisGridMemberKind Kind { get; set; } = AxisGridMemberKind.Column;
    }

    /// <summary>
    /// 基于轴网拓扑索引的确定性槽位键构造器（与世界坐标完全解耦）。
    /// 轴网平移、修改轴距或改标高时，同一拓扑槽位始终映射到相同 SlotKey。
    /// </summary>
    public static class AxisGridSlotKey
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Column(int xIndex, int yIndex, int levelIndex)
            => string.Format(Inv, "COL|X={0}|Y={1}|L={2}", xIndex, yIndex, levelIndex);

        public static string BeamX(int yIndex, int startXIndex, int endXIndex, int levelIndex)
        {
            int s0 = Math.Min(startXIndex, endXIndex);
            int s1 = Math.Max(startXIndex, endXIndex);
            return string.Format(Inv, "BEAMX|Y={0}|S={1}-{2}|L={3}", yIndex, s0, s1, levelIndex);
        }

        public static string BeamY(int xIndex, int startYIndex, int endYIndex, int levelIndex)
        {
            int s0 = Math.Min(startYIndex, endYIndex);
            int s1 = Math.Max(startYIndex, endYIndex);
            return string.Format(Inv, "BEAMY|X={0}|S={1}-{2}|L={3}", xIndex, s0, s1, levelIndex);
        }

        public static string SecondaryBeam(string dir, int xIndex, int yIndex, int subIndex, int levelIndex)
        {
            string normalizedDir = NormalizeDir(dir);
            return string.Format(Inv, "SBEAM|DIR={0}|X={1}|Y={2}|SUB={3}|L={4}",
                normalizedDir, xIndex, yIndex, subIndex, levelIndex);
        }

        public static string Platform(int xStartIndex, int xEndIndex, int yStartIndex, int yEndIndex, int levelIndex)
        {
            int i1 = Math.Min(xStartIndex, xEndIndex);
            int i2 = Math.Max(xStartIndex, xEndIndex);
            int j1 = Math.Min(yStartIndex, yEndIndex);
            int j2 = Math.Max(yStartIndex, yEndIndex);
            return string.Format(Inv, "PLAT|X={0}-{1}|Y={2}-{3}|L={4}", i1, i2, j1, j2, levelIndex);
        }

        public static string PlatformFromColumns(IEnumerable<string> columnHandleHexes)
        {
            var sorted = (columnHandleHexes ?? Enumerable.Empty<string>())
                .Where(h => !string.IsNullOrWhiteSpace(h))
                .Select(h => h.Trim().ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(h => h, StringComparer.Ordinal)
                .ToList();

            string joined = string.Join(",", sorted);
            string hash = ComputeFnv1a64Hex(joined);
            return "PLAT|COLS=" + hash;
        }

        public static string PlatformHandrail(string platformSlotKey, int edgeIndex)
            => string.Format(Inv, "{0}|HR={1}", platformSlotKey ?? string.Empty, edgeIndex);

        public static string Brace(string dir, int axisIndex, int startBayIndex, int endBayIndex, int levelIndex)
        {
            string normalizedDir = NormalizeDir(dir);
            int s0 = Math.Min(startBayIndex, endBayIndex);
            int s1 = Math.Max(startBayIndex, endBayIndex);
            return string.Format(Inv, "BRACE|DIR={0}|AX={1}|S={2}-{3}|L={4}",
                normalizedDir, axisIndex, s0, s1, levelIndex);
        }

        private static string NormalizeDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "X";
            string upper = dir.Trim().ToUpperInvariant();
            return upper == "Y" ? "Y" : "X";
        }

        /// <summary>跨 net48 / net8.0 确定性 FNV-1a 64 位哈希（不依赖随机化 string.GetHashCode）。</summary>
        private static string ComputeFnv1a64Hex(string input)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            byte[] bytes = Encoding.UTF8.GetBytes(input ?? string.Empty);
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= prime;
            }
            return hash.ToString("X16", Inv);
        }
    }

    // ==================== 建模选项 DTO ====================

    public sealed class AxisGridColumnOptions
    {
        /// <summary>二维轴网（或三维标高不足2层）时的默认柱高 (mm)。</summary>
        public double DefaultHeightMm { get; set; } = 4000.0;
        /// <summary>三维轴网是否按楼层分段生柱（false = 贯通整柱，true = 逐层分段柱）。</summary>
        public bool SegmentedByStory { get; set; }
        /// <summary>默认/内部柱截面代号。</summary>
        public string SectionName { get; set; } = "HW250x250x9x14";
        /// <summary>角柱截面代号（为空则沿用 SectionName）。</summary>
        public string CornerSectionName { get; set; } = string.Empty;
        /// <summary>边柱截面代号（为空则沿用 SectionName）。</summary>
        public string EdgeSectionName { get; set; } = string.Empty;
        public string Material { get; set; } = "Q355B";
        public string TagPrefix { get; set; } = "GZ";
        /// <summary>柱底相对轴网标高的偏移 (mm)。</summary>
        public double BaseElevationOffsetMm { get; set; }
        /// <summary>可选 X 轴索引过滤（为空表示全部 X 轴）。</summary>
        public List<int> XIndices { get; set; }
        /// <summary>可选 Y 轴索引过滤（为空表示全部 Y 轴）。</summary>
        public List<int> YIndices { get; set; }
        /// <summary>分段模式下可选楼层段索引过滤（0 表示第 0 层到第 1 层）。</summary>
        public List<int> LevelIndices { get; set; }
    }

    public sealed class AxisGridBeamOptions
    {
        public AxisGridBeamDirection Direction { get; set; } = AxisGridBeamDirection.Both;
        public string PrimarySectionName { get; set; } = "HN350x175x7x11";
        public string SecondarySectionName { get; set; } = "HN250x125x6x9";
        public string Material { get; set; } = "Q355B";
        /// <summary>梁顶相对轴网标高的附加偏移 (mm)；二维轴网常设为柱高（如 4000）。</summary>
        public double ElevationOffsetMm { get; set; }
        /// <summary>三维轴网目标楼层索引（为空时默认全部上层标高 1..N-1，单层则取 0）。</summary>
        public List<int> TargetLevelIndices { get; set; }
        /// <summary>可选 X 轴索引过滤（为空表示全部）。</summary>
        public List<int> XIndices { get; set; }
        /// <summary>可选 Y 轴索引过滤（为空表示全部）。</summary>
        public List<int> YIndices { get; set; }
        /// <summary>是否在开间内等分生成次梁。</summary>
        public bool IncludeSecondaryBeams { get; set; }
        /// <summary>每个开间的次梁等分数（2/3/4 份，即生成 1/2/3 根次梁）。</summary>
        public int SecondarySubdivisions { get; set; } = 2;
        /// <summary>次梁走向（XOnly 沿 X 向跨开间，YOnly 沿 Y 向跨开间，Both 双向网格）。</summary>
        public AxisGridBeamDirection SecondaryBeamDirection { get; set; } = AxisGridBeamDirection.XOnly;
        /// <summary>是否自动贴面平切至轴网柱翼缘外皮。</summary>
        public bool AutoFlushTrimToColumns { get; set; } = true;
        public string TagPrefix { get; set; } = "GL";
        public string SecondaryTagPrefix { get; set; } = "CL";
    }

    public sealed class AxisGridPlatformOptions
    {
        public int XStartIndex { get; set; }
        /// <summary>结束 X 轴索引；小于 0 表示最末一根 X 轴。</summary>
        public int XEndIndex { get; set; } = -1;
        public int YStartIndex { get; set; }
        /// <summary>结束 Y 轴索引；小于 0 表示最末一根 Y 轴。</summary>
        public int YEndIndex { get; set; } = -1;
        /// <summary>目标标高索引；小于 0 表示三维顶层或二维 0 层。</summary>
        public int LevelIndex { get; set; } = -1;
        public AxisGridPlatformElevationRef ElevationRef { get; set; } = AxisGridPlatformElevationRef.ColumnTop;
        /// <summary>相对参考标高的偏移 (mm)。</summary>
        public double ElevationOffsetMm { get; set; }
        /// <summary>平台四边相对轴线外挑边距 (mm)。</summary>
        public double OverhangMarginMm { get; set; } = 150.0;
        /// <summary>平台铺板厚度 (mm)。</summary>
        public double ThicknessMm { get; set; } = 8.0;
        public AxisGridPlatformSurface SurfaceType { get; set; } = AxisGridPlatformSurface.Checkered;
        public string Material { get; set; } = "Q235B";
        public bool IncludeHandrails { get; set; } = true;
        public double HandrailHeightMm { get; set; } = 1100.0;
        public double HandrailPostSpacingMm { get; set; } = 1100.0;
        public string HandrailSectionName { get; set; } = "P48x3.5";
        public string TagPrefix { get; set; } = "PT";
    }

    public sealed class AxisGridBraceOptions
    {
        public AxisGridBraceDirection Direction { get; set; } = AxisGridBraceDirection.AlongX;
        /// <summary>斜撑形式（与 StoredBraceRecord.Pattern 一致：0单斜/1反斜/2人字/3倒V/4交叉X/5隅撑）。</summary>
        public int Pattern { get; set; } = 4;
        public string SectionName { get; set; } = "L75x75x6";
        public string Material { get; set; } = "Q235B";
        public double BottomOffsetMm { get; set; } = 150.0;
        public double TopOffsetMm { get; set; } = 150.0;
        public bool AutoTrimToColumns { get; set; } = true;
        /// <summary>布置斜撑的轴线索引（沿 X 时指 Y 轴索引，沿 Y 时指 X 轴索引）；为空默认两侧外边轴。</summary>
        public List<int> AxisIndices { get; set; }
        /// <summary>布置斜撑的开间起始索引（0 表示第 0 跨）；为空默认首尾两跨。</summary>
        public List<int> BayIndices { get; set; }
        /// <summary>楼层段索引；为空默认第 0 层（分段柱时默认所有层段）。</summary>
        public List<int> LevelIndices { get; set; }
        /// <summary>是否按分段柱槽位匹配立柱。</summary>
        public bool SegmentedByStory { get; set; }
    }

    // ==================== 规划结果 DTO ====================

    public sealed class PlannedGridColumn
    {
        public string SlotKey { get; set; } = string.Empty;
        public int XIndex { get; set; }
        public int YIndex { get; set; }
        public int LevelIndex { get; set; }
        public AxisGridPoint BasePoint { get; set; }
        public double Height { get; set; }
        public string SectionName { get; set; } = string.Empty;
        public string RoleTag { get; set; } = string.Empty;
        public bool IsCorner { get; set; }
        public bool IsEdge { get; set; }
    }

    public sealed class PlannedGridBeam
    {
        public string SlotKey { get; set; } = string.Empty;
        public AxisGridPoint StartPoint { get; set; }
        public AxisGridPoint EndPoint { get; set; }
        public string SectionName { get; set; } = string.Empty;
        public bool IsSecondary { get; set; }
        public string Tag { get; set; } = string.Empty;
        public string Direction { get; set; } = "X";
        public int LevelIndex { get; set; }
        public string StartColumnSlotKey { get; set; } = string.Empty;
        public string EndColumnSlotKey { get; set; } = string.Empty;
    }

    public sealed class PlannedHandrailSegment
    {
        public string SlotKey { get; set; } = string.Empty;
        public int EdgeIndex { get; set; }
        public AxisGridPoint StartPoint { get; set; }
        public AxisGridPoint EndPoint { get; set; }
        public double Length { get; set; }
        public double RotationRad { get; set; }
        public double Height { get; set; }
        public double PostSpacing { get; set; }
        public string Tag { get; set; } = string.Empty;
    }

    public sealed class PlannedGridPlatform
    {
        public string SlotKey { get; set; } = string.Empty;
        /// <summary>平台水平钢板原点（XY 为矩形中心，Z 为板底标高，与 SteelPlate 建模约定一致）。</summary>
        public AxisGridPoint Origin { get; set; }
        /// <summary>X 向总宽 (mm)。</summary>
        public double Span { get; set; }
        /// <summary>Y 向总长 (mm)。</summary>
        public double Length { get; set; }
        public double Thickness { get; set; }
        public double ElevationZ { get; set; }
        public AxisGridPlatformSurface SurfaceType { get; set; } = AxisGridPlatformSurface.Checkered;
        public string Tag { get; set; } = string.Empty;
        public List<PlannedHandrailSegment> OptionalHandrailSegments { get; } = new List<PlannedHandrailSegment>();
    }

    public sealed class PlannedGridBrace
    {
        public string SlotKey { get; set; } = string.Empty;
        public string ColASlotKey { get; set; } = string.Empty;
        public string ColBSlotKey { get; set; } = string.Empty;
        public int Pattern { get; set; }
        public string Direction { get; set; } = "X";
        public int AxisIndex { get; set; }
        public int BayStartIndex { get; set; }
        public int BayEndIndex { get; set; }
        public int LevelIndex { get; set; }
    }

    // ==================== 纯计算规划器 ====================

    /// <summary>
    /// 轴网结构构件纯计算规划器（无 AutoCAD 依赖，可供服务层与单元测试共用）。
    /// </summary>
    public static class AxisGridModelingPlanner
    {
        public static double ComputeSlopeZ(AxisGridParams grid, double x, double y)
        {
            if (grid == null) return 0.0;
            bool alongX = grid.SlopeDirection == AxisGridSlopeDirection.AlongX;
            double t = alongX ? (x - grid.OriginX) : (y - grid.OriginY);
            return grid.OriginZ + grid.SlopeRatio * t;
        }

        public static double[] BuildCoordinates(double origin, IList<double> spacings)
        {
            int count = spacings == null ? 0 : spacings.Count;
            var coords = new double[count + 1];
            coords[0] = origin;
            for (int i = 0; i < count; i++)
                coords[i + 1] = coords[i] + spacings[i];
            return coords;
        }

        public static List<double> GetSortedLevels(AxisGridParams grid)
        {
            if (grid != null &&
                grid.Mode == AxisGridMode.ThreeDimensional &&
                grid.Levels != null &&
                grid.Levels.Count > 0)
            {
                return grid.Levels.OrderBy(v => v).ToList();
            }
            return new List<double> { 0.0 };
        }

        public static List<PlannedGridColumn> PlanColumns(AxisGridParams grid, AxisGridColumnOptions options)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            options = options ?? new AxisGridColumnOptions();

            double[] xs = BuildCoordinates(grid.OriginX, grid.XSpacings);
            double[] ys = BuildCoordinates(grid.OriginY, grid.YSpacings);
            List<string> xLabels = BuildXLabels(grid, xs.Length);
            List<string> yLabels = BuildYLabels(grid, ys.Length);
            List<double> levels = GetSortedLevels(grid);

            List<int> xFilter = ResolveIndexFilter(options.XIndices, xs.Length);
            List<int> yFilter = ResolveIndexFilter(options.YIndices, ys.Length);

            string defaultSec = string.IsNullOrWhiteSpace(options.SectionName) ? "HW250x250x9x14" : options.SectionName.Trim();
            string cornerSec = string.IsNullOrWhiteSpace(options.CornerSectionName) ? defaultSec : options.CornerSectionName.Trim();
            string edgeSec = string.IsNullOrWhiteSpace(options.EdgeSectionName) ? defaultSec : options.EdgeSectionName.Trim();
            string prefix = string.IsNullOrWhiteSpace(options.TagPrefix) ? "GZ" : options.TagPrefix.Trim();

            var storyBands = new List<Tuple<int, double, double>>();
            if (grid.Mode == AxisGridMode.ThreeDimensional && levels.Count >= 2)
            {
                if (options.SegmentedByStory)
                {
                    List<int> storyFilter = ResolveIndexFilter(options.LevelIndices, levels.Count - 1);
                    foreach (int k in storyFilter)
                    {
                        double h = levels[k + 1] - levels[k];
                        if (h > 1e-3)
                            storyBands.Add(Tuple.Create(k, levels[k], h));
                    }
                }
                else
                {
                    double totalH = levels[levels.Count - 1] - levels[0];
                    storyBands.Add(Tuple.Create(0, levels[0], Math.Max(200.0, totalH)));
                }
            }
            else
            {
                double h = Math.Max(200.0, options.DefaultHeightMm);
                storyBands.Add(Tuple.Create(0, levels[0], h));
            }

            var results = new List<PlannedGridColumn>();
            foreach (Tuple<int, double, double> band in storyBands)
            {
                int k = band.Item1;
                double baseLevel = band.Item2;
                double height = band.Item3;

                foreach (int i in xFilter)
                {
                    foreach (int j in yFilter)
                    {
                        bool onXEdge = i == 0 || i == xs.Length - 1;
                        bool onYEdge = j == 0 || j == ys.Length - 1;
                        bool isCorner = onXEdge && onYEdge;
                        bool isEdge = !isCorner && (onXEdge || onYEdge);

                        string sec = isCorner ? cornerSec : (isEdge ? edgeSec : defaultSec);
                        double x = xs[i];
                        double y = ys[j];
                        double z = ComputeSlopeZ(grid, x, y) + baseLevel + options.BaseElevationOffsetMm;

                        results.Add(new PlannedGridColumn
                        {
                            SlotKey = AxisGridSlotKey.Column(i, j, k),
                            XIndex = i,
                            YIndex = j,
                            LevelIndex = k,
                            BasePoint = new AxisGridPoint(x, y, z),
                            Height = height,
                            SectionName = sec,
                            RoleTag = string.Format(CultureInfo.InvariantCulture, "{0}-{1}{2}-L{3}",
                                prefix, xLabels[i], yLabels[j], k + 1),
                            IsCorner = isCorner,
                            IsEdge = isEdge
                        });
                    }
                }
            }

            return results;
        }

        public static List<PlannedGridBeam> PlanBeams(AxisGridParams grid, AxisGridBeamOptions options)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            options = options ?? new AxisGridBeamOptions();

            double[] xs = BuildCoordinates(grid.OriginX, grid.XSpacings);
            double[] ys = BuildCoordinates(grid.OriginY, grid.YSpacings);
            List<string> xLabels = BuildXLabels(grid, xs.Length);
            List<string> yLabels = BuildYLabels(grid, ys.Length);
            List<double> levels = GetSortedLevels(grid);

            List<int> xFilter = ResolveIndexFilter(options.XIndices, xs.Length);
            List<int> yFilter = ResolveIndexFilter(options.YIndices, ys.Length);
            var xSet = new HashSet<int>(xFilter);
            var ySet = new HashSet<int>(yFilter);

            List<int> targetLevels;
            if (options.TargetLevelIndices != null && options.TargetLevelIndices.Count > 0)
            {
                targetLevels = ResolveIndexFilter(options.TargetLevelIndices, levels.Count);
            }
            else if (grid.Mode == AxisGridMode.ThreeDimensional && levels.Count > 1)
            {
                targetLevels = Enumerable.Range(1, levels.Count - 1).ToList();
            }
            else
            {
                targetLevels = new List<int> { 0 };
            }

            string primarySec = string.IsNullOrWhiteSpace(options.PrimarySectionName)
                ? "HN350x175x7x11" : options.PrimarySectionName.Trim();
            string secondarySec = string.IsNullOrWhiteSpace(options.SecondarySectionName)
                ? "HN250x125x6x9" : options.SecondarySectionName.Trim();
            string prefix = string.IsNullOrWhiteSpace(options.TagPrefix) ? "GL" : options.TagPrefix.Trim();
            string secPrefix = string.IsNullOrWhiteSpace(options.SecondaryTagPrefix) ? "CL" : options.SecondaryTagPrefix.Trim();

            int subDivs = Math.Max(2, Math.Min(4, options.SecondarySubdivisions));
            var results = new List<PlannedGridBeam>();

            foreach (int k in targetLevels)
            {
                double levelZ = levels[k] + options.ElevationOffsetMm;
                int colLevelIdx = k > 0 ? k - 1 : 0;

                // 主梁沿 X 方向（位于各 Y 轴上，连接相邻 X 轴 i -> i+1）
                if (options.Direction == AxisGridBeamDirection.XOnly || options.Direction == AxisGridBeamDirection.Both)
                {
                    foreach (int j in yFilter)
                    {
                        for (int i = 0; i < xs.Length - 1; i++)
                        {
                            if (!xSet.Contains(i) || !xSet.Contains(i + 1)) continue;
                            double x0 = xs[i];
                            double x1 = xs[i + 1];
                            double y = ys[j];
                            double z0 = ComputeSlopeZ(grid, x0, y) + levelZ;
                            double z1 = ComputeSlopeZ(grid, x1, y) + levelZ;

                            results.Add(new PlannedGridBeam
                            {
                                SlotKey = AxisGridSlotKey.BeamX(j, i, i + 1, k),
                                StartPoint = new AxisGridPoint(x0, y, z0),
                                EndPoint = new AxisGridPoint(x1, y, z1),
                                SectionName = primarySec,
                                IsSecondary = false,
                                Direction = "X",
                                LevelIndex = k,
                                StartColumnSlotKey = AxisGridSlotKey.Column(i, j, colLevelIdx),
                                EndColumnSlotKey = AxisGridSlotKey.Column(i + 1, j, colLevelIdx),
                                Tag = string.Format(CultureInfo.InvariantCulture, "{0}X-{1}({2}-{3})-L{4}",
                                    prefix, yLabels[j], xLabels[i], xLabels[i + 1], k + 1)
                            });
                        }
                    }
                }

                // 主梁沿 Y 方向（位于各 X 轴上，连接相邻 Y 轴 j -> j+1）
                if (options.Direction == AxisGridBeamDirection.YOnly || options.Direction == AxisGridBeamDirection.Both)
                {
                    foreach (int i in xFilter)
                    {
                        for (int j = 0; j < ys.Length - 1; j++)
                        {
                            if (!ySet.Contains(j) || !ySet.Contains(j + 1)) continue;
                            double x = xs[i];
                            double y0 = ys[j];
                            double y1 = ys[j + 1];
                            double z0 = ComputeSlopeZ(grid, x, y0) + levelZ;
                            double z1 = ComputeSlopeZ(grid, x, y1) + levelZ;

                            results.Add(new PlannedGridBeam
                            {
                                SlotKey = AxisGridSlotKey.BeamY(i, j, j + 1, k),
                                StartPoint = new AxisGridPoint(x, y0, z0),
                                EndPoint = new AxisGridPoint(x, y1, z1),
                                SectionName = primarySec,
                                IsSecondary = false,
                                Direction = "Y",
                                LevelIndex = k,
                                StartColumnSlotKey = AxisGridSlotKey.Column(i, j, colLevelIdx),
                                EndColumnSlotKey = AxisGridSlotKey.Column(i, j + 1, colLevelIdx),
                                Tag = string.Format(CultureInfo.InvariantCulture, "{0}Y-{1}({2}-{3})-L{4}",
                                    prefix, xLabels[i], yLabels[j], yLabels[j + 1], k + 1)
                            });
                        }
                    }
                }

                // 次梁等分（2/3/4 等分每个开间）
                if (options.IncludeSecondaryBeams && subDivs >= 2)
                {
                    for (int i = 0; i < xs.Length - 1; i++)
                    {
                        if (!xSet.Contains(i) || !xSet.Contains(i + 1)) continue;
                        for (int j = 0; j < ys.Length - 1; j++)
                        {
                            if (!ySet.Contains(j) || !ySet.Contains(j + 1)) continue;

                            if (options.SecondaryBeamDirection == AxisGridBeamDirection.XOnly ||
                                options.SecondaryBeamDirection == AxisGridBeamDirection.Both)
                            {
                                double bayY = ys[j + 1] - ys[j];
                                for (int m = 1; m < subDivs; m++)
                                {
                                    double ySub = ys[j] + bayY * m / subDivs;
                                    double x0 = xs[i];
                                    double x1 = xs[i + 1];
                                    double z0 = ComputeSlopeZ(grid, x0, ySub) + levelZ;
                                    double z1 = ComputeSlopeZ(grid, x1, ySub) + levelZ;

                                    results.Add(new PlannedGridBeam
                                    {
                                        SlotKey = AxisGridSlotKey.SecondaryBeam("X", i, j, m, k),
                                        StartPoint = new AxisGridPoint(x0, ySub, z0),
                                        EndPoint = new AxisGridPoint(x1, ySub, z1),
                                        SectionName = secondarySec,
                                        IsSecondary = true,
                                        Direction = "X",
                                        LevelIndex = k,
                                        Tag = string.Format(CultureInfo.InvariantCulture, "{0}X-{1}{2}-{3}-L{4}",
                                            secPrefix, xLabels[i], yLabels[j], m, k + 1)
                                    });
                                }
                            }

                            if (options.SecondaryBeamDirection == AxisGridBeamDirection.YOnly ||
                                options.SecondaryBeamDirection == AxisGridBeamDirection.Both)
                            {
                                double bayX = xs[i + 1] - xs[i];
                                for (int m = 1; m < subDivs; m++)
                                {
                                    double xSub = xs[i] + bayX * m / subDivs;
                                    double y0 = ys[j];
                                    double y1 = ys[j + 1];
                                    double z0 = ComputeSlopeZ(grid, xSub, y0) + levelZ;
                                    double z1 = ComputeSlopeZ(grid, xSub, y1) + levelZ;

                                    results.Add(new PlannedGridBeam
                                    {
                                        SlotKey = AxisGridSlotKey.SecondaryBeam("Y", i, j, m, k),
                                        StartPoint = new AxisGridPoint(xSub, y0, z0),
                                        EndPoint = new AxisGridPoint(xSub, y1, z1),
                                        SectionName = secondarySec,
                                        IsSecondary = true,
                                        Direction = "Y",
                                        LevelIndex = k,
                                        Tag = string.Format(CultureInfo.InvariantCulture, "{0}Y-{1}{2}-{3}-L{4}",
                                            secPrefix, xLabels[i], yLabels[j], m, k + 1)
                                    });
                                }
                            }
                        }
                    }
                }
            }

            return results;
        }

        public static PlannedGridPlatform PlanPlatform(AxisGridParams grid, AxisGridPlatformOptions options)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            options = options ?? new AxisGridPlatformOptions();

            double[] xs = BuildCoordinates(grid.OriginX, grid.XSpacings);
            double[] ys = BuildCoordinates(grid.OriginY, grid.YSpacings);
            List<double> levels = GetSortedLevels(grid);

            int x0Idx = ClampIndex(options.XStartIndex, 0, xs.Length - 1);
            int x1Idx = options.XEndIndex < 0 ? xs.Length - 1 : ClampIndex(options.XEndIndex, 0, xs.Length - 1);
            if (x0Idx > x1Idx) { int tmp = x0Idx; x0Idx = x1Idx; x1Idx = tmp; }

            int y0Idx = ClampIndex(options.YStartIndex, 0, ys.Length - 1);
            int y1Idx = options.YEndIndex < 0 ? ys.Length - 1 : ClampIndex(options.YEndIndex, 0, ys.Length - 1);
            if (y0Idx > y1Idx) { int tmp = y0Idx; y0Idx = y1Idx; y1Idx = tmp; }

            int levelIdx = options.LevelIndex < 0
                ? levels.Count - 1
                : ClampIndex(options.LevelIndex, 0, levels.Count - 1);

            double minX = xs[x0Idx];
            double maxX = xs[x1Idx];
            double minY = ys[y0Idx];
            double maxY = ys[y1Idx];
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;
            double elevZ = ComputeSlopeZ(grid, cx, cy) + levels[levelIdx] + options.ElevationOffsetMm;

            string slotKey = AxisGridSlotKey.Platform(x0Idx, x1Idx, y0Idx, y1Idx, levelIdx);
            return BuildPlatformPlan(slotKey, minX, maxX, minY, maxY, elevZ, options);
        }

        /// <summary>按实测包围盒与立柱句柄集合规划平台（用于从选定立柱组快速生平台）。</summary>
        public static PlannedGridPlatform PlanPlatformFromBounds(
            double minX,
            double maxX,
            double minY,
            double maxY,
            double elevationZ,
            IEnumerable<string> columnHandleHexes,
            AxisGridPlatformOptions options)
        {
            options = options ?? new AxisGridPlatformOptions();
            string slotKey = AxisGridSlotKey.PlatformFromColumns(columnHandleHexes);
            return BuildPlatformPlan(slotKey, minX, maxX, minY, maxY, elevationZ + options.ElevationOffsetMm, options);
        }

        private static PlannedGridPlatform BuildPlatformPlan(
            string slotKey,
            double minX,
            double maxX,
            double minY,
            double maxY,
            double elevationZ,
            AxisGridPlatformOptions options)
        {
            double overhang = Math.Max(0.0, options.OverhangMarginMm);
            double x0 = Math.Min(minX, maxX) - overhang;
            double x1 = Math.Max(minX, maxX) + overhang;
            double y0 = Math.Min(minY, maxY) - overhang;
            double y1 = Math.Max(minY, maxY) + overhang;

            double span = Math.Max(100.0, x1 - x0);
            double length = Math.Max(100.0, y1 - y0);
            double thickness = Math.Max(2.0, options.ThicknessMm);
            double cx = (x0 + x1) * 0.5;
            double cy = (y0 + y1) * 0.5;
            string prefix = string.IsNullOrWhiteSpace(options.TagPrefix) ? "PT" : options.TagPrefix.Trim();

            var plan = new PlannedGridPlatform
            {
                SlotKey = slotKey,
                Origin = new AxisGridPoint(cx, cy, elevationZ),
                Span = span,
                Length = length,
                Thickness = thickness,
                ElevationZ = elevationZ,
                SurfaceType = options.SurfaceType,
                Tag = prefix + "-01"
            };

            if (options.IncludeHandrails)
            {
                double inset = Math.Min(60.0, Math.Min(span, length) * 0.1);
                double hx0 = x0 + inset;
                double hx1 = x1 - inset;
                double hy0 = y0 + inset;
                double hy1 = y1 - inset;
                double railZ = elevationZ + thickness;
                double railH = Math.Max(1050.0, options.HandrailHeightMm);
                double spacing = Math.Max(900.0, Math.Min(1500.0, options.HandrailPostSpacingMm));

                var corners = new[]
                {
                    new AxisGridPoint(hx0, hy0, railZ),
                    new AxisGridPoint(hx1, hy0, railZ),
                    new AxisGridPoint(hx1, hy1, railZ),
                    new AxisGridPoint(hx0, hy1, railZ)
                };

                for (int edge = 0; edge < 4; edge++)
                {
                    AxisGridPoint p0 = corners[edge];
                    AxisGridPoint p1 = corners[(edge + 1) % 4];
                    double dx = p1.X - p0.X;
                    double dy = p1.Y - p0.Y;
                    double segLen = Math.Sqrt(dx * dx + dy * dy);
                    if (segLen < 200.0) continue;

                    plan.OptionalHandrailSegments.Add(new PlannedHandrailSegment
                    {
                        SlotKey = AxisGridSlotKey.PlatformHandrail(slotKey, edge),
                        EdgeIndex = edge,
                        StartPoint = p0,
                        EndPoint = p1,
                        Length = segLen,
                        RotationRad = Math.Atan2(dy, dx),
                        Height = railH,
                        PostSpacing = spacing,
                        Tag = string.Format(CultureInfo.InvariantCulture, "{0}-HR-{1}", prefix, edge + 1)
                    });
                }
            }

            return plan;
        }

        public static List<PlannedGridBrace> PlanBraces(AxisGridParams grid, AxisGridBraceOptions options)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            options = options ?? new AxisGridBraceOptions();

            int xCount = (grid.XSpacings == null ? 0 : grid.XSpacings.Count) + 1;
            int yCount = (grid.YSpacings == null ? 0 : grid.YSpacings.Count) + 1;
            List<double> levels = GetSortedLevels(grid);

            List<int> levelIndices;
            if (grid.Mode == AxisGridMode.ThreeDimensional && options.SegmentedByStory && levels.Count >= 2)
            {
                levelIndices = ResolveIndexFilter(options.LevelIndices, levels.Count - 1);
            }
            else
            {
                levelIndices = new List<int> { 0 };
            }

            var results = new List<PlannedGridBrace>();

            foreach (int k in levelIndices)
            {
                if ((options.Direction == AxisGridBraceDirection.AlongX || options.Direction == AxisGridBraceDirection.Both) &&
                    xCount >= 2 && yCount >= 1)
                {
                    List<int> yAxes = ResolveOuterOrExplicitFilter(options.AxisIndices, yCount);
                    List<int> xBays = ResolveOuterOrExplicitFilter(options.BayIndices, xCount - 1);

                    foreach (int yIdx in yAxes)
                    {
                        foreach (int bay in xBays)
                        {
                            results.Add(new PlannedGridBrace
                            {
                                SlotKey = AxisGridSlotKey.Brace("X", yIdx, bay, bay + 1, k),
                                ColASlotKey = AxisGridSlotKey.Column(bay, yIdx, k),
                                ColBSlotKey = AxisGridSlotKey.Column(bay + 1, yIdx, k),
                                Pattern = options.Pattern,
                                Direction = "X",
                                AxisIndex = yIdx,
                                BayStartIndex = bay,
                                BayEndIndex = bay + 1,
                                LevelIndex = k
                            });
                        }
                    }
                }

                if ((options.Direction == AxisGridBraceDirection.AlongY || options.Direction == AxisGridBraceDirection.Both) &&
                    yCount >= 2 && xCount >= 1)
                {
                    List<int> xAxes = ResolveOuterOrExplicitFilter(options.AxisIndices, xCount);
                    List<int> yBays = ResolveOuterOrExplicitFilter(options.BayIndices, yCount - 1);

                    foreach (int xIdx in xAxes)
                    {
                        foreach (int bay in yBays)
                        {
                            results.Add(new PlannedGridBrace
                            {
                                SlotKey = AxisGridSlotKey.Brace("Y", xIdx, bay, bay + 1, k),
                                ColASlotKey = AxisGridSlotKey.Column(xIdx, bay, k),
                                ColBSlotKey = AxisGridSlotKey.Column(xIdx, bay + 1, k),
                                Pattern = options.Pattern,
                                Direction = "Y",
                                AxisIndex = xIdx,
                                BayStartIndex = bay,
                                BayEndIndex = bay + 1,
                                LevelIndex = k
                            });
                        }
                    }
                }
            }

            return results;
        }

        private static List<string> BuildXLabels(AxisGridParams grid, int xCount)
        {
            var labels = new List<string>(xCount);
            for (int i = 0; i < xCount; i++)
            {
                labels.Add(AxisGridParams.FormatNumber(
                    grid.XStartNumber + i * grid.XNumberStep, grid.XNumberDigits));
            }
            return labels;
        }

        private static List<string> BuildYLabels(AxisGridParams grid, int yCount)
        {
            if (grid.YLabelMode == AxisGridLabelMode.Alphabetic)
            {
                return AxisGridParams.BuildLetterLabels(
                    grid.YStartLetter, grid.YNumberStep, grid.YSkipIoZ, yCount);
            }

            var labels = new List<string>(yCount);
            for (int i = 0; i < yCount; i++)
            {
                labels.Add(AxisGridParams.FormatNumber(
                    grid.YStartNumber + i * grid.YNumberStep, grid.YNumberDigits));
            }
            return labels;
        }

        private static List<int> ResolveIndexFilter(List<int> requested, int count)
        {
            if (count <= 0) return new List<int>();
            if (requested == null || requested.Count == 0)
                return Enumerable.Range(0, count).ToList();

            return requested
                .Where(idx => idx >= 0 && idx < count)
                .Distinct()
                .OrderBy(idx => idx)
                .ToList();
        }

        private static List<int> ResolveOuterOrExplicitFilter(List<int> requested, int count)
        {
            if (count <= 0) return new List<int>();
            if (requested != null && requested.Count > 0)
                return ResolveIndexFilter(requested, count);
            if (count == 1) return new List<int> { 0 };
            return new List<int> { 0, count - 1 };
        }

        private static int ClampIndex(int index, int min, int max)
        {
            if (index < min) return min;
            if (index > max) return max;
            return index;
        }
    }

    // ==================== 确定性拓扑差异协调器 ====================

    public sealed class AxisGridExistingSlot
    {
        public string SlotKey { get; set; } = string.Empty;
        public string HandleHex { get; set; } = string.Empty;
        public AxisGridMemberKind Kind { get; set; }
        public AxisGridMemberOwnership Ownership { get; set; } = AxisGridMemberOwnership.Managed;
    }

    public sealed class AxisGridSlotMatch<TDesired>
    {
        public AxisGridExistingSlot Existing { get; set; }
        public TDesired Desired { get; set; }
    }

    public sealed class AxisGridReconcilePlan<TDesired>
    {
        public List<AxisGridSlotMatch<TDesired>> ToUpdateInPlace { get; } = new List<AxisGridSlotMatch<TDesired>>();
        public List<TDesired> ToCreate { get; } = new List<TDesired>();
        public List<AxisGridExistingSlot> ToEraseManaged { get; } = new List<AxisGridExistingSlot>();
        public List<AxisGridExistingSlot> SkippedDetached { get; } = new List<AxisGridExistingSlot>();
    }

    /// <summary>
    /// 轴网托管构件纯确定性差异规划器：
    /// 仅按拓扑 SlotKey 匹配，绝不使用坐标容差，绝不覆盖或擦除 Detached 构件。
    /// </summary>
    public static class AxisGridReconcilePlanner
    {
        public static AxisGridReconcilePlan<TDesired> PlanDiff<TDesired>(
            IEnumerable<AxisGridExistingSlot> existingSlots,
            IEnumerable<TDesired> desiredSlots,
            Func<TDesired, string> slotKeySelector)
        {
            if (slotKeySelector == null) throw new ArgumentNullException(nameof(slotKeySelector));

            var plan = new AxisGridReconcilePlan<TDesired>();
            var existingByKey = new Dictionary<string, AxisGridExistingSlot>(StringComparer.OrdinalIgnoreCase);

            if (existingSlots != null)
            {
                foreach (AxisGridExistingSlot slot in existingSlots)
                {
                    if (slot == null || string.IsNullOrWhiteSpace(slot.SlotKey)) continue;
                    string key = slot.SlotKey.Trim();
                    // 若同一槽位并存 Detached 与 Managed，优先保护 Detached
                    if (existingByKey.TryGetValue(key, out AxisGridExistingSlot prev))
                    {
                        if (prev.Ownership != AxisGridMemberOwnership.Detached &&
                            slot.Ownership == AxisGridMemberOwnership.Detached)
                        {
                            existingByKey[key] = slot;
                        }
                    }
                    else
                    {
                        existingByKey[key] = slot;
                    }
                }
            }

            var matchedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (desiredSlots != null)
            {
                foreach (TDesired desired in desiredSlots)
                {
                    if (desired == null) continue;
                    string key = (slotKeySelector(desired) ?? string.Empty).Trim();
                    if (key.Length == 0) continue;

                    if (!matchedKeys.Add(key))
                        continue; // 同一目标槽位只处理一次，杜绝重复生成

                    if (existingByKey.TryGetValue(key, out AxisGridExistingSlot existing))
                    {
                        if (existing.Ownership == AxisGridMemberOwnership.Detached)
                        {
                            plan.SkippedDetached.Add(existing);
                        }
                        else
                        {
                            plan.ToUpdateInPlace.Add(new AxisGridSlotMatch<TDesired>
                            {
                                Existing = existing,
                                Desired = desired
                            });
                        }
                    }
                    else
                    {
                        plan.ToCreate.Add(desired);
                    }
                }
            }

            foreach (KeyValuePair<string, AxisGridExistingSlot> kvp in existingByKey)
            {
                if (matchedKeys.Contains(kvp.Key)) continue;
                AxisGridExistingSlot leftover = kvp.Value;
                if (leftover.Ownership == AxisGridMemberOwnership.Detached)
                {
                    plan.SkippedDetached.Add(leftover);
                }
                else
                {
                    plan.ToEraseManaged.Add(leftover);
                }
            }

            return plan;
        }
    }
}
