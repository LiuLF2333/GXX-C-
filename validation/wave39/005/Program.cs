using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private const int Cp936 = 936;

    private static int Main()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        CheckSourceAnchors();
        CheckHostEncodingPolicy();
        CheckCrossPlatformFallback();
        CheckCodecBasics();
        CheckInvalidBytes();
        CheckLengthTruncation();
        CheckNativeReadAnsiZ();

        Console.WriteLine(
            "Wave 39 / 005 EHookLIB ANSI parity checks passed " +
            $"(Encoding.Default=CP{Encoding.Default.CodePage}, " +
            $"LegacyAnsiEncoding=CP{EHookLIB.LegacyAnsiEncoding.CodePage}, " +
            $"host={(OperatingSystem.IsWindows() ? "Windows" : "non-Windows")}).");
        return 0;
    }

    private static void CheckSourceAnchors()
    {
        string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EHookLIB.pas"));
        string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Engine.EHookLIB.cs"));

        Check(delphi.Contains("CurrName: PChar;", StringComparison.Ordinal) &&
              delphi.Contains("CurrName := (PChar(Base) + ImportDesc^.Name);", StringComparison.Ordinal) &&
              delphi.Contains("if (StrIComp(CurrName, PChar(ExportModule)) = 0) then", StringComparison.Ordinal),
            "Delphi treats the PE import descriptor name as a NUL-terminated PChar");
        Check(delphi.Contains("GetProcAddress(GetModuleHandle(PChar(ExportModule)), PChar(ProcName))", StringComparison.Ordinal) &&
              delphi.Contains("HModule := GetModuleHandle(PChar(ImportModules[n]));", StringComparison.Ordinal) &&
              delphi.Contains("Result := HookDllProcedure(GetModuleHandle(PChar(ImportModule)), ExportModule,", StringComparison.Ordinal),
            "Delphi passes AnsiString module and procedure names as PChar to Windows APIs");
        Check(!delphi.Contains("ShortString", StringComparison.OrdinalIgnoreCase) &&
              !delphi.Contains("PAnsiChar", StringComparison.OrdinalIgnoreCase),
            "EHookLIB.pas has no ShortString or explicit PAnsiChar storage boundary");

        Check(!csharp.Contains("Encoding.Default", StringComparison.Ordinal),
            "managed EHookLIB does not decode ANSI bytes with UTF-8 Encoding.Default");
        Check(csharp.Contains("private const int MaxImportModuleNameLength = 260;", StringComparison.Ordinal) &&
              csharp.Contains("ReadAnsiZ(image + checked((int)nameRva), MaxImportModuleNameLength)", StringComparison.Ordinal) &&
              csharp.Contains("int limit = Math.Min(maxLength, MaxImportModuleNameLength);", StringComparison.Ordinal),
            "PE import-name reads are bounded to 260 bytes");
        Check(csharp.Contains("CodePagesEncodingProvider.Instance", StringComparison.Ordinal) &&
              csharp.Contains("Encoding.Latin1", StringComparison.Ordinal) &&
              csharp.Contains("GetACP()", StringComparison.Ordinal) &&
              csharp.Contains("CharSet = CharSet.Ansi", StringComparison.Ordinal) &&
              csharp.Contains("EntryPoint = \"GetModuleHandleA\"", StringComparison.Ordinal) &&
              csharp.Contains("EntryPoint = \"GetProcAddress\"", StringComparison.Ordinal),
            "managed EHookLIB selects the Windows ACP, has a Latin-1 fallback, and keeps ANSI API marshaling");
    }

    private static void CheckHostEncodingPolicy()
    {
        Check(Encoding.Default.CodePage == Encoding.UTF8.CodePage,
            ".NET Encoding.Default is UTF-8 on modern .NET");

        Encoding cp936 = CreateReplacementEncoding(Cp936);
        byte[] chineseAndAscii = [0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43];
        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii, cp936) == "\u4e2d\u6587ABC",
            "explicit CP936 decoding preserves Chinese and ASCII");
        Check(EHookLIB.DecodeAnsiZ("ABC"u8, cp936) == "ABC" &&
              EHookLIB.DecodeAnsiZ("ABC"u8, Encoding.Latin1) == "ABC",
            "ASCII decodes identically through CP936 and Latin-1");

        if (!OperatingSystem.IsWindows())
        {
            Check(EHookLIB.LegacyAnsiEncoding.CodePage == Encoding.Latin1.CodePage &&
                  EHookLIB.DecodeAnsiZ(chineseAndAscii) == Encoding.Latin1.GetString(chineseAndAscii),
                "non-Windows hosts use the deterministic Latin-1 fallback");
            return;
        }

        int systemAcp = checked((int)NativeAnsi.GetACP());
        Encoding hostAnsi = CreateReplacementEncoding(systemAcp);
        Check(EHookLIB.LegacyAnsiEncoding.CodePage == systemAcp,
            $"Windows legacy ANSI encoding uses GetACP() code page {systemAcp}");
        Check(EHookLIB.LegacyAnsiEncoding.GetBytes("\u4e2d\u6587ABC")
                  .SequenceEqual(hostAnsi.GetBytes("\u4e2d\u6587ABC")),
            "Windows default encoding matches the active system ACP");
        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii) == hostAnsi.GetString(chineseAndAscii),
            "default PAnsiZ decoding routes through GetACP instead of Encoding.Default");
        if (systemAcp == Cp936)
        {
            Check(EHookLIB.DecodeAnsiZ(chineseAndAscii) == "\u4e2d\u6587ABC",
                "default decoding preserves Chinese and ASCII on an ACP 936 host");
        }
        Check(NativeAnsi.AnsiMarshaledLength("\u4e2d\u6587ABC") ==
              hostAnsi.GetByteCount("\u4e2d\u6587ABC"),
            "CharSet.Ansi marshals strings with the Windows ACP rather than UTF-8");
    }

    private static void CheckCrossPlatformFallback()
    {
        bool getterCalled = false;
        Encoding nonWindows = EHookLIB.CreateLegacyAnsiEncoding(false, () =>
        {
            getterCalled = true;
            return Cp936;
        });
        Check(!getterCalled && ReferenceEquals(nonWindows, Encoding.Latin1),
            "non-Windows selection skips GetACP and returns Latin-1");
        Check(nonWindows.GetString([0xFF, 0x80, 0x41]) == "\u00ff\u0080A",
            "Latin-1 fallback preserves all byte values without replacement");

        Encoding simulatedWindows = EHookLIB.CreateLegacyAnsiEncoding(true, () => Cp936);
        Check(simulatedWindows.CodePage == Cp936 &&
              EHookLIB.DecodeAnsiZ([0xD6, 0xD0, 0xCE, 0xC4], simulatedWindows) == "\u4e2d\u6587",
            "the Windows ACP path is independently testable on any host");
        Check(EHookLIB.DecodeAnsiZ([0x81, 0x20], simulatedWindows) == "?",
            "the injected ACP encoding keeps replacement fallback");

        CheckAnsiFallback(() => 99999, "unsupported ACP");
        CheckAnsiFallback(() => throw new ArgumentException("synthetic invalid code page"), "ArgumentException");
        CheckAnsiFallback(() => throw new NotSupportedException("synthetic unsupported platform"), "NotSupportedException");
        CheckAnsiFallback(() => throw new DllNotFoundException("synthetic missing kernel32"), "DllNotFoundException");
        CheckAnsiFallback(() => throw new EntryPointNotFoundException("synthetic missing GetACP"), "EntryPointNotFoundException");
        Expect<ArgumentNullException>(
            () => { _ = EHookLIB.CreateLegacyAnsiEncoding(true, null!); },
            "null ACP getter is rejected");
    }

    private static void CheckCodecBasics()
    {
        Encoding cp936 = CreateReplacementEncoding(Cp936);
        byte[] chineseAndAscii = [0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43];

        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii, cp936) == "\u4e2d\u6587ABC",
            "CP936 PAnsiZ payload decodes Chinese and ASCII");
        Check(EHookLIB.DecodeAnsiZ(ReadOnlySpan<byte>.Empty, cp936) == string.Empty,
            "an empty buffer decodes to an empty string");
        Check(EHookLIB.DecodeAnsiZ([0x00], cp936) == string.Empty &&
              EHookLIB.DecodeAnsiZ([0x00, 0x41], cp936) == string.Empty,
            "NUL-only and leading-NUL buffers decode to empty strings");
        Check(EHookLIB.DecodeAnsiZ([0x41, 0x42, 0x00, 0x43], cp936) == "AB",
            "the first NUL terminates decoding and later bytes are ignored");
        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii, maximumBytes: chineseAndAscii.Length) ==
              EHookLIB.LegacyAnsiEncoding.GetString(chineseAndAscii),
            "omitting the encoding selects the legacy ANSI default");
        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii, encoding: null) ==
              EHookLIB.LegacyAnsiEncoding.GetString(chineseAndAscii),
            "an explicit null encoding selects the legacy ANSI default");
        Check(EHookLIB.DecodeAnsiZ(chineseAndAscii, cp936, chineseAndAscii.Length) == "\u4e2d\u6587ABC",
            "an exact byte bound retains the complete payload");
    }

    private static void CheckInvalidBytes()
    {
        Encoding cp936 = CreateReplacementEncoding(Cp936);
        byte[] invalidTrail = [0x81, 0x20];
        byte[] truncatedChinese = [0xD6, 0xD0, 0xCE];
        byte[] mappedUserByte = [0xFF];

        Check(EHookLIB.DecodeAnsiZ(invalidTrail, cp936) == "?",
            "invalid CP936 trail consumes its pair and emits one replacement character");
        Check(EHookLIB.DecodeAnsiZ(truncatedChinese, cp936) == "\u4e2d?",
            "a truncated CP936 double-byte sequence emits a trailing replacement character");
        Check(EHookLIB.DecodeAnsiZ(mappedUserByte, cp936) == "\uf8f5",
            "CP936 byte FF retains its single-byte private-use mapping");
        Check(EHookLIB.DecodeAnsiZ([0x81, 0x00, 0x41], cp936) == "?",
            "NUL terminates PAnsiChar input even after an incomplete CP936 lead byte");

        if (OperatingSystem.IsWindows() && checked((int)NativeAnsi.GetACP()) == Cp936)
        {
            foreach (byte[] input in new[] { invalidTrail, truncatedChinese, mappedUserByte })
            {
                string actual = EHookLIB.DecodeAnsiZ(input, cp936);
                string native = NativeAnsi.DecodeCodePage(Cp936, input);
                Check(actual == native,
                    "CP936 replacement behavior matches Windows MultiByteToWideChar for " +
                    $"{Convert.ToHexString(input)} (managed={EscapeCodeUnits(actual)}, native={EscapeCodeUnits(native)})");
            }
        }
    }

    private static void CheckLengthTruncation()
    {
        Encoding cp936 = CreateReplacementEncoding(Cp936);
        byte[] payload = [0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43];

        Check(EHookLIB.DecodeAnsiZ(payload, cp936, 0) == string.Empty,
            "a zero byte bound yields an empty string");
        Check(EHookLIB.DecodeAnsiZ(payload, cp936, 1) == "?" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, 2) == "\u4e2d" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, 3) == "\u4e2d?" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, 4) == "\u4e2d\u6587" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, 5) == "\u4e2d\u6587A" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, payload.Length) == "\u4e2d\u6587ABC" &&
              EHookLIB.DecodeAnsiZ(payload, cp936, payload.Length + 100) == "\u4e2d\u6587ABC",
            "byte bounds cut CP936 sequences at the exact requested position");
        Expect<ArgumentOutOfRangeException>(
            () => { _ = EHookLIB.DecodeAnsiZ(payload, cp936, -1); },
            "a negative byte bound is rejected");

        byte[] longAscii = new byte[261];
        Array.Fill(longAscii, (byte)'A');
        longAscii[260] = (byte)'B';
        string cappedAt260 = EHookLIB.DecodeAnsiZ(longAscii, cp936, 260);
        Check(cappedAt260 == new string('A', 260),
            "the 260-byte module-name cap drops byte 261");
        Check(EHookLIB.DecodeAnsiZ(longAscii, cp936, 261) == new string('A', 260) + "B",
            "a 261-byte bound exposes the byte beyond the 260-byte cap");

        byte[] splitDoubleByte = cp936.GetBytes(new string('A', 259) + "\u4e2d");
        Check(splitDoubleByte.Length == 261 &&
              EHookLIB.DecodeAnsiZ(splitDoubleByte, cp936, 260) == new string('A', 259) + "?",
            "the 260-byte cap can split a trailing CP936 double-byte character");
    }

    private static void CheckNativeReadAnsiZ()
    {
        if (!OperatingSystem.IsWindows()) return;

        MethodInfo readAnsiZ = typeof(EHookLIB).GetMethod(
                "ReadAnsiZ", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("FAILED: EHookLIB.ReadAnsiZ was not found");

        string ReadAnsiZ(nint address, int maximumBytes)
        {
            object? result = readAnsiZ.Invoke(null, new object?[] { address, maximumBytes });
            return result as string
                ?? throw new InvalidOperationException("FAILED: EHookLIB.ReadAnsiZ did not return a string");
        }

        Check(ReadAnsiZ(0, 260) == string.Empty,
            "a null native address yields an empty import name");
        Check(ReadAnsiZ(0, -1) == string.Empty,
            "a non-positive native read bound yields an empty import name");

        byte[] payload = new byte[300];
        payload[0] = 0xD6;
        payload[1] = 0xD0;
        payload[2] = 0xCE;
        payload[3] = 0xC4;
        payload[4] = 0x41;
        payload[5] = 0x42;
        payload[6] = 0x43;
        payload[7] = 0x00;
        payload[8] = 0x5A;
        CheckNativeBuffer(ReadAnsiZ, payload,
            EHookLIB.LegacyAnsiEncoding.GetString(payload.AsSpan(0, 7)),
            "ReadAnsiZ decodes through the Windows ACP and stops at NUL");

        byte[] oversized = new byte[300];
        Array.Fill(oversized, (byte)'A');
        oversized[260] = (byte)'B';
        oversized[261] = 0x00;
        CheckNativeBuffer(ReadAnsiZ, oversized, new string('A', 260),
            "ReadAnsiZ enforces the 260-byte import-name limit");
    }

    private static void CheckNativeBuffer(
        Func<nint, int, string> readAnsiZ, byte[] payload, string expected, string message)
    {
        nint buffer = Marshal.AllocHGlobal(payload.Length);
        try
        {
            Marshal.Copy(payload, 0, buffer, payload.Length);
            Check(readAnsiZ(buffer, payload.Length) == expected, message);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void CheckAnsiFallback(Func<int> getAnsiCodePage, string label)
    {
        Encoding encoding = EHookLIB.CreateLegacyAnsiEncoding(true, getAnsiCodePage);
        Check(ReferenceEquals(encoding, Encoding.Latin1),
            $"{label} falls back to Latin-1");
    }

    private static Encoding CreateReplacementEncoding(int codePage) =>
        Encoding.GetEncoding(
            codePage,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);

    private static string EscapeCodeUnits(string value) =>
        string.Join(",", value.Select(static character => $"U+{(int)character:X4}"));

    private static void Expect<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                $"FAILED: {message} (got {error.GetType().Name})", error);
        }

        throw new InvalidOperationException("FAILED: " + message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    private static class NativeAnsi
    {
        [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
        internal static extern uint GetACP();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "MultiByteToWideChar",
            ExactSpelling = true, SetLastError = true)]
        private static extern int NativeMultiByteToWideChar(
            uint codePage,
            uint flags,
            [In] byte[] multiByte,
            int multiByteCount,
            [Out] char[] wideChar,
            int wideCharCount);

        [DllImport("kernel32.dll", EntryPoint = "lstrlenA", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern int LStrLenA(string value);

        internal static string DecodeCodePage(uint codePage, byte[] bytes)
        {
            if (bytes.Length == 0) return string.Empty;
            char[] buffer = new char[checked(bytes.Length * 2 + 2)];
            int written = NativeMultiByteToWideChar(
                codePage, 0, bytes, bytes.Length, buffer, buffer.Length);
            if (written == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return new string(buffer, 0, written);
        }

        internal static int AnsiMarshaledLength(string value) => LStrLenA(value);
    }
}
