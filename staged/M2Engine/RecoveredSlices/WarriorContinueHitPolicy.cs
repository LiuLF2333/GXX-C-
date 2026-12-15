using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Explicit per-player learned-magic view supplied by the M2 host.</summary>
public interface IPlayerKnownMagicState
{
    bool HasLearnedMagic(ushort magicId);
}

/// <summary>
/// Behavior slice for ObjPlayer.TWarrContinueHitManager.
///
/// Learned-skill validation is exposed as explicit player state, but the recovered manager
/// does not consult it: the normal skill-dispatch path validates possession before calling
/// this cooldown policy. CanOpenMagic is unconditionally true and leaves MagicName unchanged.
/// </summary>
public sealed class WarriorContinueHitPolicy
{
    private readonly IPlayerKnownMagicState _playerMagic;
    private readonly Func<bool> _restrictionEnabled;
    private readonly Func<int> _minimumIntervalMilliseconds;
    private readonly Func<IEnumerable<ushort>> _configuredMagicIds;
    private readonly Func<uint> _tickCount;

    private ushort _lastUseMagicId;
    private uint _lastUseMagicTick;

    public WarriorContinueHitPolicy(
        IPlayerKnownMagicState playerMagic,
        Func<bool> restrictionEnabled,
        Func<int> minimumIntervalMilliseconds,
        Func<IEnumerable<ushort>> configuredMagicIds,
        Func<uint> tickCount)
    {
        _playerMagic = playerMagic ?? throw new ArgumentNullException(nameof(playerMagic));
        _restrictionEnabled = restrictionEnabled ?? throw new ArgumentNullException(nameof(restrictionEnabled));
        _minimumIntervalMilliseconds = minimumIntervalMilliseconds ?? throw new ArgumentNullException(nameof(minimumIntervalMilliseconds));
        _configuredMagicIds = configuredMagicIds ?? throw new ArgumentNullException(nameof(configuredMagicIds));
        _tickCount = tickCount ?? throw new ArgumentNullException(nameof(tickCount));
    }

    /// <summary>Player-known state is available for the surrounding dispatcher to validate.</summary>
    public bool PlayerHasLearnedMagic(ushort magicId) => _playerMagic.HasLearnedMagic(magicId);

    /// <summary>
    /// Mirrors CanOpenMagic exactly: it always allows opening and does not assign the var
    /// parameter MagicName. The caller remains responsible for checking learned skills.
    /// </summary>
    public bool CanOpenMagic(ushort magicId, ref string magicName)
    {
        _ = magicId;
        _ = magicName;
        return true;
    }

    /// <summary>
    /// Applies the configured continuous-hit restriction. The configured ID collection is
    /// expected to be the host's validated list (Reset_g_WarrContinueMagicIDList only keeps
    /// positive IDs found in UserEngine); this method preserves its direct membership rule.
    /// </summary>
    public bool CanUseMagic(ushort magicId)
    {
        if (!_restrictionEnabled()) return true;
        if (_lastUseMagicId == 0 || _lastUseMagicId == magicId) return true;
        if (!ContainsConfiguredMagic(magicId)) return true;

        uint elapsed = unchecked(_tickCount() - _lastUseMagicTick);
        return elapsed >= (uint)Math.Max(_minimumIntervalMilliseconds(), 0);
    }

    /// <summary>Only a configured skill updates the remembered skill and timestamp.</summary>
    public void UseMagic(ushort magicId)
    {
        if (!ContainsConfiguredMagic(magicId)) return;
        _lastUseMagicId = magicId;
        _lastUseMagicTick = _tickCount();
    }

    private bool ContainsConfiguredMagic(ushort magicId)
    {
        foreach (ushort configuredId in _configuredMagicIds())
            if (configuredId == magicId)
                return true;
        return false;
    }
}
