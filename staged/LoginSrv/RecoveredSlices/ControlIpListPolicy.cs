namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>Operations on LoginSrv's control-IP list and the parallel VCL list box.</summary>
public interface IControlIpListHost
{
    int VisualItemCount { get; }
    int SelectedVisualIndex { get; }
    bool IsValidIpv4(string address);
    void ShowInvalidAddressMessage(string message);
    void EnterListLock();
    void ExitListLock();
    int FindAddressIndex(string address);
    void AddAddress(string address);
    void DeleteAddress(int index);
    void ClearAddresses();
    void AddVisualAddress(string address);
    void DeleteVisualAddress(int index);
    void ClearVisualAddresses();
    void SaveAddressFile(string path);
}

/// <summary>
/// Source-order policy for BasicSet.mniIPAddClick, mniIPDeleteClick, and
/// mniIPClearClick. It deliberately keeps file persistence inside the add lock,
/// but outside the delete/clear lock, as the Delphi handlers do.
/// </summary>
public static class ControlIpListPolicy
{
    public const string InvalidAddressMessage = "输入的地址格式错误！";

    /// <param name="accepted">False represents InputQueryEx cancellation.</param>
    public static void Add(bool accepted, string? address, string listPath, IControlIpListHost host)
    {
        ArgumentNullException.ThrowIfNull(listPath);
        ArgumentNullException.ThrowIfNull(host);
        if (!accepted) return;

        address ??= string.Empty;
        if (!host.IsValidIpv4(address))
        {
            host.ShowInvalidAddressMessage(InvalidAddressMessage);
            return;
        }

        host.EnterListLock();
        try
        {
            if (host.FindAddressIndex(address) < 0)
            {
                host.AddAddress(address);
                host.AddVisualAddress(address);
                host.SaveAddressFile(listPath);
            }
        }
        finally
        {
            host.ExitListLock();
        }
    }

    public static void DeleteSelected(string listPath, IControlIpListHost host)
    {
        ArgumentNullException.ThrowIfNull(listPath);
        ArgumentNullException.ThrowIfNull(host);
        int index = host.SelectedVisualIndex;
        if (index < 0 || index >= host.VisualItemCount) return;

        host.EnterListLock();
        try
        {
            host.DeleteAddress(index);
        }
        finally
        {
            host.ExitListLock();
        }

        host.DeleteVisualAddress(index);
        host.SaveAddressFile(listPath);
    }

    public static void Clear(string listPath, IControlIpListHost host)
    {
        ArgumentNullException.ThrowIfNull(listPath);
        ArgumentNullException.ThrowIfNull(host);

        host.EnterListLock();
        try
        {
            host.ClearAddresses();
        }
        finally
        {
            host.ExitListLock();
        }

        host.ClearVisualAddresses();
        host.SaveAddressFile(listPath);
    }
}
