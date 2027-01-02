# SPDX-License-Identifier: GPL-3.0-only
"""Read native SteelStructureDSL v1 files. No CLI/.NET dependency at runtime."""
from . import engine as e, native_dsl_extended as nd, native_extended as ne
from .geometry import *
from .native_cryogenic import build_cryogenic
from . import assembly_parameters as ap
from pathlib import Path
from types import SimpleNamespace
from functools import lru_cache
import json, math, hashlib

_SHARED_VALIDATOR = None


def _shared_validator():
    """加载 Skills 目录下的共享校验内核 dsl_validate.py（与 selfcheck.py 同一份代码）。"""
    global _SHARED_VALIDATOR
    if _SHARED_VALIDATOR is None:
        import importlib.util
        path = Path(__file__).resolve().parents[2] / "skills" / "steelstructure-dsl" / "tools" / "dsl_validate.py"
        if not path.is_file():
            raise RuntimeError(f"缺少共享 DSL 校验模块：{path}")
        spec = importlib.util.spec_from_file_location("ss_dsl_validate", path)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        _SHARED_VALIDATOR = module
    return _SHARED_VALIDATOR


def _skill_resources_dir():
    return Path(__file__).resolve().parents[2] / "skills" / "steelstructure-dsl" / "resources"


def _raise_precheck_failures(issues):
    dv = _shared_validator()
    fails = [i for i in issues if i.severity == dv.FAIL]
    if fails:
        lines = [str(i) for i in fails[:80]]
        if len(fails) > 80:
            lines.append(f"... 共 {len(fails)} 项错误，请修正后重试")
        raise ValueError("DSL 严格预检未通过（字段路径 / 规则 / 说明）：\n" + "\n".join(lines))


def precheck_file(path, progress=None):
    """打开/导出一份 DSL 前运行与 skills/tools/selfcheck.py 相同的共享严格预检。"""
    dv = _shared_validator()
    res = _skill_resources_dir()
    if progress:
        progress("DSL 契约预检", 0, 0)
    contract = dv.load_contract(res)
    port = dv.compile_schema(dv.load_schema(res, contract))
    reporter = dv.validate_dsl_file(path, contract=contract, schema_validator=port,
                                    catalog_sections=dv.load_catalog_sections(res))
    _raise_precheck_failures(reporter.issues)
    return reporter.issues


def precheck_document(doc, progress=None):
    """对内存中的 DSL 文档（如另存/导出生成结果）运行同一套共享严格预检。"""
    dv = _shared_validator()
    res = _skill_resources_dir()
    if progress:
        progress("DSL 契约预检", 0, 0)
    contract = dv.load_contract(res)
    port = dv.compile_schema(dv.load_schema(res, contract))
    reporter = dv.validate_dsl_document(doc, contract=contract, schema_validator=port,
                                        catalog_sections=dv.load_catalog_sections(res))
    _raise_precheck_failures(reporter.issues)
    return reporter.issues

@lru_cache(maxsize=1)
def presets():return json.loads((ROOT/"engineering-presets.json").read_text(encoding="utf-8"))
@lru_cache(maxsize=1)
def exclusions():return set(json.loads((ROOT/"section-override-exclusions.json").read_text(encoding="utf-8")))
GEO={"span":"Span","length":"Length","height":"Height","subHeight":"SubHeight","bayCount":"BayCount","wallThicknessMm":"WallThicknessMm","diameterMm":"DiameterMm","plateThicknessMm":"PlateThickness"}
SECS={"columnSection":"ColumnSection","beamSection":"BeamSection","braceSection":"BraceSection"}
OPTS={"spiralStepCount":"SpiralStepCount","spiralTreadMode":"SpiralTreadMode","spiralTreadDepth":"SpiralTreadDepth","spiralTreadThickness":"SpiralTreadThickness","spiralTreadLipHeight":"SpiralTreadLipHeight","spiralAngleLeg":"SpiralAngleLeg","spiralAngleThickness":"SpiralAngleThickness","rackTierCount":"RackTierCount","rackBraceMode":"RackBraceMode","baseType":"BaseType","sectionAlign":"SectionAlign","sectionOrientation":"SectionOrientation","planAlign":"PlanAlign","stairLayout":"StairLayout","supportRoot":"SupportRoot","supportInverted":"SupportInverted","pipeClamp":"PipeClamp","pipeNominalDia":"PipeNominalDia","pipeCount":"PipeCount","zoneBaysXText":"ZoneBaysXText","zoneBaysYText":"ZoneBaysYText","rackBaySpacingsText":"RackBaySpacingsText","pipeSpecsText":"PipeSpecsText","pipeSpacingsText":"PipeSpacingsText","stairTurnLeft":"StairTurnLeft","stairWellGap":"StairWellGap","skipStartPost":"SkipStartPost","endPointOffsetZ":"EndPointOffsetZ"}
CUT_OPTIONS={"startCutYawDeg":"StartCutYawDeg","startCutPitchDeg":"StartCutPitchDeg","endCutYawDeg":"EndCutYawDeg","endCutPitchDeg":"EndCutPitchDeg"}
MEMBER_OPTIONS={**CUT_OPTIONS,"sectionRollDeg":"SectionRollDeg","memberMachining":"MemberMachining","memberTaperEndDiameterMm":"MemberTaperEndDiameterMm"}
PLATE_OPTIONS={"plateShapeMode":"PlateShapeMode","plateOrientation":"PlateOrientation","plateSurfaceType":"PlateSurfaceType","plateContourSerialized":"PlateContourSerialized","plateBoltEnabled":"PlateBoltEnabled"}
STRICT={"mode":"strict","enforceConstructionBounds":True,"enforceEngineeringReview":True,"allowSectionFallback":False}

def _unique(pairs):
    result={}
    for k,v in pairs:
        if k in result:raise ValueError(f"DSL 键重复：{k}")
        result[k]=v
    return result
def read(path):
    def invalid(v):raise ValueError(f"DSL 不允许非有限数值 {v}")
    return json.loads(Path(path).read_text(encoding="utf-8-sig"),object_pairs_hook=_unique,parse_constant=invalid)
def _keys(obj,allowed,label):
    if not isinstance(obj,dict):raise ValueError(f"{label} 必须是对象")
    extra=set(obj)-set(allowed)
    if extra:
        hint=""
        if label=="structure" and ({"name","role"} & extra):
            hint="（构件名称/说明请写入 tag 字段，禁止写 name/role）"
        raise ValueError(f"{label} 未知属性：{', '.join(sorted(extra))}{hint}")
def is_extended(k):
    i=e.catalog()[k]["id"];return 52<=i<=59 or 79<=i<=155
def supports_file_type(k):
    return k in e.catalog() and (k == "PipeCryogenicInsulatedSupport" or is_extended(k) and (k in e.EXTENDED or k in nd.DIRECT) or not is_extended(k) and e.is_supported(k))

