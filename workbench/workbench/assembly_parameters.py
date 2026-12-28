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
FIXED_MEMBER_LIMIT=1000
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
    c=re.fullmatch(r"clippedSteelStock\.(spanMm|deltaZMm|sectionRollDeg|clipPlanes\[(0|[1-7])\]\.point\[(0|1|2)\])",target or "")
    if c:
        if node.get("structureType")!="ClippedSteelStock":raise ValueError("clipped stock target type")
        spec=node["clippedSteelStock"];field,row,col=c.groups()
        try:
            if row is not None:return spec["clipPlanes"][int(row)]["point"],int(col)
            return spec,field
        except (KeyError,IndexError) as exc:raise ValueError("binding requires explicit stock clip point") from exc
    t=re.fullmatch(r"circularTubePath\.(outerDiameterMm|wallThicknessMm|startCapMm|endCapMm|points\[(0|[1-9][0-9]?)\]\[(0|1)\]|cornerRadiiMm\[(0|[1-9][0-9]?)\])",target or "")
    if t:
        if node.get("structureType")!="CircularTubePath":raise ValueError("path target requires CircularTubePath")
        spec=node["circularTubePath"];field,row,col,ridx=t.groups()
        try:
            if row is not None:return spec["points"][int(row)],int(col)
            if ridx is not None:return spec["cornerRadiiMm"],int(ridx)
            return spec,field
        except (KeyError,IndexError) as exc:raise ValueError("binding requires existing path coordinate") from exc
    m=re.fullmatch(r"(profileExtrusion|profileRevolution)\.(lengthMm|radiusMm|sweepDeg|circularTube\.(?:outerDiameterMm|wallThicknessMm)|(?:profile|holes)\[(0|[1-9][0-9]{0,2})\]\[(0|1|2)\])",target or "")
    if not m:raise ValueError("unsupported target")
    kind,field,row,col=m.groups();extrusion=kind=="profileExtrusion"
    if node["structureType"]!=("ProfileExtrusion" if extrusion else "ProfileRevolution"):raise ValueError("source type mismatch")
    spec=node[kind]
    if extrusion and field=="lengthMm" or not extrusion and field in ("radiusMm","sweepDeg"):return spec,field
    if not extrusion and field.startswith("circularTube."):return spec["circularTube"],field.split(".")[1]
    if row is not None:
        holes=field.startswith("holes[");r=int(row);c=int(col)
        if holes and not extrusion or not holes and c>1:raise ValueError("invalid coordinate")
        try:return spec["holes" if holes else "profile"][r],c
        except (IndexError,KeyError) as exc:raise ValueError("binding requires existing source coordinate") from exc
    raise ValueError("unsupported target")

def resolve(source_json,recipe_json,overrides=None):
    recipe=_parse(recipe_json)
    _keys(recipe,"version sourceSha256 parameters bindings constraints contacts repeats")
    if recipe.get("version") not in (1,2) or recipe.get("sourceSha256")!=hashlib.sha256(source_json.encode()).hexdigest():raise ValueError("recipe source fingerprint/version mismatch")
    repeats=recipe.get("repeats")
    if recipe["version"]==1 and repeats is not None or recipe["version"]==2 and (not isinstance(repeats,list) or not 1<=len(repeats)<=32):
        raise ValueError("repeat definitions require version 2")
    parameters=recipe.get("parameters");bindings=recipe.get("bindings")
    if not isinstance(parameters,list) or not 1<=len(parameters)<=64 or not isinstance(bindings,list) or not 1<=len(bindings)<=20000:raise ValueError("invalid parameter/binding count")
    overrides=overrides or {};defs={};values={}
    for p in parameters:
        _keys(p,"name type defaultValue min max choices")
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
    def evaluate(x,defaults=False):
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
    source=_parse(source_json)
    _keys(source,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups")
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
    slots=set()
    for b in bindings:
        _keys(b,"nodeId target parameter constant terms")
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
            explicit=target.startswith(("profileExtrusion.","profileRevolution.","grating","circularTubePath.","clippedSteelStock."))
            angle=target in ("profileRevolution.sweepDeg","clippedSteelStock.sectionRollDeg")
            if not isinstance(b.get("terms"),list) or any((defs.get(t.get("parameter"),{}).get("type")=="angle")!=angle for t in b["terms"]):raise ValueError("binding unit mismatch")
            if (explicit or target=="endPointOffsetZ" or node.get("structureType") in ("ProfileExtrusion","ProfileRevolution","SphericalJoint","WeldedGratingPanel","CircularTubePath","ClippedSteelStock") and target.startswith("origin")) and abs(container[slot]-evaluate(b,True))>1e-7:raise ValueError("default does not reproduce source coordinate")
            n=evaluate(b)
            if target=="bayCount" and n!=math.trunc(n):raise ValueError("bayCount must be integer")
            container[slot]=n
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
    return resolve(source.read_text(encoding="utf-8"),sidecar_path(source).read_text(encoding="utf-8"),overrides)
