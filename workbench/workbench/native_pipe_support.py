# SPDX-License-Identifier: GPL-3.0-only
# Port of native PipeSupportBuilder.BuildParts and helpers, commit cfeeb8b.
from .geometry import *

def ResolvePipeOuterDiameter(dn):
    d=max(15.0,dn)
    for lim,od in ((15,21.3),(20,26.9),(25,33.7),(32,42.4),(40,48.3),(50,60.3),(65,76.1),(80,88.9),(100,114.3),(125,141.3),(150,168.3),(200,219.1),(250,273.0),(300,323.9),(350,355.6),(400,406.4),(450,457.0),(500,508.0),(600,610.0)):
        if d<=lim:return od
    return d+16.0

def ResolveUBoltDia(dn):
    if dn<=50:return 8.0
    if dn<=100:return 10.0
    if dn<=200:return 12.0
    if dn<=350:return 16.0
    return 20.0

def ParsePipeSpecs(text,count,default_dn):
    n=max(1,min(12,int(count)));fallback=max(15.0,float(default_dn));parsed=[]
    if text and str(text).strip():
        import re
        for raw in re.split(r"[,，;；\s\t]+",str(text).strip()):
            s=raw.strip()
            if s.lower().startswith("dn"):s=s[2:].strip()
            try:v=float(s)
            except ValueError:continue
            if math.isfinite(v) and 15.0<=v<=2000.0:parsed.append(v)
    return [parsed[min(i,len(parsed)-1)] if parsed else fallback for i in range(n)]

def ParsePipeSpacings(text,gap_count,default_spacing=0.0):
    if gap_count<=0:return []
    parsed=[]
    if text and str(text).strip():
        import re
        for raw in re.split(r"[,，;；\s\t]+",str(text).strip()):
            try:v=float(raw.strip())
            except ValueError:continue
            if math.isfinite(v) and v>0:parsed.append(v)
    if not parsed:
        return [default_spacing]*gap_count if default_spacing>20.0 else []
    return [parsed[min(i,len(parsed)-1)] for i in range(gap_count)]

def ComputePipePositionsX(x_start,x_end,count,spacings):
    xs=[];n=max(1,min(12,int(count)));span=max(100.0,x_end-x_start);mid=(x_start+x_end)*.5
    if n==1:return [mid],False
    if spacings:
        gaps=[];total=0.0;all_pos=True
        for i in range(n-1):
            g=spacings[min(i,len(spacings)-1)]
            if g<=0 or not math.isfinite(g):all_pos=False;break
            gaps.append(g);total+=g
        if all_pos and total>0:
            max_total=span*.92;scaled=False
            if total>max_total:
                scale=max_total/total;gaps=[g*scale for g in gaps];total=max_total;scaled=True
            x0=mid-total*.5;xs=[x0];cur=x0
            for g in gaps:cur+=g;xs.append(cur)
            return xs,scaled
    margin=min(150.0,span*.16);usable=max(80.0,span-margin*2)
    return [x_start+margin+usable*i/(n-1) for i in range(n)],False

def ResolvePipePositionsX(p,x_start,x_end):
    if x_end<x_start:
        mid=(x_start+x_end)*.5;x_start=mid;x_end=mid
    pipe_cnt=int(p.PipeCount or 1)
    spacing=float(getattr(p,"PipeSpacing",0.0) or 0.0)
    if getattr(p,"PipeSpacingsText","") and str(p.PipeSpacingsText).strip():
        gaps=ParsePipeSpacings(p.PipeSpacingsText,max(0,min(12,pipe_cnt)-1),spacing)
        xs,_=ComputePipePositionsX(x_start,x_end,pipe_cnt,gaps)
    elif spacing>20.0 and pipe_cnt>1:
        xs,_=ComputePipePositionsX(x_start,x_end,pipe_cnt,[spacing]*(pipe_cnt-1))
    else:
        xs,_=ComputePipePositionsX(x_start,x_end,pipe_cnt,None)
    return xs

def GetRootPlateThickness(root,ref_sec_h):
    if root=="WeldedToSteel":return 0.0
    return 14.0 if ref_sec_h>=160.0 else (12.0 if ref_sec_h>=100.0 else 10.0)

def GetRootBoltDia(root,ref_sec_h):
    if root=="GroundAnchorPlate":return 20.0 if ref_sec_h>=160.0 else 16.0
    if root=="WallChemicalPlate":return 16.0 if ref_sec_h>=160.0 else 12.0
    return 16.0 if ref_sec_h>=160.0 else 12.0

