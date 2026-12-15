using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

ValidateAssignment();
ValidateDelphiSource();
ValidateKeyboardSelection();
ValidateButtonSelection();
Console.WriteLine("Wave13 manifest_089 strict Release checks passed.");

static void ValidateAssignment()
{
    string output = AppContext.BaseDirectory;
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "089");
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == 1, "task 089 contains exactly one assigned source");

    JsonElement file = files[0];
    Check(file.GetProperty("source").GetString() == "Client-HGE\\GUI\\Mir\\SerialWindowsDlg.pas",
        "task 089 source assignment is exact");
    string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(candidates.SequenceEqual([
        "CSharpPort\\staged\\Client-HGE\\GUI\\Mir\\RecoveredSlices\\Wave11_089_SerialWindowsServerSelection.cs"
    ], StringComparer.Ordinal), "task 089 has exactly the recovered server-selection candidate");
    Check(File.Exists(Path.Combine(output, "SerialWindowsDlg.pas")), "assigned Delphi source is present in Release output");
    Check(File.Exists(Path.Combine(output, "Wave11_089_SerialWindowsServerSelection.candidate.cs")),
        "assigned C# candidate is present in Release output");
}

static void ValidateDelphiSource()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SerialWindowsDlg.pas"));
    string[] controls = ["DSServer1", "DSServer2", "DSServer3", "DSServer4", "DSServer5", "DSServer6"];
    string[] indices = ["0", "1", "2", "3", "4", "5"];
    int keyboardStart = source.IndexOf("procedure TSerialWindows.DServerDlgKeyDown(", StringComparison.Ordinal);
    int clickStart = source.IndexOf("procedure TSerialWindows.DSServer1Click(", StringComparison.Ordinal);
    int nextProcedure = source.IndexOf("procedure TSerialWindows.DLoginNewDirectPaint(", clickStart, StringComparison.Ordinal);
    Check(keyboardStart >= 0 && clickStart > keyboardStart && nextProcedure > clickStart,
        "Delphi source contains both assigned event handlers in order");
    string keyboard = source[keyboardStart..clickStart];
    string click = source[clickStart..nextProcedure];

    Check(keyboard.Contains("if Key = 13 then begin", StringComparison.Ordinal), "Delphi handles Enter only");
    Check(keyboard.Contains("svname := '';", StringComparison.Ordinal), "Delphi starts keyboard selection empty");
    int prior = -1;
    for (int i = 0; i < controls.Length; i++)
    {
        int controlPosition = keyboard.IndexOf($"if {controls[i]}.Visible then begin", StringComparison.Ordinal);
        int indexPosition = keyboard.IndexOf($"g_ServerList.Strings[{indices[i]}]", StringComparison.Ordinal);
        Check(controlPosition > prior && indexPosition > controlPosition,
            $"Delphi scans visible slot {i} and reads its matching zero-based list entry in slot order");
        prior = controlPosition;
    }
    Check(Ordered(keyboard, "frmMain.SendSelectServer(svname);", "DServerDlg.Visible := False;",
            "DSSrvClose.Visible := False;", "g_sServerName := svname;"),
        "keyboard completion sends, hides the dialog and close control, then stores the selected name");

    prior = -1;
    for (int i = 0; i < controls.Length; i++)
    {
        int controlPosition = click.IndexOf($"if Sender = {controls[i]} then begin", StringComparison.Ordinal);
        int indexPosition = click.IndexOf($"g_ServerList.Strings[{indices[i]}]", StringComparison.Ordinal);
        Check(controlPosition > prior && indexPosition > controlPosition,
            $"Delphi click sender slot {i} maps to its matching zero-based list entry");
        prior = controlPosition;
    }
    Check(click.Contains("g_sServerMiniName := svname;", StringComparison.Ordinal) &&
          click.Contains("if svname <> '' then begin", StringComparison.Ordinal) &&
          Ordered(click, "frmMain.SendSelectServer(svname);", "DServerDlg.Visible := False;",
              "DSSrvClose.Visible := False;", "g_sServerName := svname;"),
        "click selection updates mini name and commits only a non-empty server in source order");
}

