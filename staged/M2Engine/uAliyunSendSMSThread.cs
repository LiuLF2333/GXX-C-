using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Configuration loaded from SendSMS.ini's [aliyun] section.</summary>
public sealed class SendSmsConfig
{
    public string SignName { get; set; } = string.Empty;
    public string TemplateCodeBind { get; set; } = string.Empty;
    public string TemplateCodeCheck { get; set; } = string.Empty;
    public int ResendVerifyCodeCount { get; set; } = 3;
    public int VerifySendInterval { get; set; } = 60;
    public int VerifyCodeTimeOutTime { get; set; } = 120;
    public int VerifyCodeErrorCount { get; set; } = 3;
}

/// <summary>INI operations needed by the Delphi-compatible SMS configuration loader.</summary>
public interface ISendSmsIniFile : IDisposable
{
    bool ValueExists(string section, string key);
    string ReadString(string section, string key, string defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void DeleteKey(string section, string key);
}

public interface ISendSmsConfigurationHost
{
    string ApplicationDirectory { get; }
    ISendSmsIniFile OpenIni(string path);
    string KeyId { get; set; }
    string KeySecret { get; set; }
}

/// <summary>
/// Reads/writes [aliyun] values, deleting the obsolete Endpoint and Topic keys.
/// Missing values are initialized from the current in-memory defaults; existing
/// values replace those defaults, matching LoadSendSMSConfig in Delphi.
/// </summary>
public static class SendSmsConfiguration
{
    public static string GetConfigurationPath(ISendSmsConfigurationHost host) =>
        Path.Combine(host.ApplicationDirectory, "SendSMS.ini");

    public static void Load(ISendSmsConfigurationHost host, SendSmsConfig config)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(config);

        using var ini = host.OpenIni(GetConfigurationPath(host));
        const string section = "aliyun";
        ini.DeleteKey(section, "Endpoint");
        ini.DeleteKey(section, "Topic");

        host.KeyId = LoadString(ini, section, "KeyID", host.KeyId);
        host.KeySecret = LoadString(ini, section, "KeySecret", host.KeySecret);
        config.SignName = LoadString(ini, section, "SignName", config.SignName);
        config.TemplateCodeBind = LoadString(ini, section, "TemplateCodeBind", config.TemplateCodeBind);
        config.TemplateCodeCheck = LoadString(ini, section, "TemplateCodeCheck", config.TemplateCodeCheck);
        config.ResendVerifyCodeCount = LoadInteger(ini, section, "ResendVerifyCodeCount", config.ResendVerifyCodeCount);
        config.VerifySendInterval = LoadInteger(ini, section, "VerifySendInterval", config.VerifySendInterval);
        config.VerifyCodeTimeOutTime = LoadInteger(ini, section, "VerifyCodeTimeOutTime", config.VerifyCodeTimeOutTime);
        config.VerifyCodeErrorCount = LoadInteger(ini, section, "VerifyCodeErrorCount", config.VerifyCodeErrorCount);
    }

    private static string LoadString(ISendSmsIniFile ini, string section, string key, string value)
    {
        if (!ini.ValueExists(section, key)) ini.WriteString(section, key, value);
        else value = ini.ReadString(section, key, value);
        return value;
    }

    private static int LoadInteger(ISendSmsIniFile ini, string section, string key, int value)
    {
        if (!ini.ValueExists(section, key)) ini.WriteInteger(section, key, value);
        else value = ini.ReadInteger(section, key, value);
        return value;
    }
}

/// <summary>One queued request retains the player and optional NPC handles.</summary>
public readonly record struct SendSmsTask(object? Player, object? Npc);

/// <summary>Player-facing fields/actions accessed by the SMS worker.</summary>
public interface ISendSmsPlayer
{
    bool IsGhost { get; }
    string MobileNumber { get; }
    bool MobileBound { get; }
    string MobileVerifyCode { get; set; }
    uint MobileVerifyTick { get; set; }
    void SendVerifyCodePrompt();
}

/// <summary>Aliyun SDK boundary corresponding to TSendSmsRequest.</summary>
public interface ISendSmsRequest
{
    string SignName { get; set; }
    string TemplateCode { get; set; }
    string RequestDescription { get; }
    bool Request(string mobileNumber, string templateParameters, out string errorCode, out string errorMessage);
}

/// <summary>Game-engine and logging callbacks used by the worker thread.</summary>
public interface ISendSmsRuntime
{
    ISendSmsPlayer? GetPlayObject(object player);
    bool FunctionNpcAvailable { get; }
    uint GetTickCount();
    void Log(string message);
    void ResetScriptGotoCount(ISendSmsPlayer player);
    void RunSendFailureScript(ISendSmsPlayer player, string label);
}

internal interface ISendSmsWorkerEvent : IDisposable
{
    Task WaitAsync();
    void Set();
}

