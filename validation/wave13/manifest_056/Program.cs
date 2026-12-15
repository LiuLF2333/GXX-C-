using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.LuaScript;

string repoRoot = FindRepoRoot(AppContext.BaseDirectory);
CheckManifestAssignment(repoRoot);
CheckSourceAnchors();
CheckCList();
CheckLocalDbSchema();
CheckLuaActor();
CheckLuaEvent();

Console.WriteLine("manifest_056 Release checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckManifestAssignment(string root)
{
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "056");

    var actual = task.GetProperty("files").EnumerateArray()
        .Select(file => (
            Source: file.GetProperty("source").GetString()!.Replace('\\', '/'),
            Candidates: file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(candidate => candidate.GetString()!.Replace('\\', '/')).ToArray()))
        .ToArray();
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine/JClasses.pas"] = "CSharpPort/staged/M2Engine/JClasses.cs",
        ["M2Engine/LocalDB.pas"] = "CSharpPort/staged/M2Engine/LocalDB.cs",
        ["M2Engine/LuaScript/LuaActor.pas"] = "CSharpPort/staged/M2Engine/LuaScript/LuaActor.cs",
        ["M2Engine/LuaScript/LuaEvent.pas"] = "CSharpPort/staged/M2Engine/LuaScript/LuaEvent.cs"
    };
    Check(actual.Length == expected.Count + 1, "task 056 source inventory has four candidates and one source-only item");
    foreach ((string source, string[] candidates) in actual)
    {
        if (expected.TryGetValue(source, out string? candidate))
            Check(candidates.SequenceEqual([candidate]), $"audit candidate mapping for {source}");
        else
            Check(source == "M2Engine/LocalDB 整理但有问题.pas" && candidates.Length == 0,
                $"no candidate exists for source-only task item {source}");
    }

    string wave12 = Path.Combine(root, "GameOfGeeM2", "CSharpPort", "validation", "wave12");
    Check(!Directory.Exists(Path.Combine(wave12, "056")), "no wave12 task 056 validator directory exists");
}

static void CheckSourceAnchors()
{
    string basePath = AppContext.BaseDirectory;
    string jclasses = File.ReadAllText(Path.Combine(basePath, "JClasses.pas"));
    string localDb = File.ReadAllText(Path.Combine(basePath, "LocalDB.pas"));
    string luaActor = File.ReadAllText(Path.Combine(basePath, "LuaActor.pas"));
    string luaEvent = File.ReadAllText(Path.Combine(basePath, "LuaEvent.pas"));

    Check(jclasses.Contains("if Item <> nil then\r\n    Notify(Item, lnAdded);", StringComparison.Ordinal) &&
          jclasses.Contains("FList^[CurIndex] := nil;\r\n    Delete(CurIndex);\r\n    Insert(NewIndex, nil);", StringComparison.Ordinal) &&
          jclasses.Contains("Assign(ListA);", StringComparison.Ordinal),
        "CList Delphi source anchors addition notification, Move suppression, and ListB overload behavior");
    Check(localDb.Contains("procedure GetFieldInfo", StringComparison.Ordinal) &&
          localDb.Contains("FieldLen := FieldLen * 2;", StringComparison.Ordinal) &&
          localDb.Contains("FieldType := ftTimeStamp;", StringComparison.Ordinal) &&
          localDb.Contains("FieldLen := SizeOf(Pointer);", StringComparison.Ordinal),
        "LocalDB Delphi source anchors text widths, optional timestamp, and pointer-sized fields");
    Check(luaActor.Contains("plua_AddClassProperty(result, 'gold'", StringComparison.Ordinal) &&
          luaActor.Contains("plua_AddClassMethod(result, 'levelup'", StringComparison.Ordinal) &&
          luaActor.Contains("//  TActor(obj).OnClick := ClickHandler;", StringComparison.Ordinal),
        "LuaActor Delphi source anchors gold/levelup exposure and disabled click hookup");
    Check(luaEvent.Contains("LUAEVENTCOUNT = 60", StringComparison.Ordinal) &&
          luaEvent.Contains("sLuaEvent[FuncType] := FuncName;", StringComparison.Ordinal) &&
          luaEvent.Contains("LuaSystem.FLua.CallFunction(sName, [1, 2]);", StringComparison.Ordinal) &&
          luaEvent.Contains("Result := False;", StringComparison.Ordinal),
        "LuaEvent Delphi source anchors event count, indexed binding, fixed arguments, and false result");
}

