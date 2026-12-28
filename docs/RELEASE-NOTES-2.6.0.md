[简体中文](#zh) | [English](#en)

<a id="zh"></a>
## 简体中文

**发布 SteelStructureSuite 2.6.0：AI 参数化建模、型钢加工与工程模型库。新增独立型钢打断/切割/双向斜切/孔槽缺口与任意空间旋转加工持久化，支持 DSL 直接建构与整体参数化编辑，新增独立 Python + PySide6 + Manifold 离线工作台与 6 套真实图纸来源几何参考案例（共 324 个构件），并将截面库扩展至 562 条；同步修复旋梯踏步上限与 Issue #1 保冷管托建模问题。**

### 新增

- **型钢加工与编辑**：
  - 新增独立型钢任意有效位置打断、切割功能（`SS_BREAK_MEMBER` / `SS_CUT_MEMBER`），保留参数化属性。
  - 新增型钢端部双向斜切，支持 H 型钢、工字钢、槽钢、角钢、方矩管、圆管等多类截面。
  - 新增腹板、翼缘、角钢肢上的真实钻孔、长圆孔、矩形槽及边缘缺口（`SS_DRILL_MEMBER` / `SS_SLOT_MEMBER` / `SS_RECT_SLOT_MEMBER` / `SS_NOTCH_MEMBER`）。
  - 支持型钢任意空间截面旋转角度；加工特征随参数保存、修改和重建，并输出到零件下料明细表，避免不同加工件错误合并。
  - 增强任意工作面钢板、轮廓孔洞及精确圆弧板件建模能力。
- **AI 与 DSL 参数化建模**：
  - 新增直接打开 DSL 文件并创建模型（`SS_DSL_BUILD`），无须手动输入插入点或方向角，支持 DSL 定义绝对坐标、方向与成套构件。
  - 新增整体参数化模型放置与编辑（`SS_DSL_PLACE_PARAMETRIC` / `SS_DSL_EDIT_PARAMETRIC`），支持已定义的尺寸和截面参数联动修改。
  - 几何建模与工程校核分离，不再强制填写虚构工程荷载，也不在模型中生成红色警告文字。
  - 新增 CAD 内批量 DSL 几何测试（`SS_DSL_BATCH_GEOMETRY_TEST`），支持隔离建模、DWG 与验证报告输出。
- **扩展模型库**：
  - 新增可配置的外部 DSL 库，支持选择目录、记忆路径、恢复默认。
  - `SS_DSL_LIBRARY` 支持后台加载、进度显示、取消、分类检索、分页及异步缩略图，减少大库加载卡顿。
  - 清理重复、简陋的默认 DSL，保留有工程价值的案例。
  - 新增 18 种型钢规格，截面库由 544 条扩展至 562 条。
  - 新增 6 套真实图纸来源的几何参考案例（共 324 个构件）：焊接钢格栅、工业直梯、护笼直梯、焊接设备框架、Ponderosa 桥梁主钢体系、LS1 双角钢桁架。
- **独立建模工作台（`workbench/`）**：
  - 新增 Python + PySide6 + Manifold 离线工作台（不使用 VTK），不依赖 AutoCAD 即可进行离线几何验证。
  - 支持单文件及目录浏览、模型预览、参数修改、几何检查、多视图与图片导出。

### 修复

- 修复旋梯踏步固定为 12 步的问题，支持自动计算及手动设置踏步数量。
- 修复旋梯踏步选材不合理，增加折弯钢板、角钢焊接钢板两种真实构造及相关尺寸参数。
- 修复旋梯螺旋构件近似建模及参数持久化问题。
- 修复 Issue #1 保冷管托外形、管道安装位置及几何不完整问题，重建保冷瓦、外护壳、钢夹、耳板、支撑板及紧固件；同步算量逻辑。
- 修复旧安装目录残留导致新版 DSL 模型库无法正确加载的问题。
- 修复图纸来源 DSL 的板厚、截面方向、短竖杆尺寸及部分几何验证问题。
- 修复加工件修改参数后特征丢失、下料明细错误合并等问题。

### 变更

- 全面更新中英文 README、用户手册、快速入门、AI 建模指南及命令参考。
- 强化 Skills 的语法规范、建模约束、真实图纸转换与视觉验证流程；独立工作台与 Skills 分目录维护，移除旧版 `SteelStructureSuite.DslCli`。
- 更新实际项目截图、架构图及发布模板；版本号统一至 `2.6.0`。
- 6 套案例是几何参考，并非结构承载力认证；XData 存储格式保持向后兼容。

### 质量校验

- AutoCAD R23（2019–2020）/ R24（2021–2024）/ R25（2025–2027）全部编译 **0 error**；36 个 XAML 资源检查通过。
- C# 回归测试：**796 / 796** 通过（本机基准核验）；Python 回归测试：**32 / 32** 通过。

### 下载与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.6.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2018–2027 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.6.0.zip` | Windows x64 / AutoCAD & Plant 3D 2018–2027 | 绿色 Autodesk Bundle 压缩包 |

```text
b3ddd1bcf5573d22e6e15de414bccbf9f0614eaa7a857490455e6abf05a50b41  SteelStructureSuite-2.6.0-setup.exe
c0b2ceb8afe26a555739c830317ce9ff9b489473e985863c639518a3de5408ef  SteelStructureSuite-bundle-2.6.0.zip
```

### 安装与升级

1. 关闭正在运行的 AutoCAD / Plant 3D，运行 `SteelStructureSuite-2.6.0-setup.exe` 完成安装（安装器会自动清理旧路径 Bundle 与注册表缓存）。
2. 如需绿色部署，解压 `SteelStructureSuite-bundle-2.6.0.zip` 至 `C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle`。
3. 重新启动 CAD，使用 `SS_ABOUT` 确认版本号为 `2.6.0`，建议实测旋梯、保冷管托与型钢加工功能。

### 兼容性

- AutoCAD / Plant 3D R23（2018–2020）、R24（2021–2024）、R25（2025–2027，2027 为声明兼容未实测）x64；Windows 10/11 x64。
- ZWCAD 2026 安装包需在 `feature/zwcad` 分支同步并单独编译打包后补充上传。

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v2.5.1...v2.6.0

---

<a id="en"></a>
## English

**Releases SteelStructureSuite 2.6.0: AI parametric modeling, steel member machining, and the curated engineering model library. Adds persistent break/cut, bi-directional end cuts, hole/slot/notch machining, and arbitrary local roll for independent steel members; enables direct DSL builds and editable assembly recipes; adds a standalone Python + PySide6 + Manifold offline workbench and 6 source-derived geometry-reference cases (324 parts); expands the section catalog to 562 entries; and fixes storage tank spiral stair tread limits and Issue #1 cryogenic pipe support modeling.**

### Added

- **Steel Member Machining & Editing**:
  - Adds break and cut operations at valid stations on independent steel members (`SS_BREAK_MEMBER` / `SS_CUT_MEMBER`) while preserving parametric metadata.
  - Adds bi-directional end cuts across H-beams, I-beams, channels, angles, square/rectangular tubes, and circular tubes.
  - Adds real drilling, capsule slots, rectangular slots, and free-edge notches on webs, flanges, and angle legs (`SS_DRILL_MEMBER` / `SS_SLOT_MEMBER` / `SS_RECT_SLOT_MEMBER` / `SS_NOTCH_MEMBER`).
  - Supports arbitrary spatial section roll angles; machining features persist through save, edit, and rebuild and export to part cut lists without erroneously merging differently machined parts.
  - Enhances arbitrary workplane plates, contour holes, and exact curved plate modeling.
- **AI & DSL Parametric Modeling**:
  - Adds direct DSL file opening and model creation (`SS_DSL_BUILD`) without manually specifying insertion points or orientation angles, supporting absolute coordinates, orientations, and multi-member assemblies.
  - Adds parametric assembly placement and editing (`SS_DSL_PLACE_PARAMETRIC` / `SS_DSL_EDIT_PARAMETRIC`) with linked dimension and section updates.
  - Separates geometry modeling from structural engineering checks: no fabricated loads are required and no red warning text is emitted in the model.
  - Adds in-CAD batch DSL geometry verification (`SS_DSL_BATCH_GEOMETRY_TEST`) with isolated modeling, DWG output, and validation reports.
- **Expanded Model Library**:
  - Adds configurable external DSL libraries with directory selection, remembered path, and reset-to-default.
  - `SS_DSL_LIBRARY` supports background loading, progress reporting, cancellation, category filtering, pagination, and async thumbnails.
  - Removes duplicate, simplistic default DSL files and retains curated engineering cases.
  - Adds 18 steel section specifications, expanding the catalog from 544 to 562 entries.
  - Adds 6 source-derived geometry-reference cases (324 parts total): welded steel grid, industrial access ladder, caged access ladder, welded equipment frame, Ponderosa primary bridge steel system, and LS1 double-angle truss.
- **Standalone Modeling Workbench (`workbench/`)**:
  - Adds a Python + PySide6 + Manifold offline workbench (no VTK) for AutoCAD-free geometry validation.
  - Supports single-file and directory browsing, preview, parameter editing, geometry checks, multi-view rendering, and image export.

### Fixed

- Removes the fixed 12-tread cap on spiral stairs, supporting automatic calculation and manual tread counts.
- Adds folded checker plate and welded-angle steel tread constructions with matching dimensional parameters.
- Fixes approximate helical member modeling and parameter persistence for spiral stairs.
- Fixes Issue #1 cryogenic pipe support profile, pipe seating position, and missing geometry; rebuilds insulation shells, cladding, steel clamps, lugs, gussets, and fasteners with aligned takeoff.
- Fixes stale legacy installation folders blocking loading of the updated DSL library.
- Fixes plate thickness, section orientation, short vertical stock dimensions, and geometry validation issues on drawing-derived DSL files.
- Fixes loss of machining features on parameter edits and erroneous merging in cut-list exports.

### Changed

- Updates Chinese and English READMEs, user manual, quick start, AI modeling guide, and command reference.
- Strengthens Skills syntax rules, modeling constraints, drawing-to-DSL conversion, and visual verification workflows; maintains the workbench and Skills separately and removes legacy `SteelStructureSuite.DslCli`.
- Refreshes project screenshots, architecture diagrams, and the unified release template; aligns version numbers to `2.6.0`.
- The 6 cases are geometry references, not structural capacity certifications; XData storage format remains backward compatible.

### Quality

- AutoCAD R23 (2019–2020) / R24 (2021–2024) / R25 (2025–2027) all build with **0 errors**; 36 XAML resources checked.
- C# regression tests: **796 / 796** passed (baseline verified); Python regression tests: **32 / 32** passed.

### Downloads & Verification

| File | Platform / Target | Notes |
|---|---|---|
| `SteelStructureSuite-2.6.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2018–2027 | Inno Setup installer |
| `SteelStructureSuite-bundle-2.6.0.zip` | Windows x64 / AutoCAD & Plant 3D 2018–2027 | Portable Autodesk Bundle |

```text
b3ddd1bcf5573d22e6e15de414bccbf9f0614eaa7a857490455e6abf05a50b41  SteelStructureSuite-2.6.0-setup.exe
c0b2ceb8afe26a555739c830317ce9ff9b489473e985863c639518a3de5408ef  SteelStructureSuite-bundle-2.6.0.zip
```

### Install / Upgrade

1. Close AutoCAD / Plant 3D and run `SteelStructureSuite-2.6.0-setup.exe` (the installer cleans legacy bundles and registry caches automatically).
2. For portable deployment, extract `SteelStructureSuite-bundle-2.6.0.zip` to `C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle`.
3. Restart CAD, run `SS_ABOUT` to confirm version `2.6.0`, and spot-check spiral stairs, cryogenic supports, and steel machining.

### Compatibility

- AutoCAD / Plant 3D R23 (2018–2020), R24 (2021–2024), R25 (2025–2027; 2027 declared compatible, untested) x64; Windows 10/11 x64.
- The ZWCAD 2026 installer must be synced, built, and uploaded separately from the `feature/zwcad` branch.

**Full changelog**: https://github.com/zly258/SteelStructureSuite/compare/v2.5.1...v2.6.0
