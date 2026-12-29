# ============================================================================================
#  SteelStructureSuite - Autodesk App Store Bundle 构建脚本 (PowerShell 7 / pwsh)
#
#  特性：
#    - 使用 /p:AppStoreBuild=true 宏隔离（APPSTORE_BUILD），不影响默认 GitHub / ZWCAD 构建
#    - 自动从 SteelStructureSuite.csproj 读取版本号，消除多处硬编码
#    - 自动扫描源码 Commands/*.cs 全量 [CommandMethod]，生成按需加载的商店版 PackageContents.xml
#      (SeriesMin="R23.0", SeriesMax="R25.1", LoadOnAutoCADStartup="True", LoadOnCommandInvocation="True")
#    - 排除 .pdb 与 alipay_qr.png，随包附带 LICENSE_STORE.txt 与英文 HelpFile
#    - 输出 dist\SteelStructureSuite-AppStore-v<Version>.zip 并校验 150 MB 限制与 SHA-256
# ============================================================================================
[CmdletBinding()]
param(
    [string]$Version = '',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root 'SteelStructureSuite\SteelStructureSuite.csproj'
$solution = Join-Path $root 'SteelStructureSuite.sln'

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$projXml = Get-Content $csproj -Raw -Encoding UTF8
    $Version = ($projXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
}
if ([string]::IsNullOrWhiteSpace($Version)) { throw '无法从 SteelStructureSuite.csproj 读取版本号。' }

$msbuild = 'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe'
if (-not (Test-Path $msbuild)) {
    $msbuild = (Get-ChildItem 'C:\Program Files\Microsoft Visual Studio' -Recurse -Filter MSBuild.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match 'MSBuild\\Current\\Bin' } | Select-Object -First 1).FullName
}
if (-not $msbuild -or -not (Test-Path $msbuild)) { throw '找不到 MSBuild.exe。' }