static void CheckCList()
{
    using var list = new RecordingList();
    Check(list.Count == 0, "new CList starts empty");
    Check(list.Add(10) == 0 && list.Add(0) == 1 && list.Add(20) == 2,
        "Add returns the prior count and accepts the null token");
    Check(list.Events.SequenceEqual([
        (10, TListNotification.lnAdded),
        (20, TListNotification.lnAdded)]), "Add omits notifications for null tokens");

    list.Events.Clear();
    list[0] = 30;
    Check(list.Events.SequenceEqual([
        (10, TListNotification.lnDeleted),
        (30, TListNotification.lnAdded)]), "Put notifies old then new non-null values");

    list.Events.Clear();
    Check(list.Extract(30) == 30 && list.Events.SequenceEqual([(30, TListNotification.lnExtracted)]),
        "Extract suppresses Delete notification and reports lnExtracted");
    list.Events.Clear();
    list.Move(1, 0);
    Check(list.SequenceEqual([20, 0]) && list.Events.Count == 0,
        "Move changes ordering while suppressing notifications");

    list.Pack();
    Check(list.SequenceEqual([20]), "Pack removes null entries");
    list.Count = 3;
    Check(list.SequenceEqual([20, 0, 0]), "increasing Count zero-initializes entries");
    list.Events.Clear();
    list.Count = 1;
    Check(list.SequenceEqual([20]) && list.Events.Count == 0,
        "decreasing Count deletes trailing null entries without notifications");
    list.Count = 0;
    Check(list.Events.SequenceEqual([(20, TListNotification.lnDeleted)]),
        "decreasing Count notifies for each removed non-null value");

    using var source = new CList();
    source.Add(20);
    source.Add(40);
    using var union = new CList();
    union.Add(30);
    union.Assign(source, TListAssignOp.laOr);
    Check(union.SequenceEqual([30, 20, 40]), "laOr appends source values absent from the destination");

    using var sourceB = new CList();
    sourceB.Add(50);
    union.Assign(source, TListAssignOp.laCopy, sourceB);
    Check(union.SequenceEqual([50]), "ListB overload copies ListA first, then uses ListB as the source");

    union.Sort((left, right) => left.CompareTo(right));
    Check(union.SequenceEqual([50]), "Sort preserves a single-element list");
    union.Clear();
    Check(union.Count == 0 && union.Capacity == 0, "Clear resets count and capacity");
    try
    {
        _ = list[-1];
        throw new InvalidOperationException("FAILED: invalid CList index did not raise EListError");
    }
    catch (EListError) { }
}

static void CheckLocalDbSchema()
{
    CheckField("VARCHAR(18)", LocalDbFieldKind.String, 18, 0);
    CheckField("varchar($10)", LocalDbFieldKind.String, 16, 0);
    CheckField("text(20)", LocalDbFieldKind.String, 40, 0);
    CheckField("nchar(12)", LocalDbFieldKind.WideString, 24, 0);
    CheckField("numeric(10,2)", LocalDbFieldKind.Float, 10, 2);
    CheckField("numeric(10)", LocalDbFieldKind.Float, 10, 0);
    CheckField("date", LocalDbFieldKind.Date, 10, 0);
    CheckField("datetime", LocalDbFieldKind.DateTime, 24, 0);
    CheckField("time", LocalDbFieldKind.Time, 12, 0);
    CheckField("timestamp", LocalDbFieldKind.String, 255, 0);
    CheckField("timestamp", LocalDbFieldKind.TimeStamp, 12, 0, includeTimestamp: true);
    CheckField("char", LocalDbFieldKind.String, 2, 0);
    CheckField("memo", LocalDbFieldKind.Memo, IntPtr.Size, 0);
    CheckField("varchar(", LocalDbFieldKind.String, 256, 0);

    var source = new FakeSchemaSource(
        new("Id", "integer"), new("Untyped", null), new("Amount", "numeric(8,2)"));
    var columns = LocalDbSchema.Inspect(source, "select * from sample");
    Check(source.Sql == "select * from sample" && columns.Count == 3,
        "Inspect sends SQL through the injected metadata boundary and preserves column order");
    Check(columns[0] == ("Id", new LocalDbFieldDefinition(LocalDbFieldKind.Integer, 12, 0)) &&
          columns[1] == ("Untyped", new LocalDbFieldDefinition(LocalDbFieldKind.String, 255, 0)) &&
          columns[2] == ("Amount", new LocalDbFieldDefinition(LocalDbFieldKind.Float, 8, 2)),
        "Inspect maps declared types and treats empty declarations as string");
}

