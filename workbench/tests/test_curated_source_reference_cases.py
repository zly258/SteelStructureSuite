"""Real source dimensions, independent geometry, and explicit nominal interface reviews."""
import hashlib,json,unittest
from pathlib import Path
from workbench.dsl import build_file
from workbench.engine import inspect_model,inspect_expected_connections

ROOT=Path(__file__).resolve().parents[2]
CASES=[
 ("industrial_access/Industrial_Access_Ladder_L2001","industrial-access-l2001",16,0),
 ("industrial_frames/Welded_Equipment_Frame_FR531","welded-equipment-frame-fr531",58,2),
 ("industrial_access/Caged_Access_Ladder_149A","caged-access-ladder-149a",51,2),
 ("bridge_steel/Ponderosa_USFS_R16001_nominal_primary_steel","Ponderosa-R16001",147,0)]
class CuratedReferences(unittest.TestCase):
    def test_independent_source_geometry(self):
        for path,case,count,review in CASES:
            with self.subTest(case=case):
                f=ROOT/"dsl"/(path+".dsl.json");raw=f.read_bytes();doc=json.loads(raw)
                self.assertIn("geometry-reference",doc["metadata"]["tags"])
                self.assertFalse(any("engineering" in n for n in doc["structures"]))
                m=build_file(f);r=inspect_model(m,overlap_tol=.001)
                self.assertEqual(count,r["part_count"]);self.assertEqual(count,r["valid_count"])
                self.assertEqual(0,r["interference_count"]);self.assertEqual(0,r["unverified_pairs"])
                qa=json.loads((ROOT/"docs/dsl-cases"/case/"geometry_QA.json").read_text())
                self.assertEqual(hashlib.sha256(raw).hexdigest(),qa["dsl_validation"]["source_sha256"])
                connections=inspect_expected_connections(m,doc["metadata"]["expectedConnections"])
                self.assertEqual(review,len(connections["unconnected_pairs"]))
                self.assertFalse(connections["isolated_aabb_parts"])
                self.assertEqual(review,len(doc["metadata"]["reviewInterfaces"]))
                for rr in doc["metadata"]["reviewInterfaces"]:
                    byid={p.id.split('/')[0]:p for p in m.parts}
                    self.assertAlmostEqual(rr["measuredGapMm"],byid[rr["a"]].solid.min_gap(byid[rr["b"]].solid,5),places=5)
                self.assertTrue(f.with_name(f.name.replace(".dsl.json",".png")).is_file())
                if case=="Ponderosa-R16001":
                    self.assertEqual(306,len(connections["expected_pairs"]))
                    self.assertEqual(1,len(qa["referenceContactGraph"]["connected_components"]))
                    self.assertAlmostEqual(r["bounds_mm"][4]-r["bounds_mm"][1],6654.8,places=5)
