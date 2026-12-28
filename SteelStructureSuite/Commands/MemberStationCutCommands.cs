using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Modeling;
using Application=Autodesk.AutoCAD.ApplicationServices.Application;

[assembly:CommandClass(typeof(SteelStructureSuite.Commands.MemberStationCutCommands))]
namespace SteelStructureSuite.Commands
{
    /// <summary>Persistent parametric break/cut. Never edits an unmanaged solid or
    /// destroys existing grid/connection linkages. Native solids are rebuilt and
    /// checked as a complementary pair before the original is changed.</summary>
    public sealed class MemberStationCutCommands
    {
        [CommandMethod("SS_BREAK_MEMBER",CommandFlags.Modal)]
        public void Break() => Run(true);
        [CommandMethod("SS_CUT_MEMBER",CommandFlags.Modal)]
        public void Cut() => Run(false);

        [CommandMethod("SS_DRILL_MEMBER",CommandFlags.Modal)]
        public void Drill()=>RunMachining("H");
        [CommandMethod("SS_SLOT_MEMBER",CommandFlags.Modal)]
        public void Slot()=>RunMachining("S");

        [CommandMethod("SS_NOTCH_MEMBER",CommandFlags.Modal)]
        public void Notch()=>RunMachining("N");
        [CommandMethod("SS_RECT_SLOT_MEMBER",CommandFlags.Modal)]
        public void RectSlot()=>RunMachining("R");

