using GameOfGeeM2.CSharp.M2Engine;

var rules = new CastleRules();
Require(rules.TaxRatePercent == 5, "default castle tax rate");
Require(rules.DailyGoldLimit == 2_000_000, "M2Share default daily castle income limit");
Require(rules.GoldLimit == 10_000_000, "M2Share default castle treasury limit");
Require(rules.StartWarDays == 4, "M2Share default start-war day offset");
Require(rules.StartWarHour == 20, "M2Share default start-war hour");
Require(rules.WarDurationMilliseconds == 3 * 60 * 60 * 1000, "M2Share default war duration");
Require(rules.EndWarningMilliseconds == 10 * 60 * 1000, "M2Share default war-end warning time");
Require(rules.CaptureDelayMilliseconds == 10 * 60 * 1000, "M2Share default castle capture delay");

string gameRoot = FindGameRoot();
string source = File.ReadAllText(Path.Combine(gameRoot, "M2Engine", "M2Share.pas"));
Require(source.Contains("nCastleTaxRate: 5", StringComparison.Ordinal), "Delphi source has default tax rate 5");
Require(source.Contains("nCastleGoldMax: 10000000", StringComparison.Ordinal), "Delphi source has default treasury limit 10,000,000");
Require(source.Contains("nCastleOneDayGold: 2000000", StringComparison.Ordinal), "Delphi source has default daily income limit 2,000,000");
Require(source.Contains("nStartCastleWarDays: 4", StringComparison.Ordinal), "Delphi source has default start-war day offset 4");
Require(source.Contains("nStartCastlewarTime: 20", StringComparison.Ordinal), "Delphi source has default start-war hour 20");
Require(source.Contains("dwShowCastleWarEndMsgTime: 10 * 60 * 1000", StringComparison.Ordinal), "Delphi source has default war-end warning time");
Require(source.Contains("dwCastleWarTime: 3 * 60 * 60 * 1000", StringComparison.Ordinal), "Delphi source has default war duration");
Require(source.Contains("dwGetCastleTime: 10 * 60 * 1000", StringComparison.Ordinal), "Delphi source has default capture delay");

Console.WriteLine("Castle rules defaults match Delphi M2Share.pas.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "M2Engine", "M2Share.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source root.");
}
