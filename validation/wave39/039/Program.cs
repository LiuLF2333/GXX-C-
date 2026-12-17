using GameOfGeeM2.CSharp.M2Engine;

ValidateDelphiAnchors();
ValidateDefaultsAndInitialization();
ValidateScriptLoadingReloadAndCleanup();
ValidateNormalRunVisibilityAndEffigy();
ValidateMerchantRunAndVisibility();
ValidateReloadGhostCleanup();
ValidateDialogueAssociations();
ValidateNpcSayAndUserMessages();
ValidateMerchantSelectionAndNavigation();
ValidateMerchantTradeDispatch();
ValidateNullHostBoundary();

Console.WriteLine("Wave 39 / 039 ObjNpc lifecycle Release checks passed.");

static void ValidateDelphiAnchors()
{
    string objNpc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjNpc.pas"));
    string npcCommon = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "NpcCommon.pas"));
    string definitions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Definition.pas"));

    Check(objNpc.Contains("m_boIsHide := False;", StringComparison.Ordinal) &&
          objNpc.Contains("m_nEffigyOffset := 8;", StringComparison.Ordinal) &&
          objNpc.Contains("m_nValidTime := -1;", StringComparison.Ordinal),
        "Delphi TNormNpc constructor defaults remain the reference");
    Check(objNpc.Contains("procedure TMerchant.ClearScript;", StringComparison.Ordinal) &&
          objNpc.Contains("m_boReclaimItem := False;", StringComparison.Ordinal) &&
          objNpc.Contains("m_boSendmsg: Boolean;", StringComparison.Ordinal),
        "TMerchant constructor and ClearScript anchors are present");
    Check(objNpc.Contains("if (not Player.m_boOffLine) and (not Player.m_boDummyObject) then", StringComparison.Ordinal) &&
          objNpc.Contains("if Pos('ITEMBOX:', UpperCase(sMsg)) > 0 then", StringComparison.Ordinal) &&
          objNpc.Contains("Player.m_ItemBoxNpc := Self;", StringComparison.Ordinal),
        "NPC dialogue suppression and ITEMBOX association anchors are present");
    Check(objNpc.Contains("if (Player.m_NPC <> Self)", StringComparison.Ordinal) &&
          objNpc.Contains("FillChar(Player.m_nVal[0], SizeOf(Player.m_nVal), 0);", StringComparison.Ordinal) &&
          objNpc.Contains("Player.m_NPC := Self;", StringComparison.Ordinal),
        "GotoLable stale-association cleanup anchors are present");
    Check(objNpc.Contains("if PlayObject.m_sScriptGoBackLable = '' then", StringComparison.Ordinal) &&
          objNpc.Contains("PlayObject.m_sScriptGoBackLable := sNF_Main;", StringComparison.Ordinal) &&
          objNpc.Contains("for I := Low(PlayObject.m_sScriptParams) to High(PlayObject.m_sScriptParams) do", StringComparison.Ordinal),
        "Merchant @back fallback and script-parameter cleanup anchors are present");
    Check(objNpc.Contains("if not m_boFixedHideMode then", StringComparison.Ordinal) &&
          objNpc.Contains("SendRefMsg(RM_DISAPPEAR, 0, 0, 0, 0, '');", StringComparison.Ordinal) &&
          objNpc.Contains("SendRefMsg(RM_TURN, m_btDirection, m_nCurrX, m_nCurrY, 0, '')", StringComparison.Ordinal),
        "Merchant fixed-hide visibility transitions match the source contract");
    Check(npcCommon.Contains("sNF_Back = '@back';", StringComparison.Ordinal) &&
          npcCommon.Contains("sNF_Main = '@main';", StringComparison.Ordinal) &&
          definitions.Contains("POISON_STONE = 5;", StringComparison.Ordinal) &&
          definitions.Contains("STATE_TRANSPARENT = 8;", StringComparison.Ordinal) &&
          definitions.Contains("STATE_FROZEN = 12;", StringComparison.Ordinal),
        "Delphi label and auto-color constants are present");

    int marryBranch = objNpc.IndexOf("nNF_GetMarry:", StringComparison.Ordinal);
    int masterBranch = objNpc.IndexOf("nNF_GetMaster:", StringComparison.Ordinal);
    int useItemBranch = objNpc.IndexOf("nNF_UseItemName:", StringComparison.Ordinal);
    Check(marryBranch >= 0 && masterBranch > marryBranch && useItemBranch > masterBranch &&
          objNpc[marryBranch..masterBranch].Contains(
              "GetBackupgWeapon(PlayObject);", StringComparison.Ordinal) &&
          objNpc[masterBranch..useItemBranch].Contains(
              "GetBackupgWeapon(PlayObject);", StringComparison.Ordinal),
        "Delphi GetMarry/GetMaster branches both invoke GetBackupgWeapon");
}

static void ValidateDefaultsAndInitialization()
{
    var addData = new NpcAddData(
        "Awakened",
        9,
        GrayShow: false,
        ScaleShow: false,
        EffigyState1: 11,
        EffigyState2: 22,
        EffigyOffset: 13,
        ValidTime: 7);
    var host = new FakeHost
    {
        TickCountValue = 1234,
        CustomNpcMoveTimeSeconds = 7,
        LoadedAddData = addData
    };

    var normal = new NpcLifecycle(host)
    {
        CharacterName = "Guide",
        DataFileName = "guide.dat",
        Appearance = 10001
    };
    Check(normal.IsQuest && !normal.IsHide && !normal.IsGhost &&
          !normal.AutoChangeColor && normal.AutoChangeColorTick == 1234 &&
          normal.AutoChangeColorTime == 0 && normal.AutoChangeColorIndex == 0 &&
          normal.GlobalNameVariableIndex == -1 && normal.DynamicName.Length == 0 &&
          !normal.IsMapEvent && !normal.IsPlug && normal.LastLabel.Length == 0 &&
          normal.AddName.Length == 0 && normal.AddLevel == 0 &&
          normal.EffigyState1 == 0 && normal.EffigyState2 == 0 &&
          normal.EffigyOffset == 8 && normal.GrayShow && normal.ScaleShow &&
          normal.ValidTime == -1 && normal.ValidTimeTick == 1234 &&
          normal.ScriptFileCrc == 0 && normal.IconFileCrc == 0 &&
          normal.ScriptPath.Length == 0 && !normal.IsInitialized,
        "TNormNpc constructor defaults match ObjNpc.pas");

    var normalSampleHost = new FakeHost();
    normalSampleHost.EnqueueTicks(101, 202);
    var normalSampled = new NpcLifecycle(normalSampleHost);
    Check(normalSampled.AutoChangeColorTick == 101 &&
          normalSampled.ValidTimeTick == 202 &&
          normalSampleHost.TickReadCount == 2,
        "TNormNpc constructor samples MyGetTickCount separately for color and validity");

    var merchantSampleHost = new FakeHost();
    merchantSampleHost.EnqueueTicks(301, 402, 503, 604);
    var merchantSampled = new NpcLifecycle(merchantSampleHost, NpcArchetype.Merchant);
    Check(merchantSampled.AutoChangeColorTick == 301 &&
          merchantSampled.ValidTimeTick == 402 &&
          merchantSampled.RefillGoodsTick == 503 &&
          merchantSampled.ClearExpiredUpgradesTick == 604 &&
          merchantSampleHost.TickReadCount == 4,
        "TMerchant constructor samples four independent lifecycle ticks");

    normal.Initialize();
    Check(normal.IsInitialized &&
          normal.AddName == "Awakened" && normal.AddLevel == 9 &&
          !normal.GrayShow && !normal.ScaleShow &&
          normal.EffigyState1 == 11 && normal.EffigyState2 == 22 &&
          normal.EffigyOffset == 13 && normal.ValidTime == 7 &&
          normal.WalkSpeedMilliseconds == 7000 &&
          normal.InitialWalkSpeedMilliseconds == 7000,
        "Initialize loads add-data and applies custom-NPC walk speed");

    var merchant = new NpcLifecycle(host, NpcArchetype.Merchant);
    Check(merchant.IsMerchant && merchant.PriceRate == 100 &&
          !merchant.FixedHideMode && !merchant.IsCastle && !merchant.IsFb &&
          merchant.FbName.Length == 0 && merchant.Appearance == 0 &&
          merchant.RefillGoodsTick == 1234 && merchant.ClearExpiredUpgradesTick == 1234 &&
          !merchant.BuyEnabled && !merchant.SellEnabled && !merchant.MakeDrugEnabled &&
          !merchant.PricesEnabled && !merchant.StorageEnabled && !merchant.GetBackEnabled &&
          !merchant.BigStorageEnabled && !merchant.BigGetBackEnabled &&
          !merchant.GetNextPageEnabled && !merchant.GetPreviousPageEnabled &&
          !merchant.UpgradeNowEnabled && !merchant.GetBackupNowEnabled &&
          !merchant.RepairEnabled && !merchant.SuperRepairEnabled &&
          !merchant.SendMessageEnabled && !merchant.GetMarriedEnabled &&
          !merchant.GetMasterEnabled && !merchant.UseItemNameEnabled &&
          !merchant.ArmRemoveStoneEnabled && !merchant.GetSellGoldEnabled &&
          !merchant.SellDiscountEnabled && !merchant.BuyDiscountEnabled &&
          !merchant.OfflineMessageEnabled && !merchant.DealGoldEnabled &&
          !merchant.CreateHeroNameEnabled && !merchant.UpgradeNewEnabled &&
          !merchant.PleaseDrinkEnabled && !merchant.MakeWineEnabled &&
          !merchant.RecruitHeroEnabled && !merchant.ReclaimItemEnabled,
        "TMerchant constructor defaults match ObjNpc.pas");

    NpcInteractionState.SplitAtCarriageReturn("@main\rpayload", out string label, out string rest);
    NpcInteractionState.SplitAtCarriageReturn("\r\rlabel\rpayload", out string trimmedLabel, out string trimmedRest);
    NpcInteractionState.SplitAtCarriageReturn("\r\r", out string emptyLabel, out string emptyRest);
    Check(label == "@main" && rest == "payload" &&
          trimmedLabel == "label" && trimmedRest == "payload" &&
          emptyLabel.Length == 0 && emptyRest.Length == 0,
        "GetValidStr3_Ex label splitting preserves the payload and drops leading CR dividers");
}

