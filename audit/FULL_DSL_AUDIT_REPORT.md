# SteelStructureSuite 全库 386 份 DSL 体检报告（v2.6.4）

- **基线提交**：`zly258/SteelStructureSuite` `main` `273958e8` + 本轮离线修复（未推送 GitHub 远程）
- **体检工具**：`skills/steelstructure-dsl/tools/dsl_validate.py`（已修复 `{area:F3}` → `{area:.3f}`）+ `workbench/dsl.py`（单文件 `12s` 子进程超时保护）
- **原则**：绝不弱化任何严格门禁；真实记录失败项，不伪造通过率。

## 1. 核心新案例（C51 / C52 / C53）双门禁复核

| 案例 | `dsl_validate.py` 修复前 | 修复后 | 实测 SHA-256（前12位） | 实体数 | 三角面数 | 连通性 / 重叠 |
| :--- | :--- | :--- | :--- | ---: | ---: | :--- |
| `C51` 立式钢储罐 | 8（`CONTOUR-CW`: 8） | **0** | `5f917e0241a3` | 72 | 216,392 | `comps=1 / iso=0 / ov=0 / skipped=0` |
| `C52` 卧式钢储罐 | 73（`CONTOUR-CW`: 6，`PARAM-BIND-DIFF`: 67，非法 `bindings`: 20） | **0** | `d106f85da190` | 85 | 262,400 | `comps=1 / iso=0 / ov=0 / skipped=0` |
| `C53` 拱顶钢储罐 | 65（`CONTOUR-CW`: 2，`PARAM-BIND-DIFF`: 63，非法 `bindings`: 18） | **0** | `a294eb617035` | 128 | 374,336 | `comps=1 / iso=0 / ov=0 / skipped=0` |

- `C51/C52/C53` 均已通过真实 `workbench/viewport.py`（2× SSAA）+ `manifold3d` 渲染与 4 视角肉眼复核，同名缩略图 PNG 及 `.parameters.json` `sourceSha256` 已同步。
- `SteelStructureSuite/Views/Controls/DslSchematic2DRenderer.cs` 中误用的 `seg.A / seg.B` 已全部修复为 `seg.P0 / seg.P1`。

## 2. 全库 386 份 DSL 静态校验（`dsl_validate.py`）

- **总文件数**：`386`（耗时 `0.27 s`）
- **静态校验通过**：`386 / 386`（`0` 处 `PARAM-BIND-DIFF`、`0` 处 `CONTOUR-CW`）

## 3. 全库 386 份 DSL 真实建模体检（`workbench/dsl.py`，12s 超时保护）

| 状态 | 数量 | 说明 |
| :--- | ---: | :--- |
| 构建未抛异常（`build_file` 完成） | **271** | 本次快速全量脚本仅统计无异常完成；单件严格连通性需逐件结合真机/高清渲染核验 |
| 构建异常（`build_exception`） | **102** | 全部为 `ValueError` 严格门禁拦截（见下表） |
| 超过 12s 超时（`timeout_12s`） | **13** | 复杂桁架桥/管廊/罐区总装，需单独分批处理 |

### `build_exception`（102 份）分类明细

- `91` 份：`ValueError: 参数化整体出现无效实体、求交未知、残缺或干涉`
- `6` 份：`ValueError: 参数化整体声明的接触未满足`
- `2` 份：`ValueError: 禁止弱化门禁：enforceEngineeringReview`
- `1` 份：`ValueError: default does not reproduce source coordinate`
- `1` 份：`ValueError: unknown or duplicate target`
- `1` 份：`ValueError: invalid affine term`

### `timeout_12s`（13 份）清单

1. `dsl/其他/02_管廊与桁架/066_A_Frame_Portal_Pipe_Rack.dsl.json`
2. `dsl/其他/02_管廊与桁架/069_Warren_Through_Truss_Bridge.dsl.json`
3. `dsl/其他/02_管廊与桁架/070_Pratt_Deck_Truss_Bridge.dsl.json`
4. `dsl/其他/02_管廊与桁架/071_Howe_Pony_Truss_Bridge.dsl.json`
5. `dsl/其他/02_管廊与桁架/072_Triangular_Space_Pipe_Truss_Bridge.dsl.json`
6. `dsl/其他/02_管廊与桁架/073_Through_Tied_Arch_Steel_Bridge.dsl.json`
7. `dsl/其他/02_管廊与桁架/075_Double_Chord_Heavy_Pipe_Bridge.dsl.json`
8. `dsl/其他/02_管廊与桁架/076_Modular_Bolted_Pipe_Bridge.dsl.json`
9. `dsl/其他/02_管廊与桁架/080_Box_Section_Long_Span_Pipe_Truss_Bridge.dsl.json`
10. `dsl/其他/03_平台与夹层/049_conveyor_side_walkway.dsl.json`
11. `dsl/其他/04_楼梯与过桥/032_Tank_Arc_Inspection_Stair.dsl.json`
12. `dsl/其他/06_工业区总成/101_TankFarm_Cluster_Assembly.dsl.json`
13. `dsl/国标图集/15J401_钢梯/03_螺旋梯与专用钢梯/03_中柱式螺旋钢梯_带顶部出口平台.dsl.json`

## 4. 后续治理建议（不弱化门禁）

- `91` 份干涉拦截旧件：优先对节点相贯/端接处接入 `workbench/workbench/member_end_cut.py`（`auto_cope_assembly_contacts`）并按图纸逐批核实；
- `6` 份接触未满足旧件 + `3` 份配方参数偏差旧件：核对原始几何坐标并同步 `.parameters.json`；
- `13` 份超时大型装配体：评估复用 `workbench/workbench/industrial_platform.py`（`IndustrialPlatformLadder`）参数化原语降低零散节点数。
