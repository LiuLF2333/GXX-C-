namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>
/// Normalizes an uninitialized managed event-table slot to Delphi's default empty string.
/// Delphi initializes every element of <c>sLuaEvent</c> to <c>''</c>, while a freshly
/// allocated C# <c>string[]</c> contains null elements.
/// </summary>
public static class LuaEventSlotPolicy
{
    public static string NormalizeName(string? functionName) => functionName ?? string.Empty;

    public static bool IsBound(string? functionName) => NormalizeName(functionName).Length != 0;
}
