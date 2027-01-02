#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""SteelStructureSuite DSL Skills 严格自检与自动修复 CLI。

核心校验函数（JSON 严格读取、契约/ Schema 校验、字段白名单、截面键绑定、
严格多边形边对边自交/绕向、向量容差）统一位于同目录 dsl_validate.py，
Skills CLI 与 workbench PyGUI 共用同一份实现，不再各自维护规则。

用法：
  python skills/steelstructure-dsl/tools/selfcheck.py
  python skills/steelstructure-dsl/tools/selfcheck.py --fix
  python skills/steelstructure-dsl/tools/selfcheck.py --scope dsl --geometry
  python skills/steelstructure-dsl/tools/selfcheck.py --scope dsl --strict-render
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import dsl_validate as dv
from dsl_validate import FAIL, WARN, INFO, Issue, Reporter, DuplicateKeyError, load_json, finite


def dump_json_preserve44(path: Path, data, original_raw: bytes):
    """写回修复后的 JSON；强制 LF 换行以保持与字节级 sourceSha256 完全一致。"""
    text = json.dumps(data, ensure_ascii=False, indent=2) + "\n"
    if original_raw.startswith(b"\xef\xbb\xbf"):
        text = "\ufeff" + text
    path.write_text(text, encoding="utf-8", newline="\n")


def get_version(repo: Path):
    csproj = repo / "SteelStructureSuite" / "SteelStructureSuite.csproj"
    if not csproj.exists():
        return None
    m = re.search(r"<Version>\s*([^<]+?)\s*</Version>", csproj.read_text(encoding="utf-8-sig"))
    return m.group(1) if m else None


# ---------------------------------------------------------------------------
# 安全自动修复（仅修复可无损推断的字段/键名，不猜测自交等几何错误）
# ---------------------------------------------------------------------------
def apply_doc_fixes(doc, stem, contract, reporter: Reporter):
    changed = False
    policy = doc.get("validationPolicy")
    if isinstance(policy, dict):
        if "mode" in policy and policy["mode"] != "strict":
            policy["mode"] = "strict"; changed = True
            reporter.fix("$", "POLICY-FIX", "validationPolicy.mode 已恢复为 strict")
        if policy.get("allowSectionFallback") is True:
            policy["allowSectionFallback"] = False; changed = True
            reporter.fix("$", "POLICY-FIX", "validationPolicy.allowSectionFallback 已恢复为 false")
        if policy.get("enforceConstructionBounds") is False:
            policy["enforceConstructionBounds"] = True; changed = True
            reporter.fix("$", "POLICY-FIX", "validationPolicy.enforceConstructionBounds 已恢复为 true")

    md = doc.get("metadata")
    if not isinstance(md, dict):
        md = {}; doc["metadata"] = md; changed = True
    title = None
    for key in ("displayName", "name", "title"):
        if isinstance(md.get(key), str) and md[key].strip():
            title = md[key].strip(); break
    if not title:
        title = stem.replace("_", " ").strip() or "未命名DSL"
    missing_meta = [k for k in ("projectName", "displayName")
                    if not isinstance(md.get(k), str) or not md[k].strip()]
    if missing_meta:
        for k in missing_meta:
            md[k] = title
        changed = True
        reporter.fix("$", "META-FIX", "补齐 metadata." + "/".join(missing_meta))

    bindings = contract.get("sectionKeyBindings") or {}
    structures = doc.get("structures") if isinstance(doc.get("structures"), list) else []
    for i, st in enumerate(structures):
        if not isinstance(st, dict):
            continue
        spath = f"$.structures[{i}]"
        for key in ("name", "role"):
            if key in st:
                val = st.pop(key)
                if key == "name" and not st.get("tag") and isinstance(val, str) and val.strip():
                    st["tag"] = val.strip()
                changed = True
                reporter.fix(spath, "STRUCT-KEY-FIX", f"移除未知字段 {key}")
        stype = st.get("structureType")
        required_key = bindings.get(stype)
        if required_key:
            sections = st.get("sections") if isinstance(st.get("sections"), dict) else {}
            if not sections.get(required_key):
                migrated = sections.get("beamSection") or sections.get("braceSection")
                if migrated:
                    sections[required_key] = migrated
                    sections.pop("beamSection", None)
                    sections.pop("braceSection", None)
                    st["sections"] = sections
                    changed = True
                    reporter.fix(spath, "SEC-MIGRATE-FIX",
                                 f"{stype} 截面已迁移到 sections.{required_key}={migrated}")
        if stype == "SteelPlate":
            options = st.get("options") if isinstance(st.get("options"), dict) else {}
            contour = options.get("plateContourSerialized")
            mode, orient_val = options.get("plateShapeMode"), options.get("plateOrientation")
            if not mode or not orient_val:
                if not mode:
                    if isinstance(contour, str) and contour.startswith("B90:"):
                        mode = "PathExtruded"
                    elif isinstance(contour, str) and contour:
                        mode = "Polygon"
                    else:
                        mode = "Rectangle"
                if not orient_val:
                    orient_val = "Vertical" if (isinstance(contour, str) and (contour.startswith("B90:") or "XZ:" in contour)) else "Horizontal"
                options["plateShapeMode"] = mode
                options["plateOrientation"] = orient_val
                st["options"] = options
                changed = True
                reporter.fix(spath, "PLATE-FIX",
                             f"补齐 options.plateShapeMode={mode}, plateOrientation={orient_val}")
        if stype in (contract.get("explicitStructureTypes") or {}):
            before = json.dumps(st, sort_keys=True, ensure_ascii=False)
            dv.validate_vectors(st, spath, reporter, contract, fix=True)
            if json.dumps(st, sort_keys=True, ensure_ascii=False) != before:
                changed = True
    return changed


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


