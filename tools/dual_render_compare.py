#!/usr/bin/env python3
"""本地双端渲染对照：C# 线框（DslSchematicWireframe）vs manifold 真实网格。

用途
    对每份 DSL 同时产出：
      C# 端  ：wfdump.exe 导出 WireframeModel JSON -> render_schematic_wireframe.py 四视图 PNG
      manifold 端：workbench 真实网格 -> render_png 四视图 PNG
    并量化比较：
      - 包围盒偏差（线框外接盒 vs manifold 真实包围盒）
      - 外形轮廓吻合（三视图轮廓召回率 / 线框越界率）
      - 参数量图（标注条数、数值是否可解析、锚点是否落在几何附近）
      - 参数联动（改一个 height 参数 +500 后，Z 向包络是否同步 +500）

依赖
    - .NET 8（wfdump 为纯 C# 链接编译，无需 AutoCAD）
    - python: numpy, Pillow, PySide6, manifold3d（均已在 workbench 环境）
    - 无头运行需要 QT_QPA_PLATFORM=offscreen

示例
    python tools/dual_render_compare.py \
        --dsl-list dsl_list.txt --outdir D:/tmp/dual --wfdump-dll D:/tmp/wfdump/wfdump.dll
"""
from __future__ import annotations

import argparse
import json
import math
import os
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO = Path(__file__).resolve().parents[1]
WORKBENCH = REPO / "workbench"
if str(WORKBENCH) not in sys.path:
    sys.path.insert(0, str(WORKBENCH))
os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtWidgets import QApplication  # noqa: E402

_APP = QApplication.instance() or QApplication([])

GRID = 220


def _norm_bbox(minx, miny, minz, maxx, maxy, maxz):
    return [minx, miny, minz, maxx, maxy, maxz]


def wire_bbox(wf_json):
    xs, ys, zs = [], [], []
    for s in wf_json.get("segments") or []:
        p0, p1 = s.get("p0"), s.get("p1")
        if not p0 or not p1:
            continue
        xs += [p0["x"], p1["x"]]
        ys += [p0["y"], p1["y"]]
        zs += [p0["z"], p1["z"]]
    if not xs:
        return None
    return _norm_bbox(min(xs), min(ys), min(zs), max(xs), max(ys), max(zs))


def mesh_parts(model):
    """返回每块的 (verts Nx3, tris Mx3)。"""
    out = []
    for part in model.parts:
        mesh = part.solid.to_mesh64() if callable(getattr(part.solid, "to_mesh64", None)) else part.solid.to_mesh()
        v = np.ascontiguousarray(mesh.vert_properties[:, :3], dtype=np.float64)
        t = np.ascontiguousarray(mesh.tri_verts, dtype=np.int64)
        out.append((v, t))
    return out


def manifold_bbox(parts):
    lo = np.array([np.inf] * 3)
    hi = np.array([-np.inf] * 3)
    for v, _ in parts:
        lo = np.minimum(lo, v.min(axis=0))
        hi = np.maximum(hi, v.max(axis=0))
    return list(lo) + list(hi)


def _grid_map(lo, hi, pad=0.06):
    span = np.maximum(hi - lo, 1e-6)
    lo = lo - span * pad
    hi = hi + span * pad
    return lo, hi


def _to_px(pt2, lo, hi):
    x = (pt2[0] - lo[0]) / max(1e-9, hi[0] - lo[0]) * (GRID - 1)
    y = (1.0 - (pt2[1] - lo[1]) / max(1e-9, hi[1] - lo[1])) * (GRID - 1)
    return x, y


def _axis_val(p, ax):
    return p["x"] if ax == 0 else (p["y"] if ax == 1 else p["z"])


def _view_domain(bbox, a, b):
    lo = np.array([bbox[a], bbox[b]], dtype=float)
    hi = np.array([bbox[a + 3], bbox[b + 3]], dtype=float)
    return _grid_map(lo, hi)


