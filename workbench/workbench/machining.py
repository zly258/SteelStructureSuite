# SPDX-License-Identifier: GPL-3.0-only
"""Strict explicit stock-leaf bore/slot preview (matches MemberMachiningGeometry)."""
import math
from dataclasses import dataclass
import numpy as np
from .geometry import member_profile_support, frame, vec, circle, rect, transformed, checked

CLEARANCE=.05

@dataclass(frozen=True)
class Feature:
    face: str
    normal_x: bool
    center: float
    thickness: float
    station: float
    offset: float
    diameter: float
    length: float
    angle: float

    @property
    def half(self):return (self.length-self.diameter)/2
    @property
    def volume(self):return (math.pi*self.diameter**2/4+(self.length-self.diameter)*self.diameter)*self.thickness

def face_data(s,face):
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
        if face=="Web":return False,-b+tw/2 if channel else 0.,tw,-h if tee else -h+(tf2 if unequal else tf),h-tf,None
        if face=="FlangeTop" or (face=="FlangeBottom" and not tee):
            top=face=="FlangeTop";t=tf2 if not top and unequal else tf
            width=b2 if not top and unequal else b
            return True,h-t/2 if top else -h+t/2,t,-b+tw if channel else -width,width,None if channel else (-tw/2,tw/2)
    raise ValueError("截面没有指定的可加工真实叶片")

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
    if len(tokens)>128:raise ValueError("加工特征数量超过128")
    features=[]
    for token in tokens:
        v=token.split(',')
        hole=len(v)==5 and v[0]=="H";slot=len(v)==7 and v[0]=="S"
        if not hole and not slot:raise ValueError("invalid machining feature format")
        values=list(map(float,v[2:]))
        if any(not math.isfinite(x) or abs(x)>1e6 for x in values):raise ValueError("invalid hole number")
        station,offset,diam=values[:3]
        total,angle=values[3:] if slot else (diam,0.)
        if diam<.1 or (slot and total<=diam) or abs(angle)>360:raise ValueError("invalid bore/slot dimensions")
        normal,center,t,lo,hi,forbidden=face_data(sec,v[1])
        f=Feature(v[1],normal,center,t,station,offset,diam,total,angle)
        theta=math.radians(angle);r=diam/2
        sz=abs(math.cos(theta))*f.half+r;so=abs(math.sin(theta))*f.half+r
        if station-sz<=start+CLEARANCE or station+sz>=length-end-CLEARANCE or offset-so<=lo+CLEARANCE or offset+so>=hi-CLEARANCE or (forbidden and offset-so<=forbidden[1]+CLEARANCE and offset+so>=forbidden[0]-CLEARANCE):
            raise ValueError("孔/槽超出实际叶片、穿越腹板/翼缘交界或与端切相交")
        for old in features:
            if f.face==old.face and _segment_distance(*_endpoints(f),*_endpoints(old))<=r+old.diameter/2+CLEARANCE:
                raise ValueError("同叶片孔槽相交或过于接近")
        features.append(f)
    return features

def apply(solid,features,a,b,preferred=None):
    x,y,z=frame(a,b,preferred);a=vec(a)
    for f in features:
        transverse=y if f.normal_x else x;leaf=x if f.normal_x else y
        center=a+z*f.station+transverse*f.offset+leaf*f.center
        theta=math.radians(f.angle);along=z*math.cos(theta)+transverse*math.sin(theta)
        across=-z*math.sin(theta)+transverse*math.cos(theta);normal=np.cross(along,across)
        r=f.diameter/2; n=max(128,math.ceil(math.pi/math.acos(1-min(.005,r*.5)/r)))
        section=circle(r,n)
        if f.half>0:section=section.translate((-f.half,0))+section.translate((f.half,0))+rect(2*f.half,f.diameter)
        depth=f.thickness+.2
        cutter=transformed(section.extrude(depth).translate((0,0,-depth/2)),center,along,across,normal)
        before=solid.volume()
        solid=checked(solid-cutter,f.face+" hole/slot")
        removed=before-solid.volume();expected=section.area()*f.thickness
        if removed<=.001 or abs(removed-expected)>max(.1,expected*1e-6):
            raise ValueError("孔槽实际切除体积与指定叶片不符")
        if abs(expected-f.volume)>max(.1,f.volume*.001):
            raise ValueError("孔槽离线圆弧离散精度不足")
    return solid
