using System.Collections.Concurrent;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var config = new SendSmsConfig { SignName = "default-sign", TemplateCodeBind = "bind-default", TemplateCodeCheck = "check-default" };
var iniHost = new FakeConfigHost
{
    KeyId = "default-id",
    KeySecret = "default-secret",
    Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["aliyun/KeyID"] = "stored-id",
        ["aliyun/SignName"] = "stored-sign",
        ["aliyun/VerifySendInterval"] = "75",
        ["aliyun/Endpoint"] = "obsolete",
        ["aliyun/Topic"] = "obsolete"
    }
};
SendSmsConfiguration.Load(iniHost, config);
Check(iniHost.OpenedPath == Path.Combine("test-app", "SendSMS.ini"), "INI path");
Check(iniHost.KeyId == "stored-id" && iniHost.KeySecret == "default-secret", "credential load/default");
Check(config.SignName == "stored-sign" && config.VerifySendInterval == 75, "configured values load");
Check(config.ResendVerifyCodeCount == 3 && config.VerifyCodeTimeOutTime == 120 && config.VerifyCodeErrorCount == 3, "numeric defaults");
Check(!iniHost.Values.ContainsKey("aliyun/Endpoint") && !iniHost.Values.ContainsKey("aliyun/Topic"), "obsolete keys removed");
Check(iniHost.Values["aliyun/TemplateCodeBind"] == "bind-default" && iniHost.Values["aliyun/VerifyCodeErrorCount"] == "3", "missing values written");

var runtime = new FakeRuntime();
var request = new FakeRequest();
var code = 234567;
await using (var worker = new AliyunSendSmsThread(config, runtime, request, () => code))
{
    runtime.AddPlayer("valid", new FakePlayer("+15550001", bound: false));
    runtime.AddPlayer("bound", new FakePlayer("+15550002", bound: true));
    runtime.AddPlayer("ghost", new FakePlayer("+15550003", ghost: true));
    runtime.AddPlayer("empty", new FakePlayer(string.Empty));

    worker.AddTask("valid", null);
    await runtime.WaitForPrompts(1);
    Check(request.LastTemplate == "bind-default", "unbound template selection");
    Check(request.LastParameters == "{\"code\":\"234567\"}", "SMS parameter JSON");
    var first = (FakePlayer)runtime.Players["valid"];
    Check(first.MobileVerifyCode == "234567" && first.MobileVerifyTick == 0x12345678 && first.PromptCount == 1, "success updates player and sends prompt");

    worker.AddTask("bound", null);
    await runtime.WaitForPrompts(2);
    Check(request.LastTemplate == "check-default", "bound template selection");

    worker.AddTask("ghost", null);
    worker.AddTask("empty", null);
    await Task.Delay(100);
    Check(runtime.Players["ghost"].PromptCount == 0 && runtime.Players["empty"].PromptCount == 0, "ghost/empty mobile skipped");

    request.Result = false;
    request.ErrorCode = "InvalidPhone";
    request.ErrorMessage = "invalid";
    runtime.AddPlayer("fail", new FakePlayer("+15550004"));
    worker.AddTask("fail", new object());
    await runtime.WaitForFailureScript();
    Check(runtime.FailureLabels.Single() == "@MobileVerifyCodeSendFail", "failure script callback");
    Check(runtime.ScriptGotoCountResets == 1, "script goto count reset");
    Check(runtime.Logs.Any(s => s.Contains("InvalidPhone", StringComparison.Ordinal)) && runtime.Logs.Contains("request-body"), "failure diagnostics");

    request.Result = false;
    runtime.FunctionNpcAvailable = false;
    runtime.AddPlayer("fail-without-function-npc", new FakePlayer("+15550006"));
    worker.AddTask("fail-without-function-npc", new object());
    await runtime.WaitForLogCount(4);
    Check(runtime.FailureLabels.Count == 1 && runtime.ScriptGotoCountResets == 1,
        "failure diagnostics remain while a missing global FunctionNPC skips script effects");

    runtime.AddPlayer("fail-without-npc", new FakePlayer("+15550005"));
    worker.AddTask("fail-without-npc", null);
    await Task.Delay(100);
    Check(runtime.FailureLabels.Count == 1, "failure script only runs when NPC is present");
}

Console.WriteLine("Aliyun SMS worker/config compatibility checks passed.");

sealed class FakeConfigHost : ISendSmsConfigurationHost
{
    public string ApplicationDirectory { get; } = "test-app";
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string? OpenedPath { get; private set; }
    public Dictionary<string, string> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public ISendSmsIniFile OpenIni(string path) { OpenedPath = path; return new FakeIni(Values); }
}

sealed class FakeIni(Dictionary<string, string> values) : ISendSmsIniFile
{
    public bool ValueExists(string section, string key) => values.ContainsKey(section + "/" + key);
    public string ReadString(string section, string key, string defaultValue) => values.GetValueOrDefault(section + "/" + key, defaultValue);
    public int ReadInteger(string section, string key, int defaultValue) => int.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public void WriteString(string section, string key, string value) => values[section + "/" + key] = value;
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void DeleteKey(string section, string key) => values.Remove(section + "/" + key);
    public void Dispose() { }
}

sealed class FakeRequest : ISendSmsRequest
{
    public string SignName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string RequestDescription => "request-body";
    public bool Result { get; set; } = true;
    public string ErrorCode { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string? LastTemplate { get; private set; }
    public string? LastParameters { get; private set; }
    public bool Request(string mobileNumber, string templateParameters, out string errorCode, out string errorMessage)
    {
        LastTemplate = TemplateCode;
        LastParameters = templateParameters;
        errorCode = ErrorCode;
        errorMessage = ErrorMessage;
        return Result;
    }
}

sealed class FakePlayer(string mobileNumber, bool ghost = false, bool bound = false) : ISendSmsPlayer
{
    public bool IsGhost { get; } = ghost;
    public string MobileNumber { get; } = mobileNumber;
    public bool MobileBound { get; } = bound;
    public string MobileVerifyCode { get; set; } = string.Empty;
    public uint MobileVerifyTick { get; set; }
    public int PromptCount { get; private set; }
    public void SendVerifyCodePrompt() => PromptCount++;
}

sealed class FakeRuntime : ISendSmsRuntime
{
    private readonly TaskCompletionSource _promptSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _failureSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ConcurrentDictionary<string, FakePlayer> Players { get; } = new(StringComparer.Ordinal);
    public ConcurrentQueue<string> Logs { get; } = new();
    public ConcurrentQueue<string> FailureLabels { get; } = new();
    public bool FunctionNpcAvailable { get; set; } = true;
    public int ScriptGotoCountResets { get; private set; }
    public void AddPlayer(string id, FakePlayer player) => Players[id] = player;
    public ISendSmsPlayer? GetPlayObject(object player) => Players.GetValueOrDefault((string)player);
    public uint GetTickCount() => 0x12345678;
    public void Log(string message) => Logs.Enqueue(message);
    public void ResetScriptGotoCount(ISendSmsPlayer player) => ScriptGotoCountResets++;
    public void RunSendFailureScript(ISendSmsPlayer player, string label) { FailureLabels.Enqueue(label); _failureSignal.TrySetResult(); }
    public async Task WaitForPrompts(int count)
    {
        while (Players.Values.Sum(x => x.PromptCount) < count) await Task.Delay(10);
    }
    public async Task WaitForLogCount(int count)
    {
        while (Logs.Count < count) await Task.Delay(10);
    }
    public Task WaitForFailureScript() => _failureSignal.Task.WaitAsync(TimeSpan.FromSeconds(3));
}
