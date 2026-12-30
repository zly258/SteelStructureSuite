// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateCircularTubePathOp:IModelingIrOp
    {
        public string OpId{get;set;}
        public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateCircularTubePath;
        public string SourceNodeId{get;set;}
        public IReadOnlyList<string> DependsOn{get;set;}=new List<string>();
        public DslStructureSpec Source{get;set;}
        public IReadOnlyList<DslCircularTubePath.Segment> Segments{get;set;}
        public double CenterlineLengthMm{get;set;}
        public double VolumeMm3{get;set;}
        public double[][] Bounds{get;set;}
    }
    /// <summary>Analytic planar filleted circular tube, one actual source part.</summary>
    public static class DslCircularTubePath
    {
        public const string Type="CircularTubePath";
        public const double Sag=.002;
        public struct P
        {
            public double X,Y;
            public P(double x,double y){X=x;Y=y;}
            public double Norm=>Math.Sqrt(X*X+Y*Y);
            public P Unit=>Norm>1e-9?this*(1/Norm):throw new ArgumentException("Zero path segment");
            public P Left=>new P(-Y,X);
            public double Dot(P b)=>X*b.X+Y*b.Y;
            public double Cross(P b)=>X*b.Y-Y*b.X;
            public static P operator +(P a,P b)=>new P(a.X+b.X,a.Y+b.Y);
            public static P operator -(P a,P b)=>new P(a.X-b.X,a.Y-b.Y);
            public static P operator *(P a,double b)=>new P(a.X*b,a.Y*b);
        }
        public sealed class Segment
        {
            public bool Arc { get;set; }
            public P A,B,Center;
            public double Radius,Sweep;
            public double Length=>Arc?Math.Abs(Sweep)*Radius:(B-A).Norm;
            public List<(P Point,P Tangent)> Sample(double outer)
            {
                if(!Arc){var u=(B-A).Unit;return new List<(P,P)>{(A,u),(B,u)};}
                int n=Math.Max(2,(int)Math.Ceiling(Math.Abs(Sweep)/(2*Math.Acos(1-Math.Min(Sag,Radius*.5)/(Radius+outer)))));
                if(n>100000)throw new ArgumentException("Circular path tessellation budget exceeded");
                var list=new List<(P,P)>();var radial=(A-Center)*(1/Radius);double turn=Math.Sign(Sweep);
                for(int i=0;i<=n;i++)
                {
                    double q=Sweep*i/n,c=Math.Cos(q),s=Math.Sin(q);
                    var v=new P(radial.X*c-radial.Y*s,radial.X*s+radial.Y*c);
                    list.Add((i==0?A:i==n?B:Center+v*Radius,v.Left*turn));
                }
                return list;
            }
        }
        private static bool Number(double n,double a,double b)=>!double.IsNaN(n)&&!double.IsInfinity(n)&&n>=a&&n<=b;
        private static bool Vec(List<double> a,int n,double limit)=>a!=null&&a.Count==n&&a.All(v=>Number(v,-limit,limit));
        private static double Dot(List<double> a,List<double>b)=>a.Zip(b,(x,y)=>x*y).Sum();
        private static double PointDist(P p,P a,P b)
        {
            var d=b-a;double t=Math.Max(0,Math.Min(1,(p-a).Dot(d)/d.Dot(d)));return (p-a-d*t).Norm;
        }
        private static double SegmentDist(P a,P b,P c,P d)=>
            (b-a).Cross(c-a)*(b-a).Cross(d-a)<0&&(d-c).Cross(a-c)*(d-c).Cross(b-c)<0?0:
            Math.Min(Math.Min(PointDist(a,c,d),PointDist(b,c,d)),Math.Min(PointDist(c,a,b),PointDist(d,a,b)));
        private static double BoxGap(P a,P b,P c,P d)
        {
            double dx=Math.Max(0,Math.Max(Math.Min(a.X,b.X)-Math.Max(c.X,d.X),Math.Min(c.X,d.X)-Math.Max(a.X,b.X)));
            double dy=Math.Max(0,Math.Max(Math.Min(a.Y,b.Y)-Math.Max(c.Y,d.Y),Math.Min(c.Y,d.Y)-Math.Max(a.Y,b.Y)));
            return Math.Sqrt(dx*dx+dy*dy);
        }
        private static CreateCircularTubePathOp PlanHelix(DslStructureSpec node)
        {
            var s=node.CircularTubePath;
            double D=s.OuterDiameterMm,ro=D/2,ri=ro-s.WallThicknessMm,c0=s.StartCapMm.Value,c1=s.EndCapMm.Value;
            double R=s.HelixRadiusMm??0,H=s.HelixRiseMm??0,A=s.HelixSweepDeg??0;
            if(s.Points!=null||s.CornerRadiiMm!=null||!Number(R,ro+.1,1e6)||!Number(H,1,1e6)||!Number(Math.Abs(A),18,1080))
                throw new ArgumentException("Helix requires exclusive explicit radius, positive rise and signed 18..1080deg sweep.");
            double a=A*Math.PI/180,b=H/Math.Abs(a),L=Math.Sqrt(R*R*a*a+H*H);
            // For angular separation below pi squared centreline distance is
            // strictly increasing; remote portions must be separated by Z.
            if(Math.PI*b<=D+.01||R<=ro+.1)
                throw new ArgumentException("Helix close-turn clearance cannot be certified.");
            if(c0+c1>=L||H*(1-(c0+c1)/L)<1||Math.Abs(A)*(1-(c0+c1)/L)<18)
                throw new ArgumentException("Helix cap overlap or insufficient inner run.");
            int n=Math.Max(4,(int)Math.Ceiling(Math.Abs(a)/(2*Math.Acos(1-Sag/(R+ro)))));
            if(n>4095)throw new ArgumentException("Bounded helix centerline sample budget exceeded.");
            var x=s.AxisX;var y=s.AxisY;var z=new[]{x[1]*y[2]-x[2]*y[1],x[2]*y[0]-x[0]*y[2],x[0]*y[1]-x[1]*y[0]};
            var bounds=new[]{new[]{double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity},new[]{double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity}};
            for(int i=0;i<=n;i++)
            {
                double q=(double)i/n,t=a*q,c=Math.Cos(t),sin=Math.Sin(t);
                for(int k=0;k<3;k++)
                {
                    double p=node.Placement.Origin[k]+R*(c*x[k]+sin*y[k])+H*q*z[k];
                    double u=(-R*a*sin*x[k]+R*a*c*y[k]+H*z[k])/L;
                    double d=ro*Math.Sqrt(Math.Max(0,1-u*u));
                    bounds[0][k]=Math.Min(bounds[0][k],p-d);bounds[1][k]=Math.Max(bounds[1][k],p+d);
                }
            }
            return new CreateCircularTubePathOp{OpId="OP-TUBE-PATH-"+node.Id,SourceNodeId=node.Id,Source=node,Segments=new List<Segment>(),CenterlineLengthMm=L,
                VolumeMm3=Math.PI*((ro*ro-ri*ri)*L+ri*ri*(c0+c1)),Bounds=bounds};
        }
        public static CreateCircularTubePathOp Plan(DslStructureSpec node)
        {
            var s=node?.CircularTubePath;var p=node?.Placement;
            if(node==null||node.StructureType!=Type||s==null||p==null||p.Mode!="world"||p.RotationDeg.GetValueOrDefault()!=0||
                !Vec(p.Origin,3,1e8)||
                string.IsNullOrWhiteSpace(s.Role)||string.IsNullOrWhiteSpace(node.Material)||node.DecomposeToMembers==true||
                node.ClippedSteelStock!=null||node.ProfileExtrusion!=null||node.ProfileRevolution!=null||node.SphericalCap!=null||node.EllipsoidalHead!=null||node.SphericalJoint!=null||node.WeldedGratingPanel!=null||
                node.Geometry!=null||node.Sections!=null||node.Options!=null||node.Engineering!=null)
                throw new ArgumentException("Explicit CircularTubePath world plane and source geometry only.");
            var tubeOrtho=DslVectorMath.Orthonormalize(s.AxisX,"circularTubePath.axisX",s.AxisY,"circularTubePath.axisY");
            s.AxisX=tubeOrtho.U;s.AxisY=tubeOrtho.V;
            if(!Number(s.OuterDiameterMm,2,2000)||!Number(s.WallThicknessMm,.1,s.OuterDiameterMm/2-.05)||
                !s.StartCapMm.HasValue||!s.EndCapMm.HasValue||
                !Number(s.StartCapMm.Value,0,s.OuterDiameterMm)||!Number(s.EndCapMm.Value,0,s.OuterDiameterMm))
                throw new ArgumentException("Explicit valid tube diameter, wall, and cap lengths are mandatory.");
            if(s.HelixRadiusMm.HasValue||s.HelixRiseMm.HasValue||s.HelixSweepDeg.HasValue)
                return PlanHelix(node);
            if(s.Points==null||s.Points.Count<2||s.Points.Count>64||s.Points.Any(v=>!Vec(v,2,1e6))||
                s.CornerRadiiMm==null||s.CornerRadiiMm.Count!=s.Points.Count-2)
                throw new ArgumentException("Explicit valid tube diameter, wall, both cap lengths and every inner bend radius are mandatory.");
            double D=s.OuterDiameterMm,ro=D/2,ri=ro-s.WallThicknessMm,c0=s.StartCapMm.Value,c1=s.EndCapMm.Value;
            var v=s.Points.Select(a=>new P(a[0],a[1])).ToArray();
            var dirs=Enumerable.Range(0,v.Length-1).Select(i=>(v[i+1]-v[i]).Unit).ToArray();
            var trims=new double[v.Length];var corners=new List<Segment>();
            for(int i=1;i<v.Length-1;i++)
            {
                double R=s.CornerRadiiMm[i-1];if(!Number(R,ro+.1,1e6))throw new ArgumentException("Bend radius must exceed outer tube radius.");
                var a=dirs[i-1];var b=dirs[i];double theta=Math.Acos(Math.Max(-1,Math.Min(1,a.Dot(b))));
                if(theta<=1e-5||theta>=Math.PI-1e-5)throw new ArgumentException("Collinear/reversing bend vertex.");
                double turn=Math.Sign(a.Cross(b)),t=R*Math.Tan(theta/2);trims[i]=t;
                var pa=v[i]-a*t;var pb=v[i]+b*t;var center=pa+a.Left*(turn*R);
                if(Math.Abs((pb-center).Norm-R)>1e-7)throw new ArgumentException("Bend tangency failure.");
                corners.Add(new Segment{Arc=true,A=pa,B=pb,Center=center,Radius=R,Sweep=turn*theta});
            }
            var seg=new List<Segment>();
            for(int i=0;i<dirs.Length;i++)
            {
                var a=v[i]+dirs[i]*trims[i];var b=v[i+1]-dirs[i]*trims[i+1];
                double remain=(b-a).Dot(dirs[i]),req=dirs.Length==1?c0+c1:i==0?c0:i==dirs.Length-1?c1:D+.02;
                if(remain<=req+.01)throw new ArgumentException("Bend/cap overlap or insufficient genuine straight stock.");
                seg.Add(new Segment{A=a,B=b});if(i<corners.Count)seg.Add(corners[i]);
            }
            var samples=seg.Select(a=>a.Sample(ro)).ToList();
            if(samples.Sum(a=>a.Count)>4096)throw new ArgumentException("Bounded tube path sample budget exceeded.");
            double limit=D+2*Sag+.01;
            for(int i=0;i<seg.Count;i++)for(int j=i+2;j<seg.Count;j++)
            {
                if(j==i+2&&!seg[i].Arc&&!seg[j].Arc)continue;
                var A=samples[i];var B=samples[j];
                var alo=new P(A.Min(q=>q.Point.X),A.Min(q=>q.Point.Y));var ahi=new P(A.Max(q=>q.Point.X),A.Max(q=>q.Point.Y));
                var blo=new P(B.Min(q=>q.Point.X),B.Min(q=>q.Point.Y));var bhi=new P(B.Max(q=>q.Point.X),B.Max(q=>q.Point.Y));
                if(BoxGap(alo,ahi,blo,bhi)>limit)continue;
                for(int a=0;a<A.Count-1;a++)for(int b=0;b<B.Count-1;b++)
                {
                    if(BoxGap(A[a].Point,A[a+1].Point,B[b].Point,B[b+1].Point)>limit)continue;
                    if(SegmentDist(A[a].Point,A[a+1].Point,B[b].Point,B[b+1].Point)<=limit)
                        throw new ArgumentException("Remote swept tube portions overlap or have ambiguous clearance.");
                }
            }
            double length=seg.Sum(a=>a.Length),volume=Math.PI*((ro*ro-ri*ri)*length+ri*ri*(c0+c1));
            var bounds=new[]{new[]{double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity},new[]{double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity}};
            for(int k=0;k<3;k++)foreach(var ss in samples)foreach(var h in ss)
            {
                double point=p.Origin[k]+h.Point.X*s.AxisX[k]+h.Point.Y*s.AxisY[k];
                double tangent=h.Tangent.X*s.AxisX[k]+h.Tangent.Y*s.AxisY[k];
                double support=ro*Math.Sqrt(Math.Max(0,1-tangent*tangent));
                bounds[0][k]=Math.Min(bounds[0][k],point-support);bounds[1][k]=Math.Max(bounds[1][k],point+support);
            }
            return new CreateCircularTubePathOp{OpId="OP-TUBE-PATH-"+node.Id,SourceNodeId=node.Id,Source=node,Segments=seg,CenterlineLengthMm=length,VolumeMm3=volume,Bounds=bounds};
        }
    }
}
