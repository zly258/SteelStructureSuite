# SteelStructureSuite Command Reference

[简体中文](./COMMANDS.md) | [Back to README](../README.en.md)

### Core Management and Detailing

| Command | Purpose |
|---|---|
| `SS_RIBBON` | Rebuild and activate the plugin Ribbon tab |
| `SS_MANAGER` | Open the drawing-wide model manager with category & assembly-group tree filter, search, zoom-focus, group/rename/ungroup, detailing, and delete |
| `SS_RENUMBER` | Batch renumber structure tags with prefix unification, digit padding, and before/after preview |
| `SS_SECTIONS` | Open the 5-category, 24-shape section catalog (type+section storage, unique names, 2D preview, Excel/CSV import-export) |
| `SS_BOM` | Extract material takeoff from selected entities or the entire drawing and export `.xlsx` or AutoCAD tables |
| `SS_DRAWING` | Generate A1–A4 drawings from a single member, any grouped member (auto-expands full assembly), or multi-selected members, with L-shape 3-view layout and collision-free Plan/Front callouts |
| `SS_BATCHDRAW` | Batch detailing: reuse identical members, consolidate grouped assemblies into one sheet, add index + summary BOM, progress bar with cancel |
| `SS_DRAWCFG` | Configure sheet size, scale, projection views, part-callout target view, and output target (current drawing or new DWG) |
| `SS_SETTINGS` | Configure 3D modeling and detailing layers, colors, linetypes, text heights, and dimension styles |
| `SS_DSL_LIBRARY` | Browse built-in and user DSL libraries; switch folders, cancellable background indexing, paged 24-card browsing and asynchronous thumbnail decoding |
| `SS_DSL_BUILD` | Open one JSON file and build directly using its absolute world position and rotation (`placement.origin` / `placement.rotationDeg`). No second placement dialog or picking, load or capacity assessment. Failed geometry checks leave the drawing unchanged. |
| `SS_DSL_DRYRUN` / `SS_DSL_APPLY` | Strict engineering preflight without drawing changes / execute the accepted plan |
| `SS_DSL_PLACE` | Open one file and use interactive placement after engineering preflight |
| `SS_DSL_EXPORT_CAP` / `SS_DSL_EXPORT_SELECTION` | Export native capability catalogs / selected model DSL |
| `SS_DSL_BATCH_TEST` | Strictly validate and natively execute component DSL files in isolated CAD databases; export DWG and CSV/JSON geometry reports without changing the current drawing |
| `SS_DSL_CHECK_GEOMETRY` / `SS_DSL_APPLY_GEOMETRY` | Explicit drawing-derived geometry check / creation, metadata marked as engineering not evaluated (no drawing text) |
| `SS_DSL_PLACE_PARAMETRIC` / `SS_DSL_EDIT_PARAMETRIC` | Place / edit a DSL assembly with a parameter recipe; regenerate dimensions and sections, and bounded repeat counts for v2 recipes (confirm removed members), retaining group and surviving member identities; direct build also retains recipe support. |
| `SS_DSL_BATCH_GEOMETRY_TEST` | Isolated native geometry regression; DWGs with review-state metadata and JSON/CSV, separate from strict engineering validation |
| `SS_BREAK_MEMBER` | Split independent parametric members/columns; keep both stock segments (oblique cuts for supported H/I, channels, angles, T, hollow/box sections and solid bars) |
| `SS_CUT_MEMBER` | Keep the chosen side of the cut; persistent end cuts survive rebuild, linked objects rejected |
| `SS_DRILL_MEMBER` | Drill a named stock leaf using local station, offset and diameter; persistent feature |
| `SS_SLOT_MEMBER` | Machine a true capsule slot with local station, offset, width, overall length and angle |
| `SS_NOTCH_MEMBER` | Open a true free-edge rectangular notch; persistent geometry |
| `SS_RECT_SLOT_MEMBER` | Machine a closed rectangular slot in one real leaf |
| `SS_HELP` | Open the built-in user manual window |
| `SS_ABOUT` | Display suite version, copyright, and GNU GPL v3.0 license information |

### Parameter Templates

Every structure type retains 3 built-in presets alongside a persistent JSON user template library at
`%LocalAppData%\SteelStructureSuite\Templates.json` (storing section type + section name, atomic write + `.bak` backup).
The template manager provides a left category tree, searchable right list, inline rename/notes, `MessageBox` delete confirmation, and JSON import/export.

| Command | Purpose |
|---|---|
| `SS_TEMPLATES` | Template manager with left category tree, search list, inline edit, delete, and JSON import/export |
| `SS_SAVETEMPLATE` | Save the selected structure's full parameter set as a named template |
| `SS_APPLYTEMPLATE` | Apply a template's parameters to the selected structure |
| `SS_CORNER_JOINT` | Join two straight members at a corner with a true swept arc solid (also invoked automatically when `SS_LINEAR_CHAIN` is confirmed) |
| `SS_LINE_TO_PLATE` | Convert planar lines / polylines / arcs into parametric 3D steel plates with material, thickness, height, base elevation and baseline alignment (supports corrugated plates) |
| `SS_PLATE_WEIR` / `SS_PLATE_TROUGH` / `SS_PLATE_HOPPER` / `SS_PLATE_WAVE` | Direct entry to triangular weir, rectangular trough, conical sludge hopper, and corrugated plate modeling |
| `SS_SECTION_DRAW` | Section drawing from a two-point cut line: closed cut outlines, `ANSI31` hatch, adaptive title block and axis-line toggle |
| `SS_SUPPORT_TO_2D` | Convert placed 3D pipe supports into a 2D plan view in place (optionally keep or delete the 3D objects with lossless XData migration) |

