# Gallery & Scripts

> Generated from the source registry and image folders by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: 2026-12-11

Every image is captured directly in AutoCAD right after the plugin builds the geometry (SW isometric, Realistic visual style, light background): **192 images** total - 126 structures, 32 detailing connections, and 34 UI/drawing samples (including v2.1.0 showcase and UI screenshots).

| Metric | Count |
|---|---:|
| Structure images | 126 |
| Connection images | 32 |
| UI and drawing samples | 34 |
| **Total** | **189** |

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

## Structure Images (120)

### Steel Members (5)

| # | Structure | Image | File |
|---:|---|---|---|
| 1 | 直线型钢 | [<img src="images/components/LinearSteelMember.png" width="120" alt="直线型钢">](images/components/LinearSteelMember.png) | `docs/images/components/LinearSteelMember.png` |
| 2 | 弧形型钢 | [<img src="images/components/ArcSteelMember.png" width="120" alt="弧形型钢">](images/components/ArcSteelMember.png) | `docs/images/components/ArcSteelMember.png` |
| 3 | 螺旋型钢 | [<img src="images/components/SpiralSteelMember.png" width="120" alt="螺旋型钢">](images/components/SpiralSteelMember.png) | `docs/images/components/SpiralSteelMember.png` |
| 4 | 型钢立柱 | [<img src="images/components/SteelColumn.png" width="120" alt="型钢立柱">](images/components/SteelColumn.png) | `docs/images/components/SteelColumn.png` |
| 5 | 钢板 | [<img src="images/components/SteelPlate.png" width="120" alt="钢板">](images/components/SteelPlate.png) | `docs/images/components/SteelPlate.png` |

### Industrial Frames (26)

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
| 15 | 单坡门式刚架 | [<img src="images/components/SingleSlopePortalFrame.png" width="120" alt="单坡门式刚架">](images/components/SingleSlopePortalFrame.png) | `docs/images/components/SingleSlopePortalFrame.png` |
| 16 | 高低跨门式刚架 | [<img src="images/components/HighLowSpanPortalFrame.png" width="120" alt="高低跨门式刚架">](images/components/HighLowSpanPortalFrame.png) | `docs/images/components/HighLowSpanPortalFrame.png` |
| 17 | 带吊车门式刚架 | [<img src="images/components/CranePortalFrame.png" width="120" alt="带吊车门式刚架">](images/components/CranePortalFrame.png) | `docs/images/components/CranePortalFrame.png` |
| 18 | 带天窗门式刚架 | [<img src="images/components/SkylightPortalFrame.png" width="120" alt="带天窗门式刚架">](images/components/SkylightPortalFrame.png) | `docs/images/components/SkylightPortalFrame.png` |
| 19 | 山墙柱 | [<img src="images/components/GableEndColumn.png" width="120" alt="山墙柱">](images/components/GableEndColumn.png) | `docs/images/components/GableEndColumn.png` |
| 20 | 墙梁 | [<img src="images/components/WallGirtBeam.png" width="120" alt="墙梁">](images/components/WallGirtBeam.png) | `docs/images/components/WallGirtBeam.png` |
| 21 | 屋面水平支撑 | [<img src="images/components/RoofHorizontalBracing.png" width="120" alt="屋面水平支撑">](images/components/RoofHorizontalBracing.png) | `docs/images/components/RoofHorizontalBracing.png` |
| 22 | 纵向系杆 | [<img src="images/components/LongitudinalTieStrut.png" width="120" alt="纵向系杆">](images/components/LongitudinalTieStrut.png) | `docs/images/components/LongitudinalTieStrut.png` |
| 23 | 隅撑 | [<img src="images/components/KneeBraceStrut.png" width="120" alt="隅撑">](images/components/KneeBraceStrut.png) | `docs/images/components/KneeBraceStrut.png` |
| 24 | 檩条拉条 | [<img src="images/components/SagRodBracing.png" width="120" alt="檩条拉条">](images/components/SagRodBracing.png) | `docs/images/components/SagRodBracing.png` |
| 25 | 钢天沟 | [<img src="images/components/RoofSteelGutter.png" width="120" alt="钢天沟">](images/components/RoofSteelGutter.png) | `docs/images/components/RoofSteelGutter.png` |
| 26 | 偏心支撑钢框架 | [<img src="images/components/EccentricBracedFrame.png" width="120" alt="偏心支撑钢框架">](images/components/EccentricBracedFrame.png) | `docs/images/components/EccentricBracedFrame.png` |
| 27 | 屈曲约束支撑框架 | [<img src="images/components/BucklingRestrainedBraceFrame.png" width="120" alt="屈曲约束支撑框架">](images/components/BucklingRestrainedBraceFrame.png) | `docs/images/components/BucklingRestrainedBraceFrame.png` |
| 28 | 组合楼板钢梁 | [<img src="images/components/CompositeFloorBeam.png" width="120" alt="组合楼板钢梁">](images/components/CompositeFloorBeam.png) | `docs/images/components/CompositeFloorBeam.png` |
| 29 | 伸臂桁架 | [<img src="images/components/OutriggerTruss.png" width="120" alt="伸臂桁架">](images/components/OutriggerTruss.png) | `docs/images/components/OutriggerTruss.png` |
| 30 | 腰桁架 | [<img src="images/components/BeltTruss.png" width="120" alt="腰桁架">](images/components/BeltTruss.png) | `docs/images/components/BeltTruss.png` |
| 31 | 转换桁架 | [<img src="images/components/TransferTruss.png" width="120" alt="转换桁架">](images/components/TransferTruss.png) | `docs/images/components/TransferTruss.png` |

