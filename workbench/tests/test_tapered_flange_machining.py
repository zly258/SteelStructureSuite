import math
import unittest
from workbench.geometry import section,member
from workbench.machining import plan,apply,face_data

class TaperedFlangeMachiningTests(unittest.TestCase):
    def test_circular_tapered_flange_is_exact_not_a_constant_center_cut(self):
        for name in ("UPN200","UPN220","UPN240"):
            with self.subTest(name=name):
                s=section(name);a,b,ref=(0,0,0),(600,0,0),(0,0,1)
                stock=member(s,a,b,ref)
                features=plan("H,FlangeTop,120,0,18;H,FlangeBottom,300,10,18;H,Web,420,0,14",s,600)
                self.assertAlmostEqual(features[0].thickness,s.Tf,8)
                self.assertAlmostEqual(features[1].thickness,s.Tf-.8,8)
                self.assertAlmostEqual(features[0].volume,math.pi*81*s.Tf,8)
                self.assertAlmostEqual(features[0].cutter_length,s.Tf+1.64,8)
                actual=apply(stock,features,a,b,ref)
                self.assertEqual(1,len(actual.decompose()))
                expected=sum(f.volume for f in features)
                self.assertLess(abs(stock.volume()-actual.volume()-expected),expected*.001)
                with self.assertRaises(ValueError):face_data(s,"FlangeTop")  # flat seat automatic ThroughBolt remains unsupported
    def test_rejects_bores_touching_tangencies_and_non_circular_machining(self):
        s=section("UPN200")
        for text in ("H,FlangeTop,100,-12,18","H,FlangeTop,100,25,18","H,FlangeTop,2,0,18",
                     "S,FlangeTop,100,0,18,30,0","R,FlangeBottom,100,0,10,20","N,FlangeBottom,100,25,20,30"):
            with self.assertRaises(ValueError,msg=text):plan(text,s,600)
if __name__=="__main__":unittest.main()
