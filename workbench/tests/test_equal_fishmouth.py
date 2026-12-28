import unittest,math
import numpy as np
from workbench import machining
from workbench.geometry import Section,member,frame,vec,circle,transformed,circular_stock_segments
class EqualPipeFishmouthTests(unittest.TestCase):
    def test_real_equal_od_centered_perpendicular_ends(self):
        sec=Section('P','PipeTube',48.3,48.3,5,5)
        a,b=vec((0,0,550)),vec((900,0,550))
        stock=member(sec,a,b);length=900
        # branch H is global Z; two actual centered vertical host axes
        fs=machining.plan("F,Start,48.3,0,0,0,1,0,0;F,End,48.3,0,0,900,1,0,0",sec,length)
        q=machining.apply(stock,fs,a,b)
        self.assertEqual(len(q.decompose()),1)
        self.assertAlmostEqual(stock.volume()-q.volume(),sum(f.volume for f in fs),delta=sum(f.volume for f in fs)*.004)
        for xx in (0,900):
            h1,h2=vec((xx,0,0)),vec((xx,0,1000));host=member(sec,h1,h2)
            self.assertLess((q^host).volume(),.001)
            x,y,z=frame(h1,h2);r=24.15;n=circular_stock_segments(r)
            areas=[]
            for eps in (.02,.01):
                rim=circle(r+eps,n)-circle(r,n);probe=transformed(rim.extrude(1000),h1,x,y,z)
                areas.append((q^probe).volume()/eps)
            self.assertGreater(min(areas),100)
            self.assertAlmostEqual(areas[0],areas[1],delta=max(areas)*.035)
            print('equal-OD contact areas',areas,flush=True)
    def test_reject_offset_oblique_or_small_host(self):
        sec=Section('P','PipeTube',48.3,48.3,5,5)
        for raw in ("F,Start,48.3,0,0.01,0,1,0,0","F,Start,48.3,0,0,0,1,0,.01","F,Start,48.29,0,0,0,1,0,0"):
            with self.assertRaises(ValueError):machining.plan(raw,sec,900)
