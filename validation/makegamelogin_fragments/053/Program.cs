using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host();
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidGroupMessage, "focus:tree");
Assert(host.Created == 0, "invalid selected group stops before reads/create");

host.Reset();
host.SelectedZone = new TGameZone { GameName = "already-a-zone" };
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidGroupMessage, "focus:tree");

host.Reset();
host.SelectedZone = new TGameZone { Checked = true };
host.GameNameText = "   ";
host.GameAddressText = "  127.0.0.1 ";
host.GamePortText = "1024";
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidNameMessage, "focus:name");
Assert(host.Created == 0 && !host.ResourcesChanged, "invalid name does not mutate state");

host.Reset();
host.SelectedZone = new TGameZone();
host.GameNameText = " Zone A ";
host.GameAddressText = " \t ";
host.GamePortText = "1024";
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidAddressMessage, "focus:address");

host.Reset();
host.SelectedZone = new TGameZone();
host.GameNameText = "Zone A";
host.GameAddressText = "127.0.0.1";
host.GamePortText = "1023";
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidPortMessage, "focus:port");
Assert(host.Created == 0, "port below 0x400 rejected");

host.Reset();
host.SelectedZone = new TGameZone();
host.GameNameText = "Zone A";
host.GameAddressText = "localhost";
host.GamePortText = "65536";
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "message:" + TFrmMain_btnGameListAddClick.InvalidPortMessage, "focus:port");

host.Reset();
host.SelectedZone = new TGameZone { Checked = true };
host.GameNameText = "  \u00A0Zone A\u00A0  ";
host.GameAddressText = "  \u00A0192.0.2.10\u00A0 ";
host.GamePortText = " 1024 ";
host.UpdateAddressText = " \u00A0 ";
host.UpdatePortText = "invalid";
host.FirewallPortText = " 65535 ";
host.AllocateZone = true;
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "create", "attach", "rebuild", "resources:true");
Assert(host.Attached is { GameName: "\u00A0Zone A\u00A0", GroupCaption: "\u00A0Zone A\u00A0", GameAddr: "\u00A0192.0.2.10\u00A0", GamePort: 1024, Checked: true, UpdateAddr: "\u00A0", UpdatePort: 0, FireWallPort: 65535 }, "ASCII edges trimmed while NBSP is preserved in zone fields");
Assert(ReferenceEquals(host.Attached!.Parent, host.SelectedZone), "parent group assigned");

host.Reset();
host.SelectedZone = new TGameZone();
host.GameNameText = "\u00A0";
host.GameAddressText = "\u00A0";
host.GamePortText = "1024";
host.AllocateZone = true;
TFrmMain_btnGameListAddClick.Execute(host);
Assert(host.Attached is { GameName: "\u00A0", GameAddr: "\u00A0" }, "NBSP-only name and address remain non-empty under SysUtils.Trim");

host.Reset();
host.SelectedZone = new TGameZone();
host.GameNameText = "n";
host.GameAddressText = "a";
host.GamePortText = "$400";
host.AllocateZone = false;
TFrmMain_btnGameListAddClick.Execute(host);
AssertSequence(host.Events, "create", "rebuild", "resources:true");
Assert(host.Attached is null && host.Rebuilt && host.ResourcesChanged, "nil allocation still rebuilds and marks changed");

Assert(TFrmMain_btnGameListAddClick.DelphiStrToIntDef("0", -1) == 0, "zero integer");
Assert(TFrmMain_btnGameListAddClick.DelphiStrToIntDef("$FFFF", -1) == 65535, "Delphi hex syntax");
Assert(TFrmMain_btnGameListAddClick.DelphiStrToIntDef("not-a-number", 17) == 17, "invalid integer default");
Assert(TFrmMain_btnGameListAddClick.DelphiStrToIntDef("2147483648", 17) == 17, "overflow integer default");

Console.WriteLine("MakeGameLogin fragment 053 behavior checks passed.");

static void Assert(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + description);
}

static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException($"Expected [{string.Join(", ", expected)}], received [{string.Join(", ", actual)}].");
}

sealed class Host : ITFrmMainGameListAddHost
{
    public TGameZone? SelectedZone { get; set; }
    public string GameNameText { get; set; } = string.Empty;
    public string GameAddressText { get; set; } = string.Empty;
    public string GamePortText { get; set; } = string.Empty;
    public string UpdateAddressText { get; set; } = string.Empty;
    public string UpdatePortText { get; set; } = string.Empty;
    public string FirewallPortText { get; set; } = string.Empty;
    public bool AllocateZone { get; set; } = true;
    public bool Rebuilt { get; private set; }
    public int Created { get; private set; }
    public TGameZone? Attached { get; private set; }
    public List<string> Events { get; } = new();

    public void ShowInformation(string message, string caption, uint flags)
    {
        if (caption != TFrmMain_btnGameListAddClick.InformationCaption || flags != TFrmMain_btnGameListAddClick.InformationMessageBoxFlags)
            throw new InvalidOperationException("Message caption/icon do not match the Delphi handler.");
        Events.Add("message:" + message);
    }
    public void FocusGameListTree() => Events.Add("focus:tree");
    public void FocusGameName() => Events.Add("focus:name");
    public void FocusGameAddress() => Events.Add("focus:address");
    public void FocusGamePort() => Events.Add("focus:port");

    public TGameZone? CreateGameZone()
    {
        Events.Add("create");
        Created++;
        return AllocateZone ? new TGameZone() : null;
    }

    public void AttachGameZoneToGroup(TGameZone group, string name, TGameZone zone)
    {
        Events.Add("attach");
        if (!ReferenceEquals(zone.Parent, group) || zone.GameName != name)
            throw new InvalidOperationException("Zone was not initialized before attach.");
        Attached = zone;
    }

    public void RebuildGameTree()
    {
        Events.Add("rebuild");
        Rebuilt = true;
    }

    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set
        {
            _resourcesChanged = value;
            Events.Add("resources:" + value.ToString().ToLowerInvariant());
        }
    }
    private bool _resourcesChanged;

    public void Reset()
    {
        Events.Clear();
        SelectedZone = null;
        GameNameText = GameAddressText = GamePortText = UpdateAddressText = UpdatePortText = FirewallPortText = string.Empty;
        AllocateZone = true;
        _resourcesChanged = false;
        Rebuilt = false;
        Created = 0;
        Attached = null;
    }
}
