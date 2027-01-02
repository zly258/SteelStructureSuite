# SPDX-License-Identifier: GPL-3.0-only
"""Continuous 45-degree helical tank spiral stair with triangular brackets and bilateral handrails.

Slope definition: slopeDeg (default 45 deg) is the helix climb angle alpha measured along
the stair centerline radius R_mid = R_tank + innerClearanceMm + stairWidthMm / 2,
such that tan(alpha) = totalHeightMm / L_arc and sweepAngleRad = L_arc / R_mid.

Parity with C# Services/Dsl/DslTankSpiralStair.cs + Cad/DslTankSpiralStairCad.cs.
"""
from __future__ import annotations

import math
import numpy as np
from manifold3d import Manifold, Mesh
from .geometry import Model, Part, checked, poly, transformed
from .profile_extrusion import _vec

KEY = "TankSpiralStair"

ALLOWED_SPEC_KEYS = frozenset({
    "tankDiameterMm",
    "totalHeightMm",
    "startAngleDeg",
    "clockwise",
    "slopeDeg",
    "stairWidthMm",
    "innerClearanceMm",
    "stepRiseMm",
    "treadThicknessMm",
    "stringerHeightMm",
    "stringerThicknessMm",
    "handrailHeightMm",
    "railDiameterMm",
    "postSpacingMm",
    "bracketSpacingMm",
    "bracketThicknessMm",
    "bracketDepthMm",
    "role",
    "sourceId",
})


