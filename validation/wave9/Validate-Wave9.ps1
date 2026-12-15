param(
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$validationRoot = (Resolve-Path $PSScriptRoot).Path
$projectPaths = @(
    Get-ChildItem -LiteralPath $validationRoot -Recurse -Filter *.csproj -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        ForEach-Object { $_.FullName }
)

# Wave9/005 was initially created under GameOfGeeM2/validation; include it until
# all wave checks share one location.
$gameRoot = (Resolve-Path (Join-Path $validationRoot '..\..\..')).Path
$external005 = Join-Path $gameRoot 'validation\wave9\005\VerifyCodeNoise.Check.csproj'
if (Test-Path -LiteralPath $external005) {
    $projectPaths += (Resolve-Path -LiteralPath $external005).Path
}

$projectPaths = @($projectPaths | Sort-Object -Unique)
$results = [System.Collections.Generic.List[object]]::new()
for ($index = 0; $index -lt $projectPaths.Count; $index++) {
    $projectPath = $projectPaths[$index]
    $label = [System.IO.Path]::GetRelativePath($gameRoot, $projectPath)
    Write-Host "[$($index + 1)/$($projectPaths.Count)] $label"

    $arguments = @('run', '--project', $projectPath, '--configuration', 'Release', '-p:TreatWarningsAsErrors=true')
    if ($NoRestore) { $arguments += '--no-restore' }
    $output = & dotnet @arguments 2>&1
    $exitCode = $LASTEXITCODE
    if ($exitCode -eq 0) {
        Write-Host '  PASS'
    }
    else {
        Write-Host "  FAIL (exit $exitCode)"
        $output | ForEach-Object { Write-Host "    $_" }
    }

    $results.Add([pscustomobject]@{
        project = $label
        status = if ($exitCode -eq 0) { 'passed' } else { 'failed' }
        exitCode = $exitCode
        output = (@($output | ForEach-Object { $_.ToString() }) -join "`n")
    })
}

$passed = @($results | Where-Object status -eq 'passed').Count
$failed = $results.Count - $passed
$summary = [pscustomobject]@{
    generatedAt = [DateTime]::UtcNow.ToString('o')
    projects = $results.Count
    passed = $passed
    failed = $failed
    results = @($results)
}
$resultsDirectory = Join-Path $validationRoot 'results'
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null
$summaryPath = Join-Path $resultsDirectory 'wave9-validation-summary.json'
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $summaryPath -Encoding utf8
Write-Host "Wave9 validation: $passed passed, $failed failed. Summary: $summaryPath"
if ($failed -gt 0) { exit 1 }
