# SPDX-License-Identifier: GPL-3.0-only
"""Automatic node end-cut (coping) utility for steel members and diagonal braces.

Resolves minor overlaps at truss/pipe-rack/platform joints by trimming the
secondary member solid against primary host solids with a configurable weld
clearance while preserving Manifold watertightness and reporting cut volumes.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Iterable, List, Sequence, Tuple
import math
from manifold3d import Manifold
from .geometry import Part, checked


@dataclass(frozen=True)
class EndCutResult:
    member_id: str
    cut_against: Tuple[str, ...]
    removed_volume_mm3: float
    remaining_volume_mm3: float
    part: Part


def _aabb_overlaps(b1, b2, tol: float = 0.0) -> bool:
    return (
        b1[0] <= b2[3] + tol and b1[3] >= b2[0] - tol
        and b1[1] <= b2[4] + tol and b1[4] >= b2[1] - tol
        and b1[2] <= b2[5] + tol and b1[5] >= b2[2] - tol
    )


def _expand_envelope(solid: Manifold, gap_mm: float) -> Manifold:
    """Inflate host slightly via 6 axis-aligned shifted unions (fast & watertight)."""
    if gap_mm <= 0.0:
        return solid
    g = float(gap_mm)
    return Manifold.batch_boolean(
        [
            solid,
            solid.translate([g, 0.0, 0.0]),
            solid.translate([-g, 0.0, 0.0]),
            solid.translate([0.0, g, 0.0]),
            solid.translate([0.0, -g, 0.0]),
            solid.translate([0.0, 0.0, g]),
            solid.translate([0.0, 0.0, -g]),
        ],
        op=0,  # OpType.Add
    )


def cut_member_against_hosts(
    member: Part,
    hosts: Sequence[Part],
    *,
    gap_mm: float = 0.05,
    max_cut_fraction: float = 0.45,
) -> EndCutResult:
    """Trim `member.solid` against intersecting `hosts` with `gap_mm` weld clearance.

    Raises ValueError if the cut removes more than `max_cut_fraction` of the
    member's volume (guards against mis-configured host selection).
    """
    if not math.isfinite(gap_mm) or not (0.0 <= gap_mm <= 5.0):
        raise ValueError("gap_mm must be finite and within [0, 5] mm")
    if not (0.0 < max_cut_fraction <= 0.95):
        raise ValueError("max_cut_fraction must be within (0, 0.95]")

    orig_vol = float(member.solid.volume())
    if orig_vol <= 0.0:
        raise ValueError(f"member {member.id} has non-positive volume")

    m_box = member.solid.bounding_box()
    active_hosts = [
        h for h in hosts
        if h.id != member.id and _aabb_overlaps(m_box, h.solid.bounding_box(), tol=gap_mm)
    ]
    if not active_hosts:
        return EndCutResult(member.id, (), 0.0, orig_vol, member)

    current = member.solid
    cut_ids: List[str] = []
    for h in active_hosts:
        ov = float((current ^ h.solid).volume())
        if ov <= 1e-4:
            continue
        cutter = _expand_envelope(h.solid, gap_mm) if gap_mm > 0.0 else h.solid
        candidate = checked(current - cutter, f"end_cut({member.id},{h.id})")
        new_vol = float(candidate.volume())
        if new_vol <= 0.0:
            raise ValueError(f"end cut completely removed member {member.id}")
        current = candidate
        cut_ids.append(h.id)

    rem_vol = float(current.volume())
    removed = max(0.0, orig_vol - rem_vol)
    if removed > orig_vol * max_cut_fraction:
        raise ValueError(
            f"end cut removed {removed / orig_vol:.1%} of {member.id} (> {max_cut_fraction:.0%} limit)"
        )

    new_part = Part(
        member.id, member.role, member.section, current,
        member.color, member.start, member.end, member.kind,
    )
    return EndCutResult(member.id, tuple(cut_ids), removed, rem_vol, new_part)


def auto_cope_assembly_contacts(
    parts: Sequence[Part],
    *,
    priority_roles: Iterable[str] = ("column", "beam", "shell", "plate", "chord"),
    gap_mm: float = 0.05,
    max_cut_fraction: float = 0.45,
) -> Tuple[List[Part], List[EndCutResult]]:
    """Automatically cope lower-priority members (braces/rails/brackets) against hosts.

    Members whose role matches `priority_roles` act as uncut host solids.
    Remaining intersecting members are trimmed sequentially so the resulting
    assembly has zero nominal Boolean overlap at truss/frame/platform nodes.
    """
    prio = {r.lower() for r in priority_roles}
    hosts = [p for p in parts if (p.role or "").lower() in prio]
    out_parts: List[Part] = []
    results: List[EndCutResult] = []
    for p in parts:
        if (p.role or "").lower() in prio:
            out_parts.append(p)
            continue
        res = cut_member_against_hosts(p, hosts, gap_mm=gap_mm, max_cut_fraction=max_cut_fraction)
        out_parts.append(res.part)
        results.append(res)
    return out_parts, results
