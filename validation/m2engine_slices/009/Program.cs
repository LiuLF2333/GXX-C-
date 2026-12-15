using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost { IsOpened = true };
var handlers = new ConfigClientToolbarButtons(host);
var cases = new (Func<bool> Invoke, string Control, string Field)[]
{
    (handlers.CheckBoxControlHelpButtonClick, "CheckBoxControlHelpButton", "boControlHelpButton"),
    (handlers.CheckBoxRankButtonClick, "CheckBoxRankButton", "boRankButton"),
    (handlers.CheckBoxWhisperButtonClick, "CheckBoxWhisperButton", "boWhisperButton"),
    (handlers.CheckBoxActionLogButtonClick, "CheckBoxActionLogButton", "boActionLogButton"),
    (handlers.CheckBoxMissionButtonClick, "CheckBoxMissionButton", "boMissionButton"),
    (handlers.CheckBoxWebButtonClick, "CheckBoxWebButton", "boWebButton")
};

for (int i = 0; i < cases.Length; i++)
{
    var item = cases[i];
    bool expected = (i & 1) == 0;
    host.CheckedValues[item.Control] = expected;
    host.Calls.Clear();

    Check(item.Invoke(), $"{item.Control} should apply while form is open");
    Check(host.Calls.SequenceEqual(new[]
    {
        "checked:" + item.Control,
        "config:" + item.Field + "=" + expected,
        "mark-modified"
    }), $"{item.Control} must preserve source call order and mapping");
    Check(host.ConfigValues[item.Field] == expected, $"{item.Field} receives the checkbox value");
}

// When boOpened is false, every source handler exits before reading the checkbox or calling ModValue.
host.IsOpened = false;
foreach (var item in cases)
{
    host.Calls.Clear();
    Check(!item.Invoke(), $"{item.Control} should exit when form is not open");
    Check(host.Calls.Count == 0, $"{item.Control} must have no side effects when closed");
}

Console.WriteLine("M2Engine slice 009 toolbar-button handler checks passed.");

sealed class RecordingHost : IConfigClientToolbarButtonHost
{
    public bool IsOpened { get; set; }
    public Dictionary<string, bool> CheckedValues { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, bool> ConfigValues { get; } = new(StringComparer.Ordinal);
    public List<string> Calls { get; } = new();

    public bool GetChecked(string controlName)
    {
        Calls.Add("checked:" + controlName);
        return CheckedValues[controlName];
    }

    public void SetConfigBoolean(string fieldName, bool value)
    {
        Calls.Add("config:" + fieldName + "=" + value);
        ConfigValues[fieldName] = value;
    }

    public void MarkModified() => Calls.Add("mark-modified");
}
