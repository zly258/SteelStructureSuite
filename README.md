<h1 align="center">SteelStructureSuite</h1>

<p align="center">面向 AutoCAD / ZWCAD (x64) 的参数化钢结构三维建模、材料统计与施工详图套件。</p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a> <img src="https://img.shields.io/badge/AutoCAD-2019--2026%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2026 x64"> <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 and 8.0"> <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64"> <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a> <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

 **SteelStructureSuite（参数化钢结构套件）** 在 AutoCAD (x64) 上基于 Autodesk ApplicationPlugins Bundle 规范集成，在 ZWCAD 2025 / 2026 (x64) 上基于 ZWCAD 托管插件注册表机制集成；随宿主启动自动加载并在顶部生成专属「参数化钢结构」功能区。套件覆盖 44 类参数化钢结构构件（含 9 类管道支吊架与 8 类区域组合布置），适用于厂房刚架、平台梯道、空间管廊、轻钢厂房、连廊通廊、设备框架、钢雨棚、管道支吊架以及化工、电力与冶金行业的标准支承结构。

## 核心亮点

| 亮点能力 | 工程价值 |
|---|---|
| 44 类行业参数化构件 | 涵盖单根型钢、型钢立柱与柱脚基础、门式刚架、平台梯道、化工/电力/冶金标准组件、9 类管道支吊架（含 5 种生根形式与光滑旋转管卡/管托），以及 8 类区域组合构件（全支持动态预览与完整算量）。 |
| 分类下拉紧凑功能区 | 保留最左侧「模型管理」操作习惯，依次排布 5 大面板（模型管理、参数化构件、建模与节点、出图与统计、帮助），3 行齐整无孤儿行，大屏小屏均清晰不遮挡。 |
| 左轴测图右参数两列可调编辑 | 建模窗口左侧实时渲染单幅三维轴测示意图，右侧采用分组 `PropertyGrid`（含可检索截面树形下拉），中间支持 `GridSplitter` 拖拽调宽并记忆比例。 |
| 5 大类 24 种型钢截面库 | 内置 `DefaultSectionCatalog.csv` 共 176 条预置规格，成对保存「类型 + 截面」并校验全局名称唯一，支持 2D 实时轮廓预览、手册单重修正及 CSV/Excel 导入导出。 |
| 真实参数与自由组合体模板库 | 每种构件内置 3 种常用预设，并接入本地 JSON 模板库（`Templates.json`）与自由组合体模板库（`AssemblyTemplates.json`）；模板管理支持分类树、模糊检索、JSON 导入导出及组合体 `DrawJig` 旋转预览放置。 |
| 材料统计与高精度施工详图 | 按截面规格、材质、单长及组合体分项（`3_组合体分项汇总表`）统计累重并导出 `.xlsx`（`SS_BOM`）；`SS_DRAWING`（单个出图）与 `SS_BATCHDRAW`（批量出图）输出国标 A1–A4 施工详图，支持自由组合体整体出图与无轴测三视图 L 形绕排。 |
| 自由组合、节点切平与立面斜撑 | 支持 `SS_GROUP`/`SS_UNGROUP` 逻辑编组、`SS_BRACE` 选柱一键布置标准立面斜撑、`SS_TRIM_MEMBER` 多类型规范节点切平（贴面平切/对角斜切/单杆斜切/水平切平），以及 `SS_LINE2STEEL`（含圆弧/整圆）与 `SS_ARRAY` 三维阵列。 |
| 多版本自适应统一 Bundle | 单个 `SteelStructureSuite.bundle` 内置 R23（`2019–2020`，.NET 4.8）、R24（`2021–2024`，.NET 4.8）与 R25（`2025–2026`，.NET 8.0）三个运行时模块，按宿主 AutoCAD 版本自动匹配加载。 |

## 系统架构

