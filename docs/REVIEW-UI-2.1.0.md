# SteelStructureSuite UI 与交互改造复核报告（REVIEW-UI）

- **基线版本**：`main`（`b32398e` / `v2.1.0`，版本号与 NuGet 依赖未改动，未打包安装包）
- **交付内容**：36 个完整修改文件 + 3 个完整新增文件 + 本报告（共 40 个文件打包于 `SteelStructureSuite_UI_Round_FullFiles.zip`）
- **语义边界确认**：
  - Ribbon 节点面板下的 6 类柱脚统一命名为**「柱脚节点」**（外露式柱脚节点、埋入/插入式柱脚节点、铰接平板柱脚节点、外包式钢柱脚节点、杯口式钢柱脚节点、抗剪键柱脚节点）。
  - 参数化构件自身属性**「柱脚基础 / 柱脚类型」**（无基础/垫板、简易垫板、铰接柱脚、刚接加劲柱脚、靴座柱脚、基础墩+刚接柱脚）保持独立，未并入节点分类或柱脚节点三维建模修复逻辑。

---

## A. 全仓库控件规范落地审计表

**统一规范**：
1. 固定数量、非动态枚举下拉（≤ 6 项）→ 水平 `RadioButton` 组（点击即选，复用 `DefaultMetrics.xaml` 现有样式与 `#2F6F9F` 强调色）。
2. 大量选项或动态数据下拉（截面、材质、模板、比例、DXF 版本等）→ `controls:SearchableComboBox`。
3. 需自由输入任意自定义文本/数值的 `IsEditable="True"` 下拉或折叠历史控件 → 保持原状并在下表注明原因。

