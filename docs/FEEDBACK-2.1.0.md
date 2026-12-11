# SteelStructureSuite 2.1.0 用户反馈与处理清单（FEEDBACK-2.1.0）

本文档汇总 **1210 工程实测反馈（17 条）** 以及 **2.1.0 UI 与交互专项改造反馈（9 条）** 的完整处理闭环，逐条记录「问题 → 处理 → 影响文件/命令」，便于用户核对与后续跟踪。

---

## 一、1210 工程实测反馈（17 条）

| 编号 | 问题 | 处理 | 状态 | 影响文件 / 命令 |
|---|---|---|---|---|
| #1 | 图层名、文字样式名、标注样式名设置窗体仅能手输，无法直接选当前图纸已有样式 | 改为 `IsEditable="True"` 下拉框，自动枚举当前 DWG 图层、文字样式与标注样式，兼容手输 | ✅ 已实现 | `SS_SETTINGS` / `Views/CadSettingsWindow.xaml(.cs)` |
| #2 | 直线型钢、连续绘制与线转型钢无法直接选择平放/翻转等截面放置方向 | 新增 4 态放置方向（侧立 0° / 平放 90° / 翻转 180° / 平放 270°），单点/两点/连续/线转全面支持 | ✅ 已实现 | `SS_MEMBER`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` / `SectionSolidBuilder.cs`、`LineToSteelWindow.xaml(.cs)` |
| #3 | 连续绘制与线转型钢缺少转角自动拼接，且缺少独立转角连接命令 | 连续绘制与线转型钢自动处理转角（按连通链排序、避让分支与立柱），并新增独立转角连接命令 `SS_CORNER_JOINT` | ✅ 已实现 | `SS_CORNER_JOINT`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` / `Services/Modeling/SteelJointService.cs`、`Commands/ModelingCommands.cs` |
| #4 | 绘制型钢缺少平面基线对齐（中心 / 左侧 / 右侧） | 新增 `PlanBaselineAlignment`（中心/左/右），单点/两点/连续/线转均支持；立柱固定中心对齐防误写 XData | ✅ 已实现 | `SS_MEMBER`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` / `SteelStructureParams.cs`、`LineToSteelWindow.xaml(.cs)` |
| #5 | 参数化钢板在界面、模型管理器、BOM 与标题栏仍沿用 H 型钢代号 | 统一改为按板厚标识（`PL12` / `花纹钢板12`），全链路一致显示 | ✅ 已实现 | `SS_PLATE`、`SS_MANAGER`、`SS_BOM` / `SteelStructureParams.cs`、`StructureManagerWindow.xaml.cs` |
| #6 | 参数化钢板切换放置姿态与轮廓形态时左侧轴测预览与材料清单未即时刷新 | 修复预览与重量联动刷新逻辑，水平/竖向及 6 类轮廓切换即时同步 | ✅ 已实现 | `SS_PLATE` / `Views/StructureEditWindow.xaml.cs`、`Views/Controls/StructureSchematicControl.cs` |
| #7 | 连续绘制每点击一点即实时建三维实体导致操作卡顿 | `SS_LINEAR_CHAIN` 改为延迟建模：绘制过程仅轻量动态显示路径与线框，回车/闭合确认后一次性生成实体 | ✅ 已实现 | `SS_LINEAR_CHAIN` / `Commands/ModelingCommands.cs`、`Services/Interaction/SteelPlacementJig.cs` |
| #8 | 绘图捕捉与拖动夹点存在明显卡顿 | 引入短生命周期只读 XData 缓存、Osnap/Grip 非参数化实体早退、Jig 缓冲区复用与 Overrule 幂等注册 | ✅ 已实现 | `SteelDataStorage.cs`、`SteelOsnapOverrule.cs`、`SteelGripOverrule.cs`、`SteelPlacementJig.cs` |
| #9 | 缺少按平面线条快速拉伸生成三维钢板功能 | 新增 `SS_LINE_TO_PLATE` 命令，支持选直线/多段线/圆弧并设材质、板厚、高度、底标高与基线对齐 | ✅ 已实现 | `SS_LINE_TO_PLATE` / `Views/LineToPlateWindow.xaml(.cs)`、`Commands/ModelingCommands.cs` |
| #10 | 缺少对三维钢板/构件指定剖切线自动出切面图功能 | 新增 `SS_SECTION_DRAW` 命令，输出闭合切口轮廓、`ANSI31` 剖面填充与自适应防重叠标题栏 | ✅ 已实现 | `SS_SECTION_DRAW` / `Services/Drawing/SteelHlrDrawingService.cs`、`Commands/ModelingCommands.cs` |
| #11 | 缺少异形折板/瓦楞线条池壁建模与展开算量 | `SS_LINE_TO_PLATE` 与独立命令 `SS_PLATE_WAVE` 支持对称梯形波高/波长参数、最小波长保护与展开算量 | ✅ 已实现 | `SS_PLATE_WAVE`、`SS_LINE_TO_PLATE` / `SteelStructureBuilder.cs` |
| #12 | 希望支持三角堰、矩形水槽、锥形泥斗等非标异形钢板预设 | 新增 `SS_PLATE_WEIR`、`SS_PLATE_TROUGH`、`SS_PLATE_HOPPER`（外/内四棱台布尔差集空心壳体，圆形泥斗作为后续扩展） | ✅ 已实现（方形泥斗） | `SS_PLATE_WEIR`、`SS_PLATE_TROUGH`、`SS_PLATE_HOPPER` / `SteelStructureBuilder.cs` |
| #13 | 希望将已布置的三维管道支吊架原位转为二维俯视图 | 新增 `SS_SUPPORT_TO_2D` 命令，原位生成俯视线/圆弧/标注，可选保留(K)或删除(D)三维对象并无损保留 XData | ✅ 已实现 | `SS_SUPPORT_TO_2D` / `Commands/ModelingCommands.cs` |
| #14 | 放置支吊架等命令提示 `[旋转 90°(R)]` 但输入 `R` 无效 | 统一接入 `DragWithKeywords` 与 Jig 内部关键字循环，同步修复 `E/Z/A` 标高/高差/倾角锁定 | ✅ 已实现 | `SS_PIPE_SUPPORT_*` 及全仓库 Jig / `Services/Interaction/SteelPlacementJig.cs`、`AssemblyPlacementJig.cs`、`Commands/ModelingCommands.cs` |
| #15 | 支吊架出施工详图时管卡未按三维弧形输出 | 消隐出图管线接入 `ArcMeta` 真实圆弧投影，详图管卡与模型弧形一致 | ✅ 已实现 | `SS_DRAWING`、`SS_BATCHDRAW` / `Services/Drawing/SteelHlrDrawingService.cs`、`PipeSupportBuilder.cs` |
| #16 | 支吊架放置后无法通过夹点直接沿横杆移动管卡位置 | 在每个管卡中点新增约束移动夹点（Grip），拖动时沿横杆实时更新 XData 与三维实体 | ✅ 已实现 | `Services/Interaction/SteelGripOverrule.cs`、`PipeSupportBuilder.cs` |
| #17 | 施工详图、切面出图与节点详图需要「是否显示轴线」开关 | 新增 `IncludeAxisLines` 开关；节点详图独立划分 `SS_AXIS` 与 `SS_CENTER`，关轴线不误删螺栓十字与分度圆 | ✅ 已实现 | `SS_DRAWCFG`、`SS_SECTION_DRAW`、`SS_CONN_DXF` / `DrawingConfigWindow.xaml(.cs)`、`ConnectionDwgDrawingService.cs` |

