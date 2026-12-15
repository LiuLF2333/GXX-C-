param(
    [ValidateRange(1, 16)][int]$ThrottleLimit = 6,
    [switch]$IncludePriorHandlers
)

$ErrorActionPreference = 'Stop'
$validationRoot = Split-Path $PSScriptRoot -Parent
$portRoot = Split-Path $validationRoot -Parent
$reportRoot = Join-Path $PSScriptRoot 'results'
New-Item -ItemType Directory -Force -Path $reportRoot | Out-Null
$groups = @('m2engine_slices', 'client_slices', 'gamecenter_slices', 'rungate_slices', 'dbserver_slices', 'm2engine_wave5_039')
$projects = @(
    foreach ($group in $groups) {
        $groupPath = Join-Path $validationRoot $group
        if (Test-Path -LiteralPath $groupPath) {
            Get-ChildItem -LiteralPath $groupPath -Recurse -Filter '*.csproj' |
                Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }
        }
    }
    Get-ChildItem -LiteralPath (Join-Path $validationRoot 'makegamelogin_fragments') -Directory |
        Where-Object { $IncludePriorHandlers -or [int]$_.Name -ge 101 } |
        ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Filter '*.csproj' }
) | Sort-Object -Property FullName -Unique

$startedUtc = [DateTime]::UtcNow
$results = @($projects | ForEach-Object -Parallel {
    $project = $_.FullName
    $relative = [IO.Path]::GetRelativePath($using:portRoot, $project)
    $logName = ($relative -replace '[^a-zA-Z0-9._-]', '_') + '.log'
    $logPath = Join-Path $using:reportRoot $logName
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $buildOutput = & dotnet build $project -warnaserror --nologo -v:quiet 2>&1
    $buildExit = $LASTEXITCODE
    $buildOutput | Set-Content -LiteralPath $logPath -Encoding utf8
    $runExit = $null
    if ($buildExit -eq 0) {
        $runOutput = & dotnet run --project $project --no-build --no-restore 2>&1
        $runExit = $LASTEXITCODE
        $runOutput | Add-Content -LiteralPath $logPath -Encoding utf8
    }
    $timer.Stop()
    [pscustomobject]@{
        Project = $relative
        BuildExit = $buildExit
        RunExit = $runExit
        Passed = ($buildExit -eq 0 -and $runExit -eq 0)
        Seconds = [Math]::Round($timer.Elapsed.TotalSeconds, 2)
        Log = [IO.Path]::GetRelativePath($using:portRoot, $logPath)
    }
} -ThrottleLimit $ThrottleLimit) | Sort-Object Project

$report = [ordered]@{
    StartedUtc = $startedUtc.ToString('o')
    FinishedUtc = [DateTime]::UtcNow.ToString('o')
    IncludePriorHandlers = [bool]$IncludePriorHandlers
    ProjectCount = $results.Count
    Passed = @($results | Where-Object Passed).Count
    Failed = @($results | Where-Object { -not $_.Passed }).Count
    Results = $results
}
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $reportRoot 'summary.json') -Encoding utf8
$results | Where-Object { -not $_.Passed } | Format-Table Project, BuildExit, RunExit
Write-Output ('Projects: {0}; passed: {1}; failed: {2}' -f $report.ProjectCount, $report.Passed, $report.Failed)
if ($report.Failed -gt 0) { exit 1 }
