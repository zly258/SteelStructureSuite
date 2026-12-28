# ============================================================================================
#  SteelStructureSuite ZWCAD 版发布脚本（PowerShell 7 / pwsh）
#
#  宿主：ZWCAD 2026（.NET Framework 4.8 托管程序集）
#    ZwDatabaseMgd / ZwManaged / ZdWindows 来自 ZWCAD 安装目录
#
#  自动加载机制（与 AutoCAD 的 PackageContents.xml 不同）：
#    ZWCAD 通过注册表项
#      HKLM\SOFTWARE\ZWSOFT\ZWCAD\2026\<语言>\Applications\SteelStructureSuite
#    加载托管模块，其中
#      LOADER    = 模块 DLL 路径（相对于 ZWCAD 安装目录，用裸文件名）
#      MANAGED   = 1
#      LOADCTRLS = 14（0x0E = 2 启动时加载 + 4 调用命令时加载 + 8 按需请求加载）
#      Commands  = 各命令名
#      Groups    = 命令组名
#    安装时会枚举 ZWCAD 2026 下所有语言子键逐一写入。
#
#  安装布局（与 ZWSOFT 自带托管插件一致，例如 dotNetAlgorithmExpress.dll）：
#    <ZWCAD 安装目录>\SteelStructureSuite.dll                ← 托管模块本体
#    <ZWCAD 安装目录>\SteelStructureSuite\Data\...           ← 默认截面库等附属数据
#    <ZWCAD 安装目录>\SteelStructureSuite\Help\...           ← 使用说明
#    <ZWCAD 安装目录>\SteelStructureSuite\Resources\...      ← 赞助二维码等资源
#
#  用法：
#    pwsh tools/Publish-Zwcad.ps1                # 校验命令清单 + 编译 + 生成 dist 产物
#    pwsh tools/Publish-Zwcad.ps1 -SyncCommands  # 仅将源码 [CommandMethod] 同步到 .iss
#    pwsh tools/Publish-Zwcad.ps1 -Install       # 编译 + 发布 + 安装到本机（需要管理员）
#    pwsh tools/Publish-Zwcad.ps1 -Uninstall     # 卸载本机已安装的 ZWCAD 版
# ============================================================================================
[CmdletBinding()]
param(
    [switch]$Install,
    [switch]$Uninstall,
    [switch]$SkipBuild,
    [switch]$SyncCommands,
    [string]$ZwCADDir = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'SteelStructureSuite.sln'
$project = Join-Path $root 'SteelStructureSuite\SteelStructureSuite.csproj'
$issPath = Join-Path $root 'installer\SteelStructureSuite-Zwcad.iss'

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
    throw '找不到 MSBuild.exe，请先安装 Visual Studio 2022。'
}

function Resolve-ZwCADDir {
    param([string]$Hint)
    if ($Hint -and (Test-Path -LiteralPath (Join-Path $Hint 'ZwDatabaseMgd.dll'))) { return $Hint }
    foreach ($d in @(
        'C:\Program Files\ZWSOFT\ZWCAD 2026',
        'C:\Program Files\ZWSOFT\ZWCAD 2025',
        'C:\Program Files (x86)\ZWSOFT\ZWCAD 2026')) {
        if (Test-Path -LiteralPath (Join-Path $d 'ZwDatabaseMgd.dll')) { return $d }
    }
    throw '找不到 ZWCAD 安装目录（缺少 ZwDatabaseMgd.dll），请用 -ZwCADDir 指定。'
}

