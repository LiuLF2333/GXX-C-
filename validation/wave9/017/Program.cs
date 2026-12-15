using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var root = Path.Combine(Path.GetTempPath(), "GameOfGeeM2-Wave9-UserCmds-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string path = Path.Combine(root, "UserCmd.txt");
    File.WriteAllText(path, "; comment\r\nhelp 1\r\n  status\t$2A\r\nsignedhex +$2A\r\nbad not-a-number\r\nnegative -1\r\n", Encoding.ASCII);

    var runtime = new RecordingRuntime();
    var commands = new TUserCmds(root, runtime, Encoding.ASCII);
    commands.LoadFromFile();
    Check(commands.Count == 3 && commands.RecordCount == 3, "loader keeps valid lines and resets record count");
    Check(commands.Get("HELP") == 1 && commands.Get("status") == 42 && commands.Get("signedhex") == 42,
        "case-insensitive lookup and Delphi signed and unsigned $-hex parsing");
    Check(commands.Delete("signedhex") && commands.Count == 2 && commands.RecordCount == 2,
        "signed hexadecimal command index remains a normal deletable record");
    Check(commands.Find(42) && commands.Find("help") && !commands.Find("missing"), "overloaded Find behavior");
    Check(commands.GetStrings(0) == "help" && commands.GetObjects(1) == 42, "string and integer object projections");

    commands.Add("HELP", 10);
    Check(commands.RecordCount == 3 && commands.Count == 3, "Add accepts duplicates and increments record count");
    Check(commands.Delete("help") && commands.Get("help") == 10 && commands.RecordCount == 2,
        "Delete by name removes only the first CompareText match");
    Check(commands.Delete(42) && commands.RecordCount == 1 && !commands.Delete(42),
        "Delete by index removes the first match and preserves the mutation count");
    commands.SaveToFile();
    Check(File.ReadAllLines(path).SequenceEqual(new[] { "HELP\t10" }), "save writes tab-delimited command/index rows");

    Check(commands.GotoLable(new object(), "help"), "command label dispatch succeeds when the runtime is present");
    Check(runtime.Events.SequenceEqual(new[] { "reset", "goto:@UserCmd10:False" }), "label dispatch resets before calling the NPC runtime");
    runtime.Events.Clear();
    commands.GotoLable(new object(), -1);
    Check(runtime.Events.Count == 0, "negative direct index does not invoke the runtime");

    commands.Add("I", 11);
    CultureInfo previousCulture = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        Check(commands.Get("ı") == -1 && !commands.Find("ı") && !commands.Delete("ı"),
            "production UserCmds does not equate ASCII I with dotless i under Turkish culture");
        Check(commands.Get("i") == 11 && commands.Find("i"),
            "production UserCmds folds ordinary ASCII letters under Turkish culture");
        Check(commands.Delete("i") && !commands.Find("I"),
            "production Delete removes the ASCII case-insensitive match");

        commands.Add("I", 12);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Check(commands.Get("i") == 12 && commands.Delete("I"),
            "production UserCmds retains locale-independent ASCII matching under invariant culture");
    }
    finally
    {
        CultureInfo.CurrentCulture = previousCulture;
    }

    Console.WriteLine("Wave9/017 UserCmds checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

sealed class RecordingRuntime : IUserCommandRuntime
{
    public List<string> Events { get; } = [];
    public void ResetScriptGotoCount(object playObject) => Events.Add("reset");
    public void GotoLabel(object playObject, string label, bool flag) => Events.Add($"goto:{label}:{flag}");
}
