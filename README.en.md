<h1 align="center">SteelStructureSuite</h1>

<p align="center"><b>AI-assisted parametric steel modeling in AutoCAD and ZWCAD: editable components, DSL and standalone visual checks, takeoff and detailing.</b></p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

> **Free & open-source notice**: This software is free and open-source (GPL-3.0). The author has **never authorized any person or organization to sell it**. Official channels are this repository and [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases) (mirror: [Gitee](https://gitee.com/zhangly258/SteelStructureSuite)).

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a>
  <a href="https://gitee.com/zhangly258/SteelStructureSuite"><img src="https://img.shields.io/badge/Gitee-zhangly258/SteelStructureSuite-C71D3D?style=flat-square&logo=gitee&logoColor=white" alt="Gitee Mirror"></a>
  <img src="https://img.shields.io/badge/AutoCAD-2019--2027%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2027 x64">
  <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 / 8.0">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64">
  <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a>
  <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

<p align="center"><a href="./docs/images/readme-preview/social-preview-en.png"><img src="./docs/images/readme-preview/social-preview-en.png" width="820" alt="SteelStructureSuite: industrial pipe racks, frames, trusses, detail drawings and material takeoff"></a></p>

<p align="center"><b><a href="./docs/QUICKSTART.en.md">10-minute quick start</a></b></p>

<p align="center"><b><a href="https://github.com/zly258/SteelStructureSuite/releases/latest">Download the installer</a> · <a href="./docs/MODEL-CATALOG.en.md">Explore the model catalog</a> · <a href="./docs/COMMANDS.en.md">Command reference</a></b></p>

**SteelStructureSuite** is a CAD plugin for industrial steel detailing. Build editable 3D solids from parametric components, manage sections and member numbers, then generate material takeoff and detail drawings in the same CAD workflow.

## See what you can build

| Blast furnace steel frame | Pipe rack assembly | Pipe bridge truss | Coal bunker hopper |
|---|---|---|---|
| [<img src="./docs/images/components/BlastFurnaceSteelFrame.png" width="185" alt="Blast furnace steel frame">](./docs/images/components/BlastFurnaceSteelFrame.png) | [<img src="./docs/images/components/PipeRackAssembly.png" width="185" alt="Pipe rack assembly">](./docs/images/components/PipeRackAssembly.png) | [<img src="./docs/images/components/PipeBridgeTruss.png" width="185" alt="Pipe bridge truss">](./docs/images/components/PipeBridgeTruss.png) | [<img src="./docs/images/components/CoalBunkerSteelHopper.png" width="185" alt="Coal bunker hopper">](./docs/images/components/CoalBunkerSteelHopper.png) |

| Parametric catalog | Material takeoff | Detail drawing |
|---|---|---|
| [<img src="./docs/images/readme-preview/ui-catalog.png" width="245" alt="Component catalog">](./docs/images/ui-catalog.png) | [<img src="./docs/images/readme-preview/takeoff-sample.png" width="245" alt="Material takeoff">](./docs/images/takeoff-sample.png) | [<img src="./docs/images/readme-preview/detail-drawing.png" width="245" alt="Detail drawing">](./docs/images/detail-drawing.png) |

The native catalog images and UI screenshots are existing project assets. [Browse all structures and connections →](./docs/MODEL-CATALOG.en.md)

**Workflow:** open the catalog with `SS_PARAM_CATALOG` → set dimensions and place components → edit parameters with `SS_EDIT` → export material takeoff with `SS_BOM` → produce detail drawings with `SS_DRAWING` or `SS_BATCHDRAW`.

This is a modeling and detailing tool; structural calculations and project-specific engineering approval remain separate.

## AI modeling with Skills

Use the open [steelstructure-dsl Skill](./skills/steelstructure-dsl/SKILL.md) with a compatible AI agent to generate JSON from drawings and dimensions, inspect in the independent PySide6 + Manifold workbench, and verify in CAD. No programming is needed to start. See [quick start](./docs/QUICKSTART.en.md) and [AI modeling guide](./docs/AI-MODELING.en.md).

[<img src="./dsl/bridge_steel/Parker_Pony_Truss_Primary_Steel.png" width="420" alt="Nominal primary bridge steel, actual DSL render">](./dsl/README.md)

The curated case library currently includes 3 drawing-derived geometry references (214 parts) plus 109 deduplicated parametric assembly geometry references (112 total, organized by category). Geometry verification does not certify structural design; the bridge shown covers nominal primary steel only.

## Highlights

| Capability | Engineering value |
|---|---|
| 156 structures + 51 detailing connections | Pipe supports, power/metallurgy, special structures, zone assemblies, industrial frames, platforms/stairs, chemical equipment, steel members and bridges. |
| 5 ribbon panels + industry tree catalog | Model management / Parametric Components / Modeling Aids / Takeoff & Drawing / Help; `SS_PARAM_CATALOG` supports category tree, favorites, 3D gallery preview and search. |
| Section & template libraries | 562 section entries in the current Skills catalog; 3 presets per structure + JSON template library + assembly template library with import/export. |
| Zone bays & segment specs | Platforms / pipe racks / walkways support per-bay spans and sections; rack layers, spans and column bracing; up to 12 pipe codes. |
| Material takeoff & detailing | `SS_BOM` aggregates by section/material/length and exports `.xlsx`; `SS_DRAWING` / `SS_BATCHDRAW` output GB A1–A4 detail drawings. |
| Modeling aids | Logical grouping, elevation bracing, member trimming, line-to-steel conversion with corner arcs, 3D arrays and grip editing. |

## Architecture

```mermaid
flowchart TB
    Host["AutoCAD / ZWCAD"]
    UI["Ribbon and parameter dialogs"]
    Catalog["Profiles and component catalog"]
    Model["Parametric modeling and interaction"]
    Takeoff["Material takeoff / BOM"]
    Drawing["HLR and detailing"]
    Host --> UI
    UI --> Catalog
    Catalog --> Model
    UI --> Model
    Model --> Takeoff
    Model --> Drawing
```

## Quick Install

| Option | Audience | Steps |
|---|---|---|
| **Windows installer (recommended)** | End users | Close AutoCAD → run `SteelStructureSuite-<version>-setup.exe` → installs to `ApplicationPlugins\SteelStructureSuite.bundle\` |
| **Portable bundle** | No installer | Download `SteelStructureSuite-bundle-<version>.zip` and extract to `C:\Program Files\Autodesk\ApplicationPlugins\` |
| **From source / developer** | Debugging | `NETLOAD` the matching `SteelStructureSuite.dll`; run `SS_RIBBON` if the ribbon does not appear |
| **ZWCAD 2026** | ZWCAD users | Run `SteelStructureSuite-ZWCAD-<version>-setup.exe`, or `NETLOAD` the ZWCAD-branch DLL and run `SS_RIBBON` |

**Downloads**: [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) (primary) | [Baidu Netdisk (code `dnwm`)](https://pan.baidu.com/s/1iJSH0z4QNAA484NPdoNZqA?pwd=dnwm) | [Gitee mirror](https://gitee.com/zhangly258/SteelStructureSuite)

**Requirements**: Windows 10/11 x64; AutoCAD / Plant 3D 2019–2027 (x64) (2019–2024 .NET 4.8, 2025–2027 .NET 8.0).

## Quick Start

1. Start AutoCAD with a drawing open; the plugin loads and shows the parametric steel ribbon (run `SS_RIBBON` if missing).
2. Click a component button or run a command such as `SS_PORTAL` (portal frame) or `SS_PLATFORM` (four-column platform), then pick the insertion point.
3. Select a member to drag grips, or double-click / run `SS_EDIT` to edit sections and parameters.
4. Use `SS_MANAGER` to manage members, `SS_BOM` for material takeoff and `SS_DRAWING` for detail drawings.

## Common Commands

| Command | Purpose |
|---|---|
| `SS_PARAM_CATALOG` | Open the industry tree catalog (156 structures + 51 connections) |
| `SS_MANAGER` / `SS_RENUMBER` | Drawing-wide member manager / batch numbering |
| `SS_EDIT` / `SS_SECTIONS` | Edit parameters / section and material libraries |
| `SS_BOM` | Material takeoff and `.xlsx` export |
| `SS_DRAWING` / `SS_BATCHDRAW` | Single / batch detail drawings (A1–A4) |
| `SS_HELP` / `SS_SETTINGS` | Offline user manual / suite settings |

Full command list: [docs/COMMANDS.en.md](./docs/COMMANDS.en.md).

## Documentation

| Topic | Content | Link |
|---|---|---|
| User manual | Install, UI, commands and FAQ | [English manual](./docs/UserManual.en.md) / [中文](./docs/UserManual.md) / [Chinese HTML](./docs/UserManual.html) |
| Model catalog | 156 structures + 51 connections gallery | [MODEL-CATALOG.en.md](./docs/MODEL-CATALOG.en.md) / [中文](./docs/MODEL-CATALOG.md) |
| Quick start and AI Skills | Install, generate and validate DSL | [Quick start](./docs/QUICKSTART.en.md) / [AI guide](./docs/AI-MODELING.en.md) |
| Offline DSL workbench | Standalone PySide6 + Manifold workbench; curated drawing-derived cases and external libraries | [workbench/README.md](./workbench/README.md) |
| Gallery index | 245 AutoCAD screenshot index | [SCRIPT-CATALOG.en.md](./docs/SCRIPT-CATALOG.en.md) / [中文](./docs/SCRIPT-CATALOG.md) |
| Full command reference | Management, templates, batch tools, modeling aids, structures | [docs/COMMANDS.en.md](./docs/COMMANDS.en.md) / [中文](./docs/COMMANDS.md) |
| Build & packaging | MSBuild, Inno Setup and release scripts | [docs/BUILD.en.md](./docs/BUILD.en.md) / [中文](./docs/BUILD.md) |
| User feedback & fixes (Chinese) | Engineering feedback and delivered fixes by version | [docs/FEEDBACK.md](./docs/FEEDBACK.md) |
| Release notes | Per-version changes | [docs/RELEASE-NOTES-2.6.0.md](./docs/RELEASE-NOTES-2.6.0.md) etc. |
| Sponsors | Supporters and acknowledgments | [docs/SPONSORS.md](./docs/SPONSORS.md) |

## Sponsor

If this tool is useful, consider sponsoring the author to support ongoing maintenance. **Completely voluntary; no features are locked.**

[View sponsors and acknowledgments](./docs/SPONSORS.md)

<p align="center">
  <img src="./docs/images/alipay_qr.png" width="150" alt="Scan with Alipay to sponsor">
</p>
<p align="center"><b>Scan with Alipay to sponsor</b> | <a href="https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377">Sponsor via Afdian</a> | <a href="https://ifdian.net/a/zhangly1403">Creator page</a></p>

- **Feedback**: [zhangly1403@qq.com](mailto:zhangly1403@qq.com) | [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **Startup notice rules**: The sponsor prompt appears on first launch and at most once every 7 days. The "Don't show sponsor prompt again" checkbox only hides sponsor prompts; update notices still appear. Re-enable prompts or check manually in the About window. Only the GitHub Release API is requested; no telemetry.

## License

Licensed under the [GNU General Public License v3.0 (GPL-3.0)](./LICENSE).

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
