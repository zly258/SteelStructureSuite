import unittest,math,json,tempfile
from pathlib import Path
from manifold3d import Error
from workbench import dsl
from workbench.geometry import circle
OUTER="0,0;1800,0;1800,875;0,875"
class CompactGridTests(unittest.TestCase):
    def build(self,suffix):
        obj={"dslVersion":"1.0.0","structures":[{"id":"grid","structureType":"SteelPlate","placement":{"mode":"world","origin":[0,0,0]},"geometry":{"span":1800,"length":875,"height":875,"plateThicknessMm":8},"options":{"baseType":"None","plateShapeMode":"Polygon","plateOrientation":"Horizontal","plateContourSerialized":OUTER+suffix}}]}
        with tempfile.TemporaryDirectory() as t:
            path=Path(t)/'grid.dsl.json';path.write_text(json.dumps(obj));return dsl.build_file(path).parts[0].solid
    def test_grid_real_volume_and_all_apertures(self):
        for pitch,nx,ny in ((100,18,8),(110,16,8)):
            solid=self.build(f"|G:50,50,10,{pitch},100,{nx},{ny}")
            self.assertEqual(solid.status(),Error.NoError)
            self.assertEqual(len(solid.decompose()),1)
            expected=nx*ny*math.pi*25*8;self.assertAlmostEqual(1800*875*8-solid.volume(),expected,delta=expected*.001)
            for j in range(ny):
                for i in range(nx):
                    probe=circle(4.95,64).extrude(10).translate((50+pitch*i,50+100*j,-1))
                    self.assertTrue((solid^probe).is_empty())
            self.assertAlmostEqual(solid.bounding_box()[3],1800)
    def test_multiple_subgrids(self):
        raw="|G:50,50,10,100,100,2,2;800,400,160,200,210,1,2"
        solid=self.build(raw)
        expected=(4*math.pi*25+2*math.pi*6400)*8
        self.assertAlmostEqual(1800*875*8-solid.volume(),expected,delta=expected*.001)
        with self.assertRaises(ValueError):self.build(raw+";800,400,10,100,100,1,1")
    def test_slots(self):
        suffix="|J:150,150,33,40,0,400,300,2,2;275,150,33,40,0,150,300,2,2;150,260,33,40,90,400,80,2,2"
        solid=self.build(suffix)
        expected=12*(math.pi*33**2/4+7*33)*8
        self.assertAlmostEqual(1800*875*8-solid.volume(),expected,delta=expected*.002)
        with self.assertRaises(ValueError):self.build(suffix+";150,300,33,40,90,1,1,1,1")
        with self.assertRaises(ValueError):self.build("|J:150,150,33,40,0,40,100,2,1")
    def test_invalid(self):
        for suffix in ("G:5,50,10,100,100,18,8","G:50,50,10,100,100,19,8","G:50,50,10,10,100,18,8","G:50,50,10,100,-100,18,8","G:50,50,10,100,100,18.1,8","G:50,50,10,100,100,17,16","G:50,50,10,100,100,0,8","G:50,NaN,10,100,100,18,8","G:50,50,10,100,100,18,8|C:20,20,10"):
            with self.subTest(suffix=suffix), self.assertRaises(ValueError): self.build("|"+suffix)
