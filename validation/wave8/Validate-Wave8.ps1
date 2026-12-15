param([ValidateRange(1,12)][int]$ThrottleLimit = 4)
$ErrorActionPreference = 'Stop'
$validationRoot = $PSScriptRoot
$portRoot = Split-Path $validationRoot -Parent
$reportRoot = Join-Path $validationRoot 'results'
New-Item -ItemType Directory -Force -Path $reportRoot | Out-Null
$projects = @(Get-ChildItem -LiteralPath $validationRoot -Recurse -Filter '*.csproj' |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|results)\\' } | Sort-Object FullName -Unique)
$startedUtc = [DateTime]::UtcNow
$results = @($projects | ForEach-Object -Parallel {
    $project = $_.FullName
    $relative = [IO.Path]::GetRelativePath($using:portRoot, $project)
    $log = Join-Path $using:reportRoot (($relative -replace '[^a-zA-Z0-9._-]','_') + '.log')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $build = & dotnet build $project -warnaserror --nologo -v:quiet '-p:DefaultItemExcludes=**/obj/**' 2>&1
    $buildExit = $LASTEXITCODE
    $build | Set-Content -LiteralPath $log -Encoding utf8
    $runExit = $null
    if ($buildExit -eq 0) {
        $run = & dotnet run --project $project --no-build --no-restore 2>&1
        $runExit = $LASTEXITCODE
        $run | Add-Content -LiteralPath $log -Encoding utf8
    }
    $timer.Stop()
    [pscustomobject]@{ Project=$relative; BuildExit=$buildExit; RunExit=$runExit;
        Passed=($buildExit -eq 0 -and $runExit -eq 0); Seconds=[Math]::Round($timer.Elapsed.TotalSeconds,2);
        Log=[IO.Path]::GetRelativePath($using:portRoot,$log) }
} -ThrottleLimit $ThrottleLimit) | Sort-Object Project
$summary = [ordered]@{ StartedUtc=$startedUtc.ToString('o'); FinishedUtc=[DateTime]::UtcNow.ToString('o');
    ProjectCount=$results.Count; Passed=@($results|Where-Object Passed).Count;
    Failed=@($results|Where-Object {-not $_.Passed}).Count; Results=$results }
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $reportRoot 'wave8-summary.json') -Encoding utf8
$results | Where-Object {-not $_.Passed} | Format-Table Project,BuildExit,RunExit
"Projects: $($summary.ProjectCount); passed: $($summary.Passed); failed: $($summary.Failed)"
if($summary.Failed -gt 0){exit 1}
