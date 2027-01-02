# SPDX-License-Identifier: GPL-3.0-only
"""True bored sphere/spherical shell from independent explicit source dimensions."""
import math
from functools import lru_cache
import numpy as np
from manifold3d import Manifold
from .geometry import Model,Part,checked,frame,transformed
from .profile_extrusion import _vec
KEY="SphericalJoint"

def validate(node):
    if set(node)-{"id","tag","structureType","material","placement","sphericalJoint","trimToHost","hostConstraint","pattern"}:raise ValueError("SphericalJoint only accepts explicit source geometry")
    p=node.get("placement",{});s=node.get("sphericalJoint",{})
    if p.get("mode")!="world" or p.get("rotationDeg",0)!=0 or set(p)-{"mode","origin","rotationDeg"}:raise ValueError("Explicit world center required")
    if set(s)-{"outerDiameterMm","wallThicknessMm","boreDiameterMm","boreAxis","role","sourceId"}:raise ValueError("Unknown spherical joint field")
    for k in ["outerDiameterMm","wallThicknessMm","boreDiameterMm"]:
        x=s.get(k)
        if isinstance(x,bool) or not isinstance(x,(int,float)) or not math.isfinite(x):raise ValueError("Actual diameter, wall and bore required")
    D,wall,B=[s[k] for k in ["outerDiameterMm","wallThicknessMm","boreDiameterMm"]]
    r=D/2;b=B/2
    if not 10<=D<=2000 or not 0<=wall<r or (0<wall<.5) or not 0<B<D-1:raise ValueError("Sphere dimensions invalid")
    a=_vec(s.get("boreAxis"),3,1.00000001)
    if abs(np.dot(a,a)-1)>1e-9:raise ValueError("Explicit unit bore axis required")
    o=_vec(p.get("origin"),3,1e8)
    if not isinstance(node.get("material"),str) or not node["material"].strip() or not isinstance(s.get("role"),str) or not s["role"].strip():raise ValueError("Explicit material/role required")
    def remaining(R):return 4*math.pi/3*max(0,R*R-b*b)**1.5
    volume=remaining(r)-(remaining(r-wall) if wall else 0)
    if volume<=0:raise ValueError("Invalid remaining sphere")
    limit=math.sqrt(r*r-b*b)
    c=np.abs(a)
    half=np.where(r*c<=limit,r,c*limit+np.sqrt(np.maximum(0,1-c*c))*b)
    return dict(Node=node,Origin=o,Axis=a,Volume=volume,Bounds=np.r_[o-half,o+half])

def _segments(r):
    n=max(128,math.ceil(math.pi / math.acos(1-min(.025,r/2)/r)))
    n=4*math.ceil(n/4)
    if n>2048:raise ValueError("Sphere mesh budget exceeded")
    return n

@lru_cache(maxsize=64)
def _raw_sphere(r):
    return Manifold.sphere(r,_segments(r))

def outer_envelope(p):
    # Exactly the source outside radius and identical mesh lattice/orientation
    # to the actual earlier spherical shell; never a displayed solid ball.
    r=p["Node"]["sphericalJoint"]["outerDiameterMm"]/2
    x,y,z=frame([0,0,0],p["Axis"])
    return transformed(_raw_sphere(r),p["Origin"],x,y,z)

@lru_cache(maxsize=64)
def _local_sphere(r,b,w):
    # Manifold sphere facet budget based on declared .025mm radial chord error;
    # each actual net volume is checked against its analytical value.
    seg=_segments(r)
    solid=_raw_sphere(r)
    if w:solid=solid-Manifold.sphere(r-w,seg)
    drill=Manifold.cylinder(2*r+2,b,b,seg,True)
    return checked(solid-drill,"Local bored sphere")

def build(p):
    n=p["Node"];s=n["sphericalJoint"];r=s["outerDiameterMm"]/2;b=s["boreDiameterMm"]/2;w=s["wallThicknessMm"]
    # Re-use the actual local manifold shell, not translated duplicated boolean recipes.
    x,y,z=frame([0,0,0],p["Axis"])
    solid=checked(transformed(_local_sphere(r,b,w),p["Origin"],x,y,z),n["id"])
    if solid.genus() < 1:raise ValueError("Bore is absent from real spherical solid")
    if abs(solid.volume()-p["Volume"])>max(.03,p["Volume"]*.006) or np.max(abs(np.asarray(solid.bounding_box())-p["Bounds"]))>.06:
        raise ValueError("Spherical solid disagreement with analytic volume/bounds")
    return Model(KEY,p,[Part(n["id"],s["role"],n["material"],solid,(.83,.67,.22))],[])
