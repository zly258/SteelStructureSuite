<h1 align="center">SteelStructureSuite</h1>

<p align="center">Parametric steel structure modeling, BOM takeoff, and engineering detailing suite for AutoCAD / ZWCAD (x64).</p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a> <img src="https://img.shields.io/badge/AutoCAD-2019--2026%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2026 x64"> <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 and 8.0"> <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64"> <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a> <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

 **SteelStructureSuite** is a plugin for AutoCAD (x64), packaged as a unified Autodesk ApplicationPlugins Bundle, and for ZWCAD 2025 / 2026 (x64), packaged with the ZWCAD managed-plugin registry mechanism. It loads automatically on host startup, adds a dedicated Ribbon tab, and covers 44 parametric steel structure types (including 9 pipe support & hanger types and 8 multi-member zone assemblies) across industrial buildings, platforms, stairs, pipe racks, walkways, canopies, pipe supports, and chemical, power, and metallurgy equipment supports.

## Highlights

| Highlight | Why it matters |
|---|---|
| 44 parametric structure types | Covers single members, steel columns with optional base plates/pedestals, portal frames, platforms, stairs, handrails, chemical/power/metallurgy standard assemblies, 9 pipe support & hanger types (with 5 anchorage root types and seamless ACIS revolved clamps), and 8 multi-member zone assemblies with live preview and full BOM takeoff. |
| Compact category-dropdown Ribbon | Uses a unified 5-panel layout (Model Management, Parametric Members, Modeling Aids, Takeoff & Detailing, Help) with dropdown categories for all 44 member types. |
| Resizable two-column parameter editor | Pairs a single live 3D isometric schematic on the left with a categorized `PropertyGrid` (including a searchable section tree dropdown) on the right, separated by a persistent `GridSplitter`. |
| 5-category, 24-shape section catalog | Ships with 176 preset specifications in `DefaultSectionCatalog.csv`, stores section type + name pairs with global name uniqueness validation, 2D preview, manual weight overrides, and CSV/Excel import-export. |
| Parameter templates with tree manager | Keeps 3 built-in presets per structure type alongside a persistent JSON user template library (`%LocalAppData%\SteelStructureSuite\Templates.json`); `SS_TEMPLATES` provides a left category tree, searchable right list, inline rename/notes, and JSON import/export. |
| BOM takeoff and clean engineering detailing | Aggregates member weights into `.xlsx` (built-in OpenXML) or native AutoCAD tables (`SS_BOM`); `SS_DRAWING` and `SS_BATCHDRAW` generate A1–A4 drawings with full-assembly detailing, L-shape 3-view layout, and collision-free Plan/Front part callouts when Isometric view is disabled. |
| Assembly grouping & Line-to-Steel | Group freely assembled columns, beams, and braces (`SS_GROUP` / `SS_UNGROUP`) while preserving per-member editing; convert CAD lines/polylines directly into parametric steel (`SS_LINE2STEEL`), aided by centerline OSNAP (`SteelOsnapOverrule`) and 3D discrete/uniform array GUI (`SS_ARRAY`). |
| Multi-version adaptive bundle | Bundles R23 (`2019–2020`, .NET 4.8), R24 (`2021–2024`, .NET 4.8), and R25 (`2025–2026`, .NET 8.0) runtimes in one `SteelStructureSuite.bundle` that matches the host AutoCAD version automatically. |

## Architecture