static void ValidateScriptLoadingReloadAndCleanup()
{
    var host = new FakeHost();
    var questNpc = new NpcLifecycle(host)
    {
        CharacterName = "Guide",
        MapName = "0",
        FilePath = "Ignored\\"
    };
    NpcAssetLoadRequest request = questNpc.LoadNpcScript();
    Check(request == new NpcAssetLoadRequest(
            NpcAssetKind.Script, NpcLifecycle.NpcDefDirectory, "Guide-0", false, true) &&
          questNpc.ScriptPath == NpcLifecycle.NpcDefDirectory &&
          host.AssetRequests.SequenceEqual(
          [
              request,
              new NpcAssetLoadRequest(
                  NpcAssetKind.Icon, NpcLifecycle.NpcIconsDirectory, "Guide-0", false, true)
          ]),
        "quest NPC loads Npc_def script and NpcIcons icon using name-map");

    host.AssetRequests.Clear();
    var nonQuest = new NpcLifecycle(host)
    {
        CharacterName = "QGlobal",
        MapName = "0",
        FilePath = "Custom\\",
        IsQuest = false
    };
    request = nonQuest.LoadNpcScript();
    Check(request == new NpcAssetLoadRequest(
            NpcAssetKind.Script, "Custom\\", "QGlobal", false, false) &&
          nonQuest.ScriptPath == "Custom\\" &&
          host.AssetRequests.Count == 1 &&
          nonQuest.LoadNpcIconFile() is null &&
          host.AssetRequests.Count == 1,
        "non-quest NPC loads only its script from m_sFilePath");

    host.AssetRequests.Clear();
    var merchant = new NpcLifecycle(host, NpcArchetype.Merchant)
    {
        ScriptName = "Shop",
        MapName = "m1",
        FilePath = "Ignored\\"
    };
    request = merchant.LoadNpcScript();
    Check(request.Name == "Shop-m1" &&
          request.Directory == NpcLifecycle.MarketDefDirectory &&
          merchant.ScriptPath == NpcLifecycle.MarketDefDirectory &&
          host.AssetRequests.Select(static item => item.Kind)
              .SequenceEqual([NpcAssetKind.Script, NpcAssetKind.Icon]) &&
          host.AssetRequests[1].Directory == NpcLifecycle.NpcIconsDirectory &&
          host.AssetRequests[1].Name == "Shop-m1",
        "Merchant loads Market_Def script followed by its icon");

    host.AssetRequests.Clear();
    Check(merchant.LoadNpcScript(isAddMapName: false).Name == "Shop" &&
          merchant.LoadNpcIconFile(isAddMapName: false) is { Name: "Shop" } &&
          host.AssetRequests.Count == 3,
        "Merchant reload without map suffix uses m_sScript only");
    merchant.IsFb = true;
    merchant.FbName = "dungeon";
    Check(merchant.LoadNpcScript().Name == "Shop-dungeon" &&
          merchant.LoadNpcScript(isAddMapName: false).Name == "Shop",
        "Merchant instance-map names override MapName only when map suffix is requested");

    merchant.BuyEnabled = true;
    merchant.SellEnabled = true;
    merchant.MakeDrugEnabled = true;
    merchant.PricesEnabled = true;
    merchant.StorageEnabled = true;
    merchant.GetBackEnabled = true;
    merchant.BigStorageEnabled = true;
    merchant.BigGetBackEnabled = true;
    merchant.GetNextPageEnabled = true;
    merchant.GetPreviousPageEnabled = true;
    merchant.UpgradeNowEnabled = true;
    merchant.GetBackupNowEnabled = true;
    merchant.RepairEnabled = true;
    merchant.SuperRepairEnabled = true;
    merchant.GetMarriedEnabled = true;
    merchant.GetMasterEnabled = true;
    merchant.UseItemNameEnabled = true;
    merchant.CreateHeroNameEnabled = true;
    merchant.GetSellGoldEnabled = true;
    merchant.SellDiscountEnabled = true;
    merchant.BuyDiscountEnabled = true;
    merchant.OfflineMessageEnabled = true;
    merchant.DealGoldEnabled = true;
    merchant.PleaseDrinkEnabled = true;
    merchant.MakeWineEnabled = true;
    merchant.RecruitHeroEnabled = true;
    merchant.ReclaimItemEnabled = true;
    merchant.SendMessageEnabled = true;
    merchant.UpgradeNewEnabled = true;
    merchant.ArmRemoveStoneEnabled = true;
    merchant.Interaction.AddSelectLabel("@blocked");
    merchant.AddName = "Keep";
    merchant.EffigyOffset = 15;

    merchant.ClearScript();
    Check(!merchant.BuyEnabled && !merchant.SellEnabled && !merchant.MakeDrugEnabled &&
          !merchant.PricesEnabled && !merchant.StorageEnabled && !merchant.GetBackEnabled &&
          !merchant.BigStorageEnabled && !merchant.BigGetBackEnabled &&
          !merchant.GetNextPageEnabled && !merchant.GetPreviousPageEnabled &&
          !merchant.UpgradeNowEnabled && !merchant.GetBackupNowEnabled &&
          !merchant.RepairEnabled && !merchant.SuperRepairEnabled &&
          !merchant.GetMarriedEnabled && !merchant.GetMasterEnabled &&
          !merchant.UseItemNameEnabled && !merchant.CreateHeroNameEnabled &&
          !merchant.GetSellGoldEnabled && !merchant.SellDiscountEnabled &&
          !merchant.BuyDiscountEnabled && !merchant.OfflineMessageEnabled &&
          !merchant.DealGoldEnabled && !merchant.PleaseDrinkEnabled &&
          !merchant.MakeWineEnabled && !merchant.RecruitHeroEnabled &&
          !merchant.ReclaimItemEnabled,
        "TMerchant.ClearScript clears the exact 27 transactional command flags");
    Check(merchant.SendMessageEnabled && merchant.UpgradeNewEnabled &&
          merchant.ArmRemoveStoneEnabled && merchant.IsFb &&
          merchant.Interaction.AllowSelect("@free") &&
          !merchant.Interaction.AllowSelect("@blocked-child") &&
          merchant.AddName == "Keep" && merchant.EffigyOffset == 15,
        "ClearScript preserves four Delphi-omitted flags, add-data, and blocked labels");

    host.AssetRequests.Clear();
    host.ScriptChanged = false;
    merchant.BuyEnabled = true;
    Check(!merchant.Reload() &&
          merchant.BuyEnabled &&
          host.AssetRequests.Count == 1 &&
          host.AssetRequests[0].Kind == NpcAssetKind.Icon,
        "unchanged reload only reloads the icon and keeps trade flags");

    host.AssetRequests.Clear();
    host.ScriptChanged = true;
    merchant.BuyEnabled = true;
    bool sawClearedFlags = false;
    host.AssetObserver = (npc, asset) =>
    {
        if (asset.Kind == NpcAssetKind.Script)
            sawClearedFlags = !npc.BuyEnabled;
    };
    Check(merchant.Reload() &&
          sawClearedFlags &&
          !merchant.BuyEnabled &&
          host.AssetRequests.SequenceEqual(
          [
              new NpcAssetLoadRequest(
                  NpcAssetKind.Script, NpcLifecycle.MarketDefDirectory, "Shop-dungeon", true, true),
              new NpcAssetLoadRequest(
                  NpcAssetKind.Icon, NpcLifecycle.NpcIconsDirectory, "Shop-dungeon", true, true)
          ]),
        "changed reload calls ClearScript before LoadNpcScript");
    host.AssetObserver = null;

    merchant.MakeGhost();
    host.AssetRequests.Clear();
    host.ScriptChanged = true;
    Check(!merchant.Reload() && host.AssetRequests.Count == 0,
        "ReloadMerchantList skips ghost merchants before checking assets");

    var disposableHost = new FakeHost();
    var disposable = new NpcLifecycle(disposableHost, NpcArchetype.Merchant)
    {
        DataFileName = "state.ini",
        AddName = "Saved",
        AddLevel = 3,
        EffigyState1 = 44,
        EffigyState2 = 55,
        EffigyOffset = 17,
        ValidTime = 8,
        Master = new object()
    };
    disposable.BuyEnabled = true;
    disposable.SendMessageEnabled = true;
    disposable.Interaction.AddSelectLabel("@blocked");
    disposable.CallFileCrcs["called.txt"] = 99;
    disposable.Dispose();
    disposable.Dispose();
    Check(disposable.IsDisposed &&
          disposable.Master is null &&
          !disposable.BuyEnabled &&
          disposable.SendMessageEnabled &&
          disposable.Interaction.NoUserSelectLabels.Count == 0 &&
          disposable.CallFileCrcs.Count == 0 &&
          disposableHost.SavedAddData is { } saved &&
          saved.AddName == "Saved" && saved.AddLevel == 3 &&
          saved.EffigyState1 == 44 && saved.EffigyState2 == 55 &&
          saved.EffigyOffset == 17 && saved.ValidTime == 8 &&
          disposableHost.SaveCount == 1,
        "Dispose clears script/lists, saves add-data once, and marks the NPC disposed");
    CheckThrows<ObjectDisposedException>(
        () => disposable.LoadNpcScript(),
        "methods reject calls after disposal");
}

