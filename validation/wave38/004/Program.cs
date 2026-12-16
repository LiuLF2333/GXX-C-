using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

string sourceRoot = Path.Combine(AppContext.BaseDirectory, "sources");
string itemEffectsSource = File.ReadAllText(Path.Combine(sourceRoot, "ItemEffects.pas"));
string sabukSource = File.ReadAllText(Path.Combine(sourceRoot, "AttackSabukWallConfig.pas"));

Check(Regex.Matches(itemEffectsSource, @"StrToIntDef\(").Count == 42 &&
      itemEffectsSource.Contains("nIndex := StrToIntDef(sIndex, -1);", StringComparison.Ordinal) &&
      itemEffectsSource.Contains("ItemEffect.AddEffectDrawOrder := StrToIntDef(sAddEffectDrawOrder, 0);",
          StringComparison.Ordinal),
    "Delphi ItemEffects feeds raw tokens to StrToIntDef for all 42 numeric columns");
Check(sabukSource.Contains("sGuildName := Trim(EditGuildName.Text);", StringComparison.Ordinal),
    "Delphi AttackSabukWall trims the guild edit text with SysUtils.Trim");

MethodInfo numberMethod = typeof(ItemEffects).GetMethod(
        "Number", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("ItemEffects.Number was not found.");

int ParseNumber(string? value, int fallback) =>
    (int)(numberMethod.Invoke(null, new object?[] { value, fallback })
        ?? throw new InvalidOperationException("ItemEffects.Number returned null."));

const int Default = 424242;
Check(ParseNumber("10", Default) == 10 && ParseNumber(" 10", Default) == 10,
    "decimal parsing accepts an optional leading ordinary space");
Check(ParseNumber("2147483647", Default) == int.MaxValue &&
      ParseNumber("-2147483648", Default) == int.MinValue &&
      ParseNumber("+2147483647", Default) == int.MaxValue,
    "signed decimal Int32 boundaries are retained");
Check(ParseNumber("2147483648", Default) == Default &&
      ParseNumber("-2147483649", Default) == Default,
    "out-of-range decimal values use the StrToIntDef fallback");
Check(ParseNumber("", Default) == Default &&
      ParseNumber("   ", Default) == Default &&
      ParseNumber(null, Default) == Default &&
      ParseNumber("+", Default) == Default &&
      ParseNumber("-", Default) == Default &&
      ParseNumber("++1", Default) == Default &&
      ParseNumber("0$2A", Default) == Default,
    "empty, sign-only, doubled-sign, and malformed input use the fallback");
Check(ParseNumber("10 ", Default) == Default &&
      ParseNumber("10\t", Default) == Default &&
      ParseNumber("\t10", Default) == Default &&
      ParseNumber("\v10", Default) == Default &&
      ParseNumber("\u00A010", Default) == Default &&
      ParseNumber("10\u00A0", Default) == Default &&
      ParseNumber("\u200310", Default) == Default &&
      ParseNumber("10\u2003", Default) == Default,
    "StrToIntDef rejects tabs, controls, Unicode spaces, and trailing characters");
Check(ParseNumber("12\0ignored", Default) == 12 &&
      ParseNumber("-$10\0tail", Default) == -16 &&
      ParseNumber("$2A\0tail", Default) == 42,
    "StrToIntDef treats NUL after at least one digit as a successful terminator");
Check(ParseNumber("\0" + "12", Default) == Default &&
      ParseNumber("+\0" + "12", Default) == Default &&
      ParseNumber("$\0" + "10", Default) == Default,
    "NUL before the first digit still uses the fallback");
Check(ParseNumber("$10", Default) == 16 &&
      ParseNumber(" $10", Default) == 16 &&
      ParseNumber("0x10", Default) == 16 &&
      ParseNumber("0X10", Default) == 16 &&
      ParseNumber("x10", Default) == 16 &&
      ParseNumber("X10", Default) == 16 &&
      ParseNumber("+$10", Default) == 16 &&
      ParseNumber("-$10", Default) == -16,
    "Delphi dollar, 0x, and bare x hexadecimal forms retain optional signs");
Check(ParseNumber("$FFFFFFFF", Default) == -1 &&
      ParseNumber("$80000000", Default) == int.MinValue &&
      ParseNumber("$0FFFFFFFF", Default) == -1 &&
      ParseNumber("$0000000001", Default) == 1 &&
      ParseNumber("-$FFFFFFFF", Default) == 1 &&
      ParseNumber("-$80000000", Default) == int.MinValue,
    "hexadecimal values use the full 32-bit bit pattern and unchecked negation");
Check(ParseNumber("$10 ", Default) == Default &&
      ParseNumber("\u00A0$10", Default) == Default &&
      ParseNumber("$100000000", Default) == Default &&
      ParseNumber("0x", Default) == Default &&
      ParseNumber("$", Default) == Default,
    "hexadecimal parsing rejects trailing padding, Unicode padding, and overflow");

static string SubmitGuildName(string input)
{
    var host = new CaptureSabukHost();
    using var form = new AttackSabukWallConfigForm(host);
    form.Prepare(add: true);
    form.CheckBoxAll.Checked = false;
    form.EditGuildName.Text = input;
    form.Submit();
    return host.LastLookup
        ?? throw new InvalidOperationException("The form did not look up the guild.");
}

Check(SubmitGuildName("\u0001\u001FAlpha\u000F") == "Alpha",
    "AttackSabukWall removes edge controls through U+0020 like Delphi Trim");
Check(SubmitGuildName("\u00A0Alpha\u2003") == "\u00A0Alpha\u2003",
    "AttackSabukWall preserves edge NBSP and EM SPACE like Delphi Trim");
Check(SubmitGuildName(" \u00A0Alpha\u2003 ") == "\u00A0Alpha\u2003",
    "AttackSabukWall removes only outer code units through U+0020");
Check(SubmitGuildName("   Alpha \t\r\n") == "Alpha",
    "AttackSabukWall still trims ordinary whitespace and controls");

string tempDirectory = Path.Combine(
    Path.GetTempPath(), "wave38-015-item-effects-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDirectory);
try
{
    string filePath = Path.Combine(tempDirectory, "EffectList.txt");

    ItemEffect? LoadOne(string index = "0", string fileIndex1 = "0", string startIndex1 = "0")
    {
        string[] columns = Enumerable.Repeat("0", 42).ToArray();
        columns[0] = index;
        columns[1] = fileIndex1;
        columns[4] = startIndex1;
        File.WriteAllText(filePath, string.Join('\t', columns) + "\tprobe",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        using var effects = new ItemEffects();
        effects.LoadFromFile(filePath, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return effects.Count == 1 ? effects[0] : null;
    }

    ItemEffect? signedHex = LoadOne(index: "10", fileIndex1: "-$FFFFFFFF", startIndex1: "$FFFFFFFF");
    Check(signedHex is not null && signedHex.FileIndex1 == 1 && signedHex.StartIndex1 == ushort.MaxValue,
        "loaded items retain signed hexadecimal negation and 32-bit bit-pattern narrowing");

    ItemEffect? negatedIndex = LoadOne(index: "-$FFFFFFFF");
    Check(negatedIndex is not null && negatedIndex.Index == 1,
        "a row whose index parses to a positive value through -$FFFFFFFF is accepted");

    Check(LoadOne(index: "\u00A010") is null,
        "a token with leading NBSP falls back to -1 and is rejected as an index");
    Check(LoadOne(index: "10\u2003") is null,
        "a token with trailing EM SPACE falls back to -1 and is rejected as an index");
    Check(LoadOne(index: "\v10") is null,
        "a token with leading vertical tab falls back to -1 and is rejected as an index");

    ItemEffect? paddedField = LoadOne(index: "20", fileIndex1: "\u00A01");
    Check(paddedField is not null && paddedField.FileIndex1 == -1,
        "an NBSP-padded numeric field uses its Delphi StrToIntDef fallback");
}
finally
{
    Directory.Delete(tempDirectory, recursive: true);
}

Console.WriteLine("Wave 38 AttackSabukWall trim and ItemEffects integer parsing checks passed.");

sealed class CaptureSabukHost : IAttackSabukWallHost
{
    public string? LastLookup { get; private set; }
    public IReadOnlyList<IAttackSabukGuild> Guilds => Array.Empty<IAttackSabukGuild>();
    public IAttackSabukCastle CurrentCastle { get; } = new CaptureSabukCastle();
    public IAttackSabukAttacker? SelectedAttacker => null;

    public IAttackSabukGuild? FindGuild(string guildName)
    {
        LastLookup = guildName;
        return new CaptureSabukGuild(guildName);
    }

    public void RefreshCastleAttackSabukWall() { }
    public void ShowMessage(string message, string caption, MessageBoxIcon icon) { }
}

sealed class CaptureSabukGuild(string name) : IAttackSabukGuild
{
    public string Name { get; } = name;
}

sealed class CaptureSabukCastle : IAttackSabukCastle
{
    public IReadOnlyList<IAttackSabukAttacker> Attackers { get; } = Array.Empty<IAttackSabukAttacker>();
    public void AddAttackerInfo(IAttackSabukGuild guild, DateTime attackDate) { }
    public void Save() { }
}
