# SPDX-License-Identifier: GPL-3.0-only
"""Explicit closed polygon and arbitrary-direction true solid extrusion; no mesh fallback."""
import math,json
from functools import lru_cache
import numpy as np
from .geometry import poly, checked, Part, Model, frame, transformed
from manifold3d import Manifold
from .explicit_contour import contour,bounds
KEY="ProfileExtrusion"
def _vec(v,n,limit):
    if not isinstance(v,list) or len(v)!=n or any(not isinstance(x,(int,float)) or isinstance(x,bool) or not math.isfinite(x) or abs(x)>limit for x in v):raise ValueError("Invalid finite vector")
    return np.asarray(v,dtype=float)
@lru_cache(maxsize=256)
def _cached_contour(key):
    # Geometry cache key retains JSON number/bool distinction; contour runs
    # identical strict validation on every new geometry (not every instance).
    points,bulges,holes=json.loads(key)
    return contour(points,bulges,holes)

@lru_cache(maxsize=256)
def _cached_local_stock(key,length):
    return _cached_contour(key)[2].extrude(length)

def _fit_radius(sp):
    points=np.asarray(sp.get("profile",[]),dtype=float)
    if points.shape!=(4,2):raise ValueError("Sphere fit requires four-quarter actual circular hollow stock")
    r=float(points[0,0]);expected=np.array([[r,0],[0,r],[-r,0],[0,-r]])
    b=np.asarray(sp.get("profileBulges",[]),dtype=float);h=np.asarray(sp.get("holes",[]),dtype=float)
    if not r>1 or np.max(abs(points-expected))>1e-8 or b.shape!=(4,) or np.max(abs(b-math.tan(math.pi/8)))>1e-9 or h.shape!=(1,3) or max(abs(h[0,:2]))>1e-8 or not 0<h[0,2]<2*r:
        raise ValueError("Sphere fit requires exact concentric circular hollow tube")
    if abs(np.dot(np.cross(sp["axisX"],sp["axisY"]),sp["direction"])-1)>1e-9:raise ValueError("Sphere fit requires true normal stock extrusion")
    return r

def sphere_fit_end(stock,target):
    from .spherical_joint import validate as validate_sphere
    if target.get("structureType")!="SphericalJoint":raise ValueError("Sphere fit target must be a real earlier spherical joint")
    validate_sphere(target)
    sp=stock["profileExtrusion"];r=_fit_radius(sp);R=target["sphericalJoint"]["outerDiameterMm"]/2
    d=np.asarray(sp["direction"],float);delta=np.asarray(target["placement"]["origin"])-np.asarray(stock["placement"]["origin"])
    station=float(delta@d)
    if np.linalg.norm(delta-station*d)>1e-4:raise ValueError("Tube and sphere pole must be coaxial")
    if station<=0:g=-station;end=-1
    elif station>=sp["lengthMm"]:g=station-sp["lengthMm"];end=1
    else:raise ValueError("Sphere center must lie outside tube terminal interval")
    if g<.001 or math.hypot(g,r)>=R-.005:raise ValueError("Entire tube terminal annulus must enter sphere outer envelope")
    return end

