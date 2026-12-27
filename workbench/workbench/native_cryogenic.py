# SPDX-License-Identifier: GPL-3.0-only
"""Port of main cfeeb8b CryogenicSupportGeometry and CryogenicSupportSolidBuilder.
The standalone library/DSL uses legacy Y-axis; the source dedicated command uses X."""
from .geometry import *

def od_for_dn(dn):
    for d,od in ((15,21.3),(20,26.9),(25,33.7),(32,42.4),(40,48.3),(50,60.3),(65,76.1),(80,88.9),(100,114.3),(125,141.3),(150,168.3),(200,219.1),(250,273.0),(300,323.9),(350,355.6),(400,406.4),(450,457.0),(500,508.0),(600,610.0)):
        if dn<=d:return od
    return dn+16.

def build_cryogenic(key,p):
    dn=p.get("PipeNominalDia",100.)
    if not isinstance(dn,(int,float)) or not math.isfinite(dn):raise ValueError("DN 无效")
    if dn<=0:dn=250.
    r=od_for_dn(dn)*.5; ins=p["SubHeight"]; length=p["Length"]; width=p["Span"]; h=p["Height"]; t=p["PlateThickness"]
    for v in (r,ins,length,width,h,t):
        if not math.isfinite(v) or v<=0:raise ValueError("保冷管托尺寸必须是有限正数")
    bolt=next((b for d,b in ((50,8.),(100,10.),(200,12.),(350,16.)) if dn<=d),20.)
    zc=h+r; ri=r+ins; rj=ri+2.; bt=max(6.,t*.65); rb=rj+bt
    bw=min(80.,length*.22,max(40.,bolt*3.)); station=(length-bw)*.30
    ear_len=max(45.,bolt*3.5); eo=rb+ear_len; by=rb+ear_len*.5
    hr=bolt*.5+1.; nr=bolt*.95; nh=bolt*.8; hh=bolt*.65
    wh=min(width*.5,rb*.60); wb=t; wt=zc-math.sqrt(rb*rb-wh*wh)
    if r<5 or ins<2 or t<4 or bw<2*nr+2 or station<=bw*.5 or wh<t or zc-rb-wb<4:
        raise ValueError("保冷管托尺寸不足：保冷厚度、底部净高、长度或螺栓空间")
    # Matching discretization for all nested shells and the exact cylindrical notches.
    n=max(64,4*math.ceil(math.pi/(4*math.acos(max(-1.,1.-.05/rb)))))
    parts=[]
    def at_box(x,y,z,l,w,h):
        return box((x,y,z-h/2),l,w,h)
    def cyl(x,y,z,radius,length,axis_x=False):
        cs=circle(radius,n).extrude(length).translate((0,0,-length*.5))
        return transformed(cs,(x,y,z),(0,1,0),(0,0,1),(1,0,0)) if axis_x else cs.translate((x,y,z))
    def sub(a,b):
        out=checked(a-b,"保冷管托切除")
        if a.volume()-out.volume()<.001:raise ValueError("切除未实际去除材料")
        return out
    def append(role,spec,solid,kind):
        add(parts,role,spec,solid.rotate((0,0,90)),kind=kind)
        if role.startswith("PIR"):parts[-1].color=(.82,.74,.51)
    def half(x,r0,r1,l,up,role):
        points=[(r1*math.cos(a),r1*math.sin(a)) for a in np.linspace(0 if up else math.pi,math.pi if up else 2*math.pi,n//2+1)]
        points += [(r0*math.cos(a),r0*math.sin(a)) for a in np.linspace(math.pi if up else 2*math.pi,0 if up else math.pi,n//2+1)]
        solid=transformed(poly(points).extrude(l).translate((0,0,-l/2)),(x,0,zc),(0,1,0),(0,0,1),(1,0,0))
        expected=math.pi*.5*(r1*r1-r0*r0)*l
        if abs(solid.volume()-expected)/expected>.002:raise ValueError("保冷半环体积不符")
        append(role,f"R{r0:g}×t{r1-r0:g}×L{l:g}",solid,"shell")
    for up in (True,False):
        half(0,r,ri,length,up,"PIR上半保冷瓦" if up else "PIR下半保冷瓦")
        half(0,ri,rj,length,up,"上半外护壳" if up else "下半外护壳")
    append("管托底板",f"PL{t:g}",at_box(0,0,t/2,length,width,t),"plate")
    for x in (-station,station):
        stock=wt-wb+2
        web=sub(at_box(x,0,wb+stock/2,t,2*wh,stock),cyl(x,0,zc,rb,t+4,True))
        append("弧口承重立板",f"PL{t:g}",web,"plate")
        for up in (True,False):
            half(x,rj,rb,bw,up,"上半钢管夹" if up else "下半钢管夹")
            for sign in (-1,1):
                z=zc+(1 if up else -1)*bt/2
                lug=at_box(x,sign*(rj+eo)/2,z,bw,eo-rj,bt)
                lug=sub(sub(lug,cyl(x,0,zc,rb,bw+4,True)),cyl(x,sign*by,z,hr,bt+4))
                append("带孔紧固耳板",f"PL{bt:g} / Φ{2*hr:g}",lug,"plate")
        for sign in (-1,1):
            y=sign*by; z0=zc-bt; z1=z0+2*bt+nh+2
            def hexsolid(z,length):return poly([(nr*math.cos(i*math.pi/3),nr*math.sin(i*math.pi/3)) for i in range(6)]).extrude(length).translate((x,y,z-length/2))
            append("紧固螺栓杆",f"M{bolt:g}",cyl(x,y,(z0+z1)/2,bolt/2,z1-z0),"bolt")
            append("六角螺栓头",f"M{bolt:g}",hexsolid(z0-hh/2,hh),"bolt")
            z=zc+bt+nh/2
            append("六角螺母",f"M{bolt:g}",sub(hexsolid(z,nh),cyl(x,y,z,bolt/2,nh+4)),"bolt")
    return Model(key,p,parts,["已复刻当前 main 保冷管托原生几何：真实内孔、PIR上下瓦、护壳、管夹、耳板通孔、双弧口承重板和螺栓。按原生库/DSL 的 Y 轴安装方向。"])
