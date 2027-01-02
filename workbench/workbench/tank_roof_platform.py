# SPDX-License-Identifier: GPL-3.0-only
"""Tank roof sector/ring steel platform (deck + ring/radial beams + support legs + handrails).

Elevation convention: elevationMm is the platform top-of-deck elevation relative to
placement.origin[2] (tank roof datum).

Parity with C# Services/Dsl/DslTankRoofPlatform.cs + Cad/DslTankRoofPlatformCad.cs.
"""
from __future__ import annotations

import math
import numpy as np
from manifold3d import Manifold
from .geometry import Model, Part, checked, poly, transformed
from .profile_extrusion import _vec

KEY = "TankRoofPlatform"

ALLOWED_SPEC_KEYS = frozenset({
    "tankDiameterMm",
    "elevationMm",
    "innerRadiusMm",
    "outerRadiusMm",
    "startAngleDeg",
    "sweepAngleDeg",
    "deckThicknessMm",
    "radialBeamHeightMm",
    "radialBeamWidthMm",
    "radialBeamCount",
    "ringBeamHeightMm",
    "ringBeamWidthMm",
    "supportHeightMm",
    "supportSizeMm",
    "handrailHeightMm",
    "postSpacingMm",
    "railDiameterMm",
    "role",
    "sourceId",
})


