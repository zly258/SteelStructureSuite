---
name: steelstructure-dsl
description: 根据 SteelStructureSuite 原生 DSL 1.0 规范生成、检查和修复参数化钢结构构件与节点，使用真实能力清单、标准截面与工程校核；配合独立 Manifold 工作台可视预览，通过 CAD 原生命令严格门禁与真机落图。
---
# SteelStructureSuite DSL

基于当前仓库的原生 DSL 能力清单与真实图纸几何改造。本目录只包含规范、定义、用法、参考和少量示例；独立 GUI 在仓库根目录 workbench/，精选工程案例库在 dsl/（旧默认案例已清理），每个库案例的同名 PNG 为真实紧凑单轴测图，诊断可另用多视图。

## 自检工具（强制，先于 CAD）
文字约束不足以保证建模正确，生成/修改 DSL 后必须运行可执行自检工具：

```bash
python skills/steelstructure-dsl/tools/selfcheck.py                 # 严格自检
python skills/steelstructure-dsl/tools/selfcheck.py --fix           # 自检并自动修复可安全修复项
python skills/steelstructure-dsl/tools/selfcheck.py --scope dsl --geometry  # 追加 Manifold 真实重建
```

- 校验范围：Skills 资源（能力清单版本/计数、型钢与螺栓目录、Markdown 相对链接、JSON Schema 与能力清单一致性）、示例与 dsl/ 全部案例及其 `.parameters.json` 配方（sourceSha256、绑定/接触/约束引用、参数中文元数据）。
- 严格建模规则：JSON 重复键/非有限数值、Schema、节点 ID 唯一与引用、`LinearSteelMember` 必须用 `sections.columnSection`、`SteelPlate` 必须显式 `plateShapeMode`/`plateOrientation` 且板厚≥2、显式轮廓（含孔）必须简单封闭无自交/相切、向量仅模长 <1e-6 或两轴 |dot|>0.99 拒绝且 1e-9~1e-2 自动归一化、截面/螺栓必须存在于真实目录。
- `--fix` 自动修复：`sourceSha256` 重算、`beamSection/braceSection` → `columnSection` 迁移并同步配方绑定、缺失 `plateShapeMode/plateOrientation` 推断补齐、清理结构未知字段 `name/role`、补齐 `metadata.projectName/displayName`、弱化 `validationPolicy` 恢复 strict、向量舍入归一化/正交化；无法安全推断的自交/引用错误只报错不猜测。
- 交付前必须 `FAIL=0`；`WARN` 需逐条确认或修复。工具与原生 CAD 门禁（`SS_DSL_DRYRUN` / `SS_DSL_CHECK_GEOMETRY`）口径冲突时，以更严格且带具体字段路径的报错为准。
- **共享校验边界**：字段白名单、禁用值、截面键绑定与几何阈值由 C# `DslCapabilityCatalogExporter` 导出到 `resources/dsl-validation-contract.json`；核心校验函数在 `tools/dsl_validate.py`，Skills CLI、workbench `dsl.py`/`gui.py` 共用同一份实现（打开/另存 DSL 时自动预检并显示错误路径），不再手工维护 C#/Python 两套规则。`skills/steelstructure-dsl/tests/fixtures/` 为双端共享回归夹具。

## 预览渲染硬门禁（出图唯一入口）

预览 PNG 不是“顺手截个图”，而是几何验收证据。以下三条为硬规则，违反即判交付不合格，不允许以“环境不方便”为由绕过：

