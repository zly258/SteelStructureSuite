# Exact circular stock sweep (geometry-only)
ProfileRevolution defines a true planar circle sweep of an explicit profile or circular tube in an arbitrary 3D plane, including vertical arcs and shallow camber. CAD uses exact Region/Solid3d.CreateRevolvedSolid. Offline Manifold approximates true circle geometry only for mesh display with a declared 0.002 mm maximum chord deviation and validates world bounds/volume against analytical values. No hidden polyline sweep or angle clamping.
- placement.mode = world, origin is the **axis center**, not the start point; rotationDeg is zero.
- axis and radialDirection are perpendicular unit vectors. Initial section centre = origin + radiusMm * radialDirection; positive sweep follows right-hand rule around axis. Radius 0 < R <= 10,000,000 mm. Signed partial angle 0.001 <= abs(sweepDeg) <= 359.999; explicit polygon annular stock additionally accepts EXACT ±360 (closed turn, never 359.999 as a hidden approximation). Full-turn circularTube is not allowed.
- Exactly one of profile (closed ordered non-repeating [radial offset, axial offset] polygon), or circularTube (outerDiameterMm and wallThicknessMm) is required. Entire profile must remain strictly outside revolution axis.
- role and explicit material source label. Optional sourceId. No structural/load approval. Never infer a missing bend radius, OD, wall or whether reference is inner versus centerline radius.
- Explicit extrusion/revolution nodes may share a geometry-only document with supported existing explicit independent stock/plates. No automatic connections in such documents, no reduced clash gate. JSON editing and rebuild preserve geometry definitions, and an exact source-hash sidecar enables restricted overall assembly edits.
- Native batch checks positive solids, bounds, original parameter XRecord, and interference. Actual CAD run still required.
- Example: center [150,0,950], axis [0,1,0], radialDirection [-1,0,0], radiusMm 150, sweepDeg 90, circularTube {outerDiameterMm:48.3,wallThicknessMm:5}; starts at [0,0,950], ends [150,0,1100], and faces are normal to their tangents. Distinguish centreline vs inner radius according to source plans.

## Extended capabilities (v1.0+)
- **光顺曲线段 `curveSegments`**：可替代 `profile`/`circularTube`，支持 `line`、`arc`（`mid` 三点或 `center`）、`ellipseArc`（`center`、`semiAxisR`、`semiAxisZ`、`startAngleDeg`、`endAngleDeg`）、`spline`（`points` 拟合样条），首尾连续闭合，直接以 AutoCAD 原生解析曲线生成面域回转（支持接触回转轴封闭封头）。
- **允许触及回转轴 `allowAxisTouch: true`**：对 `profile` 折线剖面允许 `radiusMm + rMin == 0` 封闭轴心，避免留出 1~4 mm 中心假孔；未显式声明时保持原有防触轴约束。
- **螺旋扫掠 `helixRiseMm`**：支持 `profile` 或 `circularTube` 沿 `CurveSweepService.CreateVerticalHelix` 做多圈螺旋扫掠（`|sweepDeg| <= 1080`，`|helixRiseMm| <= 1000000`），不可与 `curveSegments` 混用。
- **单位向量容差**：`axis` 与 `radialDirection` 允许 `±1e-4` 舍入误差并在规划阶段自动正交归一化，超差报错精确指向具体字段路径。

## Restricted assembly binding
Only existing `profileRevolution.radiusMm`, `profileRevolution.sweepDeg`, `profileRevolution.profile[i][0..1]`, `profileRevolution.circularTube.outerDiameterMm`, `profileRevolution.circularTube.wallThicknessMm` are supported. Use length parameters for distances, and angle parameters in degrees for sweep only; signed angles within ±359.999. Default affine values exactly reproduce source. Do not bind axes, radial unit vectors, identifiers, source metadata or topology. A nonlinear change requiring new normalized directions or a trigonometric sweep is not represented by this affine recipe. Validate all accepted edited states, never just render.

The only permitted coexistence connection is separately validated ThroughBolt between an ordinary centered independent stock member and explicit flat Polygon SteelPlate with proven bores and seating. Explicit profile primitives are never ThroughBolt hosts. Build all stock and explicit geometry before actual hardware, including clash checks against every earlier part. No automatic connections or ThroughBolt sidecar editing.

Full-turn polygon stock must stay strictly off the rotation axis, produce one actual connected bored solid, and meet the same independent analytic volume and bounds check. Use exactly 360 for genuine rings/turned washers; preserve topology and use fixed sweep when using sidecar parameterization. Do not bind a variable that transitions between partial and full topology.
