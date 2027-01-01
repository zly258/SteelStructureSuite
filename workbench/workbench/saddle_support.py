# SPDX-License-Identifier: GPL-3.0-only
"""JB/T 4712.1 standard curved-top saddle support with stiffener ribs and real through-bolt anchor holes.

Coordinate convention: vessel axis along local X, saddle span along local Y, vertical along local Z.
Baseplate bottom rests at z = origin.Z; vessel centerline is at z = origin.Z + centerHeightMm.

Parity with C# Services/Dsl/DslSaddleSupport.cs + Cad/DslSaddleSupportCad.cs.
"""
from __future__ import annotations

import math
import numpy as np
from manifold3d import Manifold
from .geometry import Model, Part, checked, poly, transformed
from .profile_extrusion import _vec

KEY = "SaddleSupport"

ALLOWED_SPEC_KEYS = frozenset({
    "vesselOuterDiameterMm",
    "wrapAngleDeg",
    "centerHeightMm",
    "saddleWidthMm",
    "webThicknessMm",
    "wearPlateThicknessMm",
    "basePlateLengthMm",
    "basePlateWidthMm",
    "basePlateThicknessMm",
    "ribCount",
    "ribThicknessMm",
    "anchorBoltDiameterMm",
    "anchorBoltCount",
    "anchorBoltSpacingYmm",
    "anchorBoltEdgeDistanceMm",
    "standardModel",
    "role",
    "sourceId",
})


