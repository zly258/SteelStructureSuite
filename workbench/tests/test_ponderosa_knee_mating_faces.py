"""Reference half-section C-C: both knee-angle leaves face the absent central plate."""
import json,tempfile,unittest
from pathlib import Path
import numpy as np
from manifold3d import CrossSection
from workbench.dsl import build_file
from workbench.engine import inspect_expected_connections
from workbench.geometry import section

ROOT=Path(__file__).resolve().parents[2]
CASE=ROOT/'dsl/bridge_steel/Ponderosa_USFS_R16001_nominal_primary_steel.dsl.json'

def knee_width(part,eps):
    # True section cut normal to the member centerline at mid-stock, in a
    # frame whose first axis is longitudinal bridge X (normal to gusset gap).
    a=np.asarray(part.start);b=np.asarray(part.end);axis=(b-a)/np.linalg.norm(b-a)
    n=np.array([1.,0.,0.]);v=np.cross(axis,n);v/=np.linalg.norm(v)
    origin=(a+b)/2;origin[0]=round(origin[0]/5638.8)*5638.8
    frame=np.array([n,v,axis]);profile=part.solid.transform(np.column_stack((frame,-frame@origin))).slice(0.)
    points=np.concatenate(profile.to_polygons());lo=points.min(axis=0);hi=points.max(axis=0)
    face=lo[0] if lo[0]>=0 else hi[0];u=face if face>=0 else face-eps
    region=CrossSection([(u,lo[1]-1),(u+eps,lo[1]-1),(u+eps,hi[1]+1),(u,hi[1]+1)])
    return (profile^region).area()/eps,float(face)

class PonderosaKneeMatingFace(unittest.TestCase):
    def test_all_real_knee_leaves_face_gap_and_exact_north_mirror(self):
        doc=json.loads(CASE.read_bytes());m=build_file(CASE);by={p.id.split('/')[0]:p for p in m.parts}
        knees=[n for n in doc['structures'] if '_IK_' in n['id']];self.assertEqual(24,len(knees))
        for n in knees:
            with self.subTest(member=n['id']):
                p=by[n['id']];sec=section(n['sections']['columnSection']);self.assertEqual(sec.H,88.9)
                for eps in (.02,.10):
                    width,face=knee_width(p,eps);self.assertAlmostEqual(sec.H,width,places=5);self.assertAlmostEqual(abs(face),7.9375/2,places=6)
                if n['id'].startswith('N_'):
                    reflected=by['S'+n['id'][1:]].solid.mirror((0,1,0))
                    self.assertLess((p.solid-reflected).volume()+(reflected-p.solid).volume(),.001)
        # Negative case: original 12 north-side toe-only section orientations
        # and corresponding local end cut angles still passed gap-only checks.
        for n in knees:
            if not n['id'].startswith('N_'):continue
            o=n['options'];o['sectionRollDeg']=-90 if n['id'].endswith('_1') else 90
            o['startCutYawDeg']=o.pop('startCutPitchDeg');o['endCutYawDeg']=o.pop('endCutPitchDeg')
        with tempfile.TemporaryDirectory() as td:
            f=Path(td)/'old_wrong.dsl.json';f.write_text(json.dumps(doc));bad=build_file(f)
        self.assertFalse(inspect_expected_connections(bad,doc['metadata']['expectedConnections'])['unconnected_pairs'])
        by={p.id.split('/')[0]:p for p in bad.parts}
        for n in knees:
            if not n['id'].startswith('N_'):continue
            width,_=knee_width(by[n['id']],.05);self.assertAlmostEqual(7.9375,width,places=5)
