# SPDX-License-Identifier: GPL-3.0-only
"""Manifold backend; profile coordinates match SectionSolidBuilder (H=X, B=Y)."""
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
import csv
import math
import numpy as np
from manifold3d import Manifold, CrossSection, Error

ROOT = Path(__file__).parent / "resources"

@dataclass(frozen=True)
class Section:
    Name: str
    Shape: str
    H: float
    B: float
    Tw: float
    Tf: float
    B2: float = 0
    Tf2: float = 0
    Lip: float = 0
    Gap: float = 0
    FlangeSlopeDeg: float = 0
    RootRadiusMm: float = 0
    ToeRadiusMm: float = 0
    FlangeThicknessGaugeMm: float = 0
    OuterCornerRadiusMm: float = 0
    InnerCornerRadiusMm: float = 0

    @property
    def HasRoundedTube(self):return any((self.OuterCornerRadiusMm,self.InnerCornerRadiusMm))

    @property
    def HasParallelRolledRootFillets(self):
        return self.Shape in ("HBeam","IBeam","Channel") and self.RootRadiusMm>0 and self.FlangeSlopeDeg==self.ToeRadiusMm==self.FlangeThicknessGaugeMm==0

    @property
    def HasRoundedColdFormedProfile(self):
        return self.Shape in ("ColdFormedC","ColdFormedZ") and self.RootRadiusMm>0 and self.FlangeSlopeDeg==self.ToeRadiusMm==self.FlangeThicknessGaugeMm==0

    @property
    def HasTaperedChannel(self):
        return any((self.FlangeSlopeDeg,self.RootRadiusMm,self.ToeRadiusMm,self.FlangeThicknessGaugeMm))

@lru_cache(maxsize=1)
def sections():
    with (ROOT / "sections.csv").open(encoding="utf-8-sig", newline="") as f:
        return {r[0].casefold():Section(r[0],r[1],*(float(v or 0) for v in r[2:10]),*(float(v or 0) for v in r[14:20])) for r in list(csv.reader(f))[1:]}

def section(name):
    if name.casefold() not in sections():
        raise ValueError(f"型钢目录不存在规格：{name}")
    return sections()[name.casefold()]

class Catalog:
    GetByName = staticmethod(section)
    @staticmethod
    def TryFindByName(name):return sections().get(name.casefold())

def vec(p):
    a=np.asarray(p,dtype=float)
    if a.shape!=(3,) or not np.isfinite(a).all(): raise ValueError(f"无效坐标 {p}")
    return a

class P:
    def __init__(self,x=0,y=0,z=0):
        self.X,self.Y,self.Z=map(float,(x,y,z))
    def __iter__(self):return iter((self.X,self.Y,self.Z))
    def __getitem__(self,k):return (self.X,self.Y,self.Z)[k]
    def __array__(self,dtype=None,copy=None):return np.array((self.X,self.Y,self.Z),dtype=dtype)
    def __add__(self,o):return P(*(vec(self)+vec(o)))
    def __sub__(self,o):return P(*(vec(self)-vec(o)))
    def __mul__(self,f):return P(*(vec(self)*f))
    __rmul__=__mul__
    def __truediv__(self,f):return P(*(vec(self)/f))
    @property
    def Length(self):return float(np.linalg.norm(vec(self)))
    def DistanceTo(self,o):return (self-o).Length
    def GetNormal(self):return self/self.Length
    def DotProduct(self,o):return float(vec(self)@vec(o))
    def CrossProduct(self,o):return P(*np.cross(vec(self),vec(o)))
    def __repr__(self):return f"P({self.X},{self.Y},{self.Z})"
P.Origin=P()
P.XAxis=P(1,0,0);P.YAxis=P(0,1,0);P.ZAxis=P(0,0,1)
Point3d=Vector3d=P

def unit(v):
    v=vec(v);n=np.linalg.norm(v)
    if n<1e-9:raise ValueError("零方向或零长杆件")
    return v/n

def frame(p1,p2,preferred=None):
    z=unit(vec(p2)-vec(p1))
    x=vec(preferred) if preferred is not None else (np.array([1.,0,0]) if abs(z[2])>.99999 else np.array([0.,0,1.]))
    x=unit(x-z*np.dot(x,z));y=unit(np.cross(z,x))
    return x,y,z

def transformed(solid,p,x,y,z):
    return solid.transform(np.column_stack((x,y,z,vec(p))))

def checked(solid,what):
    if solid.status()!=Error.NoError or solid.is_empty() or not math.isfinite(solid.volume()) or solid.volume()<=1e-9:
        raise ValueError(f"{what}: Manifold 实体无效或空")
    return solid

def poly(points):
    v=np.array(points,float)
    if len(v)<3 or not np.isfinite(v).all():raise ValueError("无效轮廓")
    a=np.sum(v[:,0]*np.roll(v[:,1],-1)-v[:,1]*np.roll(v[:,0],-1))
    if abs(a)<1e-9:raise ValueError("零轮廓面积")
    if a<0:v=v[::-1].copy()
    cs=CrossSection(v)
    if cs.is_empty():raise ValueError("空轮廓")
    return cs

def rect(h,b):return poly([(-h/2,-b/2),(h/2,-b/2),(h/2,b/2),(-h/2,b/2)])
def circular_stock_segments(r):
    """Common high-accuracy angular lattice for circular mating surfaces.
    Only cylindrical stock/explicit exact arc faces use this; generic render
    circles retain their existing segment policy. Multiples of four preserve
    quarter-turn symmetry across normal CAD frames.
    """
    if not math.isfinite(r) or r<=0:raise ValueError("invalid circular stock radius")
    n=max(64,math.ceil(math.pi/math.acos(1-min(.005,r*.5)/r)))
    n=(n+3)//4*4
    if n>2048:raise ValueError("circular stock mesh beyond bounded .005mm tolerance")
    return n

