#!/usr/bin/env python3
"""SteelStructureSuite DSL 真实表面连通性批量扫描。

不依赖 AABB 判定接触：AABB 仅作 broad-phase 剪枝，候选对一律调用
Manifold3D 的 solid.min_gap 计算真实表面最短距离。
输出：连通分量、孤立构件、分量间最近真实缝隙、同轴分段缝隙。
"""
from __future__ import annotations

import argparse
import json
import math
import os
import re
import sys
import time
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WB = ROOT / "workbench"
if str(WB) not in sys.path:
    sys.path.insert(0, str(WB))


def bbox_gap(box_a, box_b):
    return max(0.0, max(max(box_a[k], box_b[k]) - min(box_a[k + 3], box_b[k + 3]) for k in range(3)))


def segment_info(node):
    """提取可比较的直线杆件轴线 (p0, p1)；仅用于同轴分段检查。"""
    st = node.get("structureType")
    pl = node.get("placement") or {}
    origin = pl.get("origin")
    if not isinstance(origin, list) or len(origin) != 3:
        return None
    if st in ("LinearSteelMember", "SteelColumn"):
        span = (node.get("geometry") or {}).get("span")
        if not isinstance(span, (int, float)) or isinstance(span, bool) or span <= 0:
            return None
        rot = math.radians(float(pl.get("rotationDeg") or 0.0))
        d = [math.cos(rot), math.sin(rot), 0.0]
        length = float(span)
    elif st == "CircularTubePath":
        ctp = node.get("circularTubePath") or {}
        pts = ctp.get("points")
        if not isinstance(pts, list) or len(pts) != 2:
            return None
        ax = ctp.get("axisX") or []
        ay = ctp.get("axisY") or []
        if len(ax) != 3 or len(ay) != 3:
            return None
        u = [pts[1][0] - pts[0][0], pts[1][1] - pts[0][1]]
        d = [u[0] * ax[i] + u[1] * ay[i] for i in range(3)]
        length = math.sqrt(sum(x * x for x in d))
        if length <= 1e-9:
            return None
        d = [x / length for x in d]
        start = [origin[i] + pts[0][0] * ax[i] + pts[0][1] * ay[i] for i in range(3)]
        end = [start[i] + d[i] * length for i in range(3)]
        return start, end, d, length
    else:
        return None
    start = [float(origin[i]) for i in range(3)]
    end = [start[i] + d[i] * length for i in range(3)]
    return start, end, d, length


def collinear_segments(nodes):
    """返回同轴相邻分段且沿轴向存在 0.01mm 以上空气缝的配对。"""
    import re as _re
    skip_id = _re.compile(r"(?i)(^HR_|rail|joint|handrail|栏杆|扶手|导轨|接头)")
    segs = []
    for node in nodes:
        if skip_id.search(str(node.get("id") or "")) or skip_id.search(str(node.get("tag") or "")):
            continue
        info = segment_info(node)
        if info is None:
            continue
        start, end, d, length = info
        # 规范化方向符号，便于分组
        sign = 1.0
        for x in d:
            if abs(x) > 1e-9:
                sign = 1.0 if x > 0 else -1.0
                break
        dn = [x * sign for x in d]
        start, end = (start, end) if sign > 0 else (end, start)
        # 与轴线垂直的参考点
        ref = [0.0, 0.0, 0.0]
        k = max(range(3), key=lambda i: abs(dn[i]))
        ref[k] = start[k]
        segs.append({"id": node.get("id"), "start": start, "end": end, "dir": dn,
                     "length": length, "ref": ref, "type": node.get("structureType")})
    groups = defaultdict(list)
    for s in segs:
        d = s["dir"]
        # 同轴判定：方向平行且轴线偏移 < 1.5mm
        key = None
        for gi, (gd, gref, items) in enumerate(groups.get("_list", [])):
            if abs(abs(sum(d[i] * gd[i] for i in range(3))) - 1.0) < 1e-6:
                # 点到线距离
                v = [s["start"][i] - gref[i] for i in range(3)]
                proj = sum(v[i] * gd[i] for i in range(3))
                off = math.sqrt(max(0.0, sum(v[i] * v[i] for i in range(3)) - proj * proj))
                if off < 1.5:
                    key = gi
                    break
        if key is None:
            groups["_list"].append((d, s["start"], [s]))
        else:
            groups["_list"][key][2].append(s)
    issues = []
    for gd, gref, items in groups.get("_list", []):
        if len(items) < 2:
            continue
        for s in items:
            s["t0"] = sum((s["start"][i] - gref[i]) * gd[i] for i in range(3))
            s["t1"] = sum((s["end"][i] - gref[i]) * gd[i] for i in range(3))
            if s["t1"] < s["t0"]:
                s["t0"], s["t1"] = s["t1"], s["t0"]
        items.sort(key=lambda s: (s["t0"], s["t1"]))
        for a, b in zip(items, items[1:]):
            gap = b["t0"] - a["t1"]
            if gap > 0.01:
                issues.append({"a": a["id"], "b": b["id"], "gap_mm": round(gap, 4),
                               "types": [a["type"], b["type"]]})
    return issues


