"""Geometry regressions for exact drawing dimensions, not copyrighted samples."""
import json
import tempfile
import unittest
from pathlib import Path
from workbench import dsl,engine

def plate(**overrides):
    s={"id":"plate","structureType":"SteelPlate",
       "geometry":{"span":125,"length":80,"height":60,"plateThicknessMm":3.2},
       "options":{"plateShapeMode":"Rectangle","baseType":"None"}}
    s.update(overrides)
    return s

def doc(*nodes):
    return {"dslVersion":"1.0.0","validationPolicy":dsl.STRICT.copy(),"structures":list(nodes)}

def inspect(s):
    key,params=dsl.decode(doc(s))
    return engine.inspect_model(dsl.build_preview(key,params))

class ExactDrawingGeometry(unittest.TestCase):
    def test_curated_manifest_excludes_unlisted_and_outside_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            base=Path(tmp); root=base/"dsl"; root.mkdir()
            included=root/"included.dsl.json"; included.write_text("{}")
            stale=root/"stale.dsl.json"; stale.write_text("{}")
            outside=base/"outside.dsl.json"; outside.write_text("{}")
            manifest=root/"library-root.txt"; manifest.write_text("# empty\n")
            self.assertEqual([],dsl.list_folder(root))
            manifest.write_text("included.dsl.json\n../outside.dsl.json\nincluded.dsl.json\n")
            self.assertEqual([included],dsl.list_folder(root))
            # Ordinary external directories must still enumerate model files.
            manifest.unlink()
            self.assertEqual([included,stale],dsl.list_folder(root))

    def test_rectangle_below_generic_span_and_thickness(self):
        r=inspect(plate())
        self.assertEqual(r["bounds_mm"],[-62.5,-40,0,62.5,40,3.2])
        self.assertAlmostEqual(r["total_part_volume_mm3"],125*80*3.2)
        self.assertEqual(r["interference_count"],0)
        generic=engine.inspect_model(engine.build("SteelPlate",{"Span":125,"Length":80,"PlateThickness":3.2}))
        self.assertEqual(generic["bounds_mm"],r["bounds_mm"])

    def test_vertical_rectangle(self):
        r=inspect(plate(options={"plateOrientation":"Vertical"}))
        self.assertEqual(r["bounds_mm"],[0,-1.6,0,125,1.6,60])
        self.assertAlmostEqual(r["total_part_volume_mm3"],125*60*3.2)

    def test_exact_simple_polygon_both_planes(self):
        for orient in ("Horizontal","Vertical"):
            r=inspect(plate(options={"plateShapeMode":"Polygon","plateOrientation":orient,
                                      "plateContourSerialized":"0,0;120,0;100,80;0,80"}))
            self.assertAlmostEqual(r["total_part_volume_mm3"],(120+100)/2*80*3.2)
            self.assertEqual(r["valid_count"],1)

    def test_exact_circular_holes_in_both_planes(self):
        import math
        raw="0,0;120,0;120,80;0,80|C:20,20,12;80,50,18"
        for orient in ("Horizontal","Vertical"):
            r=inspect(plate(geometry={"span":120,"length":80,"height":80,"plateThicknessMm":10},
                            options={"plateShapeMode":"Polygon","plateOrientation":orient,
                                     "plateContourSerialized":raw}))
            expected=(120*80-math.pi*(6**2+9**2))*10
            self.assertAlmostEqual(r["total_part_volume_mm3"],expected,delta=2)
            self.assertEqual(r["valid_count"],1)
        for holes in ("C:0,20,10","C:140,40,10","C:20,20,20;30,20,20","C:NaN,20,10","C:20,20,-1"):
            with self.assertRaises(ValueError):
                inspect(plate(options={"plateShapeMode":"Polygon",
                    "plateContourSerialized":"0,0;120,0;120,80;0,80|"+holes}))

    def test_reject_unimplemented_and_invalid(self):
        for opts,typ in (({"plateShapeMode":"PathExtruded"},NotImplementedError),
                         ({"plateBoltEnabled":True},NotImplementedError),
                         ({"plateShapeMode":"Polygon","plateContourSerialized":"0,0;120,80;0,80;100,0"},ValueError)):
            with self.assertRaises(typ):inspect(plate(options=opts))
        with self.assertRaises(ValueError):inspect(plate(geometry={"span":5,"length":80,"height":60,"plateThicknessMm":3.2}))

    def test_multistructure_origins_and_ids(self):
        other=plate(id="plate2",placement={"mode":"world","origin":[200,0,0],"rotationDeg":90})
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"sample.dsl.json";p.write_text(json.dumps(doc(plate(),other)))
            self.assertEqual(dsl.load(p),(dsl.ASSEMBLY_KEY,{}))
            m=dsl.build_file(p);r=engine.inspect_model(m)
            self.assertEqual([part.id for part in m.parts],["plate/P0001","plate2/P0001"])
            self.assertEqual(r["part_count"],2)
            self.assertEqual(r["valid_count"],2)
            self.assertEqual(r["interference_count"],0)
            self.assertAlmostEqual(r["bounds_mm"][3],240)
            with self.assertRaises(ValueError):
                dsl.save_copy(p,{},Path(tmp)/"edited.dsl.json")

    def test_expected_contact_not_zero_overlap(self):
        from workbench.geometry import box,P,Model,add
        parts=[]
        add(parts,"a","plate",box(P(0,0,0),20,20,10),kind="plate")
        add(parts,"b","plate",box(P(20,0,0),20,20,10),kind="plate")
        add(parts,"c","plate",box(P(60,0,0),20,20,10),kind="plate")
        m=Model("test",{},parts,[])
        r=engine.inspect_expected_connections(m,[["P0001","P0002"],["P0002","P0003"]])
        self.assertTrue(r["expected_pairs"][0]["touching_within_tolerance"])
        self.assertFalse(r["expected_pairs"][1]["touching_within_tolerance"])
        self.assertEqual(len(r["isolated_aabb_parts"]),1)
        self.assertAlmostEqual(r["isolated_aabb_parts"][0]["gap_lower_bound_mm"],20)
        self.assertEqual(engine.inspect_model(m)["interference_count"],0)
        with self.assertRaises(ValueError):engine.inspect_expected_connections(m,[["P0001","missing"]])

    def test_multistructure_duplicate_and_unsupported(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"sample.dsl.json"
            p.write_text(json.dumps(doc(plate(),plate(id="PLATE"))))
            with self.assertRaises(ValueError):dsl.load(p)
            bad={**doc(plate(),plate(id="other")),"connections":[{"id":"node"}]}
            p.write_text(json.dumps(bad))
            with self.assertRaises(NotImplementedError):dsl.build_file(p)
if __name__=="__main__":unittest.main()