1. **出图与校验同源**：预览 PNG 只能由 `tools/render_preview.py` 生成。该脚本先 `workbench.dsl.build_file()` 从 DSL 真实重建 Manifold 网格，再调用 `workbench.viewport.render_png()` 出图（真实着色、不透明、白底、可见特征边/轮廓线、2× SSAA）。禁止用 matplotlib、PIL 线框、手写投影、简化解析体或任何“示意图”代替；`min_gap`/体积等数值检查不能替代出图，出图也不能替代数值检查。
2. **强制渲染回执**：每张 PNG 旁边必须自动生成同名 `<name>.render.json`，含 `renderBackend`、`parts`、`triangles`、`sourceSha256` 四项（另含 manifoldVersion、pngBytes、mode、size、renderedAt）。交付说明必须写明渲染后端、三角面数、实体数与源 DSL SHA-256；缺任一项判不合格。`selfcheck.py` 的 `IMAGE-RECEIPT-*` 会校验回执字段、后端标识与 SHA-256 是否与当前 DSL 一致，可识破伪造回执、简化渲染和改图不重出图。
3. **缺依赖直接报错不降级**：workbench、manifold3d、PySide6 任一不可用时，`render_preview.py` 必须非零退出并打印 `[RENDER-FAIL]`，禁止静默退回其他渲染器，也不允许“先出个简图凑合”。渲染失败就停在那里修环境或修 DSL。

```bash
python skills/steelstructure-dsl/tools/render_preview.py dsl/xxx.dsl.json          # 单文件
python skills/steelstructure-dsl/tools/render_preview.py dsl/国标图集 --out-dir _gallery/preview
python skills/steelstructure-dsl/tools/render_preview.py dsl --mode four --size 1600x1200 --overwrite
python skills/steelstructure-dsl/tools/selfcheck.py --scope dsl --strict-render    # 缺回执即 FAIL
```

- `--mode` 可选 `four`（默认四视图）/`iso`/`front`/`side`/`top`；库内预览统一 `four`。
- 修改 DSL 后必须重新出图：回执里的 `sourceSha256` 与当前文件不符会被判 `IMAGE-RECEIPT-STALE`。
- 存量库尚未补齐回执时，`--strict-render` 之前先看 `IMAGE-NO-RECEIPT-SUMMARY` 的汇总数量；交付前必须清零。
- 渲染结果只证明“该 DSL 在 Manifold 网格下的外形”，不等于 ACIS 精度、加载路径或工程合格。

## 先读
- resources/dsl-v1.0.schema.json：JSON 结构与字段，来自当前原生能力导出器。
- resources/capability-index.json：156 种原生构件、51 种深化节点及能力边界；显式几何类型由 geometryOnlyStructureTypes / geometryOnlyConnectionTypes 独立列明，不算工程原生类型。
- resources/catalog-sections.compact.json：595 条型钢（含图纸来源名义截面）；resources/catalog-bolts.compact.json：22 条螺栓目录。
- resources/example*.dsl.json：原生语法案例。原生语法案例留在 Skills；根目录 dsl/ 仅接收经过验证且允许开源的真实成套案例。能力清单覆盖全部类型，不需要每类型一个默认样例。不要把例子当施工设计。

