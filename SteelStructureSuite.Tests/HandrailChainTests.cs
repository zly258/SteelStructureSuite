using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class HandrailChainTests
    {
        [Fact]
        public void SingleSegment_ShortHandrail_HasTwoPostsAndTwoBasePlates()
        {
            List<double> offsets = HandrailChainMath.ComputePostOffsets(1000.0, 1200.0, false);

            int postCount = offsets.Count;
            int basePlateCount = offsets.Count;

            Assert.Equal(2, postCount);
            Assert.Equal(2, basePlateCount);
            Assert.Equal(0.0, offsets[0], 6);
            Assert.Equal(1000.0, offsets[1], 6);
        }

        [Fact]
        public void ChainedTwoShortSegments_DeduplicatesJunctionPostAndBasePlate()
        {
            List<double> firstSegOffsets = HandrailChainMath.ComputePostOffsets(1000.0, 1200.0, false);
            List<double> secondSegOffsets = HandrailChainMath.ComputePostOffsets(1000.0, 1200.0, true);

            Assert.Equal(2, firstSegOffsets.Count);
            Assert.Single(secondSegOffsets);
            Assert.Equal(1000.0, secondSegOffsets[0], 6);

            int totalPosts = HandrailChainMath.ComputeChainedTotalPostCount(new[] { 1000.0, 1000.0 }, 1200.0);
            int totalBasePlates = firstSegOffsets.Count + secondSegOffsets.Count;

            Assert.Equal(3, totalPosts);
            Assert.Equal(3, totalBasePlates);
        }

        [Fact]
        public void ChainedThreeShortSegments_TotalPostsEqualsSegmentsPlusOne()
        {
            int totalPosts = HandrailChainMath.ComputeChainedTotalPostCount(new[] { 1000.0, 1000.0, 1000.0 }, 1200.0);

            Assert.Equal(4, totalPosts);
        }

        [Fact]
        public void ChainedTwoMultiSpanSegments_3000mmEach_HasSevenPostsInsteadOfEight()
        {
            List<double> seg1 = HandrailChainMath.ComputePostOffsets(3000.0, 1200.0, false);
            List<double> seg2 = HandrailChainMath.ComputePostOffsets(3000.0, 1200.0, true);

            Assert.Equal(4, seg1.Count);
            Assert.Equal(3, seg2.Count);
            Assert.Equal(0.0, seg1[0], 6);
            Assert.Equal(1000.0, seg1[1], 6);
            Assert.Equal(2000.0, seg1[2], 6);
            Assert.Equal(3000.0, seg1[3], 6);
            Assert.Equal(1000.0, seg2[0], 6);
            Assert.Equal(2000.0, seg2[1], 6);
            Assert.Equal(3000.0, seg2[2], 6);

            int totalPosts = HandrailChainMath.ComputeChainedTotalPostCount(new[] { 3000.0, 3000.0 }, 1200.0);
            Assert.Equal(7, totalPosts);
        }

        [Theory]
        [InlineData(ParametricStructureType.HandrailGuardrail, true)]
        [InlineData(ParametricStructureType.TankRoofHandrail, true)]
        [InlineData(ParametricStructureType.PortalFrame, false)]
        [InlineData(ParametricStructureType.LinearSteelMember, false)]
        [InlineData(ParametricStructureType.SteelColumn, false)]
        public void IsHandrailChainDedupeType_MatchesExpectedStructureTypes(ParametricStructureType type, bool expected)
        {
            Assert.Equal(expected, HandrailChainMath.IsHandrailChainDedupeType(type));
        }

        [Fact]
        public void ComputeChainedTotalPostCount_EmptyOrNull_ReturnsZero()
        {
            Assert.Equal(0, HandrailChainMath.ComputeChainedTotalPostCount(null, 1200.0));
            Assert.Equal(0, HandrailChainMath.ComputeChainedTotalPostCount(new double[0], 1200.0));
        }
    }
}
