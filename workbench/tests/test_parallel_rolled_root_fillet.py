import json, math, tempfile, unittest
from dataclasses import replace
from pathlib import Path
from manifold3d import Error
from workbench import dsl, engine, machining
from workbench.geometry import section,profile,member,member_with_end_cuts,member_profile_support
from workbench.tapered_channel import edges,properties
class ParallelRolledRootFillet(unittest.TestCase):
 def test_source_sections_true_root_arcs(self):
  for name,n in [('360UB50.7',4),('360UB44.7',4),('250UB31.4',4),('150PFC',2)]:
   s=section(name);r=s.RootRadiusMm;self.assertTrue(s.HasParallelRolledRootFillets)
   a,p=properties(s);expected=(s.H-2*s.Tf)*s.Tw+2*s.B*s.Tf+n*(1-math.pi/4)*r*r
   self.assertAlmostEqual(a,expected,8)
   self.assertAlmostEqual(p,2*s.H+4*s.B-2*s.Tw+n*(math.pi/2-2)*r,8)
   ee=[e for e in edges(s) if e[3]];self.assertEqual(len(ee),n)
   for start,end,c,rr,w in ee:self.assertAlmostEqual(w,-math.pi/2,9);self.assertEqual(rr,r)
   solid=profile(s).extrude(2000);self.assertEqual(solid.status(),Error.NoError)
   self.assertEqual(len(solid.decompose()),1)
   self.assertEqual(solid.bounding_box(),(-s.H/2,-s.B/2,0,s.H/2,s.B/2,2000))
   self.assertLess(abs(solid.volume()/2000-a),.08)
   lo,hi=member_profile_support(s,.5,-.2);self.assertAlmostEqual(hi,(.5*s.H+.2*s.B)/2,8)
   cut=member_with_end_cuts(s,(0,0,0),(0,0,2000),17,10,-16,8,preferred=(1,0,0))
   self.assertEqual(cut.status(),Error.NoError);self.assertEqual(len(cut.decompose()),1)
   self.assertTrue(.9*solid.volume()<cut.volume()<solid.volume())
 def test_source_column_actual_bores_and_dsl(self):
  s=section('360UB50.7');raw=';'.join(f'H,FlangeBottom,{z},{y},22' for z in (5589,5669,6010,6090) for y in (-50,50))
  fs=machining.plan(raw,s,6180);self.assertEqual(len(fs),8)
  stock=member(s,(0,0,0),(0,0,6180));actual=machining.apply(stock,fs,(0,0,0),(0,0,6180))
  self.assertEqual(actual.status(),Error.NoError);self.assertEqual(actual.genus(),8)
  self.assertAlmostEqual(stock.volume()-actual.volume(),8*math.pi*11*11*11.5,delta=25.)
  self.assertLess((actual-stock).volume(),.001)
  doc={'dslVersion':'1.0.0','structures':[{'id':'A','structureType':'SteelColumn','placement':{'mode':'world','origin':[0,0,0]},'geometry':{'height':6180},'sections':{'columnSection':'360UB50.7'},'options':{'baseType':'None','memberMachining':raw}}]}
  with tempfile.TemporaryDirectory() as t:
   p=Path(t)/'test.dsl.json';p.write_text(json.dumps(doc));m=dsl.build_file(p)
   self.assertEqual(engine.inspect_model(m)['valid_count'],1);self.assertEqual(m.parts[0].solid.genus(),8)
   key,params=dsl.load(p);params['Height']=6300.;q=Path(t)/'edited.dsl.json'
   dsl.save_copy(p,params,q);edited=dsl.build_file(q).parts[0].solid
   self.assertEqual(edited.genus(),8);self.assertGreater(edited.volume(),m.parts[0].solid.volume())
  for raw in ('H,FlangeBottom,1000,13,12','H,Web,1000,159,12','N,FlangeTop,1000,3,10,20'):
   with self.assertRaises(ValueError):machining.plan(raw,s,6180)
  self.assertEqual(len(machining.plan('S,Web,1000,70,14,30,10;H,FlangeTop,1300,-50,18',s,6180)),2)
  c=section('150PFC');self.assertEqual(len(machining.plan('H,FlangeTop,100,12,14;H,Web,250,30,14',c,1000)),2)
  with self.assertRaises(ValueError):machining.plan('H,FlangeTop,100,-24,12',c,1000)
 def test_malformed_never_falls_back(self):
  s=section('360UB50.7')
  for p in (replace(s,RootRadiusMm=90),replace(s,FlangeSlopeDeg=1),replace(s,B2=160),replace(s,RootRadiusMm=float('nan'))):
   with self.assertRaises(ValueError):profile(p)
  self.assertFalse(replace(s,RootRadiusMm=0).HasTaperedChannel)