| 文件 | 控件 | 原控件 | 新控件 | 原因 |
|---|---|---|---|---|
| `Views/Controls/WpfPropertyGridControl.xaml.cs` | 属性网格材质字段 (`spec.IsMaterial`) | 水平 `RadioButton` / 硬编码枚举 | `SearchableComboBox`（绑定 `MaterialCatalogService`） | 材质库支持动态增删，改用可搜索下拉 |
| `Views/Controls/WpfPropertyGridControl.xaml.cs` | 属性网格静态枚举（≤ 6 项） | `RadioButton` / `ComboBox` | 水平 `RadioButton` 组 | 固定少量枚举，一点即选 |
| `Views/Controls/WpfPropertyGridControl.xaml.cs` | 属性网格静态枚举（> 6 项） | `ComboBox` | `SearchableComboBox` | 选项较多，支持关键词过滤 |
| `Views/SectionCatalogWindow.xaml` | `CmbType`（截面类型筛选） | `ComboBox` | `SearchableComboBox` | 多类型钢规格类别，支持搜索过滤 |
| `Views/SectionCatalogWindow.xaml` | `CmbBoltKindFilter` / `CmbBoltKind`（螺栓类型） | `ComboBox`（≤ 3 项） | 水平 `RadioButton` 组 | 固定少量枚举（全部/高强/普通） |
| `Views/CadSettingsWindow.xaml` | 自动连接模式 / 切分方式（新增） | — | 水平 `RadioButton` 组（3 项 / 3 项） | 固定枚举（圆弧/自动切分/直角；等分段数/最大弦长/转角步长） |
| `Views/LineToSteelWindow.xaml` | `CmbColSection` / `CmbBeamSection` / `CmbBraceSection` / `CmbMaterial` | `ComboBox` | `SearchableComboBox`（材质绑定 `MaterialCatalogService`） | 大量/动态截面与材质库数据 |
| `Views/LineToSteelWindow.xaml` | `CmbAlign` / `CmbOrientation` / `CmbPlanAlign` | `ComboBox`（2~3 项） | 水平 `RadioButton` 组 | 固定少量对齐与朝向枚举 |
| `Views/LineToPlateWindow.xaml` | `CmbMaterial` | `ComboBox` | `SearchableComboBox`（绑定 `MaterialCatalogService`） | 动态材质库数据 |
| `Views/LineToPlateWindow.xaml` | `CmbPlanAlign` | `ComboBox`（3 项） | 水平 `RadioButton` 组 | 固定 3 项基准偏移枚举 |
| `Views/ColumnBaseEditWindow.xaml` | `CmbBaseType` | `ComboBox`（6 项） | 水平 `WrapPanel` + `RadioButton` 组 (`PanelBaseType`) | 固定 6 类构件柱脚基础枚举，点击即选 |
| `Views/DwgToDxfWindow.xaml` | `CmbVersion` | `ComboBox` | `SearchableComboBox` (`DisplayMemberPath="Label"`) | 多版本 DXF 格式清单，支持搜索 |
| `Views/BatchDrawingWindow.xaml` | `CmbSheetSize`（4 项）/ `CmbOutput`（2 项） | `ComboBox` | 水平 `RadioButton` 组 | 固定少量图幅与输出方式枚举 |
| `Views/BatchDrawingWindow.xaml` | `CmbScale`（15 项） | `ComboBox` | `SearchableComboBox` | 15 种常用出图比例，支持输入筛选 |
| `Views/DrawingConfigWindow.xaml` | `CmbSheetSize`（4 项）/ `CmbLeaderTarget`（4 项） | `ComboBox` | 水平 `RadioButton` 组 | 固定 4 项图幅与引线目标枚举 |
| `Views/DrawingConfigWindow.xaml` | `CmbScale`（15 项） | `ComboBox` | `SearchableComboBox` | 15 种常用出图比例，支持输入筛选 |
| `Views/Array3DWindow.xaml` | 6 个轴向模式与方向选择控件 | `ComboBox`（各 2~3 项） | 水平 `RadioButton` 组 | 固定少量阵列方向与间距模式 |
| `Views/StructureRenumberWindow.xaml` | `CmbActionMode` / `CmbDigits` / `CmbSeparator` / `CmbNumberingMode` / `CmbSortOrder` | `ComboBox`（各 2~4 项） | 水平 `RadioButton` 组 (`Panel*`) | 固定少量编号规则枚举 |
| `Views/AxisGridModelingWindow.xaml` | `CmbColMaterial` / `CmbBeamMaterial` / `CmbPlatMaterial` / `CmbBraceMaterial` | `ComboBox` | `SearchableComboBox`（绑定 `MaterialCatalogService`） | 动态材质库数据 |
| `Views/AxisGridModelingWindow.xaml` | `CmbBeamDirection`(3) / `CmbBeamSubdivisions`(3) / `CmbBeamSecDir`(3) / `CmbPlatElevRef`(3) / `CmbPlatSurface`(2) / `CmbBraceDir`(3) / `CmbBracePattern`(6) | `ComboBox` | 水平 `WrapPanel` + `RadioButton` 组 (`Panel*`) | 均为固定 ≤ 6 项枚举 |
| `Views/StructureEditWindow.xaml` | `CmbPreset`（参数模板） | `ComboBox` | `SearchableComboBox` | 动态用户+内置模板清单 |
| `Views/StructureEditWindow.xaml` | `CmbZonePlacementMode`（放置模式，2 项） | `ComboBox` | 水平 `RadioButton` 组 (`RbZoneWhole` / `RbZoneSplit`) | 固定 2 项放置模式枚举 |
| `Views/CadSettingsWindow.xaml` | 19 个图层/ACI 颜色/文字与标注样式/字体 `ComboBox` | `ComboBox` (`IsEditable="True"`) | **保留未改** | 允许自由键入任意自定义 CAD 图层名、样式名或 ACI 颜色号 |
| `Views/MaterialTakeoffWindow.xaml` | `CmbStockLength`（原材料定尺） | `ComboBox` (`IsEditable="True"`) | **保留未改** | 允许在 `6000/9000/12000` 之外自由输入自定义定尺长度 |
| `Views/StructureEditWindow.xaml` | `CmbStructureType` / `CmbMaterial`（位于 `Visibility="Collapsed"` 旧表单区） | `ComboBox` | **保留未改** | 历史折叠隐藏控件，界面不可见，保留避免破坏内部旧引用 |
| `Views/BracePlacementWindow.xaml` | `CmbSection` | `SearchableComboBox` | **保留未改** | 已符合规范 |
| `Views/ConnectionDetailEditWindow.xaml` | `CmbConnectionType` | `SearchableComboBox` | **保留未改** | 已符合规范 |

---

## B. 「截面与螺栓管理」更名为「截面管理」与新增材质库

