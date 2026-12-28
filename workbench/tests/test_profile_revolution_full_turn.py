# SPDX-License-Identifier: GPL-3.0-only
import math,unittest,copy
import numpy as np
from manifold3d import Manifold
from workbench.profile_revolution import validate,build
class FullTurnAnnulusTests(unittest.TestCase):
 def node(self,sweep=360):
  # Generic turned collar with explicit datum chamfer, off-axis profile.
  return dict(id='collar',structureType='ProfileRevolution',material='steel',placement=dict(mode='world',origin=[0,0,0]),profileRevolution=dict(axis=[0,0,1],radialDirection=[1,0,0],radiusMm=1,sweepDeg=sweep,profile=[[5,0],[9,0],[11,2],[11,4],[5,4]],role='plate'))
 def test_closed_true_annulus_and_bearing_face(self):
  for deg in (-360,360):
   p=validate(self.node(deg));s=build(p).parts[0].solid
   # Full cylinder ring, reduced by one triangular conical chamfer.
   expect=math.pi*((12**2-6**2)*4-(12**2*2-(12**2+12*10+10**2)*2/3))
   self.assertAlmostEqual(p['Volume'],expect,places=6)
   self.assertLess(abs(s.volume()-expect),expect*.0005)
   self.assertEqual(s.genus(),1);self.assertEqual(len(s.decompose()),1)
   probe=Manifold.cylinder(6,5.95,5.95,256).translate((0,0,-1))
   self.assertLess((probe^s).volume(),.001)
   self.assertLess(np.max(abs(np.array(s.bounding_box())-np.array([-12,-12,0,12,12,4]))),.01)
 def test_invalid_near_full_crossing_axis_tube(self):
  for deg in [359.9999,360.001,720,0]:
   with self.assertRaises(ValueError):validate(self.node(deg))
  n=self.node();n['profileRevolution']['profile'][0][0]=-1
  with self.assertRaises(ValueError):validate(n)
  n=self.node();n['profileRevolution'].pop('profile');n['profileRevolution']['radiusMm']=10;n['profileRevolution']['circularTube']=dict(outerDiameterMm=4,wallThicknessMm=1)
  with self.assertRaises(ValueError):validate(n)
