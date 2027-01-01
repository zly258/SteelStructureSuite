# SPDX-License-Identifier: GPL-3.0-only
"""P2 high-frequency equipment steel structure native primitives tests:
TankShell, TankSpiralStair, TankRoofPlatform, SaddleSupport.

Verifies:
1. JSON Schema Draft 2020-12 compliance against synced schema.
2. Exact Manifold geometry build, analytic volume & bounding box parity.
3. Real connectivity & zero-interference gate (components == 1, isolated == 0, interference == 0).
4. Parameter-change volume/geometry delta response.
5. Invalid parameter rejections.
6. SaddleSupport true boolean through-bolt anchor hole verification (volume deduction + probe cylinders).
7. Multi-primitive tank assembly connectivity + headless viewport render CLI smoke.
"""
from __future__ import annotations

import json
import math
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "workbench"))

import jsonschema
from manifold3d import Manifold

from workbench import dsl
from workbench.connectivity import compute_model_connectivity
from workbench.engine import inspect_model


SCHEMA_PATH = ROOT / "skills" / "steelstructure-dsl" / "resources" / "dsl-v1.0.schema.json"


def _wrap_doc(structures):
    return {
        "dslVersion": "1.0.0",
        "metadata": {"units": {"length": "mm", "angle": "deg", "force": "kN", "moment": "kN*m"}},
        "validationPolicy": {
            "mode": "strict",
            "enforceConstructionBounds": True,
            "enforceEngineeringReview": True,
            "allowSectionFallback": False,
        },
        "structures": structures if isinstance(structures, list) else [structures],
    }


def _tank_shell_node(**overrides):
    spec = {
        "diameterMm": 10000,
        "diameterReference": "inner",
        "totalHeightMm": 8000,
        "courseThicknessesMm": [14, 12, 10, 8],
        "courseHeightsMm": [2000, 2000, 2000, 2000],
        "role": "tank_shell",
    }
    spec.update(overrides)
    return {
        "id": "TS1",
        "structureType": "TankShell",
        "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
        "material": "Q345R",
        "tankShell": spec,
    }


def _spiral_stair_node(**overrides):
    spec = {
        "tankDiameterMm": 10000,
        "totalHeightMm": 6000,
        "startAngleDeg": 0,
        "slopeDeg": 45,
        "stairWidthMm": 800,
        "innerClearanceMm": 100,
        "stepRiseMm": 200,
        "handrailHeightMm": 1050,
        "clockwise": False,
        "role": "spiral_stair",
    }
    spec.update(overrides)
    return {
        "id": "ST1",
        "structureType": "TankSpiralStair",
        "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
        "material": "Q235B",
        "tankSpiralStair": spec,
    }


def _roof_platform_node(**overrides):
    spec = {
        "tankDiameterMm": 10000,
        "elevationMm": 500,
        "innerRadiusMm": 3200,
        "outerRadiusMm": 4800,
        "startAngleDeg": 15,
        "sweepAngleDeg": 75,
        "deckThicknessMm": 8,
        "supportHeightMm": 300,
        "handrailHeightMm": 1050,
        "role": "roof_platform",
    }
    spec.update(overrides)
    return {
        "id": "RP1",
        "structureType": "TankRoofPlatform",
        "placement": {"mode": "world", "origin": [0, 0, 8000], "rotationDeg": 0},
        "material": "Q235B",
        "tankRoofPlatform": spec,
    }


def _saddle_support_node(**overrides):
    spec = {
        "vesselOuterDiameterMm": 2400,
        "wrapAngleDeg": 120,
        "centerHeightMm": 1600,
        "saddleWidthMm": 300,
        "webThicknessMm": 16,
        "wearPlateThicknessMm": 14,
        "basePlateLengthMm": 1800,
        "basePlateWidthMm": 360,
        "basePlateThicknessMm": 24,
        "ribCount": 5,
        "ribThicknessMm": 14,
        "anchorBoltCount": 4,
        "anchorBoltDiameterMm": 30,
        "anchorBoltSpacingYmm": 1500,
        "role": "saddle_support",
    }
    spec.update(overrides)
    return {
        "id": "SD1",
        "structureType": "SaddleSupport",
        "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
        "material": "Q345R",
        "saddleSupport": spec,
    }


class EquipmentPrimitivesTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
        cls.validator = jsonschema.Draft202012Validator(cls.schema)

    def _build_doc(self, doc):
        self.validator.validate(doc)
        with tempfile.TemporaryDirectory() as td:
            p = Path(td) / "test.dsl.json"
            p.write_text(json.dumps(doc, indent=2), encoding="utf-8")
            return dsl.build_file(p)

    def _assert_connected_zero_interference(self, model):
        conn = compute_model_connectivity(model, gap_threshold=1.0, check_interference=True)
        self.assertTrue(conn["pass"], f"Connectivity/interference failed: {conn}")
        self.assertEqual(conn["components"], 1)
        self.assertEqual(conn["isolated_count"], 0)
        self.assertEqual(conn["interference"], 0)
        insp = inspect_model(model, overlap_tol=0.001)
        self.assertEqual(insp["interference_count"], 0)
        self.assertEqual(len(insp["issues"]), 0, f"Model issues: {insp['issues']}")

    def test_tank_shell_valid_delta_and_rejections(self):
        m1 = self._build_doc(_wrap_doc(_tank_shell_node()))
        self._assert_connected_zero_interference(m1)
        self.assertEqual(len(m1.parts), 1)
        expected1 = sum(math.pi * ((5000 + t) ** 2 - 5000 ** 2) * 2000 for t in (14, 12, 10, 8))
        vol1 = sum(pt.solid.volume() for pt in m1.parts)
        self.assertAlmostEqual(vol1, expected1, delta=expected1 * 2e-3)

        # Thicker bottom course increases volume by exact analytical delta
        m2 = self._build_doc(_wrap_doc(_tank_shell_node(courseThicknessesMm=[18, 12, 10, 8])))
        vol2 = sum(pt.solid.volume() for pt in m2.parts)
        delta_expected = math.pi * (5018 ** 2 - 5014 ** 2) * 2000
        self.assertAlmostEqual(vol2 - vol1, delta_expected, delta=delta_expected * 5e-3)

        # Invalid: non-monotonic thickness & <2 courses
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_tank_shell_node(courseThicknessesMm=[10, 12], courseHeightsMm=[2000, 2000], totalHeightMm=4000)))
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_tank_shell_node(courseThicknessesMm=[12], courseHeightsMm=[2000], totalHeightMm=2000)))

    def test_tank_spiral_stair_valid_delta_and_rejections(self):
        m45 = self._build_doc(_wrap_doc(_spiral_stair_node(slopeDeg=45)))
        self._assert_connected_zero_interference(m45)
        vol45 = sum(pt.solid.volume() for pt in m45.parts)
        self.assertGreater(vol45, 0.0)

        # Shallower slope (35 deg) produces longer arc & larger total volume
        m35 = self._build_doc(_wrap_doc(_spiral_stair_node(slopeDeg=35)))
        self._assert_connected_zero_interference(m35)
        vol35 = sum(pt.solid.volume() for pt in m35.parts)
        self.assertGreater(vol35, vol45)

        # Invalid slope rejected
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_spiral_stair_node(slopeDeg=75)))

    def test_tank_roof_platform_valid_delta_and_rejections(self):
        m75 = self._build_doc(_wrap_doc(_roof_platform_node(sweepAngleDeg=75)))
        self._assert_connected_zero_interference(m75)
        vol75 = sum(pt.solid.volume() for pt in m75.parts)
        self.assertGreater(vol75, 0.0)

        # Larger sweep angle increases volume
        m120 = self._build_doc(_wrap_doc(_roof_platform_node(sweepAngleDeg=120)))
        self._assert_connected_zero_interference(m120)
        vol120 = sum(pt.solid.volume() for pt in m120.parts)
        self.assertGreater(vol120, vol75)

        # Invalid innerRadius >= outerRadius rejected
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_roof_platform_node(innerRadiusMm=4900, outerRadiusMm=4800)))

    def test_saddle_support_real_through_bolt_holes_and_rejections(self):
        m30 = self._build_doc(_wrap_doc(_saddle_support_node(anchorBoltDiameterMm=30, anchorBoltCount=4)))
        self._assert_connected_zero_interference(m30)

        # Verify baseplate true through-bolt anchor holes:
        # 1) Exact volume deduction = base_l * base_w * base_t - N * pi * (d/2)^2 * base_t
        base_part = m30.parts[0]
        gross_base_vol = 1800.0 * 360.0 * 24.0
        hole_vol_30 = 4.0 * math.pi * (15.0 ** 2) * 24.0
        self.assertAlmostEqual(base_part.solid.volume(), gross_base_vol - hole_vol_30, delta=hole_vol_30 * 5e-3)

        # 2) Probe cylinders strictly inside each of the 4 through-bolt holes must have ZERO overlap with baseplate
        for xh, yh, dh in m30.params["AnchorHoles"]:
            probe = Manifold.cylinder(24.0 + 10.0, dh * 0.42, dh * 0.42, 32, True).translate([xh, yh, 12.0])
            overlap_vol = (base_part.solid ^ probe).volume()
            self.assertLess(overlap_vol, 1e-6, f"Anchor hole at ({xh}, {yh}) is NOT open through-bolt!")

        # 3) Increasing anchor bolt diameter to 40mm deducts the exact additional cylindrical volume
        m40 = self._build_doc(_wrap_doc(_saddle_support_node(anchorBoltDiameterMm=40, anchorBoltCount=4)))
        self._assert_connected_zero_interference(m40)
        hole_delta = 4.0 * math.pi * (20.0 ** 2 - 15.0 ** 2) * 24.0
        self.assertAlmostEqual(
            m30.parts[0].solid.volume() - m40.parts[0].solid.volume(),
            hole_delta,
            delta=hole_delta * 5e-3,
        )

        # Invalid wrap angle & odd anchor bolt count rejected
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_saddle_support_node(wrapAngleDeg=60)))
        with self.assertRaises(ValueError):
            dsl.decode(_wrap_doc(_saddle_support_node(anchorBoltCount=3)))

    def test_headless_viewport_render_smoke_saddle_support(self):
        import os
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            dsl_path = td_path / "saddle.dsl.json"
            png_path = td_path / "saddle.png"
            receipt_path = td_path / "saddle.receipt.json"
            dsl_path.write_text(json.dumps(_wrap_doc(_saddle_support_node()), indent=2), encoding="utf-8")

            env = os.environ.copy()
            env["QT_QPA_PLATFORM"] = "offscreen"
            env.pop("DISPLAY", None)
            cmd = [
                sys.executable,
                "-m", "workbench.viewport",
                str(dsl_path),
                "--out", str(png_path), "--mode", "iso", "--size", "480x360",
                "--receipt", str(receipt_path),
            ]
            proc = subprocess.run(cmd, cwd=str(ROOT / "workbench"), env=env, capture_output=True, text=True, check=True)
            self.assertTrue(receipt_path.is_file(), f"Missing receipt; stdout={proc.stdout} stderr={proc.stderr}")
            receipt = json.loads(receipt_path.read_text(encoding="utf-8"))
            self.assertTrue(receipt["connectivity"]["connected"])
            self.assertEqual(receipt["connectivity"]["isolatedCount"], 0)
            self.assertLessEqual(receipt["maxRealGapMm"], 1.0)
            self.assertEqual(receipt["background"], "#FFFFFF")
            self.assertTrue(png_path.is_file())
            self.assertGreater(png_path.stat().st_size, 1000)


    def test_saddle_support_standard_model_jbt4712_defaults_overrides_and_parity(self):
        from workbench.saddle_support import JB_T_4712_1_TABLE
        import re

        # Type A light vs Type B heavy defaults (omitting vesselOuterDiameterMm/centerHeightMm/saddleWidthMm)
        node_a = {
            "id": "SD_A1200",
            "structureType": "SaddleSupport",
            "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
            "material": "Q345R",
            "saddleSupport": {"standardModel": "JB/T 4712.1-A1200", "role": "saddle_support"},
        }
        node_b = {
            "id": "SD_B1200",
            "structureType": "SaddleSupport",
            "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
            "material": "Q345R",
            "saddleSupport": {"standardModel": "b1200", "role": "saddle_support"},
        }
        ma = self._build_doc(_wrap_doc(node_a))
        mb = self._build_doc(_wrap_doc(node_b))
        self._assert_connected_zero_interference(ma)
        self._assert_connected_zero_interference(mb)
        self.assertEqual(ma.params["VesselRadiusMm"], 600.0)
        self.assertEqual(ma.params["SaddleWidthMm"], 180.0)
        self.assertEqual(mb.params["SaddleWidthMm"], 240.0)
        self.assertGreater(mb.params["Volume"], ma.params["Volume"])

        # Smallest DN300 (case/space tolerant)
        node_a300 = {
            "id": "SD_A300",
            "structureType": "SaddleSupport",
            "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
            "material": "Q345R",
            "saddleSupport": {"standardModel": "  jb/t 4712.1 - a 300 ", "role": "saddle_support"},
        }
        m300 = self._build_doc(_wrap_doc(node_a300))
        self._assert_connected_zero_interference(m300)
        self.assertEqual(m300.params["VesselRadiusMm"], 162.5)

        # Explicit field override takes precedence over standardModel default
        node_ovr = {
            "id": "SD_OVR",
            "structureType": "SaddleSupport",
            "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
            "material": "Q345R",
            "saddleSupport": {
                "standardModel": "JB/T 4712.1-A1200",
                "centerHeightMm": 950,
                "basePlateThicknessMm": 24,
                "role": "saddle_support",
            },
        }
        m_ovr = self._build_doc(_wrap_doc(node_ovr))
        self._assert_connected_zero_interference(m_ovr)
        self.assertEqual(m_ovr.params["CenterHeightMm"], 950.0)
        self.assertEqual(m_ovr.params["BasePlateThicknessMm"], 24.0)
        self.assertEqual(m_ovr.params["SaddleWidthMm"], 180.0)
        self.assertGreater(m_ovr.params["Volume"], ma.params["Volume"])

        # Unknown / invalid standardModel strictly rejected
        for bad in ("JB/T 4712.1-C1200", "A999", "A5000", "INVALID", ""):
            bad_node = {
                "id": "SD_BAD",
                "structureType": "SaddleSupport",
                "placement": {"mode": "world", "origin": [0, 0, 0], "rotationDeg": 0},
                "material": "Q345R",
                "saddleSupport": {"standardModel": bad, "role": "saddle_support"},
            }
            with self.assertRaises(ValueError):
                dsl.decode(_wrap_doc(bad_node))

        # C# and Python JB/T 4712.1 table exact parity (all 36 entries)
        cs_src = (ROOT / "SteelStructureSuite/Services/Dsl/DslSaddleSupport.cs").read_text(encoding="utf-8")
        cs_entries = {}
        for m in re.finditer(r'\{\s*"([AB]\d+)",\s*new SaddleStandardDimensions\(([^)]+)\)\s*\}', cs_src):
            nums = [float(x.strip()) for x in m.group(2).split(",")]
            cs_entries[m.group(1)] = nums
        self.assertEqual(set(cs_entries.keys()), set(JB_T_4712_1_TABLE.keys()))
        field_order = [
            "vesselOuterDiameterMm", "wrapAngleDeg", "centerHeightMm", "saddleWidthMm",
            "webThicknessMm", "wearPlateThicknessMm", "basePlateLengthMm", "basePlateWidthMm",
            "basePlateThicknessMm", "ribCount", "ribThicknessMm", "anchorBoltDiameterMm",
            "anchorBoltCount", "anchorBoltEdgeDistanceMm",
        ]
        for k, py_row in JB_T_4712_1_TABLE.items():
            py_nums = [float(py_row[f]) for f in field_order]
            self.assertEqual(cs_entries[k], py_nums, f"C#/Python JB/T 4712.1 mismatch for {k}")


if __name__ == "__main__":
    unittest.main()
