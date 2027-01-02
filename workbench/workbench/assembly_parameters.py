"""Immutable drawing recipe materialization, parity with DslAssemblyParameters.

No eval, no global transform, no arbitrary JSON pointer. Existing node identifiers,
tags, material and source metadata survive. User overrides never rewrite the source.
"""
import copy
import hashlib
import json
import math
import re
from pathlib import Path

from .geometry import section
FIXED_MEMBER_LIMIT=2000
REPEATED_MEMBER_LIMIT=500

def _keys(obj, allowed):
    if not isinstance(obj, dict) or set(obj) - set(allowed.split()):
        raise ValueError("invalid assembly recipe fields")

def _unique(pairs):
    d = {}
    for k,v in pairs:
        if k in d: raise ValueError("duplicate JSON key: "+k)
        d[k]=v
    return d

def _parse(s):
    if len(s.encode("utf-8"))>20000000: raise ValueError("input too large")
    return json.loads(s, object_pairs_hook=_unique,parse_constant=lambda x: (_ for _ in ()).throw(ValueError(x)))

def sidecar_path(source):
    source=Path(source)
    if not source.name.lower().endswith(".dsl.json"): raise ValueError("expected .dsl.json")
    return source.with_name(source.name[:-9]+".parameters.json")

def has_sidecar(source):
    return Path(source).name.lower().endswith(".dsl.json") and sidecar_path(source).is_file()

def finite(v):
    return isinstance(v,(float,int)) and not isinstance(v,bool) and math.isfinite(v)

def _explicit_slot(node,target):
    ts=re.fullmatch(r"tankShell\.(diameterMm|totalHeightMm)",target or "")
    if ts:
        if node.get("structureType")!="TankShell":raise ValueError("tankShell binding requires TankShell")
        return node["tankShell"],ts.group(1)
    stair=re.fullmatch(r"tankSpiralStair\.(tankDiameterMm|totalHeightMm|startAngleDeg|slopeDeg|stairWidthMm|innerClearanceMm|stepRiseMm|handrailHeightMm)",target or "")
    if stair:
        if node.get("structureType")!="TankSpiralStair":raise ValueError("tankSpiralStair binding requires TankSpiralStair")
        return node["tankSpiralStair"],stair.group(1)
    plat=re.fullmatch(r"tankRoofPlatform\.(tankDiameterMm|elevationMm|innerRadiusMm|outerRadiusMm|startAngleDeg|sweepAngleDeg|deckThicknessMm|supportHeightMm|handrailHeightMm)",target or "")
    if plat:
        if node.get("structureType")!="TankRoofPlatform":raise ValueError("tankRoofPlatform binding requires TankRoofPlatform")
        return node["tankRoofPlatform"],plat.group(1)
    sad=re.fullmatch(r"saddleSupport\.(vesselOuterDiameterMm|wrapAngleDeg|centerHeightMm|saddleWidthMm|webThicknessMm|wearPlateThicknessMm|basePlateLengthMm|basePlateWidthMm|basePlateThicknessMm|anchorBoltDiameterMm|anchorBoltSpacingYmm)",target or "")
    if sad:
        if node.get("structureType")!="SaddleSupport":raise ValueError("saddleSupport binding requires SaddleSupport")
        return node["saddleSupport"],sad.group(1)
    head=re.fullmatch(r"ellipsoidalHead\.(outerDiameterMm|riseMm|wallThicknessMm|straightFlangeMm)",target or "")
    if head:
        if node.get("structureType")!="EllipsoidalHead":raise ValueError("ellipsoidal head binding requires actual head")
        return node["ellipsoidalHead"],head.group(1)
    cap=re.fullmatch(r"sphericalCap\.(baseDiameterMm|riseMm|wallThicknessMm)",target or "")
    if cap:
        if node.get("structureType")!="SphericalCap":raise ValueError("spherical cap binding requires actual cap")
        return node["sphericalCap"],cap.group(1)
    w=re.fullmatch(r"profileExtrusion\.(clipPlanes\[(0|[1-7])\]\.point|transverseBores\[(0|[1-9][0-9]{0,2})\]\.center)\[(0|1|2)\]",target or "")
    if w:
        if node.get("structureType")!="ProfileExtrusion":raise ValueError("world coordinate slot requires ProfileExtrusion")
        _,clip,bore,axis=w.groups()
        try:
            row=int(clip if clip is not None else bore)
            return node["profileExtrusion"]["clipPlanes" if clip is not None else "transverseBores"][row]["point" if clip is not None else "center"],int(axis)
        except (KeyError,IndexError) as exc:raise ValueError("binding requires explicitly existing world feature") from exc
    c=re.fullmatch(r"clippedSteelStock\.(spanMm|deltaZMm|sectionRollDeg|clipPlanes\[(0|[1-7])\]\.point\[(0|1|2)\])",target or "")
    if c:
        if node.get("structureType")!="ClippedSteelStock":raise ValueError("clipped stock target type")
        spec=node["clippedSteelStock"];field,row,col=c.groups()
        try:
            if row is not None:return spec["clipPlanes"][int(row)]["point"],int(col)
            return spec,field
        except (KeyError,IndexError) as exc:raise ValueError("binding requires explicit stock clip point") from exc
    t=re.fullmatch(r"circularTubePath\.(outerDiameterMm|wallThicknessMm|startCapMm|endCapMm|helixRadiusMm|helixRiseMm|helixSweepDeg|points\[(0|[1-9][0-9]?)\]\[(0|1)\]|cornerRadiiMm\[(0|[1-9][0-9]?)\])",target or "")
    if t:
        if node.get("structureType")!="CircularTubePath":raise ValueError("path target requires CircularTubePath")
        spec=node["circularTubePath"];field,row,col,ridx=t.groups()
        try:
            if row is not None:return spec["points"][int(row)],int(col)
            if ridx is not None:return spec["cornerRadiiMm"],int(ridx)
            return spec,field
        except (KeyError,IndexError) as exc:raise ValueError("binding requires existing path coordinate") from exc
    m=re.fullmatch(r"(profileExtrusion|profileRevolution)\.(lengthMm|radiusMm|sweepDeg|helixRiseMm|circularTube\.(?:outerDiameterMm|wallThicknessMm)|(?:profile|holes)\[(0|[1-9][0-9]{0,2})\]\[(0|1|2)\])",target or "")
    if not m:raise ValueError("unsupported target")
    kind,field,row,col=m.groups();extrusion=kind=="profileExtrusion"
    if node["structureType"]!=("ProfileExtrusion" if extrusion else "ProfileRevolution"):raise ValueError("source type mismatch")
    spec=node[kind]
    if extrusion and field=="lengthMm" or not extrusion and field in ("radiusMm","sweepDeg","helixRiseMm"):return spec,field
    if not extrusion and field.startswith("circularTube."):return spec["circularTube"],field.split(".")[1]
    if row is not None:
        holes=field.startswith("holes[");r=int(row);c=int(col)
        if holes and not extrusion or not holes and c>1:raise ValueError("invalid coordinate")
        try:return spec["holes" if holes else "profile"][r],c
        except (IndexError,KeyError) as exc:raise ValueError("binding requires existing source coordinate") from exc
    raise ValueError("unsupported target")