def circle(r,n=None):
    # Curvature is preserved by a declared 0.10 mm maximum radial chord error,
    # independent of the renderer. At least 64 segments on small catalogue pipes.
    if not math.isfinite(r) or r<=0:raise ValueError("圆半径非法")
    if n is None:n=max(64,math.ceil(math.pi/math.acos(max(-1.,1.-min(.1,r*.5)/r))))
    return poly([(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)])
def round_stock_circle(r):
    """Shared lattice for true round stock and nominal circular plate holes.
    Retain hole chord limit and improve stock precision; matching phase avoids
    fabricated circumferential gaps at diameter-for-diameter plug-weld joints.
    """
    if not math.isfinite(r) or r<=0:raise ValueError("圆半径非法")
    n=max(128,math.ceil(math.pi/math.acos(1-min(.05,r/2)/r)))
    if n>2048:raise ValueError("圆孔/圆钢网格超出有界离散数量")
    return CrossSection.circle(r,n)

def hpoly(h,b,tw,tf,b2=None,tf2=None):
    x=h/2;y=b/2;yb=(b if b2 is None else b2)/2;t=tw/2;t2=tf if tf2 is None else tf2
    if 2*t>=min(b,b if b2 is None else b2) or tf+t2>=h:raise ValueError("H型钢厚度非法")
    return poly([(-x,-yb),(-x,yb),(-x+t2,yb),(-x+t2,t),(x-tf,t),(x-tf,y),(x,y),(x,-y),(x-tf,-y),(x-tf,-t),(-x+t2,-t),(-x+t2,-yb)])

@lru_cache(maxsize=1024)
def profile(s):
    if s.HasRoundedTube:
        from .rounded_tube import sample
        return poly(sample(s))-poly(sample(s,True))
    if s.HasTaperedChannel:
        from .tapered_channel import sample
        return poly(sample(s))
    h=s.H;b=s.H if s.Shape in ("SquareTube","SquareBar") else s.B;tw=s.Tw;tf=s.Tf or tw
    x=h/2;y=b/2;t=tw/2;k=s.Shape
    if min(h,b,tw,tf)<=0:raise ValueError(f"截面参数无效：{s.Name}")
    if k in ("HBeam","IBeam","WeldedHBeam","CastellatedHBeam"):return hpoly(h,b,tw,tf)
    if k=="WeldedHBeamUnequal":return hpoly(h,b,tw,tf,s.B2 or b,s.Tf2 or tf)
    if k=="WeldedCross":
        a=hpoly(h,b,tw,tf);return a+a.rotate(90)
    if k in ("TBeam","WeldedTBeam"):
        return poly([(x,-y),(x,y),(x-tf,y),(x-tf,t),(-x,t),(-x,-t),(x-tf,-t),(x-tf,-y)])
    if k in ("Channel","ColdFormedU","DoubleChannel"):
        def ch(offset):
            return poly([(-x,offset),(x,offset),(x,offset+b),(x-tf,offset+b),(x-tf,offset+tw),(-x+tf,offset+tw),(-x+tf,offset+b),(-x,offset+b)])
        if k=="DoubleChannel":
            a=ch(s.Gap/2);return a+a.mirror((0,1))
        return ch(-y)
    if k in ("Angle","UnequalAngle","DoubleAngle"):
        def angle(offset):
            return poly([(-x,offset),(x,offset),(x,offset+tw),(-x+tw,offset+tw),(-x+tw,offset+b),(-x,offset+b)])
        if k=="DoubleAngle":
            a=angle(s.Gap/2);return a+a.mirror((0,1))
        return angle(-y)
    if k in ("PipeTube","RoundBar"):
        if k=="RoundBar":return round_stock_circle(h/2)
        if h<=2*tw:raise ValueError("钢管壁厚超过半径")
        n=circular_stock_segments(h/2)
        return circle(h/2,n)-circle(h/2-tw,n)
    if k in ("RectTube","SquareTube","WeldedBox"):
        if h<=2*tf or b<=2*tw:raise ValueError("空心截面尺寸非法")
        return rect(h,b)-rect(h-2*tf,b-2*tw)
    if k in ("FlatBar","SquareBar"):return rect(h,b)
    if k=="ColdFormedC":
        t=tw;lip=s.Lip or 15
        if lip<=t or lip>=x:raise ValueError("卷边尺寸非法")
        return poly([(-x,-y),(x,-y),(x,y),(x-lip,y),(x-lip,y-t),(x-t,y-t),(x-t,-y+t),(-x+t,-y+t),(-x+t,y-t),(-x+lip,y-t),(-x+lip,y),(-x,y)])
    if k=="ZBeam":
        return poly([(-x,-b+t),(-x,t),(x-tf,t),(x-tf,b-t),(x,b-t),(x,-t),(-x+tf,-t),(-x+tf,-b+t)])
    if k=="ColdFormedZ":
        t=tw;f=t/2;lip=s.Lip or 15
        return poly([(-x+lip,-b+f),(-x,-b+f),(-x,f),(x-t,f),(x-t,b-f-t),(x-lip,b-f-t),(x-lip,b-f),(x,b-f),(x,-f),(-x+t,-f),(-x+t,-b+f+t),(-x+lip,-b+f+t)])
    if k=="HatSection":
        t=tw;lip=s.Lip or 20;iy=y-t
        return poly([(-x,-y-lip),(-x+t,-y-lip),(-x+t,-y),(x,-y),(x,y),(-x+t,y),(-x+t,y+lip),(-x,y+lip),(-x,iy),(x-t,iy),(x-t,-iy),(-x,-iy)])
    if k=="CraneRail":
        # Native ComputeCraneRailGeometry.
        if tw/max(1,b)>=.18:
            hw=max(tw*2.2,min(b*.72,tw*2.75));hh=max(tf*1.6,h*.345);eh=max(4,tf*.85);rh=max(eh+4,tf*1.68);shoulder=hh*.16
        else:
            hw=min(b*.62,max(tw*4.85,b*.48));hh=max(tf*1.5,h*.285);eh=max(4,tf*.62);rh=max(eh+4,tf*1.55);shoulder=hh*.22
        hw=min(b,max(tw+2,hw))
        if rh+hh>h-4:
            scale=max(.1,(h-4)/(rh+hh));rh*=scale;eh=min(eh,rh*.8);hh*=scale;shoulder=min(shoulder,hh*.5)
        z=hw/2
        return poly([(-x,-y),(-x+eh,-y),(-x+rh,-t),(x-hh,-t),(x-hh+shoulder,-z),(x,-z),(x,z),(x-hh+shoulder,z),(x-hh,t),(-x+rh,t),(-x+eh,y),(-x,y)])
    raise NotImplementedError(f"尚未移植截面实体类型 {k}（{s.Name}），不使用矩形替代")

