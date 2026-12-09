# Gallery & Scripts

> Generated from the source registry and image folders by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: 2026-12-09

Every image is captured directly in AutoCAD right after the plugin builds the geometry (SW isometric, Realistic visual style, light background): **99 images** total - 79 structures, 12 detailing connections, and 8 UI/drawing samples.

| Metric | Count |
|---|---:|
| Structure images | 79 |
| Connection images | 12 |
| UI screenshots | 6 |
| Drawing and BOM samples | 2 |
| **Total** | **99** |

## Scripts

| Script | Purpose | Input / Output |
|---|---|---|
| `tools/Update-DocImages.ps1` | Builds the plugin, drives AutoCAD 2021 to re-render all documentation images, then crops whitespace and syncs the HTML handbook | source → `docs/images/**`, `docs/SteelStructureSuite_帮助与规范速查.html` |
| `tools/Update-ModelCatalog.ps1` | Parses the source registry to generate both catalogs and validates image completeness | `ComponentStandardRegistry.cs`, `ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`, `docs/SCRIPT-CATALOG*.md` |
| `tools/Publish.ps1` | Multi-version build, unified bundle assembly, zip and Inno Setup installer | `SteelStructureSuite.sln` → `dist/**` |
| `tools/Check-XamlResources.ps1` | Static check for undefined StaticResource/DynamicResource keys | `Views/**/*.xaml` → console report |
| `SteelStructureSuite/Commands/GalleryCommands.cs` | In-AutoCAD gallery automation commands (`SS_GALLERY_*`) for modeling, light background, capture, and manifests | AutoCAD session → `_gallery/**` |

Regenerate every image and catalog:

```powershell
# 1. Re-render all images (91 real 3D images plus 8 UI and drawing samples)
pwsh tools\Update-DocImages.ps1

# 2. Regenerate both catalogs
pwsh tools\Update-ModelCatalog.ps1

# 3. Structures only, skip connections (optional)
pwsh tools\Update-DocImages.ps1 -SkipConnections
```

## Structure Images (79)

### Steel Members (5)

| # | Structure | Image | File |
|---:|---|---|---|
| 1 | 直线型钢 | [<img src="images/components/LinearSteelMember.png" width="120" alt="直线型钢">](images/components/LinearSteelMember.png) | `docs/images/components/LinearSteelMember.png` |
| 2 | 弧形型钢 | [<img src="images/components/ArcSteelMember.png" width="120" alt="弧形型钢">](images/components/ArcSteelMember.png) | `docs/images/components/ArcSteelMember.png` |
| 3 | 螺旋型钢 | [<img src="images/components/SpiralSteelMember.png" width="120" alt="螺旋型钢">](images/components/SpiralSteelMember.png) | `docs/images/components/SpiralSteelMember.png` |
| 4 | 型钢立柱 | [<img src="images/components/SteelColumn.png" width="120" alt="型钢立柱">](images/components/SteelColumn.png) | `docs/images/components/SteelColumn.png` |
| 5 | 参数化钢板 | [<img src="images/components/SteelPlate.png" width="120" alt="参数化钢板">](images/components/SteelPlate.png) | `docs/images/components/SteelPlate.png` |

### Industrial Frames (9)

| # | Structure | Image | File |
|---:|---|---|---|
| 6 | 单跨门架 | [<img src="images/components/PortalFrame.png" width="120" alt="单跨门架">](images/components/PortalFrame.png) | `docs/images/components/PortalFrame.png` |
| 7 | 多跨门架 | [<img src="images/components/MultiSpanPortalFrame.png" width="120" alt="多跨门架">](images/components/MultiSpanPortalFrame.png) | `docs/images/components/MultiSpanPortalFrame.png` |
| 8 | 人字撑架 | [<img src="images/components/BracedFrame.png" width="120" alt="人字撑架">](images/components/BracedFrame.png) | `docs/images/components/BracedFrame.png` |
| 9 | 双层管廊 | [<img src="images/components/DoubleTierFrame.png" width="120" alt="双层管廊">](images/components/DoubleTierFrame.png) | `docs/images/components/DoubleTierFrame.png` |
| 10 | 装置框架 | [<img src="images/components/MultiBaySpaceFrame.png" width="120" alt="装置框架">](images/components/MultiBaySpaceFrame.png) | `docs/images/components/MultiBaySpaceFrame.png` |
| 11 | 屋面桁架 | [<img src="images/components/RoofTruss.png" width="120" alt="屋面桁架">](images/components/RoofTruss.png) | `docs/images/components/RoofTruss.png` |
| 12 | 管廊桁桥 | [<img src="images/components/PipeBridgeTruss.png" width="120" alt="管廊桁桥">](images/components/PipeBridgeTruss.png) | `docs/images/components/PipeBridgeTruss.png` |
| 13 | 山墙抗风柱 | [<img src="images/components/GableEndWindColumnFrame.png" width="120" alt="山墙抗风柱">](images/components/GableEndWindColumnFrame.png) | `docs/images/components/GableEndWindColumnFrame.png` |
| 14 | 钢夹层框架 | [<img src="images/components/MezzanineCompositeFrame.png" width="120" alt="钢夹层框架">](images/components/MezzanineCompositeFrame.png) | `docs/images/components/MezzanineCompositeFrame.png` |

