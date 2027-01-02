#!/usr/bin/env python3
"""Clean, sync, and verify C51/C52/C53 .parameters.json against real build_file + upgraded dsl_validate.py."""
from __future__ import annotations

import hashlib
import json
import math
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "workbench"))
sys.path.insert(0, str(ROOT / "skills/steelstructure-dsl/tools"))

from dsl_validate import validate_dsl_file
from workbench import dsl
from workbench.connectivity import compute_model_connectivity


def read_target(node: dict, target: str):
    p = node.get("placement") or {}
    o = p.get("origin") or [None, None, None]
    if target == "originX":
        return o[0]
    if target == "originY":
        return o[1]
    if target == "originZ":
        return o[2]
    if target == "rotationDeg":
        return p.get("rotationDeg")
    if target == "profileRevolution.radiusMm":
        return (node.get("profileRevolution") or {}).get("radiusMm")
    if target == "profileRevolution.sweepDeg":
        return (node.get("profileRevolution") or {}).get("sweepDeg")
    if target == "profileExtrusion.lengthMm":
        return (node.get("profileExtrusion") or {}).get("lengthMm")
    if target == "ellipsoidalHead.diameterMm":
        return (node.get("ellipsoidalHead") or {}).get("diameterMm")
    if target == "ellipsoidalHead.riseMm":
        return (node.get("ellipsoidalHead") or {}).get("riseMm")
    if target == "ellipsoidalHead.wallThicknessMm":
        return (node.get("ellipsoidalHead") or {}).get("wallThicknessMm")
    if target == "sphericalCap.baseDiameterMm":
        return (node.get("sphericalCap") or {}).get("baseDiameterMm")
    if target == "sphericalCap.riseMm":
        return (node.get("sphericalCap") or {}).get("riseMm")
    if target == "sphericalCap.wallThicknessMm":
        return (node.get("sphericalCap") or {}).get("wallThicknessMm")
    return None


def main():
    names = [
        "C51_Vertical_Steel_Storage_Tank_1_3m3",
        "C52_Horizontal_Steel_Storage_Tank_5_100m3",
        "C53_Dome_Roof_Steel_Storage_Tank_60_10000m3",
    ]
    for name in names:
        dsl_path = ROOT / f"dsl/通用工程钢构/03_工业设备与管廊/{name}.dsl.json"
        param_path = ROOT / f"dsl/通用工程钢构/03_工业设备与管廊/{name}.parameters.json"
        doc = json.loads(dsl_path.read_text(encoding="utf-8"))
        pd = json.loads(param_path.read_text(encoding="utf-8"))

        nodes = {s["id"]: s for s in doc.get("structures", []) if "id" in s}
        pdefs = {}
        for prm in pd.get("parameters", []):
            pname = prm.get("name")
            if pname and prm.get("defaultValue") is not None:
                try:
                    pdefs[pname] = float(prm["defaultValue"])
                except (TypeError, ValueError):
                    pass

        cleaned = []
        seen = set()
        dropped_missing = 0
        dropped_dup = 0
        dropped_bad_term = 0
        synced_const = 0

        for b in pd.get("bindings", []):
            nid = b.get("nodeId")
            tgt = b.get("target") or ""
            if nid not in nodes:
                dropped_missing += 1
                continue
            key = (nid, tgt)
            if key in seen:
                dropped_dup += 1
                continue
            terms = b.get("terms") or []
            bad = False
            for t in terms:
                pname = t.get("parameter") if isinstance(t, dict) else None
                coef = t.get("coefficient") if isinstance(t, dict) else None
                if pname not in pdefs or not isinstance(coef, (int, float)) or not math.isfinite(coef) or abs(coef) > 1e6:
                    bad = True
                    break
            if bad:
                dropped_bad_term += 1
                continue
            # Also drop direct parameter binding referencing missing param
            if b.get("parameter") and b["parameter"] not in pdefs:
                dropped_bad_term += 1
                continue

            # Sync constant if affine
            if not b.get("parameter") and terms:
                sv = read_target(nodes[nid], tgt)
                if isinstance(sv, (int, float)):
                    lin = sum(pdefs[t["parameter"]] * float(t["coefficient"]) for t in terms)
                    cur_c = float(b.get("constant") or 0.0)
                    if abs(float(sv) - (cur_c + lin)) > 1e-7:
                        b["constant"] = round(float(sv) - lin, 10)
                        synced_const += 1
            seen.add(key)
            cleaned.append(b)

        pd["bindings"] = cleaned
        # Ensure contacts only reference surviving nodes
        if "contacts" in pd and isinstance(pd["contacts"], list):
            new_contacts = []
            for c in pd["contacts"]:
                if isinstance(c, list) and len(c) >= 2:
                    if str(c[0]).split("/")[0] in nodes and str(c[1]).split("/")[0] in nodes:
                        new_contacts.append(c)
                elif isinstance(c, dict):
                    a = str(c.get("a", "")).split("/")[0]
                    b = str(c.get("b", "")).split("/")[0]
                    if (not a or a in nodes) and (not b or b in nodes):
                        new_contacts.append(c)
            pd["contacts"] = new_contacts
        # Ensure all preset values are invariant strings
        for pr in pd.get("presets", []):
            vals = pr.get("values", {})
            for k, v in list(vals.items()):
                if not isinstance(v, str):
                    vals[k] = f"{v:g}" if isinstance(v, (int, float)) else str(v)

        pd["sourceSha256"] = hashlib.sha256(dsl_path.read_bytes()).hexdigest()
        param_path.write_text(json.dumps(pd, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

        rep = validate_dsl_file(str(dsl_path))
        codes = Counter(getattr(i, "code", "?") for i in rep.issues)
        print(f"\n=== {name} ===")
        print(f"  cleaned: kept={len(cleaned)} dropped_missing={dropped_missing} dropped_dup={dropped_dup} dropped_bad_term={dropped_bad_term} synced_const={synced_const}")
        print(f"  dsl_validate: total={len(rep.issues)} codes={dict(codes)}")

        # Real build_file (default)
        try:
            m = dsl.build_file(str(dsl_path))
            c = compute_model_connectivity(m)
            print(f"  build_file(default): OK! parts={c['parts']} comps={c['components']} iso={c['isolated_count']} intf={c['interference']} pass={c['pass']}")
        except Exception as exc:
            print(f"  build_file(default): ERR! {type(exc).__name__}: {exc}")


if __name__ == "__main__":
    main()
