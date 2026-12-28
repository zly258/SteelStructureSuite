# SPDX-License-Identifier: GPL-3.0-only
"""Strict explicit stock-leaf bore/slot preview (matches MemberMachiningGeometry)."""
import math
from dataclasses import dataclass
import numpy as np
from .geometry import member_profile_support, frame, vec, circle, rect, transformed, checked, circular_stock_segments

CLEARANCE=.05

@dataclass(frozen=True)
class Feature:
    kind: str
    face: str
    normal_x: bool
    center: float
    thickness: float
    station: float
    offset: float
    diameter: float
    length: float
    angle: float
    clipped_area: float=0.
    cutter_center: tuple=()
    cutter_axis: tuple=()
    cutter_length: float=0.
    fishmouth_volume: float=0.

    @property
    def rectangle(self):return self.kind in ("R","N")
    @property
    def axial_half(self):return self.length/2 if self.rectangle else abs(math.cos(math.radians(self.angle)))*self.half+self.diameter/2
    @property
    def trans_half(self):return self.diameter/2 if self.rectangle else abs(math.sin(math.radians(self.angle)))*self.half+self.diameter/2
    @property
    def half(self):return (self.length-self.diameter)/2
    @property
    def volume(self):return self.fishmouth_volume if self.kind=="F" else (self.clipped_area if self.rectangle else math.pi*self.diameter**2/4+(self.length-self.diameter)*self.diameter)*self.thickness

def face_data(s,face):
    if s.HasRoundedColdFormedProfile:
        from .tapered_channel import edges
        edges(s)
        if face!="Web":raise ValueError("真实冷弯卷边截面仅支持平面腹板加工")
        a=s.H/2-s.Tw-s.RootRadiusMm
        return False,(-s.B/2+s.Tw/2 if s.Shape=="ColdFormedC" else 0.),s.Tw,-a,a,None
    if s.HasRoundedTube:raise ValueError("Rounded tube face machining is not yet validated")
    if s.HasTaperedChannel and not s.HasParallelRolledRootFillets:
        if face!="Web":raise ValueError("Only exact constant-thickness tapered-section web may be machined")
        from .tapered_channel import edges
        channel=s.Shape=="Channel"
        inner=-s.B/2+s.Tw if channel else s.Tw/2
        lo,hi=-math.inf,math.inf
        es=edges(s)
        for y in ((inner,) if channel else (-inner,inner)):
            m=[sorted((a[0],b[0])) for a,b,c,r,w in es if r==0 and abs(a[1]-y)<1e-8 and abs(b[1]-y)<1e-8 and abs(b[0]-a[0])>1e-8]
            if len(m)!=1:raise ValueError("Unrecognized exact web boundary")
            lo=max(lo,m[0][0]);hi=min(hi,m[0][1])
        if not lo<hi:raise ValueError("Empty exact web boundary")
        return False,-s.B/2+s.Tw/2 if channel else 0.,s.Tw,lo,hi,None
    root=0.
    if s.HasParallelRolledRootFillets:
        from .tapered_channel import edges
        edges(s);root=s.RootRadiusMm
    h,b,tw,tf=s.H/2,s.B/2,s.Tw,s.Tf or s.Tw
    tf2,b2=s.Tf2 or tf,s.B2/2 or b
    angle=s.Shape in ("Angle","UnequalAngle")
    tee=s.Shape in ("TBeam","WeldedTBeam")
    channel=s.Shape in ("Channel","ColdFormedU")
    unequal=s.Shape=="WeldedHBeamUnequal"
    ih=s.Shape in ("HBeam","IBeam","WeldedHBeam","WeldedHBeamUnequal")
    if angle:
        if face=="LegH":return False,-b+tw/2,tw,-h+tw,h,None
        if face=="LegB":return True,-h+tw/2,tw,-b+tw,b,None
    elif tee or channel or ih:
        if face=="Web":return False,-b+tw/2 if channel else 0.,tw,-h if tee else -h+(tf2 if unequal else tf)+root,h-tf-root,None
        if face=="FlangeTop" or (face=="FlangeBottom" and not tee):
            top=face=="FlangeTop";t=tf2 if not top and unequal else tf
            width=b2 if not top and unequal else b
            return True,h-t/2 if top else -h+t/2,t,-b+tw+root if channel else -width,width,None if channel else (-tw/2-root,tw/2+root)
    raise ValueError("截面没有指定的可加工真实叶片")

