# SPDX-License-Identifier: GPL-3.0-only
"""Multi-course variable wall thickness vertical tank shell (GB 50341).

Parity with C# Services/Dsl/DslTankShell.cs + Cad/DslTankShellCad.cs.
"""
from __future__ import annotations

import math
import numpy as np
from .geometry import Model, Part, checked, poly
from .profile_extrusion import _vec

KEY = "TankShell"

ALLOWED_SPEC_KEYS = frozenset({
    "diameterMm",
    "diameterReference",
    "totalHeightMm",
    "courseThicknessesMm",
    "courseHeightsMm",
    "role",
    "sourceId",
})


def _num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {"id", "tag", "structureType", "material", "placement", "tankShell", "trimToHost", "hostConstraint", "pattern"}
            or node.get("structureType") != KEY):
        raise ValueError("TankShell requires explicit world geometry definition only")
    p = node.get("placement", {})
    s = node.get("tankShell", {})
    if p.get("mode") != "world" or p.get("rotationDeg", 0) != 0 or set(p) - {"mode", "origin", "rotationDeg"}:
        raise ValueError("TankShell requires explicit world placement with rotationDeg=0")
    if not isinstance(s, dict) or not {"diameterMm", "courseThicknessesMm", "role"}.issubset(s) or set(s) - ALLOWED_SPEC_KEYS:
        raise ValueError("TankShell requires diameterMm, courseThicknessesMm, and role with no unknown keys")
    if "sourceId" in s and not isinstance(s["sourceId"], str):
        raise ValueError("Invalid tankShell.sourceId")
    if not isinstance(node.get("material"), str) or not node["material"].strip():
        raise ValueError("Explicit material required")
    if not isinstance(s.get("role"), str) or not s["role"].strip():
        raise ValueError("Explicit role required")

    o = _vec(p.get("origin"), 3, 1e8)
    d = s["diameterMm"]
    if not _num(d) or not (500.0 <= d <= 120000.0):
        raise ValueError("tankShell.diameterMm must be in [500, 120000]")

    d_ref = s.get("diameterReference", "inner")
    if d_ref not in ("inner", "outer"):
        raise ValueError("tankShell.diameterReference must be 'inner' or 'outer'")

    thicknesses = s["courseThicknessesMm"]
    if not isinstance(thicknesses, list) or not (2 <= len(thicknesses) <= 32):
        raise ValueError("tankShell.courseThicknessesMm must contain 2..32 courses")

    base_r = d * 0.5
    for i, t in enumerate(thicknesses):
        if not _num(t) or not (3.0 <= t <= 120.0):
            raise ValueError(f"tankShell.courseThicknessesMm[{i}] must be in [3, 120]")
        if t >= base_r - 1.0:
            raise ValueError(f"tankShell.courseThicknessesMm[{i}] must be < radius - 1mm")
        if i > 0 and t > thicknesses[i - 1] + 1e-9:
            raise ValueError(f"tankShell.courseThicknessesMm[{i}] must be non-increasing bottom-to-top (GB 50341)")

    raw_heights = s.get("courseHeightsMm")
    raw_total = s.get("totalHeightMm")
    if raw_heights is not None:
        if not isinstance(raw_heights, list) or len(raw_heights) != len(thicknesses):
            raise ValueError("tankShell.courseHeightsMm length must match courseThicknessesMm")
        heights = []
        for i, h in enumerate(raw_heights):
            if not _num(h) or not (300.0 <= h <= 4000.0):
                raise ValueError(f"tankShell.courseHeightsMm[{i}] must be in [300, 4000]")
            heights.append(float(h))
        total_h = sum(heights)
        if raw_total is not None:
            if not _num(raw_total) or abs(float(raw_total) - total_h) > 1.0:
                raise ValueError("tankShell.totalHeightMm disagrees with sum(courseHeightsMm)")
    elif raw_total is not None:
        if not _num(raw_total) or not (600.0 <= raw_total <= 50000.0):
            raise ValueError("tankShell.totalHeightMm must be in [600, 50000]")
        total_h = float(raw_total)
        each = total_h / len(thicknesses)
        if not (300.0 <= each <= 4000.0):
            raise ValueError("Uniform course height from totalHeightMm must be in [300, 4000]")
        heights = [each] * len(thicknesses)
    else:
        raise ValueError("TankShell requires totalHeightMm or courseHeightsMm")

    if not (600.0 <= total_h <= 50000.0):
        raise ValueError("tankShell total height must be in [600, 50000]")

    courses = []
    z_cur = 0.0
    total_vol = 0.0
    max_ro = 0.0
    for i, (t, h) in enumerate(zip(thicknesses, heights)):
        t = float(t)
        ri = base_r if d_ref == "inner" else base_r - t
        ro = base_r + t if d_ref == "inner" else base_r
        if ri < 1.0:
            raise ValueError("TankShell inner radius too small")
        v = math.pi * (ro * ro - ri * ri) * h
        total_vol += v
        max_ro = max(max_ro, ro)
        courses.append({
            "index": i,
            "z0": z_cur,
            "z1": z_cur + h,
            "h": h,
            "t": t,
            "ri": ri,
            "ro": ro,
            "vol": v,
        })
        z_cur += h

    bounds = np.array([
        o[0] - max_ro, o[1] - max_ro, o[2],
        o[0] + max_ro, o[1] + max_ro, o[2] + total_h,
    ], dtype=float)
    return {
        "Node": node,
        "Origin": o,
        "DiameterReference": d_ref,
        "TotalHeightMm": total_h,
        "MaxOuterRadiusMm": max_ro,
        "Courses": courses,
        "Volume": total_vol,
        "Bounds": bounds,
    }


