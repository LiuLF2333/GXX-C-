using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
var handler = new TSerialWindowsCharacterCreation(host);

handler.DccCloseClick("DccWarrior");
handler.DccCloseClick("DccWizzard");
handler.DccCloseClick("DccMonk");
Check(host.Events.SequenceEqual(["job:0", "job:1", "job:2"]), "class controls map to Delphi job indexes");

host.Events.Clear();
handler.DccCloseClick("DccMale");
handler.DccCloseClick("DccFemale");
Check(host.Events.SequenceEqual(["sex:0", "sex:1"]), "sex controls map to Delphi sex indexes");

host.Events.Clear();
handler.DccCloseClick("DccClose");
handler.DccCloseClick("DccOk");
Check(host.Events.SequenceEqual(["close", "confirm"]), "close and confirm route to distinct scene methods");

host.Events.Clear();
handler.DccCloseClick("DccFemale ");
handler.DccCloseClick(null);
handler.DccCloseClick("unrelated control");
Check(host.Events.Count == 0, "unknown sender does not call the scene");

Console.WriteLine("SerialWindows character-creation routing checks passed.");

sealed class TestHost : ISerialWindowsCharacterCreationHost
{
    public List<string> Events { get; } = [];
    public void SelectNewJob(int job) => Events.Add($"job:{job}");
    public void SelectNewSex(int sex) => Events.Add($"sex:{sex}");
    public void CloseNewCharacter() => Events.Add("close");
    public void ConfirmNewCharacter() => Events.Add("confirm");
}
