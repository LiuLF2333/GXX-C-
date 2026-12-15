using System;
using System.IO;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
string cs = File.ReadAllText(Path.Combine(root, "staged/M2Engine/ObjDummy.cs"));
string pas = File.ReadAllText(Path.Combine(root, "../M2Engine/ObjDummy.pas"));

Check(cs.Contains("if (!(m_btJob == 2", StringComparison.Ordinal), "taoist path pause guard remains");
Check(cs.Contains("&& GotoNext())", StringComparison.Ordinal), "successful GotoNext gates the early exit");
Check(cs.Contains("m_boAutoPickUpItem && StartPickUpItem(true, true, 0)", StringComparison.Ordinal), "pickup flow remains after path handling");
Check(cs.Contains("if (m_nAutoGotoX >= 0 && m_nAutoGotoX == m_nCurrX && m_nAutoGotoY == m_nCurrY)", StringComparison.Ordinal), "arrival clears both auto-goto coordinates");
Check(cs.Contains("private static uint TickDiff(uint then, uint now)", StringComparison.Ordinal), "unsigned attack tick helper remains explicit");
Check(pas.Contains("if not ((m_btJob = 2)", StringComparison.Ordinal), "Delphi taoist path pause anchor remains");
Check(pas.Contains("if m_boAutoPickUpItem and StartPickUpItem(True, True, 0)", StringComparison.Ordinal), "Delphi pickup ordering anchor remains");
Console.WriteLine("ObjDummy movement parity checks passed.");




