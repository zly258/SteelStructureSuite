import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image


REPO_ROOT = Path(__file__).resolve().parents[2]
WORKBENCH_DIR = REPO_ROOT / "workbench"
VIEWPORT_SCRIPT = WORKBENCH_DIR / "workbench" / "viewport.py"


def _plate_node(node_id: str, origin, width=400.0, depth=200.0, thickness=20.0):
    hw, hd = width / 2.0, depth / 2.0
    return {
        "id": node_id,
        "structureType": "ProfileExtrusion",
        "material": "Q355B",
        "placement": {"mode": "world", "origin": list(origin)},
        "profileExtrusion": {
            "profile": [[-hw, -hd], [hw, -hd], [hw, hd], [-hw, hd]],
            "axisX": [1.0, 0.0, 0.0],
            "axisY": [0.0, 1.0, 0.0],
            "direction": [0.0, 0.0, 1.0],
            "lengthMm": thickness,
            "role": "plate",
        },
    }


def _make_dsl(structures):
    return {
        "dslVersion": "1.0.0",
        "structures": structures,
    }


def _headless_env():
    env = os.environ.copy()
    env["QT_QPA_PLATFORM"] = "offscreen"
    env.pop("DISPLAY", None)
    return env


class ViewportHeadlessCliTests(unittest.TestCase):
    def test_module_cli_renders_white_bg_png_and_valid_receipt(self):
        doc = _make_dsl([
            _plate_node("base_plate", [0.0, 0.0, 0.0], 400.0, 200.0, 20.0),
            _plate_node("top_plate", [0.0, 0.0, 20.0], 300.0, 150.0, 20.0),
        ])
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            dsl_path = tmp_dir / "connected.dsl.json"
            png_path = tmp_dir / "connected.png"
            receipt_path = tmp_dir / "connected.receipt.json"
            raw = json.dumps(doc, ensure_ascii=False, indent=2).encode("utf-8")
            dsl_path.write_bytes(raw)
            expected_sha = hashlib.sha256(raw).hexdigest()

            proc = subprocess.run(
                [
                    sys.executable,
                    "-m",
                    "workbench.viewport",
                    str(dsl_path),
                    "--out",
                    str(png_path),
                    "--receipt",
                    str(receipt_path),
                    "--mode",
                    "iso",
                    "--size",
                    "480x360",
                ],
                cwd=str(WORKBENCH_DIR),
                env=_headless_env(),
                capture_output=True,
                text=True,
            )
            self.assertEqual(proc.returncode, 0, f"stderr={proc.stderr}\nstdout={proc.stdout}")
            self.assertTrue(png_path.is_file() and png_path.stat().st_size > 0)
            self.assertTrue(receipt_path.is_file())

            with Image.open(png_path) as im:
                rgb = im.convert("RGB")
                self.assertEqual(rgb.size, (480, 360))
                # Corner background must be pure white #FFFFFF
                self.assertEqual(rgb.getpixel((0, 0)), (255, 255, 255))
                self.assertEqual(rgb.getpixel((479, 359)), (255, 255, 255))
                # Geometry must be rendered (non-white pixels present)
                extrema = rgb.getextrema()
                self.assertTrue(any(lo < 240 for lo, _ in extrema), f"Image appears blank: {extrema}")

            receipt = json.loads(receipt_path.read_text(encoding="utf-8"))
            self.assertTrue(receipt["renderBackend"].startswith("workbench.viewport.render_png"))
            self.assertEqual(receipt["sourceSha256"], expected_sha)
            self.assertEqual(receipt["parts"], 2)
            self.assertGreater(receipt["triangles"], 0)
            self.assertEqual(receipt["resolution"], [480, 360])
            self.assertEqual(receipt["background"], "#FFFFFF")
            self.assertEqual(receipt["viewMode"], "iso")
            self.assertIn("iso", receipt["camera"]["views"])
            self.assertIsNotNone(receipt["maxRealGapMm"])
            self.assertLessEqual(receipt["maxRealGapMm"], 0.1)
            self.assertTrue(receipt["connectivity"]["connected"])

    def test_script_cli_single_part_sets_explicit_null_gap_and_note(self):
        doc = _make_dsl([
            _plate_node("solo_plate", [0.0, 0.0, 0.0], 300.0, 200.0, 20.0),
        ])
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            dsl_path = tmp_dir / "solo.dsl.json"
            png_path = tmp_dir / "solo.png"
            dsl_path.write_text(json.dumps(doc), encoding="utf-8")

            proc = subprocess.run(
                [
                    sys.executable,
                    str(VIEWPORT_SCRIPT),
                    str(dsl_path),
                    "--out",
                    str(png_path),
                    "--mode",
                    "four",
                    "--size",
                    "400x300",
                ],
                cwd=str(REPO_ROOT),
                env=_headless_env(),
                capture_output=True,
                text=True,
            )
            self.assertEqual(proc.returncode, 0, f"stderr={proc.stderr}\nstdout={proc.stdout}")
            receipt_path = tmp_dir / "solo.render.json"
            self.assertTrue(png_path.is_file())
            self.assertTrue(receipt_path.is_file())
            receipt = json.loads(receipt_path.read_text(encoding="utf-8"))
            self.assertEqual(receipt["parts"], 1)
            self.assertIsNone(receipt["maxRealGapMm"])
            self.assertTrue(receipt["maxRealGapNote"])
            self.assertEqual(sorted(receipt["camera"]["views"].keys()), ["front", "iso", "side", "top"])

    def test_strict_connectivity_fails_on_disconnected_model_and_missing_file_fails(self):
        doc = _make_dsl([
            _plate_node("p1", [0.0, 0.0, 0.0], 200.0, 200.0, 20.0),
            _plate_node("p2", [0.0, 0.0, 70.0], 200.0, 200.0, 20.0),
        ])
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            dsl_path = tmp_dir / "gap.dsl.json"
            png_path = tmp_dir / "gap.png"
            dsl_path.write_text(json.dumps(doc), encoding="utf-8")

            proc = subprocess.run(
                [
                    sys.executable,
                    "-m",
                    "workbench.viewport",
                    str(dsl_path),
                    "--out",
                    str(png_path),
                    "--mode",
                    "iso",
                    "--size",
                    "320x240",
                    "--strict-connectivity",
                ],
                cwd=str(WORKBENCH_DIR),
                env=_headless_env(),
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(proc.returncode, 0)
            receipt = json.loads((tmp_dir / "gap.render.json").read_text(encoding="utf-8"))
            self.assertFalse(receipt["connectivity"]["connected"])
            self.assertAlmostEqual(receipt["maxRealGapMm"], 50.0, delta=0.5)

            bad = subprocess.run(
                [sys.executable, "-m", "workbench.viewport", str(tmp_dir / "missing.dsl.json")],
                cwd=str(WORKBENCH_DIR),
                env=_headless_env(),
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(bad.returncode, 0)


if __name__ == "__main__":
    unittest.main()
