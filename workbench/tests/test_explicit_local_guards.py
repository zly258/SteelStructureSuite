# SPDX-License-Identifier: GPL-3.0-only
import unittest
import math
import numpy as np
from workbench.profile_extrusion import validate,build
from workbench.geometry import checked

def long_angle(Q=None,origin=None):
    # Generic long equal angle with genuine catalogue-style root and toe arcs.
    # Multiple flat-leaf holes include a central one crossing the long stock
    # triangulation seam. From a rigidly placed world geometry regression.
    Q=np.eye(3) if Q is None else np.asarray(Q)
    origin=np.zeros(3) if origin is None else np.asarray(origin)
    L=6324.37; beta=math.tan(math.pi/8)
    profile=[[0,0],[75,0],[75,1],[70,6],[14,6],[6,14],[6,70],[1,75],[0,75]]
    holes=[(35.01,39.99),(95.01,40.),(3162.18,40.),(6229.36,40.),(6289.36,40.01)]
    bores=[dict(center=(origin+Q@np.array([offset,3.,station])).tolist(),axis=Q[:,1].tolist(),
                diameterMm=18.,depthMm=6.,expectedRemovedVolumeMm3=math.pi*81*6)
            for station,offset in holes]
    node=dict(id="longangle",structureType="ProfileExtrusion",material="steel",
              placement=dict(mode="world",origin=origin.tolist()),
              profileExtrusion=dict(profile=profile,profileBulges=[0,0,beta,0,-beta,0,beta,0,0],
               axisX=Q[:,0].tolist(),axisY=Q[:,1].tolist(),direction=Q[:,2].tolist(),
               lengthMm=L,role="brace",transverseBores=bores))
    return node

class ExplicitRigidLocalGuardsTests(unittest.TestCase):
    def test_long_stock_middle_bore_on_rotated_seam_retains_true_holes(self):
        # Reproduce the troublesome oblique long-member seam at a finite
        # translation; exact same profile, not a simplified rectangular leaf.
        norm=np.array([0.,-math.sin(math.radians(10)),math.cos(math.radians(10))])
        axis=np.array([.908501398443411,.41153324856664936,.07256441518090345])
        Q=np.column_stack((np.cross(norm,axis),norm,axis))
        origin=np.array([143.8657778540369,415.048964937004,6078.2614638929435])
        a=build(validate(long_angle())).parts[0].solid
        b=build(validate(long_angle(Q,origin))).parts[0].solid
        self.assertEqual(a.genus(),5);self.assertEqual(b.genus(),5)
        self.assertEqual(len(a.decompose()),1);self.assertEqual(len(b.decompose()),1)
        area=75*6*2-6*6+(1-math.pi/4)*(8*8-2*5*5)
        analytic=area*6324.37-5*math.pi*81*6
        self.assertLess(abs(a.volume()-analytic),15)
        self.assertLess(abs(b.volume()-a.volume()),.01)
        # Compare actual transformed solid to its world-space counterpart.
        mapped=checked(a.transform(np.column_stack((Q,origin))),"transformed original")
        self.assertLess(np.max(abs(np.array(mapped.bounding_box())-np.array(b.bounding_box()))),.001)

    def test_clip_bores_follow_rigid_world_frame(self):
        theta=math.radians(37);Q=np.array([[math.cos(theta),0,math.sin(theta)],[0,1,0],[-math.sin(theta),0,math.cos(theta)]])
        origin=np.array([8000.,-3000.,5600.]); n=long_angle(Q,origin)
        p=n["profileExtrusion"]
        # Trim at z=10 (all existing bores unaffected). A truly intersecting
        # guard with the new stock end MUST still fail.
        p["clipPlanes"]=[dict(point=(origin+Q@np.array([0.,0.,10.])).tolist(),normal=Q[:,2].tolist())]
        baseline=build(validate(long_angle())).parts[0].solid
        valid=build(validate(n)).parts[0].solid
        area=75*6*2-6*6+(1-math.pi/4)*(8*8-2*5*5)
        self.assertLess(abs(baseline.volume()-valid.volume()-10*area),.05)
        p["transverseBores"][0]["center"]=(origin+Q@np.array([40.,3.,15.])).tolist()
        with self.assertRaises(ValueError):build(validate(n))
