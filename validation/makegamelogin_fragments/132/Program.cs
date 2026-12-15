using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var form = new object();
var skin = new object();
var host = new SkinDataHost(skin);
TFrmLoginSkin_FormDestroy.Execute(host, form);
Check(host.Events.SequenceEqual(new[] { "get", "free" }), "form skin data is read before the single cleanup call");
Check(ReferenceEquals(host.LastForm, form), "lookup receives this form instance");
Check(ReferenceEquals(host.FreedSkin, skin), "the looked-up skin data is freed");
Check(host.FreeCalls == 1, "exactly one cleanup operation is issued");

// The source delegates nil handling to FreeSkinData/TObject.Free; the handler still
// invokes that cleanup method with a nil lookup result rather than skipping it.
var nilHost = new SkinDataHost(null);
TFrmLoginSkin_FormDestroy.Execute(nilHost, form);
Check(nilHost.Events.SequenceEqual(new[] { "get", "free" }), "nil skin data still reaches the null-safe cleanup helper");
Check(nilHost.FreeCalls == 1 && nilHost.FreedSkin is null, "nil result is forwarded once");

// Exceptions are not swallowed or followed by later side effects.
var lookupFailure = new SkinDataHost(skin) { LookupException = new InvalidOperationException("lookup") };
Expect<InvalidOperationException>(() => TFrmLoginSkin_FormDestroy.Execute(lookupFailure, form), "lookup exceptions propagate");
Check(lookupFailure.Events.SequenceEqual(new[] { "get" }) && lookupFailure.FreeCalls == 0,
    "cleanup is not called when lookup fails");

var releaseFailure = new SkinDataHost(skin) { ReleaseException = new InvalidOperationException("release") };
Expect<InvalidOperationException>(() => TFrmLoginSkin_FormDestroy.Execute(releaseFailure, form), "release exceptions propagate");
Check(releaseFailure.Events.SequenceEqual(new[] { "get", "free" }) && releaseFailure.FreeCalls == 1,
    "release failure is not caught or retried");

Expect<ArgumentNullException>(() => TFrmLoginSkin_FormDestroy.Execute(null!, form), "null host is rejected");
Expect<ArgumentNullException>(() => TFrmLoginSkin_FormDestroy.Execute(host, null!), "null form is rejected before lookup");
Check(host.Events.SequenceEqual(new[] { "get", "free" }), "null form validation has no additional side effect");

Console.WriteLine("TFrmLoginSkin.FormDestroy cleanup-order behavior passed.");

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class SkinDataHost(object? skinData) : ITFrmLoginSkinFormDestroyHost
{
    public List<string> Events { get; } = new();
    public object? LastForm { get; private set; }
    public object? FreedSkin { get; private set; }
    public int FreeCalls { get; private set; }
    public Exception? LookupException { get; init; }
    public Exception? ReleaseException { get; init; }

    public object? GetSkinObject(object form)
    {
        Events.Add("get");
        LastForm = form;
        if (LookupException is not null) throw LookupException;
        return skinData;
    }

    public void FreeSkinData(object? value)
    {
        Events.Add("free");
        FreeCalls++;
        FreedSkin = value;
        if (ReleaseException is not null) throw ReleaseException;
    }
}
