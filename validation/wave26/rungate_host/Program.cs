using GameOfGeeM2.CSharp.RunGate.App;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;
using System.Windows.Forms;

namespace RunGate.HostRoute.Check;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        VerifyBoundedDefault();
        VerifyExplicitBoundedOverride();
        VerifyHostSelection();
        VerifyInvalidOptions();
        VerifyHostFailures();
        Console.WriteLine("RunGate host route checks passed: bounded default, CLI/environment loading, dependency errors, and lifetime cleanup.");
        return 0;
    }

    private static void VerifyBoundedDefault()
    {
        var run = Start([]);
        Check(run.ExitCode == 0 && run.BoundedConfig == Path.Combine(AppContext.BaseDirectory, "Config.ini"),
            "no host selection keeps the original bounded control-link default");
        Check(run.Errors.Count == 0 && run.Lifetime.RunCount == 1, "bounded form enters the selected lifetime");
        Check(Fixture.Events.SequenceEqual(["ime", "initialize", "bounded-create", "run", "bounded-dispose"]),
            "bounded form is initialized and disposed without loading a host");

        run = Start(["--config", "route-test.ini"]);
        Check(run.ExitCode == 0 && run.BoundedConfig == Path.GetFullPath("route-test.ini"),
            "bounded config resolves relative to the working directory");

        run = Start([], new Dictionary<string, string?>
        {
            [RunGateApplication.HostAssemblyEnvironmentVariable] = " ",
            [RunGateApplication.HostTypeEnvironmentVariable] = " "
        });
        Check(run.ExitCode == 0 && run.BoundedConfig is not null, "empty host environment retains the default");
    }

    private static void VerifyExplicitBoundedOverride()
    {
        Fixture.Reset();
        var lifetime = new RecordingLifetime();
        string? config = null;
        int exit = RunGateApplication.Run(["--m2-link", "--config", "explicit.ini"],
            _ => throw new InvalidOperationException("explicit M2 mode must not consult host environment"),
            lifetime, path => { config = path; return new TrackingForm("bounded"); },
            error => throw new InvalidOperationException(error));
        Check(exit == 0 && config == Path.GetFullPath("explicit.ini"),
            "explicit bounded mode ignores deployment environment settings");
    }

    private static void VerifyHostSelection()
    {
        var run = Start(HostArgs<WorkingHost>());
        AssertHostRun(run, "CLI host is loaded and run");
        Check(Fixture.Events.SequenceEqual(["ime", "initialize", "host-create", "form-create", "run", "host-form-dispose", "host-dispose"]),
            "WinForms initializes before host construction; form is disposed before host");

        run = Start([], HostEnvironment<WorkingHost>());
        AssertHostRun(run, "environment host is loaded and run");

        var badEnvironment = new Dictionary<string, string?>
        {
            [RunGateApplication.HostAssemblyEnvironmentVariable] = "missing-environment-host.dll",
            [RunGateApplication.HostTypeEnvironmentVariable] = "Missing.Type"
        };
        run = Start(HostArgs<WorkingHost>(), badEnvironment);
        AssertHostRun(run, "CLI host selection overrides environment values");

        run = Start(["--host-type", typeof(WorkingHost).FullName!], HostEnvironment<WrongContract>());
        AssertHostRun(run, "each CLI host value overrides its environment fallback independently");
    }

    private static void VerifyInvalidOptions()
    {
        string[][] invalid =
        [
            ["--host-assembly"],
            ["--host-type", " "],
            ["--host-assembly", "--host-type", "Some.Host"],
            ["--unknown"],
            ["--config", "first.ini", "--config", "second.ini"],
            ["--config", "bad\0path"],
            ["--m2-link", "--host-assembly", "host.dll", "--host-type", "Some.Host"],
            ["--host-assembly", "host.dll"],
            ["--host-type", "Some.Host"],
            [.. HostArgs<WorkingHost>(), "--config", "ignored.ini"],
            ["--self-test-m2-link", "--config", "test.ini"]
        ];
        foreach (string[] args in invalid)
        {
            var run = Start(args);
            Check(run.ExitCode == 2 && run.Errors.Count == 1 && run.Lifetime.RunCount == 0 && run.BoundedConfig is null,
                "invalid or ambiguous options exit 2 before creating either form: " + string.Join(' ', args));
            Check(Fixture.Events.Count == 0, "argument errors do not initialize WinForms or a deployment host");
        }

        var partialEnvironment = new Dictionary<string, string?>
        {
            [RunGateApplication.HostTypeEnvironmentVariable] = typeof(WorkingHost).FullName
        };
        var incomplete = Start([], partialEnvironment);
        Check(incomplete.ExitCode == 2 && incomplete.BoundedConfig is null &&
            incomplete.Errors.Single().Contains("both an assembly path and a type name", StringComparison.Ordinal),
            "partial environment host selection fails without silently starting the bounded form");

        var configWithHostEnvironment = Start(["--config", "ignored.ini"], HostEnvironment<WorkingHost>());
        Check(configWithHostEnvironment.ExitCode == 2 && configWithHostEnvironment.Errors.Single().Contains("does not accept a configuration path", StringComparison.Ordinal),
            "host configuration is never silently ignored");
    }

    private static void VerifyHostFailures()
    {
        AssertFailure(Start(["--host-assembly", "missing-deployment-host.dll", "--host-type", "Some.Host"]), "was not found");
        AssertFailure(Start(["--host-assembly", "bad\0path", "--host-type", "Some.Host"]), "path is invalid");
        AssertFailure(Start(["--host-assembly", typeof(WorkingHost).Assembly.Location, "--host-type", "Missing.Host"]), "was not found");
        AssertFailure(Start(HostArgs<WrongContract>()), "concrete IRunGateDeploymentHost");
        AssertFailure(Start(HostArgs<AbstractHost>()), "concrete IRunGateDeploymentHost");
        AssertFailure(Start(HostArgs<NoDefaultConstructorHost>()), "public parameterless constructor");
        AssertFailure(Start(HostArgs<MissingServiceHost>()), "Required.RunGate.Services.dll");

        var nullForm = Start(HostArgs<NullFormHost>());
        AssertFailure(nullForm, "returned no main form");
        Check(Fixture.Events.Contains("host-dispose"), "host is disposed when CreateMainForm returns null");

        var createFailure = Start(HostArgs<CreateFailureHost>());
        AssertFailure(createFailure, "DB socket service is not configured");
        Check(Fixture.Events.Contains("host-dispose"), "host is disposed when form construction rejects missing services");

        var runFailure = Start(HostArgs<WorkingHost>(), failMessageLoop: true);
        AssertFailure(runFailure, "message loop failed");
        Check(Fixture.Events.TakeLast(2).SequenceEqual(["host-form-dispose", "host-dispose"]),
            "message-loop failure disposes the main form and then the host");
    }

    private static RunResult Start(string[] args, Dictionary<string, string?>? environment = null, bool failMessageLoop = false)
    {
        Fixture.Reset();
        var lifetime = new RecordingLifetime { FailRun = failMessageLoop };
        var errors = new List<string>();
        string? boundedConfig = null;
        int code = RunGateApplication.Run(args,
            key => environment?.GetValueOrDefault(key), lifetime,
            config => { boundedConfig = config; Fixture.Events.Add("bounded-create"); return new TrackingForm("bounded"); },
            errors.Add);
        return new RunResult(code, lifetime, boundedConfig, errors);
    }

    private static string[] HostArgs<T>() => ["--host-assembly", typeof(T).Assembly.Location, "--host-type", typeof(T).FullName!];
    private static Dictionary<string, string?> HostEnvironment<T>() => new()
    {
        [RunGateApplication.HostAssemblyEnvironmentVariable] = typeof(T).Assembly.Location,
        [RunGateApplication.HostTypeEnvironmentVariable] = typeof(T).FullName
    };

    private static void AssertHostRun(RunResult run, string message) => Check(
        run.ExitCode == 0 && run.BoundedConfig is null && run.Errors.Count == 0 && run.Lifetime.RunCount == 1, message);

    private static void AssertFailure(RunResult run, string diagnostic) => Check(
        run.ExitCode == 1 && run.Errors.Count == 1 && run.Errors[0].Contains(diagnostic, StringComparison.OrdinalIgnoreCase) &&
        run.BoundedConfig is null && run.Lifetime.RunCount == 0,
        "host startup failure exits 1 with a useful diagnostic and no bounded fallback: " + diagnostic);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed record RunResult(int ExitCode, RecordingLifetime Lifetime, string? BoundedConfig, List<string> Errors);
}