def _tapered_flange_hole(sec,face,offset,diameter):
    # Only circular normal bores within the straight tapered flange portion of a
    # channel. The local stock X is H and local Y is B. The true inner face is
    # affine in Y so integration over a centered disk gives t(center)*area.
    if sec.Shape!="Channel" or face not in ("FlangeTop","FlangeBottom"):
        raise ValueError("Only tapered Channel circular flange bore is supported")
    from .tapered_channel import edges
    sign=1 if face=="FlangeTop" else -1; h=sec.H/2
    slope=math.tan(math.radians(sec.FlangeSlopeDeg))
    candidates=[]
    for a,b,c,r,w in edges(sec):
        if r or min(sign*a[0],sign*b[0])<=0 or max(sign*a[0],sign*b[0])>=h-1e-8 or abs(b[1]-a[1])<1e-8:continue
        if abs((b[0]-a[0])/(b[1]-a[1])-sign*slope)>1e-9:continue
        candidates.append((a,b))
    if len(candidates)!=1:raise ValueError("Unique analytic flange taper face required")
    a,b=candidates[0];lo,hi=sorted((float(a[1]),float(b[1])))
    r=diameter/2
    if offset-r<=lo+CLEARANCE or offset+r>=hi-CLEARANCE:
        raise ValueError("Bore crosses true fillet tangent or flange edge")
    inner=a[0]+(offset-a[1])*(b[0]-a[0])/(b[1]-a[1])
    t=h-sign*inner; depth=t+2*slope*r+.2
    if not t>slope*r or depth>=h:raise ValueError("Unsafe flange cutter")
    return True,sign*(h-t/2),float(t),lo,hi,None,float(depth)

def _endpoints(f):
    angle=math.radians(f.angle);d=np.array([math.cos(angle),math.sin(angle)])*f.half
    c=np.array([f.station,f.offset]);return c-d,c+d

def _segment_distance(a,b,c,d):
    def pt(p,a,b):
        v=b-a;n=float(v@v);t=0 if n<1e-20 else max(0.,min(1.,float((p-a)@v)/n))
        return float(np.linalg.norm(p-a-v*t))
    def cr(p,q,r):
        v=q-p;w=r-p;return v[0]*w[1]-v[1]*w[0]
    if cr(a,b,c)*cr(a,b,d)<0 and cr(c,d,a)*cr(c,d,b)<0:return 0.
    return min(pt(a,c,d),pt(b,c,d),pt(c,a,b),pt(d,a,b))

