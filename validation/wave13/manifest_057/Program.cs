using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = AppContext.BaseDirectory;
using JsonDocument assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "057");
var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    [@"M2Engine\LuaScript\LuaScript.pas"] = @"CSharpPort\staged\M2Engine\LuaScript\LuaScript.cs",
    [@"M2Engine\M2DataCommon.pas"] = @"CSharpPort\staged\M2Engine\M2DataCommon.cs",
    [@"M2Engine\M2Definition.pas"] = @"CSharpPort\staged\M2Engine\M2Definition.cs",
    [@"M2Engine\M2Locker.pas"] = @"CSharpPort\staged\M2Engine\M2Locker.cs",
    [@"M2Engine\M2Share.pas"] = @"CSharpPort\staged\M2Engine\M2Share.cs"
};
JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
Check(files.Length == expectedMappings.Count, "task 057 contains exactly five Pascal sources");
foreach (JsonElement file in files)
{
    string source = file.GetProperty("source").GetString()!;
    string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
    Check(expectedMappings.TryGetValue(source, out string? expected) && candidate == expected,
        $"manifest mapping is exact for {source}");
    Check(File.Exists(Path.Combine(root, Path.GetFileName(source))), $"Pascal source is present for {source}");
}

string luaPas = File.ReadAllText(Path.Combine(root, "LuaScript.pas"));
Check(luaPas.Contains("FLua.RegisterLuaMethod('print'", StringComparison.Ordinal) &&
      luaPas.Contains("FLua.LuaPath := g_Config.sEnvirDir + 'LuaScript\\?.lua'", StringComparison.Ordinal),
    "Lua source registration and search path contracts are present");
var luaHost = new FakeLuaHost();
using (var script = new TLuaScript(luaHost))
{
    Check(luaHost.Runtime.Startup.SequenceEqual(new[] { "register:print", "register:event", "register:actor", @"execute:E:\M2\LuaScript\main.lua" }),
        "Lua runtime startup order");
    var callback = luaHost.Runtime.Callback!;
    var state = new FakeLuaState(17, true, "héllo");
    Check(callback(state) == 0 && luaHost.Messages.Single() == "17\tTrue\théllo", "Lua print callback formatting");
    state = new FakeLuaState("bad") { ReturnNull = true };
    Check(callback(state) == 777 && state.LastError == "\"tostring\" must return a string to \"print\"", "Lua print conversion error");
}

string dataPas = File.ReadAllText(Path.Combine(root, "M2DataCommon.pas"));
Check(dataPas.Contains("STORAGEEX_ITEM_TYPE = 0", StringComparison.Ordinal) &&
      dataPas.Contains("AUCTION_ITEM_TYPE = 5", StringComparison.Ordinal), "M2DataCommon type constants");
var shop = new TUserShop { sShopName = PascalShortString14.FromString("shop", Encoding.ASCII), sMasterName = PascalShortString14.FromString("master", Encoding.ASCII) };
var shopList = new TUserShopList();
shopList.Add(shop);
shop.sShopName.Bytes![1] = (byte)'X';
Check(shopList[0]!.Value.sShopName.Bytes![1] == (byte)'s', "shop list owns copied ShortString bytes");
var item = new TUserShopItem
{
    UserItem = new TUserItem { Name = [1], CustomProperty = new TUserItemProperty { Properties = [new TCustomProperty { Values = [1] }] } },
    sBuyName = PascalShortString14.FromString("buyer", Encoding.ASCII)
};
var itemList = new TUserShopItemList();
itemList.Add(item);
item.UserItem.Name![0] = 9;
item.sBuyName.Bytes![1] = (byte)'X';
Check(itemList[0]!.Value.UserItem.Name![0] == 1 && itemList[0]!.Value.sBuyName.Bytes![1] == (byte)'b', "shop item list deep copies record payload");

string definitionPas = File.ReadAllText(Path.Combine(root, "M2Definition.pas"));
Check(definitionPas.Contains("TKeyItemList = class", StringComparison.Ordinal) && definitionPas.Contains("TStringListEx = class", StringComparison.Ordinal), "M2Definition collection declarations");
Check(Marshal.SizeOf<TVarInfo>() == 2 && Marshal.OffsetOf<TQuestInfo>(nameof(TQuestInfo.nRandRage)).ToInt32() == 4,
    "M2Definition packed and aligned record layouts");
var keyItems = new TKeyItemList();
keyItems.Add(20, 200); keyItems.Add(10, 100); keyItems.Add(20, 999);
Check(keyItems.Count == 2 && keyItems.GetItemByKey(10) == 100, "M2Definition sorted duplicate policy");
using var bom = new MemoryStream(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("第一\r\n第二\n")).ToArray());
var lines = new TStringListEx(); lines.LoadFromStream(bom);
Check(lines.SequenceEqual(new[] { "第一", "第二" }), "M2Definition UTF-8 BOM line loading");

