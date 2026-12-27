# SPDX-License-Identifier: GPL-3.0-only
# Port of native Extended3DSolidBuilders, commit 2fe138889d40724627edac1b2882d19310ed4590.
from .extended_primitives import *

def BuildSpaceGridTruss(specs, input):
    spanX = Clamp(input.SpanMm, 3000.0, 60000.0)
    spanY = Clamp(input.WidthMm, 3000.0, 48000.0)
    h = Clamp(input.HeightMm, 600.0, 4500.0)
    nx = int(Clamp(input.GridCountX, 2, 12))
    ny = int(Clamp(input.GridCountY, 2, 10))
    dx = (spanX / nx)
    dy = (spanY / ny)
    chordR = Clamp((input.DiameterMm * 0.5), 25.0, 110.0)
    webR = max(20.0, (chordR * 0.78))
    ballR = max((chordR * 2.1), (95.0 if input.UseBoltedBallNode else 120.0))
    topNodes = np.empty(((nx + 1), (ny + 1),), dtype=object)
    for ix in range(int(0), int((nx + 1)), 1):
        for iy in range(int(0), int((ny + 1)), 1):
            topNodes[ix, iy] = P((ix * dx), (iy * dy), h)
            AddSpec(specs, CreateSphereAt(topNodes[ix, iy], ballR), ComponentAccentLayerName)
    botNodes = np.empty((nx, ny,), dtype=object)
    for ix in range(int(0), int(nx), 1):
        for iy in range(int(0), int(ny), 1):
            botNodes[ix, iy] = P((((ix + 0.5)) * dx), (((iy + 0.5)) * dy), 0.0)
            AddSpec(specs, CreateSphereAt(botNodes[ix, iy], ballR), ComponentAccentLayerName)
    for ix in range(int(0), int((nx + 1)), 1):
        for iy in range(int(0), int((ny + 1)), 1):
            if (ix < nx):
                AddSpec(specs, CreateCylinderAlongAxis(topNodes[ix, iy], topNodes[(ix + 1), iy], chordR), ComponentLayerName)
            if (iy < ny):
                AddSpec(specs, CreateCylinderAlongAxis(topNodes[ix, iy], topNodes[ix, (iy + 1)], chordR), ComponentLayerName)
    for ix in range(int(0), int(nx), 1):
        for iy in range(int(0), int(ny), 1):
            bPt = botNodes[ix, iy]
            if (ix < (nx - 1)):
                AddSpec(specs, CreateCylinderAlongAxis(bPt, botNodes[(ix + 1), iy], chordR), ComponentLayerName)
            if (iy < (ny - 1)):
                AddSpec(specs, CreateCylinderAlongAxis(bPt, botNodes[ix, (iy + 1)], chordR), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix, iy], webR), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[(ix + 1), iy], webR), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix, (iy + 1)], webR), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[(ix + 1), (iy + 1)], webR), ComponentLayerName)

def BuildBoxGirderBeam(specs, input):
    span = Clamp(input.SpanMm, 2000.0, 45000.0)
    h = Clamp(input.SectionHeightMm, 250.0, 2600.0)
    b = Clamp(input.SectionWidthMm, 180.0, 1400.0)
    tw = Clamp(input.WebThicknessMm, 6.0, 40.0)
    tf = Clamp(input.FlangeThicknessMm, 8.0, 60.0)
    webH = max(80.0, (h - (2.0 * tf)))
    overhang = min(35.0, (b * 0.08))
    webCenterY = max(tw, ((((b - (2.0 * overhang)) - tw)) * 0.5))
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (tf * 0.5)), span, b, tf), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (h - (tf * 0.5))), span, b, tf), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (-webCenterY), (tf + (webH * 0.5))), span, tw, webH), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), webCenterY, (tf + (webH * 0.5))), span, tw, webH), ComponentLayerName)
    clearInnerW = max(40.0, ((2.0 * webCenterY) - tw))
    spacing = Clamp(input.StiffenerSpacingMm, 500.0, 3000.0)
    panels = max(2, int(round((span / spacing))))
    actualStep = (span / panels)
    diaT = max(8.0, tw)
    for i in range(int(0), int((panels + 1)), 1):
        x = ((diaT * 0.5) if (i == 0) else (((span - (diaT * 0.5)) if (i == panels) else (i * actualStep))))
        AddSpec(specs, CreateBoxAt(P(x, 0, (tf + (webH * 0.5))), diaT, clearInnerW, webH), ComponentAccentLayerName)

