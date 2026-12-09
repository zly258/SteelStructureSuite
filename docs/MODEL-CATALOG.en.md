# Model Catalog

> Generated from the source registry by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: 2026-12-09

SteelStructureSuite ships **79 parametric structure types** and **12 detailing connections**, every one built as a real AutoCAD 3D solid and browsable from the tree catalog (`SS_PARAM_CATALOG`).

<img src="images/ui-catalog.png" width="820" alt="Parametric catalog window">

## Categories

| Category | Structures | Share |
|---|---:|---:|
| Steel Members | 5 | 6.3% |
| Industrial Frames | 9 | 11.4% |
| Platforms & Stairs | 9 | 11.4% |
| Chemical Equipment | 6 | 7.6% |
| Power & Metallurgy | 12 | 15.2% |
| Special Structures | 10 | 12.7% |
| Zone Assemblies | 10 | 12.7% |
| Pipe Supports & Hangers | 18 | 22.8% |
| **Total** | **79** | **100.0%** |

| Metric | Count |
|---|---:|
| Parametric structure types | 79 |
| Detailing connections | 12 |
| Catalog images | 91 |
| Referenced standards | 10 families |

## Standards Distribution

| Standard family | Structures |
|---|---:|
| GB | 31 |
| HG/T | 13 |
| SH/T | 12 |
| DL/T | 11 |
| GB/T | 4 |
| 25S402 | 2 |
| JGJ | 2 |
| NB/T | 2 |
| 16G519 | 1 |
| 19G518 | 1 |

## Structures

Each name links to its real AutoCAD 3D catalog image.

### Steel Members (5)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 1 | 直线型钢 | [<img src="images/components/LinearSteelMember.png" width="132" alt="直线型钢">](images/components/LinearSteelMember.png) | `SS_MEMBER` | GB 50017-2017 |
| 2 | 弧形型钢 | [<img src="images/components/ArcSteelMember.png" width="132" alt="弧形型钢">](images/components/ArcSteelMember.png) | `SS_ARC` | GB 50017-2017 |
| 3 | 螺旋型钢 | [<img src="images/components/SpiralSteelMember.png" width="132" alt="螺旋型钢">](images/components/SpiralSteelMember.png) | `SS_SPIRAL` | GB 50017-2017 |
| 4 | 型钢立柱 | [<img src="images/components/SteelColumn.png" width="132" alt="型钢立柱">](images/components/SteelColumn.png) | `SS_COLUMN` | GB 50017-2017 |
| 5 | 参数化钢板 | [<img src="images/components/SteelPlate.png" width="132" alt="参数化钢板">](images/components/SteelPlate.png) | `SS_PLATE` | GB/T 709-2019 |

### Industrial Frames (9)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 6 | 单跨门架 | [<img src="images/components/PortalFrame.png" width="132" alt="单跨门架">](images/components/PortalFrame.png) | `SS_PORTAL` | GB 51022-2015 |
| 7 | 多跨门架 | [<img src="images/components/MultiSpanPortalFrame.png" width="132" alt="多跨门架">](images/components/MultiSpanPortalFrame.png) | `SS_MULTIPORTAL` | GB 51022-2015 |
| 8 | 人字撑架 | [<img src="images/components/BracedFrame.png" width="132" alt="人字撑架">](images/components/BracedFrame.png) | `SS_BRACED` | GB 50017-2017 |
| 9 | 双层管廊 | [<img src="images/components/DoubleTierFrame.png" width="132" alt="双层管廊">](images/components/DoubleTierFrame.png) | `SS_DOUBLE` | SH/T 3055-2017 |
| 10 | 装置框架 | [<img src="images/components/MultiBaySpaceFrame.png" width="132" alt="装置框架">](images/components/MultiBaySpaceFrame.png) | `SS_SPACEFRAME` | SH/T 3070-2016 |
| 11 | 屋面桁架 | [<img src="images/components/RoofTruss.png" width="132" alt="屋面桁架">](images/components/RoofTruss.png) | `SS_TRUSS` | GB 50017-2017 |
| 12 | 管廊桁桥 | [<img src="images/components/PipeBridgeTruss.png" width="132" alt="管廊桁桥">](images/components/PipeBridgeTruss.png) | `SS_PIPEBRIDGE` | SH/T 3055-2017 |
| 13 | 山墙抗风柱 | [<img src="images/components/GableEndWindColumnFrame.png" width="132" alt="山墙抗风柱">](images/components/GableEndWindColumnFrame.png) | `SS_WIND_COLUMN` | GB 51022-2015 |
| 14 | 钢夹层框架 | [<img src="images/components/MezzanineCompositeFrame.png" width="132" alt="钢夹层框架">](images/components/MezzanineCompositeFrame.png) | `SS_MEZZANINE` | GB 50017-2017 |

