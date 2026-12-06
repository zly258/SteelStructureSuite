using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Catalog
{
    /// <summary>螺栓规格目录项（GB/T 1228-2006 / GB/T 3632-2008 / GB/T 799-2020）</summary>
    public sealed class BoltCatalogItem
    {
        public string Designation { get; set; } = string.Empty;
        public string Standard { get; set; } = string.Empty;
        public string BoltKind { get; set; } = string.Empty;
        public int DiameterMm { get; set; }
        public double HoleDiameterMm { get; set; }
        public double EffectiveAreaMm2 { get; set; }
        public double Preload10_9Kn { get; set; }
        public double Preload8_8Kn { get; set; }
        public double HeadAcrossFlatsMm { get; set; }
        public double WasherOuterDiaMm { get; set; }
        public double NutHeightMm { get; set; }
        public double HeadHeightMm { get; set; }
        public double WasherThicknessMm { get; set; }
        public double WrenchClearanceMm { get; set; }
        public double UnitWeightBaseKg { get; set; }
        public double WeightPer10MmKg { get; set; }
    }

    /// <summary>国标高强螺栓与锚栓标准件查询服务</summary>
    public static class BoltCatalogService
    {
        private static readonly List<BoltCatalogItem> _items = new List<BoltCatalogItem>
        {
            new BoltCatalogItem { Designation="M16",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=16, HoleDiameterMm=17.5, EffectiveAreaMm2=157, Preload10_9Kn=100, Preload8_8Kn=80,  HeadAcrossFlatsMm=27, WasherOuterDiaMm=34, NutHeightMm=16, HeadHeightMm=10, WasherThicknessMm=4, WrenchClearanceMm=30, UnitWeightBaseKg=0.145, WeightPer10MmKg=0.0158 },
            new BoltCatalogItem { Designation="M20",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=20, HoleDiameterMm=22.0, EffectiveAreaMm2=245, Preload10_9Kn=155, Preload8_8Kn=125, HeadAcrossFlatsMm=32, WasherOuterDiaMm=40, NutHeightMm=20, HeadHeightMm=13, WasherThicknessMm=4, WrenchClearanceMm=35, UnitWeightBaseKg=0.245, WeightPer10MmKg=0.0247 },
            new BoltCatalogItem { Designation="M22",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=22, HoleDiameterMm=24.0, EffectiveAreaMm2=303, Preload10_9Kn=190, Preload8_8Kn=150, HeadAcrossFlatsMm=36, WasherOuterDiaMm=44, NutHeightMm=22, HeadHeightMm=14, WasherThicknessMm=4, WrenchClearanceMm=40, UnitWeightBaseKg=0.320, WeightPer10MmKg=0.0298 },
            new BoltCatalogItem { Designation="M24",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=24, HoleDiameterMm=26.0, EffectiveAreaMm2=353, Preload10_9Kn=225, Preload8_8Kn=175, HeadAcrossFlatsMm=41, WasherOuterDiaMm=48, NutHeightMm=24, HeadHeightMm=15, WasherThicknessMm=4, WrenchClearanceMm=45, UnitWeightBaseKg=0.415, WeightPer10MmKg=0.0355 },
            new BoltCatalogItem { Designation="M27",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=27, HoleDiameterMm=30.0, EffectiveAreaMm2=459, Preload10_9Kn=290, Preload8_8Kn=230, HeadAcrossFlatsMm=46, WasherOuterDiaMm=54, NutHeightMm=27, HeadHeightMm=17, WasherThicknessMm=5, WrenchClearanceMm=50, UnitWeightBaseKg=0.585, WeightPer10MmKg=0.0449 },
            new BoltCatalogItem { Designation="M30",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=30, HoleDiameterMm=33.0, EffectiveAreaMm2=561, Preload10_9Kn=355, Preload8_8Kn=280, HeadAcrossFlatsMm=50, WasherOuterDiaMm=60, NutHeightMm=30, HeadHeightMm=19, WasherThicknessMm=5, WrenchClearanceMm=55, UnitWeightBaseKg=0.780, WeightPer10MmKg=0.0555 },
            new BoltCatalogItem { Designation="M24A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=24, HoleDiameterMm=30.0, EffectiveAreaMm2=353, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=36, WasherOuterDiaMm=48, NutHeightMm=24, HeadHeightMm=0,  WasherThicknessMm=6, WrenchClearanceMm=50, UnitWeightBaseKg=0.520, WeightPer10MmKg=0.0355 },
            new BoltCatalogItem { Designation="M27A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=27, HoleDiameterMm=33.0, EffectiveAreaMm2=459, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=41, WasherOuterDiaMm=54, NutHeightMm=27, HeadHeightMm=0,  WasherThicknessMm=6, WrenchClearanceMm=55, UnitWeightBaseKg=0.690, WeightPer10MmKg=0.0449 },
            new BoltCatalogItem { Designation="M30A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=30, HoleDiameterMm=38.0, EffectiveAreaMm2=561, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=46, WasherOuterDiaMm=60, NutHeightMm=30, HeadHeightMm=0,  WasherThicknessMm=8, WrenchClearanceMm=60, UnitWeightBaseKg=0.890, WeightPer10MmKg=0.0555 },
            new BoltCatalogItem { Designation="M36A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=36, HoleDiameterMm=44.0, EffectiveAreaMm2=817, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=55, WasherOuterDiaMm=72, NutHeightMm=36, HeadHeightMm=0,  WasherThicknessMm=8, WrenchClearanceMm=70, UnitWeightBaseKg=1.380, WeightPer10MmKg=0.0799 }
        };

        public static IReadOnlyList<BoltCatalogItem> GetAll() => _items;

        public static BoltCatalogItem GetByDiameter(int diameterMm, bool isAnchor = false)
        {
            string targetKind = isAnchor ? "Anchor" : "HighStrengthHex";
            var exact = _items.FirstOrDefault(x => x.DiameterMm == diameterMm && x.BoltKind == targetKind);
            if (exact != null) return exact;

            // 回退至近似直径并按标准公式估算
            double hole = isAnchor ? diameterMm + 6.0 : (diameterMm >= 27 ? diameterMm + 3.0 : diameterMm + 2.0);
            double area = Math.Round(0.7854 * Math.Pow(diameterMm - 0.9382 * 2.5, 2), 1);
            return new BoltCatalogItem
            {
                Designation = isAnchor ? $"M{diameterMm}A" : $"M{diameterMm}",
                Standard = isAnchor ? "GB/T 799-2020" : "GB/T 1228-2006",
                BoltKind = targetKind,
                DiameterMm = diameterMm,
                HoleDiameterMm = hole,
                EffectiveAreaMm2 = area,
                Preload10_9Kn = isAnchor ? 0 : Math.Round(0.9 * 0.9 * 0.9 * 900.0 * area / 1.2 / 1000.0 / 5.0) * 5.0,
                Preload8_8Kn = isAnchor ? 0 : Math.Round(0.9 * 0.9 * 0.9 * 640.0 * area / 1.2 / 1000.0 / 5.0) * 5.0,
                HeadAcrossFlatsMm = Math.Round(diameterMm * 1.6),
                WasherOuterDiaMm = Math.Round(diameterMm * 2.0),
                NutHeightMm = diameterMm,
                HeadHeightMm = Math.Round(diameterMm * 0.65),
                WasherThicknessMm = diameterMm >= 27 ? 5 : 4,
                WrenchClearanceMm = Math.Round(diameterMm * 1.8),
                UnitWeightBaseKg = 0.00062 * diameterMm * diameterMm,
                WeightPer10MmKg = 0.0000617 * diameterMm * diameterMm
            };
        }

        /// <summary>按 JGJ 82-2011 计算高强螺栓公称长度并向上圆整至 5mm 级差</summary>
        public static int ComputeStandardBoltLengthMm(BoltCatalogItem bolt, double gripThicknessMm)
        {
            // L = L' + ΔL，ΔL = 螺母厚 + 2×垫圈厚 + 外露3扣丝(约 3*pitch ≈ 7~10mm)
            double threadAllowance = bolt.DiameterMm <= 20 ? 8.0 : (bolt.DiameterMm <= 24 ? 9.0 : 11.0);
            double raw = gripThicknessMm + bolt.NutHeightMm + 2.0 * bolt.WasherThicknessMm + threadAllowance;
            int rounded = (int)(Math.Ceiling(raw / 5.0) * 5.0);
            return Math.Max(rounded, bolt.DiameterMm * 2 + 15);
        }

        /// <summary>计算单套螺栓连接副理论重量 (kg)</summary>
        public static double ComputeUnitWeightKg(BoltCatalogItem bolt, int lengthMm)
        {
            return Math.Round(bolt.UnitWeightBaseKg + (lengthMm / 10.0) * bolt.WeightPer10MmKg, 4);
        }

        /// <summary>获取高强螺栓预拉力 P (kN)，GB 50017-2017 表 11.4.2-1</summary>
        public static double GetPreloadKn(BoltCatalogItem bolt, BoltGrade grade)
        {
            return grade switch
            {
                BoltGrade.Grade10_9S => bolt.Preload10_9Kn,
                BoltGrade.Grade8_8S => bolt.Preload8_8Kn,
                _ => 0.0
            };
        }
    }
}