## 工作流程
1. 核对构件类型、实际用途、装配关系、单位（mm、度、kN）和来源尺寸。只用能力清单中已定义类型与真实截面代号。
2. 按 schema 创建或精确修改 DSL JSON，dslVersion 固定为 1.0.0。默认 strict，enforceConstructionBounds=true，enforceEngineeringReview=true，allowSectionFallback=false。无源依据的荷载和尺寸不要冒充真实工程参数；metadata.units 必须为对象而非字符串。
3. 用 `tools/render_preview.py` 从实际 DSL 真实重建 Manifold 并出图（禁止其它渲染方式），检查几何和必要视图；成套库预览统一 `four` 四视图。交付的每张图必须带 `.render.json` 回执。不要把普通原生图库图片或静态示意当作对应 DSL 的验证。
4. 检查零件数量/角色、真实孔槽、夹持方向、尺寸包络、正体积实体、分件交叠、按明确构件 ID 校验每个预期连接的实际距离、贴合叶面及有效接触宽度/面积、悬空与必要剖切。零干涉、零间隙均不代表贴合方向正确（见 DRAWING_VALIDATION 中 LS1 长腿/短腿反例）。发现失效或不支持时明确记录；同一 DSL 修正后重建。
4a. **出图前强制目视复核放大图**：必须检查楼梯局部放大图（斜梁—踏步—立柱—斜扶手坡度一致、踏步不悬空、扶手无断头/水平横穿、顶平台门洞闭合）与转角局部放大图（护栏顶杆/横杆/踢脚板连续闭合、转折处不断头留缝、梁端与柱顶/侧梁严密包合、方管端部有封板且不露空心）；并检查每根空心方/矩管的截面是否为闭合单实体、中间无拼缝。仅通过“两两零干涉”数值门禁不代表空间连线与构造正确。
5. CAD 使用 SS_DSL_DRYRUN 检查原生语义和工程门禁；单件使用 SS_DSL_APPLY；批量用 SS_DSL_BATCH_TEST 对 DSL 目录逐份执行并查看 DWG/报告。严格失败不得绕过；缺少真实工程荷载时，可另选明确的几何入口，保留未校核标记。CAD 真机与 Manifold 离线检查相互独立。
6. 增量改图使用 SS_DSL_EXPORT_SELECTION 导出现状，再修改同一 DSL，用 SS_DSL_APPLY 更新；不直接修改 XData、句柄或旧存储格式。

