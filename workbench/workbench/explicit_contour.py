# SPDX-License-Identifier: GPL-3.0-only
"""Explicit JSON bulges reuse curved_polygon's exact analytic edge/area tests."""
import math
import numpy as np
from .geometry import poly
from manifold3d import CrossSection, OpType
from . import curved_polygon as cp
TOL=.001
def circle_lattice(r):
    # Identical full-circle station phase for explicit nominal circle outlines and holes.
    # Preserve .001mm chord bound; a multiple of four matches quarter-turn CAD frames.
    n=max(64,math.ceil(math.pi/math.acos(1-min(TOL,r/2)/r)));return (n+3)//4*4
def edge(a,b,bulge):
    d=b-a;length=float(np.linalg.norm(d))
    if length<1e-8:raise ValueError("Duplicate vertex")
    if abs(bulge)<=1e-10:return cp.Edge(a,b)
    t=4*math.atan(bulge);c=(a+b)/2+np.array([-d[1],d[0]])/(2*math.tan(t/2))
    e=cp.Edge(a,b,c,t)
    if not .001<=e.radius<=1e7:raise ValueError("Arc radius out of supported range")
    return e
def contour(points,bulges=None,holes=None):
    v=list(map(np.asarray,points));n=len(v);bulges=[0]*n if bulges is None else bulges
    if not isinstance(bulges,list) or len(bulges)!=n or any(not isinstance(x,(int,float)) or isinstance(x,bool) or not math.isfinite(x) or abs(x)>1 for x in bulges):raise ValueError("Bulges must match vertices; arcs up to 180 degrees")
    edges=[];sample=[]
    for i in range(n):
        if any(cp.length(v[i],v[j])<1e-8 for j in range(i+1,n)):raise ValueError("Duplicate profile vertex")
        e=edge(v[i],v[(i+1)%n],bulges[i]);edges.append(e)
        if e.c is not None:
            common=circle_lattice(e.radius);sign=math.copysign(1,e.sweep);sweep=abs(e.sweep)
            if common>16384:raise ValueError("Profile sample budget exceeded")
            offsets=[0.]+[d for k in range(common) if 1e-9<(d:=(sign*(k*2*math.pi/common-e.start))%(2*math.pi))<sweep-1e-9]
            if len(sample)+len(offsets)>8192:raise ValueError("Profile sample budget exceeded")
            sample.extend(cp.point(e.c,e.radius,e.start+sign*d) for d in sorted(offsets))
        else:sample.append(e.a)
    for i in range(n):
        for j in range(i+1,n):
            shared=edges[i].b if j==i+1 else edges[i].a if i==0 and j==n-1 else None
            pts,overlap=cp.crossings(edges[i],edges[j])
            if overlap or any(shared is None or cp.length(p,shared)>1e-6 for p in pts):raise ValueError("Profile contour self-intersection or tangent contact")
    area=cp.area(edges)
    if area<=1e-8:raise ValueError("Zero contour area")
    holes=[] if holes is None else holes
    if not isinstance(holes,list) or len(holes)>128:raise ValueError("Invalid holes")
    cs=poly(sample); cuts=[]
    for i,h in enumerate(holes):
        if not isinstance(h,list) or len(h)!=3 or any(not isinstance(x,(int,float)) or isinstance(x,bool) or not math.isfinite(x) or abs(x)>1e6 for x in h) or h[2]<=0:raise ValueError("Circular hole requires center and actual diameter")
        p=np.array(h[:2]);r=h[2]/2;clearance=min(cp.segment_arc_distance(p,p,e) for e in edges)
        if clearance<=r+.005 or not cp.inside(edges,p[0],p[1],clearance):raise ValueError("Hole touches/outside exterior")
        if any(cp.length(p,np.array(x[:2]))<=r+x[2]/2+.005 for x in holes[:i]):raise ValueError("Overlapping holes")
        m=circle_lattice(r)
        cuts.append(poly([(p[0]+r*math.cos(2*math.pi*j/m),p[1]+r*math.sin(2*math.pi*j/m)) for j in range(m)]))
        area-=math.pi*r*r
    if area<=1e-8:raise ValueError("No remaining section")
    if cuts:cs=CrossSection.batch_boolean([cs]+cuts,OpType.Subtract)
    return edges,area,cs
def bounds(edges,origin,x,y,offset):
    lo=[];hi=[]
    for k in range(3):
        vv=[]
        for e in edges:
            pts=[e.a,e.b];q=math.atan2(y[k],x[k])
            if e.c is not None:
                for a in [q,q+math.pi]:
                    p=cp.point(e.c,e.radius,a)
                    if e.on(p):pts.append(p)
            vv.extend(origin[k]+p[0]*x[k]+p[1]*y[k] for p in pts)
        lo.append(min(vv)+min(0,offset[k]));hi.append(max(vv)+max(0,offset[k]))
    return np.r_[lo,hi]
