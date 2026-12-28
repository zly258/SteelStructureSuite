import json,copy,tempfile,unittest,math
from pathlib import Path
import numpy as np
from workbench.dsl import build_file
from workbench.profile_revolution import validate,build
from workbench.geometry import poly
class TestProfileRevolution(unittest.TestCase):
    def setUp(self):
        self.arc={"id":"BEND","structureType":"ProfileRevolution","placement":{"mode":"world","origin":[150,0,950]},"material":"Specified","profileRevolution":{"axis":[0,1,0],"radialDirection":[-1,0,0],"radiusMm":150,"sweepDeg":90,"circularTube":{"outerDiameterMm":48.3,"wallThicknessMm":5},"role":"member"}}
    def model(self,arc):
        p=validate(arc);return build(p).parts[0].solid,p
    def test_true_tube_bend_and_tangent_stock(self):
        solid,p=self.model(self.arc)
        self.assertLess(abs(solid.volume()-p["Volume"])/p["Volume"],.0001)
        self.assertTrue(np.max(abs(np.array(solid.bounding_box())-p["Bounds"]))<.002)
        # Source axis end faces are start z=950 and end x=150; attach
        # straight nominal ring stock by exact coincident plane, not overlap.
        ro,ri=24.15,19.15
        outer=poly([(ro*math.cos(i*math.pi/180),ro*math.sin(i*math.pi/180)) for i in range(360)])
        inner=poly([(ri*math.cos(i*math.pi/180),ri*math.sin(i*math.pi/180)) for i in range(360)])
        ring=outer-inner
        vertical=ring.extrude(500).translate((0,0,450))
        horizontal=ring.extrude(400).transform(np.array([[0,0,1,150],[0,1,0,0],[-1,0,0,1100]]))
        self.assertAlmostEqual((solid^vertical).volume(),0,4)
        self.assertAlmostEqual((solid^horizontal).volume(),0,4)
        self.assertAlmostEqual(solid.bounding_box()[2],vertical.bounding_box()[5],7)
        self.assertAlmostEqual(solid.bounding_box()[3],horizontal.bounding_box()[0],7)
    def test_negative_and_shallow_camber(self):
        self.arc["profileRevolution"]["sweepDeg"]=-90
        a,p=self.model(self.arc);self.assertAlmostEqual(p["Bounds"][2],775.85,5)
        # 18,230 chord, exact radius 2,077.1 m; analytic circular profile.
        R=2077100;h=math.asin(18230/(2*R));s=self.arc["profileRevolution"]
        s.pop("circularTube");s["profile"]=[[-355,-125],[355,-125],[355,125],[-355,125]]
        s["axis"]=[0,1,0];s["radialDirection"]=[-math.sin(h),0,math.cos(h)];s["radiusMm"]=R;s["sweepDeg"]=math.degrees(2*h)
        self.arc["placement"]["origin"]=[0,0,355-R*math.cos(h)]
        a,p=self.model(self.arc)
        self.assertLess(abs(a.volume()-p["Volume"])/p["Volume"],.0001)
        self.assertLess(abs(s["sweepDeg"]),1)
        # edit sweep as actual angular extent, not global rigid scale
        s["sweepDeg"]*=.5;edited,q=self.model(self.arc)
        self.assertAlmostEqual(q["Volume"]/p["Volume"],.5,8)
    def test_invalid_and_mixed_stock(self):
        for k,v in [("radialDirection",[0,1,0]),("radiusMm",20),("sweepDeg",0)]:
            n=copy.deepcopy(self.arc);n["profileRevolution"][k]=v
            with self.assertRaises(ValueError):self.model(n)
        doc={"dslVersion":"1.0.0","structures":[self.arc,{"id":"COL","structureType":"SteelColumn","placement":{"mode":"world","origin":[0,0,0]},"geometry":{"height":900},"sections":{"columnSection":"HW200x200x8x12"},"options":{"baseType":"None"}}]}
        with tempfile.TemporaryDirectory() as td:
            p=Path(td)/"test.dsl.json";p.write_text(json.dumps(doc));self.assertEqual(len(build_file(p).parts),2)
