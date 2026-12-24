[简体中文](#简体中文) | [English](#english)

## 简体中文

发布 **SteelStructureSuite 2.5.0**：区域成套"搭积木"通用化——钢平台 / 管廊 / 走道桥支持 **逐段跨距与逐段截面**自定义；管廊支持手选层数、自定义跨距与柱间支撑模式；管道支吊架管码数量上限提升至 12 并支持逐管规格 / 逐段间距；同时修复三维建模审查 37 项问题与用户实测反馈，声明兼容 AutoCAD 2027（未实测），并同步发布 **ZWCAD 2026** 版。

### 新增

- **区域成套逐段规格（`ZoneBaysXText` / `ZoneBaysYText`）**：新增 `Domain/Models/ZoneBaySpec.cs`（`ZoneBaySpec` + `ZoneBayChain` 纯模型），钢平台成套（`SS_ZONE_PLATFORM`）、管廊成套区段（`SS_ZONE_PIPERACK`）、连廊通廊成套（`SS_ZONE_WALKWAY`）统一按逐跨坐标与逐跨截面生成。格式 `跨距,柱,梁,次,撑;...`（留空继承全局默认），示例 `6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,`；参数面板新增「分段规格」分类与实时解析摘要；跨距之和与总长偏差 >1 mm 自动按比例缩放并提示；算量按截面分组统计。
- **管廊扩展**：新增 `RackTierCount`（0=自动，2~6 手动层数，层高 <1200 mm 自动回退并警告）、`RackBaySpacingsText`（自定义跨距，如 `6000,4000`）、`RackBraceMode`（两端跨双侧 / 不生成 / 仅端跨 / 单侧）。
- **管码扩展**：并排管道数量上限 6 → 12；新增 `PipeSpecsText`（逐管规格，如 `DN100,DN150`）与 `PipeSpacingsText`（逐段间距，如 `500,300`），留空沿用单值；算量按 DN 分组；参数模板完整保存新字段。
- **轴网与连续绘制体验**：生梁/生柱前回显读取到的轴网参数；`SS_GRID_EDIT` 联动确认显示「旧值 → 新值」差异；轴网参数读取失败显式诊断（`AxisGridStorage.LastReadError`）；轴网重绘写入参数数量校验失败回滚；`SS_LINEAR_CHAIN` 起点提示当前转角模式与半径，设置窗口补充三种转角模式说明。
- **AutoCAD 2027 声明兼容**：`PackageContents.xml` R25 组件适用范围声明为 2025~2027+（2027 为声明兼容、未实测）；R25 模块目录 `Contents/2026` 更名为 `Contents/2025`（按起始支持年份命名）。

### 修复

- **三维建模审查 37 项**：圆管 / 方矩管 / 箱型等空心截面改为真实空心；9 类 Round3 构件不再退化为通用四柱框架；34 / 8 类扩展构件入口路由补齐；3 类网架拓扑区分；5 个节点子枚举接入 3D 构造；4 个失效默认截面代号修正（`SHS150x150x6` / `P114x5` / `P140x6` / `P219x8`）；`SectionCatalogService.GetByName` 增加告警与严格模式开关；9 个越界类型补齐合规预设；3 处节点 Clamp 边界对齐 capability-index；蜂窝 / 波纹 H 型钢、吊车轨、8 类 Fallback 补齐。
- **用户实测反馈**：轴网参数读取失败不再静默回退默认值；连续拉梁拐角弧形确认为转角模式设置并明确提示；管廊与管码参数按上述扩展。

### 变更

- Ribbon「帮助与系统」面板隐藏 AI DSL 命令组（`SS_DSL_APPLY` / `SS_DSL_DRYRUN` / `SS_DSL_EXPORT_CAP` / `SS_DSL_EXPORT_SELECTION`），命令与目录条目保留，可命令行调用。
- XData 仅末尾追加新字段（索引 71~77），旧图缺字段安全回退，完全向后兼容。

### 质量校验

- R23（AutoCAD 2019–2020）/ R24（2021–2024）/ R25（2025–2027）编译 **0 error**；ZWCAD 2026 编译 0 error。
- 单元测试 **583 / 586** 通过（3 项为既有 `%TEMP%` 权限 E2E 失败，与本次改动无关）。

### 发布产物与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.5.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.5.0.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | 绿色 Autodesk Bundle 压缩包 |
| `SteelStructureSuite-ZWCAD-2.5.0-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup 安装程序（ZWCAD 版） |

```text
f0fd30fa3b7462eedebb459d275709a0a64df20debbb1143330ad1d31ba44e89  SteelStructureSuite-2.5.0-setup.exe
9daf29519ef64eb7ff38a6f91af2aa084c4d0374ab0df8105ce5b92ef0ada66d  SteelStructureSuite-bundle-2.5.0.zip
fbf3bd2d0a716af6ace72ea6e11f304fa0ca7819786a61187792a22cf575051e  SteelStructureSuite-ZWCAD-2.5.0-setup.exe
```

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v2.4.1...v2.5.0

---

## English

Releases **SteelStructureSuite 2.5.0**: generalized "building-block" zone assemblies — platforms / pipe racks / walkway bridges support **per-bay lengths and per-bay sections**; pipe racks gain manual tier count, custom bay spacings and brace mode; pipe clamp count raised to 12 with per-pipe specs and per-gap spacings. Also fixes the 37 issues found in the 3D modeling audit and user field feedback, declares AutoCAD 2027 compatibility (not yet field-tested), and ships a matching **ZWCAD 2026** build.

### Added

- **Per-bay zone specs (`ZoneBaysXText` / `ZoneBaysYText`)**: new `Domain/Models/ZoneBaySpec.cs` (`ZoneBaySpec` + `ZoneBayChain` pure model); platform (`SS_ZONE_PLATFORM`), pipe rack (`SS_ZONE_PIPERACK`) and walkway bridge (`SS_ZONE_WALKWAY`) assemblies share one rule to generate by per-bay coordinates and per-bay sections. Format `length,column,beam,secondary,brace;...` (empty inherits global defaults), e.g. `6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,`; a new "分段规格" (per-bay specs) property category shows a live parse summary; lengths are scaled to the total length when the sum differs by more than 1 mm; BOM groups by section.
- **Pipe rack extensions**: `RackTierCount` (0 = auto, 2–6 manual tiers; falls back with a warning if tier height < 1200 mm), `RackBaySpacingsText` (custom bay spacings, e.g. `6000,4000`), `RackBraceMode` (both ends both sides / none / end bays only / one side).
- **Pipe clamp extensions**: max parallel pipe count 6 → 12; `PipeSpecsText` (per-pipe size, e.g. `DN100,DN150`) and `PipeSpacingsText` (per-gap spacing, e.g. `500,300`), empty falls back to single values; BOM groups by DN; parameter templates store the new fields.
- **Axis grid and chain drawing UX**: grid parameters are echoed when generating columns/beams; `SS_GRID_EDIT` shows old → new differences on sync confirmation; grid read failures are explicitly diagnosed (`AxisGridStorage.LastReadError`); redraw write-count mismatch rolls back; `SS_LINEAR_CHAIN` shows the current corner mode and radius at start, and the settings window explains all three corner modes.
- **AutoCAD 2027 declared compatibility**: the R25 component in `PackageContents.xml` is declared for 2025–2027+ (2027 declared-compatible, not yet field-tested); the R25 module directory `Contents/2026` is renamed to `Contents/2025` (named by first supported year).

### Fixed

- **37 issues from the 3D modeling audit**: hollow sections (pipe / rect tube / welded box) now generate true hollow solids; 9 Round3 types no longer fall back to a generic 4-column frame; entry routing for 34 / 8 extended types completed; 3 space-grid topologies differentiated; 5 connection sub-enums wired into 3D builders; 4 invalid default section codes fixed (`SHS150x150x6` / `P114x5` / `P140x6` / `P219x8`); `SectionCatalogService.GetByName` now warns and supports strict mode; 9 out-of-bounds default types get compliant presets; 3 connection Clamp bounds aligned with capability-index; castellated / corrugated H beams, crane rails and 8 fallback members completed.
- **Field feedback**: grid parameter read failures no longer silently fall back to defaults; the auto-arc at chain corners is confirmed as the corner mode setting and is clearly prompted; pipe rack and clamp parameters extended as above.

### Changed

- Hidden the AI DSL command group from the Ribbon "帮助与系统" panel (`SS_DSL_APPLY` / `SS_DSL_DRYRUN` / `SS_DSL_EXPORT_CAP` / `SS_DSL_EXPORT_SELECTION`); commands and catalog entries remain callable from the command line.
- XData appends new fields only (indices 71–77); legacy drawings without them fall back safely (fully backward compatible).

### Quality

- R23 (AutoCAD 2019–2020) / R24 (2021–2024) / R25 (2025–2027) builds with **0 errors**; ZWCAD 2026 build 0 errors.
- Unit tests **583 / 586** pass (3 pre-existing `%TEMP%` permission E2E failures, unrelated to this release).

### Release Assets

| File | Platform / Target | Note |
|---|---|---|
| `SteelStructureSuite-2.5.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Inno Setup installer |
| `SteelStructureSuite-bundle-2.5.0.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2027 | Portable Autodesk Bundle |
| `SteelStructureSuite-ZWCAD-2.5.0-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup installer (ZWCAD build) |

```text
f0fd30fa3b7462eedebb459d275709a0a64df20debbb1143330ad1d31ba44e89  SteelStructureSuite-2.5.0-setup.exe
9daf29519ef64eb7ff38a6f91af2aa084c4d0374ab0df8105ce5b92ef0ada66d  SteelStructureSuite-bundle-2.5.0.zip
fbf3bd2d0a716af6ace72ea6e11f304fa0ca7819786a61187792a22cf575051e  SteelStructureSuite-ZWCAD-2.5.0-setup.exe
```

**Full changelog**: https://github.com/zly258/SteelStructureSuite/compare/v2.4.1...v2.5.0
