# SteelStructureSuite 命令速查

[English](./COMMANDS.en.md) | [返回 README](../README.md)

### 综合管理与出图

| 命令 | 说明 |
|---|---|
| `SS_RIBBON` | 重新生成并激活顶部「参数化钢结构」功能区选项卡 |
| `SS_MANAGER` | 打开全图模型管理器，支持分类树/自由组合体分组过滤、关键字搜索、居中高亮、编组/重命名/解组、出图与删除 |
| `SS_RENUMBER` | 按构件类型前缀与编号位数批量顺号重排，支持统一前缀与前后对比预览 |
| `SS_SECTIONS` | 打开**截面管理**（截面 / 螺栓 / 材质三页签）：维护 5 大类 24 种型钢截面库、高强/普通螺栓库与钢材材质库（碳钢 7850 / 不锈钢 7930 kg/m³，旧图缺失自动回退 `Q355B`） |
| `SS_BOM` | 框选或全图提取构件材料明细（含「组合体分项」统计），导出 3 页 `.xlsx` 报表或插入 CAD 原生表格 |
| `SS_DRAWING` | 单个出图：点选单件或组内任意成员（自动整组出单张图）生成国标 A1–A4 施工详图，支持无轴测三视图 L 形绕排与件号自动避让 |
| `SS_BATCHDRAW` | 批量出图：框选多个构件或组合体批量出详图，同规格单件与组合体自动归并复用，附图纸目录与汇总材料表 |
| `SS_DRAWCFG` | 配置详图图幅、比例、投影视图、件号目标视图与输出目标（当前图纸或独立新 DWG） |
| `SS_SETTINGS` | 配置建模与详图图层、颜色、线型、文字字高与标注样式 |
| `SS_DSL_LIBRARY` | 扩展 DSL 模型库：保留内置库，选择任意用户 DSL 目录（记忆路径）、恢复默认、打开当前目录、分类检索、预检与交互放置。支持同名 PNG 或 `dsl/分类/` 对应 `images/分类/` 的预览图；恢复默认不删除外部文件。后台扫描显示进度、可取消；每页24项，缩略图按页异步加载。 |
| `SS_DSL_BUILD` | 库与管理 → 打开 DSL：选择单份 JSON 后直接按文件定义的绝对世界坐标与方向建模（`placement.origin` / `placement.rotationDeg`），无二次放置设置或拾点，不执行工程荷载校核，几何预检失败不修改图纸。 |
| `SS_DSL_DRYRUN` / `SS_DSL_APPLY` | 工程预检（不改图）/ 执行通过门禁的计划 |
| `SS_DSL_PLACE` | 打开单个文件，工程预检后交互式放置 |
| `SS_DSL_EXPORT_CAP` / `SS_DSL_EXPORT_SELECTION` | 导出原生能力清单 / 导出选中模型 DSL |
| `SS_DSL_BATCH_TEST` | 选择 DSL 目录，逐份严格门禁、原生 CAD 隔离建模、几何检查、DWG 与 CSV/JSON 报告（不修改当前图纸） |
| `SS_DSL_CHECK_GEOMETRY` / `SS_DSL_APPLY_GEOMETRY` | 真实图纸几何预检 / 建模；明确未执行结构承载力与规范复核，参数元数据标记未经工程校核（不生成图中文字） |
| `SS_DSL_PLACE_PARAMETRIC` / `SS_DSL_EDIT_PARAMETRIC` | 整体参数化放置 / 编辑：修改尺寸及截面；有 v2 recipe 的有界重复成员可增减（移除需确认）；保留组 ID 与存续成员身份；直接打开文件也可保留整体参数化。 |
| `SS_DSL_BATCH_GEOMETRY_TEST` | 隔离的原生几何回归测试，输出包含未校核元数据的 DWG 和 JSON/CSV，严格工程门禁另行执行 |
| `SS_BREAK_MEMBER` | 独立参数化直杆/柱任意轴向站位打断，保留两段参数；三点斜切支持 H/I、槽钢、角钢、T、圆/方/矩形管、箱型及实心棒材等受支持等截面 |
| `SS_CUT_MEMBER` | 选择保留起点或终点端，切除另一侧；参数重建保留端切，关联件拒绝操作 |
| `SS_DRILL_MEMBER` | 指定真实叶片、局部站位、偏移及直径钻孔；保留参数 |
| `SS_SLOT_MEMBER` | 指定真实叶片、局部站位、孔宽/总长/角度开长圆孔；保留参数 |
| `SS_NOTCH_MEMBER` | 真实叶片自由边矩形开口缺口；保留参数 |
| `SS_RECT_SLOT_MEMBER` | 真实叶片内闭合矩形槽；保留参数 |
| `SS_HELP` | 打开插件内置使用说明窗口 |
| `SS_ABOUT` | 查看版本、版权与 GNU GPL v3.0 许可证信息 |

