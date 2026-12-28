using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Explicit concentric rounded RHS/SHS, symmetric uniform wall. No guessed radii.</summary>
    public sealed class RoundedTubeProfile
    {
        public double H { get; }
        public double B { get; }
        public double Thickness { get; }
        public double OuterRadius { get; }
        public double InnerRadius { get; }
        private double InnerH=>H-2*Thickness;
        private double InnerB=>B-2*Thickness;
        private RoundedTubeProfile(double h,double b,double t,double ro,double ri)
        { H=h;B=b;Thickness=t;OuterRadius=ro;InnerRadius=ri; }
        public static RoundedTubeProfile Create(SectionProfile p)
        {
            if(p.HasTaperedChannel||(p.Shape!=SectionShapeType.RectTube&&p.Shape!=SectionShapeType.SquareTube))
                throw new ArgumentException("Explicit rounded tube dimensions require RectTube or SquareTube only.");
            double h=p.H,b=p.B,t=p.Tw,ro=p.OuterCornerRadiusMm,ri=p.InnerCornerRadiusMm;
            foreach(double x in new[]{h,b,t,p.Tf,ro,ri})
                if(double.IsNaN(x)||double.IsInfinity(x)||x<=0)throw new ArgumentException("All rounded tube dimensions and radii must be finite and positive.");
            if(p.Shape==SectionShapeType.SquareTube&&Math.Abs(h-b)>1e-8)throw new ArgumentException("Square tube dimensions must agree.");
            if(Math.Abs(p.Tf-t)>1e-8||Math.Abs(ro-ri-t)>1e-8||2*ro>=Math.Min(h,b))
                throw new ArgumentException("Rounded tube requires uniform specified wall, concentric arcs (ro-ri=t) and positive flats.");
            return new RoundedTubeProfile(h,b,t,ro,ri);
        }
        public double AreaMm2=>H*B-InnerH*InnerB-(4-Math.PI)*(OuterRadius*OuterRadius-InnerRadius*InnerRadius);
        public double OuterPerimeterMm=>2*(H+B)-(8-2*Math.PI)*OuterRadius;
        public double Support(double qx,double qy)=>Math.Abs(qx)*(H/2-OuterRadius)+Math.Abs(qy)*(B/2-OuterRadius)+OuterRadius*Math.Sqrt(qx*qx+qy*qy);
        public List<TaperedChannelProfile.Edge> Loop(bool inner)
        {
            double h=(inner?InnerH:H)/2,b=(inner?InnerB:B)/2,r=inner?InnerRadius:OuterRadius;
            var p=new[]{new TaperedChannelProfile.Point(-h+r,-b),new TaperedChannelProfile.Point(h-r,-b),
                new TaperedChannelProfile.Point(h,-b+r),new TaperedChannelProfile.Point(h,b-r),
                new TaperedChannelProfile.Point(h-r,b),new TaperedChannelProfile.Point(-h+r,b),
                new TaperedChannelProfile.Point(-h,b-r),new TaperedChannelProfile.Point(-h,-b+r)};
            var centers=new[]{new TaperedChannelProfile.Point(h-r,-b+r),new TaperedChannelProfile.Point(h-r,b-r),
                new TaperedChannelProfile.Point(-h+r,b-r),new TaperedChannelProfile.Point(-h+r,-b+r)};
            var edges=new List<TaperedChannelProfile.Edge>();
            for(int i=0;i<8;i++)edges.Add(new TaperedChannelProfile.Edge{Start=p[i],End=p[(i+1)%8],
                Center=i%2==1?centers[i/2]:default(TaperedChannelProfile.Point),Radius=i%2==1?r:0,Sweep=i%2==1?Math.PI/2:0});
            return edges;
        }
        public List<TaperedChannelProfile.Point> Sample(bool inner,double sagitta=.001)
        {
            if(double.IsNaN(sagitta)||double.IsInfinity(sagitta)||sagitta<=0)throw new ArgumentOutOfRangeException(nameof(sagitta));
            var result=new List<TaperedChannelProfile.Point>();
            foreach(var edge in Loop(inner))
            {
                result.Add(edge.Start);
                if(edge.Radius==0)continue;
                int n=Math.Max(1,(int)Math.Ceiling(edge.Sweep/(2*Math.Acos(Math.Max(-1,1-sagitta/edge.Radius)))));
                double start=Math.Atan2(edge.Start.Y-edge.Center.Y,edge.Start.X-edge.Center.X);
                for(int j=1;j<n;j++)
                {
                    double a=start+edge.Sweep*j/n;
                    result.Add(edge.Center+new TaperedChannelProfile.Point(Math.Cos(a),Math.Sin(a))*edge.Radius);
                }
            }
            return result;
        }
    }
}
