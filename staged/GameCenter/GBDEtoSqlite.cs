using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

public enum BdeFieldKind { String, WideString, Integer, Float, Other }

/// <summary>Field metadata and values surfaced by an Access or Paradox data-set adapter.</summary>
public sealed record BdeField(string Name, BdeFieldKind Kind, int Size, string DelphiClassName);

public interface IBdeMigrationDataSet : IDisposable
{
    IReadOnlyList<BdeField> Fields { get; }
    bool Eof { get; }
    string AsString(int fieldIndex);
    int AsInteger(int fieldIndex);
    double AsFloat(int fieldIndex);
    void First();
    void Next();
}

/// <summary>Access source holds the connection and opens the three source tables in order.</summary>
public interface IAccessMigrationSource : IDisposable
{
    IBdeMigrationDataSet OpenTable(string tableName);
}

/// <summary>Paradox source adapts the legacy reusable TParadoxDataSet instance.</summary>
public interface IParadoxMigrationSource : IDisposable
{
    IBdeMigrationDataSet OpenTable(string databaseFile);
}

/// <remarks>Like TASQLite3DB.Statements, the database owns these objects until ClearStatements.</remarks>
public interface IBdeMigrationStatement
{
    string Sql { get; set; }
    void Prepare();
    void Reset();
    void BindText(string value);
    void BindInt(int value);
    void BindInt64(long value);
    void Step();
}

public interface IBdeMigrationDatabase : IDisposable
{
    void Execute(string sql);
    IBdeMigrationStatement AddStatement(string name);
    void ClearStatements();
}

/// <summary>
/// Boundary for Win32 dialogs, filesystem checks, Access/BDE drivers, and SQLite provider.
/// The SQLite adapter must create the database if missing and configure UTF-8, matching the source.
/// </summary>
public interface IBdeToSqliteHost
{
    bool DirectoryExists(string path);
    bool FileExists(string path);
    string? ChooseSourceDirectory(string currentPath, string title);
    string? ChooseDestinationFile(string currentPath, string filter, string title);
    IBdeMigrationDatabase OpenSqlite(string fileName, bool mustExist, string characterEncoding);
    IAccessMigrationSource OpenAccessSource(string fileName);
    IParadoxMigrationSource OpenParadoxSource();
    void ShowMessage(string message);
    void FocusSource();
    void FocusDestination();
}

/// <summary>Result code for the form's original validation-and-exit branches.</summary>
public enum BdeConversionResult { Completed, SourceDirectoryRequired, SourceDirectoryMissing, DestinationRequired }

/// <summary>
/// BDE/Access/Paradox to SQLite conversion logic from GBDEtoSqlite.pas. The old unit's unused
/// field-name mapping tables and re-sort checkbox are retained as UI data only; the active mapping
/// function returned each source field name unchanged.
/// </summary>
public static class BdeToSqliteConverter
{
    private static readonly string[] TablesInSourceOrder = { "StdItems", "Magic", "Monster" };

    // Delphi's global boACC starts false and is only ever set true after HeroDB.MDB is found.
    // Keep its sticky process behavior if the form is run against a second source directory.
    public static bool AccessModeLatched { get; set; }

    public static BdeConversionResult Convert(string sourceDirectory, string destinationFile,
        IBdeToSqliteHost host, Action<bool>? setBusy = null)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(destinationFile);
        ArgumentNullException.ThrowIfNull(host);

        if (sourceDirectory.Length == 0)
        {
            host.ShowMessage("源数据库目录不能为空");
            host.FocusSource();
            return BdeConversionResult.SourceDirectoryRequired;
        }
        if (!host.DirectoryExists(sourceDirectory))
        {
            host.ShowMessage("源数据库目录不存在");
            host.FocusSource();
            return BdeConversionResult.SourceDirectoryMissing;
        }
        if (destinationFile.Length == 0)
        {
            host.ShowMessage("目标数据库不能为空");
            host.FocusDestination();
            return BdeConversionResult.DestinationRequired;
        }

        string accessDatabase = Path.Combine(sourceDirectory, "HeroDB.MDB");
        if (host.FileExists(accessDatabase)) AccessModeLatched = true;

