# SPDX-License-Identifier: GPL-3.0-only
"""Headless workbench build / connectivity / viewport render benchmark.

Usage (from repository root):
    QT_QPA_PLATFORM=offscreen PYTHONPATH=workbench python tools/bench_headless_viewport.py
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORKBENCH = ROOT / "workbench"
if str(WORKBENCH) not in sys.path:
    sys.path.insert(0, str(WORKBENCH))

DEFAULT_CASES = [
    ("case1_example", "skills/steelstructure-dsl/resources/example.dsl.json"),
    ("case2_caged_ladder", "dsl/industrial_access/Caged_Access_Ladder_51Parts.dsl.json"),
]


def run_case(name: str, rel_path: str, mode: str, size: tuple[int, int]) -> dict:
    from workbench import connectivity, dsl, viewport

    dsl_path = ROOT / rel_path
    t0 = time.perf_counter()
    model = dsl.build_file(dsl_path)
    t1 = time.perf_counter()
    conn = connectivity.compute_model_connectivity(model)
    t2 = time.perf_counter()
    with tempfile.TemporaryDirectory() as tmp:
        out_png = Path(tmp) / f"{name}.png"
        viewport.render_png(model, out_png, mode=mode, size=size)
        t3 = time.perf_counter()
        png_bytes = out_png.read_bytes()
    tris = sum(int(p.solid.num_tri()) for p in model.parts)
    return {
        "name": name,
        "dsl": rel_path,
        "parts": len(model.parts),
        "triangles": tris,
        "build_s": round(t1 - t0, 4),
        "connectivity_s": round(t2 - t1, 4),
        "render_s": round(t3 - t2, 4),
        "total_s": round(t3 - t0, 4),
        "components": conn["components"],
        "contacts_within_threshold": conn["contacts_within_threshold"],
        "max_real_gap_mm": conn["max_real_gap_mm"],
        "png_sha256": hashlib.sha256(png_bytes).hexdigest(),
    }


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="Benchmark headless workbench pipeline")
    parser.add_argument("--mode", default="four", choices=["iso", "front", "top", "right", "four"])
    parser.add_argument("--size", default="1600x1200")
    parser.add_argument("--json", action="store_true", help="Emit JSON output")
    args = parser.parse_args(argv)

    os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
    w_str, h_str = args.size.lower().split("x", 1)
    size = (int(w_str), int(h_str))

    results = [run_case(name, rel, args.mode, size) for name, rel in DEFAULT_CASES]
    if args.json:
        print(json.dumps(results, ensure_ascii=False, indent=2))
    else:
        for r in results:
            print(
                f"{r['name']}: parts={r['parts']} tris={r['triangles']} "
                f"build={r['build_s']:.3f}s conn={r['connectivity_s']:.3f}s "
                f"render={r['render_s']:.3f}s total={r['total_s']:.3f}s "
                f"png_sha256={r['png_sha256'][:16]}"
            )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
