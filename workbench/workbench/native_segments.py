# SPDX-License-Identifier: GPL-3.0-only
# Port of native ExtendedComponentGeometryHelper, 2fe138889d40724627edac1b2882d19310ed4590.
from .geometry import *
def Seg(name,role,*xyz): return (name,role,*xyz)

def Segment_SlabSpiralStair(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    rOut = max(1200.0, (sp * 0.5))
    rIn = max(450.0, (rOut - max(900.0, wd)))
    steps = max(10, min(28, (bays * 3)))
    totalAngle = (math.pi * 1.5)
    for i in range(int(0), int(steps), 1):
        a0 = ((totalAngle * i) / steps)
        a1 = ((totalAngle * ((i + 1))) / steps)
        z0 = ((ht * i) / steps)
        z1 = ((ht * ((i + 1))) / steps)
        c0 = math.cos(a0)
        s0 = math.sin(a0)
        c1 = math.cos(a1)
        s1 = math.sin(a1)
        segs.append(Seg("外螺旋斜梁", 1, (rOut * c0), (rOut * s0), z0, (rOut * c1), (rOut * s1), z1))
        segs.append(Seg("内螺旋斜梁", 1, (rIn * c0), (rIn * s0), z0, (rIn * c1), (rIn * s1), z1))
        segs.append(Seg("踏步板", 2, (rIn * c1), (rIn * s1), z1, (rOut * c1), (rOut * s1), z1))
        segs.append(Seg("外栏杆扶手", 2, (rOut * c0), (rOut * s0), (z0 + 1050.0), (rOut * c1), (rOut * s1), (z1 + 1050.0)))
        if ((i % 2) == 0):
            segs.append(Seg("栏杆立柱", 2, (rOut * c1), (rOut * s1), z1, (rOut * c1), (rOut * s1), (z1 + 1050.0)))
    return segs

def Segment_GratingPlateLayout(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    segs.append(Seg("平台包边纵梁", 0, 0, 0, ht, sp, 0, ht))
    segs.append(Seg("平台包边纵梁", 0, 0, wd, ht, sp, wd, ht))
    segs.append(Seg("平台包边横梁", 0, 0, 0, ht, 0, wd, ht))
    segs.append(Seg("平台包边横梁", 0, sp, 0, ht, sp, wd, ht))
    panels = max(2, int(math.ceil((sp / 1000.0))))
    pw = (sp / panels)
    for i in range(int(1), int(panels), 1):
        segs.append(Seg("格栅分板接缝梁", 1, (i * pw), 0, ht, (i * pw), wd, ht))
    crossBars = max(2, int(math.ceil((wd / 1200.0))))
    for j in range(int(1), int(crossBars), 1):
        segs.append(Seg("承载扁钢加劲横梁", 2, 0, (j * ((wd / crossBars))), ht, sp, (j * ((wd / crossBars))), ht))
    return segs

def Segment_RoofAccessLadder(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    lw = max(450.0, min(900.0, wd))
    segs.append(Seg("梯边主肢", 0, 0, 0, 0, 0, 0, (ht + 1100.0)))
    segs.append(Seg("梯边主肢", 0, 0, lw, 0, 0, lw, (ht + 1100.0)))
    segs.append(Seg("翻越女儿墙水平段", 1, 0, 0, (ht + 1100.0), 650.0, 0, (ht + 1100.0)))
    segs.append(Seg("翻越女儿墙水平段", 1, 0, lw, (ht + 1100.0), 650.0, lw, (ht + 1100.0)))
    rungs = max(6, int(((ht / 300.0))))
    for i in range(int(1), int((rungs + 1)), 1):
        z = (i * ((ht / rungs)))
        segs.append(Seg("踏棍", 2, 0, 0, z, 0, lw, z))
        if (((ht > 3000.0) and (z >= 2200.0)) and ((i % 3) == 0)):
            segs.append(Seg("安全护笼横箍", 2, 0, 0, z, (-700.0), (lw * 0.5), z))
            segs.append(Seg("安全护笼横箍", 2, 0, lw, z, (-700.0), (lw * 0.5), z))
    if (ht > 3000.0):
        segs.append(Seg("安全护笼竖向护条", 2, (-700.0), (lw * 0.5), 2200.0, (-700.0), (lw * 0.5), (ht + 1100.0)))
    return segs

def Segment_AngleSteelRoofTruss(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    ridgeH = max(1200.0, ht)
    eaveH = max(600.0, (ridgeH * 0.45))
    halfBays = max(2, int(bays / 2))
    dx = (sp / ((halfBays * 2)))
    for i in range(int(0), int((halfBays * 2)), 1):
        x0 = (i * dx)
        x1 = (((i + 1)) * dx)
        z0 = ((eaveH + ((((ridgeH - eaveH)) * i) / halfBays)) if (i < halfBays) else (ridgeH - ((((ridgeH - eaveH)) * ((i - halfBays))) / halfBays)))
        z1 = ((eaveH + ((((ridgeH - eaveH)) * ((i + 1))) / halfBays)) if (((i + 1)) <= halfBays) else (ridgeH - ((((ridgeH - eaveH)) * ((((i + 1)) - halfBays))) / halfBays)))
        segs.append(Seg("双角钢上弦", 0, x0, 0, z0, x1, 0, z1))
        segs.append(Seg("双角钢下弦", 1, x0, 0, 0, x1, 0, 0))
        segs.append(Seg("竖向腹杆", 2, x0, 0, 0, x0, 0, z0))
        segs.append(Seg("斜向腹杆", 2, x0, 0, (0 if (i < halfBays) else z0), x1, 0, (z1 if (i < halfBays) else 0)))
    segs.append(Seg("端竖杆", 2, sp, 0, 0, sp, 0, eaveH))
    return segs

def Segment_SteelTransferGirderTruss(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    panels = max(4, bays)
    dx = (sp / panels)
    for i in range(int(0), int(panels), 1):
        x0 = (i * dx)
        x1 = (((i + 1)) * dx)
        segs.append(Seg("桁架上弦杆", 0, x0, 0, ht, x1, 0, ht))
        segs.append(Seg("桁架下弦杆", 1, x0, 0, 0, x1, 0, 0))
        segs.append(Seg("竖腹杆", 2, x0, 0, 0, x0, 0, ht))
        segs.append(Seg("斜腹杆", 2, (x0 if ((i % 2) == 0) else x1), 0, 0, (x1 if ((i % 2) == 0) else x0), 0, ht))
        if (type == 'CraneTrussGirderBrake'):
            segs.append(Seg("制动桁架外弦", 1, x0, wd, ht, x1, wd, ht))
            segs.append(Seg("制动桁架水平斜杆", 2, x0, 0, ht, x1, wd, ht))
    segs.append(Seg("端竖杆", 2, sp, 0, 0, sp, 0, ht))
    return segs

def Segment_RoofSkylightFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    dx = (sp / bays)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * dx)
        segs.append(Seg("天窗立柱", 0, x, 0, 0, x, 0, (ht * 0.7)))
        segs.append(Seg("天窗立柱", 0, x, wd, 0, x, wd, (ht * 0.7)))
        segs.append(Seg("天窗屋面斜梁", 1, x, 0, (ht * 0.7), x, (wd * 0.5), ht))
        segs.append(Seg("天窗屋面斜梁", 1, x, wd, (ht * 0.7), x, (wd * 0.5), ht))
        segs.append(Seg("挡风板支架", 2, x, (-450.0), (ht * 0.2), x, (-450.0), (ht * 0.85)))
        segs.append(Seg("挡风板支架", 2, x, (wd + 450.0), (ht * 0.2), x, (wd + 450.0), (ht * 0.85)))
    segs.append(Seg("天窗纵向脊梁", 1, 0, (wd * 0.5), ht, sp, (wd * 0.5), ht))
    return segs

def Segment_SteppedLatticeColumn(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    lowerH = (ht * 0.65)
    legGap = max(700.0, wd)
    segs.append(Seg("下柱主肢", 0, 0, 0, 0, 0, 0, lowerH))
    segs.append(Seg("下柱吊车肢", 0, legGap, 0, 0, legGap, 0, lowerH))
    lacings = max(4, bays)
    dz = (lowerH / lacings)
    for i in range(int(0), int(lacings), 1):
        z0 = (i * dz)
        z1 = (((i + 1)) * dz)
        segs.append(Seg("缀条斜杆", 2, (0 if ((i % 2) == 0) else legGap), 0, z0, (legGap if ((i % 2) == 0) else 0), 0, z1))
        segs.append(Seg("水平缀条", 2, 0, 0, z1, legGap, 0, z1))
    segs.append(Seg("肩梁", 1, (-150.0), 0, lowerH, (legGap + 250.0), 0, lowerH))
    segs.append(Seg("上柱实腹柱", 0, 0, 0, lowerH, 0, 0, ht))
    segs.append(Seg("屋面联系梁", 1, 0, 0, ht, (sp * 0.35), 0, ht))
    return segs

def Segment_SphericalTankLegSupport(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    r = max(2200.0, (sp * 0.5))
    legs = max(6, min(12, (bays * 2)))
    legH = max(3000.0, (ht * 0.65))
    for i in range(int(0), int(legs), 1):
        a0 = (((2.0 * math.pi) * i) / legs)
        a1 = (((2.0 * math.pi) * ((((i + 1)) % legs))) / legs)
        x0 = (r * math.cos(a0))
        y0 = (r * math.sin(a0))
        x1 = (r * math.cos(a1))
        y1 = (r * math.sin(a1))
        segs.append(Seg("球罐赤道支柱", 0, x0, y0, 0, x0, y0, legH))
        segs.append(Seg("柱间拉杆", 2, x0, y0, 400.0, x1, y1, (legH - 400.0)))
        segs.append(Seg("柱间拉杆", 2, x1, y1, 400.0, x0, y0, (legH - 400.0)))
        segs.append(Seg("顶部环向系杆", 1, x0, y0, legH, x1, y1, legH))
    return segs

def Segment_TransmissionLineTower(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    baseW = max(2500.0, sp)
    topW = max(800.0, (baseW * 0.25))
    segCount = max(4, bays)
    for i in range(int(0), int(segCount), 1):
        t0 = (float(i) / segCount)
        t1 = (float(((i + 1))) / segCount)
        w0 = (baseW + (((topW - baseW)) * t0))
        w1 = (baseW + (((topW - baseW)) * t1))
        z0 = ((ht * 0.82) * t0)
        z1 = ((ht * 0.82) * t1)
        h0 = (w0 * 0.5)
        h1 = (w1 * 0.5)
        for sx in [(-1.0), 1.0]:
            for sy in [(-1.0), 1.0]:
                segs.append(Seg("铁塔主材", 0, (sx * h0), (sy * h0), z0, (sx * h1), (sy * h1), z1))
        segs.append(Seg("塔身斜材", 2, (-h0), (-h0), z0, h1, (-h1), z1))
        segs.append(Seg("塔身斜材", 2, h0, (-h0), z0, (-h1), (-h1), z1))
        segs.append(Seg("塔身斜材", 2, (-h0), h0, z0, h1, h1, z1))
        segs.append(Seg("塔身斜材", 2, h0, h0, z0, (-h1), h1, z1))
        segs.append(Seg("横隔材", 2, (-h1), (-h1), z1, h1, (-h1), z1))
        segs.append(Seg("横隔材", 2, (-h1), h1, z1, h1, h1, z1))
    armZ = (ht * 0.72)
    armSpan = (baseW * 1.45)
    segs.append(Seg("输电横担主梁", 1, ((-armSpan) * 0.5), 0, armZ, (armSpan * 0.5), 0, armZ))
    segs.append(Seg("横担斜拉杆", 2, ((-armSpan) * 0.5), 0, armZ, ((-topW) * 0.5), 0, (ht * 0.82)))
    segs.append(Seg("横担斜拉杆", 2, (armSpan * 0.5), 0, armZ, (topW * 0.5), 0, (ht * 0.82)))
    segs.append(Seg("地线顶架", 2, ((-topW) * 0.5), 0, (ht * 0.82), 0, 0, ht))
    segs.append(Seg("地线顶架", 2, (topW * 0.5), 0, (ht * 0.82), 0, 0, ht))
    return segs

def Segment_SteelConcreteCompositeGirderBridge(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    y1 = ((-wd) * 0.3)
    y2 = (wd * 0.3)
    segs.append(Seg("叠合主梁A", 0, 0, y1, ht, sp, y1, ht))
    segs.append(Seg("叠合主梁B", 0, 0, y2, ht, sp, y2, ht))
    dx = (sp / bays)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * dx)
        segs.append(Seg("横向联结横梁", 1, x, y1, ht, x, y2, ht))
        segs.append(Seg("混凝土桥面板边缘肋", 2, x, ((-wd) * 0.5), (ht + 260.0), x, (wd * 0.5), (ht + 260.0)))
    segs.append(Seg("桥面板左缘纵梁", 2, 0, ((-wd) * 0.5), (ht + 260.0), sp, ((-wd) * 0.5), (ht + 260.0)))
    segs.append(Seg("桥面板右缘纵梁", 2, 0, (wd * 0.5), (ht + 260.0), sp, (wd * 0.5), (ht + 260.0)))
    return segs

def Segment_SteelBridgePierCapBeam(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    colY1 = ((-wd) * 0.3)
    colY2 = (wd * 0.3)
    segs.append(Seg("钢桥墩柱1", 0, 0, colY1, 0, 0, colY1, ht))
    segs.append(Seg("钢桥墩柱2", 0, 0, colY2, 0, 0, colY2, ht))
    segs.append(Seg("系梁", 1, 0, colY1, (ht * 0.5), 0, colY2, (ht * 0.5)))
    segs.append(Seg("悬臂钢盖梁", 1, 0, ((-wd) * 0.55), ht, 0, (wd * 0.55), ht))
    segs.append(Seg("支座垫石", 2, 0, ((-wd) * 0.4), (ht + 180.0), 0, ((-wd) * 0.4), (ht + 320.0)))
    segs.append(Seg("支座垫石", 2, 0, (wd * 0.4), (ht + 180.0), 0, (wd * 0.4), (ht + 320.0)))
    return segs

def Segment_BulkTransferStationFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    floors = max(2, min(5, bays))
    dz = (ht / floors)
    for x in [0.0, sp]:
        for y in [0.0, wd]:
            segs.append(Seg("转运站主钢柱", 0, x, y, 0, x, y, ht))
    for f in range(int(1), int((floors + 1)), 1):
        z = (f * dz)
        segs.append(Seg("转运层纵梁", 1, 0, 0, z, sp, 0, z))
        segs.append(Seg("转运层纵梁", 1, 0, wd, z, sp, wd, z))
        segs.append(Seg("转运层横梁", 1, 0, 0, z, 0, wd, z))
        segs.append(Seg("转运层横梁", 1, sp, 0, z, sp, wd, z))
        segs.append(Seg("竖向支撑", 2, 0, 0, (z - dz), sp, 0, z))
    beltZ0 = (ht * 0.52)
    beltZ1 = (ht * 0.85)
    yB1 = (wd * 0.30)
    yB2 = (wd * 0.70)
    segs.append(Seg("皮带通道斜纵梁", 1, ((-sp) * 0.35), yB1, beltZ0, (sp * 0.45), yB1, beltZ1))
    segs.append(Seg("皮带通道斜纵梁", 1, ((-sp) * 0.35), yB2, beltZ0, (sp * 0.45), yB2, beltZ1))
    segs.append(Seg("皮带通道支承柱", 0, ((-sp) * 0.35), yB1, 0, ((-sp) * 0.35), yB1, beltZ0))
    segs.append(Seg("皮带通道支承柱", 0, ((-sp) * 0.35), yB2, 0, ((-sp) * 0.35), yB2, beltZ0))
    chuteTopZ = (ht * 0.82)
    chuteBotZ = (ht * 0.30)
    segs.append(Seg("斜向溜槽主棱梁", 2, (sp * 0.35), yB1, chuteTopZ, (sp * 0.72), yB1, chuteBotZ))
    segs.append(Seg("斜向溜槽主棱梁", 2, (sp * 0.35), yB2, chuteTopZ, (sp * 0.72), yB2, chuteBotZ))
    segs.append(Seg("溜槽底口环梁", 1, (sp * 0.72), yB1, chuteBotZ, (sp * 0.72), yB2, chuteBotZ))
    segs.append(Seg("下层受料皮带纵梁", 1, (sp * 0.55), yB1, (chuteBotZ * 0.85), (sp * 1.30), yB1, (chuteBotZ * 0.85)))
    segs.append(Seg("下层受料皮带纵梁", 1, (sp * 0.55), yB2, (chuteBotZ * 0.85), (sp * 1.30), yB2, (chuteBotZ * 0.85)))
    return segs

def Segment_BoilerSteelFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    floors = max(3, min(6, bays))
    dz = (ht / floors)
    for x in [0.0, (sp * 0.5), sp]:
        for y in [0.0, wd]:
            segs.append(Seg("锅炉主钢柱", 0, x, y, 0, x, y, ht))
    for f in range(int(1), int((floors + 1)), 1):
        z = (f * dz)
        segs.append(Seg("锅炉刚性环梁", 1, 0, 0, z, sp, 0, z))
        segs.append(Seg("锅炉刚性环梁", 1, 0, wd, z, sp, wd, z))
        segs.append(Seg("锅炉刚性环梁", 1, 0, 0, z, 0, wd, z))
        segs.append(Seg("锅炉刚性环梁", 1, sp, 0, z, sp, wd, z))
        segs.append(Seg("锅炉竖向交叉支撑", 2, 0, 0, (z - dz), (sp * 0.5), 0, z))
        segs.append(Seg("锅炉竖向交叉支撑", 2, sp, wd, (z - dz), (sp * 0.5), wd, z))
    girderZ = (ht + max(600.0, (ht * 0.06)))
    segs.append(Seg("顶层主大板梁", 1, 0, (wd * 0.30), girderZ, sp, (wd * 0.30), girderZ))
    segs.append(Seg("顶层主大板梁", 1, 0, (wd * 0.70), girderZ, sp, (wd * 0.70), girderZ))
    segs.append(Seg("顶层横向大板梁", 1, (sp * 0.25), 0, girderZ, (sp * 0.25), wd, girderZ))
    segs.append(Seg("顶层横向大板梁", 1, (sp * 0.50), 0, girderZ, (sp * 0.50), wd, girderZ))
    segs.append(Seg("顶层横向大板梁", 1, (sp * 0.75), 0, girderZ, (sp * 0.75), wd, girderZ))
    hangBotZ = (ht * 0.28)
    for hx in [(sp * 0.25), (sp * 0.50), (sp * 0.75)]:
        for hy in [(wd * 0.30), (wd * 0.70)]:
            segs.append(Seg("锅炉悬吊吊杆", 2, hx, hy, girderZ, hx, hy, hangBotZ))
    return segs

def Segment_OffshoreJacketFoundation(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    botR = max(2500.0, (sp * 0.5))
    topR = max(1500.0, (botR * 0.65))
    levels = max(3, min(6, bays))
    dz = ((ht * 0.8) / levels)
    for i in range(int(0), int(levels), 1):
        r0 = (botR + ((((topR - botR)) * i) / levels))
        r1 = (botR + ((((topR - botR)) * ((i + 1))) / levels))
        z0 = (i * dz)
        z1 = (((i + 1)) * dz)
        for sx in [(-1.0), 1.0]:
            for sy in [(-1.0), 1.0]:
                segs.append(Seg("导管腿柱", 0, (sx * r0), (sy * r0), z0, (sx * r1), (sy * r1), z1))
        segs.append(Seg("水平横撑", 1, (-r1), (-r1), z1, r1, (-r1), z1))
        segs.append(Seg("水平横撑", 1, (-r1), r1, z1, r1, r1, z1))
        segs.append(Seg("导管架X斜撑", 2, (-r0), (-r0), z0, r1, (-r1), z1))
        segs.append(Seg("导管架X斜撑", 2, r0, (-r0), z0, (-r1), (-r1), z1))
    segs.append(Seg("过渡段立柱", 0, 0, 0, (ht * 0.8), 0, 0, ht))
    return segs

def Segment_SubstationGantry500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    baySpan = max(12000.0, sp)
    baseHalfY = max(1600.0, (wd * 0.5))
    colH = max(14000.0, ht)
    nBays = max(1, min(8, bays))
    endOutX = max(1800.0, (wd * 0.45))
    topCapR = 380.0
    colSegs = 5
    for i in range(int(0), int((nBays + 1)), 1):
        xCol = (i * baySpan)
        isEndCol = (((i == 0) or (i == nBays)))
        outDir = ((-1.0) if ((i == 0)) else 1.0)
        if isEndCol:
            bx = [xCol, xCol, (xCol + (outDir * endOutX))]
            by = [(-baseHalfY), baseHalfY, 0.0]
            tx = [xCol, xCol, (xCol + (outDir * topCapR))]
            ty = [(-topCapR), topCapR, 0.0]
            for leg in range(int(0), int(3), 1):
                segs.append(Seg("GZ-1端柱主材", 0, bx[leg], by[leg], 0, tx[leg], ty[leg], colH))
            for k in range(int(0), int(colSegs), 1):
                u0 = (float(k) / colSegs)
                u1 = (float(((k + 1))) / colSegs)
                z0 = (colH * u0)
                z1 = (colH * u1)
                for e in range(int(0), int(3), 1):
                    n = (((e + 1)) % 3)
                    ax0 = (bx[e] + (((tx[e] - bx[e])) * u0))
                    ay0 = (by[e] + (((ty[e] - by[e])) * u0))
                    ax1 = (bx[e] + (((tx[e] - bx[e])) * u1))
                    ay1 = (by[e] + (((ty[e] - by[e])) * u1))
                    cx0 = (bx[n] + (((tx[n] - bx[n])) * u0))
                    cy0 = (by[n] + (((ty[n] - by[n])) * u0))
                    cx1 = (bx[n] + (((tx[n] - bx[n])) * u1))
                    cy1 = (by[n] + (((ty[n] - by[n])) * u1))
                    segs.append(Seg("GZ-1柱身横隔", 2, ax1, ay1, z1, cx1, cy1, z1))
                    segs.append(Seg("GZ-1柱身斜腹杆", 2, ax0, ay0, z0, cx1, cy1, z1))
                    segs.append(Seg("GZ-1柱身斜腹杆", 2, cx0, cy0, z0, ax1, ay1, z1))
        else:
            segs.append(Seg("GZ-2中柱主材", 0, xCol, (-baseHalfY), 0, xCol, (-topCapR), colH))
            segs.append(Seg("GZ-2中柱主材", 0, xCol, baseHalfY, 0, xCol, topCapR, colH))
            for k in range(int(0), int(colSegs), 1):
                u0 = (float(k) / colSegs)
                u1 = (float(((k + 1))) / colSegs)
                z0 = (colH * u0)
                z1 = (colH * u1)
                y0 = (baseHalfY + (((topCapR - baseHalfY)) * u0))
                y1 = (baseHalfY + (((topCapR - baseHalfY)) * u1))
                segs.append(Seg("GZ-2柱身横隔", 2, xCol, (-y1), z1, xCol, y1, z1))
                segs.append(Seg("GZ-2柱身斜腹杆", 2, xCol, (-y0), z0, xCol, y1, z1))
                segs.append(Seg("GZ-2柱身斜腹杆", 2, xCol, y0, z0, xCol, (-y1), z1))
        if (isEndCol or ((i % 2) == 0)):
            blzH = max(12000.0, (colH * 0.65))
            zMid1 = (colH + (blzH * 0.45))
            zMid2 = (colH + (blzH * 0.78))
            segs.append(Seg("BLZ-1避雷针下段", 0, xCol, 0, colH, xCol, 0, zMid1))
            segs.append(Seg("BLZ-1避雷针中段", 1, xCol, 0, zMid1, xCol, 0, zMid2))
            segs.append(Seg("BLZ-1避雷针上段", 2, xCol, 0, zMid2, xCol, 0, (colH + blzH)))
        else:
            dzH = max(6500.0, (colH * 0.32))
            segs.append(Seg("DZ-1柱顶避雷线柱", 0, xCol, 0, colH, xCol, 0, (colH + dzH)))
    beamH = max(1800.0, min(2600.0, (baySpan * 0.082)))
    beamHalfW = max(650.0, (beamH * 0.38))
    zTop = colH
    zBot = (colH - beamH)
    panels = max(8, min(16, int(round((baySpan / 2200.0)))))
    for b in range(int(0), int(nBays), 1):
        xStart = (b * baySpan)
        xEnd = (((b + 1)) * baySpan)
        dx = (((xEnd - xStart)) / panels)
        segs.append(Seg("GL-1格构梁上弦", 1, xStart, 0, zTop, xEnd, 0, zTop))
        segs.append(Seg("GL-1格构梁下弦", 1, xStart, (-beamHalfW), zBot, xEnd, (-beamHalfW), zBot))
        segs.append(Seg("GL-1格构梁下弦", 1, xStart, beamHalfW, zBot, xEnd, beamHalfW, zBot))
        segs.append(Seg("GDB梁上走道纵梁", 2, xStart, (-200.0), (zBot + 80.0), xEnd, (-200.0), (zBot + 80.0)))
        segs.append(Seg("GDB梁上走道纵梁", 2, xStart, 200.0, (zBot + 80.0), xEnd, 200.0, (zBot + 80.0)))
        for p in range(int(0), int((panels + 1)), 1):
            x = (xStart + (p * dx))
            segs.append(Seg("GL-1梁底横撑", 2, x, (-beamHalfW), zBot, x, beamHalfW, zBot))
            segs.append(Seg("GL-1梁侧竖腹杆", 2, x, (-beamHalfW), zBot, x, 0, zTop))
            segs.append(Seg("GL-1梁侧竖腹杆", 2, x, beamHalfW, zBot, x, 0, zTop))
            if (p < panels):
                xNext = (x + dx)
                if ((p % 2) == 0):
                    segs.append(Seg("GL-1梁侧斜腹杆", 2, x, (-beamHalfW), zBot, xNext, 0, zTop))
                    segs.append(Seg("GL-1梁侧斜腹杆", 2, x, beamHalfW, zBot, xNext, 0, zTop))
                    segs.append(Seg("GL-1梁底平联", 2, x, (-beamHalfW), zBot, xNext, beamHalfW, zBot))
                else:
                    segs.append(Seg("GL-1梁侧斜腹杆", 2, x, 0, zTop, xNext, (-beamHalfW), zBot))
                    segs.append(Seg("GL-1梁侧斜腹杆", 2, x, 0, zTop, xNext, beamHalfW, zBot))
                    segs.append(Seg("GL-1梁底平联", 2, x, beamHalfW, zBot, xNext, (-beamHalfW), zBot))
    return segs

def Segment_GantryEndColumn500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    baseHalfY = max(1400.0, (sp * 0.5))
    outX = max(1600.0, wd)
    colH = max(10000.0, ht)
    topR = 380.0
    segsCount = max(4, min(10, bays))
    bx = [0.0, 0.0, (-outX)]
    by = [(-baseHalfY), baseHalfY, 0.0]
    tx = [0.0, 0.0, (-topR)]
    ty = [(-topR), topR, 0.0]
    for leg in range(int(0), int(3), 1):
        segs.append(Seg("GZ-1端柱主钢管", 0, bx[leg], by[leg], 0, tx[leg], ty[leg], colH))
    for k in range(int(0), int(segsCount), 1):
        u0 = (float(k) / segsCount)
        u1 = (float(((k + 1))) / segsCount)
        z0 = (colH * u0)
        z1 = (colH * u1)
        for e in range(int(0), int(3), 1):
            n = (((e + 1)) % 3)
            ax0 = (bx[e] + (((tx[e] - bx[e])) * u0))
            ay0 = (by[e] + (((ty[e] - by[e])) * u0))
            ax1 = (bx[e] + (((tx[e] - bx[e])) * u1))
            ay1 = (by[e] + (((ty[e] - by[e])) * u1))
            cx0 = (bx[n] + (((tx[n] - bx[n])) * u0))
            cy0 = (by[n] + (((ty[n] - by[n])) * u0))
            cx1 = (bx[n] + (((tx[n] - bx[n])) * u1))
            cy1 = (by[n] + (((ty[n] - by[n])) * u1))
            segs.append(Seg("GZ-1水平横隔", 1, ax1, ay1, z1, cx1, cy1, z1))
            segs.append(Seg("GZ-1交叉斜腹杆", 2, ax0, ay0, z0, cx1, cy1, z1))
            segs.append(Seg("GZ-1交叉斜腹杆", 2, cx0, cy0, z0, ax1, ay1, z1))
    return segs

def Segment_GantryMidColumn500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    baseHalfY = max(1400.0, (sp * 0.5))
    colH = max(10000.0, ht)
    topHalfY = 360.0
    segsCount = max(4, min(10, bays))
    segs.append(Seg("GZ-2中柱主钢管", 0, 0, (-baseHalfY), 0, 0, (-topHalfY), colH))
    segs.append(Seg("GZ-2中柱主钢管", 0, 0, baseHalfY, 0, 0, topHalfY, colH))
    for k in range(int(0), int(segsCount), 1):
        u0 = (float(k) / segsCount)
        u1 = (float(((k + 1))) / segsCount)
        z0 = (colH * u0)
        z1 = (colH * u1)
        y0 = (baseHalfY + (((topHalfY - baseHalfY)) * u0))
        y1 = (baseHalfY + (((topHalfY - baseHalfY)) * u1))
        segs.append(Seg("GZ-2水平横隔", 1, 0, (-y1), z1, 0, y1, z1))
        segs.append(Seg("GZ-2交叉斜腹杆", 2, 0, (-y0), z0, 0, y1, z1))
        segs.append(Seg("GZ-2交叉斜腹杆", 2, 0, y0, z0, 0, (-y1), z1))
    return segs

def Segment_GantryLatticeBeam500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    beamSpan = max(8000.0, sp)
    halfW = max(550.0, (wd * 0.5))
    beamH = max(1200.0, ht)
    panels = max(6, min(18, bays))
    dx = (beamSpan / panels)
    segs.append(Seg("GL-1格构梁上弦", 0, 0, 0, beamH, beamSpan, 0, beamH))
    segs.append(Seg("GL-1格构梁下弦", 1, 0, (-halfW), 0, beamSpan, (-halfW), 0))
    segs.append(Seg("GL-1格构梁下弦", 1, 0, halfW, 0, beamSpan, halfW, 0))
    for p in range(int(0), int((panels + 1)), 1):
        x = (p * dx)
        segs.append(Seg("GL-1梁底横撑", 2, x, (-halfW), 0, x, halfW, 0))
        segs.append(Seg("GL-1梁侧竖腹杆", 2, x, (-halfW), 0, x, 0, beamH))
        segs.append(Seg("GL-1梁侧竖腹杆", 2, x, halfW, 0, x, 0, beamH))
        if (p < panels):
            xn = (x + dx)
            if ((p % 2) == 0):
                segs.append(Seg("GL-1梁侧斜腹杆", 2, x, (-halfW), 0, xn, 0, beamH))
                segs.append(Seg("GL-1梁侧斜腹杆", 2, x, halfW, 0, xn, 0, beamH))
                segs.append(Seg("GL-1梁底平联", 2, x, (-halfW), 0, xn, halfW, 0))
            else:
                segs.append(Seg("GL-1梁侧斜腹杆", 2, x, 0, beamH, xn, (-halfW), 0))
                segs.append(Seg("GL-1梁侧斜腹杆", 2, x, 0, beamH, xn, halfW, 0))
                segs.append(Seg("GL-1梁底平联", 2, x, halfW, 0, xn, (-halfW), 0))
    return segs

def Segment_GantryBeamWalkway500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    walkLen = max(2000.0, sp)
    halfW = max(180.0, (wd * 0.5))
    segsCount = max(4, min(14, bays))
    dx = (walkLen / segsCount)
    segs.append(Seg("GDB边角钢纵梁", 1, 0, (-halfW), 0, walkLen, (-halfW), 0))
    segs.append(Seg("GDB边角钢纵梁", 1, 0, halfW, 0, walkLen, halfW, 0))
    for i in range(int(0), int((segsCount + 1)), 1):
        x = (i * dx)
        segs.append(Seg("GDB横肋与固定管", 2, x, (-halfW), 0, x, halfW, 0))
        segs.append(Seg("GDB连接支腿", 2, x, ((-halfW) + 30.0), (-110.0), x, ((-halfW) + 30.0), 0))
        segs.append(Seg("GDB连接支腿", 2, x, (halfW - 30.0), (-110.0), x, (halfW - 30.0), 0))
    segs.append(Seg("GDB格栅纵向承载筋", 2, 0, ((-halfW) * 0.45), 0, walkLen, ((-halfW) * 0.45), 0))
    segs.append(Seg("GDB格栅纵向承载筋", 2, 0, 0, 0, walkLen, 0, 0))
    segs.append(Seg("GDB格栅纵向承载筋", 2, 0, (halfW * 0.45), 0, walkLen, (halfW * 0.45), 0))
    return segs

def Segment_GantryGroundWirePost500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    postH = max(3000.0, ht)
    segs.append(Seg("DZ-1避雷线主钢管", 0, 0, 0, 0, 0, 0, postH))
    segs.append(Seg("DZ-1顶部挂线耳板", 1, 0, 0, (postH - 180.0), 385.0, 0, (postH - 180.0)))
    return segs

def Segment_TaperedLightningRod500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    rodH = max(10000.0, ht)
    z1 = (rodH * 0.31)
    z2 = (rodH * 0.56)
    z3 = (rodH * 0.76)
    z4 = (rodH * 0.93)
    z5 = (rodH * 0.97)
    segs.append(Seg("BLZ-1避雷针底部主段", 0, 0, 0, 0, 0, 0, z1))
    segs.append(Seg("BLZ-1避雷针下中段", 0, 0, 0, z1, 0, 0, z2))
    segs.append(Seg("BLZ-1避雷针中段", 1, 0, 0, z2, 0, 0, z3))
    segs.append(Seg("BLZ-1避雷针上中段", 1, 0, 0, z3, 0, 0, z4))
    segs.append(Seg("BLZ-1避雷针上部细段", 2, 0, 0, z4, 0, 0, z5))
    segs.append(Seg("BLZ-1避雷针针尖", 2, 0, 0, z5, 0, 0, rodH))
    return segs

def Segment_GantryAccessLadder500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    ladderH = max(4000.0, ht)
    halfW = max(200.0, (wd * 0.5))
    bracketDepth = 360.0
    segs.append(Seg("GT爬梯左侧立管", 1, 0, (-halfW), 0, 0, (-halfW), ladderH))
    segs.append(Seg("GT爬梯右侧立管", 1, 0, halfW, 0, 0, halfW, ladderH))
    segs.append(Seg("GT防坠落中央导轨", 2, (-25.0), 0, 300.0, (-25.0), 0, ladderH))
    rungs = max(8, int(round((ladderH / 300.0))))
    for r in range(int(1), int((rungs + 1)), 1):
        zr = (r * ((ladderH / ((rungs + 1)))))
        segs.append(Seg("GT爬梯踏棍", 2, 0, (-halfW), zr, 0, halfW, zr))
    brackets = max(2, int(math.ceil((ladderH / 2400.0))))
    for b in range(int(0), int((brackets + 1)), 1):
        zb = min((ladderH - 200.0), (600.0 + ((b * ((ladderH - 800.0))) / max(1, brackets))))
        segs.append(Seg("GT固定支架撑臂", 1, 0, (-halfW), zb, (-bracketDepth), (-halfW), zb))
        segs.append(Seg("GT固定支架撑臂", 1, 0, halfW, zb, (-bracketDepth), halfW, zb))
        segs.append(Seg("GT柱身抱箍横梁", 1, (-bracketDepth), ((-halfW) - 60.0), zb, (-bracketDepth), (halfW + 60.0), zb))
    return segs

def Segment_DirectAirCoolingPlatform(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    platH = max(12000.0, ht)
    rows = max(2, min(6, bayCount))
    cols = max(2, min(6, int(round((wd / 10000.0)))))
    dx = (sp / rows)
    dy = (wd / cols)
    aFrameH = max(6500.0, (dx * 0.85))
    wallH = (aFrameH + 2200.0)
    for i in range(int(0), int((rows + 1)), 1):
        x = (i * dx)
        for j in range(int(0), int((cols + 1)), 1):
            y = (j * dy)
            segs.append(Seg("ACC空冷支柱", 0, x, y, 0, x, y, platH))
            if ((i < rows) and (((j == 0) or (j == cols)))):
                segs.append(Seg("ACC柱间支撑", 2, x, y, 0, (x + dx), y, platH))
    for i in range(int(0), int((rows + 1)), 1):
        segs.append(Seg("ACC平台主梁", 1, (i * dx), 0, platH, (i * dx), wd, platH))
    for j in range(int(0), int((cols + 1)), 1):
        segs.append(Seg("ACC平台纵梁", 1, 0, (j * dy), platH, sp, (j * dy), platH))
    for i in range(int(0), int(rows), 1):
        xm = (((i + 0.5)) * dx)
        segs.append(Seg("ACC风机桥架梁", 1, xm, 0, (platH - 1200.0), xm, wd, (platH - 1200.0)))
        for j in range(int(0), int((cols + 1)), 1):
            y = (j * dy)
            segs.append(Seg("ACC A型斜柱左", 1, ((i * dx) + 300.0), y, platH, xm, y, (platH + aFrameH)))
            segs.append(Seg("ACC A型斜柱右", 1, ((((i + 1)) * dx) - 300.0), y, platH, xm, y, (platH + aFrameH)))
            segs.append(Seg("ACC A型水平系杆", 2, ((i * dx) + (dx * 0.25)), y, (platH + (aFrameH * 0.5)), ((((i + 1)) * dx) - (dx * 0.25)), y, (platH + (aFrameH * 0.5))))
        segs.append(Seg("ACC A型顶脊梁", 1, xm, 0, (platH + aFrameH), xm, wd, (platH + aFrameH)))
    for i in range(int(0), int((rows + 1)), 1):
        x = (i * dx)
        segs.append(Seg("ACC挡风墙立柱", 2, x, 0, platH, x, 0, (platH + wallH)))
        segs.append(Seg("ACC挡风墙立柱", 2, x, wd, platH, x, wd, (platH + wallH)))
    segs.append(Seg("ACC挡风墙横梁", 2, 0, 0, (platH + (wallH * 0.5)), sp, 0, (platH + (wallH * 0.5))))
    segs.append(Seg("ACC挡风墙横梁", 2, 0, wd, (platH + (wallH * 0.5)), sp, wd, (platH + (wallH * 0.5))))
    segs.append(Seg("ACC挡风墙顶梁", 2, 0, 0, (platH + wallH), sp, 0, (platH + wallH)))
    segs.append(Seg("ACC挡风墙顶梁", 2, 0, wd, (platH + wallH), sp, wd, (platH + wallH)))
    return segs

def Segment_CoalBunkerSteelHopper(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    topW = max(3000.0, sp)
    topD = max(3000.0, wd)
    totalH = max(4500.0, ht)
    upperH = (totalH * 0.38)
    outR = max(400.0, (min(topW, topD) * 0.14))
    hx = (topW * 0.5)
    hy = (topD * 0.5)
    sq = np.array([[(-hx), (-hy)], [hx, (-hy)], [hx, hy], [(-hx), hy]], dtype=float)
    for i in range(int(0), int(4), 1):
        nxt = (((i + 1)) % 4)
        segs.append(Seg("煤斗上口主环梁", 0, sq[i, 0], sq[i, 1], totalH, sq[nxt, 0], sq[nxt, 1], totalH))
        segs.append(Seg("煤斗直段下环梁", 1, sq[i, 0], sq[i, 1], (totalH - upperH), sq[nxt, 0], sq[nxt, 1], (totalH - upperH)))
        segs.append(Seg("煤斗直段竖向加劲肋", 1, sq[i, 0], sq[i, 1], (totalH - upperH), sq[i, 0], sq[i, 1], totalH))
        ox = (600.0 if (sq[i, 0] > 0) else (-600.0))
        oy = (600.0 if (sq[i, 1] > 0) else (-600.0))
        segs.append(Seg("煤斗支承牛腿", 0, sq[i, 0], sq[i, 1], (totalH - 350.0), (sq[i, 0] + ox), (sq[i, 1] + oy), (totalH - 350.0)))
    nRibs = 12
    for k in range(int(0), int(nRibs), 1):
        ang = (((2.0 * math.pi) * k) / nRibs)
        cx = math.cos(ang)
        sy = math.sin(ang)
        scale = (1.0 / max((abs(cx) / hx), (abs(sy) / hy)))
        tx = (cx * scale)
        ty = (sy * scale)
        bx = (outR * cx)
        by = (outR * sy)
        segs.append(Seg("上方下圆过渡肋", 1, tx, ty, (totalH - upperH), bx, by, 0))
        segs.append(Seg("直段壁面竖向加劲肋", 2, tx, ty, (totalH - upperH), tx, ty, totalH))
    tiers = max(2, min(6, bayCount))
    for t in range(int(1), int((tiers + 1)), 1):
        frac = (float(t) / ((tiers + 1)))
        z = (frac * ((totalH - upperH)))
        for k in range(int(0), int(nRibs), 1):
            a0 = (((2.0 * math.pi) * k) / nRibs)
            a1 = (((2.0 * math.pi) * ((((k + 1)) % nRibs))) / nRibs)
            s0 = (1.0 / max((abs(math.cos(a0)) / hx), (abs(math.sin(a0)) / hy)))
            s1 = (1.0 / max((abs(math.cos(a1)) / hx), (abs(math.sin(a1)) / hy)))
            x0 = (((outR * math.cos(a0)) * ((1.0 - frac))) + ((math.cos(a0) * s0) * frac))
            y0 = (((outR * math.sin(a0)) * ((1.0 - frac))) + ((math.sin(a0) * s0) * frac))
            x1 = (((outR * math.cos(a1)) * ((1.0 - frac))) + ((math.cos(a1) * s1) * frac))
            y1 = (((outR * math.sin(a1)) * ((1.0 - frac))) + ((math.sin(a1) * s1) * frac))
            segs.append(Seg("煤斗环向加劲环", 2, x0, y0, z, x1, y1, z))
    for k in range(int(0), int(nRibs), 1):
        a0 = (((2.0 * math.pi) * k) / nRibs)
        a1 = (((2.0 * math.pi) * ((((k + 1)) % nRibs))) / nRibs)
        segs.append(Seg("下口圆形出口环", 0, (outR * math.cos(a0)), (outR * math.sin(a0)), 0, (outR * math.cos(a1)), (outR * math.sin(a1)), 0))
    return segs

def Segment_BlastFurnaceSteelFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    fw = max(10000.0, sp)
    fd = max(10000.0, wd)
    fh = max(22000.0, ht)
    levels = max(3, min(7, bayCount))
    cols = np.array([[0, 0], [fw, 0], [fw, fd], [0, fd]], dtype=float)
    for i in range(int(0), int(4), 1):
        segs.append(Seg("高炉框架主柱", 0, cols[i, 0], cols[i, 1], 0, cols[i, 0], cols[i, 1], fh))
    for lv in range(int(1), int((levels + 1)), 1):
        z = ((fh * lv) / levels)
        zPrev = ((fh * ((lv - 1))) / levels)
        for i in range(int(0), int(4), 1):
            nxt = (((i + 1)) % 4)
            segs.append(Seg("高炉炉体平台主梁", 1, cols[i, 0], cols[i, 1], z, cols[nxt, 0], cols[nxt, 1], z))
            segs.append(Seg("高炉柱间X支撑", 2, cols[i, 0], cols[i, 1], zPrev, cols[nxt, 0], cols[nxt, 1], z))
    segs.append(Seg("炉顶检修吊梁", 0, (-2500.0), (fd * 0.5), (fh + 1800.0), (fw + 2500.0), (fd * 0.5), (fh + 1800.0)))
    segs.append(Seg("炉顶吊梁立柱", 1, 0, (fd * 0.5), fh, 0, (fd * 0.5), (fh + 1800.0)))
    segs.append(Seg("炉顶吊梁立柱", 1, fw, (fd * 0.5), fh, fw, (fd * 0.5), (fh + 1800.0)))
    stoveX = (fw + 5500.0)
    stoveH = (fh * 0.65)
    stoveY0 = (fd * 0.2)
    stoveY1 = (fd * 0.8)
    segs.append(Seg("热风炉平台立柱", 1, stoveX, stoveY0, 0, stoveX, stoveY0, stoveH))
    segs.append(Seg("热风炉平台立柱", 1, stoveX, stoveY1, 0, stoveX, stoveY1, stoveH))
    segs.append(Seg("热风炉平台靠炉立柱", 1, fw, stoveY0, 0, fw, stoveY0, stoveH))
    segs.append(Seg("热风炉平台靠炉立柱", 1, fw, stoveY1, 0, fw, stoveY1, stoveH))
    stoveTiers = [(stoveH * 0.35), (stoveH * 0.68), stoveH]
    prevStoveZ = 0.0
    for st in range(int(0), int(len(stoveTiers)), 1):
        zSt = stoveTiers[st]
        segs.append(Seg("热风炉平台靠炉边梁", 1, fw, stoveY0, zSt, fw, stoveY1, zSt))
        segs.append(Seg("热风炉连廊主梁", 1, fw, stoveY0, zSt, stoveX, stoveY0, zSt))
        segs.append(Seg("热风炉连廊主梁", 1, fw, stoveY1, zSt, stoveX, stoveY1, zSt))
        segs.append(Seg("热风炉平台端梁", 1, stoveX, stoveY0, zSt, stoveX, stoveY1, zSt))
        segs.append(Seg("热风炉平台柱间斜撑", 2, stoveX, stoveY0, prevStoveZ, stoveX, stoveY1, zSt))
        segs.append(Seg("热风炉平台柱间斜撑", 2, stoveX, stoveY1, prevStoveZ, stoveX, stoveY0, zSt))
        segs.append(Seg("热风炉平台柱间斜撑", 2, fw, stoveY0, prevStoveZ, stoveX, stoveY0, zSt))
        segs.append(Seg("热风炉平台柱间斜撑", 2, fw, stoveY1, prevStoveZ, stoveX, stoveY1, zSt))
        prevStoveZ = zSt
    segs.append(Seg("下降管斜向支架", 2, fw, (fd * 0.5), fh, stoveX, (fd * 0.5), stoveTiers[1]))
    segs.append(Seg("下降管支架竖杆", 2, stoveX, (fd * 0.5), stoveTiers[1], stoveX, (fd * 0.5), stoveH))
    return segs

def Segment_EspScrReactorSteelFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    bays = max(2, min(6, bayCount))
    dx = (sp / bays)
    hopperH = max(3200.0, (ht * 0.26))
    catLayers = max(2, min(4, bays))
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * dx)
        segs.append(Seg("反应器主立柱", 0, x, 0, 0, x, 0, ht))
        segs.append(Seg("反应器主立柱", 0, x, wd, 0, x, wd, ht))
        segs.append(Seg("灰斗顶主横梁", 1, x, 0, hopperH, x, wd, hopperH))
        segs.append(Seg("反应器顶梁", 1, x, 0, ht, x, wd, ht))
        if (i < bays):
            segs.append(Seg("反应器竖向支撑", 2, x, 0, 0, (x + dx), 0, hopperH))
            segs.append(Seg("反应器竖向支撑", 2, x, wd, 0, (x + dx), wd, hopperH))
            xm = (x + (dx * 0.5))
            ym = (wd * 0.5)
            zOut = (hopperH * 0.25)
            segs.append(Seg("灰斗斜棱角钢", 2, x, 0, hopperH, (xm - 300.0), (ym - 300.0), zOut))
            segs.append(Seg("灰斗斜棱角钢", 2, (x + dx), 0, hopperH, (xm + 300.0), (ym - 300.0), zOut))
            segs.append(Seg("灰斗斜棱角钢", 2, (x + dx), wd, hopperH, (xm + 300.0), (ym + 300.0), zOut))
            segs.append(Seg("灰斗斜棱角钢", 2, x, wd, hopperH, (xm - 300.0), (ym + 300.0), zOut))
            segs.append(Seg("灰斗底口环梁", 2, (xm - 300.0), (ym - 300.0), zOut, (xm + 300.0), (ym - 300.0), zOut))
            segs.append(Seg("灰斗底口环梁", 2, (xm + 300.0), (ym - 300.0), zOut, (xm + 300.0), (ym + 300.0), zOut))
            segs.append(Seg("灰斗底口环梁", 2, (xm + 300.0), (ym + 300.0), zOut, (xm - 300.0), (ym + 300.0), zOut))
            segs.append(Seg("灰斗底口环梁", 2, (xm - 300.0), (ym + 300.0), zOut, (xm - 300.0), (ym - 300.0), zOut))
    for lv in range(int(1), int((catLayers + 1)), 1):
        z = (hopperH + ((((ht - hopperH)) * lv) / ((catLayers + 1))))
        for i in range(int(0), int((bays + 1)), 1):
            x = (i * dx)
            segs.append(Seg("催化剂层承重横梁", 1, x, 0, z, x, wd, z))
        segs.append(Seg("催化剂层纵梁", 1, 0, 0, z, sp, 0, z))
        segs.append(Seg("催化剂层纵梁", 1, 0, wd, z, sp, wd, z))
        segs.append(Seg("催化剂层中梁", 1, 0, (wd * 0.5), z, sp, (wd * 0.5), z))
    segs.append(Seg("催化剂检修吊梁", 0, (-1800.0), (wd * 0.5), (ht + 1400.0), (sp + 1800.0), (wd * 0.5), (ht + 1400.0)))
    segs.append(Seg("检修吊梁支腿", 2, 0, (wd * 0.5), ht, 0, (wd * 0.5), (ht + 1400.0)))
    segs.append(Seg("检修吊梁支腿", 2, sp, (wd * 0.5), ht, sp, (wd * 0.5), (ht + 1400.0)))
    return segs

def Segment_CableStayedBridgePylonAnchor(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    pylonH = max(30000.0, ht)
    baseW = max(14000.0, wd)
    topW = max(2200.0, (baseW * 0.16))
    hy0 = (baseW * 0.5)
    hy1 = (topW * 0.5)
    zMid = (pylonH * 0.28)
    hyMid = (hy0 * 1.05)
    segs.append(Seg("钢索塔下塔柱左", 0, 0, (-hy0), 0, 0, (-hyMid), zMid))
    segs.append(Seg("钢索塔下塔柱右", 0, 0, hy0, 0, 0, hyMid, zMid))
    segs.append(Seg("钢索塔中上塔柱左", 0, 0, (-hyMid), zMid, 0, (-hy1), pylonH))
    segs.append(Seg("钢索塔中上塔柱右", 0, 0, hyMid, zMid, 0, hy1, pylonH))
    zBeam1 = zMid
    zBeam2 = (pylonH * 0.62)
    hy2 = (hyMid + (((hy1 - hyMid)) * ((((zBeam2 - zMid)) / ((pylonH - zMid))))))
    segs.append(Seg("索塔下横梁", 1, 0, (-hyMid), zBeam1, 0, hyMid, zBeam1))
    segs.append(Seg("索塔中横梁", 1, 0, (-hy2), zBeam2, 0, hy2, zBeam2))
    segs.append(Seg("索塔上横梁", 1, 0, (-hy1), (pylonH - 800.0), 0, hy1, (pylonH - 800.0)))
    anchorPairs = max(4, min(10, bayCount))
    anchorStartZ = (pylonH * 0.68)
    anchorEndZ = (pylonH * 0.96)
    for k in range(int(0), int(anchorPairs), 1):
        za = (anchorStartZ + ((((anchorEndZ - anchorStartZ)) * k) / max(1, (anchorPairs - 1))))
        hyA = (hyMid + (((hy1 - hyMid)) * ((((za - zMid)) / ((pylonH - zMid))))))
        segs.append(Seg("塔内钢锚箱横隔", 1, (-750.0), (-hyA), za, 750.0, (-hyA), za))
        segs.append(Seg("塔内钢锚箱横隔", 1, (-750.0), hyA, za, 750.0, hyA, za))
        ang = ((((32.0 + ((22.0 * k) / max(1, (anchorPairs - 1))))) * math.pi) / 180.0)
        stubL = 3200.0
        segs.append(Seg("斜拉索锚固导管", 2, 0, (-hyA), za, (stubL * math.cos(ang)), (-hyA), (za - (stubL * math.sin(ang)))))
        segs.append(Seg("斜拉索锚固导管", 2, 0, (-hyA), za, ((-stubL) * math.cos(ang)), (-hyA), (za - (stubL * math.sin(ang)))))
        segs.append(Seg("斜拉索锚固导管", 2, 0, hyA, za, (stubL * math.cos(ang)), hyA, (za - (stubL * math.sin(ang)))))
        segs.append(Seg("斜拉索锚固导管", 2, 0, hyA, za, ((-stubL) * math.cos(ang)), hyA, (za - (stubL * math.sin(ang)))))
    return segs

def Segment_HighwaySignGantry(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    clearH = max(5500.0, ht)
    beamH = max(1200.0, min(2200.0, (sp * 0.065)))
    beamW = max(1000.0, min(1600.0, wd))
    hy = (beamW * 0.5)
    segsN = max(6, min(20, int(round((sp / 2200.0)))))
    dx = (sp / segsN)
    for xCol in [0.0, sp]:
        segs.append(Seg("门架主立柱管", 0, xCol, (-hy), 0, xCol, (-hy), (clearH + beamH)))
        segs.append(Seg("门架主立柱管", 0, xCol, hy, 0, xCol, hy, (clearH + beamH)))
        colPanels = max(3, int(round((clearH / 1600.0))))
        for c in range(int(0), int(colPanels), 1):
            z0 = ((clearH * c) / colPanels)
            z1 = ((clearH * ((c + 1))) / colPanels)
            segs.append(Seg("立柱横缀管", 2, xCol, (-hy), z1, xCol, hy, z1))
            segs.append(Seg("立柱斜腹管", 2, xCol, (-hy), z0, xCol, hy, z1))
    segs.append(Seg("横梁下弦管", 0, 0, (-hy), clearH, sp, (-hy), clearH))
    segs.append(Seg("横梁下弦管", 0, 0, hy, clearH, sp, hy, clearH))
    segs.append(Seg("横梁上弦管", 0, 0, (-hy), (clearH + beamH), sp, (-hy), (clearH + beamH)))
    segs.append(Seg("横梁上弦管", 0, 0, hy, (clearH + beamH), sp, hy, (clearH + beamH)))
    for i in range(int(0), int((segsN + 1)), 1):
        x = (i * dx)
        segs.append(Seg("横梁竖腹杆", 2, x, (-hy), clearH, x, (-hy), (clearH + beamH)))
        segs.append(Seg("横梁竖腹杆", 2, x, hy, clearH, x, hy, (clearH + beamH)))
        segs.append(Seg("横梁底平联", 2, x, (-hy), clearH, x, hy, clearH))
        if (i < segsN):
            segs.append(Seg("横梁斜腹杆", 2, x, (-hy), clearH, (x + dx), (-hy), (clearH + beamH)))
            segs.append(Seg("横梁斜腹杆", 2, x, hy, (clearH + beamH), (x + dx), hy, clearH))
    ladderTopZ = (clearH + beamH)
    segs.append(Seg("门架检修爬梯立杆", 2, (-450.0), (-220.0), 0, (-450.0), (-220.0), ladderTopZ))
    segs.append(Seg("门架检修爬梯立杆", 2, (-450.0), 220.0, 0, (-450.0), 220.0, ladderTopZ))
    rungCount = max(6, int(math.floor((ladderTopZ / 350.0))))
    for r in range(int(1), int((rungCount + 1)), 1):
        zr = ((ladderTopZ * r) / rungCount)
        segs.append(Seg("门架检修爬梯踏步", 2, (-450.0), (-220.0), zr, (-450.0), 220.0, zr))
    tiePanels = max(3, int(round((clearH / 1600.0))))
    for c in range(int(1), int((tiePanels + 1)), 1):
        zTie = ((clearH * c) / tiePanels)
        segs.append(Seg("爬梯连柱撑杆", 2, (-450.0), (-220.0), zTie, 0.0, (-220.0), zTie))
        segs.append(Seg("爬梯连柱撑杆", 2, (-450.0), 220.0, zTie, 0.0, 220.0, zTie))
    segs.append(Seg("爬梯连柱撑杆", 2, (-450.0), (-220.0), ladderTopZ, 0.0, (-220.0), ladderTopZ))
    segs.append(Seg("爬梯连柱撑杆", 2, (-450.0), 220.0, ladderTopZ, 0.0, 220.0, ladderTopZ))
    for i in range(int(0), int((segsN + 1)), 1):
        x = (i * dx)
        segs.append(Seg("横梁检修护栏立柱", 2, x, hy, ladderTopZ, x, hy, (ladderTopZ + 1050.0)))
    segs.append(Seg("横梁检修护栏中杆", 2, 0, hy, (ladderTopZ + 550.0), sp, hy, (ladderTopZ + 550.0)))
    segs.append(Seg("横梁检修护栏", 2, 0, hy, (ladderTopZ + 1050.0), sp, hy, (ladderTopZ + 1050.0)))
    return segs

def Segment_RebarTrussDeckUnit(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    deckL = max(1500.0, sp)
    deckW = max(576.0, min(1200.0, wd))
    trussH = max(70.0, min(270.0, ht))
    trussCount = max(2, min(6, int(round((deckW / 200.0)))))
    pitch = (deckW / trussCount)
    step = 200.0
    steps = max(4, int(round((deckL / step))))
    dx = (deckL / steps)
    segs.append(Seg("镀锌底板边肋", 1, 0, 0, 0, deckL, 0, 0))
    segs.append(Seg("镀锌底板边肋", 1, 0, deckW, 0, deckL, deckW, 0))
    segs.append(Seg("端头支座封堵板", 1, 0, 0, 0, 0, deckW, 0))
    segs.append(Seg("端头支座封堵板", 1, deckL, 0, 0, deckL, deckW, 0))
    for t in range(int(0), int(trussCount), 1):
        yc = (((t + 0.5)) * pitch)
        halfBot = min(45.0, (pitch * 0.28))
        segs.append(Seg("桁架上弦钢筋", 0, 0, yc, trussH, deckL, yc, trussH))
        segs.append(Seg("桁架下弦钢筋", 1, 0, (yc - halfBot), 15.0, deckL, (yc - halfBot), 15.0))
        segs.append(Seg("桁架下弦钢筋", 1, 0, (yc + halfBot), 15.0, deckL, (yc + halfBot), 15.0))
        for s in range(int(0), int(steps), 1):
            x0 = (s * dx)
            xm = (((s + 0.5)) * dx)
            x1 = (((s + 1)) * dx)
            segs.append(Seg("桁架腹杆钢筋", 2, x0, (yc - halfBot), 15.0, xm, yc, trussH))
            segs.append(Seg("桁架腹杆钢筋", 2, xm, yc, trussH, x1, (yc - halfBot), 15.0))
            segs.append(Seg("桁架腹杆钢筋", 2, x0, (yc + halfBot), 15.0, xm, yc, trussH))
            segs.append(Seg("桁架腹杆钢筋", 2, xm, yc, trussH, x1, (yc + halfBot), 15.0))
    return segs

def Segment_RidgeVentilatorFrame(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    ventL = max(3000.0, sp)
    throatW = max(1500.0, min(9000.0, wd))
    ventH = max(1200.0, min(5500.0, ht))
    bays = max(2, min(12, bayCount))
    dx = (ventL / bays)
    hw = (throatW * 0.5)
    outerW = (hw * 1.45)
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * dx)
        segs.append(Seg("气楼喉口立柱", 0, x, (-hw), 0, x, (-hw), (ventH * 0.45)))
        segs.append(Seg("气楼喉口立柱", 0, x, hw, 0, x, hw, (ventH * 0.45)))
        segs.append(Seg("气楼弧形主拱架", 1, x, (-outerW), (ventH * 0.35), x, ((-hw) * 0.95), (ventH * 0.82)))
        segs.append(Seg("气楼弧形主拱架", 1, x, ((-hw) * 0.95), (ventH * 0.82), x, 0, ventH))
        segs.append(Seg("气楼弧形主拱架", 1, x, 0, ventH, x, (hw * 0.95), (ventH * 0.82)))
        segs.append(Seg("气楼弧形主拱架", 1, x, (hw * 0.95), (ventH * 0.82), x, outerW, (ventH * 0.35)))
        segs.append(Seg("气楼挡风板支架", 2, x, (-hw), 0, x, (-outerW), (ventH * 0.35)))
        segs.append(Seg("气楼挡风板支架", 2, x, hw, 0, x, outerW, (ventH * 0.35)))
        segs.append(Seg("气楼内部水平系杆", 2, x, (-hw), (ventH * 0.45), x, hw, (ventH * 0.45)))
    segs.append(Seg("气楼顶脊檩条", 1, 0, 0, ventH, ventL, 0, ventH))
    segs.append(Seg("气楼挡风板纵梁", 2, 0, (-outerW), (ventH * 0.35), ventL, (-outerW), (ventH * 0.35)))
    segs.append(Seg("气楼挡风板纵梁", 2, 0, outerW, (ventH * 0.35), ventL, outerW, (ventH * 0.35)))
    segs.append(Seg("气楼喉口泛水边梁", 1, 0, (-hw), 0, ventL, (-hw), 0))
    segs.append(Seg("气楼喉口泛水边梁", 1, 0, hw, 0, ventL, hw, 0))
    segs.append(Seg("气楼纵向斜撑", 2, 0, (-hw), 0, dx, (-hw), (ventH * 0.45)))
    segs.append(Seg("气楼纵向斜撑", 2, (ventL - dx), hw, 0, ventL, hw, (ventH * 0.45)))
    return segs

def Segment_FlexibleCablePvSupport(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    cableSpan = max(15000.0, min(40000.0, sp))
    rackW = max(2200.0, wd)
    postH = max(2600.0, ht)
    sag = max(180.0, (cableSpan * 0.015))
    anchorOut = max(2800.0, (postH * 0.85))
    segsN = max(6, min(16, (bayCount * 2)))
    dx = (cableSpan / segsN)
    for xEnd in [0.0, cableSpan]:
        dir = ((-1.0) if (xEnd == 0.0) else 1.0)
        segs.append(Seg("柔性光伏端边柱", 0, xEnd, 0, 0, xEnd, 0, postH))
        segs.append(Seg("柔性光伏端边柱", 0, xEnd, rackW, 0, xEnd, rackW, postH))
        segs.append(Seg("端柱顶横梁", 1, xEnd, 0, postH, xEnd, rackW, postH))
        segs.append(Seg("端柱柱间斜撑", 2, xEnd, 0, 0, xEnd, rackW, postH))
        segs.append(Seg("端部斜拉锚固索", 2, xEnd, 0, postH, (xEnd + (dir * anchorOut)), 0, 0))
        segs.append(Seg("端部斜拉锚固索", 2, xEnd, rackW, postH, (xEnd + (dir * anchorOut)), rackW, 0))
    for i in range(int(0), int(segsN), 1):
        x0 = (i * dx)
        x1 = (((i + 1)) * dx)
        u0 = (((x0 / cableSpan)) - 0.5)
        u1 = (((x1 / cableSpan)) - 0.5)
        z0 = (postH - (sag * ((1.0 - ((4.0 * u0) * u0)))))
        z1 = (postH - (sag * ((1.0 - ((4.0 * u1) * u1)))))
        segs.append(Seg("主承重预应力钢绞线", 1, x0, 0, z0, x1, 0, z1))
        segs.append(Seg("主承重预应力钢绞线", 1, x0, rackW, z0, x1, rackW, z1))
        segs.append(Seg("光伏组件横向檩条", 2, x1, 0, z1, x1, rackW, z1))
    midX = (cableSpan * 0.5)
    midZ = (postH - sag)
    segs.append(Seg("跨中抗风稳定撑杆", 2, midX, 0, midZ, midX, 0, (midZ - 1200.0)))
    segs.append(Seg("跨中抗风稳定撑杆", 2, midX, rackW, midZ, midX, rackW, (midZ - 1200.0)))
    segs.append(Seg("跨中抗风稳定索", 2, 0, 0, (postH * 0.55), midX, 0, (midZ - 1200.0)))
    segs.append(Seg("跨中抗风稳定索", 2, midX, 0, (midZ - 1200.0), cableSpan, 0, (postH * 0.55)))
    segs.append(Seg("跨中抗风稳定索", 2, 0, rackW, (postH * 0.55), midX, rackW, (midZ - 1200.0)))
    segs.append(Seg("跨中抗风稳定索", 2, midX, rackW, (midZ - 1200.0), cableSpan, rackW, (postH * 0.55)))
    return segs

SEGMENTS = {
    'SlabSpiralStair': Segment_SlabSpiralStair,
    'GratingPlateLayout': Segment_GratingPlateLayout,
    'RoofAccessLadder': Segment_RoofAccessLadder,
    'AngleSteelRoofTruss': Segment_AngleSteelRoofTruss,
    'SteelTransferGirderTruss': Segment_SteelTransferGirderTruss,
    'CraneTrussGirderBrake': Segment_SteelTransferGirderTruss,
    'RoofSkylightFrame': Segment_RoofSkylightFrame,
    'SteppedLatticeColumn': Segment_SteppedLatticeColumn,
    'SphericalTankLegSupport': Segment_SphericalTankLegSupport,
    'TransmissionLineTower': Segment_TransmissionLineTower,
    'SteelConcreteCompositeGirderBridge': Segment_SteelConcreteCompositeGirderBridge,
    'SteelBridgePierCapBeam': Segment_SteelBridgePierCapBeam,
    'BulkTransferStationFrame': Segment_BulkTransferStationFrame,
    'BoilerSteelFrame': Segment_BoilerSteelFrame,
    'OffshoreJacketFoundation': Segment_OffshoreJacketFoundation,
    'SubstationGantry500kV': Segment_SubstationGantry500kV,
    'GantryEndColumn500kV': Segment_GantryEndColumn500kV,
    'GantryMidColumn500kV': Segment_GantryMidColumn500kV,
    'GantryLatticeBeam500kV': Segment_GantryLatticeBeam500kV,
    'GantryBeamWalkway500kV': Segment_GantryBeamWalkway500kV,
    'GantryGroundWirePost500kV': Segment_GantryGroundWirePost500kV,
    'TaperedLightningRod500kV': Segment_TaperedLightningRod500kV,
    'GantryAccessLadder500kV': Segment_GantryAccessLadder500kV,
    'DirectAirCoolingPlatform': Segment_DirectAirCoolingPlatform,
    'CoalBunkerSteelHopper': Segment_CoalBunkerSteelHopper,
    'BlastFurnaceSteelFrame': Segment_BlastFurnaceSteelFrame,
    'EspScrReactorSteelFrame': Segment_EspScrReactorSteelFrame,
    'CableStayedBridgePylonAnchor': Segment_CableStayedBridgePylonAnchor,
    'HighwaySignGantry': Segment_HighwaySignGantry,
    'RebarTrussDeckUnit': Segment_RebarTrussDeckUnit,
    'RidgeVentilatorFrame': Segment_RidgeVentilatorFrame,
    'FlexibleCablePvSupport': Segment_FlexibleCablePvSupport,
}
def BuildSegmentParts(parts,p,c,b,r,s,l,h,n):
    """Native extended component member roles + actual supplemental plates."""
    from dataclasses import replace
    key=p.StructureType
    s=max(s,600.);l=max(l,300.);h=max(h,300.)
    if key=="CableStayedBridgePylonAnchor":
        hr=max(30000,h);minh=max(1200,min(2200,hr*.032));minb=max(900,min(1600,hr*.024))
        c=replace(c,Shape="WeldedBox",H=max(c.H,minh),B=max(c.B,minb),Tw=max(c.Tw,28),Tf=max(c.Tf,32))
        b=replace(b,Shape="WeldedBox",H=max(b.H,minh*.78),B=max(b.B,minb*.78),Tw=max(b.Tw,24),Tf=max(b.Tf,28))
    segs=SEGMENTS[key](key,s,l,h,n)
    for name,role,x0,y0,z0,x1,y1,z1 in segs:
        AddMember(parts,name,(c,b,r)[role],P(x0,y0,z0),P(x1,y1,z1))
    if key=="RebarTrussDeckUnit":AddBasePlate(parts,"镀锌钢承板底板",P(s*.5,l*.5,0),s,l,1.)
    elif key=="CoalBunkerSteelHopper":
        outR=max(400,min(max(3000,s),max(3000,l))*.14);ro=outR+120;ri=max(150,outR-15)
        add(parts,"原煤斗出料口法兰环板",f"RING20xD{2*ro:g}/d{2*ri:g}",cylinder_axis(P.Origin,P(0,0,20),ro,ri),P.Origin,P(0,0,20),"plate")
    elif key=="CableStayedBridgePylonAnchor":
        ph=max(30000,h);bw=max(14000,l);tw=max(2200,bw*.16);hy0=bw/2;hy1=tw/2;zm=ph*.28;hm=hy0*1.05
        for frac in (.74,.84,.93):
            z=ph*frac;hy=hm+(hy1-hm)*(z-zm)/(ph-zm)
            for side,y in (("左",-hy),("右",hy)):AddBasePlate(parts,side+"塔柱钢锚箱承压板",P(0,y,z),max(1500,c.H+260),max(1100,c.B+220),40)
    elif key=="SubstationGantry500kV":
        bs=max(12000,s);y=max(1600,l/2);ch=max(14000,h);nb=max(1,min(8,n));out=max(1800,l*.45);foot=max(680,c.H+240)
        for i in range(nb+1):
            x=i*bs
            for Y in [-y,y]:AddBasePlate(parts,"构架柱脚法兰底板",P(x,Y,0),foot,foot,32)
            if i in (0,nb):AddBasePlate(parts,"GZ-1端柱外肢底板",P(x+(-out if i==0 else out),0,0),foot,foot,32)
            AddBasePlate(parts,"构架柱顶节点板",P(x,0,ch-20),1100,1100,40)
    elif key in ("GantryEndColumn500kV","GantryMidColumn500kV"):
        y=max(1400,s*.5);ch=max(10000,h);foot=max(680,c.H+240)
        for Y in [-y,y]:AddBasePlate(parts,"柱脚法兰底板",P(0,Y,0),foot,foot,32)
        if key=="GantryEndColumn500kV":
            AddBasePlate(parts,"GZ-1外肢法兰底板",P(-max(1600,l),0,0),foot,foot,32)
            AddBasePlate(parts,"GZ-1柱顶刚性节点板",P(-120,0,ch-20),1150,1150,40)
        else:AddBasePlate(parts,"GZ-2柱顶连接封板",P(0,0,ch-20),700,1440,36)
    elif key=="GantryLatticeBeam500kV":
        bs=max(8000,s);hw=max(550,l*.5);bh=max(1200,h)
        for x in (0,bs):
            AddBasePlate(parts,"GL-1端头法兰连接板",P(x,0,bh),420,420,24)
            for y in (-hw,hw):AddBasePlate(parts,"GL-1下弦端板",P(x,y,0),340,340,20)
    elif key=="GantryBeamWalkway500kV":
        wl=max(2000,s);AddBasePlate(parts,"GDB钢格栅走道板",P(wl/2,0,-10),wl,max(340,l-22),20)
    elif key=="GantryGroundWirePost500kV":
        fw=max(680,c.H+200);AddBasePlate(parts,"DZ-1底部加劲法兰盘",P.Origin,fw,fw,28)
        AddBasePlate(parts,"DZ-1顶部封板",P(0,0,max(3000,h)),c.H+60,c.H+60,20)
    elif key=="TaperedLightningRod500kV":
        rh=max(10000,h);fb=max(680,c.H+200);AddBasePlate(parts,"BLZ-1底座法兰盘",P.Origin,fb,fb,28)
        for f,w in zip((.31,.56,.76,.93),(.92,.76,.62,.48)):AddBasePlate(parts,"BLZ-1分段连接法兰",P(0,0,rh*f),fb*w,fb*w,22)
    elif key=="GantryAccessLadder500kV":AddBasePlate(parts,"GT防攀爬安全门板",P(30,0,1800),16,max(420,l+20),900)

def Segment_LoadingRackPlatform(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    bays = max(2, min(10, bayCount))
    bayL = (sp / bays)
    platH = max(3200.0, (ht * 0.55))
    roofH = max((platH + 3400.0), ht)
    canopyOut = max(2200.0, (wd * 0.75))
    for i in range(int(0), int((bays + 1)), 1):
        x = (i * bayL)
        segs.append(Seg("栈台主立柱", 0, x, 0, 0, x, 0, roofH))
        segs.append(Seg("栈台主立柱", 0, x, wd, 0, x, wd, roofH))
        segs.append(Seg("栈台平台横梁", 1, x, 0, platH, x, wd, platH))
        segs.append(Seg("防雨棚悬挑主梁", 1, x, (-canopyOut), (roofH - 350.0), x, (wd * 0.5), roofH))
        segs.append(Seg("防雨棚悬挑主梁", 1, x, (wd + canopyOut), (roofH - 350.0), x, (wd * 0.5), roofH))
        segs.append(Seg("防坠落龙门横梁", 2, x, ((-canopyOut) * 0.65), (platH + 2600.0), x, (wd + (canopyOut * 0.65)), (platH + 2600.0)))
        segs.append(Seg("栈台护栏立柱", 2, x, 0, platH, x, 0, (platH + 1050.0)))
        segs.append(Seg("栈台护栏立柱", 2, x, wd, platH, x, wd, (platH + 1050.0)))
        if (i < bays):
            xm = (x + (bayL * 0.5))
            segs.append(Seg("活动折梯斜梁", 2, (xm - 350.0), wd, platH, (xm - 350.0), (wd + 1450.0), (platH - 650.0)))
            segs.append(Seg("活动折梯斜梁", 2, (xm + 350.0), wd, platH, (xm + 350.0), (wd + 1450.0), (platH - 650.0)))
            treadCount = 6
            for t in range(int(1), int((treadCount + 1)), 1):
                frac = (float(t) / treadCount)
                yt = (wd + (1450.0 * frac))
                zt = (platH - (650.0 * frac))
                segs.append(Seg("活动折梯踏步横档", 2, (xm - 350.0), yt, zt, (xm + 350.0), yt, zt))
    segs.append(Seg("栈台纵梁", 1, 0, 0, platH, sp, 0, platH))
    segs.append(Seg("栈台纵梁", 1, 0, wd, platH, sp, wd, platH))
    segs.append(Seg("防雨棚屋脊檩条", 2, 0, (wd * 0.5), roofH, sp, (wd * 0.5), roofH))
    segs.append(Seg("防雨棚檐口檩条", 2, 0, (-canopyOut), (roofH - 350.0), sp, (-canopyOut), (roofH - 350.0)))
    segs.append(Seg("防雨棚檐口檩条", 2, 0, (wd + canopyOut), (roofH - 350.0), sp, (wd + canopyOut), (roofH - 350.0)))
    segs.append(Seg("防坠落滑轨梁", 2, 0, ((-canopyOut) * 0.65), (platH + 2600.0), sp, ((-canopyOut) * 0.65), (platH + 2600.0)))
    segs.append(Seg("防坠落滑轨梁", 2, 0, (wd + (canopyOut * 0.65)), (platH + 2600.0), sp, (wd + (canopyOut * 0.65)), (platH + 2600.0)))
    segs.append(Seg("栈台护栏扶手", 2, 0, 0, (platH + 1050.0), sp, 0, (platH + 1050.0)))
    segs.append(Seg("栈台护栏扶手", 2, 0, wd, (platH + 1050.0), sp, wd, (platH + 1050.0)))
    return segs
SEGMENTS["LoadingRackPlatform"]=Segment_LoadingRackPlatform

def Segment_SteelTiedArchBridge(type, spanMm, widthMm, heightMm, bayCount):
    L=Clamp(spanMm if spanMm>2000 else 80000.,16000.,200000.)
    W=Clamp(widthMm if widthMm>1000 else 12000.,4000.,40000.)
    f=Clamp(heightMm if heightMm>1000 else 16000.,2500.,45000.)
    hangers=int(Clamp(bayCount if bayCount>2 else 17,5,31));zDeck=1200.;segs=[]
    def Add(name,role,*coords):segs.append(Seg(name,role,*coords))
    for y,role in [(0,"左侧系杆纵梁"),(W,"右侧系杆纵梁"),(W*.5,"桥面中纵梁")]: Add(role,1,0,y,zDeck,L,y,zDeck)
    archSegs=max(12,hangers+1)
    for i in range(archSegs):
        a=i/archSegs;b=(i+1)/archSegs
        z0=zDeck+4*f*a*(1-a);z1=zDeck+4*f*b*(1-b)
        for y,role in [(0,"左钢管拱肋段"),(W,"右钢管拱肋段")]:Add(role,1,L*a,y,z0,L*b,y,z1)
    stepBrace=max(2,hangers//4)
    for i in range(1,hangers+1):
        u=i/(hangers+1);x=L*u;z=zDeck+4*f*u*(1-u)
        for y,role in [(0,"左竖向吊杆"),(W,"右竖向吊杆")]:Add(role,0,x,y,zDeck,x,y,z)
        Add("桥面横梁",2,x,0,zDeck,x,W,zDeck)
        if z-zDeck>=max(4800,f*.45) and (i%stepBrace==0 or i==(hangers+1)//2):Add("拱肋横向风撑",2,x,0,z,x,W,z)
    for x,role in [(0,"起点端横梁"),(L,"终点端横梁")]:Add(role,1,x,0,zDeck,x,W,zDeck)
    return segs
SEGMENTS["SteelTiedArchBridge"]=Segment_SteelTiedArchBridge

def Segment_TubularTransmissionTower500kV(type, spanMm, widthMm, heightMm, bayCount):
    segs = []
    sp = max(1000.0, spanMm)
    wd = max(800.0, widthMm)
    ht = max(800.0, heightMm)
    bays = max(2, min(16, bayCount))
    baseW = max(4000.0, sp)
    armReachMax = max(3500.0, wd)
    totalH = max(18000.0, ht)
    zWaist = (totalH * 0.56)
    zBodyTop = (totalH * 0.90)
    hBase = (baseW * 0.5)
    hWaist = max(1100.0, (baseW * 0.22))
    hTop = max(900.0, (baseW * 0.16))
    def halfWidthAt(z):
        if z<=zWaist:return hBase+(hWaist-hBase)*(z/max(1,zWaist))
        u=min(1,(z-zWaist)/max(1,zBodyTop-zWaist))
        return hWaist+(hTop-hWaist)*u
    segCount = max(6, min(12, (bays + 2)))
    for i in range(int(0), int(segCount), 1):
        z0 = ((zBodyTop * i) / segCount)
        z1 = ((zBodyTop * ((i + 1))) / segCount)
        w0 = halfWidthAt(z0)
        w1 = halfWidthAt(z1)
        for sx in [(-1.0), 1.0]:
            for sy in [(-1.0), 1.0]:
                segs.append(Seg("钢管塔主材", 0, (sx * w0), (sy * w0), z0, (sx * w1), (sy * w1), z1))
        segs.append(Seg("塔身交叉斜材", 2, (-w0), (-w0), z0, w1, (-w1), z1))
        segs.append(Seg("塔身交叉斜材", 2, w0, (-w0), z0, (-w1), (-w1), z1))
        segs.append(Seg("塔身交叉斜材", 2, (-w0), w0, z0, w1, w1, z1))
        segs.append(Seg("塔身交叉斜材", 2, w0, w0, z0, (-w1), w1, z1))
        segs.append(Seg("塔身交叉斜材", 2, (-w0), (-w0), z0, (-w1), w1, z1))
        segs.append(Seg("塔身交叉斜材", 2, (-w0), w0, z0, (-w1), (-w1), z1))
        segs.append(Seg("塔身交叉斜材", 2, w0, (-w0), z0, w1, w1, z1))
        segs.append(Seg("塔身交叉斜材", 2, w0, w0, z0, w1, (-w1), z1))
        segs.append(Seg("塔身水平横隔", 2, (-w1), (-w1), z1, w1, (-w1), z1))
        segs.append(Seg("塔身水平横隔", 2, (-w1), w1, z1, w1, w1, z1))
        segs.append(Seg("塔身水平横隔", 2, (-w1), (-w1), z1, (-w1), w1, z1))
        segs.append(Seg("塔身水平横隔", 2, w1, (-w1), z1, w1, w1, z1))
        if ((i % 2) == 1):
            segs.append(Seg("塔身隔面斜撑", 2, (-w1), (-w1), z1, w1, w1, z1))
            segs.append(Seg("塔身隔面斜撑", 2, w1, (-w1), z1, (-w1), w1, z1))
    armZRates = [0.58, 0.72, 0.86]
    armReachRates = [0.85, 1.00, 0.78]
    armRootH = max(1400.0, (totalH * 0.055))
    for tier in range(int(0), int(3), 1):
        zArm = (totalH * armZRates[tier])
        zUp = min(zBodyTop, (zArm + armRootH))
        wArm = halfWidthAt(zArm)
        wUp = halfWidthAt(zUp)
        reach = (armReachMax * armReachRates[tier])
        for sx in [(-1.0), 1.0]:
            xRoot = (sx * wArm)
            xUpRoot = (sx * wUp)
            xTip = (sx * ((wArm + reach)))
            segs.append(Seg("导线横担下弦", 1, xRoot, (-wArm), zArm, xTip, 0, zArm))
            segs.append(Seg("导线横担下弦", 1, xRoot, wArm, zArm, xTip, 0, zArm))
            segs.append(Seg("导线横担上弦拉杆", 1, xUpRoot, (-wUp), zUp, xTip, 0, zArm))
            segs.append(Seg("导线横担上弦拉杆", 1, xUpRoot, wUp, zUp, xTip, 0, zArm))
            for p in range(int(1), int((2 + 1)), 1):
                u = (p / 3.0)
                xL = (xRoot + (((xTip - xRoot)) * u))
                yL = (wArm * ((1.0 - u)))
                xU = (xUpRoot + (((xTip - xUpRoot)) * u))
                yU = (wUp * ((1.0 - u)))
                zU = (zUp + (((zArm - zUp)) * u))
                segs.append(Seg("横担空间腹杆", 2, xL, (-yL), zArm, xL, yL, zArm))
                segs.append(Seg("横担空间腹杆", 2, xL, (-yL), zArm, xU, (-yU), zU))
                segs.append(Seg("横担空间腹杆", 2, xL, yL, zArm, xU, yU, zU))
                segs.append(Seg("横担空间腹杆", 2, xU, (-yU), zU, xU, yU, zU))
    gwReach = (armReachMax * 0.44)
    zGwTip = (totalH * 0.985)
    for sx in [(-1.0), 1.0]:
        xTip = (sx * ((hTop + gwReach)))
        segs.append(Seg("地线支架主材", 1, (sx * hTop), (-hTop), zBodyTop, xTip, 0, zGwTip))
        segs.append(Seg("地线支架主材", 1, (sx * hTop), hTop, zBodyTop, xTip, 0, zGwTip))
        segs.append(Seg("地线支架斜材", 2, 0, 0, totalH, xTip, 0, zGwTip))
    for sx in [(-1.0), 1.0]:
        for sy in [(-1.0), 1.0]:
            segs.append(Seg("塔顶封顶斜材", 1, (sx * hTop), (sy * hTop), zBodyTop, 0, 0, totalH))
    return segs
SEGMENTS["TubularTransmissionTower500kV"]=Segment_TubularTransmissionTower500kV
