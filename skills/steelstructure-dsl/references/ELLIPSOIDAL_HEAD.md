# EllipsoidalHead — 原生解析椭球封头原语（geometry-only）

`EllipsoidalHead` 用于卧式油罐、储槽及压力容器的标准 2:1 椭圆封头或高型椭球封头。AutoCAD ACIS 端使用原生解析 `Ellipse` + `Line` 闭合子午线剖面直接 `CreateRevolvedSolid` 旋转 360°，彻底消除多段折线旋转产生的一圈圈圆台棱纹与密集蓝色夹点。

```json
{
  "id": "HEAD_L",
  "structureType": "EllipsoidalHead",
  "material": "Q345R",
  "placement": { "mode": "world", "origin": [0, 0, 0] },
  "ellipsoidalHead": {
    "outerDiameterMm": 2600,
    "riseMm": 650,
    "wallThicknessMm": 10,
    "straightFlangeMm": 40,
    "axis": [1, 0, 0],
    "role": "plate"
  }
}
```

## 字段与取值范围
- `placement.mode = "world"`，`origin` 为封头曲面赤道基准面圆心，`rotationDeg` 为 `0`。
- `outerDiameterMm`：外径（`10 ~ 20000` mm）。
- `riseMm`：外表面曲面高度（`1 ~ 10000` mm）；标准 2:1 椭圆封头为 `outerDiameterMm / 4`。
- `wallThicknessMm`：等壁厚（`0.2 <= t <= min(outerDiameterMm/2, riseMm) - 0.2`）。
- `straightFlangeMm`：可选直边段高度（`0 ~ 5000` mm，默认 `0`），沿 `-axis` 方向延伸。
- `axis`：指向封头顶部的单位向量（允许 `±1e-4` 舍入误差，规划阶段自动归一化）。
- `role`：必填角色标签（如 `"plate"`）；`sourceId` 可选。

## 几何校验口径
- 解析体积：`2/3 * π * (ao²*bo - ai²*bi) + π * (ao² - ai²) * straightFlangeMm`。
- 支持函数法精确计算任意 3D 轴向包围盒，并通过 ACIS `SeparateBody()` 校验为单个连通实体。
- 仅用于几何建模入口（`GEOMETRY ONLY / ENGINEERING NOT EVALUATED`），不代表压力容器强度认证。
