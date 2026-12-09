<#
.SYNOPSIS
    从 ComponentStandardRegistry 与 ParametricStructureType 枚举生成模型库清单文档
    docs/MODEL-CATALOG.md / docs/MODEL-CATALOG.en.md，并校验图库图片是否齐全。
.DESCRIPTION
    清单内容完全取自源码（命令名、规范编号、分类、构件枚举），不手写任何条目，
    因此新增或调整构件后重跑本脚本即可保持文档与代码一致。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-ModelCatalog.ps1
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$SkipImageCheck
)

$ErrorActionPreference = 'Stop'

$enumPath = Join-Path $RepoRoot 'SteelStructureSuite\Domain\Enums\ParametricStructureType.cs'
$registryPath = Join-Path $RepoRoot 'SteelStructureSuite\Domain\Standards\ComponentStandardRegistry.cs'
$componentsDir = Join-Path $RepoRoot 'docs\images\components'
$connectionsDir = Join-Path $RepoRoot 'docs\images\connections'
$imagesDir = Join-Path $RepoRoot 'docs\images'
$zhPath = Join-Path $RepoRoot 'docs\MODEL-CATALOG.md'
$enPath = Join-Path $RepoRoot 'docs\MODEL-CATALOG.en.md'
$scriptZhPath = Join-Path $RepoRoot 'docs\SCRIPT-CATALOG.md'
$scriptEnPath = Join-Path $RepoRoot 'docs\SCRIPT-CATALOG.en.md'

