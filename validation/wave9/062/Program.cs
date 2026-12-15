using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateShare.pas"));
string form = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmItemEatCD.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmItemEatCD.dfm"));

Check(share.Contains("TItemCDTime = record", StringComparison.Ordinal), "cooldown record exists");
Check(Regex.IsMatch(share, @"TItemCDTime\s*=\s*record(?:(?!end;).)*NormalHP:\s*LongWord", RegexOptions.Singleline),
    "cooldown storage uses LongWord fields");
Check(Regex.IsMatch(form, @"seHumNormalHP0\.Value\s*:=\s*g_EatItemCDConfig\.Hum\[0\]\.NormalHP", RegexOptions.CultureInvariant),
    "FormCreate copies stored LongWord directly into Integer spin Value");
Check(Regex.IsMatch(form, @"g_EatItemCDConfig\.Hum\[0\]\.NormalHP\s*:=\s*seHumNormalHP0\.Value", RegexOptions.CultureInvariant),
    "btnOK copies signed spin Value directly back into LongWord storage");

MatchCollection spinEdits = Regex.Matches(dfm, @"object\s+(se(?:Hum|Hero)\w+):\s*TSpinEditEx(?<body>.*?)(?=\r?\n\s*end)", RegexOptions.Singleline);
Check(spinEdits.Count == 42, $"DFM has 42 item cooldown spin edits, found {spinEdits.Count}");
foreach (Match edit in spinEdits)
{
    string body = edit.Groups["body"].Value;
    Check(Regex.IsMatch(body, @"\bMinValue\s*=\s*0\b", RegexOptions.CultureInvariant), $"{edit.Groups[1].Value} has MinValue=0 sentinel");
    Check(Regex.IsMatch(body, @"\bMaxValue\s*=\s*0\b", RegexOptions.CultureInvariant), $"{edit.Groups[1].Value} has MaxValue=0 sentinel");
}

string portFormSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmItemEatCD.cs"));
Check(portFormSource.Contains("Minimum = int.MinValue", StringComparison.Ordinal) &&
      portFormSource.Contains("Maximum = int.MaxValue", StringComparison.Ordinal),
    "production item cooldown controls use signed, unbounded Integer range");
Check(Regex.IsMatch(portFormSource, @"Value\s*=\s*Wave9_062_ItemEatCooldownSpinValuePolicy\.ToSpinValue", RegexOptions.CultureInvariant) &&
      Regex.IsMatch(portFormSource, @"SetValue\(ref\s+(?:human|hero),\s*field,\s*Wave9_062_ItemEatCooldownSpinValuePolicy\.FromSpinValue", RegexOptions.CultureInvariant),
    "production form applies signed/unsigned conversions on both load and save");

var host = new FakeCooldownHost();
host.Configuration.Human[0].NormalHP = 0x8000_0000;
host.Configuration.Hero[2].Other = uint.MaxValue;
using (var dialog = new TFrmItemEatCD(host))
{
    NumericUpDown highBit = dialog.GetInput(hero: false, jobIndex: 0, fieldIndex: 0);
    NumericUpDown allBits = dialog.GetInput(hero: true, jobIndex: 2, fieldIndex: 6);
    Check(highBit.Minimum == int.MinValue && highBit.Maximum == int.MaxValue,
        "production control has full Delphi Integer range");
    Check(highBit.Value == int.MinValue, "production control displays high-bit LongWord as signed Integer");
    Check(allBits.Value == -1, "production control displays all-one LongWord as -1");
    highBit.Value = -123456;
    dialog.AcceptChanges();
}
Check(host.Configuration.Human[0].NormalHP == unchecked((uint)-123456),
    "production dialog saves a negative signed value to LongWord by bit pattern");
Check(host.Configuration.Hero[2].Other == uint.MaxValue,
    "production dialog round-trips uint.MaxValue through signed control");
Check(host.Writes.Contains(("HumanItemEatCD", "1NormalHP", -123456)),
    "production dialog writes the signed bit pattern through Delphi Integer INI API");

Check(Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(0) == 0, "zero value");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(0x7fff_ffff) == int.MaxValue, "largest positive spin value");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(0x8000_0000) == int.MinValue, "high-bit LongWord appears negative in signed spin edit");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.ToSpinValue(uint.MaxValue) == -1, "all-one LongWord appears as -1");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.FromSpinValue(-1) == uint.MaxValue, "negative edit wraps to LongWord");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.FromSpinValue(int.MinValue) == 0x8000_0000, "negative boundary wraps by bit pattern");
Check(Wave9_062_ItemEatCooldownSpinValuePolicy.FromSpinValue(-123456) == unchecked((uint)-123456), "negative user entry retains Delphi ordinal conversion");

Console.WriteLine("Wave9/062 Delphi LongWord-to-spin-edit boundary checks passed.");

sealed class FakeCooldownHost : IItemEatCooldownHost
{
    public ItemEatCooldownConfiguration Configuration { get; } = new();
    public List<(string Section, string Key, int Value)> Writes { get; } = [];
    public ItemEatCooldownConfiguration ReadConfiguration() => Configuration.Clone();
    public void CommitConfiguration(ItemEatCooldownConfiguration configuration)
    {
        Array.Copy(configuration.Human, Configuration.Human, 3);
        Array.Copy(configuration.Hero, Configuration.Hero, 3);
    }
    public void WriteInteger(string section, string key, int value) => Writes.Add((section, key, value));
}
