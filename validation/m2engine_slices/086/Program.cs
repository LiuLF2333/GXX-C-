using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var pending = new FakeSource
{
    PendingSaveRows = new[] { ("CaseAcct", "CaseName") },
    OnlineRows = new[] { new OnlineHumanGateEntry("other", "other", false) }
};
Check(UserEngineCharacterGate.HumanIsLogined("CaseAcct", "CaseName", pending), "pending-save match returns true");
Check(pending.Calls.SequenceEqual(new[] { "save:CaseAcct:CaseName" }), "save hit short-circuits before online lock/query");

var pendingCaseMismatch = new FakeSource { PendingSaveRows = new[] { ("caseacct", "casename") } };
Check(!UserEngineCharacterGate.HumanIsLogined("CaseAcct", "CaseName", pendingCaseMismatch),
    "pending-save comparison is case-sensitive as Delphi string equality");
Check(pendingCaseMismatch.Calls.SequenceEqual(new[] { "save:CaseAcct:CaseName", "lock", "count:0", "unlock" }),
    "save miss proceeds to protected online query");

var activeCaseMatch = new FakeSource
{
    OnlineRows = new[]
    {
        new OnlineHumanGateEntry("someone-else", "CaseName", false),
        new OnlineHumanGateEntry("CaseAcct", "different-name", false),
        new OnlineHumanGateEntry("caseacct", "casename", false)
    }
};
Check(UserEngineCharacterGate.HumanIsLogined("CaseAcct", "CaseName", activeCaseMatch),
    "active account and list-key comparisons ignore case");
Check(activeCaseMatch.Calls.SequenceEqual(new[]
{
    "save:CaseAcct:CaseName", "lock", "count:3", "row:0", "row:1", "row:2", "unlock"
}), "active scan preserves row order and short-circuits after matching row");

var ghostOnly = new FakeSource
{
    OnlineRows = new[] { new OnlineHumanGateEntry("CaseAcct", "CaseName", true) }
};
Check(!UserEngineCharacterGate.HumanIsLogined("CaseAcct", "CaseName", ghostOnly), "ghost objects are not counted as logged in");
Check(ghostOnly.Calls[^1] == "unlock", "lock released after ghost-only miss");

var mismatchShortCircuit = new FakeSource
{
    OnlineRows = new[]
    {
        new OnlineHumanGateEntry("not-account", "CaseName", false),
        new OnlineHumanGateEntry("CaseAcct", "not-name", false)
    }
};
Check(!UserEngineCharacterGate.HumanIsLogined("CaseAcct", "CaseName", mismatchShortCircuit), "nonmatching rows do not count");
Check(mismatchShortCircuit.Calls.SequenceEqual(new[]
{
    "save:CaseAcct:CaseName", "lock", "count:2", "row:0", "row:1", "unlock"
}), "account check precedes list-key check with one indexed read per row");

var throwing = new FakeSource
{
    ThrowOnRow = true,
    OnlineRows = new[] { new OnlineHumanGateEntry("a", "b", false) }
};
try
{
    _ = UserEngineCharacterGate.HumanIsLogined("a", "b", throwing);
    throw new InvalidOperationException("expected row-access exception");
}
catch (InvalidOperationException exception) when (exception.Message == "row-access")
{
    Check(throwing.Calls[^1] == "unlock", "online-list lock is released on exception");
}

Console.WriteLine("UserEngineCharacterGate checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class FakeSource : IHumanLoginDecisionSource
{
    public IReadOnlyList<(string Account, string Character)> PendingSaveRows { get; init; } = Array.Empty<(string, string)>();
    public IReadOnlyList<OnlineHumanGateEntry> OnlineRows { get; init; } = Array.Empty<OnlineHumanGateEntry>();
    public bool ThrowOnRow { get; init; }
    public List<string> Calls { get; } = new();
    private bool _locked;

    public bool CheckHumanInSaveList(string account, string characterName)
    {
        Calls.Add($"save:{account}:{characterName}");
        return PendingSaveRows.Any(row => row.Account == account && row.Character == characterName);
    }

    public void LockOnlineHumansRead()
    {
        Calls.Add("lock");
        if (_locked) throw new InvalidOperationException("already locked");
        _locked = true;
    }

    public int OnlineHumanCount
    {
        get { CheckLocked(); Calls.Add($"count:{OnlineRows.Count}"); return OnlineRows.Count; }
    }

    public OnlineHumanGateEntry GetOnlineHumanAt(int index)
    {
        CheckLocked();
        Calls.Add("row:" + index);
        if (ThrowOnRow) throw new InvalidOperationException("row-access");
        return OnlineRows[index];
    }

    public void UnlockOnlineHumansRead()
    {
        Calls.Add("unlock");
        if (!_locked) throw new InvalidOperationException("not locked");
        _locked = false;
    }

    private void CheckLocked()
    {
        if (!_locked) throw new InvalidOperationException("online list queried outside read lock");
    }
}