# ---------- 1. 解析构件枚举（仅主枚举，遇到首个右花括号停止） ----------
$enumOrder = New-Object System.Collections.Generic.List[string]
$inMainEnum = $false
foreach ($line in Get-Content $enumPath) {
    if (-not $inMainEnum) {
        if ($line -match 'enum\s+ParametricStructureType\b') { $inMainEnum = $true }
        continue
    }
    if ($line -match '^\s*\}') { break }
    if ($line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') { $enumOrder.Add($Matches[1]) }
}
if ($enumOrder.Count -eq 0) { throw '未能从 ParametricStructureType.cs 解析出构件枚举' }

# ---------- 2. 解析注册表条目 ----------
$text = Get-Content $registryPath -Raw
$pattern = 'Entry\("(?<key>[^"]+)",\s*"(?<name>[^"]+)",\s*"(?<cat>[^"]+)",\s*"(?<sub>[^"]+)",\s*"(?<cmd>[^"]+)",\s*"(?<glyph>[^"]+)",\s*"(?<std>[^"]+)",\s*"(?<clause>[^"]+)",\s*"(?<sum>[^"]+)"(?<rest>[^\)]*)\)'
$entries = foreach ($m in [regex]::Matches($text, $pattern, 'Singleline')) {
    $rest = $m.Groups['rest'].Value
    $structureType = $null
    $connectionType = $null
    if ($rest -match 'ParametricStructureType\.([A-Za-z0-9_]+)') { $structureType = $Matches[1] }
    if ($rest -match 'ConnectionType\.([A-Za-z0-9_]+)') { $connectionType = $Matches[1] }
    if (-not $structureType -and -not $connectionType) { continue }
    [PSCustomObject]@{
        Key           = $m.Groups['key'].Value
        Name          = $m.Groups['name'].Value
        Category      = $m.Groups['cat'].Value
        SubGroup      = $m.Groups['sub'].Value
        Command       = $m.Groups['cmd'].Value.Trim()
        Standard      = $m.Groups['std'].Value
        Clause        = $m.Groups['clause'].Value
        Summary       = $m.Groups['sum'].Value
        StructureType = $structureType
        ConnectionType = $connectionType
    }
}

$structures = @($entries | Where-Object { $_.StructureType })
$connections = @($entries | Where-Object { $_.ConnectionType })

$orderIndex = @{}
for ($i = 0; $i -lt $enumOrder.Count; $i++) { $orderIndex[$enumOrder[$i]] = $i }
$structures = @($structures | Sort-Object { $orderIndex[$_.StructureType] })

# ---------- 3. 图片清单与完整性校验 ----------
$componentImages = @{}
if (Test-Path $componentsDir) {
    foreach ($f in Get-ChildItem $componentsDir -Filter *.png) { $componentImages[$f.BaseName] = $f.Name }
}
$connectionImages = @{}
if (Test-Path $connectionsDir) {
    foreach ($f in Get-ChildItem $connectionsDir -Filter *.png) { $connectionImages[$f.BaseName] = $f.Name }
}

$missingImages = @()
foreach ($s in $structures) {
    if (-not $componentImages.ContainsKey($s.StructureType)) { $missingImages += "components/$($s.StructureType).png" }
}
foreach ($c in $connections) {
    if (-not $connectionImages.ContainsKey($c.ConnectionType)) { $missingImages += "connections/$($c.ConnectionType).png" }
}
if ($missingImages.Count -gt 0 -and -not $SkipImageCheck) {
    throw "以下构件缺少图库图片，请先运行 tools\Update-DocImages.ps1：`n  $($missingImages -join "`n  ")"
}

# ---------- 4. 分类汇总 ----------
$categoryOrder = @('型钢绘制', '厂房框架', '平台梯道', '化工设备', '电力冶金', '特种构件', '区域组合', '管道支吊架')
$categoryStats = foreach ($cat in $categoryOrder) {
    $group = @($structures | Where-Object { $_.SubGroup -eq $cat })
    if ($group.Count -eq 0) { continue }
    [PSCustomObject]@{ Name = $cat; Count = $group.Count; Items = $group }
}
$unknownCategories = @($structures | Where-Object { $_.SubGroup -notin $categoryOrder } | Select-Object -ExpandProperty SubGroup -Unique)
if ($unknownCategories.Count -gt 0) {
    throw "注册表中出现未在分类顺序里登记的子分类：$($unknownCategories -join '、')"
}

$standardFamilies = $structures |
    ForEach-Object { ($_.Standard -split '\s+')[0] } |
    Group-Object |
    Sort-Object Count -Descending

$topImages = @(Get-ChildItem $imagesDir -Filter *.png -File | Sort-Object Name)
$uiImages = @($topImages | Where-Object { $_.BaseName -like 'ui-*' })
$sampleImages = @($topImages | Where-Object { $_.BaseName -notlike 'ui-*' })

$totalStructures = $structures.Count
$totalConnections = $connections.Count
$totalImages = $componentImages.Count + $connectionImages.Count
$totalDocImages = $totalImages + $topImages.Count

$catEn = @{
    '型钢绘制'  = 'Steel Members'
    '厂房框架'  = 'Industrial Frames'
    '平台梯道'  = 'Platforms & Stairs'
    '化工设备'  = 'Chemical Equipment'
    '电力冶金'  = 'Power & Metallurgy'
    '特种构件'  = 'Special Structures'
    '区域组合'  = 'Zone Assemblies'
    '管道支吊架' = 'Pipe Supports & Hangers'
}

$stamp = Get-Date -Format 'yyyy-MM-dd'

# ---------- 5. 生成中文清单 ----------
$zh = New-Object System.Collections.Generic.List[string]
$zh.Add('# 模型库清单（Model Catalog）')
$zh.Add('')
$zh.Add('> 本文件由 `tools/Update-ModelCatalog.ps1` 从源码注册表自动生成，请勿手工编辑。最后生成：' + $stamp)
$zh.Add('')
$zh.Add('SteelStructureSuite 内置 **' + $totalStructures + ' 类参数化构件** 与 **' + $totalConnections + ' 类深化节点**，全部由 AutoCAD 真实三维实体生成，可在构件库（`SS_PARAM_CATALOG`）中按行业分类树浏览、搜索并直接插入。')
$zh.Add('')
$zh.Add('<img src="images/ui-catalog.png" width="820" alt="参数化构件库界面">')
$zh.Add('')
$zh.Add('## 分类总览')
$zh.Add('')
$zh.Add('| 行业分类 | 构件数量 | 占比 |')
$zh.Add('|---|---:|---:|')
foreach ($c in $categoryStats) {
    $pct = '{0:N1}%' -f ($c.Count * 100.0 / $totalStructures)
    $zh.Add("| $($c.Name) | $($c.Count) | $pct |")
}
$zh.Add("| **合计** | **$totalStructures** | **100.0%** |")
$zh.Add('')
$zh.Add('| 指标 | 数量 |')
$zh.Add('|---|---:|')
$zh.Add("| 参数化构件 | $totalStructures 类 |")
$zh.Add("| 深化节点 | $totalConnections 类 |")
$zh.Add("| 图库图片 | $totalImages 张 |")
$zh.Add("| 引用标准/图集 | $($standardFamilies.Count) 类 |")
$zh.Add('')
$zh.Add('## 规范来源分布')
$zh.Add('')
$zh.Add('| 标准系列 | 构件数量 |')
$zh.Add('|---|---:|')
foreach ($f in $standardFamilies) { $zh.Add("| $($f.Name) | $($f.Count) |") }
$zh.Add('')
$zh.Add('## 构件明细')
$zh.Add('')
$zh.Add('点击构件名称可查看对应的 AutoCAD 真实三维图库图片。')
$zh.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $zh.Add("### $($c.Name)（$($c.Count) 类）")
    $zh.Add('')
    $zh.Add('| # | 构件 | 预览 | 命令 | 主要标准 |')
    $zh.Add('|---:|---|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $zh.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($s.Name)`">]($img) | ``$($s.Command)`` | $($s.Standard) |")
    }
    $zh.Add('')
}