def member(s,a,b,preferred=None,extend=0.):
    a=vec(a);b=vec(b);x,y,z=frame(a,b,preferred);l=float(np.linalg.norm(b-a))
    L=l+2*extend
    if s.Shape=="CorrugatedWebHBeam":
        h,b,tw,tf=s.H,s.B,s.Tw,s.Tf;web=h-2*tf
        amp=min(max(18,b*.14),max(8,(b-tw)*.35));half=max(140,min(260,h*.45))
        if web<20 or L<half*1.5 or amp<=tw:raise ValueError("波纹腹板几何条件不满足，不回退为普通H型钢")
        waves=max(2,min(60,round(L/half)));step=L/waves;fold=.225
        center=[(0,0)]
        for i in range(waves):
            yv=(1 if i%2==0 else -1)*amp
            center.extend([(i*step+step*fold,yv),(i*step+step*(1-fold),yv)])
        center.append((L,0));ribbon=[(z0,y0+tw/2) for z0,y0 in center]+[(z0,y0-tw/2) for z0,y0 in reversed(center)]
        embed=min(2,tf*.5);th=web+embed
        web_s=transformed(poly(ribbon).extrude(th).translate((0,0,-th/2)),P.Origin,(0,0,1),(0,1,0),(-1,0,0))
        flange=(h-tf)/2
        f1=Manifold.cube((tf,b,L),True).translate((-flange,0,L/2));f2=Manifold.cube((tf,b,L),True).translate((flange,0,L/2))
        local=checked(web_s+f1+f2,s.Name)
    else:
        local=profile(s).extrude(L)
        if s.Shape=="CastellatedHBeam":
            h,tw,tf=s.H,s.Tw,s.Tf;hole=min((h-2*tf)*.66,h*.55);rh=hole/2;flat=hole*.55;hz=flat+2*hole*.28;pitch=max(hz*1.38,hole*1.5);margin=max(hz*.65,120)
            usable=L-2*margin
            if hole>=40 and L>=hole*1.6 and usable>=hz:
                count=math.floor((usable-hz)/pitch)+1
                if count>48:count=48;pitch=(usable-hz)/max(1,count-1)
                first=(L-((count-1)*pitch+hz))*.5+hz*.5
                cutter=poly([(-rh,-flat*.5),(0,-hz*.5),(rh,-flat*.5),(rh,flat*.5),(0,hz*.5),(-rh,flat*.5)]).extrude(tw+20).translate((0,0,-(tw+20)*.5))
                for i in range(count):
                    tool=transformed(cutter,P(0,0,first+i*pitch),(1,0,0),(0,0,1),(0,-1,0))
                    before=local.volume();local=checked(local-tool,s.Name+" 开孔")
                    if local.volume()>=before-1e-6:raise ValueError("蜂窝梁开孔未去除材料")
    return checked(transformed(local,a-z*extend,x,y,z),s.Name)

def member_profile_support(sec,qx,qy):
    """Signed support interval of the actual H/B profile (native end-cut contract)."""
    k=sec.Shape;h=sec.H;b=sec.H if k in ("SquareTube","SquareBar") else sec.B
    tw=sec.Tw;tf=sec.Tf or tw
    if not all(math.isfinite(v) for v in (h,b,qx,qy)) or min(h,b)<=0:
        raise ValueError("invalid section dimensions")
    if sec.HasRoundedColdFormedProfile:
        from .tapered_channel import edges
        edges(sec)
        if qx!=0 or qy!=0:raise ValueError("斜切真实冷弯卷边截面尚未验证")
        return 0.,0.
    if sec.HasRoundedTube:
        from .rounded_tube import support
        extent=support(sec,qx,qy);return -extent,extent
    if k in ("RoundBar","PipeTube"):
        if h<6 or (k=="PipeTube" and (not math.isfinite(tw) or tw<1 or h/2-tw<=1.5)):
            raise ValueError("invalid circular stock")
        extent=h/2*math.hypot(qx,qy)
        return -extent,extent
    if k in ("SquareTube","RectTube","WeldedBox","FlatBar","SquareBar"):
        if min(h,b)<4:raise ValueError("invalid rectangular stock")
        if k not in ("FlatBar","SquareBar") and (not all(math.isfinite(v) for v in (tw,tf)) or tw<1 or tf<=.5 or h-2*tf<=3 or b-2*tw<=3):
            raise ValueError("invalid hollow section thickness")
    elif k in ("HBeam","IBeam","WeldedHBeam","Channel","ColdFormedU","Angle","UnequalAngle","TBeam","WeldedTBeam","WeldedHBeamUnequal"):
        if h<6 or b<4 or not all(math.isfinite(v) for v in (tw,tf)) or min(tw,tf)<1 or tw>min(h,b)*.42 or tf>h*.42:
            raise ValueError("section requires an unsupported native dimension clamp")
        if k=="WeldedHBeamUnequal":
            b2=sec.B2 or b;tf2=sec.Tf2 or tf
            if not all(math.isfinite(v) for v in (b2,tf2)) or b2<10 or tf2<1 or tf2>h*.42 or tw>=.8*min(b,b2):
                raise ValueError("invalid unequal flange stock")
    else:
        raise NotImplementedError("explicit miter requires a supported single prismatic profile")
    # Circular native support above is analytic; all polygonal sections use the
    # generated contour, not a bounding rectangle.
    contours=profile(sec).to_polygons()
    values=[float(v[0]*qx+v[1]*qy) for contour in contours for v in contour]
    return min(values),max(values)

