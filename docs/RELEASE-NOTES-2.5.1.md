[简体中文](#简体中文) | [English](#english)

## 简体中文

发布 **SteelStructureSuite 2.5.1**：新增**模型空间一键导出多页矢量 PDF**、**2D 钢板套料与按板厚 DXF 导出**、**共有参数批量编辑**与**多定尺混排/余料复用**；扩展多跨门式刚架、装置管廊及设备框架的逐跨自定义与算量，并完成模板参数保留、支吊架/管廊夹点及 SteelStructureDSL v1.0 选项透传等集中修复；同步发布 AutoCAD R23/R24/R25 与 ZWCAD 2026 版。

### 新增

- **模型空间一键导出矢量 PDF（`SS_EXPORT_PDF`）**：无需 Layout 与打印机驱动（`.pc3`/`.pc5`），自动识别模型空间图框（优先专用图框层）或支持框选区域，导出单文件多页或逐图拆分 PDF；支持中文（`STSong-Light` / `UniGB-UCS2-H`）、虚线/中心线、圆/圆弧/填充与 `Region` 炸开；批量出图新增 `ExportPdf`、`PdfOutputPath`、`PdfSplitPerSheet`，并将图纸目录与汇总材料表一并纳入导出页面。
- **2D 钢板套料与切割 DXF 导出（`SS_PLATE_NEST`）**：按板厚与材质分组排版（支持 90° 旋转、锯缝与边距），覆盖矩形横板、竖板及 `Polygon` 异形轮廓（按真实轮廓包围盒校验）；水槽/泥斗/三角堰/路径折板等非平板显式跳过并提示数量；按板厚分目录输出标准 AutoCAD 2000（`AC1015`）DXF 与汇总 CSV。
- **共有参数批量编辑（`SS_BATCH_EDIT`）**：多选参数化钢结构后，可一次性批量修改材质、Z 标高偏移、生根形式、管卡形式或柱脚形式。
- **多定尺混排与余料复用（`CuttingStockOptimizer`）**：支持 `StockLengthsMm` 多定尺候选组合与 `AvailableRemnants` 历史余料库存 Best-Fit 优先消耗，输出 `UsedRemnantCount`、`StockLengthBreakdown` 与实际主力定尺。
- **DSTV 装配划线与批量清单（`DstvNcExportService`）**：支持装配划线块（`SI`）、批量 `.nc1` 导出与汇总清单 CSV。
- **区域成套逐跨参数扩展**：`MultiSpanPortalFrame`、`IndustrialCorridorAssembly`（X 向）及 `EquipmentFrameAssembly`（X/Y 双向）支持逐跨跨距与逐跨截面，建模、算量与属性面板保持一致。
- **夹点直拖扩展**：水平矩形钢板支持长/宽边中点双方向直拖；8 类扩展工业支吊架按真实几何开放有效夹点。
- **DSL 独立发布与选项校验**：新增 `tools/Publish-DslCli.ps1`（`win-x64` 自包含单文件，型钢/螺栓 CSV 内嵌资源兜底，支持 `--version`）；补齐 `DSL-OPT-007` 至 `DSL-OPT-012` 校验及 `dsl-v1.0.schema.json` 全部 16 个 `options` 字段。

### 修复

- **管廊夹点轴向互换**：修正 `PipeRackAssembly` 在夹点显示与拖拽中 `Length`（X 向）与 `Span`（Y 向）互换的问题。
- **模板与放置记忆丢参**：完整往返保留全部 v2.5.0 及柱脚/楼梯/支吊架/钢板/螺栓字段；非横梁管卡类型默认 `PipeClampType.None`；`PlacementMemoryStore` 补齐 9 个扩展字段。
- **算量与三维不一致**：平台、管廊、走道桥、多跨门式刚架、装置管廊与设备框架算量均对齐逐段布局与截面；管廊层高判据统一为梁顶 `>= 1200 mm`（含容差），避免 3600 mm / 3 层等边界少建一层。
- **支吊架管卡默认值与异径多管错位**：横梁管卡限定为实际建模布置的 6 类支吊架；异径多管夹点与预览按逐管外径定位；中文逗号/分号分隔符解析与 DSL 保持一致。
- **MText 文本与材质路径净化**：PDF 导出修复 MText 无分号控制码漏出、超长格式串截断及堆叠文字正文丢失；钢板套料净化含 `/` 等特殊字符的材质文件名，DSTV 清单 CSV 增加引号转义。
- **DSL 选项透传与空心体告警**：补齐 `baseType`、`stairLayout`、`supportRoot`、`pipeClamp`、`pipeNominalDia`、`pipeCount` 全链路传递；空心圆柱/圆台布尔挖空失败时显式记录 `TraceWarning`。
- **ZWCAD 安装包命令清单**：`installer/SteelStructureSuite-Zwcad.iss` 同步至全部 **326** 个 `[CommandMethod]`，按需加载项 `LOADCTRLS` 调整为 `14`，并增加 `-SyncCommands` 校验。

### 变更

- 属性面板隐藏未实际消费的「Y 向分段」「管廊层数」字段；`DslCapabilityCatalogExporter` 改为动态读取程序集版本并刷新 `skills/steelstructure-dsl/` 快照。
- 预置底层纯规则/接口（**尚未接入宿主 UI**）：双拼截面多轮廓提取（`SectionSolidBuilder.GetProfileOuterLoops`）、2D 标签有界避让求解器（`DrawingLabelLayoutSolver`）、紧固件/焊材/造价深化规则（`TakeoffDeepeningRules`，已排除紧固件避免重复计价）及 Excel 可选深化工作表（`includeDeepeningSheet`）。
- XData 存储格式零改动，旧图与旧版模板 JSON 保持向后兼容。

### 质量校验

- AutoCAD R23（2019–2020）/ R24（2021–2024）/ R25（2025–2027）、ZWCAD 2026、`SteelStructureSuite.DslCli` 与 `SteelStructureSuite.Tests` 全部编译 **0 error**；35 个 XAML 资源检查通过。
- 单元测试：`feature/zwcad` 分支 **685 / 685** 通过（0 失败）；`main` 分支 **682 / 685** 通过（3 项为 `main` 不含 `installer/SteelStructureSuite-Zwcad.iss` 的 ZWCAD 安装脚本校验）。

### 发布产物与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.5.1-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.5.1.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | 绿色 Autodesk Bundle 压缩包 |
| `SteelStructureSuite-ZWCAD-2.5.1-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup 安装程序（ZWCAD 版） |

```text
f074f78a51944d0d07a3a62aaf551833a3f1e756b01a6ff9884f13e7e4ba8650  SteelStructureSuite-2.5.1-setup.exe
e063a7ee9de6dad3106c2ee8a109739d3712a6537f708b83228649ed04cb8074  SteelStructureSuite-bundle-2.5.1.zip
9397c871f6310edcb3aa1f6bbd50e2d057e3033389563dcfa24b138d79cfa6c1  SteelStructureSuite-ZWCAD-2.5.1-setup.exe
```

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v2.5.0...v2.5.1

---

## English

Releases **SteelStructureSuite 2.5.1**: adds **one-click ModelSpace vector PDF export**, **2D steel plate nesting with per-thickness DXF export**, **shared-parameter batch editing**, and **multi-stock cutting with remnant reuse**; extends per-bay customization and BOM alignment to multi-span portal frames, industrial corridors, and equipment frames; fixes template persistence, pipe support/pipe rack grips, and SteelStructureDSL v1.0 option forwarding; and ships matching AutoCAD R23/R24/R25 and ZWCAD 2026 builds.

### Added

- **One-click ModelSpace vector PDF export (`SS_EXPORT_PDF`)**: exports multi-page or split-per-sheet vector PDFs directly from ModelSpace without Layout tabs or plotter drivers (`.pc3`/`.pc5`), detecting sheet frames automatically (preferring dedicated frame layers) or accepting window selection; supports CJK (`STSong-Light` / `UniGB-UCS2-H`), dashed/center linetypes, circles/arcs/fills, and `Region` explosion; batch drawing adds `ExportPdf`, `PdfOutputPath`, and `PdfSplitPerSheet`, including Drawing Index and Summary BOM sheets.
- **2D steel plate nesting and cutting DXF export (`SS_PLATE_NEST`)**: groups parts by thickness and material (90° rotation, kerf, and edge margin); handles horizontal rectangles, vertical rectangles, and `Polygon` contours (validated by true contour bounding box), explicitly skipping and reporting non-flat folded/hopper/weir/path-extruded plates; exports per-thickness AutoCAD 2000 (`AC1015`) DXF files and a summary CSV.
- **Shared-parameter batch editing (`SS_BATCH_EDIT`)**: batch-updates Material, Z elevation offset, SupportRoot, PipeClamp, and BaseType across multi-selected parametric structures.
- **Multi-stock cutting and remnant reuse (`CuttingStockOptimizer`)**: adds `StockLengthsMm` and `AvailableRemnants` (Best-Fit remnant consumption), returning `UsedRemnantCount`, `StockLengthBreakdown`, and the dominant used bar length.
- **DSTV scribe lines and batch manifest (`DstvNcExportService`)**: adds `SI` scribe line blocks, batch `.nc1` export, and summary manifest CSV output.
- **Expanded per-bay zone specs**: enables per-bay lengths and sections for `MultiSpanPortalFrame`, `IndustrialCorridorAssembly` (X), and `EquipmentFrameAssembly` (X/Y), aligned across property panels, 3D modeling, and BOM takeoff.
- **Expanded grip editing**: adds X/Y edge-midpoint grips for horizontal rectangular steel plates and geometry-aligned grips for the 8 extended industrial pipe supports.
- **Standalone DSL publishing and option validation**: adds `tools/Publish-DslCli.ps1` (self-contained `win-x64` single-file build, embedded CSV fallback, `--version` fingerprint), `DSL-OPT-007` through `DSL-OPT-012` checks, and full 16-option `dsl-v1.0.schema.json`.

### Fixed

- **Pipe rack grip axis swap**: aligns `Length` (X) and `Span` (Y) across grip display, positioning, and dragging for `PipeRackAssembly`.
- **Template and placement memory data loss**: preserves all v2.5.0, column base, stair, pipe support, plate, and bolt fields; defaults non-beam-clamp `PipeClamp` fallback to `None`; persists all 9 extended fields in `PlacementMemoryStore`.
- **Takeoff vs. 3D discrepancies**: aligns platform, pipe rack, walkway bridge, multi-span portal frame, industrial corridor, and equipment frame BOM takeoff with per-bay layout and sections; unifies pipe rack tier checks on beam-top `>= 1200 mm` with tolerance.
- **Pipe support clamp defaults and multi-pipe alignment**: restricts beam-mounted clamps to the 6 supporting types, aligns heterogeneous multi-pipe clamp grips/previews, and accepts Chinese comma/semicolon delimiters matching DSL validation.
- **MText stripping and filename/CSV sanitization**: fixes semicolon-less MText control codes, >64-character format strings, and stacked fraction text in PDF export; sanitizes material names containing `/` in plate nesting DXF output; quotes CSV fields in DSTV manifests.
- **DSL forwarding and hollow-solid warnings**: wires `baseType`, `stairLayout`, `supportRoot`, `pipeClamp`, `pipeNominalDia`, and `pipeCount` end-to-end; logs `TraceWarning` on hollow cylinder/frustum boolean subtract failure.
- **ZWCAD installer command list**: syncs `installer/SteelStructureSuite-Zwcad.iss` with all **326** `[CommandMethod]` entries, updates `LOADCTRLS` to `14`, and adds `-SyncCommands` checks.

### Changed

- Hides unused `ZoneBaysYText` and `RackTierCount` fields in property panels; `DslCapabilityCatalogExporter` reads `suiteVersion` dynamically and refreshes `skills/steelstructure-dsl/`.
- Underlying pure rules/utilities added (**not yet exposed in host UI**): `SectionSolidBuilder.GetProfileOuterLoops`, `DrawingLabelLayoutSolver`, `TakeoffDeepeningRules` (excluding fasteners from steel tonnage/weld/cost to avoid double counting), and optional Excel deepening sheet (`includeDeepeningSheet`).
- XData storage format is unchanged; legacy drawings and template JSON files remain backward compatible.

### Quality

- AutoCAD R23 (2019–2020) / R24 (2021–2024) / R25 (2025–2027), ZWCAD 2026, `SteelStructureSuite.DslCli`, and `SteelStructureSuite.Tests` build with **0 errors**; 35 XAML resources checked.
- Unit tests: `feature/zwcad` **685 / 685** pass (0 failed); `main` **682 / 685** pass (3 ZWCAD installer checks fail solely because `installer/SteelStructureSuite-Zwcad.iss` is only on `feature/zwcad`).

### Release Assets

| File | Platform / Target | Note |
|---|---|---|
| `SteelStructureSuite-2.5.1-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Inno Setup installer |
| `SteelStructureSuite-bundle-2.5.1.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Portable Autodesk Bundle |
| `SteelStructureSuite-ZWCAD-2.5.1-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup installer (ZWCAD build) |

```text
f074f78a51944d0d07a3a62aaf551833a3f1e756b01a6ff9884f13e7e4ba8650  SteelStructureSuite-2.5.1-setup.exe
e063a7ee9de6dad3106c2ee8a109739d3712a6537f708b83228649ed04cb8074  SteelStructureSuite-bundle-2.5.1.zip
9397c871f6310edcb3aa1f6bbd50e2d057e3033389563dcfa24b138d79cfa6c1  SteelStructureSuite-ZWCAD-2.5.1-setup.exe
```

**Full changelog**: https://github.com/zly258/SteelStructureSuite/compare/v2.5.0...v2.5.1
