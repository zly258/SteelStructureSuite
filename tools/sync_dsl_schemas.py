#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only
"""DSL Schema 单一真源（SSOT）同步与一致性门禁工具。

权威来源：
  SteelStructureSuite/Services/Dsl/DslCapabilityCatalogExporter.cs
    - ExportDslSchemaJson()                -> dsl-v1.0.schema.json
    - ExportAssemblyParametersSchemaJson() -> assembly-parameters-v2.schema.json

同步目标（禁止手工修改副本）：
  - skills/steelstructure-dsl/resources/dsl-v1.0.schema.json
  - workbench/workbench/resources/dsl-v1.0.schema.json
  - skills/steelstructure-dsl/resources/assembly-parameters-v2.schema.json
  - workbench/workbench/resources/assembly-parameters-v2.schema.json

用法：
  python tools/sync_dsl_schemas.py --check   # 校验 C# 权威源、两处副本与 Python 字段契约一致
  python tools/sync_dsl_schemas.py --sync    # 从 C# 权威源重新生成并同步到两处资源副本
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EXPORTER_CS = ROOT / "SteelStructureSuite/Services/Dsl/DslCapabilityCatalogExporter.cs"
VALIDATOR_CS = ROOT / "SteelStructureSuite/Domain/Dsl/DslStrictFieldValidator.cs"
ASSEMBLY_PARAMS_CS = ROOT / "SteelStructureSuite/Services/Dsl/DslAssemblyParameters.cs"
ASSEMBLY_PARAMS_PY = ROOT / "workbench/workbench/assembly_parameters.py"
PROFILE_REV_PY = ROOT / "workbench/workbench/profile_revolution.py"

DSL_SCHEMA_COPIES = (
    ROOT / "skills/steelstructure-dsl/resources/dsl-v1.0.schema.json",
    ROOT / "workbench/workbench/resources/dsl-v1.0.schema.json",
)
AP_SCHEMA_COPIES = (
    ROOT / "skills/steelstructure-dsl/resources/assembly-parameters-v2.schema.json",
    ROOT / "workbench/workbench/resources/assembly-parameters-v2.schema.json",
)
CONTRACT_COPIES = (
    ROOT / "skills/steelstructure-dsl/resources/dsl-validation-contract.json",
    ROOT / "workbench/workbench/resources/dsl-validation-contract.json",
)

EXPLICIT_STRUCTURE_TYPES = [
    "ProfileExtrusion",
    "ProfileRevolution",
    "SphericalJoint",
    "SphericalCap",
    "EllipsoidalHead",
    "WeldedGratingPanel",
    "CircularTubePath",
    "ClippedSteelStock",
    "TankShell",
    "TankSpiralStair",
    "TankRoofPlatform",
    "SaddleSupport",
]
EXPLICIT_CONNECTION_TYPES = ["ThroughBolt"]


def _normalize_lf(text: str) -> str:
    return text.replace("\r\n", "\n").rstrip("\n") + "\n"


def _parse_cs_enum_names(enum_name: str) -> list[str]:
    """按 .NET Enum.GetNames 的数值排序规则解析 C# 枚举名。"""
    pattern = re.compile(rf"\bpublic\s+enum\s+{re.escape(enum_name)}\s*\{{(.*?)\}}", re.S)
    for cs_file in sorted((ROOT / "SteelStructureSuite").rglob("*.cs")):
        txt = cs_file.read_text(encoding="utf-8-sig", errors="ignore")
        match = pattern.search(txt)
        if not match:
            continue
        body = re.sub(r"//.*", "", match.group(1))
        body = re.sub(r"/\*.*?\*/", "", body, flags=re.S)
        cur = -1
        items: list[tuple[int, str]] = []
        for raw_part in body.split(","):
            part = raw_part.strip()
            if not part:
                continue
            if "=" in part:
                name, val = part.split("=", 1)
                cur = int(val.strip(), 0)
                items.append((cur, name.strip()))
            else:
                cur += 1
                items.append((cur, part))
        items.sort(key=lambda item: item[0])
        return [name for _, name in items]
    raise RuntimeError(f"无法在 C# 源码中找到枚举 {enum_name}")


def _unescape_cs_verbatim(body: str) -> str:
    return body.replace('""', '"').replace("\r\n", "\n")


