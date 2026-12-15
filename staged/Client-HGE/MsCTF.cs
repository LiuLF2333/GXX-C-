using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Text Services Framework input-scope values from msctf.h. Negative values
/// identify the special ITfInputScope forms; the numeric values match Delphi's
/// signed InputScope enum in MsCTF.pas.
/// </summary>
public enum InputScope
{
    IS_DEFAULT = 0,
    IS_URL = 1,
    IS_FILE_FULLFILEPATH = 2,
    IS_FILE_FILENAME = 3,
    IS_EMAIL_USERNAME = 4,
    IS_EMAIL_SMTPEMAILADDRESS = 5,
    IS_LOGINNAME = 6,
    IS_PERSONALNAME_FULLNAME = 7,
    IS_PERSONALNAME_PREFIX = 8,
    IS_PERSONALNAME_GIVENNAME = 9,
    IS_PERSONALNAME_MIDDLENAME = 10,
    IS_PERSONALNAME_SURNAME = 11,
    IS_PERSONALNAME_SUFFIX = 12,
    IS_ADDRESS_FULLPOSTALADDRESS = 13,
    IS_ADDRESS_POSTALCODE = 14,
    IS_ADDRESS_STREET = 15,
    IS_ADDRESS_STATEORPROVINCE = 16,
    IS_ADDRESS_CITY = 17,
    IS_ADDRESS_COUNTRYNAME = 18,
    IS_ADDRESS_COUNTRYSHORTNAME = 19,
    IS_CURRENCY_AMOUNTANDSYMBOL = 20,
    IS_CURRENCY_AMOUNT = 21,
    IS_DATE_FULLDATE = 22,
    IS_DATE_MONTH = 23,
    IS_DATE_DAY = 24,
    IS_DATE_YEAR = 25,
    IS_DATE_MONTHNAME = 26,
    IS_DATE_DAYNAME = 27,
    IS_DIGITS = 28,
    IS_NUMBER = 29,
    IS_ONECHAR = 30,
    IS_PASSWORD = 31,
    IS_TELEPHONE_FULLTELEPHONENUMBER = 32,
    IS_TELEPHONE_COUNTRYCODE = 33,
    IS_TELEPHONE_AREACODE = 34,
    IS_TELEPHONE_LOCALNUMBER = 35,
    IS_TIME_FULLTIME = 36,
    IS_TIME_HOUR = 37,
    IS_TIME_MINORSEC = 38,
    IS_NUMBER_FULLWIDTH = 39,
    IS_ALPHANUMERIC_HALFWIDTH = 40,
    IS_ALPHANUMERIC_FULLWIDTH = 41,
    IS_CURRENCY_CHINESE = 42,
    IS_BOPOMOFO = 43,
    IS_HIRAGANA = 44,
    IS_KATAKANA_HALFWIDTH = 45,
    IS_KATAKANA_FULLWIDTH = 46,
    IS_HANJA = 47,
    IS_HANJA_HALFWIDTH = 48,
    IS_HANJA_FULLWIDTH = 49,
    IS_SEARCH = 50,
    IS_FORMULA = 51,

    IS_PHRASELIST = -1,
    IS_REGULAREXPRESSION = -2,
    IS_SRGS = -3,
    IS_XML = -4,
    IS_ENUMSTRING = -5
}

/// <summary>Windows native-library operations needed by the TSF shim.</summary>
public interface IMsCtfNativeApi
{
    nint LoadLibrary(string name);
    nint GetProcedureAddress(nint module, string name);
    int InvokeSetInputScope(nint procedure, nint window, InputScope inputScope);
    void FreeLibrary(nint module);
}

/// <summary>
/// BCL-backed Windows implementation. On non-Windows hosts the service
/// reports TSF unavailable and returns E_FAIL without attempting native calls.
/// </summary>
public sealed class WindowsMsCtfNativeApi : IMsCtfNativeApi
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetInputScopeProc(nint window, int inputScope);

    public nint LoadLibrary(string name)
    {
        if (!OperatingSystem.IsWindows()) return 0;
        try { return NativeLibrary.Load(name); }
        catch (DllNotFoundException) { return 0; }
        catch (BadImageFormatException) { return 0; }
    }

    public nint GetProcedureAddress(nint module, string name)
    {
        if (module == 0) return 0;
        return NativeLibrary.TryGetExport(module, name, out nint address) ? address : 0;
    }

    public int InvokeSetInputScope(nint procedure, nint window, InputScope inputScope)
    {
        if (procedure == 0) return MsCtfInputScopeService.EFail;
        var call = Marshal.GetDelegateForFunctionPointer<SetInputScopeProc>(procedure);
        return call(window, (int)inputScope);
    }

    public void FreeLibrary(nint module)
    {
        if (OperatingSystem.IsWindows() && module != 0)
            NativeLibrary.Free(module);
    }
}

/// <summary>
/// Managed equivalent of the Delphi MsCTF unit. The original code loads
/// msctf.dll at unit initialization, resolves SetInputScope for each call,
/// returns E_FAIL if the DLL/export is unavailable, then frees the DLL at
/// unit finalization. This service keeps that lifecycle explicit and testable.
/// </summary>
public sealed class MsCtfInputScopeService : IDisposable
{
    public const int EFail = unchecked((int)0x80004005);
    // Delphi HRESULT constant spelling retained for clients ported verbatim.
    public const int E_FAIL = EFail;
    private readonly IMsCtfNativeApi _native;
    private nint _module;
    private bool _disposed;

    public MsCtfInputScopeService() : this(new WindowsMsCtfNativeApi()) { }

    public MsCtfInputScopeService(IMsCtfNativeApi native)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
        try { _module = _native.LoadLibrary("Msctf.dll"); }
        catch { _module = 0; }
    }

    public bool IsAvailable => !_disposed && _module != 0;

    /// <summary>Calls msctf.dll!SetInputScope or returns HRESULT E_FAIL.</summary>
    public int SetInputScope(nint window, InputScope inputScope)
    {
        if (_disposed || _module == 0) return EFail;
        nint proc;
        try { proc = _native.GetProcedureAddress(_module, "SetInputScope"); }
        catch { return EFail; }
        if (proc == 0) return EFail;

        try { return _native.InvokeSetInputScope(proc, window, inputScope); }
        catch { return EFail; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        nint module = _module;
        _module = 0;
        if (module == 0) return;
        try { _native.FreeLibrary(module); }
        catch { /* Native cleanup must not escape a finalization/dispose path. */ }
    }
}

/// <summary>Drop-in-style static entry points matching the Delphi unit API.</summary>
public static class MsCTF
{
    private static readonly MsCtfInputScopeService Default = new();

    static MsCTF() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Default.Dispose();

    public static int SetInputScope(nint window, InputScope inputScope) =>
        Default.SetInputScope(window, inputScope);

    public static bool IsMSCTFAvailable() => Default.IsAvailable;
}
