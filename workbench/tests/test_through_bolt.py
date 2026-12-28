import json, math, tempfile, unittest
from pathlib import Path
from workbench.dsl import build_file
from workbench.engine import inspect_model

FIXTURE=Path(__file__).parent/"fixtures"/"through_bolt_angle_plate.dsl.json"
class ThroughBoltTests(unittest.TestCase):
    def test_catalogue_exact_repository_source(self):
        root=Path(__file__).resolve().parents[2]
        self.assertEqual((root/"SteelStructureSuite/Data/DefaultBoltCatalog.csv").read_bytes(),
                         (root/"workbench/workbench/resources/bolts.csv").read_bytes())
    def test_true_hardware_and_seats(self):
        m=build_file(FIXTURE)
        audit=inspect_model(m,overlap_tol=.001)
        self.assertEqual(audit["valid_count"],12);self.assertEqual(audit["interference_count"],0)
        self.assertEqual(audit["unverified_pairs"],0)
        self.assertEqual(sum(p.kind=="bolt" for p in m.parts),10)
        for b in ("B1","B2"):
            note=next(w for w in m.warnings if w.startswith(b+":"))
            areas=[float(v) for v in note.split(":")[-1].strip().split(",")]
            for v in areas:self.assertAlmostEqual(v,math.pi*(20**2-11**2),delta=.25)
        self.assertAlmostEqual(m.parts[3].solid.volume(),math.pi*10**2*55,delta=2)
    def _build(self,doc):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"test.dsl.json";p.write_text(json.dumps(doc));return build_file(p)
    def test_wrong_or_missing_bores_and_gap(self):
        base=FIXTURE.read_text()
        for old,new in [
            ("[100,46,15]","[100,45,15]"),("[0,56,0]","[0,57,0]"),
            ("C:100,15,22","C:101,15,22"),("C:100,15,22","C:100,15,24"),("C:100,15,22","C:100,15,22;124,15,14"),
            ('"boltLengthMm":55','"boltLengthMm":47'),('"boltDesignation":"M20"','"boltDesignation":"M20T"'),
            ("30,-15;300,-15;300,45;30,45","30,3;300,3;300,45;30,45"),
            ("H,LegH,100,15,22","S,LegH,100,15,22,25,0"),
            ('"washerBoreMm":22','"washerBoreMm":19'),
            ('"members":{"mainRef":"A"','"loads":{},"members":{"mainRef":"A"')
        ]:
            with self.subTest(old=old),self.assertRaises(ValueError):self._build(json.loads(base.replace(old,new)))
    def test_rotated_world_assembly(self):
        doc=json.loads(FIXTURE.read_text())
        for s in doc["structures"]:
            a=s["placement"];x,y,z=a["origin"];a.update(origin=[-y+1000,x-2000,z+100],rotationDeg=90)
        for c in doc["connections"]:
            x,y,z=c["placement"]["origin"];c["placement"]["origin"]=[-y+1000,x-2000,z+100]
        m=self._build(doc);r=inspect_model(m,overlap_tol=.001);self.assertEqual(r["valid_count"],12);self.assertEqual(r["interference_count"],0)

    def test_folded_plate_and_explicit_bolts_coexist_but_bend_not_flat_host(self):
        doc=json.loads(FIXTURE.read_text())
        doc["structures"].append({"id":"F","structureType":"SteelPlate",
            "placement":{"mode":"world","origin":[10000,10000,0],"rotationDeg":37},
            "geometry":{"height":220,"plateThicknessMm":6},
            "options":{"plateShapeMode":"PathExtruded","plateOrientation":"Vertical",
                "planAlign":"Center","plateSurfaceType":"Plain",
                "plateContourSerialized":"B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,50,16;170,40,20|HB:90,40,14"}})
        model=self._build(doc)
        report=inspect_model(model,overlap_tol=.001)
        self.assertEqual((13,13,0),(report["part_count"],report["valid_count"],report["interference_count"]))
        self.assertEqual(10,sum(p.kind=="bolt" for p in model.parts))
        f=next(p for p in model.parts if p.id.startswith("F/"))
        self.assertEqual(1,len(f.solid.decompose()))
        doc["connections"][0]["members"]["secondaryRef"]="F"
        with self.assertRaises(ValueError):self._build(doc)

    def test_explicit_stock_coexists_with_valid_ordinary_bolted_hosts(self):
        doc=json.loads(FIXTURE.read_text())
        x={"id":"X","structureType":"ProfileExtrusion","material":"Q355B","placement":{"mode":"world","origin":[10000,10000,0]},"profileExtrusion":{"profile":[[0,0],[40,0],[40,20],[0,20]],"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":10,"role":"plate"}}
        doc['structures'].append(x)
        m=self._build(doc);r=inspect_model(m,overlap_tol=.001)
        self.assertEqual((13,13,0,0),(r['part_count'],r['valid_count'],r['interference_count'],r['unverified_pairs']))
        self.assertEqual(10,sum(p.kind=='bolt' for p in m.parts))
        x['placement']['origin']=[90,18,5] # actual adjacent bolt head volume
        with self.assertRaises(ValueError):self._build(doc)
        x['placement']['origin']=[10000,10000,0];doc['connections'][0]['members']['secondaryRef']='X'
        with self.assertRaises(ValueError):self._build(doc)

    def test_gui_entry(self):
        from PySide6.QtWidgets import QApplication
        from workbench.gui import WorkbenchWindow
        app=QApplication.instance() or QApplication([])
        w=WorkbenchWindow()
        try:
            w.open_dsl(FIXTURE)
            self.assertIsNotNone(w.model)
            self.assertEqual(len(w.model.parts),12)
            self.assertFalse(w.save_dsl_action.isEnabled())
        finally:w.close()