### 参数模板与自由组合体模板

插件同时维护两套本地 JSON 模板库（向后兼容，均位于 `%LocalAppData%\SteelStructureSuite\`）：

1. **单构件参数模板**（`%LocalAppData%\SteelStructureSuite\Templates.json`，带 `.bak` 备份）：保存单个参数化构件的截面、材质、尺寸与姿态参数，在任意同类型构件编辑窗顶部下拉栏一键套用，或通过 `SS_APPLYTEMPLATE` 套用到已放置构件。
2. **自由组合体模板**（`%LocalAppData%\SteelStructureSuite\AssemblyTemplates.json`）：保存由 `SS_GROUP` 编组的多根构件（含各自相对三维坐标、旋转角、截面、材质、放置方向、平面基线对齐、钢板形态/板厚及管卡位置），支持跨图纸整组 `DrawJig` 动态预览并按 `R` 旋转 90° 一键放置。

**自由组合体模板完整使用步骤：**
1. 使用 `SS_GROUP` 将多根已布置构件编为同一组合体（例如 `ZH-001`）。
2. 保存模板（两种等价入口）：
   - 运行 `SS_SAVETEMPLATE` 并单击组合体任一成员，默认选「整组存为组合体模板(G)」并输入名称；
   - 或双击组合体成员打开编辑窗口点击「存为模板」，弹窗选择「是」直接整组存为自由组合体模板（选「否」则仅存当前单根）。
3. 跨图放置：运行 `SS_TEMPLATES` 打开「参数模板管理」，在左侧选择「自由组合体模板」，选中模板后点击「放置组合体」，移动鼠标预览并可按 `R` 旋转 90° 落位。
4. 备份与共享：在「参数模板管理」点击「导出 / 导入」会同时导出/恢复单构件与自由组合体两类模板，导入按 Id 与名称自动去重、不覆盖已有模板。

| 命令 | 说明 |
|---|---|
| `SS_TEMPLATES` | 模板管理窗口：左侧分类树（区分单构件与自由组合体计数）、模糊检索、在线重命名、删除、合包导入导出及组合体动态放置 |
| `SS_SAVETEMPLATE` | 选中单构件存为参数模板；若属于组合体，提示「整组存为组合体模板(G) / 仅存当前单根(S)」 |
| `SS_APPLYTEMPLATE` | 把单构件模板参数套用到选中构件 |
| `SS_CORNER_JOINT` | 将两根转角处直线型钢用真实圆弧扫掠实体无缝连接（连续绘制 `SS_LINEAR_CHAIN` 确认时自动调用） |
| `SS_LINE_TO_PLATE` | 选平面直线/多段线/圆弧，按材质、板厚、高度、底标高与基线对齐生成参数化三维钢板（支持瓦楞/折板） |
| `SS_PLATE_WEIR` / `SS_PLATE_TROUGH` / `SS_PLATE_HOPPER` / `SS_PLATE_WAVE` | 分别直达三角堰板、矩形水槽、锥形泥斗、折板/瓦楞钢板参数化建模 |
| `SS_SECTION_DRAW` | 对选中三维钢板/构件生成标准正交剖面图：支持 XOY/YOZ/XOZ、轴号吸附与批量剖面、真实图幅自动比例/居中排版、轴网轴号与轴距链、规范尺寸/标高、位号引线避让、`ANSI31` 填充、自动构件材料表、独立 DWG/PDF/每图拆分输出（原生 HLR 背景可用时优先精确消隐） |
| `SS_SUPPORT_TO_2D` | 将已布置三维管道支吊架原位转为二维俯视图（可选保留/删除三维，删除时无损迁移 XData） |

### 图纸批处理工具

| 命令 | 说明 |
|---|---|
| `SS_DWGMERGE` | 批量合并多张 DWG/DXF 图纸，按实际边界自动计算间距并水平或垂直排布 |

### 建模辅助、编组与阵列对齐

| 命令 | 说明 |
|---|---|
| `SS_GROUP` | 将自由搭建的立柱、横杆、斜撑编为逻辑组合体（独立编号 `ZH-xxx`，仍支持单根参数编辑） |
| `SS_UNGROUP` | 解散组合体或仅将选中构件移出当前编组 |
| `SS_TRIM_MEMBER` | 节点切平：支持自动判定、贴面平切（GB 50017）、对角斜切（45°/角平分）、单杆定角斜切（15°~75°）与水平切平 |
| `SS_LINE2STEEL` | 框选 CAD 直线/LWPOLYLINE，自动识别立柱/横杆/斜撑并批量生成参数化构件；相邻杆件自动补转角圆弧，可选自动编组 |
| `SS_LINEAR_CHAIN` | 连续折线绘制栏杆、走道或直线型钢（支持 F8 正交/F10 极轴吸附、倾角 `A`、水平锁 `L`、回退上段 `U`、闭合 `C`） |
| `SS_EDIT` | 修改选中构件的参数与截面（也可直接双击实体唤起） |
| `SS_ALIGN` | 选中构件后明确单击基准构件或按 `P` 拾取空间基准点快速对齐 |
| `SS_ARRAY` | 弹出三维阵列 GUI，支持多选/整组、X/Y/Z 正负方向、等距复制或离散间距序列 |
| `SS_DROPZ0` | 将选中构件底标高整体归零对齐至 `Z = 0` 平面 |
| `SS_GRID` | 新建结构轴网：同一窗口内切换二维/三维并记住上次选择；自定义 X/Y 轴距、数字或字母轴号、坡度、三维楼层标高与轴号气泡（`SS_GRID2D` / `SS_GRID3D` 仍可直接指定模式） |
| `SS_OVERRULE_ON` | 启用自主正交参数夹点与型钢中心点捕捉复写（默认开启） |
| `SS_OVERRULE_OFF` | 关闭参数夹点与中心捕捉复写，回退为原生夹点 |
| `SS_RESETSETTINGS` | 清除本地界面记忆，恢复默认预设值 |

结构轴网（`SS_GRID2D` / `SS_GRID3D`）绘制在独立图层 `SS_AXIS_GRID`；单件与批量详图的平面图会自动带入构件附近 6m 内的轴网，裁剪后在轴线端部补轴号气泡，附近无轴网时不绘制，可在 `SS_DRAWCFG` 中关闭。

### 参数化构件与深化节点

全部构件按 8 大行业分类组织，数量与命令均由源码注册表统计：

| 行业分类 | 数量 | 命令前缀 | 说明 |
|---|---:|---|---|
| 管道支吊架 | 18 | `SS_PS_*` | 悬臂/三角/L 形/T 形/门形管架、单双杆吊架、耳轴、可调支架、弹簧吊架、导向限位、固定管架、PTFE 滑托、保冷管托、立管管夹、刚性拉撑 |
| 电力冶金 | 12 | `SS_GANTRY` 等 | 变电站龙门/门型构架、独立避雷针、设备支架、管母线架、防火墙骨架、GIS 平台、电容器架、电缆桥架柱 |
| 特种构件 | 10 | `SS_SPACEGRID` 等 | 空间网架、箱形主梁、格构柱、檩条拉条、单轨吊梁、工业烟囱、撬装底座、钢筒仓、柱面网壳、皮带机通廊 |
| 区域组合 | 10 | `SS_ZONE_*` | 钢平台、厂房柱列、管廊区段、楼梯、轻钢厂房、连廊、设备框架、钢雨棚、变电配电区、管廊走道梯道 |
| 厂房框架 | 9 | `SS_PORTAL` 等 | 单/多跨门架、人字撑架、双层管廊、装置框架、屋面桁架、管廊桁桥、山墙抗风柱、钢夹层 |
| 平台梯道 | 9 | `SS_PLATFORM` 等 | 四柱平台、悬臂托架、悬挑走道、螺旋盘梯、直跑斜梯、护笼直梯、安全栏杆、跨线过桥梯、高空悬挑平台 |
| 化工设备 | 6 | `SS_SADDLE` 等 | 容器鞍座、塔器环形平台、塔器裙座、加劲管托、罐顶栏杆、换热器抽芯架、火炬支撑塔架 |
| 型钢绘制 | 5 | `SS_MEMBER` 等 | 直线/弧形/螺旋型钢、型钢立柱、参数化钢板（矩形/异形，水平/竖向，普通/花纹） |
| 钢桥工程 | 6 | 单箱双室/单箱单室/单箱多室/扁平流线型钢箱梁桥、系杆拱桥（钢管拱）、钢桁梁桥 | JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 |
| **合计** | **156** | — | 另有 51 类深化节点：端板刚接、栓焊刚接、梁柱拼接、屋脊端板、牛腿托座、剪力板、双角钢、节点板、管相贯、外露/埋入柱脚 |

> 完整构件名称、预览图、命令与规范条文索引见 [模型库清单](./MODEL-CATALOG.md)；单构件建模命令、绘制模式与参数说明见 [用户手册](./UserManual.md)。

---

## 命令总表补充（按功能区整理）

以下命令此前未在上文登记。名称、类别、分组取自功能区注册表 `ComponentStandardRegistry`；没有注册信息的命令按源码归类说明。

### 参数化构件 / 厂房框架与屋盖

| 命令 | 名称 |
|---|---|
| `SS_ANGLE_ROOF_TRUSS` | 双角钢钢屋架 |
| `SS_BELT_TRUSS` | 腰桁架 |
| `SS_BRACED` | 人字撑架 |
| `SS_BRB_FRAME` | 屈曲约束支撑框架 |
| `SS_COMPOSITE_BEAM` | 组合楼板钢梁 |
| `SS_CRANE_PORTAL` | 带吊车门式刚架 |
| `SS_CRANE_TRUSS_BRAKE` | 桁架式钢吊车梁与制动桁架 |
| `SS_DOUBLE` | 双层管廊 |
| `SS_EBF_FRAME` | 偏心支撑钢框架 |
| `SS_GABLE_COLUMN` | 山墙柱 |
| `SS_HIGHLOW_PORTAL` | 高低跨门式刚架 |
| `SS_KNEE_BRACE` | 隅撑 |
| `SS_MEZZANINE` | 钢夹层框架 |
| `SS_MULTIPORTAL` | 多跨门架 |
| `SS_OUTRIGGER_TRUSS` | 伸臂桁架 |
| `SS_PIPEBRIDGE` | 管廊桁桥 |
| `SS_REBAR_DECK` | 钢筋桁架楼承板单元 |
| `SS_RIDGE_VENT` | 屋脊/顺坡自然通风气楼骨架 |
| `SS_ROOF_BRACING` | 屋面水平支撑 |
| `SS_ROOF_SKYLIGHT` | 纵向/横向钢天窗架 |
| `SS_SAG_ROD` | 檩条拉条 |
| `SS_SINGLE_SLOPE_PORTAL` | 单坡门式刚架 |
| `SS_SKYLIGHT_PORTAL` | 带天窗门式刚架 |
| `SS_SPACEFRAME` | 装置框架 |
| `SS_STEEL_GUTTER` | 钢天沟 |
| `SS_STEPPED_LATTICE_COL` | 冶金格构式阶形柱 |
| `SS_TIE_STRUT` | 纵向系杆 |
| `SS_TRANSFER_GIRDER` | 抽柱大跨钢托架 |
| `SS_TRANSFER_TRUSS` | 转换桁架 |
| `SS_TRUSS` | 屋面桁架 |
| `SS_WALL_GIRT` | 墙梁 |
| `SS_WIND_COLUMN` | 山墙抗风柱 |

### 参数化构件 / 电力冶金与新能源

| 命令 | 名称 |
|---|---|
| `SS_ACC_PLATFORM` | 直接空冷岛ACC A型钢平台 |
| `SS_AFRAME_GANTRY` | 变电人字柱构架 |
| `SS_BLAST_FURNACE` | 高炉炉体框架与热风炉平台 |
| `SS_BOILER_STEEL_FRAME` | 火电大型锅炉钢架 |
| `SS_BULK_TRANSFER_FRAME` | 散料输送转运站钢结构框架 |
| `SS_BUSBAR_SUPPORT` | 管母线支撑架 |
| `SS_CABLE_BRIDGE` | 架空电缆桥架柱 |
| `SS_CABLE_RACK` | 电缆支架 |
| `SS_CAPACITOR_RACK` | 电容器钢构架 |
| `SS_COAL_BUNKER` | 火电厂原煤斗(上方下圆钢煤斗) |
| `SS_CRANE_BEAM` | 重型吊车梁 |
| `SS_EQUIP_SUPPORT` | 一次设备支架 |
| `SS_ESP_SCR_FRAME` | 除尘器/脱硫脱硝反应器钢架 |
| `SS_ESS_PLATFORM` | 储能舱/箱变基础平台 |
| `SS_FIREWALL_FRAME` | 主变防火墙骨架 |
| `SS_FLEX_PV` | 柔性索光伏支架 |
| `SS_GANTRY_500KV` | 500kV变电站多跨联合构架 |
| `SS_GANTRY_BLZ1` | 500kV多段变径法兰避雷针(BLZ-1) |
| `SS_GANTRY_DZ1` | 500kV构架柱顶避雷线柱(DZ-1) |
| `SS_GANTRY_GDB` | 构架梁上格栅检修走道(GDB) |
| `SS_GANTRY_GL1` | 500kV三角形格构挂线横梁(GL-1) |
| `SS_GANTRY_GT` | 500kV构架爬梯与防坠落装置(GT) |
| `SS_GANTRY_GZ1` | 500kV构架三肢钢管端柱(GZ-1) |
| `SS_GANTRY_GZ2` | 500kV构架双肢人字中柱(GZ-2) |
| `SS_GIS_PLATFORM` | GIS检修钢平台 |
| `SS_LIGHTNING_MAST` | 独立避雷针 |
| `SS_OFFSHORE_JACKET` | 海上风电导管架基础与过渡段 |
| `SS_PV_FIXED` | 固定式光伏支架 |
| `SS_PV_TRACKER` | 可调/跟踪光伏支架 |
| `SS_TOWER_500KV` | 500kV双回路直线钢管塔 |
| `SS_TRANSMISSION_TOWER` | 架空输电线路铁塔 |
| `SS_WIND_TOWER` | 风机钢塔筒 |
| `SS_XBRACE` | 柱间支撑 |
| `SS_XFMR_GANTRY` | 主变门型构架 |

### 参数化构件 / 钢桥工程

| 命令 | 名称 |
|---|---|
| `SS_BRIDGE_BOXGIRDER` | 单箱双室钢箱梁桥 |
| `SS_BRIDGE_BOXGIRDER_MULTI` | 单箱多室钢箱梁桥 |
| `SS_BRIDGE_BOXGIRDER_SINGLE` | 单箱单室钢箱梁桥 |
| `SS_BRIDGE_BOXGIRDER_STREAM` | 扁平流线型钢箱梁桥 |
| `SS_BRIDGE_PIER_CAP` | 独柱/门式钢桥墩与钢盖梁 |
| `SS_BRIDGE_TIEDARCH` | 系杆拱桥（钢管拱） |
| `SS_BRIDGE_TRUSSGIRDER` | 钢桁梁桥 |
| `SS_CABLE_PYLON` | 斜拉桥钢索塔与钢锚箱 |
| `SS_COMPOSITE_GIRDER_BRIDGE` | 钢混叠合梁桥 |
| `SS_ETC_GANTRY` | 高速跨线门架(ETC/情报板) |

### 参数化构件 / 构件库

| 命令 | 名称 |
|---|---|
| `SS_PARAM_CATALOG` | 构件库 |

### 参数化构件 / 管道支吊架 - 弹簧支吊架

| 命令 | 名称 |
|---|---|
| `SS_PS_CONSTSPRING` | 恒力弹簧 |
| `SS_PS_SPRING` | 可变弹簧 |

### 参数化构件 / 管道支吊架 - 导向与固定支座

| 命令 | 名称 |
|---|---|
| `SS_PS_ANCHOR` | 固定管架 |
| `SS_PS_GUIDE` | 导向限位 |

### 参数化构件 / 管道支吊架 - 吊架与立管支架

| 命令 | 名称 |
|---|---|
| `SS_PS_DOUBLEROD` | 双杆吊架 |
| `SS_PS_RISER` | 立管管夹 |
| `SS_PS_RODHANGER` | 单杆吊架 |
| `SS_PS_TRUNNION` | 耳轴支腿 |

### 参数化构件 / 管道支吊架 - 刚性型钢管架

| 命令 | 名称 |
|---|---|
| `SS_PS_CANTILEVER` | 悬臂管架 |
| `SS_PS_LFRAME` | L形/倒L架 |
| `SS_PS_PORTAL` | 门形/倒门架 |
| `SS_PS_TFRAME` | T形/倒T架 |
| `SS_PS_TRIANGLE` | 三角管架 |

### 参数化构件 / 管道支吊架 - 管托滑移与拉撑防振

| 命令 | 名称 |
|---|---|
| `SS_PIPESHOE` | 加劲管托 |
| `SS_PS_ADJUSTABLE` | 可调支架 |
| `SS_PS_CRYO` | 保冷管托 |
| `SS_PS_PTFE` | PTFE滑托 |
| `SS_PS_SWAYBRACE` | 刚性拉撑 |

### 参数化构件 / 化工与储运设备

| 命令 | 名称 |
|---|---|
| `SS_COLDBOX_FRAME` | 空分冷箱框架 |
| `SS_EXCHANGER_RACK` | 换热器抽芯架 |
| `SS_FLARE_TOWER` | 火炬支撑塔架 |
| `SS_FURNACE_FRAME` | 工业炉体框架 |
| `SS_LOADING_RACK` | 汽车/火车鹤管装卸栈台 |
| `SS_MULTI_PIPERACK` | 多层综合管廊 |
| `SS_PIPE_SADDLE` | 卧式管道鞍座 |
| `SS_SKIRT` | 塔器裙座 |
| `SS_SPHERICAL_TANK_LEG` | 球形储罐支柱与拉杆体系 |
| `SS_STORAGE_TANK` | 钢制立式储罐 |
| `SS_TANK_RAIL` | 罐顶栏杆 |
| `SS_TOWER_PLAT` | 塔器平台 |

### 参数化构件 / 空间结构与特种构件

| 命令 | 名称 |
|---|---|
| `SS_BARREL_VAULT` | 柱面网壳屋盖 |
| `SS_BEAM_STRING` | 张弦梁 |
| `SS_BOXGIRDER` | 箱形主梁 |
| `SS_CHIMNEY` | 工业烟囱 |
| `SS_CONVEYOR_TRUSS` | 皮带机通廊桁架 |
| `SS_CURTAIN_WALL` | 幕墙钢龙骨 |
| `SS_DIAG_GRID` | 斜放四角锥网架 |
| `SS_FOOTBRIDGE` | 市政人行天桥 |
| `SS_HONEYCOMB_GRID` | 蜂窝形网架 |
| `SS_LATTICECOL` | 格构式柱 |
| `SS_MONORAIL` | 单轨吊梁 |
| `SS_PURLIN` | 檩条拉条 |
| `SS_SIGN_GANTRY` | 广告牌/信号灯杆 |
| `SS_SILO` | 钢制筒仓 |
| `SS_SKID` | 撬装底座 |
| `SS_SPHERICAL_DOME` | 球面网壳 |
| `SS_TRAP_PIPE_TRUSS` | 梯形管桁架 |
| `SS_TRI_GRID` | 三角锥网架 |
| `SS_TRI_PIPE_TRUSS` | 三角形管桁架 |

### 参数化构件 / 平台梯道与栏杆

| 命令 | 名称 |
|---|---|
| `SS_BRACKET` | 悬臂托架 |
| `SS_CANTILEVER_PLAT` | 高空悬挑平台 |
| `SS_CROSSOVER_BRIDGE` | 跨线过桥梯 |
| `SS_GRATING_LAYOUT` | 平台钢格栅板排板 |
| `SS_HANDRAIL` | 安全栏杆 |
| `SS_LADDER` | 护笼直梯 |
| `SS_ROOF_LADDER` | 屋面/上吊车钢直梯与斜梯 |
| `SS_SLAB_SPIRAL_STAIR` | 无中柱板式钢螺旋梯 |
| `SS_STAIR` | 螺旋盘梯 |
| `SS_STAIR_STRAIGHT` | 直跑斜梯 |
| `SS_WALKWAY` | 悬挑走道 |

### 参数化构件 / 区域组合体

| 命令 | 名称 |
|---|---|
| `SS_ZONE_CANOPY` | 钢雨棚成套 |
| `SS_ZONE_COLROW` | 厂房柱列成套 |
| `SS_ZONE_CORRIDOR` | 管廊走道梯道成套 |
| `SS_ZONE_EQFRAME` | 设备框架成套 |
| `SS_ZONE_HALL` | 轻钢厂房成套 |
| `SS_ZONE_PIPERACK` | 管廊成套 |
| `SS_ZONE_PLATFORM` | 钢平台成套 |
| `SS_ZONE_STAIR` | 楼梯成套 |
| `SS_ZONE_SWITCHYARD` | 变电配电区成套 |
| `SS_ZONE_WALKWAY` | 连廊通廊成套 |

### 参数化构件 / 行业入口

| 命令 | 名称 |
|---|---|
| `SS_CAT_CHEM` | 化工与储运设备 |
| `SS_CAT_FRAME` | 厂房框架与屋盖 |
| `SS_CAT_PIPE` | 管道支吊架 |
| `SS_CAT_PLATFORM` | 平台梯道与栏杆 |
| `SS_CAT_POWER` | 电力冶金与新能源 |
| `SS_CAT_SPECIAL` | 空间结构与特种构件 |
| `SS_CAT_STEEL` | 型钢绘制 |
| `SS_CAT_ZONE` | 区域组合体 |

### 参数化构件 / 型钢绘制

| 命令 | 名称 |
|---|---|
| `SS_ARC` | 弧形型钢 |
| `SS_BRACE` | 立面斜撑 |
| `SS_COLUMN` | 型钢立柱 |
| `SS_CONNECT_SETTINGS` | 自动连接 |
| `SS_SPIRAL` | 螺旋型钢 |

### 工程计算 / 计算与复核

| 命令 | 名称 |
|---|---|
| `SS_CALC_CENTER` | 工程计算中心 |

### 建模辅助 / 辅助操作

| 命令 | 名称 |
|---|---|
| `SS_EXPLODE_ZONE` | 拆为单件 |
| `SS_REPEAT_LAST` | 重复上次构件 |

### 节点深化 / 管桁架与网架节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_BOLTED_SPHERE` | 螺栓球网架节点 |
| `SS_CONN_KTJOINT` | 管相贯K/T/Y节点 |
| `SS_CONN_PIPE_FLANGE` | 圆管法兰螺栓 |
| `SS_CONN_RHS_JOINT` | 方矩形管直接相贯焊接节点 |
| `SS_CONN_SPHERE_NODE` | 网架球节点 |
| `SS_CONN_TUBE_YX` | 管桁架Y/X相贯 |
| `SS_CONN_WELDED_SPHERE` | 焊接空心球网架节点 |

