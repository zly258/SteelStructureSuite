# SPDX-License-Identifier: GPL-3.0-only
"""Explicit true circular sweep of polygon, circular tube, or curveSegments, arbitrary world plane."""
import math
import numpy as np
from manifold3d import CircularQuality,Manifold,Error
from .geometry import poly,checked,Part,Model
from .profile_extrusion import _vec,validate as validate_prism
KEY="ProfileRevolution"
TOL=.002
ALLOWED_SPEC_KEYS=frozenset({"profile","circularTube","curveSegments","allowAxisTouch","helixRiseMm","axis","radialDirection","radiusMm","sweepDeg","role","sourceId"})
ALLOWED_CURVE_SEGMENT_KEYS=frozenset({"type","start","end","mid","center","semiAxisR","semiAxisZ","startAngleDeg","endAngleDeg","points"})

def _finite_num(v):
    return isinstance(v,(int,float)) and not isinstance(v,bool) and math.isfinite(v)

def _sample_curve_segments(segs):
    if not isinstance(segs,list) or not segs:
        raise ValueError("curveSegments must be a non-empty list")
    pts=[];seg_ends=[]
    for seg in segs:
        if not isinstance(seg,dict) or set(seg)-ALLOWED_CURVE_SEGMENT_KEYS or not isinstance(seg.get("type"),str) or not seg["type"].strip():
            raise ValueError("curveSegments contains invalid segment")
        kind=seg["type"].strip()
        if kind=="line":
            s=_vec(seg.get("start"),2,1e7);e=_vec(seg.get("end"),2,1e7)
            if not pts:pts.append([float(s[0]),float(s[1])])
            pts.append([float(e[0]),float(e[1])])
            seg_ends.append(([float(s[0]),float(s[1])],[float(e[0]),float(e[1])]))
        elif kind=="arc":
            s=_vec(seg.get("start"),2,1e7);e=_vec(seg.get("end"),2,1e7)
            if seg.get("mid") is not None:
                m=_vec(seg.get("mid"),2,1e7)
                x1,y1=float(s[0]),float(s[1]);x2,y2=float(m[0]),float(m[1]);x3,y3=float(e[0]),float(e[1])
                d=2.0*(x1*(y2-y3)+x2*(y3-y1)+x3*(y1-y2))
                if abs(d)<1e-8:raise ValueError("curveSegments arc points are collinear")
                cx=((x1*x1+y1*y1)*(y2-y3)+(x2*x2+y2*y2)*(y3-y1)+(x3*x3+y3*y3)*(y1-y2))/d
                cy=((x1*x1+y1*y1)*(x3-x2)+(x2*x2+y2*y2)*(x1-x3)+(x3*x3+y3*y3)*(x2-x1))/d
                r=math.hypot(x1-cx,y1-cy)
                a1=math.atan2(y1-cy,x1-cx);a2=math.atan2(y2-cy,x2-cx);a3=math.atan2(y3-cy,x3-cx)
                norm=lambda a:((a-a1)%(2*math.pi)+2*math.pi)%(2*math.pi)
                d2,d3=norm(a2),norm(a3)
                sweep=d3 if d2<d3 else d3-2*math.pi
                if not pts:pts.append([x1,y1])
                for i in range(1,33):
                    a=a1+sweep*i/32.0
                    pts.append([cx+r*math.cos(a),cy+r*math.sin(a)])
            elif seg.get("center") is not None:
                c=_vec(seg.get("center"),2,1e7)
                cx,cy=float(c[0]),float(c[1])
                r=math.hypot(float(s[0])-cx,float(s[1])-cy)
                if r<1e-4:raise ValueError("curveSegments arc radius invalid")
                a1=math.atan2(float(s[1])-cy,float(s[0])-cx)
                a2=math.atan2(float(e[1])-cy,float(e[0])-cx)
                sweep=a2-a1
                while sweep<=-math.pi:sweep+=2*math.pi
                while sweep>math.pi:sweep-=2*math.pi
                if not pts:pts.append([float(s[0]),float(s[1])])
                for i in range(1,33):
                    a=a1+sweep*i/32.0
                    pts.append([cx+r*math.cos(a),cy+r*math.sin(a)])
            else:
                raise ValueError("curveSegments arc requires mid or center")
            seg_ends.append(([float(s[0]),float(s[1])],[float(e[0]),float(e[1])]))
        elif kind=="ellipseArc":
            c=_vec(seg.get("center"),2,1e7)
            ar,az,a0d,a1d=seg.get("semiAxisR"),seg.get("semiAxisZ"),seg.get("startAngleDeg"),seg.get("endAngleDeg")
            if not all(_finite_num(v) for v in (ar,az,a0d,a1d)) or ar<=0 or az<=0:
                raise ValueError("curveSegments ellipseArc missing or invalid parameters")
            cx,cy=float(c[0]),float(c[1])
            a0=math.radians(a0d);a1=math.radians(a1d)
            sp=[cx+ar*math.cos(a0),cy+az*math.sin(a0)];ep=[cx+ar*math.cos(a1),cy+az*math.sin(a1)]
            if not pts:pts.append(sp)
            for i in range(1,65):
                a=a0+(a1-a0)*i/64.0
                pts.append([cx+ar*math.cos(a),cy+az*math.sin(a)])
            seg_ends.append((sp,ep))
        elif kind=="spline":
            raw_pts=seg.get("points")
            if not isinstance(raw_pts,list) or len(raw_pts)<3:
                raise ValueError("curveSegments spline requires at least 3 points")
            vpts=[_vec(pt,2,1e7) for pt in raw_pts]
            sp=[float(vpts[0][0]),float(vpts[0][1])];ep=[float(vpts[-1][0]),float(vpts[-1][1])]
            if not pts:pts.append(sp)
            for vp in vpts[1:]:pts.append([float(vp[0]),float(vp[1])])
            seg_ends.append((sp,ep))
        else:
            raise ValueError("Unsupported curveSegments type: "+kind)
    for i in range(len(seg_ends)):
        cur=seg_ends[i][1];nxt=seg_ends[(i+1)%len(seg_ends)][0]
        if math.hypot(cur[0]-nxt[0],cur[1]-nxt[1])>1e-2:
            raise ValueError("curveSegments must form a closed continuous loop")
    if len(pts)>2 and math.hypot(pts[0][0]-pts[-1][0],pts[0][1]-pts[-1][1])<1e-2:
        pts.pop()
    if len(pts)<3:
        raise ValueError("curveSegments sampled too few points")
    return pts

