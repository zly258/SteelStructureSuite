# SPDX-License-Identifier: GPL-3.0-only
"""Regression tests for Phase 2 vectorized rasterizer, _path_plate, connectivity, and headless render_png."""
from __future__ import annotations

import hashlib
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
WORKBENCH = ROOT / "workbench"
if str(WORKBENCH) not in sys.path:
    sys.path.insert(0, str(WORKBENCH))

from workbench import connectivity, dsl, viewport


def _scalar_raster_edges_ref(rgb, depth, edges, cam, clip):
    if not len(edges):
        return
    height, width = depth.shape
    projected, ez = viewport._project(edges, cam, width, height)
    epsilon = max(cam.half_depth * 1e-7, cam.half_height / max(height, 1) * 0.40, 1e-8)
    for j, (q0, q1) in enumerate(projected):
        if np.any(np.maximum(q0, q1) < [0, 0]) or np.any(np.minimum(q0, q1) > [width, height]):
            continue
        count = max(2, min((width + height) * 2, int(np.ceil(np.max(abs(q1 - q0)) * 1.5)) + 1))
        t = np.linspace(0, 1, count)
        qq = q0[None, :] + t[:, None] * (q1 - q0)
        xx = np.floor(qq[:, 0]).astype(int)
        yy = np.floor(qq[:, 1]).astype(int)
        ze = ez[j, 0] + t * (ez[j, 1] - ez[j, 0])
        good = (xx >= 0) & (xx < width) & (yy >= 0) & (yy < height)
        if clip:
            idx, level = clip
            good &= (edges[j, 0, idx] + t * (edges[j, 1, idx] - edges[j, 0, idx]) >= level)
        xx, yy, ze = xx[good], yy[good], ze[good]
        v = ze >= depth[yy, xx] - epsilon
        rgb[yy[v], xx[v]] = np.array([38, 47, 55], np.uint8)


class ViewportPerformanceAndParityTests(unittest.TestCase):
    def test_vectorized_edges_match_scalar_reference_with_and_without_clip(self):
        rng = np.random.default_rng(42)
        h, w = 240, 320
        from types import SimpleNamespace
        scene = viewport.MeshScene()
        scene.set_dimensions(w, h)
        scene.replace({"box": SimpleNamespace(low=np.array([-100.0, -75.0, -100.0]), high=np.array([100.0, 75.0, 100.0]))})
        cam = scene.cameras["iso"]
        edges = rng.uniform(-120.0, 120.0, size=(300, 2, 3))
        base_depth = rng.uniform(-50.0, 50.0, size=(h, w))

        for clip in (None, (2, -10.0)):
            rgb_vec = np.full((h, w, 3), 255, np.uint8)
            rgb_ref = np.full((h, w, 3), 255, np.uint8)
            viewport._raster_edges(rgb_vec, base_depth, edges, cam, clip)
            _scalar_raster_edges_ref(rgb_ref, base_depth, edges, cam, clip)
            self.assertTrue(np.array_equal(rgb_vec, rgb_ref), f"Edge mismatch for clip={clip}")

    def test_fixed_example_png_deterministic_hash(self):
        example = ROOT / "skills" / "steelstructure-dsl" / "resources" / "example.dsl.json"
        model = dsl.build_file(example)
        with tempfile.TemporaryDirectory() as tmp:
            p1 = Path(tmp) / "a.png"
            p2 = Path(tmp) / "b.png"
            viewport.render_png(model, p1, mode="four", size=(800, 600))
            viewport.render_png(model, p2, mode="four", size=(800, 600))
            h1 = hashlib.sha256(p1.read_bytes()).hexdigest()
            h2 = hashlib.sha256(p2.read_bytes()).hexdigest()
            self.assertEqual(h1, h2)

    def test_render_png_auto_creates_offscreen_qguiapplication(self):
        example = ROOT / "skills" / "steelstructure-dsl" / "resources" / "example.dsl.json"
        with tempfile.TemporaryDirectory() as tmp:
            out_png = Path(tmp) / "direct.png"
            code = (
                "from pathlib import Path\n"
                "from workbench import dsl, viewport\n"
                f"m = dsl.build_file(Path({str(example)!r}))\n"
                f"viewport.render_png(m, Path({str(out_png)!r}), mode='iso', size=(320, 240))\n"
            )
            env = os.environ.copy()
            env.pop("QT_QPA_PLATFORM", None)
            env["PYTHONPATH"] = str(WORKBENCH)
            res = subprocess.run([sys.executable, "-c", code], env=env, capture_output=True, text=True)
            self.assertEqual(res.returncode, 0, f"stderr={res.stderr}")
            self.assertTrue(out_png.is_file() and out_png.stat().st_size > 1000)

    def test_path_plate_vectorized_self_intersection_rejected(self):
        # Crossing figure-8 path must still raise the exact self-intersection message
        with self.assertRaises(ValueError) as ctx:
            dsl._path_plate("0,0;100,0;100,100;50,100;50,-50", 8.0, 50.0)
        self.assertIn("弯板轮廓自交", str(ctx.exception))

        # Valid bent plate still builds cleanly
        solid = dsl._path_plate("0,0;100,0;100,100", 8.0, 50.0)
        self.assertGreater(solid.volume(), 0.0)

    def test_caged_ladder_connectivity_exact_and_deterministic(self):
        ladder = ROOT / "dsl" / "industrial_access" / "Caged_Access_Ladder_51Parts.dsl.json"
        model = dsl.build_file(ladder)
        conn = connectivity.compute_model_connectivity(model)
        self.assertEqual(conn["parts"], 51)
        self.assertEqual(conn["components"], 22)
        self.assertEqual(conn["contacts_within_threshold"], 61)
        self.assertAlmostEqual(conn["max_real_gap_mm"], 1.587, places=3)


if __name__ == "__main__":
    unittest.main()