$zh.Add("## 深化节点明细（$totalConnections 类）")
$zh.Add('')
$zh.Add('| # | 节点 | 预览 | 命令 | 主要标准 |')
$zh.Add('|---:|---|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $zh.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($n.Name)`">]($img) | ``$($n.Command)`` | $($n.Standard) |")
}
$zh.Add('')
$zh.Add('## 相关文档')
$zh.Add('')
$zh.Add('- [项目主页](../README.md)')
$zh.Add('- [使用指南与功能速查（HTML）](./SteelStructureSuite_帮助与规范速查.html)')
$zh.Add('- [用户手册](./UserManual.md)')
$zh.Add('- [图库与脚本清单](./SCRIPT-CATALOG.md)')
$zh.Add('- [English Catalog](./MODEL-CATALOG.en.md)')
$zh.Add('')
$zh.Add('## 图库与脚本清单')
$zh.Add('')
$zh.Add("全部图片共 **$totalDocImages 张**：构件 $($componentImages.Count) 张、深化节点 $($connectionImages.Count) 张、界面与出图样例 $($topImages.Count) 张；完整图片清单与 `tools/` 脚本说明见独立文档 **[图库与脚本清单](./SCRIPT-CATALOG.md)**。")
$zh.Add('')
$zh.Add('```powershell')
$zh.Add('pwsh tools\Update-DocImages.ps1      # 全量重绘图片')
$zh.Add('pwsh tools\Update-ModelCatalog.ps1  # 重新生成全部清单')
$zh.Add('```')
$zh.Add('')

# ---------- 6. 生成英文清单 ----------
$en = New-Object System.Collections.Generic.List[string]
$en.Add('# Model Catalog')
$en.Add('')
$en.Add('> Generated from the source registry by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: ' + $stamp)
$en.Add('')
$en.Add('SteelStructureSuite ships **' + $totalStructures + ' parametric structure types** and **' + $totalConnections + ' detailing connections**, every one built as a real AutoCAD 3D solid and browsable from the tree catalog (`SS_PARAM_CATALOG`).')
$en.Add('')
$en.Add('<img src="images/ui-catalog.png" width="820" alt="Parametric catalog window">')
$en.Add('')
$en.Add('## Categories')
$en.Add('')
$en.Add('| Category | Structures | Share |')
$en.Add('|---|---:|---:|')
foreach ($c in $categoryStats) {
    $pct = '{0:N1}%' -f ($c.Count * 100.0 / $totalStructures)
    $en.Add("| $($catEn[$c.Name]) | $($c.Count) | $pct |")
}
$en.Add("| **Total** | **$totalStructures** | **100.0%** |")
$en.Add('')
$en.Add('| Metric | Count |')
$en.Add('|---|---:|')
$en.Add("| Parametric structure types | $totalStructures |")
$en.Add("| Detailing connections | $totalConnections |")
$en.Add("| Catalog images | $totalImages |")
$en.Add("| Referenced standards | $($standardFamilies.Count) families |")
$en.Add('')
$en.Add('## Standards Distribution')
$en.Add('')
$en.Add('| Standard family | Structures |')
$en.Add('|---|---:|')
foreach ($f in $standardFamilies) { $en.Add("| $($f.Name) | $($f.Count) |") }
$en.Add('')
$en.Add('## Structures')
$en.Add('')
$en.Add('Each name links to its real AutoCAD 3D catalog image.')
$en.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $en.Add("### $($catEn[$c.Name]) ($($c.Count))")
    $en.Add('')
    $en.Add('| # | Structure | Preview | Command | Primary standard |')
    $en.Add('|---:|---|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $en.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($s.Name)`">]($img) | ``$($s.Command)`` | $($s.Standard) |")
    }
    $en.Add('')
}