def validate(node):
    if set(node)-{"id","tag","structureType","placement","material","profileExtrusion","trimToHost","hostConstraint","pattern"}:raise ValueError("ProfileExtrusion only accepts explicit geometry; no member defaults")
    p=node.get("placement",{});spec=node.get("profileExtrusion",{})
    if p.get("mode")!="world" or p.get("rotationDeg",0)!=0 or set(p)-{"mode","origin","rotationDeg"}:raise ValueError("Explicit world origin; orientation is already defined by the profile frame")
    origin=_vec(p.get("origin"),3,1e8)
    if set(spec)-{"profile","profileBulges","holes","trimAgainst","trimTubeOuterEnvelopeAgainst","sphereFitAgainst","clipPlanes","transverseBores","axisX","axisY","direction","lengthMm","role","sourceId"}:raise ValueError("Unsupported extrusion property")
    x,y,d=[_vec(spec.get(k),3,1.00000001) for k in ("axisX","axisY","direction")]
    if max(abs(np.dot(v,v)-1) for v in [x,y,d])>1e-9 or abs(np.dot(x,y))>1e-9:raise ValueError("Frame and extrusion direction must use unit vectors")
    normal=np.dot(np.cross(x,y),d)
    if normal<=1e-8:raise ValueError("Extrusion direction must point to positive side of profile plane")
    length=spec.get("lengthMm")
    if not isinstance(length,(int,float)) or isinstance(length,bool) or not math.isfinite(length) or not 0<length<=1e6:raise ValueError("Positive millimetre extrusion length required")
    points=spec.get("profile")
    if not isinstance(points,list) or not 3<=len(points)<=128:raise ValueError("Profile needs 3..128 vertices")
    points=[_vec(p,2,1e6).tolist() for p in points]
    key=json.dumps([points,spec.get("profileBulges"),spec.get("holes")],separators=(",",":"),allow_nan=False)
    edges,area,cs=_cached_contour(key)
    trim=spec.get("trimAgainst",[])
    outer=spec.get("trimTubeOuterEnvelopeAgainst",[])
    if not isinstance(trim,list) or not isinstance(outer,list):raise ValueError("Explicit trim lists required")
    trim=trim+outer
    if not isinstance(trim,list) or len(trim)>64 or any(not isinstance(x,str) or not x.strip() or x.casefold()==node["id"].casefold() for x in trim) or len(set(x.casefold() for x in trim))!=len(trim):raise ValueError("Explicit trim requires unique earlier solid IDs")

    sphere_fits=spec.get("sphereFitAgainst",[])
    if not isinstance(sphere_fits,list) or len(sphere_fits)>2 or any(not isinstance(t,str) or not t.strip() or t.casefold()==node["id"].casefold() for t in sphere_fits) or len(set(t.casefold() for t in sphere_fits))!=len(sphere_fits) or any(t.casefold() in set(k.casefold() for k in trim) for t in sphere_fits):
        raise ValueError("Sphere fit requires up to two unique separate prior source references")
    if sphere_fits:_fit_radius(spec)
    if not isinstance(spec.get("role"),str) or not spec["role"].strip() or not isinstance(node.get("material"),str) or not node["material"].strip():raise ValueError("Explicit role and material label required")
    box=bounds(edges,origin,x,y,d*length)
    clips=spec.get("clipPlanes",[])
    if not isinstance(clips,list) or len(clips)>8:raise ValueError("At most eight explicit plane clips")
    for clip in clips:
        if not isinstance(clip,dict) or set(clip)!={"point","normal"}:raise ValueError("Clip plane requires point and normal")
        pt=_vec(clip["point"],3,1e8);n=_vec(clip["normal"],3,1.00000001)
        if abs(np.dot(n,n)-1)>1e-9:raise ValueError("Clip normal must be a unit vector")
        lo=float(np.minimum(box[:3]*n,box[3:]*n).sum());hi=float(np.maximum(box[:3]*n,box[3:]*n).sum())
        if not lo+1e-5<float(np.dot(pt,n))<hi-1e-5:raise ValueError("Clip does not cross stock bounds")
    bores=spec.get("transverseBores",[])
    if not isinstance(bores,list) or len(bores)>128:raise ValueError("At most 128 explicit through bores")
    for bore in bores:
        if not isinstance(bore,dict) or set(bore)!={"center","axis","diameterMm","depthMm","expectedRemovedVolumeMm3"}:raise ValueError("Exact through bore fields required")
        c=_vec(bore["center"],3,1e8);a=_vec(bore["axis"],3,1.00000001)
        if abs(np.dot(a,a)-1)>1e-9 or abs(np.dot(a,d))>.001:raise ValueError("Transverse bore axis must be unit and normal to extrusion direction")
        if np.any(c<box[:3]) or np.any(c>box[3:]):raise ValueError("Bore center outside stock bounds")
        D,H,V=[bore[k] for k in ("diameterMm","depthMm","expectedRemovedVolumeMm3")]
        if any(isinstance(k,bool) or not isinstance(k,(int,float)) or not math.isfinite(k) for k in [D,H,V]) or not .1<=D<=200 or not .5<=H<=100 or V<=0 or abs(V-math.pi*D*D*H/4)>max(.001,V*1e-8):raise ValueError("Invalid actual bore diameter/depth/volume")
    return dict(Node=node,Origin=origin,Frame=np.column_stack([x,y,d,origin]),Area=float(area),Volume=float(area*length*normal),Bounds=box,Section=cs,ContourKey=key)

