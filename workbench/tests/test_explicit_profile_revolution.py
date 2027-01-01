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

    def test_helical_polygon_and_asymmetric_sweep(self):
        # Symmetric rectangular stringer 360 deg +3200mm rise
        node={"id":"H_POLY","structureType":"ProfileRevolution","material":"Q355B",
            "placement":{"mode":"world","origin":[0,0,0]},
            "profileRevolution":{"axis":[0,0,1],"radialDirection":[1,0,0],"radiusMm":2000,"sweepDeg":360,
                "helixRiseMm":3200,"profile":[[-10,0],[10,0],[10,200],[-10,200]],"role":"member"}}
        solid,p=self.model(node)
        self.assertTrue(p["IsHelix"])
        self.assertEqual(len(solid.decompose()),1)
        self.assertEqual(solid.genus(),0)
        L=math.hypot(2000*2*math.pi,3200)
        self.assertAlmostEqual(p["Volume"],4000*L,places=2)
        self.assertLess(abs(solid.volume()-p["Volume"])/p["Volume"],1e-4)
        self.assertLess(np.max(abs(np.array(solid.bounding_box())-p["Bounds"])),0.02)
        self.assertAlmostEqual(p["Bounds"][5],3200+200*(2000*2*math.pi/L),places=3)

        # Asymmetric L-shape with negative sweep and positive rise (tests non-zero centroid moment term)
        asym={"id":"H_ASYM","structureType":"ProfileRevolution","material":"Q355B",
            "placement":{"mode":"world","origin":[100,-200,300]},
            "profileRevolution":{"axis":[0,0,1],"radialDirection":[1,0,0],"radiusMm":1200,"sweepDeg":-270,
                "helixRiseMm":1800,"profile":[[0,0],[80,0],[80,20],[20,20],[20,160],[0,160]],"role":"member"}}
        solid_a,pa=self.model(asym)
        self.assertEqual(len(solid_a.decompose()),1)
        self.assertLess(abs(solid_a.volume()-pa["Volume"])/pa["Volume"],1e-4)
        self.assertLess(np.max(abs(np.array(solid_a.bounding_box())-pa["Bounds"])),0.02)

        # Negative rise and tilted world axis
        tilted={"id":"H_TILT","structureType":"ProfileRevolution","material":"Q355B",
            "placement":{"mode":"world","origin":[50,60,70]},
            "profileRevolution":{"axis":[0,1,0],"radialDirection":[0,0,1],"radiusMm":1500,"sweepDeg":540,
                "helixRiseMm":-2400,"profile":[[-15,-50],[25,-50],[25,50],[-15,50]],"role":"member"}}
        solid_t,pt=self.model(tilted)
        self.assertEqual(len(solid_t.decompose()),1)
        self.assertLess(abs(solid_t.volume()-pt["Volume"])/pt["Volume"],1e-4)
        self.assertLess(np.max(abs(np.array(solid_t.bounding_box())-pt["Bounds"])),0.02)

    def test_helical_circular_tube_sweep(self):
        for name,sweep,rise in [("H_TUBE_POS",360,1200),("H_TUBE_NEG",-180,-600)]:
            node={"id":name,"structureType":"ProfileRevolution","material":"Q355B",
                "placement":{"mode":"world","origin":[10,20,30]},
                "profileRevolution":{"axis":[0,0,1],"radialDirection":[1,0,0],"radiusMm":1000,"sweepDeg":sweep,
                    "helixRiseMm":rise,"circularTube":{"outerDiameterMm":60,"wallThicknessMm":6},"role":"member"}}
            solid,p=self.model(node)
            self.assertTrue(p["IsHelix"])
            self.assertEqual(len(solid.decompose()),1)
            self.assertEqual(solid.genus(),1)
            self.assertLess(abs(solid.volume()-p["Volume"])/p["Volume"],5e-4)
            self.assertLess(np.max(abs(np.array(solid.bounding_box())-p["Bounds"])),0.05)

    def test_helical_invalid_params_and_recipe_binding(self):
        import hashlib
        from workbench.assembly_parameters import resolve
        base={"id":"H_BAD","structureType":"ProfileRevolution","material":"Q355B",
            "placement":{"mode":"world","origin":[0,0,0]},
            "profileRevolution":{"axis":[0,0,1],"radialDirection":[1,0,0],"radiusMm":1000,"sweepDeg":360,
                "helixRiseMm":1000,"profile":[[-10,0],[10,0],[10,100],[-10,100]],"role":"member"}}
        for k,v in [("sweepDeg",1200),("helixRiseMm",2e6),("helixRiseMm",float("nan"))]:
            n=copy.deepcopy(base);n["profileRevolution"][k]=v
            with self.assertRaises(ValueError):validate(n)
        # curveSegments forbidden with helixRiseMm
        bad_curve=copy.deepcopy(base);bad_curve["profileRevolution"].pop("profile")
        bad_curve["profileRevolution"]["curveSegments"]=[{"type":"line","start":[0,0],"end":[10,0]},{"type":"line","start":[10,0],"end":[10,10]},{"type":"line","start":[10,10],"end":[0,0]}]
        with self.assertRaises(ValueError):validate(bad_curve)
        # assembly_parameters binding for profileRevolution.helixRiseMm
        src=json.dumps({"dslVersion":"1.0.0","structures":[base]})
        recipe=json.dumps({"version":1,"sourceSha256":hashlib.sha256(src.encode()).hexdigest(),
            "parameters":[{"name":"rise","type":"length","defaultValue":"1000","min":500,"max":5000}],
            "bindings":[{"nodeId":"H_BAD","target":"profileRevolution.helixRiseMm","terms":[{"parameter":"rise","coefficient":1}]}]})
        resolved=resolve(src,recipe,{"rise":"2800"})
        self.assertEqual(resolved["structures"][0]["profileRevolution"]["helixRiseMm"],2800)
