using System;
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class DslCoreCapabilitiesTests
    {
        // 短板 1：大型 SphericalCap (12m) 与 ProfileRevolution allowAxisTouch 封闭轴心
        [Fact]
        public void LargeSphericalCapAndAxisTouchRevolution_PassDryRun()
        {
            const string bigCap = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""TANK_CAP"",""structureType"":""SphericalCap"",""material"":""Q345R"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,5000]},
                ""sphericalCap"":{""baseDiameterMm"":12000,""riseMm"":2000,""wallThicknessMm"":12,""axis"":[0,0,1],""role"":""plate""}}]}";
            var capRes = DslGeometryGate.DryRun(bigCap, out var capPlan);
            Assert.True(capRes.CanExecuteGeometry, string.Join(";", capRes.Diagnostics.Select(d => d.Message)));
            Assert.IsType<CreateSphericalCapOp>(Assert.Single(capPlan.Operations));

            const string axisTouch = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""CLOSED_HUB"",""structureType"":""ProfileRevolution"",""material"":""Q355B"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                ""profileRevolution"":{""axis"":[0,0,1],""radialDirection"":[1,0,0],""radiusMm"":0.0001,""sweepDeg"":360,
                ""allowAxisTouch"":true,""profile"":[[0,0],[100,0],[100,40],[0,40]],""role"":""plate""}}]}";
            var revRes = DslGeometryGate.DryRun(axisTouch, out var revPlan);
            Assert.True(revRes.CanExecuteGeometry, string.Join(";", revRes.Diagnostics.Select(d => d.Message)));
            var revOp = Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(revPlan.Operations));
            Assert.True(revOp.TouchesRevolutionAxis);
        }

        // 短板 2：trimToHost 裁剪顺序校验与 02R111 加强角钢圈 inner/outer 侧向防装反校验
        [Fact]
        public void HostConstraint_CatchesInvertedStiffenerRing_AndAcceptsInnerWall()
        {
            const string innerRingJson = @"{""dslVersion"":""1.0.0"",""structures"":[
                {""id"":""SHELL"",""structureType"":""ProfileRevolution"",""material"":""Q345R"",
                 ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                 ""profileRevolution"":{""axis"":[1,0,0],""radialDirection"":[0,1,0],""radiusMm"":1300,""sweepDeg"":360,
                 ""profile"":[[-10,0],[0,0],[0,4000],[-10,4000]],""role"":""plate""}},
                {""id"":""STIFF_RING"",""structureType"":""ProfileRevolution"",""material"":""Q235B"",
                 ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                 ""hostConstraint"":{""hostId"":""SHELL"",""side"":""inner"",""clearanceMm"":0},
                 ""trimToHost"":[""SHELL""],
                 ""profileRevolution"":{""axis"":[1,0,0],""radialDirection"":[0,1,0],""radiusMm"":1290,""sweepDeg"":360,
                 ""profile"":[[-63,1000],[0,1000],[0,1063],[-63,1063]],""role"":""member""}}]}";
            var okRes = DslGeometryGate.DryRun(innerRingJson, out var okPlan);
            Assert.True(okRes.CanExecuteGeometry, string.Join(";", okRes.Diagnostics.Select(d => d.Message)));
            Assert.Equal(2, okPlan.Operations.Count);
            Assert.Contains("SHELL", okPlan.Operations[1].DependsOn);

            // 模拟 02R111 错误：声称焊在内壁(inner)，但实际装到了外壁(r=1300~1363 > 1290)
            string wrongSideJson = innerRingJson
                .Replace(@"""radiusMm"":1290", @"""radiusMm"":1300")
                .Replace(@"[[-63,1000],[0,1000],[0,1063],[-63,1063]]", @"[[0,1000],[63,1000],[63,1063],[0,1063]]");
            var badRes = DslGeometryGate.DryRun(wrongSideJson, out _);
            Assert.False(badRes.CanExecuteGeometry);
            Assert.Contains(badRes.Diagnostics, d => d.Path.Contains("hostConstraint.side") && d.Message.Contains("内壁"));

            // trimToHost 引用排在后面的节点须报错
            const string badOrder = @"{""dslVersion"":""1.0.0"",""structures"":[
                {""id"":""A"",""structureType"":""SphericalCap"",""material"":""Q345R"",""trimToHost"":[""B""],
                 ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                 ""sphericalCap"":{""baseDiameterMm"":1000,""riseMm"":200,""wallThicknessMm"":10,""axis"":[0,0,1],""role"":""plate""}},
                {""id"":""B"",""structureType"":""SphericalCap"",""material"":""Q345R"",
                 ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                 ""sphericalCap"":{""baseDiameterMm"":1000,""riseMm"":200,""wallThicknessMm"":10,""axis"":[0,0,1],""role"":""plate""}}]}";
            var ordRes = DslGeometryGate.DryRun(badOrder, out _);
            Assert.False(ordRes.CanExecuteGeometry);
            Assert.Contains(ordRes.Diagnostics, d => d.Path.Contains("trimToHost"));
        }

        // 短板 3：polarArray / linearArray / mirror 与多边形螺旋扫掠
        [Fact]
        public void PatternsAndHelicalSweep_ExpandCleanly()
        {
            const string polar = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""RIB"",""structureType"":""ProfileExtrusion"",""material"":""Q355B"",
                ""placement"":{""mode"":""world"",""origin"":[1000,0,0]},
                ""pattern"":{""type"":""polarArray"",""axisOrigin"":[0,0,0],""axis"":[0,0,1],""count"":12},
                ""profileExtrusion"":{""axisX"":[1,0,0],""axisY"":[0,1,0],""direction"":[0,0,1],""lengthMm"":100,
                ""profile"":[[0,0],[80,0],[80,10],[0,10]],""role"":""plate""}}]}";
            var pr = DslGeometryGate.DryRun(polar, out var pPlan);
            Assert.True(pr.CanExecuteGeometry, string.Join(";", pr.Diagnostics.Select(d => d.Message)));
            Assert.Equal(12, pPlan.Operations.Count);
            Assert.Equal("RIB__P11", pPlan.Operations[11].SourceNodeId);

            const string linear = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""RING"",""structureType"":""ProfileRevolution"",""material"":""Q235B"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                ""pattern"":{""type"":""linearArray"",""direction"":[1,0,0],""spacingMm"":1200,""count"":5},
                ""profileRevolution"":{""axis"":[1,0,0],""radialDirection"":[0,1,0],""radiusMm"":1290,""sweepDeg"":360,
                ""profile"":[[-50,0],[0,0],[0,50],[-50,50]],""role"":""member""}}]}";
            var lr = DslGeometryGate.DryRun(linear, out var lPlan);
            Assert.True(lr.CanExecuteGeometry, string.Join(";", lr.Diagnostics.Select(d => d.Message)));
            Assert.Equal(5, lPlan.Operations.Count);

            const string mirror = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""HEAD"",""structureType"":""EllipsoidalHead"",""material"":""Q345R"",
                ""placement"":{""mode"":""world"",""origin"":[3000,0,0]},
                ""pattern"":{""type"":""mirror"",""planePoint"":[0,0,0],""planeNormal"":[1,0,0],""keepSource"":true},
                ""ellipsoidalHead"":{""outerDiameterMm"":2600,""riseMm"":650,""wallThicknessMm"":10,""straightFlangeMm"":40,""axis"":[1,0,0],""role"":""plate""}}]}";
            var mr = DslGeometryGate.DryRun(mirror, out var mPlan);
            Assert.True(mr.CanExecuteGeometry, string.Join(";", mr.Diagnostics.Select(d => d.Message)));
            Assert.Equal(2, mPlan.Operations.Count);
            var mHead = Assert.IsType<CreateEllipsoidalHeadOp>(mPlan.Operations[1]);
            Assert.Equal(-3000.0, mHead.Source.Placement.Origin[0], 4);
            Assert.Equal(-1.0, mHead.Source.EllipsoidalHead.Axis[0], 4);

            const string helix = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""STAIR_STR"",""structureType"":""ProfileRevolution"",""material"":""Q355B"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                ""profileRevolution"":{""axis"":[0,0,1],""radialDirection"":[1,0,0],""radiusMm"":2000,""sweepDeg"":360,
                ""helixRiseMm"":3200,""profile"":[[-10,0],[10,0],[10,200],[-10,200]],""role"":""member""}}]}";
            var hr = DslGeometryGate.DryRun(helix, out var hPlan);
            Assert.True(hr.CanExecuteGeometry, string.Join(";", hr.Diagnostics.Select(d => d.Message)));
            var hOp = Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(hPlan.Operations));
            Assert.True(hOp.IsHelicalSweep);
            // Perpendicular helical sweep tilts section +Y by cos(pitch): 3200 + 200 * (2000*2*pi / hypot(2000*2*pi, 3200)) ~= 3393.81 mm
            Assert.InRange(hOp.Bounds[1][2], 3393.0, 3395.0);
            double expectedHelixLen = Math.Sqrt(Math.Pow(2000.0 * 2.0 * Math.PI, 2) + 3200.0 * 3200.0);
            Assert.InRange(Math.Abs(hOp.VolumeMm3 - 4000.0 * expectedHelixLen), 0.0, 1.0);
        }

        // 短板 4：validationPolicy 兼容、6 位小数舍入单位向量放行与精准字段报错
        [Fact]
        public void PolicyRoundingAndFieldDiagnostics_BehaveAccurately()
        {
            const string rounded = @"{""dslVersion"":""1.0.0"",
                ""validationPolicy"":{""mode"":""strict"",""enforceConstructionBounds"":true,""enforceEngineeringReview"":false,""allowSectionFallback"":false},
                ""structures"":[{
                    ""id"":""CAP_R"",""structureType"":""SphericalCap"",""material"":""Q345R"",
                    ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                    ""sphericalCap"":{""baseDiameterMm"":1000,""riseMm"":200,""wallThicknessMm"":10,""axis"":[0.707107,0.707107,0],""role"":""plate""}}]}";
            var ok = DslGeometryGate.DryRun(rounded, out _);
            Assert.True(ok.CanExecuteGeometry, string.Join(";", ok.Diagnostics.Select(d => d.Message)));

            const string badVec = @"{""dslVersion"":""1.0.0"",""structures"":[{
                ""id"":""BAD"",""structureType"":""ProfileRevolution"",""material"":""Q355B"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
                ""profileRevolution"":{""axis"":[0.5,0.5,0],""radialDirection"":[1,0,0],""radiusMm"":500,""sweepDeg"":90,
                ""profile"":[[-10,0],[10,0],[10,20],[-10,20]],""role"":""member""}}]}";
            var bad = DslGeometryGate.DryRun(badVec, out _);
            Assert.False(bad.CanExecuteGeometry);
            Assert.Contains(bad.Diagnostics, d => d.Path == "$.structures[0].profileRevolution.axis");
        }
    }
}
