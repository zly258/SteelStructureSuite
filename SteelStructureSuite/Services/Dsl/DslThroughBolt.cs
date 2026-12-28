using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>Explicit drilled stock leaf to flat plate, no implied engineering capacity.</summary>
    public sealed class CreateThroughBoltOp : IModelingIrOp
    {
        public string OpId {get;set;}
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateConnection;
        public string SourceNodeId {get;set;}
        public IReadOnlyList<string> DependsOn {get;set;}
        public DslConnectionSpec Source {get;set;}
        public double[] Center {get;set;} // member bore center
        public double[] Axis {get;set;} // head side member -> nut side plate
        public double[] HeadX {get;set;} // stock longitudinal axis, for hex orientation
        public double MemberThickness {get;set;}
        public double PlateThickness {get;set;}
        public double MemberHole {get;set;}
        public double PlateHole {get;set;}
        public double Length {get;set;}
        public double Diameter {get;set;}
        public double HeadAcrossFlats {get;set;}
        public double HeadHeight {get;set;}
        public double WasherOuter {get;set;}
        public double WasherBore {get;set;}
        public double WasherThickness {get;set;}
        public double NutHeight {get;set;}
        public double NutAcrossFlats {get;set;}
    }

    internal static class DslThroughBolt
    {
        internal const string Type = "ThroughBolt";
        const double Tol=1e-5;
        static Exception Bad(string msg)=>new ArgumentException("ThroughBolt: "+msg);
        static double[] V(double x,double y,double z)=>new[]{x,y,z};
        static double[] Add(double[] a,double[] b)=>V(a[0]+b[0],a[1]+b[1],a[2]+b[2]);
        static double[] Scale(double[] a,double t)=>V(a[0]*t,a[1]*t,a[2]*t);
        static double[] Sub(double[] a,double[] b)=>Add(a,Scale(b,-1));
        static double Dot(double[] a,double[] b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
        static double[] Cross(double[] a,double[] b)=>V(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]);
        static double Norm(double[] a)=>Math.Sqrt(Dot(a,a));
        static double[] Unit(double[] a)=>Scale(a,1/Norm(a));
        static bool Finite(double d)=>!double.IsNaN(d)&&!double.IsInfinity(d)&&Math.Abs(d)<=1e8;
        static bool Point(IList<double> v)=>v!=null&&v.Count==3&&v.All(Finite);
        static double[] Rot(double[] p,double a)=>V(p[0]*Math.Cos(a)-p[1]*Math.Sin(a),p[0]*Math.Sin(a)+p[1]*Math.Cos(a),p[2]);
        static double[] Origin(DslStructureSpec s)=>s.Placement.Origin.ToArray();
        static double Angle(DslStructureSpec s)=>(s.Placement.RotationDeg??0)*Math.PI/180;
        static double[] World(DslStructureSpec s,double[] local)=>Add(Origin(s),Rot(local,Angle(s)));
        static double D(double? value)=>value??0;
        static bool Is(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        static bool Default(string a,string b)=>string.IsNullOrEmpty(a)||Is(a,b);

        internal static CreateThroughBoltOp Plan(DslConnectionSpec c,IList<DslStructureSpec> structures)
        {
            if(c==null||c.ConnectionType!=Type||string.IsNullOrWhiteSpace(c.Id)||c.Frame!=null||c.Loads!=null||
                !Is(c.Placement?.Mode,"world")||!Point(c.Placement?.Origin)||D(c.Placement.RotationDeg)!=0)
                throw Bad("需要显式 world 孔中心；不接受 frame、旋转或荷载。");
            var m=c.Members;var d=c.Detailing;
            if(m==null||d==null||string.IsNullOrWhiteSpace(m.MainRef)||string.IsNullOrWhiteSpace(m.SecondaryRef)||
                Is(m.MainRef,m.SecondaryRef))throw Bad("要求两不同的已声明母材。");
            var host=structures.SingleOrDefault(s=>Is(s.Id,m.MainRef));
            var plate=structures.SingleOrDefault(s=>Is(s.Id,m.SecondaryRef));
            bool column=Is(host?.StructureType,"SteelColumn");
            if(host==null||plate==null||(!column&&!Is(host.StructureType,"LinearSteelMember"))||
                !Is(plate.StructureType,"SteelPlate")||!Is(plate.Options?.PlateShapeMode,"Polygon")||
                !Default(host.Options?.SectionAlign,"Center")||!Default(host.Options?.PlanAlign,"Center")||
                !Default(host.Options?.BaseType,"None")||host.Options?.MemberTaperEndDiameterMm!=null)
                throw Bad("只支持居中无柱脚实际直杆叶片与明确平面多边形钢板。");
            var bolt=BoltCatalogService.GetShippedByDesignation(d.BoltDesignation);
            // Only catalogue high-strength hex/ordinary hex with real dimensions;
            // no torshear/anchor substitute. Explicit nut AF and washer bore.
            if(bolt==null||!(bolt.BoltKind=="HighStrengthHex"||bolt.BoltKind=="OrdinaryHex")||
                !Finite(D(d.BoltLengthMm))||!Finite(D(d.WasherBoreMm))||!Finite(D(d.NutAcrossFlatsMm))||
                D(d.WasherBoreMm)<=bolt.DiameterMm||D(d.WasherBoreMm)>=bolt.WasherOuterDiaMm||D(d.WasherBoreMm)>=bolt.HeadAcrossFlatsMm||
                D(d.NutAcrossFlatsMm)<=D(d.WasherBoreMm)||
                D(d.NutAcrossFlatsMm)/Math.Sqrt(3)>bolt.WasherOuterDiaMm/2+Tol||
                bolt.HeadAcrossFlatsMm<=0||bolt.HeadHeightMm<=0||bolt.WasherThicknessMm<=0||bolt.NutHeightMm<=0)
                throw Bad("指定受支持六角螺栓目录规格、实际长度、垫圈孔径与螺母对边；不得替换。");
            var sec=SectionCatalogService.TryFindByName(host.Sections?.ColumnSection);
            var o=host.Options;
            var axis0=column?V(0,0,D(host.Geometry.Height)):V(D(host.Geometry.Span),0,D(o?.EndPointOffsetZ));
            double len=Norm(axis0);
            if(sec==null||len<=0||!MemberMachiningGeometry.TryPlan(o?.MemberMachining,sec,len,D(o?.StartCutYawDeg),D(o?.StartCutPitchDeg),D(o?.EndCutYawDeg),D(o?.EndCutPitchDeg),out var features,out _))
                throw Bad("无效真实截面或加工。");
            var z=Unit(axis0);var refX=Math.Abs(z[2])>.99999?V(1,0,0):V(0,0,1);
            var x0=Unit(Sub(refX,Scale(z,Dot(refX,z))));var y0=Unit(Cross(z,x0));
            double roll=(o?.SectionRollDeg??(column?0:Is(o?.SectionOrientation,"Flat90")?90:Is(o?.SectionOrientation,"Vertical180")?180:Is(o?.SectionOrientation,"Flat270")?270:0))*Math.PI/180;
            var x=Add(Scale(x0,Math.Cos(roll)),Scale(y0,Math.Sin(roll)));var y=Unit(Cross(z,x));
            var center=c.Placement.Origin.ToArray();
            var matches=features.Where(f=>f.Kind=="H"&&Norm(Sub(World(host,Add(Add(Scale(z,f.Station),Scale(f.NormalAlongX?y:x,f.Offset)),Scale(f.NormalAlongX?x:y,f.NormalCenter))),center))<=Tol).ToList();
            if(matches.Count!=1)throw Bad("中心必须唯一匹配母材真实 H 圆孔。");
            var f0=matches[0];var normal=Rot(f0.NormalAlongX?x:y,Angle(host));
            double mt=f0.Thickness,pt=D(plate.Geometry.PlateThicknessMm);
            bool vertical=Is(plate.Options.PlateOrientation,"Vertical");
            var plateNormal=Rot(vertical?V(0,-1,0):V(0,0,1),Angle(plate));
            if(Norm(Cross(normal,plateNormal))>1e-8)throw Bad("母材与板孔轴不平行。");
            var raw=plate.Options.PlateContourSerialized;
            if(string.IsNullOrEmpty(raw)||raw.Contains("A:")||!PlateContourHoles.TryRead(raw,out var holes)||!PlateContourHoles.TryReadOutline(raw,out var outline))
                throw Bad("平板须明确直线外轮廓及实际 C/R/M 中的圆孔。");
            var matched=new List<Tuple<double[],double[]>>();
            foreach(var h in holes.Where(h=>h.Length==3))
            {
                var p=World(plate,vertical?V(h[0],0,h[1]):V(h[0],h[1],pt/2));
                var delta=Sub(p,center);double dist=Dot(delta,normal);
                if(Norm(Sub(delta,Scale(normal,dist)))<=Tol&&Math.Abs(Math.Abs(dist)-(mt+pt)/2)<=Tol)
                    matched.Add(Tuple.Create(h,dist<0?Scale(normal,-1):normal));
            }
            if(matched.Count!=1)throw Bad("板必须唯一共轴的圆孔，且加工面厚度相接（无缝隙和重叠）。");
            double ph=matched[0].Item1[2],mh=f0.Diameter;
            if(mh<bolt.DiameterMm+.05||ph<bolt.DiameterMm+.05||Math.Abs(mh-bolt.HoleDiameterMm)>Tol||Math.Abs(ph-bolt.HoleDiameterMm)>Tol||
                bolt.WasherOuterDiaMm<=Math.Max(mh,ph))
                throw Bad("孔径必须与实际目录孔径一致，并有真实径向间隙。");
            double rSeat=bolt.WasherOuterDiaMm/2;
            if(!MemberMachiningGeometry.TryFace(sec,f0.Face,out _,out _,out _,out double flo,out double fhi,out double badLo,out double badHi)||
                f0.Station-rSeat<=0||f0.Station+rSeat>=len||f0.Offset-rSeat<=flo||f0.Offset+rSeat>=fhi||
                (badLo<badHi&&f0.Offset-rSeat<=badHi&&f0.Offset+rSeat>=badLo))
                throw Bad("垫圈超出已声明的真实型钢叶片。");
            if(!MemberEndCutGeometry.TryPlan(sec,len,D(o?.StartCutYawDeg),D(o?.StartCutPitchDeg),D(o?.EndCutYawDeg),D(o?.EndCutPitchDeg),out var slopes,out _))
                throw Bad("端切参数无效。");
            MemberEndCutGeometry.TrySupport(sec,slopes[1],slopes[0],out double startMin,out double startMax);
            MemberEndCutGeometry.TrySupport(sec,slopes[3],slopes[2],out double endMin,out double endMax);
            if(f0.Station-rSeat<=startMax-startMin||f0.Station+rSeat>=len-(endMax-endMin))
                throw Bad("螺栓座面可能与端切相交。");
            foreach(var other in features.Where(v=>v!=f0&&v.Face==f0.Face))
            {
                double ds=Math.Max(0,Math.Abs(other.Station-f0.Station)-other.AxialHalfExtent);
                double db=Math.Max(0,Math.Abs(other.Offset-f0.Offset)-other.TransverseHalfExtent);
                if(ds*ds+db*db<rSeat*rSeat-Tol)throw Bad("邻近加工破坏实际螺栓座面。");
            }
            double px=matched[0].Item1[0],py=matched[0].Item1[1];
            foreach(var other in holes.Where(h=>!ReferenceEquals(h,matched[0].Item1)))
            {
                double half=other.Length==5?(other[3]-other[2])/2:0;
                double theta=other.Length==5?other[4]*Math.PI/180:0;
                double dx=Math.Cos(theta)*half,dy=Math.Sin(theta)*half;
                double qx=px-other[0],qy=py-other[1];
                double u=half==0?0:Math.Max(-1,Math.Min(1,(qx*dx+qy*dy)/(half*half)));
                double ex=qx-u*dx,ey=qy-u*dy;
                if(ex*ex+ey*ey<Math.Pow(rSeat+other[2]/2,2)-Tol)throw Bad("邻近板孔破坏实际螺栓座面。");
            }
            for(int i=0;i<outline.Count;i++)
            {
                var a=outline[i];var b=outline[(i+1)%outline.Count];
                double dx=b[0]-a[0],dy=b[1]-a[1],n=dx*dx+dy*dy;
                if(n<=0)throw Bad("无效钢板边。");
                double u=Math.Max(0,Math.Min(1,((px-a[0])*dx+(py-a[1])*dy)/n));
                double ex=px-a[0]-u*dx,ey=py-a[1]-u*dy;
                if(ex*ex+ey*ey<rSeat*rSeat-Tol)throw Bad("垫圈超出板边。");
            }
            double l=D(d.BoltLengthMm),grip=mt+pt+2*bolt.WasherThicknessMm+bolt.NutHeightMm;
            if(l<grip+.1||l>1000)throw Bad("螺栓长度不足以完整穿出螺母或超限。");
            return new CreateThroughBoltOp{SourceNodeId=c.Id,OpId="OP-TB-"+c.Id,DependsOn=new[]{host.Id,plate.Id},Source=c,
                Center=center,Axis=matched[0].Item2,HeadX=Rot(z,Angle(host)),MemberThickness=mt,PlateThickness=pt,MemberHole=mh,PlateHole=ph,
                Length=l,Diameter=bolt.DiameterMm,HeadAcrossFlats=bolt.HeadAcrossFlatsMm,HeadHeight=bolt.HeadHeightMm,WasherOuter=bolt.WasherOuterDiaMm,
                WasherBore=D(d.WasherBoreMm),WasherThickness=bolt.WasherThicknessMm,NutHeight=bolt.NutHeightMm,NutAcrossFlats=D(d.NutAcrossFlatsMm)};
        }
    }
}