---

## 二、2.1.0 UI 与交互专项改造反馈（9 条）

| 编号 | 问题 | 处理 | 状态 | 影响文件 / 命令 |
|---|---|---|---|---|
| U1 | 固定数量（≤ 6 项、非动态）枚举仍使用下拉框，需两次点击且不易一眼看全 | 全仓库扫描并统一改造为水平 `RadioButton` 组（点击即选，沿用 `DefaultMetrics.xaml` 与 `#2F6F9F` 强调色） | ✅ 已实现 | `WpfPropertyGridControl.xaml.cs`、`SectionCatalogWindow`、`CadSettingsWindow`、`LineToSteelWindow`、`LineToPlateWindow`、`ColumnBaseEditWindow`、`BatchDrawingWindow`、`DrawingConfigWindow`、`Array3DWindow`、`StructureRenumberWindow`、`AxisGridModelingWindow`、`StructureEditWindow` |
| U2 | 截面、材质、模板、出图比例、DXF 版本等大量或动态选项下拉不支持搜索 | 统一替换为 `SearchableComboBox`，支持输入关键词即时筛选；需自由手输的图层/样式与定尺长度下拉保留 `IsEditable="True"` | ✅ 已实现 | `WpfPropertyGridControl.xaml.cs`、`SectionCatalogWindow`、`LineToSteelWindow`、`LineToPlateWindow`、`DwgToDxfWindow`、`BatchDrawingWindow`、`DrawingConfigWindow`、`AxisGridModelingWindow`、`StructureEditWindow` |
| U3 | 「截面与螺栓管理」缺少统一材质库，碳钢与不锈钢密度及力学参数不便维护 | 窗口与 Ribbon 更名为**「截面管理」**（命令 `SS_SECTIONS` 不变），页签统一为「截面 / 螺栓 / 材质」；新增 `MaterialCatalogService`（碳钢 7850 / 不锈钢 7930 kg/m³，CSV 持久化），XData 仍仅存材质名，旧图缺失自动回退 `Q355B` | ✅ 已实现 | `SS_SECTIONS` / `Services/Catalog/MaterialCatalogService.cs`、`Views/SectionCatalogWindow.xaml(.cs)`、`Services/Modeling/SteelDataStorage.cs`、`Domain/Standards/ComponentStandardRegistry.cs` |
| U4 | 连续绘制每次重新打开都需要重选构件类型、截面、材质、方向与对齐 | `SS_LINEAR_CHAIN` 与 `SS_LINE2STEEL` 接入 `UserSettings` 自动记忆上次参数，下次打开自动还原 | ✅ 已实现 | `SS_LINEAR_CHAIN`、`SS_LINE2STEEL` / `Commands/ModelingCommands.cs`、`Views/LineToSteelWindow.xaml.cs`、`Services/Settings/UserSettings.cs` |
| U5 | 自动连接仅支持圆弧，工程中还需要折线切分或直角过渡，且缺少统一设置入口 | 新增 `CornerJointMode`（默认 `Arc`，半径 `0` 自动；新增 `AutoSplit` 支持等分段数/最大弦长/转角步长；新增 `RightAngle`），配置持久化于 `UserSettings` 并在 `SS_SETTINGS` 提供设置区，`SS_CORNER_JOINT`（含 `[模式(M)/半径(R)/切分(S)]`）、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` 共用 | ✅ 已实现 | `SS_CORNER_JOINT`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL`、`SS_SETTINGS` / `Domain/Enums/CornerJointMode.cs`、`Services/Modeling/SteelJointService.cs`、`Views/CadSettingsWindow.xaml(.cs)`、`Commands/ModelingCommands.cs` |
| U6 | 6 类柱脚节点在立柱旋转或埋入/杯口工况下出现朝向偏差、工作点偏移或加劲肋翻转 | 仅修正 6 类**柱脚节点**（不改动构件参数「柱脚基础」）：统一 `+Z` 向上局部坐标系、读取立柱旋转角与截面朝向计算 `WebAxis`、埋入段与杯口以 `Origin (Z=0)` 为顶面工作点向 `-Z` 延伸、修正外露式刚接柱脚三角加劲肋右手系法向 | ✅ 已实现 | `SS_CONN_BASE_*` / `Services/Modeling/Connection3DSolidBuilder.cs`、`Commands/ConnectionDetailingCommands.cs` |
| U7 | Ribbon 节点面板仅分「刚接与拼接」「铰接支撑柱脚」两大杂烩下拉，查找效率低且柱脚节点命名不统一 | 拆分为 5 个清晰下拉组：**梁柱连接节点(12) / 柱脚节点(6) / 支撑与斜撑节点(4) / 管桁架与网架节点(4) / 预埋与附属节点(6)**，6 类柱脚统一命名 `*柱脚节点`，保留原有色块风格与 0 新增图标 | ✅ 已实现 | `Domain/Standards/ComponentStandardRegistry.cs`、`SteelStructureSuite.Tests/MenuStandardsAndLinkageTests.cs`、`UiRoundFeaturesTests.cs` |
| U8 | 「帮助与规范速查」窗口需保留现有原生分栏 UI，不可替换为内嵌网页，同时同步 2.1.0 文案与命令选项 | 完整保留 `HelpManualWindow` 原生左右分栏（目录树 + 详情 + 复制命令 + 浏览器打开 + 导出 HTML + 底部提示），在 `ComponentStandardRegistry` 同步 2.1.0 新功能描述与命令选项提示 | ✅ 已实现 | `SS_HELP` / `Domain/Standards/ComponentStandardRegistry.cs`（`Views/HelpManualWindow.xaml(.cs)` 原 UI 完整保留） |
| U9 | 「关于」窗口中「用户反馈与打赏鸣谢」段落过长，在默认宽度下存在裁切/显示不全 | 精简为 1 行简短反馈说明 + 可点击链接（GitHub Issues / 2.1.0 反馈记录）与 1 行紧凑打赏鸣谢，在 560px 原宽度内完整显示、零裁切、零横向滚动，其余版式/颜色/字体不变 | ✅ 已实现 | `SS_ABOUT` / `Views/AboutWindow.xaml` |

---

- 历史早期反馈（v1.3.0 ~ v2.0.0）另见 [docs/FEEDBACK.md](./FEEDBACK.md)。
- 欢迎继续通过 [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues) 提交使用问题与新需求。
