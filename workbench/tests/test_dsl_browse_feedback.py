"""Exercise the real workbench browser without a Windows/GL display."""
import json
import os
from pathlib import Path
import tempfile
import unittest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
from PySide6.QtWidgets import QApplication
from workbench import dsl
from workbench.gui import WorkbenchWindow


class BrowseFeedbackTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app = QApplication.instance() or QApplication([])

    def test_normal_browse_and_edit_are_quiet_but_keep_review_and_json(self):
        source = Path(__file__).resolve().parents[2] / "dsl" / "industrial_access" / "Vertical_Access_Ladder_16Parts.dsl.json"
        before = source.read_bytes()
        w = WorkbenchWindow()
        try:
            w.open_dsl(source)
            self.assertEqual(w.model_title.text(), "Vertical_Access_Ladder_16Parts")
            self.assertIn(str(source), w.model_title.toolTip())
            self.assertIn("未经工程校核", w.model_info.text())
            self.assertEqual(w.statusBar().currentMessage(), "")
            self.assertEqual(json.loads(w.report_text.toPlainText())["part_count"], len(w.model.parts))
            self.assertTrue(w.batch_button.isEnabled())
            w.parameters._fields["ClearWidth"].setText("560")
            w._build_active()
            self.assertIn("参数预览", w.model_info.text())
            self.assertEqual(w.statusBar().currentMessage(), "")
            self.assertEqual(json.loads(w.report_text.toPlainText())["interference_count"], 0)
            self.assertEqual(source.read_bytes(), before)
            w._reset_params()
            self.assertNotIn("参数预览", w.model_info.text())
        finally:
            w.close()

    def test_invalid_browse_still_opens_full_error_report(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "broken.dsl.json"
            path.write_text('{"dslVersion":"bad","structures":[]}', encoding="utf-8")
            w = WorkbenchWindow()
            try:
                w.open_dsl(path)
                self.assertIsNone(w.model)
                self.assertEqual(w.tabs.currentIndex(), 2)
                self.assertIn("失败", w.report_status.text())
                self.assertTrue(w.report_text.toPlainText().strip())
                self.assertFalse(w.save_png.isEnabled())
                self.assertEqual(w.statusBar().currentMessage(), "")
            finally:
                w.close()

    def test_advanced_display_hidden_by_default_but_available(self):
        w = WorkbenchWindow()
        try:
            w.show()
            self.app.processEvents()
            self.assertEqual(w.source_tabs.currentIndex(), 0)
            self.assertTrue(w.explode.isHidden())
            self.assertTrue(w.clip_axis.isHidden())
            w.catalog_view_action.trigger()
            self.assertEqual(w.source_tabs.currentIndex(), 1)
            w.dsl_view_action.trigger()
            self.assertEqual(w.source_tabs.currentIndex(), 0)
            w.advanced_view_action.setChecked(True)
            self.assertFalse(w.explode.isHidden())
            w.explode.setValue(35)
            w.clip_axis.setCurrentIndex(1)
            w.edge_toggle.setChecked(False)
            w.advanced_view_action.setChecked(False)
            self.assertTrue(w.explode.isHidden())
            self.assertEqual(w.explode.value(), 0)
            self.assertEqual(w.clip_axis.currentIndex(), 0)
            self.assertTrue(w.edge_toggle.isChecked())
            self.assertEqual(w.export_png_action.isEnabled(), w.save_png.isEnabled())
        finally:
            w.close()
