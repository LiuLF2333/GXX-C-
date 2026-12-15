using System.Text;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Pure framing policy for LoginSrv's parenthesized MAS messages.</summary>
public static class MasSockFrameParserPolicy
{
    public static IReadOnlyList<string> Drain(StringBuilder pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var result = new List<string>();
        while (true)
        {
            int open = pending.ToString().IndexOf('(');
            // ArrestStringEx returns the original receive buffer when only a
            // closing delimiter is present; retain it for the next receive.
            if (open < 0) break;
            // Delphi's ArrestStringEx leaves the complete receive buffer intact
            // when an opening delimiter has no matching close delimiter.  Do not
            // discard garbage before the opening delimiter until a full frame is
            // available; otherwise a later receive differs from the source path.
            int close = pending.ToString().IndexOf(')', open + 1);
            if (close < 0) break;
            string frame = pending.ToString(open + 1, close - open - 1);
            if (frame.Length > 0) result.Add(frame);
            pending.Remove(0, close + 1);
        }
        return result;
    }
}
