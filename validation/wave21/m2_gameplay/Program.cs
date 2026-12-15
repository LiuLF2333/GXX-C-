using System;
using System.IO;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)).Replace("\r\n", "\n", StringComparison.Ordinal);

string dummy = Read("ObjDummy.cs");
string actor = Read("CustomActor.cs");
string dummyPas = Read("ObjDummy.pas");
string actorPas = Read("CustomActor.pas");
string portable = Read("StagedPortableAudit.csproj");

// The audit is intentionally source backed: these gameplay units still require
// the full server/client host and must not be pulled into the portable build.
Check(dummy.Contains("public class TDummyObject : TPlayObject", StringComparison.Ordinal),
    "ObjDummy preserves the TPlayObject runtime boundary");
Check(dummy.Contains("TPlayObject/TBaseObject", StringComparison.Ordinal) &&
      dummy.Contains("map environments", StringComparison.Ordinal),
    "ObjDummy documents its unresolved engine/map dependencies");
Check(actor.Contains("public class CustomActor : Actor", StringComparison.Ordinal),
    "CustomActor preserves the Actor runtime boundary");
Check(actor.Contains("Rendering and effect creation still require", StringComparison.Ordinal) &&
      actor.Contains("HGE rendering", StringComparison.Ordinal),
    "CustomActor documents renderer/effect host dependencies");

// Ensure behavior-bearing methods are present in both sides of the migration;
// a placeholder-only class is an integration failure.
foreach (string method in new[] { "Start", "Run", "StartPickUpItem", "GotoPath" })
    Check(dummy.Contains(method, StringComparison.Ordinal), $"ObjDummy keeps {method}");
foreach (string method in new[] { "CalcActorFrame", "Run", "LoadSurface", "Saying" })
    Check(actor.Contains(method, StringComparison.Ordinal), $"CustomActor keeps {method}");
Check(dummyPas.Contains("TDummyObject.Start", StringComparison.Ordinal) &&
      dummyPas.Contains("TDummyObject.Run", StringComparison.Ordinal),
    "Delphi ObjDummy anchors remain available");
Check(actorPas.Contains("TCustomActor.CalcActorFrame", StringComparison.Ordinal) &&
      actorPas.Contains("TCustomActor.Run", StringComparison.Ordinal),
    "Delphi CustomActor anchors remain available");

// Portable audit must continue to exclude these units until concrete host
// composition exists; this prevents accidental compilation of partial gameplay.
Check(portable.Contains("staged\\Client-HGE\\CustomActor.cs", StringComparison.Ordinal) &&
      portable.Contains("staged\\M2Engine\\ObjDummy.cs", StringComparison.Ordinal),
    "portable audit excludes the two integration-boundary units");
Console.WriteLine("Wave21 M2 gameplay integration boundary checks passed.");
