import hashlib,json,unittest
from workbench import assembly_parameters as ap
SRC=json.dumps({'dslVersion':'1.0.0','structures':[{'id':'P1','tag':'P1','structureType':'ProfileExtrusion','placement':{'mode':'world','origin':[0,0,0]},'profileExtrusion':{'lengthMm':10,'profile':[[0,0],[40,0],[40,20],[0,20]],'holes':[[20,10,4]]}},{'id':'B1','tag':'B1','structureType':'ProfileRevolution','placement':{'mode':'world','origin':[0,0,30]},'profileRevolution':{'radiusMm':150,'sweepDeg':90}}]})
def recipe(target,node='P1',p='T',c=1,constant=0):
 return json.dumps(dict(version=1,sourceSha256=hashlib.sha256(SRC.encode()).hexdigest(),parameters=[dict(name='T',type='length',defaultValue='10',min=8,max=20),dict(name='A',type='angle',defaultValue='90',min=60,max=120)],bindings=[dict(nodeId=node,target=target,constant=constant,terms=[dict(parameter=p,coefficient=c)])]))
class TestExplicitAssembly(unittest.TestCase):
 def test_rebuild(self):
  self.assertEqual(ap.resolve(SRC,recipe('profileExtrusion.lengthMm'),{'T':'12'})['structures'][0]['profileExtrusion']['lengthMm'],12)
  self.assertEqual(ap.resolve(SRC,recipe('profileRevolution.sweepDeg','B1','A'),{'A':'100'})['structures'][1]['profileRevolution']['sweepDeg'],100)
 def test_bad(self):
  for args in [('profileExtrusion.profile[00][0]','P1','T',0,0),('profileExtrusion.profile[0][2]','P1','T',0,0),('profileExtrusion.sourceId','P1','T',0,0),('profileExtrusion.lengthMm','P1','A',0,10),('profileRevolution.sweepDeg','B1','T',9,0),('profileExtrusion.lengthMm','P1','T',2,0)]:
   with self.subTest(args=args),self.assertRaises(ValueError):ap.resolve(SRC,recipe(*args))
 def test_machining_station_source_binding(self):
  import tempfile,pathlib
  from workbench.dsl import build_file
  source=json.dumps({'dslVersion':'1.0.0','structures':[{'id':'A','structureType':'LinearSteelMember','placement':{'mode':'world','origin':[0,0,0]},'geometry':{'span':360},'sections':{'columnSection':'L100x100x8'},'options':{'baseType':'None','memberMachining':'H,LegH,100,15,22;H,LegH,230,15,22'}}]})
  def recipe(target='options.memberMachining[1].station',coefficient=1):
   return json.dumps(dict(version=1,sourceSha256=hashlib.sha256(source.encode()).hexdigest(),parameters=[dict(name='S',type='length',defaultValue='230',min=100,max=400)],bindings=[dict(nodeId='A',target=target,terms=[dict(parameter='S',coefficient=coefficient)])]))
  self.assertEqual(ap.resolve(source,recipe(),{'S':'280'})['structures'][0]['options']['memberMachining'],'H,LegH,100,15,22;H,LegH,280,15,22')
  for bad in (recipe('options.memberMachining[2].station'),recipe('options.memberMachining[01].station'),recipe(coefficient=2)):
   with self.assertRaises(ValueError):ap.resolve(source,bad)
  with tempfile.TemporaryDirectory() as folder:
   path=pathlib.Path(folder)/'test.dsl.json';path.write_text(source);ap.sidecar_path(path).write_text(recipe())
   model=build_file(path,{'S':'280'})
   self.assertEqual(len(model.parts),1)
   with self.assertRaises(ValueError):build_file(path,{'S':'400'})
