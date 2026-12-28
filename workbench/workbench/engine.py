# SPDX-License-Identifier: GPL-3.0-only
"""Independent Python API for the SteelStructureSuite workbench (no DSL or CLI)."""
from .geometry import *
from . import native_builders as nb, native_zone as nz, native_segments as nsgen, native_extended as ext, native_pipe_support as nps
from types import SimpleNamespace
import json, math
from itertools import combinations
from bisect import bisect_left
from manifold3d import MIN_RELATIVE_PRECISION

@lru_cache(maxsize=1)
def catalog():
    return {entry["key"]:entry for entry in json.loads((ROOT/"catalog.json").read_text(encoding="utf-8"))}

# Native dispatch arguments, corresponding to BuildDetailedParts.
CORE={
"PortalFrame":(nb.BuildPortalFrameParts,"c b s h"),
"BracedFrame":(nb.BuildBracedFrameParts,"c b r s h u"),
"DoubleTierFrame":(nb.BuildDoubleTierFrameParts,"c b r s h u"),
"MultiBaySpaceFrame":(nb.BuildMultiBaySpaceFrameParts,"c b r s l h u"),
"CantileverBracket":(nb.BuildCantileverBracketParts,"c b r s h u"),
"SpacePlatform":(nb.BuildSpacePlatformParts,"c b r s l h u"),
"CantileverWalkway":(nb.BuildCantileverWalkwayParts,"c b r s l h u"),
"RoofTruss":(nb.BuildRoofTrussParts,"c b r s h u"),
"PipeBridgeTruss":(nb.BuildPipeBridgeTrussParts,"c b r s l h u"),
"SpiralStair":(nb.BuildSpiralStairParts,"c b s l h rawu sc sm sd st sl sa sat"),
"StraightStair":(nb.BuildStraightStairParts,"c b r s l h u"),
"HandrailGuardrail":(nb.BuildHandrailGuardrailParts,"c b r s h u skip"),
"SafetyCagedLadder":(nb.BuildSafetyCagedLadderParts,"c b r s l h u"),
"TowerCircularPlatform":(nb.BuildTowerCircularPlatformParts,"c b r s l h u"),
"TankRoofHandrail":(nb.BuildTankRoofHandrailParts,"c b s h u skip"),
"SubstationGantryFrame":(nb.BuildSubstationGantryFrameParts,"c b r s l h u"),
"CableTrenchSupport":(nb.BuildCableTrenchSupportParts,"c b r s l h u n2"),
"CrossBracingFrame":(nb.BuildCrossBracingFrameParts,"c b r s l h u"),
"SubstationLightningMast":(nb.BuildSubstationLightningMastParts,"c b r s h u n4"),
"SubstationEquipmentSupport":(nb.BuildSubstationEquipmentSupportParts,"c b r s l h u"),
"SubstationBusbarBridge":(nb.BuildSubstationBusbarBridgeParts,"c b r s l h u n2"),
"SubstationTransformerFirewallFrame":(nb.BuildSubstationTransformerFirewallFrameParts,"c b r s l h u n2"),
"SubstationGISPlatform":(nb.BuildSubstationGISPlatformParts,"c b r s l h u n2"),
"SubstationTransformerGantry":(nb.BuildSubstationTransformerGantryParts,"c b r s l h u n4"),
"SubstationCapacitorRack":(nb.BuildSubstationCapacitorRackParts,"c b r s l h u n2"),
"SubstationCableBridge":(nb.BuildSubstationCableBridgeParts,"c b r s l h u n1"),
"GableEndWindColumnFrame":(nb.BuildGableEndWindColumnFrameParts,"c b r s h u n2"),
"MezzanineCompositeFrame":(nb.BuildMezzanineCompositeFrameParts,"c b r s l h n2"),
"CrossoverStairBridge":(nb.BuildCrossoverStairBridgeParts,"c b r s l h u"),
"CantileverInspectionPlatform":(nb.BuildCantileverInspectionPlatformParts,"c b r s l h u"),
"HeatExchangerRackFrame":(nb.BuildHeatExchangerRackFrameParts,"c b r s l h u n2"),
"FlareStackGuyedTower":(nb.BuildFlareStackGuyedTowerParts,"c b r s h u n5"),
"ConveyorGalleryTruss":(nb.BuildConveyorGalleryTrussParts,"c b r s l h u n4"),
"SpaceBarrelVaultTruss":(nb.BuildSpaceBarrelVaultTrussParts,"c b r s l h u n4"),
"PortalHallAssembly":(nz.BuildPortalHallAssembly,"c b r s l h u n2"),
"CanopyAssembly":(nz.BuildCanopyAssembly,"c b r s l h u n2"),
"ColumnRowAssembly":(nz.BuildColumnRowAssembly,"c b r s l h u n2"),
"SubstationSwitchyardAssembly":(nz.BuildSubstationSwitchyardAssembly,"c b r s l h u n1"),
"VesselSupport":(nb.BuildVesselSupportParts,"c b r s l h sub"),
"VerticalVesselSkirt":(nb.BuildVerticalVesselSkirtParts,"c b r s l h sub n8"),
"PipeShoeSupport":(nb.BuildPipeShoeSupportParts,"c b r s l h sub"),
"CraneRunwayGirder":(nb.BuildCraneRunwayGirderParts,"c b r s l h sub"),
"PlatformAssembly":(nz.BuildPlatformAssembly,"c b r s l h sub n2 zbx zby"),
"StairAssembly":(nz.BuildStairAssembly,"c r p s l h sub n0 layout turn gap"),
"WalkwayBridgeAssembly":(nz.BuildWalkwayBridgeAssembly,"c b r s l h sub n2 zbx zby"),
"EquipmentFrameAssembly":(nz.BuildEquipmentFrameAssembly,"c b r s l h sub n2 zbx zby"),
"IndustrialCorridorAssembly":(nz.BuildIndustrialCorridorAssembly,"c b r s l h sub n2 zbx"),
}
PIPE_SUPPORT={"PipeCantileverSupport","PipeTriangularSupport","PipeLFrameSupport","PipeTFrameSupport","PipePortalSupport","PipeSingleRodHanger","PipeDoubleRodHanger","PipeTrunnionSupport","PipeAdjustableSupport","PipeSpringHanger","PipeConstantSpringHanger","PipeGuideStopSupport","PipeAnchorFixedSupport","PipeSlidingPtfeShoe","PipeRiserClampSupport","PipeSwayBraceSnubber"}
PIPE_SUPPORT_FIELDS=["Span","Length","Height","SubHeight","ColumnSection","BeamSection","BraceSection","SupportRoot","SupportInverted","PipeClamp","PipeNominalDia","PipeCount","PipeSpacing","PipeSpecsText","PipeSpacingsText"]