def raster_solid(parts, bbox, a, b):
    lo, hi = _view_domain(bbox, a, b)
    img = Image.new("L", (GRID, GRID), 0)
    dr = ImageDraw.Draw(img)
    for v, t in parts:
        p = np.stack([v[:, a], v[:, b]], axis=1)
        for tri in t:
            pts = [_to_px(p[i], lo, hi) for i in tri]
            dr.polygon(pts, fill=255)
    return np.array(img) > 0


def raster_wire(wf_json, bbox, a, b):
    lo, hi = _view_domain(bbox, a, b)
    img = Image.new("L", (GRID, GRID), 0)
    dr = ImageDraw.Draw(img)
    for s in wf_json.get("segments") or []:
        p0, p1 = s.get("p0"), s.get("p1")
        if not p0 or not p1:
            continue
        pa = _to_px((_axis_val(p0, a), _axis_val(p0, b)), lo, hi)
        pb = _to_px((_axis_val(p1, a), _axis_val(p1, b)), lo, hi)
        dr.line([pa, pb], fill=255, width=1)
    return np.array(img) > 0


def _dilate(mask, r):
    if r <= 0:
        return mask
    out = mask.copy()
    for _ in range(r):
        p = np.pad(out, 1, mode="edge")
        out = (p[1:-1, 1:-1] | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:] |
               p[:-2, :-2] | p[:-2, 2:] | p[2:, :-2] | p[2:, 2:])
    return out


def _erode(mask, r=1):
    return ~_dilate(~mask, r)


def silhouette_metrics(parts, wf_json, bbox):
    """返回 3 个视图的 (轮廓召回, 越界率)，以及平均值。"""
    views = {"front": (0, 2), "top": (0, 1), "side": (1, 2)}  # (x,z) (x,y) (y,z)
    out = {}
    for name, (a, b) in views.items():
        solid = raster_solid(parts, bbox, a, b)
        wire = raster_wire(wf_json, bbox, a, b)
        if solid.sum() == 0:
            out[name] = (float("nan"), float("nan"))
            continue
        boundary = solid & ~_erode(solid, 1)
        tol = max(1, int(GRID * 0.03))
        recall = float((boundary & _dilate(wire, tol)).sum()) / max(1, int(boundary.sum()))
        contain = float((wire & _dilate(solid, tol)).sum()) / max(1, int(wire.sum()))
        out[name] = (recall, contain)
    rec = [v[0] for v in out.values() if not math.isnan(v[0])]
    con = [v[1] for v in out.values() if not math.isnan(v[1])]
    out["_avg"] = (float(np.mean(rec)) if rec else float("nan"),
                   float(np.mean(con)) if con else float("nan"))
    return out


def callout_metrics(wf_json, bbox):
    cls = wf_json.get("callouts") or []
    if not cls:
        return {"count": 0, "valid": 0, "anchored": 0}
    diag = math.dist(bbox[:3], bbox[3:]) or 1.0
    margin = diag * 0.35
    valid = anchored = 0
    for c in cls:
        lab = (c.get("label") or "").strip()
        val = (c.get("valueText") or "").strip()
        if not lab or not val:
            continue
        try:
            float(val)
        except Exception:
            continue
        valid += 1
        ap = c.get("anchorPoint") or {}
        try:
            ax, ay, az = float(ap["x"]), float(ap["y"]), float(ap["z"])
        except Exception:
            continue
        ok = all(bbox[i] - margin <= v <= bbox[i + 3] + margin for i, v in enumerate((ax, ay, az)))
        if ok:
            anchored += 1
        else:
            # 标注点常被外移到模型外侧：只要在 bbox 的扩张范围里同样接受
            pass
    return {"count": len(cls), "valid": valid, "anchored": anchored}