# 从源码里解析命令清单（含字符串字面量与 const string 常量引用），保证注册表与 .iss 清单与代码始终一致。
function Get-PluginCommands {
    $cmdRoot = Join-Path $root 'SteelStructureSuite\Commands'
    $constMap = @{}
    $constSources = @(Get-ChildItem $cmdRoot -Filter *.cs -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    $dslCtx = Join-Path $root 'SteelStructureSuite\Services\Dsl\DslExecutionContext.cs'
    if (Test-Path -LiteralPath $dslCtx) { $constSources += $dslCtx }

    foreach ($src in $constSources) {
        $curClass = $null
        foreach ($line in (Get-Content -LiteralPath $src -Encoding utf8)) {
            if ($line -match '\bclass\s+(\w+)') { $curClass = $Matches[1] }
            if ($line -match '\bconst\s+string\s+(\w+)\s*=\s*"([^"]+)"\s*;') {
                $k = $Matches[1]
                $v = $Matches[2]
                $constMap[$k] = $v
                if ($curClass) { $constMap["$curClass.$k"] = $v }
            }
        }
    }

    $names = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($file in Get-ChildItem $cmdRoot -Filter *.cs -ErrorAction SilentlyContinue) {
        $text = Get-Content -LiteralPath $file.FullName -Raw -Encoding utf8
        foreach ($m in [regex]::Matches($text, '\[CommandMethod\(\s*(?:"([A-Z0-9_]+)"|([A-Za-z_][A-Za-z0-9_.]*))')) {
            if ($m.Groups[1].Success) {
                [void]$names.Add($m.Groups[1].Value)
            }
            elseif ($m.Groups[2].Success) {
                $ident = $m.Groups[2].Value
                if (-not $constMap.ContainsKey($ident)) {
                    throw "无法解析 CommandMethod 常量引用 '$ident'（文件：$($file.FullName)）。"
                }
                [void]$names.Add($constMap[$ident])
            }
        }
    }

    $sorted = [string[]]@($names)
    [System.Array]::Sort($sorted, [System.StringComparer]::Ordinal)
    return ,$sorted
}

function Get-IssCommands {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "找不到 Inno Setup 脚本：$Path"
    }
    $text = Get-Content -LiteralPath $Path -Raw -Encoding utf8
    $blockMatch = [regex]::Match($text, '\{ BEGIN_ZW_COMMANDS \}([\s\S]*?)\{ END_ZW_COMMANDS \}')
    if (-not $blockMatch.Success) {
        $blockMatch = [regex]::Match($text, 'ZwCommandList\s*:=([\s\S]*?);')
    }
    if (-not $blockMatch.Success) {
        throw "无法在 $Path 中定位 ZwCommandList 命令清单区块。"
    }
    $names = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($m in [regex]::Matches($blockMatch.Groups[1].Value, "'([^']*)'")) {
        foreach ($tok in ($m.Groups[1].Value -split '\s+')) {
            if ($tok) { [void]$names.Add($tok) }
        }
    }
    $sorted = [string[]]@($names)
    [System.Array]::Sort($sorted, [System.StringComparer]::Ordinal)
    return ,$sorted
}

function Format-IssCommandBlock {
    param([string[]]$Commands)
    $perLine = 5
    $stmtLines = 4
    $chunkLines = [System.Collections.Generic.List[string]]::new()
    for ($i = 0; $i -lt $Commands.Count; $i += $perLine) {
        $end = [Math]::Min($i + $perLine - 1, $Commands.Count - 1)
        $chunkLines.Add(($Commands[$i..$end] -join ' '))
    }

    $out = [System.Collections.Generic.List[string]]::new()
    $out.Add('  { BEGIN_ZW_COMMANDS }')
    for ($s = 0; $s -lt $chunkLines.Count; $s += $stmtLines) {
        $sEnd = [Math]::Min($s + $stmtLines - 1, $chunkLines.Count - 1)
        if ($s -eq 0) {
            $out.Add('  ZwCommandList :=')
        }
        else {
            $out.Add('  ZwCommandList := ZwCommandList +')
        }
        for ($j = $s; $j -le $sEnd; $j++) {
            $isVeryLast = ($j -eq ($chunkLines.Count - 1))
            $isGroupLast = ($j -eq $sEnd)
            $suffix = if ($isVeryLast) { '' } else { ' ' }
            if ($isGroupLast) {
                $out.Add("    '$($chunkLines[$j])$suffix';")
            }
            else {
                $out.Add("    '$($chunkLines[$j])$suffix' +")
            }
        }
    }
    $out.Add('  { END_ZW_COMMANDS }')
    return ($out -join "`n")
}

