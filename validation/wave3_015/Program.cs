using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameOfGeeM2.CSharp.DBServer;

var connection = new CommitFailConnection();
using var database = new SqliteRoleDatabase("unused.db", new SqliteRoleDatabaseOptions
{
    ConnectionFactory = _ => connection
});
typeof(SqliteRoleDatabase)
    .GetField("_connection", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(database, connection);

database.BeginTransaction();
try
{
    database.Commit();
    throw new InvalidOperationException("Commit failure was not propagated.");
}
catch (InvalidOperationException ex) when (ex.Message == "simulated commit failure")
{
    // An update step catches this and attempts RollBack; the transaction must still be available.
}

database.RollBack();
if (!connection.Transaction.RolledBack)
    throw new InvalidOperationException("Rollback wasn't called after failed commit.");

Console.WriteLine("Wave3_015 transaction recovery check passed.");

sealed class CommitFailConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Open;
    public CommitFailTransaction Transaction { get; } = new();
    [AllowNull]
    public override string ConnectionString { get; set; } = "";
    public override string Database => "test";
    public override string DataSource => "test";
    public override string ServerVersion => "test";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => Transaction;
    protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
}

sealed class CommitFailTransaction : DbTransaction
{
    public bool RolledBack { get; private set; }
    public override IsolationLevel IsolationLevel => IsolationLevel.Serializable;
    protected override DbConnection DbConnection => throw new NotSupportedException();
    public override void Commit() => throw new InvalidOperationException("simulated commit failure");
    public override void Rollback() => RolledBack = true;
}
