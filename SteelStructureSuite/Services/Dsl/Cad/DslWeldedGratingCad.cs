// SPDX-License-Identifier: GPL-3.0-only
using System;using System.Linq;using System.Collections.Generic;using System.Text;
using Autodesk.AutoCAD.DatabaseServices;using Autodesk.AutoCAD.Geometry;using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl.Cad
{
 internal static class DslWeldedGratingCad
 {
  private const string Record="SS_DSL_WELDED_GRATING_V1";
  private static Solid3d Box(double x0,double y0,double z0,double x1,double y1,double z1)
  {
   var s=new Solid3d();try{s.SetDatabaseDefaults();s.CreateBox(x1-x0,y1-y0,z1-z0);
    s.TransformBy(Matrix3d.Displacement(new Vector3d((x0+x1)/2,(y0+y1)/2,(z0+z1)/2)));return s;}catch{s.Dispose();throw;}
  }
  private static Region RectangleRegion(double x0,double y0,double x1,double y1)
  {
   using(var p=new Polyline())
   using(var c=new DBObjectCollection())
   {
    p.AddVertexAt(0,new Point2d(x0,y0),0,0,0);p.AddVertexAt(1,new Point2d(x1,y0),0,0,0);
    p.AddVertexAt(2,new Point2d(x1,y1),0,0,0);p.AddVertexAt(3,new Point2d(x0,y1),0,0,0);
    p.Closed=true;c.Add(p);var r=Region.CreateFromCurves(c);
    if(r.Count==1&&r[0] is Region region)return region;
    foreach(DBObject item in r)item.Dispose();throw new InvalidOperationException("Grating planar region creation failed.");
   }
  }
  private static Solid3d Round(double x0,double x1,double y,double z,double r)
  {
   var s=new Solid3d();try{s.SetDatabaseDefaults();s.CreateFrustum(x1-x0,r,r,r);
    s.TransformBy(Matrix3d.Rotation(Math.PI/2,Vector3d.YAxis,Point3d.Origin));
    s.TransformBy(Matrix3d.Displacement(new Vector3d((x0+x1)/2,y,z)));return s;}catch{s.Dispose();throw;}
  }
  internal static Solid3d Build(CreateWeldedGratingOp op,double yaw=0,Vector3d translation=default(Vector3d))
  {
   var s=op.Source.WeldedGratingPanel;var p=op.Source.Placement;double L=s.LengthMm,W=s.WidthMm,H=s.BearingDepthMm,t=s.BearingThicknessMm,b=s.BandThicknessMm;
   // Tiny overlap solely inside the already solid frame avoids zero-area kernel seams;
   // final material envelope and analytically calculated net volume remain unchanged.
   double nose=s.NoseProjectionMm??b,nt=s.NoseThicknessMm??b,front=nt;bool hasNose=s.NoseProjectionMm.HasValue;double embed=Math.Min(.05,Math.Min(b,front)/4);var panel=new Solid3d();
   try{
    using(var frame=RectangleRegion(0,0,L,W))
    {
     using(var opening=RectangleRegion(front,b,L-b,W-b))frame.BooleanOperation(BooleanOperationType.BoolSubtract,opening);
     foreach(double x in op.BearingCenters)
      using(var member=RectangleRegion(x-t/2,b-embed,x+t/2,W-b+embed))frame.BooleanOperation(BooleanOperationType.BoolUnite,member);
     panel.SetDatabaseDefaults();panel.CreateExtrudedSolid(frame,new Vector3d(0,0,H),new SweepOptions());
    }
    if(hasNose)
     using(var lip=Box(front-embed,b-embed,H-nt,nose,W-b+embed,H))panel.BooleanOperation(BooleanOperationType.BoolUnite,lip);
    foreach(double y in op.CrossbarCenters)
    {
     if(hasNose)
      using(var lowerBar=Box(front-embed,y-s.CrossbarThicknessMm.Value/2,H-s.CrossbarDepthMm.Value,nose+embed,y+s.CrossbarThicknessMm.Value/2,H-nt))
       panel.BooleanOperation(BooleanOperationType.BoolUnite,lowerBar);
     using(var member=s.CrossbarShape=="Round"?Round(b-embed,L-b+embed,y,H-s.CrossbarDiameterMm.Value/2,s.CrossbarDiameterMm.Value/2)
      :Box(nose-embed,y-s.CrossbarThicknessMm.Value/2,H-s.CrossbarDepthMm.Value,L-b+embed,y+s.CrossbarThicknessMm.Value/2,H))
      panel.BooleanOperation(BooleanOperationType.BoolUnite,member);
    }
    double a=(p.RotationDeg??0)*Math.PI/180;
    if(Math.Abs(a)>1e-12)panel.TransformBy(Matrix3d.Rotation(a,Vector3d.ZAxis,Point3d.Origin));
    panel.TransformBy(Matrix3d.Displacement(new Vector3d(p.Origin[0],p.Origin[1],p.Origin[2])));
    double v=panel.MassProperties.Volume;var ex=panel.GeometricExtents;var actual=new[]{new[]{ex.MinPoint.X,ex.MinPoint.Y,ex.MinPoint.Z},new[]{ex.MaxPoint.X,ex.MaxPoint.Y,ex.MaxPoint.Z}};
    if(double.IsNaN(v)||double.IsInfinity(v)||Math.Abs(v-op.VolumeMm3)>Math.Max(.02,op.VolumeMm3*1e-7)||
     Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>.02)))
      throw new InvalidOperationException("Native grating bounds or analytical material volume mismatch.");
    if(Math.Abs(yaw)>1e-12)panel.TransformBy(Matrix3d.Rotation(yaw,Vector3d.ZAxis,Point3d.Origin));
    if(translation.Length>1e-12)panel.TransformBy(Matrix3d.Displacement(translation));return panel;
   }catch{panel.Dispose();throw;}
  }
  internal static DslStructureSpec WorldSpec(CreateWeldedGratingOp op,double yaw,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));var a=source.Placement.Origin;
   if(yaw!=0||translation.Length!=0){double c=Math.Cos(yaw),sin=Math.Sin(yaw);source.Placement.Origin=new List<double>{a[0]*c-a[1]*sin+translation.X,a[0]*sin+a[1]*c+translation.Y,a[2]+translation.Z};
    source.Placement.RotationDeg=((source.Placement.RotationDeg??0)+yaw*180/Math.PI)%360;}
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateWeldedGratingOp op,double yaw,Vector3d translation)
  {
   var source=WorldSpec(op,yaw,translation);
            var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(source)));var values=new List<TypedValue>();
   for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
   if(solid.ExtensionDictionary.IsNull)solid.CreateExtensionDictionary();var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
   using(var buffer=new ResultBuffer(values.ToArray())){Xrecord rec;if(dict.Contains(Record))rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForWrite);else{rec=new Xrecord();dict.SetAt(Record,rec);tr.AddNewlyCreatedDBObject(rec,true);}rec.Data=buffer;}
  }
  internal static bool TryRead(Transaction tr,Entity e,out DslStructureSpec source)
  {
   source=null;if(!(e is Solid3d)||e.ExtensionDictionary.IsNull)return false;
   var dict=(DBDictionary)tr.GetObject(e.ExtensionDictionary,OpenMode.ForRead);if(!dict.Contains(Record))return false;
   var rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
   using(var b=rec.Data)source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(b.AsArray().Select(v=>v.Value as string)))));
   DslWeldedGrating.Plan(source);return true;
  }
 }
}
