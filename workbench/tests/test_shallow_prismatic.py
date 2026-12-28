import unittest,math
import numpy as np
from workbench.geometry import Section,member_with_end_cuts,member_profile_support,profile,vec,frame,transformed
class ShallowPrismaticTests(unittest.TestCase):
    def test_real_stock_plane_faces_and_no_allowance_left(self):
        sec=Section("Box","RectTube",200,300,16,16)
        for direction in [(6000,0,12),(6000,0,-12),(0,0,6000)]:
            for cuts in [(0,math.degrees(math.atan(.002)),0,-math.degrees(math.atan(.002))),
                         (0,math.degrees(math.atan(.002)),0,0)]:
                start=np.array((0.,0.,0.));end=np.array(direction,dtype=float)
                x,y,z=frame(start,end);l=np.linalg.norm(end-start)
                actual=member_with_end_cuts(sec,start,end,*cuts)
                blank=profile(sec).extrude(l)
                shift=[]
                for i in range(2):
                    yaw,pitch=map(lambda q:math.tan(math.radians(q)),cuts[2*i:2*i+2])
                    lo,hi=member_profile_support(sec,pitch,yaw);shift.append(hi)
                    if yaw or pitch:
                        norm=np.array([pitch,yaw,1 if i==0 else -1])
                        blank=blank.trim_by_plane(norm.tolist(),(hi if i==0 else -(l-hi))/np.linalg.norm(norm))
                blank=transformed(blank,start,x,y,z)
                self.assertAlmostEqual(actual.volume(),profile(sec).area()*(l-sum(shift)),delta=.1)
                self.assertLess((actual-blank).volume(),.001);self.assertLess((blank-actual).volume(),.001)
                self.assertEqual(len(actual.decompose()),1)
    def test_reject_unverified_and_degenerate(self):
        for sec,a in [(Section("L","Angle",100,100,8,8),.11459),(Section("R","RectTube",200,300,16,16),.00000001)]:
            with self.assertRaises(ValueError):member_with_end_cuts(sec,vec((0,0,0)),vec((6000,0,0)),0,a,0,0)