static void ValidateNormalRunVisibilityAndEffigy()
{
    var host = new FakeHost { TickCountValue = 1000 };
    var npc = new NpcLifecycle(host)
    {
        CharacterName = "Vendor",
        HasMap = true,
        Appearance = 273,
        ValidTime = 2,
        EffigyState1 = 1,
        EffigyState2 = 2,
        AddName = "Mage",
        AddLevel = 4,
        EffigyOffset = 12,
        GrayShow = false,
        ScaleShow = false,
        Master = new object()
    };

    host.TickCountValue = 60_999;
    npc.Run();
    Check(npc.ValidTime == 2 && npc.Master is null,
        "effigy countdown is not decremented before 60,000 ms and Run clears Master");

    host.EnqueueTicks(61_000, 77_777);
    npc.Run();
    Check(npc.ValidTime == 1 && npc.ValidTimeTick == 77_777 &&
          npc.EffigyState1 == 1 && npc.EffigyState2 == 2,
        "effigy countdown decrements after 60,000 ms and resamples MyGetTickCount for the tick");

    host.TickCountValue = 137_777;
    npc.Run();
    Check(npc.ValidTime == 0 && npc.EffigyState1 == 1 &&
          npc.EffigyState2 == 2 && host.EffigyImages.Count == 0,
        "countdown reaching zero waits for the next Run before resetting the effigy");

    host.TickCountValue = 200_000;
    npc.Run();
    Check(npc.ValidTime == -1 &&
          npc.EffigyState1 == 0 && npc.EffigyState2 == 0 &&
          npc.AddName.Length == 0 && npc.AddLevel == 0 &&
          npc.EffigyOffset == 0 && npc.GrayShow && npc.ScaleShow &&
          host.EffigyImages.Count == 1 &&
          host.EffigyImages[0] == new NpcEffigyImage(
              0, 0, "Vendor\\", 0, true, true),
        "ValidTime zero resets add-data and sends the first-player RM_SETNPCIMAGE payload");

    var guardedHost = new FakeHost { TickCountValue = 5000 };
    var wrongAppearance = new NpcLifecycle(guardedHost)
    {
        HasMap = true,
        Appearance = 272,
        ValidTime = 0,
        EffigyState1 = 3
    };
    wrongAppearance.Run();
    Check(wrongAppearance.ValidTime == 0 && wrongAppearance.EffigyState1 == 3,
        "effigy expiry is gated on appearance 273");
    var noMap = new NpcLifecycle(guardedHost)
    {
        HasMap = false,
        Appearance = 273,
        ValidTime = 0,
        EffigyState1 = 3
    };
    noMap.Run();
    Check(noMap.ValidTime == 0 && noMap.EffigyState1 == 3,
        "effigy expiry is gated on m_PEnvir being non-null");

    var nameHost = new FakeHost();
    nameHost.GlobalNames[3] = "Hero";
    var named = new NpcLifecycle(nameHost)
    {
        CharacterName = "Old",
        GlobalNameVariableIndex = 3
    };
    named.Run();
    Check(named.DynamicName == "Hero" && named.CharacterName == "Hero" &&
          nameHost.ShowNameChangeCount == 1,
        "dynamic global name updates m_sDynamicName/m_sCharName and calls RefShowName");
    nameHost.GlobalNames[3] = "hERO";
    named.Run();
    Check(named.DynamicName == "Hero" && named.CharacterName == "Hero" &&
          nameHost.ShowNameChangeCount == 1,
        "dynamic name comparison follows Delphi CompareText ASCII folding");
    nameHost.GlobalNames[3] = "NewName";
    named.Run();
    Check(named.DynamicName == "NewName" && named.CharacterName == "NewName" &&
          nameHost.ShowNameChangeCount == 2,
        "real dynamic name changes refresh the visible name");
    named.GlobalNameVariableIndex = 1000;
    int reads = nameHost.GlobalReads;
    named.Run();
    Check(nameHost.GlobalReads == reads,
        "global name indices outside 0..999 are ignored");

    var colorHost = new FakeHost { TickCountValue = 1000 };
    var colored = new NpcLifecycle(colorHost)
    {
        AutoChangeColor = true,
        AutoChangeColorTime = 100,
        CharStatusEx = 0x12345678u
    };
    colorHost.TickCountValue = 1100;
    colored.Run();
    Check(colorHost.Statuses.Count == 0 && colored.AutoChangeColorIndex == 0,
        "auto-color timer uses a strict greater-than comparison");

    int[] expectedStates = [8, 5, 4, 68, 0, 2, 1, 12, 8];
    uint mask = 0xFFFFFu;
    uint baseTick = 1000;
    for (int i = 0; i < expectedStates.Length; i++)
    {
        uint conditionTick = baseTick + 101;
        uint assignedTick = conditionTick + 50;
        colorHost.EnqueueTicks(conditionTick, assignedTick);
        colored.Run();
        uint expectedStatus = (0x12345678u & mask)
            | (0x80000000u >> (expectedStates[i] & 31));
        Check(colored.CharStatus == expectedStatus &&
              colored.AutoChangeColorTick == assignedTick &&
              colorHost.Statuses.Count == i + 1 &&
              colorHost.Statuses[i] == expectedStatus,
            $"auto-color step {i} matches STATE/POISON status mask");
        baseTick = assignedTick;
    }

    Check(colored.AutoChangeColorIndex == 1,
        "Delphi increments after the default index reset, leaving index 1 after the eighth state");
}

static void ValidateMerchantRunAndVisibility()
{
    var host = new FakeHost { TickCountValue = 1000, CastleUnderWar = true };
    host.GlobalNames[0] = "Changed";
    var merchant = new NpcLifecycle(host, NpcArchetype.Merchant)
    {
        CharacterName = "Trader",
        IsCastle = true,
        Appearance = 10001,
        MovePointCount = 1,
        GlobalNameVariableIndex = 0,
        Master = new object()
    };

    merchant.Run();
    Check(merchant.FixedHideMode &&
          host.ReferenceMessages.SequenceEqual([(merchant, NpcVisibilityMessage.Disappear)]) &&
          merchant.Master is not null &&
          merchant.CharacterName == "Trader" &&
          host.ShowNameChangeCount == 0,
        "castle war hides a merchant once and suppresses inherited TNormNpc.Run");

    merchant.Run();
    Check(merchant.FixedHideMode && host.ReferenceMessages.Count == 1,
        "repeated war ticks do not resend RM_DISAPPEAR");

    host.CastleUnderWar = false;
    merchant.Run();
    Check(!merchant.FixedHideMode &&
          host.ReferenceMessages.Count == 2 &&
          host.ReferenceMessages[1].Message == NpcVisibilityMessage.Turn &&
          merchant.Master is null &&
          merchant.CharacterName == "Changed" &&
          host.ShowNameChangeCount == 1,
        "leaving war restores moving custom NPCs with RM_TURN and resumes inherited Run");

    var staticHost = new FakeHost { TickCountValue = 1000 };
    var staticMerchant = new NpcLifecycle(staticHost, NpcArchetype.Merchant)
    {
        FixedHideMode = true,
        Appearance = 500
    };
    staticMerchant.Run();
    Check(!staticMerchant.FixedHideMode &&
          staticHost.ReferenceMessages.SequenceEqual(
              [(staticMerchant, NpcVisibilityMessage.Hit)]),
        "leaving fixed hide without a moving custom appearance sends RM_HIT");

    var timerHost = new FakeHost { TickCountValue = 1000 };
    var timedMerchant = new NpcLifecycle(timerHost, NpcArchetype.Merchant);
    timerHost.EnqueueTicks(31_001, 31_002, 601_001, 700_000);
    int readsBefore = timerHost.TickReadCount;
    timedMerchant.Run();
    Check(timedMerchant.RefillGoodsTick == 31_002 &&
          timedMerchant.ClearExpiredUpgradesTick == 700_000 &&
          timerHost.RefillCount == 1 &&
          timerHost.ClearExpiredCount == 1 &&
          timerHost.TickReadCount == readsBefore + 4,
        "TMerchant.Run samples MyGetTickCount again when assigning refill/expiry ticks");

    var errorHost = new FakeHost { TickCountValue = 1000, ThrowOnRefill = true };
    var errorMerchant = new NpcLifecycle(errorHost, NpcArchetype.Merchant)
    {
        AutoChangeColor = true,
        AutoChangeColorTime = 1,
        GlobalNameVariableIndex = 0
    };
    errorHost.GlobalNames[0] = "AfterError";
    errorHost.EnqueueTicks(31_001, 31_002);
    errorMerchant.Run();
    Check(errorHost.Logs.Contains("[Exception] TMerchant.Run... Code = 0") &&
          errorHost.Logs.Contains("synthetic refill failure") &&
          errorMerchant.CharacterName == "AfterError",
        "TMerchant.Run refill failure logs Code 0 and inherited Run still executes");

    var clearErrorHost = new FakeHost
    {
        TickCountValue = 1000,
        ThrowOnClearExpired = true
    };
    var clearErrorMerchant = new NpcLifecycle(clearErrorHost, NpcArchetype.Merchant);
    clearErrorHost.EnqueueTicks(31_001, 31_002, 700_000, 700_001);
    clearErrorMerchant.Run();
    Check(clearErrorHost.Logs.Contains("[Exception] TMerchant.Run... Code = 1") &&
          clearErrorHost.Logs.Contains("synthetic clear-expiry failure") &&
          clearErrorHost.RefillCount == 1 &&
          clearErrorHost.ClearExpiredCount == 1,
        "TMerchant.Run expiry-cleanup failure logs Code 1");

    var visibilityErrorHost = new FakeHost
    {
        TickCountValue = 1000,
        CastleUnderWar = true,
        ThrowOnCastleWarCheck = true
    };
    var visibilityErrorMerchant = new NpcLifecycle(
        visibilityErrorHost,
        NpcArchetype.Merchant)
    {
        IsCastle = true
    };
    visibilityErrorMerchant.Run();
    Check(visibilityErrorHost.Logs.Contains("[Exception] TMerchant.Run... Code = 3") &&
          visibilityErrorHost.Logs.Contains("synthetic castle-war failure") &&
          !visibilityErrorMerchant.FixedHideMode,
        "TMerchant.Run visibility failure logs Code 3 without entering fixed hide");
}

