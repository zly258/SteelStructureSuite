// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using Edge=SteelStructureSuite.Domain.Models.PlateContourHoles.PathEdge;
namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>JSON bulges are converted to the same exact line/arc primitives
    /// used by the native curved plate contract. Reuse exact crossing/area/inside
    /// methods; only arbitrary-frame projected extents are added here.</summary>
    internal sealed class DslExplicitContour
    {
        internal List<Edge> Edges{get;}=new List<Edge>();
        internal double Area{get;private set;}
        private static double Norm(double[] a,double[] b)=>Math.Sqrt((a[0]-b[0])*(a[0]-b[0])+(a[1]-b[1])*(a[1]-b[1]));
        private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        internal static IEnumerable<double[]> Extremes(Edge e,double u,double v)
        {
            yield return e.Start;yield return e.End;
            if(e.Center==null)yield break;
            double q=Math.Atan2(v,u),r=e.Radius;
            foreach(double a in new[]{q,q+Math.PI})
            {
                var p=new[]{e.Center[0]+r*Math.Cos(a),e.Center[1]+r*Math.Sin(a)};
                if(PlateContourHoles.IsOnArc(e,p))yield return p;
            }
        }
        internal static DslExplicitContour Validate(DslProfileExtrusionSpec s)
        {
            var v=s.Profile;int n=v.Count;
            var bulges=s.ProfileBulges??Enumerable.Repeat(0d,n).ToList();
            if(bulges.Count!=n||bulges.Any(b=>!Finite(b)||Math.Abs(b)>1))throw new ArgumentException("Profile bulges must match vertices; only line or circular arcs up to 180 degrees supported.");
            var contour=new DslExplicitContour();
            for(int i=0;i<n;i++)
            {
                var a=v[i].ToArray();var b=v[(i+1)%n].ToArray();double dx=b[0]-a[0],dy=b[1]-a[1],len=Norm(a,b),bulge=bulges[i];
                if(len<1e-8)throw new ArgumentException("Duplicate profile vertices.");
                for(int j=i+1;j<n;j++)if(Norm(a,v[j].ToArray())<1e-8)throw new ArgumentException("Duplicate profile vertex.");
                Edge e;
                if(Math.Abs(bulge)>1e-10)
                {
                    double t=4*Math.Atan(bulge),k=1/(2*Math.Tan(t/2));
                    var center=new[]{(a[0]+b[0])/2-dy*k,(a[1]+b[1])/2+dx*k};
                    e=new Edge(a,b,center,t);
                    if(e.Radius<.001||!Finite(e.Radius)||e.Radius>1e7)throw new ArgumentException("Arc radius out of supported range.");
                }
                else e=new Edge(a,b);
                contour.Edges.Add(e);
            }
            for(int i=0;i<n;i++)for(int j=i+1;j<n;j++)
            {
                var a=contour.Edges[i];var b=contour.Edges[j];
                double[] shared=j==i+1?a.End:(i==0&&j==n-1?a.Start:null);
                var hits=PlateContourHoles.CurveCrossings(a,b,out bool overlap);
                if(overlap||hits.Any(q=>shared==null||Norm(q,shared)>1e-6))throw new ArgumentException("Profile contour self-intersection or tangent contact.");
            }
            contour.Area=PlateContourHoles.ExactArea(contour.Edges);
            if(contour.Area<1e-8)throw new ArgumentException("Zero contour area.");
            var holes=s.Holes??new List<List<double>>();
            if(holes.Count>128)throw new ArgumentException("Hole count exceeds 128.");
            for(int i=0;i<holes.Count;i++)
            {
                var h=holes[i];if(h==null||h.Count!=3||h.Any(q=>!Finite(q)||Math.Abs(q)>1e6)||h[2]<=0)throw new ArgumentException("Circular hole requires center and actual diameter.");
                var p=new[]{h[0],h[1]};double radius=h[2]/2;
                double clearance=contour.Edges.Min(e=>PlateContourHoles.SegmentArcDistance(p,p,e));
                if(clearance<=radius+.005||!PlateContourHoles.ExactInside(contour.Edges,p[0],p[1],clearance))throw new ArgumentException("Hole touches/crosses or lies outside contour.");
                for(int j=0;j<i;j++)if(Norm(p,new[]{holes[j][0],holes[j][1]})<=radius+holes[j][2]/2+.005)throw new ArgumentException("Holes overlap or touch.");
                contour.Area-=Math.PI*radius*radius;
            }
            if(contour.Area<=1e-8)throw new ArgumentException("No remaining positive section.");
            return contour;
        }
    }
}
