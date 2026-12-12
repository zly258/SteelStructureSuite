# SteelStructureSuite 2.3.0 更新总结与复核说明

> 日期：2026-12-12　基线提交：`8ae4e5d`（2.2.0）　本轮版本：**2.3.0**（本地已编译/安装，未 commit、未 push）

## 一、本轮针对你反馈的改动

### 1. 计算书 DXF 乱码 → 只输出原生 DWG

- **乱码根因**：DXF 头部声明 `$DWGCODEPAGE = ANSI_936`（GBK），但文件字节此前按 UTF-8 写出。AutoCAD 按 GBK 解码 UTF-8 的中文即出现乱码。
- **内部兼容处理**：纯 C# DXF 字符串写出统一改为 GBK(936)（net48 原生、net8 通过 CodePages 提供程序注册），并保留单测校验字节确为 GBK，仅用于内部兼容与测试。
- **用户侧方案（本轮已落地）**：既然是 CAD 插件，计算书详图**只输出原生 DWG**：
  - 新增 `ConnectionDwgDrawingService.ExportComposedSheetToDwgFile(path, sheet)`，把已排布的 `ConnectionDrawingSheet` 1:1 写成 `.dwg`（DWG 以 Unicode 存文本，天然无代码页问题）。
  - 构件 / 管道支吊架计算书导出：只写 `.dwg` 与 `.html`，**不再生成 `.dxf` 文件**，输出文件名中也不出现 `dxf`。
  - DWG 写入失败时记录插件日志并保留 HTML 计算书，不再用 DXF 兜底。

### 2. 计算书图框与详图不一致

- 计算书图幅改为**跟随 `Drawing.SheetSizeIndex`（`SS_DRAWCFG`）**，不再硬编码 A3。
- 内框改为与 `SS_DRAWING` 详图一致：装订边 25 / 其余 10；右下角改用同款 **180×32 紧凑标题栏**。
- A3 逻辑内容按目标图幅**等比缩放**到内框，A1/A2/A3/A4 均贴合。
- 新增单测：不同 `Drawing.SheetSizeIndex` 下计算书 `DrawingSheet.WidthMm/HeightMm` 与标准图幅一致。

### 3. 模型管理恢复大图标并置首

- `SS_MANAGER` 在「库与管理」面板恢复为 32px **大按钮**，并排在面板最左（首位）。
- Ribbon 构建器改为：凡显式声明为 `RibbonLargeCommands` 的命令，一律渲染为大按钮。

### 4. 节点深化与节点库重复 → 节点库大按钮

- 「节点深化」面板更名为「节点库」，大按钮由 `SS_CONN_DETAIL` 改为 `SS_CONN_CATALOG`（节点库，图片分类浏览）。
- `SS_CONN_DETAIL` 与节点库功能重叠，已从 Ribbon 撤下；**命令保留**（可命令行调用），不删代码。
- 节点编辑、联动刷新、编号、报告、出图与 5 类节点下拉保持不变。

### 5. 自动连接默认「自动切分」

- `CornerJointSettings.Mode` 默认值与 `CornerJoint.Mode` 缺省改为 `AutoSplit`；设置窗口文案与默认选中同步。
- 记忆机制不变：已保存的上次设置仍优先读取，不会被覆盖。
- 改动最小：仅默认值，不重写切分算法。

### 6. 计算书入口收敛到「工程计算中心」

- 移除参数编辑窗（`StructureEditWindow`）底部「计算书」按钮，避免每个参数面板各自插入入口。
- 新增命令 `SS_CALC_CENTER`（工程计算中心），并在「算量出图」面板以**大按钮**呈现：
  - 全部构件计算 / 选择构件计算 / 节点计算 / 自动导出开关 / 打开报告目录。
