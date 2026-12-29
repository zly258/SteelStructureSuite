# 工程案例库 / Engineering case library

本库旧版 156 份默认生成 DSL 已全部移除。原生 156 类构件、51 类深化节点、标准型钢库、原生图录与 Skills 语法回归例不受影响。此目录用于真实、有实际用途且可公开分发的完整参数化成套案例，不使用重复默认模型填充。

案例显示名、文件名和浏览标签统一使用构件功能和规格，不显示项目、单位、客户或图号；来源、许可与真实尺寸依据留在独立来源与验证文档中，不因脱敏改变几何或伪造权限。

`library-root.txt` 是内置库明确清单，每行一个相对于本目录的 .dsl.json 路径；注释以 # 开头。旧安装目录残留不会被当作本版内置 DSL。用户外部库仍可按目录加载，不受内置清单限制。

来源明确但尚未完成结构承载力复核的完整几何案例使用 `geometry-reference` 标签，说明几何参考边界，图库只保留“放置”与双击操作，统一独立几何预检及放置，直接选取插入点，CAD 明确标记未经工程校核。工程预检/工程放置仅通过独立命令执行。严格工程入口独立运行，不将该标签视为通过或改变门禁策略。

新增案例须包含可公开复用的来源或独立原创设计、BOM/零件号映射、真实尺寸、孔槽、截面方向、连接和干涉检查、实际渲染、原生门禁报告及版本哈希。离线几何通过不能等同原生 CAD 真机验证或结构承载能力认证。独立编写的参数化几何可依据公开技术样本中的功能性尺寸重建；只发布自有 DSL 和真实渲染，并注明来源、范围及未获原图再分发许可，不复制第三方图纸、图框、客户资料或原厂图像。名义接口仍需复核的条目额外标记 `nominal-interface-review`，保留实测未接触记录，禁止冒充制造验收。没有真实工程荷载时不自动填充或执行结构验算。

All 156 default-generated legacy DSL files have been removed, without removing native geometry capabilities, component illustrations, or syntax fixtures. Add useful independently reconstructed geometry references with documented provenance and a verified geometric scope. Never redistribute third-party source drawing files or artwork without permission. Source-dependent nominal fit-up issues remain explicitly marked for review. Do not invent loads for engineering review. The built-in catalog contains curated cases only; external user libraries remain supported. Add each accepted relative .dsl.json path to `library-root.txt`; keep its own thumbnail and validation report.


- [工业直梯（16件）](industrial_access/Vertical_Access_Ladder_16Parts.dsl.json) · [来源与验证](../docs/dsl-cases/vertical-access-ladder-16-parts/README.md)
- [护笼工业直梯（51件）](industrial_access/Caged_Access_Ladder_51Parts.dsl.json) · [来源、验证与接口复核](../docs/dsl-cases/caged-access-ladder-51-parts/README.md)
- [钢桁架桥主钢体系（147件）](bridge_steel/Parker_Pony_Truss_Primary_Steel.dsl.json) · [来源、历史截面与验证](../docs/dsl-cases/parker-pony-truss-primary-steel/README.md)


简单历史几何案例已移至工作台回归测试夹具，不随产品案例库展示或安装。保留原始几何、参数与验证记录；不计入现有可展示案例。


## 批次案例（2026-12-29 新增，001–110 + 全厂区总成）

- [batch1 工业直梯与斜梯 (001–020)](batch1_ladders_001_020/)
- [batch2 工业钢梯与管桥过街 (021–040)](batch2_stairs_crossovers_021_040/)
- [batch3 平台与夹层 (041–060)](batch3_platforms_mezzanines_041_060/)
- [batch4 工业管廊、桁架桥与栈桥 (061–080)](batch4_piperacks_trusses_061_080/)
- [batch5 门式刚架、化工框架与塔架 (081–100)](batch5_frames_towers_081_100/)
- [batch6 重工业区域总成 (101–105)](batch6_industrial_zones_101_105/)
- [batch7 多层工艺塔架 (106–110)](batch7_process_towers_106_110/)
- [全厂区多子系统总成（870件）](full_plant_zone_complex/)

以上 111 例均为 Manifold 离线重建的参数化 `geometry-reference` 几何参考案例（无真实工程荷载，不自动填充结构验算），已登记 `library-root.txt`，缩略图为各批次交付的真实渲染预览。基线提交 bf6289d、逐案 SHA256 与 v1/v2 参数化配方通过记录见各交付包 manifest（离线验证，不随库分发）。

AutoCAD 2026 真机验证（v2.6.0 插件）：`SS_DSL_BATCH_TEST` 严格工程门禁 3 pass / 4 review / 107 fail（fail 为无荷载几何参考被按设计拒绝）；`SS_DSL_BATCH_GEOMETRY_TEST` 几何门禁 56 review（产出 63 份原生 DWG）/ 58 fail（plateShapeMode 轮廓未明确、geometry.span 字段不支持，需按能力清单修订参数后复测）。真机报告与 DWG 存于 `_tmptest/DslNativeTest_out`、`_tmptest/DslGeoTest_out`。
