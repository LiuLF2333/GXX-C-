using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var group = new TGameZone { GroupCaption = "East", Checked = true };
var host = new RecordingHost { SelectedNodeData = group };
host.SeedEnabledAndText();
TFrmMainTreeViewGameListClick.Execute(host);
Check(ReferenceEquals(host.GameZoneSelected, group), "group selection reference");
Check(host.GroupCaption == "East" && host.GroupCaption1 == "East", "group captions");
Check(host.ExpandChecked, "group expanded checkbox state");
Check(host.ChangeServerCaptionEnabled && host.DeleteServerCaptionEnabled && host.AddGameEnabled && host.ExpandEnabled, "group enabled actions");
Check(!host.ChangeGameEnabled && !host.DeleteGameEnabled, "group game actions disabled");
Check(host.GameName == "old-game" && host.GameAddress == "old-address" && host.GamePort == "9000", "group leaves game controls untouched");
Check(host.Writes.SequenceEqual(new[] {
    "change-server:false", "delete-server:false", "change-game:false", "delete-game:false",
    "add-game:false", "expand-enabled:false", "selected:null", "selected:East",
    "group:East", "group1:East", "expand-checked:true", "change-server:true",
    "delete-server:true", "add-game:true", "expand-enabled:true"
}), "group write order");

var parent = new TGameZone { GroupCaption = "North" };
var game = new TGameZone {
    Parent = parent,
    GroupCaption = "display-only",
    GameName = "Realm A",
    GameAddr = "game.example",
    GamePort = 7000,
    UpdateAddr = "update.example",
    UpdatePort = 7100,
    FireWallPort = 7200,
    Checked = true
};
host = new RecordingHost { SelectedNodeData = game };
host.SeedEnabledAndText();
TFrmMainTreeViewGameListClick.Execute(host);
Check(ReferenceEquals(host.GameZoneSelected, game), "game selection reference");
Check(host.GroupCaption1 == "North", "child uses parent caption");
Check(host.GameName == "Realm A" && host.GameAddress == "game.example" && host.GamePort == "7000", "game fields");
Check(host.UpdateAddress == "update.example" && host.UpdatePort == "7100" && host.FirewallPort == "7200", "update/firewall fields");
Check(host.ChangeGameEnabled && host.DeleteGameEnabled && !host.AddGameEnabled && !host.ExpandEnabled, "game action state");
Check(host.ExpandChecked, "game selection does not change expand check state");
Check(host.Writes.SequenceEqual(new[] {
    "change-server:false", "delete-server:false", "change-game:false", "delete-game:false",
    "add-game:false", "expand-enabled:false", "selected:null", "selected:Realm A",
    "group1:North", "game-name:Realm A", "game-address:game.example", "game-port:7000",
    "update-address:update.example", "update-port:7100", "firewall-port:7200",
    "change-game:true", "delete-game:true"
}), "game write order");

// A root game node does not overwrite GroupCaption1; this is a stale-control behavior
// in the Delphi body and must survive the port.
host = new RecordingHost { SelectedNodeData = new TGameZone { GameName = "Root Realm" } };
host.GroupCaption1 = "stale group";
host.ExpandChecked = true;
TFrmMainTreeViewGameListClick.Execute(host);
Check(host.GroupCaption1 == "stale group", "root game keeps previous parent caption");
Check(host.ExpandChecked, "game node does not assign expand checked");

host = new RecordingHost { SelectedNodeData = null };
host.SeedEnabledAndText();
TFrmMainTreeViewGameListClick.Execute(host);
Check(host.GameZoneSelected is null, "no selected node clears selected zone");
Check(!host.ChangeServerCaptionEnabled && !host.DeleteServerCaptionEnabled && !host.ChangeGameEnabled &&
      !host.DeleteGameEnabled && !host.AddGameEnabled && !host.ExpandEnabled, "no node disables actions");
Check(host.GameName == "old-game" && host.GroupCaption == "old-group", "no node does not clear text");
Check(host.Writes.SequenceEqual(new[] {
    "change-server:false", "delete-server:false", "change-game:false", "delete-game:false",
    "add-game:false", "expand-enabled:false", "selected:null"
}), "no-node write order");

