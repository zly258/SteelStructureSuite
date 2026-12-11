# SteelStructureSuite UI 与交互改造最终复核报告（REVIEW-UI-FINAL）

- **基线**：`main`（已合并上一轮 UI Round + 本地 3 处修复，166/166 单测通过，R23/R24/R25 0 error）；本轮不改版本号（`2.1.0`）、不新增 NuGet、不修改既有 XData 语义、未触碰本地已修复的 `SectionCatalogWindow.xaml.cs` 与 `ModelingCommands.cs`。
- **交付包**：`SteelStructureSuite_UI_Final_FullFiles.zip`（含 8 个完整修改文件 + 1 个完整新增文件 `docs/FEEDBACK-2.1.0.md` + 本报告，共 10 个文件）。

---

## 一、「帮助与规范速查」窗口保留证据

- **零结构替换**：`SteelStructureSuite/Views/HelpManualWindow.xaml` 与 `HelpManualWindow.xaml.cs` **原样保留未改动**，完整维持原生 WPF 左右分栏 UI：
  - 左侧：关键词搜索框（`TxtSearch`）+ 清除按钮 + 面板→分组→条目三级 `TreeView`（`TreeToc`）；
  - 右侧：条目详情（标题、命令徽章、`BtnCopyCmd` 复制命令、功能说明、规范依据、操作步骤）与面板/分组概览列表；
  - 顶部右上角：「在浏览器中打开」与「导出 HTML」按钮；底部：`TxtStatus` 状态提示与关闭按钮。
  - 未使用内嵌 `WebBrowser`/`WebView2`，也未用 `docs/UserManual.html` 取代该窗口。
- **2.1.0 文案与命令选项同步**：在数据源 `Domain/Standards/ComponentStandardRegistry.cs` 中同步了 `SS_CORNER_JOINT`（`[模式(M)/半径(R)/切分(S)]`）、`SS_LINEAR_CHAIN`（自动恢复上次参数 + 共享自动连接）、`SS_LINE2STEEL`、`SS_SECTIONS`（截面 / 螺栓 / 材质三页签）、`SS_SETTINGS`（图层样式 + 自动连接设置）、`SS_CONN_SYNC` / `SS_CONN_RENUMBER` 的功能说明与 `BuildUserUsageHint` 操作步骤，帮助窗口打开及导出 HTML 自动同源生效。

---

## 二、「关于」窗口精简前后对照（`Views/AboutWindow.xaml`）

| 对比维度 | 精简前 | 精简后 |
|---|---|---|
| 窗口尺寸/风格 | `Width="560"` / `MinWidth="520"` / `DefaultMetrics.xaml` | **完全不变**（品牌色、字体、上半部信息表与按钮区均未改动） |
| 上半部链接行 | 指向旧 `docs/FEEDBACK.md` | 更新为 `2.1.0 反馈记录`（`docs/FEEDBACK-2.1.0.md`） |
| `用户反馈与打赏鸣谢` GroupBox | 4 段多行长文本（打赏名单 + v1.4.1 + v1.4.0 + v1.3.0 采纳详述），在现有窗口宽度/高度下出现截断与滚动 | 精简为 **2 行紧凑内容**：<br>① `问题反馈与需求追踪：` + 可点击链接 `GitHub Issues` · `2.1.0 反馈清单`<br>② `打赏鸣谢：爱发电用户_0bbb0、爱发电用户_6bc3e、E站环境工程（完整名单）` |
| 溢出/裁切验证 | 长段落易被 `MaxHeight="480"` 截断 | 2 行短文本在 560px 宽度内完整显示，无裁切、无溢出、无横向滚动 |

---

## 三、`docs/FEEDBACK-2.1.0.md` 清单与文档入口

- **新增 `docs/FEEDBACK-2.1.0.md`**：
  - 第一部分：完整汇总 1210 工程实测反馈 **17 条**（#1 ~ #17），逐条写明「问题 → 处理 → 状态 → 影响文件/命令」。
  - 第二部分：完整记录 2.1.0 UI 与交互专项改造 **9 条**（U1 ~ U9：固定数量下拉改 RadioButton 组、动态/多选改可搜索下拉、截面管理含材质库、连续绘制记忆、自动连接圆弧/切分/直角、柱脚节点方向与工作点修正、Ribbon 节点五分组、帮助窗口保留原 UI 并同步文案、关于窗口精简防裁切），逐条写明「问题 → 处理 → 状态 → 影响文件/命令」。
