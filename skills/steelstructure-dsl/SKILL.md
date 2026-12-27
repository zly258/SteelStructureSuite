---
name: steelstructure-dsl
description: 根据 SteelStructureSuite 原生 DSL 1.0 规范生成、检查和修复参数化钢结构构件与节点，使用真实能力清单、标准截面与工程校核；配合独立 Manifold 工作台可视预览，通过 CAD 原生命令严格门禁与真机落图。
---
# SteelStructureSuite DSL

基线：SteelStructureSuite main cfeeb8be08fd26c5979998ba60f10fff61a7383d（v2.5.1）。本目录只包含规范、定义、用法、参考和少量示例；独立 GUI 在仓库根目录 workbench/，全量样例在 dsl/，验证输出在 validation/ 和 images/。

## 先读
- resources/dsl-v1.0.schema.json：JSON 结构与字段，来自当前原生能力导出器。
- resources/capability-index.json：156 种原生构件、51 种深化节点及能力边界。
- resources/catalog-sections.compact.json：544 条标准型钢；resources/catalog-bolts.compact.json：22 条螺栓目录。
- resources/example*.dsl.json：原生语法案例。完整参数化构件集合另见 dsl/。不要把例子当施工设计。

## 工作流程
1. 核对构件类型、实际用途、装配关系、单位（mm、度、kN）和来源尺寸。只用能力清单中已定义类型与真实截面代号。
2. 按 schema 创建或精确修改 DSL JSON，dslVersion 固定为 1.0.0。默认 strict，enforceConstructionBounds=true，enforceEngineeringReview=true，allowSectionFallback=false。无源依据的荷载和尺寸不要冒充真实工程参数。
3. 用独立 GUI 打开实际 DSL 或目录，直接从 DSL 重建 Manifold，检查几何和四视图。不要把普通原生图库图片或静态示意当作对应 DSL 的验证。
4. 检查零件数量/角色、真实孔槽、夹持方向、尺寸包络、正体积实体、分件交叠、装配连接和必要剖切。发现失效或不支持时明确记录；同一 DSL 修正后重建。
5. CAD 使用 SS_DSL_DRYRUN 检查原生语义和工程门禁；单件使用 SS_DSL_APPLY；批量用 SS_DSL_BATCH_TEST 对 DSL 目录逐份执行并查看 DWG/报告。严格失败不得绕过；CAD 真机与 Manifold 离线检查相互独立。
6. 增量改图使用 SS_DSL_EXPORT_SELECTION 导出现状，再修改同一 DSL，用 SS_DSL_APPLY 更新；不直接修改 XData、句柄或旧存储格式。

## 约束
- 禁止虚构类型、截面、螺栓或尺寸，禁止用默认模型代替出错 DSL。
- 工程门禁失败时先读原始诊断，修改有工程依据的真实输入，不降低荷载或关闭策略只为通过。
- 只有实际原生门禁允许执行、且真机造型和几何/视觉复核通过，才能报告对应层级结果。Manifold 网格有效不等于 ACIS 几何或工程认证。
- 现有离线工作台覆盖 156 类单一原生构件的实际 DSL 几何；不支持独立节点、轴网、编组、独立杆件分解、自定义逐段跨距及部分几何选项。对不支持的 DSL 明确报错，仍可在 CAD 使用原生流程。
- 输出着色、不透明、白底、可见特征边/轮廓线、2×抗锯齿。不得显示无意义的三角网格线；不得降低几何精度换取出图速度。
- 原生严格校验与源版本、DSL 文件 SHA256 相关。任一修改必须重新核验；旧报告不是新的证明。

## CAD 命令
SS_DSL_APPLY（落图/增量更新）、SS_DSL_DRYRUN（只检查）、SS_DSL_EXPORT_CAP（导出能力）、SS_DSL_EXPORT_SELECTION（导出选中模型）、SS_DSL_BATCH_TEST（应用本交付的插件补丁后可用，隔离数据库批量原生测试）。
完整语法、限制和真机操作见 references/USAGE.md。离线视觉核验使用仓库根目录 workbench/ 的 Python + Manifold 复刻；原生落图与批量真机核验使用 CAD 命令 SS_DSL_BATCH_TEST，不依赖独立命令行工具。
