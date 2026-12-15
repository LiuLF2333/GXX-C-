namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL and global-list operations invoked by the Delphi temp-add handler.</summary>
public interface IWave7TempAddHost
{
    bool TryPrompt(string caption, string prompt, string hint, out string value);
    bool IsValidIpv4(string value);
    void ShowInvalidAddress(string message);
    void AddTemporaryListItem(string value);
    void LockAddressList();
    void AddAddress(string value);
    void UnlockAddressList();
}

/// <summary>
/// Ports TFrmSafeFilter.mniTempAddClick. Input cancel and invalid IPv4 stop before
/// either list changes. The temporary UI row is appended before acquiring the
/// global-address lock. There is deliberately no finally: AddAddress or its host
/// can throw while the lock remains held, matching the source.
/// </summary>
public static class Wave7_054_TempAddClick
{
    public const string DialogCaption = "永久IP过滤";
    public const string DialogPrompt = "请输入一个新的IP地址: ";
    public const string DialogHint = "如：202.103.100.20";
    public const string InvalidAddressMessage = "输入的地址格式错误！";

    public static void Execute(IWave7TempAddHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (!host.TryPrompt(DialogCaption, DialogPrompt, DialogHint, out string value))
            return;

        if (!host.IsValidIpv4(value))
        {
            host.ShowInvalidAddress(InvalidAddressMessage);
            return;
        }

        host.AddTemporaryListItem(value);
        host.LockAddressList();
        string temporaryCopy = value;
        host.AddAddress(temporaryCopy);
        host.UnlockAddressList();
    }
}
