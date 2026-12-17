using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

var checks = new (string Name, Action Run)[]
{
    ("ABI layout and CP936 encoding", VerifyAbiAndEncoding),
    ("fixed description decoding", VerifyDescriptionDecoding),
    ("NPC command dispatch and native parameters", VerifyNpcCommandsAndEncoding),
    ("PlugList parsing and immediate loading", VerifyPlugListParsing),
    ("menu registration fallback", VerifyMenuRegistration),
    ("callback reentrancy and Remove semantics", VerifyReentrantDispatchAndRemove),
    ("message dispatch semantics", VerifyMessageDispatch),
    ("Dispose and unload exception isolation", VerifyDisposeAndCleanupIsolation),
    ("concurrent LoadPlugin and Dispose", VerifyConcurrentLoadAndDispose),
};

foreach ((string name, Action run) in checks)
{
    run();
    Console.WriteLine($"PASS: {name}");
}

Console.WriteLine($"Wave 39 / 045 Release validator passed: {checks.Length} groups.");

static void VerifyAbiAndEncoding()
{
    int pointer = IntPtr.Size;
    Check(pointer is 4 or 8, "The validator expects a 32-bit or 64-bit process.");

    int commandCodeOffset = 3 * pointer;
    int raw01Offset = AlignUp(commandCodeOffset + sizeof(int), pointer);
    int param01Offset = raw01Offset + 10 * pointer;
    int number01Offset = param01Offset + pointer;
    int pairStride = pointer == 8 ? 16 : 8;
    int totalSize = param01Offset + 10 * pairStride;

    Check(Marshal.SizeOf<NativeScriptCommandParam>() == totalSize,
        $"NativeScriptCommandParam size must match Delphi TScriptCmdParam ({totalSize}).");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Npc)).ToInt32() == 0,
        "Npc must be the first native field.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.CommandCode)).ToInt32() ==
          commandCodeOffset, "CommandCode offset must match Delphi Integer alignment.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Raw01)).ToInt32() == raw01Offset,
        "Raw01 offset must follow nCMDCode with natural pointer alignment.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Raw10)).ToInt32() ==
          raw01Offset + 9 * pointer, "Raw10 offset must match the ten PAnsiChar fields.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Param01)).ToInt32() == param01Offset,
        "Param01 offset must follow Raw10.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Number01)).ToInt32() ==
          number01Offset, "Number01 offset must follow Param01.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Param10)).ToInt32() ==
          param01Offset + 9 * pairStride, "Param10 offset must match the repeated pointer/Integer pairs.");
    Check(Marshal.OffsetOf<NativeScriptCommandParam>(nameof(NativeScriptCommandParam.Number10)).ToInt32() ==
          param01Offset + 9 * pairStride + pointer, "Number10 offset must match the repeated pairs.");

    Encoding cp936 = CreateCp936();
    Check(cp936.GetBytes("战士").SequenceEqual(new byte[] { 0xD5, 0xBD, 0xCA, 0xBF }),
        "CP936 bytes for the native string fixture changed.");
    Check(cp936.GetBytes("法师").SequenceEqual(new byte[] { 0xB7, 0xA8, 0xCA, 0xA6 }),
        "CP936 bytes for the parsed parameter fixture changed.");
    Check(cp936.GetBytes("条件").SequenceEqual(new byte[] { 0xCC, 0xF5, 0xBC, 0xFE }),
        "CP936 bytes for the command fixture changed.");
    Check(cp936.GetBytes("\u3000").SequenceEqual(new byte[] { 0xA1, 0xA1 }),
        "CP936 bytes for the full-width space fixture changed.");
}

static void VerifyDescriptionDecoding()
{
    Encoding cp936 = CreateCp936();
    byte[] buffer = new byte[400];
    cp936.GetBytes("战士插件").CopyTo(buffer, 0);
    Check(Plugin.DecodePluginDescription(buffer, cp936) == "战士插件",
        "The fixed 400-byte description must decode CP936 bytes up to the first NUL.");

    Array.Clear(buffer);
    cp936.GetBytes("战士\0ignored").CopyTo(buffer, 0);
    Check(Plugin.DecodePluginDescription(buffer, cp936) == "战士",
        "Description decoding must stop at the first NUL and ignore trailing bytes.");

    Check(Plugin.DecodePluginDescription(new byte[400], cp936) == string.Empty,
        "A zero-filled description buffer must decode to an empty string.");

    byte[] noNul = Enumerable.Repeat((byte)'A', 400).ToArray();
    Check(Plugin.DecodePluginDescription(noNul, cp936) == new string('A', 400),
        "A full non-NUL buffer must stay bounded to 400 bytes instead of reading past the fixed array.");
}

