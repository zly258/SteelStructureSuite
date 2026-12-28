"""Actual Manifold geometry tests for L2001 / 16 fixed-topology parts."""
import json
import unittest
from pathlib import Path
from workbench import assembly_parameters as ap, dsl, engine

class LadderParametricTests(unittest.TestCase):
    def test_original_and_variants(self):
        p=Path(__file__).resolve().parents[2]/"dsl/industrial_access/Industrial_Access_Ladder_L2001.dsl.json"
        source=p.read_bytes()
        baseline=json.loads(source)
        derived=ap.materialize(p)
        # All explicit as-drawn geometry, source joints, tags and options unchanged.
        self.assertEqual(baseline["structures"],derived["structures"])
        self.assertEqual(dsl.load(p)[0],dsl.PARAMETRIC_ASSEMBLY_KEY)
        recipe=ap._parse(ap.sidecar_path(p).read_text())
        self.assertEqual(recipe["contacts"],baseline["metadata"]["expectedConnections"])
        variants=[
            (None,490,300,30,200,2000),
            ({"ClearWidth":"560","RungPitch":"280","RungSection":"D32","LowerMountCenter":"250","UpperMountCenter":"1950"},560,280,32,250,1950),
            ({"ClearWidth":"420","RungPitch":"260","RungSection":"D25"},420,260,25,200,2000),
            ({"ClearWidth":"650","RungPitch":"300","RungSection":"D28","LowerMountCenter":"300","UpperMountCenter":"2050"},650,300,28,300,2050),
            ({"RungSection":"D32"},490,300,32,200,2000)
        ]
        for values,width,pitch,diameter,lower,upper in variants:
            with self.subTest(values=values):
                doc=ap.materialize(p,values);nodes={s["id"]:s for s in doc["structures"]}
                for i in range(1,9):
                    rung=nodes[f"lm2002_{i:02}"]
                    self.assertEqual(rung["sections"]["columnSection"],f"D{diameter}")
                    self.assertEqual(rung["geometry"]["span"],width)
                    self.assertEqual(rung["placement"]["origin"],[-width/2,0,50+(i-1)*pitch])
                for side,sign in (("R",1),("L",-1)):
                    for suffix,center in (("200",lower),("2000",upper)):
                        self.assertEqual(nodes[f"plm2031_{side}_{suffix}"]["placement"]["origin"],[sign*(width/2+30),-130,center-50])
                model=dsl.build_file(p,values)
                report=engine.inspect_model(model,overlap_tol=0.001)
                self.assertEqual((report["part_count"],report["valid_count"],report["interference_count"]),(16,16,0))
                self.assertAlmostEqual(report["bounds_mm"][3]-report["bounds_mm"][0],width+240)
                self.assertAlmostEqual(report["bounds_mm"][5]-report["bounds_mm"][2],3292)
                contacts=engine.inspect_expected_connections(model,recipe["contacts"])
                self.assertEqual(len(contacts["expected_pairs"]),22)
                self.assertFalse(contacts["unconnected_pairs"])
                self.assertFalse(contacts["isolated_aabb_parts"])
        self.assertEqual(p.read_bytes(),source)
        for bad in ({"ClearWidth":"700"},{"RungPitch":"310"},{"RungSection":"SHS80x80x4"},{"LowerMountCenter":"400"}):
            with self.assertRaises(ValueError):ap.materialize(p,bad)