def _num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {"id", "tag", "structureType", "material", "placement", "tankRoofPlatform", "trimToHost", "hostConstraint", "pattern"}
            or node.get("structureType") != KEY):
        raise ValueError("TankRoofPlatform requires explicit world geometry definition only")
    p = node.get("placement", {})
    s = node.get("tankRoofPlatform", {})
    if p.get("mode") != "world" or p.get("rotationDeg", 0) != 0 or set(p) - {"mode", "origin", "rotationDeg"}:
        raise ValueError("TankRoofPlatform requires explicit world placement with rotationDeg=0")
    req = {"tankDiameterMm", "innerRadiusMm", "outerRadiusMm", "sweepAngleDeg", "role"}
    if not isinstance(s, dict) or not req.issubset(s) or set(s) - ALLOWED_SPEC_KEYS:
        raise ValueError("TankRoofPlatform missing required fields or contains unknown keys")
    if "sourceId" in s and not isinstance(s["sourceId"], str):
        raise ValueError("Invalid tankRoofPlatform.sourceId")
    if not isinstance(node.get("material"), str) or not node["material"].strip():
        raise ValueError("Explicit material required")
    if not isinstance(s.get("role"), str) or not s["role"].strip():
        raise ValueError("Explicit role required")

    o = _vec(p.get("origin"), 3, 1e8)
    tank_d = s["tankDiameterMm"]
    elev = s.get("elevationMm", 0.0)
    r_in = s["innerRadiusMm"]
    r_out = s["outerRadiusMm"]
    start_deg = s.get("startAngleDeg", 0.0)
    sweep_deg = s["sweepAngleDeg"]
    deck_t = s.get("deckThicknessMm", 8.0)
    rad_bh = s.get("radialBeamHeightMm", 200.0)
    rad_bw = s.get("radialBeamWidthMm", 100.0)
    rad_bc = s.get("radialBeamCount", 3)
    ring_bh = s.get("ringBeamHeightMm", 200.0)
    ring_bw = s.get("ringBeamWidthMm", 100.0)
    sup_h = s.get("supportHeightMm", 400.0)
    sup_sz = s.get("supportSizeMm", 100.0)
    hr_h = s.get("handrailHeightMm", 1050.0)
    post_space = s.get("postSpacingMm", 1200.0)
    rail_d = s.get("railDiameterMm", 38.0)

    checks = [
        (tank_d, 2000.0, 120000.0, "tankDiameterMm"),
        (elev, -5000.0, 50000.0, "elevationMm"),
        (r_in, 200.0, 59500.0, "innerRadiusMm"),
        (r_out, 500.0, 60000.0, "outerRadiusMm"),
        (start_deg, -360.0, 360.0, "startAngleDeg"),
        (sweep_deg, 15.0, 360.0, "sweepAngleDeg"),
        (deck_t, 4.0, 30.0, "deckThicknessMm"),
        (rad_bh, 100.0, 500.0, "radialBeamHeightMm"),
        (rad_bw, 50.0, 250.0, "radialBeamWidthMm"),
        (ring_bh, 100.0, 500.0, "ringBeamHeightMm"),
        (ring_bw, 50.0, 250.0, "ringBeamWidthMm"),
        (sup_h, 0.0, 5000.0, "supportHeightMm"),
        (sup_sz, 60.0, 250.0, "supportSizeMm"),
        (hr_h, 900.0, 1300.0, "handrailHeightMm"),
        (post_space, 600.0, 2000.0, "postSpacingMm"),
        (rail_d, 25.0, 60.0, "railDiameterMm"),
    ]
    for val, lo, hi, name in checks:
        if not _num(val) or not (lo <= val <= hi):
            raise ValueError(f"tankRoofPlatform.{name} out of range [{lo}, {hi}]")
    if not isinstance(rad_bc, int) or isinstance(rad_bc, bool) or not (2 <= rad_bc <= 36):
        raise ValueError("tankRoofPlatform.radialBeamCount must be integer in [2, 36]")
    if r_out - r_in < 400.0:
        raise ValueError("outerRadiusMm - innerRadiusMm must be >= 400 mm")
    if ring_bw * 2.0 >= (r_out - r_in) - 100.0:
        raise ValueError("ringBeamWidthMm too large for radial platform width")
    if sup_sz > ring_bw + 1e-6:
        raise ValueError("supportSizeMm must not exceed ringBeamWidthMm")

    start_rad = math.radians(start_deg)
    sweep_rad = math.radians(sweep_deg)
    is_full = sweep_deg >= 359.999

    vol_deck = 0.5 * (r_out * r_out - r_in * r_in) * sweep_rad * deck_t
    r_in_ring_out = r_in + ring_bw
    r_out_ring_in = r_out - ring_bw
    vol_inner_ring = 0.5 * (r_in_ring_out ** 2 - r_in ** 2) * sweep_rad * ring_bh
    vol_outer_ring = 0.5 * (r_out ** 2 - r_out_ring_in ** 2) * sweep_rad * ring_bh
    vol_rad_beams = rad_bc * (r_out_ring_in - r_in_ring_out) * rad_bw * rad_bh
    leg_count = rad_bc * 2 if sup_h > 1e-6 else 0
    vol_legs = leg_count * sup_sz * sup_sz * sup_h

    r_rail = r_out - rail_d * 0.5
    outer_arc_len = r_rail * sweep_rad
    outer_post_count = max(2, int(math.ceil(outer_arc_len / post_space)) + (0 if is_full else 1))
    post_h = hr_h - rail_d
    vol_outer_posts = outer_post_count * (rail_d * rail_d) * post_h
    vol_outer_top = 0.5 * (r_out ** 2 - (r_out - rail_d) ** 2) * sweep_rad * rail_d
    vol_outer_mid = 0.5 * ((r_out - rail_d) ** 2 - (r_out - 2.0 * rail_d) ** 2) * sweep_rad * rail_d

    vol_side = 0.0
    if not is_full:
        side_span = (r_out - rail_d) - r_in
        side_mid_posts = max(1, int(math.ceil(side_span / post_space)))
        vol_side += 2.0 * side_mid_posts * (rail_d * rail_d) * post_h
        vol_side += 2.0 * side_span * (rail_d * rail_d) * 2.0

    total_vol = vol_deck + vol_inner_ring + vol_outer_ring + vol_rad_beams + vol_legs + vol_outer_posts + vol_outer_top + vol_outer_mid + vol_side

    samples = max(36, int(math.ceil(sweep_deg / 5.0)))
    xs, ys = [], []
    for i in range(samples + 1):
        th = start_rad + sweep_rad * i / samples
        c, sn = math.cos(th), math.sin(th)
        for r in (r_in, r_out):
            xs.append(o[0] + r * c)
            ys.append(o[1] + r * sn)
    beam_max_h = max(ring_bh, rad_bh)
    min_z = o[2] + elev - deck_t - (ring_bh + sup_h if sup_h > 1e-6 else beam_max_h)
    max_z = o[2] + elev + hr_h
    bounds = np.array([min(xs), min(ys), min_z, max(xs), max(ys), max_z], dtype=float)

    return {
        "Node": node,
        "Origin": o,
        "ElevationMm": float(elev),
        "InnerRadiusMm": float(r_in),
        "OuterRadiusMm": float(r_out),
        "StartAngleRad": start_rad,
        "SweepAngleRad": sweep_rad,
        "IsFullRing": is_full,
        "DeckThicknessMm": float(deck_t),
        "RadialBeamHeightMm": float(rad_bh),
        "RadialBeamWidthMm": float(rad_bw),
        "RadialBeamCount": int(rad_bc),
        "RingBeamHeightMm": float(ring_bh),
        "RingBeamWidthMm": float(ring_bw),
        "SupportHeightMm": float(sup_h),
        "SupportSizeMm": float(sup_sz),
        "HandrailHeightMm": float(hr_h),
        "PostSpacingMm": float(post_space),
        "RailDiameterMm": float(rail_d),
        "OuterPostCount": outer_post_count,
        "Volume": total_vol,
        "Bounds": bounds,
    }


