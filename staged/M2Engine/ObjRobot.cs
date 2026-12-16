using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

public static class RobotAutoRunCommands
{
    public const string AutoRun = "#AUTORUN";
    public const string NpcLabelJump = "NPC";
    public const int NpcLabelJumpId = 100;
    public const string Day = "DAY";
    public const int DayId = 200;
    public const string Hour = "HOUR";
    public const int HourId = 201;
    public const string Minute = "MIN";
    public const int MinuteId = 202;
    public const string Second = "SEC";
    public const int SecondId = 203;
    public const string RunOnWeek = "RUNONWEEK";
    public const int RunOnWeekId = 300;
    public const string RunOnDay = "RUNONDAY";
    public const int RunOnDayId = 301;
    public const string RunOnHour = "RUNONHOUR";
    public const int RunOnHourId = 302;
    public const string RunOnMinute = "RUNONMIN";
    public const int RunOnMinuteId = 303;
    public const string RunOnSecond = "RUNONSEC";
    public const int RunOnSecondId = 304;
}

/// <summary>Parsed form of one #AUTORUN NPC line. The unmanaged fields default to zero as in Delphi New().</summary>
public sealed record RobotAutoRunInfo
{
    public uint RunTick { get; init; }
    public uint RunTimeLength { get; init; }
    public int RunCommand { get; init; }
    public int Method { get; init; }
    public string Param1 { get; init; } = string.Empty;
    public string Param2 { get; init; } = string.Empty;
    public string Param3 { get; init; } = string.Empty;
    public string Param4 { get; init; } = string.Empty;
    public int NumericParam1 { get; init; }
    public int NumericParam2 { get; init; }
    public int NumericParam3 { get; init; }
    public int NumericParam4 { get; init; }
    public bool Status { get; init; }
}

/// <summary>Pure parser and scheduling rules extracted from ObjRobot.LoadScript/AutoRun.</summary>
public static class RobotAutoRun
{
    /// <summary>
    /// Parses the definition-line format (space, slash, and tab delimiters). Comment lines are only
    /// those whose very first character is ';', matching the Delphi reader.
    /// </summary>
    public static bool TryParseLine(string? line, uint tickCount, out RobotAutoRunInfo? info)
    {
        info = null;
        if (string.IsNullOrEmpty(line) || line[0] == ';') return false;

        string[] tokens = SplitDelphiTokens(line, 7);
        string action = At(tokens, 0);
        string command = At(tokens, 1);
        string methodText = At(tokens, 2);
        if (!action.Equals(RobotAutoRunCommands.AutoRun, StringComparison.OrdinalIgnoreCase) ||
            !command.Equals(RobotAutoRunCommands.NpcLabelJump, StringComparison.OrdinalIgnoreCase))
            return false;

        int method = MethodId(methodText);
        string p1 = At(tokens, 3), p2 = At(tokens, 4), p3 = At(tokens, 5), p4 = At(tokens, 6);
        info = new RobotAutoRunInfo
        {
            RunTick = tickCount,
            RunTimeLength = 0,
            RunCommand = RobotAutoRunCommands.NpcLabelJumpId,
            Method = method,
            Param1 = p1,
            Param2 = p2,
            Param3 = p3,
            Param4 = p4,
            NumericParam1 = Wave9_075_RobotStrToIntDefPolicy.Parse(p1, 1),
            Status = false
        };
        return true;
    }