def MultiSpan(parts,c,b,r,s,h,n):
    # Uniform native bay layout; same formulas and components as BuildMultiSpanPortalFrameParts.
    n=max(2,min(6,n));xs=np.linspace(0,s,n+1)
    z=h-b.H/2;top=max(200,h-b.H+2);half=c.H/2
    for i,x in enumerate(xs):
        AddMember(parts,"边立柱" if i in (0,n) else "中立柱",c,P(x,0,20),P(x,0,top))
        AddColumnBaseWithStiffeners(parts,P(x,0,0),c,20,110,"柱脚底板")
    AddMember(parts,"连续主梁",b,P(-half,0,z),P(s+half,0,z))
    for i,x in enumerate(xs):
        knee=min(s/n*.18,h*.22)
        for sign in ([-1] if i==n else [1] if i==0 else [1,-1]):
            AddMemberExtended(parts,"梁柱隅撑",r,P(x,0,h-knee),P(x+sign*knee,0,z),JointOverlapMm)

def PipeRack(parts,c,b,r,s,l,h,u,n,tier_count,brace_mode):
    # Native uniform bay path and tier resolution, without DSL or custom overrides.
    s=max(s,400);n=max(2,min(30,n));xs=np.linspace(0,l,n+1);h=max(h,2400)
    if tier_count:
        t=max(2,min(6,tier_count));gap=h/t
        if gap<1200-1e-6:raise ValueError("管廊手动层数令层高不足 1200mm")
    else:
        gap=u if 800<u<h*.75 else h*.42
        t=max(2,min(4,math.floor((h-1200+1e-6)/gap)+1))
    zs=[h-i*gap-b.H/2 for i in range(t) if h-i*gap>=1200-1e-6]
    top=max(500,h-b.H+2);halfH=c.H/2;halfB=c.B/2
    for x in xs:
        for y in (0,s):
            AddMember(parts,"管廊立柱",c,P(x,y,22),P(x,y,top),P.YAxis)
            AddColumnBaseWithStiffeners(parts,P(x,y,0),c,22,120,"柱脚底板",P.YAxis)
    for i,z in enumerate(zs):
        for x in xs:AddMember(parts,f"第{i+1}层横梁",b,P(x,-halfH,z),P(x,s+halfH,z))
        for x0,x1 in zip(xs[:-1]+halfB-2,xs[1:]-halfB+2):
            if x1>x0+40:
                for y in (0,s):AddMember(parts,f"第{i+1}层纵梁",b,P(x0,y,z),P(x1,y,z))
    if brace_mode=="None":return
    z0=150;z1=max(z0+500,top-100)
    for i in (0,n-1):
        for y in ((0,) if brace_mode=="OneSide" else (0,s)):
            AddMember(parts,"柱间支撑",r,P(xs[i],y,z0),P(xs[i+1],y,z1))
            AddMember(parts,"柱间支撑",r,P(xs[i+1],y,z0),P(xs[i],y,z1))