def member_with_end_cuts(sec,a,b,start_yaw=0.,start_pitch=0.,end_yaw=0.,end_pitch=0.,*,preferred=None):
    """End cuts measured from true stock support extremes, in local H/B axes."""
    a=vec(a);b=vec(b);x,y,z=frame(a,b,preferred);length=float(np.linalg.norm(b-a))
    angles=(start_yaw,start_pitch,end_yaw,end_pitch)
    if any(not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or abs(v)>60 for v in angles):
        raise ValueError("end cut angles must be finite degrees within -60..60")
    values=[(math.tan(math.radians(yaw)), math.tan(math.radians(pitch))) for yaw,pitch in ((start_yaw,start_pitch),(end_yaw,end_pitch))]
    supports=[member_profile_support(sec,pitch,yaw) for yaw,pitch in values]
    depths=[hi-lo for lo,hi in supports]
    allowance=[0.,0.]
    for i,(depth,(yaw,pitch),(lo,hi)) in enumerate(zip(depths,values,supports)):
        norm=math.sqrt(1+yaw*yaw+pitch*pitch);normal_depth=depth/norm
        if 0<normal_depth<1:
            if sec.Shape not in ("RectTube","SquareTube","WeldedBox","PipeTube","RoundBar","SquareBar","FlatBar","HBeam","IBeam","WeldedHBeam") or (sec.HasTaperedChannel and not sec.HasParallelRolledRootFillets) or any((sec.B2,sec.Tf2,sec.Lip,sec.Gap)) or normal_depth<.001 or abs(lo+hi)>1e-7:
                raise ValueError("native trim normal discard depth below 1 mm requires a supported symmetric prismatic shape")
            allowance[i]=2*norm
    if sum(depths)>=length:raise ValueError("end cuts leave no guaranteed central material")
    cs=profile(sec);area=cs.area();solid=checked(cs.extrude(length+sum(allowance)).translate((0,0,-allowance[0])),sec.Name+" machining blank")
    for i,((yaw,pitch),(_,shift)) in enumerate(zip(values,supports)):
        if not yaw and not pitch:continue
        normal=np.array([pitch,yaw,1. if i==0 else -1.])
        offset=shift if i==0 else -(length-shift)
        before=solid.volume()
        solid=checked(solid.trim_by_plane(normal.tolist(),offset/np.linalg.norm(normal)),sec.Name+" end cut")
        removed=before-solid.volume()
        if removed<=.001:raise ValueError("end cut did not remove actual material")
        if any(allowance):
            expected=area*(shift+allowance[i])
            if abs(removed-expected)>max(.1,expected*1e-6):raise ValueError("shallow finish cut volume mismatch")
    if any(allowance):
        expected=area*(length-sum(s[1] for s in supports))
        if abs(solid.volume()-expected)>max(.1,expected*1e-6):raise ValueError("shallow cut retained machining allowance")
    return checked(transformed(solid,a,x,y,z),sec.Name)

def tapered_end_removed_volume(r,t,k,q):
    """Independent Gaussian quadrature of real ring disk segments at each z.
    Integration intervals split at inner/outer transitions. No mesh volumes
    or bounding boxes are used to determine expected cut volume.
    """
    if q==0:return 0.
    stops=(0.,q*t/(1+q*k),q*(2*r-t)/(1-q*k),2*q*r/(1-q*k))
    # Disk area on the discarded side of the plane, clipped to each circle.
    def disk(rad,offset):
        ratio=np.clip(offset/rad,-1.,1.)
        return rad*rad*(np.arccos(-ratio)+ratio*np.sqrt(np.maximum(0.,1-ratio*ratio)))
    x,w=np.polynomial.legendre.leggauss(96);total=0.
    for a,b in zip(stops,stops[1:]):
        if b<=a:continue
        z=(a+b)/2+(b-a)*x/2;rad=r+k*z;off=r-z/q
        total+=(b-a)/2*float(np.dot(w,disk(rad,off)-disk(rad-t,off)))
    return total

