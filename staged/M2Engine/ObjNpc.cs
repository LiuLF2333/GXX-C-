using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// The player state touched by the small TNormNpc interaction slice below.
/// The server's full TPlayObject/TBaseObject hierarchy is deliberately not modeled here.
/// </summary>
public interface INpcInteractionPlayer
{
    int ScriptGotoCount { get; set; }
    string CurrentScriptLabel { get; set; }
    string GoBackScriptLabel { get; set; }
    string RandomString { get; set; }
    string InputData { get; set; }
    string SelectedNpcItemName { get; set; }
    void GotoLabel(string label, bool externalJump);
}

/// <summary>
/// Migrated NPC selection and click behavior from M2Engine/ObjNpc.pas.
/// This is an interaction behavior slice, not a replacement for TNormNpc or its
/// merchant, guild, script execution, map, and object-lifecycle responsibilities.
/// </summary>
public sealed class NpcInteractionState
{
    public const string MainLabel = "@main";
    public const string BackLabel = "@back";
    public const string HeroMapLabel = "@HeroMap";

    private readonly List<string> _noUserSelectLabels = new();

    public IReadOnlyList<string> NoUserSelectLabels => _noUserSelectLabels.AsReadOnly();

    /// <summary>
    /// Adds a blocked label unless it begins with an already blocked label, using the
    /// source unit's case-insensitive CompareLStr prefix comparison.
    /// </summary>
    public void AddSelectLabel(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        foreach (string existing in _noUserSelectLabels)
        {
            if (ComparePrefix(label, existing, existing.Length))
                return;
        }

        _noUserSelectLabels.Add(label);
    }

    /// <summary>Deletes only the first blocked label whose prefix matches the input.</summary>
    public void DeleteSelectLabel(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        for (int i = 0; i < _noUserSelectLabels.Count; i++)
        {
            string existing = _noUserSelectLabels[i];
            if (!ComparePrefix(label, existing, existing.Length))
                continue;

            _noUserSelectLabels.RemoveAt(i);
            break;
        }
    }

    /// <summary>Clears the blocked-label list, matching destruction of m_NoUserSelectList.</summary>
    public void ClearSelectLabels() => _noUserSelectLabels.Clear();

    /// <summary>
    /// Checks a selection against blocked prefixes. The source only logs rejected
    /// selections for the function and mission NPC instances, represented here by
    /// <paramref name="isFunctionOrMissionNpc"/>.
    /// </summary>
    public bool AllowSelect(string label, bool isFunctionOrMissionNpc = false, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        foreach (string blocked in _noUserSelectLabels)
        {
            if (!ComparePrefix(label, blocked, blocked.Length))
                continue;

            if (isFunctionOrMissionNpc)
                log?.Invoke($"不可点字段:{blocked}");
            return false;
        }

        return true;
    }

    /// <summary>Resets only the player fields cleared at the start of TNormNpc.Click.</summary>
    public void ResetClickState(INpcInteractionPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.ScriptGotoCount = 0;
        player.GoBackScriptLabel = string.Empty;
        player.CurrentScriptLabel = string.Empty;
        player.RandomString = string.Empty;
        player.InputData = string.Empty;
        player.SelectedNpcItemName = string.Empty;
    }

    /// <summary>Resets the per-player script-selection state and enters @main.</summary>
    public void Click(INpcInteractionPlayer player)
    {
        ResetClickState(player);
        player.GotoLabel(MainLabel, externalJump: false);
    }

    /// <summary>
    /// Applies the label bookkeeping performed when a player chooses a script item.
    /// Script execution itself belongs to the host's GotoLabel implementation.
    /// </summary>
    public void UserSelect(INpcInteractionPlayer player, string data) =>
        ApplyUserSelect(player, data, label => player.GotoLabel(label, externalJump: false));

    internal static void ApplyUserSelect(
        INpcInteractionPlayer player,
        string data,
        Action<string> heroMapJump)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(heroMapJump);
        player.ScriptGotoCount = 0;

        if (data.Length == 0 || data[0] != '@')
            return;

        SplitAtCarriageReturn(data, out string label, out _);
        if (label == HeroMapLabel)
        {
            heroMapJump(label);
            return;
        }

        // Delphi's label inequality is case-sensitive; only the @back comparison
        // uses SameText (case-insensitive).
        if (player.CurrentScriptLabel == label)
            return;

        if (!SameText(label, BackLabel))
        {
            player.GoBackScriptLabel = player.CurrentScriptLabel;
            player.CurrentScriptLabel = label;
        }
        else if (player.CurrentScriptLabel.Length != 0)
        {
            player.CurrentScriptLabel = string.Empty;
        }
        else
        {
            player.GoBackScriptLabel = string.Empty;
        }
    }

    /// <summary>Delphi SameText/CompareText folding for the ASCII character set.</summary>
    public static bool SameText(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return left.Length == right.Length
            && (left.Length == 0 || ComparePrefix(left, right, left.Length));
    }

    /// <summary>HUtil32.CompareLStr prefix comparison with Delphi's ASCII-only UpCase.</summary>
    public static bool ComparePrefix(string source, string target, int count)
    {
        // HUtil32.CompareLStr returns false for zero-length and undersized operands.
        if (count <= 0 || source.Length < count || target.Length < count) return false;
        for (int i = 0; i < count; i++)
        {
            // HUtil32.CompareLStr applies Delphi 10.3 UpCase(Char), whose legacy
            // Unicode overload folds ASCII letters only. .NET OrdinalIgnoreCase
            // would incorrectly fold pairs such as É/é.
            static char UpCase(char value) => value is >= 'a' and <= 'z'
                ? (char)(value - ('a' - 'A'))
                : value;
            if (UpCase(source[i]) != UpCase(target[i])) return false;
        }
        return true;
    }

    /// <summary>Splits the GetValidStr3_Ex(sData, sLabel, #13) form used by UserSelect.</summary>
    public static void SplitAtCarriageReturn(string source, out string label, out string remainder)
    {
        ArgumentNullException.ThrowIfNull(source);

        // GetValidStr3_Ex discards any leading dividers before extracting the first field.
        int start = 0;
        while (start < source.Length && source[start] == '\r')
            start++;

        int divider = source.IndexOf('\r', start);
        if (divider < 0)
        {
            label = source[start..];
            remainder = string.Empty;
            return;
        }

        label = source[start..divider];
        remainder = source[(divider + 1)..];
    }
}