def SteelColumn(parts,c,h):AddMember(parts,"型钢立柱",c,P.Origin,P(0,0,h))
def LinearMember(parts,c,s,delta):AddMember(parts,"主型钢杆件",c,P.Origin,P(max(s,50),0,delta))
def SteelPlate(parts,s,l,t):
    if min(s,l)<10 or t<2:raise ValueError("钢板尺寸小于原生几何最小值")
    add(parts,"钢板",f"PL{t:g}x{l:g}x{s:g}",box(P.Origin,s,l,t),P.Origin,P(0,0,t),"plate")

MANUAL={
"MultiSpanPortalFrame":(MultiSpan,"c b r s h n2"),
"PipeRackAssembly":(PipeRack,"c b r s l h u n2 tiers brace_mode"),
"SteelColumn":(SteelColumn,"c h"),
"ArcSteelMember":(nb.BuildArcLocal,"c s rawu"),
"SpiralSteelMember":(nb.BuildSpiralLocal,"c s l rawu"),
"LinearSteelMember":(LinearMember,"c s endz"),
"SteelPlate":(SteelPlate,"s l plate"),
}
# A model is supported only when its default and altered parameter regression actually pass.
# This is populated from tested implementations, not from the existence of a catalogue name.
EXTENDED=json.loads((ROOT/"extended-presets.json").read_text())
DISABLED=set()
def list_types():
    return [dict(key=k,name=e["name"],category=e["category"],supported= is_supported(k),standard=e["standard"]) for k,e in catalog().items()]
def is_supported(k):return k not in DISABLED and (k in CORE or k in MANUAL or k in PIPE_SUPPORT or k=="PipeCryogenicInsulatedSupport" or k in nb.ROUND3 or k in nsgen.SEGMENTS or k in EXTENDED)
def section_names():return sorted(s.Name for s in sections().values())

fields={"sc":"SpiralStepCount","sm":"SpiralTreadMode","sd":"SpiralTreadDepth","st":"SpiralTreadThickness","sl":"SpiralTreadLipHeight","sa":"SpiralAngleLeg","sat":"SpiralAngleThickness","c":"ColumnSection","b":"BeamSection","r":"BraceSection","s":"Span","l":"Length","h":"Height","u":"SubHeight","rawu":"SubHeight","n1":"BayCount","n2":"BayCount","n4":"BayCount","n5":"BayCount","n8":"BayCount","n0":"BayCount","skip":"SkipStartPost","tiers":"RackTierCount","brace_mode":"RackBraceMode","endz":"EndPointOffsetZ","plate":"PlateThickness","sub":"SubHeight","layout":"StairLayout","turn":"StairTurnLeft","gap":"StairWellGap","zbx":"ZoneBaysXText","zby":"ZoneBaysYText"}
extras={"SpiralStepCount":0,"SpiralTreadMode":"FoldedPlate","SpiralTreadDepth":280.0,"SpiralTreadThickness":4.0,"SpiralTreadLipHeight":40.0,"SpiralAngleLeg":50.0,"SpiralAngleThickness":5.0,"SkipStartPost":False,"RackTierCount":0,"RackBraceMode":"Both","EndPointOffsetZ":0.,"PlateThickness":12.,"SupportRoot":"WallExpansionPlate","SupportInverted":False,"PipeClamp":"UBolt","PipeNominalDia":100.0,"PipeCount":1,"PipeSpacing":0.0,"PipeSpecsText":"","PipeSpacingsText":"","StairLayout":"SingleFlight","StairTurnLeft":False,"StairWellGap":0.0,"ZoneBaysXText":"","ZoneBaysYText":""}
def defaults(k):
    e=catalog()[k];p=e["params"]
    if k in EXTENDED:return dict(EXTENDED[k])
    if k in PIPE_SUPPORT:ks=PIPE_SUPPORT_FIELDS
    elif k in CORE or k in MANUAL:
        _,args=(CORE if k in CORE else MANUAL)[k]
        ks=list(dict.fromkeys(fields[x] for x in args.split() if x in fields))
    elif k in nb.ROUND3 or k in nsgen.SEGMENTS:ks=["Span","Length","Height","SubHeight","BayCount","ColumnSection","BeamSection","BraceSection"]
    elif k=="PipeCryogenicInsulatedSupport":ks=["Span","Length","Height","SubHeight","PlateThickness","ColumnSection","BeamSection","BraceSection","PipeNominalDia"]
    else:ks=["Span","Length","Height","SubHeight","BayCount","ColumnSection","BeamSection","BraceSection"]
    return {fld:p.get(fld,extras.get(fld)) for fld in ks}

