# SPDX-License-Identifier: GPL-3.0-only
"""Standalone Exact Analytical Mesh HLR & 4-View DXF Exporter for Manifold3D.

Zero CAD dependency. Designed to drop directly into:
    workbench/workbench/hlr_dxf.py
and work seamlessly with `workbench.engine.Model` (`model.parts[i].solid`).

Key Features:
    - Per-view hidden line control (`view_hidden={"front": True, "side": True,
      "plan": True, "iso": False}` by default — isometric omits hidden lines).
    - Smart crease angle default (`38.0°`) so 12/16/28/32-sided cylinder walls
      (bolt holes, pipes, fillets) NEVER emit spurious vertical facet seams,
      keeping only true silhouette & real structural crease edges.
    - Native DXF curve reconstruction:
        * Orthographic circles/arcs -> native `CIRCLE` / `ARC`
        * Isometric/oblique projected circles/arcs -> native `ELLIPSE`
    - Exact analytical Cyrus-Beck 2D segment-vs-triangle clipping + collinear
      welding + 1D visible-from-hidden interval subtraction.
"""
from __future__ import annotations

import math
import time
from dataclasses import dataclass, field
from pathlib import Path
from typing import Mapping, Sequence

import numpy as np

try:
    import ezdxf
except ImportError:
    ezdxf = None


DEFAULT_VIEW_HIDDEN: dict[str, bool] = {
    "front": True,
    "side": True,
    "plan": True,
    "iso": False,
}


# ---------------------------------------------------------------------------
# Data structures
# ---------------------------------------------------------------------------

@dataclass(frozen=True)
class ViewSpec:
    """Orthographic or isometric camera projection basis (right-handed)."""
    name: str
    title: str
    u_axis: tuple[float, float, float]
    v_axis: tuple[float, float, float]
    view_dir: tuple[float, float, float]  # points FROM model TOWARD camera

    def basis_matrix(self) -> np.ndarray:
        u = np.asarray(self.u_axis, dtype=np.float64)
        v = np.asarray(self.v_axis, dtype=np.float64)
        w = np.asarray(self.view_dir, dtype=np.float64)
        u = u / np.linalg.norm(u)
        w = w / np.linalg.norm(w)
        v = v - np.dot(v, w) * w
        v = v / np.linalg.norm(v)
        return np.vstack([u, v, w])  # shape (3, 3): rows are u, v, depth


@dataclass(frozen=True)
class Arc2D:
    """Native 2D circular arc or full circle reconstructed from mesh edges."""
    cx: float
    cy: float
    radius: float
    start_deg: float = 0.0
    end_deg: float = 360.0
    is_full_circle: bool = False


@dataclass(frozen=True)
class Ellipse2D:
    """Native 2D ellipse or elliptical arc (e.g. circles projected in Isometric view)."""
    cx: float
    cy: float
    major_dx: float  # major axis vector from center to major vertex
    major_dy: float
    ratio: float     # minor_radius / major_radius in (0, 1]
    start_param: float = 0.0
    end_param: float = 2.0 * math.pi
    is_full: bool = True


def default_four_views() -> list[ViewSpec]:
    """Standard 4 views matching SteelStructureSuite conventions."""
    iso_w = np.array([-1.0, -1.0, 1.0], dtype=np.float64)
    iso_w /= np.linalg.norm(iso_w)
    iso_u = np.array([1.0, -1.0, 0.0], dtype=np.float64)
    iso_u /= np.linalg.norm(iso_u)
    iso_v = np.cross(iso_w, iso_u)
    iso_v /= np.linalg.norm(iso_v)
    return [
        ViewSpec("front", "正立面图", (1.0, 0.0, 0.0), (0.0, 0.0, 1.0), (0.0, -1.0, 0.0)),
        ViewSpec("side",  "侧立面图", (0.0, 1.0, 0.0), (0.0, 0.0, 1.0), (1.0,  0.0, 0.0)),
        ViewSpec("plan",  "平面图",   (1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0,  0.0, 1.0)),
        ViewSpec("iso",   "轴测图",   tuple(iso_u),    tuple(iso_v),    tuple(iso_w)),
    ]


@dataclass
class HlrViewResult:
    """2D projected HLR primitives for a single view."""
    spec: ViewSpec
    visible: np.ndarray  # shape (N, 4): [x0, y0, x1, y1]
    hidden: np.ndarray   # shape (M, 4): [x0, y0, x1, y1]
    visible_arcs: list[Arc2D] = field(default_factory=list)
    hidden_arcs: list[Arc2D] = field(default_factory=list)
    visible_ellipses: list[Ellipse2D] = field(default_factory=list)
    hidden_ellipses: list[Ellipse2D] = field(default_factory=list)
    bounds: tuple[float, float, float, float] = (0.0, 0.0, 1.0, 1.0)
    stats: dict = field(default_factory=dict)

    @property
    def width(self) -> float:
        return max(0.0, self.bounds[2] - self.bounds[0])

    @property
    def height(self) -> float:
        return max(0.0, self.bounds[3] - self.bounds[1])


# ---------------------------------------------------------------------------
# Core Exact Analytical Mesh HLR
# ---------------------------------------------------------------------------

def _extract_part_mesh(solid) -> tuple[np.ndarray, np.ndarray]:
    """Extract (verts_Nx3, tris_Mx3) float64/int32 from a manifold3d.Manifold."""
    mesh = solid.to_mesh()
    verts = np.asarray(mesh.vert_properties, dtype=np.float64)[:, :3]
    tris = np.asarray(mesh.tri_verts, dtype=np.int32)
    return verts, tris