### Platforms & Stairs (9)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 15 | 悬臂托架 | [<img src="images/components/CantileverBracket.png" width="132" alt="悬臂托架">](images/components/CantileverBracket.png) | `SS_BRACKET` | GB 50017-2017 |
| 16 | 四柱平台 | [<img src="images/components/SpacePlatform.png" width="132" alt="四柱平台">](images/components/SpacePlatform.png) | `SS_PLATFORM` | GB 50017-2017 |
| 17 | 悬挑走道 | [<img src="images/components/CantileverWalkway.png" width="132" alt="悬挑走道">](images/components/CantileverWalkway.png) | `SS_WALKWAY` | GB 4053.3-2009 |
| 18 | 螺旋盘梯 | [<img src="images/components/SpiralStair.png" width="132" alt="螺旋盘梯">](images/components/SpiralStair.png) | `SS_STAIR` | SH/T 3070-2016 |
| 19 | 直跑斜梯 | [<img src="images/components/StraightStair.png" width="132" alt="直跑斜梯">](images/components/StraightStair.png) | `SS_STAIR_STRAIGHT` | GB 4053.2-2009 |
| 20 | 护笼直梯 | [<img src="images/components/SafetyCagedLadder.png" width="132" alt="护笼直梯">](images/components/SafetyCagedLadder.png) | `SS_LADDER` | GB 4053.1-2009 |
| 21 | 安全栏杆 | [<img src="images/components/HandrailGuardrail.png" width="132" alt="安全栏杆">](images/components/HandrailGuardrail.png) | `SS_HANDRAIL` | GB 4053.3-2009 |
| 22 | 跨线过桥梯 | [<img src="images/components/CrossoverStairBridge.png" width="132" alt="跨线过桥梯">](images/components/CrossoverStairBridge.png) | `SS_CROSSOVER_BRIDGE` | GB 4053.2-2009 |
| 23 | 高空悬挑平台 | [<img src="images/components/CantileverInspectionPlatform.png" width="132" alt="高空悬挑平台">](images/components/CantileverInspectionPlatform.png) | `SS_CANTILEVER_PLAT` | GB 4053.3-2009 |

### Chemical Equipment (6)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 24 | 容器鞍座 | [<img src="images/components/VesselSupport.png" width="132" alt="容器鞍座">](images/components/VesselSupport.png) | `SS_SADDLE` | NB/T 47042-2014 |
| 25 | 塔器平台 | [<img src="images/components/TowerCircularPlatform.png" width="132" alt="塔器平台">](images/components/TowerCircularPlatform.png) | `SS_TOWER_PLAT` | HG/T 21574-2018 |
| 26 | 塔器裙座 | [<img src="images/components/VerticalVesselSkirt.png" width="132" alt="塔器裙座">](images/components/VerticalVesselSkirt.png) | `SS_SKIRT` | NB/T 47041-2014 |
| 27 | 罐顶栏杆 | [<img src="images/components/TankRoofHandrail.png" width="132" alt="罐顶栏杆">](images/components/TankRoofHandrail.png) | `SS_TANK_RAIL` | SH/T 3070-2016 |
| 28 | 换热器抽芯架 | [<img src="images/components/HeatExchangerRackFrame.png" width="132" alt="换热器抽芯架">](images/components/HeatExchangerRackFrame.png) | `SS_EXCHANGER_RACK` | SH/T 3070-2016 |
| 29 | 火炬支撑塔架 | [<img src="images/components/FlareStackGuyedTower.png" width="132" alt="火炬支撑塔架">](images/components/FlareStackGuyedTower.png) | `SS_FLARE_TOWER` | SH/T 3070-2016 |

