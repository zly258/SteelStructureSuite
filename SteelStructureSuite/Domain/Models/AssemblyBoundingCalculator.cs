using System;
using System.Collections.Generic;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>组合体成员包围盒计算用的纯数值快照（不依赖 AutoCAD 程序集，便于单测）。</summary>
    public struct AssemblyBoundingMember
    {
        public double RelX;
        public double RelY;
        public double RelZ;
        public double RotationRad;
        public double Span;
        public double Length;
        public double Height;
        public double EndPointOffsetZ;
    }

    /// <summary>按成员相对坐标与旋转角推算组合体外包长宽高。</summary>
    public static class AssemblyBoundingCalculator
    {
        public static void Compute(
            IList<AssemblyBoundingMember> members,
            double fallbackSpan,
            double fallbackHeight,
            out double lengthX,
            out double widthY,
            out double heightZ)
        {
            lengthX = 0.0;
            widthY = 0.0;
            heightZ = 0.0;

            if (members == null || members.Count == 0)
            {
                lengthX = Math.Max(0.0, fallbackSpan);
                heightZ = Math.Max(0.0, fallbackHeight);
                return;
            }

            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            double minZ = double.MaxValue, maxZ = double.MinValue;

            void Include(double x, double y, double z)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }

            foreach (AssemblyBoundingMember m in members)
            {
                Include(m.RelX, m.RelY, m.RelZ);

                double cos = Math.Cos(m.RotationRad);
                double sin = Math.Sin(m.RotationRad);
                double sx = Math.Max(0.0, m.Span);
                double sy = Math.Max(0.0, m.Length);
                double sz = Math.Max(Math.Max(0.0, m.Height), Math.Abs(m.EndPointOffsetZ));

                Include(m.RelX + sx * cos, m.RelY + sx * sin, m.RelZ + m.EndPointOffsetZ);
                Include(m.RelX - sy * sin, m.RelY + sy * cos, m.RelZ);
                Include(m.RelX + sx * cos - sy * sin, m.RelY + sx * sin + sy * cos, m.RelZ + sz);
            }

            if (minX <= maxX)
            {
                lengthX = Math.Max(0.0, maxX - minX);
                widthY = Math.Max(0.0, maxY - minY);
                heightZ = Math.Max(0.0, maxZ - minZ);
            }

            if (lengthX < 1.0 && fallbackSpan > 0.0)
                lengthX = fallbackSpan;
            if (heightZ < 1.0 && fallbackHeight > 0.0)
                heightZ = fallbackHeight;
        }
    }
}
