# SPDX-License-Identifier: GPL-3.0-only
# Actual native DSL extended component route, source Extended3DSolidBuilders 2fe138889d40724627edac1b2882d19310ed4590.
from .native_extended import *
from .native_segments import SEGMENTS

def Direct_SingleSlopePortalFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    hRight = (height + Clamp((span * 0.08), 400.0, 2400.0))
    AddVerticalHLimb(specs, P(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), hRight, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, height), P(span, 0, hRight), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(0, 0, 12), (secH + 140), (secB + 140), 24), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P(span, 0, 12), (secH + 140), (secB + 140), 24), ComponentAccentLayerName)
    return True

def Direct_HighLowSpanPortalFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    lowSpan = (span * 0.45)
    lowH = (height * 0.72)
    ridgeHigh = (height + min(1500.0, (((span - lowSpan)) * 0.08)))
    AddVerticalHLimb(specs, P(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P((span - lowSpan), 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), lowH, (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, height), P((((span - lowSpan)) * 0.5), 0, ridgeHigh), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P((((span - lowSpan)) * 0.5), 0, ridgeHigh), P((span - lowSpan), 0, height), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P((span - lowSpan), 0, (lowH + 300)), P(span, 0, lowH), (secB * 0.85), (secH * 0.75), Vector3d.ZAxis), ComponentLayerName)
    return True

def Direct_CranePortalFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    ridge = (height + min(1800.0, (span * 0.08)))
    corbelZ = (height * 0.68)
    AddVerticalHLimb(specs, P(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, height), P((span * 0.5), 0, ridge), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P((span * 0.5), 0, ridge), P(span, 0, height), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(((secH * 0.5) + 350), 0, corbelZ), 700, secB, 420), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P(((span - (secH * 0.5)) - 350), 0, corbelZ), 700, secB, 420), ComponentAccentLayerName)
    return True

def Direct_SkylightPortalFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    ridge = (height + min(1600.0, (span * 0.08)))
    skyW = (span * 0.24)
    skyH = max(900.0, (height * 0.18))
    AddVerticalHLimb(specs, P(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, height), P((span * 0.5), 0, ridge), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxBetweenOriented(P((span * 0.5), 0, ridge), P(span, 0, height), secB, (secH * 0.85), Vector3d.ZAxis), ComponentLayerName)
    xL = ((span * 0.5) - (skyW * 0.5))
    xR = ((span * 0.5) + (skyW * 0.5))
    zBase = (ridge - ((((skyW * 0.5)) * ((ridge - height))) / ((span * 0.5))))
    AddSpec(specs, CreateBoxBetween(P(xL, 0, zBase), P(xL, 0, (zBase + skyH)), 120, 120), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(xR, 0, zBase), P(xR, 0, (zBase + skyH)), 120, 120), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(xL, 0, (zBase + skyH)), P((span * 0.5), 0, ((zBase + skyH) + 350)), 120, 120), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P((span * 0.5), 0, ((zBase + skyH) + 350)), P(xR, 0, (zBase + skyH)), 120, 120), ComponentAccentLayerName)
    return True

def Direct_GableEndColumn(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    AddVerticalHLimb(specs, Point3d.Origin, height, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(0, 0, 10), (secH + 120), (secB + 120), 20), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P(0, 0, (height - 10)), (secH + 60), (secB + 60), 16), ComponentAccentLayerName)
    return True

def Direct_WallGirtBeam(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    AddHorizontalHBeamAlongX(specs, P(0, 0, 0), span, min(secH, 260), min(secB, 90), min(tw, 6), min(tf, 6), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(10, 0, (secH * 0.5)), 14, 140, (min(secH, 260) + 40)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((span - 10), 0, (secH * 0.5)), 14, 140, (min(secH, 260) + 40)), ComponentAccentLayerName)
    return True

def Direct_RoofHorizontalBracing(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rBar = Clamp((dia * 0.5), 10.0, 32.0)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, 0, 0), P(span, width, 0), rBar), ComponentLayerName)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, width, 0), P(span, 0, 0), rBar), ComponentLayerName)
    AddSpec(specs, CreateSphereAt(P((span * 0.5), (width * 0.5), 0), (rBar * 2.2)), ComponentAccentLayerName)
    return True

def Direct_LongitudinalTieStrut(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rOut = Clamp((dia * 0.5), 30.0, 150.0)
    rIn = max(10.0, (rOut - wall))
    AddSpec(specs, CreateHollowCylinderAlongAxis(P(0, 0, 0), P(span, 0, 0), rOut, rIn), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(8, 0, 0), 16, (rOut * 2.6), (rOut * 2.6)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((span - 8), 0, 0), 16, (rOut * 2.6), (rOut * 2.6)), ComponentAccentLayerName)
    return True

def Direct_KneeBraceStrut(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    len = Clamp(span, 600.0, 3000.0)
    leg = Clamp(secH, 45.0, 125.0)
    AddSpec(specs, CreateBoxBetween(Point3d.Origin, P((len * 0.707), 0, (len * 0.707)), leg, leg), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(Point3d.Origin, 160, 12, 160), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((len * 0.707), 0, (len * 0.707)), 160, 12, 160), ComponentAccentLayerName)
    return True

def Direct_SagRodBracing(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rRod = Clamp((dia * 0.5), 6.0, 16.0)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, 0, 0), P(span, 0, 0), rRod), ComponentLayerName)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, 0, 0), P(span, (width * 0.5), 0), rRod), ComponentLayerName)
    return True

def Direct_RoofSteelGutter(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    bG = Clamp(width, 200.0, 900.0)
    hG = Clamp(height, 120.0, 500.0)
    tG = Clamp(wall, 3.0, 12.0)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 0, (tG * 0.5)), span, bG, tG), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (((-bG) * 0.5) + (tG * 0.5)), (hG * 0.5)), span, tG, hG), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), ((bG * 0.5) - (tG * 0.5)), (hG * 0.5)), span, tG, hG), ComponentLayerName)
    return True

def Direct_EccentricBracedFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    AddVerticalHLimb(specs, P(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, 0, (height - secH)), span, secH, secB, tw, tf, ComponentLayerName)
    ecc = ((span * 0.10) if (input.ComponentType == 'EccentricBracedFrame') else 0.0)
    topL = P(((span * 0.5) - ecc), 0, (height - secH))
    topR = P(((span * 0.5) + ecc), 0, (height - secH))
    AddSpec(specs, CreateBoxBetween(P(0, 0, 0), topL, (secB * 0.7), (secB * 0.7)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(span, 0, 0), topR, (secB * 0.7), (secB * 0.7)), ComponentAccentLayerName)
    return True

def Direct_CompositeFloorBeam(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    AddHorizontalHBeamAlongX(specs, Point3d.Origin, span, secH, secB, tw, tf, ComponentLayerName)
    studs = int(Clamp(math.floor((span / 450.0)), 4, 24))
    for i in range(int(1), int((studs + 1)), 1):
        x = ((span * i) / ((studs + 1)))
        AddSpec(specs, CreateCylinderAt(P(x, ((-secB) * 0.22), (secH + 50)), 10, 100), ComponentAccentLayerName)
        AddSpec(specs, CreateCylinderAt(P(x, (secB * 0.22), (secH + 50)), 10, 100), ComponentAccentLayerName)
    return True

def Direct_OutriggerTruss(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    coreW = (span * 0.28)
    armPanels = max(2, nx)
    armStep = (((span - coreW)) / armPanels)
    AddVerticalHLimb(specs, P(0, 0, ((-height) * 0.2)), (height * 1.4), secH, secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(coreW, 0, ((-height) * 0.2)), (height * 1.4), secH, secB, tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, 0, 0), span, secH, secB, tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, 0, (height - secH)), span, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxBetween(P(0, 0, secH), P(coreW, 0, (height - secH)), (secB * 0.55), (secB * 0.55)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(0, 0, (height - secH)), P(coreW, 0, secH), (secB * 0.55), (secB * 0.55)), ComponentAccentLayerName)
    for i in range(int(0), int(armPanels), 1):
        x0 = (coreW + (i * armStep))
        x1 = (x0 + armStep)
        if (i > 0):
            AddSpec(specs, CreateBoxBetween(P(x0, 0, secH), P(x0, 0, (height - secH)), (secB * 0.6), (secB * 0.6)), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P(x0, 0, (height - secH)), P(x1, 0, secH), (secB * 0.65), (secB * 0.65)), ComponentAccentLayerName)
    AddVerticalHLimb(specs, P(span, 0, ((-height) * 0.2)), (height * 1.4), (secH * 1.15), (secB * 1.15), tw, tf, ComponentLayerName)
    return True

