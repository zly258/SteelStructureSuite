# 护笼工业直梯（51件） / Caged industrial access ladder (51 parts)

51件完整厂制护笼直梯，含双梯梁、21根梯棍及真实弯板护笼。几何参考；两处约0.96mm名义接口间隙待复核；不含现场锚栓，非承载认证。

- 来源：[Structural Platform Sample, sheet 8, ladder 149A](https://summit-sd.com/)；原 PDF SHA256: `4b1339ded91a2adf4b6f401e1ce032630b8bf557b204432cc44e223a5af7270e`。
- 本仓库仅发布独立创建的参数化几何和实际渲染，未复制原图、原厂图片、图框或客户资料，不声称原厂授权或制造/承载认证。
- 51 / 51 个实际 Manifold 零件有效；零明显正体积干涉、零未检对、无孤立零件。
- 护笼圆弧角度按原半径和端点提高数值精度，设计尺寸不变；最精实体布尔复核零正体积干涉、零未检。
- 60 个来源接口，2 个名义间隙待复核。
- 工程荷载缺失，未填入默认荷载；结构承载力未评估。
- Windows AutoCAD 实体真机未验证；独立原生 C# 语义几何门禁见 native_gate_report.json。

## 实际名义接口间隙
- p150_1 ↔ p165_4: 0.959233 mm；未假定工程允许间隙或焊缝实体。
- p150_2 ↔ p165_4: 0.959233 mm；未假定工程允许间隙或焊缝实体。

## 文件

- [DSL](../../../dsl/industrial_access/Caged_Access_Ladder_51Parts.dsl.json)
- [Geometry QA](geometry_QA.json)
- [Native gate](native_gate_report.json)
- [Stock list](BOM.csv)
