using System;
using System.Collections.Generic;
using System.Globalization;

namespace SteelStructureSuite.Domain.Models
{
    // Optional circle suffix in the existing serialized polygon. Keep the
    // existing XData string/round-trip format; no silent fitting or clipping.
    internal static class PlateContourHoles
    {
        internal static string Outer(string value) => (value ?? string.Empty).Split('|')[0];

        internal static bool TryRead(string value, out List<double[]> holes)
        {
            holes = new List<double[]>();
            if (value == null || value.IndexOf('|') < 0) return true;
            string[] regions = value.Split('|');
            if (regions.Length != 2 || value.Length > 250 ||
                !regions[1].StartsWith("C:", StringComparison.Ordinal)) return false;
            var pts = new List<double[]>();
            bool Parse(string s, int n, out double[] nums)
            {
                string[] tokens = s.Split(',');
                nums = new double[n];
                if (tokens.Length != n) return false;
                for (int i = 0; i < n; i++)
                    if (!double.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out nums[i]) ||
                        double.IsNaN(nums[i]) || double.IsInfinity(nums[i]) || Math.Abs(nums[i]) > 1e6)
                        return false;
                return true;
            }
            foreach (string row in regions[0].Split(new[] {';'}, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Parse(row, 2, out double[] point)) return false;
                pts.Add(point);
            }
            if (pts.Count > 3 && pts[0][0] == pts[pts.Count-1][0] && pts[0][1] == pts[pts.Count-1][1])
                pts.RemoveAt(pts.Count-1);
            if (pts.Count < 3) return false;
            foreach (string row in regions[1].Substring(2).Split(';'))
            {
                if (!Parse(row, 3, out double[] hole) || hole[2] <= 0) return false;
                double x = hole[0], y = hole[1], r = hole[2]/2;
                bool inside = false;
                for (int i = 0; i < pts.Count; i++)
                {
                    double[] a = pts[i], b = pts[(i+1)%pts.Count];
                    double dx = b[0]-a[0], dy = b[1]-a[1], len2 = dx*dx+dy*dy;
                    if (len2 <= 0) return false;
                    double t = Math.Max(0, Math.Min(1, ((x-a[0])*dx+(y-a[1])*dy)/len2));
                    double ex = x-a[0]-t*dx, ey = y-a[1]-t*dy;
                    if (Math.Sqrt(ex*ex+ey*ey) <= r+1e-7) return false;
                    if ((a[1]>y)!=(b[1]>y) && x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0]) inside = !inside;
                }
                if (!inside) return false;
                foreach (var old in holes)
                {
                    double dx = x-old[0], dy=y-old[1];
                    if (Math.Sqrt(dx*dx+dy*dy) <= r+old[2]/2+1e-7) return false;
                }
                holes.Add(hole);
            }
            return holes.Count > 0;
        }
    }
}
