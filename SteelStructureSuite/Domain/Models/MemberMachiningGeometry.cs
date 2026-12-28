using System;
using System.Collections.Generic;
using System.Globalization;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Validated bore/slot on a named actual stock leaf. Face coordinates:
    /// station along local Z, transverse offset along local H (Y-normal leaf)
    /// or local B (X-normal leaf). No other face is drilled implicitly.</summary>
    internal sealed class MemberMachiningFeature
    {
        public string Face { get; set; }
        public bool NormalAlongX { get; set; }
        public double NormalCenter { get; set; }
        public double Thickness { get; set; }
        public double Station { get; set; }
        public double Offset { get; set; }
        public double Diameter { get; set; }
        public double TotalLength { get; set; }
        public double AngleDeg { get; set; }
        public double RemovedVolume => (Math.PI*Diameter*Diameter/4+(TotalLength-Diameter)*Diameter)*Thickness;
        public double HalfCenterline => (TotalLength-Diameter)/2;
    }

    internal static class MemberMachiningGeometry
    {
        internal const int MaxFeatures=128;
        internal const int MaxTextLength=16384;
        // Minimum geometric clearance only; not an engineering edge-distance rule.
        internal const double Clearance=.05;

        private static bool Number(string raw,out double v)
            => double.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out v)
                && !double.IsNaN(v)&&!double.IsInfinity(v)&&Math.Abs(v)<=1000000;

        internal static bool TryPlan(string raw, SectionProfile section,double length,
            double startYaw,double startPitch,double endYaw,double endPitch,
            out List<MemberMachiningFeature> features,out string error)
        {
            features=new List<MemberMachiningFeature>();error="";
            if (string.IsNullOrWhiteSpace(raw)) return true;
            if(raw.Length>MaxTextLength||section==null||!MemberEndCutGeometry.TryPlan(section,length,startYaw,startPitch,endYaw,endPitch,out var slopes,out _))
            {error="无效加工内容、型钢或端切。";return false;}
            MemberEndCutGeometry.TrySupport(section,slopes[1],slopes[0],out double smin,out double smax);
            MemberEndCutGeometry.TrySupport(section,slopes[3],slopes[2],out double emin,out double emax);
            double startDepth=smax-smin,endDepth=emax-emin;
            var tokens=raw.Split(';');
            if(tokens.Length>MaxFeatures){error="加工特征数量超过128。";return false;}
            foreach(var token in tokens)
            {
                var a=token.Split(',');
                bool hole=a.Length==5&&a[0]=="H",slot=a.Length==7&&a[0]=="S";
                if(!hole&&!slot){error="加工格式必须为 H,Face,Station,Offset,Diameter 或 S,Face,Station,Offset,Width,Length,AngleDeg。";return false;}
                if(!Number(a[2],out double station)||!Number(a[3],out double offset)||!Number(a[4],out double diameter)||diameter<.1)
                {error="孔位或直径无效。";return false;}
                double total=diameter,angle=0;
                if(slot&&(!Number(a[5],out total)||!Number(a[6],out angle)||total<=diameter||Math.Abs(angle)>360))
                {error="长圆孔总长必须大于孔宽、角度为 ±360°。";return false;}
                if(!TryFace(section,a[1],out bool normalX,out double center,out double thickness,out double lo,out double hi,out double forbiddenLo,out double forbiddenHi))
                {error="截面没有指定的可加工真实叶片。";return false;}
                var f=new MemberMachiningFeature{Face=a[1],NormalAlongX=normalX,NormalCenter=center,Thickness=thickness,
                    Station=station,Offset=offset,Diameter=diameter,TotalLength=total,AngleDeg=angle};
                var theta=angle*Math.PI/180;
                double radius=diameter/2,sz=Math.Abs(Math.Cos(theta))*f.HalfCenterline+radius,so=Math.Abs(Math.Sin(theta))*f.HalfCenterline+radius;
                if(station-sz<=startDepth+Clearance||station+sz>=length-endDepth-Clearance ||
                    offset-so<=lo+Clearance||offset+so>=hi-Clearance ||
                    (forbiddenLo<forbiddenHi&&offset-so<=forbiddenHi+Clearance&&offset+so>=forbiddenLo-Clearance))
                {error="孔/槽超出实际叶片、穿越腹板/翼缘交界或与端切相交。";return false;}
                foreach(var other in features)
                {
                    if(f.Face!=other.Face)continue;
                    Endpoints(f,out var p,out var q);Endpoints(other,out var r,out var s);
                    if(SegmentDistance(p,q,r,s)<=radius+other.Diameter/2+Clearance)
                    {error="同叶片孔槽相交或过于接近。";return false;}
                }
                features.Add(f);
            }
            return true;
        }

        private static bool TryFace(SectionProfile s,string face,out bool normalX,out double center,out double t,
            out double lo,out double hi,out double forbiddenLo,out double forbiddenHi)
        {
            normalX=false;center=t=lo=hi=forbiddenLo=forbiddenHi=0;
            double h=s.H/2,b=s.B/2,tw=s.Tw,tf=s.Tf>0?s.Tf:tw,tf2=s.Tf2>0?s.Tf2:tf,b2=s.B2>0?s.B2/2:b;
            bool angle=s.Shape==SectionShapeType.Angle||s.Shape==SectionShapeType.UnequalAngle;
            bool tee=s.Shape==SectionShapeType.TBeam||s.Shape==SectionShapeType.WeldedTBeam;
            bool channel=s.Shape==SectionShapeType.Channel||s.Shape==SectionShapeType.ColdFormedU;
            bool unequal=s.Shape==SectionShapeType.WeldedHBeamUnequal;
            bool i=s.Shape==SectionShapeType.HBeam||s.Shape==SectionShapeType.IBeam||s.Shape==SectionShapeType.WeldedHBeam||unequal;
            if(angle)
            {
                if(face=="LegH"){center=-b+tw/2;t=tw;lo=-h+tw;hi=h;return true;}
                if(face=="LegB"){normalX=true;center=-h+tw/2;t=tw;lo=-b+tw;hi=b;return true;}
                return false;
            }
            if(!tee&&!channel&&!i)return false;
            if(face=="Web")
            {
                center=channel?-b+tw/2:0;t=tw;lo=tee?-h:-h+(unequal?tf2:tf);hi=h-tf;return true;
            }
            if(face=="FlangeTop" || (face=="FlangeBottom"&&!tee))
            {
                normalX=true;
                bool top=face=="FlangeTop";
                t=!top&&unequal?tf2:tf;
                center=top?h-t/2:-h+t/2;
                double width=!top&&unequal?b2:b;
                lo=channel?-b+tw:-width;hi=width;
                if(!channel){forbiddenLo=-tw/2;forbiddenHi=tw/2;}
                return true;
            }
            return false;
        }

        private static void Endpoints(MemberMachiningFeature f,out double[] a,out double[] b)
        {
            double angle=f.AngleDeg*Math.PI/180,x=Math.Cos(angle)*f.HalfCenterline,y=Math.Sin(angle)*f.HalfCenterline;
            a=new[]{f.Station-x,f.Offset-y};b=new[]{f.Station+x,f.Offset+y};
        }
        private static double PointSegment(double[] p,double[] a,double[] b)
        {
            double x=b[0]-a[0],y=b[1]-a[1],n=x*x+y*y;
            double t=n<1e-20?0:Math.Max(0,Math.Min(1,((p[0]-a[0])*x+(p[1]-a[1])*y)/n));
            double dx=p[0]-a[0]-t*x,dy=p[1]-a[1]-t*y;
            return Math.Sqrt(dx*dx+dy*dy);
        }
        private static double SegmentDistance(double[] a,double[] b,double[] c,double[] d)
        {
            double Cr(double[] p,double[] q,double[] r)=>(q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0]);
            if(Cr(a,b,c)*Cr(a,b,d)<0&&Cr(c,d,a)*Cr(c,d,b)<0)return 0;
            return Math.Min(Math.Min(PointSegment(a,c,d),PointSegment(b,c,d)),
                Math.Min(PointSegment(c,a,b),PointSegment(d,a,b)));
        }
    }
}
