# 贡献指南

感谢你关注本项目。以下约定可帮助你的贡献被顺利合入。

## 一、开发环境

| 项目 | 要求 |
| --- | --- |
| 操作系统 | Windows 10 x64 |
| AutoCAD | 2019 ~ 2024（用于提供 `AcCoreMgd` / `AcDbMgd` / `AcMgd` / `AdWindows` 引用） |
| 运行时 | .NET Framework 4.8 |
| IDE / 编译器 | Visual Studio 2019 或 2022（MSBuild） |
| 打包 | Inno Setup 6.x（可选） |

## 二、分支与提交

- 从 `main` 切出特性分支，命名建议 `feat/<简述>`、`fix/<简述>`、`docs/<简述>`；
- 提交信息采用 [Conventional Commits](https://www.conventionalcommits.org/) 规范：

  ```text
  feat(components): 新增塔器环形检修平台构件
  fix(drawing): 修复出图服务 Vector2d/Point2d 类型误用
  docs(readme): 更新支持版本区间与 AutoCADDir 编译说明
  ```

- 一个提交只做一件事，提交前确认 `git diff` 中不含构建产物、临时文件与本机路径。

## 三、构建

```bash
# 必须使用 Rebuild，避免 MSBuild 依据时间戳跳过编译
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64

# 面向其它 AutoCAD 版本（托管程序集版本随产品版本变化，不可混用）
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 ^
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2021"
```

校验产物是否包含最新命令：

```bash
rg -a -o "SS_[A-Z_]{3,}" SteelStructureSuite\bin\x64\Release\SteelStructureSuite.dll | sort -u
```

## 四、新增构件类型的检查清单

新增一种参数化构件时，至少需要同步以下位置：

1. `Domain/Enums/ParametricStructureType.cs` —— 枚举项与行业分类注释；
2. `Domain/Models/SteelStructureParams.cs` —— 显示名、`CategoryName` / `CategoryOrder`、工程预设；
3. `Services/Modeling/SteelStructureBuilder.cs` —— 三维几何构造（`Build*Parts`）与分发 `switch`；
4. `Services/Interaction/SteelGripOverrule.cs` —— 夹点复写行为；
5. `Views/Controls/StructureSchematicControl.cs` —— 参数窗口的二维示意图；
6. `Views/StructureEditWindow.xaml.cs` —— 参数编辑界面的字段绑定；
7. `Commands/ModelingCommands.cs` —— `SS_` 命令方法；
8. `Ribbon/SteelRibbonBuilder.cs` —— 功能区按钮；
9. `installer/PackageContents.xml` —— 命令登记；
10. `README.md` / `docs/UserManual.md` —— 构件表、命令表、参数说明。

> `EnableDefaultCompileItems` 已关闭，新增 `.cs` / `.xaml` 文件时必须同步写入 `.csproj` 的 `<Compile>` / `<Page>` 节点。

## 五、引用标准时的要求

- **务必核对标准号与标准全称**（例如 `NB/T 47041《塔式容器》`），错误的标准号是开源后最容易被指出的问题；
- 建议在构件注释与文档中同时给出标准号与全称，便于读者检索；
- 不得复制标准原文、图集原图或第三方图纸内容，本项目只做参数化几何实现；
- 涉及标准的几何应为工程近似模型，需在文档中说明不可直接用于施工图。

## 六、界面、代码与三维建模风格

- **三维实体光滑建模规范（强制）**：
  - **严禁使用多段直圆柱、短折线段或碎块硬拼弧形/环形/曲面实体**（如 U 型管卡半圆、抱箍圆环、弧形托板、弯头等）；
  - **严禁以「兼容性兜底」「极端环境降级」等理由保留拼接实现**：原生曲面接口返回失败时必须报错或跳过该零件，不得回退到多段折板/多段圆柱拼接。宁可缺件并记录告警，也不得输出带接缝的伪弧面；
  - 代码评审时把「是否存在拼接兜底分支」作为三维建模改动的必查项，`segs`、`chord`、`for` 循环叠加 `CreateBox` 生成弧面的写法一律视为不合规；
  - 圆弧形与环形回转体优先使用 ACIS 原生 **`Solid3d.CreateRevolvedSolid`**（由截面 `Region` 绕中心轴旋转指定角度一次成型，零接缝）；
  - 沿任意空间曲线（圆弧、螺旋线、样条）等截面拉伸使用 **`Solid3d.CreateSweptSolid`** 沿真曲线扫掠；
  - 变截面过渡体（如圆转方、偏心异径、变截面斜柱/裙座等）使用 **`Solid3d.CreateLoftedSolid`** 放样成型；
  - 管与管/柱与板相贯切口使用原生三维实体 **`BooleanOperation(BoolSubtract)`** 精确求差，不做多边形近似。
- WPF 界面改动请遵循仓库的 UI 规范（紧凑布局、防截断、状态必须同时设置前景与背景色）；
- 注释使用中文，说明「为什么」而非「做了什么」；
- 异常处理避免空 `catch { }` 静默吞掉问题，至少记录到调试输出。

## 七、提交 Pull Request

1. 从 `main` 创建分支并完成修改；
2. 确认本地可编译（`/t:Rebuild`）且功能区按钮、命令、参数界面均可用；
3. 在 PR 描述中写明：修改内容、影响范围、验证方式、关联 Issue；
4. 涉及界面截图请附上；
5. 保持一次 PR 聚焦单一主题，便于评审。

## 八、行为准则

请保持友善、专业、就事论事的交流风格。我们以「对代码本身」为唯一评判对象，尊重不同观点。

## 九、版本发布与 GitHub Release 规范

发布新版本时需严格遵循以下流程与格式，保持各版本 Release 页面风格一致：

### 1. 版本号同步清单（语义化版本 `X.Y.Z`）

发布前须同步更新以下 6 处版本号：

1. `SteelStructureSuite/SteelStructureSuite.csproj` —— `<Version>`、`<AssemblyVersion>`、`<FileVersion>`；
2. `installer/PackageContents.xml` —— `AppVersion`、`FriendlyVersion` 及各年份组件 `Version`；
3. `installer/SteelStructureSuite.iss` —— `#define AppVersion "X.Y.Z"`；
4. `tools/Publish.ps1` —— 绿色包文件名 `dist\SteelStructureSuite-bundle-X.Y.Z.zip`；
5. `README.md` —— 下载文件名与打包命令示例中的 `X.Y.Z`；
6. `CHANGELOG.md` —— 新增或归档 `## [X.Y.Z] - YYYY-MM-DD`。

### 2. 构建产物与校验

运行发布脚本生成全版本（R23 / R24 / R25）安装包与绿色包，并计算 SHA256 校验值：

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/Publish.ps1 -Install
Get-FileHash "dist\SteelStructureSuite-X.Y.Z-setup.exe", "dist\SteelStructureSuite-bundle-X.Y.Z.zip" -Algorithm SHA256 |
    ForEach-Object { "$($_.Hash.ToLowerInvariant())  $([System.IO.Path]::GetFileName($_.Path))" }
```

### 3. Tag 与 Release 标题规范

- **Tag 名称**：`vX.Y.Z`（使用附注标签 `git tag -a vX.Y.Z -m "..."`）；
- **Release 标题**：**纯版本号 `vX.Y.Z`**，不附加中英文副标题；
- **变更范围**：严格以 `git log v<上一版本>..vX.Y.Z` 的真实提交为准，不混入已在上版发布的内容；
- **上传附件**：固定上传 `SteelStructureSuite-X.Y.Z-setup.exe` 与 `SteelStructureSuite-bundle-X.Y.Z.zip`。

### 4. Release 正文标准模板（单页中英双语）

标准模板已单独维护于 [`.github/RELEASE_TEMPLATE.md`](./.github/RELEASE_TEMPLATE.md)，发布时可直接复制或基于该模板生成说明文件后执行：

```powershell
git push origin main
git push origin vX.Y.Z
gh release create vX.Y.Z `
  "dist\SteelStructureSuite-X.Y.Z-setup.exe" `
  "dist\SteelStructureSuite-bundle-X.Y.Z.zip" `
  --title "vX.Y.Z" `
  --notes-file <filled-release-notes.md>
```

```markdown
[简体中文](#简体中文) | [English](#english)

## 简体中文

<一句话概括本版本核心亮点>

### 新增

- **<功能名（命令名）>**：<简明说明>

### 变更

- **<优化项>**：<简明说明>

### 修复

- <修复内容>

### 发布产物与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-X.Y.Z-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-X.Y.Z.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | 绿色 Autodesk Bundle 压缩包 |

```text
<sha256-lowercase>  SteelStructureSuite-X.Y.Z-setup.exe
<sha256-lowercase>  SteelStructureSuite-bundle-X.Y.Z.zip
```

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v<上一版本>...vX.Y.Z

---

## English

<One-sentence summary of the release highlights.>

### Added

- **<Feature (`COMMAND`)>**: <concise description>

### Changed

- **<Change>**: <concise description>

### Fixed

- <fix description>

### Assets & Verification

| File | Platform / Target | Notes |
|---|---|---|
| `SteelStructureSuite-X.Y.Z-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup installer |
| `SteelStructureSuite-bundle-X.Y.Z.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Portable Autodesk bundle archive |

```text
<sha256-lowercase>  SteelStructureSuite-X.Y.Z-setup.exe
<sha256-lowercase>  SteelStructureSuite-bundle-X.Y.Z.zip
```

**Full Changelog**: https://github.com/zly258/SteelStructureSuite/compare/v<上一版本>...vX.Y.Z
```
