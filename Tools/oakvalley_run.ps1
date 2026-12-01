# Build the Sleeping Oak Valley greybox and/or run the route bot.
#   .\Tools\oakvalley_run.ps1 build          -> rebuild scene + review map
#   .\Tools\oakvalley_run.ps1 bot A|B|C      -> route bot (GD_TIMESCALE env, default 2)
param([string]$what = "build", [string]$route = "A")
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.66f1\Editor\Unity.exe'
$proj = 'D:\Projects\GnomesDay'
if ($what -eq "build") {
    & $unity -batchmode -projectPath $proj -executeMethod GnomesDay.Editor.TrailBuilder.BuildOakValleyBatch -logFile "$proj\Logs\oakvalley.log" | Out-Null
    "build exit $LASTEXITCODE"
    Select-String -Path "$proj\Logs\oakvalley.log" -Pattern 'error CS|OakValley:|Oak valley built|Exception' | Select-Object -First 60 | ForEach-Object Line
    python "$proj\Tools\oakvalley_map.py" "$proj\Screenshots\oakvalley"
}
elseif ($what -eq "bot") {
    $env:GD_ROUTE = $route
    & $unity -batchmode -projectPath $proj -executeMethod GnomesDay.Editor.OakValleyBotTest.Run -logFile "$proj\Logs\oakbot_$route.log" | Out-Null
    "bot $route exit $LASTEXITCODE"
    Get-Content "$proj\Screenshots\oakvalley\bot_route_$route.txt" -ErrorAction SilentlyContinue
}
