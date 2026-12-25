[简体中文](#简体中文) | [English](#english)

## 简体中文

发布 **SteelStructureSuite 2.5.1**：在原有模板、算量、支吊架、启动提示、ZWCAD 打包与 DSL 完善的基础上，合入**模型空间一键导出多页矢量 PDF**、**2D 钢板套料与按板厚 DXF 导出**、**共有参数批量编辑**、**多定尺混排与余料复用**、**3 类组合体逐跨算量对齐**及**支吊架/管廊夹点修正**；同步发布 AutoCAD R23/R24/R25 与 ZWCAD 2026 双宿主产物。

### 新增

- **模型空间一键导出矢量 PDF（`SS_EXPORT_PDF`）**：无需 Layout 与打印机驱动（`.pc3`/`.pc5`），自动识别模型空间图框（优先专用图框层，`VISIBLE` 仅作回退）或支持用户框选区域，导出单文件多页或逐图拆分的矢量 PDF；支持中文（`STSong-Light` / `UniGB-UCS2-H`）、虚线/中心线、圆/圆弧/填充及 `Region` 炸开；批量出图新增 `ExportPdf`、`PdfOutputPath`、`PdfSplitPerSheet` 选项，并将图纸目录与汇总材料表一并纳入导出页面。
- **2D 钢板套料与切割 DXF 导出（`SS_PLATE_NEST`）**：按板厚与材质自动分组排版（支持 90° 旋转、锯缝与边距），矩形横板（`Length×Span`）、竖板（`Height×Span`）及 `Polygon` 异形板（按真实轮廓包围盒校验）均可直接套料；水槽/泥斗/三角堰/路径折板等非平板显式跳过并提示数量。按板厚分目录输出标准 AutoCAD 2000（`AC1015`）DXF（含完整句柄、`AcDb*` 子类标记及最小合法对象图，`ANSI_936`/GBK 编码）与汇总 CSV；材质名自动净化以防斜杠路径异常。
- **共有参数命令行批量编辑（`SS_BATCH_EDIT`）**：多选参数化钢结构后，可一次性批量修改材质、Z 标高偏移、生根形式、管卡形式或柱脚形式。
- **型钢定尺套材多定尺混排与余料复用（`CuttingStockOptimizer`）**：新增 `StockLengthsMm` 多定尺候选组合与 `AvailableRemnants` 历史余料库存 Best-Fit 优先消耗，输出 `UsedRemnantCount`、`StockLengthBreakdown` 与实际主力定尺 `StockLengthMm`。
- **DSTV 数控导出增强（`DstvNcExportService`）**：支持装配划线块（`SI`）与批量导出 `.nc1` 文件映射及汇总清单 CSV（全字符串字段按 RFC 4180 转义）。
- **区域成套逐跨参数扩展**：`MultiSpanPortalFrame`、`IndustrialCorridorAssembly`（X 向）及 `EquipmentFrameAssembly`（X/Y 双向）统一接入逐跨跨距与逐跨截面，三维建模、算量（`ZoneAssemblyTakeoffRules`）与属性面板保持一致。
- **夹点直拖扩展**：水平矩形钢板开放长/宽边中点双方向直拖；8 类扩展工业支吊架按真实几何开放有效夹点（底板型四类支持半宽/半长对称缩放，立管管夹支持耳板对称宽度与高度，弹簧吊架仅留高度，刚性拉撑仅留 `+X` 长度）。
- **统一启动更新检查与每周赞助提示**：集成后台 GitHub Release 检查、每周赞助提醒节流与开关配置，更新关于窗口支付宝二维码展示并改用 Win32 屏幕工作区居中（兼容高 DPI 与多显示器，`4aad62e`、`f1ec315`、`b90c90a`、`c22a1d0`、`68034a3`）。
- **Gitee 镜像与文档拆分**：补充 Gitee 镜像入口，并将命令速查与编译打包说明从主 README 拆分独立（`641e46c`、`aabd783`、`521b4d3`）。
- **`DslCli` 独立发布脚本与 DSL 补齐**：新增 `tools/Publish-DslCli.ps1`（`win-x64` 自包含单文件，默认输出至仓库外 `%LOCALAPPDATA%\SteelStructureSuite\DslCli\`），型钢/螺栓 CSV 内嵌资源兜底并支持 `--version`（含 SHA-256）；补齐 `DSL-OPT-007` 至 `DSL-OPT-012` 校验与 `dsl-v1.0.schema.json` 全部 16 个 `options` 字段。
- **底层预置能力（尚未接入宿主 UI）**：已就绪双拼截面多轮廓提取（`SectionSolidBuilder.GetProfileOuterLoops`）、2D 标签有界防重叠求解器（`DrawingLabelLayoutSolver`，含固定框区间重排保证 0 重叠）、紧固件/焊材/造价深化规则（`TakeoffDeepeningRules`，已排除紧固件避免重复计价）及 Excel 可选动态页签深化表（`includeDeepeningSheet`）。

### 变更

- **统一算量与支吊架纯领域规则**：抽取 `ZoneAssemblyTakeoffRules` 与 `PipeSupportPanelRules`，三维建模、算量、夹点、预览与属性面板共用唯一事实来源；`StructureEditWindow` 隐藏未实际消费的「Y 向分段」「管廊层数」字段。
- **能力清单版本号单一来源**：`DslCapabilityCatalogExporter` 动态读取程序集版本（`2.5.1`），移除硬编码 `"2.4.0"`，刷新 `skills/steelstructure-dsl/` 快照与文档。
- **ZWCAD 按需加载注册项**：`installer/SteelStructureSuite-Zwcad.iss` 与 `tools/Publish-Zwcad.ps1` 中 `LOADCTRLS` 调整为 `14`，并增加命令清单一致性校验（`-SyncCommands`）。

### 修复

- **管廊夹点轴向互换**：修正 `PipeRackAssembly` 在 `GetGripPoints`、`ComputeGripPositionsForParams` 与 `ApplyGripMove` 中 `Length`（X 向）与 `Span`（Y 向）互换的问题。
- **MText 控制码清洗**：`ModelSpacePdfExporter.StripMTextCodes` 修复无分号控制码（`\L`/`\l`/`\O`/`\o`/`\K`/`\k`/`\X`/`\~`）漏出、>64 字符格式串截断漏出及 `\S...;` 堆叠文字正文丢失问题。
- **模板与放置记忆丢参**：`StructureTemplateStore` 与 `AssemblyTemplate` 完整往返保留全部 v2.5.0 及柱脚/楼梯/支吊架/钢板/螺栓字段，非横梁管卡类型回退默认改为 `PipeClampType.None`（与 `PipeSupportPanelRules.SupportsBeamClamp` 一致）；`PlacementMemoryStore` 补齐 9 个扩展字段；模板库支持 `SetStoragePathOverride` 隔离路径。
- **算量与三维不一致**：平台、管廊、走道桥、多跨门式刚架、装置管廊及设备框架算量均对齐逐段布局与截面；管廊层高判据统一为梁顶 `>= 1200 mm`（含容差），避免 3600 mm / 3 层等边界少建一层。
- **支吊架管卡默认值与中文分隔符**：横梁管卡限定为实际建模布置的 6 类支吊架；异径多管夹点与预览按逐管外径定位；`ParsePipeSpecs`、`ParseRackBaySpacings`、`ParsePipeSpacings` 支持中文逗号/分号。
- **DSL 选项透传与空心体告警**：补齐 `baseType`、`stairLayout`、`supportRoot`、`pipeClamp`、`pipeNominalDia`、`pipeCount` 全链路传递；`Extended3DSolidBuilders` 空心圆柱/圆台布尔挖空失败时显式记录 `TraceWarning`。
- **安装包与启动提示稳健性**：`installer/SteelStructureSuite-Zwcad.iss` 同步至全部 **326** 个 `[CommandMethod]`；双宿主安装包均打包 `Resources/alipay_qr.png`（`86ea6b9`、`ee291a1`）；`StartupNotice.Core.cs` 状态写入改用唯一临时文件与 `File.Replace` 原子替换（短重试）；`AboutWindow` 增加关窗保护并统一版本显示。

### 升级说明

- 旧图与旧版模板 JSON 保持向后兼容，XData 存储格式零改动。
- 如使用外部 `skills/steelstructure-dsl/` 副本请同步刷新；如需独立 CLI 可执行文件，请在联网终端运行 `pwsh tools/Publish-DslCli.ps1`。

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

Releases **SteelStructureSuite 2.5.1**: builds on the template, takeoff, pipe support, startup notice, ZWCAD packaging, and DSL fixes with **one-click ModelSpace vector PDF export**, **2D steel plate nesting and per-thickness DXF output**, **shared-parameter batch editing**, **multi-stock cutting with remnant reuse**, **per-bay takeoff alignment for 3 additional assemblies**, and **pipe rack / extended pipe support grip fixes**. Ships matching AutoCAD R23/R24/R25 and ZWCAD 2026 artifacts.

### Added

- **One-click ModelSpace vector PDF export (`SS_EXPORT_PDF`)**: exports multi-page or split-per-sheet vector PDFs directly from ModelSpace without Layout tabs or plotter drivers (`.pc3`/`.pc5`); detects sheet frames automatically (preferring dedicated frame layers with `VISIBLE` as fallback) or accepts window selection; supports CJK (`STSong-Light` / `UniGB-UCS2-H`), dashed/center linetypes, circles/arcs/fills, and `Region` explosion. Batch drawing gains `ExportPdf`, `PdfOutputPath`, and `PdfSplitPerSheet`, including Drawing Index and Summary BOM sheets in the PDF.
- **2D steel plate nesting and cutting DXF package (`SS_PLATE_NEST`)**: groups parts by thickness and material (90° rotation, kerf, and edge margin); handles horizontal rectangles (`Length×Span`), vertical rectangles (`Height×Span`), and `Polygon` contours (validated by true contour bounding box), while explicitly skipping and reporting non-flat folded/hopper/weir/path-extruded plates. Exports per-thickness AutoCAD 2000 (`AC1015`) DXF files (full handle graph, `AcDb*` subclass markers, `ANSI_936`/GBK encoding) and a summary CSV with filename sanitization for materials containing `/`.
- **Shared-parameter batch editing (`SS_BATCH_EDIT`)**: command-line batch update for Material, Z elevation offset, SupportRoot, PipeClamp, and BaseType across multi-selected parametric structures.
- **Multi-stock cutting optimization and remnant reuse (`CuttingStockOptimizer`)**: adds `StockLengthsMm` and `AvailableRemnants` (Best-Fit remnant consumption), returning `UsedRemnantCount`, `StockLengthBreakdown`, and the dominant used bar length in `StockLengthMm`.
- **DSTV `.nc1` scribe lines and batch manifest (`DstvNcExportService`)**: adds `SI` scribe line block output and `BuildBatchNc1Package` with RFC 4180 CSV escaping.
- **Expanded per-bay zone specs**: enables `ZoneBaysXText` for `MultiSpanPortalFrame` and `IndustrialCorridorAssembly`, and both X/Y for `EquipmentFrameAssembly`, aligned across property panels, 3D modeling, and BOM takeoff (`ZoneAssemblyTakeoffRules`).
- **Expanded grip editing**: adds X/Y edge-midpoint grips for horizontal rectangular steel plates and geometry-accurate grips for the 8 extended industrial pipe supports (symmetric half-width/half-length for 4 baseplate supports, symmetric ears + height for riser clamps, height-only for spring hangers, `+X` length-only for sway brace snubbers).
- **Unified startup update check and weekly sponsor notice**: integrates background GitHub release checking, weekly sponsor reminder throttling, user preference toggles, and an updated About window with Alipay QR code and Win32 screen-centered positioning (`4aad62e`, `f1ec315`, `b90c90a`, `c22a1d0`, `68034a3`).
- **Gitee mirror and split documentation**: adds Gitee mirror links and splits command reference and build/packaging guides out of the root README (`641e46c`, `aabd783`, `521b4d3`).
- **Standalone `DslCli` publishing and DSL validation**: adds `tools/Publish-DslCli.ps1` (self-contained single-file `win-x64`, outside-repo default `%LOCALAPPDATA%\SteelStructureSuite\DslCli\`), embedded CSV fallback, `--version` with SHA-256, `DSL-OPT-007` through `DSL-OPT-012` checks, and full 16-option `dsl-v1.0.schema.json`.
- **Underlying ready-to-wire utilities (not yet exposed in host UI)**: adds `SectionSolidBuilder.GetProfileOuterLoops`, `DrawingLabelLayoutSolver` (with bounded free-interval packing for zero overlaps around fixed boxes), `TakeoffDeepeningRules` (excluding fasteners from steel tonnage/weld/cost to avoid double counting), and optional dynamic-numbered Excel deepening sheet (`includeDeepeningSheet`).

### Changed

- **Unified pure-domain takeoff and pipe support rules**: extracts `ZoneAssemblyTakeoffRules` and `PipeSupportPanelRules` as the single source of truth; `StructureEditWindow` hides unused `ZoneBaysYText` and `RackTierCount` fields.
- **Single-source capability version**: `DslCapabilityCatalogExporter` reads `suiteVersion` from assembly metadata (`2.5.1`) and refreshes `skills/steelstructure-dsl/`.
- **ZWCAD demand-loading registration**: updates `LOADCTRLS` from `13` to `14` in `installer/SteelStructureSuite-Zwcad.iss` and `tools/Publish-Zwcad.ps1`, with `-SyncCommands` verification.

### Fixed

- **Pipe rack grip axis swap**: aligns `Length` (X) and `Span` (Y) across `GetGripPoints`, `ComputeGripPositionsForParams`, and `ApplyGripMove`.
- **MText control code stripping**: `ModelSpacePdfExporter.StripMTextCodes` handles semicolon-less toggles (`\L`/`\l`/`\O`/`\o`/`\K`/`\k`/`\X`/`\~`), removes the 64-character cap, and preserves `\S...;` stacked fraction text.
- **Template and placement memory data loss**: preserves all v2.5.0, column base, stair, pipe support, plate, and bolt fields; defaults non-beam-clamp `PipeClamp` fallback to `None`; persists all 9 v2.5.0 fields in `PlacementMemoryStore`; adds `SetStoragePathOverride` for isolated template testing.
- **Takeoff vs. 3D discrepancies**: aligns platform, pipe rack, walkway bridge, multi-span portal frame, industrial corridor, and equipment frame BOM takeoff with per-bay layout and sections; unifies pipe rack tier checks on beam-top `>= 1200 mm`.
- **Pipe support clamp defaults and Chinese punctuation**: limits beam-mounted clamps to the 6 supporting types, aligns heterogeneous multi-pipe clamp grips/previews, and accepts Chinese comma/semicolon delimiters in `ParsePipeSpecs`, `ParseRackBaySpacings`, and `ParsePipeSpacings`.
- **DSL forwarding and hollow-solid warnings**: wires `baseType`, `stairLayout`, `supportRoot`, `pipeClamp`, `pipeNominalDia`, and `pipeCount` end-to-end; logs `TraceWarning` on hollow cylinder/frustum boolean subtract failure.
- **Packaging and startup notice stability**: syncs `installer/SteelStructureSuite-Zwcad.iss` with all **326** `[CommandMethod]` entries; packages `Resources/alipay_qr.png` in both ZWCAD and AutoCAD Bundle installers (`86ea6b9`, `ee291a1`); switches `StartupNotice.Core.cs` writes to unique temp file + `File.Replace` retries; adds close guards and unified version display in `AboutWindow`.

### Upgrade Notes

- Existing drawings and legacy template JSON files remain backward compatible; XData storage format is unchanged.
- Sync any external `skills/steelstructure-dsl/` copy after upgrading, and run `pwsh tools/Publish-DslCli.ps1` in a networked terminal if distributing the standalone CLI executable.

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
