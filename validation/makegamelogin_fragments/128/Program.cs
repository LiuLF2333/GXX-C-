using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var sourceSkin = new LoginSkinData(initializeDefaults: false);
sourceSkin.SetInt32(0x5, unchecked((int)0x12345678));
byte[] bitmapBytes = [0x42, 0x4D, 0x17, 0, 0, 0, 0xA1, 0xB2];
MemoryStream sourceImage = sourceSkin.GetStream(0x6F4);
sourceImage.Write(bitmapBytes);
sourceImage.Position = sourceImage.Length;
byte[] validFile = LoginSkinFile.Save(sourceSkin);

// Dialog cancellation must not read FileName, resolve the skin object, touch the file,
// invoke the parser, or refresh the UI.
var cancelled = new FakeHost(accepted: false, fileName: "unused.gxxskin", validFile);
TFrmLoginSkin_btnOpenClick.Execute(cancelled);
Check(cancelled.Calls.SequenceEqual(["dialog"]), "cancel short-circuits after dialog");

// A complete versioned skin fixture goes through the exact existing LoginSkinFile
// reader in the adapter. The handler must pass the whole file at offset zero, then
// refresh only after stream load has returned and both temporary streams are closed.
using var destinationSkin = new LoginSkinData(initializeDefaults: false);
var accepted = new FakeHost(accepted: true, fileName: "selected.gxxskin", validFile, destinationSkin);
TFrmLoginSkin_btnOpenClick.Execute(accepted);
Check(accepted.Calls.SequenceEqual(["dialog", "file-name", "skin-object", "file-exists", "open-read-deny-write", "load-stream", "refresh"]),
    "open/load/refresh side-effect order");
Check(accepted.ReadSkinLoadResult && accepted.StreamWasAtStart, "skin parser receives full stream at offset zero");
Check(destinationSkin.GetInt32(0x5) == unchecked((int)0x12345678), "skin data scalar layout loaded");
Check(destinationSkin.GetStream(0x6F4).ToArray().SequenceEqual(bitmapBytes), "skin stream slot layout loaded");
Check(accepted.OpenedStreamDisposedBeforeRefresh, "file read stream disposed before UI refresh");
Check(accepted.SkinMemoryStreamDisposedBeforeRefresh, "memory skin stream disposed before UI refresh");

// A selected file missing by the FileExists check still reaches RefreshLoginSkinUI:
// LoadSkinFromFile returns silently, and the event refreshes unconditionally.
var missing = new FakeHost(accepted: true, fileName: "missing.gxxskin", validFile) { Exists = false };
TFrmLoginSkin_btnOpenClick.Execute(missing);
Check(missing.Calls.SequenceEqual(["dialog", "file-name", "skin-object", "file-exists", "refresh"]),
    "missing file skips I/O but refreshes");

// Invalid skin data makes the existing skin reader return false; btnOpenClick ignores
// that result and still refreshes, with no message or alternate fallback.
var invalid = new FakeHost(accepted: true, fileName: "invalid.gxxskin", [1, 2, 3], destinationSkin);
TFrmLoginSkin_btnOpenClick.Execute(invalid);
Check(!invalid.ReadSkinLoadResult && invalid.Calls[^1] == "refresh", "invalid skin still refreshes");

// A zero-length filename is checked only after GetSkinObject is evaluated, as it is in
// the source call expression. It skips FileExists and file I/O but still refreshes.
var emptyName = new FakeHost(accepted: true, fileName: string.Empty, validFile);
TFrmLoginSkin_btnOpenClick.Execute(emptyName);
Check(emptyName.Calls.SequenceEqual(["dialog", "file-name", "skin-object", "refresh"]), "empty path preserves argument evaluation and refresh");

// The LoadSkinFromStream wrapper is fail-safe. Unexpected adapter/parser exceptions
// are equivalent to its False result and do not suppress the outer refresh.
var loaderThrows = new FakeHost(accepted: true, fileName: "selected.gxxskin", validFile) { ThrowDuringLoad = true };
TFrmLoginSkin_btnOpenClick.Execute(loaderThrows);
Check(loaderThrows.Calls[^1] == "refresh", "parse exception swallowed by fail-safe wrapper semantics");
Check(loaderThrows.OpenedStreamDisposedBeforeRefresh, "skin memory stream disposed before refresh on parse exception");
Check(loaderThrows.SkinMemoryStreamDisposedBeforeRefresh, "memory stream disposed after parser exception");

