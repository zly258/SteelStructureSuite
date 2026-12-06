using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>
    /// 钢结构扩展 6 类深化节点力学与零件计算引擎
    /// 覆盖：梁柱双角钢铰接、钢柱高强螺栓拼接、门刚屋脊双坡端板、悬臂牛腿、圆管/方管相贯 K/T/Y 管节点、埋入式钢柱脚。
    /// 严格依据 GB 50017-2017（第 11/12/13 章）、GB 51022-2015（第 10.2 节）、JGJ 82-2011、JGJ 99-2015、GB 50661-2011、16G519。
    /// 纯 C# 实现，不依赖 AutoCAD/WPF 程序集，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ExtendedConnectionCalculationService
    {
        private const double SteelDensityKgPerMm3 = SteelMaterialTable.SteelDensityKgPerM3 * 1e-9; // 7.85e-6 kg/mm³
        private const double BetaFTransverse = 1.22; // GB 50017-2017 第 11.2.2 条正面角焊缝强度增大系数 βf

        /// <summary>
        /// 判断当前扩展计算引擎是否支持指定节点类型。
        /// </summary>
        public static bool CanHandle(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                case ConnectionType.ColumnSpliceBolted:
                case ConnectionType.PortalFrameRidgeEndPlate:
                case ConnectionType.CantileverCorbelBracket:
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.ColumnBaseEmbedded:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 执行扩展 6 类节点的分步规范力学计算、零件几何轮廓与螺栓材料清单汇总。
        /// </summary>
        public static ConnectionCalculationResult Calculate(ConnectionDesignInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            if (!CanHandle(input.ConnectionType))
                throw new NotSupportedException("扩展计算引擎不支持的节点类型: " + input.ConnectionType);

            var result = new ConnectionCalculationResult
            {
                Input = input,
                CalculatedAtUtc = DateTime.UtcNow
            };

            double gamma0 = input.ImportanceFactorGamma0 > 0.0 ? input.ImportanceFactorGamma0 : 1.0;
            double gammaRE = input.SeismicFactorGammaRE > 0.0 ? input.SeismicFactorGammaRE : 1.0;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    CalculateBeamColumnDoubleAngleShear(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    CalculateColumnSpliceBolted(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    CalculatePortalFrameRidgeEndPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    CalculateCantileverCorbelBracket(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.TubularKTJointWelded:
                    CalculateTubularKTJointWelded(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    CalculateColumnBaseEmbedded(input, result, gamma0, gammaRE);
                    break;
            }

            FinalizeResult(input, result, gamma0, gammaRE);
            return result;
        }

        // =========================================================================
        // 1. 梁-柱双角钢高强螺栓铰接 (BeamColumnDoubleAngleShear)
        // =========================================================================
        private static void CalculateBeamColumnDoubleAngleShear(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SectionProfile beam = EnsureSection(input.SecondarySection, 400, 200, 8, 13);

            double legMm = input.DoubleAngleLegMm > 0.0 ? input.DoubleAngleLegMm : 100.0;
            double ta = input.DoubleAngleThicknessMm > 0.0 ? input.DoubleAngleThicknessMm : 10.0;

            SteelStrengthValues angleSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, ta);
            SteelStrengthValues beamSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, beam.Tw);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(12, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(2, input.BoltRows);
            int colsWeb = Math.Max(1, input.BoltColumns);
            int webBoltCount = rows * colsWeb;
            int colBoltCount = rows * 2; // 左右双角钢外伸肢各 1 列

            double pitch = Math.Max(bolt.DiameterMm * 2.5, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 75.0);
            double gaugeWeb = Math.Max(bolt.DiameterMm * 2.5, input.BoltGaugeMm > 0.0 ? Math.Min(input.BoltGaugeMm, legMm) : 65.0);
            double endDist = Math.Max(d0 * 1.2, input.EndDistanceMm > 0.0 ? input.EndDistanceMm : 40.0);
            double edgeDist = Math.Max(d0 * 1.2, input.EdgeDistanceMm > 0.0 ? input.EdgeDistanceMm : 35.0);
            double clearance = Math.Max(10.0, input.EndClearanceMm);

            double beamClearWebH = Math.Max(120.0, beam.H - 2.0 * beam.Tf - 20.0);
            double minAngleLen = (rows - 1) * pitch + 2.0 * endDist;
            double angleLen = input.PlateHeightMm > 0.0
                ? Math.Max(minAngleLen, Math.Min(input.PlateHeightMm, beamClearWebH))
                : Math.Min(beamClearWebH, Math.Max(minAngleLen, beamClearWebH * 0.7));
            if (angleLen < minAngleLen) angleLen = minAngleLen;

            double shearAbs = Math.Abs(input.ShearKn);
            double axialKn = input.AxialKn; // 正为受拉，负为受压
            double momentAbs = Math.Abs(input.MomentKnM);

            // --- DA-01: 梁腹板侧双剪面群栓抗剪/承压验算（含偏心距 e0） ---
            // 剪力作用面位于柱翼缘外表面，梁腹板侧螺栓群形心至柱翼缘面偏心距 e0
            double webCentroidFromAngleBack = Math.Max(legMm * 0.5, clearance + edgeDist + 0.5 * (colsWeb - 1) * gaugeWeb);
            double e0 = webCentroidFromAngleBack;
            double meKnMm = shearAbs * e0; // 偏心弯矩 (kN·mm)

            // 计算梁腹板侧螺栓群极惯性矩 Σ(xi² + yi²)
            double sumR2Web = 0.0;
            double maxXWeb = 0.0;
            double maxYWeb = 0.0;
            double halfSpanX = 0.5 * (colsWeb - 1) * gaugeWeb;
            double halfSpanY = 0.5 * (rows - 1) * pitch;

            for (int r = 0; r < rows; r++)
            {
                double yi = -halfSpanY + r * pitch;
                for (int c = 0; c < colsWeb; c++)
                {
                    double xi = -halfSpanX + c * gaugeWeb;
                    sumR2Web += xi * xi + yi * yi;
                    if (Math.Abs(xi) > maxXWeb) maxXWeb = Math.Abs(xi);
                    if (Math.Abs(yi) > maxYWeb) maxYWeb = Math.Abs(yi);
                }
            }
            if (sumR2Web < 1e-6) sumR2Web = 1.0;

            // 最不利角螺栓分量：水平向（轴力 + 弯矩产生水平分力）与竖向（剪力 + 弯矩产生竖向分力）
            double vxWeb = Math.Abs(axialKn) / webBoltCount + meKnMm * maxYWeb / sumR2Web;
            double vyWeb = shearAbs / webBoltCount + meKnMm * maxXWeb / sumR2Web;
            double nvWebMax = gamma0 * Math.Sqrt(vxWeb * vxWeb + vyWeb * vyWeb);

            double sumTBearingWeb = Math.Min(beam.Tw, 2.0 * ta);
            SteelGrade bearingGradeWeb = beam.Tw <= 2.0 * ta ? input.SecondarySteelGrade : input.PlateSteelGrade;
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, bearingGradeWeb, sumTBearingWeb, 2, gammaRE);

            result.Steps.Add(CreateStep(
                "DA-01",
                "螺栓连接",
                "梁腹板侧双剪面群栓抗剪/滑移验算（含偏心距）",
                capWeb.ShearClause,
                "Nv,max = γ0·√[(|N|/nw + V·e0·ymax/Σr²)² + (V/nw + V·e0·xmax/Σr²)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "nw={0}(nf=2), e0={1:F1}mm, Me={2:F1}kN·m, Σr²={3:F0}mm², Vx={4:F2}kN, Vy={5:F2}kN → Nv,max={6:F2}kN; {7} → Nvb/γRE={8:F2}kN",
                    webBoltCount, e0, meKnMm / 1000.0, sumR2Web, vxWeb, vyWeb, nvWebMax, capWeb.ShearDetail, capWeb.ShearCapacityKn),
                nvWebMax,
                capWeb.ShearCapacityKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "双角钢夹梁腹板双剪面（Σt={0:F1}mm），考虑剪力偏心距 e0={1:F1}mm", sumTBearingWeb, e0)));

            // --- DA-02: 梁腹板侧孔壁承压极限复核 ---
            BoltStrengthValues boltStrWeb = SteelMaterialTable.GetBoltStrength(input.BoltGrade, input.BoltKind, bearingGradeWeb);
            double ncbWeb = bolt.DiameterMm * sumTBearingWeb * boltStrWeb.Fcb / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep(
                "DA-02",
                "螺栓连接",
                "梁腹板侧螺栓孔壁承压强度复核",
                "GB 50017-2017 11.4.3-2",
                "Nv,max ≤ Ncb / γRE = d·Σt·fcb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "d={0}mm, Σt=min({1:F1}, 2×{2:F1})={3:F1}mm, fcb={4:F0}MPa → Ncb/γRE={5:F2}kN",
                    bolt.DiameterMm, beam.Tw, ta, sumTBearingWeb, boltStrWeb.Fcb, ncbWeb),
                nvWebMax,
                ncbWeb,
                "kN",
                "校核梁腹板与双角钢叠加厚度的孔壁承压极限储备"));

            // --- DA-03: 柱翼缘侧螺栓群抗剪与拉剪联合作用验算 ---
            double sumTBearingCol = Math.Min(ta, col.Tf);
            SteelGrade bearingGradeCol = ta <= col.Tf ? input.PlateSteelGrade : input.MainSteelGrade;
            BoltCapacityInfo capCol = ComputeSingleBoltCapacity(input, bolt, bearingGradeCol, sumTBearingCol, 1, gammaRE);

            double nvCol = gamma0 * shearAbs / colBoltCount;

            // 柱翼缘侧螺栓受拉：来自梁轴向拉力与输入附加弯矩（中和轴取最底排螺栓中心）
            double sumHi2Col = 0.0;
            double hMaxCol = 0.0;
            for (int r = 0; r < rows; r++)
            {
                double hi = r * pitch;
                if (hi > 0.0)
                {
                    sumHi2Col += 2.0 * hi * hi;
                    if (hi > hMaxCol) hMaxCol = hi;
                }
            }
            if (sumHi2Col < 1e-6)
            {
                hMaxCol = Math.Max(1.0, pitch);
                sumHi2Col = 2.0 * hMaxCol * hMaxCol;
            }
            double ntColRaw = Math.Max(0.0, axialKn) / colBoltCount + (momentAbs * 1e3 * hMaxCol / sumHi2Col);
            double ntCol = gamma0 * ntColRaw;

            double combColRatio;
            string combColClause;
            string combColFormula;
            string combColSub;

            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                double denom = capCol.PreloadKn - 1.25 * ntCol;
                double nvReduced = denom > 1e-6
                    ? 0.9 * capCol.K1 * capCol.K2 * 1.0 * capCol.Mu * denom / gammaRE
                    : 0.0;
                double shearPart = SafeDiv(nvCol, nvReduced);
                double tensionPart = SafeDiv(ntCol, capCol.TensionCapacityKn);
                combColRatio = Math.Max(shearPart, tensionPart);
                combColClause = "GB 50017-2017 11.4.2-6";
                combColFormula = "Nv / [0.9·k1·k2·nf·μ·(P - 1.25·Nt)/γRE] ≤ 1.0 且 Nt ≤ 0.8P/γRE";
                combColSub = string.Format(CultureInfo.InvariantCulture,
                    "nc={0}(nf=1), Nv={1:F2}kN, Nt={2:F2}kN, P={3:F1}kN, Nv,red={4:F2}kN → max({5:F3}, {6:F3})={7:F3}",
                    colBoltCount, nvCol, ntCol, capCol.PreloadKn, nvReduced, shearPart, tensionPart, combColRatio);
            }
            else
            {
                double rv = SafeDiv(nvCol, capCol.ShearCapacityKn);
                double rt = SafeDiv(ntCol, capCol.TensionCapacityKn);
                combColRatio = Math.Sqrt(rv * rv + rt * rt);
                combColClause = "GB 50017-2017 11.4.3-4";
                combColFormula = "√[(Nv/Nvb)² + (Nt/Ntb)²] ≤ 1.0";
                combColSub = string.Format(CultureInfo.InvariantCulture,
                    "nc={0}(nf=1), Nv={1:F2}kN (Nvb={2:F2}kN), Nt={3:F2}kN (Ntb={4:F2}kN) → 联合比={5:F3}",
                    colBoltCount, nvCol, capCol.ShearCapacityKn, ntCol, capCol.TensionCapacityKn, combColRatio);
            }

            result.Steps.Add(CreateStep(
                "DA-03",
                "螺栓连接",
                "柱翼缘侧螺栓群抗剪与拉剪联合作用验算",
                combColClause,
                combColFormula,
                combColSub,
                combColRatio,
                1.0,
                "-",
                string.Format(CultureInfo.InvariantCulture, "柱翼缘侧双列共 {0} 套螺栓（Σt={1:F1}mm）", colBoltCount, sumTBearingCol)));

            // --- DA-04: 双角钢净截面抗剪强度验算 ---
            double anvAngle = Math.Max(1.0, 2.0 * (angleLen - rows * d0) * ta);
            double vCapAngleNet = anvAngle * angleSteel.Fv / 1000.0 / gammaRE;
            double vDemand = gamma0 * shearAbs;

            result.Steps.Add(CreateStep(
                "DA-04",
                "角钢强度",
                "双角钢净截面抗剪强度验算",
                "GB 50017-2017 6.1.2 / 11.4.2",
                "Vd = γ0·V ≤ Anv·fv / γRE = 2·(La - rows·d0)·ta·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "La={0:F1}mm, rows={1}, d0={2:F1}mm, ta={3:F1}mm → Anv={4:F0}mm², fv={5:F0}MPa → Vu={6:F2}kN",
                    angleLen, rows, d0, ta, anvAngle, angleSteel.Fv, vCapAngleNet),
                vDemand,
                vCapAngleNet,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "双角钢 2L{0:F0}×{1:F0}，长度 {2:F0}mm", legMm, ta, angleLen)));

            // --- DA-05: 双角钢块剪（撕裂）破坏验算 ---
            double lnvBlock = Math.Max(1.0, angleLen - endDist - (rows - 0.5) * d0);
            double lntBlock = Math.Max(1.0, edgeDist + (colsWeb - 1) * gaugeWeb - (colsWeb - 0.5) * d0);
            double anvBlock = 2.0 * lnvBlock * ta;
            double antBlock = 2.0 * lntBlock * ta;
            // 按 GB 50017 / 16G519 块剪承载力设计值：净受剪面抗剪 + 净受拉面抗拉，并复核极限抗拉强度折算值
            double vBlockDesign = (anvBlock * angleSteel.Fv + antBlock * angleSteel.F) / 1000.0 / gammaRE;
            double vBlockUlt = (0.6 * anvBlock * angleSteel.Fu + antBlock * angleSteel.Fu) / 1.25 / 1000.0 / gammaRE;
            double vBlockCap = Math.Min(vBlockDesign, vBlockUlt);

            result.Steps.Add(CreateStep(
                "DA-05",
                "角钢强度",
                "双角钢梁腹板侧块剪撕裂破坏验算",
                "GB 50017-2017 11.4.5 / 16G519",
                "Vd ≤ Vbs = min(Anv,b·fv + Ant,b·f, (0.6Anv,b + Ant,b)·fu/1.25) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lnv={0:F1}mm, Lnt={1:F1}mm, Anv,b={2:F0}mm², Ant,b={3:F0}mm² → Vbs={4:F2}kN",
                    lnvBlock, lntBlock, anvBlock, antBlock, vBlockCap),
                vDemand,
                vBlockCap,
                "kN",
                "校核角钢沿最内列螺栓剪切面与底部受拉面联合撕裂破坏"));

            // --- DA-06: 梁腹板净截面抗剪强度验算 ---
            double anvBeamWeb = Math.Max(1.0, (beam.H - 2.0 * beam.Tf - rows * d0) * beam.Tw);
            double vCapBeamWeb = anvBeamWeb * beamSteel.Fv / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "DA-06",
                "构件复核",
                "次梁腹板净截面抗剪强度验算",
                "GB 50017-2017 6.1.2",
                "Vd ≤ (h0 - rows·d0)·tw·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "h0={0:F1}mm, tw={1:F1}mm, Anv,w={2:F0}mm², fv={3:F0}MPa → Vu,w={4:F2}kN",
                    beam.H - 2.0 * beam.Tf, beam.Tw, anvBeamWeb, beamSteel.Fv, vCapBeamWeb),
                vDemand,
                vCapBeamWeb,
                "kN",
                "复核梁腹板开孔削弱后的抗剪承载力"));

            // --- 零件与螺栓清单 ---
            // 将等边角钢按展开宽度 (2*legMm - ta) 生成加工零件与两肢螺栓孔
            double unfoldedWidth = 2.0 * legMm - ta;
            var angleHoles = new List<BoltHole2D>();
            double startY = (angleLen - (rows - 1) * pitch) * 0.5;
            int holeIdx = 1;
            // 左半部：柱翼缘侧肢（1列）
            double colHoleX = Math.Max(edgeDist, legMm * 0.5);
            for (int r = 0; r < rows; r++)
            {
                angleHoles.Add(new BoltHole2D(Math.Round(colHoleX, 1), Math.Round(startY + r * pitch, 1), d0, "C" + (r + 1)));
            }
            // 右半部：梁腹板侧肢（colsWeb 列）
            for (int r = 0; r < rows; r++)
            {
                double y = startY + r * pitch;
                for (int c = 0; c < colsWeb; c++)
                {
                    double x = legMm + Math.Max(edgeDist, legMm * 0.45) + c * gaugeWeb;
                    if (x > unfoldedWidth - edgeDist * 0.5) x = unfoldedWidth - edgeDist * 0.8;
                    angleHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), d0, "W" + holeIdx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart(
                "L-1",
                string.Format(CultureInfo.InvariantCulture, "连接双角钢 L{0:F0}×{1:F0}（展开详图）", legMm, ta),
                input.PlateSteelGrade,
                ta,
                unfoldedWidth,
                angleLen,
                2,
                angleHoles));

            double gripWeb = beam.Tw + 2.0 * ta;
            double gripCol = col.Tf + ta;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripWeb, webBoltCount));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripCol, colBoltCount));
        }

        // =========================================================================
        // 2. 钢柱现场高强螺栓拼接 (ColumnSpliceBolted)
        // =========================================================================
        private static void CalculateColumnSpliceBolted(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile lowerCol = EnsureSection(input.MainSection, 400, 400, 14, 22);
            SectionProfile upperCol = EnsureSection(input.SecondarySection, 400, 400, 12, 20);

            double fillerT = Math.Max(
                Math.Max(0.0, input.ColumnSpliceFillerThicknessMm),
                Math.Max(0.0, (lowerCol.H - upperCol.H) * 0.5));

            double fpOutT = Math.Max(8.0, input.FlangeSplicePlateThicknessMm > 0.0 ? input.FlangeSplicePlateThicknessMm : Math.Ceiling(upperCol.Tf * 0.65 / 2.0) * 2.0);
            double fpInT = Math.Max(8.0, Math.Ceiling(fpOutT * 0.70 / 2.0) * 2.0);
            double wpT = Math.Max(8.0, input.PlateThicknessMm > 0.0 ? Math.Min(input.PlateThicknessMm, 26.0) : Math.Ceiling(upperCol.Tw * 0.65 / 2.0) * 2.0);

            SteelStrengthValues upperSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, upperCol.Tf);
            SteelStrengthValues fpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, fpOutT);
            SteelStrengthValues wpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, wpT);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int flangeRowsPerSide = Math.Max(2, input.FlangeBoltRowsPerSide);
            int flangeCols = Math.Max(2, input.FlangeBoltColumns);
            int flangeBoltsPerSide = flangeRowsPerSide * flangeCols;

            int webRows = Math.Max(2, input.BoltRows);
            int webColsPerSide = Math.Max(1, input.BoltColumns);
            int webBoltsPerSide = webRows * webColsPerSide;

            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 80.0);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 100.0);
            double endDist = Math.Max(d0 * 1.5, input.EndDistanceMm > 0.0 ? input.EndDistanceMm : 45.0);
            double edgeDist = Math.Max(d0 * 1.5, input.EdgeDistanceMm > 0.0 ? input.EdgeDistanceMm : 45.0);
            double spliceGap = Math.Max(0.0, Math.Min(input.EndClearanceMm, 10.0));

            double fpWidth = Math.Max(
                (flangeCols - 1) * gauge + 2.0 * edgeDist,
                input.FlangeSplicePlateWidthMm > 0.0 ? Math.Min(input.FlangeSplicePlateWidthMm, upperCol.B) : upperCol.B - 20.0);
            double fpMinLen = 2.0 * ((flangeRowsPerSide - 1) * pitch + 2.0 * endDist) + spliceGap;
            double fpLength = Math.Max(fpMinLen, input.FlangeSplicePlateLengthMm);

            double wpMaxH = Math.Max(160.0, upperCol.H - 2.0 * upperCol.Tf - 30.0);
            double wpMinH = (webRows - 1) * pitch + 2.0 * endDist;
            double wpHeight = Math.Max(wpMinH, Math.Min(wpMaxH, input.PlateHeightMm > 0.0 ? input.PlateHeightMm : wpMaxH));
            double wpWidth = 2.0 * ((webColsPerSide - 1) * gauge + 2.0 * endDist) + spliceGap;

            // --- 上柱截面特性与内力按面积/惯性矩分配（GB 50017-2017 第 12.2.5 条） ---
            double h0Upper = Math.Max(1.0, upperCol.H - 2.0 * upperCol.Tf);
            double aFlangeTotal = 2.0 * upperCol.B * upperCol.Tf;
            double aWeb = h0Upper * upperCol.Tw;
            double aTotal = aFlangeTotal + aWeb;

            double yFlange = (upperCol.H - upperCol.Tf) * 0.5;
            double iFlange = 2.0 * (upperCol.B * Math.Pow(upperCol.Tf, 3) / 12.0 + upperCol.B * upperCol.Tf * yFlange * yFlange);
            double iWeb = upperCol.Tw * Math.Pow(h0Upper, 3) / 12.0;
            double iTotal = Math.Max(1.0, iFlange + iWeb);

            // 柱端铣平顶紧受压传力比例：无填板且受压时，接触面直接传压不超过 50%，螺栓至少承担 50%；受拉或有填板时 100% 由螺栓传递
            bool isCompression = input.AxialKn < -1e-6;
            bool canDirectBearing = isCompression && fillerT <= 1e-6 && spliceGap <= 2.0;
            double boltAxialShare = canDirectBearing ? 0.50 : 1.00;

            double nFlangeEachAxial = Math.Abs(input.AxialKn) * (aFlangeTotal / aTotal) * 0.5 * boltAxialShare;
            double mFlangeTotal = Math.Abs(input.MomentKnM) * (iFlange / iTotal);
            double nFlangeFromM = mFlangeTotal * 1e3 / Math.Max(1.0, upperCol.H - upperCol.Tf);
            double nFlangeDesign = gamma0 * (nFlangeEachAxial + nFlangeFromM);

            double nWebAxial = Math.Abs(input.AxialKn) * (aWeb / aTotal) * boltAxialShare;
            double mWebDesign = Math.Abs(input.MomentKnM) * (iWeb / iTotal);
            double shearAbs = Math.Abs(input.ShearKn);

            // --- CS-01: 翼缘拼接板双面高强螺栓群验算（含变截面填板折减系数） ---
            double fillerReduction = 1.0;
            if (fillerT > 0.0 && fillerT <= 6.0)
                fillerReduction = 0.90;
            else if (fillerT > 6.0)
                fillerReduction = Math.Max(0.75, 1.0 - 0.015 * (fillerT - 3.0));

            double sumTFlange = Math.Min(upperCol.Tf, fpOutT + fpInT);
            BoltCapacityInfo capFlange = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, sumTFlange, 2, gammaRE);
            double nFlangeBoltCap = flangeBoltsPerSide * capFlange.ShearCapacityKn * fillerReduction;

            result.Steps.Add(CreateStep(
                "CS-01",
                "翼缘拼接",
                "柱翼缘双面拼接高强螺栓群承载力验算（含填板折减）",
                "GB 50017-2017 12.2.5 / 11.4.2 / JGJ 82-2011",
                "Nf = γ0·(αc·|N|·Af/(2A) + M·If/(Ix·(H-tf))) ≤ n_side·Nvb·βfill / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "αc={0:F2}, Af/A={1:F3}, If/Ix={2:F3}, Nf={3:F2}kN; n_side={4}(nf=2), Nvb/γRE={5:F2}kN, t_fill={6:F1}mm(βfill={7:F2}) → Ncap={8:F2}kN",
                    boltAxialShare, aFlangeTotal / aTotal, iFlange / iTotal, nFlangeDesign, flangeBoltsPerSide, capFlange.ShearCapacityKn, fillerT, fillerReduction, nFlangeBoltCap),
                nFlangeDesign,
                nFlangeBoltCap,
                "kN",
                canDirectBearing
                    ? "柱端铣平顶紧受压，螺栓按不少于 50% 轴压力 + 全部分配弯矩验算"
                    : (fillerT > 0.0 ? string.Format(CultureInfo.InvariantCulture, "存在 {0:F1}mm 变截面填板，已计入折减系数 βfill={1:F2}", fillerT, fillerReduction) : "受拉或非顶紧拼接，轴力 100% 由螺栓传递")));

            // --- CS-02: 翼缘双面拼接板净截面拉压强度验算 ---
            double inPlateNetWidth = Math.Max(40.0, fpWidth - upperCol.Tw - 24.0);
            double anFlangePlates = Math.Max(1.0, (fpWidth - flangeCols * d0) * fpOutT + Math.Max(0.0, inPlateNetWidth - flangeCols * d0) * fpInT);
            double nFlangePlateCap = anFlangePlates * fpSteel.F / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "CS-02",
                "翼缘拼接",
                "翼缘内外双面拼接板净截面拉压强度验算",
                "GB 50017-2017 6.1.1 / 12.2.5",
                "Nf ≤ An,fp·f / γRE = [(bfp - cf·d0)·tout + (bfp,in - cf·d0)·tin]·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "tout={0:F1}mm, tin={1:F1}mm, An,fp={2:F0}mm², f={3:F0}MPa → Nu,fp={4:F2}kN",
                    fpOutT, fpInT, anFlangePlates, fpSteel.F, nFlangePlateCap),
                nFlangeDesign,
                nFlangePlateCap,
                "kN",
                "外侧 1 块盖板 + 内侧 2 块分置腹板两侧盖板联合受力"));

            // --- CS-03: 腹板拼接板双剪面群栓（剪力 + 分配轴力 + 分配弯矩 + 偏心弯矩）验算 ---
            double ew = spliceGap * 0.5 + endDist + 0.5 * (webColsPerSide - 1) * gauge;
            double mWebTotalKnMm = mWebDesign * 1e3 + shearAbs * ew;

            double sumR2Web = 0.0;
            double maxXW = 0.5 * (webColsPerSide - 1) * gauge;
            double maxYW = 0.5 * (webRows - 1) * pitch;
            for (int r = 0; r < webRows; r++)
            {
                double yi = -maxYW + r * pitch;
                for (int c = 0; c < webColsPerSide; c++)
                {
                    double xi = -maxXW + c * gauge;
                    sumR2Web += xi * xi + yi * yi;
                }
            }
            if (sumR2Web < 1e-6) sumR2Web = 1.0;

            double vxWeb = shearAbs / webBoltsPerSide + mWebTotalKnMm * maxYW / sumR2Web;
            double vyWeb = nWebAxial / webBoltsPerSide + mWebTotalKnMm * maxXW / sumR2Web;
            double nvWebMax = gamma0 * Math.Sqrt(vxWeb * vxWeb + vyWeb * vyWeb);

            double sumTWeb = Math.Min(upperCol.Tw, 2.0 * wpT);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, sumTWeb, 2, gammaRE);

            result.Steps.Add(CreateStep(
                "CS-03",
                "腹板拼接",
                "柱腹板双面拼接高强螺栓群联合受力验算",
                capWeb.ShearClause,
                "Nv,max = γ0·√[(V/nw + Mw,tot·ymax/Σr²)² + (Nw/nw + Mw,tot·xmax/Σr²)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "nw={0}(nf=2), ew={1:F1}mm, Mw,tot={2:F2}kN·m, Nw={3:F1}kN → Nv,max={4:F2}kN; Nvb/γRE={5:F2}kN",
                    webBoltsPerSide, ew, mWebTotalKnMm / 1000.0, nWebAxial, nvWebMax, capWeb.ShearCapacityKn),
                nvWebMax,
                capWeb.ShearCapacityKn,
                "kN",
                "已综合计入柱腹板分配轴力、分配弯矩及剪力偏心弯矩 V·ew"));

            // --- CS-04: 腹板双面拼接板净截面弯剪折算强度验算 ---
            double anWebPlates = Math.Max(1.0, 2.0 * (wpHeight - webRows * d0) * wpT);
            double wnWebPlates = Math.Max(1.0, 2.0 * wpT * (Math.Pow(wpHeight, 2) / 6.0) * (1.0 - Math.Min(0.45, webRows * d0 / Math.Max(1.0, wpHeight))));
            double sigmaWp = gamma0 * (mWebDesign * 1e6 / wnWebPlates + nWebAxial * 1e3 / anWebPlates);
            double tauWp = gamma0 * shearAbs * 1e3 / anWebPlates;
            double vmStressWp = Math.Sqrt(sigmaWp * sigmaWp + 3.0 * tauWp * tauWp);
            double allowStressWp = 1.1 * wpSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "CS-04",
                "腹板拼接",
                "腹板双面拼接板净截面弯剪拉压折算应力验算",
                "GB 50017-2017 6.1.4 / 12.2.5",
                "σeq = √(σ² + 3τ²) ≤ 1.1·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "2×PL{0:F0}×{1:F0}, An={2:F0}mm², Wn={3:F0}mm³, σ={4:F1}MPa, τ={5:F1}MPa → σeq={6:F1}MPa ≤ {7:F1}MPa",
                    wpT, wpHeight, anWebPlates, wnWebPlates, sigmaWp, tauWp, vmStressWp, allowStressWp),
                vmStressWp,
                allowStressWp,
                "MPa",
                "按第四强度理论复核腹板拼接板净截面折算应力"));

            // --- CS-05: 柱拼接节点等强 / 最小承载力储备复核 ---
            double upperFlangeHalfCap = upperCol.B * upperCol.Tf * upperSteel.F / 1000.0;
            double requiredMinFlangeCap = input.SeismicIntensity >= 6 ? upperFlangeHalfCap * 0.65 : upperFlangeHalfCap * 0.50;
            double providedFlangeCap = Math.Min(nFlangeBoltCap, nFlangePlateCap);

            result.Steps.Add(CreateStep(
                "CS-05",
                "构造与等强",
                "柱翼缘拼接承载力与上柱翼缘承载力比例复核",
                "GB 50017-2017 12.2.5 / JGJ 99-2015 8.5.1",
                "min(Nbolt, Nplate) ≥ αmin·Af1·f（非抗震 αmin=0.50，抗震 αmin=0.65）",
                string.Format(CultureInfo.InvariantCulture,
                    "上柱单翼缘承载力={0:F1}kN, 要求下限={1:F1}kN, 拼接提供承载力={2:F1}kN",
                    upperFlangeHalfCap, requiredMinFlangeCap, providedFlangeCap),
                requiredMinFlangeCap,
                providedFlangeCap,
                "kN",
                input.SeismicIntensity >= 6 ? "抗震设防区要求钢柱拼接具备较高承载力储备" : "满足 GB 50017 拼接节点承载力不小于被连接截面承载力 50% 要求"));

            // --- 零件与螺栓清单 ---
            var fpHoles = BuildSymmetricSpliceHoles(fpWidth, fpLength, flangeRowsPerSide, flangeCols, pitch, gauge, spliceGap, endDist, d0, verticalSplice: true);
            result.PlateParts.Add(CreateRectPlatePart("PL-FO", "柱翼缘外侧拼接板", input.PlateSteelGrade, fpOutT, fpWidth, fpLength, 2, fpHoles));

            double innerEachW = Math.Max(50.0, (fpWidth - upperCol.Tw - 24.0) * 0.5);
            int innerCols = Math.Max(1, flangeCols / 2);
            var fpInHoles = BuildSymmetricSpliceHoles(innerEachW, fpLength, flangeRowsPerSide, innerCols, pitch, gauge * 0.5, spliceGap, endDist, d0, verticalSplice: true);
            result.PlateParts.Add(CreateRectPlatePart("PL-FI", "柱翼缘内侧拼接板", input.PlateSteelGrade, fpInT, innerEachW, fpLength, 4, fpInHoles));

            var wpHoles = BuildSymmetricSpliceHoles(wpWidth, wpHeight, webRows, webColsPerSide, pitch, gauge, spliceGap, endDist, d0, verticalSplice: false);
            result.PlateParts.Add(CreateRectPlatePart("PL-W", "柱腹板双面拼接板", input.PlateSteelGrade, wpT, wpWidth, wpHeight, 2, wpHoles));

            if (fillerT > 0.0)
            {
                double fillerLen = fpLength * 0.5 - spliceGap * 0.5;
                var fillHoles = BuildGridHoles(fpWidth, fillerLen, flangeRowsPerSide, flangeCols, pitch, gauge, d0, "F");
                result.PlateParts.Add(CreateRectPlatePart("PL-FILL", "柱变截面翼缘填板", input.PlateSteelGrade, fillerT, fpWidth, fillerLen, 2, fillHoles));
            }

            double gripFlange = upperCol.Tf + fpOutT + fpInT + fillerT;
            double gripWeb = upperCol.Tw + 2.0 * wpT;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripFlange, 2 * 2 * flangeBoltsPerSide));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripWeb, 2 * webBoltsPerSide));
        }

        // =========================================================================
        // 3. 门式刚架屋脊双坡外伸端板拼接 (PortalFrameRidgeEndPlate)
        // =========================================================================
        private static void CalculatePortalFrameRidgeEndPlate(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile rafter = EnsureSection(input.SecondarySection ?? input.MainSection, 500, 200, 8, 12);
            double slope = input.RoofSlopeRatio > 0.0 ? input.RoofSlopeRatio : 0.10;
            double alphaRad = Math.Atan(slope);
            double cosA = Math.Cos(alphaRad);
            double sinA = Math.Sin(alphaRad);

            // 斜梁在竖直端板面上的投影截面尺寸
            double hv = rafter.H / cosA;
            double tfv = rafter.Tf / cosA;

            double tp = Math.Max(8.0, input.PlateThicknessMm > 0.0 ? input.PlateThicknessMm : 20.0);
            double bp = Math.Max(rafter.B + 20.0, input.PlateWidthMm);
            double extTop = Math.Max(0.0, input.EndPlateTopExtensionMm);
            double extBot = Math.Max(60.0, input.EndPlateBottomExtensionMm > 0.0 ? input.EndPlateBottomExtensionMm : 80.0);
            double hp = Math.Max(hv + extTop + extBot, input.PlateHeightMm);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, rafter.Tf, input.WeldQualityGrade);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int totalBolts = rows * cols;
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 110.0, bp - 2.0 * Math.Max(30.0, input.EdgeDistanceMm)));

            // --- 屋面坡度内力换算至竖直拼接端板面 ---
            // 斜梁截面内力 (M, V, N) 投影至竖直端板：法向轴力 Nn（正为拉），切向剪力 Vt
            double nnKn = input.AxialKn * cosA + Math.Abs(input.ShearKn) * sinA;
            double vtKn = Math.Abs(input.ShearKn * cosA - input.AxialKn * sinA);
            double momentAbs = Math.Abs(input.MomentKnM);

            // 构建端板各排螺栓 Y 坐标（屋脊节点下翼缘通常受拉，以端板顶边/上翼缘侧受压翼缘中心为中和轴）
            List<double> rowYs = BuildEndPlateBoltRowYs(hp, hv, tfv, extTop, extBot, rows, input.BoltPitchMm, input.EndDistanceMm, true);

            // 中和轴取受压翼缘中心（此处取上翼缘中心 yComp = hp - extTop - tfv*0.5，向下量测力臂 hi）
            double yComp = hp - extTop - tfv * 0.5;
            double sumColsHi2 = 0.0;
            double hMax = 0.0;
            foreach (double y in rowYs)
            {
                double hi = yComp - y;
                if (hi > 0.0)
                {
                    sumColsHi2 += cols * hi * hi;
                    if (hi > hMax) hMax = hi;
                }
            }
            if (sumColsHi2 < 1e-6)
            {
                hMax = Math.Max(1.0, hv - tfv);
                sumColsHi2 = cols * hMax * hMax;
            }

            double nt1 = Math.Max(0.0, gamma0 * (momentAbs * 1e3 * hMax / sumColsHi2 + nnKn / totalBolts));
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);

            // --- PR-01: 坡度内力换算与最不利受拉螺栓拉力验算 ---
            result.Steps.Add(CreateStep(
                "PR-01",
                "螺栓连接",
                "屋脊双坡内力换算与最不利高强螺栓抗拉验算",
                "GB 51022-2015 10.2.10-1",
                "Nn = N·cosα + |V|·sinα; Nt1 = γ0·(M·h1/Σ(nc·hi²) + Nn/n) ≤ 0.8P/γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "坡度 i={0:F3}(α={1:F2}°), Hv={2:F1}mm, Nn={3:F1}kN, Vt={4:F1}kN, h1={5:F1}mm, Σ(nc·hi²)={6:F0}mm² → Nt1={7:F2}kN; Ntb/γRE={8:F2}kN",
                    slope, alphaRad * 180.0 / Math.PI, hv, nnKn, vtKn, hMax, sumColsHi2, nt1, cap.TensionCapacityKn),
                nt1,
                cap.TensionCapacityKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "按 GB 51022-2015 第 10.2.10 条以受压翼缘中心为中和轴计算，端板螺栓共 {0} 套", totalBolts)));

            // --- PR-02: 高强螺栓抗剪与拉剪联合作用验算 ---
            double nv = gamma0 * vtKn / totalBolts;
            double combRatio;
            string combClause;
            string combFormula;
            string combSub;
            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                double denom = cap.PreloadKn - 1.25 * nt1;
                double nvRed = denom > 1e-6 ? 0.9 * cap.K1 * cap.K2 * 1.0 * cap.Mu * denom / gammaRE : 0.0;
                double rv = SafeDiv(nv, nvRed);
                double rt = SafeDiv(nt1, cap.TensionCapacityKn);
                combRatio = Math.Max(rv, rt);
                combClause = "GB 51022-2015 10.2.10 / GB 50017 11.4.2-6";
                combFormula = "Nv / [0.9·k1·k2·μ·(P - 1.25·Nt1)/γRE] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "Nv={0:F2}kN, Nt1={1:F2}kN, P={2:F1}kN, Nv,red={3:F2}kN → 联合比={4:F3}",
                    nv, nt1, cap.PreloadKn, nvRed, combRatio);
            }
            else
            {
                double rv = SafeDiv(nv, cap.ShearCapacityKn);
                double rt = SafeDiv(nt1, cap.TensionCapacityKn);
                combRatio = Math.Sqrt(rv * rv + rt * rt);
                combClause = "GB 50017-2017 11.4.3-4";
                combFormula = "√[(Nv/Nvb)² + (Nt1/Ntb)²] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "Nv={0:F2}kN (Nvb={1:F2}kN), Nt1={2:F2}kN (Ntb={3:F2}kN) → 联合比={4:F3}",
                    nv, cap.ShearCapacityKn, nt1, cap.TensionCapacityKn, combRatio);
            }

            result.Steps.Add(CreateStep(
                "PR-02",
                "螺栓连接",
                "屋脊端板高强螺栓拉剪联合作用验算",
                combClause,
                combFormula,
                combSub,
                combRatio,
                1.0,
                "-",
                "计入屋面坡度分解后的端板切向剪力 Vt 与最不利螺栓拉力 Nt1"));

            // --- PR-03: 外伸端板厚度抗弯验算（GB 51022-2015 第 10.2.11 条） ---
            double ef = Math.Max(30.0, Math.Min(extBot * 0.5, 55.0)); // 螺栓中心至受拉翼缘外表面距离
            double ew = Math.Max(25.0, (gauge - rafter.Tw) * 0.5);     // 螺栓中心至腹板表面距离
            double e1 = Math.Max(25.0, (bp - gauge) * 0.5);
            double be = Math.Min(bp * 0.5, ew + e1);
            // GB 51022-2015 第 10.2.11 条端板弯矩计算：有外伸加劲肋时三边支承折减系数 0.75
            double stiffenerFactor = input.HasEndPlateStiffener ? 0.75 : 1.0;
            double mEpNmm = stiffenerFactor * (ef * ew / Math.Max(1.0, ef + ew)) * nt1 * 1000.0;
            double tReq = Math.Sqrt(6.0 * mEpNmm / Math.Max(1.0, be * plateSteel.F / gammaRE));

            result.Steps.Add(CreateStep(
                "PR-03",
                "端板抗弯",
                "屋脊外伸端板厚度抗弯承载力验算",
                "GB 51022-2015 10.2.11",
                "t_req = √[6·βs·ef·ew·Nt1 / ((ef + ew)·be·f/γRE)] ≤ tp",
                string.Format(CultureInfo.InvariantCulture,
                    "ef={0:F1}mm, ew={1:F1}mm, be={2:F1}mm, βs={3:F2}, Nt1={4:F2}kN, f={5:F0}MPa → t_req={6:F2}mm ≤ tp={7:F1}mm",
                    ef, ew, be, stiffenerFactor, nt1, plateSteel.F, tReq, tp),
                tReq,
                tp,
                "mm",
                input.HasEndPlateStiffener ? "已设置外伸端板加劲肋（三边支承折减 βs=0.75）" : "未设置外伸端板加劲肋（按悬臂/两边支承计算）"));

            // --- PR-04: 屋面斜梁翼缘与端板焊缝验算 ---
            double aFlange = rafter.B * rafter.Tf;
            double aTotal = 2.0 * aFlange + (rafter.H - 2.0 * rafter.Tf) * rafter.Tw;
            double nFlangeForce = gamma0 * (momentAbs * 1e3 / Math.Max(1.0, hv - tfv) + Math.Abs(nnKn) * aFlange / Math.Max(1.0, aTotal));

            if (input.IsFlangeFullPenetrationWeld)
            {
                double weldArea = rafter.B * tfv;
                double sigmaW = nFlangeForce * 1e3 / Math.Max(1.0, weldArea);
                double allowW = ftw / gammaRE;
                result.Steps.Add(CreateStep(
                    "PR-04",
                    "焊缝连接",
                    "屋面斜梁翼缘与端板全熔透对接焊缝验算",
                    "GB 51022-2015 10.2.12 / GB 50017 11.2.1",
                    "σw = Nf / (B·tf/cosα) ≤ ftw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, Aw={1:F0}mm² → σw={2:F1}MPa ≤ ftw/γRE={3:F1}MPa",
                        nFlangeForce, weldArea, sigmaW, allowW),
                    sigmaW,
                    allowW,
                    "MPa",
                    "屋面梁翼缘与端板采用全熔透坡口对接焊缝"));
            }
            else
            {
                double hf = Math.Max(6.0, input.FlangeFilletLegMm);
                double lw = Math.Max(1.0, 2.0 * rafter.B - rafter.Tw);
                double sigmaF = nFlangeForce * 1e3 / (0.7 * hf * lw);
                double allowF = BetaFTransverse * ffw / gammaRE;
                result.Steps.Add(CreateStep(
                    "PR-04",
                    "焊缝连接",
                    "屋面斜梁翼缘与端板双面角焊缝验算",
                    "GB 50017-2017 11.2.2",
                    "σf = Nf / (0.7·hf·lw) ≤ βf·ffw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, hf={1:F1}mm, lw={2:F1}mm → σf={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeForce, hf, lw, sigmaF, allowF),
                    sigmaF,
                    allowF,
                    "MPa",
                    "双面围焊正面角焊缝，βf=1.22"));
            }

            // --- PR-05: 屋面斜梁腹板与端板角焊缝验算 ---
            double hfWeb = Math.Max(5.0, input.WebFilletLegMm);
            double lwWeb = Math.Max(1.0, 2.0 * (hv - 2.0 * tfv - 20.0));
            double tauWebWeld = gamma0 * vtKn * 1e3 / (0.7 * hfWeb * lwWeb);
            double allowWebWeld = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "PR-05",
                "焊缝连接",
                "屋面斜梁腹板与端板双面角焊缝抗剪验算",
                "GB 50017-2017 11.2.2 / GB 51022-2015 10.2.12",
                "τf = γ0·Vt / (0.7·hf,w·lw,w) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vt={0:F2}kN, hf,w={1:F1}mm, lw,w={2:F1}mm → τf={3:F1}MPa ≤ ffw/γRE={4:F1}MPa",
                    vtKn, hfWeb, lwWeb, tauWebWeld, allowWebWeld),
                tauWebWeld,
                allowWebWeld,
                "MPa",
                "按竖直投影腹板有效高度计算双面角焊缝长度"));

            // --- 零件与螺栓清单 ---
            var epHoles = new List<BoltHole2D>();
            int idx = 1;
            double xLeft = (bp - gauge) * 0.5;
            double xRight = (bp + gauge) * 0.5;
            foreach (double y in rowYs)
            {
                if (cols == 2)
                {
                    epHoles.Add(new BoltHole2D(Math.Round(xLeft, 1), Math.Round(y, 1), d0, "B" + idx++));
                    epHoles.Add(new BoltHole2D(Math.Round(xRight, 1), Math.Round(y, 1), d0, "B" + idx++));
                }
                else
                {
                    double stepX = gauge / Math.Max(1, cols - 1);
                    for (int c = 0; c < cols; c++)
                        epHoles.Add(new BoltHole2D(Math.Round(xLeft + c * stepX, 1), Math.Round(y, 1), d0, "B" + idx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart("PL-EP", "屋脊双坡外伸端板", input.PlateSteelGrade, tp, bp, hp, 2, epHoles));

            if (input.HasEndPlateStiffener)
            {
                double ts = Math.Max(8.0, input.EndPlateStiffenerThicknessMm);
                double stH = Math.Max(60.0, extBot);
                double stL = Math.Max(100.0, stH * 1.5);
                result.PlateParts.Add(CreateTrianglePlatePart("PL-ST", "屋脊端板外伸三角加劲肋", input.PlateSteelGrade, ts, stH, stL, 2));
            }

            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * tp, totalBolts));
        }

        // =========================================================================
        // 4. 钢柱悬臂牛腿深化节点 (CantileverCorbelBracket)
        // =========================================================================
        private static void CalculateCantileverCorbelBracket(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 400, 400, 14, 20);
            SectionProfile sec = EnsureSection(input.SecondarySection, 400, 200, 10, 14);

            double a = input.CorbelCantileverLengthMm > 0.0 ? input.CorbelCantileverLengthMm : 600.0;
            double hRoot = input.CorbelRootDepthMm > 0.0 ? input.CorbelRootDepthMm : Math.Max(350.0, sec.H);
            double hTip = input.CorbelTipDepthMm > 0.0 ? input.CorbelTipDepthMm : Math.Max(200.0, hRoot * 0.55);
            if (hTip > hRoot) hTip = hRoot;

            double bc = Math.Min(col.B, Math.Max(160.0, sec.B));
            double tfc = Math.Max(10.0, sec.Tf);
            double twc = Math.Max(8.0, sec.Tw);

            SteelStrengthValues corbelSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tfc);
            SteelStrengthValues colSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, col.Tw);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.PlateSteelGrade, tfc, input.WeldQualityGrade);

            double vAbs = Math.Abs(input.ShearKn);
            double nAbs = Math.Abs(input.AxialKn);
            double mRoot = Math.Abs(input.MomentKnM) + vAbs * a / 1000.0; // 悬臂引起的根部弯矩 M = V·a + M0

            double slopeAngleRad = Math.Atan((hRoot - hTip) / Math.Max(1.0, a));
            double cosTheta = Math.Cos(slopeAngleRad);

            // --- CB-01: 牛腿根部变截面抗弯强度验算 ---
            double h0Root = Math.Max(1.0, hRoot - 2.0 * tfc);
            double yFlangeRoot = (hRoot - tfc) * 0.5;
            double iRoot = 2.0 * (bc * Math.Pow(tfc, 3) / 12.0 + bc * tfc * yFlangeRoot * yFlangeRoot) + twc * Math.Pow(h0Root, 3) / 12.0;
            double wRoot = iRoot / (hRoot * 0.5);
            double aRoot = 2.0 * bc * tfc + h0Root * twc;

            double sigmaRoot = gamma0 * (mRoot * 1e6 / (Math.Max(1.0, wRoot) * cosTheta) + nAbs * 1e3 / Math.Max(1.0, aRoot));
            double allowBend = corbelSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-01",
                "牛腿强度",
                "悬臂牛腿根部变截面抗弯强度验算（M = V·a + M0）",
                "GB 50017-2017 6.1.1 / 16G519",
                "σ = γ0·(Mroot / (Wx,root·cosθ) + |N| / Aroot) ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "a={0:F0}mm, Mroot={1:F2}kN·m, hroot={2:F0}mm, Wx={3:F0}mm³, θ={4:F1}° → σ={5:F1}MPa ≤ {6:F1}MPa",
                    a, mRoot, hRoot, wRoot, slopeAngleRad * 180.0 / Math.PI, sigmaRoot, allowBend),
                sigmaRoot,
                allowBend,
                "MPa",
                "已计入下翼缘倾斜角 θ 引起的斜向压应力放大效应 1/cosθ"));

            // --- CB-02: 牛腿端部与根部腹板抗剪强度验算 ---
            double h0Tip = Math.Max(20.0, hTip - 2.0 * tfc);
            double avTip = h0Tip * twc;
            double tauTip = gamma0 * vAbs * 1e3 / avTip;
            double allowShear = corbelSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-02",
                "牛腿强度",
                "牛腿控制截面（端部）腹板抗剪强度验算",
                "GB 50017-2017 6.1.2",
                "τ = γ0·V / [(htip - 2·tfc)·twc] ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "V={0:F1}kN, h0,tip={1:F1}mm, twc={2:F1}mm, Av={3:F0}mm² → τ={4:F1}MPa ≤ fv/γRE={5:F1}MPa",
                    vAbs, h0Tip, twc, avTip, tauTip, allowShear),
                tauTip,
                allowShear,
                "MPa",
                "变截面牛腿端部腹板净高最小，为抗剪控制截面"));

            // --- CB-03: 牛腿翼缘与柱翼缘连接焊缝验算 ---
            double nFlangeCorbel = gamma0 * (mRoot * 1e3 / Math.Max(1.0, (hRoot - tfc) * cosTheta) + nAbs * 0.5);
            if (input.IsFlangeFullPenetrationWeld)
            {
                double sigmaW = nFlangeCorbel * 1e3 / Math.Max(1.0, bc * tfc);
                double allowW = ftw / gammaRE;
                result.Steps.Add(CreateStep(
                    "CB-03",
                    "焊缝连接",
                    "牛腿翼缘与柱翼缘全熔透坡口焊缝验算",
                    "GB 50017-2017 11.2.1 / GB 50661-2011",
                    "σw = Nf / (bc·tfc) ≤ ftw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, bc={1:F0}mm, tfc={2:F1}mm → σw={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeCorbel, bc, tfc, sigmaW, allowW),
                    sigmaW,
                    allowW,
                    "MPa",
                    "牛腿上下翼缘与柱翼缘采用全熔透对接焊缝"));
            }
            else
            {
                double hf = Math.Max(8.0, input.FlangeFilletLegMm);
                double lw = Math.Max(1.0, 2.0 * bc - twc);
                double sigmaF = nFlangeCorbel * 1e3 / (0.7 * hf * lw);
                double allowF = BetaFTransverse * ffw / gammaRE;
                result.Steps.Add(CreateStep(
                    "CB-03",
                    "焊缝连接",
                    "牛腿翼缘与柱翼缘双面角焊缝验算",
                    "GB 50017-2017 11.2.2",
                    "σf = Nf / (0.7·hf·lw) ≤ βf·ffw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, hf={1:F1}mm, lw={2:F1}mm → σf={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeCorbel, hf, lw, sigmaF, allowF),
                    sigmaF,
                    allowF,
                    "MPa",
                    "双面角焊缝正面受力 βf=1.22"));
            }

            // --- CB-04: 牛腿腹板与柱翼缘双面角焊缝验算 ---
            double hfWeb = Math.Max(6.0, input.WebFilletLegMm);
            double lwWeb = Math.Max(1.0, 2.0 * (h0Root - 20.0));
            double tauWebW = gamma0 * vAbs * 1e3 / (0.7 * hfWeb * lwWeb);
            double allowWebW = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-04",
                "焊缝连接",
                "牛腿腹板与柱翼缘双面角焊缝抗剪验算",
                "GB 50017-2017 11.2.2",
                "τf = γ0·V / (0.7·hf,w·lw,w) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "V={0:F1}kN, hf,w={1:F1}mm, lw,w={2:F1}mm → τf={3:F1}MPa ≤ {4:F1}MPa",
                    vAbs, hfWeb, lwWeb, tauWebW, allowWebW),
                tauWebW,
                allowWebW,
                "MPa",
                "牛腿腹板双面角焊缝承担全部竖向剪力"));

            // --- CB-05: 牛腿腹板局部稳定与端部支承加劲肋验算 ---
            double epsK = Math.Sqrt(235.0 / Math.Max(1.0, corbelSteel.Fy));
            double webSlenderness = h0Root / twc;
            double webSlendernessLimit = 80.0 * epsK;

            result.Steps.Add(CreateStep(
                "CB-05",
                "局部稳定",
                "牛腿腹板局部稳定高厚比验算",
                "GB 50017-2017 6.3.2",
                "h0,root / twc ≤ 80·εk = 80·√(235/fy)",
                string.Format(CultureInfo.InvariantCulture,
                    "h0,root={0:F1}mm, twc={1:F1}mm → h0/tw={2:F1} ≤ 80×{3:F3}={4:F1}",
                    h0Root, twc, webSlenderness, epsK, webSlendernessLimit),
                webSlenderness,
                webSlendernessLimit,
                "-",
                "校核牛腿腹板无纵向加劲肋时的局部屈曲限值"));

            double stiffT = Math.Max(10.0, input.EndPlateStiffenerThicknessMm);
            double stiffW = Math.Max(40.0, (bc - twc) * 0.5 - 5.0);
            double bearArea = 2.0 * stiffW * stiffT + 15.0 * twc * twc;
            double sigmaBear = gamma0 * vAbs * 1e3 / Math.Max(1.0, bearArea);
            double allowBear = corbelSteel.Fce / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-06",
                "加劲肋",
                "牛腿端部支承加劲肋端面承压验算",
                "GB 50017-2017 6.4.1 / 16G519",
                "σce = γ0·V / (2·bs·ts + 15·twc²) ≤ fce / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "bs={0:F1}mm, ts={1:F1}mm, Ace={2:F0}mm² → σce={3:F1}MPa ≤ fce/γRE={4:F1}MPa",
                    stiffW, stiffT, bearArea, sigmaBear, allowBear),
                sigmaBear,
                allowBear,
                "MPa",
                "牛腿集中荷载作用处设置双侧竖向支承加劲肋"));

            // --- CB-07: 钢柱节点域抗剪承载力验算 ---
            double vp = Math.Max(1.0, (col.H - col.Tf) * (hRoot - tfc) * col.Tw);
            double pzDemandMpa = gamma0 * mRoot * 1e6 / vp;
            double pzCapMpa = (4.0 / 3.0) * colSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-07",
                "节点域",
                "钢柱节点域抗剪承载力验算",
                "GB 50017-2017 12.3.3",
                "γ0·Mroot / Vp ≤ (4/3)·fv,col / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vp=(Hc-tfc)(hroot-tf)·twc={0:F0}mm³, Mroot={1:F2}kN·m → τpz={2:F1}MPa ≤ {3:F1}MPa",
                    vp, mRoot, pzDemandMpa, pzCapMpa),
                pzDemandMpa,
                pzCapMpa,
                "MPa",
                "超限时需在柱腹板节点域加焊补强板或加厚柱腹板"));

            // --- 零件与螺栓清单 ---
            var webPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(a, 1), Math.Round(h0Root - h0Tip, 1)),
                new Point2D(Math.Round(a, 1), Math.Round(h0Root, 1)),
                new Point2D(0.0, Math.Round(h0Root, 1))
            };
            result.PlateParts.Add(CreatePolygonPlatePart("PL-CW", "牛腿变截面梯形腹板", input.PlateSteelGrade, twc, a, h0Root, 1, webPoly, new List<BoltHole2D>()));

            // 上翼缘板（含支座安装孔）
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            int topRows = Math.Max(2, Math.Min(input.BoltRows, 4));
            int topCols = Math.Max(2, Math.Min(input.BoltColumns, 2));
            double topGauge = Math.Min(bc - 60.0, Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 110.0));
            var topFlangeHoles = new List<BoltHole2D>();
            int hIdx = 1;
            double xStart = Math.Max(a - 180.0, a * 0.55);
            double xStep = Math.Min(100.0, Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 75.0));
            for (int r = 0; r < topRows; r++)
            {
                double x = Math.Min(a - 40.0, xStart + r * xStep);
                topFlangeHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round((bc - topGauge) * 0.5, 1), bolt.HoleDiameterMm, "B" + hIdx++));
                topFlangeHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round((bc + topGauge) * 0.5, 1), bolt.HoleDiameterMm, "B" + hIdx++));
            }
            result.PlateParts.Add(CreateRectPlatePart("PL-CF1", "牛腿上翼缘板", input.PlateSteelGrade, tfc, a, bc, 1, topFlangeHoles));

            double botFlangeLen = Math.Sqrt(a * a + (hRoot - hTip) * (hRoot - hTip));
            result.PlateParts.Add(CreateRectPlatePart("PL-CF2", "牛腿斜下翼缘板", input.PlateSteelGrade, tfc, botFlangeLen, bc, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-CS", "牛腿端部支承加劲肋", input.PlateSteelGrade, stiffT, stiffW, h0Tip, 2, new List<BoltHole2D>()));

            if (input.HasColumnWebStiffener)
            {
                double colStiffT = Math.Max(tfc, input.ColumnStiffenerThicknessMm);
                double colStiffW = Math.Max(40.0, (col.B - col.Tw) * 0.5 - 5.0);
                double colStiffL = Math.Max(100.0, col.H - 2.0 * col.Tf);
                result.PlateParts.Add(CreateRectPlatePart("PL-CST", "柱腹板横向加劲肋", input.MainSteelGrade, colStiffT, colStiffW, colStiffL, 4, new List<BoltHole2D>()));
            }

            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tfc + Math.Max(12.0, sec.Tf), topRows * topCols));
        }

        // =========================================================================
        // 5. 圆管/方管直接相贯焊接 K/T/Y 型管节点 (TubularKTJointWelded)
        // =========================================================================
        private static void CalculateTubularKTJointWelded(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            bool isRhs = input.IsRectangularTubularJoint;
            SectionProfile chord = EnsureSection(input.MainSection, 325, 325, 12, 12);
            SectionProfile brace = EnsureSection(input.SecondarySection, 180, 180, 8, 8);

            double D = isRhs ? Math.Max(60.0, chord.B) : Math.Max(60.0, chord.H);
            double H0 = Math.Max(60.0, chord.H);
            double T = Math.Max(3.0, chord.Tw);

            double d = isRhs ? Math.Max(30.0, brace.B) : Math.Max(30.0, brace.H);
            double h1 = Math.Max(30.0, brace.H);
            double t = Math.Max(2.5, brace.Tw);

            double thetaDeg = input.IntersectionAngleDeg > 0.0 ? Math.Max(15.0, Math.Min(90.0, input.IntersectionAngleDeg)) : 60.0;
            double thetaRad = thetaDeg * Math.PI / 180.0;
            double sinTheta = Math.Sin(thetaRad);
            double cosTheta = Math.Cos(thetaRad);

            bool isKJoint = thetaDeg < 80.0 && input.TubularGapMm > 0.0;
            string jointShapeLabel = thetaDeg >= 80.0 ? "T 型" : (isKJoint ? "K 型间隙" : "Y 型");

            double beta = d / D;
            double gamma = D / (2.0 * T);
            double tau = t / T;
            double g = input.TubularGapMm;
            double gRatio = g / D;

            SteelStrengthValues chordSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, T);
            SteelStrengthValues braceSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, t);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, t, input.WeldQualityGrade);

            // 主管截面积与主管轴压应力比 np
            double aChord = isRhs ? 2.0 * (D + H0 - 2.0 * T) * T : Math.PI * (D - T) * T;
            double aBrace = isRhs ? 2.0 * (d + h1 - 2.0 * t) * t : Math.PI * (d - t) * t;

            double braceAxialDesign = gamma0 * Math.Abs(input.AxialKn > 1e-6 || input.AxialKn < -1e-6 ? input.AxialKn : input.ShearKn);
            bool isBraceTension = input.AxialKn > 1e-6;

            // 主管轴压估算：优先取 ShearKn（代表主管轴向压力或节点剪力）与支管水平投影分力的较大值
            double chordAxialEstKn = Math.Max(Math.Abs(input.ShearKn), Math.Abs(input.AxialKn) * cosTheta);
            double sigma0 = chordAxialEstKn * 1e3 / Math.Max(1.0, aChord);
            double np = Math.Min(0.85, sigma0 / Math.Max(1.0, chordSteel.F));

            double psiN;
            if (!isRhs)
            {
                // GB 50017-2017 第 13.2.2 条圆管主管受压影响系数 ψn
                psiN = Math.Max(0.40, Math.Min(1.0, 1.0 - 0.3 * np - 0.3 * np * np));
            }
            else
            {
                // GB 50017-2017 第 13.3.2 条方管主管受压影响系数 ψn
                psiN = Math.Max(0.40, Math.Min(1.0, 1.3 - 0.4 * np / Math.Max(0.2, beta)));
            }

            // --- TJ-01: 几何无量纲参数与主管轴力影响系数校核 ---
            double geomRatio = Math.Max(
                Math.Max(beta > 1.0 ? beta : (beta < 0.2 ? 0.2 / Math.Max(1e-4, beta) : beta), gamma / 25.0),
                tau);
            result.Steps.Add(CreateStep(
                "TJ-01",
                "几何参数",
                string.Format(CultureInfo.InvariantCulture, "{0}{1}管节点几何参数与主管应力系数", isRhs ? "方管(RHS)" : "圆管(CHS)", jointShapeLabel),
                "GB 50017-2017 表 13.1.2 / 13.2.2 / 13.3.2",
                "β=d/D∈[0.2,1.0], γ=D/(2T)≤25, τ=t/T≤1.0; ψn(np)",
                string.Format(CultureInfo.InvariantCulture,
                    "β={0:F3}, γ={1:F2}, τ={2:F3}, g/D={3:F3}, θ={4:F1}°, np={5:F3} → ψn={6:F3}",
                    beta, gamma, tau, gRatio, thetaDeg, np, psiN),
                geomRatio,
                1.0,
                "-",
                string.Format(CultureInfo.InvariantCulture, "主管 {0}({1:F0}×{2:F1})，支管 {3}({4:F0}×{5:F1})", chord.Name, D, T, brace.Name, d, t)));

            // --- TJ-02: 支管轴压/轴拉节点主管塑性破坏承载力设计值 ---
            double nJointCapKn;
            string jointClause;
            string jointFormula;
            string jointSub;

            if (!isRhs)
            {
                if (isKJoint)
                {
                    double psiG = 1.0 + (0.024 * Math.Pow(gamma, 1.2)) / (1.0 + Math.Exp(0.5 * g / T - 1.33));
                    nJointCapKn = (chordSteel.F * T * T / sinTheta) * (1.8 + 10.2 * beta) * Math.Pow(gamma, 0.2) * psiG * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.2.2-3";
                    jointFormula = "Nc,K = (f·T²/sinθ)·(1.8 + 10.2β)·γ^0.2·ψg·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψg={4:F3}, ψn={5:F3}, sinθ={6:F3} → Nu={7:F2}kN",
                        chordSteel.F, T, beta, gamma, psiG, psiN, sinTheta, nJointCapKn);
                }
                else
                {
                    nJointCapKn = (chordSteel.F * T * T / sinTheta) * (2.8 + 14.2 * beta * beta) * Math.Pow(gamma, 0.2) * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.2.2-1";
                    jointFormula = "Nc,TY = (f·T²/sinθ)·(2.8 + 14.2β²)·γ^0.2·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψn={4:F3}, sinθ={5:F3} → Nu={6:F2}kN",
                        chordSteel.F, T, beta, gamma, psiN, sinTheta, nJointCapKn);
                }
            }
            else
            {
                if (isKJoint)
                {
                    nJointCapKn = (8.9 * Math.Pow(gamma, 0.5) * beta / sinTheta) * chordSteel.F * T * T * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.3.2-3";
                    jointFormula = "N_K = (8.9·γ^0.5·β/sinθ)·f·T²·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψn={4:F3}, sinθ={5:F3} → Nu={6:F2}kN",
                        chordSteel.F, T, beta, gamma, psiN, sinTheta, nJointCapKn);
                }
                else
                {
                    double betaEff = Math.Min(0.85, beta);
                    nJointCapKn = (chordSteel.F * T * T / ((1.0 - betaEff) * sinTheta))
                        * (2.0 * h1 / (D * sinTheta) + 4.0 * Math.Sqrt(1.0 - betaEff)) * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.3.2-1";
                    jointFormula = "N_TY = [f·T²/((1-β)·sinθ)]·[2h1/(B·sinθ) + 4√(1-β)]·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, βeff={2:F3}, h1/B={3:F3}, ψn={4:F3} → Nu={5:F2}kN",
                        chordSteel.F, T, betaEff, h1 / D, psiN, nJointCapKn);
                }
            }

            result.Steps.Add(CreateStep(
                "TJ-02",
                "节点承载力",
                string.Format(CultureInfo.InvariantCulture, "支管{0}节点主管管壁塑性承载力验算", isBraceTension ? "轴拉" : "轴压"),
                jointClause,
                jointFormula,
                jointSub,
                braceAxialDesign,
                nJointCapKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "{0} {1} 节点主导破坏模式承载力", isRhs ? "RHS 方管" : "CHS 圆管", jointShapeLabel)));

            // --- TJ-03: 主管管壁冲剪承载力验算 ---
            double nPunchCapKn;
            string punchClause;
            string punchFormula;
            string punchSub;

            if (!isRhs)
            {
                nPunchCapKn = 0.58 * chordSteel.F * Math.PI * d * T * ((1.0 + sinTheta) / (2.0 * sinTheta * sinTheta)) / 1000.0 / gammaRE;
                punchClause = "GB 50017-2017 13.2.2-6";
                punchFormula = "Np = 0.58·f·π·d·T·(1 + sinθ)/(2·sin²θ) / γRE";
                punchSub = string.Format(CultureInfo.InvariantCulture,
                    "f={0:F0}MPa, d={1:F1}mm, T={2:F1}mm, sinθ={3:F3} → Np={4:F2}kN",
                    chordSteel.F, d, T, sinTheta, nPunchCapKn);
            }
            else
            {
                double bep = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * d);
                nPunchCapKn = (0.58 * chordSteel.F * T / sinTheta) * (2.0 * h1 / sinTheta + 2.0 * bep) / 1000.0 / gammaRE;
                punchClause = "GB 50017-2017 13.3.2-6";
                punchFormula = "Np = (0.58·f·T/sinθ)·(2h1/sinθ + 2bep) / γRE";
                punchSub = string.Format(CultureInfo.InvariantCulture,
                    "f={0:F0}MPa, T={1:F1}mm, h1={2:F1}mm, bep={3:F1}mm → Np={4:F2}kN",
                    chordSteel.F, T, h1, bep, nPunchCapKn);
            }

            result.Steps.Add(CreateStep(
                "TJ-03",
                "冲剪承载力",
                "主管管壁冲剪破坏承载力验算",
                punchClause,
                punchFormula,
                punchSub,
                braceAxialDesign,
                nPunchCapKn,
                "kN",
                "当 β ≤ 1 - 1/γ 时主管管壁可能发生冲剪破坏"));

            // --- TJ-04: 支管有效截面承载力复核 ---
            double nBraceCapKn;
            string braceFormula;
            string braceSub;
            if (isRhs)
            {
                double beBrace = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * (chordSteel.F * T / Math.Max(1.0, braceSteel.F * t)) * d);
                double aEffBrace = Math.Max(1.0, t * (2.0 * h1 - 4.0 * t + 2.0 * beBrace));
                nBraceCapKn = aEffBrace * braceSteel.F / 1000.0 / gammaRE;
                braceFormula = "N_eff = f1·t·(2h1 - 4t + 2be) / γRE";
                braceSub = string.Format(CultureInfo.InvariantCulture,
                    "be={0:F1}mm, Aeff={1:F0}mm², f1={2:F0}MPa → Neff={3:F2}kN",
                    beBrace, aEffBrace, braceSteel.F, nBraceCapKn);
            }
            else
            {
                nBraceCapKn = aBrace * braceSteel.F / 1000.0 / gammaRE;
                braceFormula = "Nb = A1·f1 / γRE";
                braceSub = string.Format(CultureInfo.InvariantCulture,
                    "A1={0:F0}mm², f1={1:F0}MPa → Nb={2:F2}kN",
                    aBrace, braceSteel.F, nBraceCapKn);
            }

            result.Steps.Add(CreateStep(
                "TJ-04",
                "支管强度",
                "支管相贯端有效截面轴向承载力验算",
                "GB 50017-2017 13.3.2 / 6.1.1",
                braceFormula,
                braceSub,
                braceAxialDesign,
                nBraceCapKn,
                "kN",
                isRhs ? "计入方管支管有效宽度 be 折减" : "校核圆管支管全截面轴向承载力"));

            // --- TJ-05: 相贯焊缝有效长度承载力验算 ---
            double lWeldGross;
            double lWeldEff;
            if (!isRhs)
            {
                lWeldGross = Math.PI * d * (1.0 + 1.0 / sinTheta) * 0.5;
                double psiW = Math.Min(1.0, 2.0 / 3.0 + 1.0 / (3.0 * Math.Max(0.2, beta)));
                lWeldEff = lWeldGross * psiW;
            }
            else
            {
                double beWeld = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * (chordSteel.F * T / Math.Max(1.0, braceSteel.F * t)) * d);
                lWeldGross = 2.0 * (h1 / sinTheta + d);
                lWeldEff = 2.0 * h1 / sinTheta + 2.0 * beWeld;
            }

            double heWeld = input.IsFlangeFullPenetrationWeld ? t : 0.7 * Math.Max(6.0, input.FlangeFilletLegMm);
            double weldStrength = input.IsFlangeFullPenetrationWeld ? ftw : ffw;
            double nWeldCapKn = lWeldEff * heWeld * weldStrength / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "TJ-05",
                "相贯焊缝",
                "支管-主管相贯焊缝有效长度承载力验算",
                "GB 50017-2017 13.2.5 / GB 50661-2011",
                "Nw = lwe·he·fw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lw,gross={0:F1}mm, lwe={1:F1}mm, he={2:F1}mm, fw={3:F0}MPa → Nw={4:F2}kN",
                    lWeldGross, lWeldEff, heWeld, weldStrength, nWeldCapKn),
                braceAxialDesign,
                nWeldCapKn,
                "kN",
                input.IsFlangeFullPenetrationWeld ? "全周相贯坡口全熔透焊缝" : "全周相贯角焊缝/部分熔透坡口焊缝"));

            // --- 零件清单（直接相贯焊接无螺栓，输出节点加强环板/相贯区展开示意板件） ---
            if (input.HasColumnWebStiffener)
            {
                double ringT = Math.Max(T, input.ColumnStiffenerThicknessMm);
                double ringW = Math.Max(60.0, D * 0.25);
                double ringL = isRhs ? 2.0 * (D + H0) : Math.PI * (D + ringT);
                result.PlateParts.Add(CreateRectPlatePart("PL-RING", "主管相贯区外包加强环板", input.MainSteelGrade, ringT, ringW, ringL, 1, new List<BoltHole2D>()));
            }
            else
            {
                // 输出主管节点区局部套管/加劲衬板示意（若无外加劲环则记录相贯口工艺坡口封板参考量=0件不计重，或计入主管节点段加强衬环）
                double collarL = Math.Max(200.0, d / sinTheta + 100.0);
                result.PlateParts.Add(CreateRectPlatePart("PL-NOD", "主管节点区相贯加工展开段（参考）", input.MainSteelGrade, T, isRhs ? D : Math.Round(Math.PI * D, 1), collarL, 1, new List<BoltHole2D>()));
            }
        }

        // =========================================================================
        // 6. 埋入式/插入式钢柱脚 (ColumnBaseEmbedded)
        // =========================================================================
        private static void CalculateColumnBaseEmbedded(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 400, 400, 14, 22);
            double hc = col.H;
            double bc = col.B;

            double he = input.EmbeddedDepthMm > 0.0 ? input.EmbeddedDepthMm : 900.0;
            double cover = input.EmbeddedConcreteCoverMm > 0.0 ? input.EmbeddedConcreteCoverMm : 250.0;
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            double ft = GetConcreteFtMpa(input.ConcreteGrade);
            double ec = GetConcreteEcMpa(input.ConcreteGrade);

            double tb = Math.Max(16.0, input.PlateThicknessMm > 0.0 ? input.PlateThicknessMm : 20.0);
            double bb = Math.Max(bc + 100.0, input.PlateWidthMm > 0.0 ? input.PlateWidthMm : bc + 140.0);
            double lb = Math.Max(hc + 100.0, input.PlateHeightMm > 0.0 ? input.PlateHeightMm : hc + 140.0);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tb);

            double mAbs = Math.Abs(input.MomentKnM);
            double vAbs = Math.Abs(input.ShearKn);
            double nComp = Math.Max(0.0, -input.AxialKn); // AxialKn 负为受压
            double nTens = Math.Max(0.0, input.AxialKn);  // AxialKn 正为受拉

            // --- EB-01: 埋入深度 he 与柱截面高度 hc 比值校核 ---
            double minRatio = input.SeismicIntensity >= 6 ? 2.5 : 2.0;
            double heMin = minRatio * hc;

            result.Steps.Add(CreateStep(
                "EB-01",
                "埋深构造",
                "柱脚埋入深度 he 与柱高 hc 比值校核",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.2",
                "he ≥ αe·hc（非抗震 αe=2.0，抗震设防 αe=2.5）",
                string.Format(CultureInfo.InvariantCulture,
                    "hc={0:F0}mm, 规范最小埋深 he,min={1:F1}×{0:F0}={2:F0}mm, 实际埋深 he={3:F0}mm (he/hc={4:F2})",
                    hc, minRatio, heMin, he, he / Math.Max(1.0, hc)),
                heMin,
                he,
                "mm",
                input.SeismicIntensity >= 6 ? "抗震设防区 H 型钢柱埋入深度不应小于 2.5hc" : "非抗震区埋入深度不应小于 2.0hc"));

            // --- EB-02: 埋入段混凝土侧向承压受弯承载力 Mu 验算 ---
            // JGJ 99-2015 第 8.6.3 条：Mu = 0.25·fc·bc·he² / γRE
            double muKnM = 0.25 * fc * bc * he * he / 1e6 / gammaRE;
            double mDemand = gamma0 * mAbs;

            result.Steps.Add(CreateStep(
                "EB-02",
                "埋入受弯",
                "埋入段混凝土侧向承压受弯承载力 Mu 验算",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.3-1",
                "Md = γ0·M ≤ Mu = 0.25·fc·bc·he² / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "fc={0:F1}MPa({1}), bc={2:F0}mm, he={3:F0}mm → Mu={4:F2}kN·m; Md={5:F2}kN·m",
                    fc, input.ConcreteGrade, bc, he, muKnM, mDemand),
                mDemand,
                muKnM,
                "kN·m",
                "埋入段钢柱翼缘上下两侧混凝土形成侧向承压力偶抵抗柱底弯矩"));

            // --- EB-03: 埋入段混凝土侧向抗剪与防劈裂承载力 Vu 验算 ---
            double vuBearing = 0.45 * fc * bc * he / 1000.0 / gammaRE;
            double vuSplit = 1.75 * ft * (bc + 2.0 * cover) * he / 1000.0 / gammaRE;
            double vuKn = Math.Min(vuBearing, vuSplit);
            double vDemand = gamma0 * vAbs;

            result.Steps.Add(CreateStep(
                "EB-03",
                "埋入抗剪",
                "埋入段混凝土侧向抗剪与保护层防冲切承载力 Vu 验算",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.3-2",
                "Vd = γ0·V ≤ Vu = min(0.45·fc·bc·he, 1.75·ft·(bc + 2c)·he) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vu,bear={0:F1}kN, Vu,split={1:F1}kN (ft={2:F2}MPa, c={3:F0}mm) → Vu={4:F1}kN; Vd={5:F1}kN",
                    vuBearing, vuSplit, ft, cover, vuKn, vDemand),
                vDemand,
                vuKn,
                "kN",
                vuSplit < vuBearing ? "混凝土保护层防冲切/防劈裂起控制作用" : "混凝土侧向局部承压抗剪起控制作用"));

            // --- EB-04: 柱底端板轴压混凝土局部承压验算 ---
            double ab = bb * lb;
            double fdnW = Math.Max(bb + 2.0 * cover, input.FoundationWidthMm);
            double fdnL = Math.Max(lb + 2.0 * cover, input.FoundationLengthMm);
            double aFdn = fdnW * fdnL;
            double betaL = Math.Min(2.0, Math.Sqrt(aFdn / Math.Max(1.0, ab)));
            double sigmaConc = gamma0 * nComp * 1e3 / Math.Max(1.0, ab);
            double allowConc = betaL * fc / gammaRE;

            result.Steps.Add(CreateStep(
                "EB-04",
                "局部承压",
                "柱底端板轴压混凝土局部承压验算",
                "GB 50017-2017 12.7.2 / GB 50010 6.6.1",
                "σc = γ0·Nc / (Bb·Lb) ≤ βl·fc / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Nc={0:F1}kN, Ab={1:F0}×{2:F0}={3:F0}mm², βl={4:F2} → σc={5:F2}MPa ≤ {6:F2}MPa",
                    nComp, bb, lb, ab, betaL, sigmaConc, allowConc),
                sigmaConc,
                allowConc,
                "MPa",
                "复核埋入式柱脚底部安装端板对基础混凝土的局部承压"));

            // --- EB-05: 柱底安装端板厚度抗弯验算 ---
            double cant = Math.Max(20.0, Math.Max((bb - bc) * 0.5, (lb - hc) * 0.5));
            double mPlate = 0.5 * sigmaConc * cant * cant; // N·mm/mm
            double mPlateCap = tb * tb * plateSteel.F / 6.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "EB-05",
                "底板抗弯",
                "柱底安装端板悬臂抗弯承载力验算",
                "GB 50017-2017 12.7.2",
                "m = 0.5·σc·c² ≤ tb²·f / (6·γRE)",
                string.Format(CultureInfo.InvariantCulture,
                    "σc={0:F2}MPa, 挑出 c={1:F1}mm, tb={2:F1}mm → m={3:F0}N·mm/mm ≤ {4:F0}N·mm/mm",
                    sigmaConc, cant, tb, mPlate, mPlateCap),
                mPlate,
                mPlateCap,
                "N·mm/mm",
                "验算柱底定位端板在基底反力作用下的悬臂弯矩"));

            // --- EB-06: 埋入段抗剪栓钉传力与防冲切验算 ---
            // 按 JGJ 99-2015 第 8.6.4 条：埋入段柱翼缘外侧布置 Φ19 抗剪栓钉，间距 ≤ 200mm
            double studDia = 19.0;
            double aStud = Math.PI * studDia * studDia * 0.25;
            double fuStud = 400.0;
            double nvcStud = Math.Min(0.43 * aStud * Math.Sqrt(ec * fc), 0.7 * aStud * fuStud) / 1000.0 / gammaRE;
            int studRows = Math.Max(3, (int)Math.Floor((he - 150.0) / 180.0) + 1);
            int totalStuds = studRows * 2 * 2; // 两翼缘外侧，每侧 2 列
            double studTotalCapKn = totalStuds * nvcStud;
            // 栓钉需可靠传递受拉轴力或至少 30% 柱轴压力（与混凝土协同工作）
            double studDemandKn = gamma0 * Math.Max(nTens, 0.30 * nComp);

            result.Steps.Add(CreateStep(
                "EB-06",
                "抗剪栓钉",
                "埋入段柱翼缘抗剪栓钉（Φ19）传力与抗拔验算",
                "GB 50017-2017 14.3.1 / JGJ 99-2015 8.6.4",
                "Nstud = γ0·max(Nt, 0.30Nc) ≤ n_stud·min(0.43As√(Ec·fc), 0.7As·fu) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Φ19栓钉共 {0} 颗({1}排×2列×2翼缘), 单颗 Nvc={2:F2}kN → 总承载力={3:F1}kN; 需求={4:F1}kN",
                    totalStuds, studRows, nvcStud, studTotalCapKn, studDemandKn),
                studDemandKn,
                studTotalCapKn,
                "kN",
                "埋入段柱翼缘外侧焊接圆柱头栓钉，保证钢柱与基础混凝土可靠粘结抗拔防冲切"));

            // --- 零件与锚栓清单 ---
            int anchorDia = Math.Max(20, input.AnchorBoltDiameterMm);
            int anchorCount = Math.Max(4, input.AnchorBoltCount);
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(anchorDia, true);

            double hx = Math.Max(45.0, (bb - bc) * 0.25);
            double hy = Math.Max(45.0, (lb - hc) * 0.25);
            var bpHoles = new List<BoltHole2D>
            {
                new BoltHole2D(Math.Round(hx, 1), Math.Round(hy, 1), anchor.HoleDiameterMm, "A1"),
                new BoltHole2D(Math.Round(bb - hx, 1), Math.Round(hy, 1), anchor.HoleDiameterMm, "A2"),
                new BoltHole2D(Math.Round(bb - hx, 1), Math.Round(lb - hy, 1), anchor.HoleDiameterMm, "A3"),
                new BoltHole2D(Math.Round(hx, 1), Math.Round(lb - hy, 1), anchor.HoleDiameterMm, "A4")
            };
            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "埋入式柱脚底部安装端板", input.PlateSteelGrade, tb, bb, lb, 1, bpHoles));

            double topStiffT = Math.Max(12.0, input.ColumnStiffenerThicknessMm);
            double topStiffW = Math.Max(40.0, (bc - col.Tw) * 0.5 - 5.0);
            double topStiffL = Math.Max(100.0, hc - 2.0 * col.Tf);
            result.PlateParts.Add(CreateRectPlatePart("PL-ST", "埋入段顶面处柱水平加劲肋", input.MainSteelGrade, topStiffT, topStiffW, topStiffL, 2, new List<BoltHole2D>()));

            int anchorLen = (int)(Math.Ceiling(Math.Max(350.0, input.AnchorEmbedDepthMm > 0.0 ? input.AnchorEmbedDepthMm : 450.0) / 50.0) * 50.0);
            double anchorUnitW = BoltCatalogService.ComputeUnitWeightKg(anchor, anchorLen);
            result.BoltBillItems.Add(new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "M{0}×{1} 定位锚栓 ({2})", anchor.DiameterMm, anchorLen, input.AnchorBoltGrade),
                Standard = anchor.Standard,
                Grade = input.AnchorBoltGrade,
                DiameterMm = anchor.DiameterMm,
                HoleDiameterMm = anchor.HoleDiameterMm,
                LengthMm = anchorLen,
                GripThicknessMm = Math.Round(tb, 1),
                Quantity = anchorCount,
                UnitWeightKg = anchorUnitW,
                TotalWeightKg = Math.Round(anchorUnitW * anchorCount, 3)
            });
        }

        // =========================================================================
        // 通用力学计算与零件几何辅助方法
        // =========================================================================
        private sealed class BoltCapacityInfo
        {
            public double ShearCapacityKn { get; set; }
            public double TensionCapacityKn { get; set; }
            public double PreloadKn { get; set; }
            public double Mu { get; set; }
            public double K1 { get; set; }
            public double K2 { get; set; }
            public string ShearClause { get; set; } = string.Empty;
            public string ShearDetail { get; set; } = string.Empty;
        }

        private static BoltCapacityInfo ComputeSingleBoltCapacity(
            ConnectionDesignInput input,
            BoltCatalogItem bolt,
            SteelGrade bearingSteelGrade,
            double sumTBearingMm,
            int frictionFaces,
            double gammaRE)
        {
            int nf = Math.Max(1, frictionFaces);
            BoltStrengthValues bs = SteelMaterialTable.GetBoltStrength(input.BoltGrade, input.BoltKind, bearingSteelGrade);
            double preload = BoltCatalogService.GetPreloadKn(bolt, input.BoltGrade);
            double mu = SteelMaterialTable.GetFrictionCoefficient(input.SurfaceTreatment, bearingSteelGrade);
            double k1 = 1.0;
            double k2 = 1.0;

            double ntb;
            double nvb;
            string clause;
            string detail;

            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                if (preload <= 0.0) preload = bolt.Preload10_9Kn;
                nvb = 0.9 * k1 * k2 * nf * mu * preload / gammaRE;
                ntb = 0.8 * preload / gammaRE;
                clause = "GB 50017-2017 11.4.2-1";
                detail = string.Format(CultureInfo.InvariantCulture, "nf={0}, μ={1:F2}, P={2:F0}kN", nf, mu, preload);
            }
            else
            {
                double nvShear = nf * Math.PI * bolt.DiameterMm * bolt.DiameterMm * 0.25 * bs.Fvb / 1000.0 / gammaRE;
                double nvBear = bolt.DiameterMm * Math.Max(1.0, sumTBearingMm) * bs.Fcb / 1000.0 / gammaRE;
                nvb = Math.Min(nvShear, nvBear);
                ntb = bolt.EffectiveAreaMm2 * bs.Ftb / 1000.0 / gammaRE;
                clause = "GB 50017-2017 11.4.3";
                detail = string.Format(CultureInfo.InvariantCulture, "Nvb,s={0:F2}kN, Ncb={1:F2}kN (Σt={2:F1}mm)", nvShear, nvBear, sumTBearingMm);
            }

            return new BoltCapacityInfo
            {
                ShearCapacityKn = nvb,
                TensionCapacityKn = ntb,
                PreloadKn = preload,
                Mu = mu,
                K1 = k1,
                K2 = k2,
                ShearClause = clause,
                ShearDetail = detail
            };
        }

        private static List<double> BuildEndPlateBoltRowYs(
            double hp,
            double beamH,
            double beamTf,
            double extTop,
            double extBot,
            int rows,
            double pitchInput,
            double endDistInput,
            bool isExtended)
        {
            var ys = new List<double>();
            double endDist = Math.Max(35.0, endDistInput > 0.0 ? endDistInput : 40.0);
            double pitch = Math.Max(60.0, pitchInput > 0.0 ? pitchInput : 75.0);

            if (isExtended && rows >= 4 && extBot >= 55.0)
            {
                // 下外伸排 + 下翼缘内侧排 + 上翼缘内侧排 + 上外伸/内部均匀排
                double yBotOut = Math.Max(endDist, extBot * 0.5);
                double yBotIn = extBot + beamTf + Math.Max(40.0, pitch * 0.65);
                double yTopIn = hp - extTop - beamTf - Math.Max(40.0, pitch * 0.65);
                double yTopOut = extTop >= 55.0 ? hp - Math.Max(endDist, extTop * 0.5) : yTopIn - pitch;

                ys.Add(yBotOut);
                ys.Add(yBotIn);
                int midCount = rows - 4;
                if (midCount > 0)
                {
                    double step = (yTopIn - yBotIn) / (midCount + 1);
                    for (int i = 1; i <= midCount; i++)
                        ys.Add(yBotIn + i * step);
                }
                ys.Add(yTopIn);
                ys.Add(yTopOut);
                ys.Sort();
                return ys;
            }

            double usable = Math.Max(1.0, hp - 2.0 * endDist);
            double stepY = rows > 1 ? usable / (rows - 1) : 0.0;
            for (int i = 0; i < rows; i++)
                ys.Add(endDist + i * stepY);
            return ys;
        }

        private static List<BoltHole2D> BuildSymmetricSpliceHoles(
            double width,
            double length,
            int rowsPerSide,
            int cols,
            double pitch,
            double gauge,
            double gap,
            double endDist,
            double holeDia,
            bool verticalSplice)
        {
            var holes = new List<BoltHole2D>();
            int idx = 1;
            if (verticalSplice)
            {
                double midY = length * 0.5;
                double startX = (width - (cols - 1) * gauge) * 0.5;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < rowsPerSide; r++)
                    {
                        double y = midY + side * (gap * 0.5 + endDist + r * pitch);
                        for (int c = 0; c < cols; c++)
                        {
                            double x = startX + c * gauge;
                            holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "B" + idx++));
                        }
                    }
                }
            }
            else
            {
                double midX = width * 0.5;
                double startY = (length - (rowsPerSide - 1) * pitch) * 0.5;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < rowsPerSide; r++)
                    {
                        double y = startY + r * pitch;
                        for (int c = 0; c < cols; c++)
                        {
                            double x = midX + side * (gap * 0.5 + endDist + c * gauge);
                            holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "W" + idx++));
                        }
                    }
                }
            }
            return holes;
        }

        private static List<BoltHole2D> BuildGridHoles(
            double width,
            double length,
            int rows,
            int cols,
            double pitch,
            double gauge,
            double holeDia,
            string prefix)
        {
            var holes = new List<BoltHole2D>();
            double startX = (width - (cols - 1) * gauge) * 0.5;
            double startY = (length - (rows - 1) * pitch) * 0.5;
            int idx = 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    holes.Add(new BoltHole2D(Math.Round(startX + c * gauge, 1), Math.Round(startY + r * pitch, 1), holeDia, prefix + idx++));
                }
            }
            return holes;
        }

        private static double GetConcreteFtMpa(string concreteGrade)
        {
            string g = (concreteGrade ?? "C30").Trim().ToUpperInvariant();
            switch (g)
            {
                case "C20": return 1.10;
                case "C25": return 1.27;
                case "C30": return 1.43;
                case "C35": return 1.57;
                case "C40": return 1.71;
                case "C45": return 1.80;
                case "C50": return 1.89;
                default: return 1.43;
            }
        }

        private static double GetConcreteEcMpa(string concreteGrade)
        {
            string g = (concreteGrade ?? "C30").Trim().ToUpperInvariant();
            switch (g)
            {
                case "C20": return 25500.0;
                case "C25": return 28000.0;
                case "C30": return 30000.0;
                case "C35": return 31500.0;
                case "C40": return 32500.0;
                case "C45": return 33500.0;
                case "C50": return 34500.0;
                default: return 30000.0;
            }
        }

        private static ConnectionPlatePart CreateRectPlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity,
            List<BoltHole2D> holes)
        {
            var outline = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(widthMm, 1), 0.0),
                new Point2D(Math.Round(widthMm, 1), Math.Round(lengthMm, 1)),
                new Point2D(0.0, Math.Round(lengthMm, 1))
            };
            return CreatePolygonPlatePart(mark, role, grade, thicknessMm, widthMm, lengthMm, quantity, outline, holes);
        }

        private static ConnectionPlatePart CreateTrianglePlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity)
        {
            var outline = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(widthMm, 1), 0.0),
                new Point2D(0.0, Math.Round(lengthMm, 1))
            };
            return CreatePolygonPlatePart(mark, role, grade, thicknessMm, widthMm, lengthMm, quantity, outline, new List<BoltHole2D>());
        }

        private static ConnectionPlatePart CreatePolygonPlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity,
            List<Point2D> outline,
            List<BoltHole2D> holes)
        {
            double polyArea = ComputePolygonAreaMm2(outline);
            double grossAreaSingle = polyArea > 0.0 ? polyArea : widthMm * lengthMm;
            double holesArea = holes != null ? holes.Sum(h => Math.PI * h.DiameterMm * h.DiameterMm * 0.25) : 0.0;
            double netAreaSingle = Math.Max(0.0, grossAreaSingle - holesArea);

            double grossWeightTotal = grossAreaSingle * thicknessMm * SteelDensityKgPerMm3 * quantity;
            double netWeightTotal = netAreaSingle * thicknessMm * SteelDensityKgPerMm3 * quantity;

            return new ConnectionPlatePart
            {
                PartMark = mark,
                Role = role,
                SteelGrade = grade,
                ThicknessMm = Math.Round(thicknessMm, 1),
                WidthMm = Math.Round(widthMm, 1),
                LengthMm = Math.Round(lengthMm, 1),
                Quantity = quantity,
                NetAreaMm2 = Math.Round(netAreaSingle, 1),
                GrossWeightKg = Math.Round(grossWeightTotal, 3),
                NetWeightKg = Math.Round(netWeightTotal, 3),
                Holes = holes ?? new List<BoltHole2D>(),
                OutlinePolygon = outline ?? new List<Point2D>()
            };
        }

        private static double ComputePolygonAreaMm2(List<Point2D> pts)
        {
            if (pts == null || pts.Count < 3) return 0.0;
            double sum = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                Point2D p1 = pts[i];
                Point2D p2 = pts[(i + 1) % pts.Count];
                sum += p1.X * p2.Y - p2.X * p1.Y;
            }
            return Math.Abs(sum) * 0.5;
        }

        private static ConnectionBoltBillItem CreateStructuralBoltBillItem(
            BoltCatalogItem bolt,
            BoltGrade grade,
            double gripThicknessMm,
            int quantity)
        {
            int lengthMm = BoltCatalogService.ComputeStandardBoltLengthMm(bolt, gripThicknessMm);
            double unitWeight = BoltCatalogService.ComputeUnitWeightKg(bolt, lengthMm);
            return new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "M{0}×{1} ({2})", bolt.DiameterMm, lengthMm, grade),
                Standard = bolt.Standard,
                Grade = grade,
                DiameterMm = bolt.DiameterMm,
                HoleDiameterMm = bolt.HoleDiameterMm,
                LengthMm = lengthMm,
                GripThicknessMm = Math.Round(gripThicknessMm, 1),
                Quantity = quantity,
                UnitWeightKg = unitWeight,
                TotalWeightKg = Math.Round(unitWeight * quantity, 3)
            };
        }

        private static CalculationStep CreateStep(
            string stepId,
            string category,
            string name,
            string clauseRef,
            string formula,
            string substitution,
            double demand,
            double capacity,
            string unit,
            string remark)
        {
            double ratio = capacity > 1e-9 ? demand / capacity : (demand > 1e-9 ? 9.999 : 0.0);
            CheckSeverity status = ratio <= 1.0 + 1e-9 ? CheckSeverity.Pass : CheckSeverity.Fail;
            return new CalculationStep
            {
                StepId = stepId,
                Category = category,
                Name = name,
                ClauseReference = clauseRef,
                Formula = formula,
                Substitution = substitution,
                DemandValue = Math.Round(demand, 3),
                CapacityValue = Math.Round(capacity, 3),
                Unit = unit,
                UtilizationRatio = Math.Round(ratio, 4),
                Status = status,
                Remark = remark
            };
        }

        private static SectionProfile EnsureSection(SectionProfile profile, double defH, double defB, double defTw, double defTf)
        {
            if (profile != null && profile.H > 0.0 && profile.B > 0.0 && profile.Tw > 0.0 && profile.Tf > 0.0)
                return profile;

            return new SectionProfile
            {
                Name = profile != null && !string.IsNullOrWhiteSpace(profile.Name)
                    ? profile.Name
                    : string.Format(CultureInfo.InvariantCulture, "H{0}x{1}x{2}x{3}", defH, defB, defTw, defTf),
                H = profile != null && profile.H > 0.0 ? profile.H : defH,
                B = profile != null && profile.B > 0.0 ? profile.B : defB,
                Tw = profile != null && profile.Tw > 0.0 ? profile.Tw : defTw,
                Tf = profile != null && profile.Tf > 0.0 ? profile.Tf : defTf
            };
        }

        private static double SafeDiv(double num, double den)
        {
            if (Math.Abs(den) <= 1e-9) return num > 1e-9 ? 9.999 : 0.0;
            return num / den;
        }

        private static void FinalizeResult(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            result.TotalPlateWeightKg = Math.Round(result.PlateParts.Sum(p => p.GrossWeightKg), 3);
            result.TotalBoltWeightKg = Math.Round(result.BoltBillItems.Sum(b => b.TotalWeightKg), 3);
            result.RecommendedBoltLengthMm = result.BoltBillItems.Count > 0 ? result.BoltBillItems[0].LengthMm : 0;

            if (result.Steps.Count > 0)
            {
                CalculationStep governing = result.Steps.OrderByDescending(s => s.UtilizationRatio).First();
                result.MaxUtilizationRatio = Math.Round(governing.UtilizationRatio, 4);
                result.IsStrengthSafe = result.Steps.All(s => s.Status != CheckSeverity.Fail);
                result.SummaryConclusion = string.Format(
                    CultureInfo.InvariantCulture,
                    "节点 {0}（{1}）共完成 {2} 项规范验算，最大应力比 {3:F3}（控制项：{4} {5}），验算结论：{6}；钢板总重 {7:F2} kg，螺栓总重 {8:F2} kg。",
                    input.ConnectionId,
                    GetConnectionTypeDisplayName(input.ConnectionType),
                    result.Steps.Count,
                    result.MaxUtilizationRatio,
                    governing.StepId,
                    governing.Name,
                    result.IsStrengthSafe ? "全部满足规范要求" : "存在超限项，需调整节点参数",
                    result.TotalPlateWeightKg,
                    result.TotalBoltWeightKg);
            }
            else
            {
                result.MaxUtilizationRatio = 0.0;
                result.IsStrengthSafe = true;
                result.SummaryConclusion = "未生成验算步骤。";
            }

            SteelStrengthValues plateS = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            result.MaterialSummary["节点编号"] = input.ConnectionId ?? string.Empty;
            result.MaterialSummary["节点类型"] = GetConnectionTypeDisplayName(input.ConnectionType);
            result.MaterialSummary["主构件截面"] = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", input.MainSection != null ? input.MainSection.Name : "-", input.MainSteelGrade);
            result.MaterialSummary["次构件截面"] = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", input.SecondarySection != null ? input.SecondarySection.Name : "-", input.SecondarySteelGrade);
            result.MaterialSummary["连接板材"] = string.Format(CultureInfo.InvariantCulture, "{0} (f={1:F0}MPa, fv={2:F0}MPa)", input.PlateSteelGrade, plateS.F, plateS.Fv);
            result.MaterialSummary["焊缝材料"] = string.Format(CultureInfo.InvariantCulture, "{0} (ffw={1:F0}MPa, {2})", input.WeldElectrode, ffw, input.WeldQualityGrade);
            result.MaterialSummary["重要性/抗震系数"] = string.Format(CultureInfo.InvariantCulture, "γ0={0:F2}, γRE={1:F2}", gamma0, gammaRE);
            result.MaterialSummary["钢板零件汇总"] = string.Format(CultureInfo.InvariantCulture, "{0} 项 / {1} 件，毛重 {2:F2} kg", result.PlateParts.Count, result.PlateParts.Sum(p => p.Quantity), result.TotalPlateWeightKg);
            result.MaterialSummary["螺栓连接副汇总"] = string.Format(CultureInfo.InvariantCulture, "{0} 套，总重 {1:F2} kg", result.BoltBillItems.Sum(b => b.Quantity), result.TotalBoltWeightKg);
        }

        private static string GetConnectionTypeDisplayName(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear: return "梁-柱双角钢高强螺栓铰接";
                case ConnectionType.ColumnSpliceBolted: return "钢柱现场高强螺栓拼接";
                case ConnectionType.PortalFrameRidgeEndPlate: return "门式刚架屋脊双坡外伸端板拼接";
                case ConnectionType.CantileverCorbelBracket: return "钢柱悬臂牛腿深化节点";
                case ConnectionType.TubularKTJointWelded: return "圆管/方管直接相贯焊接 K/T/Y 管节点";
                case ConnectionType.ColumnBaseEmbedded: return "埋入式/插入式钢柱脚";
                default: return type.ToString();
            }
        }
    }
}