## 约束
- 禁止虚构类型、截面、螺栓或尺寸，禁止用默认模型代替出错 DSL。
- **防呆硬约束——空心方/矩形管禁止拆成双 U 半管**：禁止把一根方管/矩形管拆成 A/B 两片 U 形（半管）`ProfileExtrusion` 硬拼来绕过内孔或缺少的薄壁规格，否则 CAD 中每根柱、栏杆和包边中间都会留下拼缝，外观变成开口薄皮槽钢。空心方/矩管必须使用**单个闭合实体**表达：优先使用截面目录中的精确标准型钢代号；确需显式 `ProfileExtrusion` 时，必须是单实体带原生 `holes` 内孔的完整闭合截面（或真实可行的单一闭合轮廓）；若当前目录与原生原语无法无损表达该薄壁规格，必须明确记录为缺失/待扩展能力，不得用双 U 半管拼缝冒充。自检工具对成对 `-A/-B` 同轴同长 U 形半管直接判 `HOLLOW-SPLIT` 失败。
- **防呆硬约束——独立杆/柱截面键名固定为 `sections.columnSection`**：`LinearSteelMember` 与 `SteelColumn` 的实际截面（含梁类语义的杆件）只读取 `sections.columnSection`；禁止只写 `sections.beamSection` 或 `sections.braceSection`（会被解析为缺少 actual section 并报 `DSL-GEOM-001` / `DSL-SEC-002`，禁止默认替代）。截面代号必须逐字来自 `resources/catalog-sections.compact.json`（如 `HN400x200x8x13`、`SHS150x150x6`），目录缺失就记录缺失或扩展目录/原语，不得用相近规格或默认截面替代。`selfcheck.py --fix` 可自动把误写的 `beamSection/braceSection` 迁移为 `columnSection` 并同步 recipe 绑定与 `sourceSha256`。
- 真实图纸先建立来源清单（出版社/ URL、文件 SHA256、页号或 DXF 实体、零件标记、原文尺寸、单位换算、适用范围）。源资料的平面标注和材料表必须交叉核对；只有 BOM 尺寸时只称下料毛坯，不能当作带孔槽、斜切、弯折或节点的成品。国外 AISC/EN 型钢规格无同等截面时明确缺失，勿用尺寸接近的国标截面代替。
- 钢板精确几何：`geometry.span`、`geometry.length`、`geometry.plateThicknessMm` 对应水平矩形平面长宽厚；垂直矩形以 `geometry.height` 为竖向高度。异形钢板用 `options.plateShapeMode=Polygon`、`plateContourSerialized="x,y;..." `，必须是无自交简单封闭轮廓，水平板按 XY，垂直按 XZ。原生语义与工作台均检查最小平面尺寸10 mm、板厚2 mm和多边形有效性；工程复核采用实际板厚及平面尺寸，薄板几何通过不等于工程门禁通过。工作台支持精确矩形/多边形及明确中心线折弯板 PathExtruded（不帮用户放大）；未实现板形、螺栓阵列仍明确拒绝离线预览。圆形贯穿孔使用已验证的 Polygon 轮廓后缀 `|C:x,y,d;...`（具体限制见 DRAWING_VALIDATION）；原生 CAD 圆孔造型仍需真机测试。原生 Polygon 的 A: 圆弧轮廓使用解析圆弧和精确净面积，工作台仅有界网格；禁止自交与相切。长孔、重复圆孔、混合圆孔/长圆孔 `|M:x,y,d;x,y,width,totalLength,angleDeg`、圆弧边界及直折面孔语法见 DRAWING_VALIDATION。其他独立不规则孔位不用 bolt grid 或实心板冒充。
- 未公开原图工程荷载时，保留 strict 门禁，不构造假荷载用于过门禁；记录原 native 默认复核与源工程设计条件不同，不作承载力认证。公开可下载但无开放许可的原图及其忠实复刻仅内部研究，不放进公开项目。
- 工程门禁失败时先读原始诊断，修改有工程依据的真实输入，不降低荷载或关闭策略只为通过。
- 只有实际原生门禁允许执行、且真机造型和几何/视觉复核通过，才能报告对应层级结果。Manifold 网格有效不等于 ACIS 几何或工程认证。
- 现有离线工作台覆盖 156 类单一原生构件的实际 DSL 几何，也可对仅含独立世界坐标 structures 的多构件 DSL 文件只读预览和批量检查，保留每件来源 ID。不得自动补节点、裁切或合并。仅支持明确真实孔的 ThroughBolt 几何连接；仍不支持其余独立节点、轴网、编组、独立杆件分解、自定义逐段跨距及部分几何选项。对不支持的 DSL 明确报错，仍可在 CAD 使用原生流程。
- 输出着色、不透明、白底、可见特征边/轮廓线、2×抗锯齿；必须经 `tools/render_preview.py`（workbench + Manifold 真实重建）出图并带 `.render.json` 回执，详见“预览渲染硬门禁”。极长薄构件端视图若统一比例下无法辨认，可用标注 DETAIL (FIT) 的独立细部比例；不得悄悄修改物理尺寸。不得显示无意义的三角网格线；不得降低几何精度换取出图速度。
- 原生严格校验与源版本、DSL 文件 SHA256 相关。任一修改必须重新核验；旧报告不是新的证明。

- 独立等截面型钢端部斜切使用字段 startCutYawDeg/startCutPitchDeg/endCutYawDeg/endCutPitchDeg（详见 DRAWING_VALIDATION）；保持真实毛坯长度，明确校验搭接、方向和切割体积；原生 CAD 真机验证仍单独执行。

## CAD 命令
SS_DSL_APPLY（落图/增量更新）、SS_DSL_DRYRUN（只检查）、SS_DSL_EXPORT_CAP（导出能力）、SS_DSL_EXPORT_SELECTION（导出选中模型）、SS_DSL_BATCH_TEST（严格隔离批量测试）；SS_DSL_CHECK_GEOMETRY / SS_DSL_APPLY_GEOMETRY / SS_DSL_BATCH_GEOMETRY_TEST（真实图纸几何入口，未经工程校核）。
任意截面旋转：居中无柱脚的独立杆/柱可使用绝对 `sectionRollDeg`（局部纵轴，±360°）；不能混用旧四方向，严格工程校核暂不支持任意旋转。

