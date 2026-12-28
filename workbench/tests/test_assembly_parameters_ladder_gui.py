import os
import unittest
from pathlib import Path
os.environ.setdefault("QT_QPA_PLATFORM","offscreen")
from PySide6.QtWidgets import QApplication
from workbench import dsl,engine
from workbench.gui import WorkbenchWindow

class LadderRecipeGuiTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app=QApplication.instance() or QApplication([])
    def test_edit_whole_ladder_recipe(self):
        p=Path(__file__).resolve().parents[2]/"dsl/industrial_access/Industrial_Access_Ladder_L2001.dsl.json"
        original=p.read_bytes()
        window=WorkbenchWindow()
        try:
            window.open_dsl(p)
            self.assertEqual(window.active_key,dsl.PARAMETRIC_ASSEMBLY_KEY)
            self.assertEqual(len(window.model.parts),16)
            self.assertTrue(window.reset.isEnabled())
            self.assertTrue(window.save_dsl_action.isEnabled())
            fields=window.parameters._fields
            self.assertEqual(fields["RungSection"].count(),4)
            fields["ClearWidth"].setText("560")
            fields["RungPitch"].setText("280")
            fields["RungSection"].setCurrentText("D32")
            window._build_active()
            self.assertTrue(window._source_modified)
            self.assertEqual(len(window.model.parts),16)
            result=engine.inspect_model(window.model,overlap_tol=.001)
            self.assertEqual(result["interference_count"],0)
            self.assertAlmostEqual(result["bounds_mm"][3]-result["bounds_mm"][0],800)
            window._reset_params()
            self.assertFalse(window._source_modified)
            self.assertEqual(p.read_bytes(),original)
        finally:window.close()