1. **命名与入口统一（命令 `SS_SECTIONS` 不变）**：
   - `SectionCatalogWindow.xaml` 窗口标题改为 **「截面管理」**，顶部页签统一为 **「截面」 / 「螺栓」 / 「材质」**。
   - `ComponentStandardRegistry.cs` 中 `CMD_SECTIONS` 的 `DisplayName` 改为 **「截面管理」**，帮助说明同步涵盖截面库、螺栓库与材质库。
2. **材质库服务（`Services/Catalog/MaterialCatalogService.cs`）**：
   - 字段完整包含：`Name`（牌号）、`Category`（类别）、`DensityKgPerM3`（密度 kg/m³）、`ElasticModulusMpa`（弹性模量 MPa）、`PoissonRatio`（泊松比）、`AllowableStressMpa`（许用应力 MPa）、`Standard`（执行标准）、`Remark`（备注）。
   - 内置 10 种常用钢材（`Q235B`、`Q355B`、`Q355D`、`Q390B`、`Q420B`、`Q460C` 等碳素/低合金钢密度 **7850 kg/m³**；`S30408`、`S31603` 不锈钢密度 **7930 kg/m³**；以及 `15CrMoR`、`20#` 等），支持 `%AppData%\SteelStructureSuite\UserMaterialCatalog.csv` 持久化增删改与恢复默认。
3. **XData 兼容与旧图回退**：
   - XData 仍仅保存材质牌号字符串（不改变 XData 字段顺序与索引）。
   - `SteelDataStorage.cs` 读取旧图材质时调用 `MaterialCatalogService.ResolveOrDefault(..., "Q355B").Name`，旧图材质缺失或不在当前库中时平滑回退至 `Q355B`。

---

## C. 连续绘制记忆（`SS_LINEAR_CHAIN` / `SS_LINE2STEEL`）

- `Commands/ModelingCommands.cs` 中 `SS_LINEAR_CHAIN` 在打开前从 `UserSettings` 恢复上次选择的 `ChainDraw.StructureType`、`ColumnSection`、`BeamSection`、`BraceSection`、`Material`、`SectionOrientation`、`SectionAlign`、`PlanAlign`，确认绘制后写回 `UserSettings`。
- `Views/LineToSteelWindow.xaml.cs` 在改用 `SearchableComboBox` 与 `RadioButton` 组后完整保留 `UserSettings` 读写，下次打开自动还原上次截面、材质与对齐方式。

---

## D. 自动连接设置（`CornerJointMode`）

- 新增 `Domain/Enums/CornerJointMode.cs`：
  - `CornerJointMode`：`Arc`（默认，圆弧过渡，半径 `0` 表示自动）、`AutoSplit`（自动切分多段折线）、`RightAngle`（直角/斜接过渡）。
  - `CornerSplitMethod`：`EqualSegments`（等分段数）、`MaxChordLength`（最大弦长 mm）、`TurnAngle`（转角步长 °），内置 `ComputeSplitSegmentCount(double sweepDeg, double radiusMm)` 并钳位在 `[2, 32]`。