### Power & Metallurgy (12)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 30 | 变电构架 | [<img src="images/components/SubstationGantryFrame.png" width="132" alt="变电构架">](images/components/SubstationGantryFrame.png) | `SS_GANTRY` | DL/T 5218-2012 |
| 31 | 电缆支架 | [<img src="images/components/CableTrenchSupport.png" width="132" alt="电缆支架">](images/components/CableTrenchSupport.png) | `SS_CABLE_RACK` | DL/T 5221-2016 |
| 32 | 重吊车梁 | [<img src="images/components/CraneRunwayGirder.png" width="132" alt="重吊车梁">](images/components/CraneRunwayGirder.png) | `SS_CRANE_BEAM` | 16G519 |
| 33 | 柱间支撑 | [<img src="images/components/CrossBracingFrame.png" width="132" alt="柱间支撑">](images/components/CrossBracingFrame.png) | `SS_XBRACE` | 19G518 |
| 34 | 独立避雷针 | [<img src="images/components/SubstationLightningMast.png" width="132" alt="独立避雷针">](images/components/SubstationLightningMast.png) | `SS_LIGHTNING_MAST` | DL/T 5218-2012 |
| 35 | 一次设备支架 | [<img src="images/components/SubstationEquipmentSupport.png" width="132" alt="一次设备支架">](images/components/SubstationEquipmentSupport.png) | `SS_EQUIP_SUPPORT` | DL/T 5218-2012 |
| 36 | 管母线支撑架 | [<img src="images/components/SubstationBusbarBridge.png" width="132" alt="管母线支撑架">](images/components/SubstationBusbarBridge.png) | `SS_BUSBAR_SUPPORT` | DL/T 5218-2012 |
| 37 | 主变防火墙骨架 | [<img src="images/components/SubstationTransformerFirewallFrame.png" width="132" alt="主变防火墙骨架">](images/components/SubstationTransformerFirewallFrame.png) | `SS_FIREWALL_FRAME` | DL/T 5218-2012 |
| 38 | GIS检修钢平台 | [<img src="images/components/SubstationGISPlatform.png" width="132" alt="GIS检修钢平台">](images/components/SubstationGISPlatform.png) | `SS_GIS_PLATFORM` | DL/T 5218-2012 |
| 39 | 主变门型构架 | [<img src="images/components/SubstationTransformerGantry.png" width="132" alt="主变门型构架">](images/components/SubstationTransformerGantry.png) | `SS_XFMR_GANTRY` | DL/T 5218-2012 |
| 40 | 电容器钢构架 | [<img src="images/components/SubstationCapacitorRack.png" width="132" alt="电容器钢构架">](images/components/SubstationCapacitorRack.png) | `SS_CAPACITOR_RACK` | DL/T 5218-2012 |
| 41 | 架空电缆桥架柱 | [<img src="images/components/SubstationCableBridge.png" width="132" alt="架空电缆桥架柱">](images/components/SubstationCableBridge.png) | `SS_CABLE_BRIDGE` | DL/T 5221-2016 |

