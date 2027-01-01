#!/usr/bin/env python3
"""
离线线框 JSON 渲染器（无 GUI / Qt 依赖，纯 matplotlib Agg 后端，适合 CI 与无显示环境）。

用途：
    读取 SteelStructureSuite.Services.Dsl.WireframeModel.ToJson() 导出的线框 JSON，
    渲染为单视图（等轴测/正视/侧视/俯视）或 2x2 四视图 PNG，用于与真实三维网格渲染逐一比对。

可直接运行的示例命令：
    python3 tools/render_schematic_wireframe.py --input wireframe.json --output schematic.png --view quad
    python3 tools/render_schematic_wireframe.py --input wireframe.json --output schematic_iso.png --view iso --highlight-param ClearWidth
"""

import argparse
import json
import math
import os
import sys

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import FancyBboxPatch, Rectangle


ACCENT_COLOR = "#2F6F9F"
DIMMED_COLOR = "#CBD5E1"
BG_COLOR = "#FFFFFF"
BORDER_COLOR = "#CBD5E1"
TITLE_COLOR = "#1E293B"
MUTED_COLOR = "#64748B"

KIND_COLORS = {
    "Primary": "#1E293B",
    "Secondary": "#475569",
    "Brace": "#475569",
    "Plate": "#64748B",
    "Grating": "#64748B",
    "Connection": ACCENT_COLOR,
    "Bolt": ACCENT_COLOR,
    "CutPlane": ACCENT_COLOR,
    "AxisGrid": "#94A3B8",
    "GroupBounds": "#94A3B8",
    "Reference": "#94A3B8",
}

VIEW_PRESETS = {
    "iso": (math.pi * 0.25, math.pi * 0.196, "等轴测 (ISO)"),
    "front": (0.0, 0.0, "正视 (Front)"),
    "side": (math.pi * 0.5, 0.0, "侧视 (Side)"),
    "top": (0.0, math.pi * 0.49, "俯视 (Top)"),
}


def configure_cjk_font():
    """自动选择可用中文字体，避免中文标签显示为方块。"""
    candidates = [
        "Microsoft YaHei",
        "SimHei",
        "Noto Sans CJK SC",
        "Noto Sans CJK JP",
        "WenQuanYi Zen Hei",
        "WenQuanYi Micro Hei",
        "Source Han Sans SC",
        "PingFang SC",
        "Droid Sans Fallback",
    ]
    available = {f.name for f in font_manager.fontManager.ttflist}
    for name in candidates:
        if name in available:
            plt.rcParams["font.sans-serif"] = [name, "DejaVu Sans"]
            plt.rcParams["axes.unicode_minus"] = False
            return name
    plt.rcParams["axes.unicode_minus"] = False
    return None


def project_point(pt, cx, cy, cz, cyaw, syaw, cp, sp):
    rx = pt.get("x", 0.0) - cx
    ry = pt.get("y", 0.0) - cy
    rz = pt.get("z", 0.0) - cz
    x1 = rx * cyaw - ry * syaw
    y1 = rx * syaw + ry * cyaw
    y2 = y1 * sp - rz * cp
    # matplotlib y 轴向上，翻转以匹配屏幕坐标（Z 向上）
    return x1, -y2


def format_callout_text(c):
    label = (c.get("label") or c.get("parameterName") or "").strip()
    val = (c.get("valueText") or "").strip()
    unit = (c.get("unit") or "").strip()
    if val:
        has_unit = bool(unit) and val.lower().endswith(unit.lower())
        val_str = val if (has_unit or not unit) else f"{val} {unit}"
        body = f"{label} {val_str}".strip()
    else:
        body = label
    cnt = int(c.get("affectedCount") or 1)
    if cnt > 1:
        body = f"{body} ({cnt} 处)"
    rng = (c.get("rangeText") or "").strip()
    if rng:
        suffix = " " + unit if unit else ""
        body = f"{body}\n范围 {rng}{suffix}"
        if c.get("isOutOfRange"):
            body += "  超范围"
    return body


