import math,unittest,tempfile,json
from pathlib import Path
from dataclasses import replace
from manifold3d import Error
from workbench.geometry import section,profile,member_with_end_cuts,member_profile_support
from workbench.tapered_channel import edges,properties
from workbench.machining import face_data
from workbench import dsl,engine
class TaperedIBeams(unittest.TestCase):
 def test_analytic_source_profile_and_true_cut(self):
  for n,expected,mass in [('ISMB200',3081.7937332529823,24.2),('ISMB250',4755.426784460782,37.3)]:
   s=section(n);a,p=properties(s);self.assertAlmostEqual(a,expected,7);self.assertEqual(round(a*.00785,1),mass)
   es=[e for e in edges(s) if e[3]];self.assertEqual(len(es),8);self.assertEqual(sum(e[4]<0 for e in es),4)
   for start,end,center,r,sweep in es:self.assertAlmostEqual(abs(math.degrees(sweep)),82,8)
   m=profile(s).extrude(1000);self.assertEqual(m.status(),Error.NoError);self.assertLess(abs(m.volume()/1000-a),.04)
   self.assertEqual(m.bounding_box(),(-s.H/2,-s.B/2,0,s.H/2,s.B/2,1000))
   lo,hi=member_profile_support(s,.6,-.4);self.assertAlmostEqual(hi,(.6*s.H+.4*s.B)/2,7)
   self.assertAlmostEqual(lo,-hi,7)
   cut=member_with_end_cuts(s,(0,0,0),(0,0,1000),20,10,-15,8,preferred=(1,0,0));self.assertEqual(cut.status(),Error.NoError)
   self.assertTrue(a*750<cut.volume()<m.volume())
   with self.assertRaises(ValueError):face_data(s,'FlangeTop')
 def test_actual_dsl_contact(self):
  nodes=[{'id':k,'structureType':'LinearSteelMember','placement':{'mode':'world','origin':[x,0,0],'rotationDeg':0},'geometry':{'span':1000},'sections':{'columnSection':'ISMB250'},'options':{'baseType':'None'}} for k,x in [('A',0),('B',1000)]]
  doc={'dslVersion':'1.0.0','structures':nodes}
  with tempfile.TemporaryDirectory() as td:
   p=Path(td)/'test.dsl.json';p.write_text(json.dumps(doc));m=dsl.build_file(p);r=engine.inspect_model(m,overlap_tol=.001)
   self.assertEqual((r['part_count'],r['valid_count'],r['interference_count']),(2,2,0))
   self.assertFalse(engine.inspect_expected_connections(m,[['A','B']])['unconnected_pairs'])
   a,b=(p.solid for p in m.parts);area=(a.translate((.02,0,0))^b).volume()/.02
   self.assertAlmostEqual(area,profile(section('ISMB250')).area(),2)
 def test_no_plain_fallback(self):
  s=section('ISMB250')
  for p in (replace(s,FlangeThicknessGaugeMm=s.B/2),replace(s,ToeRadiusMm=0),replace(s,Shape='HBeam')):
   with self.assertRaises(ValueError):profile(p)