function Sync-IssCommands {
    param(
        [string]$Path,
        [string[]]$Commands
    )
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "找不到 Inno Setup 脚本：$Path"
    }
    $text = (Get-Content -LiteralPath $Path -Raw -Encoding utf8) -replace "`r`n", "`n"
    $newBlock = Format-IssCommandBlock -Commands $Commands
    $pattern = '  \{ BEGIN_ZW_COMMANDS \}[\s\S]*?  \{ END_ZW_COMMANDS \}'
    if (-not [regex]::IsMatch($text, $pattern)) {
        throw "无法在 $Path 中找到 { BEGIN_ZW_COMMANDS } .. { END_ZW_COMMANDS } 标记。"
    }
    $updated = [regex]::Replace($text, $pattern, { param($m) $newBlock }, 1)
    # Inno Setup 需要 UTF-8 BOM 以正确解析脚本内的中文字符串。
    $utf8Bom = [System.Text.UTF8Encoding]::new($true)
    [System.IO.File]::WriteAllText($Path, $updated, $utf8Bom)
    Write-Host "已同步 $($Commands.Count) 个命令到 installer\SteelStructureSuite-Zwcad.iss" -ForegroundColor Green
}

function Assert-IssCommandsInSync {
    param(
        [string]$Path,
        [string[]]$Commands
    )
    $issCommands = Get-IssCommands -Path $Path
    $srcSet = [System.Collections.Generic.HashSet[string]]::new($Commands, [System.StringComparer]::Ordinal)
    $issSet = [System.Collections.Generic.HashSet[string]]::new($issCommands, [System.StringComparer]::Ordinal)

    $missing = @($Commands | Where-Object { -not $issSet.Contains($_) })
    $extra = @($issCommands | Where-Object { -not $srcSet.Contains($_) })
    if ($missing.Count -gt 0 -or $extra.Count -gt 0) {
        $msg = "installer\SteelStructureSuite-Zwcad.iss 命令清单与源码 [CommandMethod] 不一致："
        if ($missing.Count -gt 0) { $msg += " 缺失 $($missing.Count) 个（示例：$($missing[0..([Math]::Min(4, $missing.Count - 1))] -join ', ')）；" }
        if ($extra.Count -gt 0) { $msg += " 多余 $($extra.Count) 个（$($extra -join ', ')）；" }
        $msg += " 请运行 pwsh tools/Publish-Zwcad.ps1 -SyncCommands 同步后再发布。"
        throw $msg
    }
}

function Get-ZwCADVersionRoot {
    # 返回 ZWCAD 版本号（如 2026），取注册表里最大的年份。
    $key = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey('SOFTWARE\ZWSOFT\ZWCAD')
    if (-not $key) { return $null }
    try {
        $versions = @($key.GetSubKeyNames() | Where-Object { $_ -match '^\d{4}$' } |
            Sort-Object -Descending)
        if ($versions.Count -eq 0) { return $null }
        return $versions[0]
    }
    finally { $key.Close() }
}

function Get-ZwCADLocales {
    $version = Get-ZwCADVersionRoot
    if (-not $version) { return @() }
    $key = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey("SOFTWARE\ZWSOFT\ZWCAD\$version")
    if (-not $key) { return @() }
    try { return @($key.GetSubKeyNames()) }
    finally { $key.Close() }
}

