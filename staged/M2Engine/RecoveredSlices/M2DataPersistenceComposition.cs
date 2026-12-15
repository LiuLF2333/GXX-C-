using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Database provider selected by the M2 data host.</summary>
public enum M2DataProvider
{
    Sqlite,
    MySql
}

/// <summary>
/// Provider-neutral lifecycle boundary for the two Delphi M2 data stores.
///
/// The application host still supplies the ADO.NET connection factory and schema
/// configuration through <see cref="SqliteM2DataHost"/> or
/// <see cref="MySqlM2DataHost"/>. This composition object only owns provider
/// selection and the Delphi Init/Run/Final ordering; it does not invent a
/// connection string or a gameplay record implementation.
/// </summary>
public interface IM2DataPersistenceLifecycle : IDisposable
{
    M2DataProvider Provider { get; }
    bool IsInitialized { get; }
    void Initialize();
    bool RunKeepAlive();
    void Final();
}

public sealed class M2DataPersistenceComposition : IM2DataPersistenceLifecycle
{
    private readonly SqliteM2DataDB? sqlite;
    private readonly MySqlM2DataDB? mysql;
    private bool disposed;

    private M2DataPersistenceComposition(M2DataProvider provider, SqliteM2DataDB? sqlite, MySqlM2DataDB? mysql)
    {
        Provider = provider;
        this.sqlite = sqlite;
        this.mysql = mysql;
    }

    public M2DataProvider Provider { get; }
    public bool IsInitialized { get; private set; }

    public static M2DataPersistenceComposition CreateSqlite(SqliteM2DataHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new(M2DataProvider.Sqlite, new SqliteM2DataDB(host), null);
    }

    public static M2DataPersistenceComposition CreateMySql(MySqlM2DataHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new(M2DataProvider.MySql, null, new MySqlM2DataDB(host));
    }

    public void Initialize()
    {
        ThrowIfDisposed();
        if (IsInitialized) return;
        if (sqlite is not null) sqlite.Init();
        else mysql!.Initialize();
        IsInitialized = true;
    }

    /// <summary>Runs the MySQL ten-minute keepalive; SQLite has no periodic probe.</summary>
    public bool RunKeepAlive()
    {
        ThrowIfDisposed();
        if (!IsInitialized || mysql is null) return false;
        return mysql.Run();
    }

    public void Final()
    {
        if (disposed) return;
        if (sqlite is not null) sqlite.Final();
        else mysql!.Final();
        IsInitialized = false;
    }

    public void Dispose()
    {
        if (disposed) return;
        try { Final(); }
        finally { disposed = true; }
    }

    private void ThrowIfDisposed()
    {
        if (disposed) throw new ObjectDisposedException(nameof(M2DataPersistenceComposition));
    }
}
