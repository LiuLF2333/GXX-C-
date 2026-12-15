using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

const string Section = "Setup";
const string Key = "SoftVersionDate";

var missing = new ConfigHost(defaultSoftVersionDate: 20020522);
Check(GameConfigSoftVersionDatePolicy.Load(missing) == 20020522, "Missing key should load the global default.");
Check(missing.SoftVersionDate == 20020522, "Load must assign the loaded version to the global config.");
Check(missing.Calls.SequenceEqual([
    $"Read:{Section}:{Key}:-1",
    $"Write:{Section}:{Key}:20020522",
    $"Read:{Section}:{Key}:20020522",
    "Assign:20020522"]), "Missing-key probe/write/read/assign order mismatch.");

var negative = new ConfigHost(defaultSoftVersionDate: 20040101, persisted: -9);
Check(GameConfigSoftVersionDatePolicy.Load(negative) == 20040101, "Negative persisted key should be replaced by the default.");
Check(negative.Calls.Count(call => call == $"Write:{Section}:{Key}:20040101") == 1,
    "Negative persisted value should cause exactly one default write.");

var existing = new ConfigHost(defaultSoftVersionDate: 20020522, persisted: 20260131);
Check(GameConfigSoftVersionDatePolicy.Load(existing) == 20260131, "Nonnegative persisted key should win.");
Check(!existing.Calls.Any(call => call.StartsWith("Write:", StringComparison.Ordinal)),
    "A valid persisted value must not be rewritten during load.");
Check(existing.Calls.SequenceEqual([
    $"Read:{Section}:{Key}:-1",
    $"Read:{Section}:{Key}:20020522",
    "Assign:20260131"]), "Existing-key load order mismatch.");

var save = new ConfigHost(defaultSoftVersionDate: 20020522, persisted: 20020522);
Check(GameConfigSoftVersionDatePolicy.TrySaveEditorText("  20261212  ", save), "Valid trimmed version date should save.");
Check(save.SoftVersionDate == 20261212, "Successful save must assign config before persistence.");
Check(save.Calls.TakeLast(2).SequenceEqual(["Assign:20261212", $"Write:{Section}:{Key}:20261212"]),
    "Save must assign then write the exact Setup key.");
Check(save.Errors.Count == 0 && save.FocusCount == 0, "Valid input should not report/focus an error.");

foreach (string invalid in new[] { "", "  ", "-1", "not-a-date", "2147483648", "$FFFFFFFF" })
{
    var invalidHost = new ConfigHost(defaultSoftVersionDate: 20020522, persisted: 20020522);
    Check(!GameConfigSoftVersionDatePolicy.TrySaveEditorText(invalid, invalidHost), $"Invalid input [{invalid}] should be rejected.");
    Check(invalidHost.SoftVersionDate == 20020522, "Rejected input must not mutate the global config.");
    Check(!invalidHost.Calls.Any(call => call.StartsWith("Write:", StringComparison.Ordinal) || call.StartsWith("Assign:", StringComparison.Ordinal)),
        "Rejected input must not assign or write the INI key.");
    Check(invalidHost.Errors.SequenceEqual([("客户端版号设置错误！", "错误信息")]) && invalidHost.FocusCount == 1,
        "Rejected input should show the source error and focus the version editor once.");
}

Check(GameConfigSoftVersionDatePolicy.ParseDelphiIntegerDef("+$1F", 42) == 31, "Signed Delphi hex parsing mismatch.");
Check(GameConfigSoftVersionDatePolicy.ParseDelphiIntegerDef("$7FFFFFFF", -1) == int.MaxValue, "Positive Int32 hex boundary mismatch.");
Check(GameConfigSoftVersionDatePolicy.ParseDelphiIntegerDef("-$80000000", -1) == int.MinValue, "Negative Int32 hex boundary mismatch.");

Console.WriteLine("GameConfig SoftVersionDate policy checks passed.");

sealed class ConfigHost(int defaultSoftVersionDate, int? persisted = null) : ISoftVersionDateConfigHost
{
    private int? _persisted = persisted;
    public int DefaultSoftVersionDate { get; } = defaultSoftVersionDate;
    public int SoftVersionDate { get; private set; } = defaultSoftVersionDate;
    public List<string> Calls { get; } = [];
    public List<(string Message, string Caption)> Errors { get; } = [];
    public int FocusCount { get; private set; }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        Calls.Add($"Read:{section}:{key}:{defaultValue}");
        return _persisted ?? defaultValue;
    }

    public void WriteInteger(string section, string key, int value)
    {
        Calls.Add($"Write:{section}:{key}:{value}");
        _persisted = value;
    }

    public void SetSoftVersionDate(int value)
    {
        Calls.Add($"Assign:{value}");
        SoftVersionDate = value;
    }

    public void ShowError(string message, string caption) => Errors.Add((message, caption));
    public void FocusSoftVersionDateEditor() => FocusCount++;
}
