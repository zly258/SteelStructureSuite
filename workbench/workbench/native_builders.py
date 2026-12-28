# SPDX-License-Identifier: GPL-3.0-only
# Source: SteelStructureSuite native SteelStructureBuilder.cs, commit 2fe138889d40724627edac1b2882d19310ed4590.
# Derived port. Native ACIS trim/sweep semantics not claimed by this preview.
import builtins
from .geometry import *

def BuildPortalFrameParts(parts, colProf, beamProf, span, h):
    basePlateT = 20.0
    colTop = max(200.0, ((h - beamProf.H) + 2.0))
    AddMember(parts, "左立柱", colProf, P(0, 0, basePlateT), P(0, 0, colTop))
    AddMember(parts, "右立柱", colProf, P(span, 0, basePlateT), P(span, 0, colTop))
    beamZ = (h - (beamProf.H * 0.5))
    halfColH = (colProf.H * 0.5)
    AddMember(parts, "顶部主梁", beamProf, P((-halfColH), 0, beamZ), P((span + halfColH), 0, beamZ))
    AddColumnBaseWithStiffeners(parts, P(0, 0, 0), colProf, basePlateT, 110.0, "左柱脚底板")
    AddColumnBaseWithStiffeners(parts, P(span, 0, 0), colProf, basePlateT, 110.0, "右柱脚底板")
    beamBotZ = (h - beamProf.H)
    haunchX = min((span * 0.14), max(260.0, (beamProf.H * 1.35)))
    haunchZ = min((colTop * 0.25), max(220.0, (beamProf.H * 1.1)))
    if ((span > ((colProf.H * 2.0) + (haunchX * 2.2))) and (beamBotZ > (haunchZ + 200.0))):
        AddHaunchGussetXZ(parts, P((halfColH - 2.0), 0, (beamBotZ + 2.0)), 1.0, (-1.0), haunchX, haunchZ, 12.0)
        AddHaunchGussetXZ(parts, P(((span - halfColH) + 2.0), 0, (beamBotZ + 2.0)), (-1.0), (-1.0), haunchX, haunchZ, 12.0)

def BuildBracedFrameParts(parts, colProf, beamProf, braceProf, span, h, subH):
    BuildPortalFrameParts(parts, colProf, beamProf, span, h)
    midZ = min(max(subH, (h * 0.35)), (h - 300.0))
    beamZ = (h - (beamProf.H * 0.5))
    halfColH = (colProf.H * 0.5)
    AddMember(parts, "中部横梁", beamProf, P((halfColH - 2.0), 0, midZ), P(((span - halfColH) + 2.0), 0, midZ))
    midTop = P((span * 0.5), 0, beamZ)
    AddMemberExtended(parts, "左人字斜撑", braceProf, P(0, 0, midZ), midTop, JointOverlapMm)
    AddMemberExtended(parts, "右人字斜撑", braceProf, P(span, 0, midZ), midTop, JointOverlapMm)
    gussetW = max(220.0, (braceProf.H * 2.2))
    gussetH = max(160.0, (braceProf.H * 1.4))
    AddBasePlate(parts, "人字节点板", P((span * 0.5), 0, (((h - beamProf.H) - gussetH) + 10.0)), gussetW, 12.0, gussetH)

def BuildDoubleTierFrameParts(parts, colProf, beamProf, braceProf, span, h, subH):
    BuildPortalFrameParts(parts, colProf, beamProf, span, h)
    tier1Z = min(max(subH, (h * 0.45)), (h - 400.0))
    halfColH = (colProf.H * 0.5)
    AddMember(parts, "一层管廊横梁", beamProf, P((-halfColH), 0, tier1Z), P((span + halfColH), 0, tier1Z))
    knee = min((span * 0.2), 450.0)
    AddMemberExtended(parts, "左斜隅撑", braceProf, P(0, 0, (tier1Z - knee)), P(knee, 0, tier1Z), JointOverlapMm)
    AddMemberExtended(parts, "右斜隅撑", braceProf, P(span, 0, (tier1Z - knee)), P((span - knee), 0, tier1Z), JointOverlapMm)

def BuildMultiBaySpaceFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH):
    basePlateT = 20.0
    tier1Z = min(max(subH, (h * 0.5)), (h - 500.0))
    tier2Z = (h - (beamProf.H * 0.5))
    colTop = max(200.0, ((h - beamProf.H) + 2.0))
    halfColH = (colProf.H * 0.5)
    halfColB = (colProf.B * 0.5)
    cols = [P(0, 0, 0), P(span, 0, 0), P(0, len, 0), P(span, len, 0)]
    for c in cols:
        AddMember(parts, "框架立柱", colProf, P(c.X, c.Y, basePlateT), P(c.X, c.Y, colTop))
        AddColumnBaseWithStiffeners(parts, c, colProf, basePlateT, 110.0, "柱脚底板")
    for z in [tier1Z, tier2Z]:
        prefix = ("一层" if (abs((z - tier1Z)) < 1.0) else "顶层")
        AddMember(parts, (prefix + "横向主梁"), beamProf, P((-halfColH), 0, z), P((span + halfColH), 0, z))
        AddMember(parts, (prefix + "横向主梁"), beamProf, P((-halfColH), len, z), P((span + halfColH), len, z))
        AddMember(parts, (prefix + "纵向主梁"), beamProf, P(0, (halfColB - 2.0), z), P(0, ((len - halfColB) + 2.0), z))
        AddMember(parts, (prefix + "纵向主梁"), beamProf, P(span, (halfColB - 2.0), z), P(span, ((len - halfColB) + 2.0), z))
        AddMember(parts, (prefix + "平台次梁"), braceProf, P(((beamProf.B * 0.5) - 2.0), (len * 0.5), z), P(((span - (beamProf.B * 0.5)) + 2.0), (len * 0.5), z))
    braceBaseZ = max(120.0, (braceProf.H * 0.65))
    AddMemberExtended(parts, "柱间斜撑", braceProf, P(0, 0, braceBaseZ), P(0, len, tier1Z), JointOverlapMm)
    AddMemberExtended(parts, "柱间斜撑", braceProf, P(span, 0, braceBaseZ), P(span, len, tier1Z), JointOverlapMm)

def BuildCantileverBracketParts(parts, colProf, beamProf, braceProf, span, h, subH):
    basePlateT = 20.0
    AddMember(parts, "附墙立柱", colProf, P(0, 0, basePlateT), P(0, 0, h))
    topZ = (h - (beamProf.H * 0.5))
    braceDrop = min(max(subH, 500.0), (h - 250.0))
    AddMember(parts, "水平悬挑主梁", beamProf, P(((-colProf.H) * 0.5), 0, topZ), P(span, 0, topZ))
    AddMemberExtended(parts, "斜撑杆", braceProf, P(0, 0, (topZ - braceDrop)), P((span * 0.88), 0, topZ), JointOverlapMm)
    AddColumnBaseWithStiffeners(parts, P(0, 0, 0), colProf, basePlateT, 110.0, "柱脚锚固板")

def BuildSpacePlatformParts(parts, colProf, beamProf, braceProf, span, len, h, handrailH):
    colBases = [P(0, 0, 0), P(span, 0, 0), P(span, len, 0), P(0, len, 0)]
    basePlateT = 20.0
    plateT = 8.0
    beamZ = (h - (beamProf.H * 0.5))
    colTop = max(200.0, ((h - beamProf.H) + 2.0))
    railBaseZ = (h + plateT)
    railTopZ = (railBaseZ + max(handrailH, 1050.0))
    halfColH = (colProf.H * 0.5)
    halfColB = (colProf.B * 0.5)
    for i in range(int(0), int(4), 1):
        AddMember(parts, "平台立柱", colProf, P(colBases[i].X, colBases[i].Y, basePlateT), P(colBases[i].X, colBases[i].Y, colTop))
        AddColumnBaseWithStiffeners(parts, colBases[i], colProf, basePlateT, 110.0, "柱脚底板")
    AddMember(parts, "横向主梁", beamProf, P((-halfColH), 0, beamZ), P((span + halfColH), 0, beamZ))
    AddMember(parts, "横向主梁", beamProf, P((-halfColH), len, beamZ), P((span + halfColH), len, beamZ))
    AddMember(parts, "纵向边梁", beamProf, P(0, (halfColB - 2.0), beamZ), P(0, ((len - halfColB) + 2.0), beamZ))
    AddMember(parts, "纵向边梁", beamProf, P(span, (halfColB - 2.0), beamZ), P(span, ((len - halfColB) + 2.0), beamZ))
    subCount = 2
    subX0 = ((beamProf.B * 0.5) - 2.0)
    subX1 = (span - subX0)
    for i in range(int(1), int((subCount + 1)), 1):
        y = ((len * i) / ((subCount + 1)))
        AddMember(parts, "平台次梁", braceProf, P(subX0, y, (h - (braceProf.H * 0.5))), P(subX1, y, (h - (braceProf.H * 0.5))))
    AddBasePlate(parts, "平台花纹钢板", P((span * 0.5), (len * 0.5), h), span, len, plateT)
    pipeProf = SectionCatalogService.GetByName("P42x3.5")
    midRailZ = (railBaseZ + (((railTopZ - railBaseZ)) * 0.5))
    for i in range(int(0), int(4), 1):
        a = colBases[i]
        b = colBases[(((i + 1)) % 4)]
        AddMember(parts, "护栏立柱", pipeProf, P(a.X, a.Y, railBaseZ), P(a.X, a.Y, railTopZ))
        AddMember(parts, "护栏中柱", pipeProf, P((((a.X + b.X)) * 0.5), (((a.Y + b.Y)) * 0.5), railBaseZ), P((((a.X + b.X)) * 0.5), (((a.Y + b.Y)) * 0.5), railTopZ))
    elbowR = max((pipeProf.H * 2.2), 80.0)
    topRail = []
    midRail = []
    for i in range(int(0), int(4), 1):
        topRail.append(P(colBases[i].X, colBases[i].Y, railTopZ))
        midRail.append(P(colBases[i].X, colBases[i].Y, midRailZ))
    AddContinuousMember(parts, "顶部扶手管", pipeProf, topRail, elbowR, smooth=False, closed=True)
    AddContinuousMember(parts, "中部横杆", pipeProf, midRail, elbowR, smooth=False, closed=True)
    AddBasePlate(parts, "踢脚板", P((span * 0.5), 0, railBaseZ), span, 6.0, 100.0)
    AddBasePlate(parts, "踢脚板", P((span * 0.5), len, railBaseZ), span, 6.0, 100.0)
    AddBasePlate(parts, "踢脚板", P(0, (len * 0.5), railBaseZ), 6.0, len, 100.0)
    AddBasePlate(parts, "踢脚板", P(span, (len * 0.5), railBaseZ), 6.0, len, 100.0)

def BuildCantileverWalkwayParts(parts, colProf, beamProf, braceProf, walkwayLength, walkwayWidth, elevationH, railHeight):
    bracketCount = max(2, (int(math.ceil((walkwayLength / 1800.0))) + 1))
    pitch = (walkwayLength / ((bracketCount - 1)))
    rH = max(railHeight, 1050.0)
    kneeDrop = min((walkwayWidth * 0.65), max((elevationH * 0.4), 450.0))
    plateT = 8.0
    railBaseZ = (elevationH + plateT)
    pipeProf = SectionCatalogService.GetByName("P42x3.5")
    for i in range(int(0), int(bracketCount), 1):
        x = (i * pitch)
        AddMember(parts, "悬挑牛腿主梁", colProf, P(x, 0, (elevationH - (colProf.H * 0.5))), P(x, walkwayWidth, (elevationH - (colProf.H * 0.5))))
        AddMemberExtended(parts, "牛腿三角斜撑", braceProf, P(x, 0, (elevationH - kneeDrop)), P(x, (walkwayWidth * 0.85), (elevationH - (colProf.H * 0.5))), 20.0)
        AddBasePlate(parts, "附墙锚固板", P(x, (-8.0), ((elevationH - kneeDrop) - 40.0)), 180, 16, (kneeDrop + 120))
        AddMember(parts, "走道栏杆立柱", pipeProf, P(x, walkwayWidth, railBaseZ), P(x, walkwayWidth, (railBaseZ + rH)))
    AddMember(parts, "走道内侧纵梁", beamProf, P(0, 0, (elevationH - (beamProf.H * 0.5))), P(walkwayLength, 0, (elevationH - (beamProf.H * 0.5))))
    AddMember(parts, "走道外侧纵梁", beamProf, P(0, walkwayWidth, (elevationH - (beamProf.H * 0.5))), P(walkwayLength, walkwayWidth, (elevationH - (beamProf.H * 0.5))))
    AddBasePlate(parts, "走道钢格栅板", P((walkwayLength * 0.5), (walkwayWidth * 0.5), elevationH), walkwayLength, walkwayWidth, plateT)
    AddMember(parts, "外侧顶部扶手", pipeProf, P(0, walkwayWidth, (railBaseZ + rH)), P(walkwayLength, walkwayWidth, (railBaseZ + rH)))
    AddMember(parts, "外侧中部横杆", pipeProf, P(0, walkwayWidth, (railBaseZ + (rH * 0.52))), P(walkwayLength, walkwayWidth, (railBaseZ + (rH * 0.52))))
    AddBasePlate(parts, "外侧踢脚板", P((walkwayLength * 0.5), walkwayWidth, railBaseZ), walkwayLength, 6.0, 100.0)