def _root_fastener_role(root):
    return {"WallExpansionPlate":"膨胀螺栓","WallChemicalPlate":"化学锚栓","GroundAnchorPlate":"地脚螺栓","EmbeddedPlate":"预埋锚筋"}.get(root,"锚栓")

def _root_fastener_spec(root,dia,length):
    return f"Φ{dia:.0f}x{length:.0f}" if root=="EmbeddedPlate" else f"M{dia:.0f}x{length:.0f}"

def _small_sec(d):
    return Section("临时截面","",float(d),float(d),0.0,0.0)

def _cylinder_part(parts,role,spec,p0,p1,radius):
    p0=vec(p0);p1=vec(p1);length=float(np.linalg.norm(p1-p0))
    if length<2.0:return
    r=max(2.5,float(radius))
    add(parts,role,spec,cylinder_axis(p0,p1,r),p0,p1,"member")

def _box_part(parts,role,spec,center,sx,sy,sz):
    c=vec(center);s=np.array([max(4.0,float(sx)),max(4.0,float(sy)),max(4.0,float(sz))])
    solid=checked(Manifold.cube(tuple(s),True).translate(tuple(c)),role)
    add(parts,role,spec,solid,c-np.array([0,0,s[2]*.5]),c+np.array([0,0,s[2]*.5]),"plate")

def _wall_root_plate(parts,center_on_wall,sec,plate_t,root):
    size_z=max(sec.H+140.0,200.0);size_y=max(sec.B+140.0,200.0)
    role="墙面预埋钢板" if root=="EmbeddedPlate" else "墙面生根锚板"
    c=vec(center_on_wall)+np.array([plate_t*.5,0,0])
    solid=checked(Manifold.cube((max(4.0,plate_t),size_y,size_z),True).translate(tuple(c)),role)
    add(parts,role,f"PL{plate_t:.0f}x{size_y:.0f}x{size_z:.0f}",solid,center_on_wall,vec(center_on_wall)+np.array([plate_t,0,0]),"plate")
    dia=GetRootBoltDia(root,sec.H);anchor_len=180.0 if root=="EmbeddedPlate" else 120.0
    iy=size_y*.5-40.0;iz=size_z*.5-40.0
    bolt_role=_root_fastener_role(root);bolt_sec=_root_fastener_spec(root,dia,anchor_len)
    for sy in (-1.0,1.0):
        for sz in (-1.0,1.0):
            p0=vec(center_on_wall)+np.array([-anchor_len,sy*iy,sz*iz])
            p1=vec(center_on_wall)+np.array([plate_t+(0.0 if root=="EmbeddedPlate" else 28.0),sy*iy,sz*iz])
            _cylinder_part(parts,bolt_role,bolt_sec,p0,p1,dia*.5)

def _horizontal_root_plate(parts,face_center,sec,plate_t,root,top_mounted):
    size_x=max(sec.H+140.0,200.0);size_y=max(sec.B+140.0,200.0)
    role=("顶面预埋钢板" if top_mounted else "地面预埋钢板") if root=="EmbeddedPlate" else ("顶面生根锚板" if top_mounted else "柱脚锚固底板")
    bottom=vec(face_center)-np.array([0,0,plate_t]) if top_mounted else vec(face_center)
    AddBasePlate(parts,role,bottom,size_x,size_y,plate_t)
    dia=GetRootBoltDia(root,sec.H)
    anchor_len=180.0 if root=="EmbeddedPlate" else (200.0 if root=="GroundAnchorPlate" else 120.0)
    ix=size_x*.5-40.0;iy=size_y*.5-40.0
    bolt_role=_root_fastener_role(root);bolt_sec=_root_fastener_spec(root,dia,anchor_len)
    protrude=0.0 if root=="EmbeddedPlate" else 32.0
    for sx in (-1.0,1.0):
        for sy in (-1.0,1.0):
            if top_mounted:
                p0=vec(face_center)+np.array([sx*ix,sy*iy,-plate_t-protrude])
                p1=vec(face_center)+np.array([sx*ix,sy*iy,anchor_len])
            else:
                p0=vec(face_center)+np.array([sx*ix,sy*iy,-anchor_len])
                p1=vec(face_center)+np.array([sx*ix,sy*iy,plate_t+protrude])
            _cylinder_part(parts,bolt_role,bolt_sec,p0,p1,dia*.5)

