# SPDX-License-Identifier: GPL-3.0-only
"""Standalone CLI entrypoint for Exact Analytical Manifold HLR.

Designed to be packaged via PyInstaller into `SteelHlrCli.exe` and invoked
from C# (`SteelStructureSuite` AutoCAD / ZWCAD plugin) with zero CAD dependency.

Supported input modes:
  1. --mesh-json <path>   : Raw triangle meshes JSON (works from any host/language).
  2. --dsl <path>         : SteelStructureSuite DSL JSON (uses workbench.dsl + engine).
  3. --type <Key> [--params <json_or_path>] : Parametric type via workbench.engine.build.

Per-view hidden line control:
  --hidden-views front,side,plan   (default: iso has NO hidden lines)
  --hidden-views none              (disable hidden lines in all views)
  --hidden-views front,side,plan,iso

Supported outputs (can specify one or both):
  - --out-json <path>     : Structured 2D lines, arcs/circles & ellipses for C# CAD drawing.
  - --out-dxf  <path>     : Standard 4-view AutoCAD R2018 DXF with native LINE/ARC/CIRCLE/ELLIPSE.
"""
from __future__ import annotations

import argparse
import json
import sys
import time
from pathlib import Path
from types import SimpleNamespace

import numpy as np

try:
    from workbench import hlr_dxf
except ImportError:
    import hlr_dxf  # fallback when run as standalone script


class _RawMeshSolid:
    """Adapter implementing Manifold.to_mesh() for raw (verts, tris) JSON input."""

    def __init__(self, verts: np.ndarray, tris: np.ndarray):
        self._mesh = SimpleNamespace(
            vert_properties=np.asarray(verts, dtype=np.float64),
            tri_verts=np.asarray(tris, dtype=np.int32),
        )

    def to_mesh(self):
        return self._mesh


def _load_solids_from_mesh_json(path: Path) -> tuple[list, dict]:
    data = json.loads(path.read_text(encoding="utf-8"))
    solids = []
    for part in data.get("parts", []):
        verts = part.get("verts", [])
        tris = part.get("tris", [])
        if verts and tris:
            solids.append(_RawMeshSolid(verts, tris))
    return solids, data


def _load_solids_from_dsl(path: Path) -> tuple[list, str]:
    from workbench import dsl

    model = dsl.load_and_build(str(path))
    solids = [p.solid for p in model.parts if getattr(p, "solid", None) is not None]
    return solids, getattr(model, "key", path.stem)


def _load_solids_from_type(type_key: str, params_arg: str | None) -> tuple[list, str]:
    from workbench import engine

    params = None
    if params_arg:
        p_path = Path(params_arg)
        if p_path.is_file():
            params = json.loads(p_path.read_text(encoding="utf-8"))
        else:
            params = json.loads(params_arg)
    model = engine.build(type_key, params)
    solids = [p.solid for p in model.parts if getattr(p, "solid", None) is not None]
    return solids, model.key


def _select_views(view_names: list[str] | None) -> list[hlr_dxf.ViewSpec]:
    all_views = hlr_dxf.default_four_views()
    if not view_names:
        return all_views
    wanted = {v.strip().lower() for v in view_names if v.strip()}
    selected = [v for v in all_views if v.name in wanted]
    if not selected:
        raise ValueError(f"未匹配到有效视图：{view_names}，可选值：front, side, plan, iso")
    return selected


def _parse_hidden_views(spec_str: str) -> dict[str, bool]:
    raw = (spec_str or "").strip().lower()
    if raw in ("none", "off", "false", ""):
        return {k: False for k in ("front", "side", "plan", "iso")}
    if raw == "all":
        return {k: True for k in ("front", "side", "plan", "iso")}
    enabled = {x.strip() for x in raw.split(",") if x.strip()}
    return {k: (k in enabled) for k in ("front", "side", "plan", "iso")}


def _arc_to_dict(a: hlr_dxf.Arc2D) -> dict:
    return {
        "cx": round(float(a.cx), 4),
        "cy": round(float(a.cy), 4),
        "r": round(float(a.radius), 4),
        "start_deg": round(float(a.start_deg), 4),
        "end_deg": round(float(a.end_deg), 4),
        "full": bool(a.is_full_circle),
    }


def _ellipse_to_dict(e: hlr_dxf.Ellipse2D) -> dict:
    return {
        "cx": round(float(e.cx), 4),
        "cy": round(float(e.cy), 4),
        "major_dx": round(float(e.major_dx), 4),
        "major_dy": round(float(e.major_dy), 4),
        "ratio": round(float(e.ratio), 6),
        "start_param": round(float(e.start_param), 6),
        "end_param": round(float(e.end_param), 6),
        "full": bool(e.is_full),
    }