def build(key,params=None):
    if key not in catalog():raise KeyError(f"未知原生构件 {key}")
    if not is_supported(key):raise NotImplementedError(f"{key} 尚未完成 Manifold 复刻，不使用近似物替代")
    p=defaults(key)
    for k,v in (params or {}).items():
        if k not in p:raise ValueError(f"参数未支持：{k}")
        p[k]=v
    if key in EXTENDED:
        for name,value in p.items():
            initial=EXTENDED[key][name]
            if isinstance(initial,bool):
                if not isinstance(value,bool):raise ValueError(f"{name} 必须是布尔值")
            elif isinstance(initial,(int,float)):
                if not isinstance(value,(int,float)) or isinstance(value,bool) or not math.isfinite(value) or value<0 or value>1e6:raise ValueError(f"{name} 参数范围非法")
                if (name.endswith("Count") or name.startswith("GridCount")) and not isinstance(value,int):raise ValueError(f"{name} 必须是整数")
        parts=[];getattr(ext,"Build"+key)(parts,SimpleNamespace(**p))
        if not parts:raise ValueError("未生成实体")
        return Model(key,p,parts,["此类型直接复刻原生扩展实体建模入口；工程复核与 CAD 真机测试独立执行。"])
    # Reject invalid inputs instead of silently guessing replacements.
    dims={"Span","Length","Height","SubHeight","PlateThickness"}
    for k,v in p.items():
        if k in dims and (not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or not 0<v<=1e6):raise ValueError(f"{k} 必须为有效正尺寸")
        if k in ("BayCount","RackTierCount") and (not isinstance(v,int) or isinstance(v,bool) or not 0<=v<=100):raise ValueError(f"{k} 必须为 0..100 的整数")
        if k.endswith("Section"):section(v)
        if k=="RackBraceMode" and v not in ("None","Both","OneSide","EndBayOnly"):raise ValueError("RackBraceMode无效")
        if k=="EndPointOffsetZ" and (not isinstance(v,(int,float)) or not math.isfinite(v)):raise ValueError("端点标高无效")
        if k=="SupportRoot" and v not in ("WeldedToSteel","WallExpansionPlate","WallChemicalPlate","GroundAnchorPlate","EmbeddedPlate"):raise ValueError("SupportRoot无效")
        if k=="PipeClamp" and v not in ("None","UBolt","DoubleBoltClamp","GuideStop"):raise ValueError("PipeClamp无效")
        if k=="StairLayout" and v not in ("SingleFlight","DoubleFlightParallel","DoubleFlightLTurn","SingleFlightMidLanding"):raise ValueError("StairLayout无效")
        if k=="PipeNominalDia" and (not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or not 15<v<=2000):raise ValueError("PipeNominalDia必须为15~2000")
        if k=="PipeCount" and (not isinstance(v,int) or isinstance(v,bool) or not 1<=v<=12):raise ValueError("PipeCount必须为1~12整数")
        if k in ("SupportInverted","StairTurnLeft") and not isinstance(v,bool):raise ValueError(f"{k}必须为布尔值")
        if k=="StairWellGap" and (not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or v<0 or v>1200):raise ValueError("StairWellGap无效")
        if k in ("PipeSpecsText","PipeSpacingsText","ZoneBaysXText","ZoneBaysYText") and not isinstance(v,str):raise ValueError(f"{k}必须为字符串")
    parts=[];warn=[]
    full=dict(catalog()[key]["params"]);full.update(extras);full.update(p);full["StructureType"]=key
    ns=SimpleNamespace(**full)
    # Same local-coordinate limits as native BuildDetailedParts.
    s=max(float(full["Span"]),50. if key=="LinearSteelMember" else 250.);l=max(float(full["Length"]),200.);h=max(float(full["Height"]),250.);u=max(float(full["SubHeight"]),80.)
    if key=="SteelColumn" and full.get("BaseType","None")=="None":
        if not 1<=float(full["Height"])<=1e6:raise ValueError("无柱脚竖向型钢高度必须为1~1000000 mm，禁止自动放大")
        h=float(full["Height"])
    if key=="SteelPlate":s,l=float(full["Span"]),float(full["Length"])
    if key=="SpiralStair":s,l,h=float(full["Span"]),float(full["Length"]),float(full["Height"])
    args={"sc":full["SpiralStepCount"],"sm":full["SpiralTreadMode"],"sd":full["SpiralTreadDepth"],"st":full["SpiralTreadThickness"],"sl":full["SpiralTreadLipHeight"],"sa":full["SpiralAngleLeg"],"sat":full["SpiralAngleThickness"],"s":s,"l":l,"h":h,"u":u,"sub":full["SubHeight"],"rawu":full["SubHeight"],"n0":max(0,int(full["BayCount"])),"n1":max(1,full["BayCount"]),"n2":max(2,full["BayCount"]),"n4":max(4,full["BayCount"]),"n5":max(5,full["BayCount"]),"n8":max(8,int(full["BayCount"])),"skip":full["SkipStartPost"],"tiers":full["RackTierCount"],"brace_mode":full["RackBraceMode"],"endz":full["EndPointOffsetZ"],"plate":full["PlateThickness"],"layout":full["StairLayout"],"turn":bool(full["StairTurnLeft"]),"gap":float(full["StairWellGap"]),"zbx":full["ZoneBaysXText"],"zby":full["ZoneBaysYText"],"p":section("P42x3.5")}
    if key in PIPE_SUPPORT:
        nps.BuildPipeSupportParts(parts,section(full["ColumnSection"]),section(full["BeamSection"]),section(full["BraceSection"]),ns)
    elif key=="PipeCryogenicInsulatedSupport":
        from .native_cryogenic import build_cryogenic
        cm=build_cryogenic(key,{"PipeNominalDia":full.get("PipeNominalDia",100.0),"SubHeight":full["SubHeight"],"Length":full["Length"],"Span":full["Span"],"Height":full["Height"],"PlateThickness":full["PlateThickness"]})
        parts.extend(cm.parts)
    else:
        used=(CORE if key in CORE else MANUAL).get(key)
        if used:
            f,alist=used;alist=alist.split()
            for name,v in (("c","ColumnSection"),("b","BeamSection"),("r","BraceSection")):
                if name in alist:args[name]=section(full[v])
            f(parts,*(args[a] for a in alist))
        elif key in nsgen.SEGMENTS:
            nsgen.BuildSegmentParts(parts,ns,section(full["ColumnSection"]),section(full["BeamSection"]),section(full["BraceSection"]),s,l,h,full["BayCount"])
            if key in ("CoalBunkerSteelHopper","SphericalTankLegSupport","GratingPlateLayout","SlabSpiralStair"):
                warn.append("源构件使用杆件分段表达，未包含完整板壳/格栅/踏步实体；需 CAD 原生修复与验证。")
        else:
            nb.ROUND3[key](parts,ns,section(full["ColumnSection"]),section(full["BeamSection"]),section(full["BraceSection"]),s,l,h,u)
    if not parts:raise ValueError("构件未生成任何实体")
    if key not in ("HandrailGuardrail","TankRoofHandrail","SpiralStair"):apply_joint_trims(parts,warn)
    if key=="SpiralStair":
        warn.append("盘梯踏步由高度与外弧步距计算或手动指定；工程合规、承载、净空及踏步装配独立复核。")
    if key=="CantileverWalkway":
        dz=max(0,h-min(l*.65,max(h*.4,450.)))
        for part in parts:
            part.solid=part.solid.translate((0,0,-dz))
            if part.start is not None:part.start=(part.start[0],part.start[1],part.start[2]-dz)
            if part.end is not None:part.end=(part.end[0],part.end[1],part.end[2]-dz)
    if any(part.kind=="sweep" for part in parts):warn.append("曲线使用三角网格离散扫掠，需原生 CAD 校验曲面和端部。")
    # Preserve native independent solids; never merge everything into one opaque object.
    return Model(key,p,parts,warn)

