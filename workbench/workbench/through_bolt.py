# SPDX-License-Identifier: GPL-3.0-only
"""Geometry-only true bore/seat validation and catalogue-sized smooth hex fasteners."""
from .geometry import *
from . import machining
from functools import lru_cache
import csv

TOL=1e-5

@lru_cache(maxsize=1)
def catalog():
    with (ROOT/"bolts.csv").open(encoding="utf-8-sig",newline="") as f:
        return {r["Designation"].casefold():r for r in csv.DictReader(f)}

def check_keys(obj,allowed):
    if not isinstance(obj,dict) or set(obj)-set(allowed.split()):raise ValueError("ThroughBolt: unknown fields")
def num(v):
    if not isinstance(v,(float,int)) or isinstance(v,bool) or not math.isfinite(v) or abs(v)>1e8:raise ValueError("ThroughBolt: nonfinite dimension")
    return float(v)
def rotation(a):
    a=math.radians(a);return np.array([[math.cos(a),-math.sin(a),0],[math.sin(a),math.cos(a),0],[0,0,1]])
def plan(c,nodes):
    from .dsl import _plate_contour,_plate_holes
    check_keys(c,"id connectionType placement members detailing")
    if c.get("connectionType")!="ThroughBolt" or not isinstance(c.get("id"),str) or not c["id"].strip():raise ValueError("ThroughBolt: invalid connection")
    m=c.get("members");d=c.get("detailing");pl=c.get("placement")
    check_keys(m,"mainRef secondaryRef");check_keys(d,"boltDesignation boltLengthMm washerBoreMm nutAcrossFlatsMm");check_keys(pl,"mode origin rotationDeg")
    center=pl.get("origin")
    if pl.get("mode","")!="world" or not isinstance(center,list) or len(center)!=3 or num(pl.get("rotationDeg",0))!=0:raise ValueError("ThroughBolt: explicit world bore center required")
    center=np.array([num(v) for v in center])
    try:host=nodes[m["mainRef"].casefold()];plate=nodes[m["secondaryRef"].casefold()]
    except (KeyError,AttributeError) as exc:raise ValueError("ThroughBolt: references must be actual member and plate") from exc
    if host is plate:raise ValueError("ThroughBolt: distinct mother materials required")
    _, k,p=host;_,pk,pp=plate
    if k not in ("SteelColumn","LinearSteelMember") or pk!="SteelPlate" or pp.get("PlateShapeMode")!="Polygon" or any(p.get(q,v)!=v for q,v in (("SectionAlign","Center"),("PlanAlign","Center"),("BaseType","None"))) or p.get("MemberTaperEndDiameterMm",0):
        raise ValueError("ThroughBolt: only centered straight leaf and flat polygon plate")
    b=catalog().get(str(d.get("boltDesignation","")).casefold())
    if not b or b["BoltKind"] not in ("HighStrengthHex","OrdinaryHex"):raise ValueError("ThroughBolt: unsupported bolt type")
    dia,hole,af,wo,nh,hh,wt=[float(b[q]) for q in ("DiameterMm","HoleDiameterMm","HeadAcrossFlatsMm","WasherOuterDiaMm","NutHeightMm","HeadHeightMm","WasherThicknessMm")]
    length,wb,na=[num(d.get(q)) for q in ("boltLengthMm","washerBoreMm","nutAcrossFlatsMm")]
    if not dia<wb<min(wo,af) or not wb<na or na/math.sqrt(3)>wo/2+TOL:raise ValueError("ThroughBolt: explicit physical washer/nut dimensions required")
    origin=lambda p:np.array([p.get("OriginX",0),p.get("OriginY",0),p.get("OriginZ",0)])
    r=rotation(p.get("RotationDeg",0));pr=rotation(pp.get("RotationDeg",0))
    end=np.array([0,0,p["Height"]]) if k=="SteelColumn" else np.array([p["Span"],0,p.get("EndPointOffsetZ",0.)])
    x0,y0,z=frame(np.zeros(3),end)
    roll=math.radians(p.get("SectionRollDeg",0 if k=="SteelColumn" else {"Vertical":0,"Flat90":90,"Vertical180":180,"Flat270":270}[p.get("SectionOrientation","Vertical")]))
    x=x0*math.cos(roll)+y0*math.sin(roll);y=np.cross(z,x)
    features=machining.plan(p.get("MemberMachining",""),section(p["ColumnSection"]),float(np.linalg.norm(end)),[p.get(q,0) for q in ("StartCutYawDeg","StartCutPitchDeg","EndCutYawDeg","EndCutPitchDeg")])
    matches=[]
    for f in features:
        leaf=x if f.normal_x else y;trans=y if f.normal_x else x
        pos=origin(p)+r@(f.station*z+f.offset*trans+f.center*leaf)
        if f.kind=="H" and np.linalg.norm(pos-center)<=TOL:matches.append((f,r@leaf))
    if len(matches)!=1:raise ValueError("ThroughBolt: exact unique H bore missing")
    f,normal=matches[0];mt=f.thickness;pt=pp["PlateThickness"]
    vertical=pp.get("PlateOrientation")=="Vertical"
    pn=pr@np.array([0,-1,0] if vertical else [0,0,1])
    if np.linalg.norm(np.cross(normal,pn))>1e-8:raise ValueError("ThroughBolt: nonparallel hole axes")
    raw=pp.get("PlateContourSerialized","")
    if "A:" in raw:raise ValueError("ThroughBolt: only straight plate contour")
    outline=_plate_contour(raw);holes=_plate_holes(raw,outline);matched=[]
    for h in holes:
        if len(h)!=3:continue
        pos=origin(pp)+pr@np.array([h[0],0,h[1]] if vertical else [h[0],h[1],pt/2])
        delta=pos-center;dist=float(delta@normal)
        if np.linalg.norm(delta-normal*dist)<=TOL and abs(abs(dist)-(mt+pt)/2)<=TOL:matched.append((h,normal if dist>0 else -normal))
    if len(matched)!=1:raise ValueError("ThroughBolt: no exact coaxial hole and adjacent thickness stack")
    h,axis=matched[0]
    if any(v<dia+.05 or abs(v-hole)>TOL for v in (f.diameter,h[2])) or wo<=max(f.diameter,h[2]):raise ValueError("ThroughBolt: nominal bore incompatible with catalogue")
    _,_,_,flo,fhi,forbidden=machining.face_data(section(p["ColumnSection"]),f.face)
    rseat=wo/2
    if f.station-rseat<=0 or f.station+rseat>=np.linalg.norm(end) or f.offset-rseat<=flo or f.offset+rseat>=fhi or (forbidden and f.offset-rseat<=forbidden[1] and f.offset+rseat>=forbidden[0]):
        raise ValueError("ThroughBolt: washer outside real leaf")
    for other in features:
        if other is f or other.face!=f.face:continue
        ds=max(0,abs(other.station-f.station)-other.axial_half);db=max(0,abs(other.offset-f.offset)-other.trans_half)
        if ds*ds+db*db<rseat*rseat-TOL:raise ValueError("ThroughBolt: nearby member machining cuts washer seat")
    for other in holes:
        if other is h:continue
        half=(other[3]-other[2])/2 if len(other)==5 else 0.
        theta=math.radians(other[4]) if len(other)==5 else 0.
        q=np.array(h[:2])-np.array(other[:2]);v=half*np.array([math.cos(theta),math.sin(theta)])
        u=0 if half==0 else max(-1,min(1,float(q@v/(half*half))))
        if float((q-u*v)@(q-u*v))<(rseat+other[2]/2)**2-TOL:raise ValueError("ThroughBolt: nearby plate machining cuts washer seat")
    def cut_depth(yaw,pitch):
        lo,hi=member_profile_support(section(p["ColumnSection"]),math.tan(math.radians(pitch)),math.tan(math.radians(yaw)))
        return hi-lo
    if f.station-rseat<=cut_depth(p.get("StartCutYawDeg",0),p.get("StartCutPitchDeg",0)) or f.station+rseat>=np.linalg.norm(end)-cut_depth(p.get("EndCutYawDeg",0),p.get("EndCutPitchDeg",0)):
        raise ValueError("ThroughBolt: washer seat conflicts with end cut")
    point=np.array(h[:2])
    for i,a in enumerate(outline):
        a=np.array(a);edge_end=np.array(outline[(i+1)%len(outline)]);v=edge_end-a;n=float(v@v)
        if n<=0:raise ValueError("ThroughBolt: invalid plate edge")
        q=point-a-v*max(0,min(1,float((point-a)@v/n)))
        if float(q@q)<rseat*rseat-TOL:raise ValueError("ThroughBolt: washer outside plate edge")
    if not mt+pt+2*wt+nh+.1<=length<=1000:raise ValueError("ThroughBolt: length does not pass nut")
    return dict(center=center,axis=axis,x=r@z,mt=mt,pt=pt,mh=f.diameter,ph=h[2],dia=dia,length=length,af=af,wo=wo,nh=nh,hh=hh,wt=wt,wb=wb,na=na,main=host[0],second=plate[0],designation=b["Designation"])

