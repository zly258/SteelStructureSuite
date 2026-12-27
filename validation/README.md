# 最新 main 实测报告

源码基线 cfeeb8be08fd26c5979998ba60f10fff61a7383d（含本地合并修复）。此处仅放验证数据和日志，不属于 Skills。

- 当前源码导出的 schema 156/156 通过。
- 156 份 DSL；156 份原生严格门禁通过，0 份阻塞；156 张真实 DSL 四视图，156 份完成实际离线构建。
- 7299 个有效独立零件，42617 次交叠检查（31571 处正体积交叠，含设计接触及潜在干涉，必须工程复核；0 对未知）。
- 原交付中 25 个未移植类型已全部在独立工作台补齐原生配方；25 份失败 DSL 已按真实工程参数修复并通过严格门禁，未降低校验标准。钢箱梁 `wallThicknessMm` 已由 DSL 编译器映射到腹板厚度，双角钢屋架/钢筋桁架楼承板纳入桁架等效截面稳定性验算。
- 保冷管托已复刻最新 native 配方，31 个零件、0 个正体积交叠；裸管内孔检验通过。保留原生构件库 Y 轴约定。不是另建宿主管道。
- 图像统一由 Manifold 网格生成：1000×750 RGB、不透明、纯白底、统一着色、可见特征边线与轮廓、2× SSAA，共 156 张。`native_reference_images/` 仅保留原交付历史参考，不再充当任何 DSL 的验证结果。
- Python 11/11 单元测试通过；独立 GUI 自动发现 156 份 DSL 并加载保冷管托。
- 原生 headless DSL 门禁构建 0 error/0 warning。R23：0 error / 0 warning；R24：0 error / 0 warning；R25：0 error / 0 warning。
- Native 测试：`SteelStructureSuite.Tests  Total: 698, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0`。
- CAD/ACIS 真机未执行；本地仍需在 CAD 中执行 `SS_DSL_BATCH_TEST` 复核原生落图、四视图与 ACIS 几何。

详见 `results.csv`、根目录 `results.json`、`index.json`、`native_gate/`、`manifold/` 及根目录离线图鉴 `index.html`。