```text
┌────────────────────────────────────────────────────────────────────────────┐
│                   AutoCAD / Plant 3D (2019-2026, x64)                      │
│          PackageContents.xml  ──▶  R23 (.NET 4.8) / R24 / R25 (.NET 8)     │
└────────────────────────────────────┬───────────────────────────────────────┘
                                     │ Load on Startup / Command
                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                      Core & Presentation Layer                             │
│  ┌──────────────────────┐   ┌──────────────────────┐   ┌────────────────┐  │
│  │ Core/                │   │ Ribbon/              │   │ Views/ + Theme │  │
│  │ PluginApplication    │──▶│ SteelRibbonBuilder   │   │ WPF Windows &  │  │
│  │ (Overrules, Events)  │   │ RibbonIconFactory    │   │ Preview Ctrls  │  │
│  └──────────┬───────────┘   └──────────┬───────────┘   └───────┬────────┘  │
└─────────────┼──────────────────────────┼───────────────────────┼───────────┘
              │                          ▼                       │
              │             ┌────────────────────────┐           │
              └────────────▶│   Commands/ (SS_*)     │◀──────────┘
                            │ Modeling / Layout /    │
                            │ DrawingExchange        │
                            └────────────┬───────────┘
                                         │
                                         ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                            Services Layer                                  │
│  ┌────────────┐  ┌────────────┐  ┌─────────────┐  ┌──────────┐  ┌───────┐  │
│  │ Catalog    │  │ Modeling   │  │ Interaction │  │ Takeoff  │  │Drawing│  │
│  │ (24 shapes)│  │ (3D Solid) │  │ (Jig/Grips) │  │ (BOM/XLS)│  │(HLR)  │  │
│  └──────┬─────┘  └──────┬─────┘  └──────┬──────┘  └────┬─────┘  └───┬───┘  │
└─────────┼───────────────┼───────────────┼──────────────┼────────────┼──────┘
          └───────────────┴───────┬───────┴──────────────┴────────────┘
                                  ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                         Domain & Data Layer                                │
│  Domain/ (Enums, Models)  ◀───▶  Data/DefaultSectionCatalog.csv (176 rows) │
│  Services/Settings/ (UserSettings & %LocalAppData%\SteelStructureSuite)    │
└────────────────────────────────────────────────────────────────────────────┘
```

## Interface and Output Preview

### Section Catalog Manager (`SS_SECTIONS`)

![Section Catalog Manager window with category tree, specification grid, and live 2D profile preview](./docs/images/section-catalog.jpg)

### Engineering Detail Drawing (`SS_DRAWING`)

![Generated A1-A4 engineering detail drawing with 3-tier orthographic dimensions, isometric circled MLeader callouts, and BOM table](./docs/images/detail-drawing.png)

## Quick Install

### Prerequisites

| Requirement | Supported Version | Notes |
|---|---|---|
| Operating System | Windows 10 / 11 x64 | 64-bit Windows required |
| Host CAD | AutoCAD / AutoCAD Plant 3D 2019–2026 (x64) | Series `R23.0` to `R25.x` |
| Runtime | .NET Framework 4.8 / .NET 8.0 | Provided by host AutoCAD (`2019–2024`: .NET 4.8; `2025–2026`: .NET 8.0) |
| Build Toolchain (source only) | Visual Studio 2022 (MSBuild) + PowerShell 7 (`pwsh`) | Optional Inno Setup 6.x for building the `.exe` installer |

### Option 1: Windows Installer (Recommended)

1. Close all running AutoCAD (`acad.exe`) instances.
2. Download `SteelStructureSuite-1.6.0-setup.exe` from the [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) page.
3. Run the installer. It installs the unified adaptive bundle into the trusted system plugin path (`SECURELOAD=1` compatible):

```text
C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\
```

4. Uninstall cleanly at any time from Windows **Settings > Apps** or Control Panel.

### Option 2: Portable Bundle (No Installer)

Extract `SteelStructureSuite-bundle-1.6.0.zip` from [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) to `C:\Program Files\Autodesk\ApplicationPlugins\`, preserving this layout:

```text
C:\Program Files\Autodesk\ApplicationPlugins\
└─ SteelStructureSuite.bundle\
   ├─ PackageContents.xml
   └─ Contents\
      ├─ 2019\SteelStructureSuite.dll   # AutoCAD 2019-2020 (R23, .NET 4.8)
      ├─ 2021\SteelStructureSuite.dll   # AutoCAD 2021-2024 (R24, .NET 4.8)
      ├─ 2026\SteelStructureSuite.dll   # AutoCAD 2025-2026 (R25, .NET 8.0)
      ├─ Data\DefaultSectionCatalog.csv
      └─ Help\UserManual.md