def _annular_sector(r_in: float, r_out: float, start_rad: float, sweep_rad: float,
                    is_full: bool, z_bot: float, height: float, origin: np.ndarray, label: str) -> Manifold:
    if is_full:
        n = max(72, min(256, int(math.ceil(r_out / 30.0)) * 4))
        s = checked(poly([[r_in, z_bot], [r_out, z_bot], [r_out, z_bot + height], [r_in, z_bot + height]]).revolve(n), label)
        return checked(s.translate([float(origin[0]), float(origin[1]), float(origin[2])]), label)
    segs = max(16, int(math.ceil(sweep_rad / (math.pi / 36.0))))
    pts = []
    for i in range(segs + 1):
        th = start_rad + sweep_rad * i / segs
        pts.append([r_out * math.cos(th), r_out * math.sin(th)])
    for i in range(segs, -1, -1):
        th = start_rad + sweep_rad * i / segs
        pts.append([r_in * math.cos(th), r_in * math.sin(th)])
    s = checked(poly(pts).extrude(height).translate([float(origin[0]), float(origin[1]), float(origin[2] + z_bot)]), label)
    return s


def _oriented_box(center, x_axis, y_axis, z_axis, lx, ly, lz, label) -> Manifold:
    b = Manifold.cube([float(lx), float(ly), float(lz)], center=True)
    return checked(transformed(b, center, x_axis, y_axis, z_axis), label)


