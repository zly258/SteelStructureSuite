<#
.SYNOPSIS
    发布 SteelStructureSuite.DslCli 为不依赖本机 .NET 运行时的 Windows x64 自包含单文件可执行程序。
    默认输出到仓库外 %LOCALAPPDATA%\SteelStructureSuite\DslCli\，禁止输出到 SteelStructureSuite\、skills\ 或 tools\ 目录。
#>
param(
    [string]$OutDir = '',
    [string]$Runtime = 'win-x64',
    [string]$Version = '',
    [switch]$ReadyToRun,
    [switch]$SkipSmokeTest
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$cliProj = Join-Path $repoRoot 'SteelStructureSuite.DslCli\SteelStructureSuite.DslCli.csproj'
$mainProj = Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj'

if (-not (Test-Path -LiteralPath $cliProj)) {
    throw "找不到 DslCli 项目文件：$cliProj"
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    if (Test-Path -LiteralPath $mainProj) {
        $projText = Get-Content -LiteralPath $mainProj -Raw -Encoding utf8
        $verMatch = [regex]::Match($projText, '<Version>\s*([^<]+?)\s*</Version>')
        if ($verMatch.Success) {
            $Version = $verMatch.Groups[1].Value.Trim()
        }
    }
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = '2.5.0'
    }
}

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $env:LOCALAPPDATA 'SteelStructureSuite\DslCli'
}
$resolvedOut = [System.IO.Path]::GetFullPath($OutDir)

# 强制拦截误发布到源码/技能/脚本目录，防止独立 exe 进入仓库版本控制。
$forbiddenRoots = @(
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot 'SteelStructureSuite')),
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot 'skills')),
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot 'tools'))
)
foreach ($forbidden in $forbiddenRoots) {
    $normForbidden = $forbidden.TrimEnd('\') + '\'
    $normOut = $resolvedOut.TrimEnd('\') + '\'
    if ($normOut.StartsWith($normForbidden, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "禁止将 DslCli 独立 exe 发布到受保护目录内：$resolvedOut（命中：$forbidden）。请使用仓库外路径（如 %LOCALAPPDATA%\SteelStructureSuite\DslCli）。"
    }
}

if (-not (Test-Path -LiteralPath $resolvedOut)) {
    New-Item -ItemType Directory -Force -Path $resolvedOut | Out-Null
}

$compress = if ($ReadyToRun) { 'false' } else { 'true' }
$r2r = if ($ReadyToRun) { 'true' } else { 'false' }

Write-Host "发布 SteelStructureSuite.DslCli v$Version ($Runtime) -> $resolvedOut" -ForegroundColor Cyan
$publishArgs = @(
    'publish', $cliProj,
    '-c', 'Release',
    '-r', $Runtime,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    "-p:EnableCompressionInSingleFile=$compress",
    '-p:PublishTrimmed=false',
    "-p:PublishReadyToRun=$r2r",
    '-p:DebugType=none',
    '-p:DebugSymbols=false',
    "-p:Version=$Version",
    "-p:AssemblyVersion=$Version.0",
    "-p:FileVersion=$Version.0",
    '-o', $resolvedOut
)

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失败（exit=$LASTEXITCODE）。"
}

$exePath = Join-Path $resolvedOut 'SteelStructureSuite.DslCli.exe'
if (-not (Test-Path -LiteralPath $exePath)) {
    throw "发布后未找到可执行文件：$exePath"
}

$manifestPath = Join-Path $resolvedOut 'dslcli.manifest.json'
if (-not $SkipSmokeTest) {
    # 在脱离仓库的临时目录校验单文件独立运行（验证内嵌 CSV 不退化）。
    $smokeDir = Join-Path ([System.IO.Path]::GetTempPath()) ("sss-dslcli-smoke-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $smokeDir | Out-Null
    try {
        Push-Location $smokeDir
        $verRaw = & $exePath --version
        if ($LASTEXITCODE -ne 0) { throw "冒烟失败：--version 返回 exit=$LASTEXITCODE" }
        $verJson = ($verRaw -join "`n") | ConvertFrom-Json

        $capDir = Join-Path $smokeDir 'cap'
        $catRaw = & $exePath catalog --out $capDir
        if ($LASTEXITCODE -ne 0) { throw "冒烟失败：catalog --out 返回 exit=$LASTEXITCODE" }
        $catJson = ($catRaw -join "`n") | ConvertFrom-Json

        if ($catJson.structureCount -ne 156 -or $catJson.connectionCount -ne 51 -or $catJson.sectionCount -lt 500 -or $catJson.boltCount -lt 20) {
            throw "冒烟校验异常：能力数量疑似退化（structures=$($catJson.structureCount), connections=$($catJson.connectionCount), sections=$($catJson.sectionCount), bolts=$($catJson.boltCount)）。"
        }

        $manifest = [ordered]@{
            suiteVersion = $verJson.suiteVersion
            dslVersion = $verJson.dslVersion
            runtime = $Runtime
            selfContained = $true
            singleFile = $true
            readyToRun = [bool]$ReadyToRun
            structureCount = $catJson.structureCount
            connectionCount = $catJson.connectionCount
            sectionCount = $catJson.sectionCount
            boltCount = $catJson.boltCount
            exeSha256 = $verJson.exeSha256
            exeSizeBytes = (Get-Item -LiteralPath $exePath).Length
            publishedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
        }
        $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
        [System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5), $utf8NoBom)

        Write-Host "冒烟通过：suite=$($verJson.suiteVersion) dsl=$($verJson.dslVersion) structures=$($catJson.structureCount) connections=$($catJson.connectionCount) sections=$($catJson.sectionCount) bolts=$($catJson.boltCount)" -ForegroundColor Green
    }
    finally {
        Pop-Location
        Remove-Item -LiteralPath $smokeDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

$exeSizeMb = [Math]::Round((Get-Item -LiteralPath $exePath).Length / 1MB, 2)
Write-Host "发布完成：$exePath ($exeSizeMb MB)" -ForegroundColor Green
