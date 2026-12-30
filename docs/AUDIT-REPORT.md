# SteelStructureSuite 全项目审计报告

- 审计日期:2026-12-30
- 审计版本:2.6.2(`csproj`、`iss`、`PackageContents.xml`、`Publish.ps1` 四处一致)
- 审计方式:只读静态审计 + 三目标编译 + 单测执行。未修改任何源码,未 commit/push。
- 严重度:P0 数据错算或损坏;P1 功能缺失或结果不准;P2 体验、一致性、文档;P3 代码卫生。

## 1. 基线结果

| 项目 | 结果 |
|---|---|
| R23(AutoCAD 2019,net48) | 编译完成,无 error(warning 数未统计) |
| R24(AutoCAD 2021,net48) | 编译完成,无 error |
| R25(AutoCAD 2026,net8.0-windows) | 编译完成,无 error |
| 单测 | 1009 个用例,46 个失败;其中 45 个为写临时目录被拒(`UnauthorizedAccessException`),属运行环境限制,不是代码问题;1 个原因待查 |
| `dotnet test` | 本机 NuGet 缓存缺 Newtonsoft.Json 13.0.3,测试宿主无法启动,需直接运行 `SteelStructureSuite.Tests.exe` |
| `Verify-DslLibrary.ps1` | 需要启动 CAD,本次未执行 |

> 单测的 160/162 基线需要在本机正常环境重跑确认。

## 2. 问题清单

### P0

| 编号 | 位置 | 问题 | 建议 |
|---|---|---|---|
| B-01 | `TakeoffDeepeningRules.cs` 113、137 行;`CuttingStockOptimizer.cs` 115 行;`MaterialTakeoffService.cs` 259 行 | 用 `TotalVolumeM3 <= 0` 判断"是钢材",但 `SteelStructureBuilder.cs` 6082、6105 行给钢板、花纹钢板、单折钢板都写了 `TotalVolumeM3 > 0`。所有钢板的重量、防腐与防火面积都不进入焊缝焊材估算和参考造价,套料长度合计也漏项 | 改用 `ShapeTypeName == "混凝土"` 或 `Material` 为混凝土标号来识别,不再用体积推断;补钢板单测 |

### P1

| 编号 | 位置 | 问题 | 建议 |
|---|---|---|---|
| A-01 | `dsl/**/*.parameters.json` | 270 个文件、1217 个参数的 `label`、`description`、`group`、`order` 覆盖率 0%;`DslDisplayText` 无参数名映射(350 个不同参数名),参数窗口很可能显示英文原名 | 批量补全中文元数据(交 Gemini 生成,本地校验) |
| A-02 | `dsl/其他/*` | 381 个 DSL 中 111 个没有 `.parameters.json`,不能参数化再编辑,违反"所有参数化 DSL 必须支持再编辑"。分布:01 框架与塔架 20、02 管廊与桁架 20、03 平台与夹层 20、04 楼梯与过桥 20、05 工业梯 18、06 工业区总成 5、07 工艺塔架 5、08 钢结构桥梁 1 | 为这 111 个补参数文件,或确认其为不可参数化的固定案例并在文档中说明 |
| B-02 | `TakeoffDeepeningRules.BuildFastenerPackingList` | 规格缺省静默按 `M20`,等级缺省静默按 `10.9S`,缺信息的螺栓被并入 M20 行 | 缺失时单列"规格未定"行并提示 |
| C-01 | `MemberMachiningGeometry.MaxTextLength = 16384` 与 `SteelDataStorage` 按 200 字符分块 | 加工描述上限与 AutoCAD 单实体 XData 16 KB 总上限接近,加上前 80 多个字段可能写入失败 | 在 CAD 内用满长度文本实测;必要时下调上限并在写入前校验总字节数 |
| D-01 | `Connection3DSolidBuilder.BuildBeamToBeamCopeSupport` | 梁梁切角支承没有建出切角:副梁翼缘未被切除,只有一块连接板、一块垫板和 3 个螺栓 | 补充切角几何 |
| F-01 | 全项目 | 171 处空 `catch {}`,集中在 `SteelStructureBuilder.cs`(19)、`SteelHlrDrawingService.cs`(19)、`SteelDataStorage.cs`(12)、`SectionSolidBuilder.cs`(10)、`PluginApplication.cs`(9)。建模与 XData 读写里的异常被完全吞掉 | 先加日志,不改行为 |
| G-01 | `MaterialTakeoffService`、`ExcelOpenXmlExporter` | 算量核心服务无单测;焊缝、造价、紧固件规则只有 3 处间接调用且无钢板用例,因此 B-01 未被发现 | 补汇总对账与钢板用例 |