def Direct_BeltTruss(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    nxP = max(3, nx)
    nyP = max(2, ny)
    dxP = (span / nxP)
    dyP = (width / nyP)
    for cx in [0.0, span]:
        for cy in [0.0, width]:
            AddVerticalHLimb(specs, P(cx, cy, ((-height) * 0.15)), (height * 1.3), secH, secB, tw, tf, ComponentLayerName)
    for yFace in [0.0, width]:
        AddHorizontalHBeamAlongX(specs, P(0, yFace, 0), span, (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongX(specs, P(0, yFace, (height - (secH * 0.85))), span, (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
        for i in range(int(0), int(nxP), 1):
            x0 = (i * dxP)
            x1 = (((i + 1)) * dxP)
            if (i > 0):
                AddSpec(specs, CreateBoxBetween(P(x0, yFace, (secH * 0.85)), P(x0, yFace, (height - (secH * 0.85))), (secB * 0.55), (secB * 0.55)), ComponentLayerName)
            p0 = (P(x0, yFace, (secH * 0.85)) if (((i % 2) == 0)) else P(x0, yFace, (height - (secH * 0.85))))
            p1 = (P(x1, yFace, (height - (secH * 0.85))) if (((i % 2) == 0)) else P(x1, yFace, (secH * 0.85)))
            AddSpec(specs, CreateBoxBetween(p0, p1, (secB * 0.5), (secB * 0.5)), ComponentAccentLayerName)
    for xFace in [0.0, span]:
        AddHorizontalHBeamAlongY(specs, P(xFace, 0, 0), width, (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongY(specs, P(xFace, 0, (height - (secH * 0.85))), width, (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
        for j in range(int(0), int(nyP), 1):
            y0 = (j * dyP)
            y1 = (((j + 1)) * dyP)
            if (j > 0):
                AddSpec(specs, CreateBoxBetween(P(xFace, y0, (secH * 0.85)), P(xFace, y0, (height - (secH * 0.85))), (secB * 0.55), (secB * 0.55)), ComponentLayerName)
            p0 = (P(xFace, y0, (secH * 0.85)) if (((j % 2) == 0)) else P(xFace, y0, (height - (secH * 0.85))))
            p1 = (P(xFace, y1, (height - (secH * 0.85))) if (((j % 2) == 0)) else P(xFace, y1, (secH * 0.85)))
            AddSpec(specs, CreateBoxBetween(p0, p1, (secB * 0.5), (secB * 0.5)), ComponentAccentLayerName)
    return True

def Direct_TransferTruss(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    panels = max(3, min(6, nx))
    step = (span / panels)
    AddHorizontalHBeamAlongX(specs, P(0, 0, 0), span, (secH * 1.15), (secB * 1.15), tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, 0, (height - (secH * 1.15))), span, (secH * 1.15), (secB * 1.15), tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(0, 0, ((-height) * 0.3)), (height * 1.3), (secH * 1.1), (secB * 1.1), tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, ((-height) * 0.3)), (height * 1.3), (secH * 1.1), (secB * 1.1), tw, tf, ComponentLayerName)
    for i in range(int(0), int(panels), 1):
        x0 = (i * step)
        x1 = (((i + 1)) * step)
        xm = (0.5 * ((x0 + x1)))
        if (i > 0):
            AddSpec(specs, CreateBoxBetween(P(x0, 0, secH), P(x0, 0, (height - secH)), (secB * 0.75), (secB * 0.75)), ComponentLayerName)
            AddSpec(specs, CreateBoxAt(P(x0, 0, (height - (secH * 0.5))), 260, (secB * 1.3), (secH * 1.2)), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetween(P(x0, 0, secH), P(xm, 0, (height - secH)), (secB * 0.7), (secB * 0.7)), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetween(P(x1, 0, secH), P(xm, 0, (height - secH)), (secB * 0.7), (secB * 0.7)), ComponentAccentLayerName)
        AddVerticalHLimb(specs, P(xm, 0, height), (height * 0.45), (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
    return True

def Direct_DiagonalSquarePyramidGrid(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    gx = int(Clamp(nx, 2, 8))
    gy = int(Clamp(ny, 2, 6))
    dx = (span / gx)
    dy = (width / gy)
    hGrid = Clamp(height, 600.0, 3000.0)
    rC = Clamp((dia * 0.5), 32.0, 90.0)
    rW = max(22.0, (rC * 0.72))
    for ix in range(int(0), int((gx + 1)), 1):
        AddSpec(specs, CreateCylinderAlongAxis(P((ix * dx), 0, hGrid), P((ix * dx), width, hGrid), rC), ComponentLayerName)
    for iy in range(int(0), int((gy + 1)), 1):
        AddSpec(specs, CreateCylinderAlongAxis(P(0, (iy * dy), hGrid), P(span, (iy * dy), hGrid), rC), ComponentLayerName)
    for ix in range(int(0), int(gx), 1):
        for iy in range(int(0), int(gy), 1):
            bot = P((((ix + 0.5)) * dx), (((iy + 0.5)) * dy), 0)
            AddSpec(specs, CreateSphereAt(bot, (rC * 2.1)), ComponentAccentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bot, P((ix * dx), (iy * dy), hGrid), rW), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bot, P((((ix + 1)) * dx), (iy * dy), hGrid), rW), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bot, P((ix * dx), (((iy + 1)) * dy), hGrid), rW), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bot, P((((ix + 1)) * dx), (((iy + 1)) * dy), hGrid), rW), ComponentLayerName)
            if (((ix + 1) < gx) and ((iy + 1) < gy)):
                AddSpec(specs, CreateCylinderAlongAxis(bot, P((((ix + 1.5)) * dx), (((iy + 1.5)) * dy), 0), rC), ComponentAccentLayerName)
            if (((ix + 1) < gx) and ((iy - 1) >= 0)):
                AddSpec(specs, CreateCylinderAlongAxis(bot, P((((ix + 1.5)) * dx), (((iy - 0.5)) * dy), 0), rC), ComponentAccentLayerName)
    return True

def Direct_TriangularPyramidGrid(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    gx = int(Clamp(nx, 2, 6))
    gy = int(Clamp(ny, 2, 5))
    dx = (span / gx)
    dy = (width / gy)
    hGrid = Clamp(height, 600.0, 3000.0)
    rC = Clamp((dia * 0.5), 32.0, 90.0)
    rW = max(22.0, (rC * 0.72))
    topPts = np.empty(((gx + 1), (gy + 1),), dtype=object)
    for iy in range(int(0), int((gy + 1)), 1):
        xShift = ((dx * 0.5) if (((iy % 2) == 1)) else 0.0)
        for ix in range(int(0), int((gx + 1)), 1):
            topPts[ix, iy] = P(((ix * dx) + xShift), (iy * dy), hGrid)
    for iy in range(int(0), int((gy + 1)), 1):
        for ix in range(int(0), int(gx), 1):
            AddSpec(specs, CreateCylinderAlongAxis(topPts[ix, iy], topPts[(ix + 1), iy], rC), ComponentLayerName)
    botPts = np.empty((gx, gy,), dtype=object)
    for iy in range(int(0), int(gy), 1):
        for ix in range(int(0), int(gx), 1):
            a = topPts[ix, iy]
            bPt = topPts[(ix + 1), iy]
            c = (topPts[ix, (iy + 1)] if (((iy % 2) == 0)) else topPts[(ix + 1), (iy + 1)])
            AddSpec(specs, CreateCylinderAlongAxis(a, c, rC), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(bPt, c, rC), ComponentLayerName)
            apex = P(((((a.X + bPt.X) + c.X)) / 3.0), ((((a.Y + bPt.Y) + c.Y)) / 3.0), 0.0)
            botPts[ix, iy] = apex
            AddSpec(specs, CreateSphereAt(apex, (rC * 2.1)), ComponentAccentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(apex, a, rW), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(apex, bPt, rW), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(apex, c, rW), ComponentLayerName)
    for iy in range(int(0), int(gy), 1):
        for ix in range(int(0), int(gx), 1):
            if ((ix + 1) < gx):
                AddSpec(specs, CreateCylinderAlongAxis(botPts[ix, iy], botPts[(ix + 1), iy], rC), ComponentLayerName)
            if ((iy + 1) < gy):
                AddSpec(specs, CreateCylinderAlongAxis(botPts[ix, iy], botPts[ix, (iy + 1)], rC), ComponentLayerName)
    return True

def Direct_HoneycombSpaceGrid(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    nxH = int(Clamp(nx, 2, 4))
    nyH = int(Clamp(ny, 2, 4))
    hGrid = Clamp(height, 600.0, 3000.0)
    rC = Clamp((dia * 0.5), 32.0, 90.0)
    rW = max(22.0, (rC * 0.72))
    rx = (span / (((nxH * 1.65) + 0.5)))
    ry = (width / (((nyH * 1.80) + 0.5)))
    centers = np.empty((nxH, nyH,), dtype=object)
    for iy in range(int(0), int(nyH), 1):
        for ix in range(int(0), int(nxH), 1):
            cx = ((((ix * 1.55) + 0.85)) * rx)
            cy = (((((iy * 1.75) + ((0.875 if (((ix % 2) == 1)) else 0.0))) + 0.9)) * ry)
            bot = P(cx, cy, 0.0)
            centers[ix, iy] = bot
            AddSpec(specs, CreateSphereAt(bot, (rC * 2.1)), ComponentAccentLayerName)
            hex = np.empty((6,), dtype=object)
            for k in range(int(0), int(6), 1):
                ang = ((math.pi / 3.0) * k)
                hex[k] = P((cx + (rx * math.cos(ang))), (cy + (ry * math.sin(ang))), hGrid)
            for k in range(int(0), int(6), 1):
                AddSpec(specs, CreateCylinderAlongAxis(hex[k], hex[(((k + 1)) % 6)], rC), ComponentLayerName)
                AddSpec(specs, CreateCylinderAlongAxis(bot, hex[k], rW), ComponentLayerName)
    for iy in range(int(0), int(nyH), 1):
        for ix in range(int(0), int(nxH), 1):
            if ((ix + 1) < nxH):
                AddSpec(specs, CreateCylinderAlongAxis(centers[ix, iy], centers[(ix + 1), iy], rC), ComponentAccentLayerName)
            if ((iy + 1) < nyH):
                AddSpec(specs, CreateCylinderAlongAxis(centers[ix, iy], centers[ix, (iy + 1)], rC), ComponentAccentLayerName)
    return True

def Direct_SphericalDomeShell(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rDome = (span * 0.5)
    rise = Clamp(height, (rDome * 0.18), (rDome * 0.85))
    rings = 4
    segs = 12
    rTube = Clamp((dia * 0.5), 40.0, 100.0)
    for ir in range(int(1), int((rings + 1)), 1):
        frac = (float(ir) / rings)
        rCur = (rDome * frac)
        zCur = (rise * ((1.0 - (frac * frac))))
        fracPrev = (float(((ir - 1))) / rings)
        rPrev = (rDome * fracPrev)
        zPrev = (rise * ((1.0 - (fracPrev * fracPrev))))
        for s in range(int(0), int(segs), 1):
            a0 = (((2.0 * math.pi) * s) / segs)
            a1 = (((2.0 * math.pi) * ((s + 1))) / segs)
            p0 = P((rCur * math.cos(a0)), (rCur * math.sin(a0)), zCur)
            p1 = P((rCur * math.cos(a1)), (rCur * math.sin(a1)), zCur)
            pUp = P((rPrev * math.cos(a0)), (rPrev * math.sin(a0)), zPrev)
            AddSpec(specs, CreateCylinderAlongAxis(p0, p1, (rTube * 0.85)), ComponentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(p0, pUp, rTube), ComponentLayerName)
    AddSpec(specs, CreateSphereAt(P(0, 0, rise), (rTube * 2.5)), ComponentAccentLayerName)
    return True

def Direct_BeamStringStructure(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    segs = max(4, nx)
    archRise = Clamp((height * 0.45), 500.0, 3500.0)
    sag = Clamp((height * 0.55), 500.0, 3500.0)
    for i in range(int(0), int(segs), 1):
        x0 = ((span * i) / segs)
        x1 = ((span * ((i + 1))) / segs)
        zTop0 = (sag + (archRise * math.sin(((math.pi * i) / segs))))
        zTop1 = (sag + (archRise * math.sin(((math.pi * ((i + 1))) / segs))))
        zBot0 = (sag * ((1.0 - math.sin(((math.pi * i) / segs)))))
        zBot1 = (sag * ((1.0 - math.sin(((math.pi * ((i + 1))) / segs)))))
        AddSpec(specs, CreateBoxBetweenOriented(P(x0, 0, zTop0), P(x1, 0, zTop1), secB, (secH * 0.8), Vector3d.ZAxis), ComponentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, 0, zBot0), P(x1, 0, zBot1), Clamp((dia * 0.5), 18.0, 40.0)), ComponentAccentLayerName)
        if (i > 0):
            AddSpec(specs, CreateCylinderAlongAxis(P(x0, 0, zBot0), P(x0, 0, zTop0), 48.0), ComponentLayerName)
    return True

def Direct_TriangularPipeTruss(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    panels = max(4, nx)
    rChord = Clamp((dia * 0.5), 45.0, 130.0)
    rWeb = max(26.0, (rChord * 0.58))
    topW = Clamp(width, 800.0, 3600.0)
    botW = (0.0 if (input.ComponentType == 'TriangularPipeTruss') else (topW * 0.65))
    hTr = Clamp(height, 800.0, 3600.0)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, ((-topW) * 0.5), hTr), P(span, ((-topW) * 0.5), hTr), rChord), ComponentLayerName)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, (topW * 0.5), hTr), P(span, (topW * 0.5), hTr), rChord), ComponentLayerName)
    if (botW < 10.0):
        AddSpec(specs, CreateCylinderAlongAxis(P(0, 0, 0), P(span, 0, 0), (rChord * 1.1)), ComponentLayerName)
    else:
        AddSpec(specs, CreateCylinderAlongAxis(P(0, ((-botW) * 0.5), 0), P(span, ((-botW) * 0.5), 0), rChord), ComponentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(0, (botW * 0.5), 0), P(span, (botW * 0.5), 0), rChord), ComponentLayerName)
    step = (span / panels)
    for i in range(int(0), int(panels), 1):
        x0 = (i * step)
        x1 = (((i + 1)) * step)
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, ((-botW) * 0.5), 0), P(x1, ((-topW) * 0.5), hTr), rWeb), ComponentAccentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, (botW * 0.5), 0), P(x1, (topW * 0.5), hTr), rWeb), ComponentAccentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, ((-topW) * 0.5), hTr), P(x0, (topW * 0.5), hTr), rWeb), ComponentLayerName)
    return True