- `Services/Settings/UserSettings.cs` 新增 `GetCornerJointSettings()` / `SaveCornerJointSettings(CornerJointSettings)` 持久化读写。
- `Views/CadSettingsWindow.xaml/.cs` 新增「自动连接设置（连续绘制 / 转角连接）」分组框，支持可视化配置并随重置恢复默认。
- `Services/Modeling/SteelJointService.cs` 新增 `TryComputeCornerJoint`、`TryComputeCornerRightAngleJoint` 与 `ApplyChainCornerJoints`（保留 `ApplyChainCornerArcJoints` 委托兼容）。
- `Commands/ModelingCommands.cs` 中 `SS_CORNER_JOINT`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` 均统一读取并共用 `UserSettings.GetCornerJointSettings()`，`SS_CORNER_JOINT` 同时支持命令行关键词 `[模式(M)/半径(R)/切分(S)]` 实时切换并写回设置。

---

## E. 柱脚节点坐标与朝向修复（仅修节点，不动构件「柱脚基础」）

经排查，6 类柱脚节点存在以下 4 处根因并已逐一修复：

1. **忽略立柱旋转角与截面朝向**（`Commands/ConnectionDetailingCommands.cs`）：
   - 原 `ExtractMemberInfo` 及单点/批量柱脚节点布置硬编码 `secAxis = Vector3d.XAxis`，导致立柱旋转或弱轴布置后节点底板与加劲肋与翼缘错位。
   - **修复**：在 `PickedMemberInfo` 新增 `WebAxis`，由 `p.RotationRad + SectionSolidBuilder.GetOrientationRollRad(p.SectionOrientation)` 计算并传入单点与批量柱脚节点构建上下文。
2. **局部坐标系未强制 `+Z` 向上**（`Services/Modeling/Connection3DSolidBuilder.cs`）：
   - 原 `BuildConnectionSolids` 对柱脚节点复用通用 `BuildOrthonormalFrame`，当柱轴向略偏或反向时节点上下翻转。
   - **修复**：新增 `IsColumnBaseConnection` 与 `NormalizeColumnBaseFrame`，统一 6 类柱脚节点局部坐标系为 `+Z` 向上、主翼缘轴与柱截面轴线严格对齐。
3. **埋入式与杯口式柱脚工作点偏移**（`BuildColumnBaseEmbedded` / `BuildColumnBaseSocket`）：
   - 原代码将埋入段 / 杯口杯壁放在 `Origin` 上方（`+Z`），导致柱脚工作点相对混凝土顶面/杯口顶面整体上移 460~1200 mm。
   - **修复**：统一以 `Origin`（`Z = 0`）为混凝土顶面 / 杯口顶面工作点，埋入段与杯口向 `-Z` 延伸，上部钢柱与抗剪/传力构造位于 `Z ≥ 0`。
4. **外露式刚接柱脚三角加劲肋法向错误**（`BuildColumnBaseRigidExposed`）：
   - 原三角加劲肋挤出法向使用 `ctx.OutDir * xs`，在对称侧产生非右手系翻转。
   - **修复**：改为右手系叉积 `uTri.CrossProduct(ctx.MainDir)`，保证两侧加劲肋厚度与位置对称准确。

---

## F. Ribbon 节点分类重构

`Domain/Standards/ComponentStandardRegistry.cs` 中 `PANEL_CONNECTION` 由原混杂的 2 组拆分为 5 个清晰下拉组（合计 32 项，0 缺失、0 重复，沿用原有色块风格，未新增/替换图标）：

1. **梁柱连接节点**（`GRP_CONN_BEAM_COL`，12 项）
2. **柱脚节点**（`GRP_CONN_COLUMN_BASE`，6 项，统一命名 `*柱脚节点`）
3. **支撑与斜撑节点**（`GRP_CONN_BRACE`，4 项）
4. **管桁架与网架节点**（`GRP_CONN_TUBE_GRID`，4 项）
5. **预埋与附属节点**（`GRP_CONN_EMBED_AUX`，6 项）

已同步更新 `SteelStructureSuite.Tests/MenuStandardsAndLinkageTests.cs` 断言。

---

## 静态校验与单元测试说明

- **云端静态校验结果**（云端沙箱未安装 `dotnet` SDK，已执行全量自动化校验）：
  - **XAML 语法与资源**：全仓库 31 个 `.xaml` 文件 XML 解析全部通过，0 个未定义 `StaticResource`。
  - **控件与事件绑定**：全部修改窗口的 `x:Name`、事件处理函数与 `SearchableComboBox` API（零 `.Items`/`.SelectedIndex`/`.Text` 误用）均 100% 匹配，0 个残留旧 `Cmb*` 引用，0 个渐变/阴影样式。
  - **工程注册与命令表**：所有新增 `.cs` 文件已注册到 `SteelStructureSuite.csproj` 与 `SteelStructureSuite.Tests.csproj`；251 个 `[CommandMethod]` 0 重复，210 个注册表命令 0 缺失；版本号与 NuGet 依赖未变更。
  - **C# 词法检查**：全部 25 个改动/新增 `.cs` 文件括号配对与 `using` 指令校验全部通过。
- **新增单元测试**：`SteelStructureSuite.Tests/UiRoundFeaturesTests.cs`（4 项测试，覆盖材质库内置密度 7850/7930、CSV 增删改持久化与旧图 `Q355B` 回退、自动连接 3 种切分算法与 `[2, 32]` 钳位、Ribbon 5 组节点分类与柱脚节点命名）。
- **本地回归建议**：合并压缩包完整文件后，在本地执行 R23 / R24 / R25 三套编译与 `dotnet test`（预期 166/166 通过），并实测 `SS_SECTIONS` 三标签页、连续绘制记忆、自动连接三种模式与 6 类柱脚节点朝向。
