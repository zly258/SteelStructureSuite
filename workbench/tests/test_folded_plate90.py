"""Original synthetic single bend fixtures, not source-derived products."""
import json,math,tempfile,unittest
from pathlib import Path
import numpy as np
from manifold3d import Manifold
from workbench import dsl,engine
from workbench.folded_plate90 import parse,build
RAW="B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,50,16;170,40,20|HB:90,40,14"
def doc():
    return {"dslVersion":"1.0.0","structures":[{"id":"F","structureType":"SteelPlate",
    "placement":{"mode":"world","origin":[15,50,-20],"rotationDeg":37},
    "geometry":{"height":220,"plateThicknessMm":6},"material":"Q235B",
    "options":{"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","planAlign":"Center","plateSurfaceType":"Plain","plateContourSerialized":RAW}}]}
class FoldedPlate90(unittest.TestCase):
    def test_geometry_radius_and_real_holes(self):
        f=parse(RAW,6,220);solid=build(f)
        exact=6*(220*100-70*30/2+190*85-math.pi*(8*8+10*10+7*7))+math.pi/4*(18**2-12**2)*220
        self.assertAlmostEqual(f.expected_volume,exact,places=7)
        self.assertAlmostEqual(solid.volume(),exact,delta=3)
        self.assertEqual(len(solid.decompose()),1)
        # Move to canonical frame independent of placement. Actual each bore is free,
        # while an offset witness cylinder intersects solid material.
        inv=f.matrix.T
        local=solid.transform(np.column_stack((inv,np.zeros(3))))
        for aw,holes in ((True,f.ha),(False,f.hb)):
            for u,v,d in holes:
                hole=Manifold.cylinder(8,d/2-.02,d/2-.02,128).translate((u,v,-4))
                x=(0,1,0);y=(0,0,-1) if aw else (1,0,0);z=(-1,0,0) if aw else (0,0,-1)
                origin=(-15,0,0) if aw else (0,0,15)
                probe=hole.transform(np.column_stack((x,y,z,origin)))
                self.assertLess((local^probe).volume(),.001)
        # Real quarter annulus radial section at mid width; no sharp substitute.
        v=np.asarray(local.to_mesh().vert_properties)[:,:3]
        curve=v[(v[:,0]<-.01)&(v[:,2]>.01)]
        self.assertGreater(len(curve),30)
        radii=np.linalg.norm(curve[:,[0,2]],axis=1)
        self.assertLess(float(np.minimum(abs(radii-12),abs(radii-18)).max()),.002)
    def test_actual_workbench_save_as(self):
        from PySide6.QtWidgets import QApplication
        from workbench.gui import ParameterEditor
        app=QApplication.instance() or QApplication([])
        with tempfile.TemporaryDirectory() as td:
            src=Path(td)/"input.dsl.json";src.write_text(json.dumps(doc()));before=src.read_bytes()
            key,p=dsl.load(src);m=dsl.build_file(src)
            self.assertEqual(engine.inspect_model(m)["valid_count"],1)
            panel=ParameterEditor();panel.load(p)
            panel._fields["PlateContourSerialized"].setText(RAW.replace("B90:12,25","B90:13.5,25"))
            panel._fields["PlateThickness"].setText("6.25")
            values=panel.values();self.assertEqual(values["PlateThickness"],6.25)
            out=Path(td)/"saved.dsl.json";dsl.save_copy(src,values,out)
            saved=dsl.read(out)["structures"][0]
            self.assertEqual(saved["geometry"],{"height":220,"plateThicknessMm":6.25})
            self.assertEqual(saved["options"]["plateContourSerialized"],RAW.replace("B90:12,25","B90:13.5,25"))
            self.assertEqual(before,src.read_bytes())
            sa=dsl.build_file(out).parts[0].solid;sb=dsl.build_preview(key,values).parts[0].solid
            self.assertLess((sa-sb).volume()+(sb-sa).volume(),.005)
            panel.deleteLater()
    def test_negative(self):
        for raw in (RAW.replace("B90:12","B90:0"),RAW.replace("25,-35","361,-35"),
                    RAW.replace("B:0,0;220","B:0,0;219"),RAW.replace("HA:50,50","HA:50,2"),
                    RAW.replace("170,40,20","60,50,20"),RAW+"|HA:9,9,4"):
            with self.assertRaises(ValueError):parse(raw,6,220)
        for h,t in ((220,1),(219,6)):
            with self.assertRaises(ValueError):parse(RAW,t,h)
        x=doc();x["structures"][0]["options"]["plateShapeMode"]="Polygon"
        with self.assertRaises(ValueError):dsl.decode(x)
if __name__=="__main__": unittest.main()
