using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(FunctionConfigPasswordErrorCountPolicy.Minimum == 1, "DFM lower bound");
Check(FunctionConfigPasswordErrorCountPolicy.Maximum == 10, "DFM upper bound");
Check(FunctionConfigPasswordErrorCountPolicy.DefaultValue == 10, "DFM initial value");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(int.MinValue) == 1, "assignment below range clamps to minimum");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(0) == 1, "zero assignment clamps to minimum");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(1) == 1, "minimum is inclusive");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(10) == 10, "maximum is inclusive");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(11) == 10, "assignment above range clamps to maximum");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(int.MaxValue) == 10, "large assignment clamps to maximum");

// Preserve the component's special equal-bound behavior and branch order for malformed bounds.
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(77, 5, 5) == 77,
    "equal min/max disables CheckValue clamping");
Check(FunctionConfigPasswordErrorCountPolicy.CheckAssignedValue(4, 8, 3) == 8,
    "lower-bound comparison is evaluated before upper-bound comparison");

// The source handler tests boOpened before any side effect. Closed-form calls must return even
// if supplied callbacks are null; the event does not write a config value or mark dirty.
Check(!FunctionConfigPasswordErrorCountPolicy.CommitChangedValue(false, 4, null, null),
    "not-opened handler exits before callback validation");

var calls = new List<string>();
int storedValue = -1;
bool committed = FunctionConfigPasswordErrorCountPolicy.CommitChangedValue(
    true,
    0, // TSpinEditEx.GetValue uses StrToIntDef(Text, 0), so malformed current text can read zero.
    value => { calls.Add("config:" + value); storedValue = value; },
    () => calls.Add("modified"));
Check(committed && storedValue == 0, "open handler stores the supplied control Value unchanged");
Check(calls.SequenceEqual(new[] { "config:0", "modified" }), "config write precedes ModValue");

calls.Clear();
try
{
    FunctionConfigPasswordErrorCountPolicy.CommitChangedValue(
        true,
        6,
        _ => { calls.Add("config"); throw new IOException("config write failed"); },
        () => calls.Add("modified"));
    throw new InvalidOperationException("configuration exception should propagate");
}
catch (IOException exception) when (exception.Message == "config write failed")
{
}
Check(calls.SequenceEqual(new[] { "config" }), "failed config assignment prevents subsequent ModValue");

calls.Clear();
try
{
    FunctionConfigPasswordErrorCountPolicy.CommitChangedValue(true, 7,
        value => { calls.Add("config:" + value); storedValue = value; }, null);
    throw new InvalidOperationException("null markModified should fail after source-order config assignment");
}
catch (ArgumentNullException exception) when (exception.ParamName == "markModified")
{
}
Check(storedValue == 7 && calls.SequenceEqual(new[] { "config:7" }),
    "ModValue failure occurs after the config field has already been assigned");

Console.WriteLine("FunctionConfig password error-count policy checks passed.");
