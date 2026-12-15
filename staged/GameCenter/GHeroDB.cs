using System.Globalization;
using System.Data.Common;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Session/alias metadata boundary for the legacy BDE TSession calls. Hosts can
/// implement this with an ADO.NET schema provider or their existing alias layer.
/// </summary>
public interface IHeroDbSession : IDisposable
{
    void Close();
    void InitializeComApartment();
    void UninitializeComApartment();
    IReadOnlyList<string> GetAliasNames();
    IReadOnlyList<string> GetTableNames(string aliasName, string pattern, bool includeSystemTables, bool includeViews);
    IReadOnlyList<string> GetFieldNames(string aliasName, string tableName);
    void DeleteAlias(string name);
    void AddStandardAlias(string name, string path, string driverName);
    void SaveConfigFile();
}

/// <summary>Adapter over the BDE-style SQL query execution used to alter Paradox tables.</summary>
public interface IHeroDbQuery : IDisposable
{
    void Execute(string sql);
}

/// <summary>Creates an alias-bound query corresponding to Delphi's TQuery.</summary>
public interface IHeroDbQueryFactory
{
    IHeroDbQuery Create(string aliasName);
}

/// <summary>
/// ADO.NET query adapter. The host resolves the legacy database alias to an
/// ADO.NET connection; each TQuery equivalent owns that connection and issues
/// source SQL as a non-query command. SQL is intentionally passed through
/// unchanged to preserve the original BDE dialect and alias semantics.
/// </summary>
public sealed class AdoHeroDbQueryFactory : IHeroDbQueryFactory
{
    private readonly Func<string, DbConnection> _factory;
    public AdoHeroDbQueryFactory(Func<string, DbConnection> factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    public IHeroDbQuery Create(string aliasName)
    {
        var connection = _factory(aliasName) ?? throw new InvalidOperationException("The alias resolver returned no database connection.");
        try
        {
            if (connection.State != System.Data.ConnectionState.Open) connection.Open();
            return new AdoHeroDbQuery(connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private sealed class AdoHeroDbQuery(DbConnection connection) : IHeroDbQuery
    {
        private DbConnection? _connection = connection;

        public void Execute(string sql)
        {
            var activeConnection = _connection ?? throw new ObjectDisposedException(nameof(AdoHeroDbQuery));
            using var command = activeConnection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        public void Dispose() => Interlocked.Exchange(ref _connection, null)?.Dispose();
    }
}

/// <summary>
/// Cached alias/table/field metadata and Paradox schema editing from GameCenter/GHeroDB.pas.
/// Cache lookup is case-insensitive, matching TStringList's default CaseSensitive=False.
/// The supplied session is owned by this object, matching the source's TSession lifetime.
/// </summary>
public sealed class THeroDB : IDisposable
{
    private sealed class TableCache
    {
        public required string Name { get; init; }
        public List<string>? Fields { get; set; }
    }

    private sealed class AliasCache
    {
        public required string Name { get; init; }
        public List<TableCache>? Tables { get; set; }
    }

    private readonly IHeroDbSession _session;
    private readonly IHeroDbQueryFactory _queryFactory;
    private readonly List<AliasCache> _aliases = new();
    private bool _disposed;
    private bool _comInitialized;

    public THeroDB(IHeroDbSession session, IHeroDbQueryFactory queryFactory)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _queryFactory = queryFactory ?? throw new ArgumentNullException(nameof(queryFactory));
        _session.InitializeComApartment();
        _comInitialized = true;
        try { ReloadAliases(); }
        catch
        {
            try { _session.Close(); }
            finally
            {
                try { _session.Dispose(); }
                finally
                {
                    _session.UninitializeComApartment();
                    _comInitialized = false;
                }
            }
            throw;
        }
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _aliases.Clear();
        ReloadAliases();
    }

    private void ReloadAliases()
    {
        foreach (var alias in _session.GetAliasNames())
            _aliases.Add(new AliasCache { Name = alias });
    }

    private AliasCache? FindAlias(string name)
    {
        int index = Wave9_031_HeroDbAliasIndexPolicy.IndexOf(
            _aliases, name, static alias => alias.Name, CultureInfo.CurrentCulture.CompareInfo);
        return index < 0 ? null : _aliases[index];
    }

    private List<TableCache>? GetTables(string aliasName)
    {
        var alias = FindAlias(aliasName);
        if (alias is null) return null;
        if (alias.Tables is null)
        {
            alias.Tables = _session.GetTableNames(alias.Name, string.Empty, false, false)
                .Select(name => new TableCache { Name = name }).ToList();
        }
        return alias.Tables;
    }

    private List<string>? GetFields(string aliasName, string tableName)
    {
        var tables = GetTables(aliasName);
        if (tables is null) return null;
        int index = Wave9_031_HeroDbAliasIndexPolicy.IndexOf(
            tables, tableName, static table => table.Name, CultureInfo.CurrentCulture.CompareInfo);
        if (index < 0) return null;
        var table = tables[index];
        table.Fields ??= _session.GetFieldNames(aliasName, tableName).ToList();
        return table.Fields;
    }

    public bool HeroDBExist(string heroDbName)
    {
        ThrowIfDisposed();
        return FindAlias(heroDbName) is not null;
    }

    public bool TableExist(string heroDbName, string tableName)
    {
        ThrowIfDisposed();
        var tables = GetTables(heroDbName);
        return tables is not null && Wave9_031_HeroDbAliasIndexPolicy.IndexOf(
            tables, tableName, static table => table.Name, CultureInfo.CurrentCulture.CompareInfo) >= 0;
    }

    public bool FieldExist(string heroDbName, string tableName, string fieldName)
    {
        ThrowIfDisposed();
        var fields = GetFields(heroDbName, tableName);
        return fields is not null && Wave9_031_HeroDbAliasIndexPolicy.IndexOf(
            fields, fieldName, CultureInfo.CurrentCulture.CompareInfo) >= 0;
    }

    public void DeleteAlias(string name)
    {
        ThrowIfDisposed();
        _session.DeleteAlias(name);
        _session.SaveConfigFile();
        // Legacy behavior: cached aliases remain until Clear/SaveHeroDBConfigFile.
    }

    public void SaveHeroDBConfigFile(string name, string path)
    {
        ThrowIfDisposed();
        _aliases.Clear();
        _session.DeleteAlias(name);
        _session.AddStandardAlias(name, path, "Paradox");
        _session.SaveConfigFile();
        ReloadAliases();
    }

    public bool CreateField(string heroDbName, string tableName, string fieldName, string defaultValue, int length)
    {
        ThrowIfDisposed();
        var result = false;
        var sql = $"Alter Table {tableName} Add {fieldName} VarChar({length.ToString(CultureInfo.InvariantCulture)})";
        using var query = _queryFactory.Create(heroDbName);
        try
        {
            query.Execute(sql);
            if (!string.IsNullOrEmpty(defaultValue))
            {
                sql = $"Update {tableName} Set {fieldName}={defaultValue}";
                query.Execute(sql);
                result = true;
            }
        }
        catch
        {
            // The original overload silently returns False on either SQL failure.
        }
        return result;
    }

    public bool CreateField(string heroDbName, string tableName, string fieldName, int defaultValue, byte length)
    {
        ThrowIfDisposed();
        var result = false;
        var type = length > 2 ? "Integer" : "SmallInt";
        var sql = $"Alter Table {tableName} Add {fieldName} {type}";
        using var query = _queryFactory.Create(heroDbName);
        try
        {
            query.Execute(sql);
            sql = $"Update {tableName} Set {fieldName}={defaultValue.ToString(CultureInfo.InvariantCulture)}";
            query.Execute(sql);
            result = true;
        }
        catch
        {
            // Preserve the BDE unit's swallowed database error behavior.
        }
        return result;
    }

    public bool ModifyField(string heroDbName, string tableName, string fieldName, byte length)
    {
        ThrowIfDisposed();
        using var query = _queryFactory.Create(heroDbName);
        query.Execute($"ALTER TABLE  {tableName} ADD column Name1 Char({length.ToString(CultureInfo.InvariantCulture)})");
        query.Execute($"update {tableName} set Name1 = {fieldName}");
        // The Delphi implementation never sets Result := True.
        return false;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _aliases.Clear();
        try { _session.Close(); }
        finally
        {
            try { _session.Dispose(); }
            finally
            {
                if (_comInitialized)
                {
                    _session.UninitializeComApartment();
                    _comInitialized = false;
                }
            }
        }
    }
}
