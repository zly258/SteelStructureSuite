<#
.SYNOPSIS
    将 workbench/workbench/hlr_cli.py 打包为独立 Windows CLI（SteelHlrCli.exe），
    供 SteelStructureSuite（AutoCAD / ZWCAD C# 插件）零依赖调用。

.EXAMPLE
    # 推荐：--onedir 模式（启动速度 ~0.2-0.4s，适合 CAD 插件高频调用）
    .\tools\build_hlr_cli.ps1

    # 可选：--onefile 单文件模式（分发方便，但每次启动需解压，慢约 1-2s）
    .\tools\build_hlr_cli.ps1 -OneFile
#>
param(
    [switch]$OneFile,
    [switch]$IncludeDxfExport,
    [string]$PythonExe = "python",
    [string]$OutDir = "dist\SteelHlrCli"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$WorkbenchDir = Join-Path $RepoRoot "workbench"
$EntryScript = Join-Path $WorkbenchDir "workbench\hlr_cli.py"
$ResourcesDir = Join-Path $WorkbenchDir "workbench\resources"

if (-not (Test-Path $EntryScript)) {
    throw "未找到入口脚本：$EntryScript，请确认已将压缩包文件合并到仓库根目录。"
}

Write-Host "[1/3] 检查打包依赖..." -ForegroundColor Cyan
$ReqMods = if ($IncludeDxfExport) { "('numpy','manifold3d','ezdxf','PyInstaller')" } else { "('numpy','manifold3d','PyInstaller')" }
$Missing = & $PythonExe -c "
miss=[]
for m in ${ReqMods}:
    try: __import__(m)
    except Exception: miss.append(m)
print(','.join(miss))
"
if ($Missing) {
    $ToInstall = $Missing.Split(',') | ForEach-Object { if ($_ -eq 'PyInstaller') { 'pyinstaller' } else { $_ } }
    Write-Host "安装缺失依赖：$($ToInstall -join ' ')" -ForegroundColor Yellow
    & $PythonExe -m pip install @ToInstall | Out-Host
}

$ModeFlag = if ($OneFile) { "--onefile" } else { "--onedir" }
$DistPath = Join-Path $RepoRoot "dist"
$BuildPath = Join-Path $RepoRoot "build\hlr_cli"

Write-Host "[2/3] 使用 PyInstaller ($ModeFlag, slim=$(-not $IncludeDxfExport)) 打包 SteelHlrCli.exe..." -ForegroundColor Cyan
$ArgsList = @(
    "-m", "PyInstaller",
    "--noconfirm",
    "--clean",
    $ModeFlag,
    "--console",
    "--name", "SteelHlrCli",
    "--paths", $WorkbenchDir,
    "--distpath", $DistPath,
    "--workpath", $BuildPath,
    "--specpath", $BuildPath,
    "--collect-binaries", "manifold3d",
    "--exclude-module", "PySide6",
    "--exclude-module", "PySide6-Essentials",
    "--exclude-module", "matplotlib",
    "--exclude-module", "tkinter",
    "--exclude-module", "lxml",
    "--exclude-module", "fontTools",
    "--exclude-module", "yaml",
    "--exclude-module", "psutil",
    "--exclude-module", "charset_normalizer",
    "--exclude-module", "win32",
    "--exclude-module", "pywin32",
    "--exclude-module", "win32com",
    "--exclude-module", "PIL",
    "--exclude-module", "scipy",
    "--exclude-module", "pandas",
    "--exclude-module", "sqlite3",
    "--exclude-module", "unittest",
    "--exclude-module", "pydoc",
    "--exclude-module", "doctest",
    "--exclude-module", "xmlrpc",
    "--exclude-module", "ssl",
    "--exclude-module", "_ssl",
    "--exclude-module", "http",
    "--exclude-module", "ftplib",
    "--exclude-module", "smtplib",
    "--exclude-module", "imaplib",
    "--exclude-module", "poplib"
)

if ($IncludeDxfExport) {
    $ArgsList += @("--exclude-module", "ezdxf.addons")
} else {
    $ArgsList += @("--exclude-module", "ezdxf")
}

if (Test-Path $ResourcesDir) {
    $ArgsList += @("--add-data", "$ResourcesDir;workbench\resources")
}

$ArgsList += $EntryScript

& $PythonExe @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "PyInstaller 打包失败（退出码 $LASTEXITCODE）。"
}

$ExePath = if ($OneFile) {
    Join-Path $DistPath "SteelHlrCli.exe"
} else {
    Join-Path $DistPath "SteelHlrCli\SteelHlrCli.exe"
}

# 清理无用源码/元数据，进一步减小分发体积
if (-not $OneFile) {
    $OutBundle = Split-Path -Parent $ExePath
    Get-ChildItem $OutBundle -Recurse -Include *.c,*.h,*.pyi -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    Get-ChildItem $OutBundle -Recurse -Directory -Filter "*.dist-info" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    if (-not $IncludeDxfExport) {
        foreach ($unused in @("libcrypto-3-x64.dll", "libssl-3-x64.dll")) {
            Get-ChildItem $OutBundle -Recurse -Filter $unused -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
        }
    }
    $TotalMB = (Get-ChildItem $OutBundle -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
    Write-Host ("[3/3] 打包完成：{0}（总体积 {1:N1} MB）" -f $ExePath, $TotalMB) -ForegroundColor Green
} else {
    $TotalMB = (Get-Item $ExePath).Length / 1MB
    Write-Host ("[3/3] 打包完成：{0}（单文件 {1:N1} MB）" -f $ExePath, $TotalMB) -ForegroundColor Green
}
Write-Host "可运行自检：& `"$ExePath`" --help" -ForegroundColor Yellow
