# SPDX-License-Identifier: GPL-3.0-only
"""Analytic tapered-flange channel/I-section or parallel rolled H/I/channel root fillets; tightly tessellated only for Manifold."""
import math
import numpy as np

def edges(s):
    parallel=s.HasParallelRolledRootFillets
    symmetric=s.Shape=="IBeam" or (parallel and s.Shape=="HBeam")
    vals=(s.H,s.B,s.Tw,s.Tf,s.FlangeSlopeDeg,s.RootRadiusMm,s.ToeRadiusMm,s.FlangeThicknessGaugeMm)
    h,b,t,tf,a,rr,rt,g=vals
    if (s.Shape!="Channel" and not symmetric) or s.HasRoundedTube or not all(math.isfinite(x) and x>0 for x in (h,b,t,tf,rr)):
        raise ValueError("Explicit flange geometry requires positive dimensions and Channel or symmetric H/I")
    if parallel and any((s.B2,s.Tf2,s.Lip,s.Gap)):
        raise ValueError("Parallel rolled root fillets require plain H/I or channel sections without unrelated dimensions")
    t=t/2 if symmetric else t
    root=toe=tf
    if not parallel:
        if not all(math.isfinite(x) and x>0 for x in (a,rt,g)):
            raise ValueError("Tapered flange requires positive slope, toe radius and gauge")
        free=b/2 if symmetric else b
        if not t<g<free or not a<30:
            raise ValueError("Require web face < flange gauge from channel back or I center < flange toe and 0 < slope < 30 degrees")
        q=math.tan(math.radians(a)); root=tf+(g-t)*q; toe=tf+(g-free)*q
    elif t>=(b/2 if symmetric else b):
        raise ValueError("Rolled web must be thinner than flange width")
    if toe<=0 or root>=h/2:
        raise ValueError("Invalid flange thickness or web clearance")
    h/=2;b/=2
    p=np.array([(-h,-b),(-h+toe,-b),(-h+root,-t),(h-root,-t),(h-toe,-b),(h,-b),(h,b),(h-toe,b),(h-root,t),(-h+root,t),(-h+toe,b),(-h,b)] if symmetric else [(-h,-b),(h,-b),(h,b),(h-toe,b),(h-root,-b+t),(-h+root,-b+t),(-h+toe,b),(-h,b)])
    radii=[0,rt,rr,rr,rt,0,0,rt,rr,rr,rt,0] if symmetric else [0,0,0,rt,rr,rr,rt,0]
    n=len(p)
    def unit(v):return v/np.linalg.norm(v)
    def cross(u,v):return u[0]*v[1]-u[1]*v[0]
    fillets=[]; trims=[]
    for i in range(n):
        r=radii[i]
        if not r:fillets.append((p[i],p[i],None,0,0));trims.append(0);continue
        u=unit(p[(i-1)%n]-p[i]);v=unit(p[(i+1)%n]-p[i])
        theta=math.acos(np.clip(u@v,-1,1)); trim=r/math.tan(theta/2);trims.append(trim)
        fillets.append((p[i]+u*trim,p[i]+v*trim,p[i]+unit(u+v)*(r/math.sin(theta/2)),r,math.copysign(math.pi-theta,cross(-u,v))))
    result=[]
    for i in range(n):
        j=(i+1)%n
        if trims[i]+trims[j]>=np.linalg.norm(p[j]-p[i])-1e-8:raise ValueError("Tapered flange fillets overlap or consume an edge")
        if fillets[i][3]:result.append(fillets[i])
        result.append((fillets[i][1],fillets[j][0],None,0,0))
    return result

def properties(s):
    es=edges(s)
    area=sum((a[0]*b[1]-a[1]*b[0]+r*r*(w-math.sin(w)))/2 for a,b,c,r,w in es)
    perimeter=sum(r*abs(w) if r else np.linalg.norm(b-a) for a,b,c,r,w in es)
    return area,perimeter

def sample(s,sagitta=.001):
    if not math.isfinite(sagitta) or sagitta<=0:raise ValueError("Invalid sagitta")
    pts=[]
    for a,b,c,r,w in edges(s):
        pts.append(a)
        if not r:continue
        n=max(1,math.ceil(abs(w)/(2*math.acos(max(-1,1-sagitta/r)))))
        angle=math.atan2(a[1]-c[1],a[0]-c[0])
        pts.extend(c+r*np.array([math.cos(angle+w*i/n),math.sin(angle+w*i/n)]) for i in range(1,n))
    return pts