def check_dsl_file(path: Path, repo: Path, schema_validator, catalog_sections, catalog_bolts,
                   contract, fix: bool, reporter: Reporter):
    rel = path.relative_to(repo) if path.is_relative_to(repo) else path
    try:
        doc, raw = load_json(path)
    except DuplicateKeyError as ex:
        reporter.fail(rel, "JSON-DUP-KEY", str(ex)); return
    except Exception as ex:
        reporter.fail(rel, "JSON-PARSE", f"JSON 解析失败：{ex}"); return
    if not isinstance(doc, dict):
        reporter.fail(rel, "DSL-ROOT", "顶层必须为 JSON 对象"); return
    changed = False
    if fix:
        changed = apply_doc_fixes(doc, path.name[:-len(".dsl.json")] if path.name.endswith(".dsl.json") else path.stem,
                                  contract, reporter)
    # 共享校验：Schema + 契约字段白名单 + 禁用值 + 截面键绑定 + 严格多边形/向量/几何规则
    before_count = len(reporter.issues)
    dv.validate_dsl_document(doc, contract=contract, schema_validator=schema_validator,
                             catalog_sections=catalog_sections, reporter=reporter)
    # repository-specific checks: bolt catalog + hollow split
    for i, cn in enumerate(doc.get("connections") or []):
        if not isinstance(cn, dict):
            continue
        detail = cn.get("detailing") if isinstance(cn.get("detailing"), dict) else {}
        bolt = (detail.get("boltDesignation") or "").strip()
        if bolt and catalog_bolts and bolt not in catalog_bolts:
            reporter.fail(f"{rel} connections[{i}]", "BOLT-CATALOG", f"boltDesignation={bolt} 不在螺栓目录中")
    check_hollow_split(doc.get("structures"), rel, reporter)
    if fix and changed:
        dump_json_preserve44(path, doc, raw)
        reporter.fix(rel, "FILE-WRITE", "已写回修复后的 DSL")
    return doc