def validate(node):
    if set(node)-{"id","tag","structureType","material","placement","profileRevolution"}:raise ValueError("ProfileRevolution only accepts explicit source geometry")
    p=node.get("placement",{});spec=node.get("profileRevolution",{})
    if p.get("mode")!="world" or p.get("rotationDeg",0)!=0 or set(p)-{"mode","origin","rotationDeg"}:raise ValueError("Explicit world origin required")
    if set(spec)-ALLOWED_SPEC_KEYS:raise ValueError("Unsupported revolution property")
    if "allowAxisTouch" in spec and not isinstance(spec["allowAxisTouch"],bool):raise ValueError("allowAxisTouch must be boolean")
    helix_rise=spec.get("helixRiseMm")
    if helix_rise is not None and not _finite_num(helix_rise):raise ValueError("helixRiseMm must be finite number")
    is_helix=helix_rise is not None and abs(helix_rise)>1e-6
    origin=_vec(p.get("origin"),3,1e8);axis=_vec(spec.get("axis"),3,1.00000001);radial=_vec(spec.get("radialDirection"),3,1.00000001)
    if max(abs(np.dot(v,v)-1) for v in [axis,radial])>1e-9 or abs(np.dot(axis,radial))>1e-9:raise ValueError("Orthonormal directions required")
    tangent=np.cross(axis,radial)
    radius=spec.get("radiusMm");sweep=spec.get("sweepDeg")
    if not _finite_num(radius) or not 0<radius<=1e7 or not _finite_num(sweep) or abs(sweep)<.001:
        raise ValueError("Explicit radius and nonzero sweep required")
    if is_helix:
        if abs(sweep)>1080.0 or abs(helix_rise)>1e6:
            raise ValueError("Helical sweep requires |sweepDeg|<=1080 and |helixRiseMm|<=1e6")
    elif not (.001<=abs(sweep)<=359.999 or abs(sweep)==360):
        raise ValueError("Explicit radius and nonzero partial sweep or exact closed 360-degree polygon revolution required")
    has_curve=spec.get("curveSegments") is not None
    if is_helix and has_curve:raise ValueError("Helical sweep does not support curveSegments")
    mode_count=int("profile" in spec)+int("circularTube" in spec)+int(has_curve)
    if mode_count!=1:raise ValueError("Exactly one of profile, circularTube, or curveSegments required")
    if not isinstance(node.get("material"),str) or not node["material"].strip() or not isinstance(spec.get("role"),str) or not spec["role"].strip():raise ValueError("Explicit material/role required")
    tube=spec.get("circularTube")
    sampled=None
    if tube is not None:
        if not is_helix and abs(sweep)==360:raise ValueError("Full-turn revolution is limited to explicit closed polygon annular stock")
        if set(tube)!={"outerDiameterMm","wallThicknessMm"}:raise ValueError("Circular tube requires exact OD/wall")
        OD,W=tube["outerDiameterMm"],tube["wallThicknessMm"]
        if any(not _finite_num(v) or v<=0 for v in [OD,W]) or W>=OD/2:raise ValueError("Invalid tube OD/wall")
        ro=OD/2;ri=ro-W;area=math.pi*(ro*ro-ri*ri);centroid=0;radial_min=-ro;radial_max=ro
    elif has_curve:
        sampled=_sample_curve_segments(spec["curveSegments"])
        points=np.asarray(sampled,dtype=float);nxt=np.roll(points,-1,axis=0)
        cross=points[:,0]*nxt[:,1]-points[:,1]*nxt[:,0]
        signed=float(np.sum(cross))
        area=abs(signed)*0.5
        if area<=1e-4:raise ValueError("curveSegments closed area invalid")
        centroid=float(np.sum((points[:,0]+nxt[:,0])*cross)/(3*signed))
        radial_min=float(points[:,0].min());radial_max=float(points[:,0].max())
    else:
        contour=spec["profile"]
        prism=validate_prism(dict(id="TEMP",structureType="ProfileExtrusion",material=node["material"],placement={"mode":"world","origin":[0,0,0]},profileExtrusion={"profile":contour,"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":1,"role":spec["role"]}))
        points=np.asarray(contour,dtype=float);nxt=np.roll(points,-1,axis=0)
        cross=points[:,0]*nxt[:,1]-points[:,1]*nxt[:,0]
        centroid=np.sum((points[:,0]+nxt[:,0])*cross)/(3*np.sum(cross))
        area=prism["Area"];radial_min=float(points[:,0].min());radial_max=float(points[:,0].max())
    allow_touch=bool(has_curve or spec.get("allowAxisTouch") is True)
    touches_axis=False
    if allow_touch:
        if radius+radial_min<-1e-4:raise ValueError("Profile crosses revolution axis")
        touches_axis=radius+radial_min<=.01
    elif radius+radial_min<=.01:
        raise ValueError("Profile crosses/touches revolution axis")
    rad=math.radians(sweep);lo,hi=sorted([0,rad])
    rise=float(helix_rise) if is_helix else 0.0
    lim=[[],[]]
    for i in range(3):
        u,v=radial[i],tangent[i];phase=math.atan2(v,u);qs=[lo,hi]
        qs.extend(phase+j*math.pi for j in range(-3,4) if lo<phase+j*math.pi<hi)
        proj=[u*math.cos(q)+v*math.sin(q) for q in qs];l,h=min(proj),max(proj)
        r_lo=min(0.0,rise*axis[i]);r_hi=max(0.0,rise*axis[i])
        if tube is not None:
            lim[0].append(origin[i]+radius*l-ro*math.sqrt(l*l+axis[i]*axis[i])+r_lo)
            lim[1].append(origin[i]+radius*h+ro*math.sqrt(h*h+axis[i]*axis[i])+r_hi)
        else:
            lim[0].append(min(origin[i]+(radius+a[0])*l+a[1]*axis[i] for a in points)+r_lo)
            lim[1].append(max(origin[i]+(radius+a[0])*h+a[1]*axis[i] for a in points)+r_hi)
    return {"Node":node,"Frame":np.column_stack([radial,tangent,axis,origin]),"Bounds":np.asarray(lim).ravel(),"Volume":abs(rad)*area*(radius+centroid),"RadiusMax":radius+radial_max,"SampledPoints":sampled,"TouchesAxis":touches_axis,"IsHelix":is_helix}
