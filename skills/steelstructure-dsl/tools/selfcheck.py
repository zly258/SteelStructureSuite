#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""SteelStructureSuite DSL Skills 严格自检与自动修复工具。

用途：
  1. 校验 Skills 资源一致性（能力清单版本/计数、目录、Markdown 相对链接、JSON Schema）。
  2. 严格校验技能示例、dsl/ 案例库与 .parameters.json 参数配方：JSON 重复键、
     Schema、建模静态规则、显式轮廓自交、向量容差、截面/螺栓目录、配方指纹与绑定。
  3. `--fix` 自动修复可安全修复项：sourceSha256、LinearSteelMember 截面迁移、
     SteelPlate 缺失模式、缺失中文元数据、结构未知字段 name/role、向量舍入归一化、
     example 弱化策略等。
  4. `--geometry` 额外调用 workbench（Manifold）对工作台可支持的 DSL 做真实重建校验。

用法：
  python skills/steelstructure-dsl/tools/selfcheck.py
  python skills/steelstructure-dsl/tools/selfcheck.py --fix
  python skills/steelstructure-dsl/tools/selfcheck.py --scope dsl --geometry
"""
from __future__ import annotations

import argparse
import difflib
import hashlib
import json
import math
import os
import re
import sys
from pathlib import Path

try:
    from jsonschema import Draft202012Validator
except Exception:  # pragma: no cover
    Draft202012Validator = None

FAIL = "FAIL"
WARN = "WARN"
INFO = "INFO"

EXPLICIT_TYPES = {
    "ProfileExtrusion": "profileExtrusion",
    "ProfileRevolution": "profileRevolution",
    "SphericalJoint": "sphericalJoint",
    "SphericalCap": "sphericalCap",
    "EllipsoidalHead": "ellipsoidalHead",
    "WeldedGratingPanel": "weldedGratingPanel",
    "CircularTubePath": "circularTubePath",
    "ClippedSteelStock": "clippedSteelStock",
}
STRUCTURE_KEYS = {
    "id", "tag", "structureType", "placement", "geometry", "sections", "material",
    "decomposeToMembers", "options", "engineering", "trimToHost", "hostConstraint",
    "pattern", *EXPLICIT_TYPES.values(),
}
PLACEMENT_KEYS = {"mode", "origin", "gridId", "xAxis", "yAxis", "level", "levelLabel", "offset", "rotationDeg"}
GEOMETRY_KEYS = {
    "span", "length", "height", "subHeight", "bayCount", "wallThicknessMm",
    "diameterMm", "plateThicknessMm",
}
SECTION_KEYS = {"columnSection", "beamSection", "braceSection", "customSection"}


class Issue:
    __slots__ = ("path", "code", "severity", "message")

    def __init__(self, path, code, severity, message):
        self.path = str(path)
        self.code = code
        self.severity = severity
        self.message = message

    def __str__(self):
        return f"[{self.severity}] {self.code} {self.path}: {self.message}"


class Reporter:
    def __init__(self):
        self.issues: list[Issue] = []
        self.fixed: list[Issue] = []

    def fail(self, path, code, message):
        self.issues.append(Issue(path, code, FAIL, message))

    def warn(self, path, code, message):
        self.issues.append(Issue(path, code, WARN, message))

    def info(self, path, code, message):
        self.issues.append(Issue(path, code, INFO, message))

    def fix(self, path, code, message):
        self.fixed.append(Issue(path, code, INFO, message))

    def has_fail(self):
        return any(i.severity == FAIL for i in self.issues)


class DuplicateKeyError(ValueError):
    pass


def _pairs_unique(pairs):
    out = {}
    for k, v in pairs:
        if k in out:
            raise DuplicateKeyError(f"JSON 键重复：{k}")
        out[k] = v
    return out


def _reject_constant(value):
    raise ValueError(f"DSL 不允许非有限数值 {value}")


def load_json(path: Path):
    raw = path.read_bytes()
    text = raw.decode("utf-8-sig")
    data = json.loads(text, object_pairs_hook=_pairs_unique, parse_constant=_reject_constant)
    return data, raw


def dump_json_preserve44(path: Path, data, original_raw: bytes):
    """写回修复后的 JSON；保持 2 空格缩进和 UTF-8 无 BOM 规范输出。"""
    text = json.dumps(data, ensure_ascii=False, indent=2) + "\n"
    if original_raw.startswith(b"\xef\xbb\xbf"):
        text = "\ufeff" + text
    path.write_text(text, encoding="utf-8")


def finite(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


def get_version(repo: Path):
    csproj = repo / "SteelStructureSuite" / "SteelStructureSuite.csproj"
    if not csproj.exists():
        return None
    m = re.search(r"<Version>\s*([^<]+?)\s*</Version>", csproj.read_text(encoding="utf-8-sig"))
    return m.group(1) if m else None


# ---------------------------------------------------------------------------
# 向量与轮廓数学（与 DslVectorMath / DslExplicitContour 容差口径保持一致）
# ---------------------------------------------------------------------------
def normalize_unit(vec, path, reporter: Reporter, fix: bool):
    if not isinstance(vec, list) or len(vec) != 3 or not all(finite(v) and abs(v) <= 1e6 for v in vec):
        reporter.fail(path, "VEC-001", "须为 3 个有限数值组成的方向向量")
        return False
    length = math.sqrt(sum(v * v for v in vec))
    if length < 1e-6:
        reporter.fail(path, "VEC-002", f"零向量或模长过小（{length:.3g}），无法归一化")
        return False
    if abs(length - 1.0) > 1e-2:
        reporter.fail(path, "VEC-003", f"单位向量模长偏差过大（当前 {length:.6f}，允许 ±1e-2）")
        return False
    if abs(length - 1.0) > 1e-9:
        if fix:
            for i in range(3):
                vec[i] = vec[i] / length
            reporter.fix(path, "VEC-NORMALIZE", f"模长 {length:.9f} 舍入偏差已自动归一化")
        else:
            reporter.warn(path, "VEC-ROUNDING", f"模长 {length:.9f} 存在舍入偏差（--fix 可自动归一化）")
    return True


def orthonormalize(u, v, upath, vpath, reporter: Reporter, fix: bool):
    ok = normalize_unit(u, upath, reporter, fix) and normalize_unit(v, vpath, reporter, fix)
    if not ok:
        return False
    dot = sum(u[i] * v[i] for i in range(3))
    if abs(dot) > 0.99:
        reporter.fail(vpath, "VEC-COLLINEAR", f"与 {upath} 接近共线（|点积|={abs(dot):.6f} > 0.99）")
        return False
    if abs(dot) > 1e-9:
        if fix:
            for i in range(3):
                v[i] = v[i] - dot * u[i]
            length = math.sqrt(sum(x * x for x in v))
            for i in range(3):
                v[i] = v[i] / length
            reporter.fix(vpath, "VEC-ORTHO", f"与 {upath} 点积 {dot:.9f} 舍入偏差已按 Gram-Schmidt 正交化")
        else:
            reporter.warn(vpath, "VEC-ORTHO", f"与 {upath} 点积 {dot:.9f} 未严格正交（--fix 可自动正交化）")
    return True


def orient(a, b, c):
    return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])


def on_segment(a, b, p):
    return (abs(orient(a, b, p)) <= 1e-8
            and min(a[0], b[0]) - 1e-8 <= p[0] <= max(a[0], b[0]) + 1e-8
            and min(a[1], b[1]) - 1e-8 <= p[1] <= max(a[1], b[1]) + 1e-8)


def point_on_polygon(poly, pt):
    inside = False
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        if on_segment(a, b, pt):
            return True
        if (a[1] > pt[1]) != (b[1] > pt[1]):
            x = a[0] + (b[0] - a[0]) * (pt[1] - a[1]) / (b[1] - a[1])
            if x > pt[0]:
                inside = not inside
    return inside


def point_segment_distance(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    den = dx * dx + dy * dy
    if den <= 0:
        return math.hypot(p[0] - a[0], p[1] - a[1])
    t = max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / den))
    return math.hypot(p[0] - (a[0] + t * dx), p[1] - (a[1] + t * dy))


def check_simple_polygon(points, path, reporter: Reporter, label="profile"):
    n = len(points)
    if n < 3:
        reporter.fail(path, "CONTOUR-001", f"{label} 轮廓至少需要 3 个顶点")
        return False
    for i, p in enumerate(points):
        if not (isinstance(p, list) and len(p) == 2 and all(finite(x) for x in p)):
            reporter.fail(path, "CONTOUR-002", f"{label} 顶点[{i}] 非法")
            return False
    for i in range(n):
        a, b = points[i], points[(i + 1) % n]
        if math.hypot(b[0] - a[0], b[1] - a[1]) < 1e-8:
            reporter.fail(path, "CONTOUR-003", f"{label} 顶点[{i}] 与下一顶点重复")
            return False
        for j in range(i + 1, n):
            if math.hypot(a[0] - points[j][0], a[1] - points[j][1]) < 1e-8:
                reporter.fail(path, "CONTOUR-003", f"{label} 顶点重复：{points[j]}")
                return False
    for i in range(n):
        a, b = points[i], points[(i + 1) % n]
        for j in range(i + 1, n):
            if j == i + 1 or (i == 0 and j == n - 1):
                continue
            c, d = points[j], points[(j + 1) % n]
            o1, o2 = orient(a, b, c), orient(a, b, d)
            o3, o4 = orient(c, d, a), orient(c, d, b)
            if (o1 * o2 < 0 and o3 * o4 < 0) or on_segment(a, b, c) or on_segment(a, b, d) \
                    or on_segment(c, d, a) or on_segment(c, d, b):
                reporter.fail(path, "CONTOUR-SELF-INTERSECT",
                              f"{label} 轮廓自交或相切：边 {i}({a}->{b}) 与边 {j}({c}->{d})")
                return False
    area = 0.0
    for i in range(n):
        a, b = points[i], points[(i + 1) % n]
        area += a[0] * b[1] - b[0] * a[1]
    if abs(area) * 0.5 < 1e-8:
        reporter.fail(path, "CONTOUR-004", f"{label} 净面积为零")
        return False
    return True


def parse_plate_polygon(contour: str):
    """解析简单 Polygon 轮廓（不含圆弧/孔后缀）；不可解析返回 None。"""
    if not isinstance(contour, str) or not contour or contour.startswith("B90:") or "A:" in contour:
        return None
    head = contour.split("|", 1)[0]
    pts = []
    for part in head.split(";"):
        part = part.strip()
        if not part:
            continue
        xy = part.split(",")
        if len(xy) != 2:
            return None
        try:
            pts.append([float(xy[0]), float(xy[1])])
        except ValueError:
            return None
    return pts if len(pts) >= 3 else None


# ---------------------------------------------------------------------------
# DSL 静态校验与修复
# ---------------------------------------------------------------------------
def check_validation_policy(doc, path, reporter: Reporter, fix: bool):
    p = doc.get("validationPolicy")
    if p is None:
        return
    if not isinstance(p, dict):
        reporter.fail(path, "POLICY-001", "validationPolicy 必须为对象")
        return
    changed = False
    if "mode" in p and p["mode"] != "strict":
        if fix:
            p["mode"] = "strict"
            changed = True
            reporter.fix(path, "POLICY-FIX", "validationPolicy.mode 已恢复为 strict")
        else:
            reporter.fail(path, "POLICY-002", f"validationPolicy.mode={p['mode']!r} 弱化门禁（仅允许 strict）")
    if p.get("allowSectionFallback") is True:
        if fix:
            p["allowSectionFallback"] = False
            changed = True
            reporter.fix(path, "POLICY-FIX", "validationPolicy.allowSectionFallback 已恢复为 false")
        else:
            reporter.fail(path, "POLICY-003", "validationPolicy.allowSectionFallback=true 弱化截面校验")
    if p.get("enforceConstructionBounds") is False:
        if fix:
            p["enforceConstructionBounds"] = True
            changed = True
            reporter.fix(path, "POLICY-FIX", "validationPolicy.enforceConstructionBounds 已恢复为 true")
        else:
            reporter.fail(path, "POLICY-004", "validationPolicy.enforceConstructionBounds=false 弱化边界检查")
    return changed


def check_metadata(doc, path, reporter: Reporter, fix: bool, stem: str):
    md = doc.get("metadata")
    changed = False
    if not isinstance(md, dict):
        md = {}
        doc["metadata"] = md
        changed = True
    title = None
    for key in ("displayName", "name", "title"):
        if isinstance(md.get(key), str) and md[key].strip():
            title = md[key].strip()
            break
    if not title:
        title = stem.replace("_", " ").strip() or "未命名DSL"
    missing = []
    if not isinstance(md.get("projectName"), str) or not md["projectName"].strip():
        missing.append("projectName")
    if not isinstance(md.get("displayName"), str) or not md["displayName"].strip():
        missing.append("displayName")
    if missing:
        if fix:
            for k in missing:
                md[k] = title
            changed = True
            reporter.fix(path, "META-FIX", "补齐 metadata." + "/".join(missing))
        else:
            reporter.warn(path, "META-MISSING", "缺少 metadata." + "/".join(missing) + "（--fix 可补齐）")
    return changed


def normalize_explicit_vectors(node, path, reporter: Reporter, fix: bool):
    changed = False
    t = node.get("structureType")
    p = node.get("profileExtrusion")
    if isinstance(p, dict):
        before = json.dumps([p.get("axisX"), p.get("axisY"), p.get("direction")], sort_keys=True)
        if orthonormalize(p.get("axisX"), p.get("axisY"),
                          path + ".profileExtrusion.axisX", path + ".profileExtrusion.axisY", reporter, fix):
            normalize_unit(p.get("direction"), path + ".profileExtrusion.direction", reporter, fix)
        for i, cp in enumerate(p.get("clipPlanes") or []):
            if isinstance(cp, dict):
                normalize_unit(cp.get("normal"), f"{path}.profileExtrusion.clipPlanes[{i}].normal", reporter, fix)
        for i, bore in enumerate(p.get("transverseBores") or []):
            if isinstance(bore, dict):
                normalize_unit(bore.get("axis"), f"{path}.profileExtrusion.transverseBores[{i}].axis", reporter, fix)
        after = json.dumps([p.get("axisX"), p.get("axisY"), p.get("direction")], sort_keys=True)
        changed = changed or before != after
    r = node.get("profileRevolution")
    if isinstance(r, dict):
        before = json.dumps([r.get("axis"), r.get("radialDirection")], sort_keys=True)
        orthonormalize(r.get("axis"), r.get("radialDirection"),
                       path + ".profileRevolution.axis", path + ".profileRevolution.radialDirection", reporter, fix)
        after = json.dumps([r.get("axis"), r.get("radialDirection")], sort_keys=True)
        changed = changed or before != after
    for key, field in (("sphericalCap", "axis"), ("ellipsoidalHead", "axis")):
        spec = node.get(key)
        if isinstance(spec, dict) and "axis" in spec:
            before = json.dumps(spec.get(field))
            normalize_unit(spec.get(field), f"{path}.{key}.{field}", reporter, fix)
            changed = changed or before != json.dumps(spec.get(field))
    sj = node.get("sphericalJoint")
    if isinstance(sj, dict) and "boreAxis" in sj:
        before = json.dumps(sj.get("boreAxis"))
        normalize_unit(sj.get("boreAxis"), path + ".sphericalJoint.boreAxis", reporter, fix)
        changed = changed or before != json.dumps(sj.get("boreAxis"))
    tp = node.get("circularTubePath")
    if isinstance(tp, dict):
        before = json.dumps([tp.get("axisX"), tp.get("axisY")], sort_keys=True)
        orthonormalize(tp.get("axisX"), tp.get("axisY"),
                       path + ".circularTubePath.axisX", path + ".circularTubePath.axisY", reporter, fix)
        changed = changed or before != json.dumps([tp.get("axisX"), tp.get("axisY")], sort_keys=True)
    pat = node.get("pattern")
    if isinstance(pat, dict):
        for f in ("axis", "direction", "planeNormal"):
            if f in pat:
                before = json.dumps(pat.get(f))
                normalize_unit(pat.get(f), f"{path}.pattern.{f}", reporter, fix)
                changed = changed or before != json.dumps(pat.get(f))
    return changed


def check_profile_extrusion(node, path, reporter: Reporter):
    p = node.get("profileExtrusion")
    if not isinstance(p, dict):
        reporter.fail(path, "PE-001", "缺少 profileExtrusion 对象")
        return
    profile = p.get("profile")
    if not isinstance(profile, list):
        reporter.fail(path, "PE-002", "profileExtrusion.profile 必须为顶点数组")
        return
    if not check_simple_polygon(profile, path, reporter, "profileExtrusion.profile"):
        return
    length = p.get("lengthMm")
    if not finite(length) or length <= 0 or length > 1e6:
        reporter.fail(path, "PE-003", "profileExtrusion.lengthMm 必须为 (0, 1e6] 有限数值")
    if not isinstance(p.get("role"), str) or not p.get("role", "").strip():
        reporter.fail(path, "PE-004", "profileExtrusion.role 必填")
    if not isinstance(node.get("material"), str) or not node.get("material", "").strip():
        reporter.fail(path, "PE-005", "显式几何构件 material 必填")
    holes = p.get("holes") or []
    if not isinstance(holes, list):
        reporter.fail(path, "PE-006", "holes 必须为数组")
    else:
        for i, h in enumerate(holes):
            if not isinstance(h, list) or len(h) != 3 or not all(finite(x) for x in h) or h[2] <= 0:
                reporter.fail(path, "PE-007", f"holes[{i}] 须为 [x,y,diameter] 且直径 > 0")
                continue
            center = [h[0], h[1]]
            radius = h[2] / 2.0
            if not point_on_polygon(profile, center):
                reporter.fail(path, "PE-008", f"holes[{i}] 圆心位于轮廓外")
            min_d = min(point_segment_distance(center, profile[k], profile[(k + 1) % len(profile)])
                        for k in range(len(profile)))
            if min_d <= radius + 0.005:
                reporter.fail(path, "PE-009", f"holes[{i}] 与轮廓相切或越界（净距 {min_d:.4f} <= 半径 {radius:.4f}）")
    # 方向与右手系
    x, y, d = p.get("axisX"), p.get("axisY"), p.get("direction")
    if all(isinstance(v, list) and len(v) == 3 for v in (x, y, d)):
        z = [x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0]]
        normal = sum(z[i] * d[i] for i in range(3))
        if normal <= 1e-8:
            reporter.fail(path, "PE-010", "挤出方向必须指向轮廓平面正侧（右手系法向同向）")


def check_native_structure(node, path, reporter: Reporter, fix: bool, catalog_sections):
    changed = False
    stype = node.get("structureType")
    extra = set(node.keys()) - STRUCTURE_KEYS
    if "name" in extra or "role" in extra or extra:
        for key in ("name", "role"):
            if key in node:
                if fix:
                    val = node.pop(key)
                    if key == "name" and not node.get("tag") and isinstance(val, str) and val.strip():
                        node["tag"] = val.strip()
                    changed = True
                    reporter.fix(path, "STRUCT-KEY-FIX", f"移除未知字段 {key}")
                else:
                    reporter.fail(path, "STRUCT-KEY", f"structure 存在未知字段：{key}（--fix 可清理）")
        rest = set(node.keys()) - STRUCTURE_KEYS
        if rest:
            reporter.fail(path, "STRUCT-KEY", f"structure 存在未知字段：{', '.join(sorted(rest))}")
    placement = node.get("placement")
    if not isinstance(placement, dict):
        reporter.fail(path, "PLACE-001", "缺少 placement")
    else:
        for k in set(placement.keys()) - PLACEMENT_KEYS:
            reporter.fail(path, "PLACE-002", f"placement 未知字段：{k}")
        origin = placement.get("origin")
        if not (isinstance(origin, list) and len(origin) == 3 and all(finite(v) and abs(v) <= 1e8 for v in origin)):
            reporter.fail(path, "PLACE-003", "placement.origin 必须为 3 个有限数值")
        if "rotationDeg" in placement and (not finite(placement["rotationDeg"]) or abs(placement["rotationDeg"]) > 360000):
            reporter.fail(path, "PLACE-004", "placement.rotationDeg 无效")

    if stype in EXPLICIT_TYPES:
        key = EXPLICIT_TYPES[stype]
        if not isinstance(node.get(key), dict):
            reporter.fail(path, "EXPLICIT-001", f"{stype} 必须提供 {key} 对象")
        for bad in ("geometry", "sections", "options", "engineering"):
            if node.get(bad) is not None:
                reporter.fail(path, "EXPLICIT-002", f"{stype} 不允许混用 {bad}")
        for other, other_key in EXPLICIT_TYPES.items():
            if other != stype and node.get(other_key) is not None:
                reporter.fail(path, "EXPLICIT-002", f"{stype} 不允许混用 {other_key}")
        if stype == "ProfileExtrusion":
            check_profile_extrusion(node, path, reporter)
        return changed

    geometry = node.get("geometry") or {}
    if not isinstance(geometry, dict):
        reporter.fail(path, "GEOM-001", "geometry 必须为对象")
        geometry = {}
    else:
        for k in set(geometry.keys()) - GEOMETRY_KEYS:
            reporter.fail(path, "GEOM-002", f"geometry 未知字段：{k}")
    sections = node.get("sections") or {}
    if not isinstance(sections, dict):
        reporter.fail(path, "SEC-001", "sections 必须为对象")
        sections = {}
    else:
        for k in set(sections.keys()) - SECTION_KEYS:
            reporter.fail(path, "SEC-002", f"sections 未知字段：{k}")
    options = node.get("options") or {}
    if not isinstance(options, dict):
        reporter.fail(path, "OPT-001", "options 必须为对象")
        options = {}

    if stype in ("LinearSteelMember", "SteelColumn"):
        col = sections.get("columnSection")
        if not col and (sections.get("beamSection") or sections.get("braceSection")):
            migrated = sections.get("beamSection") or sections.get("braceSection")
            if fix:
                sections["columnSection"] = migrated
                sections.pop("beamSection", None)
                sections.pop("braceSection", None)
                node["sections"] = sections
                changed = True
                reporter.fix(path, "SEC-MIGRATE-FIX", f"{stype} 截面已迁移到 sections.columnSection={migrated}")
                col = migrated
            else:
                reporter.fail(path, "SEC-MIGRATE",
                              f"{stype} 必须使用 sections.columnSection（当前误写为 beamSection/braceSection，--fix 可迁移）")
        if not isinstance(col, str) or not col.strip():
            reporter.fail(path, "SEC-REQUIRED", f"{stype} 必须提供 sections.columnSection")
        elif catalog_sections and col not in catalog_sections:
            close = difflib.get_close_matches(col, sorted(catalog_sections), n=3, cutoff=0.5)
            hint = f"；相近可用截面：{', '.join(close)}" if close else ""
            reporter.fail(path, "SEC-CATALOG",
                          f"截面 {col} 不在 catalog-sections.compact.json 中{hint}；"
                          "必须使用真实目录代号，禁止用相近规格或默认截面替代")
        if stype == "LinearSteelMember":
            span = geometry.get("span")
            if not finite(span) or span < 50 or span > 1e6:
                reporter.fail(path, "GEOM-SPAN", "LinearSteelMember geometry.span 必须为 50~1000000 mm")
        else:
            h = geometry.get("height")
            if not finite(h) or h <= 0 or h > 1e6:
                reporter.fail(path, "GEOM-HEIGHT", "SteelColumn geometry.height 必须为 (0, 1e6] mm")

    if stype == "SteelPlate":
        mode = options.get("plateShapeMode")
        orient = options.get("plateOrientation")
        contour = options.get("plateContourSerialized")
        if not mode or not orient:
            inferred_mode = mode
            inferred_orient = orient
            if not inferred_mode:
                if isinstance(contour, str) and contour.startswith("B90:"):
                    inferred_mode = "PathExtruded"
                elif isinstance(contour, str) and contour:
                    inferred_mode = "Polygon"
                else:
                    inferred_mode = "Rectangle"
            if not inferred_orient:
                inferred_orient = "Vertical" if (isinstance(contour, str) and (contour.startswith("B90:") or "XZ:" in contour)) else "Horizontal"
            if fix:
                options["plateShapeMode"] = inferred_mode
                options["plateOrientation"] = inferred_orient
                node["options"] = options
                changed = True
                reporter.fix(path, "PLATE-FIX",
                             f"补齐 options.plateShapeMode={inferred_mode}, plateOrientation={inferred_orient}")
                mode, orient = inferred_mode, inferred_orient
            else:
                reporter.fail(path, "PLATE-MODE",
                              "SteelPlate 必须显式指定 options.plateShapeMode / plateOrientation（--fix 可补齐）")
        if mode not in ("Rectangle", "Polygon", "PathExtruded", "TriangularWeir", "RectangularTrough", "ConicalSludgeHopper"):
            reporter.fail(path, "PLATE-MODE", f"无效 plateShapeMode：{mode}")
        if orient is not None and orient not in ("Horizontal", "Vertical"):
            reporter.fail(path, "PLATE-ORIENT", f"无效 plateOrientation：{orient}")
        thick = geometry.get("plateThicknessMm")
        if not finite(thick) or thick < 2:
            reporter.fail(path, "PLATE-THICK", "SteelPlate plateThicknessMm 必须 >= 2 mm")
        if mode == "Rectangle":
            span = geometry.get("span")
            width = geometry.get("height") if orient == "Vertical" else geometry.get("length")
            if not finite(span) or span < 10 or not finite(width) or width < 10:
                reporter.fail(path, "PLATE-SIZE", "矩形钢板平面尺寸必须 >= 10 mm")
        if mode == "Polygon" and isinstance(contour, str):
            pts = parse_plate_polygon(contour)
            if pts is not None:
                check_simple_polygon(pts, path, reporter, "plateContourSerialized")
    return changed


def check_dsl_file(path: Path, repo: Path, schema_validator, catalog_sections, catalog_bolts,
                   capability_structs, capability_conns, fix: bool, reporter: Reporter):
    rel = path.relative_to(repo) if path.is_relative_to(repo) else path
    try:
        doc, raw = load_json(path)
    except DuplicateKeyError as ex:
        reporter.fail(rel, "JSON-DUP-KEY", str(ex))
        return
    except Exception as ex:
        reporter.fail(rel, "JSON-PARSE", f"JSON 解析失败：{ex}")
        return
    if not isinstance(doc, dict):
        reporter.fail(rel, "DSL-ROOT", "顶层必须为 JSON 对象")
        return
    changed = False
    if fix:
        changed |= bool(check_validation_policy(doc, rel, reporter, fix))
        changed |= check_metadata(doc, rel, reporter, fix, path.name[:-len(".dsl.json")])
    else:
        check_validation_policy(doc, rel, reporter, fix)
        check_metadata(doc, rel, reporter, fix, path.name[:-len(".dsl.json")])

    if schema_validator is not None:
        for err in sorted(schema_validator.iter_errors(doc), key=lambda e: list(e.absolute_path)):
            loc = "$" + "".join(f"[{p}]" for p in err.absolute_path)
            reporter.fail(rel, "JSON-SCHEMA", f"{loc}: {err.message}")
    if doc.get("dslVersion") != "1.0.0":
        reporter.fail(rel, "DSL-VERSION", f"dslVersion 必须为 1.0.0（当前 {doc.get('dslVersion')!r}）")
    units = (doc.get("metadata") or {}).get("units")
    if units is not None:
        if not isinstance(units, dict):
            reporter.fail(rel, "UNIT-001", "metadata.units 必须为对象")
        else:
            for k, expected in (("length", "mm"), ("angle", "deg"), ("force", "kN"), ("moment", "kN*m")):
                if k in units and units[k] != expected:
                    reporter.fail(rel, "UNIT-002", f"metadata.units.{k} 必须为 {expected}")

    all_ids = {}
    grid_ids = set()
    struct_ids = set()
    for i, g in enumerate(doc.get("axisGrids") or []):
        if isinstance(g, dict) and isinstance(g.get("id"), str):
            gid = g["id"].strip()
            if gid in all_ids:
                reporter.fail(rel, "ID-DUP", f"axisGrids[{i}].id 重复：{gid}")
            all_ids[gid] = f"axisGrids[{i}]"
            grid_ids.add(gid)
    for i, gm in enumerate(doc.get("gridModelings") or []):
        if isinstance(gm, dict):
            gid = (gm.get("id") or "").strip()
            if not gid:
                reporter.fail(rel, "ID-MISSING", f"gridModelings[{i}] 缺少 id")
            elif gid in all_ids:
                reporter.fail(rel, "ID-DUP", f"gridModelings[{i}].id 重复：{gid}")
            else:
                all_ids[gid] = f"gridModelings[{i}]"
            ref = (gm.get("gridId") or "").strip()
            if ref and ref not in grid_ids:
                reporter.fail(rel, "REF-GRID", f"gridModelings[{i}] 引用不存在 gridId：{ref}")

    structures = doc.get("structures") or []
    for i, st in enumerate(structures):
        if not isinstance(st, dict):
            reporter.fail(rel, "STRUCT-001", f"structures[{i}] 必须为对象")
            continue
        sid = st.get("id")
        spath = f"{rel} structures[{i}]{'(' + str(sid) + ')' if sid else ''}"
        if not isinstance(sid, str) or not sid.strip():
            reporter.fail(spath, "ID-MISSING", "structure 缺少 id")
        else:
            sid = sid.strip()
            if sid in all_ids:
                reporter.fail(spath, "ID-DUP", f"节点 id 重复：{sid}")
            all_ids[sid] = f"structures[{i}]"
            struct_ids.add(sid)
        stype = st.get("structureType")
        if stype not in EXPLICIT_TYPES and stype not in capability_structs:
            reporter.fail(spath, "STRUCT-TYPE", f"未登记或在能力清单中不存在的 structureType：{stype!r}")
        placement = st.get("placement")
        if isinstance(placement, dict):
            if str(placement.get("mode", "world")).lower() == "gridIntersection":
                gid = (placement.get("gridId") or "").strip()
                if gid and gid not in grid_ids:
                    reporter.fail(spath, "REF-GRID", f"placement.gridId 不存在：{gid}")
        if stype in EXPLICIT_TYPES:
            changed |= normalize_explicit_vectors(st, spath, reporter, fix)
            if stype == "ProfileExtrusion":
                check_profile_extrusion(st, spath, reporter)
            for bad in ("geometry", "sections", "options", "engineering"):
                if st.get(bad) is not None:
                    reporter.fail(spath, "EXPLICIT-002", f"{stype} 不允许混用 {bad}")
            for other, other_key in EXPLICIT_TYPES.items():
                if other != stype and st.get(other_key) is not None:
                    reporter.fail(spath, "EXPLICIT-002", f"{stype} 不允许混用 {other_key}")
            if not isinstance(st.get("material"), str) or not st.get("material", "").strip():
                reporter.fail(spath, "MATERIAL-REQUIRED", f"{stype} 必须提供 material")
            extra = set(st.keys()) - STRUCTURE_KEYS
            if extra:
                reporter.fail(spath, "STRUCT-KEY", f"structure 存在未知字段：{', '.join(sorted(extra))}")
            if stype == "ProfileExtrusion":
                continue
        else:
            changed |= check_native_structure(st, spath, reporter, fix, catalog_sections)

    check_hollow_split(structures, rel, reporter)

    for i, cn in enumerate(doc.get("connections") or []):
        if not isinstance(cn, dict):
            continue
        cid = (cn.get("id") or "").strip()
        cpath = f"{rel} connections[{i}]{'(' + cid + ')' if cid else ''}"
        if not cid:
            reporter.fail(cpath, "ID-MISSING", "connection 缺少 id")
        elif cid in all_ids:
            reporter.fail(cpath, "ID-DUP", f"节点 id 重复：{cid}")
        else:
            all_ids[cid] = f"connections[{i}]"
        ctype = cn.get("connectionType")
        if ctype not in capability_conns:
            reporter.fail(cpath, "CONN-TYPE", f"未登记或在能力清单中不存在的 connectionType：{ctype!r}")
        members = cn.get("members") or {}
        if isinstance(members, dict):
            for refkey in ("mainRef", "secondaryRef"):
                ref = (members.get(refkey) or "").strip()
                if ref and ref not in struct_ids:
                    reporter.fail(cpath, "REF-NODE", f"members.{refkey} 引用不存在构件 id：{ref}")
            for seckey in ("mainSection", "secondarySection"):
                sec = (members.get(seckey) or "").strip()
                if sec and catalog_sections and sec not in catalog_sections:
                    reporter.fail(cpath, "SEC-CATALOG", f"{seckey}={sec} 不在型钢目录中")
        detailing = cn.get("detailing") or {}
        if isinstance(detailing, dict):
            bolt = (detailing.get("boltDesignation") or "").strip()
            if bolt and catalog_bolts and bolt not in catalog_bolts:
                reporter.fail(cpath, "BOLT-CATALOG", f"boltDesignation={bolt} 不在螺栓目录中")

    for i, grp in enumerate(doc.get("assemblyGroups") or []):
        if not isinstance(grp, dict):
            continue
        gname = (grp.get("groupName") or "").strip()
        gpath = f"{rel} assemblyGroups[{i}]{'(' + gname + ')' if gname else ''}"
        if not gname:
            reporter.fail(gpath, "GROUP-001", "assemblyGroups 缺少 groupName")
        refs = grp.get("memberRefs")
        if not isinstance(refs, list) or not refs:
            reporter.fail(gpath, "GROUP-002", "assemblyGroups.memberRefs 不能为空")
        else:
            for j, ref in enumerate(refs):
                if not isinstance(ref, str) or ref.strip() not in struct_ids:
                    reporter.fail(gpath, "GROUP-REF", f"memberRefs[{j}] 引用不存在构件：{ref!r}")

    if changed and fix:
        dump_json_preserve44(path, doc, raw)
        reporter.fix(rel, "FILE-WRITE", "已写回修复后的 DSL")
    return doc


def check_hollow_split(structures, rel, reporter: Reporter):
    """检测空心方/矩管被拆成 A/B 两片 U 形 ProfileExtrusion 半管拼接的防呆规则。"""
    pairs = {}
    for i, st in enumerate(structures or []):
        if not isinstance(st, dict) or st.get("structureType") != "ProfileExtrusion":
            continue
        pe = st.get("profileExtrusion")
        if not isinstance(pe, dict):
            continue
        prof = pe.get("profile")
        if not isinstance(prof, list) or len(prof) < 6 or len(prof) > 12:
            continue
        raw_id = str(st.get("id") or "").strip()
        src_id = str(pe.get("sourceId") or "").strip()
        ident = src_id or raw_id
        m = re.match(r"^(.*?)[-_]([AB])$", ident)
        if not m:
            continue
        base, side = m.group(1), m.group(2)
        pl = st.get("placement") or {}
        origin = pl.get("origin") or [0, 0, 0]
        sig = (
            round(float(origin[0]) if finite(origin[0]) else 0.0, 2),
            round(float(origin[1]) if finite(origin[1]) else 0.0, 2),
            round(float(origin[2]) if finite(origin[2]) else 0.0, 2),
            round(float(pe.get("lengthMm") or 0.0), 2),
            tuple(round(float(x), 6) if finite(x) else 0.0 for x in (pe.get("direction") or [])),
            str(st.get("material") or ""),
            str(pe.get("role") or ""),
        )
        pairs.setdefault((base, sig), {})[side] = f"{raw_id or src_id}(structures[{i}])"
    for (base, _sig), sides in pairs.items():
        if "A" in sides and "B" in sides:
            reporter.fail(rel, "HOLLOW-SPLIT",
                          f"疑似空心方/矩管被拆成双 U 半管：{sides['A']} / {sides['B']}（{base}）；"
                          "禁止拆双 U 半管拼接，必须改用单实体带 holes 内孔或目录中精确标准型钢")


def check_recipe(path: Path, source_path: Path, repo: Path, fix: bool, reporter: Reporter):
    rel = path.relative_to(repo) if path.is_relative_to(repo) else path
    if not source_path.exists():
        reporter.fail(rel, "RECIPE-001", f"缺少源 DSL：{source_path.name}")
        return
    try:
        recipe, raw = load_json(path)
    except Exception as ex:
        reporter.fail(rel, "RECIPE-002", f"配方 JSON 解析失败：{ex}")
        return
    if not isinstance(recipe, dict):
        reporter.fail(rel, "RECIPE-003", "配方顶层必须为对象")
        return
    if recipe.get("version") not in (1, 2):
        reporter.fail(rel, "RECIPE-004", f"不支持的配方版本：{recipe.get('version')!r}")
    src_bytes = source_path.read_bytes()
    actual_sha = hashlib.sha256(src_bytes).hexdigest()
    if recipe.get("sourceSha256") != actual_sha:
        if fix:
            text = raw.decode("utf-8-sig")
            text = re.sub(r'("sourceSha256"\s*:\s*")[0-9a-fA-F]{64}(")',
                          lambda m: m.group(1) + actual_sha + m.group(2), text, count=1)
            if raw.startswith(b"\xef\xbb\xbf"):
                text = "\ufeff" + text
            path.write_text(text, encoding="utf-8")
            reporter.fix(rel, "RECIPE-SHA-FIX", "sourceSha256 已按源 DSL 重新计算")
        else:
            reporter.fail(rel, "RECIPE-SHA", "sourceSha256 与源 DSL 不一致（--fix 可刷新）")
    params = recipe.get("parameters")
    pnames = set()
    if not isinstance(params, list) or not params:
        reporter.fail(rel, "RECIPE-005", "parameters 必须为非空数组")
        params = []
    for i, p in enumerate(params):
        if not isinstance(p, dict):
            continue
        name = p.get("name")
        if not isinstance(name, str) or not name.strip():
            reporter.fail(rel, "RECIPE-PARAM", f"parameters[{i}] 缺少 name")
            continue
        if name in pnames:
            reporter.fail(rel, "RECIPE-PARAM", f"参数名重复：{name}")
        pnames.add(name)
        for meta in ("label", "description", "group", "order"):
            if p.get(meta) in (None, ""):
                reporter.warn(rel, "RECIPE-PARAM-META", f"参数 {name} 缺少中文元数据 {meta}")
    try:
        src_doc, _ = load_json(source_path)
        struct_ids = {s.get("id") for s in src_doc.get("structures", []) if isinstance(s, dict)}
        struct_ids |= {c.get("id") for c in src_doc.get("connections", []) if isinstance(c, dict)}
    except Exception:
        struct_ids = set()
        src_doc = {}
    for i, b in enumerate(recipe.get("bindings") or []):
        if not isinstance(b, dict):
            continue
        nid = b.get("nodeId")
        if nid not in struct_ids:
            reporter.fail(rel, "RECIPE-BIND-NODE", f"bindings[{i}] 引用不存在节点：{nid!r}")
        for term in b.get("terms") or []:
            if isinstance(term, dict) and term.get("parameter") not in pnames:
                reporter.fail(rel, "RECIPE-BIND-PARAM", f"bindings[{i}] 引用不存在参数：{term.get('parameter')!r}")
    for i, c in enumerate(recipe.get("contacts") or []):
        if isinstance(c, list):
            for nid in c:
                if nid not in struct_ids:
                    reporter.fail(rel, "RECIPE-CONTACT", f"contacts[{i}] 引用不存在节点：{nid!r}")
    for i, c in enumerate(recipe.get("constraints") or []):
        if isinstance(c, dict):
            for term in c.get("terms") or []:
                if isinstance(term, dict) and term.get("parameter") not in pnames:
                    reporter.fail(rel, "RECIPE-CONSTRAINT", f"constraints[{i}] 引用不存在参数：{term.get('parameter')!r}")
    # 若迁移过 LinearSteelMember 截面绑定，recipe 中仅可能出现 columnSection（无需改），
    # 但旧版可能写 beamSection/braceSection 目标路径，这里同步修正。
    if fix and isinstance(recipe.get("bindings"), list):
        changed = False
        for b in recipe["bindings"]:
            if isinstance(b, dict) and b.get("target") in ("beamSection", "braceSection", "sections.beamSection", "sections.braceSection"):
                parent = b.get("nodeId")
                node = next((s for s in src_doc.get("structures", [])
                             if isinstance(s, dict) and s.get("id") == parent), None)
                if node is not None and node.get("structureType") in ("LinearSteelMember", "SteelColumn"):
                    b["target"] = "columnSection"
                    changed = True
        if changed:
            dump_json_preserve44(path, recipe, raw)
            reporter.fix(rel, "RECIPE-BIND-FIX", "绑定目标已同步为 columnSection")


# ---------------------------------------------------------------------------
# Skills 资源自检
# ---------------------------------------------------------------------------
def check_resources(repo: Path, fix: bool, reporter: Reporter):
    skill_root = repo / "skills" / "steelstructure-dsl"
    res = skill_root / "resources"
    # Markdown 相对链接
    for md in [skill_root / "SKILL.md"] + sorted((skill_root / "references").glob("*.md")):
        if not md.exists():
            continue
        text = md.read_text(encoding="utf-8-sig")
        for m in re.finditer(r"\]\(([^)#]+)\)", text):
            ref = m.group(1).strip()
            if not ref or "://" in ref or ref.startswith("mailto:"):
                continue
            target = (md.parent / ref).resolve()
            if not target.exists():
                reporter.fail(md.relative_to(repo), "MD-LINK", f"相对链接目标不存在：{ref}")

    # 能力清单版本与计数
    version = get_version(repo)
    ci_path = res / "capability-index.json"
    try:
        ci, ci_raw = load_json(ci_path)
    except Exception as ex:
        reporter.fail(ci_path.relative_to(repo), "CAP-001", f"能力清单解析失败：{ex}")
        return
    if version and ci.get("suiteVersion") != version:
        if fix:
            text = ci_raw.decode("utf-8-sig")
            text2 = re.sub(r'("suiteVersion"\s*:\s*")[^"]+(")', lambda m: m.group(1) + version + m.group(2), text, count=1)
            if text2 != text:
                ci_path.write_text(("\ufeff" if ci_raw.startswith(b"\xef\xbb\xbf") else "") + text2, encoding="utf-8")
                reporter.fix(ci_path.relative_to(repo), "CAP-VERSION-FIX", f"suiteVersion 已同步为 {version}")
                ci = json.loads(text2)
        else:
            reporter.fail(ci_path.relative_to(repo), "CAP-VERSION",
                          f"suiteVersion={ci.get('suiteVersion')} 与 csproj Version={version} 不一致")
    entries = ci.get("entries") or []
    structs = [e for e in entries if e.get("kind") == "structure"]
    conns = [e for e in entries if e.get("kind") == "connection"]
    if ci.get("structureCount") != len(structs):
        reporter.fail(ci_path.relative_to(repo), "CAP-COUNT", f"structureCount={ci.get('structureCount')} 与 entries 实际 {len(structs)} 不一致")
    if ci.get("connectionCount") != len(conns):
        reporter.fail(ci_path.relative_to(repo), "CAP-COUNT", f"connectionCount={ci.get('connectionCount')} 与 entries 实际 {len(conns)} 不一致")
    enum_structs = {e.get("enumName") for e in structs}
    enum_conns = {e.get("enumName") for e in conns}
    geo_types = set(ci.get("geometryOnlyStructureTypes") or [])
    known_geo_types = set(EXPLICIT_TYPES.keys())
    if geo_types != known_geo_types:
        reporter.fail(ci_path.relative_to(repo), "CAP-GEO",
                      f"geometryOnlyStructureTypes 与显式几何类型集合不一致：清单={sorted(geo_types)}，检查器={sorted(known_geo_types)}")

    # Schema 自检
    schema_path = res / "dsl-v1.0.schema.json"
    try:
        schema = json.loads(schema_path.read_text(encoding="utf-8-sig"))
        Draft202012Validator.check_schema(schema)
        validator = Draft202012Validator(schema) if Draft202012Validator else None
    except Exception as ex:
        reporter.fail(schema_path.relative_to(repo), "SCHEMA-001", f"Schema 无效：{ex}")
        validator = None
    if Draft202012Validator is None:
        reporter.fail(schema_path.relative_to(repo), "SCHEMA-DEP", "缺少 jsonschema 依赖，无法执行严格 Schema 校验（pip install jsonschema）")
    wb_schema = repo / "workbench" / "workbench" / "resources" / "dsl-v1.0.schema.json"
    if wb_schema.exists() and schema_path.exists():
        try:
            wb_obj = json.loads(wb_schema.read_text(encoding="utf-8-sig"))
            sk_obj = json.loads(schema_path.read_text(encoding="utf-8-sig"))
            if wb_obj != sk_obj:
                reporter.warn(schema_path.relative_to(repo), "SCHEMA-PARITY", "Skills Schema 与 workbench/resources Schema 内容不一致（新增原语需同步离线工作台）")
        except Exception:
            reporter.warn(schema_path.relative_to(repo), "SCHEMA-PARITY", "无法比较 Skills Schema 与 workbench/resources Schema")

    # 型钢/螺栓目录
    catalog_sections = set()
    catalog_bolts = set()
    try:
        sec, _ = load_json(res / "catalog-sections.compact.json")
        groups = sec.get("groups") or []
        total = 0
        seen = set()
        for g in groups:
            ds = g.get("designations") or []
            total += len(ds)
            for n in ds:
                if n in seen:
                    reporter.fail("catalog-sections.compact.json", "CATALOG-DUP", f"型钢代号重复：{n}")
                seen.add(n)
        if sec.get("totalCount") != total:
            reporter.fail("catalog-sections.compact.json", "CATALOG-COUNT", f"totalCount={sec.get('totalCount')} 与实际 {total} 不一致")
        catalog_sections = seen
    except Exception as ex:
        reporter.fail(res / "catalog-sections.compact.json", "CATALOG-001", f"型钢目录解析失败：{ex}")
    try:
        bolts, _ = load_json(res / "catalog-bolts.compact.json")
        bl = bolts.get("bolts") or []
        designations = {b.get("designation") for b in bl if isinstance(b, dict)}
        if bolts.get("totalCount") != len(bl):
            reporter.fail("catalog-bolts.compact.json", "CATALOG-COUNT", f"totalCount={bolts.get('totalCount')} 与实际 {len(bl)} 不一致")
        if len(designations) != len(bl):
            reporter.fail("catalog-bolts.compact.json", "CATALOG-DUP", "螺栓规格存在重复")
        catalog_bolts = designations
    except Exception as ex:
        reporter.fail(res / "catalog-bolts.compact.json", "CATALOG-001", f"螺栓目录解析失败：{ex}")

    # 示例 DSL
    for ex in sorted(res.glob("example*.dsl.json")):
        check_dsl_file(ex, repo, validator, catalog_sections, catalog_bolts,
                       enum_structs, enum_conns, fix, reporter)

    # Schema 与能力清单一致性：结构类型枚举应覆盖能力清单
    if validator is not None and schema_path.exists():
        try:
            st_enum = set(schema["properties"]["structures"]["items"]["properties"]["structureType"]["enum"])
            expected = enum_structs | set(EXPLICIT_TYPES.keys())
            missing = expected - st_enum
            extra = st_enum - expected
            if missing:
                reporter.fail(schema_path.relative_to(repo), "SCHEMA-CAP", f"Schema 缺少能力清单结构类型：{sorted(missing)[:10]}")
            if extra:
                reporter.fail(schema_path.relative_to(repo), "SCHEMA-CAP", f"Schema 含能力清单外结构类型：{sorted(extra)[:10]}")
        except Exception:
            pass
    return validator, catalog_sections, catalog_bolts, enum_structs, enum_conns


def check_library(repo: Path, validator, catalog_sections, catalog_bolts, enum_structs, enum_conns,
                  fix: bool, reporter: Reporter):
    dsl_root = repo / "dsl"
    if not dsl_root.exists():
        return
    for path in sorted(dsl_root.rglob("*.dsl.json")):
        check_dsl_file(path, repo, validator, catalog_sections, catalog_bolts,
                       enum_structs, enum_conns, fix, reporter)
    for path in sorted(dsl_root.rglob("*.parameters.json")):
        source = path.with_name(path.name[:-len(".parameters.json")] + ".dsl.json")
        check_recipe(path, source, repo, fix, reporter)


def check_geometry_supported(repo: Path, paths, reporter: Reporter):
    wb = repo / "workbench"
    sys.path.insert(0, str(wb))
    try:
        from workbench import dsl as wb_dsl
    except Exception as ex:
        reporter.fail("workbench", "GEOM-IMPORT", f"无法导入工作台几何引擎：{ex}")
        return
    import warnings as _warnings
    for path in paths:
        rel = path.relative_to(repo) if path.is_relative_to(repo) else path
        try:
            result = wb_dsl.build_file(str(path))
            if result is None:
                reporter.fail(rel, "GEOM-BUILD", "工作台重建未返回几何结果")
        except NotImplementedError as ex:
            reporter.info(rel, "GEOM-SKIP", f"工作台不支持该 DSL 特性，跳过离线重建：{ex}")
        except Exception as ex:
            reporter.fail(rel, "GEOM-BUILD", f"工作台重建失败：{type(ex).__name__}: {ex}")


def main(argv=None):
    parser = argparse.ArgumentParser(description="SteelStructureSuite DSL Skills 严格自检与修复")
    parser.add_argument("--root", default="", help="仓库根目录（默认自动定位）")
    parser.add_argument("--scope", choices=("all", "skills", "dsl", "examples"), default="all")
    parser.add_argument("--fix", action="store_true", help="自动修复可安全修复项")
    parser.add_argument("--geometry", action="store_true", help="额外调用 workbench 执行 Manifold 重建校验")
    parser.add_argument("--json-report", default="", help="输出 JSON 报告路径")
    args = parser.parse_args(argv)

    if args.root:
        repo = Path(args.root).resolve()
    else:
        repo = Path(__file__).resolve().parents[3]

    reporter = Reporter()
    validator = None
    catalog_sections = set()
    catalog_bolts = set()
    enum_structs = set()
    enum_conns = set()
    if args.scope in ("all", "skills", "examples"):
        result = check_resources(repo, args.fix, reporter)
        if result:
            validator, catalog_sections, catalog_bolts, enum_structs, enum_conns = result
    if args.scope in ("all", "dsl", "examples") and not catalog_sections:
        # 仅运行 dsl scope 时也加载目录与能力清单用于校验
        validator, catalog_sections, catalog_bolts, enum_structs, enum_conns = check_resources(repo, False, Reporter())
    if args.scope in ("all", "dsl"):
        check_library(repo, validator, catalog_sections, catalog_bolts, enum_structs, enum_conns, args.fix, reporter)

    if args.geometry:
        targets = []
        if args.scope in ("all", "examples"):
            targets += sorted((repo / "skills" / "steelstructure-dsl" / "resources").glob("example*.dsl.json"))
        if args.scope in ("all", "dsl"):
            targets += sorted((repo / "dsl").rglob("*.dsl.json"))
        check_geometry_supported(repo, targets, reporter)

    if args.fix and reporter.fixed:
        print(f"已自动修复 {len(reporter.fixed)} 项：")
        for item in reporter.fixed:
            print("  " + str(item))
    fails = [i for i in reporter.issues if i.severity == FAIL]
    warns = [i for i in reporter.issues if i.severity == WARN]
    infos = [i for i in reporter.issues if i.severity == INFO]
    for item in fails + warns + infos:
        print(str(item))
    if args.json_report:
        payload = {
            "ok": not fails,
            "fixedCount": len(reporter.fixed),
            "failCount": len(fails),
            "warnCount": len(warns),
            "infoCount": len(infos),
            "fixed": [str(i) for i in reporter.fixed],
            "issues": [str(i) for i in reporter.issues],
        }
        Path(args.json_report).write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"\n自检完成：FAIL={len(fails)}, WARN={len(warns)}, INFO={len(infos)}, FIXED={len(reporter.fixed)}")
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