def BuildLatticeLacedColumn(specs, input):
    colH = Clamp(input.SpanMm, 3000.0, 24000.0)
    limbSpacing = Clamp(input.WidthMm, 260.0, 1600.0)
    secH = Clamp(input.SectionHeightMm, 120.0, 500.0)
    secB = Clamp(input.SectionWidthMm, 80.0, 320.0)
    tw = Clamp(input.WebThicknessMm, 6.0, 24.0)
    tf = Clamp(input.FlangeThicknessMm, 8.0, 32.0)
    baseT = max(20.0, (tf * 1.6))
    plateX = ((limbSpacing + secH) + 140.0)
    plateY = (secB + 140.0)
    AddSpec(specs, CreateBoxAt(P(0, 0, (baseT * 0.5)), plateX, plateY, baseT), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(0, 0, (colH + (baseT * 1.5))), (plateX * 0.92), (plateY * 0.92), baseT), ComponentLayerName)
    halfS = (limbSpacing * 0.5)
    for signX in [(-1), 1]:
        cx = (signX * halfS)
        AddVerticalHLimb(specs, P(cx, 0, baseT), colH, secH, secB, tw, tf, ComponentLayerName)
    panelH = Clamp(input.StiffenerSpacingMm, 350.0, 1600.0)
    nPanels = max(3, int(round((((colH - 300.0)) / panelH))))
    stepZ = (((colH - 300.0)) / nPanels)
    lacingW = max(45.0, (secB * 0.35))
    lacingT = max(8.0, tw)
    faceY = ((secB * 0.5) + (lacingT * 0.5))
    for signY in [(-1), 1]:
        y = (signY * faceY)
        AddSpec(specs, CreateBoxAt(P(0, y, (baseT + 90.0)), limbSpacing, lacingT, 120.0), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxAt(P(0, y, ((baseT + colH) - 90.0)), limbSpacing, lacingT, 120.0), ComponentAccentLayerName)
        for i in range(int(0), int(nPanels), 1):
            z0 = ((baseT + 150.0) + (i * stepZ))
            z1 = (z0 + stepZ)
            leftToRight = (((i % 2)) == 0)
            p0 = P(((-halfS) if leftToRight else halfS), y, z0)
            p1 = P((halfS if leftToRight else (-halfS)), y, z1)
            AddSpec(specs, CreateBoxBetween(p0, p1, lacingW, lacingT), ComponentAccentLayerName)
    AddAnchorBoltsOnBasePlate(specs, plateX, plateY, baseT, max(20, (input.AnchorBoltDiameterMm if (input.AnchorBoltDiameterMm > 0) else 24)), 4, ComponentAccentLayerName)

