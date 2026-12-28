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

## Verification levels

1. Parse and semantic validation; reject invalid IDs, type, section and shape.
2. Run native headless strict dry-run with construction and engineering review
   enabled. Preserve failures and warnings, including assumed default loads when
   the actual load case is not specified. A passing software gate is not a
   structural design certificate.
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
- Use a 0.001 mm³ intersection threshold for offline QA; report all remaining
  pairs. An intended welded/bolted interface must be identified individually;
  no blanket exemptions, no arbitrary boolean union to hide errors. A failed
  intersection/distance computation is unknown, not zero.
- Round holes in polygon plates use local XY (horizontal) or XZ (vertical):
  `plateContourSerialized="0,0;120,0;120,80;0,80|C:20,20,12;80,50,18"`.
  Each record is centerX,centerY,diameter in mm; full-through only. The full
  serialized string is at most 250 characters. Reject boundary-touching,
  overlapping, nonfinite or nonpositive circles, nonpolygon shapes and concurrent
  bolt arrays. No unsupported slot, taper, curved cut or end condition may be
  replaced with solid stock. Offline hole tessellation uses 128 segments; native
  patch uses cylindrical cutters and needs Windows CAD verification.
- `metadata.units` is an object (e.g. `{"length":"mm","angle":"deg","force":"kN","moment":"kN*m"}`),
  not the string "mm". Python decoding alone does not prove C# deserialization.
- Where a source has no engineering load, record unknown, keep source geometry,
  and report default design-check failures separately. Never invent smaller
  loads, change grade/section or disable strict gates to get a passing badge.
  Geometric preview may be delivered as such, with the failing report attached.
- A library entry must offer a useful system or assembly, not just one default
  stock member, flat plate or cosmetic variation. Keep minimal syntax fixtures
  separate from user-facing examples. Drawings with no verified reuse rights
  stay private; reference provenance and uncertainty in every deliverable.
