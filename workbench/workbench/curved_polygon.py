# SPDX-License-Identifier: GPL-3.0-only
"""Analytic line/circle-arc closed polygons. Manifold mesh is a separate approximation."""
import math
import numpy as np
from dataclasses import dataclass
TOL=1e-7
TAU=2*math.pi
def length(a,b):return float(np.linalg.norm(a-b))
def unit(a):return a/np.linalg.norm(a)
def perp(a):return np.array([-a[1],a[0]])
def cross(a,b):return float(a[0]*b[1]-a[1]*b[0])
def ptseg(p,a,b):
    d=b-a;n=float(d@d);return length(p,a+d*(0 if n<1e-20 else np.clip((p-a)@d/n,0,1)))
def point(c,r,a):return c+r*np.array([math.cos(a),math.sin(a)])
@dataclass
class Edge:
    a: np.ndarray
    b: np.ndarray
    c: np.ndarray|None=None
    sweep:float=0.
    @property
    def radius(self):return length(self.a,self.c)
    @property
    def start(self):return math.atan2(*(self.a-self.c)[::-1])
    def on(self,p,interior=False):
        if abs(length(p,self.c)-self.radius)>TOL:return False
        d=(math.copysign(1,self.sweep)*(math.atan2(*(p-self.c)[::-1])-self.start))%TAU
        if d>TAU-1e-10:d=0
        return (TOL/self.radius<d<abs(self.sweep)-TOL/self.radius) if interior else d<=abs(self.sweep)+TOL/self.radius
    def mid(self):return point(self.c,self.radius,self.start+self.sweep/2)

def crossings(a,b):
    pts=[];overlap=False
    if a.c is None and b.c is None:
        u=a.b-a.a;v=b.b-b.a;den=cross(u,v)
        if abs(den)<=1e-12*np.linalg.norm(u)*np.linalg.norm(v):
            if abs(cross(b.a-a.a,u))>TOL*np.linalg.norm(u):return pts,overlap
            le=np.linalg.norm(u);d=u/le;t0=(b.a-a.a)@d;t1=(b.b-a.a)@d
            lo=max(0,min(t0,t1));hi=min(le,max(t0,t1))
            if hi-lo>TOL:overlap=True
            elif hi>=lo-TOL:pts.append(a.a+d*(hi+lo)/2)
        else:
            p=a.a+u*cross(b.a-a.a,v)/den
            if ptseg(p,a.a,a.b)<=TOL and ptseg(p,b.a,b.b)<=TOL:pts.append(p)
    elif a.c is None or b.c is None:
        l,c=(a,b) if a.c is None else (b,a)
        u=unit(l.b-l.a);foot=l.a+u*((c.c-l.a)@u);d=length(foot,c.c)
        if d<=c.radius+TOL:
            k=math.sqrt(max(0,c.radius*c.radius-d*d))
            for p in (foot+u*k,foot-u*k):
                if ptseg(p,l.a,l.b)<=TOL and c.on(p):pts.append(p)
    else:
        d=length(a.c,b.c);ra,rb=a.radius,b.radius
        if d<=TOL and abs(ra-rb)<=TOL:
            overlap=a.on(b.a,True) or a.on(b.b,True) or b.on(a.a,True) or b.on(a.b,True) or a.on(b.mid(),True) or b.on(a.mid(),True)
            pts=[p for p in (a.a,a.b,b.a,b.b) if a.on(p) and b.on(p)]
        elif d>TOL and abs(ra-rb)-TOL<=d<=ra+rb+TOL:
            u=(b.c-a.c)/d;t=(ra*ra-rb*rb+d*d)/(2*d);k=math.sqrt(max(0,ra*ra-t*t));f=a.c+u*t
            pts=[p for p in (f+perp(u)*k,f-perp(u)*k) if a.on(p) and b.on(p)]
    return pts,overlap

def area(edges):
    return abs(sum(cross(e.a,e.b)+(e.radius**2*(e.sweep-math.sin(e.sweep)) if e.c is not None else 0.) for e in edges))/2

