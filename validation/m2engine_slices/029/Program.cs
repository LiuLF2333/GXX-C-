using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new GuildPriceHost { IsMaster = true };

// Non-castle merchants and castle merchants without an attached castle do not query guild state.
Check(MerchantCommandPolicy.GetUserPrice(1000,
    new MerchantUserPriceContext(false, true, 135, 50), host) == 1350, "ordinary merchant rate");
Check(host.Calls == 0, "ordinary merchant must skip guild query");
Check(MerchantCommandPolicy.GetUserPrice(1000,
    new MerchantUserPriceContext(true, false, 135, 50), host) == 1350, "castle merchant without castle uses ordinary rate");
Check(host.Calls == 0, "missing castle must short-circuit guild query");

// The castle/guild-master check is the only branch applying the member rate and 60% floor.
Check(MerchantCommandPolicy.GetUserPrice(1000,
    new MerchantUserPriceContext(true, true, 100, 50), host) == 600, "member rate floor");
Check(host.Calls == 1, "eligible castle merchant queries master membership once");

host.IsMaster = false;
Check(MerchantCommandPolicy.GetUserPrice(1000,
    new MerchantUserPriceContext(true, true, 100, 50), host) == 1000, "non-master uses full merchant rate");
Check(host.Calls == 2, "non-master membership check once");

// Delphi Round is ties-to-even, including the intermediate member-rate rounding.
host.IsMaster = true;
Check(MerchantCommandPolicy.GetUserPrice(1,
    new MerchantUserPriceContext(false, false, 50, 100), host) == 0, "ordinary 0.5 rounds to even zero");
Check(MerchantCommandPolicy.GetUserPrice(1,
    new MerchantUserPriceContext(false, false, 150, 100), host) == 2, "ordinary 1.5 rounds to even two");
Check(MerchantCommandPolicy.GetUserPrice(100,
    new MerchantUserPriceContext(true, true, 101, 75), host) == 76, "member rate 75.75 rounds to 76 before item calculation");
Check(MerchantCommandPolicy.GetUserPrice(-100,
    new MerchantUserPriceContext(false, false, 100, 100), host) == -100, "negative source price is not clamped");

bool overflowReported = false;
try
{
    _ = MerchantCommandPolicy.GetUserPrice(int.MaxValue,
        new MerchantUserPriceContext(false, false, int.MaxValue, 100), host);
}
catch (OverflowException) { overflowReported = true; }
Check(overflowReported, "out-of-range rounded price must not silently wrap");

bool nullHostRejected = false;
try { _ = MerchantCommandPolicy.GetUserPrice(10, default, null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "guild host boundary is required");

Console.WriteLine("MerchantCommandPolicy checks passed.");

sealed class GuildPriceHost : IMerchantGuildPriceHost
{
    public bool IsMaster { get; set; }
    public int Calls { get; private set; }
    public bool IsCurrentUserGuildMaster()
    {
        Calls++;
        return IsMaster;
    }
}