$en.Add("## Detailing Connections ($totalConnections)")
$en.Add('')
$en.Add('| # | Connection | Preview | Command | Primary standard |')
$en.Add('|---:|---|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $en.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($n.Name)`">]($img) | ``$($n.Command)`` | $($n.Standard) |")
}
$en.Add('')
$en.Add('## Related Documents')
$en.Add('')
$en.Add('- [Project Home](../README.en.md)')
$en.Add('- [HTML User & Reference Guide](./SteelStructureSuite_帮助与规范速查.html)')
$en.Add('- [User Manual](./UserManual.md)')
$en.Add('- [Gallery & Scripts](./SCRIPT-CATALOG.en.md)')
$en.Add('- [中文模型库清单](./MODEL-CATALOG.md)')
$en.Add('')
$en.Add('## Gallery and Scripts')
$en.Add('')
$en.Add("**$totalDocImages images** in total: $($componentImages.Count) structures, $($connectionImages.Count) detailing connections, and $($topImages.Count) UI/drawing samples. Full image inventory and `tools/` script descriptions: **[Gallery & Scripts](./SCRIPT-CATALOG.en.md)**.")
$en.Add('')
$en.Add('```powershell')
$en.Add('pwsh tools\Update-DocImages.ps1      # re-render every image')
$en.Add('pwsh tools\Update-ModelCatalog.ps1  # regenerate all catalogs')
$en.Add('```')
$en.Add('')

# ---------- 7. 生成独立图库与脚本清单 ----------
$sz = New-Object System.Collections.Generic.List[string]
$sz.Add('# 图库与脚本清单（Gallery & Scripts）')
$sz.Add('')
$sz.Add('> 本文件由 `tools/Update-ModelCatalog.ps1` 从源码与图片目录自动生成，请勿手工编辑。最后生成：' + $stamp)
$sz.Add('')
$sz.Add("全部图片均为插件在 AutoCAD 中实时建模后直接截图（西南等轴测 · 真实视觉样式 · 浅色背景），共 **$totalDocImages 张**：构件 $($componentImages.Count) 张、深化节点 $($connectionImages.Count) 张、界面与出图样例 $($topImages.Count) 张。")
$sz.Add('')
$sz.Add('| 指标 | 数量 |')
$sz.Add('|---|---:|')
$sz.Add("| 构件三维图 | $($componentImages.Count) 张 |")
$sz.Add("| 深化节点三维图 | $($connectionImages.Count) 张 |")
$sz.Add("| 界面截图 | $($uiImages.Count) 张 |")
$sz.Add("| 出图与算量样例 | $($sampleImages.Count) 张 |")
$sz.Add("| **合计** | **$totalDocImages 张** |")
$sz.Add('')