def Direct_MultiTierPipeRack(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    bays = int(Clamp(nx, 1, 5))
    tiers = int(Clamp(ny, 2, 5))
    bayLen = (width / bays)
    cantL = Clamp((span * 0.24), 700.0, 2200.0)
    for b in range(int(0), int((bays + 1)), 1):
        y = (b * bayLen)
        AddVerticalHLimb(specs, P(0, y, 0), height, secH, secB, tw, tf, ComponentLayerName)
        AddVerticalHLimb(specs, P(span, y, 0), height, secH, secB, tw, tf, ComponentLayerName)
        for t in range(int(1), int((tiers + 1)), 1):
            z = max(200.0, (((height * t) / tiers) - secH))
            AddHorizontalHBeamAlongX(specs, P((-cantL), y, z), (span + (2.0 * cantL)), (secH * 0.85), (secB * 0.85), tw, tf, ComponentLayerName)
            for pIdx in range(int(1), int((3 + 1)), 1):
                px = ((span * pIdx) / 4.0)
                AddSpec(specs, CreateBoxAt(P(px, y, ((z + (secH * 0.85)) + 75.0)), 180.0, max(140.0, (secB * 0.7)), 150.0), ComponentAccentLayerName)
    for t in range(int(1), int((tiers + 1)), 1):
        z = max(200.0, (((height * t) / tiers) - (secH * 0.85)))
        AddHorizontalHBeamAlongY(specs, P(0, 0, z), width, (secH * 0.75), (secB * 0.75), tw, tf, ComponentAccentLayerName)
        AddHorizontalHBeamAlongY(specs, P(span, 0, z), width, (secH * 0.75), (secB * 0.75), tw, tf, ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(0, 0, 0), P(0, bayLen, (height / tiers)), 90, 90), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(span, 0, 0), P(span, bayLen, (height / tiers)), 90, 90), ComponentAccentLayerName)
    return True