真实钻孔/长圆孔/矩形槽/开口缺口：`memberMachining` 指定 Web/FlangeTop/FlangeBottom/LegH/LegB 及局部站位、偏移、直径、长度；原生 `SS_DRILL_MEMBER` / `SS_SLOT_MEMBER` / `SS_NOTCH_MEMBER` / `SS_RECT_SLOT_MEMBER`。只切指定叶片，不推断紧固件；详见 DRAWING_VALIDATION。

真实贯穿螺栓：`ThroughBolt` 只接受明确真实型钢叶片 H 孔与平钢板 C/R/M 中的圆孔，校验共轴、实际叠层、目录规格和四个实体环形座面；五件独立硬件，不虚构孔或荷载，专用几何入口。详见 [THROUGH_BOLT](references/THROUGH_BOLT.md)。

圆锥空心直杆/立柱：`options.memberTaperEndDiameterMm` 指定未切毛坯末端外径，起端外径与径向恒壁厚来自真实 PipeTube 截面；双端斜切按真实各端半径计算，仅几何入口，不容许工程模式/warn、额外孔槽/分割或等截面替代。详见 DRAWING_VALIDATION。

独立型钢打断/切割：SS_BREAK_MEMBER / SS_CUT_MEMBER；参数化端切重建后保留。斜切支持 H/I、槽钢、角钢、T、圆/方/矩形管及实心型材等受支持等截面（详见 DRAWING_VALIDATION）；关联件、非等截面及未验截面拒绝操作。
完整语法、限制和真机操作见 references/USAGE.md；图纸建模踩坑及分层校验见 references/DRAWING_VALIDATION.md。离线视觉核验使用仓库根目录 workbench/ 的 Python + Manifold 复刻；原生落图与批量真机核验使用 CAD 命令 SS_DSL_BATCH_TEST，不依赖独立命令行工具。

### 储罐连续螺旋盘梯（SpiralStair）

- `geometry.span` = 盘梯外侧斜梁中心直径（mm），`length` = 内外斜梁中心距/踏板径向尺寸（mm），`height` = 总升高，`subHeight` = 旋转角度（°，可大于360）。不能把任意角度换算成360或固定12级。
- `options.spiralStepCount` 为 0 自动计算，否则明确指定整数 1~2000。自动按目标步高180mm及外侧弧长/踏面深度（预留3倍板厚/角钢厚搭接余量）取较大数量。不自动代替工程设计；给定直径、高度和转角可能产生不符合常规的人机尺寸。
- `spiralTreadMode`: `FoldedPlate`（Z形花纹钢板，默认）或 `WeldedAngle`（花纹板+相对上翻/下翻等边角钢）。`spiralTreadDepth` 默认280，`spiralTreadThickness` 默认4，`spiralTreadLipHeight` 默认40，`spiralAngleLeg` 默认50，`spiralAngleThickness` 默认5，均为毫米。禁止把 H/I/C 型钢当作踏板材料；梯梁/扶手规格仍由 columnSection/beamSection 控制。
- 自动/手动踏步数在实体、骨架、BOM 和离线预览一致。针对10m、D7000、径向宽850、720°实例默认折弯165级、焊接166级，步高约60mm，几何能建立但工程合理性须复核，不能宣称符合标准。轮廓采用名义矩形折弯/角钢，不虚构花纹、折弯半径、焊缝和支架承载。

- CAD 原生盘梯斜梁与栏杆仅允许 Helix + ACIS 连续扫掠；扫掠失败明确报错并清理所有已生成的临时踏步和梁，禁止以折线、分段杆件或样条近似替代。原生接口角度最小18°、高度最小1mm。Python Manifold 仅提供独立离线离散渲染校验，不证明原生曲面精度。

