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
        public string Kind { get; set; }
        public string Face { get; set; }
        public bool NormalAlongX { get; set; }
        public double NormalCenter { get; set; }
        public double Thickness { get; set; }
        public double Station { get; set; }
        public double Offset { get; set; }
        public double Diameter { get; set; }
        public double TotalLength { get; set; }
        public double AngleDeg { get; set; }
        public bool IsRectangle => Kind=="N"||Kind=="R";
        public double ClippedArea { get; set; }
        public bool IsFishmouth => Kind=="F";
        public double[] CutterCenter { get; set; }
        public double[] CutterAxis { get; set; }
        public double CutterLength { get; set; }
        public double FishmouthVolume { get; set; }
        public double RemovedVolume => IsFishmouth?FishmouthVolume:(IsRectangle?ClippedArea:Math.PI*Diameter*Diameter/4+(TotalLength-Diameter)*Diameter)*Thickness;
        public double HalfCenterline => (TotalLength-Diameter)/2;
        public double AxialHalfExtent => IsRectangle?TotalLength/2:Math.Abs(Math.Cos(AngleDeg*Math.PI/180))*HalfCenterline+Diameter/2;
        public double TransverseHalfExtent => IsRectangle?Diameter/2:Math.Abs(Math.Sin(AngleDeg*Math.PI/180))*HalfCenterline+Diameter/2;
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
            if(Array.Exists(tokens,t=>t.StartsWith("F,",StringComparison.Ordinal)))
                return TryFishmouth(tokens,section,length,slopes,out features,out error);
            if(tokens.Length>MaxFeatures){error="加工特征数量超过128。";return false;}
            foreach(var token in tokens)
            {
                var a=token.Split(',');
                bool hole=a.Length==5&&a[0]=="H",slot=a.Length==7&&a[0]=="S",
                    rect=a.Length==6&&(a[0]=="N"||a[0]=="R"),notch=rect&&a[0]=="N";
                if(!hole&&!slot&&!rect)
                {error="加工格式必须为 H,Face,Station,Offset,Diameter；S,Face,Station,Offset,Width,Length,AngleDeg；R/N,Face,Station,Offset,Width,AxialLength。";return false;}
                if(!Number(a[2],out double station)||!Number(a[3],out double offset)||!Number(a[4],out double diameter)||diameter<.1)
                {error="加工位置或宽度无效。";return false;}
                double total=diameter,angle=0;
                if(slot&&(!Number(a[5],out total)||!Number(a[6],out angle)||total<=diameter||Math.Abs(angle)>360))
                {error="长圆孔总长必须大于孔宽、角度为 ±360°。";return false;}
                if(rect&&(!Number(a[5],out total)||total<.1))
                {error="矩形加工轴向长度无效。";return false;}
                bool normalX; double center,thickness,lo,hi,forbiddenLo=0,forbiddenHi=0,toolDepth=0;
                if(section.HasTaperedChannel&&!section.HasParallelRolledRootFillets&&a[1].StartsWith("Flange",StringComparison.Ordinal))
                {
                    normalX=true;
                    if(!hole||!TryTaperedFlangeHole(section,a[1],offset,diameter,out center,out thickness,out lo,out hi,out toolDepth))
                    {error="变厚翼缘仅支持完全位于真实圆角切点之间的法向圆孔。";return false;}
                }
                else if(!TryFace(section,a[1],out normalX,out center,out thickness,out lo,out hi,out forbiddenLo,out forbiddenHi))
                {error="截面没有指定的可加工真实叶片。";return false;}
                var f=new MemberMachiningFeature{Kind=a[0],Face=a[1],NormalAlongX=normalX,NormalCenter=center,Thickness=thickness,
                    Station=station,Offset=offset,Diameter=diameter,TotalLength=total,AngleDeg=angle,CutterLength=toolDepth};
                double radius=diameter/2,sz=f.AxialHalfExtent,so=f.TransverseHalfExtent;
                double zs=station-sz,ze=station+sz,os=offset-so,oe=offset+so;
                if(notch)
                {
                    if(section.HasTaperedChannel&&!section.HasParallelRolledRootFillets){error="斜翼缘截面仅允许在实际恒厚腹板内加工封闭孔槽。";return false;}
                    // Only a physical free edge may be crossed. The web/flange junction
                    // is not a free edge and cannot be machined by a leaf-local cutter.
                    bool lowerFree=(a[1]=="Web"&&(section.Shape==SectionShapeType.TBeam||section.Shape==SectionShapeType.WeldedTBeam))||
                        (a[1].StartsWith("Flange",StringComparison.Ordinal)&&section.Shape!=SectionShapeType.Channel&&section.Shape!=SectionShapeType.ColdFormedU);
                    bool upperFree=a[1]!="Web";
                    bool openStart=zs<=0,openEnd=ze>=length,openLow=os<=lo,openHigh=oe>=hi;
                    if(!(openStart||openEnd||openLow||openHigh)||
                        (openStart?startDepth>0:zs<=startDepth+Clearance)||
                        (openEnd?endDepth>0:ze>=length-endDepth-Clearance)||
                        (openLow?!lowerFree:os<=lo+Clearance)||(openHigh?!upperFree:oe>=hi-Clearance)||
                        (openStart&&openEnd)||(openLow&&openHigh)||
                        (forbiddenLo<forbiddenHi&&os<=forbiddenHi+Clearance&&oe>=forbiddenLo-Clearance))
                    {error="缺口必须打开真实自由边且不得跨接合边、贯断叶片或与斜切相交。";return false;}
                    double actualZ=Math.Min(length,ze)-Math.Max(0,zs),actualO=Math.Min(hi,oe)-Math.Max(lo,os);
                    if(actualZ<.1||actualO<.1){error="缺口未实际切入材料。";return false;}
                    f.ClippedArea=actualZ*actualO;
                }
                else
                {
                    // A mitre retains different axial lengths on opposite leaves.  Test the
                    // conservative box of this leaf-local cutter against the actual retained planes.
                    double extent=(toolDepth>0?toolDepth:thickness)/2;
                    double xlo=normalX?center-extent:os, xhi=normalX?center+extent:oe;
                    double ylo=normalX?os:center-extent, yhi=normalX?oe:center+extent;
                    double smargin=zs+Math.Min(slopes[1]*xlo,slopes[1]*xhi)+Math.Min(slopes[0]*ylo,slopes[0]*yhi)-smax;
                    double emargin=length-ze+Math.Min(slopes[3]*xlo,slopes[3]*xhi)+Math.Min(slopes[2]*ylo,slopes[2]*yhi)-emax;
                    if(smargin<=Clearance||emargin<=Clearance ||
                        os<=lo+Clearance||oe>=hi-Clearance ||
                        (forbiddenLo<forbiddenHi&&os<=forbiddenHi+Clearance&&oe>=forbiddenLo-Clearance))
                    {error="孔/槽超出实际叶片、穿越腹板/翼缘交界或与端切相交。";return false;}
                    if(rect)f.ClippedArea=total*diameter;
                }
                foreach(var other in features)
                {
                    if(f.Face!=other.Face)continue;
                    if(f.IsRectangle||other.IsRectangle)
                    {
                        // Conservative projected envelopes prevent intersecting cutters;
                        // capsule-capsule uses exact segment distance below.
                        if(Math.Abs(f.Station-other.Station)<=f.AxialHalfExtent+other.AxialHalfExtent+Clearance&&
                           Math.Abs(f.Offset-other.Offset)<=f.TransverseHalfExtent+other.TransverseHalfExtent+Clearance)
                        {error="同叶片矩形加工与其他加工区域重叠。";return false;}
                    }
                    else
                    {
                        Endpoints(f,out var p,out var q);Endpoints(other,out var r,out var s);
                        if(SegmentDistance(p,q,r,s)<=radius+other.Diameter/2+Clearance)
                        {error="同叶片孔槽相交或过于接近。";return false;}
                    }
                }
                features.Add(f);
            }
            return true;
        }

        // Explicit infinite host cylinder, finite tool covering branch stock;
        // whole terminal disk inside cylinder gives each axial ray one exit.
        private static bool TryFishmouth(string[] records,SectionProfile section,double length,double[] slopes,
            out List<MemberMachiningFeature> features,out string error)
        {
            features=new List<MemberMachiningFeature>();
            error="F 相贯加工仅支持独立等径圆形空心管，两端每端最多一条；禁止混用其他孔槽；仅允许一条 F 与相反端独立斜切。";
            if(section.Shape!=SectionShapeType.PipeTube||section.H!=section.B||records.Length>2||
               (Array.Exists(slopes,v=>v!=0)&&records.Length!=1))return false;
            double r=section.H/2,inner=r-section.Tw;
            if(!(section.Tw>=1&&inner>1.5&&r<=500000))return false;
            double totalExtent=0;
            if(Array.Exists(slopes,v=>v!=0))
            {
                for(int i=0;i<4;i+=2){if(!MemberEndCutGeometry.TrySupport(section,slopes[i+1],slopes[i],out double l,out double h))return false;totalExtent+=h-l;}
            }
            var ends=new HashSet<string>();
            foreach(string record in records)
            {
                string[] a=record.Split(',');
                error="相贯格式 F,Start/End,主圆管外径,支管局部轴线上一点X,Y,Z,轴向量dX,dY,dZ。";
                if(a.Length!=9||a[0]!="F"||(a[1]!="Start"&&a[1]!="End")||!ends.Add(a[1]))return false;
                var values=new double[7];
                for(int i=0;i<7;i++)if(!Number(a[i+2],out values[i]))return false;
                double R=values[0]/2,cx=values[1],cy=values[2],cz=values[3];
                double dx=values[4],dy=values[5],dz=values[6];
                double dn=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                if(dn<=1e-9)return false;
                dx/=dn;dy/=dn;dz/=dn;
                double sin2=dx*dx+dy*dy;
                error="主、支管轴线过于平行，或主外径/支管端面接入不合法；整端面必须被主圆管外径严格包住。";
                if(sin2<.01)return false;
                bool atStart=a[1]=="Start";double z0=atStart?0:length,sign=atStart?1:-1;
                if(slopes[atStart?0:2]!=0||slopes[atStart?1:3]!=0){error="F 相贯端不可再普通斜切，仅可斜切相反端。";return false;}
                double px=-cx,py=-cy,pz=z0-cz,proj=px*dx+py*dy+pz*dz;
                double distance=Math.Sqrt(Math.Pow(px-proj*dx,2)+Math.Pow(py-proj*dy,2)+Math.Pow(pz-proj*dz,2));
                // Exact limiting case for equal-OD, intersecting centered axes
                // joints: terminal rim tangent points, no interior offset. Oblique Steinmetz volume scales by 1/sin(angle).
                bool equalCentered=Math.Abs(R-r)<=1e-9&&distance<=1e-9;
                if(!equalCentered&&(!(R>r+Clearance)||!(distance+r<R-Clearance)))return false;
                totalExtent+=(R+distance+r)/Math.Sqrt(sin2);
                error="相贯切除端区重叠或会切去整个毛坯，保留原实体。";
                if(totalExtent>=length-Clearance)return false;
                // Integrate axial exit depth over original annulus; converge
                // at two independently sampled angular/radial resolutions.
                double Integrate(int nr,int nt)
                {
                    double sum=0,dr=(r-inner)/nr,da=2*Math.PI/nt;
                    for(int i=0;i<=nr;i++)
                    {
                        double rr=inner+i*dr,w=i==0||i==nr?1:i%2==0?2:4,circ=0;
                        for(int j=0;j<nt;j++)
                        {
                            double angle=(j+.5)*da,ux=rr*Math.Cos(angle)-cx,uy=rr*Math.Sin(angle)-cy,uz=z0-cz;
                            double dot=ux*dx+uy*dy+uz*dz,b=sign*(uz-dot*dz);
                            // Use perpendicular components to avoid subtractive cancellation.
                            double c=Math.Pow(ux-dot*dx,2)+Math.Pow(uy-dot*dy,2)+Math.Pow(uz-dot*dz,2)-R*R;
                            circ+=(-b+Math.Sqrt(b*b-sin2*c))/sin2;
                        }
                        sum+=w*rr*circ*da;
                    }
                    return sum*dr/3;
                }
                // At equal OD the 2-D integrand derivative is singular at the
                // terminal tangency. Integrate the mathematically equivalent
                // smooth one-dimensional annular section instead.
                double EqualVolume(int n)
                {
                    double step=(Math.PI/2)/n,sum=0;
                    for(int j=0;j<=n;j++)
                    {
                        double t=j*step,c=Math.Cos(t),ss=Math.Sin(t);
                        double v=c*c*Math.Sqrt(r*r-inner*inner*ss*ss);
                        sum+=(j==0||j==n?1:j%2==0?2:4)*v;
                    }
                    return (8*r*r*r/3-4*inner*inner*sum*step/3)/Math.Sqrt(sin2);
                }
                double coarse=equalCentered?EqualVolume(128):Integrate(16,128);
                double volume=equalCentered?EqualVolume(256):Integrate(32,256);
                error="相贯切除量积分未收敛，拒绝不确定几何。";
                if(double.IsNaN(volume)||double.IsInfinity(volume)||volume<=.001||
                   Math.Abs(volume-coarse)>Math.Max(.01,volume*1e-6))return false;
                double t0=-cx*dx-cy*dy-cz*dz,t1=t0+length*dz;
                double tmid=(t0+t1)/2,toolLength=Math.Abs(t1-t0)+2*r*Math.Sqrt(sin2)+4;
                features.Add(new MemberMachiningFeature{Kind="F",Face=a[1],Diameter=2*R,
                    CutterAxis=new[]{dx,dy,dz},CutterCenter=new[]{cx+tmid*dx,cy+tmid*dy,cz+tmid*dz},
                    CutterLength=toolLength,FishmouthVolume=volume});
            }
            error="";return true;
        }

        // Keep TryFace conservative for automatic flat-seat through-bolts. The
        // tapered flange circular drill is a separately validated operation.
        private static bool TryTaperedFlangeHole(SectionProfile section,string face,double offset,double diameter,
            out double center,out double thickness,out double lo,out double hi,out double toolDepth)
        {
            center=thickness=lo=hi=toolDepth=0;
            if(section.Shape!=SectionShapeType.Channel||section.HasRoundedTube||
                (face!="FlangeTop"&&face!="FlangeBottom"))return false;
            try
            {
                double sign=face=="FlangeTop"?1:-1,h=section.H/2,r=diameter/2;
                double slope=Math.Tan(section.FlangeSlopeDeg*Math.PI/180);
                TaperedChannelProfile.Edge candidate=null;
                foreach(var edge in TaperedChannelProfile.Create(section).Edges)
                {
                    if(edge.Radius!=0||Math.Min(sign*edge.Start.X,sign*edge.End.X)<=0||
                        Math.Max(sign*edge.Start.X,sign*edge.End.X)>=h-1e-8||Math.Abs(edge.End.Y-edge.Start.Y)<1e-8)continue;
                    if(Math.Abs((edge.End.X-edge.Start.X)/(edge.End.Y-edge.Start.Y)-sign*slope)>1e-9)continue;
                    if(candidate!=null)return false;
                    candidate=edge;
                }
                if(candidate==null)return false;
                lo=Math.Min(candidate.Start.Y,candidate.End.Y);hi=Math.Max(candidate.Start.Y,candidate.End.Y);
                if(offset-r<=lo+Clearance||offset+r>=hi-Clearance)return false;
                double inner=candidate.Start.X+(offset-candidate.Start.Y)*(candidate.End.X-candidate.Start.X)/(candidate.End.Y-candidate.Start.Y);
                thickness=h-sign*inner;center=sign*(h-thickness/2);
                // Symmetry of a disk gives exact average thickness equal to its
                // center thickness. Overshoot both outer and thickest inner face.
                toolDepth=thickness+2*slope*r+.2;
                return thickness>slope*r&&toolDepth<h;
            }
            catch(ArgumentException){return false;}
        }

        internal static bool TryFace(SectionProfile s,string face,out bool normalX,out double center,out double t,
            out double lo,out double hi,out double forbiddenLo,out double forbiddenHi)
        {
            normalX=false;center=t=lo=hi=forbiddenLo=forbiddenHi=0;
            if(s.HasRoundedColdFormedProfile)
            {
                try{TaperedChannelProfile.Create(s);}catch(ArgumentException){return false;}
                if(face!="Web")return false;
                t=s.Tw;center=s.Shape==SectionShapeType.ColdFormedC?-s.B/2+t/2:0;
                lo=-s.H/2+t+s.RootRadiusMm;hi=-lo;return true;
            }
            // Face machining assumes constant thickness and planar attachment faces.
            if(s.HasRoundedTube)return false;
            if(s.HasTaperedChannel&&!s.HasParallelRolledRootFillets)
            {
                if(face!="Web")return false;
                // Exact inner straight web edge terminates at root-fillet tangencies.
                // No flange machining: its thickness varies with lateral position.
                try
                {
                    bool channelStock=s.Shape==SectionShapeType.Channel;
                    double inner=channelStock?-s.B/2+s.Tw:s.Tw/2;
                    var profile=TaperedChannelProfile.Create(s);
                    lo=double.NegativeInfinity;hi=double.PositiveInfinity;
                    foreach(double y in channelStock?new[]{inner}:new[]{-inner,inner})
                    {
                        int matches=0;double tangentLo=0,tangentHi=0;
                        foreach(var e in profile.Edges)
                        {
                            if(e.Radius!=0||Math.Abs(e.Start.Y-y)>1e-8||Math.Abs(e.End.Y-y)>1e-8)continue;
                            if(Math.Abs(e.End.X-e.Start.X)<1e-8)continue;
                            matches++;tangentLo=Math.Min(e.Start.X,e.End.X);tangentHi=Math.Max(e.Start.X,e.End.X);
                        }
                        if(matches!=1)return false;
                        lo=Math.Max(lo,tangentLo);hi=Math.Min(hi,tangentHi);
                    }
                    center=channelStock?-s.B/2+s.Tw/2:0;
                    t=s.Tw;return lo<hi;
                }
                catch(ArgumentException){return false;}
            }
            double root=0;
            if(s.HasParallelRolledRootFillets)
            {
                try{TaperedChannelProfile.Create(s);}catch(ArgumentException){return false;}
                root=s.RootRadiusMm;
            }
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
                center=channel?-b+tw/2:0;t=tw;lo=tee?-h:-h+(unequal?tf2:tf)+root;hi=h-tf-root;return true;
            }
            if(face=="FlangeTop" || (face=="FlangeBottom"&&!tee))
            {
                normalX=true;
                bool top=face=="FlangeTop";
                t=!top&&unequal?tf2:tf;
                center=top?h-t/2:-h+t/2;
                double width=!top&&unequal?b2:b;
                lo=channel?-b+tw+root:-width;hi=width;
                if(!channel){forbiddenLo=-tw/2-root;forbiddenHi=tw/2+root;}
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
