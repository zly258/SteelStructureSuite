# SPDX-License-Identifier: GPL-3.0-only
"""Parameterized industrial access platform + vertical ladder module primitive.

Replaces 50-200 hand-assembled plate/rail/post/rung nodes with a single
watertight, connected, zero-overlap assembly (GB 4053.1 / 4053.3 compliant
rung spacing <= 300 mm, handrail height >= 1050 mm, toe-kick 100 mm).
"""
from __future__ import annotations

import math
import numpy as np
from manifold3d import Manifold
from .geometry import Model, Part, checked, poly, transformed
from .profile_extrusion import _vec

KEY = "IndustrialPlatformLadder"

ALLOWED_SPEC_KEYS = frozenset({
    "deckWidthMm",
    "deckDepthMm",
    "deckElevationMm",
    "deckThicknessMm",
    "handrailHeightMm",
    "railDiameterMm",
    "kickHeightMm",
    "kickThicknessMm",
    "ladderWidthMm",
    "ladderOffsetXmm",
    "ladderRunoutYmm",
    "rungSpacingMm",
    "rungDiameterMm",
    "includeCage",
    "cageStartHeightMm",
    "cageRadiusMm",
    "kneeCount",
    "kneeDepthMm",
    "role",
    "sourceId",
})


def _num(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def _box_at(x0, x1, y0, y1, z0, z1, label: str) -> Manifold:
    lx, ly, lz = float(x1 - x0), float(y1 - y0), float(z1 - z0)
    if min(lx, ly, lz) <= 0.0:
        raise ValueError(f"{label}: non-positive box dimension ({lx}, {ly}, {lz})")
    return checked(Manifold.cube([lx, ly, lz], center=False).translate([float(x0), float(y0), float(z0)]), label)


def _cyl_z(cx, cy, z0, z1, r, label: str, segs: int = 12) -> Manifold:
    h = float(z1 - z0)
    if h <= 0.0 or r <= 0.0:
        raise ValueError(f"{label}: invalid cylinder")
    return checked(Manifold.cylinder(h, float(r), float(r), segs).translate([float(cx), float(cy), float(z0)]), label)


def _cyl_axis(p0, p1, r, label: str, segs: int = 10) -> Manifold:
    v = np.asarray(p1, dtype=float) - np.asarray(p0, dtype=float)
    L = float(np.linalg.norm(v))
    if L <= 0.0 or r <= 0.0:
        raise ValueError(f"{label}: invalid axis cylinder")
    z = v / L
    ref = np.array([1.0, 0.0, 0.0]) if abs(z[0]) < 0.9 else np.array([0.0, 1.0, 0.0])
    x = np.cross(ref, z)
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    raw = Manifold.cylinder(L, float(r), float(r), segs)
    return checked(transformed(raw, p0, x, y, z), label)


def validate(node):
    if (not isinstance(node, dict)
            or set(node) - {"id", "tag", "structureType", "material", "placement", "industrialPlatformLadder", "trimToHost", "hostConstraint", "pattern"}
            or node.get("structureType") != KEY):
        raise ValueError("IndustrialPlatformLadder requires explicit world geometry definition only")
    p = node.get("placement", {})
    s = node.get("industrialPlatformLadder", {})
    if p.get("mode") != "world" or set(p) - {"mode", "origin", "rotationDeg"}:
        raise ValueError("IndustrialPlatformLadder requires world placement")
    rot = p.get("rotationDeg", 0.0)
    if not _num(rot):
        raise ValueError("Invalid placement.rotationDeg")
    if not isinstance(s, dict) or not {"deckWidthMm", "deckDepthMm", "deckElevationMm", "role"}.issubset(s) or set(s) - ALLOWED_SPEC_KEYS:
        raise ValueError("IndustrialPlatformLadder requires deckWidthMm, deckDepthMm, deckElevationMm, role")
    if not isinstance(node.get("material"), str) or not node["material"].strip():
        raise ValueError("Explicit material required")

    o = _vec(p.get("origin"), 3, 1e8)
    w = float(s["deckWidthMm"])
    d = float(s["deckDepthMm"])
    elev = float(s["deckElevationMm"])
    dt = float(s.get("deckThicknessMm", 12.0))
    hr_h = float(s.get("handrailHeightMm", 1050.0))
    rail_d = float(s.get("railDiameterMm", 38.0))
    kick_h = float(s.get("kickHeightMm", 100.0))
    kick_t = float(s.get("kickThicknessMm", 6.0))
    lad_w = float(s.get("ladderWidthMm", 400.0))
    lad_x = float(s.get("ladderOffsetXmm", 0.0))
    lad_y = float(s.get("ladderRunoutYmm", 45.0))
    rung_sp = float(s.get("rungSpacingMm", 290.0))
    rung_d = float(s.get("rungDiameterMm", 20.0))
    inc_cage = bool(s.get("includeCage", False))
    cage_z0 = float(s.get("cageStartHeightMm", 2200.0))
    cage_r = float(s.get("cageRadiusMm", 380.0))
    knee_n = int(s.get("kneeCount", 2))
    knee_d = float(s.get("kneeDepthMm", 320.0))

    for val, lo, hi, nm in [
        (w, 600.0, 12000.0, "deckWidthMm"),
        (d, 500.0, 4000.0, "deckDepthMm"),
        (elev, 600.0, 30000.0, "deckElevationMm"),
        (dt, 4.0, 30.0, "deckThicknessMm"),
        (hr_h, 900.0, 1300.0, "handrailHeightMm"),
        (rail_d, 25.0, 60.0, "railDiameterMm"),
        (kick_h, 80.0, 200.0, "kickHeightMm"),
        (kick_t, 4.0, 12.0, "kickThicknessMm"),
        (lad_w, 350.0, 600.0, "ladderWidthMm"),
        (lad_y, 20.0, 250.0, "ladderRunoutYmm"),
        (rung_sp, 220.0, 300.0, "rungSpacingMm"),
        (rung_d, 16.0, 32.0, "rungDiameterMm"),
        (cage_r, 320.0, 450.0, "cageRadiusMm"),
        (knee_d, 120.0, 1200.0, "kneeDepthMm"),
    ]:
        if not _num(val) or not (lo <= val <= hi):
            raise ValueError(f"industrialPlatformLadder.{nm} out of range [{lo}, {hi}]")
    if not (2 <= knee_n <= 6):
        raise ValueError("industrialPlatformLadder.kneeCount must be in [2, 6]")
    if abs(lad_x) + lad_w * 0.5 + 80.0 > w * 0.5:
        raise ValueError("Ladder opening must fit inside deck width with >=80 mm side margin")

    return {
        "Node": node, "Origin": o, "RotationDeg": float(rot),
        "W": w, "D": d, "Elev": elev, "Dt": dt,
        "HrH": hr_h, "RailD": rail_d, "KickH": kick_h, "KickT": kick_t,
        "LadW": lad_w, "LadX": lad_x, "LadY": lad_y,
        "RungSp": rung_sp, "RungD": rung_d,
        "IncCage": inc_cage, "CageZ0": cage_z0, "CageR": cage_r,
        "KneeN": knee_n, "KneeD": knee_d,
    }


def build(plan):
    node = plan["Node"]
    nid = node["id"]
    mat = node["material"]
    o = np.asarray(plan["Origin"], dtype=float)
    ang = math.radians(plan["RotationDeg"])
    ca, sa = math.cos(ang), math.sin(ang)
    ax_x, ax_y, ax_z = np.array([ca, sa, 0.0]), np.array([-sa, ca, 0.0]), np.array([0.0, 0.0, 1.0])

    def place(solid: Manifold) -> Manifold:
        if plan["RotationDeg"] == 0.0 and np.allclose(o, 0.0):
            return solid
        return transformed(solid, o, ax_x, ax_y, ax_z)

    W, D, Elev, Dt = plan["W"], plan["D"], plan["Elev"], plan["Dt"]
    HrH, R = plan["HrH"], plan["RailD"] * 0.5
    KickH, KickT = plan["KickH"], plan["KickT"]
    LadW, LadX, LadY = plan["LadW"], plan["LadX"], plan["LadY"]
    RungSp, RungR = plan["RungSp"], plan["RungD"] * 0.5

    gap = 0.1
    z_deck_bot = Elev - Dt
    z_deck_top = Elev
    z_post_bot = z_deck_top + gap
    z_top_center = z_post_bot + HrH - R
    z_post_top = z_top_center - R - gap
    z_mid = z_post_bot + HrH * 0.5

    parts = []
    # 1. Deck plate
    parts.append(Part(f"{nid}/deck", "plate", mat, place(_box_at(-W/2, W/2, 0.0, D, z_deck_bot, z_deck_top, "deck")), (0.64, 0.70, 0.76)))

    # 2. Triangular gusset knee brackets underneath deck
    knee_xs = [-W/2 + 120.0 + i * ((W - 240.0) / (plan["KneeN"] - 1)) for i in range(plan["KneeN"])]
    for i, kx in enumerate(knee_xs):
        tri = poly([[0.0, z_deck_bot - gap], [D - 20.0, z_deck_bot - gap], [0.0, z_deck_bot - plan["KneeD"]]])
        s = transformed(tri.extrude(12.0).translate([0, 0, -6.0]), [kx, 0.0, 0.0], [1,0,0], [0,0,1], [0,-1,0])
        parts.append(Part(f"{nid}/knee_{i+1}", "plate", mat, place(checked(s, f"knee_{i}")), (0.52, 0.60, 0.68)))

    # 3. Corner + opening posts (clean clearance inside kickplates & under top rail)
    post_inset = KickT + R + 12.0
    x_l, x_r = -W/2 + post_inset, W/2 - post_inset
    y_b, y_f = post_inset, D - post_inset
    open_xl = LadX - LadW/2 - 30.0
    open_xr = LadX + LadW/2 + 30.0

    post_coords = [
        ("post_bl", x_l, y_b), ("post_br", x_r, y_b),
        ("post_fl", x_l, y_f), ("post_fr", x_r, y_f),
        ("post_ol", open_xl, y_f), ("post_or", open_xr, y_f),
    ]
    for pname, px, py in post_coords:
        parts.append(Part(f"{nid}/{pname}", "handrail", mat, place(_cyl_z(px, py, z_post_bot, z_post_top, R, pname)), (0.86, 0.72, 0.22)))

    def add_rail(rid, xa, ya, xb, yb, zc, r=R):
        dx, dy = xb - xa, yb - ya
        L = math.hypot(dx, dy)
        if L <= 2.0 * (R + gap) + 5.0:
            return
        ux, uy = dx / L, dy / L
        p0 = [xa + ux * (R + gap), ya + uy * (R + gap), zc]
        p1 = [xb - ux * (R + gap), yb - uy * (R + gap), zc]
        parts.append(Part(f"{nid}/{rid}", "handrail", mat, place(_cyl_axis(p0, p1, r, rid)), (0.86, 0.72, 0.22)))

    # Back, Left, Right, Front-Left, Front-Right rails (top & mid)
    for tag, xa, ya, xb, yb in [
        ("back", x_l, y_b, x_r, y_b),
        ("left", x_l, y_b, x_l, y_f),
        ("right", x_r, y_b, x_r, y_f),
        ("front_l", x_l, y_f, open_xl, y_f),
        ("front_r", open_xr, y_f, x_r, y_f),
    ]:
        add_rail(f"rail_{tag}_top", xa, ya, xb, yb, z_top_center, R * 0.92)
        add_rail(f"rail_{tag}_mid", xa, ya, xb, yb, z_mid, R * 0.78)

    # Outer toe-kick plates (strictly outside posts -> zero overlap)
    parts.append(Part(f"{nid}/kick_back", "handrail", mat, place(_box_at(-W/2, W/2, 0.0, KickT, z_post_bot, z_post_bot + KickH, "kick_b")), (0.86, 0.72, 0.22)))
    parts.append(Part(f"{nid}/kick_left", "handrail", mat, place(_box_at(-W/2, -W/2 + KickT, KickT + gap, D - KickT - gap, z_post_bot, z_post_bot + KickH, "kick_l")), (0.86, 0.72, 0.22)))
    parts.append(Part(f"{nid}/kick_right", "handrail", mat, place(_box_at(W/2 - KickT, W/2, KickT + gap, D - KickT - gap, z_post_bot, z_post_bot + KickH, "kick_r")), (0.86, 0.72, 0.22)))
    if open_xl - (-W/2) > 10.0:
        parts.append(Part(f"{nid}/kick_front_l", "handrail", mat, place(_box_at(-W/2, open_xl, D - KickT, D, z_post_bot, z_post_bot + KickH, "kick_fl")), (0.86, 0.72, 0.22)))
    if W/2 - open_xr > 10.0:
        parts.append(Part(f"{nid}/kick_front_r", "handrail", mat, place(_box_at(open_xr, W/2, D - KickT, D, z_post_bot, z_post_bot + KickH, "kick_fr")), (0.86, 0.72, 0.22)))

    # 4. Vertical ladder (feet at z=0, uniform rungs <= 300 mm, platform tie brackets)
    lad_y_c = D + LadY
    xl, xr = LadX - LadW/2, LadX + LadW/2
    for side, lx in (("l", xl), ("r", xr)):
        parts.append(Part(f"{nid}/lad_foot_{side}", "stair", mat, place(_box_at(lx - 45, lx + 45, lad_y_c - 50, lad_y_c + 50, 0.0, 12.0, f"foot_{side}")), (0.50, 0.58, 0.66)))
        parts.append(Part(f"{nid}/lad_rail_{side}", "stair", mat, place(_box_at(lx - 4, lx + 4, lad_y_c - 30, lad_y_c + 30, 12.1, z_top_center, f"rail_{side}")), (0.50, 0.58, 0.66)))
        # Deck tie bracket connecting deck front edge (D) to ladder rail inner face (lad_y_c - 30)
        parts.append(Part(f"{nid}/lad_tie_{side}", "stair", mat, place(_box_at(lx - 4, lx + 4, D + gap, lad_y_c - 30 - gap, z_deck_bot, z_deck_top, f"tie_{side}")), (0.50, 0.58, 0.66)))

    n_rungs = max(2, int(math.ceil((z_deck_top - 250.0) / RungSp)) + 1)
    dz_rung = (z_deck_top - 250.0) / max(1, n_rungs - 1)
    for i in range(n_rungs):
        rz = 250.0 + i * dz_rung
        parts.append(Part(f"{nid}/rung_{i+1:02d}", "stair", mat, place(_cyl_axis([xl + 4.1, lad_y_c, rz], [xr - 4.1, lad_y_c, rz], RungR, f"rung_{i}")), (0.62, 0.68, 0.74)))

    # Optional safety cage (hoops above cageStartHeightMm)
    if plan["IncCage"] and z_deck_top > plan["CageZ0"] + 200.0:
        cr = plan["CageR"]
        cy_c = lad_y_c + 30.0 + cr * 0.65
        n_hoops = max(2, int(math.ceil((z_deck_top - plan["CageZ0"]) / 850.0)) + 1)
        for i in range(n_hoops):
            hz = plan["CageZ0"] + (z_deck_top - plan["CageZ0"]) * i / (n_hoops - 1)
            # Half-hoop arc (180 deg) on +Y side of ladder
            pts_out = [[LadX + cr * math.cos(math.radians(a)), cy_c - cr * 0.65 + cr * math.sin(math.radians(a))] for a in range(0, 181, 15)]
            pts_in = [[LadX + (cr - 6.0) * math.cos(math.radians(a)), cy_c - cr * 0.65 + (cr - 6.0) * math.sin(math.radians(a))] for a in range(180, -1, -15)]
            hoop = checked(poly(pts_out + pts_in).extrude(40.0).translate([0, 0, hz]), f"cage_hoop_{i}")
            parts.append(Part(f"{nid}/cage_hoop_{i+1}", "stair", mat, place(hoop), (0.50, 0.58, 0.66)))

    return Model(KEY, plan, parts, [])