def plan(raw,sec,length,cuts=(0,0,0,0)):
    if not isinstance(raw,str) or len(raw)>16384:raise ValueError("无效型钢加工文本")
    if not raw.strip():return []
    if not math.isfinite(length) or length<=0:raise ValueError("invalid stock length")
    if len(cuts)!=4 or any(not math.isfinite(v) or abs(v)>60 for v in cuts):raise ValueError("invalid end cut")
    def depth(yaw,pitch):
        qx=math.tan(math.radians(pitch));qy=math.tan(math.radians(yaw))
        lo,hi=member_profile_support(sec,qx,qy)
        d=hi-lo
        if 0<d/math.sqrt(1+qx*qx+qy*qy)<1:raise ValueError("invalid trim depth")
        return d
    start,end=depth(*cuts[:2]),depth(*cuts[2:])
    if start+end>=length:raise ValueError("invalid stock")
    tokens=raw.split(';')
    if any(t.startswith("F,") for t in tokens):return _fishmouth(tokens,sec,length,cuts)
    if len(tokens)>128:raise ValueError("加工特征数量超过128")
    features=[]
    for token in tokens:
        v=token.split(',')
        hole=len(v)==5 and v[0]=="H";slot=len(v)==7 and v[0]=="S"
        rectangle=len(v)==6 and v[0] in ("R","N");notch=rectangle and v[0]=="N"
        if not hole and not slot and not rectangle:raise ValueError("invalid machining feature format")
        values=list(map(float,v[2:]))
        if any(not math.isfinite(x) or abs(x)>1e6 for x in values):raise ValueError("invalid hole number")
        station,offset,diam=values[:3]
        total,angle=values[3:] if slot else (values[3],0.) if rectangle else (diam,0.)
        if diam<.1 or (slot and total<=diam) or (rectangle and total<.1) or abs(angle)>360:raise ValueError("invalid machining dimensions")
        depth=0.
        if sec.HasTaperedChannel and not sec.HasParallelRolledRootFillets and v[1].startswith("Flange"):
            if not hole:raise ValueError("Tapered flange only supports circular H bores")
            normal,center,t,lo,hi,forbidden,depth=_tapered_flange_hole(sec,v[1],offset,diam)
        else:normal,center,t,lo,hi,forbidden=face_data(sec,v[1])
        f=Feature(v[0],v[1],normal,center,t,station,offset,diam,total,angle,cutter_length=depth)
        sz,so=f.axial_half,f.trans_half
        zs,ze,os,oe=station-sz,station+sz,offset-so,offset+so
        forbidden_hit=forbidden and os<=forbidden[1]+CLEARANCE and oe>=forbidden[0]-CLEARANCE
        if notch:
            if sec.HasTaperedChannel and not sec.HasParallelRolledRootFillets:raise ValueError("Tapered-section machining only permits closed slots inside its straight web")
            low_free=(f.face=="Web" and sec.Shape in ("TBeam","WeldedTBeam")) or (f.face.startswith("Flange") and sec.Shape not in ("Channel","ColdFormedU"))
            high_free=f.face!="Web"
            opens,opene,openl,openh=zs<=0,ze>=length,os<=lo,oe>=hi
            if not (opens or opene or openl or openh) or (start>0 if opens else zs<=start+CLEARANCE) or (end>0 if opene else ze>=length-end-CLEARANCE) or (not low_free if openl else os<=lo+CLEARANCE) or (not high_free if openh else oe>=hi-CLEARANCE) or (opens and opene) or (openl and openh) or forbidden_hit:
                raise ValueError("缺口必须打开真实自由边且不得跨接合边、贯断叶片或与斜切相交")
            actual_z=min(length,ze)-max(0,zs);actual_o=min(hi,oe)-max(lo,os)
            if actual_z<.1 or actual_o<.1:raise ValueError("缺口未实际切入材料")
            f=Feature(v[0],v[1],normal,center,t,station,offset,diam,total,angle,actual_z*actual_o)
        else:
            extent=(depth or t)/2
            xy=((center-extent,center+extent),(os,oe)) if normal else ((os,oe),(center-extent,center+extent))
            # Conservative leaf-local cutter box against the true retained half-spaces.
            def plane_margin(yaw,pitch,sign):
                qy,qx=math.tan(math.radians(yaw)),math.tan(math.radians(pitch))
                _,hi_cut=member_profile_support(sec,qx,qy)
                axial=zs if sign==1 else length-ze
                return axial+min(qx*xy[0][0],qx*xy[0][1])+min(qy*xy[1][0],qy*xy[1][1])-hi_cut
            if plane_margin(*cuts[:2],1)<=CLEARANCE or plane_margin(*cuts[2:],-1)<=CLEARANCE or os<=lo+CLEARANCE or oe>=hi-CLEARANCE or forbidden_hit:
                raise ValueError("孔/槽超出实际叶片、穿越腹板/翼缘交界或与端切相交")
            if rectangle:f=Feature(v[0],v[1],normal,center,t,station,offset,diam,total,angle,total*diam)
        for old in features:
            if f.face!=old.face:continue
            if f.rectangle or old.rectangle:
                if abs(f.station-old.station)<=f.axial_half+old.axial_half+CLEARANCE and abs(f.offset-old.offset)<=f.trans_half+old.trans_half+CLEARANCE:
                    raise ValueError("同叶片矩形加工与其他加工区域重叠")
            elif _segment_distance(*_endpoints(f),*_endpoints(old))<=diam/2+old.diameter/2+CLEARANCE:
                raise ValueError("同叶片孔槽相交或过于接近")
        features.append(f)
    return features