def BuildPurlinGirtSystem(specs, input):
    span = Clamp(input.SpanMm, 2000.0, 12000.0)
    spacing = Clamp(input.WidthMm, 800.0, 2500.0)
    h = Clamp(input.SectionHeightMm, 120.0, 350.0)
    b = Clamp(input.SectionWidthMm, 50.0, 120.0)
    lip = Clamp(input.LipLengthMm, 12.0, 35.0)
    t = Clamp(input.WallThicknessMm, 2.0, 6.0)
    slopeRad = ((Clamp(input.RoofSlopeDeg, 0.0, 35.0) * math.pi) / 180.0)
    sagCount = int(Clamp(input.SagRodCount, 0, 3))
    purlinCount = 3
    slopeRot = Matrix3d.Rotation(slopeRad, Vector3d.XAxis, Point3d.Origin)
    for i in range(int(0), int(purlinCount), 1):
        py = (i * spacing)
        localParts = [CreateBoxAt(P((span * 0.5), py, (h * 0.5)), span, t, h), CreateBoxAt(P((span * 0.5), (py + (b * 0.5)), (h - (t * 0.5))), span, b, t), CreateBoxAt(P((span * 0.5), (py + (b * 0.5)), (t * 0.5)), span, b, t), CreateBoxAt(P((span * 0.5), ((py + b) - (t * 0.5)), (h - (lip * 0.5))), span, t, lip), CreateBoxAt(P((span * 0.5), ((py + b) - (t * 0.5)), (lip * 0.5)), span, t, lip)]
        for k in range(int(0), int(builtins.len(localParts)), 1):
            if (localParts[k] == None):
                continue
            localParts[k].TransformBy(slopeRot)
            AddSpec(specs, localParts[k], ComponentLayerName)
        for ex in [40.0, (span - 40.0)]:
            cleat = CreateBoxAt(P(ex, (py - 25.0), (h * 0.45)), 60.0, 50.0, (h * 0.85))
            if (cleat != None):
                cleat.TransformBy(slopeRot)
                AddSpec(specs, cleat, ComponentAccentLayerName)
    rodR = 7.0
    for s in range(int(1), int((sagCount + 1)), 1):
        sx = ((span * s) / ((sagCount + 1.0)))
        pStart = P(sx, 0.0, (h * 0.65)).TransformBy(slopeRot)
        pEnd = P(sx, (((purlinCount - 1)) * spacing), (h * 0.65)).TransformBy(slopeRot)
        AddSpec(specs, CreateCylinderAlongAxis(pStart, pEnd, rodR), ComponentAccentLayerName)

def BuildMonorailHoistBeam(specs, input):
    span = Clamp(input.SpanMm, 2000.0, 18000.0)
    h = Clamp(input.SectionHeightMm, 180.0, 650.0)
    b = Clamp(input.SectionWidthMm, 90.0, 260.0)
    tw = Clamp(input.WebThicknessMm, 6.0, 20.0)
    tf = Clamp(input.FlangeThicknessMm, 8.0, 30.0)
    webH = max(80.0, (h - (2.0 * tf)))
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (tf * 0.5)), span, b, tf), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (h - (tf * 0.5))), span, b, tf), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (tf + (webH * 0.5))), span, tw, webH), ComponentLayerName)
    stopT = max(14.0, tf)
    stopH = max(80.0, (h * 0.42))
    for sx in [(stopT * 0.5), (span - (stopT * 0.5))]:
        AddSpec(specs, CreateBoxAt(P(sx, 0, (stopH * 0.5)), stopT, (b + 40.0), stopH), ComponentAccentLayerName)
    stiffW = max(30.0, (((b - tw)) * 0.45))
    stiffT = max(10.0, tw)
    nSegs = max(3, int(round((span / 2000.0))))
    for i in range(int(0), int((nSegs + 1)), 1):
        x = (180.0 if (i == 0) else (((span - 180.0) if (i == nSegs) else ((span * i) / nSegs))))
        for signY in [(-1), 1]:
            AddSpec(specs, CreateBoxAt(P(x, (signY * (((tw * 0.5) + (stiffW * 0.5)))), (tf + (webH * 0.5))), stiffT, stiffW, webH), ComponentLayerName)
    for hx in [180.0, (span - 180.0)]:
        AddSpec(specs, CreateBoxAt(P(hx, 0, (h + 10.0)), 220.0, (b + 80.0), 20.0), ComponentAccentLayerName)
        for signY in [(-1), 1]:
            AddSpec(specs, CreateCylinderAt(P(hx, (signY * (((b * 0.5) + 18.0))), (h + 150.0)), 12.0, 280.0), ComponentAccentLayerName)

