namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

public readonly record struct ClientMoneyMessage(int Recog, int Param, int Tag, string Data);

public interface IClientMoneyMessageHost
{
    string Decode(string encoded);
    void SetMoneyNames(string gameGold, string gamePoint, string gold, string diamond, string gird);
    void SetNewPointNames(string diamond, string gird, string creditPoint);
    bool HasSelf { get; }
    void SetSelfBalances(int gameGold, int gamePoint);
    void SetDiamondAndGird(int diamond, int gird);
    void UpdateShopMoneyInfo();
    void MySelfAbilityChanged();
    void RefreshAbilityPanel();
}

public static class ClMainMoneyMessagePolicy
{
    public static void ProcessGameGoldName(ClientMoneyMessage message, IClientMoneyMessageHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!string.IsNullOrEmpty(message.Data))
        {
            var decoded = host.Decode(message.Data);
            var gold = Take(ref decoded);
            var point = Take(ref decoded);
            var normalGold = Take(ref decoded);
            var diamond = Take(ref decoded);
            var gird = Take(ref decoded);
            host.SetMoneyNames(gold, point, normalGold, diamond, gird);
            host.UpdateShopMoneyInfo();
        }
        if (host.HasSelf)
            host.SetSelfBalances(message.Recog, MakeLong(message.Param, message.Tag));
        host.MySelfAbilityChanged();
        host.RefreshAbilityPanel();
    }

    public static void ProcessNewGamePointName(ClientMoneyMessage message, IClientMoneyMessageHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!string.IsNullOrEmpty(message.Data))
        {
            var decoded = host.Decode(message.Data);
            var diamond = Take(ref decoded);
            var gird = Take(ref decoded);
            host.SetNewPointNames(diamond, gird, decoded);
        }
        host.SetDiamondAndGird(message.Recog, MakeLong(message.Param, message.Tag));
        host.MySelfAbilityChanged();
        host.RefreshAbilityPanel();
    }

    private static string Take(ref string remainder)
    {
        int separator = remainder.IndexOf('\r');
        if (separator < 0)
        {
            string value = remainder;
            remainder = string.Empty;
            return value;
        }
        string result = remainder[..separator];
        remainder = remainder[(separator + 1)..];
        return result;
    }

    private static int MakeLong(int low, int high) =>
        unchecked((int)((ushort)low | ((uint)(ushort)high << 16)));
}
