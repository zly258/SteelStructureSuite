import json
import tempfile
import unittest
from pathlib import Path
from workbench import dsl, assembly_parameters as ap, engine

class ParametricAssemblyTests(unittest.TestCase):
    def test_defaults_and_edited_fhwa_actual_manifold_geometry(self):
        path=next((Path(__file__).resolve().parents[2]/"dsl/industrial_grids").glob("FHWA*.dsl.json"))
        source=path.read_bytes()
        data=ap.materialize(path)
        self.assertEqual(dsl.load(path)[0],dsl.PARAMETRIC_ASSEMBLY_KEY)
        for a,b in zip(json.loads(source)["structures"],data["structures"]):
            self.assertEqual(a["id"],b["id"])
            self.assertEqual(a["tag"],b["tag"])
            self.assertAlmostEqual(a["geometry"]["span"],b["geometry"]["span"],places=7)
            self.assertEqual(a["sections"],b["sections"])
            for x,y in zip(a["placement"]["origin"],b["placement"]["origin"]):self.assertAlmostEqual(x,y,places=7)
        pairs=[[f"{mod}_W_{i:02}",f"{mod}_R_{j:02}"] for mod,n in (("A",4),("B",5)) for i in range(1,n+1) for j in range(1,14)]
        edit={"AWidth":"2100","BWidth":"2700","BeamLength":"2200","BeamSection":"HN300x150x6.5x9","RailSection":"SHS80x80x5"}
        for overrides in (None,edit,{"AWidth":"1600","BWidth":"2200","BeamLength":"1900","RailSection":"SHS80x80x5"},{"AWidth":"2400","BWidth":"3000","BeamLength":"2600","BeamSection":"HN300x150x6.5x9"}):
            m=dsl.build_file(path,overrides)
            report=engine.inspect_model(m,overlap_tol=0.001)
            self.assertEqual((report["part_count"],report["valid_count"],report["interference_count"]),(35,35,0))
            contact=engine.inspect_expected_connections(m,pairs)
            self.assertEqual(len(contact["expected_pairs"]),117)
            self.assertFalse(contact["unconnected_pairs"])
            self.assertFalse(contact["isolated_aabb_parts"])
        with tempfile.TemporaryDirectory() as tmp:
            target=Path(tmp)/"derived.dsl.json"
            dsl.save_copy(path,edit,target)
            data=json.loads(target.read_text())
            self.assertEqual(data["metadata"]["parameterization"]["values"],edit)
            self.assertEqual(data["structures"][0]["geometry"]["span"],2200)
            self.assertEqual(data["structures"][0]["placement"]["origin"][2],150)
            self.assertEqual(data["structures"][4]["placement"]["origin"][2],340)
            self.assertAlmostEqual(data["structures"][4]["geometry"]["span"],2080.95)
            self.assertEqual(dsl.build_file(target).parts[0].id,"A_W_01/P0001")
        self.assertEqual(path.read_bytes(),source)
        for overrides in ({"AWidth":"0"},{"BeamLength":"NaN"},{"RailSection":"NotACatalogSection"},{"eval":"x"}):
            with self.assertRaises(ValueError):ap.materialize(path,overrides)
        with self.assertRaises(ValueError):ap.resolve(source.decode()+" ",ap.sidecar_path(path).read_text())
