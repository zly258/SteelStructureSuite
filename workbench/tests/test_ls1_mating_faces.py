"""Independent source-angle mating-face regression (not only gap or volume)."""
import json,tempfile,unittest
from pathlib import Path
import numpy as np
from manifold3d import Manifold
from workbench.dsl import build_file
from workbench.engine import inspect_expected_connections
from workbench.geometry import section

ROOT=Path(__file__).resolve().parents[2]
CASE=ROOT/'workbench/tests/fixtures/archived_cases/industrial_trusses/Longitudinal_DoubleAngle_Truss.dsl.json'

def mating_width(solid,a,b,eps):
    # The inner face of every LS1 independent angle lies on the same central
    # plate plane. A thin actual solid layer parallel to that face measures
    # area, not simply distance. Dividing by thickness and actual 3D stock
    # length yields the mating face width. Both chord and diagonal handled.
    lo=np.asarray(solid.bounding_box()[:3]);hi=np.asarray(solid.bounding_box()[3:])
    inward=lo[1] if (lo[1]+hi[1])>0 else hi[1]-eps
    slab=Manifold.cube((hi[0]-lo[0]+2,eps,hi[2]-lo[2]+2)).translate((lo[0]-1,inward,lo[2]-1))
    hit=solid^slab;length=float(np.linalg.norm(np.asarray(b)-np.asarray(a)))
    return (0. if hit.is_empty() else hit.volume())/eps/length

class LS1SourceAngleMatingFaces(unittest.TestCase):
    def test_source_angle_long_leg_contacts_plate_not_toe(self):
        doc=json.loads(CASE.read_bytes());model=build_file(CASE)
        by={p.id.split('/')[0]:p for p in model.parts};angles=[n for n in doc['structures'] if n['structureType']=='LinearSteelMember']
        self.assertEqual(12,len(angles))
        for n in angles:
            with self.subTest(member=n['id']):
                p=by[n['id']];sec=section(n['sections']['columnSection'])
                self.assertAlmostEqual(sec.H,mating_width(p.solid,p.start,p.end,.02),places=4)
                self.assertAlmostEqual(sec.H,mating_width(p.solid,p.start,p.end,.10),places=4)
        contacts=inspect_expected_connections(model,doc['metadata']['expectedConnections']);self.assertEqual(26,len(contacts['expected_pairs']));self.assertFalse(contacts['unconnected_pairs'])
        # Known wrong geometry still passes the old gap-only criterion but must
        # fail the full long-leg mating width for all 12 members. Shape, size,
        # roll, axial length, and all other placement coordinates unchanged.
        for n in angles:n['placement']['origin'][1]*=-1
        with tempfile.TemporaryDirectory() as td:
            p=Path(td)/'toe_only.dsl.json';p.write_text(json.dumps(doc),encoding='utf-8');wrong=build_file(p)
        wrong_contacts=inspect_expected_connections(wrong,doc['metadata']['expectedConnections']);self.assertFalse(wrong_contacts['unconnected_pairs'])
        by={p.id.split('/')[0]:p for p in wrong.parts}
        for n in angles:
            with self.subTest(previous_wrong_member=n['id']):
                p=by[n['id']];sec=section(n['sections']['columnSection'])
                width=mating_width(p.solid,p.start,p.end,.05)
                self.assertAlmostEqual(sec.Tw,width,places=4)
                self.assertGreater(sec.H-width,50.)
