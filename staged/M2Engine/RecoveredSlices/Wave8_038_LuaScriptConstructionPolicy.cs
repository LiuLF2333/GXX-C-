namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>
/// Mirrors Delphi constructor-failure cleanup after the Lua runtime has been
/// allocated: if any subsequent registration or script-loading step fails, the
/// partially initialized runtime is destroyed before the exception escapes.
/// </summary>
public static class LuaScriptConstructionPolicy
{
    public static T Initialize<T>(T runtime, Action<T> configure)
        where T : class, IDisposable
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(configure);

        try
        {
            configure(runtime);
            return runtime;
        }
        catch
        {
            runtime.Dispose();
            throw;
        }
    }
}
