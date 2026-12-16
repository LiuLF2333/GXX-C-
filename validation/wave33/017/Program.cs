using GameOfGeeM2.CSharp.M2Engine;

static void Equal(long expected, long actual, string name)
{
    if (expected != actual)
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteAuctionDB.pas"));
if (!source.Contains(
        "LastBidPrice - Round((LastBidPrice / 100 * nAuctionTaxRate))",
        StringComparison.Ordinal))
    throw new InvalidOperationException("Delphi seller tax uses the Win32 Extended divide/multiply expression before Round");

Equal(30, SqliteAuctionDB.SellerProceeds(59, 50),
    "Win32 Extended evaluates 59 / 100 * 50 just below 29.5, so Delphi Round returns 29");
Equal(51, SqliteAuctionDB.SellerProceeds(101, 50),
    "the exact halfway tax 50.5 rounds to even 50");
Equal(49, SqliteAuctionDB.SellerProceeds(99, 50),
    "Win32 Extended evaluates 99 / 100 * 50 just above 49.5, so Delphi Round returns 50");
Equal(-3, SqliteAuctionDB.SellerProceeds(7, 150),
    "binary80 intermediate rounding is retained at an exact rational half case");

Console.WriteLine("SqliteAuctionDB Delphi Win32 tax-rounding checks passed.");