def build(c,nodes,parts):
    p=plan(c,nodes)
    low=-p["mt"]/2;mid=p["mt"]/2;high=mid+p["pt"]
    w=p["wt"];shank=p["dia"]/2;outer=p["wo"]/2;bore=p["wb"]/2
    x=p["x"];axis=p["axis"];y=np.cross(axis,x)
    def solid(cs,h,z):return checked(transformed(cs.extrude(h),p["center"]+axis*z,x,y,axis),"ThroughBolt")
    def disk(r):return circle(r,256)
    def ring(outer,inner,h,z):return solid(disk(outer)-disk(inner),h,z)
    def hexagon(af):
        r=af/math.sqrt(3)
        return poly([(r*math.cos(i*math.pi/3),r*math.sin(i*math.pi/3)) for i in range(6)])
    def overlap(a,b):
        inter=a^b
        if inter.status()!=Error.NoError:raise ValueError("ThroughBolt: unknown geometry intersection")
        return 0. if inter.is_empty() else float(inter.volume())
    def one(node):
        s=[part.solid for part in parts if part.id.startswith(node+"/")]
        if len(s)!=1:raise ValueError("ThroughBolt: host must be one solid")
        return s[0]
    member=one(p["main"]);plate=one(p["second"])
    if overlap(member,plate)>.001:raise ValueError("ThroughBolt: host overlap")
    def seat(host,inner,z):
        probe=ring(outer,inner,.02,z)
        actual=overlap(host,probe);expected=probe.volume()
        if abs(actual-expected)>max(.001,expected*.0002):raise ValueError("ThroughBolt: incomplete actual annular seating or mating area")
        return actual/.02
    areas=[seat(member,max(bore,p["mh"]/2),low),seat(member,max(p["mh"],p["ph"])/2,mid-.02),
           seat(plate,max(p["mh"],p["ph"])/2,mid),seat(plate,max(bore,p["ph"]/2),high-.02)]
    ss=[solid(hexagon(p["af"]),p["hh"],low-w-p["hh"]),solid(disk(shank),p["length"],low-w),ring(outer,bore,w,low-w),ring(outer,bore,w,high),solid(hexagon(p["na"])-disk(shank),p["nh"],high+w)]
    for s in ss:
        for old in parts:
            if overlap(s,old.solid)>.001:raise ValueError("ThroughBolt: hardware interferes with steel")
    for i,s in enumerate(ss):
        for q in ss[i+1:]:
            if overlap(s,q)>.001:raise ValueError("ThroughBolt: hardware overlaps")
    for i,(s,role) in enumerate(zip(ss,("Hex head","Shank","Head washer","Nut washer","Hex nut"))):
        add(parts,role,p["designation"],s,kind="bolt")
        parts[-1].id=f'{c["id"]}/P{i+1:04d}'
    return areas
