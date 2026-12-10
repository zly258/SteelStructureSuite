using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class AxisGridLinkageTests
    {
        [Fact]
        public void SlotKeys_AreDeterministicAndIndependentOfWorldCoordinates()
        {
            Assert.Equal("COL|X=2|Y=1|L=0", AxisGridSlotKey.Column(2, 1, 0));
            Assert.Equal("BEAMX|Y=1|S=0-1|L=2", AxisGridSlotKey.BeamX(1, 0, 1, 2));
            Assert.Equal("BEAMX|Y=1|S=0-1|L=2", AxisGridSlotKey.BeamX(1, 1, 0, 2));
            Assert.Equal("BEAMY|X=3|S=2-3|L=1", AxisGridSlotKey.BeamY(3, 2, 3, 1));
            Assert.Equal("SBEAM|DIR=X|X=1|Y=2|SUB=2|L=1", AxisGridSlotKey.SecondaryBeam("x", 1, 2, 2, 1));
            Assert.Equal("PLAT|X=0-3|Y=0-2|L=2", AxisGridSlotKey.Platform(3, 0, 2, 0, 2));
            Assert.Equal("BRACE|DIR=Y|AX=0|S=1-2|L=0", AxisGridSlotKey.Brace("y", 0, 2, 1, 0));

            // 同组立柱句柄无论顺序或大小写，必须生成完全相同的确定性哈希槽位键
            string h1 = AxisGridSlotKey.PlatformFromColumns(new[] { "1a2b", "3C4D", "00FF" });
            string h2 = AxisGridSlotKey.PlatformFromColumns(new[] { "00ff", "1A2B", "3c4d" });
            Assert.Equal(h1, h2);
            Assert.StartsWith("PLAT|COLS=", h1, StringComparison.Ordinal);

            // 轴网整体平移 50 米后，所有规划柱的 SlotKey 集合完全不变
            var gridA = Create3DGrid(0, 0, 0);
            var gridB = Create3DGrid(50000, -30000, 12000);
            var opt = new AxisGridColumnOptions { SegmentedByStory = true };

            var keysA = AxisGridModelingPlanner.PlanColumns(gridA, opt).Select(c => c.SlotKey).ToList();
            var keysB = AxisGridModelingPlanner.PlanColumns(gridB, opt).Select(c => c.SlotKey).ToList();
            Assert.Equal(keysA, keysB);
        }

        [Fact]
        public void PlanColumns_2D_AssignsCornerEdgeInteriorSectionsAndRoleTags()
        {
            var grid = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                XStartNumber = 1,
                XNumberStep = 1,
                XSpacings = new List<double> { 6000, 6000 }, // 3 X axes: 1, 2, 3
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YSpacings = new List<double> { 5000, 5000 }  // 3 Y axes: A, B, C
            };

            var opts = new AxisGridColumnOptions
            {
                DefaultHeightMm = 4500,
                SectionName = "HW300x300x10x15",
                CornerSectionName = "HW200x200x8x12",
                EdgeSectionName = "HW250x250x9x14",
                TagPrefix = "GZ"
            };

            List<PlannedGridColumn> cols = AxisGridModelingPlanner.PlanColumns(grid, opts);

            Assert.Equal(9, cols.Count);
            Assert.Equal(4, cols.Count(c => c.IsCorner));
            Assert.Equal(4, cols.Count(c => c.IsEdge));
            Assert.Equal(1, cols.Count(c => !c.IsCorner && !c.IsEdge));

            PlannedGridColumn corner = cols.Single(c => c.XIndex == 0 && c.YIndex == 0);
            Assert.Equal("HW200x200x8x12", corner.SectionName);
            Assert.Equal("GZ-1A-L1", corner.RoleTag);
            Assert.Equal(4500.0, corner.Height, 3);

            PlannedGridColumn edge = cols.Single(c => c.XIndex == 1 && c.YIndex == 0);
            Assert.Equal("HW250x250x9x14", edge.SectionName);
            Assert.Equal("GZ-2A-L1", edge.RoleTag);

            PlannedGridColumn interior = cols.Single(c => c.XIndex == 1 && c.YIndex == 1);
            Assert.Equal("HW300x300x10x15", interior.SectionName);
            Assert.Equal("GZ-2B-L1", interior.RoleTag);
        }

        [Fact]
        public void PlanColumns_3D_WholeVsSegmentedAndLocalRegionFilter()
        {
            var grid = Create3DGrid(1000, 2000, 500);
            // 3 X axes (2 bays), 2 Y axes (1 bay), 3 levels (0, 4000, 7500) => 2 stories

            var wholeCols = AxisGridModelingPlanner.PlanColumns(grid, new AxisGridColumnOptions
            {
                SegmentedByStory = false
            });
            Assert.Equal(6, wholeCols.Count);
            Assert.All(wholeCols, c =>
            {
                Assert.Equal(0, c.LevelIndex);
                Assert.Equal(7500.0, c.Height, 3);
                Assert.Equal(500.0, c.BasePoint.Z, 3);
            });

            var segCols = AxisGridModelingPlanner.PlanColumns(grid, new AxisGridColumnOptions
            {
                SegmentedByStory = true,
                XIndices = new List<int> { 0, 1 } // 局部过滤仅前两道 X 轴
            });
            // 2 X axes * 2 Y axes * 2 stories = 8 columns
            Assert.Equal(8, segCols.Count);
            Assert.Equal(4, segCols.Count(c => c.LevelIndex == 0 && Math.Abs(c.Height - 4000.0) < 1e-3));
            Assert.Equal(4, segCols.Count(c => c.LevelIndex == 1 && Math.Abs(c.Height - 3500.0) < 1e-3));
            Assert.All(segCols, c => Assert.True(c.XIndex == 0 || c.XIndex == 1));
        }

        [Fact]
        public void PlanBeams_RespectsSlopeAndSecondaryBeamSubdivision()
        {
            var grid = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                OriginX = 0,
                OriginY = 0,
                OriginZ = 0,
                XSpacings = new List<double> { 6000, 6000 }, // 2 X-bays
                YSpacings = new List<double> { 6000 },       // 1 Y-bay
                SlopePercent = 5.0,                          // 5% 坡度沿 X
                SlopeDirection = AxisGridSlopeDirection.AlongX
            };

            var opts = new AxisGridBeamOptions
            {
                Direction = AxisGridBeamDirection.Both,
                ElevationOffsetMm = 4000.0,
                PrimarySectionName = "HN400x200x8x13",
                SecondarySectionName = "HN250x125x6x9",
                IncludeSecondaryBeams = true,
                SecondarySubdivisions = 3, // 每开间 3 等分 -> 2 根次梁
                SecondaryBeamDirection = AxisGridBeamDirection.XOnly
            };

            List<PlannedGridBeam> beams = AxisGridModelingPlanner.PlanBeams(grid, opts);

            // 主梁 X 向: 2 Y轴 * 2 跨 = 4 根；主梁 Y 向: 3 X轴 * 1 跨 = 3 根
            // 次梁沿 X 向: 2 跨 * 1 Y跨 * (3-1) = 4 根
            Assert.Equal(7, beams.Count(b => !b.IsSecondary));
            Assert.Equal(4, beams.Count(b => b.IsSecondary));

            // 验证沿 X 起坡 5%：x=0 -> z=4000，x=6000 -> z=4300，x=12000 -> z=4600
            PlannedGridBeam firstXBeam = beams.Single(b => b.SlotKey == AxisGridSlotKey.BeamX(0, 0, 1, 0));
            Assert.Equal(4000.0, firstXBeam.StartPoint.Z, 3);
            Assert.Equal(4300.0, firstXBeam.EndPoint.Z, 3);

            // 垂直坡度方向的 Y 向主梁在 x=6000 处保持水平 z=4300
            PlannedGridBeam midYBeam = beams.Single(b => b.SlotKey == AxisGridSlotKey.BeamY(1, 0, 1, 0));
            Assert.Equal(4300.0, midYBeam.StartPoint.Z, 3);
            Assert.Equal(4300.0, midYBeam.EndPoint.Z, 3);

            // 验证 3 等分次梁位置 y = 2000 与 y = 4000
            PlannedGridBeam sub1 = beams.Single(b => b.SlotKey == AxisGridSlotKey.SecondaryBeam("X", 0, 0, 1, 0));
            PlannedGridBeam sub2 = beams.Single(b => b.SlotKey == AxisGridSlotKey.SecondaryBeam("X", 0, 0, 2, 0));
            Assert.Equal(2000.0, sub1.StartPoint.Y, 3);
            Assert.Equal(4000.0, sub2.StartPoint.Y, 3);
            Assert.Equal(4000.0, sub1.StartPoint.Z, 3);
            Assert.Equal(4300.0, sub1.EndPoint.Z, 3);
        }

        [Fact]
        public void PlanPlatform_ComputesOverhangDimensionsAndPerimeterHandrails()
        {
            var grid = Create3DGrid(1000, 2000, 0);
            // X: 1000..13000 (span 12000), Y: 2000..7000 (length 5000), top level = 7500

            var opts = new AxisGridPlatformOptions
            {
                OverhangMarginMm = 200.0,
                ThicknessMm = 10.0,
                SurfaceType = AxisGridPlatformSurface.Checkered,
                IncludeHandrails = true,
                HandrailHeightMm = 1150.0
            };

            PlannedGridPlatform plat = AxisGridModelingPlanner.PlanPlatform(grid, opts);

            Assert.Equal("PLAT|X=0-2|Y=0-1|L=2", plat.SlotKey);
            Assert.Equal(12400.0, plat.Span, 3);
            Assert.Equal(5400.0, plat.Length, 3);
            Assert.Equal(7000.0, plat.Origin.X, 3);
            Assert.Equal(4500.0, plat.Origin.Y, 3);
            Assert.Equal(7500.0, plat.Origin.Z, 3);
            Assert.Equal(10.0, plat.Thickness, 3);
            Assert.Equal(AxisGridPlatformSurface.Checkered, plat.SurfaceType);

            Assert.Equal(4, plat.OptionalHandrailSegments.Count);
            Assert.All(plat.OptionalHandrailSegments, seg =>
            {
                Assert.Equal(7510.0, seg.StartPoint.Z, 3); // 位于钢板顶面
                Assert.Equal(1150.0, seg.Height, 3);
            });
        }

        [Fact]
        public void PlanBraces_ReferencesMatchingColumnSlotKeys()
        {
            var grid = Create3DGrid(0, 0, 0); // 3 X axes (2 bays), 2 Y axes (1 bay)
            var opts = new AxisGridBraceOptions
            {
                Direction = AxisGridBraceDirection.AlongX,
                Pattern = 4,
                SegmentedByStory = false
            };

            List<PlannedGridBrace> braces = AxisGridModelingPlanner.PlanBraces(grid, opts);

            // 默认两侧 Y 轴 (0, 1) × 首尾 X 跨 (0, 1) = 4 组斜撑
            Assert.Equal(4, braces.Count);
            PlannedGridBrace first = braces.Single(b => b.SlotKey == AxisGridSlotKey.Brace("X", 0, 0, 1, 0));
            Assert.Equal(AxisGridSlotKey.Column(0, 0, 0), first.ColASlotKey);
            Assert.Equal(AxisGridSlotKey.Column(1, 0, 0), first.ColBSlotKey);
        }

        [Fact]
        public void ReconcilePlanDiff_NoDuplicatesOnRerun_PreservesHandlesAndProtectsDetachedOnShrink()
        {
            // 初始 3x2 轴网共 6 根托管立柱，其中 (2,1) 已被用户标记为 Detached
            var existing = new List<AxisGridExistingSlot>
            {
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(0, 0, 0), HandleHex = "A01", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Managed },
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(1, 0, 0), HandleHex = "A02", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Managed },
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(2, 0, 0), HandleHex = "A03", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Managed },
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(0, 1, 0), HandleHex = "A04", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Managed },
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(1, 1, 0), HandleHex = "A05", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Detached },
                new AxisGridExistingSlot { SlotKey = AxisGridSlotKey.Column(2, 1, 0), HandleHex = "A06", Kind = AxisGridMemberKind.Column, Ownership = AxisGridMemberOwnership.Detached }
            };

            // 1) 同规模轴网（即便原点大位移 100m）再次运行：无重复新建，全部 Managed 原位保留句柄，Detached 全部跳过
            var shiftedSameGrid = Create3DGrid(100000, 100000, 0);
            var desiredSame = AxisGridModelingPlanner.PlanColumns(shiftedSameGrid, new AxisGridColumnOptions());
            var rerunDiff = AxisGridReconcilePlanner.PlanDiff(existing, desiredSame, c => c.SlotKey);

            Assert.Empty(rerunDiff.ToCreate);
            Assert.Empty(rerunDiff.ToEraseManaged);
            Assert.Equal(4, rerunDiff.ToUpdateInPlace.Count);
            Assert.Equal(2, rerunDiff.SkippedDetached.Count);
            Assert.Equal("A01", rerunDiff.ToUpdateInPlace.Single(m => m.Desired.SlotKey == "COL|X=0|Y=0|L=0").Existing.HandleHex);

            // 2) 轴网收缩为 2x2（X 轴去掉索引 2）：仅擦除 Managed 的 (2,0) [A03]，绝不擦除 Detached 的 (2,1) [A06] 和 (1,1) [A05]
            var shrunkGrid = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                XSpacings = new List<double> { 6000 }, // 仅 X=0,1
                YSpacings = new List<double> { 5000 }  // 仅 Y=0,1
            };
            var desiredShrunk = AxisGridModelingPlanner.PlanColumns(shrunkGrid, new AxisGridColumnOptions());
            var shrinkDiff = AxisGridReconcilePlanner.PlanDiff(existing, desiredShrunk, c => c.SlotKey);

            Assert.Empty(shrinkDiff.ToCreate);
            Assert.Equal(3, shrinkDiff.ToUpdateInPlace.Count); // (0,0), (1,0), (0,1)
            Assert.Single(shrinkDiff.ToEraseManaged);
            Assert.Equal("A03", shrinkDiff.ToEraseManaged[0].HandleHex); // 仅 Managed 的 (2,0) 被清理
            Assert.Equal(2, shrinkDiff.SkippedDetached.Count);           // (1,1) 与 (2,1) 均受保护
            Assert.Contains(shrinkDiff.SkippedDetached, s => s.HandleHex == "A05");
            Assert.Contains(shrinkDiff.SkippedDetached, s => s.HandleHex == "A06");
        }

        private static AxisGridParams Create3DGrid(double ox, double oy, double oz)
        {
            return new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = ox,
                OriginY = oy,
                OriginZ = oz,
                XSpacings = new List<double> { 6000, 6000 },
                YSpacings = new List<double> { 5000 },
                Levels = new List<double> { 0, 4000, 7500 }
            };
        }
    }
}