```text
┌────────────────────────────────────────────────────────────────────────────┐
│                   AutoCAD / Plant 3D (2019-2026, x64)                      │
│          PackageContents.xml  ──▶  R23 (.NET 4.8) / R24 / R25 (.NET 8)     │
└────────────────────────────────────┬───────────────────────────────────────┘
                                     │ Load on Startup / Command
                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                      Core & Presentation Layer                             │
│  ┌──────────────────────┐   ┌──────────────────────┐   ┌────────────────┐  │
│  │ Core/                │   │ Ribbon/              │   │ Views/ + Theme │  │
│  │ PluginApplication    │──▶│ SteelRibbonBuilder   │   │ WPF Windows &  │  │
│  │ (Overrules, Events)  │   │ RibbonIconFactory    │   │ Preview Ctrls  │  │
│  └──────────┬───────────┘   └──────────┬───────────┘   └───────┬────────┘  │
└─────────────┼──────────────────────────┼───────────────────────┼───────────┘
              │                          ▼                       │
              │             ┌────────────────────────┐           │
              └────────────▶│   Commands/ (SS_*)     │◀──────────┘
                            │ Modeling / Layout /    │
                            │ DrawingExchange        │
                            └────────────┬───────────┘
                                         │
                                         ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                            Services Layer                                  │
│  ┌────────────┐  ┌────────────┐  ┌─────────────┐  ┌──────────┐  ┌───────┐  │
│  │ Catalog    │  │ Modeling   │  │ Interaction │  │ Takeoff  │  │Drawing│  │
│  │ (24 shapes)│  │ (3D Solid) │  │ (Jig/Grips) │  │ (BOM/XLS)│  │(HLR)  │  │
│  └──────┬─────┘  └──────┬─────┘  └──────┬──────┘  └────┬─────┘  └───┬───┘  │
└─────────┼───────────────┼───────────────┼──────────────┼────────────┼──────┘
          └───────────────┴───────┬───────┴──────────────┴────────────┘
                                  ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                         Domain & Data Layer                                │
│  Domain/ (Enums, Models)  ◀───▶  Data/DefaultSectionCatalog.csv (176 rows) │
│  Services/Settings/ (UserSettings & %LocalAppData%\SteelStructureSuite)    │
└────────────────────────────────────────────────────────────────────────────┘
```

## 界面与出图预览

### 型钢截面库管理（`SS_SECTIONS`）

![型钢截面库管理窗口，含左侧分类树、右侧规格表与 2D 实时截面预览](./docs/images/section-catalog.jpg)

### 国标 A1–A4 施工详图输出（`SS_DRAWING`）

![施工详图输出效果，含三视图详细尺寸标注、轴测图带圆圈 MLeader 件号引线与材料明细表](./docs/images/detail-drawing.png)

## 快速安装

### 环境要求

| 配置项 | 支持版本 | 说明 |
|---|---|---|
| 操作系统 | Windows 10 / 11 x64 | 仅支持 64 位 Windows |
| AutoCAD 平台 | AutoCAD / AutoCAD Plant 3D 2019–2026 (x64) | 对应 `R23.0` 至 `R25.x` 系列 |
| 目标框架 | .NET Framework 4.8 / .NET 8.0 | 由宿主 AutoCAD 自带（`2019–2024` 为 .NET 4.8，`2025–2026` 为 .NET 8.0） |
| 编译工具链（仅源码构建） | Visual Studio 2022 (MSBuild) + PowerShell 7 (`pwsh`) | 如需打包 `.exe` 安装程序，另需 Inno Setup 6.x |

### 方式一：Windows 安装包（推荐）

1. 先关闭所有正在运行的 AutoCAD（`acad.exe`）进程，避免 DLL 被占用。
2. 前往 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载最新版本的 `SteelStructureSuite-1.6.0-setup.exe`。
3. 运行安装向导，插件将自动安装到受 `SECURELOAD=1` 默认信任的系统插件目录：

```text
C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\
```

4. 需要卸载时，可通过 Windows「设置 > 应用」或控制面板一键卸载。

### 方式二：绿色免安装 Bundle