def resolve(source_json,recipe_json,overrides=None):
    recipe=_parse(recipe_json)
    _keys(recipe,"version sourceSha256 parameters bindings constraints contacts repeats holeArrays presets visibilityRules")
    if recipe.get("version") not in (1,2) or recipe.get("sourceSha256")!=hashlib.sha256(source_json.encode()).hexdigest():raise ValueError("recipe source fingerprint/version mismatch")
    repeats=recipe.get("repeats")
    if recipe["version"]==1 and repeats is not None or recipe["version"]==2 and (not isinstance(repeats,list) or not 1<=len(repeats)<=32):
        raise ValueError("repeat definitions require version 2")
    parameters=recipe.get("parameters");bindings=recipe.get("bindings")
    if not isinstance(parameters,list) or not 1<=len(parameters)<=64 or not isinstance(bindings,list) or not 1<=len(bindings)<=20000:raise ValueError("invalid parameter/binding count")
    overrides=overrides or {};defs={};values={}
    for p in parameters:
        _keys(p,"name type defaultValue min max choices label displayName description group order unit visibleWhen enabledWhen")
        name=p.get("name","");kind=p.get("type");default=p.get("defaultValue");value=overrides.get(name,default)
        if not isinstance(name,str) or not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]{0,63}",name) or name in defs:raise ValueError("invalid or duplicate parameter name")
        if not isinstance(default,str) or not isinstance(value,str):raise ValueError("values must be invariant strings")
        if kind=="section":
            choices=p.get("choices")
            if not isinstance(choices,list) or not 1<=len(choices)<=128 or default not in choices or value not in choices:raise ValueError("invalid section choice")
            for c in choices:section(c)
        else:
            lo=p.get("min");hi=p.get("max")
            if kind not in ("length","integer","angle") or not finite(lo) or not finite(hi) or not (-359.999 if kind=="angle" else 0)<=lo<=hi<=(359.999 if kind=="angle" else 1e6):raise ValueError("invalid numeric definition")
            for x in (default,value):
                if not re.fullmatch(r"\s*[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?\s*",x):raise ValueError("invalid numeric value")
                n=float(x)
                if not finite(n) or not lo<=n<=hi or kind=="integer" and n!=math.trunc(n):raise ValueError("parameter out of bounds")
        defs[name]=p;values[name]=value
    if set(overrides)-set(defs):raise ValueError("unknown override")
    def _op(op,args):
        if not isinstance(op,str) or op not in ("hypot","atan2","min","max","floor"):raise ValueError("unsupported math op: "+str(op))
        if not isinstance(args,list) or not 1<=len(args)<=4 or any(not finite(a) or abs(a)>1e8 for a in args):raise ValueError("invalid args for op: "+op)
        if op=="hypot":
            if len(args)<2 or len(args)>3:raise ValueError("hypot expects 2 or 3 arguments")
            res=math.sqrt(sum(a*a for a in args))
        elif op=="atan2":
            if len(args)!=2:raise ValueError("atan2 expects 2 arguments (y, x)")
            res=math.atan2(args[0],args[1])*180.0/math.pi
        elif op=="min":res=min(args)
        elif op=="max":res=max(args)
        else:
            if len(args)!=1:raise ValueError("floor expects 1 argument")
            res=math.floor(args[0])
        if not finite(res) or abs(res)>1e8:raise ValueError("math op result out of bounds: "+op)
        return res
    def evaluate(x,defaults=False,depth=0):
        if not isinstance(x,dict):raise ValueError("expression must be an object")
        if x.get("op") is not None:
            if depth>4:raise ValueError("expression nesting exceeds limit")
            if x.get("terms") is not None:raise ValueError("op expression cannot mix terms")
            return _op(x["op"],[evaluate(a,defaults,depth+1) for a in (x.get("args") or [])])
        if x.get("args") is not None:raise ValueError("args requires op")
        constant=x.get("constant",0);terms=x.get("terms")
        if not finite(constant) or abs(constant)>1e8 or not isinstance(terms,list) or not 1<=len(terms)<=32:raise ValueError("invalid affine expression")
        result=constant
        for t in terms:
            _keys(t,"parameter coefficient dimension")
            p=t.get("parameter");c=t.get("coefficient");dim=t.get("dimension")
            if p not in defs or not finite(c) or abs(c)>1e6:raise ValueError("invalid affine term")
            if defs[p]["type"]=="section":
                if dim not in ("H","B","Tw","Tf"):raise ValueError("invalid section dimension")
                v=getattr(section(defs[p]["defaultValue"] if defaults else values[p]),dim)
            else:
                if dim:raise ValueError("numeric parameter has no section dimension")
                v=float(defs[p]["defaultValue"] if defaults else values[p])
            result+=c*v
        if not finite(result) or abs(result)>1e8:raise ValueError("expression result out of bounds")
        return result
    for c in recipe.get("constraints",[]):
        _keys(c,"description minimum constant terms")
        if not finite(c.get("minimum")) or evaluate(c)<c["minimum"]-1e-7:raise ValueError("constraint failed: "+str(c.get("description")))
    # C# DslAssemblyParameters 已支持 presets / visibilityRules；workbench 同步接受并做结构校验，
    # 不参与几何求值（preset 只是参数取值快照，visibilityRule 只是 UI 显隐提示）。
    presets=recipe.get("presets")
    if presets is not None:
        if not isinstance(presets,list) or not 1<=len(presets)<=64:raise ValueError("invalid preset count")
        seen_presets=set()
        for pr in presets:
            _keys(pr,"name label displayName description values")
            pname=pr.get("name")
            if not isinstance(pname,str) or not pname.strip() or pname in seen_presets:raise ValueError("invalid or duplicate preset name")
            seen_presets.add(pname)
            values_map=pr.get("values")
            if not isinstance(values_map,dict):raise ValueError("preset values must be an object")
            for k,v in values_map.items():
                if k not in defs:raise ValueError("preset references unknown parameter: "+str(k))
                # 与 C# Dictionary<string,string> 严格一致：preset 值只能是字符串，
                # 数值型 preset 在原生侧同样无法反序列化，不能在这里放宽。
                if not isinstance(v,str) or not v.strip():raise ValueError("preset value must be invariant string")
    rules=recipe.get("visibilityRules")
    if rules is not None:
        if not isinstance(rules,list) or len(rules)>1000:raise ValueError("invalid visibility rule count")
        for vr in rules:
            _keys(vr,"nodeId nodePrefix visibleWhen description")
            if not isinstance(vr.get("visibleWhen"),str) or not vr["visibleWhen"].strip():raise ValueError("visibility rule requires visibleWhen")
            if not isinstance(vr.get("nodeId") or vr.get("nodePrefix"),str):raise ValueError("visibility rule requires nodeId or nodePrefix")
    source=_parse(source_json)
    _keys(source,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups customSections")
    if source.get("connections"):raise ValueError("sidecar connection editing is not supported")
    if "$schema" in source and not isinstance(source["$schema"],str):raise ValueError("$schema must be a string")
    nodes={};original_ids=set()
    for node in source["structures"]:
        ident=node.get("id")
        if not isinstance(ident,str) or not ident or ident.casefold() in original_ids:raise ValueError("invalid source node id")
        nodes[ident]=node;original_ids.add(ident.casefold())
    repeat_plans=[];repeated=set();template_axes={};generated_ids=set()
    def repeat_id(r,index):
        return r["nodePrefix"]+str(index).zfill(r["idDigits"])
    def station(node,axis):
        xyz=node["placement"]["origin"]
        if not isinstance(xyz,list) or len(xyz)!=3 or not finite(xyz[axis]):raise ValueError("repeat lacks explicit numeric placement")
        return xyz[axis]
    def same_json(a,b):
        if finite(a) and finite(b):return a==b
        if type(a)!=type(b):return False
        if isinstance(a,dict):return a.keys()==b.keys() and all(same_json(a[k],b[k]) for k in a)
        if isinstance(a,list):return len(a)==len(b) and all(same_json(x,y) for x,y in zip(a,b))
        return a==b
    def shape_key(node,axis):
        clone=copy.deepcopy(node);clone["id"]=clone["tag"]="";clone["placement"]["origin"][axis]=0
        return clone
    def eval_expression(expr,defaults=False):
        _keys(expr,"constant terms")
        return evaluate(expr,defaults)
    for r in repeats or []:
        _keys(r,"nodePrefix idDigits countParameter axis start end minimumSpacing contactTargets")
        prefix=r.get("nodePrefix");digits=r.get("idDigits");name=r.get("countParameter");ax=r.get("axis")
        if not isinstance(prefix,str) or not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]{0,63}",prefix) or type(digits) is not int or not 1<=digits<=3 or name not in defs or defs[name]["type"]!="integer" or defs[name]["min"]<2 or defs[name]["max"]>100:
            raise ValueError("invalid bounded repeat count or prefix")
        if ax not in ("X","Y","Z"):raise ValueError("repeat axis must be X, Y or Z")
        axis="XYZ".index(ax);default_count=int(float(defs[name]["defaultValue"]));count=int(float(values[name]))
        default_start=eval_expression(r["start"],True);default_end=eval_expression(r["end"],True)
        start=eval_expression(r["start"]);end=eval_expression(r["end"])
        spacing=eval_expression(r["minimumSpacing"]);default_spacing=eval_expression(r["minimumSpacing"],True)
        step=(end-start)/(count-1);default_step=(default_end-default_start)/(default_count-1)
        if spacing<=0 or default_spacing<=0 or step<spacing-1e-7 or default_step<default_spacing-1e-7:raise ValueError("repeat spacing below configured minimum: "+prefix)
        members=[];key=None
        for i in range(1,default_count+1):
            ident=repeat_id(r,i)
            if ident not in nodes or ident.casefold() in repeated or nodes[ident].get("tag")!=ident:raise ValueError("repeat source ids/tags must be consecutive and unique")
            node=nodes[ident];repeated.add(ident.casefold())
            if abs(station(node,axis)-(default_start+(i-1)*default_step))>0.01:raise ValueError("repeat default stations must match original drawing")
            shape=shape_key(node,axis)
            if key is not None and not same_json(shape,key):raise ValueError("repeat source members are not identical")
            key=shape;members.append(ident)
        template_axes[members[0]]="origin"+ax
        if any(i.casefold().startswith(prefix.casefold()) and i not in members for i in nodes):raise ValueError("unexpected source id under repeat prefix")
        for i in range(1,count+1):
            key=repeat_id(r,i).casefold()
            if key in generated_ids:raise ValueError("overlapping repeat identities")
            generated_ids.add(key)
        targets=r.get("contactTargets")
        if not isinstance(targets,list) or not 1<=len(targets)<=500 or any(not isinstance(t,str) or not t for t in targets) or len({t.casefold() for t in targets})!=len(targets):raise ValueError("repeat must declare unique contact targets")
        repeat_plans.append((r,members,axis,count,start,end))
    fixed_tags={n["tag"].casefold() for ident,n in nodes.items() if ident.casefold() not in repeated and isinstance(n.get("tag"),str)}
    if generated_ids & ((original_ids-repeated)|fixed_tags):raise ValueError("generated repeat identity or tag collides with fixed source node")
    if len(nodes)-len(repeated)+len(generated_ids)>(FIXED_MEMBER_LIMIT if recipe["version"]==1 else REPEATED_MEMBER_LIMIT):raise ValueError("assembly exceeds fixed/repeat member budget")
    contacts=[];contact_keys=set()
    def declare(a,b):
        if len(contacts)>=20000:raise ValueError("repeat contact count exceeds 20000")
        key=tuple(sorted((a.casefold(),b.casefold())))
        if a==b or key in contact_keys:raise ValueError("invalid or duplicate declared contact")
        contact_keys.add(key);contacts.append([a,b])
    for pair in recipe.get("contacts",[]):
        if not isinstance(pair,list) or len(pair)!=2 or any(not isinstance(x,str) or x not in nodes or x.casefold() in repeated for x in pair):raise ValueError("fixed contacts must reference existing fixed nodes")
        declare(*pair)
    for r,_,_,count,_,_ in repeat_plans:
        for target in r["contactTargets"]:
            if target not in nodes or target.casefold() in repeated:raise ValueError("repeat contacts require fixed source targets")
        for i in range(1,count+1):
            for target in r["contactTargets"]:declare(repeat_id(r,i),target)
    hole_arrays=recipe.get("holeArrays")
    if "holeArrays" in recipe and (recipe["version"]!=1 or not isinstance(hole_arrays,list) or not 1<=len(hole_arrays)<=64):raise ValueError("hole arrays require fixed topology and bounded array count")
    holes_by_node={}
    def hole_measure(expr,defaults=False):
        _keys(expr,"constant terms")
        if not isinstance(expr.get("terms"),list) or any(defs.get(t.get("parameter"),{}).get("type")=="angle" for t in expr["terms"]):raise ValueError("hole grid expression must be affine length")
        return evaluate(expr,defaults)
    for grid in hole_arrays or []:
        _keys(grid,"nodeId diameterMm pitchUMm pitchVMm rowCount columnLengthMm exclusions")
        ident=grid.get("nodeId")
        if not isinstance(ident,str) or ident in holes_by_node or ident not in nodes or nodes[ident].get("structureType")!="ProfileExtrusion":raise ValueError("hole array requires unique source ProfileExtrusion")
        dia=grid.get("diameterMm");pu=grid.get("pitchUMm");pv=grid.get("pitchVMm");rows=grid.get("rowCount");exclusions=grid.get("exclusions",[])
        if not all(finite(x) for x in (dia,pu,pv)) or not 0.1<=dia<=200 or not dia<pu<=1000000 or not dia<pv<=1000000 or type(rows) is not int or not 1<=rows<=128 or not isinstance(exclusions,list) or len(exclusions)>8:raise ValueError("invalid explicit hole grid bounds")
        def pattern(default=False):
            length=hole_measure(grid["columnLengthMm"],default)
            if not 0<length<=1000000:raise ValueError("invalid hole grid column length")
            cols=math.floor(length/pu)
            if not 1<=cols or cols*rows>128:raise ValueError("hole array candidate budget exceeds 128")
            rects=[]
            for r in exclusions:
                _keys(r,"minU maxU minV maxV")
                rect=[hole_measure(r[k],default) for k in ("minU","maxU","minV","maxV")]
                if rect[0]>=rect[1] or rect[2]>=rect[3]:raise ValueError("invalid hole exclusion rectangle")
                rects.append(rect)
            out=[]
            for j in range(rows):
                v=(j-(rows-1)/2)*pv
                for i in range(cols):
                    u=(i-(cols-1)/2)*pu
                    if any(a<=u<=b and c<=v<=d for a,b,c,d in rects):continue
                    out.append([u,v,dia])
            if not out:raise ValueError("hole grid cannot remove every source hole")
            return out
        before=nodes[ident].get("profileExtrusion",{}).get("holes");baseline=pattern(True)
        if not isinstance(before,list) or len(before)!=len(baseline) or any(not isinstance(r,list) or len(r)!=3 or any(not finite(x) or abs(x-y)>1e-7 for x,y in zip(r,q)) for r,q in zip(before,baseline)):raise ValueError("hole grid defaults must reproduce original ordered circle array")
        holes_by_node[ident]=pattern()
    slots=set()
    fishmouth_end_slots=[]
    source_fishmouth_nodes={b.get("nodeId"):copy.deepcopy(nodes[b["nodeId"]]) for b in bindings
                           if isinstance(b,dict) and b.get("nodeId") in nodes and isinstance(b.get("target"),str)
                           and b["target"].endswith(".fishmouthEndStation")}
    def horizontal_end_station(node,index):
        opts=node.get("options",{});raw=opts.get("memberMachining")
        span=node.get("geometry",{}).get("span");offset=opts.get("endPointOffsetZ",0)
        if node.get("structureType")!="LinearSteelMember" or node.get("decomposeToMembers") is True or not finite(span) or span<50 or not finite(offset) or offset!=0 or not isinstance(raw,str):
            raise ValueError("fishmouth station requires an existing horizontal independent round-tube member")
        sec=section(node.get("sections",{}).get("columnSection",""))
        if sec.Shape!="PipeTube" or sec.H!=sec.B:raise ValueError("fishmouth station requires genuine round tube")
        records=raw.split(";")
        if not 1<=len(records)<=2 or index>=len(records):raise ValueError("F end station index absent")
        seen=set()
        for record in records:
            f=record.split(",")
            if len(f)!=9 or f[0]!="F" or f[1] not in ("Start","End") or f[1] in seen:raise ValueError("F end station cannot edit alternate cutting families")
            seen.add(f[1])
            try:v=[float(s) for s in f[2:]]
            except ValueError:raise ValueError("invalid source F record")
            if not all(map(finite,v)) or abs(v[0]-sec.H)>1e-7 or v[1]!=0 or v[2]!=0 or v[6]!=0 or abs(math.hypot(v[4],v[5])-1)>1e-7 or f[1]=="Start" and v[3]!=0:
                raise ValueError("only equal diameter perpendicular centered end fishmouth is editable")
        fields=records[index].split(",")
        if fields[1]!="End":raise ValueError("only existing End fishmouth station can bind")
        return span,records,fields
    for b in bindings:
        _keys(b,"nodeId target parameter constant terms op args")
        ident=b.get("nodeId");target=b.get("target")
        key=(ident,target)
        if ident not in nodes or key in slots or ident.casefold() in repeated and (ident not in template_axes or template_axes[ident]==target):raise ValueError("unknown or duplicate target")
        slots.add(key);node=nodes[ident]
        cs_match=re.fullmatch(r"clippedSteelStock\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.(station|offset)",target or "")
        if cs_match:
            if node.get("structureType")!="ClippedSteelStock" or b.get("parameter") or not isinstance(b.get("terms"),list) or any(defs.get(t.get("parameter"),{}).get("type")=="angle" for t in b["terms"]):raise ValueError("clipped stock machining requires affine length")
            stock=node["clippedSteelStock"];raw=stock.get("memberMachining")
            if not isinstance(raw,str):raise ValueError("Explicit machining text required")
            records=raw.split(";");k=int(cs_match.group(1));col=2 if cs_match.group(2)=="station" else 3
            if k>=len(records):raise ValueError("Machining index absent")
            f=records[k].split(",")
            if not ((f[0]=="H" and len(f)==5) or (f[0]=="S" and len(f)==7) or (f[0]=="R" and len(f)==6)):raise ValueError("Only closed H/S/R source records")
            if abs(float(f[col])-evaluate(b,True))>1e-7:raise ValueError("default does not reproduce original stock machining coordinate")
            f[col]=format(evaluate(b),".17g");records[k]=",".join(f);stock["memberMachining"]=";".join(records);continue
        if ident in holes_by_node and isinstance(target,str) and target.startswith("profileExtrusion.holes["):raise ValueError("hole grid cannot mix with individual source hole overrides")
        fishmatch=re.fullmatch(r"options\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.fishmouthEndStation",target or "")
        if fishmatch:
            if recipe["version"]!=1 or b.get("parameter") or not isinstance(b.get("terms"),list) or any(defs.get(t.get("parameter"),{}).get("type")=="angle" for t in b["terms"]):raise ValueError("F end station needs a fixed topology affine length")
            k=int(fishmatch.group(1));prior=source_fishmouth_nodes[ident]
            span,_,fields=horizontal_end_station(prior,k)
            if abs(float(fields[5])-span)>1e-7 or abs(float(fields[5])-evaluate(b,True))>1e-7:raise ValueError("F end station default must reproduce original centered junction")
            fishmouth_end_slots.append((b,node,k));continue
        station_match=re.fullmatch(r"options\.memberMachining\[(0|[1-9][0-9]{0,2})\]\.station",target)
        if station_match:
            raw=node.get("options",{}).get("memberMachining")
            if node.get("structureType") not in ("LinearSteelMember","SteelColumn") or not isinstance(raw,str) or b.get("parameter") or not isinstance(b.get("terms"),list) or any(defs.get(t.get("parameter"),{}).get("type")=="angle" for t in b["terms"]):raise ValueError("machining station requires affine length")
            records=raw.split(";");k=int(station_match.group(1))
            if k>=len(records) or any(t.startswith("F,") for t in records):raise ValueError("station absent or F unsupported")
            fields=records[k].split(",")
            if not ((fields[0]=="H" and len(fields)==5) or (fields[0]=="S" and len(fields)==7) or (fields[0] in ("R","N") and len(fields)==6)):raise ValueError("invalid H/S/R/N record")
            if abs(float(fields[2])-evaluate(b,True))>1e-7:raise ValueError("default does not reproduce source station")
            fields[2]=format(evaluate(b),".17g");records[k]=",".join(fields);node["options"]["memberMachining"]=";".join(records);continue
        if target in ("originX","originY","originZ"):container=node["placement"]["origin"];slot="XYZ".index(target[-1])
        elif target=="rotationDeg":
            if "placement" not in node or "rotationDeg" not in node["placement"]:raise ValueError("source placement lacks explicit rotationDeg")
            container=node["placement"];slot="rotationDeg"
        elif target in ("offsetX","offsetY","offsetZ"):
            if "placement" not in node or not isinstance(node["placement"].get("offset"),list) or len(node["placement"]["offset"])!=3:raise ValueError("source placement lacks explicit offset")
            container=node["placement"]["offset"];slot="XYZ".index(target[-1])
        elif target=="options.sectionRollDeg":
            if "options" not in node or "sectionRollDeg" not in node["options"]:raise ValueError("source options lacks explicit sectionRollDeg")
            container=node["options"];slot="sectionRollDeg"
        elif target=="endPointOffsetZ":
            if node.get("structureType")!="LinearSteelMember" or target not in node.get("options",{}):raise ValueError("endPointOffsetZ requires existing independent LinearSteelMember")
            container=node["options"];slot=target
        elif target in ("span","length","height","plateThicknessMm","bayCount"):container=node["geometry"];slot=target
        elif target in ('gratingLengthMm', 'gratingWidthMm', 'gratingBearingDepthMm', 'gratingBearingThicknessMm', 'gratingBearingPitchMm', 'gratingCrossbarDiameterMm', 'gratingCrossbarDepthMm', 'gratingCrossbarThicknessMm', 'gratingCrossbarPitchMm', 'gratingBandThicknessMm', 'gratingNoseProjectionMm', 'gratingNoseThicknessMm'):
            if node.get("structureType")!="WeldedGratingPanel":raise ValueError("grating target requires actual grating node")
            container=node["weldedGratingPanel"];slot=target[7].lower()+target[8:]
        elif target=="clippedStockSection":
            if node.get("structureType")!="ClippedSteelStock":raise ValueError("clipped stock section target")
            container=node["clippedSteelStock"];slot="section"
        elif target in ("columnSection","beamSection","braceSection"):container=node["sections"];slot=target
        else:container,slot=_explicit_slot(node,target)
        if target.endswith("Section"):
            p=b.get("parameter")
            if p not in defs or defs[p]["type"]!="section" or "terms" in b or b.get("constant",0)!=0 or not isinstance(container[slot],str):raise ValueError("section target requires section parameter")
            if target=="clippedStockSection" and container[slot]!=defs[p]["defaultValue"]:raise ValueError("default does not reproduce source section")
            container[slot]=values[p]
        else:
            if b.get("parameter") or not finite(container[slot]):raise ValueError("numeric target requires terms")
            explicit=target.startswith(("profileExtrusion.","profileRevolution.","grating","circularTubePath.","clippedSteelStock.","sphericalCap.","ellipsoidalHead.","tankShell.","tankSpiralStair.","tankRoofPlatform.","saddleSupport."))
            angle=target in ("profileRevolution.sweepDeg","clippedSteelStock.sectionRollDeg","rotationDeg","options.sectionRollDeg","tankSpiralStair.startAngleDeg","tankSpiralStair.slopeDeg","tankRoofPlatform.startAngleDeg","tankRoofPlatform.sweepAngleDeg","saddleSupport.wrapAngleDeg")
            def _unit_ok(expr):
                if not isinstance(expr,dict):return False
                if expr.get("op") is not None:
                    args=expr.get("args")
                    return isinstance(args,list) and len(args)>=1 and all(_unit_ok(a) for a in args)
                terms=expr.get("terms")
                if not isinstance(terms,list):return False
                return all((defs.get(t.get("parameter"),{}).get("type")=="angle")==angle for t in terms)
            if not _unit_ok(b):raise ValueError("binding unit mismatch")
            if (explicit or target in ("endPointOffsetZ","rotationDeg","options.sectionRollDeg") or node.get("structureType") in ("ProfileExtrusion","ProfileRevolution","SphericalJoint","SphericalCap","EllipsoidalHead","WeldedGratingPanel","CircularTubePath","ClippedSteelStock","TankShell","TankSpiralStair","TankRoofPlatform","SaddleSupport") and target.startswith("origin")) and abs(container[slot]-evaluate(b,True))>1e-7:raise ValueError("default does not reproduce source coordinate")
            n=evaluate(b)
            if target=="bayCount" and n!=math.trunc(n):raise ValueError("bayCount must be integer")
            container[slot]=n
    for b,node,k in fishmouth_end_slots:
        span,records,fields=horizontal_end_station(node,k)
        n=evaluate(b)
        if abs(n-span)>1e-7:raise ValueError("F end station must match the final edited true member span")
        fields[5]=format(n,".17g");records[k]=",".join(fields)
        node["options"]["memberMachining"]=";".join(records)
    for ident,holes in holes_by_node.items():nodes[ident]["profileExtrusion"]["holes"]=holes
    # Moving a source extrusion in an overall recipe must explicitly bind all
    # affected world-fixed clip points and bore centers. A clip point axis with
    # zero normal component has no geometric effect and need not be bound.
    for ident,source_node in nodes.items():
        if source_node.get("structureType")!="ProfileExtrusion":continue
        spec=source_node["profileExtrusion"]
        for j,axis in enumerate("XYZ"):
            if (ident,"origin"+axis) not in slots:continue
            for i,c in enumerate(spec.get("clipPlanes",[])):
                if abs(c["normal"][j])>1e-9 and (ident,f"profileExtrusion.clipPlanes[{i}].point[{j}]") not in slots:
                    raise ValueError("Moved profile requires explicit associated clip point binding")
            for i,c in enumerate(spec.get("transverseBores",[])):
                if (ident,f"profileExtrusion.transverseBores[{i}].center[{j}]") not in slots:
                    raise ValueError("Moved profile requires explicit associated bore center binding")
    expanded={}
    for r,members,axis,count,start,end in repeat_plans:
        step=(end-start)/(count-1)
        items=[]
        for i in range(1,count+1):
            node=copy.deepcopy(nodes[members[0]])
            node["id"]=node["tag"]=repeat_id(r,i)
            node["placement"]["origin"][axis]=start+(i-1)*step
            items.append(node)
        expanded[members[0]]=items
    if repeat_plans:
        source["structures"]=[item for node in source["structures"] for item in (expanded[node["id"]] if node["id"] in expanded else [] if node["id"].casefold() in repeated else [node])]
    if "parameterization" in source.get("metadata",{}):raise ValueError("source is not an immutable drawing baseline")
    source.setdefault("metadata",{})["parameterization"]={"sourceSha256":recipe["sourceSha256"],"values":values,"status":"DerivedGeometryOnly","expectedConnections":contacts}
    return source

def materialize(source,overrides=None):
    source=Path(source)
    # 使用 read_bytes().decode("utf-8-sig") 与 C# File.ReadAllText / dsl_validate / render_preview 保持字节级 SHA-256 一致
    return resolve(source.read_bytes().decode("utf-8-sig"),sidecar_path(source).read_bytes().decode("utf-8-sig"),overrides)