$sz.Add('## 脚本清单')
$sz.Add('')
$sz.Add('| 脚本 | 作用 | 输入 / 输出 |')
$sz.Add('|---|---|---|')
$sz.Add('| `tools/Update-DocImages.ps1` | 编译插件并驱动 AutoCAD 2021 批量重绘全部文档图片，随后裁剪白边、同步 HTML 速查手册 | 源码 → `docs/images/**`、`docs/SteelStructureSuite_帮助与规范速查.html` |')
$sz.Add('| `tools/Update-ModelCatalog.ps1` | 解析源码注册表，生成模型清单与本草图库/脚本清单，并校验图片完整性 | `ComponentStandardRegistry.cs`、`ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`、`docs/SCRIPT-CATALOG*.md` |')
$sz.Add('| `tools/Publish.ps1` | 多版本编译、组装统一 Bundle、生成 zip 与 Inno Setup 安装包 | `SteelStructureSuite.sln` → `dist/**` |')
$sz.Add('| `tools/Check-XamlResources.ps1` | 静态检查 XAML 中未定义的 StaticResource/DynamicResource 键 | `Views/**/*.xaml` → 控制台报告 |')
$sz.Add('| `SteelStructureSuite/Commands/GalleryCommands.cs` | AutoCAD 内的图库自动化命令（`SS_GALLERY_*`），负责建模、切浅色背景、截图与清单输出 | AutoCAD 会话 → `_gallery/**` |')
$sz.Add('')
$sz.Add('重新生成全部图片与清单：')
$sz.Add('')
$sz.Add('```powershell')
$sz.Add('# 1. 全量重绘图片（91 张真实三维图 + 8 张界面与出图样例）')
$sz.Add('pwsh tools\Update-DocImages.ps1')
$sz.Add('')
$sz.Add('# 2. 重新生成中英文模型清单与本清单')
$sz.Add('pwsh tools\Update-ModelCatalog.ps1')
$sz.Add('')
$sz.Add('# 3. 只重绘构件图，跳过节点图（可选）')
$sz.Add('pwsh tools\Update-DocImages.ps1 -SkipConnections')
$sz.Add('```')
$sz.Add('')
$sz.Add('## 构件三维图（' + $componentImages.Count + ' 张）')
$sz.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $sz.Add("### $($c.Name)（$($c.Count) 张）")
    $sz.Add('')
    $sz.Add('| # | 构件 | 图片 | 文件 |')
    $sz.Add('|---:|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $sz.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($s.Name)`">]($img) | ``docs/$img`` |")
    }
    $sz.Add('')
}

$sz.Add("## 深化节点三维图（$($connectionImages.Count) 张）")
$sz.Add('')
$sz.Add('| # | 节点 | 图片 | 文件 |')
$sz.Add('|---:|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $sz.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($n.Name)`">]($img) | ``docs/$img`` |")
}
$sz.Add('')

$sz.Add("## 界面与出图样例（$($topImages.Count) 张）")
$sz.Add('')
$sz.Add('| 图片 | 文件 |')
$sz.Add('|---|---|')
foreach ($t in $topImages) {
    $sz.Add("| [<img src=`"images/$($t.Name)`" width=`"260`" alt=`"$($t.BaseName)`">](images/$($t.Name)) | ``docs/images/$($t.Name)`` |")
}
$sz.Add('')
$sz.Add('## 相关文档')
$sz.Add('')
$sz.Add('- [项目主页](../README.md)')
$sz.Add('- [模型库清单](./MODEL-CATALOG.md)')
$sz.Add('- [English Gallery & Scripts](./SCRIPT-CATALOG.en.md)')
$sz.Add('')

$se = New-Object System.Collections.Generic.List[string]
$se.Add('# Gallery & Scripts')
$se.Add('')
$se.Add('> Generated from the source registry and image folders by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: ' + $stamp)
$se.Add('')
$se.Add("Every image is captured directly in AutoCAD right after the plugin builds the geometry (SW isometric, Realistic visual style, light background): **$totalDocImages images** total - $($componentImages.Count) structures, $($connectionImages.Count) detailing connections, and $($topImages.Count) UI/drawing samples.")
$se.Add('')
$se.Add('| Metric | Count |')
$se.Add('|---|---:|')
$se.Add("| Structure images | $($componentImages.Count) |")
$se.Add("| Connection images | $($connectionImages.Count) |")
$se.Add("| UI screenshots | $($uiImages.Count) |")
$se.Add("| Drawing and BOM samples | $($sampleImages.Count) |")
$se.Add("| **Total** | **$totalDocImages** |")
$se.Add('')

