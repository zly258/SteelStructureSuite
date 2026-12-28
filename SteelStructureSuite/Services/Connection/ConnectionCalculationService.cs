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
    /// 钢结构节点深化力学与零件计算引擎
    /// 严格依据 GB 50017-2017、GB 51022-2015、JGJ 82-2011、GB 50661-2011、16G519。
    /// 纯 C# 实现，不依赖 AutoCAD/WPF 程序集，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ConnectionCalculationService
    {
        private const double SteelDensityKgPerMm3 = SteelMaterialTable.SteelDensityKgPerM3 * 1e-9; // 7.85e-6 kg/mm³
        private const double BetaFTransverse = 1.22; // GB 50017-2017 第 11.2.2 条正面角焊缝强度增大系数 βf

        /// <summary>
        /// 执行节点深化力学计算、零件几何与螺栓清单汇总。
        /// </summary>
        public static ConnectionCalculationResult Calculate(ConnectionDesignInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if(input.MainSection?.HasTaperedChannel==true||input.SecondarySection?.HasTaperedChannel==true||input.MainSection?.HasRoundedTube==true||input.SecondarySection?.HasRoundedTube==true)
                throw new NotSupportedException("显式曲线截面连接需专用接触/厚度规则，禁止按平行翼缘校核或出节点。");
            if (ExtendedConnectionCalculationService.CanHandle(input.ConnectionType))
                return ExtendedConnectionCalculationService.Calculate(input);

            var result = new ConnectionCalculationResult
            {
                Input = input,
                CalculatedAtUtc = DateTime.UtcNow
            };

            double gamma0 = input.ImportanceFactorGamma0 > 0.0 ? input.ImportanceFactorGamma0 : 1.0;
            double gammaRE = input.SeismicFactorGammaRE > 0.0 ? input.SeismicFactorGammaRE : 1.0;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                    CalculateBeamColumnEndPlateMoment(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                    CalculateBeamColumnWeldedBoltedMoment(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamToBeamShearPlate:
                    CalculateBeamToBeamShearPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BraceGussetPlate:
                    CalculateBraceGussetPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamSpliceBolted:
                    CalculateBeamSpliceBolted(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBasePlate:
                    CalculateColumnBasePlate(input, result, gamma0, gammaRE);
                    break;
                default:
                    throw new NotSupportedException("不支持的节点类型: " + input.ConnectionType);
            }

            FinalizeResult(input, result, gamma0, gammaRE);
            return result;
        }

        // =========================================================================
        // 1. 梁柱端板高强螺栓刚接 (BeamColumnEndPlateMoment)
        // =========================================================================
        private static void CalculateBeamColumnEndPlateMoment(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SectionProfile beam = EnsureSection(input.SecondarySection, 400, 200, 8, 13);

            SteelStrengthValues colSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, col.Tw);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int totalBolts = rows * cols;

            double tp = Math.Max(6.0, input.PlateThicknessMm);
            double bp = Math.Max(beam.B, input.PlateWidthMm);
            double extTop = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateTopExtensionMm) : 0.0;
            double extBot = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateBottomExtensionMm) : 0.0;
            double hp = Math.Max(beam.H + extTop + extBot, input.PlateHeightMm);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm, bp - 2.0 * Math.Max(20.0, input.EdgeDistanceMm)));

            // 计算端板各排螺栓 Y 坐标（以端板底边为 Y=0）
            List<double> rowYs = BuildEndPlateBoltRowYs(hp, beam.H, beam.Tf, extTop, extBot, rows, input.BoltPitchMm, input.EndDistanceMm, input.IsExtendedEndPlate);

            // 中和轴取受压翼缘中心（GB 51022-2015 第 10.2.10 条）
            double yComp = extBot + beam.Tf * 0.5;
            double sumColsHi2 = 0.0;
            double hMax = 0.0;
            foreach (double y in rowYs)
            {
                double hi = y - yComp;
                if (hi > 0.0)
                {
                    sumColsHi2 += cols * hi * hi;
                    if (hi > hMax) hMax = hi;
                }
            }
            if (sumColsHi2 <= 1e-6)
            {
                hMax = Math.Max(1.0, beam.H - beam.Tf);
                sumColsHi2 = cols * hMax * hMax;
            }

            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            double nt1Raw = (momentAbs * 1e3 * hMax / sumColsHi2) + (input.AxialKn / totalBolts);
            double nt1 = Math.Max(0.0, gamma0 * nt1Raw);

            // 单栓承载力
            double sumTBearing = Math.Min(tp, col.Tf);
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumTBearing, Math.Max(1, input.FrictionFacesCount), gammaRE);

            // EP-01: 最不利受拉螺栓拉力验算
            result.Steps.Add(CreateStep(
                "EP-01",
                "螺栓连接",
                "中和轴与最外排高强螺栓抗拉验算",
                "GB 50017-2017 11.4.2-5 / GB 51022-2015 10.2.10-1",
                "Nt1 = γ0·(M·h1 / Σ(nc·hi²) + N / n) ≤ Ntb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0={0:F2}, M={1:F1}kN·m, h1={2:F1}mm, Σ(nc·hi²)={3:F0}mm², N={4:F1}kN, n={5} → Nt1={6:F2}kN; Ntb/γRE={7:F2}kN",
                    gamma0, momentAbs, hMax, sumColsHi2, input.AxialKn, totalBolts, nt1, cap.TensionCapacityKn),
                nt1,
                cap.TensionCapacityKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "受压翼缘中心中和轴 y_c={0:F1}mm，最外排螺栓距中和轴 h1={1:F1}mm", yComp, hMax)));

            // EP-02: 单栓抗剪验算
            double nv = gamma0 * shearAbs / totalBolts;
            result.Steps.Add(CreateStep(
                "EP-02",
                "螺栓连接",
                "单个螺栓抗剪承载力验算",
                cap.ShearClause,
                cap.ShearFormula,
                string.Format(CultureInfo.InvariantCulture,
                    "Nv = {0:F2}×{1:F1}/{2} = {3:F2}kN; {4} → Nvb/γRE = {5:F2}kN",
                    gamma0, shearAbs, totalBolts, nv, cap.ShearDetail, cap.ShearCapacityKn),
                nv,
                cap.ShearCapacityKn,
                "kN",
                cap.ShearRemark));

            // EP-03: 拉剪联合作用验算
            double combinedDemand;
            string combClause;
            string combFormula;
            string combSub;
            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                // GB 50017-2017 11.4.2-6: Nv / Nvb + Nt / (1.25 * Ntb) <= 1.0  (即 Nt/P)
                double pAdj = cap.PreloadKn > 0.0 ? cap.PreloadKn / gammaRE : cap.TensionCapacityKn * 1.25;
                combinedDemand = SafeDiv(nv, cap.ShearCapacityKn) + SafeDiv(nt1, pAdj);
                combClause = "GB 50017-2017 11.4.2-6";
                combFormula = "Nv/(Nvb/γRE) + Nt1/(P/γRE) ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "{0:F2}/{1:F2} + {2:F2}/{3:F2} = {4:F4} ≤ 1.0",
                    nv, cap.ShearCapacityKn, nt1, pAdj, combinedDemand);
            }
            else if (input.BoltKind == BoltConnectionKind.HighStrengthBearing)
            {
                // GB 50017-2017 11.4.3-4
                double rShear = SafeDiv(nv, cap.ShankShearCapacityKn);
                double rTens = SafeDiv(nt1, cap.TensionCapacityKn);
                combinedDemand = Math.Sqrt(rShear * rShear + rTens * rTens);
                combClause = "GB 50017-2017 11.4.3-4";
                combFormula = "√[(Nv/(Nvb,s/γRE))² + (Nt1/(Ntb/γRE))²] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "√[({0:F2}/{1:F2})² + ({2:F2}/{3:F2})²] = {4:F4} ≤ 1.0",
                    nv, cap.ShankShearCapacityKn, nt1, cap.TensionCapacityKn, combinedDemand);
            }
            else
            {
                // GB 50017-2017 11.4.1-4
                double rShear = SafeDiv(nv, cap.ShankShearCapacityKn);
                double rTens = SafeDiv(nt1, cap.TensionCapacityKn);
                combinedDemand = Math.Sqrt(rShear * rShear + rTens * rTens);
                combClause = "GB 50017-2017 11.4.1-4";
                combFormula = "√[(Nv/(Nvb,s/γRE))² + (Nt1/(Ntb/γRE))²] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "√[({0:F2}/{1:F2})² + ({2:F2}/{3:F2})²] = {4:F4} ≤ 1.0",
                    nv, cap.ShankShearCapacityKn, nt1, cap.TensionCapacityKn, combinedDemand);
            }

            result.Steps.Add(CreateStep(
                "EP-03",
                "螺栓连接",
                "高强螺栓拉剪联合作用验算",
                combClause,
                combFormula,
                combSub,
                combinedDemand,
                1.0,
                "-",
                "控制螺栓为最外排受拉螺栓"));

            // EP-04: 端板受弯厚度验算 (GB 51022-2015 10.2.10-2 / 16G519)
            double yTopFlange = extBot + beam.H - beam.Tf * 0.5;
            double ef = Math.Max(18.0, Math.Abs(rowYs[rowYs.Count - 1] - yTopFlange) - beam.Tf * 0.5 - input.FlangeFilletLegMm);
            double ew = Math.Max(18.0, (gauge - beam.Tw) * 0.5 - input.WebFilletLegMm);
            double bEff = Math.Min(bp / cols, 2.0 * ew + bolt.HoleDiameterMm);
            // 若外伸端板设置加劲肋，端板按两相邻边支承折减弯矩系数（GB 51022 / 16G519）
            double stiffFactor = (input.IsExtendedEndPlate && input.HasEndPlateStiffener)
                ? Math.Min(0.85, ew / (ef + ew) + 0.25)
                : 1.0;
            double mEpNmm = nt1 * 1e3 * ef * stiffFactor; // N·mm
            double sigmaEp = 6.0 * mEpNmm / (bEff * tp * tp);
            double fpAllow = plateSteel.F / gammaRE;
            double tpReq = Math.Sqrt(6.0 * mEpNmm / (bEff * fpAllow));

            result.Steps.Add(CreateStep(
                "EP-04",
                "端板强度",
                "端板受弯强度与厚度验算",
                "GB 51022-2015 10.2.10-2 / 16G519",
                "σep = 6·k·ef·Nt1 / (beff·tp²) ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "ef={0:F1}mm, ew={1:F1}mm, beff={2:F1}mm, k={3:F2}, Nt1={4:F2}kN, tp={5:F1}mm → σep={6:F2}MPa ≤ {7:F2}MPa (要求 tp≥{8:F1}mm)",
                    ef, ew, bEff, stiffFactor, nt1, tp, sigmaEp, fpAllow, tpReq),
                sigmaEp,
                fpAllow,
                "MPa",
                input.HasEndPlateStiffener && input.IsExtendedEndPlate ? "已考虑外伸端板加劲肋的双向支承折减效应" : "按无加劲肋单向悬臂弯矩计算"));

            // EP-05: 梁翼缘与端板焊缝验算
            double aBeam = beam.GetAreaMm2();
            double aFlange = beam.B * beam.Tf;
            double fFlangeKn = gamma0 * (momentAbs * 1e3 / Math.Max(1.0, beam.H - beam.Tf) + Math.Abs(input.AxialKn) * aFlange / Math.Max(1.0, aBeam));
            if (input.IsFlangeFullPenetrationWeld)
            {
                double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, beam.Tf, input.WeldQualityGrade);
                double ftwAllow = ftw / gammaRE;
                double sigmaW = fFlangeKn * 1e3 / (beam.B * beam.Tf);
                result.Steps.Add(CreateStep(
                    "EP-05",
                    "焊缝连接",
                    "梁翼缘与端板全熔透对接焊缝验算",
                    "GB 50017-2017 11.2.1-1 / GB 50661-2011",
                    "σw = Ff / (bf·tf) ≤ ftw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Ff={0:F2}kN, bf={1:F1}mm, tf={2:F1}mm → σw={3:F2}MPa ≤ {4:F2}MPa (质量等级:{5})",
                        fFlangeKn, beam.B, beam.Tf, sigmaW, ftwAllow, input.WeldQualityGrade),
                    sigmaW,
                    ftwAllow,
                    "MPa",
                    "采用全熔透坡口对接焊缝"));
            }
            else
            {
                double hf = Math.Max(4.0, input.FlangeFilletLegMm);
                double he = 0.7 * hf;
                double lw = Math.Max(20.0, 2.0 * beam.B - beam.Tw - 4.0 * hf);
                double sigmaF = fFlangeKn * 1e3 / (he * lw);
                double allow = BetaFTransverse * ffw / gammaRE;
                result.Steps.Add(CreateStep(
                    "EP-05",
                    "焊缝连接",
                    "梁翼缘与端板围焊角焊缝验算",
                    "GB 50017-2017 11.2.2-2",
                    "σf = Ff / (0.7·hf·lw) ≤ βf·ffw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Ff={0:F2}kN, hf={1:F1}mm, lw={2:F1}mm → σf={3:F2}MPa ≤ 1.22×{4:F0}/{5:F2}={6:F2}MPa",
                        fFlangeKn, hf, lw, sigmaF, ffw, gammaRE, allow),
                    sigmaF,
                    allow,
                    "MPa",
                    "梁翼缘双面角焊缝，正面角焊缝 βf=1.22"));
            }

            // EP-06: 梁腹板与端板双面角焊缝验算
            double hfw = Math.Max(4.0, input.WebFilletLegMm);
            double accessDeduct = input.IsFlangeFullPenetrationWeld ? 2.0 * Math.Max(0.0, input.WeldAccessHoleRadiusMm) : 0.0;
            double lwWebSingle = Math.Max(40.0, beam.H - 2.0 * beam.Tf - accessDeduct - 2.0 * hfw);
            double tauWeb = gamma0 * shearAbs * 1e3 / (2.0 * 0.7 * hfw * lwWebSingle);
            double ffwAllow = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "EP-06",
                "焊缝连接",
                "梁腹板与端板双面角焊缝抗剪验算",
                "GB 50017-2017 11.2.2-1",
                "τf = γ0·V / (2·0.7·hfw·lw) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·V={0:F2}kN, hfw={1:F1}mm, lw={2:F1}mm (双面) → τf={3:F2}MPa ≤ {4:F2}MPa",
                    gamma0 * shearAbs, hfw, lwWebSingle, tauWeb, ffwAllow),
                tauWeb,
                ffwAllow,
                "MPa",
                input.IsFlangeFullPenetrationWeld ? "已扣除梁上下翼缘工艺孔长度" : "腹板净高双面角焊缝"));

            // EP-07: 柱节点域抗剪验算 (GB 50017-2017 12.3.3-1)
            double hc1 = Math.Max(40.0, col.H - 2.0 * col.Tf);
            double hb1 = Math.Max(40.0, beam.H - beam.Tf);
            double vpMm3 = hc1 * hb1 * col.Tw;
            double tauPanel = gamma0 * momentAbs * 1e6 / vpMm3;
            double panelAllow = (4.0 / 3.0) * colSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "EP-07",
                "柱节点域",
                "柱腹板节点域抗剪强度验算",
                "GB 50017-2017 12.3.3-1",
                "γ0·(Mb1+Mb2) / (hc1·hb1·twc) ≤ (4/3)·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·M={0:F2}kN·m, hc1={1:F1}mm, hb1={2:F1}mm, twc={3:F1}mm → τp={4:F2}MPa ≤ (4/3)×{5:F0}/{6:F2}={7:F2}MPa",
                    gamma0 * momentAbs, hc1, hb1, col.Tw, tauPanel, colSteel.Fv, gammaRE, panelAllow),
                tauPanel,
                panelAllow,
                "MPa",
                tauPanel > panelAllow ? "节点域抗剪不足，建议增设柱腹板补强板或加厚柱腹板" : "单侧梁端节点域满足规范抗剪要求"));

            // EP-08: 柱腹板局部受压与横向加劲肋验算 (GB 50017-2017 12.3.4)
            double compFlangeKn = gamma0 * (momentAbs * 1e3 / hb1 + Math.Max(0.0, -input.AxialKn) * aFlange / Math.Max(1.0, aBeam));
            double bec = beam.Tf + 2.0 * tp + 5.0 * col.Tf;
            double rWebCompKn = bec * col.Tw * colSteel.F / 1e3;
            double rStiffKn = 0.0;
            if (input.HasColumnWebStiffener)
            {
                double tSt = Math.Max(6.0, input.ColumnStiffenerThicknessMm);
                SteelStrengthValues stSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tSt);
                double bStEff = Math.Max(20.0, (col.B - col.Tw) * 0.5 - 15.0);
                rStiffKn = 2.0 * bStEff * tSt * stSteel.F / 1e3;
            }
            double rCompAllow = (rWebCompKn + rStiffKn) / gammaRE;

            result.Steps.Add(CreateStep(
                "EP-08",
                "柱节点域",
                "柱腹板局部受压及横向加劲肋验算",
                "GB 50017-2017 12.3.4 / 16G519",
                "Fc ≤ (bec·twc·fc + Ast·fst) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Fc={0:F2}kN, bec={1:F1}mm, Rwc={2:F2}kN, Rst={3:F2}kN → R/γRE={4:F2}kN",
                    compFlangeKn, bec, rWebCompKn, rStiffKn, rCompAllow),
                compFlangeKn,
                rCompAllow,
                "kN",
                input.HasColumnWebStiffener ? "已设置柱腹板成对横向加劲肋" : "未设置柱腹板横向加劲肋，仅由柱腹板承压"));

            // --- 零件与螺栓清单 ---
            var epHoles = new List<BoltHole2D>();
            int holeIdx = 1;
            foreach (double y in rowYs)
            {
                for (int c = 0; c < cols; c++)
                {
                    double x = cols == 1
                        ? bp * 0.5
                        : bp * 0.5 - gauge * 0.5 + c * (gauge / (cols - 1));
                    epHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), bolt.HoleDiameterMm, "B" + holeIdx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart("PL-1", "梁端板", input.PlateSteelGrade, tp, bp, hp, 1, epHoles));

            if (input.HasColumnWebStiffener)
            {
                double stW = Math.Round(Math.Max(30.0, (col.B - col.Tw) * 0.5), 1);
                double stL = Math.Round(hc1, 1);
                result.PlateParts.Add(CreateRectPlatePart("PL-2", "柱腹板横向加劲肋", input.PlateSteelGrade,
                    Math.Max(6.0, input.ColumnStiffenerThicknessMm), stW, stL, 4, new List<BoltHole2D>()));
            }

            if (input.IsExtendedEndPlate && input.HasEndPlateStiffener && extTop >= 30.0)
            {
                double ribSize = Math.Round(extTop, 1);
                int ribQty = extBot >= 30.0 ? 2 : 1;
                result.PlateParts.Add(CreateTrianglePlatePart("PL-3", "外伸端板加劲肋", input.PlateSteelGrade,
                    Math.Max(6.0, input.EndPlateStiffenerThicknessMm), ribSize, ribSize, ribQty));
            }

            double grip = tp + col.Tf;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, grip, totalBolts));
        }

        // =========================================================================
        // 2. 梁柱栓焊混合刚接 (BeamColumnWeldedBoltedMoment)
        // =========================================================================
        private static void CalculateBeamColumnWeldedBoltedMoment(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SectionProfile beam = EnsureSection(input.SecondarySection, 400, 200, 8, 13);

            SteelStrengthValues colSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, col.Tw);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            int totalBolts = rows * cols;

            double tp = Math.Max(6.0, input.PlateThicknessMm);
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm);
            double e1 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EdgeDistanceMm);
            double e2 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EndDistanceMm);
            double clearance = Math.Max(5.0, input.EndClearanceMm);

            double hp = Math.Max((rows - 1) * pitch + 2.0 * e2, input.PlateHeightMm);
            double bp = Math.Max(clearance + e1 + (cols - 1) * gauge + e1, input.PlateWidthMm);

            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            double aBeam = beam.GetAreaMm2();
            double aFlange = beam.B * beam.Tf;
            double aWeb = Math.Max(1.0, (beam.H - 2.0 * beam.Tf) * beam.Tw);

            // WB-01: 梁翼缘全熔透对接焊缝抗拉/抗压验算
            double hb1 = Math.Max(40.0, beam.H - beam.Tf);
            double fFlangeKn = gamma0 * (momentAbs * 1e3 / hb1 + Math.Abs(input.AxialKn) * aFlange / Math.Max(1.0, aBeam));
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, beam.Tf, input.WeldQualityGrade);
            double ftwAllow = ftw / gammaRE;
            double sigmaButt = fFlangeKn * 1e3 / (beam.B * beam.Tf);

            result.Steps.Add(CreateStep(
                "WB-01",
                "翼缘焊缝",
                "梁翼缘与柱翼缘全熔透对接焊缝验算",
                "GB 50017-2017 11.2.1-1 / GB 50661-2011",
                "σw = γ0·(M/(hb-tfb) + N·Af/A) / (bf·tf) ≤ ftw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Ff={0:F2}kN, bf={1:F1}mm, tf={2:F1}mm → σw={3:F2}MPa ≤ {4:F2}MPa (质量等级:{5})",
                    fFlangeKn, beam.B, beam.Tf, sigmaButt, ftwAllow, input.WeldQualityGrade),
                sigmaButt,
                ftwAllow,
                "MPa",
                "梁上下翼缘全熔透坡口对接焊缝承担弯矩与翼缘分配轴力"));

            // WB-02: 腹板剪力板偏心受剪群栓验算 (考虑极惯性矩 Σ(xi²+yi²))
            List<BoltHole2D> holes = BuildRectangularBoltGrid(
                startX: clearance + e1,
                startY: (hp - (rows - 1) * pitch) * 0.5,
                rows: rows,
                cols: cols,
                pitch: pitch,
                gauge: gauge,
                holeDia: bolt.HoleDiameterMm);

            double ex = holes.Average(h => h.X);
            double nWebKn = gamma0 * input.AxialKn * aWeb / Math.Max(1.0, aBeam);
            double vDesignKn = gamma0 * shearAbs;
            double mEccKnMm = vDesignKn * ex;
            EccentricBoltGroupResult groupRes = ComputeEccentricBoltGroup(holes, vDesignKn, nWebKn, mEccKnMm);

            double sumT = Math.Min(tp, beam.Tw);
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumT, Math.Max(1, input.FrictionFacesCount), gammaRE);

            result.Steps.Add(CreateStep(
                "WB-02",
                "螺栓群",
                "腹板剪力板高强螺栓偏心受剪群栓验算",
                cap.ShearClause + " / 11.4.4",
                "Nmax = √[(Vx + Me·yi/Σ(xi²+yi²))² + (Vy + Me·xi/Σ(xi²+yi²))²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "V={0:F2}kN, e={1:F1}mm, Me={2:F2}kN·m, Σ(xi²+yi²)={3:F0}mm², n={4} → Nmax={5:F2}kN ≤ {6:F2}kN",
                    vDesignKn, ex, mEccKnMm / 1e3, groupRes.PolarInertiaMm2, totalBolts, groupRes.MaxResultantKn, cap.ShearCapacityKn),
                groupRes.MaxResultantKn,
                cap.ShearCapacityKn,
                "kN",
                cap.ShearRemark));

            // WB-03: 剪力板净截面抗剪验算
            double aVn = Math.Max(10.0, (hp - rows * bolt.HoleDiameterMm) * tp);
            double tauNet = vDesignKn * 1e3 / aVn;
            double fvAllow = plateSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "WB-03",
                "剪力板",
                "剪力板净截面抗剪强度验算",
                "GB 50017-2017 6.1.2 / 11.4",
                "τn = γ0·V / [(hp - nr·d0)·tp] ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·V={0:F2}kN, hp={1:F1}mm, nr={2}, d0={3:F1}mm, tp={4:F1}mm, Avn={5:F0}mm² → τn={6:F2}MPa ≤ {7:F2}MPa",
                    vDesignKn, hp, rows, bolt.HoleDiameterMm, tp, aVn, tauNet, fvAllow),
                tauNet,
                fvAllow,
                "MPa",
                "扣除一列螺栓孔后的剪力板净抗剪截面"));

            // WB-04: 剪力板块剪破坏验算
            double topEdgeDist = hp - holes.Max(h => h.Y);
            double rightEdgeDist = Math.Max(10.0, bp - holes.Max(h => h.X));
            double lNv = Math.Max(10.0, (hp - topEdgeDist) - (rows - 0.5) * bolt.HoleDiameterMm);
            double lNt = Math.Max(10.0, rightEdgeDist + (cols - 1) * gauge - (cols - 0.5) * bolt.HoleDiameterMm);
            double aNv = lNv * tp;
            double aNt = lNt * tp;
            double vBlockAllowKn = (plateSteel.Fv * aNv + plateSteel.F * aNt) / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "WB-04",
                "剪力板",
                "剪力板块剪撕裂破坏验算",
                "GB 50017-2017 11.4.5 / 16G519",
                "γ0·V ≤ (fv·Anv + f·Ant) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Anv={0:F0}mm², Ant={1:F0}mm², fv={2:F0}MPa, f={3:F0}MPa → Vbs/γRE={4:F2}kN (需求 {5:F2}kN)",
                    aNv, aNt, plateSteel.Fv, plateSteel.F, vBlockAllowKn, vDesignKn),
                vDesignKn,
                vBlockAllowKn,
                "kN",
                "按竖向净受剪面与底部水平净受拉面联合抗撕裂验算"));

            // WB-05: 剪力板与柱翼缘双面角焊缝验算
            double hfw = Math.Max(4.0, input.WebFilletLegMm);
            double he = 0.7 * hfw;
            double lw = Math.Max(40.0, hp - 2.0 * hfw);
            double tauW = vDesignKn * 1e3 / (2.0 * he * lw);
            double sigmaW = (6.0 * mEccKnMm * 1e3 / (2.0 * he * lw * lw)) + Math.Abs(nWebKn) * 1e3 / (2.0 * he * lw);
            double sigmaEq = Math.Sqrt(Math.Pow(sigmaW / BetaFTransverse, 2) + tauW * tauW);
            double ffwAllow = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "WB-05",
                "焊缝连接",
                "剪力板与柱翼缘双面角焊缝弯剪复合验算",
                "GB 50017-2017 11.2.2-1 / 11.2.2-3",
                "√[(σf/βf)² + τf²] ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "hfw={0:F1}mm, lw={1:F1}mm(双面), σf={2:F2}MPa, τf={3:F2}MPa → σeq={4:F2}MPa ≤ {5:F2}MPa",
                    hfw, lw, sigmaW, tauW, sigmaEq, ffwAllow),
                sigmaEq,
                ffwAllow,
                "MPa",
                "计入剪力偏心弯矩 Me 与剪力 V 的折算应力"));

            // WB-06: 柱节点域抗剪验算
            double hc1 = Math.Max(40.0, col.H - 2.0 * col.Tf);
            double tauPanel = gamma0 * momentAbs * 1e6 / (hc1 * hb1 * col.Tw);
            double panelAllow = (4.0 / 3.0) * colSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "WB-06",
                "柱节点域",
                "柱腹板节点域抗剪强度验算",
                "GB 50017-2017 12.3.3-1",
                "γ0·M / (hc1·hb1·twc) ≤ (4/3)·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·M={0:F2}kN·m, hc1={1:F1}mm, hb1={2:F1}mm, twc={3:F1}mm → τp={4:F2}MPa ≤ {5:F2}MPa",
                    gamma0 * momentAbs, hc1, hb1, col.Tw, tauPanel, panelAllow),
                tauPanel,
                panelAllow,
                "MPa",
                tauPanel > panelAllow ? "节点域腹板厚度不足，需加厚或增设贴板" : "满足 GB 50017 节点域抗剪要求"));

            // --- 零件与螺栓清单 ---
            result.PlateParts.Add(CreateRectPlatePart("PL-1", "腹板剪力板", input.PlateSteelGrade, tp, bp, hp, 1, holes));

            if (input.HasColumnWebStiffener)
            {
                double stW = Math.Round(Math.Max(30.0, (col.B - col.Tw) * 0.5), 1);
                result.PlateParts.Add(CreateRectPlatePart("PL-2", "柱腹板横向加劲肋", input.PlateSteelGrade,
                    Math.Max(6.0, input.ColumnStiffenerThicknessMm), stW, Math.Round(hc1, 1), 4, new List<BoltHole2D>()));
            }

            double grip = tp + beam.Tw;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, grip, totalBolts));
        }

        // =========================================================================
        // 3. 主梁次梁剪力板高强螺栓铰接 (BeamToBeamShearPlate)
        // =========================================================================
        private static void CalculateBeamToBeamShearPlate(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile secBeam = EnsureSection(input.SecondarySection, 350, 175, 7, 11);

            SteelStrengthValues secSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, secBeam.Tw);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            int totalBolts = rows * cols;

            double tp = Math.Max(6.0, input.PlateThicknessMm);
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm);
            double e1 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EdgeDistanceMm);
            double e2 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EndDistanceMm);
            double clearance = Math.Max(10.0, input.EndClearanceMm);

            double hp = Math.Max((rows - 1) * pitch + 2.0 * e2, input.PlateHeightMm);
            double bp = Math.Max(clearance + e1 + (cols - 1) * gauge + e1, input.PlateWidthMm);
            double vDesignKn = gamma0 * Math.Abs(input.ShearKn);

            List<BoltHole2D> holes = BuildRectangularBoltGrid(
                startX: clearance + e1,
                startY: (hp - (rows - 1) * pitch) * 0.5,
                rows: rows,
                cols: cols,
                pitch: pitch,
                gauge: gauge,
                holeDia: bolt.HoleDiameterMm);

            double ex = holes.Average(h => h.X);
            double mEccKnMm = vDesignKn * ex;
            EccentricBoltGroupResult groupRes = ComputeEccentricBoltGroup(holes, vDesignKn, gamma0 * input.AxialKn, mEccKnMm);

            double sumT = Math.Min(tp, secBeam.Tw);
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumT, Math.Max(1, input.FrictionFacesCount), gammaRE);

            // BB-01: 偏心剪力下群栓最不利螺栓抗剪/承压验算
            result.Steps.Add(CreateStep(
                "BB-01",
                "螺栓群",
                "偏心剪力下最不利螺栓抗剪与承压验算",
                cap.ShearClause + " / 11.4.4",
                "Nmax = √[(Me·yi/Ip + Nx)² + (V/n + Me·xi/Ip)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·V={0:F2}kN, e={1:F1}mm, Me={2:F2}kN·m, Ip={3:F0}mm², n={4} → Nmax={5:F2}kN ≤ {6:F2}kN",
                    vDesignKn, ex, mEccKnMm / 1e3, groupRes.PolarInertiaMm2, totalBolts, groupRes.MaxResultantKn, cap.ShearCapacityKn),
                groupRes.MaxResultantKn,
                cap.ShearCapacityKn,
                "kN",
                cap.ShearRemark));

            // BB-02: 剪力板毛截面与净截面抗剪验算
            double aVg = hp * tp;
            double aVn = Math.Max(10.0, (hp - rows * bolt.HoleDiameterMm) * tp);
            double tauGross = vDesignKn * 1e3 / aVg;
            double tauNet = vDesignKn * 1e3 / aVn;
            double fvAllow = plateSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "BB-02",
                "剪力板",
                "剪力板毛截面与净截面抗剪强度验算",
                "GB 50017-2017 6.1.2 / 11.4",
                "τn = γ0·V / [(hp - nr·d0)·tp] ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Avg={0:F0}mm² (τg={1:F2}MPa), Avn={2:F0}mm² (τn={3:F2}MPa) ≤ {4:F2}MPa",
                    aVg, tauGross, aVn, tauNet, fvAllow),
                tauNet,
                fvAllow,
                "MPa",
                "净截面抗剪控制设计"));

            // BB-03: 剪力板块剪破坏验算
            double topEdgeDist = hp - holes.Max(h => h.Y);
            double rightEdgeDist = Math.Max(10.0, bp - holes.Max(h => h.X));
            double aNv = Math.Max(10.0, (hp - topEdgeDist) - (rows - 0.5) * bolt.HoleDiameterMm) * tp;
            double aNt = Math.Max(10.0, rightEdgeDist + (cols - 1) * gauge - (cols - 0.5) * bolt.HoleDiameterMm) * tp;
            double vBlockAllowKn = (plateSteel.Fv * aNv + plateSteel.F * aNt) / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "BB-03",
                "剪力板",
                "剪力板块剪破坏验算",
                "GB 50017-2017 11.4.5 / 16G519",
                "γ0·V ≤ (fv·Anv + f·Ant) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Anv={0:F0}mm², Ant={1:F0}mm² → Vbs/γRE={2:F2}kN (需求 {3:F2}kN)",
                    aNv, aNt, vBlockAllowKn, vDesignKn),
                vDesignKn,
                vBlockAllowKn,
                "kN",
                "剪力板孔列受剪+底边受拉块剪破坏模式"));

            // BB-04: 剪力板与主梁腹板双面角焊缝验算
            double hfw = Math.Max(4.0, input.WebFilletLegMm);
            double he = 0.7 * hfw;
            double lw = Math.Max(40.0, hp - 2.0 * hfw);
            double tauW = vDesignKn * 1e3 / (2.0 * he * lw);
            double sigmaW = 6.0 * mEccKnMm * 1e3 / (2.0 * he * lw * lw);
            double sigmaEq = Math.Sqrt(Math.Pow(sigmaW / BetaFTransverse, 2) + tauW * tauW);
            double ffwAllow = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "BB-04",
                "焊缝连接",
                "剪力板与主梁腹板双面角焊缝验算",
                "GB 50017-2017 11.2.2-1 / 11.2.2-3",
                "√[(σf/βf)² + τf²] ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "hfw={0:F1}mm, lw={1:F1}mm(双面), σf={2:F2}MPa, τf={3:F2}MPa → σeq={4:F2}MPa ≤ {5:F2}MPa",
                    hfw, lw, sigmaW, tauW, sigmaEq, ffwAllow),
                sigmaEq,
                ffwAllow,
                "MPa",
                "主梁腹板单侧剪力板双面角焊缝"));

            // BB-05: 次梁翼缘切角（Cope）削弱截面抗剪验算
            double dTop = input.HasTopCope ? Math.Max(0.0, input.TopCopeDepthMm) : 0.0;
            double dBot = input.HasBottomCope ? Math.Max(0.0, input.BottomCopeDepthMm) : 0.0;
            double hCope = Math.Max(40.0, secBeam.H - dTop - dBot);
            double aWebCope = hCope * secBeam.Tw;
            double tauCope = vDesignKn * 1e3 / aWebCope;
            double fvSecAllow = secSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "BB-05",
                "次梁切角",
                "次梁翼缘切角（Cope）削弱截面抗剪验算",
                "GB 50017-2017 6.1.2 / 16G519",
                "τcope = γ0·V / (hcope·twb) ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "h={0:F1}mm, 上切深={1:F1}mm, 下切深={2:F1}mm → hcope={3:F1}mm, Aw={4:F0}mm², τ={5:F2}MPa ≤ {6:F2}MPa",
                    secBeam.H, dTop, dBot, hCope, aWebCope, tauCope, fvSecAllow),
                tauCope,
                fvSecAllow,
                "MPa",
                (input.HasTopCope || input.HasBottomCope) ? "按切角后剩余腹板净高验算" : "次梁未切角，按全腹板高度验算"));

            // BB-06: 次梁翼缘切角（Cope）削弱截面抗弯验算
            double cLen = Math.Max(
                input.HasTopCope ? Math.Max(0.0, input.TopCopeLengthMm) : 0.0,
                input.HasBottomCope ? Math.Max(0.0, input.BottomCopeLengthMm) : 0.0);
            double leverArmMm = (input.HasTopCope || input.HasBottomCope) ? (cLen + clearance) : ex;
            double mCopeKnM = vDesignKn * leverArmMm / 1e3;
            double wCopeMm3 = ComputeCopedSectionModulusMm3(secBeam, input.HasTopCope, dTop, input.HasBottomCope, dBot);
            double sigmaCope = mCopeKnM * 1e6 / Math.Max(1.0, wCopeMm3);
            double fSecAllow = secSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "BB-06",
                "次梁切角",
                "次梁翼缘切角根部削弱截面抗弯验算",
                "GB 50017-2017 6.1.1 / 16G519",
                "σcope = γ0·V·(c + c0) / Wcope ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "力臂={0:F1}mm, Mcope={1:F2}kN·m, Wcope={2:F0}mm³ → σcope={3:F2}MPa ≤ {4:F2}MPa",
                    leverArmMm, mCopeKnM, wCopeMm3, sigmaCope, fSecAllow),
                sigmaCope,
                fSecAllow,
                "MPa",
                (input.HasTopCope && input.HasBottomCope)
                    ? "双翼缘切角，按矩形腹板截面计算 Wcope"
                    : ((input.HasTopCope || input.HasBottomCope) ? "单翼缘切角，按 T 形削弱截面计算最小抵抗矩 Wcope" : "无切角，按完整 H 截面抵抗矩验算")));

            // --- 零件与螺栓清单 ---
            result.PlateParts.Add(CreateRectPlatePart("PL-1", "主次梁剪力板", input.PlateSteelGrade, tp, bp, hp, 1, holes));

            double grip = tp + secBeam.Tw;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, grip, totalBolts));
        }

        // =========================================================================
        // 4. 支撑节点板连接 (BraceGussetPlate)
        // =========================================================================
        private static void CalculateBraceGussetPlate(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile brace = EnsureSection(input.SecondarySection, 150, 150, 10, 10);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            int totalBolts = rows * cols;

            double tg = Math.Max(8.0, input.PlateThicknessMm);
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm);
            double e1 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EdgeDistanceMm);
            double e2 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EndDistanceMm);

            double bg = Math.Max(260.0, input.PlateWidthMm);
            double hg = Math.Max(260.0, input.PlateHeightMm);
            double thetaDeg = Math.Max(15.0, Math.Min(75.0, input.IntersectionAngleDeg));
            double thetaRad = thetaDeg * Math.PI / 180.0;

            double nRawKn = Math.Abs(input.AxialKn) > 1e-6 ? input.AxialKn : input.ShearKn;
            double nDesignKn = gamma0 * Math.Abs(nRawKn);
            bool isCompression = nRawKn < 0.0;

            // BG-01: 支撑轴力下螺栓群抗剪与孔壁承压验算
            int nf = Math.Max(1, input.FrictionFacesCount);
            double sumT = Math.Min(tg, nf >= 2 ? 2.0 * brace.Tw : brace.Tw);
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumT, nf, gammaRE);
            double nvPerBolt = nDesignKn / totalBolts;

            result.Steps.Add(CreateStep(
                "BG-01",
                "螺栓群",
                "支撑轴力下螺栓群抗剪与孔壁承压验算",
                cap.ShearClause,
                "Nv = γ0·|N| / n ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·|N|={0:F2}kN, n={1} ({2}×{3}), nf={4} → Nv={5:F2}kN ≤ {6:F2}kN ({7})",
                    nDesignKn, totalBolts, rows, cols, nf, nvPerBolt, cap.ShearCapacityKn, cap.ShearDetail),
                nvPerBolt,
                cap.ShearCapacityKn,
                "kN",
                cap.ShearRemark));

            // BG-02: Whitmore 有效宽度毛截面屈服验算（30°扩散角）
            double lb = (rows - 1) * pitch;
            double gTot = (cols - 1) * gauge;
            double whitmoreW = gTot + 2.0 * lb * Math.Tan(30.0 * Math.PI / 180.0);
            double nYieldAllowKn = whitmoreW * tg * plateSteel.F / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "BG-02",
                "节点板",
                "节点板 Whitmore 有效宽度毛截面屈服验算",
                "GB 50017-2017 11.6 / 16G519",
                "bw = (nc-1)·g + 2·Lb·tan30°, γ0·|N| ≤ bw·tg·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lb={0:F1}mm, gtot={1:F1}mm → bw={2:F1}mm, tg={3:F1}mm, f={4:F0}MPa → Nyg/γRE={5:F2}kN",
                    lb, gTot, whitmoreW, tg, plateSteel.F, nYieldAllowKn),
                nDesignKn,
                nYieldAllowKn,
                "kN",
                "按螺栓首排向后 30° 应力扩散角确定有效宽度 bw"));

            // BG-03: Whitmore 净截面受拉断裂验算
            double whitmoreNetW = Math.Max(10.0, whitmoreW - cols * bolt.HoleDiameterMm);
            double nNetAllowKn = whitmoreNetW * tg * plateSteel.F / 1e3 / gammaRE;
            double nTensDemandKn = isCompression ? 0.0 : nDesignKn;

            result.Steps.Add(CreateStep(
                "BG-03",
                "节点板",
                "节点板 Whitmore 净截面受拉强度验算",
                "GB 50017-2017 7.1.1 / 11.6",
                "γ0·Nt ≤ (bw - nc·d0)·tg·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "bwn={0:F1}mm, An={1:F0}mm², f={2:F0}MPa → Nn/γRE={3:F2}kN (受拉需求 {4:F2}kN)",
                    whitmoreNetW, whitmoreNetW * tg, plateSteel.F, nNetAllowKn, nTensDemandKn),
                nTensDemandKn,
                nNetAllowKn,
                "kN",
                isCompression ? "当前为受压工况，已校核净截面抗拉储备" : "受拉工况控制净截面强度"));

            // BG-04: 节点板块剪破坏验算
            double lNv = 2.0 * Math.Max(10.0, e2 + (rows - 1) * pitch - (rows - 0.5) * bolt.HoleDiameterMm);
            double lNt = cols > 1
                ? Math.Max(10.0, (cols - 1) * gauge - (cols - 1) * bolt.HoleDiameterMm)
                : Math.Max(10.0, e1 - 0.5 * bolt.HoleDiameterMm);
            double aNv = lNv * tg;
            double aNt = lNt * tg;
            double nBlockAllowKn = (plateSteel.Fv * aNv + plateSteel.F * aNt) / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "BG-04",
                "节点板",
                "节点板块剪撕裂破坏验算",
                "GB 50017-2017 11.4.5 / 16G519",
                "γ0·|N| ≤ (fv·Anv + f·Ant) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lnv={0:F1}mm (Anv={1:F0}mm²), Lnt={2:F1}mm (Ant={3:F0}mm²) → Nbs/γRE={4:F2}kN",
                    lNv, aNv, lNt, aNt, nBlockAllowKn),
                nDesignKn,
                nBlockAllowKn,
                "kN",
                "双排纵剪面与端排横拉面联合抗撕裂"));

            // BG-05: 节点板受压局部稳定验算（长细比折减 φ）
            double freeLenMm = Math.Max(60.0, Math.Min(bg, hg) * 0.45);
            double kFactor = 1.2; // 悬臂/无侧向支承节点板计算长度系数
            double radiusGyr = tg / Math.Sqrt(12.0);
            double lambda = kFactor * freeLenMm / radiusGyr;
            double phi = ComputeBucklingFactorClassB(lambda, plateSteel.Fy);
            double nStabAllowKn = phi * whitmoreW * tg * plateSteel.F / 1e3 / gammaRE;
            double nCompDemandKn = isCompression ? nDesignKn : 0.0;

            result.Steps.Add(CreateStep(
                "BG-05",
                "节点板稳定",
                "受压节点板局部稳定验算（长细比折减 φ）",
                "GB 50017-2017 7.2.1 / 附录D",
                "λ = K·Lc / (tg/√12), γ0·Nc ≤ φ·bw·tg·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "K={0:F2}, Lc={1:F1}mm, i={2:F2}mm → λ={3:F1}, φ={4:F3} → Ncr/γRE={5:F2}kN (受压需求 {6:F2}kN)",
                    kFactor, freeLenMm, radiusGyr, lambda, phi, nStabAllowKn, nCompDemandKn),
                nCompDemandKn,
                nStabAllowKn,
                "kN",
                isCompression ? "按 GB 50017 b 类截面查算轴心受压稳定系数 φ" : "当前为受拉工况，已校核受压稳定储备"));

            // BG-06: 节点板与主构件连接双面角焊缝验算
            double hfw = Math.Max(4.0, input.WebFilletLegMm);
            double he = 0.7 * hfw;
            double lw = Math.Max(60.0, Math.Max(bg, hg) - 2.0 * hfw);
            double vWeldKn = nDesignKn * Math.Cos(thetaRad);
            double nWeldKn = nDesignKn * Math.Sin(thetaRad);
            double tauW = vWeldKn * 1e3 / (2.0 * he * lw);
            double sigmaW = nWeldKn * 1e3 / (2.0 * he * lw);
            double sigmaEq = Math.Sqrt(Math.Pow(sigmaW / BetaFTransverse, 2) + tauW * tauW);
            double ffwAllow = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "BG-06",
                "焊缝连接",
                "节点板与主构件双面角焊缝复合应力验算",
                "GB 50017-2017 11.2.2-1 / 11.2.2-3",
                "√[(σf/βf)² + τf²] ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "θ={0:F1}°, Vw={1:F2}kN, Nw={2:F2}kN, hfw={3:F1}mm, lw={4:F1}mm(双面) → σf={5:F2}MPa, τf={6:F2}MPa, σeq={7:F2}MPa ≤ {8:F2}MPa",
                    thetaDeg, vWeldKn, nWeldKn, hfw, lw, sigmaW, tauW, sigmaEq, ffwAllow),
                sigmaEq,
                ffwAllow,
                "MPa",
                "支撑轴力沿主构件焊缝分解为平行剪力与垂直拉力"));

            // --- 零件与螺栓清单（五边形切角节点板 + 沿支撑倾角排列螺栓孔） ---
            double chamferX = Math.Round(bg * 0.35, 1);
            double chamferY = Math.Round(hg * 0.35, 1);
            var outline = new List<Point2D>
            {
                new Point2D(0, 0),
                new Point2D(bg, 0),
                new Point2D(bg, chamferY),
                new Point2D(chamferX, hg),
                new Point2D(0, hg)
            };

            var gussetHoles = new List<BoltHole2D>();
            double cosT = Math.Cos(thetaRad);
            double sinT = Math.Sin(thetaRad);
            double baseX = bg * 0.35;
            double baseY = hg * 0.35;
            int idx = 1;
            for (int r = 0; r < rows; r++)
            {
                double along = r * pitch;
                for (int c = 0; c < cols; c++)
                {
                    double across = (c - (cols - 1) * 0.5) * gauge;
                    double hx = baseX + along * cosT - across * sinT;
                    double hy = baseY + along * sinT + across * cosT;
                    hx = Math.Max(e1, Math.Min(bg - e1, hx));
                    hy = Math.Max(e1, Math.Min(hg - e1, hy));
                    gussetHoles.Add(new BoltHole2D(Math.Round(hx, 1), Math.Round(hy, 1), bolt.HoleDiameterMm, "B" + idx++));
                }
            }

            result.PlateParts.Add(CreatePolygonPlatePart("PL-1", "支撑节点板", input.PlateSteelGrade, tg, bg, hg, 1, outline, gussetHoles));

            double grip = tg + (nf >= 2 ? 2.0 * brace.Tw : brace.Tw);
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, grip, totalBolts));
        }

        // =========================================================================
        // 5. 梁现场高强螺栓拼接 (BeamSpliceBolted)
        // =========================================================================
        private static void CalculateBeamSpliceBolted(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile beam = EnsureSection(input.MainSection, 400, 200, 8, 13);
            SteelStrengthValues beamSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, beam.Tf);
            SteelStrengthValues flangePlateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.FlangeSplicePlateThicknessMm);
            SteelStrengthValues webPlateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            double hw = Math.Max(40.0, beam.H - 2.0 * beam.Tf);
            double iWeb = beam.Tw * Math.Pow(hw, 3) / 12.0;
            double iFlange = 2.0 * (beam.B * Math.Pow(beam.Tf, 3) / 12.0 + beam.B * beam.Tf * Math.Pow((beam.H - beam.Tf) * 0.5, 2));
            double iTotal = Math.Max(1.0, iWeb + iFlange);

            double aWeb = hw * beam.Tw;
            double aFlange = 2.0 * beam.B * beam.Tf;
            double aTotal = Math.Max(1.0, aWeb + aFlange);

            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            double mFlangeKnM = momentAbs * (iFlange / iTotal);
            double mWebKnM = momentAbs * (iWeb / iTotal);
            double nFlangeKn = input.AxialKn * (aFlange / aTotal);
            double nWebKn = input.AxialKn * (aWeb / aTotal);

            // 单侧翼缘拉力/压力设计值
            double fSingleFlangeKn = gamma0 * (mFlangeKnM * 1e3 / Math.Max(1.0, beam.H - beam.Tf) + Math.Abs(nFlangeKn) * 0.5);
            double beamFlangeCapKn = beam.B * beam.Tf * beamSteel.F / 1e3 / gammaRE;

            // BS-01: 弯矩与轴力向翼缘与腹板分配
            result.Steps.Add(CreateStep(
                "BS-01",
                "内力分配",
                "弯矩与轴力向翼缘和腹板分配及翼缘强度校核",
                "GB 50017-2017 11.4 / 16G519",
                "Mf = M·If/Ix, Mw = M·Iw/Ix, Ff = γ0·(Mf/(h-tf) + |Nf|/2)",
                string.Format(CultureInfo.InvariantCulture,
                    "If/Ix={0:P1}, Iw/Ix={1:P1} → Mf={2:F2}kN·m, Mw={3:F2}kN·m, Ff={4:F2}kN ≤ 梁翼缘承载力 {5:F2}kN",
                    iFlange / iTotal, iWeb / iTotal, mFlangeKnM, mWebKnM, fSingleFlangeKn, beamFlangeCapKn),
                fSingleFlangeKn,
                beamFlangeCapKn,
                "kN",
                "按翼缘与腹板惯性矩比例分配弯矩、按面积比例分配轴力"));

            // BS-02: 翼缘双面拼接板高强螺栓抗剪/承压验算
            int fRows = Math.Max(2, input.FlangeBoltRowsPerSide);
            int fCols = Math.Max(2, input.FlangeBoltColumns);
            int fBoltsPerSide = fRows * fCols;
            double tsf = Math.Max(6.0, input.FlangeSplicePlateThicknessMm);
            double bsf = Math.Max(beam.B * 0.85, input.FlangeSplicePlateWidthMm);
            double lsf = Math.Max(2.0 * (fRows * input.BoltPitchMm + input.EndDistanceMm) + input.EndClearanceMm, input.FlangeSplicePlateLengthMm);

            double sumTFlange = Math.Min(beam.Tf, 2.0 * tsf);
            BoltCapacityInfo capFlange = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumTFlange, 2, gammaRE);
            double nvFlange = fSingleFlangeKn / fBoltsPerSide;

            result.Steps.Add(CreateStep(
                "BS-02",
                "翼缘拼接",
                "翼缘双面拼接板高强螺栓抗剪/承压验算",
                capFlange.ShearClause,
                "Nvf = Ff / nf_side ≤ Nvb / γRE (双剪 nf=2)",
                string.Format(CultureInfo.InvariantCulture,
                    "Ff={0:F2}kN, 单侧栓数={1} ({2}×{3}), 双剪面 → Nvf={4:F2}kN ≤ {5:F2}kN ({6})",
                    fSingleFlangeKn, fBoltsPerSide, fRows, fCols, nvFlange, capFlange.ShearCapacityKn, capFlange.ShearDetail),
                nvFlange,
                capFlange.ShearCapacityKn,
                "kN",
                capFlange.ShearRemark));

            // BS-03: 翼缘拼接板净截面受拉验算
            double innerHalfW = Math.Max(30.0, (bsf - beam.Tw - 24.0) * 0.5);
            double grossFlangeSpliceWidth = bsf + 2.0 * innerHalfW;
            double netFlangeSpliceArea = Math.Max(10.0, (grossFlangeSpliceWidth - 2.0 * fCols * bolt.HoleDiameterMm) * tsf);
            double flangeSpliceCapKn = netFlangeSpliceArea * flangePlateSteel.F / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "BS-03",
                "翼缘拼接",
                "翼缘双面拼接板净截面受拉强度验算",
                "GB 50017-2017 7.1.1 / 11.4.2-4",
                "Ff ≤ An,sf·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "外板宽={0:F1}mm, 内板宽=2×{1:F1}mm, tsf={2:F1}mm, An={3:F0}mm² → Nn/γRE={4:F2}kN (需求 {5:F2}kN)",
                    bsf, innerHalfW, tsf, netFlangeSpliceArea, flangeSpliceCapKn, fSingleFlangeKn),
                fSingleFlangeKn,
                flangeSpliceCapKn,
                "kN",
                "计入外侧整板与内侧分肢拼接板净截面积"));

            // BS-04: 腹板双面拼接板群栓偏心受剪验算
            int wRows = Math.Max(2, input.BoltRows);
            int wCols = Math.Max(1, input.BoltColumns);
            int wBoltsPerSide = wRows * wCols;
            double tsw = Math.Max(6.0, input.PlateThicknessMm);
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm);
            double e2 = Math.Max(bolt.HoleDiameterMm * 1.5, input.EndDistanceMm);
            double clearance = Math.Max(10.0, input.EndClearanceMm);

            double hsw = Math.Max((wRows - 1) * pitch + 2.0 * e2, Math.Min(hw - 20.0, input.PlateHeightMm));
            double bsw = Math.Max(clearance + 2.0 * (2.0 * e2 + (wCols - 1) * gauge), input.PlateWidthMm);

            List<BoltHole2D> webSideHoles = BuildRectangularBoltGrid(
                startX: clearance * 0.5 + e2,
                startY: (hsw - (wRows - 1) * pitch) * 0.5,
                rows: wRows,
                cols: wCols,
                pitch: pitch,
                gauge: gauge,
                holeDia: bolt.HoleDiameterMm);

            double exWeb = webSideHoles.Average(h => h.X);
            double vDesignKn = gamma0 * shearAbs;
            double mWebTotalKnMm = gamma0 * mWebKnM * 1e3 + vDesignKn * exWeb;
            EccentricBoltGroupResult webGroupRes = ComputeEccentricBoltGroup(webSideHoles, vDesignKn, gamma0 * nWebKn, mWebTotalKnMm);

            double sumTWeb = Math.Min(beam.Tw, 2.0 * tsw);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, sumTWeb, 2, gammaRE);

            result.Steps.Add(CreateStep(
                "BS-04",
                "腹板拼接",
                "腹板双面拼接板群栓偏心受剪验算",
                capWeb.ShearClause + " / 11.4.4",
                "Nmax = √[(Vx + Mw,tot·yi/Ip)² + (Vy + Mw,tot·xi/Ip)²] ≤ Nvb / γRE (双剪)",
                string.Format(CultureInfo.InvariantCulture,
                    "Mw={0:F2}kN·m, V·e={1:F2}kN·m, Mw,tot={2:F2}kN·m, Ip={3:F0}mm² → Nmax={4:F2}kN ≤ {5:F2}kN",
                    gamma0 * mWebKnM, vDesignKn * exWeb / 1e3, mWebTotalKnMm / 1e3, webGroupRes.PolarInertiaMm2, webGroupRes.MaxResultantKn, capWeb.ShearCapacityKn),
                webGroupRes.MaxResultantKn,
                capWeb.ShearCapacityKn,
                "kN",
                "单侧腹板螺栓群同时承担腹板分配弯矩 Mw 与剪力偏心矩 V·e"));

            // BS-05: 腹板拼接板净截面抗剪验算
            double aSwNet = Math.Max(10.0, 2.0 * (hsw - wRows * bolt.HoleDiameterMm) * tsw);
            double tauSw = vDesignKn * 1e3 / aSwNet;
            double fvSwAllow = webPlateSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "BS-05",
                "腹板拼接",
                "腹板双面拼接板净截面抗剪强度验算",
                "GB 50017-2017 6.1.2",
                "τsw = γ0·V / [2·(hsw - nr·d0)·tsw] ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·V={0:F2}kN, hsw={1:F1}mm, tsw={2:F1}mm(双面), Avn={3:F0}mm² → τsw={4:F2}MPa ≤ {5:F2}MPa",
                    vDesignKn, hsw, tsw, aSwNet, tauSw, fvSwAllow),
                tauSw,
                fvSwAllow,
                "MPa",
                "双面腹板拼接板净截面共同抗剪"));

            // BS-06: 腹板拼接板净截面受弯验算
            double yMid = hsw * 0.5;
            double sumHoleY2 = 0.0;
            for (int r = 0; r < wRows; r++)
            {
                double yr = ((hsw - (wRows - 1) * pitch) * 0.5 + r * pitch) - yMid;
                sumHoleY2 += bolt.HoleDiameterMm * tsw * yr * yr;
            }
            double iSwNet = Math.Max(100.0, 2.0 * (tsw * Math.Pow(hsw, 3) / 12.0 - sumHoleY2));
            double wSwNet = iSwNet / (hsw * 0.5);
            double sigmaSw = gamma0 * mWebKnM * 1e6 / wSwNet;
            double fSwAllow = webPlateSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "BS-06",
                "腹板拼接",
                "腹板双面拼接板净截面受弯强度验算",
                "GB 50017-2017 6.1.1",
                "σsw = γ0·Mw / Wsw,n ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "γ0·Mw={0:F2}kN·m, Wsw,n={1:F0}mm³ → σsw={2:F2}MPa ≤ {3:F2}MPa",
                    gamma0 * mWebKnM, wSwNet, sigmaSw, fSwAllow),
                sigmaSw,
                fSwAllow,
                "MPa",
                "扣除一列螺栓孔后的双面拼接板净截面抗弯抵抗矩"));

            // --- 零件与螺栓清单 ---
            var outerFlangeHoles = BuildSymmetricSpliceHoles(lsf, bsf, fRows, fCols, pitch, Math.Min(gauge, bsf - 2.0 * e2), clearance, e2, bolt.HoleDiameterMm);
            result.PlateParts.Add(CreateRectPlatePart("PL-1", "翼缘外拼接板", input.PlateSteelGrade, tsf, bsf, lsf, 2, outerFlangeHoles));

            int innerCols = Math.Max(1, fCols / 2);
            var innerFlangeHoles = BuildSymmetricSpliceHoles(lsf, innerHalfW, fRows, innerCols, pitch, Math.Max(0.0, innerHalfW - 2.0 * e2), clearance, e2, bolt.HoleDiameterMm);
            result.PlateParts.Add(CreateRectPlatePart("PL-2", "翼缘内拼接板", input.PlateSteelGrade, tsf, Math.Round(innerHalfW, 1), lsf, 4, innerFlangeHoles));

            var fullWebHoles = BuildSymmetricWebSpliceHoles(bsw, hsw, wRows, wCols, pitch, gauge, clearance, e2, bolt.HoleDiameterMm);
            result.PlateParts.Add(CreateRectPlatePart("PL-3", "腹板双面拼接板", input.PlateSteelGrade, tsw, bsw, hsw, 2, fullWebHoles));

            double flangeGrip = beam.Tf + 2.0 * tsf;
            double webGrip = beam.Tw + 2.0 * tsw;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, flangeGrip, 4 * fBoltsPerSide));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, webGrip, 2 * wBoltsPerSide));
        }

        // =========================================================================
        // 6. 外露式柱脚深化节点 (ColumnBasePlate)
        // =========================================================================
        private static void CalculateColumnBasePlate(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);

            double tp = Math.Max(12.0, input.PlateThicknessMm);
            double bp = Math.Max(col.B + 80.0, input.PlateWidthMm);
            double lp = Math.Max(col.H + 80.0, input.PlateHeightMm);
            double bf = Math.Max(bp, input.FoundationWidthMm);
            double lf = Math.Max(lp, input.FoundationLengthMm);

            // 约定：AxialKn 正为受拉，负为受压
            double nCompKn = Math.Max(0.0, -input.AxialKn);
            double nTensKn = Math.Max(0.0, input.AxialKn);
            double mAbsKnM = Math.Abs(input.MomentKnM);
            double vAbsKn = Math.Abs(input.ShearKn);

            // CB-01: 基础混凝土局部承压最大压应力验算 (GB 50017-2017 12.7.2)
            double al = bp * lp;
            double ab = bf * lf;
            double betaL = Math.Min(2.0, Math.Max(1.0, Math.Sqrt(ab / Math.Max(1.0, al))));
            double fcLocalAllow = betaL * fc / gammaRE;

            double anchorEdge = Math.Max(45.0, Math.Min(input.EndDistanceMm, lp * 0.2));
            double ya = Math.Max(20.0, lp * 0.5 - anchorEdge);

            double pMaxMpa;
            double anchorTensionGroupKn = 0.0;
            string pressureMode;
            double e0Mm = nCompKn > 1e-6 ? (mAbsKnM * 1e3 / nCompKn) : (mAbsKnM > 1e-6 ? 1e9 : 0.0);

            if (nTensKn > 0.0)
            {
                // 净受拉 + 弯矩工况：底板仅局部受压或全截面受拉
                double cx = lp / 3.0;
                double denom = ya + lp * 0.5 - cx / 3.0;
                double ccKn = Math.Max(0.0, (gamma0 * mAbsKnM * 1e3 - gamma0 * nTensKn * ya) / Math.Max(1.0, denom));
                pMaxMpa = ccKn > 0.0 ? (2.0 * ccKn * 1e3 / (bp * cx)) : 0.0;
                anchorTensionGroupKn = Math.Max(gamma0 * nTensKn * 0.5, ccKn + gamma0 * nTensKn);
                pressureMode = "受拉偏心工况";
            }
            else if (e0Mm <= lp / 6.0)
            {
                // 小偏心受压：底板全截面受压
                pMaxMpa = gamma0 * (nCompKn * 1e3 / al + 6.0 * mAbsKnM * 1e6 / (bp * lp * lp));
                anchorTensionGroupKn = 0.0;
                pressureMode = "小偏心全截面受压 (e0 ≤ L/6)";
            }
            else
            {
                // 大偏心受压：底板部分脱开，受拉侧锚栓工作
                double cx = e0Mm < lp * 0.45 ? Math.Max(lp * 0.25, 3.0 * (lp * 0.5 - e0Mm)) : lp / 3.0;
                double denom = ya + lp * 0.5 - cx / 3.0;
                double ccKn = (gamma0 * mAbsKnM * 1e3 + gamma0 * nCompKn * ya) / Math.Max(1.0, denom);
                pMaxMpa = 2.0 * ccKn * 1e3 / (bp * cx);
                anchorTensionGroupKn = Math.Max(0.0, ccKn - gamma0 * nCompKn);
                pressureMode = "大偏心受压 (e0 > L/6，锚栓受拉参与平衡)";
            }

            result.Steps.Add(CreateStep(
                "CB-01",
                "混凝土承压",
                "基础混凝土局部承压最大压应力验算",
                "GB 50017-2017 12.7.2 / GB 50010 6.6.1",
                "pmax ≤ βl·fc / γRE, βl = min(2.0, √(Ab/Al))",
                string.Format(CultureInfo.InvariantCulture,
                    "混凝土 {0} (fc={1:F1}MPa), βl={2:F2}, N压={3:F1}kN, M={4:F1}kN·m → pmax={5:F2}MPa ≤ {6:F2}MPa",
                    input.ConcreteGrade, fc, betaL, nCompKn, mAbsKnM, pMaxMpa, fcLocalAllow),
                pMaxMpa,
                fcLocalAllow,
                "MPa",
                pressureMode));

            // CB-02: 柱脚底板区格弯矩与厚度验算 (GB 50017-2017 12.7.3)
            double c1 = Math.Max(0.0, (lp - col.H) * 0.5);
            double c2 = Math.Max(0.0, (bp - col.B) * 0.5);
            double mCant1 = 0.5 * pMaxMpa * c1 * c1; // N·mm/mm
            double mCant2 = 0.5 * pMaxMpa * c2 * c2;

            // 三边支承板格（柱翼缘与柱腹板之间）
            double a1 = Math.Max(10.0, (col.B - col.Tw) * 0.5);
            double b1 = Math.Max(10.0, col.H - 2.0 * col.Tf);
            double beta3 = InterpolateThreeEdgePanelBeta(b1 / a1);
            double m3Side = beta3 * pMaxMpa * a1 * a1;

            double mPlateMax = Math.Max(m3Side, Math.Max(mCant1, mCant2));
            double sigmaPlate = 6.0 * mPlateMax / (tp * tp);
            double fpAllow = plateSteel.F / gammaRE;
            double tpReq = Math.Sqrt(6.0 * mPlateMax / Math.Max(1.0, fpAllow));

            result.Steps.Add(CreateStep(
                "CB-02",
                "底板受弯",
                "柱脚底板各区格弯矩与厚度验算",
                "GB 50017-2017 12.7.3",
                "Mmax = max(0.5·p·c², β·p·a1²), σp = 6·Mmax / tp² ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "悬臂M1={0:F0}, M2={1:F0}, 三边支承M3={2:F0} N·mm/mm (β={3:F3}) → σp={4:F2}MPa ≤ {5:F2}MPa (要求 tp≥{6:F1}mm)",
                    mCant1, mCant2, m3Side, beta3, sigmaPlate, fpAllow, tpReq),
                sigmaPlate,
                fpAllow,
                "MPa",
                m3Side >= Math.Max(mCant1, mCant2) ? "三边支承区格控制底板厚度" : "外伸悬臂区格控制底板厚度"));

            // CB-03: 受拉锚栓拉力验算 (GB 50017-2017 12.7.4 / 11.4.1-3)
            int anchorCount = Math.Max(4, input.AnchorBoltCount);
            int tensionAnchors = Math.Max(1, anchorCount / 2);
            BoltCatalogItem anchorBolt = BoltCatalogService.GetByDiameter(input.AnchorBoltDiameterMm, true);
            BoltStrengthValues anchorStrength = SteelMaterialTable.GetBoltStrength(input.AnchorBoltGrade, BoltConnectionKind.AnchorBolt, input.PlateSteelGrade);
            double ntPerAnchorKn = anchorTensionGroupKn / tensionAnchors;
            double ntAnchorCapKn = anchorBolt.EffectiveAreaMm2 * anchorStrength.Ftb / 1e3 / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-03",
                "锚栓抗拉",
                "受拉侧柱脚锚栓抗拉承载力验算",
                "GB 50017-2017 12.7.4 / 11.4.1-3",
                "Nt,a = Ta / na,t ≤ Ae·ftb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Ta={0:F2}kN, 受拉侧锚栓数={1}, M{2} (Ae={3:F0}mm², ftb={4:F0}MPa) → Nt,a={5:F2}kN ≤ {6:F2}kN",
                    anchorTensionGroupKn, tensionAnchors, anchorBolt.DiameterMm, anchorBolt.EffectiveAreaMm2, anchorStrength.Ftb, ntPerAnchorKn, ntAnchorCapKn),
                ntPerAnchorKn,
                ntAnchorCapKn,
                "kN",
                anchorTensionGroupKn <= 1e-6 ? "底板全截面受压，锚栓仅起安装定位构造作用" : "大偏心/受拉工况下受拉侧锚栓承担倾覆拉力"));

            // CB-04 / CB-05: 底部摩擦力与抗剪键受压/受弯验算 (GB 50017-2017 12.7.5)
            double vDesignKn = gamma0 * vAbsKn;
            double vFrictionKn = 0.40 * nCompKn; // GB 50017-2017 12.7.5 摩擦系数 μ=0.40
            if (input.HasShearKey)
            {
                double vKeyKn = Math.Max(0.0, vDesignKn - vFrictionKn);
                double keyH = Math.Max(60.0, input.ShearKeyHeightMm);
                double keyT = Math.Max(10.0, input.ShearKeyThicknessMm);
                double keyW = Math.Max(100.0, col.B * 0.6);
                double hKeyEff = Math.Max(20.0, keyH - 30.0); // 扣除 30mm 二次灌浆层
                double vKeyConcCapKn = keyW * hKeyEff * fc / 1e3 / gammaRE;

                result.Steps.Add(CreateStep(
                    "CB-04",
                    "柱脚抗剪",
                    "底部摩擦力与抗剪键混凝土局部承压验算",
                    "GB 50017-2017 12.7.5",
                    "Vkey = max(0, γ0·V - 0.4·Nc) ≤ bk·heff·fc / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "γ0·V={0:F2}kN, 摩擦力 Vf=0.4×{1:F1}={2:F2}kN → Vkey={3:F2}kN ≤ {4:F2}kN (bk={5:F0}mm, heff={6:F0}mm)",
                        vDesignKn, nCompKn, vFrictionKn, vKeyKn, vKeyConcCapKn, keyW, hKeyEff),
                    vKeyKn,
                    vKeyConcCapKn,
                    "kN",
                    "已扣除 30mm 二次灌浆层厚度计算抗剪键有效埋深"));

                double mKeyKnM = vKeyKn * (30.0 + hKeyEff * 0.5) / 1e3;
                double wKeyMm3 = keyW * keyT * keyT / 6.0;
                double sigmaKey = mKeyKnM * 1e6 / Math.Max(1.0, wKeyMm3);

                result.Steps.Add(CreateStep(
                    "CB-05",
                    "柱脚抗剪",
                    "抗剪键根部截面受弯强度验算",
                    "GB 50017-2017 12.7.5 / 6.1.1",
                    "σk = Vkey·(30 + heff/2) / (bk·tk²/6) ≤ f / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Vkey={0:F2}kN, Mkey={1:F2}kN·m, Wk={2:F0}mm³ → σk={3:F2}MPa ≤ {4:F2}MPa",
                        vKeyKn, mKeyKnM, wKeyMm3, sigmaKey, fpAllow),
                    sigmaKey,
                    fpAllow,
                    "MPa",
                    "按悬臂板验算抗剪键与底板连接根部受弯"));
            }
            else
            {
                double vFricAllowKn = vFrictionKn / gammaRE;
                result.Steps.Add(CreateStep(
                    "CB-04",
                    "柱脚抗剪",
                    "柱脚底板与基础间摩擦力抗剪验算",
                    "GB 50017-2017 12.7.5",
                    "γ0·V ≤ 0.40·Nc / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "γ0·V={0:F2}kN, 摩擦抗剪承载力 Vf/γRE = 0.40×{1:F1}/{2:F2} = {3:F2}kN",
                        vDesignKn, nCompKn, gammaRE, vFricAllowKn),
                    vDesignKn,
                    vFricAllowKn,
                    "kN",
                    vDesignKn > vFricAllowKn ? "摩擦力不足以抵抗柱底剪力，规范禁止锚栓抗剪，必须增设抗剪键" : "底板摩擦力满足柱底抗剪要求，无需设抗剪键"));
            }

            // CB-06: 柱身与底板连接角焊缝验算 (GB 50017-2017 11.2.2)
            double hf = Math.Max(6.0, input.FlangeFilletLegMm);
            double he = 0.7 * hf;
            double lwFlange = Math.Max(40.0, 4.0 * col.B - 2.0 * col.Tw - 8.0 * hf);
            double lwWeb = Math.Max(40.0, 2.0 * (col.H - 2.0 * col.Tf - 2.0 * hf));
            double aWeld = he * (lwFlange + lwWeb);
            double wWeld = he * (lwFlange * 0.5 * col.H + lwWeb * (col.H - 2.0 * col.Tf) / 6.0);

            double sigmaWeld = gamma0 * Math.Abs(input.AxialKn) * 1e3 / Math.Max(1.0, aWeld) + gamma0 * mAbsKnM * 1e6 / Math.Max(1.0, wWeld);
            double tauWeld = vDesignKn * 1e3 / Math.Max(1.0, he * lwWeb);
            double sigmaWeldEq = Math.Sqrt(Math.Pow(sigmaWeld / BetaFTransverse, 2) + tauWeld * tauWeld);
            double ffwAllow = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-06",
                "焊缝连接",
                "柱身与柱脚底板围焊角焊缝验算",
                "GB 50017-2017 11.2.2-1 / 11.2.2-3",
                "√[(σf/βf)² + τf²] ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "hf={0:F1}mm, Aw={1:F0}mm², Ww={2:F0}mm³, σf={3:F2}MPa, τf={4:F2}MPa → σeq={5:F2}MPa ≤ {6:F2}MPa",
                    hf, aWeld, wWeld, sigmaWeld, tauWeld, sigmaWeldEq, ffwAllow),
                sigmaWeldEq,
                ffwAllow,
                "MPa",
                "翼缘与腹板全周双面角焊缝共同承受 N、M，腹板焊缝承受 V"));

            // --- 零件与锚栓清单 ---
            var anchorHoles = new List<BoltHole2D>();
            int perSide = Math.Max(2, anchorCount / 2);
            double edgeX = Math.Max(45.0, Math.Min(input.EdgeDistanceMm, bp * 0.2));
            int hIdx = 1;
            for (int side = 0; side < 2; side++)
            {
                double y = side == 0 ? anchorEdge : lp - anchorEdge;
                for (int i = 0; i < perSide; i++)
                {
                    double x = perSide == 1 ? bp * 0.5 : edgeX + i * ((bp - 2.0 * edgeX) / (perSide - 1));
                    anchorHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), anchorBolt.HoleDiameterMm, "A" + hIdx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart("PL-1", "柱脚底板", input.PlateSteelGrade, tp, bp, lp, 1, anchorHoles));

            if (input.HasColumnWebStiffener)
            {
                double ribW = Math.Round(Math.Max(60.0, (lp - col.H) * 0.5), 1);
                double ribH = Math.Round(Math.Max(150.0, col.H * 0.6), 1);
                result.PlateParts.Add(CreateRectPlatePart("PL-2", "柱脚加劲肋", input.PlateSteelGrade,
                    Math.Max(8.0, input.ColumnStiffenerThicknessMm), ribW, ribH, 4, new List<BoltHole2D>()));
            }

            if (input.HasShearKey)
            {
                double keyW = Math.Round(Math.Max(100.0, col.B * 0.6), 1);
                result.PlateParts.Add(CreateRectPlatePart("PL-3", "柱脚抗剪键", input.PlateSteelGrade,
                    Math.Max(10.0, input.ShearKeyThicknessMm), keyW, Math.Max(60.0, input.ShearKeyHeightMm), 1, new List<BoltHole2D>()));
            }

            int anchorLenMm = (int)(Math.Ceiling((Math.Max(300.0, input.AnchorEmbedDepthMm) + tp + anchorBolt.NutHeightMm + anchorBolt.WasherThicknessMm + 30.0) / 10.0) * 10.0);
            double anchorUnitWt = BoltCatalogService.ComputeUnitWeightKg(anchorBolt, anchorLenMm);
            result.BoltBillItems.Add(new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "M{0}×{1} ({2})", anchorBolt.DiameterMm, anchorLenMm, input.AnchorBoltGrade),
                Standard = anchorBolt.Standard,
                Grade = input.AnchorBoltGrade,
                DiameterMm = anchorBolt.DiameterMm,
                HoleDiameterMm = anchorBolt.HoleDiameterMm,
                LengthMm = anchorLenMm,
                GripThicknessMm = Math.Round(tp, 1),
                Quantity = anchorCount,
                UnitWeightKg = anchorUnitWt,
                TotalWeightKg = Math.Round(anchorUnitWt * anchorCount, 3)
            });
        }

        // =========================================================================
        // 公共力学与几何辅助方法
        // =========================================================================
        private sealed class BoltCapacityInfo
        {
            public double ShearCapacityKn { get; set; }
            public double ShankShearCapacityKn { get; set; }
            public double BearingCapacityKn { get; set; }
            public double TensionCapacityKn { get; set; }
            public double PreloadKn { get; set; }
            public string ShearClause { get; set; } = string.Empty;
            public string ShearFormula { get; set; } = string.Empty;
            public string ShearDetail { get; set; } = string.Empty;
            public string ShearRemark { get; set; } = string.Empty;
        }

        private sealed class EccentricBoltGroupResult
        {
            public double PolarInertiaMm2 { get; set; }
            public double MaxResultantKn { get; set; }
        }

        private static BoltCapacityInfo ComputeSingleBoltCapacity(
            ConnectionDesignInput input,
            BoltCatalogItem bolt,
            SteelGrade plateGrade,
            double sumTBearingMm,
            int shearFaces,
            double gammaRE)
        {
            BoltStrengthValues bs = SteelMaterialTable.GetBoltStrength(input.BoltGrade, input.BoltKind, plateGrade);
            double preload = BoltCatalogService.GetPreloadKn(bolt, input.BoltGrade);
            double d = bolt.DiameterMm;
            double shankArea = Math.PI * d * d * 0.25;
            double nvShankRaw = shearFaces * shankArea * bs.Fvb / 1e3;
            double ncBearingRaw = d * Math.Max(1.0, sumTBearingMm) * bs.Fcb / 1e3;

            var info = new BoltCapacityInfo
            {
                PreloadKn = preload,
                ShankShearCapacityKn = nvShankRaw / gammaRE,
                BearingCapacityKn = ncBearingRaw / gammaRE
            };

            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                double mu = SteelMaterialTable.GetFrictionCoefficient(input.SurfaceTreatment, plateGrade);
                double pUse = preload > 0.0 ? preload : bolt.Preload10_9Kn;
                double nvRaw = 0.9 * 1.0 * shearFaces * mu * pUse;
                info.PreloadKn = pUse;
                info.ShearCapacityKn = nvRaw / gammaRE;
                info.TensionCapacityKn = (0.8 * pUse) / gammaRE;
                info.ShearClause = "GB 50017-2017 11.4.2-1";
                info.ShearFormula = "Nvb = 0.9·k·nf·μ·P / γRE";
                info.ShearDetail = string.Format(CultureInfo.InvariantCulture, "nf={0}, μ={1:F2}, P={2:F0}kN", shearFaces, mu, pUse);
                info.ShearRemark = "高强螺栓摩擦型连接（标准孔 k=1.0）";
            }
            else if (input.BoltKind == BoltConnectionKind.HighStrengthBearing)
            {
                double nvRaw = Math.Min(nvShankRaw, ncBearingRaw);
                info.ShearCapacityKn = nvRaw / gammaRE;
                double ntRaw = preload > 0.0
                    ? Math.Min(0.8 * preload, bolt.EffectiveAreaMm2 * bs.Ftb / 1e3)
                    : bolt.EffectiveAreaMm2 * bs.Ftb / 1e3;
                info.TensionCapacityKn = ntRaw / gammaRE;
                info.ShearClause = "GB 50017-2017 11.4.3-1 / 11.4.3-2";
                info.ShearFormula = "Nvb = min(nv·(πd²/4)·fvb, d·Σt·fcb) / γRE";
                info.ShearDetail = string.Format(CultureInfo.InvariantCulture, "受剪={0:F1}kN, 承压={1:F1}kN (Σt={2:F1}mm)", info.ShankShearCapacityKn, info.BearingCapacityKn, sumTBearingMm);
                info.ShearRemark = nvShankRaw <= ncBearingRaw ? "高强螺栓承压型（螺杆受剪控制）" : "高强螺栓承压型（孔壁承压控制）";
            }
            else
            {
                double nvRaw = Math.Min(nvShankRaw, ncBearingRaw);
                info.ShearCapacityKn = nvRaw / gammaRE;
                info.TensionCapacityKn = (bolt.EffectiveAreaMm2 * bs.Ftb / 1e3) / gammaRE;
                info.ShearClause = "GB 50017-2017 11.4.1-1 / 11.4.1-2";
                info.ShearFormula = "Nvb = min(nv·(πd²/4)·fvb, d·Σt·fcb) / γRE";
                info.ShearDetail = string.Format(CultureInfo.InvariantCulture, "受剪={0:F1}kN, 承压={1:F1}kN (Σt={2:F1}mm)", info.ShankShearCapacityKn, info.BearingCapacityKn, sumTBearingMm);
                info.ShearRemark = nvShankRaw <= ncBearingRaw ? "普通螺栓（螺杆受剪控制）" : "普通螺栓（孔壁承压控制）";
            }

            return info;
        }

        private static EccentricBoltGroupResult ComputeEccentricBoltGroup(
            List<BoltHole2D> holes,
            double vKn,
            double nKn,
            double mEccKnMm)
        {
            int n = Math.Max(1, holes.Count);
            double cx = holes.Average(h => h.X);
            double cy = holes.Average(h => h.Y);

            double ip = 0.0;
            foreach (BoltHole2D h in holes)
            {
                double dx = h.X - cx;
                double dy = h.Y - cy;
                ip += dx * dx + dy * dy;
            }

            double maxR = 0.0;
            foreach (BoltHole2D h in holes)
            {
                double dx = h.X - cx;
                double dy = h.Y - cy;
                double vx = (nKn / n) + (ip > 1e-6 ? (mEccKnMm * dy / ip) : 0.0);
                double vy = (vKn / n) + (ip > 1e-6 ? (mEccKnMm * dx / ip) : 0.0);
                double r = Math.Sqrt(vx * vx + vy * vy);
                if (r > maxR) maxR = r;
            }

            return new EccentricBoltGroupResult
            {
                PolarInertiaMm2 = ip,
                MaxResultantKn = maxR
            };
        }

        /// <summary>GB 50017-2017 附录 D b 类截面轴心受压稳定系数 φ 精确计算</summary>
        private static double ComputeBucklingFactorClassB(double lambda, double fyMpa)
        {
            const double alpha1 = 0.650;
            const double alpha2 = 0.965;
            const double alpha3 = 0.300;
            double lambdaN = (lambda / Math.PI) * Math.Sqrt(fyMpa / SteelMaterialTable.SteelElasticModulusMpa);
            if (lambdaN <= 0.215)
            {
                return Math.Max(0.1, Math.Min(1.0, 1.0 - alpha1 * lambdaN * lambdaN));
            }

            double bTerm = (alpha2 + alpha3 * lambdaN + lambdaN * lambdaN);
            double disc = Math.Max(0.0, bTerm * bTerm - 4.0 * lambdaN * lambdaN);
            double phi = (bTerm - Math.Sqrt(disc)) / (2.0 * lambdaN * lambdaN);
            return Math.Max(0.05, Math.Min(1.0, phi));
        }

        /// <summary>GB 50017-2017 表 12.7.3-2 三边支承板弯矩系数 β 插值（b1/a1）</summary>
        private static double InterpolateThreeEdgePanelBeta(double ratioB1OverA1)
        {
            double[] ratios = { 0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.2, 1.4, 1.6, 1.8, 2.0, 3.0 };
            double[] betas = { 0.060, 0.074, 0.088, 0.097, 0.107, 0.112, 0.120, 0.126, 0.130, 0.132, 0.133, 0.133 };
            if (ratioB1OverA1 <= ratios[0]) return betas[0];
            if (ratioB1OverA1 >= ratios[ratios.Length - 1]) return betas[betas.Length - 1];
            for (int i = 0; i < ratios.Length - 1; i++)
            {
                if (ratioB1OverA1 >= ratios[i] && ratioB1OverA1 <= ratios[i + 1])
                {
                    double t = (ratioB1OverA1 - ratios[i]) / (ratios[i + 1] - ratios[i]);
                    return betas[i] + t * (betas[i + 1] - betas[i]);
                }
            }
            return 0.125;
        }

        /// <summary>计算次梁切角后剩余截面最小抗弯抵抗矩 Wcope (mm³)</summary>
        private static double ComputeCopedSectionModulusMm3(SectionProfile beam, bool hasTop, double dTop, bool hasBot, double dBot)
        {
            if (!hasTop && !hasBot)
            {
                double hw = Math.Max(10.0, beam.H - 2.0 * beam.Tf);
                double ix = beam.Tw * Math.Pow(hw, 3) / 12.0 + 2.0 * (beam.B * Math.Pow(beam.Tf, 3) / 12.0 + beam.B * beam.Tf * Math.Pow((beam.H - beam.Tf) * 0.5, 2));
                return ix / (beam.H * 0.5);
            }

            double hRemain = Math.Max(20.0, beam.H - (hasTop ? dTop : 0.0) - (hasBot ? dBot : 0.0));
            if (hasTop && hasBot)
            {
                return beam.Tw * hRemain * hRemain / 6.0;
            }

            // 单侧切角：剩余截面为 T 形（一侧保留翼缘 + 剩余腹板）
            double hwRem = Math.Max(10.0, hRemain - beam.Tf);
            double aF = beam.B * beam.Tf;
            double aW = hwRem * beam.Tw;
            double yF = beam.Tf * 0.5;
            double yW = beam.Tf + hwRem * 0.5;
            double yc = (aF * yF + aW * yW) / Math.Max(1.0, aF + aW);
            double ixT = (beam.B * Math.Pow(beam.Tf, 3) / 12.0 + aF * Math.Pow(yc - yF, 2))
                       + (beam.Tw * Math.Pow(hwRem, 3) / 12.0 + aW * Math.Pow(yW - yc, 2));
            double yMax = Math.Max(yc, hRemain - yc);
            return ixT / Math.Max(1.0, yMax);
        }

        private static List<double> BuildEndPlateBoltRowYs(
            double hp,
            double beamH,
            double beamTf,
            double extTop,
            double extBot,
            int rows,
            double pitch,
            double endDist,
            bool isExtended)
        {
            var ys = new List<double>();
            double eMin = Math.Max(30.0, endDist);

            if (isExtended && rows >= 4 && extTop >= 40.0)
            {
                double yTopOuter = hp - Math.Min(eMin, extTop * 0.5);
                double yBotOuter = extBot >= 40.0 ? Math.Min(eMin, extBot * 0.5) : extBot + beamTf + eMin;
                double yTopInner = extBot + beamH - beamTf - Math.Max(35.0, eMin * 0.85);
                double yBotInner = extBot + beamTf + Math.Max(35.0, eMin * 0.85);

                ys.Add(yBotOuter);
                int innerRows = rows - 2;
                if (innerRows == 1)
                {
                    ys.Add((yTopInner + yBotInner) * 0.5);
                }
                else
                {
                    for (int i = 0; i < innerRows; i++)
                    {
                        double y = yBotInner + i * ((yTopInner - yBotInner) / (innerRows - 1));
                        ys.Add(y);
                    }
                }
                ys.Add(yTopOuter);
                ys.Sort();
                return ys;
            }

            double span = Math.Min((rows - 1) * pitch, Math.Max(40.0, hp - 2.0 * eMin));
            double startY = (hp - span) * 0.5;
            for (int r = 0; r < rows; r++)
            {
                ys.Add(rows == 1 ? hp * 0.5 : startY + r * (span / (rows - 1)));
            }
            return ys;
        }

        private static List<BoltHole2D> BuildRectangularBoltGrid(
            double startX,
            double startY,
            int rows,
            int cols,
            double pitch,
            double gauge,
            double holeDia)
        {
            var holes = new List<BoltHole2D>();
            int idx = 1;
            for (int r = 0; r < rows; r++)
            {
                double y = startY + r * pitch;
                for (int c = 0; c < cols; c++)
                {
                    double x = startX + c * gauge;
                    holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "B" + idx++));
                }
            }
            return holes;
        }

        private static List<BoltHole2D> BuildSymmetricSpliceHoles(
            double totalLength,
            double width,
            int rowsPerSide,
            int cols,
            double pitch,
            double gauge,
            double clearance,
            double endDist,
            double holeDia)
        {
            var holes = new List<BoltHole2D>();
            double midY = totalLength * 0.5;
            int idx = 1;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int r = 0; r < rowsPerSide; r++)
                {
                    double y = midY + side * (clearance * 0.5 + endDist + r * pitch);
                    for (int c = 0; c < cols; c++)
                    {
                        double x = cols == 1 ? width * 0.5 : (width - (cols - 1) * gauge) * 0.5 + c * gauge;
                        holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "B" + idx++));
                    }
                }
            }
            return holes;
        }

        private static List<BoltHole2D> BuildSymmetricWebSpliceHoles(
            double totalWidth,
            double height,
            int rows,
            int colsPerSide,
            double pitch,
            double gauge,
            double clearance,
            double endDist,
            double holeDia)
        {
            var holes = new List<BoltHole2D>();
            double midX = totalWidth * 0.5;
            double startY = (height - (rows - 1) * pitch) * 0.5;
            int idx = 1;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int r = 0; r < rows; r++)
                {
                    double y = startY + r * pitch;
                    for (int c = 0; c < colsPerSide; c++)
                    {
                        double x = midX + side * (clearance * 0.5 + endDist + c * gauge);
                        holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "B" + idx++));
                    }
                }
            }
            return holes;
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
                new Point2D(0, 0),
                new Point2D(Math.Round(widthMm, 1), 0),
                new Point2D(Math.Round(widthMm, 1), Math.Round(lengthMm, 1)),
                new Point2D(0, Math.Round(lengthMm, 1))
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
                new Point2D(0, 0),
                new Point2D(Math.Round(widthMm, 1), 0),
                new Point2D(0, Math.Round(lengthMm, 1))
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
            double holesArea = holes.Sum(h => Math.PI * h.DiameterMm * h.DiameterMm * 0.25);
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
            if (profile != null && profile.H > 0 && profile.B > 0 && profile.Tw > 0 && profile.Tf > 0)
                return profile;

            return new SectionProfile
            {
                Name = profile != null && !string.IsNullOrWhiteSpace(profile.Name) ? profile.Name : string.Format(CultureInfo.InvariantCulture, "H{0}x{1}x{2}x{3}", defH, defB, defTw, defTf),
                H = profile != null && profile.H > 0 ? profile.H : defH,
                B = profile != null && profile.B > 0 ? profile.B : defB,
                Tw = profile != null && profile.Tw > 0 ? profile.Tw : defTw,
                Tf = profile != null && profile.Tf > 0 ? profile.Tf : defTf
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
                case ConnectionType.BeamColumnEndPlateMoment: return "梁柱端板高强螺栓刚接";
                case ConnectionType.BeamColumnWeldedBoltedMoment: return "梁柱栓焊混合刚接";
                case ConnectionType.BeamToBeamShearPlate: return "主梁次梁剪力板高强螺栓铰接";
                case ConnectionType.BraceGussetPlate: return "支撑节点板连接";
                case ConnectionType.BeamSpliceBolted: return "梁现场高强螺栓拼接";
                case ConnectionType.ColumnBasePlate: return "外露式柱脚深化节点";
                default: return type.ToString();
            }
        }
    }
}