```

### Option 3: Developer Load (`NETLOAD`)

For local debugging, open AutoCAD, run `NETLOAD`, select the compiled `SteelStructureSuite.dll` matching your AutoCAD version, and run `SS_RIBBON` if the tab is not already active.

## ZWCAD Build (`feature/zwcad` branch)

The same feature set targets both AutoCAD and ZWCAD. The ZWCAD port lives on the `feature/zwcad` branch and swaps the host assemblies:

| Host assembly | AutoCAD | ZWCAD |
|---|---|---|
| Database / geometry / colors | `AcCoreMgd.dll`, `AcDbMgd.dll`, `AcMgd.dll` | `ZwDatabaseMgd.dll`, `ZwDatabaseMgdBrep.dll` |
| Application services / editor | `AcCoreMgd.dll` | `ZwManaged.dll` |
| Ribbon | `AcMgd.dll` (`Autodesk.Windows`) | `ZdWindows.dll` (`ZwSoft.Windows`) |
| Target framework | .NET 4.8 / .NET 8.0 | .NET Framework 4.8 (ZWCAD managed runtime) |

### ZWCAD Install

**Option 1: Installer (recommended)**

1. Close any running ZWCAD instance.
2. Run `dist\SteelStructureSuite-Zwcad-1.6.0-setup.exe` (built with Inno Setup 6).
3. The installer:
   - copies the managed module into the ZWCAD install root (same layout as the ZWSOFT bundled managed plugins):

     ```text
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite.dll
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite\Data\DefaultSectionCatalog.csv
     C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite\Help\UserManual.md
     ```

   - writes the autoload registry entry (both `HKLM` and `HKCU`, for every locale subkey):

     ```text
     HKLM|HKCU\SOFTWARE\ZWSOFT\ZWCAD\<version>\<locale>\Applications\SteelStructureSuite
        LOADER    = SteelStructureSuite.dll
        MANAGED   = 1
        LOADCTRLS = 13
        Commands  = 77 SS_* commands
        Groups    = STEELSTRUCTURESUITE_CMDS
     ```

   - registers an uninstaller entry (Windows "Settings > Apps").

**Option 2: Scripted install**

```powershell
pwsh tools\Publish-Zwcad.ps1 -Install
```

Use `pwsh tools\Publish-Zwcad.ps1 -Uninstall` to remove it completely.

**Option 3: Manual load (`NETLOAD`)**

In ZWCAD run `NETLOAD` and pick
`C:\Program Files\ZWSOFT\ZWCAD 2026\SteelStructureSuite.dll`;
then run `SS_RIBBON` if the Ribbon tab is not shown.

### ZWCAD vs. AutoCAD differences

| Topic | AutoCAD build | ZWCAD build |
|---|---|---|
| Batch DWG → DXF | separate `accoreconsole.exe` process | no core console in ZWCAD; uses in-process side database `Database.DxfOut()` on the CAD main thread, split per file so CAD stays responsive |
| DXF version `AC1018` | supported (AutoCAD 2004) | ZWCAD's `DwgVersion` enum has no `AC1018`; the 2004 option falls back to 2000 |
| Target framework | .NET 4.8 / .NET 8.0 | .NET Framework 4.8 only |
| Autoload mechanism | Autodesk ApplicationPlugins Bundle | ZWCAD registry `Applications` entry (`LOADER` / `MANAGED` / `LOADCTRLS`) |

## Quick Start

1. Launch AutoCAD (2019–2026, x64). On startup, `SteelStructureSuite` loads automatically, registers grip and double-click overrules, and displays the dedicated Ribbon tab. If the tab is hidden after a workspace switch, run:

```text
SS_RIBBON
```

2. Create a parametric structure from the Ribbon or command line, for example a single-span portal frame (`SS_PORTAL`) or a four-column platform (`SS_PLATFORM`), and pick an insertion point in model space.
3. Modify the generated structure by dragging its orthogonal length/width/height grips or double-clicking the entity (or running `SS_EDIT`) to open the parameter editor.
4. Manage all structures in the drawing, extract a BOM, or generate detailing views:

```text
SS_MANAGER    # Search, filter, and zoom-focus parametric structures
SS_RENUMBER   # Batch unify prefixes and sequentially renumber tags
SS_BOM        # Aggregate steel weights and export .xlsx or CAD tables
SS_DRAWING    # Generate A1-A4 hidden-line engineering drawings
```

## Commands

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
| `SS_OVERRULE_ON` | Enable orthogonal parametric grip and centerline OSNAP overrules (enabled by default) |
| `SS_OVERRULE_OFF` | Disable parametric grip and OSNAP overrules and revert to native AutoCAD grips |
| `SS_RESETSETTINGS` | Reset saved local UI preferences to factory defaults |

### Parametric Structure Commands (44 Types)

| Category | Structure | Command | Reference Standard | Placement Mode |
|---|---|---|---|---|
| Single Steel Members | Straight Steel Member | `SS_MEMBER` | GB/T 11263 | Two-point 3D |
| | Steel Column (vertical, optional base) | `SS_COLUMN` | GB 50017 | Single point + elevation keywords |
| | Add / edit column base | `SS_ADDBASE` | GB 50017, GB 51022 | Select members |
| | Arc Steel Member | `SS_ARC` | Sweep along arc/circle/polyline | Pick path entity |
| | Spiral Steel Member | `SS_SPIRAL` | Sweep along AutoCAD `HELIX` | Pick helix entity |
| Industrial Frames | Single-Span Portal Frame | `SS_PORTAL` | GB 51022 | Single point |
| | Multi-Span Portal Frame | `SS_MULTIPORTAL` | GB 51022 | Single point |
| | Chevron-Braced Frame | `SS_BRACED` | GB 50017 | Single point |
| | Double-Tier Pipe Rack | `SS_DOUBLE` | HG/T 20670 | Single point |
| | Multi-Bay Space Frame | `SS_SPACEFRAME` | GB 50017 | Single point |
| | Pitched Roof Truss | `SS_TRUSS` | 05G515 | Single point |
| Platforms, Stairs & Handrails | Four-Column Space Platform | `SS_PLATFORM` | GB 50017, GB 4053 | Single point |
| | Cantilever Triangular Bracket | `SS_BRACKET` | GB 50017 | Single point |
| | Cantilever Inspection Walkway | `SS_WALKWAY` | GB 4053.3 | Single / two-point / chain |
| | Space Pipe Bridge Truss | `SS_PIPEBRIDGE` | HG/T 21629 | Single / two-point / chain |
| | Spiral Tank Stair | `SS_STAIR` | GB 4053.2 | Single point |
| | Straight Steel Stair | `SS_STAIR_STRAIGHT` | GB 4053.2 | Single / two-point |
| | Caged Vertical Ladder | `SS_LADDER` | GB 4053.1 | Single point |
| | Safety Handrail | `SS_HANDRAIL` | GB 4053.3 | Two-point / chain |
| Chemical Equipment | Tower Circular Platform | `SS_TOWER_PLAT` | HG/T 21543, GB 4053.3 | Single point (60°–360°) |
| | Vertical Vessel Steel Skirt | `SS_SKIRT` | NB/T 47041 | Single point |
| | Stiffened Pipe Shoe Support | `SS_PIPESHOE` | HG/T 21629 | Single / two-point |
| | Tank Roof Circular Handrail | `SS_TANK_RAIL` | SH/T 3007, GB 4053.3 | Single point (60°–360°) |
| | Horizontal Vessel Saddle | `SS_SADDLE` | NB/T 47042 | Single point |
| Power & Metallurgy | Substation A-Frame Gantry | `SS_GANTRY` | DL/T 5218 | Single point |
| | Cable Trench Multi-Tier Rack | `SS_CABLE_RACK` | DL/T 5221 | Two-point / chain |
| | Heavy Crane Runway Girder | `SS_CRANE_BEAM` | 20G520-1~2 | Two-point linear |
| | Column Cross Bracing | `SS_XBRACE` | 19G518-3 | Two-point linear |
| Zone Assemblies | Platform Assembly (columns + beams + deck + railing + stair) | `SS_ZONE_PLATFORM` | GB 50017 / GB 4053.3 | Single point (wire preview) |
| | Column Row (columns + bracing + corbels + crane girder + tie) | `SS_ZONE_COLROW` | GB 50017 / 16G519 | Single point (wire preview) |
| | Pipe Rack Bay Set (multi-tier by bay count) | `SS_ZONE_PIPERACK` | HG/T 20670 | Single point (wire preview) |
| | Stair Set (stringers + tread plates + handrails + supported landing) | `SS_ZONE_STAIR` | GB 4053.2 | Single point (wire preview) |
| | Portal Hall Set (multi-bay portal frames + purlins + bracing) | `SS_ZONE_HALL` | GB 51022 | Single point (wire preview) |
| | Walkway Bridge Set (piers + girders + deck + dual handrails) | `SS_ZONE_WALKWAY` | GB 50017 / GB 4053.3 | Single point (wire preview) |
| | Equipment Frame Set (multi-tier/bay frame + top deck + railing) | `SS_ZONE_EQFRAME` | GB 50017 | Single point (wire preview) |
| | Steel Canopy Set (columns + cantilevered rafters + struts + purlins) | `SS_ZONE_CANOPY` | GB 50017 | Single point (wire preview) |
| Pipe Supports & Hangers | Cantilever Pipe Support | `SS_PS_CANTILEVER` | HG/T 21629 D2/D3/G11 | Single point |
| | Triangular Pipe Support (under/over-braced) | `SS_PS_TRIANGLE` | HG/T 21629 D5/D6/G12 | Single point |
| | L / Inverted-L Pipe Frame | `SS_PS_LFRAME` | HG/T 21629 D7/G13 | Single point |
| | T / Inverted-T Pipe Frame | `SS_PS_TFRAME` | HG/T 21629 D12/G4 | Single point |
| | Portal / Inverted-Portal Pipe Frame | `SS_PS_PORTAL` | HG/T 21629 D8/D13/G5 | Single point |
| | Single-Rod Pipe Hanger | `SS_PS_RODHANGER` | 25S402 / C1 | Single point |
| | Double-Rod Trapeze Pipe Hanger | `SS_PS_DOUBLEROD` | 25S402 / C7 | Single point |
| | Pipe Trunnion Support Leg | `SS_PS_TRUNNION` | HG/T 21629 F2/F3 | Single point |
| | Adjustable Pipe Support | `SS_PS_ADJUSTABLE` | HG/T 21629 H1/H2 | Single point |

## Build and Packaging

Clone the repository:

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
cd SteelStructureSuite
```