def _extract_feature_and_silhouette_edges(
    verts: np.ndarray,
    tris: np.ndarray,
    view_dir: np.ndarray,
    cos_crease: float,
    tri_offset: int,
    include_back_creases: bool = True,
) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Return candidate crease + silhouette edges for a single watertight part mesh."""
    if len(tris) == 0:
        empty3 = np.empty((0, 3), dtype=np.float64)
        empty1 = np.empty((0,), dtype=np.int32)
        return empty3, empty3, empty1, empty1

    v0 = verts[tris[:, 0]]
    v1 = verts[tris[:, 1]]
    v2 = verts[tris[:, 2]]
    normals = np.cross(v1 - v0, v2 - v0)
    lengths = np.linalg.norm(normals, axis=1, keepdims=True)
    valid_n = lengths[:, 0] > 1e-12
    normals[valid_n] /= lengths[valid_n]
    dot_v = normals @ view_dir  # > 0 means front-facing

    m = len(tris)
    a = np.concatenate([tris[:, 0], tris[:, 1], tris[:, 2]])
    b = np.concatenate([tris[:, 1], tris[:, 2], tris[:, 0]])
    tri_ids = np.tile(np.arange(m, dtype=np.int32), 3)

    u = np.minimum(a, b).astype(np.int64)
    v = np.maximum(a, b).astype(np.int64)
    n_verts = len(verts)
    edge_keys = u * n_verts + v

    order = np.argsort(edge_keys, kind="mergesort")
    sorted_keys = edge_keys[order]
    sorted_tris = tri_ids[order]
    sorted_u = u[order]
    sorted_v = v[order]

    is_new = np.empty(len(sorted_keys), dtype=bool)
    is_new[0] = True
    is_new[1:] = sorted_keys[1:] != sorted_keys[:-1]
    starts = np.flatnonzero(is_new)
    counts = np.diff(np.append(starts, len(sorted_keys)))

    kept_u, kept_v, kept_t1, kept_t2 = [], [], [], []

    bnd = starts[counts == 1]
    if len(bnd) > 0:
        kept_u.append(sorted_u[bnd])
        kept_v.append(sorted_v[bnd])
        kept_t1.append(sorted_tris[bnd] + tri_offset)
        kept_t2.append(np.full(len(bnd), -1, dtype=np.int32))

    pair = starts[counts == 2]
    if len(pair) > 0:
        t1 = sorted_tris[pair]
        t2 = sorted_tris[pair + 1]
        cos_ang = np.einsum("ij,ij->i", normals[t1], normals[t2])
        is_crease = cos_ang < cos_crease

        d1 = dot_v[t1]
        d2 = dot_v[t2]
        # True silhouette: one face strictly front-facing, the other strictly back-facing or edge-on
        is_sil = (d1 > 1e-6) != (d2 > 1e-6)
        not_both_edge_on = (np.abs(d1) > 1e-6) | (np.abs(d2) > 1e-6)

        if include_back_creases:
            keep = is_crease | (is_sil & not_both_edge_on)
        else:
            # When hidden lines are off, drop creases whose BOTH faces point away from camera
            any_front = (d1 > -1e-6) | (d2 > -1e-6)
            keep = (is_crease & any_front) | (is_sil & not_both_edge_on)

        if np.any(keep):
            idx = pair[keep]
            kept_u.append(sorted_u[idx])
            kept_v.append(sorted_v[idx])
            kept_t1.append(t1[keep] + tri_offset)
            kept_t2.append(t2[keep] + tri_offset)

    multi = starts[counts > 2]
    if len(multi) > 0:
        kept_u.append(sorted_u[multi])
        kept_v.append(sorted_v[multi])
        kept_t1.append(sorted_tris[multi] + tri_offset)
        kept_t2.append(sorted_tris[multi + 1] + tri_offset)

    if not kept_u:
        empty3 = np.empty((0, 3), dtype=np.float64)
        empty1 = np.empty((0,), dtype=np.int32)
        return empty3, empty3, empty1, empty1

    return (
        verts[np.concatenate(kept_u)],
        verts[np.concatenate(kept_v)],
        np.concatenate(kept_t1),
        np.concatenate(kept_t2),
    )


def _merge_intervals(intervals: list[tuple[float, float]], eps: float = 1e-6) -> list[tuple[float, float]]:
    if not intervals:
        return []
    intervals.sort(key=lambda x: x[0])
    merged = [intervals[0]]
    for a, b in intervals[1:]:
        la, lb = merged[-1]
        if a <= lb + eps:
            if b > lb:
                merged[-1] = (la, b)
        else:
            merged.append((a, b))
    return merged


def _complement_intervals(
    occluded: list[tuple[float, float]],
    min_len: float = 1e-6,
) -> list[tuple[float, float]]:
    if not occluded:
        return [(0.0, 1.0)]
    vis = []
    cur = 0.0
    for a, b in occluded:
        if a > cur + min_len:
            vis.append((cur, a))
        if b > cur:
            cur = b
    if 1.0 > cur + min_len:
        vis.append((cur, 1.0))
    return vis


def _canonical_line_params(segs: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    dx = segs[:, 2] - segs[:, 0]
    dy = segs[:, 3] - segs[:, 1]
    length = np.hypot(dx, dy)
    nx = dx / length
    ny = dy / length
    flip = (nx < -1e-9) | ((np.abs(nx) <= 1e-9) & (ny < 0.0))
    nx = np.where(flip, -nx, nx)
    ny = np.where(flip, -ny, ny)
    off = nx * segs[:, 1] - ny * segs[:, 0]
    t0 = segs[:, 0] * nx + segs[:, 1] * ny
    t1 = segs[:, 2] * nx + segs[:, 3] * ny
    return nx, ny, off, np.minimum(t0, t1), np.maximum(t0, t1)


def _weld_collinear_segments(
    segs: np.ndarray,
    pos_tol: float = 0.08,
    ang_tol: float = 1e-4,
    min_seg_len: float = 0.05,
) -> np.ndarray:
    """Merge collinear touching/overlapping 2D segments cleanly without bucket-edge misses."""
    if len(segs) == 0:
        return np.empty((0, 4), dtype=np.float64)

    lengths = np.hypot(segs[:, 2] - segs[:, 0], segs[:, 3] - segs[:, 1])
    segs = segs[lengths >= min_seg_len]
    if len(segs) == 0:
        return np.empty((0, 4), dtype=np.float64)

    nx, ny, off, lo, hi = _canonical_line_params(segs)
    angles = np.arctan2(ny, nx)
    order = np.lexsort((lo, off, angles))
    angles, nx, ny, off, lo, hi, segs = (
        angles[order], nx[order], ny[order], off[order], lo[order], hi[order], segs[order]
    )

    out = []
    n = len(segs)
    i = 0
    while i < n:
        j = i + 1
        a_ref = angles[i]
        while j < n and abs(angles[j] - a_ref) <= ang_tol:
            j += 1
        sub_idx = np.lexsort((lo[i:j], off[i:j])) + i
        k = 0
        m = len(sub_idx)
        while k < m:
            idx0 = sub_idx[k]
            o_ref = off[idx0]
            k2 = k + 1
            while k2 < m and abs(off[sub_idx[k2]] - o_ref) <= pos_tol:
                k2 += 1
            grp = sub_idx[k:k2]
            if len(grp) == 1:
                out.append(segs[grp[0]])
            else:
                g_ord = grp[np.argsort(lo[grp])]
                w = hi[g_ord] - lo[g_ord]
                w_sum = np.sum(w)
                mnx = float(np.sum(nx[g_ord] * w) / w_sum)
                mny = float(np.sum(ny[g_ord] * w) / w_sum)
                mn_len = math.hypot(mnx, mny)
                mnx /= mn_len
                mny /= mn_len
                moff = float(np.sum(off[g_ord] * w) / w_sum)

                cur_lo = float(lo[g_ord[0]])
                cur_hi = float(hi[g_ord[0]])
                for g_i in g_ord[1:]:
                    if lo[g_i] <= cur_hi + pos_tol:
                        if hi[g_i] > cur_hi:
                            cur_hi = float(hi[g_i])
                    else:
                        if cur_hi - cur_lo >= min_seg_len:
                            out.append([
                                cur_lo * mnx - moff * mny, cur_lo * mny + moff * mnx,
                                cur_hi * mnx - moff * mny, cur_hi * mny + moff * mnx,
                            ])
                        cur_lo = float(lo[g_i])
                        cur_hi = float(hi[g_i])
                if cur_hi - cur_lo >= min_seg_len:
                    out.append([
                        cur_lo * mnx - moff * mny, cur_lo * mny + moff * mnx,
                        cur_hi * mnx - moff * mny, cur_hi * mny + moff * mnx,
                    ])
            k = k2
        i = j

    return np.asarray(out, dtype=np.float64) if out else np.empty((0, 4), dtype=np.float64)


def _subtract_visible_from_hidden(
    hidden: np.ndarray,
    visible: np.ndarray,
    pos_tol: float = 0.08,
    ang_tol: float = 1e-4,
    min_seg_len: float = 0.15,
) -> np.ndarray:
    """Exact 1D interval subtraction: remove any part of a hidden segment covered by collinear visible segments."""
    if len(hidden) == 0 or len(visible) == 0:
        return hidden

    vnx, vny, voff, vlo, vhi = _canonical_line_params(visible)
    vang = np.arctan2(vny, vnx)
    v_order = np.argsort(vang)
    vang, voff, vlo, vhi = vang[v_order], voff[v_order], vlo[v_order], vhi[v_order]

    hnx, hny, hoff, hlo, hhi = _canonical_line_params(hidden)
    hang = np.arctan2(hny, hnx)

    kept = []
    for i in range(len(hidden)):
        a = hang[i]
        left = int(np.searchsorted(vang, a - ang_tol, side="left"))
        right = int(np.searchsorted(vang, a + ang_tol, side="right"))
        if left >= right:
            kept.append(hidden[i])
            continue

        o = hoff[i]
        mask = np.abs(voff[left:right] - o) <= pos_tol
        if not np.any(mask):
            kept.append(hidden[i])
            continue

        s0, s1 = float(hlo[i]), float(hhi[i])
        cov = []
        for a0, b0 in zip(vlo[left:right][mask], vhi[left:right][mask]):
            ca = max(s0, float(a0) - pos_tol)
            cb = min(s1, float(b0) + pos_tol)
            if cb > ca:
                cov.append((ca, cb))

        if not cov:
            kept.append(hidden[i])
            continue

        cov = _merge_intervals(cov, eps=pos_tol)
        nx_i, ny_i = float(hnx[i]), float(hny[i])
        cur = s0
        for ca, cb in cov:
            if ca > cur + min_seg_len:
                kept.append([cur * nx_i - o * ny_i, cur * ny_i + o * nx_i, ca * nx_i - o * ny_i, ca * ny_i + o * nx_i])
            if cb > cur:
                cur = cb
        if s1 > cur + min_seg_len:
            kept.append([cur * nx_i - o * ny_i, cur * ny_i + o * nx_i, s1 * nx_i - o * ny_i, s1 * ny_i + o * nx_i])

    return np.asarray(kept, dtype=np.float64) if kept else np.empty((0, 4), dtype=np.float64)


# ---------------------------------------------------------------------------
# Native CIRCLE / ARC / ELLIPSE Reconstruction
# ---------------------------------------------------------------------------

def _kasa_circle_fit(pts: np.ndarray) -> tuple[float, float, float] | None:
    """Least-squares circle fit on 2D points (M, 2). Returns (cx, cy, r) or None."""
    if len(pts) < 3:
        return None
    mean = np.mean(pts, axis=0)
    x = pts[:, 0] - mean[0]
    y = pts[:, 1] - mean[1]
    A = np.column_stack([2.0 * x, 2.0 * y, np.ones(len(pts), dtype=np.float64)])
    b = x * x + y * y
    try:
        sol, _, rank, _ = np.linalg.lstsq(A, b, rcond=None)
    except np.linalg.LinAlgError:
        return None
    if rank < 3:
        return None
    cx, cy, c = float(sol[0]), float(sol[1]), float(sol[2])
    r2 = cx * cx + cy * cy + c
    if r2 <= 1e-6:
        return None
    return cx + float(mean[0]), cy + float(mean[1]), math.sqrt(r2)


def _try_fit_arc_from_points(
    pts: np.ndarray,
    is_closed: bool,
    min_r: float = 2.0,
    max_r: float = 25000.0,
    min_sweep_deg: float = 22.0,
) -> Arc2D | None:
    """Validate whether an ordered polyline `pts` is a true circular arc or full circle."""
    if len(pts) < (6 if is_closed else 5):
        return None
    fit_pts = pts[:-1] if is_closed else pts
    fitted = _kasa_circle_fit(fit_pts)
    if fitted is None:
        return None
    cx, cy, r = fitted
    if not (min_r <= r <= max_r):
        return None

    rad_tol = max(0.06, min(0.5, r * 0.004))
    dists = np.hypot(fit_pts[:, 0] - cx, fit_pts[:, 1] - cy)
    if float(np.max(np.abs(dists - r))) > rad_tol:
        return None

    diffs = np.diff(pts, axis=0)
    chords = np.hypot(diffs[:, 0], diffs[:, 1])
    if float(np.max(chords)) > r * 0.85:
        return None

    angs = np.arctan2(pts[:, 1] - cy, pts[:, 0] - cx)
    d_angs = (np.diff(angs) + math.pi) % (2.0 * math.pi) - math.pi
    signs = np.sign(d_angs)
    if not (np.all(signs > 0) or np.all(signs < 0)):
        return None

    total_sweep_rad = float(np.sum(d_angs))
    total_sweep_deg = abs(math.degrees(total_sweep_rad))
    if total_sweep_deg < min_sweep_deg:
        return None

    if is_closed and abs(total_sweep_deg - 360.0) <= 5.0:
        return Arc2D(cx=cx, cy=cy, radius=r, start_deg=0.0, end_deg=360.0, is_full_circle=True)

    a0 = math.degrees(float(angs[0])) % 360.0
    a1 = math.degrees(float(angs[-1])) % 360.0
    if total_sweep_rad > 0:
        return Arc2D(cx=cx, cy=cy, radius=r, start_deg=a0, end_deg=a1, is_full_circle=False)
    else:
        return Arc2D(cx=cx, cy=cy, radius=r, start_deg=a1, end_deg=a0, is_full_circle=False)


def _try_fit_ellipse_from_points(
    pts: np.ndarray,
    is_closed: bool,
    min_r: float = 2.0,
    max_r: float = 25000.0,
    min_sweep_deg: float = 35.0,
) -> Ellipse2D | None:
    """Fit a 2D ellipse/elliptical arc to projected isometric circles via normalized SVD conic fit."""
    if len(pts) < (7 if is_closed else 6):
        return None
    fit_pts = pts[:-1] if is_closed else pts

    mean = np.mean(fit_pts, axis=0)
    centered = fit_pts - mean
    scale = float(np.max(np.abs(centered)))
    if scale < 1e-3:
        return None
    x = centered[:, 0] / scale
    y = centered[:, 1] / scale

    # Algebraic conic: A x^2 + B x y + C y^2 + D x + E y + F = 0
    D_mat = np.column_stack([x * x, x * y, y * y, x, y, np.ones(len(x), dtype=np.float64)])
    try:
        _, _, vt = np.linalg.svd(D_mat, full_matrices=False)
    except np.linalg.LinAlgError:
        return None
    A, B, C, D, E, F = vt[-1]

    # Must be an ellipse: B^2 - 4 A C < 0
    disc = B * B - 4.0 * A * C
    if disc >= -1e-8:
        return None

    # Ensure A > 0
    if A < 0:
        A, B, C, D, E, F = -A, -B, -C, -D, -E, -F

    # Center in normalized coordinates
    cx_n = (2.0 * C * D - B * E) / disc
    cy_n = (2.0 * A * E - B * D) / disc

    # Translate conic to center
    F_c = A * cx_n * cx_n + B * cx_n * cy_n + C * cy_n * cy_n + D * cx_n + E * cy_n + F
    if F_c >= -1e-10:
        return None

    # Eigen-decomposition of quadratic form Q = [[A, B/2], [B/2, C]]
    Q = np.array([[A, B * 0.5], [B * 0.5, C]], dtype=np.float64)
    eigvals, eigvecs = np.linalg.eigh(Q)
    if eigvals[0] <= 0 or eigvals[1] <= 0:
        return None

    # Semi-axes in normalized coords: a = sqrt(-F_c / lambda_min), b = sqrt(-F_c / lambda_max)
    a_semi = math.sqrt(-F_c / float(eigvals[0])) * scale
    b_semi = math.sqrt(-F_c / float(eigvals[1])) * scale
    if not (min_r <= b_semi <= a_semi <= max_r):
        return None
    ratio = b_semi / a_semi
    if ratio < 0.08:  # reject degenerate ultra-flat slivers
        return None

    cx = cx_n * scale + float(mean[0])
    cy = cy_n * scale + float(mean[1])

    # Major axis unit vector (eigenvector for smallest eigenvalue)
    maj_u = eigvecs[:, 0]
    min_u = eigvecs[:, 1]
    # Ensure right-handed (maj_u, min_u)
    if maj_u[0] * min_u[1] - maj_u[1] * min_u[0] < 0:
        min_u = -min_u

    # Validate geometric accuracy: map points into unit circle space (p_maj/a, p_min/b)
    rel = pts - np.array([cx, cy])
    u_local = (rel[:, 0] * maj_u[0] + rel[:, 1] * maj_u[1]) / a_semi
    v_local = (rel[:, 0] * min_u[0] + rel[:, 1] * min_u[1]) / b_semi
    unit_r = np.hypot(u_local, v_local)
    # Approximate geometric distance error in mm: |unit_r - 1| * b_semi
    err_mm = np.abs(unit_r - 1.0) * b_semi
    tol_mm = max(0.08, min(0.55, a_semi * 0.006))
    if float(np.max(err_mm)) > tol_mm:
        return None

    params = np.arctan2(v_local, u_local)
    d_params = (np.diff(params) + math.pi) % (2.0 * math.pi) - math.pi
    signs = np.sign(d_params)
    if not (np.all(signs > 0) or np.all(signs < 0)):
        return None

    total_sweep = float(np.sum(d_params))
    if abs(math.degrees(total_sweep)) < min_sweep_deg:
        return None

    maj_dx = float(maj_u[0] * a_semi)
    maj_dy = float(maj_u[1] * a_semi)
    if is_closed and abs(abs(math.degrees(total_sweep)) - 360.0) <= 6.0:
        return Ellipse2D(cx=cx, cy=cy, major_dx=maj_dx, major_dy=maj_dy, ratio=ratio, is_full=True)

    p0 = float(params[0]) % (2.0 * math.pi)
    p1 = float(params[-1]) % (2.0 * math.pi)
    if total_sweep > 0:
        return Ellipse2D(cx=cx, cy=cy, major_dx=maj_dx, major_dy=maj_dy, ratio=ratio, start_param=p0, end_param=p1, is_full=False)
    else:
        return Ellipse2D(cx=cx, cy=cy, major_dx=maj_dx, major_dy=maj_dy, ratio=ratio, start_param=p1, end_param=p0, is_full=False)


def fit_curves_from_segments(
    segs: np.ndarray,
    snap_tol: float = 0.05,
) -> tuple[np.ndarray, list[Arc2D], list[Ellipse2D]]:
    """Convert discretized circular/elliptical chains into native Arc2D / Circle / Ellipse2D."""
    if len(segs) < 4:
        return segs, [], []

    def qkey(x: float, y: float) -> tuple[int, int]:
        return (int(round(x / snap_tol)), int(round(y / snap_tol)))

    adj: dict[tuple[int, int], list[int]] = {}
    seg_keys: list[tuple[tuple[int, int], tuple[int, int]]] = []
    for i, (x0, y0, x1, y1) in enumerate(segs):
        k0, k1 = qkey(float(x0), float(y0)), qkey(float(x1), float(y1))
        seg_keys.append((k0, k1))
        adj.setdefault(k0, []).append(i)
        adj.setdefault(k1, []).append(i)

    def _can_continue(seg_a: int, seg_b: int, shared_k: tuple[int, int]) -> bool:
        ka0, ka1 = seg_keys[seg_a]
        kb0, kb1 = seg_keys[seg_b]
        va = (segs[seg_a, 2] - segs[seg_a, 0], segs[seg_a, 3] - segs[seg_a, 1]) if ka1 == shared_k else (segs[seg_a, 0] - segs[seg_a, 2], segs[seg_a, 1] - segs[seg_a, 3])
        vb = (segs[seg_b, 2] - segs[seg_b, 0], segs[seg_b, 3] - segs[seg_b, 1]) if kb0 == shared_k else (segs[seg_b, 0] - segs[seg_b, 2], segs[seg_b, 1] - segs[seg_b, 3])

        la, lb = math.hypot(va[0], va[1]), math.hypot(vb[0], vb[1])
        if la < 1e-6 or lb < 1e-6:
            return False
        if max(la, lb) / min(la, lb) > 2.8:
            return False
        cos_t = max(-1.0, min(1.0, (va[0] * vb[0] + va[1] * vb[1]) / (la * lb)))
        turn_deg = math.degrees(math.acos(cos_t))
        return 1.5 <= turn_deg <= 52.0

    visited = np.zeros(len(segs), dtype=bool)
    consumed = np.zeros(len(segs), dtype=bool)
    arcs: list[Arc2D] = []
    ellipses: list[Ellipse2D] = []

    def _trace_from(start_seg: int) -> tuple[list[int], list[tuple[float, float]], bool]:
        visited[start_seg] = True
        k0, k1 = seg_keys[start_seg]
        chain_segs = [start_seg]
        chain_pts = [(float(segs[start_seg, 0]), float(segs[start_seg, 1])),
                     (float(segs[start_seg, 2]), float(segs[start_seg, 3]))]
        cur_seg, cur_k = start_seg, k1

        while True:
            inc = adj.get(cur_k, [])
            if len(inc) != 2:
                break
            nxt = inc[0] if inc[1] == cur_seg else inc[1]
            if nxt == start_seg:
                return chain_segs, chain_pts, True
            if visited[nxt] or not _can_continue(cur_seg, nxt, cur_k):
                break
            visited[nxt] = True
            nk0, nk1 = seg_keys[nxt]
            if nk0 == cur_k:
                chain_pts.append((float(segs[nxt, 2]), float(segs[nxt, 3])))
                cur_k = nk1
            else:
                chain_pts.append((float(segs[nxt, 0]), float(segs[nxt, 1])))
                cur_k = nk0
            chain_segs.append(nxt)
            cur_seg = nxt

        cur_seg, cur_k = start_seg, k0
        pre_segs, pre_pts = [], []
        while True:
            inc = adj.get(cur_k, [])
            if len(inc) != 2:
                break
            nxt = inc[0] if inc[1] == cur_seg else inc[1]
            if visited[nxt] or not _can_continue(nxt, cur_seg, cur_k):
                break
            visited[nxt] = True
            nk0, nk1 = seg_keys[nxt]
            if nk1 == cur_k:
                pre_pts.append((float(segs[nxt, 0]), float(segs[nxt, 1])))
                cur_k = nk0
            else:
                pre_pts.append((float(segs[nxt, 2]), float(segs[nxt, 3])))
                cur_k = nk1
            pre_segs.append(nxt)
            cur_seg = nxt

        if pre_segs:
            pre_segs.reverse()
            pre_pts.reverse()
            chain_segs = pre_segs + chain_segs
            chain_pts = pre_pts + chain_pts

        is_closed = (len(chain_pts) >= 4 and math.hypot(chain_pts[0][0] - chain_pts[-1][0], chain_pts[0][1] - chain_pts[-1][1]) <= snap_tol * 2.0)
        return chain_segs, chain_pts, is_closed

    for i in range(len(segs)):
        if visited[i]:
            continue
        c_segs, c_pts, is_closed = _trace_from(i)
        if len(c_segs) < 4:
            continue
        pts_arr = np.asarray(c_pts, dtype=np.float64)
        arc = _try_fit_arc_from_points(pts_arr, is_closed=is_closed)
        if arc is not None:
            arcs.append(arc)
            consumed[c_segs] = True
            continue
        ell = _try_fit_ellipse_from_points(pts_arr, is_closed=is_closed)
        if ell is not None:
            ellipses.append(ell)
            consumed[c_segs] = True

    return segs[~consumed], arcs, ellipses


# ---------------------------------------------------------------------------
# Main View HLR Solver
# ---------------------------------------------------------------------------

def compute_view_hlr(
    solids: Sequence,
    spec: ViewSpec,
    crease_angle_deg: float = 38.0,
    include_hidden: bool = True,
    fit_curves: bool = True,
    grid_res: int = 48,
    depth_eps: float = 1e-2,
) -> HlrViewResult:
    """Compute exact analytical HLR lines + native arcs/circles/ellipses for Manifold solids."""
    t_start = time.perf_counter()
    basis = spec.basis_matrix()
    view_dir = basis[2]
    cos_crease = math.cos(math.radians(crease_angle_deg))

    all_verts_list, all_tris_list = [], []
    edge_p0_list, edge_p1_list, edge_t1_list, edge_t2_list = [], [], [], []

    v_offset = 0
    t_offset = 0
    for solid in solids:
        if solid is None:
            continue
        verts, tris = _extract_part_mesh(solid)
        if len(tris) == 0:
            continue
        ep0, ep1, et1, et2 = _extract_feature_and_silhouette_edges(
            verts, tris, view_dir, cos_crease, t_offset,
            include_back_creases=include_hidden,
        )
        all_verts_list.append(verts)
        all_tris_list.append(tris + v_offset)
        if len(ep0) > 0:
            edge_p0_list.append(ep0)
            edge_p1_list.append(ep1)
            edge_t1_list.append(et1)
            edge_t2_list.append(et2)
        v_offset += len(verts)
        t_offset += len(tris)

    if not all_tris_list or not edge_p0_list:
        empty = np.empty((0, 4), dtype=np.float64)
        return HlrViewResult(spec, empty, empty, [], [], [], [], (0.0, 0.0, 1.0, 1.0), {"elapsed_s": 0.0})

    verts_3d = np.vstack(all_verts_list)
    tris_all = np.vstack(all_tris_list)
    e_p0_3d = np.vstack(edge_p0_list)
    e_p1_3d = np.vstack(edge_p1_list)
    e_t1 = np.concatenate(edge_t1_list)
    e_t2 = np.concatenate(edge_t2_list)

    verts_proj = verts_3d @ basis.T
    ep0 = e_p0_3d @ basis.T
    ep1 = e_p1_3d @ basis.T

    e_len_2d = np.hypot(ep1[:, 0] - ep0[:, 0], ep1[:, 1] - ep0[:, 1])
    keep_e = e_len_2d > 1e-4
    ep0, ep1, e_t1, e_t2 = ep0[keep_e], ep1[keep_e], e_t1[keep_e], e_t2[keep_e]

    tv0 = verts_proj[tris_all[:, 0]]
    tv1 = verts_proj[tris_all[:, 1]]
    tv2 = verts_proj[tris_all[:, 2]]

    area2 = (tv1[:, 0] - tv0[:, 0]) * (tv2[:, 1] - tv0[:, 1]) - (tv1[:, 1] - tv0[:, 1]) * (tv2[:, 0] - tv0[:, 0])
    # Reject ultra-sliver edge-on triangles to prevent floating-point blow-up in plane depth equation
    front_mask = area2 > 1e-3
    front_global_ids = np.flatnonzero(front_mask).astype(np.int32)

    A, B, C = tv0[front_mask], tv1[front_mask], tv2[front_mask]
    inv_area2 = 1.0 / area2[front_mask]

    pz_u = ((B[:, 1] - C[:, 1]) * A[:, 2] + (C[:, 1] - A[:, 1]) * B[:, 2] + (A[:, 1] - B[:, 1]) * C[:, 2]) * inv_area2
    pz_v = ((C[:, 0] - B[:, 0]) * A[:, 2] + (A[:, 0] - C[:, 0]) * B[:, 2] + (B[:, 0] - A[:, 0]) * C[:, 2]) * inv_area2
    pz_c = A[:, 2] - pz_u * A[:, 0] - pz_v * A[:, 1]

    e0x, e0y = B[:, 0] - A[:, 0], B[:, 1] - A[:, 1]
    e1x, e1y = C[:, 0] - B[:, 0], C[:, 1] - B[:, 1]
    e2x, e2y = A[:, 0] - C[:, 0], A[:, 1] - C[:, 1]

    tri_min_u = np.minimum(np.minimum(A[:, 0], B[:, 0]), C[:, 0])
    tri_max_u = np.maximum(np.maximum(A[:, 0], B[:, 0]), C[:, 0])
    tri_min_v = np.minimum(np.minimum(A[:, 1], B[:, 1]), C[:, 1])
    tri_max_v = np.maximum(np.maximum(A[:, 1], B[:, 1]), C[:, 1])
    tri_max_z = np.maximum(np.maximum(A[:, 2], B[:, 2]), C[:, 2])

    min_u, max_u = float(np.min(verts_proj[:, 0])), float(np.max(verts_proj[:, 0]))
    min_v, max_v = float(np.min(verts_proj[:, 1])), float(np.max(verts_proj[:, 1]))
    span_u = max(1.0, max_u - min_u)
    span_v = max(1.0, max_v - min_v)

    gx0 = np.clip(((tri_min_u - min_u) / span_u * grid_res).astype(np.int32), 0, grid_res - 1)
    gx1 = np.clip(((tri_max_u - min_u) / span_u * grid_res).astype(np.int32), 0, grid_res - 1)
    gy0 = np.clip(((tri_min_v - min_v) / span_v * grid_res).astype(np.int32), 0, grid_res - 1)
    gy1 = np.clip(((tri_max_v - min_v) / span_v * grid_res).astype(np.int32), 0, grid_res - 1)

    grid: list[list[int]] = [[] for _ in range(grid_res * grid_res)]
    for fi in range(len(front_global_ids)):
        for gy in range(int(gy0[fi]), int(gy1[fi]) + 1):
            row = gy * grid_res
            for gx in range(int(gx0[fi]), int(gx1[fi]) + 1):
                grid[row + gx].append(fi)
    grid_arr = [np.asarray(cell, dtype=np.int32) if cell else None for cell in grid]

    ex0 = np.clip(((np.minimum(ep0[:, 0], ep1[:, 0]) - min_u) / span_u * grid_res).astype(np.int32), 0, grid_res - 1)
    ex1 = np.clip(((np.maximum(ep0[:, 0], ep1[:, 0]) - min_u) / span_u * grid_res).astype(np.int32), 0, grid_res - 1)
    ey0 = np.clip(((np.minimum(ep0[:, 1], ep1[:, 1]) - min_v) / span_v * grid_res).astype(np.int32), 0, grid_res - 1)
    ey1 = np.clip(((np.maximum(ep0[:, 1], ep1[:, 1]) - min_v) / span_v * grid_res).astype(np.int32), 0, grid_res - 1)

    vis_segs, hid_segs = [], []
    seen_stamp = np.zeros(len(front_global_ids), dtype=np.int32)

    for ei in range(len(ep0)):
        u0, v0, z0 = float(ep0[ei, 0]), float(ep0[ei, 1]), float(ep0[ei, 2])
        u1, v1, z1 = float(ep1[ei, 0]), float(ep1[ei, 1]), float(ep1[ei, 2])
        du, dv, dz = u1 - u0, v1 - v0, z1 - z0
        emin_u, emax_u = min(u0, u1), max(u0, u1)
        emin_v, emax_v = min(v0, v1), max(v0, v1)
        emin_z = min(z0, z1)

        stamp = ei + 1
        cands = []
        for gy in range(int(ey0[ei]), int(ey1[ei]) + 1):
            row = gy * grid_res
            for gx in range(int(ex0[ei]), int(ex1[ei]) + 1):
                cell = grid_arr[row + gx]
                if cell is None:
                    continue
                fresh = cell[seen_stamp[cell] != stamp]
                if len(fresh) > 0:
                    seen_stamp[fresh] = stamp
                    cands.append(fresh)

        if not cands:
            vis_segs.append([u0, v0, u1, v1])
            continue

        ci = np.concatenate(cands)
        g_ids = front_global_ids[ci]
        mask = (
            (g_ids != e_t1[ei])
            & (g_ids != e_t2[ei])
            & (tri_max_z[ci] > emin_z + depth_eps)
            & (tri_max_u[ci] >= emin_u - 1e-6)
            & (tri_min_u[ci] <= emax_u + 1e-6)
            & (tri_max_v[ci] >= emin_v - 1e-6)
            & (tri_min_v[ci] <= emax_v + 1e-6)
        )
        ci = ci[mask]
        if len(ci) == 0:
            vis_segs.append([u0, v0, u1, v1])
            continue

        t_lo = np.zeros(len(ci), dtype=np.float64)
        t_hi = np.ones(len(ci), dtype=np.float64)
        alive = np.ones(len(ci), dtype=bool)

        for vx, vy, ex_vec, ey_vec in (
            (A[ci, 0], A[ci, 1], e0x[ci], e0y[ci]),
            (B[ci, 0], B[ci, 1], e1x[ci], e1y[ci]),
            (C[ci, 0], C[ci, 1], e2x[ci], e2y[ci]),
        ):
            num = ex_vec * (v0 - vy) - ey_vec * (u0 - vx)
            den = ex_vec * dv - ey_vec * du
            parallel = np.abs(den) <= 1e-12
            alive &= ~(parallel & (num < -1e-9))

            entering = (~parallel) & (den > 0.0)
            leaving = (~parallel) & (den < 0.0)
            if np.any(entering):
                t_lo[entering] = np.maximum(t_lo[entering], -num[entering] / den[entering])
            if np.any(leaving):
                t_hi[leaving] = np.minimum(t_hi[leaving], -num[leaving] / den[leaving])
            alive &= (t_hi > t_lo + 1e-7)
            if not np.any(alive):
                break

        if not np.any(alive):
            vis_segs.append([u0, v0, u1, v1])
            continue

        ci, t_lo, t_hi = ci[alive], t_lo[alive], t_hi[alive]
        u_lo, v_lo = u0 + t_lo * du, v0 + t_lo * dv
        u_hi, v_hi = u0 + t_hi * du, v0 + t_hi * dv

        d_lo = (pz_u[ci] * u_lo + pz_v[ci] * v_lo + pz_c[ci]) - (z0 + t_lo * dz)
        d_hi = (pz_u[ci] * u_hi + pz_v[ci] * v_hi + pz_c[ci]) - (z0 + t_hi * dz)

        occluded_intervals: list[tuple[float, float]] = []
        both_occ = (d_lo > depth_eps) & (d_hi > depth_eps)
        if np.any(both_occ):
            for a_t, b_t in zip(t_lo[both_occ], t_hi[both_occ]):
                occluded_intervals.append((float(a_t), float(b_t)))

        cross_lo = (d_lo > depth_eps) & (d_hi <= depth_eps)
        if np.any(cross_lo):
            denom = d_lo[cross_lo] - d_hi[cross_lo]
            frac = (d_lo[cross_lo] - depth_eps) / np.where(np.abs(denom) > 1e-12, denom, 1.0)
            t_star = t_lo[cross_lo] + np.clip(frac, 0.0, 1.0) * (t_hi[cross_lo] - t_lo[cross_lo])
            for a_t, b_t in zip(t_lo[cross_lo], t_star):
                if b_t > a_t + 1e-6:
                    occluded_intervals.append((float(a_t), float(b_t)))

        cross_hi = (d_lo <= depth_eps) & (d_hi > depth_eps)
        if np.any(cross_hi):
            denom = d_hi[cross_hi] - d_lo[cross_hi]
            frac = (depth_eps - d_lo[cross_hi]) / np.where(np.abs(denom) > 1e-12, denom, 1.0)
            t_star = t_lo[cross_hi] + np.clip(frac, 0.0, 1.0) * (t_hi[cross_hi] - t_lo[cross_hi])
            for a_t, b_t in zip(t_star, t_hi[cross_hi]):
                if b_t > a_t + 1e-6:
                    occluded_intervals.append((float(a_t), float(b_t)))

        if not occluded_intervals:
            vis_segs.append([u0, v0, u1, v1])
            continue

        occ = _merge_intervals(occluded_intervals)
        for a_t, b_t in _complement_intervals(occ):
            vis_segs.append([u0 + a_t * du, v0 + a_t * dv, u0 + b_t * du, v0 + b_t * dv])
        if include_hidden:
            for a_t, b_t in occ:
                hid_segs.append([u0 + a_t * du, v0 + a_t * dv, u0 + b_t * du, v0 + b_t * dv])

    vis_arr = np.asarray(vis_segs, dtype=np.float64) if vis_segs else np.empty((0, 4), dtype=np.float64)
    hid_arr = np.asarray(hid_segs, dtype=np.float64) if hid_segs else np.empty((0, 4), dtype=np.float64)

    vis_welded = _weld_collinear_segments(vis_arr)
    hid_welded = _weld_collinear_segments(hid_arr) if include_hidden else np.empty((0, 4), dtype=np.float64)
    if include_hidden and len(hid_welded) > 0 and len(vis_welded) > 0:
        hid_welded = _subtract_visible_from_hidden(hid_welded, vis_welded)

    vis_arcs: list[Arc2D] = []
    hid_arcs: list[Arc2D] = []
    vis_ells: list[Ellipse2D] = []
    hid_ells: list[Ellipse2D] = []
    if fit_curves:
        vis_welded, vis_arcs, vis_ells = fit_curves_from_segments(vis_welded)
        if include_hidden and len(hid_welded) > 0:
            hid_welded, hid_arcs, hid_ells = fit_curves_from_segments(hid_welded)

    elapsed = time.perf_counter() - t_start
    return HlrViewResult(
        spec=spec,
        visible=vis_welded,
        hidden=hid_welded,
        visible_arcs=vis_arcs,
        hidden_arcs=hid_arcs,
        visible_ellipses=vis_ells,
        hidden_ellipses=hid_ells,
        bounds=(min_u, min_v, max_u, max_v),
        stats={
            "triangles": len(tris_all),
            "front_triangles": len(front_global_ids),
            "candidate_edges": len(ep0),
            "visible_lines": len(vis_welded),
            "visible_arcs": len(vis_arcs),
            "visible_ellipses": len(vis_ells),
            "hidden_lines": len(hid_welded),
            "hidden_arcs": len(hid_arcs),
            "hidden_ellipses": len(hid_ells),
            "include_hidden": bool(include_hidden),
            "elapsed_s": round(elapsed, 4),
        },
    )


# ---------------------------------------------------------------------------
# 4-View Sheet Layout & DXF Export
# ---------------------------------------------------------------------------

def resolve_view_hidden(view_hidden: Mapping[str, bool] | None = None) -> dict[str, bool]:
    """Merge per-view hidden line settings with defaults (front/side/plan=True, iso=False)."""
    cfg = dict(DEFAULT_VIEW_HIDDEN)
    if view_hidden is not None:
        for k, v in view_hidden.items():
            cfg[str(k).strip().lower()] = bool(v)
    return cfg


def compute_four_views(
    model_or_solids,
    crease_angle_deg: float = 38.0,
    view_hidden: Mapping[str, bool] | None = None,
    fit_curves: bool = True,
) -> list[HlrViewResult]:
    """Accept either a `workbench.engine.Model` or a list of `Manifold` solids."""
    if hasattr(model_or_solids, "parts"):
        solids = [p.solid for p in model_or_solids.parts if getattr(p, "solid", None) is not None]
    else:
        solids = list(model_or_solids)

    hidden_cfg = resolve_view_hidden(view_hidden)
    return [
        compute_view_hlr(
            solids,
            spec,
            crease_angle_deg=crease_angle_deg,
            include_hidden=hidden_cfg.get(spec.name, True),
            fit_curves=fit_curves,
        )
        for spec in default_four_views()
    ]


def layout_four_views(views: Sequence[HlrViewResult]) -> dict[str, tuple[float, float]]:
    """Compute aligned (offset_x, offset_y) for Front / Side / Plan / Iso."""
    by_name = {v.spec.name: v for v in views}
    front, side, plan, iso = by_name["front"], by_name["side"], by_name["plan"], by_name["iso"]

    ref_size = max(front.width, front.height, side.width, plan.height, 500.0)
    gap_x = max(300.0, ref_size * 0.22)
    gap_y = max(350.0, ref_size * 0.25)

    front_ox, front_oy = -front.bounds[0], -front.bounds[1]
    side_ox, side_oy = front.width + gap_x - side.bounds[0], front_oy
    plan_ox, plan_oy = front_ox, -gap_y - plan.bounds[3]
    iso_ox = front.width + gap_x + max(0.0, (side.width - iso.width) * 0.5) - iso.bounds[0]
    iso_oy = -gap_y - max(plan.height, iso.height) + max(0.0, (max(plan.height, iso.height) - iso.height) * 0.5) - iso.bounds[1]

    return {
        "front": (front_ox, front_oy),
        "side": (side_ox, side_oy),
        "plan": (plan_ox, plan_oy),
        "iso": (iso_ox, iso_oy),
    }


def export_four_view_dxf(
    model_or_solids,
    output_path: str | Path,
    crease_angle_deg: float = 38.0,
    view_hidden: Mapping[str, bool] | None = None,
    fit_curves: bool = True,
    title: str | None = None,
) -> list[HlrViewResult]:
    """Generate a clean 4-view HLR AutoCAD R2018 DXF with native LINE / ARC / CIRCLE / ELLIPSE."""
    if ezdxf is None:
        raise RuntimeError("导出 DXF 需要安装 ezdxf：pip install ezdxf")

    views = compute_four_views(
        model_or_solids,
        crease_angle_deg=crease_angle_deg,
        view_hidden=view_hidden,
        fit_curves=fit_curves,
    )
    offsets = layout_four_views(views)

    doc = ezdxf.new("R2018", setup=True)
    doc.header["$INSUNITS"] = 4  # millimeters
    doc.header["$MEASUREMENT"] = 1

    if "DASHED" not in doc.linetypes:
        doc.linetypes.add("DASHED", pattern=[0.6, 0.4, -0.2], description="Dashed __ __ __")

    doc.layers.add("SS_HLR_VISIBLE", color=7, linetype="CONTINUOUS", lineweight=35)
    doc.layers.add("SS_HLR_HIDDEN",  color=8, linetype="DASHED",     lineweight=18)
    doc.layers.add("SS_HLR_FRAME",   color=4, linetype="CONTINUOUS", lineweight=25)
    doc.layers.add("SS_HLR_TEXT",    color=7, linetype="CONTINUOUS", lineweight=18)

    # Register TrueType SimSun Chinese text style so AutoCAD / ZWCAD never show "????"
    text_style = "SS_SIMSUN"
    if text_style not in doc.styles:
        st = doc.styles.add(text_style, font="simsun.ttc")
        st.set_extended_font_data(family="SimSun", italic=False, bold=False)

    msp = doc.modelspace()

    all_x, all_y = [], []
    for v in views:
        ox, oy = offsets[v.spec.name]
        all_x.extend([v.bounds[0] + ox, v.bounds[2] + ox])
        all_y.extend([v.bounds[1] + oy, v.bounds[3] + oy])
    sheet_span = max(100.0, max(all_x) - min(all_x), max(all_y) - min(all_y))
    text_h = max(35.0, sheet_span * 0.018)
    hidden_ltscale = max(15.0, sheet_span * 0.012)

    def _emit_arc(arc: Arc2D, ox: float, oy: float, layer: str, ltscale: float | None = None):
        attrs = {"layer": layer}
        if ltscale is not None:
            attrs["ltscale"] = ltscale
        center = (float(arc.cx + ox), float(arc.cy + oy))
        if arc.is_full_circle:
            msp.add_circle(center, float(arc.radius), dxfattribs=attrs)
        else:
            msp.add_arc(center, float(arc.radius), float(arc.start_deg), float(arc.end_deg), dxfattribs=attrs)

    def _emit_ellipse(ell: Ellipse2D, ox: float, oy: float, layer: str, ltscale: float | None = None):
        attrs = {"layer": layer}
        if ltscale is not None:
            attrs["ltscale"] = ltscale
        center = (float(ell.cx + ox), float(ell.cy + oy), 0.0)
        major = (float(ell.major_dx), float(ell.major_dy), 0.0)
        msp.add_ellipse(
            center=center,
            major_axis=major,
            ratio=float(min(1.0, max(1e-4, ell.ratio))),
            start_param=0.0 if ell.is_full else float(ell.start_param),
            end_param=2.0 * math.pi if ell.is_full else float(ell.end_param),
            dxfattribs=attrs,
        )

    for v in views:
        ox, oy = offsets[v.spec.name]
        for x0, y0, x1, y1 in v.visible:
            msp.add_line((float(x0 + ox), float(y0 + oy)), (float(x1 + ox), float(y1 + oy)), dxfattribs={"layer": "SS_HLR_VISIBLE"})
        for arc in v.visible_arcs:
            _emit_arc(arc, ox, oy, "SS_HLR_VISIBLE")
        for ell in v.visible_ellipses:
            _emit_ellipse(ell, ox, oy, "SS_HLR_VISIBLE")

        for x0, y0, x1, y1 in v.hidden:
            msp.add_line((float(x0 + ox), float(y0 + oy)), (float(x1 + ox), float(y1 + oy)), dxfattribs={"layer": "SS_HLR_HIDDEN", "ltscale": hidden_ltscale})
        for arc in v.hidden_arcs:
            _emit_arc(arc, ox, oy, "SS_HLR_HIDDEN", hidden_ltscale)
        for ell in v.hidden_ellipses:
            _emit_ellipse(ell, ox, oy, "SS_HLR_HIDDEN", hidden_ltscale)

        cx = (v.bounds[0] + v.bounds[2]) * 0.5 + ox
        ty = v.bounds[1] + oy - text_h * 2.2
        msp.add_text(
            v.spec.title,
            dxfattribs={
                "layer": "SS_HLR_TEXT",
                "style": text_style,
                "height": text_h,
                "insert": (cx, ty),
                "align_point": (cx, ty),
                "halign": 1,
            },
        )

    pad = max(250.0, sheet_span * 0.06)
    bx0, by0 = min(all_x) - pad, min(all_y) - pad - text_h * 3.0
    bx1, by1 = max(all_x) + pad, max(all_y) + pad
    msp.add_lwpolyline([(bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1)], close=True, dxfattribs={"layer": "SS_HLR_FRAME"})
    if title:
        msp.add_text(
            title,
            dxfattribs={"layer": "SS_HLR_TEXT", "style": text_style, "height": text_h * 1.25, "insert": (bx0 + pad * 0.4, by1 - text_h * 1.8)},
        )

    output_path = Path(output_path)
    output_path.parent.mkdir(parents=True, exist_ok=True)
    doc.saveas(str(output_path))
    return views