def tapered_pipe_member(sec,a,b,end_diameter,start_yaw=0.,start_pitch=0.,end_yaw=0.,end_pitch=0.,*,preferred=None):
    """Strict radial-wall circular frustum, actual inscribed end planes."""
    a=vec(a);b=vec(b);x,y,z=frame(a,b,preferred);length=float(np.linalg.norm(b-a))
    if not math.isfinite(length) or not 1<=length<=math.sqrt(2)*1e6 or sec.Shape!="PipeTube" or not math.isfinite(sec.B) or abs(sec.H-sec.B)>1e-6:
        raise ValueError("taper requires independent circular pipe")
    if isinstance(end_diameter,bool) or not isinstance(end_diameter,(float,int)) or not math.isfinite(end_diameter) or max(sec.H,end_diameter)>100000:
        raise ValueError("invalid taper diameter")
    r0,r1,t=sec.H/2,end_diameter/2,sec.Tw
    if not all(math.isfinite(v) for v in (r0,r1,t)) or t<1 or min(r0,r1)-t<=1.5:
        raise ValueError("invalid radial wall or taper")
    angles=(start_yaw,start_pitch,end_yaw,end_pitch)
    if any(not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or abs(v)>60 for v in angles):
        raise ValueError("invalid cut angle")
    k=(r1-r0)/length;values=[(math.tan(math.radians(yaw)),math.tan(math.radians(pitch))) for yaw,pitch in ((start_yaw,start_pitch),(end_yaw,end_pitch))]
    shifts=[];discard=0.
    for i,(yaw,pitch) in enumerate(values):
        q=math.hypot(yaw,pitch);slope=k if i==0 else -k
        if q*abs(slope)>=1:raise ValueError("end plane parallel to cone generator")
        shift=q*(r0 if i==0 else r1);shifts.append(shift)
        depth=2*shift/(1-q*slope)
        if 0<depth/math.sqrt(1+q*q)<1:raise ValueError("native trim less than 1 mm")
        discard+=depth
    if discard>=length:raise ValueError("end planes eliminate central material")
    # 0.001mm maximum circular sag; use consistent inner/outer polygon sampling.
    n=max(128,math.ceil(math.pi/math.acos(1-min(.001,max(r0,r1)*.5)/max(r0,r1))))
    if n>20000:raise ValueError("taper profile exceeds preview tessellation limit")
    ext=.1/(1+abs(k))
    outer=Manifold.cylinder(length,r0,r1,n)
    inner=Manifold.cylinder(length+2*ext,r0-t-k*ext,r1-t+k*ext,n).translate((0,0,-ext))
    solid=checked(outer-inner,"hollow taper")
    expected=math.pi*length*t*(r0+r1-t)
    if abs(solid.volume()-expected)>max(.1,expected*0.0001):raise ValueError("taper stock volume mismatch")
    for i,((yaw,pitch),shift) in enumerate(zip(values,shifts)):
        if not yaw and not pitch:continue
        normal=np.array([pitch,yaw,1. if i==0 else -1.]);offset=shift if i==0 else -(length-shift)
        before=solid.volume()
        expected_cut=tapered_end_removed_volume(r0 if i==0 else r1,t,k if i==0 else -k,math.hypot(yaw,pitch))
        solid=checked(solid.trim_by_plane(normal.tolist(),offset/np.linalg.norm(normal)),"taper end plane")
        removed=before-solid.volume()
        if removed<=.001 or abs(removed-expected_cut)>max(.1,expected_cut*.0002):
            raise ValueError("taper end plane volume differs from independent circular-ring integral")
    return checked(transformed(solid,a,x,y,z),"tapered circular pipe")

def box(bottom,x,y,z):
    if min(x,y,z)<=0:raise ValueError("板件尺寸非法")
    return checked(Manifold.cube((x,y,z),True).translate(tuple(vec(bottom)+np.array([0,0,z/2]))),"plate")

def plate_xz(points,thick,origin):
    # SectionSolidBuilder.CreateExtrudedPolygonPlate centers thickness about plane.
    return checked(transformed(poly(points).extrude(thick).translate((0,0,-thick/2)),origin,(1,0,0),(0,0,1),(0,-1,0)),"xz plate")

def extruded_polygon(points,thick,origin,xaxis,yaxis):
    # SectionSolidBuilder.CreateExtrudedPolygonPlate: thickness centered on plane.
    th=max(4.0,float(thick))
    x=unit(xaxis);y=unit(vec(yaxis)-x*np.dot(vec(yaxis),x));z=unit(np.cross(x,y))
    return checked(transformed(poly(points).extrude(th).translate((0,0,-th*.5)),origin,x,y,z),"polygon plate")

def _arc_revolve(cs,max_radius,start_angle,sweep_angle,center,axis_dir,zero_angle_dir,what):
    if sweep_angle <= 0 or abs(math.degrees(sweep_angle)) > 360.0001:raise ValueError("回转角度非法")
    radius=max(1.0,float(max_radius))
    n=max(64,math.ceil(math.pi/math.acos(max(-1.,1.-min(.1,radius*.5)/radius))))
    solid=cs.revolve(n,math.degrees(sweep_angle))
    if abs(start_angle)>1e-12:solid=solid.rotate((0,0,math.degrees(start_angle)))
    z=unit(axis_dir);x=unit(vec(zero_angle_dir)-z*np.dot(vec(zero_angle_dir),z));y=unit(np.cross(z,x))
    return checked(transformed(solid,center,x,y,z),what)

def revolved_rect_arc(center,axis_dir,zero_angle_dir,inner_radius,thickness,width_along_axis,start_angle=0.,sweep_angle=2*math.pi):
    # Port of PipeSupportBuilder.CreateRevolvedRectArcSolid (smooth lathed band).
    r_in=max(5.0,float(inner_radius));r_out=r_in+max(2.0,float(thickness));half_w=max(4.0,float(width_along_axis)*.5)
    cs=poly([(r_in,-half_w),(r_out,-half_w),(r_out,half_w),(r_in,half_w)])
    return _arc_revolve(cs,r_out,start_angle,sweep_angle,center,axis_dir,zero_angle_dir,"revolved rect arc")

def revolved_circular_arc(center,axis_dir,zero_angle_dir,major_radius,tube_radius,start_angle=0.,sweep_angle=math.pi):
    # Port of PipeSupportBuilder.CreateRevolvedCircularArcSolid (smooth lathed tube).
    major=max(5.0,float(major_radius));tube=max(2.0,min(float(tube_radius),major-1.0))
    n=max(64,math.ceil(math.pi/math.acos(max(-1.,1.-min(.05,tube*.5)/max(tube,1e-6)))))
    cs=poly([(major+tube*math.cos(2*math.pi*i/n),tube*math.sin(2*math.pi*i/n)) for i in range(n)])
    return _arc_revolve(cs,major+tube,start_angle,sweep_angle,center,axis_dir,zero_angle_dir,"revolved circular arc")

def cylinder_axis(a,b,r,r_inner=0):
    a=vec(a);b=vec(b);x,y,z=frame(a,b);l=float(np.linalg.norm(b-a))
    cs=circle(r)
    if r_inner:
        if r_inner>=r:raise ValueError("圆管内外径非法")
        cs=cs-circle(r_inner)
    return checked(transformed(cs.extrude(l),a,x,y,z),"cylinder")

