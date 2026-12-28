# 整体参数化 DSL（固定拓扑 v1）

这是**真实几何再生**，不是把散件一起比例缩放。首个支持模型为 FHWA FLH 619-1/619-2 的 14-ft Type A+B 厂制钢格栅，保留 35 个构件、35 个稳定节点 ID 与 117 个声明接触接口。第二个支持模型为工业直梯 L2001（16 个构件、22 个声明接触接口）。其他真实图纸的 DSL 暂为明确几何参考，不声称已支持整体参数化。

## CAD 使用

1. 执行 `SS_DSL_BUILD` 选文件可用默认整体参数按 DSL 绝对位置和方向直接创建，不需输入坐标/方向；也可从原有 DSL 图库选择 FHWA 格栅或 L2001 直梯并点击“放置”，或执行 `SS_DSL_PLACE_PARAMETRIC` 选择它的 `.dsl.json`。其旁边必须有同名 `.parameters.json`。
2. 填写整体参数（回车保留默认），选择插入点和转角。整组按模型空间实际坐标创建，所有实体写入相同的 AssemblyGroupId、AssemblyGroupName，建立可选中的 AutoCAD Group；原源图不会被改写。
3. 执行 `SS_DSL_EDIT_PARAMETRIC`，点选整体中的任一构件，编辑尺寸/型钢。重新计算构件局部空间几何，保留组 ID、各实体句柄、位号和外观属性。所有新实体先在内存中校验，然后使用同一个 DWG 事务替换形体、保存参数和组记录。任何异常中止事务。没有工程荷载或承载力计算。
4. 如果原组构件被单独移动、删除、裁剪、改截面等，命令应拒绝直接覆盖；请先保留修改并明确决定如何重新建模。此版本不自动合并单件用户修改，也不支持改变数量/拓扑。原形体核验基于实际实体包围盒及体积、显式参数、身份；不是证明任意修改都能识别的几何等价算法。

实际 CAD 执行依赖 Windows AutoCAD / ACIS。离线测试与跨框架编译不等同于已完成真机测试；首次发布前须在本地验证放置、组选中、编辑、保存 DWG 重开后编辑、一个实体独立移动及锁层等异常回滚；复核实际接触、干涉和图元身份。

## Workbench

打开上述源 DSL，即可看到具名整体参数；修改后点击重建。Workbench 根据 recipe 生成每个构件的真实 Manifold 实体，检查无效实体、0.001 mm³ 以上体积干涉、声明接口的表面最小距离（0.05 mm）。支持恢复原参数与另存为新的**已展开几何 DSL**，不覆盖源文件。另存几何副本自身不携带 recipe，不冒充新的可编辑整体。CAD 中的整体实例才保存完整 definition 与 overrides。

## 数据格式及约束

原始 `.dsl.json` 保留源图尺寸、构件和出处；同名 `.parameters.json` 为独立 recipe，`sourceSha256` 锁定 LF UTF-8 原文件哈希。该哈希在任一内容修改后失效（须重新人工核验 recipe），不是用旧哈希授权任意更改。

- `parameters`：唯一英文标识符，`type` 为 length（mm）、integer、section；defaultValue 和用户覆盖值都是 invariant 字符串。长度/整数必须在明确 min/max 内；型钢只能从明确 choices 中选择，且存在当前真实型钢表。
- `bindings`：明确 nodeId 与允许的 target；仅可选择已有字段 originX/Y/Z、span/length/height/plateThicknessMm/bayCount、columnSection/beamSection/braceSection。每一目标只绑定一次。数值允许 `constant + Σ(coefficient·parameter)`，截面尺寸只允许实际 H、B、Tw、Tf；截面字段只允许对 section 参数直接引用。没有任意表达式、任意路径、脚本执行、递归或 eval。
- `constraints`：同样的仿射数值计算，要求不低于 minimum；不满足即阻止实例生成。
- `contacts`：明确节点 ID 对，不能引用不存在的构件或重复。Workbench 真实实体距离检查；原生 CAD 实际 ACIS 干涉检查及包围盒接口分离检查。包围盒通过不是焊接/贴合面积证明，原生真机仍需逐接口复核。
- `metadata.parameterization`：在生成的几何副本中保存源哈希、所用参数值和 DerivedGeometryOnly。源图的原始 metadata 只作出处，不能把用户变型称作标准图配置。

例如 FHWA 的 BeamSection 变更会从目录读取 H，调整梁中心高度到 H/2，横杆中心高度到 H+railH/2；RailSection 的实际 B 用于重新计算横杆站距与两端边距，梁、横杆长度独立计算，间隙约束拒绝不合理参数值。

L2001 直梯 recipe 提供五个参数：`ClearWidth`（420–650 mm，梯棍净跨）、`RungPitch`（260–300 mm，固定8根梯棍，首根中心离底端50 mm）、`RungSection`（实际圆钢 D25/D28/D30/D32）、`LowerMountCenter`（150–300 mm）及 `UpperMountCenter`（1800–2050 mm）。原图折弯侧板及孔板轮廓不变，左/右整套侧板与支架随净宽对称平移；每根梯棍按净宽重建，上下安装支架分别重算高度。默认严格还原 490 mm 净宽、300 mm 梯棍节距、D30、200/2000 mm 安装中心；该范围只做几何参考，不是梯道安全规范或制造批准。完整梯身高度3292 mm 与折弯轮廓固定，未宣称支持任意高度或梯棍数量修改。五种配置（原图、综合修改、下限、上限、D32单独修改）离线 Manifold 16/16 实体及 22/22 实际接触通过，无大于0.001 mm³ 的体积干涉；原生 CAD 真机未验证。

固定拓扑首版不添加数量变化、阵列重排、自动节点、工程荷载或任何自动核定。新增平台/楼梯/桥梁等 recipe 必须独立设计绑定、真实接口、合法区间，并在默认、改尺寸/改截面及边界全通过后才放进库。
