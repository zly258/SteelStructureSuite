<#
.SYNOPSIS
    一键编译插件、启动 AutoCAD 2021 自动生成并更新所有文档图片（Ribbon、79 类构件与 12 类深化节点三维图、施工详图、材料表、主要 UI 界面）及 HTML 速查手册。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1 -SkipComponents
#>
[CmdletBinding()]
param(
    [string]$AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2021',
    [switch]$SkipComponents,
    [switch]$SkipConnections,
    [int]$TimeoutSeconds = 360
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
dotnet build (Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj') -c Release "-p:AutoCADDir=$AutoCADDir" -p:TargetFramework=net48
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
$lines.Add('SS_GALLERY_LIGHT_BG')

if (-not $SkipComponents) {
    Remove-Item -Force -ErrorAction SilentlyContinue "$compDir\*.png"
    Set-Content -Path (Join-Path $galleryDir 'gallery_index.txt') -Value '0' -NoNewline
    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $galleryDir 'gallery_manifest.tsv')

    # 只解析 ParametricStructureType 主枚举，遇到第一个右花括号即停止；
    # 否则紧随其后的 SteelPlateShapeMode / SteelPlateOrientation / SteelPlateSurfaceType
    # 会被误读成构件，导致索引整体错位、图片与文件名对不上。
    $enumText = Get-Content (Join-Path $repoRoot 'SteelStructureSuite\Domain\Enums\ParametricStructureType.cs')
    $inMainEnum = $false
    $enumPairs = @()
    foreach ($line in $enumText) {
        if (-not $inMainEnum) {
            if ($line -match 'enum\s+ParametricStructureType\b') { $inMainEnum = $true }
            continue
        }
        if ($line -match '^\s*\}') { break }
        if ($line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
            $enumPairs += [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
        }
    }
    if ($enumPairs.Count -eq 0) { throw '未能从 ParametricStructureType.cs 解析出任何构件枚举' }
    $orderedNames = ($enumPairs | Sort-Object Id | Select-Object -ExpandProperty Name)

    $boxGirderBridgeNames = @(
        'SteelBoxGirderBridge',
        'SteelBoxGirderBridgeSingleCell',
        'SteelBoxGirderBridgeMultiCell',
        'SteelBoxGirderBridgeStreamlined'
    )
    $lines.Add('_-VIEW _SWISO')
    $lines.Add('_VSCURRENT _Realistic')
    foreach ($name in $orderedNames) {
        $isBoxBridge = $boxGirderBridgeNames -contains $name
        $lines.Add('SS_GALLERY_STEP')
        if ($isBoxBridge) {
            # 钢箱梁桥采用敞口端部等轴测视角，确保清晰展示箱室数、腹板、U 肋与内部横隔板
            $lines.Add('_-VPOINT -1.6,-0.9,0.55')
        }
        $lines.Add('_ZOOM _E')
        $lines.Add('_ZOOM 0.85x')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$compDir\$name.png`"")
        $lines.Add('')
        if ($isBoxBridge) {
            $lines.Add('_-VIEW _SWISO')
        }
    }

    # 额外截取 4 类异形钢板预设真实三维图（三角堰 / 矩形水槽 / 锥形泥斗 / 折板瓦楞）
    Set-Content -Path (Join-Path $galleryDir 'plate_preset_index.txt') -Value '0' -NoNewline
    foreach ($presetName in @('Plate_TriangularWeir', 'Plate_RectangularTrough', 'Plate_ConicalSludgeHopper', 'Plate_PathExtruded')) {
        $lines.Add('SS_GALLERY_PLATE_PRESET_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_ZOOM 0.85x')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$compDir\$presetName.png`"")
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
        $lines.Add('_ZOOM 0.85x')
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
$lines.Add('SS_GALLERY_RESTORE_BG')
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

$env:SS_GALLERY_OUT = $galleryDir
$proc = Start-Process -FilePath $acadExe -ArgumentList $argsList -PassThru
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    Write-Warning "AutoCAD 超过 ${TimeoutSeconds}s 未自动退出，已强制结束进程。"
    $proc.Kill()
}

Write-Host '[4/4] 转换浅色背景、智能裁剪并同步图片资源与 HTML 手册...' -ForegroundColor Cyan
$postScript = @'
param([string]$cDir, [string]$nDir)
Add-Type -AssemblyName System.Drawing
$csCrop = @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class DocImagePostProcessor
{
    public static void ConvertToLightCropped(string pngPath)
    {
        if (!File.Exists(pngPath)) return;
        byte[] bytes = File.ReadAllBytes(pngPath);
        using (var ms = new MemoryStream(bytes))
        using (var srcRaw = (Bitmap)Image.FromStream(ms))
        using (var src = srcRaw.PixelFormat == PixelFormat.Format32bppArgb
            ? (Bitmap)srcRaw.Clone()
            : srcRaw.Clone(new Rectangle(0, 0, srcRaw.Width, srcRaw.Height), PixelFormat.Format32bppArgb))
        {
            int w = src.Width, h = src.Height;
            var rect = new Rectangle(0, 0, w, h);
            BitmapData data = src.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = Math.Abs(data.Stride);
            byte[] buf = new byte[stride * h];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);

            int minX = w, minY = h, maxX = -1, maxY = -1;
            const int darkBgR = 33, darkBgG = 40, darkBgB = 48;
            const int lightBgR = 248, lightBgG = 250, lightBgB = 252;
            for (int y = 0; y < h; y++)
            {
                int row = y * stride;
                for (int x = 0; x < w; x++)
                {
                    int idx = row + x * 4;
                    byte b = buf[idx], g = buf[idx + 1], r = buf[idx + 2];
                    bool isTopRightButtons = x > w - 70 && y < 32;
                    bool isDarkBg = Math.Abs(r - darkBgR) <= 18 && Math.Abs(g - darkBgG) <= 18 && Math.Abs(b - darkBgB) <= 18;
                    bool isLightBg = Math.Abs(r - lightBgR) <= 10 && Math.Abs(g - lightBgG) <= 10 && Math.Abs(b - lightBgB) <= 10;
                    bool isBg = isDarkBg || isLightBg;
                    if (isBg || isTopRightButtons)
                    {
                        buf[idx] = 252; buf[idx + 1] = 250; buf[idx + 2] = 248; buf[idx + 3] = 255;
                    }
                    else
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            Marshal.Copy(buf, 0, data.Scan0, buf.Length);
            src.UnlockBits(data);

            const int outW = 960, outH = 640;
            using (var dst = new Bitmap(outW, outH, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.FromArgb(248, 250, 252));
                if (maxX > minX && maxY > minY)
                {
                    int bw = maxX - minX + 1, bh = maxY - minY + 1;
                    int pad = (int)(Math.Max(bw, bh) * 0.12);
                    int cx0 = Math.Max(0, minX - pad), cy0 = Math.Max(0, minY - pad);
                    int cx1 = Math.Min(w - 1, maxX + pad), cy1 = Math.Min(h - 1, maxY + pad);
                    int cw = cx1 - cx0 + 1, ch = cy1 - cy0 + 1;
                    double scale = Math.Min((outW - 32.0) / cw, (outH - 32.0) / ch);
                    int dw = Math.Max(1, (int)(cw * scale)), dh = Math.Max(1, (int)(ch * scale));
                    int dx = (outW - dw) / 2, dy = (outH - dh) / 2;
                    g.DrawImage(src, new Rectangle(dx, dy, dw, dh), new Rectangle(cx0, cy0, cw, ch), GraphicsUnit.Pixel);
                }
                dst.Save(pngPath, ImageFormat.Png);
            }
        }
    }
}
"@
Add-Type -TypeDefinition $csCrop -ReferencedAssemblies System.Drawing
Get-ChildItem "$cDir\*.png","$nDir\*.png" -ErrorAction SilentlyContinue | ForEach-Object {
    [DocImagePostProcessor]::ConvertToLightCropped($_.FullName)
}
'@
$postPs1 = Join-Path $galleryDir 'post_crop.ps1'
Set-Content -Path $postPs1 -Value $postScript -Encoding UTF8
powershell.exe -NoProfile -ExecutionPolicy Bypass -File $postPs1 $compDir $connDir
if ($LASTEXITCODE -ne 0) { throw '浅色背景裁剪失败' }
New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'images\components'), (Join-Path $releaseDir 'images\connections') | Out-Null
if (-not $SkipComponents) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $releaseDir 'images\components\*.png') }
if (-not $SkipConnections) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $releaseDir 'images\connections\*.png') }
Copy-Item "$imagesDir\*.png" (Join-Path $releaseDir 'images\') -Force -ErrorAction SilentlyContinue
Copy-Item "$compDir\*.png" (Join-Path $releaseDir 'images\components\') -Force -ErrorAction SilentlyContinue
Copy-Item "$connDir\*.png" (Join-Path $releaseDir 'images\connections\') -Force -ErrorAction SilentlyContinue
if (Test-Path $bundle21) {
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle21 'images\components'), (Join-Path $bundle21 'images\connections') | Out-Null
    if (-not $SkipComponents) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $bundle21 'images\components\*.png') }
    if (-not $SkipConnections) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $bundle21 'images\connections\*.png') }
    Copy-Item "$imagesDir\*.png" (Join-Path $bundle21 'images\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$compDir\*.png" (Join-Path $bundle21 'images\components\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$connDir\*.png" (Join-Path $bundle21 'images\connections\') -Force -ErrorAction SilentlyContinue
}

Add-Type -Path (Join-Path $repoRoot 'SteelStructureSuite.Tests\bin\Release\net8.0\SteelStructureSuite.Tests.dll')
$html = [SteelStructureSuite.Domain.Standards.ComponentStandardRegistry]::GenerateStandardsReferenceHtml('images/components/')
[System.IO.File]::WriteAllText((Join-Path $docsDir 'SteelStructureSuite_帮助与规范速查.html'), $html, (New-Object System.Text.UTF8Encoding($true)))

Write-Host "完成！构件图数量: $((Get-ChildItem "$compDir\*.png").Count)，顶层文档图数量: $((Get-ChildItem "$imagesDir\*.png").Count)" -ForegroundColor Green