def sphere(c,r):return checked(Manifold.sphere(r,32).translate(tuple(vec(c))),"sphere")

@dataclass
class Part:
    id: str
    role: str
    section: str
    solid: Manifold
    color: tuple
    start: tuple | None = None
    end: tuple | None = None
    kind: str = "member"

@dataclass
class Model:
    key: str
    params: dict
    parts: list
    warnings: list

COLORS={"column":(.46,.56,.64),"beam":(.36,.48,.59),"brace":(.64,.69,.74),"plate":(.72,.76,.79),"rail":(.81,.68,.37),"shell":(.72,.76,.81),"bolt":(.50,.50,.48)}
def color_for(role,kind):
    if any(x in role for x in ("圆管栏杆","扶手","护栏","栏杆","踢脚")):return COLORS["rail"]
    if "柱" in role and "板" not in role:return COLORS["column"]
    if any(x in role for x in ("撑","腹杆","拉索","拉条")):return COLORS["brace"]
    if kind=="plate":return COLORS["plate"]
    if kind=="shell":return COLORS["shell"]
    if kind=="bolt":return COLORS["bolt"]
    return COLORS["beam"]

def add(parts,role,section_name,solid,start=None,end=None,kind="member"):
    checked(solid,role)
    parts.append(Part(f"P{len(parts)+1:04d}",role,section_name,solid,color_for(role,kind),None if start is None else tuple(vec(start)),None if end is None else tuple(vec(end)),kind))

def AddMember(parts,role,s,a,b,preferredXDir=None):
    add(parts,role,s.Name,member(s,a,b,preferredXDir),a,b)
def AddMemberExtended(parts,role,s,a,b,extendEachEndMm,preferredXDir=None):
    add(parts,role,s.Name,member(s,a,b,preferredXDir,float(extendEachEndMm)),a,b)
def AddBasePlate(parts,role,p,x,y,z):
    # Native AddBasePlate clamps lower geometric limits; matching that contract.
    sx,sy,sz=max(x,10),max(y,10),max(z,4)
    add(parts,role,f"PL{z:g}x{x:g}x{y:g}",box(vec(p)+[0,0,(z-sz)/2],sx,sy,sz),p,vec(p)+[0,0,z],"plate")
def AddColumnBaseWithStiffeners(parts,p,s,plateThickness=20.,padMm=120.,plateRoleName="柱脚底板",colXDir=None):
    # Native builder: base and two matching trapezoid stiffeners.
    rot=colXDir is not None and abs(colXDir.Y)>abs(colXDir.X)
    h,b=s.H,s.B;th=max(12,plateThickness);x,y=h+padMm,b+padMm
    AddBasePlate(parts,plateRoleName,p,y if rot else x,x if rot else y,th)
    rH=min(220,max(110,h*.75));reach=max(35,padMm*.42);top=max(15,reach*.28);rt=10
    ax=np.array([0.,1,0]) if rot else np.array([1.,0,0])
    az=np.array([0.,0,1]);ay=np.cross(ax,az)
    for sign in (-1.,1.):
        origin=vec(p)+ax*sign*h/2+az*th
        solid=transformed(poly([(0,0),(sign*reach,0),(sign*reach,20),(sign*top,rH),(0,rH)]).extrude(rt).translate((0,0,-rt/2)),origin,ax,az,ay)
        add(parts,"柱脚加劲肋",f"PL{rt:g}x{reach:g}x{rH:g}",solid,origin,origin+az*rH,"plate")
def AddHaunchGussetXZ(parts,p,sx,sz,reach,drop,thickness=12.):
    add(parts,"梁柱加腋板",f"PL{thickness:g}x{reach:g}x{drop:g}",plate_xz([(0,0),(sx*reach,0),(0,sz*drop)],thickness,p),p,vec(p)+[sx*reach,0,0],"plate")
def AddRotatedPlate(parts,role,p,x,y,z,rotationRad):
    s=Manifold.cube((max(x,10),max(y,10),max(z,4)),True).rotate((0,0,math.degrees(rotationRad))).translate(tuple(vec(p)+[0,0,z/2]))
    add(parts,role,f"PL{z:g}x{x:g}x{y:g}",s,p,vec(p)+[0,0,z],"plate")

JointOverlapMm=22.
SectionCatalogService=Catalog

# Compatibility for reviewed native builder formulas.
P.__neg__=lambda self:P(-self.X,-self.Y,-self.Z)
Section.ShapeType=property(lambda self:self.Shape)
class SectionShapeType:
    PipeTube="PipeTube"
LastBuildWarnings=[] # explicit trim operations raise errors; no swallowed failure.
tuple2=lambda x,y:(float(x),float(y))
sign=lambda x: int(x>0)-int(x<0)
def Clamp(v,lo,hi):return max(lo,min(hi,v))
class HandrailChainMath:
    @staticmethod
    def ComputePostOffsets(lengthMm,maxSpacingMm,skipStartPost):
        l=max(0,lengthMm);n=max(1,math.ceil(l/(maxSpacingMm if maxSpacingMm>0 else 1100)))
        return [i*l/n for i in range(1 if skipStartPost else 0,n+1)]

class SteelJointService:
    @staticmethod
    def TrimMemberToPlane(part,p,n,warnings=None):
        n=unit(n);p=vec(p);m=part.solid
        bounds=np.array(m.bounding_box()).reshape(2,3)
        corners=np.array([[x,y,z] for x in bounds[:,0] for y in bounds[:,1] for z in bounds[:,2]])
        if np.min((corners-p)@n)>-1:return False
        cut=m.trim_by_plane(tuple(n),float(p@n))
        checked(cut,part.role+" 切平")
        if cut.volume()>=m.volume()-1e-6:return False
        part.solid=cut
        return True

