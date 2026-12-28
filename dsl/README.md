# 工程案例库 / Engineering case library

本库旧版 156 份默认生成 DSL 已全部移除。原生 156 类构件、51 类深化节点、标准型钢库、原生图录与 Skills 语法回归例不受影响。此目录用于真实、有实际用途且可公开分发的完整参数化成套案例，不使用重复默认模型填充。

`library-root.txt` 是内置库明确清单，每行一个相对于本目录的 .dsl.json 路径；注释以 # 开头。旧安装目录残留不会被当作本版内置 DSL。用户外部库仍可按目录加载，不受内置清单限制。

新增案例须包含可公开复用的来源或独立原创设计、BOM/零件号映射、真实尺寸、孔槽、截面方向、连接和干涉检查、实际渲染、原生门禁报告及版本哈希。离线几何通过不能等同原生 CAD 真机验证或结构承载能力认证。第三方来源许可未确认的模型保留私有研究，不进入公开库。

All 156 default-generated legacy DSL files have been removed, without removing native geometry capabilities, component illustrations, or syntax fixtures. Add only useful verified assemblies with documented provenance and public redistribution rights. The built-in catalog is intentionally empty until such cases are accepted; external user libraries remain supported. Add each accepted relative .dsl.json path to `library-root.txt`; keep its own thumbnail and validation report.
