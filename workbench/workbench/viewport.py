"""Lightweight actual Manifold mesh viewport, without VTK/OCCT/PyOpenGL.

Desktop uses Qt's native OpenGL 3.2+ VBO/shader path; headless environments
and unsupported graphics drivers use an independent NumPy Z-buffer.  All
paths render the exact triangle meshes returned by Manifold, with no
simplification or fabricated geometry.  Model coordinates remain float64
for checking, picking and software rendering; GPU vertices are translated
to a local origin before float32 upload.
"""
from __future__ import annotations
from dataclasses import dataclass
import math
from pathlib import Path
from types import SimpleNamespace
import time

import numpy as np
from PySide6.QtCore import Qt, Signal, QTimer, QRectF
from PySide6.QtGui import (QGuiApplication, QImage, QPixmap, QPainter, QColor, QFont,
                           QSurfaceFormat, QOpenGLContext, QOffscreenSurface, QVector3D, QPen)
from PySide6.QtWidgets import QWidget, QVBoxLayout, QApplication
from PySide6.QtOpenGLWidgets import QOpenGLWidget
from PySide6.QtOpenGL import (QOpenGLBuffer, QOpenGLShader, QOpenGLShaderProgram,
                              QOpenGLVertexArrayObject, QOpenGLFramebufferObject, QOpenGLFramebufferObjectFormat)

# Camera directions from look target to observer. Front = XZ, top = XY,
# right = YZ. Camera math is identical between hardware and software.
VIEW_AXES = {
    "iso": ((1., -1., .78), (0., 0., 1.), "ISOMETRIC"),
    "front": ((0., -1., 0.), (0., 0., 1.), "FRONT (XZ)"),
    "side": ((1., 0., 0.), (0., 0., 1.), "RIGHT (YZ)"),
    "top": ((0., 0., 1.), (0., 1., 0.), "TOP (XY)"),
}
# normalized screen coordinates (top-left origin)
FOUR_VIEW = {"front": (0, 0, .5, .5), "iso": (.5, 0, .5, .5),
             "top": (0, .5, .5, .5), "side": (.5, .5, .5, .5)}
SELECT_COLOR = np.array([.36, .61, .82], dtype=float)


def _unit(x):
    x = np.asarray(x, dtype=np.float64)
    length = np.linalg.norm(x)
    if length < 1e-14:
        raise ValueError("Degenerate camera direction")
    return x / length


def _basis(direction, up_hint):
    direction = _unit(direction)
    right = _unit(np.cross(-direction, up_hint))
    up = _unit(np.cross(right, -direction))
    return right, up, direction


def _rotate(v, axis, angle):
    axis = _unit(axis)
    return v * math.cos(angle) + np.cross(axis, v) * math.sin(angle) + axis * np.dot(axis, v) * (1-math.cos(angle))


@dataclass
class MeshPart:
    key: str
    vertices: np.ndarray
    triangles: np.ndarray
    color: np.ndarray
    face_normals: np.ndarray
    corner_normals: np.ndarray
    low: np.ndarray
    high: np.ndarray
    edge_indices: np.ndarray
    edge_faces: np.ndarray


def prepare_model(model):
    """Read exact mesh buffers and preserve each part ID/role identity."""
    out = {}
    for part in model.parts:
        key = str(part.id)
        if key in out:
            raise ValueError("Duplicate part identifier: " + key)
        mesh = part.solid.to_mesh64() if callable(getattr(part.solid, "to_mesh64", None)) else part.solid.to_mesh()
        vs = np.ascontiguousarray(mesh.vert_properties[:, :3], dtype=np.float64)
        ts = np.ascontiguousarray(mesh.tri_verts, dtype=np.int64)
        if len(vs) == 0 or len(ts) == 0:
            raise ValueError("Part has an empty mesh: " + key)
        if not np.isfinite(vs).all() or ts.min() < 0 or ts.max() >= len(vs):
            raise ValueError("Invalid mesh coordinates or indices: " + key)
        p = vs[ts]
        cross = np.cross(p[:,1]-p[:,0], p[:,2]-p[:,0])
        length = np.linalg.norm(cross, axis=1)
        # Degenerate triangles should already have been rejected by model QA;
        # rasterization simply gives zero-area facets no screen coverage.
        normals = cross / np.maximum(length[:,None], 1e-30)
        # Smooth coherent curved regions; preserve sharp steel profile creases.
        acc = np.zeros_like(vs)
        area = np.zeros(len(vs), dtype=float)
        for i in range(3):
            np.add.at(acc, ts[:,i], cross)
            np.add.at(area, ts[:,i], length)
        magnitude = np.linalg.norm(acc, axis=1)
        vn = acc / np.maximum(magnitude[:,None], 1e-30)
        coherence = magnitude / np.maximum(area, 1e-30)
        corner = vn[ts]
        use = ((corner * normals[:,None,:]).sum(axis=2) > .866) & (coherence[ts] > .90)
        corner = np.where(use[:,:,None], corner, normals[:,None,:])
        try:
            color = np.asarray(part.color, dtype=float).ravel()[:3]
            if len(color)!=3 or not np.isfinite(color).all(): raise ValueError()
            if color.max()>1: color=color/255
            color=np.clip(color,0,1)
        except (ValueError, TypeError, AttributeError):
            color=np.array([.48,.57,.63])
        # Unique mesh edges and incident faces. Feature lines are creases
        # (normal angle >= 25 degrees), boundary/silhouette edges, not triangulation.
        ed=np.sort(np.concatenate((ts[:,[0,1]],ts[:,[1,2]],ts[:,[2,0]])),axis=1)
        faces=np.tile(np.arange(len(ts),dtype=np.int64),3)
        order=np.lexsort((ed[:,1],ed[:,0]));ed=ed[order];faces=faces[order]
        first=np.r_[True,np.any(ed[1:]!=ed[:-1],axis=1)]
        starts=np.flatnonzero(first);ends=np.r_[starts[1:],len(ed)]
        unique=ed[starts];adj=np.column_stack((faces[starts],faces[ends-1]))
        out[key] = MeshPart(key, vs, ts, color, normals,
                            np.ascontiguousarray(corner), vs.min(axis=0), vs.max(axis=0),unique,adj)
    if not out:
        raise ValueError("The model contains no renderable parts")
    return out


@dataclass
class Camera:
    target: np.ndarray
    direction: np.ndarray
    up: np.ndarray
    half_height: float = 1.
    half_depth: float = 1.
    @property
    def axes(self):
        return _basis(self.direction, self.up)


