using System;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Recovered private client message identifiers used by the unbind dispatcher.</summary>
public static class RecoveredClientMessageIds
{
    public const ushort RcmUnbindItem = 10000;
    public const ushort RcmAutoUnbindItem = 10001;
    public const ushort RcmAutoUnbindItemAuto = 10012;
}

/// <summary>Relevant fields from the Delphi TProcessMessage record.</summary>
public readonly record struct ClientProcessMessage(
    ushort Ident,
    long WParam,
    long NParam1,
    string Message);

public readonly record struct ManualEatingState(
    string EatingItemName,
    string WaitingItemName,
    uint LastEatTick);

public readonly record struct AutomaticEatingState(
    string EatingItemName,
    uint LastEatTick);

/// <summary>Only the specific state and effects touched by recovered Operate branches.</summary>
public interface IUnbindDispatchHost
{
    uint TickCount { get; }
    ManualEatingState GetManualEatingState(bool hero);
    AutomaticEatingState GetAutomaticEatingState();
    void ClearManualEatingItem(bool hero, bool resetEatingIndex);
    void ClearAutomaticEatingItem();
    bool TryUnbindManualItem(bool hero, string itemName);
    bool TryUnbindAutomaticItem(string itemName);
    void ScheduleRetry(ushort messageIdent, long nextAttempt, long nParam1, string itemName, uint delayMilliseconds);
}

/// <summary>
/// A small behavior port of the RCM_UNBINDITEM and RCM_AutoUNBINDITEM cases in
/// TfrmMain.Operate. It preserves the three-attempt cap, 5-second stale-eating
/// test, DWORD tick wrap, hero discriminator and 500ms retry payloads.
/// </summary>
public static class ClientMessageDispatchPolicy
{
    private const uint EatingTimeoutMilliseconds = 5_000;
    private const uint RetryDelayMilliseconds = 500;
    private const long MaximumAttemptExclusive = 3;

    /// <returns>True only for the three recovered unbind message identifiers.</returns>
    public static bool Dispatch(in ClientProcessMessage message, IUnbindDispatchHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        return message.Ident switch
        {
            RecoveredClientMessageIds.RcmUnbindItem => DispatchManualUnbind(message, host),
            RecoveredClientMessageIds.RcmAutoUnbindItem or
            RecoveredClientMessageIds.RcmAutoUnbindItemAuto => DispatchAutomaticUnbind(message, host),
            _ => false
        };
    }

    private static bool DispatchManualUnbind(in ClientProcessMessage message, IUnbindDispatchHost host)
    {
        if (message.WParam >= MaximumAttemptExclusive) return true;

        bool hero = message.NParam1 == 1;
        ManualEatingState state = host.GetManualEatingState(hero);
        string eatingName = state.EatingItemName ?? string.Empty;
        string waitingName = state.WaitingItemName ?? string.Empty;

        if (eatingName.Length > 0 && waitingName.Length == 0 &&
            unchecked(host.TickCount - state.LastEatTick) > EatingTimeoutMilliseconds)
        {
            // The player branch resets both its item name and remembered slot;
            // the hero branch resets only the name, as the Delphi source does.
            host.ClearManualEatingItem(hero, resetEatingIndex: !hero);
            eatingName = string.Empty;
        }

        if (eatingName.Length == 0 && waitingName.Length == 0 &&
            host.TryUnbindManualItem(hero, message.Message))
            return true;

        host.ScheduleRetry(
            RecoveredClientMessageIds.RcmUnbindItem,
            unchecked(message.WParam + 1),
            hero ? 1 : 0,
            message.Message,
            RetryDelayMilliseconds);
        return true;
    }

    private static bool DispatchAutomaticUnbind(in ClientProcessMessage message, IUnbindDispatchHost host)
    {
        if (message.WParam >= MaximumAttemptExclusive) return true;

        AutomaticEatingState state = host.GetAutomaticEatingState();
        string eatingName = state.EatingItemName ?? string.Empty;
        if (eatingName.Length > 0 &&
            unchecked(host.TickCount - state.LastEatTick) > EatingTimeoutMilliseconds)
        {
            host.ClearAutomaticEatingItem();
            eatingName = string.Empty;
        }

        if (eatingName.Length == 0 && host.TryUnbindAutomaticItem(message.Message))
            return true;

        host.ScheduleRetry(
            message.Ident,
            unchecked(message.WParam + 1),
            0,
            message.Message,
            RetryDelayMilliseconds);
        return true;
    }
}