### Platforms & Stairs (9)

| # | Structure | Image | File |
|---:|---|---|---|
| 15 | 悬臂托架 | [<img src="images/components/CantileverBracket.png" width="120" alt="悬臂托架">](images/components/CantileverBracket.png) | `docs/images/components/CantileverBracket.png` |
| 16 | 四柱平台 | [<img src="images/components/SpacePlatform.png" width="120" alt="四柱平台">](images/components/SpacePlatform.png) | `docs/images/components/SpacePlatform.png` |
| 17 | 悬挑走道 | [<img src="images/components/CantileverWalkway.png" width="120" alt="悬挑走道">](images/components/CantileverWalkway.png) | `docs/images/components/CantileverWalkway.png` |
| 18 | 螺旋盘梯 | [<img src="images/components/SpiralStair.png" width="120" alt="螺旋盘梯">](images/components/SpiralStair.png) | `docs/images/components/SpiralStair.png` |
| 19 | 直跑斜梯 | [<img src="images/components/StraightStair.png" width="120" alt="直跑斜梯">](images/components/StraightStair.png) | `docs/images/components/StraightStair.png` |
| 20 | 护笼直梯 | [<img src="images/components/SafetyCagedLadder.png" width="120" alt="护笼直梯">](images/components/SafetyCagedLadder.png) | `docs/images/components/SafetyCagedLadder.png` |
| 21 | 安全栏杆 | [<img src="images/components/HandrailGuardrail.png" width="120" alt="安全栏杆">](images/components/HandrailGuardrail.png) | `docs/images/components/HandrailGuardrail.png` |
| 22 | 跨线过桥梯 | [<img src="images/components/CrossoverStairBridge.png" width="120" alt="跨线过桥梯">](images/components/CrossoverStairBridge.png) | `docs/images/components/CrossoverStairBridge.png` |
| 23 | 高空悬挑平台 | [<img src="images/components/CantileverInspectionPlatform.png" width="120" alt="高空悬挑平台">](images/components/CantileverInspectionPlatform.png) | `docs/images/components/CantileverInspectionPlatform.png` |

### Chemical Equipment (6)

| # | Structure | Image | File |
|---:|---|---|---|
| 24 | 容器鞍座 | [<img src="images/components/VesselSupport.png" width="120" alt="容器鞍座">](images/components/VesselSupport.png) | `docs/images/components/VesselSupport.png` |
| 25 | 塔器平台 | [<img src="images/components/TowerCircularPlatform.png" width="120" alt="塔器平台">](images/components/TowerCircularPlatform.png) | `docs/images/components/TowerCircularPlatform.png` |
| 26 | 塔器裙座 | [<img src="images/components/VerticalVesselSkirt.png" width="120" alt="塔器裙座">](images/components/VerticalVesselSkirt.png) | `docs/images/components/VerticalVesselSkirt.png` |
| 27 | 罐顶栏杆 | [<img src="images/components/TankRoofHandrail.png" width="120" alt="罐顶栏杆">](images/components/TankRoofHandrail.png) | `docs/images/components/TankRoofHandrail.png` |
| 28 | 换热器抽芯架 | [<img src="images/components/HeatExchangerRackFrame.png" width="120" alt="换热器抽芯架">](images/components/HeatExchangerRackFrame.png) | `docs/images/components/HeatExchangerRackFrame.png` |
| 29 | 火炬支撑塔架 | [<img src="images/components/FlareStackGuyedTower.png" width="120" alt="火炬支撑塔架">](images/components/FlareStackGuyedTower.png) | `docs/images/components/FlareStackGuyedTower.png` |