Build a specific AutoCAD target with MSBuild (always use `/t:Rebuild` to avoid stale output caching):

```powershell
# AutoCAD 2019-2020 (R23, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2019" /p:TargetFramework=net48

# AutoCAD 2021-2024 (R24, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2021" /p:TargetFramework=net48

# AutoCAD 2025-2026 (R25, net8.0-windows)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2026" /p:TargetFramework=net8.0-windows
```

Build all installed targets, assemble the unified bundle, and generate `dist\SteelStructureSuite-bundle-1.6.0.zip` (and `dist\SteelStructureSuite-1.6.0-setup.exe` when Inno Setup 6 is installed):

```powershell
# Build and package into dist\
pwsh tools\Publish.ps1

# Build, package, and install into C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

To invoke Inno Setup 6 directly:

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=1.6.0 installer\SteelStructureSuite.iss
```

## Documentation

| Topic | What it covers | Link |
|---|---|---|
| User Manual | Ribbon panel overview, model manager, renumbering, section catalog, BOM, and detailing workflows (Chinese) | [docs/UserManual.md](./docs/UserManual.md) |
| Release History | Versioned changes and feature additions | [CHANGELOG.md](./CHANGELOG.md) |
| User Feedback & Log | Community feature requests and shipped status | [docs/FEEDBACK.md](./docs/FEEDBACK.md) |
| Sponsors | Supporters and acknowledgments list | [docs/SPONSORS.md](./docs/SPONSORS.md) |
| Bundle Manifest | AutoCAD R23/R24/R25 runtime loading and command registration | [installer/PackageContents.xml](./installer/PackageContents.xml) |
| Contributing | Development environment, branching, Conventional Commits, and build rules | [CONTRIBUTING.md](./CONTRIBUTING.md) |

