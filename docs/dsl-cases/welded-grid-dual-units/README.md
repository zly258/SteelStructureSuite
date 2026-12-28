# 双单元焊接钢格栅 / Dual-unit welded steel grid

## 来源及适用范围 / Scope

这是美国联邦公路局（FHWA Office of Federal Lands Highway）标准钢格栅两套**完整厂制焊接单元**。14 ft 安装使用 A 型 6 ft 单元 + B 型 8 ft 单元各一套；实际零件 35 件。只复建钢格栅本体，不包括独立现场混凝土、护翼、护角、支承垫、排水管和其他安装工作。它不是完整道路设施的施工模型。

This case reconstructs the two complete shop-welded steel grid modules of a nominal 14-foot cattle-guard installation, from the official FLH standard. It is a **geometry reference**, not a certified structural design or a full site-installation model.

- Source sheets: [FLH 619-1 (FP-24, approved 02/2026), page 1](https://highways.dot.gov/federal-lands/std-drawings/Std619-1.pdf#page=1) and [FLH 619-2 (FP-24, approved 01/2024), page 1](https://highways.dot.gov/federal-lands/std-drawings/Std619-2.pdf#page=1).
- Official listing: [FHWA FLH Standard Drawings](https://highways.dot.gov/federal-lands/std-drawings).
- The source PDF properties identify the author as **FLH Highway Design** and the drawings themselves identify USDOT/FHWA Office of Federal Lands Highway. Federal government work: [17 USC §105](https://www.copyright.gov/title17/92chap1.html#105). This repository uses source facts/dimensions and independently generated DSL and previews, not copies of the drawings or third-party images.
- W8×18 dimensions: [Siskin Steel Blue Book, page 7](https://www.siskin.com/wp-content/uploads/2025/03/Siskin-Steel-Blue-Book.pdf#page=7). Only the individual factual nominal dimensions are used; no table or source artwork is redistributed.
- Source SHA-256:
  - 619-1: `0fbbf7449f86bce828d9b10d8355e84230591fb9cf97f70dc7c21150db0c3759`
  - 619-2: `c501bffc1b470bfe1e24b9559b40bdb86d341c435eb453228272c40d58c0dab3`

## 几何与零件 / Geometry and parts

| Source information | Type A | Type B |
|---|---:|---:|
| Nominal unit width | 72 in | 96 in |
| Actual rail stock length | 71.25 in | 95.25 in |
| W8×18 beam, 77 in stock | 4 | 5 |
| Type II 3×3×3/16 in hollow rail | 13 | 13 |
| Beam pitch | 20 in | 21 in |
| Rail clear spacing | 3 in | 3 in |
| Complete fabricated parts | 17 | 18 |

The sheetwork specifies 3/8 in clearance at each nominal module boundary. The actual central gap is 3/4 in (19.05 mm). The 13 rails are visible in the plan and independently supported by the 14-ft Type II weight table; the source wording is ambiguous in OCR. At 3 in minimum clear spacing, a centered 13-rail series occupies 75 in of each 77 in W beam, leaving 1 in at either end. That is an explicit symmetric layout interpretation of the dimensioned standard rather than an invented source measurement.

The source table gives nominal W8×18 weight 1,053 lb using the 78-in opening; the BOM calls out the actual 77-in stock, whose nominal weight is 1,039.5 lb. The actual 26 rail stock lengths at 6.86 lb/ft total 1,237.37 lb, consistent with the source's 1,238-lb rounded estimate. The model preserves the BOM lengths. W8×18 uses 8.14×5.25 in, web 0.230 in, flange 0.330 in. HSS geometry uses the source nominal 3/16 in wall. Standard corner radii and root fillets are not specified, so the native sharp-corner nominal profiles are used and their geometry volumes are not equated to certified nominal weight. The section catalog uses the source nominal unit weights separately from geometry area.

The actual bounding dimensions are **4,248.15 × 1,955.8 × 282.956 mm**. The two modules deliberately remain separate. Their 117 rail-to-beam interfaces use the note 5 continuous 1/4-in fillet shop weld detail (both sides); the interface and weld prescription are documented, but weld metal solids are not modelled. Material choice is source A36 beam and source-authorized A500 Grade B copper steel rails, not a material certificate.

## 验证 / Verification

- Manifold: 35 of 35 valid positive-volume solids; 0 unintended positive-volume interference using 0.001 mm³ threshold. All 117 declared interfaces touch within 0.05 mm. Separate modules retain the specified 19.05-mm clearance, and all rail gaps are 76.2 mm. See [geometry QA](geometry_QA.json) and [BOM mapping](BOM.csv).
- The preview is rendered from the actual DSL geometry using opaque colored edge-shaded 2× supersampled Manifold mesh; it is a tight single axonometric image.
- Native C# independent geometry gate and separate strict report are recorded in [native gate report](native_gate_report.json). Native geometry precheck: 35 operations, 0 failed geometry checks, 0 engineering inputs in the geometry plan. The strict engineering route reports NotEvaluated (no actual load input), rather than inventing defaults to calculate spurious capacities. The source specifies AASHTO HL-93, but this geometry model does not convert that bridge loading into fictitious individual beam loads. **Structural engineering review is not evaluated**. Use the geometry commands only for modelling; retain strict engineering checks for actual design. The initial public case passed C# 741/741 and Python 17/17; AutoCAD 2026 SDK compilation passed with 0 errors and warnings, and DLL build output contains the exact DSL and its own thumbnail. Windows AutoCAD/ACIS runtime validation is still required.
- Python regression `workbench/tests/test_curated_grid_case.py` reloads the committed file without runtime section overrides and checks quantity, stock, bounds, contact, module gap, rail spacing and unintended intersections.

In CAD, open `SS_DSL_LIBRARY` and select the geometry-reference case. Run geometry precheck, then geometry-only placement, or `SS_DSL_BATCH_GEOMETRY_TEST` against the library folder. The case does not weaken or bypass the separate engineering gate.

## v2 整体参数化（可变横杆数量）

[参数定义侧车](../../../workbench/tests/fixtures/archived_cases/industrial_grids/Welded_Steel_Grid_Dual_Units.parameters.json) 支持每单元10–16根同型横杆（默认13，受≥50mm实际净间隙约束），主梁仍为A 4/B 5根。按真实型钢、梁长及净宽重新计算线性站点及接触接口，而非缩放。默认35件及117处接触仍匹配原图；实际Manifold变型：10根→29件/90接口，14根→37件/126接口，16根（梁长2400mm）→41件/144接口，全部零正体积干涉。四种配置477个实际平面接口的离线薄层布尔交叠实测面积与目标投影一致（10/13/14/16根分别10161.27/10161.27/10668/12000 mm²）；默认几何与原始无侧车模型逐件对称差体积0。原生CAD的AABB距离只用于分离筛选，不确认真实贴合。原始DSL、原图缩略图和源数据不变。用户变型不是FHWA原标准图，未经工程审查，原生Windows ACIS真机组增删/重开未核验。详见 [整体参数化规则](../../DSL_PARAMETRIC_ASSEMBLY.md)。