static void CheckField(string text, LocalDbFieldKind kind, int size, int precision,
    bool includeTimestamp = false)
{
    Check(LocalDbSchema.ParseFieldInfo(text, includeTimestamp) == new LocalDbFieldDefinition(kind, size, precision),
        $"GetFieldInfo mapping for {text}");
}

static void CheckLuaActor()
{
    var api = new FakeLuaActorApi();
    var actor = new PlayableActor();
    LuaActorDelegate actorDelegate = LuaActorRegistration.RegisterExistingActor(api, "hero", actor);
    LuaActorClassInfo classInfo = api.RegisteredClass ?? throw new InvalidOperationException("TActor class was not registered");
    Check(classInfo.ClassName == "TActor" && classInfo.Properties.Select(p => p.Name).SequenceEqual(["gold"]) &&
          classInfo.Methods.Select(m => m.Name).SequenceEqual(["levelup"]),
        "RegisterExistingActor registers TActor with gold and levelup callbacks");
    Check(api.InstanceName == "hero" && ReferenceEquals(api.RegisteredObject, actor) && !actorDelegate.NativeClickHookInstalled,
        "existing-instance registration preserves the instance and leaves native click hook disabled");

    var gold = classInfo.Properties.Single();
    Check(gold.Getter(actor, IntPtr.Zero, 2, 1) == 1 && api.PushedInteger == 125,
        "gold getter pushes the current integer and returns one stack value");
    Check(gold.Setter(actor, IntPtr.Zero, 3, 1) == 0 && actor.Gold == 900 && actor.GoldAtChange == 900,
        "gold setter writes before invoking GoldChanged and returns no stack values");

    var levelUp = classInfo.Methods.Single();
    Check(levelUp.Callback(actor, IntPtr.Zero, 1, 0) == 0 &&
          api.LastEvent == (api.InstanceInfo, "levelup", Array.Empty<object?>()),
        "levelup dispatches the object event with no arguments and returns zero values");
    actorDelegate.ClickHandler();
    Check(api.LastEvent == (api.InstanceInfo, "OnClick", Array.Empty<object?>()),
        "manually routed ClickHandler calls OnClick");
    actorDelegate.Dispose();
}

static void CheckLuaEvent()
{
    var registrar = new FakeLuaEventRegistrar();
    LuaEvent.RegisterLuaEvent(registrar);
    Check(registrar.ClassName == "TEvent" && registrar.MethodName == "bind",
        "RegisterLuaEvent registers TEvent.bind");
    LuaEventObject created = registrar.Constructor!("state", "parent");
    Check((string?)created.LuaState == "state" && (string?)created.Parent == "parent",
        "event constructor retains Lua state and optional parent");

    var context = new FakeLuaEventContext(3, "event", 59, "on_ready");
    Check(registrar.Method!(context) == 0 && context.ObjectIndexRead == 1 && context.IntegerIndexRead == 2 &&
          context.StringIndexRead == 3 && LuaEvent.sLuaEvent[59] == "on_ready",
        "bind reads the source stack positions, stores the function name, and returns zero");

    var runtime = new FakeLuaEventRuntime { Exists = true };
    Check(!LuaEvent.DoEvent(59, runtime) && runtime.Calls.Count == 1 && runtime.Calls[0].Name == "on_ready" &&
          runtime.Calls[0].Arguments.SequenceEqual([1, 2]),
        "DoEvent invokes an existing callback with fixed arguments and retains the Delphi false result");
    runtime.Calls.Clear();
    Check(!LuaEvent.DoEvent(59, new object(), runtime) && runtime.Calls.Count == 1,
        "BaseObject overload invokes the same Lua function and arguments");
    runtime.Calls.Clear();
    runtime.Exists = false;
    Check(!LuaEvent.DoEvent(59, runtime) && runtime.Calls.Count == 0,
        "DoEvent skips invocation if the function does not exist");
    Check(!LuaEvent.DoEvent(58, runtime), "unbound event slot retains its empty default and false result");
}

