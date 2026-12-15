using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.TcpListServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var type = typeof(TfrmMain);
var checkboxField = type.GetField("chkShowLog", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new MissingFieldException(type.FullName, "chkShowLog");
var handler = type.GetMethod("chkShowLogClick", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new MissingMethodException(type.FullName, "chkShowLogClick");
var showLogProperty = type.GetProperty(nameof(TfrmMain.IsShowLog))
    ?? throw new MissingMemberException(type.FullName, nameof(TfrmMain.IsShowLog));
var setShowLog = showLogProperty.SetMethod
    ?? throw new MissingMethodException(type.FullName, "IsShowLog setter");

using var form = new TfrmMain();
var checkbox = (CheckBox)(checkboxField.GetValue(form)
    ?? throw new InvalidOperationException("show-log checkbox was null"));

foreach (bool checkedValue in new[] { false, true, false, true })
{
    checkbox.Checked = checkedValue;
    // Force a stale backing value so the exact click handler's assignment is observable.
    setShowLog.Invoke(form, new object[] { !checkedValue });
    int silence = form.LinkSilenceTime;
    ushort port = form.ServerPort;
    int readInterval = form.AutoReadFileTime;
    bool autoRead = form.AutoReadFile;
    string directory = form.ListDirectory;

    object? sender = checkedValue ? new object() : null;
    handler.Invoke(form, new object?[] { sender, EventArgs.Empty });

    Check(form.IsShowLog == checkedValue, "handler copies the current Checked value exactly");
    Check(form.LinkSilenceTime == silence && form.ServerPort == port &&
          form.AutoReadFileTime == readInterval && form.AutoReadFile == autoRead &&
          form.ListDirectory == directory,
        "handler leaves unrelated configuration state unchanged");
}

// VCL ignores Sender and TNotifyEvent arguments; the port must do the same.
checkbox.Checked = false;
setShowLog.Invoke(form, new object[] { true });
handler.Invoke(form, new object?[] { new object(), null });
Check(!form.IsShowLog, "null event args and arbitrary Sender do not affect the Checked projection");

Console.WriteLine("TcpListServer chkShowLogClick differential checks passed.");
