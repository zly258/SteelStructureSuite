# 工业直梯（16件） / Industrial access ladder (16 parts)

16件完整厂制直梯，含带孔安装板和八根真实梯棍。几何参考；不含焊缝实体、非承载或制造认证。

- 来源：[Ladder Drawing, L2001, page 1](https://www.jmsteeleng.com/projects.php)；原 PDF SHA256: `4bde9616af214317df40b2b14fa75d81164acedf5e30a9e1d24be3c18b800dab`。
- 本仓库仅发布独立创建的参数化几何和实际渲染，未复制原图、原厂图片、图框或客户资料，不声称原厂授权或制造/承载认证。
- 16 / 16 个实际 Manifold 零件有效；零明显正体积干涉、零未检对、无孤立零件。
- 22 个来源接口，0 个名义间隙待复核。
- 工程荷载缺失，未填入默认荷载；结构承载力未评估。
- Windows AutoCAD 实体真机未验证；独立原生 C# 语义几何门禁见 native_gate_report.json。

## 实际名义接口间隙
全部已声明接口在0.05mm内。

## 文件

- [DSL](../../../dsl/industrial_access/Vertical_Access_Ladder_16Parts.dsl.json)
- [Geometry QA](geometry_QA.json)
- [Native gate](native_gate_report.json)
- [Stock list](BOM.csv)

## 整体参数化编辑（固定拓扑）

同名 [参数定义侧车](../../../dsl/industrial_access/Vertical_Access_Ladder_16Parts.parameters.json) 增加梯棍净跨 420–650 mm、节距 260–300 mm、圆钢 D25/D28/D30/D32、上下安装中心位置。整体左右件对称平移、梯棍实际重建，不拉伸带孔侧板；梯身高度3292 mm、折弯几何和8根梯棍固定。原图 DSL 不变，修改后属于派生几何而非原图标准配置。默认和四种变型经真实 Manifold 16件/22接触验证，0 正体积干涉（容差0.001 mm³）。原生 CAD 真机放置和编辑仍待验证，不代表工业梯道规范合格。使用原图库放置或 SS_DSL_PLACE_PARAMETRIC / SS_DSL_EDIT_PARAMETRIC。