def parse(raw):
    outer=raw.split('|')[0]
    if len(outer)>250 or outer.startswith("XZ:"):raise ValueError("invalid compact arc polygon")
    edges=[];last=None
    for token in (q for q in outer.split(';') if q):
        arc=token.startswith("A:");v=np.array([float(x) for x in (token[2:] if arc else token).split(',')])
        if len(v)!=(5 if arc else 2) or not np.isfinite(v).all() or np.max(np.abs(v))>1e6:raise ValueError("invalid curve token")
        if arc:
            c=v[:2];r,a,s=v[2:]
            if r<.1 or abs(a)>360 or not 1e-6<=abs(s)<360:raise ValueError("invalid circular arc")
            first=point(c,r,math.radians(a));end=point(c,r,math.radians(a+s));sweep=math.radians(s)
        else:first=end=v
        if last is not None and length(last,first)>1e-8:
            if length(last,first)<=.5:raise ValueError("degenerate line")
            edges.append(Edge(last,first))
        if arc:edges.append(Edge(first,end,c,sweep))
        last=end
    if not edges:raise ValueError("empty boundary")
    close=length(edges[-1].b,edges[0].a)
    if close>1e-8:
        if close<=.5:raise ValueError("degenerate closure")
        edges.append(Edge(edges[-1].b,edges[0].a))
    if len(edges)<2 or area(edges)<=1e-6:raise ValueError("degenerate boundary")
    bounds=[]
    for i,a in enumerate(edges):
        bounds += [a.a,a.b]
        if length(a.b,edges[(i+1)%len(edges)].a)>TOL:raise ValueError("open boundary")
        if a.c is not None:
            bounds += [p for p in (point(a.c,a.radius,k*math.pi/2) for k in range(4)) if a.on(p)]
        for j in range(i+1,len(edges)):
            pts,overlap=crossings(a,edges[j])
            if overlap or any(not(j==i+1 and length(p,a.b)<=TOL*10) and not(i==0 and j==len(edges)-1 and length(p,a.a)<=TOL*10) for p in pts):
                raise ValueError("exact curved boundary intersects/touches itself")
    if np.max(np.abs(bounds))>1e6 or np.min(np.ptp(bounds,axis=0))<=0:raise ValueError("invalid exact extents")
    return edges

def segment_arc_distance(a,b,e):
    if e.c is None:
        if length(a,b)>TOL and crossings(Edge(a,b),e)[0]:return 0.
        return min(ptseg(e.a,a,b),ptseg(e.b,a,b),ptseg(a,e.a,e.b),ptseg(b,e.a,e.b))
    best=min(ptseg(e.a,a,b),ptseg(e.b,a,b))
    for p in (a,b):
        v=p-e.c;n=np.linalg.norm(v)
        if n>TOL and e.on(e.c+v*e.radius/n):best=min(best,abs(n-e.radius))
    if length(a,b)<=TOL:return best
    if crossings(Edge(a,b),e)[0]:return 0.
    for s in (-1,1):
        p=e.c+s*e.radius*perp(unit(b-a))
        if e.on(p):best=min(best,ptseg(p,a,b))
    return best

def inside(edges,x,y,clearance):
    delta=min(clearance/8,.0001)
    for i in range(1,17):
        test=y+delta*i/16
        if all(abs(test-e.a[1])>=1e-10 and abs(test-e.b[1])>=1e-10 and
               (e.c is None or abs(test-e.c[1]-e.radius)>=1e-10 and abs(test-e.c[1]+e.radius)>=1e-10) for e in edges):
            y=test;break
    else:return False
    result=False
    for e in edges:
        if e.c is None:
            a,b=e.a,e.b
            if (a[1]>y)!=(b[1]>y) and x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0]:result=not result
        else:
            dy=y-e.c[1]
            if abs(dy)>=e.radius:continue
            dx=math.sqrt(e.radius**2-dy**2)
            for xx in (e.c[0]-dx,e.c[0]+dx):
                if xx>x and e.on(np.array([xx,y])):result=not result
    return result

def validate_hole(edges,a,b,x,y,r):
    clearance=min(segment_arc_distance(a,b,e) for e in edges)
    return clearance>r+TOL and inside(edges,x,y,clearance)

def sample(edges):
    # Mesh only: <=.005 radial chord error, plus common circular stock stations.
    result=[]
    for e in edges:
        if e.c is None:result.append(tuple(e.a));continue
        r=e.radius;s=abs(e.sweep);sign=math.copysign(1,e.sweep)
        # Use the very same full-circle stations as circular stock. Do not
        # add a second phase of samples inside stock chords: that would leave
        # false gaps at otherwise genuinely coincident curved faces.
        from .geometry import circular_stock_segments
        common=circular_stock_segments(r)
        offsets=[0.]
        offsets += [d for k in range(common) if 1e-9<(d:=(sign*(k*TAU/common-e.start))%TAU)<s-1e-9]
        unique=[]
        for d in sorted(offsets):
            if not unique or d-unique[-1]>1e-9:unique.append(d)
        result.extend(tuple(point(e.c,r,e.start+sign*d)) for d in unique)
        if len(result)>2048:raise ValueError("curve mesh exceeds bounded sample count")
    return result
