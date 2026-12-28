# DSL 生成规范与验证参考

## JSON 结构
按照 resources/dsl-v1.0.schema.json 与 resources/capability-index.json。顶层字段 dslVersion、metadata、validationPolicy、structures、connections、axisGrids、gridModelings、assemblyGroups。构件 ID 唯一，geometry/sections/material/options/engineering 与原生类型匹配；连接通过 @struct:<id> 引用上游对象。世界坐标使用 placement.mode=world、origin 三维数组、rotationDeg。

单原生构件核验示例：仅一个 structures 项；connections/axisGrids/gridModelings/assemblyGroups 为空；decomposeToMembers=false；baseType=None。必须区分工程尺寸、支撑方式、绝对位置、型钢尺寸与与实际管道外径。参数缺失、非法枚举、截面不存在、数值非有限、空几何、截面不匹配及门禁拒绝都必须明确报错。

## 真实工程图纸重建

- 必须记录 PDF 在归档中的页码和原始页码、零件号、实测标注或 BOM 字段、原始单位、mm 换算公式、SHA256。
- 原生 DSL 的多独立构件世界坐标场景可在工作台中只读检查及批量出图；程序逐个执行原生几何入口，保持独立零件和前缀 ID。参数修改应回到 DSL 的对应 structures，而不是把场景误当单构件编辑。
- 矩形钢板按原标注长/宽/厚生成；异形板只使用有标注的真实简单二维轮廓。小板尺寸不应被普通构架的通用最小尺寸静默放大，超出原生最小值限制则阻塞。原生门禁使用实际板厚、垂直板高度与多边形实际包络，不采用通用框架的尺寸下限。
- 孔、切角、折弯与精确节点不能由一个 BOM 包络证明；不支持的几何标记阻塞，不偷换等效轮廓。真实工程完整模型、限定范围主构架和下料毛坯必须分目录并分别统计。
- 任何自动化四视图输出应核对源尺寸、几何比例、可见尺寸、零件数与干涉；极长型钢端面必要时用清楚标注的独立细节 FIT 视图，不改变实际模型。

## 参数化
从原生样例读同类型字段和约束，修改同一 DSL 的参数，不新建大量相似脚本。改变占位尺寸后必须再次校验、重建和核对几何。

## GUI 与本地 Agent
独立 workbench/ 不随 Skills 分发。项目根目录解压后双击 workbench/install.bat，再双击 workbench/start.bat；打开 dsl/，编辑、另存、浏览、批量生成图片。可使用 GUI 工具验证，但严禁依赖截图代替几何。支持 Python 的 Agent 也可调用同一 Python 模块；工作台根目录加入 Python import path 即可。

示例（在仓库根目录使用 Python IDE 或已有 Agent Python 解释器；需要安装 workbench 的运行依赖）：
    from pathlib import Path
    import sys
    sys.path.insert(0, str(Path("workbench").resolve()))
    from workbench.dsl import load, build_file, save_copy
    from workbench.engine import inspect_model
    path = Path("dsl/厂房框架与屋盖/000_PortalFrame.dsl.json")
    key, params = load(path)
    model = build_file(path)
    report = inspect_model(model)
    params["Span"] += 1000
    save_copy(path, params, Path("PortalFrame_variant.dsl.json"))

注意：上述示例只演示模块调用。在工作台中打开新文件重建。原生门禁必须重新运行。

## CAD 真机验证
在 CAD 中运行 `SS_DSL_LIBRARY` 打开扩展模型库。顶部「选择目录」切换用户库（递归分类目录，保存路径），「恢复默认」回到 `%LocalAppData%\SteelStructureSuite\DslLibrary`，不删除任何数据；内置库始终可切换浏览。外部目录不可访问时临时回退默认库并提示。可以将同名 PNG 放在 DSL 同目录，也可以选择归档的 `dsl/` 目录并保留相邻 `images/` 的相同分类结构。外部文件没有对应图片则不以默认构件图片替代。 大型库打开、刷新和切换目录时在后台可取消地扫描，显示当前来源与进度；每页 24 项，缩略图后台限并发解码。加载时禁用预检与放置，避免使用旧条目；取消加载可直接刷新。

将补丁按 README_先看.md 合并到对应 main 源码，编译加载插件。运行 SS_DSL_BATCH_TEST，选仅有 DSL 的样例目录。每份文件建立隔离 Database，输出原生 DWG、四个命名视图、实际几何/工程门禁诊断与 CSV/JSON。未完成、失败或不支持不得报告为成功。

## 原生能力清单更新（维护者）
随源码版本更新由已有原生能力导出器生成 schema、能力、型钢和螺栓清单。可用 CAD 的 SS_DSL_EXPORT_CAP；离线几何与视觉核验由项目根目录 workbench/ 的 Python + Manifold 复刻完成，原生落图与严格门禁由 CAD 的 SS_DSL_DRYRUN / SS_DSL_APPLY / SS_DSL_BATCH_TEST 完成。validate/apply 的输出可读取 canExecute、nodeResults[].findings[] 与执行状态；不依赖独立 CLI。
