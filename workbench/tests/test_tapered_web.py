import unittest
from workbench.geometry import *
from workbench.machining import plan,apply,face_data
class TaperedWebTests(unittest.TestCase):
 def test_actual_channel(self):
  s=section('ISMC150');a=(0,0,0);b=(900,0,0);bare=member(s,a,b)
  n,c,t,lo,hi,_=face_data(s,'Web')
  self.assertAlmostEqual(lo,-53.35409780506591,8);self.assertAlmostEqual(hi,-lo,8);self.assertEqual(t,5.7)
  fs=plan('H,Web,120,-25,18;H,Web,120,25,18;S,Web,300,0,14,35,20;R,Web,450,0,12,20',s,900)
  result=apply(bare,fs,a,b)
  self.assertEqual(len(result.decompose()),1);self.assertLess(abs(bare.volume()-result.volume()-sum(f.volume for f in fs)),2.)
  for bad in ['H,Web,120,48,18','S,Web,350,45,14,35,90','R,Web,450,-65,12,20','H,FlangeTop,120,-35,18','N,Web,1,0,12,20','H,Web,899,0,18']:
   with self.assertRaises(ValueError):plan(bad,s,900)

  flange=plan('H,FlangeTop,120,0,18',s,900)
  self.assertEqual(1,len(apply(bare,flange,a,b).decompose()))
  with self.assertRaises(ValueError):face_data(s,'FlangeTop')
