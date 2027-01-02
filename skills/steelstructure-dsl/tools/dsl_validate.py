# SPDX-License-Identifier: GPL-3.0-only
"""SteelStructureSuite DSL 共享校验内核（Skills CLI 与 workbench 共用唯一实现）。

职责边界：
  1. 严格 JSON 读取（重复键、非有限数值）；
  2. 读取 C# 导出的 dsl-validation-contract.json / dsl-v1.0.schema.json；
  3. 按契约校验字段白名单、禁用值（decomposeToMembers）、构件截面键绑定；
  4. 严格多边形边对边自交/相切/绕向与孔位、向量容差、基础几何规则；
  5. 输出统一 Issue(path/code/severity/message)，由 CLI 与 PyGUI 直接展示错误路径。

本模块不包含库扫描、recipe 语义、--fix 写回等 CLI 策略；这些保留在 selfcheck.py。
"""
from __future__ import annotations

import hashlib
import json
import math
import os
import re
from pathlib import Path

FAIL = "FAIL"
WARN = "WARN"
INFO = "INFO"

try:
    from jsonschema import Draft202012Validator
except Exception:  # pragma: no cover
    Draft202012Validator = None


class Issue:
    __slots__ = ("path", "code", "severity", "message")

    def __init__(self, path, code, severity, message):
        self.path = str(path)
        self.code = code
        self.severity = severity
        self.message = message

    def __str__(self):
        return f"[{self.severity}] {self.code} {self.path}: {self.message}"

    def as_dict(self):
        return {"path": self.path, "code": self.code, "severity": self.severity, "message": self.message}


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

    def extend(self, issues):
        self.issues.extend(issues)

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


def parse_json_text(text: str):
    return json.loads(text, object_pairs_hook=_pairs_unique, parse_constant=_reject_constant)


def load_json(path: Path):
    raw = Path(path).read_bytes()
    text = raw.decode("utf-8-sig")
    return parse_json_text(text), raw


def skill_resources_dir() -> Path:
    return Path(__file__).resolve().parent.parent / "resources"


def load_contract(resources_dir=None):
    base = Path(resources_dir) if resources_dir else skill_resources_dir()
    path = base / "dsl-validation-contract.json"
    if not path.exists():
        raise FileNotFoundError(f"缺少共享校验契约：{path}（请从 C# DslCapabilityCatalogExporter 导出并同步）")
    contract, _ = load_json(path)
    if not isinstance(contract, dict) or "allowedKeys" not in contract:
        raise ValueError(f"校验契约格式无效：{path}")
    return contract


def load_schema(resources_dir=None, contract=None):
    base = Path(resources_dir) if resources_dir else skill_resources_dir()
    schema_file = (contract or {}).get("schemaFile") or "dsl-v1.0.schema.json"
    path = base / schema_file
    return json.loads(path.read_text(encoding="utf-8-sig"))


def compile_schema(schema):
    if Draft202012Validator is None:
        raise RuntimeError("缺少 jsonschema 依赖，无法执行严格 Schema 校验（pip install jsonschema）")
    Draft202012Validator.check_schema(schema)
    return Draft202012Validator(schema)


def load_catalog_sections(resources_dir=None):
    base = Path(resources_dir) if resources_dir else skill_resources_dir()
    path = base / "catalog-sections.compact.json"
    if not path.exists():
        return set()
    data, _ = load_json(path)
    names = set()
    for g in data.get("groups") or []:
        names.update(g.get("designations") or [])
    return names


def finite(x):
    return isinstance(x, (int, float)) and not isinstance(x, bool) and math.isfinite(x)


# ---------------------------------------------------------------------------
# 向量与严格多边形
# ---------------------------------------------------------------------------
def normalize_unit(vec, path, reporter: Reporter, fix=False, *, min_norm=1e-6, tol=1e-2):
    if not isinstance(vec, list) or len(vec) != 3 or not all(finite(v) and abs(v) <= 1e6 for v in vec):
        reporter.fail(path, "VEC-001", "须为 3 个有限数值组成的方向向量")
        return False
    length = math.sqrt(sum(v * v for v in vec))
    if length < min_norm:
        reporter.fail(path, "VEC-002", f"零向量或模长过小（{length:.3g}），无法归一化")
        return False
    if abs(length - 1.0) > tol:
        reporter.fail(path, "VEC-003", f"单位向量模长偏差过大（当前 {length:.6f}，允许 ±{tol:G}）")
        return False
    if abs(length - 1.0) > 1e-9:
        if fix:
            for i in range(3):
                vec[i] = vec[i] / length
            reporter.fix(path, "VEC-NORMALIZE", f"模长 {length:.9f} 舍入偏差已自动归一化")
        else:
            reporter.warn(path, "VEC-ROUNDING", f"模长 {length:.9f} 存在舍入偏差（--fix 可自动归一化）")
    return True


def orthonormalize(u, v, upath, vpath, reporter: Reporter, fix=False, *, min_norm=1e-6, tol=1e-2, collinear_dot=0.99):
    ok = normalize_unit(u, upath, reporter, fix, min_norm=min_norm, tol=tol) and \
         normalize_unit(v, vpath, reporter, fix, min_norm=min_norm, tol=tol)
    if not ok:
        return False
    dot = sum(u[i] * v[i] for i in range(3))
    if abs(dot) > collinear_dot:
        reporter.fail(vpath, "VEC-COLLINEAR", f"与 {upath} 接近共线（|点积|={abs(dot):.6f} > {collinear_dot:G}）")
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