def _serialize_views_json(views: list[hlr_dxf.HlrViewResult], title: str) -> dict:
    out_views = []
    for v in views:
        out_views.append({
            "name": v.spec.name,
            "title": v.spec.title,
            "bounds": [round(float(x), 4) for x in v.bounds],
            "visible": [[round(float(c), 4) for c in row] for row in v.visible],
            "hidden": [[round(float(c), 4) for c in row] for row in v.hidden],
            "visible_arcs": [_arc_to_dict(a) for a in v.visible_arcs],
            "hidden_arcs": [_arc_to_dict(a) for a in v.hidden_arcs],
            "visible_ellipses": [_ellipse_to_dict(e) for e in v.visible_ellipses],
            "hidden_ellipses": [_ellipse_to_dict(e) for e in v.hidden_ellipses],
            "stats": v.stats,
        })
    return {
        "schema": "steelstructure.hlr.v2",
        "title": title,
        "views": out_views,
    }


def main(argv: list[str] | None = None) -> int:
    for _stream in (sys.stdout, sys.stderr):
        if hasattr(_stream, "reconfigure"):
            try:
                _stream.reconfigure(encoding="utf-8", errors="replace")
            except Exception:
                pass
    parser = argparse.ArgumentParser(
        prog="SteelHlrCli",
        description="SteelStructureSuite 独立 Manifold 精确 HLR 消隐与四视图 DXF 导出工具",
    )
    src = parser.add_mutually_exclusive_group(required=True)
    src.add_argument("--mesh-json", type=Path, help="输入三角网格 JSON 文件路径")
    src.add_argument("--dsl", type=Path, help="输入 SteelStructureSuite DSL JSON 文件路径")
    src.add_argument("--type", dest="type_key", type=str, help="输入参数化构件类型名（如 PortalFrame）")

    parser.add_argument("--params", type=str, default=None, help="配合 --type 使用的参数 JSON 字符串或文件路径")
    parser.add_argument("--views", type=str, default="front,side,plan,iso", help="逗号分隔输出视图列表（front,side,plan,iso）")
    parser.add_argument("--hidden-views", type=str, default="front,side,plan", help="哪些视图显示隐藏虚线（默认 front,side,plan；轴测关闭；可写 none 或 all）")
    parser.add_argument("--crease-angle", type=float, default=38.0, help="特征折痕角阈值（度，默认 38，自动过滤 12/16/32 边圆柱竖向折线）")
    parser.add_argument("--no-fit-curves", action="store_true", help="禁用原生圆/圆弧/椭圆拟合还原")
    parser.add_argument("--out-json", type=Path, default=None, help="输出 2D HLR 图元 JSON 路径（供 C# 落图）")
    parser.add_argument("--out-dxf", type=Path, default=None, help="输出四视图 R2018 DXF 路径")
    parser.add_argument("--title", type=str, default=None, help="图名标题")

    args = parser.parse_args(argv)
    if args.out_json is None and args.out_dxf is None:
        parser.error("必须至少指定 --out-json 或 --out-dxf 之一")

    t0 = time.perf_counter()
    try:
        if args.mesh_json is not None:
            solids, meta = _load_solids_from_mesh_json(args.mesh_json)
            model_title = args.title or meta.get("title") or args.mesh_json.stem
        elif args.dsl is not None:
            solids, key = _load_solids_from_dsl(args.dsl)
            model_title = args.title or key
        else:
            solids, key = _load_solids_from_type(args.type_key, args.params)
            model_title = args.title or key

        if not solids:
            raise RuntimeError("输入模型不包含任何有效实体")

        view_specs = _select_views(args.views.split(","))
        hidden_cfg = _parse_hidden_views(args.hidden_views)
        fit_curves = not args.no_fit_curves

        views: list[hlr_dxf.HlrViewResult] = []
        for spec in view_specs:
            views.append(
                hlr_dxf.compute_view_hlr(
                    solids,
                    spec,
                    crease_angle_deg=args.crease_angle,
                    include_hidden=hidden_cfg.get(spec.name, True),
                    fit_curves=fit_curves,
                )
            )

        if args.out_json is not None:
            args.out_json.parent.mkdir(parents=True, exist_ok=True)
            payload = _serialize_views_json(views, model_title)
            args.out_json.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")

        if args.out_dxf is not None:
            if len(views) == 4 and {v.spec.name for v in views} == {"front", "side", "plan", "iso"}:
                hlr_dxf.export_four_view_dxf(
                    solids,
                    args.out_dxf,
                    crease_angle_deg=args.crease_angle,
                    view_hidden=hidden_cfg,
                    fit_curves=fit_curves,
                    title=model_title,
                )
            else:
                raise ValueError("--out-dxf 当前要求包含全部四个视图（front,side,plan,iso）")

        summary = {
            "ok": True,
            "title": model_title,
            "elapsed_s": round(time.perf_counter() - t0, 4),
            "out_json": str(args.out_json) if args.out_json else None,
            "out_dxf": str(args.out_dxf) if args.out_dxf else None,
            "views": {v.spec.name: v.stats for v in views},
        }
        print(json.dumps(summary, ensure_ascii=False))
        return 0
    except Exception as exc:
        err = {"ok": False, "error": str(exc)}
        print(json.dumps(err, ensure_ascii=False), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
