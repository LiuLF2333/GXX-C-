using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

string gameRoot = FindGameRoot();
ValidateFireDragon(gameRoot);
ValidateActionSpeed(gameRoot);
ValidateAttackSabukWall(gameRoot);
ValidateAttackSabukWallPrepareState();
ValidateCastleManage(gameRoot);
ValidateClientModules(gameRoot);
Console.WriteLine("Wave13 manifest task 043 checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "FireDragon.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void ValidateFireDragon(string root)
{
    string source = Read(root, "M2Engine/FireDragon.pas");
    string port = Read(root, "CSharpPort/staged/M2Engine/FireDragon.cs");
    Check(source.Contains("m_nViewRange - 2", StringComparison.Ordinal) &&
          port.Contains("CheckAttackTarget(ViewRange - 2)", StringComparison.Ordinal),
        "FireDragon boss keeps its reduced attack-target radius");
    Check(source.Contains("MyGetTickCount - m_dwLightTick > 10000", StringComparison.Ordinal) &&
          port.Contains("Elapsed(Host.GetTickCount(), LightTick) > 10_000", StringComparison.Ordinal),
        "FireDragon boss coordinates guard lighting on the source interval");
    Check(source.Contains("m_dwLightTime := 2500", StringComparison.Ordinal) &&
          source.Contains("ET_FIREDRAGON, 4000, 0", StringComparison.Ordinal) &&
          port.Contains("LightDuration = 2_500", StringComparison.Ordinal) &&
          port.Contains("FireDragonMessages.FireDragonEvent, 4_000, 0", StringComparison.Ordinal),
        "FireDragon guard keeps its source light duration and fire-event lifetime");
    Check(source.Contains("MagBigExplosion(nPower, nX, nY, 1)", StringComparison.Ordinal) &&
          port.Contains("MagBigExplosion(power, x, y, 1)", StringComparison.Ordinal),
        "FireDragon guard applies configured one-tile attacks");
    Check(Regex.IsMatch(source, @"MagBigExplosion\(nPower, m_TargetCret\.m_nCurrX, m_TargetCret\.m_nCurrY, 3\);\s+SendRefMsg\(RM_LIGHTING") &&
          Regex.IsMatch(port, @"MagBigExplosion\(power, target\.X, target\.Y, 3\);\s+SendActorReferenceMessage\(FireDragonMessages\.Lighting"),
        "FireDragon sends the lighting message after the fire ring regardless of hit count");
}

static void ValidateActionSpeed(string root)
{
    string source = Read(root, "M2Engine/Forms/ActionSpeedConfig.pas");
    string port = Read(root, "CSharpPort/staged/M2Engine/Forms/ActionSpeedConfig.cs");
    foreach ((string sourceValue, string portValue, string label) in new[]
    {
        ("dwActionIntervalTime := 400", "ActionIntervalTime = 400", "action interval"),
        ("dwRunLongHitIntervalTime := 800", "RunLongHitIntervalTime = 800", "run-long-hit interval"),
        ("dwRunHitIntervalTime := 800", "RunHitIntervalTime = 800", "run-hit interval"),
        ("dwWalkHitIntervalTime := 800", "WalkHitIntervalTime = 800", "walk-hit interval"),
        ("dwRunMagicIntervalTime := 900", "RunMagicIntervalTime = 900", "run-magic interval")
    })
        Check(source.Contains(sourceValue, StringComparison.Ordinal) && port.Contains(portValue, StringComparison.Ordinal),
            $"ActionSpeed keeps the Delphi default {label}");

    Check(source.Contains("Config.WriteBool('Setup', 'ControlWalkHit'", StringComparison.Ordinal) &&
          source.Contains("Config.WriteInteger('Setup', 'RunMagicIntervalTime'", StringComparison.Ordinal) &&
          port.Contains("WriteBool(Section, \"ControlWalkHit\"", StringComparison.Ordinal) &&
          port.Contains("WriteInteger(Section, \"RunMagicIntervalTime\"", StringComparison.Ordinal),
        "ActionSpeed persists the source Setup keys");
}

static void ValidateAttackSabukWall(string root)
{
    string source = Read(root, "M2Engine/Forms/AttackSabukWallConfig.pas");
    string port = Read(root, "CSharpPort/staged/M2Engine/Forms/AttackSabukWallConfig.cs");
    Check(source.Contains("CurCastle.AddAttackerInfo(Guild, AttackDate)", StringComparison.Ordinal) &&
          port.Contains("castle.AddAttackerInfo(guild, attackDate)", StringComparison.Ordinal),
        "AttackSabukWall adds each selected guild with the chosen date");
    Check(source.Contains("for I := 0 to CurCastle.m_AttackWarList.Count - 1", StringComparison.Ordinal) &&
          source.Contains("AttackerInfo.AttackDate := AttackDate", StringComparison.Ordinal) &&
          port.Contains("foreach (var attacker in castle.Attackers)", StringComparison.Ordinal) &&
          port.Contains("attacker.AttackDate = attackDate", StringComparison.Ordinal),
        "AttackSabukWall applies all-mode date edits to every attacker");
    Check(source.Contains("输入的行会不存在！", StringComparison.Ordinal) &&
          port.Contains("输入的行会不存在！", StringComparison.Ordinal) &&
          port.Contains("ButtonOK.Enabled = false", StringComparison.Ordinal),
        "AttackSabukWall preserves the invalid-guild feedback path");
}

static void ValidateAttackSabukWallPrepareState()
{
    using var form = new AttackSabukWallConfigForm(new EmptyAttackSabukWallHost());
    form.CheckBoxAll.Checked = true;
    form.ButtonOK.Enabled = false;

    form.Prepare(add: true);

    Check(form.CheckBoxAll.Checked && !form.EditGuildName.Enabled && !form.ButtonOK.Enabled,
        "AttackSabukWall repeated Prepare preserves checkbox and enabled states");
}

static void ValidateCastleManage(string root)
{
    string source = Read(root, "M2Engine/Forms/CastleManage.pas");
    string port = Read(root, "CSharpPort/staged/M2Engine/Forms/CastleManage.cs");
    Check(Regex.Matches(source, @"CurCastle\.m_sHomeMap := EditHomeMap\.Text").Count == 2 &&
          port.Contains("castle.HomeMap = _homeMap.Text; // source writes this field twice", StringComparison.Ordinal),
        "CastleManage preserves the source save assignment sequence");
    Check(source.Contains("g_CastleManager.Lock", StringComparison.Ordinal) &&
          source.Contains("g_CastleManager.UnLock", StringComparison.Ordinal) &&
          port.Contains("SnapshotCastles must enumerate under", StringComparison.Ordinal) &&
          port.Contains("manager lock", StringComparison.Ordinal),
        "CastleManage keeps castle-list snapshots inside the source lock boundary");
    Check(source.Contains("CurCastle.AddAttackerInfo(Guild, 0)", StringComparison.Ordinal) &&
          source.Contains("CurCastle.StartWar", StringComparison.Ordinal) &&
          port.Contains("castle.AddAttacker(guild, 0)", StringComparison.Ordinal) &&
          port.Contains("castle.StartWar()", StringComparison.Ordinal),
        "CastleManage adds guilds and starts war in source order");
}

static void ValidateClientModules(string root)
{
    string source = Read(root, "M2Engine/Forms/ClientModules.pas");
    string port = Read(root, "CSharpPort/staged/M2Engine/Forms/ClientModules.cs");
    string policy = Read(root, "CSharpPort/staged/M2Engine/RecoveredSlices/Wave9_033_ClientModulesTextPolicy.cs");
    Check(source.Contains("LowerCase(Trim(EditMD5.Text))", StringComparison.Ordinal) &&
          source.Contains("Trim(EditFileName.Text)", StringComparison.Ordinal) &&
          port.Contains("NormalizeAddInput(", StringComparison.Ordinal) &&
          policy.Contains("TrimDelphi(md5).ToLowerInvariant()", StringComparison.Ordinal) &&
          policy.Contains("TrimDelphi(fileName)", StringComparison.Ordinal),
        "ClientModules retains Delphi trim and lowercase input handling");
    Check(source.Contains("Length(sMD5) <> 32", StringComparison.Ordinal) &&
          port.Contains("if (md5.Length != 32)", StringComparison.Ordinal),
        "ClientModules requires a 32-character MD5");
    Check(source.Contains("g_BlackModuleList.Delete(I)", StringComparison.Ordinal) &&
          source.Contains("g_ModuleList.Delete(I)", StringComparison.Ordinal) &&
          port.Contains("IList<ClientModuleInfo> opposite", StringComparison.Ordinal) &&
          port.Contains("for (int i = opposite.Count - 1; i >= 0; i--)", StringComparison.Ordinal),
        "ClientModules removes matching hashes from the opposite list");
    Check(source.Contains("SaveClientModules();", StringComparison.Ordinal) &&
          source.Contains("SaveClientBlackModules();", StringComparison.Ordinal) &&
          port.Contains("_host.SaveWhiteModules();", StringComparison.Ordinal) &&
          port.Contains("_host.SaveBlackModules();", StringComparison.Ordinal),
        "ClientModules saves both source lists");
}

static string Read(string root, string relative) => File.ReadAllText(Path.Combine(root, relative));

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

sealed class EmptyAttackSabukWallHost : IAttackSabukWallHost
{
    public IReadOnlyList<IAttackSabukGuild> Guilds => Array.Empty<IAttackSabukGuild>();
    public IAttackSabukCastle? CurrentCastle => null;
    public IAttackSabukAttacker? SelectedAttacker => null;
    public IAttackSabukGuild? FindGuild(string guildName) => null;
    public void RefreshCastleAttackSabukWall() { }
    public void ShowMessage(string message, string caption, System.Windows.Forms.MessageBoxIcon icon) { }
}
