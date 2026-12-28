# SPDX-License-Identifier: GPL-3.0-only
"""Explicit concentric RHS/SHS rounded rectangles; no inferred radius."""
import math

def dimensions(s):
    h,b,t,tf,ro,ri=s.H,s.B,s.Tw,s.Tf,s.OuterCornerRadiusMm,s.InnerCornerRadiusMm
    if s.Shape not in ("RectTube","SquareTube") or s.HasTaperedChannel or not all(math.isfinite(x) and x>0 for x in (h,b,t,tf,ro,ri)):
        raise ValueError("Explicit rounded tube requires RHS/SHS and finite positive dimensions")
    if (s.Shape=="SquareTube" and abs(h-b)>1e-8) or abs(t-tf)>1e-8 or abs(ro-ri-t)>1e-8 or 2*ro>=min(h,b):
        raise ValueError("Rounded tube requires equal wall, concentric corner radii and positive flats")
    return h,b,t,ro,ri

def properties(s):
    h,b,t,ro,ri=dimensions(s)
    return h*b-(h-2*t)*(b-2*t)-(4-math.pi)*(ro*ro-ri*ri), 2*(h+b)-(8-2*math.pi)*ro

def support(s,qx,qy):
    h,b,t,ro,ri=dimensions(s)
    return abs(qx)*(h/2-ro)+abs(qy)*(b/2-ro)+ro*math.hypot(qx,qy)

def sample(s,inner=False,sagitta=.001):
    if not math.isfinite(sagitta) or sagitta<=0:raise ValueError("Invalid sagitta")
    h,b,t,ro,ri=dimensions(s)
    h=h/2-(t if inner else 0);b=b/2-(t if inner else 0);r=ri if inner else ro
    corners=((h-r,-b+r, -math.pi/2),(h-r,b-r,0),(-h+r,b-r,math.pi/2),(-h+r,-b+r,math.pi))
    n=max(1,math.ceil((math.pi/2)/(2*math.acos(max(-1,1-sagitta/r)))))
    return [(x+r*math.cos(a+math.pi/2*j/n),y+r*math.sin(a+math.pi/2*j/n)) for x,y,a in corners for j in range(n+1)]