def render_view(ax, model, yaw_rad, pitch_rad, view_label, highlight_nodes, show_callouts=True):
    ax.set_facecolor(BG_COLOR)
    ax.set_aspect("equal", adjustable="datalim")
    ax.set_xticks([])
    ax.set_yticks([])
    for spine in ax.spines.values():
        spine.set_edgecolor(BORDER_COLOR)
        spine.set_linewidth(0.8)

    segments = model.get("segments") or []
    bounds = model.get("bounds") or {}
    if not segments or not bounds.get("isValid"):
        ax.text(0.5, 0.5, "暂无可预览几何", ha="center", va="center", color=MUTED_COLOR, transform=ax.transAxes, fontsize=10)
        return

    bmin = bounds.get("min") or {"x": 0.0, "y": 0.0, "z": 0.0}
    bmax = bounds.get("max") or {"x": 0.0, "y": 0.0, "z": 0.0}
    cx = (bmin["x"] + bmax["x"]) * 0.5
    cy = (bmin["y"] + bmax["y"]) * 0.5
    cz = (bmin["z"] + bmax["z"]) * 0.5
    cyaw, syaw = math.cos(yaw_rad), math.sin(yaw_rad)
    cp, sp = math.cos(pitch_rad), math.sin(pitch_rad)

    has_hi = bool(highlight_nodes)
    ordered = sorted(
        segments,
        key=lambda s: (
            int(s.get("layer", 2)),
            1 if (has_hi and s.get("nodeId") in highlight_nodes) else 0,
        ),
    )

    xs_all, ys_all = [], []
    for seg in ordered:
        p0 = project_point(seg["p0"], cx, cy, cz, cyaw, syaw, cp, sp)
        p1 = project_point(seg["p1"], cx, cy, cz, cyaw, syaw, cp, sp)
        xs_all.extend([p0[0], p1[0]])
        ys_all.extend([p0[1], p1[1]])

        is_hi = has_hi and (seg.get("nodeId") in highlight_nodes)
        if has_hi:
            color = ACCENT_COLOR if is_hi else DIMMED_COLOR
            lw = max(1.6, float(seg.get("thickness", 1.4)) * 1.15) if is_hi else max(0.55, float(seg.get("thickness", 1.4)) * 0.45)
        else:
            color = KIND_COLORS.get(seg.get("kind", "Primary"), TITLE_COLOR)
            lw = max(0.7, float(seg.get("thickness", 1.4)) * 0.75)

        ls = "--" if seg.get("dashed") else "-"
        ax.plot([p0[0], p1[0]], [p0[1], p1[1]], color=color, linewidth=lw, linestyle=ls, solid_capstyle="round")

    callouts = model.get("callouts") or []
    if show_callouts and callouts:
        for c in callouts:
            is_hi = bool(c.get("isHighlighted")) or (has_hi and any(n in highlight_nodes for n in (c.get("affectedNodeIds") or [])))
            line_col = ACCENT_COLOR if is_hi else MUTED_COLOR
            txt_col = ACCENT_COLOR if is_hi else TITLE_COLOR
            lw = 1.1 if is_hi else 0.75
            if c.get("isDimensionSpan"):
                pa = project_point(c["anchorPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                pb = project_point(c["anchorEndPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                da = project_point(c["offsetPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                db = project_point(c["offsetEndPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                # 尺寸界线（细实线）
                ax.plot([pa[0], da[0]], [pa[1], da[1]], color=line_col, linewidth=0.6)
                ax.plot([pb[0], db[0]], [pb[1], db[1]], color=line_col, linewidth=0.6)
                # 尺寸线 + 两端箭头
                ax.annotate("", xy=db, xytext=da,
                            arrowprops=dict(arrowstyle="<|-|>", color=line_col, lw=lw,
                                            mutation_scale=8, shrinkA=0, shrinkB=0),
                            zorder=6)
                lx, ly = (da[0] + db[0]) * 0.5, (da[1] + db[1]) * 0.5 + 6
                xs_all.extend([da[0], db[0]])
                ys_all.extend([da[1], db[1]])
            else:
                pa = project_point(c["anchorPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                po = project_point(c["offsetPoint"], cx, cy, cz, cyaw, syaw, cp, sp)
                # 引线 + 指向几何的箭头
                ax.annotate("", xy=pa, xytext=po,
                            arrowprops=dict(arrowstyle="-|>", color=line_col, lw=lw,
                                            mutation_scale=8, shrinkA=0, shrinkB=0),
                            zorder=6)
                lx, ly = po[0], po[1]
                xs_all.append(po[0])
                ys_all.append(po[1])

            txt = format_callout_text(c)
            if txt:
                ax.text(
                    lx,
                    ly,
                    txt,
                    fontsize=7.5,
                    color=txt_col,
                    ha="center",
                    va="center",
                    bbox=dict(
                        boxstyle="square,pad=0.24",
                        facecolor="#EEF4F8" if is_hi else "#FFFFFF",
                        edgecolor=ACCENT_COLOR if is_hi else "none",
                        linewidth=0.9,
                        alpha=0.97,
                    ),
                )

    ax.margins(x=0.18, y=0.14)

    # 视图角标
    ax.text(
        0.02,
        0.02,
        view_label,
        transform=ax.transAxes,
        fontsize=8.5,
        color=MUTED_COLOR,
        ha="left",
        va="bottom",
    )

    # 图框 + 标题栏（工业制图风格，与 WPF 控件一致）
    ax.add_patch(Rectangle((0.006, 0.006), 0.988, 0.988, transform=ax.transAxes,
                           fill=False, edgecolor=TITLE_COLOR, linewidth=0.9, zorder=12))
    b = model.get("bounds") or {}
    bmin = b.get("min") or {}
    bmax = b.get("max") or {}
    dx = float(bmax.get("x", 0)) - float(bmin.get("x", 0))
    dy = float(bmax.get("y", 0)) - float(bmin.get("y", 0))
    dz = float(bmax.get("z", 0)) - float(bmin.get("z", 0))
    tb = (
        (model.get("title") or "DSL 参数化示意图")[:34]
        + chr(10) + "构件 " + str(model.get("memberCount", 0)) + " | 单位 mm"
        + f" | {dx:.0f}×{dy:.0f}×{dz:.0f}"
    )
    ax.text(0.992, 0.012, tb, transform=ax.transAxes, fontsize=7.2, color=TITLE_COLOR,
            ha="right", va="bottom", multialignment="right",
            bbox=dict(boxstyle="square,pad=0.3", facecolor="#FFFFFF",
                      edgecolor=TITLE_COLOR, linewidth=0.7, alpha=0.97), zorder=13)


def render_wireframe_to_png(input_json, output_png, view="iso", width=1000, height=750, highlight_param=None):
    with open(input_json, "r", encoding="utf-8") as f:
        model = json.load(f)

    configure_cjk_font()

    highlight_nodes = set()
    if highlight_param:
        pb = (model.get("parameterBindings") or {}).get(highlight_param)
        if pb and pb.get("nodeIds"):
            highlight_nodes.update(pb["nodeIds"])
    else:
        for c in (model.get("callouts") or []):
            if c.get("isHighlighted") and c.get("affectedNodeIds"):
                highlight_nodes.update(c["affectedNodeIds"])

    dpi = 120
    fig_w = max(4.0, width / dpi)
    fig_h = max(3.0, height / dpi)

    if view == "quad":
        fig, axes = plt.subplots(2, 2, figsize=(fig_w, fig_h), dpi=dpi)
        fig.patch.set_facecolor(BG_COLOR)
        layout = [
            (axes[0, 0], "front", False),
            (axes[0, 1], "iso", True),
            (axes[1, 0], "top", False),
            (axes[1, 1], "side", False),
        ]
        for ax, preset_key, show_c in layout:
            yaw, pitch, label = VIEW_PRESETS[preset_key]
            render_view(ax, model, yaw, pitch, label, highlight_nodes, show_callouts=show_c)
        title = model.get("title") or "DSL Schematic Wireframe"
        dx = (model.get("bounds") or {}).get("max", {}).get("x", 0) - (model.get("bounds") or {}).get("min", {}).get("x", 0)
        dy = (model.get("bounds") or {}).get("max", {}).get("y", 0) - (model.get("bounds") or {}).get("min", {}).get("y", 0)
        dz = (model.get("bounds") or {}).get("max", {}).get("z", 0) - (model.get("bounds") or {}).get("min", {}).get("z", 0)
        meta = f"{title}  |  {model.get('memberCount', 0)} 构件  |  {dx:.0f}x{dy:.0f}x{dz:.0f} mm"
        if highlight_param:
            meta += f"  |  高亮: {highlight_param}"
        fig.suptitle(meta, fontsize=10, color=TITLE_COLOR, y=0.985)
        plt.tight_layout(rect=[0.0, 0.0, 1.0, 0.96])
    else:
        preset_key = view if view in VIEW_PRESETS else "iso"
        yaw, pitch, label = VIEW_PRESETS[preset_key]
        fig, ax = plt.subplots(1, 1, figsize=(fig_w, fig_h), dpi=dpi)
        fig.patch.set_facecolor(BG_COLOR)
        render_view(ax, model, yaw, pitch, label, highlight_nodes, show_callouts=True)
        title = model.get("title") or "DSL Schematic Wireframe"
        if highlight_param:
            title = f"{title} [高亮: {highlight_param}]"
        ax.set_title(title, fontsize=10, color=TITLE_COLOR, pad=8)
        plt.tight_layout()

    out_dir = os.path.dirname(os.path.abspath(output_png))
    if out_dir and not os.path.exists(out_dir):
        os.makedirs(out_dir, exist_ok=True)
    fig.savefig(output_png, dpi=dpi, facecolor=BG_COLOR)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description="将 WireframeModel JSON 离线渲染为 PNG 示意图（无 GUI 依赖）。")
    parser.add_argument("--input", "-i", required=True, help="输入线框 JSON 文件路径")
    parser.add_argument("--output", "-o", required=True, help="输出 PNG 文件路径")
    parser.add_argument("--view", "-v", default="iso", choices=["iso", "front", "side", "top", "quad"], help="视图模式（默认 iso，可选 quad 四视图）")
    parser.add_argument("--width", type=int, default=1000, help="输出图像宽度像素（默认 1000）")
    parser.add_argument("--height", type=int, default=750, help="输出图像高度像素（默认 750）")
    parser.add_argument("--highlight-param", default=None, help="可选：高亮指定参数名关联的节点与标注")
    args = parser.parse_args()

    render_wireframe_to_png(args.input, args.output, args.view, args.width, args.height, args.highlight_param)
    print(f"Rendered wireframe PNG -> {args.output}")


if __name__ == "__main__":
    main()
