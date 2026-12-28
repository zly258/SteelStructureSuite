import math,unittest,numpy as np
from workbench.geometry import Section,member_with_end_cuts,profile,member_profile_support,frame,transformed,vec
class ShallowSymmetricH(unittest.TestCase):
 def test_actual_true_root_profile_finish_volume(self):
  s=Section('UC','HBeam',161.8,154.4,8,11.5,0,0,0,0,0,7.6,0,0)
  a=vec((-750,0,6100));b=vec((-150,0,6101.2));l=np.linalg.norm(b-a);ang=math.degrees(math.atan(.002))
  actual=member_with_end_cuts(s,a,b,0,-ang,0,ang)
  cs=profile(s);want=cs.area()*(l-.3236)
  self.assertAlmostEqual(actual.volume(),want,delta=.1)
  x,y,z=frame(a,b);baseline=cs.extrude(l)
  for i,p in enumerate((-.002,.002)):
   lo,hi=member_profile_support(s,p,0);normal=np.array([p,0,1 if i==0 else -1]);off=(hi if i==0 else -(l-hi))/np.linalg.norm(normal)
   baseline=baseline.trim_by_plane(normal.tolist(),off)
  baseline=transformed(baseline,a,x,y,z)
  self.assertLess((actual-baseline).volume(),.001);self.assertLess((baseline-actual).volume(),.001)
  self.assertEqual(len(actual.decompose()),1)
 def test_reject_unequal(self):
  s=Section('H','WeldedHBeamUnequal',200,150,8,12,160,14)
  with self.assertRaises(ValueError):member_with_end_cuts(s,vec((0,0,0)),vec((600,0,0)),0,.11459,0,0)
