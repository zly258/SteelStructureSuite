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
            if(section.HasRoundedTube)
            {
                try{max=RoundedTubeProfile.Create(section).Support(qx,qy);}catch(ArgumentException){return false;}
                min=-max;return Finite(max);
            }
            if(section.HasRoundedColdFormedProfile)
            {
                try{TaperedChannelProfile.Create(section);}catch(ArgumentException){return false;}
                return qx==0&&qy==0;
            }
            if(section.HasTaperedChannel)
            {
                try{TaperedChannelProfile.Create(section);}catch(ArgumentException){return false;}
                max=Math.Abs(qx)*x+Math.Abs(qy)*y;min=-max;return Finite(max);
            }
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
            if(section.HasRoundedTube){area=RoundedTubeProfile.Create(section).AreaMm2;return Finite(area)&&area>0;}
            if(section.HasTaperedChannel){area=TaperedChannelProfile.Create(section).AreaMm2;return Finite(area)&&area>0;}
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
            return TryPlanWithAllowance(section,length,startYaw,startPitch,endYaw,endPitch,out slopes,out shifts,out _);
        }

        // For verified centrally symmetric prismatic tubes/bars, a shallow
        // but non-degenerate finish cut may use temporary axial stock allowance.
        // The original end plane is NOT moved and the nominal length stays fixed.
        // Tapered, asymmetric and unknown shapes retain their original rejection.
        internal static bool SupportsShallowAllowance(SectionProfile section)
        {
            if(section==null || (section.HasTaperedChannel&&!section.HasParallelRolledRootFillets) || section.B2!=0 || section.Tf2!=0 || section.Lip!=0 || section.Gap!=0)return false;
            switch(section.Shape)
            {
                case SectionShapeType.RectTube: case SectionShapeType.SquareTube:
                case SectionShapeType.WeldedBox: case SectionShapeType.PipeTube:
                case SectionShapeType.RoundBar: case SectionShapeType.SquareBar:
                case SectionShapeType.FlatBar:
                case SectionShapeType.HBeam: case SectionShapeType.IBeam: case SectionShapeType.WeldedHBeam: return true;
                default: return false;
            }
        }

        internal static bool TryPlanWithAllowance(SectionProfile section,double length,
            double startYaw,double startPitch,double endYaw,double endPitch,
            out double[] slopes,out double[] shifts,out double[] allowance)
        {
            slopes = new double[4]; shifts = new double[2]; allowance = new double[2];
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
                double norm=Math.Sqrt(1+qx*qx+qy*qy),normalDepth=depth/norm;
                if(depth>0 && normalDepth<1.0)
                {
                    if(!SupportsShallowAllowance(section)||normalDepth<.001||Math.Abs(min+max)>1e-7)return false;
                    // Extra blank on this end; its closest face is at least
                    // two millimetres outside the original support-plane.
                    allowance[i]=2.0*norm;
                    if((depth+allowance[i])/norm<2.0)return false;
                }
                discarded+=depth;
            }
            return discarded < length;
        }
        // Linear-radius, radial-wall circular tube. Length is the uncut axial
        // stock length; the inscribed plane uses each stock end's actual radius.
        // Both angles may be specified at a given end, independently of the other.
        internal static bool TryPlanTaperedPipe(SectionProfile sec,double length,double endDia,
            double sy,double sp,double ey,double ep,out double[] slopes,out double[] shifts,out double volume)
        {
            slopes=new double[4];shifts=new double[2];volume=0;
            if(sec==null||sec.Shape!=SectionShapeType.PipeTube||!Finite(length)||length<1||length>Math.Sqrt(2)*1000000||
                !Finite(sec.H)||!Finite(sec.B)||Math.Abs(sec.H-sec.B)>1e-6||
                !Finite(sec.Tw)||sec.Tw<1||!Finite(endDia)||endDia>100000||sec.H>100000||
                Math.Min(sec.H,endDia)/2-sec.Tw<=1.5)return false;
            double r0=sec.H/2,r1=endDia/2,k=(r1-r0)/length;
            var angles=new[]{sy,sp,ey,ep};
            for(int i=0;i<4;i++)
            {
                if(!Finite(angles[i])||Math.Abs(angles[i])>60)return false;
                slopes[i]=Math.Tan(angles[i]*Math.PI/180);
            }
            double discard=0;
            for(int i=0;i<2;i++)
            {
                double q=Math.Sqrt(slopes[2*i]*slopes[2*i]+slopes[2*i+1]*slopes[2*i+1]);
                double endR=i==0?r0:r1,endK=i==0?k:-k;
                if(q*Math.Abs(endK)>=1)return false;
                shifts[i]=q*endR;
                double depth=2*q*endR/(1-q*endK);
                if(depth>0&&depth/Math.Sqrt(1+q*q)<1)return false;
                discard+=depth;
            }
            volume=Math.PI*length*sec.Tw*(r0+r1-sec.Tw);
            return discard<length&&Finite(volume)&&volume>0;
        }
        // Independent continuous disk-segment integral. The cut plane support
        // shifts use the outer end radius. Integrate actual hollow cross sections
        // rather than infer removal from an AABB or simply checking "volume fell".
        internal static double TaperedEndRemovedVolume(double endRadius,double radialWall,double inwardSlope,double q)
        {
            if(q==0)return 0;
            double shift=q*endRadius,outerDepth=2*shift/(1-q*inwardSlope);
            double innerRadius=endRadius-radialWall;
            double innerFull=q*radialWall/(1+q*inwardSlope);
            double innerEmpty=q*(endRadius+innerRadius)/(1-q*inwardSlope);
            double diskBelow(double r,double a)
            {
                if(a>=r)return Math.PI*r*r;
                if(a<=-r)return 0;
                double v=Math.Max(-1,Math.Min(1,a/r));
                return r*r*(Math.Acos(-v)+v*Math.Sqrt(Math.Max(0,1-v*v)));
            }
            double slice(double z)
            {
                double a=(shift-z)/q,r=endRadius+inwardSlope*z;
                return Math.Max(0,diskBelow(r,a)-diskBelow(r-radialWall,a));
            }
            // Break at each inner circular segment transition; the square-root
            // endpoint behaviour converges deterministically with adaptive Simpson.
            double simpson(double a,double b,double fa,double fm,double fb)=>(b-a)*(fa+4*fm+fb)/6;
            double integral(double a,double b,double fa,double fm,double fb,double old,double tol,int depth)
            {
                double mid=(a+b)/2,f1=slice((a+mid)/2),f2=slice((mid+b)/2);
                double left=simpson(a,mid,fa,f1,fm),right=simpson(mid,b,fm,f2,fb),delta=left+right-old;
                if(Math.Abs(delta)<=15*tol)return left+right+delta/15;
                if(depth==0)throw new InvalidOperationException("圆锥管端切体积积分未收敛。");
                return integral(a,mid,fa,f1,fm,left,tol/2,depth-1)+integral(mid,b,fm,f2,fb,right,tol/2,depth-1);
            }
            double total=0,tolAbs=Math.Max(1e-5,Math.PI*radialWall*(2*endRadius-radialWall)*outerDepth*1e-10);
            var breaks=new[]{0d,innerFull,innerEmpty,outerDepth};
            for(int i=0;i<3;i++)
            {
                double a=breaks[i],b=breaks[i+1];if(b<=a)continue;
                double fa=slice(a),fm=slice((a+b)/2),fb=slice(b);
                total+=integral(a,b,fa,fm,fb,simpson(a,b,fa,fm,fb),tolAbs/3,32);
            }
            return total;
        }
        internal static bool TryTaperedPipeBill(SectionProfile sec,double length,double endDia,
            out double grossKg,out double kgPerM,out double outsideAreaM2)
        {
            grossKg=kgPerM=outsideAreaM2=0;
            if(!TryPlanTaperedPipe(sec,length,endDia,0,0,0,0,out _,out _,out double v))return false;
            double r0=sec.H/2,r1=endDia/2;
            grossKg=v*7.85e-6;kgPerM=v/length*.00785;
            outsideAreaM2=Math.PI*(r0+r1)*Math.Sqrt(length*length+(r1-r0)*(r1-r0))*1e-6;
            return Finite(grossKg)&&Finite(kgPerM)&&Finite(outsideAreaM2);
        }
        private static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);
    }
}