    /// <summary>Parses valid script lines while leaving load/path/error handling to the engine host.</summary>
    public static IReadOnlyList<RobotAutoRunInfo> ParseScript(IEnumerable<string> lines, uint tickCount)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var result = new List<RobotAutoRunInfo>();
        foreach (string line in lines)
            if (TryParseLine(line, tickCount, out RobotAutoRunInfo? info) && info is not null)
                result.Add(info);
        return result;
    }

    /// <summary>
    /// Evaluates the implemented interval methods and RUNONWEEK/RUNONDAY. Returns a new state and
    /// whether the NPC label should be jumped to. Other scheduled methods are no-ops in the Delphi unit.
    /// </summary>
    public static RobotAutoRunInfo Evaluate(
        RobotAutoRunInfo info,
        uint currentTick,
        DateTime localNow,
        int delphiDayOfWeek,
        bool hasRobotNpc,
        bool hasEnvironment,
        out bool shouldJump)
        => EvaluateCore(info, () => currentTick, localNow, delphiDayOfWeek, hasRobotNpc, hasEnvironment,
            out shouldJump);

    private static RobotAutoRunInfo EvaluateCore(
        RobotAutoRunInfo info,
        Func<uint> sampleTick,
        DateTime localNow,
        int delphiDayOfWeek,
        bool hasRobotNpc,
        bool hasEnvironment,
        out bool shouldJump)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(sampleTick);
        shouldJump = false;
        if (!hasRobotNpc || !hasEnvironment || info.RunCommand != RobotAutoRunCommands.NpcLabelJumpId) return info;

        uint elapsed = unchecked(sampleTick() - info.RunTick);
        if (elapsed <= info.RunTimeLength) return info;

        switch (info.Method)
        {
            case RobotAutoRunCommands.DayId:
            case RobotAutoRunCommands.HourId:
            case RobotAutoRunCommands.MinuteId:
            case RobotAutoRunCommands.SecondId:
            {
                uint unit = info.Method switch
                {
                    RobotAutoRunCommands.DayId => 86_400_000u,
                    RobotAutoRunCommands.HourId => 3_600_000u,
                    RobotAutoRunCommands.MinuteId => 60_000u,
                    _ => 1_000u
                };
                uint period = unchecked(unit * (uint)info.NumericParam1);
                // Delphi samples MyGetTickCount again inside the method branch, then once more
                // when storing the next-run tick below.
                elapsed = unchecked(sampleTick() - info.RunTick);
                if (elapsed > period)
                {
                    shouldJump = true;
                    return info with { RunTick = sampleTick() };
                }
                return info;
            }
            case RobotAutoRunCommands.RunOnDayId:
                return EvaluateDaily(info, localNow, out shouldJump);
            case RobotAutoRunCommands.RunOnWeekId:
                return EvaluateWeekly(info, localNow, delphiDayOfWeek, out shouldJump);
            // RUNONHOUR/RUNONMIN/RUNONSEC are empty Delphi methods.
            default:
                return info;
        }
    }

    /// <summary>Applies the due decision to the runtime, including the script-goto counter reset.</summary>
    public static RobotAutoRunInfo RunIfDue(RobotAutoRunInfo info, IRobotAutoRunHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        RobotAutoRunInfo updated = EvaluateCore(info, () => host.TickCount, host.LocalNow, host.DelphiDayOfWeek,
            host.HasRobotNpc, host.HasEnvironment, out bool shouldJump);
        if (shouldJump)
        {
            host.ResetScriptGotoCount();
            host.GotoLabel(updated.Param2, false);
        }
        return updated;
    }

    private static RobotAutoRunInfo EvaluateDaily(RobotAutoRunInfo info, DateTime now, out bool jump)
    {
        jump = false;
        string[] time = SplitDelphiTokens(info.Param1, 2, ':');
        int hour = ParseIntOr(At(time, 0), -1);
        int minute = ParseIntOr(At(time, 1), -1);
        if (hour is < 0 or > 24 || minute is < 0 or > 60) return info;

        bool status = info.Status;
        if (now.Hour == hour)
        {
            if (now.Minute == minute)
            {
                if (!status) { jump = true; status = true; }
            }
            else
            {
                status = false;
            }
        }
        return info with { Status = status };
    }

    private static RobotAutoRunInfo EvaluateWeekly(RobotAutoRunInfo info, DateTime now, int delphiDayOfWeek, out bool jump)
    {
        jump = false;
        string[] parts = SplitDelphiTokens(info.Param1, 3, ':');
        int day = ParseIntOr(At(parts, 0), -1);
        int hour = ParseIntOr(At(parts, 1), -1);
        int minute = ParseIntOr(At(parts, 2), -1);
        if (day is < 1 or > 7 || hour is < 0 or > 24 || minute is < 0 or > 60) return info;

        bool status = info.Status;
        if (delphiDayOfWeek == day && now.Hour == hour)
        {
            if (now.Minute == minute)
            {
                if (!status) { jump = true; status = true; }
            }
            else
            {
                status = false;
            }
        }
        return info with { Status = status };
    }

    private static int MethodId(string value)
    {
        if (value.Equals(RobotAutoRunCommands.Day, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.DayId;
        if (value.Equals(RobotAutoRunCommands.Hour, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.HourId;
        if (value.Equals(RobotAutoRunCommands.Minute, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.MinuteId;
        if (value.Equals(RobotAutoRunCommands.Second, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.SecondId;
        if (value.Equals(RobotAutoRunCommands.RunOnWeek, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.RunOnWeekId;
        if (value.Equals(RobotAutoRunCommands.RunOnDay, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.RunOnDayId;
        if (value.Equals(RobotAutoRunCommands.RunOnHour, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.RunOnHourId;
        if (value.Equals(RobotAutoRunCommands.RunOnMinute, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.RunOnMinuteId;
        if (value.Equals(RobotAutoRunCommands.RunOnSecond, StringComparison.OrdinalIgnoreCase)) return RobotAutoRunCommands.RunOnSecondId;
        return 0;
    }

    private static string[] SplitDelphiTokens(string input, int maxTokens, char? singleDelimiter = null)
    {
        var tokens = new List<string>(maxTokens);
        int i = 0;
        while (i < input.Length && tokens.Count < maxTokens)
        {
            while (i < input.Length && IsDelimiter(input[i], singleDelimiter)) i++;
            if (i >= input.Length) break;
            int start = i;
            while (i < input.Length && !IsDelimiter(input[i], singleDelimiter)) i++;
            tokens.Add(input[start..i]);
        }
        return tokens.ToArray();
    }

    private static bool IsDelimiter(char value, char? singleDelimiter) => singleDelimiter is { } d
        ? value == d
        : value is ' ' or '/' or '\t';

    private static string At(string[] values, int index) => index < values.Length ? values[index] : string.Empty;

    private static int ParseIntOr(string value, int fallback) =>
        Wave9_075_RobotStrToIntDefPolicy.Parse(value, fallback);
}

/// <summary>
/// Host contract needed to integrate robot autorun into the full M2 server. The original TRobotObject
/// also derives from TPlayObject and its full lifecycle, map, script engine, and global robot manager
/// remain outside this isolated behavior port.
/// </summary>
public interface IRobotAutoRunHost
{
    uint TickCount { get; }
    DateTime LocalNow { get; }
    int DelphiDayOfWeek { get; }
    bool HasRobotNpc { get; }
    bool HasEnvironment { get; }
    void ResetScriptGotoCount();
    void GotoLabel(string label, bool force);
}

