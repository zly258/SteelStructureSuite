# SteelStructureSuite · 10-minute quick start

[简体中文](QUICKSTART.md) · [Home](../README.en.md) · [User manual](UserManual.en.md)

Create and edit native parametric steel components without programming. The case library and AI Skills support more complex DSL assemblies. Timing is for a first hands-on exercise after installation, not complex assembly generation or engineering approval.

## 0–2 minutes: install and open CAD

1. Download the installer matching your CAD host from [Latest Release](https://github.com/zly258/SteelStructureSuite/releases/latest). Use the separate ZWCAD package when applicable.
2. Save drawings, close CAD and install. Open a new test drawing and run `SS_RIBBON` to show the parametric steel ribbon.
3. Run `SS_PARAM_CATALOG` and browse platforms, stairs, pipe racks or trusses.

<p align="center"><img src="images/ui-catalog.png" width="800" alt="Actual component catalog (Chinese interface)"></p>

## 2–5 minutes: create an editable platform

1. Run `SS_PLATFORM`; set length, width, height, section and material using metric dimensions.
2. Review the parameter preview, confirm and pick the insertion point in the test drawing. Rotate the view to inspect the columns, beams, walking surface and railings against the selected parameters.
3. Select the model and run `SS_EDIT`. Change a dimension or section, then check the regenerated model. Use `SS_SECTIONS` to browse and manage sections.
4. Check tags and parameters with `SS_MANAGER` and save the drawing. Edit the parametric component rather than disconnected solids.

<p align="center"><img src="images/ui-structure-edit.png" width="800" alt="Actual parameter editor (Chinese interface)"></p>

## 5–7 minutes: case library and DSL

- Run `SS_DSL_LIBRARY` to browse built-in cases, thumbnails and categories. Choose an external DSL directory if needed; restoring the default does not delete your files.
- Open the [steel platform case](../dsl/platforms_mezzanines/041_single_span_elevated_platform.dsl.json), review preflight results, then double-click or choose Place and follow the prompts.
- If absolute world placement and orientation are defined in the file, run `SS_DSL_BUILD` to open and create it directly with no extra placement pick.
- For supported parametric assemblies, use `SS_DSL_EDIT_PARAMETRIC` to change dimensions and sections and rebuild. Explicitly placed parts do not automatically provide fully linked assembly dimensions.

<p align="center"><img src="../dsl/platforms_mezzanines/041_single_span_elevated_platform.png" width="650" alt="Actual repository DSL steel platform render"></p>

## 7–9 minutes: material takeoff and drawing output

1. Run `SS_BOM` for native parameterized components in the test drawing. Check sections, grades, quantities, lengths and weights; export Excel or insert a CAD table.
2. Select a supported component, run `SS_DRAWING`, then choose sheet size, scale and output location. Use `SS_BATCHDRAW` for multiple components.
3. Verify that views, dimensions, part marks and the BOM agree. The following repository screenshots are existing examples, not a measured result for this particular platform exercise.

<p align="center"><img src="images/takeoff-sample.png" width="800" alt="Existing material takeoff example (Chinese UI)"></p>
<p align="center"><img src="images/detail-drawing.png" width="800" alt="Existing detail drawing example"></p>

## 9–10 minutes: start AI modeling

Obtain the complete [steelstructure-dsl Skill](../skills/steelstructure-dsl/SKILL.md). Load it into a Skills-enabled agent or provide the folder as reference files to a client such as Gemini, Doubao, DeepSeek or WorkBuddy. Attach drawings, BOM and explicit source dimensions.

> Build a complete parametric assembly under the steelstructure-dsl rules. Use real drawing dimensions, metric sections, supported geometry and connection operations. Prefer editable native components and assemblies, preserve provenance and member identity, and never substitute simple blocks for real profiles or openings. Return DSL, a dimension-source table and validation report. Fix errors in the same file. If design loads are unavailable, label the model as a geometry reference and do not invent loads.

For offline preview without CAD, follow the [independent workbench](../workbench/README.md) instructions to prepare Python, run `install.bat` and `start.bat`, open the DSL, change parameters, rebuild and check the envelope, section orientation, joints and interference. Export an axonometric preview. Then run native CAD geometry validation via `SS_DSL_CHECK_GEOMETRY` / `SS_DSL_APPLY_GEOMETRY` or batch geometry tests. Successful geometry is not structural, code or manufacturing approval.

Next: [AI modeling](AI-MODELING.en.md) · [Command reference](COMMANDS.en.md) · [Case library](../dsl/README.md) · [Model catalog](MODEL-CATALOG.en.md).
