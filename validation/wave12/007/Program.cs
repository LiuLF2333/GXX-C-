using System.Reflection;
using System.Collections.Concurrent;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

var host = new FakeHost("1.2.3.4", "2.3.4.5");
using var form = new BasicSetForm(host, () => "5.6.7.8");
Require(form.ClientSize == new System.Drawing.Size(419, 372), "BasicSet dialog preserves DFM client size");
var pageControl = form.Controls.Find("PageControl1", true).OfType<TabControl>().Single();
Require(pageControl.TabPages.Count == 4 && pageControl.TabPages[0].Text == "普通设置" &&
        pageControl.TabPages[1].Text == "网络设置" && pageControl.TabPages[2].Text == "远程管理设置" &&
        pageControl.TabPages[3].Text == "密码扩展设置",
    "BasicSet pages match the DFM order and captions");
var featureGroup = form.Controls.Find("功能设置", true).OfType<GroupBox>().Single();
Require(featureGroup.Bounds == new System.Drawing.Rectangle(6, 2, 167, 159) &&
        featureGroup.Controls.OfType<CheckBox>().Count() == 8,
    "ordinary settings group follows the DFM geometry and contains its eight options");
Require(form.Controls.Find("AutoClearID", true).OfType<CheckBox>().Single().Bounds ==
        new System.Drawing.Rectangle(8, 14, 73, 17),
    "automatic account cleanup checkbox uses DFM coordinates");
Require(BasicSetForm.IsValidControlIpAddress("202.103.100.20"), "canonical IPv4 control address is accepted");
Require(!BasicSetForm.IsValidControlIpAddress("127.1"), "abbreviated numeric address is rejected like Delphi IsIPaddr");
Require(!BasicSetForm.IsValidControlIpAddress("1.2.3.4.5"), "address with extra octet is rejected");
Require(!BasicSetForm.IsValidControlIpAddress("1.2.3.256"), "out-of-range octet is rejected");
Invoke(form, "LoadFromModel");
host.Events.Clear();

Invoke(form, "AddControlIp");
Require(host.Events.SequenceEqual(new[] { "lock", "save:locked", "unlock" }),
    "add keeps duplicate check, mutation, and save in one lock");
Require(host.Saves.Single().SequenceEqual(new[] { "1.2.3.4", "2.3.4.5", "5.6.7.8" }),
    "add saves the post-mutation snapshot");

host.Events.Clear();
host.Saves.Clear();
using (var duplicateForm = new BasicSetForm(host, () => "5.6.7.8"))
{
    Invoke(duplicateForm, "LoadFromModel");
    host.Events.Clear();
    Invoke(duplicateForm, "AddControlIp");
}
Require(host.Events.SequenceEqual(new[] { "lock", "unlock" }), "duplicate add does not save");
Require(host.Saves.Count == 0, "duplicate add leaves persistence untouched");

host.Events.Clear();
host.Saves.Clear();
var controlIps = Field<ListBox>(form, "_controlIps");
controlIps.SelectedIndex = 0;
Invoke(form, "DeleteControlIp");
Require(host.Events.SequenceEqual(new[] { "lock", "unlock", "get", "save:unlocked" }),
    "delete saves after releasing the list lock");

host.Events.Clear();
host.Saves.Clear();
Invoke(form, "ClearControlIps");
Require(host.Events.SequenceEqual(new[] { "lock", "unlock", "get", "save:unlocked" }),
    "clear saves after releasing the list lock");

// Hold the first add in persistence while a second add for the same address
// attempts entry. The host lock must keep the second duplicate check out until
// the first handler has saved and released the live list.
var concurrentHost = new BlockingHost();
var firstVisual = new ConcurrentQueue<string>();
var secondVisual = new ConcurrentQueue<string>();
var visualLockObservations = new ConcurrentQueue<bool>();
var firstAdd = Task.Run(() => BasicSetForm.AddControlIpTransaction(
    concurrentHost, "5.6.7.8", ip =>
    {
        visualLockObservations.Enqueue(concurrentHost.IsLockHeld);
        firstVisual.Enqueue(ip);
    }));
Require(concurrentHost.FirstSaveEntered.Wait(TimeSpan.FromSeconds(5)),
    "first handler reached persistence while holding list lock");
var secondAdd = Task.Run(() => BasicSetForm.AddControlIpTransaction(
    concurrentHost, "5.6.7.8", secondVisual.Enqueue));
Require(concurrentHost.SecondLockAttempted.Wait(TimeSpan.FromSeconds(5)),
    "second handler attempted to acquire the list lock");
