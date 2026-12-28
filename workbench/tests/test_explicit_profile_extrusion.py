import json,copy,tempfile
from pathlib import Path
import unittest
import numpy as np
from workbench.dsl import build_file
class TestExplicitProfileExtrusion(unittest.TestCase):
    def setUp(self):
        self.doc={"dslVersion":"1.0.0","metadata":{"units":{"length":"mm"}},"structures":[{"id":"P1","structureType":"ProfileExtrusion","material":"Source grade","placement":{"mode":"world","origin":[10,20,30]},"profileExtrusion":{"profile":[[0,0],[40,0],[40,20],[0,20]],"axisX":[1,0,0],"axisY":[0,1,0],"direction":[.6,0,.8],"lengthMm":100,"role":"plate"}}]}
    def model(self,doc):
        with tempfile.TemporaryDirectory() as td:
            p=Path(td)/"test.dsl.json";p.write_text(json.dumps(doc));return build_file(p)
    def test_vector_extrusion(self):
        p=self.model(self.doc).parts[0].solid
        self.assertAlmostEqual(p.volume(),64000,5)
        self.assertTrue(np.allclose(p.bounding_box(),[10,20,30,110,40,110]))
        self.doc["structures"][0]["profileExtrusion"]["lengthMm"]=200
        self.assertAlmostEqual(self.model(self.doc).parts[0].solid.volume(),128000,5)
    def test_invalid_frame_poly_and_units(self):
        for k,v in [("axisX",[0,1,0]),("direction",[1,0,0]),("lengthMm",0),("profile",[[0,0],[40,20],[40,0],[0,20]])]:
            c=copy.deepcopy(self.doc);c["structures"][0]["profileExtrusion"][k]=v
            with self.assertRaises(ValueError):self.model(c)
        self.doc["metadata"]["units"]["length"]="in"
        with self.assertRaises(ValueError):self.model(self.doc)