### Platforms & Stairs (9)

| # | Structure | Image | File |
|---:|---|---|---|
| 32 | 悬臂托架 | [<img src="images/components/CantileverBracket.png" width="120" alt="悬臂托架">](images/components/CantileverBracket.png) | `docs/images/components/CantileverBracket.png` |
| 33 | 四柱平台 | [<img src="images/components/SpacePlatform.png" width="120" alt="四柱平台">](images/components/SpacePlatform.png) | `docs/images/components/SpacePlatform.png` |
| 34 | 悬挑走道 | [<img src="images/components/CantileverWalkway.png" width="120" alt="悬挑走道">](images/components/CantileverWalkway.png) | `docs/images/components/CantileverWalkway.png` |
| 35 | 螺旋盘梯 | [<img src="images/components/SpiralStair.png" width="120" alt="螺旋盘梯">](images/components/SpiralStair.png) | `docs/images/components/SpiralStair.png` |
| 36 | 直跑斜梯 | [<img src="images/components/StraightStair.png" width="120" alt="直跑斜梯">](images/components/StraightStair.png) | `docs/images/components/StraightStair.png` |
| 37 | 护笼直梯 | [<img src="images/components/SafetyCagedLadder.png" width="120" alt="护笼直梯">](images/components/SafetyCagedLadder.png) | `docs/images/components/SafetyCagedLadder.png` |
| 38 | 安全栏杆 | [<img src="images/components/HandrailGuardrail.png" width="120" alt="安全栏杆">](images/components/HandrailGuardrail.png) | `docs/images/components/HandrailGuardrail.png` |
| 39 | 跨线过桥梯 | [<img src="images/components/CrossoverStairBridge.png" width="120" alt="跨线过桥梯">](images/components/CrossoverStairBridge.png) | `docs/images/components/CrossoverStairBridge.png` |
| 40 | 高空悬挑平台 | [<img src="images/components/CantileverInspectionPlatform.png" width="120" alt="高空悬挑平台">](images/components/CantileverInspectionPlatform.png) | `docs/images/components/CantileverInspectionPlatform.png` |

### Chemical Equipment (11)