### 节点深化 / 节点库

| 命令 | 名称 |
|---|---|
| `SS_CONN_CATALOG` | 节点库 |

### 节点深化 / 节点联动维护

| 命令 | 名称 |
|---|---|
| `SS_ADDBASE` | 快速柱脚 |
| `SS_CONN_DXF` | 节点出图 |
| `SS_CONN_EDIT` | 修改节点 |
| `SS_CONN_RENUMBER` | 节点编号 |
| `SS_CONN_REPORT` | 节点报告 |
| `SS_CONN_SYNC` | 联动刷新 |

### 节点深化 / 节点切平与向导

| 命令 | 名称 |
|---|---|
| `SS_CONN_DETAIL` | 节点深化 |

### 节点深化 / 梁柱连接节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_BEAM_EP_SPL` | 钢梁端板拼接 |
| `SS_CONN_BEAM_HAUNCH` | 梁端加腋加强型刚接节点 |
| `SS_CONN_BEAMSPLICE` | 钢梁拼接 |
| `SS_CONN_BOX_INT_DIA` | 箱形柱内隔板(电渣焊)节点 |
| `SS_CONN_BOX_THRU_DIA` | 箱形柱隔板贯通刚接节点 |
| `SS_CONN_CANTILEVER` | 悬挑梁刚接 |
| `SS_CONN_CFST_RING` | 钢管混凝土柱环板/牛腿节点 |
| `SS_CONN_COL_TRANSITION` | 柱截面转换拼接节点 |
| `SS_CONN_COLSPLICE` | 钢柱拼接 |
| `SS_CONN_DBLANGLE` | 双角钢铰接 |
| `SS_CONN_ENDPLATE` | 端板刚接 |
| `SS_CONN_FLANGE_PL` | 翼缘盖板刚接 |
| `SS_CONN_FLUSH_EP` | 平齐端板刚接 |
| `SS_CONN_H_WEAK_AXIS` | H形柱弱轴梁柱刚接节点 |
| `SS_CONN_RBS_DOGBONE` | 狗骨式削弱节点 |
| `SS_CONN_RIDGE` | 门架屋脊端板 |
| `SS_CONN_SHEARPLATE` | 主次梁剪力板 |
| `SS_CONN_WELDBOLT` | 栓焊刚接 |