def _extract_method_body(src: str, method_name: str) -> str:
    marker = f"public static string {method_name}()"
    idx = src.find(marker)
    if idx < 0:
        raise RuntimeError(f"在 {EXPORTER_CS} 中未找到 {marker}")
    brace = src.find("{", idx)
    if brace < 0:
        raise RuntimeError(f"无法解析 {method_name} 方法体")
    depth = 0
    in_verbatim = False
    in_string = False
    i = brace
    n = len(src)
    while i < n:
        ch = src[i]
        if in_verbatim:
            if ch == '"':
                if i + 1 < n and src[i + 1] == '"':
                    i += 2
                    continue
                in_verbatim = False
        elif in_string:
            if ch == "\\":
                i += 2
                continue
            if ch == '"':
                in_string = False
        else:
            if ch == "@" and i + 1 < n and src[i + 1] == '"':
                in_verbatim = True
                i += 2
                continue
            if ch == '"':
                in_string = True
            elif ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    return src[brace + 1 : i]
        i += 1
    raise RuntimeError(f"方法 {method_name} 括号未闭合")


def _eval_enum_expr(expr: str) -> list[str]:
    expr = expr.strip()
    if expr.startswith("structNames.Concat"):
        return _parse_cs_enum_names("ParametricStructureType") + EXPLICIT_STRUCTURE_TYPES
    if expr.startswith("connNames.Concat"):
        return _parse_cs_enum_names("ConnectionType") + EXPLICIT_CONNECTION_TYPES
    m = re.match(r"Enum\.GetNames\(typeof\(([A-Za-z0-9_]+)\)\)$", expr)
    if m:
        return _parse_cs_enum_names(m.group(1))
    raise RuntimeError(f"无法解析 C# 枚举表达式：{expr}")


def export_dsl_schema_from_cs() -> str:
    """从 C# DslCapabilityCatalogExporter.ExportDslSchemaJson() 重建逐字节一致的 JSON 文本。"""
    src = EXPORTER_CS.read_text(encoding="utf-8-sig")
    body = _extract_method_body(src, "ExportDslSchemaJson")
    out: list[str] = []
    pos = 0
    n = len(body)
    while pos < n:
        idx_append = body.find('sb.Append(@"', pos)
        idx_enum = body.find("AppendIndentedJsonStringArray(sb,", pos)
        candidates = [x for x in (idx_append, idx_enum) if x >= 0]
        if not candidates:
            break
        nxt = min(candidates)
        if nxt == idx_append:
            i = nxt + len('sb.Append(@"')
            buf: list[str] = []
            while i < n:
                if body[i] == '"':
                    if i + 1 < n and body[i + 1] == '"':
                        buf.append('"')
                        i += 2
                        continue
                    break
                buf.append(body[i])
                i += 1
            out.append("".join(buf).replace("\r\n", "\n"))
            pos = i + 1
        else:
            end_stmt = body.find(");", nxt)
            if end_stmt < 0:
                raise RuntimeError("AppendIndentedJsonStringArray 语句未闭合")
            call_args = body[nxt + len("AppendIndentedJsonStringArray(sb,") : end_stmt].strip()
            expr, indent_str = call_args.rsplit(",", 1)
            indent = " " * int(indent_str.strip())
            items = _eval_enum_expr(expr)
            out.append("\n".join(f'{indent}"{item}"' + ("," if k < len(items) - 1 else "") for k, item in enumerate(items)))
            pos = end_stmt + 2
    text = _normalize_lf("".join(out))
    json.loads(text)
    return text


def export_assembly_parameters_schema_from_cs() -> str:
    """从 C# DslCapabilityCatalogExporter.ExportAssemblyParametersSchemaJson() 重建逐字节一致的 JSON 文本。"""
    src = EXPORTER_CS.read_text(encoding="utf-8-sig")
    body = _extract_method_body(src, "ExportAssemblyParametersSchemaJson")
    start = body.find('return @"')
    if start < 0:
        raise RuntimeError("ExportAssemblyParametersSchemaJson 缺少 verbatim JSON 字面量")
    i = start + len('return @"')
    buf: list[str] = []
    n = len(body)
    while i < n:
        if body[i] == '"':
            if i + 1 < n and body[i + 1] == '"':
                buf.append('"')
                i += 2
                continue
            break
        buf.append(body[i])
        i += 1
    text = _normalize_lf("".join(buf).replace("\r\n", "\n"))
    json.loads(text)
    return text