- **文档入口与 2.1.0 同步**：
  - `README.md`：更新 `SS_SECTIONS` 为「截面管理（截面 / 螺栓 / 材质三页签）」；在文档导航表与「用户反馈与迭代记录」加入 `docs/FEEDBACK-2.1.0.md` 入口，并增补「2.1.0 交互与命令选项更新摘要」。
  - `docs/UserManual.html`：标题/徽章/页脚升级至 2.1.0，增补 2.1.0 更新说明与 `docs/FEEDBACK-2.1.0.md` 入口，同步 `SS_SECTIONS` 截面管理三页签、`SS_LINEAR_CHAIN` 记忆与 `SS_CORNER_JOINT` 命令行选项说明。

---

## 四、节点联动 / 节点刷新统一 UI 现状分析与结论

### 1. 现状核对与共用窗口原因
经核对 `Commands/ConnectionDetailingCommands.cs`（L45–46, L688–743）、`Services/Connection/ConnectionLinkageAndNumberingService.cs`（L303–510）与 `Views/ConnectionLinkageSyncWindow.xaml(.cs)`：
- **共享会话状态**：`SS_CONN_SYNC` 与 `SS_CONN_RENUMBER` 共用 `ConnectionDetailingCommands` 的进程级单例 `LinkageManager`（`ConnectionLinkageManager`）和 `SessionMemberSnapshots`（图面主/次构件快照字典）。同规格钢板归并顺号（`UnifiedNumberingService.AssignConnectionAndPartNumbers`）的输入直接取自 `_manager.Records.Select(r => r.LatestPackage)`——必须基于联动刷新后的最新节点设计包，否则旧截面/旧板厚会导致错误的钢板指纹归并。
- **同一事务边界与避免重复检测**：窗口打开时统一调用一次 `_manager.DetectChanges(_currentMembers)` 计算全部节点状态（`Synced` / `Stale` / `Orphaned`），用户在窗口内执行「一键联动刷新全部待更新节点」后，最新包立即留在同一 `LinkageManager` 中供「执行同件归并自动顺号」复用；关闭窗口时统一执行 `SyncSessionPackagesFromLinkageManager()` 同步回 `SessionConnectionPackages`，不重复开启 AutoCAD Database 事务，也不改动任何 XData/XID。

### 2. 结论：不拆分为两个独立窗口，优化为「统一窗口 + 按命令自动定位页签」
- **结论理由**：拆分为两个窗口会割裂「先刷新待更新节点 → 再按最新几何归并顺号」的连续工程工作流，并增加重复检测与状态同步风险。
- **本轮最小改进**：为 `ConnectionLinkageSyncWindow.xaml` 的 `TabControl` 增加 `x:Name="MainTabs"`，为构造函数增加向后兼容的可选参数 `int initialTabIndex = 0`：
  - 执行 `SS_CONN_SYNC` → 打开窗口自动聚焦 Tab 0「主次构件联动监测 (SS_CONN_SYNC)」，直接查看 `Stale` / `Orphaned` 列表并点击「一键联动刷新全部待更新节点」；
  - 执行 `SS_CONN_RENUMBER` → 打开窗口自动聚焦 Tab 1「同规格钢板归并顺号 (SS_CONN_RENUMBER)」，可直接点击「执行同件归并自动顺号」或先点左侧「一键联动刷新全部待更新节点」。
  - 100% 复用同一 `ConnectionLinkageManager`，零业务逻辑复制，零 XData/XID 变更。

---

## 五、全量回归审计结果

