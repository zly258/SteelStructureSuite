"""Immutable drawing recipe materialization, parity with DslAssemblyParameters.

No eval, no global transform, no arbitrary JSON pointer. Existing node identifiers,
tags, material and source metadata survive. User overrides never rewrite the source.
"""
import hashlib
import json
import math
import re
from pathlib import Path

from .geometry import section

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

def resolve(source_json,recipe_json,overrides=None):
    recipe=_parse(recipe_json)
    _keys(recipe,"version sourceSha256 parameters bindings constraints contacts")
    if recipe.get("version")!=1 or recipe.get("sourceSha256")!=hashlib.sha256(source_json.encode()).hexdigest():raise ValueError("recipe source fingerprint/version mismatch")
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
            if kind not in ("length","integer") or not finite(lo) or not finite(hi) or not 0<=lo<=hi<=1e6:raise ValueError("invalid numeric definition")
            for x in (default,value):
                if not re.fullmatch(r"\s*[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?\s*",x):raise ValueError("invalid numeric value")
                n=float(x)
                if not finite(n) or not lo<=n<=hi or kind=="integer" and n!=math.trunc(n):raise ValueError("parameter out of bounds")
        defs[name]=p;values[name]=value
    if set(overrides)-set(defs):raise ValueError("unknown override")
    def evaluate(x):
        constant=x.get("constant",0);terms=x.get("terms")
        if not finite(constant) or abs(constant)>1e8 or not isinstance(terms,list) or not 1<=len(terms)<=32:raise ValueError("invalid affine expression")
        result=constant
        for t in terms:
            _keys(t,"parameter coefficient dimension")
            p=t.get("parameter");c=t.get("coefficient");dim=t.get("dimension")
            if p not in defs or not finite(c) or abs(c)>1e6:raise ValueError("invalid affine term")
            if defs[p]["type"]=="section":
                if dim not in ("H","B","Tw","Tf"):raise ValueError("invalid section dimension")
                v=getattr(section(values[p]),dim)
            else:
                if dim:raise ValueError("numeric parameter has no section dimension")
                v=float(values[p])
            result+=c*v
        if not finite(result) or abs(result)>1e8:raise ValueError("expression result out of bounds")
        return result
    for c in recipe.get("constraints",[]):
        _keys(c,"description minimum constant terms")
        if not finite(c.get("minimum")) or evaluate(c)<c["minimum"]-1e-7:raise ValueError("constraint failed: "+str(c.get("description")))
    source=_parse(source_json)
    _keys(source,"$schema dslVersion minSuiteVersion metadata validationPolicy axisGrids gridModelings structures connections assemblyGroups")
    nodes={}
    for node in source["structures"]:
        ident=node.get("id")
        if not ident or ident in nodes:raise ValueError("invalid source node id")
        nodes[ident]=node
    contacts=set()
    for pair in recipe.get("contacts",[]):
        if not isinstance(pair,list) or len(pair)!=2 or pair[0]==pair[1] or any(x not in nodes for x in pair) or tuple(sorted(pair)) in contacts:raise ValueError("invalid or duplicate declared contact")
        contacts.add(tuple(sorted(pair)))
    slots=set()
    for b in bindings:
        _keys(b,"nodeId target parameter constant terms")
        ident=b.get("nodeId");target=b.get("target")
        key=(ident,target)
        if ident not in nodes or key in slots:raise ValueError("unknown or duplicate target")
        slots.add(key);node=nodes[ident]
        if target in ("originX","originY","originZ"):container=node["placement"]["origin"];slot="XYZ".index(target[-1])
        elif target in ("span","length","height","plateThicknessMm","bayCount"):container=node["geometry"];slot=target
        elif target in ("columnSection","beamSection","braceSection"):container=node["sections"];slot=target
        else:raise ValueError("unsupported target")
        if target.endswith("Section"):
            p=b.get("parameter")
            if p not in defs or defs[p]["type"]!="section" or "terms" in b or b.get("constant",0)!=0 or not isinstance(container[slot],str):raise ValueError("section target requires section parameter")
            container[slot]=values[p]
        else:
            if b.get("parameter") or not finite(container[slot]):raise ValueError("numeric target requires terms")
            n=evaluate(b)
            if target=="bayCount" and n!=math.trunc(n):raise ValueError("bayCount must be integer")
            container[slot]=n
    if "parameterization" in source.get("metadata",{}):raise ValueError("source is not an immutable drawing baseline")
    source.setdefault("metadata",{})["parameterization"]={"sourceSha256":recipe["sourceSha256"],"values":values,"status":"DerivedGeometryOnly"}
    return source

def materialize(source,overrides=None):
    source=Path(source)
    return resolve(source.read_text(encoding="utf-8"),sidecar_path(source).read_text(encoding="utf-8"),overrides)