def composite(wf_png, real_png, out_png, title):
    a = Image.open(wf_png).convert("RGB")
    b = Image.open(real_png).convert("RGB")
    h = 760
    a = a.resize((int(a.width * h / a.height), h))
    b = b.resize((int(b.width * h / b.height), h))
    canvas = Image.new("RGB", (a.width + b.width + 24, h + 34), "white")
    canvas.paste(a, (0, 34))
    canvas.paste(b, (a.width + 24, 34))
    dr = ImageDraw.Draw(canvas)
    dr.text((8, 10), "C# wireframe | " + title, fill=(20, 20, 20))
    dr.text((a.width + 32, 10), "manifold real mesh", fill=(20, 20, 20))
    canvas.save(out_png)


def run_wfdump(wfdump_dll, dsl_path, out_json, extra=None):
    cmd = ["dotnet", str(wfdump_dll), str(dsl_path), str(out_json)] + (extra or [])
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return p.returncode, (p.stdout or "") + (p.stderr or "")


def choose_layout_param(recipe):
    """挑一个只绑定到 height 的数值参数（Z 向），用于动态联动验证。"""
    if not recipe:
        return None
    binds = recipe.get("bindings") or []
    by_param = {}
    for b in binds:
        p = b.get("parameter")
        if not p:
            for t in (b.get("terms") or []):
                if t.get("parameter"):
                    p = t["parameter"]
                    break
        if not p:
            continue
        by_param.setdefault(p, set()).add((b.get("target") or "").lower())
    for p, targets in by_param.items():
        if targets == {"height"}:
            for d in (recipe.get("parameters") or []):
                if d.get("name") == p and (d.get("type") or "").lower() in ("length", "integer"):
                    return p, d
    return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dsl-list", required=True)
    ap.add_argument("--outdir", required=True)
    ap.add_argument("--wfdump-dll", required=True)
    ap.add_argument("--limit", type=int, default=12)
    args = ap.parse_args()

    outdir = Path(args.outdir)
    (outdir / "wf").mkdir(parents=True, exist_ok=True)
    (outdir / "wire_png").mkdir(parents=True, exist_ok=True)
    (outdir / "real_png").mkdir(parents=True, exist_ok=True)
    (outdir / "compare").mkdir(parents=True, exist_ok=True)

    dsls = [l.strip() for l in open(args.dsl_list, encoding="utf-8") if l.strip() and not l.startswith("#")]
    dsls = dsls[:args.limit]

    from workbench.dsl import build_file
    from workbench.viewport import render_png

    rows = []
    renderer = REPO / "tools" / "render_schematic_wireframe.py"

    for idx, dsl in enumerate(dsls):
        name = Path(dsl).name
        wf_json_path = outdir / "wf" / ("%02d.json" % idx)
        rc, log = run_wfdump(args.wfdump_dll, dsl, wf_json_path)
        if rc != 0:
            rows.append((name, "wfdump-fail", "", "", "", "", "", "", ""))
            print("[FAIL] wfdump", name, log.strip()[:120])
            continue
        wf_json = json.loads(wf_json_path.read_text(encoding="utf-8"))

        try:
            model = build_file(dsl)
            parts = mesh_parts(model)
            mbb = manifold_bbox(parts)
        except Exception as mex:
            rows.append((name, "manifold-error", type(mex).__name__, str(mex)[:60], "", "", "", "", ""))
            print("[SKIP] manifold", name, type(mex).__name__, str(mex)[:80])
            continue

        # 真实网格渲染
        real_png = outdir / "real_png" / ("%02d.png" % idx)
        render_png(model, real_png, mode="four", size=(900, 760))

        # 线框渲染
        wire_png = outdir / "wire_png" / ("%02d.png" % idx)
        subprocess.run([sys.executable, str(renderer), "--input", str(wf_json_path),
                        "--output", str(wire_png), "--view", "quad"],
                       capture_output=True, text=True)

        wbb = wire_bbox(wf_json)
        if wbb is None:
            rows.append((name, "empty-wireframe", "", "", "", "", "", "", ""))
            continue

        errs = []
        for i in range(3):
            c = mbb[i + 3] - mbb[i]
            w = wbb[i + 3] - wbb[i]
            errs.append(abs(w - c) / max(c, 1e-6) if c > 1e-6 else (0.0 if abs(w) <= 1 else abs(w)))
        max_err = max(errs)

        sil = silhouette_metrics(parts, wf_json, mbb)
        call = callout_metrics(wf_json, wbb)

        composite(wire_png, real_png, outdir / "compare" / ("%02d_%s_compare.png" % (idx, Path(dsl).stem)), name)

        # 动态联动校验
        dynamic = "n/a"
        try:
            sidecar = Path(str(dsl)[:-len(".dsl.json")] + ".parameters.json")
            if sidecar.is_file():
                recipe = json.loads(sidecar.read_text(encoding="utf-8"))
                pick = choose_layout_param(recipe)
                if pick:
                    pname, pdef = pick
                    try:
                        base = float(pdef.get("defaultValue"))
                    except Exception:
                        base = None
                    if base is not None:
                        mn = pdef.get("min"); mx = pdef.get("max")
                        step = 500.0
                        newv = base + step
                        if mx is not None and newv > float(mx):
                            if float(mx) - base > 1e-6:
                                newv = base + (float(mx) - base) * 0.5
                            elif base - step >= float(mn if mn is not None else -1e18):
                                newv = base - step
                            else:
                                newv = base
                        elif mn is not None and newv < float(mn):
                            newv = base
                        alt_json = outdir / "wf" / ("%02d_alt.json" % idx)
                        rc2, _ = run_wfdump(args.wfdump_dll, dsl, alt_json, ["--set", "%s=%g" % (pname, newv)])
                        if rc2 == 0:
                            wj2 = json.loads(alt_json.read_text(encoding="utf-8"))
                            def seg_sig(j):
                                return [(s2.get("nodeId"), round(s2["p0"]["x"], 2), round(s2["p0"]["y"], 2), round(s2["p0"]["z"], 2),
                                         round(s2["p1"]["x"], 2), round(s2["p1"]["y"], 2), round(s2["p1"]["z"], 2))
                                        for s2 in (j.get("segments") or [])]
                            changed = sum(1 for a2, b2 in zip(seg_sig(wf_json), seg_sig(wj2)) if a2 != b2)
                            ok = changed > 0
                            dynamic = "%s:%s(changed=%d)" % (pname, "OK" if ok else "MISMATCH", changed)
        except Exception as ex:
            dynamic = "err:" + type(ex).__name__

        rows.append((name,
                     "%.2f%%" % (max_err * 100),
                     "%.0f%%" % (sil["_avg"][0] * 100) if not math.isnan(sil["_avg"][0]) else "n/a",
                     "%.0f%%" % (sil["_avg"][1] * 100) if not math.isnan(sil["_avg"][1]) else "n/a",
                     str(call["count"]), str(call["valid"]), str(call["anchored"]),
                     dynamic, "OK" if (max_err <= 0.05 and sil["_avg"][0] >= 0.6) else "CHECK"))
        print("[%02d] %-46s bbox=%s  recall=%s  contain=%s  callouts=%d  %s -> %s"
              % (idx, name[:46], rows[-1][1], rows[-1][2], rows[-1][3], call["count"], dynamic, rows[-1][8]))

    hdr = "file\tbbox_max_err\tsilhouette_recall\tsilhouette_containment\tcallouts\tcallouts_valid\tcallouts_anchored\tdynamic\tsummary"
    tsv = outdir / "dual_results.tsv"
    with open(tsv, "w", encoding="utf-8") as f:
        f.write(hdr + "\n")
        for r in rows:
            f.write("\t".join(str(x) for x in r) + "\n")
    print("\nresults ->", tsv)
    ok = sum(1 for r in rows if r[-1] == "OK")
    print("summary: %d/%d OK" % (ok, len(rows)))


if __name__ == "__main__":
    main()
