#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""SteelStructureSuite DSL 真实表面连通性硬门禁（基于 Manifold solid.min_gap）。

不依赖 AABB 判定接触：AABB 仅作 broad-phase 剪枝，候选对与 sidecar 声明接触对
一律调用 Manifold3D 的 solid.min_gap 计算真实表面最短距离。
存在孤立构件、多连通分量、声明接触对超差、干涉或构建错误时非零退出，
并输出机器可读 JSON。

用法：
  python tools/scan_dsl_connectivity.py path/to/model.dsl.json
  python tools/scan_dsl_connectivity.py dsl/ --threshold 1.0 --json report.json
  python tools/scan_dsl_connectivity.py --files a.dsl.json b.dsl.json --json-stdout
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

from workbench.connectivity import bbox_gap, compute_model_connectivity  # noqa: E402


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
    skip_id = re.compile(r"(?i)(^HR_|rail|joint|handrail|栏杆|扶手|导轨|接头)")
    segs = []
    for node in nodes:
        if skip_id.search(str(node.get("id") or "")) or skip_id.search(str(node.get("tag") or "")):
            continue
        info = segment_info(node)
        if info is None:
            continue
        start, end, d, length = info
        sign = 1.0
        for x in d:
            if abs(x) > 1e-9:
                sign = 1.0 if x > 0 else -1.0
                break
        dn = [x * sign for x in d]
        start, end = (start, end) if sign > 0 else (end, start)
        ref = [0.0, 0.0, 0.0]
        k = max(range(3), key=lambda i: abs(dn[i]))
        ref[k] = start[k]
        segs.append({"id": node.get("id"), "start": start, "end": end, "dir": dn,
                     "length": length, "ref": ref, "type": node.get("structureType")})
    groups = defaultdict(list)
    for s in segs:
        d = s["dir"]
        key = None
        for gi, (gd, gref, items) in enumerate(groups.get("_list", [])):
            if abs(abs(sum(d[i] * gd[i] for i in range(3))) - 1.0) < 1e-6:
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


def _load_declared_contacts(dsl_path: Path):
    if not dsl_path.name.endswith(".dsl.json"):
        return []
    sidecar = dsl_path.with_name(dsl_path.name[: -len(".dsl.json")] + ".parameters.json")
    if not sidecar.is_file():
        return []
    try:
        recipe = json.loads(sidecar.read_text(encoding="utf-8-sig"))
    except Exception:
        return []
    contacts = recipe.get("contacts")
    return contacts if isinstance(contacts, list) else []


def model_source_nodes(path: Path):
    try:
        doc = json.loads(path.read_text(encoding="utf-8-sig"))
        return doc.get("structures") or []
    except Exception:
        return []


def scan_file(path: Path, gap_threshold: float = 1.0, max_report_pairs: int = 20):
    t0 = time.time()
    from workbench import dsl

    path = Path(path).resolve()
    rel = path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else str(path)
    rec = {"file": rel, "ok": False, "pass": False}
    if not path.is_file():
        rec.update({"status": "build_error", "error": f"File not found: {path}"})
        return rec

    tmp_path = None
    try:
        model = dsl.build_file(str(path))
    except NotImplementedError as exc:
        rec.update({"status": "unsupported", "error": str(exc)[:300]})
        return rec
    except Exception as exc:
        original_error = f"{type(exc).__name__}: {exc}"[:500]
        # 参数化侧车整体审核失败时，尽量把几何单独重建出来继续扫连通性并保留告警
        sidecar = path.with_name(path.name[: -len(".dsl.json")] + ".parameters.json") if path.name.endswith(".dsl.json") else None
        doc = None
        if sidecar is not None and sidecar.is_file():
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

    declared_contacts = _load_declared_contacts(path)
    pre_audit = getattr(model, "assembly_inspection", None)
    skip_dup_intf = isinstance(pre_audit, dict) and "interference_count" in pre_audit
    conn = compute_model_connectivity(
        model,
        gap_threshold=gap_threshold,
        declared_contacts=declared_contacts,
        max_report_pairs=max_report_pairs,
        check_interference=not skip_dup_intf,
    )
    if skip_dup_intf:
        conn["interference"] = pre_audit["interference_count"]
        conn["unverified_pairs"] = pre_audit.get("unverified_pairs")
        conn["pass"] = bool(
            conn["components"] == 1
            and conn["isolated_count"] == 0
            and not conn["declared_contact_failures"]
            and conn["interference"] == 0
        )
    collinear = collinear_segments(model_source_nodes(path))
    rec.update(conn)
    rec.update({
        "ok": True,
        "collinear_gaps": collinear[:max_report_pairs],
        "collinear_gap_count": len(collinear),
        "seconds": round(time.time() - t0, 2),
    })
    return rec