def build(plan):
    node = plan["Node"]
    o = plan["Origin"]
    elev = plan["ElevationMm"]
    r_in = plan["InnerRadiusMm"]
    r_out = plan["OuterRadiusMm"]
    start_rad = plan["StartAngleRad"]
    sweep_rad = plan["SweepAngleRad"]
    is_full = plan["IsFullRing"]
    deck_t = plan["DeckThicknessMm"]
    rad_bh = plan["RadialBeamHeightMm"]
    rad_bw = plan["RadialBeamWidthMm"]
    rad_bc = plan["RadialBeamCount"]
    ring_bh = plan["RingBeamHeightMm"]
    ring_bw = plan["RingBeamWidthMm"]
    sup_h = plan["SupportHeightMm"]
    sup_sz = plan["SupportSizeMm"]
    hr_h = plan["HandrailHeightMm"]
    post_space = plan["PostSpacingMm"]
    rail_d = plan["RailDiameterMm"]

    mat = node["material"]
    nid = node["id"]
    parts = []

    # 1. Sector deck plate
    parts.append(Part(f"{nid}/deck", "plate", mat,
                      _annular_sector(r_in, r_out, start_rad, sweep_rad, is_full, elev - deck_t, deck_t, o, "deck"),
                      (0.70, 0.75, 0.80)))

    # 2. Inner & outer circumferential ring beams (flush under deck)
    z_beam_bot = elev - deck_t - ring_bh
    ring_inner = _annular_sector(r_in, r_in + ring_bw, start_rad, sweep_rad, is_full, z_beam_bot, ring_bh, o, "ring_inner")
    ring_outer = _annular_sector(r_out - ring_bw, r_out, start_rad, sweep_rad, is_full, z_beam_bot, ring_bh, o, "ring_outer")
    parts.append(Part(f"{nid}/ring_beam_inner", "beam", mat, ring_inner, (0.42, 0.54, 0.68)))
    parts.append(Part(f"{nid}/ring_beam_outer", "beam", mat, ring_outer, (0.42, 0.54, 0.68)))

    # 3. Radial support beams (strictly between ring beams, flush under deck) & 4. Support legs
    r_span_in = r_in + ring_bw
    r_span_out = r_out - ring_bw
    r_span = r_span_out - r_span_in
    r_mid = 0.5 * (r_span_in + r_span_out)
    z_ax = np.array([0.0, 0.0, 1.0])
    for i in range(rad_bc):
        frac = (i / rad_bc) if is_full else (0.5 if rad_bc == 1 else i / (rad_bc - 1))
        th = start_rad + sweep_rad * frac
        rad = np.array([math.cos(th), math.sin(th), 0.0])
        tan = np.array([-math.sin(th), math.cos(th), 0.0])
        c_beam = np.array([o[0] + r_mid * rad[0], o[1] + r_mid * rad[1], o[2] + elev - deck_t - rad_bh * 0.5])
        rad_beam_solid = checked(_oriented_box(c_beam, rad, tan, z_ax, r_span, rad_bw, rad_bh, f"rad_beam_{i}") - ring_inner - ring_outer, f"rad_beam_{i}")
        parts.append(Part(f"{nid}/radial_beam_{i+1:02d}", "beam", mat, rad_beam_solid, (0.45, 0.57, 0.70)))
        if sup_h > 1e-6:
            for side, r_leg in (("in", r_in + ring_bw * 0.5), ("out", r_out - ring_bw * 0.5)):
                c_leg = np.array([o[0] + r_leg * rad[0], o[1] + r_leg * rad[1], o[2] + z_beam_bot - sup_h * 0.5])
                parts.append(Part(f"{nid}/leg_{i+1:02d}_{side}", "column", mat,
                                  _oriented_box(c_leg, rad, tan, z_ax, sup_sz, sup_sz, sup_h, f"leg_{i}_{side}"),
                                  (0.38, 0.48, 0.60)))

    # 5. Outer arc handrails (posts + top rail + mid rail flush on inner face of posts)
    post_h = hr_h - rail_d
    r_rail_mid = r_out - rail_d * 0.5
    n_posts = plan["OuterPostCount"]
    for i in range(n_posts):
        frac = (i / n_posts) if is_full else (0.5 if n_posts == 1 else i / (n_posts - 1))
        th = start_rad + sweep_rad * frac
        rad = np.array([math.cos(th), math.sin(th), 0.0])
        tan = np.array([-math.sin(th), math.cos(th), 0.0])
        c_post = np.array([o[0] + r_rail_mid * rad[0], o[1] + r_rail_mid * rad[1], o[2] + elev + post_h * 0.5])
        parts.append(Part(f"{nid}/post_outer_{i+1:02d}", "handrail", mat,
                          _oriented_box(c_post, rad, tan, z_ax, rail_d, rail_d, post_h, f"post_outer_{i}"),
                          (0.86, 0.72, 0.24)))

    top_rail_outer = _annular_sector(r_out - rail_d, r_out, start_rad, sweep_rad, is_full, elev + post_h, rail_d, o, "top_rail_outer")
    mid_rail_outer = _annular_sector(r_out - 2.0 * rail_d, r_out - rail_d, start_rad, sweep_rad, is_full, elev + post_h * 0.5 - rail_d * 0.5, rail_d, o, "mid_rail_outer")
    parts.append(Part(f"{nid}/top_rail_outer", "handrail", mat, top_rail_outer, (0.88, 0.74, 0.24)))
    parts.append(Part(f"{nid}/mid_rail_outer", "handrail", mat, mid_rail_outer, (0.88, 0.74, 0.24)))

    # 6. Radial edge handrails when not a full 360-deg ring (zero overlap with outer posts/rails)
    if not is_full:
        side_span = (r_out - 2.0 * rail_d) - r_in
        side_mid_posts = max(1, int(math.ceil(side_span / post_space)))
        for edge_idx, (th, inward_sign) in enumerate(((start_rad, 1.0), (start_rad + sweep_rad, -1.0))):
            rad = np.array([math.cos(th), math.sin(th), 0.0])
            tan = np.array([-math.sin(th), math.cos(th), 0.0]) * inward_sign
            # Offset radially inside the edge by rail_d/2 so posts stay strictly on the deck
            offset_tan = tan * (rail_d * 0.5)
            for k in range(side_mid_posts):
                r_p = r_in + rail_d * 0.5 + max(0.0, side_span - rail_d) * k / max(1, side_mid_posts)
                c_p = np.array([o[0] + r_p * rad[0] + offset_tan[0], o[1] + r_p * rad[1] + offset_tan[1], o[2] + elev + post_h * 0.5])
                parts.append(Part(f"{nid}/post_edge{edge_idx+1}_{k+1:02d}", "handrail", mat,
                                  _oriented_box(c_p, rad, tan, z_ax, rail_d, rail_d, post_h, f"post_edge_{edge_idx}_{k}"),
                                  (0.86, 0.72, 0.24)))
            r_side_mid = r_in + side_span * 0.5
            # Top rail flush on top of edge posts and touching outer top rail
            c_top = np.array([o[0] + r_side_mid * rad[0] + offset_tan[0], o[1] + r_side_mid * rad[1] + offset_tan[1], o[2] + elev + post_h + rail_d * 0.5])
            top_edge_solid = checked(_oriented_box(c_top, rad, tan, z_ax, side_span, rail_d, rail_d, f"top_edge_{edge_idx}") - top_rail_outer, f"top_edge_{edge_idx}")
            parts.append(Part(f"{nid}/top_rail_edge{edge_idx+1}", "handrail", mat, top_edge_solid, (0.88, 0.74, 0.24)))
            # Mid rail flush on inward face of edge posts (zero overlap with posts or outer mid rail)
            offset_mid = tan * (rail_d * 1.5)
            c_mid = np.array([o[0] + r_side_mid * rad[0] + offset_mid[0], o[1] + r_side_mid * rad[1] + offset_mid[1], o[2] + elev + post_h * 0.5])
            mid_edge_solid = checked(_oriented_box(c_mid, rad, tan, z_ax, side_span, rail_d, rail_d, f"mid_edge_{edge_idx}") - mid_rail_outer, f"mid_edge_{edge_idx}")
            parts.append(Part(f"{nid}/mid_rail_edge{edge_idx+1}", "handrail", mat, mid_edge_solid, (0.88, 0.74, 0.24)))

    return Model(KEY, plan, parts, [])
