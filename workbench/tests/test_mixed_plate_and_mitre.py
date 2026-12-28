"""Synthetic regressions only: mixed planar holes and conservative true leaf-box mitres."""
import json,math,tempfile,unittest
from pathlib import Path
from manifold3d import Manifold
from workbench import dsl,machining
from workbench.geometry import Section,member_with_end_cuts,vec,frame,transformed,circle

OUTLINE="0,0;140,0;140,90;0,90"
MIXED="|M:25,25,12;95,55,14,36,30"
BAD=("M:25,25,12;30,25,12,20,0","M:25,25,12;41,25,12,20,0",
     "M:25,25,12;130,55,14,36,0","M:25,25,12;7,55,14,36,90",
     "M:25,25,12;95,55,14,14,30","M:25,25,12;95,55,14,36",
     "M:25,25,12;95,55,14,36,NaN","M:25,25,-12;95,55,14,36,30",
     "M:25,25,12|S:95,55,14,36,30","C:95,55,14,36,30")
CASES=[
 ((0,30,0,0),"H,FlangeTop,30,35,12","H,FlangeBottom,30,35,12"),
 ((0,-30,0,0),"S,FlangeBottom,30,35,12,24,40","S,FlangeTop,30,35,12,24,40"),
 ((0,0,0,30),"S,FlangeTop,970,-35,12,24,40","S,FlangeBottom,970,-35,12,24,40"),
 ((0,0,0,-30),"H,FlangeBottom,970,-35,12","H,FlangeTop,970,-35,12"),
 ((30,0,0,0),"H,FlangeTop,30,55,10","H,FlangeTop,30,-55,10"),
 ((0,0,-30,0),"S,FlangeBottom,970,-55,10,20,0","S,FlangeBottom,970,55,10,20,0")]

class MixedPlateMitre(unittest.TestCase):
    def test_mixed_holes_real_through_volume_and_boundary(self):
        for orient in ("Vertical","Horizontal"):
            def model(suffix):
                data={"dslVersion":"1.0.0","structures":[{"id":"P","structureType":"SteelPlate",
                      "placement":{"mode":"world","origin":[0,0,0]},
                      "geometry":{"span":140,"length":90,"height":90,"plateThicknessMm":10},
                      "options":{"baseType":"None","plateShapeMode":"Polygon","plateOrientation":orient,
                           "plateContourSerialized":OUTLINE+suffix}}]}
                with tempfile.TemporaryDirectory() as tmp:
                    p=Path(tmp)/"sample.dsl.json";p.write_text(json.dumps(data))
                    return dsl.build_file(p).parts[0].solid
            blank=model("");solid=model(MIXED)
            expected=(math.pi*85+22*14)*10
            self.assertAlmostEqual(blank.volume()-solid.volume(),expected,delta=expected*.004)
            self.assertEqual(len(solid.decompose()),1)
            self.assertLess((solid-blank).volume(),.001)
            for x,y,r in ((25,25,5.8),(95,55,6.8),
                           (95+10*math.cos(math.pi/6),55+10*math.sin(math.pi/6),6.8)):
                probe=circle(r,128).extrude(12).translate((x,y,-1))
                if orient=="Vertical":
                    probe=transformed(probe.translate((0,0,-5)),vec((0,0,0)),(1,0,0),(0,0,1),(0,-1,0))
                self.assertLess((solid^probe).volume(),.001)
                self.assertGreater((blank^probe).volume(),0.)
            for suffix in BAD:
                with self.subTest(orient=orient,suffix=suffix),self.assertRaises(ValueError):
                    model("|"+suffix)
    def test_actual_mitred_leaf_holes_and_slots(self):
        sec=Section("W","HBeam",200,150,8,12);a,b=vec((0,0,0)),vec((0,0,1000))
        for cuts,good,bad in CASES:
            with self.subTest(cuts=cuts,good=good):
                stock=member_with_end_cuts(sec,a,b,*cuts)
                features=machining.plan(good,sec,1000,cuts)
                machined=machining.apply(stock,features,a,b)
                self.assertAlmostEqual(stock.volume()-machined.volume(),features[0].volume,delta=features[0].volume*.001)
                self.assertLess((machined-stock).volume(),.001)
                self.assertEqual(len(machined.decompose()),1)
                with self.assertRaises(ValueError): machining.plan(bad,sec,1000,cuts)
                # The geometrically forbidden cutter is entirely or partially outside
                # the retained leaf; bypassing the planner is still rejected by
                # actual Manifold volume guard. No material is added.
                bad_features=machining.plan(bad,sec,1000,(0,0,0,0))
                with self.assertRaises(ValueError):machining.apply(stock,bad_features,a,b)
    def test_unchanged_rectangular_ends_and_notches(self):
        sec=Section("W","HBeam",200,150,8,12)
        self.assertEqual(len(machining.plan("H,Web,60,0,12",sec,1000)),1)
        for raw in ("H,Web,6,0,12","S,Web,986,0,12,30,0"):
            with self.assertRaises(ValueError):machining.plan(raw,sec,1000)
        with self.assertRaises(ValueError):machining.plan("N,FlangeTop,15,65,30,60",sec,1000,(30,0,0,0))
