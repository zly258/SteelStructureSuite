# SPDX-License-Identifier: GPL-3.0-only
"""Unit tests for member_end_cut, industrial_platform, and schematic_2d hit-testing."""
import unittest
from manifold3d import Manifold
from workbench.geometry import Part
from workbench import member_end_cut, industrial_platform, schematic_2d


class TestMemberEndCut(unittest.TestCase):
    def test_cut_brace_against_host_column_eliminates_overlap(self):
        col = Part("COL", "column", "Q235B", Manifold.cube([200.0, 200.0, 2000.0], center=False), (0.5, 0.5, 0.5))
        # Brace runs straight into column face X=200 by 80 mm
        brace = Part("BR", "brace", "Q235B", Manifold.cube([1080.0, 80.0, 80.0], center=False).translate([120.0, 60.0, 800.0]), (0.4, 0.6, 0.8))
        ov_before = (col.solid ^ brace.solid).volume()
        self.assertGreater(ov_before, 500000.0)

        res = member_end_cut.cut_member_against_hosts(brace, [col], gap_mm=0.05)
        self.assertEqual(res.cut_against, ("COL",))
        self.assertGreater(res.removed_volume_mm3, 500000.0)
        ov_after = (col.solid ^ res.part.solid).volume()
        self.assertLess(ov_after, 1e-4)

    def test_auto_cope_assembly_contacts_keeps_hosts_intact(self):
        col = Part("COL", "column", "Q235B", Manifold.cube([200.0, 200.0, 1200.0], center=False), (0.5, 0.5, 0.5))
        brace = Part("BR", "brace", "Q235B", Manifold.cube([800.0, 60.0, 60.0], center=False).translate([150.0, 70.0, 400.0]), (0.4, 0.6, 0.8))
        out, results = member_end_cut.auto_cope_assembly_contacts([col, brace], gap_mm=0.05)
        self.assertEqual(len(out), 2)
        self.assertEqual(len(results), 1)
        self.assertAlmostEqual(out[0].solid.volume(), col.solid.volume(), delta=1e-3)
        self.assertLess((out[0].solid ^ out[1].solid).volume(), 1e-4)

    def test_end_cut_rejects_excessive_removal_and_bad_gap(self):
        col = Part("COL", "column", "Q235B", Manifold.cube([400.0, 400.0, 400.0], center=False), (0.5, 0.5, 0.5))
        tiny = Part("T", "brace", "Q235B", Manifold.cube([200.0, 60.0, 60.0], center=False).translate([100.0, 100.0, 100.0]), (0.5, 0.5, 0.5))
        with self.assertRaises(ValueError):
            member_end_cut.cut_member_against_hosts(tiny, [col], gap_mm=0.05, max_cut_fraction=0.45)
        with self.assertRaises(ValueError):
            member_end_cut.cut_member_against_hosts(tiny, [col], gap_mm=10.0)


class TestIndustrialPlatformLadder(unittest.TestCase):
    def _node(self, **overrides):
        spec = {
            "deckWidthMm": 1400.0,
            "deckDepthMm": 900.0,
            "deckElevationMm": 3200.0,
            "rungSpacingMm": 290.0,
            "includeCage": False,
            "role": "platform",
        }
        spec.update(overrides)
        return {
            "id": "PLAT1",
            "structureType": "IndustrialPlatformLadder",
            "material": "Q235B",
            "placement": {"mode": "world", "origin": [0.0, 0.0, 0.0], "rotationDeg": 0.0},
            "industrialPlatformLadder": spec,
        }

    def test_build_plain_and_with_cage_delta(self):
        m_plain = industrial_platform.build(industrial_platform.validate(self._node(includeCage=False)))
        m_cage = industrial_platform.build(industrial_platform.validate(self._node(includeCage=True, cageStartHeightMm=2000.0)))
        vol_plain = sum(p.solid.volume() for p in m_plain.parts)
        vol_cage = sum(p.solid.volume() for p in m_cage.parts)
        self.assertGreater(len(m_plain.parts), 25)
        self.assertGreater(vol_cage, vol_plain)
        # Ensure ladder feet grounded at z=0.0
        z_min = min(p.solid.bounding_box()[2] for p in m_plain.parts)
        self.assertAlmostEqual(z_min, 0.0, delta=1e-4)

    def test_rejects_noncompliant_rung_spacing_and_overflow_opening(self):
        with self.assertRaises(ValueError):
            industrial_platform.validate(self._node(rungSpacingMm=450.0))
        with self.assertRaises(ValueError):
            industrial_platform.validate(self._node(deckWidthMm=700.0, ladderWidthMm=600.0))


class TestSchematic2DHitTest(unittest.TestCase):
    def test_aabb_segment_and_miss(self):
        regions = [
            schematic_2d.SchematicHitRegion("Span", "6500 mm", (100, 200, 180, 224), (40, 212), (240, 212)),
            schematic_2d.SchematicHitRegion("Height", "3950 mm", (260, 80, 340, 104), (250, 40), (250, 200)),
        ]
        # Inside label AABB
        self.assertEqual(schematic_2d.hit_test_schematic(regions, 120, 210), "Span")
        # Near horizontal dimension line (within tol=6)
        self.assertEqual(schematic_2d.hit_test_schematic(regions, 55, 216), "Span")
        # Near vertical dimension line
        self.assertEqual(schematic_2d.hit_test_schematic(regions, 253, 150), "Height")
        # Empty space miss
        self.assertIsNone(schematic_2d.hit_test_schematic(regions, 10, 10))


if __name__ == "__main__":
    unittest.main()