def build(p):
    node=p["Node"];s=node["profileExtrusion"]
    # Rigid profile-local frame, no scaling; named plane and bore world coordinates
    # are transformed consistently before local booleans and restored exactly.
    origin=p["Frame"][:,3]
    x,y,d=(p["Frame"][:,i] for i in range(3))
    ex=x/np.linalg.norm(x); ez=np.cross(x,y); ez=ez/np.linalg.norm(ez)
    ey=np.cross(ez,ex); Q=np.column_stack((ex,ey,ez)); world=np.column_stack((Q,origin))
    local=np.column_stack((Q.T@x,Q.T@y,Q.T@d,np.zeros(3)))
    solid=checked(_cached_local_stock(p["ContourKey"],s["lengthMm"]).transform(local),node["id"])
    world_stock=checked(solid.transform(world),node["id"])
    if abs(solid.volume()-p["Volume"])>max(.01,p["Volume"]*(5e-4 if s.get("profileBulges") or s.get("holes") else 1e-7)) or np.max(abs(np.array(world_stock.bounding_box())-p["Bounds"]))>.01:raise ValueError("Explicit extrusion volume or bounds disagree with analytic geometry")
    for clip in s.get("clipPlanes",[]):
        n=Q.T@np.asarray(clip["normal"]);pt=Q.T@(np.asarray(clip["point"])-origin)
        before=solid.volume();solid=checked(solid.trim_by_plane(n,float(np.dot(pt,n))),"Explicit plane clip")
        if before-solid.volume()<=.001:raise ValueError("Clip removed no material")
    tools=[];expected_removed=0.;stock_before=solid.volume()
    for bore in s.get("transverseBores",[]):
        c=Q.T@(np.asarray(bore["center"])-origin);a=Q.T@np.asarray(bore["axis"]);r=bore["diameterMm"]/2;h=bore["depthMm"];V=bore["expectedRemovedVolumeMm3"]
        u,v,w=frame(np.zeros(3),a)
        def Cylinder(center,rad,depth):
            return transformed(Manifold.cylinder(depth,rad,rad,256,True),center,u,v,w)
        def inter(A,B):
            q=A^B
            if q.status().name!="NoError":raise ValueError("Bore intersection failed")
            return 0. if q.is_empty() else q.volume()
        guard=Cylinder(c,r+.2,h);guardVol=guard.volume()
        if abs(inter(solid,guard)-guardVol)>max(.001,guardVol*1e-8):raise ValueError("Bore crosses actual edge/root fillet or another bore")
        for sign in (-1,1):
            if inter(solid,Cylinder(c+a*sign*(h/2+.1),r,.19))>.001:raise ValueError("Bore does not intersect both actual leaf faces")
        tool=Cylinder(c,r,h+.5)
        # Validate each bore's drilled leaf on untouched stock and reject any
        # overlap including the required edge guard before one deterministic
        # batch subtraction. Sequential mesh retriangulation can perturb a
        # distant coplanar face enough to cause false guard rejections.
        if any(inter(guard,old)>.001 for old in tools):
            raise ValueError("Transverse bore crosses previous bore or its safety guard")
        tools.append(tool);expected_removed+=V
    if tools:
        from manifold3d import OpType
        solid=checked(Manifold.batch_boolean([solid]+tools,OpType.Subtract),"Transverse bores")
        if abs((stock_before-solid.volume())-expected_removed)>max(.01,expected_removed*.00015) or len(solid.decompose())!=1:raise ValueError("Bore net volume mismatch or disconnected residual")
    if (s.get("clipPlanes") or s.get("transverseBores")) and len(solid.decompose())!=1:
        raise ValueError("Explicit clipped/drilled independent stock contains disconnected remnants")
    solid=checked(solid.transform(world),node["id"])
    colors={"column":(.43,.56,.7),"beam":(.42,.54,.66),"member":(.57,.67,.75),"plate":(.72,.77,.83),"fastener":(.58,.55,.49)}
    return Model(KEY,p,[Part(node["id"],s["role"],node["material"],solid,colors.get(s["role"],(.48,.57,.63)))],[])