def apply_joint_trims(parts, warnings):
    """Port of native SteelJointService.ApplyJointTrims: retain members/IDs."""
    if not 1<len(parts)<=24:return
    from itertools import combinations
    indices=[]
    for i,p in enumerate(parts):
        if p.kind!="member" or p.start is None or p.end is None:continue
        if p.section.casefold() not in sections():continue
        a,b=vec(p.start),vec(p.end)
        l=np.linalg.norm(b-a)
        if l<20:continue
        sec=section(p.section)
        indices.append((i,a,b,(b-a)/l,max(sec.H,sec.B)/2,sec))
    def tier(r):
        if any(x in r for x in ["斜撑","隅撑","腹杆","撑杆","横隔","托臂"]):return 2
        if any(x in r for x in ["立柱","钢柱","主柱","支柱","主梁","斜梁","边梁","纵梁","横梁","弦杆","梯梁","牛腿主梁","柱牛腿"]):return 0
        return 1
    def closest(A,B):
        i,a,b,da,w,sec=A;j,c,d,db,v,sec2=B
        u=b-a;f=d-c;g=a-c;uu=u@u;vv=f@f;uv=u@f;uw=u@g;vw=f@g
        denom=uu*vv-uv*uv
        if abs(denom)<=1e-9*uu*vv:return None # near-parallel cuts are skipped by native collinearity gate as well
        t=float(np.clip((uv*vw-vv*uw)/denom,0,1));z=float(np.clip((uu*vw-uv*uw)/denom,0,1))
        x=a+u*t;y=c+f*z;return x,y,t,z,float(np.linalg.norm(x-y))
    for A,B in combinations(indices,2):
        i,a,b,da,w,sec=A;j,c,d,db,v,sec2=B
        p,q=parts[i],parts[j]
        bounds=np.array(p.solid.bounding_box()).reshape(2,3);other=np.array(q.solid.bounding_box()).reshape(2,3)
        if np.any(bounds[1]+1<other[0]) or np.any(other[1]+1<bounds[0]):continue
        ta,tb=tier(p.role),tier(q.role)
        if ta!=tb:
            if ta<tb:S,R=B,A;secondary,primary=q,p
            else:S,R=A,B;secondary,primary=p,q
            cl=closest(S,R)
            if cl is None:continue
            x,y,t,z,dist=cl
            if dist>(S[4]+R[4])*1.1 or .12<t<.88:continue
            ds=unit((S[2] if t<=.5 else S[1])-x);dr=R[3]
            if abs(ds@dr)>.985:continue
            normal=unit(ds-dr*(ds@dr))
            px,py,_=frame(R[1],R[2]);sprof=R[5]
            ext=abs(px@normal)*sprof.H/2+abs(py@normal)*sprof.B/2
            try:SteelJointService.TrimMemberToPlane(secondary,y+normal*max(0,ext-1.5),normal)
            except ValueError as e:warnings.append(f"裁剪失败 {secondary.id}: {e}")
        else:
            cl=closest(A,B)
            if cl is None:continue
            x,y,t,z,dist=cl
            if dist>(w+v)*.85 or .12<t<.88 or .12<z<.88:continue
            joint=(x+y)/2
            aa=unit((b if t<=.5 else a)-joint);bb=unit((d if z<=.5 else c)-joint)
            angle=abs(aa@bb)
            if angle<.26 or angle>.985:continue
            normal=unit(aa-bb)
            for member_,n in ((p,normal),(q,-normal)):
                try:SteelJointService.TrimMemberToPlane(member_,joint,n)
                except ValueError as e:warnings.append(f"裁剪失败 {member_.id}: {e}")
    for i,a,b,d,w,sec in indices:
        lo=min(a[2],b[2]);hi=max(a[2],b[2])
        if .08<=abs(d[2])<=.96 and lo<=20 and hi>150:
            try:SteelJointService.TrimMemberToPlane(parts[i],P(0,0,max(0,lo)),P.ZAxis)
            except ValueError as e:warnings.append(f"裁剪失败 {parts[i].id}: {e}")

def _fit_circle_path(points,closed):
    """Recognize planar circular-arc paths and resample them at native-like chord accuracy."""
    pts=np.array([vec(p) for p in points],dtype=float)
    if len(pts)<3:return None
    origin=pts.mean(axis=0);q=pts-origin
    try:u,sv,vt=np.linalg.svd(q,full_matrices=False)
    except Exception:return None
    if sv[0]<1e-3 or sv[2]>max(1e-5,sv[0]*1e-4):return None
    xy=q@vt[:2].T
    A=np.column_stack((xy[:,0],xy[:,1],np.ones(len(xy))))
    b=-(xy[:,0]**2+xy[:,1]**2)
    try:sol,*_=np.linalg.lstsq(A,b,rcond=None)
    except Exception:return None
    cx,cy=-sol[0]*.5,-sol[1]*.5;r2=cx*cx+cy*cy-sol[2]
    if not math.isfinite(r2) or r2<=1e-6:return None
    r=math.sqrt(r2)
    if np.max(np.abs(np.hypot(xy[:,0]-cx,xy[:,1]-cy)-r))>max(.5,r*2e-4):return None
    e1=vt[0];e2=vt[1]
    center=origin+e1*cx+e2*cy
    if closed:
        # orientation from consecutive radial cross products about the plane normal
        ref=pts[0]-center;total=0.0
        for a,bp in zip(pts[:-1],pts[1:]):
            total+=float(np.dot(np.cross(a-center,bp-center),vt[2]))
        sign=1.0 if total>=0 else -1.0
        start=math.atan2(float((pts[0]-center)@e2),float((pts[0]-center)@e1))
        sweep=2*math.pi*sign
    else:
        ang=np.unwrap(np.arctan2(xy[:,1]-cy,xy[:,0]-cx))
        start=float(ang[0]);sweep=float(ang[-1]-ang[0])
        if abs(sweep)<1e-6:return None
    if abs(sweep)>2*math.pi+1e-4:return None
    n=max(8,math.ceil(abs(sweep)/(2*math.acos(max(-1.,1.-min(.1,r*.5)/r)))))
    if not closed:n=max(n,len(pts)-1)
    return [P(*(center+ r*math.cos(start+sweep*i/n)*e1 + r*math.sin(start+sweep*i/n)*e2)) for i in range(n+1)]