def check_recipe(path: Path, source_path: Path, repo: Path, fix: bool, reporter: Reporter):
    rel = path.relative_to(repo) if path.is_relative_to(repo) else path
    if not source_path.exists():
        reporter.fail(rel, "RECIPE-001", f"缺少源 DSL：{source_path.name}"); return
    try:
        recipe, raw = load_json(path)
    except Exception as ex:
        reporter.fail(rel, "RECIPE-002", f"配方 JSON 解析失败：{ex}"); return
    if not isinstance(recipe, dict):
        reporter.fail(rel, "RECIPE-003", "配方顶层必须为对象"); return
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
            path.write_text(text, encoding="utf-8", newline="\n")
            reporter.fix(rel, "RECIPE-SHA-FIX", "sourceSha256 已按源 DSL 重新计算")
        else:
            reporter.fail(rel, "RECIPE-SHA", "sourceSha256 与源 DSL 不一致（--fix 可刷新）")
    params = recipe.get("parameters")
    pnames = set()
    if not isinstance(params, list) or not params:
        reporter.fail(rel, "RECIPE-005", "parameters 必须为非空数组"); params = []
    for i, p in enumerate(params):
        if not isinstance(p, dict):
            continue
        name = p.get("name")
        if not isinstance(name, str) or not name.strip():
            reporter.fail(rel, "RECIPE-PARAM", f"parameters[{i}] 缺少 name"); continue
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
        struct_ids = set(); src_doc = {}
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
    if fix and isinstance(recipe.get("bindings"), list):
        changed = False
        for b in recipe["bindings"]:
            if isinstance(b, dict) and b.get("target") in ("beamSection", "braceSection", "sections.beamSection", "sections.braceSection"):
                node = next((s for s in src_doc.get("structures", [])
                             if isinstance(s, dict) and s.get("id") == b.get("nodeId")), None)
                if node is not None and node.get("structureType") in ("LinearSteelMember", "SteelColumn"):
                    b["target"] = "columnSection"; changed = True
        if changed:
            dump_json_preserve44(path, recipe, raw)
            reporter.fix(rel, "RECIPE-BIND-FIX", "绑定目标已同步为 columnSection")


