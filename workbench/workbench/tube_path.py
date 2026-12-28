# SPDX-License-Identifier: GPL-3.0-only
"""Planar true circular-tube sweep. Explicit tangent arcs, no guessed corners.
Mesh is only the offline representation of the analytic path and its annulus."""
import math,numpy as np
from manifold3d import Manifold,Mesh64
from .geometry import frame,checked,Part,Model,circular_stock_segments
KEY="CircularTubePath"
SAG=.002
def _num(v,lo,hi):
    return isinstance(v,(float,int)) and not isinstance(v,bool) and math.isfinite(v) and lo<=v<=hi
def _vector(v,n,limit):
    if not isinstance(v,list) or len(v)!=n or any(not _num(x,-limit,limit) for x in v):raise ValueError('finite explicit vector required')
    return np.array(v,float)
def _unit(v):
    n=np.linalg.norm(v)
    if n<1e-9:raise ValueError("zero path segment")
    return v/n
def _cross(a,b):return float(a[0]*b[1]-a[1]*b[0])
def _segment_distance(a,b,c,d):
    # 2D segment intersection or minimum endpoint distances.
    def pt(P,A,B):
        V=B-A;return np.linalg.norm(P-A-np.clip((P-A)@V/(V@V),0,1)*V)
    if _cross(b-a,c-a)*_cross(b-a,d-a)<0 and _cross(d-c,a-c)*_cross(d-c,b-c)<0:return 0.
    return min(pt(a,c,d),pt(b,c,d),pt(c,a,b),pt(d,a,b))
def _path_samples(seg,r):
    if seg[0]=='line':
        a,b=seg[1:3];u=_unit(b-a);return [a,b],[u,u]
    _,a,b,center,axis,angle,R=seg
    k=max(2,math.ceil(abs(angle)/(2*math.acos(1-min(SAG,R*.5)/(R+r)))))
    radial=(a-center)/R
    pts=[];tang=[]
    for i in range(k+1):
        q=angle*i/k;v=np.array([radial[0]*math.cos(q)-radial[1]*math.sin(q),radial[0]*math.sin(q)+radial[1]*math.cos(q)])
        pts.append(center+R*v);tang.append(axis*np.array([-v[1],v[0]]))
    pts[0]=a;pts[-1]=b
    return pts,tang
def _min_distance(a,b,limit):
    # Bounding boxes give fast rejection; exact closest segment pairs limited by
    # the conservative sampled chord deviations.
    A=np.array(a);B=np.array(b)
    amin=A.min(0);amax=A.max(0);bmin=B.min(0);bmax=B.max(0)
    if np.linalg.norm(np.maximum(0,np.maximum(amin-bmax,bmin-amax)))>limit:return limit+1
    best=limit+1
    for x,y in zip(A,A[1:]):
        lo=np.minimum(x,y);hi=np.maximum(x,y)
        for c,d in zip(B,B[1:]):
            if np.linalg.norm(np.maximum(0,np.maximum(lo-np.maximum(c,d),np.minimum(c,d)-hi)))>min(limit,best):continue
            best=min(best,_segment_distance(x,y,c,d))
            if best<=limit:return best
    return best