def circular_tapered_channel(sec,radius,sweep_deg,radial_sign=1):
    """Level constant-radius tapered channel; exact analytic section arcs are
    tessellated only for Manifold. Radial path sagitta <= 0.02 mm at outer edge."""
    if (sec.Shape!="Channel" or not sec.HasTaperedChannel or sec.HasParallelRolledRootFillets or radial_sign not in (-1,1) or
        not math.isfinite(radius) or radius<=sec.B/2 or
        not math.isfinite(sweep_deg) or not 1<=sweep_deg<=360):
        raise ValueError("Circular tapered channel requires radius > half width, 1..360 degrees and vertical section")
    from .tapered_channel import sample,properties
    pts=np.array(sample(sec,sagitta=.001))
    xy=np.column_stack((radius+radial_sign*pts[:,1],radial_sign*pts[:,0]))
    width=radius+sec.B/2
    segments=max(64,math.ceil(math.pi/math.acos(max(-1,1-.02/width))))
    if segments>32768:raise ValueError("Circular channel exceeds tessellation budget")
    solid=checked(poly(xy).revolve(segments,revolve_degrees=sweep_deg),"level circular tapered channel")
    # Polygon centroid/radial moment independently predicts the revolution volume.
    nxt=np.roll(pts,-1,axis=0)
    cross=pts[:,0]*nxt[:,1]-pts[:,1]*nxt[:,0]
    area=float(cross.sum()/2)
    moment=float(((pts[:,1]+nxt[:,1])*cross).sum()/6)
    expected=math.radians(sweep_deg)*(radius*area+radial_sign*moment)
    if abs(solid.volume()-expected)>max(.01,expected*2e-4):
        raise ValueError("Circular channel revolution volume mismatch")
    return solid

def sweep_profile(sec,path,closed=False):
    if sec.HasTaperedChannel or sec.HasRoundedTube:raise NotImplementedError("Explicit curved section sweep not validated")
    """Manifold swept mesh using exact section loops, tangent frames and end caps.
    Curved path is tessellated, not claimed as analytic ACIS sweep.
    """
    from manifold3d import Mesh64,triangulate
    ps=[]
    for p in path:
        a=vec(p)
        if not ps or np.linalg.norm(a-ps[-1])>2:ps.append(a)
    if closed and np.linalg.norm(ps[-1]-ps[0])<2:ps.pop()
    if len(ps)<(3 if closed else 2):raise ValueError("扫掠路径不足")
    loops=[np.array(a,dtype=float) for a in profile(sec).to_polygons()]
    if not loops:raise ValueError("扫掠截面为空")
    n=sum(map(len,loops));flat=np.concatenate(loops)
    verts=[]
    for i,p in enumerate(ps):
        if not closed and i==0:axis=unit(ps[1]-p)
        elif not closed and i==len(ps)-1:axis=unit(p-ps[i-1])
        else:axis=unit(unit(p-ps[i-1])+unit(ps[(i+1)%len(ps)]-p))
        # Native CurveSweepService.AlignProfileToPathStart keeps profile local X
        # aligned to global Z projected perpendicular to the path tangent (no bank),
        # falling back to X/Y for near-vertical tangents.
        ref=np.array([0.,0,1.])
        proj=ref-axis*(ref@axis)
        if np.linalg.norm(proj)<1e-6:
            ref=np.array([1.,0,0.]);proj=ref-axis*(ref@axis)
        if np.linalg.norm(proj)<1e-6:
            ref=np.array([0.,1,0.]);proj=ref-axis*(ref@axis)
        x=unit(proj);y=unit(np.cross(axis,x))
        verts.extend(p+flat[:,0,None]*x+flat[:,1,None]*y)
    tris=[]
    for j in range(len(ps) if closed else len(ps)-1):
        a=j*n;b=((j+1)%len(ps))*n;k=0
        for loop in loops:
            for i in range(len(loop)):
                l=k+i;r=k+(i+1)%len(loop)
                tris.extend([(a+l,a+r,b+r),(a+l,b+r,b+l)])
            k+=len(loop)
    if not closed:
        cap=triangulate(loops)
        for a,b,c in cap:
            tris.append((int(c),int(b),int(a)))
            off=(len(ps)-1)*n
            tris.append((off+int(a),off+int(b),off+int(c)))
    return checked(Manifold(Mesh64(np.ascontiguousarray(verts,dtype=np.float64),np.ascontiguousarray(tris,dtype=np.uint64))),"曲线扫掠")

def AddContinuousMember(parts,role,prof,path,bendRadius,smooth,closed):
    path=[P(*vec(p)) for p in path]
    used=[]
    for p in path:
        if not used or p.DistanceTo(used[-1])>2:used.append(p)
    if closed and used[0].DistanceTo(used[-1])<2:used.pop()
    if smooth and len(used)>=3:
        dense=_fit_circle_path(used,closed)
        if dense:used=dense
        add(parts,role,prof.Name,sweep_profile(prof,used,closed),used[0],used[-1],"sweep")
    else:
        overlap=max(10,max(prof.H,prof.B)*.32)
        for i in range(len(used) if closed else len(used)-1):
            a,b=used[i],used[(i+1)%len(used)]
            if a.DistanceTo(b)>=8:AddMemberExtended(parts,role,prof,a,b,overlap)

def AddHelixChords(parts,role,prof,radius,height,totalRad,z0):
    n=max(16,math.ceil(abs(totalRad)*180/math.pi/8))
    path=[P(radius*math.cos(totalRad*i/n),radius*math.sin(totalRad*i/n),height*i/n+z0) for i in range(n+1)]
    add(parts,role,prof.Name,sweep_profile(prof,path),path[0],path[-1],"sweep")
