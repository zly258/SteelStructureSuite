# SPDX-License-Identifier: GPL-3.0-only
"""Explicit true circular and helical sweep of polygon, circular tube, or curveSegments, arbitrary world plane."""
import math
import numpy as np
from manifold3d import CircularQuality,Manifold,Mesh64,Error,triangulate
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

def _helix_bounds_polygon(origin,radial,tangent,axis,radius,rad,rise,points,cos_p,sin_p):
    lo,hi=sorted([0.0,rad])
    lim=[[],[]]
    for k in range(3):
        u,v,w=float(radial[k]),float(tangent[k]),float(axis[k])
        C=(rise/rad)*w
        lo_k=math.inf;hi_k=-math.inf
        for a in points:
            px,py=float(a[0]),float(a[1])
            A=(radius+px)*u-py*sin_p*v
            B=(radius+px)*v+py*sin_p*u
            D=py*cos_p*w
            M=math.hypot(A,B)
            qs=[lo,hi]
            if M>1e-12 and abs(C)<=M:
                phi=math.atan2(B,A)
                beta=math.asin(max(-1.0,min(1.0,C/M)))
                for m in range(-5,6):
                    q1=phi+beta+2.0*math.pi*m
                    if lo<q1<hi:qs.append(q1)
                    q2=phi+(math.pi-beta)+2.0*math.pi*m
                    if lo<q2<hi:qs.append(q2)
            for q in qs:
                val=float(origin[k])+A*math.cos(q)+B*math.sin(q)+C*q+D
                if val<lo_k:lo_k=val
                if val>hi_k:hi_k=val
        lim[0].append(lo_k);lim[1].append(hi_k)
    return np.asarray(lim,dtype=float).ravel()

def _helix_bounds_tube(origin,radial,tangent,axis,radius,rad,rise,ro,helix_len):
    nb=max(360,int(math.ceil(abs(math.degrees(rad))*2.0)))
    s=np.linspace(0.0,1.0,nb+1)
    theta=rad*s
    ct=np.cos(theta)[:,None];st=np.sin(theta)[:,None]
    er=ct*radial[None,:]+st*tangent[None,:]
    et=-st*radial[None,:]+ct*tangent[None,:]
    center=origin[None,:]+radius*er+(rise*s)[:,None]*axis[None,:]
    T=(radius*rad/helix_len)*et+(rise/helix_len)*axis[None,:]
    rad_proj=ro*np.sqrt(np.maximum(0.0,1.0-T*T))
    lo=(center-rad_proj).min(axis=0)
    hi=(center+rad_proj).max(axis=0)
    return np.concatenate([lo,hi])

def validate(node):
    if set(node)-{"id","tag","structureType","material","placement","profileRevolution","trimToHost","hostConstraint","pattern"}:raise ValueError("ProfileRevolution only accepts explicit source geometry")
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
        ro=OD/2;ri=ro-W;area=math.pi*(ro*ro-ri*ri);centroid=0.0;radial_min=-ro;radial_max=ro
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
        centroid=float(np.sum((points[:,0]+nxt[:,0])*cross)/(3*np.sum(cross)))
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
    if is_helix:
        helix_len=math.hypot(radius*abs(rad),rise)
        cos_p=(radius*abs(rad))/helix_len
        sin_p=(1.0 if rad>=0 else -1.0)*(rise/helix_len)
        moment=area*centroid
        volume=area*helix_len+(radius*rad*rad/helix_len)*moment
        if tube is not None:
            bounds=_helix_bounds_tube(origin,radial,tangent,axis,radius,rad,rise,ro,helix_len)
        else:
            bounds=_helix_bounds_polygon(origin,radial,tangent,axis,radius,rad,rise,points,cos_p,sin_p)
    else:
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
        bounds=np.asarray(lim,dtype=float).ravel()
        volume=abs(rad)*area*(radius+centroid)
    return {"Node":node,"Frame":np.column_stack([radial,tangent,axis,origin]),"Bounds":bounds,"Volume":volume,"RadiusMax":radius+radial_max,"SampledPoints":sampled,"TouchesAxis":touches_axis,"IsHelix":is_helix}

