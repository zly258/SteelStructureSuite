using System;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Exact stock-envelope end-cut specification, independent of CAD geometry APIs.</summary>
    internal static class MemberEndCutGeometry
    {
        public static bool TryPlan(SectionProfile section, double length,
            double startYaw, double startPitch, double endYaw, double endPitch,
            out double[] slopes, out double[] shifts)
        {
            slopes = new double[4]; shifts = new double[2];
            if (section == null || (section.Shape != SectionShapeType.RectTube && section.Shape != SectionShapeType.SquareTube)
                || !Finite(length) || length <= 0 || !Finite(section.H) || !Finite(section.B)
                || section.H <= 0 || section.B <= 0) return false;
            var angles = new[] { startYaw, startPitch, endYaw, endPitch };
            for (int i=0; i<angles.Length; i++)
            {
                if (!Finite(angles[i]) || Math.Abs(angles[i]) > 60) return false;
                slopes[i] = Math.Tan(angles[i] * Math.PI / 180.0);
            }
            for (int i=0;i<2;i++)
            {
                shifts[i] = (Math.Abs(slopes[2*i])*section.B + Math.Abs(slopes[2*i+1])*section.H)/2.0;
                // Native trimming has a 1 mm discard-depth floor; reject rather than silently omit.
                if (shifts[i] > 0 && 2*shifts[i] < 1.0) return false;
            }
            return 2*(shifts[0]+shifts[1]) < length;
        }
        private static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);
    }
}
