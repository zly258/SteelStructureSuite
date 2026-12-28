# SPDX-License-Identifier: GPL-3.0-only
"""Exact-profile welded grating panel with actual open cells and closed analytical volume."""
import math,numpy as np
from manifold3d import Manifold,OpType,CrossSection
from .geometry import Model,add,checked,rect,circle,circular_stock_segments,transformed,vec
def number(v):
 return isinstance(v,(int,float)) and not isinstance(v,bool) and math.isfinite(v)
def keys(v,k):
 if not isinstance(v,dict) or set(v)-set(k.split()):raise ValueError('Unknown welded grating fields')
def validate(node):
 keys(node,'id tag structureType placement material weldedGratingPanel')
 p=node.get('placement');keys(p,'mode origin rotationDeg')
 s=node.get('weldedGratingPanel');keys(s,'role lengthMm widthMm bearingDepthMm bearingThicknessMm bearingPitchMm crossbarShape crossbarDiameterMm crossbarDepthMm crossbarThicknessMm crossbarPitchMm bandThicknessMm')
 origin=p.get('origin');ang=p.get('rotationDeg',0)
 if (p.get('mode')!='world' or not isinstance(origin,list) or len(origin)!=3 or any(not number(v) or abs(v)>1e8 for v in origin)
    or not number(ang) or abs(ang)>360 or not isinstance(node.get('material'),str) or not node['material'].strip() or not isinstance(s.get('role'),str) or not s['role'].strip()):
  raise ValueError('WeldedGratingPanel requires explicit world corner, rotation, role and material')
 vals=[s.get(k) for k in ('lengthMm','widthMm','bearingDepthMm','bearingThicknessMm','bearingPitchMm','crossbarPitchMm','bandThicknessMm')]
 if any(not number(v) or not 0<v<=1e5 for v in vals):raise ValueError('Invalid grating dimensions')
 L,W,H,t,pb,pc,b=vals
 if L>20000 or W>20000 or H>200 or t<.5 or b<.5 or t>=H or pb<=t+.1 or L<=2*b or W<=2*b:raise ValueError('Invalid bearing-flat dimensions or clear spacing')
 shape=s.get('crossbarShape')
 if shape=='Round':
  if 'crossbarDepthMm' in s or 'crossbarThicknessMm' in s:raise ValueError('Round crossbar requires diameter only')
  cw=cd=s.get('crossbarDiameterMm')
  if not number(cw):raise ValueError('Invalid diameter')
  area=math.pi*cw*cw/4
 elif shape=='Flat':
  if 'crossbarDiameterMm' in s:raise ValueError('Flat crossbar requires depth and thickness only')
  cw,cd=s.get('crossbarThicknessMm'),s.get('crossbarDepthMm')
  if not number(cw) or not number(cd):raise ValueError('Invalid flat crossbar dimensions')
  area=cw*cd
 else:raise ValueError('Explicit Round or Flat crossbar shape required')
 if not .5<=cw<pc-.1 or not .5<=cd<=H:raise ValueError('Crossbar must fit bearing depth and clear spacing')
 nb=math.floor((L-2*b)/pb);nc=math.floor((W-2*b)/pc)
 if not 2<=nb<=512 or not 2<=nc<=512 or nb*nc>60000:raise ValueError('Grating member budget or minimum count invalid')
 xb=(L-(nb-1)*pb)/2+np.arange(nb)*pb;yc=(W-(nc-1)*pc)/2+np.arange(nc)*pc
 if xb[0]-t/2<=b or xb[-1]+t/2>=L-b or yc[0]-cw/2<=b or yc[-1]+cw/2>=W-b:raise ValueError('Grating member intersects band outside intended end join')
 V=(L*W-(L-2*b)*(W-2*b))*H+nb*t*(W-2*b)*H+nc*area*(L-2*b-nb*t)
 if not 0<V<L*W*H:raise ValueError('Invalid net grating volume')
 return {'Node':node,'L':L,'W':W,'H':H,'t':t,'b':b,'nb':nb,'nc':nc,'xb':xb,'yc':yc,'cw':cw,'cd':cd,'shape':shape,'volume':V}
def build(g):
 L,W,H,t,b,cw,cd=[g[k] for k in ('L','W','H','t','b','cw','cd')]
 e=min(.05,b/4)
 def box(a,z):return Manifold.cube(tuple(np.asarray(z)-a),False).translate(tuple(a))
 # Construct the frame and all bearing flats as one exact planar region, then extrude.
 # Combining the disjoint crossbars once avoids many-way coplanar union loss.
 def region(a,z):return rect(z[0]-a[0],z[1]-a[1]).translate(((a[0]+z[0])/2,(a[1]+z[1])/2))
 frame=region((0,0),(L,W))-region((b,b),(L-b,W-b))
 planar=[frame]+[region((x-t/2,b-e),(x+t/2,W-b+e)) for x in g['xb']]
 flat=checked(CrossSection.batch_boolean(planar,OpType.Add).extrude(H),'continuous bearing region')
 rods=[]
 for y in g['yc']:
  if g['shape']=='Round':
   cross=circle(cw/2,circular_stock_segments(cw/2)).extrude(L-2*b+2*e)
   rods.append(transformed(cross,(b-e,y,H-cd/2),(0,1,0),(0,0,1),(1,0,0)))
  else:rods.append(box((b-e,y-cw/2,H-cd),(L-b+e,y+cw/2,H)))
 solid=checked(flat+Manifold.batch_boolean(rods,OpType.Add),'Welded open-grid panel')
 exact=g['volume'];discrete=exact
 if g['shape']=='Round':
  n=circular_stock_segments(cw/2);r=cw/2;discrete-=g['nc']*(L-2*b-g['nb']*t)*(math.pi*r*r-n*r*r*math.sin(2*math.pi/n)/2)
 # Actual mesh volume must agree with independent exact polygon volume, not only a broad bound.
 if len(solid.decompose())!=1 or abs(solid.volume()-discrete)>max(.02,discrete*1e-8):
  raise ValueError(f'Grating actual connectivity or analytical mesh volume mismatch: shells={len(solid.decompose())} actual={solid.volume()} expected mesh={discrete}')
 # Verify that one explicit central cell is open from above to below, not a solid proxy.
 x=(g['xb'][0]+g['xb'][1])/2;y=(g['yc'][0]+g['yc'][1])/2
 dx=(g['xb'][1]-g['xb'][0]-t)/4;dy=(g['yc'][1]-g['yc'][0]-cw)/4
 aperture=box((x-dx,y-dy,-1),(x+dx,y+dy,H+1))
 if (solid^aperture).volume()>.001:raise ValueError('Actual grating cell is blocked')
 node=g['Node'];p=node['placement'];solid=solid.rotate((0,0,p.get('rotationDeg',0))).translate(tuple(p['origin']))
 parts=[];add(parts,node['weldedGratingPanel']['role'],'Actual grating',solid,kind='plate')
 return Model('WeldedGratingPanel',g,parts,['True welded/press-locked nominal panel geometry; no load/corrosion or production-process approval.'])
