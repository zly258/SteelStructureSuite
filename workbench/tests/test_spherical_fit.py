import unittest, math, tempfile, json
from pathlib import Path
from workbench.spherical_joint import validate,build,outer_envelope
from workbench.profile_extrusion import validate as vp,build as bp,sphere_fit_end
from workbench.dsl import build_file
from workbench.engine import inspect_model
def nodes():
    ball=dict(id='ball',structureType='SphericalJoint',material='steel',placement=dict(mode='world',origin=[0,0,100]),sphericalJoint=dict(outerDiameterMm=78,wallThicknessMm=3,boreDiameterMm=44.4,boreAxis=[.8,0,-.6],role='rail_ball'))
    post=dict(id='post',structureType='ProfileExtrusion',material='steel',placement=dict(mode='world',origin=[0,0,0]),profileExtrusion=dict(axisX=[1,0,0],axisY=[0,1,0],direction=[0,0,1],profile=[[21.2,0],[0,21.2],[-21.2,0],[0,-21.2]],profileBulges=[math.tan(math.pi/8)]*4,holes=[[0,0,36]],role='rail',lengthMm=68,sphereFitAgainst=['ball']))
    return ball,post
class SphericalFitTests(unittest.TestCase):
    def test_actual_document_real_outer_pole_shape(self):
        b,p=nodes();self.assertEqual(sphere_fit_end(p,b),1)
        with tempfile.TemporaryDirectory() as tmp:
            path=Path(tmp)/"test.dsl.json"
            path.write_text(json.dumps(dict(dslVersion='1.0.0',structures=[b,p])))
            m=build_file(path);q=inspect_model(m,overlap_tol=.001)
            self.assertEqual(q["part_count"],2);self.assertEqual(q["interference_count"],0)
            self.assertTrue(all(x["shells"]==1 for x in q["parts"]))
            self.assertLess(m.parts[0].solid.min_gap(m.parts[1].solid,1),.05)
    def test_reject_wrong_pole_offset_and_insertion(self):
        for origin in [[1,0,100],[0,0,60],[0,0,110]]:
            b,p=nodes();b["placement"]["origin"]=origin
            with self.assertRaises(ValueError):sphere_fit_end(p,b)
        b,p=nodes();p["profileExtrusion"]["holes"][0][0]=1
        with self.assertRaises(ValueError):sphere_fit_end(p,b)