| # | Structure | Image | File |
|---:|---|---|---|
| 41 | 容器鞍座 | [<img src="images/components/VesselSupport.png" width="120" alt="容器鞍座">](images/components/VesselSupport.png) | `docs/images/components/VesselSupport.png` |
| 42 | 塔器平台 | [<img src="images/components/TowerCircularPlatform.png" width="120" alt="塔器平台">](images/components/TowerCircularPlatform.png) | `docs/images/components/TowerCircularPlatform.png` |
| 43 | 塔器裙座 | [<img src="images/components/VerticalVesselSkirt.png" width="120" alt="塔器裙座">](images/components/VerticalVesselSkirt.png) | `docs/images/components/VerticalVesselSkirt.png` |
| 44 | 罐顶栏杆 | [<img src="images/components/TankRoofHandrail.png" width="120" alt="罐顶栏杆">](images/components/TankRoofHandrail.png) | `docs/images/components/TankRoofHandrail.png` |
| 45 | 换热器抽芯架 | [<img src="images/components/HeatExchangerRackFrame.png" width="120" alt="换热器抽芯架">](images/components/HeatExchangerRackFrame.png) | `docs/images/components/HeatExchangerRackFrame.png` |
| 46 | 火炬支撑塔架 | [<img src="images/components/FlareStackGuyedTower.png" width="120" alt="火炬支撑塔架">](images/components/FlareStackGuyedTower.png) | `docs/images/components/FlareStackGuyedTower.png` |
| 47 | 多层综合管廊 | [<img src="images/components/MultiTierPipeRack.png" width="120" alt="多层综合管廊">](images/components/MultiTierPipeRack.png) | `docs/images/components/MultiTierPipeRack.png` |
| 48 | 工业炉体框架 | [<img src="images/components/FurnaceSteelFrame.png" width="120" alt="工业炉体框架">](images/components/FurnaceSteelFrame.png) | `docs/images/components/FurnaceSteelFrame.png` |
| 49 | 钢制立式储罐 | [<img src="images/components/StorageTankShell.png" width="120" alt="钢制立式储罐">](images/components/StorageTankShell.png) | `docs/images/components/StorageTankShell.png` |
| 50 | 卧式管道鞍座 | [<img src="images/components/PipeSaddleSupport.png" width="120" alt="卧式管道鞍座">](images/components/PipeSaddleSupport.png) | `docs/images/components/PipeSaddleSupport.png` |
| 51 | 空分冷箱框架 | [<img src="images/components/ColdBoxSteelFrame.png" width="120" alt="空分冷箱框架">](images/components/ColdBoxSteelFrame.png) | `docs/images/components/ColdBoxSteelFrame.png` |

### Power & Metallurgy (17)

