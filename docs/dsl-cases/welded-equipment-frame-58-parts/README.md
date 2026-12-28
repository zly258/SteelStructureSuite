# 焊接工业设备框架（58件） / Welded equipment frame (58 parts)

58件焊接工业框架，包含实际截面、15根端切杆件及钻孔钢板。几何参考；两处约1mm名义接口间隙待焊缝/图纸复核，不作结构或制造认证。

- 来源：[Frame Drawing, A[FR.531], page 1](https://www.jmsteeleng.com/projects.php)；原 PDF SHA256: `49b44af77fa9275f2c313b5979e64537b06b60fa95477405f2ed8d8a7c5c07a8`。
- 本仓库仅发布独立创建的参数化几何和实际渲染，未复制原图、原厂图片、图框或客户资料，不声称原厂授权或制造/承载认证。
- 58 / 58 个实际 Manifold 零件有效；零明显正体积干涉、零未检对、无孤立零件。
- 38 个来源接口，2 个名义间隙待复核。
- 工程荷载缺失，未填入默认荷载；结构承载力未评估。
- Windows AutoCAD 实体真机未验证；独立原生 C# 语义几何门禁见 native_gate_report.json。

## 实际名义接口间隙
- bm539_5 ↔ bm532: 1.000000 mm；未假定工程允许间隙或焊缝实体。
- bm539_5 ↔ bm548: 1.000000 mm；未假定工程允许间隙或焊缝实体。

## 文件

- [DSL](../../../workbench/tests/fixtures/archived_cases/industrial_frames/Welded_Equipment_Frame_58Parts.dsl.json)
- [Geometry QA](geometry_QA.json)
- [Native gate](native_gate_report.json)
- [Stock list](BOM.csv)