def decode(doc):
    _keys(doc,["$schema","dslVersion","minSuiteVersion","metadata","validationPolicy","customSections","axisGrids","gridModelings","structures","connections","assemblyGroups"],"DSL")
    if doc.get("dslVersion")!="1.0.0":raise ValueError("仅支持 SteelStructureDSL 1.0.0")
    units=doc.get("metadata",{}).get("units",{})
    for k,v in {"length":"mm","angle":"deg","force":"kN","moment":"kN*m"}.items():
        if k in units and units[k]!=v:raise ValueError(f"仅支持公制单位：{k}={v}")

    for k in ("axisGrids","gridModelings","connections","assemblyGroups"):
        if doc.get(k) not in (None,[]):raise NotImplementedError("工作台支持独立世界坐标构件，不解析轴网、连接节点或编组")
    sts=doc.get("structures")
    if not isinstance(sts,list) or len(sts)!=1:raise ValueError("DSL 必须有且仅有一个 structures 项")
    s=sts[0]
    _keys(s,["id","tag","structureType","placement","geometry","sections","material","decomposeToMembers","options","engineering","profileExtrusion","profileRevolution","sphericalJoint","sphericalCap","ellipsoidalHead","weldedGratingPanel","circularTubePath","clippedSteelStock","tankShell","tankSpiralStair","tankRoofPlatform","saddleSupport","trimToHost","hostConstraint","pattern"],"structure")
    if not isinstance(s.get("id"),str) or not s["id"].strip():raise ValueError("缺少构件 id")
    key=s.get("structureType")
    if key=="TankShell":
        from .tank_shell import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="TankSpiralStair":
        from .tank_spiral_stair import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="TankRoofPlatform":
        from .tank_roof_platform import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="SaddleSupport":
        from .saddle_support import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="EllipsoidalHead":
        from .ellipsoidal_head import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="SphericalCap":
        from .spherical_cap import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError("Disabled policy")
        return key,validate(s)
    if key=="SphericalJoint":
        from .spherical_joint import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"Disabled policy: {k}")
        return key,validate(s)
    if key=="ClippedSteelStock":
        from .clipped_stock import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError("Disabled geometry policy")
        return key,validate(s)
    if key=="CircularTubePath":
        from .tube_path import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("Only strict source policy")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError("Disabled geometry policy")
        return key,validate(s)
    if key=="WeldedGratingPanel":
        from .welded_grating import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("仅允许 strict 源策略")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"禁止弱化门禁：{k}")
        return key,validate(s)
    if key=="ProfileRevolution":
        from .profile_revolution import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("仅允许 strict 源策略")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"禁止弱化门禁：{k}")
        return key,validate(s)
    if key=="ProfileExtrusion":
        from .profile_extrusion import validate
        if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("仅允许 strict 源策略")
        for k,v in STRICT.items():
            if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"禁止弱化门禁：{k}")
        return key,validate(s)
    if "profileExtrusion" in s or "profileRevolution" in s or "sphericalJoint" in s or "sphericalCap" in s or "ellipsoidalHead" in s or "weldedGratingPanel" in s or "circularTubePath" in s or "clippedSteelStock" in s or "tankShell" in s or "tankSpiralStair" in s or "tankRoofPlatform" in s or "saddleSupport" in s:raise ValueError("Explicit profile requires its own structure type")
    if key not in e.catalog():raise ValueError(f"原生类型不存在：{key}")
    if s.get("decomposeToMembers",False):raise NotImplementedError("不解析拆分为独立 CAD 图元的 DSL 执行方式")
    p=s.get("placement") or {}
    _keys(p,["mode","origin","rotationDeg"],"placement")
    if p.get("mode","world")!="world":raise NotImplementedError("工作台当前仅支持 world 坐标")
    origin=p.get("origin",[0,0,0]); rot=p.get("rotationDeg",0)
    if not isinstance(origin,list) or len(origin)!=3 or any(not isinstance(v,(float,int)) or isinstance(v,bool) or not math.isfinite(v) for v in origin+[rot]):raise ValueError("origin/rotationDeg 无效")
    g=s.get("geometry") or {};_keys(g,GEO,"geometry")
    if key=="LinearSteelMember" and "span" in g:
        v=g["span"]
        if not isinstance(v,(float,int)) or isinstance(v,bool) or not math.isfinite(v) or not 50<=v<=1e6:
            raise ValueError("独立杆件跨度必须为 50~1000000 mm；禁止静默放大")
    c=s.get("sections") or {};_keys(c,SECS,"sections")
    if key=="LinearSteelMember" and not c.get("columnSection") and (c.get("beamSection") or c.get("braceSection")):
        raise ValueError("LinearSteelMember 必须通过 sections.columnSection 指定实际截面（请勿仅写 beamSection/braceSection，同步更新 .parameters.json 绑定与 sourceSha256）")
    o=s.get("options") or {}
    allowed={**OPTS,**PLATE_OPTIONS} if key=="SteelPlate" else {**OPTS,**MEMBER_OPTIONS} if key in ("LinearSteelMember","SteelColumn") else OPTS
    _keys(o,allowed,"options")
    if key=="SteelPlate":
        if not o.get("plateShapeMode"):
            raise ValueError("SteelPlate 必须显式指定 options.plateShapeMode（Rectangle / Polygon / PathExtruded）")
        if not o.get("plateOrientation"):
            raise ValueError("SteelPlate 必须显式指定 options.plateOrientation（Horizontal / Vertical）")
    for k in CUT_OPTIONS:
        if k in o and (not isinstance(o[k],(int,float)) or isinstance(o[k],bool) or not math.isfinite(o[k]) or abs(o[k])>60):raise ValueError("end cut angle must be -60..60 degrees")
    if "sectionRollDeg" in o:
        v=o["sectionRollDeg"]
        if not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or abs(v)>360:
            raise ValueError("section roll must be finite within -360..360 degrees")
    if "memberTaperEndDiameterMm" in o:
        v=o["memberTaperEndDiameterMm"]
        if not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or not 0<v<=100000:
            raise ValueError("memberTaperEndDiameterMm requires positive finite stock end OD")
    if "memberMachining" in o and (not isinstance(o["memberMachining"],str) or len(o["memberMachining"])>16384):
        raise ValueError("invalid member machining text")
    if key=="SteelPlate" and str(o.get("plateContourSerialized","")).startswith("B90:"):
        from .folded_plate90 import parse
        if o.get("plateShapeMode")!="PathExtruded" or o.get("plateOrientation")!="Vertical" or o.get("planAlign")!="Center" or o.get("plateSurfaceType")!="Plain" or o.get("plateBoltEnabled",False):
            raise ValueError("B90 必须明确 PathExtruded/Vertical/Center/Plain，不附加螺栓")
        parse(o["plateContourSerialized"],g.get("plateThicknessMm",0),g.get("height",0))
    native=presets()[key];h=g.get("height",native["HeightMm"])
    params={"Span":native["SpanMm"],"Length":native["WidthMm"],"Height":h,"SubHeight":max(1000.,h*.25),"BayCount":max(1,min(native["GridCountX"],6)),"ColumnSection":"HW200x200x8x12","BeamSection":"HN300x150x6.5x9","BraceSection":"L100x100x8","BaseType":"None","SectionAlign":"Center","SectionOrientation":"Vertical","PlanAlign":"Center","RackTierCount":0,"RackBraceMode":"Both","PlateThickness":12.}
    for a,b in ((g,GEO),(c,SECS),(o,allowed)):
        for k,v in a.items():
            if v is not None:params[b[k]]=v
    # Editable native optional fields: zero in the editor means disabled,
    # never serialized as an explicit zero taper in the DSL.
    if key in ("LinearSteelMember","SteelColumn") and section(params["ColumnSection"]).Shape=="PipeTube":
        params["MemberTaperEndDiameterMm"]=float(params.get("MemberTaperEndDiameterMm",0.))
        for v in CUT_OPTIONS.values():params[v]=float(params.get(v,0.))
        if "SectionRollDeg" in params:params["SectionRollDeg"]=float(params["SectionRollDeg"])
    if key=="SteelPlate" and str(params.get("PlateContourSerialized","")).startswith("B90:"):
        params["PlateThickness"]=float(params["PlateThickness"]);params["Height"]=float(params["Height"])
    params["OriginX"],params["OriginY"],params["OriginZ"]=origin;params["RotationDeg"]=rot
    params["Material"]=s.get("material","Q355B")
    # User-supplied engineering loads are not boiled into preview geometry.
    # Keep all original engineering and strict flags in the saved file; CAD gate is authoritative.
    if doc.get("validationPolicy",{}).get("mode","strict")!="strict":raise ValueError("仅允许 strict 模式，不绕过工程门禁")
    for k,v in STRICT.items():
        if k in doc.get("validationPolicy",{}) and doc["validationPolicy"][k]!=v:raise ValueError(f"禁止弱化门禁：{k}")
    return key,params

ASSEMBLY_KEY="DslMultiStructure"
PARAMETRIC_ASSEMBLY_KEY="DslParametricAssembly"

def _norm3(v,label):
    if not isinstance(v,list) or len(v)!=3 or any(isinstance(x,bool) or not isinstance(x,(int,float)) or not math.isfinite(x) for x in v):
        raise ValueError(f"{label} 须为 3 个有限坐标")
    ln=math.sqrt(sum(float(x)*float(x) for x in v))
    if ln<1e-6:raise ValueError(f"{label} 不能为零向量")
    return [float(x)/ln for x in v]

def _rot_vec(v,axis,rad):
    c,s=math.cos(rad),math.sin(rad)
    dot=axis[0]*v[0]+axis[1]*v[1]+axis[2]*v[2]
    cx=axis[1]*v[2]-axis[2]*v[1];cy=axis[2]*v[0]-axis[0]*v[2];cz=axis[0]*v[1]-axis[1]*v[0]
    return [v[0]*c+cx*s+axis[0]*dot*(1-c),v[1]*c+cy*s+axis[1]*dot*(1-c),v[2]*c+cz*s+axis[2]*dot*(1-c)]

def _rot_pt(pt,origin,axis,rad):
    d=[float(pt[i])-float(origin[i]) for i in range(3)]
    r=_rot_vec(d,axis,rad)
    return [float(origin[i])+r[i] for i in range(3)]

def _mir_vec(v,n):
    dot=v[0]*n[0]+v[1]*n[1]+v[2]*n[2]
    return [float(v[i])-2*dot*n[i] for i in range(3)]

def _mir_pt(pt,p0,n):
    d=[float(pt[i])-float(p0[i]) for i in range(3)]
    dot=d[0]*n[0]+d[1]*n[1]+d[2]*n[2]
    return [float(pt[i])-2*dot*n[i] for i in range(3)]

