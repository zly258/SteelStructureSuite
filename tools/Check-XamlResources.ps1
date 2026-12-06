# ============================================================================================
#  XAML 资源引用静态检查（PowerShell 7 / pwsh）
#
#  目的：
#    防止 {StaticResource X} / {DynamicResource X} 引用了未定义的资源键，
#    导致运行时出现 “'{DependencyProperty.UnsetValue}' 不是属性 'BorderBrush' 的有效值”
#    这类只在打开窗口时才暴露的低级错误。
#
#  解析规则（尽量贴近 WPF 实际查找顺序）：
#    - 文件自身定义的 x:Key；
#    - 该文件通过 <ResourceDictionary Source="..."> 合并的资源字典（递归）；
#    - 共享样式目录 Views\Styles 下的全部 x:Key；
#    - {StaticResource {x:Type Button}} 形式要求存在对应 TargetType 的隐式样式；
#    - 以 { 开头的嵌套标记扩展（无法静态求值）跳过。
#
#  退出码：
#    0 = 全部通过；1 = 存在未定义的资源键。
# ============================================================================================
[CmdletBinding()]
param(
    [string]$Root
)

$ErrorActionPreference = 'Stop'

if (-not $Root) {
    $Root = Split-Path -Parent $PSScriptRoot
}

$projectDir = Join-Path $Root 'SteelStructureSuite'
if (-not (Test-Path -LiteralPath $projectDir)) {
    throw "找不到项目目录：$projectDir"
}

$xamlFiles = @(Get-ChildItem -LiteralPath $projectDir -Recurse -Filter *.xaml -File)
if ($xamlFiles.Count -eq 0) {
    throw "未找到任何 XAML 文件：$projectDir"
}

$textByFile = @{}
$ownKeys = @{}
$ownImplicitTypes = @{}
$mergeSources = @{}

foreach ($file in $xamlFiles) {
    $text = [System.IO.File]::ReadAllText($file.FullName)
    $textByFile[$file.FullName] = $text

    $keys = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($m in [regex]::Matches($text, 'x:Key\s*=\s*"([^"]+)"')) {
        [void]$keys.Add($m.Groups[1].Value)
    }
    $ownKeys[$file.FullName] = $keys

    $types = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($m in [regex]::Matches($text, '<Style\b[^>]*TargetType\s*=\s*"\{x:Type\s+([^}]+)\}"')) {
        [void]$types.Add($m.Groups[1].Value.Trim())
    }
    $ownImplicitTypes[$file.FullName] = $types
}

function Resolve-XamlSource {
    param([string]$SourceText)
    $m = [regex]::Match($SourceText, 'component/(.+?\.xaml)')
    if (-not $m.Success) { return $null }
    $rel = $m.Groups[1].Value -replace '/', '\'
    $candidate = Join-Path $projectDir $rel
    if (Test-Path -LiteralPath $candidate) {
        return (Resolve-Path -LiteralPath $candidate).Path
    }
    return $null
}

foreach ($file in $xamlFiles) {
    $text = $textByFile[$file.FullName]
    $resolved = New-Object System.Collections.Generic.List[string]
    foreach ($m in [regex]::Matches($text, '<ResourceDictionary\b[^>]*Source\s*=\s*"([^"]+)"')) {
        $source = Resolve-XamlSource -SourceText $m.Groups[1].Value
        if ($source -and -not $resolved.Contains($source)) {
            $resolved.Add($source)
        }
    }
    $mergeSources[$file.FullName] = $resolved
}

# 共享样式目录：项目约定每个窗口都合并 Views\Styles 下的字典
$sharedKeys = New-Object 'System.Collections.Generic.HashSet[string]'
$sharedImplicitTypes = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($file in $xamlFiles) {
    if ($file.FullName -match '\\Styles\\') {
        foreach ($k in $ownKeys[$file.FullName]) { [void]$sharedKeys.Add($k) }
        foreach ($t in $ownImplicitTypes[$file.FullName]) { [void]$sharedImplicitTypes.Add($t) }
    }
}