// File open/copy failures are outside the parser fail-safe: they propagate, dispose any
// opened stream, and prevent refresh, matching LoadSkinFromFile's outer finally shape.
var openThrows = new FakeHost(accepted: true, fileName: "selected.gxxskin", validFile) { ThrowDuringOpen = true };
try
{
    TFrmLoginSkin_btnOpenClick.Execute(openThrows);
    throw new InvalidOperationException("Expected file-open error to propagate.");
}
catch (IOException ex) when (ex.Message == "open failed")
{
}
Check(openThrows.Calls[^1] == "open-read-deny-write" && !openThrows.Calls.Contains("refresh"),
    "open failure propagates before refresh");

// A successful loader that returns False (but doesn't throw) has the same outer event
// behavior; this captures the ignored Boolean in LoadSkinFromFile.
var returnsFalse = new FakeHost(accepted: true, fileName: "selected.gxxskin", validFile) { ForceLoadFalse = true };
TFrmLoginSkin_btnOpenClick.Execute(returnsFalse);
Check(!returnsFalse.ReadSkinLoadResult && returnsFalse.Calls[^1] == "refresh", "false parse result is ignored");

Console.WriteLine("TFrmLoginSkin.btnOpenClick format/order checks passed.");

sealed class FakeHost : ITFrmLoginSkinBtnOpenHost
{
    private readonly byte[] _fileBytes;
    private readonly LoginSkinData _skin;
    private readonly bool _accepted;
    private readonly string? _fileName;
    private TrackingMemoryStream? _openedStream;

    public FakeHost(bool accepted, string? fileName, byte[] fileBytes, LoginSkinData? skin = null)
    {
        _accepted = accepted;
        _fileName = fileName;
        _fileBytes = fileBytes;
        _skin = skin ?? new LoginSkinData(initializeDefaults: false);
    }

    public List<string> Calls { get; } = [];
    public bool Exists { get; set; } = true;
    public bool ThrowDuringLoad { get; set; }
    public bool ThrowDuringOpen { get; set; }
    public bool ForceLoadFalse { get; set; }
    public bool ReadSkinLoadResult { get; private set; }
    public bool StreamWasAtStart { get; private set; }
    public bool OpenedStreamDisposedBeforeRefresh { get; private set; }
    public bool SkinMemoryStreamDisposedBeforeRefresh { get; private set; }

    public bool ExecuteOpenDialog()
    {
        Calls.Add("dialog");
        return _accepted;
    }

    public string? OpenDialogFileName
    {
        get { Calls.Add("file-name"); return _fileName; }
    }

    public object GetSkinObject()
    {
        Calls.Add("skin-object");
        return _skin;
    }

    public bool FileExists(string fileName)
    {
        Calls.Add("file-exists");
        return Exists;
    }

    public Stream OpenSkinFileReadSharedDenyWrite(string fileName)
    {
        Calls.Add("open-read-deny-write");
        if (ThrowDuringOpen) throw new IOException("open failed");
        _openedStream = new TrackingMemoryStream(_fileBytes);
        return _openedStream;
    }

    public bool LoadSkinFromStream(object skin, Stream skinFileAtBeginning)
    {
        Calls.Add("load-stream");
        _skinMemoryStream = skinFileAtBeginning as MemoryStream;
        StreamWasAtStart = skinFileAtBeginning.Position == 0;
        if (ThrowDuringLoad) throw new InvalidDataException("parser failure");
        ReadSkinLoadResult = !ForceLoadFalse &&
            LoginSkinFile.TryLoad(ReadAll(skinFileAtBeginning), (LoginSkinData)skin);
        return ReadSkinLoadResult;
    }

    public void RefreshLoginSkinUI()
    {
        Calls.Add("refresh");
        OpenedStreamDisposedBeforeRefresh = _openedStream?.WasDisposed ?? true;
        SkinMemoryStreamDisposedBeforeRefresh = _skinMemoryStream is { CanRead: false };
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private MemoryStream? _skinMemoryStream;

    private sealed class TrackingMemoryStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public bool WasDisposed { get; private set; }
        protected override void Dispose(bool disposing)
        {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}
