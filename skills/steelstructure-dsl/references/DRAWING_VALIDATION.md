# Drawing-based DSL validation / 真实图纸建模校验

## Evidence before geometry

Use the drawing's explicit dimensions, member marks, section identifiers, material,
units, revision and cross-referenced views. Store source URL, file SHA-256 and
page/entity identifiers in a separate mapping document. Dimensions from a bill of
materials alone describe a blank, not the finished piece. Do not replace a
missing AISC/EN section with an approximately equal GB section.

## Regression cases and failure boundaries

| Failure mode | Required behavior |
| --- | --- |
| Generic structural lower bounds enlarge a small plate | Rectangle uses its actual planar span/width and thickness; reject planar dimensions below 10 mm and thickness below 2 mm rather than quietly enlarging. For vertical plates the width of the engineering plane is the specified height. |
| Plate shape or orientation is ignored | A horizontal rectangle is placed in XY, a vertical rectangle in XZ. A polygon uses its supplied finite, non-degenerate, simple outline. The engineering review uses the polygon's actual bounding spans, not unrelated frame dimensions. |
| Invalid polygon falls back to a rectangle | Native semantic validation and the Manifold preview reject missing, self-crossing or degenerate polygon outlines. Do not generate compensating geometry. |
| Geometry plate thickness differs from engineering thickness | Use geometry.plateThicknessMm for both the model and the plate engineering input. A geometric minimum of 2 mm is not the engineering minimum. Do not change actual material, thickness or loads to pass review. |
| Multiple independent world-space structures are rejected or merged | Preview each supported native structure at its specified transform; preserve individual model/part identities. The combined preview is read-only, not an automatic connection or trimming operation. |
| Long thin stock produces an invisible end view | Retain original mesh, use a separately labelled DETAIL (FIT) pane if needed. Never change the geometry or pretend that all drawing views use the same scale. |
| Built-in library disappears after moving samples | The source of truth is root dsl/ plus images/. Build output and the installer copy the files to Library/Dsl and Library/Dsl/Thumbnails. The root library is verified through the native dry-run, not merely checked for existence. |
| Unsupported hole/slot, specialized plate shape, connection, or missing source parameter | Record the precise unsupported operation or missing source evidence. A rectangular blank or default component is not a complete model of the detail. |
| Correct size and zero gap, but wrong profile leaf contacts its mating plate | Confirm the intended local leaf, outward normal and face width/area from the connection detail. A toe-only line or narrow face touching a gusset is not equivalent to a full angle leg. See the mating-face acceptance procedure below. |

## Verification levels

1. Parse and semantic validation; reject invalid IDs, type, section and shape.
2. Run native headless strict dry-run when actual engineering inputs are
   available. For source geometry without loads, use the explicit geometry-only
   gate and retain the separate engineering status `NotEvaluated`. Preserve
   all failures and warnings; never invent a load to satisfy the strict gate.
   A passing software gate is not a structural design certificate.
3. Reconstruct each supported part through Manifold. Validate positive volume,
   correct bounds and orientation, expected quantities, distinct parts and
   unintended positive-volume intersections.
4. Render real opaque, colored, edged orthographic/axonometric views (2x AA).
   Review the generated images against the original drawing; do not reuse static
   library preview art or infer source dimensions from a mesh passing.
5. Run AutoCAD SS_DSL_BATCH_TEST on Windows to validate native CAD entities and
   DWG results. An offline test or successful SDK build is not an AutoCAD/ACIS
   runtime test.

Keep the DSL SHA-256, repository revision, diagnostics, model/mesh reports,
four-view images and source mapping together. Only publish original regression
fixtures or source-derived assets with verified public redistribution rights.

## Assembly acceptance (not merely watertight meshes)

- Every delivered assembly must have a source/BOM-to-DSL mapping, a declared
  connection graph (ID pairs and expected contact surfaces), real dimensions,
  section orientation and explicit unsupported details.
- Check every expected interface with actual solid distance (suggested modeling
  tolerance 0.05 mm, not a construction tolerance). AABB separation is only a
  lower bound for screening detached parts. Zero positive-volume intersections
  does not imply adequate connection. Never treat disconnected members as success.