- `PathExtruded` 中支持的圆弧中心线在原生 CAD 中使用精确偏移弧、闭合 bulge 轮廓、面域拉伸，不得用折线替代；离线 Manifold 仍为有误差界的网格验证。Polygon `A:` 圆弧边界在原生CAD为解析圆弧（离线仅有界网格）；不得将网格精度等同原生解析精度。
- `SS_DSL_BUILD` 仅选择单个 DSL 文件，使用其绝对世界坐标与旋转，几何预检后直接创建，不拾点、不弹坐标或角度窗口、不插入红色未校核文字；未经工程校核的状态保留在元数据中。
## 整体参数化 DSL（固定拓扑或有界线性重复）
- 不把多构件静态坐标或整体缩放称为参数化。已支持 recipe 的案例才提供整体参数编辑。
- 保留原始真实图纸 DSL；同名 `.parameters.json` 用 sourceSha256 绑定其原始几何，独立定义具名 length/integer/section/angle 参数、边界、真实型钢 choices、每个节点字段的显式仿射绑定和声明接触。不得写任意计算表达式或伪造程序可解释字段。
- v2 recipe 可使用有界 `repeats`（见 resources/assembly-parameters-v2.schema.json）：明确同型源模板、稳定序号 ID/位号、integer 数量、单一 X/Y/Z轴、仿射起止站点和最小间距、固定接触对象；仅绑定模板字段，不能再直接绑定重复轴坐标。默认数量/点位须复现源图，重复项真实重建，派生接口按新数量刷新。禁止任意递归/循环脚本/缩放。有界重复最多500构件；固定拓扑 v1 独立成员最多2000（保留逐件真实构建、全量候选干涉和声明接口验证；超过预算明确拒绝）。禁止拆分或任意重复规避预算。
- 必须至少验证默认配置、修改尺寸与型钢配置、边界配置和合法重复数增减（若启用v2），实体完整、无非意图干涉并实际接触。仅在轮廓/截面及真实装配接口均通过时收录；不引入工程荷载。
- CAD 使用 `SS_DSL_PLACE_PARAMETRIC` / `SS_DSL_EDIT_PARAMETRIC`，保持组 ID 与仍存在的成员句柄及位号，v2 增加新成员、减少成员需明确确认实际节点清单，禁止覆盖人工独立编辑；存续/待移除原形体必须通过 ACIS 克隆交集有容差的共同占据体积比较；包围盒和总体积相同不能代替形体核验，布尔失败一律回滚。原生声明接口的AABB分离筛选不是实际贴合；原生 CAD 实测接触状态与离线 Manifold 状态分别记录。规范见 `docs/DSL_PARAMETRIC_ASSEMBLY.md`。当前已离线验证 FHWA 格栅和 L2001 工业直梯 recipe。FHWA v2 支持横杆数量10–16（仍受净距限制），L2001 v1 数量固定。真机状态和可修改参数范围以对应文档为准；其他案例不可宣称具备该能力。

- B90：真实单道90°钢板折弯（明确内半径、厚度、共同弯轴长度、两翼独立多边形轮廓、独立贯孔及三轴空间旋转），具体契约和拒绝条件见 DRAWING_VALIDATION。只用明确几何入口，禁止用拼板、直角/折线近似、任意假弯曲半径或平板承载代替。此契约不支持变宽斜裁弯区、多折或弯区穿孔，不生成下料展开或工程合格证明。

案例库展示名称、文件名与标签只用功能/规格描述；真实项目、设计单位、客户、厂家与图号不作展示标题。来源、许可及尺寸依据仍独立准确记录，不得藉脱敏篡改来源。