def _circ(r,center):
    n=max(64,math.ceil(math.pi/math.acos(max(-1,1-min(TOL,r/2)/r))))
    return [(center+r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)]

def _build_helix_polygon(p,pts_raw,R,rad,rise):
    pts_arr=np.asarray(pts_raw,dtype=float)
    nxt=np.roll(pts_arr,-1,axis=0)
    signed=float(np.sum(pts_arr[:,0]*nxt[:,1]-pts_arr[:,1]*nxt[:,0]))
    if signed<0:
        pts_arr=pts_arr[::-1].copy()
    m=len(pts_arr)
    helix_len=math.hypot(R*abs(rad),rise)
    cos_p=(R*abs(rad))/helix_len
    sin_p=(1.0 if rad>=0 else -1.0)*(rise/helix_len)
    n=max(16,math.ceil(abs(rad)/(2*math.acos(max(-1.0,1.0-TOL/p["RadiusMax"])))))
    if n%2:n+=1
    if n>100000:raise ValueError("Helical sweep offline segment budget exceeded")
    s=np.linspace(0.0,1.0,n+1)[:,None]
    theta=rad*s
    ct=np.cos(theta);st=np.sin(theta)
    px=pts_arr[:,0][None,:];py=pts_arr[:,1][None,:]
    X=(R+px)*ct+py*sin_p*st
    Y=(R+px)*st-py*sin_p*ct
    Z=rise*s+py*cos_p
    verts=np.stack([X,Y,Z],axis=-1).reshape(-1,3)
    i_idx=np.arange(n,dtype=np.uint32)[:,None]
    j_idx=np.arange(m,dtype=np.uint32)[None,:]
    j_nxt=(j_idx+1)%m
    even_m=np.broadcast_to((i_idx%2)==0,(n,m)).ravel()[:,None]
    v00=(i_idx*m+j_idx).ravel()
    v01=(i_idx*m+j_nxt).ravel()
    v10=((i_idx+1)*m+j_idx).ravel()
    v11=((i_idx+1)*m+j_nxt).ravel()
    if rad>0:
        side1=np.where(even_m,np.column_stack([v00,v10,v11]),np.column_stack([v00,v10,v01]))
        side2=np.where(even_m,np.column_stack([v00,v11,v01]),np.column_stack([v01,v10,v11]))
    else:
        side1=np.where(even_m,np.column_stack([v00,v01,v11]),np.column_stack([v00,v01,v10]))
        side2=np.where(even_m,np.column_stack([v00,v11,v10]),np.column_stack([v01,v11,v10]))
    cap_tris=np.asarray(triangulate([pts_arr.tolist()]),dtype=np.uint32)
    end_off=np.uint32(n*m)
    if rad>0:
        start_cap=cap_tris
        end_cap=end_off+cap_tris[:,[0,2,1]]
    else:
        start_cap=cap_tris[:,[0,2,1]]
        end_cap=end_off+cap_tris
    tris=np.vstack([side1,side2,start_cap,end_cap])
    return checked(Manifold(Mesh64(verts,tris)).transform(p["Frame"]),p["Node"]["id"])