public enum NpcArchetype
{
    NormalNpc,
    Merchant
}

[Flags]
public enum NpcSpecialRole
{
    None = 0,
    Function = 1,
    Manage = 2,
    Robot = 4,
    Mission = 8,
    Batter = 16
}

public enum NpcAssetKind
{
    Script,
    Icon
}

public readonly record struct NpcAssetLoadRequest(
    NpcAssetKind Kind,
    string Directory,
    string Name,
    bool IsMerchant,
    bool IsQuest);

public sealed record NpcAddData(
    string AddName,
    int AddLevel,
    bool GrayShow,
    bool ScaleShow,
    long EffigyState1,
    long EffigyState2,
    int EffigyOffset,
    int ValidTime);

public enum NpcVisibilityMessage
{
    Disappear,
    Turn,
    Hit
}

public readonly record struct NpcEffigyImage(
    long EffigyState1,
    long EffigyState2,
    string CharacterName,
    int Offset,
    bool GrayShow,
    bool ScaleShow);

public enum NpcLabelResolutionKind
{
    NotFound,
    MainLabel,
    CurrentScriptFallback,
    EligibleScriptFallback
}

public readonly record struct NpcLabelResolution(
    NpcLabelResolutionKind Kind,
    object? Script = null,
    bool AllowsExternalJump = true,
    bool LabelExists = true)
{
    public static NpcLabelResolution NotFound => new(NpcLabelResolutionKind.NotFound);

    public static NpcLabelResolution ForMainLabel(object? script, bool allowsExternalJump = true) =>
        new(NpcLabelResolutionKind.MainLabel, script, allowsExternalJump);

    public static NpcLabelResolution CurrentScript(
        object? script,
        bool allowsExternalJump = true,
        bool labelExists = true) =>
        new(NpcLabelResolutionKind.CurrentScriptFallback, script, allowsExternalJump, labelExists);

    public static NpcLabelResolution EligibleFallback(
        object? script,
        bool allowsExternalJump = true,
        bool labelExists = true) =>
        new(NpcLabelResolutionKind.EligibleScriptFallback, script, allowsExternalJump, labelExists);
}

public enum NpcTradeAction
{
    SendMessage,
    SuperRepair,
    Buy,
    Trading,
    RemoteMessage,
    OfflineMessage,
    DealGold,
    Sell,
    Repair,
    ArmRemoveStone,
    MakeDrug,
    Prices,
    Storage,
    GetBack,
    BigStorage,
    BigGetBack,
    GetPreviousPage,
    GetNextPage,
    UpgradeWeapon,
    GetBackupWeapon,
    UseItemName,
    Exit,
    CreateHero,
    RecruitHero,
    PlayDrink
}

public readonly record struct NpcTradeCommand(
    NpcTradeAction Action,
    string Label,
    string Message,
    int Mode = 0);

/// <summary>
/// Host-owned runtime, persistence, visibility, and script-file boundary for ObjNpc.pas.
/// A null host is a supported headless mode: local state transitions still run and
/// all external callbacks are skipped.
/// </summary>
public interface INpcLifecycleHost
{
    uint TickCount { get; }
    int CustomNpcMoveTimeSeconds { get; }
    string GetGlobalNameValue(int index);
    NpcAddData? LoadNpcAddData(NpcLifecycle npc);
    void SaveNpcAddData(NpcLifecycle npc, NpcAddData data);
    void LoadNpcAsset(NpcLifecycle npc, NpcAssetLoadRequest request);
    bool HasScriptFileChanged(NpcLifecycle npc);
    bool IsCastleUnderWar(NpcLifecycle npc);
    void SendReferenceMessage(NpcLifecycle npc, NpcVisibilityMessage message);
    void MakeGhostHook(NpcLifecycle npc);
    void SendEffigyImage(NpcLifecycle npc, NpcEffigyImage image);
    void ShowNameChanged(NpcLifecycle npc);
    void StatusChanged(NpcLifecycle npc, uint charStatus);
    void RefillGoods(NpcLifecycle npc);
    void ClearExpiredUpgrades(NpcLifecycle npc);
    void WriteLog(string message);
}

public interface INpcDialogueHost : INpcLifecycleHost
{
    bool IsUseNpcDisabled { get; }
    bool IsCustomMessageEnabled { get; }
    bool IsTradingEnabled { get; }
    NpcLabelResolution SelectNpcLabel(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        string label,
        bool mainLabelRequested);
    void ExecuteNpcLabel(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        string label,
        bool externalJump,
        bool useParams);
    bool IsNpcProcessCommand(string label);
    string ExpandMerchantSay(INpcDialoguePlayer player, string message);
    string ExpandLineVariables(INpcDialoguePlayer player, string message);
    void RefreshJumpLabels(INpcDialoguePlayer player, string message);
    void SendMerchantSay(INpcDialoguePlayer player, string payload, bool firstMessage);
    void SendMenuOk(NpcLifecycle npc, INpcDialoguePlayer player, string payload);
    void SendSystemMessage(INpcDialoguePlayer player, string message, bool red, bool hint);
    bool TryFilterText(string source, out string filtered);
    void BroadcastCustomMessage(string message);
    void DispatchTradeCommand(NpcLifecycle npc, INpcDialoguePlayer player, NpcTradeCommand command);
    void PluginUserSelect(NpcLifecycle npc, INpcDialoguePlayer player, string label, string message);
}

