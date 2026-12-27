# SteelStructureSuite 扩展 DSL 模型库目录

> 更新时间：2026-12-27　总数：**29** 份　分类：**7** 类　说明：每份均为通过严格工程门禁校验、可一键放置建模的 SteelStructureDSL v1.0 构件/组合。

## 使用方式

- Ribbon：`参数化钢结构 → 库与管理 → 扩展模型库`（或命令 `SS_DSL_LIBRARY`）打开模型库卡片窗口，可按分类/来源/关键字检索并放置（散件/编组）或预检。
- 用户扩展：将 `.dsl.json` 与同名 `Thumbnails/<文件名>.png` 放入 `%LocalAppData%\SteelStructureSuite\DslLibrary\<分类>\` 即可被模型库识别。
- 命令行/脚本：`SS_DSL_APPLY` 选择 DSL 建模；`SS_DSL_DRYRUN` 预检；`DslCli validate` 校验。
- 本目录由 `Library/Dsl/` 的 metadata 自动生成；缩略图位于 `SteelStructureSuite/Library/Dsl/Thumbnails/`。


## 01_厂房与刚架（3 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 柱面网壳屋盖+四柱排架+纵向托梁（真实弧面网壳） | `barrel-vault-truss-hall-bay.dsl.json` | 复杂 | 成套组合 | LinearSteelMember, SpaceBarrelVaultTruss, SteelColumn | 18620 × 12620 × 15071 | 依据 JGJ 7-2010《空间网格结构技术规程》与 GB 50017-2017：18m 跨×12m 纵长标准大跨工业库房/体育馆屋盖单元，采用真实圆柱弧面 SpaceBarrelVaultTruss 柱面网壳（拱高 3.0m），支承于四角 HW400 钢柱与双侧纵向托梁上。 | 柱面网壳, 真实圆弧, 大跨屋盖, JGJ7, 排架 |
| 2 | 12m×9m钢夹层框架+组合楼板钢梁+钢筋桁架楼承板+直跑钢梯与护栏 | `mezzanine-composite-frame-with-rebar-deck-and-stair.dsl.json` | 复杂 | 成套组合 | CompositeFloorBeam, HandrailGuardrail, MezzanineCompositeFrame, StraightStair, BeamColumnWeldedBoltedMoment, BeamToBeamShearPlate | 17265 × 9440 × 5324 | 依据 GB 50017-2017、22G522-1 与 GB 4053.2-2009：12.0m×9.0m、层高 4.2m 工业钢夹层框架，集成组合楼板钢梁、150mm 高钢筋桁架楼承板单元、直跑上下钢梯、临边护栏及栓焊刚接与剪力板节点。 | 钢夹层框架, 组合楼板梁, 钢筋桁架楼承板, 直跑钢梯, 栓焊刚接, 22G522-1 |
| 3 | 24m轻钢厂房成套+墙梁+纵向系杆+隅撑+檩条拉条+搭接与隅撑节点 | `portal-hall-with-wall-girts-knee-braces-and-sag-rods.dsl.json` | 复杂 | 成套组合 | KneeBraceStrut, LongitudinalTieStrut, PortalHallAssembly, SagRodBracing, WallGirtBeam, PurlinCzLapConnection, PurlinKneeBraceConnection |  | 依据 GB 51022-2015 与 GB 50017-2017：24.0m 跨、长 18.0m、檐高 7.8m 轻钢厂房成套，完整集成冷弯薄壁墙梁、纵向系杆、刚架隅撑与檩条拉条，并配檩条搭接及隅撑连接深化节点。 | 轻钢厂房成套, 墙梁, 纵向系杆, 隅撑, 檩条拉条, GB51022 |

## 02_平台梯道与栏杆（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 跨线过桥梯+桥面格栅排板+双侧安全栏杆 | `crossover-stair-bridge-with-grating.dsl.json` | 中等 | 成套组合 | CrossoverStairBridge, GratingPlateLayout, HandrailGuardrail | 4391 × 1450 × 6443 | 依据 GB 4053.2-2009 / 15J401：用于跨越厂区低位管带或输送线的 1.8m 净高跨线过桥梯（含 1.05m 栏杆总高 2.85m，总长 4.2m），顶部桥面配 G325 钢格栅排板及双侧 1050mm 安全护栏，标高严格自洽。 | 过桥梯, 钢格栅, 安全栏杆, 跨线通道, 梯道 |
| 2 | 双跑平行折返楼梯间（含过渡花纹板） | `double-flight-stair-enclosed-well.dsl.json` | 中等 | 成套组合 | StairAssembly, SteelPlate | 2600 × 5390 × 5575 | 4.5m 高差 U 形双跑平行折返钢楼梯（DoubleFlightParallel）搭配底部与顶部进出口花纹钢过渡踏板。 | 双跑楼梯, 折返梯, 花纹板, 梯道 |
| 3 | 8m×4m高位检修钢平台+带中间休息平台钢梯+屋面检修梯+防滑花纹板 | `high-bay-maintenance-mezzanine-with-mid-landing-stair-and-rail.dsl.json` | 中等 | 成套组合 | HandrailGuardrail, PlatformAssembly, RoofAccessLadder, SteelPlate, StraightStair | 16325 × 11490 × 9727 | 依据 GB 4053.2-2009、GB 4053.3-2009 与 GB 50017-2017：8.0m×4.0m、高 5.4m 钢平台成套，配带中间休息平台的单跑钢梯、上屋面检修直梯、防滑花纹钢板通道及双侧防护栏杆。 | 钢平台成套, 中间休息平台梯, 屋面检修梯, 花纹钢板, 安全护栏, GB4053 |
| 4 | 无中柱钢板螺旋梯+环形检修平台+圆形防护栏杆 | `slab-spiral-stair-and-circular-observation-platform.dsl.json` | 中等 | 成套组合 | SlabSpiralStair, TankRoofHandrail, TowerCircularPlatform | 10863 × 10863 × 7029 | 依据 15J401、GB 4053.2/3-2009 与 HG/T 21574-2018：Ø2.4m×4.8m 无中柱真实板式钢螺旋梯，顶标高 4.8m 无缝衔接 Ø3.6m 真实环形平台与圆形防护栏杆，全程真弧真螺旋。 | 板式螺旋梯, 环形平台, 圆形栏杆, 真实圆弧, 15J401, GB4053 |

## 03_管廊与支吊架（3 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 双层管廊+PTFE滑托阵列+检修直梯 | `dual-tier-rack-with-access-and-shoes.dsl.json` | 复杂 | 成套组合 | PipeRackAssembly, PipeSlidingPtfeShoe, SafetyCagedLadder | 12874 × 3570 × 6516 | 12m 长 3 跨双层工艺管廊区段（含底层净空与端跨 X 撑），顶部横梁配 4 组 PTFE 滑动管托与侧端检修直梯。 | 管廊, 滑动管托, PTFE, 直梯 |
| 2 | 5m×15m低温管廊栈桥+双DN250保冷管托+导向支座+直跑钢梯与护栏 | `lng-cryogenic-pipe-trestle-with-insulated-shoes-and-access-stair.dsl.json` | 复杂 | 成套组合 | HandrailGuardrail, PipeCryogenicInsulatedSupport, PipeGuideStopSupport, PipeRackAssembly, StraightStair |  | 依据 SH/T 3073-2016、SH/T 3055-2017 与 GB 4053.2-2009：5.0m×15.0m×4.8m LNG 低温管线栈桥成套，布置 2 组 DN250 真实弧形保冷管托（D=273≤300、t=14）、导向限位支座、直跑检修梯及栏杆。 | LNG管廊栈桥, 低温保冷管托, 导向支座, 直跑钢梯, 真实圆弧, SH/T3073 |
| 3 | 18m跨钢结构管桥桁架+四柱支墩+双杆吊架+滑动管托+防晃拉撑 | `overhead-pipe-bridge-truss-with-double-rod-hangers-and-walkway.dsl.json` | 复杂 | 成套组合 | HandrailGuardrail, PipeBridgeTruss, PipeDoubleRodHanger, PipeShoeSupport, PipeSwayBraceSnubber, SteelColumn, SteelBearingPlateSupport | 18540 × 4250 × 9666 | 依据 SH/T 3055-2017、25S402 与 GB 50017-2017：18.0m 跨、高 2.4m 跨路管桥桁架，由 4 根 6.0m 高钢柱支承，桥内配 2 组双杆吊架、2 组滑动管托与刚性防晃拉撑，桥顶设防护栏杆及钢支座节点。 | 跨路管桥桁架, 双杆吊架, 滑动管托, 防晃拉撑, 钢支座节点, SH/T3055 |

## 04_石化化工与容器（7 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 8m×8m×20m空分冷箱钢框架+顶面护栏+护笼直梯 | `air-separation-cold-box-steel-frame.dsl.json` | 复杂 | 成套组合 | ColdBoxSteelFrame, HandrailGuardrail, SafetyCagedLadder | 8350 × 9285 × 21157 | 依据 HG/T 20679-2014、GB 50017-2017 与 GB 4053.1-2009：8.0m×8.0m×20.0m 四层空分冷箱承重钢框架（HW350 主柱配 HN400 围护梁），顶面四周设 1.1m 检修栏杆，侧壁配 20.0m 护笼直梯通达塔顶。 | 空分冷箱, 化工钢架, 护笼直梯, 检修栏杆, HG/T20679, GB50017 |
| 2 | 6.0m×3.6m双鹤位装卸栈台+端头直跑斜梯+操作层护栏 | `chemical-tank-truck-loading-rack.dsl.json` | 中等 | 成套组合 | HandrailGuardrail, LoadingRackPlatform, StraightStair | 9452 × 9165 × 6937 | 依据 SH/T 3007-2014、GB 4053.2-2009 与 GB 4053.3-2009：双鹤位汽车装卸栈台（长 6.0m、操作台宽 3.6m、棚顶高 6.2m），端头衔接 3.2m 登高直跑钢斜梯，操作层边缘通长配置 1.1m 安全栏杆。 | 装卸栈台, 鹤管平台, 直跑斜梯, 安全护栏, SH/T3007, GB4053 |
| 3 | Ø3.6m×22m精馏塔裙座+三层环形检修平台+塔顶环形护栏+全高护笼梯 | `distillation-column-skirt-with-triple-circular-platforms-and-caged-ladder.dsl.json` | 复杂 | 成套组合 | SafetyCagedLadder, TankRoofHandrail, TowerCircularPlatform, VerticalVesselSkirt |  | 依据 NB/T 47041-2014、SH/T 3070-2016 与 GB 4053.1-2009：Ø3.6m、高 22.0m、壁厚 20mm 立式精馏塔裙座，于 8.0m/15.0m/21.0m 同心布置三层真实环形平台，配塔顶环形护栏与紧贴塔壁护笼直梯。 | 精馏塔裙座, 三层环形平台, 塔顶护栏, 护笼直梯, 真实圆弧, NB/T47041 |
| 4 | 换热器抽芯架+鹤管装卸栈台+铺板栏杆与护笼直梯 | `heat-exchanger-rack-and-loading-platform.dsl.json` | 复杂 | 成套组合 | GratingPlateLayout, HandrailGuardrail, HeatExchangerRackFrame, LoadingRackPlatform, SafetyCagedLadder | 15250 × 12440 × 9550 | 依据 SH/T 3070-2016 / SH/T 3007-2014 / GB 4053.1-2009：石化装置区换热器抽芯框架（6m×12m×8.4m）与居中对齐布置的汽车/火车鹤管装卸栈台（6.0m×3.6m×5.6m），在 2.8m 操作层补齐钢格栅铺板、周边安全护栏（留梯口）及直达平台面的护笼检修直梯。 | 换热器抽芯架, 装卸栈台, 鹤管平台, 护笼直梯, 石化装置 |
| 5 | 28m高火炬支撑塔架+Ø1.4m火炬圆筒+环形监测平台+爬梯 | `petrochemical-flare-guyed-tower-stack.dsl.json` | 复杂 | 成套组合 | FlareStackGuyedTower, SafetyCagedLadder, SteelChimneyStack, TowerCircularPlatform | 13263 × 13263 × 29623 | 依据 SH/T 3070-2016、GB 50051-2021 与 HG/T 21574-2018：4.0m×4.0m×28.0m 五节火炬支撑塔架内置 Ø1400×18mm 钢制火炬圆筒，18.0m 标高设 Ø4.4m 环形巡检平台并沿塔壁配置护笼直梯。 | 火炬塔架, 钢制烟囱, 环形平台, 石化设备, SH/T3070, GB50051 |
| 6 | 12m高反应器设备框架+立式容器裙座+环形检修平台+单轨葫芦吊梁 | `reactor-equipment-frame-with-vertical-vessel-and-monorail.dsl.json` | 复杂 | 成套组合 | EquipmentFrameAssembly, MonorailHoistBeam, StraightStair, TowerCircularPlatform, VerticalVesselSkirt | 16559 × 15668 × 13079 | 依据 SH/T 3070-2016、NB/T 47041-2014 与 GB 50017-2017：8.0m×8.0m×12.0m 多层设备钢框架，内置 Ø3.2m 立式反应器裙座、8.0m 环形操作平台、顶层单轨检修吊梁及全高直跑钢梯。 | 设备钢框架, 立式反应器裙座, 环形平台, 单轨吊梁, 真实圆弧, SH/T3070 |
| 7 | 立式塔器裙座+双层环形平台+盘梯 | `vertical-tank-skirt-and-spiral-access.dsl.json` | 复杂 | 成套组合 | SpiralStair, TowerCircularPlatform, VerticalVesselSkirt | 4263 × 4263 × 9647 | 立式塔器基础钢裙座上方叠加两层同心环形检修平台（+4.5m / +8.5m），侧挂连续螺旋盘梯至顶层。 | 塔器, 裙座, 环形平台, 螺旋盘梯, 化工 |

## 05_电力与变电站（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 18m跨×18m高直接空冷岛ACC钢平台+检修护栏+护笼直梯 | `direct-air-cooling-acc-steel-platform.dsl.json` | 复杂 | 成套组合 | DirectAirCoolingPlatform, HandrailGuardrail, SafetyCagedLadder | 18600 × 5410 × 22114 | 依据 DL/T 5094-2012、GB 50017-2017 与 GB 4053.1-2009：直接空冷岛（ACC）A 型钢平台单元，跨度 18.0m、平台标高 18.0m、长 12.0m（2 列单元），采用 BOX600 主柱与 HN700 主梁，配临空安全护栏与登高护笼直梯。 | 直接空冷岛, ACC平台, 火电钢结构, 护笼直梯, DL/T5094, GB50017 |
| 2 | 500kV双端柱GZ-1+人字中柱GZ-2+双跨格构横梁GL-1+梁上走道与爬梯 | `substation-500kv-assembled-gantry-end-mid-columns-and-beam.dsl.json` | 复杂 | 成套组合 | GantryBeamWalkway500kV, GantryEndColumn500kV, GantryLatticeBeam500kV, GantryMidColumn500kV, SafetyCagedLadder | 27076 × 3649 × 12312 | 依据 DL/T 5457-2012、DL/T 5218-2012 与 GB 4053.1-2009：由 2 根三肢钢管端柱（GZ-1）、1 根双肢人字中柱（GZ-2）与 2 跨 12.0m 三角形格构横梁（GL-1）拼装的 500kV 双间隔构架，配套梁上检修走道及防坠落爬梯（GT）。 | 500kV构架, 三肢钢管端柱, 人字中柱, 格构横梁, 构架爬梯, DL/T5457 |
| 3 | 500kV 多跨联合构架+梁上走道+变径避雷针+构架爬梯 | `substation-500kv-gantry-and-lightning-rod.dsl.json` | 复杂 | 成套组合 | GantryBeamWalkway500kV, GantryGroundWirePost500kV, SafetyCagedLadder, SubstationGantry500kV | 28473 × 4922 × 26097 | 500kV 屋外配电装置 2 跨 10m 联合构架成套单元，含 6.5m 标高梁上格栅检修走道、柱顶 3.2m 避雷线柱及防坠落爬梯。 | 500kV构架, 变径避雷针, 梁上走道, 构架爬梯, 变电站 |
| 4 | 500kV双回路直线钢管塔+中段环形检修平台+防坠护笼直梯 | `transmission-line-tubular-tower-500kv-and-caged-ladder.dsl.json` | 复杂 | 成套组合 | SafetyCagedLadder, TowerCircularPlatform, TubularTransmissionTower500kV | 12663 × 12663 × 18256 | 依据 DL/T 5154-2012、GB 50545-2010 与 GB 4053.1-2009：36.0m 高、底宽 6.0m 的 500kV 双回路直线钢管输电塔，15.0m 塔身处同心配套真实环形检修平台与防坠护笼直梯。 | 500kV钢管塔, 输电线路, 环形平台, 护笼直梯, 真实圆弧, DL/T5154 |

## 06_新能源与环保市政（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | Ø14m沼气发酵钢罐+球面网壳顶盖+环形护栏+护笼直梯 | `biogas-digester-spherical-dome-cover.dsl.json` | 复杂 | 成套组合 | SafetyCagedLadder, SphericalDomeShell, StorageTankShell, TankRoofHandrail | 14160 × 14790 × 10975 | 依据 JGJ 7-2010、GB 50341-2014 与 GB 4053.1-2009：直径 14.0m、高 8.0m 钢制沼气厌氧发酵罐（壁厚 14mm），顶部坐落跨径 14.0m、矢高 2.8m 单层球面网壳顶盖，沿罐顶圈梁设环形安全栏杆与罐壁护笼直梯。 | 球面网壳, 沼气发酵罐, 环保设施, 环形护栏, JGJ7, GB50341 |
| 2 | 36m跨钢管系杆拱人行桥+两端门式钢桥墩与钢盖梁 | `municipal-tied-arch-pedestrian-bridge-and-pier.dsl.json` | 复杂 | 成套组合 | SteelBridgePierCapBeam, SteelTiedArchBridge | 37020 × 6570 × 14650 | 依据 JTG D64-2015、CJJ 69-95 与 GB 50017-2017：主跨 36.0m、桥宽 5.0m、拱高 7.2m 真实圆弧钢管系杆拱人行桥，桥面标高 5.5m，两端由门式钢桥墩与钢盖梁稳固支承。 | 系杆拱桥, 钢桥墩, 市政人行桥, 真实圆弧, JTG D64, CJJ69 |
| 3 | 锥形排泥斗+四角支承架+检修栏杆 | `sludge-hopper-with-steel-support-frame.dsl.json` | 中等 | 成套组合 | HandrailGuardrail, LinearSteelMember, SteelColumn, SteelPlate | 3040 × 3040 × 3671 | 水处理/环保常用 2.4m×2.4m 上口排泥锥斗壳体，配四角型钢立柱、顶部围梁及单侧安全护栏。 | 泥斗, 锥斗, 环保, 水处理, 支承架 |
| 4 | 36m跨钢桁梁桥+双侧钢桥墩盖梁+桥面双侧护栏+支座与U肋切口节点 | `steel-truss-bridge-span-with-pier-cap-and-orthotropic-detail.dsl.json` | 复杂 | 成套组合 | HandrailGuardrail, SteelBridgePierCapBeam, SteelTrussGirderBridge, OrthotropicDeckURibDiaphragmCutout, SteelBearingPlateSupport | 37020 × 11590 × 14350 | 依据 JTG D64-2015、JTG D60-2015 与 GB 50017-2017：36.0m 跨、宽 10.0m、桁高 5.4m 钢桁梁桥，两端落于 8.0m 高钢桥墩盖梁，配桥面双侧栏杆、钢支座及正交异性桥面板 U 肋过横隔板切口节点。 | 钢桁梁桥, 钢桥墩盖梁, 正交异性桥面板, U肋切口, 钢支座, JTGD64 |

## 07_常用单体与拼装件（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | Ø10m钢制发酵罐+球形网壳顶盖+螺旋盘梯+罐顶环形平台与护栏 | `biogas-dome-digester-tank-with-spiral-stair-and-walkway.dsl.json` | 复杂 | 成套组合 | SphericalDomeShell, SpiralStair, StorageTankShell, TankRoofHandrail, TowerCircularPlatform |  | 依据 GB 50341-2014、JGJ 7-2010 与 GB 4053.2-2009：Ø10.0m×9.6m 立式钢制厌氧发酵罐，顶部覆盖真实球形网壳顶盖 SphericalDomeShell，外侧配 9.6m 螺旋盘梯、罐顶环形检修平台及环形安全护栏。 | 发酵钢罐, 球形网壳顶盖, 螺旋盘梯, 罐顶环形护栏, 真实圆弧, GB50341 |
| 2 | 20m输料栈桥桁架+转运站钢框架+Ø6m钢筒仓+仓顶环形护栏与护笼梯 | `bulk-port-conveyor-gallery-with-silo-hopper-and-transfer-house.dsl.json` | 复杂 | 成套组合 | BulkTransferStationFrame, ConveyorGalleryTruss, SafetyCagedLadder, SteelSiloHopper, TankRoofHandrail |  | 依据 GB 50077-2017、GB 50017-2017 与 GB 4053.1-2009：20.0m 跨皮带输送栈桥通廊衔接 7.2m×7.2m×12.0m 散料转运站框架及 Ø6.0m 钢筒仓，配仓顶环形护栏与 12.0m 护笼直梯。 | 输料栈桥通廊, 散料转运站, 钢筒仓, 仓顶环形护栏, 真实圆弧, GB50077 |
| 3 | 2圈真实螺旋滑槽骨架+四柱支承架+顶层环形平台+环形护栏与护笼直梯 | `helical-chute-and-service-platform-assembly.dsl.json` | 复杂 | 成套组合 | SafetyCagedLadder, SpiralSteelMember, SteelColumn, TankRoofHandrail, TowerCircularPlatform | 13863 × 13863 × 8721 | 依据 GB 50017-2017、GB 4053.1-2009 与 GB 4053.3-2009：Ø3.0m、高 6.4m 真实 2 圈螺旋滑槽钢骨架 SpiralSteelMember，由 4 根 H 型钢柱环布支承，顶层设环形操作平台、罐顶环形护栏及 6.4m 护笼直梯。 | 螺旋滑槽, 真实螺旋构件, 环形检修平台, 护笼直梯, 环形护栏, GB50017 |
| 4 | Ø6.0m立式钢筒仓+四柱支腿+仓顶环形护栏+护笼爬梯 | `industrial-steel-silo-hopper-unit.dsl.json` | 复杂 | 成套组合 | SafetyCagedLadder, SteelColumn, SteelSiloHopper, TankRoofHandrail | 6873 × 7146 × 18101 | 依据 GB 50077-2017、GB 50017-2017 与 GB 4053.1-2009：直径 6.0m、仓体高 9.0m（壁厚 12mm）工业散料钢筒仓，下部由 4 根 3.6m 高 HW250 钢柱环布支承，仓顶设环形防护栏杆并配 12.6m 护笼直梯。 | 钢筒仓, 散料仓, 环形护栏, 护笼直梯, GB50077, 工业单体 |

---

> 说明：当前仅保留经逐张外形复核确认为多构件成套、装配连接自洽的模型；单构件/单节点/柱脚/与内置参数化重复/装配错位的条目均已移出（保存在 `.tmp/quarantine_*` 可恢复），后续按逐份实测方式补充。