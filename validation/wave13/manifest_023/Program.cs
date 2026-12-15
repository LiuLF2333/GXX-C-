using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
string sourceRoot = Path.GetFullPath(Path.Combine(root, "..", "..", ".."));
string assignPath = Path.Combine(sourceRoot, "CSharpPort", "validation", "wave11", "audit-assignments.json");
using (var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(assignPath)))
{
    var group = document.RootElement.GetProperty("tasks").EnumerateArray().Single(task => task.GetProperty("id").GetString() == "023");
    var files = group.GetProperty("files").EnumerateArray().ToArray();
    string[] expected = ["DBServer\\FDBexpl.pas", "DBServer\\IDSocCli.pas", "DBServer\\MySqlRoleDB.pas", "DBServer\\PlugIn.pas", "DBServer\\Ranking.pas"];
    Check(files.Length == expected.Length, "manifest task 023 has exactly five entries");
    for (int i = 0; i < expected.Length; i++)
    {
        Check(files[i].GetProperty("source").GetString() == expected[i], $"manifest task 023 source order {i}");
        string sourceName = Path.GetFileNameWithoutExtension(expected[i]);
        Check(files[i].GetProperty("stagedCandidates").EnumerateArray().Single().GetString() == $"CSharpPort\\staged\\DBServer\\{sourceName}.cs", $"{sourceName} staged candidate mapping");
        string pasPath = Path.Combine(sourceRoot, "DBServer", sourceName + ".pas");
        string csPath = Path.Combine(sourceRoot, "CSharpPort", "staged", "DBServer", sourceName + ".cs");
        Check(File.Exists(pasPath) && File.Exists(csPath), $"{sourceName} Pascal source and staged C# candidate exist");
        Check(File.ReadAllText(pasPath).Contains("unit " + sourceName + ";", StringComparison.OrdinalIgnoreCase), $"{sourceName} source is the assigned Pascal unit");
    }
}

// Source-derived lifecycle check: Pascal's TPlugInfo.SDesc is never written, and
// MySqlRoleDB's TODO boundary is explicit until packed-record codecs are ported.
string pluginPas = File.ReadAllText(Path.Combine(sourceRoot, "DBServer", "PlugIn.pas"));
string pluginCs = File.ReadAllText(Path.Combine(sourceRoot, "CSharpPort", "staged", "DBServer", "PlugIn.cs"));
Check(pluginPas.Contains("sDesc: string;", StringComparison.Ordinal) && pluginCs.Contains("Description => string.Empty", StringComparison.Ordinal), "plugin unused description field is preserved empty");
Check(pluginPas.Contains("PlugList.Add(PlugInfo)", StringComparison.Ordinal) && pluginCs.Contains("PlugList.Add(new TPlugInfo", StringComparison.Ordinal), "plugin registration appends valid entries in source order");

string mysqlPas = File.ReadAllText(Path.Combine(sourceRoot, "DBServer", "MySqlRoleDB.pas"));
string mysqlCs = File.ReadAllText(Path.Combine(sourceRoot, "CSharpPort", "staged", "DBServer", "MySqlRoleDB.cs"));
foreach (string routine in new[] { "function TMySqlHumanDB.SaveHumanData", "function TMySqlHeroDB.SaveHeroData", "function TMySqlHumanDB.GetHumanUserItem" })
    Check(mysqlPas.Contains(routine, StringComparison.Ordinal), $"source has required full record codec {routine}");
Check(mysqlCs.Contains("full character load/save still needs", StringComparison.Ordinal) && !mysqlCs.Contains("SaveHumanData(", StringComparison.Ordinal) && !mysqlCs.Contains("SaveHeroData(", StringComparison.Ordinal), "C# currently declares adapter scope rather than full record codecs");

var host = new FakeIdHost();
uint tick = 100;
var client = new TFrmIDSoc(host, () => tick, () => new DateTime(2026, 12, 13));
client.OnSocketConnect("203.0.113.2", 5600, 5601);
client.ProcessAddSession("Alice/12/7/ignored/10.0.0.1");
client.ProcessAddSession("alice/12/8/ignored/10.0.0.2");
Check(client.GlobalSessionSnapshot().Count == 2, "duplicate open-session records remain ordered like Pascal TList");
Check(client.CheckSession("ALICE", "ignored", 12), "CheckSession matches account and session id case-insensitively");
Check(client.GetGlobaSessionStatus(12) == false, "session starts not playing");
client.SetGlobaSessionPlay(12);
Check(client.GetGlobaSessionStatus(12), "play-state updates first matching session");
client.CloseSession("Alice", 12);
Check(client.GlobalSessionSnapshot().Count == 1 && client.GlobalSessionSnapshot()[0].IpAddress == "10.0.0.2", "CloseSession removes first account/session duplicate only");
client.SendKeepAlivePacket();
Check(host.Sent.Count == 0, "keepalive interval must be greater than 3000 ms");
tick = 3201;
host.Connected = true;
client.SendKeepAlivePacket();
Check(host.Sent.SequenceEqual(["(1030/GeeM2/99/4)"]), "keepalive packet preserves Delphi identifier and fields");
client.ProcessGetOnlineCount("");
Check(client.CheckServerTimeMin == 3101 && host.Buffer == "3101/3101", "heartbeat latency updates module monitor");
client.Dispose();

