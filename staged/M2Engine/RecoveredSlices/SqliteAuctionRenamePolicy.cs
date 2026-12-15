namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum AuctionRenameStatement
{
    AuctionOwner,
    LastBidder,
    AttentionOwner
}

/// <summary>The three prepared statements and transaction used by DoHumanRename.</summary>
public interface ISqliteAuctionRenameHost
{
    void Reset(AuctionRenameStatement statement);
    void BindText(AuctionRenameStatement statement, string value);
    void Step(AuctionRenameStatement statement);
    void BeginTransaction();
    void Commit();
    void RollBack();
    void ReportException(Exception exception);
}

/// <summary>Ports TSqliteAuctionDB.DoHumanRename without depending on SQLite globals.</summary>
public static class SqliteAuctionRenamePolicy
{
    public static bool Rename(string oldName, string newName, ISqliteAuctionRenameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Delphi resets every statement before entering the transaction try block.
        host.Reset(AuctionRenameStatement.AuctionOwner);
        host.Reset(AuctionRenameStatement.LastBidder);
        host.Reset(AuctionRenameStatement.AttentionOwner);

        bool result = false;
        try
        {
            try
            {
                host.BeginTransaction();

                host.BindText(AuctionRenameStatement.AuctionOwner, newName);
                host.BindText(AuctionRenameStatement.AuctionOwner, oldName);
                host.Step(AuctionRenameStatement.AuctionOwner);

                host.BindText(AuctionRenameStatement.LastBidder, newName);
                host.BindText(AuctionRenameStatement.LastBidder, oldName);
                host.Step(AuctionRenameStatement.LastBidder);

                host.BindText(AuctionRenameStatement.AttentionOwner, newName);
                host.BindText(AuctionRenameStatement.AttentionOwner, oldName);
                host.Step(AuctionRenameStatement.AttentionOwner);

                host.Commit();
                result = true;
            }
            catch (Exception exception)
            {
                host.ReportException(exception);
                host.RollBack();
            }
        }
        finally
        {
            // As in Delphi, a failure in one reset propagates and prevents later resets.
            host.Reset(AuctionRenameStatement.AuctionOwner);
            host.Reset(AuctionRenameStatement.LastBidder);
            host.Reset(AuctionRenameStatement.AttentionOwner);
        }

        return result;
    }
}