def _num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {"id", "tag", "structureType", "material", "placement", "tankSpiralStair", "trimToHost", "hostConstraint", "pattern"}
            or node.get("structureType") != KEY):
        raise ValueError("TankSpiralStair requires explicit world geometry definition only")
    p = node.get("placement", {})
    s = node.get("tankSpiralStair", {})
    if p.get("mode") != "world" or p.get("rotationDeg", 0) != 0 or set(p) - {"mode", "origin", "rotationDeg"}:
        raise ValueError("TankSpiralStair requires explicit world placement with rotationDeg=0")
    if not isinstance(s, dict) or not {"tankDiameterMm", "totalHeightMm", "role"}.issubset(s) or set(s) - ALLOWED_SPEC_KEYS:
        raise ValueError("TankSpiralStair requires tankDiameterMm, totalHeightMm, role with no unknown keys")
    if "sourceId" in s and not isinstance(s["sourceId"], str):
        raise ValueError("Invalid tankSpiralStair.sourceId")
    if not isinstance(node.get("material"), str) or not node["material"].strip():
        raise ValueError("Explicit material required")
    if not isinstance(s.get("role"), str) or not s["role"].strip():
        raise ValueError("Explicit role required")

    o = _vec(p.get("origin"), 3, 1e8)
    tank_d = s["tankDiameterMm"]
    total_h = s["totalHeightMm"]
    start_deg = s.get("startAngleDeg", 0.0)
    cw = s.get("clockwise", False)
    if not isinstance(cw, bool):
        raise ValueError("tankSpiralStair.clockwise must be boolean")
    slope_deg = s.get("slopeDeg", 45.0)
    stair_w = s.get("stairWidthMm", 800.0)
    inner_clear = s.get("innerClearanceMm", 50.0)
    target_rise = s.get("stepRiseMm", 200.0)
    tread_t = s.get("treadThicknessMm", 6.0)
    str_h = s.get("stringerHeightMm", 200.0)
    str_t = s.get("stringerThicknessMm", 10.0)
    hr_h = s.get("handrailHeightMm", 1050.0)
    rail_d = s.get("railDiameterMm", 38.0)
    post_space = s.get("postSpacingMm", 1200.0)
    brk_space = s.get("bracketSpacingMm", 2400.0)
    brk_t = s.get("bracketThicknessMm", 10.0)
    brk_depth = s.get("bracketDepthMm", 450.0)

    checks = [
        (tank_d, 2000.0, 120000.0, "tankDiameterMm"),
        (total_h, 1000.0, 40000.0, "totalHeightMm"),
        (start_deg, -360.0, 360.0, "startAngleDeg"),
        (slope_deg, 30.0, 55.0, "slopeDeg"),
        (stair_w, 600.0, 1500.0, "stairWidthMm"),
        (inner_clear, 0.0, 300.0, "innerClearanceMm"),
        (target_rise, 150.0, 260.0, "stepRiseMm"),
        (tread_t, 4.0, 25.0, "treadThicknessMm"),
        (str_h, 120.0, 350.0, "stringerHeightMm"),
        (str_t, 6.0, 25.0, "stringerThicknessMm"),
        (hr_h, 900.0, 1300.0, "handrailHeightMm"),
        (rail_d, 25.0, 60.0, "railDiameterMm"),
        (post_space, 600.0, 2000.0, "postSpacingMm"),
        (brk_space, 1200.0, 4500.0, "bracketSpacingMm"),
        (brk_t, 6.0, 25.0, "bracketThicknessMm"),
        (brk_depth, 250.0, 900.0, "bracketDepthMm"),
    ]
    for val, lo, hi, name in checks:
        if not _num(val) or not (lo <= val <= hi):
            raise ValueError(f"tankSpiralStair.{name} out of range [{lo}, {hi}]")
    if str_t * 2.0 >= stair_w - 100.0:
        raise ValueError("tankSpiralStair.stringerThicknessMm too large for stairWidthMm")

    r_tank = tank_d * 0.5
    r_in = r_tank + inner_clear
    r_out = r_in + stair_w
    r_mid = 0.5 * (r_in + r_out)
    slope_rad = math.radians(slope_deg)
    arc_len_mid = total_h / math.tan(slope_rad)
    sweep_rad = arc_len_mid / r_mid
    if not math.isfinite(sweep_rad) or not (0.05 <= sweep_rad <= math.pi * 12.0):
        raise ValueError("tankSpiralStair total helix sweep out of range")

    step_count = max(2, int(round(total_h / target_rise)))
    actual_rise = total_h / step_count
    tread_span_r = stair_w - 2.0 * str_t
    tread_depth = min(320.0, max(160.0, arc_len_mid / step_count * 0.92))
    post_count = max(2, int(math.ceil(arc_len_mid / post_space)) + 1)
    bracket_count = max(2, int(math.ceil(arc_len_mid / brk_space)) + 1)

    len_in = math.hypot(r_in * sweep_rad, total_h)
    len_out = math.hypot(r_out * sweep_rad, total_h)
    vol_stringers = (len_in + len_out) * str_t * str_h
    vol_treads = step_count * tread_span_r * tread_depth * tread_t
    vol_brackets = bracket_count * (0.5 * (r_out - r_tank) * brk_depth * brk_t)
    post_h = hr_h - rail_d
    vol_posts = 2.0 * post_count * (rail_d * rail_d) * post_h
    vol_rails = 2.0 * (len_in + len_out) * (rail_d * rail_d)
    total_vol = vol_stringers + vol_treads + vol_brackets + vol_posts + vol_rails

    start_rad = math.radians(start_deg)
    sign = -1 if cw else 1
    r_max = r_out + rail_d * 0.5
    samples = max(32, int(math.ceil(sweep_rad / (math.pi / 18.0))) + 1)
    xs, ys = [], []
    for i in range(samples + 1):
        th = start_rad + sign * sweep_rad * i / samples
        c, sn = math.cos(th), math.sin(th)
        for r in (r_tank, r_max):
            xs.append(o[0] + r * c)
            ys.append(o[1] + r * sn)
    bounds = np.array([
        min(xs), min(ys), o[2] - str_h - brk_depth,
        max(xs), max(ys), o[2] + total_h + hr_h,
    ], dtype=float)

    return {
        "Node": node,
        "Origin": o,
        "TankRadiusMm": r_tank,
        "InnerRadiusMm": r_in,
        "OuterRadiusMm": r_out,
        "MidRadiusMm": r_mid,
        "TotalHeightMm": float(total_h),
        "StartAngleRad": start_rad,
        "SweepAngleRad": sweep_rad,
        "DirectionSign": sign,
        "StepCount": step_count,
        "StepRiseMm": actual_rise,
        "TreadSpanR": tread_span_r,
        "TreadDepthMm": tread_depth,
        "TreadThicknessMm": float(tread_t),
        "StringerHeightMm": float(str_h),
        "StringerThicknessMm": float(str_t),
        "HandrailHeightMm": float(hr_h),
        "RailDiameterMm": float(rail_d),
        "PostCount": post_count,
        "BracketCount": bracket_count,
        "BracketThicknessMm": float(brk_t),
        "BracketDepthMm": float(brk_depth),
        "Volume": total_vol,
        "Bounds": bounds,
    }