static void ValidateReloadGhostCleanup()
{
    var host = new FakeHost { TickCountValue = 1234 };
    var visible = new NpcLifecycle(host, NpcArchetype.Merchant)
    {
        CharacterName = "Visible",
        ListFlag = -1,
        IsHide = false
    };
    var hidden = new NpcLifecycle(host, NpcArchetype.Merchant)
    {
        CharacterName = "Hidden",
        ListFlag = -1,
        IsHide = true
    };
    var normal = new NpcLifecycle(host)
    {
        CharacterName = "Normal",
        ListFlag = -1
    };
    var player1 = new FakePlayer { CurrentNpc = visible, ItemBoxNpc = visible };
    var player2 = new FakePlayer { CurrentNpc = visible, ItemBoxNpc = hidden };
    object keptScript = new();
    player1.CurrentScript = keptScript;
    player2.CurrentScript = keptScript;
    player1.ScriptVariables[7] = 9;
    player2.ScriptVariables[19] = 4;

    NpcLifecycle.ApplyReloadCleanup(
        new NpcLifecycle[] { null!, visible, hidden, normal },
        new INpcDialoguePlayer[] { null!, player1, player2 });

    Check(visible.IsGhost && hidden.IsGhost && !normal.IsGhost &&
          visible.GhostTick == 1234 && hidden.GhostTick == 1234,
        "only invalid merchants are ghosted by reload cleanup");
    Check(host.ReferenceMessages.SequenceEqual(
          [
              (visible, NpcVisibilityMessage.Disappear),
              (visible, NpcVisibilityMessage.Disappear),
              (hidden, NpcVisibilityMessage.Disappear)
          ]) &&
          host.GhostHooks.SequenceEqual([visible, hidden]),
        "MakeGhost always disappears; visible invalid merchants get the extra LoadNpcList disappear");
    Check(player1.CurrentNpc is null && player1.ItemBoxNpc is null &&
          player2.CurrentNpc is null && player2.ItemBoxNpc is null &&
          ReferenceEquals(player1.CurrentScript, keptScript) &&
          ReferenceEquals(player2.CurrentScript, keptScript) &&
          player1.ScriptVariables[7] == 9 && player2.ScriptVariables[19] == 4,
        "reload clears only player m_NPC and m_ItemBoxNpc associations");
}

static void ValidateDialogueAssociations()
{
    var host = new FakeHost();
    var npc = new NpcLifecycle(host);
    object otherNpc = new();
    object otherScript = new();
    var player = new FakePlayer
    {
        CurrentNpc = otherNpc,
        CurrentScript = otherScript
    };
    player.ScriptVariables[5] = 9;
    host.SelectLabelHandler = (_, _, _, _) => NpcLabelResolution.NotFound;
    Check(!npc.GotoLabel(player, "@missing") &&
          player.CurrentNpc is null && player.CurrentScript is null &&
          player.ClearScriptVariableCalls == 1 &&
          player.ScriptVariables.All(static value => value == 0) &&
          host.ExecuteLabelRequests.Count == 0,
        "GotoLable clears stale non-global NPC/script/P-variable associations before lookup");

    object mainScript = new();
    player.CurrentNpc = npc;
    player.CurrentScript = otherScript;
    player.ScriptVariables[2] = 8;
    host.SelectLabelHandler = (_, _, label, main) =>
        main && label.Equals("@main", StringComparison.OrdinalIgnoreCase)
            ? NpcLabelResolution.ForMainLabel(mainScript)
            : NpcLabelResolution.NotFound;
    Check(npc.GotoLabel(player, "@MAIN") &&
          ReferenceEquals(player.CurrentNpc, npc) &&
          ReferenceEquals(player.CurrentScript, mainScript) &&
          player.ScriptVariables.All(static value => value == 0) &&
          host.ExecuteLabelRequests.Count == 1,
        "found @main clears P variables when no stale cleanup happened and associates the NPC");

    bool callbackSawStaleCleanup = false;
    player.CurrentNpc = otherNpc;
    player.CurrentScript = otherScript;
    player.ScriptVariables[10] = 3;
    host.ExecuteLabelRequests.Clear();
    host.SelectLabelHandler = (_, p, _, main) =>
    {
        callbackSawStaleCleanup = p.CurrentNpc is null &&
            p.CurrentScript is null &&
            p.ScriptVariables.All(static value => value == 0);
        return main ? NpcLabelResolution.ForMainLabel(mainScript) : NpcLabelResolution.NotFound;
    };
    Check(npc.GotoLabel(player, "@main") &&
          callbackSawStaleCleanup &&
          ReferenceEquals(player.CurrentNpc, npc) &&
          ReferenceEquals(player.CurrentScript, mainScript),
        "stale cleanup happens before host script selection");

    object currentScript = new();
    player.CurrentNpc = npc;
    player.CurrentScript = currentScript;
    host.ExecuteLabelRequests.Clear();
    host.SelectLabelHandler = (_, _, _, _) => NpcLabelResolution.CurrentScript(null);
    Check(npc.GotoLabel(player, "@sub", externalJump: false, useParams: true) &&
          ReferenceEquals(player.CurrentNpc, npc) &&
          ReferenceEquals(player.CurrentScript, currentScript) &&
          host.ExecuteLabelRequests.SequenceEqual([("@sub", false, true)]),
        "current-script fallback preserves existing player associations");

    HostResolution(npc, player, host, NpcLabelResolution.EligibleFallback(mainScript));
    player.CurrentNpc = otherNpc;
    player.CurrentScript = otherScript;
    Check(npc.GotoLabel(player, "@fallback") &&
          ReferenceEquals(player.CurrentNpc, npc) &&
          ReferenceEquals(player.CurrentScript, mainScript),
        "eligible fallback associates both script and NPC for ordinary NPCs");

    host.ExecuteLabelRequests.Clear();
    host.SelectLabelHandler = (_, _, _, _) =>
        NpcLabelResolution.EligibleFallback(mainScript, labelExists: false);
    npc.LastLabel = "@previous";
    player.CurrentNpc = null;
    player.CurrentScript = null;
    Check(!npc.GotoLabel(player, "@missing-in-script") &&
          npc.LastLabel == "@missing-in-script" &&
          ReferenceEquals(player.CurrentNpc, npc) &&
          ReferenceEquals(player.CurrentScript, mainScript) &&
          host.ExecuteLabelRequests.Count == 0,
        "missing label keeps selected eligible script/NPC and updates m_sLastLabel");

    host.SelectLabelHandler = (_, _, _, _) =>
        NpcLabelResolution.EligibleFallback(mainScript, labelExists: false);
    var missingGlobal = new NpcLifecycle(host, NpcArchetype.NormalNpc, NpcSpecialRole.Mission);
    var missingGlobalPlayer = new FakePlayer
    {
        CurrentNpc = otherNpc,
        CurrentScript = otherScript
    };
    missingGlobalPlayer.ScriptVariables[4] = 11;
    Check(!missingGlobal.GotoLabel(missingGlobalPlayer, "@missing-global") &&
          missingGlobal.LastLabel == "@missing-global" &&
          ReferenceEquals(missingGlobalPlayer.CurrentScript, mainScript) &&
          ReferenceEquals(missingGlobalPlayer.CurrentNpc, otherNpc) &&
          missingGlobalPlayer.ScriptVariables[4] == 11,
        "special global missing-label fallback selects script without taking player NPC ownership");

    npc.LastLabel = "@unchanged";
    host.SelectLabelHandler = (_, _, _, _) => NpcLabelResolution.NotFound;
    Check(!npc.GotoLabel(player, "@no-script") && npc.LastLabel == "@unchanged",
        "NotFound without a selected script does not update m_sLastLabel");

    foreach (NpcSpecialRole role in new[]
             {
                 NpcSpecialRole.Function,
                 NpcSpecialRole.Manage,
                 NpcSpecialRole.Robot,
                 NpcSpecialRole.Mission,
                 NpcSpecialRole.Batter
             })
    {
        var globalNpc = new NpcLifecycle(host, NpcArchetype.NormalNpc, role);
        var globalPlayer = new FakePlayer
        {
            CurrentNpc = otherNpc,
            CurrentScript = otherScript
        };
        globalPlayer.ScriptVariables[12] = 7;
        HostResolution(globalNpc, globalPlayer, host, NpcLabelResolution.EligibleFallback(mainScript));
        Check(globalNpc.GotoLabel(globalPlayer, "@fallback") &&
              ReferenceEquals(globalPlayer.CurrentScript, mainScript) &&
              ReferenceEquals(globalPlayer.CurrentNpc, otherNpc) &&
              globalPlayer.ScriptVariables[12] == 7,
            $"{role} fallback preserves player m_NPC and P variables");
    }

    host.ExecuteLabelRequests.Clear();
    host.SelectLabelHandler = (_, _, _, _) =>
        NpcLabelResolution.ForMainLabel(mainScript, allowsExternalJump: false);
    player.CurrentNpc = npc;
    Check(npc.GotoLabel(player, "@blocked-external", externalJump: true) &&
          npc.LastLabel == "@blocked-external" &&
          host.ExecuteLabelRequests.Count == 0,
        "GotoLable returns true but does not execute non-external labels on external jump");

    var clickHost = new FakeHost();
    var clickNpc = new NpcLifecycle(clickHost);
    var clickPlayer = new FakePlayer
    {
        ScriptGotoCount = 4,
        CurrentScriptLabel = "@old",
        GoBackScriptLabel = "@older",
        RandomString = "rnd",
        InputData = "input",
        SelectedNpcItemName = "item"
    };
    clickPlayer.ScriptParameters[4] = "keep";
    clickHost.SelectLabelHandler = (_, _, _, main) =>
        main ? NpcLabelResolution.ForMainLabel(mainScript) : NpcLabelResolution.NotFound;
    clickNpc.Click(clickPlayer);
    Check(clickPlayer.ScriptGotoCount == 0 &&
          clickPlayer.CurrentScriptLabel.Length == 0 &&
          clickPlayer.GoBackScriptLabel.Length == 0 &&
          clickPlayer.RandomString.Length == 0 &&
          clickPlayer.InputData.Length == 0 &&
          clickPlayer.SelectedNpcItemName.Length == 0 &&
          clickPlayer.ScriptParameters[4] == "keep" &&
          clickHost.ExecuteLabelRequests.SequenceEqual([("@main", false, false)]),
        "TNormNpc.Click resets six fields and enters @main without clearing script parameters");

    var heroHost = new FakeHost();
    object heroScript = new();
    heroHost.SelectLabelHandler = (_, _, label, _) =>
        label == NpcInteractionState.HeroMapLabel
            ? NpcLabelResolution.EligibleFallback(heroScript)
            : NpcLabelResolution.NotFound;
    var heroNpc = new NpcLifecycle(heroHost);
    var heroPlayer = new FakePlayer();
    heroNpc.Select(heroPlayer, "@HeroMap\r");
    Check(heroPlayer.GotoCalls.Count == 0 &&
          heroHost.SelectRequests.SequenceEqual([("@HeroMap", false)]) &&
          heroHost.ExecuteLabelRequests.SequenceEqual([("@HeroMap", false, false)]) &&
          ReferenceEquals(heroPlayer.CurrentNpc, heroNpc) &&
          ReferenceEquals(heroPlayer.CurrentScript, heroScript),
        "normal NPC @HeroMap routes inherited GotoLable through the lifecycle host");

    heroHost.SelectRequests.Clear();
    heroHost.ExecuteLabelRequests.Clear();
    var heroMerchant = new NpcLifecycle(heroHost, NpcArchetype.Merchant);
    var heroMerchantPlayer = new FakePlayer();
    heroMerchant.Select(heroMerchantPlayer, "@HeroMap\r");
    Check(heroMerchantPlayer.GotoCalls.Count == 0 &&
          heroHost.SelectRequests.SequenceEqual([("@HeroMap", false), ("@HeroMap", false)]) &&
          heroHost.ExecuteLabelRequests.SequenceEqual(
              [("@HeroMap", false, false), ("@HeroMap", false, true)]) &&
          heroMerchantPlayer.ScriptParameters.All(static value => value.Length == 0),
        "merchant @HeroMap runs inherited and merchant GotoLable host paths");

    var interaction = new NpcInteractionState();
    var asciiPlayer = new FakePlayer
    {
        CurrentScriptLabel = "@base",
        GoBackScriptLabel = "@parent"
    };
    interaction.UserSelect(asciiPlayer, "@bac\u212A\r");
    Check(asciiPlayer.CurrentScriptLabel == "@bac\u212A" &&
          asciiPlayer.GoBackScriptLabel == "@base",
        "@back uses Delphi ASCII SameText and does not fold Unicode Kelvin sign to k");

    static void HostResolution(
        NpcLifecycle target,
        FakePlayer targetPlayer,
        FakeHost targetHost,
        NpcLabelResolution resolution)
    {
        _ = target;
        _ = targetPlayer;
        targetHost.SelectLabelHandler = (_, _, _, _) => resolution;
    }
}