def BuildSteelChimneyStack(specs, input):
    totalH = Clamp(input.SpanMm, 6000.0, 60000.0)
    outerD = Clamp(input.DiameterMm, 600.0, 5000.0)
    wallT = Clamp(input.WallThicknessMm, 6.0, 32.0)
    outerR = (outerD * 0.5)
    innerR = max((outerR - wallT), 100.0)
    baseRingW = Clamp(input.BaseRingWidthMm, 150.0, 600.0)
    baseRingT = Clamp(input.BaseRingThicknessMm, 16.0, 60.0)
    boltCount = int(Clamp(input.AnchorBoltCount, 8, 36))
    boltDia = Clamp(input.AnchorBoltDiameterMm, 20.0, 64.0)
    ringOuterR = (outerR + (baseRingW * 0.72))
    ringInnerR = max(80.0, (innerR - (baseRingW * 0.28)))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (baseRingT * 0.5)), ringOuterR, ringInnerR, baseRingT), ComponentLayerName)
    shellH = max(1000.0, (totalH - baseRingT))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (baseRingT + (shellH * 0.5))), outerR, innerR, shellH), ComponentLayerName)
    windRingW = max(80.0, (outerD * 0.06))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (totalH - 120.0)), (outerR + windRingW), (outerR - 2.0), 16.0), ComponentAccentLayerName)
    if (totalH >= 15000.0):
        AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (totalH * 0.55)), (outerR + (windRingW * 0.85)), (outerR - 2.0), 14.0), ComponentAccentLayerName)
    ribH = max(320.0, (baseRingW * 1.45))
    ribW = max(60.0, ((ringOuterR - outerR) - 10.0))
    ribT = max(12.0, (wallT * 1.1))
    boltPitchR = (outerR + (((ringOuterR - outerR)) * 0.55))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, ((baseRingT + ribH) + 10.0)), ringOuterR, (outerR - 2.0), 20.0), ComponentLayerName)
    for i in range(int(0), int(boltCount), 1):
        ang = (((2.0 * math.pi) * i) / boltCount)
        ribAng = (ang + (math.pi / boltCount))
        rib = CreateBoxAt(P((outerR + (ribW * 0.5)), 0, (baseRingT + (ribH * 0.5))), ribW, ribT, ribH)
        if (rib != None):
            rib.TransformBy(Matrix3d.Rotation(ribAng, Vector3d.ZAxis, Point3d.Origin))
            AddSpec(specs, rib, ComponentAccentLayerName)
        bx = (boltPitchR * math.cos(ang))
        by = (boltPitchR * math.sin(ang))
        AddSpec(specs, CreateCylinderAt(P(bx, by, (baseRingT + (ribH * 0.55))), (boltDia * 0.5), (ribH + 140.0)), ComponentAccentLayerName)

