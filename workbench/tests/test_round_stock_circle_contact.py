import unittest
import numpy as np
from workbench.geometry import member,section,poly,transformed,vec
from workbench.dsl import _hole_cross

class RoundStockCircleContactTests(unittest.TestCase):
    def test_equal_nominal_round_stock_and_plate_hole(self):
        # Independent generic D20 plug-weld through a 10mm leaf, not any source drawing.
        a,b=vec((0,0,0)),vec((10,0,0))
        rod=member(section("D20"),a,b)
        face=poly([(-40,-50),(40,-50),(40,50),(-40,50)])-_hole_cross((0,0,20))
        plate=transformed(face.extrude(10),a,(0,1,0),(0,0,1),(1,0,0))
        self.assertAlmostEqual((rod^plate).volume(),0,8)
        for axis in ((0,1,0),(0,0,1)):
            values=[(rod.translate(tuple(np.array(axis)*e))^plate).volume()/e for e in (.02,.01)]
            self.assertAlmostEqual(values[0],200,delta=.01)
            self.assertAlmostEqual(values[1],200,delta=.01)
            self.assertLess(abs(values[0]-values[1]),.005)
