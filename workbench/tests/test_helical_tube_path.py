import copy,hashlib,json,math,pathlib,tempfile,unittest
import numpy as np
from workbench import dsl,engine,tube_path,assembly_parameters

def source(sign=1):
    phi=math.pi/2*sign
    x,y=350*math.cos(phi),350*math.sin(phi)
    return {'dslVersion':'1.0.0','metadata':{'projectName':'Original true helicoidal tube regression','units':{'length':'mm','angle':'deg'}},'structures':[
       {'id':'R','tag':'R','structureType':'CircularTubePath','material':'UNSPECIFIED','placement':{'mode':'world','origin':[0,0,0]},'circularTubePath':{'axisX':[1,0,0],'axisY':[0,1,0],'helixRadiusMm':350,'helixRiseMm':1200,'helixSweepDeg':sign*180,'outerDiameterMm':38,'wallThicknessMm':3,'startCapMm':2,'endCapMm':2,'role':'continuous helical tube'}},
       {'id':'P','tag':'P','structureType':'ProfileExtrusion','material':'UNSPECIFIED','placement':{'mode':'world','origin':[x,y,300]},'profileExtrusion':{'role':'cope solid rod','axisX':[1,0,0],'axisY':[0,1,0],'direction':[0,0,1],'profile':[[14,0],[0,14],[-14,0],[0,-14]],'profileBulges':[math.tan(math.pi/8)]*4,'lengthMm':300,'trimTubeOuterEnvelopeAgainst':['R']}}
    ]}
class HelixTests(unittest.TestCase):
    def test_helix_caps_nominal_actual_cope_and_affine_edit(self):
        for sign in (1,-1):
            d=source(sign);p=tube_path.validate(d['structures'][0])
            self.assertAlmostEqual(p['Length'],math.hypot(350*math.pi,1200),8)
            expected=math.pi*((19**2-16**2)*p['Length']+16**2*4)
            with tempfile.TemporaryDirectory() as td:
                f=pathlib.Path(td)/'helix.dsl.json';f.write_text(json.dumps(d))
                recipe={'version':1,'sourceSha256':hashlib.sha256(f.read_bytes()).hexdigest(),'parameters':[{'name':'Rise','type':'length','defaultValue':'1200','min':1200,'max':1280}],
                        'constraints':[],'contacts':[['R','P']],'bindings':[{'nodeId':'R','target':'circularTubePath.helixRiseMm','constant':0,'terms':[{'parameter':'Rise','coefficient':1}]},{'nodeId':'P','target':'profileExtrusion.lengthMm','constant':-300,'terms':[{'parameter':'Rise','coefficient':.5}]}]}
                assembly_parameters.sidecar_path(f).write_text(json.dumps(recipe))
                for v in ('1200','1280'):
                    m=dsl.build_file(f,overrides={'Rise':v});r=engine.inspect_model(m,overlap_tol=.001)
                    self.assertEqual(r['valid_count'],2);self.assertFalse(r['issues']);self.assertEqual(r['interference_count'],0)
                    self.assertTrue(all(len(z.solid.decompose())==1 for z in m.parts))
                    a,b=(q.solid for q in m.parts)
                    areas=[(a.translate((0,0,-e))^b).volume()/e for e in (.02,.01)]
                    self.assertGreater(min(areas),100);self.assertTrue(.95<areas[1]/areas[0]<1.05,areas)
                    print(sign,v,'positive mating area',areas,'helix volume',a.volume(),flush=True)
                    if v=='1200':self.assertLess(abs(a.volume()-expected)/expected,.001)
    def test_invalid_mixed_and_remote_clearance(self):
        d=source()['structures'][0]
        for k,v in [('helixRadiusMm',19),('helixRiseMm',1),('helixSweepDeg',0),('helixSweepDeg',1090),('points',[[0,0],[1,1]]),('startCapMm',-1),('wallThicknessMm',20)]:
            x=copy.deepcopy(d);x['circularTubePath'][k]=v
            with self.assertRaises(ValueError):tube_path.validate(x)
        x=copy.deepcopy(d);del x['circularTubePath']['helixRadiusMm']
        with self.assertRaises(ValueError):tube_path.validate(x)
if __name__=='__main__':unittest.main()
