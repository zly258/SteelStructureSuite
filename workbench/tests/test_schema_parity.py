# SPDX-License-Identifier: GPL-3.0-only
"""Skill and Workbench must expose the same DSL field contract."""
import json
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class SchemaParity(unittest.TestCase):
    def test_dsl_schema_objects_equal(self):
        a = ROOT / "skills/steelstructure-dsl/resources/dsl-v1.0.schema.json"
        b = ROOT / "workbench/workbench/resources/dsl-v1.0.schema.json"
        self.assertEqual(json.loads(a.read_text()), json.loads(b.read_text()))
