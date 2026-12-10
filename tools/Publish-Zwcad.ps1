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
#      LOADCTRLS = 13（启动时加载 + 调用命令时加载）
#      Commands  = 各命令名
#      Groups    = 命令组名
#    安装时会枚举 ZWCAD 2026 下所有语言子键逐一写入。
#
#  安装布局（与 ZWSOFT 自带托管插件一致，例如 dotNetAlgorithmExpress.dll）：
#    <ZWCAD 安装目录>\SteelStructureSuite.dll            ← 托管模块本体
#    <ZWCAD 安装目录>\SteelStructureSuite\Data\...       ← 默认截面库等附属数据
#    <ZWCAD 安装目录>\SteelStructureSuite\Help\...       ← 使用说明
#
#  用法：
#    pwsh tools/Publish-Zwcad.ps1                # 仅编译 + 生成 dist 产物
#    pwsh tools/Publish-Zwcad.ps1 -Install       # 编译 + 发布 + 安装到本机（需要管理员）
#    pwsh tools/Publish-Zwcad.ps1 -Uninstall     # 卸载本机已安装的 ZWCAD 版
# ============================================================================================
[CmdletBinding()]
param(
    [switch]$Install,
    [switch]$Uninstall,
    [switch]$SkipBuild,
    [string]$ZwCADDir = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'SteelStructureSuite.sln'
$project = Join-Path $root 'SteelStructureSuite\SteelStructureSuite.csproj'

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

# 从源码里解析命令清单，保证注册表里的命令表与代码始终一致。
function Get-PluginCommands {
    $cmdRoot = Join-Path $root 'SteelStructureSuite\Commands'
    $names = New-Object System.Collections.Generic.HashSet[string]
    foreach ($file in Get-ChildItem $cmdRoot -Filter *.cs -ErrorAction SilentlyContinue) {
        $text = Get-Content -LiteralPath $file.FullName -Raw
        foreach ($m in [regex]::Matches($text, 'CommandMethod\(\s*"([A-Z0-9_]+)"')) {
            [void]$names.Add($m.Groups[1].Value)
        }
    }
    $sorted = @($names) | Sort-Object
    return ,$sorted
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
            $appKey.SetValue('LOADCTRLS', 13, [Microsoft.Win32.RegistryValueKind]::DWord)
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

$zwcad = Resolve-ZwCADDir -Hint $ZwCADDir
$locales = Get-ZwCADLocales
$commands = Get-PluginCommands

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

    # 附属数据（截面库 / 使用说明）放在同级子目录。
    $dest = Join-Path $zwcad 'SteelStructureSuite'
    if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    foreach ($sub in 'Data', 'Help') {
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