| # | Structure | Image | File |
|---:|---|---|---|
| 52 | 变电构架 | [<img src="images/components/SubstationGantryFrame.png" width="120" alt="变电构架">](images/components/SubstationGantryFrame.png) | `docs/images/components/SubstationGantryFrame.png` |
| 53 | 电缆支架 | [<img src="images/components/CableTrenchSupport.png" width="120" alt="电缆支架">](images/components/CableTrenchSupport.png) | `docs/images/components/CableTrenchSupport.png` |
| 54 | 重型吊车梁 | [<img src="images/components/CraneRunwayGirder.png" width="120" alt="重型吊车梁">](images/components/CraneRunwayGirder.png) | `docs/images/components/CraneRunwayGirder.png` |
| 55 | 柱间支撑 | [<img src="images/components/CrossBracingFrame.png" width="120" alt="柱间支撑">](images/components/CrossBracingFrame.png) | `docs/images/components/CrossBracingFrame.png` |
| 56 | 独立避雷针 | [<img src="images/components/SubstationLightningMast.png" width="120" alt="独立避雷针">](images/components/SubstationLightningMast.png) | `docs/images/components/SubstationLightningMast.png` |
| 57 | 一次设备支架 | [<img src="images/components/SubstationEquipmentSupport.png" width="120" alt="一次设备支架">](images/components/SubstationEquipmentSupport.png) | `docs/images/components/SubstationEquipmentSupport.png` |
| 58 | 管母线支撑架 | [<img src="images/components/SubstationBusbarBridge.png" width="120" alt="管母线支撑架">](images/components/SubstationBusbarBridge.png) | `docs/images/components/SubstationBusbarBridge.png` |
| 59 | 主变防火墙骨架 | [<img src="images/components/SubstationTransformerFirewallFrame.png" width="120" alt="主变防火墙骨架">](images/components/SubstationTransformerFirewallFrame.png) | `docs/images/components/SubstationTransformerFirewallFrame.png` |
| 60 | GIS检修钢平台 | [<img src="images/components/SubstationGISPlatform.png" width="120" alt="GIS检修钢平台">](images/components/SubstationGISPlatform.png) | `docs/images/components/SubstationGISPlatform.png` |
| 61 | 主变门型构架 | [<img src="images/components/SubstationTransformerGantry.png" width="120" alt="主变门型构架">](images/components/SubstationTransformerGantry.png) | `docs/images/components/SubstationTransformerGantry.png` |
| 62 | 电容器钢构架 | [<img src="images/components/SubstationCapacitorRack.png" width="120" alt="电容器钢构架">](images/components/SubstationCapacitorRack.png) | `docs/images/components/SubstationCapacitorRack.png` |
| 63 | 架空电缆桥架柱 | [<img src="images/components/SubstationCableBridge.png" width="120" alt="架空电缆桥架柱">](images/components/SubstationCableBridge.png) | `docs/images/components/SubstationCableBridge.png` |
| 64 | 变电人字柱构架 | [<img src="images/components/AFrameSubstationGantry.png" width="120" alt="变电人字柱构架">](images/components/AFrameSubstationGantry.png) | `docs/images/components/AFrameSubstationGantry.png` |
| 65 | 固定式光伏支架 | [<img src="images/components/FixedPvMountingRack.png" width="120" alt="固定式光伏支架">](images/components/FixedPvMountingRack.png) | `docs/images/components/FixedPvMountingRack.png` |
| 66 | 可调/跟踪光伏支架 | [<img src="images/components/TrackingPvMountingRack.png" width="120" alt="可调/跟踪光伏支架">](images/components/TrackingPvMountingRack.png) | `docs/images/components/TrackingPvMountingRack.png` |
| 67 | 风机钢塔筒 | [<img src="images/components/WindTurbineTower.png" width="120" alt="风机钢塔筒">](images/components/WindTurbineTower.png) | `docs/images/components/WindTurbineTower.png` |
| 68 | 储能舱/箱变基础平台 | [<img src="images/components/EnergyStoragePlatform.png" width="120" alt="储能舱/箱变基础平台">](images/components/EnergyStoragePlatform.png) | `docs/images/components/EnergyStoragePlatform.png` |

### Special Structures (20)