def _sweep_order(boxes, preserve_x_order=False):
    """Choose the spatial axis with fewest projected interval candidates.

    Input is already sorted on X. Count projected pairs in O(n log n) without
    constructing them. An explicit validation budget keeps the historical X
    order so the same subset receives exact Boolean tests. Ties prefer X/Y/Z.
    """
    n=len(boxes)
    if preserve_x_order or n<64:
        return range(n),0
    best=None
    for axis in range(3):
        order=range(n) if axis==0 else sorted(range(n),key=lambda i:boxes[i][1][axis])
        starts=[boxes[i][1][axis] for i in order]
        candidates=sum(bisect_left(starts,boxes[i][1][axis+3],lo=k+1)-k-1
                       for k,i in enumerate(order))
        if best is None or candidates<best[0]:
            best=(candidates,order,axis)
            if candidates==0:break
    return best[1],best[2]

def _positive_aabb_pairs(boxes, preserve_x_order=False, overlap_tol=0.0):
    # A thin overlap on a large face can exceed the allowed *volume*. Only a
    # nonpositive extent or provable bounding intersection volume strictly
    # below the requested threshold permits a skip. Keep a floating-point
    # safety margin at the threshold and check all borderline cases exactly.
    order,axis=_sweep_order(boxes,preserve_x_order)
    n=len(order);end_axis=axis+3
    for k,i in enumerate(order):
        a=boxes[i][1]
        for l in range(k+1,n):
            j=order[l];b=boxes[j][1]
            if b[axis]>=a[end_axis]:break
            dx=min(a[3],b[3])-max(a[0],b[0]);dy=min(a[4],b[4])-max(a[1],b[1]);dz=min(a[5],b[5])-max(a[2],b[2])
            if min(dx,dy,dz)<=0:continue
            if overlap_tol>0 and dx*dy*dz < overlap_tol*(1-1e-12):continue
            # Exact evaluation and reports keep each pair in legacy X order.
            yield (i,j) if i<j else (j,i)

def _intersection_signed_volume(inter):
    if inter.status()!=Error.NoError:raise ValueError(str(inter.status()))
    value=0. if inter.is_empty() else float(inter.volume())
    if not math.isfinite(value):raise ValueError("nonfinite intersection volume")
    return value