### Power & Metallurgy (12)

| # | Structure | Image | File |
|---:|---|---|---|
| 30 | 变电构架 | [<img src="images/components/SubstationGantryFrame.png" width="120" alt="变电构架">](images/components/SubstationGantryFrame.png) | `docs/images/components/SubstationGantryFrame.png` |
| 31 | 电缆支架 | [<img src="images/components/CableTrenchSupport.png" width="120" alt="电缆支架">](images/components/CableTrenchSupport.png) | `docs/images/components/CableTrenchSupport.png` |
| 32 | 重吊车梁 | [<img src="images/components/CraneRunwayGirder.png" width="120" alt="重吊车梁">](images/components/CraneRunwayGirder.png) | `docs/images/components/CraneRunwayGirder.png` |
| 33 | 柱间支撑 | [<img src="images/components/CrossBracingFrame.png" width="120" alt="柱间支撑">](images/components/CrossBracingFrame.png) | `docs/images/components/CrossBracingFrame.png` |
| 34 | 独立避雷针 | [<img src="images/components/SubstationLightningMast.png" width="120" alt="独立避雷针">](images/components/SubstationLightningMast.png) | `docs/images/components/SubstationLightningMast.png` |
| 35 | 一次设备支架 | [<img src="images/components/SubstationEquipmentSupport.png" width="120" alt="一次设备支架">](images/components/SubstationEquipmentSupport.png) | `docs/images/components/SubstationEquipmentSupport.png` |
| 36 | 管母线支撑架 | [<img src="images/components/SubstationBusbarBridge.png" width="120" alt="管母线支撑架">](images/components/SubstationBusbarBridge.png) | `docs/images/components/SubstationBusbarBridge.png` |
| 37 | 主变防火墙骨架 | [<img src="images/components/SubstationTransformerFirewallFrame.png" width="120" alt="主变防火墙骨架">](images/components/SubstationTransformerFirewallFrame.png) | `docs/images/components/SubstationTransformerFirewallFrame.png` |
| 38 | GIS检修钢平台 | [<img src="images/components/SubstationGISPlatform.png" width="120" alt="GIS检修钢平台">](images/components/SubstationGISPlatform.png) | `docs/images/components/SubstationGISPlatform.png` |
| 39 | 主变门型构架 | [<img src="images/components/SubstationTransformerGantry.png" width="120" alt="主变门型构架">](images/components/SubstationTransformerGantry.png) | `docs/images/components/SubstationTransformerGantry.png` |
| 40 | 电容器钢构架 | [<img src="images/components/SubstationCapacitorRack.png" width="120" alt="电容器钢构架">](images/components/SubstationCapacitorRack.png) | `docs/images/components/SubstationCapacitorRack.png` |
| 41 | 架空电缆桥架柱 | [<img src="images/components/SubstationCableBridge.png" width="120" alt="架空电缆桥架柱">](images/components/SubstationCableBridge.png) | `docs/images/components/SubstationCableBridge.png` |

### Special Structures (10)

