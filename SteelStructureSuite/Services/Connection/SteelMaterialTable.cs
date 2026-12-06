using System;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>钢材强度设计值（MPa，GB 50017-2017 表 4.4.1）</summary>
    public sealed class SteelStrengthValues
    {
        public double F { get; set; }      // 抗拉、抗压、抗弯强度设计值 f
        public double Fv { get; set; }     // 抗剪强度设计值 fv
        public double Fce { get; set; }    // 端面承压强度设计值 fce
        public double Fy { get; set; }     // 屈服强度标准值 fy
        public double Fu { get; set; }     // 抗拉强度最小值 fu
    }

    /// <summary>螺栓强度设计值（MPa，GB 50017-2017 表 4.4.6）</summary>
    public sealed class BoltStrengthValues
    {
        public double Fvb { get; set; }    // 抗剪强度设计值 fvb
        public double Ftb { get; set; }    // 抗拉强度设计值 ftb
        public double Fcb { get; set; }    // 承压强度设计值 fcb（依赖被连接板钢号）
    }

    /// <summary>GB 50017-2017 / GB 50010 材料强度与摩擦系数查表服务</summary>
    public static class SteelMaterialTable
    {
        /// <summary>钢材密度 (kg/m³)</summary>
        public const double SteelDensityKgPerM3 = 7850.0;

        /// <summary>钢材弹性模量 E (MPa)</summary>
        public const double SteelElasticModulusMpa = 206000.0;

        /// <summary>按 GB 50017-2017 表 4.4.1 获取钢材强度设计值 (MPa)</summary>
        public static SteelStrengthValues GetSteelStrength(SteelGrade grade, double thicknessMm)
        {
            double t = Math.Max(thicknessMm, 1.0);
            switch (grade)
            {
                case SteelGrade.Q235:
                    if (t <= 16) return new SteelStrengthValues { F = 215, Fv = 125, Fce = 325, Fy = 235, Fu = 370 };
                    if (t <= 40) return new SteelStrengthValues { F = 205, Fv = 120, Fce = 325, Fy = 225, Fu = 370 };
                    if (t <= 63) return new SteelStrengthValues { F = 200, Fv = 115, Fce = 325, Fy = 215, Fu = 370 };
                    return new SteelStrengthValues { F = 190, Fv = 110, Fce = 325, Fy = 205, Fu = 370 };

                case SteelGrade.Q355:
                    if (t <= 16) return new SteelStrengthValues { F = 305, Fv = 175, Fce = 400, Fy = 355, Fu = 470 };
                    if (t <= 40) return new SteelStrengthValues { F = 295, Fv = 170, Fce = 400, Fy = 345, Fu = 470 };
                    if (t <= 63) return new SteelStrengthValues { F = 290, Fv = 165, Fce = 400, Fy = 335, Fu = 470 };
                    return new SteelStrengthValues { F = 280, Fv = 160, Fce = 400, Fy = 325, Fu = 470 };

                case SteelGrade.Q390:
                    if (t <= 16) return new SteelStrengthValues { F = 345, Fv = 200, Fce = 415, Fy = 390, Fu = 490 };
                    if (t <= 40) return new SteelStrengthValues { F = 330, Fv = 190, Fce = 415, Fy = 370, Fu = 490 };
                    if (t <= 63) return new SteelStrengthValues { F = 310, Fv = 180, Fce = 415, Fy = 350, Fu = 490 };
                    return new SteelStrengthValues { F = 295, Fv = 170, Fce = 415, Fy = 330, Fu = 490 };

                case SteelGrade.Q420:
                    if (t <= 16) return new SteelStrengthValues { F = 375, Fv = 215, Fce = 440, Fy = 420, Fu = 520 };
                    if (t <= 40) return new SteelStrengthValues { F = 355, Fv = 205, Fce = 440, Fy = 400, Fu = 520 };
                    if (t <= 63) return new SteelStrengthValues { F = 320, Fv = 185, Fce = 440, Fy = 380, Fu = 520 };
                    return new SteelStrengthValues { F = 305, Fv = 175, Fce = 440, Fy = 360, Fu = 520 };

                case SteelGrade.Q460:
                    if (t <= 16) return new SteelStrengthValues { F = 410, Fv = 235, Fce = 470, Fy = 460, Fu = 550 };
                    if (t <= 40) return new SteelStrengthValues { F = 390, Fv = 225, Fce = 470, Fy = 440, Fu = 550 };
                    if (t <= 63) return new SteelStrengthValues { F = 355, Fv = 205, Fce = 470, Fy = 420, Fu = 550 };
                    return new SteelStrengthValues { F = 340, Fv = 195, Fce = 470, Fy = 400, Fu = 550 };

                default:
                    return GetSteelStrength(SteelGrade.Q355, t);
            }
        }

        /// <summary>按 GB 50017-2017 表 4.4.5 获取角焊缝强度设计值 ffw (MPa)</summary>
        public static double GetFilletWeldStrengthMpa(WeldElectrode electrode)
        {
            return electrode switch
            {
                WeldElectrode.E43 => 160.0,
                WeldElectrode.E50 => 200.0,
                WeldElectrode.E55 => 220.0,
                _ => 200.0
            };
        }

        /// <summary>按 GB 50017-2017 表 4.4.5 获取对接焊缝抗拉强度设计值 ftw (MPa)</summary>
        public static double GetButtWeldTensionStrengthMpa(SteelGrade baseSteel, double thicknessMm, WeldQualityGrade quality)
        {
            var s = GetSteelStrength(baseSteel, thicknessMm);
            if (quality == WeldQualityGrade.Grade1 || quality == WeldQualityGrade.Grade2)
                return s.F;
            // 三级对接焊缝抗拉强度按约 0.85f 取值
            return Math.Round(s.F * 0.85, 1);
        }

        /// <summary>按 GB 50017-2017 表 4.4.6 获取螺栓强度设计值 (MPa)</summary>
        public static BoltStrengthValues GetBoltStrength(BoltGrade boltGrade, BoltConnectionKind kind, SteelGrade plateGrade)
        {
            double fcbOrdinary = plateGrade switch
            {
                SteelGrade.Q235 => 305,
                SteelGrade.Q355 => 385,
                SteelGrade.Q390 => 400,
                SteelGrade.Q420 => 425,
                SteelGrade.Q460 => 450,
                _ => 385
            };

            double fcbHighStrength = plateGrade switch
            {
                SteelGrade.Q235 => 470,
                SteelGrade.Q355 => 590,
                SteelGrade.Q390 => 615,
                SteelGrade.Q420 => 655,
                SteelGrade.Q460 => 690,
                _ => 590
            };

            if (kind == BoltConnectionKind.HighStrengthBearing || kind == BoltConnectionKind.HighStrengthFriction)
            {
                return boltGrade == BoltGrade.Grade8_8S
                    ? new BoltStrengthValues { Fvb = 250, Ftb = 400, Fcb = fcbHighStrength }
                    : new BoltStrengthValues { Fvb = 310, Ftb = 500, Fcb = fcbHighStrength };
            }

            if (kind == BoltConnectionKind.AnchorBolt)
            {
                // GB 50017-2017 表 4.4.6 锚栓抗拉强度设计值
                return boltGrade == BoltGrade.AnchorQ235
                    ? new BoltStrengthValues { Fvb = 125, Ftb = 140, Fcb = fcbOrdinary }
                    : new BoltStrengthValues { Fvb = 175, Ftb = 215, Fcb = fcbOrdinary };
            }

            return boltGrade switch
            {
                BoltGrade.Grade4_6 => new BoltStrengthValues { Fvb = 140, Ftb = 170, Fcb = fcbOrdinary },
                BoltGrade.Grade4_8 => new BoltStrengthValues { Fvb = 140, Ftb = 170, Fcb = fcbOrdinary },
                BoltGrade.Grade8_8 => new BoltStrengthValues { Fvb = 320, Ftb = 400, Fcb = fcbOrdinary },
                _ => new BoltStrengthValues { Fvb = 140, Ftb = 170, Fcb = fcbOrdinary }
            };
        }

        /// <summary>按 GB 50017-2017 表 11.4.2-2 获取摩擦面抗滑移系数 μ</summary>
        public static double GetFrictionCoefficient(SurfaceTreatment treatment, SteelGrade steelGrade)
        {
            bool isQ235 = steelGrade == SteelGrade.Q235;
            return treatment switch
            {
                SurfaceTreatment.Sandblasted => isQ235 ? 0.40 : 0.45,
                SurfaceTreatment.SandblastedZincRich => isQ235 ? 0.35 : 0.40,
                SurfaceTreatment.SandblastedRust => isQ235 ? 0.45 : 0.50,
                SurfaceTreatment.WireBrushed => isQ235 ? 0.30 : 0.35,
                _ => 0.40
            };
        }

        /// <summary>按 GB 50010 获取混凝土轴心抗压强度设计值 fc (MPa)</summary>
        public static double GetConcreteFcMpa(string concreteGrade)
        {
            string g = (concreteGrade ?? "C30").Trim().ToUpperInvariant();
            return g switch
            {
                "C20" => 9.6,
                "C25" => 11.9,
                "C30" => 14.3,
                "C35" => 16.7,
                "C40" => 19.1,
                "C45" => 21.1,
                "C50" => 23.1,
                _ => 14.3
            };
        }
    }
}