### P2

| 编号 | 问题 |
|---|---|
| A-03 | `docs/COMMANDS.md` 只收录约 54 个命令,约 278 个未登记(`SS_CONN_*`、`SS_PS_*`、`SS_ZONE_*` 与各行业构件命令) |
| A-04 | 45 个命令在 Commands 文件以外无引用。多数为别名(如 `SS_CONN_EP` 对 `SS_CONN_ENDPLATE`)和内部画廊命令,需逐个确认是否缺 Ribbon 入口,重点看 `SS_COMP_*`、`SS_STANDARDS`、`SS_EXPORT_PDF`、`SS_PLATE_NEST`、`SS_BATCH_EDIT` |
| A-05 | 本机 NuGet 缓存缺 Newtonsoft.Json 13.0.3,`dotnet test` 无法启动 |
| B-03 | 每套紧固件固定"1 螺母 + 2 垫圈";扭剪型高强螺栓(10.9S)通常 1 垫圈,锚栓不适用此规则 |
| B-04 | 紧固件识别依赖中文子串"螺栓/锚栓",名称不含这两词的会漏 |
| B-05 | 防火涂装面积等于全部钢材表面积(系数 1.0),未按构件耐火等级区分;造价无焊材单价 |
| B-06 | 汇总"总体积"把钢板与混凝土体积相加,含义不清 |
| B-07 | 焊缝与焊材为经验系数(18 m/t、16 kg/t),`BuildCostSummary` 不能传入自定义系数 |
| C-02 | 没有专门的 `SteelDataStorage` 往返读写测试;读取侧 72 个长度门槛逐一对照下标无越界,但格式依赖位置下标,建议补字段对照单测 |
| D-02 | `SpaceGridWeldedHollowSphere` 只在水平面放 4 根杆,无上下杆 |
| D-03 | `EccentricBraceLinkStiffener` 的斜撑用实心长方体表示,不是型钢截面 |
| D-04 | `PurlinGirtBracketPlate` 的檩条长度 480、螺栓间距 ±40、C 型钢壁厚 15/3 写死 |
| D-05 | 51 个节点的焊缝只有示意几何,无长度、焊脚高度数据进入 BOM(B-07 的根因) |
| D-06 | 节点 BOM 螺栓数取自 XData 的 `BoltCount`,为 0 或缺失时静默不进清单;需抽样核对与三维螺栓数一致 |
| D-07 | `BraceBrbConnection` 与 `BraceGussetPlate`、`ColumnBaseShearKey` 与 `ColumnBasePlate`、`BeamColumnFlushEndPlate` 与 `BeamColumnEndPlateMoment` 共用同一构建方法,专有构造可能未体现 |
| E-01 | 裸 `<ComboBox>`:`CadSettingsWindow.xaml` 19、`DslLibraryWindow.xaml` 2、`StructureEditWindow.xaml` 2、`MaterialTakeoffWindow.xaml` 1 |
| E-02 | `SearchableComboBox.xaml` 第 34 行使用装饰符号"▾" |
| E-03 | `AboutWindow.xaml` 使用 `#3B82F6`、`#2563EB`、`#F43F5E`、`#F59E0B`;`DefaultMetrics.xaml` 有 `#B43B32`,偏离单一强调色 `#2F6F9F` |
| E-04 | 37 个 XAML 中仅 4 个库窗口带 Loading 遮罩,其余列表型窗口需逐个判断 |
| F-03 | 5 处 `Application.DoEvents`、3 处同步 `Dispatcher.Invoke`,有重入风险;库窗口约 6 处 `Task.Run` 需确认后台线程不访问 CAD 数据库 |
| G-02 | `DslThroughBolt`、`DslWeldedGrating`、`DslSphericalJoint`、`DslProfileExtrusion` 等 DSL 算子无单测 |
| G-03 | `ConnectionLinkageAndNumberingService`、`ExtendedConnectionReviewService` 无测试 |
| H-01 | `BatchDrawingService`、`DwgExchangeService`、`ModelSpacePdfExporter`、`SteelHlrDrawingService`、`JointDetailDrawingService`、`DxfOutOfProcessConverter` 无测试 |
| H-02 | 大文件维护风险:`ModelingCommands.cs` 6704 行、`SteelHlrDrawingService.cs` 5478 行、`ConnectionDetailingCommands.cs` 3696 行、`ExtendedConnectionDrawingBuilder.cs` 3647 行 |
| I-01 | README 称案例库共 112 套,`dsl/` 实际 381 个 `.dsl.json`(最近提交写 379 项) |
| I-02 | README 称 156 类构件,枚举 `ParametricStructureType` 成员数为 155,需核对 |
| I-03 | README 称 562 条截面,`DefaultSectionCatalog.csv` 实际 595 行数据 |
| I-04 | 测试中未搜到 `D:\working_dir` 字面引用,与"两个既有硬编码路径失败"的说法对不上,需在本机确认 |

