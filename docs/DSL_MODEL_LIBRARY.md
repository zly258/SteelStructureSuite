# SteelStructureSuite 扩展 DSL 模型库目录

> 更新时间：2026-12-27　总数：**44** 份　分类：**8** 类　说明：每份均为通过严格工程门禁校验、可一键放置建模的 SteelStructureDSL v1.0 构件/组合。

## 使用方式

- Ribbon：`参数化钢结构 → 库与管理 → 扩展模型库`（或命令 `SS_DSL_LIBRARY`）打开模型库卡片窗口，可按分类/来源/关键字检索并放置（散件/编组）或预检。
- 用户扩展：将 `.dsl.json` 与同名 `Thumbnails/<文件名>.png` 放入 `%LocalAppData%\SteelStructureSuite\DslLibrary\<分类>\` 即可被模型库识别。
- 命令行/脚本：`SS_DSL_APPLY` 选择 DSL 建模；`SS_DSL_DRYRUN` 预检；`DslCli validate` 校验。
- 本目录由 `Library/Dsl/` 的 metadata 自动生成；缩略图位于 `SteelStructureSuite/Library/Dsl/Thumbnails/`。


## 01_厂房与刚架（8 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 柱面网壳屋盖+四柱排架+纵向托梁（真实弧面网壳） | `barrel-vault-truss-hall-bay.dsl.json` | 复杂 | Gemini 2轮 | LinearSteelMember, SpaceBarrelVaultTruss, SteelColumn | 18620 × 12620 × 15071 | 依据 JGJ 7-2010《空间网格结构技术规程》与 GB 50017-2017：18m 跨×12m 纵长标准大跨工业库房/体育馆屋盖单元，采用真实圆柱弧面 SpaceBarrelVaultTruss 柱面网壳（拱高 3.0m），支承于四角 HW400 钢柱与双侧纵向托梁上。 | 柱面网壳, 真实圆弧, 大跨屋盖, JGJ7, 排架 |
| 2 | BRB 抗震排架+桁架式吊车梁+屋面天窗架 | `brb-seismic-frame-with-crane-truss.dsl.json` | 复杂 | Gemini 1轮 | BucklingRestrainedBraceFrame, CraneTrussGirderBrake, CrossBracingFrame, RoofSkylightFrame | 18325 × 9969 × 9128 | 依据 JGJ 99-2015 / 05G514 / 05G512 / 19G518：9m 跨 2 开间（9.0m，3 榀完整 BRB 抗震排架位于 Y=0/4500/9000）重型工业厂房单元，配双侧跨内纵向桁架式吊车梁与制动桁架、纵向柱间支撑及屋面纵向钢天窗架，全构件无悬挑无穿插。 | BRB框架, 桁架吊车梁, 柱间支撑, 钢天窗架, 抗震厂房 |
| 3 | K形偏心支撑抗震钢框架+12m抽柱钢托架+耗能梁段节点 | `eccentric-braced-frame-with-transfer-truss.dsl.json` | 复杂 | Gemini 3轮 | EccentricBracedFrame, SteelColumn, SteelTransferGirderTruss, EccentricBraceLinkStiffener | 18460 × 570 × 6915 | 依据 GB 50011-2010(2016年版)、GB 50017-2017 与 05G513：6.0m×4.8m 偏心支撑抗震钢框架邻接 12.0m 跨抽柱钢托架，并在耗能梁段配置专用加劲肋节点，适用大空间工业厂房。 | 偏心支撑, 耗能梁段, 抽柱托架, 抗震框架, GB50011, 05G513 |
| 4 | 12m跨伸臂桁架+周边腰桁架+底部转换桁架+双箱形柱+BRB与变截面拼接 | `high-rise-outrigger-belt-and-transfer-truss-core-bay.dsl.json` | 复杂 | Gemini 6轮 | BeltTruss, OutriggerTruss, SteelColumn, TransferTruss, BraceBrbConnection, ColumnSectionTransitionSplice |  | 依据 JGJ 99-2015 与 GB 50017-2017：12.0m 跨、桁高 4.2m 高层钢结构加强层单元，集成伸臂桁架、腰桁架、转换桁架与双根 BOX500 钢柱，配套 BRB 支撑节点及柱截面转换拼接节点。 | 伸臂桁架, 腰桁架, 转换桁架, 高层加强层, 柱截面转换, JGJ99 |
| 5 | 12m×9m钢夹层框架+组合楼板钢梁+钢筋桁架楼承板+直跑钢梯与护栏 | `mezzanine-composite-frame-with-rebar-deck-and-stair.dsl.json` | 复杂 | Gemini 5轮 | CompositeFloorBeam, HandrailGuardrail, MezzanineCompositeFrame, StraightStair, BeamColumnWeldedBoltedMoment, BeamToBeamShearPlate | 17265 × 9440 × 5324 | 依据 GB 50017-2017、22G522-1 与 GB 4053.2-2009：12.0m×9.0m、层高 4.2m 工业钢夹层框架，集成组合楼板钢梁、150mm 高钢筋桁架楼承板单元、直跑上下钢梯、临边护栏及栓焊刚接与剪力板节点。 | 钢夹层框架, 组合楼板梁, 钢筋桁架楼承板, 直跑钢梯, 栓焊刚接, 22G522-1 |
| 6 | 门式刚架标准柱网单元（含轴网与吊车梁） | `portal-frame-bay-with-crane-corbels.dsl.json` | 复杂 | 首批 | LinearSteelMember, PortalFrame, ColumnBasePlate | 14800 × 8800 × 7087 | 标准 12m×6m 单跨双榀门式刚架单元：自带二维轴网、2 榀门架、2 根纵向系杆、2 根吊车梁及 2 个柱脚深化节点。 | 门式刚架, 轴网, 吊车梁, 节点, 厂房 |
| 7 | 24m轻钢厂房成套+墙梁+纵向系杆+隅撑+檩条拉条+搭接与隅撑节点 | `portal-hall-with-wall-girts-knee-braces-and-sag-rods.dsl.json` | 复杂 | Gemini 6轮 | KneeBraceStrut, LongitudinalTieStrut, PortalHallAssembly, SagRodBracing, WallGirtBeam, PurlinCzLapConnection, PurlinKneeBraceConnection |  | 依据 GB 51022-2015 与 GB 50017-2017：24.0m 跨、长 18.0m、檐高 7.8m 轻钢厂房成套，完整集成冷弯薄壁墙梁、纵向系杆、刚架隅撑与檩条拉条，并配檩条搭接及隅撑连接深化节点。 | 轻钢厂房成套, 墙梁, 纵向系杆, 隅撑, 檩条拉条, GB51022 |
| 8 | 15m跨单坡门式刚架+冷弯檩条+钢天沟+柱间支撑单元 | `single-slope-portal-warehouse-bay.dsl.json` | 复杂 | Gemini 4轮 | CrossBracingFrame, PurlinGirtSystem, RoofSteelGutter, SingleSlopePortalFrame, BeamColumnFlushEndPlate | 14490 × 12490 × 8068 | 依据 GB 51022-2015 与 GB 50017-2017：15.0m 跨单坡门式刚架（长 18.0m、3 柱距、低檐高 6.8m、坡高差 1.2m），配套屋面冷弯檩条拉条、低檐钢天沟、柱间交叉支撑及平齐端板刚接节点。 | 单坡门式刚架, 轻钢仓储, 钢天沟, 冷弯檩条, 平齐端板, GB51022 |

## 02_平台梯道与栏杆（6 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 双层Ø5.6m环形平台+钢板螺旋梯+四柱支承架+环形护栏与护笼直梯 | `boiler-house-circular-gallery-with-slab-spiral-stair-and-caged-ladder.dsl.json` | 复杂 | Gemini 6轮 | SafetyCagedLadder, SlabSpiralStair, SteelColumn, TankRoofHandrail, TowerCircularPlatform |  | 依据 GB 4053.1-2009、GB 4053.2-2009 与 GB 50017-2017：由 4 根 9.0m 高 H 型钢柱支承的双层 Ø5.6m 真实环形操作平台（标高 4.5m/9.0m），配套钢板螺旋梯、罐顶环形护栏及应急护笼直梯。 | 环形操作平台, 钢板螺旋梯, 环形护栏, 护笼直梯, 真实圆弧, GB4053 |
| 2 | 6.0m高中心柱螺旋钢梯+螺旋外扶手+顶部环形巡检平台 | `circular-spiral-stair-tower-with-landing.dsl.json` | 复杂 | Gemini 4轮 | SpiralStair, SpiralSteelMember, TankRoofHandrail, TowerCircularPlatform | 10263 × 10263 × 8278 | 依据 15J401、GB 4053.2-2009 与 SH/T 3070-2016：外径 2.6m、高 6.0m 中心钢管柱螺旋盘梯（30 踏步），外缘配套 2 圈连续螺旋型钢扶手梁，顶部衔接直径 3.4m 圆形检修平台与 1.1m 高环形安全栏杆。 | 螺旋钢梯, 螺旋型钢, 环形平台, 环形栏杆, 15J401, GB4053 |
| 3 | 跨线过桥梯+桥面格栅排板+双侧安全栏杆 | `crossover-stair-bridge-with-grating.dsl.json` | 中等 | Gemini 1轮 | CrossoverStairBridge, GratingPlateLayout, HandrailGuardrail | 4391 × 1450 × 6443 | 依据 GB 4053.2-2009 / 15J401：用于跨越厂区低位管带或输送线的 1.8m 净高跨线过桥梯（含 1.05m 栏杆总高 2.85m，总长 4.2m），顶部桥面配 G325 钢格栅排板及双侧 1050mm 安全护栏，标高严格自洽。 | 过桥梯, 钢格栅, 安全栏杆, 跨线通道, 梯道 |
| 4 | 双跑平行折返楼梯间（含过渡花纹板） | `double-flight-stair-enclosed-well.dsl.json` | 中等 | 首批 | StairAssembly, SteelPlate | 2600 × 5390 × 5575 | 4.5m 高差 U 形双跑平行折返钢楼梯（DoubleFlightParallel）搭配底部与顶部进出口花纹钢过渡踏板。 | 双跑楼梯, 折返梯, 花纹板, 梯道 |
| 5 | 8m×4m高位检修钢平台+带中间休息平台钢梯+屋面检修梯+防滑花纹板 | `high-bay-maintenance-mezzanine-with-mid-landing-stair-and-rail.dsl.json` | 中等 | Gemini 5轮 | HandrailGuardrail, PlatformAssembly, RoofAccessLadder, SteelPlate, StraightStair | 16325 × 11490 × 9727 | 依据 GB 4053.2-2009、GB 4053.3-2009 与 GB 50017-2017：8.0m×4.0m、高 5.4m 钢平台成套，配带中间休息平台的单跑钢梯、上屋面检修直梯、防滑花纹钢板通道及双侧防护栏杆。 | 钢平台成套, 中间休息平台梯, 屋面检修梯, 花纹钢板, 安全护栏, GB4053 |
| 6 | 无中柱钢板螺旋梯+环形检修平台+圆形防护栏杆 | `slab-spiral-stair-and-circular-observation-platform.dsl.json` | 中等 | Gemini 3轮 | SlabSpiralStair, TankRoofHandrail, TowerCircularPlatform | 10863 × 10863 × 7029 | 依据 15J401、GB 4053.2/3-2009 与 HG/T 21574-2018：Ø2.4m×4.8m 无中柱真实板式钢螺旋梯，顶标高 4.8m 无缝衔接 Ø3.6m 真实环形平台与圆形防护栏杆，全程真弧真螺旋。 | 板式螺旋梯, 环形平台, 圆形栏杆, 真实圆弧, 15J401, GB4053 |

## 03_管廊与支吊架（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 双层管廊+PTFE滑托阵列+检修直梯 | `dual-tier-rack-with-access-and-shoes.dsl.json` | 复杂 | 首批 | PipeRackAssembly, PipeSlidingPtfeShoe, SafetyCagedLadder | 12874 × 3570 × 6516 | 12m 长 3 跨双层工艺管廊区段（含底层净空与端跨 X 撑），顶部横梁配 4 组 PTFE 滑动管托与侧端检修直梯。 | 管廊, 滑动管托, PTFE, 直梯 |
| 2 | 5m×15m低温管廊栈桥+双DN250保冷管托+导向支座+直跑钢梯与护栏 | `lng-cryogenic-pipe-trestle-with-insulated-shoes-and-access-stair.dsl.json` | 复杂 | Gemini 6轮 | HandrailGuardrail, PipeCryogenicInsulatedSupport, PipeGuideStopSupport, PipeRackAssembly, StraightStair |  | 依据 SH/T 3073-2016、SH/T 3055-2017 与 GB 4053.2-2009：5.0m×15.0m×4.8m LNG 低温管线栈桥成套，布置 2 组 DN250 真实弧形保冷管托（D=273≤300、t=14）、导向限位支座、直跑检修梯及栏杆。 | LNG管廊栈桥, 低温保冷管托, 导向支座, 直跑钢梯, 真实圆弧, SH/T3073 |
| 3 | 6m×18m三层主干管廊+双可变弹簧吊架+双导向限位+固定座+护笼爬梯 | `multi-tier-main-pipe-rack-with-spring-and-guide-supports.dsl.json` | 复杂 | Gemini 6轮 | MultiTierPipeRack, PipeAnchorFixedSupport, PipeGuideStopSupport, PipeSpringHanger, SafetyCagedLadder |  | 依据 SH/T 3055-2017、GB/T 17116.1-2018 与 HG/T 21629-2021：6.0m 跨、长 18.0m、总高 8.4m 三层主干管廊，集成 2 组可变弹簧吊架、2 组导向限位管托、中央固定支座及检修护笼直梯。 | 三层主干管廊, 可变弹簧吊架, 导向支座, 固定止推座, 护笼直梯, SH/T3055 |
| 4 | 18m跨钢结构管桥桁架+四柱支墩+双杆吊架+滑动管托+防晃拉撑 | `overhead-pipe-bridge-truss-with-double-rod-hangers-and-walkway.dsl.json` | 复杂 | Gemini 5轮 | HandrailGuardrail, PipeBridgeTruss, PipeDoubleRodHanger, PipeShoeSupport, PipeSwayBraceSnubber, SteelColumn, SteelBearingPlateSupport | 18540 × 4250 × 9666 | 依据 SH/T 3055-2017、25S402 与 GB 50017-2017：18.0m 跨、高 2.4m 跨路管桥桁架，由 4 根 6.0m 高钢柱支承，桥内配 2 组双杆吊架、2 组滑动管托与刚性防晃拉撑，桥顶设防护栏杆及钢支座节点。 | 跨路管桥桁架, 双杆吊架, 滑动管托, 防晃拉撑, 钢支座节点, SH/T3055 |

## 04_石化化工与容器（7 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 8m×8m×20m空分冷箱钢框架+顶面护栏+护笼直梯 | `air-separation-cold-box-steel-frame.dsl.json` | 复杂 | Gemini 4轮 | ColdBoxSteelFrame, HandrailGuardrail, SafetyCagedLadder | 8350 × 9285 × 21157 | 依据 HG/T 20679-2014、GB 50017-2017 与 GB 4053.1-2009：8.0m×8.0m×20.0m 四层空分冷箱承重钢框架（HW350 主柱配 HN400 围护梁），顶面四周设 1.1m 检修栏杆，侧壁配 20.0m 护笼直梯通达塔顶。 | 空分冷箱, 化工钢架, 护笼直梯, 检修栏杆, HG/T20679, GB50017 |
| 2 | 6.0m×3.6m双鹤位装卸栈台+端头直跑斜梯+操作层护栏 | `chemical-tank-truck-loading-rack.dsl.json` | 中等 | Gemini 4轮 | HandrailGuardrail, LoadingRackPlatform, StraightStair | 9452 × 9165 × 6937 | 依据 SH/T 3007-2014、GB 4053.2-2009 与 GB 4053.3-2009：双鹤位汽车装卸栈台（长 6.0m、操作台宽 3.6m、棚顶高 6.2m），端头衔接 3.2m 登高直跑钢斜梯，操作层边缘通长配置 1.1m 安全栏杆。 | 装卸栈台, 鹤管平台, 直跑斜梯, 安全护栏, SH/T3007, GB4053 |
| 3 | Ø3.6m×22m精馏塔裙座+三层环形检修平台+塔顶环形护栏+全高护笼梯 | `distillation-column-skirt-with-triple-circular-platforms-and-caged-ladder.dsl.json` | 复杂 | Gemini 6轮 | SafetyCagedLadder, TankRoofHandrail, TowerCircularPlatform, VerticalVesselSkirt |  | 依据 NB/T 47041-2014、SH/T 3070-2016 与 GB 4053.1-2009：Ø3.6m、高 22.0m、壁厚 20mm 立式精馏塔裙座，于 8.0m/15.0m/21.0m 同心布置三层真实环形平台，配塔顶环形护栏与紧贴塔壁护笼直梯。 | 精馏塔裙座, 三层环形平台, 塔顶护栏, 护笼直梯, 真实圆弧, NB/T47041 |
| 4 | 换热器抽芯架+鹤管装卸栈台+铺板栏杆与护笼直梯 | `heat-exchanger-rack-and-loading-platform.dsl.json` | 复杂 | Gemini 1轮 | GratingPlateLayout, HandrailGuardrail, HeatExchangerRackFrame, LoadingRackPlatform, SafetyCagedLadder | 15250 × 12440 × 9550 | 依据 SH/T 3070-2016 / SH/T 3007-2014 / GB 4053.1-2009：石化装置区换热器抽芯框架（6m×12m×8.4m）与居中对齐布置的汽车/火车鹤管装卸栈台（6.0m×3.6m×5.6m），在 2.8m 操作层补齐钢格栅铺板、周边安全护栏（留梯口）及直达平台面的护笼检修直梯。 | 换热器抽芯架, 装卸栈台, 鹤管平台, 护笼直梯, 石化装置 |
| 5 | 28m高火炬支撑塔架+Ø1.4m火炬圆筒+环形监测平台+爬梯 | `petrochemical-flare-guyed-tower-stack.dsl.json` | 复杂 | Gemini 4轮 | FlareStackGuyedTower, SafetyCagedLadder, SteelChimneyStack, TowerCircularPlatform | 13263 × 13263 × 29623 | 依据 SH/T 3070-2016、GB 50051-2021 与 HG/T 21574-2018：4.0m×4.0m×28.0m 五节火炬支撑塔架内置 Ø1400×18mm 钢制火炬圆筒，18.0m 标高设 Ø4.4m 环形巡检平台并沿塔壁配置护笼直梯。 | 火炬塔架, 钢制烟囱, 环形平台, 石化设备, SH/T3070, GB50051 |
| 6 | 12m高反应器设备框架+立式容器裙座+环形检修平台+单轨葫芦吊梁 | `reactor-equipment-frame-with-vertical-vessel-and-monorail.dsl.json` | 复杂 | Gemini 5轮 | EquipmentFrameAssembly, MonorailHoistBeam, StraightStair, TowerCircularPlatform, VerticalVesselSkirt | 16559 × 15668 × 13079 | 依据 SH/T 3070-2016、NB/T 47041-2014 与 GB 50017-2017：8.0m×8.0m×12.0m 多层设备钢框架，内置 Ø3.2m 立式反应器裙座、8.0m 环形操作平台、顶层单轨检修吊梁及全高直跑钢梯。 | 设备钢框架, 立式反应器裙座, 环形平台, 单轨吊梁, 真实圆弧, SH/T3070 |
| 7 | 立式塔器裙座+双层环形平台+盘梯 | `vertical-tank-skirt-and-spiral-access.dsl.json` | 复杂 | 首批 | SpiralStair, TowerCircularPlatform, VerticalVesselSkirt | 4263 × 4263 × 9647 | 立式塔器基础钢裙座上方叠加两层同心环形检修平台（+4.5m / +8.5m），侧挂连续螺旋盘梯至顶层。 | 塔器, 裙座, 环形平台, 螺旋盘梯, 化工 |

## 05_电力与变电站（5 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 18m跨×18m高直接空冷岛ACC钢平台+检修护栏+护笼直梯 | `direct-air-cooling-acc-steel-platform.dsl.json` | 复杂 | Gemini 4轮 | DirectAirCoolingPlatform, HandrailGuardrail, SafetyCagedLadder | 18600 × 5410 × 22114 | 依据 DL/T 5094-2012、GB 50017-2017 与 GB 4053.1-2009：直接空冷岛（ACC）A 型钢平台单元，跨度 18.0m、平台标高 18.0m、长 12.0m（2 列单元），采用 BOX600 主柱与 HN700 主梁，配临空安全护栏与登高护笼直梯。 | 直接空冷岛, ACC平台, 火电钢结构, 护笼直梯, DL/T5094, GB50017 |
| 2 | 500kV双端柱GZ-1+人字中柱GZ-2+双跨格构横梁GL-1+梁上走道与爬梯 | `substation-500kv-assembled-gantry-end-mid-columns-and-beam.dsl.json` | 复杂 | Gemini 5轮 | GantryBeamWalkway500kV, GantryEndColumn500kV, GantryLatticeBeam500kV, GantryMidColumn500kV, SafetyCagedLadder | 27076 × 3649 × 12312 | 依据 DL/T 5457-2012、DL/T 5218-2012 与 GB 4053.1-2009：由 2 根三肢钢管端柱（GZ-1）、1 根双肢人字中柱（GZ-2）与 2 跨 12.0m 三角形格构横梁（GL-1）拼装的 500kV 双间隔构架，配套梁上检修走道及防坠落爬梯（GT）。 | 500kV构架, 三肢钢管端柱, 人字中柱, 格构横梁, 构架爬梯, DL/T5457 |
| 3 | 500kV 多跨联合构架+梁上走道+变径避雷针+构架爬梯 | `substation-500kv-gantry-and-lightning-rod.dsl.json` | 复杂 | Gemini 1轮 | GantryBeamWalkway500kV, GantryGroundWirePost500kV, SafetyCagedLadder, SubstationGantry500kV | 28473 × 4922 × 26097 | 500kV 屋外配电装置 2 跨 10m 联合构架成套单元，含 6.5m 标高梁上格栅检修走道、柱顶 3.2m 避雷线柱及防坠落爬梯。 | 500kV构架, 变径避雷针, 梁上走道, 构架爬梯, 变电站 |
| 4 | 变电配电区成套+管型母线桥+电容器构架+独立避雷针塔+电缆沟支架 | `switchyard-distribution-bay-with-busbar-bridge-and-lightning-mast.dsl.json` | 复杂 | Gemini 5轮 | CableTrenchSupport, SubstationBusbarBridge, SubstationCapacitorRack, SubstationLightningMast, SubstationSwitchyardAssembly | 19229 × 12145 × 20032 | 依据 DL/T 5218-2012、DL/T 5457-2012 与 GB 50017-2017：16.0m×10.0m 变电配电区成套单元，集成 9.0m 跨管型母线桥、并联电容器组构架、16.0m 高独立避雷针塔及地下电缆沟支架，构成完整屋外配电间隔。 | 变电配电区, 管型母线桥, 电容器构架, 独立避雷针, 电缆沟支架, DL/T5218 |
| 5 | 500kV双回路直线钢管塔+中段环形检修平台+防坠护笼直梯 | `transmission-line-tubular-tower-500kv-and-caged-ladder.dsl.json` | 复杂 | Gemini 3轮 | SafetyCagedLadder, TowerCircularPlatform, TubularTransmissionTower500kV | 12663 × 12663 × 18256 | 依据 DL/T 5154-2012、GB 50545-2010 与 GB 4053.1-2009：36.0m 高、底宽 6.0m 的 500kV 双回路直线钢管输电塔，15.0m 塔身处同心配套真实环形检修平台与防坠护笼直梯。 | 500kV钢管塔, 输电线路, 环形平台, 护笼直梯, 真实圆弧, DL/T5154 |

## 06_新能源与环保市政（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | Ø14m沼气发酵钢罐+球面网壳顶盖+环形护栏+护笼直梯 | `biogas-digester-spherical-dome-cover.dsl.json` | 复杂 | Gemini 4轮 | SafetyCagedLadder, SphericalDomeShell, StorageTankShell, TankRoofHandrail | 14160 × 14790 × 10975 | 依据 JGJ 7-2010、GB 50341-2014 与 GB 4053.1-2009：直径 14.0m、高 8.0m 钢制沼气厌氧发酵罐（壁厚 14mm），顶部坐落跨径 14.0m、矢高 2.8m 单层球面网壳顶盖，沿罐顶圈梁设环形安全栏杆与罐壁护笼直梯。 | 球面网壳, 沼气发酵罐, 环保设施, 环形护栏, JGJ7, GB50341 |
| 2 | 36m跨钢管系杆拱人行桥+两端门式钢桥墩与钢盖梁 | `municipal-tied-arch-pedestrian-bridge-and-pier.dsl.json` | 复杂 | Gemini 3轮 | SteelBridgePierCapBeam, SteelTiedArchBridge | 37020 × 6570 × 14650 | 依据 JTG D64-2015、CJJ 69-95 与 GB 50017-2017：主跨 36.0m、桥宽 5.0m、拱高 7.2m 真实圆弧钢管系杆拱人行桥，桥面标高 5.5m，两端由门式钢桥墩与钢盖梁稳固支承。 | 系杆拱桥, 钢桥墩, 市政人行桥, 真实圆弧, JTG D64, CJJ69 |
| 3 | 锥形排泥斗+四角支承架+检修栏杆 | `sludge-hopper-with-steel-support-frame.dsl.json` | 中等 | 首批 | HandrailGuardrail, LinearSteelMember, SteelColumn, SteelPlate | 3040 × 3040 × 3671 | 水处理/环保常用 2.4m×2.4m 上口排泥锥斗壳体，配四角型钢立柱、顶部围梁及单侧安全护栏。 | 泥斗, 锥斗, 环保, 水处理, 支承架 |
| 4 | 36m跨钢桁梁桥+双侧钢桥墩盖梁+桥面双侧护栏+支座与U肋切口节点 | `steel-truss-bridge-span-with-pier-cap-and-orthotropic-detail.dsl.json` | 复杂 | Gemini 5轮 | HandrailGuardrail, SteelBridgePierCapBeam, SteelTrussGirderBridge, OrthotropicDeckURibDiaphragmCutout, SteelBearingPlateSupport | 37020 × 11590 × 14350 | 依据 JTG D64-2015、JTG D60-2015 与 GB 50017-2017：36.0m 跨、宽 10.0m、桁高 5.4m 钢桁梁桥，两端落于 8.0m 高钢桥墩盖梁，配桥面双侧栏杆、钢支座及正交异性桥面板 U 肋过横隔板切口节点。 | 钢桁梁桥, 钢桥墩盖梁, 正交异性桥面板, U肋切口, 钢支座, JTGD64 |

## 07_常用单体与拼装件（4 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | Ø10m钢制发酵罐+球形网壳顶盖+螺旋盘梯+罐顶环形平台与护栏 | `biogas-dome-digester-tank-with-spiral-stair-and-walkway.dsl.json` | 复杂 | Gemini 6轮 | SphericalDomeShell, SpiralStair, StorageTankShell, TankRoofHandrail, TowerCircularPlatform |  | 依据 GB 50341-2014、JGJ 7-2010 与 GB 4053.2-2009：Ø10.0m×9.6m 立式钢制厌氧发酵罐，顶部覆盖真实球形网壳顶盖 SphericalDomeShell，外侧配 9.6m 螺旋盘梯、罐顶环形检修平台及环形安全护栏。 | 发酵钢罐, 球形网壳顶盖, 螺旋盘梯, 罐顶环形护栏, 真实圆弧, GB50341 |
| 2 | 20m输料栈桥桁架+转运站钢框架+Ø6m钢筒仓+仓顶环形护栏与护笼梯 | `bulk-port-conveyor-gallery-with-silo-hopper-and-transfer-house.dsl.json` | 复杂 | Gemini 6轮 | BulkTransferStationFrame, ConveyorGalleryTruss, SafetyCagedLadder, SteelSiloHopper, TankRoofHandrail |  | 依据 GB 50077-2017、GB 50017-2017 与 GB 4053.1-2009：20.0m 跨皮带输送栈桥通廊衔接 7.2m×7.2m×12.0m 散料转运站框架及 Ø6.0m 钢筒仓，配仓顶环形护栏与 12.0m 护笼直梯。 | 输料栈桥通廊, 散料转运站, 钢筒仓, 仓顶环形护栏, 真实圆弧, GB50077 |
| 3 | 2圈真实螺旋滑槽骨架+四柱支承架+顶层环形平台+环形护栏与护笼直梯 | `helical-chute-and-service-platform-assembly.dsl.json` | 复杂 | Gemini 5轮 | SafetyCagedLadder, SpiralSteelMember, SteelColumn, TankRoofHandrail, TowerCircularPlatform | 13863 × 13863 × 8721 | 依据 GB 50017-2017、GB 4053.1-2009 与 GB 4053.3-2009：Ø3.0m、高 6.4m 真实 2 圈螺旋滑槽钢骨架 SpiralSteelMember，由 4 根 H 型钢柱环布支承，顶层设环形操作平台、罐顶环形护栏及 6.4m 护笼直梯。 | 螺旋滑槽, 真实螺旋构件, 环形检修平台, 护笼直梯, 环形护栏, GB50017 |
| 4 | Ø6.0m立式钢筒仓+四柱支腿+仓顶环形护栏+护笼爬梯 | `industrial-steel-silo-hopper-unit.dsl.json` | 复杂 | Gemini 4轮 | SafetyCagedLadder, SteelColumn, SteelSiloHopper, TankRoofHandrail | 6873 × 7146 × 18101 | 依据 GB 50077-2017、GB 50017-2017 与 GB 4053.1-2009：直径 6.0m、仓体高 9.0m（壁厚 12mm）工业散料钢筒仓，下部由 4 根 3.6m 高 HW250 钢柱环布支承，仓顶设环形防护栏杆并配 12.6m 护笼直梯。 | 钢筒仓, 散料仓, 环形护栏, 护笼直梯, GB50077, 工业单体 |

## 08_典型节点与柱脚组合（6 份）

| # | 名称 | 文件 | 复杂度 | 来源 | 构成类型 | 包络尺寸 (mm) | 说明 | 标签 |
|---|---|---|---|---|---|---|---|---|
| 1 | 上下两节箱形柱+双侧框架梁+内隔板电渣焊/柱拼接/杯口柱脚/腹板加劲 | `box-column-esw-diaphragm-and-socket-base-subassembly.dsl.json` | 复杂 | Gemini 6轮 | LinearSteelMember, SteelColumn, BoxColumnInternalDiaphragmESW, ColumnBaseSocket, ColumnSpliceBolted, WebStiffenerRibDetail |  | 依据 GB 50017-2017 与 JGJ 99-2015：上下两节 BOX350 箱形钢柱配双侧 HN450 框架梁，集成箱形柱内隔板电渣焊刚接、高强螺栓钢柱拼接、杯口式柱脚及梁腹板加劲肋 4 类真实节点。 | 箱形柱内隔板, 电渣焊节点, 钢柱拼接, 杯口式柱脚, 腹板加劲肋, GB50017 |
| 2 | 箱形钢柱+双侧框架梁+X形支撑+隔板贯通/埋入柱脚/过板/腹板开洞节点 | `box-column-seismic-frame-node-and-embedded-base-subassembly.dsl.json` | 复杂 | Gemini 5轮 | CrossBracingFrame, LinearSteelMember, SteelColumn, BeamWebOpeningReinforced, BoxColumnThroughDiaphragm, ColumnBaseEmbedded, XBraceCrossingGussetNode | 7445 × 900 × 7078 | 依据 GB 50017-2017、GB 50011-2010 与 16G519：BOX350 箱形钢柱配双侧 HN500 框架梁与 X 形交叉支撑，集成隔板贯通刚接、he=1000mm(≥2.5hc)埋入式柱脚、X撑中心过板及梁腹板开洞补强 4 类真实节点。 | 箱形柱隔板贯通, 埋入式柱脚, X撑过板节点, 腹板开洞补强, 抗震子结构, GB50017 |
| 3 | 钢管混凝土柱+H形边柱+主次梁+环板牛腿/弱轴刚接/切角支托/铰接柱脚 | `cfst-column-ring-plate-and-weak-axis-moment-subassembly.dsl.json` | 复杂 | Gemini 6轮 | LinearSteelMember, SteelColumn, BeamColumnWeakAxisMoment, BeamToBeamCopeSupport, CfstColumnRingPlate, ColumnBasePinned |  | 依据 GB 50017-2017、GB 50936-2014 与 16G519：P402 钢管混凝土柱与 HW350 边柱配 HN450 主梁及 HN350 次梁，集成环板牛腿、弱轴刚接、主次梁切角高差支托及铰接平板柱脚 4 类真实节点。 | 钢管混凝土环板, 弱轴刚接节点, 主次梁切角支托, 铰接平板柱脚, 节点子结构, GB50017 |
| 4 | 双H形钢柱+分段悬挑主梁+人字撑+翼缘盖板/悬挑拼接/端板拼接/销轴 | `flange-plate-moment-cantilever-splice-and-pin-brace-subassembly.dsl.json` | 复杂 | Gemini 6轮 | BracedFrame, LinearSteelMember, SteelColumn, BeamCantileverSplice, BeamColumnFlangePlateMoment, BeamSpliceEndPlate, BracePinConnection |  | 依据 GB 50017-2017 与 16G519：6.0m 跨双根 HW350 钢柱配分段 HN450 悬挑主梁与人字撑架，集成翼缘盖板刚接、悬挑梁刚接拼接、钢梁端板拼接及支撑销轴连接 4 类真实节点。 | 翼缘盖板刚接, 悬挑梁拼接, 端板拼接, 支撑销轴, 节点子结构, GB50017 |
| 5 | 双柱H形框架+狗骨削弱节点+梁端加腋节点+高强螺栓拼接+抗剪键柱脚 | `rbs-haunched-moment-frame-and-shear-key-base-subassembly.dsl.json` | 复杂 | Gemini 5轮 | CompositeFloorBeam, LinearSteelMember, SteelColumn, BeamColumnHaunchedMoment, BeamColumnRbsDogbone, BeamSpliceBolted, ColumnBaseShearKey | 8130 × 2930 × 5687 | 依据 GB 50011-2010(2016年版)、GB 50017-2017 与 16G519：6.0m 跨双根 HW400 钢柱配 HN550 主梁与次梁，集成狗骨式削弱、梁端加腋刚接、M24 高强螺栓梁拼接（孔距 85mm）及抗剪键柱脚 4 类节点。 | 狗骨式节点, 梁端加腋节点, 高强螺栓拼接, 抗剪键柱脚, 抗震子结构, GB50011 |
| 6 | 梯形管桁架+双方管柱+交叉支撑+方管相贯/YX相贯/管法兰/节点板/双角钢 | `rhs-tubular-truss-direct-weld-yx-and-pipe-flange-subassembly.dsl.json` | 复杂 | Gemini 6轮 | CrossBracingFrame, SteelColumn, TrapezoidalPipeTruss, BeamColumnDoubleAngleShear, BraceGussetPlate, PipeFlangeBolted, RhsDirectWeldedJoint, TubularYXJointWelded |  | 依据 GB 50017-2017 与 JGJ 7-2010：12.0m 跨梯形管桁架落于双根 SHS300 方管柱并配柱间支撑，集成方矩形管相贯、圆管 Y/X 相贯、圆管法兰、支撑节点板及双角钢铰接 5 类节点。 | 方管直接相贯, 圆管YX相贯, 圆管法兰螺栓, 支撑节点板, 双角钢铰接, GB50017 |

---

> 清理说明：累计 36 份已移出模型库（13 份演示型/拼凑型在 `.tmp/quarantine_dsl/`，22 份过于简陋或与内置单构件/单节点形似在 `.tmp/quarantine_dsl2/`，1 份流线型箱梁在 `.tmp/quarantine_dsl3/`）；另有 73 份经逐份外形复核发现装配悬空/脱节/缺构件，已移至 `.tmp/quarantine_broken/` 待修复，当前目录仅列外形正确的成套/系统级扩展模型。