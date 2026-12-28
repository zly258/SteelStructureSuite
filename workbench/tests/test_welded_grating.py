import unittest,tempfile,pathlib,json,hashlib
from workbench.dsl import build_file,load,read
from workbench.geometry import *
from workbench.welded_grating import validate,build
class GratingTests(unittest.TestCase):
 def node(self,flat=False):
  return {'id':'G','structureType':'WeldedGratingPanel','material':'Q235B','placement':{'mode':'world','origin':[10,20,200],'rotationDeg':30},'weldedGratingPanel':{'role':'grating','lengthMm':260,'widthMm':980,'bearingDepthMm':25,'bearingThicknessMm':3,'bearingPitchMm':30,'crossbarShape':'Flat' if flat else 'Round','crossbarPitchMm':100,'bandThicknessMm':6,**({'crossbarDepthMm':15,'crossbarThicknessMm':2} if flat else {'crossbarDiameterMm':10})}}
 def test_round_flat(self):
  for flat in (False,True):
   p=validate(self.node(flat));m=build(p);g=m.parts[0].solid;self.assertEqual(len(g.decompose()),1)
   self.assertEqual(p['nb'],8);self.assertEqual(p['nc'],9)
   self.assertAlmostEqual(p['volume'],1009680 if flat else 1107536.2697409256,5)
   self.assertLess(abs(p['volume']-g.volume()),.01 if flat else 202)
   self.assertAlmostEqual(g.bounding_box()[0],-480.,6)
   self.assertAlmostEqual(g.bounding_box()[4],998.70489570875,6)
 def test_sidecar(self):
  with tempfile.TemporaryDirectory() as d:
   p=pathlib.Path(d)/'grid.dsl.json';p.write_text(json.dumps({'dslVersion':'1.0.0','structures':[self.node()]}))
   recipe={'version':1,'sourceSha256':hashlib.sha256(p.read_bytes()).hexdigest(),'parameters':[{'name':'PanelWidth','type':'length','defaultValue':'980','min':500,'max':1300}], 'bindings':[{'nodeId':'G','target':'gratingWidthMm','terms':[{'parameter':'PanelWidth','coefficient':1}]}]}
   (p.parent/'grid.parameters.json').write_text(json.dumps(recipe))
   self.assertEqual(load(p)[0],'DslParametricAssembly')
   m=build_file(p,{'PanelWidth':'1200'});self.assertEqual(len(m.parts),1);self.assertEqual(m.params['nc'],11);self.assertEqual(m.params['Node']['weldedGratingPanel']['crossbarPitchMm'],100)
   self.assertEqual(read(p)['structures'][0]['weldedGratingPanel']['widthMm'],980)
 def test_invalid(self):
  for k,v in [('crossbarDiameterMm',30),('bearingPitchMm',3),('lengthMm',50),('crossbarDepthMm',5),('crossbarShape','Solid'),('bogus',1)]:
   n=self.node();n['weldedGratingPanel'][k]=v
   with self.assertRaises(ValueError):validate(n)
