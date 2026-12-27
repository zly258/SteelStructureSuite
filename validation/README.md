# 最新 main 实测报告

源码基线 cfeeb8be08fd26c5979998ba60f10fff61a7383d（含本地合并修复）。此处仅放验证数据和日志，不属于 Skills。

## 离线门禁与 Manifold 检查

- 当前源码导出的 schema 156/156 通过。
- 156 份 DSL；156 份原生严格门禁通过，0 份阻塞；156 张真实 DSL 四视图，156 份完成实际离线构建。
- 7299 个有效独立零件，42617 次交叠检查（31577 处正体积交叠，含设计接触及潜在干涉，必须工程复核；0 对未知）。
- 原交付中 25 个未移植类型已全部在独立工作台补齐原生配方；25 份失败 DSL 已按真实工程参数修复并通过严格门禁，未降低校验标准。钢箱梁 `wallThicknessMm` 已由 DSL 编译器映射到腹板厚度，双角钢屋架/钢筋桁架楼承板纳入桁架等效截面稳定性验算。
- 已按原生 `CurveSweepService` 补齐 Manifold 扫掠路径无扭转截面框架和圆弧重采样；真机对比后螺旋型钢、圆形平台、储罐栏杆、VesselSupport/PipeShoeSupport 等包络已对齐到约 0–1mm。
- 保冷管托已复刻最新 native 配方，31 个零件、0 个正体积交叠；裸管内孔检验通过。保留原生构件库 Y 轴约定。不是另建宿主管道。
- 图像统一由 Manifold 网格生成：1000×750 RGB、不透明、纯白底、统一着色、可见特征边线与轮廓、2× SSAA，共 156 张。`native_reference_images/` 仅保留原交付历史参考，不再充当任何 DSL 的验证结果。
- Python 11/11 单元测试通过；独立 GUI 自动发现 156 份 DSL 并加载保冷管托。
- Native 测试：`SteelStructureSuite.Tests  Total: 698, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0`。
- R23/R24/R25：0 error / 0 warning。

## AutoCAD 2026 真机批量测试

- 环境：AutoCAD 2026 Core Console `W.60.0.0`，通过 `SS_DSL_BATCH_TEST` 执行；`accoreconsole` 下跳过 Ribbon/UI 初始化，支持 `SSS_DSL_BATCH_TEST_DIR` / `SSS_DSL_BATCH_TEST_OUT` 自动化目录参数。
- 结果：156/156 完成，`pass=52 / review=104 / fail=0`；全部门禁失败为 0、构建告警为 0、无效实体为 0、非实体为 0，156 份均生成真实 DWG 与报告。详见 `cad_autocad2026_summary.csv`、`cad_autocad2026_summary.json`、`cad_autocad2026_batch.log`。
- review 原因：48 例工程门禁/构造警告知情提示、正体积设计接触干涉，与 5 例超 2000 对交叠预算截断（`052_SpaceGridTruss`、`096_DiagonalSquarePyramidGrid`、`137_TubularTransmissionTower500kV`、`138_SubstationGantry500kV`、`153_RebarTrussDeckUnit`）需工程人工复核，不是几何构建失败。
- 真机与 Manifold 包络对比：153/156 份差异 ≤1mm；残余差异为 `059_SteelSiloHopper` 294.8mm（顶盖锥台高度 1.7%，ACIS `CreateFrustum` 实际外形与公式不同）、`010_SpiralStair` 2.63mm、`015_VesselSupport` 1.16mm。
- DslCli 已按要求移除；Skills 以独立 Python + Manifold 工作台作为离线视觉核验，真机以 CAD `SS_DSL_BATCH_TEST` 为准。

详见 `results.csv`、根目录 `results.json`、`index.json`、`native_gate/`、`manifold/` 及根目录离线图鉴 `index.html`。
