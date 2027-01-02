# SPDX-License-Identifier: GPL-3.0-only
"""强制预览渲染入口（steelstructure-dsl 硬门禁）。

三条硬规则：
  1. 出图与校验同源：PNG 必须由 DSL 经 workbench（Manifold）真实重建后渲染；
     禁止 matplotlib / PIL 线框 / 手写投影 / 简化解析体出图。
  2. 强制渲染回执：每张图旁生成同名 <name>.render.json，必须含
     renderBackend / triangles / parts / sourceSha256；缺一即判不合格。
  3. 缺依赖直接报错不降级：workbench、manifold3d、PySide6 任一不可用即非零退出。

用法：
  python skills/steelstructure-dsl/tools/render_preview.py dsl/xxx.dsl.json
  python skills/steelstructure-dsl/tools/render_preview.py dsl/国标图集 --out-dir _gallery/preview
  python skills/steelstructure-dsl/tools/render_preview.py dsl/a.dsl.json --mode four --size 1600x1200
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
BACKEND = "workbench.viewport.render_png (DSL -> Manifold 真实重建, NumPy 软件 Z-buffer, 2x SSAA)"
DSL_SUFFIX = ".dsl.json"
_QT_APP = None
_DSL = None
_RENDER_PNG = None
_MANIFOLD_VERSION = "unknown"


def fail(message: str) -> None:
    print(f"[RENDER-FAIL] {message}", file=sys.stderr)
    raise SystemExit(2)


def load_pipeline():
    """加载唯一合法渲染管线；任一依赖缺失直接报错，禁止降级。"""
    global _QT_APP, _DSL, _RENDER_PNG, _MANIFOLD_VERSION
    if _RENDER_PNG is not None:
        return _DSL, _RENDER_PNG
    os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
    # Windows 下 Qt offscreen 默认无字体，显式指定系统字体目录以避免角标乱码/方块
    if os.name == "nt" and Path(r"C:\Windows\Fonts").is_dir():
        os.environ.setdefault("QT_QPA_FONTDIR", r"C:\Windows\Fonts")
    try:
        import manifold3d  # noqa: F401 - 仅校验可导入，实际网格由 workbench 使用
    except Exception as exc:  # noqa: BLE001 - 缺依赖必须显式失败
        fail(f"缺少 manifold3d（{type(exc).__name__}: {exc}）。硬门禁禁止降级渲染，请先安装 workbench 依赖。")
    try:
        from importlib.metadata import version as _pkg_version
        _MANIFOLD_VERSION = _pkg_version("manifold3d")
    except Exception:  # noqa: BLE001
        _MANIFOLD_VERSION = getattr(manifold3d, "__version__", "unknown")
    try:
        from PySide6.QtGui import QGuiApplication
    except Exception as exc:  # noqa: BLE001
        fail(f"缺少 PySide6（{type(exc).__name__}: {exc}）。硬门禁禁止改用其它图像库出图。")
    sys.path.insert(0, str(ROOT / "workbench"))
    try:
        from workbench import dsl  # noqa: PLC0415 - 依赖路径需先注入
        from workbench.viewport import render_png  # noqa: PLC0415
    except Exception as exc:  # noqa: BLE001
        fail(f"无法加载 workbench 渲染管线（{type(exc).__name__}: {exc}）。硬门禁禁止降级渲染。")
    _QT_APP = QGuiApplication.instance() or QGuiApplication([])
    _DSL = dsl
    _RENDER_PNG = render_png
    return _DSL, _RENDER_PNG


def expand_inputs(raw_inputs):
    """展开文件/目录为 (dsl 路径, 用于保持相对目录结构的基准目录)。"""
    for raw in raw_inputs:
        path = Path(raw.strip())
        if path.is_dir():
            files = sorted(path.rglob(f"*{DSL_SUFFIX}"))
            if not files:
                fail(f"目录下没有 *{DSL_SUFFIX}：{path}")
            for item in files:
                yield item, path
        elif path.is_file():
            yield path, None
        else:
            fail(f"输入不存在：{path}")


def parse_size(text: str):
    try:
        width, height = (int(x) for x in text.lower().split("x"))
    except Exception:  # noqa: BLE001
        fail(f"--size 需为 WxH，例如 1600x1200；收到 {text!r}")
    if width < 320 or height < 240:
        fail(f"--size 过小：{text}；最小 320x240")
    return width, height


def render_one(dsl_path: Path, base_dir, out_dir, mode: str, size, overwrite: bool):
    dsl, render_png = load_pipeline()
    source = dsl_path.resolve()
    raw_bytes = source.read_bytes()
    source_sha = hashlib.sha256(raw_bytes).hexdigest()
    if base_dir is not None and source.is_relative_to(Path(base_dir).resolve()):
        rel = source.relative_to(Path(base_dir).resolve()).parent
    else:
        rel = Path()
    stem = source.name[: -len(DSL_SUFFIX)]
    target_dir = (Path(out_dir) if out_dir else source.parent) / rel
    png_path = target_dir / f"{stem}.png"
    receipt_path = target_dir / f"{stem}.render.json"
    if png_path.exists() and not overwrite:
        fail(f"目标 PNG 已存在（加 --overwrite 覆盖）：{png_path}")
    try:
        model = dsl.build_file(str(source))
    except Exception as exc:  # noqa: BLE001
        print(f"[RENDER-FAIL] {source}：重建失败 {type(exc).__name__}: {exc}", file=sys.stderr)
        return None
    parts = len(model.parts)
    if parts <= 0:
        print(f"[RENDER-FAIL] {source}：重建结果无实体", file=sys.stderr)
        return None
    triangles = sum(int(p.solid.num_tri()) for p in model.parts)
    if triangles <= 0:
        print(f"[RENDER-FAIL] {source}：重建结果无三角网格", file=sys.stderr)
        return None
    target_dir.mkdir(parents=True, exist_ok=True)
    try:
        render_png(model, png_path, mode=mode, size=size)
    except Exception as exc:  # noqa: BLE001
        print(f"[RENDER-FAIL] {source}：渲染失败 {type(exc).__name__}: {exc}", file=sys.stderr)
        return None
    if not png_path.is_file() or png_path.stat().st_size < 1000:
        print(f"[RENDER-FAIL] {source}：PNG 缺失或过小 {png_path}", file=sys.stderr)
        return None
    receipt = {
        "renderBackend": BACKEND,
        "manifoldVersion": _MANIFOLD_VERSION,
        "parts": parts,
        "triangles": triangles,
        "sourceSha256": source_sha,
        "source": str(source),
        "png": str(png_path),
        "pngBytes": png_path.stat().st_size,
        "mode": mode,
        "size": list(size),
        "renderedAt": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }
    required = ("renderBackend", "triangles", "parts", "sourceSha256")
    missing = [k for k in required if not receipt.get(k)]
    if missing:
        print(f"[RENDER-FAIL] {source}：回执缺少字段 {missing}", file=sys.stderr)
        return None
    receipt_path.write_text(json.dumps(receipt, ensure_ascii=False, indent=2), encoding="utf-8")
    print(
        f"[RENDER-OK] parts={parts} triangles={triangles} sha256={source_sha[:12]} "
        f"mode={mode} png={png_path} receipt={receipt_path}",
        flush=True,
    )
    return receipt


def main(argv=None):
    parser = argparse.ArgumentParser(description="SteelStructureSuite DSL 强制预览渲染（唯一合法出图入口）")
    parser.add_argument("inputs", nargs="+", help="DSL 文件或目录（递归 *.dsl.json）")
    parser.add_argument("--out-dir", default="", help="输出目录；默认与源 DSL 同目录")
    parser.add_argument("--mode", choices=("four", "iso", "front", "side", "top"), default="four")
    parser.add_argument("--size", default="1600x1200", help="像素尺寸 WxH")
    parser.add_argument("--overwrite", action="store_true", help="覆盖已存在的同名 PNG")
    args = parser.parse_args(argv)
    size = parse_size(args.size)
    ok = 0
    failed = []
    for dsl_path, base in expand_inputs(args.inputs):
        receipt = render_one(dsl_path, base, args.out_dir, args.mode, size, args.overwrite)
        if receipt is None:
            failed.append(str(dsl_path))
        else:
            ok += 1
    print(f"渲染完成：OK={ok}, FAIL={len(failed)}", flush=True)
    if failed:
        for item in failed:
            print(f"  FAIL {item}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
