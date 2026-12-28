# AI 驱动的参数化钢结构建模

[English](AI-MODELING.en.md) · [快速上手](QUICKSTART.md)

## Skills 是什么
`skills/steelstructure-dsl/` 是 Agent 可阅读的 DSL 规范、真实能力和工作流程，不是独立 CAD 插件。AI 根据图纸和尺寸写 JSON，而不是编造 CAD API。一个 DSL 文件可包含可编辑的原生参数化构件、明确位置与关系；但由多件显式坐标组成的场景并不自动具备全局尺寸联动。修改尺寸必须同时更新受影响的几何与位置，并复核装配。

## 安装及使用环境
- 支持 Skills 的 Agent（例如本地支持 Skills 的 WorkBuddy、Codex、Claude 等）：从当前仓库复制整个 `skills/steelstructure-dsl/` 到该客户端配置的 Skills 目录，按客户端方式刷新或重新开启任务，确认可读到 `SKILL.md`。安装路径随客户端及版本而异。
- 通用 Agent 或网页任务模式（Gemini、豆包、DeepSeek 等）：如果没有 Skills 加载器，则把完整目录作为任务文件，至少提供 `SKILL.md`、`resources/`、`references/`。能否直接读压缩包、执行 Python 或返回下载文件取决于服务能力；不默认任何产品已经安装 Skill。
- Skill 不含 Python 环境、GUI 或 CAD 二进制；独立工作台安装在仓库根目录 `workbench/`。不能执行工具的 Agent 仍能写 DSL，后续在本地预览与 CAD 验证。

必读文件：[SKILL.md](../skills/steelstructure-dsl/SKILL.md)、[JSON schema](../skills/steelstructure-dsl/resources/dsl-v1.0.schema.json)、[能力索引](../skills/steelstructure-dsl/resources/capability-index.json)、[截面表](../skills/steelstructure-dsl/resources/catalog-sections.compact.json)、[螺栓表](../skills/steelstructure-dsl/resources/catalog-bolts.compact.json)、[用法](../skills/steelstructure-dsl/references/USAGE.md)、[图纸建模与验证](../skills/steelstructure-dsl/references/DRAWING_VALIDATION.md)。

## 实际最小教学案例
[下载 training-member.dsl.json](examples/training-member.dsl.json)。这是独立原创语法教学例，不属于内置精选图纸案例。1 根 ASTM A36、W8x18 型钢，长度 1000 mm，从世界原点沿 X 方向，截面居中。已通过 Manifold 分件几何检查：1 件有效正体积实体，包络约 1000 × 133.35 × 206.756 mm，无分件干涉。未做 CAD 真机或工程承载力认证。

打开 JSON 可看到 `dslVersion`、`metadata.units`、严格 `validationPolicy`、`structures` 中的类型、材料、位置、`geometry.span`、`sections.columnSection`、`options`。把 span 由 1000 改为 1500 并另存，重新验证长度和截面；不要把几何尺寸与世界位置混为一谈。源文件未指定荷载，不能据此宣称钢梁符合承载要求。

## 复制给 AI 的真实图纸建模提示词

> 你是 SteelStructureSuite 建模助手。先读 steelstructure-dsl 的 schema、capability-index、截面目录、用法及图纸验证规则。以我上传的图纸和 BOM 为唯一尺寸来源，先输出零件号、页码、原始尺寸及换算；不清楚的尺寸标出，不猜。只使用已有构件类型、截面和实际孔槽/端切能力。按真实构件做成套参数化 DSL，保留零件 ID、材质、截面、世界坐标及方向；能用原生复杂参数化类型时优先用它，不用实心块冒充型钢、孔与连接。无荷载时保留 geometry-reference 标记，不编造荷载，不关闭严格工程策略。生成 JSON 后在同一文件上循环检查、修复：实际 Manifold 重建、零件数量/BOM、包络、截面方向、孔槽、接触和干涉；检查轴测与必要剖切，多视图为诊断，最终只交付一张紧凑着色不透明带边线的轴测图。明确标记未支持、未验证与名义接口问题；输出 DSL、PNG、尺寸来源表和验证报告。CAD 真机单独运行几何测试；不得将网格验证写成 ACIS 或结构工程验收。

## 验证和落图
| 环节 | 使用方法 | 能证明什么 |
|---|---|---|
| 离线预览 | 工作台打开 DSL/目录，实际重建并检查截面、实体、视图；批量导出报告 | Manifold 离散网格及几何参考检查（不是精确 ACIS） |
| 原生几何 | `SS_DSL_CHECK_GEOMETRY` → `SS_DSL_APPLY_GEOMETRY`，或 `SS_DSL_BATCH_GEOMETRY_TEST` | 对受支持独立杆、柱、板的原生几何及实际 DWG 检查；标记未工程校核 |
| 工程门禁 | 导入真实荷载及工程条件后用 `SS_DSL_DRYRUN`，通过后 `SS_DSL_APPLY`；批量 `SS_DSL_BATCH_TEST` | 程序的工程复核及 CAD 原生执行；不能取代项目审查 |

普通图库只做几何预检，不会自动填入虚构工程荷载。编组不等于全局参数联动；离线工作台不能保证所有原生节点、轴网、联动构件及复杂加工都可预览，对不支持的能力应明确停止而不是替换模型。

## 精选图纸案例与来源
根目录 [dsl/](../dsl/README.md) 的 [清单](../dsl/library-root.txt) 决定内置图库。6 套成套几何参考共 324 件：焊接格栅35件、L2001 工业直梯16件、149A 护笼直梯51件、FR531 工业框架58件、Ponderosa 桥主钢体系147件、LS1 纵向双角钢桁架17件。桥案例只覆盖名义主钢体系；护笼梯和框架存在已记录的名义接口待复核。原图不随库分发，来源与验证见每个案例记录。无需大量重复原生构件默认 DSL 填充库。

维护个人案例时，按分类放置 DSL 与同名 PNG，图库选择该目录。更新 DSL 后必须重新生成图片和验证报告，不能复用旧结果。工程校核、几何验证和源资料授权分别记录。