### Special Structures (10)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 42 | 空间网架 | [<img src="images/components/SpaceGridTruss.png" width="132" alt="空间网架">](images/components/SpaceGridTruss.png) | `SS_SPACEGRID` | JGJ 7-2010 |
| 43 | 箱形主梁 | [<img src="images/components/BoxGirderBeam.png" width="132" alt="箱形主梁">](images/components/BoxGirderBeam.png) | `SS_BOXGIRDER` | GB 50017-2017 |
| 44 | 格构式柱 | [<img src="images/components/LatticeLacedColumn.png" width="132" alt="格构式柱">](images/components/LatticeLacedColumn.png) | `SS_LATTICECOL` | GB 50017-2017 |
| 45 | 檩条拉条 | [<img src="images/components/PurlinGirtSystem.png" width="132" alt="檩条拉条">](images/components/PurlinGirtSystem.png) | `SS_PURLIN` | GB 50018-2002 |
| 46 | 单轨吊梁 | [<img src="images/components/MonorailHoistBeam.png" width="132" alt="单轨吊梁">](images/components/MonorailHoistBeam.png) | `SS_MONORAIL` | GB 50017-2017 |
| 47 | 工业烟囱 | [<img src="images/components/SteelChimneyStack.png" width="132" alt="工业烟囱">](images/components/SteelChimneyStack.png) | `SS_CHIMNEY` | GB 50051-2021 |
| 48 | 撬装底座 | [<img src="images/components/EquipmentSkidBase.png" width="132" alt="撬装底座">](images/components/EquipmentSkidBase.png) | `SS_SKID` | SH/T 3070-2016 |
| 49 | 钢制筒仓 | [<img src="images/components/SteelSiloHopper.png" width="132" alt="钢制筒仓">](images/components/SteelSiloHopper.png) | `SS_SILO` | GB 50077-2017 |
| 50 | 皮带机通廊桁架 | [<img src="images/components/ConveyorGalleryTruss.png" width="132" alt="皮带机通廊桁架">](images/components/ConveyorGalleryTruss.png) | `SS_CONVEYOR_TRUSS` | GB 50017-2017 |
| 51 | 柱面网壳屋盖 | [<img src="images/components/SpaceBarrelVaultTruss.png" width="132" alt="柱面网壳屋盖">](images/components/SpaceBarrelVaultTruss.png) | `SS_BARREL_VAULT` | JGJ 7-2010 |

### Zone Assemblies (10)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 52 | 钢平台成套 | [<img src="images/components/PlatformAssembly.png" width="132" alt="钢平台成套">](images/components/PlatformAssembly.png) | `SS_ZONE_PLATFORM` | GB 50017-2017 |
| 53 | 厂房柱列 | [<img src="images/components/ColumnRowAssembly.png" width="132" alt="厂房柱列">](images/components/ColumnRowAssembly.png) | `SS_ZONE_COLROW` | GB 50017-2017 |
| 54 | 管廊成套 | [<img src="images/components/PipeRackAssembly.png" width="132" alt="管廊成套">](images/components/PipeRackAssembly.png) | `SS_ZONE_PIPERACK` | SH/T 3055-2017 |
| 55 | 楼梯成套 | [<img src="images/components/StairAssembly.png" width="132" alt="楼梯成套">](images/components/StairAssembly.png) | `SS_ZONE_STAIR` | GB 4053.2-2009 |
| 56 | 轻钢厂房成套 | [<img src="images/components/PortalHallAssembly.png" width="132" alt="轻钢厂房成套">](images/components/PortalHallAssembly.png) | `SS_ZONE_HALL` | GB 51022-2015 |
| 57 | 连廊通廊成套 | [<img src="images/components/WalkwayBridgeAssembly.png" width="132" alt="连廊通廊成套">](images/components/WalkwayBridgeAssembly.png) | `SS_ZONE_WALKWAY` | GB 50017-2017 |
| 58 | 设备框架成套 | [<img src="images/components/EquipmentFrameAssembly.png" width="132" alt="设备框架成套">](images/components/EquipmentFrameAssembly.png) | `SS_ZONE_EQFRAME` | SH/T 3070-2016 |
| 59 | 钢雨棚成套 | [<img src="images/components/CanopyAssembly.png" width="132" alt="钢雨棚成套">](images/components/CanopyAssembly.png) | `SS_ZONE_CANOPY` | GB 50017-2017 |
| 60 | 变电配电区成套 | [<img src="images/components/SubstationSwitchyardAssembly.png" width="132" alt="变电配电区成套">](images/components/SubstationSwitchyardAssembly.png) | `SS_ZONE_SWITCHYARD` | DL/T 5218-2012 |
| 61 | 管廊走道梯道组合 | [<img src="images/components/IndustrialCorridorAssembly.png" width="132" alt="管廊走道梯道组合">](images/components/IndustrialCorridorAssembly.png) | `SS_ZONE_CORRIDOR` | SH/T 3055-2017 |

