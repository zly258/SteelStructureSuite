# 五分钟快速上手

[English](QUICKSTART.en.md) · [完整用户手册](UserManual.md)

## 1. 安装 CAD 插件
从 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases) 下载与宿主匹配的安装包，关闭 CAD 后安装。启动 AutoCAD / Plant 3D，打开一张测试图，执行 `SS_RIBBON` 显示参数化钢结构功能区。ZWCAD 请使用对应的独立安装包。

## 2. 不编程，先创建一个模型
执行 `SS_PARAM_CATALOG`，选择单跨门式刚架、平台或其他原生构件，设置真实尺寸、截面、材质，拾取插入点。用 `SS_EDIT` 修改参数，`SS_SECTIONS` 浏览型钢库，`SS_BOM` 查看材料统计。出图使用 `SS_DRAWING`，批量使用 `SS_BATCHDRAW`。

## 3. 浏览真实图纸案例
执行 `SS_DSL_LIBRARY`，将来源切到内置库，选择案例；双击或点击「放置」，自动进行几何预检，通过后拾取插入点与旋转角。外部案例库可直接选择目录、分类检索和刷新；「恢复默认」不删除任何文件。[查看案例、图片及来源](../dsl/README.md)。

## 4. AI 驱动建模（不需要安装 CAD 才能开始）
下载完整源码，将 `skills/steelstructure-dsl/` 安装到 Agent 的 Skills 目录；如果 Agent 不能自动加载 Skills，就把完整目录（包含 schema、能力、截面表、参考）作为任务附件提供。先让 AI 阅读规范，再提供工程图、BOM 或明确尺寸，生成 `.dsl.json` 文件。不要让 AI 自行猜测孔槽、荷载和截面。

复制以下提示词即可开始：

> 使用 steelstructure-dsl Skill。根据我提供的尺寸生成真实参数化 JSON DSL，使用实际支持的类型和截面，不虚构尺寸或工程荷载。输出 DSL 与尺寸来源表，使用 Manifold 工作台检查实际几何、干涉和连接。若存在未支持几何或来源不明确，记录问题并修正原文件。没有设计荷载时标记 geometry-reference，工程校核独立执行。

## 5. 离线预览，再在 CAD 中验证
Windows 安装 Python 3.12 x64，运行 [workbench/install.bat](../workbench/install.bat)，再运行 [workbench/start.bat](../workbench/start.bat)。在独立工作台打开 [教学 DSL](examples/training-member.dsl.json)，检查尺寸、轴测和端面；另存后修改 span 重新构建。无需 CAD、VTK 或 OCCT。直接运行 `SS_DSL_BUILD` 选择该文件，按文件定义的绝对坐标和方向创建，不需额外拾点。在 CAD 真机检查实体与尺寸。

注意：Manifold 网格有效、原生几何建模成功、工程承载力合格是三个不同结论。无真实设计荷载时不要执行虚构工程验算。

进一步阅读：[AI 与 DSL 使用指南](AI-MODELING.md) · [命令速查](COMMANDS.md) · [独立工作台](../workbench/README.md)
