# SPDX-License-Identifier: GPL-3.0-only
"""Explicit true circular sweep of polygon or circular tube, arbitrary world plane."""
import math
import numpy as np
from manifold3d import CircularQuality
from .geometry import poly,checked,Part,Model
from .profile_extrusion import _vec,validate as validate_prism
KEY="ProfileRevolution"
TOL=.002
def validate(node):
    if set(node)-{"id","tag","structureType","material","placement","profileRevolution"}:raise ValueError("ProfileRevolution only accepts explicit source geometry")
    p=node.get("placement",{});spec=node.get("profileRevolution",{})
    if p.get("mode")!="world" or p.get("rotationDeg",0)!=0 or set(p)-{"mode","origin","rotationDeg"}:raise ValueError("Explicit world origin required")
    if set(spec)-{"profile","circularTube","axis","radialDirection","radiusMm","sweepDeg","role","sourceId"}:raise ValueError("Unsupported revolution property")
    origin=_vec(p.get("origin"),3,1e8);axis=_vec(spec.get("axis"),3,1.00000001);radial=_vec(spec.get("radialDirection"),3,1.00000001)
    if max(abs(np.dot(v,v)-1) for v in [axis,radial])>1e-9 or abs(np.dot(axis,radial))>1e-9:raise ValueError("Orthonormal directions required")
    tangent=np.cross(axis,radial)
    radius=spec.get("radiusMm");sweep=spec.get("sweepDeg")
    if not isinstance(radius,(int,float)) or isinstance(radius,bool) or not math.isfinite(radius) or not 0<radius<=1e7 or not isinstance(sweep,(int,float)) or isinstance(sweep,bool) or not math.isfinite(sweep) or not .001<=abs(sweep)<=359.999:
        raise ValueError("Explicit radius and nonzero partial sweep required")
    if ("profile" in spec)==("circularTube" in spec):raise ValueError("Exactly one polygon or circular tube required")
    if not isinstance(node.get("material"),str) or not node["material"].strip() or not isinstance(spec.get("role"),str) or not spec["role"].strip():raise ValueError("Explicit material/role required")
    tube=spec.get("circularTube")
    if tube is not None:
        if set(tube)!={"outerDiameterMm","wallThicknessMm"}:raise ValueError("Circular tube requires exact OD/wall")
        OD,W=tube["outerDiameterMm"],tube["wallThicknessMm"]
        if any(not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or v<=0 for v in [OD,W]) or W>=OD/2:raise ValueError("Invalid tube OD/wall")
        ro=OD/2;ri=ro-W;area=math.pi*(ro*ro-ri*ri);centroid=0;radial_min=-ro;radial_max=ro
    else:
        contour=spec["profile"]
        prism=validate_prism(dict(id="TEMP",structureType="ProfileExtrusion",material=node["material"],placement={"mode":"world","origin":[0,0,0]},profileExtrusion={"profile":contour,"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":1,"role":spec["role"]}))
        points=np.asarray(contour,dtype=float);nxt=np.roll(points,-1,axis=0)
        cross=points[:,0]*nxt[:,1]-points[:,1]*nxt[:,0]
        centroid=np.sum((points[:,0]+nxt[:,0])*cross)/(3*np.sum(cross))
        area=prism["Area"];radial_min=points[:,0].min();radial_max=points[:,0].max()
    if radius+radial_min<=.01:raise ValueError("Profile crosses/touches revolution axis")
    rad=math.radians(sweep);lo,hi=sorted([0,rad])
    lim=[[],[]]
    for i in range(3):
        u,v=radial[i],tangent[i];phase=math.atan2(v,u);qs=[lo,hi]
        qs.extend(phase+j*math.pi for j in range(-3,4) if lo<phase+j*math.pi<hi)
        proj=[u*math.cos(q)+v*math.sin(q) for q in qs];l,h=min(proj),max(proj)
        if tube is not None:
            lim[0].append(origin[i]+radius*l-ro*math.sqrt(l*l+axis[i]*axis[i]))
            lim[1].append(origin[i]+radius*h+ro*math.sqrt(h*h+axis[i]*axis[i]))
        else:
            lim[0].append(min(origin[i]+(radius+a[0])*l+a[1]*axis[i] for a in points))
            lim[1].append(max(origin[i]+(radius+a[0])*h+a[1]*axis[i] for a in points))
    return {"Node":node,"Frame":np.column_stack([radial,tangent,axis,origin]),"Bounds":np.asarray(lim).ravel(),"Volume":abs(rad)*area*(radius+centroid),"RadiusMax":radius+radial_max}
def _circ(r,center):
    n=max(64,math.ceil(math.pi/math.acos(max(-1,1-min(TOL,r/2)/r))))
    return [(center+r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)]
def build(p):
    node=p["Node"];s=node["profileRevolution"];R=s["radiusMm"];deg=s["sweepDeg"]
    t=s.get("circularTube")
    if t:
        ro=t["outerDiameterMm"]/2;ri=ro-t["wallThicknessMm"];cs=poly(_circ(ro,R))-poly(_circ(ri,R))
    else:cs=poly([(R+x,y) for x,y in s["profile"]])
    n=max(3,math.ceil(abs(math.radians(deg))/(2*math.acos(1-TOL/p["RadiusMax"]))))
    if n>100000:raise ValueError("Circular sweep offline segment budget exceeded")
    solid=checked(cs.revolve(CircularQuality.for_divisions(n,deg),deg).transform(p["Frame"]),node["id"])
    if abs(solid.volume()-p["Volume"])>max(.02,p["Volume"]*5e-4) or np.max(abs(np.array(solid.bounding_box())-p["Bounds"]))>.01:
        raise ValueError("Arc revolution volume/bounds disagrees with analytic geometry")
    return Model(KEY,p,[Part(node["id"],s["role"],node["material"],solid,(.43,.56,.70))],[])
