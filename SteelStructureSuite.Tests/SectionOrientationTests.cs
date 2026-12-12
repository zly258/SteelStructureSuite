using System;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class SectionOrientationTests
    {
        private const double Tolerance = 1e-6;

        [Theory]
        [InlineData(0.0)]
        [InlineData(30.0)]
        [InlineData(45.0)]
        [InlineData(65.0)]
        [InlineData(75.0)]
        [InlineData(89.0)]
        [InlineData(90.0)]
        public void BuildOrientedAxes_InXZPlaneFrom0To90Degrees_KeepsLateralAxisAlongYWithoutFlip(double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            double dx = Math.Cos(rad);
            double dy = 0.0;
            double dz = Math.Sin(rad);

            SectionOrientationMath.BuildOrientedAxes(
                dx, dy, dz,
                0.0, 0.0, 1.0,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out double zX, out double zY, out double zZ);

            AssertRightHandedOrthonormal(xX, xY, xZ, yX, yY, yZ, zX, zY, zZ);

            // X-Z 平面内从 0° 抬升到 90° 全程横向轴保持在 +Y 方向，无 90° 翻转
            Assert.InRange(xX, -Tolerance, Tolerance);
            Assert.InRange(xY, 1.0 - Tolerance, 1.0 + Tolerance);
            Assert.InRange(xZ, -Tolerance, Tolerance);

            // 局部高度轴 yAxis 保持在 X-Z 平面内且与 upVector=(0,0,1) 同向（dot >= 0）
            Assert.InRange(yY, -Tolerance, Tolerance);
            Assert.True(yZ >= -Tolerance, $"Expected dot(yAxis, upVector) >= 0 at {angleDeg} deg, actual={yZ}");
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(30.0)]
        [InlineData(45.0)]
        [InlineData(65.0)]
        [InlineData(75.0)]
        [InlineData(89.0)]
        [InlineData(90.0)]
        public void BuildStableOrthogonalAxes_InXZPlaneFrom0To90Degrees_HasNo90DegreeJump(double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            double dx = Math.Cos(rad);
            double dy = 0.0;
            double dz = Math.Sin(rad);

            SectionOrientationMath.BuildStableOrthogonalAxes(
                dx, dy, dz,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out double zX, out double zY, out double zZ);

            AssertRightHandedOrthonormal(xX, xY, xZ, yX, yY, yZ, zX, zY, zZ);

            Assert.InRange(Math.Abs(xY), 1.0 - Tolerance, 1.0 + Tolerance);
            Assert.InRange(yY, -Tolerance, Tolerance);
        }

        [Theory]
        [InlineData(45.0)]
        [InlineData(75.0)]
        [InlineData(90.0)]
        public void ComputeOrientedBoxBounds_RectangularSectionInXZPlane_KeepsWidthAlongYAndStrongAxisInPlane(double angleDeg)
        {
            const double length = 4000.0;
            const double width = 200.0;
            const double thickness = 500.0;

            double rad = angleDeg * Math.PI / 180.0;
            double x1 = length * Math.Cos(rad);
            double z1 = length * Math.Sin(rad);

            SectionOrientationMath.ComputeOrientedBoxBounds(
                0.0, 0.0, 0.0,
                x1, 0.0, z1,
                width, thickness,
                0.0, 0.0, 1.0,
                out double sizeX, out double sizeY, out double sizeZ);

            // 横向（Y 向）包围盒尺寸恒等于 width = 200，未发生强弱轴互换
            Assert.InRange(sizeY, width - 1e-4, width + 1e-4);

            // X 与 Z 向包围盒应精确反映强轴 thickness 留在 X-Z 平面内的投影
            double expectedSizeX = Math.Abs(Math.Sin(rad)) * thickness + Math.Abs(Math.Cos(rad)) * length;
            double expectedSizeZ = Math.Abs(Math.Cos(rad)) * thickness + Math.Abs(Math.Sin(rad)) * length;
            Assert.InRange(sizeX, expectedSizeX - 1e-4, expectedSizeX + 1e-4);
            Assert.InRange(sizeZ, expectedSizeZ - 1e-4, expectedSizeZ + 1e-4);
        }

        [Fact]
        public void ComputeOrientedBoxBounds_CurtainWallMullionAndTransom_AlignDepthAlongYAxis()
        {
            const double secB = 80.0;
            const double secH = 180.0;

            // 幕墙竖梃（沿 Z 竖直），显式指定幕墙进深方向 upVector = (0, 1, 0)
            SectionOrientationMath.ComputeOrientedBoxBounds(
                1000.0, 0.0, 0.0,
                1000.0, 0.0, 4200.0,
                secB, secH,
                0.0, 1.0, 0.0,
                out double mullionSizeX, out double mullionSizeY, out double mullionSizeZ);

            Assert.InRange(mullionSizeX, secB - 1e-4, secB + 1e-4);
            Assert.InRange(mullionSizeY, secH - 1e-4, secH + 1e-4);
            Assert.InRange(mullionSizeZ, 4200.0 - 1e-4, 4200.0 + 1e-4);

            // 幕墙横梁（沿 X 水平），显式指定幕墙进深方向 upVector = (0, 1, 0)
            SectionOrientationMath.ComputeOrientedBoxBounds(
                0.0, 0.0, 2100.0,
                3000.0, 0.0, 2100.0,
                secB * 0.8, secH,
                0.0, 1.0, 0.0,
                out double transomSizeX, out double transomSizeY, out double transomSizeZ);

            Assert.InRange(transomSizeX, 3000.0 - 1e-4, 3000.0 + 1e-4);
            Assert.InRange(transomSizeY, secH - 1e-4, secH + 1e-4);
            Assert.InRange(transomSizeZ, secB * 0.8 - 1e-4, secB * 0.8 + 1e-4);
        }

        [Theory]
        [InlineData(0.0, 0.0, 1.0, 0.0, 0.0, 1.0)]
        [InlineData(0.0, 0.0, -1.0, 0.0, 0.0, 1.0)]
        [InlineData(1.0, 0.0, 0.0, 1.0, 0.0, 0.0)]
        [InlineData(0.0, 1.0, 0.0, 0.0, -1.0, 0.0)]
        [InlineData(1.0, 1.0, 1.0, 1.0, 1.0, 1.0)]
        [InlineData(1.0, 0.0, 0.0, 0.0, 0.0, 0.0)]
        [InlineData(0.0, 0.0, 0.0, 0.0, 0.0, 1.0)]
        public void BuildOrientedAxes_DegenerateAndCollinearInputs_ReturnsValidRightHandedOrthonormalBasis(
            double dx, double dy, double dz,
            double upX, double upY, double upZ)
        {
            SectionOrientationMath.BuildOrientedAxes(
                dx, dy, dz,
                upX, upY, upZ,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out double zX, out double zY, out double zZ);

            AssertRightHandedOrthonormal(xX, xY, xZ, yX, yY, yZ, zX, zY, zZ);
        }

        private static void AssertRightHandedOrthonormal(
            double xX, double xY, double xZ,
            double yX, double yY, double yZ,
            double zX, double zY, double zZ)
        {
            AssertFinite(xX); AssertFinite(xY); AssertFinite(xZ);
            AssertFinite(yX); AssertFinite(yY); AssertFinite(yZ);
            AssertFinite(zX); AssertFinite(zY); AssertFinite(zZ);

            double lenX = Math.Sqrt(xX * xX + xY * xY + xZ * xZ);
            double lenY = Math.Sqrt(yX * yX + yY * yY + yZ * yZ);
            double lenZ = Math.Sqrt(zX * zX + zY * zY + zZ * zZ);
            Assert.InRange(lenX, 1.0 - Tolerance, 1.0 + Tolerance);
            Assert.InRange(lenY, 1.0 - Tolerance, 1.0 + Tolerance);
            Assert.InRange(lenZ, 1.0 - Tolerance, 1.0 + Tolerance);

            double dotXY = xX * yX + xY * yY + xZ * yZ;
            double dotYZ = yX * zX + yY * zY + yZ * zZ;
            double dotZX = zX * xX + zY * xY + zZ * xZ;
            Assert.InRange(dotXY, -Tolerance, Tolerance);
            Assert.InRange(dotYZ, -Tolerance, Tolerance);
            Assert.InRange(dotZX, -Tolerance, Tolerance);

            // 右手系验证：x × y == z
            double cx = xY * yZ - xZ * yY;
            double cy = xZ * yX - xX * yZ;
            double cz = xX * yY - xY * yX;
            Assert.InRange(cx - zX, -Tolerance, Tolerance);
            Assert.InRange(cy - zY, -Tolerance, Tolerance);
            Assert.InRange(cz - zZ, -Tolerance, Tolerance);
        }

        private static void AssertFinite(double value)
        {
            Assert.False(double.IsNaN(value), "Vector component should not be NaN.");
            Assert.False(double.IsInfinity(value), "Vector component should not be Infinity.");
        }
    }
}
