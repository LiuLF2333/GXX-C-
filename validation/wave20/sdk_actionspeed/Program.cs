using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string sdkPath = Path.Combine(root, "GameOfGeeM2", "Client-HGE", "SDK.pas");
string sdk = File.ReadAllText(sdkPath);

Match constants = Regex.Match(sdk,
    @"HALF_SPEED_INTERVALS_COUNT\s*=\s*(\d+)\s*;\s*SPEED_INTERVALS_COUNT\s*=\s*HALF_SPEED_INTERVALS_COUNT\s*\*\s*2\s*\+\s*1\s*;",
    RegexOptions.Singleline);
Check(constants.Success, "Pascal declares the symmetric speed range from HALF_SPEED_INTERVALS_COUNT");
Check(int.Parse(constants.Groups[1].Value) == ClientSdkActionSpeed.HALF_SPEED_INTERVALS_COUNT,
    "the C# half-range constant matches SDK.pas");
Check(ClientSdkActionSpeed.SPEED_INTERVALS_COUNT == 401,
    "the SDK has exactly 401 Word entries per action mode");

Match speedType = Regex.Match(sdk,
    @"TSpeedIntervals\s*=\s*array\s*\[\s*0\s*\.\.\s*SPEED_INTERVALS_COUNT\s*-\s*1\s*\]\s+of\s+Word\s*;",
    RegexOptions.IgnoreCase);
Check(speedType.Success, "Pascal source array is zero-based and stores Word entries");
Match enumMatch = Regex.Match(sdk,
    @"TAntiPlugActionMode\s*=\s*\((?<body>.*?)\);",
    RegexOptions.Singleline);
Check(enumMatch.Success, "Pascal action-mode enum exists");
string enumBody = Regex.Replace(enumMatch.Groups["body"].Value, @"\(\*.*?\*\)|\{.*?\}|//[^\r\n]*", string.Empty,
    RegexOptions.Singleline);
string[] sourceModes = Regex.Matches(enumBody,
        @"\b(am[A-Za-z0-9_]+)\b")
    .Select(m => m.Groups[1].Value)
    .ToArray();
string[] expectedModes = Enum.GetNames<ClientSdkAntiPlugActionMode>()
    .Select(name => "am" + name)
    .ToArray();
Check(sourceModes.SequenceEqual(expectedModes),
    "C# enum ordinals match every active Pascal TAntiPlugActionMode entry");
Check(sourceModes.Length == ClientSdkActionSpeed.ActionModeCount,
    "the Delphi table has one row per active action mode");
Check(Regex.IsMatch(sdk,
        @"g_wActionSpeedIntervals\s*:\s*array\s*\[\s*TAntiPlugActionMode\s*\]\s+of\s+TSpeedIntervals\s*;"),
    "Pascal global table is indexed by the action enum");

Check(ClientSdkActionSpeed.g_wActionSpeedIntervals.Length == sourceModes.Length,
    "C# global contains one independent row per enum key");
Check(ClientSdkActionSpeed.g_wActionSpeedIntervals.All(row => row.Length == 401),
    "all rows contain the full 401-slot range");
Check(ClientSdkActionSpeed.g_wActionSpeedIntervals.All(row => row.All(value => value == 0)),
    "global table starts zero-initialized like the Delphi unit global");
ClientSdkActionSpeed.g_wActionSpeedIntervals[(int)ClientSdkAntiPlugActionMode.Hit][200] = 37;
Check(ClientSdkActionSpeed.g_wActionSpeedIntervals[(int)ClientSdkAntiPlugActionMode.Hit][200] == 37,
    "an action interval can be updated through the public mutable table");
Check(ClientSdkActionSpeed.g_wActionSpeedIntervals[(int)ClientSdkAntiPlugActionMode.Spell][200] == 0,
    "updating one action does not alias another mode's interval row");

Console.WriteLine("Client SDK action-speed table checks passed.");

static string FindWorkspaceRoot()
{
    DirectoryInfo? directory = new(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "Client-HGE", "SDK.pas")))
            return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 workspace root.");
}