/// <summary>
/// Player fields used by GotoLable, SendMerChantSayMsg, SendCustemMsg, and TMerchant.UserSelect.
/// TPlayObject's inventory, combat, guild, and network state remain outside this narrow slice.
/// </summary>
public interface INpcDialoguePlayer : INpcInteractionPlayer
{
    object? CurrentNpc { get; set; }
    object? CurrentScript { get; set; }
    object? ItemBoxNpc { get; set; }
    string CharacterName { get; }
    bool IsOffline { get; }
    bool IsDummyObject { get; }
    bool IsMessageBox { get; }
    bool IsSendMsgFlag { get; set; }
    string YesLabel { get; }
    string NoLabel { get; }
    IList<string> ScriptParameters { get; }
    int[] ScriptVariables { get; }
    bool CanLabelJump(string label);
    void ClearScriptVariables();
}

/// <summary>
/// Lifecycle, visibility, dialogue-association, and Merchant command-flag slice from
/// M2Engine/ObjNpc.pas. It intentionally does not redeclare the separate TNormNpc
/// compatibility type already present in NpcConditionCmd.cs.
/// </summary>
public sealed class NpcLifecycle : IDisposable
{
    public const string MarketDefDirectory = "Market_Def\\";
    public const string NpcDefDirectory = "Npc_def\\";
    public const string NpcIconsDirectory = "NpcIcons\\";
    public const string NpcDataDirectory = "Npc_Data\\";
    public const string CustomMessageUnavailableText = "祝福语功能还没有开放!";

    private readonly INpcLifecycleHost? _host;
    private readonly INpcDialogueHost? _dialogueHost;
    private bool _disposed;

    public NpcLifecycle(
        INpcLifecycleHost? host = null,
        NpcArchetype archetype = NpcArchetype.NormalNpc,
        NpcSpecialRole specialRole = NpcSpecialRole.None)
    {
        _host = host;
        _dialogueHost = host as INpcDialogueHost;
        Archetype = archetype;
        SpecialRole = specialRole;
        Interaction = new NpcInteractionState();

        // TNormNpc.Create samples twice; TMerchant.Create then samples refill/expiry separately.
        AutoChangeColorTick = host?.TickCount ?? 0;
        ValidTimeTick = host?.TickCount ?? 0;
        if (IsMerchant)
        {
            PriceRate = 100;
            RefillGoodsTick = host?.TickCount ?? 0;
            ClearExpiredUpgradesTick = host?.TickCount ?? 0;
        }
    }

    public NpcArchetype Archetype { get; }
    public bool IsMerchant => Archetype == NpcArchetype.Merchant;
    public NpcSpecialRole SpecialRole { get; set; }
    public NpcInteractionState Interaction { get; }
    public bool IsDisposed => _disposed;
    public bool IsInitialized { get; private set; }

    public string CharacterName { get; set; } = string.Empty;
    public string MapName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ScriptName { get; set; } = string.Empty;
    public string ScriptPath { get; set; } = string.Empty;
    public string FbName { get; set; } = string.Empty;
    public bool IsFb { get; set; }
    public bool IsQuest { get; set; } = true;
    public bool IsHide { get; set; }
    public bool HasMap { get; set; }
    public bool IsGhost { get; private set; }
    public uint GhostTick { get; private set; }
    public int ListFlag { get; set; }
    public object? Master { get; set; }
    public ushort Appearance { get; set; }
    public int MapX { get; set; }
    public int MapY { get; set; }
    public byte Direction { get; set; }
    public int MovePointCount { get; set; }
    public uint CharStatus { get; set; }
    public uint CharStatusEx { get; set; }
    public int WalkSpeedMilliseconds { get; set; }
    public int InitialWalkSpeedMilliseconds { get; set; }

    public bool AutoChangeColor { get; set; }
    public uint AutoChangeColorTick { get; set; }
    public uint AutoChangeColorTime { get; set; }
    public int AutoChangeColorIndex { get; set; }
    public int GlobalNameVariableIndex { get; set; } = -1;
    public string DynamicName { get; set; } = string.Empty;
    public bool IsMapEvent { get; set; }
    public bool IsPlug { get; set; }
    public string LastLabel { get; set; } = string.Empty;
    public string DataFileName { get; set; } = string.Empty;
    public string AddName { get; set; } = string.Empty;
    public int AddLevel { get; set; }
    public long EffigyState1 { get; set; }
    public long EffigyState2 { get; set; }
    public int EffigyOffset { get; set; } = 8;
    public bool GrayShow { get; set; } = true;
    public bool ScaleShow { get; set; } = true;
    public int ValidTime { get; set; } = -1;
    public uint ValidTimeTick { get; set; }
    public uint ScriptFileCrc { get; set; }
    public uint IconFileCrc { get; set; }
    public Dictionary<string, uint> CallFileCrcs { get; } = new();

    public bool FixedHideMode { get; set; }
    public bool IsCastle { get; set; }
    public int PriceRate { get; set; }
    public uint RefillGoodsTick { get; set; }
    public uint ClearExpiredUpgradesTick { get; set; }