class MeshScene:
    def __init__(self):
        self.resources = {}
        self.cameras = {}
        self.mode = "iso"
        self.hidden = set()
        self.selected = None
        self.explode_fraction = 0.
        self.edge_mode = True
        self.clip_axis = None
        self.clip_fraction = .5
        self.origin = np.zeros(3)
        self.revision = 0
        self.dimensions = (800,600)
        self._pack_cache = None
        self.reset_cameras()

    def _changed(self):
        self.revision += 1
        self._pack_cache = None

    def clear(self):
        self.resources = {}
        self.hidden.clear()
        self.selected = None
        self.explode_fraction = 0.
        self.clip_axis = None
        self.origin = np.zeros(3)
        self._changed()
        self.reset_cameras()

    def replace(self, resources, preserve_view=False):
        if preserve_view and self.resources:
            prev_clip_axis = self.clip_axis
            prev_clip_fraction = self.clip_fraction
            prev_explode = self.explode_fraction
            prev_selected = self.selected if self.selected in resources else None
            prev_hidden = {k for k in self.hidden if k in resources}
            self.resources = resources
            self.selected = prev_selected
            self.hidden = prev_hidden
            self.explode_fraction = prev_explode
            self.clip_axis = prev_clip_axis
            self.clip_fraction = prev_clip_fraction
            lo, hi = self.bounds(raw=True)
            self.origin = (lo+hi)/2
            self._changed()
            return
        self.clear()
        self.resources = resources
        lo, hi = self.bounds(raw=True)
        self.origin = (lo+hi)/2
        self._changed()
        self.reset_cameras()

    def layout(self, width, height):
        layout = FOUR_VIEW if self.mode=="four" else {self.mode:(0.,0.,1.,1.)}
        return [(name, int(x*width),int(y*height),
                 int((x+w)*width)-int(x*width),int((y+h)*height)-int(y*height))
                for name,(x,y,w,h) in layout.items()]

    def view_at(self, x, y, width, height):
        for name,vx,vy,vw,vh in self.layout(width,height):
            if vx<=x<vx+vw and vy<=y<vy+vh:
                return name,vx,vy,vw,vh
        return None

    def offset(self, resource):
        return ((resource.low+resource.high)/2-self.origin)*self.explode_fraction

    def bounds(self, raw=False):
        parts = [p for k,p in self.resources.items() if raw or k not in self.hidden]
        if not parts:
            return np.array([-1.,-1.,-1.]), np.array([1.,1.,1.])
        return (np.min([p.low+(0 if raw else self.offset(p)) for p in parts],axis=0),
                np.max([p.high+(0 if raw else self.offset(p)) for p in parts],axis=0))

    def set_dimensions(self,w,h,fit=False):
        new=(max(1,int(w)),max(1,int(h)))
        if self.dimensions!=new:
            self.dimensions=new
            if fit: self.fit_current()

    def set_mode(self,name):
        if name not in (*VIEW_AXES,"four"):
            raise ValueError("Unsupported view " + name)
        self.mode=name
        self.reset_cameras()

    def _fit(self,name,cam,width,height):
        lo,hi=self.bounds()
        center=(lo+hi)/2
        corners=np.array([[x,y,z] for x in (lo[0],hi[0])
                          for y in (lo[1],hi[1]) for z in (lo[2],hi[2])])
        right,up,d=cam.axes
        local=corners-center
        cam.target=center
        aspect=max(width,1)/max(height,1)
        cam.half_height=max(np.max(abs(local@up)),np.max(abs(local@right))/aspect,1e-6)*1.17
        cam.half_depth=max(float(np.linalg.norm(hi-lo)),1.)*4

    def reset_cameras(self):
        lo,hi=self.bounds()
        center=(lo+hi)/2
        self.cameras={}
        w,h=self.dimensions
        rect={n:(vw,vh) for n,_,_,vw,vh in self.layout(w,h)}
        for name,(d,u,_) in VIEW_AXES.items():
            cam=Camera(center.copy(),np.array(d,float),np.array(u,float))
            self._fit(name,cam,*rect.get(name,(w,h)))
            self.cameras[name]=cam
        if self.mode=="four":
            scale=max(cam.half_height for cam in self.cameras.values())
            for cam in self.cameras.values():cam.half_height=scale

    def fit_current(self):
        w,h=self.dimensions
        for name,_,_,vw,vh in self.layout(w,h):
            self._fit(name,self.cameras[name],vw,vh)
        if self.mode=="four":
            scale=max(c.half_height for c in self.cameras.values())
            for c in self.cameras.values():c.half_height=scale

    def orbit(self,name,dx,dy):
        cam=self.cameras[name]
        # The four-view sheet always retains canonical directions. Use a
        # single-view selection first to inspect an arbitrary orientation.
        if self.mode=="four":return
        right,up,d=cam.axes
        d=_rotate(d,up,-dx*.007)
        d=_rotate(d,right,-dy*.007)
        u=_rotate(up,right,-dy*.007)
        cam.direction=_unit(d)
        cam.up=_unit(u)

    def pan(self,name,dx,dy,height):
        cam=self.cameras[name]
        right,up,_=cam.axes
        ratio=2*cam.half_height/max(1,height)
        cam.target += (-right*dx+up*dy)*ratio

    def zoom(self,name,delta):
        cam=self.cameras[name]
        value=math.exp(-float(delta)*.001)
        cam.half_height=max(1e-7,min(cam.half_height*value,1e12))
        if self.mode=="four":
            for other in self.cameras.values():other.half_height=cam.half_height

    def select(self,key):
        self.selected=str(key) if key is not None and str(key) in self.resources else None
        self._changed()

    def set_hidden(self,key,hide):
        key=str(key)
        if key not in self.resources:return
        if hide:self.hidden.add(key)
        else:self.hidden.discard(key)
        self._changed()

    def show_all(self):
        self.hidden.clear()
        self._changed()

    def isolate(self,key):
        if str(key) in self.resources:
            self.hidden=set(self.resources)-{str(key)}
            self._changed()

    def set_edge_mode(self,enabled):
        self.edge_mode=bool(enabled)

    def set_explode(self,fraction):
        self.explode_fraction=max(0.,min(float(fraction),1.))
        self._changed()

    def set_clip(self,axis,fraction=.5):
        self.clip_axis=axis if axis in ("x","y","z") else None
        self.clip_fraction=max(0.,min(float(fraction),1.))

    def clip_info(self):
        if not self.clip_axis:return None
        idx="xyz".index(self.clip_axis)
        lo,hi=self.bounds()
        return idx,float(lo[idx]+(hi[idx]-lo[idx])*self.clip_fraction)

    def pack(self):
        """Cache actual triangle arrays for CPU + one interleaved GPU VBO.
        Expanded vertices preserve distinct face/corner normal information."""
        if self._pack_cache is not None:return self._pack_cache
        points=[]; normals=[]; colors=[]; ids=[]; keys=[]
        for key,p in self.resources.items():
            if key in self.hidden:continue
            keys.append(key)
            q=p.vertices[p.triangles]+self.offset(p)
            points.append(q)
            normals.append(p.corner_normals)
            col=SELECT_COLOR if key==self.selected else p.color
            colors.append(np.broadcast_to(col,(len(q),3)))
            ids.append(np.full(len(q),len(keys)-1,dtype=np.int32))
        if points:
            p=np.concatenate(points)
            n=np.concatenate(normals)
            c=np.concatenate(colors)
            i=np.concatenate(ids)
        else:
            p=np.empty((0,3,3));n=p.copy();c=np.empty((0,3));i=np.empty(0,np.int32)
        self._pack_cache=(p,n,c,i,keys)
        return self._pack_cache

    def feature_edges(self, direction=None):
        result=[]
        for key,p in self.resources.items():
            if key in self.hidden:continue
            pair=p.face_normals[p.edge_faces]
            dot=(pair[:,0]*pair[:,1]).sum(axis=1)
            visible=(dot<math.cos(math.radians(25))) | (p.edge_faces[:,0]==p.edge_faces[:,1])
            if direction is not None:
                a=pair[:,0]@direction;b=pair[:,1]@direction
                # Silhouette edges on continuously curved surfaces.
                visible |= ((a>1e-7)&(b<=1e-7))|((b>1e-7)&(a<=1e-7))
            if visible.any():result.append(p.vertices[p.edge_indices[visible]]+self.offset(p))
        return np.concatenate(result) if result else np.empty((0,2,3))
    def pick(self,x,y,width,height):
        view=self.view_at(x,y,width,height)
        if not view:return None
        name,vx,vy,vw,vh=view
        pts,_,_,ids,keys=self.pack()
        if not len(pts):return None
        cam=self.cameras[name]
        screen,z=_project(pts,cam,vw,vh)
        bc=_barycentric_vector(screen,np.array([x-vx,y-vy]))
        valid=np.isfinite(bc).all(axis=1)&(bc>=-1e-7).all(axis=1)
        clip=self.clip_info()
        if clip:
            idx,level=clip
            valid&=(bc*pts[:,:,idx]).sum(axis=1)>=level
        if not valid.any():return None
        depth=(bc*z).sum(axis=1)
        depth[~valid]=-np.inf
        return keys[ids[int(np.argmax(depth))]]


