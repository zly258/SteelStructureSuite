# Rounded rectangular / square hollow sections

Use exact published or measured **OuterCornerRadiusMm** and **InnerCornerRadiusMm** in section catalogue columns 19/20 (zero-based 18/19); all four tapered-channel fields preceding them remain zero. Two blank/zero values retain legacy sharp geometry and are not evidence for an actual sharp product. An explicit pair must have positive finite values, uniform Tw=Tf, positive outer flats, inner radius >0, and OuterRadius−InnerRadius=Tw for this concentric-wall implementation. SquareTube requires H=B. Inconsistent or partial dimensions are rejected. Nonconcentric and variable wall products are not represented.

Do not infer a precise ASTM A500 radius from a tolerance upper limit or nominal wall thickness. The Steel Tube Institute notes that ASTM A500 outer corner radius is limited by a multiple of material thickness and differing calculation assumptions; this isn't a measured radius: https://steeltubeinstitute.org/resources/astm-a500/

Independent regression fixture: EN 10219-2:2019 Annex A.3, B.3, nominal cold-formed RHS100×50×5. Source specifies outer/inner nominal radii 10/5 for this thickness. Expected nominal area ≈13.4 cm², mass ≈10.5 kg/m and outer surface ≈0.283 m²/m; see https://www.botopsteelpipes.com/wp-content/uploads/2024/08/EN-10219-2-2019.pdf#page=15 and table B.3 page 33. This is an explicitly **design nominal** example, not a measured mill product. No new public catalogue designation is added.

CSV row for a locally imported independently named verification section:
`TEST_EN10219_RHS100x50x5,RectTube,100,50,5,5,0,0,0,0,13.4,10.5,.283,Manual,0,0,0,0,10,5`
In the CAD section catalogue use CSV/XLSX import or custom-section edit. Offline workbench uses its own resources/sections.csv; only add source-backed custom rows to your local test copy, retaining all existing rows. A DSL member references the exact imported name, not a new free-form section field. This explicit fixture is not a public stock designation and does not alter existing defaults.

Native stock uses exact bulged outer and inner regions and validates resulting area and extrusion volume. Offline polygons approximate arcs with ≤0.001 mm chord sagitta. For compound end-cut support, evaluate actual rounded rectangle support instead of its sharp bounding rectangle. Validate stock area, actual end-cut plane vertices and full mating surface.

Until tested with dedicated true faces, continuous curved sweeps, standard connection calculation/linkage, machining/DSTV, schematic side/oblique drawing are rejected for explicit rounded tubes. True straight/compound-miter stock, true rounded end view and previews are implemented. User-supplied radius data is required for source-exact fabrication claims.
