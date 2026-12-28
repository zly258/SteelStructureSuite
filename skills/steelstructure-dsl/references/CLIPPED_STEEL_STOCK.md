# ClippedSteelStock：显式保留平面裁切的真实目录槽钢

仅面向可追溯图纸几何，非工程承载校核。当前只允许目录中真实单截面 Channel；不以包络盒或矩形代替型钢截面。先生成真实独立槽钢，再加工所有真实闭合 H/S/R 孔，再依次裁切。每刀必须实际移除正体积且保持一个连续实体。拒绝不切料、重复刀、跨越孔或安全边距的刀；不支持鱼嘴 F 或边缘缺口 N。

```json
{
  "id":"S1","structureType":"ClippedSteelStock","material":"UNSPECIFIED",
  "placement":{"mode":"world","origin":[0,0,0],"rotationDeg":0},
  "clippedSteelStock":{
    "section":"UPN200","spanMm":1000,"deltaZMm":400,
    "sectionRollDeg":0,"memberMachining":"", "role":"beam",
    "clipPlanes":[{"point":[50,0,0],"normal":[1,0,0]}]
  }
}
```
spanMm 是未切原料的水平投影，deltaZMm 是真实高差；轴线原点就是 placement.origin，轴向旋转沿原 LinearSteelMember 约定。clipPlanes 中的 point/normal 为未执行独立世界布置及偏航时、相对原料起点的 XYZ（不是截面 H/B/Z）。保留 dot(n,p-point)>=0 的一侧，法向量必须为单位向量，1–8 刀。同一 memberMachining 孔的 station/offset 一律仍为原型钢局部 H/B/Z 坐标，不以切后端点重定位。

整体参数 sidecar 明确支持 clippedStockSection、clippedSteelStock.spanMm/deltaZMm/sectionRollDeg、clippedSteelStock.clipPlanes[i].point[j]、clippedSteelStock.memberMachining[i].station/offset。默认值逐项再现实物图纸原节点；截面变更如需同步孔位和保留面必须同时绑定。不能用改变工程荷载、跳过加工或恢复未切原料来修复。

回归项：独立原创测试几何采用真实公制目录 UPN200，左右槽钢各7孔（4腹板孔和3变厚翼缘圆孔）及3个保留平面，真实净体积约 5,049,150 mm³。测试夹具仅验证真实加工原语，不是完整成套案例，也非制造图复刻。Windows 原生 ACIS 真机测试与实际工程批准另行记录。