## 3. 通过项

- 命令:332 个静态可识别命令名无重复(`DslCommands.cs` 用常量声明,另计)。
- 节点:51 类 `ConnectionType` 均有计算、复核、报告、命令入口、三维装配。
- DSL:381 个 `.dsl.json` 全部可解析,无重名,均有预览 PNG;270 个参数文件无孤儿、`sourceSha256` 未过期、默认值未越界。
- XData:读取侧下标门槛自洽。
- 事务:171 处 `StartTransaction()` 全部使用 `using`。
- UI:无渐变与阴影效果。
- 隐私:未发现硬编码用户路径、密钥或个人信息。
- 版本:四处版本号一致。

## 4. 未覆盖项(需 CAD 实机)

- 图纸输出质量(图框、标注、剖面)、`Verify-DslLibrary.ps1` 批量几何验证。
- 节点 BOM 螺栓数与三维一致性、XData 满长度写入、Undo/Redo 事务完整性。
- 大模型(1k/5k/20k 构件)性能与内存。
- ZWCAD 平台差异、AppStore 打包。
- 示意图与选型规则两个文件(`ConnectionSchematicGeometry`、`ConnectionSelectionRules`)的节点覆盖,首次检查时路径有误,待补查。

## 5. 整改路线图

| 顺序 | 内容 | 范围 | 验证 |
|---|---|---|---|
| 1 | B-01 钢板误排除 | 4 处判断条件 + 钢板单测 | 三目标编译 0 error,单测不下降 |
| 2 | F-01 空 catch 加日志 | 先处理 `SteelDataStorage`、`SteelStructureBuilder`,不改行为 | 编译 + 单测 |
| 3 | A-01、A-02 DSL 参数元数据与参数文件 | 数据文件,交 Gemini 批量生成,本地校验 | 校验脚本 + 抽查参数窗口 |
| 4 | B-02、B-03、B-04 紧固件规则 | `TakeoffDeepeningRules` | 单测 |
| 5 | C-01 XData 上限实测与写前校验 | `SteelDataStorage` | CAD 内实测 |
| 6 | D-01、D-07 节点装配 | `Connection3DSolidBuilder` | CAD 内三维检查 |
| 7 | I-01 到 I-03、A-03 文档同步 | README、COMMANDS.md | 与代码计数对照 |
| 8 | E-01 到 E-04 视觉规范项 | 需先确认哪些算例外 | 人工检查 |
| 9 | G-01 到 G-03、H-01 补测试 | 测试项目 | 单测数量上升 |

> 整改按项目规范执行:只做点名的最小改动,复杂开发交给 Gemini,本地负责合并、编译、测试与验收;推送远程前必须经用户确认。
