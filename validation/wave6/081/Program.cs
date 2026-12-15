using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
var input = new PartialInput(Encoding.UTF8.GetBytes("alpha\nβ"), 2);
var target = new RecordingTarget();
StringListLoadUpdatePolicy.LoadFromStream(input, target, defaultEncoding: Encoding.Latin1);
Check(input.ReadCalls == 1, "one stream read");
Check(target.Events.Count == 4 && target.Events[0] == "begin" && target.Events[2].StartsWith("text:al") && target.Events[3] == "end", "update order and short-read payload");
var failing = new RecordingTarget { ThrowInText = true };
try { StringListLoadUpdatePolicy.LoadFromStream(new PartialInput([1, 2, 3], 3), failing, defaultEncoding: Encoding.Latin1); } catch (InvalidOperationException) { }
Check(failing.Events.Count == 4 && failing.Events[0] == "begin" && failing.Events[1].StartsWith("encoding:") && failing.Events[2].StartsWith("text:") && failing.Events[3] == "end", "EndUpdate after failure");
var invalid = new RecordingTarget();
try { StringListLoadUpdatePolicy.LoadFromStream((new PartialInput([1], 2) { PositionOverride = 2 }), invalid); throw new Exception("expected"); } catch (IOException) { }
Check(invalid.Events.SequenceEqual(new[] { "begin", "end" }), "invalid size balances update");
Console.WriteLine("StringListLoadUpdatePolicy checks passed.");
static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
sealed class PartialInput(byte[] bytes, int returned) : IDelphiStringListInput { public long Size => bytes.Length; public long Position => PositionOverride; public long PositionOverride { get; init; } public int ReadCalls { get; private set; } public int Read(byte[] buffer, int offset, int count) { ReadCalls++; int n = Math.Min(returned, count); Array.Copy(bytes, 0, buffer, offset, n); return n; } }
sealed class RecordingTarget : IDelphiStringListLoadTarget { public List<string> Events { get; } = []; public bool ThrowInText { get; init; } public void BeginUpdate() => Events.Add("begin"); public void SetEncoding(Encoding encoding) => Events.Add("encoding:" + encoding.WebName); public void SetTextStr(string text) { Events.Add("text:" + text); if (ThrowInText) throw new InvalidOperationException("text"); } public void EndUpdate() => Events.Add("end"); }