def _num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {"id", "tag", "structureType", "material", "placement", "saddleSupport"}
            or node.get("structureType") != KEY):
        raise ValueError("SaddleSupport requires explicit world geometry definition only")
    p = node.get("placement", {})
    s = node.get("saddleSupport", {})
    if p.get("mode") != "world" or p.get("rotationDeg", 0) != 0 or set(p) - {"mode", "origin", "rotationDeg"}:
        raise ValueError("SaddleSupport requires explicit world placement with rotationDeg=0")
    req = {"vesselOuterDiameterMm", "centerHeightMm", "saddleWidthMm", "role"}
    if not isinstance(s, dict) or not req.issubset(s) or set(s) - ALLOWED_SPEC_KEYS:
        raise ValueError("SaddleSupport missing required fields or contains unknown keys")
    if "sourceId" in s and not isinstance(s["sourceId"], str):
        raise ValueError("Invalid saddleSupport.sourceId")
    if "standardModel" in s and not isinstance(s["standardModel"], str):
        raise ValueError("Invalid saddleSupport.standardModel")
    if not isinstance(node.get("material"), str) or not node["material"].strip():
        raise ValueError("Explicit material required")
    if not isinstance(s.get("role"), str) or not s["role"].strip():
        raise ValueError("Explicit role required")

    o = _vec(p.get("origin"), 3, 1e8)
    d_vessel = s["vesselOuterDiameterMm"]
    wrap_deg = s.get("wrapAngleDeg", 120.0)
    center_h = s["centerHeightMm"]
    saddle_w = s["saddleWidthMm"]
    web_t = s.get("webThicknessMm", 12.0)
    wear_t = s.get("wearPlateThicknessMm", 12.0)
    base_t = s.get("basePlateThicknessMm", 20.0)
    rib_count = s.get("ribCount", 4)
    rib_t = s.get("ribThicknessMm", 10.0)
    bolt_d = s.get("anchorBoltDiameterMm", 24.0)
    bolt_count = s.get("anchorBoltCount", 4)
    edge_dist = s.get("anchorBoltEdgeDistanceMm", 60.0)

    if not _num(d_vessel) or not (400.0 <= d_vessel <= 12000.0):
        raise ValueError("saddleSupport.vesselOuterDiameterMm out of range [400, 12000]")
    if not _num(wrap_deg) or not (120.0 <= wrap_deg <= 150.0):
        raise ValueError("saddleSupport.wrapAngleDeg must be in JB/T 4712 range [120, 150]")
    if not _num(wear_t) or not (6.0 <= wear_t <= 40.0):
        raise ValueError("saddleSupport.wearPlateThicknessMm out of range [6, 40]")
    if not _num(base_t) or not (10.0 <= base_t <= 60.0):
        raise ValueError("saddleSupport.basePlateThicknessMm out of range [10, 60]")
    rv = d_vessel * 0.5
    r_outer = rv + wear_t
    if not _num(center_h) or not (r_outer + base_t + 50.0 <= center_h <= 8000.0):
        raise ValueError("saddleSupport.centerHeightMm must be >= R_outer + baseT + 50 and <= 8000")
    if not _num(saddle_w) or not (100.0 <= saddle_w <= 1000.0):
        raise ValueError("saddleSupport.saddleWidthMm out of range [100, 1000]")
    if not _num(web_t) or not (6.0 <= web_t <= 50.0) or web_t >= saddle_w - 20.0:
        raise ValueError("saddleSupport.webThicknessMm out of range")

    wrap_rad = math.radians(wrap_deg)
    half_chord = r_outer * math.sin(wrap_rad * 0.5)
    base_l = s.get("basePlateLengthMm", round(half_chord * 2.0, 2))
    base_w = s.get("basePlateWidthMm", saddle_w)

    if not _num(base_l) or not (half_chord * 1.6 <= base_l <= d_vessel * 1.15):
        raise ValueError("saddleSupport.basePlateLengthMm incompatible with wrap chord")
    if not _num(base_w) or not (saddle_w * 0.8 <= base_w <= 1200.0) or base_w <= web_t + 40.0:
        raise ValueError("saddleSupport.basePlateWidthMm out of range")
    if not isinstance(rib_count, int) or isinstance(rib_count, bool) or not (2 <= rib_count <= 16):
        raise ValueError("saddleSupport.ribCount must be integer in [2, 16]")
    if not _num(rib_t) or not (6.0 <= rib_t <= 40.0):
        raise ValueError("saddleSupport.ribThicknessMm out of range [6, 40]")
    if not _num(bolt_d) or not (14.0 <= bolt_d <= 64.0):
        raise ValueError("saddleSupport.anchorBoltDiameterMm out of range [14, 64]")
    if not isinstance(bolt_count, int) or isinstance(bolt_count, bool) or not (2 <= bolt_count <= 16) or (bolt_count % 2) != 0:
        raise ValueError("saddleSupport.anchorBoltCount must be an even integer in [2, 16]")
    if not _num(edge_dist) or not (bolt_d * 0.6 + 5.0 <= edge_dist <= base_l * 0.35):
        raise ValueError("saddleSupport.anchorBoltEdgeDistanceMm out of range")

    spacing_y = s.get("anchorBoltSpacingYmm", base_l - 2.0 * edge_dist)
    if not _num(spacing_y) or not (bolt_d * 2.0 <= spacing_y <= base_l - bolt_d - 10.0):
        raise ValueError("saddleSupport.anchorBoltSpacingYmm out of range")

    rib_wing = (base_w - web_t) * 0.5
    if rib_wing < bolt_d + 16.0:
        raise ValueError("saddleSupport.basePlateWidthMm too narrow for anchor bolt holes")
    x_hole = web_t * 0.5 + rib_wing * 0.5
    cols_per_side = bolt_count // 2

    web_half_y = min(base_l * 0.5, half_chord)
    rib_span_half = web_half_y - rib_t * 0.5
    rib_ys = [-rib_span_half + 2.0 * rib_span_half * (i / (rib_count - 1)) for i in range(rib_count)]

    holes = []
    for c in range(cols_per_side):
        y_h = 0.0 if cols_per_side == 1 else -spacing_y * 0.5 + spacing_y * c / (cols_per_side - 1)
        if abs(y_h) + bolt_d * 0.5 > base_l * 0.5 - 5.0:
            raise ValueError("Anchor bolt hole exceeds baseplate edge margin")
        holes.append((x_hole, y_h, float(bolt_d)))
        holes.append((-x_hole, y_h, float(bolt_d)))

    vol_wear = 0.5 * (r_outer * r_outer - rv * rv) * wrap_rad * saddle_w
    a = web_half_y
    R = r_outer
    under_arc = a * math.sqrt(max(0.0, R * R - a * a)) + R * R * math.asin(min(1.0, a / R))
    vol_web = (2.0 * a * (center_h - base_t) - under_arc) * web_t

    rib_out_x = min(saddle_w, base_w) * 0.5
    rib_depth_x = rib_out_x - web_t * 0.5
    vol_ribs = 0.0
    for yk in rib_ys:
        y_inner = max(0.0, abs(yk) - rib_t * 0.5)
        z_top = center_h - math.sqrt(max(0.0, R * R - y_inner * y_inner))
        rib_h = z_top - base_t
        if rib_h <= 1.0:
            raise ValueError("SaddleSupport stiffener rib net height too small")
        vol_ribs += 2.0 * rib_depth_x * rib_t * rib_h

    hole_vol = bolt_count * math.pi * ((bolt_d * 0.5) ** 2) * base_t
    vol_base = base_l * base_w * base_t - hole_vol
    total_vol = vol_wear + vol_web + vol_ribs + vol_base

    max_half_x = max(saddle_w, base_w) * 0.5
    max_half_y = max(base_l * 0.5, half_chord)
    top_z = center_h - rv * math.cos(wrap_rad * 0.5)
    bounds = np.array([
        o[0] - max_half_x, o[1] - max_half_y, o[2],
        o[0] + max_half_x, o[1] + max_half_y, o[2] + top_z,
    ], dtype=float)

    return {
        "Node": node,
        "Origin": o,
        "VesselRadiusMm": rv,
        "WearOuterRadiusMm": r_outer,
        "WrapAngleRad": wrap_rad,
        "CenterHeightMm": float(center_h),
        "SaddleWidthMm": float(saddle_w),
        "WebThicknessMm": float(web_t),
        "WearPlateThicknessMm": float(wear_t),
        "BasePlateLengthMm": float(base_l),
        "BasePlateWidthMm": float(base_w),
        "BasePlateThicknessMm": float(base_t),
        "WebHalfY": web_half_y,
        "RibYPositionsMm": rib_ys,
        "RibThicknessMm": float(rib_t),
        "RibDepthX": rib_depth_x,
        "AnchorHoles": holes,
        "AnchorHolesVolumeMm3": hole_vol,
        "Volume": total_vol,
        "Bounds": bounds,
    }


