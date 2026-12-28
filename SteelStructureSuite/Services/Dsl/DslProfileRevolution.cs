// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateProfileRevolutionOp : IModelingIrOp
    {
        public string OpId{get;set;} public string SourceNodeId{get;set;}
        public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateProfileRevolution;
        public IReadOnlyList<string> DependsOn{get;}=new List<string>();
        public DslStructureSpec Source{get;set;}
        public double VolumeMm3{get;set;}
        public double[][] Bounds{get;set;}
    }
    /// <summary>Exact circular sweep: radial/axial section revolves around an arbitrary axis.</summary>
    public static class DslProfileRevolution
    {
        public const string Type="ProfileRevolution";
        private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        private static bool Vec(IList<double> x,int n,double max)=>x!=null&&x.Count==n&&x.All(v=>Finite(v)&&Math.Abs(v)<=max);
        private static double Dot(IList<double>a,IList<double>b)=>DslProfileExtrusion.Dot(a,b);
        public static CreateProfileRevolutionOp Plan(DslStructureSpec node)
        {
            var s=node?.ProfileRevolution;var p=node?.Placement;
            if(node==null||node.StructureType!=Type||s==null||p==null||p.Mode!="world"||p.RotationDeg.GetValueOrDefault()!=0||
                !Vec(p.Origin,3,1e8)||string.IsNullOrWhiteSpace(node.Material)||string.IsNullOrWhiteSpace(s.Role)||
                node.Geometry!=null||node.Options!=null||node.Sections!=null||node.ProfileExtrusion!=null||node.CircularTubePath!=null||node.ClippedSteelStock!=null||node.SphericalCap!=null||node.SphericalJoint!=null||node.WeldedGratingPanel!=null||node.Engineering!=null||
                node.DecomposeToMembers==true)
                throw new ArgumentException("ProfileRevolution requires explicit geometry-only world placement, material and role.");
            if(!Vec(s.Axis,3,1.00000001)||!Vec(s.RadialDirection,3,1.00000001)||Math.Abs(Dot(s.Axis,s.Axis)-1)>1e-9||
                Math.Abs(Dot(s.RadialDirection,s.RadialDirection)-1)>1e-9||Math.Abs(Dot(s.Axis,s.RadialDirection))>1e-9||
                !Finite(s.RadiusMm)||s.RadiusMm<=0||s.RadiusMm>1e7||!Finite(s.SweepDeg)||Math.Abs(s.SweepDeg)<.001||(Math.Abs(s.SweepDeg)>359.999&&Math.Abs(s.SweepDeg)!=360))
                throw new ArgumentException("Explicit orthonormal axis/radial directions, radius and nonzero partial revolution or exact full-turn polygon stock required.");
            if((s.Profile==null)==(s.CircularTube==null))throw new ArgumentException("Provide exactly one of polygon profile or circular tube section.");
            double area,moment,radialMin;
            double tubeRadius=0;
            if(s.CircularTube!=null)
            {
                if(Math.Abs(s.SweepDeg)==360)throw new ArgumentException("Full-turn revolution is limited to explicit closed polygon annular stock.");
                var t=s.CircularTube;
                if(!Finite(t.OuterDiameterMm)||!Finite(t.WallThicknessMm)||t.OuterDiameterMm<=0||t.WallThicknessMm<=0||
                    t.WallThicknessMm>=t.OuterDiameterMm/2)throw new ArgumentException("Circular tube requires actual OD and positive wall smaller than radius.");
                tubeRadius=t.OuterDiameterMm/2;double inner=tubeRadius-t.WallThicknessMm;
                area=Math.PI*(tubeRadius*tubeRadius-inner*inner);moment=0;radialMin=-tubeRadius;
            }
            else
            {
                // Re-use validated explicit polygon contract; area/centroid from shoelace exact polygon.
                var q=new DslStructureSpec {Id=node.Id,StructureType=DslProfileExtrusion.Type,Material=node.Material,
                    Placement=new DslPlacementSpec{Mode="world",Origin=new List<double>{0,0,0}},
                    ProfileExtrusion=new DslProfileExtrusionSpec{Role=s.Role,Profile=s.Profile,AxisX=new List<double>{1,0,0},
                        AxisY=new List<double>{0,1,0},Direction=new List<double>{0,0,1},LengthMm=1}};
                var prism=DslProfileExtrusion.Plan(q);
                area=prism.VolumeMm3;radialMin=s.Profile.Min(v=>v[0]);
                double signed=0,weighted=0;var a=s.Profile;
                for(int i=0;i<a.Count;i++)
                {
                    var v=a[i];var w=a[(i+1)%a.Count];double c=v[0]*w[1]-v[1]*w[0];
                    signed+=c;weighted+=(v[0]+w[0])*c;
                }
                moment=weighted/(3*signed)*area;
            }
            if(s.RadiusMm+radialMin<=.01)throw new ArgumentException("Section must not cross or touch the revolution axis.");
            var tangent=DslProfileExtrusion.Cross(s.Axis,s.RadialDirection);
            double sweep=s.SweepDeg*Math.PI/180,lo=Math.Min(0,sweep),hi=Math.Max(0,sweep);
            var bounds=new[]{new double[3],new double[3]};
            for(int k=0;k<3;k++)
            {
                double u=s.RadialDirection[k],v=tangent[k],phase=Math.Atan2(v,u);
                var candidates=new List<double>{lo,hi};
                for(int i=-3;i<=3;i++){double q=phase+i*Math.PI;if(q>lo&&q<hi)candidates.Add(q);}
                var projections=candidates.Select(a=>u*Math.Cos(a)+v*Math.Sin(a)).ToArray();
                double l=projections.Min(),h=projections.Max();
                if(s.CircularTube!=null)
                {
                    bounds[0][k]=p.Origin[k]+s.RadiusMm*l-tubeRadius*Math.Sqrt(l*l+s.Axis[k]*s.Axis[k]);
                    bounds[1][k]=p.Origin[k]+s.RadiusMm*h+tubeRadius*Math.Sqrt(h*h+s.Axis[k]*s.Axis[k]);
                }
                else
                {
                    bounds[0][k]=s.Profile.Min(a=>p.Origin[k]+(s.RadiusMm+a[0])*l+a[1]*s.Axis[k]);
                    bounds[1][k]=s.Profile.Max(a=>p.Origin[k]+(s.RadiusMm+a[0])*h+a[1]*s.Axis[k]);
                }
            }
            return new CreateProfileRevolutionOp{OpId="OP-REVOLVE-"+node.Id,SourceNodeId=node.Id,Source=node,
                Bounds=bounds,VolumeMm3=Math.Abs(sweep)*(area*s.RadiusMm+moment)};
        }
    }
}
