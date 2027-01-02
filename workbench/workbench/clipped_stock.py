# SPDX-License-Identifier: GPL-3.0-only
"""Actual catalogued channel stock with real bores and explicit retained halfspaces.
Coordinates of clip planes are in the unrotated stock-builder XYZ frame,
before the independent world placement. The H/B/Z machining frame is unchanged."""
import math,numpy as np
from .geometry import member,section,frame,vec,checked,Model,Part
from . import machining
KEY="ClippedSteelStock"
def num(v,lo,hi):return isinstance(v,(float,int)) and not isinstance(v,bool) and math.isfinite(v) and lo<=v<=hi
def validate(node):
    if not isinstance(node,dict) or set(node)-{'id','tag','structureType','placement','material','clippedSteelStock','trimToHost','hostConstraint','pattern'} or node.get('structureType')!=KEY:
        raise ValueError("Explicit clipped stock only")
    p=node.get('placement');s=node.get('clippedSteelStock')
    if not isinstance(p,dict) or set(p)-{'mode','origin','rotationDeg'} or p.get('mode')!='world' or not isinstance(p.get('origin'),list) or len(p['origin'])!=3 or not all(num(v,-1e8,1e8) for v in p['origin']) or not num(p.get('rotationDeg',0),-360,360):
        raise ValueError("Explicit stock placement")
    if not isinstance(s,dict) or set(s)!={'section','spanMm','deltaZMm','sectionRollDeg','memberMachining','clipPlanes','role'} or not isinstance(s.get('section'),str) or not s['section'].strip() or not isinstance(s.get('role'),str) or not s['role'].strip() or not isinstance(node.get('material'),str) or not node['material'].strip():
        raise ValueError("Explicit clipped stock dimensions, catalog section, machining, clips and role")
    sec=section(s['section'])
    # First source-driven scope deliberately supports actual single-root Channel
    # stock. No arbitrary compound/unported stock substitution.
    if sec.Shape!='Channel':raise ValueError("ClippedSteelStock currently supports actual catalog Channel stock only")
    span,dz,roll=[s[k] for k in ('spanMm','deltaZMm','sectionRollDeg')]
    if not num(span,50,1e6) or not num(dz,-1e6,1e6) or not num(roll,-360,360):raise ValueError("Invalid projected span/rise/roll")
    a=np.zeros(3);b=np.array([span,0,dz]);x0,y0,z=frame(a,b);r=math.radians(roll);x=x0*math.cos(r)+y0*math.sin(r);y=np.cross(z,x)
    length=float(np.linalg.norm(b));raw=s['memberMachining']
    if not isinstance(raw,str) or len(raw)>16384 or any(t.startswith(('F,','N,')) for t in raw.split(';')):
        raise ValueError("Clipped stock supports validated closed H/S/R machining, not open notches/fishmouth")
    features=machining.plan(raw,sec,length)
    planes=s['clipPlanes']
    if not isinstance(planes,list) or not 1<=len(planes)<=8:raise ValueError("One to eight explicit retained planes")
    seen=[];planned=[]
    for cut in planes:
        if not isinstance(cut,dict) or set(cut)!={'point','normal'}:raise ValueError("Explicit retained plane point/normal")
        pt,nn=cut['point'],cut['normal']
        if not isinstance(pt,list) or len(pt)!=3 or not all(num(v,-1e7,1e7) for v in pt) or not isinstance(nn,list) or len(nn)!=3 or not all(num(v,-1.00000001,1.00000001) for v in nn):
            raise ValueError("Invalid finite plane")
        pt=np.array(pt);n=np.array(nn)
        if abs(n@n-1)>1e-9:raise ValueError("Clip normal must be unit")
        h=float(n@pt)
        if any(np.linalg.norm(n-k)<1e-9 and abs(h-q)<1e-7 for k,q in seen):raise ValueError("Duplicate retained plane")
        seen.append((n,h))
        # Actual stock support interval of the channel section has genuine four
        # outer corners. Reject plane wholly beyond stock / redundant.
        extent=abs(n@x)*sec.H/2+abs(n@y)*sec.B/2
        lo=min(0,float(n@b))-extent;hi=max(0,float(n@b))+extent
        if not lo+.001<h<hi-.001:raise ValueError("Plane cannot actually clip stock")
        for f in features:
            transverse=y if f.normal_x else x;leaf=x if f.normal_x else y
            c=z*f.station+transverse*f.offset+leaf*f.center
            depth=f.cutter_length or f.thickness+.2
            margin=float((c-pt)@n)-abs(n@z)*f.axial_half-abs(n@transverse)*f.trans_half-abs(n@leaf)*depth/2
            if margin<=.05:raise ValueError("Retained plane intersects actual machining cutter or its required clearance")
        planned.append((pt,n))
    # Nominal tapered profile analytic area matches native profile integration.
    if sec.HasTaperedChannel:
        from .tapered_channel import properties
        gross=float(properties(sec)[0])*length
    else:
        gross=sec.H*sec.Tw*length+2*(sec.B-sec.Tw)*sec.Tf*length
    net=gross-sum(f.volume for f in features)
    if net<=.001:raise ValueError("Invalid drilled stock analytic volume")
    return dict(Node=node,Section=sec,Start=a,End=b,Preferred=x,Planes=planned,Features=features,BeforeClip=net)
def build(p):
    sec=p['Section'];s=member(sec,p['Start'],p['End'],p['Preferred'])
    if p['Features']:s=machining.apply(s,p['Features'],p['Start'],p['End'],p['Preferred'])
    if abs(s.volume()-p['BeforeClip'])>max(.1,p['BeforeClip']*.0001):
        raise ValueError("Actual drilled stock disagrees with independent analytic pre-clip volume")
    for pt,n in p['Planes']:
        before=s.volume();s=checked(s.trim_by_plane(n,float(n@pt)), "Actual stock halfspace")
        if before-s.volume()<=.001 or len(s.decompose())!=1:raise ValueError("Clip did not remove real material and retain a single stock solid")
    node=p['Node'];pose=node['placement'];s=s.rotate((0,0,pose.get('rotationDeg',0))).translate(tuple(pose['origin']))
    return Model(KEY,p,[Part(node['id'],node['clippedSteelStock']['role'],sec.Name,s,(.45,.58,.67))],[])