def _helical_ribbon_solid(r_lo: float, r_hi: float, z_lo_rel: float, z_hi_rel: float,
                          start_rad: float, sweep_rad: float, sign: int, total_h: float,
                          origin: np.ndarray, label: str) -> Manifold:
    """Watertight Manifold mesh for a rectangular cross-section swept along a helix."""
    segs = max(24, int(math.ceil(sweep_rad / (math.pi / 24.0))))
    verts = []
    for i in range(segs + 1):
        frac = i / segs
        th = start_rad + sign * sweep_rad * frac
        c, sn = math.cos(th), math.sin(th)
        zb = origin[2] + total_h * frac + z_lo_rel
        zt = origin[2] + total_h * frac + z_hi_rel
        verts.append([origin[0] + r_lo * c, origin[1] + r_lo * sn, zb])
        verts.append([origin[0] + r_hi * c, origin[1] + r_hi * sn, zb])
        verts.append([origin[0] + r_hi * c, origin[1] + r_hi * sn, zt])
        verts.append([origin[0] + r_lo * c, origin[1] + r_lo * sn, zt])

    tris = []
    # For sign == +1 (CCW), advancing +theta goes in +tangent; outward normals for (0,1,2,3)
    for i in range(segs):
        a = 4 * i
        b = 4 * (i + 1)
        # 4 side quads: (0,1), (1,2), (2,3), (3,0)
        for e in range(4):
            e2 = (e + 1) % 4
            p0, p1 = a + e, a + e2
            q0, q1 = b + e, b + e2
            if sign > 0:
                tris.append([p0, q0, q1])
                tris.append([p0, q1, p1])
            else:
                tris.append([p0, q1, q0])
                tris.append([p0, p1, q1])

    # Start cap (station 0) and end cap (station segs)
    end = 4 * segs
    if sign > 0:
        tris.extend([[0, 1, 2], [0, 2, 3], [end, end + 2, end + 1], [end, end + 3, end + 2]])
    else:
        tris.extend([[0, 2, 1], [0, 3, 2], [end, end + 1, end + 2], [end, end + 2, end + 3]])

    mesh = Mesh(vert_properties=np.asarray(verts, dtype=np.float32),
                tri_verts=np.asarray(tris, dtype=np.uint32))
    sld = Manifold(mesh)
    if sld.volume() < 0:
        tris_flip = [[t[0], t[2], t[1]] for t in tris]
        sld = Manifold(Mesh(vert_properties=np.asarray(verts, dtype=np.float32),
                            tri_verts=np.asarray(tris_flip, dtype=np.uint32)))
    return checked(sld, label)


def _oriented_box(center, x_axis, y_axis, z_axis, lx, ly, lz, label) -> Manifold:
    b = Manifold.cube([float(lx), float(ly), float(lz)], center=True)
    return checked(transformed(b, center, x_axis, y_axis, z_axis), label)