- **Mating-face acceptance:** From the source connection section, record each
  interface's expected member/plate ID, actual local leaf (e.g. LegH vs LegB,
  web, or flange), outward face normal and intended contact extent. Confirm
  the same face is presented after all world and local rotations. The measured
  contact width/area must be consistent with the drawing, not simply positive.
  For an intended planar face, intersect a small diagnostic slab extending from
  that face with the actual adjacent solid, subtract any original positive
  overlap, and divide the added volume by slab thickness. Use two small
  thicknesses with convergent results; also measure the member's exposed face
  width (thin-layer volume / thickness / actual axial length) when applicable.
  For curved/point contacts use the appropriate source-declared contact type;
  do not apply a planar area rule indiscriminately. This is an independent
  inspection, never a modification of the delivered solid or an engineering
  weld-area calculation. Unknown or wrong contact faces stay `review`; record
  the source evidence, method, expected/measured values and failures in the
  external QA report. Do not invent extra JSON schema fields to store them.
- Real regression: `workbench/tests/test_ls1_mating_faces.py` verifies the LS1
  paired angle legs. The previous geometry had 17 valid solids, zero
  overlaps and all 26 gap checks passed, yet all 12 angles presented only
  9.525/7.9375 mm toe widths instead of the required 101.6/76.2 mm full legs.
  The correction retained stock lengths and member axes, and verified the
  actual face widths at 0.02 and 0.10 mm diagnostic thickness. This is a
  source-specific example, not a universal required dimension or tolerance.
- Use a 0.001 mm³ intersection threshold for offline QA; report all remaining
  pairs. An intended welded/bolted interface must be identified individually;
  no blanket exemptions, no arbitrary boolean union to hide errors. A failed
  intersection/distance computation is unknown, not zero.
- Round holes in polygon plates use local XY (horizontal) or XZ (vertical):
  `plateContourSerialized="0,0;120,0;120,80;0,80|C:20,20,12;80,50,18"`.
  Each record is centerX,centerY,diameter in mm; full-through only. The full
  serialized string is at most 250 characters. Reject boundary-touching,
  overlapping, nonfinite or nonpositive circles, nonpolygon shapes and concurrent
  bolt arrays. No unsupported taper or other cut/end condition may be
  replaced with solid stock. Offline hole tessellation uses 128 segments; native
  patch uses cylindrical cutters and needs Windows CAD verification.
- `metadata.units` is an object (e.g. `{"length":"mm","angle":"deg","force":"kN","moment":"kN*m"}`),
  not the string "mm". Python decoding alone does not prove C# deserialization.
- Where a source has no engineering load, record unknown, keep source geometry,
  and use the independent geometry-only entry, with engineering `NotEvaluated`.
  Never invent loads, change grade/section or bypass strict gates to get a
  passing badge. Geometry-reference status is not engineering approval.
- A library entry must offer a useful system or assembly, not just one default
  stock member, flat plate or cosmetic variation. Keep minimal syntax fixtures
  separate from user-facing examples. Drawings with no verified reuse rights
  stay private; reference provenance and uncertainty in every deliverable.

## Independent prismatic member end cuts

For real welded frames, retain the original stock length and express explicit
miter cuts, not a shortened or displaced whole tube. Optional
`startCutYawDeg`, `startCutPitchDeg`, `endCutYawDeg`, `endCutPitchDeg`
apply to independent LinearSteelMember and SteelColumn stock without column
bases. Supported sections: H/I/welded H (including unequal flanges), channel,
cold-formed U, equal/unequal angles, T/welded T, round/rectangular/square tubes,
welded box, round/flat/square bars. Other sections, including double sections,
castellated/corrugated stock, are not yet accepted for explicit oblique cuts.
Angles are finite signed degrees within ±60°. Local axes are X=section H,
Y=section B, Z=member direction. Let q=(tan(pitch),tan(yaw)). Each end's inset
is max(q·r) over the actual modeled profile r, NOT the enclosing rectangle.
Depth is max(q·r)-min(q·r). Circular stock uses analytic radius support;
asymmetric angles/T/unequal-flange stock use actual contour extremes.
For a plane z=s-q·r, the first segment stock ends at s-min(q·r), the second
starts at s-max(q·r). The two complementary cuts preserve material without
inventing clearance. Reject overlapping cuts, invalid profile dimensions,
or discard depth measured normal to the cut below 1 mm. Use actual cutting planes, not boolean union
or gaps created by changing member spans. Verify both end faces, each
source-declared mating interface, exact BOM length and section orientation.
The native schema, IR, Xrecord tail and round-trip must retain all four
angles. Any ACIS cut failure must fail the operation rather than retain
uncut stock. Headless and offline checks do not imply Windows execution.

