# SPDX-License-Identifier: GPL-3.0-only
"""Skill, Workbench, and C# exporter must expose the exact same DSL & recipe schema contract.

修改 Schema 必须从 C# DslCapabilityCatalogExporter.cs 修改后通过
`python tools/sync_dsl_schemas.py --sync` 同步到 skills 与 workbench 两份副本，禁止手工修改副本。
"""
import importlib.util
import json
from pathlib import Path
import unittest

from workbench import profile_revolution

ROOT = Path(__file__).resolve().parents[2]


def _load_sync_module():
    spec = importlib.util.spec_from_file_location("sync_dsl_schemas", ROOT / "tools/sync_dsl_schemas.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class SchemaParity(unittest.TestCase):
    def test_dsl_schema_objects_and_text_equal(self):
        a = ROOT / "skills/steelstructure-dsl/resources/dsl-v1.0.schema.json"
        b = ROOT / "workbench/workbench/resources/dsl-v1.0.schema.json"
        ta = a.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        tb = b.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        self.assertEqual(json.loads(ta), json.loads(tb))
        self.assertEqual(ta, tb)

    def test_assembly_parameters_schema_objects_and_text_equal(self):
        a = ROOT / "skills/steelstructure-dsl/resources/assembly-parameters-v2.schema.json"
        b = ROOT / "workbench/workbench/resources/assembly-parameters-v2.schema.json"
        ta = a.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        tb = b.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        self.assertEqual(json.loads(ta), json.loads(tb))
        self.assertEqual(ta, tb)

    def test_csharp_single_source_and_three_way_field_parity(self):
        sync_mod = _load_sync_module()
        errors = sync_mod.check_all()
        self.assertEqual(errors, [], "\n".join(errors))

    def test_profile_revolution_curve_segments_and_allow_axis_touch(self):
        # Closed dish-like revolution touching axis using allowAxisTouch=True
        node = {
            "id": "REV_CLOSED",
            "structureType": "ProfileRevolution",
            "material": "Q355B",
            "placement": {"mode": "world", "origin": [0, 0, 0]},
            "profileRevolution": {
                "axis": [0, 0, 1],
                "radialDirection": [1, 0, 0],
                "radiusMm": 50.0,
                "sweepDeg": 360.0,
                "allowAxisTouch": True,
                "role": "cap",
                "profile": [[-50.0, 0.0], [0.0, 0.0], [0.0, 10.0], [-50.0, 10.0]],
            },
        }
        plan = profile_revolution.validate(node)
        self.assertTrue(plan["TouchesAxis"])
        model = profile_revolution.build(plan)
        self.assertEqual(len(model.parts), 1)
        self.assertEqual(model.parts[0].solid.genus(), 0)

        # curveSegments with line + arc
        curve_node = {
            "id": "REV_CURVE",
            "structureType": "ProfileRevolution",
            "material": "Q355B",
            "placement": {"mode": "world", "origin": [0, 0, 0]},
            "profileRevolution": {
                "axis": [0, 0, 1],
                "radialDirection": [1, 0, 0],
                "radiusMm": 100.0,
                "sweepDeg": 90.0,
                "role": "shell",
                "curveSegments": [
                    {"type": "line", "start": [0.0, 0.0], "end": [20.0, 0.0]},
                    {"type": "line", "start": [20.0, 0.0], "end": [20.0, 10.0]},
                    {"type": "line", "start": [20.0, 10.0], "end": [0.0, 10.0]},
                    {"type": "line", "start": [0.0, 10.0], "end": [0.0, 0.0]},
                ],
            },
        }
        curve_plan = profile_revolution.validate(curve_node)
        curve_model = profile_revolution.build(curve_plan)
        self.assertEqual(len(curve_model.parts), 1)
        self.assertGreater(curve_model.parts[0].solid.volume(), 0.0)
