# SPDX-License-Identifier: GPL-3.0-only
"""Compare adaptive broad phase to an independent conservative exact candidate predicate."""
import random
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np

from workbench import dsl, engine
from workbench.geometry import Manifold, Model, Part

ROOT = Path(__file__).resolve().parents[2]


def legacy_pairs(boxes, preserve_x_order=False, overlap_tol=0.0):
    """Independent X-sweep and conservative intersection-volume upper bound."""
    legacy = [np.array(bb).reshape(2, 3) for _, bb in boxes]
    for i, a in enumerate(legacy):
        for j, b in enumerate(legacy[i+1:], i+1):
            if b[0, 0] >= a[1, 0]:
                break
            widths=np.minimum(a[1],b[1])-np.maximum(a[0],b[0])
            if np.any(widths<=0):continue
            if overlap_tol>0 and np.prod(widths)<overlap_tol*(1-1e-12):continue
            yield i, j


def boxes_of(bounds):
    return sorted(enumerate(bounds), key=lambda item: item[1][0])


class SpatialBroadPhaseTests(unittest.TestCase):
    def test_candidate_parity_on_anisotropic_random_bounds(self):
        rng = random.Random(3412)
        for axis in range(3):
            bounds = []
            for _ in range(180):
                lo = [rng.uniform(-400, 400) for _ in range(3)]
                lengths = [rng.uniform(1, 1000) for _ in range(3)]
                lengths[axis] = rng.uniform(.001, 5)
                bounds.append(tuple(lo + [lo[j]+lengths[j] for j in range(3)]))
            # Coincident boxes, face-only contact, near tolerance and real overlap
            bounds.extend([(0,0,0,1,1,1), (0,0,0,1,1,1), (1,0,0,2,1,1),
                           (1-0.5e-6,0,0,2,1,1), (1-2e-6,0,0,2,1,1)])
            boxes = boxes_of(bounds)
            legacy = list(legacy_pairs(boxes))
            current = list(engine._positive_aabb_pairs(boxes))
            self.assertEqual(sorted(legacy), sorted(current))
            self.assertEqual(len(current), len(set(current)))
            self.assertEqual(legacy, list(engine._positive_aabb_pairs(boxes, True)))

    def test_thin_large_overlap_is_never_discarded_by_axis_tolerance(self):
        a=(0,0,0,1000,1000,10)
        # 0.0000005 mm overlap on a million mm² face is 0.5 mm³.
        b=(0,0,10-5e-7,1000,1000,20)
        self.assertEqual([(0,1)],list(engine._positive_aabb_pairs(boxes_of([a,b]),overlap_tol=.001)))
        # 0.0000000005 mm overlap bounds total volume below .001 mm³.
        c=(0,0,10-5e-10,1000,1000,20)
        self.assertEqual([],list(engine._positive_aabb_pairs(boxes_of([a,c]),overlap_tol=.001)))
        self.assertEqual([(0,1)],list(engine._positive_aabb_pairs(boxes_of([a,c]),overlap_tol=0)))
        d=(0,0,10,1000,1000,20)
        self.assertEqual([],list(engine._positive_aabb_pairs(boxes_of([a,d]),overlap_tol=0)))
        # Actual kernel, not only boxes: this previously skipped overlap is detectable.
        parts=[Part('A','test','',Manifold.cube((1000,1000,10)),(.5,.5,.5)),Part('B','test','',Manifold.cube((1000,1000,10)).translate((0,0,10-5e-7)),(.5,.5,.5))]
        r=engine.inspect_model(Model('regression-only',{},parts,[]),overlap_tol=.001)
        self.assertEqual(1,r['intersection_tested']);self.assertEqual(1,r['interference_count']);self.assertEqual(0,r['unverified_pairs'])
        self.assertAlmostEqual(r['interferences'][0]['intersection_mm3'],.5,delta=.05)

    def test_sparse_axis_chosen_without_quadratic_suffix_materialization(self):
        # 2000 long stock-like AABBs along X, separated along Y; this
        # exercises the formerly densely projected sweep direction.
        boxes = boxes_of([(0.,i*30.,0.,6000.,i*30.+10.,10.) for i in range(2000)])
        order,axis = engine._sweep_order(boxes)
        self.assertEqual(axis,1)
        self.assertEqual(len(order),2000)
        self.assertEqual([], list(engine._positive_aabb_pairs(boxes)))

    def test_all_curated_geometry_reports_exactly_match_conservative_reference(self):
        paths = [ROOT/'dsl'/p for p in (ROOT/'dsl/library-root.txt').read_text().splitlines()
                 if p and not p.startswith('#')]
        paths.extend(sorted((ROOT/'workbench/tests/fixtures/archived_cases').rglob('*.dsl.json')))
        self.assertGreaterEqual(len(paths),6)
        for path in paths:
            with self.subTest(path=path):
                model = dsl.build_file(path)
                current = engine.inspect_model(model, overlap_tol=.001)
                with patch.object(engine, '_positive_aabb_pairs', legacy_pairs):
                    previous = engine.inspect_model(model, overlap_tol=.001)
                self.assertEqual(previous, current)

    def test_adaptive_reports_with_real_overlaps_and_limited_budget(self):
        parts = []
        # Sparse Y extents, long X extents, pairs of actual intersecting solids.
        # Each intentional overlap must be reported and in legacy X order.
        for i in range(40):
            for j in range(2):
                solid = Manifold.cube((5000,10,12)).translate((j*10,i*30+j*5,0))
                parts.append(Part(f'p{i:02}-{j}', 'test', '', solid, (.5,.5,.5)))
        model = Model('regression-only', {}, parts, [])
        for budget in (None, 3, 0, 100):
            with self.subTest(max_pairs=budget):
                current = engine.inspect_model(model, max_pairs=budget, overlap_tol=.001)
                with patch.object(engine, '_positive_aabb_pairs', legacy_pairs):
                    previous = engine.inspect_model(model, max_pairs=budget, overlap_tol=.001)
                self.assertEqual(previous,current)
                self.assertEqual(40,current['broad_phase_pairs'])
                expected = 40 if budget is None else min(40,budget)
                self.assertEqual(expected,current['intersection_tested'])
                self.assertEqual(expected,current['interference_count'])
                self.assertEqual(40-expected,current['unverified_pairs'])


if __name__ == '__main__':
    unittest.main()
