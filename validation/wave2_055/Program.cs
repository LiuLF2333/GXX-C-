using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var host = new FakeHost();
var dlg = new TObjectsDlg(host, (nint)100, (nint)200);
dlg.FormCreate();
Check(host.AddedHandle == 100 && host.AddedParent == 200, "form create registers magnetic child window");
host.Events.Clear();

var component = new Component("TDxImageButton", "Button1");
dlg.AddComponent(component);
Check(host.Events.SequenceEqual(new[] { "clear", "add:TDxImageButton::Button1" }), "inspector selection display");
dlg.AddComponent(component);
Check(host.Events.Count == 2, "same component is not redundantly refreshed");
var newComponent = new Component("TDxEdit", "Edit1");
dlg.AddComponent(newComponent);
Check(host.Events.TakeLast(2).SequenceEqual(new[] { "clear", "add:TDxEdit::Edit1" }), "new selection refreshes inspector");

var node = new Node();
var control = new DxControl("Renamed", node);
dlg.InspectorDataValueChanged(new PropertyData("Name", control));
Check(node.Text == "Renamed", "component Name edit updates designer tree");
dlg.InspectorDataValueChanged(new PropertyData("Caption", control));
Check(node.Text == "Renamed", "non-Name property does not change tree text");
dlg.InspectorDataValueChanged(new PropertyData("Name", newComponent));
Check(node.Text == "Renamed", "non-control component does not change tree");

host.Events.Clear();
var moving = new ObjectWindowMessage(ObjectWindowMessages.WmMoving);
dlg.WndProc(ref moving);
Check(host.Events.SequenceEqual(new[] { "magnetic:534", "inherited" }), "moving is magnetic-before-inherited");
host.Events.Clear();
host.HandleSizing = true;
var sizing = new ObjectWindowMessage(ObjectWindowMessages.WmSizing);
dlg.WndProc(ref sizing);
Check(host.Events.SequenceEqual(new[] { "magnetic:532" }), "handled sizing suppresses inherited proc");
host.Events.Clear();
var command = new ObjectWindowMessage(ObjectWindowMessages.WmCommand);
dlg.WndProc(ref command);
Check(host.Events.SequenceEqual(new[] { "inherited", "magnetic:273" }), "command is inherited-before-magnetic");
host.Events.Clear();
var unrelated = new ObjectWindowMessage(0x7777);
dlg.WndProc(ref unrelated);
Check(host.Events.SequenceEqual(new[] { "inherited" }), "unrelated message only reaches inherited proc");

host.Events.Clear();
host.CurrentMagneticProcedure = null;
var noHookDlg = new TObjectsDlg(host, 101, 200);
host.HasMagneticWindow = false;
noHookDlg.FormCreate();
noHookDlg.WndProc(ref unrelated);
Check(host.Events.SequenceEqual(new[] { "inherited" }), "without magnetic hook inherited proc is called");

var updates = new List<IInspectableComponent>();
uint now = uint.MaxValue - 50;
using (var worker = new TShowComponent(updates.Add, () => now))
{
    var older = new Component("TButton", "Old");
    var newest = new Component("TLabel", "New");
    worker.AddComponent(older);
    worker.AddComponent(newest);
    Check(!worker.UpdateIfDue(unchecked(now + 100)), "poll threshold is strictly greater than 100ms");
    Check(worker.UpdateIfDue(unchecked(now + 101)), "poll accepts elapsed tick count across wraparound");
    Check(updates.SequenceEqual(new[] { newest }), "pending queue keeps newest component and drops older entries");
    Check(!worker.UpdateIfDue(unchecked(now + 201)), "no work is reported when pending queue is empty");
}

Console.WriteLine("Objects dialog compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Component(string className, string name) : IInspectableComponent
{
    public string ClassName { get; } = className;
    public string Name { get; } = name;
}

sealed class Node : IObjectTreeNode
{
    public string Text { get; set; } = "";
}

sealed class DxControl(string name, IObjectTreeNode node) : IDxControlInspectable
{
    public string ClassName => "TDxControl";
    public string Name { get; } = name;
    public IObjectTreeNode DataNode { get; } = node;
}

sealed class PropertyData(string name, object instance) : IInspectorPropertyData
{
    public string Name { get; } = name;
    public object Instance { get; } = instance;
}

sealed class FakeHost : IObjectsDialogHost
{
    public ObjectMagneticProcedure? CurrentMagneticProcedure { get; set; }
    public bool HasMagneticWindow { get; set; } = true;
    public nint AddedHandle;
    public nint AddedParent;
    public bool HandleSizing;
    public List<string> Events { get; } = [];

    public bool TryAddMagneticWindow(nint dialogHandle, nint parentHandle, out ObjectMagneticProcedure? procedure)
    {
        AddedHandle = dialogHandle;
        AddedParent = parentHandle;
        procedure = MagneticCallback;
        CurrentMagneticProcedure = procedure;
        Events.Add("register");
        return true;
    }

    public void InspectorClear() => Events.Add("clear");
    public void InspectorAdd(IInspectableComponent component, string displayName) => Events.Add("add:" + displayName);
    public void CallInheritedWindowProc(ref ObjectWindowMessage message) => Events.Add("inherited");
    public bool InvokeMagneticProcedure(nint handle, ref ObjectWindowMessage message, out bool handled)
    {
        Events.Add("invoke");
        handled = false;
        return true;
    }

    private static bool MagneticCallback(nint handle, ref ObjectWindowMessage message, out bool handled)
    {
        var host = CurrentHost;
        host.Events.Add("magnetic:" + message.Message);
        handled = host.HandleSizing && message.Message == ObjectWindowMessages.WmSizing;
        return true;
    }

    private static FakeHost CurrentHost = null!;

    public FakeHost() => CurrentHost = this;
}
