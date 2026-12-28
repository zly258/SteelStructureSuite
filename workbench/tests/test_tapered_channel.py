import math, unittest, tempfile, json
from pathlib import Path
from dataclasses import replace
import numpy as np
from manifold3d import Manifold,Error
from workbench.geometry import section, profile, member, member_with_end_cuts, member_profile_support
from workbench.tapered_channel import properties,edges
from workbench import dsl,engine
from workbench.machining import face_data

class TaperedChannels(unittest.TestCase):
    def test_analytic_catalogue_and_stock(self):
        for name,area,mass in [('ISMC125',1669.8614658646088,13.1),('ISMC150',2133.9450981545815,16.8)]:
            s=section(name);a,p=properties(s)
            self.assertAlmostEqual(a,area,7)
            self.assertLess(abs(a*.00785-mass),.06)
            es=edges(s);arcs=[e for e in es if e[3]]
            self.assertEqual(4,len(arcs))
            for start,end,center,r,sweep in arcs:
                self.assertAlmostEqual(r,np.linalg.norm(start-center),8)
                self.assertAlmostEqual(r,np.linalg.norm(end-center),8)
                self.assertAlmostEqual(abs(math.degrees(sweep)),84,8)
            m=profile(s).extrude(1000);self.assertEqual(m.status(),Error.NoError)
            self.assertLess(abs(m.volume()/1000-area),.02)
            self.assertEqual(m.bounding_box(),(-s.H/2,-s.B/2,0,s.H/2,s.B/2,1000))
            lo,hi=member_profile_support(s,.6,-.4);self.assertAlmostEqual(hi,(.6*s.H+.4*s.B)/2,6)
            self.assertAlmostEqual(lo,-hi,6)
            # Two mitered ends, exact outer-face supporting extremes and nonzero solid.
            cut=member_with_end_cuts(s,(0,0,0),(0,0,1000),20,10,-15,5,preferred=(1,0,0))
            self.assertEqual(cut.status(),Error.NoError);self.assertGreater(cut.volume(),area*800)
            self.assertLess(cut.volume(),m.volume())
            with self.assertRaises(ValueError):face_data(s,"FlangeTop")
    def test_actual_dsl_entry_contact_and_width(self):
        root=Path(__file__).resolve().parents[2];doc=json.loads((root/'workbench/tests/fixtures/archived_cases/industrial_frames/Welded_Equipment_Frame_58Parts.dsl.json').read_text())
        n=doc['structures'][0]
        n.update(id='A',tag='A',placement={'mode':'world','origin':[0,0,0],'rotationDeg':0},geometry={'span':1000},sections={'columnSection':'ISMC125'},options={'baseType':'None','endPointOffsetZ':0})
        other=json.loads(json.dumps(n));other.update(id='B',tag='B');other['placement']['origin']=[1000,0,0]
        doc['structures']=[n,other];doc.pop('connections',None);doc['metadata']={'projectName':'Independent geometry test','displayName':'Independent geometry test','units':{'length':'mm','angle':'deg','force':'kN','moment':'kN*m'}}
        with tempfile.TemporaryDirectory() as td:
            target=Path(td)/'specimen.dsl.json';target.write_text(json.dumps(doc))
            model=dsl.build_file(target);report=engine.inspect_model(model,overlap_tol=.001)
            self.assertEqual((report['part_count'],report['valid_count'],report['interference_count']),(2,2,0))
            pairs=engine.inspect_expected_connections(model,[['A','B']]);self.assertFalse(pairs['unconnected_pairs'])
            a,b=(p.solid for p in model.parts)
            eps=.02
            # Each of the two physical ends contacts over the entire true curved profile.
            for solid,shift in ((a,1000,),(b,1000-eps)):
                moved=solid.translate((eps if shift==1000 else -eps,0,0))
                overlap=moved^(b if shift==1000 else a)
                self.assertLess(abs(overlap.volume()/eps-profile(section("ISMC125")).area()),.005)
    def test_invalid_not_legacy(self):
        s=section('ISMC125')
        for bad in (replace(s,ToeRadiusMm=0),replace(s,ToeRadiusMm=100),replace(s,Shape='HBeam')):
            with self.assertRaises(ValueError):profile(bad)
