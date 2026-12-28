# SPDX-License-Identifier: GPL-3.0-only
"""Analytic nominal tapered channel; tightly tessellated only for Manifold."""
import math
import numpy as np

def edges(s):
    vals=(s.H,s.B,s.Tw,s.Tf,s.FlangeSlopeDeg,s.RootRadiusMm,s.ToeRadiusMm,s.FlangeThicknessGaugeMm)
    if s.Shape!="Channel" or not all(math.isfinite(x) and x>0 for x in vals):
        raise ValueError("Explicit tapered channel requires Channel and all positive finite dimensions")
    h,b,t,tf,a,rr,rt,g=vals
    if not t<g<b or not a<30:
        raise ValueError("Require Tw < flange gauge from back < B and 0 < slope < 30 degrees")
    q=math.tan(math.radians(a)); root=tf+(g-t)*q; toe=tf+(g-b)*q
    if toe<=0 or root>=h/2:
        raise ValueError("Invalid flange thickness or web clearance")
    h/=2;b/=2
    p=np.array([(-h,-b),(h,-b),(h,b),(h-toe,b),(h-root,-b+t),(-h+root,-b+t),(-h+toe,b),(-h,b)])
    def unit(v):return v/np.linalg.norm(v)
    def cross(u,v):return u[0]*v[1]-u[1]*v[0]
    fillets=[]; trims=[]
    for i in range(8):
        r=rt if i in (3,6) else rr if i in (4,5) else 0
        if not r:fillets.append((p[i],p[i],None,0,0));trims.append(0);continue
        u=unit(p[(i-1)%8]-p[i]);v=unit(p[(i+1)%8]-p[i])
        theta=math.acos(np.clip(u@v,-1,1)); trim=r/math.tan(theta/2);trims.append(trim)
        fillets.append((p[i]+u*trim,p[i]+v*trim,p[i]+unit(u+v)*(r/math.sin(theta/2)),r,math.copysign(math.pi-theta,cross(-u,v))))
    result=[]
    for i in range(8):
        j=(i+1)%8
        if trims[i]+trims[j]>=np.linalg.norm(p[j]-p[i])-1e-8:raise ValueError("Tapered channel fillets overlap or consume an edge")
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
