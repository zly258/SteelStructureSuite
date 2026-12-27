# SPDX-License-Identifier: GPL-3.0-only
# Port of native zone builder formulas, commit 2fe138889d40724627edac1b2882d19310ed4590.
import builtins
from .geometry import *
from .native_builders import *

def BuildPortalHallAssembly(parts, colProf, beamProf, braceProf, span, totalLength, eaveH, ridgeRise, bayCount):
    if (parts == None):
        return
    span = max(span, 6000.0)
    bays = max(2, min(16, bayCount))
    totalY = max(totalLength, (bays * 4000.0))
    bayPitch = (totalY / bays)
    eaveH = max(eaveH, 3600.0)
    ridgeRise = max(ridgeRise, (span * 0.06))
    ridgeZ = (eaveH + ridgeRise)
    colTop = max(1000.0, (eaveH - (beamProf.H * 0.5)))
    purlinProf = (SectionCatalogService.TryFindByName("C160x60x20x2.5") if SectionCatalogService.TryFindByName("C160x60x20x2.5") is not None else braceProf)
    basePlateT = 24.0
    halfSpan = (span * 0.5)
    slopeLen = math.sqrt(((halfSpan * halfSpan) + (ridgeRise * ridgeRise)))
    cosSlope = (halfSpan / slopeLen)
    sinSlope = (ridgeRise / slopeLen)
    leftRoofNormal = P((-sinSlope), 0, cosSlope)
    rightRoofNormal = P(sinSlope, 0, cosSlope)
    haunchX = min((span * 0.10), max(260.0, (beamProf.H * 1.25)))
    haunchZ = min((eaveH * 0.16), max(200.0, (beamProf.H * 1.0)))
    for i in range(int(0), int((bays + 1)), 1):
        y = (i * bayPitch)
        leftBase = P(0, y, 0)
        rightBase = P(span, y, 0)
        lColIdx = builtins.len(parts)
        AddMember(parts, "厂房钢柱", colProf, P(0, y, basePlateT), P(0, y, (eaveH + 80.0)))
        if (builtins.len(parts) > lColIdx):
            SteelJointService.TrimMemberToPlane(parts[lColIdx], (P(0, y, eaveH) - (leftRoofNormal * ((beamProf.H * 0.5)))), (-leftRoofNormal), LastBuildWarnings)
        rColIdx = builtins.len(parts)
        AddMember(parts, "厂房钢柱", colProf, P(span, y, basePlateT), P(span, y, (eaveH + 80.0)))
        if (builtins.len(parts) > rColIdx):
            SteelJointService.TrimMemberToPlane(parts[rColIdx], (P(span, y, eaveH) - (rightRoofNormal * ((beamProf.H * 0.5)))), (-rightRoofNormal), LastBuildWarnings)
        AddColumnBaseWithStiffeners(parts, leftBase, colProf, basePlateT, 140.0, "柱脚底板")
        AddColumnBaseWithStiffeners(parts, rightBase, colProf, basePlateT, 140.0, "柱脚底板")
        leftEave = P(((-colProf.H) * 0.5), y, (eaveH - ((colProf.H * 0.5) * ((ridgeRise / halfSpan)))))
        rightEave = P((span + (colProf.H * 0.5)), y, (eaveH - ((colProf.H * 0.5) * ((ridgeRise / halfSpan)))))
        ridgePt = P(halfSpan, y, ridgeZ)
        AddMemberExtended(parts, "屋面斜梁", beamProf, leftEave, ridgePt, 20.0)
        AddMemberExtended(parts, "屋面斜梁", beamProf, rightEave, ridgePt, 20.0)
        halfColH = (colProf.H * 0.5)
        AddHaunchGussetXZ(parts, P((halfColH - 2.0), y, (eaveH - (beamProf.H * 0.5))), 1.0, (-1.0), haunchX, haunchZ, 12.0)
        AddHaunchGussetXZ(parts, P(((span - halfColH) + 2.0), y, (eaveH - (beamProf.H * 0.5))), (-1.0), (-1.0), haunchX, haunchZ, 12.0)
    AddMember(parts, "柱顶系杆", braceProf, P(0, 0, (eaveH - (beamProf.H * 0.5))), P(0, totalY, (eaveH - (beamProf.H * 0.5))))
    AddMember(parts, "柱顶系杆", braceProf, P(span, 0, (eaveH - (beamProf.H * 0.5))), P(span, totalY, (eaveH - (beamProf.H * 0.5))))
    purlinOffset = ((beamProf.H * 0.5) + (purlinProf.H * 0.5))
    AddMember(parts, "屋脊系杆", purlinProf, P(halfSpan, 0, (ridgeZ + purlinOffset)), P(halfSpan, totalY, (ridgeZ + purlinOffset)))
    purlinsPerSlope = max(2, min(6, int(round((halfSpan / 1800.0)))))
    for k in range(int(1), int(purlinsPerSlope), 1):
        t = (float(k) / purlinsPerSlope)
        z = (eaveH + (ridgeRise * t))
        xL = (halfSpan * t)
        xR = (span - xL)
        pL0 = (P(xL, 0, z) + (leftRoofNormal * purlinOffset))
        pL1 = (P(xL, totalY, z) + (leftRoofNormal * purlinOffset))
        pR0 = (P(xR, 0, z) + (rightRoofNormal * purlinOffset))
        pR1 = (P(xR, totalY, z) + (rightRoofNormal * purlinOffset))
        AddMember(parts, "屋面檩条", purlinProf, pL0, pL1, leftRoofNormal)
        AddMember(parts, "屋面檩条", purlinProf, pR0, pR1, rightRoofNormal)
    braceZ0 = 180.0
    braceZ1 = max((braceZ0 + 600.0), (colTop - 120.0))
    for i in range(int(0), int(bays), 1):
        if ((i != 0) and (i != (bays - 1))):
            continue
        y0 = (i * bayPitch)
        y1 = (((i + 1)) * bayPitch)
        for x in [0.0, span]:
            AddMember(parts, "柱间支撑", braceProf, P(x, y0, braceZ0), P(x, y1, braceZ1))
            AddMember(parts, "柱间支撑", braceProf, P(x, y1, braceZ0), P(x, y0, braceZ1))

def BuildCanopyAssembly(parts, colProf, beamProf, purlinProf, totalLength, cantileverW, eaveH, slopeRise, bayCount):
    if (parts == None):
        return
    totalLength = max(totalLength, 3000.0)
    cantileverW = max(cantileverW, 1800.0)
    eaveH = max(eaveH, 2600.0)
    slopeRise = max(slopeRise, 250.0)
    bays = max(2, min(12, bayCount))
    bayPitch = (totalLength / bays)
    tipZ = (eaveH + slopeRise)
    braceDrop = min((eaveH * 0.42), (cantileverW * 0.45))
    basePlateT = 18.0
    slopeLen = math.sqrt(((cantileverW * cantileverW) + (slopeRise * slopeRise)))
    cosS = (cantileverW / slopeLen)
    sinS = (slopeRise / slopeLen)
    canopyNormal = P(0, (-sinS), cosS)
    colStrongAxis = Vector3d.YAxis
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * bayPitch)
        basePt = P(x, 0, 0)
        cIdx = builtins.len(parts)
        AddMember(parts, "雨棚立柱", colProf, P(x, 0, basePlateT), P(x, 0, (eaveH + 80.0)), colStrongAxis)
        if (builtins.len(parts) > cIdx):
            SteelJointService.TrimMemberToPlane(parts[cIdx], (P(x, 0, eaveH) - (canopyNormal * ((beamProf.H * 0.5)))), (-canopyNormal), LastBuildWarnings)
        AddColumnBaseWithStiffeners(parts, basePt, colProf, basePlateT, 120.0, "柱脚底板", colStrongAxis)
        beamStart = P(x, ((-colProf.H) * 0.5), (eaveH - ((colProf.H * 0.5) * ((slopeRise / cantileverW)))))
        AddMember(parts, "悬挑斜梁", beamProf, beamStart, P(x, cantileverW, tipZ))
        AddMemberExtended(parts, "悬挑斜撑", purlinProf, P(x, 0, (eaveH - braceDrop)), P(x, (cantileverW * 0.58), (eaveH + (slopeRise * 0.58))), 20.0)
    purlinOff = ((beamProf.H * 0.5) + (purlinProf.H * 0.5))
    purlinCount = max(3, min(7, (int(round((cantileverW / 1000.0))) + 1)))
    for k in range(int(0), int(purlinCount), 1):
        t = (float(k) / ((purlinCount - 1)))
        y = (cantileverW * t)
        z = (eaveH + (slopeRise * t))
        p0 = (P(0, y, z) + (canopyNormal * purlinOff))
        p1 = (P(totalLength, y, z) + (canopyNormal * purlinOff))
        AddMember(parts, ("柱顶系杆" if (k == 0) else "雨棚檩条"), purlinProf, p0, p1, canopyNormal)