When source stock lengths differ by 1 mm, retain the drawing length; identify
which member and mating interfaces are intended. Do not silently extend it.
Review welding/detail tolerance from the actual drawing or ask for missing data.

### 几何建模与工程校核分离（真实图纸复建）

- 原命令 `SS_DSL_APPLY`、`SS_DSL_DRYRUN`、`SS_DSL_BATCH_TEST` 保持工程门禁，不改变源文件 strict 策略。
- 真实加工图经常不提供荷载。使用 `SS_DSL_CHECK_GEOMETRY` / `SS_DSL_APPLY_GEOMETRY`（库中「几何预检 / 仅几何放置」）以及 `SS_DSL_BATCH_GEOMETRY_TEST`。此工作流只执行实际图纸几何，**不作承载力或规范合格结论**；CAD 图保留未经工程校核标记与溯源，批量报告为 review，不宣称工程通过。
- 首版此独立入口只支持明确的世界坐标 `LinearSteelMember`、`SteelColumn`、`SteelPlate` 组装，未实现的自动节点、轴网、编组及未知字段必须拒绝；不得用默认构件覆盖真正外形。显式截面、杆长、高度、板厚、轮廓、坐标必须有图纸证据。缺材质时保留 UNSPECIFIED，不为计算虚构钢号。
- **短杆件陷阱**：独立直杆水平跨度的实际建模下限为 50 mm，不是组装件通用的 250 mm。若 70 mm 圆杆变成 250 mm，装配可能出现大量交叠、超出包络；CAD 实体、下料表、预览和 Python 必须一致。低于 50 mm 拒绝并报告待增强，不增大尺寸。无柱脚独立竖直型钢（包括短圆钢扶手支撑）使用 SteelColumn 及实际 height ≥1 mm，原生实体、线框、捕捉点、BOM、Manifold 一致保留真实高度；带柱脚的结构柱仍保留原限制。几何通过不证明承载力。
- **孔和杆件的关系**：有贯穿杆必须先按真实孔位切板，分别查碰撞以及明确的连接距离；零干涉不代表连接正确。图纸同页单位制若标注冲突，应比较官方对应公制页并记录冲突，不自行猜测；尺寸链中的四舍五入保留证据。
- 根 dsl 库只收录真实工程图纸的有用完整成套案例（平台、楼梯、桥梁、屋架/空间桁架、管廊等），且公开复用许可已经核实。孤立板、短杆、毛坯、原生默认构件只允许内部复建或独立回归测试，不进入用户库。没有荷载的几何图、仅根据视觉猜测的孔位、缺构造细节的骨架不能冒称完整制造图或结构合格案例。

- 批量出图不能仅按外包络归并同尺寸构件：孔位、板厚、板轮廓与端切角不同就是不同零件。几何未校核状态不同的件也不得复用同一无标记详图。


## Compact machining and bent plates

- Polygon boundary: explicit points and circular arc tokens `A:cx,cy,r,startDeg,sweepDeg`; successive tokens joined by straight segments; polygon closure implicit. Polygon arc outlines use exact native bulged polylines and ACIS region extrusion, with analytic curve crossings, cardinal bounds, area, and hole boundaries. Workbench uses tolerance mesh (0.005 mm arc chord deviation; bounded hole discretization); mesh is not exact BRep. Reject nonadjacent tangential/self intersections, overlap, invalid holes, automatic bolt grid on curved polygon, and line/closure segments <=0.5 mm.
- Round holes: `|C:x,y,d;...`; repeated round holes: `|R:x,y,d,dx,dy,n`; obround through slots: `|S:x,y,width,totalLength,angleDeg;...`. Mixed round/obround holes: `|M:20,20,12;80,50,12,28,30` — each record has exactly three or five values; circles and slots may coexist in one suffix. Axis-aligned circular-hole subgrids: `|G:x0,y0,d,px,py,nx,ny;...` (pitches > diameter, integer counts, ≤256 total). Slot subgrids: `|J:x0,y0,width,totalLength,angleDeg,px,py,nx,ny;...` (positive pitches, integer counts, ≤256 total, exact capsule geometry). All cross-subgrid distances and edge clearances are checked. One suffix family per contour; maximum 250 characters, other suffix families retain 128 holes. Reject overlaps, tangent or outside boundaries, no automatic bolt grid.
- `PathExtruded` uses an open centerline with thickness `geometry.plateThicknessMm` and breadth `geometry.height`. Centerline in XY, or prefix `XZ:` for rising bends extruded symmetrically along Y. Use one valid offset footprint, not overlapping boxes. Native CAD uses exact line/arc offset curves, miter joins, bulged closed polylines and region extrusion for supported circular-arc centerlines; failure rejects the model, rather than replacing arcs with faceted solids. Manifold uses a bounded-tolerance mesh for visual QA, not exact BRep. Do not invent bend allowances. `|F:face,u,z,width,totalLength,angle` cuts a straight XY path face (zero-based segment, station u, height z); width=length means circular hole. No face machining on curved or XZ paths.
- Cage ladders: distinguish nominal rod diameter, actual larger through hole and documented weld clearance; check flat strip edges against the curved hoop rather than checking centerlines alone. Record gaps, don't silently resize parts.
- Library thumbnails use one actual opaque, colored, edged, antialiased isometric view with little whitespace. Multiple views serve QA only.