def _transform_pattern_node(spec,map_pt,map_vec,z_rot_delta,is_mirror):
    pl=spec.get("placement")
    if isinstance(pl,dict) and isinstance(pl.get("origin"),list) and len(pl["origin"])==3:
        pl["origin"]=map_pt(pl["origin"])
    has_explicit=any(k in spec for k in ("profileExtrusion","profileRevolution","sphericalCap","ellipsoidalHead","tankShell","tankSpiralStair","tankRoofPlatform","saddleSupport","sphericalJoint","circularTubePath"))
    if z_rot_delta is not None and isinstance(pl,dict) and not has_explicit:
        pl["rotationDeg"]=float(pl.get("rotationDeg") or 0.0)+z_rot_delta
    if "profileExtrusion" in spec and isinstance(spec["profileExtrusion"],dict):
        pe=spec["profileExtrusion"]
        pe["axisX"]=map_vec(pe["axisX"]);pe["axisY"]=map_vec(pe["axisY"]);pe["direction"]=map_vec(pe["direction"])
        if is_mirror:
            pe["axisY"]=[-x for x in pe["axisY"]]
            if isinstance(pe.get("profile"),list):
                pe["profile"]=[[p[0],-p[1]] for p in reversed(pe["profile"])]
            if isinstance(pe.get("profileBulges"),list):
                pe["profileBulges"]=[-b for b in reversed(pe["profileBulges"])]
            if isinstance(pe.get("holes"),list):
                for h in pe["holes"]:
                    if isinstance(h,list) and len(h)>=2:h[1]=-h[1]
        for cp in pe.get("clipPlanes") or []:
            cp["point"]=map_pt(cp["point"]);cp["normal"]=map_vec(cp["normal"])
        for br in pe.get("transverseBores") or []:
            br["center"]=map_pt(br["center"]);br["axis"]=map_vec(br["axis"])
    if "profileRevolution" in spec and isinstance(spec["profileRevolution"],dict):
        pr=spec["profileRevolution"]
        pr["axis"]=map_vec(pr["axis"]);pr["radialDirection"]=map_vec(pr["radialDirection"])
        if is_mirror:pr["sweepDeg"]=-float(pr["sweepDeg"])
    if "ellipsoidalHead" in spec and isinstance(spec["ellipsoidalHead"],dict):
        spec["ellipsoidalHead"]["axis"]=map_vec(spec["ellipsoidalHead"]["axis"])
    if "sphericalCap" in spec and isinstance(spec["sphericalCap"],dict):
        spec["sphericalCap"]["axis"]=map_vec(spec["sphericalCap"]["axis"])
    if "sphericalJoint" in spec and isinstance(spec["sphericalJoint"],dict):
        spec["sphericalJoint"]["boreAxis"]=map_vec(spec["sphericalJoint"]["boreAxis"])
    if "circularTubePath" in spec and isinstance(spec["circularTubePath"],dict):
        tp=spec["circularTubePath"]
        tp["axisX"]=map_vec(tp["axisX"]);tp["axisY"]=map_vec(tp["axisY"])
        if is_mirror:
            tp["axisY"]=[-x for x in tp["axisY"]]
            if isinstance(tp.get("points"),list):
                for pt in tp["points"]:
                    if isinstance(pt,list) and len(pt)==2:pt[1]=-pt[1]
            if tp.get("helixSweepDeg") is not None:
                tp["helixSweepDeg"]=-float(tp["helixSweepDeg"])
    if "clippedSteelStock" in spec and isinstance(spec["clippedSteelStock"],dict):
        for cp in spec["clippedSteelStock"].get("clipPlanes") or []:
            cp["point"]=map_pt(cp["point"]);cp["normal"]=map_vec(cp["normal"])

def expand_patterns(doc):
    """展开原生 pattern（polarArray / linearArray / mirror），与 C# DslPatternExpander 语义一致。"""
    import copy
    nodes=doc.get("structures")
    if not isinstance(nodes,list) or not any(isinstance(n,dict) and n.get("pattern") is not None for n in nodes):
        return doc
    out=[]
    for idx,src in enumerate(nodes):
        if not isinstance(src,dict) or src.get("pattern") is None:
            out.append(src);continue
        pat=src["pattern"]
        if not isinstance(pat,dict):raise ValueError(f"structures[{idx}].pattern 必须为对象")
        ptype=str(pat.get("type") or "").strip()
        if ptype=="polarArray":
            cnt=pat.get("count")
            if type(cnt) is not int or not 2<=cnt<=512:raise ValueError("polarArray count 须在 2~512 之间")
            origin=pat.get("axisOrigin")
            if not isinstance(origin,list) or len(origin)!=3 or any(isinstance(x,bool) or not isinstance(x,(int,float)) or not math.isfinite(x) for x in origin):
                raise ValueError("polarArray axisOrigin 须为 3 个有限坐标")
            axis=_norm3(pat.get("axis"),"pattern.axis")
            step=float(pat["stepAngleDeg"]) if pat.get("stepAngleDeg") is not None else (float(pat["totalAngleDeg"])/cnt if pat.get("totalAngleDeg") is not None else 360.0/cnt)
            if not math.isfinite(step) or abs(step)<1e-4:raise ValueError("polarArray 角度步长须为非零有限值")
            pure_z=abs(axis[0])<1e-4 and abs(axis[1])<1e-4 and abs(abs(axis[2])-1.0)<1e-4
            for i in range(cnt):
                item=copy.deepcopy(src);item.pop("pattern",None)
                item["id"]=src["id"] if i==0 else f"{src['id']}__P{i}"
                if i>0:
                    ang_deg=step*i;ang_rad=math.radians(ang_deg)
                    z_delta=(ang_deg*(1.0 if axis[2]>=0 else -1.0)) if pure_z else None
                    _transform_pattern_node(item,lambda pt,r=ang_rad:_rot_pt(pt,origin,axis,r),lambda v,r=ang_rad:_rot_vec(v,axis,r),z_delta,False)
                out.append(item)
        elif ptype=="linearArray":
            cnt=pat.get("count")
            if type(cnt) is not int or not 2<=cnt<=512:raise ValueError("linearArray count 须在 2~512 之间")
            direction=_norm3(pat.get("direction"),"pattern.direction")
            spacing=pat.get("spacingMm")
            if isinstance(spacing,bool) or not isinstance(spacing,(int,float)) or not math.isfinite(spacing) or not 0<spacing<=1e6:
                raise ValueError("linearArray spacingMm 须为 (0, 1e6] 有限值")
            for i in range(cnt):
                item=copy.deepcopy(src);item.pop("pattern",None)
                item["id"]=src["id"] if i==0 else f"{src['id']}__P{i}"
                if i>0:
                    d=float(spacing)*i
                    dx,dy,dz=direction[0]*d,direction[1]*d,direction[2]*d
                    _transform_pattern_node(item,lambda pt,dx=dx,dy=dy,dz=dz:[pt[0]+dx,pt[1]+dy,pt[2]+dz],lambda v:[float(x) for x in v],None,False)
                out.append(item)
        elif ptype=="mirror":
            p0=pat.get("planePoint")
            if not isinstance(p0,list) or len(p0)!=3 or any(isinstance(x,bool) or not isinstance(x,(int,float)) or not math.isfinite(x) for x in p0):
                raise ValueError("mirror planePoint 须为 3 个有限坐标")
            normal=_norm3(pat.get("planeNormal"),"pattern.planeNormal")
            keep=True if pat.get("keepSource") is None else bool(pat.get("keepSource"))
            if keep:
                orig=copy.deepcopy(src);orig.pop("pattern",None);out.append(orig)
            mir=copy.deepcopy(src);mir.pop("pattern",None)
            mir["id"]=f"{src['id']}__M" if keep else src["id"]
            _transform_pattern_node(mir,lambda pt:_mir_pt(pt,p0,normal),lambda v:_mir_vec(v,normal),None,True)
            out.append(mir)
        else:
            raise ValueError(f"不支持的阵列/镜像类型：{ptype}")
    return {**doc,"structures":out}

def _apply_trim_to_host(sub_parts,trim_targets,source_parts,node_id):
    """通用布尔贴面裁剪，与 C# DslCadExecutor.ApplyTrimToHost 保持一致（严格正体积检查）。"""
    if not trim_targets:return
    from manifold3d import MIN_RELATIVE_PRECISION, OpType
    tools=[]
    for t in trim_targets:
        key=str(t).strip().casefold()
        if key not in source_parts:raise ValueError(f"{node_id}: trimToHost 目标不存在或未排在当前节点之前：{t}")
        tools.extend(tp.solid for tp in source_parts[key])
    for part in sub_parts:
        cur=part.solid
        for tool in tools:
            if checked_overlap(cur,tool)>0.001:
                cur=checked(Manifold.batch_boolean([cur.with_precision(MIN_RELATIVE_PRECISION),tool.with_precision(MIN_RELATIVE_PRECISION)],OpType.Subtract),f"trimToHost({node_id})")
        if float(cur.volume())<=0.0:
            raise ValueError(f"{node_id}: trimToHost 裁剪后剩余体积无效")
        part.solid=cur

def _decode_nodes(doc):
    # A native DSL can contain multiple independent world-space structures.
    # Connections/grid/group operations still have no equivalent preview route.
    if not isinstance(doc,dict):raise ValueError("DSL 必须是对象")
    doc=expand_patterns(doc)
    nodes=doc.get("structures")
    if not isinstance(nodes,list) or not nodes:raise ValueError("DSL 至少需要一个 structures 项")

    seen=set();tube_paths=set();source_nodes={}
    result=[]
    connections=doc.get("connections") or []
    if not isinstance(connections,list) or any(not isinstance(c,dict) or c.get("connectionType")!="ThroughBolt" for c in connections):
        raise NotImplementedError("仅支持独立 ThroughBolt 真实连接，不解析其它自动节点")
    ids=[str(c.get("id","")).strip().casefold() for c in connections]
    if any(not i for i in ids) or len(set(ids))!=len(ids):raise ValueError("连接 id 重复或缺失")
    for node in nodes:
        key,p=decode({**doc,"structures":[node],"connections":[]})
        node_id=node["id"]
        if node_id.strip().casefold() in seen or node_id.strip().casefold() in ids:raise ValueError(f"构件 id 重复：{node_id}")
        trim_targets=node.get("trimToHost") or []
        if any(str(t).strip().casefold() not in seen for t in trim_targets):
            raise ValueError(f"{node_id}: trimToHost 目标必须为排在当前节点之前的已有构件 ID")
        hc=node.get("hostConstraint")
        if isinstance(hc,dict):
            hid=str(hc.get("hostId") or "").strip().casefold()
            if not hid or hid not in seen:
                raise ValueError(f"{node_id}: hostConstraint.hostId 不存在或未排在当前节点之前")
        if key=="ProfileExtrusion" and any(t.strip().casefold() not in seen for t in node.get("profileExtrusion",{}).get("trimAgainst",[])):
            raise ValueError("Explicit trim target must be an earlier independent source node")

        if key=="ProfileExtrusion" and any(t.strip().casefold() not in tube_paths for t in node.get("profileExtrusion",{}).get("trimTubeOuterEnvelopeAgainst",[])):
            raise ValueError("Envelope cutter must reference an earlier actual CircularTubePath")
        if key=="CircularTubePath":tube_paths.add(node_id.strip().casefold())
        if key=="ProfileExtrusion":
            from .profile_extrusion import sphere_fit_end
            ends=set()
            for target in node.get("profileExtrusion",{}).get("sphereFitAgainst",[]):
                ident=target.strip().casefold()
                if ident not in source_nodes:raise ValueError("Sphere fit target must be an earlier actual source node")
                e=sphere_fit_end(node,source_nodes[ident])
                if e in ends:raise ValueError("Only one actual sphere fit per tube end")
                ends.add(e)
        source_nodes[node_id.strip().casefold()]=node
        seen.add(node_id.strip().casefold())
        result.append((node_id,key,p))
    return result

