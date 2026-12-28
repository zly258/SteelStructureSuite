import unittest,math
from workbench.profile_extrusion import validate,build
def node():
    return dict(id="stock",material="Q355",structureType="ProfileExtrusion",placement=dict(mode="world",origin=[0,0,0]),profileExtrusion=dict(axisX=[1,0,0],axisY=[0,1,0],direction=[0,0,1],profile=[[0,0],[10,0],[10,10],[0,10]],role="plate",lengthMm=10,transverseBores=[dict(center=[5,5,5],axis=[1,0,0],diameterMm=4,depthMm=10,expectedRemovedVolumeMm3=math.pi*40)]))
class TransverseBoreTests(unittest.TestCase):
    def test_actual_through_volume(self):
        s=build(validate(node())).parts[0].solid
        self.assertEqual(s.genus(),1);self.assertEqual(len(s.decompose()),1)
        self.assertLess(abs(s.volume()-(1000-math.pi*40)),.02)
    def test_reject_nonconstant_leaf_previous_bore_and_axial(self):
        for center,D,h,axis in [([5,5,5],4,8,[1,0,0]),([5,1,5],4,10,[1,0,0]),([5,5,5],4,10,[0,0,1])]:
            n=node();n["profileExtrusion"]["transverseBores"][0]=dict(center=center,axis=axis,diameterMm=D,depthMm=h,expectedRemovedVolumeMm3=math.pi*D*D*h/4)
            with self.assertRaises(ValueError):build(validate(n))
        n=node();n["profileExtrusion"]["transverseBores"]*=2
        with self.assertRaises(ValueError):build(validate(n))
    def test_clip_then_drill(self):
        n=node();n["profileExtrusion"]["clipPlanes"]=[dict(point=[0,0,2],normal=[0,0,1])]
        s=build(validate(n)).parts[0].solid
        self.assertLess(abs(s.volume()-(800-math.pi*40)),.02)
