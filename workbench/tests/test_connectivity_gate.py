# SPDX-License-Identifier: GPL-3.0-only
"""Real Manifold surface connectivity hard-gate tests (tools/scan_dsl_connectivity.py)."""
from __future__ import annotations

import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path
import unittest

from workbench.connectivity import bbox_gap, compute_model_connectivity
from workbench import dsl

ROOT = Path(__file__).resolve().parents[2]
SCAN_SCRIPT = ROOT / "tools" / "scan_dsl_connectivity.py"


def _plate_node(node_id: str, origin, profile, length_mm: float = 10.0):
    return {
        "id": node_id,
        "structureType": "ProfileExtrusion",
        "material": "Q355B",
        "placement": {"mode": "world", "origin": list(origin)},
        "profileExtrusion": {
            "profile": profile,
            "axisX": [1.0, 0.0, 0.0],
            "axisY": [0.0, 1.0, 0.0],
            "direction": [0.0, 0.0, 1.0],
            "lengthMm": length_mm,
            "role": "plate",
        },
    }


def _dsl_doc(structures):
    return {
        "dslVersion": "1.0.0",
        "structures": structures,
    }


class ConnectivityGateTests(unittest.TestCase):
    def test_truly_connected_assembly_passes_gate(self):
        doc = _dsl_doc([
            _plate_node("P1", [0, 0, 0], [[0, 0], [100, 0], [100, 50], [0, 50]], 10.0),
            _plate_node("P2", [0, 0, 10], [[20, 10], [80, 10], [80, 40], [20, 40]], 10.0),
        ])
        with tempfile.TemporaryDirectory() as td:
            dsl_path = Path(td) / "connected.dsl.json"
            report_path = Path(td) / "report.json"
            dsl_path.write_text(json.dumps(doc), encoding="utf-8")

            proc = subprocess.run(
                [sys.executable, str(SCAN_SCRIPT), str(dsl_path), "--threshold", "1.0", "--json", str(report_path)],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(proc.returncode, 0, proc.stderr + proc.stdout)
            report = json.loads(report_path.read_text(encoding="utf-8"))
            self.assertTrue(report["gate_passed"])
            self.assertEqual(report["passed"], 1)
            self.assertEqual(report["failed"], 0)
            rec = report["records"][0]
            self.assertTrue(rec["pass"])
            self.assertEqual(rec["components"], 1)
            self.assertEqual(rec["isolated_count"], 0)
            self.assertEqual(rec["interference"], 0)
            self.assertLessEqual(rec["max_real_gap_mm"], 1e-3)

    def test_aabb_overlapping_but_truly_disconnected_must_fail_gate(self):
        # L-shaped plate occupies X=[0..100], Y=[0..20] U X=[0..20], Y=[0..100], Z=[0..10].
        # Inner block occupies X=[40..80], Y=[40..80], Z=[0..10]:
        # AABB of inner block is strictly INSIDE AABB of L-plate (bbox_gap == 0.0),
        # yet real Manifold surface distance is exactly 20.0 mm!
        l_profile = [[0, 0], [100, 0], [100, 20], [20, 20], [20, 100], [0, 100]]
        inner_profile = [[40, 40], [80, 40], [80, 80], [40, 80]]
        doc = _dsl_doc([
            _plate_node("L_PLATE", [0, 0, 0], l_profile, 10.0),
            _plate_node("FLOATING_BLOCK", [0, 0, 0], inner_profile, 10.0),
        ])
        with tempfile.TemporaryDirectory() as td:
            dsl_path = Path(td) / "aabb_overlap_disconnected.dsl.json"
            report_path = Path(td) / "report.json"
            dsl_path.write_text(json.dumps(doc), encoding="utf-8")

            # Confirm AABBs genuinely overlap (bbox_gap == 0.0) so an AABB-only checker would falsely pass
            model = dsl.build_file(str(dsl_path))
            self.assertEqual(bbox_gap(model.parts[0].solid.bounding_box(), model.parts[1].solid.bounding_box()), 0.0)

            proc = subprocess.run(
                [sys.executable, str(SCAN_SCRIPT), str(dsl_path), "--threshold", "1.0", "--json", str(report_path)],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(proc.returncode, 0, "AABB-overlapping disconnected assembly must fail gate")
            report = json.loads(report_path.read_text(encoding="utf-8"))
            self.assertFalse(report["gate_passed"])
            self.assertEqual(report["failed"], 1)
            rec = report["records"][0]
            self.assertFalse(rec["pass"])
            self.assertEqual(rec["components"], 2)
            self.assertEqual(rec["isolated_count"], 2)
            self.assertAlmostEqual(rec["max_real_gap_mm"], 20.0, delta=0.05)

    def test_declared_contact_pair_with_gap_fails_even_if_graph_connected(self):
        # P1 touches P2, P2 touches P3 (single connected component),
        # but declared contact [P1, P3] has a 10mm real gap -> must fail.
        doc = _dsl_doc([
            _plate_node("P1", [0, 0, 0], [[0, 0], [50, 0], [50, 50], [0, 50]], 10.0),
            _plate_node("P2", [0, 0, 10], [[0, 0], [50, 0], [50, 50], [0, 50]], 10.0),
            _plate_node("P3", [0, 0, 20], [[0, 0], [50, 0], [50, 50], [0, 50]], 10.0),
        ])
        with tempfile.TemporaryDirectory() as td:
            dsl_path = Path(td) / "declared_contact.dsl.json"
            raw = json.dumps(doc)
            dsl_path.write_text(raw, encoding="utf-8")
            model = dsl.build_file(str(dsl_path))
            res = compute_model_connectivity(model, gap_threshold=1.0, declared_contacts=[["P1", "P3"]])
            self.assertFalse(res["pass"])
            self.assertEqual(res["components"], 1)
            self.assertEqual(res["declared_contacts_checked"], 1)
            self.assertEqual(len(res["declared_contact_failures"]), 1)
            self.assertAlmostEqual(res["declared_contact_failures"][0]["gap_mm"], 10.0, delta=0.05)
            # Also verify via CLI with sidecar .parameters.json
            sidecar_path = Path(td) / "declared_contact.parameters.json"
            sidecar = {
                "version": 1,
                "sourceSha256": hashlib.sha256(raw.encode("utf-8")).hexdigest(),
                "parameters": [{"name": "T", "type": "length", "defaultValue": "10", "min": 5, "max": 20}],
                "bindings": [{"nodeId": "P1", "target": "profileExtrusion.lengthMm", "constant": 0, "terms": [{"parameter": "T", "coefficient": 1}]}],
                "contacts": [["P1", "P3"]],
            }
            sidecar_path.write_text(json.dumps(sidecar), encoding="utf-8")
            proc = subprocess.run(
                [sys.executable, str(SCAN_SCRIPT), str(dsl_path), "--threshold", "1.0", "--json-stdout"],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(proc.returncode, 0)
            payload = json.loads(proc.stdout)
            self.assertFalse(payload["gate_passed"])
            self.assertEqual(len(payload["records"][0]["declared_contact_failures"]), 1)


if __name__ == "__main__":
    unittest.main()
