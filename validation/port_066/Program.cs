using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

var report = UserShopMoneyTotalAggregator.Aggregate(new[]
{
    new UserShopUnclaimedMoney("Alice", 0, 10),
    new UserShopUnclaimedMoney("alice", 0, -3),
    new UserShopUnclaimedMoney("Alice", 2, 7),
    new UserShopUnclaimedMoney("Bob", 1, 4),
    new UserShopUnclaimedMoney("Bob", 9, 100), // Delphi ignores money types outside 0..4.
    new UserShopUnclaimedMoney("ALICE", 4, 5), // Adjacent grouping has ended, so a new row.
    new UserShopUnclaimedMoney("Zero", 3, 0),
});
Equal(3, report.Rows.Count, "nonzero grouped row count");
Equal("Alice", report.Rows[0].MasterName, "first grouped spelling");
Equal(7L, report.Rows[0].Amounts[0], "case-insensitive adjacent accumulation");
Equal(7L, report.Rows[0].Amounts[2], "separate currency accumulation");
Equal("Bob", report.Rows[1].MasterName, "second group");
Equal(4L, report.Rows[1].Amounts[1], "ignored invalid type");
Equal("ALICE", report.Rows[2].MasterName, "nonadjacent name remains separate");
Equal(5L, report.Rows[2].Amounts[4], "last group currency");
Equal(7L, report.Totals[0], "overall type 0 total");
Equal(4L, report.Totals[1], "overall type 1 total");
Equal(7L, report.Totals[2], "overall type 2 total");
Equal(0L, report.Totals[3], "zero total");
Equal(5L, report.Totals[4], "overall type 4 total");
Console.WriteLine("UserShopMoneyTotal aggregation checks passed.");
