# 工程案例库 / Engineering case library

本库旧版 156 份默认生成 DSL 已全部移除。原生 156 类构件、51 类深化节点、标准型钢库、原生图录与 Skills 语法回归例不受影响。此目录用于真实、有实际用途且可公开分发的完整参数化成套案例，不使用重复默认模型填充。

`library-root.txt` 是内置库明确清单，每行一个相对于本目录的 .dsl.json 路径；注释以 # 开头。旧安装目录残留不会被当作本版内置 DSL。用户外部库仍可按目录加载，不受内置清单限制。

来源明确但尚未完成结构承载力复核的完整几何案例使用 `geometry-reference` 标签，说明几何参考边界，图库只保留“放置”与双击操作，统一独立几何预检及放置，直接选取插入点，CAD 明确标记未经工程校核。工程预检/工程放置仅通过独立命令执行。严格工程入口独立运行，不将该标签视为通过或改变门禁策略。

新增案例须包含可公开复用的来源或独立原创设计、BOM/零件号映射、真实尺寸、孔槽、截面方向、连接和干涉检查、实际渲染、原生门禁报告及版本哈希。离线几何通过不能等同原生 CAD 真机验证或结构承载能力认证。独立编写的参数化几何可依据公开技术样本中的功能性尺寸重建；只发布自有 DSL 和真实渲染，并注明来源、范围及未获原图再分发许可，不复制第三方图纸、图框、客户资料或原厂图像。名义接口仍需复核的条目额外标记 `nominal-interface-review`，保留实测未接触记录，禁止冒充制造验收。没有真实工程荷载时不自动填充或执行结构验算。

All 156 default-generated legacy DSL files have been removed, without removing native geometry capabilities, component illustrations, or syntax fixtures. Add useful independently reconstructed geometry references with documented provenance and a verified geometric scope. Never redistribute third-party source drawing files or artwork without permission. Source-dependent nominal fit-up issues remain explicitly marked for review. Do not invent loads for engineering review. The built-in catalog contains curated cases only; external user libraries remain supported. Add each accepted relative .dsl.json path to `library-root.txt`; keep its own thumbnail and validation report.

- [FHWA 619 14 ft 焊接钢格栅 A+B / Welded grid](industrial_grids/FHWA_619_14ft_Welded_Grid_Type_A_B.dsl.json) · [来源与验证 / Provenance and QA](../docs/dsl-cases/FHWA-619-grid/README.md)

- [工业直梯 L2001](industrial_access/Industrial_Access_Ladder_L2001.dsl.json) · [来源与验证](../docs/dsl-cases/industrial-access-l2001/README.md)
- [护笼直梯 149A](industrial_access/Caged_Access_Ladder_149A.dsl.json) · [来源、验证与接口复核](../docs/dsl-cases/caged-access-ladder-149a/README.md)
- [焊接工业框架 FR531](industrial_frames/Welded_Equipment_Frame_FR531.dsl.json) · [来源、验证与接口复核](../docs/dsl-cases/welded-equipment-frame-fr531/README.md)
- [Ponderosa 公路桥主跨钢桁架（名义主钢体系）](bridge_steel/Ponderosa_USFS_R16001_nominal_primary_steel.dsl.json) · [来源、历史截面与验证](../docs/dsl-cases/Ponderosa-R16001/README.md)

- [General Foundry LS1 纵向双角钢桁架（名义主钢体系）](industrial_trusses/GeneralFoundry_E2684_LS1_nominal.dsl.json) · [来源、历史截面与验证](../docs/dsl-cases/GeneralFoundry-LS1/README.md)