def _extrude_yz_along_x(pts_yz, thickness_x: float, origin: np.ndarray, label: str) -> Manifold:
    """Extrude a 2D polygon defined in local (Y, Z) along local X centered at 0."""
    local = checked(poly(pts_yz).extrude(thickness_x).translate([0.0, 0.0, -thickness_x * 0.5]), label)
    # Local X -> world Y, Local Y -> world Z, Local Z -> world X
    return checked(
        transformed(local, origin, np.array([0.0, 1.0, 0.0]), np.array([0.0, 0.0, 1.0]), np.array([1.0, 0.0, 0.0])),
        label,
    )


def build(plan):
    node = plan["Node"]
    o = plan["Origin"]
    rv = plan["VesselRadiusMm"]
    ro = plan["WearOuterRadiusMm"]
    wrap_rad = plan["WrapAngleRad"]
    center_h = plan["CenterHeightMm"]
    saddle_w = plan["SaddleWidthMm"]
    web_t = plan["WebThicknessMm"]
    base_l = plan["BasePlateLengthMm"]
    base_w = plan["BasePlateWidthMm"]
    base_t = plan["BasePlateThicknessMm"]
    web_half_y = plan["WebHalfY"]
    rib_t = plan["RibThicknessMm"]
    rib_depth_x = plan["RibDepthX"]

    mat = node["material"]
    nid = node["id"]
    parts = []

    # 1. Base plate with REAL boolean through-bolt anchor holes
    base_solid = Manifold.cube([base_w, base_l, base_t], center=True).translate(
        [float(o[0]), float(o[1]), float(o[2] + base_t * 0.5)]
    )
    for xh, yh, dh in plan["AnchorHoles"]:
        cyl = Manifold.cylinder(base_t + 4.0, dh * 0.5, dh * 0.5, 48, True).translate(
            [float(o[0] + xh), float(o[1] + yh), float(o[2] + base_t * 0.5)]
        )
        base_solid = checked(base_solid - cyl, "SaddleSupport baseplate real anchor hole")
    parts.append(Part(f"{nid}/base_plate", "plate", mat, base_solid, (0.58, 0.55, 0.50)))

    # 2. Curved-top wear/bearing plate (true circular shell arc)
    arc_segs = max(48, int(math.ceil(math.degrees(wrap_rad) / 2.0)))
    half_wrap = wrap_rad * 0.5
    wear_pts = []
    for i in range(arc_segs + 1):
        a = -half_wrap + wrap_rad * i / arc_segs
        wear_pts.append([ro * math.sin(a), center_h - ro * math.cos(a)])
    for i in range(arc_segs, -1, -1):
        a = -half_wrap + wrap_rad * i / arc_segs
        wear_pts.append([rv * math.sin(a), center_h - rv * math.cos(a)])
    wear_solid = _extrude_yz_along_x(wear_pts, saddle_w, o, "wear_plate")
    parts.append(Part(f"{nid}/wear_plate", "plate", mat, wear_solid, (0.64, 0.70, 0.76)))

    # 3. Curved-top web plate (flush on baseplate and flush under wear plate outer arc)
    alpha = math.asin(min(1.0, web_half_y / ro))
    web_segs = max(36, int(math.ceil(math.degrees(2.0 * alpha) / 2.0)))
    web_pts = [[-web_half_y, base_t], [web_half_y, base_t]]
    for i in range(web_segs + 1):
        a = alpha - 2.0 * alpha * i / web_segs
        web_pts.append([ro * math.sin(a), center_h - ro * math.cos(a)])
    web_solid = checked(_extrude_yz_along_x(web_pts, web_t, o, "web_plate") - wear_solid, "web_plate")
    parts.append(Part(f"{nid}/web_plate", "plate", mat, web_solid, (0.52, 0.58, 0.65)))

    # 4. Vertical stiffener ribs (flush on baseplate, flush against web, flush to wear plate arc)
    rib_cx = web_t * 0.5 + rib_depth_x * 0.5
    for idx, yk in enumerate(plan["RibYPositionsMm"]):
        y_inner = max(0.0, abs(yk) - rib_t * 0.5)
        z_top = center_h - math.sqrt(max(0.0, ro * ro - y_inner * y_inner))
        rib_h = z_top - base_t
        z_mid = base_t + rib_h * 0.5
        for side_name, sx in (("pos", 1.0), ("neg", -1.0)):
            rib = Manifold.cube([rib_depth_x, rib_t, rib_h], center=True).translate(
                [float(o[0] + sx * rib_cx), float(o[1] + yk), float(o[2] + z_mid)]
            )
            rib = checked(rib - wear_solid, f"rib_{idx}_{side_name}")
            parts.append(Part(f"{nid}/rib_{idx+1:02d}_{side_name}", "plate", mat, rib, (0.55, 0.61, 0.68)))

    actual_vol = sum(pt.solid.volume() for pt in parts)
    if abs(actual_vol - plan["Volume"]) > max(10.0, plan["Volume"] * 5e-3):
        raise ValueError(f"SaddleSupport volume {actual_vol:.2f} disagrees with analytic {plan['Volume']:.2f}")

    return Model(KEY, plan, parts, [])