static void ValidateNpcSayAndUserMessages()
{
    var host = new FakeHost { IsUseNpcDisabled = true };
    var npc = new NpcLifecycle(host) { CharacterName = "Alice" };
    var player = new FakePlayer();
    npc.SendNpcSay(player, "@menu", "hello", firstMessage: true);
    Check(host.MerchantSays.Count == 0 && player.ItemBoxNpc is null,
        "boDisableUseNpc suppresses NPC say before ITEMBOX association");

    host.IsUseNpcDisabled = false;
    player.IsOffline = true;
    npc.SendNpcSay(player, "@menu", "hello", firstMessage: false);
    Check(host.MerchantSays.Count == 0,
        "offline players do not receive NPC dialogue");
    player.IsOffline = false;
    player.IsDummyObject = true;
    npc.SendNpcSay(player, "@menu", "hello", firstMessage: false);
    Check(host.MerchantSays.Count == 0,
        "dummy players do not receive NPC dialogue");

    player.IsDummyObject = false;
    host.ExpandMerchantSayHandler = (_, _) => "<expanded itembox:1>";
    npc.SendNpcSay(player, "@menu", "raw", firstMessage: true);
    Check(ReferenceEquals(player.ItemBoxNpc, npc) &&
          host.RefreshedMessages.SequenceEqual(["<expanded itembox:1>"]) &&
          host.MerchantSays.SequenceEqual(
              [(player, "Alice\r<expanded itembox:1>", true)]),
        "SendMerChantSay associates ITEMBOX on expanded text and prefixes character name");

    var missionNpc = new NpcLifecycle(host, NpcArchetype.NormalNpc, NpcSpecialRole.Mission)
    {
        CharacterName = "Mission"
    };
    host.MerchantSays.Clear();
    missionNpc.SendNpcSay(player, string.Empty, "message", firstMessage: false);
    missionNpc.SendNpcSay(player, "@label", "message2", firstMessage: false);
    Check(host.MerchantSays.SequenceEqual(
          [
              (player, "<expanded itembox:1>", false),
              (player, "@label\r<expanded itembox:1>", false)
          ]),
        "mission NPC dialogue uses label fallback and CR-prefixes non-empty labels");

    var emptyNameNpc = new NpcLifecycle(host);
    host.MerchantSays.Clear();
    emptyNameNpc.SendNpcSay(player, "@ignored", "body", firstMessage: false);
    Check(host.MerchantSays.SequenceEqual([(player, "<expanded itembox:1>", false)]),
        "ordinary NPC with empty character name sends the body without a name prefix");

    host.IsUseNpcDisabled = true;
    host.MerchantSays.Clear();
    npc.SendMessageToUser(player, "notice", showNpcName: true);
    Check(host.MerchantSays.Count == 0,
        "SendMsgToUser respects boDisableUseNpc");
    host.IsUseNpcDisabled = false;
    player.IsOffline = true;
    npc.SendMessageToUser(player, "notice", showNpcName: true);
    npc.SendMessageToUser(player, "notice", showNpcName: false);
    Check(host.MerchantSays.SequenceEqual(
          [
              (player, "Alice/notice", false),
              (player, "notice", false)
          ]),
        "SendMsgToUser uses character-name slash payload and does not suppress offline players");

    host.IsUseNpcDisabled = true;
    host.MenuMessages.Clear();
    npc.MessageBox(player, "menu");
    Check(host.MenuMessages.SequenceEqual([(npc, player, "<line:menu>")]),
        "MessageBox expands line variables and sends RM_MENU_OK even when NPC say is disabled");

    var customHost = new FakeHost { IsCustomMessageEnabled = false };
    var customNpc = new NpcLifecycle(customHost);
    var customPlayer = new FakePlayer { IsSendMsgFlag = true };
    customNpc.SendCustomMessage(customPlayer, "hello");
    Check(customHost.SystemMessages.SequenceEqual(
              [(customPlayer, NpcLifecycle.CustomMessageUnavailableText, true, true)]) &&
          customHost.Broadcasts.Count == 0 && customPlayer.IsSendMsgFlag,
        "disabled custom-message feature shows the red hint and preserves send flag");

    customHost.IsCustomMessageEnabled = true;
    customHost.FilterHandler = _ => (true, string.Empty);
    customNpc.SendCustomMessage(customPlayer, "hello");
    Check(customHost.Broadcasts.Count == 0 && customPlayer.IsSendMsgFlag,
        "filtering to an empty message exits before consuming the send flag");

    customHost.FilterHandler = _ => (true, "clean");
    customNpc.SendCustomMessage(customPlayer, "dirty");
    Check(customHost.Broadcasts.SequenceEqual(["Player: clean"]) &&
          customPlayer.IsSendMsgFlag == false,
        "non-empty filtered custom message broadcasts and consumes m_boSendMsgFlag");

    customHost.FilterCalls = 0;
    customNpc.SendCustomMessage(customPlayer, "again");
    Check(customHost.FilterCalls == 1 && customHost.Broadcasts.Count == 1 &&
          !customPlayer.IsSendMsgFlag,
        "filtering still runs when m_boSendMsgFlag is false");
}

