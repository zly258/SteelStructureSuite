using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ConnectionSelectionTests
    {
        // =====================================================================
        // 1. 轴向分类与柱脚选型校验 + 柱底原点计算
        // =====================================================================

        [Theory]
        [InlineData(0, 0, 1, true, false, false)]
        [InlineData(0, 0, -1, true, false, false)]
        [InlineData(0.2, 0.0, 0.98, true, false, false)]
        [InlineData(1, 0, 0, false, true, false)]
        [InlineData(0.98, 0, 0.2, false, true, false)]
        [InlineData(1, 0, 1, false, false, true)]
        public void ClassifyAxis_MatchesThresholds(
            double ax, double ay, double az,
            bool expectedCol, bool expectedHoriz, bool expectedIncl)
        {
            ConnectionSelectionRules.ClassifyAxis(ax, ay, az, out bool isCol, out bool isHoriz, out bool isIncl);
            Assert.Equal(expectedCol, isCol);
            Assert.Equal(expectedHoriz, isHoriz);
            Assert.Equal(expectedIncl, isIncl);
        }

        [Theory]
        [InlineData(ConnectionType.ColumnBasePlate)]
        [InlineData(ConnectionType.ColumnBasePinned)]
        [InlineData(ConnectionType.ColumnBaseEncased)]
        [InlineData(ConnectionType.ColumnBaseSocket)]
        [InlineData(ConnectionType.ColumnBaseShearKey)]
        [InlineData(ConnectionType.ColumnBaseEmbedded)]
        [InlineData(ConnectionType.EmbeddedAnchorPlate)]
        public void ColumnBase_RejectsHorizontalBeamAndInclinedBrace_WithChinesePrompt(ConnectionType baseType)
        {
            MemberGeometrySummary beam = MemberGeometrySummary.Create(
                0, 0, 5000, 6000, 0, 5000, "HN400x200x8x13", "主梁", "B-1", "H-BEAM");
            MemberGeometrySummary brace = MemberGeometrySummary.Create(
                0, 0, 0, 4000, 0, 4000, "L100x8", "斜撑", "BR-1", "H-BRACE");

            SelectionValidationResult beamRes = ConnectionSelectionRules.ValidateSingleMember(baseType, beam);
            Assert.False(beamRes.IsValid);
            Assert.Contains("柱脚节点只能选择竖向立柱", beamRes.Message);

            SelectionValidationResult braceRes = ConnectionSelectionRules.ValidateSingleMember(baseType, brace);
            Assert.False(braceRes.IsValid);
            Assert.Contains("柱脚节点只能选择竖向立柱", braceRes.Message);
        }

        [Fact]
        public void ColumnBase_AcceptsVerticalColumn_AndOriginIsColumnBottomCenter()
        {
            // 故意让 StartZ > EndZ，验证始终取较低端 (Z 较小端)
            MemberGeometrySummary col = MemberGeometrySummary.Create(
                3000, 1500, 6000,
                3000, 1500, 200,
                "HW300x300x10x15", "左立柱", "C-1", "H-COL1");

            SelectionValidationResult res = ConnectionSelectionRules.ValidateSingleMember(
                ConnectionType.ColumnBasePlate, col);
            Assert.True(res.IsValid);

            ConnectionSelectionRules.ComputeColumnBaseOrigin(col, out double ox, out double oy, out double oz);
            Assert.Equal(3000.0, ox, 6);
            Assert.Equal(1500.0, oy, 6);
            Assert.Equal(200.0, oz, 6);
        }

        // =====================================================================
        // 2. 多杆件门架按拾取点准确选中对应立柱（而非门架原点）
        // =====================================================================

        [Fact]
        public void MultiPartPortalFrame_FindNearestPartIndex_PicksRightColumnInsteadOfFrameOrigin()
        {
            // 模拟一榀跨度 12000mm、高 6000mm 的门式刚架（左柱、右柱、顶部主梁）
            var portalParts = new List<MemberGeometrySummary>
            {
                MemberGeometrySummary.Create(0, 0, 0, 0, 0, 6000, "HW300x300x10x15", "左立柱", "PF-1", "H-PF"),
                MemberGeometrySummary.Create(12000, 0, 0, 12000, 0, 6000, "HW300x300x10x15", "右立柱", "PF-1", "H-PF"),
                MemberGeometrySummary.Create(0, 0, 6000, 12000, 0, 6000, "HN400x200x8x13", "顶部主梁", "PF-1", "H-PF")
            };

            // 用户点击右立柱附近 (11950, 20, 1200)
            int idxRight = ConnectionSelectionRules.FindNearestPartIndex(portalParts, 11950, 20, 1200);
            Assert.Equal(1, idxRight);
            Assert.Equal("右立柱", portalParts[idxRight].RoleName);
            Assert.True(portalParts[idxRight].IsColumn);

            ConnectionSelectionRules.ComputeColumnBaseOrigin(
                portalParts[idxRight], out double ox, out double oy, out double oz);
            Assert.Equal(12000.0, ox, 6);
            Assert.Equal(0.0, oy, 6);
            Assert.Equal(0.0, oz, 6);

            // 用户点击顶部主梁中段 (6000, 10, 5980) -> 应命中顶部主梁，且柱脚校验应拒绝
            int idxBeam = ConnectionSelectionRules.FindNearestPartIndex(portalParts, 6000, 10, 5980);
            Assert.Equal(2, idxBeam);
            Assert.True(portalParts[idxBeam].IsHorizontal);
            Assert.False(ConnectionSelectionRules.ValidateSingleMember(
                ConnectionType.ColumnBasePlate, portalParts[idxBeam]).IsValid);
        }

        // =====================================================================
        // 3. 梁柱节点校验与最近交点定位
        // =====================================================================

        [Fact]
        public void BeamColumn_ValidatesColumnAndBeam_RejectsTwoBeams_AndFindsClosestIntersection()
        {
            MemberGeometrySummary col = MemberGeometrySummary.Create(
                6000, 0, 0, 6000, 0, 7000, "HW300x300x10x15", "立柱", "C-2", "H-C2");
            MemberGeometrySummary beam = MemberGeometrySummary.Create(
                6150, 0, 4500, 12000, 0, 4500, "HN400x200x8x13", "主梁", "B-2", "H-B2");
            MemberGeometrySummary beam2 = MemberGeometrySummary.Create(
                0, 0, 4500, 6000, 0, 4500, "HN400x200x8x13", "另一根梁", "B-3", "H-B3");

            SelectionValidationResult ok = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamColumnEndPlateMoment, col, beam);
            Assert.True(ok.IsValid);

            // 两根水平梁被拒绝
            SelectionValidationResult twoBeams = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamColumnEndPlateMoment, beam, beam2);
            Assert.False(twoBeams.IsValid);
            Assert.Contains("竖向立柱", twoBeams.Message);

            // 主柱次柱（非水平梁）也被拒绝
            MemberGeometrySummary col2 = MemberGeometrySummary.Create(
                6000, 0, 7000, 6000, 0, 12000, "HW300x300x10x15", "上段柱", "C-3", "H-C3");
            SelectionValidationResult twoCols = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamColumnWeldedBoltedMoment, col, col2);
            Assert.False(twoCols.IsValid);
            Assert.Contains("水平梁", twoCols.Message);

            // 两轴线最近点应落在主柱轴线 (6000, 0, 4500)
            ConnectionSelectionRules.ComputeSegmentClosestPoint(col, beam, out double ox, out double oy, out double oz);
            Assert.Equal(6000.0, ox, 6);
            Assert.Equal(0.0, oy, 6);
            Assert.Equal(4500.0, oz, 6);
        }

        // =====================================================================
        // 4. 支撑、柱拼接、梁梁与管节点/球节点/法兰校验
        // =====================================================================

        [Fact]
        public void BraceConnection_RequiresInclinedSecondaryMember()
        {
            MemberGeometrySummary col = MemberGeometrySummary.Create(
                0, 0, 0, 0, 0, 6000, "HW300x300x10x15", "立柱", "C-1", "H-C1");
            MemberGeometrySummary brace = MemberGeometrySummary.Create(
                0, 0, 0, 4000, 0, 4000, "L100x8", "斜撑", "BR-1", "H-BR1");
            MemberGeometrySummary horizBeam = MemberGeometrySummary.Create(
                0, 0, 3000, 6000, 0, 3000, "HN350x175x7x11", "横梁", "B-1", "H-B1");

            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BraceGussetPlate, col, brace).IsValid);

            SelectionValidationResult bad = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BracePinConnection, col, horizBeam);
            Assert.False(bad.IsValid);
            Assert.Contains("斜杆", bad.Message);
        }

        [Fact]
        public void ColumnSplice_RequiresTwoVerticalColumnsWithin5Degrees_AndProjectsPickOntoAxis()
        {
            MemberGeometrySummary lowerCol = MemberGeometrySummary.Create(
                1000, 2000, 0, 1000, 2000, 6000, "HW350x350x12x19", "下柱", "C-1", "H-CL");
            MemberGeometrySummary upperCol = MemberGeometrySummary.Create(
                1000, 2000, 6000, 1000, 2000, 12000, "HW300x300x10x15", "上柱", "C-2", "H-CU");
            // 倾斜约 15°（sin15°≈0.2588, cos15°≈0.9659 -> 仍满足 |az|>=0.85 但与竖直夹角 > 5°）
            MemberGeometrySummary tiltedCol = MemberGeometrySummary.Create(
                1000, 2000, 6000, 2553, 2000, 11796, "HW300x300x10x15", "斜柱", "C-3", "H-CT");

            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.ColumnSpliceBolted, lowerCol, upperCol).IsValid);

            SelectionValidationResult tiltedRes = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.ColumnSpliceBolted, lowerCol, tiltedCol);
            Assert.False(tiltedRes.IsValid);
            Assert.Contains("5°", tiltedRes.Message);

            ConnectionSelectionRules.ProjectPointOntoAxis(
                lowerCol, 1250, 1800, 4800, out double px, out double py, out double pz);
            Assert.Equal(1000.0, px, 6);
            Assert.Equal(2000.0, py, 6);
            Assert.Equal(4800.0, pz, 6);
        }

        [Fact]
        public void BeamToBeam_ShearPlateRejectsCollinear_WhileSpliceAllowsCollinear()
        {
            MemberGeometrySummary beamA = MemberGeometrySummary.Create(
                0, 0, 5000, 6000, 0, 5000, "HN400x200x8x13", "主梁A", "B-A", "H-BA");
            MemberGeometrySummary beamCollinear = MemberGeometrySummary.Create(
                6000, 0, 5000, 12000, 0, 5000, "HN400x200x8x13", "主梁B", "B-B", "H-BB");
            MemberGeometrySummary beamCross = MemberGeometrySummary.Create(
                3000, 0, 5000, 3000, 6000, 5000, "HN300x150x6.5x9", "次梁C", "B-C", "H-BC");

            // 梁梁铰接不得共线
            SelectionValidationResult shearCollinear = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamToBeamShearPlate, beamA, beamCollinear);
            Assert.False(shearCollinear.IsValid);
            Assert.Contains("共线", shearCollinear.Message);

            // 梁梁铰接正交通过
            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamToBeamShearPlate, beamA, beamCross).IsValid);

            // 梁拼接允许共线
            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamSpliceBolted, beamA, beamCollinear).IsValid);
            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.BeamSpliceEndPlate, beamA, beamCollinear).IsValid);
        }

        [Fact]
        public void TubularAndSphereJoints_ValidateSectionCompatibility()
        {
            MemberGeometrySummary chsChord = MemberGeometrySummary.Create(
                0, 0, 5000, 8000, 0, 5000, "CHS219x8", "主管", "T-1", "H-T1");
            MemberGeometrySummary shsBrace = MemberGeometrySummary.Create(
                4000, 0, 5000, 6000, 0, 7000, "SHS120x120x6", "支管", "T-2", "H-T2");
            MemberGeometrySummary hBeam = MemberGeometrySummary.Create(
                0, 0, 5000, 6000, 0, 5000, "HN400x200x8x13", "H型钢梁", "B-1", "H-HB");

            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.TubularKTJointWelded, chsChord, shsBrace).IsValid);
            Assert.True(ConnectionSelectionRules.ValidateSingleMember(
                ConnectionType.PipeFlangeBolted, chsChord).IsValid);
            Assert.True(ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.SpaceGridSphereNode, chsChord, shsBrace).IsValid);

            SelectionValidationResult rejectH = ConnectionSelectionRules.ValidatePairMembers(
                ConnectionType.TubularYXJointWelded, hBeam, shsBrace);
            Assert.False(rejectH.IsValid);
            Assert.Contains("管材", rejectH.Message);

            SelectionValidationResult rejectSphere = ConnectionSelectionRules.ValidateSingleMember(
                ConnectionType.SpaceGridSphereNode, hBeam);
            Assert.False(rejectSphere.IsValid);
            Assert.Contains("网架球节点", rejectSphere.Message);
        }

        // =====================================================================
        // 5. 重复节点 ±5mm 检重与批量模式跳过统计
        // =====================================================================

        [Fact]
        public void DuplicateDetection_Within5MmTolerance_AndBatchSkipAccounting()
        {
            var existing = new List<ExistingConnectionSignature>
            {
                new ExistingConnectionSignature
                {
                    ConnectionType = ConnectionType.ColumnBasePlate,
                    MainHandle = "H-COL1",
                    SecondaryHandle = string.Empty,
                    OriginX = 0.0,
                    OriginY = 0.0,
                    OriginZ = 0.0,
                    GroupName = "SS_CONN_JD01"
                }
            };

            // 距 (0,0,0) 为 sqrt(3^2 + 4^2) = 5.0mm -> 判定为重复
            Assert.True(ConnectionSelectionRules.IsDuplicateConnectionLocation(
                ConnectionType.ColumnBasePlate, "H-COL1", "", 3.0, 4.0, 0.0, existing, 5.0));

            // 距 (0,0,0) 为 6.0mm -> 超出 5mm 容差，不重复
            Assert.False(ConnectionSelectionRules.IsDuplicateConnectionLocation(
                ConnectionType.ColumnBasePlate, "H-COL1", "", 6.0, 0.0, 0.0, existing, 5.0));

            // 不同节点类型在同位置 -> 不重复
            Assert.False(ConnectionSelectionRules.IsDuplicateConnectionLocation(
                ConnectionType.ColumnBaseEmbedded, "H-COL1", "", 0.0, 0.0, 0.0, existing, 5.0));

            // 模拟批量柱脚生成：2 根有效立柱（其中 1 根已重复）+ 1 根无效水平梁
            var batchMembers = new List<MemberGeometrySummary>
            {
                MemberGeometrySummary.Create(0, 0, 0, 0, 0, 6000, "HW300x300x10x15", "左柱", "C-1", "H-COL1"),
                MemberGeometrySummary.Create(6000, 0, 0, 6000, 0, 6000, "HW300x300x10x15", "右柱", "C-2", "H-COL2"),
                MemberGeometrySummary.Create(0, 0, 6000, 6000, 0, 6000, "HN400x200x8x13", "顶梁", "B-1", "H-BEAM1")
            };

            int created = 0;
            int skippedInvalid = 0;
            int skippedDuplicate = 0;
            foreach (MemberGeometrySummary m in batchMembers)
            {
                if (!ConnectionSelectionRules.ValidateSingleMember(ConnectionType.ColumnBasePlate, m).IsValid)
                {
                    skippedInvalid++;
                    continue;
                }
                ConnectionSelectionRules.ComputeColumnBaseOrigin(m, out double ox, out double oy, out double oz);
                if (ConnectionSelectionRules.IsDuplicateConnectionLocation(
                    ConnectionType.ColumnBasePlate, m.Handle, string.Empty, ox, oy, oz, existing, 5.0))
                {
                    skippedDuplicate++;
                    continue;
                }
                created++;
                existing.Add(new ExistingConnectionSignature
                {
                    ConnectionType = ConnectionType.ColumnBasePlate,
                    MainHandle = m.Handle,
                    SecondaryHandle = string.Empty,
                    OriginX = ox,
                    OriginY = oy,
                    OriginZ = oz
                });
            }

            Assert.Equal(1, created);
            Assert.Equal(1, skippedInvalid);
            Assert.Equal(1, skippedDuplicate);
        }
    }
}