# 1. 提取全部 [CommandMethod] 命令名（含 const 引用解析）
function Get-AllCommandNames {
    $commandsDir = Join-Path $root 'SteelStructureSuite\Commands'
    $constSources = @(Get-ChildItem $commandsDir -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
    $dslCtx = Join-Path $root 'SteelStructureSuite\Services\Dsl\DslExecutionContext.cs'
    if (Test-Path $dslCtx) { $constSources += $dslCtx }

    $constMap = @{}
    $classRe = [regex]'\bclass\s+(\w+)'
    $constRe = [regex]'\bconst\s+string\s+(\w+)\s*=\s*"([^"]+)"\s*;'
    foreach ($src in $constSources) {
        $curClass = ''
        foreach ($line in [System.IO.File]::ReadAllLines($src, [System.Text.Encoding]::UTF8)) {
            $cm = $classRe.Match($line)
            if ($cm.Success) { $curClass = $cm.Groups[1].Value }
            $m = $constRe.Match($line)
            if ($m.Success) {
                $k = $m.Groups[1].Value
                $v = $m.Groups[2].Value
                $constMap[$k] = $v
                if ($curClass) { $constMap["$curClass.$k"] = $v }
            }
        }
    }

    $attrRe = [regex]'\[CommandMethod\(\s*(?:"([A-Z0-9_]+)"|([A-Za-z_][A-Za-z0-9_.]*))'
    $set = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($f in (Get-ChildItem $commandsDir -Filter '*.cs' -File)) {
        $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
        foreach ($m in $attrRe.Matches($text)) {
            if ($m.Groups[1].Success) {
                [void]$set.Add($m.Groups[1].Value)
            } elseif ($m.Groups[2].Success) {
                $ident = $m.Groups[2].Value
                if (-not $constMap.ContainsKey($ident)) { throw "无法解析命令常量: $ident ($($f.Name))" }
                [void]$set.Add($constMap[$ident])
            }
        }
    }
    return @($set | Sort-Object)
}

$allCommands = Get-AllCommandNames
Write-Host "已扫描到 $($allCommands.Count) 个唯一 [CommandMethod] 命令。" -ForegroundColor Cyan

# 2. 编译商店版目标 (R23 / R24 / R25)
$targets = @(
    @{ Key = 'R23'; SubDir = '2019'; SeriesMin = 'R23.0'; SeriesMax = 'R23.1'; Desc = 'AutoCAD x64 (2019-2020)'; AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2019'; TargetFramework = 'net48' },
    @{ Key = 'R24'; SubDir = '2021'; SeriesMin = 'R24.0'; SeriesMax = 'R24.3'; Desc = 'AutoCAD x64 (2021-2024)'; AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2021'; TargetFramework = 'net48' },
    @{ Key = 'R25'; SubDir = '2025'; SeriesMin = 'R25.0'; SeriesMax = 'R25.1'; Desc = 'AutoCAD x64 (2025-2026)'; AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2026'; TargetFramework = 'net8.0-windows' }
)

$stagingRoot = Join-Path $root 'dist\_appstore_staging'
$bundleDir = Join-Path $stagingRoot 'SteelStructureSuite.bundle'
$contents = Join-Path $bundleDir 'Contents'
if (Test-Path -LiteralPath $stagingRoot) { Remove-Item -LiteralPath $stagingRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $contents | Out-Null

$componentsXml = New-Object System.Text.StringBuilder
foreach ($t in $targets) {
    $acadDir = $t.AutoCADDir
    if (-not (Test-Path (Join-Path $acadDir 'AcDbMgd.dll'))) {
        throw "未找到 $($t.Key) 宿主目录: $acadDir"
    }
    $outDir = Join-Path $root ("SteelStructureSuite\bin\x64\Store_" + $t.Key)
    if (-not $SkipBuild) {
        Write-Host "编译商店版 $($t.Key) ($($t.TargetFramework)) -> $outDir" -ForegroundColor Cyan
        & $msbuild $solution /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 /p:AppStoreBuild=true "/p:AutoCADDir=$acadDir" "/p:TargetFramework=$($t.TargetFramework)" "/p:OutputPath=$outDir" /v:minimal /nologo
        if ($LASTEXITCODE -ne 0) { throw "商店版编译失败: $($t.Key)" }
    }

    $dst = Join-Path $contents $t.SubDir
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $outDir 'SteelStructureSuite.dll') $dst -Force
    if (Test-Path (Join-Path $outDir 'SteelStructureSuite.deps.json')) {
        Copy-Item (Join-Path $outDir 'SteelStructureSuite.deps.json') $dst -Force
    }
    # 明确排除 .pdb 与 alipay_qr.png（不复制 Resources 目录中的收款二维码）

    [void]$componentsXml.AppendLine("  <Components Description=""$($t.Desc)"">")
    [void]$componentsXml.AppendLine("    <RuntimeRequirements OS=""Win64"" Platform=""AutoCAD*"" SeriesMin=""$($t.SeriesMin)"" SeriesMax=""$($t.SeriesMax)"" />")
    [void]$componentsXml.AppendLine("    <ComponentEntry")
    [void]$componentsXml.AppendLine("        AppName=""SteelStructureSuite""")
    [void]$componentsXml.AppendLine("        Version=""$Version""")
    [void]$componentsXml.AppendLine("        ModuleName=""./Contents/$($t.SubDir)/SteelStructureSuite.dll""")
    [void]$componentsXml.AppendLine("        AppDescription=""Parametric Steel Structure Modeling and Detailing Suite ($($t.Desc))""")
    [void]$componentsXml.AppendLine("        LoadOnAutoCADStartup=""True""")
    [void]$componentsXml.AppendLine("        LoadOnCommandInvocation=""True"">")
    [void]$componentsXml.AppendLine("      <Commands GroupName=""STEELSTRUCTURESUITE_CMDS"">")
    foreach ($cmd in $allCommands) {
        [void]$componentsXml.AppendLine("        <Command Global=""$cmd"" Local=""$cmd"" />")
    }
    [void]$componentsXml.AppendLine("      </Commands>")
    [void]$componentsXml.AppendLine("    </ComponentEntry>")
    [void]$componentsXml.AppendLine("  </Components>")
}

# 3. 写入商店版 PackageContents.xml
$manifest = @"
<?xml version="1.0" encoding="utf-8"?>
<ApplicationPackage
    SchemaVersion="1.0"
    AutodeskProduct="AutoCAD"
    ProductType="Application"
    Name="SteelStructureSuite"
    Description="Free parametric steel structure 3D modeling, connection detailing, material takeoff, and fabrication drawing suite for AutoCAD (2019-2026 x64)."
    AppVersion="$Version"
    FriendlyVersion="$Version"
    ProductCode="{07A15AD4-44A2-4BF5-8F62-41DDF8E03F13}"
    UpgradeCode="{B7585238-DAB8-4F59-8C22-14F4ED107BE6}"
    Author="Liaoyuan Zhang"
    HelpFile="./Contents/Help/UserManual-AppStore.html">

  <CompanyDetails Name="Liaoyuan Zhang" Url="https://github.com/zly258/SteelStructureSuite" Email="zhangly1403@qq.com" Phone=" " />
  <RuntimeRequirements OS="Win64" Platform="AutoCAD*" SeriesMin="R23.0" SeriesMax="R25.1" />

$($componentsXml.ToString().TrimEnd())
</ApplicationPackage>
"@
[System.IO.File]::WriteAllText((Join-Path $bundleDir 'PackageContents.xml'), $manifest, [System.Text.UTF8Encoding]::new($false))

# 4. 复制数据、预览图、DSL 案例库、商店协议与英文 HelpFile
$dataDir = Join-Path $contents 'Data'
$helpDir = Join-Path $contents 'Help'
New-Item -ItemType Directory -Force -Path $dataDir, $helpDir | Out-Null
Copy-Item (Join-Path $root 'SteelStructureSuite\Data\DefaultSectionCatalog.csv') $dataDir -Force
$boltCsv = Join-Path $root 'SteelStructureSuite\Data\DefaultBoltCatalog.csv'
if (Test-Path $boltCsv) { Copy-Item $boltCsv $dataDir -Force }

Copy-Item (Join-Path $root 'docs\UserManual-AppStore.html') $helpDir -Force
Copy-Item (Join-Path $root 'installer\LICENSE_STORE.txt') (Join-Path $helpDir 'LICENSE_STORE.txt') -Force
Copy-Item (Join-Path $root 'installer\LICENSE_STORE.txt') (Join-Path $bundleDir 'LICENSE_STORE.txt') -Force

$connImg = Join-Path $contents 'images\connections'
$compImg = Join-Path $contents 'images\components'
New-Item -ItemType Directory -Force -Path $connImg, $compImg | Out-Null
Copy-Item (Join-Path $root 'docs\images\connections\*.png') $connImg -Force
Copy-Item (Join-Path $root 'docs\images\components\*.png') $compImg -Force

$dslDst = Join-Path $contents 'Library\Dsl'
New-Item -ItemType Directory -Force -Path $dslDst | Out-Null
Copy-Item (Join-Path $root 'dsl\*') $dslDst -Recurse -Force

# 5. 合规自检：禁止存在 .pdb、alipay_qr.png 或 GPL LICENSE
$forbidden = @(Get-ChildItem $bundleDir -Recurse -File | Where-Object {
    $_.Extension -eq '.pdb' -or $_.Name -ieq 'alipay_qr.png' -or $_.Name -ieq 'LICENSE' -or $_.Name -ieq 'LICENSE.txt'
})
if ($forbidden.Count -gt 0) {
    throw ("商店包内检测到禁止文件: " + (($forbidden | Select-Object -ExpandProperty FullName) -join '; '))
}

# 6. 打包 zip 并校验体积与 SHA-256
$zipPath = Join-Path $root "dist\SteelStructureSuite-AppStore-v$Version.zip"
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Compress-Archive -Path $bundleDir -DestinationPath $zipPath -Force
Remove-Item -LiteralPath $stagingRoot -Recurse -Force

$sizeMB = [math]::Round((Get-Item $zipPath).Length / 1MB, 2)
$sha = (Get-FileHash $zipPath -Algorithm SHA256).Hash
Write-Host "已生成商店版 Bundle: $zipPath ($sizeMB MB)" -ForegroundColor Green
Write-Host "SHA-256: $sha" -ForegroundColor Green
if ($sizeMB -gt 150) { throw "商店包体积超过 150 MB 限制: $sizeMB MB" }
