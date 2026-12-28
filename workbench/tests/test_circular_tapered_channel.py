import json, math, tempfile, unittest
from pathlib import Path
import numpy as np
from workbench.geometry import section, profile, circular_tapered_channel, sweep_profile, P
from workbench import dsl,engine
from workbench.tapered_channel import sample

class CircularTaperedChannelTests(unittest.TestCase):
    def test_volume_sides_and_both_real_end_faces(self):
        sec=section("ISMC125")
        area=profile(sec).area()
        for angle in (75,95,180):
            for direction in (-1,1):
                radius=1479.55
                solid=circular_tapered_channel(sec,radius,angle,direction)
                mesh=solid.to_mesh64()
                xyz=mesh.vert_properties[:,:3][mesh.tri_verts]
                v=np.cross(xyz[:,1]-xyz[:,0],xyz[:,2]-xyz[:,0])
                face_area=np.linalg.norm(v,axis=1)/2
                # Rotational end planes; half-plane rejects the opposing
                # collinear end for a 180 degree half-circle.
                for theta in (0,math.radians(angle)):
                    er=np.array([math.cos(theta),math.sin(theta),0])
                    et=np.array([-math.sin(theta),math.cos(theta),0])
                    iscap=(np.max(np.abs(xyz@et),axis=1)<1e-5)&(np.min(xyz@er,axis=1)>0)
                    self.assertAlmostEqual(float(face_area[iscap].sum()),area,places=3)
                self.assertAlmostEqual(solid.bounding_box()[2],-sec.H/2,places=6)
                self.assertAlmostEqual(solid.bounding_box()[5],sec.H/2,places=6)
                self.assertEqual(solid.genus(),0)
        self.assertEqual(circular_tapered_channel(sec,1479.55,360).genus(),1)

    def test_explicit_arc_dsl_entry_and_parameter_edits(self):
        fixture=Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_frames/Welded_Equipment_Frame_58Parts.dsl.json"
        doc=json.loads(fixture.read_text());s=doc["structures"][0]
        s.update(id="ARC",tag="ARC",structureType="ArcSteelMember",placement={"mode":"world","origin":[300,400,500],"rotationDeg":20},
                 geometry={"span":1479.55,"subHeight":75},sections={"columnSection":"ISMC125"},
                 options={"baseType":"None","sectionAlign":"Center","planAlign":"Center","sectionOrientation":"Vertical180"})
        doc["structures"]=[s];doc.pop("connections",None)
        doc["metadata"]={"projectName":"Circular channel independent regression","displayName":"Circular channel independent regression","units":{"length":"mm","angle":"deg","force":"kN","moment":"kN*m"}}
        with tempfile.TemporaryDirectory() as tmp:
            f=Path(tmp)/"arc.dsl.json";f.write_text(json.dumps(doc));m=dsl.build_file(f)
            self.assertEqual((engine.inspect_model(m)["part_count"],engine.inspect_model(m)["valid_count"]),(1,1))
            k,p=dsl.decode(doc);n=dsl.build_preview(k,{**p,"Span":1600,"SubHeight":95})
            self.assertGreater(n.parts[0].solid.volume(),m.parts[0].solid.volume())
            copy=Path(tmp)/"edited.dsl.json";dsl.save_copy(f,{**p,"Span":1600,"SubHeight":95},copy)
            edited=json.loads(copy.read_text())["structures"][0]
            self.assertEqual(set(edited["geometry"]),{"span","subHeight"})
            self.assertEqual(edited["geometry"],{"span":1600,"subHeight":95})
            self.assertAlmostEqual(dsl.build_file(copy).parts[0].solid.volume(),n.parts[0].solid.volume(),places=5)
            self.assertAlmostEqual(m.parts[0].solid.bounding_box()[2],500-62.5,places=6)
            for bad in ({"EndPointOffsetZ":1},{"SectionOrientation":"Flat90"},{"Span":30}):
                with self.assertRaises((ValueError,NotImplementedError)):dsl.build_preview(k,{**p,**bad})
        sec=section("ISMC125")
        with self.assertRaises(NotImplementedError):sweep_profile(sec,[P(1,0,0),P(2,2,1),P(3,4,3)])