## Parametric member break / cut

`SS_BREAK_MEMBER` keeps both stock segments; `SS_CUT_MEMBER` keeps the selected side. Persist segment spans and cut angles rather than a one-time Boolean. Point/distance selects a perpendicular cut; three points specify oblique cuts for the supported independent prismatic sections listed above. Angles follow resized segment ends, not a fixed world plane. Reject linked/grouped/based/unsupported members; compare separately sliced ACIS volumes and extents before committing. SDK and headless tests are not native runtime tests.

## Source table reconciliation

For standardized welded grid units (e.g. FLH 619-1/619-2), distinguish nominal installation width, actual stock length, inter-module clearance, member stations and table weights. Check ambiguous OCR counts against the plan and nominal piece-weight estimate. Keep exact BOM lengths if the summary uses rounded nominal dimensions. Add independently sourced overseas profile dimensions to every native/workbench/skill catalog together; no nearby GB-profile substitution. An intentional clearance between separately installed modules is not a disconnected member failure. Record the nominal material weights separately from the idealized solid volume.

### Independent linear-member profile orientation
The native four profile poses are `Vertical`, `Flat90`, `Vertical180`, and `Flat270`. The workbench now reuses the same roll about the actual 3D member axis, including sloped asymmetric angles and miter cuts. `sectionAlign=Top/Bottom` offsets the native local Z by half effective H; `planAlign=Left/Right` offsets local Y by half effective B; the 90/270-degree poses swap H/B. These are the native baseline conventions (not a guarantee of global top bounds for sloped stock). The geometry-only entry declines non-default placement of other types instead of silently ignoring it. Invalid names or integer strings are errors, not defaults. For tapering towers that need true arbitrary roll or crimped angle/rivet details, do not invent equivalent symmetric stock.

## 踩坑记录与强制复核（几何通过仍可能构造错误）

以下问题都曾逃过“两两零干涉”/数值门禁，但放大图暴露明显构造错误。每次出图（HTML 计算书、批量图、DSL 预览/真机图）前必须逐项复核：

1. **空心方/矩管被拆成双 U 半管（`HOLLOW-SPLIT`）**
   - 现象：默认型钢目录缺少精确薄壁规格（如 `SHS150x150x5`、`RHS200x50x4`、`RHS100x50x2`、`SHS40x40x2`），建模时把每根方管拆成 A/B 两片 U 形 `ProfileExtrusion` 硬拼；AutoCAD 中每根柱、栏杆、包边中间出现通长拼缝，像开口薄皮槽钢而不是闭合方管，且柱顶敞口。
   - 强制纠正：空心方/矩管禁止拆双 U 半管；优先使用目录中精确标准型钢，确需显式轮廓时必须为单实体闭合带真实内孔（原生 `holes` 等可用形式）；目录与原语无法无损表达时记录缺失/待扩展，不得拼接冒充。`selfcheck.py` 对同轴同长成对 `-A/-B` 半管报 `HOLLOW-SPLIT`。

2. **楼梯扶手/斜梁/踏步空间错位**
   - 现象：扶手出现水平横穿、斜杆错位悬空断头，立柱与扶手不在同一坡度，踏步像悬空锯齿。
   - 原因：只核对零干涉/包络，没有核对斜梁—踏步—立柱—斜扶手之间的真实空间连线与坡度。
   - 强制纠正：出图必须看楼梯局部放大图；扶手顶杆/横杆与斜梁严格平行同坡度，立柱竖直落在斜梁/踏步上，踏步两端与斜梁真实搭接，顶平台门洞闭合；按构件 ID 逐段检查连接端距离与贴合面。