    public bool BuyEnabled { get; set; }
    public bool SellEnabled { get; set; }
    public bool MakeDrugEnabled { get; set; }
    public bool PricesEnabled { get; set; }
    public bool StorageEnabled { get; set; }
    public bool GetBackEnabled { get; set; }
    public bool BigStorageEnabled { get; set; }
    public bool BigGetBackEnabled { get; set; }
    public bool GetNextPageEnabled { get; set; }
    public bool GetPreviousPageEnabled { get; set; }
    public bool UpgradeNowEnabled { get; set; }
    public bool GetBackupNowEnabled { get; set; }
    public bool RepairEnabled { get; set; }
    public bool SuperRepairEnabled { get; set; }
    public bool SendMessageEnabled { get; set; }
    public bool GetMarriedEnabled { get; set; }
    public bool GetMasterEnabled { get; set; }
    public bool UseItemNameEnabled { get; set; }
    public bool ArmRemoveStoneEnabled { get; set; }
    public bool GetSellGoldEnabled { get; set; }
    public bool SellDiscountEnabled { get; set; }
    public bool BuyDiscountEnabled { get; set; }
    public bool OfflineMessageEnabled { get; set; }
    public bool DealGoldEnabled { get; set; }
    public bool CreateHeroNameEnabled { get; set; }
    public bool UpgradeNewEnabled { get; set; }
    public bool PleaseDrinkEnabled { get; set; }
    public bool MakeWineEnabled { get; set; }
    public bool RecruitHeroEnabled { get; set; }
    public bool ReclaimItemEnabled { get; set; }

    public void Initialize()
    {
        ThrowIfDisposed();
        IsInitialized = true;
        LoadAddData();

        if (Appearance >= 10000 && _host is not null)
        {
            WalkSpeedMilliseconds = unchecked(_host.CustomNpcMoveTimeSeconds * 1000);
            InitialWalkSpeedMilliseconds = WalkSpeedMilliseconds;
        }
    }

    public void LoadAddData()
    {
        ThrowIfDisposed();
        if (DataFileName.Length == 0 || _host is null)
            return;

        NpcAddData? data = _host.LoadNpcAddData(this);
        if (data is null)
            return;

        AddName = data.AddName;
        AddLevel = data.AddLevel;
        GrayShow = data.GrayShow;
        ScaleShow = data.ScaleShow;
        EffigyState1 = data.EffigyState1;
        EffigyState2 = data.EffigyState2;
        EffigyOffset = data.EffigyOffset;
        ValidTime = data.ValidTime;
    }

    public void SaveAddData()
    {
        ThrowIfDisposed();
        if (DataFileName.Length == 0 || _host is null)
            return;

        _host.SaveNpcAddData(
            this,
            new NpcAddData(
                AddName,
                AddLevel,
                GrayShow,
                ScaleShow,
                EffigyState1,
                EffigyState2,
                EffigyOffset,
                ValidTime));
    }

    public NpcAssetLoadRequest LoadNpcScript(bool isAddMapName = true)
    {
        ThrowIfDisposed();

        if (IsMerchant)
        {
            ScriptPath = MarketDefDirectory;
            string scriptIdentity = BuildMerchantAssetName(isAddMapName);
            var script = new NpcAssetLoadRequest(
                NpcAssetKind.Script,
                MarketDefDirectory,
                scriptIdentity,
                IsMerchant: true,
                IsQuest);
            _host?.LoadNpcAsset(this, script);
            _host?.LoadNpcAsset(
                this,
                new NpcAssetLoadRequest(
                    NpcAssetKind.Icon,
                    NpcIconsDirectory,
                    scriptIdentity,
                    IsMerchant: true,
                    IsQuest));
            return script;
        }

        if (IsQuest)
        {
            ScriptPath = NpcDefDirectory;
            string scriptIdentity = CharacterName + "-" + MapName;
            var script = new NpcAssetLoadRequest(
                NpcAssetKind.Script,
                NpcDefDirectory,
                scriptIdentity,
                IsMerchant: false,
                IsQuest: true);
            _host?.LoadNpcAsset(this, script);
            _host?.LoadNpcAsset(
                this,
                new NpcAssetLoadRequest(
                    NpcAssetKind.Icon,
                    NpcIconsDirectory,
                    scriptIdentity,
                    IsMerchant: false,
                    IsQuest: true));
            return script;
        }

        ScriptPath = FilePath;
        var nonQuestScript = new NpcAssetLoadRequest(
            NpcAssetKind.Script,
            FilePath,
            CharacterName,
            IsMerchant: false,
            IsQuest: false);
        _host?.LoadNpcAsset(this, nonQuestScript);
        return nonQuestScript;
    }

    public NpcAssetLoadRequest? LoadNpcIconFile(bool isAddMapName = true)
    {
        ThrowIfDisposed();
        if (!IsMerchant && !IsQuest)
            return null;

        string iconIdentity = IsMerchant
            ? BuildMerchantAssetName(isAddMapName)
            : CharacterName + "-" + MapName;
        var icon = new NpcAssetLoadRequest(
            NpcAssetKind.Icon,
            NpcIconsDirectory,
            iconIdentity,
            IsMerchant,
            IsQuest);
        _host?.LoadNpcAsset(this, icon);
        return icon;
    }

    public bool Reload()
    {
        ThrowIfDisposed();
        if (IsMerchant && IsGhost)
            return false;

        bool changed = _host?.HasScriptFileChanged(this) ?? false;
        if (!changed)
        {
            LoadNpcIconFile();
            return false;
        }

        ClearScript();
        LoadNpcScript();
        return true;
    }

    public void ClearScript()
    {
        ThrowIfDisposed();
        if (!IsMerchant)
            return;

        // Mirrors TMerchant.ClearScript exactly. The four omitted flags below
        // (SendMessage, UpgradeNew, ArmRemoveStone, IsFb) remain persistent in Delphi.
        BuyEnabled = false;
        SellEnabled = false;
        MakeDrugEnabled = false;
        PricesEnabled = false;
        StorageEnabled = false;
        GetBackEnabled = false;
        BigStorageEnabled = false;
        BigGetBackEnabled = false;
        GetNextPageEnabled = false;
        GetPreviousPageEnabled = false;
        UpgradeNowEnabled = false;
        GetBackupNowEnabled = false;
        RepairEnabled = false;
        SuperRepairEnabled = false;
        GetMarriedEnabled = false;
        GetMasterEnabled = false;
        UseItemNameEnabled = false;
        CreateHeroNameEnabled = false;
        GetSellGoldEnabled = false;
        SellDiscountEnabled = false;
        BuyDiscountEnabled = false;
        OfflineMessageEnabled = false;
        DealGoldEnabled = false;
        PleaseDrinkEnabled = false;
        MakeWineEnabled = false;
        RecruitHeroEnabled = false;
        ReclaimItemEnabled = false;
    }