        string fileDirectory = EnsureTrailingDirectorySeparator(sourceDirectory);
        setBusy?.Invoke(true);
        try
        {
            using IBdeMigrationDatabase sqlite = host.OpenSqlite(destinationFile, mustExist: false, characterEncoding: "utf8");
            sqlite.Execute("PRAGMA synchronous = OFF;");

            if (AccessModeLatched)
            {
                using IAccessMigrationSource access = host.OpenAccessSource(accessDatabase);
                foreach (string table in TablesInSourceOrder)
                {
                    using IBdeMigrationDataSet dataSet = access.OpenTable(table);
                    ConvertDataSet(table, dataSet, sqlite);
                }
            }
            else
            {
                using IParadoxMigrationSource paradox = host.OpenParadoxSource();
                foreach (string table in TablesInSourceOrder)
                {
                    string path = Path.Combine(fileDirectory, table + ".DB");
                    using IBdeMigrationDataSet dataSet = paradox.OpenTable(path);
                    ConvertDataSet(table, dataSet, sqlite);
                }
            }
        }
        finally
        {
            setBusy?.Invoke(false);
        }

        return BdeConversionResult.Completed;
    }

    /// <summary>Builds and fills a single table. There is deliberately no transaction.</summary>
    public static void ConvertDataSet(string tableName, IBdeMigrationDataSet dataSet, IBdeMigrationDatabase sqlite)
    {
        ArgumentNullException.ThrowIfNull(tableName);
        ArgumentNullException.ThrowIfNull(dataSet);
        ArgumentNullException.ThrowIfNull(sqlite);

        IReadOnlyList<BdeField> fields = dataSet.Fields;
        if (fields.Count == 0) return;

        var definitions = new List<string>(fields.Count);
        var columns = new List<string>(fields.Count);
        var placeholders = new List<string>(fields.Count);
        foreach (BdeField field in fields)
        {
            // GetFieldNameInGomArray currently returns FieldName unchanged. Its static mappings
            // are not used by the source conversion routine.
            string fieldName = GetFieldNameInGomArray(field.Name, tableName);
            switch (field.Kind)
            {
                case BdeFieldKind.String:
                case BdeFieldKind.WideString:
                    definitions.Add($"\"{fieldName}\" TEXT({field.Size}),");
                    break;
                case BdeFieldKind.Integer:
                case BdeFieldKind.Float:
                    // The Delphi converter stores TFloatField as INTEGER after Round().
                    definitions.Add($"\"{fieldName}\" INTEGER,");
                    break;
                default:
                    throw new InvalidOperationException($"不识别的字段类型({field.DelphiClassName}): {field.Name}");
            }
            columns.Add(fieldName + ",");
            placeholders.Add("?,");
        }

        string createTable = $"CREATE TABLE \"{tableName}\" ( {string.Concat(definitions).TrimEnd(',')});";
        sqlite.Execute($"DROP TABLE IF EXISTS \"{tableName}\";{Environment.NewLine}{createTable}");

        string columnList = string.Concat(columns).TrimEnd(',');
        string valueList = string.Concat(placeholders).TrimEnd(',');
        IBdeMigrationStatement statement = sqlite.AddStatement("insert_record");
        try
        {
            statement.Sql = $"insert into {tableName}({columnList}) values({valueList});";
            statement.Prepare();
            dataSet.First();
            while (!dataSet.Eof)
            {
                statement.Reset();
                for (int i = 0; i < fields.Count; i++)
                {
                    BdeField field = fields[i];
                    switch (field.Kind)
                    {
                        case BdeFieldKind.String:
                        case BdeFieldKind.WideString:
                            statement.BindText(dataSet.AsString(i));
                            break;
                        case BdeFieldKind.Integer:
                            statement.BindInt(dataSet.AsInteger(i));
                            break;
                        case BdeFieldKind.Float:
                            // Delphi Round uses banker's rounding, as does Math.Round's default.
                            statement.BindInt64(checked((long)Math.Round(dataSet.AsFloat(i), MidpointRounding.ToEven)));
                            break;
                    }
                }
                statement.Step();
                dataSet.Next();
            }
        }
        finally
        {
            sqlite.ClearStatements();
        }

    }

    private static string GetFieldNameInGomArray(string fieldName, string tableName) => fieldName;

    private static string EnsureTrailingDirectorySeparator(string path)
    {
        if (path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)) return path;
        return path + Path.DirectorySeparatorChar;
    }
}

