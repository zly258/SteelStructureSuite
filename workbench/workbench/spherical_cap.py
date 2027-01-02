# SPDX-License-Identifier: GPL-3.0-only
"""True open-base spherical shell cap with a flat annular base seat."""
import math
import numpy as np
from functools import lru_cache
from .geometry import Model,Part,frame,checked,transformed,poly
from .profile_extrusion import _vec
KEY='SphericalCap'
def number(x):return isinstance(x,(int,float)) and not isinstance(x,bool) and math.isfinite(x)
def validate(node):
    if not isinstance(node,dict) or set(node)-{'id','tag','structureType','material','placement','sphericalCap','trimToHost','hostConstraint','pattern'} or node.get('structureType')!=KEY:
        raise ValueError('SphericalCap requires explicit source shape only')
    p=node.get('placement',{});s=node.get('sphericalCap',{})
    if p.get('mode')!='world' or p.get('rotationDeg',0)!=0 or set(p)-{'mode','origin','rotationDeg'}:raise ValueError('Explicit world base plane center')
    if set(s)!={'baseDiameterMm','riseMm','wallThicknessMm','axis','role'}:raise ValueError('Explicit spherical cap OD, rise, wall, axis and role')
    D,h,t=[s[k] for k in ('baseDiameterMm','riseMm','wallThicknessMm')];r=D/2 if number(D) else -1
    if not all(number(x) for x in (D,h,t)) or not 4<=D<=100000 or not .5<=h<=r or not .2<=t<=h-.2:
        raise ValueError('Shallow/hemispherical shell cap must have a genuine open cavity and positive wall')
    o=_vec(p.get('origin'),3,1e8);a=_vec(s['axis'],3,1.00000001)
    if abs(a@a-1)>1e-9 or not isinstance(node.get('material'),str) or not node['material'].strip() or not isinstance(s['role'],str) or not s['role'].strip():
        raise ValueError('Unit cap axis and explicit role/material')
    R=(r*r+h*h)/(2*h);zc=h-R;ri=R-t;hi=h-t
    if R>1e6 or ri<=abs(zc):raise ValueError('Curvature or inner cavity outside source bounds')
    rb=math.sqrt(ri*ri-zc*zc)
    vol=math.pi*(h*h*(R-h/3)-hi*hi*(ri-hi/3))
    if not math.isfinite(vol) or vol<=.001:raise ValueError('Invalid shell material volume')
    def support(v):return np.where(zc+R*v>=0,zc*v+R,r*np.sqrt(np.maximum(0,1-v*v)))
    bounds=np.r_[o-support(-a),o+support(a)]
    return dict(Node=node,Origin=o,Axis=a,R=R,Zc=zc,Ri=ri,Rb=rb,Volume=vol,Bounds=bounds)
@lru_cache(maxsize=32)
def _local(D,h,t):
    r=D/2;R=(r*r+h*h)/(2*h);zc=h-R;ri=R-t;rb=math.sqrt(ri*ri-zc*zc)
    def arc(rad,base,crown):
        ang=math.atan2(-zc,base);delta=math.pi/2-ang
        count=max(16,min(192,math.ceil(delta/(2*math.acos(1-min(max(.0005,rad*5e-5),rad/2)/rad)))))
        if count>4096:raise ValueError('Cap arc sampling budget')
        q=[[rad*math.cos(x),zc+rad*math.sin(x)] for x in np.linspace(ang,math.pi/2,count+1)]
        q[0]=[base,0.];q[-1]=[0.,crown]
        return q
    pts=arc(R,r,h)+list(reversed(arc(ri,rb,h-t)))
    n=4*math.ceil(min(512,max(64,math.pi/math.acos(1-min(max(.0005,r*5e-5),r/2)/r)))/4)
    if n>4096:raise ValueError('Cap radial sampling budget')
    return checked(poly(pts).revolve(n),'actual spherical cap shell')
def build(plan):
    node=plan['Node'];s=node['sphericalCap'];D,h,t=[s[k] for k in ('baseDiameterMm','riseMm','wallThicknessMm')]
    local=_local(D,h,t)
    if len(local.decompose())!=1:raise ValueError('Disconnected spherical cap shell')
    from manifold3d import Manifold
    # A genuine open-base cavity remains clear up to the inner crown.
    probe=Manifold.cylinder((h-t)*.5,min(plan['Rb']/4,(h-t)/4),min(plan['Rb']/4,(h-t)/4),64).translate((0,0,(h-t)*.1))
    if (local^probe).volume()>.001:raise ValueError('Spherical cap lost its cavity')
    x,y,z=frame([0,0,0],plan['Axis']);sld=checked(transformed(local,plan['Origin'],x,y,z),node['id'])
    if abs(sld.volume()-plan['Volume'])>max(.025,plan['Volume']*.001) or np.max(abs(np.array(sld.bounding_box())-plan['Bounds']))>max(.01,D*5e-5):
        raise ValueError('Actual spherical shell disagrees with analytic bounds/material volume')
    return Model(KEY,plan,[Part(node['id'],s['role'],node['material'],sld,(.72,.77,.80))],[])