static void ValidateMerchantSelectionAndNavigation()
{
    var host = new FakeHost();
    host.SelectLabelHandler = (_, _, label, main) =>
        main && string.Equals(label, "@main", StringComparison.OrdinalIgnoreCase)
            ? NpcLabelResolution.ForMainLabel("main-script")
            : NpcLabelResolution.NotFound;
    host.ProcessCommands.Add("@next");
    host.ProcessCommands.Add("@yes");
    host.ProcessCommands.Add("@parent");
    var merchant = new NpcLifecycle(host, NpcArchetype.Merchant)
    {
        ScriptName = "Shop",
        MapName = "0"
    };

    var player = new FakePlayer
    {
        ScriptGotoCount = 6,
        CurrentScriptLabel = "@old",
        GoBackScriptLabel = "@older"
    };
    player.SetScriptParameters("sentinel");
    merchant.Select(player, "plain payload");
    Check(player.ScriptGotoCount == 0 &&
          player.CurrentScriptLabel == "@old" &&
          player.ScriptParameters.All(static value => value.Length == 0) &&
          host.SelectRequests.Count == 0,
        "Merchant UserSelect resets goto count and clears all nine params on a non-label click");

    player.SetScriptParameters("sentinel");
    host.SelectRequests.Clear();
    merchant.Select(player, "@next\roption payload");
    Check(player.ScriptGotoCount == 0 &&
          player.CurrentScriptLabel == "@next" &&
          player.GoBackScriptLabel == "@old" &&
          player.InputData == "option payload" &&
          player.SelectedNpcItemName.Length == 0 &&
          player.ScriptParameters.All(static value => value.Length == 0) &&
          host.SelectRequests.SequenceEqual([("@next", false)]),
        "ordinary merchant label updates navigation/input and clears parameters on normal completion");

    host.ProcessCommands.Add("@FOUNDRYITEM_");
    host.ProcessCommands.Add("@SHOWITEM_");
    host.SelectRequests.Clear();
    merchant.Select(player, "@FOUNDRYITEM_Sword\rdetail");
    Check(player.SelectedNpcItemName == "Sword" &&
          player.InputData == "detail" &&
          host.SelectRequests[^1] == ("@FOUNDRYITEM_", false),
        "foundry item prefixes capture m_sNpcSelectItemName and canonicalize the host label");
    merchant.Select(player, "@showitem_Shield\rsecond");
    Check(player.SelectedNpcItemName == "Shield" &&
          host.SelectRequests[^1] == ("@SHOWITEM_", false),
        "show-item prefix comparison is ASCII case-insensitive");

    var blockedFunction = new NpcLifecycle(host, NpcArchetype.Merchant, NpcSpecialRole.Function);
    blockedFunction.Interaction.AddSelectLabel("@blocked");
    host.Logs.Clear();
    host.SelectRequests.Clear();
    player.SetScriptParameters("retain");
    blockedFunction.Select(player, "@blocked-child\rtext");
    Check(host.SelectRequests.Count == 0 &&
          player.ScriptGotoCount == 0 &&
          player.CurrentScriptLabel == "@blocked-child" &&
          player.ScriptParameters.All(static value => value == "retain") &&
          host.Logs.Contains("不可点字段:@blocked") &&
          host.Logs.Any(static value => value.Contains("禁止点用该NPC触发字段:@blocked-child", StringComparison.Ordinal)),
        "blocked function NPC logs both source messages, updates inherited state, and exits early");

    var blockedManage = new NpcLifecycle(host, NpcArchetype.Merchant, NpcSpecialRole.Manage);
    blockedManage.Interaction.AddSelectLabel("@managed");
    host.Logs.Clear();
    host.SelectRequests.Clear();
    player.SetScriptParameters("retain");
    blockedManage.Select(player, "@managed-child\rtext");
    Check(host.SelectRequests.Count == 0 && host.Logs.Count == 0 &&
          player.ScriptParameters.All(static value => value == "retain"),
        "blocked Manage NPC fails LableIsCanJmp without emitting function/mission logs");

    var missionHost = new FakeHost
    {
        SelectLabelHandler = (_, _, _, _) => NpcLabelResolution.NotFound
    };
    var missionMerchant = new NpcLifecycle(
        missionHost,
        NpcArchetype.Merchant,
        NpcSpecialRole.Mission);
    var missionPlayer = new FakePlayer
    {
        CanLabelJumpHandler = _ => false
    };
    missionPlayer.SetScriptParameters("mission");
    missionMerchant.Select(missionPlayer, "@mission-field\rpayload");
    Check(missionHost.SelectRequests.SequenceEqual([("@mission-field", false)]) &&
          missionHost.Logs.Contains(
              "用户:Player; NPC:; 不存在的NPC触发字段:@mission-field") &&
          missionHost.PluginCalls.SequenceEqual([("@mission-field", "payload")]) &&
          missionPlayer.InputData == "payload" &&
          missionPlayer.ScriptParameters.All(static value => value.Length == 0),
        "allowed Mission NPC calls GotoLable even when LableIsCanJmp is false");

    player.CanLabelJumpHandler = _ => false;
    player.IsMessageBox = true;
    player.YesLabel = "@YES";
    player.NoLabel = "@NO";
    host.SelectRequests.Clear();
    player.SetScriptParameters("clear");
    merchant.Select(player, "@yes\rconfirm");
    Check(host.SelectRequests.SequenceEqual([("@yes", false)]) &&
          player.ScriptParameters.All(static value => value.Length == 0),
        "MessageBox yes/no labels override a false LableIsCanJmp check");
    player.CanLabelJumpHandler = null;
    player.IsMessageBox = false;

    host.SelectRequests.Clear();
    host.ExecuteLabelRequests.Clear();
    player.CurrentScriptLabel = string.Empty;
    player.GoBackScriptLabel = string.Empty;
    player.SetScriptParameters("back");
    merchant.Select(player, "@back\r");
    Check(host.SelectRequests.SequenceEqual([("@back", false), ("@main", true)]) &&
          host.ExecuteLabelRequests.SequenceEqual([("@main", false, false)]) &&
          player.GoBackScriptLabel == "@main" &&
          ReferenceEquals(player.CurrentNpc, merchant) &&
          player.ScriptParameters.All(static value => value.Length == 0),
        "@back at the root installs @main as the merchant fallback and dispatches it");

    host.SelectRequests.Clear();
    host.ExecuteLabelRequests.Clear();
    player.CurrentScriptLabel = "@child";
    player.GoBackScriptLabel = "@parent";
    merchant.Select(player, "@back\r");
    Check(host.SelectRequests.SequenceEqual([("@back", false), ("@parent", false)]) &&
          player.GoBackScriptLabel == "@parent",
        "@back with an existing parent uses that saved label without replacing it");

    var warHost = new FakeHost { CastleUnderWar = true };
    var warMerchant = new NpcLifecycle(warHost, NpcArchetype.Merchant) { IsCastle = true };
    var warPlayer = new FakePlayer
    {
        ScriptGotoCount = 4,
        CurrentScriptLabel = "@old"
    };
    warPlayer.SetScriptParameters("war");
    warMerchant.Select(warPlayer, "@next\rpayload");
    Check(warPlayer.CurrentScriptLabel == "@next" &&
          warPlayer.ScriptGotoCount == 0 &&
          warHost.SelectRequests.Count == 0 &&
          warPlayer.ScriptParameters.All(static value => value.Length == 0),
        "castle-war merchants skip merchant command processing but still run inherited and cleanup");

    var sendHost = new FakeHost { IsCustomMessageEnabled = true };
    var sendMerchant = new NpcLifecycle(sendHost, NpcArchetype.Merchant)
    {
        SendMessageEnabled = true
    };
    var sendPlayer = new FakePlayer();
    sendPlayer.SetScriptParameters("keep");
    sendMerchant.Select(sendPlayer, "@@sendmsg\r");
    Check(sendHost.Broadcasts.Count == 0 &&
          sendHost.SystemMessages.Count == 0 &&
          sendPlayer.ScriptParameters.All(static value => value == "keep"),
        "empty @@sendmsg exits before custom-message handling and script-param cleanup");
}

