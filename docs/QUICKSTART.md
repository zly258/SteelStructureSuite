# SteelStructureSuite · 10 分钟快速上手

[English](QUICKSTART.en.md) · [返回首页](../README.md) · [完整用户手册](UserManual.md)

无需编程即可创建和编辑钢结构构件；通过案例库与 AI Skills 可生成更复杂的 DSL 装配。以下时间为安装后的一次入门练习，复杂装配与真实工程校核用时另计。

## 0–2 分钟：安装并打开 CAD

1. 从 [最新发布页](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载与当前 CAD 宿主对应的安装包（AutoCAD / Plant 3D 或独立的 ZWCAD 安装包，以发布页为准）。
2. 保存所有图纸并关闭 CAD，再安装。启动 CAD，打开新建测试图；执行 `SS_RIBBON` 显示参数化钢结构功能区。
3. 执行 `SS_PARAM_CATALOG` 打开构件目录，按类别搜索平台、梯道、管廊或桁架。

<p align="center"><img src="images/ui-catalog.png" width="800" alt="实际 CAD 参数化构件库界面"></p>

## 2–5 分钟：创建一个可编辑平台

1. 执行 `SS_PLATFORM`，设置长度、宽度、高度、截面及材料；使用公制尺寸。
2. 查看参数与示意，确认后在测试图中拾取插入点并创建。旋转视图检查柱、梁、踏面和栏杆是否符合选择的参数。
3. 选中模型执行 `SS_EDIT`，更改一个尺寸或截面，观察模型重新生成。用 `SS_SECTIONS` 查看和管理截面。
4. 用 `SS_MANAGER` 检查位号与构件参数，保存测试图。修改的应是参数化对象，而不是拆散的无关联实体。

<p align="center"><img src="images/ui-structure-edit.png" width="800" alt="实际构件参数编辑窗口"></p>

## 5–7 分钟：案例库与 DSL

- 执行 `SS_DSL_LIBRARY`（案例库），浏览内置案例、图片、分类；选择外部 DSL 目录也可以，恢复默认不删除你的文件。
- 例如打开 [钢平台案例](../dsl/platforms_mezzanines/041_single_span_elevated_platform.dsl.json)，先阅读预检状态；双击或选择放置并按提示操作。
- 已在 DSL 中定义绝对世界位置、方向时，可执行 `SS_DSL_BUILD` 直接打开单个文件并创建，不需要二次拾点。
- 对支持整体参数化编辑的案例，执行 `SS_DSL_EDIT_PARAMETRIC` 修改尺寸、截面并重建；不是所有由显式坐标组成的装配都会自动联动全部尺寸。

<p align="center"><img src="../dsl/platforms_mezzanines/041_single_span_elevated_platform.png" width="650" alt="仓库钢平台 DSL 案例实际渲染"></p>

## 7–9 分钟：材料统计与出图

1. 对测试图中的平台等原生参数化构件运行 `SS_BOM`，核对截面、材质、数量、单长、重量；可导出 Excel 或插入 CAD 表格。
2. 选中单个受支持构件执行 `SS_DRAWING`，选择图幅、比例与输出位置；多个构件用 `SS_BATCHDRAW`。
3. 检查视图、尺寸、件号与材料表是否对应。下图为仓库既有材料表和详图界面示例，不是本次平台练习生成的重量数据。

<p align="center"><img src="images/takeoff-sample.png" width="800" alt="既有材料统计示例"></p>
<p align="center"><img src="images/detail-drawing.png" width="800" alt="既有施工详图示例"></p>

## 9–10 分钟：开启 AI 建模

获取完整 [steelstructure-dsl Skill](../skills/steelstructure-dsl/SKILL.md)，放入支持 Skills 的 Agent，或作为参考资料交给 Gemini、豆包、DeepSeek、WorkBuddy 等客户端。将图纸、BOM 和明确的尺寸一并提供。

> 按 steelstructure-dsl 的规则创建成套参数化模型，使用真实图纸尺寸、公制截面、受支持的几何与连接操作。优先整体可编辑的构件与装配，保留来源和零件身份，不用简单块冒充真实型钢及孔槽。输出 DSL、尺寸来源表和验证报告，发现错误时修复原文件。缺少设计荷载时只做几何参考，不编造荷载。

无需 CAD 也能先预览：按 [独立工作台](../workbench/README.md) 的要求安装 Python 环境，运行 `install.bat` 和 `start.bat`，打开 DSL 修改参数、重建、检查包络、截面方向、连接与干涉，并导出轴测图。通过预检再在 CAD 真机用 `SS_DSL_CHECK_GEOMETRY` / `SS_DSL_APPLY_GEOMETRY` 或批量几何测试验证。几何成功不代表承载力、规范和施工可行性通过。

深入阅读：[AI 驱动建模](AI-MODELING.md) · [命令参考](COMMANDS.md) · [案例库](../dsl/README.md) · [完整模型图鉴](MODEL-CATALOG.md)。
