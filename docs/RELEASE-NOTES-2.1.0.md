# SteelStructureSuite 2.1.0 发布说明

发布日期：2026-12-11

2.1.0 是一次以**工程实测反馈闭环**为主题的版本：1210 现场反馈 17 条 + UI/交互专项 9 条全部落地，重点解决「放置方向、连续绘制卡顿、转角拼接、异形钢板、剖面出图、柱脚节点朝向」等实际施工出图问题，并按统一 UI 准则对全仓库枚举控件做了可搜索下拉 / 单选按钮组改造。

## 一、用户反馈闭环

### 1210 工程实测反馈（17 条，全部实现）

| 编号 | 反馈问题 | 2.1.0 处理 |
|---|---|---|
| #1 | 图层 / 文字样式 / 标注样式只能手输 | 改为可编辑下拉，自动枚举当前图纸已有样式，仍可手输 |
| #2 | 型钢无法选平放 / 翻转方向 | 新增 4 态放置方向（侧立 0°/平放 90°/翻转 180°/平放 270°），单点、两点、连续、线转全支持 |
| #3 | 连续绘制 / 线转型钢无转角拼接 | 自动转角拼接（避让分支与立柱），并新增独立命令 `SS_CORNER_JOINT` |
| #4 | 缺少平面基线对齐 | 新增中心 / 左 / 右基线对齐，立柱固定中心防误写 |
| #5 | 钢板仍显示 H 型钢代号 | 全链路改为 `PL12` / `花纹钢板12` 板厚标识 |
| #6 | 切换钢板姿态 / 轮廓预览不刷新 | 预览与重量即时联动刷新 |
| #7 | 连续绘制逐点建模卡顿 | 改为延迟建模：过程只画轻量路径，确认后一次生成实体 |
| #8 | 捕捉与夹点卡顿 | XData 只读缓存、非参数化实体早退、Jig 缓冲复用、Overrule 幂等注册 |
| #9 | 缺少线条拉伸成钢板 | 新增 `SS_LINE_TO_PLATE`，支持直线/多段线/圆弧 |
| #10 | 缺少剖切出图 | 新增 `SS_SECTION_DRAW`，闭合切口 + `ANSI31` 填充 + 自适应标题栏 |
| #11 | 缺少折板 / 瓦楞钢板 | `SS_PLATE_WAVE` 与线转钢板支持对称梯形波、波长保护与展开算量 |
| #12 | 需要三角堰 / 水槽 / 泥斗预设 | 新增 `SS_PLATE_WEIR` / `SS_PLATE_TROUGH` / `SS_PLATE_HOPPER` |
| #13 | 支吊架需转二维 | 新增 `SS_SUPPORT_TO_2D`，可选保留或删除三维对象 |
| #14 | 提示 `[旋转 90°(R)]` 但 `R` 无效 | 统一 Jig 关键字循环，同时修复 `E/Z/A` 锁定失效 |
| #15 | 详图管卡不是弧形 | 消隐出图接入真实圆弧投影 |
| #16 | 管卡不能沿横杆拖动 | 新增约束移动夹点，实时更新 XData 与实体 |
| #17 | 需要轴线显示开关 | 新增 `IncludeAxisLines`，节点详图独立 `SS_AXIS` / `SS_CENTER` 图层 |

### UI 与交互专项反馈（9 条，全部实现）

- 固定数量枚举统一改水平单选按钮组，点击即选，不再二次点击。
- 大列表 / 动态选项统一改可搜索下拉。
- 「截面与螺栓管理」更名为「截面管理」，新增「材质」页签与 `MaterialCatalogService`（碳钢 7850、不锈钢 7930 kg/m³，CSV 持久化）。
- 连续绘制与线转型钢记住上次参数。
- 自动连接新增转角模式：圆弧（可设半径）/ 自动切分（等分段数、最大弦长、步长）/ 直角。
- 6 类柱脚节点统一 `+Z` 局部坐标系与工作点，修正旋转、埋入、杯口朝向。
- Ribbon 节点面板拆为 5 组下拉：梁柱连接(12) / 柱脚(6) / 支撑斜撑(4) / 管桁架网架(4) / 预埋附属(6)。
- 「帮助与规范速查」保留原生分栏 UI，仅同步 2.1.0 文案。
- 「关于」窗口反馈与鸣谢段落精简为一行加链接，零裁切。