| # | Structure | Image | File |
|---:|---|---|---|
| 42 | 空间网架 | [<img src="images/components/SpaceGridTruss.png" width="120" alt="空间网架">](images/components/SpaceGridTruss.png) | `docs/images/components/SpaceGridTruss.png` |
| 43 | 箱形主梁 | [<img src="images/components/BoxGirderBeam.png" width="120" alt="箱形主梁">](images/components/BoxGirderBeam.png) | `docs/images/components/BoxGirderBeam.png` |
| 44 | 格构式柱 | [<img src="images/components/LatticeLacedColumn.png" width="120" alt="格构式柱">](images/components/LatticeLacedColumn.png) | `docs/images/components/LatticeLacedColumn.png` |
| 45 | 檩条拉条 | [<img src="images/components/PurlinGirtSystem.png" width="120" alt="檩条拉条">](images/components/PurlinGirtSystem.png) | `docs/images/components/PurlinGirtSystem.png` |
| 46 | 单轨吊梁 | [<img src="images/components/MonorailHoistBeam.png" width="120" alt="单轨吊梁">](images/components/MonorailHoistBeam.png) | `docs/images/components/MonorailHoistBeam.png` |
| 47 | 工业烟囱 | [<img src="images/components/SteelChimneyStack.png" width="120" alt="工业烟囱">](images/components/SteelChimneyStack.png) | `docs/images/components/SteelChimneyStack.png` |
| 48 | 撬装底座 | [<img src="images/components/EquipmentSkidBase.png" width="120" alt="撬装底座">](images/components/EquipmentSkidBase.png) | `docs/images/components/EquipmentSkidBase.png` |
| 49 | 钢制筒仓 | [<img src="images/components/SteelSiloHopper.png" width="120" alt="钢制筒仓">](images/components/SteelSiloHopper.png) | `docs/images/components/SteelSiloHopper.png` |
| 50 | 皮带机通廊桁架 | [<img src="images/components/ConveyorGalleryTruss.png" width="120" alt="皮带机通廊桁架">](images/components/ConveyorGalleryTruss.png) | `docs/images/components/ConveyorGalleryTruss.png` |
| 51 | 柱面网壳屋盖 | [<img src="images/components/SpaceBarrelVaultTruss.png" width="120" alt="柱面网壳屋盖">](images/components/SpaceBarrelVaultTruss.png) | `docs/images/components/SpaceBarrelVaultTruss.png` |

### Zone Assemblies (10)

| # | Structure | Image | File |
|---:|---|---|---|
| 52 | 钢平台成套 | [<img src="images/components/PlatformAssembly.png" width="120" alt="钢平台成套">](images/components/PlatformAssembly.png) | `docs/images/components/PlatformAssembly.png` |
| 53 | 厂房柱列 | [<img src="images/components/ColumnRowAssembly.png" width="120" alt="厂房柱列">](images/components/ColumnRowAssembly.png) | `docs/images/components/ColumnRowAssembly.png` |
| 54 | 管廊成套 | [<img src="images/components/PipeRackAssembly.png" width="120" alt="管廊成套">](images/components/PipeRackAssembly.png) | `docs/images/components/PipeRackAssembly.png` |
| 55 | 楼梯成套 | [<img src="images/components/StairAssembly.png" width="120" alt="楼梯成套">](images/components/StairAssembly.png) | `docs/images/components/StairAssembly.png` |
| 56 | 轻钢厂房成套 | [<img src="images/components/PortalHallAssembly.png" width="120" alt="轻钢厂房成套">](images/components/PortalHallAssembly.png) | `docs/images/components/PortalHallAssembly.png` |
| 57 | 连廊通廊成套 | [<img src="images/components/WalkwayBridgeAssembly.png" width="120" alt="连廊通廊成套">](images/components/WalkwayBridgeAssembly.png) | `docs/images/components/WalkwayBridgeAssembly.png` |
| 58 | 设备框架成套 | [<img src="images/components/EquipmentFrameAssembly.png" width="120" alt="设备框架成套">](images/components/EquipmentFrameAssembly.png) | `docs/images/components/EquipmentFrameAssembly.png` |
| 59 | 钢雨棚成套 | [<img src="images/components/CanopyAssembly.png" width="120" alt="钢雨棚成套">](images/components/CanopyAssembly.png) | `docs/images/components/CanopyAssembly.png` |
| 60 | 变电配电区成套 | [<img src="images/components/SubstationSwitchyardAssembly.png" width="120" alt="变电配电区成套">](images/components/SubstationSwitchyardAssembly.png) | `docs/images/components/SubstationSwitchyardAssembly.png` |
| 61 | 管廊走道梯道组合 | [<img src="images/components/IndustrialCorridorAssembly.png" width="120" alt="管廊走道梯道组合">](images/components/IndustrialCorridorAssembly.png) | `docs/images/components/IndustrialCorridorAssembly.png` |

### Pipe Supports & Hangers (18)

