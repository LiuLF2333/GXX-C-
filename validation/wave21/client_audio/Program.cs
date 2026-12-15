using GameOfGeeM2.CSharp.ClientHge;

var indexed = new List<int>();
var named = new List<string?>();
var global = new List<int>();
var audio = new ClientActorAudioAdapter(indexed.Add, named.Add, global.Add);
if (!audio.IsFullyBound) throw new InvalidOperationException("fully bound adapter was not reported");
audio.PlaySound(12);
audio.PlaySound("wav\\hit.wav");
audio.PlaySound(null);
audio.PlaySoundGlobal(34);
if (indexed.Count != 1 || indexed[0] != 12) throw new InvalidOperationException("indexed sound was not forwarded");
if (named.Count != 2 || named[0] != "wav\\hit.wav" || named[1] is not null) throw new InvalidOperationException("named sound/null semantics changed");
if (global.Count != 1 || global[0] != 34) throw new InvalidOperationException("global sound was not forwarded");
var missing = new ClientActorAudioAdapter(playIndexed: indexed.Add);
if (missing.IsFullyBound) throw new InvalidOperationException("partially bound adapter reported fully bound");
var threw = false;
try { missing.PlaySoundGlobal(1); } catch (InvalidOperationException) { threw = true; }
if (!threw) throw new InvalidOperationException("unbound audio operation did not fail clearly");
Console.WriteLine("Client actor audio adapter checks passed.");