def _fishmouth(records,sec,length,cuts):
    if sec.Shape!="PipeTube" or sec.H!=sec.B or len(records)>2 or (any(cuts) and len(records)!=1):
        raise ValueError("F requires prismatic circular hollow branch; no mixed machining/end mitres")
    r=sec.H/2;inner=r-sec.Tw
    if not (sec.Tw>=1 and inner>1.5 and r<=500000):raise ValueError("invalid branch wall")
    result=[];ends=set();total_extent=0.
    if any(cuts):
        for i in (0,2):
            lo,hi=member_profile_support(sec,math.tan(math.radians(cuts[i+1])),math.tan(math.radians(cuts[i])));total_extent+=hi-lo
    for record in records:
        t=record.split(',')
        if len(t)!=9 or t[0]!="F" or t[1] not in ("Start","End") or t[1] in ends:raise ValueError("invalid fishmouth format/duplicate end")
        ends.add(t[1]);v=np.array([float(x) for x in t[2:]])
        if not np.isfinite(v).all() or np.max(np.abs(v))>1e6:raise ValueError("invalid fishmouth number")
        R=v[0]/2;c=v[1:4];d=v[4:7];dn=float(np.linalg.norm(d))
        if dn<=1e-9:raise ValueError("zero host axis")
        d=d/dn;sin2=float(d[:2]@d[:2])
        z0=0 if t[1]=="Start" else length;sign=1 if t[1]=="Start" else -1
        i=0 if t[1]=="Start" else 2
        if cuts[i] or cuts[i+1]:raise ValueError("fishmouth end cannot also be miter cut")
        p=np.array([0.,0.,z0])-c;distance=float(np.linalg.norm(p-d*float(p@d)))
        equal_centered=abs(R-r)<=1e-9 and distance<=1e-9
        if (not equal_centered and not (R>r+CLEARANCE and distance+r<R-CLEARANCE)) or sin2<.01:
            raise ValueError("host axis too parallel or host OD cannot enclose the branch terminal disk")
        total_extent+=(R+distance+r)/math.sqrt(sin2)
        if total_extent>=length-CLEARANCE:raise ValueError("fishmouth end zones intersect or remove all stock")
        def integrate(nr,nt):
            rr=np.linspace(inner,r,nr+1);angle=(np.arange(nt)+.5)*2*math.pi/nt
            u=np.stack(np.broadcast_arrays(rr[:,None]*np.cos(angle)-c[0],rr[:,None]*np.sin(angle)-c[1],
                                          np.full((nr+1,nt),z0-c[2])),axis=-1)
            dot=u@d;perp=u-dot[:,:,None]*d;b=sign*perp[:,:,2];cf=np.sum(perp*perp,axis=-1)-R*R
            ex=(-b+np.sqrt(b*b-sin2*cf))/sin2
            weights=np.ones(nr+1);weights[1:-1:2]=4;weights[2:-1:2]=2
            return float(np.sum(rr*weights*np.sum(ex,axis=1))*(2*math.pi/nt)*(r-inner)/nr/3)
        def equal_volume(n):
            t=np.linspace(0,math.pi/2,n+1);v=np.cos(t)**2*np.sqrt(r*r-inner*inner*np.sin(t)**2)
            w=np.ones(n+1);w[1:-1:2]=4;w[2:-1:2]=2
            return (8*r**3/3-4*inner**2*float(w@v)*(math.pi/2/n)/3)/math.sqrt(sin2)
        coarse=equal_volume(128) if equal_centered else integrate(16,128)
        volume=equal_volume(256) if equal_centered else integrate(32,256)
        if not math.isfinite(volume) or volume<=.001 or abs(volume-coarse)>max(.01,volume*1e-6):
            raise ValueError("fishmouth volume integral failed convergence")
        t0=float(-c@d);t1=t0+length*d[2]
        center=c+(t0+t1)/2*d;tool_length=abs(t1-t0)+2*r*math.sqrt(sin2)+4
        result.append(Feature("F",t[1],False,0,0,0,0,2*R,2*R,0,cutter_center=tuple(center),
                       cutter_axis=tuple(d),cutter_length=tool_length,fishmouth_volume=volume))
    return result

def apply(solid,features,a,b,preferred=None):
    x,y,z=frame(a,b,preferred);a=vec(a)
    for f in features:
        if f.kind=="F":
            c=f.cutter_center;d=f.cutter_axis
            center=a+x*c[0]+y*c[1]+z*c[2];axis=x*d[0]+y*d[1]+z*d[2]
            tx,ty,tz=frame(center,center+axis)
            cutter=transformed(circle(f.diameter/2,circular_stock_segments(f.diameter/2)).extrude(f.cutter_length).translate((0,0,-f.cutter_length/2)),
                               center,tx,ty,tz)
            before=solid.volume();solid=checked(solid-cutter,"fishmouth")
            removed=before-solid.volume()
            if removed<=.001 or abs(removed-f.volume)>max(.1,f.volume*.004) or len(solid.decompose())!=1:
                raise ValueError("fishmouth volume or connected stock differs from annular integral")
            if (solid^cutter).volume()>.001:raise ValueError("residual host-OD interference")
            continue
        transverse=y if f.normal_x else x;leaf=x if f.normal_x else y
        center=a+z*f.station+transverse*f.offset+leaf*f.center
        theta=math.radians(f.angle);along=z*math.cos(theta)+transverse*math.sin(theta)
        across=-z*math.sin(theta)+transverse*math.cos(theta);normal=np.cross(along,across)
        if f.rectangle:section=rect(f.length,f.diameter)
        else:
            r=f.diameter/2; n=max(128,math.ceil(math.pi/math.acos(1-min(.005,r*.5)/r)))
            section=circle(r,n)
            if f.half>0:section=section.translate((-f.half,0))+section.translate((f.half,0))+rect(2*f.half,f.diameter)
        depth=f.cutter_length or f.thickness+.2
        cutter=transformed(section.extrude(depth).translate((0,0,-depth/2)),center,along,across,normal)
        before=solid.volume()
        solid=checked(solid-cutter,f.face+" hole/slot")
        removed=before-solid.volume();expected=f.volume if f.rectangle else section.area()*f.thickness
        if removed<=.001 or abs(removed-expected)>max(.1,expected*1e-6):
            raise ValueError("孔槽实际切除体积与指定叶片不符")
        if abs(expected-f.volume)>max(.1,f.volume*.001):
            raise ValueError("孔槽离线圆弧离散精度不足")
    return solid
