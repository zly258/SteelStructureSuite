"""Unit tests for dynamic debounced/async workbench parameter preview."""
import os
import time
import unittest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtWidgets import QApplication

from workbench.preview_scheduler import PreviewScheduler, parameter_signature
from workbench.gui import ParameterEditor, WorkbenchWindow


class PreviewSchedulerLogicTests(unittest.TestCase):
    def test_fifty_rapid_changes_coalesce_to_single_execution(self):
        clock = [1000]
        sched = PreviewScheduler(debounce_ms=220, clock_ms=lambda: clock[0])

        for i in range(1, 51):
            clock[0] += 15
            sched.request({"span": 1000 + i}, f"sig-{i}")
            self.assertIsNone(sched.take_due())

        self.assertEqual(sched.execution_count, 0)
        self.assertTrue(sched.has_pending)
        self.assertEqual(sched.next_delay_ms(), 220)

        clock[0] += 219
        self.assertIsNone(sched.take_due())
        clock[0] += 1

        work = sched.take_due()
        self.assertIsNotNone(work)
        self.assertEqual(work.payload["span"], 1050)
        self.assertEqual(sched.execution_count, 1)
        self.assertTrue(sched.is_running)

        self.assertTrue(sched.complete(work.version, "model-50"))
        self.assertEqual(sched.state, "applied")
        self.assertEqual(sched.last_applied_result, "model-50")
        self.assertEqual(sched.superseded_count, 49)

    def test_same_signature_deduplicated_across_states(self):
        clock = [0]
        sched = PreviewScheduler(debounce_ms=100, clock_ms=lambda: clock[0])

        v1 = sched.request("p1", "sig-same")
        v2 = sched.request("p1", "sig-same")
        self.assertEqual(v1, v2)
        self.assertEqual(sched.dedup_skip_count, 1)

        clock[0] = 100
        work = sched.take_due()
        self.assertIsNotNone(work)

        # Running with same signature -> dedup
        v3 = sched.request("p1", "sig-same")
        self.assertEqual(v3, work.version)
        self.assertFalse(sched.has_pending)
        self.assertEqual(sched.dedup_skip_count, 2)

        self.assertTrue(sched.complete(work.version, "res-1"))

        # Already applied with same signature -> dedup
        v4 = sched.request("p1", "sig-same")
        self.assertEqual(v4, work.version)
        self.assertFalse(sched.has_pending)
        self.assertEqual(sched.execution_count, 1)
        self.assertEqual(sched.dedup_skip_count, 3)

    def test_latest_wins_discards_stale_in_flight_result(self):
        clock = [0]
        sched = PreviewScheduler(debounce_ms=100, clock_ms=lambda: clock[0])

        sched.request("v1", "sig-1", immediate=True)
        w1 = sched.take_due()
        self.assertIsNotNone(w1)

        # Newer request arrives while w1 is running
        clock[0] = 50
        v2 = sched.request("v2", "sig-2")
        clock[0] = 200
        # Single-worker invariant: cannot dequeue w2 while w1 is running
        self.assertIsNone(sched.take_due())

        # Stale w1 finishes -> discarded
        self.assertFalse(sched.complete(w1.version, "stale-model"))
        self.assertFalse(sched.has_applied)

        # Now w2 can start and apply
        w2 = sched.take_due()
        self.assertIsNotNone(w2)
        self.assertEqual(w2.version, v2)
        self.assertEqual(w2.payload, "v2")
        self.assertTrue(sched.complete(w2.version, "fresh-model"))
        self.assertEqual(sched.last_applied_result, "fresh-model")

    def test_failure_preserves_last_successful_result(self):
        clock = [0]
        sched = PreviewScheduler(debounce_ms=50, clock_ms=lambda: clock[0])

        sched.request("ok", "sig-ok", immediate=True)
        w1 = sched.take_due()
        self.assertTrue(sched.complete(w1.version, "good-model"))

        sched.request("bad", "sig-bad", immediate=True)
        w2 = sched.take_due()
        self.assertTrue(sched.fail(w2.version, ValueError("boom")))
        self.assertEqual(sched.state, "failed")
        self.assertTrue(sched.has_applied)
        self.assertEqual(sched.last_applied_result, "good-model")
        self.assertEqual(sched.last_applied_signature, "sig-ok")

    def test_parameter_signature_deterministic(self):
        s1 = parameter_signature("LinearSteelMember", None, {"Span": 3000, "ColumnSection": "HW200x200x8x12"})
        s2 = parameter_signature("LinearSteelMember", None, {"ColumnSection": "HW200x200x8x12", "Span": 3000})
        s3 = parameter_signature("LinearSteelMember", None, {"Span": 3500, "ColumnSection": "HW200x200x8x12"})
        self.assertEqual(s1, s2)
        self.assertNotEqual(s1, s3)


class WorkbenchDynamicPreviewGuiTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app = QApplication.instance() or QApplication([])

    def _wait_until(self, predicate, timeout_s=3.0):
        deadline = time.monotonic() + timeout_s
        while time.monotonic() < deadline:
            self.app.processEvents()
            if predicate():
                return True
            time.sleep(0.01)
        self.app.processEvents()
        return predicate()

    def test_parameter_editor_emits_only_after_load(self):
        editor = ParameterEditor()
        events = []
        editor.parametersChanged.connect(lambda: events.append(1))
        editor.load({"Span": 3000.0, "Flag": False})
        self.assertEqual(len(events), 0)
        editor._fields["Span"].setText("3200")
        self.assertGreaterEqual(len(events), 1)

    def test_auto_preview_updates_model_preserves_view_and_keeps_last_good_on_error(self):
        window = WorkbenchWindow()
        try:
            # Speed up debounce in test so it completes deterministically in milliseconds
            window._preview_scheduler = PreviewScheduler(debounce_ms=25)
            window._show_type("LinearSteelMember", build_now=True)
            self.assertIsNotNone(window.model)
            initial_model = window.model

            # Set clip state and verify auto-preview preserves it
            window.clip_axis.setCurrentIndex(1)  # X axis
            window.clip_position.setValue(40)
            window._update_clip()
            self.assertEqual(window.viewport.scene.clip_axis, "x")

            # Rapid edits without clicking "重新建模" -> should coalesce and auto-rebuild
            span_edit = window.parameters._fields["Span"]
            for v in ("3100", "3200", "3300", "4500"):
                span_edit.setText(v)

            ok = self._wait_until(lambda: window.model is not None and window.model is not initial_model, timeout_s=3.0)
            self.assertTrue(ok, "Auto-preview did not apply updated model")
            bb = window.model.parts[0].solid.bounding_box()
            self.assertAlmostEqual(bb[3] - bb[0], 4500.0, delta=1.0)
            self.assertEqual(window.viewport.scene.clip_axis, "x")
            self.assertEqual(window._preview_scheduler.execution_count, 1)

            # Same value again -> deduplicated, no extra build
            good_model = window.model
            span_edit.setText("4500")
            self._wait_until(lambda: not window._preview_scheduler.has_pending, timeout_s=0.15)
            self.assertEqual(window._preview_scheduler.execution_count, 1)
            self.assertIs(window.model, good_model)

            # Invalid input -> must preserve last good model and not clear viewport
            span_edit.setText("not-a-number")
            self.app.processEvents()
            self.assertIs(window.model, good_model)
            self.assertIn("保留上次模型", window.report_status.text())

            # Suppress auto-preview during batch running
            window._batch_running = True
            span_edit.setText("5200")
            self.app.processEvents()
            self.assertFalse(window._preview_scheduler.has_pending)
            window._batch_running = False
        finally:
            window.close()


if __name__ == "__main__":
    unittest.main()