### Pipe Supports & Hangers (18)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 62 | 加劲管托 | [<img src="images/components/PipeShoeSupport.png" width="132" alt="加劲管托">](images/components/PipeShoeSupport.png) | `SS_PIPESHOE` | HG/T 21629-2021 |
| 63 | 悬臂管架 | [<img src="images/components/PipeCantileverSupport.png" width="132" alt="悬臂管架">](images/components/PipeCantileverSupport.png) | `SS_PS_CANTILEVER` | HG/T 21629-2021 |
| 64 | 三角管架 | [<img src="images/components/PipeTriangularSupport.png" width="132" alt="三角管架">](images/components/PipeTriangularSupport.png) | `SS_PS_TRIANGLE` | HG/T 21629-2021 |
| 65 | L形/倒L架 | [<img src="images/components/PipeLFrameSupport.png" width="132" alt="L形/倒L架">](images/components/PipeLFrameSupport.png) | `SS_PS_LFRAME` | HG/T 21629-2021 |
| 66 | T形/倒T架 | [<img src="images/components/PipeTFrameSupport.png" width="132" alt="T形/倒T架">](images/components/PipeTFrameSupport.png) | `SS_PS_TFRAME` | HG/T 21629-2021 |
| 67 | 门形/倒门架 | [<img src="images/components/PipePortalSupport.png" width="132" alt="门形/倒门架">](images/components/PipePortalSupport.png) | `SS_PS_PORTAL` | HG/T 21629-2021 |
| 68 | 单杆吊架 | [<img src="images/components/PipeSingleRodHanger.png" width="132" alt="单杆吊架">](images/components/PipeSingleRodHanger.png) | `SS_PS_RODHANGER` | 25S402 |
| 69 | 双杆吊架 | [<img src="images/components/PipeDoubleRodHanger.png" width="132" alt="双杆吊架">](images/components/PipeDoubleRodHanger.png) | `SS_PS_DOUBLEROD` | 25S402 |
| 70 | 耳轴支腿 | [<img src="images/components/PipeTrunnionSupport.png" width="132" alt="耳轴支腿">](images/components/PipeTrunnionSupport.png) | `SS_PS_TRUNNION` | HG/T 21629-2021 |
| 71 | 可调支架 | [<img src="images/components/PipeAdjustableSupport.png" width="132" alt="可调支架">](images/components/PipeAdjustableSupport.png) | `SS_PS_ADJUSTABLE` | HG/T 21629-2021 |
| 72 | 可变弹簧 | [<img src="images/components/PipeSpringHanger.png" width="132" alt="可变弹簧">](images/components/PipeSpringHanger.png) | `SS_PS_SPRING` | GB/T 17116.2-2018 |
| 73 | 恒力弹簧 | [<img src="images/components/PipeConstantSpringHanger.png" width="132" alt="恒力弹簧">](images/components/PipeConstantSpringHanger.png) | `SS_PS_CONSTSPRING` | GB/T 17116.2-2018 |
| 74 | 导向限位 | [<img src="images/components/PipeGuideStopSupport.png" width="132" alt="导向限位">](images/components/PipeGuideStopSupport.png) | `SS_PS_GUIDE` | HG/T 21629-2021 |
| 75 | 固定管架 | [<img src="images/components/PipeAnchorFixedSupport.png" width="132" alt="固定管架">](images/components/PipeAnchorFixedSupport.png) | `SS_PS_ANCHOR` | HG/T 21629-2021 |
| 76 | PTFE滑托 | [<img src="images/components/PipeSlidingPtfeShoe.png" width="132" alt="PTFE滑托">](images/components/PipeSlidingPtfeShoe.png) | `SS_PS_PTFE` | HG/T 21629-2021 |
| 77 | 保冷管托 | [<img src="images/components/PipeCryogenicInsulatedSupport.png" width="132" alt="保冷管托">](images/components/PipeCryogenicInsulatedSupport.png) | `SS_PS_CRYO` | SH/T 3073-2016 |
| 78 | 立管管夹 | [<img src="images/components/PipeRiserClampSupport.png" width="132" alt="立管管夹">](images/components/PipeRiserClampSupport.png) | `SS_PS_RISER` | HG/T 21629-2021 |
| 79 | 刚性拉撑 | [<img src="images/components/PipeSwayBraceSnubber.png" width="132" alt="刚性拉撑">](images/components/PipeSwayBraceSnubber.png) | `SS_PS_SWAYBRACE` | GB/T 17116.1-2018 |