var db = new FakeDatabase();
var dbHost = new FakeExplorerHost(db);
using (var explorer = new TFrmFDBExplore(dbHost))
{
    explorer.CkLv7.Checked = false;
    explorer.BtnAutoCleanClick();
    db.Record = new HumDataInfo { Name = "old", CharacterName = "old", CreateDate = new DateTime(2020, 1, 1), Level = 1 };
    explorer.Timer1Timer();
    Check(db.DeletedIndex == 0 && dbHost.DeletedNames.SequenceEqual(["old"]), "auto-clean deletes expired row and informs DBServer");
    Check(dbHost.ReadClock == 3, "clock is sampled three times, including disabled threshold as Delphi does");
}

var rankRows = RankingPresenter.BuildRows(RankingCategory.HeroWizards, [new RoleRankData("Owner", "Companion", 8, 0)]);
Check(rankRows.Single() == new RankingRow("0", "Companion", "Owner", "8"), "hero ranking row preserves hero/owner columns and index");

var connection = new ProbeConnection();
using (var database = new MySqlRoleDatabase(new MySqlRoleDatabaseOptions("host", "user", "pass", "db", 3306), _ => connection))
{
    using DbCommand command = database.CreateCommand("select '?' as literal, ? as value -- ? comment", "ok");
    Check(command.CommandText == "select '?' as literal, @p0 as value -- ? comment" && command.Parameters.Count == 1, "SQL placeholder rewriting skips quoted text and comments");
    Check(database.Humans.Erase("acct", "hero") && connection.CommitCount == 1, "human erase executes as one committed transaction");
}

Console.WriteLine("Wave13/manifest_023 source and behavior checks passed.");

sealed class FakeIdHost : IIdServerClientHost
{
    public string IdServerAddress => "id.example";
    public int IdServerPort => 5600;
    public string ServerName => "GeeM2";
    public int GetSelectCharCount() => 4;
    public bool IsIdServerConnected => Connected;
    public bool Connected { get; set; }
    public bool IsIdServerActive { get; private set; }
    public string? Buffer { get; private set; }
    public List<string> Sent { get; } = [];
    public void SetIdServerEndpoint(string address, int port) { }
    public void SetIdServerActive(bool active) => IsIdServerActive = active;
    public void SendIdServerText(string text) => Sent.Add(text);
    public void CloseIdServerSocket() { }
    public void SetReconnectTimerEnabled(bool enabled) { }
    public void SetKeepAliveTimerEnabled(bool enabled) { }
    public object AddModule(IdServerModuleInfo moduleInfo) => moduleInfo;
    public void UpdateModuleBuffer(object moduleInfo, string buffer) => Buffer = buffer;
    public void RemoveModule(object module) { }
}

sealed class FakeDatabase : IHumDataExplorerDatabase
{
    public HumDataInfo Record { get; set; } = new();
    public int DeletedIndex { get; private set; } = -1;
    public int Count => DeletedIndex >= 0 ? 0 : 1;
    public bool Open() => true;
    public bool OpenEx() => true;
    public void Close() { }
    public IReadOnlyList<(string Name, int RecordIndex)> Find(string characterName) => [];
    public int Get(int index, out HumDataInfo record) { record = Record; return index; }
    public void Delete(int index) => DeletedIndex = index;
    public void Update(int index, HumDataInfo record) => Record = record;
    public void Rebuild() { }
}

sealed class FakeExplorerHost(FakeDatabase database) : IFDBexplHost
{
    private readonly DateTime[] samples = [new(2025, 1, 1), new(2025, 1, 2), new(2025, 1, 3)];
    public IHumDataExplorerDatabase HumDataDB => database;
    public int TimerInterval => 2500;
    public bool AutoClearEnabled { get; set; }
    public IReadOnlyList<HumAutoCleanLimit> AutoCleanLimits { get; } = [new(true, 1, 0, 1), new(true, 7, 0, 1), new(true, 14, 0, 4)];
    public List<string> DeletedNames { get; } = [];
    public int ReadClock { get; private set; }
    public bool IsClearMakeIndex(int makeIndex) => false;
    public bool Confirm(string message) => true;
    public void ShowInformation(string message) { }
    public string? RequestNewCharacterName() => null;
    public HumCopyRequest? RequestCopyRecord() => null;
    public void DeleteOnlineCharacter(string characterName) => DeletedNames.Add(characterName);
    public bool NewCharacterData(string name, int a, int b, int c, bool flag) => true;
    public bool CopyHumanData(string sourceName, string destinationName, string userId) => true;
    public List<string> ReadClearItemLog() => [];
    public void SaveClearItemLog(IReadOnlyList<string> newestFirstLines) { }
    public DateTime Now => samples[ReadClock++];
}

