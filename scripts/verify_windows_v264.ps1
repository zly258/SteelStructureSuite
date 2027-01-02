# Windows AutoCAD / .NET One-Click Acceptance Script for SteelStructureSuite v2.6.4
# Usage: pwsh -File scripts/verify_windows_v264.ps1

$ErrorActionPreference = "Stop"
Write-Host "=== SteelStructureSuite v2.6.4 Windows 验收脚本 ===" -ForegroundColor Cyan

# 1. Git 状态检查
Write-Host "`n[1/4] Git Status:" -ForegroundColor Yellow
git status -sb
git log -1 --oneline

# 2. 检查 DslSchematic2DRenderer.cs 是否残留 seg.A / seg.B
Write-Host "`n[2/4] 静态检查 seg.A / seg.B 残留:" -ForegroundColor Yellow
$badRefs = Select-String -Path "SteelStructureSuite\Views\Controls\*.cs" -Pattern "\bseg\.(A|B)\b" -ErrorAction SilentlyContinue
if ($badRefs) {
    Write-Host "FAIL: 发现残留 seg.A / seg.B 引用:" -ForegroundColor Red
    $badRefs | ForEach-Object { Write-Host "  $($_.Path):$($_.LineNumber): $($_.Line)" }
    exit 1
} else {
    Write-Host "PASS: 未发现 seg.A / seg.B 残留（已统一使用 seg.P0 / seg.P1）" -ForegroundColor Green
}

# 3. .NET Build & Test (R23 / R24 / R25)
Write-Host "`n[3/4] 执行 dotnet build 与 dotnet test (R23/R24/R25):" -ForegroundColor Yellow
foreach ($cfg in @("Release_R23", "Release_R24", "Release_R25")) {
    Write-Host "  -> Building configuration: $cfg ..." -ForegroundColor Gray
    dotnet build SteelStructureSuite.sln -c $cfg --no-incremental
    if ($LASTEXITCODE -ne 0) {
        Write-Host "FAIL: $cfg 编译失败" -ForegroundColor Red
        exit $LASTEXITCODE
    }
}
dotnet build SteelStructureSuite.Tests\SteelStructureSuite.Tests.csproj -c Release_R25 --no-incremental
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL: 测试项目编译失败" -ForegroundColor Red
    exit $LASTEXITCODE
}
# 测试项目不在 .sln 内，且为 xunit v3(OutputType=Exe)：直接运行产物，
# 避免 `dotnet test` 在解决方案层静默无测试可跑（旧脚本会假阳性 PASS）。
$testExe = "SteelStructureSuite.Tests\bin\Release_R25\net8.0\SteelStructureSuite.Tests.exe"
if (-not (Test-Path $testExe)) {
    Write-Host "FAIL: 未找到测试产物 $testExe" -ForegroundColor Red
    exit 1
}
& $testExe
if ($LASTEXITCODE -ne 0) {
    Write-Host "FAIL: 单元测试失败" -ForegroundColor Red
    exit $LASTEXITCODE
}
# 4. 手工 AutoCAD 真机验收清单
Write-Host "`n[4/4] 手工 AutoCAD 真机验收清单:" -ForegroundColor Yellow
@"
  [ ] 1. SS_DSL_BUILD：分别打开 C51 / C52 / C53 落图，确认零报错、几何闭合、C53 护栏零缺口、C52 操作井四壁闭合。
  [ ] 2. SS_HLR_WHOLE_MODEL：对 C52/C53 执行整模平面 + 立面 HLR 出图与自动标注。
  [ ] 3. SS_HLR_UPDATE：在 SS_USER_NOTES 图层添加人工备注后执行原地更新，确认备注保留且不重复叠加。
  [ ] 4. DslParameterDialog 二维示意图交互：切换至 2D 单线视图，点击构件/尺寸触发 ParameterSelected 并正确聚焦对应参数行。
"@ | Write-Host -ForegroundColor White
Write-Host "`nPASS: 自动校验全部完成！" -ForegroundColor Green