# ---------------------------------------------------------------------------
# Skills 资源自检
# ---------------------------------------------------------------------------
def check_resources(repo: Path, fix: bool, reporter: Reporter):
    skill_root = repo / "skills" / "steelstructure-dsl"
    res = skill_root / "resources"
    for md in [skill_root / "SKILL.md"] + sorted((skill_root / "references").glob("*.md")):
        if not md.exists():
            continue
        text = md.read_text(encoding="utf-8-sig")
        for m in re.finditer(r"\]\(([^)#]+)\)", text):
            ref = m.group(1).strip()
            if not ref or "://" in ref or ref.startswith("mailto:"):
                continue
            if not (md.parent / ref).resolve().exists():
                reporter.fail(md.relative_to(repo), "MD-LINK", f"相对链接目标不存在：{ref}")

    version = get_version(repo)
    ci_path = res / "capability-index.json"
    try:
        ci, ci_raw = load_json(ci_path)
    except Exception as ex:
        reporter.fail(ci_path.relative_to(repo), "CAP-001", f"能力清单解析失败：{ex}")
        return None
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
        reporter.fail(ci_path.relative_to(repo), "CAP-COUNT",
                      f"structureCount={ci.get('structureCount')} 与 entries 实际 {len(structs)} 不一致")
    if ci.get("connectionCount") != len(conns):
        reporter.fail(ci_path.relative_to(repo), "CAP-COUNT",
                      f"connectionCount={ci.get('connectionCount')} 与 entries 实际 {len(conns)} 不一致")
    enum_structs = {e.get("enumName") for e in structs}
    enum_conns = {e.get("enumName") for e in conns}

    # 共享契约：必须存在且与 C# 导出能力清单一致
    try:
        contract = dv.load_contract(res)
    except Exception as ex:
        reporter.fail((res / "dsl-validation-contract.json").relative_to(repo), "CONTRACT-001", str(ex))
        contract = None
    if contract:
        geo_types = set(ci.get("geometryOnlyStructureTypes") or [])
        known_geo = set((contract.get("explicitStructureTypes") or {}).keys())
        if geo_types != known_geo:
            reporter.fail((res / "dsl-validation-contract.json").relative_to(repo), "CAP-GEO",
                          f"geometryOnlyStructureTypes 与契约 explicitStructureTypes 不一致：{sorted(geo_types)} vs {sorted(known_geo)}")
        wb_contract = repo / "workbench" / "workbench" / "resources" / "dsl-validation-contract.json"
        if wb_contract.exists():
            try:
                if json.loads(wb_contract.read_text(encoding="utf-8-sig")) != contract:
                    reporter.fail((res / "dsl-validation-contract.json").relative_to(repo), "CONTRACT-PARITY",
                                  "Skills 契约与 workbench/resources 契约不一致，请同步导出")
            except Exception as ex:
                reporter.fail(wb_contract.relative_to(repo), "CONTRACT-PARITY", f"契约解析失败：{ex}")

    schema_path = res / "dsl-v1.0.schema.json"
    schema = None
    try:
        schema = dv.load_schema(res, contract)
        validator = dv.compile_schema(schema)
    except Exception as ex:
        reporter.fail(schema_path.relative_to(repo), "SCHEMA-001", f"Schema 无效：{ex}")
        validator = None
    wb_schema_path = repo / "workbench" / "workbench" / "resources" / "dsl-v1.0.schema.json"
    if wb_schema_path.exists() and schema is not None:
        try:
            if json.loads(wb_schema_path.read_text(encoding="utf-8-sig")) != schema:
                reporter.fail(schema_path.relative_to(repo), "SCHEMA-PARITY",
                              "Skills Schema 与 workbench/resources Schema 内容不一致")
        except Exception as ex:
            reporter.fail(wb_schema_path.relative_to(repo), "SCHEMA-PARITY", f"Schema 解析失败：{ex}")
    ap_schema_path = res / "assembly-parameters-v2.schema.json"
    wb_ap_schema_path = repo / "workbench" / "workbench" / "resources" / "assembly-parameters-v2.schema.json"
    if ap_schema_path.exists() and wb_ap_schema_path.exists():
        try:
            if json.loads(ap_schema_path.read_text(encoding="utf-8-sig")) != json.loads(wb_ap_schema_path.read_text(encoding="utf-8-sig")):
                reporter.fail(ap_schema_path.relative_to(repo), "SCHEMA-PARITY",
                              "Skills assembly-parameters-v2 Schema 与 workbench/resources 副本不一致")
        except Exception as ex:
            reporter.fail(ap_schema_path.relative_to(repo), "SCHEMA-PARITY", f"参数化配方 Schema 解析失败：{ex}")

    catalog_sections = dv.load_catalog_sections(res)
    catalog_bolts = set()
    try:
        sec, _ = load_json(res / "catalog-sections.compact.json")
        total = sum(len(g.get("designations") or []) for g in (sec.get("groups") or []))
        if sec.get("totalCount") != total:
            reporter.fail(res / "catalog-sections.compact.json", "CATALOG-COUNT",
                          f"totalCount={sec.get('totalCount')} 与实际 {total} 不一致")
        seen = set()
        for g in sec.get("groups") or []:
            for n in g.get("designations") or []:
                if n in seen:
                    reporter.fail(res / "catalog-sections.compact.json", "CATALOG-DUP", f"型钢代号重复：{n}")
                seen.add(n)
    except Exception as ex:
        reporter.fail(res / "catalog-sections.compact.json", "CATALOG-001", f"型钢目录解析失败：{ex}")
    try:
        bolts, _ = load_json(res / "catalog-bolts.compact.json")
        bl = bolts.get("bolts") or []
        designations = {b.get("designation") for b in bl if isinstance(b, dict)}
        if bolts.get("totalCount") != len(bl):
            reporter.fail(res / "catalog-bolts.compact.json", "CATALOG-COUNT",
                          f"totalCount={bolts.get('totalCount')} 与实际 {len(bl)} 不一致")
        if len(designations) != len(bl):
            reporter.fail(res / "catalog-bolts.compact.json", "CATALOG-DUP", "螺栓规格存在重复")
        catalog_bolts = designations
    except Exception as ex:
        reporter.fail(res / "catalog-bolts.compact.json", "CATALOG-001", f"螺栓目录解析失败：{ex}")

    if validator is not None and schema is not None:
        try:
            st_enum = set(schema["properties"]["structures"]["items"]["properties"]["structureType"]["enum"])
            expected = enum_structs | set(((contract or {}).get("explicitStructureTypes") or {}).keys())
            missing, extra = expected - st_enum, st_enum - expected
            if missing:
                reporter.fail(schema_path.relative_to(repo), "SCHEMA-CAP", f"Schema 缺少能力清单结构类型：{sorted(missing)[:10]}")
            if extra:
                reporter.fail(schema_path.relative_to(repo), "SCHEMA-CAP", f"Schema 含能力清单外结构类型：{sorted(extra)[:10]}")
        except Exception:
            pass
    return validator, catalog_sections, catalog_bolts, contract


