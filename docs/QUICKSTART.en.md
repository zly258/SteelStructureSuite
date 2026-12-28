# Five-minute quick start

[简体中文](QUICKSTART.md) · [User manual](UserManual.en.md)

1. **Install the CAD plugin.** Download the installer matching your CAD host from [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases). Close CAD before installing. Start AutoCAD or Plant 3D, open a test drawing and run `SS_RIBBON` to show the steel ribbon. Use the separate ZWCAD installer for that host.
2. **Create your first editable component.** Run `SS_PARAM_CATALOG`, choose a native portal frame or platform, specify dimensions, section and material, then pick the insertion point. Edit with `SS_EDIT`; browse sections with `SS_SECTIONS`. Use `SS_BOM`, `SS_DRAWING` or `SS_BATCHDRAW` for takeoff and detailing.
3. **Browse drawing-derived examples.** Open `SS_DSL_LIBRARY`, filter the built-in library and double-click a case or choose Place. The geometry preflight runs before you pick its position and rotation. Choose a folder to add an external library; refresh or restore the default folder without deleting files. [Cases, thumbnails and provenance](../dsl/README.md).
4. **Generate DSL with an AI agent.** Copy the entire [steelstructure-dsl](../skills/steelstructure-dsl/) skill folder into your agent's supported Skills location, or upload its contents as task reference files. Provide drawings, BOM or explicit dimensions. Paste the prompt below.
5. **Preview and verify.** Install 64-bit Python 3.12 on Windows, run [workbench/install.bat](../workbench/install.bat), then [workbench/start.bat](../workbench/start.bat). Open the [training DSL](examples/training-member.dsl.json); inspect the extent and end face. Save a copy, change span and rebuild. In CAD run `SS_DSL_BUILD` and choose the file: it builds at the absolute position and rotation defined in the DSL, without another dialog or picking. Inspect the resulting native solids and dimensions.

> Use the steelstructure-dsl Skill. Generate a parametric JSON DSL using the provided dimensions, actual supported types and section codes. Do not guess dimensions or loads. Return DSL and a dimension-source table, rebuild with the Manifold workbench, inspect interference and connections, record unsupported details and revise the same file. Without design loads, label the case geometry-reference and keep engineering checks separate.

A valid Manifold mesh, successful native CAD geometry and structural approval are different results. Never invent structural loads to obtain a pass.

Next: [AI modeling & DSL](AI-MODELING.en.md) · [Command reference](COMMANDS.en.md) · [Standalone workbench](../workbench/README.md)