def Direct_ColdBoxSteelFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    tiers = int(Clamp(ny, 3, 6))
    dz = (height / tiers)
    for x in [0.0, span]:
        for y in [0.0, width]:
            AddVerticalHLimb(specs, P(x, y, 0), height, secH, secB, tw, tf, ComponentLayerName)
    for t in range(int(1), int((tiers + 1)), 1):
        z0 = (((t - 1)) * dz)
        z1 = (t * dz)
        zBeam = max(200.0, (z1 - (secH * 0.7)))
        AddHorizontalHBeamAlongX(specs, P(0, 0, zBeam), span, (secH * 0.7), (secB * 0.7), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongX(specs, P(0, width, zBeam), span, (secH * 0.7), (secB * 0.7), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongY(specs, P(0, 0, zBeam), width, (secH * 0.7), (secB * 0.7), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongY(specs, P(span, 0, zBeam), width, (secH * 0.7), (secB * 0.7), tw, tf, ComponentLayerName)
        for yFace in [0.0, width]:
            AddSpec(specs, CreateBoxBetween(P(0, yFace, z0), P(span, yFace, z1), 85, 85), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxBetween(P(span, yFace, z0), P(0, yFace, z1), 85, 85), ComponentAccentLayerName)
        for xFace in [0.0, span]:
            AddSpec(specs, CreateBoxBetween(P(xFace, 0, z0), P(xFace, width, z1), 85, 85), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxBetween(P(xFace, width, z0), P(xFace, 0, z1), 85, 85), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetween(P((span * 0.5), 0, z0), P((span * 0.5), 0, z1), 70, 70), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P((span * 0.5), width, z0), P((span * 0.5), width, z1), 70, 70), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (width * 0.5), (height + 10.0)), span, width, 20.0), ComponentAccentLayerName)
    return True

def Direct_StorageTankShell(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rOut = Clamp((dia * 0.5), 1000.0, 12000.0)
    rIn = max((rOut - max(10.0, wall)), (rOut * 0.96))
    AddSpec(specs, CreateHollowCylinderAt(P(0, 0, (height * 0.5)), rOut, rIn, height), ComponentLayerName)
    AddSpec(specs, CreateCylinderAt(P(0, 0, 10), (rOut + 80), 20), ComponentAccentLayerName)
    AddSpec(specs, CreateHollowFrustumAt(P(0, 0, (height + (rOut * 0.08))), (rOut + 40), (rOut - 20), max(300.0, (rOut * 0.16)), 12.0), ComponentLayerName)
    return True

def Direct_PipeSaddleSupport(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    dPipe = Clamp(dia, 200.0, 3200.0)
    bSad = Clamp(width, 200.0, 900.0)
    hSad = Clamp(height, 250.0, 1500.0)
    AddSpec(specs, CreateBoxAt(P(0, 0, 10), (dPipe * 0.9), bSad, 20), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P(0, 0, (hSad * 0.45)), (dPipe * 0.85), 16, (hSad * 0.85)), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P(((-dPipe) * 0.3), 0, (hSad * 0.4)), 12, (bSad * 0.85), (hSad * 0.75)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((dPipe * 0.3), 0, (hSad * 0.4)), 12, (bSad * 0.85), (hSad * 0.75)), ComponentAccentLayerName)
    return True

def Direct_AFrameSubstationGantry(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rLeg = Clamp((dia * 0.5), 80.0, 220.0)
    halfSpread = Clamp((width * 0.5), 700.0, 2200.0)
    for xSide in [0.0, span]:
        AddSpec(specs, CreateCylinderAlongAxis(P(xSide, (-halfSpread), 0), P(xSide, 0, height), rLeg), ComponentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(xSide, halfSpread, 0), P(xSide, 0, height), rLeg), ComponentLayerName)
    beamZ = (height * 0.82)
    AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, beamZ), P(span, 0, beamZ), 450, 600, Vector3d.ZAxis), ComponentAccentLayerName)
    return True

def Direct_FixedPvMountingRack(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    posts = max(2, nx)
    postStep = (span / ((posts - 1)))
    tiltDz = (width * 0.32)
    halfW = (width * 0.5)
    for i in range(int(0), int(posts), 1):
        x = (i * postStep)
        zFront = max(400.0, (height - (tiltDz * 0.35)))
        zRear = (height + (tiltDz * 0.35))
        AddSpec(specs, CreateBoxBetween(P(x, ((-halfW) * 0.55), 0), P(x, ((-halfW) * 0.55), zFront), 90, 90), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P(x, (halfW * 0.55), 0), P(x, (halfW * 0.55), zRear), 90, 90), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P(x, ((-halfW) * 0.55), (zFront * 0.5)), P(x, (halfW * 0.55), (zRear * 0.85)), 60, 60), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetweenOriented(P(x, (-halfW), (height - (tiltDz * 0.5))), P(x, halfW, (height + (tiltDz * 0.5))), 80, 110, Vector3d.ZAxis), ComponentLayerName)
    AddSpec(specs, CreateBoxBetween(P(0, ((-halfW) * 0.6), (height - (tiltDz * 0.3))), P(span, ((-halfW) * 0.6), (height - (tiltDz * 0.3))), 70, 90), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(0, (halfW * 0.6), (height + (tiltDz * 0.3))), P(span, (halfW * 0.6), (height + (tiltDz * 0.3))), 70, 90), ComponentAccentLayerName)
    return True

