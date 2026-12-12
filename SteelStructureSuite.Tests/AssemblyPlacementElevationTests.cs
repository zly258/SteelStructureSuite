using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class AssemblyPlacementElevationTests
    {
        [Theory]
        [InlineData(1200.5, -3400.25, 999.0, 4500.0)]
        [InlineData(0.0, 0.0, 120.0, -250.0)]
        [InlineData(-880.0, 620.0, 0.0, 0.0)]
        public void ResolveCoordinatesAfterElevation_WhenPinned_UpdatesXYAndKeepsElevationZ(
            double pickedX,
            double pickedY,
            double pickedZ,
            double elevationZ)
        {
            AssemblyPlacementMath.ResolveCoordinatesAfterElevation(
                pickedX, pickedY, pickedZ, elevationZ, true,
                out double outX, out double outY, out double outZ);

            Assert.Equal(pickedX, outX);
            Assert.Equal(pickedY, outY);
            Assert.Equal(elevationZ, outZ);
        }

        [Theory]
        [InlineData(1200.5, -3400.25, 999.0, 4500.0)]
        [InlineData(-50.0, 75.0, -320.0, 1000.0)]
        public void ResolveCoordinatesAfterElevation_WhenNotPinned_ReturnsPickedPointUnchanged(
            double pickedX,
            double pickedY,
            double pickedZ,
            double elevationZ)
        {
            AssemblyPlacementMath.ResolveCoordinatesAfterElevation(
                pickedX, pickedY, pickedZ, elevationZ, false,
                out double outX, out double outY, out double outZ);

            Assert.Equal(pickedX, outX);
            Assert.Equal(pickedY, outY);
            Assert.Equal(pickedZ, outZ);
        }
    }
}
