using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

VerifySetterCalledWithTrueForEveryCurrentState();
VerifyVirtualStylesSkipFSortedMutationAndHandleRecreation();
VerifyUnchangedTrueStyleDoesNotRecreateHandle();
VerifyChangedOrdinaryStyleWritesBeforeHandleRecreation();
VerifyRecreationFailureLeavesFSortedSetAndPropagates();
Console.WriteLine("mniTempSortClick VCL setter differential checks passed.");

static void VerifySetterCalledWithTrueForEveryCurrentState()
{
    foreach (bool initial in new[] { false, true })
    {
        var target = new VclListBoxModel(initial, ListBoxStyle.Standard);
        TempListSortClick.Execute(new object(), target);
        Check(target.SetterCalls == 1 && target.Sorted,
            $"the event calls SetSorted(True) exactly once (initial={initial})");
    }
}

static void VerifyVirtualStylesSkipFSortedMutationAndHandleRecreation()
{
    foreach (var style in new[] { ListBoxStyle.Virtual, ListBoxStyle.VirtualOwnerDraw })
    {
        var target = new VclListBoxModel(false, style);
        TempListSortClick.Execute(null, target);
        Check(target.SetterCalls == 1, $"{style}: setter is invoked");
        Check(!target.Sorted, $"{style}: VCL rejects FSorted mutation");
        Check(target.Events.SequenceEqual(new[] { "SetSorted:True", "VirtualStyleExit" }),
            $"{style}: style gate exits before mutation and RecreateWnd");
    }
}

static void VerifyUnchangedTrueStyleDoesNotRecreateHandle()
{
    var target = new VclListBoxModel(true, ListBoxStyle.Standard);
    TempListSortClick.Execute("ignored", target);
    Check(target.Events.SequenceEqual(new[] { "SetSorted:True", "SameValueExit" }),
        "already-true Sorted exits without RecreateWnd");
    Check(target.HandleRecreateCount == 0, "unchanged value does not recreate the handle");
}

static void VerifyChangedOrdinaryStyleWritesBeforeHandleRecreation()
{
    var target = new VclListBoxModel(false, ListBoxStyle.OwnerDrawFixed);
    TempListSortClick.Execute(new object(), target);
    Check(target.Sorted, "ordinary style records FSorted=True");
    Check(target.Events.SequenceEqual(new[] { "SetSorted:True", "WriteFSorted:True", "RecreateWnd" }),
        "changed ordinary style writes state before recreating the window");
    Check(target.HandleRecreateCount == 1, "changed value recreates the handle exactly once");
}

static void VerifyRecreationFailureLeavesFSortedSetAndPropagates()
{
    var failure = new InvalidOperationException("RecreateWnd failure");
    var target = new VclListBoxModel(false, ListBoxStyle.Standard) { RecreateFailure = failure };
    try
    {
        TempListSortClick.Execute(null, target);
        throw new InvalidOperationException("expected RecreateWnd failure");
    }
    catch (InvalidOperationException actual) when (ReferenceEquals(actual, failure)) { }

    Check(target.Sorted, "FSorted assignment precedes RecreateWnd and is not rolled back");
    Check(target.Events.SequenceEqual(new[] { "SetSorted:True", "WriteFSorted:True", "RecreateWnd" }),
        "RecreateWnd failure propagates at the source call site");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

enum ListBoxStyle
{
    Standard = 0,
    OwnerDrawFixed = 1,
    OwnerDrawVariable = 2,
    Virtual = 6,
    VirtualOwnerDraw = 7
}

sealed class VclListBoxModel(bool initialSorted, ListBoxStyle style) : ITempListSortTarget
{
    private bool _sorted = initialSorted;
    public bool Sorted => _sorted;
    public ListBoxStyle Style { get; } = style;
    public int SetterCalls { get; private set; }
    public int HandleRecreateCount { get; private set; }
    public Exception? RecreateFailure { get; init; }
    public List<string> Events { get; } = [];

    public bool SortedValue
    {
        get => _sorted;
        set
        {
            SetterCalls++;
            Events.Add($"SetSorted:{value}");
            if (Style is ListBoxStyle.Virtual or ListBoxStyle.VirtualOwnerDraw)
            {
                Events.Add("VirtualStyleExit");
                return;
            }
            if (_sorted == value)
            {
                Events.Add("SameValueExit");
                return;
            }
            _sorted = value;
            Events.Add($"WriteFSorted:{value}");
            HandleRecreateCount++;
            Events.Add("RecreateWnd");
            if (RecreateFailure is not null) throw RecreateFailure;
        }
    }

    bool ITempListSortTarget.Sorted
    {
        get => SortedValue;
        set => SortedValue = value;
    }
}
