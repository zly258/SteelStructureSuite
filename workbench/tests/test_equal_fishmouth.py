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
    def test_reject_offset_parallel_or_small_host(self):
        sec=Section('P','PipeTube',48.3,48.3,5,5)
        for raw in ("F,Start,48.3,0,0.01,0,1,0,0","F,Start,48.3,0,0,0,.01,0,1","F,Start,48.29,0,0,0,1,0,0"):
            with self.assertRaises(ValueError):machining.plan(raw,sec,900)

    def test_centered_oblique_opposite_miter_actual_contact(self):
        from workbench.geometry import member_with_end_cuts,unit
        sec=Section('P','PipeTube',42.4,42.4,3.2,3.2)
        a,b=vec((0,0,0)),vec((0,0,500));x,y,z=frame(a,b)
        d=unit(np.array([230.,0.,200.]));direction=x*d[0]+y*d[1]+z*d[2]
        text='F,End,42.4,0,0,500,230,0,200';cut=(0,41,0,0)
        stock=member_with_end_cuts(sec,a,b,*cut);fs=machining.plan(text,sec,500,cut);q=machining.apply(stock,fs,a,b)
        self.assertAlmostEqual(fs[0].volume,7963.946057283393,6)
        self.assertAlmostEqual(stock.volume()-q.volume(),fs[0].volume,delta=fs[0].volume*.004)
        h1,h2=b-direction*300,b+direction*300;host=member(sec,h1,h2)
        self.assertLess((q^host).volume(),.001);self.assertEqual(len(q.decompose()),1)
        xx,yy,zz=frame(h1,h2);n=circular_stock_segments(21.2)
        areas=[(q^transformed((circle(21.2+e,n)-circle(21.2,n)).extrude(600),h1,xx,yy,zz)).volume()/e for e in (.02,.01)]
        self.assertGreater(min(areas),100);self.assertAlmostEqual(*areas,delta=max(areas)*.035)
        for bad,l,c in [(text,500,(0,0,0,41)),(text,100,cut),(text+';F,Start,42.4,0,0,0,230,0,200',500,cut)]:
            with self.assertRaises(ValueError):machining.plan(bad,sec,l,c)
        print('equal oblique true contact',areas,flush=True)
