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
    def test_complementary_arbitrary_station_cut_conserves_geometry(self):
        import math
        from workbench.geometry import P,section,member_with_end_cuts
        sec=section("SHS80x80x4")
        full=member_with_end_cuts(sec,P(0,0,0),P(1000,0,0),0,0,0,0)
        # x=pitch, y=yaw, local axes as native. A and B stock overlap only
        # before complementary oblique trimming; after trimming no positive overlap.
        px=1.;py=.5;off=(px*sec.H+py*sec.B)/2;station=400.
        yaw=math.degrees(math.atan(py));pitch=math.degrees(math.atan(px))
        a=member_with_end_cuts(sec,P(0,0,0),P(station+off,0,0),0,0,-yaw,-pitch)
        b=member_with_end_cuts(sec,P(station-off,0,0),P(1000,0,0),yaw,pitch,0,0)
        self.assertAlmostEqual(a.volume()+b.volume(),full.volume(),places=4)
        self.assertLess((a^b).volume(),.001)
        self.assertEqual((a+b).bounding_box(),full.bounding_box())

    def test_linear_orientation_and_baseline_match_native(self):
        import numpy as np
        from workbench.geometry import section,member
        sec=section("L75x50x6")
        node={"id":"angle","structureType":"LinearSteelMember","geometry":{"span":500},
              "sections":{"columnSection":sec.Name},"options":{"sectionAlign":"Top","planAlign":"Left","sectionOrientation":"Flat90","endPointOffsetZ":100}}
        k,p=dsl.decode(doc(node));part=dsl.build_preview(k,p).parts[0]
        a=np.array([0.,-sec.H/2,-sec.B/2]);b=a+np.array([500.,0.,100.])
        np.testing.assert_allclose(part.start,a,atol=1e-8);np.testing.assert_allclose(part.end,b,atol=1e-8)
        # Native flat90 has preferred cross-section height along local lateral -Y
        # for positive X direction. Test true oriented geometry, not only its AABB.
        expected=member(sec,a,b,(0.,-1.,0.))
        self.assertAlmostEqual(part.solid.volume(),expected.volume(),places=5)
        self.assertLess((part.solid-expected).volume()+(expected-part.solid).volume(),.001)
        for orientation in ("Vertical","Flat90","Vertical180","Flat270"):
            node["options"]={"sectionOrientation":orientation}
            k,p=dsl.decode(doc(node));q=dsl.build_preview(k,p).parts[0]
            self.assertGreater(q.solid.volume(),0)
        node["options"]={"sectionOrientation":"NotARealOrientation"}
        with self.assertRaises(ValueError):
            k,p=dsl.decode(doc(node));dsl.build_preview(k,p)

    def test_flat_member_miter_rotates_with_local_section_axes(self):
        import numpy as np
        from workbench.geometry import section,member_with_end_cuts
        sec=section("RHS100x50x4")
        node={"id":"tube","structureType":"LinearSteelMember","geometry":{"span":500},
              "sections":{"columnSection":sec.Name},
              "options":{"sectionOrientation":"Flat90","startCutYawDeg":30,"endCutPitchDeg":40}}
        k,p=dsl.decode(doc(node));part=dsl.build_preview(k,p).parts[0]
        expected=member_with_end_cuts(sec,(0,0,0),(500,0,0),30,0,0,40,preferred=(0,-1,0))
        self.assertLess((part.solid-expected).volume()+(expected-part.solid).volume(),.001)
        np.testing.assert_allclose(part.solid.bounding_box(),expected.bounding_box(),atol=1e-8)

    def test_arbitrary_axis_roll_matches_independent_rotation(self):
        import math
        import numpy as np
        from workbench.geometry import section,member,member_with_end_cuts
        sec=section("L75x50x6")
        for kind,a,b,g in [("LinearSteelMember",(0,0,0),(800,0,600),{"span":800}),
                           ("SteelColumn",(0,0,0),(0,0,1000),{"height":1000})]:
            axis=np.array(b,dtype=float)-np.array(a,dtype=float);axis/=np.linalg.norm(axis)
            for roll in (27.5,-63.25,180,0):
                angle=math.radians(roll);c=math.cos(angle);sin=math.sin(angle)
                x,y,z=axis;cross=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
                matrix=c*np.eye(3)+(1-c)*np.outer(axis,axis)+sin*cross
                opts={"sectionRollDeg":roll}
                if kind=="LinearSteelMember":opts["endPointOffsetZ"]=600
                node={"id":"angle","structureType":kind,"geometry":g,
                      "sections":{"columnSection":sec.Name},"options":opts}
                key,p=dsl.decode(doc(node));actual=dsl.build_preview(key,p).parts[0].solid
                expected=member(sec,a,b).transform(np.column_stack([matrix,np.zeros(3)]).tolist())
                self.assertLess((actual-expected).volume()+(expected-actual).volume(),.005)
                np.testing.assert_allclose(actual.bounding_box(),expected.bounding_box(),atol=.00001)
                self.assertAlmostEqual(actual.volume(),expected.volume(),places=4)
                node["options"].update({"startCutYawDeg":30,"endCutPitchDeg":-20})
                key,p=dsl.decode(doc(node));actual=dsl.build_preview(key,p).parts[0].solid
                expected=member_with_end_cuts(sec,a,b,30,0,0,-20).transform(np.column_stack([matrix,np.zeros(3)]).tolist())
                self.assertLess((actual-expected).volume()+(expected-actual).volume(),.005)
        for opts in ({"sectionRollDeg":361},{"sectionRollDeg":45,"sectionOrientation":"Flat90"},
                     {"sectionRollDeg":45,"sectionAlign":"Top"},{"sectionRollDeg":45,"baseType":"SimplePad"}):
            node={"id":"angle","structureType":"LinearSteelMember","geometry":{"span":1000},
                  "sections":{"columnSection":sec.Name},"options":opts}
            with self.assertRaises((ValueError,NotImplementedError)):
                key,p=dsl.decode(doc(node));dsl.build_preview(key,p)

    def test_short_linear_stock_keeps_exact_source_length(self):
        for length in (50,70,249,250,400):
            node={"id":"rod","structureType":"LinearSteelMember","geometry":{"span":length},
                  "sections":{"columnSection":"D16"}}
            r=inspect(node)
            self.assertEqual(r["bounds_mm"][3]-r["bounds_mm"][0],length)
            self.assertEqual(r["valid_count"],1)
        with self.assertRaises(ValueError):
            inspect({"id":"rod","structureType":"LinearSteelMember","geometry":{"span":49},"sections":{"columnSection":"D16"}})

    def test_explicit_miter_preserves_nominal_envelope(self):
        from workbench.geometry import section,member_with_end_cuts,P
        s=section("SHS80x80x4")
        a=member_with_end_cuts(s,P(-40,0,0),P(1000,0,0),45,0,0,0)
        self.assertEqual(tuple(a.bounding_box()),(-40.,-40.,-40.,1000.,40.,40.))
        # Inscribed single 45-degree end cut subtracts half of the 80 mm x constant wall area.
        self.assertAlmostEqual(a.volume(),s.H*s.B*1040-(s.H-2*s.Tw)*(s.B-2*s.Tw)*1040-40*(s.H*s.B-(s.H-2*s.Tw)*(s.B-2*s.Tw)),places=4)
        with self.assertRaises(ValueError):member_with_end_cuts(s,P(0,0,0),P(100,0,0),45,0,45,0)
        with self.assertRaises(ValueError):member_with_end_cuts(s,P(0,0,0),P(1000,0,0),float("nan"))
        node={"id":"m","structureType":"LinearSteelMember","geometry":{"span":1000},"sections":{"columnSection":"SHS80x80x4"},"options":{"startCutYawDeg":45}}
        key,p=dsl.decode(doc(node));m=dsl.build_preview(key,p)
        self.assertEqual(1,engine.inspect_model(m)["valid_count"])

    def test_general_prismatic_miter_partitions_actual_stock(self):
        from workbench.geometry import Section,member,member_with_end_cuts,member_profile_support,section
        # Local X/Y align with world X/Y for a vertical rod. Exact common plane z=400-x-y.
        # Include the asymmetric 75x50x6 angle and real catalog wide flange.
        cases=[section("L75x50x6"),section("W8x18"),
               Section("CHS","PipeTube",100,100,5,5),
               Section("T","TBeam",100,80,6,8),
               Section("BHU","WeldedHBeamUnequal",200,80,6,8,160,10),
               Section("C","Channel",100,50,6,8),
               Section("Flat","FlatBar",60,10,10,10)]
        for s in cases:
            with self.subTest(section=s.Name):
                lo,hi=member_profile_support(s,1,1)
                stock=member(s,(0,0,0),(0,0,1000))
                first=member_with_end_cuts(s,(0,0,0),(0,0,400-lo),0,0,-45,-45)
                second=member_with_end_cuts(s,(0,0,400-hi),(0,0,1000),45,45)
                self.assertAlmostEqual(first.volume()+second.volume(),stock.volume(),places=2)
                self.assertLess((first^second).volume(),.005)
                self.assertLess((stock-(first+second)).volume(),.005)
        self.assertEqual(member_profile_support(cases[0],1,1),(-62.5,18.5))
        with self.assertRaises(NotImplementedError):
            member_profile_support(Section("2L","DoubleAngle",75,50,6,6,Gap=10),1,1)

    def test_actual_member_leaf_drilling_and_slots(self):
        import math
        import numpy as np
        from workbench.geometry import Section,member,section,frame
        from workbench import machining
        for sec,raw in [(Section("W","HBeam",200,150,8,12),"H,Web,200,0,18;S,FlangeTop,400,40,14,28,0;H,FlangeBottom,600,-40,18"),
                        (section("L75x50x6"),"H,LegH,200,0,10;S,LegB,400,0,10,20,0")]:
            a,b=(0,0,0),(800,0,600);x,y,z=frame(a,b)
            preferred=x*math.cos(.65)+y*math.sin(.65)
            stock=member(sec,a,b,preferred)
            features=machining.plan(raw,sec,1000)
            actual=machining.apply(stock,features,a,b,preferred)
            removed=stock.volume()-actual.volume()
            self.assertAlmostEqual(removed,sum(f.volume for f in features),delta=sum(f.volume for f in features)*.001)
            self.assertLess((actual-stock).volume(),.001)
            np.testing.assert_allclose(actual.bounding_box(),stock.bounding_box(),atol=.00001)
            if sec.Name=="L75x50x6":
                node={"id":"machined","structureType":"LinearSteelMember","geometry":{"span":800},
                    "sections":{"columnSection":sec.Name},
                    "options":{"endPointOffsetZ":600,"sectionRollDeg":math.degrees(.65),"memberMachining":raw}}
                key,p=dsl.decode(doc(node));rebuilt=dsl.build_preview(key,p).parts[0].solid
                self.assertLess((rebuilt-actual).volume()+(actual-rebuilt).volume(),.005)
        w=Section("W","HBeam",200,150,8,12)
        for raw in ("H,FlangeTop,200,0,18","H,Web,200,86,18","H,Web,3,0,18","H,Web,200,0,18;H,Web,209,0,18","S,Web,200,65,18,100,90","H,Web,200,NaN,18"):
            with self.assertRaises(ValueError):machining.plan(raw,w,1000)

    def test_open_notches_clip_actual_free_edges(self):
        from workbench.geometry import Section,member,section
        from workbench import machining
        w=Section("W","HBeam",200,150,8,12)
        l=section("L75x50x6")
        for sec,raw,expected in ((w,"N,FlangeTop,15,65,30,60;R,Web,300,0,20,50",45*25*12+20*50*8),
                                  (l,"N,LegH,400,36,15,40",9*40*6)):
            a,b=(0,0,0),(0,0,1000);stock=member(sec,a,b)
            f=machining.plan(raw,sec,1000);actual=machining.apply(stock,f,a,b)
            self.assertAlmostEqual(stock.volume()-actual.volume(),expected,places=4)
            self.assertLess((actual-stock).volume(),.001)
            self.assertEqual(len(actual.decompose()),1)
        for bad in ("N,Web,200,0,10,20","N,Web,400,85,18,40","N,FlangeTop,15,0,30,60",
                    "N,FlangeTop,200,0,200,50","N,FlangeTop,15,65,30,60;H,FlangeTop,40,62,10"):
            with self.assertRaises(ValueError):machining.plan(bad,w,1000)

    def test_taper_pipe_actual_hollow_geometry_and_dsl(self):
        import math
        from workbench.geometry import section,tapered_pipe_member
        sec=section("P140x6");length=2400
        stock=tapered_pipe_member(sec,(0,0,0),(0,0,length),60)
        expected=math.pi*length*6*(70+30-6)
        self.assertAlmostEqual(stock.volume(),expected,delta=expected*.0001)
        self.assertEqual(len(stock.decompose()),1)
        cut=tapered_pipe_member(sec,(0,0,0),(0,0,length),60,15)
        self.assertLess(cut.volume(),stock.volume())
        self.assertLess((cut-stock).volume(),.001)
        node={"id":"T","structureType":"SteelColumn","geometry":{"height":length},
              "sections":{"columnSection":sec.Name},"options":{"baseType":"None","memberTaperEndDiameterMm":60,"startCutYawDeg":15}}
        key,p=dsl.decode(doc(node));actual=dsl.build_preview(key,p).parts[0].solid
        self.assertLess((actual-cut).volume()+(cut-actual).volume(),.005)
        for d in (10,-1,math.nan):
            with self.assertRaises(ValueError):tapered_pipe_member(sec,(0,0,0),(0,0,length),d)
        with self.assertRaises(ValueError):tapered_pipe_member(section("L75x50x6"),(0,0,0),(0,0,length),60)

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

    def test_compact_arc_and_pitched_hole_row(self):
        import math
        # 270 degree annular plate cut with nominal source radii.
        arc="A:0,0,106.35,-45,270;A:0,0,100,225,-270"
        r=inspect(plate(geometry={"span":220,"length":220,"height":220,"plateThicknessMm":50.8},
            options={"plateShapeMode":"Polygon","plateOrientation":"Horizontal","plateContourSerialized":arc}))
        expected=.75*math.pi*(106.35**2-100**2)*50.8
        self.assertAlmostEqual(r["total_part_volume_mm3"],expected,delta=expected*.002)
        raw="0,0;63.5,0;63.5,6337.3;0,6337.3|R:31.75,203.2,22.225,0,304.8,21"
        r=inspect(plate(geometry={"span":63.5,"length":6337.3,"height":6337.3,"plateThicknessMm":9.525},
            options={"plateShapeMode":"Polygon","plateOrientation":"Vertical","plateContourSerialized":raw}))
        expected=(63.5*6337.3-21*math.pi*(22.225/2)**2)*9.525
        self.assertAlmostEqual(r["total_part_volume_mm3"],expected,delta=100)
        for raw in ("A:0,0,106.35,-45,360;A:0,0,100,225,-270","0,0;100,0;100,100;0,100|R:30,30,10,0,0,2","0,0;100,0;100,100;0,100|R:30,30,10,0,20,129","0,0;100,0;100,100;0,100|R:30,30,10,0,50,3"):
            with self.assertRaises(ValueError):
                inspect(plate(options={"plateShapeMode":"Polygon","plateContourSerialized":raw}))

    def test_bent_plate_arc_and_machined_straight_face(self):
        import math
        path="0,0;0,100;100,100|F:1,50,25,10,18,0"
        r=inspect(plate(geometry={"span":200,"length":100,"height":50,"plateThicknessMm":8},
            options={"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","plateContourSerialized":path}))
        exp=200*50*8-(math.pi*25+8*10)*8
        self.assertAlmostEqual(r["total_part_volume_mm3"],exp,delta=15)
        xz=inspect(plate(geometry={"span":200,"length":50,"height":50,"plateThicknessMm":8},
            options={"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","plateContourSerialized":"XZ:0,0;0,100;100,100"}))
        self.assertEqual(xz["valid_count"],1)
        self.assertAlmostEqual(xz["bounds_mm"][4]-xz["bounds_mm"][1],50,places=6)
        self.assertAlmostEqual(xz["total_part_volume_mm3"],200*50*8,places=4)
        ring="A:0,0,100,-45,270"
        r=inspect(plate(geometry={"span":470,"length":210,"height":50,"plateThicknessMm":6},
            options={"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","plateContourSerialized":ring}))
        self.assertAlmostEqual(r["total_part_volume_mm3"],1.5*math.pi*100*6*50,delta=100)
        for raw in ("0,0;0,100;100,100|F:1,4,25,10,18,0",
                    "0,0;0,100;100,100|F:8,50,25,10,18,0",
                    "A:0,0,100,-45,270|F:1,50,25,10,18,0",
                    "0,0;0,100;0,20"):
            with self.assertRaises(ValueError):
                inspect(plate(geometry={"span":200,"length":100,"height":50,"plateThicknessMm":8},
                    options={"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","plateContourSerialized":raw}))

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
        for opts,typ in (({"plateShapeMode":"PathExtruded"},ValueError),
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
