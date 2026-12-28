# SteelStructureSuite user manual

[简体中文](UserManual.md) · [Quick start](QUICKSTART.en.md) · [AI modeling](AI-MODELING.en.md)

## Choose the right workflow
- Native CAD plugin: create and edit parametric steel solids, place native connections, manage sections, number members, and produce takeoff/detailing.
- DSL library: browse curated drawing-derived models or your own categorized directory, with actual geometry preflight before placement.
- Offline PySide6/Manifold workbench: inspect DSL without CAD, edit supported parameters, save variants, inspect views and batch-export images/reports.
- Skills: author and revise DSL with a compatible AI agent; see [AI modeling](AI-MODELING.en.md). No specific AI subscription is required by the plugin.

## Install and create
Windows x64: install the appropriate release for AutoCAD/Plant 3D 2019–2027 (2027 declared compatible, not independently verified), or the separate ZWCAD package. R23/R24 use .NET Framework 4.8, R25 uses .NET 8. Use `SS_RIBBON` if the ribbon is missing. Developer installation and builds are in [BUILD.en.md](BUILD.en.md).

Run `SS_PARAM_CATALOG` and select a native structure, set the section/material/dimensions, pick its placement, and use `SS_EDIT` or its grips to edit supported dimensions. The native [model catalog](MODEL-CATALOG.en.md) contains 156 structure types and 51 connection types. The repository Skills catalog currently lists 561 real sections. Use `SS_SECTIONS` to browse/manage sections, materials and bolts; do not substitute an approximate section for a specified section.

`SS_MANAGER` manages model identification and logical groups. `SS_RENUMBER` renumbers members. `SS_GROUP` and `SS_UNGROUP` manage assemblies; a logical group alone does not link every parameter. Use `SS_TEMPLATES`, `SS_SAVETEMPLATE` and `SS_APPLYTEMPLATE` for reusable parameter/assembly template workflows.

## Geometry edits and drawings
- `SS_BREAK_MEMBER` divides an independent member. `SS_CUT_MEMBER` retains one side of an end cut. Supported prismatic sections include H/I sections, channels, angles, T, tubes, box sections and solid bars. The persistent cut definition survives rebuilding; linked and unsupported members are rejected.
- `SS_DRILL_MEMBER`, `SS_SLOT_MEMBER`, `SS_NOTCH_MEMBER`, `SS_RECT_SLOT_MEMBER` create round holes, capsule slots, open-edge notches and closed rectangular slots on an explicitly selected leaf: specify local dimensions and station. Check the actual result; no automatic fastener inference.
- `SS_BOM` creates takeoff and Excel/native tables. `SS_DRAWCFG` sets sheet size, scales and views. `SS_DRAWING` creates single detail drawings and `SS_BATCHDRAW` handles multiple selected cases. Inspect drawing output and dimensions. See [all commands](COMMANDS.en.md).

## DSL gallery
Use `SS_DSL_LIBRARY`. Search name/category/tag/description and choose built-in or user library. Select an external directory, restore the default path, or refresh. Large directories are indexed in the background with cancellation and paged thumbnails. Double-click or Place runs geometric preflight, then prompts for insertion point and rotation; Close exits. No design loads are automatically calculated or supplied.

The [curated library](../dsl/README.md) currently has five drawing-derived sets with 307 parts in total; they are geometry references, not manufacturing-ready or structural approval. Keep a same-name PNG with each DSL (or the matching classification under an adjacent images directory). The default user library is `%LocalAppData%\SteelStructureSuite\DslLibrary`; restore default never deletes user files.

For a direct build, run `SS_DSL_BUILD` and select a single file; the geometry preflight uses the file’s absolute position and rotation and never asks for a placement point. For individual files, `SS_DSL_DRYRUN` checks the engineering route without inserting. `SS_DSL_APPLY` creates from a valid plan; `SS_DSL_PLACE` uses interactive placement after engineering preflight. `SS_DSL_CHECK_GEOMETRY` and `SS_DSL_APPLY_GEOMETRY` are explicitly separate geometry-only pathways. The latter uses file coordinates after confirmation. They do not fabricate missing design loads. Batch validation: `SS_DSL_BATCH_TEST` or `SS_DSL_BATCH_GEOMETRY_TEST` creates isolated native output rather than modifying the active drawing.

## Offline workbench and AI
Install Python 3.12 x64 then double-click `workbench/install.bat` and `workbench/start.bat`. Open a DSL or folder, rotate/zoom, view sections and projections, inspect and batch-export. Supported single-component parameters can be modified and saved as a separate DSL; explicit multi-member scenes have preview/batch-check support, not automatic global parameter linkage.

Use [AI modeling](AI-MODELING.en.md) for agent deployment, a paste-ready prompt, a tested training example and the geometry/native/engineering verification workflow. Offline Manifold is a mesh reconstruction, not ACIS/BRep or structural certification.

## Troubleshooting
- Missing ribbon: run `SS_RIBBON`, then verify the installed runtime matches the host.
- Reject invalid/unsupported geometry rather than substituting another solid; use the reported problem to correct the source DSL.
- Missing thumbnails: refresh the selected directory and check matching names; never use a generic preview as evidence.
- Missing engineering loads: keep geometry-only references separate from strict engineering review.
- Report reproducible issues with CAD version, original DSL, exact diagnostic, expected dimensions and actual screenshot to [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues).