def _intersection_root_obb_upper_bound(inter,world_scale):
    # Mesh coordinates are not a volume estimate. Every actual vertex of
    # every disconnected output component is enclosed in a padded orthogonal
    # box; sum of box volumes is an upper bound, with no signed cancellation.
    if inter.is_empty():return 0.
    roots=inter.decompose()
    if not roots:raise ValueError("nonempty intersection has no roots")
    bound=0.
    for comp in roots:
        if comp.status()!=Error.NoError:raise ValueError("intersection component failed")
        vertices=np.asarray(comp.to_mesh64().vert_properties,dtype=np.float64)[:,:3]
        if vertices.shape[0]<3 or not np.all(np.isfinite(vertices)):
            raise ValueError("invalid actual intersection vertices")
        centered=vertices-vertices.mean(axis=0)
        _,_,axes=np.linalg.svd(centered,full_matrices=False)
        determinant=abs(np.linalg.det(axes))
        if axes.shape!=(3,3) or np.max(abs(axes@axes.T-np.eye(3)))>1e-10 or abs(determinant-1)>1e-10:
            raise ValueError("invalid orthogonal intersection bound")
        projected=centered@axes.T
        # Roundoff protection includes original absolute world-coordinate
        # magnitude, not just the smaller translated extent.
        scale=max(1.,world_scale,float(np.max(abs(vertices))))
        pad=128*np.finfo(float).eps*scale
        widths=np.ptp(projected,axis=0)+2*pad
        box=float(np.prod(widths))/determinant
        if not math.isfinite(box) or box<0:raise ValueError("invalid intersection bound")
        bound+=box
    return bound

def _retry_tiny_negative_intersection(a,b,pa,pb,signed_value,threshold):
    # Trigger only for a genuine NoError first result, negative by trivial
    # floating-point error. Never convert a general negative to positive.
    if not math.isfinite(signed_value) or signed_value>=0:
        raise ValueError("expected a finite negative signed volume")
    scale=max(1.,max(abs(float(x)) for x in (*pa,*pb)))
    local_scale=max(1.,max(float(pa[k+3]-pa[k]) for k in range(3)),max(float(pb[k+3]-pb[k]) for k in range(3)))
    err=min(1e-6,64*np.finfo(float).eps*scale*local_scale*local_scale)
    if -signed_value>err or -signed_value>=1e-6:
        raise ValueError("negative intersection exceeds bounded roundoff")
    maxv=0.
    x=b.with_precision(MIN_RELATIVE_PRECISION)^a.with_precision(MIN_RELATIVE_PRECISION)
    reverse=_intersection_signed_volume(x)
    # A real positive overlap always takes precedence over degeneracy.
    if reverse>threshold:return reverse,None
    if reverse<0 or reverse>=1e-6:raise ValueError("negative intersection not independently confirmed")
    p=np.asarray(pa);q=np.asarray(pb)
    mid=(np.maximum(p[:3],q[:3])+np.minimum(p[3:],q[3:]))/2
    aa=a.translate(tuple(-mid)).with_precision(MIN_RELATIVE_PRECISION)
    bb=b.translate(tuple(-mid)).with_precision(MIN_RELATIVE_PRECISION)
    retries=[];bounds=[]
    for first,second in ((aa,bb),(bb,aa)):
        inter=first^second
        value=_intersection_signed_volume(inter)
        if value>threshold:return value,None
        if value<0 and -value>err:raise ValueError("local negative intersection exceeds bounded roundoff")
        bound=_intersection_root_obb_upper_bound(inter,scale)
        if not bound<1e-6 or value>bound+err:raise ValueError("local intersection cannot be certified as degenerate")
        retries.append(value);bounds.append(bound)
    if reverse>max(bounds)+err:raise ValueError("intersection retries inconsistent")
    maxv=max(reverse,*retries,0.)
    return maxv,{"initial_signed_mm3":signed_value,"reverse_signed_mm3":reverse,"local_signed_mm3":retries,"local_root_obb_upper_bounds_mm3":bounds,
                 "roundoff_limit_mm3":err,"scope":"same exact source solids, world reverse + shared translation, both finest-precision intersections; each actual output root enclosed by padded orthogonal vertex box"}