| # | Structure | Image | File |
|---:|---|---|---|
| 62 | 加劲管托 | [<img src="images/components/PipeShoeSupport.png" width="120" alt="加劲管托">](images/components/PipeShoeSupport.png) | `docs/images/components/PipeShoeSupport.png` |
| 63 | 悬臂管架 | [<img src="images/components/PipeCantileverSupport.png" width="120" alt="悬臂管架">](images/components/PipeCantileverSupport.png) | `docs/images/components/PipeCantileverSupport.png` |
| 64 | 三角管架 | [<img src="images/components/PipeTriangularSupport.png" width="120" alt="三角管架">](images/components/PipeTriangularSupport.png) | `docs/images/components/PipeTriangularSupport.png` |
| 65 | L形/倒L架 | [<img src="images/components/PipeLFrameSupport.png" width="120" alt="L形/倒L架">](images/components/PipeLFrameSupport.png) | `docs/images/components/PipeLFrameSupport.png` |
| 66 | T形/倒T架 | [<img src="images/components/PipeTFrameSupport.png" width="120" alt="T形/倒T架">](images/components/PipeTFrameSupport.png) | `docs/images/components/PipeTFrameSupport.png` |
| 67 | 门形/倒门架 | [<img src="images/components/PipePortalSupport.png" width="120" alt="门形/倒门架">](images/components/PipePortalSupport.png) | `docs/images/components/PipePortalSupport.png` |
| 68 | 单杆吊架 | [<img src="images/components/PipeSingleRodHanger.png" width="120" alt="单杆吊架">](images/components/PipeSingleRodHanger.png) | `docs/images/components/PipeSingleRodHanger.png` |
| 69 | 双杆吊架 | [<img src="images/components/PipeDoubleRodHanger.png" width="120" alt="双杆吊架">](images/components/PipeDoubleRodHanger.png) | `docs/images/components/PipeDoubleRodHanger.png` |
| 70 | 耳轴支腿 | [<img src="images/components/PipeTrunnionSupport.png" width="120" alt="耳轴支腿">](images/components/PipeTrunnionSupport.png) | `docs/images/components/PipeTrunnionSupport.png` |
| 71 | 可调支架 | [<img src="images/components/PipeAdjustableSupport.png" width="120" alt="可调支架">](images/components/PipeAdjustableSupport.png) | `docs/images/components/PipeAdjustableSupport.png` |
| 72 | 可变弹簧 | [<img src="images/components/PipeSpringHanger.png" width="120" alt="可变弹簧">](images/components/PipeSpringHanger.png) | `docs/images/components/PipeSpringHanger.png` |
| 73 | 恒力弹簧 | [<img src="images/components/PipeConstantSpringHanger.png" width="120" alt="恒力弹簧">](images/components/PipeConstantSpringHanger.png) | `docs/images/components/PipeConstantSpringHanger.png` |
| 74 | 导向限位 | [<img src="images/components/PipeGuideStopSupport.png" width="120" alt="导向限位">](images/components/PipeGuideStopSupport.png) | `docs/images/components/PipeGuideStopSupport.png` |
| 75 | 固定管架 | [<img src="images/components/PipeAnchorFixedSupport.png" width="120" alt="固定管架">](images/components/PipeAnchorFixedSupport.png) | `docs/images/components/PipeAnchorFixedSupport.png` |
| 76 | PTFE滑托 | [<img src="images/components/PipeSlidingPtfeShoe.png" width="120" alt="PTFE滑托">](images/components/PipeSlidingPtfeShoe.png) | `docs/images/components/PipeSlidingPtfeShoe.png` |
| 77 | 保冷管托 | [<img src="images/components/PipeCryogenicInsulatedSupport.png" width="120" alt="保冷管托">](images/components/PipeCryogenicInsulatedSupport.png) | `docs/images/components/PipeCryogenicInsulatedSupport.png` |
| 78 | 立管管夹 | [<img src="images/components/PipeRiserClampSupport.png" width="120" alt="立管管夹">](images/components/PipeRiserClampSupport.png) | `docs/images/components/PipeRiserClampSupport.png` |
| 79 | 刚性拉撑 | [<img src="images/components/PipeSwayBraceSnubber.png" width="120" alt="刚性拉撑">](images/components/PipeSwayBraceSnubber.png) | `docs/images/components/PipeSwayBraceSnubber.png` |

## Detailing Connection Images (12)