def _parse_cs_allowed_keys(var_name: str) -> set[str]:
    src = VALIDATOR_CS.read_text(encoding="utf-8-sig")
    m = re.search(rf"AllowedKeys\s+{re.escape(var_name)}\s*=\s*A\((.*?)\);", src, re.S)
    if not m:
        raise RuntimeError(f"未在 {VALIDATOR_CS} 中找到 {var_name}")
    return set(re.findall(r'"([^"]+)"', m.group(1)))


def check_all() -> list[str]:
    errors: list[str] = []
    cs_dsl_text = export_dsl_schema_from_cs()
    cs_dsl_obj = json.loads(cs_dsl_text)
    cs_ap_text = export_assembly_parameters_schema_from_cs()
    cs_ap_obj = json.loads(cs_ap_text)

    for copy_path in DSL_SCHEMA_COPIES:
        if not copy_path.is_file():
            errors.append(f"缺少 DSL Schema 副本：{copy_path.relative_to(ROOT)}")
            continue
        disk_text = _normalize_lf(copy_path.read_text(encoding="utf-8-sig"))
        if json.loads(disk_text) != cs_dsl_obj:
            errors.append(f"{copy_path.relative_to(ROOT)} 与 C# DslCapabilityCatalogExporter 结构不一致")
        elif disk_text != cs_dsl_text:
            errors.append(f"{copy_path.relative_to(ROOT)} 与 C# DslCapabilityCatalogExporter 文本格式不一致（请运行 --sync）")

    for copy_path in AP_SCHEMA_COPIES:
        if not copy_path.is_file():
            errors.append(f"缺少参数化配方 Schema 副本：{copy_path.relative_to(ROOT)}")
            continue
        disk_text = _normalize_lf(copy_path.read_text(encoding="utf-8-sig"))
        if json.loads(disk_text) != cs_ap_obj:
            errors.append(f"{copy_path.relative_to(ROOT)} 与 C# ExportAssemblyParametersSchemaJson 结构不一致")
        elif disk_text != cs_ap_text:
            errors.append(f"{copy_path.relative_to(ROOT)} 与 C# ExportAssemblyParametersSchemaJson 文本格式不一致（请运行 --sync）")

    # 关键字段契约检查
    root_props = cs_dsl_obj["properties"]
    if "dslVersion" not in root_props or "schemaVersion" in root_props:
        errors.append("DSL Schema 顶层版本字段必须唯一使用 dslVersion，禁止 schemaVersion")

    struct_props = root_props["structures"]["items"]["properties"]
    for head_key in ("ellipsoidalHead", "sphericalCap"):
        props = struct_props[head_key]["properties"]
        if "riseMm" not in props or "crownHeightMm" in props:
            errors.append(f"{head_key} 必须统一使用 riseMm，禁止 crownHeightMm")

    # ProfileRevolution 三端字段对齐：C# DslStrictFieldValidator / Schema / Python profile_revolution.py
    cs_rev_keys = _parse_cs_allowed_keys("ProfileRevolutionKeys")
    schema_rev_keys = set(struct_props["profileRevolution"]["properties"].keys())
    if cs_rev_keys != schema_rev_keys:
        errors.append(f"ProfileRevolution 字段不一致：C#={sorted(cs_rev_keys)} vs Schema={sorted(schema_rev_keys)}")
    sys.path.insert(0, str(ROOT / "workbench"))
    from workbench import profile_revolution as pr_mod
    py_rev_keys = set(pr_mod.ALLOWED_SPEC_KEYS)
    if cs_rev_keys != py_rev_keys:
        errors.append(f"ProfileRevolution 字段不一致：C#={sorted(cs_rev_keys)} vs Python={sorted(py_rev_keys)}")

    # 校验契约副本一致性：C# DslCapabilityCatalogExporter.ExportValidationContractJson() 为唯一权威源，
    # 此处校验两份静态副本一致且其字段白名单与已导出的 DSL Schema 对齐。
    contract_objs = []
    for copy_path in CONTRACT_COPIES:
        if not copy_path.is_file():
            errors.append(f"缺少校验契约副本：{copy_path.relative_to(ROOT)}")
            continue
        try:
            contract_objs.append((copy_path, json.loads(copy_path.read_text(encoding="utf-8-sig"))))
        except Exception as ex:
            errors.append(f"{copy_path.relative_to(ROOT)} 解析失败：{ex}")
    if len(contract_objs) == 2 and contract_objs[0][1] != contract_objs[1][1]:
        errors.append("Skills 与 workbench 校验契约副本不一致，请从 C# DslCapabilityCatalogExporter 重新导出")
    if contract_objs:
        contract_obj = contract_objs[0][1]
        allowed = contract_obj.get("allowedKeys") or {}
        explicit_types = contract_obj.get("explicitStructureTypes") or {}
        schema_struct_props = struct_props
        for type_name, field_name in explicit_types.items():
            if field_name not in schema_struct_props:
                errors.append(f"校验契约 explicitStructureTypes.{type_name} 对应字段 {field_name} 不在 Schema 中")
                continue
            if field_name not in (allowed.get("structure") or []):
                errors.append(f"校验契约 structure 白名单缺少显式原语字段 {field_name}")
            contract_keys = set(allowed.get(field_name) or [])
            schema_keys = set(schema_struct_props[field_name].get("properties", {}).keys())
            if contract_keys != schema_keys:
                errors.append(
                    f"校验契约 {field_name} 字段白名单与 Schema 不一致："
                    f"contract={sorted(contract_keys)} vs schema={sorted(schema_keys)}"
                )
        for field_name in ("tankShell", "tankSpiralStair", "tankRoofPlatform", "saddleSupport"):
            if field_name not in explicit_types.values():
                errors.append(f"校验契约 explicitStructureTypes 缺少新显式原语 {field_name}")

    # assembly-parameters-v2 顶层字段白名单三端对齐：C# DslAssemblyParameters / Schema / Python assembly_parameters.py
    ap_schema_keys = set(cs_ap_obj["properties"].keys())
    ap_cs_src = ASSEMBLY_PARAMS_CS.read_text(encoding="utf-8-sig")
    m_cs = re.search(r'Keys\(root,"([^"]+)"\);', ap_cs_src)
    if not m_cs:
        errors.append("无法在 DslAssemblyParameters.cs 解析配方顶层字段白名单")
    else:
        ap_cs_keys = set(m_cs.group(1).split())
        if ap_cs_keys != ap_schema_keys:
            errors.append(f"assembly-parameters-v2 顶层字段不一致：C#={sorted(ap_cs_keys)} vs Schema={sorted(ap_schema_keys)}")
    ap_py_src = ASSEMBLY_PARAMS_PY.read_text(encoding="utf-8-sig")
    m_py = re.search(r'_keys\(recipe,"([^"]+)"\)', ap_py_src)
    if not m_py:
        errors.append("无法在 workbench/workbench/assembly_parameters.py 解析配方顶层字段白名单")
    else:
        ap_py_keys = set(m_py.group(1).split())
        if ap_py_keys != ap_schema_keys:
            errors.append(f"assembly-parameters-v2 顶层字段不一致：Python={sorted(ap_py_keys)} vs Schema={sorted(ap_schema_keys)}")
    for req_key in ("presets", "visibilityRules"):
        if req_key not in ap_schema_keys:
            errors.append(f"assembly-parameters-v2 顶层字段缺少 {req_key}")

    return errors


