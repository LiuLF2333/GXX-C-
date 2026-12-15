using System;
using System.IO;

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
string csharpRoot = Path.Combine(root, "staged", "M2Engine");
string pascalRoot = Path.GetFullPath(Path.Combine(root, "..", "M2Engine"));
string dummy = File.ReadAllText(Path.Combine(csharpRoot, "ObjDummy.cs"));
string player = File.ReadAllText(Path.Combine(csharpRoot, "ObjPlayer.cs"));
string npcSlice = File.ReadAllText(Path.Combine(csharpRoot, "ObjNpc.cs"));
string npcActions = File.ReadAllText(Path.Combine(csharpRoot, "NpcActionCmd.cs"));
string pascal = File.ReadAllText(Path.Combine(pascalRoot, "ObjNpc.pas"));
string share = File.ReadAllText(Path.Combine(pascalRoot, "M2Share.pas"));

Require(pascal.Contains("TNormNpc = class", StringComparison.Ordinal), "Delphi TNormNpc declaration missing");
Require(pascal.Contains("TMerchant = class(TNormNpc)", StringComparison.Ordinal), "Delphi TMerchant declaration missing");
Require(pascal.Contains("function GotoLable(Player: TPlayObject", StringComparison.Ordinal), "Delphi GotoLable contract missing");
Require(share.Contains("g_FunctionNPC", StringComparison.Ordinal), "Delphi g_FunctionNPC global missing");
Require(dummy.Contains("IDummyNpcRuntime NpcRuntime", StringComparison.Ordinal), "TDummyObject must expose its injected NPC runtime");
Require(dummy.Contains("IDummyNpcRuntime npcRuntime", StringComparison.Ordinal), "TDummyObject constructor must require the NPC runtime");
Require(dummy.Contains("NpcRuntime.GotoLabel(this, \"@DummyStart\", false)", StringComparison.Ordinal), "DummyStart must dispatch through the injected NPC runtime");
Require(dummy.Contains("NpcRuntime.GotoLabel(this, \"@DummyStop\", false)", StringComparison.Ordinal), "DummyStop must dispatch through the injected NPC runtime");
Require(dummy.Contains("NpcRuntime.GotoLabel(this, \"@Run\", false)", StringComparison.Ordinal), "Run must dispatch through the injected NPC runtime");
Require(dummy.Contains("NpcRuntime.GotoLabel(this, \"@Walk\", false)", StringComparison.Ordinal), "Walk must dispatch through the injected NPC runtime");
Require(player.Contains("m_nScriptGotoCount", StringComparison.Ordinal), "TPlayObject script recursion counter field is missing");
Require(pascal.Contains("m_nScriptGotoCount", StringComparison.Ordinal), "Delphi script recursion counter anchor is missing");
Require(npcSlice.Contains("Script execution itself belongs to the host", StringComparison.Ordinal), "C# NPC slice must document host-owned script execution");
Require(npcActions.Contains("bool GotoLabel(INpcActionPlayer player", StringComparison.Ordinal), "C# NPC action host boundary missing");
Require(!File.Exists(Path.Combine(csharpRoot, "TMerchant.cs")), "A TMerchant stub must not be introduced");
Console.WriteLine("ObjDummy NPC runtime-boundary audit passed: Delphi TMerchant/GotoLable anchors and explicit C# host injection are recorded.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