| # | Connection | Image | File |
|---:|---|---|---|
| 1 | 端板刚接 | [<img src="images/connections/BeamColumnEndPlateMoment.png" width="120" alt="端板刚接">](images/connections/BeamColumnEndPlateMoment.png) | `docs/images/connections/BeamColumnEndPlateMoment.png` |
| 2 | 栓焊刚接 | [<img src="images/connections/BeamColumnWeldedBoltedMoment.png" width="120" alt="栓焊刚接">](images/connections/BeamColumnWeldedBoltedMoment.png) | `docs/images/connections/BeamColumnWeldedBoltedMoment.png` |
| 3 | 钢梁拼接 | [<img src="images/connections/BeamSpliceBolted.png" width="120" alt="钢梁拼接">](images/connections/BeamSpliceBolted.png) | `docs/images/connections/BeamSpliceBolted.png` |
| 4 | 钢柱拼接 | [<img src="images/connections/ColumnSpliceBolted.png" width="120" alt="钢柱拼接">](images/connections/ColumnSpliceBolted.png) | `docs/images/connections/ColumnSpliceBolted.png` |
| 5 | 门架屋脊端板 | [<img src="images/connections/PortalFrameRidgeEndPlate.png" width="120" alt="门架屋脊端板">](images/connections/PortalFrameRidgeEndPlate.png) | `docs/images/connections/PortalFrameRidgeEndPlate.png` |
| 6 | 钢柱牛腿托座 | [<img src="images/connections/CantileverCorbelBracket.png" width="120" alt="钢柱牛腿托座">](images/connections/CantileverCorbelBracket.png) | `docs/images/connections/CantileverCorbelBracket.png` |
| 7 | 主次梁剪力板 | [<img src="images/connections/BeamToBeamShearPlate.png" width="120" alt="主次梁剪力板">](images/connections/BeamToBeamShearPlate.png) | `docs/images/connections/BeamToBeamShearPlate.png` |
| 8 | 双角钢铰接 | [<img src="images/connections/BeamColumnDoubleAngleShear.png" width="120" alt="双角钢铰接">](images/connections/BeamColumnDoubleAngleShear.png) | `docs/images/connections/BeamColumnDoubleAngleShear.png` |
| 9 | 支撑节点板 | [<img src="images/connections/BraceGussetPlate.png" width="120" alt="支撑节点板">](images/connections/BraceGussetPlate.png) | `docs/images/connections/BraceGussetPlate.png` |
| 10 | 管相贯K/T/Y节点 | [<img src="images/connections/TubularKTJointWelded.png" width="120" alt="管相贯K/T/Y节点">](images/connections/TubularKTJointWelded.png) | `docs/images/connections/TubularKTJointWelded.png` |
| 11 | 外露式柱脚 | [<img src="images/connections/ColumnBasePlate.png" width="120" alt="外露式柱脚">](images/connections/ColumnBasePlate.png) | `docs/images/connections/ColumnBasePlate.png` |
| 12 | 埋入/插入式柱脚 | [<img src="images/connections/ColumnBaseEmbedded.png" width="120" alt="埋入/插入式柱脚">](images/connections/ColumnBaseEmbedded.png) | `docs/images/connections/ColumnBaseEmbedded.png` |

## UI and Drawing Samples (8)

| Image | File |
|---|---|
| [<img src="images/detail-drawing.png" width="260" alt="detail-drawing">](images/detail-drawing.png) | `docs/images/detail-drawing.png` |
| [<img src="images/takeoff-sample.png" width="260" alt="takeoff-sample">](images/takeoff-sample.png) | `docs/images/takeoff-sample.png` |
| [<img src="images/ui-catalog.png" width="260" alt="ui-catalog">](images/ui-catalog.png) | `docs/images/ui-catalog.png` |
| [<img src="images/ui-connection-detail.png" width="260" alt="ui-connection-detail">](images/ui-connection-detail.png) | `docs/images/ui-connection-detail.png` |
| [<img src="images/ui-help.png" width="260" alt="ui-help">](images/ui-help.png) | `docs/images/ui-help.png` |
| [<img src="images/ui-sections.png" width="260" alt="ui-sections">](images/ui-sections.png) | `docs/images/ui-sections.png` |
| [<img src="images/ui-structure-edit.png" width="260" alt="ui-structure-edit">](images/ui-structure-edit.png) | `docs/images/ui-structure-edit.png` |
| [<img src="images/ui-takeoff.png" width="260" alt="ui-takeoff">](images/ui-takeoff.png) | `docs/images/ui-takeoff.png` |

## Related Documents

- [Project Home](../README.en.md)
- [Model Catalog](./MODEL-CATALOG.en.md)
- [中文图库与脚本清单](./SCRIPT-CATALOG.md)

