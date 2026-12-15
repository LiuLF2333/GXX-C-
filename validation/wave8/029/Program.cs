using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var baseClock = new Clock(0xFFFF_FFFEu);
var baseObject = new TGameObject(baseClock);
Check(baseObject.m_ObjGame == TObjGame.Obj_None, "base object kind defaults to Obj_None");
Check(baseObject.m_dwAddTime == 0xFFFF_FFFEu, "add time uses the first runtime tick");
Check(baseObject.m_nMapX == 0 && baseObject.m_nMapY == 0, "map coordinates start at zero");
Check(baseClock.Reads == 1, "base constructor reads the runtime clock once");
baseObject.Dispose();
baseObject.Dispose();
Check(baseObject.IsDisposed, "base disposal is idempotent");

var gateClock = new Clock(40);
var gate = new TGateObject(gateClock);
Check(gate.m_ObjGame == TObjGame.Obj_Gate, "gate kind overrides base kind");
Check(gate.m_dwAddTime == 40 && gate.m_dwRunTick == 41, "gate captures base and run ticks in order");
Check(gateClock.Reads == 2, "gate constructor reads the clock twice");
Check(!gate.m_boFlag && gate.m_nSMapX == -1 && gate.m_nSMapY == -1, "gate flag and source coordinates match Delphi defaults");
Check(gate.m_sSMapNO == "" && gate.m_sDMapNO == "" && gate.m_dwRunTime == 0, "gate map names and run time start empty/zero");
Check(gate.m_boCenter && gate.m_DEnvir is null && gate.m_BindNPC is null, "gate center and references match Delphi defaults");
Check(int.TryParse(gate.m_sName, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _), "gate name remains an invariant decimal identity");

var merchant = new Merchant();
gate.m_BindNPC = merchant;
gate.Dispose();
gate.Dispose();
Check(merchant.GhostCalls == 1 && gate.IsDisposed, "gate ghosts a bound merchant once before base disposal");

var retryGate = new TGateObject(new Clock(100));
var retryMerchant = new Merchant { FailFirstGhost = true };
retryGate.m_BindNPC = retryMerchant;
try
{
    retryGate.Dispose();
    throw new InvalidOperationException("ghost failure should propagate");
}
catch (ApplicationException ex) when (ex.Message == "ghost")
{
}
Check(!retryGate.IsDisposed && retryMerchant.GhostCalls == 1, "ghost failure propagates before base disposal");
retryGate.Dispose();
Check(retryGate.IsDisposed && retryMerchant.GhostCalls == 2, "failed ghost transition can be retried");

var doorClock = new Clock(72);
var door = new TDoorObject(doorClock);
Check(door.m_ObjGame == TObjGame.Obj_Door && door.m_dwAddTime == 72, "door retains base timestamp and sets door kind");
Check(door.m_n08 == 0 && door.m_Status is null, "door custom state starts zero/null");
Check(doorClock.Reads == 1, "door uses only the base clock read");

Console.WriteLine("ObjGame constructor and lifecycle checks passed.");

sealed class Clock(uint initial) : IObjGameRuntime
{
    public int Reads { get; private set; }
    public uint TickCount => unchecked(initial + (uint)Reads++);
}

sealed class Merchant : IObjGameMerchant
{
    public bool FailFirstGhost { get; init; }
    public int GhostCalls { get; private set; }

    public void MakeGhost()
    {
        GhostCalls++;
        if (FailFirstGhost && GhostCalls == 1) throw new ApplicationException("ghost");
    }
}
