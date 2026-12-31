// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl
{
    public sealed class CreateSphericalCapOp:IModelingIrOp
    {
        public string OpId {get;set;}
        public string SourceNodeId {get;set;}
        public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateSphericalCap;
        public IReadOnlyList<string> DependsOn => DependsOnList;
        public List<string> DependsOnList { get; } = new List<string>();
        public DslStructureSpec Source {get;set;}
        public double SphereRadiusMm {get;set;}
        public double CenterOffsetMm {get;set;}
        public double InnerSphereRadiusMm {get;set;}
        public double InnerBaseRadiusMm {get;set;}
        public double VolumeMm3 {get;set;}
        public double[][] Bounds {get;set;}
    }
    public static class DslSphericalCap
    {
        public const string Type="SphericalCap";
        static bool Fin(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        static bool Vec(IList<double> v,double limit)=>v!=null&&v.Count==3&&v.All(x=>Fin(x)&&Math.Abs(x)<=limit);
        public static CreateSphericalCapOp Plan(DslStructureSpec node)
        {
            var s=node?.SphericalCap;var p=node?.Placement;
            if(s==null||node.StructureType!=Type||p==null||p.Mode!="world"||p.RotationDeg.GetValueOrDefault()!=0||
                !Vec(p.Origin,1e8)||string.IsNullOrWhiteSpace(node.Material)||string.IsNullOrWhiteSpace(s.Role)||
                node.Geometry!=null||node.Options!=null||node.Sections!=null||node.ProfileExtrusion!=null||node.ProfileRevolution!=null||node.EllipsoidalHead!=null||
                node.SphericalJoint!=null||node.WeldedGratingPanel!=null||node.CircularTubePath!=null||node.ClippedSteelStock!=null||
                node.Engineering!=null||node.DecomposeToMembers==true)
                throw new ArgumentException("Explicit spherical shell cap only; world base center and axis required.");
            double D=s.BaseDiameterMm,h=s.RiseMm,t=s.WallThicknessMm,r=D/2;
            if(!Fin(D)||!Fin(h)||!Fin(t)||D<4||D>100000||h<.5||h>r||t<.2||t>h-.2)
                throw new DslFieldException(
                    "sphericalCap.baseDiameterMm",
                    $"节点 {node.Id} 字段 sphericalCap 参数越界：baseDiameterMm={D:G6} (允许 4..100000mm), riseMm={h:G6} (允许 0.5..{r:G6}mm), wallThicknessMm={t:G6} (允许 0.2..{h-0.2:G6}mm)。");
            var axis=DslVectorMath.NormalizeUnit(s.Axis,"sphericalCap.axis");
            s.Axis=axis;
            double R=(r*r+h*h)/(2*h),zc=h-R,ri=R-t,hi=h-t;
            if(R>1e6||ri<=Math.Abs(zc))throw new ArgumentException("Curvature or inner cavity outside permitted source bounds.");
            double rb=Math.Sqrt(ri*ri-zc*zc);
            double volume=Math.PI*(h*h*(R-h/3)-hi*hi*(ri-hi/3));
            if(!Fin(volume)||volume<=.001)throw new ArgumentException("Invalid shell material volume.");
            double Support(double a)=>zc+R*a>=0?zc*a+R:r*Math.Sqrt(Math.Max(0,1-a*a));
            var bounds=new[]{new double[3],new double[3]};
            for(int i=0;i<3;i++){bounds[0][i]=p.Origin[i]-Support(-s.Axis[i]);bounds[1][i]=p.Origin[i]+Support(s.Axis[i]);}
            return new CreateSphericalCapOp{OpId="OP-SPHERICAL-CAP-"+node.Id,SourceNodeId=node.Id,Source=node,SphereRadiusMm=R,
                CenterOffsetMm=zc,InnerSphereRadiusMm=ri,InnerBaseRadiusMm=rb,VolumeMm3=volume,Bounds=bounds};
        }
    }
}
