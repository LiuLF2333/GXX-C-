using System;
using System.IO;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Stream boundary matching the Size/Position/Read calls made by TStringListHelper.</summary>
public interface IDelphiStringListInput
{
    long Size { get; }
    long Position { get; }
    int Read(byte[] buffer, int offset, int count);
}

/// <summary>Observable TStringList mutation hooks surrounding LoadFromStream.</summary>
public interface IDelphiStringListLoadTarget
{
    void BeginUpdate();
    void SetEncoding(Encoding encoding);
    void SetTextStr(string text);
    void EndUpdate();
}

/// <summary>
/// Preserves the stream read and update lifecycle of M2Engine/StringListHelper.pas.
/// In particular Delphi performs one Read call (and ignores its returned count),
/// chooses encoding, assigns it to the list, then replaces text before EndUpdate.
/// </summary>
public static class StringListLoadUpdatePolicy
{
    public static void LoadFromStream(
        IDelphiStringListInput stream,
        IDelphiStringListLoadTarget target,
        Encoding? encoding = null,
        Encoding? defaultEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(target);

        target.BeginUpdate();
        try
        {
            long remaining = stream.Size - stream.Position;
            if (remaining < 0 || remaining > int.MaxValue)
                throw new IOException("Stream remainder is outside Delphi's supported Integer range.");

            var buffer = new byte[(int)remaining];
            _ = stream.Read(buffer, 0, buffer.Length); // Delphi does not loop on a short read.

            Encoding? selected = encoding;
            int preambleLength = StringListHelper.GetBufferEncoding(buffer, ref selected, defaultEncoding);
            Encoding actual = selected ?? defaultEncoding ?? StringListHelper.GetWindowsAnsiFallback();
            target.SetEncoding(actual);
            target.SetTextStr(actual.GetString(buffer, preambleLength, buffer.Length - preambleLength));
        }
        finally
        {
            target.EndUpdate();
        }
    }
}
