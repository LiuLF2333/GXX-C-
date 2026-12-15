using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

InvalidSelectionPreservesMessageAndFocusOrder();
ValidationReadsEveryFieldBeforeCheckingAndStopsAtFirstError();
InvalidPortsUseDelphiDefaultAndExactBounds();
SuccessWritesFieldsThenRebuildsAndSetsFlagsInOrder();
MissingParentPreservesExistingCheckedValue();
IntegerAndTrimSemantics();
Console.WriteLine("MakeGameLogin fragment 054 behavior checks passed.");

static void InvalidSelectionPreservesMessageAndFocusOrder()
{
    var host = new FakeHost { SelectedGameZone = null };
    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.RejectedSelection, "nil selected zone rejected");
    Check(host.Events.SequenceEqual(new[]
    {
        "message:请选择一个正确的游戏区！！！:提示信息:64", "focus:GameListTree"
    }), "selection error message precedes tree focus");
    Check(host.Reads.Count == 0 && !host.Events.Contains("rebuild"), "invalid selection reads no controls and mutates nothing");

    host = new FakeHost { SelectedGameZone = new FakeZone { GameName = "Already a game" } };
    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.RejectedSelection, "selected game node rejected");
    Check(host.Events.SequenceEqual(new[]
    {
        "message:请选择一个正确的游戏区！！！:提示信息:64", "focus:GameListTree"
    }), "non-empty selected zone follows same early failure path");
}

static void ValidationReadsEveryFieldBeforeCheckingAndStopsAtFirstError()
{
    var host = ValidHost();
    host.Inputs[GameListChangeInput.GameName] = " \t ";
    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.InvalidName, "empty trimmed name rejected");
    Check(host.Reads.SequenceEqual(Enum.GetValues<GameListChangeInput>()), "all six inputs read in source order before validation");
    Check(host.Events.TakeLast(2).SequenceEqual(new[]
    {
        "message:服务器名称，输入不正确！！！:提示信息:64", "focus:GameName"
    }), "first validation failure displays exact message before focusing input");
    Check(host.Zone!.MutationLog.Count == 0 && !host.Events.Contains("rebuild"), "invalid input never mutates selected zone");

    host = ValidHost();
    host.Inputs[GameListChangeInput.GameAddress] = "\r\n ";
    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.InvalidAddress, "empty trimmed address rejected");
    Check(host.Events.TakeLast(2).SequenceEqual(new[]
    {
        "message:服务器地址，输入不正确！！！:提示信息:64", "focus:GameAddress"
    }), "address failure stops before port failure and focuses address");
}

static void InvalidPortsUseDelphiDefaultAndExactBounds()
{
    foreach ((string value, GameListChangeResult expected) in new[]
    {
        ("bad", GameListChangeResult.InvalidPort), ("1023", GameListChangeResult.InvalidPort),
        ("65536", GameListChangeResult.InvalidPort), ("1024", GameListChangeResult.Updated),
        ("65535", GameListChangeResult.Updated)
    })
    {
        var host = ValidHost();
        host.Inputs[GameListChangeInput.GamePort] = value;
        Check(TFrmMainGameListChangeHandler.Execute(host) == expected, $"game-port boundary '{value}'");
        if (expected == GameListChangeResult.InvalidPort)
        {
            Check(host.Events.TakeLast(2).SequenceEqual(new[]
            {
                "message:服务器端口，输入不正确！！！:提示信息:64", "focus:GamePort"
            }), "port error text and focus order");
            Check(host.Zone!.MutationLog.Count == 0, "bad game port has no partial record write");
        }
    }

    var malformedOptionalPorts = ValidHost();
    malformedOptionalPorts.Inputs[GameListChangeInput.UpdatePort] = "bad";
    malformedOptionalPorts.Inputs[GameListChangeInput.FirewallPort] = "999999999999";
    Check(TFrmMainGameListChangeHandler.Execute(malformedOptionalPorts) == GameListChangeResult.Updated,
        "optional ports are not validated");
    Check(malformedOptionalPorts.Zone!.UpdatePort == 0 && malformedOptionalPorts.Zone.FireWallPort == 0,
        "malformed optional ports use StrToIntDef default zero");
}

static void SuccessWritesFieldsThenRebuildsAndSetsFlagsInOrder()
{
    var host = ValidHost();
    host.Inputs[GameListChangeInput.GameName] = "  North  ";
    host.Inputs[GameListChangeInput.GameAddress] = "  10.1.2.3  ";
    host.Inputs[GameListChangeInput.GamePort] = " 1024 ";
    host.Inputs[GameListChangeInput.UpdateAddress] = " \t ";
    host.Inputs[GameListChangeInput.UpdatePort] = "-8";
    host.Inputs[GameListChangeInput.FirewallPort] = "70000";
    host.ChangeButtonEnabled = true;

    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.Updated, "valid zone changes successfully");
    Check(host.Zone!.GroupCaption == "North" && host.Zone.GameName == "North" && host.Zone.GameAddr == "10.1.2.3",
        "name/address trimmed and stored in corresponding fields");
    Check(host.Zone.GamePort == 1024 && host.Zone.UpdateAddr == "127.0.0.1" && host.Zone.UpdatePort == -8 && host.Zone.FireWallPort == 70000,
        "port range applies only to game port, empty update address gets default");
    Check(host.Zone.Checked, "zone checked state inherited from parent");
    Check(host.Zone.MutationLog.SequenceEqual(new[]
    {
        "GroupCaption", "GameName", "GameAddr", "GamePort", "UpdateAddr", "UpdatePort", "FireWallPort", "Checked", "UpdateAddr"
    }), "record writes preserve Delphi field assignment order and fallback write");
    Check(host.Events.TakeLast(3).SequenceEqual(new[] { "rebuild", "button:false", "resources:true" }),
        "tree rebuild precedes disable-button and dirty-flag updates");
}