## Contributing

Issues and pull requests are welcome. Please branch from `main`, follow [Conventional Commits](https://www.conventionalcommits.org/), keep each commit focused, and avoid committing build artifacts or local machine paths. See [CONTRIBUTING.md](./CONTRIBUTING.md) for full guidelines.

## Community & Support

- **Issues and Feature Requests**: [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **Releases**: [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)
- **Sponsor the Author**: [Afdian Creator Page](https://ifdian.net/a/zhangly1403) | [Direct Support](https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377)

### User Feedback & Delivered Features

Thanks to every engineer sharing practical suggestions from real projects—see the full log at [User Feedback & Iteration Log](./docs/FEEDBACK.md).

### Sponsors & Acknowledgments

This project is free and open-source. Sincere thanks to every supporter—see the full list at [Sponsors & Acknowledgments](./docs/SPONSORS.md).

### Standards and Engineering Disclaimer

- Parametric models implement geometric proportions based on publicly referenced national and industry standards (GB, HG/T, SH/T, DL/T, NB/T, and G-series standard atlases). This repository contains no copyrighted standard texts, scanned drawings, or proprietary third-party templates.
- Generated 3D geometry and material quantities are intended for conceptual layout, spatial coordination, clash checking, and preliminary estimation. Do not use outputs directly for fabrication or construction without independent structural engineering calculation and professional review.

## License

Licensed under the [GNU General Public License v3.0 (GPL-3.0)](./LICENSE).

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
