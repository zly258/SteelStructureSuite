<#
.SYNOPSIS
    自动启动 CAD（ZWCAD / AutoCAD），逐份校验并建模指定目录下的全部 SteelStructureDSL (*.dsl.json)，
    导出俯视/等轴测/前视/右视四张原始视图并合成带标注的 2x2 四视图 PNG 与 report.json，方便 Agent 排查三维外形。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Verify-DslLibrary.ps1
    pwsh -ExecutionPolicy Bypass -File tools\Verify-DslLibrary.ps1 -Filter '*stair*' -SkipBuild
    pwsh -ExecutionPolicy Bypass -File tools\Verify-DslLibrary.ps1 -InstallPlugin
    pwsh -ExecutionPolicy Bypass -File tools\Verify-DslLibrary.ps1 -CompositeOnly
#>
[CmdletBinding()]
param(
    [string]$DslDir = '',
    [string]$OutputDir = '',
    [ValidateSet('Zwcad', 'AutoCAD')]
    [string]$Cad = 'Zwcad',
    [string]$CadDir = '',
    [string]$Filter = '*',
    [ValidateSet('Conceptual', 'Realistic', 'Shaded', 'Hidden', '2DWireframe')]
    [string]$ViewStyle = 'Conceptual',
    [switch]$SkipBuild,
    [switch]$InstallPlugin,
    [switch]$AllowOutdatedPlugin,
    [switch]$CompositeOnly,
    [int]$TimeoutSeconds = 420,
    [switch]$SkipConnectivityGate,
    [double]$ConnectivityThresholdMm = 1.0
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($DslDir)) {
    $DslDir = Join-Path $repoRoot 'dsl'
}
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot '_gallery\dsl_verify'
}
$DslDir = [System.IO.Path]::GetFullPath($DslDir)
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

if (-not (Test-Path -LiteralPath $DslDir)) {
    throw "未找到 DSL 目录: $DslDir"
}

$rawDir = Join-Path $OutputDir 'raw'
$quadDir = Join-Path $OutputDir 'quad'
New-Item -ItemType Directory -Force -Path $OutputDir, $rawDir, $quadDir | Out-Null

function Resolve-MSBuild {
    $candidates = @(
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe'
    )
    foreach ($c in $candidates) { if (Test-Path -LiteralPath $c) { return $c } }
    $found = Get-ChildItem 'C:\Program Files\Microsoft Visual Studio' -Recurse -Filter MSBuild.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match 'MSBuild\\Current\\Bin' } | Select-Object -First 1
    if ($found) { return $found.FullName }
    throw '找不到 MSBuild.exe，请先安装 Visual Studio 2022 或使用 -SkipBuild。'
}

function Resolve-CadDir {
    param([string]$Kind, [string]$Hint)
    if (-not [string]::IsNullOrWhiteSpace($Hint)) {
        if (-not (Test-Path -LiteralPath $Hint)) { throw "指定的 CAD 目录不存在: $Hint" }
        return $Hint
    }
    if ($Kind -eq 'Zwcad') {
        foreach ($d in @(
            'C:\Program Files\ZWSOFT\ZWCAD 2026',
            'C:\Program Files\ZWSOFT\ZWCAD 2025',
            'C:\Program Files (x86)\ZWSOFT\ZWCAD 2026'
        )) {
            if (Test-Path -LiteralPath (Join-Path $d 'ZWCAD.exe')) { return $d }
        }
        throw '未找到 ZWCAD 安装目录，请通过 -CadDir 指定。'
    }
    else {
        foreach ($d in @(
            'C:\Program Files\Autodesk\AutoCAD 2026',
            'C:\Program Files\Autodesk\AutoCAD 2025',
            'C:\Program Files\Autodesk\AutoCAD 2021',
            'C:\Program Files\Autodesk\AutoCAD 2019'
        )) {
            if (Test-Path -LiteralPath (Join-Path $d 'acad.exe')) { return $d }
        }
        throw '未找到 AutoCAD 安装目录，请通过 -CadDir 指定。'
    }
}

