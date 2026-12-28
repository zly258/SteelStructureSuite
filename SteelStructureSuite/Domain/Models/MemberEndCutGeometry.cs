using System;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Exact support interval of the modeled stock profile in local H/B axes.
    /// Non-prismatic or disconnected stock is deliberately not accepted.</summary>
    internal static class MemberEndCutGeometry
    {
        internal static bool TrySupport(SectionProfile section, double qx, double qy, out double min, out double max)
        {
            min = max = 0;
            if (section == null || !Finite(qx) || !Finite(qy) || !Finite(section.H) || !Finite(section.B)
                || section.H <= 0 || section.B <= 0) return false;
            double h = section.H, b = section.B, tw = section.Tw, tf = section.Tf > 0 ? section.Tf : tw;
            double x = h / 2, y = b / 2;
            // Four corners are genuinely present in these profiles, not just in their bounding box.
            switch (section.Shape)
            {
                case SectionShapeType.RoundBar:
                case SectionShapeType.PipeTube:
                    if (h < 6 || (section.Shape == SectionShapeType.PipeTube &&
                         (!Finite(tw) || tw < 1 || x - tw <= 1.5))) return false;
                    max = x * Math.Sqrt(qx*qx + qy*qy); min = -max; return Finite(max);
                case SectionShapeType.SquareTube:
                case SectionShapeType.SquareBar:
                    b = h; y = x;
                    goto case SectionShapeType.RectTube;
                case SectionShapeType.RectTube:
                case SectionShapeType.WeldedBox:
                case SectionShapeType.FlatBar:
                    if (h < 4 || b < 4) return false;
                    if (section.Shape != SectionShapeType.FlatBar && section.Shape != SectionShapeType.SquareBar &&
                        (!Finite(tw) || !Finite(tf) || tw < 1 || tf <= 0.5 || h-2*tf <= 3 || b-2*tw <= 3)) return false;
                    max = Math.Abs(qx)*x+Math.Abs(qy)*y; min = -max; return Finite(max);
            }
            // Do not silently use the kernel's small-section thickness/dimension clamps.
            if (h < 6 || b < 4 || !Finite(tw) || !Finite(tf) || tw < 1 || tf < 1 ||
                tw > Math.Min(h,b)*.42 || tf > h*.42) return false;
            // Evaluate only actual extreme vertices of the native straight extruded polygon.
            double[] values;
            switch(section.Shape)
            {
                case SectionShapeType.HBeam:
                case SectionShapeType.IBeam:
                case SectionShapeType.WeldedHBeam:
                case SectionShapeType.Channel:
                case SectionShapeType.ColdFormedU:
                    max = Math.Abs(qx)*x+Math.Abs(qy)*y; min = -max; return Finite(max);
                case SectionShapeType.Angle:
                case SectionShapeType.UnequalAngle:
                    values = new[]{-qx*x-qy*y, qx*x-qy*y, qx*x+qy*(-y+tw),
                        qx*(-x+tw)+qy*y, -qx*x+qy*y};
                    break;
                case SectionShapeType.TBeam:
                case SectionShapeType.WeldedTBeam:
                    values = new[]{qx*x-qy*y,qx*x+qy*y,qx*(x-tf)-qy*y,qx*(x-tf)+qy*y,
                        -qx*x-qy*tw/2,-qx*x+qy*tw/2};
                    break;
                case SectionShapeType.WeldedHBeamUnequal:
                    double b2=section.B2>0?section.B2:b, tf2=section.Tf2>0?section.Tf2:tf;
                    if (!Finite(b2)||!Finite(tf2)||b2<10||tf2<1||tf2>h*.42||tw>=.8*Math.Min(b,b2)) return false;
                    double y2=b2/2;
                    values = new[]{-qx*x-qy*y2,-qx*x+qy*y2,qx*(-x+tf2)-qy*y2,qx*(-x+tf2)+qy*y2,
                        qx*x-qy*y,qx*x+qy*y,qx*(x-tf)-qy*y,qx*(x-tf)+qy*y};
                    break;
                default:return false;
            }
            min=max=values[0];
            foreach(double v in values){min=Math.Min(min,v);max=Math.Max(max,v);}
            return Finite(min)&&Finite(max);
        }

        // Actual sharp-corner modeled area, not handbook area (which may include fillets).
        // Used to detect kernel fallback, failed hollow subtraction or wrong stock.
        internal static bool TryModelArea(SectionProfile section, out double area)
        {
            area=0;
            if (!TrySupport(section,0,0,out _,out _)) return false;
            double h=section.H,b=section.B,tw=section.Tw,tf=section.Tf>0?section.Tf:tw;
            switch(section.Shape)
            {
                case SectionShapeType.RoundBar: area=Math.PI*h*h/4; break;
                case SectionShapeType.PipeTube: area=Math.PI*tw*(h-tw); break;
                case SectionShapeType.SquareBar: area=h*h; break;
                case SectionShapeType.FlatBar: area=h*b; break;
                case SectionShapeType.SquareTube: b=h; goto case SectionShapeType.RectTube;
                case SectionShapeType.RectTube:
                case SectionShapeType.WeldedBox: area=h*b-(h-2*tf)*(b-2*tw); break;
                case SectionShapeType.Angle:
                case SectionShapeType.UnequalAngle: area=tw*(h+b-tw); break;
                case SectionShapeType.TBeam:
                case SectionShapeType.WeldedTBeam: area=b*tf+(h-tf)*tw; break;
                case SectionShapeType.WeldedHBeamUnequal:
                    double b2=section.B2>0?section.B2:b,tf2=section.Tf2>0?section.Tf2:tf;
                    area=b*tf+b2*tf2+(h-tf-tf2)*tw;break;
                default:area=2*b*tf+(h-2*tf)*tw;break;
            }
            return Finite(area)&&area>0;
        }

        public static bool TryPlan(SectionProfile section, double length,
            double startYaw, double startPitch, double endYaw, double endPitch,
            out double[] slopes, out double[] shifts)
        {
            slopes = new double[4]; shifts = new double[2];
            if (!Finite(length) || length <= 0) return false;
            var angles = new[] { startYaw, startPitch, endYaw, endPitch };
            for (int i=0; i<angles.Length; i++)
            {
                if (!Finite(angles[i]) || Math.Abs(angles[i]) > 60) return false;
                slopes[i] = Math.Tan(angles[i] * Math.PI / 180.0);
            }
            double discarded=0;
            for (int i=0;i<2;i++)
            {
                double qx=slopes[2*i+1], qy=slopes[2*i];
                if (!TrySupport(section,qx,qy,out double min,out double max)) return false;
                shifts[i] = max;
                double depth=max-min;
                // Native cutter's discard floor is measured normal to the plane.
                if (depth>0 && depth/Math.Sqrt(1+qx*qx+qy*qy)<1.0) return false;
                discarded+=depth;
            }
            return discarded < length;
        }
        private static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);
    }
}
