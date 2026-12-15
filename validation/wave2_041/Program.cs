using GameOfGeeM2.CSharp.ClientHGE.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var low = new FakeTimerHost { Tick = 0xFFFFFFF0 };
var timer = new TAsphyreTimer(low);
Check(timer.Precision == TPerformancePrecision.Low, "fallback precision");
Check(low.BeginPeriodCalls == 1 && low.BeginPeriodValue == 1, "timeBeginPeriod initialization");
Check(timer.Speed == 60 && timer.MaxFPS == 100 && timer.IdleDone, "defaults");
Check(low.IdleCallback is not null && timer.IsHookInstalled, "idle hook installed");

low.Tick = 0x00000010;
int lowLatency = timer.RetrieveLatency();
Check(lowLatency == unchecked((int)(32u * (uint)TAsphyreTimer.FixedHigh)), "32-bit tick wrap subtraction");

timer.Speed = 0;
timer.MaxFPS = 0;
Check(timer.Speed == 1.0 && timer.MaxFPS == 1, "speed and fps clamp");
timer.Speed = 60;
timer.MaxFPS = 100;

int timerCalls = 0;
int processCalls = 0;
timer.OnTimer += _ => timerCalls++;
timer.OnProcess += _ => processCalls++;
timer.Enabled = false;
low.Tick += 16;
timer.OnIdle();
Check(timerCalls == 0 && low.SleepCalls.Last() == (5u, true), "disabled wait path");

timer.Enabled = true;
low.Tick += 16;
int enabledSleepCount = low.SleepCalls.Count;
timer.OnIdle();
Check(timerCalls == 1 && timer.Latency > 0 && timer.Delta > 0, "enabled timer callback");
Check(low.SleepCalls.Count == enabledSleepCount, "no FPS sleep when measured latency exceeds minimum");

timer.Process(); // sets the source Processed flag, no complete frame is queued yet.
low.Tick += 16;
timer.OnIdle();
Check(timer.FixedDelta > 0, "fixed delta queued after prior Process call");
timer.Process();
Check(processCalls == 0, "fractional fixed step does not call process callback");
low.Tick += 16;
timer.OnIdle();
timer.Process();
Check(processCalls == 1 && timer.FixedDelta < TAsphyreTimer.FixedHigh, "whole step processed and fraction retained");

// Exercise the fixed-point accumulator and prove callback count follows whole units only.
var processHost = new FakeTimerHost { Tick = 0, UseHighPrecision = true, Frequency = 1_000_000, Counter = 0 };
var fixedTimer = new TAsphyreTimer(processHost) { Enabled = true, MaxFPS = 1, Speed = 60 };
int fixedCalls = 0;
fixedTimer.OnProcess += _ => fixedCalls++;
processHost.Counter += 20_000;
fixedTimer.OnIdle();
Check(fixedTimer.Delta > 1.0, "high precision scale and delta");
fixedTimer.Process();
Check(fixedCalls == 0, "no whole fixed step before accumulation");
processHost.Counter += 40_000;
fixedTimer.OnIdle();
Check(fixedTimer.FixedDelta > 2 * TAsphyreTimer.FixedHigh, "fixed step accumulation");
fixedTimer.Process();
Check(fixedCalls == 2, "two whole fixed steps processed");
Check(fixedTimer.FixedDelta >= 0 && fixedTimer.FixedDelta < TAsphyreTimer.FixedHigh, "fractional remainder kept");

var waitHost = new FakeTimerHost { Tick = 0 };
var waitTimer = new TAsphyreTimer(waitHost) { Enabled = true, MaxFPS = 100 };
waitHost.Tick = 1; // measured latency is 1ms; the remaining ~9ms is floored to integer units.
waitTimer.OnIdle();
Check(waitHost.SleepCalls.Last() == (9u, true), "maximum FPS wait amount truncates fractional milliseconds");

var deltaLimitHost = new FakeTimerHost { Tick = 0, UseHighPrecision = true, Frequency = 1000, Counter = 0 };
var deltaLimitTimer = new TAsphyreTimer(deltaLimitHost) { Enabled = true, MaxFPS = 1, Speed = 60 };
deltaLimitHost.Counter = 1000;
deltaLimitTimer.OnIdle();
Check(deltaLimitTimer.DeltaFixed == TAsphyreTimer.DeltaLimit, "delta cap at an extreme measured interval");

var idleHost = new FakeTimerHost { Tick = 0 };
var idleTimer = new TAsphyreTimer(idleHost);
idleTimer.IdleDone = false;
bool done = true;
idleHost.IdleCallback!(null, ref done);
Check(!done, "idle callback done flag");
idleTimer.Start();
Check(idleHost.IdleCallback is null && !idleTimer.IsHookInstalled, "Start detaches idle callback");
idleTimer.Stop();
Check(idleHost.IdleCallback is not null && idleTimer.IsHookInstalled, "Stop restores idle callback");

timer.Reset();
Check(timer.FixedDelta == 0 && timer.DeltaFixed == 0, "reset clears delta accumulator");
Console.WriteLine("AsphyreTimer compatibility checks passed.");

sealed class FakeTimerHost : IAsphyreTimerHost
{
    public uint Tick { get; set; }
    public bool UseHighPrecision { get; set; }
    public long Frequency { get; set; }
    public long Counter { get; set; }
    public int BeginPeriodCalls { get; private set; }
    public uint BeginPeriodValue { get; private set; }
    public List<(uint Milliseconds, bool Alertable)> SleepCalls { get; } = new();
    public long PerformanceFrequency => UseHighPrecision ? Frequency : 0;
    public AsphyreIdleCallback? IdleCallback { get; set; }
    public bool TryGetPerformanceCounter(out long counter) { counter = Counter; return UseHighPrecision; }
    public uint GetTickCount() => Tick;
    public void SleepEx(uint milliseconds, bool alertable) => SleepCalls.Add((milliseconds, alertable));
    public void BeginPeriod(uint milliseconds) { BeginPeriodCalls++; BeginPeriodValue = milliseconds; }
}
