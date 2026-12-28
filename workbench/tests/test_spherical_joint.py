import math,numpy as np,unittest
from workbench.spherical_joint import validate,build
from workbench.geometry import section,profile
from workbench.tapered_channel import properties

def node(axis=(1,0,0),wall=3):
    return dict(id="ball",structureType="SphericalJoint",material="S235JR",placement=dict(mode="world",origin=[100,200,300]),sphericalJoint=dict(outerDiameterMm=78,wallThicknessMm=wall,boreDiameterMm=42.4,boreAxis=list(axis),role="ball"))
class SphericalJointTests(unittest.TestCase):
    def test_true_bore(self):
        for axis in [(1,0,0),(0,0,1),(.6,0,.8)]:
            for wall in [0,3]:
                with self.subTest(axis=axis,wall=wall):
                    p=validate(node(axis,wall));part=build(p).parts[0];s=part.solid
                    self.assertGreaterEqual(s.genus(),1)
                    self.assertLess(abs(s.volume()-p["Volume"])/p["Volume"],.006)
                    self.assertLess(np.max(abs(np.asarray(s.bounding_box())-p["Bounds"])),.06)
    def test_invalid(self):
        for key,value in [("wallThicknessMm",-1),("boreAxis",[2,0,0]),("boreDiameterMm",90),("outerDiameterMm",10)]:
            with self.subTest(key=key):
                n=node();n["sphericalJoint"][key]=value
                with self.assertRaises(ValueError): validate(n)
        n=node();del n["sphericalJoint"]["wallThicknessMm"]
        with self.assertRaises(ValueError):validate(n)
    def test_parallel_root(self):
        for key in ["PFC180x70x7x10.9","PFC200x75x7.5x11.4"]:
            s=section(key);a=s.H*s.Tw+2*(s.B-s.Tw)*s.Tf+2*(1-math.pi/4)*s.RootRadiusMm**2
            self.assertLess(abs(properties(s)[0]-a),1e-7)
            self.assertLess(abs(profile(s).area()-a),.05)
