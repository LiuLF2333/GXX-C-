using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;
using ClientWinSock2 = GameOfGeeM2.CSharp.ClientHge.WinSock2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ApplicationConfiguration.Initialize();

// The Pascal WinSock2 files identify themselves as the JEDI/Alex Konshin API
// translation. Check the managed subset declared by each candidate, without
// treating the 1,600-line third-party header as a first-party parity target.
Check(ClientWinSock2.WINSOCK_VERSION == 0x0202 && ClientWinSock2.FD_SETSIZE == 64,
    "Client-HGE WinSock2 keeps the legacy version and fd_set size");
var fdSet = ClientWinSock2.LegacyFdSet32.Create();
ClientWinSock2.FD_SET(17, ref fdSet);
ClientWinSock2.FD_SET(17, ref fdSet);
Check(fdSet.Count == 2 && ClientWinSock2.FD_ISSET(17, in fdSet),
    "Client-HGE FD_SET preserves duplicate entries");
ClientWinSock2.FD_CLR(17, ref fdSet);
Check(fdSet.Count == 1 && ClientWinSock2.FD_ISSET(17, in fdSet),
    "Client-HGE FD_CLR removes only the first matching entry");
Check(GameOfGeeM2.CSharp.LoginGate.WinSock2.ntohs(
        GameOfGeeM2.CSharp.LoginGate.WinSock2.htons(0x1234)) == 0x1234,
    "LoginGate byte-order wrappers round-trip a 16-bit value");
Check(GameOfGeeM2.CSharp.SelGate.WinSock2.NetworkToHostOrder(
        GameOfGeeM2.CSharp.SelGate.WinSock2.HostToNetworkOrder(0x12345678u)) == 0x12345678u,
    "SelGate byte-order wrappers round-trip a 32-bit value");

