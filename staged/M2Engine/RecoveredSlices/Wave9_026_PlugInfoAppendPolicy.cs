namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Mirrors uFrmPlugManager.RefreshPlugInfo: the Delphi helper appends rows to
/// the memo and leaves clearing to its event caller.
/// </summary>
public static class Wave9_026_PlugInfoAppendPolicy
{
    public static void Append(
        IList<string> lines,
        string description,
        string registeredMenus,
        string conditionCommands,
        string actionCommands)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(registeredMenus);
        ArgumentNullException.ThrowIfNull(conditionCommands);
        ArgumentNullException.ThrowIfNull(actionCommands);

        lines.Add(description);
        if (registeredMenus.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("注册菜单:");
            lines.Add(registeredMenus);
        }

        if (conditionCommands.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("自定义NPC检测命令:");
            lines.Add(conditionCommands);
        }

        if (actionCommands.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("自定义NPC执行命令:");
            lines.Add(actionCommands);
        }
    }
}
