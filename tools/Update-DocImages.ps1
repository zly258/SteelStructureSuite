<#
.SYNOPSIS
    一键编译插件、启动 AutoCAD 2021 自动生成并更新所有文档图片（Ribbon、60类构件三维图、施工详图、材料表、主要 UI 界面）及 HTML 速查手册。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1 -SkipComponents
#>
[CmdletBinding()]
param(
    [string]$AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2021',
    [switch]$SkipComponents,
    [switch]$SkipConnections,
    [int]$TimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$docsDir = Join-Path $repoRoot 'docs'
$imagesDir = Join-Path $docsDir 'images'
$compDir = Join-Path $imagesDir 'components'
$connDir = Join-Path $imagesDir 'connections'
$galleryDir = Join-Path $repoRoot '_gallery'
$bundle21 = 'C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\Contents\2021'
$releaseDir = Join-Path $repoRoot 'SteelStructureSuite\bin\Release'

New-Item -ItemType Directory -Force -Path $imagesDir, $compDir, $connDir, $galleryDir | Out-Null

Write-Host '[1/4] 编译 SteelStructureSuite (net48 Release) 与测试程序集...' -ForegroundColor Cyan
dotnet build (Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj') -c Release -p:AutoCADDir="$AutoCADDir" -p:TargetFramework=net48
if ($LASTEXITCODE -ne 0) { throw 'SteelStructureSuite 编译失败' }

dotnet build (Join-Path $repoRoot 'SteelStructureSuite.Tests\SteelStructureSuite.Tests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'SteelStructureSuite.Tests 编译失败' }

$dllPath = Join-Path $releaseDir 'SteelStructureSuite.dll'
if (Test-Path $bundle21) {
    Copy-Item $dllPath (Join-Path $bundle21 'SteelStructureSuite.dll') -Force
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle21 'images\components') | Out-Null
    Copy-Item "$imagesDir\*.png" (Join-Path $bundle21 'images\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$compDir\*.png" (Join-Path $bundle21 'images\components\') -Force -ErrorAction SilentlyContinue
}

Write-Host '[2/4] 生成 AutoCAD 2021 自动化测试与截图脚本...' -ForegroundColor Cyan
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('_FILEDIA 0')
$lines.Add('_SECURELOAD 0')
$lines.Add('_GRIDMODE 0')
$lines.Add('_LOGFILEON')
$lines.Add('SS_RIBBON')
$lines.Add('SS_GALLERY_RIBBON')

if (-not $SkipComponents) {
    Remove-Item -Force -ErrorAction SilentlyContinue "$compDir\*.png"
    Set-Content -Path (Join-Path $galleryDir 'gallery_index.txt') -Value '0' -NoNewline
    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $galleryDir 'gallery_manifest.tsv')

    $enumText = Get-Content (Join-Path $repoRoot 'SteelStructureSuite\Domain\Enums\ParametricStructureType.cs')
    $enumPairs = foreach ($line in $enumText) {
        if ($line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
            [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
        }
    }
    $orderedNames = ($enumPairs | Sort-Object Id | Select-Object -ExpandProperty Name)

    $lines.Add('_-VIEW _SWISO')
    $lines.Add('_VSCURRENT _Realistic')
    foreach ($name in $orderedNames) {
        $lines.Add('SS_GALLERY_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$compDir\$name.png`"")
        $lines.Add('')
    }
}

if (-not $SkipConnections) {
    Remove-Item -Force -ErrorAction SilentlyContinue "$connDir\*.png"
    Set-Content -Path (Join-Path $galleryDir 'conn_index.txt') -Value '0' -NoNewline

    $connEnumText = Get-Content (Join-Path $repoRoot 'SteelStructureSuite\Domain\Connection\ConnectionEnums.cs')
    $inConnEnum = $false
    $connPairs = @()
    foreach ($line in $connEnumText) {
        if ($line -match 'enum\s+ConnectionType') { $inConnEnum = $true; continue }
        if ($inConnEnum -and $line -match '^\s*\}') { break }
        if ($inConnEnum -and $line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
            $connPairs += [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
        }
    }
    $orderedConnNames = ($connPairs | Sort-Object Id | Select-Object -ExpandProperty Name)

    $lines.Add('_-VIEW _SWISO')
    $lines.Add('_VSCURRENT _Realistic')
    foreach ($cname in $orderedConnNames) {
        $lines.Add('SS_GALLERY_CONN_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$connDir\$cname.png`"")
        $lines.Add('')
    }
}

# 关闭网格后截取材料统计表与施工详图
$lines.Add('_GRIDMODE 0')
$lines.Add('SS_GALLERY_TAKEOFF_TEST')
$lines.Add('_-VIEW _TOP')
$lines.Add('_VSCURRENT _2')
$lines.Add('_ZOOM _E')
$lines.Add('_REGEN')
$lines.Add("_PNGOUT `"$imagesDir\takeoff-sample.png`"")
$lines.Add('')

$lines.Add('_GRIDMODE 0')
$lines.Add('SS_GALLERY_DETAIL_DRAW')
$lines.Add('_-VIEW _TOP')
$lines.Add('_VSCURRENT _2')
$lines.Add('_ZOOM _E')
$lines.Add('_REGEN')
$lines.Add("_PNGOUT `"$imagesDir\detail-drawing.png`"")
$lines.Add('')

# 截取全部主要 WPF 业务窗口真实 UI
$lines.Add('SS_GALLERY_CAPTURE_UIS')
$lines.Add('_LOGFILEOFF')
$lines.Add('_QUIT')
$lines.Add('_N')
$lines.Add('')

$scrPath = Join-Path $galleryDir 'update_doc_images.scr'
Set-Content -Path $scrPath -Value ($lines -join "`r`n") -Encoding ASCII

Write-Host '[3/4] 启动 AutoCAD 2021 执行自动化测试与出图...' -ForegroundColor Cyan
$acadExe = Join-Path $AutoCADDir 'acad.exe'
$dwt = Join-Path $env:LOCALAPPDATA 'Autodesk\AutoCAD 2021\R24.0\chs\Template\acadiso.dwt'
$argsList = @('/nologo')
if (Test-Path $dwt) { $argsList += @('/t', "`"$dwt`"") }
$argsList += @('/b', "`"$scrPath`"")

$proc = Start-Process -FilePath $acadExe -ArgumentList $argsList -PassThru
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    Write-Warning "AutoCAD 超过 ${TimeoutSeconds}s 未自动退出，已强制结束进程。"
    $proc.Kill()
}

Write-Host '[4/4] 同步图片资源并重新生成 HTML 帮助与规范速查手册...' -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'images\components'), (Join-Path $releaseDir 'images\connections') | Out-Null
Copy-Item "$imagesDir\*.png" (Join-Path $releaseDir 'images\') -Force -ErrorAction SilentlyContinue
Copy-Item "$compDir\*.png" (Join-Path $releaseDir 'images\components\') -Force -ErrorAction SilentlyContinue
Copy-Item "$connDir\*.png" (Join-Path $releaseDir 'images\connections\') -Force -ErrorAction SilentlyContinue
if (Test-Path $bundle21) {
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle21 'images\connections') | Out-Null
    Copy-Item "$imagesDir\*.png" (Join-Path $bundle21 'images\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$compDir\*.png" (Join-Path $bundle21 'images\components\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$connDir\*.png" (Join-Path $bundle21 'images\connections\') -Force -ErrorAction SilentlyContinue
}

Add-Type -Path (Join-Path $repoRoot 'SteelStructureSuite.Tests\bin\Release\net8.0\SteelStructureSuite.Tests.dll')
$html = [SteelStructureSuite.Domain.Standards.ComponentStandardRegistry]::GenerateStandardsReferenceHtml('images/components/')
[System.IO.File]::WriteAllText((Join-Path $docsDir 'SteelStructureSuite_帮助与规范速查.html'), $html, (New-Object System.Text.UTF8Encoding($true)))

Write-Host "完成！构件图数量: $((Get-ChildItem "$compDir\*.png").Count)，顶层文档图数量: $((Get-ChildItem "$imagesDir\*.png").Count)" -ForegroundColor Green