3. **转角护栏与梁端脱节**
   - 现象：转角处顶杆、横杆、踢脚板提前截断，与转角立柱之间留大缺口；`HN400` 主梁端头未与柱顶/侧梁严密包合，露出内部空心柱身。
   - 强制纠正：出图必须看转角局部放大图；转角护栏各道杆件连续闭合、端头伸至立柱中心或合理搭接，不留悬空大缺口；梁端/柱顶连接按实际截面尺寸核对包合与封板，不只看包围盒相交。

4. **辅助柱/管口孤立敞口**
   - 现象：辅助柱（如 `GZ2`）顶部无封板，直接显示为空心开口方管立在板边。
   - 强制纠正：所有独立空心柱顶/外露管口必须按来源配置端板/封板或明确注明图纸本身为开口；放大图逐个检查敞口与孤立构件。

5. **独立杆/柱截面键名写错（`beamSection`/`braceSection` 代替 `columnSection`）**
   - 现象：几何预检报 `DSL-GEOM-001：必须提供存在的实际截面；禁止默认替代`，例如 410 个 `LinearSteelMember` 全写成 `sections.beamSection`，而 `sections.columnSection` 为空。
   - 原因：`LinearSteelMember`/`SteelColumn` 的实际截面唯一读取 `sections.columnSection`；`beamSection`/`braceSection` 只用于框架/桁架等成套结构的多截面槽位，不会作为独立杆/柱截面生效。该问题可能通过 JSON Schema（键名合法）却仍被几何门禁拒绝。
   - 强制纠正：所有 `LinearSteelMember`/`SteelColumn` 必须写 `sections.columnSection`，且代号须逐字命中 `catalog-sections.compact.json`（如 `HN400x200x8x13`、`SHS150x150x6`）；目录缺失时记录缺失/扩展能力，禁止用相近规格或默认截面替代。生成后运行 `python skills/steelstructure-dsl/tools/selfcheck.py --fix` 自动迁移并校验目录命中（报错会给出相近可用截面）。

6. **强制出图复核清单**
   - 必看：楼梯局部放大图、转角局部放大图；必要时加柱脚、门洞、梁柱端部放大图。
   - 逐项核对：截面是否闭合单实体（无通长拼缝）、端部是否封板、杆件坡度/包合/连续性、是否存在孤立或悬空断头、同一构件编号体系下是否成对残留 A/B 半件。
   - 仅“零干涉 + 零无效实体 + 数值包络”不能作为构造正确或可交付证明。

## Arbitrary independent section roll

Use `options.sectionRollDeg` for a finite absolute signed rotation about the
member's own local +Z axis, within -360..360 degrees. It rotates local H
towards local B (right-handed). Do not use world Z rotation as a substitute.
Applicable to centered independent straight `LinearSteelMember` and
`SteelColumn` without automatic bases. Leave legacy `sectionOrientation`
at `Vertical` and both alignments at `Center`. Non-centered or based stock,
curved members and automatic corner transitions are not yet supported.
Persistent end cuts use the same rolled local H/B frame. Geometry and
round-trip validation are independent; rotated inertia/load engineering
analysis is not implemented, so nonzero explicit roll fails strict engineering
review rather than silently using unrolled section properties.

## Real stock-leaf bores and slots

For centered, independent, base-free straight H/I, equal/unequal flange welded
H, C/U, T or equal/unequal-angle stock, use `options.memberMachining`.
A semicolon separates features. Each record is ASCII/invariant-decimal:
- `H,Web,200,0,18` — true circular 18 mm through-hole at station 200 mm.
- `S,FlangeTop,400,40,14,28,0` — 14 mm wide x 28 mm total slot, along the axis.
- Angle leaves are `LegH` (extends along local H) and `LegB` (along local B).
- Other valid face names are `Web`, `FlangeTop`, `FlangeBottom`; a T has no bottom flange.