| # | Structure | Image | File |
|---:|---|---|---|
| 69 | 空间网架 | [<img src="images/components/SpaceGridTruss.png" width="120" alt="空间网架">](images/components/SpaceGridTruss.png) | `docs/images/components/SpaceGridTruss.png` |
| 70 | 箱形主梁 | [<img src="images/components/BoxGirderBeam.png" width="120" alt="箱形主梁">](images/components/BoxGirderBeam.png) | `docs/images/components/BoxGirderBeam.png` |
| 71 | 格构式柱 | [<img src="images/components/LatticeLacedColumn.png" width="120" alt="格构式柱">](images/components/LatticeLacedColumn.png) | `docs/images/components/LatticeLacedColumn.png` |
| 72 | 檩条拉条 | [<img src="images/components/PurlinGirtSystem.png" width="120" alt="檩条拉条">](images/components/PurlinGirtSystem.png) | `docs/images/components/PurlinGirtSystem.png` |
| 73 | 单轨吊梁 | [<img src="images/components/MonorailHoistBeam.png" width="120" alt="单轨吊梁">](images/components/MonorailHoistBeam.png) | `docs/images/components/MonorailHoistBeam.png` |
| 74 | 工业烟囱 | [<img src="images/components/SteelChimneyStack.png" width="120" alt="工业烟囱">](images/components/SteelChimneyStack.png) | `docs/images/components/SteelChimneyStack.png` |
| 75 | 撬装底座 | [<img src="images/components/EquipmentSkidBase.png" width="120" alt="撬装底座">](images/components/EquipmentSkidBase.png) | `docs/images/components/EquipmentSkidBase.png` |
| 76 | 钢制筒仓 | [<img src="images/components/SteelSiloHopper.png" width="120" alt="钢制筒仓">](images/components/SteelSiloHopper.png) | `docs/images/components/SteelSiloHopper.png` |
| 77 | 皮带机通廊桁架 | [<img src="images/components/ConveyorGalleryTruss.png" width="120" alt="皮带机通廊桁架">](images/components/ConveyorGalleryTruss.png) | `docs/images/components/ConveyorGalleryTruss.png` |
| 78 | 柱面网壳屋盖 | [<img src="images/components/SpaceBarrelVaultTruss.png" width="120" alt="柱面网壳屋盖">](images/components/SpaceBarrelVaultTruss.png) | `docs/images/components/SpaceBarrelVaultTruss.png` |
| 79 | 斜放四角锥网架 | [<img src="images/components/DiagonalSquarePyramidGrid.png" width="120" alt="斜放四角锥网架">](images/components/DiagonalSquarePyramidGrid.png) | `docs/images/components/DiagonalSquarePyramidGrid.png` |
| 80 | 三角锥网架 | [<img src="images/components/TriangularPyramidGrid.png" width="120" alt="三角锥网架">](images/components/TriangularPyramidGrid.png) | `docs/images/components/TriangularPyramidGrid.png` |
| 81 | 蜂窝形网架 | [<img src="images/components/HoneycombSpaceGrid.png" width="120" alt="蜂窝形网架">](images/components/HoneycombSpaceGrid.png) | `docs/images/components/HoneycombSpaceGrid.png` |
| 82 | 球面网壳 | [<img src="images/components/SphericalDomeShell.png" width="120" alt="球面网壳">](images/components/SphericalDomeShell.png) | `docs/images/components/SphericalDomeShell.png` |
| 83 | 张弦梁 | [<img src="images/components/BeamStringStructure.png" width="120" alt="张弦梁">](images/components/BeamStringStructure.png) | `docs/images/components/BeamStringStructure.png` |
| 84 | 三角形管桁架 | [<img src="images/components/TriangularPipeTruss.png" width="120" alt="三角形管桁架">](images/components/TriangularPipeTruss.png) | `docs/images/components/TriangularPipeTruss.png` |
| 85 | 梯形管桁架 | [<img src="images/components/TrapezoidalPipeTruss.png" width="120" alt="梯形管桁架">](images/components/TrapezoidalPipeTruss.png) | `docs/images/components/TrapezoidalPipeTruss.png` |
| 86 | 市政人行天桥 | [<img src="images/components/PedestrianOverpassBridge.png" width="120" alt="市政人行天桥">](images/components/PedestrianOverpassBridge.png) | `docs/images/components/PedestrianOverpassBridge.png` |
| 87 | 幕墙钢龙骨 | [<img src="images/components/CurtainWallMullionFrame.png" width="120" alt="幕墙钢龙骨">](images/components/CurtainWallMullionFrame.png) | `docs/images/components/CurtainWallMullionFrame.png` |
| 88 | 广告牌/信号灯杆 | [<img src="images/components/BillboardTrafficPole.png" width="120" alt="广告牌/信号灯杆">](images/components/BillboardTrafficPole.png) | `docs/images/components/BillboardTrafficPole.png` |

### Zone Assemblies (10)