static string FindRepoRoot(string start)
{
    DirectoryInfo? current = new(start);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "M2Engine", "JClasses.pas")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate M2Engine Pascal sources from the validator output directory.");
}

sealed class RecordingList : CList
{
    public List<(nint Item, TListNotification Action)> Events { get; } = [];
    protected override void Notify(nint item, TListNotification action) => Events.Add((item, action));
}

sealed class FakeSchemaSource(params LocalDbColumnMetadata[] columns) : ILocalDbSchemaSource
{
    public string? Sql { get; private set; }
    public IReadOnlyList<LocalDbColumnMetadata> ReadColumns(string sql)
    {
        Sql = sql;
        return columns;
    }
}

sealed class PlayableActor : ILuaPlayableActor
{
    public int Gold { get; set; } = 125;
    public int GoldAtChange { get; private set; }
    public void GoldChanged() => GoldAtChange = Gold;
}

sealed class FakeLuaActorApi : ILuaActorApi
{
    public LuaActorClassInfo? RegisteredClass { get; private set; }
    public string? InstanceName { get; private set; }
    public object? RegisteredObject { get; private set; }
    public object InstanceInfo { get; } = new();
    public int PushedInteger { get; private set; }
    public (object? Instance, string Name, object?[] Arguments)? LastEvent { get; private set; }

    public void RegisterClass(LuaActorClassInfo classInfo) => RegisteredClass = classInfo;
    public object? GetObjectInfo(object target) => ReferenceEquals(target, RegisteredObject) ? InstanceInfo : null;
    public void CallObjectEvent(object? instanceInfo, string eventName, params object?[] arguments) =>
        LastEvent = (instanceInfo, eventName, arguments);
    public object? RegisterExisting(string instanceName, object instance, LuaActorClassInfo classInfo)
    {
        InstanceName = instanceName;
        RegisteredObject = instance;
        RegisteredClass = classInfo;
        return InstanceInfo;
    }
    public int ToInteger(IntPtr luaState, int index) => index == 3 ? 900 : throw new InvalidOperationException("Unexpected stack index");
    public void PushInteger(IntPtr luaState, long value) => PushedInteger = checked((int)value);
}

sealed class FakeLuaEventRegistrar : ILuaEventRegistrar
{
    public string? ClassName { get; private set; }
    public string? MethodName { get; private set; }
    public Func<object?, object?, LuaEventObject>? Constructor { get; private set; }
    public Func<ILuaEventBindingContext, int>? Method { get; private set; }
    public void RegisterLuaObject(string className, Func<object?, object?, LuaEventObject> constructor,
        string methodName, Func<ILuaEventBindingContext, int> method)
    {
        ClassName = className;
        Constructor = constructor;
        MethodName = methodName;
        Method = method;
    }
}

sealed class FakeLuaEventContext(int argumentCount, object? luaObject, int index, string name) : ILuaEventBindingContext
{
    public int ArgumentCount { get; } = argumentCount;
    public int? ObjectIndexRead { get; private set; }
    public int? IntegerIndexRead { get; private set; }
    public int? StringIndexRead { get; private set; }
    public object? GetLuaObject(int stackIndex) { ObjectIndexRead = stackIndex; return luaObject; }
    public int ToInteger(int stackIndex) { IntegerIndexRead = stackIndex; return index; }
    public string ToString(int stackIndex) { StringIndexRead = stackIndex; return name; }
}

sealed class FakeLuaEventRuntime : ILuaEventFunctionRuntime
{
    public bool Exists { get; set; }
    public List<(string Name, int[] Arguments)> Calls { get; } = [];
    public bool FunctionExists(string functionName) => Exists;
    public void CallFunction(string functionName, params int[] arguments) => Calls.Add((functionName, arguments));
}
