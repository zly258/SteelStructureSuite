# SPDX-License-Identifier: GPL-3.0-only
import unittest
from manifold3d import Manifold,MIN_RELATIVE_PRECISION
from workbench.engine import _retry_tiny_negative_intersection,_intersection_root_obb_upper_bound
class DegenerateIntersectionRetryTests(unittest.TestCase):
 def test_same_exact_coincident_faces_can_only_be_independently_proved(self):
  a=Manifold.cube((100,100,100)).translate((5000,3000,9000))
  b=Manifold.cube((100,100,100)).translate((5100,3000,9000))
  # Explicitly exercise the negative-result recovery branch with an artificial
  # machine-roundoff initial value. All retries themselves are actual geometry.
  v,evidence=_retry_tiny_negative_intersection(a,b,a.bounding_box(),b.bounding_box(),-1e-12,.001)
  self.assertLess(v,.001);self.assertIsNotNone(evidence)
  self.assertLess(max(evidence['local_root_obb_upper_bounds_mm3']),1e-6)
 def test_real_thin_penetration_never_ignored(self):
  a=Manifold.cube((100,100,100))
  b=Manifold.cube((100,100,100)).translate((99.9999,0,0))
  # Exact real intersection ~1 mm³; retry must report positive even if the
  # hypothetical first signed number was a trivial negative.
  v,evidence=_retry_tiny_negative_intersection(a,b,a.bounding_box(),b.bounding_box(),-1e-12,.001)
  self.assertGreater(v,.001);self.assertIsNone(evidence)
 def test_oblique_actual_mesh_box_upperbound_no_signed_cancellation(self):
  b=Manifold.cube((100,50,.001)).rotate((31,24,19)).translate((41,22,9))
  ub=_intersection_root_obb_upper_bound(b,100.)
  self.assertGreaterEqual(ub,b.volume()-1e-8);self.assertGreater(ub,.001)
 def test_large_negative_always_unknown(self):
  a=Manifold.cube((100,100,100))
  with self.assertRaises(ValueError):_retry_tiny_negative_intersection(a,a,a.bounding_box(),a.bounding_box(),-.01,.001)