function Get-EffectiveKeys {
    param([string]$FilePath)
    $result = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($k in $ownKeys[$FilePath]) { [void]$result.Add($k) }
    foreach ($k in $sharedKeys) { [void]$result.Add($k) }

    $queue = New-Object System.Collections.Generic.Queue[string]
    foreach ($src in $mergeSources[$FilePath]) { $queue.Enqueue($src) }
    $visited = New-Object 'System.Collections.Generic.HashSet[string]'
    while ($queue.Count -gt 0) {
        $src = $queue.Dequeue()
        if (-not $visited.Add($src)) { continue }
        if ($ownKeys.ContainsKey($src)) {
            foreach ($k in $ownKeys[$src]) { [void]$result.Add($k) }
        }
        if ($mergeSources.ContainsKey($src)) {
            foreach ($child in $mergeSources[$src]) { $queue.Enqueue($child) }
        }
    }
    return $result
}

function Get-EffectiveImplicitTypes {
    param([string]$FilePath)
    $result = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($t in $ownImplicitTypes[$FilePath]) { [void]$result.Add($t) }
    foreach ($t in $sharedImplicitTypes) { [void]$result.Add($t) }

    $queue = New-Object System.Collections.Generic.Queue[string]
    foreach ($src in $mergeSources[$FilePath]) { $queue.Enqueue($src) }
    $visited = New-Object 'System.Collections.Generic.HashSet[string]'
    while ($queue.Count -gt 0) {
        $src = $queue.Dequeue()
        if (-not $visited.Add($src)) { continue }
        if ($ownImplicitTypes.ContainsKey($src)) {
            foreach ($t in $ownImplicitTypes[$src]) { [void]$result.Add($t) }
        }
        if ($mergeSources.ContainsKey($src)) {
            foreach ($child in $mergeSources[$src]) { $queue.Enqueue($child) }
        }
    }
    return $result
}

function Get-LineNumber {
    param([string]$Text, [int]$Index)
    $line = 1
    for ($i = 0; $i -lt $Index -and $i -lt $Text.Length; $i++) {
        if ($Text[$i] -eq "`n") { $line++ }
    }
    return $line
}

$missing = New-Object System.Collections.Generic.List[object]

foreach ($file in $xamlFiles) {
    $text = $textByFile[$file.FullName]
    $effectiveKeys = Get-EffectiveKeys -FilePath $file.FullName
    $effectiveTypes = Get-EffectiveImplicitTypes -FilePath $file.FullName

    foreach ($m in [regex]::Matches($text, '\{(StaticResource|DynamicResource)\s+([^}]+)\}')) {
        $kind = $m.Groups[1].Value
        $key = $m.Groups[2].Value.Trim()
        $line = Get-LineNumber -Text $text -Index $m.Index

        if ($key.StartsWith('{')) {
            $typeMatch = [regex]::Match($key, '^\{x:Type\s+([^}]+)\}$')
            if ($typeMatch.Success) {
                $typeName = $typeMatch.Groups[1].Value.Trim()
                if (-not $effectiveTypes.Contains($typeName)) {
                    $missing.Add([pscustomobject]@{
                        File = $file.FullName.Substring($Root.Length).TrimStart('\')
                        Line = $line
                        Kind = $kind
                        Key  = $key
                        Reason = "缺少 TargetType=$typeName 的隐式样式"
                    })
                }
            }
            continue
        }

        if (-not $effectiveKeys.Contains($key)) {
            $missing.Add([pscustomobject]@{
                File = $file.FullName.Substring($Root.Length).TrimStart('\')
                Line = $line
                Kind = $kind
                Key  = $key
                Reason = '资源键未定义或超出当前窗口合并范围'
            })
        }
    }
}

if ($missing.Count -gt 0) {
    Write-Host ("[XAML 资源检查] 失败：发现 " + $missing.Count + " 处未定义的资源引用") -ForegroundColor Red
    $missing | Format-Table -AutoSize | Out-String -Width 220 | Write-Host
    exit 1
}

Write-Host ("[XAML 资源检查] 通过：扫描 " + $xamlFiles.Count + " 个 XAML，未发现未定义资源引用。") -ForegroundColor Green
exit 0
