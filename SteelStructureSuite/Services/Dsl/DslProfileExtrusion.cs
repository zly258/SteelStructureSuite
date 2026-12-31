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
        private static double FitTubeRadius(DslProfileExtrusionSpec p)
        {
            if(p?.Profile==null||p.Profile.Count!=4||p.ProfileBulges==null||p.ProfileBulges.Count!=4||
                p.Holes==null||p.Holes.Count!=1||p.Profile.Any(v=>!Vec(v,2,1e6))||!Vec(p.Holes[0],3,1e6))
                throw new ArgumentException("Sphere fit accepts only exact four-quarter concentric hollow tube stock.");
            double r=p.Profile[0][0];var expected=new[]{new[]{r,0d},new[]{0d,r},new[]{-r,0d},new[]{0d,-r}};
            if(!(r>1&&p.Holes[0][2]>0&&p.Holes[0][2]<2*r)||Math.Abs(p.Holes[0][0])+Math.Abs(p.Holes[0][1])>1e-8||
                Enumerable.Range(0,4).Any(i=>Enumerable.Range(0,2).Any(k=>Math.Abs(p.Profile[i][k]-expected[i][k])>1e-8)
                    ||Math.Abs(p.ProfileBulges[i]-Math.Tan(Math.PI/8))>1e-9)||
                Math.Abs(Dot(Cross(p.AxisX,p.AxisY),p.Direction)-1)>1e-9)
                throw new ArgumentException("Sphere fit requires exact circular concentric hollow profile and straight orthonormal normal extrusion.");
            return r;
        }
        // Verify target source identity and finite whole-end pole insertion.
        // Returns -1 for start, +1 for end. This cannot carve arbitrary faces.
        public static int ValidateSphereFit(DslStructureSpec stock,DslStructureSpec target)
        {
            var p=stock?.ProfileExtrusion;
            if(target?.StructureType!=DslSphericalJoint.Type||target.SphericalJoint==null||target.Placement?.Origin==null)
                throw new ArgumentException("Sphere fit requires an earlier actual SphericalJoint source.");
            DslSphericalJoint.Plan(target);
            double r=FitTubeRadius(p),R=target.SphericalJoint.OuterDiameterMm/2;
            var delta=target.Placement.Origin.Zip(stock.Placement.Origin,(x,y)=>x-y).ToArray();
            double station=Dot(delta,p.Direction);
            var perpendicular=delta.Zip(p.Direction,(x,y)=>x-station*y).ToArray();
            if(Dot(perpendicular,perpendicular)>1e-8)throw new ArgumentException("Tube and sphere pole must be coaxial.");
            double inward;int end;
            if(station<=0){inward=-station;end=-1;}
            else if(station>=p.LengthMm){inward=station-p.LengthMm;end=1;}
            else throw new ArgumentException("Sphere fit source center must lie outside stock terminal interval.");
            if(inward<.001||Math.Sqrt(inward*inward+r*r)>=R-.005)
                throw new ArgumentException("Entire tube terminal annulus must enter actual sphere outer envelope, without crossing center.");
            return end;
        }
        public static CreateProfileExtrusionOp Plan(DslStructureSpec node)
        {
            var p=node?.ProfileExtrusion; var q=node?.Placement;
            if(node==null||node.StructureType!=Type||p==null||q==null||q.Mode!="world"||
                q.RotationDeg.GetValueOrDefault()!=0||!Vec(q.Origin,3,1e8)||node.DecomposeToMembers==true||
                node.Sections!=null||node.Geometry!=null||node.Options!=null||node.SphericalCap!=null||node.EllipsoidalHead!=null||node.SphericalJoint!=null||node.WeldedGratingPanel!=null||node.Engineering!=null||node.ProfileRevolution!=null||node.CircularTubePath!=null||node.ClippedSteelStock!=null)
                throw new ArgumentException("ProfileExtrusion requires explicit world origin and profileExtrusion only; no default native type or extra machining.");
            if(string.IsNullOrWhiteSpace(p.Role)||string.IsNullOrWhiteSpace(node.Material)||
                p.Profile==null||p.Profile.Count<3||p.Profile.Count>128||p.Profile.Any(v=>!Vec(v,2,1e6))||
                !Finite(p.LengthMm)||p.LengthMm<=0||p.LengthMm>1e6)
                throw new DslFieldException("profileExtrusion.profile","Invalid polygon, material/role, or positive millimetre extrusion length.");
            var ortho=DslVectorMath.Orthonormalize(p.AxisX,"profileExtrusion.axisX",p.AxisY,"profileExtrusion.axisY");
            p.AxisX=ortho.U;p.AxisY=ortho.V;
            p.Direction=DslVectorMath.NormalizeUnit(p.Direction,"profileExtrusion.direction");
            var z=Cross(p.AxisX,p.AxisY);double normal=Dot(z,p.Direction);
            if(normal<=1e-8)
                throw new DslFieldException(
                    "profileExtrusion.direction",
                    $"节点 {node.Id} 字段 profileExtrusion.direction 挤出方向未指向轮廓平面正侧（左手系，dot={normal:G6} <= 1e-8）。");
            var trim=(p.TrimAgainst??new List<string>()).Concat(p.TrimTubeOuterEnvelopeAgainst??new List<string>()).ToList();
            if(trim.Count>64||trim.Any(t=>string.IsNullOrWhiteSpace(t)||string.Equals(t,node.Id,StringComparison.OrdinalIgnoreCase))||
               trim.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=trim.Count)
                throw new ArgumentException("Explicit trim requires <=64 unique earlier solid IDs; no self-reference.");
            var sphereFits=p.SphereFitAgainst??new List<string>();
            if(sphereFits.Count>2||sphereFits.Any(t=>string.IsNullOrWhiteSpace(t)||string.Equals(t,node.Id,StringComparison.OrdinalIgnoreCase))||
                sphereFits.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=sphereFits.Count||sphereFits.Any(t=>trim.Contains(t,StringComparer.OrdinalIgnoreCase)))
                throw new ArgumentException("Sphere fit requires at most two unique separate prior spherical joint references.");
            if(sphereFits.Count>0)FitTubeRadius(p);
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
            if(p.ClipPlanes!=null)
            {
                if(p.ClipPlanes.Count>8)throw new ArgumentException("At most eight explicit plane clips.");
                for(int ci=0;ci<p.ClipPlanes.Count;ci++)
                {
                    var cut=p.ClipPlanes[ci];
                    if(cut==null||!Vec(cut.Point,3,1e8))
                        throw new DslFieldException($"profileExtrusion.clipPlanes[{ci}].point","Clip plane requires finite world point.");
                    cut.Normal=DslVectorMath.NormalizeUnit(cut.Normal,$"profileExtrusion.clipPlanes[{ci}].normal");
                    double offset=Dot(cut.Point,cut.Normal),lo=0,hi=0;
                    for(int k=0;k<3;k++)
                    {lo+=Math.Min(bounds[0][k]*cut.Normal[k],bounds[1][k]*cut.Normal[k]);hi+=Math.Max(bounds[0][k]*cut.Normal[k],bounds[1][k]*cut.Normal[k]);}
                    if(!(lo+1e-5<offset&&offset<hi-1e-5))
                        throw new ArgumentException("Clip plane must cross source stock bounds, not silently no-op or discard all.");
                }
            }
            if(p.TransverseBores!=null)
            {
                if(p.TransverseBores.Count>128)throw new ArgumentException("At most 128 explicit through bores.");
                for(int bi=0;bi<p.TransverseBores.Count;bi++)
                {
                    var bore=p.TransverseBores[bi];
                    if(bore==null||!Vec(bore.Center,3,1e8))
                        throw new DslFieldException($"profileExtrusion.transverseBores[{bi}].center","Bore center must be finite.");
                    bore.Axis=DslVectorMath.NormalizeUnit(bore.Axis,$"profileExtrusion.transverseBores[{bi}].axis");
                    if(!Finite(bore.DiameterMm)||bore.DiameterMm<.1||bore.DiameterMm>200||!Finite(bore.DepthMm)||bore.DepthMm<.5||bore.DepthMm>100||
                        !Finite(bore.ExpectedRemovedVolumeMm3)||bore.ExpectedRemovedVolumeMm3<=0||
                        Math.Abs(bore.ExpectedRemovedVolumeMm3-Math.PI*bore.DiameterMm*bore.DiameterMm*bore.DepthMm/4)>Math.Max(.001,bore.ExpectedRemovedVolumeMm3*1e-8))
                        throw new ArgumentException("Explicit transverse bore requires actual unit axis, finite stock center, diameter 0.1-200mm, leaf depth .5-100mm, and independently matching exact cylindrical volume.");
                    if(Enumerable.Range(0,3).Any(k=>bore.Center[k]<bounds[0][k]||bore.Center[k]>bounds[1][k]))
                        throw new ArgumentException("Bore center outside source stock bounds.");
                    if(Math.Abs(Dot(bore.Axis,p.Direction))>.001)
                        throw new ArgumentException("Transverse bore axis must be normal to source extrusion direction; use contour holes for axial bores.");
                }
            }
            return new CreateProfileExtrusionOp{OpId="OP-PROFILE-"+node.Id, SourceNodeId=node.Id, Spec=p, Source=node,
                Origin=q.Origin, Material=node.Material, DependsOn=sphereFits.Concat(trim).ToList(), Bounds=bounds, VolumeMm3=area*p.LengthMm*normal};
        }
    }
}
