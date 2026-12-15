using System;
using System.IO;
using System.Linq;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException("FAILED: " + message);
}

var pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
var projection = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "BaseObjectPickupState.cs"));
var baseSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.cs"));
Check(pas.Contains("m_SelItemObject: TItemObject", StringComparison.Ordinal), "Delphi current item field anchor");
Check(pas.Contains("m_PickUpItemFailList: TList", StringComparison.Ordinal), "Delphi failed item list anchor");
Check(pas.Contains("m_SelItemObject := nil", StringComparison.Ordinal), "Delphi constructor clears current item");
Check(pas.Contains("m_PickUpItemFailList := TList.Create", StringComparison.Ordinal), "Delphi constructor creates list");
Check(pas.Contains("m_PickUpItemFailList.Free", StringComparison.Ordinal), "Delphi destructor owns the list container");
Check(baseSource.Contains("public partial class TBaseObject", StringComparison.Ordinal), "field owner is the shared base actor");
Check(projection.Contains("ItemObject? m_SelItemObject", StringComparison.Ordinal), "C# nullable item projection");
Check(projection.Contains("List<ItemObject> m_PickUpItemFailList", StringComparison.Ordinal), "C# ordered reference list projection");
Check(projection.Contains("non-owning reference list", StringComparison.Ordinal), "ownership semantics documented");
Console.WriteLine("Wave24 pickup state checks passed");
