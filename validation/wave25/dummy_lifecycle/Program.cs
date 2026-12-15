using System;
using System.IO;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static int IndexAfter(string source, string first, string second, string context)
{
    int left = source.IndexOf(first, StringComparison.Ordinal);
    int right = source.IndexOf(second, StringComparison.Ordinal);
    Require(left >= 0 && right >= 0 && left < right, $"{context}: expected '{first}' before '{second}'");
    return right;
}

string portRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
string csRoot = Path.Combine(portRoot, "staged", "M2Engine");
string pasRoot = Path.GetFullPath(Path.Combine(portRoot, "..", "M2Engine"));
string cs = File.ReadAllText(Path.Combine(csRoot, "ObjDummy.cs"));
string pas = File.ReadAllText(Path.Combine(pasRoot, "ObjDummy.pas"));
string baseCs = File.ReadAllText(Path.Combine(csRoot, "ObjBase.cs"));
string basePas = File.ReadAllText(Path.Combine(pasRoot, "ObjBase.pas"));

// Start/Stop are idempotent and reset the script recursion guard before label dispatch.
Require(cs.Contains("if (m_boStart) return;", StringComparison.Ordinal), "C# Start is idempotent");
Require(cs.Contains("if (!m_boStart) return;", StringComparison.Ordinal), "C# Stop is idempotent");
IndexAfter(cs, "m_boStart = true;", "m_nScriptGotoCount = 0;", "C# Start");
IndexAfter(cs, "m_nScriptGotoCount = 0;", "NpcRuntime.GotoLabel(this, \"@DummyStart\", false)", "C# Start label");
IndexAfter(cs, "m_boStart = false;", "m_nAutoGotoX = m_nAutoGotoY = -1;", "C# Stop");
IndexAfter(cs, "m_nAutoGotoX = m_nAutoGotoY = -1;", "NpcRuntime.GotoLabel(this, \"@DummyStop\", false)", "C# Stop label");
Require(pas.Contains("if not m_boStart then", StringComparison.Ordinal) && pas.Contains("@DummyStart", StringComparison.Ordinal), "Delphi Start anchor");
Require(pas.Contains("if m_boStart then", StringComparison.Ordinal) && pas.Contains("@DummyStop", StringComparison.Ordinal), "Delphi Stop anchor");

// Walk dispatches the script label first, then delegates movement and always updates pacing.
IndexAfter(cs, "NpcRuntime.GotoLabel(this, \"@Run\", false);", "bool result = base.Walk(nIdent);", "C# Walk run label/delegate");
Require(cs.Contains("bool result = base.Walk(nIdent);\r\n        m_dwMoveTimeTick = Runtime.TickCount;", StringComparison.Ordinal) ||
        cs.Contains("bool result = base.Walk(nIdent);\n        m_dwMoveTimeTick = Runtime.TickCount;", StringComparison.Ordinal),
    "C# Walk pacing");
Require(pas.Contains("g_FunctionNPC.GotoLable(Self, '@Run', False)", StringComparison.Ordinal), "Delphi @Run walk anchor");
Require(pas.Contains("Result := inherited Walk(nIdent);", StringComparison.Ordinal), "Delphi inherited Walk anchor");

// Initialize is one-shot; magic levels are clamped before map/status/luck initialization.
Require(cs.Contains("if (m_boInitialized) return;", StringComparison.Ordinal), "C# Initialize is idempotent");
IndexAfter(cs, "m_boInitialized = true;", "for (int i = 0; i < m_MagicList.Count; i++)", "C# Initialize magic clamp");
IndexAfter(cs, "userMagic.btLevel = 0;", "base.Initialize();", "C# Initialize map/status/luck");
Require(pas.Contains("if not m_boInitialized then", StringComparison.Ordinal), "Delphi Initialize guard");
IndexAfter(pas, "m_boInitialized := True;", "AbilCopyToWAbil();", "Delphi Initialize ability copy");
IndexAfter(pas, "AbilCopyToWAbil();", "m_boAddtoMapFail := True;", "Delphi Initialize map setup");

// Ability projection is real Delphi behavior. The staged base currently has no
// m_Abil/m_WAbil model or AbilCopyToWAbil operation; keep this as a fail-closed
// source check so a future implementation must add an explicit host operation.
Require(basePas.Contains("procedure AbilCopyToWAbil();", StringComparison.Ordinal), "Delphi ability-copy declaration");
Require(basePas.Contains("m_WAbil := m_Abil;", StringComparison.Ordinal), "Delphi ability-copy assignment");
Require(baseCs.Contains("public virtual void Initialize()", StringComparison.Ordinal), "C# base Initialize anchor");
Require(!baseCs.Contains("AbilCopyToWAbil", StringComparison.Ordinal), "C# ability copy remains an explicit host gap");
Require(!cs.Contains("AbilCopyToWAbil", StringComparison.Ordinal), "C# ObjDummy does not fake ability copy");

Console.WriteLine("ObjDummy lifecycle source checks passed (ability-copy host gap recorded).");
