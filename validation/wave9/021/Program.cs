using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

ViewKernelInfoForm? normal = null;
normal = new ViewKernelInfoForm(new FakeHost(), _ =>
{
    Check(normal!.TimerEnabled, "timer is enabled before ShowModal");
    return DialogResult.Yes;
});
using (normal)
{
    DialogResult result = normal.Open();
    Check(result == DialogResult.Yes, "modal result is returned unchanged");
    Check(!normal.TimerEnabled, "normal return leaves timer disabled");
}

ViewKernelInfoForm? throwing = null;
throwing = new ViewKernelInfoForm(new FakeHost(), _ =>
{
    Check(throwing!.TimerEnabled, "timer is enabled before the failing ShowModal");
    throw new InvalidOperationException("modal");
});
using (throwing)
{
    try
    {
        throwing.Open();
        throw new Exception("expected modal failure");
    }
    catch (InvalidOperationException ex) when (ex.Message == "modal") { }
    Check(throwing.TimerEnabled, "Delphi leaves timer enabled if ShowModal raises");
}

Console.WriteLine("Wave9/021 ViewKernelInfo Open lifecycle checks passed.");

sealed class FakeHost : IViewKernelInfoHost
{
    public void ResetConfiguredThreadMetrics() { }
    public KernelConfigurationSnapshot ReadConfiguration() => new(0, 0, 0, 0, 0, 0, 0, 0,
        [0, 0, 0, 0, 0, 0], [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
    public IReadOnlyList<KernelThreadSnapshot> ReadThreads() => [];
    public void SetThreadMaxCpuUsage(int index, int value) { }
}