Require(!secondAdd.IsCompleted && concurrentHost.EnteredTransactions == 1,
    "second duplicate check cannot enter during first handler save");
concurrentHost.ReleaseFirstSave.Set();
Task.WaitAll(firstAdd, secondAdd);
Require(firstAdd.Result && !secondAdd.Result, "serialized handlers add only once");
Require(concurrentHost.Addresses.SequenceEqual(new[] { "5.6.7.8" }), "one shared control-IP entry");
Require(concurrentHost.SaveCount == 1 && concurrentHost.SaveObservedWithLock,
    "only the winning handler saves while holding the lock");
Require(firstVisual.SequenceEqual(new[] { "5.6.7.8" }) && secondVisual.IsEmpty,
    "only the winning handler updates the visual list");
Require(visualLockObservations.SequenceEqual(new[] { true }),
    "winning handler updates the visual list while still holding the lock");

Console.WriteLine("BasicSet lock contract checks passed.");

static void Invoke(object instance, string method)
{
    MethodInfo? target = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
    if (target is null) throw new InvalidOperationException("Missing method " + method);
    target.Invoke(instance, null);
}

static T Field<T>(object instance, string name) =>
    (T)(instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance)
        ?? throw new InvalidOperationException("Missing field " + name));

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IBasicSettingsHost
{
    private readonly List<string> _addresses;
    private bool _locked;

    public FakeHost(params string[] addresses) => _addresses = addresses.ToList();
    public LSShare.TConfig Config { get; } = new();
    public List<string> Events { get; } = [];
    public List<IReadOnlyList<string>> Saves { get; } = [];

    public IReadOnlyList<string> GetControlIpList()
    {
        Events.Add("get");
        return _addresses.ToArray();
    }

    public void WithLockedControlIpList(Action<IList<string>> transaction)
    {
        Events.Add("lock");
        _locked = true;
        try { transaction(_addresses); }
        finally { _locked = false; Events.Add("unlock"); }
    }

    public void SaveControlIpList(IReadOnlyList<string> addresses)
    {
        Events.Add(_locked ? "save:locked" : "save:unlocked");
        Saves.Add(addresses.ToArray());
    }

    public IReadOnlyList<string> GetDisablePasswordList() => Array.Empty<string>();
    public void SaveDisablePasswordList(IReadOnlyList<string> passwords) { }
    public void WriteConfig(LSShare.TConfig config) { }
}

sealed class BlockingHost : IBasicSettingsHost
{
    private readonly object _gate = new();
    private readonly List<string> _addresses = [];
    private int _attempts;
    private int _enteredTransactions;
    private int _saveCount;
    private int _saveObservedWithLock;

    public ManualResetEventSlim FirstSaveEntered { get; } = new();
    public ManualResetEventSlim ReleaseFirstSave { get; } = new();
    public ManualResetEventSlim SecondLockAttempted { get; } = new();
    public IReadOnlyList<string> Addresses { get { lock (_gate) return _addresses.ToArray(); } }
    public int EnteredTransactions => Volatile.Read(ref _enteredTransactions);
    public int SaveCount => Volatile.Read(ref _saveCount);
    public bool SaveObservedWithLock => Volatile.Read(ref _saveObservedWithLock) == 1;
    public bool IsLockHeld => Monitor.IsEntered(_gate);
    public LSShare.TConfig Config { get; } = new();

    public IReadOnlyList<string> GetControlIpList() => Addresses;

    public void WithLockedControlIpList(Action<IList<string>> transaction)
    {
        int attempt = Interlocked.Increment(ref _attempts);
        if (attempt == 2) SecondLockAttempted.Set();
        Monitor.Enter(_gate);
        Interlocked.Increment(ref _enteredTransactions);
        try { transaction(_addresses); }
        finally { Monitor.Exit(_gate); }
    }

    public void SaveControlIpList(IReadOnlyList<string> addresses)
    {
        if (!Monitor.IsEntered(_gate)) throw new InvalidOperationException("save ran outside list lock");
        Interlocked.Exchange(ref _saveObservedWithLock, 1);
        if (Interlocked.Increment(ref _saveCount) == 1)
        {
            FirstSaveEntered.Set();
            if (!ReleaseFirstSave.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("test did not release the first save");
        }
    }

    public IReadOnlyList<string> GetDisablePasswordList() => Array.Empty<string>();
    public void SaveDisablePasswordList(IReadOnlyList<string> passwords) { }
    public void WriteConfig(LSShare.TConfig config) { }
}