function Write-PluginRegistry {
    param(
        [string[]]$Locales,
        [string]$ModuleRelativePath,
        [string[]]$Commands
    )
    $version = Get-ZwCADVersionRoot
    if (-not $version) { throw '注册表中找不到 ZWCAD 版本目录，无法写入自动加载项。' }

    # ZWCAD 2026 会同时读 HKLM 与 HKCU 下的 Applications 项，
    # 两个写入位置都写一份，保证不同安装形态下都能自动加载。
    $hives = @(
        @{ Name = 'HKLM'; Hive = [Microsoft.Win32.Registry]::LocalMachine },
        @{ Name = 'HKCU'; Hive = [Microsoft.Win32.Registry]::CurrentUser }
    )

    foreach ($locale in $Locales) {
        foreach ($h in $hives) {
            $appKey = $h.Hive.CreateSubKey(
                "SOFTWARE\ZWSOFT\ZWCAD\$version\$locale\Applications\SteelStructureSuite")
            $appKey.SetValue('LOADER', $ModuleRelativePath, [Microsoft.Win32.RegistryValueKind]::String)
            $appKey.SetValue('MANAGED', 1, [Microsoft.Win32.RegistryValueKind]::DWord)
            $appKey.SetValue('LOADCTRLS', 14, [Microsoft.Win32.RegistryValueKind]::DWord)
            $appKey.SetValue('DESCRIPTION', '参数化钢结构套件 (ZWCAD)', [Microsoft.Win32.RegistryValueKind]::String)

            $cmdKey = $appKey.CreateSubKey('Commands')
            foreach ($cmd in $Commands) {
                $cmdKey.SetValue($cmd, $cmd, [Microsoft.Win32.RegistryValueKind]::String)
            }
            $cmdKey.Close()

            $grpKey = $appKey.CreateSubKey('Groups')
            $grpKey.SetValue('STEELSTRUCTURESUITE_CMDS', 'STEELSTRUCTURESUITE_CMDS',
                [Microsoft.Win32.RegistryValueKind]::String)
            $grpKey.Close()
            $appKey.Close()

            Write-Host ("  已写入自动加载项: " + $h.Name + "\" + $locale) -ForegroundColor DarkGray
        }
    }
}

function Remove-PluginRegistry {
    param([string[]]$Locales)
    $version = Get-ZwCADVersionRoot
    if (-not $version) { return }
    foreach ($locale in $Locales) {
        $path = "SOFTWARE\ZWSOFT\ZWCAD\$version\$locale\Applications\SteelStructureSuite"
        if ([Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path)) {
            [Microsoft.Win32.Registry]::LocalMachine.DeleteSubKeyTree($path, $false)
            Write-Host ("  已清理自动加载项: " + $locale) -ForegroundColor DarkGray
        }
        if ([Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($path)) {
            [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($path, $false)
            Write-Host ("  已清理自动加载项(HKCU): " + $locale) -ForegroundColor DarkGray
        }
    }
}

$commands = Get-PluginCommands

if ($SyncCommands -and -not $Install -and -not $Uninstall) {
    Sync-IssCommands -Path $issPath -Commands $commands
    return
}

$zwcad = Resolve-ZwCADDir -Hint $ZwCADDir
$locales = Get-ZwCADLocales

if ($Uninstall) {
    Write-Host '卸载 ZWCAD 版 SteelStructureSuite ...' -ForegroundColor Cyan
    Remove-PluginRegistry -Locales $locales
    $dest = Join-Path $zwcad 'SteelStructureSuite'
    if (Test-Path -LiteralPath $dest) {
        Remove-Item -LiteralPath $dest -Recurse -Force
        Write-Host "  已删除 $dest" -ForegroundColor DarkGray
    }
    $dll = Join-Path $zwcad 'SteelStructureSuite.dll'
    if (Test-Path -LiteralPath $dll) {
        Remove-Item -LiteralPath $dll -Force
        Write-Host "  已删除 $dll" -ForegroundColor DarkGray
    }
    Write-Host '卸载完成。' -ForegroundColor Green
    return
}

if ($SyncCommands) {
    Sync-IssCommands -Path $issPath -Commands $commands
}
else {
    Assert-IssCommandsInSync -Path $issPath -Commands $commands
}

$outDir = Join-Path $root 'SteelStructureSuite\bin\x64\Release_ZWCAD'
$stageRoot = Join-Path $root 'dist\zwcad'
$stageDir = Join-Path $stageRoot 'SteelStructureSuite'

# 0. 清理旧产物
if (Test-Path -LiteralPath $stageRoot) {
    Remove-Item -LiteralPath $stageRoot -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

# 1. 编译
if (-not $SkipBuild) {
    $msbuild = Resolve-MSBuild
    Write-Host "编译 ZWCAD 版 → $zwcad" -ForegroundColor Cyan
    & $msbuild $project /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 "/p:ZwCADDir=$zwcad" "/p:OutputPath=$outDir" /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw '编译失败。' }
}

# 2. 组装产物
Copy-Item (Join-Path $outDir 'SteelStructureSuite.dll') $stageDir -Force
if (Test-Path (Join-Path $outDir 'SteelStructureSuite.pdb')) {
    Copy-Item (Join-Path $outDir 'SteelStructureSuite.pdb') $stageDir -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $stageDir 'Data') | Out-Null
Copy-Item (Join-Path $root 'SteelStructureSuite\Data\DefaultSectionCatalog.csv') (Join-Path $stageDir 'Data') -Force
Copy-Item (Join-Path $root 'SteelStructureSuite\Data\DefaultBoltCatalog.csv') (Join-Path $stageDir 'Data') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stageDir 'Help') | Out-Null
Copy-Item (Join-Path $root 'docs\UserManual.md') (Join-Path $stageDir 'Help') -Force
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $stageDir 'Help\UserManual-license.txt') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stageDir 'Resources') | Out-Null
Copy-Item (Join-Path $root 'SteelStructureSuite\Resources\alipay_qr.png') (Join-Path $stageDir 'Resources') -Force
$dslLibrarySrc = Join-Path $root 'dsl'
if (Test-Path -LiteralPath $dslLibrarySrc) {
    $dslLibraryDst = Join-Path $stageDir 'Library\Dsl'
    New-Item -ItemType Directory -Force -Path $dslLibraryDst | Out-Null
    Copy-Item (Join-Path $dslLibrarySrc '*') $dslLibraryDst -Recurse -Force
    $dslThumbDst = Join-Path $dslLibraryDst 'Thumbnails'
    New-Item -ItemType Directory -Force -Path $dslThumbDst | Out-Null
    if (Test-Path (Join-Path $root 'images\*.png')) { Copy-Item (Join-Path $root 'images\*.png') $dslThumbDst -Force }
}
Write-Host "已生成产物 dist\zwcad\SteelStructureSuite" -ForegroundColor Green