def _project(pts,cam,width,height):
    right,up,d=cam.axes
    local=pts-cam.target
    scale=height/(2*cam.half_height)
    xy=np.empty((*pts.shape[:2],2),dtype=np.float64)
    xy[:,:,0]=local@right*scale+width/2
    xy[:,:,1]=-local@up*scale+height/2
    return xy, local@d


def _barycentric_vector(tri,point):
    a=tri[:,0];b=tri[:,1];c=tri[:,2]
    x=point[0];y=point[1]
    den=(b[:,1]-c[:,1])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,1]-c[:,1])
    with np.errstate(divide="ignore",invalid="ignore"):
        w0=((b[:,1]-c[:,1])*(x-c[:,0])+(c[:,0]-b[:,0])*(y-c[:,1]))/den
        w1=((c[:,1]-a[:,1])*(x-c[:,0])+(a[:,0]-c[:,0])*(y-c[:,1]))/den
    return np.column_stack((w0,w1,1-w0-w1))


def _light(cam):
    r,u,d=cam.axes
    return _unit(.37*r+.55*u+.81*d), _unit(-.65*r+.20*u+.30*d)


# Large exact models use bounded raster batches, not a full expanded mesh copy.
# The same orthographic projection, shading, coverage and true float64 depth
# test are used for every triangle. No geometry decimation or LOD is applied.
_STREAM_TRIANGLE_THRESHOLD = 200000
_RASTER_BATCH = 16384


_EDGE_COLOR = np.array([38, 47, 55], np.uint8)
_SMALL_TRI_MAX_PIXELS = 64
_SMALL_TRI_PIXEL_CHUNK = 262144
_EDGE_SAMPLE_CHUNK = 1048576


def _raster_triangles(rgb,depth,pts,normals,colors,cam,clip):
    if not len(pts):return
    height,width=depth.shape
    tri,z=_project(pts,cam,width,height)
    l1,l2=_light(cam)
    # Corner-normal lighting interpolates brightness without adding per-pixel
    # normal arrays. GPU does the same per-corner shading.
    factor=.45+.45*np.maximum(normals@l1,0)+.10*np.maximum(normals@l2,0)
    vertex_rgb=np.clip(colors[:,None,:]*factor[:,:,None]*255,0,255)
    x0=np.maximum(0,np.ceil(tri[:,:,0].min(axis=1)-.5).astype(np.int64))
    x1=np.minimum(width-1,np.floor(tri[:,:,0].max(axis=1)-.5).astype(np.int64))
    y0=np.maximum(0,np.ceil(tri[:,:,1].min(axis=1)-.5).astype(np.int64))
    y1=np.minimum(height-1,np.floor(tri[:,:,1].max(axis=1)-.5).astype(np.int64))
    a,b,c=tri[:,0],tri[:,1],tri[:,2]
    dy_bc=b[:,1]-c[:,1];dx_cb=c[:,0]-b[:,0]
    dy_ca=c[:,1]-a[:,1];dx_ac=a[:,0]-c[:,0]
    den=dy_bc*dx_ac+dx_cb*(a[:,1]-c[:,1])
    active=np.flatnonzero((x1>=x0)&(y1>=y0)&(abs(den)>1e-12))
    if not len(active):return
    # Drawing near triangles first reduces unnecessary color writes. The
    # actual depth test, not this order, resolves intersections correctly.
    active=active[np.argsort(-np.max(z[active],axis=1))]

    bw=x1[active]-x0[active]+1
    bh=y1[active]-y0[active]+1
    bbox_area=bw*bh
    small_mask=bbox_area<=_SMALL_TRI_MAX_PIXELS
    small_active=active[small_mask]
    large_active=active[~small_mask]

    # Batch-rasterize small triangles to eliminate per-triangle Python/NumPy
    # allocation overhead while preserving exact float64 Z-buffer & tie-breaking.
    if len(small_active):
        s_bw=bw[small_mask];s_area=bbox_area[small_mask]
        cum_area=np.cumsum(s_area)
        start=0;n_small=len(small_active)
        while start<n_small:
            limit=(cum_area[start-1] if start>0 else 0)+_SMALL_TRI_PIXEL_CHUNK
            end=int(np.searchsorted(cum_area,limit,side="right"))
            if end<=start:end=start+1
            batch_idx=small_active[start:end]
            b_bw=s_bw[start:end];b_area=s_area[start:end]
            total_px=int(b_area.sum())
            tri_rep=np.repeat(np.arange(len(batch_idx),dtype=np.int64),b_area)
            offsets=np.cumsum(b_area)-b_area
            local=np.arange(total_px,dtype=np.int64)-np.repeat(offsets,b_area)
            bw_rep=b_bw[tri_rep]
            ly=local//bw_rep;lx=local-ly*bw_rep
            px=x0[batch_idx][tri_rep]+lx
            py=y0[batch_idx][tri_rep]+ly
            xs=px.astype(np.float64)+.5
            ys=py.astype(np.float64)+.5
            g_idx=batch_idx[tri_rep]
            cx_r=c[g_idx,0];cy_r=c[g_idx,1];den_r=den[g_idx]
            w0=(dy_bc[g_idx]*(xs-cx_r)+dx_cb[g_idx]*(ys-cy_r))/den_r
            w1=(dy_ca[g_idx]*(xs-cx_r)+dx_ac[g_idx]*(ys-cy_r))/den_r
            w2=1.0-w0-w1
            covered=(w0>=-1e-8)&(w1>=-1e-8)&(w2>=-1e-8)
            if clip:
                c_idx,c_level=clip
                vv=pts[g_idx,:,c_idx]
                covered&=(w0*vv[:,0]+w1*vv[:,1]+w2*vv[:,2]>=c_level)
            if covered.any():
                c_px=px[covered];c_py=py[covered]
                c_w0=w0[covered];c_w1=w1[covered];c_w2=w2[covered]
                c_g=g_idx[covered];c_ord=tri_rep[covered]
                zz=c_w0*z[c_g,0]+c_w1*z[c_g,1]+c_w2*z[c_g,2]
                upd=zz>depth[c_py,c_px]
                if upd.any():
                    u_px=c_px[upd];u_py=c_py[upd];u_zz=zz[upd]
                    u_w0=c_w0[upd];u_w1=c_w1[upd];u_w2=c_w2[upd]
                    u_g=c_g[upd];u_ord=c_ord[upd]
                    flat=u_py*width+u_px
                    # Resolve per-pixel max depth; on exact depth ties, earliest
                    # triangle in `active` order wins (matching strict `zz > area`).
                    order=np.lexsort((-u_ord,u_zz,flat))
                    flat_s=flat[order]
                    keep=np.empty(len(flat_s),dtype=bool)
                    keep[-1]=True
                    if len(flat_s)>1:
                        keep[:-1]=flat_s[:-1]!=flat_s[1:]
                    win=order[keep]
                    w_px=u_px[win];w_py=u_py[win];w_g=u_g[win]
                    depth[w_py,w_px]=u_zz[win]
                    vrgb=vertex_rgb[w_g]
                    rgb[w_py,w_px]=np.clip(
                        u_w0[win,None]*vrgb[:,0,:]+u_w1[win,None]*vrgb[:,1,:]+u_w2[win,None]*vrgb[:,2,:],
                        0,255
                    ).astype(np.uint8)
            start=end

    # Rasterize remaining larger triangles using precomputed pixel center tables.
    if len(large_active):
        x_centers=np.arange(width,dtype=np.float64)+.5
        y_centers=np.arange(height,dtype=np.float64)+.5
        for j in large_active:
            xs=x_centers[x0[j]:x1[j]+1][None,:]
            ys=y_centers[y0[j]:y1[j]+1][:,None]
            dj=den[j]
            w0=(dy_bc[j]*(xs-c[j,0])+dx_cb[j]*(ys-c[j,1]))/dj
            w1=(dy_ca[j]*(xs-c[j,0])+dx_ac[j]*(ys-c[j,1]))/dj
            w2=1.0-w0-w1
            covered=(w0>=-1e-8)&(w1>=-1e-8)&(w2>=-1e-8)
            if clip:
                idx,level=clip
                vv=pts[j,:,idx]
                covered&=(w0*vv[0]+w1*vv[1]+w2*vv[2]>=level)
            zz=w0*z[j,0]+w1*z[j,1]+w2*z[j,2]
            area=depth[y0[j]:y1[j]+1,x0[j]:x1[j]+1]
            update=covered&(zz>area)
            if not update.any():continue
            area[update]=zz[update]
            uw0=w0[update][:,None];uw1=w1[update][:,None];uw2=w2[update][:,None]
            vrgb=vertex_rgb[j]
            rgb[y0[j]:y1[j]+1,x0[j]:x1[j]+1][update]=np.clip(
                uw0*vrgb[0]+uw1*vrgb[1]+uw2*vrgb[2],0,255
            ).astype(np.uint8)