string tempRoot = Path.Combine(Path.GetTempPath(), "GxxWave13_022_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
string oldGateIdFile = DBShare.g_sGateIDConfFileName;
string oldIpFile = DBShare.g_sServerIPConfFileNmae;
string oldDenyNameFile = DBShare.g_sGateConfFileName;
string[] oldGateIds = DBShare.g_GateIDList.Select(x => x.IP + "\0" + x.Id).ToArray();
string[] oldIps = DBShare.g_ServerIPList.ToArray();
string[] oldDeniedNames = DBShare.g_DenyChrNameList.ToArray();

try
{
    Check(DBShare.GetCodeMsgSize(2.25) == 3 && DBShare.GetCodeMsgSize(-2.0) == -2
        && DBShare.GetCodeMsgSize(-2.25) == -1 && DBShare.GetCodeMsgSize(-0.25) == 1,
        "DBShare GetCodeMsgSize follows Delphi Int/Trunc behavior for positive and negative fractions");
    Check(DBShare.MyDate2Date(20260409) == new DateTime(2026, 4, 9),
        "DBShare decodes valid YYYYMMDD dates");
    DateTime delphiZero = DateTime.FromOADate(0);
    Check(DBShare.MyDate2Date(10000000) == delphiZero && DBShare.MyDate2Date(20260230) == delphiZero,
        "DBShare preserves Delphi TDateTime zero for sentinel and invalid dates");

    string gateIds = Path.Combine(tempRoot, "gate-ids.txt");
    File.WriteAllLines(gateIds,
    [
        "; comment",
        "16 127.0.0.1",
        "$10 127.0.0.2",
        "x20 127.0.0.3",
        "-1 127.0.0.4",
        "bad 127.0.0.5"
    ]);
    DBShare.g_sGateIDConfFileName = gateIds;
    DBShare.LoadGateID();
    Check(DBShare.GetGateID("127.0.0.1") == 16 && DBShare.GetGateID("127.0.0.2") == 16
        && DBShare.GetGateID("127.0.0.3") == 32 && DBShare.GetGateID("127.0.0.4") == 0,
        "DBShare LoadGateID accepts Delphi decimal and hexadecimal StrToIntDef forms and skips negative IDs");

    string ipFile = Path.Combine(tempRoot, "missing-ip-table.txt");
    DBShare.g_sServerIPConfFileNmae = ipFile;
    DBShare.g_ServerIPList.Clear();
    DBShare.g_ServerIPList.Add("existing-entry");
    DBShare.LoadIPTable();
    Check(DBShare.g_ServerIPList.SequenceEqual(["existing-entry", "127.0.0.1"]),
        "DBShare LoadIPTable appends loopback when the table is absent");
    File.Delete(ipFile);
    DBShare.LoadIPTable();
    Check(DBShare.g_ServerIPList.Count == 3 && DBShare.g_ServerIPList[2] == "127.0.0.1",
        "a second missing-table load retains entries and appends loopback again, matching the source branch");

    string namesFile = Path.Combine(tempRoot, "denied-names.txt");
    File.WriteAllLines(namesFile, ["\0\t ", "ValidName"]);
    Check(DBShare.LoadChrNameList(namesFile) && DBShare.g_DenyChrNameList.SequenceEqual(["ValidName"]),
        "LoadChrNameList drops lines that Delphi Trim reduces to empty");

    using var addrEdit = new TFrmEditAddr(new TestAddrEditHost(Path.Combine(tempRoot, "routes.txt")));
    addrEdit.LoadRows(["; comment", "", " 127.0.0.1\t192.0.2.1\t7000 "]);
    Check(Convert.ToString(addrEdit.AddrGrid.Rows[1].Cells[0].Value) == "127.0.0.1"
        && Convert.ToString(addrEdit.AddrGrid.Rows[1].Cells[1].Value) == "192.0.2.1"
        && Convert.ToString(addrEdit.AddrGrid.Rows[1].Cells[2].Value) == "7000",
        "AddrEdit loads whitespace-separated select and game gate fields");
    addrEdit.AddrGrid.Rows[1].Cells[0].Value = "\u00a0select\u00a0";
    addrEdit.AddrGrid.Rows[1].Cells[1].Value = "\u00a0game\u00a0";
    string savedRoute = addrEdit.BuildSaveLines()[0];
    Check(savedRoute.StartsWith("\u00a0select\u00a0 \u00a0game\u00a0 7000 ", StringComparison.Ordinal),
        "AddrEdit serialization uses Delphi Trim and retains non-breaking spaces");
    Check(TFrmEditAddr.ParseRouteLine("\u00a0select\u00a0 game 80").SelectGateAddress == "\u00a0select\u00a0",
        "AddrEdit parser retains non-breaking spaces in a field");

    using var createId = new CreateIdDialog();
    Button cancelButton = createId.Controls.OfType<Button>().Single(x => x.DialogResult == DialogResult.Cancel);
    Check(cancelButton.DialogResult == DialogResult.Cancel && !createId.PasswordTextBox.UseSystemPasswordChar,
        "CreateId preserves the Cancel modal result and unmasked TEdit password field");

    var createChrHost = new FakeCreateChrHost();
    using var createChr = new TFrmCreateChr(createChrHost);
    createChrHost.Modal = form =>
    {
        var dialog = (TFrmCreateChr)form;
        dialog.EdUserId.Text = " account ";
        dialog.EdChrName.Text = " hero ";
        dialog.EditSelectID.Text = "$2A";
        return DialogResult.OK;
    };
    Check(createChr.IncputChrInfo() && createChr.sUserId == "account"
        && createChr.sChrName == "hero" && createChr.nSelectID == 42 && createChrHost.ErrorCount == 0,
        "CreateChr modal input is trimmed and accepts Delphi dollar-hex selection IDs");
}
finally
{
    DBShare.g_sGateIDConfFileName = oldGateIdFile;
    DBShare.g_sServerIPConfFileNmae = oldIpFile;
    DBShare.g_sGateConfFileName = oldDenyNameFile;
    DBShare.g_GateIDList.Clear();
    foreach (string entry in oldGateIds)
    {
        int separator = entry.LastIndexOf('\0');
        DBShare.g_GateIDList.Add((entry[..separator], int.Parse(entry[(separator + 1)..], System.Globalization.CultureInfo.InvariantCulture)));
    }
    DBShare.g_ServerIPList.Clear();
    DBShare.g_ServerIPList.AddRange(oldIps);
    DBShare.g_DenyChrNameList.Clear();
    DBShare.g_DenyChrNameList.AddRange(oldDeniedNames);
    Directory.Delete(tempRoot, recursive: true);
}

Console.WriteLine("Wave13 manifest 022 strict Release checks passed.");

sealed class TestAddrEditHost(string path) : IAddrEditHost
{
    public string GateConfigFileName { get; } = path;
    public Encoding LegacyEncoding { get; } = Encoding.UTF8;
    public void ShowError(string message) => throw new InvalidOperationException(message);
}

sealed class FakeCreateChrHost : ICreateChrHost
{
    public Func<Form, DialogResult> Modal { get; set; } = _ => DialogResult.Cancel;
    public int ErrorCount { get; private set; }
    public DialogResult ShowModal(Form form) => Modal(form);
    public void ShowInvalidSelectionId(IWin32Window? owner, string message, string caption) => ErrorCount++;
}