### 节点深化 / 预埋与附属节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_BEAM_COPE` | 主次梁切角与高差支托节点 |
| `SS_CONN_BEARING` | 钢支座节点(平板/弧形/球/盆) |
| `SS_CONN_CORBEL` | 钢柱牛腿托座 |
| `SS_CONN_CRANE_BRAKE` | 吊车制动板节点 |
| `SS_CONN_CRANE_CLAMP` | 轨道压板车挡 |
| `SS_CONN_EMBED_ANCHOR` | 预埋件锚栓节点 |
| `SS_CONN_PURLIN_BRACKET` | 檩托板与墙梁托板节点 |
| `SS_CONN_PURLIN_LAP` | 檩条搭接节点 |
| `SS_CONN_STIFFENER` | 腹板加劲肋深化 |
| `SS_CONN_WEB_OPENING` | 梁腹板开洞补强节点 |

### 节点深化 / 支撑与斜撑节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_BRACE_BRB` | BRB支撑节点 |
| `SS_CONN_BRACE_PIN` | 支撑销轴连接 |
| `SS_CONN_ECC_LINK` | 偏心支撑耗能梁段节点 |
| `SS_CONN_GUSSET` | 支撑节点板 |
| `SS_CONN_KNEE_BRACE` | 隅撑连接节点 |

