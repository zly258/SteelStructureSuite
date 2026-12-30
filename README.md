<h1 align="center">SteelStructureSuite</h1>

<p align="center"><b>AI 驱动参数化钢结构建模：AutoCAD/ZWCAD 可编辑构件、DSL 与独立视觉核验、材料统计及施工详图。</b></p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

> **开源免费声明**：本软件开源免费（GPL-3.0），作者**从未授权任何人或机构售卖本软件**。官方获取渠道只有本仓库源码与 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)（同步镜像：[Gitee](https://gitee.com/zhangly258/SteelStructureSuite)）。

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a>
  <a href="https://gitee.com/zhangly258/SteelStructureSuite"><img src="https://img.shields.io/badge/Gitee-zhangly258/SteelStructureSuite-C71D3D?style=flat-square&logo=gitee&logoColor=white" alt="Gitee Mirror"></a>
  <img src="https://img.shields.io/badge/AutoCAD-2019--2027%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2027 x64">
  <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 / 8.0">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64">
  <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

<p align="center"><a href="./docs/images/readme-preview/social-preview-zh.png"><img src="./docs/images/readme-preview/social-preview-zh.png" width="820" alt="SteelStructureSuite 工业钢结构、材料统计与施工详图"></a></p>

<p align="center"><b><a href="./docs/QUICKSTART.md">10 分钟快速上手</a></b></p>

<p align="center"><b><a href="https://github.com/zly258/SteelStructureSuite/releases/latest">下载安装包</a> · <a href="./docs/MODEL-CATALOG.md">查看完整构件图库</a> · <a href="./docs/COMMANDS.md">命令速查</a></b></p>

**SteelStructureSuite（参数化钢结构套件）** 面向工业钢结构设计，在 CAD 中通过参数化构件生成可编辑三维实体，管理截面、材质与构件编号，并完成材料统计与施工详图输出。

## 工程案例

| 高炉钢框架 | 成套管廊 | 管桥桁架 | 煤仓钢漏斗 |
|---|---|---|---|
| [<img src="./docs/images/components/BlastFurnaceSteelFrame.png" width="185" alt="高炉钢框架">](./docs/images/components/BlastFurnaceSteelFrame.png) | [<img src="./docs/images/components/PipeRackAssembly.png" width="185" alt="成套管廊">](./docs/images/components/PipeRackAssembly.png) | [<img src="./docs/images/components/PipeBridgeTruss.png" width="185" alt="管桥桁架">](./docs/images/components/PipeBridgeTruss.png) | [<img src="./docs/images/components/CoalBunkerSteelHopper.png" width="185" alt="煤仓钢漏斗">](./docs/images/components/CoalBunkerSteelHopper.png) |

| 参数化构件库 | 材料统计 | 施工详图 |
|---|---|---|
| [<img src="./docs/images/readme-preview/ui-catalog.png" width="245" alt="参数化构件库">](./docs/images/ui-catalog.png) | [<img src="./docs/images/readme-preview/takeoff-sample.png" width="245" alt="材料统计">](./docs/images/takeoff-sample.png) | [<img src="./docs/images/readme-preview/detail-drawing.png" width="245" alt="施工详图">](./docs/images/detail-drawing.png) |

以上均为仓库已有的真实模型与界面截图。[浏览全部构件与节点图鉴 →](./docs/MODEL-CATALOG.md)

**操作流程：** `SS_PARAM_CATALOG` 选择构件 → 设置参数并拾取插入点 → `SS_EDIT` 修改尺寸及截面 → `SS_BOM` 材料统计 → `SS_DRAWING` / `SS_BATCHDRAW` 施工详图。

本工具用于几何建模、算量和详图表达，不代替结构受力计算及工程审查。

## AI 驱动建模：Skills + DSL

使用开源 [steelstructure-dsl Skill](./skills/steelstructure-dsl/SKILL.md)，让兼容 Agent 根据图纸和尺寸生成 JSON，不会编程也能开始。独立 PySide6 + Manifold 工作台实际重建和检查，最后在 CAD 中验证与落图。[10 分钟快速上手](./docs/QUICKSTART.md) · [AI 建模指南](./docs/AI-MODELING.md)

[<img src="./dsl/bridge_steel/Parker_Pony_Truss_Primary_Steel.png" width="420" alt="钢桁架桥名义主钢体系 DSL 实际渲染">](./dsl/README.md)

精选案例库当前共收录 **381** 套 DSL 案例（含国标图集、通用工程钢构、其他及工业通行设施），支持外部库。图示桥梁仅覆盖名义主钢体系，几何检查不代替结构承载力校核。

## 核心亮点

| 能力 | 工程价值 |
|---|---|
| 156 类参数化构件 + 51 类深化节点 | 管道支吊架、电力冶金、特种构件、区域组合、厂房框架、平台梯道、化工设备、型钢绘制、钢桥工程 9 大分类，全部真实三维实体。 |
| 5 大功能区 + 行业树形图库 | 模型管理 / 参数化构件 / 建模辅助 / 算量出图 / 帮助与规范；`SS_PARAM_CATALOG` 支持分类树、收藏、三维图库预览与搜索。 |
| 型钢截面库与模板库 | 内置截面库（`DefaultSectionCatalog.csv`）收录 595 条真实截面；每种构件 3 种预设 + JSON 模板库 + 自由组合体模板库，支持导入导出。 |
| 区域成套与逐段规格 | 钢平台 / 管廊 / 走道桥支持逐段跨距与截面；管廊支持层数、跨距与柱间支撑；管码上限 12。 |
| 材料统计与施工详图 | `SS_BOM` 按截面/材质/单长统计并导出 `.xlsx`；`SS_DRAWING` / `SS_BATCHDRAW` 输出国标 A1–A4 施工详图。 |
| 建模辅助 | 逻辑编组、立面斜撑、节点切平、直线转型钢（自动转角圆弧）、三维阵列与夹点编辑。 |

## 系统架构

```mermaid
flowchart TB
    Host["AutoCAD / ZWCAD"]
    UI["Ribbon 与参数面板"]
    Catalog["型钢与构件库"]
    Model["参数化建模与交互"]
    Takeoff["材料统计 / BOM"]
    Drawing["消隐与施工详图"]
    Host --> UI
    UI --> Catalog
    Catalog --> Model
    UI --> Model
    Model --> Takeoff
    Model --> Drawing
```

## 快速安装

| 方式 | 适用场景 | 步骤 |
|---|---|---|
| **Windows 安装包（推荐）** | 普通用户 | 关闭 AutoCAD → 下载 `SteelStructureSuite-<版本>-setup.exe` 运行 → 自动安装到 `ApplicationPlugins\SteelStructureSuite.bundle\` |
| **绿色 Bundle** | 免安装 | 下载 `SteelStructureSuite-bundle-<版本>.zip`，解压到 `C:\Program Files\Autodesk\ApplicationPlugins\` |
| **源码 / 开发者** | 调试 | `NETLOAD` 加载与宿主版本匹配的 `SteelStructureSuite.dll`，未出现功能区时执行 `SS_RIBBON` |
| **ZWCAD 2026** | ZWCAD 用户 | 下载 `SteelStructureSuite-ZWCAD-<版本>-setup.exe`，或 `NETLOAD` 加载 ZWCAD 分支 DLL 后执行 `SS_RIBBON` |

**下载渠道**：[GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest)（主）｜ [百度网盘（提取码 `dnwm`）](https://pan.baidu.com/s/1iJSH0z4QNAA484NPdoNZqA?pwd=dnwm) ｜ [Gitee 镜像](https://gitee.com/zhangly258/SteelStructureSuite)

**环境要求**：Windows 10/11 x64；AutoCAD / Plant 3D 2019–2027 (x64)（2019–2024 为 .NET 4.8，2025–2027 为 .NET 8.0）。

## 快速上手

1. 启动 AutoCAD 打开图纸，插件自动加载并显示「参数化钢结构」选项卡（未显示则执行 `SS_RIBBON`）。
2. 点击构件按钮或输入命令创建模型，如 `SS_PORTAL`（单跨门式刚架）、`SS_PLATFORM`（四柱空间平台），在模型空间拾取插入点。
3. 选中构件拖动夹点调整尺寸，或双击 / `SS_EDIT` 修改截面与参数。
4. 执行 `SS_MANAGER` 管理构件、`SS_BOM` 汇总材料、`SS_DRAWING` 输出施工详图。

## 常用命令

| 命令 | 作用 |
|---|---|
| `SS_PARAM_CATALOG` | 打开行业树形构件库（156 类构件 + 51 类节点） |
| `SS_MANAGER` / `SS_RENUMBER` | 全图构件管理 / 批量编号 |
| `SS_EDIT` / `SS_SECTIONS` | 编辑参数 / 截面与材质库 |
| `SS_BOM` | 材料统计并导出 `.xlsx` |
| `SS_DRAWING` / `SS_BATCHDRAW` | 单个 / 批量施工详图（A1–A4） |
| `SS_HELP` / `SS_SETTINGS` | 离线用户手册 / 套件设置 |

完整命令表见 [docs/COMMANDS.md](./docs/COMMANDS.md)。

## 文档导航

| 主题 | 内容 | 链接 |
|---|---|---|
| 用户操作手册 | 安装、界面、命令与常见问题（中文） | [中文](./docs/UserManual.md) / [English](./docs/UserManual.en.md) / [HTML](./docs/UserManual.html) |
| 模型库图鉴 | 156 类构件 + 51 类节点完整图库（中/英） | [MODEL-CATALOG.md](./docs/MODEL-CATALOG.md) / [EN](./docs/MODEL-CATALOG.en.md) |
| 快速上手和 AI Skills | 从安装、AI 生成到视觉校验与落图 | [快速开始](./docs/QUICKSTART.md) / [AI 建模](./docs/AI-MODELING.md) |
| 离线 DSL 工作台 | PySide6 + Manifold 独立工作台，支持真实工程 DSL；精选图纸参考案例与外部库 | [workbench/README.md](./workbench/README.md) |
| 脚本与图库索引 | 245 张实拍图索引（中/英） | [SCRIPT-CATALOG.md](./docs/SCRIPT-CATALOG.md) / [EN](./docs/SCRIPT-CATALOG.en.md) |
| 完整命令速查 | 综合管理、模板、批处理、建模辅助、构件与节点 | [docs/COMMANDS.md](./docs/COMMANDS.md) / [EN](./docs/COMMANDS.en.md) |
| 源码编译与打包 | MSBuild、Inno Setup 与发布脚本 | [docs/BUILD.md](./docs/BUILD.md) / [EN](./docs/BUILD.en.md) |
| 用户反馈与修复记录 | 一线工程反馈与处理清单（按版本） | [docs/FEEDBACK.md](./docs/FEEDBACK.md)、[2.1.0](./docs/FEEDBACK-2.1.0.md)、[2.2.0](./docs/FEEDBACK-2.2.0.md)、[2.3.0](./docs/FEEDBACK-2.3.0.md) |
| 版本发布说明 | 各版本新增与修复 | [docs/RELEASE-NOTES-2.6.0.md](./docs/RELEASE-NOTES-2.6.0.md) 等 |
| 赞助鸣谢名单 | 打赏与赞助支持者 | [docs/SPONSORS.md](./docs/SPONSORS.md) |

## 赞助支持

如果这个工具有用，欢迎赞助支持作者持续维护。**完全自愿，不影响任何功能。**

[查看赞助鸣谢名单](./docs/SPONSORS.md)

<p align="center">
  <img src="./docs/images/alipay_qr.png" width="150" alt="支付宝扫码赞助">
</p>
<p align="center"><b>支付宝扫码赞助</b> ｜ <a href="https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377">爱发电赞助</a> ｜ <a href="https://ifdian.net/a/zhangly1403">创作者主页</a></p>

- **问题反馈**：[zhangly1403@qq.com](mailto:zhangly1403@qq.com) ｜ [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **启动提示规则**：首次启动显示赞助提示，之后每 7 天最多一次；勾选「不再显示赞助提示」仅关闭赞助提示，更新提示仍会正常显示；可在「关于」窗口中重新开启或手动检查更新；仅请求 GitHub Release API，无遥测。

## 开源许可证

本项目基于 [GNU General Public License v3.0 (GPL-3.0)](./LICENSE) 协议开源。

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