def inspect_model(model,max_pairs=None,overlap_tol=1.0,progress=None):
    # AABB broad phase followed by exact Manifold intersection of candidates.
    if not math.isfinite(overlap_tol) or overlap_tol<0:raise ValueError("干涉体积阈值必须为有限非负数")
    records=[];issues=[];boxes=[]
    for i,p in enumerate(model.parts):
        if progress and (i%16==0 or i+1==len(model.parts)):progress("实体完整性",i+1,len(model.parts))
        try:
            checked(p.solid,p.id)
            bb=tuple(p.solid.bounding_box());v=float(p.solid.volume())
            if not all(math.isfinite(x) for x in bb) or any(bb[j+3]<=bb[j] for j in range(3)):raise ValueError("无效实体边界")
            roots=len(p.solid.decompose())
            if roots!=1:
                # Double profiles may legitimately have two root solids.
                expected=2 if p.section.casefold() in sections() and section(p.section).Shape in ("DoubleAngle","DoubleChannel") and section(p.section).Gap>0 else 1
                if roots!=expected:issues.append({"severity":"review","part":p.id,"message":f"连通实体数 {roots}，期望 {expected}"})
            records.append({"id":p.id,"role":p.role,"section":p.section,"volume_mm3":v,"bounds_mm":list(bb),"triangles":p.solid.num_tri(),"shells":roots,"valid":True})
            boxes.append((p,bb))
        except Exception as exc:
            records.append({"id":p.id,"role":p.role,"section":p.section,"valid":False,"error":str(exc)})
            issues.append({"severity":"error","part":p.id,"message":str(exc)})
    broad=0;tested=0;unverified=0
    # Choose a sparse spatial direction, but preserve the historical selection
    # order when max_pairs is set. No suffix-list copies; no NumPy allocation
    # per pair. Only report records are sorted, not all (potentially O(n²))
    # candidates, so the usual sparse model does not need a large pair buffer.
    boxes.sort(key=lambda z:z[1][0])
    collision_records=[];intersection_errors=[];numerical_retries=[]
    for i,j in _positive_aabb_pairs(boxes,max_pairs is not None,overlap_tol):
        p,pa=boxes[i];q,pb=boxes[j];broad+=1
        if max_pairs is not None and tested>=max_pairs:unverified+=1;continue
        tested+=1
        if progress and tested%32==1:progress("真实干涉求交",tested,0)
        try:
            # Manifold's float-relative default can silently treat ultra-thin
            # intersections as coplanar. Use the finest supported relative
            # precision for the Boolean only; original source geometry is intact.
            ps=p.solid;qs=q.solid
            inter=ps.with_precision(MIN_RELATIVE_PRECISION)^qs.with_precision(MIN_RELATIVE_PRECISION)
            volume=_intersection_signed_volume(inter)
            if volume<0:
                volume,retry=_retry_tiny_negative_intersection(ps,qs,pa,pb,volume,overlap_tol)
                if retry is not None:numerical_retries.append((i,j,dict(part_a=p.id,part_b=q.id,**retry)))
            if volume>overlap_tol:
                fraction=volume/min(ps.volume(),qs.volume())
                # Report every positive-volume intersection, including native joint embed.
                # Minor contact may be intentional; never discard it automatically.
                collision_records.append((i,j,{"part_a":p.id,"part_b":q.id,"role_a":p.role,"role_b":q.role,"intersection_mm3":volume,"smaller_volume_ratio":fraction,"classification":"review" if fraction<.1 else "high"}))
            else:
                widths=[min(pa[k+3],pb[k+3])-max(pa[k],pb[k]) for k in range(3)]
                scale=max(max(pa[k+3]-pa[k],pb[k+3]-pb[k]) for k in range(3))
                if min(widths)<=scale*MIN_RELATIVE_PRECISION and math.prod(widths)>overlap_tol:
                    unverified+=1
                    intersection_errors.append((i,j,{"severity":"error","part":p.id,"other":q.id,"message":"实际重叠上界超阈值，但最精内核分辨率无法排除；结果未知"}))
        except Exception as exc:
            unverified+=1
            intersection_errors.append((i,j,{"severity":"error","part":p.id,"other":q.id,"message":f"求交失败: {exc}"}))
    collisions=[r for _,_,r in sorted(collision_records,key=lambda x:x[:2])]
    issues.extend(r for _,_,r in sorted(intersection_errors,key=lambda x:x[:2]))
    if unverified:issues.append({"severity":"review","message":f"{unverified} 对候选未验证，不能判定无干涉"})
    warnings=list(model.warnings)
    status="error" if any(i["severity"]=="error" for i in issues) else "review" if issues or collisions or warnings else "pass"
    bounds=None
    if boxes:bounds=[min(b[i] for _,b in boxes) for i in range(3)]+[max(b[i] for _,b in boxes) for i in range(3,6)]
    return {"key":model.key,"status":status,"dsl_validation":getattr(model,"dsl_validation",None),"parts":records,"part_count":len(records),"valid_count":sum(p["valid"] for p in records),"bounds_mm":bounds,"total_part_volume_mm3":sum(p.get("volume_mm3",0) for p in records),"triangles":sum(p.get("triangles",0) for p in records),"broad_phase_pairs":broad,"intersection_tested":tested,"unverified_pairs":unverified,"interferences":collisions,"interference_count":len(collisions),"numerical_retries":[r for _,_,r in sorted(numerical_retries,key=lambda x:x[:2])],"issues":issues,"warnings":warnings,"scope":"Manifold 分件网格验证；正体积接触需工程复核；非承载力与 ACIS 真机合格证明"}

