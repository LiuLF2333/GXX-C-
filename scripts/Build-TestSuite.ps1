#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [switch]$NoRestore,
    [switch]$SkipSmoke
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not $IsWindows) { throw 'This test suite requires Windows and the .NET 10 Windows Desktop SDK.' }
$portRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $portRoot ('artifacts/test-suite-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
}
$suiteRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $suiteRoot) {
    throw "Use a new output directory so older binaries cannot enter this test suite: $suiteRoot"
}
[void][IO.Directory]::CreateDirectory($suiteRoot)
$logRoot = Join-Path $suiteRoot 'logs'
[void][IO.Directory]::CreateDirectory($logRoot)
$dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop).Source
$steps = [Collections.Generic.List[object]]::new()
$statusPath = Join-Path $suiteRoot 'run-status.json'
$status = [ordered]@{
    schemaVersion = 1
    startedUtc = [DateTime]::UtcNow.ToString('O')
    completedUtc = $null
    state = 'Running'
    sourceRoot = $portRoot
    outputRoot = $suiteRoot
    smokeRequested = -not $SkipSmoke.IsPresent
    playableGameStack = $false
    steps = $steps
}

function Save-Status {
    $status | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $statusPath -Encoding utf8
}

function Invoke-DotnetStep {
    param([string]$Name, [string[]]$ToolArguments, [int]$TimeoutSeconds = 1200)
    $logPath = Join-Path $logRoot ($Name + '.log')
    $record = [ordered]@{
        name = $Name
        arguments = $ToolArguments
        startedUtc = [DateTime]::UtcNow.ToString('O')
        state = 'Running'
        exitCode = $null
        log = 'logs/' + $Name + '.log'
    }
    $steps.Add($record)
    Save-Status
    Write-Host "[$Name] running..."
    $startInfo = [Diagnostics.ProcessStartInfo]::new($dotnet)
    $startInfo.WorkingDirectory = $portRoot
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($argument in $ToolArguments) { $startInfo.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            $process.Kill($true)
            $process.WaitForExit()
            $record.state = 'TimedOut'
        } else {
            $record.exitCode = $process.ExitCode
            $record.state = if ($process.ExitCode -eq 0) { 'Passed' } else { 'Failed' }
        }
        [IO.File]::WriteAllText($logPath, $stdout.GetAwaiter().GetResult() + [Environment]::NewLine + $stderr.GetAwaiter().GetResult())
        if ($record.state -ne 'Passed') { throw "$Name $($record.state); see $logPath" }
        Write-Host "[$Name] passed"
    } catch {
        if ($record.state -eq 'Running') { $record.state = 'Failed' }
        throw
    } finally {
        $process.Dispose()
        Save-Status
    }
}

# This is an explicit application allow-list. Never discover/build all csproj files:
# ClientBass, BASS/MemoryModule and the quarantined checker remain excluded.
$apps = @(
    @{ name = 'Launcher'; assembly = 'Launcher.App'; purpose = 'Launcher UI; requires deployment settings and game assets.' },
    @{ name = 'DBServer'; assembly = 'GameOfGeeM2.DBServer'; purpose = 'SQLite role-database local test UI; not the complete DB deployment.' },
    @{ name = 'GameCenter'; assembly = 'GameCenter.App'; purpose = 'Configuration, backup and child-process UI; service readiness is separate.' },
    @{ name = 'LoginGate'; assembly = 'GameOfGeeM2.LoginGate'; purpose = 'Local TCP login gateway; use --local --config <path>.' },
    @{ name = 'LoginSrv'; assembly = 'GameOfGeeM2.LoginSrv'; purpose = 'SQLite login/Gate/MAS local host; use an isolated --local-test-root.' },
    @{ name = 'SelGate'; assembly = 'SelGate.App'; purpose = 'Character-selection TCP relay; requires a reachable upstream.' },
    @{ name = 'RunGate'; assembly = 'RunGate.App'; purpose = 'M2 control-link test dashboard; --self-test-m2-link runs loopback.' },
    @{ name = 'LogDataServer'; assembly = 'GameOfGeeM2.LogDataServer'; purpose = 'UDP log writer and authenticated TCP query host.' },
    @{ name = 'TcpListServer'; assembly = 'TcpListServer.App'; purpose = 'Local list-server UI; requires Setup.ini and file-list assets.' },
    @{ name = 'ClientHostReadiness'; assembly = 'ClientHostReadiness.App'; purpose = 'Client host diagnostic only; currently exits nonzero for missing hosts.' }
)