def AddClampsOnBeam(parts,p,beam,x_min,x_max,beam_top_z):
    clamp=getattr(p,"PipeClamp","UBolt")
    if clamp=="None":return
    beam_h=max(beam.H,40.0)
    xs=ResolvePipePositionsX(p,x_min,x_max)
    dn_default=float(getattr(p,"PipeNominalDia",100.0) or 100.0)
    dns=ParsePipeSpecs(getattr(p,"PipeSpecsText",""),len(xs),dn_default)
    for pipe_idx,cx in enumerate(xs):
        dn=dns[pipe_idx];od=ResolvePipeOuterDiameter(dn);r=od*.5
        rod_dia=ResolveUBoltDia(dn);rod_r=rod_dia*.5;pipe_center_z=beam_top_z+r
        if clamp=="UBolt":
            leg_x=r+rod_r+2.0;leg_bottom_z=beam_top_z-beam_h-28.0;spec=f"U型管卡 DN{dn:.0f} (M{rod_dia:.0f})"
            _cylinder_part(parts,"U型管卡",spec,P(cx-leg_x,0,leg_bottom_z),P(cx-leg_x,0,pipe_center_z),rod_r)
            _cylinder_part(parts,"U型管卡",spec,P(cx+leg_x,0,leg_bottom_z),P(cx+leg_x,0,pipe_center_z),rod_r)
            _cylinder_part(parts,"U型管卡螺母",f"M{rod_dia:.0f}",P(cx-leg_x,0,beam_top_z-beam_h-rod_dia*1.1),P(cx-leg_x,0,beam_top_z-beam_h),rod_dia*.9)
            _cylinder_part(parts,"U型管卡螺母",f"M{rod_dia:.0f}",P(cx+leg_x,0,beam_top_z-beam_h-rod_dia*1.1),P(cx+leg_x,0,beam_top_z-beam_h),rod_dia*.9)
            arc=revolved_circular_arc(P(cx,0,pipe_center_z),-Vector3d.YAxis,Vector3d.XAxis,leg_x,rod_r,0.0,math.pi)
            add(parts,"U型管卡",spec,arc,P(cx-leg_x,0,pipe_center_z),P(cx+leg_x,0,pipe_center_z),"member")
        elif clamp=="DoubleBoltClamp":
            band_t=max(4.0,rod_dia*.5);band_w=max(26.0,rod_dia*2.6);spec=f"双螺栓管夹 DN{dn:.0f}"
            ring=revolved_rect_arc(P(cx,0,pipe_center_z),-Vector3d.YAxis,Vector3d.XAxis,r+1.0,band_t,band_w,0.0,2*math.pi)
            add(parts,"双螺栓管夹",spec,ring,P(cx-r,0,pipe_center_z),P(cx+r,0,pipe_center_z),"plate")
            _box_part(parts,"双螺栓管夹",spec,P(cx,0,beam_top_z+band_t),r*2.0+76.0,band_w,band_t*2.0)
            for sgn in (-1.0,1.0):
                bx=cx+sgn*(r+band_t+18.0)
                _cylinder_part(parts,"管夹紧固螺栓",f"M{rod_dia:.0f}",P(bx,0,beam_top_z-beam_h-22.0),P(bx,0,beam_top_z+band_t*2.0+18.0),rod_r)
        elif clamp=="GuideStop":
            stop_h=min(100.0,max(45.0,r*.55));stop_t=10.0;stop_y=max(beam.B,60.0);spec=f"导向限位块 DN{dn:.0f}"
            for sgn in (-1.0,1.0):
                sx=cx+sgn*(r+stop_t*.5+3.0)
                _box_part(parts,"导向限位块",spec,P(sx,0,beam_top_z+stop_h*.5),stop_t,stop_y,stop_h)

