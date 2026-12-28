// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>Explicit closed polygon + arbitrary rigid base frame + directional extrusion.
    /// Geometry-only; no material, fastener or engineering detail invented.</summary>
    public sealed class CreateProfileExtrusionOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateProfileExtrusion;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();
        public DslProfileExtrusionSpec Spec { get; set; }
        public DslStructureSpec Source { get; set; }
        public List<double> Origin { get; set; }
        public double VolumeMm3 { get; set; }
        public double[][] Bounds { get; set; }
        public string Material { get; set; }
    }

    public static class DslProfileExtrusion
    {
        public const string Type = "ProfileExtrusion";
        private static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        private static bool Vec(IList<double> v,int n,double max) => v!=null && v.Count==n && v.All(x=>Finite(x)&&Math.Abs(x)<=max);
        public static double Dot(IList<double> a,IList<double> b)=>a.Zip(b,(x,y)=>x*y).Sum();
        public static double[] Cross(IList<double> a,IList<double> b)=>new[]{a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]};
        private static double Orient(IList<double>a,IList<double>b,IList<double>c)=>(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);
        private static bool On(IList<double>a,IList<double>b,IList<double>p)=>Math.Abs(Orient(a,b,p))<=1e-8 &&
            Enumerable.Range(0,2).All(k=>p[k]>=Math.Min(a[k],b[k])-1e-8&&p[k]<=Math.Max(a[k],b[k])+1e-8);
        private static bool Intersects(IList<double>a,IList<double>b,IList<double>c,IList<double>d)=>
            (Orient(a,b,c)*Orient(a,b,d)<0&&Orient(c,d,a)*Orient(c,d,b)<0) || On(a,b,c)||On(a,b,d)||On(c,d,a)||On(c,d,b);
        public static CreateProfileExtrusionOp Plan(DslStructureSpec node)
        {
            var p=node?.ProfileExtrusion; var q=node?.Placement;
            if(node==null||node.StructureType!=Type||p==null||q==null||q.Mode!="world"||
                q.RotationDeg.GetValueOrDefault()!=0||!Vec(q.Origin,3,1e8)||node.DecomposeToMembers==true||
                node.Sections!=null||node.Geometry!=null||node.Options!=null||node.Engineering!=null||node.ProfileRevolution!=null)
                throw new ArgumentException("ProfileExtrusion requires explicit world origin and profileExtrusion only; no default native type or extra machining.");
            if(string.IsNullOrWhiteSpace(p.Role)||string.IsNullOrWhiteSpace(node.Material)||
                p.Profile==null||p.Profile.Count<3||p.Profile.Count>128||p.Profile.Any(v=>!Vec(v,2,1e6))||
                !Vec(p.AxisX,3,1.00000001)||!Vec(p.AxisY,3,1.00000001)||!Vec(p.Direction,3,1.00000001)||
                Math.Abs(Dot(p.AxisX,p.AxisX)-1)>1e-9||Math.Abs(Dot(p.AxisY,p.AxisY)-1)>1e-9||
                Math.Abs(Dot(p.Direction,p.Direction)-1)>1e-9||Math.Abs(Dot(p.AxisX,p.AxisY))>1e-9||
                !Finite(p.LengthMm)||p.LengthMm<=0||p.LengthMm>1e6)
                throw new ArgumentException("Invalid polygon, explicit unit vector/frame, material/role, or positive millimetre extrusion length.");
            var z=Cross(p.AxisX,p.AxisY);double normal=Dot(z,p.Direction);
            if(normal<=1e-8)throw new ArgumentException("The extrusion direction must point to the positive side of its profile plane.");
            var trim=p.TrimAgainst??new List<string>();
            if(trim.Count>64||trim.Any(t=>string.IsNullOrWhiteSpace(t)||string.Equals(t,node.Id,StringComparison.OrdinalIgnoreCase))||
               trim.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=trim.Count)
                throw new ArgumentException("Explicit trim requires <=64 unique earlier solid IDs; no self-reference.");
            var contour=DslExplicitContour.Validate(p);
            double area=contour.Area;
            var bounds=new[]{new[]{double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity},
                new[]{double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity}};
            for(int k=0;k<3;k++)
            foreach(var edge in contour.Edges)
            foreach(var xy in DslExplicitContour.Extremes(edge,p.AxisX[k],p.AxisY[k]))
            {
                double a=q.Origin[k]+xy[0]*p.AxisX[k]+xy[1]*p.AxisY[k], b=a+p.Direction[k]*p.LengthMm;
                bounds[0][k]=Math.Min(bounds[0][k],Math.Min(a,b));bounds[1][k]=Math.Max(bounds[1][k],Math.Max(a,b));
            }
            return new CreateProfileExtrusionOp{OpId="OP-PROFILE-"+node.Id, SourceNodeId=node.Id, Spec=p, Source=node,
                Origin=q.Origin, Material=node.Material, DependsOn=trim, Bounds=bounds, VolumeMm3=area*p.LengthMm*normal};
        }
    }
}
