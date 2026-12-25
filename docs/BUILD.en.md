# SteelStructureSuite Build & Packaging

[简体中文](./BUILD.md) | [Back to README](../README.en.md)

Clone the repository:

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
# or use the Gitee mirror (kept in sync)
git clone https://gitee.com/zhangly258/SteelStructureSuite.git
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

# AutoCAD 2025-2027 (R25, net8.0-windows)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2026" /p:TargetFramework=net8.0-windows
```

Build all installed targets, assemble the unified bundle, and generate `dist\SteelStructureSuite-bundle-2.5.0.zip` (and `dist\SteelStructureSuite-2.5.0-setup.exe` when Inno Setup 6 is installed):

```powershell
# Build and package into dist\
pwsh tools\Publish.ps1

# Build, package, and install into C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

To invoke Inno Setup 6 directly:

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=2.5.0 installer\SteelStructureSuite.iss
```

**ZWCAD build** (on the `feature/zwcad` branch) uses a dedicated script that targets the ZWCAD 2026 managed assemblies (`-p:ZwCADDir`, `net48` only); output goes to `bin\x64\Release_ZWCAD`:

```powershell
# Build the ZWCAD package and generate dist\SteelStructureSuite-ZWCAD-2.0.0-setup.exe
pwsh tools\Publish-Zwcad.ps1

# Build and install into the local ZWCAD (writes the auto-load registry key; requires admin)
pwsh tools\Publish-Zwcad.ps1 -Install

# Uninstall the local ZWCAD build
pwsh tools\Publish-Zwcad.ps1 -Uninstall
```