| # | Structure | Image | File |
|---:|---|---|---|
| 89 | 钢平台成套 | [<img src="images/components/PlatformAssembly.png" width="120" alt="钢平台成套">](images/components/PlatformAssembly.png) | `docs/images/components/PlatformAssembly.png` |
| 90 | 厂房柱列成套 | [<img src="images/components/ColumnRowAssembly.png" width="120" alt="厂房柱列成套">](images/components/ColumnRowAssembly.png) | `docs/images/components/ColumnRowAssembly.png` |
| 91 | 管廊成套 | [<img src="images/components/PipeRackAssembly.png" width="120" alt="管廊成套">](images/components/PipeRackAssembly.png) | `docs/images/components/PipeRackAssembly.png` |
| 92 | 楼梯成套 | [<img src="images/components/StairAssembly.png" width="120" alt="楼梯成套">](images/components/StairAssembly.png) | `docs/images/components/StairAssembly.png` |
| 93 | 轻钢厂房成套 | [<img src="images/components/PortalHallAssembly.png" width="120" alt="轻钢厂房成套">](images/components/PortalHallAssembly.png) | `docs/images/components/PortalHallAssembly.png` |
| 94 | 连廊通廊成套 | [<img src="images/components/WalkwayBridgeAssembly.png" width="120" alt="连廊通廊成套">](images/components/WalkwayBridgeAssembly.png) | `docs/images/components/WalkwayBridgeAssembly.png` |
| 95 | 设备框架成套 | [<img src="images/components/EquipmentFrameAssembly.png" width="120" alt="设备框架成套">](images/components/EquipmentFrameAssembly.png) | `docs/images/components/EquipmentFrameAssembly.png` |
| 96 | 钢雨棚成套 | [<img src="images/components/CanopyAssembly.png" width="120" alt="钢雨棚成套">](images/components/CanopyAssembly.png) | `docs/images/components/CanopyAssembly.png` |
| 97 | 变电配电区成套 | [<img src="images/components/SubstationSwitchyardAssembly.png" width="120" alt="变电配电区成套">](images/components/SubstationSwitchyardAssembly.png) | `docs/images/components/SubstationSwitchyardAssembly.png` |
| 98 | 管廊走道梯道成套 | [<img src="images/components/IndustrialCorridorAssembly.png" width="120" alt="管廊走道梯道成套">](images/components/IndustrialCorridorAssembly.png) | `docs/images/components/IndustrialCorridorAssembly.png` |

### Pipe Supports & Hangers (18)

