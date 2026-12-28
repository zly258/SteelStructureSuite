# SPDX-License-Identifier: GPL-3.0-only
"""Exact nominal 90-degree single-fold contract; Manifold mesh only, bounded sag."""
from dataclasses import dataclass
import math
import numpy as np
from .geometry import CrossSection, poly, checked, transformed, P

SAG = .001

@dataclass
class Fold90:
    radius: float
    thickness: float
    length: float
    rx: float
    ry: float
    rz: float
    a: list
    b: list
    ha: list
    hb: list

    @property
    def outer(self): return self.radius + self.thickness
    @property
    def mid(self): return self.radius + self.thickness / 2
    @property
    def cross_area(self): return math.pi * self.thickness * (2*self.radius + self.thickness)/4
    @property
    def expected_volume(self):
        def net(pts, holes): return area(pts) - sum(math.pi*h[2]**2/4 for h in holes)
        return self.thickness*(net(self.a,self.ha)+net(self.b,self.hb)) + self.cross_area*self.length
    @property
    def label(self):
        return f"PL{self.thickness:g} R{self.radius:g} 90° bend L{self.length:g}"
    @property
    def matrix(self):
        x,y,z=map(math.radians,(self.rx,self.ry,self.rz))
        a,b,c=math.cos(x),math.sin(x),math.cos(y)
        d,e,f=math.sin(y),math.cos(z),math.sin(z)
        return np.array(((e*c,e*d*b-f*a,e*d*a+f*b),(f*c,f*d*b+e*a,f*d*a-e*b),(-d,c*b,c*a)))

def area(pts):
    return abs(sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(pts,pts[1:]+pts[:1])))/2

def nums(raw,n):
    try: values=tuple(map(float,raw.split(',')))
    except (TypeError,ValueError) as exc: raise ValueError("B90 数值非法") from exc
    if len(values)!=n or any(not math.isfinite(v) or abs(v)>1e6 for v in values):
        raise ValueError("B90 数值非法")
    return values

def parse(raw, thickness, length):
    from .dsl import _plate_contour, _plate_holes
    if not isinstance(raw,str) or not raw.startswith("B90:") or len(raw)>250 or \
       not math.isfinite(thickness) or not 2<=thickness<=1e4 or not math.isfinite(length) or not 10<=length<=1e6:
        raise ValueError("B90 长度/厚度/契约非法")
    reg=raw.split('|')
    if len(reg) not in (3,4,5) or not reg[1].startswith("A:") or not reg[2].startswith("B:"):
        raise ValueError("B90 须明确两翼轮廓")
    r,rx,ry,rz=nums(reg[0][4:],4)
    if not .1<=r<=1e5-thickness or max(map(abs,(rx,ry,rz)))>360:
        raise ValueError("B90 半径/旋转非法")
    def wing(s):
        pts=[nums(tok,2) for tok in s.split(';')]
        if not 3<=len(pts)<=48 or pts[:2]!=[(0.,0.),(length,0.)] or any(not 0<=u<=length or v<.1 for u,v in pts[2:]):
            raise ValueError("B90 两翼必须接续完整折弯轴边")
        if _plate_contour(s)!=pts: raise ValueError("B90 轮廓不可重复闭合")
        for a,b,c in zip(pts,pts[1:]+pts[:1],pts[2:]+pts[:2]):
            cross=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
            if math.dist(a,b)<.1 or abs(cross)<=1e-9: raise ValueError("B90 退化边")
        if area(pts)<=.01:raise ValueError("B90 翼面积非法")
        return pts
    a,b=wing(reg[1][2:]),wing(reg[2][2:])
    holes={}
    for item in reg[3:]:
        key=item[:3]
        if key not in ("HA:","HB:") or key in holes:raise ValueError("B90 仅明确每翼一次圆贯孔定义")
        hs=_plate_holes("|C:"+item[3:],a if key=="HA:" else b)
        if any(h[2]<.1 for h in hs):raise ValueError("B90 孔径非法")
        holes[key]=hs
    f=Fold90(r,thickness,length,rx,ry,rz,a,b,holes.get("HA:",[]),holes.get("HB:",[]))
    if not math.isfinite(f.expected_volume) or f.expected_volume<=0:raise ValueError("B90 净体积非法")
    return f

def build(f):
    # Actual concentric quarter annulus from exact tangent endpoints. Each arc's
    # chordal sag <= SAG; flat wings use their source contours, no body scaling.
    n=max(32,math.ceil(math.pi/4/math.acos(1-min(SAG,f.outer/2)/f.outer)))
    def arc(r):
        pts=[(r*math.cos(math.pi/2+math.pi*i/(2*n)),r*math.sin(math.pi/2+math.pi*i/(2*n))) for i in range(n+1)]
        pts[0]=(0.,r);pts[-1]=(-r,0.)
        return pts
    bend=checked(poly(arc(f.outer)+list(reversed(arc(f.radius)))).extrude(f.length),"B90 quarter annulus")
    bend=transformed(bend,P(0,f.length,0),(1,0,0),(0,0,1),(0,-1,0))
    hole_error=0
    def wing(a):
        nonlocal hole_error
        pts,hs=(f.a,f.ha) if a else (f.b,f.hb)
        cs=poly(pts)
        for u,v,d in hs:
            r=d/2
            m=max(128,4*math.ceil(math.pi/(4*math.acos(1-min(SAG,r/2)/r))))
            # exact known inscribed-circle area error; Manifold result measured below.
            hole_error+=(math.pi*r*r-m*r*r*math.sin(2*math.pi/m)/2)*f.thickness
            cs=cs-CrossSection.circle(r,m).translate((u,v))
        s=checked(cs.extrude(f.thickness).translate((0,0,-f.thickness/2)),"B90 wing")
        return transformed(s,P(-f.mid,0,0) if a else P(0,0,f.mid),(0,1,0),(0,0,-1) if a else (1,0,0),(-1,0,0) if a else (0,0,-1))
    a,b=wing(True),wing(False)
    expected_sum=a.volume()+b.volume()+bend.volume()
    merged=checked(a+bend+b,"B90 continuous sheet")
    if len(merged.decompose())!=1 or abs(merged.volume()-expected_sum)>max(.001,expected_sum*1e-8):
        raise ValueError("B90 两翼与折弯不构成单一连续材料体")
    # Independent exact annular-sector area and discrete error bound.
    bend_error=(f.cross_area-n*(f.outer**2-f.radius**2)*math.sin(math.pi/(2*n))/2)*f.length
    if abs(merged.volume()-(f.expected_volume-bend_error+hole_error))>max(.002,f.expected_volume*1e-7):
        raise ValueError("B90 实际体积与精确标称/离散误差不符")
    return checked(merged.transform(np.column_stack((f.matrix,np.zeros(3)))),"B90 rotated sheet")