static void ValidateMerchantTradeDispatch()
{
    var cases = new List<(string Label, NpcTradeAction Action, int Mode, Action<NpcLifecycle> Enable)>
    {
        ("@s_repair", NpcTradeAction.SuperRepair, 0, npc => npc.SuperRepairEnabled = true),
        ("@buy", NpcTradeAction.Buy, 0, npc => npc.BuyEnabled = true),
        ("@trading", NpcTradeAction.Trading, 1, npc => npc.BuyEnabled = true),
        ("@@rmst", NpcTradeAction.RemoteMessage, 0, npc => npc.OfflineMessageEnabled = true),
        ("@@offlinemsg", NpcTradeAction.OfflineMessage, 0, npc => npc.OfflineMessageEnabled = true),
        ("@@dealgold", NpcTradeAction.DealGold, 0, npc => npc.DealGoldEnabled = true),
        ("@sell", NpcTradeAction.Sell, 0, npc => npc.SellEnabled = true),
        ("@repair", NpcTradeAction.Repair, 0, npc => npc.RepairEnabled = true),
        ("@armremovestone", NpcTradeAction.ArmRemoveStone, 0, npc => npc.ArmRemoveStoneEnabled = true),
        ("@makedrug", NpcTradeAction.MakeDrug, 0, npc => npc.MakeDrugEnabled = true),
        ("@prices", NpcTradeAction.Prices, 0, npc => npc.PricesEnabled = true),
        ("@storage", NpcTradeAction.Storage, 0, npc => npc.StorageEnabled = true),
        ("@storage2", NpcTradeAction.Storage, 1, npc => npc.StorageEnabled = true),
        ("@storage3", NpcTradeAction.Storage, 2, npc => npc.StorageEnabled = true),
        ("@storage4", NpcTradeAction.Storage, 3, npc => npc.StorageEnabled = true),
        ("@getback", NpcTradeAction.GetBack, 0, npc => npc.GetBackEnabled = true),
        ("@getback2", NpcTradeAction.GetBack, 1, npc => npc.GetBackEnabled = true),
        ("@getback3", NpcTradeAction.GetBack, 2, npc => npc.GetBackEnabled = true),
        ("@getback4", NpcTradeAction.GetBack, 3, npc => npc.GetBackEnabled = true),
        ("@bigstorage", NpcTradeAction.BigStorage, 0, npc => npc.BigStorageEnabled = true),
        ("@biggetback", NpcTradeAction.BigGetBack, 0, npc => npc.BigGetBackEnabled = true),
        ("@getpreviouspage", NpcTradeAction.GetPreviousPage, 0, npc => npc.GetPreviousPageEnabled = true),
        ("@getnextpage", NpcTradeAction.GetNextPage, 0, npc => npc.GetNextPageEnabled = true),
        ("@upgradenow", NpcTradeAction.UpgradeWeapon, 0, npc => npc.UpgradeNowEnabled = true),
        ("@getbackupgnow", NpcTradeAction.GetBackupWeapon, 0, npc => npc.GetBackupNowEnabled = true),
        ("@@getmarry", NpcTradeAction.GetBackupWeapon, 0, npc => npc.GetMarriedEnabled = true),
        ("@@getmaster", NpcTradeAction.GetBackupWeapon, 0, npc => npc.GetMasterEnabled = true),
        ("@@useitemname", NpcTradeAction.UseItemName, 0, npc => npc.UseItemNameEnabled = true),
        ("@exit", NpcTradeAction.Exit, 0, _ => { }),
        ("@@createhero", NpcTradeAction.CreateHero, 0, npc => npc.CreateHeroNameEnabled = true),
        ("@@buhero", NpcTradeAction.RecruitHero, 0, npc => npc.RecruitHeroEnabled = true),
        ("@playdrink", NpcTradeAction.PlayDrink, 0, npc => npc.PleaseDrinkEnabled = true)
    };

    foreach ((string label, NpcTradeAction action, int mode, Action<NpcLifecycle> enable) in cases)
    {
        var host = new FakeHost { IsTradingEnabled = true };
        var merchant = new NpcLifecycle(host, NpcArchetype.Merchant);
        enable(merchant);
        var player = new FakePlayer();
        merchant.Select(player, label + "\rmode");
        Check(host.TradeCommands.Count == 1 &&
              host.TradeCommands[0] == new NpcTradeCommand(action, label, "mode", mode) &&
              player.ScriptParameters.All(static value => value.Length == 0),
            $"Merchant command {label} maps to {action} with mode {mode}");
    }

    var disabledHost = new FakeHost();
    var disabledMerchant = new NpcLifecycle(disabledHost, NpcArchetype.Merchant);
    var disabledPlayer = new FakePlayer();
    disabledMerchant.Select(disabledPlayer, "@buy\rx");
    Check(disabledHost.TradeCommands.Count == 0 &&
          disabledPlayer.ScriptParameters.All(static value => value.Length == 0),
        "disabled trade command flags suppress callbacks and still clean parameters");

    var tradingHost = new FakeHost { IsTradingEnabled = false };
    var tradingMerchant = new NpcLifecycle(tradingHost, NpcArchetype.Merchant)
    {
        BuyEnabled = true
    };
    tradingMerchant.Select(new FakePlayer(), "@trading\rx");
    Check(tradingHost.TradeCommands.Count == 0,
        "@trading also requires g_nKey_Trading to be non-zero");

    var prefixHost = new FakeHost { IsTradingEnabled = true };
    var prefixMerchant = new NpcLifecycle(prefixHost, NpcArchetype.Merchant)
    {
        OfflineMessageEnabled = true,
        UseItemNameEnabled = true
    };
    var prefixPlayer = new FakePlayer();
    prefixMerchant.Select(prefixPlayer, "@@rmstExtra\rvalue");
    prefixMerchant.Select(prefixPlayer, "@@useitemnameCustom\rname");
    Check(prefixHost.TradeCommands.SequenceEqual(
          [
              new NpcTradeCommand(NpcTradeAction.RemoteMessage, "@@rmstExtra", "value"),
              new NpcTradeCommand(NpcTradeAction.UseItemName, "@@useitemnameCustom", "name")
          ]),
        "RMST and UseItemName prefix branches dispatch without entering the plugin fallback");
    Check(prefixHost.PluginCalls.Count == 0,
        "recognized prefix commands do not invoke HookUserSelect");

    var pluginHost = new FakeHost();
    var pluginMerchant = new NpcLifecycle(pluginHost, NpcArchetype.Merchant);
    var pluginPlayer = new FakePlayer();
    pluginMerchant.Select(pluginPlayer, "@customfield\rpayload");
    Check(pluginHost.PluginCalls.SequenceEqual([("@customfield", "payload")]) &&
          pluginPlayer.ScriptParameters.All(static value => value.Length == 0),
        "unknown Merchant labels fall through to the host plugin HookUserSelect callback");

    var sendHost = new FakeHost { IsCustomMessageEnabled = false };
    var sendMerchant = new NpcLifecycle(sendHost, NpcArchetype.Merchant)
    {
        SendMessageEnabled = false
    };
    sendMerchant.Select(new FakePlayer(), "@@sendmsg\rhello");
    Check(sendHost.SystemMessages.Count == 0,
        "@@sendmsg does not call SendCustemMsg when m_boSendmsg is false");
    sendMerchant.SendMessageEnabled = true;
    sendMerchant.Select(new FakePlayer(), "@@sendmsg\rhello");
    Check(sendHost.SystemMessages.Count == 1,
        "@@sendmsg dispatch is gated by m_boSendmsg");

    var failureHost = new FakeHost
    {
        IsTradingEnabled = true,
        TradeException = new InvalidOperationException("synthetic trade failure")
    };
    var failureMerchant = new NpcLifecycle(failureHost, NpcArchetype.Merchant)
    {
        BuyEnabled = true
    };
    var failurePlayer = new FakePlayer();
    failurePlayer.SetScriptParameters("keep");
    failureMerchant.Select(failurePlayer, "@buy\rx");
    Check(failureHost.Logs.Contains("[Exception] TMerchant.UserSelect... Data: @buy\rx; Code: 21") &&
          failureHost.Logs.Contains("synthetic trade failure") &&
          failurePlayer.ScriptParameters.All(static value => value == "keep"),
        "Merchant trade callback exceptions are caught at code 21 and skip parameter cleanup");

    var labelHost = new FakeHost
    {
        SelectLabelHandler = (_, _, _, _) => NpcLabelResolution.ForMainLabel("main", true),
        ExecuteLabelException = new InvalidOperationException("synthetic label failure")
    };
    var labelMerchant = new NpcLifecycle(labelHost, NpcArchetype.Merchant);
    var labelPlayer = new FakePlayer();
    labelPlayer.SetScriptParameters("keep");
    labelMerchant.Select(labelPlayer, "@main\rx");
    Check(labelHost.Logs.Contains("[Exception] TMerchant.UserSelect... Data: @main\rx; Code: 17") &&
          labelHost.Logs.Contains("synthetic label failure") &&
          labelPlayer.ScriptParameters.All(static value => value == "keep"),
        "GotoLable callback exceptions are caught at code 17 and skip parameter cleanup");
}

static void ValidateNullHostBoundary()
{
    var merchant = new NpcLifecycle(
        host: null,
        NpcArchetype.Merchant,
        NpcSpecialRole.Mission)
    {
        CharacterName = "Headless",
        MapName = "0",
        ScriptName = "Shop",
        DataFileName = "ignored.ini",
        Appearance = 273,
        HasMap = true,
        ValidTime = 0,
        EffigyState1 = 5,
        AddName = "Tail",
        BuyEnabled = true,
        SendMessageEnabled = true,
        AutoChangeColor = true,
        AutoChangeColorTime = 100
    };
    merchant.Interaction.AddSelectLabel("@blocked");
    Check(merchant.EffigyOffset == 8 && merchant.ValidTimeTick == 0 &&
          merchant.RefillGoodsTick == 0 && merchant.ClearExpiredUpgradesTick == 0,
        "null-host construction still establishes Delphi defaults without time reads");

    merchant.Initialize();
    Check(merchant.IsInitialized && merchant.ValidTime == 0 &&
          merchant.EffigyState1 == 5 && merchant.AddName == "Tail" &&
          merchant.EffigyOffset == 8,
        "Initialize keeps local add-data when no persistence host is available");

    NpcAssetLoadRequest script = merchant.LoadNpcScript();
    Check(script == new NpcAssetLoadRequest(
            NpcAssetKind.Script, NpcLifecycle.MarketDefDirectory, "Shop-0", true, true) &&
          merchant.ScriptPath == NpcLifecycle.MarketDefDirectory &&
          merchant.LoadNpcIconFile() is { Kind: NpcAssetKind.Icon, Name: "Shop-0" } &&
          !merchant.Reload(),
        "asset path computation and reload are safe no-ops for null host callbacks");

    merchant.Run();
    Check(merchant.Master is null && merchant.FixedHideMode == false &&
          merchant.ValidTime == -1 && merchant.EffigyState1 == 0 &&
          merchant.AddName.Length == 0 && merchant.EffigyOffset == 0,
        "Run completes the ValidTime-zero reset locally without host callbacks");

    var player = new FakePlayer
    {
        CurrentNpc = new object(),
        CurrentScript = new object(),
        IsSendMsgFlag = true
    };
    player.ScriptVariables[3] = 8;
    player.SetScriptParameters("keep");
    var normalNpc = new NpcLifecycle();
    Check(!normalNpc.GotoLabel(player, "@missing") &&
          player.CurrentNpc is null && player.CurrentScript is null &&
          player.ClearScriptVariableCalls == 1 &&
          player.ScriptVariables.All(static value => value == 0),
        "null-host GotoLable still expires stale player associations and variables");

    merchant.Select(player, "@buy\rquantity");
    Check(player.ScriptParameters.All(static value => value.Length == 0) &&
          player.InputData == "quantity",
        "null-host Merchant selection still performs local navigation and parameter cleanup");

    merchant.SendNpcSay(player, "@menu", "hello", firstMessage: false);
    merchant.SendMessageToUser(player, "notice");
    merchant.MessageBox(player, "menu");
    merchant.SendCustomMessage(player, "custom");
    Check(player.IsSendMsgFlag,
        "message callbacks are safely skipped without consuming player send state");

    merchant.Dispose();
    merchant.Dispose();
    Check(merchant.IsDisposed &&
          merchant.Interaction.NoUserSelectLabels.Count == 0,
        "Dispose is idempotent with a null host");
    CheckThrows<ObjectDisposedException>(
        () => merchant.Run(),
        "disposed null-host NPC rejects further lifecycle work");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + message);
}

static void CheckThrows<TException>(Action action, string message)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException("Failed: " + message);
}

sealed class FakeHost : INpcDialogueHost
{
    private readonly Queue<uint> _queuedTicks = new();

    public uint TickCountValue { get; set; }
    public int TickReadCount { get; private set; }
    public uint TickCount
    {
        get
        {
            TickReadCount++;
            return _queuedTicks.Count > 0 ? _queuedTicks.Dequeue() : TickCountValue;
        }
    }

    public int CustomNpcMoveTimeSeconds { get; set; }
    public Dictionary<int, string> GlobalNames { get; } = new();
    public int GlobalReads { get; private set; }
    public string GetGlobalNameValue(int index)
    {
        GlobalReads++;
        return GlobalNames.TryGetValue(index, out string? value) ? value : string.Empty;
    }