斜翼缘型钢：目录 ISMC75/ISMC100/ISMC125/ISMC150/ISMC200 槽钢与 ISMB200/ISMB250 工字钢使用真实坡度及圆角；自定义规格须同时提供 FlangeSlopeDeg、RootRadiusMm、ToeRadiusMm、FlangeThicknessGaugeMm（见 resources/tapered-channel.md）。不能用平翼缘替代有坡度的实际型钢，也不能从单位质量反推未经证实的圆角。平翼缘热轧 H/I/C 已支持仅 RootRadiusMm 非零的真实根圆角（其余三参数为 0），可加工远离根圆角的恒厚平面；EN10365 的 IPE360/400/600、HEA700、HEB260/280/320/340 采用 [ArcelorMittal IPE](https://orangebook.arcelormittal.com/node/232) 与 [HE](https://orangebook.arcelormittal.com/index.php/node/16) 名义尺寸及实际根圆角；360UB50.7/44.7、250UB31.4、150PFC 为公开厂家名义规格。圆角冷弯 C/Z 的 LYS-* 系列采用明确R5、非等翼缘与卷边，只允许居中独立直杆及平面腹板孔槽；详见 resources/rounded-coldformed.md。

圆角矩形/方管：支持明确的内外角半径（同心均匀壁厚），不根据标准最大公差推断实际半径；详见 resources/rounded-tube.md。
- 圆管端部相贯：独立等径圆形空心支管可用 memberMachining="F,Start,主OD,x,y,z,dx,dy,dz"（支管自身截面滚转后局部 H/B/Z），每端至多一条，仅明确输入，不混用其他孔槽，仅单条F可与相反端不重叠斜切；见 DRAWING_VALIDATION。

### 明确几何原语（仅几何模式，不属于标准构件库）
- 任意三维工作面直线/圆弧封闭轮廓、实际圆孔、明确方向挤出及按源引用剪切：见 [PROFILE_EXTRUSION](references/PROFILE_EXTRUSION.md)。CAD Region 使用真圆弧/孔，Manifold 仅控制网格弦高；不默认补造孔位、端部或尺寸。
- 任意平面精确圆弧型材/圆管（含小角度竖向预拱）、光顺曲线段（`curveSegments`）、触轴封闭（`allowAxisTouch`）与多边形/圆管螺旋扫掠（`helixRiseMm`）：见 [PROFILE_REVOLUTION](references/PROFILE_REVOLUTION.md)。区分弯管内半径/中心半径和实际OD、壁厚；用实际几何弧长、体积、全局边界、相切面与实际干涉复核。
- 原生解析椭球封头（标准 2:1、高型封头及直边段，无折线棱纹）：见 [ELLIPSOIDAL_HEAD](references/ELLIPSOIDAL_HEAD.md)；大型球冠封头（直径放宽至 `20000 mm`）：见 [SPHERICAL_CAP](references/SPHERICAL_CAP.md)。
- 通用贴面布尔裁剪（`trimToHost`）、宿主内外壁侧向防装反约束（`hostConstraint`：`inner`/`outer`）、原生阵列/镜像（`pattern`：`polarArray`/`linearArray`/`mirror`）以及向量 `±1e-4` 容差归一化与精准字段报错：见 [ASSEMBLY_PATTERNS_AND_CONSTRAINTS](references/ASSEMBLY_PATTERNS_AND_CONSTRAINTS.md)。Python 工作台 `workbench/workbench/dsl.py` 已对齐支持 `pattern` 展开、`hostConstraint` 前置校验及 `trimToHost` 布尔贴面裁剪（保留严格正体积与 `overlap_tol=0.001` 门禁）。
- **防呆硬约束——禁止短接悬空与 CRLF 哈希漂移**：斜撑、弦杆、踏步及节点板之间必须真实贴合或通过 `startCutPitchDeg`/`endCutPitchDeg`、`trimToHost` 贴面裁剪，严禁留出数十毫米悬空短接；写入 `.dsl.json` / `.parameters.json` 一律使用 UTF-8 + LF（`newline="\n"`），避免 Windows CRLF 导致 `sourceSha256` 与字节级校验不一致。批量扫描推荐 `python tools/scan_dsl_connectivity.py dsl/ --jobs 6 --timeout 45 --json report.json`。
- 明确源几何可与既有受支持的独立杆、柱、板同一几何文件使用，但禁止自动连接与工程校核合格声明；显式几何只允许受限、源哈希绑定的整体 sidecar 槽位（见 PROFILE_EXTRUSION / PROFILE_REVOLUTION），默认严格复现源值并实际重建检验。原文件参数化可重建不等于已完成真实施工详图。
For metric perforated plates, see bounded `|G:x0,y0,d,px,py,nx,ny` circular and `|J:x0,y0,width,totalLength,angleDeg,px,py,nx,ny` slot-grid contracts in references/DRAWING_VALIDATION.md. These are actual through openings, never hidden fasteners.
浅角端切：等截面、中心对称的已验证方矩管/圆管/圆方钢/扁钢，非零真实法向切深0.001–1mm可用临时轴向余量补偿；余量只增加毛坯，不改变原成品切面/轴线/名义长度，截面积积分校验成品无余料。锥管、非对称或退化切线仍严格拒绝。

- 显式轮廓与 ThroughBolt 可共存，但后者仅引用已经证明真实孔、同轴夹持与座面的普通独立直杆/柱及明确平面 Polygon 钢板；不能引用显式原语、不能自动节点、不能整体侧车编辑 ThroughBolt。
- 独立 LinearSteelMember 已明确的 `endPointOffsetZ` 可用同一仿射 recipe 绑定实际毫米高差，默认须复现源值；禁止任意 options 或角度误作高差。大整体逐对真实检查，无隐藏抽样；CAD/工作台给出临时进度与取消，原图不覆盖。
For sourced explicit geometric details, read [PROFILE_EXTRUSION.md](references/PROFILE_EXTRUSION.md) for real ordered plane clips and actual through-leaf transverse drilling; [SPHERICAL_JOINT.md](references/SPHERICAL_JOINT.md) for a true bored sphere/spherical shell. These are geometry-only primitives, not structural calculation or guessed catalogue parts.
For real grating floors and stair treads use [WeldedGratingPanel](resources/welded-grating-panel.md); do not substitute a solid plate for open mesh.

- 固定源整体可使用明确的格栅标量绑定（gratingLengthMm / gratingWidthMm 等）或现有独立直杆/柱加工记录的 options.memberMachining[i].station（零基、无前导零，仅 H/S/R/N 真实既有加工记录，i≤999）。默认严格复现源值；禁止任意字段、插入加工、F 混用，ThroughBolt 侧车仍拒绝。每次真实重建并检查接触/干涉；SphericalJoint 只开放中心坐标绑定，不开放任意球参数。
- v1 仅可按明确原孔位、固定直径/节距、局部居中格点及有界矩形排除区定义 `holeArrays`（每组最多128候选、默认逐孔复现，禁止与逐孔绑定混搭）；现有独立水平同径垂直中心 `F,End` 可用 `options.memberMachining[i].fishmouthEndStation` 绑定，最终必须与新跨度一致，禁止通用字符串编辑。详见 [整体参数化约定](../../docs/DSL_PARAMETRIC_ASSEMBLY.md)，实际重建/干涉/接口验收均必需。

- 真实连续平面弯管及明确空间螺旋管（显式中心线R、真实切线、开口/封口及虚拟实心外包相贯切体）：`CircularTubePath`，详见 `references/CIRCULAR_TUBE_PATH.md`。只用于真实来源及独立几何校验，不虚构多件、不以静态网格替代原生。

- 显式已裁切型钢：参见 [ClippedSteelStock](references/CLIPPED_STEEL_STOCK.md)。只允许真实目录槽钢和已验证的闭合孔加工；端切必须由真实图纸保留平面提供。

- 受限世界坐标联动：[WORLD_FEATURE_BINDINGS.md](references/WORLD_FEATURE_BINDINGS.md)。移动有显式裁切面/横向钻孔的轮廓时必须为相关真实裁面点/孔中心提供明确毫米绑定；方向和目标身份不被任意改写，默认须复现源坐标，实际重建与干涉/接口验证不可省略。

- 球面薄壁封帽（浅拱/半球）：[SphericalCap](references/SPHERICAL_CAP.md)，真实球面壳及平面环形座；禁止用整球或圆柱代替。已知底径、拱高、壁厚与方向才可创建。