/// <summary>WinForms replacement for the original database conversion dialog.</summary>
public sealed class TFrmBDEToSqlite : Form
{
    private readonly IBdeToSqliteHost _host;
    private readonly TextBox _source = new();
    private readonly TextBox _destination = new();
    private readonly Button _sourceBrowse = new();
    private readonly Button _destinationBrowse = new();
    private readonly Button _convert = new();
    private readonly CheckBox _resort = new();

    public TFrmBDEToSqlite(IBdeToSqliteHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "数据库转换";
        ClientSize = new System.Drawing.Size(495, 103);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        AddLabel("源数据库目录：", 9, 16, 82, 20);
        AddLabel("Sqlite保存文件：", 9, 42, 82, 20);
        AddLabel("说明:转换完后设置配置向导读取转完后的Sqlite数据库！！!\r\n转换前请先备份数据！", 8, 66, 318, 30, System.Drawing.Color.Red);

        _source.SetBounds(91, 12, 383, 21);
        _source.Text = @"D:\MirServer\Mud2\DB\";
        _sourceBrowse.Text = "…";
        _sourceBrowse.SetBounds(476, 12, 16, 21);
        _sourceBrowse.Click += (_, _) =>
        {
            string? selected = _host.ChooseSourceDirectory(_source.Text, "请选择BDE数据库目录");
            if (selected is not null) _source.Text = selected;
        };

        _destination.SetBounds(91, 39, 383, 21);
        _destination.Text = @"D:\MirServer\Mud2\DB\GxxM2.db";
        _destinationBrowse.Text = "…";
        _destinationBrowse.SetBounds(476, 39, 16, 21);
        _destinationBrowse.Click += (_, _) =>
        {
            string? selected = _host.ChooseDestinationFile(
                _destination.Text, "Sqlite数据库文件(*.db)|*.db", "保存sqlite数据库文件");
            if (selected is not null) _destination.Text = selected;
        };

        _convert.Text = "转换";
        _convert.SetBounds(410, 68, 75, 25);
        _convert.Click += (_, _) => ConvertClick();
        _resort.Text = "重新排序";
        _resort.SetBounds(341, 72, 65, 17);
        _resort.Enabled = true;

        Controls.AddRange([_source, _sourceBrowse, _destination, _destinationBrowse, _convert, _resort]);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string SourceDirectory { get => _source.Text; set => _source.Text = value; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string DestinationFile { get => _destination.Text; set => _destination.Text = value; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ResortChecked { get => _resort.Checked; set => _resort.Checked = value; }

    public void Open(string fileDirectory)
    {
        string root = EnsureTrailingSeparator(fileDirectory);
        _source.Text = Path.Combine(root, "Mud2", "DB") + Path.DirectorySeparatorChar;
        _destination.Text = Path.Combine(root, "Mud2", "DB", "BmM2.db");
        DialogResult = DialogResult.None;
        ShowDialog();
    }

    private void ConvertClick()
    {
        BdeConversionResult result = BdeToSqliteConverter.Convert(
            _source.Text, _destination.Text, _host,
            busy => { _resort.Enabled = !busy; _convert.Enabled = !busy; });
        if (result == BdeConversionResult.Completed)
        {
            DialogResult = DialogResult.OK;
            _host.ShowMessage("数据库转换完成");
        }
    }

    private void AddLabel(string text, int x, int y, int width, int height, System.Drawing.Color? color = null)
    {
        var label = new Label { Text = text, ForeColor = color ?? System.Drawing.SystemColors.ControlText };
        label.SetBounds(x, y, width, height);
        Controls.Add(label);
    }

    private static string EnsureTrailingSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path : path + Path.DirectorySeparatorChar;
}