Station is measured from the original stock start along the local Z axis;
offset is the absolute signed local H coordinate for Web/LegH or local B
for flange/LegB. Slot angle is from +Z towards positive offset. The
specified hole/slot penetrates only the named leaf. Every operation is checked
against the actual cut volume (native analytic, Manifold with bounded circular
discretization). Reject overlapping holes, intersecting adjacent leaves and
actual retained end-cut half-spaces using the conservative leaf-local cutter box (opened notches retain stricter whole-stock envelope). Up to 128 explicit features in 16,384 characters.
The `SS_DRILL_MEMBER` and `SS_SLOT_MEMBER` commands append machining and
rebuild the original parameterized object only after verified subtraction.
Do not use these features to invent bolts/rivets or assume engineering edge
distances; those require source evidence and separate validation. The stock
cutting list retains gross procurement length and weight and exports the
actual machining instructions. Different fabrication keys do not share a
detail part number. Machined members cannot be split until feature remapping
is implemented, and strict engineering independently rejects unreviewed
net-section/connection calculations.

Rectangular slot and notch records are `R,Face,Station,Offset,Width,AxialLength`
(closed in one leaf), and `N,Face,Station,Offset,Width,AxialLength` (opening
to a genuine free edge). Width is transverse; AxialLength is along stock Z.
A notch center may lie outside the nominal member; only actual material
intersecting the specified rectangle is removed. The requested rectangle
must cross an actual free edge, not a connected web/flange junction.
For example, `N,FlangeTop,15,65,30,60` on H200x150 with a 12 mm
flange cuts 45 mm axial x 25 mm transverse x 12 mm at a free corner.
Do not use a notch across a cut end with an existing oblique plane, or
across an entire leaf. Rectangles use conservative overlap bounds against
other machining; no coincident or overlapping cutters. Native commands:
`SS_NOTCH_MEMBER` and `SS_RECT_SLOT_MEMBER`.

### Tapered-channel true flange circular bore
On explicitly tapered **Channel** stock with a complete analytic nominal profile,
only `H,FlangeTop,...` and `H,FlangeBottom,...` are additionally supported.
The bore axis is normal to the outer planar flange face; its full disk projects
strictly between the exact inner root and toe fillet tangent coordinates. The
inner face thickness varies linearly across the flange: use the actual thickness
at the bore center (not the catalog gauge thickness except at the gauge station).
A centered circular disk has exact average thickness equal to this center
thickness, so the analytical removed volume is πd²t(center)/4. The cutter
overshoots the thickest inner face and outer face by an explicit bounded margin,
and the retained stock/end-cut test uses its full conservative depth envelope.
Manifold verifies real removal using the tessellated disk area; ACIS separately
verifies removal against analytic volume. No tapered-flange slots, rectangles,
notches, fillet intersection, near-edge cuts, tapered I-beam flange, or automatic
flat-seat ThroughBolt is enabled. A physical bolted tapered seat requires an
explicit matching tapered washer and true contact validation. Do not substitute
flat washers, constant flange thickness, or fabricated stock. No engineering,
DSTV, or true-machine approval is implied.

### Independent tapered circular pipe
`options.memberTaperEndDiameterMm` changes only an independent centered,
base-free circular tube into a true linear-radius hollow frustum. The selected
PipeTube section is its uncut START outer diameter and radial thickness;
the option is the uncut END outer diameter. The member axis length remains
the uncut stock length. Existing end-cut angles are inscribed using each
end's actual diameter. Convert a dimension specified at an oblique cut's
axis intersection into its uncut stock radius before authoring. No other
machining, splitting, joints or engineering checks are supported for this
new tapered geometry. The nominal radial thickness is not a normal-wall
offset for steep cones; do not substitute it without source confirmation.
Render offline from the true Manifold hollow taper. Native ACIS volume and
end-cut checks exist, but CAD execution and topology must be verified in
the installed CAD. Do not treat a schematic or a source-traced undimensioned
curve as fabrication proof.

Supported stock end OD: positive, <=100000 mm; wall >=1 mm; smallest
inner radius >1.5 mm. Both yaw/pitch at each end are within ±60°, and
the cone generators must not be parallel to either cut plane; positive
central material must remain. Native engineering gate refuses taper even
in warn/disabled-review mode. Procurement BOM is gross tapered stock
(not post-cut mass); its label distinguishes the two diameters and radial
thickness. Workbench Save As preserves the taper and all four angles and
rebuilds before writing. The native property editor offers 0 to disable
taper; this is omitted rather than written as an explicit zero to DSL.

### Explicit single 90-degree folded plate (B90)

