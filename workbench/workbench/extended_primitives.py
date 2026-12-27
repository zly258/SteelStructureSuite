# SPDX-License-Identifier: GPL-3.0-only
"""Native Solid3d primitive contracts implemented using Manifold."""
from .geometry import *
import builtins
ComponentLayerName="主体"; ComponentAccentLayerName="附属"
class Matrix3d:
    @staticmethod
    def Rotation(angle,axis,center):
        a=unit(axis);x,y,z=a;c=math.cos(angle);s=math.sin(angle);K=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
        M=np.eye(3)*c+(1-c)*np.outer(a,a)+s*K;p=vec(center)
        return np.column_stack([M,p-M@p])
P.TransformBy=lambda self,mat:P(*(np.asarray(mat)[:,:3]@vec(self)+np.asarray(mat)[:,3]))
class Spec:
    def __init__(self,solid,kind):self.solid=checked(solid,kind);self.kind=kind
    def TransformBy(self,mat):self.solid=checked(self.solid.transform(mat),self.kind)
def CreateBoxAt(c,x,y,z):return Spec(Manifold.cube((max(2.,x),max(2.,y),max(2.,z)),True).translate(tuple(vec(c))),"板件")
def CreateSphereAt(c,r):return Spec(sphere(c,max(2.,r)),"球节点")
def CreateCylinderAt(c,r,h):
    c=vec(c);h=max(2.,h);return Spec(cylinder_axis(c-[0,0,h/2],c+[0,0,h/2],max(2.,r)),"实心圆杆")
def CreateHollowCylinderAt(c,ro,ri,h):
    c=vec(c);h=max(2.,h);ro=max(4.,ro);ri=max(0.,min(ri,ro-2))
    return Spec(cylinder_axis(c-[0,0,h/2],c+[0,0,h/2],ro,ri),"圆筒壳")
def CreateCylinderAlongAxis(a,b,r):return Spec(cylinder_axis(a,b,max(2.,r)),"实心圆杆")
def CreateBoxBetween(a,b,w,h):
    a=vec(a);b=vec(b);x,y,z=frame(a,b);L=np.linalg.norm(b-a)
    return Spec(transformed(rect(h,w).extrude(L),a,x,y,z),"矩形杆件")
def CreateHollowFrustumAt(c,rb,rt,h,wall):
    rb=max(4.,rb);rt=max(4.,rt);h=max(4.,h);wall=max(2.,wall)
    if min(rb,rt)<=wall+1:raise ValueError("锥壳壁厚超限")
    n=max(64,math.ceil(math.pi/math.acos(1-.1/max(rb,rt))))
    # Revolve a closed meridian; both end apertures remain open, no retained-body cutter.
    wall_section=poly([(rb,0),(rt,h),(rt-wall,h),(rb-wall,0)])
    result=wall_section.revolve(n).translate(tuple(vec(c)-[0,0,h/2]))
    return Spec(result,"锥壳")
def AddSpec(specs,s,layer):
    if s is None:raise ValueError("原生构件生成空件")
    role=f"{layer}{s.kind}"
    kind={"板件":"plate","圆筒壳":"shell","锥壳":"shell","球节点":"bolt"}.get(s.kind,"member")
    add(specs,role,s.kind,s.solid,kind=kind)
def CreateBoxBetweenOriented(a,b,width,thickness,upVector=P.ZAxis):
    a,b=vec(a),vec(b);z=unit(b-a);ref=unit(upVector)
    if abs(ref@z)>=.999:ref=np.array([0.,0,1.]) if abs(z[2])<.9 else np.array([-1.,0,0])
    x=unit(np.cross(ref,z));y=unit(np.cross(z,x))
    if y@unit(upVector)<-1e-12:x,y=-x,-y
    L=np.linalg.norm(b-a)
    return Spec(transformed(rect(max(2,width),max(2,thickness)).extrude(L),a,x,y,z),"矩形杆件")
# Stable orthogonal axes implemented using native SectionOrientationMath.
CreateBoxBetween=lambda a,b,w,t:CreateBoxBetweenOriented(a,b,w,t,P.ZAxis)
def CreateHollowCylinderAlongAxis(a,b,ro,ri):return Spec(cylinder_axis(a,b,ro,ri),"圆管")
def CreateSlopedWebAlongX(pBottom,pTop,lengthX,thickness):
    a,b=vec(pBottom),vec(pTop);d=b-a;L=np.linalg.norm(d)
    m=Spec(Manifold.cube((max(2,lengthX),max(2,thickness),L),True),"斜腹板")
    m.TransformBy(Matrix3d.Rotation(math.atan2(d[1],d[2]),P.XAxis,P.Origin))
    m.solid=m.solid.translate(tuple((a+b)/2))
    return m
