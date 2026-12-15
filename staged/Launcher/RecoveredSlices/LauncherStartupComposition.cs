using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

/// <summary>Windows ACP codec used by Delphi AnsiString and WM_COPYDATA.</summary>
public static class LauncherAnsi
{
    public static Encoding Encoding { get; } = Create();

    private static Encoding Create()
    {
        System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 936;
        return System.Text.Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>Delphi WM_COPYDATA payload extraction used by the launcher form.</summary>
public static class LauncherCopyDataPolicy
{
    public static int ExtractIdentifier(IntPtr wParam) => unchecked((int)(((long)wParam >> 16) & 0xFFFF));

    public static string Decode(IntPtr copyDataPointer, Encoding? encoding = null)
    {
        if (copyDataPointer == IntPtr.Zero) return string.Empty;
        var data = Marshal.PtrToStructure<CopyDataStruct>(copyDataPointer);
        if (data.Data == IntPtr.Zero || data.ByteCount <= 0) return string.Empty;
        byte[] bytes = new byte[data.ByteCount];
        Marshal.Copy(data.Data, bytes, 0, bytes.Length);
        int terminator = Array.IndexOf(bytes, (byte)0);
        if (terminator >= 0) Array.Resize(ref bytes, terminator);
        return (encoding ?? LauncherAnsi.Encoding).GetString(bytes);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CopyDataStruct
    {
        public nuint DataId;
        public int ByteCount;
        public IntPtr Data;
    }
}

/// <summary>
/// Boundary for the WinForms application lifetime.  Delphi's Launcher.dpr calls
/// Application.Initialize, creates and shows the form, then owns the message loop;
/// keeping those operations behind this seam makes the same ordering testable.
/// </summary>
public interface ILauncherApplicationLifetime
{
    void Initialize(string title);
    void Run(Form mainForm);
}

/// <summary>Production WinForms implementation of the Delphi application lifetime.</summary>
public sealed class WinFormsLauncherApplicationLifetime : ILauncherApplicationLifetime
{
    public void Initialize(string title)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, _) => { /* form-level code reports launch errors */ };
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
    }

    public void Run(Form mainForm)
    {
        ArgumentNullException.ThrowIfNull(mainForm);
        Application.Run(mainForm);
    }
}

/// <summary>Dependency-composed entry point matching Launcher.dpr's startup order.</summary>
public sealed class LauncherStartupComposition
{
    private readonly ILauncherApplicationLifetime _lifetime;
    private readonly Func<ILauncherHost> _hostFactory;
    private readonly Func<ILauncherPayloadCodec> _codecFactory;
    private readonly Func<ILauncherHost, ILauncherPayloadCodec, Form> _formFactory;
    private readonly string _title;

    public LauncherStartupComposition(
        ILauncherApplicationLifetime lifetime,
        Func<ILauncherHost> hostFactory,
        Func<ILauncherPayloadCodec> codecFactory,
        string title = "Client.exe 启动器",
        Func<ILauncherHost, ILauncherPayloadCodec, Form>? formFactory = null)
    {
        _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        _hostFactory = hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));
        _codecFactory = codecFactory ?? throw new ArgumentNullException(nameof(codecFactory));
        _formFactory = formFactory ?? ((host, codec) => new LauncherForm(host, codec));
        _title = title;
    }

    /// <summary>
    /// Initializes the application before constructing the form, then gives the
    /// form to the lifetime's message loop. This is the exact Delphi dpr order.
    /// </summary>
    public int Run()
    {
        _lifetime.Initialize(_title);
        using Form form = _formFactory(_hostFactory(), _codecFactory());
        _lifetime.Run(form);
        return 0;
    }

    public static LauncherStartupComposition CreateWindowsDefault()
    {
        return new LauncherStartupComposition(
            new WinFormsLauncherApplicationLifetime(),
            static () => new WindowsLauncherHost(),
            static () => new LegacyLauncherPayloadCodec());
    }
}
