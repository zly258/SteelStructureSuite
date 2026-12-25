# SteelStructureSuite 源码编译与打包

[English](./BUILD.en.md) | [返回 README](../README.md)

克隆仓库：

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
# 或使用 Gitee 镜像（内容同步）
git clone https://gitee.com/zhangly258/SteelStructureSuite.git
cd SteelStructureSuite
```

使用 MSBuild 编译指定 AutoCAD 版本（请始终使用 `/t:Rebuild` 避免增量编译缓存残留）：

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

使用发布脚本一键编译本机已安装的各版本目标、组装统一 Bundle 并生成 `dist\SteelStructureSuite-bundle-2.5.0.zip`（检测到 Inno Setup 6 时同步生成 `dist\SteelStructureSuite-2.5.0-setup.exe`）：

```powershell
# 仅编译并在 dist\ 目录生成发布产物
pwsh tools\Publish.ps1

# 编译打包并直接安装到 C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

单独调用 Inno Setup 6 构建安装包：

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=2.5.0 installer\SteelStructureSuite.iss
```

**ZWCAD 版**（`feature/zwcad` 分支）使用独立发布脚本，编译目标为 ZWCAD 2026 托管程序集（`-p:ZwCADDir`，仅 `net48`），产物输出到 `bin\x64\Release_ZWCAD`：

```powershell
# 编译 ZWCAD 版并生成 dist\SteelStructureSuite-ZWCAD-2.0.0-setup.exe
pwsh tools\Publish-Zwcad.ps1

# 编译并安装到本机 ZWCAD（写入自动加载注册表，需要管理员）
pwsh tools\Publish-Zwcad.ps1 -Install

# 卸载本机 ZWCAD 版
pwsh tools\Publish-Zwcad.ps1 -Uninstall
```
