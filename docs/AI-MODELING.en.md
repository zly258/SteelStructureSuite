# AI-driven parametric steel modeling

[简体中文](AI-MODELING.md) · [Quick start](QUICKSTART.en.md)

## What the Skill does
The [steelstructure-dsl](../skills/steelstructure-dsl/) folder gives an agent the DSL specification, supported capabilities and modeling workflow. It is not a CAD plugin. Generate JSON instead of inventing CAD API calls. Individual native components retain editable parameters; a scene with explicitly placed members does not automatically provide globally linked assembly dimensions. Update the affected geometry and positions together and recheck fit-up.

## Installation
- In a Skills-enabled agent (such as a supported local WorkBuddy, Codex or Claude client), copy the complete skill folder into the client's configured Skills directory. Refresh the client and confirm it can read `SKILL.md`. Installation paths depend on the client and version.
- For other agents or web task modes (such as Gemini, Doubao or DeepSeek), attach the complete skill as reference files, including `SKILL.md`, `resources/` and `references/`. Archive reading, Python execution and downloadable output depend on that agent's capabilities; no universal automatic installation is assumed.
- The Skill contains no GUI, Python environment or CAD binaries. Install the independent [workbench](../workbench/README.md) separately. Agents without execution tools can still author DSL for local verification.

Read: [SKILL.md](../skills/steelstructure-dsl/SKILL.md), [JSON schema](../skills/steelstructure-dsl/resources/dsl-v1.0.schema.json), [capabilities](../skills/steelstructure-dsl/resources/capability-index.json), [sections](../skills/steelstructure-dsl/resources/catalog-sections.compact.json), [bolts](../skills/steelstructure-dsl/resources/catalog-bolts.compact.json), [usage](../skills/steelstructure-dsl/references/USAGE.md), and [drawing validation](../skills/steelstructure-dsl/references/DRAWING_VALIDATION.md). The Skill's canonical instructions are currently Chinese.

## A minimal working training example
Download [training-member.dsl.json](examples/training-member.dsl.json), an original teaching example outside the curated drawing library. It specifies one ASTM A36 W8x18 member, 1000 mm long, centered on its axis, extending from world origin along X. Actual offline Manifold result: one valid positive-volume part, approximately 1000 × 133.35 × 206.756 mm bounds, no inter-part interference. Native CAD execution and structural approval are not verified.

Note the `dslVersion`, `metadata.units`, strict `validationPolicy`, and the structure's material, placement, `geometry.span`, `sections.columnSection` and options. Save a copy, change span from 1000 to 1500, rebuild and verify the new length and unchanged section. This is geometry only: no design loads or capacity claims.

## Copy this prompt to your agent

> Act as a SteelStructureSuite modeling assistant. Read the steelstructure-dsl schema, capability index, section catalog, usage and drawing validation rules. Use only the provided drawing and BOM as dimensional evidence. Map part IDs, pages, original dimensions and unit conversion; report ambiguity instead of guessing. Use supported native parametric component types, real sections and documented machining features, not solid placeholder boxes. Preserve part IDs, materials, sections, placements and orientations. Without real design loads, mark geometry-reference; never invent loads or weaken the strict engineering policy for a pass. Rebuild the same DSL with the Manifold workbench, check BOM counts, extents, part validity, orientation, holes, slots, expected contacts and interferences. Review isometric and necessary section views, iterate on the same file, and deliver one compact colored opaque edge-lined isometric PNG, the DSL, source-dimension table and QA report. Clearly mark unsupported, nominal fit-up and unverified areas. Native CAD geometry testing and engineering approval remain separate; never claim either from a mesh check.

## Validation and placement

| Stage | How | What it establishes |
|---|---|---|
| Offline | Open the DSL or folder in the workbench, rebuild, inspect views and geometry, batch-export reports | Discrete Manifold mesh checks, not exact ACIS |
| Native geometry | `SS_DSL_CHECK_GEOMETRY`, then `SS_DSL_APPLY_GEOMETRY`; or `SS_DSL_BATCH_GEOMETRY_TEST` | Supported independent beams, columns and plates in native CAD; engineering not evaluated |
| Engineering gate | Provide real loads and conditions, then `SS_DSL_DRYRUN` and `SS_DSL_APPLY`; batch `SS_DSL_BATCH_TEST` | Software engineering checks and native CAD execution, not project-specific approval |

The gallery runs geometric preflight only; it does not create fictional project design loads. Offline workbench support does not cover every native connection, grid, linked object or machining option. Unsupported geometry must fail explicitly rather than be replaced with a default model.

## Curated drawing-derived cases
The [library manifest](../dsl/library-root.txt) specifies six references totaling 324 parts: welded grid (35), L2001 access ladder (16), 149A caged ladder (51), FR531 equipment frame (58), Ponderosa nominal primary bridge steel (147), and LS1 nominal double-angle longitudinal truss (17). The bridge covers its nominal primary steel only; documented nominal fit-up issues in the caged ladder and frame require review. See [case descriptions and provenance](../dsl/README.md). Third-party source drawings are not redistributed.

Place personal DSL files and matching PNG thumbnails in a categorized directory, select it in the gallery, and regenerate reports and pictures whenever DSL changes. Keep source permissions, geometric checks and engineering validation separate.
