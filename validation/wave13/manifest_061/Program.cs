using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateManifest();
ValidateObjCustomMon();
ValidateObjDummy();
ValidateObjFireDragon();
ValidateObjGame();
ValidateObjGuard();
Console.WriteLine("Wave13 manifest task 061 checks passed.");

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name))
    .Replace("\r\n", "\n", StringComparison.Ordinal);

static void ValidateManifest()
{
    using JsonDocument document = JsonDocument.Parse(Read("audit-assignments.json"));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "061");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\ObjCustomMon.pas"] = "CSharpPort\\staged\\M2Engine\\ObjCustomMon.cs",
        ["M2Engine\\ObjDummy.pas"] = "CSharpPort\\staged\\M2Engine\\ObjDummy.cs",
        ["M2Engine\\ObjFireDragon.pas"] = "CSharpPort\\staged\\M2Engine\\ObjFireDragon.cs",
        ["M2Engine\\ObjGame.pas"] = "CSharpPort\\staged\\M2Engine\\ObjGame.cs",
        ["M2Engine\\ObjGuard.pas"] = "CSharpPort\\staged\\M2Engine\\ObjGuard.cs"
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 061 assigns its five expected Delphi units");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? candidate), $"unexpected task 061 source {source}");
        string expectedCandidate = expected[source];
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(candidates.SequenceEqual([expectedCandidate]), $"task 061 maps {source} to its exact candidate");
        string stem = Path.GetFileNameWithoutExtension(source);
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, source.Replace("M2Engine\\", "", StringComparison.Ordinal))) &&
              File.Exists(Path.Combine(AppContext.BaseDirectory, stem + ".candidate.cs")),
            $"Delphi source and staged candidate are copied for {stem}");
    }
}

static void ValidateObjCustomMon()
{
    string source = Read("ObjCustomMon.pas");
    string port = Read("ObjCustomMon.candidate.cs");
    Check(source.Contains("if (m_btRaceServer = 154) or (m_btRaceServer = RC_BOX2) or FCustomMonsterConfig.ServerBaseConfig.NoAttack then", StringComparison.Ordinal) &&
          source.Contains("m_TargetCret := nil;", StringComparison.Ordinal) &&
          port.Contains("if (Race == 154 || Race == 159 || Config.NoAttack)", StringComparison.Ordinal) &&
          port.Contains("Target = null;\n            return false;", StringComparison.Ordinal),
        "RC_BOX2 and configured no-attack monsters clear their target and exit");
    Check(source.Contains("Random(100) <= AttackConfig.AttackRate", StringComparison.Ordinal) &&
          port.Contains("_host.NextRandom(100) > attack.Rate", StringComparison.Ordinal),
        "configured attack rate retains Delphi's inclusive upper boundary");
}

static void ValidateObjDummy()
{
    string source = Read("ObjDummy.pas");
    string port = Read("ObjDummy.candidate.cs");
    Check(source.Contains("function TDummyObject.GotoPath(): Boolean;", StringComparison.Ordinal) &&
          source.Contains("Result := False;", StringComparison.Ordinal) &&
          port.Contains("public bool GotoPath() => false;", StringComparison.Ordinal),
        "disabled legacy dummy path traversal remains disabled");
    Check(source.Contains("if not m_boStart then", StringComparison.Ordinal) &&
          source.Contains("m_boStart := True;", StringComparison.Ordinal) &&
          port.Contains("if (m_boStart) return;", StringComparison.Ordinal) &&
          port.Contains("m_boStart = true;", StringComparison.Ordinal),
        "dummy start is idempotent and changes its running flag before callback");
    Check(source.Contains("if ((MyGetTickCount - m_SkillUseTick[115]) > GetMagicCD(SKILL_115))", StringComparison.Ordinal) &&
          port.Contains("if (Elapsed(now, m_SkillUseTick[115]) > GetMagicCD(SKILL_115))", StringComparison.Ordinal) &&
          source.Contains("if ((MyGetTickCount - m_SkillUseTick[113]) >= GetMagicCD(SKILL_113))", StringComparison.Ordinal) &&
          port.Contains("if (Elapsed(now, m_SkillUseTick[113]) >= GetMagicCD(SKILL_113))", StringComparison.Ordinal),
        "dummy auto-magic preserves each skill's source cooldown boundary");
}

static void ValidateObjFireDragon()
{
    string source = Read("ObjFireDragon.pas");
    string port = Read("ObjFireDragon.candidate.cs");
    Check(source.Contains("m_TargetCret.SendRefMsg(RM_10205, 0, 0, 0, 83, '', 500)", StringComparison.Ordinal) &&
          port.Contains("SendTargetMessage(target, FireDragonFocusEffect,\n            0, 0, 0, 83, string.Empty, 500)", StringComparison.Ordinal) &&
          port.Contains("void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4,", StringComparison.Ordinal),
        "fire-dragon focus message preserves all source numeric parameters and delay");
    Check(source.Contains("if not CheckAttackTarget(m_nViewRange) then", StringComparison.Ordinal) &&
          port.Contains("hasVisibleTarget: () => CheckAttackTarget(ViewRange)", StringComparison.Ordinal) &&
          source.Contains("if not CheckAttackTarget(m_nViewRange - 2) then", StringComparison.Ordinal) &&
          port.Contains("if (!CheckAttackTarget(ViewRange - 2))", StringComparison.Ordinal),
        "boss lighting and attack passes retain their separate source visibility ranges");
}

