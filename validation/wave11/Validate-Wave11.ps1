$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $PSScriptRoot).Path
$manifestPath = Join-Path $root 'audit-assignments.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$assigned = @($manifest.tasks | ForEach-Object { $_.files })
$sources = @($assigned | ForEach-Object { $_.source })
$uniqueSources = @($sources | Sort-Object -Unique)
if ($sources.Count -ne $manifest.sourceFiles -or $uniqueSources.Count -ne $sources.Count) {
    throw "Wave11 manifest mismatch: declared $($manifest.sourceFiles), mapped $($sources.Count), unique $($uniqueSources.Count)."
}

$projects = @(
    Get-ChildItem -LiteralPath $root -Recurse -Filter *.csproj -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        Sort-Object FullName
)
$results = [System.Collections.Generic.List[object]]::new()
for ($index = 0; $index -lt $projects.Count; $index++) {
    $project = $projects[$index]
    $relative = [System.IO.Path]::GetRelativePath($root, $project.FullName)
    Write-Host "[$($index + 1)/$($projects.Count)] $relative"
    $output = & dotnet run --project $project.FullName --configuration Release -p:TreatWarningsAsErrors=true --no-restore 2>&1
    $code = $LASTEXITCODE
    if ($code -eq 0) { Write-Host '  PASS' }
    else {
        Write-Host "  FAIL (exit $code)"
        $output | ForEach-Object { Write-Host "    $_" }
    }
    $results.Add([pscustomobject]@{
        project = $relative
        status = if ($code -eq 0) { 'passed' } else { 'failed' }
        exitCode = $code
        output = (@($output | ForEach-Object { $_.ToString() }) -join "`n")
    })
}

$passed = @($results | Where-Object status -eq 'passed').Count
$failed = $results.Count - $passed
$summary = [pscustomobject]@{
    generatedAt = [DateTime]::UtcNow.ToString('o')
    assignedSourceFiles = $sources.Count
    uniqueSourceFiles = $uniqueSources.Count
    populatedTasks = @($manifest.tasks | Where-Object { $_.files.Count -gt 0 }).Count
    emptyTasks = @($manifest.tasks | Where-Object { $_.files.Count -eq 0 }).Count
    validationProjects = $results.Count
    passed = $passed
    failed = $failed
    results = @($results)
}
$summaryPath = Join-Path $root 'wave11-validation-summary.json'
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $summaryPath -Encoding utf8
Write-Host "Wave11 validation: $passed passed, $failed failed. Summary: $summaryPath"
if ($failed -gt 0) { exit 1 }