    public NpcAddData? LoadedAddData { get; set; }
    public NpcAddData? SavedAddData { get; private set; }
    public int SaveCount { get; private set; }
    public NpcAddData? LoadNpcAddData(NpcLifecycle npc) => LoadedAddData;
    public void SaveNpcAddData(NpcLifecycle npc, NpcAddData data)
    {
        SavedAddData = data;
        SaveCount++;
    }

    public List<NpcAssetLoadRequest> AssetRequests { get; } = new();
    public Action<NpcLifecycle, NpcAssetLoadRequest>? AssetObserver { get; set; }
    public void LoadNpcAsset(NpcLifecycle npc, NpcAssetLoadRequest request)
    {
        AssetRequests.Add(request);
        AssetObserver?.Invoke(npc, request);
    }

    public bool ScriptChanged { get; set; }
    public bool HasScriptFileChanged(NpcLifecycle npc) => ScriptChanged;

    public bool CastleUnderWar { get; set; }
    public bool ThrowOnCastleWarCheck { get; set; }
    public bool IsCastleUnderWar(NpcLifecycle npc)
    {
        if (ThrowOnCastleWarCheck)
            throw new InvalidOperationException("synthetic castle-war failure");
        return CastleUnderWar;
    }

    public List<(NpcLifecycle Npc, NpcVisibilityMessage Message)> ReferenceMessages { get; } = new();
    public void SendReferenceMessage(NpcLifecycle npc, NpcVisibilityMessage message) =>
        ReferenceMessages.Add((npc, message));

    public List<NpcLifecycle> GhostHooks { get; } = new();
    public void MakeGhostHook(NpcLifecycle npc) => GhostHooks.Add(npc);

    public List<NpcEffigyImage> EffigyImages { get; } = new();
    public void SendEffigyImage(NpcLifecycle npc, NpcEffigyImage image) => EffigyImages.Add(image);

    public int ShowNameChangeCount { get; private set; }
    public void ShowNameChanged(NpcLifecycle npc) => ShowNameChangeCount++;

    public List<uint> Statuses { get; } = new();
    public void StatusChanged(NpcLifecycle npc, uint charStatus) => Statuses.Add(charStatus);

    public int RefillCount { get; private set; }
    public bool ThrowOnRefill { get; set; }
    public void RefillGoods(NpcLifecycle npc)
    {
        RefillCount++;
        if (ThrowOnRefill)
            throw new InvalidOperationException("synthetic refill failure");
    }

    public int ClearExpiredCount { get; private set; }
    public bool ThrowOnClearExpired { get; set; }
    public void ClearExpiredUpgrades(NpcLifecycle npc)
    {
        ClearExpiredCount++;
        if (ThrowOnClearExpired)
            throw new InvalidOperationException("synthetic clear-expiry failure");
    }

    public List<string> Logs { get; } = new();
    public void WriteLog(string message) => Logs.Add(message);

    public bool IsUseNpcDisabled { get; set; }
    public bool IsCustomMessageEnabled { get; set; } = true;
    public bool IsTradingEnabled { get; set; } = true;

    public Func<NpcLifecycle, INpcDialoguePlayer, string, bool, NpcLabelResolution>? SelectLabelHandler { get; set; }
    public List<(string Label, bool Main)> SelectRequests { get; } = new();
    public NpcLabelResolution SelectNpcLabel(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        string label,
        bool mainLabelRequested)
    {
        SelectRequests.Add((label, mainLabelRequested));
        return SelectLabelHandler?.Invoke(npc, player, label, mainLabelRequested)
            ?? NpcLabelResolution.NotFound;
    }

    public List<(string Label, bool ExternalJump, bool UseParams)> ExecuteLabelRequests { get; } = new();
    public Exception? ExecuteLabelException { get; set; }
    public void ExecuteNpcLabel(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        string label,
        bool externalJump,
        bool useParams)
    {
        ExecuteLabelRequests.Add((label, externalJump, useParams));
        if (ExecuteLabelException is not null)
            throw ExecuteLabelException;
    }

    public HashSet<string> ProcessCommands { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "@ReclaimItem",
        "@PlayDrink",
        "@PlayMakeWine",
        "@BuHero",
        "@@CreateHero",
        "@@BuHero",
        "@upgradenew",
        "@@sendmsg",
        "@s_repair",
        "~@s_repair",
        "@fail_s_repair",
        "@repair",
        "~@repair",
        "@buy",
        "@sell",
        "@trading",
        "@makedrug",
        "@prices",
        "@storage",
        "@storage2",
        "@storage3",
        "@storage4",
        "@getback",
        "@getback2",
        "@getback3",
        "@getback4",
        "@bigstorage",
        "@biggetback",
        "@getpreviouspage",
        "@getnextpage",
        "@armremovestone",
        "@upgradenow",
        "~@upgradenow_ing",
        "~@upgradenow_ok",
        "~@upgradenow_fail",
        "@getbackupgnow",
        "~@getbackupgnow_ok",
        "~@getbackupgnow_fail",
        "~@getbackupgnow_bagfull",
        "~@getbackupgnow_ing",
        "@exit",
        "@back",
        "@main",
        "~@main",
        "@@getmaster",
        "@@getmarry",
        "@@useitemname",
        "@@rmst",
        "@@offlinemsg",
        "@startdealgold",
        "@@dealgold",
        "@@InputInteger",
        "@@InputString",
        "@@buildguildnow",
        "@@guildwar",
        "@@donate",
        "@requestcastlewarnow",
        "@@castlename",
        "@@withdrawal",
        "@@receipts",
        "@openmaindoor",
        "@closemaindoor",
        "@repairdoornow",
        "@repairwallnow1",
        "@repairwallnow2",
        "@repairwallnow3",
        "@hirearchernow",
        "@hireguardnow"
    };
    public bool IsNpcProcessCommand(string label) => ProcessCommands.Contains(label);

    public Func<INpcDialoguePlayer, string, string>? ExpandMerchantSayHandler { get; set; }
    public List<string> RefreshedMessages { get; } = new();
    public string ExpandMerchantSay(INpcDialoguePlayer player, string message) =>
        ExpandMerchantSayHandler?.Invoke(player, message) ?? message;
    public string ExpandLineVariables(INpcDialoguePlayer player, string message) =>
        "<line:" + message + ">";
    public void RefreshJumpLabels(INpcDialoguePlayer player, string message) =>
        RefreshedMessages.Add(message);

    public List<(INpcDialoguePlayer Player, string Payload, bool First)> MerchantSays { get; } = new();
    public void SendMerchantSay(INpcDialoguePlayer player, string payload, bool firstMessage) =>
        MerchantSays.Add((player, payload, firstMessage));

    public List<(NpcLifecycle Npc, INpcDialoguePlayer Player, string Payload)> MenuMessages { get; } = new();
    public void SendMenuOk(NpcLifecycle npc, INpcDialoguePlayer player, string payload) =>
        MenuMessages.Add((npc, player, payload));

    public List<(INpcDialoguePlayer Player, string Message, bool Red, bool Hint)> SystemMessages { get; } = new();
    public void SendSystemMessage(INpcDialoguePlayer player, string message, bool red, bool hint) =>
        SystemMessages.Add((player, message, red, hint));

    public Func<string, (bool Matched, string Filtered)>? FilterHandler { get; set; }
    public int FilterCalls { get; set; }
    public bool TryFilterText(string source, out string filtered)
    {
        FilterCalls++;
        if (FilterHandler is null)
        {
            filtered = string.Empty;
            return false;
        }

        (bool matched, string value) = FilterHandler(source);
        filtered = value;
        return matched;
    }

    public List<string> Broadcasts { get; } = new();
    public void BroadcastCustomMessage(string message) => Broadcasts.Add(message);

    public List<NpcTradeCommand> TradeCommands { get; } = new();
    public Exception? TradeException { get; set; }
    public void DispatchTradeCommand(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        NpcTradeCommand command)
    {
        if (TradeException is not null)
            throw TradeException;
        TradeCommands.Add(command);
    }

    public List<(string Label, string Message)> PluginCalls { get; } = new();
    public void PluginUserSelect(
        NpcLifecycle npc,
        INpcDialoguePlayer player,
        string label,
        string message) =>
        PluginCalls.Add((label, message));

    public void EnqueueTicks(params uint[] ticks)
    {
        foreach (uint tick in ticks)
            _queuedTicks.Enqueue(tick);
    }
}

sealed class FakePlayer : INpcDialoguePlayer
{
    public int ScriptGotoCount { get; set; }
    public string CurrentScriptLabel { get; set; } = string.Empty;
    public string GoBackScriptLabel { get; set; } = string.Empty;
    public string RandomString { get; set; } = string.Empty;
    public string InputData { get; set; } = string.Empty;
    public string SelectedNpcItemName { get; set; } = string.Empty;
    public List<(string Label, bool External)> GotoCalls { get; } = new();
    public void GotoLabel(string label, bool externalJump) => GotoCalls.Add((label, externalJump));

    public object? CurrentNpc { get; set; }
    public object? CurrentScript { get; set; }
    public object? ItemBoxNpc { get; set; }
    public string CharacterName { get; set; } = "Player";
    public bool IsOffline { get; set; }
    public bool IsDummyObject { get; set; }
    public bool IsMessageBox { get; set; }
    public bool IsSendMsgFlag { get; set; }
    public string YesLabel { get; set; } = string.Empty;
    public string NoLabel { get; set; } = string.Empty;
    public IList<string> ScriptParameters { get; } = new string[9];
    public int[] ScriptVariables { get; } = new int[1000];
    public int ClearScriptVariableCalls { get; private set; }
    public Func<string, bool>? CanLabelJumpHandler { get; set; }

    public bool CanLabelJump(string label) => CanLabelJumpHandler?.Invoke(label) ?? true;

    public void ClearScriptVariables()
    {
        ClearScriptVariableCalls++;
        Array.Clear(ScriptVariables);
    }

    public void SetScriptParameters(string value)
    {
        for (int i = 0; i < ScriptParameters.Count; i++)
            ScriptParameters[i] = value;
    }
}