Console.WriteLine("MakeGameLogin fragment 096 compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : ITreeViewGameListClickHost
{
    private TGameZone? _selected;
    private bool _changeServerCaptionEnabled;
    private bool _deleteServerCaptionEnabled;
    private bool _changeGameEnabled;
    private bool _deleteGameEnabled;
    private bool _addGameEnabled;
    private bool _expandEnabled;
    private bool _expandChecked;
    private string _groupCaption = string.Empty;
    private string _groupCaption1 = string.Empty;
    private string _gameName = string.Empty;
    private string _gameAddress = string.Empty;
    private string _gamePort = string.Empty;
    private string _updateAddress = string.Empty;
    private string _updatePort = string.Empty;
    private string _firewallPort = string.Empty;

    public TGameZone? SelectedNodeData { get; init; }
    public List<string> Writes { get; } = new();
    public TGameZone? GameZoneSelected { get => _selected; set { _selected = value; Writes.Add($"selected:{value?.GameName switch { "" => value.GroupCaption, null => "null", var name => name }}"); } }
    public bool ChangeServerCaptionEnabled { get => _changeServerCaptionEnabled; set { _changeServerCaptionEnabled = value; Writes.Add($"change-server:{Bool(value)}"); } }
    public bool DeleteServerCaptionEnabled { get => _deleteServerCaptionEnabled; set { _deleteServerCaptionEnabled = value; Writes.Add($"delete-server:{Bool(value)}"); } }
    public bool ChangeGameEnabled { get => _changeGameEnabled; set { _changeGameEnabled = value; Writes.Add($"change-game:{Bool(value)}"); } }
    public bool DeleteGameEnabled { get => _deleteGameEnabled; set { _deleteGameEnabled = value; Writes.Add($"delete-game:{Bool(value)}"); } }
    public bool AddGameEnabled { get => _addGameEnabled; set { _addGameEnabled = value; Writes.Add($"add-game:{Bool(value)}"); } }
    public bool ExpandEnabled { get => _expandEnabled; set { _expandEnabled = value; Writes.Add($"expand-enabled:{Bool(value)}"); } }
    public bool ExpandChecked { get => _expandChecked; set { _expandChecked = value; Writes.Add($"expand-checked:{Bool(value)}"); } }
    public string GroupCaption { get => _groupCaption; set { _groupCaption = value; Writes.Add($"group:{value}"); } }
    public string GroupCaption1 { get => _groupCaption1; set { _groupCaption1 = value; Writes.Add($"group1:{value}"); } }
    public string GameName { get => _gameName; set { _gameName = value; Writes.Add($"game-name:{value}"); } }
    public string GameAddress { get => _gameAddress; set { _gameAddress = value; Writes.Add($"game-address:{value}"); } }
    public string GamePort { get => _gamePort; set { _gamePort = value; Writes.Add($"game-port:{value}"); } }
    public string UpdateAddress { get => _updateAddress; set { _updateAddress = value; Writes.Add($"update-address:{value}"); } }
    public string UpdatePort { get => _updatePort; set { _updatePort = value; Writes.Add($"update-port:{value}"); } }
    public string FirewallPort { get => _firewallPort; set { _firewallPort = value; Writes.Add($"firewall-port:{value}"); } }

    public void SeedEnabledAndText()
    {
        Writes.Clear();
        _changeServerCaptionEnabled = _deleteServerCaptionEnabled = _changeGameEnabled = _deleteGameEnabled = _addGameEnabled = _expandEnabled = true;
        _expandChecked = true;
        _groupCaption = "old-group";
        _groupCaption1 = "old-group1";
        _gameName = "old-game";
        _gameAddress = "old-address";
        _gamePort = "9000";
        _updateAddress = "old-update";
        _updatePort = "9001";
        _firewallPort = "9002";
    }

    private static string Bool(bool value) => value ? "true" : "false";
}