def BuildColumnRowAssembly(parts, colProf, beamProf, braceProf, colSpacing, totalLength, h, craneBeamZ, columnCount):
    if (parts == None):
        return
    count = max(2, min(30, columnCount))
    colSpacing = max(colSpacing, 1500.0)
    span = ((totalLength / ((count - 1))) if (totalLength > (colSpacing * 1.5)) else colSpacing)
    h = max(h, 2500.0)
    craneZ = (craneBeamZ if ((craneBeamZ > 600.0) and (craneBeamZ < (h - 600.0))) else (h * 0.65))
    basePlateT = 24.0
    colTop = max(500.0, ((h - beamProf.H) + 2.0))
    totalX = (((count - 1)) * span)
    halfColH = (colProf.H * 0.5)
    for i in range(int(0), int(count), 1):
        x = (i * span)
        basePt = P(x, 0, 0)
        AddMember(parts, "厂房柱", colProf, P(x, 0, basePlateT), P(x, 0, colTop))
        AddColumnBaseWithStiffeners(parts, basePt, colProf, basePlateT, 140.0, "柱脚底板")
    AddMember(parts, "柱顶系杆", beamProf, P((-halfColH), 0, (colTop + (beamProf.H * 0.5))), P((totalX + halfColH), 0, (colTop + (beamProf.H * 0.5))))
    corbelOut = (((colProf.B * 0.5) + (beamProf.B * 0.5)) + 80.0)
    corbelZ = ((craneZ - (beamProf.H * 0.5)) - 60.0)
    for i in range(int(0), int(count), 1):
        x = (i * span)
        AddMember(parts, "柱牛腿", braceProf, P(x, ((colProf.B * 0.5) - 2.0), corbelZ), P(x, (corbelOut + (beamProf.B * 0.5)), corbelZ))
        AddMember(parts, "牛腿斜撑", braceProf, P(x, ((colProf.B * 0.5) - 2.0), (corbelZ - 350.0)), P(x, corbelOut, corbelZ))
        AddBasePlate(parts, "牛腿支托垫板", P(x, corbelOut, ((craneZ - (beamProf.H * 0.5)) - 12.0)), (beamProf.B + 40.0), (beamProf.B + 40.0), 12.0)
    AddMember(parts, "吊车梁", beamProf, P((-halfColH), corbelOut, craneZ), P((totalX + halfColH), corbelOut, craneZ))
    braceZ0 = 150.0
    braceZ1 = max((braceZ0 + 500.0), (craneZ - 150.0))
    for i in range(int(0), int((count - 1)), 1):
        if ((i % 2) != 0):
            continue
        x0 = (i * span)
        x1 = (((i + 1)) * span)
        AddMember(parts, "柱间支撑", braceProf, P(x0, 0, braceZ0), P(x1, 0, braceZ1))
        AddMember(parts, "柱间支撑", braceProf, P(x1, 0, braceZ0), P(x0, 0, braceZ1))
        gussetSz = max(220.0, (braceProf.H * 2.2))
        AddBasePlate(parts, "交叉节点板", P((((x0 + x1)) * 0.5), 0, ((((braceZ0 + braceZ1) - gussetSz)) * 0.5)), gussetSz, 12.0, gussetSz)