def build(plan):
    node = plan["Node"]
    s = node["tankSpiralStair"]
    o = plan["Origin"]
    r_tank = plan["TankRadiusMm"]
    r_in = plan["InnerRadiusMm"]
    r_out = plan["OuterRadiusMm"]
    r_mid = plan["MidRadiusMm"]
    total_h = plan["TotalHeightMm"]
    start_rad = plan["StartAngleRad"]
    sweep_rad = plan["SweepAngleRad"]
    sign = plan["DirectionSign"]
    str_h = plan["StringerHeightMm"]
    str_t = plan["StringerThicknessMm"]
    tread_t = plan["TreadThicknessMm"]
    hr_h = plan["HandrailHeightMm"]
    rail_d = plan["RailDiameterMm"]
    brk_t = plan["BracketThicknessMm"]
    brk_depth = plan["BracketDepthMm"]

    mat = node["material"]
    nid = node["id"]
    parts = []

    # 1. Inner & outer continuous helical stringers (+ 0.05 mm weld-clearance coping envelopes)
    eps = 0.05
    ground_cut = Manifold.cube([2.0 * (r_out + brk_depth + rail_d + 100.0), 2.0 * (r_out + brk_depth + rail_d + 100.0), str_h + brk_depth + 200.0], center=False).translate(
        [o[0] - (r_out + brk_depth + rail_d + 100.0), o[1] - (r_out + brk_depth + rail_d + 100.0), o[2] - (str_h + brk_depth + 200.0)]
    )
    inner_str = checked(_helical_ribbon_solid(r_in, r_in + str_t, -str_h, 0.0, start_rad, sweep_rad, sign, total_h, o, "inner_stringer") - ground_cut, "inner_stringer")
    outer_str = checked(_helical_ribbon_solid(r_out - str_t, r_out, -str_h, 0.0, start_rad, sweep_rad, sign, total_h, o, "outer_stringer") - ground_cut, "outer_stringer")
    inner_cut = _helical_ribbon_solid(r_in - eps, r_in + str_t + eps, -str_h - eps, eps, start_rad, sweep_rad, sign, total_h, o, "inner_cut")
    outer_cut = _helical_ribbon_solid(r_out - str_t - eps, r_out + eps, -str_h - eps, eps, start_rad, sweep_rad, sign, total_h, o, "outer_cut")
    parts.append(Part(f"{nid}/stringer_inner", "beam", mat, inner_str, (0.42, 0.54, 0.68)))
    parts.append(Part(f"{nid}/stringer_outer", "beam", mat, outer_str, (0.42, 0.54, 0.68)))

    # 2. Treads (coped cleanly between inner and outer helical stringers, zero interference)
    tread_span = plan["TreadSpanR"]
    tread_depth = plan["TreadDepthMm"]
    tread_records = []
    for i in range(plan["StepCount"]):
        frac = (i + 0.5) / plan["StepCount"]
        th = start_rad + sign * sweep_rad * frac
        rad = np.array([math.cos(th), math.sin(th), 0.0])
        tan = np.array([-math.sin(th) * sign, math.cos(th) * sign, 0.0])
        z_ax = np.array([0.0, 0.0, 1.0])
        z_top_tread = o[2] + total_h * frac
        center = np.array([o[0] + r_mid * rad[0], o[1] + r_mid * rad[1], z_top_tread - tread_t * 0.5])
        tread = checked(_oriented_box(center, rad, tan, z_ax, tread_span, tread_depth, tread_t, f"tread_{i}") - inner_cut - outer_cut, f"tread_{i}")
        tread_cut = _oriented_box(center, rad, tan, z_ax, tread_span + 2.0 * eps, tread_depth + 2.0 * eps, tread_t + 2.0 * eps, f"tread_cut_{i}")
        tread_records.append((z_top_tread, tread_cut))
        parts.append(Part(f"{nid}/tread_{i+1:03d}", "plate", mat, tread, (0.68, 0.74, 0.80)))

    # 3. Gusset wall brackets (trapezoidal nose prevents knife-edge split; coped cleanly beneath stringers)
    nose_h = min(brk_depth * 0.15, 40.0)
    for i in range(plan["BracketCount"]):
        frac = 0.5 if plan["BracketCount"] == 1 else i / (plan["BracketCount"] - 1)
        th = start_rad + sign * sweep_rad * frac
        z_top = o[2] + total_h * frac - str_h
        tri_2d = poly([[r_tank, z_top], [r_out, z_top], [r_out, z_top - nose_h], [r_tank, z_top - brk_depth]])
        local_brk = checked(tri_2d.extrude(brk_t).translate([0.0, 0.0, -brk_t * 0.5]), f"bracket_{i}")
        rad = np.array([math.cos(th), math.sin(th), 0.0])
        up = np.array([0.0, 0.0, 1.0])
        tan = np.cross(rad, up)
        brk = transformed(local_brk, np.array([o[0], o[1], 0.0]), rad, up, tan) - inner_cut - outer_cut - ground_cut
        if brk.volume() < 1.0:
            continue
        brk = checked(brk, f"bracket_{i}")
        parts.append(Part(f"{nid}/bracket_{i+1:02d}", "brace", mat, brk, (0.50, 0.58, 0.66)))

    # 4. Continuous helical top rails & mid rails
    post_h = hr_h - rail_d
    top_rail_in = _helical_ribbon_solid(r_in, r_in + rail_d, post_h, hr_h, start_rad, sweep_rad, sign, total_h, o, "top_rail_inner")
    top_rail_out = _helical_ribbon_solid(r_out - rail_d, r_out, post_h, hr_h, start_rad, sweep_rad, sign, total_h, o, "top_rail_outer")
    top_cut_in = _helical_ribbon_solid(r_in - eps, r_in + rail_d + eps, post_h - eps, hr_h + eps, start_rad, sweep_rad, sign, total_h, o, "top_cut_in")
    top_cut_out = _helical_ribbon_solid(r_out - rail_d - eps, r_out + eps, post_h - eps, hr_h + eps, start_rad, sweep_rad, sign, total_h, o, "top_cut_out")
    z_mid_lo = 0.5 * post_h - 0.5 * rail_d
    z_mid_hi = 0.5 * post_h + 0.5 * rail_d
    mid_rail_in = _helical_ribbon_solid(r_in + rail_d, r_in + 2.0 * rail_d, z_mid_lo, z_mid_hi, start_rad, sweep_rad, sign, total_h, o, "mid_rail_inner")
    mid_rail_out = _helical_ribbon_solid(r_out - 2.0 * rail_d, r_out - rail_d, z_mid_lo, z_mid_hi, start_rad, sweep_rad, sign, total_h, o, "mid_rail_outer")
    mid_cut_in = _helical_ribbon_solid(r_in + rail_d - eps, r_in + 2.0 * rail_d + eps, z_mid_lo - eps, z_mid_hi + eps, start_rad, sweep_rad, sign, total_h, o, "mid_cut_in")
    mid_cut_out = _helical_ribbon_solid(r_out - 2.0 * rail_d - eps, r_out - rail_d + eps, z_mid_lo - eps, z_mid_hi + eps, start_rad, sweep_rad, sign, total_h, o, "mid_cut_out")
    parts.append(Part(f"{nid}/top_rail_inner", "handrail", mat, top_rail_in, (0.88, 0.74, 0.24)))
    parts.append(Part(f"{nid}/top_rail_outer", "handrail", mat, top_rail_out, (0.88, 0.74, 0.24)))
    parts.append(Part(f"{nid}/mid_rail_inner", "handrail", mat, mid_rail_in, (0.88, 0.74, 0.24)))
    parts.append(Part(f"{nid}/mid_rail_outer", "handrail", mat, mid_rail_out, (0.88, 0.74, 0.24)))

    # 5. Bilateral handrail posts (coped cleanly between helical stringers and top/mid rails)
    for i in range(plan["PostCount"]):
        frac = 0.5 if plan["PostCount"] == 1 else i / (plan["PostCount"] - 1)
        th = start_rad + sign * sweep_rad * frac
        rad = np.array([math.cos(th), math.sin(th), 0.0])
        tan = np.array([-math.sin(th), math.cos(th), 0.0])
        z_ax = np.array([0.0, 0.0, 1.0])
        z_mid = o[2] + total_h * frac + post_h * 0.5
        for side_name, r_post, s_ref, t_ref, m_ref in (
            ("inner", r_in + rail_d * 0.5, inner_cut, top_cut_in, mid_cut_in),
            ("outer", r_out - rail_d * 0.5, outer_cut, top_cut_out, mid_cut_out),
        ):
            center = np.array([o[0] + r_post * rad[0], o[1] + r_post * rad[1], z_mid])
            post = _oriented_box(center, rad, tan, z_ax, rail_d, rail_d, post_h, f"post_{side_name}_{i}") - s_ref - t_ref - m_ref
            z_post_bot = o[2] + total_h * frac
            for tz, tr_solid in tread_records:
                if abs(tz - z_post_bot) <= tread_t + plan["StepRiseMm"] * 1.5:
                    post = post - tr_solid
            post = checked(post, f"post_{side_name}_{i}")
            parts.append(Part(f"{nid}/post_{side_name}_{i+1:02d}", "handrail", mat, post, (0.86, 0.72, 0.24)))

    return Model(KEY, plan, parts, [])
