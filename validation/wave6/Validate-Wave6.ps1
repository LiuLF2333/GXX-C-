param([ValidateRange(1,12)][int]$ThrottleLimit = 6)
$ErrorActionPreference = 'Stop'
$portRoot = Split-Path $PSScriptRoot -Parent
$reportRoot = Join-Path $PSScriptRoot 'results'
New-Item -ItemType Directory -Force $reportRoot | Out-Null
$projects = @(
    Get-ChildItem $PSScriptRoot -Recurse -Filter '*.csproj' |
        Where-Object { $_.FullName -notmatch '\\(bin|obj|results)\\' }
    Get-ChildItem (Join-Path (Split-Path $PSScriptRoot -Parent) 'client_slices') -Directory -Filter 'wave6_*' |
        ForEach-Object { Get-ChildItem $_.FullName -Recurse -Filter '*.csproj' |
            Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } }
) | Sort-Object FullName -Unique
$started = [DateTime]::UtcNow
$results = @($projects | ForEach-Object -Parallel {
    $project = $_.FullName
    $relative = [IO.Path]::GetRelativePath($using:portRoot, $project)
    $log = Join-Path $using:reportRoot (($relative -replace '[^a-zA-Z0-9._-]','_') + '.log')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $build = & dotnet build $project -warnaserror --nologo -v:quiet 2>&1
    $buildCode = $LASTEXITCODE
    $build | Set-Content $log -Encoding utf8
    $runCode = $null
    if ($buildCode -eq 0) {
        $run = & dotnet run --project $project --no-build --no-restore 2>&1
        $runCode = $LASTEXITCODE
        $run | Add-Content $log -Encoding utf8
    }
    $timer.Stop()
    [pscustomobject]@{ Project=$relative; BuildExit=$buildCode; RunExit=$runCode;
        Passed=($buildCode -eq 0 -and $runCode -eq 0); Seconds=[Math]::Round($timer.Elapsed.TotalSeconds,2);
        Log=[IO.Path]::GetRelativePath($using:portRoot,$log) }
} -ThrottleLimit $ThrottleLimit) | Sort-Object Project
$summary = [ordered]@{ StartedUtc=$started.ToString('o'); FinishedUtc=[DateTime]::UtcNow.ToString('o');
    ProjectCount=$results.Count; Passed=@($results|Where-Object Passed).Count;
    Failed=@($results|Where-Object {-not $_.Passed}).Count; Results=$results }
$summary | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $reportRoot 'wave6-summary.json') -Encoding utf8
$results | Where-Object {-not $_.Passed} | Format-Table Project,BuildExit,RunExit
"Projects: $($summary.ProjectCount); passed: $($summary.Passed); failed: $($summary.Failed)"
if($summary.Failed -gt 0){exit 1}