def _raster_edges(rgb,depth,edges,cam,clip):
    if not len(edges):return
    height,width=depth.shape
    projected,ez=_project(edges,cam,width,height)
    epsilon=max(cam.half_depth*1e-7,cam.half_height/max(height,1)*.40,1e-8)
    q0=projected[:,0];q1=projected[:,1]
    visible=(
        (np.maximum(q0[:,0],q1[:,0])>=0.0)&
        (np.maximum(q0[:,1],q1[:,1])>=0.0)&
        (np.minimum(q0[:,0],q1[:,0])<=width)&
        (np.minimum(q0[:,1],q1[:,1])<=height)
    )
    vis_idx=np.flatnonzero(visible)
    if not len(vis_idx):return
    q0=q0[vis_idx];q1=q1[vis_idx];ez_v=ez[vis_idx]
    edges_v=edges[vis_idx] if clip else None
    max_span=np.max(np.abs(q1-q0),axis=1)
    counts=np.clip(np.ceil(max_span*1.5).astype(np.int64)+1,2,(width+height)*2)
    cum_counts=np.cumsum(counts)
    start=0;n_vis=len(vis_idx)
    while start<n_vis:
        limit=(cum_counts[start-1] if start>0 else 0)+_EDGE_SAMPLE_CHUNK
        end=int(np.searchsorted(cum_counts,limit,side="right"))
        if end<=start:end=start+1
        b_counts=counts[start:end]
        total=int(b_counts.sum())
        e_rep=np.repeat(np.arange(start,end,dtype=np.int64),b_counts)
        offsets=np.cumsum(b_counts)-b_counts
        local_k=np.arange(total,dtype=np.float64)-np.repeat(offsets,b_counts)
        denom=np.repeat(b_counts-1,b_counts).astype(np.float64)
        t=local_k/denom
        qq_x=q0[e_rep,0]+t*(q1[e_rep,0]-q0[e_rep,0])
        qq_y=q0[e_rep,1]+t*(q1[e_rep,1]-q0[e_rep,1])
        xx=np.floor(qq_x).astype(np.intp)
        yy=np.floor(qq_y).astype(np.intp)
        ze=ez_v[e_rep,0]+t*(ez_v[e_rep,1]-ez_v[e_rep,0])
        good=(xx>=0)&(xx<width)&(yy>=0)&(yy<height)
        if clip:
            idx,level=clip
            good&=(edges_v[e_rep,0,idx]+t*(edges_v[e_rep,1,idx]-edges_v[e_rep,0,idx])>=level)
        if good.any():
            xx=xx[good];yy=yy[good];ze=ze[good]
            v=ze>=depth[yy,xx]-epsilon
            if v.any():
                rgb[yy[v],xx[v]]=_EDGE_COLOR
        start=end


def _stream_parts(scene):
    """Re-read only one source mesh at a time for fixed-resolution exports.
    Live software view can reuse each already prepared part without packing.
    """
    source=getattr(scene,"_stream_model",None)
    if source is None:
        for key,part in scene.resources.items():
            if key not in scene.hidden:yield key,part
    else:
        for original in source.parts:
            key=str(original.id)
            if key not in scene.hidden:
                yield key,prepare_model(SimpleNamespace(parts=(original,)))[key]


def _paint_buffer(scene, name, width, height, force_stream=False):
    """Exact true Z-buffer. Large scenes keep only one mesh and a bounded
    raster batch resident instead of materializing all expanded triangles.
    """
    rgb=np.full((height,width,3),255,np.uint8)
    depth=np.full((height,width),-np.inf,np.float64)
    cam=scene.cameras[name];clip=scene.clip_info()
    stream=force_stream or getattr(scene,"_stream_model",None) is not None or sum(len(p.triangles) for k,p in scene.resources.items() if k not in scene.hidden)>_STREAM_TRIANGLE_THRESHOLD
    if not stream:
        pts,normals,colors,_,_=scene.pack()
        _raster_triangles(rgb,depth,pts,normals,colors,cam,clip)
        if scene.edge_mode:_raster_edges(rgb,depth,scene.feature_edges(cam.axes[2]),cam,clip)
    else:
        for key,p in _stream_parts(scene):
            offset=scene.offset(p);col=SELECT_COLOR if key==scene.selected else p.color
            for j in range(0,len(p.triangles),_RASTER_BATCH):
                sl=slice(j,j+_RASTER_BATCH);pts=p.vertices[p.triangles[sl]]+offset
                _raster_triangles(rgb,depth,pts,p.corner_normals[sl],np.broadcast_to(col,(len(pts),3)),cam,clip)
        if scene.edge_mode:
            direction=cam.axes[2]
            for key,p in _stream_parts(scene):
                offset=scene.offset(p)
                for j in range(0,len(p.edge_indices),_RASTER_BATCH):
                    sl=slice(j,j+_RASTER_BATCH);adj=p.edge_faces[sl];pair=p.face_normals[adj]
                    dot=(pair[:,0]*pair[:,1]).sum(axis=1)
                    visible=(dot<math.cos(math.radians(25))) | (adj[:,0]==adj[:,1])
                    a=pair[:,0]@direction;b=pair[:,1]@direction
                    visible |= ((a>1e-7)&(b<=1e-7))|((b>1e-7)&(a<=1e-7))
                    if visible.any():_raster_edges(rgb,depth,p.vertices[p.edge_indices[sl][visible]]+offset,cam,clip)
    return rgb,int(np.count_nonzero(np.isfinite(depth)))


