import json,copy,tempfile,unittest,math
from pathlib import Path
import numpy as np
from workbench.dsl import build_file
from workbench.profile_extrusion import validate,build
class TestExplicitContour(unittest.TestCase):
    def setUp(self):
        self.node={"id":"A","structureType":"ProfileExtrusion","material":"Explicit","placement":{"mode":"world","origin":[0,0,0]},"profileExtrusion":{"profile":[[0,0],[100,0],[100,100],[0,100]],"profileBulges":[0,0,1,0],"holes":[[50,50,20]],"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":10,"role":"plate"}}
    def test_arc_hole_exact_analytic(self):
        p=validate(self.node);m=build(p)
        self.assertAlmostEqual(p["Volume"],(10000+math.pi*1250-math.pi*100)*10,5)
        self.assertAlmostEqual(p["Bounds"][4],150,6)
        self.assertLess(abs(m.parts[0].solid.volume()-p["Volume"])/p["Volume"],.0001)
    def test_invalid_hole_and_bulge(self):
        for k,v in [("holes",[[5,50,20]]),("holes",[[50,151,20]]),("holes",[[50,50,20],[55,50,20]]),("profileBulges",[0,0,1.1,0]),("profile",[[0,0],[100,100],[100,0],[0,100]])]:
            a=copy.deepcopy(self.node);a["profileExtrusion"][k]=v
            with self.assertRaises(ValueError):validate(a)
    def test_source_defined_trim(self):
        a=copy.deepcopy(self.node);b=copy.deepcopy(a);b["id"]="B"
        b["profileExtrusion"].update({"profile":[[0,0],[30,0],[30,30],[0,30]],"profileBulges":[0,0,0,0],"holes":[],"lengthMm":20,"trimAgainst":["A"]})
        doc={"dslVersion":"1.0.0","structures":[a,b]}
        with tempfile.TemporaryDirectory() as td:
            p=Path(td)/"test.dsl.json";p.write_text(json.dumps(doc))
            m=build_file(p);self.assertAlmostEqual(m.parts[1].solid.volume(),9000,4)
            self.assertAlmostEqual((m.parts[0].solid^m.parts[1].solid).volume(),0,4)
            b["profileExtrusion"]["trimAgainst"]=["UNKNOWN"]
            p.write_text(json.dumps(doc))
            with self.assertRaises(ValueError):build_file(p)