try {
    Save-Status
    Invoke-DotnetStep -Name 'sdk' -ToolArguments @('--version')
    $buildArguments = @('build', 'GameOfGeeM2.CSharpApps.sln', '-c', 'Release', '-m:1',
        '-p:TreatWarningsAsErrors=true', '-p:UseSharedCompilation=false', '-p:BuildInParallel=false')
    if ($NoRestore) { $buildArguments += '--no-restore' }
    Invoke-DotnetStep -Name 'apps-build' -ToolArguments $buildArguments
    $auditArguments = @('build', 'StagedAudit.csproj', '-t:Rebuild', '-c', 'Release', '-m:1',
        '-p:TreatWarningsAsErrors=false', '-p:UseSharedCompilation=false', '-p:BuildInParallel=false')
    if ($NoRestore) { $auditArguments += '--no-restore' }
    Invoke-DotnetStep -Name 'full-source-audit' -ToolArguments $auditArguments

    if (-not $SkipSmoke) {
        $checks = [ordered]@{
            'login-stack' = 'validation/wave25/login_stack/LoginStack.EndToEnd.Check.csproj'
            'login-gate' = 'validation/wave25/login_gate_loopback/LoginGate.Loopback.Check.csproj'
            'login-srv' = 'validation/wave25/loginsrv_gate/LoginSrv.Gate.Check.csproj'
            'selgate' = 'validation/wave25/selgate_loopback/SelGate.Runtime.Loopback.Check.csproj'
            'logdata' = 'validation/wave25/logdata_runtime/LogData.Runtime.Check.csproj'
            'client-diagnostic' = 'validation/client_host_readiness/ClientHostReadiness.Check.csproj'
        }
        foreach ($check in $checks.GetEnumerator()) {
            $runArguments = @('run', '--project', $check.Value, '-c', 'Release',
                '-p:UseSharedCompilation=false', '-p:BuildInParallel=false')
            if ($NoRestore) { $runArguments += '--no-restore' }
            Invoke-DotnetStep -Name $check.Key -ToolArguments $runArguments -TimeoutSeconds 300
        }
        Invoke-DotnetStep -Name 'gamecenter-config' -ToolArguments @('run', '--project',
            'apps/GameCenter/GameCenter.App.csproj', '-c', 'Release', '--no-build', '--',
            '--check-config', 'validation/wave25/gamecenter_app/Config.smoke.ini') -TimeoutSeconds 120
        Invoke-DotnetStep -Name 'rungate-link' -ToolArguments @('run', '--project',
            'apps/RunGate/RunGate.App.csproj', '-c', 'Release', '--no-build', '--', '--self-test-m2-link') -TimeoutSeconds 120
        $waveChecks = foreach ($wave in @('wave26', 'wave27')) {
            Get-ChildItem -LiteralPath (Join-Path $portRoot "validation/$wave") -Filter '*.csproj' -File -Recurse -ErrorAction SilentlyContinue
        }
        foreach ($project in $waveChecks) {
            $relativeProject = $project.FullName.Substring($portRoot.Length).TrimStart('\', '/')
            $waveName = Split-Path (Split-Path (Split-Path $project.FullName -Parent) -Parent) -Leaf
            $checkName = $waveName + '-' + $project.BaseName
            $arguments = @('run', '--project', $relativeProject, '-c', 'Release',
                '-p:UseSharedCompilation=false', '-p:BuildInParallel=false')
            if ($NoRestore) { $arguments += '--no-restore' }
            Invoke-DotnetStep -Name $checkName -ToolArguments $arguments -TimeoutSeconds 300
        }
    }

    $inventory = [Collections.Generic.List[object]]::new()
    $docsDirectory = Join-Path $suiteRoot 'docs'
    [void][IO.Directory]::CreateDirectory($docsDirectory)
    Copy-Item -LiteralPath (Join-Path $portRoot 'apps/README.md') -Destination (Join-Path $docsDirectory 'apps.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave25/gamecenter_app/Config.smoke.ini') -Destination (Join-Path $docsDirectory 'GameCenter.Config.validation.ini')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave26/npc_parser/README.md') -Destination (Join-Path $docsDirectory 'NpcScriptParser.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave26/npc_execution/README.md') -Destination (Join-Path $docsDirectory 'NpcScriptExecutor.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave27/m2_verify_code/README.md') -Destination (Join-Path $docsDirectory 'M2VerifyCode.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave27/npc_literal_compiler/README.md') -Destination (Join-Path $docsDirectory 'NpcLiteralCommands.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave27/finalize_cl_event_tactor/README.md') -Destination (Join-Path $docsDirectory 'ClientResourceCleanup.md')
    Copy-Item -LiteralPath (Join-Path $portRoot 'validation/wave27/finalize_herb_uib/README.md') -Destination (Join-Path $docsDirectory 'UibResourceCleanup.md')
    @'
# DBServer 本机测试宿主

这是使用 SQLite 角色数据库的本机测试宿主。请给它一个独立测试数据库，避免指向已有部署数据。

```powershell
$env:GXX_DBSERVER_SQLITE = Join-Path $PWD 'test-roles.db'
.\DBServer\GameOfGeeM2.DBServer.exe
```

服务端口和网关端口默认分别为 6000、5100；可用 `GXX_DBSERVER_PORT` 和 `GXX_DBSERVER_GATE_PORT` 修改。listener 绑定所有接口，但测试宿主只授权 loopback peer；请用于本机测试，不要当作生产服务部署。

该 SQLite shell 不提供完整 DataSaveDB/GameCenter/provider 部署组合。
'@ | Set-Content -LiteralPath (Join-Path $docsDirectory 'DBServer.md') -Encoding utf8
    @'
# Launcher

双击 `Launcher.App.exe` 可启动当前迁移的 Launcher 窗体。测试请配置独立的客户端资产目录、配置文件和网络目标；本包不包含游戏资源或服务端数据。

Launcher 项目当前是界面与行为切片的可构建入口，不代表完整下载、校验和更新部署链路已经接通。
'@ | Set-Content -LiteralPath (Join-Path $docsDirectory 'Launcher.md') -Encoding utf8
    foreach ($app in $apps) {
        $destination = Join-Path $suiteRoot $app.name
        Invoke-DotnetStep -Name ('package-' + $app.name) -ToolArguments @('publish',
            "apps/$($app.name)/$($app.name).App.csproj", '-c', 'Release', '-r', 'win-x64',
            '--self-contained', 'false', '-p:TreatWarningsAsErrors=true',
            '-p:UseSharedCompilation=false', '-p:BuildInParallel=false',
            '-p:DebugSymbols=false', '-p:DebugType=None', '-o', $destination)
        $executable = Join-Path $destination ($app.assembly + '.exe')
        if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
            throw "Published app has no expected executable: $executable"
        }
        $appReadme = Join-Path $portRoot "apps/$($app.name)/README.md"
        if (Test-Path -LiteralPath $appReadme -PathType Leaf) {
            Copy-Item -LiteralPath $appReadme -Destination (Join-Path $docsDirectory ($app.name + '.md'))
        }
        $inventory.Add([ordered]@{
            name = $app.name
            executable = $app.name + '/' + $app.assembly + '.exe'
            sha256 = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash
            purpose = $app.purpose
        })
    }
    $forbiddenPatterns = @('ClientBass', 'ProjectAudit', 'MemoryModule', 'bass\.dll$')
    $forbidden = Get-ChildItem -LiteralPath $suiteRoot -File -Recurse | Where-Object {
        $fileName = $_.Name
        foreach ($pattern in $forbiddenPatterns) { if ($fileName -match $pattern) { return $true } }
        return $false
    }
    if ($forbidden) { throw ('Unsafe or excluded payload found in the test package: ' + (($forbidden | ForEach-Object FullName) -join ', ')) }
    [ordered]@{
        schemaVersion = 1
        generatedUtc = [DateTime]::UtcNow.ToString('O')
        runtime = '.NET 10 Windows Desktop Runtime (win-x64, framework dependent)'
        runtimeIdentifier = 'win-x64'
        playableGameStack = $false
        smokePassed = -not $SkipSmoke.IsPresent
        applications = $inventory
        missing = @('Full M2Server application composition', 'Playable Client-HGE renderer/scene/audio host',
            'Complete NPC interpreter with real game state', 'Delphi native-object plugin bridge')
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $suiteRoot 'applications.json') -Encoding utf8

    @'
# C# 本机测试包

每个子目录是一套独立的 Windows x64 Release 程序，依赖 Windows 的 .NET 10 桌面运行时。
入口与用途见 applications.json，构建/冒烟结果见 run-status.json，详细输出在 logs/。

可以打开 Launcher、GameCenter、TcpListServer 的 EXE 检查界面；需要它们各自的配置和数据。GameCenter 的 `docs/GameCenter.Config.validation.ini` 仅用于已通过的配置读取检查。
DBServer 是仅给 loopback peer 授权的 SQLite 角色数据库测试界面；它的 listener 绑定所有接口，测试前请阅读 docs/DBServer.md 并设置独立数据库路径。

在 PowerShell 中可独立测试登录服务器（会在本测试包新建 local-login 数据，不接触现有部署）：

```powershell
.\LoginSrv\GameOfGeeM2.LoginSrv.exe --local-test-root .\local-login --seed-account testuser --seed-password pass123
```

RunGate 的控制链路自动测试：

```powershell
.\RunGate\RunGate.App.exe --self-test-m2-link
```

登录网关、选角网关、日志服务器需要对应的 INI 和上游服务，详细参数见包内 docs/ 下的程序说明。NPC 脚本解析、字面值编译与执行子集说明见 docs/NpcScriptParser.md、docs/NpcLiteralCommands.md、docs/NpcScriptExecutor.md；M2 验证码绘图策略见 docs/M2VerifyCode.md。
ClientHostReadiness 是缺失宿主诊断，当前非零退出码表示客户端还不能实际进入游戏。

本包已编译当前 10 个应用目标；完整 M2Server 与可玩 Client-HGE 尚未提供。NPC 明文脚本的迁移子集也不能替代完整游戏脚本与宿主。
ClientBass、BASS、MemoryModule 和火绒隔离的 ProjectAudit 检查器不在此包中。
'@ | Set-Content -LiteralPath (Join-Path $suiteRoot '开始测试.md') -Encoding utf8
    $status.state = 'Passed'
    Write-Host "Test suite ready: $suiteRoot"
} catch {
    $status.state = 'Failed'
    throw
} finally {
    $status.completedUtc = [DateTime]::UtcNow.ToString('O')
    Save-Status
}