def load(path, precheck=True):
    if precheck:
        precheck_file(path)
    nodes=_decode_nodes(read(path))
    if any(key in ("ProfileExtrusion","ProfileRevolution","SphericalJoint","SphericalCap","EllipsoidalHead","WeldedGratingPanel","CircularTubePath","ClippedSteelStock","TankShell","TankSpiralStair","TankRoofPlatform","SaddleSupport") for _,key,_ in nodes):
        if not ap.has_sidecar(path):return ASSEMBLY_KEY,{}
    if ap.has_sidecar(path):
        if any(c.get("connectionType")=="ThroughBolt" for c in read(path).get("connections",[])):raise NotImplementedError("ThroughBolt 暂不支持整体 sidecar 编辑，请修改原 DSL 后完整重建")
        ap.materialize(path)  # rejects a stale fingerprint or invalid recipe before UI activation
        recipe=ap._parse(ap.sidecar_path(path).read_text(encoding="utf-8"))
        return PARAMETRIC_ASSEMBLY_KEY,{p["name"]:p["defaultValue"] for p in recipe["parameters"]}
    return (nodes[0][1],nodes[0][2]) if len(nodes)==1 and nodes[0][1]!="WeldedGratingPanel" else (ASSEMBLY_KEY,{})
def list_folder(path):
    root=Path(path).resolve()
    manifest=root/"library-root.txt"
    if manifest.is_file():
        paths=set()
        for line in manifest.read_text(encoding="utf-8-sig").splitlines():
            name=line.strip()
            if not name or name.startswith("#") or Path(name).is_absolute() or not name.lower().endswith(".dsl.json"): continue
            candidate=(root/name).resolve()
            if candidate.is_relative_to(root) and candidate.is_file(): paths.add(candidate)
        return sorted(paths)
    return sorted(p for p in root.rglob("*.json") if p.is_file() and p.name.lower().endswith(".dsl.json"))

def _plate_points(value):
    if not isinstance(value,str):raise ValueError("钢板轮廓须为 x,y;... 文本")
    raw=value.split("|",1)[0]
    if raw.startswith("XZ:"):raw=raw[3:]
    if "A:" in raw and len(raw)>250:raise ValueError("紧凑圆弧轮廓长度超限")
    points=[]
    try:
        for token in raw.split(";"):
            if not token.strip():continue
            if token.startswith("A:"):
                cx,cy,r,start,sweep=map(float,token[2:].split(","))
                if not all(math.isfinite(v) and abs(v)<=1e6 for v in (cx,cy,r,start,sweep)) or r<.1 or abs(start)>360 or not 1e-6<=abs(sweep)<360:raise ValueError("圆弧参数非法")
                step=2*math.acos(1-min(.05,r/2)/r)
                n=max(math.ceil(abs(sweep)/10),math.ceil(math.radians(abs(sweep))/step))
                if n>2048 or len(points)+n+1>2048:raise ValueError("圆弧采样点过多")
                for i in range(n+1):
                    theta=math.radians(start+sweep*i/n)
                    q=(cx+r*math.cos(theta),cy+r*math.sin(theta))
                    if max(map(abs,q))>1e6:raise ValueError("圆弧坐标超限")
                    if i==0 and points and math.dist(q,points[-1])<=1e-8:continue
                    points.append(q)
            else:
                q=tuple(map(float,token.split(",")))
                if len(q)!=2 or any(not math.isfinite(v) or abs(v)>1e6 for v in q):raise ValueError("轮廓点非法")
                if len(points)>=2048:raise ValueError("轮廓点过多")
                points.append(q)
    except (TypeError,ValueError) as exc:raise ValueError("钢板轮廓坐标/圆弧格式无效") from exc
    if len(points)>3 and math.dist(points[0],points[-1])<=1e-8:points.pop()
    return points