RENDER_RECEIPT_FIELDS = ("renderBackend", "parts", "triangles", "sourceSha256")
MANDATORY_RENDER_BACKEND = "workbench.viewport.render_png"


def check_render_receipt(dsl_path: Path, png_path: Path, repo: Path, reporter: Reporter):
    """强制渲染回执校验：PNG 必须由 workbench.render_png 从该 DSL 真实重建后生成。

    已有回执但字段缺失、后端不是 workbench.viewport.render_png、或源 SHA-256
    与当前 DSL 不一致，一律 FAIL（可识破 matplotlib/PIL 简化渲染、伪造回执与改图不重出图）。
    缺少回执由 check_library_images 汇总处理，避免逐文件刷屏。
    """
    rel = dsl_path.relative_to(repo) if dsl_path.is_relative_to(repo) else dsl_path
    receipt = dsl_path.with_name(dsl_path.name[:-len(".dsl.json")] + ".render.json")
    try:
        data = json.loads(receipt.read_text(encoding="utf-8-sig"))
    except Exception as ex:
        reporter.fail(rel, "IMAGE-RECEIPT-INVALID", f"渲染回执无法解析：{ex}")
        return
    if not isinstance(data, dict):
        reporter.fail(rel, "IMAGE-RECEIPT-INVALID", "渲染回执顶层必须为对象")
        return
    missing = [k for k in RENDER_RECEIPT_FIELDS if not data.get(k)]
    if missing:
        reporter.fail(rel, "IMAGE-RECEIPT-INVALID", f"渲染回执缺少字段：{missing}")
        return
    backend = str(data.get("renderBackend") or "")
    if MANDATORY_RENDER_BACKEND not in backend:
        reporter.fail(rel, "IMAGE-RECEIPT-BACKEND",
                      f"预览图非 workbench 真实重建渲染：{backend!r}；"
                      "禁止 matplotlib / PIL 线框 / 简化解析体或手写投影出图")
    actual = hashlib.sha256(dsl_path.read_bytes()).hexdigest()
    if str(data.get("sourceSha256")) != actual:
        reporter.fail(rel, "IMAGE-RECEIPT-STALE",
                      "预览图回执与当前 DSL SHA256 不一致（修改 DSL 后未重新出图）")
    if png_path.is_file() and isinstance(data.get("pngBytes"), int):
        size = png_path.stat().st_size
        if data["pngBytes"] != size:
            reporter.warn(rel, "IMAGE-RECEIPT-SIZE",
                          f"PNG 实际字节 {size} 与回执 {data['pngBytes']} 不一致")