/// <summary>
/// Single-consumer, event-driven SMS worker. Each wake processes one item and
/// signals itself again, preserving the original FIFO task-loop behavior.
/// </summary>
public sealed class AliyunSendSmsThread : IAsyncDisposable
{
    private readonly object _taskLock = new();
    private readonly Queue<SendSmsTask> _tasks = new();
    private readonly ISendSmsWorkerEvent _event;
    private readonly ISendSmsRuntime _runtime;
    private readonly ISendSmsRequest _request;
    private readonly SendSmsConfig _config;
    private readonly Func<int> _nextVerificationCode;
    private readonly Task _worker;
    private volatile bool _inExecuteLoop;
    private volatile bool _terminated;

    public AliyunSendSmsThread(
        SendSmsConfig config,
        ISendSmsRuntime runtime,
        ISendSmsRequest request,
        Func<int>? nextVerificationCode = null)
        : this(config, runtime, request, nextVerificationCode, new SemaphoreSmsWorkerEvent())
    {
    }

    internal AliyunSendSmsThread(
        SendSmsConfig config,
        ISendSmsRuntime runtime,
        ISendSmsRequest request,
        Func<int>? nextVerificationCode,
        ISendSmsWorkerEvent workerEvent)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _event = workerEvent ?? throw new ArgumentNullException(nameof(workerEvent));
        _request.SignName = config.SignName;
        _nextVerificationCode = nextVerificationCode ?? (() => Random.Shared.Next(100000, 1000000));
        _worker = Task.Run(ExecuteAsync);
    }

    /// <summary>True outside the active dequeue/request section, like the Delphi property.</summary>
    public bool Sleeping => !_inExecuteLoop;

    public int PendingCount
    {
        get { lock (_taskLock) return _tasks.Count; }
    }

    public void AddTask(object? player, object? npc)
    {
        lock (_taskLock)
        {
            ObjectDisposedException.ThrowIf(_terminated, this);
            _tasks.Enqueue(new SendSmsTask(player, npc));
        }

        if (Sleeping) TriggerEvent();
    }

    public void TriggerEvent()
    {
        if (_terminated) return;
        _event.Set();
    }

    /// <summary>Requests shutdown and wakes a worker currently awaiting work.</summary>
    public void Terminate()
    {
        _terminated = true;
        _event.Set();
    }

    public async ValueTask DisposeAsync()
    {
        Terminate();
        await _worker.ConfigureAwait(false);
        lock (_taskLock) _tasks.Clear();
        _event.Dispose();
    }

    private async Task ExecuteAsync()
    {
        while (!_terminated)
        {
            // Delphi checks Terminated before waiting, then always completes
            // the iteration whose wait was released by Terminate.
            await _event.WaitAsync().ConfigureAwait(false);
            _inExecuteLoop = true;
            try { ProcessOneTask(); }
            finally { _inExecuteLoop = false; }
        }
    }

    private void ProcessOneTask()
    {
        SendSmsTask task;
        lock (_taskLock)
        {
            if (_tasks.Count == 0) return;
            task = _tasks.Dequeue();
        }

        // The Delphi loop returns before its try/finally for a null player.
        if (task.Player is null) return;

        try
        {
            var player = _runtime.GetPlayObject(task.Player);
            if (player is null || player.IsGhost || player.MobileNumber.Length == 0) return;

            var code = _nextVerificationCode();
            if (code is < 100000 or > 999999)
                throw new InvalidOperationException("Verification code source must return a six-digit integer.");
            var verifyCode = code.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _request.TemplateCode = player.MobileBound ? _config.TemplateCodeCheck : _config.TemplateCodeBind;

            if (_request.Request(player.MobileNumber, "{\"code\":\"" + verifyCode + "\"}", out var errorCode, out var errorMessage))
            {
                player.MobileVerifyCode = verifyCode;
                player.MobileVerifyTick = _runtime.GetTickCount();
                player.SendVerifyCodePrompt();
            }
            else if (task.Npc is not null)
            {
                _runtime.Log($"发送短信失败, SignName: {_request.SignName}; TemplateCode: {_request.TemplateCode}; MobilePhone: {player.MobileNumber}; 错误代码: {errorCode}; 错误原因: {errorMessage}");
                _runtime.Log(_request.RequestDescription);
                if (_runtime.FunctionNpcAvailable)
                {
                    _runtime.ResetScriptGotoCount(player);
                    _runtime.RunSendFailureScript(player, "@MobileVerifyCodeSendFail");
                }
            }
        }
        finally
        {
            // Matches the Delphi worker's self-trigger, including early returns
            // after the player has been resolved.
            _event.Set();
        }
    }

    private sealed class SemaphoreSmsWorkerEvent : ISendSmsWorkerEvent
    {
        private readonly SemaphoreSlim _semaphore = new(0, 1);

        public Task WaitAsync() => _semaphore.WaitAsync();

        public void Set()
        {
            try { _semaphore.Release(); }
            catch (SemaphoreFullException) { }
        }

        public void Dispose() => _semaphore.Dispose();
    }
}
