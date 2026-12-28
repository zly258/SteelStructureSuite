# 纵向双角钢桁架（名义主钢体系） / Longitudinal double-angle steel truss

## 原图与范围
- 美国华盛顿 Navy Yard General Foundry (Building 137)，American Bridge Company / Warren, Moore & Company，1918-01，order E2684，sheet 7，原始纵向桁架详图，HABS DC-442-A-10。
- 原件链接：https://tile.loc.gov/storage-services/master/pnp/habshaer/dc/dc0500/dc0570/photos/030696pu.tif
- 原图索引：https://tile.loc.gov/storage-services/master/pnp/habshaer/dc/dc0500/dc0570/data/dc0570cap.pdf ，第1页 A10。
- 原图直接核验：20'0"中心距，10'0"半跨，左右3"端P-P偏置，4'10½"面板水平距离，8'10"外高，8'5"P-P高度。上弦2L4×3×3/8×19'8½"，下弦2L4×3×3/8×19'3"，斜杆2L3×2½×5/16×9'2½"；AN7端节点板14×5/16×1'5"，P7节点板11×5/16×1'0"。
- 单榀LS1，非整厂房。Rivet 3/4"、hole 13/16"及2¼"×5/16垫圈图有标注，但未完整建立孔位和铆接加工关系，故不生成假铆钉、假孔、垫圈和荷载。截面按历史名义尺寸锐角表示，精确轧制圆角未公开。腹杆名义点线和下料长度固定，端部退距在P-P线成对居中；AN7的剪边形状为名义图读，非制造切边批准。
- 同宽3/8弦杆复用现有 L4x3x3/8_HIST，仅新增 L3x2.5x5/16_HIST，确切英制换算。
- 权利：LOC题名索引明确该照片为1981年复制GSA保存的承包商1918原图。LOC对政府自制图无已知限制、复制来源图可能受限 ([权利说明](https://guides.loc.gov/p-and-p-rights-and-restrictions/rights))。无首次出版和开放授权证据，作为私有研究候选，公共仓库需额外确认权利。仅独立生成尺寸事实和模型；不将原始TIFF或原图裁切发布到公共仓库。

## 几何验证
- Manifold实际独立实体 17/17，总 65248679.98625 mm³。
- 全部136对实体穷举交集，最大正交叠 0 mm³；阈值0.001mm³，无干涉。
- 声明连接26对，全部0.05mm内接触；无孤立构件。
- 双角钢必须以完整长腿贴合中央节点板，而非短腿趾部。基于实体内侧薄层体积/薄层厚度/杆长测量，12根角钢的实际贴合叶面宽度均为完整长腿：弦杆101.6mm、斜腹杆76.2mm。修正前仅有短腿趾厚接触（9.525/7.9375mm），单纯最小间隙检查未能发现此语义错误。12根角钢保留全部原截面、长度、方向和杆线，仅修正横向对称位置。26处中央板名义贴合面总面积由51,115.62 mm²增至524,788.16 mm²（薄层实测，非连接承载或焊接面积认证）。
- AABB(mm): [12.7, -80.16875, 0.0, 6083.3, 80.16875000000074, 2692.4]，实体外高2692.4mm=106in；实体物理长度不足20ft是因为两端存在名义轴线至构件边偏移，而非缺尺寸。
- 单张1600×1000 RGB、不透明白底、真实Manifold着色与特征边线、2倍抗锯齿轴测图。
- CAD C#/ACIS 真机尚未验证；新历史截面需要加入原生目录后实际执行几何预检。未做任何工程承载校核。
- 附逐件材料/尺寸表、完整QA JSON、SHA256。


[DSL](../../../workbench/tests/fixtures/archived_cases/industrial_trusses/Longitudinal_DoubleAngle_Truss.dsl.json) · [实际轴测](../../../workbench/tests/fixtures/archived_cases/industrial_trusses/Longitudinal_DoubleAngle_Truss.png) · [BOM](BOM.csv) · [Manifold QA](geometry_QA.json) · [原生语义门禁](native_gate_report.json)。