def sync_all() -> None:
    cs_dsl_text = export_dsl_schema_from_cs()
    cs_ap_text = export_assembly_parameters_schema_from_cs()
    for copy_path in DSL_SCHEMA_COPIES:
        copy_path.write_text(cs_dsl_text, encoding="utf-8", newline="\n")
    for copy_path in AP_SCHEMA_COPIES:
        copy_path.write_text(cs_ap_text, encoding="utf-8", newline="\n")


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="从 C# 权威导出器同步/校验 DSL 与参数化配方 JSON Schema")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--check", action="store_true", help="校验 C# 权威源、两处副本与 Python 字段契约一致（默认）")
    group.add_argument("--sync", action="store_true", help="从 C# 权威源同步写入 skills 与 workbench 资源副本")
    args = parser.parse_args(argv)

    if args.sync:
        sync_all()
        errors = check_all()
        if errors:
            for err in errors:
                print(f"[SCHEMA-FAIL] {err}", file=sys.stderr)
            return 1
        print("[SCHEMA-SYNC-OK] 已从 C# DslCapabilityCatalogExporter.cs 同步两份 Schema 到 skills 与 workbench 资源目录。")
        return 0

    errors = check_all()
    if errors:
        for err in errors:
            print(f"[SCHEMA-FAIL] {err}", file=sys.stderr)
        return 1
    print("[SCHEMA-CHECK-OK] C# 导出器、skills/workbench 两份 Schema 副本及三端字段契约全部一致。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