### Batch Drawing Tools

| Command | Purpose |
|---|---|
| `SS_DWGMERGE` | Batch merge multiple DWG/DXF files with automatic bounding-box spacing in horizontal or vertical layouts |
| `SS_DWG2DXF` | Batch convert DWG files to target AutoCAD DXF versions in an isolated out-of-process worker |

### Modeling Aids, Grouping, Array, and Overrule Utilities

| Command | Purpose |
|---|---|
| `SS_GROUP` | Group freely assembled columns, beams, and braces under an independent `ZH-xxx` ID while keeping per-member editing |
| `SS_UNGROUP` | Dissolve an assembly group or remove selected members from a group |
| `SS_LINE2STEEL` | Convert selected CAD `LINE` / `POLYLINE` geometry into parametric columns, beams, and braces with optional auto-grouping |
| `SS_LINEAR_CHAIN` | Draw chained multi-segment handrails, walkways, or linear steel members (single-`ESC` exit) |
| `SS_EDIT` | Edit parameters and section assignments of a selected parametric structure (also triggered by double-click) |
| `SS_ALIGN` | Align selected structures to an explicitly picked reference entity or spatial point (`P`) |
| `SS_ARRAY` | Open the 3D Array GUI supporting multi-selection, `+/-` X/Y/Z directions, uniform or discrete spacing sequences |
| `SS_DROPZ0` | Drop selected structures so their bottom elevation aligns to `Z = 0` |
| `SS_GRID` | Create a structural axis grid: switch between 2D/3D in one window and remember the last choice; custom X/Y spacings, numeric or letter labels, slope, 3D levels, and axis bubbles (`SS_GRID2D` / `SS_GRID3D` still force a mode) |
| `SS_OVERRULE_ON` | Enable orthogonal parametric grip and centerline OSNAP overrules (enabled by default) |
| `SS_OVERRULE_OFF` | Disable parametric grip and OSNAP overrules and revert to native AutoCAD grips |
| `SS_RESETSETTINGS` | Reset saved local UI preferences to factory defaults |

Structural axis grids (`SS_GRID2D` / `SS_GRID3D`) live on the dedicated `SS_AXIS_GRID` layer. Single and batch detail drawings automatically bring in axis grids within 6 m of the structure, clip them to the plan view, and add axis bubbles at the line ends; nothing is drawn when no grid is nearby. This can be disabled in `SS_DRAWCFG`.

### Parametric Structures and Connections

Every structure is grouped into one of 8 industry categories; counts and commands come from the source registry:

| Category | Count | Command prefix | Coverage |
|---|---:|---|---|
| Pipe Supports & Hangers | 18 | `SS_PS_*` | Cantilever, triangular, L/T/portal frames, single & double-rod hangers, trunnion, adjustable, spring & constant-spring hangers, guide/stop, anchor, PTFE shoe, cryogenic shoe, riser clamp, sway brace |
| Power & Metallurgy | 12 | `SS_GANTRY` etc. | Substation gantry, lightning mast, equipment support, busbar bridge, firewall frame, GIS platform, capacitor rack, cable bridge column |
| Special Structures | 10 | `SS_SPACEGRID` etc. | Space grid, box girder, lattice column, purlin system, monorail beam, steel chimney, skid base, silo, barrel vault, conveyor truss |
| Zone Assemblies | 10 | `SS_ZONE_*` | Platform, column row, pipe rack bay, stair, portal hall, walkway bridge, equipment frame, canopy, switchyard, industrial corridor |
| Industrial Frames | 9 | `SS_PORTAL` etc. | Single/multi-span portal, chevron-braced, double-tier rack, space frame, roof truss, pipe bridge, gable wind column, mezzanine |
| Platforms & Stairs | 9 | `SS_PLATFORM` etc. | Four-column platform, cantilever bracket, walkway, spiral stair, straight stair, caged ladder, handrail, crossover bridge, cantilever inspection platform |
| Chemical Equipment | 6 | `SS_SADDLE` etc. | Vessel saddle, tower platform, vessel skirt, pipe shoe, tank roof railing, exchanger rack, flare tower |
| Steel Members | 5 | `SS_MEMBER` etc. | Straight/arc/spiral member, steel column, parametric plate (rectangular/polygon, horizontal/vertical, plain/checkered) |
| Steel Bridges | 6 | Twin-cell/single-cell/multi-cell/streamlined flat steel box girder bridges, tied-arch bridge, steel truss girder bridge | JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 |
| **Total** | **122** | - | Plus 32 detailing connections: end-plate, welded-bolted, beam/column splice, ridge, corbel, shear plate, double angle, gusset, tubular K/T/Y, exposed/embedded base |

> Full names, preview images, commands, and clause references live in the [Model Catalog](./MODEL-CATALOG.en.md); modeling options and placement modes are in the [User Manual](./UserManual.md).
