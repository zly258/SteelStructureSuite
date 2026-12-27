import json,math,struct,tempfile,unittest
from pathlib import Path
from workbench.engine import *
from workbench.geometry import sections, member, P
class EngineTest(unittest.TestCase):
    def test_inventory(self):
        self.assertEqual(len(list_types()),156)
        self.assertGreaterEqual(sum(r["supported"] for r in list_types()),140)
        from workbench.dsl import supports_file_type
        self.assertEqual(sum(supports_file_type(r["key"]) for r in list_types()),156)
        self.assertEqual(len(sections()),544)
    def test_all_delivered_dsl_buildable_and_geometrically_valid(self):
        from workbench.dsl import build_file
        dsl_dir=Path(__file__).resolve().parents[2]/"dsl"
        files=sorted(dsl_dir.glob("*.dsl.json"))
        self.assertEqual(len(files),156)
        for path in files:
            with self.subTest(path.name):
                model=build_file(path)
                self.assertGreater(len(model.parts),0)
                self.assertEqual(len({part.id for part in model.parts}),len(model.parts))
                for part in model.parts:
                    bb=part.solid.bounding_box()
                    self.assertTrue(all(math.isfinite(v) for v in bb))
                    self.assertGreater(part.solid.volume(),0)

    def test_newly_ported_native_types(self):
        from workbench.dsl import build_file
        dsl_dir=Path(__file__).resolve().parents[2]/"dsl"
        expected={"015_VesselSupport":6,"019_VerticalVesselSkirt":15,"020_PipeShoeSupport":6,
                  "024_CraneRunwayGirder":14,"035_PipeCantileverSupport":11,"039_PipePortalSupport":23,
                  "044_PipeSpringHanger":12,"048_PipeSlidingPtfeShoe":6,"051_PipeSwayBraceSnubber":5}
        for stem,count in expected.items():
            with self.subTest(stem):
                model=build_file(dsl_dir/f"{stem}.dsl.json")
                self.assertEqual(len(model.parts),count)
        self.assertGreaterEqual(len(build_file(dsl_dir/"026_PlatformAssembly.dsl.json").parts),100)
        self.assertGreaterEqual(len(build_file(dsl_dir/"029_StairAssembly.dsl.json").parts),60)
        self.assertGreaterEqual(len(build_file(dsl_dir/"031_WalkwayBridgeAssembly.dsl.json").parts),80)
        self.assertGreaterEqual(len(build_file(dsl_dir/"032_EquipmentFrameAssembly.dsl.json").parts),110)
        self.assertGreaterEqual(len(build_file(dsl_dir/"077_IndustrialCorridorAssembly.dsl.json").parts),60)

    def test_all_catalog_sections(self):
        for sec in sections().values():
            with self.subTest(sec.Name):
                s=member(sec,P.Origin,P(3000,0,0))
                self.assertGreater(s.volume(),0)
                self.assertGreater(s.num_tri(),0)
    def test_support_change(self):
        p=defaults("PipeRackAssembly")
        a=build("PipeRackAssembly",p)
        p["BayCount"]+=1
        b=build("PipeRackAssembly",p)
        self.assertGreater(len(b.parts),len(a.parts))
        self.assertEqual(len({p.id for p in b.parts}),len(b.parts))
    def test_raw_dsl_preview_identity(self):
        from workbench.dsl import load, build_file, save_copy
        d=Path(__file__).resolve().parents[2]/"dsl"
        fn=next(d.glob("*_PortalFrame.dsl.json"))
        key,p=load(fn);model=build_file(fn)
        self.assertEqual(key,"PortalFrame")
        self.assertGreater(len(model.parts),0)
        self.assertIsNotNone(model.dsl_validation["strict_gate"])
        original=fn.read_bytes()
        with tempfile.TemporaryDirectory() as td:
            p["Span"]+=1000
            cp=Path(td)/"test.dsl.json"
            save_copy(fn,p,cp)
            m=build_file(cp)
            self.assertEqual(m.dsl_validation["strict_gate"],"unknown/edit not verified")
            self.assertEqual(fn.read_bytes(),original)
    def test_unknown_not_substituted(self):
        k=next(x["key"] for x in list_types() if not x["supported"])
        with self.assertRaises(NotImplementedError):build(k)
        with self.assertRaises(ValueError):build("PortalFrame",{"ColumnSection":"DOES-NOT-EXIST"})
        with self.assertRaises(ValueError):build("PortalFrame",{"Span":-12})
    def test_real_section_bore(self):
        s=member(section("P42x3.5"),P.Origin,P(1000,0,0))
        target=math.pi*(21**2-17.5**2)*1000
        self.assertLess(abs(s.volume()-target)/target,.003)
    def test_silo_shell_and_glb(self):
        m=build("SteelSiloHopper")
        self.assertGreaterEqual(sum(p.kind=="shell" for p in m.parts),5)
        with tempfile.TemporaryDirectory() as d:
            fn=Path(d)/"silo.glb";export_glb(m,fn)
            b=fn.read_bytes();magic,version,length=struct.unpack_from("<4sII",b)
            self.assertEqual((magic,version,length),(b"glTF",2,len(b)))
            size,t=struct.unpack_from("<I4s",b,12)
            doc=json.loads(b[20:20+size]);self.assertEqual(len(doc["nodes"]),len(m.parts))
    def test_latest_cryogenic_dsl(self):
        from workbench.dsl import build_file
        from workbench.geometry import cylinder_axis, circle
        p=Path(__file__).resolve().parents[2]/"dsl/049_PipeCryogenicInsulatedSupport.dsl.json"
        model=build_file(p); report=inspect_model(model)
        self.assertEqual(report["part_count"],31)
        self.assertEqual(report["valid_count"],31)
        self.assertEqual(report["interference_count"],0)
        self.assertAlmostEqual(report["bounds_mm"][2],0.0,places=6)
        self.assertAlmostEqual(report["bounds_mm"][4]-report["bounds_mm"][1],460.0,places=6)
        self.assertEqual(sum("PIR" in part.role for part in model.parts),2)
        pipe=cylinder_axis((0,-231,376.5),(0,231,376.5),136.4)
        for part in model.parts:
            self.assertLessEqual(max(0.,(part.solid ^ pipe).volume()),.001)
    def test_review_not_hidden(self):
        r=inspect_model(build("PortalFrame"))
        self.assertEqual(r["valid_count"],r["part_count"])
        self.assertGreater(r["intersection_tested"],0)
        self.assertGreater(r["interference_count"],0)
        self.assertEqual(r["status"],"review")
        self.assertEqual(r["unverified_pairs"],0)
if __name__=="__main__": unittest.main()
