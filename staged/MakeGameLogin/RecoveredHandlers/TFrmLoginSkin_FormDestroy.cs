namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host-owned skin-data lookup and release operations used by the recovered login-skin form.
/// The skin block is native-style opaque data rather than a managed component instance.
/// </summary>
public interface ITFrmLoginSkinFormDestroyHost
{
    object? GetSkinObject(object form);
    void FreeSkinData(object? skinData);
}

/// <summary>
/// Translation of TFrmLoginSkin.FormDestroy: fetch this form's skin block, then
/// release it through the explicit skin-data cleanup routine. The cleanup routine
/// owns the nil check, field destruction order, and block release.
/// </summary>
public static class TFrmLoginSkin_FormDestroy
{
    public static void Execute(ITFrmLoginSkinFormDestroyHost host, object form)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(form);

        object? skinData = host.GetSkinObject(form);
        host.FreeSkinData(skinData);
    }
}