| # | Structure | Image | File |
|---:|---|---|---|
| 99 | 加劲管托 | [<img src="images/components/PipeShoeSupport.png" width="120" alt="加劲管托">](images/components/PipeShoeSupport.png) | `docs/images/components/PipeShoeSupport.png` |
| 100 | 悬臂管架 | [<img src="images/components/PipeCantileverSupport.png" width="120" alt="悬臂管架">](images/components/PipeCantileverSupport.png) | `docs/images/components/PipeCantileverSupport.png` |
| 101 | 三角管架 | [<img src="images/components/PipeTriangularSupport.png" width="120" alt="三角管架">](images/components/PipeTriangularSupport.png) | `docs/images/components/PipeTriangularSupport.png` |
| 102 | L形/倒L架 | [<img src="images/components/PipeLFrameSupport.png" width="120" alt="L形/倒L架">](images/components/PipeLFrameSupport.png) | `docs/images/components/PipeLFrameSupport.png` |
| 103 | T形/倒T架 | [<img src="images/components/PipeTFrameSupport.png" width="120" alt="T形/倒T架">](images/components/PipeTFrameSupport.png) | `docs/images/components/PipeTFrameSupport.png` |
| 104 | 门形/倒门架 | [<img src="images/components/PipePortalSupport.png" width="120" alt="门形/倒门架">](images/components/PipePortalSupport.png) | `docs/images/components/PipePortalSupport.png` |
| 105 | 单杆吊架 | [<img src="images/components/PipeSingleRodHanger.png" width="120" alt="单杆吊架">](images/components/PipeSingleRodHanger.png) | `docs/images/components/PipeSingleRodHanger.png` |
| 106 | 双杆吊架 | [<img src="images/components/PipeDoubleRodHanger.png" width="120" alt="双杆吊架">](images/components/PipeDoubleRodHanger.png) | `docs/images/components/PipeDoubleRodHanger.png` |
| 107 | 耳轴支腿 | [<img src="images/components/PipeTrunnionSupport.png" width="120" alt="耳轴支腿">](images/components/PipeTrunnionSupport.png) | `docs/images/components/PipeTrunnionSupport.png` |
| 108 | 可调支架 | [<img src="images/components/PipeAdjustableSupport.png" width="120" alt="可调支架">](images/components/PipeAdjustableSupport.png) | `docs/images/components/PipeAdjustableSupport.png` |
| 109 | 可变弹簧 | [<img src="images/components/PipeSpringHanger.png" width="120" alt="可变弹簧">](images/components/PipeSpringHanger.png) | `docs/images/components/PipeSpringHanger.png` |
| 110 | 恒力弹簧 | [<img src="images/components/PipeConstantSpringHanger.png" width="120" alt="恒力弹簧">](images/components/PipeConstantSpringHanger.png) | `docs/images/components/PipeConstantSpringHanger.png` |
| 111 | 导向限位 | [<img src="images/components/PipeGuideStopSupport.png" width="120" alt="导向限位">](images/components/PipeGuideStopSupport.png) | `docs/images/components/PipeGuideStopSupport.png` |
| 112 | 固定管架 | [<img src="images/components/PipeAnchorFixedSupport.png" width="120" alt="固定管架">](images/components/PipeAnchorFixedSupport.png) | `docs/images/components/PipeAnchorFixedSupport.png` |
| 113 | PTFE滑托 | [<img src="images/components/PipeSlidingPtfeShoe.png" width="120" alt="PTFE滑托">](images/components/PipeSlidingPtfeShoe.png) | `docs/images/components/PipeSlidingPtfeShoe.png` |
| 114 | 保冷管托 | [<img src="images/components/PipeCryogenicInsulatedSupport.png" width="120" alt="保冷管托">](images/components/PipeCryogenicInsulatedSupport.png) | `docs/images/components/PipeCryogenicInsulatedSupport.png` |
| 115 | 立管管夹 | [<img src="images/components/PipeRiserClampSupport.png" width="120" alt="立管管夹">](images/components/PipeRiserClampSupport.png) | `docs/images/components/PipeRiserClampSupport.png` |
| 116 | 刚性拉撑 | [<img src="images/components/PipeSwayBraceSnubber.png" width="120" alt="刚性拉撑">](images/components/PipeSwayBraceSnubber.png) | `docs/images/components/PipeSwayBraceSnubber.png` |
| 117 | 单箱双室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridge.png" width="120" alt="单箱双室钢箱梁桥">](images/components/SteelBoxGirderBridge.png) | `docs/images/components/SteelBoxGirderBridge.png` |
| 118 | 系杆拱桥（钢管拱） | [<img src="images/components/SteelTiedArchBridge.png" width="120" alt="系杆拱桥（钢管拱）">](images/components/SteelTiedArchBridge.png) | `docs/images/components/SteelTiedArchBridge.png` |
| 119 | 钢桁梁桥 | [<img src="images/components/SteelTrussGirderBridge.png" width="120" alt="钢桁梁桥">](images/components/SteelTrussGirderBridge.png) | `docs/images/components/SteelTrussGirderBridge.png` |
| 120 | 单箱单室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeSingleCell.png" width="120" alt="单箱单室钢箱梁桥">](images/components/SteelBoxGirderBridgeSingleCell.png) | `docs/images/components/SteelBoxGirderBridgeSingleCell.png` |
| 121 | 单箱多室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeMultiCell.png" width="120" alt="单箱多室钢箱梁桥">](images/components/SteelBoxGirderBridgeMultiCell.png) | `docs/images/components/SteelBoxGirderBridgeMultiCell.png` |
| 122 | 扁平流线型钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeStreamlined.png" width="120" alt="扁平流线型钢箱梁桥">](images/components/SteelBoxGirderBridgeStreamlined.png) | `docs/images/components/SteelBoxGirderBridgeStreamlined.png` |