def check_library_images(dsl_root: Path, repo: Path, reporter: Reporter, strict_render: bool = False):
    """每个内置 DSL 必须配套同名 PNG 预览图 + 渲染回执，且 library-root.txt 清单项必须齐全。"""
    no_receipt = []
    for path in sorted(dsl_root.rglob("*.dsl.json")):
        rel = path.relative_to(repo) if path.is_relative_to(repo) else path
        png = path.with_name(path.name[:-len(".dsl.json")] + ".png")
        if not png.is_file():
            reporter.fail(rel, "IMAGE-MISSING", f"缺少配套预览图：{png.name}")
            continue
        raw = png.read_bytes()
        if len(raw) < 1000 or raw[:8] != b"\x89PNG\r\n\x1a\n":
            reporter.fail(rel, "IMAGE-INVALID", f"预览图无效或损坏：{png.name}")
            continue
        receipt = path.with_name(path.name[:-len(".dsl.json")] + ".render.json")
        if not receipt.is_file():
            no_receipt.append(rel)
            continue
        check_render_receipt(path, png, repo, reporter)
    if no_receipt:
        sample = "、".join(str(x) for x in no_receipt[:3])
        msg = (f"{len(no_receipt)} 份 DSL 尚无渲染回执（必须用 tools/render_preview.py 出图）；"
               f"示例：{sample}")
        root_rel = dsl_root.relative_to(repo) if dsl_root.is_relative_to(repo) else dsl_root
        if strict_render:
            reporter.fail(root_rel, "IMAGE-NO-RECEIPT", msg)
        else:
            reporter.warn(root_rel, "IMAGE-NO-RECEIPT-SUMMARY", msg)
    manifest = dsl_root / "library-root.txt"
    if manifest.is_file():
        for line in manifest.read_text(encoding="utf-8-sig").splitlines():
            entry = line.strip()
            if not entry or entry.startswith("#"):
                continue
            path = dsl_root / entry
            rel = path.relative_to(repo) if path.is_relative_to(repo) else path
            if not path.is_file():
                reporter.fail(rel, "LIBRARY-MISSING", "library-root.txt 清单项不存在")
            elif not path.with_name(path.name[:-len(".dsl.json")] + ".png").is_file():
                reporter.fail(rel, "IMAGE-MISSING", "library-root.txt 清单项缺少配套 PNG")
    # 打包产物同步校验：若存在 bundle Contents/Library/Dsl 则图片数量必须与 DSL 一致
    bundled = repo / "dist" / "SteelStructureSuite.bundle" / "Contents" / "Library" / "Dsl"
    if bundled.is_dir():
        dsl_count = len(list(bundled.rglob("*.dsl.json")))
        png_count = len(list(bundled.rglob("*.png")))
        if png_count < dsl_count:
            reporter.fail("dist/SteelStructureSuite.bundle/Contents/Library/Dsl", "PACKAGE-IMAGE-MISSING",
                          f"打包目录图片数量不足：dsl={dsl_count}, png={png_count}")


def check_library(repo: Path, validator, catalog_sections, catalog_bolts, contract,
                  fix: bool, reporter: Reporter, include_examples=True, strict_render=False):
    if include_examples:
        ex_dir = repo / "skills" / "steelstructure-dsl" / "resources"
        for ex in sorted(ex_dir.glob("example*.dsl.json")):
            check_dsl_file(ex, repo, validator, catalog_sections, catalog_bolts, contract, fix, reporter)
    dsl_root = repo / "dsl"
    if not dsl_root.exists():
        return
    check_library_images(dsl_root, repo, reporter, strict_render=strict_render)
    for path in sorted(dsl_root.rglob("*.dsl.json")):
        check_dsl_file(path, repo, validator, catalog_sections, catalog_bolts, contract, fix, reporter)
    for path in sorted(dsl_root.rglob("*.parameters.json")):
        source = path.with_name(path.name[:-len(".parameters.json")] + ".dsl.json")
        check_recipe(path, source, repo, fix, reporter)


def check_geometry_supported(repo: Path, paths, reporter: Reporter):
    sys.path.insert(0, str(repo / "workbench"))
    try:
        from workbench import dsl as wb_dsl
    except Exception as ex:
        reporter.fail("workbench", "GEOM-IMPORT", f"无法导入工作台几何引擎：{ex}")
        return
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