从 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载 `SteelStructureSuite-bundle-1.6.0.zip`，解压至 `C:\Program Files\Autodesk\ApplicationPlugins\`，保持如下目录结构：

```text
C:\Program Files\Autodesk\ApplicationPlugins\
└─ SteelStructureSuite.bundle\
   ├─ PackageContents.xml
   └─ Contents\
      ├─ 2019\SteelStructureSuite.dll   # AutoCAD 2019-2020 (R23, .NET 4.8)
      ├─ 2021\SteelStructureSuite.dll   # AutoCAD 2021-2024 (R24, .NET 4.8)
      ├─ 2026\SteelStructureSuite.dll   # AutoCAD 2025-2026 (R25, .NET 8.0)
      ├─ Data\DefaultSectionCatalog.csv
      └─ Help\UserManual.md
```

### 方式三：开发者手工加载（`NETLOAD`）

调试源码时，在 AutoCAD 命令行执行 `NETLOAD`，选中与当前 AutoCAD 版本匹配的编译产物 `SteelStructureSuite.dll`，若顶部选项卡未自动出现，执行 `SS_RIBBON` 激活。

## ZWCAD 版本（`feature/zwcad` 分支）

同一套代码同时支持 AutoCAD 与 ZWCAD。ZWCAD 版在独立分支 `feature/zwcad` 上开发，宿主程序集换成 ZWCAD 自带的托管程序集：

| 宿主程序集 | AutoCAD | ZWCAD |
|---|---|---|
| 数据库 / 几何 / 颜色 | `AcCoreMgd.dll`、`AcDbMgd.dll`、`AcMgd.dll` | `ZwDatabaseMgd.dll`、`ZwDatabaseMgdBrep.dll` |
| 应用服务 / 编辑器 | `AcCoreMgd.dll` | `ZwManaged.dll` |
| 功能区 Ribbon | `AcMgd.dll` (`Autodesk.Windows`) | `ZdWindows.dll` (`ZwSoft.Windows`) |
| 目标框架 | .NET 4.8 / .NET 8.0 | .NET Framework 4.8（ZWCAD 托管运行时） |

### ZWCAD 快速安装

**方式一：安装包（推荐）**

1. 先关闭正在运行的 ZWCAD。
2. 运行 `dist\SteelStructureSuite-Zwcad-1.6.0-setup.exe`（Inno Setup 6 产物）。
3. 安装包自动完成三件事：
   - 把托管模块放到 ZWCAD 安装根目录（与 ZWSOFT 自带托管插件同一布局）：

     ```text
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite.dll
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite\Data\DefaultSectionCatalog.csv
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite\Help\UserManual.md
     ```

   - 写入自动加载注册表项（`HKLM` 与 `HKCU` 各一份，覆盖所有语言子键）：

     ```text
     HKLM|HKCU\SOFTWARE\ZWSOFT\ZWCAD\<版本>\<语言>\Applications\SteelStructureSuite
        LOADER    = SteelStructureSuite.dll
        MANAGED   = 1
        LOADCTRLS = 13
        Commands  = 77 个 SS_* 命令
        Groups    = STEELSTRUCTURESUITE_CMDS
     ```

   - 注册卸载项（Windows「设置 > 应用」中可一键卸载）。

**方式二：脚本安装（开发/批量部署）**

```powershell
pwsh tools\Publish-Zwcad.ps1 -Install
```

脚本会编译 ZWCAD 版、组装 `dist\zwcad\SteelStructureSuite`、安装到本机 ZWCAD 并写入自动加载注册表项；`pwsh tools\Publish-Zwcad.ps1 -Uninstall` 可完全卸载。

**方式三：手工加载（`NETLOAD`）**

在 ZWCAD 命令行执行 `NETLOAD`，选择
`C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite.dll`；
若顶部选项卡未自动出现，执行 `SS_RIBBON` 激活。

### ZWCAD 版与 AutoCAD 版的差异

| 项目 | AutoCAD 版 | ZWCAD 版 |
|---|---|---|
| DWG → DXF 批量转换 | 独立核心控制台进程（`accoreconsole.exe`） | ZWCAD 无核心控制台，改为 CAD 主线程内边库 `Database.DxfOut()`；批量转换按文件拆分为多条命令，转换期间 CAD 仍可响应 |
| DXF 版本 `AC1018` | 支持（AutoCAD 2004） | ZWCAD 的 `DwgVersion` 枚举无 `AC1018`，选择 2004 时回落到 2000 |
| 目标框架 | .NET 4.8 / .NET 8.0 双轨 | 仅 .NET Framework 4.8 |
| 自动加载 | Autodesk ApplicationPlugins Bundle | ZWCAD 注册表 `Applications` 项（`LOADER` / `MANAGED` / `LOADCTRLS`） |

> `feature/zwcad` 分支的 ZWCAD 版与 AutoCAD 版功能完全对齐，命令清单一致（77 个 `SS_*` 命令）。

## 快速上手

1. 启动 AutoCAD（2019–2026，64 位）。插件会自动加载、启用夹点与双击复写，并在顶部显示「参数化钢结构」选项卡。若切换工作空间后选项卡未显示，在命令行执行：

```text
SS_RIBBON
```

2. 在功能区点击构件按钮或直接输入命令创建模型，例如单跨门式刚架（`SS_PORTAL`）或四柱空间平台（`SS_PLATFORM`），在模型空间拾取插入点即可生成三维实体。
3. 选中已生成的构件，可直接拖动正交长宽高夹点调整尺寸，或双击实体（及执行 `SS_EDIT`）打开参数编辑窗口修改截面与几何参数。
4. 进行全图管理、材料算量与施工详图输出：

```text
SS_MANAGER    # 树状分类与关键字检索，双击行聚焦高亮构件
SS_RENUMBER   # 按构件类型统一前缀并批量顺号
SS_BOM        # 汇总钢材重量并导出 .xlsx 或插入 CAD 表格
SS_DRAWING    # 生成国标 A1-A4 消隐施工详图
```

## 命令速查

### 综合管理与出图

| 命令 | 说明 |
|---|---|
| `SS_RIBBON` | 重新生成并激活顶部「参数化钢结构」功能区选项卡 |
| `SS_MANAGER` | 打开全图模型管理器，支持分类树/自由组合体分组过滤、关键字搜索、居中高亮、编组/重命名/解组、出图与删除 |
| `SS_RENUMBER` | 按构件类型前缀与编号位数批量顺号重排，支持统一前缀与前后对比预览 |
| `SS_SECTIONS` | 打开 5 大类 24 种型钢截面库，成对保存类型+截面且禁止重名，支持 2D 轮廓预览与 Excel/CSV 导入导出 |
| `SS_BOM` | 框选或全图提取构件材料明细（含「组合体分项」统计），导出 3 页 `.xlsx` 报表或插入 CAD 原生表格 |
| `SS_DRAWING` | 单个出图：点选单件或组内任意成员（自动整组出单张图）生成国标 A1–A4 施工详图，支持无轴测三视图 L 形绕排与件号自动避让 |
| `SS_BATCHDRAW` | 批量出图：框选多个构件或组合体批量出详图，同规格单件与组合体自动归并复用，附图纸目录与汇总材料表 |
| `SS_DRAWCFG` | 配置详图图幅、比例、投影视图、件号目标视图与输出目标（当前图纸或独立新 DWG） |
| `SS_SETTINGS` | 配置建模与详图图层、颜色、线型、文字字高与标注样式 |
| `SS_HELP` | 打开插件内置使用说明窗口 |
| `SS_ABOUT` | 查看版本、版权与 GNU GPL v3.0 许可证信息 |

### 参数模板

每种构件保留 3 种内置预设，同时接入真实用户模板库：任意构件配好参数后可就地存为具名模板并随时套用。
模板库保存为单个可读 JSON 文件 `%LocalAppData%\SteelStructureSuite\Templates.json`（含截面类型与截面代号，原子写入并保留 `.bak` 备份），支持在模板管理窗口按左侧分类树筛选、模糊检索、在线重命名、删除确认及 JSON 导入导出。

| 命令 | 作用 |
|---|---|
| `SS_TEMPLATES` | 模板管理窗口：左侧分类树（含「自由组合体模板」）+ 检索、重命名、删除、导入导出，支持组合体 `DrawJig` 旋转放置 |
| `SS_SAVETEMPLATE` | 把选中单构件或整组自由组合体保存为具名可复用模板 |
| `SS_APPLYTEMPLATE` | 把模板参数套用到选中构件 |

### 图纸批处理工具

| 命令 | 说明 |
|---|---|
| `SS_DWGMERGE` | 批量合并多张 DWG/DXF 图纸，按实际边界自动计算间距并水平或垂直排布 |

### 建模辅助、编组与阵列对齐

| 命令 | 说明 |
|---|---|
| `SS_GROUP` | 将自由搭建的立柱、横杆、斜撑编为逻辑组合体（独立编号 `ZH-xxx`，仍支持单根参数编辑） |
| `SS_UNGROUP` | 解散组合体或仅将选中构件移出当前编组 |
| `SS_TRIM_MEMBER` | 节点切平：支持自动判定、贴面平切（GB 50017）、对角斜切（45°/角平分）、单杆定角斜切（15°~75°）与水平切平 |
| `SS_LINE2STEEL` | 框选 CAD 直线/多段线/圆弧/整圆，自动识别立柱/横杆/斜撑/弧形型钢批量生成参数化构件并可选自动编组 |
| `SS_LINEAR_CHAIN` | 连续折线绘制栏杆、走道或直线型钢（支持 F8 正交/F10 极轴吸附、倾角 `A`、水平锁 `L`、回退上段 `U`、闭合 `C`） |
| `SS_EDIT` | 修改选中构件的参数与截面（也可直接双击实体唤起） |
| `SS_ALIGN` | 选中构件后明确单击基准构件或按 `P` 拾取空间基准点快速对齐 |
| `SS_ARRAY` | 弹出三维阵列 GUI，支持多选/整组、X/Y/Z 正负方向、等距复制或离散间距序列 |
| `SS_DROPZ0` | 将选中构件底标高整体归零对齐至 `Z = 0` 平面 |
| `SS_OVERRULE_ON` | 启用自主正交参数夹点与型钢中心点捕捉复写（默认开启） |
| `SS_OVERRULE_OFF` | 关闭参数夹点与中心捕捉复写，回退为原生夹点 |
| `SS_RESETSETTINGS` | 清除本地界面记忆，恢复默认预设值 |

### 44 种参数化构件清单

| 行业大类 | 构件名称 | 命令 | 参照标准 / 图集 | 绘制模式 |
|---|---|---|---|---|
| 单根型钢构件 | 单根直线型钢 | `SS_MEMBER` | GB/T 11263 | 三维两点拾取 |
| | 型钢立柱（可带柱脚基础） | `SS_COLUMN` | GB 50017 | 单点放置 + 标高/柱高/旋转关键字 |
| | 立面斜撑（选柱自动布置 / 三维直绘） | `SS_BRACE` | GB 50017 | 选柱一键布置单斜/人字/V/X/隅撑（自动切平编组）或三维两点直绘 |
| | 添加/修改柱脚基础 | `SS_ADDBASE` | GB 50017、GB 51022 | 选择构件后追加 |
| | 单根弧形型钢 | `SS_ARC` | 沿圆弧/圆/多段线扫掠 | 拾取路径图元 |
| | 单根螺旋型钢 | `SS_SPIRAL` | 沿 AutoCAD `HELIX` 扫掠 | 拾取螺旋线图元 |
| 厂房与装置框架 | 单跨门式刚架 | `SS_PORTAL` | GB 51022 | 单点放置 |
| | 多跨门式刚架 | `SS_MULTIPORTAL` | GB 51022 | 单点放置 |
| | 人字斜撑框架 | `SS_BRACED` | GB 50017 | 单点放置 |
| | 双层管廊支架 | `SS_DOUBLE` | HG/T 20670 | 单点放置 |
| | 多层空间装置框架 | `SS_SPACEFRAME` | GB 50017 | 单点放置 |
| | 双坡屋面桁架 | `SS_TRUSS` | 05G515 | 单点放置 |
| 平台梯道与栏杆 | 四柱空间平台 | `SS_PLATFORM` | GB 50017、GB 4053 | 单点放置 |
| | 悬臂三角托架 | `SS_BRACKET` | GB 50017 | 单点放置 |
| | 悬挑检修走道 | `SS_WALKWAY` | GB 4053.3 | 单点 / 两点 / 连续折线 |
| | 空间管廊桁桥 | `SS_PIPEBRIDGE` | HG/T 21629 | 单点 / 两点 / 连续折线 |
| | 螺旋盘梯 | `SS_STAIR` | GB 4053.2 | 单点放置 |
| | 直跑钢斜梯 | `SS_STAIR_STRAIGHT` | GB 4053.2 | 单点 / 两点定向 |
| | 护笼钢直梯 | `SS_LADDER` | GB 4053.1 | 单点放置 |
| | 安全栏杆 | `SS_HANDRAIL` | GB 4053.3 | 两点 / 连续折线 |
| 化工设备标准件 | 塔器环形检修平台 | `SS_TOWER_PLAT` | HG/T 21543、GB 4053.3 | 单点（60°–360° 包角） |
| | 立式塔器钢裙座 | `SS_SKIRT` | NB/T 47041 | 单点放置 |
| | 化工管道加劲管托 | `SS_PIPESHOE` | HG/T 21629 | 单点 / 两点定向 |
| | 储罐拱顶环形安全栏杆 | `SS_TANK_RAIL` | SH/T 3007、GB 4053.3 | 单点（60°–360° 包角） |
| | 卧式容器鞍式支座 | `SS_SADDLE` | NB/T 47042 | 单点放置 |
| 电力与冶金标准件 | 变电站 A 字型龙门构架 | `SS_GANTRY` | DL/T 5218 | 单点放置 |
| | 电力电缆沟多层支架 | `SS_CABLE_RACK` | DL/T 5221 | 两点 / 连续折线 |
| | 冶金厂房重型吊车梁系统 | `SS_CRANE_BEAM` | 20G520-1~2 | 两点线性 |
| | 冶金厂房柱间交叉支撑 | `SS_XBRACE` | 19G518-3 | 两点线性 |
| 区域组合构件 | 钢平台成套（柱+主次梁+花纹板+栏杆+斜梯） | `SS_ZONE_PLATFORM` | GB 50017 / GB 4053.3 | 单点（单线预览） |
| | 厂房柱列（柱+柱间支撑+牛腿+吊车梁+系杆） | `SS_ZONE_COLROW` | GB 50017 / 16G519 | 单点（单线预览） |
| | 管廊成套区段（多层按跨数生成） | `SS_ZONE_PIPERACK` | HG/T 20670 | 单点（单线预览） |
| | 楼梯成套（梯梁+踏步板+扶手+落地休息平台） | `SS_ZONE_STAIR` | GB 4053.2 | 单点（单线预览） |
| | 轻钢厂房成套（多榀双坡门架+檩条+柱间支撑） | `SS_ZONE_HALL` | GB 51022 | 单点（单线预览） |
| | 连廊通廊成套（支墩柱+主次梁+铺板+双侧栏杆） | `SS_ZONE_WALKWAY` | GB 50017 / GB 4053.3 | 单点（单线预览） |
| | 设备框架成套（多层多跨框架+顶层平台+护栏） | `SS_ZONE_EQFRAME` | GB 50017 | 单点（单线预览） |
| | 钢雨棚成套（多榀立柱+悬挑斜梁+斜撑+檩条） | `SS_ZONE_CANOPY` | GB 50017 | 单点（单线预览） |
| 管道支吊架 | 悬臂管架（可选锚板与管卡） | `SS_PS_CANTILEVER` | HG/T 21629 D2/D3/G11 | 单点放置 |
| | 三角管架（支持上/下斜撑） | `SS_PS_TRIANGLE` | HG/T 21629 D5/D6/G12 | 单点放置 |
| | L形 / 倒L形管架 | `SS_PS_LFRAME` | HG/T 21629 D7/G13 | 单点放置 |
| | T形 / 倒T形管架 | `SS_PS_TFRAME` | HG/T 21629 D12/G4 | 单点放置 |
| | 门形 / 倒门形管架 | `SS_PS_PORTAL` | HG/T 21629 D8/D13/G5 | 单点放置 |
| | 单杆管道吊架（光滑旋转抱箍） | `SS_PS_RODHANGER` | 25S402 / C1 | 单点放置 |
| | 双杆秋千管道吊架 | `SS_PS_DOUBLEROD` | 25S402 / C7 | 单点放置 |
| | 直管 / 弯头耳轴圆管支腿 | `SS_PS_TRUNNION` | HG/T 21629 F2/F3 | 单点放置 |
| | 可调管道支架（光滑弧形托板） | `SS_PS_ADJUSTABLE` | HG/T 21629 H1/H2 | 单点放置 |

## 源码编译与打包

克隆仓库：

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
cd SteelStructureSuite
```

