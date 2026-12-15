using System;
using System.IO;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
string pas = File.ReadAllText(Path.Combine(root, "M2Engine", "ObjBase.pas"));
string cs = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "M2Engine", "RecoveredSlices", "ObjDummyPickupFind.cs"));
Check(pas.Contains("function TAnimalObject.FindPickUpItem", StringComparison.Ordinal), "Delphi method anchor");
Check(pas.Contains("MyGetTickCount - ItemObject.m_dwCanPickUpTick < PickScatterToPickTime", StringComparison.Ordinal), "grace-period anchor");
Check(pas.Contains("Abs(VisibleMapItem.nX - m_nCurrX) <= 6", StringComparison.Ordinal), "pickup range anchor");
Check(pas.Contains("if n02 < n01", StringComparison.Ordinal), "strict nearest-item tie anchor");
Check(cs.Contains("VisibleGroundItems.Snapshot()", StringComparison.Ordinal), "ordered visible-item snapshot");
Check(cs.Contains("ItemObject item = (ItemObject)visible.BaseObject", StringComparison.Ordinal), "casts Delphi BaseObject rather than the index key");
Check(cs.Contains("unchecked(Runtime.TickCount - item.CanPickUpTick)", StringComparison.Ordinal), "unchecked tick subtraction");
Check(cs.Contains("distance < nearestDistance", StringComparison.Ordinal), "strict Manhattan comparison");
Check(cs.Contains("CheckCanPickItem(item)", StringComparison.Ordinal), "host eligibility callback");
Check(cs.Contains("runtime.ReportPickupException(this, nameof(FindPickUpItem), exception, errorStage)", StringComparison.Ordinal), "Delphi catch/log boundary retains the failure stage");
Console.WriteLine("Wave24 FindPickUpItem checks passed.");
