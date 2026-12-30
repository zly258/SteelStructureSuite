# 装配裁剪、侧向约束、阵列镜像与门禁容差

## 1. 通用布尔贴面裁剪 `trimToHost`
所有显式结构节点支持顶层可选 `trimToHost: ["HOST_ID", ...]`：
- 引用的宿主节点 ID 必须排在当前节点之前。
- AutoCAD 构建时对存在干涉的宿主自动克隆并执行布尔差集贴面裁剪，同时校验裁剪后剩余体积为正，避免再手算 `sqrt(R² - y²) - 0.5` 并留出假间隙。

## 2. 宿主壁面侧向装配约束 `hostConstraint`
所有结构节点支持顶层可选 `hostConstraint`：
```json
"hostConstraint": {
  "hostId": "SHELL",
  "side": "inner",
  "clearanceMm": 0
}
```
- `hostId`：排在当前节点之前的宿主节点（支持 `ProfileRevolution` 筒体/环体、`EllipsoidalHead`、`SphericalCap`、`SphericalJoint`、`CircularTubePath`）。
- `side`：`"inner"` 或 `"outer"`。
- `clearanceMm`：可选允许间隙（`0 ~ 1000` mm，默认 `0`）。
- 几何门禁按实际径向区间校验：若声明 `inner` 却越出宿主内壁（例如 02R111 加强角钢圈误装到外壁），或声明 `outer` 却落入外壁以内，门禁会以精确字段路径 `$.structures[i].hostConstraint.side` 直接拦截报错。

## 3. 原生阵列与镜像 `pattern`
所有结构节点支持顶层可选 `pattern`（在几何门禁规划前自动展开为独立确定性 ID 的副本）：
- **`polarArray`（环形阵列）**：`axisOrigin`、`axis`、`count`（`2 ~ 512`），可选 `totalAngleDeg`（默认 `360`）或 `stepAngleDeg`。副本 ID 为 `<id>__P1`, `<id>__P2`, ...
- **`linearArray`（线性阵列）**：`direction`、`spacingMm`（`> 0`）、`count`（`2 ~ 512`）。副本 ID 为 `<id>__P1`, ...
- **`mirror`（平面镜像）**：`planePoint`、`planeNormal`，可选 `keepSource`（默认 `true`）。副本 ID 为 `<id>__M`。自动维持右手坐标系与正体积（含 `ProfileExtrusion` 轮廓逆序与 bulge 取反、`ProfileRevolution` 反向扫角、`CircularTubePath` 镜像）。

## 4. 向量容差、`validationPolicy` 与精准字段报错
- 显式单位向量与正交基校验容许 `±1e-4` 的 JSON 小数舍入误差（如 `[0.707107, 0.707107, 0]`），并在进入 ACIS 前自动执行 Gram-Schmidt 严格正交归一化。
- 超出容差或字段非法时，`DslGeometryGate` 输出精确字段路径（如 `$.structures[0].profileRevolution.axis`），不再笼统报 `$.structures`。
- `$.validationPolicy` 在 `mode: "strict"` 下允许 `enforceEngineeringReview: false`（仅发出 `DSL-GEOM-POLICY-NOTE` 告警，不再误拒收）；`mode != "strict"`、`allowSectionFallback: true`、`enforceConstructionBounds: false` 仍严格拒绝并指向具体字段路径。
