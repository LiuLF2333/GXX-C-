using System;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new RecordingHost();
TFrmMain_seAutoGetServerListTimeChange.Handle(new object(), host);
Check(host.Calls == 1 && host.ResourcesChanged, "spin edit change unconditionally marks shared config dirty");

host.ResourcesChanged = false;
TFrmMain_seAutoGetServerListTimeChange.Handle(null, host);
Check(host.Calls == 2 && host.ResourcesChanged, "sender is unused and assignment remains unconditional");

bool rejectedNullHost = false;
try
{
    TFrmMain_seAutoGetServerListTimeChange.Handle(null, null!);
}
catch (ArgumentNullException)
{
    rejectedNullHost = true;
}
Check(rejectedNullHost, "host boundary must be present");

Console.WriteLine("MakeGameLogin fragment 094 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

sealed class RecordingHost : ITFrmMainSeAutoGetServerListTimeChangeHost
{
    public int Calls { get; private set; }
    public bool ResourcesChanged { get; set; }

    public void SetResourcesChanged(bool changed)
    {
        Calls++;
        ResourcesChanged = changed;
    }
}