def validate(node):
    if not isinstance(node,dict) or set(node)-{'id','tag','structureType','placement','material','circularTubePath'} or node.get('structureType')!=KEY:
        raise ValueError("CircularTubePath requires its exact explicit structure type")
    p=node.get('placement');s=node.get('circularTubePath')
    if not isinstance(p,dict) or set(p)-{'mode','origin','rotationDeg'} or p.get('mode')!='world' or p.get('rotationDeg',0)!=0:
        raise ValueError('World origin and explicit orthogonal plane only')
    if not isinstance(s,dict) or set(s)!={'axisX','axisY','points','cornerRadiiMm','outerDiameterMm','wallThicknessMm','startCapMm','endCapMm','role'}:
        raise ValueError("Exact path, radius, wall and both explicit cap lengths required")
    x,y=_vector(s['axisX'],3,1.00000001),_vector(s['axisY'],3,1.00000001);origin=_vector(p['origin'],3,1e8)
    if abs(x@x-1)>1e-9 or abs(y@y-1)>1e-9 or abs(x@y)>1e-9:raise ValueError('orthonormal plane')
    z=np.cross(x,y)
    D,W,c0,c1=[s[k] for k in ('outerDiameterMm','wallThicknessMm','startCapMm','endCapMm')]
    if not _num(D,2,2000) or not _num(W,.1,D/2-.05) or not _num(c0,0,D) or not _num(c1,0,D):
        raise ValueError('Invalid pipe dimensions or explicit cap lengths')
    if not isinstance(s['role'],str) or not s['role'].strip() or not isinstance(node.get('material'),str) or not node['material'].strip():raise ValueError('role and material')
    vs=s['points'];radii=s['cornerRadiiMm']
    if not isinstance(vs,list) or not 2<=len(vs)<=64 or not isinstance(radii,list) or len(radii)!=len(vs)-2:raise ValueError('Path vertices and every inner radius required')
    vs=np.array([_vector(v,2,1e6) for v in vs]);ro=D/2;ri=ro-W
    dirs=[_unit(b-a) for a,b in zip(vs,vs[1:])]
    trims=[0.]; corners=[]
    for i,R in enumerate(radii,1):
        if not _num(R,ro+.1,1e6):raise ValueError('Radius must exceed true outer tube radius')
        vin,vout=dirs[i-1],dirs[i];dot=float(np.clip(vin@vout,-1,1));theta=math.acos(dot)
        if not 1e-5<theta<math.pi-1e-5:raise ValueError('Collinear/reversing vertex; no undefined bend')
        turn=math.copysign(1,_cross(vin,vout));t=R*math.tan(theta/2)
        a=vs[i]-vin*t;b=vs[i]+vout*t
        normal=turn*np.array([-vin[1],vin[0]]);center=a+normal*R
        if abs(np.linalg.norm(b-center)-R)>1e-7:raise ValueError('Bend tangency failure')
        corners.append(('arc',a,b,center,turn,turn*theta,R));trims.append(t)
    trims.append(0.)
    seg=[]
    for i,dr in enumerate(dirs):
        a=vs[i]+dr*trims[i];b=vs[i+1]-dr*trims[i+1]
        remain=float((b-a)@dr)
        req=D+.02 if 0<i<len(dirs)-1 else (c0 if i==0 else c1)
        if len(dirs)==1:req=c0+c1
        if remain<=req+.01:raise ValueError('Adjacent tangency zones or cap overlap / insufficient genuine straight stock')
        seg.append(('line',a,b))
        if i<len(corners):seg.append(corners[i])
    pieces=[_path_samples(q,ro)[0] for q in seg]
    if sum(len(a) for a in pieces)>4096:raise ValueError('Bounded tube path sample budget exceeded')
    # The two tangent lines around one true circular corner are intentionally
    # adjacent through that arc. Other non-adjacent swept portions must stay
    # strictly separate by OD plus the two maximum mesh sagitta errors.
    for i,a in enumerate(seg):
        for j in range(i+2,len(seg)):
            if j==i+2 and a[0]=='line' and seg[j][0]=='line':continue
            if _min_distance(pieces[i],pieces[j],D+2*SAG+.01)<=D+2*SAG+.01:
                raise ValueError('Remote swept tube portions intersect or have ambiguous clearance')
    length=sum(float(np.linalg.norm(q[2]-q[1])) if q[0]=='line' else abs(q[5])*q[6] for q in seg)
    expected=math.pi*((ro*ro-ri*ri)*length+ri*ri*(c0+c1))
    lo=np.full(3,np.inf);hi=-lo
    for q in seg:
        pp,tt=_path_samples(q,ro)
        for pt,t in zip(pp,tt):
            center=origin+pt[0]*x+pt[1]*y
            tang=t[0]*x+t[1]*y
            support=ro*np.sqrt(np.maximum(0,1-tang*tang))
            lo=np.minimum(lo,center-support);hi=np.maximum(hi,center+support)
    box=np.r_[lo,hi]
    return dict(Node=node,Origin=origin,Plane=np.column_stack((x,y,z)),Segments=seg,OuterRadius=ro,InnerRadius=ri,StartCap=c0,EndCap=c1,Length=length,Volume=expected,Bounds=box)
def _sweep_solid(plan,r,start_cap,end_cap):
    seg=plan['Segments'];cent=[];tan=[]
    for i,s in enumerate(seg):
        p,u=_path_samples(s,r)
        if i==0:p[0]=p[0]+u[0]*start_cap
        if i==len(seg)-1:p[-1]=p[-1]-u[-1]*end_cap
        if i:
            if np.linalg.norm(cent[-1]-p[0])>1e-7 or np.linalg.norm(tan[-1]-u[0])>1e-7:raise ValueError('Tangent continuity failure')
            p,u=p[1:],u[1:]
        cent.extend(p);tan.extend(u)
    n=circular_stock_segments(r)
    a=2*math.pi*np.arange(n)/n;ca=np.cos(a);sa=np.sin(a);verts=[]
    for p,u in zip(cent,tan):
        c=np.array([p[0],p[1],0.]);v=np.array([u[1],-u[0],0.]);b=np.array([0.,0.,1.])
        verts.extend(c+r*(ca[:,None]*b+sa[:,None]*v))
    tr=[]
    for j in range(len(cent)-1):
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n;c=(j+1)*n+(i+1)%n;d=(j+1)*n+i;tr.extend([(a,b,c),(a,c,d)])
    for j in [0,len(cent)-1]:
        c=len(verts);p=cent[j];verts.append([p[0],p[1],0.])
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n;tr.append((c,b,a) if j==0 else (c,a,b))
    arr=np.asarray(verts,dtype=np.float64)@plan['Plane'].T+plan['Origin']
    return checked(Manifold(Mesh64(arr,np.asarray(tr,dtype=np.uint64))),'True source circular tube sweep')
def envelope(plan):
    outer=_sweep_solid(plan,plan['OuterRadius'],0.,0.)
    volume=math.pi*plan['OuterRadius']**2*plan['Length']
    if abs(outer.volume()-volume)>max(.02,volume*.0005) or len(outer.decompose())!=1 or np.max(np.abs(np.asarray(outer.bounding_box())-plan["Bounds"]))>.02:
        raise ValueError('outer envelope volume/connectivity mismatch')
    return outer
def build(plan):
    outer=envelope(plan)
    ri=plan['InnerRadius']
    inner=_sweep_solid(plan,ri,plan['StartCap'],plan['EndCap'])
    s=checked(outer-inner,'circular hollow source path')
    if len(s.decompose())!=1 or abs(s.volume()-plan['Volume'])>max(.02,plan['Volume']*.001) or np.max(np.abs(np.asarray(s.bounding_box())-plan["Bounds"]))>.02:
        raise ValueError('tube actual net volume/connectivity mismatch')
    node=plan['Node']
    return Model(KEY,plan,[Part(node['id'],node['circularTubePath']['role'],node['material'],s,(.82,.68,.35))],[])
