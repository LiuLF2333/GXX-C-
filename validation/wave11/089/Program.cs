using GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static string Procedure(string source, string signature)
{
    int start = source.IndexOf(signature, StringComparison.Ordinal);
    Check(start >= 0, $"Delphi source contains {signature}");
    int end = source.IndexOf("\nend;", start, StringComparison.OrdinalIgnoreCase);
    Check(end >= 0, $"Delphi procedure {signature} has an end marker");
    return source[start..(end + "\nend;".Length)];
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SerialWindowsDlg.pas"));
string keyDown = Procedure(delphi, "procedure TSerialWindows.DServerDlgKeyDown(");
string click = Procedure(delphi, "procedure TSerialWindows.DSServer1Click(");

Check(keyDown.Contains("if Key = 13 then begin", StringComparison.Ordinal),
    "Delphi handles the server-dialog Enter key only");
for (int slot = 1; slot <= 6; slot++)
{
    string control = $"DSServer{slot}";
    Check(keyDown.Contains($"if {control}.Visible then begin", StringComparison.Ordinal),
        $"Delphi Enter handler scans {control} visibility");
    int visibleAt = keyDown.IndexOf($"if {control}.Visible then begin", StringComparison.Ordinal);
    int keyLookupAt = keyDown.IndexOf($"svname := g_ServerList.Strings[{slot - 1}];", StringComparison.Ordinal);
    int keyMiniAt = keyLookupAt >= 0
        ? keyDown.IndexOf("g_sServerMiniName := svname;", keyLookupAt, StringComparison.Ordinal)
        : -1;
    Check(visibleAt >= 0 && keyLookupAt > visibleAt && keyMiniAt > keyLookupAt,
        $"Delphi Enter handler maps {control} to server-list slot {slot - 1}");
    int senderAt = click.IndexOf($"if Sender = {control} then begin", StringComparison.Ordinal);
    int clickLookupAt = senderAt >= 0
        ? click.IndexOf($"svname := g_ServerList.Strings[{slot - 1}];", senderAt, StringComparison.Ordinal)
        : -1;
    int clickMiniAt = clickLookupAt >= 0
        ? click.IndexOf("g_sServerMiniName := svname;", clickLookupAt, StringComparison.Ordinal)
        : -1;
    Check(senderAt >= 0 && clickLookupAt > senderAt && clickMiniAt > clickLookupAt,
        $"Delphi click handler maps {control} to server-list slot {slot - 1}");
}
Check(keyDown.IndexOf("if DSServer1.Visible", StringComparison.Ordinal) <
      keyDown.IndexOf("if DSServer6.Visible", StringComparison.Ordinal),
    "Delphi Enter scan proceeds in ascending slot order, leaving the last visible slot selected");
Check(keyDown.Contains("if svname <> '' then begin", StringComparison.Ordinal) &&
      click.Contains("if svname <> '' then begin", StringComparison.Ordinal),
    "both Delphi paths commit only a non-empty final server name");
foreach (string source in new[] { keyDown, click })
{
    int send = source.IndexOf("frmMain.SendSelectServer(svname);", StringComparison.Ordinal);
    int hideDialog = source.IndexOf("DServerDlg.Visible := False;", StringComparison.Ordinal);
    int hideClose = source.IndexOf("DSSrvClose.Visible := False;", StringComparison.Ordinal);
    int setServer = source.IndexOf("g_sServerName := svname;", StringComparison.Ordinal);
    Check(send >= 0 && send < hideDialog && hideDialog < hideClose && hideClose < setServer,
        "Delphi selection sends first, hides both controls in order, then updates server name");
    Check(source.Contains("g_sServerMiniName := svname;", StringComparison.Ordinal),
        "Delphi records the mini-server name before completing a valid selection");
}

var host = new TestHost(["zero", "one", "two", "three", "four", "five"]);
var selection = new Wave11_089_SerialWindowsServerSelection(host);
Check(Wave11_089_SerialWindowsServerSelection.ServerSlotCount == 6 &&
      Wave11_089_SerialWindowsServerSelection.DelphiVirtualKeyReturn == 13,
    "policy exposes the source's six controls and Enter virtual key");

host.Visible[0] = true;
host.Visible[2] = true;
host.Visible[5] = true;
selection.ServerDialogKeyDown(12);
Check(host.Events.Count == 0, "non-Enter keys have no side effects");
selection.ServerDialogKeyDown(13);
Check(host.Events.SequenceEqual([
    "mini:zero", "mini:two", "mini:five", "send:five", "dialog:False", "close:False", "server:five"
]), "Enter scans all visible slots, last visible wins, and commits effects in Delphi order");

host.Events.Clear();
host.Visible = [true, false, true, false, false, false];
selection.ServerDialogKeyDown(13);
Check(host.Events.SequenceEqual([
    "mini:zero", "mini:two", "send:two", "dialog:False", "close:False", "server:two"
]), "keyboard selection uses visible controls rather than assuming the first server");

host.Events.Clear();
host.Visible = [false, false, false, false, false, false];
selection.ServerDialogKeyDown(13);
Check(host.Events.Count == 0, "no visible controls do not alter selection or send a server");

for (int slot = 0; slot < Wave11_089_SerialWindowsServerSelection.ServerSlotCount; slot++)
{
    host.Events.Clear();
    selection.ServerButtonClick(slot);
    string expectedName = host.Names[slot];
    Check(host.Events.SequenceEqual([
        $"mini:{expectedName}", $"send:{expectedName}", "dialog:False", "close:False", $"server:{expectedName}"
    ]), $"button slot {slot} selects the matching Delphi list entry and commits effects in order");
}

host.Events.Clear();
host.Names[2] = string.Empty;
selection.ServerButtonClick(2);
Check(host.Events.SequenceEqual(["mini:"]), "empty server name updates the mini name but does not commit selection");

host.Events.Clear();
host.Visible = [true, false, true, false, false, false];
host.Names[2] = string.Empty;
selection.ServerDialogKeyDown(13);
Check(host.Events.SequenceEqual(["mini:zero", "mini:"]),
    "an empty last-visible entry supersedes an earlier non-empty slot without sending");

host.Events.Clear();
selection.ServerButtonClick(-1);
selection.ServerButtonClick(6);
Check(host.Events.Count == 0, "non-control senders match no Delphi click branch");

Console.WriteLine("Wave11/089 SerialWindows server-selection checks passed.");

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