static bool Ordered(string text, params string[] anchors)
{
    int position = -1;
    foreach (string anchor in anchors)
    {
        position = text.IndexOf(anchor, position + 1, StringComparison.Ordinal);
        if (position < 0)
            return false;
    }
    return true;
}

static void ValidateKeyboardSelection()
{
    var host = new TestHost(["zero", "one", "two", "three", "four", "five"]);
    var policy = new Wave11_089_SerialWindowsServerSelection(host);
    Check(Wave11_089_SerialWindowsServerSelection.ServerSlotCount == 6 &&
          Wave11_089_SerialWindowsServerSelection.DelphiVirtualKeyReturn == 13,
        "candidate declares Delphi's six slots and Enter key");

    host.Visible = [true, false, true, false, false, true];
    policy.ServerDialogKeyDown(12);
    Check(host.Events.Count == 0, "non-Enter key has no selection side effects");
    policy.ServerDialogKeyDown(13);
    Check(host.Events.SequenceEqual([
        "mini:zero", "mini:two", "mini:five", "send:five", "dialog:False", "close:False", "server:five"
    ]), "Enter visits visible slots in order, keeps the last name, and commits effects in Delphi order");

    host.Events.Clear();
    host.Visible = [false, false, false, false, false, false];
    policy.ServerDialogKeyDown(13);
    Check(host.Events.Count == 0, "no visible server leaves all selection state untouched");

    host.Events.Clear();
    host.Visible = [true, false, true, false, false, false];
    host.Names[2] = string.Empty;
    policy.ServerDialogKeyDown(13);
    Check(host.Events.SequenceEqual(["mini:zero", "mini:"]),
        "an empty last visible entry supersedes earlier names and prevents commit");
}

static void ValidateButtonSelection()
{
    var host = new TestHost(["zero", "one", "two", "three", "four", "five"]);
    var policy = new Wave11_089_SerialWindowsServerSelection(host);
    for (int slot = 0; slot < Wave11_089_SerialWindowsServerSelection.ServerSlotCount; slot++)
    {
        host.Events.Clear();
        policy.ServerButtonClick(slot);
        string name = host.Names[slot];
        Check(host.Events.SequenceEqual([
            $"mini:{name}", $"send:{name}", "dialog:False", "close:False", $"server:{name}"
        ]), $"button slot {slot} selects its source-mapped list entry and commits in Delphi order");
    }

    host.Events.Clear();
    host.Names[4] = string.Empty;
    policy.ServerButtonClick(4);
    Check(host.Events.SequenceEqual(["mini:"]), "empty clicked server updates mini name but does not commit");

    host.Events.Clear();
    policy.ServerButtonClick(-1);
    policy.ServerButtonClick(6);
    Check(host.Events.Count == 0, "sender outside the six Delphi controls has no side effects");
}

sealed class TestHost(string[] names) : ISerialWindowsServerSelectionHost
{
    public string[] Names { get; } = names;
    public bool[] Visible { get; set; } = new bool[Wave11_089_SerialWindowsServerSelection.ServerSlotCount];
    public List<string> Events { get; } = [];

    public bool IsServerButtonVisible(int slot) => Visible[slot];
    public string GetServerName(int listIndex) => Names[listIndex];
    public void SetMiniServerName(string name) => Events.Add($"mini:{name}");
    public void SendSelectServer(string name) => Events.Add($"send:{name}");
    public void SetServerDialogVisible(bool visible) => Events.Add($"dialog:{visible}");
    public void SetServerCloseVisible(bool visible) => Events.Add($"close:{visible}");
    public void SetServerName(string name) => Events.Add($"server:{name}");
}