- 输出到 `文档\SteelStructureSuite_Engineering\CalcReports\<时间戳>\`，逐件 DWG + HTML，并生成汇总 HTML；不再生成 DXF 备份。
- 建模后自动导出计算书改为设置项 `Calc.AutoExportAfterModeling`，**默认关闭**；可在计算中心内一键开关。

## 二、验证证据（本地）

- 编译：R23（AutoCAD 2019 / net48）、R24（2021 / net48）、R25（2026 / net8.0-windows）均 **0 error**；XAML 资源检查通过（35 个 XAML）。
- 单测：xUnit v3 进程内运行 **249/249 通过**（含新增图幅一致性、GBK 字节、默认值回归）。
- 安装：本机 `SteelStructureSuite.bundle` 已更新为 2.3.0，三版本 DLL `FileVersion=2.3.0.0`，`images` 120 构件 + 32 节点。
- 打包：`dist/SteelStructureSuite-2.3.0-setup.exe`（11.5 MB）、`dist/SteelStructureSuite-bundle-2.3.0.zip`（含 120+32 图）。
- 说明：本轮未新增 XAML 布局，仅删除一个按钮并调整单选文案；不依赖外部 UI 样式检查脚本。

## 三、重点复核项

1. `ExportComposedSheetToDwgFile`：以 `new Database(true,true)` 侧数据库 + `SaveAs(DwgVersion.Current)` 写 DWG，`RenderSingleSheet(skipFrameLayer:false, s=1.0)` 是否能在 AutoCAD 2019/2021/2026 稳定生成、图层/字体/标注是否正确。
2. 计算书「A3 逻辑内容 → 目标图幅等比缩放」的坐标变换是否存在越界、图框与内容重叠、标题栏遮挡。
3. 内部 DXF 测试字符串的 GBK 编码在 net48/net8 两种宿主下是否都生效（已加单测，但建议复核宿主加载）。
4. Ribbon 调整（模型管理置首大按钮、节点库大按钮、工程计算中心大按钮）是否造成面板过宽/溢出/命令遗漏。
5. 计算中心交互是否满足「全部/指定/节点」三类计算，且不破坏既有 `SS_COMP_BATCH_REPORT` / `SS_CONN_REPORT` 兼容。
6. 自动切分默认值是否会误伤旧用户已保存设置（应只影响新装/未设置用户）。

## 四、未做/边界

- 未改 XData、`SS_GRID`、MOVE 位移修正。
- 未重算或重写 116 类构件计算逻辑。
- 未更换 Ribbon 色块风格、未新增/替换图标。
- 未把「行业分类」做成 8 个大按钮（本轮聚焦你最近点名的 6 项；如需，可下一轮单独做）。

## 五、首轮复核结论与已修复项

首轮复核给出 3 项严重 + 5 项一般 + 5 项建议，已就地修复以下阻塞项：

1. **标题栏遮挡（S-1）**：内容映射底边抬升至 `44.0mm`（标题栏上方），`x=296` 竖线不再穿框；字高设 `1.8mm` 下限；缩放改为水平居中。
2. **计算中心关键字（S-2）**：`localName` 改为 `A/S/N/T/O/X`，`AutoExport` 改名 `Toggle`，恢复 `T/X` 快捷键并消除 `A` 冲突；补 `CommandFlags.UsePickSet` 与先选集捕获。
3. **GBK 单测假阳性（S-3）**：单测显式断言 `CodePage == 936` 且校验 `"钢"` 的 GBK 字节 `0xB8 0xD6`；`GetDxfWriteEncoding` 增加 `Assembly.Load` 兜底。
4. **批量导出覆盖（M-2）**：同名 `ComponentId` 自动追加 `_02/_03`，统计 DWG 成功/失败数量；失败项仅保留 HTML 报告。
5. **DWG 侧数据库（M-1）**：切换 `HostApplicationServices.WorkingDatabase`、设公制/毫米、`Dimtxsty=SS_CN`、`Limmin/Limmax` 与 `UpdateExt(true)`。

仍标注「需本地实测」：AutoCAD 2019/2021/2026 打开 DWG 的中文宋体/标注/视口；AutoCAD 2026 宿主内内部 DXF 测试字符串的 `GetDxfWriteEncoding().CodePage == 936`；Ribbon 在 1080p/125%/150% DPI 的宽度；旧 `CornerJoint.Mode` 回显。