static void VerifyNpcCommandsAndEncoding()
{
    WithTempDirectory(directory =>
    {
        Encoding cp936 = CreateCp936();
        var runtime = new FakeRuntime(directory, cp936);
        var library = new FakeNativeLibrary();

        byte[] conditionCommandBytes = Array.Empty<byte>();
        byte[] actionCommandBytes = Array.Empty<byte>();
        NativeScriptCommandParam seenCondition = default;
        byte[]? seenRaw01 = null;
        byte[]? seenRaw03 = null;
        byte[]? seenRaw06 = null;
        byte[]? seenParam01 = null;
        NativeScriptCommandParam seenAction = default;

        PluginHookSet conditionHooks = new()
        {
            HookNpcLoadConditionCmd = command =>
            {
                if (command == 0) return 0;
                conditionCommandBytes = ReadCStringWithTerminator(command);
                string text = cp936.GetString(conditionCommandBytes, 0, conditionCommandBytes.Length - 1);
                return text == "战士条件" ? 3 : 0;
            },
            HookNpcConditionProcess = parameterPointer =>
            {
                seenCondition = Marshal.PtrToStructure<NativeScriptCommandParam>(parameterPointer);
                seenRaw01 = ReadOptionalCString(seenCondition.Raw01);
                seenRaw03 = ReadOptionalCString(seenCondition.Raw03);
                seenRaw06 = ReadOptionalCString(seenCondition.Raw06);
                seenParam01 = ReadOptionalCString(seenCondition.Param01);
                return 1;
            },
            HookNpcLoadActionCmd = command =>
            {
                if (command != 0) actionCommandBytes = ReadCStringWithTerminator(command);
                return 0;
            },
        };

        PluginHookSet actionHooks = new()
        {
            HookNpcLoadActionCmd = command =>
            {
                if (command == 0) return 0;
                byte[] bytes = ReadCStringWithTerminator(command);
                string text = cp936.GetString(bytes, 0, bytes.Length - 1);
                return text == "动作" ? 6 : 0;
            },
            HookNpcActionProcess = (nint parameterPointer, ref int sendNpcSay, ref int shouldBreak) =>
            {
                seenAction = Marshal.PtrToStructure<NativeScriptCommandParam>(parameterPointer);
                sendNpcSay = 1;
                shouldBreak = 1;
                throw new InvalidOperationException("action boom");
            },
        };

        using var manager = new PluginManager(runtime, library);
        var first = new FakeManagedPlugin("first") { Hooks = conditionHooks };
        var second = new FakeManagedPlugin("second") { Hooks = actionHooks };
        Plugin firstPlugin = manager.AddManagedPlugin(first);
        Plugin secondPlugin = manager.AddManagedPlugin(second);
        Check(firstPlugin.BaseCode == 0 && secondPlugin.BaseCode == 500,
            "Plugins must receive consecutive Delphi 500-code base ranges.");

        var raw = new string[6];
        raw[0] = "战士";
        raw[1] = string.Empty;
        raw[2] = "法师";
        raw[5] = "ignored";
        var parsed = new string[10];
        parsed[0] = "法师";
        parsed[1] = string.Empty;
        var numbers = new int[10];
        numbers[0] = 42;
        numbers[7] = 7;
        var parameters = new PluginScriptCommandParam
        {
            Npc = (nint)0x1010,
            PlayObject = (nint)0x2020,
            BaseObject = null,
            CommandCode = 9999,
            RawParameters = raw,
            Parameters = parsed,
            NumericParameters = numbers,
        };

        int conditionCode = manager.HookNpcLoadConditionCmd("战士条件");
        Check(conditionCode == 2003, $"Expected condition code 2003, got {conditionCode}.");
        CheckBytesWithTerminator(conditionCommandBytes, "战士条件", cp936, "condition command");
        Check(manager.GetHookConditionCmdList() == "战士条件", "Condition command list must contain the registered name.");

        Check(manager.HookNpcConditionProcess(conditionCode, parameters),
            "Condition processing must return the plugin's BOOL result.");
        Check(seenCondition.Npc == (nint)0x1010 && seenCondition.PlayObject == (nint)0x2020 &&
              seenCondition.BaseObject == 0, "Object handle fields must pass through unchanged.");
        Check(seenCondition.CommandCode == 3, "Condition command code must be converted to the plugin-local code.");
        CheckBytesWithTerminator(seenRaw01, "战士", cp936, "Raw01");
        Check(seenCondition.Raw02 == 0 && seenCondition.Raw04 == 0 && seenCondition.Raw05 == 0 &&
              seenCondition.Raw07 == 0 && seenCondition.Raw10 == 0,
            "Empty, null, and missing raw parameter slots must use nil PAnsiChar pointers.");
        CheckBytesWithTerminator(seenRaw03, "法师", cp936, "Raw03");
        CheckBytesWithTerminator(seenRaw06, "ignored", cp936, "Raw06");
        CheckBytesWithTerminator(seenParam01, "法师", cp936, "Param01");
        Check(seenCondition.Param02 == 0 && seenCondition.Param03 == 0 && seenCondition.Param10 == 0,
            "Empty and unspecified parsed parameter slots must use nil PAnsiChar pointers.");
        Check(seenCondition.Number01 == 42 && seenCondition.Number08 == 7 && seenCondition.Number10 == 0,
            "Numeric parameter slots must map in order.");

        int actionCode = manager.HookNpcLoadActionCmd("动作");
        Check(actionCode == 2506, $"Expected action code 2506, got {actionCode}.");
        CheckBytesWithTerminator(actionCommandBytes, "动作", cp936, "action command");
        Check(manager.GetHookActionCmdList() == "动作", "Action command list must contain the registered name.");

        bool sendNpcSay = false;
        bool shouldBreak = false;
        bool handled = manager.HookNpcActionProcess(actionCode, parameters,
            ref sendNpcSay, ref shouldBreak);
        Check(!handled, "A throwing action hook must report unhandled.");
        Check(sendNpcSay && shouldBreak,
            "Ref BOOL outputs written before an action hook throws must be preserved.");
        Check(seenAction.CommandCode == 6,
            "Action command code must subtract the owning plugin's base code.");
        Check(runtime.Logs.Any(message => message.Contains("HookNpcActionProcess error [second]", StringComparison.Ordinal)),
            "The action hook exception must be logged.");
    });
}

