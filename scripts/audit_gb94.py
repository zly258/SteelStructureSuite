#!/usr/bin/env python3
"""True baseline/post-fix audit for all 94 GB Standard Atlas (国标图集) DSL files."""
from __future__ import annotations

import concurrent.futures
import json
import os
import subprocess
import sys
import time
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GB_DIR = ROOT / "dsl" / "国标图集"

WORKER = r"""
import json, sys, time
from pathlib import Path

root = Path(sys.argv[1])
target = Path(sys.argv[2])
rel = sys.argv[3]
sys.path.insert(0, str(root / "workbench"))
sys.path.insert(0, str(root / "skills/steelstructure-dsl/tools"))

t0 = time.perf_counter()
out = {
    "path": rel,
    "status": "unknown",
    "validate_issues": 0,
    "parts": 0,
    "components": 0,
    "isolated_count": 0,
    "interference": 0,
    "unverified_pairs": 0,
    "declared_contacts_checked": 0,
    "declared_contact_failures": 0,
    "max_real_gap_mm": 0.0,
    "pass": False,
    "elapsed_s": 0.0,
    "error": "",
}
try:
    from dsl_validate import validate_dsl_file
    rep = validate_dsl_file(str(target))
    out["validate_issues"] = len(getattr(rep, "issues", []) or [])
except Exception as exc:
    out["validate_issues"] = -1

try:
    from workbench.dsl import build_file
    from workbench.connectivity import compute_model_connectivity
    model = build_file(str(target))
    conn = compute_model_connectivity(model)
    out["parts"] = conn.get("parts", len(model.parts))
    out["components"] = conn.get("components", 0)
    out["isolated_count"] = conn.get("isolated_count", 0)
    out["interference"] = conn.get("interference", 0)
    out["unverified_pairs"] = conn.get("unverified_pairs", 0)
    out["declared_contacts_checked"] = conn.get("declared_contacts_checked", 0)
    out["declared_contact_failures"] = len(conn.get("declared_contact_failures", []) or [])
    out["max_real_gap_mm"] = round(float(conn.get("max_real_gap_mm", 0.0) or 0.0), 4)
    out["pass"] = bool(conn.get("pass", False))
    if out["pass"] and out["validate_issues"] == 0 and out["components"] == 1 and out["isolated_count"] == 0 and out["interference"] == 0:
        out["status"] = "pass"
    else:
        out["status"] = "conn_fail"
except Exception as exc:
    out["status"] = "build_exception"
    out["error"] = f"{type(exc).__name__}: {exc}"[:400]
out["elapsed_s"] = round(time.perf_counter() - t0, 3)
print("GB_RESULT:" + json.dumps(out, ensure_ascii=False))
"""


def run_one(p: Path, timeout_s: float = 20.0) -> dict:
    rel = str(p.relative_to(ROOT))
    t0 = time.perf_counter()
    try:
        proc = subprocess.run(
            [sys.executable, "-c", WORKER, str(ROOT), str(p), rel],
            cwd=str(ROOT),
            capture_output=True,
            text=True,
            timeout=timeout_s,
            env={**os.environ, "PYTHONPATH": str(ROOT / "workbench")},
        )
        for line in proc.stdout.splitlines():
            if line.startswith("GB_RESULT:"):
                return json.loads(line[len("GB_RESULT:"):])
        return {"path": rel, "status": "build_exception", "pass": False, "elapsed_s": round(time.perf_counter() - t0, 3), "error": (proc.stderr or proc.stdout).strip()[:300]}
    except subprocess.TimeoutExpired:
        return {"path": rel, "status": "timeout", "pass": False, "elapsed_s": timeout_s, "error": f"timeout > {timeout_s}s"}


def main():
    out_file = ROOT / "audit" / (sys.argv[1] if len(sys.argv) > 1 else "gb94_baseline.json")
    files = sorted(GB_DIR.rglob("*.dsl.json"))
    print(f"Auditing {len(files)} 国标图集 DSL files ...")
    t0 = time.perf_counter()
    results = []
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as ex:
        futs = [ex.submit(run_one, p, 20.0) for p in files]
        for i, fut in enumerate(concurrent.futures.as_completed(futs), 1):
            results.append(fut.result())
            if i % 25 == 0 or i == len(files):
                print(f"  progress: {i}/{len(files)} ({time.perf_counter()-t0:.1f}s)")
    results.sort(key=lambda x: x["path"])
    counts = Counter(r["status"] for r in results)
    summary = {
        "total": len(results),
        "elapsed_s": round(time.perf_counter() - t0, 2),
        "status_counts": dict(counts),
        "pass_count": sum(1 for r in results if r.get("status") == "pass"),
        "validate_clean_count": sum(1 for r in results if r.get("validate_issues") == 0),
        "results": results,
    }
    out_file.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"\nSUMMARY ({out_file.name}): total={summary['total']} pass={summary['pass_count']} validate_clean={summary['validate_clean_count']} counts={dict(counts)}")
    print("\n=== ALL NON-PASS ===")
    for r in results:
        if r.get("status") != "pass":
            print(f"  [{r['status']}] {r['path']} ({r.get('elapsed_s')}s)")
            print(f"     parts={r.get('parts')} comps={r.get('components')} iso={r.get('isolated_count')} intf={r.get('interference')} unv={r.get('unverified_pairs')} decl_fail={r.get('declared_contact_failures')} val_err={r.get('validate_issues')}")
            if r.get("error"):
                print(f"     ERR: {r['error']}")


if __name__ == "__main__":
    main()