def BuildEquipmentSkidBase(specs, input):
    len = Clamp(input.SpanMm, 2000.0, 18000.0)
    wid = Clamp(input.WidthMm, 1200.0, 6000.0)
    h = Clamp(input.SectionHeightMm, 160.0, 600.0)
    b = Clamp(input.SectionWidthMm, 100.0, 300.0)
    tw = Clamp(input.WebThicknessMm, 6.0, 20.0)
    tf = Clamp(input.FlangeThicknessMm, 8.0, 28.0)
    deckT = 10.0
    crossCount = int(Clamp(input.GridCountY, 3, 12))
    cantL = Clamp(input.CantileverLengthMm, 250.0, (len * 0.25))
    mainY = max(b, (((wid - b)) * 0.5))
    for signY in [(-1), 1]:
        AddHorizontalHBeamAlongX(specs, P(0, (signY * mainY), 0), len, h, b, tw, tf, ComponentLayerName)
    clearY = max(200.0, ((2.0 * mainY) - b))
    subH = max(120.0, (h * 0.85))
    subB = max(80.0, (b * 0.80))
    for i in range(int(0), int(crossCount), 1):
        x = ((len * 0.5) if ((crossCount == 1)) else (((subB * 0.5) + ((((len - subB)) * i) / ((crossCount - 1.0))))))
        AddHorizontalHBeamAlongY(specs, P(x, ((-clearY) * 0.5), (h - subH)), clearY, subH, subB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((len * 0.5), 0, (h + (deckT * 0.5))), len, wid, deckT), ComponentLayerName)
    lugT = Clamp(input.LiftingLugThicknessMm, 14.0, 40.0)
    pinDia = Clamp(input.LiftingPinDiameterMm, 20.0, 70.0)
    lugH = max(140.0, (pinDia * 3.8))
    lugL = max(160.0, (pinDia * 4.2))
    for lx in [cantL, (len - cantL)]:
        for signY in [(-1), 1]:
            ly = (signY * (((wid * 0.5) + (lugT * 0.5))))
            AddSpec(specs, CreateBoxAt(P(lx, ly, ((h + deckT) + (lugH * 0.35))), lugL, lugT, lugH), ComponentAccentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(P(lx, (ly - (lugT * 1.2)), ((h + deckT) + (lugH * 0.55))), P(lx, (ly + (lugT * 1.2)), ((h + deckT) + (lugH * 0.55))), (pinDia * 0.5)), ComponentAccentLayerName)

def BuildSteelSiloHopper(specs, input):
    dia = Clamp(input.DiameterMm, 1800.0, 14000.0)
    cylH = Clamp(input.HeightMm, 2500.0, 24000.0)
    wallT = Clamp(input.WallThicknessMm, 6.0, 24.0)
    hopperH = Clamp(input.HopperHeightMm, 1200.0, 8000.0)
    outletD = Clamp(input.HopperOutletDiameterMm, 250.0, (dia * 0.45))
    outerR = (dia * 0.5)
    innerR = max((outerR - wallT), 100.0)
    outletR = (outletD * 0.5)
    outletClearanceZ = max(1200.0, (hopperH * 0.35))
    ringBeamZ = (outletClearanceZ + hopperH)
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (ringBeamZ + (cylH * 0.5))), outerR, innerR, cylH), ComponentLayerName)
    roofH = max(450.0, (outerR * 0.25))
    AddSpec(specs, CreateHollowFrustumAt(P(0, 0, ((ringBeamZ + cylH) + (roofH * 0.5))), (outerR + 80.0), max(200.0, (outletR * 0.6)), roofH, max(6.0, wallT)), ComponentLayerName)
    AddSpec(specs, CreateHollowFrustumAt(P(0, 0, (outletClearanceZ + (hopperH * 0.5))), outletR, outerR, hopperH, max(8.0, (wallT + 2.0))), ComponentLayerName)
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (outletClearanceZ - 12.0)), (outletR + 85.0), max(40.0, (outletR - wallT)), 24.0), ComponentAccentLayerName)
    ringW = max(220.0, (dia * 0.055))
    ringH = max(300.0, (dia * 0.065))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (ringBeamZ + (ringH * 0.5))), (outerR + ringW), (outerR - 4.0), 20.0), ComponentAccentLayerName)
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (ringBeamZ - (ringH * 0.5))), (outerR + ringW), (outerR - 4.0), 20.0), ComponentAccentLayerName)
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, ringBeamZ), (outerR + ringW), ((outerR + ringW) - 16.0), ringH), ComponentAccentLayerName)
    legCount = (8 if (dia >= 5000.0) else 6)
    legR = Clamp((dia * 0.025), 80.0, 200.0)
    legOrbitR = (outerR + (ringW * 0.55))
    legH = max(1000.0, (ringBeamZ - (ringH * 0.5)))
    basePlateT = 24.0
    basePlateS = (legR * 3.4)
    for i in range(int(0), int(legCount), 1):
        ang = (((2.0 * math.pi) * i) / legCount)
        lx = (legOrbitR * math.cos(ang))
        ly = (legOrbitR * math.sin(ang))
        AddSpec(specs, CreateCylinderAt(P(lx, ly, (basePlateT + (((legH - basePlateT)) * 0.5))), legR, max(200.0, (legH - basePlateT))), ComponentLayerName)
        AddSpec(specs, CreateBoxAt(P(lx, ly, (basePlateT * 0.5)), basePlateS, basePlateS, basePlateT), ComponentAccentLayerName)

