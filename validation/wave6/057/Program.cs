using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(!HeroCanSendPolicy.CanSend(new(false, false, false)), "nil master blocks send");
Check(!HeroCanSendPolicy.CanSend(new(true, true, false)), "offline master blocks send");
Check(!HeroCanSendPolicy.CanSend(new(true, false, true)), "dummy master blocks send");
Check(HeroCanSendPolicy.CanSend(new(true, false, false)), "live non-dummy master allows send");
Check(!HeroCanSendPolicy.CanSend(new(false, true, true)), "all negative conditions remain blocked");
Console.WriteLine("Hero CanSend checks passed.");
