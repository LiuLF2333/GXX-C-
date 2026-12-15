using System;
using System.IO;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
var cs = File.ReadAllText(Path.Combine(root, "staged/M2Engine/ObjDummy.cs"));
var pas = File.ReadAllText(Path.Combine(root, "../M2Engine/ObjDummy.pas"));
var m2share = File.ReadAllText(Path.Combine(root, "../M2Engine/M2Share.pas"));

// Pickup ordering and failure-list semantics must stay source-backed.
Check(cs.Contains("if (m_boDeath || m_boGhost || !InventoryRuntime.IsEnoughBag(this))", StringComparison.Ordinal), "pickup rejects death/ghost/full bag");
Check(cs.Contains("m_PickUpItemFailList.Clear();", StringComparison.Ordinal), "pickup clears failed-item list on reset/block");
Check(cs.Contains("GetMovingObjectEx(this", StringComparison.Ordinal), "pickup checks moving-object blocker before pathing");
Check(cs.Contains("if (!GotoNextOne(selectedItem.MapX, selectedItem.MapY, true))", StringComparison.Ordinal), "pickup uses GotoNextOne and drops invalid item");
Check(cs.Contains("DoPickUpItem(m_nCurrX, m_nCurrY, m_SelItemObject, false, false)", StringComparison.Ordinal), "pickup executes only on matching coordinates");
Check(pas.Contains("if DoPickUpItem(m_nCurrX, m_nCurrY, m_SelItemObject, False, False)", StringComparison.Ordinal), "Delphi pickup coordinate anchor");

// Movement pacing and callbacks preserve Delphi ordering.
Check(cs.Contains("public override bool WalkToNext(int nX, int nY)", StringComparison.Ordinal), "WalkToNext override present");
Check(cs.Contains("m_dwMoveTimeTick = Runtime.TickCount;", StringComparison.Ordinal), "movement updates move tick");
Check(cs.Contains("public override bool RunToNext(int nX, int nY)", StringComparison.Ordinal), "RunToNext override present");
Check(cs.Contains("m_boDuanJin || m_boCobwebWindingStatus", StringComparison.Ordinal), "slow movement status forces walk");
Check(cs.Contains("m_nAutoGotoX = m_nAutoGotoY = -1;", StringComparison.Ordinal), "space/stop reset auto-goto state");
Check(cs.Contains("NpcRuntime.GotoLabel(this, \"@DummyStart\", false)", StringComparison.Ordinal), "start callback preserved");
Check(cs.Contains("NpcRuntime.GotoLabel(this, \"@DummyStop\", false)", StringComparison.Ordinal), "stop callback preserved");

// Wondering/Run order: pickup occurs before wandering movement and target-path handling.
Check(cs.Contains("if (m_boAutoPickUpItem && StartPickUpItem(true, true, 0))", StringComparison.Ordinal), "auto-pickup gate remains");
Check(cs.Contains("private void ClearAutoGotoTargetIfReached()", StringComparison.Ordinal), "arrival reset helper present");
Check(cs.Contains("if (m_MovePath.Length > 0)", StringComparison.Ordinal), "path movement branch present");
Check(cs.Contains("PluginRuntime.HookRunBegin(this, ref pluginHandled)", StringComparison.Ordinal), "plugin begin hook remains before target processing");
Check(pas.Contains("g_PluginManager.HookDummyObjectRunBegin(Self, boReturn)", StringComparison.Ordinal), "Delphi plugin begin hook anchor");
Check(pas.Contains("if m_boAutoPickUpItem and StartPickUpItem(True, True, 0)", StringComparison.Ordinal), "Delphi auto-pickup ordering anchor");

// TickDiff is unsigned wrap arithmetic; the source intentionally omits +1.
Check(cs.Contains("private static uint TickDiff(uint then, uint now)", StringComparison.Ordinal), "unsigned TickDiff helper present");
Check(cs.Contains("uint.MaxValue - then + now", StringComparison.Ordinal), "TickDiff preserves Delphi wrap expression");
Check(m2share.Contains("function tick_diff(tick_start, tick_end: Cardinal): Cardinal", StringComparison.Ordinal), "Delphi tick_diff declaration anchor");

Console.WriteLine("Wave22 ObjDummy movement checks passed.");


