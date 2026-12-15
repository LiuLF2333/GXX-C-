// C# port of Client-HGE/DxComponent/AsphyreTimer.pas (AsphyreTimer 3.1).
// The fixed-point accumulator, idle hook semantics, sample cadence and unsigned
// GetTickCount wrap are preserved. The host adapter isolates VCL and WinMM APIs.
using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHGE.DxComponent;

public enum TPerformancePrecision
{
    Low,
    High
}

public delegate void AsphyreIdleCallback(object? sender, ref bool done);

public interface IAsphyreTimerHost
{
    long PerformanceFrequency { get; }
    bool TryGetPerformanceCounter(out long counter);
    uint GetTickCount();
    void SleepEx(uint milliseconds, bool alertable);
    void BeginPeriod(uint milliseconds);
    AsphyreIdleCallback? IdleCallback { get; set; }
}

/// <summary>High-resolution idle-driven timer with Delphi-compatible 12:20 fixed-point processing.</summary>
public sealed class TAsphyreTimer
{
    public const int FixedHigh = 0x100000;
    public const int DeltaLimit = 32 * FixedHigh;

    private readonly IAsphyreTimerHost _host;
    private int _maxFps;
    private double _speed;
    private int _frameRate;
    private TPerformancePrecision _precision;
    private uint _prevTime;
    private long _prevTime64;
    private int _latencyFp;
    private int _deltaFp;
    private long _highFreq;
    private int _minLatency;
    private int _speedLatency;
    private int _fixedDelta;
    private int _sampleLatency;
    private int _sampleIndex;
    private bool _processed;
    private bool _idleDone = true;
    private bool _hookInstalled;

    public TAsphyreTimer(IAsphyreTimerHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Speed = 60.0;
        MaxFPS = 100;

        _highFreq = host.PerformanceFrequency;
        if (_highFreq > 0 && host.TryGetPerformanceCounter(out _prevTime64))
        {
            _precision = TPerformancePrecision.High;
        }
        else
        {
            _precision = TPerformancePrecision.Low;
            _prevTime = host.GetTickCount();
        }

        host.IdleCallback = AppIdle;
        _hookInstalled = true;
        host.BeginPeriod(1);
    }

    public event Action<TAsphyreTimer>? OnTimer;
    public event Action<TAsphyreTimer>? OnProcess;

    public int MaxFPS
    {
        get => _maxFps;
        set
        {
            _maxFps = value < 1 ? 1 : value;
            _minLatency = RoundToInt(FixedHigh * 1000.0 / _maxFps);
        }
    }

    public double Speed
    {
        get => _speed;
        set
        {
            _speed = value < 1.0 ? 1.0 : value;
            _speedLatency = RoundToInt(FixedHigh * 1000.0 / _speed);
        }
    }

    /// <summary>Whether simulation/render callbacks are allowed; independent of Start/Stop idle-hook control.</summary>
    public bool Enabled { get; set; }
    public bool IdleDone { get => _idleDone; set => _idleDone = value; }
    public TPerformancePrecision Precision => _precision;
    public int FrameRate => _frameRate;
    public double Delta => (double)_deltaFp / FixedHigh;
    public double Latency => (double)_latencyFp / FixedHigh;
    public int FixedDelta => _fixedDelta;
    public int DeltaFixed => _deltaFp;
    public int LatencyFixed => _latencyFp;
    public bool IsHookInstalled => _hookInstalled;

    /// <summary>Matches Delphi Start: suspend automatic Application.OnIdle callbacks without disabling the timer.</summary>
    public void Start()
    {
        _host.IdleCallback = null;
        _hookInstalled = false;
    }

    /// <summary>Matches Delphi Stop: restore the Application.OnIdle callback.</summary>
    public void Stop()
    {
        _host.IdleCallback = AppIdle;
        _hookInstalled = true;
    }

    public void OnIdle()
    {
        DoTimerEvent();
    }

    public void Process()
    {
        _processed = true;
        int amount = _fixedDelta / FixedHigh;
        if (amount < 1) return;

        var callback = OnProcess;
        if (callback is not null)
            for (int i = 0; i < amount; i++) callback(this);

        _fixedDelta &= FixedHigh - 1;
    }