def Direct_TrackingPvMountingRack(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    posts = max(3, nx)
    postStep = (span / ((posts - 1)))
    torqueR = Clamp(((dia * 0.5) if (dia > 0) else 65.0), 50.0, 95.0)
    tiltDz = (width * 0.28)
    driveIdx = int(posts / 2)
    for i in range(int(0), int(posts), 1):
        x = (i * postStep)
        isDrive = ((i == driveIdx))
        postW = (140.0 if isDrive else 100.0)
        AddSpec(specs, CreateBoxBetween(P(x, 0, 0), P(x, 0, (height - torqueR)), postW, postW), ComponentLayerName)
        AddSpec(specs, CreateBoxAt(P(x, 0, height), (240.0 if isDrive else 160.0), (torqueR * 2.8), (torqueR * 2.6)), ComponentAccentLayerName)
    AddSpec(specs, CreateCylinderAlongAxis(P((-200.0), 0, height), P((span + 200.0), 0, height), torqueR), ComponentAccentLayerName)
    driveX = (driveIdx * postStep)
    actuatorBase = P(driveX, (-140.0), (height * 0.45))
    crankTip = P(driveX, ((-width) * 0.24), (height - (tiltDz * 0.24)))
    AddSpec(specs, CreateCylinderAlongAxis(actuatorBase, crankTip, 32.0), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxBetween(P(driveX, 0, height), crankTip, 60.0, 80.0), ComponentLayerName)
    for i in range(int(0), int(posts), 1):
        x = (i * postStep)
        AddSpec(specs, CreateBoxBetweenOriented(P(x, ((-width) * 0.5), ((height - (tiltDz * 0.5)) + torqueR)), P(x, (width * 0.5), ((height + (tiltDz * 0.5)) + torqueR)), 65.0, 95.0, Vector3d.ZAxis), ComponentLayerName)
    return True

def Direct_WindTurbineTower(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rBot = Clamp((dia * 0.5), 1000.0, 4000.0)
    rTop = (rBot * 0.62)
    tTower = Clamp(wall, 14.0, 60.0)
    AddSpec(specs, CreateHollowFrustumAt(P(0, 0, (height * 0.5)), rBot, rTop, height, tTower), ComponentLayerName)
    AddSpec(specs, CreateCylinderAt(P(0, 0, 25), (rBot + 180), 50), ComponentAccentLayerName)
    AddSpec(specs, CreateCylinderAt(P(0, 0, (height - 20)), (rTop + 120), 40), ComponentAccentLayerName)
    return True

def Direct_EnergyStoragePlatform(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    AddVerticalHLimb(specs, P(0, 0, 0), height, (secH * 0.7), secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, 0, 0), height, (secH * 0.7), secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(0, width, 0), height, (secH * 0.7), secB, tw, tf, ComponentLayerName)
    AddVerticalHLimb(specs, P(span, width, 0), height, (secH * 0.7), secB, tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, 0, (height - secH)), span, secH, secB, tw, tf, ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P(0, width, (height - secH)), span, secH, secB, tw, tf, ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (width * 0.5), (height + 6)), span, width, 12), ComponentAccentLayerName)
    return True

def Direct_PedestrianOverpassBridge(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    deckZ = height
    AddSpec(specs, CreateCylinderAt(P(0, (width * 0.5), (deckZ * 0.5)), 300, deckZ), ComponentLayerName)
    AddSpec(specs, CreateCylinderAt(P(span, (width * 0.5), (deckZ * 0.5)), 300, deckZ), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (width * 0.5), (deckZ + 450)), span, width, 900), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), 40, (deckZ + 1450)), span, 60, 1100), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((span * 0.5), (width - 40), (deckZ + 1450)), span, 60, 1100), ComponentAccentLayerName)
    return True

def Direct_CurtainWallMullionFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    cols = max(2, (nx + 1))
    rows = max(2, (ny + 1))
    for c in range(int(0), int(cols), 1):
        x = ((width * c) / ((cols - 1)))
        AddSpec(specs, CreateBoxBetweenOriented(P(x, 0, 0), P(x, 0, height), secB, secH, Vector3d.YAxis), ComponentLayerName)
    for r in range(int(0), int(rows), 1):
        z = ((height * r) / ((rows - 1)))
        AddSpec(specs, CreateBoxBetweenOriented(P(0, 0, z), P(width, 0, z), (secB * 0.8), (secH * 0.6), Vector3d.YAxis), ComponentAccentLayerName)
    return True