def BuildSubstationSwitchyardAssembly(parts, colProf, beamProf, braceProf, totalWidth, zoneDepth, gantryH, busbarH, bayCount):
    if (parts == None):
        return
    totalWidth = max(totalWidth, 8000.0)
    zoneDepth = max(zoneDepth, 9000.0)
    gantryH = max(gantryH, 7500.0)
    busbarH = min(max(busbarH, 3200.0), (gantryH - 1800.0))
    bays = max(1, min(4, bayCount))
    baySpan = (totalWidth / bays)
    halfLeg = 850.0
    basePlateT = 24.0
    beamDepth = 950.0
    for yRow in [0.0, zoneDepth]:
        for i in range(int(0), int((bays + 1)), 1):
            x = (i * baySpan)
            pF = P(x, (yRow - halfLeg), basePlateT)
            pB = P(x, (yRow + halfLeg), basePlateT)
            apex = P(x, yRow, gantryH)
            idxF = builtins.len(parts)
            AddMemberExtended(parts, "A字柱斜腿主材", colProf, pF, apex, 20.0)
            if (builtins.len(parts) > idxF):
                SteelJointService.TrimMemberToPlane(parts[idxF], P(x, yRow, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
            idxB = builtins.len(parts)
            AddMemberExtended(parts, "A字柱斜腿主材", colProf, pB, apex, 20.0)
            if (builtins.len(parts) > idxB):
                SteelJointService.TrimMemberToPlane(parts[idxB], P(x, yRow, basePlateT), Vector3d.ZAxis, LastBuildWarnings)
            AddBasePlate(parts, "构架柱法兰底板", P(x, (yRow - halfLeg), 0), (colProf.H + 120), (colProf.B + 120), basePlateT)
            AddBasePlate(parts, "构架柱法兰底板", P(x, (yRow + halfLeg), 0), (colProf.H + 120), (colProf.B + 120), basePlateT)
            AddMember(parts, "柱顶避雷针架", braceProf, apex, P(x, yRow, (gantryH + 1800.0)))
        wHalf = 420.0
        zBot = (gantryH - beamDepth)
        AddMember(parts, "格构梁上弦杆", beamProf, P(0, yRow, gantryH), P(totalWidth, yRow, gantryH))
        AddMember(parts, "格构梁下弦杆", beamProf, P(0, (yRow - wHalf), zBot), P(totalWidth, (yRow - wHalf), zBot))
        AddMember(parts, "格构梁下弦杆", beamProf, P(0, (yRow + wHalf), zBot), P(totalWidth, (yRow + wHalf), zBot))
        panels = max(4, int(round((totalWidth / 1800.0))))
        for k in range(int(0), int((panels + 1)), 1):
            xk = ((totalWidth * k) / panels)
            AddMemberExtended(parts, "格构梁腹杆", braceProf, P(xk, (yRow - wHalf), zBot), P(xk, (yRow + wHalf), zBot), 14.0)
            AddMemberExtended(parts, "格构梁腹杆", braceProf, P(xk, (yRow - wHalf), zBot), P(xk, yRow, gantryH), 14.0)
            AddMemberExtended(parts, "格构梁腹杆", braceProf, P(xk, (yRow + wHalf), zBot), P(xk, yRow, gantryH), 14.0)
    busY = (zoneDepth * 0.5)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * baySpan)
        AddMember(parts, "管母线支撑立柱", colProf, P(x, (busY - 1200), basePlateT), P(x, (busY - 1200), busbarH))
        AddMember(parts, "管母线支撑立柱", colProf, P(x, (busY + 1200), basePlateT), P(x, (busY + 1200), busbarH))
        AddBasePlate(parts, "管母线柱脚底板", P(x, (busY - 1200), 0), (colProf.H + 100), (colProf.B + 100), basePlateT)
        AddBasePlate(parts, "管母线柱脚底板", P(x, (busY + 1200), 0), (colProf.H + 100), (colProf.B + 100), basePlateT)
        AddMember(parts, "管母线支撑横梁", beamProf, P(x, (busY - 1400), busbarH), P(x, (busY + 1400), busbarH))
        for py in [(busY - 850), busY, (busY + 850)]:
            AddMember(parts, "支柱绝缘子钢底座", braceProf, P(x, py, busbarH), P(x, py, (busbarH + 450)))
    for py in [(busY - 850), busY, (busY + 850)]:
        AddMember(parts, "管母线导体参考线", braceProf, P(0, py, (busbarH + 500)), P(totalWidth, py, (busbarH + 500)))
    eqH = max(2200.0, (busbarH * 0.48))
    for eqY in [(zoneDepth * 0.25), (zoneDepth * 0.75)]:
        for b in range(int(0), int(bays), 1):
            xc = (((b + 0.5)) * baySpan)
            AddMember(parts, "一次设备立柱", colProf, P((xc - 700), eqY, basePlateT), P((xc - 700), eqY, eqH))
            AddMember(parts, "一次设备立柱", colProf, P((xc + 700), eqY, basePlateT), P((xc + 700), eqY, eqH))
            AddMember(parts, "设备安装顶梁", beamProf, P((xc - 850), eqY, eqH), P((xc + 850), eqY, eqH))
            AddBasePlate(parts, "设备支架柱脚底板", P((xc - 700), eqY, 0), (colProf.H + 100), (colProf.B + 100), basePlateT)
            AddBasePlate(parts, "设备支架柱脚底板", P((xc + 700), eqY, 0), (colProf.H + 100), (colProf.B + 100), basePlateT)

# ==================== Missing zone builders (commit cfeeb8b) ====================
from types import SimpleNamespace

def _zone_section(override, fallback):
    if override is None or not str(override).strip():return fallback
    found=SectionCatalogService.TryFindByName(str(override).strip())
    return found if found is not None else fallback

def _parse_rack_bay_spacings(text,total_length):
    raw=[];scaled=False
    if text and str(text).strip():
        import re
        for tok in re.split(r"[,，;；\s\t\r\n]+",str(text).strip()):
            try:v=float(tok.strip())
            except ValueError:continue
            if math.isfinite(v) and v>0:raw.append(v)
    if not raw:return raw,False
    raw=raw[:20];total=sum(raw)
    if total_length>1500.0 and abs(total-total_length)>1.0 and total>1e-6:
        scale=total_length/total;raw=[v*scale for v in raw];scaled=True
    return raw,scaled

def _resolve_bay_layout(total_length,default_bays,chain_text=None,legacy_spacings_text=None):
    warnings=[];bays=[];safe_total=max(1.0,float(total_length));safe_bays=max(1,min(20,int(default_bays)))
    if chain_text and str(chain_text).strip():
        import re
        for seg_idx,seg in enumerate(re.split(r"[;；\r\n]+",str(chain_text).strip())):
            seg=seg.strip()
            if not seg:continue
            if len(bays)>=20:
                warnings.append("分段数量超过上限 20，已截断多余分段。");break
            fields=re.split(r"[,，]",seg)
            len_tok=fields[0].strip() if fields else ""
            try:bay_len=float(len_tok)
            except ValueError:
                warnings.append(f"第{seg_idx+1}段跨距 \"{len_tok}\" 无效，已跳过。");continue
            if not math.isfinite(bay_len) or bay_len<=0:
                warnings.append(f"第{seg_idx+1}段跨距 \"{len_tok}\" 无效，已跳过。");continue
            if len(fields)>5:warnings.append(f"第{seg_idx+1}段包含超过 5 个字段，多余字段已忽略。")
            bays.append(SimpleNamespace(BayLengthMm=bay_len,
                ColumnSection=fields[1].strip() if len(fields)>1 else "",
                BeamSection=fields[2].strip() if len(fields)>2 else "",
                SecondarySection=fields[3].strip() if len(fields)>3 else "",
                BraceSection=fields[4].strip() if len(fields)>4 else ""))
        if bays:
            total=sum(max(0.0,b.BayLengthMm) for b in bays)
            if total>1e-6 and abs(total-safe_total)>1.0:
                scale=safe_total/total
                for b in bays:b.BayLengthMm*=scale
                warnings.append(f"分段总长 {total:.0f}mm 与目标总长 {safe_total:.0f}mm 偏差超过 1mm，已按比例缩放。")
            return bays,warnings
    if legacy_spacings_text and str(legacy_spacings_text).strip():
        legacy,scaled=_parse_rack_bay_spacings(legacy_spacings_text,safe_total)
        if legacy:
            if scaled:warnings.append(f"自定义跨距之和与总长 {safe_total:.0f}mm 偏差超过 1mm，已按比例缩放。")
            return [SimpleNamespace(BayLengthMm=v,ColumnSection="",BeamSection="",SecondarySection="",BraceSection="") for v in legacy],warnings
    pitch=safe_total/safe_bays
    return [SimpleNamespace(BayLengthMm=pitch,ColumnSection="",BeamSection="",SecondarySection="",BraceSection="") for _ in range(safe_bays)],warnings

def _build_cumulative_coords(bays):
    coords=[0.0]
    for b in bays:coords.append(coords[-1]+max(1.0,b.BayLengthMm))
    return coords

def BuildPlatformAssembly(parts, colProf, beamProf, braceProf, span, len, h, railH, bayCount, zoneBaysXText=None, zoneBaysYText=None):
    if parts is None:return
    span=max(span,1800.0);len=max(len,1500.0);h=max(h,1200.0);railH=max(railH,1050.0)
    max_bays_x=max(1,int(math.floor(span/2200.0)));max_bays_y=max(1,int(math.floor(len/2200.0)))
    default_bays_x=max(1,min(min(6,bayCount),max_bays_x))
    default_bays_y=max(1,min(min(4,max(1,bayCount-1)),max_bays_y))
    xBays,_=_resolve_bay_layout(span,default_bays_x,zoneBaysXText,None)
    yBays,_=_resolve_bay_layout(len,default_bays_y,zoneBaysYText,None)
    baysX=builtins.len(xBays);baysY=builtins.len(yBays)
    xCoords=_build_cumulative_coords(xBays);yCoords=_build_cumulative_coords(yBays)
    pipeProf=section("P42x3.5")
    stairStringerProf=SectionCatalogService.TryFindByName("C16a") or SectionCatalogService.TryFindByName("C160x60x20x2.5") or beamProf
    basePlateT=20.0;plateT=8.0;beamZ=h-beamProf.H*.5;colTop=max(300.0,h-beamProf.H+2.0)
    halfColH=colProf.H*.5;halfColB=colProf.B*.5
    for ix in range(baysX+1):
        xRef=xBays[min(ix,baysX-1)];curCol=_zone_section(xRef.ColumnSection,colProf)
        for iy in range(baysY+1):
            x=xCoords[ix];y=yCoords[iy];basePt=P(x,y,0)
            AddMember(parts,"平台立柱",curCol,P(x,y,basePlateT),P(x,y,colTop))
            AddColumnBaseWithStiffeners(parts,basePt,curCol,basePlateT,100.0,"柱脚底板")
    braceZ0=min(150.0,colTop*.08);braceZ1=max(braceZ0+300.0,colTop-80.0)
    yFirstBrace=_zone_section(yBays[0].BraceSection,braceProf)
    for x in (xCoords[0],xCoords[baysX]):
        y0=yCoords[0];y1=yCoords[1]
        AddMember(parts,"柱间支撑",yFirstBrace,P(x,y0,braceZ0),P(x,y1,braceZ1))
        AddMember(parts,"柱间支撑",yFirstBrace,P(x,y1,braceZ0),P(x,y0,braceZ1))
    xFirstBrace=_zone_section(xBays[0].BraceSection,braceProf)
    x0=xCoords[0];x1=xCoords[1]
    AddMember(parts,"柱间支撑",xFirstBrace,P(x0,yCoords[0],braceZ0),P(x1,yCoords[0],braceZ1))
    AddMember(parts,"柱间支撑",xFirstBrace,P(x1,yCoords[0],braceZ0),P(x0,yCoords[0],braceZ1))
    hasCustomXBeam=any(str(b.BeamSection).strip() for b in xBays)
    for iy in range(baysY+1):
        y=yCoords[iy]
        if not hasCustomXBeam:
            AddMember(parts,"平台主梁",beamProf,P(-halfColH,y,beamZ),P(xCoords[baysX]+halfColH,y,beamZ))
        else:
            for ix in range(baysX):
                curBeam=_zone_section(xBays[ix].BeamSection,beamProf)
                xA=-halfColH if ix==0 else xCoords[ix]
                xB=xCoords[ix+1]+halfColH if ix==baysX-1 else xCoords[ix+1]
                AddMember(parts,"平台主梁",curBeam,P(xA,y,h-curBeam.H*.5),P(xB,y,h-curBeam.H*.5))
    for ix in range(baysX+1):
        x=xCoords[ix]
        for iy in range(baysY):
            curBeam=_zone_section(yBays[iy].BeamSection,beamProf)
            yA=yCoords[iy]+halfColB-2.0;yB=yCoords[iy+1]-halfColB+2.0
            if yB>yA+40.0:AddMember(parts,"平台主梁",curBeam,P(x,yA,h-curBeam.H*.5),P(x,yB,h-curBeam.H*.5))
    subX0=beamProf.B*.5-2.0;subX1=xCoords[baysX]-subX0
    for iy in range(baysY):
        curSec=_zone_section(yBays[iy].SecondarySection,braceProf)
        y=(yCoords[iy]+yCoords[iy+1])*.5
        AddMember(parts,"平台次梁",curSec,P(subX0,y,h-curSec.H*.5),P(subX1,y,h-curSec.H*.5))
    for ix in range(baysX):
        segLen=xCoords[ix+1]-xCoords[ix]
        AddBasePlate(parts,"平台花纹钢板",P((xCoords[ix]+xCoords[ix+1])*.5,len*.5,h),segLen,len,plateT)
    stairWidth=min(900.0,max(700.0,span*.35));stairX=span*.5
    stairX0=max(200.0,stairX-stairWidth*.5);stairX1=min(span-200.0,stairX+stairWidth*.5)
    stairWidth=max(600.0,stairX1-stairX0);stairX=(stairX0+stairX1)*.5
    railBaseZ=h+plateT;railTopZ=railBaseZ+railH;midZ=railBaseZ+railH*.52
    def add_post(px,py):AddMember(parts,"护栏立柱",pipeProf,P(px,py,railBaseZ),P(px,py,railTopZ))
    def add_rail_span(ax,ay,bx,by):
        if P(ax,ay,0).DistanceTo(P(bx,by,0))<80.0:return
        AddMember(parts,"顶部扶手",pipeProf,P(ax,ay,railTopZ),P(bx,by,railTopZ))
        AddMember(parts,"中横杆",pipeProf,P(ax,ay,midZ),P(bx,by,midZ))
    postsX=max(2,int(math.ceil(span/1500.0)))
    for i in range(postsX+1):add_post(span*i/postsX,0.0)
    add_rail_span(0.0,0.0,span,0.0)
    AddBasePlate(parts,"踢脚板",P(span*.5,0.0,railBaseZ),span,6.0,100.0)
    postsY=max(2,int(math.ceil(len/1500.0)))
    for i in range(1,postsY):
        py=len*i/postsY;add_post(0.0,py);add_post(span,py)
    add_post(0.0,len);add_post(span,len)
    add_rail_span(0.0,0.0,0.0,len);add_rail_span(span,0.0,span,len)
    AddBasePlate(parts,"踢脚板",P(0.0,len*.5,railBaseZ),6.0,len,100.0)
    AddBasePlate(parts,"踢脚板",P(span,len*.5,railBaseZ),6.0,len,100.0)
    add_post(stairX0,len);add_post(stairX1,len)
    if stairX0>1500.0:add_post(stairX0*.5,len)
    if span-stairX1>1500.0:add_post((stairX1+span)*.5,len)
    add_rail_span(0.0,len,stairX0,len);add_rail_span(stairX1,len,span,len)
    if stairX0>80.0:AddBasePlate(parts,"踢脚板",P(stairX0*.5,len,railBaseZ),stairX0,6.0,100.0)
    if span-stairX1>80.0:AddBasePlate(parts,"踢脚板",P((stairX1+span)*.5,len,railBaseZ),span-stairX1,6.0,100.0)
    _build_access_stair(parts,stairStringerProf,pipeProf,stairX,stairWidth,len,h,railH+plateT)

def _build_access_stair(parts,stringerProf,pipeProf,xCenter,stairWidth,platformEdgeY,platformH,railH):
    runY=max(1200.0,platformH);bottomY=platformEdgeY+runY;halfW=stairWidth*.5;basePlateT=14.0
    leftBottom=P(xCenter-halfW,bottomY,0);leftTop=P(xCenter-halfW,platformEdgeY,platformH)
    rightBottom=P(xCenter+halfW,bottomY,0);rightTop=P(xCenter+halfW,platformEdgeY,platformH)
    lIdx=len(parts);AddMemberExtended(parts,"斜梯梯梁",stringerProf,leftBottom,leftTop,45.0)
    if len(parts)>lIdx:
        SteelJointService.TrimMemberToPlane(parts[lIdx],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[lIdx],P(0,platformEdgeY,0),Vector3d.YAxis,LastBuildWarnings)
    rIdx=len(parts);AddMemberExtended(parts,"斜梯梯梁",stringerProf,rightBottom,rightTop,45.0)
    if len(parts)>rIdx:
        SteelJointService.TrimMemberToPlane(parts[rIdx],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[rIdx],P(0,platformEdgeY,0),Vector3d.YAxis,LastBuildWarnings)
    AddBasePlate(parts,"梯脚底板",leftBottom,160,180,basePlateT)
    AddBasePlate(parts,"梯脚底板",rightBottom,160,180,basePlateT)
    treadW=max(300.0,stairWidth-stringerProf.B*.5);steps=max(4,int(math.floor(platformH/190.0+.5)))
    for i in range(1,steps):
        t=float(i)/steps;y=bottomY+(platformEdgeY-bottomY)*t;z=platformH*t
        AddRotatedPlate(parts,"斜梯踏步板",P(xCenter,y,z),treadW,240.0,8.0,0.0)
    if pipeProf is not None:
        topOff=max(railH,900.0);midOff=topOff*.52
        AddMember(parts,"梯顶扶手",pipeProf,leftBottom+P(0,0,topOff),leftTop+P(0,0,topOff))
        AddMember(parts,"梯顶扶手",pipeProf,rightBottom+P(0,0,topOff),rightTop+P(0,0,topOff))
        AddMember(parts,"梯中横杆",pipeProf,leftBottom+P(0,0,midOff),leftTop+P(0,0,midOff))
        AddMember(parts,"梯中横杆",pipeProf,rightBottom+P(0,0,midOff),rightTop+P(0,0,midOff))
        postStride=max(1,int(steps/4))
        for i in range(steps):
            if i!=0 and i%postStride!=0:continue
            t=float(i)/steps;y=bottomY+(platformEdgeY-bottomY)*t;z=platformH*t
            AddMember(parts,"梯扶手立柱",pipeProf,P(xCenter-halfW,y,z),P(xCenter-halfW,y,z+topOff))
            AddMember(parts,"梯扶手立柱",pipeProf,P(xCenter+halfW,y,z),P(xCenter+halfW,y,z+topOff))

def _mirror_parts_across_x(parts,start_index,mirror_x):
    if parts is None or start_index>=len(parts):return
    mat=np.array([[-1.,0.,0.,2.0*mirror_x],[0.,1.,0.,0.],[0.,0.,1.,0.]])
    for part in parts[start_index:]:
        try:
            if part.solid is not None:part.solid=checked(part.solid.transform(mat),part.role)
        except Exception:
            pass

def BuildStairAssembly(parts,stringerProf,stepProf,railProf,runLength,width,riseHeight,railH,stepCount,layoutMode="SingleFlight",turnLeft=False,wellGapMm=0.0):
    if parts is None:return
    if layoutMode=="SingleFlightMidLanding":
        _build_mid_landing_stair(parts,stringerProf,railProf,runLength,width,riseHeight,railH,stepCount);return
    if layoutMode=="DoubleFlightParallel":
        startIdx=len(parts);fW=max(width,800.0)
        _build_parallel_stair(parts,stringerProf,railProf,runLength,fW,riseHeight,railH,stepCount,wellGapMm)
        if turnLeft:_mirror_parts_across_x(parts,startIdx,fW*.5)
        return
    if layoutMode=="DoubleFlightLTurn":
        startIdx=len(parts);fW=max(width,800.0)
        _build_lturn_stair(parts,stringerProf,railProf,runLength,fW,riseHeight,railH,stepCount)
        if turnLeft:_mirror_parts_across_x(parts,startIdx,fW*.5)
        return
    runLength=max(runLength,1200.0);width=max(width,700.0);riseHeight=max(riseHeight,800.0);railH=max(railH,1000.0)
    steps=min(40,stepCount) if stepCount>1 else max(4,int(math.floor(riseHeight/180.0+.5)))
    halfW=width*.5;basePlateT=14.0;plateT=8.0
    pipeProf=railProf or section("P42x3.5")
    landingColProf=SectionCatalogService.TryFindByName("F100x100x6") or SectionCatalogService.TryFindByName("HW150x150x7x10") or stringerProf
    leftBottom=P(-halfW,0,0);leftTop=P(-halfW,runLength,riseHeight)
    rightBottom=P(halfW,0,0);rightTop=P(halfW,runLength,riseHeight)
    lIdx=len(parts);AddMemberExtended(parts,"左梯梁",stringerProf,leftBottom,leftTop,45.0)
    if len(parts)>lIdx:
        SteelJointService.TrimMemberToPlane(parts[lIdx],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[lIdx],P(0,runLength,0),-Vector3d.YAxis,LastBuildWarnings)
    rIdx=len(parts);AddMemberExtended(parts,"右梯梁",stringerProf,rightBottom,rightTop,45.0)
    if len(parts)>rIdx:
        SteelJointService.TrimMemberToPlane(parts[rIdx],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[rIdx],P(0,runLength,0),-Vector3d.YAxis,LastBuildWarnings)
    AddBasePlate(parts,"梯脚底板",leftBottom,160,180,basePlateT)
    AddBasePlate(parts,"梯脚底板",rightBottom,160,180,basePlateT)
    treadW=max(300.0,width-stringerProf.B*.5)
    for i in range(1,steps):
        t=float(i)/steps;y=runLength*t;z=riseHeight*t
        AddRotatedPlate(parts,"踏步板",P(0,y,z),treadW,240.0,plateT,0.0)
    railBaseZ=riseHeight+plateT
    if pipeProf is not None:
        topOffset=railH+plateT;midOffset=topOffset*.52
        AddMember(parts,"梯扶手",pipeProf,leftBottom+P(0,0,topOffset),leftTop+P(0,0,topOffset))
        AddMember(parts,"梯扶手",pipeProf,rightBottom+P(0,0,topOffset),rightTop+P(0,0,topOffset))
        AddMember(parts,"梯中横杆",pipeProf,leftBottom+P(0,0,midOffset),leftTop+P(0,0,midOffset))
        AddMember(parts,"梯中横杆",pipeProf,rightBottom+P(0,0,midOffset),rightTop+P(0,0,midOffset))
        postStep=max(1,int(steps/4))
        for i in range(steps+1):
            if i!=0 and i!=steps and i%postStep!=0:continue
            t=float(i)/steps;y=runLength*t;z=riseHeight*t
            postBotZ=railBaseZ if i==steps else z
            AddMember(parts,"扶手立柱",pipeProf,P(-halfW,y,postBotZ),P(-halfW,y,z+topOffset))
            AddMember(parts,"扶手立柱",pipeProf,P(halfW,y,postBotZ),P(halfW,y,z+topOffset))
    platformDepth=max(width,1000.0);y0=runLength;y1=runLength+platformDepth
    beamH=max(80.0,stringerProf.H);landingBeamZ=riseHeight-beamH*.5
    landingBaseT=16.0;landingColTop=max(200.0,riseHeight-beamH+2.0)
    for c in (P(-halfW,y0,0),P(halfW,y0,0),P(-halfW,y1,0),P(halfW,y1,0)):
        AddMember(parts,"平台支撑柱",landingColProf,P(c.X,c.Y,landingBaseT),P(c.X,c.Y,landingColTop))
        AddBasePlate(parts,"平台柱脚底板",c,landingColProf.H+80,landingColProf.B+80,landingBaseT)
    colHalfB=landingColProf.B*.5
    AddMember(parts,"平台边梁",stringerProf,P(-halfW,y0,landingBeamZ),P(halfW,y0,landingBeamZ))
    AddMember(parts,"平台边梁",stringerProf,P(-halfW,y1,landingBeamZ),P(halfW,y1,landingBeamZ))
    AddMember(parts,"平台边梁",stringerProf,P(-halfW,y0+colHalfB-2.0,landingBeamZ),P(-halfW,y1-colHalfB+2.0,landingBeamZ))
    AddMember(parts,"平台边梁",stringerProf,P(halfW,y0+colHalfB-2.0,landingBeamZ),P(halfW,y1-colHalfB+2.0,landingBeamZ))
    AddBasePlate(parts,"休息平台板",P(0,(y0+y1)*.5,riseHeight),width,platformDepth,plateT)
    if pipeProf is not None:
        topZ=railBaseZ+railH;midZ=railBaseZ+railH*.52
        AddMember(parts,"平台扶手",pipeProf,P(-halfW,y1,topZ),P(halfW,y1,topZ))
        AddMember(parts,"平台扶手",pipeProf,P(-halfW,y0,topZ),P(-halfW,y1,topZ))
        AddMember(parts,"平台扶手",pipeProf,P(halfW,y0,topZ),P(halfW,y1,topZ))
        AddMember(parts,"平台中横杆",pipeProf,P(-halfW,y1,midZ),P(halfW,y1,midZ))
        AddMember(parts,"平台中横杆",pipeProf,P(-halfW,y0,midZ),P(-halfW,y1,midZ))
        AddMember(parts,"平台中横杆",pipeProf,P(halfW,y0,midZ),P(halfW,y1,midZ))
        for sx in (-halfW,halfW):
            AddMember(parts,"平台护栏立柱",pipeProf,P(sx,y1,railBaseZ),P(sx,y1,topZ))
        AddBasePlate(parts,"平台踢脚板",P(0,y1,railBaseZ),width,6.0,100.0)
        AddBasePlate(parts,"平台踢脚板",P(-halfW,(y0+y1)*.5,railBaseZ),6.0,platformDepth,100.0)
        AddBasePlate(parts,"平台踢脚板",P(halfW,(y0+y1)*.5,railBaseZ),6.0,platformDepth,100.0)

def _build_parallel_stair(parts,stringerProf,railProf,runLength,width,riseHeight,railH,stepCount,wellGapMm=0.0):
    flightRun=max(runLength,1500.0);flightW=max(width,800.0)
    wellGap=min(1200.0,wellGapMm) if wellGapMm>10.0 else max(150.0,min(300.0,flightW*.18))
    totalW=flightW*2.0+wellGap;rise=max(riseHeight,1600.0);midH=rise*.5
    platDepth=max(flightW+100.0,1200.0);railH=max(railH,1000.0)
    halfSteps=max(4,min(20,stepCount//2)) if stepCount>2 else max(4,min(18,int(math.floor(midH/175.0+.5))))
    basePlateT=14.0;plateT=8.0;treadW=max(300.0,flightW-stringerProf.B*.5)
    pipeProf=railProf or section("P42x3.5")
    landingColProf=SectionCatalogService.TryFindByName("F100x100x6") or SectionCatalogService.TryFindByName("HW150x150x7x10") or stringerProf
    topOff=railH+plateT;midOff=topOff*.52;stride=max(1,halfSteps//3)
    f1L=len(parts);AddMemberExtended(parts,"第一跑外梯梁",stringerProf,P(0,0,0),P(0,flightRun,midH),45.0)
    if len(parts)>f1L:
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    f1R=len(parts);AddMemberExtended(parts,"第一跑内梯梁",stringerProf,P(flightW,0,0),P(flightW,flightRun,midH),45.0)
    if len(parts)>f1R:
        SteelJointService.TrimMemberToPlane(parts[f1R],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1R],P(flightW,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    AddBasePlate(parts,"第一跑梯脚底板",P(0,0,0),160,180,basePlateT)
    AddBasePlate(parts,"第一跑梯脚底板",P(flightW,0,0),160,180,basePlateT)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第一跑踏步板",P(flightW*.5,flightRun*t,midH*t),treadW,240.0,plateT,0.0)
    if pipeProf is not None:
        AddMember(parts,"第一跑外扶手",pipeProf,P(0,0,topOff),P(0,flightRun,midH+topOff))
        AddMember(parts,"第一跑内扶手",pipeProf,P(flightW,0,topOff),P(flightW,flightRun,midH+topOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(0,0,midOff),P(0,flightRun,midH+midOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(flightW,0,midOff),P(flightW,flightRun,midH+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;y=flightRun*t;z=midH*t;botZ=midH+plateT if i==halfSteps else z
            AddMember(parts,"扶手立柱",pipeProf,P(0,y,botZ),P(0,y,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(flightW,y,botZ),P(flightW,y,z+topOff))
    py0=flightRun;py1=flightRun+platDepth;beamH=max(80.0,stringerProf.H);platBeamZ=midH-beamH*.5
    landingBaseT=16.0;colTopZ=max(200.0,midH-beamH+2.0)
    for c in (P(0,py0,0),P(totalW,py0,0),P(0,py1,0),P(totalW,py1,0)):
        AddMember(parts,"中间平台支撑柱",landingColProf,P(c.X,c.Y,landingBaseT),P(c.X,c.Y,colTopZ))
        AddBasePlate(parts,"平台柱脚底板",c,landingColProf.H+80,landingColProf.B+80,landingBaseT)
    AddMember(parts,"中间平台边梁",stringerProf,P(0,py0,platBeamZ),P(totalW,py0,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(0,py1,platBeamZ),P(totalW,py1,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(0,py0,platBeamZ),P(0,py1,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(totalW,py0,platBeamZ),P(totalW,py1,platBeamZ))
    AddMember(parts,"中间平台加劲梁",stringerProf,P(totalW*.5,py0,platBeamZ),P(totalW*.5,py1,platBeamZ))
    AddBasePlate(parts,"中间休息平台板",P(totalW*.5,(py0+py1)*.5,midH),totalW,platDepth,plateT)
    x2L=flightW+wellGap;x2R=totalW
    if pipeProf is not None:
        pBaseZ=midH+plateT;pTopZ=midH+topOff;pMidZ=midH+midOff
        AddMember(parts,"平台护栏立柱",pipeProf,P(0,py1,pBaseZ),P(0,py1,pTopZ))
        AddMember(parts,"平台护栏立柱",pipeProf,P(totalW*.5,py1,pBaseZ),P(totalW*.5,py1,pTopZ))
        AddMember(parts,"平台护栏立柱",pipeProf,P(totalW,py1,pBaseZ),P(totalW,py1,pTopZ))
        AddMember(parts,"平台扶手",pipeProf,P(0,py0,pTopZ),P(0,py1,pTopZ))
        AddMember(parts,"平台扶手",pipeProf,P(0,py1,pTopZ),P(totalW,py1,pTopZ))
        AddMember(parts,"平台扶手",pipeProf,P(totalW,py0,pTopZ),P(totalW,py1,pTopZ))
        AddMember(parts,"平台中横杆",pipeProf,P(0,py0,pMidZ),P(0,py1,pMidZ))
        AddMember(parts,"平台中横杆",pipeProf,P(0,py1,pMidZ),P(totalW,py1,pMidZ))
        AddMember(parts,"平台中横杆",pipeProf,P(totalW,py0,pMidZ),P(totalW,py1,pMidZ))
        AddBasePlate(parts,"平台踢脚板",P(totalW*.5,py1,pBaseZ),totalW,6.0,100.0)
        AddBasePlate(parts,"平台踢脚板",P(0,(py0+py1)*.5,pBaseZ),6.0,platDepth,100.0)
        AddBasePlate(parts,"平台踢脚板",P(totalW,(py0+py1)*.5,pBaseZ),6.0,platDepth,100.0)
        AddMember(parts,"梯井转角连杆",pipeProf,P(flightW,py0,pTopZ),P(x2L,py0,pTopZ))
        AddMember(parts,"梯井转角连杆",pipeProf,P(flightW,py0,pMidZ),P(x2L,py0,pMidZ))
    f2L=len(parts);AddMemberExtended(parts,"第二跑内梯梁",stringerProf,P(x2L,flightRun,midH),P(x2L,0,rise),45.0)
    if len(parts)>f2L:
        SteelJointService.TrimMemberToPlane(parts[f2L],P(x2L,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2L],P(x2L,0,rise),Vector3d.YAxis,LastBuildWarnings)
    f2R=len(parts);AddMemberExtended(parts,"第二跑外梯梁",stringerProf,P(x2R,flightRun,midH),P(x2R,0,rise),45.0)
    if len(parts)>f2R:
        SteelJointService.TrimMemberToPlane(parts[f2R],P(x2R,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2R],P(x2R,0,rise),Vector3d.YAxis,LastBuildWarnings)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第二跑踏步板",P((x2L+x2R)*.5,flightRun*(1.0-t),midH+midH*t),treadW,240.0,plateT,0.0)
    AddMember(parts,"顶层收口边梁",stringerProf,P(x2L,0,rise-beamH*.5),P(x2R,0,rise-beamH*.5))
    if pipeProf is not None:
        AddMember(parts,"第二跑内扶手",pipeProf,P(x2L,flightRun,midH+topOff),P(x2L,0,rise+topOff))
        AddMember(parts,"第二跑外扶手",pipeProf,P(x2R,flightRun,midH+topOff),P(x2R,0,rise+topOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(x2L,flightRun,midH+midOff),P(x2L,0,rise+midOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(x2R,flightRun,midH+midOff),P(x2R,0,rise+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;y=flightRun*(1.0-t);z=midH+midH*t;botZ=midH+plateT if i==0 else z
            AddMember(parts,"扶手立柱",pipeProf,P(x2L,y,botZ),P(x2L,y,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(x2R,y,botZ),P(x2R,y,z+topOff))

def _build_mid_landing_stair(parts,stringerProf,railProf,runLength,width,riseHeight,railH,stepCount):
    flightRun=max(runLength*.5,1400.0);w=max(width,800.0);halfW=w*.5;rise=max(riseHeight,2000.0)
    midH=rise*.5;platDepth=max(w,1100.0);railH=max(railH,1000.0)
    halfSteps=max(4,min(20,stepCount//2)) if stepCount>2 else max(4,min(18,int(math.floor(midH/175.0+.5))))
    basePlateT=14.0;plateT=8.0;treadW=max(300.0,w-stringerProf.B*.5)
    pipeProf=railProf or section("P42x3.5")
    landingColProf=SectionCatalogService.TryFindByName("F100x100x6") or SectionCatalogService.TryFindByName("HW150x150x7x10") or stringerProf
    topOff=railH+plateT;midOff=topOff*.52;stride=max(1,halfSteps//3);beamH=max(80.0,stringerProf.H)
    f1L=len(parts);AddMemberExtended(parts,"第一跑左梯梁",stringerProf,P(-halfW,0,0),P(-halfW,flightRun,midH),45.0)
    if len(parts)>f1L:
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    f1R=len(parts);AddMemberExtended(parts,"第一跑右梯梁",stringerProf,P(halfW,0,0),P(halfW,flightRun,midH),45.0)
    if len(parts)>f1R:
        SteelJointService.TrimMemberToPlane(parts[f1R],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1R],P(0,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    AddBasePlate(parts,"梯脚底板",P(-halfW,0,0),160,180,basePlateT)
    AddBasePlate(parts,"梯脚底板",P(halfW,0,0),160,180,basePlateT)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第一跑踏步板",P(0,flightRun*t,midH*t),treadW,240.0,plateT,0.0)
    if pipeProf is not None:
        AddMember(parts,"第一跑扶手",pipeProf,P(-halfW,0,topOff),P(-halfW,flightRun,midH+topOff))
        AddMember(parts,"第一跑扶手",pipeProf,P(halfW,0,topOff),P(halfW,flightRun,midH+topOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(-halfW,0,midOff),P(-halfW,flightRun,midH+midOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(halfW,0,midOff),P(halfW,flightRun,midH+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;y=flightRun*t;z=midH*t;botZ=midH+plateT if i==halfSteps else z
            AddMember(parts,"扶手立柱",pipeProf,P(-halfW,y,botZ),P(-halfW,y,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(halfW,y,botZ),P(halfW,y,z+topOff))
    py0=flightRun;py1=flightRun+platDepth;platBeamZ=midH-beamH*.5;landingBaseT=16.0
    colTopZ=max(200.0,midH-beamH+2.0)
    for c in (P(-halfW,py0,0),P(halfW,py0,0),P(-halfW,py1,0),P(halfW,py1,0)):
        AddMember(parts,"中间平台支撑柱",landingColProf,P(c.X,c.Y,landingBaseT),P(c.X,c.Y,colTopZ))
        AddBasePlate(parts,"平台柱脚底板",c,landingColProf.H+80,landingColProf.B+80,landingBaseT)
    AddMember(parts,"中间平台边梁",stringerProf,P(-halfW,py0,platBeamZ),P(halfW,py0,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(-halfW,py1,platBeamZ),P(halfW,py1,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(-halfW,py0,platBeamZ),P(-halfW,py1,platBeamZ))
    AddMember(parts,"中间平台边梁",stringerProf,P(halfW,py0,platBeamZ),P(halfW,py1,platBeamZ))
    AddBasePlate(parts,"中间休息平台板",P(0,(py0+py1)*.5,midH),w,platDepth,plateT)
    if pipeProf is not None:
        pBaseZ=midH+plateT;pTopZ=midH+topOff;pMidZ=midH+midOff
        AddMember(parts,"平台扶手",pipeProf,P(-halfW,py0,pTopZ),P(-halfW,py1,pTopZ))
        AddMember(parts,"平台扶手",pipeProf,P(halfW,py0,pTopZ),P(halfW,py1,pTopZ))
        AddMember(parts,"平台中横杆",pipeProf,P(-halfW,py0,pMidZ),P(-halfW,py1,pMidZ))
        AddMember(parts,"平台中横杆",pipeProf,P(halfW,py0,pMidZ),P(halfW,py1,pMidZ))
        AddBasePlate(parts,"平台踢脚板",P(-halfW,(py0+py1)*.5,pBaseZ),6.0,platDepth,100.0)
        AddBasePlate(parts,"平台踢脚板",P(halfW,(py0+py1)*.5,pBaseZ),6.0,platDepth,100.0)
    y2Start=py1;y2End=py1+flightRun
    f2L=len(parts);AddMemberExtended(parts,"第二跑左梯梁",stringerProf,P(-halfW,y2Start,midH),P(-halfW,y2End,rise),45.0)
    if len(parts)>f2L:
        SteelJointService.TrimMemberToPlane(parts[f2L],P(0,y2Start,midH),Vector3d.YAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2L],P(0,y2End,rise),-Vector3d.YAxis,LastBuildWarnings)
    f2R=len(parts);AddMemberExtended(parts,"第二跑右梯梁",stringerProf,P(halfW,y2Start,midH),P(halfW,y2End,rise),45.0)
    if len(parts)>f2R:
        SteelJointService.TrimMemberToPlane(parts[f2R],P(0,y2Start,midH),Vector3d.YAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2R],P(0,y2End,rise),-Vector3d.YAxis,LastBuildWarnings)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第二跑踏步板",P(0,y2Start+flightRun*t,midH+midH*t),treadW,240.0,plateT,0.0)
    AddMember(parts,"顶层收口边梁",stringerProf,P(-halfW,y2End,rise-beamH*.5),P(halfW,y2End,rise-beamH*.5))
    if pipeProf is not None:
        AddMember(parts,"第二跑扶手",pipeProf,P(-halfW,y2Start,midH+topOff),P(-halfW,y2End,rise+topOff))
        AddMember(parts,"第二跑扶手",pipeProf,P(halfW,y2Start,midH+topOff),P(halfW,y2End,rise+topOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(-halfW,y2Start,midH+midOff),P(-halfW,y2End,rise+midOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(halfW,y2Start,midH+midOff),P(halfW,y2End,rise+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;y=y2Start+flightRun*t;z=midH+midH*t;botZ=midH+plateT if i==0 else z
            AddMember(parts,"扶手立柱",pipeProf,P(-halfW,y,botZ),P(-halfW,y,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(halfW,y,botZ),P(halfW,y,z+topOff))

def _build_lturn_stair(parts,stringerProf,railProf,runLength,width,riseHeight,railH,stepCount):
    flightRun=max(runLength,1500.0);flightW=max(width,800.0);platSize=max(flightW+100.0,1200.0)
    rise=max(riseHeight,1600.0);midH=rise*.5;railH=max(railH,1000.0)
    halfSteps=max(4,min(20,stepCount//2)) if stepCount>2 else max(4,min(18,int(math.floor(midH/175.0+.5))))
    basePlateT=14.0;plateT=8.0;treadW=max(300.0,flightW-stringerProf.B*.5)
    pipeProf=railProf or section("P42x3.5")
    landingColProf=SectionCatalogService.TryFindByName("F100x100x6") or SectionCatalogService.TryFindByName("HW150x150x7x10") or stringerProf
    topOff=railH+plateT;midOff=topOff*.52;stride=max(1,halfSteps//3)
    f1L=len(parts);AddMemberExtended(parts,"第一跑外梯梁",stringerProf,P(0,0,0),P(0,flightRun,midH),45.0)
    if len(parts)>f1L:
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1L],P(0,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    f1R=len(parts);AddMemberExtended(parts,"第一跑内梯梁",stringerProf,P(flightW,0,0),P(flightW,flightRun,midH),45.0)
    if len(parts)>f1R:
        SteelJointService.TrimMemberToPlane(parts[f1R],P(0,0,basePlateT),Vector3d.ZAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f1R],P(flightW,flightRun,midH),-Vector3d.YAxis,LastBuildWarnings)
    AddBasePlate(parts,"第一跑梯脚底板",P(0,0,0),160,180,basePlateT)
    AddBasePlate(parts,"第一跑梯脚底板",P(flightW,0,0),160,180,basePlateT)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第一跑踏步板",P(flightW*.5,flightRun*t,midH*t),treadW,240.0,plateT,0.0)
    if pipeProf is not None:
        AddMember(parts,"第一跑外扶手",pipeProf,P(0,0,topOff),P(0,flightRun,midH+topOff))
        AddMember(parts,"第一跑内扶手",pipeProf,P(flightW,0,topOff),P(flightW,flightRun,midH+topOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(0,0,midOff),P(0,flightRun,midH+midOff))
        AddMember(parts,"第一跑中横杆",pipeProf,P(flightW,0,midOff),P(flightW,flightRun,midH+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;y=flightRun*t;z=midH*t;botZ=midH+plateT if i==halfSteps else z
            AddMember(parts,"扶手立柱",pipeProf,P(0,y,botZ),P(0,y,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(flightW,y,botZ),P(flightW,y,z+topOff))
    py0=flightRun;py1=flightRun+platSize;beamH=max(80.0,stringerProf.H);platBeamZ=midH-beamH*.5
    landingBaseT=16.0;colTopZ=max(200.0,midH-beamH+2.0)
    for c in (P(0,py0,0),P(platSize,py0,0),P(0,py1,0),P(platSize,py1,0)):
        AddMember(parts,"转角平台支撑柱",landingColProf,P(c.X,c.Y,landingBaseT),P(c.X,c.Y,colTopZ))
        AddBasePlate(parts,"平台柱脚底板",c,landingColProf.H+80,landingColProf.B+80,landingBaseT)
    AddMember(parts,"转角平台边梁",stringerProf,P(0,py0,platBeamZ),P(platSize,py0,platBeamZ))
    AddMember(parts,"转角平台边梁",stringerProf,P(0,py1,platBeamZ),P(platSize,py1,platBeamZ))
    AddMember(parts,"转角平台边梁",stringerProf,P(0,py0,platBeamZ),P(0,py1,platBeamZ))
    AddMember(parts,"转角平台边梁",stringerProf,P(platSize,py0,platBeamZ),P(platSize,py1,platBeamZ))
    AddBasePlate(parts,"转角休息平台板",P(platSize*.5,(py0+py1)*.5,midH),platSize,platSize,plateT)
    if pipeProf is not None:
        pBaseZ=midH+plateT;pTopZ=midH+topOff;pMidZ=midH+midOff
        AddMember(parts,"平台护栏立柱",pipeProf,P(0,py1,pBaseZ),P(0,py1,pTopZ))
        AddMember(parts,"平台护栏立柱",pipeProf,P(platSize,py1,pBaseZ),P(platSize,py1,pTopZ))
        AddMember(parts,"转角平台扶手",pipeProf,P(0,py0,pTopZ),P(0,py1,pTopZ))
        AddMember(parts,"转角平台扶手",pipeProf,P(0,py1,pTopZ),P(platSize,py1,pTopZ))
        AddMember(parts,"转角平台中横杆",pipeProf,P(0,py0,pMidZ),P(0,py1,pMidZ))
        AddMember(parts,"转角平台中横杆",pipeProf,P(0,py1,pMidZ),P(platSize,py1,pMidZ))
        AddBasePlate(parts,"平台踢脚板",P(0,(py0+py1)*.5,pBaseZ),6.0,platSize,100.0)
        AddBasePlate(parts,"平台踢脚板",P(platSize*.5,py1,pBaseZ),platSize,6.0,100.0)
        if platSize>flightW+10.0:
            AddMember(parts,"内转角连杆",pipeProf,P(flightW,py0,pTopZ),P(platSize,py0,pTopZ))
            AddMember(parts,"内转角连杆",pipeProf,P(flightW,py0,pMidZ),P(platSize,py0,pMidZ))
            AddMember(parts,"外转角连杆",pipeProf,P(platSize,py0+flightW,pTopZ),P(platSize,py1,pTopZ))
            AddMember(parts,"外转角连杆",pipeProf,P(platSize,py0+flightW,pMidZ),P(platSize,py1,pMidZ))
    x2Start=platSize;x2End=platSize+flightRun;y2Back=py0+flightW
    f2Front=len(parts);AddMemberExtended(parts,"第二跑内梯梁",stringerProf,P(x2Start,py0,midH),P(x2End,py0,rise),45.0)
    if len(parts)>f2Front:
        SteelJointService.TrimMemberToPlane(parts[f2Front],P(x2Start,py0,midH),Vector3d.XAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2Front],P(x2End,py0,rise),-Vector3d.XAxis,LastBuildWarnings)
    f2Back=len(parts);AddMemberExtended(parts,"第二跑外梯梁",stringerProf,P(x2Start,y2Back,midH),P(x2End,y2Back,rise),45.0)
    if len(parts)>f2Back:
        SteelJointService.TrimMemberToPlane(parts[f2Back],P(x2Start,y2Back,midH),Vector3d.XAxis,LastBuildWarnings)
        SteelJointService.TrimMemberToPlane(parts[f2Back],P(x2End,y2Back,rise),-Vector3d.XAxis,LastBuildWarnings)
    for i in range(1,halfSteps):
        t=float(i)/halfSteps
        AddRotatedPlate(parts,"第二跑踏步板",P(x2Start+flightRun*t,py0+flightW*.5,midH+midH*t),240.0,treadW,plateT,0.0)
    AddMember(parts,"顶层收口边梁",stringerProf,P(x2End,py0,rise-beamH*.5),P(x2End,y2Back,rise-beamH*.5))
    if pipeProf is not None:
        AddMember(parts,"第二跑内扶手",pipeProf,P(x2Start,py0,midH+topOff),P(x2End,py0,rise+topOff))
        AddMember(parts,"第二跑外扶手",pipeProf,P(x2Start,y2Back,midH+topOff),P(x2End,y2Back,rise+topOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(x2Start,py0,midH+midOff),P(x2End,py0,rise+midOff))
        AddMember(parts,"第二跑中横杆",pipeProf,P(x2Start,y2Back,midH+midOff),P(x2End,y2Back,rise+midOff))
        for i in range(halfSteps+1):
            if i!=0 and i!=halfSteps and i%stride!=0:continue
            t=float(i)/halfSteps;x=x2Start+flightRun*t;z=midH+midH*t;botZ=midH+plateT if i==0 else z
            AddMember(parts,"扶手立柱",pipeProf,P(x,py0,botZ),P(x,py0,z+topOff))
            AddMember(parts,"扶手立柱",pipeProf,P(x,y2Back,botZ),P(x,y2Back,z+topOff))

def BuildWalkwayBridgeAssembly(parts,colProf,beamProf,braceProf,totalLength,width,deckH,railH,bayCount,zoneBaysXText=None,zoneBaysYText=None):
    if parts is None:return
    totalLength=max(totalLength,4000.0);width=max(width,1000.0);deckH=max(deckH,2000.0);railH=max(railH,1050.0)
    defaultBays=max(2,min(12,bayCount))
    xBays,_=_resolve_bay_layout(totalLength,defaultBays,zoneBaysXText,None)
    bays=len(xBays);bayXs=_build_cumulative_coords(xBays)
    pipeProf=section("P42x3.5");basePlateT=20.0;plateT=8.0;beamZ=deckH-beamProf.H*.5
    colTop=max(500.0,deckH-beamProf.H+2.0);halfColH=colProf.H*.5;halfColB=colProf.B*.5
    for i in range(bays+1):
        x=bayXs[i];refBay=xBays[min(i,bays-1)]
        curCol=_zone_section(refBay.ColumnSection,colProf);curBeam=_zone_section(refBay.BeamSection,beamProf)
        for y in (0.0,width):
            basePt=P(x,y,0)
            AddMember(parts,"通廊支墩柱",curCol,P(x,y,basePlateT),P(x,y,colTop))
            AddColumnBaseWithStiffeners(parts,basePt,curCol,basePlateT,120.0,"柱脚底板")
        AddMember(parts,"通廊横梁",curBeam,P(x,halfColB-2.0,deckH-curBeam.H*.5),P(x,width-halfColB+2.0,deckH-curBeam.H*.5))
    hasCustomBeam=any(str(b.BeamSection).strip() for b in xBays)
    if not hasCustomBeam:
        AddMember(parts,"通廊纵梁",beamProf,P(-halfColH,0,beamZ),P(totalLength+halfColH,0,beamZ))
        AddMember(parts,"通廊纵梁",beamProf,P(-halfColH,width,beamZ),P(totalLength+halfColH,width,beamZ))
    else:
        for i in range(bays):
            curBeam=_zone_section(xBays[i].BeamSection,beamProf)
            xA=-halfColH if i==0 else bayXs[i]
            xB=bayXs[i+1]+halfColH if i==bays-1 else bayXs[i+1]
            AddMember(parts,"通廊纵梁",curBeam,P(xA,0,deckH-curBeam.H*.5),P(xB,0,deckH-curBeam.H*.5))
            AddMember(parts,"通廊纵梁",curBeam,P(xA,width,deckH-curBeam.H*.5),P(xB,width,deckH-curBeam.H*.5))
    subY0=beamProf.B*.5-2.0;subY1=width-subY0
    for i in range(bays):
        x0=bayXs[i];x1=bayXs[i+1];segLen=x1-x0
        curSec=_zone_section(xBays[i].SecondarySection,braceProf)
        subInBay=max(1,int(math.ceil(segLen/1800.0)))
        for k in range(1,subInBay):
            x=x0+segLen*k/subInBay
            AddMember(parts,"通廊次梁",curSec,P(x,subY0,deckH-curSec.H*.5),P(x,subY1,deckH-curSec.H*.5))
        AddBasePlate(parts,"通廊花纹钢板",P((x0+x1)*.5,width*.5,deckH),segLen,width,plateT)
    braceZ0=150.0;braceZ1=max(braceZ0+500.0,colTop-100.0)
    for i in range(bays):
        if i!=0 and i!=bays-1:continue
        curBrace=_zone_section(xBays[i].BraceSection,braceProf)
        x0=bayXs[i];x1=bayXs[i+1]
        for y in (0.0,width):
            AddMember(parts,"柱间支撑",curBrace,P(x0,y,braceZ0),P(x1,y,braceZ1))
            AddMember(parts,"柱间支撑",curBrace,P(x1,y,braceZ0),P(x0,y,braceZ1))
    railBaseZ=deckH+plateT
    if pipeProf is not None:
        topZ=railBaseZ+railH;midZ=railBaseZ+railH*.52
        posts=max(3,int(math.ceil(totalLength/1500.0)))
        for y in (0.0,width):
            AddMember(parts,"通廊顶扶手",pipeProf,P(0,y,topZ),P(totalLength,y,topZ))
            AddMember(parts,"通廊中横杆",pipeProf,P(0,y,midZ),P(totalLength,y,midZ))
            for i in range(posts+1):
                x=totalLength*i/posts
                AddMember(parts,"通廊护栏立柱",pipeProf,P(x,y,railBaseZ),P(x,y,topZ))
            AddBasePlate(parts,"通廊踢脚板",P(totalLength*.5,y,railBaseZ),totalLength,6.0,100.0)

def BuildEquipmentFrameAssembly(parts,colProf,beamProf,braceProf,span,len,totalH,floorH,bayCount,zoneBaysXText=None,zoneBaysYText=None):
    if parts is None:return
    span=max(span,3000.0);len=max(len,2400.0);totalH=max(totalH,3600.0)
    tierH=floorH if floorH>1500.0 and floorH<totalH*.75 else totalH*.5
    floors=max(2,min(5,int(math.floor(totalH/tierH+.5))))
    defaultBaysX=max(1,min(4,min(bayCount,max(1,int(math.floor(span/2500.0))))))
    defaultBaysY=max(1,min(3,max(1,int(math.floor(len/2500.0)))))
    xBays,_=_resolve_bay_layout(span,defaultBaysX,zoneBaysXText,None)
    yBays,_=_resolve_bay_layout(len,defaultBaysY,zoneBaysYText,None)
    baysX=builtins.len(xBays);baysY=builtins.len(yBays)
    xCoords=_build_cumulative_coords(xBays);yCoords=_build_cumulative_coords(yBays)
    pipeProf=section("P42x3.5");basePlateT=22.0;plateT=8.0
    colTop=max(1000.0,totalH-beamProf.H+2.0);halfColH=colProf.H*.5;halfColB=colProf.B*.5
    for ix in range(baysX+1):
        curCol=_zone_section(xBays[min(ix,baysX-1)].ColumnSection,colProf)
        for iy in range(baysY+1):
            x=xCoords[ix];y=yCoords[iy];basePt=P(x,y,0)
            AddMember(parts,"框架柱",curCol,P(x,y,basePlateT),P(x,y,colTop))
            AddColumnBaseWithStiffeners(parts,basePt,curCol,basePlateT,140.0,"柱脚底板")
    subX0=beamProf.B*.5-2.0;subX1=span-subX0
    hasCustomXBeam=any(str(b.BeamSection).strip() for b in xBays)
    for f in range(1,floors+1):
        fTop=totalH*f/floors;bZ=fTop-beamProf.H*.5
        for iy in range(baysY+1):
            y=yCoords[iy]
            if not hasCustomXBeam:
                AddMember(parts,f"第{f}层主梁",beamProf,P(-halfColH,y,bZ),P(span+halfColH,y,bZ))
            else:
                for ix in range(baysX):
                    curBeam=_zone_section(xBays[ix].BeamSection,beamProf)
                    xA=-halfColH if ix==0 else xCoords[ix]
                    xB=xCoords[ix+1]+halfColH if ix==baysX-1 else xCoords[ix+1]
                    AddMember(parts,f"第{f}层主梁",curBeam,P(xA,y,fTop-curBeam.H*.5),P(xB,y,fTop-curBeam.H*.5))
        for ix in range(baysX+1):
            x=xCoords[ix]
            for iy in range(baysY):
                curYBeam=_zone_section(yBays[iy].BeamSection,beamProf)
                yA=yCoords[iy]+halfColB-2.0;yB=yCoords[iy+1]-halfColB+2.0
                if yB>yA+40.0:
                    AddMember(parts,f"第{f}层主梁",curYBeam,P(x,yA,fTop-curYBeam.H*.5),P(x,yB,fTop-curYBeam.H*.5))
        for iy in range(baysY):
            y=(yCoords[iy]+yCoords[iy+1])*.5
            curSec=_zone_section(yBays[iy].SecondarySection,braceProf)
            AddMember(parts,f"第{f}层次梁",curSec,P(subX0,y,fTop-curSec.H*.5),P(subX1,y,fTop-curSec.H*.5))
    AddBasePlate(parts,"顶层操作平台板",P(span*.5,len*.5,totalH),span,len,plateT)
    railBaseZ=totalH+plateT
    if pipeProf is not None:
        railH=1050.0;topZ=railBaseZ+railH;midZ=railBaseZ+railH*.52
        px=max(2,int(math.ceil(span/1500.0)));py=max(2,int(math.ceil(len/1500.0)))
        for y in (0.0,len):
            AddMember(parts,"顶层护栏扶手",pipeProf,P(0,y,topZ),P(span,y,topZ))
            AddMember(parts,"顶层护栏中杆",pipeProf,P(0,y,midZ),P(span,y,midZ))
            for i in range(px+1):
                AddMember(parts,"顶层护栏立柱",pipeProf,P(span*i/px,y,railBaseZ),P(span*i/px,y,topZ))
            AddBasePlate(parts,"顶层踢脚板",P(span*.5,y,railBaseZ),span,6.0,100.0)
        for x in (0.0,span):
            AddMember(parts,"顶层护栏扶手",pipeProf,P(x,0,topZ),P(x,len,topZ))
            AddMember(parts,"顶层护栏中杆",pipeProf,P(x,0,midZ),P(x,len,midZ))
            for i in range(1,py):
                AddMember(parts,"顶层护栏立柱",pipeProf,P(x,len*i/py,railBaseZ),P(x,len*i/py,topZ))
            AddBasePlate(parts,"顶层踢脚板",P(x,len*.5,railBaseZ),6.0,len,100.0)
    z1=totalH/floors-beamProf.H;bz0=150.0;bz1=max(bz0+400.0,z1-80.0)
    for x in (0.0,span):
        AddMember(parts,"柱间支撑",braceProf,P(x,0,bz0),P(x,len/baysY,bz1))
        AddMember(parts,"柱间支撑",braceProf,P(x,len/baysY,bz0),P(x,0,bz1))

def BuildIndustrialCorridorAssembly(parts,colProf,beamProf,braceProf,totalLength,rackWidth,topH,walkH,bayCount,zoneBaysXText=None):
    if parts is None:return
    totalLength=max(totalLength,8000.0);rackWidth=max(rackWidth,2800.0);topH=max(topH,5400.0)
    walkH=min(max(walkH,2400.0),topH-1800.0)
    defaultBays=max(2,min(8,bayCount))
    xBays,_=_resolve_bay_layout(totalLength,defaultBays,zoneBaysXText,None)
    bays=len(xBays);bayXs=_build_cumulative_coords(xBays)
    firstBayLen=max(1.0,xBays[0].BayLengthMm);basePlateT=20.0;walkW=1100.0;railH=1100.0
    for i in range(bays+1):
        x=bayXs[i];refBay=xBays[min(i,bays-1)]
        curCol=_zone_section(refBay.ColumnSection,colProf)
        curBeam=_zone_section(refBay.BeamSection,beamProf)
        curBrace=_zone_section(refBay.BraceSection,braceProf)
        for y in (0.0,rackWidth):
            AddMember(parts,"管廊立柱",curCol,P(x,y,basePlateT),P(x,y,topH))
            AddBasePlate(parts,"管廊柱脚底板",P(x,y,0),curCol.H+120,curCol.B+120,basePlateT)
        AddMember(parts,"管廊底层横梁",curBeam,P(x,0,walkH),P(x,rackWidth,walkH))
        AddMember(parts,"管廊顶层横梁",curBeam,P(x,0,topH),P(x,rackWidth,topH))
        AddMember(parts,"悬挑走道托梁",curBeam,P(x,-walkW,walkH),P(x,0,walkH))
        AddMemberExtended(parts,"走道斜撑",curBrace,P(x,0,walkH-950.0),P(x,-walkW*.72,walkH),14.0)
        AddMember(parts,"安全护栏立柱",curBrace,P(x,-walkW,walkH),P(x,-walkW,walkH+railH))
    firstBrace=_zone_section(xBays[0].BraceSection,braceProf)
    for y in (0.0,rackWidth):
        AddMember(parts,"管廊纵向系梁",beamProf,P(0,y,walkH),P(totalLength,y,walkH))
        AddMember(parts,"管廊纵向系梁",beamProf,P(0,y,topH),P(totalLength,y,topH))
        AddMemberExtended(parts,"管廊柱间交叉撑",firstBrace,P(0,y,basePlateT+80.0),P(firstBayLen,y,walkH),14.0)
        AddMemberExtended(parts,"管廊柱间交叉撑",firstBrace,P(firstBayLen,y,basePlateT+80.0),P(0,y,walkH),14.0)
    AddMember(parts,"走道外边梁",beamProf,P(0,-walkW,walkH),P(totalLength,-walkW,walkH))
    AddBasePlate(parts,"走道花纹钢板",P(totalLength*.5,-walkW*.5,walkH),totalLength,walkW,8.0)
    for frac in (0.5,1.0):
        AddMember(parts,"安全护栏扶手",braceProf,P(0,-walkW,walkH+railH*frac),P(totalLength,-walkW,walkH+railH*frac))
    stairRun=max(2200.0,walkH*1.05);stairW=800.0
    yS1=-walkW*.5-stairW*.5;yS2=-walkW*.5+stairW*.5
    AddMember(parts,"直跑梯梁",beamProf,P(-stairRun,yS1,0),P(0,yS1,walkH))
    AddMember(parts,"直跑梯梁",beamProf,P(-stairRun,yS2,0),P(0,yS2,walkH))
    AddMember(parts,"楼梯扶手",braceProf,P(-stairRun,yS1,950.0),P(0,yS1,walkH+950.0))
    AddMember(parts,"楼梯扶手",braceProf,P(-stairRun,yS2,950.0),P(0,yS2,walkH+950.0))
    steps=max(6,int(math.floor(walkH/240.0+.5)))
    for s in range(1,steps):
        t=float(s)/steps;sx=-stairRun*(1.0-t);sz=walkH*t
        AddBasePlate(parts,"花纹钢踏步板",P(sx,-walkW*.5,sz),220.0,stairW-20.0,6.0)
