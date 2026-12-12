[简体中文](#简体中文) | [English](#english)

## 简体中文

发布 **SteelStructureSuite 2.2.0**：工程计算从「部分构件可用」升级为 **122 类构件 + 8 类管道支吊架全量覆盖**，同时完成连续放置、钢桥工程、节点方向体系、栏杆算量与出图一致性的一轮集中修复。同步发布 **ZWCAD 2026** 版。

### 新增

- **工程计算中心 `SS_CALC_CENTER`**：统一入口，支持全部构件、选择构件、节点计算与自动导出开关；122 类构件与 8 类管道支吊架均可输出 HTML 计算书与复核报告。
- **9 大计算族统一验算口径**：框架、平台梯道、单根型钢与钢板、化工容器、电力冶金、区域组合、特种工业、管道支吊架、钢桥，统一输出强度/稳定、刚度（挠度）、构造复核、BOM 与主控规范条文。
- **计算书可追溯**：补充计算逻辑、公式代入过程、依据规范条款、计算来源与适用范围，文末固定输出「需注册结构工程师及专业负责人人工复核」警告。
- **通用连续放置与参数记忆**：参数化构件默认连续放置，`U` 撤销、`S` 改参、`R` 旋转、`M` 镜像、ESC 退出；按构件类型隔离记忆上次参数，新增 `SS_REPEAT_LAST` 零弹窗重复上次构件。
- **钢桥工程 6 类**：单箱双室/单室/多室/扁平流线型钢箱梁桥、系杆拱桥（钢管拱）、钢桁梁桥，含真实三维截面、施工详图、BOM 与 JTG/GB 规范验算。
- **节点库与节点分类菜单**：32 类节点真实缩略图、分类展示、收藏与规范说明；5 个节点分类下拉合并为 1 个「节点分类」级联菜单，32 类命令全部保留。
- **拆为单件**：组合体可拆为独立参数化构件；`STEEL_EXT_COMP` 扩展构件可不可逆打散为单个型钢构件。
- **离线用户手册**：`docs/UserManual.html` 单文件手册，`SS_HELP` 直接打开。

### 变更与修复

- **计算纠偏**：修复普通型钢截面覆盖钢箱梁/筒仓/塔架/容器几何参数导致的假性 FAIL；修复化工多柱框架按单柱悬臂计算、平台栏杆立柱硬编码；新增 BOM 与三维理论重 ±15% 偏差告警。
- **计算书只出 HTML**：计算中心不再重复生成 DWG/DXF 图纸，避免与 `SS_DRAWING` 施工详图重复；文件名不再包含 `dxf`。
- **出图图幅统一**：单件、批量、剖切与节点 DWG 四条路径统一跟随 `SS_DRAWCFG` 图幅；删除硬编码 A3。
- **节点定位与方向**：节点拾取按真实杆件就近匹配，柱脚落在所选立柱柱底中心；新增实体类型过滤、主次构件方向校验、重复节点保护与批量跳过汇总；32 类节点方向矩阵审计通过。
- **栏杆连续绘制去重**：第 2 段起跳过起点立柱，N 段 = N+1 根，BOM 统计同步，不改 XData。
- **三维截面朝向**：新增 `CreateBoxBetweenOriented`，消除竖杆/陡斜杆 90° 翻转；参数窗与 Jig 预览统一使用 `StructureSkeletonBuilder`。
- **模型管理入口**：`SS_MANAGER` 恢复为「库与管理」面板最左侧大图标。
- **自动连接默认自动切分**：保留用户已保存设置，不被默认值覆盖。
- **建模后不再自动生成计算书**：统一由 `SS_CALC_CENTER` 触发，避免重复入口与隐式写文件。

### 质量校验

- R23（AutoCAD 2019–2020）/ R24（2021–2024）/ R25（2025–2026）编译 **0 error**。
- 单元测试 **404 / 404** 通过。
- 参数化构件 **122 类**、深化节点 **32 类**、文档图片 **192 张**（构件 126、节点 32、界面与出图样例 34）。
- 安装包内含 126 张构件预览图与 32 张节点预览图。

### 发布产物与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.2.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.2.0.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | 绿色 Autodesk Bundle 压缩包 |
| `SteelStructureSuite-ZWCAD-2.2.0-setup.exe` | Windows x64 / ZWCAD 2026 | Inno Setup 安装程序 |

```text
6a482f6636829f692defce6a62de99aa830e2748126ee7cef6713fd2226ddbc5  SteelStructureSuite-2.2.0-setup.exe
1a0ea088366d8b9d9c052bd1c316e5408fb02f51094967d1b0fd345dfd5dcb6f  SteelStructureSuite-bundle-2.2.0.zip
bab394a8192a66c8117b43e1511a08b9cf471f78255f9a4fd971da03b8bf5a5a  SteelStructureSuite-ZWCAD-2.2.0-setup.exe
```

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v2.1.0...v2.2.0

---

## English

Releases **SteelStructureSuite 2.2.0**: engineering calculation now covers **all 122 parametric components plus 8 pipe-support types**, together with continuous placement, six steel-bridge types, a rebuilt connection orientation system, handrail quantity fixes and unified sheet output. A matching **ZWCAD 2026** build is included.

### Added

- **Calculation Center `SS_CALC_CENTER`**: one entry for all components, selected components, connection checks and auto-export toggle; every component and pipe support produces an HTML calculation and review report.
- **Nine calculation families**: frame, platform/stair, member/plate, chemical vessel, power/metallurgy, zone assembly, special industrial, pipe support and steel bridge, each producing strength/stability, deflection, detailing checks, BOM and governing code clauses.
- **Traceable reports**: calculation logic, formula substitution, code clauses, data source and scope, ending with a mandatory "requires manual review by a registered structural engineer" warning.
- **Continuous placement and per-type parameter memory**: continuous placement is on by default with `U` undo, `S` settings, `R` rotate, `M` mirror and ESC to exit; parameters are remembered per component type; `SS_REPEAT_LAST` repeats the last component without dialogs.
- **Six steel-bridge types**: single-box double-cell/single-cell/multi-cell/streamlined box girders, tied-arch (steel tube) bridge and steel truss girder bridge, with real 3D sections, shop drawings, BOM and JTG/GB checks.
- **Connection library**: 32 real thumbnails, category browsing, favorites and code notes; five category dropdowns merged into one cascading menu while all 32 commands remain.
- **Explode to members**: assemblies can be split into parametric members; `STEEL_EXT_COMP` components can be irreversibly exploded into individual steel members.
- **Offline user manual**: single-file `docs/UserManual.html`, opened by `SS_HELP`.

### Changed & Fixed

- **Calculation corrections**: fixed section override that polluted box-girder/silo/tower/vessel geometry and caused false FAIL results; fixed multi-column chemical frames being checked as a single cantilever and hard-coded platform handrail posts; added ±15% BOM vs. theoretical-weight warnings.
- **HTML-only calculation output**: the Calculation Center no longer writes duplicate DWG/DXF drawings; shop drawings remain in `SS_DRAWING`.
- **Unified sheet size**: component, batch, section and connection DWG paths all follow `SS_DRAWCFG`; hard-coded A3 removed.
- **Connection placement and orientation**: connections now match the nearest real member from `BuildDetailedParts`, column bases land on the selected column base center, with entity-type filtering, direction validation, duplicate protection and batch skip summaries; all 32 orientation matrices audited.
- **Handrail deduplication**: continuous handrails skip the start post from the second segment onward, N segments = N+1 posts, BOM matches, XData unchanged.
- **Stable section orientation**: `CreateBoxBetweenOriented` removes the 90° flip on vertical/steep members; previews share `StructureSkeletonBuilder`.
- **Model manager entry**: `SS_MANAGER` restored as the first large button in the Library & Management panel.
- **Auto-split default**: corner-joint default is auto-split, while saved user settings still take precedence.
- **No implicit calculation export after modeling**: reports are generated only from `SS_CALC_CENTER`.

### Verification

- R23 / R24 / R25 builds with **0 errors**; **404 / 404** unit tests passed.
- **122** parametric components, **32** connection details, **192** documentation images (126 components, 32 connections, 34 UI/output samples).
- Installer bundles 126 component previews and 32 connection previews.

### Release Assets

| File | Platform / Target | Description |
|---|---|---|
| `SteelStructureSuite-2.2.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup installer |
| `SteelStructureSuite-bundle-2.2.0.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Portable Autodesk bundle |
| `SteelStructureSuite-ZWCAD-2.2.0-setup.exe` | Windows x64 / ZWCAD 2026 | Inno Setup installer |

```text
6a482f6636829f692defce6a62de99aa830e2748126ee7cef6713fd2226ddbc5  SteelStructureSuite-2.2.0-setup.exe
1a0ea088366d8b9d9c052bd1c316e5408fb02f51094967d1b0fd345dfd5dcb6f  SteelStructureSuite-bundle-2.2.0.zip
bab394a8192a66c8117b43e1511a08b9cf471f78255f9a4fd971da03b8bf5a5a  SteelStructureSuite-ZWCAD-2.2.0-setup.exe
```

**Full changelog**: https://github.com/zly258/SteelStructureSuite/compare/v2.1.0...v2.2.0