static void ValidateObjGame()
{
    string source = Read("ObjGame.pas");
    string definition = Read("M2Definition.pas");
    string port = Read("ObjGame.candidate.cs");
    Check(definition.Contains("TObjGame = (Obj_None, Obj_Actor, Obj_Item, Obj_Event, Obj_Gate, Obj_Switch, Obj_MapEvent, Obj_Door, Obj_Roon, Obj_MapEffect)", StringComparison.Ordinal) &&
          port.Contains("Obj_None = 0,\n    Obj_Actor = 1,\n    Obj_Item = 2,\n    Obj_Event = 3,\n    Obj_Gate = 4,\n    Obj_Switch = 5,\n    Obj_MapEvent = 6,\n    Obj_Door = 7,\n    Obj_Roon = 8,\n    Obj_MapEffect = 9", StringComparison.Ordinal),
        "map-object enum ordinals preserve the Delphi declaration order");
    Check(source.Contains("m_dwAddTime := MyGetTickCount", StringComparison.Ordinal) &&
          source.Contains("m_sName := IntToStr(NativeInt(Self))", StringComparison.Ordinal) &&
          port.Contains("m_dwAddTime = _runtime.TickCount", StringComparison.Ordinal) &&
          port.Contains("m_sName = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this)", StringComparison.Ordinal),
        "map-object construction initializes its timestamp and opaque gate identity");
}

static void ValidateObjGuard()
{
    string source = Read("ObjGuard.pas");
    string port = Read("ObjGuard.candidate.cs");
    Check(source.Contains("if (BaseObject is TCopyMon) then", StringComparison.Ordinal) &&
          source.Contains("if ((BaseObject.m_btRaceServer in [RC_PLAYOBJECT, RC_HEROOBJECT, RC_PLAYMOSTER])", StringComparison.Ordinal) &&
          port.Contains("if (candidate.IsCopyMon)\n            return false;", StringComparison.Ordinal) &&
          port.Contains("bool playerOrPkMonster = IsPlayerClass(candidate.Race) && candidate.PkLevel >= 2;", StringComparison.Ordinal),
        "stationary guard excludes copy-monster instances and requires PK level two for player classes");
    int movingGuardOffset = source.IndexOf("{ TMoveSuperGuard }", StringComparison.Ordinal);
    Check(movingGuardOffset >= 0 && !source[movingGuardOffset..].Contains("BaseObject is TCopyMon", StringComparison.Ordinal) &&
          port.Contains("public static bool ShouldMoveSuperGuardTarget", StringComparison.Ordinal) &&
          port.Contains("return candidate.HasMaster\n            ? policy.MoveGuardAttackOwnedMonsters", StringComparison.Ordinal),
        "moving guard keeps its distinct owned/wild monster policy without stationary copy-mon exclusion");

    var actor = new GuardProbeActor();
    var target = new GuardProbeTarget(actor.Map, actor) { ObjectGame = GuardAttackSequence.ActorObjectGame };
    Check(GuardAttackSequence.TrySuperGuardAttack(actor, target, 1_001), "guard attack runs after the strict cooldown threshold");
    Check(actor.Events.SequenceEqual(["back", "face", "send", "attack", "last", "clear", "turn", "break"]),
        "guard attack callbacks follow the source order");
}

sealed class GuardProbeActor : IGuardCombatActor
{
    public object Map { get; } = new();
    public int X { get; set; } = 10;
    public int Y { get; set; } = 11;
    public byte Direction { get; set; } = 3;
    public uint HitTick { get; set; } = 900;
    public uint TargetFocusTick { get; set; }
    public int NextHitTime => 80;
    public int HitDelay { get; set; } = 20;
    public List<string> Events { get; } = [];
    public byte DirectionTo(int x, int y) { Events.Add("face"); return 7; }
    public void SendHit(byte direction, int x, int y) => Events.Add("send");
    public void Attack(IGuardCombatTarget target) => Events.Add("attack");
    public void TurnTo(byte direction) => Events.Add("turn");
    public void BreakHolySeizeMode() => Events.Add("break");
    public void DeleteTarget() => Events.Add("delete");
}

sealed class GuardProbeTarget(object map, GuardProbeActor actor) : IGuardCombatTarget
{
    public object? Map { get; } = map;
    public int X => 15;
    public int Y => 18;
    public int ObjectGame { get; set; }
    public bool IsDead => false;
    public bool IsGhost => false;
    public GuardPoint GetBackPosition(int currentX, int currentY)
    {
        actor.Events.Add("back");
        return new(currentX - 1, currentY - 1);
    }
    private IGuardCombatActor? CurrentActor { get; set; }
    public void SetLastHiter(IGuardCombatActor actor)
    {
        CurrentActor = actor;
        ((GuardProbeActor)actor).Events.Add("last");
    }
    public void ClearExpHitter() => ((GuardProbeActor)CurrentActor!).Events.Add("clear");
}