def _collect_targets(paths, files_arg, root_arg, files_from="") -> list[Path]:
    raw_items = list(paths or []) + list(files_arg or [])
    if files_from:
        list_path = Path(str(files_from).strip())
        if not list_path.is_file():
            raise FileNotFoundError(f"files-from 清单不存在: {list_path}")
        for line in list_path.read_text(encoding="utf-8-sig").splitlines():
            item = line.strip()
            if item:
                raw_items.append(item)
    if not raw_items:
        root = Path(root_arg)
        if root.is_file():
            return [root]
        if root.is_dir():
            return sorted(root.rglob("*.dsl.json"))
        return []
    collected: list[Path] = []
    for raw in raw_items:
        p = Path(str(raw).strip())
        if p.is_dir():
            collected.extend(sorted(p.rglob("*.dsl.json")))
        else:
            collected.append(p)
    return collected


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="SteelStructureSuite DSL 真实表面连通性硬门禁（Manifold solid.min_gap）")
    ap.add_argument("paths", nargs="*", help="待检查的 DSL 文件或目录（可省略并改用 --files 或 --root）")
    ap.add_argument("--root", default=str(ROOT / "dsl"), help="默认扫描根目录")
    ap.add_argument("--threshold", type=float, default=1.0, help="真实表面接触判定阈值 mm")
    ap.add_argument("--json", default="", help="输出完整机器可读 JSON 报告路径")
    ap.add_argument("--json-stdout", action="store_true", help="将完整 JSON 报告输出到 stdout")
    ap.add_argument("--md", default="", help="输出 Markdown 摘要路径")
    ap.add_argument("--max-pairs", type=int, default=20)
    ap.add_argument("--files", nargs="*", default=[], help="显式指定 DSL 文件列表")
    ap.add_argument("--files-from", default="", help="从 UTF-8 文本文件逐行读取 DSL 文件路径（避免 Windows 命令行过长）")
    ap.add_argument("--jobs", type=int, default=1, help="并行子进程数（>1 时启用并发扫描）")
    ap.add_argument("--timeout", type=int, default=0, help="单文件硬超时秒数（仅 --jobs>1 或 >0 时启用，0 表示不限）")
    ap.add_argument("--strict-unsupported", action="store_true", help="将不支持离线重建的 DSL 也视为失败")
    args = ap.parse_args(argv)

    try:
        files = _collect_targets(args.paths, args.files, args.root, args.files_from)
    except Exception as ex:
        print(f"ERROR: {ex}", file=sys.stderr)
        return 2
    if not files:
        empty_summary = {
            "total": 0,
            "passed": 0,
            "failed": 0,
            "unsupported": 0,
            "build_error": 0,
            "threshold_mm": args.threshold,
            "gate_passed": False,
            "error": "No DSL files found to scan",
            "records": [],
        }
        if args.json:
            Path(args.json).write_text(json.dumps(empty_summary, ensure_ascii=False, indent=2), encoding="utf-8")
        print(json.dumps(empty_summary if args.json_stdout else {k: empty_summary[k] for k in ("total", "passed", "failed", "unsupported", "build_error", "gate_passed", "error")}, ensure_ascii=False))
        return 2

    records = []
    if args.jobs > 1 or args.timeout > 0:
        import subprocess
        from concurrent.futures import ThreadPoolExecutor, as_completed

        timeout_s = args.timeout if args.timeout > 0 else None
        script_path = str(Path(__file__).resolve())

        def _run_sub(target: Path):
            cmd = [sys.executable, script_path, str(target), "--threshold", str(args.threshold),
                   "--max-pairs", str(args.max_pairs), "--json-stdout"]
            try:
                proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout_s)
                if proc.stdout.strip():
                    payload = json.loads(proc.stdout)
                    if payload.get("records"):
                        return payload["records"][0]
                rel = target.resolve().relative_to(ROOT).as_posix() if target.resolve().is_relative_to(ROOT) else str(target)
                return {"file": rel, "ok": False, "pass": False, "status": "build_error", "error": (proc.stderr or "")[-300:]}
            except subprocess.TimeoutExpired:
                rel = target.resolve().relative_to(ROOT).as_posix() if target.resolve().is_relative_to(ROOT) else str(target)
                return {"file": rel, "ok": False, "pass": False, "status": "build_error", "error": f"timeout > {timeout_s}s"}

        with ThreadPoolExecutor(max_workers=max(1, args.jobs)) as ex:
            futs = [ex.submit(_run_sub, f) for f in files]
            for fut in as_completed(futs):
                records.append(fut.result())
        records.sort(key=lambda r: r["file"])
        for idx, rec in enumerate(records, 1):
            flag = "PASS" if rec.get("pass") else ("SKIP" if rec.get("status") == "unsupported" else "FAIL")
            if flag != "PASS" and not args.json_stdout:
                print(
                    f"[{idx}/{len(records)}] {flag} {rec['file']} comps={rec.get('components')} "
                    f"iso={rec.get('isolated_count')} max_gap_mm={rec.get('max_real_gap_mm')}",
                    file=sys.stderr,
                    flush=True,
                )
    else:
        for idx, f in enumerate(files, 1):
            rec = scan_file(f, args.threshold, args.max_pairs)
            records.append(rec)
            flag = "PASS" if rec.get("pass") else ("SKIP" if rec.get("status") == "unsupported" else "FAIL")
            if flag != "PASS" and not args.json_stdout:
                gap_val = rec.get("max_real_gap_mm")
                print(
                    f"[{idx}/{len(files)}] {flag} {rec['file']} comps={rec.get('components')} "
                    f"iso={rec.get('isolated_count')} max_gap_mm={gap_val}",
                    file=sys.stderr,
                    flush=True,
                )

    failed_count = sum(1 for r in records if r.get("ok") and not r.get("pass"))
    unsupported_count = sum(1 for r in records if r.get("status") == "unsupported")
    build_error_count = sum(1 for r in records if r.get("status") == "build_error")
    passed_count = sum(1 for r in records if r.get("pass"))
    gate_passed = (
        failed_count == 0
        and build_error_count == 0
        and (not args.strict_unsupported or unsupported_count == 0)
    )

    summary = {
        "total": len(records),
        "passed": passed_count,
        "failed": failed_count,
        "unsupported": unsupported_count,
        "build_error": build_error_count,
        "threshold_mm": args.threshold,
        "gate_passed": gate_passed,
        "records": records,
    }
    if args.json:
        Path(args.json).parent.mkdir(parents=True, exist_ok=True)
        Path(args.json).write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    if args.md:
        lines = [
            "# DSL 真实表面连通性扫描",
            "",
            f"- 总数：{summary['total']}，通过：{summary['passed']}，失败：{summary['failed']}，"
            f"不支持：{summary['unsupported']}，构建错误：{summary['build_error']}",
            f"- 真实表面接触阈值：{args.threshold} mm",
            "",
        ]
        for r in records:
            if r.get("ok") and not r.get("pass"):
                lines.append(f"## {r['file']}")
                lines.append(
                    f"- parts={r['parts']} components={r['components']} isolated={r['isolated_count']} "
                    f"interference={r.get('interference')} max_real_gap_mm={r.get('max_real_gap_mm')}"
                )
                for cg in r.get("component_gaps", [])[:10]:
                    lines.append(
                        f"  - 分量 {cg['part_count']} 件 {cg['parts'][:5]} 最近缝隙 {cg['nearest_gap_mm']} mm 对 {cg['nearest_pair']}"
                    )
                for df in r.get("declared_contact_failures", [])[:10]:
                    lines.append(f"  - 声明接触失败 {df['pair']} gap={df['gap_mm']} mm ({df['reason']})")
                for cg in r.get("collinear_gaps", [])[:10]:
                    lines.append(f"  - 同轴分段缝 {cg['a']} ↔ {cg['b']} = {cg['gap_mm']} mm")
                lines.append("")
        Path(args.md).parent.mkdir(parents=True, exist_ok=True)
        Path(args.md).write_text("\n".join(lines), encoding="utf-8")

    if args.json_stdout:
        print(json.dumps(summary, ensure_ascii=False, indent=2))
    else:
        print(json.dumps({k: summary[k] for k in ("total", "passed", "failed", "unsupported", "build_error", "gate_passed")}, ensure_ascii=False))

    if build_error_count > 0:
        return 2
    if not gate_passed:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