        private static void RunMachining(string kind)
        {
            bool slot=kind=="S",rect=kind=="R"||kind=="N",notch=kind=="N";
            var doc=Application.DocumentManager.MdiActiveDocument;if(doc==null)return;
            var ed=doc.Editor;var db=doc.Database;
            try
            {
                var pe=new PromptEntityOptions("\n选择居中独立直杆/立柱：");
                pe.SetRejectMessage("\n请选择参数化型钢 Solid3d。");
                pe.AddAllowedClass(typeof(Solid3d),false);
                var selected=ed.GetEntity(pe);if(selected.Status!=PromptStatus.OK)return;
                var id=selected.ObjectId;
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var ent=tr.GetObject(id,OpenMode.ForRead) as Solid3d;
                    if(ent==null||!SteelDataStorage.TryReadParams(ent,out var source))
                        throw new InvalidOperationException("请选择可编辑的参数化独立型钢。");
                    CheckIndependent(db,tr,ent,source,true);tr.Commit();
                }
                var face=ed.GetKeywords(new PromptKeywordOptions("\n选择真实叶片 [腹板(Web)/上翼缘(FlangeTop)/下翼缘(FlangeBottom)/角钢高肢(LegH)/角钢宽肢(LegB)]: ",
                    "Web FlangeTop FlangeBottom LegH LegB"){AllowNone=false});
                if(face.Status!=PromptStatus.OK)return;
                var station=ed.GetDouble(new PromptDoubleOptions(notch?"\n缺口矩形中心站位 mm（可跨毛坯端部）：":"\n沿真实三维杆轴的站位 mm（从毛坯起点）："){AllowNegative=notch,AllowZero=notch});
                if(station.Status!=PromptStatus.OK)return;
                var offset=ed.GetDouble(new PromptDoubleOptions("\n横截面偏移 mm（Web/LegH 沿局部 H；翼缘/LegB 沿 B，可为负）："){AllowNegative=true,AllowZero=true});
                if(offset.Status!=PromptStatus.OK)return;
                var diameter=ed.GetDouble(new PromptDoubleOptions(rect?"\n矩形横截面方向宽度 mm：":slot?"\n长圆孔宽度 mm：":"\n钻孔直径 mm："){AllowNegative=false,AllowZero=false});
                if(diameter.Status!=PromptStatus.OK)return;
                double length=diameter.Value,angle=0;
                if(slot||rect)
                {
                    var l=ed.GetDouble(new PromptDoubleOptions(rect?"\n矩形轴向长度 mm：":"\n长圆孔总长 mm（包含圆弧端部）："){AllowNegative=false,AllowZero=false});
                    if(l.Status!=PromptStatus.OK)return;length=l.Value;
                    if(slot)
                    {
                        var a=ed.GetDouble(new PromptDoubleOptions("\n长孔方向 °（从局部轴向 Z 转向横向偏移正方向）："){AllowNegative=true,AllowZero=true});
                        if(a.Status!=PromptStatus.OK)return;angle=a.Value;
                    }
                }
                string n(double v)=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
                string feature=kind+","+face.StringResult+","+n(station.Value)+","+n(offset.Value)+","+n(diameter.Value)
                    +(slot?","+n(length)+","+n(angle):rect?","+n(length):"");
                using(var dl=doc.LockDocument())
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var ent=tr.GetObject(id,OpenMode.ForWrite) as Solid3d;
                    if(ent==null||!SteelDataStorage.TryReadParams(ent,out var p))throw new InvalidOperationException("原参数不存在。");
                    CheckIndependent(db,tr,ent,p,true);
                    var edited=p.Clone();
                    edited.MemberMachining=string.IsNullOrWhiteSpace(p.MemberMachining)?feature:p.MemberMachining+";"+feature;
                    edited.GeometryOnlyUnreviewed=true;
                    bool column=p.StructureType==ParametricStructureType.SteelColumn;
                    double stock=column?p.Height:Math.Sqrt(p.Span*p.Span+p.EndPointOffsetZ*p.EndPointOffsetZ);
                    if(!MemberMachiningGeometry.TryPlan(edited.MemberMachining,SectionCatalogService.TryFindByName(p.ColumnSection),stock,
                        p.StartCutYawDeg,p.StartCutPitchDeg,p.EndCutYawDeg,p.EndCutPitchDeg,out var fs,out var error))
                        throw new InvalidOperationException(error);
                    using(var baseline=SteelStructureBuilder.BuildCombinedSolid(p))
                    {
                        if(baseline==null)throw new InvalidOperationException("原参数重建失败。");
                        VerifyRebuilt(baseline,ent,Math.Max(.1,ent.MassProperties.Volume*1e-6));
                    }
                    using(var rebuilt=SteelStructureBuilder.BuildCombinedSolid(edited))
                    {
                        if(rebuilt==null)throw new InvalidOperationException("型钢加工重建失败，原图保持。");
                        // The new machining must remove its own leaf volume from the current stock,
                        // independently of the build-time checks.
                        double actual=ent.MassProperties.Volume-rebuilt.MassProperties.Volume,expected=fs[fs.Count-1].RemovedVolume;
                        if(double.IsNaN(actual)||double.IsInfinity(actual)||Math.Abs(actual-expected)>Math.Max(.1,expected*1e-6))
                            throw new InvalidOperationException("原实体与加工后实体体积差不符，原图保持。");
                        SteelStructureBuilder.CopySolidKeepingLook(ent,rebuilt);
                        SteelDataStorage.WriteParams(tr,ent,edited,cacheByHandle:false);
                    }
                    tr.Commit();
                    using(var cache=db.TransactionManager.StartOpenCloseTransaction())
                    {
                        SteelDataStorage.CacheParamsByHandle(cache.GetObject(id,OpenMode.ForRead),edited);cache.Commit();
                    }
                }
                ed.Regen();ed.WriteMessage("\n[SteelStructureSuite] 型钢真实孔槽已写入并保留可编辑参数；承载尚未复核。\n");
            }
            catch(System.Exception ex)
            {PluginDiagnosticsLog.LogException("MemberMachining",ex);ed.WriteMessage("\n[SteelStructureSuite] 加工失败："+ex.Message+"\n");}
        }

        private static void Run(bool keepBoth)
        {
            var doc=Application.DocumentManager.MdiActiveDocument;if(doc==null)return;
            var ed=doc.Editor;var db=doc.Database;
            try
            {
                var entityOptions=new PromptEntityOptions("\n请选择独立参数化型钢实心实体: ");
                entityOptions.SetRejectMessage("\n只接受参数化钢结构 Solid3d。");
                entityOptions.AddAllowedClass(typeof(Solid3d),false);
                var selection=ed.GetEntity(entityOptions);if(selection.Status!=PromptStatus.OK)return;
                var id=selection.ObjectId;
                SteelStructureParams p;
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var ent=tr.GetObject(id,OpenMode.ForRead) as Solid3d;
                    if(ent==null||!SteelDataStorage.TryReadParams(ent,out p)||p==null)
                        throw new InvalidOperationException("请选择可编辑的参数化独立型钢。");
                    p=p.Clone(); CheckIndependent(db,tr,ent,p);tr.Commit();
                }
                bool column=p.StructureType==ParametricStructureType.SteelColumn;
                var axisLocal=column?new Vector3d(0,0,p.Height):new Vector3d(p.Span,0,p.EndPointOffsetZ);
                double length=axisLocal.Length;
                var xf=SteelStructureBuilder.GetPlacementMatrix(p);
                var start=Point3d.Origin.TransformBy(xf);
                var unitAxis=axisLocal.GetNormal().TransformBy(xf).GetNormal();
                var section=SectionCatalogService.TryFindByName(p.ColumnSection);
                if(section==null)throw new InvalidOperationException("实际截面目录不存在。");
                var method=ed.GetKeywords(new PromptKeywordOptions("\n指定切面 [点位(Point)/轴向距离(Distance)/三点平面(Plane)] <Point>: ","Point Distance Plane"){AllowNone=true});
                if(method.Status!=PromptStatus.OK&&method.Status!=PromptStatus.None)return;
                string mode=method.Status==PromptStatus.None?"Point":method.StringResult;
                double station,slopeX=0,slopeY=0;
                Vector3d planeNormal=unitAxis;
                if(mode=="Distance")
                {
                    var d=ed.GetDouble(new PromptDoubleOptions($"\n从原始起点沿三维构件轴线距离 (mm，原长 {length:F3}): "){AllowNegative=false,AllowZero=false,AllowNone=false});
                    if(d.Status!=PromptStatus.OK)return;station=d.Value;
                }
                else if(mode=="Plane")
                {
                    var q1=ed.GetPoint("\n指定切面第一点: ");if(q1.Status!=PromptStatus.OK)return;
                    var q2=ed.GetPoint("\n指定切面第二点: ");if(q2.Status!=PromptStatus.OK)return;
                    var q3=ed.GetPoint("\n指定切面第三点: ");if(q3.Status!=PromptStatus.OK)return;
                    var n=(q2.Value-q1.Value).CrossProduct(q3.Value-q1.Value);
                    if(n.Length<1e-8)throw new InvalidOperationException("三个切面点共线。");
                    var normal=n.GetNormal();double nd=normal.DotProduct(unitAxis);
                    if(Math.Abs(nd)<1e-6)throw new InvalidOperationException("切面平行于构件轴线，不能形成完整两段。");
                    station=(q1.Value-start).DotProduct(normal)/nd;
                    planeNormal=nd<0?-normal:normal;
                    var preferred=SectionSolidBuilder.GetPreferredXDirForParams(axisLocal,p);
                    SectionSolidBuilder.GetMemberAxes(axisLocal,preferred,out var x,out var y,out var z);
                    slopeX=normal.DotProduct(x.TransformBy(xf).GetNormal())/nd;
                    slopeY=normal.DotProduct(y.TransformBy(xf).GetNormal())/nd;
                }
                else
                {
                    var q=ed.GetPoint("\n在构件上拾取任意切断位置（投影到轴线）: ");if(q.Status!=PromptStatus.OK)return;
                    var v=q.Value-start;station=v.DotProduct(unitAxis);
                    double distance=(v-unitAxis*station).Length;
                    if(distance>Math.Max(section.H,section.B)*1.5+20)throw new InvalidOperationException("拾取位置离构件截面太远，请重新选择或输入轴向距离。");
                }
                bool keepStart=true;
                if(!keepBoth)
                {
                    var choice=ed.GetKeywords(new PromptKeywordOptions("\n保留哪一端 [起点(Start)/终点(End)]: ","Start End"){AllowNone=false});
                    if(choice.Status!=PromptStatus.OK)return;keepStart=choice.StringResult=="Start";
                }
                if(!MemberStationCutMath.TryPlan(section,column,column?p.Height:p.Span,p.EndPointOffsetZ,station,slopeX,slopeY,
                   p.StartCutYawDeg,p.StartCutPitchDeg,p.EndCutYawDeg,p.EndCutPitchDeg,out var plan,out var error,keepBoth||keepStart,keepBoth||!keepStart))
                    throw new InvalidOperationException(error);
                var first=p.Clone();var second=p.Clone();
                SetStock(first,column,p,plan.FirstStockFraction);
                SetStock(second,column,p,1-plan.SecondStartFraction);
                second.Origin=start+unitAxis*(length*plan.SecondStartFraction);
                first.EndCutYawDeg=plan.FirstEndYawDeg;first.EndCutPitchDeg=plan.FirstEndPitchDeg;
                second.StartCutYawDeg=plan.SecondStartYawDeg;second.StartCutPitchDeg=plan.SecondStartPitchDeg;
                // Any modified geometry must be reassessed: no inherited false approval.
                first.GeometryOnlyUnreviewed=true;second.GeometryOnlyUnreviewed=true;
                var consent=ed.GetKeywords(new PromptKeywordOptions($"\n切面轴向位置 {station:F3} mm；{(keepBoth?"保留两件":"删除未保留侧")}，构件重新标记未工程校核。继续 [Yes/No] <No>: ","Yes No"){AllowNone=true});
                if(consent.Status!=PromptStatus.OK||consent.StringResult!="Yes")return;
                using(var dl=doc.LockDocument())
                using(var solidA=(keepBoth||keepStart)?SteelStructureBuilder.BuildCombinedSolid(first):null)
                using(var solidB=(keepBoth||!keepStart)?SteelStructureBuilder.BuildCombinedSolid(second):null)
                {
                    if(((keepBoth||keepStart)&&solidA==null)||((keepBoth||!keepStart)&&solidB==null))throw new InvalidOperationException("保留段造型失败，原构件保留。");
                    using(var tr=db.TransactionManager.StartTransaction())
                    {
                        var original=tr.GetObject(id,OpenMode.ForWrite) as Solid3d;
                        if(original==null)throw new InvalidOperationException("原构件已不存在。");
                        if(!SteelDataStorage.TryReadParams(original,out var now))throw new InvalidOperationException("原参数已不存在。");
                        CheckIndependent(db,tr,original,now);
                        // Independent ACIS slice of a disposable source clone is the
                        // geometry oracle; the actual saved entities come solely from params.
                        using(var positive=(Solid3d)original.Clone())
                        using(var plane=new Plane(start+unitAxis*station,planeNormal))
                        using(var negative=positive.Slice(plane,true))
                        {
                            if(negative==null)throw new InvalidOperationException("实际切面没有完整切过构件。");
                            double vo=original.MassProperties.Volume,va=negative.MassProperties.Volume,vb=positive.MassProperties.Volume;
                            double tol=Math.Max(.1,vo*1e-6);
                            if(!(vo>0&&va>0&&vb>0)||double.IsNaN(va+vb)||double.IsInfinity(va+vb)||Math.Abs(va+vb-vo)>tol)
                                throw new InvalidOperationException("实际切面体积守恒失败，原构件保留。");
                            if(keepBoth||keepStart)VerifyRebuilt(solidA,negative,tol);
                            if(keepBoth||!keepStart)VerifyRebuilt(solidB,positive,tol);
                        }
                        // Both original and second are written in one transaction.
                        var active=keepStart||keepBoth?first:second;
                        var activeSolid=keepStart||keepBoth?solidA:solidB;
                        SteelStructureBuilder.CopySolidKeepingLook(original,activeSolid);
                        SteelDataStorage.WriteParams(tr,original,active,cacheByHandle:false);
                        ObjectId secondId=ObjectId.Null;
                        if(keepBoth)
                        {
                            var owner=(BlockTableRecord)tr.GetObject(original.OwnerId,OpenMode.ForWrite);
                            second.Tag=UniqueTag(tr,owner,p.Tag);
                            var newSolid=(Solid3d)solidB.Clone();
                            newSolid.Layer=original.Layer;newSolid.Color=original.Color;
                            newSolid.LinetypeId=original.LinetypeId;newSolid.LineWeight=original.LineWeight;newSolid.Transparency=original.Transparency;
                            secondId=owner.AppendEntity(newSolid);tr.AddNewlyCreatedDBObject(newSolid,true);
                            SteelDataStorage.WriteParams(tr,newSolid,second,cacheByHandle:false);
                        }
                        tr.Commit();
                        using(var cache=db.TransactionManager.StartOpenCloseTransaction())
                        {
                            SteelDataStorage.CacheParamsByHandle(cache.GetObject(id,OpenMode.ForRead),active);
                            if(!secondId.IsNull)SteelDataStorage.CacheParamsByHandle(cache.GetObject(secondId,OpenMode.ForRead),second);
                            cache.Commit();
                        }
                    }
                }
                ed.Regen();ed.WriteMessage($"\n[SteelStructureSuite] {(keepBoth?"已打断成两根独立可编辑构件":"已切割并保留指定一侧")}；端切参数已持久化、未经工程校核。\n");
            }
            catch(System.Exception ex)
            {PluginDiagnosticsLog.LogException("MemberStationCut",ex);ed.WriteMessage("\n[SteelStructureSuite] 操作失败："+ex.Message+"\n");}
        }

        private static void VerifyRebuilt(Solid3d rebuilt,Solid3d exact,double tolerance)
        {
            double v=rebuilt.MassProperties.Volume,target=exact.MassProperties.Volume;
            if(!(v>0)||double.IsNaN(v)||double.IsInfinity(v)||Math.Abs(v-target)>tolerance)
                throw new InvalidOperationException("参数化重建体积不匹配真实切面，原构件保留。");
            var a=rebuilt.GeometricExtents;var b=exact.GeometricExtents;
            if(a.MinPoint.DistanceTo(b.MinPoint)>.05||a.MaxPoint.DistanceTo(b.MaxPoint)>.05)
                throw new InvalidOperationException("参数化重建与真实切面包络不一致，原构件保留。");
            // Compare intersection volume, not just envelope and total volume.
            using(var copy=(Solid3d)rebuilt.Clone())
            using(var oracle=(Solid3d)exact.Clone())
            {
                copy.BooleanOperation(BooleanOperationType.BoolIntersect,oracle);
                if(Math.Abs(copy.MassProperties.Volume-v)>tolerance || Math.Abs(copy.MassProperties.Volume-target)>tolerance)
                    throw new InvalidOperationException("重建与独立实际切割几何不同，原构件保留。");
            }
        }

        private static void SetStock(SteelStructureParams dst,bool col,SteelStructureParams source,double fraction)
        {
            if(col)dst.Height=source.Height*fraction;
            else {dst.Span=source.Span*fraction;dst.EndPointOffsetZ=source.EndPointOffsetZ*fraction;}
        }
        private static string UniqueTag(Transaction tr,BlockTableRecord owner,string old)
        {
            var tags=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(ObjectId id in owner)
                if(!id.IsNull&&!id.IsErased&&tr.GetObject(id,OpenMode.ForRead) is Entity e&&SteelDataStorage.TryReadParams(e,out var p))tags.Add(p.Tag??"");
            string prefix=(string.IsNullOrWhiteSpace(old)?"ST":old)+"-B",tag=prefix;int i=2;
            while(tags.Contains(tag))tag=prefix+i++;
            return tag;
        }
        private static void CheckIndependent(Database db,Transaction tr,Solid3d ent,SteelStructureParams p,bool allowMachining=false)
        {
            if(p.MemberTaperEndDiameterMm.HasValue)throw new InvalidOperationException("圆锥管暂不支持分割/加工重映射。");
            if(!allowMachining&&!string.IsNullOrWhiteSpace(p.MemberMachining))
                throw new InvalidOperationException("带孔槽的杆件尚未支持打断后加工站位自动重映射；请先另存/编辑加工参数。");
            if((p.StructureType!=ParametricStructureType.LinearSteelMember&&p.StructureType!=ParametricStructureType.SteelColumn)||
               p.BaseType!=ColumnBaseType.None||p.HasAssemblyGroup||p.UseCurveFrame||
               p.SectionAlign!=SectionAlignment.Center||p.PlanAlign!=PlanBaselineAlignment.Center||
               p.TrimRecords?.Count>0||
               AxisGridStorage.TryReadSourceV2(tr,ent,out _)||AxisGridStorage.TryReadSource(ent,out _,out _))
                throw new InvalidOperationException("首版只支持无柱脚/无轴网/无组合编组/无联动切平的居中独立直杆或立柱。");
            if(ent.GetPersistentReactorIds().Count>0)
                throw new InvalidOperationException("该实体有关联对象；请先解除联动，不静默破坏关系。");
            var owner=tr.GetObject(ent.OwnerId,OpenMode.ForRead) as BlockTableRecord;
            if(owner==null)throw new InvalidOperationException("构件不在可编辑图形空间。");
            string handle=ent.Handle.ToString();
            foreach(ObjectId id in owner)
            {
                if(id==ent.ObjectId||id.IsNull||id.IsErased)continue;
                var e=tr.GetObject(id,OpenMode.ForRead) as Entity;if(e==null)continue;
                if(ConnectionDataStorage.TryReadConnectionData(tr,e,out var conn)&&
                    (string.Equals(conn.MainHandle,handle,StringComparison.OrdinalIgnoreCase)||string.Equals(conn.SecondaryHandle,handle,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("该构件被参数化节点引用；需先解除/迁移连接。");
                if(BraceDataStorage.TryReadBraceData(tr,e,out var brace)&&
                    (string.Equals(brace.ColumnAHandle,handle,StringComparison.OrdinalIgnoreCase)||string.Equals(brace.ColumnBHandle,handle,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("柱间斜撑引用该构件；需先解除/迁移。");
                if(SteelDataStorage.TryReadParams(e,out var other)&&other.TrimRecords?.Any(r=>string.Equals(r.TargetHandle,handle,StringComparison.OrdinalIgnoreCase))==true)
                    throw new InvalidOperationException("其他构件切平记录依赖该构件；需先解除/迁移。");
            }
        }
    }
}
