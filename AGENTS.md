# SteelStructureSuite 项目规范（强制）

## 变更边界

- 只做用户明确点名的最小改动，不得顺手重构 UI、Ribbon、目录结构或命名。
- 不得把“优化”理解为换一套视觉风格；没被点名的界面一律不动。
- 复杂开发任务交给 Gemini 完成，本地只做合并、编译、测试与验收。

## Ribbon

- Ribbon 保持现有（旧版）色块风格，禁止改成新的大图标/自定义 Ribbon 风格。
- 不新增、不替换 Ribbon 图标；只允许微调文字、顺序和命令入口。
- 所有 `[CommandMethod]` 必须保留入口，命令与 Ribbon 的映射不得缺失或重复。

## UI 视觉

- 面板工具条、树节点、列表项一律纯文字，不加装饰图标或符号（如 ↻ ◎ ✎ ✕ ▾ ★ ☆）。
- 全项目单一强调色 `#2F6F9F` + 系统灰阶；禁止渐变、阴影、彩色徽标和彩色图标底。
- 构件/节点图片卡片使用纯白底 `#FFFFFF`、边框 `#E2E8F0`，选中态用 `#2F6F9F` 描边。
- 保持现有字号、行高、圆角、边框与间距，不得整体换肤或大改布局。
- 截面与参数输入界面**必须**复用项目封装的 `WpfPropertyGridControl`（截面自动使用 `SectionTypePickerControl` + `SectionPickerControl` 可搜索双下拉，材质/枚举使用 `SearchableComboBox` 或单选组），禁止另起炉灶手写临时表单或裸 `ComboBox`。
- 列表/目录/模型库窗口打开时须先立即显示界面并呈现白底 Loading 遮罩，数据与缩略图异步加载，避免阻塞主线程。

## 功能与数据

- 不得修改 XData 存储格式；旧图必须向后兼容。
- 参数化 DSL `.parameters.json` 参数定义支持可选中文元数据 `label`（显示名）、`description`（说明）、`group`（分组）、`order`（排序），向后兼容旧配方；所有参数化 DSL 创建后必须支持通过 `SS_EDIT` / 右键菜单整体再编辑。
- 轴网 `SS_GRID` / `SS_GRID_EDIT` / MOVE 位移修正不得回归，`AxisGridBuilder`、`AxisGridStorage` 不做无关改动。
- 新增构件/节点必须具备真实三维外形、可创建/编辑/导出，预览图必须由本地脚本生成。
- 新增节点必须包含主构件、连接板、螺栓等完整装配，不允许只画一块板。

## 验证与发布

- 修改后必须真实编译 R23/R24/R25（net48 ×2 + net8.0-windows），0 error。
- 单测保持 160/162 通过（仅允许两个既有硬编码 `D:\working_dir` E2E 失败）。
- 版本号统一：`SteelStructureSuite.csproj`、`installer/SteelStructureSuite.iss`、`installer/PackageContents.xml`、`tools/Publish.ps1` 同步。
- 推送远程前必须经用户明确确认；未确认不得 commit/push。