static void VerifyPlugListParsing()
{
    WithTempDirectory(root =>
    {
        Encoding cp936 = CreateCp936();
        string cpDirectory = Path.Combine(root, "cp936");
        Directory.CreateDirectory(cpDirectory);
        File.WriteAllBytes(Path.Combine(cpDirectory, "战士.dll"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(cpDirectory, "\u3000space.dll"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(cpDirectory, "space.dll"), Array.Empty<byte>());
        string cpList =
            "; comment\r\n" +
            " \t战士.dll \t\r\n" +
            "\u3000space.dll\r\n" +
            "missing.dll\r\n";
        File.WriteAllBytes(Path.Combine(cpDirectory, "PlugList.txt"), cp936.GetBytes(cpList));

        var cpRuntime = new FakeRuntime(cpDirectory, cp936);
        using (var cpManager = new PluginManager(cpRuntime, new FakeNativeLibrary()))
        {
            cpManager.LoadPluginList();
            string[] expected = ["战士.dll", "\u3000space.dll", "missing.dll"];
            Check(cpManager.ConfiguredPlugins.SequenceEqual(expected),
                "PlugList must decode CP936 and trim only characters through U+0020.");
            Check(cpRuntime.TableCreateCount == 2,
                "Only existing CP936 and full-width-prefixed files may reach table creation.");
            Check(cpRuntime.FeatureFlags.All(flag => flag == -1),
                "File-backed plugins must request the complete AppFunc table with feature flag -1.");
            Check(cpRuntime.CreatedTables.Count == 2 &&
                  cpRuntime.CreatedTables.All(table => table.DisposeCount == 1),
                "Failed file-backed loads must dispose each AppFunc table exactly once.");
        }

        string latinDirectory = Path.Combine(root, "latin1");
        Directory.CreateDirectory(latinDirectory);
        File.WriteAllBytes(Path.Combine(latinDirectory, "\u00A0nbsp.dll"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(latinDirectory, "nbsp.dll"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(latinDirectory, "PlugList.txt"),
            Encoding.Latin1.GetBytes("\u00A0nbsp.dll\r\n"));
        var latinRuntime = new FakeRuntime(latinDirectory, Encoding.Latin1);
        using (var latinManager = new PluginManager(latinRuntime, new FakeNativeLibrary()))
        {
            latinManager.LoadPluginList();
            Check(latinManager.ConfiguredPlugins.SequenceEqual(new[] { "\u00A0nbsp.dll" }),
                "NBSP must be preserved because Delphi Trim only removes characters through U+0020.");
            Check(latinRuntime.TableCreateCount == 1,
                "The NBSP-prefixed file must resolve as written.");
        }

        string retryDirectory = Path.Combine(root, "retry");
        Directory.CreateDirectory(retryDirectory);
        File.WriteAllBytes(Path.Combine(retryDirectory, "retry.dll"), Array.Empty<byte>());
        File.WriteAllText(Path.Combine(retryDirectory, "PlugList.txt"), "retry.dll\n", Encoding.ASCII);
        var retryRuntime = new FakeRuntime(retryDirectory, Encoding.ASCII)
        {
            TableFactory = (Plugin _, int _) => (false, null, "fixture table unavailable"),
        };
        using var retryManager = new PluginManager(retryRuntime, new FakeNativeLibrary());
        retryManager.LoadPluginList();
        Check(retryRuntime.TableCreateCount == 1,
            "First PlugList scan must load the configured line immediately.");
        retryManager.LoadPluginList();
        Check(retryRuntime.TableCreateCount == 2,
            "A repeated PlugList scan must load only newly appended lines, not retry old failed entries.");
    });
}

static void VerifyMenuRegistration()
{
    WithTempDirectory(directory =>
    {
        var runtime = new FakeRuntime(directory, Encoding.UTF8);
        using var manager = new PluginManager(runtime, new FakeNativeLibrary());
        Plugin plugin = manager.AddManagedPlugin(new FakeManagedPlugin("menu"));

        PluginMenuItem rootA = plugin.AddMenu("A");
        var outside = new PluginMenuItem("Outside");
        PluginMenuItem orphanB = plugin.AddMenu("B", outside);
        PluginMenuItem childC = plugin.AddMenu("C", orphanB);
        PluginMenuItem childD = plugin.AddMenu("D", rootA);

        Check(plugin.MenuItems.SequenceEqual(new[] { rootA, orphanB }),
            "A menu whose parent is not registered in this plugin must fall back to the root list.");
        Check(outside.Items.Count == 0,
            "A menu with an unregistered parent must not be hidden under that outside parent.");
        Check(orphanB.Items.SequenceEqual(new[] { childC }),
            "Once orphanB is registered at root, its child must attach beneath it.");
        Check(rootA.Items.SequenceEqual(new[] { childD }),
            "A registered parent must receive children beneath itself.");
        Check(plugin.IndexOfMenu(orphanB) == 1 && plugin.IndexOfMenu(childD, rootA) == 0,
            "Menu lookup must search the requested registered list.");
        string expected =
            Environment.NewLine + "A" +
            Environment.NewLine + "\tD" +
            Environment.NewLine + "B" +
            Environment.NewLine + "\tC";
        Check(plugin.GetRegisterMenus() == expected,
            "Registered menus must render depth-first with a leading line break per item.");
    });
}

static void VerifyReentrantDispatchAndRemove()
{
    WithTempDirectory(root =>
    {
        string broadcastDirectory = Path.Combine(root, "broadcast");
        Directory.CreateDirectory(broadcastDirectory);
        var events = new List<string>();
        var manager = new PluginManager(new FakeRuntime(broadcastDirectory, Encoding.UTF8), new FakeNativeLibrary());
        Plugin second = null!;
        var first = new FakeManagedPlugin("first")
        {
            Hooks = new PluginHookSet
            {
                HookEngineReadyToStart = () =>
                {
                    events.Add("A");
                    manager.Remove(second);
                },
            },
        };
        var secondManaged = new FakeManagedPlugin("second")
        {
            Hooks = new PluginHookSet { HookEngineReadyToStart = () => events.Add("B") },
        };
        var thirdManaged = new FakeManagedPlugin("third")
        {
            Hooks = new PluginHookSet { HookEngineReadyToStart = () => events.Add("C") },
        };
        Plugin firstPlugin = manager.AddManagedPlugin(first);
        second = manager.AddManagedPlugin(secondManaged);
        Plugin thirdPlugin = manager.AddManagedPlugin(thirdManaged);

        manager.HookEngineReadyToStart();
        Check(events.SequenceEqual(new[] { "A", "C" }),
            "A plugin removed by an earlier callback must be skipped during the current broadcast.");
        Check(manager.Count == 2 && second.IsInitialized && secondManaged.DisposeCount == 0,
            "Remove must detach list membership without disposing the plugin.");

        manager.Dispose();
        Check(firstManagedDisposed(first) && thirdManaged.DisposeCount == 1 && secondManaged.DisposeCount == 0,
            "Manager disposal must dispose only plugins still owned by the loaded list.");
        second.Dispose();
        Check(secondManaged.DisposeCount == 1, "An explicitly disposed removed plugin must release its managed resources.");

        string clearDirectory = Path.Combine(root, "clear");
        Directory.CreateDirectory(clearDirectory);
        var clearManager = new PluginManager(new FakeRuntime(clearDirectory, Encoding.UTF8), new FakeNativeLibrary());
        FakeManagedPlugin replacement = null!;
        bool added = false;
        replacement = new FakeManagedPlugin("replacement");
        var registering = new FakeManagedPlugin("registering")
        {
            OnDispose = () =>
            {
                if (added) return;
                added = true;
                clearManager.AddManagedPlugin(replacement);
            },
        };
        clearManager.AddManagedPlugin(registering);
        clearManager.Clear();
        Check(registering.DisposeCount == 1 && replacement.DisposeCount == 1 && clearManager.Count == 0,
            "Clear must drain and dispose plugins registered reentrantly by an unload callback.");
        clearManager.Dispose();

        string pendingDirectory = Path.Combine(root, "pending");
        Directory.CreateDirectory(pendingDirectory);
        using (var pendingManager = new PluginManager(
                   new FakeRuntime(pendingDirectory, Encoding.UTF8), new FakeNativeLibrary()))
        {
            Plugin pending = pendingManager.CreateEmbeddedPlugin("pending.dll");
            Check(pendingManager.Count == 1, "CreateEmbeddedPlugin must register the pending plugin.");
            pending.Dispose();
            Check(pendingManager.Count == 0,
                "Disposing an uninitialized plugin must still detach it from the manager.");
        }

        string primaryDirectory = Path.Combine(root, "primary");
        Directory.CreateDirectory(primaryDirectory);
        var primaryManager = new PluginManager(
            new FakeRuntime(primaryDirectory, Encoding.UTF8), new FakeNativeLibrary());
        var primaryManaged = new FakeManagedPlugin("primary")
        {
            Hooks = new PluginHookSet
            {
                HookGetIPLocal = (nint ip, nint destination, ref uint length) =>
                {
                    length = 7;
                    return 1;
                },
            },
        };
        Plugin primary = primaryManager.AddManagedPlugin(primaryManaged);
        primaryManager.Remove(primary);
        uint outputLength = 0;
        Check(primaryManager.IsCheckGetIPLocalHook &&
              primaryManager.HookGetIPLocal(0, 0, ref outputLength) && outputLength == 7,
            "Delphi Remove leaves an assigned single-hook pointer active until plugin destruction.");
        primary.Dispose();
        Check(!primaryManager.IsCheckGetIPLocalHook &&
              !primaryManager.HookGetIPLocal(0, 0, ref outputLength),
            "Disposing the detached plugin must clear its single-hook pointer.");
        primaryManager.Dispose();
    });
}

static bool firstManagedDisposed(FakeManagedPlugin plugin) => plugin.DisposeCount == 1;

static void VerifyMessageDispatch()
{
    WithTempDirectory(directory =>
    {
        var runtime = new FakeRuntime(directory, Encoding.UTF8);
        using var manager = new PluginManager(runtime, new FakeNativeLibrary());

        var beginEvents = new List<string>();
        manager.AddManagedPlugin(new FakeManagedPlugin("begin-1")
        {
            Hooks = new PluginHookSet
            {
                HookPlayerProcessMsgBegin = MessageHook(beginEvents, "b1", 1, false),
            },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("begin-2")
        {
            Hooks = new PluginHookSet
            {
                HookPlayerProcessMsgBegin = MessageHook(beginEvents, "b2", null, false),
            },
        });
        bool handled = false;
        manager.HookPlayerProcessMsgBegin(0, 0, 0, 0, 0, 0, 0, 0, 0, ref handled);
        Check(handled && beginEvents.SequenceEqual(new[] { "b1" }),
            "The first process-message hook that sets handled must stop dispatch.");

        var endEvents = new List<string>();
        manager.AddManagedPlugin(new FakeManagedPlugin("end-1")
        {
            Hooks = new PluginHookSet
            {
                HookPlayerProcessMsgEnd = MessageHook(endEvents, "e1", 1, true),
            },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("end-2")
        {
            Hooks = new PluginHookSet
            {
                HookPlayerProcessMsgEnd = MessageHook(endEvents, "e2", null, false),
            },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("end-3")
        {
            Hooks = new PluginHookSet
            {
                HookPlayerProcessMsgEnd = MessageHook(endEvents, "e3", null, false),
            },
        });
        handled = false;
        manager.HookPlayerProcessMsgEnd(0, 0, 0, 0, 0, 0, 0, 0, 0, ref handled);
        Check(handled && endEvents.SequenceEqual(new[] { "e1", "e2" }),
            "A message hook that throws after setting BOOL skips Break and lets the next hook observe handled=true.");
        Check(runtime.Logs.Any(message => message.Contains("HookPlayerProcessMsgEnd error [end-1]", StringComparison.Ordinal)),
            "The throwing message hook must be logged.");

        var dummyEvents = new List<string>();
        manager.AddManagedPlugin(new FakeManagedPlugin("dummy-1")
        {
            Hooks = new PluginHookSet
            {
                HookDummyObjectRunBegin = DummyHook(dummyEvents, "d1", 1),
            },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("dummy-2")
        {
            Hooks = new PluginHookSet
            {
                HookDummyObjectRunBegin = DummyHook(dummyEvents, "d2", null),
            },
        });
        handled = false;
        manager.HookDummyObjectRunBegin(0, ref handled);
        Check(handled && dummyEvents.SequenceEqual(new[] { "d1" }),
            "DummyObjectRunBegin must stop after the first handled hook.");

        var processEvents = new List<string>();
        manager.AddManagedPlugin(new FakeManagedPlugin("process-1")
        {
            Hooks = new PluginHookSet
            {
                HookBaseObjectProcessMsg = ProcessMessageHook(processEvents, "p1", 1),
            },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("process-2")
        {
            Hooks = new PluginHookSet
            {
                HookBaseObjectProcessMsg = ProcessMessageHook(processEvents, "p2", null),
            },
        });
        manager.HookBaseObjectProcessMsg(0, 0, 0, 0, 0, 0, 0, 0, 0);
        Check(processEvents.SequenceEqual(new[] { "p1" }),
            "BaseObjectProcessMsg must stop after the first plugin sets boReturn.");

        using var throwingManager = new PluginManager(runtime, new FakeNativeLibrary());
        var throwingProcessEvents = new List<string>();
        throwingManager.AddManagedPlugin(new FakeManagedPlugin("process-throw")
        {
            Hooks = new PluginHookSet
            {
                HookBaseObjectProcessMsg = ProcessMessageHook(
                    throwingProcessEvents, "p1", 1, throwAfter: true),
            },
        });
        throwingManager.AddManagedPlugin(new FakeManagedPlugin("process-without-hook"));
        throwingManager.AddManagedPlugin(new FakeManagedPlugin("process-after")
        {
            Hooks = new PluginHookSet
            {
                HookBaseObjectProcessMsg = ProcessMessageHook(throwingProcessEvents, "p3", null),
            },
        });
        throwingManager.HookBaseObjectProcessMsg(0, 0, 0, 0, 0, 0, 0, 0, 0);
        Check(throwingProcessEvents.SequenceEqual(new[] { "p1", "p3" }),
            "A throwing hook that sets boReturn must skip plugins without the hook and reach the next assigned hook.");
        Check(runtime.Logs.Any(message =>
                message.Contains("HookBaseObjectProcessMsg error [process-throw]", StringComparison.Ordinal)),
            "The throwing BaseObjectProcessMsg hook must be logged.");

        var commandEvents = new List<string>();
        manager.AddManagedPlugin(new FakeManagedPlugin("command-1")
        {
            Hooks = new PluginHookSet { HookUserCommand = CommandHook(commandEvents, "u1", 0) },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("command-2")
        {
            Hooks = new PluginHookSet { HookUserCommand = CommandHook(commandEvents, "u2", 1) },
        });
        manager.AddManagedPlugin(new FakeManagedPlugin("command-3")
        {
            Hooks = new PluginHookSet { HookUserCommand = CommandHook(commandEvents, "u3", 1) },
        });
        bool commandHandled = manager.HookUserCommand(0, 0, 0, 0, 0, 0, 0, 0, 0);
        Check(commandHandled && commandEvents.SequenceEqual(new[] { "u1", "u2" }),
            "UserCommand must stop at the first plugin returning TRUE.");
    });
}

static void VerifyDisposeAndCleanupIsolation()
{
    WithTempDirectory(root =>
    {
        string isolatedDirectory = Path.Combine(root, "isolated");
        Directory.CreateDirectory(isolatedDirectory);
        var cleanupEvents = new List<string>();
        var runtime = new FakeRuntime(isolatedDirectory, Encoding.UTF8)
        {
            ThrowOnRemoveMenus = true,
            OnRemoveMenus = _ => cleanupEvents.Add("menus"),
        };
        var table = new FakeAppFunctionTable
        {
            OnDispose = () => cleanupEvents.Add("table"),
            ThrowOnDispose = true,
        };
        var reentrant = new FakeManagedPlugin("reentrant");
        PluginManager manager = null!;
        bool rejected = false;
        int hookCalls = 0;
        int releaseCalls = 0;
        manager = new PluginManager(runtime, new FakeNativeLibrary());
        Plugin isolated = manager.AddEmbeddedPlugin(
            "isolated.dll",
            "isolated",
            new PluginHookSet { HookEngineReadyToStart = () => hookCalls++ },
            table,
            () =>
            {
                cleanupEvents.Add("uninit");
                try { manager.AddManagedPlugin(reentrant); }
                catch (ObjectDisposedException) { rejected = true; }
                throw new InvalidOperationException("uninit boom");
            },
            () =>
            {
                cleanupEvents.Add("release");
                releaseCalls++;
                throw new InvalidOperationException("release boom");
            });
        isolated.AddMenu("root");

        manager.Dispose();
        Check(rejected, "Dispose must mark the manager closed before invoking UnInit.");
        Check(reentrant.DisposeCount == 0 && manager.Count == 0,
            "Reentrant registration during Dispose must be rejected without adding a plugin.");
        Check(table.DisposeCount == 1 && releaseCalls == 1 && runtime.MenuRemoveAttempts == 1,
            "Every unload step must run once even when earlier steps throw.");
        Check(cleanupEvents.SequenceEqual(new[] { "uninit", "release", "table", "menus" }),
            "Unload must preserve UnInit, release, table, menu order while isolating exceptions.");
        Check(!isolated.IsInitialized && isolated.HookEngineReadyToStart is null && isolated.MenuItems.Count == 0,
            "Unload must clear initialization state, hooks, and menus after exceptions.");
        Check(
            runtime.Logs.Any(message => message.Contains("UnInit error [isolated.dll]", StringComparison.Ordinal)) &&
            runtime.Logs.Any(message => message.Contains("ReleaseModule error [isolated.dll]", StringComparison.Ordinal)) &&
            runtime.Logs.Any(message => message.Contains("AppFunctionTable.Dispose error [isolated.dll]", StringComparison.Ordinal)) &&
            runtime.Logs.Any(message => message.Contains("RemovePluginMenus error [isolated.dll]", StringComparison.Ordinal)),
            "Each unload failure must be logged independently.");

        manager.HookEngineReadyToStart();
        managedChecker(manager, hookCalls);
        manager.Dispose();
        Check(table.DisposeCount == 1 && releaseCalls == 1 && runtime.MenuRemoveAttempts == 1,
            "Repeated Dispose must be idempotent.");

        string managedDirectory = Path.Combine(root, "managed");
        Directory.CreateDirectory(managedDirectory);
        var managedRuntime = new FakeRuntime(managedDirectory, Encoding.UTF8);
        var throwingManaged = new FakeManagedPlugin("managed-throw")
        {
            Hooks = new PluginHookSet { HookEngineReadyToStart = () => { } },
            OnDispose = () => throw new InvalidOperationException("managed boom"),
        };
        var managedManager = new PluginManager(managedRuntime, new FakeNativeLibrary());
        Plugin managedPlugin = managedManager.AddManagedPlugin(throwingManaged);
        managedPlugin.AddMenu("M");
        managedManager.Dispose();
        Check(throwingManaged.DisposeCount == 1 && managedRuntime.MenuRemoveAttempts == 1 &&
              managedPlugin.HookEngineReadyToStart is null && managedPlugin.MenuItems.Count == 0 &&
              managedRuntime.Logs.Any(message =>
                  message.Contains("ManagedPlugin.Dispose error [managed-throw]", StringComparison.Ordinal)),
            "A managed plugin Dispose exception must not skip hook/menu cleanup.");

        string reentrantDirectory = Path.Combine(root, "reentrant-unload");
        Directory.CreateDirectory(reentrantDirectory);
        var reentrantEvents = new List<string>();
        var reentrantRuntime = new FakeRuntime(reentrantDirectory, Encoding.UTF8)
        {
            OnRemoveMenus = _ => reentrantEvents.Add("menus"),
        };
        var reentrantTable = new FakeAppFunctionTable
        {
            OnDispose = () => reentrantEvents.Add("table"),
        };
        Plugin? reentrantTarget = null;
        int reentrantUnInitCalls = 0;
        int reentrantReleaseCalls = 0;
        var reentrantManager = new PluginManager(reentrantRuntime, new FakeNativeLibrary());
        reentrantTarget = reentrantManager.AddEmbeddedPlugin(
            "reentrant-unload.dll",
            "reentrant-unload",
            new PluginHookSet { HookEngineReadyToStart = () => { } },
            reentrantTable,
            () =>
            {
                reentrantUnInitCalls++;
                reentrantEvents.Add("uninit");
                Plugin current = reentrantTarget ??
                    throw new InvalidOperationException("Reentrant target was not assigned.");
                current.Unload();
                current.Dispose();
            },
            () =>
            {
                reentrantReleaseCalls++;
                reentrantEvents.Add("release");
            });
        reentrantTarget.Unload();
        Check(reentrantUnInitCalls == 1 && reentrantReleaseCalls == 1 &&
              reentrantTable.DisposeCount == 1 && reentrantRuntime.MenuRemoveAttempts == 1,
            "Reentrant Unload/Dispose during UnInit must not execute any unload step twice.");
        Check(reentrantEvents.SequenceEqual(new[] { "uninit", "release", "table", "menus" }),
            "Reentrant unload must preserve the complete cleanup sequence.");
        Check(!reentrantTarget.IsInitialized && reentrantTarget.HookEngineReadyToStart is null &&
              reentrantManager.Count == 0,
            "Reentrant unload must detach the plugin and clear its hooks exactly once.");
        reentrantManager.Dispose();
        Check(reentrantTable.DisposeCount == 1 && reentrantReleaseCalls == 1,
            "Disposing the manager after a detached reentrant unload must be idempotent.");

        string embeddedDirectory = Path.Combine(root, "embedded");
        Directory.CreateDirectory(embeddedDirectory);
        var embeddedRuntime = new FakeRuntime(embeddedDirectory, Encoding.UTF8);
        var badTable = new FakeAppFunctionTable();
        int badRelease = 0;
        using (var embeddedManager = new PluginManager(embeddedRuntime, new FakeNativeLibrary()))
        {
            ExpectThrows<ArgumentNullException>(
                () => embeddedManager.AddEmbeddedPlugin(
                    "broken.dll", "broken", null!, badTable, null, () => badRelease++),
                "Null hooks must fail embedded initialization.");
            Check(embeddedManager.Count == 0,
                "Failed AddEmbeddedPlugin initialization must remove the created plugin.");
        }
        Check(badTable.DisposeCount == 1 && badRelease == 1,
            "Failed AddEmbeddedPlugin initialization must release its transferred table and module.");
    });
}

static void managedChecker(PluginManager manager, int hookCalls)
{
    _ = manager;
    Check(hookCalls == 0, "Disposed manager hook dispatch must be a no-op.");
}

static void VerifyConcurrentLoadAndDispose()
{
    WithTempDirectory(root =>
    {
        string claimDirectory = Path.Combine(root, "claim");
        Directory.CreateDirectory(claimDirectory);
        File.WriteAllText(Path.Combine(claimDirectory, "PlugList.txt"), "slow.dll\n", Encoding.ASCII);
        File.WriteAllBytes(Path.Combine(claimDirectory, "slow.dll"), Array.Empty<byte>());

        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        int tableDisposals = 0;
        var claimRuntime = new FakeRuntime(claimDirectory, Encoding.ASCII)
        {
            TableFactory = (Plugin _, int _) =>
            {
                entered.Set();
                if (!release.Wait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Timed out waiting for the claim test gate.");
                var table = new FakeAppFunctionTable
                {
                    OnDispose = () => Interlocked.Increment(ref tableDisposals),
                };
                return (true, table, string.Empty);
            },
        };
        using var claimManager = new PluginManager(claimRuntime, new FakeNativeLibrary());
        Task claimTask = Task.Run(claimManager.LoadPluginList);
        try
        {
            Check(entered.Wait(TimeSpan.FromSeconds(10)), "First LoadPlugin did not reach table creation.");
            Plugin? duplicate = claimManager.LoadPlugin(0);
            Check(duplicate is null, "A concurrent LoadPlugin for the same entry must return null.");
            Check(claimRuntime.TableCreateCount == 1,
                "A concurrent LoadPlugin for the same entry must not create a second table or initialize twice.");
        }
        finally
        {
            release.Set();
            try { _ = claimTask.Wait(TimeSpan.FromSeconds(10)); }
            catch { }
        }
        Check(claimTask.Wait(TimeSpan.FromSeconds(1)), "Claim load task did not finish.");
        claimTask.GetAwaiter().GetResult();
        Check(Volatile.Read(ref tableDisposals) == 1 && claimManager.Count == 0,
            "The single failed file-backed load must release its table and leave no plugin attached.");

        string disposeDirectory = Path.Combine(root, "dispose");
        Directory.CreateDirectory(disposeDirectory);
        File.WriteAllText(Path.Combine(disposeDirectory, "PlugList.txt"), "slow.dll\n", Encoding.ASCII);
        File.WriteAllBytes(Path.Combine(disposeDirectory, "slow.dll"), Array.Empty<byte>());
        using var disposeEntered = new ManualResetEventSlim(false);
        using var disposeRelease = new ManualResetEventSlim(false);
        int disposeTableDisposals = 0;
        var disposeRuntime = new FakeRuntime(disposeDirectory, Encoding.ASCII)
        {
            TableFactory = (Plugin _, int _) =>
            {
                disposeEntered.Set();
                if (!disposeRelease.Wait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Timed out waiting for the dispose test gate.");
                var table = new FakeAppFunctionTable
                {
                    OnDispose = () => Interlocked.Increment(ref disposeTableDisposals),
                };
                return (true, table, string.Empty);
            },
        };
        var disposeManager = new PluginManager(disposeRuntime, new FakeNativeLibrary());
        Task disposeTask = Task.Run(disposeManager.LoadPluginList);
        try
        {
            Check(disposeEntered.Wait(TimeSpan.FromSeconds(10)), "Load did not reach table creation before Dispose.");
            disposeManager.Dispose();
            Check(disposeManager.Count == 0, "Dispose must remove a plugin whose table is still being created.");
        }
        finally
        {
            disposeRelease.Set();
            try { _ = disposeTask.Wait(TimeSpan.FromSeconds(10)); }
            catch { }
        }
        Check(disposeTask.Wait(TimeSpan.FromSeconds(1)), "Dispose load task did not finish.");
        disposeTask.GetAwaiter().GetResult();
        Check(disposeRuntime.TableCreateCount == 1 && Volatile.Read(ref disposeTableDisposals) == 1 &&
              disposeManager.Count == 0,
            "A load canceled by Dispose must dispose its newly created table and attach nothing.");
    });
}

static PluginAbi.PlayerProcessMessage MessageHook(
    List<string> events, string name, int? handledValue, bool throwAfter)
{
    return (nint player, ushort ident, int wParam, nint p1, nint p2, nint p3,
        nint msgObject, uint deliveryTime, nint message, ref int handled) =>
    {
        _ = player; _ = ident; _ = wParam; _ = p1; _ = p2; _ = p3;
        _ = msgObject; _ = deliveryTime; _ = message;
        events.Add(name);
        if (handledValue.HasValue) handled = handledValue.Value;
        if (throwAfter) throw new InvalidOperationException(name + " boom");
    };
}

static PluginAbi.DummyRunBegin DummyHook(List<string> events, string name, int? handledValue)
{
    return (nint dummy, ref int handled) =>
    {
        _ = dummy;
        events.Add(name);
        if (handledValue.HasValue) handled = handledValue.Value;
    };
}

static PluginAbi.ObjectProcessMessage ProcessMessageHook(
    List<string> events, string name, int? handledValue, bool throwAfter = false)
{
    return (nint instance, ushort ident, int wParam, nint p1, nint p2, nint p3,
        nint msgObject, uint deliveryTime, nint message, ref int handled) =>
    {
        _ = instance; _ = ident; _ = wParam; _ = p1; _ = p2; _ = p3;
        _ = msgObject; _ = deliveryTime; _ = message;
        events.Add(name);
        if (handledValue.HasValue) handled = handledValue.Value;
        if (throwAfter) throw new InvalidOperationException(name + " boom");
    };
}

static PluginAbi.UserCommand CommandHook(List<string> events, string name, int result)
{
    return (nint player, nint command, nint p1, nint p2, nint p3, nint p4,
        nint p5, nint p6, nint p7) =>
    {
        _ = player; _ = command; _ = p1; _ = p2; _ = p3; _ = p4; _ = p5; _ = p6; _ = p7;
        events.Add(name);
        return result;
    };
}

static int AlignUp(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

static Encoding CreateCp936() =>
    Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

static byte[] ReadCStringWithTerminator(nint pointer)
{
    if (pointer == 0) throw new InvalidOperationException("Expected a non-null ANSI string pointer.");
    var bytes = new List<byte>();
    for (int index = 0; index < 512; index++)
    {
        byte value = Marshal.ReadByte(pointer, index);
        bytes.Add(value);
        if (value == 0) return bytes.ToArray();
    }
    throw new InvalidOperationException("ANSI string was not NUL terminated within 512 bytes.");
}

static byte[]? ReadOptionalCString(nint pointer) => pointer == 0 ? null : ReadCStringWithTerminator(pointer);

static void CheckBytesWithTerminator(byte[]? actual, string expected, Encoding encoding, string label)
{
    Check(actual is not null, $"{label} must be a non-null ANSI pointer.");
    byte[] text = encoding.GetBytes(expected);
    byte[] expectedBytes = new byte[text.Length + 1];
    text.CopyTo(expectedBytes, 0);
    Check(actual!.SequenceEqual(expectedBytes), $"{label} must contain CP936 bytes plus a NUL terminator.");
}

static void WithTempDirectory(Action<string> test)
{
    string directory = Path.Combine(Path.GetTempPath(), "wave39-045-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        test(directory);
    }
    finally
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static TException ExpectThrows<TException>(Action action, string message)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException exception)
    {
        return exception;
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException(
            $"FAILED: {message} Expected {typeof(TException).Name}, got {exception.GetType().Name}.",
            exception);
    }
    throw new InvalidOperationException(
        $"FAILED: {message} Expected {typeof(TException).Name}, but no exception was thrown.");
}

sealed class FakeRuntime : IPluginRuntime, IPluginMenuRuntime
{
    private int _tableCreateCount;
    private int _menuRemoveAttempts;

    public FakeRuntime(string directory, Encoding encoding)
    {
        PluginDirectory = directory;
        LegacyEncoding = encoding;
    }

    public delegate (bool Success, IPluginAppFunctionTable? Table, string Error) TableFactoryDelegate(
        Plugin plugin, int featureFlag);

    public string PluginDirectory { get; }
    public Encoding LegacyEncoding { get; }
    public TableFactoryDelegate? TableFactory { get; init; }
    public Action<PluginManager, string>? OnLoadEmbedded { get; init; }
    public bool ThrowOnRemoveMenus { get; init; }
    public Action<Plugin>? OnRemoveMenus { get; init; }
    public int TableCreateCount => Volatile.Read(ref _tableCreateCount);
    public int MenuRemoveAttempts => Volatile.Read(ref _menuRemoveAttempts);
    public List<int> FeatureFlags { get; } = [];
    public List<FakeAppFunctionTable> CreatedTables { get; } = [];
    public List<string> Logs { get; } = [];

    public bool CreateAppFunctionTable(
        Plugin plugin, int featureFlag, out IPluginAppFunctionTable? table, out string error)
    {
        Interlocked.Increment(ref _tableCreateCount);
        FeatureFlags.Add(featureFlag);
        if (TableFactory is not null)
        {
            (bool success, IPluginAppFunctionTable? created, string message) = TableFactory(plugin, featureFlag);
            table = created;
            error = message;
            if (created is FakeAppFunctionTable fake) CreatedTables.Add(fake);
            return success;
        }
        var defaultTable = new FakeAppFunctionTable();
        CreatedTables.Add(defaultTable);
        table = defaultTable;
        error = string.Empty;
        return true;
    }

    public void LoadEmbeddedInternalPlugins(PluginManager manager, string settingsFile) =>
        OnLoadEmbedded?.Invoke(manager, settingsFile);

    public void Log(string message, bool showDialog = true)
    {
        _ = showDialog;
        lock (Logs) Logs.Add(message);
    }

    public void RemovePluginMenus(Plugin plugin)
    {
        Interlocked.Increment(ref _menuRemoveAttempts);
        OnRemoveMenus?.Invoke(plugin);
        if (ThrowOnRemoveMenus) throw new InvalidOperationException("menus boom");
    }
}

sealed class FakeAppFunctionTable : IPluginAppFunctionTable
{
    private int _disposeCount;

    public nint Pointer => (nint)0x1234;
    public int Size => 64;
    public uint Crc => 0xA1B2C3D4;
    public Action? OnDispose { get; init; }
    public bool ThrowOnDispose { get; init; }
    public int DisposeCount => Volatile.Read(ref _disposeCount);

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeCount);
        OnDispose?.Invoke();
        if (ThrowOnDispose) throw new InvalidOperationException("table boom");
    }
}

sealed class FakeNativeLibrary : IPluginNativeLibrary
{
    private int _loadCount;
    private int _freeCount;

    public int LoadCount => Volatile.Read(ref _loadCount);
    public int FreeCount => Volatile.Read(ref _freeCount);

    public nint Load(string path)
    {
        _ = path;
        Interlocked.Increment(ref _loadCount);
        return (nint)0x7777;
    }

    public bool TryGetExport(nint module, string name, out nint address)
    {
        _ = module;
        _ = name;
        address = 0;
        return false;
    }

    public void Free(nint module)
    {
        _ = module;
        Interlocked.Increment(ref _freeCount);
    }
}

sealed class FakeManagedPlugin : IManagedPlugin
{
    private int _disposeCount;

    public FakeManagedPlugin(string name)
    {
        Name = name;
    }

    public string Name { get; }
    public string Description { get; init; } = string.Empty;
    public PluginHookSet Hooks { get; init; } = new();
    public Action? OnDispose { get; init; }
    public int DisposeCount => Volatile.Read(ref _disposeCount);

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeCount);
        OnDispose?.Invoke();
    }
}