sealed class ProbeConnection : DbConnection
{
    private System.Data.ConnectionState _state = System.Data.ConnectionState.Open;
    public int CommitCount { get; private set; }
    public void MarkCommitted() => CommitCount++;
    [AllowNull] public override string ConnectionString { get; set; } = "";
    public override string Database => "test";
    public override string DataSource => "probe";
    public override string ServerVersion => "1";
    public override System.Data.ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = System.Data.ConnectionState.Closed;
    public override void Open() => _state = System.Data.ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(System.Data.IsolationLevel isolationLevel) => new ProbeTransaction(this, isolationLevel);
    protected override DbCommand CreateDbCommand() => new ProbeCommand(this);
    protected override void Dispose(bool disposing) { _state = System.Data.ConnectionState.Closed; base.Dispose(disposing); }
}

sealed class ProbeTransaction(ProbeConnection connection, System.Data.IsolationLevel isolationLevel) : DbTransaction
{
    public override System.Data.IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;
    public override void Commit() => connection.MarkCommitted();
    public override void Rollback() { }
}

sealed class ProbeCommand(ProbeConnection connection) : DbCommand
{
    private readonly ProbeParameters parameters = new();
    [AllowNull] public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override System.Data.CommandType CommandType { get; set; } = System.Data.CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override System.Data.UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull] protected override DbConnection DbConnection { get => connection; set { } }
    protected override DbParameterCollection DbParameterCollection => parameters;
    protected override DbTransaction? DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => 1;
    public override object? ExecuteScalar() => 42;
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new ProbeParameter();
    protected override DbDataReader ExecuteDbDataReader(System.Data.CommandBehavior behavior) => new ProbeReader();
}

sealed class ProbeParameters : System.Data.Common.DbParameterCollection
{
    private readonly List<DbParameter> items = [];
    public override int Count => items.Count;
    public override object SyncRoot => ((System.Collections.ICollection)items).SyncRoot;
    public override int Add(object value) { items.Add((DbParameter)value); return items.Count - 1; }
    public override void AddRange(Array values) { foreach (object value in values) Add(value); }
    public override void Clear() => items.Clear();
    public override bool Contains(object value) => items.Contains((DbParameter)value);
    public override bool Contains(string value) => items.Any(p => p.ParameterName == value);
    public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)items).CopyTo(array, index);
    public override System.Collections.IEnumerator GetEnumerator() => items.GetEnumerator();
    protected override DbParameter GetParameter(int index) => items[index];
    protected override DbParameter GetParameter(string parameterName) => items.Single(p => p.ParameterName == parameterName);
    public override int IndexOf(object value) => items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => items.FindIndex(p => p.ParameterName == parameterName);
    public override void Insert(int index, object value) => items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override void SetParameter(int index, DbParameter value) => items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value) { int index = IndexOf(parameterName); if (index < 0) items.Add(value); else items[index] = value; }
}

sealed class ProbeParameter : DbParameter
{
    public override System.Data.DbType DbType { get; set; }
    public override System.Data.ParameterDirection Direction { get; set; } = System.Data.ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull] public override string ParameterName { get; set; } = "";
    [AllowNull] public override string SourceColumn { get; set; } = "";
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class ProbeReader : System.Data.Common.DbDataReader
{
    public override int Depth => 0;
    public override int FieldCount => 0;
    public override bool HasRows => false;
    public override bool IsClosed => false;
    public override int RecordsAffected => 0;
    public override object this[int ordinal] => throw new IndexOutOfRangeException();
    public override object this[string name] => throw new IndexOutOfRangeException();
    public override bool GetBoolean(int ordinal) => throw new IndexOutOfRangeException();
    public override byte GetByte(int ordinal) => throw new IndexOutOfRangeException();
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => 0;
    public override char GetChar(int ordinal) => throw new IndexOutOfRangeException();
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => 0;
    public override string GetDataTypeName(int ordinal) => "";
    public override DateTime GetDateTime(int ordinal) => throw new IndexOutOfRangeException();
    public override decimal GetDecimal(int ordinal) => throw new IndexOutOfRangeException();
    public override double GetDouble(int ordinal) => throw new IndexOutOfRangeException();
    public override Type GetFieldType(int ordinal) => typeof(object);
    public override float GetFloat(int ordinal) => throw new IndexOutOfRangeException();
    public override Guid GetGuid(int ordinal) => throw new IndexOutOfRangeException();
    public override short GetInt16(int ordinal) => throw new IndexOutOfRangeException();
    public override int GetInt32(int ordinal) => throw new IndexOutOfRangeException();
    public override long GetInt64(int ordinal) => throw new IndexOutOfRangeException();
    public override string GetName(int ordinal) => "";
    public override int GetOrdinal(string name) => -1;
    public override string GetString(int ordinal) => throw new IndexOutOfRangeException();
    public override object GetValue(int ordinal) => throw new IndexOutOfRangeException();
    public override int GetValues(object[] values) => 0;
    public override bool IsDBNull(int ordinal) => true;
    public override bool NextResult() => false;
    public override bool Read() => false;
    public override System.Collections.IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();
}
