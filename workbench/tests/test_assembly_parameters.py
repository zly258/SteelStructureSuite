import json
import tempfile
import unittest
from pathlib import Path
from workbench import dsl, assembly_parameters as ap, engine

class ParametricAssemblyTests(unittest.TestCase):
    def test_defaults_and_edited_fhwa_actual_manifold_geometry(self):
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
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
            self.assertEqual(data["metadata"]["parameterization"]["values"],{**edit,"RailCount":"13"})
            self.assertEqual(data["structures"][0]["geometry"]["span"],2200)
            self.assertEqual(data["structures"][0]["placement"]["origin"][2],150)
            self.assertEqual(data["structures"][4]["placement"]["origin"][2],340)
            self.assertAlmostEqual(data["structures"][4]["geometry"]["span"],2080.95)
            self.assertEqual(dsl.build_file(target).parts[0].id,"A_W_01/P0001")
        self.assertEqual(path.read_bytes(),source)
        for overrides in ({"AWidth":"0"},{"BeamLength":"NaN"},{"RailSection":"NotACatalogSection"},{"eval":"x"}):
            with self.assertRaises(ValueError):ap.materialize(path,overrides)
        with self.assertRaises(ValueError):ap.resolve(source.decode()+" ",ap.sidecar_path(path).read_text())

    def test_optional_schema_key_parity(self):
        import hashlib
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
        source=json.loads(path.read_text())
        recipe=json.loads(ap.sidecar_path(path).read_text())
        source["$schema"]="https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json"
        valid=json.dumps(source,separators=(",",":"))
        def resolve(text):
            return ap.resolve(text,json.dumps({**recipe,"sourceSha256":hashlib.sha256(text.encode()).hexdigest()}))
        result=resolve(valid)
        self.assertEqual(result["$schema"],source["$schema"])
        self.assertEqual(len(result["structures"]),35)
        for bad in (valid[:1]+'"$schema":"other",'+valid[1:],valid[:1]+'"$schemA":"other",'+valid[1:],
                    valid[:1]+'"item":"other",'+valid[1:], valid.replace(json.dumps(source["$schema"]),"123")):
            with self.assertRaises(ValueError):resolve(bad)

    def test_repeat_count_geometry_interfaces_and_ordinals(self):
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
        source=path.read_bytes()
        baseline={s["id"] for s in json.loads(source)["structures"]}
        recipe=ap._parse(ap.sidecar_path(path).read_text())
        cases=[
            (10,{"RailCount":"10"}),
            (14,{"RailCount":"14","BeamLength":"2200","RailSection":"SHS80x80x5"}),
            (16,{"RailCount":"16","BeamLength":"2400","AWidth":"2100","BWidth":"2700","BeamSection":"HN300x150x6.5x9","RailSection":"SHS80x80x5"}),
        ]
        for count,values in cases:
            with self.subTest(values=values):
                doc=ap.materialize(path,values)
                self.assertEqual(doc,ap.materialize(path,values))
                ids={s["id"] for s in doc["structures"]}
                self.assertEqual(len(ids),9+2*count)
                self.assertEqual(len(baseline&ids),9+2*min(count,13))
                self.assertEqual(len(ids-baseline),2*max(0,count-13))
                self.assertEqual(len(baseline-ids),2*max(0,13-count))
                model=dsl.build_file(path,values)
                report=engine.inspect_model(model,overlap_tol=.001)
                self.assertEqual((report["part_count"],report["valid_count"],report["interference_count"]),(9+2*count,9+2*count,0))
                contact=engine.inspect_expected_connections(model,doc["metadata"]["parameterization"]["expectedConnections"])
                self.assertEqual(len(contact["expected_pairs"]),9*count)
                self.assertFalse(contact["unconnected_pairs"])
                self.assertFalse(contact["isolated_aabb_parts"])
        for bad in ("1","17","12.5","16"):
            with self.assertRaises(ValueError):ap.materialize(path,{"RailCount":bad})
        for bad_recipe in ({**recipe,"version":1},{**recipe,"repeats":[{**recipe["repeats"][0],"nodePrefix":"A_W_"}]},
                           {**recipe,"repeats":[recipe["repeats"][0],recipe["repeats"][0]]}):
            with self.assertRaises(ValueError):ap.resolve(source.decode(),json.dumps(bad_recipe))
        self.assertEqual(source,path.read_bytes())

    def test_repeat_rejects_incompatible_source_and_repeated_direct_bindings(self):
        import copy,hashlib
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
        raw=path.read_bytes();recipe=ap._parse(ap.sidecar_path(path).read_text())
        source=json.loads(raw)
        next(s for s in source["structures"] if s["id"]=="A_R_02")["geometry"]["span"]+=1
        text=json.dumps(source);changed={**recipe,"sourceSha256":hashlib.sha256(text.encode()).hexdigest()}
        with self.assertRaises(ValueError):ap.resolve(text,json.dumps(changed))
        bad=copy.deepcopy(recipe);bad["repeats"][0]["contactTargets"][0]="B_R_01"
        with self.assertRaises(ValueError):ap.resolve(raw.decode(),json.dumps(bad))
        bad=copy.deepcopy(recipe);bad["bindings"].append({"nodeId":"A_R_02","target":"span","terms":[{"parameter":"AWidth","coefficient":1}]})
        with self.assertRaises(ValueError):ap.resolve(raw.decode(),json.dumps(bad))

    def test_independent_fhwa_actual_mating_areas_and_original_geometry(self):
        # Read and build the immutable original with NO adjacent sidecar; comparing a
        # materialized recipe against itself cannot establish source fidelity.
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
        with tempfile.TemporaryDirectory() as tmp:
            raw_path=Path(tmp)/path.name
            raw_path.write_bytes(path.read_bytes())
            original=dsl.build_file(raw_path)
        original_parts={part.id:part.solid for part in original.parts}
        cases=[
            (10,{},10161.27,127),
            (13,{},10161.27,76.2),
            (14,{"BeamLength":"2200","RailSection":"SHS80x80x5"},10668,79.1692307692308),
            (16,{"AWidth":"2100","BWidth":"2700","BeamLength":"2400","BeamSection":"HN300x150x6.5x9","RailSection":"SHS80x80x5"},12000,71.28)
        ]
        total=0
        for count,params,known_area,known_clear_gap in cases:
            with self.subTest(count=count):
                values={"RailCount":str(count),**params}
                model=dsl.build_file(path,values)
                doc=ap.materialize(path,values)
                parts={part.id.split("/")[0]:part.solid for part in model.parts}
                # Construct expected physical interfaces independently:
                # each N rails bears on ALL 4 or 5 beams in its module.
                pairs=[(f"{module}_R_{j:02d}",f"{module}_W_{i:02d}")
                       for module,beam_count in (("A",4),("B",5))
                       for j in range(1,count+1) for i in range(1,beam_count+1)]
                self.assertEqual({frozenset(p) for p in pairs},
                                 {frozenset(p) for p in doc["metadata"]["parameterization"]["expectedConnections"]})
                for module in ("A","B"):
                    beam=parts[f"{module}_W_01"].bounding_box()
                    rails=[parts[f"{module}_R_{i:02d}"].bounding_box() for i in range(1,count+1)]
                    self.assertAlmostEqual(rails[0][1]-beam[1],25.4,places=4)
                    self.assertAlmostEqual(beam[4]-rails[-1][4],25.4,places=4)
                    for a,b in zip(rails,rails[1:]):
                        gap=b[1]-a[4]
                        self.assertGreaterEqual(gap,50-1e-8)
                        self.assertAlmostEqual(gap,known_clear_gap,places=4)
                for rail_id,beam_id in pairs:
                    rail,beam=parts[rail_id],parts[beam_id]
                    rb,bb=rail.bounding_box(),beam.bounding_box()
                    self.assertAlmostEqual(rb[2]-bb[5],0,places=4)
                    projected=(min(rb[3],bb[3])-max(rb[0],bb[0]))*(min(rb[4],bb[4])-max(rb[1],bb[1]))
                    self.assertGreater(projected,0)
                    # Displace only a disposable Manifold copy into the nominally
                    # flat mating plane. Two thin parallel slabs measure occupied
                    # intersection area, rather than just AABB overlap.
                    areas=[(rail.translate((0,0,-d))^beam).volume()/d for d in (.02,.05)]
                    self.assertAlmostEqual(areas[0],areas[1],delta=.005)
                    self.assertAlmostEqual(areas[0],projected,delta=.01)
                    self.assertAlmostEqual(areas[0],known_area,delta=.01)
                    total+=1
                if count==13:
                    self.assertEqual({part.id for part in model.parts},set(original_parts))
                    for part in model.parts:
                        raw=original_parts[part.id]
                        self.assertAlmostEqual((part.solid-raw).volume()+(raw-part.solid).volume(),0,places=6)
        self.assertEqual(total,477)

    def test_actual_void_displacement_equal_bounds_equal_volume_not_equal_geometry(self):
        from manifold3d import Manifold
        block=Manifold.cube((10.,10.,10.))
        cavity=Manifold.cube((2.,2.,2.))
        a=block-cavity.translate((1.,1.,1.))
        b=block-cavity.translate((6.,6.,6.))
        self.assertEqual(a.bounding_box(),b.bounding_box())
        self.assertAlmostEqual(a.volume(),b.volume(),places=7)
        self.assertAlmostEqual(a.volume(),992.,places=7)
        self.assertAlmostEqual((a^b).volume(),984.,places=7)
        self.assertAlmostEqual((a-b).volume()+(b-a).volume(),16.,places=7)
        self.assertAlmostEqual((a^a).volume(),a.volume(),places=7)