def AddAnchorBoltsOnBasePlate(specs, plateL, plateW, plateT, boltDiaMm, boltCount, layerName):
    r = Clamp((boltDiaMm * 0.5), 6.0, 32.0)
    boltH = (plateT + max(55.0, (boltDiaMm * 3.0)))
    ox = max(30.0, ((plateL * 0.5) - max(40.0, (boltDiaMm * 2.2))))
    oy = max(30.0, ((plateW * 0.5) - max(40.0, (boltDiaMm * 2.2))))
    perSide = max(2, int(((boltCount + 1)) / 2))
    for i in range(int(0), int(perSide), 1):
        x = (0.0 if (perSide == 1) else (((-ox) + (((2.0 * ox) * i) / ((perSide - 1.0))))))
        for signY in [(-1), 1]:
            AddSpec(specs, CreateCylinderAt(P(x, (signY * oy), (boltH * 0.35)), r, boltH), layerName)

def AddVerticalHLimb(specs, baseCenter, height, secH, secB, tw, tf, layerName):
    webSpan = max(20.0, (secH - (2.0 * tf)))
    cz = (baseCenter.Z + (height * 0.5))
    AddSpec(specs, CreateBoxAt(P((baseCenter.X - (((secH - tf)) * 0.5)), baseCenter.Y, cz), tf, secB, height), layerName)
    AddSpec(specs, CreateBoxAt(P((baseCenter.X + (((secH - tf)) * 0.5)), baseCenter.Y, cz), tf, secB, height), layerName)
    AddSpec(specs, CreateBoxAt(P(baseCenter.X, baseCenter.Y, cz), webSpan, tw, height), layerName)

def AddHorizontalHBeamAlongX(specs, startBottomCenter, length, secH, secB, tw, tf, layerName):
    webH = max(20.0, (secH - (2.0 * tf)))
    cx = (startBottomCenter.X + (length * 0.5))
    cy = startBottomCenter.Y
    z0 = startBottomCenter.Z
    AddSpec(specs, CreateBoxAt(P(cx, cy, (z0 + (tf * 0.5))), length, secB, tf), layerName)
    AddSpec(specs, CreateBoxAt(P(cx, cy, ((z0 + secH) - (tf * 0.5))), length, secB, tf), layerName)
    AddSpec(specs, CreateBoxAt(P(cx, cy, ((z0 + tf) + (webH * 0.5))), length, tw, webH), layerName)

def AddHorizontalHBeamAlongY(specs, startBottomCenter, length, secH, secB, tw, tf, layerName):
    webH = max(20.0, (secH - (2.0 * tf)))
    cx = startBottomCenter.X
    cy = (startBottomCenter.Y + (length * 0.5))
    z0 = startBottomCenter.Z
    AddSpec(specs, CreateBoxAt(P(cx, cy, (z0 + (tf * 0.5))), secB, length, tf), layerName)
    AddSpec(specs, CreateBoxAt(P(cx, cy, ((z0 + secH) - (tf * 0.5))), secB, length, tf), layerName)
    AddSpec(specs, CreateBoxAt(P(cx, cy, ((z0 + tf) + (webH * 0.5))), tw, length, webH), layerName)
