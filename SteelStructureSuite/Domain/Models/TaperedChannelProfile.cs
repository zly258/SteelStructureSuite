using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Nominal hot-rolled channel with four analytic tangent fillets. H=X, B=Y.</summary>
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
            if(s.Shape!=SectionShapeType.Channel) throw new ArgumentException("Tapered channel parameters require Channel.");
            foreach(double v in new[]{s.H,s.B,s.Tw,s.Tf,s.FlangeSlopeDeg,s.RootRadiusMm,s.ToeRadiusMm,s.FlangeThicknessGaugeMm})
                if(double.IsNaN(v)||double.IsInfinity(v)||v<=0) throw new ArgumentException("All tapered channel dimensions must be finite and positive.");
            double h=s.H/2,b=s.B/2,g=s.FlangeThicknessGaugeMm,t=s.Tw;
            if(!(t<g && g<s.B && s.FlangeSlopeDeg<30)) throw new ArgumentException("Gauge is measured from web back; require Tw < gauge < B and 0 < slope < 30 degrees.");
            double q=Math.Tan(s.FlangeSlopeDeg*Math.PI/180);
            double root=s.Tf+(g-t)*q,toe=s.Tf+(g-s.B)*q;
            if(toe<=0||root>=h) throw new ArgumentException("Tapered flange thickness or clear web invalid.");
            var p=new[]{new Point(-h,-b),new Point(h,-b),new Point(h,b),new Point(h-toe,b),
                new Point(h-root,-b+t),new Point(-h+root,-b+t),new Point(-h+toe,b),new Point(-h,b)};
            var arcs=new Edge[8]; var trim=new double[8];
            for(int i=0;i<8;i++)
            {
                double r=i==3||i==6?s.ToeRadiusMm:i==4||i==5?s.RootRadiusMm:0;
                if(r==0){arcs[i]=new Edge{Start=p[i],End=p[i]};continue;}
                Point u=(p[(i+7)%8]-p[i]).Unit,v=(p[(i+1)%8]-p[i]).Unit;
                double theta=Math.Acos(Math.Max(-1,Math.Min(1,u.Dot(v))));
                trim[i]=r/Math.Tan(theta/2);
                arcs[i]=new Edge{Start=p[i]+u*trim[i],End=p[i]+v*trim[i],
                    Center=p[i]+(u+v).Unit*(r/Math.Sin(theta/2)),Radius=r,
                    Sweep=Math.Sign((u*(-1)).Cross(v))*(Math.PI-theta)};
            }
            var edges=new List<Edge>();
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                if(trim[i]+trim[j]>=(p[j]-p[i]).Length-1e-8) throw new ArgumentException("Tapered channel fillets overlap or consume an edge.");
                if(arcs[i].Radius>0) edges.Add(arcs[i]);
                edges.Add(new Edge{Start=arcs[i].End,End=arcs[j].Start});
            }
            return new TaperedChannelProfile(edges);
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