def Direct_SteelBoxGirderBridge(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    isSingle = (input.ComponentType == 'SteelBoxGirderBridgeSingleCell')
    isMulti = (input.ComponentType == 'SteelBoxGirderBridgeMultiCell')
    isStream = (input.ComponentType == 'SteelBoxGirderBridgeStreamlined')
    cellCount = 1 if isSingle else int(Clamp(input.GridCountY if input.GridCountY >= 3 else 4,3,6)) if isMulti else int(Clamp(input.GridCountY if input.GridCountY >= 3 else 3,3,5)) if isStream else 2
    webCount = cellCount + 1
    L = Clamp((input.SpanMm if (input.SpanMm > 1000) else ((90000.0 if isStream else ((45000.0 if isMulti else 30000.0))))), 6000.0, 180000.0)
    W = Clamp((input.WidthMm if (input.WidthMm > 1000) else ((28000.0 if isStream else ((22000.0 if isMulti else ((10000.0 if isSingle else 12000.0))))))), 4000.0, 42000.0)
    H = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 400) else ((input.HeightMm if (input.HeightMm > 400) else ((3000.0 if isStream else ((2000.0 if isMulti else ((1400.0 if isSingle else 1800.0))))))))), 600.0, 5500.0)
    defaultBoxRatio = (0.78 if isStream else ((0.74 if isMulti else ((0.56 if isSingle else 0.68)))))
    boxTopW = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 1000) else (W * defaultBoxRatio)), (W * 0.42), (W * 0.90))
    webT = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 4) else ((16.0 if (isMulti or isStream) else 14.0))), 8.0, 60.0)
    topT = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 4) else ((16.0 if isSingle else 18.0))), 12.0, 80.0)
    botT = max(12.0, min(topT, (topT - 2.0)))
    stiffSp = Clamp((input.StiffenerSpacingMm if (input.StiffenerSpacingMm > 500) else ((2000.0 if isSingle else 2500.0))), 1200.0, 6000.0)
    visTopT = max((topT * 3.0), (H * 0.048))
    visBotT = max((botT * 2.5), (H * 0.036))
    visWebT = max((webT * 3.0), min(120.0, (boxTopW * 0.012)))
    zBear = max(260.0, (H * 0.16))
    zBot = zBear
    zTop = (zBear + H)
    hw = max(300.0, ((H - visTopT) - visBotT))
    yC = (W * 0.5)
    slopeInset = (min((boxTopW * 0.16), (H * 0.95)) if isStream else min((boxTopW * 0.10), (hw / 5.0)))
    yLTop = (((W - boxTopW)) * 0.5)
    yRTop = (W - yLTop)
    yLBot = (yLTop + slopeInset)
    yRBot = (yRTop - slopeInset)
    botW = max(1200.0, (yRBot - yLBot))
    bx0 = min(1400.0, (L * 0.05))
    bx1 = (L - bx0)
    bearingsPerEnd = (3 if (webCount >= 5) else 2)
    for bx in [bx0, bx1]:
        for bi in range(int(0), int(bearingsPerEnd), 1):
            by = ((((yLBot + 450.0) if (bi == 0) else (yRBot - 450.0))) if (bearingsPerEnd == 2) else (((yLBot + 450.0) + ((((botW - 900.0)) * bi) / ((bearingsPerEnd - 1))))))
            AddSpec(specs, CreateBoxAt(P(bx, by, (zBear * 0.5)), 750, 750, zBear), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), yC, (zTop - (visTopT * 0.5))), L, W, visTopT), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), yC, (zBot + (visBotT * 0.5))), L, botW, visBotT), ComponentLayerName)
    if isStream:
        zNose = (zBot + (H * 0.52))
        noseThick = max(visWebT, 70.0)
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), 0.0, zNose), P((L * 0.5), (yLTop * 0.25), (zTop - (visTopT * 0.5))), L, noseThick), ComponentLayerName)
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), 0.0, zNose), P((L * 0.5), yLBot, (zBot + (visBotT * 0.5))), L, noseThick), ComponentLayerName)
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), W, zNose), P((L * 0.5), (W - (yLTop * 0.25)), (zTop - (visTopT * 0.5))), L, noseThick), ComponentLayerName)
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), W, zNose), P((L * 0.5), yRBot, (zBot + (visBotT * 0.5))), L, noseThick), ComponentLayerName)
        for w in range(int(0), int(webCount), 1):
            frac = (float(w) / ((webCount - 1)))
            wy = (yLBot + (botW * frac))
            AddSpec(specs, CreateBoxAt(P((L * 0.5), wy, ((zBot + visBotT) + (hw * 0.5))), L, visWebT, hw), ComponentLayerName)
    else:
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), yLBot, (zBot + (visBotT * 0.5))), P((L * 0.5), yLTop, (zTop - (visTopT * 0.5))), L, visWebT), ComponentLayerName)
        AddSpec(specs, CreateSlopedWebAlongX(P((L * 0.5), yRBot, (zBot + (visBotT * 0.5))), P((L * 0.5), yRTop, (zTop - (visTopT * 0.5))), L, visWebT), ComponentLayerName)
        for w in range(int(1), int((webCount - 1)), 1):
            frac = (float(w) / ((webCount - 1)))
            wy = (yLBot + (botW * frac))
            AddSpec(specs, CreateBoxAt(P((L * 0.5), wy, ((zBot + visBotT) + (hw * 0.5))), L, visWebT, hw), ComponentLayerName)
    ribHTop = max(180.0, min(300.0, (hw * 0.17)))
    ribHBot = max(140.0, min(220.0, (hw * 0.13)))
    uRibPerCell = max(2, min(5, int(round((((botW / cellCount)) / 900.0)))))
    for c in range(int(0), int(cellCount), 1):
        cY0 = (yLBot + ((botW * c) / cellCount))
        cY1 = (yLBot + ((botW * ((c + 1))) / cellCount))
        for r in range(int(1), int((uRibPerCell + 1)), 1):
            ry = (cY0 + ((((cY1 - cY0)) * r) / ((uRibPerCell + 1))))
            AddSpec(specs, CreateBoxAt(P((L * 0.5), ry, ((zTop - visTopT) - (ribHTop * 0.5))), L, 110.0, ribHTop), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxAt(P((L * 0.5), ry, ((zBot + visBotT) + (ribHBot * 0.5))), L, 55.0, ribHBot), ComponentAccentLayerName)
    diaphCount = max(4, min(16, int(round((L / stiffSp)))))
    for i in range(int(1), int((diaphCount + 1)), 1):
        x = ((L * i) / diaphCount)
        dThick = max(36.0, (webT * 2.2))
        dH = (hw * 0.28)
        AddSpec(specs, CreateBoxAt(P(x, yC, ((zTop - visTopT) - (dH * 0.5))), dThick, (botW - (2.0 * visWebT)), dH), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxAt(P(x, yC, ((zBot + visBotT) + (dH * 0.5))), dThick, (botW - (2.0 * visWebT)), dH), ComponentAccentLayerName)
        if (not isStream):
            AddSpec(specs, CreateBoxBetweenOriented(P(x, yLTop, (zBot + (H * 0.42))), P(x, 0.0, ((zTop - visTopT) - 60.0)), 48.0, max(160.0, (H * 0.18)), Vector3d.ZAxis), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxBetweenOriented(P(x, yRTop, (zBot + (H * 0.42))), P(x, W, ((zTop - visTopT) - 60.0)), 48.0, max(160.0, (H * 0.18)), Vector3d.ZAxis), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), 160.0, (zTop + 300.0)), L, 300.0, 600.0), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W - 160.0), (zTop + 300.0)), L, 300.0, 600.0), ComponentAccentLayerName)
    return True

def Direct_SteelTrussGirderBridge(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    L = Clamp((input.SpanMm if (input.SpanMm > 2000) else 60000.0), 12000.0, 160000.0)
    W = Clamp((input.WidthMm if (input.WidthMm > 1000) else 10000.0), 4000.0, 36000.0)
    H = Clamp((input.HeightMm if (input.HeightMm > 1000) else 8000.0), 2500.0, 20000.0)
    chH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 200) else 600.0), 250.0, 1400.0)
    chB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 150) else 450.0), 200.0, 1100.0)
    bays = int(Clamp((input.GridCountX if (input.GridCountX > 2) else 8), 4, 20))
    zBear = 350.0
    zBot = (zBear + (chH * 0.5))
    zTop = (zBot + H)
    for xEnd in [400.0, (L - 400.0)]:
        AddSpec(specs, CreateBoxAt(P(xEnd, 0.0, (zBear * 0.5)), 900, 900, zBear), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxAt(P(xEnd, W, (zBear * 0.5)), 900, 900, zBear), ComponentAccentLayerName)
    for ySide in [0.0, W]:
        AddSpec(specs, CreateBoxAt(P((L * 0.5), ySide, zBot), L, chB, chH), ComponentLayerName)
        AddSpec(specs, CreateBoxAt(P((L * 0.5), ySide, zTop), L, chB, chH), ComponentLayerName)
    webB = (chB * 0.78)
    webH = (chH * 0.78)
    for i in range(int(0), int((bays + 1)), 1):
        x = ((L * i) / bays)
        for ySide in [0.0, W]:
            AddSpec(specs, CreateBoxBetweenOriented(P(x, ySide, zBot), P(x, ySide, zTop), webB, webH, Vector3d.XAxis), ComponentLayerName)
        AddSpec(specs, CreateBoxAt(P(x, (W * 0.5), zBot), 340, (W - chB), (chH * 0.95)), ComponentLayerName)
        AddSpec(specs, CreateBoxAt(P(x, (W * 0.5), zTop), 300, (W - chB), (chH * 0.70)), ComponentAccentLayerName)
        if (i < bays):
            xNext = ((L * ((i + 1))) / bays)
            rising = (((i % 2) == 0))
            zA = (zBot if rising else zTop)
            zB = (zTop if rising else zBot)
            for ySide in [0.0, W]:
                AddSpec(specs, CreateBoxBetweenOriented(P(x, ySide, zA), P(xNext, ySide, zB), (webB * 0.9), (webH * 0.9), Vector3d.ZAxis), ComponentLayerName)
            AddSpec(specs, CreateBoxBetweenOriented(P(x, 0.0, zTop), P(xNext, W, zTop), 220, 260, Vector3d.ZAxis), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxBetweenOriented(P(x, W, zTop), P(xNext, 0.0, zTop), 220, 260, Vector3d.ZAxis), ComponentAccentLayerName)
    for xEnd in [0.0, L]:
        AddSpec(specs, CreateBoxBetweenOriented(P(xEnd, 0.0, (zTop - (H * 0.25))), P(xEnd, (W * 0.22), zTop), 220, 240, Vector3d.ZAxis), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetweenOriented(P(xEnd, W, (zTop - (H * 0.25))), P(xEnd, (W * 0.78), zTop), 220, 240, Vector3d.ZAxis), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.33), (zBot + (chH * 0.15))), L, 260, (chH * 0.65)), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.67), (zBot + (chH * 0.15))), L, 260, (chH * 0.65)), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.5), (zBot + (chH * 0.45))), L, (W - (chB * 1.1)), 140), ComponentAccentLayerName)
    return True