def scan_file(path: Path, gap_threshold: float, max_report_pairs: int):
    t0 = time.time()
    from workbench import dsl
    from workbench.engine import inspect_model

    path = Path(path).resolve()
    rel = path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else str(path)
    rec = {"file": rel, "ok": False}
    tmp_path = None
    try:
        model = dsl.build_file(str(path))
    except NotImplementedError as exc:
        rec.update({"status": "unsupported", "error": str(exc)[:300]})
        return rec
    except Exception as exc:
        original_error = f"{type(exc).__name__}: {exc}"[:500]
        # 参数化侧车整体审核失败时，尽量把几何单独重建出来继续扫连通性
        sidecar = path.with_name(path.name[:-len(".dsl.json")] + ".parameters.json")
        doc = None
        if sidecar.is_file():
            try:
                from workbench import assembly_parameters as ap
                doc = ap.materialize(str(path), None)
            except Exception:
                doc = None
        try:
            if doc is not None:
                tmp_path = Path(os.environ.get("TEMP", "/tmp")) / f"_dsl_scan_{path.stem}_{os.getpid()}.dsl.json"
                tmp_path.write_text(json.dumps(doc, ensure_ascii=False), encoding="utf-8")
                model = dsl.build_file(str(tmp_path))
            else:
                tmp_path = Path(os.environ.get("TEMP", "/tmp")) / f"_dsl_scan_raw_{path.stem}_{os.getpid()}.dsl.json"
                tmp_path.write_bytes(path.read_bytes())
                model = dsl.build_file(str(tmp_path))
        except Exception as exc2:
            rec.update({"status": "build_error", "error": original_error, "retry_error": f"{type(exc2).__name__}: {exc2}"[:300]})
            return rec
        finally:
            if tmp_path is not None:
                try:
                    tmp_path.unlink()
                except OSError:
                    pass
        rec["build_warning"] = original_error

    parts = model.parts
    n = len(parts)
    boxes = [p.solid.bounding_box() for p in parts]
    parent = list(range(n))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb

    search = gap_threshold + 0.001
    contact_pairs = 0
    edges = []
    for i in range(n):
        bi = boxes[i]
        for j in range(i + 1, n):
            bj = boxes[j]
            # AABB 仅作 broad-phase 剪枝：包围盒缝 > 阈值时真实表面距离必 > 阈值
            if bbox_gap(bi, bj) > gap_threshold:
                continue
            g = parts[i].solid.min_gap(parts[j].solid, search)
            if g <= gap_threshold:
                union(i, j)
                contact_pairs += 1
                edges.append((i, j, g))
    comps_idx = defaultdict(list)
    for i in range(n):
        comps_idx[find(i)].append(i)
    comps = sorted(comps_idx.values(), key=len, reverse=True)

    # 每个非主连通分量找与主分量的最近真实缝隙
    comp_issues = []
    main = set(comps[0]) if comps else set()
    for comp in comps[1:]:
        best = None
        for i in comp:
            for j in main:
                if bbox_gap(boxes[i], boxes[j]) > 500.0:
                    continue
                g = parts[i].solid.min_gap(parts[j].solid, 500.0)
                if best is None or g < best[0]:
                    best = (g, i, j)
        comp_issues.append({
            "parts": [parts[i].id.split("/")[0] for i in comp][:max_report_pairs],
            "part_count": len(comp),
            "nearest_gap_mm": None if best is None else round(best[0], 4),
            "nearest_pair": None if best is None else [parts[best[1]].id.split("/")[0], parts[best[2]].id.split("/")[0]],
        })

    isolated = [parts[i].id.split("/")[0] for i in range(n) if len(comps_idx[find(i)]) == 1]

    try:
        inspect = inspect_model(model, overlap_tol=0.001)
        interference = inspect["interference_count"]
        unverified = inspect["unverified_pairs"]
    except Exception as exc:
        interference = None
        unverified = None

    collinear = collinear_segments(model_source_nodes(path))
    rec.update({
        "ok": True,
        "parts": n,
        "contacts_within_threshold": contact_pairs,
        "components": len(comps),
        "isolated_count": len(isolated),
        "isolated_parts": isolated[:max_report_pairs],
        "component_gaps": comp_issues[:max_report_pairs],
        "interference": interference,
        "unverified_pairs": unverified,
        "collinear_gaps": collinear[:max_report_pairs],
        "collinear_gap_count": len(collinear),
        "seconds": round(time.time() - t0, 1),
    })
    # 主门禁：真实表面连通（分量=1、无孤立件）+ 无干涉；同轴缝作为独立告警列出
    rec["pass"] = bool(n <= 1 or (len(comps) == 1 and not isolated and interference == 0))
    return rec


