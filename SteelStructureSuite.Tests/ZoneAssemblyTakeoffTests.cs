using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// 区域成套（平台 / 管廊 / 走道桥）布局解析、管廊层数边界、支撑模式语义与逐跨算量回归测试。
    /// 覆盖 DEF-03、DEF-04、DEF-06 与 DEF-07（建模/算量语义部分）。
    /// </summary>
    public class ZoneAssemblyTakeoffTests
    {
        private static SectionProfile MustGetSection(string name)
        {
            SectionProfile prof = SectionCatalogService.TryFindByName(name);
            Assert.NotNull(prof);
            return prof;
        }

        // ====================================================================
        // DEF-03: 管廊成套算量读取 ZoneBaysXText 并按逐跨截面分组
        // ====================================================================

        [Fact]
        public void PipeRackTakeoff_UsesZoneBaysXText_AndGroupsColumnsBeamsBracesByBay()
        {
            SectionProfile defCol = MustGetSection("HW200x200x8x12");
            SectionProfile defBeam = MustGetSection("HN250x125x6x9");
            SectionProfile defBrace = MustGetSection("L63x63x6");

            // 3 跨不等跨总长 15000mm（6000 + 4000 + 5000），各跨自定义不同柱/梁/支撑截面
            string zoneBaysX =
                "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;" +
                "4000,,,,;" +
                "5000,HW300x300x10x15,HN300x150x6.5x9,,L90x90x8";

            // 同时传入旧 RackBaySpacingsText，验证 ZoneBaysXText 优先级更高
            ZoneAssemblyTakeoffResult res = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                defCol, defBeam, defBrace,
                rackWidth: 4000.0,
                totalLength: 15000.0,
                topH: 4800.0,
                tierGap: 1500.0,
                bayCount: 4,
                zoneBaysXText: zoneBaysX,
                rackBaySpacingsText: "3000,3000,3000,3000",
                rackTierCount: 2,
                braceMode: RackBraceMode.Both);

            Assert.Equal(3, res.BaysX);
            Assert.Equal(2, res.ActualTierCount);

            // 4 榀门架（i=0..3）:
            // i=0 -> bay[0] HW250 (2 根), i=1 -> bay[1] 默认 HW200 (2 根),
            // i=2 -> bay[2] HW300 (2 根), i=3 -> bay[2] HW300 (2 根) => HW300 共 4 根
            var cols = res.Members.Where(m => m.PartRole == "管廊立柱").ToList();
            Assert.Equal(3, cols.Count);
            Assert.Equal(2, cols.Single(c => c.Profile.Name == "HW250x250x9x14").Count);
            Assert.Equal(2, cols.Single(c => c.Profile.Name == "HW200x200x8x12").Count);
            Assert.Equal(4, cols.Single(c => c.Profile.Name == "HW300x300x10x15").Count);

            // 柱脚底板与立柱分组一致，总数 = 8
            var plates = res.Plates.Where(p => p.PartRole == "柱脚底板").ToList();
            Assert.Equal(3, plates.Count);
            Assert.Equal(8, plates.Sum(p => p.Count));

            // 第 1 层横梁：i=0 HN350 (1), i=1 默认 HN250 (1), i=2,3 HN300 (2)
            var t1Trans = res.Members.Where(m => m.PartRole == "第1层横梁").ToList();
            Assert.Equal(3, t1Trans.Count);
            Assert.Equal(1, t1Trans.Single(b => b.Profile.Name == "HN350x175x7x11").Count);
            Assert.Equal(1, t1Trans.Single(b => b.Profile.Name == "HN250x125x6x9").Count);
            Assert.Equal(2, t1Trans.Single(b => b.Profile.Name == "HN300x150x6.5x9").Count);

            // 第 1 层纵梁：按逐跨截面与段长分组，每跨 2 根
            var t1Long = res.Members.Where(m => m.PartRole == "第1层纵梁").ToList();
            Assert.Equal(3, t1Long.Count);
            Assert.Equal(6000.0, t1Long.Single(b => b.Profile.Name == "HN350x175x7x11").SingleLengthMm, 1);
            Assert.Equal(2, t1Long.Single(b => b.Profile.Name == "HN350x175x7x11").Count);
            Assert.Equal(4000.0, t1Long.Single(b => b.Profile.Name == "HN250x125x6x9").SingleLengthMm, 1);
            Assert.Equal(5000.0, t1Long.Single(b => b.Profile.Name == "HN300x150x6.5x9").SingleLengthMm, 1);

            // 端跨支撑：bay[0] (6000mm, L75x75x6, 4根) + bay[2] (5000mm, L90x90x8, 4根)
            double colTop = Math.Max(500.0, 4800.0 - defBeam.H);
            double braceDz = Math.Max(500.0, colTop - 250.0);
            var braces = res.Members.Where(m => m.PartRole == "柱间支撑").ToList();
            Assert.Equal(2, braces.Count);
            var b0 = braces.Single(b => b.Profile.Name == "L75x75x6");
            var b2 = braces.Single(b => b.Profile.Name == "L90x90x8");
            Assert.Equal(4, b0.Count);
            Assert.Equal(Math.Sqrt(6000.0 * 6000.0 + braceDz * braceDz), b0.SingleLengthMm, 2);
            Assert.Equal(4, b2.Count);
            Assert.Equal(Math.Sqrt(5000.0 * 5000.0 + braceDz * braceDz), b2.SingleLengthMm, 2);
        }

        [Fact]
        public void PipeRackTakeoff_WithoutZoneBaysXText_PreservesLegacyUniformBehavior()
        {
            SectionProfile col = MustGetSection("HW200x200x8x12");
            SectionProfile beam = MustGetSection("HN250x125x6x9");
            SectionProfile brace = MustGetSection("L63x63x6");

            ZoneAssemblyTakeoffResult res = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace,
                rackWidth: 3000.0,
                totalLength: 12000.0,
                topH: 4800.0,
                tierGap: 1600.0,
                bayCount: 3,
                zoneBaysXText: null,
                rackBaySpacingsText: null,
                rackTierCount: 0,
                braceMode: RackBraceMode.Both);

            Assert.Equal(3, res.BaysX);
            Assert.Equal(3, res.ActualTierCount);

            var colLine = Assert.Single(res.Members, m => m.PartRole == "管廊立柱");
            Assert.Equal(8, colLine.Count);
            Assert.Equal(col.Name, colLine.Profile.Name);

            var t1Trans = Assert.Single(res.Members, m => m.PartRole == "第1层横梁");
            Assert.Equal(4, t1Trans.Count);
            Assert.Equal(3000.0, t1Trans.SingleLengthMm, 1);

            var t1Long = Assert.Single(res.Members, m => m.PartRole == "第1层纵梁");
            Assert.Equal(2, t1Long.Count);
            Assert.Equal(12000.0, t1Long.SingleLengthMm, 1);

            var braceLine = Assert.Single(res.Members, m => m.PartRole == "柱间支撑");
            Assert.Equal(8, braceLine.Count);
            double colTop = Math.Max(500.0, 4800.0 - beam.H);
            double braceDz = Math.Max(500.0, colTop - 250.0);
            Assert.Equal(Math.Sqrt(4000.0 * 4000.0 + braceDz * braceDz), braceLine.SingleLengthMm, 2);
        }

        // ====================================================================
        // DEF-04: 平台与走道桥逐段截面、不等跨跨距与 bays==1 支撑根数
        // ====================================================================

        [Fact]
        public void PlatformTakeoff_UsesPerBayLengthsAndSections_ForMainBeamsSecondaryAndBraces()
        {
            SectionProfile defCol = MustGetSection("HW200x200x8x12");
            SectionProfile defBeam = MustGetSection("HN250x125x6x9");
            SectionProfile defBrace = MustGetSection("L63x63x6");

            // X 向 2 跨不等跨 6000 + 3000 = 9000mm，带自定义主梁与首跨支撑截面
            string zoneX = "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;3000,,HN250x125x6x9,,";
            // Y 向 2 跨不等跨 2000 + 4000 = 6000mm，带自定义主梁、次梁与首跨支撑截面
            string zoneY = "2000,,HN300x150x6.5x9,HN150x75x5x7,L90x90x8;4000,,HN250x125x6x9,HN200x100x5.5x8,";

            ZoneAssemblyTakeoffResult res = ZoneAssemblyTakeoffRules.BuildPlatformStructuralTakeoff(
                defCol, defBeam, defBrace,
                span: 9000.0,
                len: 6000.0,
                h: 3600.0,
                bayCount: 3,
                zoneBaysXText: zoneX,
                zoneBaysYText: zoneY);

            Assert.Equal(2, res.BaysX);
            Assert.Equal(2, res.BaysY);

            // 柱间支撑：Y 首跨 2000mm 使用 L90x90x8 (4根)，X 首跨 6000mm 使用 L75x75x6 (2根)
            double colTop = Math.Max(300.0, 3600.0 - defBeam.H);
            double braceZ0 = Math.Min(150.0, colTop * 0.08);
            double braceZ1 = Math.Max(braceZ0 + 300.0, colTop - 80.0);
            double braceDz = braceZ1 - braceZ0;

            var braces = res.Members.Where(m => m.PartRole == "柱间支撑").ToList();
            Assert.Equal(2, braces.Count);
            var yBrace = braces.Single(b => b.Profile.Name == "L90x90x8");
            var xBrace = braces.Single(b => b.Profile.Name == "L75x75x6");
            Assert.Equal(4, yBrace.Count);
            Assert.Equal(Math.Sqrt(2000.0 * 2000.0 + braceDz * braceDz), yBrace.SingleLengthMm, 2);
            Assert.Equal(2, xBrace.Count);
            Assert.Equal(Math.Sqrt(6000.0 * 6000.0 + braceDz * braceDz), xBrace.SingleLengthMm, 2);

            // 主梁：X 向 2 组（每组 baysY+1=3 根），Y 向 2 组（每组 baysX+1=3 根）
            var mainBeams = res.Members.Where(m => m.PartRole == "平台主梁").ToList();
            Assert.Contains(mainBeams, b => b.Profile.Name == "HN350x175x7x11" && b.Count == 3 && Math.Abs(b.SingleLengthMm - 6000.0) < 1.0);
            Assert.Contains(mainBeams, b => b.Profile.Name == "HN250x125x6x9" && b.Count == 3 && Math.Abs(b.SingleLengthMm - 3000.0) < 1.0);
            Assert.Contains(mainBeams, b => b.Profile.Name == "HN300x150x6.5x9" && b.Count == 3 && Math.Abs(b.SingleLengthMm - 2000.0) < 1.0);
            Assert.Contains(mainBeams, b => b.Profile.Name == "HN250x125x6x9" && b.Count == 3 && Math.Abs(b.SingleLengthMm - 4000.0) < 1.0);

            // 次梁：Y 向 2 跨各 1 道，分别使用 HN150x75x5x7 和 HN200x100x5.5x8
            var secBeams = res.Members.Where(m => m.PartRole == "平台次梁").ToList();
            Assert.Equal(2, secBeams.Count);
            Assert.Equal(1, secBeams.Single(b => b.Profile.Name == "HN150x75x5x7").Count);
            Assert.Equal(1, secBeams.Single(b => b.Profile.Name == "HN200x100x5.5x8").Count);
        }

        [Fact]
        public void WalkwayTakeoff_UsesPerBaySectionsAndActualEndBaySpans()
        {
            SectionProfile defCol = MustGetSection("HW200x200x8x12");
            SectionProfile defBeam = MustGetSection("HN250x125x6x9");
            SectionProfile defBrace = MustGetSection("L63x63x6");

            // 3 跨不等跨 5400 + 1800 + 3600 = 10800mm（原 defaultBays=4 时 bayPitch 会错算成 2700）
            string zoneX =
                "5400,HW250x250x9x14,HN350x175x7x11,HN150x75x5x7,L75x75x6;" +
                "1800,,,,;" +
                "3600,,HN300x150x6.5x9,HN200x100x5.5x8,L90x90x8";

            ZoneAssemblyTakeoffResult res = ZoneAssemblyTakeoffRules.BuildWalkwayStructuralTakeoff(
                defCol, defBeam, defBrace,
                span: 10800.0,
                len: 1800.0,
                h: 3500.0,
                bayCount: 4,
                zoneBaysXText: zoneX);

            Assert.Equal(3, res.BaysX);

            // 横梁：i=0 HN350 (1), i=1 默认 HN250 (1), i=2,3 HN300 (2)
            var trans = res.Members.Where(m => m.PartRole == "通廊横梁").ToList();
            Assert.Equal(1, trans.Single(b => b.Profile.Name == "HN350x175x7x11").Count);
            Assert.Equal(1, trans.Single(b => b.Profile.Name == "HN250x125x6x9").Count);
            Assert.Equal(2, trans.Single(b => b.Profile.Name == "HN300x150x6.5x9").Count);

            // 纵梁：每跨 2 根按段长与截面分组
            var longs = res.Members.Where(m => m.PartRole == "通廊纵梁").ToList();
            Assert.Equal(3, longs.Count);
            Assert.Equal(5400.0, longs.Single(b => b.Profile.Name == "HN350x175x7x11").SingleLengthMm, 1);
            Assert.Equal(1800.0, longs.Single(b => b.Profile.Name == "HN250x125x6x9").SingleLengthMm, 1);
            Assert.Equal(3600.0, longs.Single(b => b.Profile.Name == "HN300x150x6.5x9").SingleLengthMm, 1);

            // 次梁与三维一致：
            // bay0 (5400): ceil(5400/1800)=3 -> 2 根 HN150x75x5x7
            // bay1 (1800): ceil(1800/1800)=1 -> 0 根
            // bay2 (3600): ceil(3600/1800)=2 -> 1 根 HN200x100x5.5x8
            var secs = res.Members.Where(m => m.PartRole == "通廊次梁").ToList();
            Assert.Equal(2, secs.Count);
            Assert.Equal(2, secs.Single(b => b.Profile.Name == "HN150x75x5x7").Count);
            Assert.Equal(1, secs.Single(b => b.Profile.Name == "HN200x100x5.5x8").Count);

            // 端跨支撑：bay0 (5400mm, L75x75x6, 4根) + bay2 (3600mm, L90x90x8, 4根)
            double colTop = Math.Max(500.0, 3500.0 - defBeam.H);
            double braceDz = Math.Max(500.0, colTop - 250.0);
            var braces = res.Members.Where(m => m.PartRole == "柱间支撑").ToList();
            Assert.Equal(2, braces.Count);
            var b0 = braces.Single(b => b.Profile.Name == "L75x75x6");
            var b2 = braces.Single(b => b.Profile.Name == "L90x90x8");
            Assert.Equal(4, b0.Count);
            Assert.Equal(Math.Sqrt(5400.0 * 5400.0 + braceDz * braceDz), b0.SingleLengthMm, 2);
            Assert.Equal(4, b2.Count);
            Assert.Equal(Math.Sqrt(3600.0 * 3600.0 + braceDz * braceDz), b2.SingleLengthMm, 2);
        }

        [Fact]
        public void WalkwayTakeoff_SingleBay_GeneratesFourBracesNotEight_WithActualBaySpan()
        {
            SectionProfile defCol = MustGetSection("HW200x200x8x12");
            SectionProfile defBeam = MustGetSection("HN250x125x6x9");
            SectionProfile defBrace = MustGetSection("L63x63x6");

            // 单跨 6000mm（注意 defaultBays=3 时若先算 bayPitch 会得到错误的 2000mm）
            ZoneAssemblyTakeoffResult res = ZoneAssemblyTakeoffRules.BuildWalkwayStructuralTakeoff(
                defCol, defBeam, defBrace,
                span: 6000.0,
                len: 1600.0,
                h: 3200.0,
                bayCount: 3,
                zoneBaysXText: "6000,,,,L75x75x6");

            Assert.Equal(1, res.BaysX);

            var braceLine = Assert.Single(res.Members, m => m.PartRole == "柱间支撑");
            Assert.Equal("L75x75x6", braceLine.Profile.Name);
            Assert.Equal(4, braceLine.Count);

            double colTop = Math.Max(500.0, 3200.0 - defBeam.H);
            double braceDz = Math.Max(500.0, colTop - 250.0);
            double expectedDiag = Math.Sqrt(6000.0 * 6000.0 + braceDz * braceDz);
            Assert.Equal(expectedDiag, braceLine.SingleLengthMm, 2);
        }

        // ====================================================================
        // DEF-06: 管廊手动层数在边界高度不静默丢层，及回退自动边界
        // ====================================================================

        [Theory]
        [InlineData(2400.0, 2)]
        [InlineData(3600.0, 3)]
        [InlineData(4800.0, 4)]
        [InlineData(6000.0, 5)]
        [InlineData(7200.0, 6)]
        public void PipeRackTiers_ManualBoundaryHeights_DoNotSilentlyDropBottomTier(double topH, int requestedTiers)
        {
            SectionProfile col = MustGetSection("HW200x200x8x12");
            SectionProfile beam = MustGetSection("HN250x125x6x9");
            SectionProfile brace = MustGetSection("L63x63x6");

            List<double> centerZs = ZoneAssemblyTakeoffRules.ResolveRackTierBeamCenterElevations(
                topH, tierGap: 1500.0, requestedTierCount: requestedTiers, beamHeightMm: beam.H,
                out double gap, out bool fellBack);

            Assert.False(fellBack);
            Assert.Equal(1200.0, gap, 4);
            Assert.Equal(requestedTiers, centerZs.Count);
            // 最底层梁顶标高恰好等于 1200mm，因此梁中心标高 = 1200 - beam.H / 2
            Assert.Equal(1200.0 - beam.H * 0.5, centerZs[centerZs.Count - 1], 4);

            // 算量侧也必须生成完整的 requestedTiers 层横梁与纵梁
            ZoneAssemblyTakeoffResult takeoff = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace,
                rackWidth: 3000.0,
                totalLength: 12000.0,
                topH: topH,
                tierGap: 1500.0,
                bayCount: 3,
                zoneBaysXText: null,
                rackBaySpacingsText: null,
                rackTierCount: requestedTiers,
                braceMode: RackBraceMode.Both);

            Assert.Equal(requestedTiers, takeoff.ActualTierCount);
            Assert.False(takeoff.TierFellBackToAuto);
            for (int t = 1; t <= requestedTiers; t++)
            {
                Assert.Contains(takeoff.Members, m => m.PartRole == $"第{t}层横梁");
                Assert.Contains(takeoff.Members, m => m.PartRole == $"第{t}层纵梁");
            }
        }

        [Theory]
        [InlineData(2400.0, 3)]
        [InlineData(3599.0, 3)]
        [InlineData(3600.0, 4)]
        [InlineData(4800.0, 5)]
        public void PipeRackTiers_ManualBelowMinClearance_FallsBackToAuto(double topH, int requestedTiers)
        {
            List<double> manualCenterZs = ZoneAssemblyTakeoffRules.ResolveRackTierBeamCenterElevations(
                topH, tierGap: 1500.0, requestedTierCount: requestedTiers, beamHeightMm: 250.0,
                out double manualGap, out bool fellBack);

            List<double> autoCenterZs = ZoneAssemblyTakeoffRules.ResolveRackTierBeamCenterElevations(
                topH, tierGap: 1500.0, requestedTierCount: 0, beamHeightMm: 250.0,
                out double autoGap, out bool autoFellBack);

            Assert.True(fellBack);
            Assert.False(autoFellBack);
            Assert.Equal(autoGap, manualGap, 6);
            Assert.Equal(autoCenterZs.Count, manualCenterZs.Count);
        }

        [Fact]
        public void PipeRackTiers_AutoMode_RemainsUnchanged()
        {
            List<double> zsDefault = ZoneAssemblyTakeoffRules.ResolveRackTierBeamCenterElevations(
                topH: 4800.0, tierGap: 0.0, requestedTierCount: 0, beamHeightMm: 250.0,
                out double gapDefault, out bool fellBackDefault);
            Assert.False(fellBackDefault);
            Assert.Equal(4800.0 * 0.42, gapDefault, 4);
            Assert.Equal(2, zsDefault.Count);

            List<double> zsExplicitGap = ZoneAssemblyTakeoffRules.ResolveRackTierBeamCenterElevations(
                topH: 4500.0, tierGap: 1500.0, requestedTierCount: 0, beamHeightMm: 250.0,
                out double gapExplicit, out bool fellBackExplicit);
            Assert.False(fellBackExplicit);
            Assert.Equal(1500.0, gapExplicit, 4);
            Assert.Equal(3, zsExplicitGap.Count);
        }

        // ====================================================================
        // DEF-07: RackBraceMode.Both 与 EndBayOnly 语义一致（兼容别名）
        // ====================================================================

        [Fact]
        public void PipeRackBraceMode_EndBayOnly_IsNormalizedToBoth_AndProducesIdenticalTakeoff()
        {
            Assert.Equal(RackBraceMode.Both, ZoneAssemblyTakeoffRules.NormalizeRackBraceMode(RackBraceMode.Both));
            Assert.Equal(RackBraceMode.Both, ZoneAssemblyTakeoffRules.NormalizeRackBraceMode(RackBraceMode.EndBayOnly));
            Assert.Equal(RackBraceMode.OneSide, ZoneAssemblyTakeoffRules.NormalizeRackBraceMode(RackBraceMode.OneSide));
            Assert.Equal(RackBraceMode.None, ZoneAssemblyTakeoffRules.NormalizeRackBraceMode(RackBraceMode.None));

            SectionProfile col = MustGetSection("HW200x200x8x12");
            SectionProfile beam = MustGetSection("HN250x125x6x9");
            SectionProfile brace = MustGetSection("L63x63x6");

            ZoneAssemblyTakeoffResult bothRes = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace, 3000.0, 12000.0, 4800.0, 1500.0, 3,
                "4000,,,,L75x75x6;4000,,,,;4000,,,,L75x75x6", null, 3, RackBraceMode.Both);

            ZoneAssemblyTakeoffResult endBayRes = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace, 3000.0, 12000.0, 4800.0, 1500.0, 3,
                "4000,,,,L75x75x6;4000,,,,;4000,,,,L75x75x6", null, 3, RackBraceMode.EndBayOnly);

            ZoneAssemblyTakeoffResult oneSideRes = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace, 3000.0, 12000.0, 4800.0, 1500.0, 3,
                "4000,,,,L75x75x6;4000,,,,;4000,,,,L75x75x6", null, 3, RackBraceMode.OneSide);

            ZoneAssemblyTakeoffResult noneRes = ZoneAssemblyTakeoffRules.BuildPipeRackTakeoff(
                col, beam, brace, 3000.0, 12000.0, 4800.0, 1500.0, 3,
                "4000,,,,L75x75x6;4000,,,,;4000,,,,L75x75x6", null, 3, RackBraceMode.None);

            Assert.Equal(bothRes.Members.Count, endBayRes.Members.Count);
            for (int i = 0; i < bothRes.Members.Count; i++)
            {
                Assert.Equal(bothRes.Members[i].PartRole, endBayRes.Members[i].PartRole);
                Assert.Equal(bothRes.Members[i].Profile.Name, endBayRes.Members[i].Profile.Name);
                Assert.Equal(bothRes.Members[i].Count, endBayRes.Members[i].Count);
                Assert.Equal(bothRes.Members[i].SingleLengthMm, endBayRes.Members[i].SingleLengthMm, 4);
            }

            Assert.Equal(8, bothRes.Members.Where(m => m.PartRole == "柱间支撑").Sum(m => m.Count));
            Assert.Equal(8, endBayRes.Members.Where(m => m.PartRole == "柱间支撑").Sum(m => m.Count));
            Assert.Equal(4, oneSideRes.Members.Where(m => m.PartRole == "柱间支撑").Sum(m => m.Count));
            Assert.DoesNotContain(noneRes.Members, m => m.PartRole == "柱间支撑");
        }

        [Fact]
        public void ExtendedZoneTakeoffs_MultiSpanPortal_IndustrialCorridor_EquipmentFrame_UseZoneBays()
        {
            SectionProfile defCol = MustGetSection("HW200x200x8x12");
            SectionProfile defBeam = MustGetSection("HN250x125x6x9");
            SectionProfile defBrace = MustGetSection("L63x63x6");

            // 1) 多跨连续门式刚架
            ZoneAssemblyTakeoffResult mspf = ZoneAssemblyTakeoffRules.BuildMultiSpanPortalFrameTakeoff(
                defCol, defBeam, defBrace, totalSpan: 12000.0, h: 6000.0, bayCount: 2,
                zoneBaysXText: "5000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;7000,,HN300x150x6.5x9,,L90x90x8");
            Assert.Equal(2, mspf.BaysX);
            Assert.Contains(mspf.Members, m => m.PartRole == "边立柱" && m.Profile.Name == "HW250x250x9x14");
            Assert.Contains(mspf.Members, m => m.PartRole == "连续主梁" && m.Profile.Name == "HN350x175x7x11");
            Assert.Contains(mspf.Members, m => m.PartRole == "连续主梁" && m.Profile.Name == "HN300x150x6.5x9");
            Assert.Contains(mspf.Members, m => m.PartRole == "梁柱隅撑" && m.Profile.Name == "L90x90x8" && m.Count == 2);

            // 2) 装置管廊+悬挑走道
            ZoneAssemblyTakeoffResult ic = ZoneAssemblyTakeoffRules.BuildIndustrialCorridorTakeoff(
                defCol, defBeam, defBrace, totalLength: 12000.0, rackWidth: 3200.0, topH: 6000.0, walkH: 3000.0, bayCount: 2,
                zoneBaysXText: "5000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;7000,,,,L90x90x8");
            Assert.Equal(2, ic.BaysX);
            Assert.Contains(ic.Members, m => m.PartRole == "管廊立柱" && m.Profile.Name == "HW250x250x9x14" && m.Count == 2);
            Assert.Contains(ic.Members, m => m.PartRole == "管廊立柱" && m.Profile.Name == "HW200x200x8x12" && m.Count == 4);
            Assert.Contains(ic.Members, m => m.PartRole == "管廊横梁" && m.Profile.Name == "HN350x175x7x11" && m.Count == 2);
            Assert.Contains(ic.Members, m => m.PartRole == "管廊横梁" && m.Profile.Name == "HN250x125x6x9" && m.Count == 4);
            Assert.Contains(ic.Members, m => m.PartRole == "管廊柱间交叉撑" && m.Profile.Name == "L75x75x6" && m.Count == 4);

            // 3) 设备框架（X/Y 双向逐跨）
            ZoneAssemblyTakeoffResult ef = ZoneAssemblyTakeoffRules.BuildEquipmentFrameTakeoff(
                defCol, defBeam, defBrace, span: 9000.0, len: 6000.0, totalH: 6000.0, floorH: 3000.0, bayCount: 3,
                zoneBaysXText: "4000,HW250x250x9x14,HN350x175x7x11,,;5000,,HN300x150x6.5x9,,",
                zoneBaysYText: "2500,,HN300x150x6.5x9,HN150x75x5x7,;3500,,,HN200x100x5.5x8,");
            Assert.Equal(2, ef.BaysX);
            Assert.Equal(2, ef.BaysY);
            Assert.Equal(2, ef.ActualTierCount);
            Assert.Contains(ef.Members, m => m.PartRole == "框架柱" && m.Profile.Name == "HW250x250x9x14" && m.Count == 3);
            Assert.Contains(ef.Members, m => m.PartRole == "框架柱" && m.Profile.Name == "HW200x200x8x12" && m.Count == 6);
            Assert.Contains(ef.Members, m => m.PartRole == "第1层主梁" && m.Profile.Name == "HN350x175x7x11" && m.Count == 3);
            Assert.Contains(ef.Members, m => m.PartRole == "第1层次梁" && m.Profile.Name == "HN150x75x5x7" && m.Count == 1);
            Assert.Contains(ef.Members, m => m.PartRole == "第2层次梁" && m.Profile.Name == "HN200x100x5.5x8" && m.Count == 1);
        }
    }
}