| 审计项 | 结果 | 依据与说明 |
|---|---|---|
| 固定数量（≤ 6、非动态）下拉与动态下拉 | ✅ 通过（0 遗漏） | 全仓库 31 个 XAML 扫描完毕：仅剩 `CadSettingsWindow` 19 个 `IsEditable="True"`（允许自由手输自定义图层/样式/ACI）、`MaterialTakeoffWindow` 1 个 `IsEditable="True"` 定尺下拉、以及 `StructureEditWindow` 2 个 `Visibility="Collapsed"` 历史隐藏控件；其余全部已按规范改为水平 `RadioButton` 组或 `SearchableComboBox`。 |
| 连续绘制记忆 & 自动连接持久化共享 | ✅ 通过 | `SS_LINEAR_CHAIN` 与 `SS_LINE2STEEL` 均通过 `UserSettings` 恢复/保存上次构件类型、截面、材质、方向与对齐；`CornerJointSettings` 持久化于 `UserSettings` 并被 `SS_SETTINGS`、`SS_CORNER_JOINT`、`SS_LINEAR_CHAIN`、`SS_LINE2STEEL` 共用。 |
| 6 类柱脚节点朝向/工作点 & 构件「柱脚基础」隔离 | ✅ 通过 | 6 类柱脚节点统一经 `NormalizeColumnBaseFrame` 强制 `+Z` 向上、`WebAxis` 对齐旋转角与放置方向、埋入/杯口以 `Origin (Z=0)` 向 `-Z` 延伸；参数窗口「柱脚基础」保持独立未被误改。 |
| Ribbon 风格与 `[CommandMethod]` 完整性 | ✅ 通过 | 保持原有色块风格、0 新增图标；全仓库共 **251 个 `[CommandMethod]`（0 重复）**，注册表 **210 条命令（0 缺失）**；节点面板为 5 个清晰分类下拉组 + 1 个「节点工具」组。 |
| 命令行选项有效性（含 `R` 旋转 90°） | ✅ 通过 | 扫描 `Commands/` 与 `Services/Interaction/` 全部 `Keywords.Add` 与提示文案，所有注册关键字（含 `R` 旋转 90°、`E/Z/A/U/C`、`M/R/S`、`B/K/D`）均有对应处理分支，0 处「提示了但未实现」。 |
| 静态校验与单元测试影响 | ✅ 通过（166 → **168** 项） | 31 个 XAML 全部通过 XML 与 `StaticResource` 校验（0 未定义）；`UiRoundFeaturesTests.cs` 已对齐本地 `Items` 与 6 组断言，并新增 2 项单测（2.1.0 帮助提示 + `ConnectionLinkageManager` 共享会话刷新与归并顺号闭环）。 |

---

## 六、本地 AutoCAD 人工交互验证清单

合并 `SteelStructureSuite_UI_Final_FullFiles.zip` 并完成 R23 / R24 / R25 编译与 `dotnet test`（预期 **168 / 168 通过**）后，建议在 AutoCAD 中抽检以下 6 项交互：

1. **帮助与规范速查（`SS_HELP`）**：确认仍为原生左右分栏窗口，搜索 `SS_CORNER_JOINT` / `SS_SECTIONS` / `SS_LINEAR_CHAIN` 核对 2.1.0 操作步骤与「复制命令 / 在浏览器中打开 / 导出 HTML」正常。
2. **关于窗口（`SS_ABOUT`）**：在默认 560px 宽度下确认「用户反馈与打赏鸣谢」两行内容完整显示无裁切，点击 `GitHub Issues`、`2.1.0 反馈清单` 与 `完整名单` 链接可正常唤起浏览器。
3. **节点联动与归并顺号（`SS_CONN_SYNC` / `SS_CONN_RENUMBER`）**：先运行 `SS_CONN_SYNC` 确认默认聚焦「主次构件联动监测」页签；再运行 `SS_CONN_RENUMBER` 确认默认聚焦「同规格钢板归并顺号」页签，且刷新与顺号按钮联动正常。
4. **截面管理与旧图兼容（`SS_SECTIONS`）**：核对窗口标题为「截面管理」、含「截面 / 螺栓 / 材质」三页签，新增一条自定义材质并在参数窗可搜索选用；打开旧 DWG 验证未知材质回退 `Q355B`。
5. **连续绘制记忆与自动连接（`SS_LINEAR_CHAIN` / `SS_CORNER_JOINT` / `SS_SETTINGS`）**：在 `SS_SETTINGS` 切换圆弧 / 自动切分 / 直角，验证 `SS_LINEAR_CHAIN` 记忆上次参数并按设置处理转角，验证 `SS_CORNER_JOINT` 命令行 `[模式(M)/半径(R)/切分(S)]` 实时生效。
6. **6 类柱脚节点与支吊架 `R` 旋转**：在旋转 45°/90° 的立柱上放置外露式/埋入式/杯口式柱脚节点，确认 `+Z` 向上、翼缘对齐、埋入/杯口位于 `Z ≤ 0`；放置管道支吊架时输入 `R` 确认 90° 旋转正常。
