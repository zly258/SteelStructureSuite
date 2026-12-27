# Issue #1 保冷管托建模修复候选

基线：main 2fe138889d40724627edac1b2882d19310ed4590（发布版本 v2.5.1 后的文档调整）。

## 根因

构件库 BuildParts 将保冷管托与 PTFE 管托共用分支，以实心保冷矩形块和两块矩形箍板代替真正的环形管托；SubHeight 仅用于名称而非径向尺寸。SS_PS_CRYO 专用命令另有一套数据/三维几何，遇到切割异常会保留完整圆环。两个入口的管道轴向和安装高度基准不同。旧线框、算量、型号不一致。

## 修复候选

- 共用 CryogenicSupportGeometry 和 CryogenicSupportSolidBuilder；实际 31 个实体组成，不生成裸管本身。
- 两片半圆 PIR 保冷瓦、两片外护壳、双道由四片半环构成的钢夹、八片带孔且剔除环段重叠的耳板、两片与夹环吻合的弧口立板、钢底板、四根有六角头和带孔螺母的螺栓。
- 共用局部 X 轴，构件库适配其现存 Y 轴约定，以保留旧参数放置方向。不修改 XData 格式。
- H = 底板底至裸管外壁最低点；OD、保冷厚度、长度、底板宽和高度按输入几何确定。不强行放大，不使用方块回退。专用工程命令未单设底板宽，宽度为明确的参考推导值。
- 管卡和外护壳的板厚、紧固件外形为近似参数化构造，不是 HG/T 21629 官方尺寸表。去除错误 E6/E7 标注；型号 CR-DN…-T… 为项目内部标识，不宣称 L1/L3 已按表选型。
- CAD 线框和参数框示意使用共享尺寸；算量拆为实际构件的七项，同一几何解析体积。现有单体持久化仍使用合并，增加体积一致性检查，避免将残缺结果写入图纸。几何构件在建模阶段并非靠简单布尔并生成。
- 深冷运行实际材料、绝热层、止推/导向、碟簧和双螺母等需另行项目核定，当前未模拟碟形弹簧，不声称热工/承载认证。

## 参考

- HG/T 21629-2021 的 L1/L2/L3 等型号索引：https://www.biaojianku.com/archives/710.html
- LISEGA 原厂保冷管托结构与安装：https://www.lisega.de/en/pipe-supports/roller-bearings-pipe-saddles-and-cryogenic-pipe-supports/?model=supportsforcoldandcryogenicapplications
- CPA 原厂保冷管托剖面：https://cpa-pipesupports.com/products/cryogenic-supports/

## 验证状态

1. 新建模器及共用几何类针对 Autodesk 官方 R23/24/25 参考程序集编译通过（用项目接口契约替代宿主相关完整程序集，非整个插件编译）。
2. 85 个纯逻辑链接源码按原测试项目的几何桩进行 Roslyn 编译通过；实际工程服务四组 DN150/200/250/400 可生成七项 BOM。DN150 按测试载荷计算为不安全，未忽略。
3. C# 参数域直接运行六组 OD 60.3、168.3、219.1、273.0、406.4、914.4，及不合法包络反例。
4. 使用 C# 输出的尺寸、独立 OCCT BRep 建立六组各 31 件，共 186 个实体。各实体有效、体积与 BOM 解析值匹配；216 组包围盒候选干涉以及与虚拟裸管的交集体积均为 0。实际渲染和 STEP 为这套独立 OCCT 实体，不是 AutoCAD 真机截图。
5. 已合入当前 `feature/zwcad` 分支：新建模器改为 `ZwSoft.ZwCAD` 命名空间；`SteelStructureSuite.csproj`、`SteelStructureSuite.DslCli.csproj`、`SteelStructureSuite.Tests.csproj` 已加入共享几何/建模源码。完整插件在 Windows 上对 ZWCAD 2026 官方引用编译 0 error、0 warning；候选原始版本也在独立临时目录中完成 AutoCAD 2019/2021（net48）与 2025/2026（net8.0-windows）引用编译 0 error。
6. 单测：698 项中 691 通过，7 项为既有环境问题（6 项沙箱禁止写入临时文件，1 项因工作区既有 DSL 库文件被删除导致内置库为 0）。新增保冷管托几何/工程/BOM 测试全部通过；旧回归基线重量因改为按真实构件体积算量由 29.58 kg 更新为 30.48 kg。
7. 真实 AutoCAD/ZWCAD 宿主运行（SS_PS_CRYO 与构件库放置、保存重开、夹点参数改变、不同旋转方向、2D 工程详图、ACIS 合并体积检查）仍须实机确认；当前无 GUI 宿主实测，不能宣称发行版已修复。标准尺寸表需对照正式 HG/T/SH 图样再校核。

## 发布条件

在实际 AutoCAD 中放置至少轻、中、重三个预设；与真实管线同轴且无穿插；可编辑/旋转/保存；所有必要件完整，BOM 一致；通过 R23/R24/R25 整体编译。然后更新构件预览图片和 Release，在 Issue #1 如实回复验证结果。
