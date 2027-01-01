# SPDX-License-Identifier: GPL-3.0-only
"""Real Manifold surface connectivity analysis based on solid.min_gap.

AABB is used strictly as broad-phase pruning (if AABB gap > threshold, true
surface gap is guaranteed > threshold). Every candidate pair and declared
contact pair is evaluated with exact Manifold `solid.min_gap`.
"""
from __future__ import annotations

from collections import defaultdict


def bbox_gap(box_a, box_b) -> float:
    return float(max(0.0, max(max(box_a[k], box_b[k]) - min(box_a[k + 3], box_b[k + 3]) for k in range(3))))


def _part_node_id(part) -> str:
    return str(part.id).split("/")[0]


def compute_model_connectivity(
    model,
    gap_threshold: float = 1.0,
    declared_contacts=None,
    max_report_pairs: int = 20,
    check_interference: bool = True,
) -> dict:
    """Evaluate real surface connectivity of a built workbench Model.

    Returns a machine-readable dict with:
      - parts, components, isolated_count, isolated_parts
      - contacts_within_threshold, component_gaps
      - declared_contacts_checked, declared_contact_failures
      - max_real_gap_mm (None if parts <= 1, else float >= 0.0)
      - interference, unverified_pairs (when check_interference=True)
      - pass (bool)
    """
    parts = list(model.parts)
    n = len(parts)
    boxes = [p.solid.bounding_box() for p in parts]

    if n <= 1:
        interference = 0 if check_interference else None
        unverified = 0 if check_interference else None
        declared_failures = []
        declared_checked = 0
        if declared_contacts:
            present = {_part_node_id(p) for p in parts}
            for pair in declared_contacts:
                if not isinstance(pair, (list, tuple)) or len(pair) != 2:
                    continue
                declared_checked += 1
                a_id, b_id = str(pair[0]), str(pair[1])
                declared_failures.append({
                    "pair": [a_id, b_id],
                    "gap_mm": None,
                    "reason": "missing_node" if (a_id not in present or b_id not in present) else "single_part_model",
                })
        return {
            "parts": n,
            "contacts_within_threshold": 0,
            "components": n,
            "isolated_count": 0,
            "isolated_parts": [],
            "component_gaps": [],
            "declared_contacts_checked": declared_checked,
            "declared_contact_failures": declared_failures[:max_report_pairs],
            "max_real_gap_mm": None,
            "max_real_gap_note": "single_part_no_pairs" if n == 1 else "empty_model",
            "interference": interference,
            "unverified_pairs": unverified,
            "pass": bool(not declared_failures),
        }

    # Global model extent for upper bound when measuring disconnected component gap
    lo = [min(b[k] for b in boxes) for k in range(3)]
    hi = [max(b[k + 3] for b in boxes) for k in range(3)]
    diag = ((hi[0] - lo[0]) ** 2 + (hi[1] - lo[1]) ** 2 + (hi[2] - lo[2]) ** 2) ** 0.5
    far_search = max(500.0, diag + 10.0)

    parent = list(range(n))

    def find(i: int) -> int:
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    def union(a: int, b: int) -> bool:
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
            return True
        return False

    def exact_min_gap_bounded(solid_a, solid_b, bg: float, max_bound: float) -> float:
        """Exact Manifold solid.min_gap using progressive search-bound doubling.

        Manifold's BVH expands its query box by search_length; passing a huge
        far_search directly disables BVH pruning. Probing from a tight bound and
        growing exponentially returns the exact same true gap once g < probe.
        """
        if max_bound <= 0.0:
            return 0.0
        probe = min(max_bound, max(bg + 4.0, float(gap_threshold) * 4.0, 4.0))
        while True:
            g = float(solid_a.min_gap(solid_b, probe))
            if probe >= max_bound or g < probe - 1e-6:
                return g
            probe = min(max_bound, probe * 4.0)

    search = float(gap_threshold) + 0.001
    contact_pairs = 0
    within_gaps = []
    # Sweep-and-prune along X axis for exact AABB broad-phase pruning
    order_x = sorted(range(n), key=lambda idx: boxes[idx][0])
    for pos_a in range(n):
        ia = order_x[pos_a]
        ba = boxes[ia]
        max_x_a = ba[3] + gap_threshold
        for pos_b in range(pos_a + 1, n):
            ib = order_x[pos_b]
            bb = boxes[ib]
            if bb[0] > max_x_a:
                break
            if (max(ba[1], bb[1]) - min(ba[4], bb[4]) > gap_threshold or
                    max(ba[2], bb[2]) - min(ba[5], bb[5]) > gap_threshold):
                continue
            g = float(parts[ia].solid.min_gap(parts[ib].solid, search))
            if g <= gap_threshold:
                union(ia, ib)
                contact_pairs += 1
                within_gaps.append(max(0.0, g))

    comps_idx = defaultdict(list)
    for i in range(n):
        comps_idx[find(i)].append(i)
    comps = sorted(comps_idx.values(), key=len, reverse=True)

    # Measure true minimum surface gap from each non-main component to main component
    comp_issues = []
    main = comps[0]
    for comp in comps[1:]:
        candidates = [
            (bbox_gap(boxes[i], boxes[j]), i, j)
            for i in comp
            for j in main
        ]
        candidates.sort(key=lambda item: (item[0], item[1], item[2]))
        best = None
        for bg, i, j in candidates:
            if best is not None and bg >= best[0]:
                break
            bound = best[0] + 0.001 if best is not None else far_search
            g = exact_min_gap_bounded(parts[i].solid, parts[j].solid, bg, bound)
            if best is None or g < best[0]:
                best = (g, i, j)
        comp_issues.append({
            "parts": [_part_node_id(parts[i]) for i in comp][:max_report_pairs],
            "part_count": len(comp),
            "nearest_gap_mm": None if best is None else round(best[0], 4),
            "nearest_pair": None if best is None else [_part_node_id(parts[best[1]]), _part_node_id(parts[best[2]])],
        })

    isolated = [_part_node_id(parts[i]) for i in range(n) if len(comps_idx[find(i)]) == 1]

    # Evaluate declared sidecar contacts with exact solid.min_gap
    node_to_indices = defaultdict(list)
    for idx, p in enumerate(parts):
        node_to_indices[_part_node_id(p)].append(idx)

    declared_checked = 0
    declared_failures = []
    declared_gaps = []
    if declared_contacts:
        for pair in declared_contacts:
            if not isinstance(pair, (list, tuple)) or len(pair) != 2:
                continue
            declared_checked += 1
            a_id, b_id = str(pair[0]), str(pair[1])
            idxs_a = node_to_indices.get(a_id, [])
            idxs_b = node_to_indices.get(b_id, [])
            if not idxs_a or not idxs_b:
                declared_failures.append({
                    "pair": [a_id, b_id],
                    "gap_mm": None,
                    "reason": "missing_node",
                })
                continue
            decl_candidates = [
                (bbox_gap(boxes[ia], boxes[ib]), ia, ib)
                for ia in idxs_a
                for ib in idxs_b
            ]
            decl_candidates.sort(key=lambda item: (item[0], item[1], item[2]))
            best_g = None
            for bg, ia, ib in decl_candidates:
                if best_g is not None and bg >= best_g:
                    break
                bound = best_g + 0.001 if best_g is not None else far_search
                g = exact_min_gap_bounded(parts[ia].solid, parts[ib].solid, bg, bound)
                if best_g is None or g < best_g:
                    best_g = g
            if best_g is not None:
                declared_gaps.append(max(0.0, best_g))
            if best_g is None or best_g > gap_threshold:
                declared_failures.append({
                    "pair": [a_id, b_id],
                    "gap_mm": None if best_g is None else round(best_g, 4),
                    "reason": "gap_exceeds_threshold",
                })

    interference = None
    unverified = None
    if check_interference:
        from .engine import inspect_model
        try:
            insp = inspect_model(model, overlap_tol=0.001)
            interference = insp["interference_count"]
            unverified = insp["unverified_pairs"]
        except Exception:
            interference = None
            unverified = None

    gap_candidates = []
    for ci in comp_issues:
        if ci["nearest_gap_mm"] is not None:
            gap_candidates.append(float(ci["nearest_gap_mm"]))
    gap_candidates.extend(declared_gaps)
    if not gap_candidates and within_gaps:
        gap_candidates.append(max(within_gaps))
    max_real_gap_mm = round(max(gap_candidates), 4) if gap_candidates else 0.0

    passed = bool(
        len(comps) == 1
        and not isolated
        and not declared_failures
        and (not check_interference or interference == 0)
    )

    return {
        "parts": n,
        "contacts_within_threshold": contact_pairs,
        "components": len(comps),
        "isolated_count": len(isolated),
        "isolated_parts": isolated[:max_report_pairs],
        "component_gaps": comp_issues[:max_report_pairs],
        "declared_contacts_checked": declared_checked,
        "declared_contact_failures": declared_failures[:max_report_pairs],
        "max_real_gap_mm": max_real_gap_mm,
        "interference": interference,
        "unverified_pairs": unverified,
        "pass": passed,
    }