$se.Add('## Scripts')
$se.Add('')
$se.Add('| Script | Purpose | Input / Output |')
$se.Add('|---|---|---|')
$se.Add('| `tools/Update-DocImages.ps1` | Builds the plugin, drives AutoCAD 2021 to re-render all documentation images, then crops whitespace and syncs the HTML handbook | source → `docs/images/**`, `docs/SteelStructureSuite_帮助与规范速查.html` |')
$se.Add('| `tools/Update-ModelCatalog.ps1` | Parses the source registry to generate both catalogs and validates image completeness | `ComponentStandardRegistry.cs`, `ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`, `docs/SCRIPT-CATALOG*.md` |')
$se.Add('| `tools/Publish.ps1` | Multi-version build, unified bundle assembly, zip and Inno Setup installer | `SteelStructureSuite.sln` → `dist/**` |')
$se.Add('| `tools/Check-XamlResources.ps1` | Static check for undefined StaticResource/DynamicResource keys | `Views/**/*.xaml` → console report |')
$se.Add('| `SteelStructureSuite/Commands/GalleryCommands.cs` | In-AutoCAD gallery automation commands (`SS_GALLERY_*`) for modeling, light background, capture, and manifests | AutoCAD session → `_gallery/**` |')
$se.Add('')
$se.Add('Regenerate every image and catalog:')
$se.Add('')
$se.Add('```powershell')
$se.Add('# 1. Re-render all images (91 real 3D images plus 8 UI and drawing samples)')
$se.Add('pwsh tools\Update-DocImages.ps1')
$se.Add('')
$se.Add('# 2. Regenerate both catalogs')
$se.Add('pwsh tools\Update-ModelCatalog.ps1')
$se.Add('')
$se.Add('# 3. Structures only, skip connections (optional)')
$se.Add('pwsh tools\Update-DocImages.ps1 -SkipConnections')
$se.Add('```')
$se.Add('')
$se.Add('## Structure Images (' + $componentImages.Count + ')')
$se.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $se.Add("### $($catEn[$c.Name]) ($($c.Count))")
    $se.Add('')
    $se.Add('| # | Structure | Image | File |')
    $se.Add('|---:|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $se.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($s.Name)`">]($img) | ``docs/$img`` |")
    }
    $se.Add('')
}

$se.Add("## Detailing Connection Images ($($connectionImages.Count))")
$se.Add('')
$se.Add('| # | Connection | Image | File |')
$se.Add('|---:|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $se.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($n.Name)`">]($img) | ``docs/$img`` |")
}
$se.Add('')

$se.Add("## UI and Drawing Samples ($($topImages.Count))")
$se.Add('')
$se.Add('| Image | File |')
$se.Add('|---|---|')
foreach ($t in $topImages) {
    $se.Add("| [<img src=`"images/$($t.Name)`" width=`"260`" alt=`"$($t.BaseName)`">](images/$($t.Name)) | ``docs/images/$($t.Name)`` |")
}
$se.Add('')
$se.Add('## Related Documents')
$se.Add('')
$se.Add('- [Project Home](../README.en.md)')
$se.Add('- [Model Catalog](./MODEL-CATALOG.en.md)')
$se.Add('- [中文图库与脚本清单](./SCRIPT-CATALOG.md)')
$se.Add('')

$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($zhPath, $zh, $utf8)
[System.IO.File]::WriteAllLines($enPath, $en, $utf8)
[System.IO.File]::WriteAllLines($scriptZhPath, $sz, $utf8)
[System.IO.File]::WriteAllLines($scriptEnPath, $se, $utf8)

Write-Host "已生成模型库清单：" -ForegroundColor Green
Write-Host "  $zhPath ($totalStructures 构件 / $totalConnections 节点)"
Write-Host "  $enPath"
Write-Host "  $scriptZhPath"
Write-Host "  $scriptEnPath"
Write-Host "图库图片校验：构件 $($componentImages.Count) 张，节点 $($connectionImages.Count) 张，界面/样例 $($topImages.Count) 张，合计 $totalDocImages 张，缺失 $($missingImages.Count) 张。"
