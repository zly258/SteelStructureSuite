import unittest
from workbench.profile_extrusion import validate,build
def node():
    return dict(id="cut",material="Q355",structureType="ProfileExtrusion",placement=dict(mode="world",origin=[0,0,0]),profileExtrusion=dict(axisX=[1,0,0],axisY=[0,1,0],direction=[0,0,1],profile=[[0,0],[10,0],[10,10],[0,10]],role="plate",lengthMm=10,clipPlanes=[dict(point=[5,0,0],normal=[1,0,0]),dict(point=[0,7,0],normal=[0,-1,0])]))
class PlaneClipTests(unittest.TestCase):
    def test_exact_two_plane_intersection(self):
        m=build(validate(node()))
        self.assertAlmostEqual(m.parts[0].solid.volume(),350,places=6)
        self.assertEqual(tuple(round(x,7) for x in m.parts[0].solid.bounding_box()),(5,0,0,10,7,10))
    def test_noop_and_overcut_rejected(self):
        for point,normal in [([0,0,0],[1,0,0]),([20,0,0],[1,0,0]),([5,0,0],[2,0,0])]:
            n=node();n["profileExtrusion"]["clipPlanes"][0]=dict(point=point,normal=normal)
            with self.assertRaises(ValueError): validate(n)
        n=node();n["profileExtrusion"]["clipPlanes"][1]=dict(point=[3,0,0],normal=[-1,0,0])
        with self.assertRaises(ValueError): build(validate(n))
