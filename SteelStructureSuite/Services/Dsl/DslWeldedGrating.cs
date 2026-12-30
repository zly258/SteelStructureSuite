// SPDX-License-Identifier: GPL-3.0-only
using System;using System.Collections.Generic;using System.Linq;using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl
{
 public sealed class CreateWeldedGratingOp:IModelingIrOp
 {
  public string OpId{get;set;} public string SourceNodeId{get;set;}
  public ModelingIrOpKind Kind=>ModelingIrOpKind.CreateWeldedGrating;
  public IReadOnlyList<string> DependsOn => DependsOnList;
  public List<string> DependsOnList {get;}=new List<string>();
  public DslStructureSpec Source{get;set;} public int BearingCount{get;set;} public int CrossbarCount{get;set;}
  public double[] BearingCenters{get;set;} public double[] CrossbarCenters{get;set;}
  public double VolumeMm3{get;set;} public double[][] Bounds{get;set;}
 }
 public static class DslWeldedGrating
 {
  public const string Type="WeldedGratingPanel";
  private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
  public static CreateWeldedGratingOp Plan(DslStructureSpec node)
  {
   var s=node?.WeldedGratingPanel; var p=node?.Placement;
   if(node==null||node.StructureType!=Type||s==null||p==null||p.Mode!="world"||
    p.Origin==null||p.Origin.Count!=3||p.Origin.Any(v=>!Finite(v)||Math.Abs(v)>1e8)||
    !Finite(p.RotationDeg??0)||Math.Abs(p.RotationDeg??0)>360||string.IsNullOrWhiteSpace(node.Material)||string.IsNullOrWhiteSpace(s.Role)||
    node.Geometry!=null||node.Options!=null||node.Sections!=null||node.ProfileExtrusion!=null||node.CircularTubePath!=null||node.ClippedSteelStock!=null||node.ProfileRevolution!=null||node.SphericalCap!=null||node.EllipsoidalHead!=null||node.SphericalJoint!=null||node.Engineering!=null||node.DecomposeToMembers==true)
    throw new ArgumentException("WeldedGratingPanel requires explicit world bottom corner, rotation, material, role and its own geometry fields only.");
   double L=s.LengthMm,W=s.WidthMm,H=s.BearingDepthMm,t=s.BearingThicknessMm,pb=s.BearingPitchMm,
    pc=s.CrossbarPitchMm,b=s.BandThicknessMm;
   if(new[]{L,W,H,t,pb,pc,b}.Any(v=>!Finite(v)||v<=0||v>1e5)||L>20000||W>20000||H>200||t<.5||b<.5||
    t>=H||pb<=t+.1||L<=2*b||W<=2*b)
    throw new ArgumentException("Invalid grating dimensions or bearing-flat clear openings.");
   double crossArea,crossWidth,crossDepth;
   if(s.CrossbarShape=="Round")
   {
    if(!s.CrossbarDiameterMm.HasValue||s.CrossbarDepthMm.HasValue||s.CrossbarThicknessMm.HasValue)throw new ArgumentException("Round crossbar requires diameter only.");
    crossWidth=crossDepth=s.CrossbarDiameterMm.Value;crossArea=Math.PI*crossWidth*crossWidth/4;
   }
   else if(s.CrossbarShape=="Flat")
   {
    if(s.CrossbarDiameterMm.HasValue||!s.CrossbarDepthMm.HasValue||!s.CrossbarThicknessMm.HasValue)throw new ArgumentException("Flat crossbar requires depth and thickness only.");
    crossWidth=s.CrossbarThicknessMm.Value;crossDepth=s.CrossbarDepthMm.Value;crossArea=crossWidth*crossDepth;
   }
   else throw new ArgumentException("crossbarShape must explicitly be Round or Flat.");
   if(!Finite(crossWidth)||!Finite(crossDepth)||crossWidth<.5||crossDepth<.5||crossDepth>H||pc<=crossWidth+.1)
    throw new ArgumentException("Crossbars must fit bearing depth and leave positive open cells.");
   if(s.NoseProjectionMm.HasValue!=s.NoseThicknessMm.HasValue)throw new ArgumentException("Both explicit tread nose dimensions are required.");
   bool hasNose=s.NoseProjectionMm.HasValue;
   double nose=s.NoseProjectionMm??b,nt=s.NoseThicknessMm??b,front=nt;
   if(hasNose&&(s.CrossbarShape!="Flat"||!Finite(nose)||!Finite(nt)||nt<.5||nt>=crossDepth||nose<=nt+.1||nose>=L-b))
    throw new ArgumentException("Tread nose requires real flat crossbar depth and folded nose projection.");
   int nb=s.BearingCount??(int)Math.Floor((L-b-nose)/pb),nc=s.CrossbarCount??(int)Math.Floor((W-2*b)/pc);
   if(nb<(s.BearingCount.HasValue?1:2)||nc<(s.CrossbarCount.HasValue?1:2)||nb>512||nc>512||((long)nb*nc)>60000)
    throw new ArgumentException("Grating requires bounded explicit member counts or unchanged automatic counts.");
   double[] xb=Enumerable.Range(0,nb).Select(i=>(nose+L-b-(nb-1)*pb)/2+i*pb).ToArray(),
    yc=Enumerable.Range(0,nc).Select(i=>(W-(nc-1)*pc)/2+i*pc).ToArray();
   if(xb[0]-t/2<=nose||xb[nb-1]+t/2>=L-b||yc[0]-crossWidth/2<=b||yc[nc-1]+crossWidth/2>=W-b)
    throw new ArgumentException("A member intersects a band outside its intended end weld.");
   double V=(front*W+b*W+2*b*(L-front-b))*H+nb*t*(W-2*b)*H+nc*crossArea*(L-b-nose-nb*t);
   if(hasNose)V+=(nose-front)*(W-2*b)*nt+nc*crossWidth*(nose-front)*(crossDepth-nt);
   if(!Finite(V)||V<=0||V>=L*W*H)throw new ArgumentException("Invalid analytical grating net volume.");
   double ang=(p.RotationDeg??0)*Math.PI/180,c=Math.Cos(ang),sin=Math.Sin(ang);
   var corners=new[]{new[]{0d,0d},new[]{L,0d},new[]{0d,W},new[]{L,W}};
   var bounds=new[]{new[]{p.Origin[0]+corners.Min(v=>v[0]*c-v[1]*sin),p.Origin[1]+corners.Min(v=>v[0]*sin+v[1]*c),p.Origin[2]},
                    new[]{p.Origin[0]+corners.Max(v=>v[0]*c-v[1]*sin),p.Origin[1]+corners.Max(v=>v[0]*sin+v[1]*c),p.Origin[2]+H}};
   return new CreateWeldedGratingOp{OpId="OP-GRATING-"+node.Id,SourceNodeId=node.Id,Source=node,
    BearingCount=nb,CrossbarCount=nc,BearingCenters=xb,CrossbarCenters=yc,VolumeMm3=V,Bounds=bounds};
  }
 }
}