def _circ(r,center):
    n=max(64,math.ceil(math.pi/math.acos(max(-1,1-min(TOL,r/2)/r))))
    return [(center+r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)]
def build(p):
    node=p["Node"];s=node["profileRevolution"];R=s["radiusMm"];deg=s["sweepDeg"]
    if p.get("IsHelix"):
        raise NotImplementedError("Helical ProfileRevolution (helixRiseMm) offline sweep is not implemented; use CircularTubePath helix or AutoCAD build")
    t=s.get("circularTube")
    pts=p.get("SampledPoints") if p.get("SampledPoints") is not None else s.get("profile")
    if t:
        ro=t["outerDiameterMm"]/2;ri=ro-t["wallThicknessMm"];cs=poly(_circ(ro,R))-poly(_circ(ri,R))
    else:
        cs=poly([(max(0.0,R+x),y) for x,y in pts])
    n=max(3,math.ceil(abs(math.radians(deg))/(2*math.acos(1-TOL/p["RadiusMax"]))))
    if abs(deg)==360:n=4*math.ceil(n/4)
    if n>100000:raise ValueError("Circular sweep offline segment budget exceeded")
    solid=checked(cs.revolve(CircularQuality.for_divisions(n,deg),deg).transform(p["Frame"]),node["id"])
    if abs(deg)==360:
        expected_genus=0 if p.get("TouchesAxis") else 1
        if len(solid.decompose())!=1 or solid.genus()!=expected_genus:
            raise ValueError("Full-turn revolution stock topology disagrees with axis-touch contract")
        if not p.get("TouchesAxis"):
            lo=min(y for x,y in pts);hi=max(y for x,y in pts)
            r=R+min(x for x,y in pts)-.005
            probe=Manifold.cylinder(hi-lo+2,r,r,max(64,n)).translate((0,0,lo-1)).transform(p["Frame"])
            net=probe^solid
            if net.status()!=Error.NoError or not net.is_empty() and net.volume()>.001:
                raise ValueError("Full-turn annular stock has blocked actual through axis")
    vol_tol=max(.02,p["Volume"]*5e-4) if p.get("SampledPoints") is None else max(.05,p["Volume"]*2e-3)
    bound_tol=.01 if p.get("SampledPoints") is None else .25
    if abs(solid.volume()-p["Volume"])>vol_tol or np.max(abs(np.array(solid.bounding_box())-p["Bounds"]))>bound_tol:
        raise ValueError("Arc revolution volume/bounds disagrees with analytic geometry")
    return Model(KEY,p,[Part(node["id"],s["role"],node["material"],solid,(.43,.56,.70))],[])
