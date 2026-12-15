namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Delphi managed strings may be nil and are observed as empty when assigned
/// to another managed string. This adapter preserves that boundary for
/// MagicACInfo names supplied through nullable/plugin-facing call sites.
/// </summary>
public static class Wave9_013_MagicACStringPolicy
{
    public static string NormalizeDelphiString(string? value) =>
        MagicACInfo.NormalizeDelphiString(value);

    public static MagicACInfo CreateDefault(ushort magicId, string? magicName) =>
        MagicACInfo.CreateDefault(magicId, magicName);
}
