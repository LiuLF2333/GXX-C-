using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

uint lastConnectTick = 100;
var calls = new Queue<uint>([20_101, 20_250]);
int activations = 0;
bool started = Wave8_046_InterMsgReconnectTickPolicy.TryActivateReconnect(
    () => calls.Dequeue(), ref lastConnectTick, () => activations++);
Check(started, "elapsed interval starts reconnect");
Check(lastConnectTick == 20_250, "store uses second tick read");
Check(calls.Count == 0, "threshold and stored timestamp use two distinct tick reads");
Check(activations == 1, "activate follows timestamp update");

lastConnectTick = uint.MaxValue - 10_000;
calls = new Queue<uint>([9_000]);
started = Wave8_046_InterMsgReconnectTickPolicy.TryActivateReconnect(
    () => calls.Dequeue(), ref lastConnectTick, () => activations++);
Check(!started && calls.Count == 0, "strict threshold with unsigned wraparound");
Check(activations == 1, "no activation at threshold");

Console.WriteLine("Wave8/046 InterMsgClient reconnect tick checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