def export_glb(model,path):
    # Optional GLB without heavyweight third-party geometry/export dependencies.
    import struct
    blob=bytearray();views=[];access=[];meshes=[];nodes=[];materials=[]
    for p in model.parts:
        m=p.solid.to_mesh64();v=np.asarray(m.vert_properties[:,:3],dtype='<f4');f=np.asarray(m.tri_verts,dtype='<u4').ravel()
        # GLTF convention metres, Y up. Geometry remains in mm and Z-up internally.
        v=v[:,[0,2,1]].copy();v[:,2]*=-1;v/=1000.
        ix=[]
        for a,ctype,kind,target in ((v,5126,"VEC3",34962),(f,5125,"SCALAR",34963)):
            while len(blob)%4:blob.append(0)
            off=len(blob);raw=a.tobytes();blob+=raw
            views.append(dict(buffer=0,byteOffset=off,byteLength=len(raw),target=target))
            x=dict(bufferView=len(views)-1,componentType=ctype,count=len(a),type=kind)
            if kind=="VEC3":x.update(min=a.min(0).tolist(),max=a.max(0).tolist())
            access.append(x);ix.append(len(access)-1)
        materials.append(dict(name=p.role,pbrMetallicRoughness=dict(baseColorFactor=[*p.color,1],metallicFactor=.1,roughnessFactor=.65),doubleSided=True))
        meshes.append(dict(name=p.id,primitives=[dict(attributes={"POSITION":ix[0]},indices=ix[1],material=len(materials)-1)]))
        nodes.append(dict(name=p.id+" "+p.role,mesh=len(meshes)-1,extras={"section":p.section}))
    doc=dict(asset={"version":"2.0","generator":"SteelStructureSuite Manifold workbench"},scene=0,scenes=[dict(nodes=list(range(len(nodes))))],nodes=nodes,meshes=meshes,materials=materials,accessors=access,bufferViews=views,buffers=[dict(byteLength=len(blob))])
    j=json.dumps(doc,separators=(",",":"),ensure_ascii=False).encode("utf8")
    j+=b" "*((-len(j))%4);blob+=b"\0"*((-len(blob))%4)
    with open(path,"wb") as f:f.write(struct.pack("<4sII",b"glTF",2,12+8+len(j)+8+len(blob)));f.write(struct.pack("<I4s",len(j),b"JSON"));f.write(j);f.write(struct.pack("<I4s",len(blob),b"BIN\0"));f.write(blob)

def inspect_expected_connections(model, expected, tolerance_mm=0.05,progress=None):
    """Check declared assembly pairs using real surface distances, not overlap.
    Expected node identifiers are explicit; proximity never invents a joint.
    An AABB separation scan additionally detects completely isolated parts.
    """
    if not math.isfinite(tolerance_mm) or not 0 < tolerance_mm <= 10:
        raise ValueError("连接距离容差必须为 0..10 mm")
    by_id={}
    for part in model.parts:
        key=part.id.split("/",1)[0]
        by_id.setdefault(key,[]).append(part)
    pairs=[];seen=set()
    for i,pair in enumerate(expected):
        if progress and (i%16==0 or i+1==len(expected)):progress("真实接口间距",i+1,len(expected))
        if not isinstance(pair,(list,tuple)) or len(pair)!=2 or any(not isinstance(k,str) for k in pair):
            raise ValueError("连接必须包含两个明确构件 ID")
        a,b=pair
        if a==b or a not in by_id or b not in by_id or tuple(sorted(pair)) in seen:
            raise ValueError("连接身份无效、重复或缺失")
        seen.add(tuple(sorted(pair)))
        # Search radius is intentionally bounded; equality is a lower bound.
        search=max(1.,tolerance_mm*2)
        val=min(p.solid.min_gap(q.solid,search) for p in by_id[a] for q in by_id[b])
        if not math.isfinite(val) or val<0:raise ValueError("接口距离结果无效")
        pairs.append({"a":a,"b":b,"gap_or_lower_bound_mm":float(val),"search_mm":search,
                      "touching_within_tolerance":val<=tolerance_mm})
    boxes=np.array([p.solid.bounding_box() for p in model.parts],dtype=float)
    isolated=[]
    # Compute one row at a time so genuine large models do not allocate NxNx3.
    for i,part in enumerate(model.parts):
        if progress and (i%16==0 or i+1==len(model.parts)):progress("孤立构件检查",i+1,len(model.parts))
        d=np.maximum(np.maximum(boxes[i,:3]-boxes[:,3:],boxes[:,:3]-boxes[i,3:]),0)
        d=np.linalg.norm(d,axis=1);d[i]=np.inf
        if len(d)>1:
            nearest=int(np.argmin(d))
            if d[nearest]>tolerance_mm:
                isolated.append({"part":part.id,"nearest":model.parts[nearest].id,
                                 "gap_lower_bound_mm":float(d[nearest])})
    return {"expected_pairs":pairs,"unconnected_pairs":[p for p in pairs if not p["touching_within_tolerance"]],
            "isolated_aabb_parts":isolated,"tolerance_mm":tolerance_mm,
            "scope":"Declared interfaces only; gap/contact is not load transfer or weld/bolt engineering certification."}