def check_connectivity_gate(repo: Path, paths, threshold: float, reporter: Reporter):
    """真实表面连通性硬门禁（基于 Manifold solid.min_gap，禁止 AABB 零干涉假通过）。"""
    tools_dir = str(repo / "tools")
    if tools_dir not in sys.path:
        sys.path.insert(0, tools_dir)
    wb_dir = str(repo / "workbench")
    if wb_dir not in sys.path:
        sys.path.insert(0, wb_dir)
    try:
        import scan_dsl_connectivity as conn_gate
    except Exception as ex:
        reporter.fail("tools/scan_dsl_connectivity.py", "CONN-IMPORT", f"无法加载真实连通性门禁：{ex}")
        return
    for path in paths:
        rel = path.relative_to(repo) if path.is_relative_to(repo) else path
        rec = conn_gate.scan_file(path, gap_threshold=threshold)
        if rec.get("status") == "unsupported":
            reporter.info(rel, "CONN-SKIP", f"工作台不支持该 DSL 特性，跳过连通性门禁：{rec.get('error', '')}")
        elif rec.get("status") == "build_error":
            reporter.fail(rel, "CONN-BUILD", f"连通性门禁重建失败：{rec.get('error', '')}")
        elif not rec.get("pass"):
            reporter.fail(
                rel,
                "GEOM-CONNECTIVITY",
                f"真实表面连通性未通过：components={rec.get('components')}, "
                f"isolated={rec.get('isolated_count')}, max_real_gap_mm={rec.get('max_real_gap_mm')}, "
                f"declared_failures={len(rec.get('declared_contact_failures') or [])}, "
                f"interference={rec.get('interference')}",
            )


def main(argv=None):
    parser = argparse.ArgumentParser(description="SteelStructureSuite DSL Skills 严格自检与修复")
    parser.add_argument("--root", default="", help="仓库根目录（默认自动定位）")
    parser.add_argument("--scope", choices=("all", "skills", "dsl", "examples"), default="all")
    parser.add_argument("--fix", action="store_true", help="自动修复可安全修复项")
    parser.add_argument("--geometry", action="store_true", help="额外调用 workbench 执行 Manifold 重建校验")
    parser.add_argument("--connectivity", action="store_true", help="执行基于 Manifold solid.min_gap 的真实表面连通性硬门禁")
    parser.add_argument("--connectivity-threshold", type=float, default=1.0, help="真实表面连通性间隙阈值 mm（默认 1.0）")
    parser.add_argument("--strict-render", action="store_true",
                        help="强制要求每份 DSL 具备 tools/render_preview.py 生成的渲染回执（缺回执即 FAIL）")
    parser.add_argument("--json-report", default="", help="输出 JSON 报告路径")
    args = parser.parse_args(argv)

    repo = Path(args.root).resolve() if args.root else Path(__file__).resolve().parents[3]
    reporter = Reporter()
    validator = catalog_sections = catalog_bolts = contract = None
    if args.scope in ("all", "skills", "examples", "dsl"):
        result = check_resources(repo, args.fix, reporter)
        if result:
            validator, catalog_sections, catalog_bolts, contract = result
    if contract is None:
        contract = dv.load_contract(repo / "skills" / "steelstructure-dsl" / "resources")
    if args.scope in ("all", "dsl", "examples"):
        check_library(repo, validator, catalog_sections, catalog_bolts, contract, args.fix, reporter,
                      include_examples=args.scope in ("all", "examples", "skills"),
                      strict_render=args.strict_render)
    if args.geometry:
        targets = []
        if args.scope in ("all", "examples"):
            targets += sorted((repo / "skills" / "steelstructure-dsl" / "resources").glob("example*.dsl.json"))
        if args.scope in ("all", "dsl"):
            targets += sorted((repo / "dsl").rglob("*.dsl.json"))
        check_geometry_supported(repo, targets, reporter)
    if args.connectivity:
        conn_targets = []
        if args.scope in ("all", "examples"):
            conn_targets += sorted((repo / "skills" / "steelstructure-dsl" / "resources").glob("example*.dsl.json"))
        if args.scope in ("all", "dsl"):
            conn_targets += sorted((repo / "dsl").rglob("*.dsl.json"))
        check_connectivity_gate(repo, conn_targets, args.connectivity_threshold, reporter)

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
            "ok": not fails, "fixedCount": len(reporter.fixed),
            "failCount": len(fails), "warnCount": len(warns), "infoCount": len(infos),
            "fixed": [str(i) for i in reporter.fixed],
            "issues": [str(i) for i in reporter.issues],
        }
        Path(args.json_report).write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"\n自检完成：FAIL={len(fails)}, WARN={len(warns)}, INFO={len(infos)}, FIXED={len(reporter.fixed)}")
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
