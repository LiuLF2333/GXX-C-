using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>A disposable owner stored in one of the recovered Main unit slots.</summary>
public interface IFormDestroyResource
{
    void Dispose();
}

/// <summary>The upgrade-list owner has separately allocated records that must be disposed first.</summary>
public interface IUpgradeListDestroyResource : IFormDestroyResource
{
    int RecordCount { get; }
    void DisposeRecord(int index);
}

/// <summary>
/// Mutable projection of the exact resources held by the recovered Main form.
/// Null entries represent nil Delphi pointers. The two client-setting properties
/// are independent managed aliases and therefore are explicitly cleared by the handler.
/// </summary>
public sealed class TFrmMainDestroyState
{
    public IFormDestroyResource? SelfField5A4 { get; set; }
    public IFormDestroyResource? GameZoneList { get; set; }
    public IUpgradeListDestroyResource? UpgradeList { get; set; }
    public IFormDestroyResource?[] StringLists { get; } = new IFormDestroyResource?[11];
    public IFormDestroyResource? ClientSettingGJUseItemsList { get; set; }
    public IFormDestroyResource? ClientSettingBossList { get; set; }
    public IFormDestroyResource?[] UiStreams { get; } = new IFormDestroyResource?[6];
    public IFormDestroyResource? UpdateStream { get; set; }
}

/// <summary>
/// Recovered TFrmMain.FormDestroy cleanup. The order mirrors the machine-code-backed
/// Pascal fragment. SelfField5A4 uses TObject.Free directly and is deliberately not
/// nulled; all other owners use FreeAndNil semantics. No exception suppression is added,
/// matching the source sequence where a failing release interrupts later cleanup.
/// </summary>
public static class TFrmMain_FormDestroy
{
    public const int DragFromShellSelfFieldOffset = 0x5A4;
    public const int StringListCount = 11;
    public const int UiStreamCount = 6;

    public static void Execute(TFrmMainDestroyState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // Original: FreeSlotSelfField(Self, $5A4) => TObject.Free, not FreeAndNil.
        state.SelfField5A4?.Dispose();

        var gameZoneList = state.GameZoneList;
        FreeAndNil(ref gameZoneList);
        state.GameZoneList = gameZoneList;

        var upgradeList = state.UpgradeList;
        FreeUpgradeList(ref upgradeList);
        state.UpgradeList = upgradeList;

        for (int i = 0; i < state.StringLists.Length; i++)
            FreeAndNil(ref state.StringLists[i]);

        // In Delphi these form fields alias the shared slots above and become nil
        // when FreeAndNil clears the common storage. The migrated properties are
        // separate references, so reproduce that visible post-destroy state here.
        state.ClientSettingGJUseItemsList = null;
        state.ClientSettingBossList = null;

        for (int i = 0; i < state.UiStreams.Length; i++)
            FreeAndNil(ref state.UiStreams[i]);

        var updateStream = state.UpdateStream;
        FreeAndNil(ref updateStream);
        state.UpdateStream = updateStream;
    }

    private static void FreeUpgradeList(ref IUpgradeListDestroyResource? slot)
    {
        IUpgradeListDestroyResource? list = slot;
        if (list is null) return;

        for (int i = 0; i < list.RecordCount; i++)
            list.DisposeRecord(i);

        list.Dispose();
        slot = null;
    }

    private static void FreeAndNil(ref IFormDestroyResource? slot)
    {
        IFormDestroyResource? resource = slot;
        if (resource is null) return;

        resource.Dispose();
        slot = null;
    }
}