使用 MSBuild 编译指定 AutoCAD 版本（请始终使用 `/t:Rebuild` 避免增量编译缓存残留）：

```powershell
# AutoCAD 2019-2020 (R23, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2019" /p:TargetFramework=net48

# AutoCAD 2021-2024 (R24, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2021" /p:TargetFramework=net48

# AutoCAD 2025-2026 (R25, net8.0-windows)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2026" /p:TargetFramework=net8.0-windows
```

使用发布脚本一键编译本机已安装的各版本目标、组装统一 Bundle 并生成 `dist\SteelStructureSuite-bundle-1.6.0.zip`（检测到 Inno Setup 6 时同步生成 `dist\SteelStructureSuite-1.6.0-setup.exe`）：

```powershell
# 仅编译并在 dist\ 目录生成发布产物
pwsh tools\Publish.ps1

# 编译打包并直接安装到 C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

单独调用 Inno Setup 6 构建安装包：

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=1.6.0 installer\SteelStructureSuite.iss
```

## 文档导航

| 主题 | 内容说明 | 文档链接 |
|---|---|---|
| 详细使用说明 | 功能区面板说明、模型管理、位号顺号、截面库与出图操作指引 | [docs/UserManual.md](./docs/UserManual.md) |
| 版本更新日志 | 各版本新增功能与缺陷修复记录 | [CHANGELOG.md](./CHANGELOG.md) |
| 用户反馈与迭代 | 社区用户反馈建议与版本上线进度 | [docs/FEEDBACK.md](./docs/FEEDBACK.md) |
| 打赏与赞助名单 | 开源赞助支持者鸣谢名单 | [docs/SPONSORS.md](./docs/SPONSORS.md) |
| Bundle 加载清单 | AutoCAD R23/R24/R25 运行时自适应配置与命令注册表 | [installer/PackageContents.xml](./installer/PackageContents.xml) |
| 开源贡献指南 | 开发环境、分支策略、Conventional Commits 提交规范与构建要求 | [CONTRIBUTING.md](./CONTRIBUTING.md) |

