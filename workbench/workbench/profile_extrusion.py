# SPDX-License-Identifier: GPL-3.0-only
"""Explicit closed polygon and arbitrary-direction true solid extrusion; no mesh fallback."""
import math
import numpy as np
from .geometry import poly, checked, Part, Model
from .explicit_contour import contour,bounds
KEY="ProfileExtrusion"
def _vec(v,n,limit):
    if not isinstance(v,list) or len(v)!=n or any(not isinstance(x,(int,float)) or isinstance(x,bool) or not math.isfinite(x) or abs(x)>limit for x in v):raise ValueError("Invalid finite vector")
    return np.asarray(v,dtype=float)
def validate(node):
    if set(node)-{"id","tag","structureType","placement","material","profileExtrusion"}:raise ValueError("ProfileExtrusion only accepts explicit geometry; no member defaults")
    p=node.get("placement",{});spec=node.get("profileExtrusion",{})
    if p.get("mode")!="world" or p.get("rotationDeg",0)!=0 or set(p)-{"mode","origin","rotationDeg"}:raise ValueError("Explicit world origin; orientation is already defined by the profile frame")
    origin=_vec(p.get("origin"),3,1e8)
    if set(spec)-{"profile","profileBulges","holes","trimAgainst","axisX","axisY","direction","lengthMm","role","sourceId"}:raise ValueError("Unsupported extrusion property")
    x,y,d=[_vec(spec.get(k),3,1.00000001) for k in ("axisX","axisY","direction")]
    if max(abs(np.dot(v,v)-1) for v in [x,y,d])>1e-9 or abs(np.dot(x,y))>1e-9:raise ValueError("Frame and extrusion direction must use unit vectors")
    normal=np.dot(np.cross(x,y),d)
    if normal<=1e-8:raise ValueError("Extrusion direction must point to positive side of profile plane")
    length=spec.get("lengthMm")
    if not isinstance(length,(int,float)) or isinstance(length,bool) or not math.isfinite(length) or not 0<length<=1e6:raise ValueError("Positive millimetre extrusion length required")
    points=spec.get("profile")
    if not isinstance(points,list) or not 3<=len(points)<=128:raise ValueError("Profile needs 3..128 vertices")
    points=[_vec(p,2,1e6).tolist() for p in points]
    edges,area,cs=contour(points,spec.get("profileBulges"),spec.get("holes"))
    trim=spec.get("trimAgainst",[])
    if not isinstance(trim,list) or len(trim)>64 or any(not isinstance(x,str) or not x.strip() or x.casefold()==node["id"].casefold() for x in trim) or len(set(x.casefold() for x in trim))!=len(trim):raise ValueError("Explicit trim requires unique earlier solid IDs")

    if not isinstance(spec.get("role"),str) or not spec["role"].strip() or not isinstance(node.get("material"),str) or not node["material"].strip():raise ValueError("Explicit role and material label required")
    box=bounds(edges,origin,x,y,d*length)
    return dict(Node=node,Origin=origin,Frame=np.column_stack([x,y,d,origin]),Area=float(area),Volume=float(area*length*normal),Bounds=box,Section=cs)

def build(p):
    node=p["Node"];s=node["profileExtrusion"]
    solid=checked(p["Section"].extrude(s["lengthMm"]).transform(p["Frame"]),node["id"])
    if abs(solid.volume()-p["Volume"])>max(.01,p["Volume"]*(5e-4 if s.get("profileBulges") or s.get("holes") else 1e-7)) or np.max(abs(np.array(solid.bounding_box())-p["Bounds"]))>.01:raise ValueError("Explicit extrusion volume or bounds disagree with analytic geometry")
    colors={"column":(.43,.56,.7),"beam":(.42,.54,.66),"member":(.57,.67,.75),"plate":(.72,.77,.83),"fastener":(.58,.55,.49)}
    return Model(KEY,p,[Part(node["id"],s["role"],node["material"],solid,colors.get(s["role"],(.48,.57,.63)))],[])