## 二、新增与变更摘要

### 新增

- **异形钢板预设**：三角堰 `SS_PLATE_WEIR`、矩形水槽 `SS_PLATE_TROUGH`、锥形泥斗 `SS_PLATE_HOPPER`（外/内四棱台布尔差集空心壳体）、瓦楞墙板 `SS_PLATE_WAVE`，并补齐 4 张真实三维图。
- **线转钢板** `SS_LINE_TO_PLATE`：直线、多段线、圆弧按板厚/高度/底标高/基线对齐拉伸成三维钢板。
- **切面出图** `SS_SECTION_DRAW`：指定剖切线输出闭合切口轮廓与剖面填充。
- **转角连接** `SS_CORNER_JOINT`：圆弧 / 自动切分 / 直角三种模式。
- **支吊架转二维** `SS_SUPPORT_TO_2D`：原位生成俯视线、圆弧与标注。
- **离线用户手册** `docs/UserManual.html`：单文件内联样式，含命令总表、选项速查、图片与故障排查；帮助窗口可直接在浏览器打开。
- **材质库**：截面管理新增材质页，碳钢 / 不锈钢密度与力学参数可维护。

### 变更与修复

- 型钢放置方向 4 态、平面基线对齐全命令打通。
- 连续绘制延迟建模，显著降低逐点卡顿。
- Jig 关键字 `R/E/Z/A` 全部生效。
- 节点详图轴线独立图层，关轴线不误删螺栓孔十字与 PCD 分度圆。
- 组合体模板支持自定义名称；编辑窗移除无效的「放置组合体」入口，统一引导到 `SS_TEMPLATES`。
- 选中竖向立柱时，线转型钢的横杆对齐 / 基线选项自动灰显。

## 三、量化数据

| 项目 | 数量 |
|---|---|
| 参数化构件 | **116 类**（8 大行业分类） |
| 深化节点 | **32 类**（5 组 Ribbon 下拉） |
| CAD 命令 | **251 个** |
| 文档图片 | **160 张**（构件 120 + 节点 32 + 界面/出图 8） |
| 单元测试 | **167 / 167 通过** |
| 编译目标 | R23 / R24 / R25 / ZWCAD 2026，0 error |

## 四、兼容性与安装

- AutoCAD / Plant 3D 2019–2020（R23）、2021–2024（R24）、2025–2026（R25），Windows x64。
- ZWCAD 2026 独立安装包。
- 覆盖安装即可，旧图 XData 向后兼容；旧图缺失材质名时自动回退 `Q355B`。

## 五、发布产物

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.1.0-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.1.0.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | 绿色 Autodesk Bundle 压缩包 |
| `SteelStructureSuite-ZWCAD-2.1.0-setup.exe` | Windows x64 / ZWCAD 2026 | Inno Setup 安装程序 |

```text
29f77bac487239e4682990b1556309c89d633486bd7a0dffef16fa5efa20be00  SteelStructureSuite-2.1.0-setup.exe
0d978ba4086b0fac1fe01540a54d9cbcfcfb73c35fce80ac3e9f7c13e8c99391  SteelStructureSuite-bundle-2.1.0.zip
9c0a42ec1e7ab481f293697ce77f31ac3da709fb89bc7f0aab4e5794f9d9fc9b  SteelStructureSuite-ZWCAD-2.1.0-setup.exe
```

## English Summary

Version 2.1.0 closes out all 26 items of field and UI feedback: four-way section placement, plan baseline alignment, corner joints (arc / auto-split / right angle), line-to-plate extrusion, section drawing, folded/wave plates, weir/trough/hopper plate presets, pipe-support 2D conversion, working `R/E/Z/A` Jig keywords, real arc clamps in detail drawings, clamp grips, axis visibility switches, searchable dropdowns, radio-button groups, the unified material catalog, remembered settings, corrected column-base orientations, and a five-group connection Ribbon.

Quantities: 116 parametric components, 32 connection details, 251 commands, 160 documentation images, 167/167 unit tests, clean R23/R24/R25/ZWCAD builds.