## 参与贡献

欢迎提交 Issue 与 Pull Request。请从 `main` 分支切出特性或修复分支，遵循 [Conventional Commits](https://www.conventionalcommits.org/zh-hans/) 提交规范，保持单次提交职责单一，且不提交构建产物或本机路径。详见 [CONTRIBUTING.md](./CONTRIBUTING.md)。

## 社区与支持

- **问题反馈与需求建议**：[GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **版本下载**：[GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)
- **赞助作者**：[爱发电创作者主页](https://ifdian.net/a/zhangly1403) | [直达支持页](https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377)

### 用户反馈与迭代记录

感谢在实际工程中使用并提出改进建议的同行，完整反馈与上线进度请查看：[用户反馈与迭代记录](./docs/FEEDBACK.md)。

### 鸣谢与赞助者

本项目开源免费，感谢每一位打赏与赞助支持的朋友。完整名单请查看：[打赏与赞助鸣谢名单](./docs/SPONSORS.md)。

### 规范标准与工程免责声明

- 本项目构件模型依据公开的国家标准（GB）、化工/石化行业标准（HG/T、SH/T）、电力行业标准（DL/T）、容器标准（NB/T）及 G 系列标准图集的公开几何构造形式进行参数化实现，不包含任何受版权保护的标准原文、扫描件或第三方专有底图。
- 本项目生成的三维构件几何与材料统计结果仅供方案设计、空间布置、碰撞校核与初步算量参考，不可未经独立结构受力计算与专业工程校审直接用于施工制造。

## 开源许可证

本项目基于 [GNU General Public License v3.0 (GPL-3.0)](./LICENSE) 协议开源。

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
