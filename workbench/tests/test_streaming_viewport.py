"""Verify bounded-memory software rendering on the exact same source triangles."""
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import numpy as np
from manifold3d import Manifold
from PySide6.QtWidgets import QApplication
from workbench import viewport as view


class StreamingViewportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.application=QApplication.instance() or QApplication([])

    def model(self):
        return SimpleNamespace(parts=[
            SimpleNamespace(id='stock-A',solid=Manifold.cube((10,20,35)),color=(.25,.5,.75)),
            SimpleNamespace(id='stock-B',solid=Manifold.cylinder(20,8,3,96).translate((20,15,0)),color=(.7,.55,.3))])

    def test_streaming_matches_exact_raster_including_edges_and_clipping(self):
        scene=view.MeshScene();scene.set_dimensions(512,384);scene.set_mode('iso');scene.replace(view.prepare_model(self.model()))
        for clip in (None,'x'):
            scene.set_clip(clip,.45)
            legacy,legacy_count=view._paint_buffer(scene,'iso',512,384)
            with patch.object(scene,'pack',side_effect=AssertionError('full packed mesh allocation prohibited')):
                streamed,count=view._paint_buffer(scene,'iso',512,384,force_stream=True)
            self.assertEqual(count,legacy_count)
            np.testing.assert_array_equal(streamed,legacy)

    def test_stream_export_avoids_full_mesh_pack_and_preserves_aa_png(self):
        with tempfile.TemporaryDirectory() as tmp:
            normal=Path(tmp)/'normal.png';stream=Path(tmp)/'streamed.png'
            view.render_png(self.model(),normal,mode='iso',size=(512,384))
            with patch.object(view,'_STREAM_TRIANGLE_THRESHOLD',1),patch.object(view.MeshScene,'pack',side_effect=AssertionError('full pack prohibited')):
                view.render_png(self.model(),stream,mode='iso',size=(512,384))
            self.assertEqual(normal.read_bytes(),stream.read_bytes())
