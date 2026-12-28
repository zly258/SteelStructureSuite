import unittest
from workbench.engine import build
from manifold3d import Error

class SpiralStairFeedback(unittest.TestCase):
    def test_full_two_turns_both_profiles_and_clearance(self):
        for mode,n,each in [('FoldedPlate',165,1),('WeldedAngle',166,3)]:
            model=build("SpiralStair",dict(Span=7000,Length=850,Height=10000,SubHeight=720,SpiralTreadMode=mode))
            treads=[p for p in model.parts if '踏步' in p.role]
            self.assertEqual(n*each,len(treads))
            self.assertTrue(all(p.solid.status()==Error.NoError and p.solid.volume()>0 for p in model.parts))
            # Adjacent profiles meet only by design (within one fabricated tread) and never overlap across treads.
            for i in range(n-1):
                a,b=treads[i*each:(i+1)*each],treads[(i+1)*each:(i+2)*each]
                self.assertLess(sum((x.solid^y.solid).volume() for x in a for y in b),.001)
            b=treads[0].solid.bounding_box()
            if each==1:
                self.assertAlmostEqual(b[5]-b[2],80,places=6)
                self.assertAlmostEqual(treads[0].solid.volume(),1210400,places=3)
            else:
                self.assertEqual(2,len([p for p in treads[:3] if '角钢' in p.role]))
                self.assertAlmostEqual(treads[0].solid.volume(),935000,places=3)
                self.assertAlmostEqual(treads[1].solid.volume(),403750,places=3)
    def test_invalid_sweep_rejected(self):
        with self.assertRaises(ValueError):
            build("SpiralStair",dict(Span=7000,Length=850,Height=10000,SubHeight=17))
    def test_manual_count_and_sweep(self):
        for angle,count in [(180,24),(360,48),(720,96)]:
            m=build("SpiralStair",dict(Span=7000,Length=850,Height=10000,SubHeight=angle,SpiralStepCount=count))
            self.assertEqual(count,len([p for p in m.parts if '踏步' in p.role]))

if __name__=='__main__':unittest.main()