def model_source_nodes(path: Path):
    try:
        doc = json.loads(path.read_text(encoding="utf-8-sig"))
        return doc.get("structures") or []
    except Exception:
        return []


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(ROOT / "dsl"))
    ap.add_argument("--threshold", type=float, default=1.0, help="真实表面接触判定阈值 mm")
    ap.add_argument("--json", default="")
    ap.add_argument("--md", default="")
    ap.add_argument("--max-pairs", type=int, default=20)
    ap.add_argument("--files", nargs="*", default=[])
    args = ap.parse_args(argv)
    root = Path(args.root)
    files = [Path(f.strip()) for f in args.files] if args.files else sorted(root.rglob("*.dsl.json"))
    records = []
    for idx, f in enumerate(files, 1):
        rec = scan_file(f, args.threshold, args.max_pairs)
        records.append(rec)
        flag = "PASS" if rec.get("pass") else ("SKIP" if rec.get("status") else "FAIL")
        if flag != "PASS":
            print(f"[{idx}/{len(files)}] {flag} {rec['file']} comps={rec.get('components')} iso={rec.get('isolated_count')} "
                  f"gap={rec.get('component_gaps', [{}])[0].get('nearest_gap_mm') if rec.get('component_gaps') else ''}", flush=True)
    summary = {
        "total": len(records),
        "passed": sum(1 for r in records if r.get("pass")),
        "failed": sum(1 for r in records if r.get("ok") and not r.get("pass")),
        "unsupported": sum(1 for r in records if r.get("status") == "unsupported"),
        "build_error": sum(1 for r in records if r.get("status") == "build_error"),
        "threshold_mm": args.threshold,
        "records": records,
    }
    if args.json:
        Path(args.json).write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    lines = [f"# DSL 真实表面连通性扫描", "",
             f"- 总数：{summary['total']}，通过：{summary['passed']}，失败：{summary['failed']}，"
             f"不支持：{summary['unsupported']}，构建错误：{summary['build_error']}",
             f"- 真实表面接触阈值：{args.threshold} mm", ""]
    for r in records:
        if r.get("ok") and not r.get("pass"):
            lines.append(f"## {r['file']}")
            lines.append(f"- parts={r['parts']} components={r['components']} isolated={r['isolated_count']} "
                         f"interference={r.get('interference')}")
            for cg in r.get("component_gaps", [])[:10]:
                lines.append(f"  - 分量 {cg['part_count']} 件 {cg['parts'][:5]} 最近缝隙 {cg['nearest_gap_mm']} mm 对 {cg['nearest_pair']}")
            for cg in r.get("collinear_gaps", [])[:10]:
                lines.append(f"  - 同轴分段缝 {cg['a']} ↔ {cg['b']} = {cg['gap_mm']} mm")
            lines.append("")
    if args.md:
        Path(args.md).write_text("\n".join(lines), encoding="utf-8")
    print(json.dumps({k: summary[k] for k in ("total", "passed", "failed", "unsupported", "build_error")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
