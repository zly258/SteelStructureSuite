# SPDX-License-Identifier: GPL-3.0-only
"""共享测试夹具：C# 与 Python 对同一批契约反例必须同时拦截。"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "skills" / "steelstructure-dsl" / "tools"
RES = ROOT / "skills" / "steelstructure-dsl" / "resources"
FIXTURES = ROOT / "skills" / "steelstructure-dsl" / "tests" / "fixtures"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
if str(ROOT / "workbench") not in sys.path:
    sys.path.insert(0, str(ROOT / "workbench"))

import dsl_validate as dv
from workbench import dsl


class SharedContractFixtureTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.contract = dv.load_contract(RES)
        cls.validator = dv.compile_schema(dv.load_schema(RES, cls.contract))
        cls.catalog = dv.load_catalog_sections(RES)

    def _issues(self, name):
        rep = dv.validate_dsl_file(FIXTURES / name, contract=self.contract,
                                   schema_validator=self.validator, catalog_sections=self.catalog)
        return rep.issues

    def test_valid_fixture_passes_shared_and_workbench(self):
        issues = self._issues("valid_linear_member.dsl.json")
        self.assertFalse([i for i in issues if i.severity == dv.FAIL], [str(i) for i in issues])
        self.assertFalse(dsl.precheck_file(FIXTURES / "valid_linear_member.dsl.json"))
        key, params = dsl.load(FIXTURES / "valid_linear_member.dsl.json")
        self.assertEqual("LinearSteelMember", key)
        self.assertEqual("HN200x100x5.5x8", params["ColumnSection"])

    def test_forbidden_decompose_to_members_true_rejected(self):
        issues = [i for i in self._issues("forbidden_decompose_true.dsl.json") if i.severity == dv.FAIL]
        self.assertTrue(any(i.path == "$.structures[0].decomposeToMembers" and i.code == "DSL-CONTRACT-001"
                            for i in issues), [str(i) for i in issues])
        with self.assertRaises(ValueError) as ctx:
            dsl.precheck_file(FIXTURES / "forbidden_decompose_true.dsl.json")
        self.assertIn("$.structures[0].decomposeToMembers", str(ctx.exception))

    def test_linear_member_beam_section_key_rejected(self):
        issues = [i for i in self._issues("misplaced_section_key.dsl.json") if i.severity == dv.FAIL]
        self.assertTrue(any(i.path == "$.structures[0].sections.columnSection" and i.code == "DSL-SEC-002"
                            for i in issues), [str(i) for i in issues])
        with self.assertRaises(ValueError) as ctx:
            dsl.precheck_file(FIXTURES / "misplaced_section_key.dsl.json")
        self.assertIn("$.structures[0].sections.columnSection", str(ctx.exception))

    def test_trd_z_profile_self_intersection_rejected_with_edge_path(self):
        issues = [i for i in self._issues("trd_z_profile_self_intersect.dsl.json") if i.severity == dv.FAIL]
        self.assertTrue(any(i.path.endswith("profileExtrusion.profile") and i.code == "CONTOUR-SELF-INTERSECT"
                            for i in issues), [str(i) for i in issues])
        with self.assertRaises(ValueError) as ctx:
            dsl.precheck_file(FIXTURES / "trd_z_profile_self_intersect.dsl.json")
        self.assertIn("profileExtrusion.profile", str(ctx.exception))

    def test_contract_matches_workbench_resource_copy(self):
        a = json.loads((RES / "dsl-validation-contract.json").read_text(encoding="utf-8-sig"))
        b = json.loads((ROOT / "workbench" / "workbench" / "resources" /
                        "dsl-validation-contract.json").read_text(encoding="utf-8-sig"))
        self.assertEqual(a, b)

    def test_custom_sections_root_field_accepted_in_decode_and_build_file(self):
        import tempfile
        doc = json.loads((FIXTURES / "valid_linear_member.dsl.json").read_text(encoding="utf-8-sig"))
        doc["customSections"] = [
            {
                "name": "CUSTOM_BOX_200",
                "shapeType": "Box",
                "heightMm": 200.0,
                "widthMm": 200.0,
                "webThicknessMm": 10.0,
                "flangeThicknessMm": 10.0,
            }
        ]
        key, params = dsl.decode(doc)
        self.assertEqual("LinearSteelMember", key)
        self.assertEqual("HN200x100x5.5x8", params["ColumnSection"])
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp) / "with_custom_sections.dsl.json"
            p.write_text(json.dumps(doc, ensure_ascii=False, indent=2), encoding="utf-8")
            model = dsl.build_file(p)
            self.assertGreaterEqual(len(model.parts), 1)


if __name__ == "__main__":
    unittest.main()