## Detailing Connection Images (32)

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
| 13 | 平齐端板刚接 | [<img src="images/connections/BeamColumnFlushEndPlate.png" width="120" alt="平齐端板刚接">](images/connections/BeamColumnFlushEndPlate.png) | `docs/images/connections/BeamColumnFlushEndPlate.png` |
| 14 | 翼缘盖板刚接 | [<img src="images/connections/BeamColumnFlangePlateMoment.png" width="120" alt="翼缘盖板刚接">](images/connections/BeamColumnFlangePlateMoment.png) | `docs/images/connections/BeamColumnFlangePlateMoment.png` |
| 15 | 狗骨式削弱节点 | [<img src="images/connections/BeamColumnRbsDogbone.png" width="120" alt="狗骨式削弱节点">](images/connections/BeamColumnRbsDogbone.png) | `docs/images/connections/BeamColumnRbsDogbone.png` |
| 16 | 铰接平板柱脚 | [<img src="images/connections/ColumnBasePinned.png" width="120" alt="铰接平板柱脚">](images/connections/ColumnBasePinned.png) | `docs/images/connections/ColumnBasePinned.png` |
| 17 | 外包式钢柱脚 | [<img src="images/connections/ColumnBaseEncased.png" width="120" alt="外包式钢柱脚">](images/connections/ColumnBaseEncased.png) | `docs/images/connections/ColumnBaseEncased.png` |
| 18 | 杯口式钢柱脚 | [<img src="images/connections/ColumnBaseSocket.png" width="120" alt="杯口式钢柱脚">](images/connections/ColumnBaseSocket.png) | `docs/images/connections/ColumnBaseSocket.png` |
| 19 | 抗剪键柱脚 | [<img src="images/connections/ColumnBaseShearKey.png" width="120" alt="抗剪键柱脚">](images/connections/ColumnBaseShearKey.png) | `docs/images/connections/ColumnBaseShearKey.png` |
| 20 | 钢梁端板拼接 | [<img src="images/connections/BeamSpliceEndPlate.png" width="120" alt="钢梁端板拼接">](images/connections/BeamSpliceEndPlate.png) | `docs/images/connections/BeamSpliceEndPlate.png` |
| 21 | 悬挑梁刚接 | [<img src="images/connections/BeamCantileverSplice.png" width="120" alt="悬挑梁刚接">](images/connections/BeamCantileverSplice.png) | `docs/images/connections/BeamCantileverSplice.png` |
| 22 | 支撑销轴连接 | [<img src="images/connections/BracePinConnection.png" width="120" alt="支撑销轴连接">](images/connections/BracePinConnection.png) | `docs/images/connections/BracePinConnection.png` |
| 23 | BRB支撑节点 | [<img src="images/connections/BraceBrbConnection.png" width="120" alt="BRB支撑节点">](images/connections/BraceBrbConnection.png) | `docs/images/connections/BraceBrbConnection.png` |
| 24 | 檩条搭接节点 | [<img src="images/connections/PurlinCzLapConnection.png" width="120" alt="檩条搭接节点">](images/connections/PurlinCzLapConnection.png) | `docs/images/connections/PurlinCzLapConnection.png` |
| 25 | 隅撑连接节点 | [<img src="images/connections/PurlinKneeBraceConnection.png" width="120" alt="隅撑连接节点">](images/connections/PurlinKneeBraceConnection.png) | `docs/images/connections/PurlinKneeBraceConnection.png` |
| 26 | 吊车制动板节点 | [<img src="images/connections/CraneBrakePlateConnection.png" width="120" alt="吊车制动板节点">](images/connections/CraneBrakePlateConnection.png) | `docs/images/connections/CraneBrakePlateConnection.png` |
| 27 | 轨道压板车挡 | [<img src="images/connections/CraneRailClampStop.png" width="120" alt="轨道压板车挡">](images/connections/CraneRailClampStop.png) | `docs/images/connections/CraneRailClampStop.png` |
| 28 | 管桁架Y/X相贯 | [<img src="images/connections/TubularYXJointWelded.png" width="120" alt="管桁架Y/X相贯">](images/connections/TubularYXJointWelded.png) | `docs/images/connections/TubularYXJointWelded.png` |
| 29 | 网架球节点 | [<img src="images/connections/SpaceGridSphereNode.png" width="120" alt="网架球节点">](images/connections/SpaceGridSphereNode.png) | `docs/images/connections/SpaceGridSphereNode.png` |
| 30 | 圆管法兰螺栓 | [<img src="images/connections/PipeFlangeBolted.png" width="120" alt="圆管法兰螺栓">](images/connections/PipeFlangeBolted.png) | `docs/images/connections/PipeFlangeBolted.png` |
| 31 | 腹板加劲肋深化 | [<img src="images/connections/WebStiffenerRibDetail.png" width="120" alt="腹板加劲肋深化">](images/connections/WebStiffenerRibDetail.png) | `docs/images/connections/WebStiffenerRibDetail.png` |
| 32 | 预埋件锚栓节点 | [<img src="images/connections/EmbeddedAnchorPlate.png" width="120" alt="预埋件锚栓节点">](images/connections/EmbeddedAnchorPlate.png) | `docs/images/connections/EmbeddedAnchorPlate.png` |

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