Use `SteelPlate`, `geometry.height` = actual common bend-axis length L (10–1,000,000 mm), `geometry.plateThicknessMm` = actual t (2–10,000 mm), `options.plateShapeMode=PathExtruded`, `plateOrientation=Vertical`, `planAlign=Center`, `plateSurfaceType=Plain`, no bolt grid/decompose/base or unrelated geometry operations. B90 is not the legacy mitered/wave path. No source radius or dimensions may be guessed.

Compact `plateContourSerialized`, ASCII numeric text ≤250 characters:
`B90:R,rx,ry,rz|A:0,0;L,0;...|B:0,0;L,0;...|HA:u,s,d;...|HB:u,s,d;...`.
- R = explicit inner bend radius (≥0.1 mm; R+t ≤100,000 mm), outer radius R+t. rx/ry/rz = explicit right-handed local X,Y,Z rotations (degrees ±360), applied X then Y then Z before ordinary placement rotation/translation.
- Each wing A/B is its own simple straight-segment polygon in (u,s) = bend-axis station from 0 to L, distance away from tangent. Both start exactly `0,0;L,0`; all other vertices have 0≤u≤L and s≥0.1. No duplicate closing vertex, degenerate/self-crossing edge, gap, overlap or missing tangent interval. Unlike the generic extruded path, the outer edges may differ and be concave.
- In pre-rotation coordinates, bend center at origin, bend axis local +Y. A occupies X∈[-(R+t),-R], Z=-s; B occupies Z∈[R,R+t], X=s. Quarter annulus occupies X≤0, Z≥0. Placement origin is the bend-axis center at station 0, not the wing corner.
- Optional HA/HB circular through-holes in their respective wing's (u,s,d), true normal to the flat wing; complete material clearance to all polygon edges and other holes. Each suffix once; d≥0.1 mm. No slot/curved wing boundary, hole crossing tangent, bend-area hole, variable axial bend width, bias-cut bend end, multiple folds or non-90 degree fold; reject rather than simplify.
- Native CAD receives exact concentric arcs (bulge/closed region/extrusion) and exact circular hole cutters; both wings and bend join at true tangent faces, with actual volume and additional disconnected body checks. Offline Manifold uses an inscribed mesh, sag ≤0.001 mm, and verifies body connectivity/analytic volume. Native Windows/ACIS runtime and engineering/manufacturing not implied by compilation or Manifold.
- Use the explicit geometric-only command, never a strict engineering pass. Material volume and net theoretical weight are not formed-sheet allowance, K-factor, springback, flat-pattern, tooling or weld calculation. Do not invent any of them.
- The exact compact text is retained through DSL, template, Xrecord and Save As. Native parameter editor exposes B90 text (set both wing tangent lengths together); generic outline point edits, wireframe persisted substitute and incompatible modifiers are refused. Only use original fully verified, rights-cleared source dimensions.

## Circular branch fishmouth (explicit geometry only)
For independent constant-diameter circular hollow PipeTube stock, use
memberMachining: "F,Start,140,0,0,0,1,0,0;F,End,160,0,0,800,0,1,0".
A record is F,Start/End, actual host OD, point on host axis X,Y,Z,
host-axis direction dX,dY,dZ, all in rolled branch local H/B/Z frame
(Z from uncut branch start). Direction is normalized. Stock endpoints
are explicit; no automatic relocation, default host, inferred wall or weld.
One per end only, without other machining or taper. A single F may be paired with a normal miter exclusively on the opposite end, with conservatively disjoint removal intervals. Entire terminal
disk must be strictly inside host cylinder; nonparallel axes and nonoverlapping
conservative cut intervals must leave central annular tube. Reject uncertain cases.
Real ACIS cylinder subtraction or Manifold tolerance mesh is independently
checked against annular exit-depth integration. Actual host and engineering
connection remain caller responsibilities.

The strict equal-OD limit is also permitted only for truly centered intersecting circular host/branch axes (OD difference and endpoint-to-host axis distance ≤1e-9 in local millimetres/unit frame; sin²(angle)≥.01). Two terminal rim tangent points are intentional; exact annular exit volume uses a smooth one-dimensional integral, divided by sin(angle) for oblique centered axes. Every offset, almost parallel or smaller-host case retains rejection. Actual host contact still must be independently verified.

Shallow prismatic allowance also permits strictly symmetric H/I and welded H with no unequal flange/unrelated dimensions, including explicit real parallel-root fillets. Original finish planes and length remain immutable; the same exact stock/removed/final volume checks apply. Tapered variable-thickness/asymmetric sections remain rejected in this extension.
