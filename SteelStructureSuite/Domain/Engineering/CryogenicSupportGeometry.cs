using System;
using System.Collections.Generic;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// Parameterized cold shoe, not a certified dimensional selection table.
    /// Local X = pipe axis, Y = transverse, Z = up, origin = base underside center.
    /// H is base underside to bare-pipe bottom (same as engineering drawing).
    /// </summary>
    public sealed class CryogenicSupportGeometry
    {
        public double PipeRadius { get; }
        public double InsulationThickness { get; }
        public double Length { get; }
        public double BaseWidth { get; }
        public double Height { get; }
        public double PlateThickness { get; }
        public double BoltDiameter { get; }
        public double CenterZ => Height + PipeRadius;
        public double InsulationRadius => PipeRadius + InsulationThickness;
        public double JacketThickness => 2.0;
        public double JacketRadius => InsulationRadius + JacketThickness;
        public double BandThickness => Math.Max(6.0, PlateThickness * 0.65);
        public double BandRadius => JacketRadius + BandThickness;
        public double BandWidth => Math.Min(80.0, Math.Min(Length * 0.22, Math.Max(40.0, BoltDiameter * 3.0)));
        public double BandStation => (Length - BandWidth) * 0.30;
        public double EarLength => Math.Max(45.0, BoltDiameter * 3.5);
        public double EarInner => JacketRadius;
        public double EarOuter => BandRadius + EarLength;
        public double BoltY => BandRadius + EarLength * 0.5;
        public double HoleRadius => BoltDiameter * 0.5 + 1.0;
        public double NutRadius => BoltDiameter * 0.95;
        public double NutHeight => BoltDiameter * 0.8;
        public double HeadHeight => BoltDiameter * 0.65;
        public double WebHalfWidth => Math.Min(BaseWidth * 0.5, BandRadius * 0.60);
        public double WebBottom => PlateThickness;
        public double WebTop => CenterZ - Math.Sqrt(BandRadius * BandRadius - WebHalfWidth * WebHalfWidth);
        public double MinWebHeight => CenterZ - BandRadius - WebBottom;
        public double WebVolume
        {
            get
            {
                double b = WebHalfWidth, r = BandRadius;
                double integral = b * Math.Sqrt(r * r - b * b) + r * r * Math.Asin(b / r);
                return PlateThickness * (2.0 * b * (CenterZ - WebBottom) - integral);
            }
        }

        public CryogenicSupportGeometry(double pipeOd, double insulationThickness, double length,
            double width, double height, double plateThickness, double boltDiameter)
        {
            foreach (double v in new[] { pipeOd, insulationThickness, length, width, height, plateThickness, boltDiameter })
                if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0)
                    throw new ArgumentException("保冷管托尺寸必须是有限正数。");

            PipeRadius = pipeOd / 2.0;
            InsulationThickness = insulationThickness;
            Length = length;
            BaseWidth = width;
            Height = height;
            PlateThickness = plateThickness;
            BoltDiameter = boltDiameter;
            if (PipeRadius < 5 || InsulationThickness < 2 || PlateThickness < 4 ||
                BandWidth < 2 * NutRadius + 2 || BandStation <= BandWidth * 0.5 ||
                WebHalfWidth < PlateThickness || MinWebHeight < 4)
                throw new ArgumentException("保冷管托尺寸不足：请检查保冷厚度、底部净高、轴向长度及螺栓装配空间。");
        }

        public static CryogenicSupportGeometry FromDesign(PipeSupportDesignInput input, double pipeOd) =>
            new CryogenicSupportGeometry(pipeOd, input.InsulationThicknessMm, input.ShoeLengthMm,
                // SpanOrCantileverMm is not a shoe-width field in the engineering command.
                Math.Max(160.0, 0.7 * (pipeOd + 2 * input.InsulationThicknessMm)),
                input.SupportHeightMm, input.PlateThicknessMm, input.BoltDiameterMm);

        public double HalfShellVolume(double r0, double r1, double length) =>
            Math.PI * 0.5 * (r1 * r1 - r0 * r0) * length;

        public double LugNetVolume
        {
            get
            {
                double z = BandThickness, r = BandRadius;
                double radialCut = 0.5 * (z * Math.Sqrt(r*r-z*z) + r*r*Math.Asin(z/r)) - EarInner*z;
                return BandWidth * ((EarOuter-EarInner)*z - radialCut) - Math.PI*HoleRadius*HoleRadius*z;
            }
        }
        public double BoltShankLength => 2 * BandThickness + NutHeight + 2;
        public IEnumerable<(string Role, string Spec, string Material, int Count, double Volume, double Length)> Bill(string steel)
        {
            yield return ("高密度PIR保冷瓦(上/下)", $"δ{InsulationThickness:0}×L{Length:0}", "PIR 250kg/m³", 2,
                HalfShellVolume(PipeRadius, InsulationRadius, Length), Length);
            yield return ("外护壳(上/下)", $"R{InsulationRadius:0.0}×t{JacketThickness:0}×L{Length:0}", "镀锌钢板", 2,
                HalfShellVolume(InsulationRadius, JacketRadius, Length), Length);
            yield return ("半圆外管夹", $"R{JacketRadius:0.0}×t{BandThickness:0.0}×b{BandWidth:0}", steel, 4,
                HalfShellVolume(JacketRadius, BandRadius, BandWidth), BandWidth);
            yield return ("管夹耳板(带孔)", $"PL{BandThickness:0.0}×{BandWidth:0}×{EarOuter-EarInner:0}", steel, 8,
                LugNetVolume, BandWidth);
            yield return ("弧口承重立板", $"PL{PlateThickness:0}×{2*WebHalfWidth:0}×{WebTop-WebBottom:0}", steel, 2, WebVolume, WebTop-WebBottom);
            yield return ("管托底板", $"PL{PlateThickness:0}×{BaseWidth:0}×{Length:0}", steel, 1,
                PlateThickness * BaseWidth * Length, Length);
            // Head/nut are hex prisms, with the nut bore excluded; threads are intentionally simplified.
            double hexArea = 3 * Math.Sqrt(3) / 2 * NutRadius * NutRadius;
            double shankArea = Math.PI * BoltDiameter * BoltDiameter / 4.0;
            yield return ("紧固螺栓副", $"M{BoltDiameter:0}×{BoltShankLength:0}", "不锈钢", 4,
                shankArea * BoltShankLength + hexArea * HeadHeight + (hexArea - shankArea) * NutHeight, BoltShankLength);
        }
    }
}