# 3. 安装
if ($Install) {
    Write-Host '安装到 ZWCAD ...' -ForegroundColor Cyan
    $running = Get-Process -Name ZWCAD -ErrorAction SilentlyContinue
    if ($running) {
        # 不强制结束用户的 CAD 进程：模块文件只有在插件已被加载时才会被占用，
        # 覆盖安装通常不会失败；如果确实被占用，重启 ZWCAD 后即可生效。
        Write-Host '检测到 ZWCAD 正在运行：安装完成后请重启 ZWCAD 以加载插件。' -ForegroundColor Yellow
    }

    # 附属数据（截面库 / 使用说明 / 二维码资源）放在同级子目录。
    $dest = Join-Path $zwcad 'SteelStructureSuite'
    if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    foreach ($sub in 'Data', 'Help', 'Resources', 'Library') {
        $subPath = Join-Path $stageDir $sub
        if (Test-Path -LiteralPath $subPath) {
            Copy-Item $subPath (Join-Path $dest $sub) -Recurse -Force
        }
    }
    Write-Host "  已安装附属数据到 $dest" -ForegroundColor DarkGray

    # 托管模块本体放到 ZWCAD 安装根目录：ZWSOFT 自带插件都是这个布局，
    # 注册表 LOADER 用裸文件名指过去，加载器才能在受信任路径里找到它。
    $moduleName = 'SteelStructureSuite.dll'
    $moduleTarget = Join-Path $zwcad $moduleName
    Copy-Item (Join-Path $stageDir $moduleName) $moduleTarget -Force
    Write-Host "  已安装托管模块到 $moduleTarget" -ForegroundColor DarkGray

    Write-PluginRegistry -Locales $locales -ModuleRelativePath $moduleName -Commands $commands
    Write-Host "安装完成：ZWCAD 启动后会自动加载，共 $($commands.Count) 个命令。" -ForegroundColor Green
}
