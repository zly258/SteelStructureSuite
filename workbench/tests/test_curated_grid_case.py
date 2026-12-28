"""Regression against the published FHWA 619 engineering drawing dimensions."""
import unittest
from pathlib import Path
import numpy as np
from workbench import dsl,engine

ROOT=Path(__file__).resolve().parents[2]
FILE=ROOT/'workbench/tests/fixtures/archived_cases/industrial_grids/Welded_Steel_Grid_Dual_Units.dsl.json'

class FhwaGridCase(unittest.TestCase):
    def test_source_count_stock_contact_and_module_clearances(self):
        doc=dsl.read(FILE)
        self.assertEqual(doc['validationPolicy'],dsl.STRICT)
        records=doc['structures']
        self.assertEqual(35,len(records))
        for prefix,n,width in [('A',4,71.25),('B',5,95.25)]:
            beams=[r for r in records if r['id'].startswith(prefix+'_W_')]
            rails=[r for r in records if r['id'].startswith(prefix+'_R_')]
            self.assertEqual(n,len(beams));self.assertEqual(13,len(rails))
            self.assertTrue(all(r['sections']['columnSection']=='W8x18' and
                                abs(r['geometry']['span']-77*25.4)<1e-8 for r in beams))
            self.assertTrue(all(r['sections']['columnSection']=='HSS3x3x3/16' and
                                abs(r['geometry']['span']-width*25.4)<1e-8 for r in rails))
        m=dsl.build_file(FILE);r=engine.inspect_model(m,overlap_tol=.001)
        self.assertEqual(35,r['part_count']);self.assertEqual(35,r['valid_count'])
        self.assertEqual(0,r['interference_count'])
        dims=np.array(r['bounds_mm'][3:])-np.array(r['bounds_mm'][:3])
        np.testing.assert_allclose(dims,[167.25*25.4,77*25.4,11.14*25.4],atol=1e-5,rtol=0)
        pairs=[[f'{prefix}_R_{i:02}',f'{prefix}_W_{j:02}']
            for prefix,n in [('A',4),('B',5)] for i in range(1,14) for j in range(1,n+1)]
        qr=engine.inspect_expected_connections(m,pairs,tolerance_mm=.05)
        self.assertEqual(len(qr['expected_pairs']),117)
        self.assertFalse(qr['isolated_aabb_parts']);self.assertFalse(qr['unconnected_pairs'])
        byid={q.id.split('/')[0]:q for q in m.parts}
        self.assertAlmostEqual(byid['A_R_01'].solid.min_gap(byid['B_R_01'].solid,25),.75*25.4,places=5)
        for prefix in ['A','B']:
            for i in range(1,13):
                self.assertAlmostEqual(byid[f'{prefix}_R_{i:02}'].solid.min_gap(byid[f'{prefix}_R_{i+1:02}'].solid,100),3*25.4,places=5)
        self.assertTrue(FILE.with_name(FILE.name.replace('.dsl.json','.png')).is_file())

if __name__=='__main__':unittest.main()