def _edge_arc(a, b, bulge):
    """把带凸度 bulge 的轮廓边转为圆弧描述 (cx, cy, radius, start, sweep)；直线返回 None。"""
    if not isinstance(bulge, (int, float)) or isinstance(bulge, bool) or not math.isfinite(bulge) or abs(bulge) < 1e-10:
        return None
    if abs(bulge) > 1.0 + 1e-9:
        return None
    dx, dy = b[0] - a[0], b[1] - a[1]
    mx, my = (a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0
    t = 4.0 * math.atan(max(-1.0, min(1.0, bulge)))
    if abs(abs(t) - math.pi) < 1e-9:
        cx, cy = mx, my
    else:
        k = 1.0 / (2.0 * math.tan(t / 2.0))
        cx, cy = mx - dy * k, my + dx * k
    radius = math.hypot(a[0] - cx, a[1] - cy)
    return (cx, cy, radius, math.atan2(a[1] - cy, a[0] - cx), t)


def _arc_contains_angle(arc, px, py, tol=1e-9):
    cx, cy, radius, start, sweep = arc
    ang = math.atan2(py - cy, px - cx)
    sign = 1.0 if sweep >= 0 else -1.0
    d = (sign * (ang - start)) % (2.0 * math.pi)
    if d > 2.0 * math.pi - 1e-10:
        d = 0.0
    return d <= abs(sweep) + tol / max(radius, 1e-12)


def _point_bulged_distance(p, profile, bulges):
    """点到可能带凸度圆弧轮廓边界的最小距离。"""
    n = len(profile)
    best = float("inf")
    for k in range(n):
        a, b = profile[k], profile[(k + 1) % n]
        bulge = bulges[k] if isinstance(bulges, list) and k < len(bulges) else 0
        arc = _edge_arc(a, b, bulge)
        if arc is None:
            best = min(best, point_segment_distance(p, a, b))
            continue
        cx, cy, radius, _start, _sweep = arc
        if _arc_contains_angle(arc, p[0], p[1]):
            best = min(best, abs(math.hypot(p[0] - cx, p[1] - cy) - radius))
        else:
            best = min(best, math.hypot(p[0] - a[0], p[1] - a[1]),
                       math.hypot(p[0] - b[0], p[1] - b[1]))
    return best


def point_on_bulged_polygon(profile, bulges, pt):
    """点是否位于（可带凸度圆弧的）轮廓内部或边界上。"""
    n = len(profile)
    px, py = pt[0], pt[1]
    for k in range(n):
        a, b = profile[k], profile[(k + 1) % n]
        bulge = bulges[k] if isinstance(bulges, list) and k < len(bulges) else 0
        if _edge_arc(a, b, bulge) is None:
            if on_segment(a, b, pt):
                return True
            continue
        arc = _edge_arc(a, b, bulge)
        cx, cy, radius, _start, _sweep = arc
        if _arc_contains_angle(arc, px, py) and abs(math.hypot(px - cx, py - cy) - radius) <= 1e-8:
            return True
    # 对水平射线做微小扰动，避免射线恰好穿过顶点或圆弧象限点时重复计数
    yy = py
    for i in range(1, 17):
        test = py + 1e-5 * i / 16.0
        if all(abs(test - profile[j][1]) >= 1e-10 for j in range(n)):
            arcs = [_edge_arc(profile[j], profile[(j + 1) % n],
                              bulges[j] if isinstance(bulges, list) and j < len(bulges) else 0)
                    for j in range(n)]
            if all(a is None or (abs(test - (a[1] - a[2])) >= 1e-10 and abs(test - (a[1] + a[2])) >= 1e-10)
                   for a in arcs):
                yy = test
                break
    inside = False
    for k in range(n):
        a, b = profile[k], profile[(k + 1) % n]
        bulge = bulges[k] if isinstance(bulges, list) and k < len(bulges) else 0
        arc = _edge_arc(a, b, bulge)
        if arc is None:
            if (a[1] > yy) != (b[1] > yy):
                x = a[0] + (b[0] - a[0]) * (yy - a[1]) / (b[1] - a[1])
                if x > px:
                    inside = not inside
            continue
        cx, cy, radius, _start, _sweep = arc
        dy = yy - cy
        if abs(dy) >= radius:
            continue
        dx = math.sqrt(radius * radius - dy * dy)
        for xx in (cx - dx, cx + dx):
            if xx > px and _arc_contains_angle(arc, xx, yy):
                inside = not inside
    return inside


def check_simple_polygon(points, path, reporter: Reporter, label="profile", require_ccw=True):
    """严格边对边检查：重复顶点、非相邻边相交/相切/重叠、零面积及（默认）逆时针绕向。"""
    n = len(points) if isinstance(points, list) else 0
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
    area *= 0.5
    if abs(area) < 1e-8:
        reporter.fail(path, "CONTOUR-004", f"{label} 净面积为零")
        return False
    if require_ccw and area < 0:
        reporter.fail(path, "CONTOUR-CW", f"{label} 轮廓必须为逆时针（CCW）绕向（当前面积 {area:.3f} mm²）")
        return False
    return True


def parse_plate_polygon(contour):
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
# 契约驱动校验
# ---------------------------------------------------------------------------
def _allowed(contract, scope):
    keys = (contract.get("allowedKeys") or {}).get(scope)
    if keys is None:
        raise KeyError(f"校验契约缺少 allowedKeys.{scope}")
    return set(keys)


def _check_keys(obj, path, scope, reporter: Reporter, contract, allow_extra=False):
    if not isinstance(obj, dict) or allow_extra:
        return
    allowed = _allowed(contract, scope)
    for key in obj.keys():
        if key not in allowed:
            reporter.fail(f"{path}.{key}", "DSL-SCHEMA-001",
                          f"未知或不兼容字段：{path}.{key}。请对照 dsl-v1.0.schema.json 与 dsl-validation-contract.json 修正字段名或移除该字段。")


def _check_vectors(node, path, reporter: Reporter, contract, fix=False):
    rules = contract.get("geometryRules") or {}
    min_norm = float(rules.get("vectorMinNorm", 1e-6))
    tol = float(rules.get("vectorUnitTolerance", 1e-2))
    coll = float(rules.get("vectorCollinearDot", 0.99))
    p = node.get("profileExtrusion")
    if isinstance(p, dict):
        if all(isinstance(p.get(k), list) for k in ("axisX", "axisY")):
            orthonormalize(p.get("axisX"), p.get("axisY"), path + ".profileExtrusion.axisX",
                           path + ".profileExtrusion.axisY", reporter, fix,
                           min_norm=min_norm, tol=tol, collinear_dot=coll)
        if "direction" in p:
            normalize_unit(p.get("direction"), path + ".profileExtrusion.direction", reporter, fix,
                           min_norm=min_norm, tol=tol)
        for i, cp in enumerate(p.get("clipPlanes") or []):
            if isinstance(cp, dict):
                normalize_unit(cp.get("normal"), f"{path}.profileExtrusion.clipPlanes[{i}].normal",
                               reporter, fix, min_norm=min_norm, tol=tol)
        for i, bore in enumerate(p.get("transverseBores") or []):
            if isinstance(bore, dict):
                normalize_unit(bore.get("axis"), f"{path}.profileExtrusion.transverseBores[{i}].axis",
                               reporter, fix, min_norm=min_norm, tol=tol)
        x, y, d = p.get("axisX"), p.get("axisY"), p.get("direction")
        if all(isinstance(v, list) and len(v) == 3 and all(finite(q) for q in v) for v in (x, y, d)):
            def _norm(vec):
                ln = math.sqrt(sum(q * q for q in vec))
                return [q / ln for q in vec] if ln > 1e-12 else vec
            ux = _norm(x)
            uy_raw = _norm(y)
            proj = sum(ux[i] * uy_raw[i] for i in range(3))
            uy = _norm([uy_raw[i] - proj * ux[i] for i in range(3)])
            ud = _norm(d)
            z = [ux[1] * uy[2] - ux[2] * uy[1], ux[2] * uy[0] - ux[0] * uy[2], ux[0] * uy[1] - ux[1] * uy[0]]
            dot_val = sum(z[i] * ud[i] for i in range(3))
            if dot_val <= 1e-8:
                nid = node.get("id") or path
                reporter.fail(path + ".profileExtrusion.direction", "PE-010",
                              f"节点 {nid} 字段 profileExtrusion.direction 挤出方向未指向轮廓平面正侧（左手系，dot={dot_val:.6g} <= 1e-8）")
    r = node.get("profileRevolution")
    if isinstance(r, dict) and all(isinstance(r.get(k), list) for k in ("axis", "radialDirection")):
        orthonormalize(r.get("axis"), r.get("radialDirection"), path + ".profileRevolution.axis",
                       path + ".profileRevolution.radialDirection", reporter, fix,
                       min_norm=min_norm, tol=tol, collinear_dot=coll)


def validate_vectors(node, path, reporter: Reporter, contract, fix=False):
    """对显式几何向量做归一化/正交化校验（fix=True 时原地修复舍入偏差）。"""
    _check_vectors(node, path, reporter, contract, fix)


def _check_profile_extrusion(node, path, reporter: Reporter, contract):
    rules = contract.get("geometryRules") or {}
    require_ccw = bool(rules.get("polygonRequireCounterClockwise", True))
    material_max = float(rules.get("memberMaxLength", 1e6))
    p = node.get("profileExtrusion")
    if not isinstance(p, dict):
        reporter.fail(path + ".profileExtrusion", "PE-001", "缺少 profileExtrusion 对象")
        return
    profile = p.get("profile")
    if not isinstance(profile, list):
        reporter.fail(path + ".profileExtrusion.profile", "PE-002", "profileExtrusion.profile 必须为顶点数组")
        return
    if not check_simple_polygon(profile, path + ".profileExtrusion.profile", reporter,
                                "profileExtrusion.profile", require_ccw=require_ccw):
        return
    length = p.get("lengthMm")
    if not finite(length) or length <= 0 or length > material_max:
        reporter.fail(path + ".profileExtrusion.lengthMm", "PE-003",
                      "profileExtrusion.lengthMm 必须为 (0, 1e6] 有限数值")
    if not isinstance(p.get("role"), str) or not p.get("role", "").strip():
        reporter.fail(path + ".profileExtrusion.role", "PE-004", "profileExtrusion.role 必填")
    if not isinstance(node.get("material"), str) or not node.get("material", "").strip():
        reporter.fail(path + ".material", "PE-005", "显式几何构件 material 必填")
    holes = p.get("holes") or []
    if not isinstance(holes, list):
        reporter.fail(path + ".profileExtrusion.holes", "PE-006", "holes 必须为数组")
    else:
        for i, h in enumerate(holes):
            if not isinstance(h, list) or len(h) != 3 or not all(finite(x) for x in h) or h[2] <= 0:
                reporter.fail(f"{path}.profileExtrusion.holes[{i}]", "PE-007",
                              f"holes[{i}] 须为 [x,y,diameter] 且直径 > 0")
                continue
            center = [h[0], h[1]]
            radius = h[2] / 2.0
            bulges = p.get("profileBulges")
            if not point_on_bulged_polygon(profile, bulges, center):
                reporter.fail(f"{path}.profileExtrusion.holes[{i}]", "PE-008", f"holes[{i}] 圆心位于轮廓外")
            min_d = _point_bulged_distance(center, profile, bulges)
            if min_d <= radius + 0.005:
                reporter.fail(f"{path}.profileExtrusion.holes[{i}]", "PE-009",
                              f"holes[{i}] 与轮廓相切或越界（净距 {min_d:.4f} <= 半径 {radius:.4f}）")


def validate_dsl_document(doc, contract=None, schema_validator=None, catalog_sections=None,
                          reporter: Reporter = None):
    """按共享契约 + Schema 校验单个 DSL 文档；返回 Reporter（含 issues）。"""
    reporter = reporter or Reporter()
    if contract is None:
        contract = load_contract()
    if schema_validator is not None:
        for err in sorted(schema_validator.iter_errors(doc), key=lambda e: list(e.absolute_path)):
            loc = "$" + "".join(f"[{p}]" for p in err.absolute_path)
            reporter.fail(loc, "JSON-SCHEMA", err.message)
    if not isinstance(doc, dict):
        reporter.fail("$", "DSL-ROOT", "顶层必须为 JSON 对象")
        return reporter

    rules = contract.get("geometryRules") or {}
    explicit_map = contract.get("explicitStructureTypes") or {}
    mixed_forbidden = contract.get("forbiddenExplicitMixFields") or []
    bindings = contract.get("sectionKeyBindings") or {}
    forbidden_values = contract.get("forbiddenStructureValues") or []

    _check_keys(doc, "$", "root", reporter, contract)
    units = (doc.get("metadata") or {}).get("units") if isinstance(doc.get("metadata"), dict) else None
    if isinstance(units, dict):
        _check_keys(units, "$.metadata.units", "metadataUnits", reporter, contract)
    if isinstance(doc.get("validationPolicy"), dict):
        _check_keys(doc["validationPolicy"], "$.validationPolicy", "validationPolicy", reporter, contract)

    all_ids, grid_ids, struct_ids, seen_structures_by_id = {}, set(), set(), {}
    for i, g in enumerate(doc.get("axisGrids") or []):
        if not isinstance(g, dict):
            continue
        _check_keys(g, f"$.axisGrids[{i}]", "axisGrid", reporter, contract)
        _check_keys(g.get("xAxis"), f"$.axisGrids[{i}].xAxis", "axisGridXAxis", reporter, contract)
        _check_keys(g.get("yAxis"), f"$.axisGrids[{i}].yAxis", "axisGridYAxis", reporter, contract)
        gid = g.get("id")
        if isinstance(gid, str) and gid.strip():
            gid = gid.strip()
            if gid in all_ids:
                reporter.fail(f"$.axisGrids[{i}].id", "ID-DUP", f"节点 id 重复：{gid}")
            all_ids[gid] = f"axisGrids[{i}]"
            grid_ids.add(gid)
        else:
            reporter.fail(f"$.axisGrids[{i}].id", "ID-MISSING", "axisGrids 缺少必填 id")
    for i, gm in enumerate(doc.get("gridModelings") or []):
        if not isinstance(gm, dict):
            continue
        _check_keys(gm, f"$.gridModelings[{i}]", "gridModeling", reporter, contract)
        _check_keys(gm.get("options"), f"$.gridModelings[{i}].options", "gridModelingOptions", reporter, contract)
        gid = gm.get("id")
        if isinstance(gid, str) and gid.strip():
            if gid.strip() in all_ids:
                reporter.fail(f"$.gridModelings[{i}].id", "ID-DUP", f"节点 id 重复：{gid.strip()}")
            all_ids[gid.strip()] = f"gridModelings[{i}]"
        ref = gm.get("gridId")
        if isinstance(ref, str) and ref.strip() and ref.strip() not in grid_ids:
            reporter.fail(f"$.gridModelings[{i}].gridId", "REF-GRID", f"引用不存在 gridId：{ref}")

    for i, st in enumerate(doc.get("structures") or []):
        if not isinstance(st, dict):
            reporter.fail(f"$.structures[{i}]", "STRUCT-001", "structures 项必须为对象")
            continue
        sid = st.get("id")
        spath = f"$.structures[{i}]"
        if isinstance(sid, str) and sid.strip():
            sid = sid.strip()
            if sid in all_ids:
                reporter.fail(spath + ".id", "ID-DUP", f"节点 id 重复：{sid}")
            all_ids[sid] = f"structures[{i}]"
            struct_ids.add(sid)
            seen_structures_by_id[sid] = st
        else:
            reporter.fail(spath + ".id", "ID-MISSING", "structure 缺少 id")
        _check_keys(st, spath, "structure", reporter, contract)
        _check_keys(st.get("placement"), spath + ".placement", "placement", reporter, contract)
        _check_keys(st.get("geometry"), spath + ".geometry", "geometry", reporter, contract)
        _check_keys(st.get("sections"), spath + ".sections", "sections", reporter, contract)
        if isinstance(st.get("sections"), dict):
            _check_keys(st["sections"].get("customSection"), spath + ".sections.customSection",
                        "customSection", reporter, contract)
        _check_keys(st.get("options"), spath + ".options", "options", reporter, contract)
        _check_keys(st.get("engineering"), spath + ".engineering", "engineering", reporter, contract)
        _check_keys(st.get("pattern"), spath + ".pattern", "pattern", reporter, contract)
        _check_pattern_spec(st, spath, reporter)
        _check_trim_to_host(st, spath, seen_structures_by_id, reporter)
        _check_host_constraint(st, spath, seen_structures_by_id, reporter)
        _check_host_constraint_geometry(st, spath, seen_structures_by_id, reporter)
        for rule in forbidden_values:
            field = rule.get("field")
            if field in st and st.get(field) is rule.get("value"):
                reporter.fail(f"{spath}.{field}", "DSL-CONTRACT-001", rule.get("reason") or f"禁止 {field}={rule.get('value')}")

        stype = st.get("structureType")
        if stype in explicit_map:
            prop = explicit_map[stype]
            spec = st.get(prop)
            if not isinstance(spec, dict):
                reporter.fail(spath + "." + prop, "EXPLICIT-001", f"{stype} 必须提供 {prop} 对象")
            else:
                _check_keys(spec, spath + "." + prop, prop, reporter, contract)
                if stype == "ProfileExtrusion":
                    for k, ix in enumerate(spec.get("clipPlanes") or []):
                        _check_keys(ix, f"{spath}.{prop}.clipPlanes[{k}]", "clipPlane", reporter, contract)
                    for k, ix in enumerate(spec.get("transverseBores") or []):
                        _check_keys(ix, f"{spath}.{prop}.transverseBores[{k}]", "transverseBore", reporter, contract)
                elif stype == "ProfileRevolution":
                    for k, ix in enumerate(spec.get("curveSegments") or []):
                        _check_keys(ix, f"{spath}.{prop}.curveSegments[{k}]", "curveSegment", reporter, contract)
                elif stype == "ClippedSteelStock":
                    for k, ix in enumerate(spec.get("clipPlanes") or []):
                        _check_keys(ix, f"{spath}.{prop}.clipPlanes[{k}]", "clipPlane", reporter, contract)
            for mixed in mixed_forbidden:
                val = st.get(mixed)
                if val not in (None, {}, [], ""):
                    reporter.fail(spath + "." + mixed, "EXPLICIT-002", f"{stype} 不允许混用 {mixed}")
            for other_type, other_prop in explicit_map.items():
                if other_type != stype and st.get(other_prop) is not None:
                    reporter.fail(spath + "." + other_prop, "EXPLICIT-002", f"{stype} 不允许混用 {other_prop}")
            if not isinstance(st.get("material"), str) or not st.get("material", "").strip():
                reporter.fail(spath + ".material", "PE-005", f"{stype} 必须提供 material")
            _check_vectors(st, spath, reporter, contract)
            if stype == "ProfileExtrusion":
                _check_profile_extrusion(st, spath, reporter, contract)
        else:
            for prop in explicit_map.values():
                if st.get(prop) is not None:
                    reporter.fail(spath + "." + prop, "EXPLICIT-002", f"原生构件 {stype} 不允许使用显式几何字段 {prop}")
            # 截面键绑定（如 LinearSteelMember/SteelColumn 必须 sections.columnSection）
            required_key = bindings.get(stype)
            if required_key:
                sections = st.get("sections") if isinstance(st.get("sections"), dict) else {}
                val = sections.get(required_key)
                if not isinstance(val, str) or not val.strip():
                    hint = "（当前可能误写在 beamSection/braceSection，实际截面键仅读取 columnSection）" \
                        if required_key == "columnSection" and (sections.get("beamSection") or sections.get("braceSection")) else ""
                    reporter.fail(f"{spath}.sections.{required_key}", "DSL-SEC-002",
                                  f"{stype} 必须在 sections.{required_key} 提供真实截面代号，禁止默认替代{hint}")
                elif catalog_sections and val.strip() not in catalog_sections:
                    import difflib
                    close = difflib.get_close_matches(val.strip(), sorted(catalog_sections), n=3, cutoff=0.5)
                    hint = f"；相近可用截面：{', '.join(close)}" if close else ""
                    reporter.fail(f"{spath}.sections.{required_key}", "SEC-CATALOG",
                                  f"截面 {val.strip()} 不在 catalog-sections.compact.json 中{hint}；禁止用相近规格或默认截面替代")
            geometry = st.get("geometry") if isinstance(st.get("geometry"), dict) else {}
            sections = st.get("sections") if isinstance(st.get("sections"), dict) else {}
            for seckey, secval in sections.items():
                if seckey == "customSection" or not isinstance(secval, str) or not secval.strip():
                    continue
                if catalog_sections and secval.strip() not in catalog_sections:
                    import difflib
                    close = difflib.get_close_matches(secval.strip(), sorted(catalog_sections), n=3, cutoff=0.5)
                    hint = f"；相近可用截面：{', '.join(close)}" if close else ""
                    reporter.fail(f"{spath}.sections.{seckey}", "SEC-CATALOG",
                                  f"截面 {secval.strip()} 不在 catalog-sections.compact.json 中{hint}；禁止用相近规格或默认截面替代")
            if stype == "LinearSteelMember":
                span = geometry.get("span")
                lo, hi = float(rules.get("linearMemberMinSpan", 50)), float(rules.get("memberMaxLength", 1e6))
                if not finite(span) or span < lo or span > hi:
                    reporter.fail(spath + ".geometry.span", "GEOM-SPAN", f"LinearSteelMember 跨度必须为 {lo:g}~{hi:g} mm")
            elif stype == "SteelColumn":
                h = geometry.get("height")
                lo, hi = float(rules.get("columnMinHeight", 1)), float(rules.get("memberMaxLength", 1e6))
                if not finite(h) or h < lo or h > hi:
                    reporter.fail(spath + ".geometry.height", "GEOM-HEIGHT", f"SteelColumn 高度必须为 {lo:g}~{hi:g} mm")
            elif stype == "SteelPlate":
                options = st.get("options") if isinstance(st.get("options"), dict) else {}
                mode = options.get("plateShapeMode")
                orient_val = options.get("plateOrientation")
                if mode not in (None, "Rectangle", "Polygon", "PathExtruded", "TriangularWeir", "RectangularTrough", "ConicalSludgeHopper"):
                    reporter.fail(spath + ".options.plateShapeMode", "PLATE-MODE", f"无效 plateShapeMode：{mode}")
                if not mode:
                    reporter.fail(spath + ".options.plateShapeMode", "PLATE-MODE",
                                  "SteelPlate 必须显式指定 options.plateShapeMode（Rectangle / Polygon / PathExtruded）")
                if not orient_val or orient_val not in ("Horizontal", "Vertical"):
                    reporter.fail(spath + ".options.plateOrientation", "PLATE-ORIENT",
                                  "SteelPlate 必须显式指定 options.plateOrientation（Horizontal / Vertical）")
                thick = geometry.get("plateThicknessMm")
                min_t = float(rules.get("plateMinThickness", 2))
                if not finite(thick) or thick < min_t:
                    reporter.fail(spath + ".geometry.plateThicknessMm", "PLATE-THICK", f"SteelPlate 板厚必须 >= {min_t:g} mm")
                min_d = float(rules.get("plateMinPlanarDimension", 10))
                if mode == "Rectangle":
                    span = geometry.get("span")
                    width = geometry.get("height") if orient_val == "Vertical" else geometry.get("length")
                    if not finite(span) or span < min_d or not finite(width) or width < min_d:
                        reporter.fail(spath + ".geometry", "PLATE-SIZE", f"矩形钢板平面尺寸必须 >= {min_d:g} mm")
                elif mode == "Polygon":
                    contour = options.get("plateContourSerialized")
                    pts = parse_plate_polygon(contour)
                    if isinstance(contour, str) and pts is not None:
                        check_simple_polygon(pts, spath + ".options.plateContourSerialized", reporter,
                                             "plateContourSerialized", require_ccw=False)

    for i, cn in enumerate(doc.get("connections") or []):
        if not isinstance(cn, dict):
            continue
        cpath = f"$.connections[{i}]"
        _check_keys(cn, cpath, "connection", reporter, contract)
        _check_keys(cn.get("placement"), cpath + ".placement", "placement", reporter, contract)
        _check_keys(cn.get("frame"), cpath + ".frame", "connectionFrame", reporter, contract)
        _check_keys(cn.get("members"), cpath + ".members", "connectionMembers", reporter, contract)
        _check_keys(cn.get("loads"), cpath + ".loads", "connectionLoads", reporter, contract)
        _check_keys(cn.get("detailing"), cpath + ".detailing", "connectionDetailing", reporter, contract)
        cid = cn.get("id")
        if isinstance(cid, str) and cid.strip():
            if cid.strip() in all_ids:
                reporter.fail(cpath + ".id", "ID-DUP", f"节点 id 重复：{cid.strip()}")
            all_ids[cid.strip()] = f"connections[{i}]"
        members = cn.get("members") if isinstance(cn.get("members"), dict) else {}
        for refkey in ("mainRef", "secondaryRef"):
            ref = members.get(refkey)
            if isinstance(ref, str) and ref.strip() and ref.strip() not in struct_ids:
                reporter.fail(f"{cpath}.members.{refkey}", "REF-NODE", f"引用不存在构件 id：{ref}")

    for i, grp in enumerate(doc.get("assemblyGroups") or []):
        if not isinstance(grp, dict):
            continue
        gpath = f"$.assemblyGroups[{i}]"
        _check_keys(grp, gpath, "assemblyGroup", reporter, contract)
        for j, ref in enumerate(grp.get("memberRefs") or []):
            if not isinstance(ref, str) or ref.strip() not in struct_ids:
                reporter.fail(f"{gpath}.memberRefs[{j}]", "GROUP-REF", f"引用不存在构件：{ref!r}")
    for i, cs in enumerate(doc.get("customSections") or []):
        _check_keys(cs, f"$.customSections[{i}]", "customSection", reporter, contract)
    return reporter


def _check_pattern_spec(st: dict, spath: str, reporter: Reporter) -> None:
    pat = st.get("pattern")
    if pat is None:
        return
    if not isinstance(pat, dict):
        reporter.fail(spath + ".pattern", "DSL-GEOM-001", "pattern 必须为对象")
        return
    ptype = str(pat.get("type") or "").strip()
    if ptype == "polarArray":
        cnt = pat.get("count")
        if type(cnt) is not int or not 2 <= cnt <= 512:
            reporter.fail(spath + ".pattern.count", "DSL-GEOM-001", "polarArray count 须为 2~512 的整数")
        if not (isinstance(pat.get("axisOrigin"), list) and len(pat["axisOrigin"]) == 3 and all(finite(x) for x in pat["axisOrigin"])):
            reporter.fail(spath + ".pattern.axisOrigin", "DSL-GEOM-001", "polarArray axisOrigin 须为 3 个有限坐标")
        normalize_unit(pat.get("axis"), spath + ".pattern.axis", reporter)
        step = pat.get("stepAngleDeg")
        if step is not None and (not finite(step) or abs(step) < 1e-4):
            reporter.fail(spath + ".pattern.stepAngleDeg", "DSL-GEOM-001", "polarArray stepAngleDeg 须为非零有限值")
    elif ptype == "linearArray":
        cnt = pat.get("count")
        if type(cnt) is not int or not 2 <= cnt <= 512:
            reporter.fail(spath + ".pattern.count", "DSL-GEOM-001", "linearArray count 须为 2~512 的整数")
        normalize_unit(pat.get("direction"), spath + ".pattern.direction", reporter)
        spacing = pat.get("spacingMm")
        if not finite(spacing) or spacing <= 0 or spacing > 1e6:
            reporter.fail(spath + ".pattern.spacingMm", "DSL-GEOM-001", "linearArray spacingMm 须为 (0, 1e6] 的有限值")
    elif ptype == "mirror":
        if not (isinstance(pat.get("planePoint"), list) and len(pat["planePoint"]) == 3 and all(finite(x) for x in pat["planePoint"])):
            reporter.fail(spath + ".pattern.planePoint", "DSL-GEOM-001", "mirror planePoint 须为 3 个有限坐标")
        normalize_unit(pat.get("planeNormal"), spath + ".pattern.planeNormal", reporter)
    else:
        reporter.fail(spath + ".pattern.type", "DSL-GEOM-001", f"不支持的 pattern.type={ptype!r}，仅支持 polarArray / linearArray / mirror")


def _check_trim_to_host(st: dict, spath: str, seen_by_id: dict, reporter: Reporter) -> None:
    targets = st.get("trimToHost")
    if targets is None:
        return
    if not isinstance(targets, list):
        reporter.fail(spath + ".trimToHost", "DSL-GEOM-001", "trimToHost 必须为字符串数组")
        return
    cur_id = str(st.get("id") or "").strip()
    for idx, t in enumerate(targets):
        if not isinstance(t, str) or not t.strip():
            reporter.fail(f"{spath}.trimToHost[{idx}]", "DSL-GEOM-001", "trimToHost 目标 ID 不能为空")
        elif t.strip() == cur_id or t.strip() not in seen_by_id:
            reporter.fail(f"{spath}.trimToHost[{idx}]", "DSL-GEOM-001",
                          f"trimToHost 目标 {t!r} 必须是排在当前节点之前的已有构件 ID")


def _check_host_constraint(st: dict, spath: str, seen_by_id: dict, reporter: Reporter) -> None:
    hc = st.get("hostConstraint")
    if hc is None:
        return
    if not isinstance(hc, dict):
        reporter.fail(spath + ".hostConstraint", "DSL-GEOM-001", "hostConstraint 必须为对象")
        return
    host_id = hc.get("hostId")
    if isinstance(host_id, str) and host_id.strip():
        cur_id = str(st.get("id") or "").strip()
        if host_id.strip() == cur_id or host_id.strip() not in seen_by_id:
            reporter.fail(spath + ".hostConstraint.hostId", "DSL-GEOM-001",
                          f"hostConstraint 引用的宿主 {host_id!r} 不存在或未排在当前节点之前")
    clearance = hc.get("clearanceMm")
    if clearance is not None and (not finite(clearance) or clearance < 0.0 or clearance > 1000.0):
        reporter.fail(spath + ".hostConstraint.clearanceMm", "DSL-GEOM-001",
                      "hostConstraint.clearanceMm 须在 0~1000 mm 之间")


def _check_host_constraint_geometry(st: dict, spath: str, seen_by_id: dict, reporter: Reporter) -> None:
    hc = st.get("hostConstraint")
    if not isinstance(hc, dict):
        return
    host_id = hc.get("hostId")
    side = (hc.get("side") or "").strip().lower()
    if not isinstance(host_id, str) or not host_id.strip():
        reporter.fail(spath + ".hostConstraint.hostId", "DSL-GEOM-001", "hostConstraint.hostId 不能为空")
        return
    host_node = seen_by_id.get(host_id.strip())
    if not isinstance(host_node, dict):
        return
    if side not in ("inner", "outer"):
        reporter.fail(spath + ".hostConstraint.side", "DSL-GEOM-001", f"hostConstraint.side 须为 inner 或 outer（当前 {hc.get('side')}）")
        return
    clearance = float(hc.get("clearanceMm") or 0.0)
    tol = max(1.0, clearance)

    h_rev = host_node.get("profileRevolution")
    h_ori = (host_node.get("placement") or {}).get("origin")
    if not isinstance(h_rev, dict) or not isinstance(h_ori, list) or len(h_ori) != 3:
        return
    h_axis = h_rev.get("axis")
    if not isinstance(h_axis, list) or len(h_axis) != 3:
        return
    alen = math.sqrt(sum(float(x) * float(x) for x in h_axis))
    if alen < 1e-9:
        return
    ax = [float(x) / alen for x in h_axis]
    r_base = float(h_rev.get("radiusMm") or 0.0)
    h_prof = h_rev.get("profile") or []
    r_vals = [r_base + float(pt[0]) for pt in h_prof if isinstance(pt, list) and len(pt) >= 1]
    a_vals = [float(pt[1]) for pt in h_prof if isinstance(pt, list) and len(pt) >= 2]
    if not r_vals:
        return
    r_in, r_out = min(r_vals), max(r_vals)
    h_amin, h_amax = (min(a_vals), max(a_vals)) if a_vals else (None, None)

    c_ext = st.get("profileExtrusion")
    c_ori = (st.get("placement") or {}).get("origin")
    if not isinstance(c_ext, dict) or not isinstance(c_ori, list) or len(c_ori) != 3:
        return
    c_prof = c_ext.get("profile") or []
    c_ax, c_ay, c_dir = c_ext.get("axisX"), c_ext.get("axisY"), c_ext.get("direction")
    c_len = float(c_ext.get("lengthMm") or 0.0)
    if not (c_prof and isinstance(c_ax, list) and isinstance(c_ay, list) and isinstance(c_dir, list)):
        return
    d_vals, ca_vals = [], []
    for w in (0.0, c_len):
        for pt in c_prof:
            if not isinstance(pt, list) or len(pt) < 2:
                continue
            u, v = float(pt[0]), float(pt[1])
            wx = float(c_ori[0]) + float(c_ax[0]) * u + float(c_ay[0]) * v + float(c_dir[0]) * w
            wy = float(c_ori[1]) + float(c_ax[1]) * u + float(c_ay[1]) * v + float(c_dir[1]) * w
            wz = float(c_ori[2]) + float(c_ax[2]) * u + float(c_ay[2]) * v + float(c_dir[2]) * w
            dx, dy, dz = wx - float(h_ori[0]), wy - float(h_ori[1]), wz - float(h_ori[2])
            along = dx * ax[0] + dy * ax[1] + dz * ax[2]
            ox, oy, oz = dx - along * ax[0], dy - along * ax[1], dz - along * ax[2]
            d_vals.append(math.sqrt(ox * ox + oy * oy + oz * oz))
            ca_vals.append(along)
    if not d_vals:
        return
    if h_amin is not None and h_amax is not None:
        if min(ca_vals) > h_amax + tol or max(ca_vals) < h_amin - tol:
            return
    d_min, d_max = min(d_vals), max(d_vals)
    sid = st.get("id", spath)
    if side == "inner" and d_max > (r_in if r_in > 1e-3 else r_out) + tol:
        reporter.fail(spath + ".hostConstraint.side", "DSL-GEOM-001",
                      f"构件 {sid} 声明位于宿主 {host_id} 内壁(inner)，但实际最大径向距离 {d_max:.1f}mm 超出内半径 {r_in:.1f}mm")
    elif side == "outer" and d_min < r_out - tol:
        reporter.fail(spath + ".hostConstraint.side", "DSL-GEOM-001",
                      f"构件 {sid} 声明位于宿主 {host_id} 外壁(outer)，但实际最小径向距离 {d_min:.1f}mm 落入外半径 {r_out:.1f}mm 以内")


def _check_default_bindings(dsl_path, doc: dict, reporter: Reporter) -> None:
    """若存在同名 .parameters.json，同步核对 sourceSha256 与 1e-7 默认绑定精确复现。"""
    import hashlib
    p = str(dsl_path)
    if not p.lower().endswith(".dsl.json"):
        return
    recipe_path = p[:-len(".dsl.json")] + ".parameters.json"
    if not os.path.isfile(recipe_path):
        return
    try:
        with open(p, "rb") as fh:
            actual_sha = hashlib.sha256(fh.read()).hexdigest()
        recipe, _ = load_json(recipe_path)
    except Exception as ex:
        reporter.fail(recipe_path, "PARAM-PARSE", f"参数文件解析失败：{ex}")
        return
    expected_sha = (recipe.get("sourceSha256") or "").lower()
    if expected_sha and expected_sha != actual_sha:
        reporter.fail(recipe_path, "PARAM-SHA", f"sourceSha256 不匹配：recipe={expected_sha[:12]} actual={actual_sha[:12]}")

    param_vals = {}
    for prm in recipe.get("parameters") or []:
        if not isinstance(prm, dict) or not prm.get("name"):
            continue
        if prm.get("type") in ("length", "angle", "integer", "number"):
            try:
                param_vals[prm["name"]] = float(prm.get("defaultValue"))
            except Exception:
                pass
    nodes = {s.get("id"): s for s in (doc.get("structures") or []) if isinstance(s, dict) and s.get("id")}

    def _read_target(node: dict, target: str):
        ori = (node.get("placement") or {}).get("origin") or []
        if target == "originX" and len(ori) >= 1:
            return ori[0]
        if target == "originY" and len(ori) >= 2:
            return ori[1]
        if target == "originZ" and len(ori) >= 3:
            return ori[2]
        if target == "profileRevolution.radiusMm":
            return (node.get("profileRevolution") or {}).get("radiusMm")
        if target == "profileRevolution.sweepDeg":
            return (node.get("profileRevolution") or {}).get("sweepDeg")
        if target == "profileExtrusion.lengthMm":
            return (node.get("profileExtrusion") or {}).get("lengthMm")
        return None

    for b in recipe.get("bindings") or []:
        if not isinstance(b, dict) or b.get("parameter"):
            continue
        nid = b.get("nodeId")
        tgt = b.get("target") or ""
        node = nodes.get(nid)
        if not node:
            reporter.fail(
                f"$.bindings[{nid}.{tgt}]",
                "PARAM-BIND-MISSING",
                f"绑定引用了不存在的节点：nodeId={nid} field={tgt}",
            )
            continue
        terms = b.get("terms") or []
        if not terms:
            continue
        src_val = _read_target(node, tgt)
        if not isinstance(src_val, (int, float)):
            continue
        computed = float(b.get("constant") or 0.0)
        ok = True
        for t in terms:
            pname = t.get("parameter")
            if pname not in param_vals:
                ok = False
                break
            computed += param_vals[pname] * float(t.get("coefficient") or 0.0)
        if ok and abs(float(src_val) - computed) > 1e-7:
            reporter.fail(
                f"$.bindings[{nid}.{tgt}]",
                "PARAM-BIND-DIFF",
                f"默认绑定偏差超 1e-7：node={nid} target={tgt} source={src_val} computed={computed:.12g} diff={abs(float(src_val) - computed):.6g}",
            )


def validate_dsl_file(path, contract=None, schema_validator=None, catalog_sections=None,
                      reporter: Reporter = None):
    reporter = reporter or Reporter()
    try:
        doc, _ = load_json(path)
    except DuplicateKeyError as ex:
        reporter.fail("$", "JSON-DUP-KEY", str(ex))
        return reporter
    except Exception as ex:
        reporter.fail("$", "JSON-PARSE", f"JSON 解析失败：{ex}")
        return reporter
    res = validate_dsl_document(doc, contract=contract, schema_validator=schema_validator,
                                catalog_sections=catalog_sections, reporter=reporter)
    _check_default_bindings(path, doc, res)
    return res


def format_issues(issues):
    return "\n".join(str(i) for i in issues)
