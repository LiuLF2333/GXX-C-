using System.Buffers.Binary;
using System.Data.Common;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}; expected {expected}, got {actual}");
}

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException("FAILED: " + message + "; byte sequences differ");
}

static void CheckClientDatCrypto()
{
    byte[] input = Enumerable.Range(0, 64).Select(i => unchecked((byte)(i * 37 + 11))).ToArray();
    var vectors = new (int Length, string Ciphertext)[]
    {
        (0, ""),
        (1, "CF"),
        (7, "CF1360C329BA62"),
        (8, "CF1360C329BA6270"),
        (19, "CF1360C329BA6270BCD7F22D48639EB9D40F2A"),
        (20, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45"),
        (21, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45D6"),
        (39, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45D61FD6650C781E75ABEB93ABE3B36BA3EB6BA3"),
        (40, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45D1E752F51F200409ABEB93ABE3B36BA3EB6BA3EB"),
        (41, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45D1E752F51F200409ABEB93ABE3B36BA3EB6BA3EB11"),
        (64, "867A4C1A20E7AD82BCD7F22D48639EB9D40F2A45D1E752F51F200409ABEB93ABE3B36BA3EB6BA3EB80721F8AA2AE1A4A50CBD6C16C07B25DC823CE796CE1EC5E")
    };

    foreach ((int length, string ciphertext) in vectors)
    {
        byte[] plaintext = input.AsSpan(0, length).ToArray();
        byte[] encrypted = DesUtils.EncryptDesNew(plaintext, "3230393649");
        Equal(ciphertext, Convert.ToHexString(encrypted), $"Delphi EncryptDes_New vector at {length} bytes");
        Bytes(plaintext, DesUtils.DecryptDesNew(encrypted, "3230393649"), $"DecryptDes_New vector at {length} bytes");
    }

    byte[] rawClientKey = [0, 1, 2, 127, 128, 255];
    Equal("R`YTT`XoNCX", GxxCrypto.EncryptClientKey(rawClientKey), "Delphi client-key ciphertext and 6-bit framing");
    Bytes(rawClientKey, GxxCrypto.DecryptClientKeyBytes("R`YTT`XoNCX"), "Delphi client-key decrypt vector");
    Equal("Uq]aNpULXC\\", GxxCrypto.EncryptLegacyStringWithKey(rawClientKey, "-1064573647"), "legacy string ciphertext and 6-bit framing");
    Equal("6B645442366E6A356732453D", GxxCrypto.EncryptListLine("abc|pass"), "encrypted list-line vector");
    Equal("ABCD", GxxCrypto.ClientKeyText(0x03020100), "client key byte ordering and alphabet");
    Equal(3333, GxxCrypto.LoginClientParamSize, "packed TLoginClientParam Delphi Win32 record size");
    CultureInfo oldCulture = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    Equal(22469, GxxClientData.ConfigRecordSize, "packed TConfigClientData Delphi Win32 record size");
    try
    {
        if (OperatingSystem.IsWindows())
        {
            Encoding ansi = (Encoding)typeof(GxxClientData).GetField("Ansi", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            Equal(checked((int)NativeGetACP()), ansi.CodePage, "Client.dat text uses the Windows system ACP");
        }
    }
    finally { CultureInfo.CurrentCulture = oldCulture; }

    string directory = Path.Combine(Path.GetTempPath(), "manifest029-clientdat-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        string iniFile = Path.Combine(directory, "Client.ini");
        File.WriteAllText(iniFile, "[Setup]\r\nUpdateThreadCount=70000\r\nUpdateQueueCount=-1\r\n", Encoding.ASCII);
        byte[] clientData = GxxClientData.CreateClientDataFile(Path.Combine(directory, "Client.dat"), iniFile);
        byte[] clearConfig = UnitDes.DecryptDes(
            clientData.AsSpan(clientData.Length - GxxClientData.ConfigRecordSize), Encoding.ASCII.GetBytes("3230393649"));
        // Delphi Win32 dcc32 reports the packed field offsets as 4052/4054.
        Equal((ushort)4464, BinaryPrimitives.ReadUInt16LittleEndian(clearConfig.AsSpan(4052)),
            "unchecked Delphi Integer-to-Word assignment wraps UpdateThreadCount");
        Equal(ushort.MaxValue, BinaryPrimitives.ReadUInt16LittleEndian(clearConfig.AsSpan(4054)),
            "unchecked Delphi Integer-to-Word assignment wraps negative UpdateQueueCount");

        File.WriteAllText(iniFile, "[Setup]\r\nUpdateThreadCount=0x10\r\nUpdateQueueCount=0x10\r\n", Encoding.ASCII);
        clientData = GxxClientData.CreateClientDataFile(Path.Combine(directory, "Client-invalid-hex.dat"), iniFile);
        clearConfig = UnitDes.DecryptDes(
            clientData.AsSpan(clientData.Length - GxxClientData.ConfigRecordSize), Encoding.ASCII.GetBytes("3230393649"));
        Equal((ushort)6, BinaryPrimitives.ReadUInt16LittleEndian(clearConfig.AsSpan(4052)),
            "TIniFile.ReadInteger falls back for the non-Delphi 0x integer prefix");
        Equal((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(clearConfig.AsSpan(4054)),
            "invalid hexadecimal syntax retains each ReadInteger default");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }

    byte[] crcInput = Enumerable.Range(0, 64).Select(i => unchecked((byte)(i * 37 + 11))).ToArray();
    Equal(0x6DCE328Bu, GxxClientData.ClientDataCrc(crcInput), "ClientDataCRC Delphi custom seed vector");
    Equal(0u, GxxClientData.ClientDataCrc([]), "ClientDataCRC empty buffer");
}

[DllImport("kernel32.dll", EntryPoint = "GetACP")]
static extern uint NativeGetACP();

static void CheckParadoxReader()
{
    string path = Path.Combine(Path.GetTempPath(), "manifest029-pdx-" + Guid.NewGuid().ToString("N") + ".db");
    try
    {
        byte[] file = new byte[8192 + 6 + 8 * 2];
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2), 8192);
        file[4] = 2;
        file[5] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(6), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(10), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(14), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(16), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(33), 2);
        file[57] = 4;
        file[0x58] = ParadoxDataSet.Alpha;
        file[0x59] = 4;
        file[0x5A] = ParadoxDataSet.Long;
        file[0x5B] = 4;
        int namesAt = 0x58 + 4 + 4 + 8 + 79;
        "Name"u8.CopyTo(file.AsSpan(namesAt));
        file[namesAt + 4] = 0;
        "Num"u8.CopyTo(file.AsSpan(namesAt + 5));
        file[namesAt + 8] = 0;
        int sortAt = namesAt + 9 + 2 * 2;
        file[sortAt] = 0;
        int blockAt = 8192;
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt + 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt + 4), 8);
        "AB  "u8.CopyTo(file.AsSpan(blockAt + 6));
        file[blockAt + 10] = 0x80;
        file[blockAt + 13] = 123;
        "CD  "u8.CopyTo(file.AsSpan(blockAt + 14));
        file[blockAt + 18] = 0x80;
        file[blockAt + 21] = 200;
        File.WriteAllBytes(path, file);

        using var table = ParadoxDataSet.Open(path);
        Equal(2, table.RecordCount, "Paradox record count");
        Equal(2, table.Fields.Count, "Paradox field count");
        Equal("AB  ", table.ReadRecord(1)["Name"], "Paradox first alpha field");
        Equal(123, Convert.ToInt32(table.ReadRecord(1)["Num"]), "Paradox first integer field");
        Equal("CD  ", table.ReadRecord(2)["Name"], "Paradox second alpha field");
        Equal(200, Convert.ToInt32(table.ReadRecord(2)["Num"]), "Paradox second integer field");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

static void CheckSqliteMigration()
{
    string directory = Path.Combine(Path.GetTempPath(), "manifest029-sqlite-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var runtime = new SqliteRuntime();
        string missing = Path.Combine(directory, "missing.db");
        Check(!USqliteDB.ProcessSqliteDB(missing, runtime), "missing SQLite file returns false");
        Equal("Sqlite数据库: " + missing + " 不存在", runtime.Messages.Single(), "missing SQLite file message");

        string partial = Path.Combine(directory, "partial.db");
        CreateDatabase(partial, "CREATE TABLE StdItems(Id INTEGER, element21 INTEGER); CREATE TABLE Monster(Id INTEGER);");
        runtime.Messages.Clear();
        Check(!USqliteDB.ProcessSqliteDB(partial, runtime), "missing Magic table returns false");
        Equal("数据库中的表: Magic 不存在", runtime.Messages.Single(), "missing Magic message");
        string[] itemColumns = ReadColumns(partial, "StdItems");
        Check(itemColumns.Contains("element21", StringComparer.OrdinalIgnoreCase), "existing Element21 casing is preserved");
        Check(itemColumns.Contains("Element22") && itemColumns.Contains("Element23") && itemColumns.Contains("Element24"), "StdItems adds the three missing element columns");
        string[] monsterColumns = ReadColumns(partial, "Monster");
        Check(monsterColumns.Contains("ExploreItem") && monsterColumns.Contains("DisableSimpleActor"), "Monster schema migration precedes Magic table validation");

        string complete = Path.Combine(directory, "complete.db");
        CreateDatabase(complete, "CREATE TABLE StdItems(Id INTEGER); CREATE TABLE Monster(Id INTEGER); CREATE TABLE Magic(Id INTEGER);");
        runtime.Messages.Clear();
        Check(USqliteDB.ProcessSqliteDB(complete, runtime), "complete SQLite schema succeeds");
        Equal(0, runtime.Messages.Count, "complete schema does not show an error");
        Check(USqliteDB.ProcessSqliteDB(complete, runtime), "SQLite migration is idempotent");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void CreateDatabase(string path, string sql)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false
    }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static string[] ReadColumns(string path, string table)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = $"SELECT * FROM {table} LIMIT 0";
    using var reader = command.ExecuteReader();
    return Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
}

CheckClientDatCrypto();
CheckParadoxReader();
CheckSqliteMigration();
Console.WriteLine("Wave13/manifest_029 Delphi vector and runtime checks passed.");

sealed class SqliteRuntime : ISqliteDbRuntime
{
    public List<string> Messages { get; } = [];
    public bool FileExists(string fileName) => File.Exists(fileName);
    public DbConnection OpenExistingDatabase(string fileName)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = fileName,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }
    public void ShowMessage(string message) => Messages.Add(message);
}