    public void Run()
    {
        ThrowIfDisposed();
        if (IsMerchant)
            RunMerchant();
        else
            RunNormalCore();
    }

    public bool GotoLabel(
        INpcDialoguePlayer player,
        string label,
        bool externalJump = false,
        bool useParams = false)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(label);

        bool resetVariables = false;
        if (!ReferenceEquals(player.CurrentNpc, this) && !IsSpecialGlobalNpc())
        {
            player.CurrentNpc = null;
            player.CurrentScript = null;
            player.ClearScriptVariables();
            resetVariables = true;
        }

        bool mainRequested = IsSameText(label, NpcInteractionState.MainLabel);
        NpcLabelResolution resolution = _dialogueHost?.SelectNpcLabel(this, player, label, mainRequested)
            ?? NpcLabelResolution.NotFound;

        if (resolution.Kind == NpcLabelResolutionKind.NotFound)
            return false;

        switch (resolution.Kind)
        {
            case NpcLabelResolutionKind.MainLabel:
                player.CurrentScript = resolution.Script;
                if (!resetVariables)
                    player.ClearScriptVariables();
                player.CurrentNpc = this;
                break;
            case NpcLabelResolutionKind.CurrentScriptFallback:
                break;
            case NpcLabelResolutionKind.EligibleScriptFallback:
                player.CurrentScript = resolution.Script;
                if (!IsSpecialGlobalNpc())
                    player.CurrentNpc = this;
                break;
        }

        // Delphi updates m_sLastLabel after script selection, even when the label lookup fails.
        LastLabel = label;
        if (!resolution.LabelExists)
            return false;

