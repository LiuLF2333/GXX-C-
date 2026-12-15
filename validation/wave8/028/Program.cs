using GameOfGeeM2.CSharp.M2Engine.LuaScript;

Check(!LuaEventSlotPolicy.IsBound(null), "Uninitialized Delphi string slots are empty and must be treated as unbound.");
Check(LuaEventSlotPolicy.NormalizeName(null) == string.Empty, "Null managed slot must normalize to the Delphi empty-string default.");
Check(!LuaEventSlotPolicy.IsBound(string.Empty), "Explicit empty event name must be unbound.");
Check(LuaEventSlotPolicy.IsBound("OnLogin"), "A nonempty registered function name must be bound.");
Check(LuaEvent.LUAEVENTCOUNT == 60, "The policy remains scoped to the source event-table contract.");
Console.WriteLine("OK: null-initialized C# event slots normalize to Delphi empty strings.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
