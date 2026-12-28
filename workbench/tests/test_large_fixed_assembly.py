import hashlib,json,unittest
from workbench import assembly_parameters as ap
from workbench import dsl
from pathlib import Path

class LargeFixedAssemblyTests(unittest.TestCase):
 def source(self,n,kind='LinearSteelMember'):
  return json.dumps(dict(dslVersion='1.0.0',structures=[dict(id='M'+str(i),tag='M'+str(i),structureType=kind,placement=dict(mode='world',origin=[10*i,0,0]),options=dict(endPointOffsetZ=10)) for i in range(1,n+1)]))
 def recipe(self,s,coefficient=1):
  return json.dumps(dict(version=1,sourceSha256=hashlib.sha256(s.encode()).hexdigest(),parameters=[dict(name='Rise',type='length',defaultValue='10',min=5,max=20)],bindings=[dict(nodeId='M1',target='endPointOffsetZ',terms=[dict(parameter='Rise',coefficient=coefficient)])]))
 def test_budget_and_slope(self):
  src=self.source(866);r=ap.resolve(src,self.recipe(src),{'Rise':'15'});self.assertEqual(len(r['structures']),866);self.assertEqual(r['structures'][0]['options']['endPointOffsetZ'],15)
  src=self.source(1000);self.assertEqual(len(ap.resolve(src,self.recipe(src))['structures']),1000)
  src=self.source(1001)
  with self.assertRaises(ValueError):ap.resolve(src,self.recipe(src))
  self.assertEqual(ap.REPEATED_MEMBER_LIMIT,500)
 def test_invalid_slope(self):
  src=self.source(1,'SteelPlate')
  with self.assertRaises(ValueError):ap.resolve(src,self.recipe(src))
  src=self.source(1)
  with self.assertRaises(ValueError):ap.resolve(src,self.recipe(src,2))
 def test_cancel_actual_builder(self):
  fixture=Path(__file__).parent/'fixtures'/'through_bolt_angle_plate.dsl.json'
  def cancellation(phase,done,total):raise InterruptedError('cancel')
  with self.assertRaises(InterruptedError):dsl.build_file(fixture,progress=cancellation)