### 节点深化 / 柱脚节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_BASE_ENCASED` | 外包式钢柱脚节点 |
| `SS_CONN_BASE_PIN` | 铰接平板柱脚节点 |
| `SS_CONN_BASE_SKEY` | 抗剪键柱脚节点 |
| `SS_CONN_BASE_SOCKET` | 杯口式钢柱脚节点 |
| `SS_CONN_BASEPLATE` | 外露式柱脚节点 |
| `SS_CONN_EMBEDBASE` | 埋入/插入式柱脚节点 |

### 节点深化设计 / 管桁架与网架节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_CAST_HUB` | 铸钢多肢汇交节点 |
| `SS_CONN_TUBE_KK` | 圆管空间KK型多平面相贯焊接节点 |

### 节点深化设计 / 预埋与附属节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_URIB_CUTOUT` | 钢桥正交异性桥面板U肋过横隔板切口节点 |

### 节点深化设计 / 支撑与斜撑节点

| 命令 | 名称 |
|---|---|
| `SS_CONN_DAMPER_EAR` | 粘滞阻尼器双耳板销轴连接节点 |
| `SS_CONN_XBRACE_CROSS` | X形交叉支撑中心过板节点 |

### 模型管理 / 模板与编辑

| 命令 | 名称 |
|---|---|
| `SS_ASSEMBLY_LIBRARY` | 组合库 |
| `SS_BATCH_MATERIAL` | 批量改材质 |
| `SS_BATCH_SECTION` | 批量改截面 |
| `SS_MATCH` | 参数刷 |

