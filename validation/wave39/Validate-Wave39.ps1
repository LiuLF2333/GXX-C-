param(
    [string[]]$Task
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$waveRoot = $PSScriptRoot
$taskDirectories = @(
    Get-ChildItem -LiteralPath $waveRoot -Directory |
        Where-Object { $_.Name -match '^\d{3}$' } |
        Sort-Object Name
)

if ($Task.Count -gt 0) {
    $requestedTasks = @(
        $Task |
            ForEach-Object { $_ -split '[,\s]+' } |
            Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
            ForEach-Object { $_.Trim().PadLeft(3, '0') } |
            Select-Object -Unique
    )
    $selectedTasks = @(
        $requestedTasks
    )
    $taskDirectories = @(
        $taskDirectories |
            Where-Object { $selectedTasks -contains $_.Name }
    )
}
else {
    $requestedTasks = @()
}

if ($taskDirectories.Count -eq 0) {
    throw 'No Wave 39 task projects were found.'
}

$results = [System.Collections.Generic.List[object]]::new()

Push-Location $repositoryRoot
try {
    foreach ($directory in $taskDirectories) {
        $projects = @(
            Get-ChildItem -LiteralPath $directory.FullName -Filter '*.csproj' -File |
                Sort-Object Name
        )
        if ($projects.Count -ne 1) {
            throw "Wave 39 task $($directory.Name) must contain exactly one csproj; found $($projects.Count)."
        }

        $project = $projects[0].FullName
        $relativeProject = [IO.Path]::GetRelativePath($repositoryRoot, $project).Replace('\', '/')
        $stopwatch = [Diagnostics.Stopwatch]::StartNew()
        Write-Host "== Wave 39 / $($directory.Name): $relativeProject =="
        & dotnet run `
            --project $relativeProject `
            --configuration Release `
            -p:NuGetAudit=false `
            -p:TreatWarningsAsErrors=true
        $exitCode = $LASTEXITCODE
        $stopwatch.Stop()
        $results.Add([pscustomobject]@{
            task = $directory.Name
            project = $relativeProject
            exitCode = $exitCode
            durationSeconds = [Math]::Round($stopwatch.Elapsed.TotalSeconds, 3)
        })
        if ($exitCode -ne 0) {
            throw "Wave 39 task $($directory.Name) failed with exit code $exitCode."
        }
    }

    Write-Host "Wave 39 focused checks passed: $($results.Count) task(s)."
}
finally {
    $summaryPath = Join-Path $waveRoot 'wave39-validation-summary.json'
    $summary = [pscustomobject]@{
        generatedAtUtc = [DateTime]::UtcNow.ToString('o')
        requestedTasks = @($requestedTasks)
        taskCount = $results.Count
        allPassed = ($results.Count -gt 0 -and @($results | Where-Object { $_.exitCode -ne 0 }).Count -eq 0)
        results = @($results)
    }
    $summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $summaryPath -Encoding utf8
    Pop-Location
}
