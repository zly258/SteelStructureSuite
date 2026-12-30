// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateSphericalJointOp : IModelingIrOp
    {
        public string OpId {get;set;}
        public string SourceNodeId {get;set;}
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateSphericalJoint;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source {get;set;}
        public double VolumeMm3 {get;set;}
        public double[][] Bounds {get;set;}
    }
    public static class DslSphericalJoint
    {
        public const string Type="SphericalJoint";
        static bool Fin(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        static bool Vec(IList<double> v,double limit)=>v!=null&&v.Count==3&&v.All(x=>Fin(x)&&Math.Abs(x)<=limit);
        // Napkin ring exact volume: sphere minus an axial cylinder.
        static double Remaining(double radius,double bore)
        {
            if(radius<=bore)return 0;
            return 4*Math.PI/3*Math.Pow(radius*radius-bore*bore,1.5);
        }
        public static CreateSphericalJointOp Plan(DslStructureSpec n)
        {
            var s=n?.SphericalJoint;var p=n?.Placement;
            if(s==null||n.StructureType!=Type||p==null||p.Mode!="world"||p.RotationDeg.GetValueOrDefault()!=0||
                !Vec(p.Origin,1e8)||string.IsNullOrWhiteSpace(n.Material)||string.IsNullOrWhiteSpace(s.Role)||
                n.Geometry!=null||n.Options!=null||n.Sections!=null||n.ProfileExtrusion!=null||n.ProfileRevolution!=null||n.SphericalCap!=null||n.EllipsoidalHead!=null||n.WeldedGratingPanel!=null||
                n.Engineering!=null||n.WeldedGratingPanel!=null||n.CircularTubePath!=null||n.DecomposeToMembers==true)
                throw new ArgumentException("SphericalJoint requires explicit geometry-only world center, role and material.");
            if(!Fin(s.OuterDiameterMm)||!Fin(s.WallThicknessMm)||!Fin(s.BoreDiameterMm)||
                s.OuterDiameterMm<10||s.OuterDiameterMm>2000||s.WallThicknessMm<0||
                s.WallThicknessMm>=s.OuterDiameterMm/2||
                s.BoreDiameterMm<=0||s.BoreDiameterMm>=s.OuterDiameterMm-1)
                throw new DslFieldException("sphericalJoint.outerDiameterMm","SphericalJoint requires actual diameter, a solid (wall=0) or positive shell thickness, and through bore.");
            s.BoreAxis=DslVectorMath.NormalizeUnit(s.BoreAxis,"sphericalJoint.boreAxis");
            double r=s.OuterDiameterMm/2, b=s.BoreDiameterMm/2, ri=r-s.WallThicknessMm;
            if(s.WallThicknessMm>0&&s.WallThicknessMm<.5)throw new ArgumentException("Sphere shell thickness <0.5mm unsupported.");
            double volume=Remaining(r,b)-(s.WallThicknessMm>0?Remaining(ri,b):0);
            if(volume<=0||!Fin(volume))throw new ArgumentException("Sphere has no finite remaining material.");
            var bounds=new[]{new double[3],new double[3]};
            double limit=Math.Sqrt(r*r-b*b);
            for(int i=0;i<3;i++)
            {
                double c=Math.Abs(s.BoreAxis[i]), a=Math.Sqrt(Math.Max(0,1-c*c));
                double half=r*c<=limit?r:c*limit+a*b;
                bounds[0][i]=p.Origin[i]-half; bounds[1][i]=p.Origin[i]+half;
            }
            return new CreateSphericalJointOp{OpId="OP-SPHERE-"+n.Id,SourceNodeId=n.Id,Source=n,VolumeMm3=volume,Bounds=bounds};
        }
    }
}