def BuildPipeSupportParts(parts,col_prof,beam_prof,brace_prof,p):
    if parts is None or p is None:return
    span=max(float(p.Span),250.0);h=max(float(p.Height),250.0)
    beam=beam_prof or col_prof;col=col_prof or beam_prof;brace=brace_prof or beam
    key=p.StructureType;root=getattr(p,"SupportRoot","WallExpansionPlate")
    plate_t=GetRootPlateThickness(root,max(col.H,beam.H))
    raw_dn=getattr(p,"PipeNominalDia",100.0)
    dn0=max(15.0,float(raw_dn)) if raw_dn else 100.0
    inverted=bool(getattr(p,"SupportInverted",False))
    length_val=float(getattr(p,"Length",200.0) or 200.0)
    sub_val=float(getattr(p,"SubHeight",100.0) or 100.0)

    if key=="PipeCantileverSupport":
        start_x=plate_t
        AddMember(parts,"悬臂横梁",beam,P(start_x,0,0),P(span,0,0))
        if root!="WeldedToSteel":_wall_root_plate(parts,P(0,0,0),beam,plate_t,root)
        AddClampsOnBeam(parts,p,beam,start_x+60.0,span-60.0,beam.H*.5)
    elif key=="PipeTriangularSupport":
        start_x=plate_t;beam_z=0.0 if inverted else h;brace_root_z=h if inverted else 0.0
        brace_end_x=max(start_x+120.0,span*.86)
        brace_end_z=beam_z+beam.H*.45 if inverted else beam_z-beam.H*.45
        AddMember(parts,"三角架横梁",beam,P(start_x,0,beam_z),P(span,0,beam_z))
        AddMember(parts,"三角架斜拉杆" if inverted else "三角架斜撑",brace,P(start_x,0,brace_root_z),P(brace_end_x,0,brace_end_z))
        if root!="WeldedToSteel":
            _wall_root_plate(parts,P(0,0,beam_z),beam,plate_t,root)
            _wall_root_plate(parts,P(0,0,brace_root_z),brace,plate_t,root)
        AddClampsOnBeam(parts,p,beam,start_x+60.0,span-60.0,beam_z+beam.H*.5)
    elif key=="PipeLFrameSupport":
        if not inverted:
            AddMember(parts,"L形架立柱",col,P(0,0,plate_t),P(0,0,h))
            AddMember(parts,"L形架横担",beam,P(0,0,h),P(span,0,h))
            if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,0),col,plate_t,root,False)
            AddClampsOnBeam(parts,p,beam,col.H*.5+40.0,span-50.0,h+beam.H*.5)
        else:
            AddMember(parts,"倒L形架立杆",col,P(0,0,0),P(0,0,max(80.0,h-plate_t)))
            AddMember(parts,"倒L形架横担",beam,P(0,0,0),P(span,0,0))
            if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,h),col,plate_t,root,True)
            AddClampsOnBeam(parts,p,beam,col.H*.5+40.0,span-50.0,beam.H*.5)
    elif key=="PipeTFrameSupport":
        half_span=span*.5
        if not inverted:
            AddMember(parts,"T形架立柱",col,P(0,0,plate_t),P(0,0,h))
            AddMember(parts,"T形架横担",beam,P(-half_span,0,h),P(half_span,0,h))
            if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,0),col,plate_t,root,False)
            AddClampsOnBeam(parts,p,beam,-half_span+50.0,half_span-50.0,h+beam.H*.5)
        else:
            AddMember(parts,"倒T形架立杆",col,P(0,0,0),P(0,0,max(80.0,h-plate_t)))
            AddMember(parts,"倒T形架横担",beam,P(-half_span,0,0),P(half_span,0,0))
            if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,h),col,plate_t,root,True)
            AddClampsOnBeam(parts,p,beam,-half_span+50.0,half_span-50.0,beam.H*.5)
    elif key=="PipePortalSupport":
        if not inverted:
            AddMember(parts,"门架左立柱",col,P(0,0,plate_t),P(0,0,h))
            AddMember(parts,"门架右立柱",col,P(span,0,plate_t),P(span,0,h))
            AddMember(parts,"门架横梁",beam,P(0,0,h),P(span,0,h))
            if root!="WeldedToSteel":
                _horizontal_root_plate(parts,P(0,0,0),col,plate_t,root,False)
                _horizontal_root_plate(parts,P(span,0,0),col,plate_t,root,False)
            AddClampsOnBeam(parts,p,beam,col.H*.5+40.0,span-col.H*.5-40.0,h+beam.H*.5)
        else:
            col_top=max(80.0,h-plate_t)
            AddMember(parts,"倒门架左立杆",col,P(0,0,0),P(0,0,col_top))
            AddMember(parts,"倒门架右立杆",col,P(span,0,0),P(span,0,col_top))
            AddMember(parts,"倒门架横梁",beam,P(0,0,0),P(span,0,0))
            if root!="WeldedToSteel":
                _horizontal_root_plate(parts,P(0,0,h),col,plate_t,root,True)
                _horizontal_root_plate(parts,P(span,0,h),col,plate_t,root,True)
            AddClampsOnBeam(parts,p,beam,col.H*.5+40.0,span-col.H*.5-40.0,beam.H*.5)
    elif key=="PipeSingleRodHanger":
        dn=max(15.0,dn0);od=ResolvePipeOuterDiameter(dn);r_pipe=od*.5
        rod_dia=max(10.0,ResolveUBoltDia(dn)+2.0);rod_r=rod_dia*.5
        band_t=max(4.0,rod_dia*.45);band_w=max(28.0,rod_dia*2.5)
        top_lug_z=r_pipe+band_t+28.0;rod_top_z=max(top_lug_z+80.0,h-plate_t)
        if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,h),_small_sec(80.0),plate_t,root,True)
        _cylinder_part(parts,"全螺纹吊杆",f"M{rod_dia:.0f}x{rod_top_z-top_lug_z:.0f}",P(0,0,top_lug_z),P(0,0,rod_top_z),rod_r)
        _cylinder_part(parts,"调节螺母",f"M{rod_dia:.0f}",P(0,0,top_lug_z+12.0),P(0,0,top_lug_z+12.0+rod_dia*.9),rod_dia*.95)
        _cylinder_part(parts,"调节螺母",f"M{rod_dia:.0f}",P(0,0,rod_top_z-rod_dia*1.2),P(0,0,rod_top_z-rod_dia*.3),rod_dia*.95)
        band=revolved_rect_arc(P.Origin,-Vector3d.YAxis,Vector3d.XAxis,r_pipe+1.0,band_t,band_w,0.0,2*math.pi)
        add(parts,"单杆吊架管夹",f"管夹 DN{dn:.0f}",band,P(-r_pipe,0,0),P(r_pipe,0,0),"plate")
        _box_part(parts,"管夹吊耳",f"PL{band_t*2:.0f}x{band_w:.0f}x40",P(0,0,r_pipe+band_t+14.0),band_t*2.5,band_w,34.0)
    elif key=="PipeDoubleRodHanger":
        rod_dia=max(10.0,ResolveUBoltDia(dn0)+2.0);rod_r=rod_dia*.5
        rod_top_z=max(120.0,h-plate_t);rod_bot_z=-beam.H*.5-30.0;rod_inset=min(80.0,span*.12)
        AddMember(parts,"双杆吊架横担",beam,P(0,0,0),P(span,0,0))
        for rx in (rod_inset,span-rod_inset):
            _cylinder_part(parts,"全螺纹吊杆",f"M{rod_dia:.0f}x{rod_top_z-rod_bot_z:.0f}",P(rx,0,rod_bot_z),P(rx,0,rod_top_z),rod_r)
            _cylinder_part(parts,"锁紧螺母",f"M{rod_dia:.0f}",P(rx,0,-beam.H*.5-rod_dia*1.1),P(rx,0,-beam.H*.5),rod_dia*.95)
            if root!="WeldedToSteel":_horizontal_root_plate(parts,P(rx,0,h),_small_sec(80.0),plate_t,root,True)
        AddClampsOnBeam(parts,p,beam,rod_inset+40.0,span-rod_inset-40.0,beam.H*.5)
    elif key=="PipeTrunnionSupport":
        dn=max(50.0,dn0);main_od=ResolvePipeOuterDiameter(dn);main_r=main_od*.5
        leg_od=min(main_od*.85,max(48.0,col.H));leg_r=leg_od*.5
        leg_wall=max(3.5,min(leg_r*.3,col.Tw if col.Tw>1.0 else 5.0))
        top_cut_z=h;raw_top_z=top_cut_z+main_r*.6;leg_h=max(100.0,raw_top_z-plate_t)
        outer=cylinder_axis(P(0,0,plate_t),P(0,0,plate_t+leg_h),leg_r)
        inner=cylinder_axis(P(0,0,plate_t-10.0),P(0,0,plate_t+leg_h+10.0),leg_r-leg_wall)
        leg_solid=checked(outer-inner,"耳轴圆管支腿")
        pipe_cutter=cylinder_axis(P(0,-1.5*leg_od,top_cut_z+main_r),P(0,1.5*leg_od,top_cut_z+main_r),main_r)
        cut=checked(leg_solid-pipe_cutter,"耳轴圆弧口")
        add(parts,"耳轴圆管支腿",f"P{leg_od:.0f}x{leg_wall:.1f}",cut,P(0,0,plate_t),P(0,0,top_cut_z),"member")
        if root!="WeldedToSteel":_horizontal_root_plate(parts,P.Origin,_small_sec(leg_od),plate_t,root,False)
    elif key=="PipeAdjustableSupport":
        dn=max(50.0,dn0);main_od=ResolvePipeOuterDiameter(dn);main_r=main_od*.5
        sleeve_od=max(60.0,min(main_od*.65,col.H));sleeve_r=sleeve_od*.5
        screw_r=max(14.0,sleeve_r*.42);saddle_t=max(8.0,plate_t*.75)
        saddle_len=max(140.0,min(300.0,main_od*.9))
        total_h=max(200.0,h);sleeve_top_z=plate_t+(total_h-plate_t)*.62;screw_top_z=total_h-saddle_t
        _cylinder_part(parts,"可调架外套管",f"P{sleeve_od:.0f}x5",P(0,0,plate_t),P(0,0,sleeve_top_z),sleeve_r)
        _cylinder_part(parts,"调节丝杆",f"Tr{screw_r*2:.0f}x{screw_top_z-sleeve_top_z:.0f}",P(0,0,sleeve_top_z),P(0,0,screw_top_z),screw_r)
        _cylinder_part(parts,"调节螺母",f"Tr{screw_r*2:.0f}",P(0,0,sleeve_top_z),P(0,0,sleeve_top_z+28.0),screw_r*1.65)
        pipe_center_z=total_h+main_r;half_wrap=math.radians(60.0)
        saddle=revolved_rect_arc(P(0,0,pipe_center_z),-Vector3d.YAxis,Vector3d.XAxis,main_r,saddle_t,saddle_len,-math.pi*.5-half_wrap,half_wrap*2.0)
        add(parts,"弧形管托板",f"PL{saddle_t:.0f}x{saddle_len:.0f} (DN{dn:.0f})",saddle,P(0,-saddle_len*.5,total_h),P(0,saddle_len*.5,total_h),"plate")
        if root!="WeldedToSteel":_horizontal_root_plate(parts,P.Origin,_small_sec(sleeve_od),plate_t,root,False)
    elif key in ("PipeSpringHanger","PipeConstantSpringHanger"):
        is_const=key=="PipeConstantSpringHanger";dn=max(50.0,dn0 if dn0>0 else 200.0)
        od=ResolvePipeOuterDiameter(dn);pipe_r=od*.5;total_h=max(600.0,h)
        rod_dia=max(14.0,ResolveUBoltDia(dn)+4.0);casing_r=max(rod_dia*2.6,85.0 if is_const else 65.0)
        casing_h=max(180.0,min(total_h*.30,length_val if length_val>100.0 else 320.0))
        flange_t=max(12.0,plate_t);casing_center_z=pipe_r+max(220.0,total_h*.52)
        casing_bot_z=casing_center_z-casing_h*.5;casing_top_z=casing_center_z+casing_h*.5
        top_z=max(casing_top_z+180.0,total_h)
        if is_const:
            _box_part(parts,"恒力弹簧主箱体",f"PH/LH {casing_r*2.2:.0f}x{casing_r*1.8:.0f}x{casing_h:.0f}",P(0,0,casing_center_z),casing_r*2.4,casing_r*1.8,casing_h)
            _box_part(parts,"恒力杠杆摇臂",f"PL{flange_t:.0f}x{casing_r*2.8:.0f}",P(casing_r*.6,0,casing_bot_z-35.0),casing_r*2.8,casing_r*.6,48.0)
        else:
            _cylinder_part(parts,"可变弹簧外筒",f"VS/TD Ø{casing_r*2:.0f}x{casing_h:.0f}",P(0,0,casing_bot_z),P(0,0,casing_top_z),casing_r)
        _cylinder_part(parts,"弹簧顶法兰",f"PL{flange_t:.0f} Ø{(casing_r+20)*2:.0f}",P(0,0,casing_top_z),P(0,0,casing_top_z+flange_t),casing_r+20.0)
        _cylinder_part(parts,"弹簧底法兰",f"PL{flange_t:.0f} Ø{(casing_r+20)*2:.0f}",P(0,0,casing_bot_z-flange_t),P(0,0,casing_bot_z),casing_r+20.0)
        _cylinder_part(parts,"上部生根吊杆",f"M{rod_dia:.0f}",P(0,0,casing_top_z+flange_t),P(0,0,top_z),rod_dia*.5)
        _cylinder_part(parts,"下部承重吊杆",f"M{rod_dia:.0f}",P(0,0,pipe_r+20.0),P(0,0,casing_bot_z-flange_t),rod_dia*.5)
        _cylinder_part(parts,"调节花篮螺母",f"M{rod_dia:.0f} 花篮",P(0,0,pipe_r+60.0),P(0,0,pipe_r+130.0),rod_dia*.95)
        ring=revolved_rect_arc(P.Origin,-Vector3d.YAxis,Vector3d.XAxis,pipe_r,max(8.0,flange_t*.7),max(45.0,rod_dia*2.5),0.0,2*math.pi)
        add(parts,"弹簧吊架管夹",f"DN{dn:.0f} 抱箍",ring,P(0,-25,0),P(0,25,0),"plate")
        if root!="WeldedToSteel":_horizontal_root_plate(parts,P(0,0,top_z),_small_sec(casing_r*2.0),flange_t,root,True)
    elif key in ("PipeGuideStopSupport","PipeAnchorFixedSupport"):
        is_anchor=key=="PipeAnchorFixedSupport";dn=max(50.0,dn0 if dn0>0 else 250.0)
        od=ResolvePipeOuterDiameter(dn);pipe_r=od*.5;shoe_h=max(100.0,h)
        shoe_l=max(220.0,length_val if length_val>100.0 else 360.0)
        base_w=max(od+160.0,span);t=max(12.0,sub_val if 6.0<sub_val<=40.0 else plate_t)
        _box_part(parts,"固定支座底板" if is_anchor else "导向支座底板",f"PL{t:.0f}x{base_w:.0f}x{shoe_l:.0f}",P(0,0,t*.5),base_w,shoe_l,t)
        web_h=max(60.0,shoe_h-t)
        _box_part(parts,"管托承重腹板",f"PL{t:.0f}x{shoe_l:.0f}x{web_h:.0f}",P(0,0,t+web_h*.5),t,shoe_l*.9,web_h)
        guide_x=max(pipe_r*.72,base_w*.34);guide_h=web_h+pipe_r*.75 if is_anchor else max(80.0,web_h*.85)
        _box_part(parts,"左侧固定挡板" if is_anchor else "左侧导向挡板",f"PL{t:.0f}x{shoe_l*.75:.0f}x{guide_h:.0f}",P(-guide_x,0,t+guide_h*.5),t*1.2,shoe_l*.75,guide_h)
        _box_part(parts,"右侧固定挡板" if is_anchor else "右侧导向挡板",f"PL{t:.0f}x{shoe_l*.75:.0f}x{guide_h:.0f}",P(guide_x,0,t+guide_h*.5),t*1.2,shoe_l*.75,guide_h)
        if is_anchor:
            _box_part(parts,"轴向止推挡板(前)",f"PL{t:.0f}x{base_w*.65:.0f}x{web_h:.0f}",P(0,shoe_l*.42,t+web_h*.5),base_w*.65,t,web_h)
            _box_part(parts,"轴向止推挡板(后)",f"PL{t:.0f}x{base_w*.65:.0f}x{web_h:.0f}",P(0,-shoe_l*.42,t+web_h*.5),base_w*.65,t,web_h)
        arc=revolved_rect_arc(P(0,0,shoe_h+pipe_r),-Vector3d.YAxis,Vector3d.XAxis,pipe_r,t*.8,shoe_l*.92,-math.pi*.5-math.pi/3.0,math.pi*2.0/3.0)
        add(parts,"固定鞍形抱板" if is_anchor else "导向管托弧板",f"PL{t*.8:.0f} (DN{dn:.0f})",arc,P(0,-shoe_l*.45,shoe_h),P(0,shoe_l*.45,shoe_h),"plate")
    elif key=="PipeSlidingPtfeShoe":
        dn=max(50.0,dn0 if dn0>0 else 250.0);od=ResolvePipeOuterDiameter(dn);pipe_r=od*.5
        shoe_h=max(120.0,h);shoe_l=max(260.0,length_val if length_val>100.0 else 420.0)
        base_w=max(od*1.15,span);t=max(10.0,plate_t)
        _box_part(parts,"不锈钢镜面底板",f"PL{t:.0f}x{base_w:.0f}x{shoe_l:.0f}",P(0,0,t*.5),base_w,shoe_l,t)
        _box_part(parts,"PTFE聚四氟乙烯滑板",f"PTFE6x{base_w*.82:.0f}x{shoe_l*.82:.0f}",P(0,0,t+4.0),base_w*.82,shoe_l*.82,8.0)
        body_bot_z=t+8.0;body_h=max(60.0,shoe_h-body_bot_z)
        _box_part(parts,"PTFE管托主腹板",f"PL{t:.0f}x{shoe_l*.88:.0f}x{body_h:.0f}",P(0,0,body_bot_z+body_h*.5),t,shoe_l*.88,body_h)
        _box_part(parts,"管托端加劲肋(前)",f"PL{t:.0f}x{base_w*.55:.0f}x{body_h:.0f}",P(0,shoe_l*.36,body_bot_z+body_h*.5),base_w*.55,t,body_h)
        _box_part(parts,"管托端加劲肋(后)",f"PL{t:.0f}x{base_w*.55:.0f}x{body_h:.0f}",P(0,-shoe_l*.36,body_bot_z+body_h*.5),base_w*.55,t,body_h)
        arc=revolved_rect_arc(P(0,0,shoe_h+pipe_r),-Vector3d.YAxis,Vector3d.XAxis,pipe_r,max(8.0,t*.8),shoe_l*.9,-math.pi*.5-math.pi/3.0,math.pi*2.0/3.0)
        add(parts,"管托弧形鞍板",f"PL{t:.0f} (DN{dn:.0f})",arc,P(0,-shoe_l*.45,shoe_h),P(0,shoe_l*.45,shoe_h),"plate")
    elif key=="PipeRiserClampSupport":
        dn=max(50.0,dn0 if dn0>0 else 250.0);od=ResolvePipeOuterDiameter(dn);pipe_r=od*.5
        clamp_w=max(od+280.0,span);clamp_h=max(80.0,min(220.0,h));band_t=max(12.0,plate_t)
        band=revolved_rect_arc(P(0,0,clamp_h*.5),Vector3d.ZAxis,Vector3d.XAxis,pipe_r,band_t,clamp_h,0.0,2*math.pi)
        add(parts,"立管承重环箍",f"F1/F4 PL{band_t:.0f}x{clamp_h:.0f} (DN{dn:.0f})",band,P(0,0,0),P(0,0,clamp_h),"plate")
        ear_len=max(120.0,(clamp_w-od)*.5)
        _box_part(parts,"立管支承耳板(左)",f"PL{band_t*2:.0f}x{ear_len:.0f}x{clamp_h:.0f}",P(-(pipe_r+ear_len*.5),0,clamp_h*.5),ear_len,band_t*2.2,clamp_h)
        _box_part(parts,"立管支承耳板(右)",f"PL{band_t*2:.0f}x{ear_len:.0f}x{clamp_h:.0f}",P(pipe_r+ear_len*.5,0,clamp_h*.5),ear_len,band_t*2.2,clamp_h)
        _box_part(parts,"立管防滑焊块(前)",f"PL{band_t:.0f}x50x{clamp_h*.7:.0f}",P(0,pipe_r+band_t*.5,clamp_h+20.0),40.0,band_t*1.5,40.0)
        _box_part(parts,"立管防滑焊块(后)",f"PL{band_t:.0f}x50x{clamp_h*.7:.0f}",P(0,-(pipe_r+band_t*.5),clamp_h+20.0),40.0,band_t*1.5,40.0)
    elif key=="PipeSwayBraceSnubber":
        dn=max(50.0,dn0 if dn0>0 else 250.0);od=ResolvePipeOuterDiameter(dn);pipe_r=od*.5
        brace_l=max(500.0,span);tube_r=max(24.0,min(65.0,col.H*.4));clevis_t=max(14.0,plate_t)
        _box_part(parts,"拉撑生根底板",f"PL{clevis_t:.0f}x240x240",P(clevis_t*.5,0,0),clevis_t,240.0,240.0)
        _box_part(parts,"后端球铰耳座",f"PL{clevis_t:.0f}x90x100",P(clevis_t+45.0,0,0),90.0,60.0,100.0)
        body_start=clevis_t+80.0;body_end=max(body_start+180.0,brace_l-pipe_r-90.0)
        _cylinder_part(parts,"刚性拉撑主套筒",f"A6/B4 Ø{tube_r*2:.0f}",P(body_start+(body_end-body_start)*.15,0,0),P(body_end-(body_end-body_start)*.15,0,0),tube_r)
        _cylinder_part(parts,"调节拉杆与球铰轴",f"M{tube_r:.0f}",P(clevis_t+40.0,0,0),P(brace_l-pipe_r,0,0),tube_r*.52)
        band=revolved_rect_arc(P(brace_l,0,0),-Vector3d.YAxis,Vector3d.XAxis,pipe_r,max(10.0,clevis_t*.75),60.0,0.0,2*math.pi)
        add(parts,"拉撑管端抱箍",f"DN{dn:.0f} 管夹",band,P(brace_l,-30,0),P(brace_l,30,0),"plate")
    else:
        raise NotImplementedError(f"PipeSupportBuilder 未实现类型：{key}")