def _image(array):
    array=np.ascontiguousarray(array,dtype=np.uint8)
    h,w=array.shape[:2]
    return QImage(array.data,w,h,array.strides[0],QImage.Format.Format_RGB888).copy()


def _labels(painter,scene,w,h):
    painter.setPen(QColor("#43515D"))
    painter.setFont(QFont("Arial",9))
    for name,x,y,vw,vh in scene.layout(w,h):
        label=VIEW_AXES[name][2]
        if name in getattr(scene,"detail_views",set()):label+=" · DETAIL (FIT)"
        if scene.mode!="four":
            base=_unit(VIEW_AXES[name][0])
            if abs(float(base@_unit(scene.cameras[name].direction))-1.)>1e-4:label="ORTHOGRAPHIC"
        painter.drawText(QRectF(x+10,y+vh-22,vw-20,19),
                         Qt.AlignmentFlag.AlignLeft|Qt.AlignmentFlag.AlignVCenter,label)
    if scene.mode=="four":
        painter.setPen(QPen(QColor("#E2E8F0"),1))
        painter.drawLine(w//2,0,w//2,h)
        painter.drawLine(0,h//2,w,h//2)


def _software_image(scene,w,h,verify=False,supersample=1):
    whole=np.full((h,w,3),255,np.uint8)
    for name,x,y,vw,vh in scene.layout(w,h):
        if min(vw,vh)<1:continue
        pixels,count=_paint_buffer(scene,name,vw*supersample,vh*supersample)
        if verify and count<max(1,16*supersample*supersample) and scene.mode=="four":
            # End views of long thin angle/plate stock can be smaller than a
            # pixel at the common sheet scale. Fit just that pane to the same
            # real geometry and explicitly identify the different detail scale.
            scene._fit(name,scene.cameras[name],vw,vh)
            scene.detail_views=getattr(scene,"detail_views",set())|{name}
            pixels,count=_paint_buffer(scene,name,vw*supersample,vh*supersample)
        if supersample>1:
            pixels=np.rint(pixels.reshape(vh,supersample,vw,supersample,3).mean(axis=(1,3))).astype(np.uint8)
        if verify and count<1:raise RuntimeError(f"{name}: no geometry pixels")
        whole[y:y+vh,x:x+vw]=pixels
    im=_image(whole)
    painter=QPainter(im)
    _labels(painter,scene,w,h)
    painter.end()
    return im


# Core GLSL using Qt's own OpenGL wrappers, not PyOpenGL.
_VERTEX = """
#version 150
in vec3 position;
in vec3 normal;
in vec3 baseColor;
uniform vec3 target;
uniform vec3 rightV;
uniform vec3 upV;
uniform vec3 directionV;
uniform vec3 light1;
uniform vec3 light2;
uniform float halfWidth;
uniform float halfHeight;
uniform float halfDepth;
out vec3 colorV;
out vec3 posV;
void main(){
  vec3 p=position-target;
  gl_Position=vec4(dot(p,rightV)/halfWidth,dot(p,upV)/halfHeight,-dot(p,directionV)/halfDepth,1.0);
  float intensity=0.45+0.45*max(dot(normal,light1),0.0)+0.10*max(dot(normal,light2),0.0);
  colorV=baseColor*intensity;
  posV=position;
}
"""
_FRAGMENT = """
#version 150
in vec3 colorV;
in vec3 posV;
uniform int clipAxis;
uniform float clipLevel;
uniform int wire;
out vec4 outputColor;
void main(){
  if(clipAxis>=0 && posV[clipAxis]<clipLevel) discard;
  outputColor=vec4(wire!=0?vec3(0.19,0.23,0.27):colorV,1.0);
}
"""

GL_FLOAT=0x1406; GL_TRIANGLES=0x0004; GL_LINES=0x0001
GL_DEPTH_TEST=0x0B71; GL_SCISSOR_TEST=0x0C11; GL_COLOR_BUFFER_BIT=0x4000; GL_DEPTH_BUFFER_BIT=0x0100


def _gl_format():
    fmt=QSurfaceFormat()
    fmt.setVersion(3,2)
    fmt.setProfile(QSurfaceFormat.OpenGLContextProfile.CoreProfile)
    fmt.setDepthBufferSize(24)
    fmt.setSamples(4)
    return fmt


class _OpenGLPainter:
    def __init__(self):
        self.fn=QOpenGLContext.currentContext().functions()
        self.fn.initializeOpenGLFunctions()
        self.program=QOpenGLShaderProgram()
        for mode,src in ((QOpenGLShader.ShaderTypeBit.Vertex,_VERTEX),(QOpenGLShader.ShaderTypeBit.Fragment,_FRAGMENT)):
            if not self.program.addShaderFromSourceCode(mode,src):
                raise RuntimeError(self.program.log())
        if not self.program.link():raise RuntimeError(self.program.log())
        self.uniforms={name:self.program.uniformLocation(name) for name in
                       ("target","rightV","upV","directionV","light1","light2","halfWidth","halfHeight","halfDepth","clipAxis","clipLevel","wire")}
        if any(location<0 for location in self.uniforms.values()):
            raise RuntimeError("OpenGL shader uniform missing")
        self.vao=QOpenGLVertexArrayObject()
        self.buffer=QOpenGLBuffer()
        if not self.vao.create() or not self.buffer.create():raise RuntimeError("Cannot allocate GPU mesh buffer")
        self.buffer.setUsagePattern(QOpenGLBuffer.UsagePattern.StaticDraw)
        self.revision=-1
        self.count=0
        self.edge_count=0
        self._cached_edges=False

    def _upload(self,scene):
        if self.revision==scene.revision and self._cached_edges==scene.edge_mode:return
        pts,normals,colors,_,_=scene.pack()
        packed=np.empty((len(pts)*3,9),np.float32)
        packed[:,:3]=(pts-scene.origin).reshape(-1,3)
        packed[:,3:6]=normals.reshape(-1,3)
        packed[:,6:9]=np.repeat(colors,3,axis=0)
        self.count=len(packed)
        self.edge_count=0
        if scene.edge_mode and len(pts):
            # Static geometric crease/boundary edges, never triangle diagonals.
            ep=scene.feature_edges().reshape(-1,3)
            edges=np.zeros((len(ep),9),dtype=np.float32)
            edges[:,:3]=ep-scene.origin
            self.edge_count=len(edges)
            packed=np.concatenate((packed,edges))
        self.vao.bind();self.buffer.bind();self.program.bind()
        raw=packed.tobytes()
        self.buffer.allocate(raw,len(raw))
        for attr,offset in (("position",0),("normal",12),("baseColor",24)):
            loc=self.program.attributeLocation(attr)
            if loc<0:raise RuntimeError("OpenGL mesh attribute missing: "+attr)
            self.program.enableAttributeArray(loc)
            self.program.setAttributeBuffer(loc,GL_FLOAT,offset,3,36)
        self.program.release();self.buffer.release();self.vao.release()
        self.revision=scene.revision;self._cached_edges=scene.edge_mode

    def paint(self,scene,w,h):
        self._upload(scene)
        f=self.fn
        f.glDisable(GL_SCISSOR_TEST)
        f.glClearColor(1.,1.,1.,1.)
        f.glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT)
        f.glEnable(GL_DEPTH_TEST)
        self.program.bind();self.vao.bind()
        clip=scene.clip_info()
        self.program.setUniformValue(self.uniforms["clipAxis"],clip[0] if clip else -1)
        self.program.setUniformValue(self.uniforms["clipLevel"],float(clip[1]-scene.origin[clip[0]]) if clip else 0.)
        for name,x,y,vw,vh in scene.layout(w,h):
            cam=scene.cameras[name]
            right,up,d=cam.axes
            l1,l2=_light(cam)
            f.glViewport(x,h-y-vh,vw,vh)
            for field,v in (("target",cam.target-scene.origin),("rightV",right),("upV",up),("directionV",d),("light1",l1),("light2",l2)):
                self.program.setUniformValue(self.uniforms[field],QVector3D(*map(float,v)))
            self.program.setUniformValue(self.uniforms["halfWidth"],float(cam.half_height*vw/max(vh,1)))
            self.program.setUniformValue(self.uniforms["halfHeight"],float(cam.half_height))
            self.program.setUniformValue(self.uniforms["halfDepth"],float(cam.half_depth))
            self.program.setUniformValue(self.uniforms["wire"],0)
            if self.count:f.glDrawArrays(GL_TRIANGLES,0,self.count)
            if self.edge_count:
                self.program.setUniformValue(self.uniforms["wire"],1)
                # LEQUAL lets mesh edges lie on their actual faces.
                f.glDepthFunc(0x0203)
                f.glDrawArrays(GL_LINES,self.count,self.edge_count)
                f.glDepthFunc(0x0201)
        self.vao.release();self.program.release()
        f.glDisable(GL_DEPTH_TEST)
        f.glViewport(0,0,w,h)

    def close(self):
        self.buffer.destroy()
        self.vao.destroy()


class _Interaction:
    def _init_interaction(self,owner):
        self.owner=owner;self._press=None;self._last=None;self._mouse_button=None
        self.setMouseTracking(True);self.setFocusPolicy(Qt.FocusPolicy.StrongFocus)
    def mousePressEvent(self,event):
        self._press=event.position();self._last=self._press;self._mouse_button=event.button()
        event.accept()
    def mouseMoveEvent(self,event):
        if self._last is None:return
        p=event.position();delta=p-self._last;self._last=p
        hit=self.owner.scene.view_at(self._press.x(),self._press.y(),self.width(),self.height())
        if not hit:return
        name,_,_,_,vh=hit
        if self._mouse_button==Qt.MouseButton.LeftButton and not (event.modifiers()&Qt.KeyboardModifier.ShiftModifier):
            self.owner.scene.orbit(name,delta.x(),delta.y())
        else:self.owner.scene.pan(name,delta.x(),delta.y(),vh)
        self.owner.render()
        event.accept()
    def mouseReleaseEvent(self,event):
        p=event.position()
        if self._press is not None and (p-self._press).manhattanLength()<4 and self._mouse_button==Qt.MouseButton.LeftButton:
            key=self.owner.scene.pick(p.x(),p.y(),self.width(),self.height())
            self.owner.select(key)
            self.owner.part_selected.emit(key or "")
        self._press=None;self._last=None;self._mouse_button=None
        self.owner.render();event.accept()
    def wheelEvent(self,event):
        p=event.position()
        hit=self.owner.scene.view_at(p.x(),p.y(),self.width(),self.height())
        if hit:self.owner.scene.zoom(hit[0],event.angleDelta().y());self.owner.render()
        event.accept()


class _SoftwareCanvas(_Interaction,QWidget):
    def __init__(self,owner):
        QWidget.__init__(self,owner);self._init_interaction(owner)
        self._frame=None
        self._timer=QTimer(self);self._timer.setSingleShot(True);self._timer.timeout.connect(self._render_now)
    def request_render(self):
        # Coalesce interactive requests without dropping mesh geometry.
        if not self._timer.isActive():self._timer.start(0)
    def _render_now(self):
        w=max(1,self.width());h=max(1,self.height())
        self.owner.scene.set_dimensions(w,h,fit=False)
        try:self._frame=_software_image(self.owner.scene,w,h)
        except Exception as exc:
            self._frame=None;self.owner.render_error.emit(str(exc))
        self.update()
    def resizeEvent(self,event):
        self.owner.scene.set_dimensions(self.width(),self.height(),fit=True)
        self.request_render()
    def paintEvent(self,event):
        p=QPainter(self);p.fillRect(self.rect(),Qt.GlobalColor.white)
        if self._frame is not None:p.drawImage(self.rect(),self._frame)
        else:
            p.setPen(QColor("#43515D"))
            p.drawText(self.rect(),Qt.AlignmentFlag.AlignCenter,"等待模型")
        p.end()


class _HardwareCanvas(_Interaction,QOpenGLWidget):
    failed=Signal(str)
    def __init__(self,owner):
        QOpenGLWidget.__init__(self,owner);self.setFormat(_gl_format());self._init_interaction(owner)
        self.renderer=None
    def initializeGL(self):
        try:
            self.renderer=_OpenGLPainter()
        except Exception as exc:
            self.failed.emit(str(exc))
    def paintGL(self):
        if self.renderer is None:return
        try:
            ratio=self.devicePixelRatioF()
            w=max(1,int(self.width()*ratio));h=max(1,int(self.height()*ratio))
            # The aspect is the same in physical and logical pixel spaces.
            self.owner.scene.set_dimensions(w,h)
            self.renderer.paint(self.owner.scene,w,h)
            p=QPainter(self);_labels(p,self.owner.scene,self.width(),self.height());p.end()
        except Exception as exc:
            self.failed.emit(str(exc))
    def request_render(self):self.update()
    def resizeGL(self,w,h):
        self.owner.scene.set_dimensions(w,h,fit=True)
    def dispose(self):
        if self.renderer is not None and self.context() is not None:
            self.makeCurrent()
            try:self.renderer.close()
            finally:self.doneCurrent()
            self.renderer=None


class ModelViewport(QWidget):
    part_selected=Signal(str)
    render_error=Signal(str)
    def __init__(self,parent=None):
        super().__init__(parent)
        self.scene=MeshScene()
        self._layout=QVBoxLayout(self);self._layout.setContentsMargins(0,0,0,0)
        self._canvas=None;self._switching=False
        self._software=QApplication.platformName() in ("offscreen","minimal")
        self._install_canvas()
    def _install_canvas(self):
        if self._software:
            self._canvas=_SoftwareCanvas(self)
        else:
            self._canvas=_HardwareCanvas(self)
            self._canvas.failed.connect(self._fallback)
        self._layout.addWidget(self._canvas)
    @property
    def renderer_name(self):
        return "NumPy Z-buffer" if self._software else "Qt OpenGL"
    def showEvent(self,event):
        super().showEvent(event)
        if not self._software:QTimer.singleShot(150,self._check_context)
        self.render()
    def _check_context(self):
        if not self._software and (not self._canvas.isValid() or self._canvas.renderer is None):
            self._fallback("OpenGL context unavailable")
    def _fallback(self,message):
        if self._software or self._switching:return
        self._switching=True
        QTimer.singleShot(0,self._switch_software)
    def _switch_software(self):
        old=self._canvas
        self._layout.removeWidget(old)
        try:old.dispose()
        except Exception:pass
        old.hide();old.deleteLater()
        self._software=True;self._switching=False
        self._install_canvas()
        self.render()
    def render(self):
        if self._canvas is not None:self._canvas.request_render()
    def set_model(self,model,preserve_view=False):
        resources=prepare_model(model)
        self.scene.replace(resources,preserve_view=preserve_view)
        self.render()
    def clear(self):self.scene.clear();self.render()
    def set_view(self,name):self.scene.set_mode(name);self.render()
    def fit(self):self.scene.fit_current();self.render()
    def select(self,key):self.scene.select(key);self.render()
    def set_hidden(self,key,hidden):self.scene.set_hidden(key,hidden);self.render()
    def show_all(self):self.scene.show_all();self.render()
    def isolate(self,key):self.scene.isolate(key);self.render()
    def set_edges(self,enabled):self.scene.set_edge_mode(enabled);self.render()
    def set_explode(self,percent):self.scene.set_explode(float(percent)/100);self.render()
    def set_clip(self,axis,percent):self.scene.set_clip(axis,float(percent)/100);self.render()
    def closeEvent(self,event):
        if not self._software:self._canvas.dispose()
        super().closeEvent(event)


def _render_offscreen_gl(scene,w,h):
    """Desktop GPU PNG path. An FBO with depth uses exactly the same mesh
    shader and camera as the live viewport. Fall back to NumPy on any graphics
    failure, not to a lower-detail or approximate scene."""
    context=QOpenGLContext()
    fmt=_gl_format();fmt.setSamples(0)
    context.setFormat(fmt)
    if not context.create():
        raise RuntimeError("OpenGL export context unavailable")
    surface=QOffscreenSurface()
    surface.setFormat(context.format())
    surface.create()
    if not surface.isValid() or not context.makeCurrent(surface):
        raise RuntimeError("OpenGL export surface unavailable")
    renderer=None; fbo=None
    try:
        renderer=_OpenGLPainter()
        option=QOpenGLFramebufferObjectFormat()
        option.setAttachment(QOpenGLFramebufferObject.Attachment.CombinedDepthStencil)
        option.setSamples(4)
        fbo=QOpenGLFramebufferObject(w,h,option)
        if not fbo.isValid() or not fbo.bind():
            # Some drivers cannot create multisampled FBOs; try ordinary
            # depth-buffered pixels, retaining full-resolution geometry.
            option.setSamples(0)
            fbo=QOpenGLFramebufferObject(w,h,option)
            if not fbo.isValid() or not fbo.bind():raise RuntimeError("OpenGL framebuffer unavailable")
        renderer.paint(scene,w,h)
        im=fbo.toImage()
        if im.isNull() or im.width()!=w or im.height()!=h:
            raise RuntimeError("Invalid OpenGL framebuffer image")
        # Validate raw geometry pixels before adding labels or dividers.
        check=im.convertToFormat(QImage.Format.Format_RGB888)
        rgb=np.frombuffer(check.bits(),np.uint8).reshape(h,check.bytesPerLine())[:,:w*3].reshape(h,w,3)
        for name,x,y,vw,vh in scene.layout(w,h):
            if not np.any(rgb[y:y+vh,x:x+vw]<248):
                raise RuntimeError("OpenGL produced blank view: "+name)
        overlay=QPainter(im);_labels(overlay,scene,w,h);overlay.end()
        return im
    finally:
        if fbo is not None:
            fbo.release()
            del fbo
        if renderer is not None:
            renderer.close()
            del renderer
        context.doneCurrent()
        surface.destroy()


_HEADLESS_QAPP = None


def _ensure_gui_app():
    import os
    global _HEADLESS_QAPP
    if QGuiApplication.instance() is None:
        os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
        # Windows 下 Qt offscreen 插件默认找不到系统字体，导致角标变成方块；显式指向系统字体目录
        if os.name == "nt" and Path(r"C:\Windows\Fonts").is_dir():
            os.environ.setdefault("QT_QPA_FONTDIR", r"C:\Windows\Fonts")
        _HEADLESS_QAPP = QGuiApplication([])


def render_png(model,path,mode="four",size=(1600,1200)):
    """Fixed-resolution orthographic actual mesh PNG; deterministic NumPy
    depth buffer with 2x supersampling preserves feature/silhouette edges.
    """
    _ensure_gui_app()
    path=Path(path);path.parent.mkdir(parents=True,exist_ok=True)
    scene=MeshScene();scene.set_dimensions(*size);scene.set_mode(mode)
    triangle_count=sum(int(p.solid.num_tri()) for p in model.parts)
    if triangle_count>_STREAM_TRIANGLE_THRESHOLD:
        # Exact Manifold bounds are sufficient for camera fitting. Do not
        # retain every part's vertices, corner normals and triangle copies.
        resources={}
        for part in model.parts:
            key=str(part.id)
            if key in resources:raise ValueError("Duplicate part identifier: "+key)
            box=np.asarray(part.solid.bounding_box(),dtype=np.float64)
            if box.shape!=(6,) or not np.isfinite(box).all() or not part.solid.num_tri():raise ValueError("Invalid mesh bounds: "+key)
            resources[key]=SimpleNamespace(low=box[:3],high=box[3:])
        if not resources:raise ValueError("The model contains no renderable parts")
        scene.replace(resources);scene._stream_model=model
    else:scene.replace(prepare_model(model))
    # Final verification PNG uses the same geometry and deterministic 2x SSAA
    # feature/silhouette edge rendering on all computers, even without a GPU.
    im=_software_image(scene,*size,verify=True,supersample=2)
    im=im.convertToFormat(QImage.Format.Format_RGB888)
    if not im.save(str(path),"PNG") or not path.is_file() or not path.stat().st_size:
        raise RuntimeError("PNG export failed")
    return path


HEADLESS_RENDER_BACKEND = (
    "workbench.viewport.render_png (DSL -> Manifold 真实重建, NumPy 软件 Z-buffer, 2x SSAA)"
)


def _ensure_workbench_importable():
    import sys
    workbench_root = str(Path(__file__).resolve().parent.parent)
    if workbench_root not in sys.path:
        sys.path.insert(0, workbench_root)


def _parse_size_spec(spec: str) -> tuple[int, int]:
    raw = str(spec).strip().lower().replace("*", "x")
    parts = raw.split("x")
    if len(parts) != 2:
        raise ValueError(f"Invalid --size value {spec!r}; expected WxH such as 1600x1200")
    w, h = int(parts[0]), int(parts[1])
    if w < 64 or h < 64 or w > 8192 or h > 8192:
        raise ValueError(f"--size dimensions out of range [64, 8192]: {w}x{h}")
    return w, h


def _load_param_overrides(spec: str | None) -> dict | None:
    if spec is None or not str(spec).strip():
        return None
    import json
    candidate = Path(spec)
    if candidate.is_file():
        data = json.loads(candidate.read_text(encoding="utf-8-sig"))
    else:
        data = json.loads(spec)
    if not isinstance(data, dict):
        raise ValueError("--params must be a JSON object or path to a JSON object file")
    return data


def _default_png_path(dsl_path: Path) -> Path:
    name = dsl_path.name
    if name.lower().endswith(".dsl.json"):
        return dsl_path.with_name(name[:-9] + ".png")
    return dsl_path.with_suffix(".png")


def _camera_audit_metadata(mode: str) -> dict:
    if mode == "four":
        view_names = ("front", "iso", "top", "side")
    elif mode in VIEW_AXES:
        view_names = (mode,)
    else:
        raise ValueError(f"Unsupported view mode: {mode!r}; expected 'four' or one of {sorted(VIEW_AXES)}")
    views = {}
    for name in view_names:
        direction, up, label = VIEW_AXES[name]
        views[name] = {
            "direction": [float(v) for v in direction],
            "up": [float(v) for v in up],
            "label": label,
            "projection": "orthographic",
        }
    return {
        "mode": mode,
        "projection": "orthographic",
        "background": "#FFFFFF",
        "views": views,
    }


def render_dsl_headless(
    dsl_path: str | Path,
    out_png: str | Path | None = None,
    receipt_path: str | Path | None = None,
    mode: str = "four",
    size: tuple[int, int] = (1600, 1200),
    overrides: dict | None = None,
    connectivity_threshold_mm: float = 1.0,
) -> dict:
    """Headlessly build a DSL model with Manifold, render pure-white PNG via
    `render_png`, compute real `solid.min_gap` connectivity, and write an audit
    receipt JSON. Safe for headless/offscreen environments without a display.
    """
    import hashlib
    import json
    import os
    from datetime import datetime, timezone

    _ensure_workbench_importable()
    from workbench import assembly_parameters as ap
    from workbench import connectivity as conn_mod
    from workbench import dsl as dsl_mod

    dsl_file = Path(dsl_path).resolve()
    if not dsl_file.is_file():
        raise FileNotFoundError(f"DSL file not found: {dsl_file}")

    w, h = int(size[0]), int(size[1])
    if w < 64 or h < 64:
        raise ValueError(f"Invalid render size: {w}x{h}")
    camera_meta = _camera_audit_metadata(mode)

    if QGuiApplication.instance() is None:
        os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
        _app = QGuiApplication([])  # noqa: F841 - keep reference alive for Qt paint calls

    source_sha256 = hashlib.sha256(dsl_file.read_bytes()).hexdigest()
    model = dsl_mod.build_file(dsl_file, overrides=overrides)

    declared_contacts = None
    sidecar = ap.sidecar_path(dsl_file)
    if sidecar.is_file():
        try:
            recipe = json.loads(sidecar.read_text(encoding="utf-8-sig"))
            if isinstance(recipe, dict) and isinstance(recipe.get("contacts"), list):
                declared_contacts = recipe["contacts"]
        except Exception:
            declared_contacts = None

    png_file = Path(out_png).resolve() if out_png else _default_png_path(dsl_file)
    render_png(model, png_file, mode=mode, size=(w, h))

    conn_report = conn_mod.compute_model_connectivity(
        model,
        gap_threshold=float(connectivity_threshold_mm),
        declared_contacts=declared_contacts,
        check_interference=False,
    )

    part_count = len(model.parts)
    triangle_count = sum(int(p.solid.num_tri()) for p in model.parts)
    if part_count <= 1:
        max_real_gap_mm = None
        max_real_gap_note = "single-part model; no inter-part gap pairs"
    else:
        max_real_gap_mm = conn_report["max_real_gap_mm"]
        if max_real_gap_mm is None:
            max_real_gap_note = "no inter-part pairs evaluated"
        else:
            max_real_gap_note = (
                "maximum real Manifold solid.min_gap (mm) across component/declared contact pairs"
            )

    receipt_file = (
        Path(receipt_path).resolve()
        if receipt_path
        else png_file.with_suffix(".render.json")
    )
    receipt = {
        "renderBackend": HEADLESS_RENDER_BACKEND,
        "headless": True,
        "renderedAt": datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
        "sourceDsl": str(dsl_file),
        "sourceSha256": source_sha256,
        "pngPath": str(png_file),
        "pngBytes": png_file.stat().st_size,
        "parts": part_count,
        "triangles": triangle_count,
        "resolution": [w, h],
        "size": {"width": w, "height": h},
        "background": "#FFFFFF",
        "viewMode": mode,
        "camera": camera_meta,
        "maxRealGapMm": max_real_gap_mm,
        "maxRealGapNote": max_real_gap_note,
        "connectivity": {
            "connected": bool(conn_report["pass"]),
            "thresholdMm": float(connectivity_threshold_mm),
            "componentCount": conn_report["components"],
            "contactPairsWithinThreshold": conn_report["contacts_within_threshold"],
            "isolatedCount": conn_report["isolated_count"],
            "isolatedParts": conn_report["isolated_parts"],
            "componentGaps": conn_report["component_gaps"],
            "declaredContactsChecked": conn_report["declared_contacts_checked"],
            "declaredContactFailures": conn_report["declared_contact_failures"],
        },
        "overridesApplied": bool(overrides),
    }

    receipt_file.parent.mkdir(parents=True, exist_ok=True)
    receipt_file.write_text(
        json.dumps(receipt, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    receipt["receiptPath"] = str(receipt_file)
    return receipt


def main(argv: list[str] | None = None) -> int:
    import argparse
    import json
    import sys

    parser = argparse.ArgumentParser(
        prog="workbench.viewport",
        description=(
            "Headless DSL -> Manifold real mesh renderer. Produces a pure-white "
            "(#FFFFFF) shaded PNG and an auditable JSON receipt."
        ),
    )
    parser.add_argument("dsl", help="Path to input .dsl.json file")
    parser.add_argument(
        "--out",
        default=None,
        help="Output PNG path (default: <dsl_stem>.png alongside input)",
    )
    parser.add_argument(
        "--receipt",
        default=None,
        help="Output receipt JSON path (default: <out_stem>.render.json)",
    )
    parser.add_argument(
        "--mode",
        default="four",
        choices=["four", "iso", "front", "side", "top"],
        help="Viewport layout / camera mode (default: four)",
    )
    parser.add_argument(
        "--size",
        default="1600x1200",
        help="Output PNG resolution as WxH (default: 1600x1200)",
    )
    parser.add_argument(
        "--params",
        default=None,
        help="Optional parameter override JSON string or path to a JSON file",
    )
    parser.add_argument(
        "--connectivity-threshold",
        type=float,
        default=1.0,
        help="Connectivity gap threshold in mm for solid.min_gap (default: 1.0)",
    )
    parser.add_argument(
        "--strict-connectivity",
        action="store_true",
        help="Exit non-zero if real Manifold connectivity check fails",
    )

    try:
        args = parser.parse_args(argv)
        size = _parse_size_spec(args.size)
        overrides = _load_param_overrides(args.params)
    except SystemExit as exc:
        return int(exc.code) if isinstance(exc.code, int) else 2
    except Exception as exc:
        print(f"[VIEWPORT-CLI-ERROR] {exc}", file=sys.stderr)
        return 2

    try:
        receipt = render_dsl_headless(
            dsl_path=args.dsl,
            out_png=args.out,
            receipt_path=args.receipt,
            mode=args.mode,
            size=size,
            overrides=overrides,
            connectivity_threshold_mm=args.connectivity_threshold,
        )
    except Exception as exc:
        print(f"[VIEWPORT-CLI-ERROR] {exc}", file=sys.stderr)
        return 1

    print(json.dumps(receipt, ensure_ascii=False, indent=2))
    if args.strict_connectivity and not receipt["connectivity"]["connected"]:
        print(
            f"[VIEWPORT-CLI-CONNECTIVITY-FAIL] maxRealGapMm={receipt['maxRealGapMm']}",
            file=sys.stderr,
        )
        return 2
    return 0


if __name__ == "__main__":
    import sys
    raise SystemExit(main())
