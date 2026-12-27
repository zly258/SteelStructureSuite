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

    def test_multistructure_duplicate_and_unsupported(self):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"sample.dsl.json"
            p.write_text(json.dumps(doc(plate(),plate(id="PLATE"))))
            with self.assertRaises(ValueError):dsl.load(p)
            bad={**doc(plate(),plate(id="other")),"connections":[{"id":"node"}]}
            p.write_text(json.dumps(bad))
            with self.assertRaises(NotImplementedError):dsl.build_file(p)
if __name__=="__main__":unittest.main()
