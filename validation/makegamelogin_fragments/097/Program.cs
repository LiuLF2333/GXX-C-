using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

// With a handle, VCL sends exactly PBM_SETPOS(percent, 0) and does not store the field.
var allocated = new ProgressBarHost { HandleAllocated = true };
var ignoredSender = new object();
TFrmMainZipPatchTotalPercentDone.Handle(ignoredSender, 37, allocated);
Require(allocated.Messages.SequenceEqual([(0x0402u, (nint)37, (nint)0)]), "allocated handle sends PBM_SETPOS with raw Percent and zero lParam");
Require(allocated.StoredPositions.Count == 0, "allocated handle does not assign backing FPosition");

// Without a handle, retain the raw value in the VCL backing position field.
var unallocated = new ProgressBarHost();
TFrmMainZipPatchTotalPercentDone.Handle(null, 88, unallocated);
Require(unallocated.StoredPositions.SequenceEqual([88]) && unallocated.Messages.Count == 0,
    "unallocated control stores position without sending a message");

// Range validation precedes HandleAllocated. The default VCL field setting rejects
// negative and > WORD values with EInvalidOperation semantics, even without a handle.
foreach (int invalid in new[] { -1, 65536, int.MinValue, int.MaxValue })
{
    var control = new ProgressBarHost { HandleAllocated = true };
    bool threw = false;
    try { TFrmMainZipPatchTotalPercentDone.Handle(null, invalid, control); }
    catch (InvalidOperationException) { threw = true; }
    Require(threw && control.Messages.Count == 0 && control.StoredPositions.Count == 0,
        $"out-of-range value {invalid} throws before native or backing-field update");
}

var noHandleInvalid = new ProgressBarHost();
bool noHandleThrew = false;
try { TFrmMainZipPatchTotalPercentDone.Handle(null, -2, noHandleInvalid); }
catch (InvalidOperationException) { noHandleThrew = true; }
Require(noHandleThrew && noHandleInvalid.StoredPositions.Count == 0,
    "range check occurs before the unallocated-handle branch");

// The VCL +0x250 flag skips only the range guard; the resulting raw value still follows
// the same handle/no-handle branch as ordinary values.
var skipValidationAllocated = new ProgressBarHost { SkipPositionRangeValidation = true, HandleAllocated = true };
TFrmMainZipPatchTotalPercentDone.Handle(null, -9, skipValidationAllocated);
Require(skipValidationAllocated.Messages.SequenceEqual([(0x0402u, (nint)(-9), (nint)0)]),
    "skip-validation flag sends even negative value unchanged");

var skipValidationUnallocated = new ProgressBarHost { SkipPositionRangeValidation = true };
TFrmMainZipPatchTotalPercentDone.Handle(null, 70000, skipValidationUnallocated);
Require(skipValidationUnallocated.StoredPositions.SequenceEqual([70000]), "skip-validation flag stores values beyond WORD range");

// Both legal endpoints pass the strict range check.
var endpoints = new ProgressBarHost { HandleAllocated = true };
TFrmMainZipPatchTotalPercentDone.Handle(null, 0, endpoints);
TFrmMainZipPatchTotalPercentDone.Handle(null, 65535, endpoints);
Require(endpoints.Messages.Select(m => m.WParam).SequenceEqual([(nint)0, (nint)65535]), "0 and 65535 are accepted endpoints");

Console.WriteLine("MGL fragment 097 progress callback checks passed.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class ProgressBarHost : IZipPatchProgressBarHost
{
    public bool SkipPositionRangeValidation { get; set; }
    public bool HandleAllocated { get; set; }
    public List<int> StoredPositions { get; } = [];
    public List<(uint Message, nint WParam, nint LParam)> Messages { get; } = [];
    public void StoreUnallocatedPosition(int position) => StoredPositions.Add(position);
    public void Perform(uint message, nint wParam, nint lParam) => Messages.Add((message, wParam, lParam));
}