function New-AsciiSlug {
    param([int]$Index, [string]$BaseName)
    $clean = ($BaseName -replace '\.dsl$', '') -replace '[^A-Za-z0-9_-]', '_'
    $clean = $clean.Trim('_')
    if ([string]::IsNullOrWhiteSpace($clean)) { $clean = 'item' }
    if ($clean.Length -gt 48) { $clean = $clean.Substring(0, 48).TrimEnd('_') }
    return ('dsl_{0:D2}_{1}' -f $Index, $clean)
}

function Invoke-QuadComposite {
    param(
        [array]$Items,
        [string]$ResultTsvPath,
        [string]$RawOutDir,
        [string]$QuadOutDir,
        [string]$OutRoot
    )

    $tsvMap = @{}
    if (Test-Path -LiteralPath $ResultTsvPath) {
        $rows = Import-Csv -LiteralPath $ResultTsvPath -Delimiter "`t" -Encoding UTF8
        foreach ($r in $rows) {
            if ($null -ne $r.Index -and $r.Index -ne '') {
                $tsvMap[[int]$r.Index] = $r
            }
        }
    }

    # 编译四视图裁剪与合成辅助类（纯 System.Drawing，零外部依赖）
    if (-not ('DslQuadCompositor' -as [type])) {
        Add-Type -AssemblyName System.Drawing
        $csCode = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class DslQuadCompositor
{
    public static int ComposeQuad(
        string topPath,
        string isoPath,
        string frontPath,
        string rightPath,
        string outPath,
        string titleLine,
        string metaLine,
        bool isPass)
    {
        const int totalW = 1600;
        const int totalH = 1200;
        const int headerH = 74;
        const int pad = 12;
        const int gap = 10;
        const int labelH = 26;
        int cellW = (totalW - pad * 2 - gap) / 2;
        int cellH = (totalH - headerH - pad * 2 - gap) / 2;

        Color accent = Color.FromArgb(47, 111, 159);
        Color danger = Color.FromArgb(180, 59, 50);
        Color border = Color.FromArgb(226, 232, 240);
        Color subtle = Color.FromArgb(248, 250, 252);
        Color textMain = Color.FromArgb(30, 41, 59);
        Color textSub = Color.FromArgb(71, 85, 105);

        int blankCount = 0;

        using (var canvas = new Bitmap(totalW, totalH, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(canvas))
        using (var fontTitle = new Font("Microsoft YaHei", 14f, FontStyle.Bold))
        using (var fontMeta = new Font("Microsoft YaHei", 9.5f, FontStyle.Regular))
        using (var fontLabel = new Font("Microsoft YaHei", 9.5f, FontStyle.Bold))
        using (var fontMissing = new Font("Microsoft YaHei", 11f, FontStyle.Regular))
        using (var penBorder = new Pen(border, 1f))
        using (var brushHeader = new SolidBrush(subtle))
        using (var brushMain = new SolidBrush(textMain))
        using (var brushSub = new SolidBrush(textSub))
        using (var brushBadge = new SolidBrush(isPass ? accent : danger))
        {
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // 顶部标题栏
            g.FillRectangle(brushHeader, 0, 0, totalW, headerH);
            g.DrawLine(penBorder, 0, headerH - 1, totalW, headerH - 1);
            var titleRect = new RectangleF(16, 10, totalW - 140, 30);
            var metaRect = new RectangleF(16, 42, totalW - 140, 24);
            var sfEllipsis = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            g.DrawString(titleLine ?? string.Empty, fontTitle, brushMain, titleRect, sfEllipsis);
            g.DrawString(metaLine ?? string.Empty, fontMeta, brushSub, metaRect, sfEllipsis);

            // 状态徽章
            var badgeRect = new Rectangle(totalW - 110, 20, 92, 32);
            g.FillRectangle(brushBadge, badgeRect);
            var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(isPass ? "PASS" : "FAIL", fontTitle, Brushes.White, badgeRect, sfCenter);

            string[] paths = { topPath, isoPath, frontPath, rightPath };
            string[] labels = { "俯视 Top (XY)", "等轴测 Iso (3D)", "前视 Front (XZ)", "右视 Right (YZ)" };

            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                int x = pad + col * (cellW + gap);
                int y = headerH + pad + row * (cellH + gap);

                g.DrawRectangle(penBorder, x, y, cellW, cellH);
                g.FillRectangle(brushHeader, x + 1, y + 1, cellW - 2, labelH);
                g.DrawLine(penBorder, x, y + labelH, x + cellW, y + labelH);
                g.DrawString(labels[i], fontLabel, brushMain, new RectangleF(x + 10, y + 1, cellW - 20, labelH),
                    new StringFormat { LineAlignment = StringAlignment.Center });

                Rectangle imgArea = new Rectangle(x + 6, y + labelH + 4, cellW - 12, cellH - labelH - 8);
                bool hasContent = DrawCroppedView(g, paths[i], imgArea);
                if (!hasContent)
                {
                    blankCount++;
                    string msg = File.Exists(paths[i] ?? string.Empty) ? "空白视图（未检测到模型像素）" : "缺失截图";
                    g.DrawString(msg, fontMissing, brushSub, imgArea, sfCenter);
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            canvas.Save(outPath, ImageFormat.Png);
        }

        return blankCount;
    }

    private static bool DrawCroppedView(Graphics g, string pngPath, Rectangle targetArea)
    {
        if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath)) return false;
        byte[] bytes;
        try { bytes = File.ReadAllBytes(pngPath); } catch { return false; }
        if (bytes.Length == 0) return false;

        using (var ms = new MemoryStream(bytes))
        using (var raw = (Bitmap)Image.FromStream(ms))
        using (var src = raw.PixelFormat == PixelFormat.Format32bppArgb
            ? (Bitmap)raw.Clone()
            : raw.Clone(new Rectangle(0, 0, raw.Width, raw.Height), PixelFormat.Format32bppArgb))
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
                    byte b = buf[idx], gr = buf[idx + 1], r = buf[idx + 2];
                    bool isCornerBtn = x > w - 80 && y < 34;
                    bool isDarkBg = Math.Abs(r - darkBgR) <= 18 && Math.Abs(gr - darkBgG) <= 18 && Math.Abs(b - darkBgB) <= 18;
                    bool isLightBg = Math.Abs(r - lightBgR) <= 10 && Math.Abs(gr - lightBgG) <= 10 && Math.Abs(b - lightBgB) <= 10;
                    bool isPureWhite = r >= 252 && gr >= 252 && b >= 252;
                    if (isDarkBg || isLightBg || isPureWhite || isCornerBtn)
                    {
                        buf[idx] = 255; buf[idx + 1] = 255; buf[idx + 2] = 255; buf[idx + 3] = 255;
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

            if (maxX <= minX || maxY <= minY) return false;

            int bw = maxX - minX + 1;
            int bh = maxY - minY + 1;
            int margin = Math.Max(8, (int)(Math.Max(bw, bh) * 0.08));
            int cx0 = Math.Max(0, minX - margin);
            int cy0 = Math.Max(0, minY - margin);
            int cx1 = Math.Min(w - 1, maxX + margin);
            int cy1 = Math.Min(h - 1, maxY + margin);
            int cw = cx1 - cx0 + 1;
            int ch = cy1 - cy0 + 1;

            double scale = Math.Min((double)targetArea.Width / cw, (double)targetArea.Height / ch);
            int dw = Math.Max(1, (int)(cw * scale));
            int dh = Math.Max(1, (int)(ch * scale));
            int dx = targetArea.X + (targetArea.Width - dw) / 2;
            int dy = targetArea.Y + (targetArea.Height - dh) / 2;

            g.DrawImage(src, new Rectangle(dx, dy, dw, dh), new Rectangle(cx0, cy0, cw, ch), GraphicsUnit.Pixel);
            return true;
        }
    }

    public static void ComposeOverviewSheet(string[] quadPaths, string outPath, string sheetTitle)
    {
        const int cols = 2;
        const int rows = 3;
        const int thumbW = 900;
        const int thumbH = 675;
        const int headerH = 52;
        const int pad = 16;
        const int gap = 14;
        int totalW = pad * 2 + cols * thumbW + (cols - 1) * gap;
        int totalH = headerH + pad * 2 + rows * thumbH + (rows - 1) * gap;

        using (var canvas = new Bitmap(totalW, totalH, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(canvas))
        using (var font = new Font("Microsoft YaHei", 16f, FontStyle.Bold))
        using (var pen = new Pen(Color.FromArgb(226, 232, 240), 1f))
        {
            g.Clear(Color.FromArgb(248, 250, 252));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawString(sheetTitle ?? string.Empty, font, new SolidBrush(Color.FromArgb(30, 41, 59)), new PointF(pad, 14));

            for (int i = 0; i < quadPaths.Length && i < cols * rows; i++)
            {
                string qp = quadPaths[i];
                if (!File.Exists(qp)) continue;
                int c = i % cols;
                int r = i / cols;
                int x = pad + c * (thumbW + gap);
                int y = headerH + pad + r * (thumbH + gap);
                using (var img = Image.FromFile(qp))
                {
                    g.DrawImage(img, new Rectangle(x, y, thumbW, thumbH));
                    g.DrawRectangle(pen, x, y, thumbW, thumbH);
                }
            }

            canvas.Save(outPath, ImageFormat.Png);
        }
    }
}
'@
        $refs = [System.Collections.Generic.List[string]]::new()
        foreach ($seed in @(
            [System.Drawing.Bitmap].Assembly,
            [System.Drawing.Color].Assembly,
            [System.Drawing.Rectangle].Assembly,
            [System.Runtime.InteropServices.Marshal].Assembly
        )) {
            if ($seed -and -not [string]::IsNullOrWhiteSpace($seed.Location)) { $refs.Add($seed.Location) }
            foreach ($rn in $seed.GetReferencedAssemblies()) {
                try {
                    $ra = [System.Reflection.Assembly]::Load($rn)
                    if ($ra -and -not [string]::IsNullOrWhiteSpace($ra.Location) -and
                        $rn.Name -match '^(System\.Drawing|System\.Private\.Windows|System\.Runtime|System\.ComponentModel)') {
                        $refs.Add($ra.Location)
                    }
                } catch {}
            }
        }
        $uniqueRefs = @($refs | Select-Object -Unique)
        Add-Type -TypeDefinition $csCode -ReferencedAssemblies $uniqueRefs
    }

    $reportEntries = New-Object System.Collections.Generic.List[object]
    $quadPathsAll = New-Object System.Collections.Generic.List[string]
    $totalBlankViews = 0
    $gatePassed = 0
    $execPassed = 0
    $quadGenerated = 0

    foreach ($item in $Items) {
        $topPng = Join-Path $RawOutDir "$($item.Slug)_top.png"
        $isoPng = Join-Path $RawOutDir "$($item.Slug)_iso.png"
        $frontPng = Join-Path $RawOutDir "$($item.Slug)_front.png"
        $rightPng = Join-Path $RawOutDir "$($item.Slug)_right.png"
        $quadPng = Join-Path $QuadOutDir "$($item.Slug)_quad.png"

        $rec = $tsvMap[$item.Index]
        $gateOk = ($null -ne $rec -and $rec.GateOk -eq '1')
        $execOk = ($null -ne $rec -and $rec.ExecOk -eq '1')
        if ($gateOk) { $gatePassed++ }
        if ($execOk) { $execPassed++ }

        $titleLine = "[$($item.Index + 1)/$($Items.Count)] $($item.Category) / $($item.DisplayName)  ($($item.FileName))"
        if ($null -ne $rec) {
            $metaLine = "轴网 $($rec.Grids)  构件 $($rec.Structures)  节点 $($rec.Connections)  图元 $($rec.Entities)  |  包络 $($rec.SizeX) × $($rec.SizeY) × $($rec.SizeZ) mm"
            if (-not [string]::IsNullOrWhiteSpace($rec.Error)) {
                $metaLine += "  |  错误: $($rec.Error)"
            }
        }
        else {
            $metaLine = '未获取到 CAD 执行记录（请检查日志或插件版本）'
        }

        $isPass = ($gateOk -and $execOk)
        $blanks = [DslQuadCompositor]::ComposeQuad($topPng, $isoPng, $frontPng, $rightPng, $quadPng, $titleLine, $metaLine, $isPass)
        $totalBlankViews += $blanks
        if (Test-Path -LiteralPath $quadPng) {
            $quadGenerated++
            $quadPathsAll.Add($quadPng)
        }

        $reportEntries.Add([ordered]@{
            index          = $item.Index
            category       = $item.Category
            displayName    = $item.DisplayName
            fileName       = $item.FileName
            filePath       = $item.FilePath
            gateOk         = $gateOk
            execOk         = $execOk
            grids          = if ($rec) { [int]$rec.Grids } else { 0 }
            structures     = if ($rec) { [int]$rec.Structures } else { 0 }
            connections    = if ($rec) { [int]$rec.Connections } else { 0 }
            entities       = if ($rec) { [int]$rec.Entities } else { 0 }
            sizeMm         = if ($rec) { @([double]$rec.SizeX, [double]$rec.SizeY, [double]$rec.SizeZ) } else { @(0, 0, 0) }
            blankViewCount = $blanks
            error          = if ($rec) { [string]$rec.Error } else { 'missing tsv row' }
            quadImage      = $quadPng
            rawImages      = [ordered]@{
                top   = $topPng
                iso   = $isoPng
                front = $frontPng
                right = $rightPng
            }
        })
    }

    # 生成 2x3 总览图册（每张 6 个 DSL 四视图），便于快速巡检
    $oldSheets = Get-ChildItem -LiteralPath $OutRoot -Filter 'overview_*.png' -ErrorAction SilentlyContinue
    if ($oldSheets) { $oldSheets | Remove-Item -Force }
    $sheetSize = 6
    for ($s = 0; $s -lt $quadPathsAll.Count; $s += $sheetSize) {
        $end = [Math]::Min($s + $sheetSize - 1, $quadPathsAll.Count - 1)
        $pageNo = [int]($s / $sheetSize) + 1
        $sheetPath = Join-Path $OutRoot ('overview_{0:D2}.png' -f $pageNo)
        [string[]]$slice = @($quadPathsAll[$s..$end])
        [DslQuadCompositor]::ComposeOverviewSheet($slice, $sheetPath, "DSL 四视图总览 第 $pageNo 页（$($s + 1)-$($end + 1) / $($quadPathsAll.Count)）")
    }

    $summary = [ordered]@{
        generatedAtUtc  = (Get-Date).ToUniversalTime().ToString('o')
        dslDir          = $DslDir
        total           = $Items.Count
        gatePassed      = $gatePassed
        execPassed      = $execPassed
        quadGenerated   = $quadGenerated
        blankViewCount  = $totalBlankViews
        entries         = $reportEntries
    }
    $reportPath = Join-Path $OutRoot 'report.json'
    [System.IO.File]::WriteAllText($reportPath, ($summary | ConvertTo-Json -Depth 6), [System.Text.UTF8Encoding]::new($false))

    Write-Host "[完成] 四视图合成完成：$quadGenerated / $($Items.Count) 份 | Gate 通过 $gatePassed | CAD 执行成功 $execPassed | 空白视图 $totalBlankViews" -ForegroundColor Green
    Write-Host "  报告路径: $reportPath" -ForegroundColor Cyan
    Write-Host "  四视图目录: $QuadOutDir" -ForegroundColor Cyan
}

# 1. 扫描并解析待测 DSL 列表
$dslFiles = Get-ChildItem -LiteralPath $DslDir -Recurse -Filter '*.dsl.json' -File |
    Where-Object {
        $_.Name -ne 'index.json' -and
        -not $_.Name.EndsWith('.parameters.json', [System.StringComparison]::OrdinalIgnoreCase) -and
        -not $_.Name.EndsWith('.schema.json', [System.StringComparison]::OrdinalIgnoreCase)
    } |
    Sort-Object FullName

if ($Filter -and $Filter -ne '*') {
    $dslFiles = @($dslFiles | Where-Object {
        $_.Name -like $Filter -or $_.FullName.Replace($DslDir, '') -like $Filter
    })
}

if ($dslFiles.Count -eq 0) {
    throw "在 $DslDir 中未匹配到符合 Filter='$Filter' 的 DSL 文件。"
}

$items = New-Object System.Collections.Generic.List[object]
for ($i = 0; $i -lt $dslFiles.Count; $i++) {
    $f = $dslFiles[$i]
    $rel = $f.FullName.Substring($DslDir.Length).TrimStart('\', '/')
    $folder = Split-Path -Parent $rel
    $category = if ($folder) { ($folder -replace '^\d+_', '') } else { '未分类' }
    $displayName = $f.BaseName -replace '\.dsl$', ''
    try {
        $doc = Get-Content -LiteralPath $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($doc.metadata) {
            if ($doc.metadata.category) { $category = [string]$doc.metadata.category }
            if ($doc.metadata.displayName) { $displayName = [string]$doc.metadata.displayName }
            elseif ($doc.metadata.projectName) { $displayName = [string]$doc.metadata.projectName }
        }
    }
    catch {
        Write-Warning "解析元数据失败，将仍纳入 CAD 实测记录：$($f.Name)"
    }

    $items.Add([PSCustomObject]@{
        Index       = $i
        FilePath    = $f.FullName
        FileName    = $f.Name
        Category    = $category
        DisplayName = $displayName
        Slug        = New-AsciiSlug -Index $i -BaseName $f.BaseName
    })
}

Write-Host "[1/4] 发现待测 DSL 文件: $($items.Count) 份（Filter='$Filter'）" -ForegroundColor Cyan
$resultTsv = Join-Path $OutputDir 'dsl_verify_results.tsv'

if ($CompositeOnly) {
    Invoke-QuadComposite -Items $items -ResultTsvPath $resultTsv -RawOutDir $rawDir -QuadOutDir $quadDir -OutRoot $OutputDir
    exit 0
}

# 2. 定位 CAD 与插件产物
$cadRoot = Resolve-CadDir -Kind $Cad -Hint $CadDir
$cadExe = if ($Cad -eq 'Zwcad') { Join-Path $cadRoot 'ZWCAD.exe' } else { Join-Path $cadRoot 'acad.exe' }
$builtDll = if ($Cad -eq 'Zwcad') {
    Join-Path $repoRoot 'SteelStructureSuite\bin\x64\Release_ZWCAD\SteelStructureSuite.dll'
}
else {
    Join-Path $repoRoot 'SteelStructureSuite\bin\x64\Release_R25\SteelStructureSuite.dll'
}

if (-not $SkipBuild) {
    Write-Host "[2/4] 编译插件 ($Cad)..." -ForegroundColor Cyan
    $msbuild = Resolve-MSBuild
    $proj = Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj'
    if ($Cad -eq 'Zwcad') {
        & $msbuild $proj /restore /t:Build /p:Configuration=Release /p:Platform=x64 "/p:ZwCADDir=$cadRoot" /p:OutputPath=bin\x64\Release_ZWCAD /v:minimal /nologo
    }
    else {
        $isNet8 = Test-Path -LiteralPath (Join-Path $cadRoot 'acdbmgd.runtimeconfig.json')
        $tfm = if ($isNet8) { 'net8.0-windows' } else { 'net48' }
        $outRel = if ($isNet8) { 'bin\x64\Release_R25' } else { 'bin\x64\Release_R24' }
        $builtDll = Join-Path $repoRoot "SteelStructureSuite\$outRel\SteelStructureSuite.dll"
        & $msbuild $proj /restore /t:Build /p:Configuration=Release /p:Platform=x64 "/p:AutoCADDir=$cadRoot" "/p:TargetFramework=$tfm" "/p:OutputPath=$outRel" /v:minimal /nologo
    }
    if ($LASTEXITCODE -ne 0) { throw "插件编译失败（$Cad）。" }
}
else {
    Write-Host '[2/4] 跳过编译（-SkipBuild）。' -ForegroundColor DarkGray
}

# 检查 CAD 目录已安装插件是否与最新编译产物一致（防止加载旧 DLL 缺少 SS_DSL_VERIFY_STEP）
if ($Cad -eq 'Zwcad') {
    $installedDll = Join-Path $cadRoot 'SteelStructureSuite.dll'
    if ($InstallPlugin) {
        Write-Host '正在将最新编译产物安装到 ZWCAD...' -ForegroundColor Cyan
        & pwsh (Join-Path $repoRoot 'tools\Publish-Zwcad.ps1') -Install -SkipBuild -ZwCADDir $cadRoot
        if ($LASTEXITCODE -ne 0) { throw '安装 ZWCAD 插件失败（请确认以管理员身份运行）。' }
    }
    elseif (-not (Test-Path -LiteralPath $installedDll)) {
        if (-not $AllowOutdatedPlugin) {
            throw "未检测到 $installedDll。请先以管理员运行：pwsh tools\Publish-Zwcad.ps1 -Install -ZwCADDir `"$cadRoot`"（或加 -InstallPlugin）。"
        }
    }
    elseif (Test-Path -LiteralPath $builtDll) {
        $hInstalled = (Get-FileHash -LiteralPath $installedDll -Algorithm SHA256).Hash
        $hBuilt = (Get-FileHash -LiteralPath $builtDll -Algorithm SHA256).Hash
        if ($hInstalled -ne $hBuilt) {
            $tInst = (Get-Item -LiteralPath $installedDll).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
            $tBuilt = (Get-Item -LiteralPath $builtDll).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')
            if (-not $AllowOutdatedPlugin) {
                throw "ZWCAD 已安装的插件版本较旧（安装=$tInst，本地编译=$tBuilt）。请先以管理员权限运行：pwsh tools\Publish-Zwcad.ps1 -Install -SkipBuild，再重试本脚本（或加 -InstallPlugin / -AllowOutdatedPlugin）。"
            }
            Write-Warning "继续使用已安装旧版插件（安装=$tInst，本地编译=$tBuilt）。"
        }
    }
}

# 3. 写入队列文件与纯 ASCII CAD 脚本（避免中文路径在 .scr 中乱码）
Write-Host "[3/4] 生成 CAD 自动化脚本并启动 $Cad ($cadExe)..." -ForegroundColor Cyan
$listPath = Join-Path $OutputDir 'dsl_verify_list.txt'
$indexPath = Join-Path $OutputDir 'dsl_verify_index.txt'
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[System.IO.File]::WriteAllLines($listPath, [string[]]@($items | ForEach-Object { $_.FilePath }), $utf8NoBom)
[System.IO.File]::WriteAllText($indexPath, '0', $utf8NoBom)
if (Test-Path -LiteralPath $resultTsv) { Remove-Item -LiteralPath $resultTsv -Force }
Get-ChildItem -LiteralPath $rawDir -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem -LiteralPath $quadDir -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force

$vsCmd = if ($ViewStyle -eq '2DWireframe') { '_2' } else { "_$ViewStyle" }
$scrLines = New-Object System.Collections.Generic.List[string]
$scrLines.Add('_FILEDIA 0')
$scrLines.Add('_CMDDIA 0')
$scrLines.Add('_SECURELOAD 0')
$scrLines.Add('_PERSPECTIVE 0')
$scrLines.Add('_LOGFILEON')
# AutoCAD 下 Bundle 自动加载在 /b 批处理会话中不一定触发，显式 NETLOAD 保证插件命令可用。
# AutoCAD 由 ApplicationPlugins bundle 自动加载；显式 NETLOAD 在已加载时抛同名冲突异常，故不再发送。
$scrLines.Add('SS_GALLERY_LIGHT_BG')
$scrLines.Add("_VSCURRENT $vsCmd")

$views = @(
    @{ Suffix = 'top';   ViewCmd = '_TOP';   Zoom = '0.80x' },
    @{ Suffix = 'iso';   ViewCmd = '_SEISO'; Zoom = '0.80x' },
    @{ Suffix = 'front'; ViewCmd = '_FRONT'; Zoom = '0.80x' },
    @{ Suffix = 'right'; ViewCmd = '_RIGHT'; Zoom = '0.80x' }
)

foreach ($item in $items) {
    $scrLines.Add('SS_DSL_VERIFY_STEP')
    foreach ($v in $views) {
        $pngPath = Join-Path $rawDir "$($item.Slug)_$($v.Suffix).png"
        # 使用 AutoCAD 原生 _-VIEW 预设视角 + _REDRAWALL + 短延时，确保每次 PNGOUT 前视口已完整切换并重绘
        $scrLines.Add('_-VIEW')
        $scrLines.Add($v.ViewCmd)
        $scrLines.Add('_.ZOOM')
        $scrLines.Add('_E')
        $scrLines.Add('_.ZOOM')
        $scrLines.Add($v.Zoom)
        $scrLines.Add('_REGENALL')
        $scrLines.Add('_DELAY')
        $scrLines.Add('400')
        $scrLines.Add("_PNGOUT `"$pngPath`"")
        $scrLines.Add('')
    }
}

$scrLines.Add('SS_GALLERY_RESTORE_BG')
$scrLines.Add('_LOGFILEOFF')
$scrLines.Add('_QUIT')
$scrLines.Add('_N')
$scrLines.Add('')

$scrPath = Join-Path $OutputDir 'verify_dsl_library.scr'
Set-Content -LiteralPath $scrPath -Value ($scrLines -join "`r`n") -Encoding ASCII

$env:SS_DSL_VERIFY_OUT = $OutputDir
$runStart = Get-Date
$sentinel = Join-Path $rawDir "$($items[$items.Count - 1].Slug)_right.png"
$argsList = @('/nologo', '/b', "`"$scrPath`"")
$proc = Start-Process -FilePath $cadExe -ArgumentList $argsList -PassThru

$deadline = $runStart.AddSeconds($TimeoutSeconds)
$done = $false
while ((Get-Date) -lt $deadline) {
    if ($proc.HasExited) { $done = $true; break }
    if ((Test-Path -LiteralPath $sentinel) -and
        (Get-Item -LiteralPath $sentinel).Length -gt 0 -and
        (Get-Item -LiteralPath $sentinel).LastWriteTime -gt $runStart) {
        Start-Sleep -Seconds 3
        $done = $true
        break
    }
    Start-Sleep -Seconds 3
}

if (-not $proc.HasExited) {
    if ($done) {
        Write-Host '出图已完成，正在优雅关闭 CAD...' -ForegroundColor DarkGray
        $proc.CloseMainWindow() | Out-Null
        if (-not $proc.WaitForExit(15000)) { $proc.Kill() }
    }
    else {
        Write-Warning "CAD 超过 ${TimeoutSeconds}s 未完成全部四视图输出，已结束进程。"
        $proc.Kill()
    }
}

# 4. 裁剪并合成 2x2 四视图与总览图册
Write-Host '[4/4] 合成 2x2 四视图 PNG 与 report.json...' -ForegroundColor Cyan
Invoke-QuadComposite -Items $items -ResultTsvPath $resultTsv -RawOutDir $rawDir -QuadOutDir $quadDir -OutRoot $OutputDir

# 5. 真实表面连通性硬门禁 (Manifold solid.min_gap)
if (-not $SkipConnectivityGate) {
    $connScript = Join-Path $repoRoot 'tools\scan_dsl_connectivity.py'
    if (Test-Path -LiteralPath $connScript) {
        Write-Host '[5/5] 执行真实表面连通性硬门禁 (Manifold solid.min_gap)...' -ForegroundColor Cyan
        $connJson = Join-Path $OutputDir 'connectivity.json'
        $connList = Join-Path $OutputDir 'connectivity_files.txt'
        [System.IO.File]::WriteAllLines($connList, [string[]]@($items | ForEach-Object { $_.FilePath }), [System.Text.UTF8Encoding]::new($false))
        & python $connScript --threshold $ConnectivityThresholdMm --json $connJson --files-from $connList
        if ($LASTEXITCODE -ne 0) {
            throw "真实表面连通性门禁未通过（exit=$LASTEXITCODE），详见：$connJson"
        }
    }
}
