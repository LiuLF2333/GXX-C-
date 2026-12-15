using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var events = new List<string>();
ProtectFileIndexClickPolicy.Handle(() => events.Add("Method_7F06E0"));
if (!events.SequenceEqual(["Method_7F06E0"]))
    throw new InvalidOperationException("the event must call the form refresh helper exactly once");

var expected = new InvalidOperationException("helper failure");
bool sameException = false;
try { ProtectFileIndexClickPolicy.Handle(() => throw expected); }
catch (InvalidOperationException ex) { sameException = ReferenceEquals(expected, ex); }
if (!sameException) throw new InvalidOperationException("the event propagates the helper exception unchanged");

bool nullRejected = false;
try { ProtectFileIndexClickPolicy.Handle(null!); }
catch (ArgumentNullException) { nullRejected = true; }
if (!nullRejected) throw new InvalidOperationException("the host callback is required");

Console.WriteLine("ProtectFileIndexClick checks passed.");
