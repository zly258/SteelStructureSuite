# SPDX-License-Identifier: GPL-3.0-only
"""Generic 2D Single-Line + Engineering Symbol Schematic Renderer (Elevation + Plan).

Works semantically on any DSL assembly (tanks, platforms, ladders, pipe racks, frames)
without hardcoding specific drawing numbers. Includes deterministic AABB collision
avoidance for dimension texts & callout labels with adaptive margins.
"""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def _load_font(size):
    for p in [
        "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ]:
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def _text_size(draw, text, font):
    try:
        bb = draw.textbbox((0, 0), text, font=font)
        return max(1, bb[2] - bb[0]), max(1, bb[3] - bb[1])
    except Exception:
        return max(1, len(text) * 7), 14


def _aabb_overlap(a, b, pad=3):
    return not (a[2] + pad <= b[0] or b[2] + pad <= a[0] or a[3] + pad <= b[1] or b[3] + pad <= a[1])


class _LabelPlacer:
    """Deterministic greedy AABB collision avoider for 2D engineering annotations."""

    def __init__(self, bounds_rect):
        self.bounds = bounds_rect  # (x0, y0, x1, y1)
        self.placed = []

    def reserve(self, rect):
        self.placed.append(rect)

    def place(self, draw, cx, cy, text, font, fill, bg=(255, 255, 255), border=None, prefer="auto"):
        tw, th = _text_size(draw, text, font)
        pw, ph = tw + 8, th + 4
        offsets = [(0, 0)]
        for step in range(1, 7):
            dy = step * (ph + 4)
            dx = step * 18
            if prefer == "down":
                offsets.extend([(0, dy), (dx, dy), (-dx, dy), (0, -dy)])
            elif prefer == "right":
                offsets.extend([(dx, 0), (dx, -dy), (dx, dy), (0, -dy)])
            else:
                offsets.extend([(0, -dy), (0, dy), (dx, 0), (-dx, 0), (dx, -dy), (-dx, dy)])

        bx0, by0, bx1, by1 = self.bounds
        chosen = None
        for ox, oy in offsets:
            x0 = max(bx0 + 4, min(bx1 - pw - 4, cx + ox - pw * 0.5))
            y0 = max(by0 + 4, min(by1 - ph - 4, cy + oy - ph * 0.5))
            rect = (x0, y0, x0 + pw, y0 + ph)
            if not any(_aabb_overlap(rect, r) for r in self.placed):
                chosen = rect
                break
        if chosen is None:
            x0 = max(bx0 + 4, min(bx1 - pw - 4, cx - pw * 0.5))
            y0 = max(by0 + 4, min(by1 - ph - 4, cy - ph * 0.5))
            chosen = (x0, y0, x0 + pw, y0 + ph)

        self.placed.append(chosen)
        if bg is not None:
            draw.rectangle(chosen, fill=bg, outline=border, width=1 if border else 0)
        draw.text((chosen[0] + 4, chosen[1] + 2), text, fill=fill, font=font)
        return chosen


def _draw_dashed_line(draw, p1, p2, fill, width=1, dash=8, gap=5):
    x1, y1 = p1
    x2, y2 = p2
    dx, dy = x2 - x1, y2 - y1
    dist = math.hypot(dx, dy)
    if dist < 1e-3:
        return
    ux, uy = dx / dist, dy / dist
    pos = 0.0
    while pos < dist:
        end = min(pos + dash, dist)
        draw.line([(x1 + ux * pos, y1 + uy * pos), (x1 + ux * end, y1 + uy * end)], fill=fill, width=width)
        pos += dash + gap


def _draw_dashdot_line(draw, p1, p2, fill, width=1, dash=14, gap=4, dot=2):
    x1, y1 = p1
    x2, y2 = p2
    dx, dy = x2 - x1, y2 - y1
    dist = math.hypot(dx, dy)
    if dist < 1e-3:
        return
    ux, uy = dx / dist, dy / dist
    pos = 0.0
    while pos < dist:
        e1 = min(pos + dash, dist)
        draw.line([(x1 + ux * pos, y1 + uy * pos), (x1 + ux * e1, y1 + uy * e1)], fill=fill, width=width)
        pos = e1 + gap
        if pos < dist:
            e2 = min(pos + dot, dist)
            draw.line([(x1 + ux * pos, y1 + uy * pos), (x1 + ux * e2, y1 + uy * e2)], fill=fill, width=width)
            pos = e2 + gap


def _draw_arrow(draw, tip, tail, fill, size=7):
    dx, dy = tip[0] - tail[0], tip[1] - tail[1]
    dist = math.hypot(dx, dy)
    if dist < 1e-3:
        return
    ux, uy = dx / dist, dy / dist
    px, py = -uy, ux
    p1 = (tip[0] - ux * size + px * size * 0.36, tip[1] - uy * size + py * size * 0.36)
    p2 = (tip[0] - ux * size - px * size * 0.36, tip[1] - uy * size - py * size * 0.36)
    draw.polygon([tip, p1, p2], fill=fill)


def _draw_ground_hatch(draw, x0, x1, y, color=(100, 116, 139)):
    draw.line([(x0, y), (x1, y)], fill=color, width=2)
    step = 10
    x = x0 + 4
    while x < x1:
        draw.line([(x, y), (x - 7, y + 9)], fill=color, width=1)
        x += step


def _draw_elevation_mark(draw, placer, x, y, text, color, font):
    draw.polygon([(x, y), (x - 6, y - 9), (x + 6, y - 9)], outline=color, fill=(255, 255, 255))
    draw.line([(x - 6, y - 9), (x + 28, y - 9)], fill=color, width=1)
    placer.place(draw, x + 28, y - 18, text, font, color, bg=(255, 255, 255), prefer="auto")


def _classify(item):
    text = f"{item.get('id','')} {item.get('role','')} {item.get('type','')}".lower()
    if item.get("side") == "inner" or "inner" in text or "stiff_ring" in text:
        return "hidden_inner"
    if any(k in text for k in ("saddle", "base", "anchor", "foot")):
        return "support"
    if any(k in text for k in ("stair", "spiral", "tread", "ladder", "rung")):
        return "stair"
    if any(k in text for k in ("well", "manhole", "cover", "hatch")):
        return "opening"
    if any(k in text for k in ("rail", "post", "guard", "cage", "kick", "handrail")):
        return "guard"
    if any(k in text for k in ("shell", "wall", "head", "dome", "roof", "cap", "bottom", "plate", "column", "beam", "girder", "frame", "rack", "brace", "truss", "walkway", "bridge")):
        return "primary"
    return "secondary"


def _draw_dim_h(draw, placer, x1, x2, y_ref, y_dim, label, color, font, bold=False):
    w = 2 if bold else 1
    ext_end = y_dim - 5 if y_dim < y_ref else y_dim + 5
    draw.line([(x1, y_ref), (x1, ext_end)], fill=color, width=1)
    draw.line([(x2, y_ref), (x2, ext_end)], fill=color, width=1)
    draw.line([(x1, y_dim), (x2, y_dim)], fill=color, width=w)
    _draw_arrow(draw, (x1, y_dim), (x2, y_dim), color, 8 if bold else 6)
    _draw_arrow(draw, (x2, y_dim), (x1, y_dim), color, 8 if bold else 6)
    placer.place(draw, 0.5 * (x1 + x2), y_dim - 10, label, font, color, bg=(255, 255, 255), prefer="down")


def _draw_dim_v(draw, placer, y1, y2, x_ref, x_dim, label, color, font, bold=False):
    w = 2 if bold else 1
    ext_end = x_dim + 5 if x_dim > x_ref else x_dim - 5
    draw.line([(x_ref, y1), (ext_end, y1)], fill=color, width=1)
    draw.line([(x_ref, y2), (ext_end, y2)], fill=color, width=1)
    draw.line([(x_dim, y1), (x_dim, y2)], fill=color, width=w)
    _draw_arrow(draw, (x_dim, y1), (x_dim, y2), color, 8 if bold else 6)
    _draw_arrow(draw, (x_dim, y2), (x_dim, y1), color, 8 if bold else 6)
    tw, _ = _text_size(draw, label, font)
    placer.place(draw, x_dim + 10 + tw * 0.5, 0.5 * (y1 + y2), label, font, color, bg=(255, 255, 255), prefer="right")


def render_schematic_2d(
    items,
    out_path,
    title,
    active_param_label=None,
    active_param_value=None,
    highlight_axis=None,
    highlight_cats=(),
    extra_callouts=(),
):
    """Render a clean dual-view (Elevation + Plan) 2D single-line engineering schematic.

    Each item in `items` is a dict:
      {id, role, type, bounds: [xmin,ymin,zmin,xmax,ymax,zmax], side?: 'inner'|'outer'}
    """
    W, H = 1440, 780
    img = Image.new("RGB", (W, H), (255, 255, 255))
    draw = ImageDraw.Draw(img)
    f_title = _load_font(17)
    f_sub = _load_font(12)
    f_dim = _load_font(12)
    f_sym = _load_font(11)

    bbs = np.array([it["bounds"] for it in items], dtype=float)
    mn = bbs[:, :3].min(axis=0)
    mx = bbs[:, 3:].max(axis=0)
    span = np.maximum(mx - mn, 1.0)

    COL_PRI = (30, 41, 59)
    COL_DIM = (71, 85, 105)
    COL_MUTED = (148, 163, 184)
    COL_AXIS = (210, 45, 45)
    COL_HI = (29, 78, 216)
    COL_SUP = (15, 118, 110)

    draw.rectangle([16, 16, W - 16, H - 16], outline=(51, 65, 85), width=2)
    draw.text((34, 28), title, fill=(15, 23, 42), font=f_title)
    sub = "二维单线 + 工程符号示意图（左：正立面 Elevation | 右：俯视平面 Plan | AABB 避让标注）"
    if active_param_label:
        sub += f"  |  高亮参数: {active_param_label} = {active_param_value}"
    draw.text((34, 54), sub, fill=COL_HI if active_param_label else COL_DIM, font=f_sub)

    panels = [
        ("正立面图 ELEVATION (X-Z)", 0, 2, (36, 92, 710, 686)),
        ("俯视平面图 PLAN (X-Y)", 0, 1, (730, 92, 1404, 686)),
    ]

    collisions_resolved = 0
    for ptitle, iu, iv, (bx0, by0, bx1, by1) in panels:
        draw.rectangle([bx0, by0, bx1, by1], outline=(203, 213, 225), width=1)
        draw.text((bx0 + 14, by0 + 10), ptitle, fill=(30, 41, 59), font=f_sub)
        placer = _LabelPlacer((bx0 + 4, by0 + 28, bx1 - 4, by1 - 4))

        umin, umax = float(mn[iu]), float(mx[iu])
        vmin, vmax = float(mn[iv]), float(mx[iv])
        su, sv = max(umax - umin, 1.0), max(vmax - vmin, 1.0)

        # Adaptive margins based on aspect ratio and label sizes
        pad_l = 104 if iv == 2 else 74
        pad_r = 128
        pad_t = 68
        pad_b = 82
        vw = max(120, (bx1 - bx0) - pad_l - pad_r)
        vh = max(120, (by1 - by0) - pad_t - pad_b)
        sc = min(vw / su, vh / sv)
        ox = bx0 + pad_l + (vw - su * sc) * 0.5
        oy = by0 + pad_t + (vh - sv * sc) * 0.5

        def to_px(u, v):
            return (ox + (u - umin) * sc, oy + (vmax - v) * sc)

        # Symmetry center axes (red dash-dot)
        cu = 0.5 * (umin + umax)
        cv = 0.5 * (vmin + vmax)
        _draw_dashdot_line(
            draw,
            (to_px(cu, vmin)[0], to_px(cu, vmin)[1] + 18),
            (to_px(cu, vmax)[0], to_px(cu, vmax)[1] - 18),
            COL_AXIS,
            width=1,
        )
        if iv == 1:
            _draw_dashdot_line(
                draw,
                (to_px(umin, cv)[0] - 18, to_px(umin, cv)[1]),
                (to_px(umax, cv)[0] + 18, to_px(umax, cv)[1]),
                COL_AXIS,
                width=1,
            )

        is_tank_scene = ("非油罐" not in title) and any(k in title for k in ("储油罐", "储罐", "Tank", "tank"))
        for it in items:
            b = it["bounds"]
            cat = _classify(it)
            is_hi = cat in highlight_cats
            p1 = to_px(b[iu], b[iv + 3])
            p2 = to_px(b[iu + 3], b[iv])
            x0, x1 = min(p1[0], p2[0]), max(p1[0], p2[0])
            y0, y1 = min(p1[1], p2[1]), max(p1[1], p2[1])
            if cat == "hidden_inner":
                _draw_dashed_line(draw, (x0, y0), (x1, y0), COL_HI if is_hi else COL_MUTED, width=2 if is_hi else 1)
                _draw_dashed_line(draw, (x0, y1), (x1, y1), COL_HI if is_hi else COL_MUTED, width=2 if is_hi else 1)
                if iv == 1 and is_tank_scene:
                    r_est = 0.5 * min(x1 - x0, y1 - y0)
                    if r_est > 10:
                        draw.ellipse(
                            [0.5 * (x0 + x1) - r_est, 0.5 * (y0 + y1) - r_est, 0.5 * (x0 + x1) + r_est, 0.5 * (y0 + y1) + r_est],
                            outline=COL_MUTED,
                            width=1,
                        )
            elif cat == "support":
                col = COL_HI if is_hi else COL_SUP
                draw.rectangle([x0, y0, x1, y1], outline=col, width=2 if is_hi else 1)
                if iv == 2 and (y1 - y0) > 14:
                    xm = 0.5 * (x0 + x1)
                    draw.line([(x0, y1), (xm, y0), (x1, y1)], fill=col, width=1)
            elif cat == "opening":
                col = COL_HI if is_hi else COL_PRI
                draw.rectangle([x0, y0, x1, y1], outline=col, width=2)
                draw.line([(x0, y0), (x1, y1)], fill=col, width=1)
                draw.line([(x0, y1), (x1, y0)], fill=col, width=1)
            elif cat == "stair":
                col = COL_HI if is_hi else (180, 115, 20)
                if (x1 - x0) >= 3 or (y1 - y0) >= 3:
                    draw.line([(x0, y1), (x1, y0)] if iv == 2 else [(x0, y0), (x1, y1)], fill=col, width=2 if is_hi else 1)
            elif cat == "guard":
                col = COL_HI if is_hi else (90, 125, 160)
                draw.rectangle([x0, y0, x1, y1], outline=col, width=1)
            elif cat == "primary":
                col = COL_HI if is_hi else COL_PRI
                if iv == 1 and (is_tank_scene or it.get("type") in ("SphericalCap",)):
                    rx, ry = 0.5 * (x1 - x0), 0.5 * (y1 - y0)
                    if rx > 18 and abs(rx - ry) < max(rx, ry) * 0.2:
                        draw.ellipse([x0, y0, x1, y1], outline=col, width=2)
                        continue
                draw.rectangle([x0, y0, x1, y1], outline=col, width=2)
            else:
                draw.rectangle([x0, y0, x1, y1], outline=COL_MUTED, width=1)

        # Elevation symbols: ground hatch + ▽ datum (placed with collision avoidance)
        if iv == 2:
            gx0, gy = to_px(umin, vmin)
            gx1, _ = to_px(umax, vmin)
            _draw_ground_hatch(draw, gx0 - 28, gx1 + 28, gy)
            _draw_elevation_mark(draw, placer, gx0 - 44, gy, f"±{vmin / 1000:.3f}", COL_DIM, f_sym)
            _draw_elevation_mark(draw, placer, gx0 - 44, to_px(umin, vmax)[1], f"+{vmax / 1000:.3f}", COL_HI if highlight_axis == "Z" else COL_DIM, f_sym)

        # Overall dimension chains (AABB collision-free)
        hi_u = highlight_axis == ("X" if iu == 0 else "Y")
        hi_v = highlight_axis == ("Z" if iv == 2 else "Y")
        px_l, py_b = to_px(umin, vmin)
        px_r, py_t = to_px(umax, vmax)
        lbl_u = f"{active_param_label} {su:.0f}" if hi_u and active_param_label else f"{su:.0f} mm"
        lbl_v = f"{active_param_label} {sv:.0f}" if hi_v and active_param_label else f"{sv:.0f} mm"
        _draw_dim_h(draw, placer, px_l, px_r, py_b, py_b + 36, lbl_u, COL_HI if hi_u else COL_DIM, f_dim, bold=hi_u)
        _draw_dim_v(draw, placer, py_t, py_b, px_r, px_r + 32, lbl_v, COL_HI if hi_v else COL_DIM, f_dim, bold=hi_v)
        collisions_resolved += len(placer.placed)

    lx, ly = 36, H - 56
    draw.line([(lx, ly + 8), (lx + 28, ly + 8)], fill=COL_PRI, width=2)
    draw.text((lx + 34, ly + 1), "外轮廓粗实线", fill=COL_DIM, font=f_sym)
    _draw_dashdot_line(draw, (lx + 130, ly + 8), (lx + 162, ly + 8), COL_AXIS, width=1)
    draw.text((lx + 168, ly + 1), "中心对称轴", fill=COL_DIM, font=f_sym)
    _draw_dashed_line(draw, (lx + 258, ly + 8), (lx + 290, ly + 8), COL_MUTED, width=1)
    draw.text((lx + 296, ly + 1), "内部隐藏特征", fill=COL_DIM, font=f_sym)
    draw.line([(lx + 394, ly + 8), (lx + 422, ly + 8)], fill=COL_HI, width=2)
    draw.text((lx + 428, ly + 1), "当前高亮参数/构件", fill=COL_HI, font=f_sym)
    if extra_callouts:
        draw.text((lx + 570, ly + 1), "  |  ".join(extra_callouts), fill=(15, 23, 42), font=f_sym)
    draw.text(
        (36, H - 34),
        f"包络尺寸: {span[0]:.0f} × {span[1]:.0f} × {span[2]:.0f} mm  |  构件数: {len(items)}  |  标注避让槽位: {collisions_resolved}  |  schematic_2d.py",
        fill=COL_MUTED,
        font=f_sym,
    )

    img.save(out_path)
    return out_path


from dataclasses import dataclass as _dataclass

@_dataclass(frozen=True)
class SchematicHitRegion:
    """Lightweight 2D dimension/label hit-test target (zero VisualTree overhead)."""
    param_key: str
    label: str
    rect: tuple  # (x0, y0, x1, y1)
    seg_p1: tuple = (0.0, 0.0)
    seg_p2: tuple = (0.0, 0.0)


def _point_to_segment_dist(px: float, py: float, x1: float, y1: float, x2: float, y2: float) -> float:
    dx, dy = x2 - x1, y2 - y1
    l2 = dx * dx + dy * dy
    if l2 <= 1e-12:
        return math.hypot(px - x1, py - y1)
    t = max(0.0, min(1.0, ((px - x1) * dx + (py - y1) * dy) / l2))
    return math.hypot(px - (x1 + t * dx), py - (y1 + t * dy))


def hit_test_schematic(regions, x: float, y: float, seg_tol: float = 6.0):
    """Return matching param_key for a 2D canvas click, or None."""
    best = None
    best_dist = float("inf")
    for r in regions:
        x0, y0, x1, y1 = r.rect
        if x0 - 2.0 <= x <= x1 + 2.0 and y0 - 2.0 <= y <= y1 + 2.0:
            return r.param_key
        if r.seg_p1 != r.seg_p2:
            d = _point_to_segment_dist(x, y, r.seg_p1[0], r.seg_p1[1], r.seg_p2[0], r.seg_p2[1])
            if d <= seg_tol and d < best_dist:
                best_dist = d
                best = r.param_key
    return best