def Direct_BillboardTrafficPole(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    rPole = Clamp((dia * 0.5), 90.0, 350.0)
    armLen = Clamp(span, 2000.0, 12000.0)
    AddSpec(specs, CreateCylinderAt(P(0, 0, (height * 0.5)), rPole, height), ComponentLayerName)
    AddSpec(specs, CreateCylinderAt(P(0, 0, 18), (rPole + 150), 36), ComponentAccentLayerName)
    AddSpec(specs, CreateCylinderAlongAxis(P(0, 0, (height * 0.85)), P(armLen, 0, (height * 0.85)), (rPole * 0.65)), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((armLen * 0.65), 0, (height * 0.85)), (armLen * 0.55), 80, max(900.0, (width * 0.6))), ComponentAccentLayerName)
    return True

DIRECT = {
    'SingleSlopePortalFrame': Direct_SingleSlopePortalFrame,
    'HighLowSpanPortalFrame': Direct_HighLowSpanPortalFrame,
    'CranePortalFrame': Direct_CranePortalFrame,
    'SkylightPortalFrame': Direct_SkylightPortalFrame,
    'GableEndColumn': Direct_GableEndColumn,
    'WallGirtBeam': Direct_WallGirtBeam,
    'RoofHorizontalBracing': Direct_RoofHorizontalBracing,
    'LongitudinalTieStrut': Direct_LongitudinalTieStrut,
    'KneeBraceStrut': Direct_KneeBraceStrut,
    'SagRodBracing': Direct_SagRodBracing,
    'RoofSteelGutter': Direct_RoofSteelGutter,
    'EccentricBracedFrame': Direct_EccentricBracedFrame,
    'BucklingRestrainedBraceFrame': Direct_EccentricBracedFrame,
    'CompositeFloorBeam': Direct_CompositeFloorBeam,
    'OutriggerTruss': Direct_OutriggerTruss,
    'BeltTruss': Direct_BeltTruss,
    'TransferTruss': Direct_TransferTruss,
    'DiagonalSquarePyramidGrid': Direct_DiagonalSquarePyramidGrid,
    'TriangularPyramidGrid': Direct_TriangularPyramidGrid,
    'HoneycombSpaceGrid': Direct_HoneycombSpaceGrid,
    'SphericalDomeShell': Direct_SphericalDomeShell,
    'BeamStringStructure': Direct_BeamStringStructure,
    'TriangularPipeTruss': Direct_TriangularPipeTruss,
    'TrapezoidalPipeTruss': Direct_TriangularPipeTruss,
    'MultiTierPipeRack': Direct_MultiTierPipeRack,
    'ColdBoxSteelFrame': Direct_ColdBoxSteelFrame,
    'StorageTankShell': Direct_StorageTankShell,
    'PipeSaddleSupport': Direct_PipeSaddleSupport,
    'AFrameSubstationGantry': Direct_AFrameSubstationGantry,
    'FixedPvMountingRack': Direct_FixedPvMountingRack,
    'TrackingPvMountingRack': Direct_TrackingPvMountingRack,
    'WindTurbineTower': Direct_WindTurbineTower,
    'EnergyStoragePlatform': Direct_EnergyStoragePlatform,
    'PedestrianOverpassBridge': Direct_PedestrianOverpassBridge,
    'CurtainWallMullionFrame': Direct_CurtainWallMullionFrame,
    'SteelBoxGirderBridge': Direct_SteelBoxGirderBridge,
    'SteelBoxGirderBridgeSingleCell': Direct_SteelBoxGirderBridge,
    'SteelBoxGirderBridgeMultiCell': Direct_SteelBoxGirderBridge,
    'SteelBoxGirderBridgeStreamlined': Direct_SteelBoxGirderBridge,
    'SteelTrussGirderBridge': Direct_SteelTrussGirderBridge,
    'BillboardTrafficPole': Direct_BillboardTrafficPole,
}
def Direct_FurnaceSteelFrame(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    tiers = int(Clamp(ny, 2, 5))
    cx = (span * 0.5)
    cy = (width * 0.5)
    rRing = (min(span, width) * 0.34)
    for x in [0.0, span]:
        for y in [0.0, width]:
            AddVerticalHLimb(specs, P(x, y, 0), height, (secH * 1.1), (secB * 1.1), tw, tf, ComponentLayerName)
    for t in range(int(1), int((tiers + 1)), int(1)):
        z = max(300.0, (((height * t) / tiers) - secH))
        AddHorizontalHBeamAlongX(specs, P(0, 0, z), span, (secH * 0.9), (secB * 0.85), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongX(specs, P(0, width, z), span, (secH * 0.9), (secB * 0.85), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongY(specs, P(0, 0, z), width, (secH * 0.9), (secB * 0.85), tw, tf, ComponentLayerName)
        AddHorizontalHBeamAlongY(specs, P(span, 0, z), width, (secH * 0.9), (secB * 0.85), tw, tf, ComponentLayerName)
        oct = 8
        for k in range(int(0), int(oct), int(1)):
            a0 = (((2.0 * math.pi) * k) / oct)
            a1 = (((2.0 * math.pi) * ((k + 1))) / oct)
            p0 = P((cx + (rRing * math.cos(a0))), (cy + (rRing * math.sin(a0))), (z + (secH * 0.45)))
            p1 = P((cx + (rRing * math.cos(a1))), (cy + (rRing * math.sin(a1))), (z + (secH * 0.45)))
            AddSpec(specs, CreateBoxBetweenOriented(p0, p1, (secB * 0.6), (secH * 0.65), Vector3d.ZAxis), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxBetween(P(0, cy, (z + (secH * 0.45))), P((cx - rRing), cy, (z + (secH * 0.45))), (secB * 0.5), (secH * 0.55)), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P((cx + rRing), cy, (z + (secH * 0.45))), P(span, cy, (z + (secH * 0.45))), (secB * 0.5), (secH * 0.55)), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P(cx, 0, (z + (secH * 0.45))), P(cx, (cy - rRing), (z + (secH * 0.45))), (secB * 0.5), (secH * 0.55)), ComponentLayerName)
        AddSpec(specs, CreateBoxBetween(P(cx, (cy + rRing), (z + (secH * 0.45))), P(cx, width, (z + (secH * 0.45))), (secB * 0.5), (secH * 0.55)), ComponentLayerName)
    AddHorizontalHBeamAlongX(specs, P((-600.0), cy, (height + 200.0)), (span + 1200.0), (secH * 0.9), (secB * 0.75), tw, tf, ComponentAccentLayerName)
    return True
DIRECT["FurnaceSteelFrame"]=Direct_FurnaceSteelFrame

def Direct_SteelTiedArchBridge(specs,input):
    span = Clamp((input.SpanMm if (input.SpanMm > 100) else 9000.0), 500.0, 80000.0)
    width = Clamp((input.WidthMm if (input.WidthMm > 50) else 4500.0), 120.0, 50000.0)
    height = Clamp((input.HeightMm if (input.HeightMm > 50) else 4500.0), 150.0, 80000.0)
    secH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 20) else 350.0), 50.0, 1600.0)
    secB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 20) else 180.0), 30.0, 800.0)
    tw = Clamp((input.WebThicknessMm if (input.WebThicknessMm > 1) else 8.0), 3.0, 40.0)
    tf = Clamp((input.FlangeThicknessMm if (input.FlangeThicknessMm > 1) else 12.0), 3.0, 60.0)
    dia = Clamp((input.DiameterMm if (input.DiameterMm > 10) else 219.0), 12.0, 18000.0)
    wall = Clamp((input.WallThicknessMm if (input.WallThicknessMm > 1) else 8.0), 2.5, 60.0)
    nx = int(Clamp((input.GridCountX if (input.GridCountX > 0) else 4), 1, 12))
    ny = int(Clamp((input.GridCountY if (input.GridCountY > 0) else 2), 1, 8))
    L = Clamp((input.SpanMm if (input.SpanMm > 2000) else 80000.0), 16000.0, 200000.0)
    W = Clamp((input.WidthMm if (input.WidthMm > 1000) else 12000.0), 4000.0, 40000.0)
    fRise = Clamp((input.HeightMm if (input.HeightMm > 1000) else 16000.0), 2500.0, 45000.0)
    archR = Clamp((((input.DiameterMm if (input.DiameterMm > 100) else 800.0)) * 0.5), 180.0, 1200.0)
    tieH = Clamp((input.SectionHeightMm if (input.SectionHeightMm > 200) else 1200.0), 400.0, 2800.0)
    tieB = Clamp((input.SectionWidthMm if (input.SectionWidthMm > 150) else 600.0), 250.0, 1600.0)
    hangers = int(Clamp((input.GridCountX if (input.GridCountX > 2) else 17), 5, 25))
    zBear = 350.0
    zDeck = (zBear + tieH)
    for xEnd in [0.0, L]:
        xIn = (600.0 if (xEnd < (L * 0.5)) else (L - 600.0))
        for ySide in [0.0, W]:
            AddSpec(specs, CreateBoxAt(P(xIn, ySide, (zBear * 0.5)), 1100, 1100, zBear), ComponentAccentLayerName)
            AddSpec(specs, CreateBoxAt(P(xIn, ySide, (zBear + (tieH * 0.65))), 2200, (tieB * 1.45), (tieH * 1.3)), ComponentAccentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), 0.0, (zBear + (tieH * 0.5))), L, tieB, tieH), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), W, (zBear + (tieH * 0.5))), L, tieB, tieH), ComponentLayerName)
    archSegs = 24
    for i in range(int(0), int(archSegs), int(1)):
        u0 = (float(i) / archSegs)
        u1 = (float(((i + 1))) / archSegs)
        x0 = (L * u0)
        x1 = (L * u1)
        z0 = (zDeck + (((4.0 * fRise) * u0) * ((1.0 - u0))))
        z1 = (zDeck + (((4.0 * fRise) * u1) * ((1.0 - u1))))
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, 0.0, z0), P(x1, 0.0, z1), archR), ComponentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(x0, W, z0), P(x1, W, z1), archR), ComponentLayerName)
    hangerR = Clamp((archR * 0.16), 45.0, 110.0)
    braceR = Clamp((archR * 0.52), 120.0, 420.0)
    bracePts = []
    for i in range(int(1), int((hangers + 1)), int(1)):
        u = (float(i) / ((hangers + 1)))
        x = (L * u)
        zArch = (zDeck + (((4.0 * fRise) * u) * ((1.0 - u))))
        AddSpec(specs, CreateCylinderAlongAxis(P(x, 0.0, zDeck), P(x, 0.0, zArch), hangerR), ComponentAccentLayerName)
        AddSpec(specs, CreateCylinderAlongAxis(P(x, W, zDeck), P(x, W, zArch), hangerR), ComponentAccentLayerName)
        AddSpec(specs, CreateBoxAt(P(x, (W * 0.5), (zBear + (tieH * 0.55))), 320, (W - tieB), max(450.0, (tieH * 0.65))), ComponentLayerName)
        if ((zArch - zDeck) >= max(5200.0, (fRise * 0.52))):
            bracePts.append(P(x, 0.0, zArch))
    braceStride = max(1, (builtins.len(bracePts) // 5))
    prevBrace = None
    for i in range(int(0), int(builtins.len(bracePts)), int(braceStride)):
        pL = bracePts[i]
        pR = P(pL.X, W, pL.Z)
        AddSpec(specs, CreateCylinderAlongAxis(pL, pR, braceR), ComponentAccentLayerName)
        if prevBrace is not None:
            prevL = prevBrace
            prevR = P(prevL.X, W, prevL.Z)
            AddSpec(specs, CreateCylinderAlongAxis(prevL, pR, (braceR * 0.72)), ComponentAccentLayerName)
            AddSpec(specs, CreateCylinderAlongAxis(prevR, pL, (braceR * 0.72)), ComponentAccentLayerName)
        prevBrace = pL
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.33), (zBear + (tieH * 0.72))), L, 260, max(360.0, (tieH * 0.45))), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.67), (zBear + (tieH * 0.72))), L, 260, max(360.0, (tieH * 0.45))), ComponentLayerName)
    AddSpec(specs, CreateBoxAt(P((L * 0.5), (W * 0.5), (zDeck - 70.0)), L, (W - (tieB * 1.1)), 140), ComponentAccentLayerName)
    return True