string lockerPas = File.ReadAllText(Path.Combine(root, "M2Locker.pas"));
Check(lockerPas.Contains("function BeginRead", StringComparison.Ordinal) && lockerPas.Contains("CurrentReference + 2", StringComparison.Ordinal), "M2Locker packed reader contract");
int packed = 0;
Check(M2Locker.BeginRead(ref packed, TimeSpan.FromMilliseconds(30)) && packed == 2, "M2Locker reader acquisition");
Check(!M2Locker.BeginWrite(ref packed, TimeSpan.FromMilliseconds(10)) && packed == 2, "M2Locker writer waits for reader");
M2Locker.EndRead(ref packed);
Check(packed == 0 && M2Locker.BeginWrite(ref packed, TimeSpan.FromMilliseconds(30)), "M2Locker release and writer acquisition");
M2Locker.EndWrite(ref packed);

string sharePas = File.ReadAllText(Path.Combine(root, "M2Share.pas"));
Check(sharePas.Contains("function GetPointDistance", StringComparison.Ordinal) && sharePas.Contains("function ExtractVar", StringComparison.Ordinal), "M2Share helper declarations");
Check(M2ShareHelpers.GetExtendedVersionNumber(2024010120) == (2000000000, 24010120), "M2Share extended version decomposition");
Check(M2ShareHelpers.GetNextDirection(0, 0, 1, 0) == 2 && M2ShareHelpers.GetPreviousDirection(0) == 7, "M2Share direction helpers");
Check(M2ShareHelpers.GetPointDistance(2, 4, 2, 9) == 5, "M2Share point distance");
Check(M2ShareHelpers.GetVariableNumber(" p12 ") == 12 && M2ShareHelpers.GetVariableNumber("N$1") == -1, "M2Share variable parsing");
Check(M2ShareHelpers.GetVariableNumber("P--1") == -1, "M2Share rejects repeated minus signs");
Check(M2ShareHelpers.GetVariableNumber("P++1") == -1, "M2Share rejects repeated plus signs");
char name = '\0'; int index = -1;
Check(M2ShareHelpers.TryExtractVariable("u499", ref name, ref index) && name == 'U' && index == 499, "M2Share ExtractVar private range");
name = '\0'; index = -1;
Check(!M2ShareHelpers.TryExtractVariable("P--1", ref name, ref index), "M2Share ExtractVar rejects repeated minus signs");

Console.WriteLine("Wave13 manifest 057 M2Engine mapping and source-contract checks passed.");

sealed class FakeLuaHost : ILuaScriptHost
{
    public string EnvironmentDirectory => @"E:\M2\";
    public FakeLuaRuntime Runtime { get; } = new();
    public List<string> Messages { get; } = [];
    public ILuaScriptRuntime CreateLuaRuntime() => Runtime;
    public void MainOutMessage(string message) => Messages.Add(message);
}

sealed class FakeLuaRuntime : ILuaScriptRuntime
{
    public object LuaState { get; } = new();
    public string LuaPath { get; set; } = string.Empty;
    public List<string> Startup { get; } = [];
    public LuaNativeCallback? Callback { get; private set; }
    public void RegisterLuaMethod(string name, LuaNativeCallback callback) { Startup.Add("register:" + name); Callback = callback; }
    public void RegisterLuaEvent(object luaState) => Startup.Add("register:event");
    public void RegisterLuaActor(object luaState) => Startup.Add("register:actor");
    public void ExecuteFile(string path) => Startup.Add("execute:" + path);
    public int GetTop(object luaState) => 0;
    public string TypeName(object luaState, int type) => "";
    public int TypeAt(object luaState, int index) => 0;
    public string? ToStringAt(object luaState, int index) => null;
    public void Dispose() { }
}

sealed class FakeLuaState(params object?[] arguments) : ILuaCallbackState
{
    private readonly List<object?> stack = arguments.ToList();
    public bool ReturnNull { get; init; }
    public string? LastError { get; private set; }
    public int ArgumentCount => arguments.Length;
    public void PushGlobal(string name) => stack.Add(name == "tostring" ? "tostring" : throw new InvalidOperationException(name));
    public void PushValue(int index) => stack.Add(stack[index > 0 ? index - 1 : stack.Count + index]);
    public void Call(int argumentCount, int resultCount)
    {
        object? value = stack[^1];
        stack.RemoveRange(stack.Count - 2, 2);
        stack.Add(ReturnNull ? null : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
    }
    public string? ToStringAt(int index) => stack[index > 0 ? index - 1 : stack.Count + index] as string;
    public void Pop(int count) => stack.RemoveRange(stack.Count - count, count);
    public int RaiseError(string message) { LastError = message; return 777; }
}
