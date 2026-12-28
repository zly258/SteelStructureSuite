# 构件 DSL 原生 CAD 批量测试

安装插件后在 CAD 命令行执行 `SS_DSL_BATCH_TEST`（与现有 DSL 命令一致，保持在 Ribbon 菜单中隐藏；不是独立 CLI）。选择 DSL JSON 文件夹，命令递归读取全部 JSON（包含子目录），逐个调用 **当前项目原生 DSL 解析、语义校验与参数润化、IR 编译、工程门禁，以及实际 CAD 构件/节点执行器**。

- 不使用独立 CLI，不自动修复或生成替代 DSL，不从原生默认构件代替 DSL。
- 严格限制：`mode=strict`、构造与工程规范审核不得关闭、禁止截面回退。门禁失败的文件明确记为 fail，不创建几何。空计划和不受支持的指令明确失败。
- 本阶段专用于原生参数化单构件/成套构件与节点 DSL；允许多个构件节点及它们之间的节点引用。不执行轴网、联动轴网、编组和成套组件拆分为独立杆件：这些需要额外文档级隔离，遇到即明确报告不支持，不伪造通过。
- 每次只测试用户选定的文件夹；每个文件使用全新侧数据库，执行器复用 `SS_DSL_APPLY` 的真实构件和节点逻辑，原有文件/活跃图纸不修改。参数记录使用同一 Xrecord 格式，但不写入活跃图纸的全局句柄缓存。
- 在源目录同级创建唯一 `DslNativeTest_时间戳_随机号` 文件夹，避免下次重复扫描测试报告。

## 输出

- `summary.csv`、`summary.json`：每个 DSL 源文件、SHA256、门禁统计、实际执行指令及实体数、总体体积/包络、干涉统计及错误；每完成一份即写入。
- `reports/*.json`：原生校验诊断、构件/节点门禁失败和告警、实际原生实体体积与包络、干涉对。
- `dwg/*.dwg`：原生 CAD 真实造型，附四个命名视图 SS_ISO / SS_TOP / SS_FRONT / SS_RIGHT。仅在执行并保存成功后产生；未通过门禁或执行失败不伪造默认模型。
- 递归测量节点块内的原生 Solid3d 并正确变换到世界坐标；检查实体数量、参数/节点记录实际回读、非空有限正体积和包围盒、ACIS 正体积相交。干涉异常及 2000 对精查上限均标记，不能等同于无干涉。正常连接处可能有工程允许的重叠，须人工复核。

`pass` = 当前文件的门禁与本批实际几何诊断未发现异常；`review` = 工程/几何警告、合理或不合理的正体积重叠、干涉运算未知等需检查；`fail` = 门禁、造型、记录回读、几何/保存错误。此报告不是设计或受力认证，不证明未被测量识别出的外形缺损不存在。

## English

Run `SS_DSL_BATCH_TEST` in CAD, select the folder containing component/connection DSL JSON files, and inspect the generated native DWGs and CSV/JSON reports. The command uses the production DSL parser, validator, compiler, strict engineering gate and native CAD component/connection executor. Each file runs in a separate database; unsupported document-level grid/group/decomposition operations fail explicitly. No source files or active drawing are modified. No CLI, substituted default component, or fake image is used.

## 无界面真机批量（AutoCAD Core Console / 自动化）

`SS_DSL_BATCH_TEST` 默认通过文件夹对话框选择源目录。自动化或 `accoreconsole` 场景可设置环境变量：

- `SSS_DSL_BATCH_TEST_DIR`：待测 DSL 目录（递归扫描 `*.json`），设置后跳过文件夹对话框。
- `SSS_DSL_BATCH_TEST_OUT`：可选，指定独立输出根目录；不设置时仍按规则在源目录同级生成 `DslNativeTest_时间戳_随机号`。

每个文件仍使用隔离侧数据库，不修改当前图纸；`accoreconsole` 下插件自动跳过 Ribbon/UI 初始化，仅注册原生命令。

## 真实图纸几何批量测试 / Drawing geometry regression

`SS_DSL_BATCH_GEOMETRY_TEST` 使用相同文件夹与隔离 CAD 几何执行路径；仅接受独立且明确的世界坐标钢板、线性杆及柱，拒绝默认替代和不支持的自动节点。保留源 strict 策略，报告 `EngineeringReviewStatus=NotEvaluated`，即使纯几何通过也为 review。DWG、实体参数、溯源以及后续详图保留未校核标记。原 `SS_DSL_BATCH_TEST` 的门禁逻辑不变。