def BuildRoofTrussParts(parts, colProf, chordProf, webProf, span, eaveH, riseH):
    basePlateT = 20.0
    ridgeZ = (eaveH + max(riseH, 600.0))
    midX = (span * 0.5)
    halfColH = (colProf.H * 0.5)
    colTop = max(200.0, ((eaveH - (chordProf.H * 0.5)) + 2.0))
    AddMember(parts, "左桁架柱", colProf, P(0, 0, basePlateT), P(0, 0, colTop))
    AddMember(parts, "右桁架柱", colProf, P(span, 0, basePlateT), P(span, 0, colTop))
    AddColumnBaseWithStiffeners(parts, P(0, 0, 0), colProf, basePlateT, 110.0, "左柱脚底板")
    AddColumnBaseWithStiffeners(parts, P(span, 0, 0), colProf, basePlateT, 110.0, "右柱脚底板")
    AddMember(parts, "桁架下弦杆", chordProf, P((-halfColH), 0, eaveH), P((span + halfColH), 0, eaveH))
    ridgePt = P(midX, 0, ridgeZ)
    AddMemberExtended(parts, "左坡上弦杆", chordProf, P(0, 0, eaveH), ridgePt, JointOverlapMm)
    AddMemberExtended(parts, "右坡上弦杆", chordProf, P(span, 0, eaveH), ridgePt, JointOverlapMm)
    AddMemberExtended(parts, "中竖腹杆", webProf, P(midX, 0, eaveH), ridgePt, JointOverlapMm)
    q1X = (span * 0.25)
    q3X = (span * 0.75)
    qZ = (eaveH + (((ridgeZ - eaveH)) * 0.5))
    AddMemberExtended(parts, "左竖腹杆", webProf, P(q1X, 0, eaveH), P(q1X, 0, qZ), JointOverlapMm)
    AddMemberExtended(parts, "右竖腹杆", webProf, P(q3X, 0, eaveH), P(q3X, 0, qZ), JointOverlapMm)
    AddMemberExtended(parts, "左斜腹杆", webProf, P(q1X, 0, qZ), P(midX, 0, eaveH), JointOverlapMm)
    AddMemberExtended(parts, "右斜腹杆", webProf, P(q3X, 0, qZ), P(midX, 0, eaveH), JointOverlapMm)
    gussetW = max(220.0, (webProf.H * 2.2))
    gussetH = max(160.0, (webProf.H * 1.4))
    AddBasePlate(parts, "屋脊节点板", P(midX, 0, (ridgeZ - gussetH)), gussetW, 12.0, gussetH)
    AddBasePlate(parts, "下弦节点板", P(midX, 0, eaveH), gussetW, 12.0, gussetH)

def BuildPipeBridgeTrussParts(parts, chordProf, beamProf, webProf, bridgeSpan, bridgeWidth, trussHeight, clearanceZ):
    zBot = (chordProf.H * 0.5)
    zTop = (zBot + max((trussHeight - chordProf.H), 1100.0))
    panels = max(3, int(round((bridgeSpan / max(trussHeight, 1500.0)))))
    panelLen = (bridgeSpan / panels)
    AddMember(parts, "下弦纵杆", chordProf, P(0, 0, zBot), P(bridgeSpan, 0, zBot))
    AddMember(parts, "下弦纵杆", chordProf, P(0, bridgeWidth, zBot), P(bridgeSpan, bridgeWidth, zBot))
    AddMember(parts, "上弦纵杆", chordProf, P(0, 0, zTop), P(bridgeSpan, 0, zTop))
    AddMember(parts, "上弦纵杆", chordProf, P(0, bridgeWidth, zTop), P(bridgeSpan, bridgeWidth, zTop))
    for i in range(int(0), int((panels + 1)), 1):
        x = (i * panelLen)
        AddMemberExtended(parts, "桁架竖杆", webProf, P(x, 0, zBot), P(x, 0, zTop), 18.0)
        AddMemberExtended(parts, "桁架竖杆", webProf, P(x, bridgeWidth, zBot), P(x, bridgeWidth, zTop), 18.0)
        yIn = ((chordProf.B * 0.5) - 2.0)
        yOut = (bridgeWidth - yIn)
        if (yOut > (yIn + 50.0)):
            AddMember(parts, "底部承重横梁", beamProf, P(x, yIn, zBot), P(x, yOut, zBot))
            AddMember(parts, "顶部联系横梁", beamProf, P(x, yIn, zTop), P(x, yOut, zTop))
        if (i < panels):
            nextX = (((i + 1)) * panelLen)
            AddMemberExtended(parts, "侧面斜腹杆", webProf, P(x, 0, zBot), P(nextX, 0, zTop), 20.0)
            AddMemberExtended(parts, "侧面斜腹杆", webProf, P(x, bridgeWidth, zBot), P(nextX, bridgeWidth, zTop), 20.0)

def BuildSpiralStairParts(parts, stringerProf, handrailProf, outerDia, stepWidth, totalHeight, sweepDeg,
                          count, mode, depth, t, lip, leg, at):
    if (not isinstance(count,int) or isinstance(count,bool) or not 0<=count<=2000 or
        mode not in ("FoldedPlate","WeldedAngle") or
        any(not isinstance(v,(int,float)) or isinstance(v,bool) or not math.isfinite(v) or v<=0 for v in
            (outerDia,stepWidth,totalHeight,sweepDeg,depth,t,lip,leg,at)) or sweepDeg<18 or totalHeight<1 or sweepDeg>36000 or
        outerDia/2-stepWidth<1 or depth<=max(3*max(t,at),2*leg) or lip<=t or leg<=2*at):
        raise ValueError("盘梯尺寸、踏步形式或踏步数非法")
    outerR=outerDia/2; innerR=outerR-stepWidth; totalRad=math.radians(sweepDeg)
    steps=count or max(1,math.ceil(totalHeight/180),math.ceil(outerR*totalRad/(depth-3*max(t,at if mode=="WeldedAngle" else t))))
    if steps>2000:raise ValueError("自动踏步数超过2000，请分段")
    railH=1050
    for role,r,z,prof in [("内螺旋斜梁",innerR,0,stringerProf),("外螺旋斜梁",outerR,0,stringerProf),
                         ("外侧螺旋扶手",outerR,railH,handrailProf),("螺旋中栏杆",outerR,railH/2,handrailProf)]:
        AddHelixChords(parts,role,prof,r,totalHeight,totalRad,z)
    rMid=(outerR+innerR)/2; d=depth/2
    for i in range(1,steps+1):
        angle=i*totalRad/steps; z=i*totalHeight/steps
        radial=np.array([math.cos(angle),math.sin(angle),0.])
        tangent=np.array([-math.sin(angle),math.cos(angle),0.])
        center=radial*rMid+np.array([0,0,z])
        def add_profile(role,spec,profile):
            solid=transformed(poly(profile).extrude(stepWidth).translate((0,0,-stepWidth/2)),center,tangent,np.array([0.,0.,1.]),radial)
            add(parts,role,spec,solid,center,center,"plate")
        if mode=="FoldedPlate":
            add_profile("折弯花纹踏步板",f"Z-PL{t:g}x{depth:g}x{lip:g}",
                        [(-d,-lip),(-d+t,-lip),(-d+t,-t),(d,-t),(d,lip),(d-t,lip),(d-t,0),(-d,0)])
        else:
            add_profile("焊接花纹踏步板",f"PL{t:g}x{depth-at:g}",[(-d,-t),(d-at,-t),(d-at,0),(-d,0)])
            add_profile("下翻踏步角钢",f"L{leg:g}x{leg:g}x{at:g}",
                        [(-d,-t-leg),(-d+at,-t-leg),(-d+at,-t-at),(-d+leg,-t-at),(-d+leg,-t),(-d,-t)])
            add_profile("上翻踏步角钢",f"L{leg:g}x{leg:g}x{at:g}",
                        [(d-leg,-t-at),(d,-t-at),(d,-t-at+leg),(d-at,-t-at+leg),(d-at,-t),(d-leg,-t)])
    intervals=max(1,math.ceil(math.hypot(outerR*totalRad,totalHeight)/1100))
    for i in range(intervals+1):
        u=i/intervals; angle=u*totalRad; z=u*totalHeight
        p0=P(outerR*math.cos(angle),outerR*math.sin(angle),z)
        AddMember(parts,"栏杆立柱",handrailProf,p0,P(p0.X,p0.Y,z+railH))

def BuildStraightStairParts(parts, stringerProf, handrailProf, stepProf, horizontalRun, stairWidth, riseHeight, handrailHeight):
    run = max(horizontalRun, 800.0)
    width = max(stairWidth, 650.0)
    rise = max(riseHeight, 600.0)
    rH = max(handrailHeight, 1000.0)
    basePlateT = 16.0
    pipeProf = (handrailProf if (handrailProf.ShapeType == SectionShapeType.PipeTube) else SectionCatalogService.GetByName("P42x3.5"))
    leftIdx = builtins.len(parts)
    AddMemberExtended(parts, "左梯梁(斜梁)", stringerProf, P(0, 0, 0), P(run, 0, rise), 45.0)
    if (builtins.len(parts) > leftIdx):
        SteelJointService.TrimMemberToPlane(parts[leftIdx], P(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[leftIdx], P(run, 0, rise), (-Vector3d.XAxis), LastBuildWarnings)
    rightIdx = builtins.len(parts)
    AddMemberExtended(parts, "右梯梁(斜梁)", stringerProf, P(0, width, 0), P(run, width, rise), 45.0)
    if (builtins.len(parts) > rightIdx):
        SteelJointService.TrimMemberToPlane(parts[rightIdx], P(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[rightIdx], P(run, 0, rise), (-Vector3d.XAxis), LastBuildWarnings)
    treadWidth = max(300.0, (width - (stringerProf.B * 0.5)))
    stepCount = max(4, int(round((rise / 200.0))))
    for i in range(int(1), int((stepCount + 1)), 1):
        t = (float(i) / stepCount)
        x = (run * t)
        z = (rise * t)
        AddRotatedPlate(parts, "斜梯踏步板", P(x, (width * 0.5), z), 250.0, treadWidth, 8.0, 0.0)
    postStride = max(1, int(stepCount / 4))
    for i in range(int(0), int((stepCount + 1)), 1):
        if (((i == 0) or (i == stepCount)) or ((i % postStride) == 0)):
            t = (float(i) / stepCount)
            x = (run * t)
            z = (rise * t)
            AddMember(parts, "斜梯栏杆立柱", pipeProf, P(x, 0, z), P(x, 0, (z + rH)))
            AddMember(parts, "斜梯栏杆立柱", pipeProf, P(x, width, z), P(x, width, (z + rH)))
    AddMember(parts, "左侧顶部扶手", pipeProf, P(0, 0, rH), P(run, 0, (rise + rH)))
    AddMember(parts, "右侧顶部扶手", pipeProf, P(0, width, rH), P(run, width, (rise + rH)))
    AddMember(parts, "左侧中部横杆", pipeProf, P(0, 0, (rH * 0.52)), P(run, 0, (rise + (rH * 0.52))))
    AddMember(parts, "右侧中部横杆", pipeProf, P(0, width, (rH * 0.52)), P(run, width, (rise + (rH * 0.52))))
    AddBasePlate(parts, "梯脚底板", P(0, 0, 0), 180, 120, basePlateT)
    AddBasePlate(parts, "梯脚底板", P(0, width, 0), 180, 120, basePlateT)

def BuildHandrailGuardrailParts(parts, postProf, railProf, subProf, totalLength, handrailHeight, maxPostSpacing, skipStartPost=False):
    len = max(totalLength, 400.0)
    h = max(handrailHeight, 1050.0)
    spacing = max(maxPostSpacing, 900.0)
    if (spacing > 1500.0):
        spacing = 1100.0
    plateT = 12.0
    postOffsets = HandrailChainMath.ComputePostOffsets(len, spacing, skipStartPost)
    for x in postOffsets:
        AddMember(parts, "栏杆立柱", postProf, P(x, 0, plateT), P(x, 0, h))
        AddBasePlate(parts, "立柱法兰底板", P(x, 0, 0), 120, 120, plateT)
    AddMember(parts, "顶部连续扶手", railProf, P(0, 0, h), P(len, 0, h))
    AddMember(parts, "中部安全横杆", railProf, P(0, 0, (h * 0.52)), P(len, 0, (h * 0.52)))
    AddBasePlate(parts, "底部踢脚板(100x6)", P((len * 0.5), 0, plateT), len, 6.0, 100.0)

def BuildTowerCircularPlatformParts(parts, bracketProf, ringProf, braceProf, towerDia, platformWidth, bracketDropH, sweepAngleDeg):
    rIn = max((towerDia * 0.5), 450.0)
    rOut = (rIn + max(platformWidth, 700.0))
    dropH = max(bracketDropH, 600.0)
    sweepDeg = min(360.0, max(60.0, sweepAngleDeg))
    sweepRad = ((sweepDeg * math.pi) / 180.0)
    isFullCircle = (sweepDeg >= 355.0)
    bracketCount = max(3, (int(math.ceil((sweepDeg / 40.0))) + ((0 if isFullCircle else 1))))
    pipeProf = SectionCatalogService.GetByName("P42x3.5")
    railH = 1050.0
    innerArcPts = []
    outerArcPts = []
    topRailPts = []
    midRailPts = []
    totalSteps = (bracketCount if isFullCircle else (bracketCount - 1))
    for i in range(int(0), int((totalSteps + 1)), 1):
        t = (float(i) / max(1, totalSteps))
        ang = (t * sweepRad)
        cos = math.cos(ang)
        sin = math.sin(ang)
        pIn = P((rIn * cos), (rIn * sin), dropH)
        pOut = P((rOut * cos), (rOut * sin), dropH)
        pBraceBot = P((rIn * cos), (rIn * sin), 0)
        pBraceTop = P((((rIn + (((rOut - rIn)) * 0.82))) * cos), (((rIn + (((rOut - rIn)) * 0.82))) * sin), dropH)
        innerArcPts.append(pIn)
        outerArcPts.append(pOut)
        topRailPts.append(P((rOut * cos), (rOut * sin), (dropH + railH)))
        midRailPts.append(P((rOut * cos), (rOut * sin), (dropH + (railH * 0.52))))
        if ((not isFullCircle) or (i < totalSteps)):
            AddMember(parts, "塔器悬挑牛腿梁", bracketProf, pIn, pOut)
            AddMemberExtended(parts, "牛腿斜撑杆", braceProf, pBraceBot, pBraceTop, 20.0)
            AddMember(parts, "外环栏杆立柱", pipeProf, pOut, P(pOut.X, pOut.Y, (dropH + railH)))
    AddContinuousMember(parts, "内环联系梁", ringProf, innerArcPts, 0.0, smooth=True, closed=isFullCircle)
    AddContinuousMember(parts, "外环边梁", ringProf, outerArcPts, 0.0, smooth=True, closed=isFullCircle)
    AddContinuousMember(parts, "外环顶部扶手", pipeProf, topRailPts, 0.0, smooth=True, closed=isFullCircle)
    AddContinuousMember(parts, "外环中部横杆", pipeProf, midRailPts, 0.0, smooth=True, closed=isFullCircle)

def BuildTankRoofHandrailParts(parts, postProf, railProf, tankDia, handrailH, sweepAngleDeg, skipStartPost=False):
    r = max((tankDia * 0.5), 600.0)
    h = max(handrailH, 1050.0)
    plateT = 12.0
    sweepDeg = min(360.0, max(60.0, sweepAngleDeg))
    sweepRad = ((sweepDeg * math.pi) / 180.0)
    isClosed = (sweepDeg >= 355.0)
    arcLen = (r * sweepRad)
    effectiveMaxSpacing = min(1100.0, (arcLen / ((4.0 if isClosed else 3.0))))
    railOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, False)
    postOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, (skipStartPost and (not isClosed)))
    topPts = []
    midPts = []
    for offset in railOffsets:
        a = ((sweepRad * ((offset / arcLen))) if (arcLen > 1e-6) else 0.0)
        x = (r * math.cos(a))
        y = (r * math.sin(a))
        topPts.append(P(x, y, h))
        midPts.append(P(x, y, (plateT + (((h - plateT)) * 0.5))))
    postLimit = (max(0, (builtins.len(postOffsets) - 1)) if isClosed else builtins.len(postOffsets))
    for i in range(int(0), int(postLimit), 1):
        a = ((sweepRad * ((postOffsets[i] / arcLen))) if (arcLen > 1e-6) else 0.0)
        x = (r * math.cos(a))
        y = (r * math.sin(a))
        AddMember(parts, "罐顶栏杆立柱", postProf, P(x, y, plateT), P(x, y, h))
        AddBasePlate(parts, "立柱连接底板", P(x, y, 0), 120, 120, plateT)
    AddContinuousMember(parts, "环形顶部扶手", railProf, topPts, 0.0, smooth=True, closed=isClosed)
    AddContinuousMember(parts, "环形中部横杆", railProf, midPts, 0.0, smooth=True, closed=isClosed)