DIRECT["SteelTiedArchBridge"]=Direct_SteelTiedArchBridge

def Direct_SegmentFallback(specs,input):
    span=Clamp(input.SpanMm if input.SpanMm>100 else 9000.,500.,80000.)
    width=Clamp(input.WidthMm if input.WidthMm>50 else 4500.,120.,50000.)
    height=Clamp(input.HeightMm if input.HeightMm>50 else 4500.,150.,80000.)
    secH=Clamp(input.SectionHeightMm if input.SectionHeightMm>20 else 350.,50.,1600.)
    secB=Clamp(input.SectionWidthMm if input.SectionWidthMm>20 else 180.,30.,800.)
    nx=int(Clamp(input.GridCountX if input.GridCountX>0 else 4,1,12))
    for name,role,x0,y0,z0,x1,y1,z1 in SEGMENTS[input.ComponentType](input.ComponentType,span,width,height,max(2,nx)):
        w=secH if role==0 else secH*.85 if role==1 else max(50,secB*.55)
        t=secB if role==0 else secB*.85 if role==1 else max(50,secB*.55)
        # This is the *actual* DSL native branch: rectangular segments, not standard extrusion.
        spec=CreateBoxBetween(P(x0,y0,z0),P(x1,y1,z1),w,t)
        add(specs,name,"原生扩展矩形段",spec.solid,kind="member")
    return True
# Extended source fallback list is not all possible segment helper names.
for typ in ("SlabSpiralStair","GratingPlateLayout","RoofAccessLadder","AngleSteelRoofTruss","SteelTransferGirderTruss","RoofSkylightFrame","SteppedLatticeColumn","CraneTrussGirderBrake","SphericalTankLegSupport","TransmissionLineTower","SteelConcreteCompositeGirderBridge","SteelBridgePierCapBeam","BulkTransferStationFrame","BoilerSteelFrame","OffshoreJacketFoundation","TubularTransmissionTower500kV","SubstationGantry500kV","GantryEndColumn500kV","GantryMidColumn500kV","GantryLatticeBeam500kV","GantryBeamWalkway500kV","GantryGroundWirePost500kV","TaperedLightningRod500kV","GantryAccessLadder500kV","DirectAirCoolingPlatform","CoalBunkerSteelHopper","LoadingRackPlatform","BlastFurnaceSteelFrame","EspScrReactorSteelFrame","CableStayedBridgePylonAnchor","HighwaySignGantry","RebarTrussDeckUnit","RidgeVentilatorFrame","FlexibleCablePvSupport"):
    if typ in SEGMENTS:DIRECT[typ]=Direct_SegmentFallback
