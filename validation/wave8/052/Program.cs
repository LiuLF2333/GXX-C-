using GameOfGeeM2.CSharp.M2Engine.LuaScript;

foreach (string name in new[] { "", " ", "  actor  ", "actor" })
{
    string actual = LuaActorInstanceNamePolicy.PreserveDelphiString(name);
    if (!string.Equals(actual, name, StringComparison.Ordinal))
        throw new InvalidOperationException("Delphi String instance names must pass through without trimming or whitespace rejection.");
}

try
{
    LuaActorInstanceNamePolicy.PreserveDelphiString(null!);
    throw new InvalidOperationException("A null CLR reference is not a Delphi String value.");
}
catch (ArgumentNullException)
{
}

Console.WriteLine("Lua actor instance name compatibility checks passed.");
