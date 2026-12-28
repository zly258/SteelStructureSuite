import json,math,tempfile,unittest
from dataclasses import replace
from pathlib import Path
from manifold3d import Error
from workbench import dsl,engine,machining
from workbench.geometry import section,profile,member,member_with_end_cuts,frame,transformed
from workbench.tapered_channel import edges,properties
class RoundedColdFormed(unittest.TestCase):
 def test_exact_lipped_sections(self):
  for n,area,published in [('LYS-Z15019',560.8514098976667,561),('LYS-Z20019',712.8514098976644,713),('LYS-Z20024',906.6137973708325,907),('LYS-C20019',712.8514098976675,713)]:
   s=section(n);self.assertTrue(s.HasRoundedColdFormedProfile)
   self.assertAlmostEqual(properties(s)[0],area,8)
   self.assertEqual(round(properties(s)[0]),published)
   ee=[e for e in edges(s) if e[3]];self.assertEqual(len(ee),8)
   self.assertEqual(sum(e[3]==5 and e[4]<0 for e in ee),4)
   self.assertEqual(sum(e[3]==5+s.Tw and e[4]>0 for e in ee),4)
   self.assertLess(abs(profile(s).area()-area),.02)
   m=profile(s).extrude(1000);self.assertEqual(m.status(),Error.NoError);self.assertEqual(len(m.decompose()),1)
   b=m.bounding_box();self.assertAlmostEqual(b[3]-b[0],s.H,7)
   self.assertAlmostEqual(b[4]-b[1],s.B+s.B2-s.Tw if s.B2 else s.B,6)
   with self.assertRaises(ValueError):member_with_end_cuts(s,(0,0,0),(0,0,1000),0,10,0,0)
 def test_actual_source_slots_and_mixed_bores(self):
  s=section('LYS-Z20019');raw=';'.join(f'S,Web,{z},{h},18,22,0' for z in (338,2298,4298,6258) for h in (-56.49,53.51))
  fs=machining.plan(raw,s,6295);stock=member(s,(0,0,0),(0,0,6295));m=machining.apply(stock,fs,(0,0,0),(0,0,6295))
  self.assertEqual(m.status(),Error.NoError);self.assertEqual(m.genus(),8)
  self.assertAlmostEqual(stock.volume()-m.volume(),8*(math.pi*9**2+4*18)*1.9,delta=5.)
  n=section('LYS-Z20024');r2='S,Web,338,-56.5,18,22,0;H,Web,732.63,-17.98,18;H,Web,767.37,17.97,18'
  m2=machining.apply(member(n,(0,0,0),(0,0,6295)),machining.plan(r2,n,6295),(0,0,0),(0,0,6295));self.assertEqual(m2.genus(),3)
  doc={'dslVersion':'1.0.0','structures':[{'id':'P','structureType':'LinearSteelMember','placement':{'mode':'world','origin':[0,0,0]},'geometry':{'span':6295},'sections':{'columnSection':'LYS-Z20019'},'options':{'baseType':'None','memberMachining':raw}}]}
  with tempfile.TemporaryDirectory() as t:
   p=Path(t)/'test.dsl.json';p.write_text(json.dumps(doc));model=dsl.build_file(p)
   self.assertEqual(engine.inspect_model(model)['valid_count'],1);self.assertEqual(model.parts[0].solid.genus(),8)
   key,params=dsl.load(p);params['Span']=6300.;q=Path(t)/'edited.dsl.json';dsl.save_copy(p,params,q)
   self.assertEqual(dsl.build_file(q).parts[0].solid.genus(),8)
   doc['structures'][0]['options']={'baseType':'None','planAlign':'Left'}
   q.write_text(json.dumps(doc))
   with self.assertRaises((ValueError,NotImplementedError)):dsl.build_file(q)
  for raw in ('H,Web,100,95,12','H,FlangeTop,100,25,12','H,Lip,100,0,12'):
   with self.assertRaises(ValueError):machining.plan(raw,s,6295)
 def test_actual_manufacturer_nesting_contact(self):
  # General Z catalogue lap geometry (not a claim any particular project laps).
  for name in ('LYS-Z15019','LYS-Z20019','LYS-Z20024'):
   s=section(name);a=profile(s).extrude(1200);b=profile(s).rotate(180).extrude(1200).translate((s.Tw,-s.Tw,600))
   self.assertLess((a^b).volume(),.001)
   # Measured contact on parallel webs rather than a coincident bounding box.
   contact=(a.translate((0,-.01,0))^b).volume()/.01
   self.assertGreater(contact,600*(s.H-2*(s.Tw+s.RootRadiusMm)-s.Tw)*.9)
  s=section('LYS-Z20019')
  for p in (replace(s,B2=0),replace(s,Tf=1),replace(s,RootRadiusMm=30)):
   with self.assertRaises(ValueError):profile(p)