### 算量出图报告 / 出图与统计

| 命令 | 名称 |
|---|---|
| `SS_BATCH_TAKEOFF` | 快速算量 |
| `SS_DSTV_EXPORT` | DSTV数控导出 |
| `SS_SECTION_DRAW_LINE` | 两点剖切出图 |

### 轴网与建模 / 结构轴网

| 命令 | 名称 |
|---|---|
| `SS_GRID_BEAMS` | 轴网生梁 |
| `SS_GRID_BRACES` | 轴网布撑 |
| `SS_GRID_COLUMNS` | 轴网生柱 |
| `SS_GRID_DETACH` | 脱离轴网 |
| `SS_GRID_PLATFORM` | 柱生平台板 |
| `SS_GRID_SYNC` | 轴网刷新 |

### 别名与维护类命令

| 命令 | 说明 |
|---|---|
| `SS_BATCH_EDIT` | 多选共有参数批量编辑（材质 / 标高偏移 / 生根形式 / 管卡形式 / 柱脚形式）。 |
| `SS_CATALOG_MODAL` | 见 `ModelingCommands.cs` |
| `SS_COMP_BATCH_REPORT` | 见 `ConnectionDetailingCommands.cs` |
| `SS_COMP_BOXBEAM` | 简写别名，等同于 `SS_BOXGIRDER` |
| `SS_COMP_CHIMNEY` | 简写别名，等同于 `SS_CHIMNEY` |
| `SS_COMP_GRID` | 见 `ConnectionDetailingCommands.cs` |
| `SS_COMP_LATTICE` | 简写别名，等同于 `SS_LATTICECOL` |
| `SS_COMP_MONORAIL` | 简写别名，等同于 `SS_MONORAIL` |
| `SS_COMP_PURLIN` | 简写别名，等同于 `SS_PURLIN` |
| `SS_COMP_SILO` | 简写别名，等同于 `SS_SILO` |
| `SS_COMP_SKID` | 简写别名，等同于 `SS_SKID` |
| `SS_CONN_BS` | 简写别名，等同于 `SS_CONN_BEAMSPLICE` |
| `SS_CONN_CB` | 简写别名，等同于 `SS_CONN_BASEPLATE` |
| `SS_CONN_CR` | 简写别名，等同于 `SS_CONN_CORBEL` |
| `SS_CONN_CS` | 简写别名，等同于 `SS_CONN_COLSPLICE` |
| `SS_CONN_DA` | 简写别名，等同于 `SS_CONN_DBLANGLE` |
| `SS_CONN_EB` | 简写别名，等同于 `SS_CONN_EMBEDBASE` |
| `SS_CONN_EP` | 简写别名，等同于 `SS_CONN_ENDPLATE` |
| `SS_CONN_GP` | 简写别名，等同于 `SS_CONN_GUSSET` |
| `SS_CONN_KT` | 简写别名，等同于 `SS_CONN_KTJOINT` |
| `SS_CONN_RG` | 简写别名，等同于 `SS_CONN_RIDGE` |
| `SS_CONN_SP` | 简写别名，等同于 `SS_CONN_SHEARPLATE` |
| `SS_CONN_WB` | 简写别名，等同于 `SS_CONN_WELDBOLT` |
| `SS_DSL_VERIFY_STEP` | 供 tools/Verify-DslLibrary.ps1 脚本逐份驱动的无弹窗 DSL 自动建模验收步骤 |
| `SS_EXPORT_PDF` | 模型空间图框一键导出多页矢量 PDF（不依赖 Layout 与打印机驱动）。 |
| `SS_GALLERY_CAPTURE_UIS` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_CONN_STEP` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_COUNT` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_CROP_IMAGES` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_DETAIL_DRAW` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_LIGHT_BG` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_ONE` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_PLATE_PRESET_STEP` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_RESTORE_BG` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_RIBBON` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_SNAPSHOT` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_STEP` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GALLERY_TAKEOFF_TEST` | 模型图鉴与缩略图维护命令（开发者用，不面向日常建模） |
| `SS_GRID_EDIT` | 见 `LayoutCommands.cs` |
| `SS_INTERNAL_RUN` | 内部命令：执行 MainThreadDispatcher 队列里的 CAD 作业。 |
| `SS_PANEL` | 见 `ModelingCommands.cs` |
| `SS_PLATE_NEST` | 2D 钢板套料并按板厚分目录导出 1:1 切割 DXF 与汇总 CSV。 |
| `SS_PS_SWAY` | 见 `ConnectionDetailingCommands.cs` |
| `SS_STANDARDS` | 见 `ConnectionDetailingCommands.cs` |