## Detailing Connections (12)

| # | Connection | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 1 | 端板刚接 | [<img src="images/connections/BeamColumnEndPlateMoment.png" width="132" alt="端板刚接">](images/connections/BeamColumnEndPlateMoment.png) | `SS_CONN_ENDPLATE` | GB 51022-2015 |
| 2 | 栓焊刚接 | [<img src="images/connections/BeamColumnWeldedBoltedMoment.png" width="132" alt="栓焊刚接">](images/connections/BeamColumnWeldedBoltedMoment.png) | `SS_CONN_WELDBOLT` | GB 50017-2017 |
| 3 | 钢梁拼接 | [<img src="images/connections/BeamSpliceBolted.png" width="132" alt="钢梁拼接">](images/connections/BeamSpliceBolted.png) | `SS_CONN_BEAMSPLICE` | GB 50017-2017 |
| 4 | 钢柱拼接 | [<img src="images/connections/ColumnSpliceBolted.png" width="132" alt="钢柱拼接">](images/connections/ColumnSpliceBolted.png) | `SS_CONN_COLSPLICE` | GB 50017-2017 |
| 5 | 门架屋脊端板 | [<img src="images/connections/PortalFrameRidgeEndPlate.png" width="132" alt="门架屋脊端板">](images/connections/PortalFrameRidgeEndPlate.png) | `SS_CONN_RIDGE` | GB 51022-2015 |
| 6 | 钢柱牛腿托座 | [<img src="images/connections/CantileverCorbelBracket.png" width="132" alt="钢柱牛腿托座">](images/connections/CantileverCorbelBracket.png) | `SS_CONN_CORBEL` | GB 50017-2017 |
| 7 | 主次梁剪力板 | [<img src="images/connections/BeamToBeamShearPlate.png" width="132" alt="主次梁剪力板">](images/connections/BeamToBeamShearPlate.png) | `SS_CONN_SHEARPLATE` | 16G519 |
| 8 | 双角钢铰接 | [<img src="images/connections/BeamColumnDoubleAngleShear.png" width="132" alt="双角钢铰接">](images/connections/BeamColumnDoubleAngleShear.png) | `SS_CONN_DBLANGLE` | GB 50017-2017 |
| 9 | 支撑节点板 | [<img src="images/connections/BraceGussetPlate.png" width="132" alt="支撑节点板">](images/connections/BraceGussetPlate.png) | `SS_CONN_GUSSET` | GB 50017-2017 |
| 10 | 管相贯K/T/Y节点 | [<img src="images/connections/TubularKTJointWelded.png" width="132" alt="管相贯K/T/Y节点">](images/connections/TubularKTJointWelded.png) | `SS_CONN_KTJOINT` | GB 50017-2017 |
| 11 | 外露式柱脚 | [<img src="images/connections/ColumnBasePlate.png" width="132" alt="外露式柱脚">](images/connections/ColumnBasePlate.png) | `SS_CONN_BASEPLATE` | GB 50017-2017 |
| 12 | 埋入/插入式柱脚 | [<img src="images/connections/ColumnBaseEmbedded.png" width="132" alt="埋入/插入式柱脚">](images/connections/ColumnBaseEmbedded.png) | `SS_CONN_EMBEDBASE` | GB 50017-2017 |

## Related Documents

- [Project Home](../README.en.md)
- [HTML User & Reference Guide](./SteelStructureSuite_帮助与规范速查.html)
- [User Manual](./UserManual.md)
- [Gallery & Scripts](./SCRIPT-CATALOG.en.md)
- [中文模型库清单](./MODEL-CATALOG.md)

## Gallery and Scripts

**99 images** in total: 79 structures, 12 detailing connections, and 8 UI/drawing samples. Full image inventory and 	ools/ script descriptions: **[Gallery & Scripts](./SCRIPT-CATALOG.en.md)**.

```powershell
pwsh tools\Update-DocImages.ps1      # re-render every image
pwsh tools\Update-ModelCatalog.ps1  # regenerate all catalogs
```