// These fixtures exercise loading and lifetime ownership only. They do not
// implement or claim to implement any RunGate gameplay or transport service.
internal static class Fixture
{
    internal static readonly List<string> Events = [];
    internal static void Reset() => Events.Clear();
}

internal sealed class RecordingLifetime : IRunGateApplicationLifetime
{
    internal int RunCount { get; private set; }
    internal bool FailRun { get; init; }
    public void DisableImeForCurrentThread() => Fixture.Events.Add("ime");
    public void Initialize(string title, bool mainFormOnTaskBar) => Fixture.Events.Add("initialize");
    public void Run(Form mainForm)
    {
        if (FailRun) throw new InvalidOperationException("message loop failed");
        RunCount++;
        Fixture.Events.Add("run");
    }
}

internal sealed class TrackingForm(string eventPrefix) : Form
{
    private bool _disposed;
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed) { _disposed = true; Fixture.Events.Add(eventPrefix + "-dispose"); }
        base.Dispose(disposing);
    }
}

public sealed class WorkingHost : IRunGateDeploymentHost
{
    public WorkingHost() => Fixture.Events.Add("host-create");
    public Form CreateMainForm() { Fixture.Events.Add("form-create"); return new TrackingForm("host-form"); }
    public void Dispose() => Fixture.Events.Add("host-dispose");
}

public sealed class WrongContract { }
public abstract class AbstractHost : IRunGateDeploymentHost
{
    public abstract Form CreateMainForm();
    public void Dispose() { }
}
public sealed class NoDefaultConstructorHost(int value) : IRunGateDeploymentHost
{
    public Form CreateMainForm() => throw new InvalidOperationException(value.ToString());
    public void Dispose() { }
}
public sealed class MissingServiceHost : IRunGateDeploymentHost
{
    public MissingServiceHost() => throw new FileNotFoundException("Missing required RunGate service dependency Required.RunGate.Services.dll.", "Required.RunGate.Services.dll");
    public Form CreateMainForm() => throw new InvalidOperationException("must not be called");
    public void Dispose() { }
}
public sealed class NullFormHost : IRunGateDeploymentHost
{
    public Form CreateMainForm() => null!;
    public void Dispose() => Fixture.Events.Add("host-dispose");
}
public sealed class CreateFailureHost : IRunGateDeploymentHost
{
    public Form CreateMainForm() => throw new InvalidOperationException("DB socket service is not configured.");
    public void Dispose() => Fixture.Events.Add("host-dispose");
}