    public void Reset()
    {
        _fixedDelta = 0;
        _deltaFp = 0;
        _ = RetrieveLatency();
    }

    /// <summary>Retrieves elapsed time in 12:20 fixed-point units; low precision uses modulo-2^32 tick subtraction.</summary>
    public int RetrieveLatency()
    {
        if (_precision == TPerformancePrecision.High)
        {
            if (!_host.TryGetPerformanceCounter(out long current)) return 0;
            long scaled = unchecked(unchecked(current - _prevTime64) * FixedHigh * 1000L);
            long elapsed = scaled / _highFreq;
            _prevTime64 = current;
            return unchecked((int)elapsed);
        }

        uint tick = _host.GetTickCount();
        uint elapsedMs = unchecked(tick - _prevTime);
        long fixedElapsed = (long)elapsedMs * FixedHigh;
        _prevTime = tick;
        return unchecked((int)fixedElapsed);
    }

    private void AppIdle(object? sender, ref bool done)
    {
        done = _idleDone;
        DoTimerEvent();
    }

    private void DoTimerEvent()
    {
        _latencyFp = RetrieveLatency();
        if (!Enabled)
        {
            _host.SleepEx(5, alertable: true);
            return;
        }

        int waitAmount = 0;
        if (_latencyFp < _minLatency)
        {
            waitAmount = (_minLatency - _latencyFp) / FixedHigh;
            if (waitAmount < 0) waitAmount = 10;
            _host.SleepEx(unchecked((uint)waitAmount), alertable: true);
        }

        long delta = ((long)_latencyFp * FixedHigh) / _speedLatency;
        _deltaFp = unchecked((int)delta);
        if (_deltaFp > DeltaLimit) _deltaFp = DeltaLimit;

        _sampleLatency = unchecked(_sampleLatency + _latencyFp + waitAmount * FixedHigh);
        int sampleMax = _latencyFp <= 0
            ? 4
            : unchecked((int)(((long)FixedHigh * 1000) / _latencyFp));

        _sampleIndex = unchecked(_sampleIndex + 1);
        if (_sampleIndex >= sampleMax)
        {
            long rate = ((long)_sampleIndex * FixedHigh * 1000) / _sampleLatency;
            _frameRate = unchecked((int)rate);
            _sampleLatency = 0;
            _sampleIndex = 0;
        }

        if (_processed)
        {
            _fixedDelta = unchecked(_fixedDelta + _deltaFp);
            _processed = false;
        }

        OnTimer?.Invoke(this);
    }

    private static int RoundToInt(double value)
    {
        // Delphi Round and Math.Round both use midpoint-to-even rounding.
        return checked((int)Math.Round(value, MidpointRounding.ToEven));
    }

    // The original Delphi unit has a process-global singleton and a constructor-time
    // WinMM timeBeginPeriod(1). This managed port leaves host lifetime cleanup explicit
    // rather than silently restoring global VCL/WinMM state behind the adapter.
    public static IAsphyreTimerHost CreateWindowsHost() => new WindowsAsphyreTimerHost();
}

/// <summary>Native implementation for a Windows application; tests should inject their own clock.</summary>
public sealed class WindowsAsphyreTimerHost : IAsphyreTimerHost
{
    public long PerformanceFrequency
    {
        get => QueryPerformanceFrequency(out long value) ? value : 0;
    }

    public AsphyreIdleCallback? IdleCallback { get; set; }
    public bool TryGetPerformanceCounter(out long counter) => QueryPerformanceCounter(out counter);
    public uint GetTickCount() => unchecked((uint)Environment.TickCount);
    public void SleepEx(uint milliseconds, bool alertable) => _ = NativeSleepEx(milliseconds, alertable);
    public void BeginPeriod(uint milliseconds) => _ = TimeBeginPeriod(milliseconds);

    [DllImport("kernel32.dll", EntryPoint = "QueryPerformanceFrequency", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryPerformanceFrequency(out long frequency);

    [DllImport("kernel32.dll", EntryPoint = "QueryPerformanceCounter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryPerformanceCounter(out long counter);

    [DllImport("kernel32.dll", EntryPoint = "SleepEx")]
    private static extern uint NativeSleepEx(uint milliseconds, [MarshalAs(UnmanagedType.Bool)] bool alertable);

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);
}