static void MissingParentPreservesExistingCheckedValue()
{
    var host = ValidHost();
    host.Zone!.Parent = null;
    host.Zone!.Checked = true;
    host.Zone.MutationLog.Clear();
    Check(TFrmMainGameListChangeHandler.Execute(host) == GameListChangeResult.Updated, "zone without parent updates");
    Check(host.Zone.Checked && !host.Zone.MutationLog.Contains("Checked"), "no parent means Checked is not assigned");
}

static void IntegerAndTrimSemantics()
{
    Check(TFrmMainGameListChangeHandler.StrToIntDef("0", 9) == 0, "decimal zero");
    Check(TFrmMainGameListChangeHandler.StrToIntDef("-17", 9) == -17, "signed decimal");
    Check(TFrmMainGameListChangeHandler.StrToIntDef("$400", 9) == 1024, "Delphi dollar-hex prefix");
    Check(TFrmMainGameListChangeHandler.StrToIntDef("bad", 9) == 9, "invalid conversion returns caller default");
    Check(TFrmMainGameListChangeHandler.StrToIntDef("2147483648", 9) == 9, "integer overflow returns default");
    Check(TFrmMainGameListChangeHandler.DelphiTrim(" \tvalue\r\n") == "value", "Delphi trim removes control-space edges");
    Check(TFrmMainGameListChangeHandler.DelphiTrim("\u00A0value\u00A0") == "\u00A0value\u00A0", "Delphi trim does not remove NBSP");
}

static FakeHost ValidHost()
{
    var zone = new FakeZone { Parent = new FakeZone { Checked = true } };
    return new FakeHost
    {
        SelectedGameZone = zone,
        Zone = zone,
        Inputs = new Dictionary<GameListChangeInput, string>
        {
            [GameListChangeInput.GameName] = "Game",
            [GameListChangeInput.GameAddress] = "127.0.0.1",
            [GameListChangeInput.GamePort] = "7000",
            [GameListChangeInput.UpdateAddress] = "update.example",
            [GameListChangeInput.UpdatePort] = "80",
            [GameListChangeInput.FirewallPort] = "443"
        }
    };
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeZone : IGameZoneRecord
{
    private string _groupCaption = "";
    private string _gameName = "";
    private string _gameAddr = "";
    private int _gamePort;
    private bool _checked;
    private string _updateAddr = "";
    private int _updatePort;
    private int _firewallPort;
    public List<string> MutationLog { get; } = [];
    public string GroupCaption { get => _groupCaption; set { MutationLog.Add(nameof(GroupCaption)); _groupCaption = value; } }
    public string GameName { get => _gameName; set { MutationLog.Add(nameof(GameName)); _gameName = value; } }
    public string GameAddr { get => _gameAddr; set { MutationLog.Add(nameof(GameAddr)); _gameAddr = value; } }
    public int GamePort { get => _gamePort; set { MutationLog.Add(nameof(GamePort)); _gamePort = value; } }
    public bool Checked { get => _checked; set { MutationLog.Add(nameof(Checked)); _checked = value; } }
    public string UpdateAddr { get => _updateAddr; set { MutationLog.Add(nameof(UpdateAddr)); _updateAddr = value; } }
    public int UpdatePort { get => _updatePort; set { MutationLog.Add(nameof(UpdatePort)); _updatePort = value; } }
    public int FireWallPort { get => _firewallPort; set { MutationLog.Add(nameof(FireWallPort)); _firewallPort = value; } }
    public IGameZoneRecord? Parent { get; set; }
}

sealed class FakeHost : IGameListChangeHost
{
    public IGameZoneRecord? SelectedGameZone { get; set; }
    public FakeZone? Zone { get; set; }
    public Dictionary<GameListChangeInput, string> Inputs { get; set; } = [];
    public List<GameListChangeInput> Reads { get; } = [];
    public List<string> Events { get; } = [];
    public bool ChangeButtonEnabled;
    public bool ResourcesChanged;
    public string ReadText(GameListChangeInput input) { Reads.Add(input); Events.Add("read:" + input); return Inputs[input]; }
    public void ShowMessage(string message, string caption, uint messageBoxFlags) => Events.Add($"message:{message}:{caption}:{messageBoxFlags}");
    public void SetFocus(GameListChangeFocusTarget target) => Events.Add("focus:" + target);
    public void RebuildGameTree() => Events.Add("rebuild");
    bool IGameListChangeHost.ChangeButtonEnabled { set { ChangeButtonEnabled = value; Events.Add("button:" + value.ToString().ToLowerInvariant()); } }
    bool IGameListChangeHost.ResourcesChanged { set { ResourcesChanged = value; Events.Add("resources:" + value.ToString().ToLowerInvariant()); } }
}
