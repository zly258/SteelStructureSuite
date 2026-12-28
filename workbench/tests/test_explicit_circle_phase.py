import unittest,math
from workbench.explicit_contour import contour
class ExplicitCirclePhaseTests(unittest.TestCase):
 def test_equal_outline_circle_and_bore_common_station(self):
  for r in (8.,10.,21.2):
   _,_,outer=contour([[r,0],[0,r],[-r,0],[0,-r]],[math.tan(math.pi/8)]*4)
   _,_,mother=contour([[-40,-40],[40,-40],[40,40],[-40,40]],holes=[[0,0,2*r]])
   self.assertLess((outer.extrude(20)^mother.extrude(20)).volume(),.001)
   self.assertLess(abs(outer.area()-math.pi*r*r),.4)
