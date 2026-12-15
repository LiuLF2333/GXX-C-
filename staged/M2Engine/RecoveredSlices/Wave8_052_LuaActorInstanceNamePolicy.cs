namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>Preserves Delphi's acceptance of empty and whitespace instance names.</summary>
public static class LuaActorInstanceNamePolicy
{
    public static string PreserveDelphiString(string instanceName) =>
        instanceName ?? throw new ArgumentNullException(nameof(instanceName));
}
