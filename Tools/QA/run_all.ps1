# Same Shore QA: rebuild the scene, run every automated scenario, then build PCVR (and optionally the APK).
#   powershell -File Tools/QA/run_all.ps1 [-Apk] [-SkipTests]
param([switch]$Apk, [switch]$SkipTests)
$r = Join-Path $PSScriptRoot "..\Unity\run_batch.ps1"
$proj = (Resolve-Path "$PSScriptRoot\..\..").Path
$logs = Join-Path $env:TEMP "sameshore\logs"
$summary = Join-Path $proj "Logs\QA_RunAll.txt"
"Same Shore QA run $(Get-Date -Format s)" | Set-Content $summary

function Step($name, $method, $mode, $noquit) {
    $args = @{ Method = $method; LogName = $name; TimeoutSec = $(if ($name -like "build_*") { 7200 } else { 1500 }) }
    if ($mode) { $args.Mode = $mode }
    if ($noquit) { $args.NoQuit = $true }
    & $r @args | Out-Null
    $lines = Select-String -Path (Join-Path $logs "$name.log") -Pattern "SameShoreTest\] (FAIL|ALL|\d+ CHECK)|VALIDATION|error CS|BUILD FAILED|QA PCVR build|QA APK build|Exception:" | ForEach-Object { $_.Line }
    "== $name" | Add-Content $summary
    $lines | Add-Content $summary
    Copy-Item (Join-Path $proj "Logs\SameShoreSmokeTest.txt") (Join-Path $proj "Logs\Test_$name.txt") -ErrorAction SilentlyContinue
}

Step "build_scene" "SameShore.EditorTools.SameShoreSceneBuilder.BuildBatch" $null $false
if (-not $SkipTests) {
    Step "test_qa" "SameShore.EditorTools.SameShoreSmokeTest.Run" "qa" $true
    Step "test_late" "SameShore.EditorTools.SameShoreSmokeTest.Run" "late" $true
    Step "test_turtle" "SameShore.EditorTools.SameShoreSmokeTest.Run" "turtle" $true
    Step "test_human" "SameShore.EditorTools.SameShoreSmokeTest.Run" "human" $true
    Step "test_skip" "SameShore.EditorTools.SameShoreSmokeTest.Run" "skip" $true
}
Step "build_pcvr" "SameShore.EditorTools.QABuild.BuildPcvrBatch" $null $false
if ($Apk) { Step "build_apk" "SameShore.EditorTools.QABuild.BuildApkBatch" $null $false }
Get-Content $summary
