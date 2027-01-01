// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// P2 四类高频设备钢结构原生原语（TankShell / TankSpiralStair / TankRoofPlatform / SaddleSupport）
    /// C# 解析、严格字段校验、DryRun 门禁、解析体积/包围盒/参数变化响应、异常参数拦截与三维线框预览测试。
    /// </summary>
    public class DslEquipmentPrimitivesTests
    {
        private static string WrapDsl(string structureJson)
        {
            return "{" +
                   "\"dslVersion\":\"1.0.0\"," +
                   "\"metadata\":{\"units\":{\"length\":\"mm\",\"angle\":\"deg\",\"force\":\"kN\",\"moment\":\"kN*m\"}}," +
                   "\"validationPolicy\":{" +
                   "\"mode\":\"strict\"," +
                   "\"enforceConstructionBounds\":true," +
                   "\"enforceEngineeringReview\":true," +
                   "\"allowSectionFallback\":false" +
                   "}," +
                   "\"structures\":[" + structureJson + "]" +
                   "}";
        }

        [Fact]
        public void TankShell_DefaultAndThicknessDelta_ComputesExactAnalyticVolumeAndBounds()
        {
            string json1 = WrapDsl(
                "{\"id\":\"TS1\",\"structureType\":\"TankShell\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"tankShell\":{\"diameterMm\":10000,\"diameterReference\":\"inner\",\"totalHeightMm\":8000," +
                "\"courseThicknessesMm\":[14,12,10,8],\"courseHeightsMm\":[2000,2000,2000,2000],\"role\":\"tank_shell\"}}");

            var strictDiag_json1 = new List<DslDiagnostic>();
            DslStrictFieldValidator.Validate(json1, strictDiag_json1);
            Assert.DoesNotContain(strictDiag_json1, d => d.Severity == CheckSeverity.Fail);
            var gate1 = DslGeometryGate.DryRun(json1, out var plan1);
            Assert.True(gate1.CanExecuteGeometry, string.Join("; ", gate1.Diagnostics.Select(d => d.Message)));
            var op1 = Assert.IsType<CreateTankShellOp>(Assert.Single(plan1.Operations));

            double expectedVol1 = 0.0;
            foreach (double t in new[] { 14.0, 12.0, 10.0, 8.0 })
            {
                double rIn = 5000.0;
                double rOut = rIn + t;
                expectedVol1 += Math.PI * (rOut * rOut - rIn * rIn) * 2000.0;
            }
            Assert.InRange(Math.Abs(op1.VolumeMm3 - expectedVol1), 0.0, 1.0);
            Assert.Equal(4, op1.Courses.Count);
            Assert.Equal(0.0, op1.Bounds[0][2], 3);
            Assert.Equal(8000.0, op1.Bounds[1][2], 3);

            // 参数变化：底层壁厚加厚到 18mm，总体积精确增加
            string json2 = json1.Replace("[14,12,10,8]", "[18,12,10,8]");
            var gate2 = DslGeometryGate.DryRun(json2, out var plan2);
            Assert.True(gate2.CanExecuteGeometry, string.Join("; ", gate2.Diagnostics.Select(d => d.Message)));
            var op2 = Assert.IsType<CreateTankShellOp>(Assert.Single(plan2.Operations));
            double expectedDelta = Math.PI * (Math.Pow(5018.0, 2) - Math.Pow(5014.0, 2)) * 2000.0;
            Assert.InRange(Math.Abs((op2.VolumeMm3 - op1.VolumeMm3) - expectedDelta), 0.0, 1.0);

            var wf = DslSchematicWireframe.Build(plan1);
            Assert.NotEmpty(wf.Segments);
        }

        [Fact]
        public void TankShell_RejectsNonMonotonicThicknessAndSingleCourse()
        {
            string badMono = WrapDsl(
                "{\"id\":\"TS_BAD1\",\"structureType\":\"TankShell\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"tankShell\":{\"diameterMm\":10000,\"diameterReference\":\"inner\",\"totalHeightMm\":4000," +
                "\"courseThicknessesMm\":[10,12],\"role\":\"tank_shell\"}}");
            Assert.False(DslGeometryGate.DryRun(badMono, out _).CanExecuteGeometry);

            string badCount = WrapDsl(
                "{\"id\":\"TS_BAD2\",\"structureType\":\"TankShell\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"tankShell\":{\"diameterMm\":10000,\"diameterReference\":\"inner\",\"totalHeightMm\":2000," +
                "\"courseThicknessesMm\":[12],\"role\":\"tank_shell\"}}");
            Assert.False(DslGeometryGate.DryRun(badCount, out _).CanExecuteGeometry);
        }

        [Fact]
        public void TankSpiralStair_Default45DegAndSlopeDelta_ComputesSweepAndRejectsInvalid()
        {
            string json45 = WrapDsl(
                "{\"id\":\"ST1\",\"structureType\":\"TankSpiralStair\",\"material\":\"Q235B\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"tankSpiralStair\":{\"tankDiameterMm\":10000,\"totalHeightMm\":6000,\"startAngleDeg\":0," +
                "\"slopeDeg\":45,\"stairWidthMm\":800,\"innerClearanceMm\":100,\"stepRiseMm\":200," +
                "\"handrailHeightMm\":1050,\"clockwise\":false,\"role\":\"spiral_stair\"}}");

            var strictDiag_json45 = new List<DslDiagnostic>();
            DslStrictFieldValidator.Validate(json45, strictDiag_json45);
            Assert.DoesNotContain(strictDiag_json45, d => d.Severity == CheckSeverity.Fail);
            var gate45 = DslGeometryGate.DryRun(json45, out var plan45);
            Assert.True(gate45.CanExecuteGeometry, string.Join("; ", gate45.Diagnostics.Select(d => d.Message)));
            var op45 = Assert.IsType<CreateTankSpiralStairOp>(Assert.Single(plan45.Operations));

            double expectedMidR = 5000.0 + 100.0 + 400.0;
            double expectedSweepRad = 6000.0 / expectedMidR;
            Assert.InRange(Math.Abs(op45.SweepAngleRad - expectedSweepRad), 0.0, 1e-6);
            Assert.Equal(30, op45.StepCount);
            Assert.True(op45.VolumeMm3 > 0.0);

            // 坡度减小到 35 deg，展开弧长和体积均增大
            string json35 = json45.Replace("\"slopeDeg\":45", "\"slopeDeg\":35");
            var gate35 = DslGeometryGate.DryRun(json35, out var plan35);
            Assert.True(gate35.CanExecuteGeometry, string.Join("; ", gate35.Diagnostics.Select(d => d.Message)));
            var op35 = Assert.IsType<CreateTankSpiralStairOp>(Assert.Single(plan35.Operations));
            Assert.True(op35.SweepAngleRad > op45.SweepAngleRad);
            Assert.True(op35.VolumeMm3 > op45.VolumeMm3);

            // 异常坡度被拦截
            string badSlope = json45.Replace("\"slopeDeg\":45", "\"slopeDeg\":75");
            Assert.False(DslGeometryGate.DryRun(badSlope, out _).CanExecuteGeometry);

            var wf = DslSchematicWireframe.Build(plan45);
            Assert.NotEmpty(wf.Segments);
        }

        [Fact]
        public void TankRoofPlatform_SectorAndSweepDelta_ComputesBoundsAndRejectsInvalidRadii()
        {
            string json75 = WrapDsl(
                "{\"id\":\"RP1\",\"structureType\":\"TankRoofPlatform\",\"material\":\"Q235B\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,8000],\"rotationDeg\":0}," +
                "\"tankRoofPlatform\":{\"tankDiameterMm\":10000,\"elevationMm\":500,\"innerRadiusMm\":3200," +
                "\"outerRadiusMm\":4800,\"startAngleDeg\":15,\"sweepAngleDeg\":75,\"deckThicknessMm\":8," +
                "\"supportHeightMm\":300,\"handrailHeightMm\":1050,\"role\":\"roof_platform\"}}");

            var strictDiag_json75 = new List<DslDiagnostic>();
            DslStrictFieldValidator.Validate(json75, strictDiag_json75);
            Assert.DoesNotContain(strictDiag_json75, d => d.Severity == CheckSeverity.Fail);
            var gate75 = DslGeometryGate.DryRun(json75, out var plan75);
            Assert.True(gate75.CanExecuteGeometry, string.Join("; ", gate75.Diagnostics.Select(d => d.Message)));
            var op75 = Assert.IsType<CreateTankRoofPlatformOp>(Assert.Single(plan75.Operations));
            Assert.False(op75.IsFullRing);
            Assert.Equal(8000.0 + 500.0 + 1050.0, op75.Bounds[1][2], 3);
            Assert.True(op75.VolumeMm3 > 0.0);

            string json120 = json75.Replace("\"sweepAngleDeg\":75", "\"sweepAngleDeg\":120");
            var gate120 = DslGeometryGate.DryRun(json120, out var plan120);
            Assert.True(gate120.CanExecuteGeometry, string.Join("; ", gate120.Diagnostics.Select(d => d.Message)));
            var op120 = Assert.IsType<CreateTankRoofPlatformOp>(Assert.Single(plan120.Operations));
            Assert.True(op120.VolumeMm3 > op75.VolumeMm3);

            string badRadii = json75.Replace("\"innerRadiusMm\":3200", "\"innerRadiusMm\":4900");
            Assert.False(DslGeometryGate.DryRun(badRadii, out _).CanExecuteGeometry);

            var wf = DslSchematicWireframe.Build(plan75);
            Assert.NotEmpty(wf.Segments);
        }

        [Fact]
        public void SaddleSupport_ThroughBoltHoleVolumeDeductionAndInvalidParams()
        {
            string jsonD30 = WrapDsl(
                "{\"id\":\"SD1\",\"structureType\":\"SaddleSupport\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"saddleSupport\":{\"vesselOuterDiameterMm\":2400,\"wrapAngleDeg\":120,\"centerHeightMm\":1600," +
                "\"saddleWidthMm\":300,\"webThicknessMm\":16,\"wearPlateThicknessMm\":14," +
                "\"basePlateLengthMm\":1800,\"basePlateWidthMm\":360,\"basePlateThicknessMm\":24," +
                "\"ribCount\":5,\"ribThicknessMm\":14,\"anchorBoltCount\":4,\"anchorBoltDiameterMm\":30," +
                "\"anchorBoltSpacingYmm\":1500,\"role\":\"saddle_support\"}}");

            var strictDiag_jsonD30 = new List<DslDiagnostic>();
            DslStrictFieldValidator.Validate(jsonD30, strictDiag_jsonD30);
            Assert.DoesNotContain(strictDiag_jsonD30, d => d.Severity == CheckSeverity.Fail);
            var gate30 = DslGeometryGate.DryRun(jsonD30, out var plan30);
            Assert.True(gate30.CanExecuteGeometry, string.Join("; ", gate30.Diagnostics.Select(d => d.Message)));
            var op30 = Assert.IsType<CreateSaddleSupportOp>(Assert.Single(plan30.Operations));
            Assert.Equal(4, op30.AnchorHoles.Count);

            // 螺栓孔径从 30mm 增至 40mm，4 个贯穿孔精确扣除对应圆柱体积
            string jsonD40 = jsonD30.Replace("\"anchorBoltDiameterMm\":30", "\"anchorBoltDiameterMm\":40");
            var gate40 = DslGeometryGate.DryRun(jsonD40, out var plan40);
            Assert.True(gate40.CanExecuteGeometry, string.Join("; ", gate40.Diagnostics.Select(d => d.Message)));
            var op40 = Assert.IsType<CreateSaddleSupportOp>(Assert.Single(plan40.Operations));
            double expectedHoleDelta = 4.0 * Math.PI * (20.0 * 20.0 - 15.0 * 15.0) * 24.0;
            Assert.InRange(Math.Abs((op30.VolumeMm3 - op40.VolumeMm3) - expectedHoleDelta), 0.0, 1e-3);

            // 异常包角与奇数螺栓孔被严格拦截
            string badWrap = jsonD30.Replace("\"wrapAngleDeg\":120", "\"wrapAngleDeg\":60");
            Assert.False(DslGeometryGate.DryRun(badWrap, out _).CanExecuteGeometry);

            string oddBolts = jsonD30.Replace("\"anchorBoltCount\":4", "\"anchorBoltCount\":3");
            Assert.False(DslGeometryGate.DryRun(oddBolts, out _).CanExecuteGeometry);

            // 未知字段严格拦截
            string unknownKey = jsonD30.Replace("\"role\":\"saddle_support\"", "\"role\":\"saddle_support\",\"bogusField\":1");
            Assert.False(DslGeometryGate.DryRun(unknownKey, out _).CanExecuteGeometry);

            var wf = DslSchematicWireframe.Build(plan30);
            Assert.NotEmpty(wf.Segments);
        }

        [Fact]
        public void SaddleSupport_StandardModel_Jbt4712DefaultsOverridesAndInvalidRejection()
        {
            string jsonA1200 = WrapDsl(
                "{\"id\":\"SD_A1200\",\"structureType\":\"SaddleSupport\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"saddleSupport\":{\"standardModel\":\"JB/T 4712.1-A1200\",\"role\":\"saddle_support\"}}");
            var diagA = new List<DslDiagnostic>();
            DslStrictFieldValidator.Validate(jsonA1200, diagA);
            Assert.DoesNotContain(diagA, d => d.Severity == CheckSeverity.Fail);
            var gateA = DslGeometryGate.DryRun(jsonA1200, out var planA);
            Assert.True(gateA.CanExecuteGeometry, string.Join("; ", gateA.Diagnostics.Select(d => d.Message)));
            var opA = Assert.IsType<CreateSaddleSupportOp>(Assert.Single(planA.Operations));
            Assert.Equal(600.0, opA.VesselRadiusMm, 3);
            Assert.Equal(180.0, opA.SaddleWidthMm, 3);
            Assert.Equal(16.0, opA.BasePlateThicknessMm, 3);

            string jsonB1200 = WrapDsl(
                "{\"id\":\"SD_B1200\",\"structureType\":\"SaddleSupport\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"saddleSupport\":{\"standardModel\":\"B1200\",\"role\":\"saddle_support\"}}");
            var gateB = DslGeometryGate.DryRun(jsonB1200, out var planB);
            Assert.True(gateB.CanExecuteGeometry, string.Join("; ", gateB.Diagnostics.Select(d => d.Message)));
            var opB = Assert.IsType<CreateSaddleSupportOp>(Assert.Single(planB.Operations));
            Assert.Equal(240.0, opB.SaddleWidthMm, 3);
            Assert.True(opB.VolumeMm3 > opA.VolumeMm3);

            // 显式字段覆盖标准表默认值
            string jsonOverride = WrapDsl(
                "{\"id\":\"SD_OVR\",\"structureType\":\"SaddleSupport\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"saddleSupport\":{\"standardModel\":\"JB/T 4712.1-A1200\",\"centerHeightMm\":950,\"basePlateThicknessMm\":24,\"role\":\"saddle_support\"}}");
            var gateOvr = DslGeometryGate.DryRun(jsonOverride, out var planOvr);
            Assert.True(gateOvr.CanExecuteGeometry, string.Join("; ", gateOvr.Diagnostics.Select(d => d.Message)));
            var opOvr = Assert.IsType<CreateSaddleSupportOp>(Assert.Single(planOvr.Operations));
            Assert.Equal(950.0, opOvr.CenterHeightMm, 3);
            Assert.Equal(24.0, opOvr.BasePlateThicknessMm, 3);
            Assert.Equal(180.0, opOvr.SaddleWidthMm, 3);
            Assert.True(opOvr.VolumeMm3 > opA.VolumeMm3);

            // 未知标准型号严格拦截
            string jsonBad = WrapDsl(
                "{\"id\":\"SD_BAD\",\"structureType\":\"SaddleSupport\",\"material\":\"Q345R\"," +
                "\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0],\"rotationDeg\":0}," +
                "\"saddleSupport\":{\"standardModel\":\"JB/T 4712.1-C999\",\"role\":\"saddle_support\"}}");
            Assert.False(DslGeometryGate.DryRun(jsonBad, out _).CanExecuteGeometry);
        }
    }
}
