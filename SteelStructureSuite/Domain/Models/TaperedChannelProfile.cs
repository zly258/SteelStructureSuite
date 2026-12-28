using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Analytic tapered-flange channel/I-section or parallel rolled H/I/channel root fillets. Historical class name is retained for source compatibility. H=X, B=Y.</summary>
    public sealed class TaperedChannelProfile
    {
        public struct Point
        {
            public readonly double X, Y;
            public Point(double x, double y) { X=x; Y=y; }
            public static Point operator +(Point a,Point b)=>new Point(a.X+b.X,a.Y+b.Y);
            public static Point operator -(Point a,Point b)=>new Point(a.X-b.X,a.Y-b.Y);
            public static Point operator *(Point a,double f)=>new Point(a.X*f,a.Y*f);
            public double Length=>Math.Sqrt(X*X+Y*Y);
            public Point Unit=>this*(1/Length);
            public double Cross(Point b)=>X*b.Y-Y*b.X;
            public double Dot(Point b)=>X*b.X+Y*b.Y;
        }
        public sealed class Edge
        {
            public Point Start, End, Center;
            public double Radius,Sweep;
            public double Bulge=>Math.Tan(Sweep/4);
            public double Length=>Radius>0?Radius*Math.Abs(Sweep):(End-Start).Length;
            public double TwiceArea=>Start.Cross(End)+Radius*Radius*(Sweep-Math.Sin(Sweep));
        }
        public IReadOnlyList<Edge> Edges { get; }
        public double AreaMm2 { get; }
        public double PerimeterMm { get; }
        private TaperedChannelProfile(List<Edge> edges)
        {
            Edges=edges.AsReadOnly();
            foreach(var e in edges){AreaMm2+=e.TwiceArea/2;PerimeterMm+=e.Length;}
        }
        public static TaperedChannelProfile Create(SectionProfile s)
        {
            if(s.HasRoundedColdFormedProfile)return CreateColdFormed(s);
            bool parallelI=s.HasParallelRolledRootFillets;
            bool symmetricI=s.Shape==SectionShapeType.IBeam||(parallelI&&s.Shape==SectionShapeType.HBeam);
            if((s.Shape!=SectionShapeType.Channel&&!symmetricI)||s.HasRoundedTube) throw new ArgumentException("Explicit flange geometry requires Channel or symmetrical IBeam/HBeam.");
            if(parallelI && (s.B2!=0||s.Tf2!=0||s.Lip!=0||s.Gap!=0))
                throw new ArgumentException("Parallel rolled root fillets require plain H/I or channel sections without unrelated dimensions.");
            foreach(double v in new[]{s.H,s.B,s.Tw,s.Tf,s.RootRadiusMm})
                if(double.IsNaN(v)||double.IsInfinity(v)||v<=0) throw new ArgumentException("All explicit flange dimensions must be finite and positive.");
            double h=s.H/2,b=s.B/2,g=s.FlangeThicknessGaugeMm,t=symmetricI?s.Tw/2:s.Tw;
            double root=s.Tf,toe=s.Tf;
            if(!parallelI)
            {
                foreach(double v in new[]{s.FlangeSlopeDeg,s.ToeRadiusMm,g})
                    if(double.IsNaN(v)||double.IsInfinity(v)||v<=0) throw new ArgumentException("Tapered flange values must be finite and positive.");
                double free=symmetricI?b:s.B;
                if(!(t<g && g<free && s.FlangeSlopeDeg<30)) throw new ArgumentException("Gauge is measured from channel web back or I web center; require web-face < gauge < flange toe and 0 < slope < 30 degrees.");
                double q=Math.Tan(s.FlangeSlopeDeg*Math.PI/180);
                root=s.Tf+(g-t)*q;toe=s.Tf+(g-free)*q;
            }
            else if(t>=(symmetricI?b:s.B)) throw new ArgumentException("Rolled web must be thinner than flange width.");
            if(toe<=0||root>=h) throw new ArgumentException("Flange thickness or clear web invalid.");
            var p=symmetricI?new[]{new Point(-h,-b),new Point(-h+toe,-b),new Point(-h+root,-t),new Point(h-root,-t),
                new Point(h-toe,-b),new Point(h,-b),new Point(h,b),new Point(h-toe,b),new Point(h-root,t),
                new Point(-h+root,t),new Point(-h+toe,b),new Point(-h,b)}
                :new[]{new Point(-h,-b),new Point(h,-b),new Point(h,b),new Point(h-toe,b),
                new Point(h-root,-b+t),new Point(-h+root,-b+t),new Point(-h+toe,b),new Point(-h,b)};
            var radii=symmetricI?new[]{0,s.ToeRadiusMm,s.RootRadiusMm,s.RootRadiusMm,s.ToeRadiusMm,0,0,s.ToeRadiusMm,s.RootRadiusMm,s.RootRadiusMm,s.ToeRadiusMm,0}
                :new[]{0,0,0,s.ToeRadiusMm,s.RootRadiusMm,s.RootRadiusMm,s.ToeRadiusMm,0};
            return CreateFilletedContour(p,radii);
        }

        // Manufacturer outer dimensions D, E, F, L and thickness t. Z:
        // wider/lower flange E=B, upper flange F=B2, centred on web mid-plane.
        // C: equal B flanges, B2=0 and envelope-centred.
        private static TaperedChannelProfile CreateColdFormed(SectionProfile s)
        {
            bool z=s.Shape==SectionShapeType.ColdFormedZ;
            if(s.HasRoundedTube||s.Tf!=s.Tw||s.Tf2!=0||s.Gap!=0||(!z&&s.B2!=0))
                throw new ArgumentException("Rounded cold-formed profile requires one uniform sheet thickness; unequal widths only for Z.");
            foreach(double v in z?new[]{s.H,s.B,s.B2,s.Tw,s.Lip,s.RootRadiusMm}:new[]{s.H,s.B,s.Tw,s.Lip,s.RootRadiusMm})
                if(double.IsNaN(v)||double.IsInfinity(v)||v<=0)throw new ArgumentException("All rounded cold-formed dimensions must be explicit, finite and positive.");
            double x=s.H/2,y=s.B/2,t=s.Tw,l=s.Lip,ri=s.RootRadiusMm,ro=ri+t;
            if(l<=t||2*l>=s.H||t>=s.B||z&&(s.B2<=t||s.B2>s.B))
                throw new ArgumentException("Invalid sheet lip, thickness, or Z wide/narrow ordering.");
            Point[] p;double[] r;
            if(z)
            {
                double lo=-s.B+t/2,hi=s.B2-t/2,f=t/2;
                p=new[]{new Point(-x+l,lo),new Point(-x,lo),new Point(-x,f),new Point(x-t,f),new Point(x-t,hi-t),new Point(x-l,hi-t),
                    new Point(x-l,hi),new Point(x,hi),new Point(x,-f),new Point(-x+t,-f),new Point(-x+t,lo+t),new Point(-x+l,lo+t)};
                r=new[]{0,ro,ro,ri,ri,0,0,ro,ro,ri,ri,0};
                Array.Reverse(p);Array.Reverse(r);
            }
            else
            {
                p=new[]{new Point(-x,-y),new Point(x,-y),new Point(x,y),new Point(x-l,y),new Point(x-l,y-t),
                    new Point(x-t,y-t),new Point(x-t,-y+t),new Point(-x+t,-y+t),new Point(-x+t,y-t),new Point(-x+l,y-t),new Point(-x+l,y),new Point(-x,y)};
                r=new[]{ro,ro,ro,0,0,ri,ri,ri,ri,0,0,ro};
            }
            return CreateFilletedContour(p,r);
        }
        private static TaperedChannelProfile CreateFilletedContour(Point[] p,double[] radii)
        {
            int n=p.Length;
            var arcs=new Edge[n]; var trim=new double[n];
            for(int i=0;i<n;i++)
            {
                double r=radii[i];
                if(r==0){arcs[i]=new Edge{Start=p[i],End=p[i]};continue;}
                Point u=(p[(i+n-1)%n]-p[i]).Unit,v=(p[(i+1)%n]-p[i]).Unit;
                double theta=Math.Acos(Math.Max(-1,Math.Min(1,u.Dot(v))));
                trim[i]=r/Math.Tan(theta/2);
                arcs[i]=new Edge{Start=p[i]+u*trim[i],End=p[i]+v*trim[i],
                    Center=p[i]+(u+v).Unit*(r/Math.Sin(theta/2)),Radius=r,
                    Sweep=Math.Sign((u*(-1)).Cross(v))*(Math.PI-theta)};
            }
            var edges=new List<Edge>();
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                if(trim[i]+trim[j]>=(p[j]-p[i]).Length-1e-8) throw new ArgumentException("Profile fillets overlap or consume an edge.");
                if(arcs[i].Radius>0) edges.Add(arcs[i]);
                edges.Add(new Edge{Start=arcs[i].End,End=arcs[j].Start});
            }
            return new TaperedChannelProfile(edges);
        }
        // First moment about the local height axis, from Green's theorem.
        // Integrate each line/analytic fillet exactly; no sampled centroid.
        public double FirstMomentY
        {
            get
            {
                double m=0;
                foreach(var e in Edges)
                {
                    if(e.Radius==0)
                    {
                        double a=e.Start.Y,b=e.End.Y;
                        m -= (e.End.X-e.Start.X)*(a*a+a*b+b*b)/6;
                    }
                    else
                    {
                        double a=Math.Atan2(e.Start.Y-e.Center.Y,e.Start.X-e.Center.X);
                        m += e.Radius*(ArcIntegral(e.Center.Y,e.Radius,a+e.Sweep)-ArcIntegral(e.Center.Y,e.Radius,a))/2;
                    }
                }
                return m;
            }
        }
        private static double ArcIntegral(double c,double r,double t)
        {
            double co=Math.Cos(t);
            return -c*c*co+2*c*r*(t/2-Math.Sin(2*t)/4)+r*r*(-co+co*co*co/3);
        }

        /// <summary>Exact Pappus volume for a centered vertical channel on a level circular path.
        /// radialSign +1 opens outward, -1 inward; no helix/spline or axis intersection.</summary>
        public double CircularVolumeMm3(double radius,double sweepDeg,double sectionWidth,int radialSign)
        {
            if(double.IsNaN(radius)||double.IsInfinity(radius)||radius<=sectionWidth/2||
               double.IsNaN(sweepDeg)||double.IsInfinity(sweepDeg)||sweepDeg<1||sweepDeg>360||
               (radialSign!=1&&radialSign!=-1))
                throw new ArgumentException("Circular channel requires radius > half width, 1..360 degrees and a vertical section.");
            return (radius*AreaMm2+radialSign*FirstMomentY)*sweepDeg*Math.PI/180;
        }

        public List<Point> Sample(double sagitta=0.001)
        {
            if(sagitta<=0||double.IsNaN(sagitta)||double.IsInfinity(sagitta)) throw new ArgumentOutOfRangeException(nameof(sagitta));
            var points=new List<Point>();
            foreach(var e in Edges)
            {
                points.Add(e.Start);
                if(e.Radius==0)continue;
                int n=Math.Max(1,(int)Math.Ceiling(Math.Abs(e.Sweep)/(2*Math.Acos(Math.Max(-1,1-sagitta/e.Radius)))));
                double a=Math.Atan2(e.Start.Y-e.Center.Y,e.Start.X-e.Center.X);
                for(int i=1;i<n;i++){double k=a+e.Sweep*i/n;points.Add(e.Center+new Point(Math.Cos(k),Math.Sin(k))*e.Radius);}
            }
            return points;
        }
    }
}