def BuildSubstationGantryFrameParts(parts, legProf, chordProf, webProf, gantrySpan, legBaseSpread, beamElevationH, lightningRodH):
    halfSpread = max((legBaseSpread * 0.5), 650.0)
    beamDepth = max(900.0, (gantrySpan * 0.08))
    rodH = max(lightningRodH, 1500.0)
    basePlateT = 24.0
    for x in [0.0, gantrySpan]:
        legFront = P(x, (-halfSpread), basePlateT)
        legBack = P(x, halfSpread, basePlateT)
        apex = P(x, 0, beamElevationH)
        idxF = builtins.len(parts)
        AddMemberExtended(parts, "A字柱斜腿主材", legProf, legFront, apex, 25.0)
        if (builtins.len(parts) > idxF):
            SteelJointService.TrimMemberToPlane(parts[idxF], P(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        idxB = builtins.len(parts)
        AddMemberExtended(parts, "A字柱斜腿主材", legProf, legBack, apex, 25.0)
        if (builtins.len(parts) > idxB):
            SteelJointService.TrimMemberToPlane(parts[idxB], P(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        AddBasePlate(parts, "构架柱法兰底板", P(x, (-halfSpread), 0), (legProf.H + 140), (legProf.B + 140), basePlateT)
        AddBasePlate(parts, "构架柱法兰底板", P(x, halfSpread, 0), (legProf.H + 140), (legProf.B + 140), basePlateT)
        for k in range(int(1), int((3 + 1)), 1):
            t = (k / 4.0)
            ySpread = (halfSpread * ((1.0 - t)))
            zk = (beamElevationH * t)
            AddMemberExtended(parts, "A字柱水平横隔", webProf, P(x, (-ySpread), zk), P(x, ySpread, zk), 18.0)
        AddMember(parts, "柱顶避雷针架", webProf, apex, P(x, 0, (beamElevationH + rodH)))
    wHalf = max(450.0, (beamDepth * 0.45))
    zBot = (beamElevationH - beamDepth)
    zTop = beamElevationH
    AddMember(parts, "格构梁上弦杆", chordProf, P(0, 0, zTop), P(gantrySpan, 0, zTop))
    AddMember(parts, "格构梁下弦杆", chordProf, P(0, (-wHalf), zBot), P(gantrySpan, (-wHalf), zBot))
    AddMember(parts, "格构梁下弦杆", chordProf, P(0, wHalf, zBot), P(gantrySpan, wHalf, zBot))
    panels = max(4, int(round((gantrySpan / 1600.0))))
    pLen = (gantrySpan / panels)
    for i in range(int(0), int((panels + 1)), 1):
        x = (i * pLen)
        pTop = P(x, 0, zTop)
        pBotF = P(x, (-wHalf), zBot)
        pBotB = P(x, wHalf, zBot)
        AddMemberExtended(parts, "格构梁横隔腹杆", webProf, pBotF, pBotB, 16.0)
        AddMemberExtended(parts, "格构梁斜腹杆", webProf, pBotF, pTop, 16.0)
        AddMemberExtended(parts, "格构梁斜腹杆", webProf, pBotB, pTop, 16.0)

def BuildCableTrenchSupportParts(parts, postProf, armProf, groundProf, trenchLength, armWidth, postHeight, tierSpacing, tierCount):
    postCount = max(2, (int(math.ceil((trenchLength / 1500.0))) + 1))
    pitch = (trenchLength / ((postCount - 1)))
    tiers = max(2, min(6, tierCount))
    spacing = min(max(tierSpacing, 220.0), (((postHeight - 200.0)) / tiers))
    for i in range(int(0), int(postCount), 1):
        x = (i * pitch)
        AddMember(parts, "电缆沟槽钢立柱", postProf, P(x, 0, 0), P(x, 0, postHeight))
        AddBasePlate(parts, "预埋锚固板", P(x, 0, 120), 140, 12, 140)
        AddBasePlate(parts, "预埋锚固板", P(x, 0, (postHeight - 160)), 140, 12, 140)
        for t in range(int(0), int(tiers), 1):
            zArm = ((postHeight - 120.0) - (t * spacing))
            if (zArm < 180.0):
                break
            AddMember(parts, "角钢悬臂托臂", armProf, P(x, 0, zArm), P(x, armWidth, zArm))
    AddBasePlate(parts, "纵向接地扁钢(-50x5)", P((trenchLength * 0.5), 0, 100.0), trenchLength, 8.0, 50.0)

def BuildSubstationLightningMastParts(parts, legProf, rodProf, webProf, baseRootWidth, towerHeight, rodHeight, tierCount):
    halfBase = max((baseRootWidth * 0.5), 650.0)
    halfTop = max(240.0, (halfBase * 0.28))
    tiers = max(4, min(12, tierCount))
    rodH = max(rodHeight, 2000.0)
    basePlateT = 24.0
    botPts = [P((-halfBase), (-halfBase), basePlateT), P(halfBase, (-halfBase), basePlateT), P(halfBase, halfBase, basePlateT), P((-halfBase), halfBase, basePlateT)]
    topPts = [P((-halfTop), (-halfTop), towerHeight), P(halfTop, (-halfTop), towerHeight), P(halfTop, halfTop, towerHeight), P((-halfTop), halfTop, towerHeight)]
    for c in range(int(0), int(4), 1):
        idx = builtins.len(parts)
        AddMemberExtended(parts, "避雷针塔斜柱主材", legProf, botPts[c], topPts[c], 25.0)
        if (builtins.len(parts) > idx):
            SteelJointService.TrimMemberToPlane(parts[idx], P(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
            SteelJointService.TrimMemberToPlane(parts[idx], P(0, 0, towerHeight), (-Vector3d.ZAxis), LastBuildWarnings)
        AddBasePlate(parts, "塔脚法兰底板", P(botPts[c].X, botPts[c].Y, 0), (legProf.H + 140.0), (legProf.B + 140.0), basePlateT)
    for t in range(int(0), int(tiers), 1):
        r0 = (float(t) / tiers)
        r1 = (float(((t + 1))) / tiers)
        z0 = (basePlateT + (((towerHeight - basePlateT)) * r0))
        z1 = (basePlateT + (((towerHeight - basePlateT)) * r1))
        w0 = (halfBase + (((halfTop - halfBase)) * r0))
        w1 = (halfBase + (((halfTop - halfBase)) * r1))
        lv0 = [P((-w0), (-w0), z0), P(w0, (-w0), z0), P(w0, w0, z0), P((-w0), w0, z0)]
        lv1 = [P((-w1), (-w1), z1), P(w1, (-w1), z1), P(w1, w1, z1), P((-w1), w1, z1)]
        for side in range(int(0), int(4), 1):
            next = (((side + 1)) % 4)
            AddMemberExtended(parts, "塔身水平横隔", webProf, lv1[side], lv1[next], 15.0)
            AddMemberExtended(parts, "塔身斜腹杆", webProf, lv0[side], lv1[next], 15.0)
            if (t < 2):
                AddMemberExtended(parts, "塔身斜腹杆", webProf, lv0[next], lv1[side], 15.0)
    flangeW = ((halfTop * 2.0) + 180.0)
    AddBasePlate(parts, "塔顶避雷针法兰", P(0, 0, towerHeight), flangeW, flangeW, 24.0)
    lowerRodZ = ((towerHeight + 24.0) + (rodH * 0.62))
    AddMember(parts, "顶部钢管避雷针", rodProf, P(0, 0, (towerHeight + 24.0)), P(0, 0, lowerRodZ))
    AddMember(parts, "避雷针尖杆", webProf, P(0, 0, lowerRodZ), P(0, 0, ((towerHeight + 24.0) + rodH)))
    AddBasePlate(parts, "接地引下线端子", P(((-halfBase) - 40.0), 0, 300.0), 80.0, 12.0, 140.0)

def BuildSubstationEquipmentSupportParts(parts, colProf, beamProf, braceProf, supportSpan, mountWidth, supportHeight, beamCantilever):
    basePlateT = 20.0
    colTopZ = max(800.0, (supportHeight - (beamProf.H * 0.5)))
    cant = max(120.0, min(450.0, (beamCantilever * 0.5)))
    plateW = max(320.0, mountWidth)
    for x in [0.0, supportSpan]:
        AddMember(parts, "一次设备立柱", colProf, P(x, 0, basePlateT), P(x, 0, colTopZ))
        AddBasePlate(parts, "设备支架柱脚底板", P(x, 0, 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
    AddMember(parts, "设备安装顶梁", beamProf, P((-cant), 0, supportHeight), P((supportSpan + cant), 0, supportHeight))
    topPlateZ = (supportHeight + (beamProf.H * 0.5))
    AddBasePlate(parts, "设备安装法兰板", P(0, 0, topPlateZ), max(360.0, (supportSpan * 0.35)), plateW, 16.0)
    if (supportSpan >= 700.0):
        AddBasePlate(parts, "设备安装法兰板", P(supportSpan, 0, topPlateZ), max(360.0, (supportSpan * 0.35)), plateW, 16.0)
    midZ = (supportHeight * 0.52)
    AddMember(parts, "中部水平系杆", braceProf, P(0, 0, midZ), P(supportSpan, 0, midZ))
    if (supportSpan >= 650.0):
        AddMemberExtended(parts, "支架斜腹杆", braceProf, P(0, 0, (basePlateT + 80.0)), P(supportSpan, 0, midZ), 12.0)
        AddMemberExtended(parts, "支架斜腹杆", braceProf, P(supportSpan, 0, (basePlateT + 80.0)), P(0, 0, midZ), 12.0)

def BuildSubstationBusbarBridgeParts(parts, colProf, beamProf, insProf, totalLength, phaseSpanWidth, beamElevationH, insulatorHeight, bayCount):
    frameCount = max(2, ((bayCount + 1) if (bayCount > 1) else (int(math.ceil((totalLength / 4500.0))) + 1)))
    pitch = (totalLength / ((frameCount - 1)))
    halfBase = max((phaseSpanWidth * 0.5), 950.0)
    halfTop = max((halfBase * 0.88), 850.0)
    basePlateT = 22.0
    insH = max((insulatorHeight * 0.45), 380.0)
    phaseOff = (halfTop * 0.68)
    for i in range(int(0), int(frameCount), 1):
        x = (i * pitch)
        legL0 = P(x, (-halfBase), basePlateT)
        legL1 = P(x, (-halfTop), beamElevationH)
        legR0 = P(x, halfBase, basePlateT)
        legR1 = P(x, halfTop, beamElevationH)
        idxL = builtins.len(parts)
        AddMemberExtended(parts, "管母线支撑立柱", colProf, legL0, legL1, 20.0)
        if (builtins.len(parts) > idxL):
            SteelJointService.TrimMemberToPlane(parts[idxL], P(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        idxR = builtins.len(parts)
        AddMemberExtended(parts, "管母线支撑立柱", colProf, legR0, legR1, 20.0)
        if (builtins.len(parts) > idxR):
            SteelJointService.TrimMemberToPlane(parts[idxR], P(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
        AddBasePlate(parts, "管母线支架柱脚底板", P(x, (-halfBase), 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
        AddBasePlate(parts, "管母线支架柱脚底板", P(x, halfBase, 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
        AddMember(parts, "管母线支撑横梁", beamProf, P(x, ((-halfTop) - 220.0), beamElevationH), P(x, (halfTop + 220.0), beamElevationH))
        beamTopZ = (beamElevationH + (beamProf.H * 0.5))
        for py in [(-phaseOff), 0.0, phaseOff]:
            AddMember(parts, "支柱绝缘子钢底座", insProf, P(x, py, beamTopZ), P(x, py, (beamTopZ + insH)))
            AddBasePlate(parts, "绝缘子安装法兰", P(x, py, (beamTopZ + insH)), 260.0, 260.0, 14.0)
    busZ = (((beamElevationH + (beamProf.H * 0.5)) + insH) + 75.0)
    for py in [(-phaseOff), 0.0, phaseOff]:
        AddMember(parts, "管母线导体参考线", insProf, P(0, py, busZ), P(totalLength, py, busZ))

def BuildSubstationTransformerFirewallFrameParts(parts, colProf, girtProf, braceProf, wallLength, wallThickness, wallHeight, girtSpacing, bayCount):
    bays = max(2, bayCount)
    pitch = (wallLength / bays)
    basePlateT = 24.0
    plateW = max((colProf.B + 160.0), min(650.0, (wallThickness + 160.0)))
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * pitch)
        AddMember(parts, "防火墙H型钢立柱", colProf, P(x, 0, basePlateT), P(x, 0, wallHeight))
        AddBasePlate(parts, "防火墙柱脚底板", P(x, 0, 0), (colProf.H + 160.0), plateW, basePlateT)
    AddMember(parts, "墙顶压顶横梁", girtProf, P(0, 0, wallHeight), P(wallLength, 0, wallHeight))
    spacing = max(1100.0, girtSpacing)
    tierCount = max(2, int(math.floor((((wallHeight - 600.0)) / spacing))))
    for t in range(int(1), int((tierCount + 1)), 1):
        z = ((wallHeight * t) / ((tierCount + 1)))
        AddMember(parts, "防火墙抗风横梁", girtProf, P(0, 0, z), P(wallLength, 0, z))
    braceBays = ([0, (bays - 1)] if (bays >= 3) else [0])
    for b in braceBays:
        x0 = (b * pitch)
        x1 = (((b + 1)) * pitch)
        AddMemberExtended(parts, "墙体柱间交叉斜撑", braceProf, P(x0, 0, (basePlateT + 100.0)), P(x1, 0, (wallHeight - 150.0)), 14.0)
        AddMemberExtended(parts, "墙体柱间交叉斜撑", braceProf, P(x1, 0, (basePlateT + 100.0)), P(x0, 0, (wallHeight - 150.0)), 14.0)

def BuildSubstationGISPlatformParts(parts, colProf, beamProf, railProf, platLength, platWidth, deckHeight, railHeight, bayCount):
    bays = max(2, bayCount)
    pitch = (platLength / bays)
    basePlateT = 20.0
    rH = max(railHeight, 1050.0)
    deckZ = deckHeight
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * pitch)
        for y in [0.0, platWidth]:
            AddMember(parts, "GIS平台立柱", colProf, P(x, y, basePlateT), P(x, y, (deckZ - (beamProf.H * 0.5))))
            AddBasePlate(parts, "平台柱脚底板", P(x, y, 0), (colProf.H + 120.0), (colProf.B + 120.0), basePlateT)
            AddMember(parts, "安全护栏立柱", railProf, P(x, y, deckZ), P(x, y, (deckZ + rH)))
        AddMember(parts, "平台横向次梁", beamProf, P(x, 0, (deckZ - (beamProf.H * 0.5))), P(x, platWidth, (deckZ - (beamProf.H * 0.5))))
    AddMember(parts, "平台纵向主梁", beamProf, P(0, 0, (deckZ - (beamProf.H * 0.5))), P(platLength, 0, (deckZ - (beamProf.H * 0.5))))
    AddMember(parts, "平台纵向主梁", beamProf, P(0, platWidth, (deckZ - (beamProf.H * 0.5))), P(platLength, platWidth, (deckZ - (beamProf.H * 0.5))))
    AddBasePlate(parts, "花纹钢板平台面", P((platLength * 0.5), (platWidth * 0.5), deckZ), platLength, platWidth, 8.0)
    for frac in [0.5, 1.0]:
        rz = (deckZ + (rH * frac))
        AddMember(parts, "安全护栏横杆", railProf, P(0, 0, rz), P(platLength, 0, rz))
        AddMember(parts, "安全护栏横杆", railProf, P(0, platWidth, rz), P(platLength, platWidth, rz))
        AddMember(parts, "安全护栏横杆", railProf, P(platLength, 0, rz), P(platLength, platWidth, rz))
    ladY1 = ((platWidth * 0.5) - 225.0)
    ladY2 = ((platWidth * 0.5) + 225.0)
    AddMember(parts, "检修爬梯边柱", railProf, P((-80), ladY1, 0), P((-80), ladY1, (deckZ + rH)))
    AddMember(parts, "检修爬梯边柱", railProf, P((-80), ladY2, 0), P((-80), ladY2, (deckZ + rH)))
    rungs = max(4, int(math.floor((deckZ / 300.0))))
    for r in range(int(1), int((rungs + 1)), 1):
        zr = ((deckZ * r) / ((rungs + 0.5)))
        AddMember(parts, "检修爬梯踏棍", railProf, P((-80), ladY1, zr), P((-80), ladY2, zr))

def BuildSubstationTransformerGantryParts(parts, legProf, chordProf, webProf, gantrySpan, colWidth, beamElevationH, earthWireH, colTiers):
    halfW = max((colWidth * 0.5), 450.0)
    tiers = max(4, min(10, colTiers))
    basePlateT = 24.0
    beamH = max(950.0, (gantrySpan * 0.085))
    topZ = (beamElevationH + beamH)
    peakH = max(earthWireH, 1800.0)
    for cx in [0.0, gantrySpan]:
        pts = [P((cx - halfW), (-halfW), 0), P((cx + halfW), (-halfW), 0), P((cx + halfW), halfW, 0), P((cx - halfW), halfW, 0)]
        for pt in pts:
            AddMember(parts, "主变门架格构柱主材", legProf, P(pt.X, pt.Y, basePlateT), P(pt.X, pt.Y, topZ))
            AddBasePlate(parts, "门架柱脚法兰底板", pt, (legProf.H + 140.0), (legProf.B + 140.0), basePlateT)
        for t in range(int(0), int(tiers), 1):
            z0 = (basePlateT + ((((topZ - basePlateT)) * t) / tiers))
            z1 = (basePlateT + ((((topZ - basePlateT)) * ((t + 1))) / tiers))
            for s in range(int(0), int(4), 1):
                next = (((s + 1)) % 4)
                AddMemberExtended(parts, "格构柱横隔腹杆", webProf, P(pts[s].X, pts[s].Y, z1), P(pts[next].X, pts[next].Y, z1), 14.0)
                AddMemberExtended(parts, "格构柱斜腹杆", webProf, P(pts[s].X, pts[s].Y, z0), P(pts[next].X, pts[next].Y, z1), 14.0)
        AddMember(parts, "门架地线柱", webProf, P(cx, 0, topZ), P(cx, 0, (topZ + peakH)))
    AddMember(parts, "门架格构横梁弦杆", chordProf, P(0, (-halfW), beamElevationH), P(gantrySpan, (-halfW), beamElevationH))
    AddMember(parts, "门架格构横梁弦杆", chordProf, P(0, halfW, beamElevationH), P(gantrySpan, halfW, beamElevationH))
    AddMember(parts, "门架格构横梁弦杆", chordProf, P(0, (-halfW), topZ), P(gantrySpan, (-halfW), topZ))
    AddMember(parts, "门架格构横梁弦杆", chordProf, P(0, halfW, topZ), P(gantrySpan, halfW, topZ))
    panels = max(4, int(round((gantrySpan / 1500.0))))
    pLen = (gantrySpan / panels)
    for i in range(int(0), int((panels + 1)), 1):
        x = (i * pLen)
        AddMemberExtended(parts, "格构横梁腹杆", webProf, P(x, (-halfW), beamElevationH), P(x, (-halfW), topZ), 14.0)
        AddMemberExtended(parts, "格构横梁腹杆", webProf, P(x, halfW, beamElevationH), P(x, halfW, topZ), 14.0)
        if (i < panels):
            nx = (((i + 1)) * pLen)
            AddMemberExtended(parts, "格构横梁腹杆", webProf, P(x, (-halfW), beamElevationH), P(nx, (-halfW), topZ), 14.0)
            AddMemberExtended(parts, "格构横梁腹杆", webProf, P(x, halfW, beamElevationH), P(nx, halfW, topZ), 14.0)
    for px in [(gantrySpan * 0.22), (gantrySpan * 0.5), (gantrySpan * 0.78)]:
        AddMember(parts, "三相挂线横担", chordProf, P(px, ((-halfW) - 450.0), beamElevationH), P(px, (halfW + 450.0), beamElevationH))

def BuildSubstationCapacitorRackParts(parts, colProf, beamProf, braceProf, rackLength, rackWidth, rackHeight, clearBottomH, tierCount):
    tiers = max(2, min(4, tierCount))
    z0 = max(600.0, min(clearBottomH, (rackHeight * 0.45)))
    basePlateT = 20.0
    xCols = ([0.0, (rackLength * 0.5), rackLength] if (rackLength >= 4000.0) else [0.0, rackLength])
    for x in xCols:
        for y in [0.0, rackWidth]:
            AddMember(parts, "电容器台架立柱", colProf, P(x, y, basePlateT), P(x, y, rackHeight))
            AddBasePlate(parts, "电容器架柱脚底板", P(x, y, 0), (colProf.H + 120.0), (colProf.B + 120.0), basePlateT)
    for t in range(int(0), int(tiers), 1):
        z = (z0 + ((((rackHeight - z0)) * t) / max(1, (tiers - 1))))
        AddMember(parts, "电容器纵向支撑梁", beamProf, P(0, 0, z), P(rackLength, 0, z))
        AddMember(parts, "电容器纵向支撑梁", beamProf, P(0, rackWidth, z), P(rackLength, rackWidth, z))
        for x in xCols:
            AddMember(parts, "电容器横向联系梁", beamProf, P(x, 0, z), P(x, rackWidth, z))
        AddMember(parts, "电容器单元托梁", braceProf, P(0, (rackWidth * 0.5), z), P(rackLength, (rackWidth * 0.5), z))
    for x in [0.0, rackLength]:
        AddMemberExtended(parts, "台架柱间斜撑", braceProf, P(x, 0, (basePlateT + 80.0)), P(x, rackWidth, z0), 12.0)
        AddMemberExtended(parts, "台架柱间斜撑", braceProf, P(x, rackWidth, (basePlateT + 80.0)), P(x, 0, z0), 12.0)

def BuildSubstationCableBridgeParts(parts, colProf, armProf, railProf, bridgeLength, armTotalWidth, topElevationH, tierSpacing, tierCount):
    colCount = max(2, (int(math.ceil((bridgeLength / 4500.0))) + 1))
    pitch = (bridgeLength / ((colCount - 1)))
    halfW = max((armTotalWidth * 0.5), 450.0)
    tiers = max(1, min(3, tierCount))
    spacing = max(320.0, min(tierSpacing, 650.0))
    basePlateT = 20.0
    for i in range(int(0), int(colCount), 1):
        x = (i * pitch)
        AddMember(parts, "电缆桥架立柱", colProf, P(x, 0, basePlateT), P(x, 0, topElevationH))
        AddBasePlate(parts, "桥架柱脚底板", P(x, 0, 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
        for t in range(int(0), int(tiers), 1):
            z = (topElevationH - (t * spacing))
            if (z < 1200.0):
                break
            AddMember(parts, "桥架多层托臂横担", armProf, P(x, (-halfW), z), P(x, halfW, z))
    for t in range(int(0), int(tiers), 1):
        z = (topElevationH - (t * spacing))
        if (z < 1200.0):
            break
        AddMember(parts, "桥架纵向边槽钢", railProf, P(0, (-halfW), z), P(bridgeLength, (-halfW), z))
        AddMember(parts, "桥架纵向边槽钢", railProf, P(0, halfW, z), P(bridgeLength, halfW, z))
    AddBasePlate(parts, "纵向接地扁钢(-50x5)", P((bridgeLength * 0.5), 0, 120.0), bridgeLength, 8.0, 50.0)

def BuildGableEndWindColumnFrameParts(parts, colProf, rafterProf, girtProf, wallSpan, eaveHeight, roofRise, bayCount):
    bays = max(2, bayCount)
    pitch = (wallSpan / bays)
    eaveH = max(2400.0, eaveHeight)
    rise = max(200.0, roofRise)
    ridgeZ = (eaveH + rise)
    basePlateT = 20.0
    leftEave = P(0.0, 0.0, eaveH)
    ridgePt = P((wallSpan * 0.5), 0.0, ridgeZ)
    rightEave = P(wallSpan, 0.0, eaveH)
    AddMember(parts, "山墙屋面梁", rafterProf, leftEave, ridgePt)
    AddMember(parts, "山墙屋面梁", rafterProf, ridgePt, rightEave)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * pitch)
        frac = (1.0 - abs((((2.0 * i) / bays) - 1.0)))
        roofZ = (eaveH + (rise * frac))
        colTop = max((basePlateT + 500.0), (roofZ - (rafterProf.H * 0.5)))
        isEdge = (((i == 0) or (i == bays)))
        colRole = ("山墙边柱" if isEdge else "山墙抗风柱")
        AddMember(parts, colRole, colProf, P(x, 0, basePlateT), P(x, 0, colTop))
        AddBasePlate(parts, "抗风柱铰接底板", P(x, 0, 0), (colProf.H + 120.0), (colProf.B + 120.0), basePlateT)
        AddBasePlate(parts, "柱顶连接托板", P(x, 0, (colTop - 14.0)), (colProf.H + 100.0), (colProf.B + 100.0), 14.0)
    tiers = max(2, min(4, int(math.floor((eaveH / 2200.0)))))
    for t in range(int(1), int((tiers + 1)), 1):
        z = ((eaveH * t) / ((tiers + 1)))
        AddMember(parts, "抗风墙梁", girtProf, P(0.0, 0.0, z), P(wallSpan, 0.0, z))

def BuildMezzanineCompositeFrameParts(parts, colProf, beamProf, braceProf, totalSpan, totalDepth, deckHeight, bayCount):
    baysX = max(2, min(5, bayCount))
    baysY = max(1, min(3, int(round((totalDepth / 4000.0)))))
    pitchX = (totalSpan / baysX)
    pitchY = (totalDepth / baysY)
    basePlateT = 22.0
    colTop = max(800.0, (deckHeight - (beamProf.H * 0.5)))
    for ix in range(int(0), int((baysX + 1)), 1):
        x = (ix * pitchX)
        for iy in range(int(0), int((baysY + 1)), 1):
            y = (iy * pitchY)
            AddMember(parts, "夹层钢柱", colProf, P(x, y, basePlateT), P(x, y, colTop))
            AddBasePlate(parts, "夹层柱脚底板", P(x, y, 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
        AddMember(parts, "夹层主梁", beamProf, P(x, 0, deckHeight), P(x, totalDepth, deckHeight))
    for iy in range(int(0), int((baysY + 1)), 1):
        y = (iy * pitchY)
        AddMember(parts, "夹层次梁", beamProf, P(0, y, deckHeight), P(totalSpan, y, deckHeight))
    AddBasePlate(parts, "花纹压型钢楼板", P((totalSpan * 0.5), (totalDepth * 0.5), (deckHeight + (beamProf.H * 0.5))), totalSpan, totalDepth, 10.0)
    AddMemberExtended(parts, "边跨柱间斜撑", braceProf, P(0, 0, (basePlateT + 80)), P(pitchX, 0, colTop), 14.0)
    AddMemberExtended(parts, "边跨柱间斜撑", braceProf, P(pitchX, 0, (basePlateT + 80)), P(0, 0, colTop), 14.0)

def BuildCrossoverStairBridgeParts(parts, colProf, stringerProf, railProf, totalLength, stairWidth, bridgeHeight, railHeight):
    run = max(1200.0, min((bridgeHeight * 1.15), (totalLength * 0.36)))
    platLen = max(1000.0, (totalLength - (2.0 * run)))
    x1 = run
    x2 = (run + platLen)
    rH = max(railHeight, 1050.0)
    basePlateT = 16.0
    for x in [x1, x2]:
        for y in [0.0, stairWidth]:
            AddMember(parts, "过桥支架立柱", colProf, P(x, y, basePlateT), P(x, y, bridgeHeight))
            AddBasePlate(parts, "过桥柱脚底板", P(x, y, 0), (colProf.H + 100.0), (colProf.B + 100.0), basePlateT)
            AddMember(parts, "过桥护栏立柱", railProf, P(x, y, bridgeHeight), P(x, y, (bridgeHeight + rH)))
        AddMember(parts, "平台横梁", stringerProf, P(x, 0, bridgeHeight), P(x, stairWidth, bridgeHeight))
    for y in [0.0, stairWidth]:
        AddMember(parts, "斜梯梯梁", stringerProf, P(0, y, 0), P(x1, y, bridgeHeight))
        AddMember(parts, "过桥平台纵梁", stringerProf, P(x1, y, bridgeHeight), P(x2, y, bridgeHeight))
        AddMember(parts, "斜梯梯梁", stringerProf, P(x2, y, bridgeHeight), P((x2 + run), y, 0))
        AddMember(parts, "连续扶手管", railProf, P(0, y, rH), P(x1, y, (bridgeHeight + rH)))
        AddMember(parts, "连续扶手管", railProf, P(x1, y, (bridgeHeight + rH)), P(x2, y, (bridgeHeight + rH)))
        AddMember(parts, "连续扶手管", railProf, P(x2, y, (bridgeHeight + rH)), P((x2 + run), y, rH))
    AddBasePlate(parts, "过桥平台花纹钢板", P((((x1 + x2)) * 0.5), (stairWidth * 0.5), (bridgeHeight + (stringerProf.H * 0.5))), platLen, stairWidth, 8.0)
    steps = max(4, int(round((bridgeHeight / 230.0))))
    for s in range(int(1), int(steps), 1):
        t = (float(s) / steps)
        AddBasePlate(parts, "花纹钢踏步板", P((x1 * t), (stairWidth * 0.5), (bridgeHeight * t)), 220.0, (stairWidth - 20.0), 6.0)
        AddBasePlate(parts, "花纹钢踏步板", P((x2 + (run * t)), (stairWidth * 0.5), (bridgeHeight * ((1.0 - t)))), 220.0, (stairWidth - 20.0), 6.0)

def BuildCantileverInspectionPlatformParts(parts, colProf, beamProf, railProf, platLength, cantileverWidth, elevationH, railHeight):
    rH = max(railHeight, 1100.0)
    dropZ = max(600.0, (cantileverWidth * 0.78))
    for x in [0.0, platLength]:
        AddBasePlate(parts, "附壁锚固背板", P(x, 0, elevationH), 260.0, 16.0, 320.0)
        AddBasePlate(parts, "斜撑锚固背板", P(x, 0, (elevationH - dropZ)), 220.0, 16.0, 260.0)
        AddMember(parts, "悬挑挑梁", beamProf, P(x, 0, elevationH), P(x, cantileverWidth, elevationH))
        AddMemberExtended(parts, "悬挑斜撑", colProf, P(x, 0, (elevationH - dropZ)), P(x, (cantileverWidth * 0.78), elevationH), 14.0)
        AddMember(parts, "护栏立柱", railProf, P(x, cantileverWidth, elevationH), P(x, cantileverWidth, (elevationH + rH)))
        AddMember(parts, "护栏立柱", railProf, P(x, 0, elevationH), P(x, 0, (elevationH + rH)))
    AddMember(parts, "平台外边梁", beamProf, P(0, cantileverWidth, elevationH), P(platLength, cantileverWidth, elevationH))
    AddBasePlate(parts, "花纹钢板平台面", P((platLength * 0.5), (cantileverWidth * 0.5), (elevationH + (beamProf.H * 0.5))), platLength, cantileverWidth, 8.0)
    for frac in [0.5, 1.0]:
        rz = (elevationH + (rH * frac))
        AddMember(parts, "安全护栏横杆", railProf, P(0, cantileverWidth, rz), P(platLength, cantileverWidth, rz))
        AddMember(parts, "安全护栏横杆", railProf, P(0, 0, rz), P(0, cantileverWidth, rz))
        AddMember(parts, "安全护栏横杆", railProf, P(platLength, 0, rz), P(platLength, cantileverWidth, rz))

def BuildHeatExchangerRackFrameParts(parts, colProf, beamProf, braceProf, rackLength, rackWidth, totalHeight, lowerTierZ, bayCount):
    bays = max(2, min(4, bayCount))
    pitch = (rackLength / bays)
    z1 = min(max(lowerTierZ, 1600.0), (totalHeight - 1800.0))
    basePlateT = 24.0
    hoistZ = (totalHeight + 950.0)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * pitch)
        for y in [0.0, rackWidth]:
            AddMember(parts, "换热器框架立柱", colProf, P(x, y, basePlateT), P(x, y, hoistZ))
            AddBasePlate(parts, "框架柱脚底板", P(x, y, 0), (colProf.H + 140.0), (colProf.B + 140.0), basePlateT)
        AddMember(parts, "鞍座承重横梁", beamProf, P(x, 0, z1), P(x, rackWidth, z1))
        AddMember(parts, "顶层承重横梁", beamProf, P(x, 0, totalHeight), P(x, rackWidth, totalHeight))
        AddMember(parts, "抽芯吊梁横梁", beamProf, P(x, 0, hoistZ), P(x, rackWidth, hoistZ))
    for y in [0.0, rackWidth]:
        AddMember(parts, "框架纵向连系梁", beamProf, P(0, y, z1), P(rackLength, y, z1))
        AddMember(parts, "框架纵向连系梁", beamProf, P(0, y, totalHeight), P(rackLength, y, totalHeight))
        AddMemberExtended(parts, "柱间交叉斜撑", braceProf, P(0, y, (basePlateT + 100)), P(pitch, y, z1), 14.0)
        AddMemberExtended(parts, "柱间交叉斜撑", braceProf, P(pitch, y, (basePlateT + 100)), P(0, y, z1), 14.0)
    AddMember(parts, "抽芯检修单轨吊梁", beamProf, P((-1600.0), (rackWidth * 0.5), (hoistZ - beamProf.H)), P((rackLength + 600.0), (rackWidth * 0.5), (hoistZ - beamProf.H)))

def BuildFlareStackGuyedTowerParts(parts, legProf, ringProf, webProf, baseWidth, towerHeight, topPlatformW, tierCount):
    halfB = max((baseWidth * 0.5), 900.0)
    halfT = max(450.0, min((halfB * 0.85), ((topPlatformW * 0.5) if (topPlatformW > 400) else (halfB * 0.6))))
    tiers = max(5, min(12, tierCount))
    basePlateT = 24.0
    bot = [P((-halfB), (-halfB), basePlateT), P(halfB, (-halfB), basePlateT), P(halfB, halfB, basePlateT), P((-halfB), halfB, basePlateT)]
    top = [P((-halfT), (-halfT), towerHeight), P(halfT, (-halfT), towerHeight), P(halfT, halfT, towerHeight), P((-halfT), halfT, towerHeight)]
    for c in range(int(0), int(4), 1):
        AddMemberExtended(parts, "火炬塔架斜柱主材", legProf, bot[c], top[c], 20.0)
        AddBasePlate(parts, "塔架柱脚底板", P(bot[c].X, bot[c].Y, 0), (legProf.H + 140.0), (legProf.B + 140.0), basePlateT)
    for t in range(int(0), int(tiers), 1):
        r0 = (float(t) / tiers)
        r1 = (float(((t + 1))) / tiers)
        z0 = (basePlateT + (((towerHeight - basePlateT)) * r0))
        z1 = (basePlateT + (((towerHeight - basePlateT)) * r1))
        w0 = (halfB + (((halfT - halfB)) * r0))
        w1 = (halfB + (((halfT - halfB)) * r1))
        l0 = [P((-w0), (-w0), z0), P(w0, (-w0), z0), P(w0, w0, z0), P((-w0), w0, z0)]
        l1 = [P((-w1), (-w1), z1), P(w1, (-w1), z1), P(w1, w1, z1), P((-w1), w1, z1)]
        for s in range(int(0), int(4), 1):
            n = (((s + 1)) % 4)
            AddMemberExtended(parts, "塔身水平横隔", webProf, l1[s], l1[n], 14.0)
            AddMemberExtended(parts, "塔身斜腹杆", webProf, l0[s], l1[n], 14.0)
    AddBasePlate(parts, "火炬顶部防风平台", P(0, 0, towerHeight), ((halfT * 2.0) + 450.0), ((halfT * 2.0) + 450.0), 14.0)
    AddMember(parts, "火炬筒体导向套管", ringProf, P(0, 0, (towerHeight - 800)), P(0, 0, (towerHeight + 1600)))

def BuildConveyorGalleryTrussParts(parts, chordProf, legProf, webProf, totalSpan, galleryWidth, bottomElevationH, trussDepth, panelCount):
    panels = max(4, min(14, panelCount))
    pitch = (totalSpan / panels)
    th = max(trussDepth, 2200.0)
    zTop = (bottomElevationH + th)
    basePlateT = 22.0
    for x in [0.0, totalSpan]:
        for y in [0.0, galleryWidth]:
            AddMember(parts, "通廊支撑排架柱", legProf, P(x, y, basePlateT), P(x, y, bottomElevationH))
            AddBasePlate(parts, "排架柱脚底板", P(x, y, 0), (legProf.H + 140.0), (legProf.B + 140.0), basePlateT)
        AddMember(parts, "排架横梁", chordProf, P(x, 0, bottomElevationH), P(x, galleryWidth, bottomElevationH))
    for y in [0.0, galleryWidth]:
        AddMember(parts, "通廊桁架下弦杆", chordProf, P(0, y, bottomElevationH), P(totalSpan, y, bottomElevationH))
        AddMember(parts, "通廊桁架上弦杆", chordProf, P(0, y, zTop), P(totalSpan, y, zTop))
        for i in range(int(0), int((panels + 1)), 1):
            x = (i * pitch)
            AddMemberExtended(parts, "通廊竖腹杆", webProf, P(x, y, bottomElevationH), P(x, y, zTop), 14.0)
            if (i < panels):
                AddMemberExtended(parts, "通廊斜腹杆", webProf, P(x, y, bottomElevationH), P((((i + 1)) * pitch), y, zTop), 14.0)
    for i in range(int(0), int((panels + 1)), 1):
        x = (i * pitch)
        AddMember(parts, "通廊底部横梁", webProf, P(x, 0, bottomElevationH), P(x, galleryWidth, bottomElevationH))
        AddMember(parts, "通廊顶部横梁", webProf, P(x, 0, zTop), P(x, galleryWidth, zTop))
    AddBasePlate(parts, "通廊检修走道板", P((totalSpan * 0.5), (galleryWidth * 0.5), (bottomElevationH + (chordProf.H * 0.5))), totalSpan, (galleryWidth - 80.0), 8.0)

def BuildSpaceBarrelVaultTrussParts(parts, chordProf, tieProf, webProf, vaultSpan, vaultLength, eaveHeight, archRise, bayCount):
    arcSegs = 8
    longBays = max(3, min(10, bayCount))
    rise = max(archRise, (vaultSpan * 0.22))
    pitchY = (vaultLength / longBays)
    gridDepth = 700.0
    basePlateT = 20.0
    for iy in range(int(0), int((longBays + 1)), 1):
        y = (iy * pitchY)
        AddMember(parts, "网壳边支承立柱", chordProf, P(0, y, basePlateT), P(0, y, eaveHeight))
        AddMember(parts, "网壳边支承立柱", chordProf, P(vaultSpan, y, basePlateT), P(vaultSpan, y, eaveHeight))
        AddBasePlate(parts, "网壳柱脚底板", P(0, y, 0), (chordProf.H + 120.0), (chordProf.B + 120.0), basePlateT)
        AddBasePlate(parts, "网壳柱脚底板", P(vaultSpan, y, 0), (chordProf.H + 120.0), (chordProf.B + 120.0), basePlateT)
        for ia in range(int(0), int(arcSegs), 1):
            t0 = (float(ia) / arcSegs)
            t1 = (float(((ia + 1))) / arcSegs)
            x0 = (vaultSpan * t0)
            x1 = (vaultSpan * t1)
            z0 = (eaveHeight + (math.sin((math.pi * t0)) * rise))
            z1 = (eaveHeight + (math.sin((math.pi * t1)) * rise))
            AddMember(parts, "拱形下弦杆", chordProf, P(x0, y, z0), P(x1, y, z1))
            AddMember(parts, "拱形上弦杆", tieProf, P(x0, y, (z0 + gridDepth)), P(x1, y, (z1 + gridDepth)))
            AddMemberExtended(parts, "网壳腹杆", webProf, P(x0, y, z0), P(x1, y, (z1 + gridDepth)), 12.0)
    for ia in range(int(0), int((arcSegs + 1)), 1):
        t = (float(ia) / arcSegs)
        x = (vaultSpan * t)
        z = (eaveHeight + (math.sin((math.pi * t)) * rise))
        AddMember(parts, "网壳纵向系杆", webProf, P(x, 0, z), P(x, vaultLength, z))
        AddMember(parts, "网壳纵向系杆", webProf, P(x, 0, (z + gridDepth)), P(x, vaultLength, (z + gridDepth)))

def BuildCrossBracingFrameParts(parts, colProf, tieStrutProf, braceProf, baySpan, colWidth, totalHeight, craneCorbelZ):
    corbelZ = min(max(craneCorbelZ, (totalHeight * 0.55)), (totalHeight - 800.0))
    basePlateT = 24.0
    halfColH = (colProf.H * 0.5)
    AddMember(parts, "厂房左主柱", colProf, P(0, 0, basePlateT), P(0, 0, totalHeight))
    AddMember(parts, "厂房右主柱", colProf, P(baySpan, 0, basePlateT), P(baySpan, 0, totalHeight))
    AddColumnBaseWithStiffeners(parts, P(0, 0, 0), colProf, basePlateT, 140.0, "柱脚底板")
    AddColumnBaseWithStiffeners(parts, P(baySpan, 0, 0), colProf, basePlateT, 140.0, "柱脚底板")
    AddMember(parts, "柱顶刚性系杆", tieStrutProf, P((halfColH - 2.0), 0, (totalHeight - (tieStrutProf.H * 0.5))), P(((baySpan - halfColH) + 2.0), 0, (totalHeight - (tieStrutProf.H * 0.5))))
    AddMember(parts, "中部刚性系杆", tieStrutProf, P((halfColH - 2.0), 0, corbelZ), P(((baySpan - halfColH) + 2.0), 0, corbelZ))
    AddMemberExtended(parts, "下柱交叉斜撑", braceProf, P(0, 0, 200.0), P(baySpan, 0, corbelZ), 25.0)
    AddMemberExtended(parts, "下柱交叉斜撑", braceProf, P(baySpan, 0, 200.0), P(0, 0, corbelZ), 25.0)
    lowGusset = max(260.0, (braceProf.H * 2.6))
    AddBasePlate(parts, "交叉节点连接板", P((baySpan * 0.5), 0, ((((corbelZ + 200.0) - lowGusset)) * 0.5)), lowGusset, 16, lowGusset)
    topStrutZ = (totalHeight - (tieStrutProf.H * 0.5))
    AddMemberExtended(parts, "上柱交叉斜撑", braceProf, P(0, 0, corbelZ), P(baySpan, 0, topStrutZ), 25.0)
    AddMemberExtended(parts, "上柱交叉斜撑", braceProf, P(baySpan, 0, corbelZ), P(0, 0, topStrutZ), 25.0)
    upGusset = max(240.0, (braceProf.H * 2.3))
    AddBasePlate(parts, "交叉节点连接板", P((baySpan * 0.5), 0, ((((corbelZ + topStrutZ) - upGusset)) * 0.5)), upGusset, 14, upGusset)



def Round3_SingleSlopePortalFrame(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    hR = (ht + max(subH, (sp * 0.08)))
    AddMember(parts, "低侧刚架柱", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddMember(parts, "高侧刚架柱", colProf, P(sp, 0, plateT), P(sp, 0, hR))
    AddMember(parts, "单坡屋面斜梁", beamProf, P(0, 0, ht), P(sp, 0, hR))
    AddBasePlate(parts, "柱脚底板", P(0, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)
    AddBasePlate(parts, "柱脚底板", P(sp, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)

def Round3_HighLowSpanPortalFrame(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    midX = (sp * 0.58)
    lowH = (ht * 0.72)
    ridge = (ht + max(subH, (midX * 0.08)))
    AddMember(parts, "高跨边柱", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddMember(parts, "高低跨中柱", colProf, P(midX, 0, plateT), P(midX, 0, ht))
    AddMember(parts, "低跨边柱", colProf, P(sp, 0, plateT), P(sp, 0, lowH))
    AddMember(parts, "高跨屋面斜梁", beamProf, P(0, 0, ht), P((midX * 0.5), 0, ridge))
    AddMember(parts, "高跨屋面斜梁", beamProf, P((midX * 0.5), 0, ridge), P(midX, 0, ht))
    AddMember(parts, "低跨屋面斜梁", beamProf, P(midX, 0, (lowH + 300.0)), P(sp, 0, lowH))
    for x in [0.0, midX, sp]:
        AddBasePlate(parts, "柱脚底板", P(x, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)

def Round3_CranePortalFrame(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    ridge = (ht + max(subH, (sp * 0.08)))
    AddMember(parts, "刚架边柱", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddMember(parts, "刚架边柱", colProf, P(sp, 0, plateT), P(sp, 0, ht))
    AddMember(parts, "刚架屋面斜梁", beamProf, P(0, 0, ht), P((sp * 0.5), 0, ridge))
    AddMember(parts, "刚架屋面斜梁", beamProf, P((sp * 0.5), 0, ridge), P(sp, 0, ht))
    AddBasePlate(parts, "柱脚底板", P(0, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)
    AddBasePlate(parts, "柱脚底板", P(sp, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)
    if (p.StructureType == 'CranePortalFrame'):
        cz = (ht * 0.68)
        AddMember(parts, "吊车牛腿", beamProf, P(0, 0, cz), P(750, 0, cz))
        AddMember(parts, "吊车牛腿", beamProf, P(sp, 0, cz), P((sp - 750), 0, cz))
    else:
        sw = (sp * 0.24)
        sh = max(900.0, (ht * 0.16))
        zB = (ridge - ((((sw * 0.5)) * ((ridge - ht))) / ((sp * 0.5))))
        AddMember(parts, "天窗立柱", braceProf, P(((sp * 0.5) - (sw * 0.5)), 0, zB), P(((sp * 0.5) - (sw * 0.5)), 0, (zB + sh)))
        AddMember(parts, "天窗立柱", braceProf, P(((sp * 0.5) + (sw * 0.5)), 0, zB), P(((sp * 0.5) + (sw * 0.5)), 0, (zB + sh)))
        AddMember(parts, "天窗屋脊梁", braceProf, P(((sp * 0.5) - (sw * 0.5)), 0, (zB + sh)), P(((sp * 0.5) + (sw * 0.5)), 0, (zB + sh)))

def Round3_GableEndColumn(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "山墙抗风柱", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddBasePlate(parts, "柱脚底板", Point3d.Origin, (colProf.H + 100), (colProf.B + 100), plateT)

def Round3_WallGirtBeam(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    rows = max(2, min(4, bays))
    rowStep = max(900.0, (ht / rows))
    for r in range(int(0), int(rows), 1):
        z = (r * rowStep)
        AddMember(parts, "墙梁/檩条", beamProf, P(0, 0, z), P(sp, 0, z))
        AddBasePlate(parts, "墙梁端部连接板", P(10, 0, (z - (beamProf.H * 0.5))), 20, max(140.0, (beamProf.B + 60.0)), max(120.0, beamProf.H))
        AddBasePlate(parts, "墙梁端部连接板", P((sp - 10), 0, (z - (beamProf.H * 0.5))), 20, max(140.0, (beamProf.B + 60.0)), max(120.0, beamProf.H))
    topZ = (((rows - 1)) * rowStep)
    if (topZ > 200.0):
        AddMember(parts, "墙梁竖向拉条", braceProf, P((sp * 0.5), 0, 0), P((sp * 0.5), 0, topZ))

def Round3_LongitudinalTieStrut(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "纵向系杆", beamProf, Point3d.Origin, P(sp, 0, 0))
    flgW = max(160.0, (beamProf.B + 80.0))
    flgH = max(160.0, (beamProf.H + 80.0))
    AddBasePlate(parts, "系杆端板", P((plateT * 0.5), 0, ((-flgH) * 0.5)), plateT, flgW, flgH)
    AddBasePlate(parts, "系杆端板", P((sp - (plateT * 0.5)), 0, ((-flgH) * 0.5)), plateT, flgW, flgH)
    AddBasePlate(parts, "系杆加劲环", P((sp * 0.5), 0, ((-beamProf.H) * 0.6)), 40.0, (beamProf.B + 36.0), (beamProf.H * 1.2))

def Round3_SagRodBracing(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    rodProf = (SectionCatalogService.TryFindByName("D12") if SectionCatalogService.TryFindByName("D12") is not None else braceProf)
    tbHalf = min(120.0, (sp * 0.08))
    AddMember(parts, "圆钢拉条", rodProf, Point3d.Origin, P(((sp * 0.5) - tbHalf), 0, 0))
    AddMember(parts, "圆钢拉条", rodProf, P(((sp * 0.5) + tbHalf), 0, 0), P(sp, 0, 0))
    AddBasePlate(parts, "花篮螺栓套筒", P((sp * 0.5), 0, (-18.0)), (tbHalf * 2.0), 36.0, 36.0)
    AddBasePlate(parts, "拉条端垫板", P(6.0, 0, (-35.0)), 12.0, 70.0, 70.0)
    AddBasePlate(parts, "拉条端垫板", P((sp - 6.0), 0, (-35.0)), 12.0, 70.0, 70.0)
    diagDrop = min(600.0, max(250.0, (wd * 0.25)))
    AddMember(parts, "檐口斜拉条", rodProf, P((sp * 0.25), 0, 0), P((sp * 0.5), 0, diagDrop))
    AddMember(parts, "檐口斜拉条", rodProf, P((sp * 0.75), 0, 0), P((sp * 0.5), 0, diagDrop))

def Round3_RoofSteelGutter(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    gutW = max(300.0, min(800.0, (wd if (wd > 100.0) else 450.0)))
    gutH = max(180.0, min(500.0, (ht if ((ht > 100.0) and (ht < 800.0)) else 260.0)))
    gutT = max(4.0, min(10.0, (plateT * 0.5)))
    AddBasePlate(parts, "天沟底板", P((sp * 0.5), 0, 0), sp, gutW, gutT)
    AddBasePlate(parts, "天沟左侧壁", P((sp * 0.5), (((-gutW) * 0.5) + (gutT * 0.5)), gutT), sp, gutT, gutH)
    AddBasePlate(parts, "天沟右侧壁", P((sp * 0.5), ((gutW * 0.5) - (gutT * 0.5)), gutT), sp, gutT, gutH)
    clips = max(2, min(8, bays))
    for c in range(int(0), int((clips + 1)), 1):
        x = ((sp * c) / clips)
        AddBasePlate(parts, "天沟托架肋", P(x, 0, (-45.0)), 20.0, (gutW + 60.0), 45.0)
    AddBasePlate(parts, "落水口短管", P((sp * 0.5), 0, (-180.0)), 140.0, 140.0, 180.0)

def Round3_CompositeFloorBeam(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "组合楼面钢梁", beamProf, Point3d.Origin, P(sp, 0, 0))
    studZ = (beamProf.H * 0.5)
    studOffY = max(25.0, (beamProf.B * 0.22))
    studs = max(4, min(16, int(((sp / 350.0)))))
    for s in range(int(1), int((studs + 1)), 1):
        x = ((sp * s) / ((studs + 1)))
        AddBasePlate(parts, "抗剪栓钉", P(x, (-studOffY), studZ), 19.0, 19.0, 100.0)
        AddBasePlate(parts, "抗剪栓钉", P(x, studOffY, studZ), 19.0, 19.0, 100.0)
    tabH = max(120.0, (beamProf.H * 0.72))
    AddBasePlate(parts, "梁端抗剪连接板", P((plateT * 0.5), 0, ((-tabH) * 0.5)), plateT, (beamProf.B * 0.6), tabH)
    AddBasePlate(parts, "梁端抗剪连接板", P((sp - (plateT * 0.5)), 0, ((-tabH) * 0.5)), plateT, (beamProf.B * 0.6), tabH)

def Round3_RoofHorizontalBracing(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "屋面交叉支撑", braceProf, P(0, 0, 0), P(sp, wd, 0))
    AddMember(parts, "屋面交叉支撑", braceProf, P(0, wd, 0), P(sp, 0, 0))

def Round3_KneeBraceStrut(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "隅撑", braceProf, Point3d.Origin, P((sp * 0.707), 0, (sp * 0.707)))

def Round3_EccentricBracedFrame(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    ecc = ((sp * 0.10) if (p.StructureType == 'EccentricBracedFrame') else 0.0)
    AddMember(parts, "框架柱", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddMember(parts, "框架柱", colProf, P(sp, 0, plateT), P(sp, 0, ht))
    AddMember(parts, "框架横梁", beamProf, P(0, 0, ht), P(sp, 0, ht))
    AddMemberExtended(parts, "抗震斜支撑", braceProf, P(0, 0, plateT), P(((sp * 0.5) - ecc), 0, ht), 15.0)
    AddMemberExtended(parts, "抗震斜支撑", braceProf, P(sp, 0, plateT), P(((sp * 0.5) + ecc), 0, ht), 15.0)
    AddBasePlate(parts, "柱脚底板", P(0, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)
    AddBasePlate(parts, "柱脚底板", P(sp, 0, 0), (colProf.H + 120), (colProf.B + 120), plateT)

def Round3_OutriggerTruss(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    coreW = (sp * 0.28)
    armPanels = max(2, bays)
    armStep = (((sp - coreW)) / armPanels)
    AddMember(parts, "核心筒内边界柱", colProf, P(0, 0, ((-ht) * 0.25)), P(0, 0, (ht * 1.25)))
    AddMember(parts, "核心筒外边界柱", colProf, P(coreW, 0, ((-ht) * 0.25)), P(coreW, 0, (ht * 1.25)))
    AddMember(parts, "核心筒锚固弦杆", beamProf, P(0, 0, 0), P(coreW, 0, 0))
    AddMember(parts, "核心筒锚固弦杆", beamProf, P(0, 0, ht), P(coreW, 0, ht))
    AddMemberExtended(parts, "核心筒交叉锚固撑", braceProf, P(0, 0, 0), P(coreW, 0, ht), 12.0)
    AddMemberExtended(parts, "核心筒交叉锚固撑", braceProf, P(0, 0, ht), P(coreW, 0, 0), 12.0)
    AddMember(parts, "伸臂下弦杆", beamProf, P(coreW, 0, 0), P(sp, 0, 0))
    AddMember(parts, "伸臂上弦杆", beamProf, P(coreW, 0, ht), P(sp, 0, ht))
    for i in range(int(0), int(armPanels), 1):
        x0 = (coreW + (i * armStep))
        x1 = (x0 + armStep)
        if (i > 0):
            AddMember(parts, "伸臂竖腹杆", colProf, P(x0, 0, 0), P(x0, 0, ht))
        AddMemberExtended(parts, "伸臂受拉斜腹杆", braceProf, P(x0, 0, ht), P(x1, 0, 0), 12.0)
    AddMember(parts, "外框巨柱", colProf, P(sp, 0, ((-ht) * 0.25)), P(sp, 0, (ht * 1.25)))

def Round3_BeltTruss(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    nxB = max(3, bays)
    nyB = max(2, min(4, bays))
    dxB = (sp / nxB)
    dyB = (wd / nyB)
    for cx in [0.0, sp]:
        for cy in [0.0, wd]:
            AddMember(parts, "腰桁架角柱", colProf, P(cx, cy, ((-ht) * 0.15)), P(cx, cy, (ht * 1.15)))
    for yFace in [0.0, wd]:
        AddMember(parts, "腰桁架下弦", beamProf, P(0, yFace, 0), P(sp, yFace, 0))
        AddMember(parts, "腰桁架上弦", beamProf, P(0, yFace, ht), P(sp, yFace, ht))
        for i in range(int(0), int(nxB), 1):
            x0 = (i * dxB)
            x1 = (((i + 1)) * dxB)
            if (i > 0):
                AddMember(parts, "腰桁架竖杆", colProf, P(x0, yFace, 0), P(x0, yFace, ht))
            AddMemberExtended(parts, "腰桁架斜腹杆", braceProf, P(x0, yFace, (0 if ((i % 2) == 0) else ht)), P(x1, yFace, (ht if ((i % 2) == 0) else 0)), 10.0)
    for xFace in [0.0, sp]:
        AddMember(parts, "腰桁架下弦", beamProf, P(xFace, 0, 0), P(xFace, wd, 0))
        AddMember(parts, "腰桁架上弦", beamProf, P(xFace, 0, ht), P(xFace, wd, ht))
        for j in range(int(0), int(nyB), 1):
            y0 = (j * dyB)
            y1 = (((j + 1)) * dyB)
            if (j > 0):
                AddMember(parts, "腰桁架竖杆", colProf, P(xFace, y0, 0), P(xFace, y0, ht))
            AddMemberExtended(parts, "腰桁架斜腹杆", braceProf, P(xFace, y0, (0 if ((j % 2) == 0) else ht)), P(xFace, y1, (ht if ((j % 2) == 0) else 0)), 10.0)

def Round3_TransferTruss(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    panels = max(3, min(6, bays))
    step = (sp / panels)
    AddMember(parts, "转换桁架重型下弦", colProf, P(0, 0, 0), P(sp, 0, 0))
    AddMember(parts, "转换桁架重型上弦", colProf, P(0, 0, ht), P(sp, 0, ht))
    AddMember(parts, "转换端支座柱", colProf, P(0, 0, ((-ht) * 0.35)), P(0, 0, ht))
    AddMember(parts, "转换端支座柱", colProf, P(sp, 0, ((-ht) * 0.35)), P(sp, 0, ht))
    for i in range(int(0), int(panels), 1):
        x0 = (i * step)
        x1 = (((i + 1)) * step)
        xm = (0.5 * ((x0 + x1)))
        if (i > 0):
            AddMember(parts, "转换桁架竖腹杆", colProf, P(x0, 0, 0), P(x0, 0, ht))
            AddBasePlate(parts, "转换节点加劲板", P(x0, 0, (ht - 120.0)), 260.0, (colProf.B + 80.0), 240.0)
        AddMemberExtended(parts, "转换重型斜腹杆", braceProf, P(x0, 0, 0), P(xm, 0, ht), 14.0)
        AddMemberExtended(parts, "转换重型斜腹杆", braceProf, P(x1, 0, 0), P(xm, 0, ht), 14.0)
        AddMember(parts, "被托上部转换柱", colProf, P(xm, 0, ht), P(xm, 0, (ht * 1.45)))

def Round3_DiagonalSquarePyramidGrid(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    gx = max(2, min(6, bays))
    gy = max(2, min(4, bays))
    dx = (sp / gx)
    dy = (wd / gy)
    gh = max(subH, 1200.0)
    for ix in range(int(0), int((gx + 1)), 1):
        AddMember(parts, "斜放网架上弦", beamProf, P((ix * dx), 0, gh), P((ix * dx), wd, gh))
    for iy in range(int(0), int((gy + 1)), 1):
        AddMember(parts, "斜放网架上弦", beamProf, P(0, (iy * dy), gh), P(sp, (iy * dy), gh))
    for ix in range(int(0), int(gx), 1):
        for iy in range(int(0), int(gy), 1):
            bot = P((((ix + 0.5)) * dx), (((iy + 0.5)) * dy), 0)
            AddMemberExtended(parts, "斜放四角锥腹杆", braceProf, bot, P((ix * dx), (iy * dy), gh), 10.0)
            AddMemberExtended(parts, "斜放四角锥腹杆", braceProf, bot, P((((ix + 1)) * dx), (iy * dy), gh), 10.0)
            AddMemberExtended(parts, "斜放四角锥腹杆", braceProf, bot, P((ix * dx), (((iy + 1)) * dy), gh), 10.0)
            AddMemberExtended(parts, "斜放四角锥腹杆", braceProf, bot, P((((ix + 1)) * dx), (((iy + 1)) * dy), gh), 10.0)
            if (((ix + 1) < gx) and ((iy + 1) < gy)):
                AddMember(parts, "斜放网架45°下弦", colProf, bot, P((((ix + 1.5)) * dx), (((iy + 1.5)) * dy), 0))
            if (((ix + 1) < gx) and ((iy - 1) >= 0)):
                AddMember(parts, "斜放网架45°下弦", colProf, bot, P((((ix + 1.5)) * dx), (((iy - 0.5)) * dy), 0))

def Round3_TriangularPyramidGrid(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    gx = max(2, min(6, bays))
    gy = max(2, min(4, bays))
    dx = (sp / gx)
    dy = (wd / gy)
    gh = max(subH, 1200.0)
    topPts = np.empty(((gx + 1), (gy + 1),), dtype=object)
    for iy in range(int(0), int((gy + 1)), 1):
        xShift = ((dx * 0.5) if (((iy % 2) == 1)) else 0.0)
        for ix in range(int(0), int((gx + 1)), 1):
            topPts[ix, iy] = P(((ix * dx) + xShift), (iy * dy), gh)
    for iy in range(int(0), int((gy + 1)), 1):
        for ix in range(int(0), int(gx), 1):
            AddMember(parts, "三角锥上弦横杆", beamProf, topPts[ix, iy], topPts[(ix + 1), iy])
    botPts = np.empty((gx, gy,), dtype=object)
    for iy in range(int(0), int(gy), 1):
        for ix in range(int(0), int(gx), 1):
            a = topPts[ix, iy]
            bPt = topPts[(ix + 1), iy]
            c = (topPts[ix, (iy + 1)] if (((iy % 2) == 0)) else topPts[(ix + 1), (iy + 1)])
            AddMember(parts, "三角锥上弦斜杆", beamProf, a, c)
            AddMember(parts, "三角锥上弦斜杆", beamProf, bPt, c)
            apex = P(((((a.X + bPt.X) + c.X)) / 3.0), ((((a.Y + bPt.Y) + c.Y)) / 3.0), 0.0)
            botPts[ix, iy] = apex
            AddMemberExtended(parts, "三角锥斜腹杆", braceProf, apex, a, 10.0)
            AddMemberExtended(parts, "三角锥斜腹杆", braceProf, apex, bPt, 10.0)
            AddMemberExtended(parts, "三角锥斜腹杆", braceProf, apex, c, 10.0)
    for iy in range(int(0), int(gy), 1):
        for ix in range(int(0), int(gx), 1):
            if ((ix + 1) < gx):
                AddMember(parts, "三角锥下弦", colProf, botPts[ix, iy], botPts[(ix + 1), iy])
            if ((iy + 1) < gy):
                AddMember(parts, "三角锥下弦", colProf, botPts[ix, iy], botPts[ix, (iy + 1)])

def Round3_HoneycombSpaceGrid(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    nxH = max(2, min(4, bays))
    nyH = max(2, min(3, bays))
    gh = max(subH, 1200.0)
    rx = (sp / (((nxH * 1.65) + 0.5)))
    ry = (wd / (((nyH * 1.80) + 0.5)))
    centers = np.empty((nxH, nyH,), dtype=object)
    for iy in range(int(0), int(nyH), 1):
        for ix in range(int(0), int(nxH), 1):
            cx = ((((ix * 1.55) + 0.85)) * rx)
            cy = (((((iy * 1.75) + ((0.875 if (((ix % 2) == 1)) else 0.0))) + 0.9)) * ry)
            bot = P(cx, cy, 0.0)
            centers[ix, iy] = bot
            hex = np.empty((6,), dtype=object)
            for k in range(int(0), int(6), 1):
                ang = ((math.pi / 3.0) * k)
                hex[k] = P((cx + (rx * math.cos(ang))), (cy + (ry * math.sin(ang))), gh)
            for k in range(int(0), int(6), 1):
                AddMember(parts, "蜂窝六边形上弦", beamProf, hex[k], hex[(((k + 1)) % 6)])
                AddMemberExtended(parts, "蜂窝辐射斜腹杆", braceProf, bot, hex[k], 10.0)
    for iy in range(int(0), int(nyH), 1):
        for ix in range(int(0), int(nxH), 1):
            if ((ix + 1) < nxH):
                AddMember(parts, "蜂窝三角形下弦", colProf, centers[ix, iy], centers[(ix + 1), iy])
            if ((iy + 1) < nyH):
                AddMember(parts, "蜂窝三角形下弦", colProf, centers[ix, iy], centers[ix, (iy + 1)])

def Round3_SphericalDomeShell(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    r = (sp * 0.5)
    segs = 10
    for i in range(int(0), int(segs), 1):
        a0 = (((2.0 * math.pi) * i) / segs)
        a1 = (((2.0 * math.pi) * ((i + 1))) / segs)
        p0 = P((r * math.cos(a0)), (r * math.sin(a0)), 0)
        p1 = P((r * math.cos(a1)), (r * math.sin(a1)), 0)
        mid = P(((r * 0.55) * math.cos(a0)), ((r * 0.55) * math.sin(a0)), (ht * 0.72))
        AddMember(parts, "网壳环杆", beamProf, p0, p1)
        AddMember(parts, "网壳主肋", colProf, p0, mid)
        AddMember(parts, "网壳顶肋", braceProf, mid, P(0, 0, ht))

def Round3_BeamStringStructure(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    segs = max(4, bays)
    sag = max(subH, (ht * 0.5))
    for i in range(int(0), int(segs), 1):
        x0 = ((sp * i) / segs)
        x1 = ((sp * ((i + 1))) / segs)
        zT0 = (sag + ((ht * 0.5) * math.sin(((math.pi * i) / segs))))
        zT1 = (sag + ((ht * 0.5) * math.sin(((math.pi * ((i + 1))) / segs))))
        zB0 = (sag * ((1.0 - math.sin(((math.pi * i) / segs)))))
        zB1 = (sag * ((1.0 - math.sin(((math.pi * ((i + 1))) / segs)))))
        AddMember(parts, "张弦梁上弦拱梁", beamProf, P(x0, 0, zT0), P(x1, 0, zT1))
        AddMember(parts, "下弦高强拉索", braceProf, P(x0, 0, zB0), P(x1, 0, zB1))
        if (i > 0):
            AddMember(parts, "竖向撑杆", colProf, P(x0, 0, zB0), P(x0, 0, zT0))

def Round3_TriangularPipeTruss(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    topW = max(wd, 1200.0)
    botW = (0.0 if (p.StructureType == 'TriangularPipeTruss') else (topW * 0.65))
    AddMember(parts, "上弦管", beamProf, P(0, ((-topW) * 0.5), ht), P(sp, ((-topW) * 0.5), ht))
    AddMember(parts, "上弦管", beamProf, P(0, (topW * 0.5), ht), P(sp, (topW * 0.5), ht))
    if (botW < 10.0):
        AddMember(parts, "下弦管", colProf, P(0, 0, 0), P(sp, 0, 0))
    else:
        AddMember(parts, "下弦管", colProf, P(0, ((-botW) * 0.5), 0), P(sp, ((-botW) * 0.5), 0))
        AddMember(parts, "下弦管", colProf, P(0, (botW * 0.5), 0), P(sp, (botW * 0.5), 0))
    step = (sp / bays)
    for i in range(int(0), int(bays), 1):
        AddMemberExtended(parts, "斜腹杆", braceProf, P((i * step), ((-botW) * 0.5), 0), P((((i + 1)) * step), ((-topW) * 0.5), ht), 10.0)
        AddMemberExtended(parts, "斜腹杆", braceProf, P((i * step), (botW * 0.5), 0), P((((i + 1)) * step), (topW * 0.5), ht), 10.0)

def Round3_AFrameSubstationGantry(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    hs = max((wd * 0.5), 900.0)
    for x in [0.0, sp]:
        AddMember(parts, "人字柱斜肢", colProf, P(x, (-hs), plateT), P(x, 0, ht))
        AddMember(parts, "人字柱斜肢", colProf, P(x, hs, plateT), P(x, 0, ht))
        AddBasePlate(parts, "柱脚底板", P(x, (-hs), 0), (colProf.H + 120), (colProf.B + 120), plateT)
        AddBasePlate(parts, "柱脚底板", P(x, hs, 0), (colProf.H + 120), (colProf.B + 120), plateT)
    AddMember(parts, "构架横梁", beamProf, P(0, 0, (ht * 0.82)), P(sp, 0, (ht * 0.82)))

def Round3_BillboardTrafficPole(parts, p, colProf, beamProf, braceProf, span, len, h, subH):
    sp = max(span, 600.0)
    wd = max(len, 300.0)
    ht = max(h, 300.0)
    plateT = 20.0
    bays = max(2, min(8, (p.BayCount if (p.BayCount > 0) else 4)))
    AddMember(parts, "主立杆", colProf, P(0, 0, plateT), P(0, 0, ht))
    AddBasePlate(parts, "杆脚法兰底板", Point3d.Origin, (colProf.H + 200), (colProf.B + 200), 28.0)
    AddMember(parts, "悬臂横杆", beamProf, P(0, 0, (ht * 0.85)), P(sp, 0, (ht * 0.85)))
    AddMember(parts, "斜撑", braceProf, P(0, 0, (ht * 0.65)), P((sp * 0.35), 0, (ht * 0.85)))

ROUND3 = {
    'SingleSlopePortalFrame': Round3_SingleSlopePortalFrame,
    'HighLowSpanPortalFrame': Round3_HighLowSpanPortalFrame,
    'CranePortalFrame': Round3_CranePortalFrame,
    'SkylightPortalFrame': Round3_CranePortalFrame,
    'GableEndColumn': Round3_GableEndColumn,
    'WallGirtBeam': Round3_WallGirtBeam,
    'LongitudinalTieStrut': Round3_LongitudinalTieStrut,
    'SagRodBracing': Round3_SagRodBracing,
    'RoofSteelGutter': Round3_RoofSteelGutter,
    'CompositeFloorBeam': Round3_CompositeFloorBeam,
    'RoofHorizontalBracing': Round3_RoofHorizontalBracing,
    'KneeBraceStrut': Round3_KneeBraceStrut,
    'EccentricBracedFrame': Round3_EccentricBracedFrame,
    'BucklingRestrainedBraceFrame': Round3_EccentricBracedFrame,
    'OutriggerTruss': Round3_OutriggerTruss,
    'BeltTruss': Round3_BeltTruss,
    'TransferTruss': Round3_TransferTruss,
    'DiagonalSquarePyramidGrid': Round3_DiagonalSquarePyramidGrid,
    'TriangularPyramidGrid': Round3_TriangularPyramidGrid,
    'HoneycombSpaceGrid': Round3_HoneycombSpaceGrid,
    'SphericalDomeShell': Round3_SphericalDomeShell,
    'BeamStringStructure': Round3_BeamStringStructure,
    'TriangularPipeTruss': Round3_TriangularPipeTruss,
    'TrapezoidalPipeTruss': Round3_TriangularPipeTruss,
    'AFrameSubstationGantry': Round3_AFrameSubstationGantry,
    'BillboardTrafficPole': Round3_BillboardTrafficPole,
}
def BuildSafetyCagedLadderParts(parts,stileProf,hoopProf,rungProf,ladderWidth,cageDepth,climbHeight,cageStartZ):
    w=max(ladderWidth,500.);h=max(climbHeight,2600.);topExt=1100.
    pipeStile=section("P48x3.5");pipeRung=section("P32x3.2")
    for x in (0,w):
        AddMember(parts,"直梯侧立管",pipeStile,P(x,0,12),P(x,0,h+topExt))
        AddBasePlate(parts,"直梯柱脚底板",P(x,0,0),120,120,12)
    for i in range(1,max(4,int(h/300.))+1):AddMember(parts,"直梯踏棍",pipeRung,P(0,0,i*300),P(w,0,i*300))
    startZ=min(max(cageStartZ,2000),h-400);cr=max(cageDepth/2,350);cx=w/2;cy=-cr*.85
    hoops=min(6,max(2,int((h+topExt-startZ)/1100)+1))
    angles=[.15*math.pi-1.3*math.pi*k/8 for k in range(9)]
    for j in range(hoops):
        hz=startZ+(h+topExt-startZ)*j/max(1,hoops-1)
        hp=[P(cx+cr*math.cos(angles[0]+(angles[-1]-angles[0])*i/24),cy+cr*math.sin(angles[0]+(angles[-1]-angles[0])*i/24),hz) for i in range(25)]
        AddContinuousMember(parts,"护笼横箍",pipeRung,hp,0.,True,False)
        if P(w,0,hz).DistanceTo(hp[0])>20:AddMember(parts,"护笼横箍接头",pipeRung,P(w,0,hz),hp[0])
        if P(0,0,hz).DistanceTo(hp[-1])>20:AddMember(parts,"护笼横箍接头",pipeRung,hp[-1],P(0,0,hz))
    for k in range(1,8,2):
        ang=angles[k];x=cx+cr*math.cos(ang);y=cy+cr*math.sin(ang)
        AddMember(parts,"护笼纵向立杆",pipeRung,P(x,y,startZ),P(x,y,h+topExt))

def BuildArcLocal(parts,sec,radius,sweepDeg):
    if sec.HasTaperedChannel:
        a=math.radians(sweepDeg)
        add(parts,"弧形型钢",sec.Name,circular_tapered_channel(sec,radius,sweepDeg),P(radius,0,0),P(radius*math.cos(a),radius*math.sin(a),0),"sweep")
        return
    r=max(radius,20.);a=math.radians(min(360,max(1,sweepDeg)))
    n=max(12,math.ceil(a/(2*math.acos(1-min(.1,r/2)/r))))
    path=[P(r*math.cos(a*i/n),r*math.sin(a*i/n),0) for i in range(n+1)]
    add(parts,"弧形型钢",sec.Name,sweep_profile(sec,path,a>=2*math.pi-.02),path[0],path[-1],"sweep")
def BuildSpiralLocal(parts,sec,axisHeight,radius,turns):
    r=max(radius,1);turns=max(.05,turns);h=max(axisHeight,1);a=turns*2*math.pi
    n=max(24,math.ceil(a/(2*math.acos(1-min(.1,r/2)/r))))
    if n>20000:raise ValueError("螺旋圈数过大，超出离线几何预算")
    path=[P(r*math.cos(a*i/n),r*math.sin(a*i/n),h*i/n) for i in range(n+1)]
    add(parts,"螺旋型钢",sec.Name,sweep_profile(sec,path),path[0],path[-1],"sweep")

# ==================== Missing core native builders (commit cfeeb8b) ====================
def BuildVesselSupportParts(parts, colProf, webProf, ribProf, vesselDia, saddleWidth, centerHeight, wrapAngleDeg):
    r=max(vesselDia*.5,500.0);w=max(saddleWidth,300.0);h=max(centerHeight,r*.65);baseT=24.0
    halfAngle=min(max(wrapAngleDeg,90.0),150.0)*.5*math.pi/180.0
    arcHalfSpan=r*math.sin(halfAngle);baseW=max(r*1.55,arcHalfSpan*2.04)
    AddBasePlate(parts,"鞍座底板",P(0,0,0),baseW,w,baseT)
    arcSegs=16
    webPoly=[(-arcHalfSpan,baseT),(arcHalfSpan,baseT)]
    for i in range(arcSegs,-1,-1):
        a=-math.pi*.5-halfAngle+(2.0*halfAngle*i/arcSegs)
        px=r*math.cos(a);pz=max(baseT+40.0,h+r*math.sin(a))
        webPoly.append((px,pz))
    solid=plate_xz(webPoly,20.0,P.Origin)
    add(parts,"鞍座主腹板",f"PL20x{arcHalfSpan*2.0:.0f}",solid,P(-arcHalfSpan,0,baseT),P(arcHalfSpan,0,baseT),"plate")
    for i in (-1,0,1):
        x=i*(arcHalfSpan*.58)
        zArc=h-math.sqrt(max(0.0,r*r-x*x));ribH=max(40.0,zArc-baseT)
        AddBasePlate(parts,"竖向加劲肋",P(x,0,baseT),16.0,w*.88,ribH)
    arcPts=[]
    for i in range(arcSegs+1):
        a=-math.pi*.5-halfAngle+(2.0*halfAngle*i/arcSegs)
        arcPts.append(P(r*math.cos(a),0,h+r*math.sin(a)))
    AddContinuousMember(parts,"弧形鞍面板",webProf,arcPts,0.0,smooth=True,closed=False)

def BuildVerticalVesselSkirtParts(parts, shellRefProf, ringRefProf, gussetRefProf, skirtOuterDia, baseRingWidth, skirtHeight, manholeDia, gussetCount):
    rOut=max(skirtOuterDia*.5,450.0)
    wallT=max(14.0,min(32.0,shellRefProf.Tw*2.0))
    rIn=max(100.0,rOut-wallT);ringW=max(baseRingWidth,180.0);baseRingT=28.0;chairH=260.0
    baseRing=cylinder_axis(P(0,0,0),P(0,0,baseRingT),rOut+ringW*.65)
    innerR=max(50.0,rIn-ringW*.35)
    innerCut=cylinder_axis(P(0,0,-5.0),P(0,0,baseRingT+5.0),innerR)
    baseRing=checked(baseRing-innerCut,"底环板切除")
    add(parts,"地脚螺栓底环板",f"PL{baseRingT:.0f}x{ringW:.0f}",baseRing,P.Origin,P(0,0,baseRingT),"plate")
    skirtShell=cylinder_axis(P(0,0,0),P(0,0,skirtHeight),rOut)
    shellCore=cylinder_axis(P(0,0,-5.0),P(0,0,skirtHeight+5.0),rIn)
    skirtShell=checked(skirtShell-shellCore,"裙座筒体切除")
    holeR=min(max(manholeDia*.5,180.0),min(rOut*.45,skirtHeight*.22))
    holeZ=max(chairH+holeR+150.0,skirtHeight*.38)
    holeCut=cylinder_axis(P(rOut*.5-rOut*1.2,0,holeZ),P(rOut*.5+rOut*1.2,0,holeZ),holeR)
    try:
        cut=skirtShell-holeCut
        if cut.status()==Error.NoError and not cut.is_empty() and math.isfinite(cut.volume()) and cut.volume()>1e-9:
            skirtShell=cut
    except Exception:
        pass
    add(parts,"裙座圆筒体",f"DN{skirtOuterDia:.0f}x{wallT:.0f}",skirtShell,P(0,0,baseRingT),P(0,0,skirtHeight),"plate")
    chairReach=ringW*.58;chairTopT=20.0
    topRing=cylinder_axis(P(0,0,baseRingT+chairH),P(0,0,baseRingT+chairH+chairTopT),rOut+chairReach)
    topInner=cylinder_axis(P(0,0,baseRingT+chairH-5.0),P(0,0,baseRingT+chairH+chairTopT+5.0),rOut-2.0)
    topRing=checked(topRing-topInner,"盖环板切除")
    add(parts,"地脚螺栓盖环板",f"PL{chairTopT:.0f}x{chairReach:.0f}",topRing,P(0,0,baseRingT+chairH),P(0,0,baseRingT+chairH+chairTopT),"plate")
    nGussets=max(8,min(24,gussetCount))
    for i in range(nGussets):
        ang=2.0*math.pi*i/nGussets
        radial=np.array([math.cos(ang),math.sin(ang),0.0])
        origin=P((rOut-2.0)*radial[0],(rOut-2.0)*radial[1],baseRingT)
        polyPts=[(0,0),(chairReach+4.0,0),(chairReach*.88,chairH),(0,chairH)]
        gusset=extruded_polygon(polyPts,16.0,origin,radial,Vector3d.ZAxis)
        add(parts,"座圈竖向筋板",f"PL16x{chairReach:.0f}x{chairH:.0f}",gusset,origin,origin+Vector3d.ZAxis*chairH,"plate")

def BuildPipeShoeSupportParts(parts, mainProf, clampProf, ribProf, pipeOuterDia, shoeLength, centerElevationH, basePlateWidth):
    rPipe=max(pipeOuterDia*.5,80.0);len=max(shoeLength,250.0)
    hCenter=max(centerElevationH,rPipe+120.0);baseW=max(basePlateWidth,rPipe*1.25)
    baseT=16.0;webH=max(60.0,hCenter-rPipe-baseT)
    AddBasePlate(parts,"管托滑动底板",P(0,0,0),baseW,len,baseT)
    AddBasePlate(parts,"管托纵向主腹板",P(0,0,baseT),14.0,len*.96,webH)
    for yOff in (-len*.32,len*.32):
        ribBotHalf=baseW*.43;ribTopHalf=max(30.0,min(ribBotHalf*.72,rPipe*.55))
        ribPts=[(-ribBotHalf,baseT),(ribBotHalf,baseT),(ribTopHalf,baseT+webH),(-ribTopHalf,baseT+webH)]
        add(parts,"管托横向加劲肋",f"PL12x{baseW*.86:.0f}x{webH:.0f}",plate_xz(ribPts,12.0,P(0,yOff,0)),P(0,yOff,baseT),P(0,yOff,baseT+webH),"plate")
    segs=12;lowerArc=[];upperClamp=[]
    for i in range(segs+1):
        aLow=-math.pi*.85+(math.pi*.70*i/segs)
        lowerArc.append(P(rPipe*math.cos(aLow),0,hCenter+rPipe*math.sin(aLow)))
        aUp=-math.pi*.15+(math.pi*1.30*i/segs)
        upperClamp.append(P((rPipe+12.0)*math.cos(aUp),0,hCenter+(rPipe+12.0)*math.sin(aUp)))
    AddContinuousMember(parts,"弧形承重鞍板",clampProf,lowerArc,0.0,smooth=True,closed=False)
    AddContinuousMember(parts,"重型双螺栓管卡",ribProf,upperClamp,0.0,smooth=True,closed=False)

def BuildCraneRunwayGirderParts(parts, mainGirderProf, brakeBeamProf, stiffenerProf, girderSpan, brakePlateWidth, girderDepth, stiffenerSpacing):
    span=max(girderSpan,1500.0);depth=max(girderDepth,500.0);walkW=max(brakePlateWidth,550.0)
    flangeW=max(320.0,depth*.42);flangeT=24.0;webT=16.0
    AddBasePlate(parts,"吊车梁下翼缘板",P(span*.5,0,0),span,flangeW,flangeT)
    AddBasePlate(parts,"吊车梁主腹板",P(span*.5,0,flangeT),span,webT,depth-flangeT*2.0)
    AddBasePlate(parts,"吊车梁上翼缘板",P(span*.5,0,depth-flangeT),span,flangeW*1.15,flangeT)
    railPoly=[(-65,0),(65,0),(65,18),(16,32),(16,88),(40,102),(36,130),(-36,130),(-40,102),(-16,88),(-16,32),(-65,18)]
    railSolid=extruded_polygon(railPoly,span,P(span*.5,0,depth),Vector3d.YAxis,Vector3d.ZAxis)
    add(parts,"重型起重机钢轨(QU轨)","QU80",railSolid,P(0,0,depth),P(span,0,depth),"plate")
    AddBasePlate(parts,"制动走道花纹钢板",P(span*.5,walkW*.5,depth-10.0),span,walkW,10.0)
    AddMember(parts,"制动边梁",brakeBeamProf,P(0,walkW,depth-brakeBeamProf.H*.5),P(span,walkW,depth-brakeBeamProf.H*.5))
    pitch=max(800.0,min(stiffenerSpacing,1500.0))
    ribCount=max(3,int(math.floor(span/pitch+.5))+1)
    for i in range(ribCount):
        x=span*i/(ribCount-1)
        AddBasePlate(parts,"腹板竖向加劲肋",P(x,0,flangeT),14.0,flangeW*.92,depth-flangeT*2.0)
    bufferPoly=[(-160,0),(160,0),(160,120),(30,360),(-120,360),(-160,220)]
    bufferSolid=extruded_polygon(bufferPoly,180.0,P(span-200.0,0,depth),Vector3d.XAxis,Vector3d.ZAxis)
    add(parts,"端部防撞车挡","PL180x320x360",bufferSolid,P(span-200.0,0,depth),P(span-200.0,0,depth+360.0),"plate")