def _plate_contour(value):
    from . import curved_polygon
    points=curved_polygon.sample(curved_polygon.parse(value)) if "A:" in value.split("|")[0] else _plate_points(value)
    if len(points)<3 or any(len(p)!=2 or not all(math.isfinite(v) for v in p) for p in points):
        raise ValueError("钢板轮廓至少需三个有效点")
    if len(set(points))!=len(points):raise ValueError("钢板轮廓含重复点")
    # Check a simple contour before Manifold can reinterpret a crossing path.
    def orient(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    def on_seg(a,b,c):
        return abs(orient(a,b,c))<=1e-9 and min(a[0],b[0])-1e-9<=c[0]<=max(a[0],b[0])+1e-9 and min(a[1],b[1])-1e-9<=c[1]<=max(a[1],b[1])+1e-9
    def intersects(a,b,c,d):
        ab1,ab2,cd1,cd2=orient(a,b,c),orient(a,b,d),orient(c,d,a),orient(c,d,b)
        return (ab1*ab2<0 and cd1*cd2<0) or any((on_seg(a,b,c),on_seg(a,b,d),on_seg(c,d,a),on_seg(c,d,b)))
    n=len(points)
    for i in range(n):
        for j in range(i+1,n):
            if j==i+1 or (i==0 and j==n-1):continue
            if intersects(points[i],points[(i+1)%n],points[j],points[(j+1)%n]):
                raise ValueError("钢板轮廓边自交或接触")
    return points

def _plate_holes(value, points):
    # The existing serialized contour carries optional exact circular holes.
    # XData stores this string in one Text slot; keep the extended format bounded.
    if "|" not in value:return []
    if len(value)>250 or value.count("|")!=1:raise ValueError("带孔轮廓格式或长度无效")
    suffix=value.split("|",1)[1]
    from . import curved_polygon
    exact=curved_polygon.parse(value) if "A:" in value.split("|")[0] else None
    holes=[]
    grid=suffix.startswith("G:")
    slot_grid=suffix.startswith("J:")
    if suffix.startswith("C:"):
        try:candidates=[tuple(map(float,tok.split(","))) for tok in suffix[2:].split(";")]
        except (ValueError,TypeError) as exc:raise ValueError("孔位需要 x,y,直径") from exc
        if any(len(h)!=3 for h in candidates):raise ValueError("C: 仅支持圆孔 x,y,d")
    elif suffix.startswith("R:"):
        try:x,y,d,dx,dy,n=map(float,suffix[2:].split(","))
        except (ValueError,TypeError) as exc:raise ValueError("整列孔需要 x,y,d,dx,dy,n") from exc
        if not all(math.isfinite(v) and abs(v)<=1e6 for v in (x,y,d,dx,dy,n)) or n!=int(n) or not 1<=n<=128:raise ValueError("整列孔参数非法")
        candidates=[(x+i*dx,y+i*dy,d) for i in range(int(n))]
    elif grid:
        candidates=[]
        for row in suffix[2:].split(";"):
            try:x,y,d,px,py,nx,ny=map(float,row.split(","))
            except (ValueError,TypeError) as exc:raise ValueError("矩形孔阵列需要 x0,y0,d,px,py,nx,ny") from exc
            if (not all(math.isfinite(v) and abs(v)<=1e6 for v in (x,y,d,px,py,nx,ny)) or
                d<=0 or px<=d+1e-7 or py<=d+1e-7 or nx!=int(nx) or ny!=int(ny) or
                not 1<=nx<=256 or not 1<=ny<=256 or len(candidates)+nx*ny>256):
                raise ValueError("孔阵列直径/节距/数量非法")
            candidates.extend((x+i*px,y+j*py,d) for j in range(int(ny)) for i in range(int(nx)))
    elif slot_grid:
        candidates=[]
        for row in suffix[2:].split(";"):
            try:x,y,w,l,a,px,py,nx,ny=map(float,row.split(","))
            except (ValueError,TypeError) as exc:raise ValueError("长圆孔阵列需要 x0,y0,w,l,a,px,py,nx,ny") from exc
            if (not all(math.isfinite(v) and abs(v)<=1e6 for v in (x,y,w,l,a,px,py,nx,ny)) or
                not .1<=w<l<=10000 or abs(a)>360 or px<=0 or py<=0 or nx!=int(nx) or ny!=int(ny) or
                not 1<=nx<=256 or not 1<=ny<=256 or len(candidates)+nx*ny>256):
                raise ValueError("长圆孔阵列尺寸/节距/数量非法")
            candidates.extend((x+i*px,y+j*py,w,l,a) for j in range(int(ny)) for i in range(int(nx)))
    elif suffix.startswith(("S:","M:")):
        mixed=suffix.startswith("M:")
        try:candidates=[tuple(map(float,tok.split(","))) for tok in suffix[2:].split(";")]
        except (ValueError,TypeError) as exc:raise ValueError("孔位需要圆孔 x,y,d 或长圆孔 x,y,width,length,angle（仅 M 可混合）") from exc
        for h in candidates:
            if mixed and len(h)==3:continue
            if len(h)!=5 or not all(math.isfinite(v) and abs(v)<=1e6 for v in h) or not .1<=h[2]<h[3]<=10000 or abs(h[4])>360:raise ValueError("长圆孔参数非法")
    else:raise ValueError("孔位格式应为 |C:x,y,d;...、|R:x,y,d,dx,dy,n 、|S:x,y,width,length,angle 或 |M:圆孔/长圆孔记录")
    if not 1<=len(candidates)<=(256 if grid or slot_grid else 128):raise ValueError("孔数量非法")
    def capsule(h):
        x,y,w=h[:3]
        half=(h[3]-w)/2 if len(h)==5 else 0
        t=math.radians(h[4]) if len(h)==5 else 0
        v=np.array([half*math.cos(t),half*math.sin(t)])
        q=np.array([x,y]);return q-v,q+v
    def pointseg(p,a,b):
        d=b-a;n=float(np.dot(d,d));t=0 if n<1e-20 else max(0,min(1,float(np.dot(p-a,d))/n))
        return float(np.linalg.norm(p-a-t*d))
    def segdist(a,b,c,d):
        def cross(x,y,z):
            u=y-x;v=z-x;return u[0]*v[1]-u[1]*v[0]
        if cross(a,b,c)*cross(a,b,d)<0 and cross(c,d,a)*cross(c,d,b)<0:return 0
        return min(pointseg(a,c,d),pointseg(b,c,d),pointseg(c,a,b),pointseg(d,a,b))
    for h in candidates:
        if len(h) not in (3,5):raise ValueError("孔位参数数目非法")
        x,y,d=h[:3]
        if not all(math.isfinite(v) and abs(v)<=1e6 for v in (x,y,d)) or d<=0:raise ValueError("孔位或直径非法")
        r=d/2; a,b=capsule(h);ins=False
        if exact is not None:
            if not curved_polygon.validate_hole(exact,a,b,x,y,r):raise ValueError("孔必须完整位于解析圆弧板内且不接触边缘")
            ins=True
        for i,u in enumerate(points if exact is None else []):
            v=points[(i+1)%len(points)]
            uv,vv=np.array(u),np.array(v)
            if segdist(a,b,uv,vv)<=r+1e-7:raise ValueError("孔必须完整位于板内且不接触边缘")
            if (u[1]>y)!=(v[1]>y) and x<(v[0]-u[0])*(y-u[1])/(v[1]-u[1])+u[0]:ins=not ins
        if not ins:raise ValueError("孔心位于板外")
        if (not grid or ";" in suffix) and any(segdist(a,b,*capsule(old))<=r+old[2]/2+1e-7 for old in holes):raise ValueError("孔之间不允许重叠或相切")
        holes.append(h)
    return holes

def _hole_cross(h):
    x,y,d=h[:3]
    if len(h)==3 or h[3]==d:
        return round_stock_circle(d/2).translate((x,y))
    r=d/2;half=(h[3]-d)/2;t=math.radians(h[4])
    n=max(64,math.ceil(math.pi/(2*math.acos(1-min(.001,r/2)/r))))
    if n>1024:raise ValueError("长圆孔网格超出有界离散数量")
    pts=[]
    for side,start in [(1,t-math.pi/2),(-1,t+math.pi/2)]:
        cx=x+side*half*math.cos(t);cy=y+side*half*math.sin(t)
        for i in range(n+1):
            q=start+math.pi*i/n;pts.append((cx+r*math.cos(q),cy+r*math.sin(q)))
    return poly(pts)

def _path_plate(raw,th,h):
    path=np.array(_plate_points(raw),float)
    if len(path)<2 or not 10<=h<=1e6 or not 2<=th<=1e6:raise ValueError("弯板路径/高度非法")
    dif=np.diff(path,axis=0);length=np.linalg.norm(dif,axis=1)
    if min(length)<=.5:raise ValueError("弯板路径含退化边")
    tang=dif/length[:,None];norm=np.array([-tang[:,1],tang[:,0]]).T
    left=[];right=[]
    for i,p in enumerate(path):
        if i==0:v=norm[0]
        elif i==len(path)-1:v=norm[-1]
        else:
            q=norm[i-1]+norm[i];l=np.linalg.norm(q)
            if l<1e-4:raise ValueError("弯板路径反向")
            v=q/l;den=np.dot(v,norm[i-1])
            if den<=.5:raise ValueError("弯板折角超限")
            v=v/den
        left.append(p+v*th/2);right.append(p-v*th/2)
    footprint=[tuple(p) for p in left+list(reversed(right))]
    # Check footprint self-intersection without serializing an expanded arc or rounding points.
    def dist(p,a,b):
        p,a,b=np.array(p),np.array(a),np.array(b);d=b-a;n=float(np.dot(d,d));u=0 if n<1e-20 else max(0,min(1,float(np.dot(p-a,d))/n));return float(np.linalg.norm(p-a-u*d))
    def sd(a,b,c,d):
        a,b,c,d=map(np.array,(a,b,c,d))
        def cross(x,y,z):
            u=y-x;v=z-x;return u[0]*v[1]-u[1]*v[0]
        if cross(a,b,c)*cross(a,b,d)<0 and cross(c,d,a)*cross(c,d,b)<0:return 0
        return min(dist(a,c,d),dist(b,c,d),dist(c,a,b),dist(d,a,b))
    def _pt_seg_dist_vec(px,py,ax,ay,bx,by):
        dx=bx-ax;dy=by-ay
        len2=dx*dx+dy*dy
        safe=np.where(len2<1e-20,1.0,len2)
        u=np.where(len2<1e-20,0.0,np.clip(((px-ax)*dx+(py-ay)*dy)/safe,0.0,1.0))
        return np.hypot(px-ax-u*dx,py-ay-u*dy)
    pts_arr=np.asarray(footprint,dtype=np.float64)
    n=len(pts_arr)
    if n>=4:
        seg_a=pts_arr
        seg_b=np.roll(pts_arr,-1,axis=0)
        min_x=np.minimum(seg_a[:,0],seg_b[:,0]);max_x=np.maximum(seg_a[:,0],seg_b[:,0])
        min_y=np.minimum(seg_a[:,1],seg_b[:,1]);max_y=np.maximum(seg_a[:,1],seg_b[:,1])
        eps=1e-8
        chunk=256
        for i0 in range(0,n-2,chunk):
            i1=min(i0+chunk,n-2)
            ii=np.arange(i0,i1)[:,None]
            jj=np.arange(i0+2,n)[None,:]
            mask=(jj>=ii+2)&~((ii==0)&(jj==n-1))
            mask&=(max_x[i0:i1,None]+eps>=min_x[None,i0+2:])&(max_x[None,i0+2:]+eps>=min_x[i0:i1,None])
            mask&=(max_y[i0:i1,None]+eps>=min_y[None,i0+2:])&(max_y[None,i0+2:]+eps>=min_y[i0:i1,None])
            ri,rj=np.nonzero(mask)
            if not len(ri):continue
            ci=ri+i0;cj=rj+(i0+2)
            ax,ay=seg_a[ci,0],seg_a[ci,1];bx,by=seg_b[ci,0],seg_b[ci,1]
            cx,cy=seg_a[cj,0],seg_a[cj,1];dx,dy=seg_b[cj,0],seg_b[cj,1]
            abx,aby=bx-ax,by-ay;cdx,cdy=dx-cx,dy-cy
            c1=abx*(cy-ay)-aby*(cx-ax);c2=abx*(dy-ay)-aby*(dx-ax)
            c3=cdx*(ay-cy)-cdy*(ax-cx);c4=cdx*(by-cy)-cdy*(bx-cx)
            if np.any((c1*c2<0.0)&(c3*c4<0.0)):raise ValueError("弯板轮廓自交")
            dmin=np.minimum(
                np.minimum(_pt_seg_dist_vec(ax,ay,cx,cy,dx,dy),_pt_seg_dist_vec(bx,by,cx,cy,dx,dy)),
                np.minimum(_pt_seg_dist_vec(cx,cy,ax,ay,bx,by),_pt_seg_dist_vec(dx,dy,ax,ay,bx,by)),
            )
            if np.any(dmin<=eps):raise ValueError("弯板轮廓自交")
    solid=checked(poly(footprint).extrude(h),"弯板")
    faces=[]
    if "|" in raw:
        if raw.startswith("XZ:"):raise ValueError("XZ弯板暂不支持直段面孔")
        outer,feature=raw.split("|",1)
        if len(raw)>250 or "A:" in outer or not feature.startswith("F:"):raise ValueError("仅明确直段弯板面孔 F")
        for row in feature[2:].split(";"):
            f=tuple(map(float,row.split(",")))
            if len(f)!=6 or any(not math.isfinite(v) or abs(v)>1e6 for v in f):raise ValueError("面孔参数非法")
            k,u,z,w,l,a=f
            if k!=int(k) or not 0<=k<len(path)-1 or not .1<=w<=l<=10000 or abs(a)>360 or len(faces)>=128:raise ValueError("面孔尺寸、直段编号非法")
            k=int(k);r=w/2;half=(l-w)/2;t=math.radians(a);v=np.array([half*math.cos(t),half*math.sin(t)]);q=np.array([u,z]);pa=q-v;pb=q+v
            if min(pa[0],pb[0])-r<=th or max(pa[0],pb[0])+r>=length[k]-th or min(pa[1],pb[1])-r<=0 or max(pa[1],pb[1])+r>=h:raise ValueError("面孔超界或过近折角")
            if any(old[0]==k and sd(pa,pb,old[1],old[2])<=r+old[3]+1e-7 for old in faces):raise ValueError("面孔重叠")
            faces.append((k,pa,pb,r))
            cut=_hole_cross((u,z,w,l,a)).extrude(th+4).translate((0,0,-(th+4)/2))
            x=(*tang[k],0);y=(0,0,1);zz=np.cross(x,y)
            cut=transformed(cut,P(*path[k],0),x,y,zz)
            solid=checked(solid-cut,"弯板直段面孔")
    if raw.startswith("XZ:"):solid=transformed(solid.translate((0,0,-h/2)),P.Origin,(1,0,0),(0,0,1),(0,-1,0))
    return solid

def build_steel_plate(p):
    mode=p.get("PlateShapeMode","Rectangle")
    ori=p.get("PlateOrientation","Horizontal")
    surf=p.get("PlateSurfaceType","Plain")
    if mode not in ("Rectangle","Polygon","PathExtruded"):
        raise NotImplementedError(f"钢板形态 {mode} 尚未移植，不生成矩形替代")
    if ori not in ("Horizontal","Vertical"):raise ValueError("钢板方向无效")
    if surf not in ("Plain","Checkered"):raise ValueError("钢板表面无效")
    enabled=p.get("PlateBoltEnabled",False)
    if not isinstance(enabled,bool):raise ValueError("PlateBoltEnabled 须为布尔值")
    if enabled:raise NotImplementedError("钢板螺栓阵列尚未移植；不冒充无孔板")
    # CAD BuildSteelPlateParts currently labels Checkered but models the same
    # plate solid, not the actual raised surface.
    role="花纹钢板" if surf=="Checkered" else "钢板"
    th=p["PlateThickness"]
    if th<2:raise ValueError("板厚小于原生几何最小值 2 mm")
    parts=[]
    if str(p.get("PlateContourSerialized","")).startswith("B90:"):
        if mode!="PathExtruded" or ori!="Vertical" or surf!="Plain" or p.get("PlanAlign")!="Center":
            raise ValueError("B90 单折板与其它模式冲突")
        from .folded_plate90 import parse,build
        f=parse(p["PlateContourSerialized"],th,p["Height"]);solid=build(f)
        add(parts,"90°连续单折钢板",f.label,solid,P.Origin,P(*tuple(f.matrix@np.array((0,f.length,0)))),"plate")
        return Model("SteelPlate",p,parts,["单折板名义几何；Manifold 弦高≤0.001mm，承载、展开及弯扣未评估。"])
    if mode=="PathExtruded":
        if ori!="Vertical" or p.get("PlanAlign","Center")!="Center":raise ValueError("弯板必须是竖向居中路径")
        h=p["Height"];solid=_path_plate(p.get("PlateContourSerialized",""),th,h)
        add(parts,role,f"PL{th:g}x{h:g} bent plate",solid,P.Origin,P(p["Span"],0,0),"plate")
    elif mode=="Rectangle":
        if p.get("PlateContourSerialized","").strip():raise ValueError("矩形钢板不应携带多边形轮廓")
        sx=p["Span"];sy=p["Height"] if ori=="Vertical" else p["Length"]
        if min(sx,sy)<10:raise ValueError("矩形钢板平面尺寸小于原生几何最小值 10 mm")
        solid=box(P(sx/2,0,0),sx,th,sy) if ori=="Vertical" else box(P.Origin,sx,sy,th)
        add(parts,role,f"PL{th:g}x{sy:g}x{sx:g}",solid,P.Origin,P(sx,0,0) if ori=="Vertical" else P(0,0,th),"plate")
    else:
        raw=p.get("PlateContourSerialized","")
        if raw.startswith("XZ:"):raise ValueError("XZ路径仅可用于PathExtruded")
        points=_plate_contour(raw);holes=_plate_holes(raw,points)
        if holes:
            # 128-segment circular cross-section, exact requested nominal diameter.
            cs=poly(points)
            from manifold3d import OpType
            cs=CrossSection.batch_boolean([cs]+[_hole_cross(hole) for hole in holes],OpType.Subtract)
            if ori=="Vertical":
                solid=checked(transformed(cs.extrude(th).translate((0,0,-th/2)),P.Origin,(1,0,0),(0,0,1),(0,-1,0)),"异形带孔竖板")
            else:solid=checked(cs.extrude(th),"异形带孔水平板")
        else:solid=plate_xz(points,th,P.Origin) if ori=="Vertical" else checked(poly(points).extrude(th),"钢板轮廓")
        if "A:" in raw.split("|")[0]:
            from . import curved_polygon
            edges=curved_polygon.parse(raw)
            exact_area=curved_polygon.area(edges)-sum(math.pi*h[2]**2/4+((h[3]-h[2])*h[2] if len(h)==5 else 0) for h in holes)
            # Compare actual mesh volume to analytic area with a conservative
            # chordal area error bound independently of the mesh volumes.
            bound=sum(e.radius*abs(e.sweep)*.005 for e in edges if e.c is not None)
            bound+=sum(math.pi*h[2]*.05 for h in holes)
            if exact_area<=0 or abs(solid.volume()-exact_area*th)>max(.01,bound*th):
                raise ValueError("曲板实际网格净体积超出解析弦差界")
        add(parts,role,f"PL{th:g} 异形",solid,P.Origin,P(p["Span"],0,0) if ori=="Vertical" else P(0,0,th),"plate")
    return Model("SteelPlate",p,parts,["花纹表面未建模（CAD 同样只标识表面类型）"] if surf=="Checkered" else [])

def build_preview(key, params):
    p=dict(params)
    if key=="ClippedSteelStock":
        from .clipped_stock import build
        return build(p)
    if key=="CircularTubePath":
        from .tube_path import build
        return build(p)
    if key=="TankShell":
        from .tank_shell import build
        return build(p)
    if key=="TankSpiralStair":
        from .tank_spiral_stair import build
        return build(p)
    if key=="TankRoofPlatform":
        from .tank_roof_platform import build
        return build(p)
    if key=="SaddleSupport":
        from .saddle_support import build
        return build(p)
    if key=="EllipsoidalHead":
        from .ellipsoidal_head import build
        return build(p)
    if key=="SphericalCap":
        from .spherical_cap import build
        return build(p)
    if key=="SphericalJoint":
        from .spherical_joint import build
        return build(p)
    if key=="WeldedGratingPanel":
        from .welded_grating import build
        return build(p)
    if key=="ProfileRevolution":
        from .profile_revolution import build
        return build(p)
    if key=="ProfileExtrusion":
        from .profile_extrusion import build
        return build(p)
    if not supports_file_type(key):raise NotImplementedError(f"{key} 的实际 DSL 几何入口尚未移植；不使用其他模型代替")
    for name in ("ColumnSection","BeamSection","BraceSection"):section(p[name]) # no fallback
    for name in ("Span","Length","Height","SubHeight","PlateThickness","WallThicknessMm","DiameterMm"):
        if name not in p:continue
        v=p[name]
        if not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or v<=0 or v>1e6:raise ValueError(f"{name} 非法")
    bc=p["BayCount"]
    if not isinstance(bc,int) or isinstance(bc,bool) or not 0<=bc<=100:raise ValueError("BayCount 不合法")
    if any(str(p.get(k,"")).strip() for k in ("ZoneBaysXText","ZoneBaysYText","RackBaySpacingsText","PipeSpecsText","PipeSpacingsText")):
        raise NotImplementedError("自定义逐段跨距/规格暂不支持；不会静默回退到均分跨距")
    if p.get("BaseType","None")!="None":raise NotImplementedError("此离线核验范围仅单原生构件；额外柱脚选项未移植")
    roll_by_orientation={"Vertical":0.,"Flat90":90.,"Vertical180":180.,"Flat270":270.}
    def canonical(name, choices, default):
        val=p.get(name,default)
        if isinstance(val,str) and not val.strip():val=default
        if not isinstance(val,str):raise ValueError(f"{name} 必须为枚举名称")
        match=next((v for v in choices if v.casefold()==val.strip().casefold()),None)
        if match is None:raise ValueError(f"{name}: 无效截面方向或基线对齐")
        return match
    section_align=canonical("SectionAlign",("Center","Top","Bottom"),"Center")
    section_orientation=canonical("SectionOrientation",roll_by_orientation,"Vertical")
    plan_align=canonical("PlanAlign",("Center","Left","Right"),"Center")
    nondefault_align=(section_align,section_orientation,plan_align)!=("Center","Vertical","Center")
    explicit_roll=p.get("SectionRollDeg")
    if explicit_roll is not None:
        if (key not in ("LinearSteelMember","SteelColumn") or nondefault_align or
            str(p.get("BaseType","None")).casefold()!="none" or
            not isinstance(explicit_roll,(int,float)) or isinstance(explicit_roll,bool) or
            not math.isfinite(explicit_roll) or abs(explicit_roll)>360):
            raise ValueError("explicit roll requires centered independent base-free stock and legacy Vertical")
    from .geometry import sections
    _rounded_cold_names={x.Name.casefold() for x in sections().values() if x.HasRoundedColdFormedProfile}
    explicit_cold=any(name in p and str(p[name]).casefold() in _rounded_cold_names for name in ("ColumnSection","BeamSection","BraceSection"))
    if explicit_cold and (key not in ("LinearSteelMember","SteelColumn") or section_align!="Center" or plan_align!="Center"):
        raise NotImplementedError("显式圆角 C/Z 仅支持以真实基准居中的独立直杆/立柱，禁止自动装配及偏边基线")
    circular_channel = key=="ArcSteelMember" and section(p["ColumnSection"]).HasTaperedChannel
    if circular_channel and (section_align!="Center" or plan_align!="Center" or section_orientation not in ("Vertical","Vertical180") or p.get("EndPointOffsetZ",0)!=0):
        raise NotImplementedError("斜翼缘槽钢仅支持中心对齐、直立或反向直立、等标高定半径圆弧")
    if nondefault_align and key!="LinearSteelMember" and not circular_channel:
        raise NotImplementedError("非默认截面姿态当前仅支持独立线性型钢；不生成近似其他构件")
    warnings=[]
    if circular_channel:
        from .geometry import circular_tapered_channel
        sec=section(p["ColumnSection"]);r=p["Span"];sweep=p["SubHeight"];a=math.radians(sweep)
        parts=[]
        add(parts,"弧形型钢",sec.Name,circular_tapered_channel(sec,r,sweep,1 if section_orientation=="Vertical" else -1),P(r,0,0),P(r*math.cos(a),r*math.sin(a),0),"sweep")
        model=Model(key,p,parts,[])
        warnings.append("等标高定半径斜翼缘槽钢真实旋转截面；Manifold 圆弧离散，原生 ACIS 与工程门禁独立验证。")
    elif key == "SteelPlate":
        # Native BuildSteelPlateParts uses its own 10 mm planar / 2 mm thickness
        # minima, not the generic structural span 250 / length 200 constraints.
        # Source drawing dimensions below native minima are rejected, not enlarged.
        model=build_steel_plate(p)
    elif key == "PipeCryogenicInsulatedSupport":
        model=build_cryogenic(key,p)
    elif is_extended(key):
        # Same BuildEngineeringInput and ApplySectionProfileIfEligible gates as C# DslIrCompiler.
        ip=dict(presets()[key]);ip["ComponentType"]=key
        for a,b in (("Span","SpanMm"),("Length","WidthMm"),("Height","HeightMm"),("BayCount","GridCountX"),("WallThicknessMm","WallThicknessMm"),("DiameterMm","DiameterMm")):
            v=p.get(a)
            if v is not None and v>0:ip[b]=v
        if key.startswith("SteelBoxGirderBridge") and p.get("WallThicknessMm",0)>0:
            ip["WebThicknessMm"]=p["WallThicknessMm"]
        if key not in exclusions():
            sc=section(p["ColumnSection"])
            for a,b,minv in (("H","SectionHeightMm",10.),("B","SectionWidthMm",10.),("Tw","WebThicknessMm",1.),("Tf","FlangeThicknessMm",1.)):
                v=getattr(sc,a)
                if v>minv:ip[b]=v
            if sc.Shape=="PipeTube" and sc.H>10:
                ip["DiameterMm"]=sc.H
                if sc.Tw>1:ip["WallThicknessMm"]=sc.Tw
        parts=[]
        f=getattr(ne,"Build"+key) if key in e.EXTENDED else nd.DIRECT[key]
        f(parts,SimpleNamespace(**ip))
        if not parts:raise ValueError("native DSL route returned no parts")
        model=Model(key,p,parts,[])
        warnings.append("按原生 DSL 扩展实体入口的公式预览，使用原生截面覆盖规则；不是普通构件放置入口。")
        if nd.DIRECT.get(key)==nd.Direct_SegmentFallback:
            warnings.append("当前原生 DSL 扩展入口本身使用矩形杆件段，不是完整型钢、板壳或工业设备详图；识别为待复核，不能冒充另一入口的完整模型。")
        if key.startswith("SteelBoxGirderBridge"):
            warnings.append("原生 DSL 箱梁桥代码使用放大可视板厚，并非真实设计板厚；需 native 修复。")
        if abs(p.get("RotationDeg",0))>1e-9:raise NotImplementedError("扩展 DSL CAD 路径未传递旋转；不虚构预览结果")
    else:
        # Latest main maps PlateThicknessMm to native params.
        accepted=e.defaults(key);model=e.build(key,{k:p[k] for k in accepted if k in p});model.params=p
    cuts=[p.get(name,0.) for name in CUT_OPTIONS.values()]
    machining=p.get("MemberMachining","")
    taper=p.get("MemberTaperEndDiameterMm")
    if taper is not None and not isinstance(taper,bool) and taper==0:taper=None
    if taper is not None and (key not in ("LinearSteelMember","SteelColumn") or section_align!="Center" or plan_align!="Center" or machining):
        raise ValueError("taper requires centered independent base-free pipe stock without extra machining")
    if machining and (key not in ("LinearSteelMember","SteelColumn") or section_align!="Center" or plan_align!="Center" or p.get("BaseType","None")!="None"):
        raise ValueError("member machining requires centered base-free independent stock")
    if any(cuts) or (nondefault_align and not circular_channel) or explicit_roll is not None or machining or taper is not None:
        if key not in ("LinearSteelMember","SteelColumn") or len(model.parts)!=1:
            raise NotImplementedError("截面姿态和端切仅支持独立杆件")
        part=model.parts[0];sec=section(p["ColumnSection"])
        a=vec(part.start);b=vec(part.end);preferred=None
        if key=="LinearSteelMember":
            # Exact independent-member baseline convention in native
            # SteelStructureBuilder.GetSectionAlignOffset/GetPlanBaselineOffset.
            # The shift occurs in the local placement XYZ before the world rotation.
            flat=section_orientation in ("Flat90","Flat270")
            eff_h=sec.B if flat else sec.H;eff_b=sec.H if flat else sec.B
            dy={"Center":0.,"Left":-eff_b/2,"Right":eff_b/2}[plan_align]
            dz={"Center":0.,"Top":-eff_h/2,"Bottom":eff_h/2}[section_align]
            a=a+np.array([0.,dy,dz]);b=b+np.array([0.,dy,dz])
        if key=="LinearSteelMember" or explicit_roll is not None:
            x0,y0,_=frame(a,b)
            roll=math.radians(roll_by_orientation[section_orientation] if explicit_roll is None else explicit_roll)
            preferred=x0*math.cos(roll)+y0*math.sin(roll)
        part.start=tuple(a);part.end=tuple(b)
        part.solid=(tapered_pipe_member(sec,a,b,taper,*cuts,preferred=preferred)
                    if taper is not None else member_with_end_cuts(sec,a,b,*cuts,preferred=preferred)
                    if any(cuts) else member(sec,a,b,preferred))
        if taper is not None:
            part.section=f"P{sec.H:g}/{taper:g}x{sec.Tw:g}"
            model.warnings.append("真实线性径变圆管；几何检验不等于变截面工程验收。")
        if machining:
            from . import machining as machine
            features=machine.plan(machining,sec,float(np.linalg.norm(b-a)),cuts)
            part.solid=machine.apply(part.solid,features,a,b,preferred)
            model.warnings.append(f"真实加工 {len(features)} 个孔槽；几何已核验，承载须独立复核。")
        if any(cuts):
            model.warnings.append("指定型钢端切已在离线 Manifold 重建；原生 CAD 圆角/端切和严格门禁须另行验证。")
    ang=p.get("RotationDeg",0);o=(p.get("OriginX",0),p.get("OriginY",0),p.get("OriginZ",0))
    if any(o) or ang:
        ca=math.cos(math.radians(ang));sa=math.sin(math.radians(ang));mat=np.array([[ca,-sa,0,o[0]],[sa,ca,0,o[1]],[0,0,1,o[2]]])
        for part in model.parts:
            part.solid=part.solid.transform(mat)
            if part.start is not None:part.start=tuple(mat[:,:3]@vec(part.start)+mat[:,3])
            if part.end is not None:part.end=tuple(mat[:,:3]@vec(part.end)+mat[:,3])
    model.warnings.extend(warnings)
    return model

def checked_overlap(a,b):
    from manifold3d import Error, MIN_RELATIVE_PRECISION
    a=a.with_precision(MIN_RELATIVE_PRECISION);b=b.with_precision(MIN_RELATIVE_PRECISION)
    # Use both operand orders for exact coincident mesh faces; neither
    # can silently mask a positive-volume residual.
    values=[]
    for q in (a^b,b^a):
        if q.status()!=Error.NoError:raise ValueError("Source-defined trim overlap check failed")
        values.append(0. if q.is_empty() else float(q.volume()))
    return max(values)

def build_file(path,overrides=None,progress=None):
    if overrides is not None or ap.has_sidecar(path):
        if any(c.get("connectionType")=="ThroughBolt" for c in read(path).get("connections",[])):raise NotImplementedError("ThroughBolt 暂不支持整体 sidecar 编辑，请修改原 DSL 后完整重建")
        doc=ap.materialize(path,overrides)
    else:
        doc=read(path)
    doc=expand_patterns(doc)
    raw_by_id={str(n.get("id") or "").strip().casefold():n for n in (doc.get("structures") or []) if isinstance(n,dict)}
    nodes=_decode_nodes(doc)
    if len(nodes)==1 and not doc.get("connections"):
        _,k,p=nodes[0]
        m=build_preview(k,p)
    else:
        # Keep explicit native geometry for each node (never invent automatic
        # trimming or union across nodes). Part IDs and diagnostics stay traceable.
        parts=[];warnings=[];source_parts={};tube_plans={};last_envelope={};source_params={}
        for i,(nodeid,key,params) in enumerate(nodes):
            if progress:progress("实际构件建模",i+1,len(nodes))
            sub=build_preview(key,params)
            raw_node=raw_by_id.get(nodeid.strip().casefold()) or {}
            if raw_node.get("trimToHost"):
                _apply_trim_to_host(sub.parts,raw_node["trimToHost"],source_parts,nodeid)
            if key=="ProfileExtrusion":
                tools=[];fit_tools=[]
                from .spherical_joint import outer_envelope
                for target in params["Node"]["profileExtrusion"].get("sphereFitAgainst",[]):
                    ident=target.strip().casefold()
                    envelope=outer_envelope(source_params[ident])
                    before=sub.parts[0].solid.volume()
                    sub.parts[0].solid=checked(sub.parts[0].solid-envelope,"Spherical pole fit")
                    if before-sub.parts[0].solid.volume()<=.001 or len(sub.parts[0].solid.decompose())!=1:
                        raise ValueError("Spherical fit did not preserve a real connected tube terminal")
                    fit_tools.append(envelope)
                    fit_tools.append(source_parts[ident][0].solid)
                for target in params["Node"]["profileExtrusion"].get("trimAgainst",[]):
                    selected=source_parts[target.strip().casefold()]
                    if len(selected)!=1 or len(sub.parts)!=1:raise ValueError("Explicit trim requires independent real single-solid stock")
                    tools.append(selected[0].solid)
                if tools or fit_tools:
                    # One deterministic difference of the source stock against
                    # all explicit target solids, no assembly fusion.
                    from manifold3d import OpType
                    original=sub.parts[0].solid.volume()
                    after=checked(Manifold.batch_boolean([sub.parts[0].solid]+tools,OpType.Subtract),"Source-defined trim") if tools else sub.parts[0].solid
                    tools=fit_tools+tools
                    if after.volume()-original>max(.02,original*1e-7):raise ValueError("Source-defined trim volume grew")
                    # Recheck only source-declared tooling. Mesh booleans at
                    # a shared curved face can occasionally leave tiny real
                    # positive-volume residuals. One bounded re-cut against
                    # the same actual tool (never enlarged) and strict
                    # residual check, not tolerance inflation or silent deletion.
                    for attempt in range(2):
                        affected=[tool for tool in tools if checked_overlap(after,tool)>.001]
                        if not affected:break
                        before=after.volume()
                        from manifold3d import MIN_RELATIVE_PRECISION
                        after=checked(Manifold.batch_boolean([v.with_precision(MIN_RELATIVE_PRECISION) for v in [after]+affected],OpType.Subtract),"Source-defined residual trim")
                        if after.volume()>before+max(.001,before*1e-8):
                            raise ValueError("Source-defined trim volume grew")
                    if any(checked_overlap(after,tool)>.001 for tool in tools):
                        raise ValueError("Source-defined trim retains positive interference")
                    if len(after.decompose())!=1:raise ValueError("Source-defined independent trim leaves disconnected stock; revise actual operations")
                    sub.parts[0].solid=after
                for target in params["Node"]["profileExtrusion"].get("trimTubeOuterEnvelopeAgainst",[]):
                    from .tube_path import envelope
                    name=target.strip().casefold()
                    if name not in last_envelope:
                        last_envelope.clear();last_envelope[name]=envelope(tube_plans[name])
                    if len(sub.parts)!=1:raise ValueError("Tube outer-envelope cope requires independent actual stock")
                    part=sub.parts[0];before=part.solid.volume()
                    after=checked(part.solid-last_envelope[name],"Explicit outer-envelope cope")
                    if before-after.volume()<=.001 or len(after.decompose())!=1:raise ValueError("Tube envelope must remove material and retain one connected stock")
                    part.solid=after
            if key=="CircularTubePath":tube_plans[nodeid.strip().casefold()]=params
            source_parts[nodeid.strip().casefold()]=sub.parts
            source_params[nodeid.strip().casefold()]=params

            for part in sub.parts:
                part.id=f"{nodeid}/{part.id}"
                part.role=f"{nodeid} · {part.role}"
                parts.append(part)
            warnings.extend(f"{nodeid}: {w}" for w in sub.warnings)
        if doc.get("connections"):
            from .through_bolt import build
            lookup={i.strip().casefold():(i,key,p) for i,key,p in nodes}
            for c in doc["connections"]:
                areas=build(c,lookup,parts)
                warnings.append(c["id"]+": actual annular seating areas verified (mm²): "+",".join(f"{a:.2f}" for a in areas))
        k=ASSEMBLY_KEY
        m=Model(k,{},parts,warnings)
        if ap.has_sidecar(path):
            m.warnings.append("整体参数化 DSL；依据明确尺寸/型钢绑定重新建模，不缩放；源图未覆盖。")
        else:
            if doc.get("connections"):
                m.warnings.append("多构件 ThroughBolt 原始 DSL；仅生成明确连接，不自动钻孔或合并。")
            else:m.warnings.append("多构件原始 DSL 只读预览；各构件按原始世界坐标放置，不自动添加节点、切割或合并。")
    if ap.has_sidecar(path):
        audit=e.inspect_model(m,overlap_tol=0.001,progress=progress)
        if audit["valid_count"]!=audit["part_count"] or audit["interference_count"] or audit["unverified_pairs"] or audit["issues"]:raise ValueError("参数化整体出现无效实体、求交未知、残缺或干涉")
        interfaces=e.inspect_expected_connections(m,doc["metadata"]["parameterization"]["expectedConnections"],progress=progress)
        if interfaces["unconnected_pairs"] or interfaces["isolated_aabb_parts"]:raise ValueError("参数化整体声明的接触未满足")
    # Verified strict gate sidecar is immutable validation context, not inferred from rendering.
    # Reports are supplied separately; CAD batch always revalidates the input.
    gate_path=ROOT/"dsl-gate-index.json"
    sha=hashlib.sha256(Path(path).read_bytes()).hexdigest()
    if ap.has_sidecar(path):sha=hashlib.sha256(json.dumps(doc,sort_keys=True,ensure_ascii=False).encode()).hexdigest()
    gate=json.loads(gate_path.read_text(encoding="utf-8")).get(sha) if gate_path.exists() else None
    m.dsl_validation={"source_sha256":hashlib.sha256(Path(path).read_bytes()).hexdigest(),"geometry_sha256":sha,"strict_gate":gate if gate is not None else "unknown/edit not verified"}
    if gate is not None:
        m.warnings.append("此文件哈希对应原生严格门禁记录："+("通过" if gate["gate_pass"] else "失败，不可直接执行"))
    else:m.warnings.append("当前 DSL 内容尚无原生严格门禁匹配记录（可能已编辑），需 CAD 重新校验。")
    for nodeid,key,_ in nodes:
        prefix=f"{nodeid}: " if k==ASSEMBLY_KEY else ""
        if key in ("TowerCircularPlatform","GratingPlateLayout","CoalBunkerSteelHopper","SphericalTankLegSupport","SlabSpiralStair"):
            m.warnings.append(prefix+"原生源实现缺少完整板壳/平台板/格栅或踏步细节，待原生工程修复。")
        if key in ("SpaceGridTruss","TriangularPipeTruss","TrapezoidalPipeTruss","SteelTiedArchBridge"):
            m.warnings.append(prefix+"原生 DSL 入口部分名义钢管用实心圆杆/矩形杆表达，几何体积不可直接用于算量。")
    m.warnings.append("DSL 工程门禁与 ACIS 真机结果由 CAD 批量命令重新校验；离线图仅几何预览。")
    if ap.has_sidecar(path):
        audit["dsl_validation"]=m.dsl_validation
        audit["warnings"]=list(m.warnings)
        m.assembly_inspection=audit;m.assembly_contacts=interfaces
    return m

def save_copy(source_path,params,target_path):
    source=Path(source_path);target=Path(target_path)
    if source.resolve()==target.resolve() or ap.has_sidecar(source) and ap.sidecar_path(source).resolve()==target.resolve():raise ValueError("不得覆盖原始 DSL 或参数定义")
    if ap.has_sidecar(source):
        doc=ap.materialize(source,params)
        build_file(source,params)
        precheck_document(doc)
        target.write_text(json.dumps(doc,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
        return target
    doc=read(source);key,_=decode(doc);p=dict(params)
    s=doc["structures"][0]
    if key in ("LinearSteelMember","SteelColumn"):
        # Only actual independent-member geometry fields, not default values
        # inherited from other parametric families (which fail CAD geometry gate).
        geo={"span":"Span"} if key=="LinearSteelMember" else {"height":"Height"}
        opt={**MEMBER_OPTIONS,**{k:OPTS[k] for k in ("baseType","sectionAlign","sectionOrientation","planAlign")}}
        if key=="LinearSteelMember":opt["endPointOffsetZ"]="EndPointOffsetZ"
        # Keep any original optional fields, but never inject unrelated defaults.
        opt.update({k:v for k,v in OPTS.items() if k in (s.get("options") or {})})
        maps=(("geometry",geo),("sections",SECS),("options",opt))
    elif key=="ArcSteelMember" and section(p["ColumnSection"]).HasTaperedChannel:
        maps=(("geometry",{"span":"Span","subHeight":"SubHeight"}),
              ("sections",{"columnSection":"ColumnSection"}),
              ("options",{k:OPTS[k] for k in ("baseType","sectionAlign","sectionOrientation","planAlign","endPointOffsetZ")}))
    elif key=="SteelPlate" and str(p.get("PlateContourSerialized","")).startswith("B90:"):
        maps=(("geometry",{"height":"Height","plateThicknessMm":"PlateThickness"}),
              ("options",{**PLATE_OPTIONS,"planAlign":"PlanAlign"}))
    else:
        maps=(("geometry",GEO),("sections",SECS),("options",{**OPTS,**PLATE_OPTIONS} if key=="SteelPlate" else OPTS))
    for dog,m in maps:
        obj=s.setdefault(dog,{})
        for k,v in m.items():
            if v in p:
                if k=="memberTaperEndDiameterMm" and p[v]==0 and not isinstance(p[v],bool):obj.pop(k,None)
                else:obj[k]=p[v]
    s["placement"]={"mode":"world","origin":[p["OriginX"],p["OriginY"],p["OriginZ"]],"rotationDeg":p["RotationDeg"]}
    s["material"]=p.get("Material",s.get("material","Q355B"))
    doc["validationPolicy"]=STRICT.copy()
    decoded_key,decoded=decode(doc)
    build_preview(decoded_key,decoded) # invalid geometry never becomes a saved DSL copy
    precheck_document(doc)             # 另存/导出一律走共享严格字段与几何契约
    target.write_text(json.dumps(doc,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    return target
