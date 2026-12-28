import json, math, tempfile, unittest
from pathlib import Path
from unittest.mock import patch
from dataclasses import replace
import numpy as np
from manifold3d import Error
from workbench import geometry as g, dsl, engine
from workbench.rounded_tube import properties,sample,support

def nominal():
    return g.Section("TEST_EN10219_RHS100x50x5","RectTube",100,50,5,5,OuterCornerRadiusMm=10,InnerCornerRadiusMm=5)

class RoundedTubeTests(unittest.TestCase):
    def test_source_nominal_actual_stock_and_compound_miters(self):
        s=nominal();a,p=properties(s);expected=1400-(4-math.pi)*75
        self.assertAlmostEqual(a,expected,9)
        self.assertEqual(round(a*.00785,1),10.5)
        self.assertEqual(round(p/1000,3),.283)
        ring=g.profile(s);stock=ring.extrude(1000)
        self.assertLess(abs(stock.volume()/1000-a),.04)
        self.assertEqual(stock.bounding_box(),(-50,-25,0,50,25,1000))
        max_support=.6*40+.4*15+10*math.sqrt(.52)
        self.assertAlmostEqual(g.member_profile_support(s,.6,.4)[1],max_support,9)
        self.assertLess(max_support,40)
        angles=(20,10,-15,8)
        cut=g.member_with_end_cuts(s,(0,0,0),(0,0,1000),*angles,preferred=(1,0,0))
        shifts=[support(s,math.tan(math.radians(p)),math.tan(math.radians(y))) for y,p in (angles[:2],angles[2:])]
        # Symmetric section: integrating linear plane heights exactly yields area*(L-sum plane shifts)
        self.assertEqual(cut.status(),Error.NoError)
        self.assertLess(abs(cut.volume()-ring.area()*(1000-sum(shifts))),.05)
        verts=cut.to_mesh64().vert_properties[:,:3]
        for i,(yaw,pitch) in enumerate((angles[:2],angles[2:])):
            qx,qy=math.tan(math.radians(pitch)),math.tan(math.radians(yaw))
            signed=verts[:,0]*qx+verts[:,1]*qy+(verts[:,2] if i==0 else -verts[:,2])
            self.assertLess(abs(float(np.min(signed))-(shifts[i] if i==0 else -1000+shifts[i])),.0001)

    def test_explicit_catalogue_real_dsl(self):
        project=Path(__file__).resolve().parents[2]
        original=g.ROOT
        with tempfile.TemporaryDirectory() as td:
            folder=Path(td);data=(original/'sections.csv').read_text(encoding='utf-8-sig')
            row="TEST_EN10219_RHS100x50x5,RectTube,100,50,5,5,0,0,0,0,13.4,10.5,.283,Manual,0,0,0,0,10,5"
            (folder/'sections.csv').write_text(data.rstrip()+"\n"+row+"\n",encoding='utf-8-sig')
            with patch.object(g,'ROOT',folder):
                g.sections.cache_clear()
                try:
                    s=g.section(nominal().Name)
                    self.assertEqual(s.OuterCornerRadiusMm,10)
                    n={"id":"Stock_A","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[0,0,0],"rotationDeg":0},"geometry":{"span":1000},"sections":{"columnSection":s.Name},"decomposeToMembers":False,"options":{"baseType":"None"}}
                    n2=json.loads(json.dumps(n));n2['id']='Stock_B';n2['placement']['origin'][0]=1000
                    doc={"dslVersion":"1.0.0","structures":[n,n2]}
                    path=folder/'stock.dsl.json';path.write_text(json.dumps(doc))
                    model=dsl.build_file(path);report=engine.inspect_model(model,overlap_tol=.001)
                    self.assertEqual((report['part_count'],report['valid_count'],report['interference_count']),(2,2,0))
                    self.assertFalse(engine.inspect_expected_connections(model,[['Stock_A','Stock_B']])['unconnected_pairs'])
                    a,b=[p.solid for p in model.parts]
                    area=(a.translate((.5,0,0))^b).volume()/.5
                    self.assertLess(abs(area-g.profile(s).area()),.005)
                finally:g.sections.cache_clear()

    def test_reject_unknown_or_inconsistent_radius(self):
        s=nominal()
        for bad in [replace(s,InnerCornerRadiusMm=0),replace(s,InnerCornerRadiusMm=4),replace(s,Tf=4),replace(s,Shape="Channel")]:
            with self.assertRaises(ValueError):g.profile(bad)
        self.assertEqual(g.profile(replace(s,OuterCornerRadiusMm=0,InnerCornerRadiusMm=0)).area(),1400)
