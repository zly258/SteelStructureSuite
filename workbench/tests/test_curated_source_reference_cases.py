"""Real source dimensions, independent geometry, and explicit nominal interface reviews."""
import hashlib,json,unittest
from pathlib import Path
from workbench.dsl import build_file
from workbench.engine import inspect_model,inspect_expected_connections

ROOT=Path(__file__).resolve().parents[2]
CASES=[
 ("industrial_access/Vertical_Access_Ladder_16Parts","vertical-access-ladder-16-parts",16,0),
 ("industrial_frames/Welded_Equipment_Frame_58Parts","welded-equipment-frame-58-parts",58,2),
 ("industrial_access/Caged_Access_Ladder_51Parts","caged-access-ladder-51-parts",51,2),
 ("bridge_steel/Parker_Pony_Truss_Primary_Steel","parker-pony-truss-primary-steel",147,0),
 ("industrial_trusses/Longitudinal_DoubleAngle_Truss","longitudinal-double-angle-truss",17,0)]
class CuratedReferences(unittest.TestCase):
    def test_short_vertical_stock_is_not_silently_enlarged(self):
        from workbench.dsl import build_preview
        from workbench.engine import catalog
        for height in (1.,14.3966,19.05,250.):
            p=dict(catalog()["SteelColumn"]["params"])
            p.update(Height=height,ColumnSection="D16",BaseType="None")
            part=build_preview("SteelColumn",p).parts[0]
            bounds=part.solid.bounding_box()
            self.assertAlmostEqual(height,bounds[5]-bounds[2],places=7)
        p["Height"]=.5
        with self.assertRaises(ValueError):build_preview("SteelColumn",p)

    def test_independent_source_geometry(self):
        for path,case,count,review in CASES:
            with self.subTest(case=case):
                f=ROOT/"dsl"/(path+".dsl.json")
                if not f.is_file(): f=ROOT/"workbench/tests/fixtures/archived_cases"/(path+".dsl.json")
                raw=f.read_bytes();doc=json.loads(raw)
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
                self.assertEqual(review,len(doc["metadata"].get("reviewInterfaces",[])))
                for rr in doc["metadata"].get("reviewInterfaces",[]):
                    byid={p.id.split('/')[0]:p for p in m.parts}
                    self.assertAlmostEqual(rr["measuredGapMm"],byid[rr["a"]].solid.min_gap(byid[rr["b"]].solid,5),places=5)
                self.assertTrue(f.with_name(f.name.replace(".dsl.json",".png")).is_file())
                if case=="caged-access-ladder-51-parts":
                    # Independent analytic line-circle miter intersections and
                    # Green-theorem arc area from the drawing's source inputs.
                    # Native CAD uses exact arcs, Manifold is a mesh QA preview.
                    expected={
                        "p151_1":(692865.8973169264,(-412.75,-26.956582238361,2184.4,412.75,762.0,2235.2)),
                        "p152_2":(628341.7470915898,(-361.95,-27.721052007175,3167.0625,361.95,711.2,3217.8625)),
                        "p152_3":(628341.7470915898,(-361.95,-27.721052007175,4149.725,361.95,711.2,4200.525)),
                        "p152_4":(628341.7470915898,(-361.95,-27.721052007175,5030.7875,361.95,711.2,5081.5875)),
                        "p148":(449108.10367078776,(-361.95,-26.927302007226,6286.5,419.1,711.2,6337.3)),
                    }
                    for part in m.parts:
                        key=part.id.split('/')[0]
                        if key not in expected:continue
                        volume,bounds=expected.pop(key)
                        self.assertAlmostEqual(part.solid.volume(),volume,delta=volume*.00005)
                        for actual,target in zip(part.solid.bounding_box(),bounds):
                            self.assertAlmostEqual(actual,target,delta=.05)
                    self.assertFalse(expected)
                if case=="parker-pony-truss-primary-steel":
                    self.assertEqual(306,len(connections["expected_pairs"]))
                    self.assertEqual(1,len(qa["referenceContactGraph"]["connected_components"]))
                    self.assertAlmostEqual(r["bounds_mm"][4]-r["bounds_mm"][1],6654.8,places=5)
