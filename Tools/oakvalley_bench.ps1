param([string]$scene = 'SleepingOakValley')
# Player build + GDBenchmark on the Sleeping Oak Valley (1920x1080): eye-level shots + FPS per view.
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.66f1\Editor\Unity.exe'
$proj = 'D:\Projects\GnomesDay'
$env:GD_BUILD_DIR = "$proj\Builds\OakBench"
& $unity -batchmode -projectPath $proj -executeMethod GnomesDay.Editor.BenchBuild.Run -logFile "$proj\Logs\oakbench_build.log" | Out-Null
"bench build exit $LASTEXITCODE"
Select-String -Path "$proj\Logs\oakbench_build.log" -Pattern 'Gnomes Day build:|error CS' | Select-Object -First 5 | ForEach-Object Line
$out = "$proj\Screenshots\oakvalley\bench"
New-Item -ItemType Directory -Force $out | Out-Null
$p = Start-Process -FilePath "$proj\Builds\OakBench\GnomesDay.exe" -ArgumentList "-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -gdbench $scene -gdout `"$out`"" -PassThru
if (-not $p.WaitForExit(600000)) { $p.Kill(); "bench TIMEOUT" }
Get-Content "$out\${scene}_bench.txt" -ErrorAction SilentlyContinue
$p = Start-Process -FilePath "$proj\Builds\OakBench\GnomesDay.exe" -ArgumentList "-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -gdbench $scene -gdnight -gdout `"$out`"" -PassThru
if (-not $p.WaitForExit(600000)) { $p.Kill(); "night bench TIMEOUT" }
Get-Content "$out\${scene}_night_bench.txt" -ErrorAction SilentlyContinue | Select-Object -Last 1