        if (!(externalJump && !resolution.AllowsExternalJump))
            _dialogueHost?.ExecuteNpcLabel(this, player, label, externalJump, useParams);
        return true;
    }

    public void Click(INpcDialoguePlayer player)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        Interaction.ResetClickState(player);
        GotoLabel(player, NpcInteractionState.MainLabel, externalJump: false, useParams: false);
    }

    public void Select(INpcDialoguePlayer player, string data)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(data);

        if (IsMerchant)
            MerchantUserSelect(player, data);
        else
        {
            NpcInteractionState.ApplyUserSelect(
                player,
                data,
                label => GotoLabel(player, label, externalJump: false, useParams: false));
        }
    }

    public void MerchantUserSelect(INpcDialoguePlayer player, string data)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(data);
        if (!IsMerchant)
            throw new InvalidOperationException("MerchantUserSelect is only valid for a merchant lifecycle.");

        // TMerchant.UserSelect calls inherited before entering its try/except block.
        NpcInteractionState.ApplyUserSelect(
            player,
            data,
            label => GotoLabel(player, label, externalJump: false, useParams: false));
        int code = 0;
        try
        {
            code = 1;
            bool castleUnderWar = IsCastle
                && _dialogueHost is not null
                && _dialogueHost.IsCastleUnderWar(this);
            if (!castleUnderWar && data.Length > 0 && data[0] == '@')
            {
                NpcInteractionState.SplitAtCarriageReturn(data, out string label, out string message);
                code = 2;

                if (label.Length >= 2 && label[1] == '@' && label[^1] == ')')
                {
                    int parenthesis = label.IndexOf('(');
                    if (parenthesis > 0)
                        label = label[..parenthesis];
                }

                code = 3;
                const string foundryPrefix = "@FOUNDRYITEM_";
                const string showItemPrefix = "@SHOWITEM_";
                if (NpcInteractionState.ComparePrefix(label, foundryPrefix, foundryPrefix.Length))
                {
                    player.SelectedNpcItemName = label[foundryPrefix.Length..];
                    label = foundryPrefix;
                }
                else if (NpcInteractionState.ComparePrefix(label, showItemPrefix, showItemPrefix.Length))
                {
                    player.SelectedNpcItemName = label[showItemPrefix.Length..];
                    label = showItemPrefix;
                }
                else
                {
                    player.SelectedNpcItemName = string.Empty;
                }

                code = 4;
                player.InputData = message;
                code = 5;
                bool isFunction = HasRole(NpcSpecialRole.Function);
                bool isManage = HasRole(NpcSpecialRole.Manage);
                bool isMission = HasRole(NpcSpecialRole.Mission);
                Action<string>? selectionLog = _dialogueHost is null ? null : _dialogueHost.WriteLog;
                bool allowSelect = Interaction.AllowSelect(label, isFunction || isMission, selectionLog);

                code = 6;
                bool canGoto = player.CanLabelJump(label);
                if ((isFunction || isManage || isMission) && !allowSelect)
                    canGoto = false;

                code = 7;
                if (!canGoto && player.IsMessageBox)
                {
                    int count = label.Length;
                    canGoto = NpcInteractionState.ComparePrefix(label, player.YesLabel, count)
                        || NpcInteractionState.ComparePrefix(label, player.NoLabel, count);
                }

                code = 7;
                if ((isFunction || isMission) && !allowSelect)
                {
                    _dialogueHost?.WriteLog(
                        $"用户:{player.CharacterName}; NPC:{CharacterName} 禁止点用该NPC触发字段:{label}");
                    return;
                }

                code = 8;
                bool canJump = canGoto
                    || (isFunction && allowSelect)
                    || (isMission && allowSelect);
                code = 9;
                if (IsSameText(label, "@@sendmsg") && message.Length == 0)
                    return;

                code = 17;
                if (canGoto || (isMission && allowSelect))
                {
                    bool found = GotoLabel(player, label, externalJump: !canJump, useParams: true);
                    code = 18;
                    if (!found
                        && _dialogueHost is not null
                        && !_dialogueHost.IsNpcProcessCommand(label))
                    {
                        _dialogueHost.WriteLog(
                            $"用户:{player.CharacterName}; NPC:{CharacterName}; 不存在的NPC触发字段:{label}");
                    }
                }

                code = 19;
                if (!canJump)
                    return;

                code = 20;
                bool isProcessCommand = _dialogueHost?.IsNpcProcessCommand(label) ?? false;
                code = 21;
                if (isProcessCommand)
                {
                    DispatchMerchantCommand(player, label, message);
                }
                else if (NpcInteractionState.ComparePrefix(label, "@@rmst", "@@rmst".Length))
                {
                    if (OfflineMessageEnabled)
                    {
                        _dialogueHost?.DispatchTradeCommand(
                            this,
                            player,
                            new NpcTradeCommand(NpcTradeAction.RemoteMessage, label, message));
                    }
                }
                else if (NpcInteractionState.ComparePrefix(label, "@@useitemname", "@@useitemname".Length))
                {
                    if (UseItemNameEnabled)
                    {
                        _dialogueHost?.DispatchTradeCommand(
                            this,
                            player,
                            new NpcTradeCommand(NpcTradeAction.UseItemName, label, message));
                    }
                }
                else
                {
                    _dialogueHost?.PluginUserSelect(this, player, label, message);
                }
            }

            // TMerchant.UserSelect clears all nine m_sScriptParams entries after a normal path.
            for (int i = 0; i < player.ScriptParameters.Count; i++)
                player.ScriptParameters[i] = string.Empty;
        }
        catch (Exception exception)
        {
            _dialogueHost?.WriteLog($"[Exception] TMerchant.UserSelect... Data: {data}; Code: {code}");
            _dialogueHost?.WriteLog(exception.Message);
        }
    }

    public void SendNpcSay(
        INpcDialoguePlayer player,
        string label,
        string message,
        bool firstMessage)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(message);
        if (_dialogueHost is null || _dialogueHost.IsUseNpcDisabled)
            return;
        if (player.IsOffline || player.IsDummyObject)
            return;

        string expanded = _dialogueHost.ExpandMerchantSay(player, message) ?? string.Empty;
        if (expanded.Contains("ITEMBOX:", StringComparison.OrdinalIgnoreCase))
            player.ItemBoxNpc = this;

        _dialogueHost.RefreshJumpLabels(player, expanded);
        string payload;
        if (HasRole(NpcSpecialRole.Mission))
        {
            payload = label.Length == 0
                ? expanded
                : label + "\r" + expanded;
        }
        else
        {
            payload = CharacterName.Length == 0
                ? expanded
                : CharacterName + "\r" + expanded;
        }

        _dialogueHost.SendMerchantSay(player, payload, firstMessage);
    }

    public void SendMessageToUser(INpcDialoguePlayer player, string message, bool showNpcName = true)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(message);
        if (_dialogueHost is null || _dialogueHost.IsUseNpcDisabled)
            return;

        string payload = showNpcName
            ? CharacterName + "/" + message
            : message;
        _dialogueHost.SendMerchantSay(player, payload, firstMessage: false);
    }

    public void MessageBox(INpcDialoguePlayer player, string message)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(message);
        if (_dialogueHost is null)
            return;

        string expanded = _dialogueHost.ExpandLineVariables(player, message) ?? string.Empty;
        _dialogueHost.SendMenuOk(this, player, expanded);
    }

    public void SendCustomMessage(INpcDialoguePlayer player, string message)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(message);
        if (_dialogueHost is null)
            return;

        if (!_dialogueHost.IsCustomMessageEnabled)
        {
            _dialogueHost.SendSystemMessage(
                player,
                CustomMessageUnavailableText,
                red: true,
                hint: true);
            return;
        }

        string output = message;
        if (output.Length > 0 && _dialogueHost.TryFilterText(output, out string filtered))
        {
            output = filtered ?? string.Empty;
            if (output.Length == 0)
                return;
        }

        if (player.IsSendMsgFlag)
        {
            player.IsSendMsgFlag = false;
            _dialogueHost.BroadcastCustomMessage(player.CharacterName + ": " + output);
        }
    }

    public void MakeGhost()
    {
        ThrowIfDisposed();
        IsGhost = true;
        GhostTick = _host?.TickCount ?? 0;
        _host?.SendReferenceMessage(this, NpcVisibilityMessage.Disappear);
        _host?.MakeGhostHook(this);
    }

    /// <summary>
    /// The tail of TFrmDB.LoadNpcList: invalid merchants are ghosted and made to disappear,
    /// then every online player's NPC and ItemBox NPC pointers are cleared.
    /// </summary>
    public static void ApplyReloadCleanup(
        IEnumerable<NpcLifecycle> merchants,
        IEnumerable<INpcDialoguePlayer> onlinePlayers)
    {
        ArgumentNullException.ThrowIfNull(merchants);
        ArgumentNullException.ThrowIfNull(onlinePlayers);

        foreach (NpcLifecycle merchant in merchants)
        {
            if (merchant is null)
                continue;

            if (!merchant.IsMerchant || merchant.ListFlag != -1)
                continue;

            merchant.MakeGhost();
            if (!merchant.IsHide)
                merchant._host?.SendReferenceMessage(merchant, NpcVisibilityMessage.Disappear);
        }

        foreach (INpcDialoguePlayer player in onlinePlayers)
        {
            if (player is null)
                continue;

            player.CurrentNpc = null;
            player.ItemBoxNpc = null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        ClearScript();
        Interaction.ClearSelectLabels();
        CallFileCrcs.Clear();
        Master = null;
        SaveAddData();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private void RunMerchant()
    {
        int checkCode = 0;
        try
        {
            if (_host is not null)
            {
                uint refillNow = _host.TickCount;
                if (unchecked(refillNow - RefillGoodsTick) > 30_000)
                {
                    RefillGoodsTick = _host.TickCount;
                    _host.RefillGoods(this);
                }
            }

            checkCode = 1;
            if (_host is not null)
            {
                uint clearNow = _host.TickCount;
                if (unchecked(clearNow - ClearExpiredUpgradesTick) > 10u * 60u * 1000u)
                {
                    ClearExpiredUpgradesTick = _host.TickCount;
                    _host.ClearExpiredUpgrades(this);
                }
            }

            checkCode = 3;
            bool castleUnderWar = IsCastle
                && _host is not null
                && _host.IsCastleUnderWar(this);
            if (castleUnderWar)
            {
                if (!FixedHideMode)
                {
                    _host?.SendReferenceMessage(this, NpcVisibilityMessage.Disappear);
                    FixedHideMode = true;
                }
            }
            else if (FixedHideMode)
            {
                FixedHideMode = false;
                bool movingCustomNpc = Appearance >= 10000 && MovePointCount > 0;
                _host?.SendReferenceMessage(
                    this,
                    movingCustomNpc ? NpcVisibilityMessage.Turn : NpcVisibilityMessage.Hit);
            }

            checkCode = 4;
        }
        catch (Exception exception)
        {
            _host?.WriteLog($"[Exception] TMerchant.Run... Code = {checkCode}");
            _host?.WriteLog(exception.Message);
        }

        // Delphi deliberately suppresses inherited TNormNpc.Run while fixed hidden.
        if (!FixedHideMode)
            RunNormalCore();
    }

    private void RunNormalCore()
    {
        Master = null;

        if (HasMap
            && Appearance == 273
            && ValidTime >= 0
            && (EffigyState1 > 0 || EffigyState2 > 0))
        {
            if (ValidTime == 0)
            {
                EffigyState1 = 0;
                EffigyState2 = 0;
                AddName = string.Empty;
                EffigyOffset = 0;
                AddLevel = 0;
                GrayShow = true;
                ScaleShow = true;
                ValidTime = -1;
                _host?.SendEffigyImage(
                        this,
                        new NpcEffigyImage(
                            EffigyState1,
                            EffigyState2,
                            CharacterName + "\\" + AddName,
                            EffigyOffset,
                            GrayShow,
                            ScaleShow));
            }
            else if (_host is not null)
            {
                uint now = _host.TickCount;
                if (unchecked(now - ValidTimeTick) >= 60_000)
                {
                    ValidTimeTick = _host.TickCount;
                    ValidTime--;
                }
            }
        }

        if (_host is not null
            && GlobalNameVariableIndex >= 0
            && GlobalNameVariableIndex <= 999)
        {
            string nextName = _host.GetGlobalNameValue(GlobalNameVariableIndex) ?? string.Empty;
            if (!IsSameText(DynamicName, nextName))
            {
                DynamicName = nextName;
                CharacterName = nextName;
                _host.ShowNameChanged(this);
            }
        }

        if (_host is not null
            && AutoChangeColor
            && AutoChangeColorTime > 0)
        {
            uint now = _host.TickCount;
            if (unchecked(now - AutoChangeColorTick) > AutoChangeColorTime)
            {
                AutoChangeColorTick = _host.TickCount;
                int statusIndex;
                switch (AutoChangeColorIndex)
                {
                    case 0: statusIndex = 8; break;   // STATE_TRANSPARENT
                    case 1: statusIndex = 5; break;   // POISON_STONE
                    case 2: statusIndex = 4; break;   // POISON_DONTMOVE
                    case 3: statusIndex = 68; break;  // POISON_68
                    case 4: statusIndex = 0; break;   // POISON_DECHEALTH
                    case 5: statusIndex = 2; break;   // POISON_LOCKSPELL
                    case 6: statusIndex = 1; break;   // POISON_DAMAGEARMOR
                    case 7: statusIndex = 12; break;  // STATE_FROZEN
                    default:
                        AutoChangeColorIndex = 0;
                        statusIndex = 8;
                        break;
                }

                AutoChangeColorIndex++;
                CharStatus = (CharStatusEx & 0xFFFFFu)
                    | (0x80000000u >> (statusIndex & 31));
                _host.StatusChanged(this, CharStatus);
            }
        }
    }

    private void DispatchMerchantCommand(
        INpcDialoguePlayer player,
        string label,
        string message)
    {
        string key = ToAsciiUpper(label);
        switch (key)
        {
            case "@@SENDMSG":
                if (SendMessageEnabled)
                    SendCustomMessage(player, message);
                break;
            case "@S_REPAIR":
                DispatchIf(player, SuperRepairEnabled, NpcTradeAction.SuperRepair, label, message);
                break;
            case "@BUY":
                DispatchIf(player, BuyEnabled, NpcTradeAction.Buy, label, message);
                break;
            case "@TRADING":
                if (BuyEnabled && (_dialogueHost?.IsTradingEnabled ?? false))
                {
                    _dialogueHost?.DispatchTradeCommand(
                        this,
                        player,
                        new NpcTradeCommand(NpcTradeAction.Trading, label, message, Mode: 1));
                }

                break;
            case "@@RMST":
                DispatchIf(player, OfflineMessageEnabled, NpcTradeAction.RemoteMessage, label, message);
                break;
            case "@@OFFLINEMSG":
                DispatchIf(player, OfflineMessageEnabled, NpcTradeAction.OfflineMessage, label, message);
                break;
            case "@@DEALGOLD":
                DispatchIf(player, DealGoldEnabled, NpcTradeAction.DealGold, label, message);
                break;
            case "@SELL":
                DispatchIf(player, SellEnabled, NpcTradeAction.Sell, label, message);
                break;
            case "@REPAIR":
                DispatchIf(player, RepairEnabled, NpcTradeAction.Repair, label, message);
                break;
            case "@ARMREMOVESTONE":
                DispatchIf(player, ArmRemoveStoneEnabled, NpcTradeAction.ArmRemoveStone, label, message);
                break;
            case "@MAKEDRUG":
                DispatchIf(player, MakeDrugEnabled, NpcTradeAction.MakeDrug, label, message);
                break;
            case "@PRICES":
                DispatchIf(player, PricesEnabled, NpcTradeAction.Prices, label, message);
                break;
            case "@STORAGE":
                DispatchIf(player, StorageEnabled, NpcTradeAction.Storage, label, message, 0);
                break;
            case "@STORAGE2":
                DispatchIf(player, StorageEnabled, NpcTradeAction.Storage, label, message, 1);
                break;
            case "@STORAGE3":
                DispatchIf(player, StorageEnabled, NpcTradeAction.Storage, label, message, 2);
                break;
            case "@STORAGE4":
                DispatchIf(player, StorageEnabled, NpcTradeAction.Storage, label, message, 3);
                break;
            case "@GETBACK":
                DispatchIf(player, GetBackEnabled, NpcTradeAction.GetBack, label, message, 0);
                break;
            case "@GETBACK2":
                DispatchIf(player, GetBackEnabled, NpcTradeAction.GetBack, label, message, 1);
                break;
            case "@GETBACK3":
                DispatchIf(player, GetBackEnabled, NpcTradeAction.GetBack, label, message, 2);
                break;
            case "@GETBACK4":
                DispatchIf(player, GetBackEnabled, NpcTradeAction.GetBack, label, message, 3);
                break;
            case "@BIGSTORAGE":
                DispatchIf(player, BigStorageEnabled, NpcTradeAction.BigStorage, label, message);
                break;
            case "@BIGGETBACK":
                DispatchIf(player, BigGetBackEnabled, NpcTradeAction.BigGetBack, label, message);
                break;
            case "@GETPREVIOUSPAGE":
                DispatchIf(player, GetPreviousPageEnabled, NpcTradeAction.GetPreviousPage, label, message);
                break;
            case "@GETNEXTPAGE":
                DispatchIf(player, GetNextPageEnabled, NpcTradeAction.GetNextPage, label, message);
                break;
            case "@UPGRADENOW":
                DispatchIf(player, UpgradeNowEnabled, NpcTradeAction.UpgradeWeapon, label, message);
                break;
            case "@GETBACKUPGNOW":
                DispatchIf(player, GetBackupNowEnabled, NpcTradeAction.GetBackupWeapon, label, message);
                break;
            case "@@GETMARRY":
                // Delphi's nNF_GetMarry branch calls GetBackupgWeapon, like nNF_GetMaster.
                DispatchIf(player, GetMarriedEnabled, NpcTradeAction.GetBackupWeapon, label, message);
                break;
            case "@@GETMASTER":
                DispatchIf(player, GetMasterEnabled, NpcTradeAction.GetBackupWeapon, label, message);
                break;
            case "@@USEITEMNAME":
                DispatchIf(player, UseItemNameEnabled, NpcTradeAction.UseItemName, label, message);
                break;
            case "@EXIT":
                _dialogueHost?.DispatchTradeCommand(
                    this,
                    player,
                    new NpcTradeCommand(NpcTradeAction.Exit, label, message));
                break;
            case "@@CREATEHERO":
                DispatchIf(player, CreateHeroNameEnabled, NpcTradeAction.CreateHero, label, message);
                break;
            case "@@BUHERO":
                DispatchIf(player, RecruitHeroEnabled, NpcTradeAction.RecruitHero, label, message);
                break;
            case "@PLAYDRINK":
                DispatchIf(player, PleaseDrinkEnabled, NpcTradeAction.PlayDrink, label, message);
                break;
            case "@BACK":
                if (player.GoBackScriptLabel.Length == 0)
                    player.GoBackScriptLabel = NpcInteractionState.MainLabel;
                GotoLabel(
                    player,
                    player.GoBackScriptLabel,
                    externalJump: false,
                    useParams: false);
                break;
        }
    }

    private void DispatchIf(
        INpcDialoguePlayer player,
        bool enabled,
        NpcTradeAction action,
        string label,
        string message,
        int mode = 0)
    {
        if (!enabled)
            return;

        if (_dialogueHost is null)
            return;

        _dialogueHost.DispatchTradeCommand(
            this,
            player,
            new NpcTradeCommand(action, label, message, mode));
    }

    private string BuildMerchantAssetName(bool isAddMapName)
    {
        if (!isAddMapName)
            return ScriptName;

        return ScriptName + "-" + (IsFb ? FbName : MapName);
    }

    private bool IsSpecialGlobalNpc() => SpecialRole != NpcSpecialRole.None;

    private bool HasRole(NpcSpecialRole role) => (SpecialRole & role) != 0;

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NpcLifecycle));
    }

    private static bool IsSameText(string left, string right)
    {
        return NpcInteractionState.SameText(left, right);
    }

    private static string ToAsciiUpper(string value)
    {
        char[]? buffer = null;
        for (int i = 0; i < value.Length; i++)
        {
            char current = value[i];
            if (current is < 'a' or > 'z')
                continue;

            buffer ??= value.ToCharArray();
            buffer[i] = (char)(current - ('a' - 'A'));
        }

        return buffer is null ? value : new string(buffer);
    }
}