def build(plan):
    node = plan["Node"]
    s = node["tankShell"]
    courses = plan["Courses"]

    # Build exact stepped meridian 2D polygon in (r, z) plane, CCW orientation
    pts = []
    # Bottom edge inner -> outer
    pts.append([courses[0]["ri"], courses[0]["z0"]])
    for i, c in enumerate(courses):
        pts.append([c["ro"], c["z0"]])
        pts.append([c["ro"], c["z1"]])
    # Top edge outer -> inner, then down inner wall
    for c in reversed(courses):
        pts.append([c["ri"], c["z1"]])
        pts.append([c["ri"], c["z0"]])

    # Remove consecutive duplicate points
    clean = []
    for pt in pts:
        if not clean or abs(pt[0] - clean[-1][0]) > 1e-9 or abs(pt[1] - clean[-1][1]) > 1e-9:
            clean.append(pt)
    if len(clean) >= 2 and abs(clean[0][0] - clean[-1][0]) < 1e-9 and abs(clean[0][1] - clean[-1][1]) < 1e-9:
        clean.pop()

    # Adaptive circular segments so volume agrees tightly with analytic formula
    rmax = max(plan["MaxOuterRadiusMm"], 1.0)
    n = max(96, 4 * math.ceil(math.pi / math.acos(1.0 - min(0.05, rmax / 200.0) / rmax) / 4.0))
    n = min(n, 512)

    local = checked(poly(clean).revolve(n), "TankShell multi-course revolve")
    if len(local.decompose()) != 1:
        raise ValueError("TankShell must be a single connected solid")

    o = plan["Origin"]
    sld = checked(local.translate([float(o[0]), float(o[1]), float(o[2])]), node["id"])

    vol = plan["Volume"]
    if abs(sld.volume() - vol) > max(5.0, vol * 2e-3):
        raise ValueError(f"TankShell volume {sld.volume():.2f} disagrees with analytic {vol:.2f}")
    if np.max(np.abs(np.array(sld.bounding_box()) - plan["Bounds"])) > 2.0:
        raise ValueError("TankShell bounds disagree with analytic bounds")

    return Model(KEY, plan, [Part(node["id"], s["role"], node["material"], sld, (0.71, 0.76, 0.82))], [])
