"""Headless checks for real-mesh rendering and read-only composed DSL."""
import json
import os
import tempfile
import unittest
from pathlib import Path
os.environ.setdefault("QT_QPA_PLATFORM","offscreen")
from PySide6.QtWidgets import QApplication
from PySide6.QtGui import QImage
from workbench import dsl,engine
from workbench.viewport import MeshScene,prepare_model,_software_image,render_png
from workbench.gui import WorkbenchWindow

class DrawingRenderTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app=QApplication.instance() or QApplication([])

    def test_long_member_end_view_adaptive_detail_fit(self):
        m=engine.build("LinearSteelMember",{"ColumnSection":"L70x70x7","Span":12000,"EndPointOffsetZ":0})
        scene=MeshScene();scene.set_dimensions(800,600);scene.set_mode("four")
        scene.replace(prepare_model(m))
        im=_software_image(scene,800,600,verify=True,supersample=2)
        self.assertFalse(im.isNull())
        self.assertIn("side",scene.detail_views)
        self.assertEqual(im.width(),800)
        self.assertEqual(im.height(),600)
        # Only rendering camera fit changed; exact physical length unchanged.
        self.assertAlmostEqual(m.parts[0].solid.bounding_box()[3]-m.parts[0].solid.bounding_box()[0],12000)

    def test_multi_world_structure_gui_readonly(self):
        base={"id":"plate1","structureType":"SteelPlate",
              "geometry":{"span":125.0,"length":80.0,"height":3.2,"plateThicknessMm":3.2},
              "options":{"baseType":"None"}}
        other={**base,"id":"plate2","placement":{"mode":"world","origin":[200,0,0]}}
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp)/"scene.dsl.json"
            p.write_text(json.dumps({"dslVersion":"1.0.0","validationPolicy":dsl.STRICT,"structures":[base,other]}))
            window=WorkbenchWindow()
            window.open_dsl(p)
            self.assertEqual(window.active_key,dsl.ASSEMBLY_KEY)
            self.assertIsNotNone(window.model)
            self.assertEqual(len(window.model.parts),2)
            self.assertFalse(window.save_dsl_action.isEnabled())
            self.assertFalse(window.reset.isEnabled())
            self.assertTrue(window.rebuild.isEnabled())
            window.close()
    def test_fhwa_recipe_gui_edit_rebuild_reset(self):
        path=next((Path(__file__).resolve().parents[2]/"workbench/tests/fixtures/archived_cases/industrial_grids").glob("Welded_Steel_Grid_Dual_Units.dsl.json"))
        source=path.read_bytes()
        window=WorkbenchWindow()
        try:
            window.open_dsl(path)
            self.assertEqual(window.active_key,dsl.PARAMETRIC_ASSEMBLY_KEY)
            self.assertEqual(len(window.model.parts),35)
            self.assertTrue(window.reset.isEnabled())
            self.assertTrue(window.save_dsl_action.isEnabled())
            self.assertEqual(window.parameters._fields["BeamSection"].count(),2)
            window.parameters._fields["BeamSection"].setCurrentText("HN300x150x6.5x9")
            window.parameters._fields["RailSection"].setCurrentText("SHS80x80x5")
            window.parameters._fields["BeamLength"].setText("2400")
            window.parameters._fields["RailCount"].setText("16")
            window.parameters._fields["AWidth"].setText("2100")
            window._build_active()
            self.assertIsNotNone(window.model)
            self.assertTrue(window._source_modified)
            self.assertEqual(len(window.model.parts),41)
            report=engine.inspect_model(window.model,overlap_tol=0.001)
            self.assertEqual(report["interference_count"],0)
            self.assertAlmostEqual(window.model.parts[0].solid.bounding_box()[4],2400)
            window._reset_params()
            self.assertFalse(window._source_modified)
            self.assertEqual(len(window.model.parts),35)
            self.assertEqual(path.read_bytes(),source)
        finally:
            window.close()

if __name__=="__main__":unittest.main()
