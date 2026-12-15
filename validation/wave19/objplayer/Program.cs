using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = AppContext.BaseDirectory;
string playerPas = File.ReadAllText(Path.Combine(root, "ObjPlayer.pas"));
string sharePas = File.ReadAllText(Path.Combine(root, "M2Share.pas"));
Check(playerPas.Contains("dwExp := abs(Round(dwExp * g_Config.nNGKillMonExpMultiple / 100));", StringComparison.Ordinal),
    "Delphi source applies absolute value after rounding the internal kill experience rate");
Check(sharePas.Contains("nNGKillMonExpMultiple: 40", StringComparison.Ordinal),
    "Delphi default internal kill experience multiplier is 40 percent");

var runtime = new PlayRuntime { InternalKillMonsterExperienceRate = -40 };
var player = new TPlayObject("Tester", new IObjectRuntimeStub(), runtime)
{
    IsTrainingInternal = true
};
player.InternalExperience.Level = 1;
player.InternalExperience.Experience = 0;
player.InternalExperience.MaximumExperience = 100;
player.WinExpNG(100);
Check(player.InternalExperience.Experience == 40 && player.LastInternalExperienceAwarded == 40,
    "negative internal experience rate awards the absolute rounded amount, matching Delphi Abs(Round(...))");
Check(runtime.Notifications.SequenceEqual([40u]), "runtime receives the same absolute award amount as stored progress");

runtime.InternalKillMonsterExperienceRate = 40;
player.InternalExperience.Experience = 0;
player.WinExpNG(100);
Check(player.InternalExperience.Experience == 40 && player.LastInternalExperienceAwarded == 40,
    "positive multiplier behavior remains unchanged");

Console.WriteLine("ObjPlayer internal experience multiplier checks passed.");

sealed class IObjectRuntimeStub : IObjectRuntime { }

sealed class PlayRuntime : IPlayObjectRuntime
{
    public int InternalKillMonsterExperienceRate { get; set; }
    public List<uint> Notifications { get; } = [];
    public int SystemKillMonsterExperienceMultiple => 1;
    public int HighLevel => int.MaxValue;
    public int HighLevelExperience => 0;
    public uint MaximumNormalLevel => uint.MaxValue;
    public uint MaximumInternalLevel => 65535;
    public int InternalLevelLimit => int.MaxValue;
    public int MaximumLevelMode => 0;
    public int MaximumLevelUpsPerAward => 1;
    public bool ShareHeroExperienceSameMap => false;
    public bool HeroGetsAllExperience => false;
    public bool HumanGetsAllExperience => false;
    public int HeroNotKillMonsterExperienceRate => 0;
    public int HeroKillMonsterExperienceRate => 0;
    public bool MapExperienceRateEnabled => false;
    public int MapExperienceRate => 100;
    public bool RecordPrivateMessages => false;
    public string UserNotOnlineMessage => string.Empty;
    public string CannotMessageNowMessage => string.Empty;
    public string DeniesWhisperMessage => string.Empty;
    public uint ApplyExperienceRate(uint amount) => amount;
    public uint GetRequiredExperience(TPlayObject player, uint nextLevel, bool internalCultivation) => uint.MaxValue;
    public TPlayObject? FindPlayer(string name) => null;
    public bool AreOnSameMap(TPlayObject left, TPlayObject right) => false;
    public bool IsDead(TPlayObject player) => false;
    public void RestoreLevelVitals(TPlayObject player, bool internalCultivation) { }
    public void AddBodyLuck(TPlayObject player, double amount) { }
    public void AddBeadExperience(TPlayObject player, uint amount, bool fromNpc) { }
    public void NotifyExperience(TPlayObject player, uint amount, bool internalCultivation)
    {
        if (internalCultivation) Notifications.Add(amount);
    }
    public void RunExperienceScript(TPlayObject player, string label) { }
    public void LogLevelChange(TPlayObject player, string category, uint oldLevel, uint newLevel) { }
    public void RecalculateLevelAbilities(TPlayObject player, bool isInternal) { }
    public void RecalculateAbilities(TPlayObject player) { }
    public void SendLevelUpEffect(TPlayObject player) { }
    public void RefreshHealthAndSpell(TPlayObject player) { }
    public void ReportMissingMoney(TPlayObject player, string idOrName) { }
    public void SendMoneyChanged(TPlayObject player, string currencyName, int newBalance) { }
    public void SendSystemHint(TPlayObject player, string message) { }
    public void RecordPrivateMessage(string from, string to, string text) { }
    public void SendAutoReply(TPlayObject sender, TPlayObject recipient, string reply, bool showRecipientLevel) { }
    public void RouteWhisper(TPlayObject sender, TPlayObject recipient, string text, bool privileged) { }
    public void RouteWhisperMonitor(TPlayObject monitor, TPlayObject sender, TPlayObject recipient, string text, bool privileged) { }
}
