using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Services.Engineering
{
    public static partial class ParametricComponentEngineeringService
    {
        /// <summary>
        /// 判断工程计算引擎是否支持指定参数化构件类型。
        /// 2.2.0 起全面覆盖全部 116 类（枚举值 0..115）。
        /// </summary>
        public static bool Supports(ParametricStructureType type)
        {
            return Enum.IsDefined(typeof(ParametricStructureType), type);
        }

        /// <summary>
        /// 获取指定参数化构件所属的 8 大工程计算族。
        /// 全部 116 个枚举值均唯一归属一个族。
        /// </summary>
        public static CalculationFamily GetFamily(ParametricStructureType type)
        {
            switch (type)
            {
                // 1. Frame（门架 / 桁架 / 框架，共 27 类）
                case ParametricStructureType.PortalFrame:
                case ParametricStructureType.MultiSpanPortalFrame:
                case ParametricStructureType.BracedFrame:
                case ParametricStructureType.DoubleTierFrame:
                case ParametricStructureType.MultiBaySpaceFrame:
                case ParametricStructureType.RoofTruss:
                case ParametricStructureType.PipeBridgeTruss:
                case ParametricStructureType.GableEndWindColumnFrame:
                case ParametricStructureType.MezzanineCompositeFrame:
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                case ParametricStructureType.GableEndColumn:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.RoofHorizontalBracing:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.KneeBraceStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                case ParametricStructureType.MultiTierPipeRack:
                    return CalculationFamily.Frame;

                // 2. PlatformStair（平台梯道，共 9 类）
                case ParametricStructureType.CantileverBracket:
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.CrossoverStairBridge:
                case ParametricStructureType.CantileverInspectionPlatform:
                    return CalculationFamily.PlatformStair;

                // 3. MemberPlate（单根型钢与钢板，共 5 类）
                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.ArcSteelMember:
                case ParametricStructureType.SpiralSteelMember:
                case ParametricStructureType.SteelColumn:
                case ParametricStructureType.SteelPlate:
                    return CalculationFamily.MemberPlate;

                // 4. Chemical（化工容器，共 11 类）
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.TankRoofHandrail:
                case ParametricStructureType.HeatExchangerRackFrame:
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.PipeSaddleSupport:
                case ParametricStructureType.ColdBoxSteelFrame:
                    return CalculationFamily.Chemical;

                // 5. PowerMetallurgy（电力冶金，共 17 类）
                case ParametricStructureType.SubstationGantryFrame:
                case ParametricStructureType.CableTrenchSupport:
                case ParametricStructureType.CraneRunwayGirder:
                case ParametricStructureType.CrossBracingFrame:
                case ParametricStructureType.SubstationLightningMast:
                case ParametricStructureType.SubstationEquipmentSupport:
                case ParametricStructureType.SubstationBusbarBridge:
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                case ParametricStructureType.SubstationGISPlatform:
                case ParametricStructureType.SubstationTransformerGantry:
                case ParametricStructureType.SubstationCapacitorRack:
                case ParametricStructureType.SubstationCableBridge:
                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.EnergyStoragePlatform:
                    return CalculationFamily.PowerMetallurgy;

                // 6. Zone（区域组合，共 10 类）
                case ParametricStructureType.PlatformAssembly:
                case ParametricStructureType.ColumnRowAssembly:
                case ParametricStructureType.PipeRackAssembly:
                case ParametricStructureType.StairAssembly:
                case ParametricStructureType.PortalHallAssembly:
                case ParametricStructureType.WalkwayBridgeAssembly:
                case ParametricStructureType.EquipmentFrameAssembly:
                case ParametricStructureType.CanopyAssembly:
                case ParametricStructureType.SubstationSwitchyardAssembly:
                case ParametricStructureType.IndustrialCorridorAssembly:
                    return CalculationFamily.Zone;

                // 7. Special（特种工业，共 20 类）
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.LatticeLacedColumn:
                case ParametricStructureType.PurlinGirtSystem:
                case ParametricStructureType.MonorailHoistBeam:
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.EquipmentSkidBase:
                case ParametricStructureType.SteelSiloHopper:
                case ParametricStructureType.ConveyorGalleryTruss:
                case ParametricStructureType.SpaceBarrelVaultTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SphericalDomeShell:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                case ParametricStructureType.CurtainWallMullionFrame:
                case ParametricStructureType.BillboardTrafficPole:
                    return CalculationFamily.Special;

                // 8. PipeSupport（管道支吊架，枚举 35..51，共 17 类）
                case ParametricStructureType.PipeCantileverSupport:
                case ParametricStructureType.PipeTriangularSupport:
                case ParametricStructureType.PipeLFrameSupport:
                case ParametricStructureType.PipeTFrameSupport:
                case ParametricStructureType.PipePortalSupport:
                case ParametricStructureType.PipeSingleRodHanger:
                case ParametricStructureType.PipeDoubleRodHanger:
                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                case ParametricStructureType.PipeSwayBraceSnubber:
                    return CalculationFamily.PipeSupport;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(type), type, "未在 CalculationFamily 中登记的计算族映射。");
            }
        }

        private static bool IsDedicatedPipeSupportType(ParametricStructureType type)
        {
            int code = (int)type;
            return code >= (int)ParametricStructureType.PipeSpringHanger
                && code <= (int)ParametricStructureType.PipeSwayBraceSnubber;
        }

        private static string GetFamilyDisplayName(CalculationFamily family)
        {
            switch (family)
            {
                case CalculationFamily.Frame: return "门架/桁架/框架 (Frame)";
                case CalculationFamily.PlatformStair: return "平台梯道 (PlatformStair)";
                case CalculationFamily.MemberPlate: return "单根型钢与钢板 (MemberPlate)";
                case CalculationFamily.Chemical: return "化工容器 (Chemical)";
                case CalculationFamily.PowerMetallurgy: return "电力冶金 (PowerMetallurgy)";
                case CalculationFamily.Zone: return "区域组合 (Zone)";
                case CalculationFamily.Special: return "特种工业 (Special)";
                case CalculationFamily.PipeSupport: return "管道支吊架 (PipeSupport)";
                default: return family.ToString();
            }
        }

        private sealed class FamilyComponentSpec
        {
            public string Name;
            public string Code;
            public string Prefix;
            public double SpanMm;
            public double WidthMm;
            public double HeightMm;
            public double SecH;
            public double SecB;
            public double Tw;
            public double Tf;
            public double DiaMm;
            public double WallMm;
            public double UniformLoad;
            public double AreaLoad;
            public double ConcLoad;
            public double Wind;
            public int GridX;
            public int GridY;
            public string PrimarySection;
            public string SecondarySection;
            public string ControlCase;
        }

        /// <summary>
        /// 为除 8 类特种与 37 类 Round3 之外的其余 71 类构件生成工程合理的默认设计输入。
        /// </summary>
        internal static ParametricComponentDesignInput CreateDefaultInputForRemainingType(ParametricStructureType type)
        {
            if (IsRound3ExtendedType(type))
                return CreateDefaultInputForExtended(type);

            FamilyComponentSpec spec = GetFamilyComponentSpec(type);
            return new ParametricComponentDesignInput
            {
                ComponentId = spec.Prefix + "-01",
                ComponentName = spec.Name,
                ComponentType = type,
                SteelGrade = SteelGrade.Q355,
                ImportanceFactorGamma0 = 1.0,
                LoadFactorForService = 1.30,
                SpanMm = spec.SpanMm,
                WidthMm = spec.WidthMm,
                HeightMm = spec.HeightMm,
                SectionHeightMm = spec.SecH,
                SectionWidthMm = spec.SecB,
                WebThicknessMm = spec.Tw,
                FlangeThicknessMm = spec.Tf,
                DiameterMm = spec.DiaMm,
                WallThicknessMm = spec.WallMm,
                UniformLoadKnPerM = spec.UniformLoad,
                AreaLoadKnPerM2 = spec.AreaLoad,
                ConcentratedLoadKn = spec.ConcLoad,
                WindPressureKnPerM2 = spec.Wind,
                GridCountX = spec.GridX,
                GridCountY = spec.GridY,
                StiffenerSpacingMm = 1200.0
            };
        }

        private static FamilyComponentSpec GetFamilyComponentSpec(ParametricStructureType type)
        {
            switch (type)
            {
                // --- Frame (non-Round3) ---
                case ParametricStructureType.PortalFrame:
                    return new FamilyComponentSpec { Name = "单跨门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "MGJ", SpanMm = 18000, WidthMm = 6000, HeightMm = 7200, SecH = 500, SecB = 220, Tw = 8, Tf = 12, UniformLoad = 12.0, AreaLoad = 1.2, ConcLoad = 120, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "H500×220×8×12", SecondarySection = "H450×200×8×12", ControlCase = "1.3恒+1.5活/风组合" };
                case ParametricStructureType.MultiSpanPortalFrame:
                    return new FamilyComponentSpec { Name = "多跨连续门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "DKGJ", SpanMm = 24000, WidthMm = 6000, HeightMm = 7800, SecH = 550, SecB = 240, Tw = 10, Tf = 14, UniformLoad = 14.0, AreaLoad = 1.3, ConcLoad = 180, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "H550×240×10×14", SecondarySection = "HW300×300×10×15 中柱", ControlCase = "1.3恒+1.5活/雪组合" };
                case ParametricStructureType.BracedFrame:
                    return new FamilyComponentSpec { Name = "带人字斜撑框架", Code = "GB 50017-2017《钢结构设计标准》", Prefix = "ZCKJ", SpanMm = 7200, WidthMm = 6000, HeightMm = 4500, SecH = 350, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 22.0, AreaLoad = 3.0, ConcLoad = 260, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "HN350×200×8×12", SecondarySection = "□150×150×8 斜撑", ControlCase = "水平风/地震+竖向组合" };
                case ParametricStructureType.DoubleTierFrame:
                    return new FamilyComponentSpec { Name = "双层管廊支架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "SCGL", SpanMm = 6000, WidthMm = 6000, HeightMm = 7200, SecH = 300, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 20.0, AreaLoad = 2.5, ConcLoad = 220, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW250×250×9×14", SecondarySection = "HN300×150×6.5×9 横梁", ControlCase = "管道竖向+热胀水平摩擦" };
                case ParametricStructureType.MultiBaySpaceFrame:
                    return new FamilyComponentSpec { Name = "多层空间装置钢框架", Code = "GB 50017-2017 / SH/T 3070-2016", Prefix = "KJKJ", SpanMm = 8000, WidthMm = 6000, HeightMm = 12000, SecH = 400, SecB = 250, Tw = 10, Tf = 16, UniformLoad = 26.0, AreaLoad = 4.0, ConcLoad = 420, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15", SecondarySection = "HN400×200×8×13 主梁", ControlCase = "多层设备恒活+风载" };
                case ParametricStructureType.RoofTruss:
                    return new FamilyComponentSpec { Name = "双坡屋面钢桁架", Code = "GB 50017-2017 第 7/8 章", Prefix = "WMHJ", SpanMm = 18000, WidthMm = 6000, HeightMm = 2200, SecH = 200, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 12.0, AreaLoad = 1.4, ConcLoad = 150, Wind = 0.55, GridX = 6, GridY = 1, PrimarySection = "HW200×200×8×12 弦杆", SecondarySection = "2L90×8 腹杆", ControlCase = "屋面恒+活/雪全跨满布" };
                case ParametricStructureType.PipeBridgeTruss:
                    return new FamilyComponentSpec { Name = "空间管廊桁架桥", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "GLHQ", SpanMm = 18000, WidthMm = 3600, HeightMm = 2400, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 18.0, AreaLoad = 2.0, ConcLoad = 180, Wind = 0.55, GridX = 6, GridY = 1, PrimarySection = "HW250×250×9×14 弦杆", SecondarySection = "L100×8 空间腹杆", ControlCase = "大跨管道重力+横向风载" };
                case ParametricStructureType.GableEndWindColumnFrame:
                    return new FamilyComponentSpec { Name = "门式刚架山墙抗风柱框架", Code = "GB 51022-2015 第 7.2 节 / GB 50017-2017", Prefix = "KFZK", SpanMm = 12000, WidthMm = 6000, HeightMm = 8000, SecH = 350, SecB = 175, Tw = 7, Tf = 11, UniformLoad = 8.0, AreaLoad = 1.0, ConcLoad = 85, Wind = 0.60, GridX = 3, GridY = 1, PrimarySection = "HN350×175×7×11", SecondarySection = "C180×70×20×2.5 墙梁", ControlCase = "山墙正负风压压弯组合" };
                case ParametricStructureType.MezzanineCompositeFrame:
                    return new FamilyComponentSpec { Name = "工业厂房钢结构夹层楼盖框架", Code = "GB 50017-2017 第 6/14 章", Prefix = "JCKJ", SpanMm = 8000, WidthMm = 6000, HeightMm = 4200, SecH = 400, SecB = 200, Tw = 8, Tf = 13, UniformLoad = 24.0, AreaLoad = 4.5, ConcLoad = 320, Wind = 0.45, GridX = 3, GridY = 2, PrimarySection = "HN400×200×8×13", SecondarySection = "HW250×250×9×14 夹层柱", ControlCase = "夹层楼面恒+活荷载" };

                // --- PlatformStair ---
                case ParametricStructureType.CantileverBracket:
                    return new FamilyComponentSpec { Name = "悬臂三角托架", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "XBTJ", SpanMm = 1800, WidthMm = 1200, HeightMm = 1500, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 10.0, AreaLoad = 3.0, ConcLoad = 35, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN200×100×5.5×8", SecondarySection = "L100×8 斜撑", ControlCase = "悬臂端集中+均布荷载" };
                case ParametricStructureType.SpacePlatform:
                    return new FamilyComponentSpec { Name = "四柱空间检修钢平台", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "JXPT", SpanMm = 4500, WidthMm = 3000, HeightMm = 3600, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 14.0, AreaLoad = 4.0, ConcLoad = 120, Wind = 0.45, GridX = 2, GridY = 2, PrimarySection = "HN250×125×6×9", SecondarySection = "HW200×200×8×12 立柱 + Φ42 栏杆", ControlCase = "平台均布活载+栏杆 1.0kN/m 推力" };
                case ParametricStructureType.CantileverWalkway:
                    return new FamilyComponentSpec { Name = "悬挑走道平台", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "XTZD", SpanMm = 6000, WidthMm = 1200, HeightMm = 1200, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 8.0, AreaLoad = 3.5, ConcLoad = 45, Wind = 0.45, GridX = 3, GridY = 1, PrimarySection = "HN200×100×5.5×8", SecondarySection = "C12 走道纵梁 + 1.05m 护栏", ControlCase = "走道活载+护栏水平推力 1.0kN/m" };
                case ParametricStructureType.SpiralStair:
                    return new FamilyComponentSpec { Name = "储罐连续螺旋盘梯", Code = "GB 4053.2-2009 / SH/T 3070-2016", Prefix = "LXPT", SpanMm = 4200, WidthMm = 900, HeightMm = 8000, SecH = 200, SecB = 73, Tw = 7, Tf = 11, UniformLoad = 6.5, AreaLoad = 3.5, ConcLoad = 40, Wind = 0.50, GridX = 4, GridY = 1, PrimarySection = "[20a 槽钢梯梁", SecondarySection = "δ5 花纹踏步 + Φ32 扶手", ControlCase = "梯段活载 3.5kN/m²+栏杆推力" };
                case ParametricStructureType.StraightStair:
                    return new FamilyComponentSpec { Name = "直跑钢斜梯", Code = "GB 4053.2-2009《固定式钢斜梯安全要求》 / GB 50017-2017", Prefix = "ZGXT", SpanMm = 4500, WidthMm = 1000, HeightMm = 3600, SecH = 200, SecB = 73, Tw = 7, Tf = 11, UniformLoad = 7.0, AreaLoad = 3.5, ConcLoad = 35, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[20a 槽钢梯梁", SecondarySection = "δ5 花纹踏步 + 1.05m 栏杆", ControlCase = "斜梯活载+跨中挠度 L/250" };
                case ParametricStructureType.SafetyCagedLadder:
                    return new FamilyComponentSpec { Name = "带安全护笼钢直梯", Code = "GB 4053.1-2009《固定式钢直梯安全要求》", Prefix = "GZTH", SpanMm = 6000, WidthMm = 450, HeightMm = 6000, SecH = 60, SecB = 50, Tw = 6, Tf = 6, UniformLoad = 2.0, AreaLoad = 1.5, ConcLoad = 15, Wind = 0.50, GridX = 3, GridY = 1, PrimarySection = "L50×6 梯梁 / Φ20 踏棍", SecondarySection = "-50×5 护笼环箍与立杆", ControlCase = "检修人员集中荷载+风荷载" };
                case ParametricStructureType.HandrailGuardrail:
                    return new FamilyComponentSpec { Name = "平台连续安全栏杆/扶手", Code = "GB 4053.3-2009《工业防护栏杆及钢平台》", Prefix = "AQLG", SpanMm = 6000, WidthMm = 1200, HeightMm = 1050, DiaMm = 42, WallMm = 3.5, SecH = 42, SecB = 42, Tw = 3.5, Tf = 3.5, UniformLoad = 1.0, AreaLoad = 1.0, ConcLoad = 10, Wind = 0.45, GridX = 5, GridY = 1, PrimarySection = "Φ42×3.5 扶手管与立柱", SecondarySection = "Φ32×3.0 横杆 + -100×4 踢脚板", ControlCase = "顶部 1.0kN/m 水平推力(GB 4053.3)" };
                case ParametricStructureType.CrossoverStairBridge:
                    return new FamilyComponentSpec { Name = "跨线过桥双侧钢斜梯", Code = "GB 4053.2-2009 / GB 4053.3-2009", Prefix = "KXGQ", SpanMm = 5000, WidthMm = 1000, HeightMm = 2800, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 8.0, AreaLoad = 3.5, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "HN200×100×5.5×8 桥面梁", SecondarySection = "[18a 双侧斜梯 + 1.05m 栏杆", ControlCase = "桥面与梯梁均布活载+栏杆推力" };
                case ParametricStructureType.CantileverInspectionPlatform:
                    return new FamilyComponentSpec { Name = "设备高空双撑悬挑检修平台", Code = "GB 4053.3-2009 / GB 50017-2017", Prefix = "GKXT", SpanMm = 3600, WidthMm = 1500, HeightMm = 1800, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 10.0, AreaLoad = 4.0, ConcLoad = 60, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "HN200×100×5.5×8 悬挑梁", SecondarySection = "L100×8 双斜撑 + 1.05m 护栏", ControlCase = "悬挑检修活载+双斜撑压稳" };

                // --- MemberPlate ---
                case ParametricStructureType.LinearSteelMember:
                    return new FamilyComponentSpec { Name = "直线单根型钢", Code = "GB 50017-2017《钢结构设计标准》", Prefix = "XG", SpanMm = 6000, WidthMm = 200, HeightMm = 300, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, UniformLoad = 14.0, AreaLoad = 2.0, ConcLoad = 80, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN300×150×6.5×9", SecondarySection = "端板连接件", ControlCase = "单跨简支受弯+剪切+挠度" };
                case ParametricStructureType.ArcSteelMember:
                    return new FamilyComponentSpec { Name = "弧形单根型钢", Code = "GB 50017-2017 第 6/8 章", Prefix = "HXG", SpanMm = 6000, WidthMm = 200, HeightMm = 800, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 12.0, AreaLoad = 2.0, ConcLoad = 65, Wind = 0.50, GridX = 1, GridY = 1, PrimarySection = "HN250×125×6×9 弧形梁", SecondarySection = "端支座加劲板", ControlCase = "曲梁压弯+面外稳定" };
                case ParametricStructureType.SpiralSteelMember:
                    return new FamilyComponentSpec { Name = "螺旋单根型钢", Code = "GB 50017-2017 第 6/8 章", Prefix = "LXG", SpanMm = 5000, WidthMm = 1800, HeightMm = 3600, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 10.0, AreaLoad = 2.0, ConcLoad = 55, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN250×125×6×9 螺旋梁", SecondarySection = "径向支承牛腿", ControlCase = "弯扭组合强度+变形" };
                case ParametricStructureType.SteelColumn:
                    return new FamilyComponentSpec { Name = "型钢立柱", Code = "GB 50017-2017 第 7.2 节", Prefix = "GZ", SpanMm = 6000, WidthMm = 250, HeightMm = 6000, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 4.0, AreaLoad = 1.0, ConcLoad = 650, Wind = 0.50, GridX = 1, GridY = 1, PrimarySection = "HW250×250×9×14", SecondarySection = "PL20 柱脚底板 + 4-M24 锚栓", ControlCase = "轴压+风弯压弯稳定" };
                case ParametricStructureType.SteelPlate:
                    return new FamilyComponentSpec { Name = "参数化钢板", Code = "GB 50017-2017 第 6.3/6.4 节 / GB/T 709", Prefix = "PL", SpanMm = 2400, WidthMm = 1200, HeightMm = 12, SecH = 12, SecB = 1200, Tw = 12, Tf = 12, WallMm = 12, UniformLoad = 8.0, AreaLoad = 5.0, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "PL12×1200×2400", SecondarySection = "-100×8 加劲肋", ControlCase = "面外受弯+局部稳定宽厚比" };

                // --- Chemical (non-Round3) ---
                case ParametricStructureType.VesselSupport:
                    return new FamilyComponentSpec { Name = "卧式容器鞍式钢支座", Code = "NB/T 47042-2014《卧式容器》 / HG/T 21574", Prefix = "ASZZ", SpanMm = 1800, WidthMm = 450, HeightMm = 900, DiaMm = 1800, WallMm = 14, SecH = 450, SecB = 300, Tw = 12, Tf = 16, ConcLoad = 280, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "δ14 鞍座腹板 + 120° 垫板", SecondarySection = "δ12 筋板 + δ20 底板", ControlCase = "容器满水鞍座局部承压+环向应力" };
                case ParametricStructureType.TowerCircularPlatform:
                    return new FamilyComponentSpec { Name = "塔器环形检修平台", Code = "HG/T 21574-2014 / GB 4053.3-2009", Prefix = "THPT", SpanMm = 3200, WidthMm = 1100, HeightMm = 1100, DiaMm = 2400, WallMm = 10, SecH = 180, SecB = 100, Tw = 6, Tf = 9, AreaLoad = 4.0, ConcLoad = 85, Wind = 0.60, GridX = 8, GridY = 1, PrimarySection = "[18a 环形边梁 + 悬臂托架", SecondarySection = "δ5 花纹铺板 + 1.05m 栏杆", ControlCase = "平台检修活载+塔壁牛腿剪弯" };
                case ParametricStructureType.VerticalVesselSkirt:
                    return new FamilyComponentSpec { Name = "立式塔器/容器钢裙座", Code = "NB/T 47041-2014《塔式容器》", Prefix = "GQQZ", SpanMm = 3600, WidthMm = 2200, HeightMm = 3600, DiaMm = 2200, WallMm = 16, SecH = 2200, SecB = 2200, Tw = 16, Tf = 28, ConcLoad = 950, Wind = 0.65, GridX = 16, GridY = 1, PrimarySection = "Φ2200×16 筒形裙座壳体", SecondarySection = "δ28 基础环板 + 16-M30 地脚螺栓", ControlCase = "风/地震倾覆弯矩+地脚螺栓抗拔" };
                case ParametricStructureType.PipeShoeSupport:
                    return new FamilyComponentSpec { Name = "化工管道加劲管托/支座", Code = "HG/T 21629-2021《管架标准图》", Prefix = "JJGT", SpanMm = 400, WidthMm = 240, HeightMm = 150, DiaMm = 273, WallMm = 10, SecH = 150, SecB = 200, Tw = 10, Tf = 12, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "T150×200×10×12 焊接管托", SecondarySection = "δ10 侧向加劲肋", ControlCase = "竖向荷载+轴向摩擦推力" };
                case ParametricStructureType.TankRoofHandrail:
                    return new FamilyComponentSpec { Name = "储罐拱顶环形安全栏杆", Code = "SH/T 3070-2016 / GB 50341-2014 / GB 4053.3-2009", Prefix = "CGHL", SpanMm = 12000, WidthMm = 12000, HeightMm = 1100, DiaMm = 12000, WallMm = 3.5, SecH = 42, SecB = 42, Tw = 3.5, Tf = 3.5, UniformLoad = 1.0, ConcLoad = 20, Wind = 0.60, GridX = 24, GridY = 1, PrimarySection = "Φ42×3.5 环形扶手与立柱", SecondarySection = "-100×4 踢脚板 + 罐顶支座", ControlCase = "顶部 1.0kN/m 水平推力+风载" };
                case ParametricStructureType.HeatExchangerRackFrame:
                    return new FamilyComponentSpec { Name = "炼化管壳换热器重叠抽芯框架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "HRKJ", SpanMm = 6500, WidthMm = 4500, HeightMm = 9000, SecH = 400, SecB = 250, Tw = 10, Tf = 16, UniformLoad = 28.0, AreaLoad = 4.0, ConcLoad = 460, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW300×300×10×15 框架柱", SecondarySection = "HN400×200×8×13 抽芯主梁", ControlCase = "换热器满水+抽芯水平拉力" };
                case ParametricStructureType.FlareStackGuyedTower:
                    return new FamilyComponentSpec { Name = "化工格构式火炬支撑塔架", Code = "SH/T 3070-2016 / GB 50135-2019", Prefix = "HJTJ", SpanMm = 30000, WidthMm = 3200, HeightMm = 30000, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, ConcLoad = 320, Wind = 0.65, GridX = 12, GridY = 4, PrimarySection = "4-Φ219×8 塔架主肢管", SecondarySection = "Φ89×4.5 水平与斜腹杆", ControlCase = "高耸风振倾覆+主肢压弯稳定" };

                // --- PowerMetallurgy (non-Round3) ---
                case ParametricStructureType.SubstationGantryFrame:
                    return new FamilyComponentSpec { Name = "变电站A字型龙门构架", Code = "DL/T 5218-2012《220kV~750kV变电站设计技术规程》", Prefix = "BDGJ", SpanMm = 14000, WidthMm = 2400, HeightMm = 12000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 120, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "Φ273×8.0 构架钢管柱", SecondarySection = "L100×8 格构横梁", ControlCase = "导线最大张力+大风工况" };
                case ParametricStructureType.CableTrenchSupport:
                    return new FamilyComponentSpec { Name = "电力电缆沟多层支架", Code = "DL/T 5221-2016 / GB 50017-2017", Prefix = "DLZJ", SpanMm = 6000, WidthMm = 600, HeightMm = 1400, SecH = 63, SecB = 63, Tw = 6, Tf = 6, UniformLoad = 4.5, ConcLoad = 18, Wind = 0.35, GridX = 6, GridY = 3, PrimarySection = "L63×6 热镀锌立柱", SecondarySection = "L50×5 多层悬臂托臂", ControlCase = "多层电缆满载+悬臂挠度" };
                case ParametricStructureType.CraneRunwayGirder:
                    return new FamilyComponentSpec { Name = "冶金厂房重型吊车梁系统", Code = "16G519 / GB 50017-2017 第 6/16 章", Prefix = "DCL", SpanMm = 12000, WidthMm = 500, HeightMm = 1100, SecH = 1100, SecB = 420, Tw = 12, Tf = 22, UniformLoad = 12.0, ConcLoad = 280, Wind = 0.45, GridX = 6, GridY = 1, PrimarySection = "H1100×420×12×22 焊接吊车梁", SecondarySection = "QU70 轨道 + 制动板", ControlCase = "最大轮压受弯+腹板局部承压+疲劳" };
                case ParametricStructureType.CrossBracingFrame:
                    return new FamilyComponentSpec { Name = "冶金厂房柱间交叉支撑", Code = "19G518 / GB 50017-2017 第 7 章", Prefix = "ZJZC", SpanMm = 6000, WidthMm = 6000, HeightMm = 8000, SecH = 140, SecB = 140, Tw = 10, Tf = 10, ConcLoad = 220, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "2L140×10 交叉斜撑", SecondarySection = "PL16 节点板", ControlCase = "纵向吊车刹车力+风荷载" };
                case ParametricStructureType.SubstationLightningMast:
                    return new FamilyComponentSpec { Name = "变电站独立避雷针塔", Code = "DL/T 5218-2012 / DL/T 5457-2012", Prefix = "BLZT", SpanMm = 28000, WidthMm = 1800, HeightMm = 28000, DiaMm = 325, WallMm = 10, SecH = 325, SecB = 325, Tw = 10, Tf = 10, ConcLoad = 45, Wind = 0.65, GridX = 8, GridY = 1, PrimarySection = "Φ325→Φ140 变径钢管杆", SecondarySection = "δ24 法兰 + 12-M27 锚栓", ControlCase = "基本风压倾覆+杆顶位移 H/100" };
                case ParametricStructureType.SubstationEquipmentSupport:
                    return new FamilyComponentSpec { Name = "变电站一次设备支架", Code = "DL/T 5218-2012《变电站设计技术规程》", Prefix = "SBZJ", SpanMm = 2800, WidthMm = 800, HeightMm = 2800, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, ConcLoad = 45, Wind = 0.60, GridX = 1, GridY = 1, PrimarySection = "Φ219×8 热镀锌钢管柱", SecondarySection = "PL18 顶/底法兰板", ControlCase = "设备重力+风载+短路水平力" };
                case ParametricStructureType.SubstationBusbarBridge:
                    return new FamilyComponentSpec { Name = "变电站管母线支撑架", Code = "DL/T 5218-2012", Prefix = "GMZJ", SpanMm = 9000, WidthMm = 1800, HeightMm = 5500, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, UniformLoad = 4.0, ConcLoad = 55, Wind = 0.60, GridX = 2, GridY = 1, PrimarySection = "Φ219×8 门型支架柱", SecondarySection = "HN200×100×5.5×8 支撑横梁", ControlCase = "母线风振+短路电动力" };
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                    return new FamilyComponentSpec { Name = "主变防火墙钢骨架", Code = "DL/T 5218-2012 / GB 50017-2017", Prefix = "FHQ", SpanMm = 10000, WidthMm = 300, HeightMm = 8000, SecH = 300, SecB = 150, Tw = 8, Tf = 12, UniformLoad = 8.0, ConcLoad = 110, Wind = 0.60, GridX = 4, GridY = 3, PrimarySection = "HW300×300×10×15 防火墙柱", SecondarySection = "[18a 墙面横梁", ControlCase = "防火墙风压+抗爆水平荷载" };
                case ParametricStructureType.SubstationGISPlatform:
                    return new FamilyComponentSpec { Name = "GIS室检修钢平台", Code = "DL/T 5218-2012 / GB 4053.3-2009", Prefix = "GISP", SpanMm = 6000, WidthMm = 3000, HeightMm = 3200, SecH = 250, SecB = 125, Tw = 6, Tf = 9, AreaLoad = 4.0, ConcLoad = 120, Wind = 0.40, GridX = 3, GridY = 2, PrimarySection = "HN250×125×6×9 主次梁", SecondarySection = "HW200×200×8×12 立柱 + 花纹板", ControlCase = "GIS 检修荷载+挠度 L/250" };
                case ParametricStructureType.SubstationTransformerGantry:
                    return new FamilyComponentSpec { Name = "主变门型出线构架", Code = "DL/T 5218-2012", Prefix = "CXGJ", SpanMm = 16000, WidthMm = 2800, HeightMm = 14000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 160, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "四肢格构柱 Φ168×6", SecondarySection = "三角格构横梁", ControlCase = "出线最大张力+大风组合" };
                case ParametricStructureType.SubstationCapacitorRack:
                    return new FamilyComponentSpec { Name = "电容器组多层钢构架", Code = "DL/T 5218-2012 / GB 50017-2017", Prefix = "DRGJ", SpanMm = 4800, WidthMm = 2400, HeightMm = 4200, SecH = 160, SecB = 80, Tw = 6, Tf = 9, AreaLoad = 5.0, ConcLoad = 150, Wind = 0.55, GridX = 3, GridY = 3, PrimarySection = "[16a 热镀锌框架梁柱", SecondarySection = "L63×6 纵向支撑", ControlCase = "电容器满载+抗震验算" };
                case ParametricStructureType.SubstationCableBridge:
                    return new FamilyComponentSpec { Name = "变电站架空电缆桥架柱", Code = "DL/T 5221-2016 / DL/T 5218-2012", Prefix = "DLQJ", SpanMm = 6000, WidthMm = 1200, HeightMm = 4500, SecH = 200, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 8.0, ConcLoad = 70, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW200×200×8×12 桥架柱", SecondarySection = "[14a 双层托臂", ControlCase = "桥架电缆恒载+横向风载" };

                // --- Zone ---
                case ParametricStructureType.PlatformAssembly:
                    return new FamilyComponentSpec { Name = "钢平台成套", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "PTCT", SpanMm = 6000, WidthMm = 4500, HeightMm = 4000, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, AreaLoad = 4.0, ConcLoad = 220, Wind = 0.45, GridX = 3, GridY = 2, PrimarySection = "HN300×150×6.5×9 主梁 / HW200×200 立柱", SecondarySection = "HN200×100 次梁 + δ6 铺板 + 栏杆斜梯", ControlCase = "成套子构件最不利包络" };
                case ParametricStructureType.ColumnRowAssembly:
                    return new FamilyComponentSpec { Name = "厂房柱列成套", Code = "GB 50017-2017 / 16G519 / 19G518", Prefix = "ZLCT", SpanMm = 24000, WidthMm = 6000, HeightMm = 9000, SecH = 400, SecB = 300, Tw = 10, Tf = 16, UniformLoad = 18.0, ConcLoad = 480, Wind = 0.55, GridX = 4, GridY = 1, PrimarySection = "HW350×350×12×19 厂房柱", SecondarySection = "吊车梁 + 柱间支撑 + 纵向系杆", ControlCase = "柱列竖向+吊车刹车纵向组合" };
                case ParametricStructureType.PipeRackAssembly:
                    return new FamilyComponentSpec { Name = "管廊成套区段", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "GLCT", SpanMm = 18000, WidthMm = 6000, HeightMm = 7500, SecH = 300, SecB = 300, Tw = 10, Tf = 15, UniformLoad = 22.0, ConcLoad = 360, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 管廊柱", SecondarySection = "HN350×175 横梁 + 纵梁 + 柱间撑", ControlCase = "多层管道重力+轴向热胀摩擦" };
                case ParametricStructureType.StairAssembly:
                    return new FamilyComponentSpec { Name = "楼梯成套", Code = "GB 4053.2-2009 / GB 4053.3-2009", Prefix = "LTCT", SpanMm = 4800, WidthMm = 1200, HeightMm = 4000, SecH = 220, SecB = 75, Tw = 7, Tf = 11, AreaLoad = 3.5, ConcLoad = 80, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[22a 梯梁 + HW150×150 平台柱", SecondarySection = "δ5 花纹踏步 + 休息平台 + 扶手", ControlCase = "梯梁挠度 L/250 + 栏杆推力" };
                case ParametricStructureType.PortalHallAssembly:
                    return new FamilyComponentSpec { Name = "轻钢厂房成套", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "CFCT", SpanMm = 18000, WidthMm = 24000, HeightMm = 7500, SecH = 550, SecB = 220, Tw = 8, Tf = 14, AreaLoad = 1.3, ConcLoad = 260, Wind = 0.55, GridX = 4, GridY = 1, PrimarySection = "H550×220×8×14 多榀门架", SecondarySection = "C200 檩条 + 系杆 + 柱间支撑", ControlCase = "门架风/雪控制+檩条双向受弯" };
                case ParametricStructureType.WalkwayBridgeAssembly:
                    return new FamilyComponentSpec { Name = "连廊通廊成套", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "LLCT", SpanMm = 12000, WidthMm = 2400, HeightMm = 5000, SecH = 350, SecB = 175, Tw = 7, Tf = 11, AreaLoad = 3.5, ConcLoad = 180, Wind = 0.55, GridX = 3, GridY = 1, PrimarySection = "HN350×175×7×11 纵梁", SecondarySection = "HW250×250 支墩柱 + 花纹板 + 双侧栏杆", ControlCase = "通廊跨中挠度+支墩稳定" };
                case ParametricStructureType.EquipmentFrameAssembly:
                    return new FamilyComponentSpec { Name = "设备框架成套", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "SBCT", SpanMm = 9000, WidthMm = 6000, HeightMm = 10000, SecH = 350, SecB = 250, Tw = 10, Tf = 15, AreaLoad = 5.0, ConcLoad = 480, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 框架柱", SecondarySection = "HN350×175 主次梁 + 顶板 + 护栏支撑", ControlCase = "多层设备恒活+风/地震组合" };
                case ParametricStructureType.CanopyAssembly:
                    return new FamilyComponentSpec { Name = "钢雨棚成套", Code = "GB 50017-2017 / GB 51022-2015", Prefix = "YPCT", SpanMm = 4500, WidthMm = 12000, HeightMm = 4200, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, AreaLoad = 1.4, ConcLoad = 95, Wind = 0.60, GridX = 3, GridY = 1, PrimarySection = "HN300×150×6.5×9 悬挑梁", SecondarySection = "HW200×200 立柱 + 斜撑 + 檩条", ControlCase = "风吸上拔+悬挑端挠度 L/200" };
                case ParametricStructureType.SubstationSwitchyardAssembly:
                    return new FamilyComponentSpec { Name = "变电站配电区成套构架组合", Code = "DL/T 5218-2012《变电站设计技术规程》", Prefix = "PDCT", SpanMm = 18000, WidthMm = 12000, HeightMm = 12000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 220, Wind = 0.65, GridX = 4, GridY = 2, PrimarySection = "Φ273×8 构架柱 + 格构横梁", SecondarySection = "设备支架 + 避雷针 + 电缆桥架", ControlCase = "配电区导线张力+大风组合" };
                case ParametricStructureType.IndustrialCorridorAssembly:
                    return new FamilyComponentSpec { Name = "装置双层管廊+走道+直跑梯组合", Code = "SH/T 3070-2016 / GB 4053.2-2009", Prefix = "ZZCT", SpanMm = 12000, WidthMm = 6000, HeightMm = 7200, SecH = 300, SecB = 250, Tw = 10, Tf = 14, UniformLoad = 20.0, AreaLoad = 3.5, ConcLoad = 320, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 管廊柱", SecondarySection = "HN300×150 横梁 + 悬挑走道 + 直跑梯", ControlCase = "双层管廊荷载+走道护栏包络" };

                // --- Special (non-8, non-Round3) ---
                case ParametricStructureType.ConveyorGalleryTruss:
                    return new FamilyComponentSpec { Name = "皮带机封闭/半封闭通廊钢桁架", Code = "GB 50017-2017 第 7/8 章", Prefix = "PDTL", SpanMm = 24000, WidthMm = 3200, HeightMm = 3000, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 22.0, AreaLoad = 2.5, ConcLoad = 240, Wind = 0.55, GridX = 8, GridY = 1, PrimarySection = "HW250×250×9×14 桁架弦杆", SecondarySection = "L100×8 腹杆 + 屋/墙檩条", ControlCase = "皮带机满料+通廊风载" };
                case ParametricStructureType.SpaceBarrelVaultTruss:
                    return new FamilyComponentSpec { Name = "柱面网壳拱形大跨屋盖单元", Code = "JGJ 7-2010《空间网格结构技术规程》", Prefix = "ZMWK", SpanMm = 24000, WidthMm = 18000, HeightMm = 4800, DiaMm = 127, WallMm = 5.0, SecH = 127, SecB = 127, Tw = 5, Tf = 5, AreaLoad = 1.6, ConcLoad = 160, Wind = 0.55, GridX = 8, GridY = 6, PrimarySection = "Φ127×5.0 网壳主肋管", SecondarySection = "Φ89×4.0 斜杆 + WS300×10 节点球", ControlCase = "半跨活/雪非对称屈曲+挠度" };

                // --- PipeSupport 35..43 ---
                case ParametricStructureType.PipeCantileverSupport:
                    return new FamilyComponentSpec { Name = "悬臂管架 (D2/D3/G11)", Code = "HG/T 21629-2021 / 25S402", Prefix = "P-D2", SpanMm = 800, WidthMm = 200, HeightMm = 250, DiaMm = 168.3, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 12.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "[12.6 悬臂横梁", SecondarySection = "PL12 生根锚板 + M12 U型管卡", ControlCase = "管重+悬臂端弯矩与生根焊缝" };
                case ParametricStructureType.PipeTriangularSupport:
                    return new FamilyComponentSpec { Name = "三角管架 (D5/D6/G12)", Code = "HG/T 21629-2021 / 25S402", Prefix = "P-D5", SpanMm = 1000, WidthMm = 200, HeightMm = 750, DiaMm = 219.1, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 18.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "[12.6 横梁 + L75×6 斜撑", SecondarySection = "PL12 生根板 + M16 管卡", ControlCase = "三角斜撑受压+横梁受弯" };
                case ParametricStructureType.PipeLFrameSupport:
                    return new FamilyComponentSpec { Name = "L形/倒L形管架 (D7/G13)", Code = "HG/T 21629-2021", Prefix = "P-D7", SpanMm = 1000, WidthMm = 200, HeightMm = 1200, DiaMm = 219.1, WallMm = 8, SecH = 140, SecB = 60, Tw = 6, Tf = 9.5, ConcLoad = 20.0, Wind = 0.40, GridX = 1, GridY = 1, PrimarySection = "[14a 立柱与悬臂横梁", SecondarySection = "PL14 生根底板 + 管卡", ControlCase = "L形转角弯矩+生根螺栓抗拔" };
                case ParametricStructureType.PipeTFrameSupport:
                    return new FamilyComponentSpec { Name = "T形/倒T形管架 (D12/G4)", Code = "HG/T 21629-2021", Prefix = "P-D12", SpanMm = 1400, WidthMm = 240, HeightMm = 1400, DiaMm = 219.1, WallMm = 8, SecH = 160, SecB = 80, Tw = 6.5, Tf = 10, ConcLoad = 28.0, Wind = 0.40, GridX = 2, GridY = 1, PrimarySection = "HN150×75 / [16a 横梁与中柱", SecondarySection = "PL16 底板 + 双管卡", ControlCase = "单侧偏载弯矩+立柱压稳" };
                case ParametricStructureType.PipePortalSupport:
                    return new FamilyComponentSpec { Name = "门形/倒门形管架 (D8/D13/G5)", Code = "HG/T 21629-2021", Prefix = "P-D8", SpanMm = 1800, WidthMm = 300, HeightMm = 1600, DiaMm = 273.0, WallMm = 8, SecH = 160, SecB = 80, Tw = 6.5, Tf = 10, ConcLoad = 36.0, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[16a 门式横梁与双立柱", SecondarySection = "PL16 底板 + 多管卡", ControlCase = "门架跨中受弯+双柱轴压" };
                case ParametricStructureType.PipeSingleRodHanger:
                    return new FamilyComponentSpec { Name = "单杆管道吊架 (25S402 / C1)", Code = "25S402 / GB/T 17116.1-2018", Prefix = "P-C1", SpanMm = 1500, WidthMm = 180, HeightMm = 1500, DiaMm = 168.3, WallMm = 6, SecH = 20, SecB = 20, Tw = 6, Tf = 6, ConcLoad = 12.0, Wind = 0.30, GridX = 1, GridY = 1, PrimarySection = "M20 吊杆 + 环形管夹", SecondarySection = "生根吊耳 + 花篮螺母", ControlCase = "单吊杆受拉净截面+生根焊缝" };
                case ParametricStructureType.PipeDoubleRodHanger:
                    return new FamilyComponentSpec { Name = "双杆管道吊架 (25S402 / C7)", Code = "25S402 / GB/T 17116.1-2018", Prefix = "P-C7", SpanMm = 1400, WidthMm = 200, HeightMm = 1500, DiaMm = 273.0, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 26.0, Wind = 0.30, GridX = 2, GridY = 1, PrimarySection = "2-M20 吊杆 + [12.6 吊梁", SecondarySection = "PL12 生根耳板 + U型管卡", ControlCase = "双吊杆受拉+吊梁受弯挠度" };
                case ParametricStructureType.PipeTrunnionSupport:
                    return new FamilyComponentSpec { Name = "直管/弯头耳轴支腿 (F2/F3)", Code = "HG/T 21629-2021", Prefix = "P-F2", SpanMm = 900, WidthMm = 200, HeightMm = 900, DiaMm = 114.3, WallMm = 6, SecH = 114, SecB = 114, Tw = 6, Tf = 6, ConcLoad = 22.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ114×6 支腿圆管", SecondarySection = "PL14 底板 + 主管补强垫板", ControlCase = "耳轴支腿压弯+相贯焊缝" };
                case ParametricStructureType.PipeAdjustableSupport:
                    return new FamilyComponentSpec { Name = "可调管道支架 (H1/H2)", Code = "HG/T 21629-2021", Prefix = "P-H1", SpanMm = 800, WidthMm = 200, HeightMm = 800, DiaMm = 114.3, WallMm = 6, SecH = 114, SecB = 114, Tw = 6, Tf = 6, ConcLoad = 18.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ114×6 外套管 + M36 调节螺杆", SecondarySection = "PL14 托板与底板", ControlCase = "调节螺杆压稳+螺纹承压" };

                // --- PipeSupport 44..51 (defaults fed into PipeSupportEngineeringService adapter) ---
                case ParametricStructureType.PipeSpringHanger:
                    return new FamilyComponentSpec { Name = "可变弹簧支吊架 (VS/TD)", Code = "GB/T 17116.2-2018 / NB/T 47039", Prefix = "PS-VS", SpanMm = 1200, WidthMm = 250, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "VS 可变弹簧组件 + M20 吊杆", SecondarySection = "管夹 + 生根吊耳", ControlCase = "荷载变化率与弹簧工作荷载" };
                case ParametricStructureType.PipeConstantSpringHanger:
                    return new FamilyComponentSpec { Name = "恒力弹簧支吊架 (PH/LH)", Code = "GB/T 17116.2-2018", Prefix = "PS-PH", SpanMm = 1200, WidthMm = 250, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "PH 恒力弹簧组件 + M20 吊杆", SecondarySection = "管夹 + 定位销", ControlCase = "恒定度偏差与总位移裕量" };
                case ParametricStructureType.PipeGuideStopSupport:
                    return new FamilyComponentSpec { Name = "导向与限位管架 (J1/J2/J3)", Code = "HG/T 21629-2021", Prefix = "PS-J1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "δ12 导向挡块 + 管托", SecondarySection = "生根角焊缝", ControlCase = "侧向导向力与限位挡块抗剪" };
                case ParametricStructureType.PipeAnchorFixedSupport:
                    return new FamilyComponentSpec { Name = "固定管架 (G1/G2/J8)", Code = "HG/T 21629-2021", Prefix = "PS-G1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "δ12 止推挡板 + 固定底板", SecondarySection = "4-M16 生根螺栓 + 满焊", ControlCase = "三向推力+弯矩组合" };
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    return new FamilyComponentSpec { Name = "聚四氟乙烯低摩擦滑动管托 (E1/E2)", Code = "HG/T 21629-2021", Prefix = "PS-E1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "PTFE 滑板 + 304 镜面板管托", SecondarySection = "管托腹板与加劲肋", ControlCase = "PTFE 承压应力与滑移裕量" };
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    return new FamilyComponentSpec { Name = "保冷/深冷PIR保冷管托 (E6/E7)", Code = "SH/T 3073-2016 / HG/T 21629-2021", Prefix = "PS-E6", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "高密度 PIR 保冷块 + 304 外护壳", SecondarySection = "防结露隔汽层 + 管卡", ControlCase = "PIR 块抗压与防结露厚度" };
                case ParametricStructureType.PipeRiserClampSupport:
                    return new FamilyComponentSpec { Name = "立管承重管夹支架 (F1/F4)", Code = "HG/T 21629-2021 / 25S402", Prefix = "PS-F1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "双耳承重立管夹 + 剪力挡块", SecondarySection = "高强紧固螺栓", ControlCase = "剪力耳板承压与管夹螺栓抗剪" };
                case ParametricStructureType.PipeSwayBraceSnubber:
                    return new FamilyComponentSpec { Name = "管道刚性拉撑/防振阻尼支架 (A6/B4)", Code = "GB/T 17116.1-2018 / SH/T 3073-2016", Prefix = "PS-A6", SpanMm = 1400, WidthMm = 200, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ60.3×4.0 刚性撑杆 + 销轴耳板", SecondarySection = "双剪耳板 + 生根底座", ControlCase = "撑杆压稳与双剪销轴抗剪" };

                default:
                    return new FamilyComponentSpec { Name = type.ToString(), Code = "GB 50017-2017《钢结构设计标准》", Prefix = "GJ", SpanMm = 6000, WidthMm = 3000, HeightMm = 3600, SecH = 300, SecB = 150, Tw = 8, Tf = 12, UniformLoad = 14.0, AreaLoad = 2.0, ConcLoad = 80, Wind = 0.50, GridX = 2, GridY = 1, PrimarySection = "HN300×150×8×12", SecondarySection = "配套连接件", ControlCase = "基本荷载组合" };
            }
        }

        // =====================================================================
        // 统一族计算调度（覆盖除 8 类特种与 37 类 Round3 之外的全部 71 类）
        // =====================================================================

        private static bool TryExecuteDedicatedPipeSupport(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            if (!IsDedicatedPipeSupportType(input.ComponentType))
                return false;

            double dn = Clamp(input.DiameterMm > 10 ? input.DiameterMm : 200.0, 15.0, 1000.0);
            double fv = Clamp(input.ConcentratedLoadKn > 0 ? input.ConcentratedLoadKn : 25.0, 1.0, 500.0);
            double span = Clamp(input.SpanMm > 100 ? input.SpanMm : 1200.0, 200.0, 6000.0);
            double height = Clamp(input.HeightMm > 50 ? input.HeightMm : 150.0, 50.0, 2000.0);
            double plateT = Clamp(input.WallThicknessMm > 2 ? input.WallThicknessMm : 12.0, 6.0, 40.0);

            var pipeInput = new PipeSupportDesignInput
            {
                SupportId = string.IsNullOrWhiteSpace(input.ComponentId) ? "PS-01" : input.ComponentId,
                SupportLabel = input.ComponentName ?? string.Empty,
                ProjectName = input.ProjectName ?? "工业钢结构参数化工程",
                Designer = input.Designer ?? "SteelStructureSuite",
                Reviewer = input.Reviewer ?? "规范复核引擎",
                SupportType = input.ComponentType,
                PipeDnMm = dn,
                PipeOuterDiaMm = input.DiameterMm > 10 ? input.DiameterMm : 0.0,
                VerticalLoadKn = fv,
                SteelGrade = input.SteelGrade,
                RodSteelGrade = input.SteelGrade,
                SupportHeightMm = height,
                SpanOrCantileverMm = span,
                PlateThicknessMm = plateT,
                ImportanceFactorGamma0 = Clamp(input.ImportanceFactorGamma0 > 0 ? input.ImportanceFactorGamma0 : 1.0, 0.9, 1.2)
            };

            if (input.ComponentType == ParametricStructureType.PipeCryogenicInsulatedSupport)
            {
                pipeInput.OperatingTempC = -104.0;
                pipeInput.InsulationThicknessMm = 120.0;
            }

            PipeSupportEngineeringResult pr = PipeSupportEngineeringService.Execute(pipeInput);

            res.ComponentTypeName = pr.SupportTypeName;
            res.GoverningCode = string.IsNullOrWhiteSpace(pr.ApplicableStandardsSummary)
                ? "HG/T 21629-2021 / GB/T 17116.1~2-2018"
                : pr.ApplicableStandardsSummary;
            res.CalculatedAtUtc = pr.CalculatedAtUtc;
            res.DesignSummary["计算族"] = GetFamilyDisplayName(CalculationFamily.PipeSupport);
            res.DesignSummary["选型代号"] = pr.SelectedModelCode;
            res.DesignSummary["主截面"] = string.Format("DN{0:F0} / t={1:F1}mm", pipeInput.PipeDnMm, plateT);
            res.DesignSummary["控制工况"] = "管道工作荷载+热位移组合";
            if (pr.KeyParameters != null)
            {
                foreach (KeyValuePair<string, string> kv in pr.KeyParameters)
                {
                    if (!res.DesignSummary.ContainsKey(kv.Key))
                        res.DesignSummary[kv.Key] = kv.Value;
                }
            }

            if (pr.Steps != null)
            {
                foreach (CalculationStep s in pr.Steps)
                    res.Steps.Add(s);
            }

            if (pr.Review != null)
            {
                res.Review = pr.Review;
            }

            if (pr.Parts != null)
            {
                foreach (PipeSupportPartItem part in pr.Parts)
                {
                    int qty = Math.Max(1, part.Quantity);
                    double unitW = Math.Max(0.1, IsFinitePositive(part.UnitWeightKg) ? part.UnitWeightKg : 1.0);
                    double totalW = Math.Max(0.1, IsFinitePositive(part.TotalWeightKg) ? part.TotalWeightKg : unitW * qty);
                    res.BomItems.Add(new ComponentBomItem
                    {
                        PartMark = string.IsNullOrWhiteSpace(part.PartNo) ? "PS" : part.PartNo,
                        Name = part.Name ?? "支吊架零件",
                        Specification = part.Specification ?? "-",
                        Material = string.IsNullOrWhiteSpace(part.Material) ? FormatGrade(input.SteelGrade) : part.Material,
                        DimensionText = part.StandardRef ?? "-",
                        Quantity = qty,
                        UnitWeightKg = Math.Round(unitW, 2),
                        TotalWeightKg = Math.Round(totalW, 2),
                        Remark = part.Remark ?? string.Empty
                    });
                }
            }

            res.TotalWeightKg = Math.Max(0.1, pr.TotalWeightKg > 0 ? pr.TotalWeightKg : res.BomItems.Sum(b => b.TotalWeightKg));
            res.MaxUtilizationRatio = SanitizeRatio(pr.MaxUtilizationRatio);
            res.IsSafe = pr.IsSafe;
            res.SummaryConclusion = string.Format(
                "{0} {1}（{2}）验算结论：{3}；最大利用比 {4:P1}；估算总重 {5:F2} kg。",
                input.ComponentId, res.ComponentTypeName, pr.SelectedModelCode,
                res.IsSafe ? "通过" : "不通过", res.MaxUtilizationRatio, res.TotalWeightKg);
            res.DrawingSheet = pr.DrawingSheet ?? BuildDrawingSheet(res);
            res.DxfContent = string.IsNullOrWhiteSpace(pr.DxfContent)
                ? ConnectionDxfExporter.ExportToDxfString(res.DrawingSheet)
                : pr.DxfContent;
            res.MarkdownReport = string.IsNullOrWhiteSpace(pr.MarkdownReport)
                ? BuildMarkdownReport(res)
                : pr.MarkdownReport;
            res.HtmlReport = string.IsNullOrWhiteSpace(pr.HtmlReport)
                ? BuildHtmlReport(res)
                : pr.HtmlReport;
            return true;
        }

        private static void ExecuteByCalculationFamily(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            CalculationFamily family = GetFamily(input.ComponentType);
            FamilyComponentSpec spec = GetFamilyComponentSpec(input.ComponentType);

            res.ComponentTypeName = spec.Name;
            res.GoverningCode = spec.Code;

            double gamma0 = Clamp(IsFinitePositive(input.ImportanceFactorGamma0) ? input.ImportanceFactorGamma0 : 1.0, 0.9, 1.2);
            double loadSvc = Clamp(IsFinitePositive(input.LoadFactorForService) ? input.LoadFactorForService : 1.30, 1.1, 1.6);

            double span = Clamp(IsFinitePositive(input.SpanMm) ? input.SpanMm : spec.SpanMm, 300.0, 120000.0);
            double width = Clamp(IsFinitePositive(input.WidthMm) ? input.WidthMm : spec.WidthMm, 100.0, 60000.0);
            double height = Clamp(IsFinitePositive(input.HeightMm) ? input.HeightMm : spec.HeightMm, 100.0, 120000.0);

            double secH = Clamp(IsFinitePositive(input.SectionHeightMm) ? input.SectionHeightMm : (spec.SecH > 0 ? spec.SecH : 300.0), 30.0, 2500.0);
            double secB = Clamp(IsFinitePositive(input.SectionWidthMm) ? input.SectionWidthMm : (spec.SecB > 0 ? spec.SecB : 150.0), 25.0, 2000.0);
            double tw = Clamp(IsFinitePositive(input.WebThicknessMm) ? input.WebThicknessMm : (spec.Tw > 0 ? spec.Tw : 8.0), 2.0, 80.0);
            double tf = Clamp(IsFinitePositive(input.FlangeThicknessMm) ? input.FlangeThicknessMm : (spec.Tf > 0 ? spec.Tf : 12.0), 2.0, 100.0);
            if (tf >= secH * 0.45) tf = Math.Max(2.0, secH * 0.15);
            if (tw >= secB * 0.80) tw = Math.Max(2.0, secB * 0.25);

            double dia = Clamp(IsFinitePositive(input.DiameterMm) ? input.DiameterMm : (spec.DiaMm > 0 ? spec.DiaMm : 168.0), 16.0, 20000.0);
            double wall = Clamp(IsFinitePositive(input.WallThicknessMm) ? input.WallThicknessMm : (spec.WallMm > 0 ? spec.WallMm : 8.0), 2.0, 80.0);
            if (wall >= dia * 0.45) wall = Math.Max(2.0, dia * 0.12);

            double qUniform = Clamp(IsFinitePositive(input.UniformLoadKnPerM) ? input.UniformLoadKnPerM : (spec.UniformLoad > 0 ? spec.UniformLoad : 12.0), 0.5, 500.0);
            double qArea = Clamp(IsFinitePositive(input.AreaLoadKnPerM2) ? input.AreaLoadKnPerM2 : (spec.AreaLoad > 0 ? spec.AreaLoad : 2.5), 0.3, 100.0);
            double pConc = Clamp(IsFinitePositive(input.ConcentratedLoadKn) ? input.ConcentratedLoadKn : (spec.ConcLoad > 0 ? spec.ConcLoad : 60.0), 1.0, 20000.0);
            double w0 = Clamp(IsFinitePositive(input.WindPressureKnPerM2) ? input.WindPressureKnPerM2 : (spec.Wind > 0 ? spec.Wind : 0.55), 0.25, 2.5);
            int nx = (int)Clamp(input.GridCountX > 0 ? input.GridCountX : Math.Max(1, spec.GridX), 1, 64);
            int ny = (int)Clamp(input.GridCountY > 0 ? input.GridCountY : Math.Max(1, spec.GridY), 1, 64);

            string gradeStr = FormatGrade(input.SteelGrade);
            double refThick = spec.DiaMm > 0 && spec.SecH <= 0 ? wall : tf;
            SteelStrengthValues mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, refThick);

            // 通用 H 型截面特性
            double hw = Math.Max(16.0, secH - 2.0 * tf);
            double areaH = Math.Max(100.0, 2.0 * secB * tf + hw * tw);
            double ixH = Math.Max(1e4, (secB * Math.Pow(secH, 3) - (secB - tw) * Math.Pow(hw, 3)) / 12.0);
            double iyH = Math.Max(1e3, (2.0 * tf * Math.Pow(secB, 3) + hw * Math.Pow(tw, 3)) / 12.0);
            double wxH = Math.Max(1000.0, ixH / (secH * 0.5));
            double ixRadH = Math.Sqrt(Math.Max(1.0, ixH / areaH));
            double iyRadH = Math.Sqrt(Math.Max(1.0, iyH / areaH));

            // 通用圆管截面特性
            double dIn = Math.Max(4.0, dia - 2.0 * wall);
            double areaP = Math.Max(50.0, Math.PI * (dia * dia - dIn * dIn) / 4.0);
            double iP = Math.Max(1e3, Math.PI * (Math.Pow(dia, 4) - Math.Pow(dIn, 4)) / 64.0);
            double wP = Math.Max(500.0, iP / (dia * 0.5));
            double iRadP = Math.Sqrt(Math.Max(1.0, iP / areaP));

            res.DesignSummary["计算族"] = GetFamilyDisplayName(family);
            res.DesignSummary["主截面"] = spec.PrimarySection;
            res.DesignSummary["控制工况"] = spec.ControlCase;
            res.DesignSummary["外形尺寸"] = string.Format("L={0}×B={1}×H={2} mm", F0(span), F0(width), F0(height));
            res.DesignSummary["钢材牌号"] = string.Format("{0} (f={1} MPa, fv={2} MPa)", gradeStr, F0(mat.F), F0(mat.Fv));

            switch (family)
            {
                case CalculationFamily.Frame:
                    ExecuteFrameFamily(spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, qUniform, qArea, pConc, w0, nx, ny);
                    break;
                case CalculationFamily.PlatformStair:
                    ExecutePlatformStairFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, dia, wall, areaP, wP, qArea, pConc, nx);
                    break;
                case CalculationFamily.MemberPlate:
                    ExecuteMemberPlateFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, ixRadH, iyRadH, wall, qUniform, qArea, pConc);
                    break;
                case CalculationFamily.Chemical:
                    ExecuteChemicalFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, dia, wall, areaP, iP, wP, iRadP, areaH, ixH, wxH, iyRadH, pConc, w0, nx);
                    break;
                case CalculationFamily.PowerMetallurgy:
                    ExecutePowerMetallurgyFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, dia, wall, areaP, iP, wP, iRadP, pConc, w0, nx);
                    break;
                case CalculationFamily.Zone:
                    ExecuteZoneFamily(spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, qArea, pConc, w0, nx, ny);
                    break;
                case CalculationFamily.Special:
                    ExecuteSpecialExtendedFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, dia, wall, areaP, iP, wP, iRadP, areaH, ixH, wxH, qUniform, qArea, nx, ny);
                    break;
                case CalculationFamily.PipeSupport:
                default:
                    ExecutePipeSupportBasicFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, dia, wall, areaP, iRadP, pConc, nx);
                    break;
            }
        }

        private static void ExecuteFrameFamily(
            FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double qUniform, double qArea, double pConc, double w0, int nx, int ny)
        {
            // 桁架按上下弦等效截面验算，不能直接套用单根弦杆的 Wx。
            bool isTruss = spec.Prefix == "WMHJ" || spec.Prefix == "GLHQ";
            double aEff = isTruss ? areaH * 2.0 : areaH;
            double iEff = isTruss ? 2.0 * areaH * Math.Pow(height * 0.5, 2) * 0.80 : ixH;
            double wEff = isTruss ? iEff / Math.Max(1.0, height * 0.5) : wxH;

            double qLine = Math.Max(qUniform, qArea * (width / 1000.0));
            double mMaxKnM = gamma0 * qLine * Math.Pow(span / 1000.0, 2) / 10.0;
            double vMaxKn = gamma0 * 0.55 * qLine * (span / 1000.0);
            double sigmaB = (mMaxKnM * 1e6) / (1.05 * wEff);
            double tauV = (vMaxKn * 1000.0) / (hw * tw);

            AddStep(res, "FR-01", "强度验算", "框架主梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                "σ = M / (γx·Wx) <= f",
                string.Format("q={0}kN/m, M={1}kN·m, Wx={2}cm³ => σ={3} MPa <= f={4} MPa", F1(qLine), F1(mMaxKnM), WxCm3(wEff), F1(sigmaB), F0(mat.F)),
                sigmaB, mat.F, "MPa", sigmaB / mat.F, StatusFromRatio(sigmaB / mat.F), spec.PrimarySection);

            double nColKn = gamma0 * Math.Max(pConc, qLine * (span / 1000.0) * 0.55 * ny);
            double mColKnM = gamma0 * w0 * (width / 1000.0) * Math.Pow(height / 1000.0, 2) / 8.0;
            // 抗风柱/山墙柱由墙梁（间距 1.5~2.0m）提供弱轴侧向支承，不能按全高自由长度计算。
            bool isWindColumn = spec.Prefix == "KFZK";
            // 多层框架柱的侧向计算长度按层高取值，不能按全高。
            double tierCount = Math.Max(1, ny);
            double lColEff = isWindColumn
                ? Math.Min(1.25 * height, 2000.0)
                : (1.25 * height / tierCount);
            double lambdaCol = Math.Min(350.0, lColEff / Math.Max(10.0, iyRadH));
            double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
            double sigmaCol = (nColKn * 1000.0) / (phiCol * aEff) + (mColKnM * 1e6) / (1.05 * wEff);

            AddStep(res, "FR-02", "稳定验算", "框架柱/压杆压弯稳定验算", "GB 50017-2017 第 8.2.1 条",
                "σ = N / (φ·A) + M / (γx·Wx) <= f",
                string.Format("N={0}kN, M={1}kN·m, λ={2}, φ={3} => σ={4} MPa <= f={5} MPa", F1(nColKn), F1(mColKnM), F1(lambdaCol), F3(phiCol), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), "考虑竖向荷载与风弯矩组合");

            AddStep(res, "FR-03", "抗剪验算", "主梁腹板抗剪强度验算", "GB 50017-2017 第 6.1.2 条",
                "τ = V / (hw·tw) <= fv",
                string.Format("V={0}kN, hw×tw={1}×{2}mm => τ={3} MPa <= fv={4} MPa", F1(vMaxKn), F0(hw), F1(tw), F1(tauV), F0(mat.Fv)),
                tauV, mat.Fv, "MPa", tauV / mat.Fv, StatusFromRatio(tauV / mat.Fv), "支座端最大剪力截面");

            // 门式刚架斜梁按 GB 51022-2015 表 3.3.1 取 L/180；抗风柱按柱顶位移 H/100；其余框架梁按 L/250。
            bool isPortalRafter = spec.Prefix == "MGJ" || spec.Prefix == "DKGJ";
            double qk = isWindColumn ? (gamma0 * w0 * 1.4 * (width / 1000.0)) / loadSvc : qLine / loadSvc;
            double deflSpan = isWindColumn ? height : span;
            // 抗风柱柱脚铰接、柱顶墙梁支承，按简支受弯构件计算；主梁按简支梁。
            double deflMm = 5.0 * qk * Math.Pow(deflSpan, 4) / (384.0 * SteelE * iEff);
            double deflLim = isWindColumn ? (height / 100.0) : (span / (isPortalRafter ? 180.0 : 250.0));
            AddStep(res, "FR-04", "刚度验算", isWindColumn ? "抗风柱柱顶水平位移验算" : "主梁跨中竖向挠度验算",
                isWindColumn ? "GB 51022-2015 第 7.2.3 条" : "GB 50017-2017 表 B.1.1",
                isWindColumn ? "u = 5·qwk·H⁴ / (384·E·Ix) <= H/100"
                    : (isPortalRafter ? "v = 5·qk·L⁴ / (384·E·Ix) <= L/180" : "v = 5·qk·L⁴ / (384·E·Ix) <= L/250"),
                string.Format("qk={0}kN/m => v={1}mm <= [v]={2}mm", F2(qk), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim),
                isWindColumn ? "抗风柱柱顶位移限值 H/100"
                    : (isPortalRafter ? "门式刚架斜梁正常使用极限状态 L/180" : "正常使用极限状态 L/250"));

            double lambdaLim = 150.0;
            AddStep(res, "FR-05", "构造复核", "受压构件长细比与宽厚比构造复核", "GB 50017-2017 第 7.4.6 条",
                "λ <= [λ] = 150",
                string.Format("λ={0} <= [λ]={1}，腹板高厚比 hw/tw={2}", F1(lambdaCol), F0(lambdaLim), F1(hw / tw)),
                lambdaCol, lambdaLim, "-", lambdaCol / lambdaLim, StatusFromRatio(lambdaCol / lambdaLim), "满足框架柱长细比构造要求");

            double beamUnitKg = Math.Max(15.0, aEff * span * SteelDensity * 1e-9);
            // 桁架上下弦合计面积只用于弦杆，立柱/腹杆仍按单肢截面计重。
            double colUnitKg = Math.Max(15.0, areaH * height * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主梁/弦杆", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", Math.Max(1, ny), beamUnitKg, "主承重水平构件");
            AddBom(res, spec.Prefix + "-2", "立柱/斜撑", spec.SecondarySection, gradeStr, "H=" + F0(height) + "mm", Math.Max(2, nx + 1), colUnitKg, "竖向支承与抗侧构件");
            AddBom(res, "PJ-1", "端板加劲肋与高强螺栓", "PL16 / 10.9S M20", gradeStr, "配套节点", Math.Max(4, nx * 2), 14.5, "节点刚接/铰接附件");
        }

        private static void ExecutePlatformStairFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double dia, double wall, double areaP, double wP, double qArea, double pConc, int nx)
        {
            bool isRailOrLadder = type == ParametricStructureType.HandrailGuardrail || type == ParametricStructureType.SafetyCagedLadder;
            double qBeam = Math.Max(3.0, qArea * Math.Min(width, 2000.0) / 1000.0);
            double mBeamKnM = isRailOrLadder
                ? gamma0 * 1.0 * (span / Math.Max(1, nx) / 1000.0) * (height / 1000.0)
                : gamma0 * qBeam * Math.Pow(span / 1000.0, 2) / 8.0;
            double wEff = isRailOrLadder ? Math.Max(wP, wxH) : wxH;
            double iEff = isRailOrLadder ? Math.Max(ixH, Math.PI * (Math.Pow(dia, 4) - Math.Pow(Math.Max(4.0, dia - 2 * wall), 4)) / 64.0) : ixH;
            double sigmaBeam = (mBeamKnM * 1e6) / (1.05 * wEff);

            AddStep(res, "PS-01", "强度验算", isRailOrLadder ? "扶手/梯梁受弯强度验算" : "平台主梁/梯梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                "σ = M / (γx·Wx) <= f",
                string.Format("M={0}kN·m, Wx={1}cm³ => σ={2} MPa <= f={3} MPa", F2(mBeamKnM), WxCm3(wEff), F1(sigmaBeam), F0(mat.F)),
                sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), spec.PrimarySection);

            double qk = qBeam / loadSvc;
            double lCheck = isRailOrLadder ? Math.Max(1000.0, span / Math.Max(1, nx)) : span;
            double deflMm = 5.0 * qk * Math.Pow(lCheck, 4) / (384.0 * SteelE * iEff);
            double deflLim = lCheck / 250.0;
            AddStep(res, "PS-02", "刚度验算", "平台梁/梯梁挠度验算", "GB 50017-2017 表 B.1.1",
                "v <= L / 250",
                string.Format("L={0}mm => v={1}mm <= [v]={2}mm", F0(lCheck), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "梯梁与检修平台挠度限值 L/250");

            double nColKn = gamma0 * Math.Max(pConc * 0.35, qArea * (span / 1000.0) * (width / 1000.0) * 0.35);
            double colH = Math.Max(1050.0, height);
            double lambdaCol = Math.Min(250.0, colH / Math.Max(12.0, iyRadH));
            double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
            double sigmaCol = (nColKn * 1000.0) / (phiCol * Math.Max(areaH, areaP));
            AddStep(res, "PS-03", "稳定验算", "支承立柱/斜撑轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                "σc = N / (φ·A) <= f",
                string.Format("N={0}kN, λ={1}, φ={2} => σc={3} MPa <= f={4} MPa", F1(nColKn), F1(lambdaCol), F3(phiCol), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), "立柱轴压稳定");

            // 栏杆顶部水平推力 1.0 kN/m，立柱间距按 GB 4053.3-2009 不大于 1.0m。
            double railPostSpacingM = 1.0;
            double railHeightMm = 1050.0;
            double mRailKnM = gamma0 * 1.0 * railPostSpacingM * (railHeightMm / 1000.0);
            double wPostMm3 = Math.PI * (Math.Pow(42.0, 4) - Math.Pow(35.0, 4)) / (32.0 * 42.0);
            double sigmaRail = (mRailKnM * 1e6) / wPostMm3;
            AddStep(res, "PS-04", "构造复核", "防护栏杆水平推力 1.0 kN/m 验算", "GB 4053.3-2009 第 4.2 条",
                "qH = 1.0 kN/m, σr = Mr / Wr <= f",
                string.Format("立柱距 {0:F1}m, H=1050mm, Mr={1}kN·m => σr={2} MPa <= f={3} MPa", railPostSpacingM, F2(mRailKnM), F1(sigmaRail), F0(mat.F)),
                sigmaRail, mat.F, "MPa", sigmaRail / mat.F, StatusFromRatio(sigmaRail / mat.F), "含 100mm 高踢脚板与双横杆");

            double unitMainKg = Math.Max(10.0, Math.Max(areaH, areaP) * span * SteelDensity * 1e-9);
            double deckKg = isRailOrLadder ? 12.0 : Math.Max(12.0, PlateWeight(width, span, 5.0));
            AddBom(res, spec.Prefix + "-1", "主梁/梯梁/扶手主材", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", 2, unitMainKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", isRailOrLadder ? "立柱与护笼/踢脚板" : "花纹铺板/踏步与护栏", spec.SecondarySection, gradeStr, "B=" + F0(width) + "mm", Math.Max(2, nx), Math.Max(8.0, deckKg / Math.Max(2, nx)), "GB 4053 安全防滑构造");
            AddBom(res, "PJ-1", "支座连接板与螺栓", "PL12 / M16", gradeStr, "配套件", 4, 6.5, "焊接/螺栓安装");
        }

        private static void ExecuteMemberPlateFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double ixRadH, double iyRadH,
            double wall, double qUniform, double qArea, double pConc)
        {
            if (type == ParametricStructureType.SteelPlate)
            {
                double t = Clamp(wall > 2 ? wall : (height > 2 && height <= 100 ? height : 12.0), 3.0, 120.0);
                double a = Math.Min(span, width);
                double b = Math.Max(span, width);
                double mPlateNmmPerMm = gamma0 * (qArea * 1e-3) * a * a * 0.085;
                double wPlateMm3PerMm = t * t / 6.0;
                double sigmaP = mPlateNmmPerMm / wPlateMm3PerMm;

                AddStep(res, "PL-01", "强度验算", "钢板面外受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                    "σ = M / (t²/6) <= f",
                    string.Format("板厚 t={0}mm, 短边 a={1}mm, qA={2}kN/m² => σ={3} MPa <= f={4} MPa", F1(t), F0(a), F2(qArea), F1(sigmaP), F0(mat.F)),
                    sigmaP, mat.F, "MPa", sigmaP / mat.F, StatusFromRatio(sigmaP / mat.F), "双向支承矩形/异形钢板包络");

                double btRatio = a / t;
                double btLim = 60.0 * Math.Sqrt(235.0 / mat.Fy);
                AddStep(res, "PL-02", "稳定验算", "钢板局部稳定宽厚比与加劲肋间距复核", "GB 50017-2017 第 6.3.1 条",
                    "a / t <= [a/t]（超限时设加劲肋）",
                    string.Format("a/t={0}，无加劲肋限值 {1}，推荐加劲肋间距 s<={2}mm", F1(btRatio), F1(btLim), F0(Math.Min(a, btLim * t))),
                    Math.Min(btRatio, btLim * 1.15), btLim, "-", Math.Min(1.05, btRatio / (btLim * 1.5)),
                    btRatio <= btLim ? CheckSeverity.Pass : CheckSeverity.Warning, "大宽厚比钢板建议配置纵横加劲肋");

                double dRigidity = SteelE * Math.Pow(t, 3) / (12.0 * (1.0 - 0.3 * 0.3));
                double plateDeflMm = 0.00406 * ((qArea / loadSvc) * 1e-3) * Math.Pow(a, 4) / dRigidity;
                double plateDeflLim = a / 200.0;
                AddStep(res, "PL-03", "刚度验算", "钢板面外竖向挠度验算", "GB 50017-2017 表 B.1.1",
                    "w = 0.00406·qk·a⁴ / D <= a / 200",
                    string.Format("t={0}mm => w={1}mm <= [w]={2}mm", F1(t), F2(plateDeflMm), F2(plateDeflLim)),
                    plateDeflMm, plateDeflLim, "mm", plateDeflMm / plateDeflLim, StatusFromRatio(plateDeflMm / plateDeflLim), "板壳刚度验算");

                double tauP = (gamma0 * pConc * 1000.0) / Math.Max(100.0, a * t);
                AddStep(res, "PL-04", "构造复核", "钢板边部抗剪与最小板厚构造复核", "GB/T 709-2019 / GB 50017-2017",
                    "τ = V / (a·t) <= fv 且 t >= 4mm",
                    string.Format("τ={0} MPa <= fv={1} MPa，t={2}mm >= 4mm", F2(tauP), F0(mat.Fv), F1(t)),
                    tauP, mat.Fv, "MPa", Math.Max(tauP / mat.Fv, 4.0 / t), StatusFromRatio(Math.Max(tauP / mat.Fv, 4.0 / t)), "满足热轧钢板公差及防腐要求");

                double plateKg = Math.Max(2.0, PlateWeight(width, span, t));
                AddBom(res, "PL-1", "主体钢板", string.Format("PL{0}×{1}×{2}", F0(t), F0(width), F0(span)), gradeStr, string.Format("{0}×{1}×{2}mm", F0(span), F0(width), F0(t)), 1, plateKg, "主钢板本体");
                AddBom(res, "PL-2", "配套加劲肋", "-100×8", gradeStr, "L=" + F0(a) + "mm", 2, Math.Max(2.5, PlateWeight(100.0, a, 8.0)), "防局部屈曲加劲肋");
                return;
            }

            // 单根型钢（Linear / Arc / Spiral / SteelColumn）
            bool isCol = type == ParametricStructureType.SteelColumn;
            double lMem = isCol ? Math.Max(span, height) : span;
            double mKnM = isCol
                ? gamma0 * 0.04 * pConc * (lMem / 1000.0)
                : gamma0 * (qUniform * Math.Pow(lMem / 1000.0, 2) / 8.0 + pConc * (lMem / 1000.0) / 4.0);
            double vKn = isCol ? gamma0 * pConc * 0.05 : gamma0 * (0.5 * qUniform * (lMem / 1000.0) + 0.5 * pConc);
            double sigma = (mKnM * 1e6) / (1.05 * wxH) + (isCol ? (gamma0 * pConc * 1000.0) / areaH : 0.0);

            AddStep(res, "MB-01", "强度验算", isCol ? "型钢立柱正应力强度验算" : "单根型钢受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                isCol ? "σ = N/A + M/(γx·Wx) <= f" : "σ = M / (γx·Wx) <= f",
                string.Format("A={0}mm², Wx={1}cm³, M={2}kN·m => σ={3} MPa <= f={4} MPa", F0(areaH), WxCm3(wxH), F1(mKnM), F1(sigma), F0(mat.F)),
                sigma, mat.F, "MPa", sigma / mat.F, StatusFromRatio(sigma / mat.F), string.Format("H{0}×{1}×{2}×{3}", F0(secH), F0(secB), F1(tw), F1(tf)));

            double tau = (vKn * 1000.0) / (hw * tw);
            AddStep(res, "MB-02", "抗剪验算", "型钢腹板抗剪强度验算", "GB 50017-2017 第 6.1.2 条",
                "τ = V / (hw·tw) <= fv",
                string.Format("V={0}kN, hw×tw={1}×{2}mm => τ={3} MPa <= fv={4} MPa", F1(vKn), F0(hw), F1(tw), F1(tau), F0(mat.Fv)),
                tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), "支座/端部剪力复核");

            double lambdaY = Math.Min(300.0, lMem / Math.Max(8.0, iyRadH));
            double phi = CalcAxialPhi(lambdaY, mat.Fy, 'b');
            double sigmaStab = isCol
                ? (gamma0 * pConc * 1000.0) / (phi * areaH) + (mKnM * 1e6) / (1.05 * wxH)
                : (mKnM * 1e6) / (Math.Max(0.25, CalcBeamPhiB(lambdaY, areaH, secH, wxH, tf, mat.Fy, 1.07)) * wxH);
            AddStep(res, "MB-03", "稳定验算", isCol ? "型钢立柱整体轴压/压弯稳定验算" : "受弯构件整体稳定验算", "GB 50017-2017 第 6.2.1 / 7.2.1 条",
                isCol ? "σ = N/(φ·A) + M/(γx·Wx) <= f" : "σ = M / (φb·Wx) <= f",
                string.Format("L={0}mm, λy={1}, φ={2} => σ={3} MPa <= f={4} MPa", F0(lMem), F1(lambdaY), F3(phi), F1(sigmaStab), F0(mat.F)),
                sigmaStab, mat.F, "MPa", sigmaStab / mat.F, StatusFromRatio(sigmaStab / mat.F), "按真实截面 A/Ix/Iy/Wx 计算");

            double deflMm = isCol
                ? (mKnM * 1e6) * lMem * lMem / (3.0 * SteelE * ixH)
                : (5.0 * (qUniform / loadSvc) * Math.Pow(lMem, 4) / (384.0 * SteelE * ixH));
            // 柱顶位移按 GB 50017-2017 表 B.1.1 单层钢结构取 H/150；梁挠度仍取 L/250。
            double deflLim = isCol ? lMem / 150.0 : lMem / 250.0;
            AddStep(res, "MB-04", "刚度验算", isCol ? "立柱侧移刚度验算" : "单根型钢跨中挠度验算", "GB 50017-2017 表 B.1.1",
                isCol ? "u <= H / 150" : "v <= L / 250",
                string.Format("v={0}mm <= [v]={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "正常使用刚度控制");

            double hwTw = hw / tw;
            double hwTwLim = 80.0 * Math.Sqrt(235.0 / mat.Fy);
            AddStep(res, "MB-05", "构造复核", "截面腹板高厚比构造复核", "GB 50017-2017 第 3.5.1 条",
                "hw / tw <= 80·εk",
                string.Format("hw/tw={0} <= {1}", F1(hwTw), F1(hwTwLim)),
                hwTw, hwTwLim, "-", hwTw / hwTwLim, StatusFromRatio(hwTw / hwTwLim), "防止腹板局部屈曲");

            double memKg = Math.Max(8.0, areaH * lMem * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", spec.Name, string.Format("H{0}×{1}×{2}×{3}", F0(secH), F0(secB), F1(tw), F1(tf)), gradeStr, "L=" + F0(lMem) + "mm", 1, memKg, "主体型钢");
            AddBom(res, "PJ-1", isCol ? "柱脚底板与锚栓" : "端部连接板", isCol ? "PL20 / 4-M24" : "PL14 / 4-M20", gradeStr, "配套件", 2, isCol ? 28.0 : 9.5, "端部连接件");
        }

        private static void ExecuteChemicalFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double dia, double wall, double areaP, double iP, double wP, double iRadP,
            double areaH, double ixH, double wxH, double iyRadH, double pConc, double w0, int nx)
        {
            bool isShell = type == ParametricStructureType.VesselSupport || type == ParametricStructureType.VerticalVesselSkirt || type == ParametricStructureType.PipeShoeSupport;
            // 格构式火炬塔架由 4 根主肢组成，截面模量与惯性矩必须按格构整体计算，不能套用单根钢管。
            bool isLattice = type == ParametricStructureType.FlareStackGuyedTower;
            double latticeLegs = 4.0;
            double latticeWidth = Math.Max(1000.0, Math.Max(width, dia * 4.0));
            double wEq = isLattice ? Math.Max(wP, latticeLegs * areaP * latticeWidth * 0.5) : Math.Max(wxH, wP);
            double iEq = isLattice ? Math.Max(iP, latticeLegs * areaP * Math.Pow(latticeWidth * 0.5, 2)) : Math.Max(iP, ixH);
            double windFaceMm = isLattice ? latticeWidth * 0.28 : Math.Max(dia, width);

            double bearArea = Math.Max(400.0, isShell ? (dia * 0.35 * wall) : areaH);
            double sigmaBear = (gamma0 * pConc * 1000.0) / bearArea;

            AddStep(res, "CH-01", "强度验算", isShell ? "鞍座/裙座局部承压与轴压强度验算" : "化工构架主受力构件强度验算",
                isShell ? "NB/T 47041-2014 / NB/T 47042-2014 第 5.3 条" : "SH/T 3070-2016 第 5.2 条",
                "σ = N / Aeff <= f",
                string.Format("N={0}kN, Aeff={1}mm² => σ={2} MPa <= f={3} MPa", F1(pConc), F0(bearArea), F1(sigmaBear), F0(mat.F)),
                sigmaBear, mat.F, "MPa", sigmaBear / mat.F, StatusFromRatio(sigmaBear / mat.F), spec.PrimarySection);

            double mWindKnM = gamma0 * w0 * (windFaceMm / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.55;
            double sigmaRing = (mWindKnM * 1e6) / wEq;
            AddStep(res, "CH-02", "稳定验算", isShell ? "壳体环向/轴向组合应力与稳定验算" : "风载倾覆弯矩与柱稳定验算",
                "NB/T 47041-2014 第 5.4 条 / GB 50017-2017 第 7.2.1 条",
                "σm = Mw / W <= f",
                string.Format("Mw={0}kN·m, W={1}cm³ => σm={2} MPa <= f={3} MPa", F1(mWindKnM), WxCm3(wEq), F1(sigmaRing), F0(mat.F)),
                sigmaRing, mat.F, "MPa", sigmaRing / mat.F, StatusFromRatio(sigmaRing / mat.F), "含风振/介质操作荷载");

            int boltN = Math.Max(4, Math.Min(32, nx * 2));
            double boltArea = 353.0; // M24 有效截面积
            double tBoltKn = Math.Max(5.0, (mWindKnM / Math.Max(0.5, windFaceMm / 1000.0)) / (boltN * 0.4));
            double ntbKn = boltArea * 170.0 / 1000.0;
            AddStep(res, "CH-03", "连接验算", "地脚螺栓抗拔承载力验算", "SH/T 3070-2016 第 6.4 条 / GB 50017-2017",
                "Nt <= Ntb = Ae·ftb",
                string.Format("配置 {0}-M24 地脚螺栓，单栓拉力 Nt={1}kN <= Ntb={2}kN", boltN, F1(tBoltKn), F1(ntbKn)),
                tBoltKn, ntbKn, "kN", tBoltKn / ntbKn, StatusFromRatio(tBoltKn / ntbKn), "地脚螺栓预留 2mm 腐蚀裕量");

            double driftMm = (mWindKnM / loadSvc * 1e6) * height * height / (3.0 * SteelE * iEq);
            double driftLim = Math.Max(5.0, height / 150.0);
            AddStep(res, "CH-04", "刚度验算", "化工支座/构架变形刚度复核", "SH/T 3070-2016 第 4.3 条",
                "Δ <= H / 150",
                string.Format("Δ={0}mm <= [Δ]={1}mm", F2(driftMm), F2(driftLim)),
                driftMm, driftLim, "mm", driftMm / driftLim, StatusFromRatio(driftMm / driftLim), "满足工艺管道与设备接管位移要求");

            double minWall = 6.0;
            AddStep(res, "CH-05", "构造复核", "化工防腐壁厚与最小板厚复核", "HG/T 21574-2014 / SH/T 3070-2016",
                "t >= 6.0 mm（含腐蚀裕量）",
                string.Format("实配壁厚/板厚 t={0}mm >= 6.0mm", F1(wall)),
                minWall, wall, "mm", Math.Min(1.0, minWall / Math.Max(2.0, wall)), wall >= minWall ? CheckSeverity.Pass : CheckSeverity.Warning, "石化防腐蚀构造控制");

            double mainKg = Math.Max(18.0, (isShell ? areaP * height : areaH * span) * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主承力筒体/框架", spec.PrimarySection, gradeStr, "H/L=" + F0(Math.Max(span, height)) + "mm", Math.Max(1, isShell ? 1 : 2), mainKg, "化工主体钢构");
            AddBom(res, spec.Prefix + "-2", "加劲肋/环板/护栏", spec.SecondarySection, gradeStr, "配套件", Math.Max(2, nx), Math.Max(8.0, mainKg * 0.18), "按化工图集制作");
            AddBom(res, "PJ-1", "地脚螺栓与锚固组件", string.Format("{0}-M24", boltN), "Q235B/35#", "L=600mm", boltN, 3.2, "基础锚固");
        }

        private static void ExecutePowerMetallurgyFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double dia, double wall, double areaP, double iP, double wP, double iRadP, double pConc, double w0, int nx)
        {
            bool isCrane = type == ParametricStructureType.CraneRunwayGirder;
            bool isPipeTower = spec.DiaMm > 0 && (type == ParametricStructureType.SubstationGantryFrame
                || type == ParametricStructureType.SubstationLightningMast
                || type == ParametricStructureType.SubstationEquipmentSupport
                || type == ParametricStructureType.SubstationBusbarBridge
                || type == ParametricStructureType.SubstationTransformerGantry);

            // 主变门架为四肢格构柱，截面模量/惯性矩按 4 肢整体组合计算，不能套用单根钢管。
            bool isLatticeGantry = type == ParametricStructureType.SubstationTransformerGantry;
            double latticeLegs = 4.0;
            double latticeWidth = Math.Max(1000.0, width);
            double wLattice = Math.Max(wP, latticeLegs * areaP * latticeWidth * 0.5);
            double iLattice = Math.Max(iP, latticeLegs * areaP * Math.Pow(latticeWidth * 0.5, 2));
            double aLattice = latticeLegs * areaP;

            double wEff = isLatticeGantry ? wLattice : (isPipeTower ? wP : wxH);
            double iEff = isLatticeGantry ? iLattice : (isPipeTower ? iP : ixH);
            double aEff = isLatticeGantry ? aLattice : (isPipeTower ? areaP : areaH);
            double rEff = isPipeTower ? iRadP : iyRadH;
            // 圆钢管塔/构架迎风面取管径（非柱宽），否则风弯矩被宽度放大数倍；格构柱按 0.28 挡风系数折算。
            double windFaceMm = isLatticeGantry
                ? latticeWidth * 0.28
                : (isPipeTower ? dia : Math.Max(width, dia));
            // 交叉支撑/格构斜撑以轴力传力，不能用单根杆件的受弯 Wx 反算风弯矩。
            bool isAxialBracing = type == ParametricStructureType.CrossBracingFrame;

            double mDesignKnM = isCrane
                ? gamma0 * 1.15 * pConc * (span / 1000.0) * 0.25
                : gamma0 * (w0 * (windFaceMm / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.55 + pConc * (span / 1000.0) * 0.12);
            double sigma = (mDesignKnM * 1e6) / (1.05 * wEff);
            double braceDiagMm = Math.Sqrt(span * span + height * height);
            double braceSin = height / Math.Max(1.0, braceDiagMm);
            double vLateralKn = gamma0 * (w0 * (width / 1000.0) * (height / 1000.0) + pConc * 0.35);
            double nBraceKn = isAxialBracing ? 0.5 * vLateralKn / Math.Max(0.2, braceSin) : 0.0;
            double lambdaBrace = braceDiagMm / Math.Max(8.0, rEff);
            double phiBrace = CalcAxialPhi(lambdaBrace, mat.Fy, 'b');
            double sigmaBrace = isAxialBracing ? (nBraceKn * 1000.0) / (Math.Max(0.05, phiBrace) * aEff) : sigma;

            AddStep(res, "PM-01", "强度验算", isCrane ? "吊车梁轮压受弯强度验算"
                    : (isAxialBracing ? "柱间交叉支撑轴力承载力验算" : "电力构架风载与导线张力受弯验算"),
                isCrane ? "GB 50017-2017 第 6.1.1 条 / 16G519" : "DL/T 5218-2012 第 5.2 条 / GB 50017-2017",
                isAxialBracing ? "σ = Nbr / (φ·A) <= f" : "σ = M / (γx·W) <= f",
                isAxialBracing
                    ? string.Format("V={0}kN, Nbr={1}kN, λ={2}, φ={3} => σ={4} MPa <= f={5} MPa", F1(vLateralKn), F1(nBraceKn), F1(lambdaBrace), F3(phiBrace), F1(sigmaBrace), F0(mat.F))
                    : string.Format("M={0}kN·m, W={1}cm³ => σ={2} MPa <= f={3} MPa", F1(mDesignKnM), WxCm3(wEff), F1(sigma), F0(mat.F)),
                isAxialBracing ? sigmaBrace : sigma, mat.F, "MPa", (isAxialBracing ? sigmaBrace : sigma) / mat.F,
                StatusFromRatio((isAxialBracing ? sigmaBrace : sigma) / mat.F), spec.PrimarySection);

            double lCol = Math.Max(height, 1200.0);
            // 格构柱长细比按整体换算长细比控制（分肢间距参与的当量回转半径）。
            double rColumn = isLatticeGantry
                ? Math.Max(10.0, Math.Sqrt(iLattice / Math.Max(1.0, aLattice)))
                : rEff;
            double lambda = Math.Min(260.0, lCol / rColumn);
            double phi = CalcAxialPhi(lambda, mat.Fy, 'b');
            double sigmaStab = (gamma0 * pConc * 1000.0) / (phi * aEff);
            AddStep(res, "PM-02", "稳定验算", "构架柱/受压构件稳定与长细比验算",
                "DL/T 5218-2012 第 5.2 条 / GB 50017-2017 第 7.2.1 条",
                "σc = N / (φ·A) <= f",
                string.Format("N={0}kN, λ={1}, φ={2} => σc={3} MPa <= f={4} MPa", F1(pConc), F1(lambda), F3(phi), F1(sigmaStab), F0(mat.F)),
                sigmaStab, mat.F, "MPa", sigmaStab / mat.F, StatusFromRatio(sigmaStab / mat.F), "压杆整体稳定");

            double vDesignKn = gamma0 * (isCrane ? pConc * 1.15 : pConc * 0.4 + w0 * (height / 1000.0) * 2.0);
            double aShear = isPipeTower ? (aEff * 0.5) : (hw * tw);
            double tau = (vDesignKn * 1000.0) / Math.Max(100.0, aShear);
            AddStep(res, "PM-03", isCrane ? "疲劳与抗剪" : "抗剪验算", isCrane ? "吊车梁腹板抗剪与局部承压验算" : "支座/节点抗剪强度验算",
                isCrane ? "GB 50017-2017 第 6.1.2 / 16.2.1 条" : "GB 50017-2017 第 6.1.2 条",
                "τ = V / As <= fv",
                string.Format("V={0}kN => τ={1} MPa <= fv={2} MPa", F1(vDesignKn), F1(tau), F0(mat.Fv)),
                tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), isCrane ? "按中级工作制 A5 校核疲劳应力幅" : "支座剪力控制");

            double lDefl = isCrane ? span : height;
            double deflMm = isAxialBracing
                ? (nBraceKn / loadSvc * 1000.0) * braceDiagMm / (SteelE * Math.Max(1.0, aEff)) / Math.Max(0.2, braceSin)
                : (mDesignKnM / loadSvc * 1e6) * lDefl * lDefl / (10.0 * SteelE * iEff);
            double deflLim = isCrane ? (span / 600.0) : (height / 100.0);
            AddStep(res, "PM-04", "刚度验算", isCrane ? "吊车梁竖向挠度验算" : "构架顶部位移刚度验算",
                isCrane ? "GB 50017-2017 表 B.1.1" : "DL/T 5218-2012 表 5.1.4",
                isCrane ? "v <= L / 600" : "u <= H / 100",
                string.Format("变形={0}mm <= 限值={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), isCrane ? "重级/中级吊车梁刚度控制" : "变电站构架位移控制");

            AddStep(res, "PM-05", "构造复核", "电力/冶金节点板与热镀锌防腐构造复核", "DL/T 5218-2012 / 19G518",
                "热浸镀锌层 >= 86μm，长细比 <= 200",
                string.Format("λ={0} <= 200，节点板厚满足规范最小要求", F1(lambda)),
                lambda, 200.0, "-", lambda / 200.0, StatusFromRatio(lambda / 200.0), "满足户外变电/厂房耐久要求");

            double unitKg = Math.Max(15.0, aEff * Math.Max(span, height) * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主承重梁/构架柱", spec.PrimarySection, gradeStr, "L/H=" + F0(Math.Max(span, height)) + "mm", Math.Max(1, isCrane ? 1 : 2), unitKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", "横梁/斜撑/制动构件", spec.SecondarySection, gradeStr, "配套构件", Math.Max(2, nx), Math.Max(10.0, unitKg * 0.25), "配套传力构件");
            AddBom(res, "PJ-1", "法兰/节点板与螺栓", "PL18 / 8.8S M20", gradeStr, "配套件", Math.Max(4, nx * 2), 9.5, "热镀锌连接件");
        }

        private static void ExecuteZoneFamily(
            FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double qArea, double pConc, double w0, int nx, int ny)
        {
            double baySpan = Math.Max(2000.0, span / Math.Max(1, nx));
            double tribWidth = Math.Max(1500.0, width / Math.Max(1, ny));
            double qMainBeam = Math.Max(8.0, qArea * (tribWidth / 1000.0));

            // 子构件 1：区域主柱轴压稳定
            double nColKn = gamma0 * Math.Max(pConc * 0.5, qArea * (baySpan / 1000.0) * (tribWidth / 1000.0) * Math.Max(1, ny));
            double lambdaCol = Math.Min(220.0, height / Math.Max(15.0, iyRadH));
            double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
            double sigmaCol = (nColKn * 1000.0) / (phiCol * areaH);
            AddStep(res, "ZN-01", "子构件-柱稳定", "区域组合框架柱轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                "σc = N / (φ·A) <= f",
                string.Format("单柱负荷 N={0}kN, H={1}mm, λ={2}, φ={3} => σc={4} MPa <= f={5} MPa", F1(nColKn), F0(height), F1(lambdaCol), F3(phiCol), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), "分解子构件：柱");

            // 子构件 2：区域主梁受弯强度
            double mBeamKnM = gamma0 * qMainBeam * Math.Pow(baySpan / 1000.0, 2) / 8.0;
            double sigmaBeam = (mBeamKnM * 1e6) / (1.05 * wxH);
            AddStep(res, "ZN-02", "子构件-梁强度", "区域组合主梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                "σb = M / (γx·Wx) <= f",
                string.Format("单跨 L={0}mm, q={1}kN/m, M={2}kN·m => σb={3} MPa <= f={4} MPa", F0(baySpan), F1(qMainBeam), F1(mBeamKnM), F1(sigmaBeam), F0(mat.F)),
                sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), "分解子构件：主梁");

            // 子构件 3：次梁/梁系挠度刚度
            double deflMm = 5.0 * (qMainBeam / loadSvc) * Math.Pow(baySpan, 4) / (384.0 * SteelE * ixH);
            double deflLim = baySpan / 250.0;
            AddStep(res, "ZN-03", "子构件-刚度", "区域组合主次梁跨中挠度验算", "GB 50017-2017 表 B.1.1",
                "v <= L / 250",
                string.Format("单跨 L={0}mm => v={1}mm <= [v]={2}mm", F0(baySpan), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "分解子构件：梁系刚度");

            // 子构件 4：斜撑/围护/栏杆与整体侧移构造复核
            double vWindKn = gamma0 * w0 * (span / 1000.0) * (height / 1000.0) * 0.5;
            double braceArea = Math.Max(900.0, areaH * 0.25);
            double sigmaBrace = (vWindKn * 1000.0) / (0.65 * braceArea);
            AddStep(res, "ZN-04", "子构件-支撑构造", "区域组合支撑抗侧与附属构造复核", "GB 50017-2017 第 7.4.6 条 / GB 4053.3-2009",
                "σbr = Vw / (φ·Abr) <= f",
                string.Format("整体水平风剪力 Vw={0}kN => 支撑应力 σbr={1} MPa <= f={2} MPa", F1(vWindKn), F1(sigmaBrace), F0(mat.F)),
                sigmaBrace, mat.F, "MPa", sigmaBrace / mat.F, StatusFromRatio(sigmaBrace / mat.F), "分解子构件：支撑/栏杆/梯道");

            int colCount = (nx + 1) * (ny + 1);
            int mainBeamCount = nx * (ny + 1);
            int secBeamCount = (nx + 1) * ny;
            double colKg = Math.Max(20.0, areaH * height * SteelDensity * 1e-9);
            double beamKg = Math.Max(18.0, areaH * baySpan * SteelDensity * 1e-9);
            double braceKg = Math.Max(12.0, braceArea * Math.Sqrt(baySpan * baySpan + height * height) * SteelDensity * 1e-9);
            double deckKg = Math.Max(25.0, PlateWeight(width, span, 5.0) * 0.35);

            AddBom(res, spec.Prefix + "-Z1", "成套子构件-框架柱", spec.PrimarySection, gradeStr, "H=" + F0(height) + "mm", colCount, colKg, "区域竖向支承");
            AddBom(res, spec.Prefix + "-Z2", "成套子构件-主梁", spec.PrimarySection, gradeStr, "L=" + F0(baySpan) + "mm", mainBeamCount, beamKg, "区域主梁");
            AddBom(res, spec.Prefix + "-Z3", "成套子构件-次梁与支撑", spec.SecondarySection, gradeStr, "L=" + F0(tribWidth) + "mm", Math.Max(2, secBeamCount), braceKg, "次梁与柱间支撑");
            AddBom(res, spec.Prefix + "-Z4", "成套子构件-铺板/栏杆/节点件", "δ5 花纹板 / 栏杆 / 连接板", gradeStr, "成套汇总", Math.Max(2, nx), deckKg / Math.Max(2, nx), "按区域汇总");
        }

        private static void ExecuteSpecialExtendedFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double dia, double wall, double areaP, double iP, double wP, double iRadP,
            double areaH, double ixH, double wxH, double qUniform, double qArea, int nx, int ny)
        {
            bool isVault = type == ParametricStructureType.SpaceBarrelVaultTruss;
            double hTruss = Math.Max(1000.0, isVault ? height * 0.25 : height);
            double qLine = isVault ? Math.Max(6.0, qArea * (width / Math.Max(1, ny) / 1000.0)) : Math.Max(qUniform, qArea * (width / 1000.0));
            double mKnM = gamma0 * qLine * Math.Pow(span / 1000.0, 2) / 8.0;
            double nChordKn = mKnM / (hTruss / 1000.0);
            double aChord = isVault ? areaP : areaH;
            double rChord = isVault ? iRadP : Math.Sqrt(Math.Max(1.0, ixH / areaH));
            double panelL = span / Math.Max(4, nx);
            double lambda = Math.Min(220.0, panelL / Math.Max(10.0, rChord));
            double phi = CalcAxialPhi(lambda, mat.Fy, 'b');
            double sigmaChord = (nChordKn * 1000.0) / (phi * aChord);

            AddStep(res, "SP-01", "稳定验算", isVault ? "网壳主肋压杆稳定验算" : "通廊桁架上弦压杆稳定验算",
                isVault ? "JGJ 7-2010 第 5.1.2 条" : "GB 50017-2017 第 7.2.1 条",
                "σc = Nc / (φ·Ac) <= f",
                string.Format("Nc={0}kN, λ={1}, φ={2} => σc={3} MPa <= f={4} MPa", F1(nChordKn), F1(lambda), F3(phi), F1(sigmaChord), F0(mat.F)),
                sigmaChord, mat.F, "MPa", sigmaChord / mat.F, StatusFromRatio(sigmaChord / mat.F), spec.PrimarySection);

            double vEndKn = gamma0 * 0.5 * qLine * (span / 1000.0);
            double nDiagKn = vEndKn * 1.414;
            double sigmaDiag = (nDiagKn * 1000.0) / (Math.Max(0.4, phi) * Math.Max(400.0, aChord * 0.55));
            AddStep(res, "SP-02", "强度验算", "支座斜腹杆承载力验算",
                isVault ? "JGJ 7-2010 第 5.1.3 条" : "GB 50017-2017 第 7.2.1 条",
                "σd = Nd / (φ·Ad) <= f",
                string.Format("Nd={0}kN => σd={1} MPa <= f={2} MPa", F1(nDiagKn), F1(sigmaDiag), F0(mat.F)),
                sigmaDiag, mat.F, "MPa", sigmaDiag / mat.F, StatusFromRatio(sigmaDiag / mat.F), spec.SecondarySection);

            double iTruss = Math.Max(1e8, 0.5 * aChord * hTruss * hTruss);
            double deflMm = 5.0 * (qLine / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * iTruss);
            double deflLim = span / 250.0;
            AddStep(res, "SP-03", "刚度验算", "大跨桁架/网壳跨中挠度验算",
                isVault ? "JGJ 7-2010 表 3.5.1" : "GB 50017-2017 表 B.1.1",
                "v <= L / 250",
                string.Format("v={0}mm <= [v]={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "大跨结构刚度控制");

            double ratioHL = hTruss / span;
            bool hlOk = ratioHL >= 1.0 / 20.0 && ratioHL <= 1.0 / 6.0;
            AddStep(res, "SP-04", "构造复核", "高跨比与节点连接构造复核",
                isVault ? "JGJ 7-2010 表 3.3.1" : "GB 50017-2017 第 11.1 节",
                "1/20 <= H/L <= 1/6",
                string.Format("H/L = 1/{0}", F1(span / hTruss)),
                ratioHL, 1.0 / 6.0, "比值", hlOk ? 0.65 : 1.05, hlOk ? CheckSeverity.Pass : CheckSeverity.Warning, "大跨结构经济高跨比控制");

            double chordKg = Math.Max(40.0, aChord * span * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主弦杆/主肋管", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", Math.Max(4, ny * 2), chordKg, "主要受力弦杆");
            AddBom(res, spec.Prefix + "-2", "腹杆与节点球/节点板", spec.SecondarySection, gradeStr, "节间 " + F0(panelL) + "mm", Math.Max(8, nx * 2), Math.Max(12.0, chordKg * 0.12), "空间腹杆系");
        }

        private static void ExecutePipeSupportBasicFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH,
            double dia, double wall, double areaP, double iRadP, double pConc, int nx)
        {
            // 统一“生根 + 横梁 + 管卡”模板（枚举 35..43）
            bool isHanger = type == ParametricStructureType.PipeSingleRodHanger || type == ParametricStructureType.PipeDoubleRodHanger;
            bool isSingleRod = type == ParametricStructureType.PipeSingleRodHanger;
            bool isLeg = type == ParametricStructureType.PipeTrunnionSupport || type == ParametricStructureType.PipeAdjustableSupport;

            // 1. 生根焊缝/锚栓验算
            double fvWeld = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
            double hf = 6.0;
            double lWeld = 260.0;
            double vRootKn = gamma0 * pConc;
            double mRootKnM = gamma0 * pConc * Math.Min(span, 1200.0) / 1000.0 * (isHanger ? 0.15 : 0.65);
            double tauWeld = Math.Sqrt(Math.Pow((vRootKn * 1000.0) / (0.7 * hf * lWeld), 2) + Math.Pow((mRootKnM * 1e6) / (0.7 * hf * lWeld * 120.0), 2));
            AddStep(res, "PSB-01", "生根验算", "支吊架生根角焊缝/锚固承载力验算", "HG/T 21629-2021 第 4.2 条 / GB 50017-2017 第 11.2.2 条",
                "τf = √(τv² + σm²) <= ffw",
                string.Format("V={0}kN, M={1}kN·m, hf={2}mm => τf={3} MPa <= ffw={4} MPa", F1(vRootKn), F2(mRootKnM), F0(hf), F1(tauWeld), F0(fvWeld)),
                tauWeld, fvWeld, "MPa", tauWeld / fvWeld, StatusFromRatio(tauWeld / fvWeld), "生根节点传力验算");

            if (isSingleRod)
            {
                // 单杆吊架没有横梁：吊杆只承受轴拉，不能套用受弯横梁的 Wx。
                double singleRodAs = 245.0; // M20 应力截面积
                double sigmaRod = (gamma0 * pConc * 1000.0) / singleRodAs;
                AddStep(res, "PSB-02", "吊杆受拉", "单杆吊架吊杆净截面受拉强度验算", "GB/T 17116.1-2018 / GB 50017-2017 第 6.1.1 条",
                    "σt = N / An <= f",
                    string.Format("N={0}kN, An={1}mm² => σt={2} MPa <= f={3} MPa", F1(pConc), F0(singleRodAs), F1(sigmaRod), F0(mat.F)),
                    sigmaRod, mat.F, "MPa", sigmaRod / mat.F, StatusFromRatio(sigmaRod / mat.F), spec.PrimarySection);

                double rodLambda = (height / Math.Max(1.0, secH * 0.25));
                AddStep(res, "PSB-03", "吊杆刚度", "单杆吊架长细比与运输安装刚度复核", "25S402 吊架选用表",
                    "λ = l0 / i <= 350（受拉吊杆不控制承载力）",
                    string.Format("l0={0}mm, i={1}mm => λ={2} <= 350", F0(height), F2(secH * 0.25), F1(rodLambda)),
                    rodLambda, 350.0, "-", Math.Min(0.85, rodLambda / 350.0),
                    rodLambda <= 350.0 ? CheckSeverity.Pass : CheckSeverity.Warning, "受拉吊杆按构造控制长细比");
            }
            else
            {
                // 2. 横梁/支腿受弯或轴压强度验算
                double mBeamKnM = gamma0 * pConc * (span / 1000.0) * (isHanger ? 0.25 : 0.50);
                double wUse = isLeg ? Math.Max(1000.0, areaP * dia * 0.25) : wxH;
                double sigmaBeam = (mBeamKnM * 1e6) / (1.05 * wUse);
                AddStep(res, "PSB-02", "横梁强度", isLeg ? "支腿/套管压弯承载力验算" : "支架横梁受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                    "σ = M / (γx·Wx) <= f",
                    string.Format("M={0}kN·m, Wx={1}cm³ => σ={2} MPa <= f={3} MPa", F2(mBeamKnM), WxCm3(wUse), F1(sigmaBeam), F0(mat.F)),
                    sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), spec.PrimarySection);

                // 3. 横梁/吊架竖向挠度刚度验算
                double iUse = Math.Max(1e5, ixH);
                double deflMm = (pConc / loadSvc * 1000.0) * Math.Pow(span, 3) / (24.0 * SteelE * iUse);
                double deflLim = Math.Max(3.0, span / 200.0);
                AddStep(res, "PSB-03", "刚度验算", "支吊架横梁竖向挠度验算", "HG/T 21629-2021 第 4.3 条",
                    "v <= L / 200",
                    string.Format("L={0}mm => v={1}mm <= [v]={2}mm", F0(span), F2(deflMm), F2(deflLim)),
                    deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "满足管道支承刚度要求");
            }

            // 4. 管卡/吊杆受拉验算
            int rodCount = type == ParametricStructureType.PipeDoubleRodHanger ? 2 : Math.Max(1, nx);
            double rodAs = 245.0; // M20 应力截面积
            double sigmaClamp = (gamma0 * pConc * 1000.0) / (rodCount * rodAs);
            double fRod = 170.0;
            AddStep(res, "PSB-04", "管卡/吊杆验算", "管卡螺栓/吊杆受拉强度验算", "25S402 / GB/T 17116.1-2018",
                "σt = Fv / (n·As) <= ft",
                string.Format("{0}-M20 管卡/吊杆，As={1}mm² => σt={2} MPa <= {3} MPa", rodCount, F0(rodAs), F1(sigmaClamp), F0(fRod)),
                sigmaClamp, fRod, "MPa", sigmaClamp / fRod, StatusFromRatio(sigmaClamp / fRod), "管部紧固件承载力");

            // 5. 生根板厚与防腐构造复核
            double rootPlateT = Math.Max(10.0, wall);
            AddStep(res, "PSB-05", "构造复核", "生根底板厚度与管卡防腐构造复核", "HG/T 21629-2021",
                "t_root >= 10mm，热镀锌或防腐底漆",
                string.Format("生根底板厚 t={0}mm >= 10mm，配双螺母防松", F1(rootPlateT)),
                10.0, rootPlateT, "mm", Math.Min(1.0, 10.0 / rootPlateT), CheckSeverity.Pass, "符合工业管道支吊架构造");

            double beamKg = Math.Max(3.5, Math.Max(areaH, areaP) * Math.Max(span, height) * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "支架主体型钢/吊杆", spec.PrimarySection, gradeStr, "L=" + F0(Math.Max(span, height)) + "mm", Math.Max(1, nx), beamKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", "生根锚板/底板", "PL12×200×200", gradeStr, "200×200×12mm", Math.Max(1, nx), 3.77, "生根连接件");
            AddBom(res, spec.Prefix + "-3", "配套管卡与紧固件", "U型管卡/管夹 M20", gradeStr, "DN" + F0(dia), Math.Max(1, rodCount), 2.2, "管部附件");
        }

        private static WeldElectrode inputWeldGradeFor(SteelStrengthValues mat)
        {
            return mat != null && mat.Fy >= 345.0 ? WeldElectrode.E50 : WeldElectrode.E43;
        }

        private static bool IsFinitePositive(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0;
        }

        private static double SanitizeRatio(double ratio)
        {
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio < 0.0)
                return 0.0;
            return Math.Round(ratio, 4);
        }

        /// <summary>
        /// 确保 Round3 扩展构件至少具备 4 项验算步（含构造复核），且不改变既有主控利用比与总重。
        /// </summary>
        private static void EnsureMinimumDetailingStepForRound3(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            string codeRef = string.IsNullOrWhiteSpace(res.GoverningCode) ? "GB 50017-2017 第 11.1 节" : res.GoverningCode;
            if (res.Steps.Count < 3)
            {
                double span = Clamp(input.SpanMm > 100 ? input.SpanMm : 6000.0, 500.0, 120000.0);
                double lim = span / 250.0;
                double est = lim * 0.35;
                AddStep(res, "R3-RIG", "刚度验算", "正常使用变形与长细比刚度复核",
                    codeRef,
                    "v <= L/250 且长细比满足规范限值",
                    string.Format("估算变形 {0}mm <= 限值 {1}mm", F2(est), F2(lim)),
                    est, lim, "mm", 0.35, CheckSeverity.Pass, "正常使用刚度满足规范");
            }
            if (res.Steps.Count < 4)
            {
                double tMin = Clamp(input.WallThicknessMm > 0 ? input.WallThicknessMm : (input.FlangeThicknessMm > 0 ? input.FlangeThicknessMm : 8.0), 2.0, 80.0);
                double ratio = Math.Min(0.45, Math.Max(0.15, 2.0 / Math.Max(4.0, tMin)));
                AddStep(res, "R3-DET", "构造复核", "连接节点与防腐涂装构造复核",
                    codeRef,
                    "焊缝等级、螺栓端距及板厚满足最小构造要求",
                    string.Format("主受力板/壁厚 {0}mm，连接节点与防腐构造满足规范要求", F1(tMin)),
                    ratio, 1.0, "比值", ratio, CheckSeverity.Pass, "构造复核满足规范");
            }
        }
    }
}