def _build_helix_tube(p,ro,ri,R,rad,rise):
    helix_len=math.hypot(R*abs(rad),rise)
    cos_p=(R*abs(rad))/helix_len
    sin_p=(1.0 if rad>=0 else -1.0)*(rise/helix_len)
    m=max(48,math.ceil(math.pi/math.acos(max(-1.0,1.0-min(TOL,ro/2.0)/ro))))
    n=max(16,math.ceil(abs(rad)/(2*math.acos(max(-1.0,1.0-TOL/p["RadiusMax"])))))
    if n*m>500000:
        n=max(32,500000//m)
    phi=2.0*math.pi*np.arange(m,dtype=float)/m
    cphi=np.cos(phi)[None,:];sphi=np.sin(phi)[None,:]
    s=np.linspace(0.0,1.0,n+1)[:,None]
    theta=rad*s
    ct=np.cos(theta);st=np.sin(theta)
    def _ring_verts(r_sec):
        px=r_sec*cphi;py=r_sec*sphi
        X=(R+px)*ct+py*sin_p*st
        Y=(R+px)*st-py*sin_p*ct
        Z=rise*s+py*cos_p
        return np.stack([X,Y,Z],axis=-1).reshape(-1,3)
    verts=np.vstack([_ring_verts(ro),_ring_verts(ri)])
    ring_count=(n+1)*m
    i_idx=np.arange(n,dtype=np.uint32)[:,None]
    j_idx=np.arange(m,dtype=np.uint32)[None,:]
    j_nxt=(j_idx+1)%m
    o00=(i_idx*m+j_idx).ravel();o01=(i_idx*m+j_nxt).ravel()
    o10=((i_idx+1)*m+j_idx).ravel();o11=((i_idx+1)*m+j_nxt).ravel()
    in_off=np.uint32(ring_count)
    i00=in_off+o00;i01=in_off+o01;i10=in_off+o10;i11=in_off+o11
    jj=np.arange(m,dtype=np.uint32);jj_nxt=(jj+1)%m
    so0=jj;so1=jj_nxt;si0=in_off+jj;si1=in_off+jj_nxt
    end_off=np.uint32(n*m)
    eo0=end_off+jj;eo1=end_off+jj_nxt;ei0=in_off+end_off+jj;ei1=in_off+end_off+jj_nxt
    if rad>0:
        ow1=np.column_stack([o00,o10,o11]);ow2=np.column_stack([o00,o11,o01])
        iw1=np.column_stack([i00,i01,i11]);iw2=np.column_stack([i00,i11,i10])
        sc1=np.column_stack([so0,so1,si1]);sc2=np.column_stack([so0,si1,si0])
        ec1=np.column_stack([eo0,ei1,eo1]);ec2=np.column_stack([eo0,ei0,ei1])
    else:
        ow1=np.column_stack([o00,o01,o11]);ow2=np.column_stack([o00,o11,o10])
        iw1=np.column_stack([i00,i10,i11]);iw2=np.column_stack([i00,i11,i01])
        sc1=np.column_stack([so0,si1,so1]);sc2=np.column_stack([so0,si0,si1])
        ec1=np.column_stack([eo0,eo1,ei1]);ec2=np.column_stack([eo0,ei1,ei0])
    tris=np.vstack([ow1,ow2,iw1,iw2,sc1,sc2,ec1,ec2])
    return checked(Manifold(Mesh64(verts,tris)).transform(p["Frame"]),p["Node"]["id"])

def build(p):
    node=p["Node"];s=node["profileRevolution"];R=s["radiusMm"];deg=s["sweepDeg"]
    t=s.get("circularTube")
    if p.get("IsHelix"):
        rad=math.radians(deg);rise=float(s["helixRiseMm"])
        if t:
            ro=t["outerDiameterMm"]/2.0;ri=ro-t["wallThicknessMm"]
            solid=_build_helix_tube(p,ro,ri,R,rad,rise)
        else:
            solid=_build_helix_polygon(p,s["profile"],R,rad,rise)
        if len(solid.decompose())!=1:
            raise ValueError("Helical sweep stock topology must be a single connected component")
        vol_tol=max(.05,p["Volume"]*1e-3)
        bound_tol=.05 if t is None else .1
        if abs(solid.volume()-p["Volume"])>vol_tol or np.max(abs(np.array(solid.bounding_box())-p["Bounds"]))>bound_tol:
            raise ValueError("Helical revolution volume/bounds disagrees with analytic geometry")
        return Model(KEY,p,[Part(node["id"],s["role"],node["material"],solid,(.43,.56,.70))],[])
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
