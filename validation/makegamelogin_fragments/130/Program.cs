using System.Buffers.Binary;
using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

using var skin = new LoginSkinData();
skin.SetByte(0x677, 0xA5);
skin.SetInt32(0x6C3, unchecked((int)0x12345678));
skin.MarqueeType = "png";
skin.GetStream(0x6F4).Write([0x89, 0x50, 0x4E, 0x47]);
skin.GetStream(0x708).Write([0x10, 0x20, 0x30]);
skin.GetStream(0x7F4).Write([0xF1, 0xF2]);

// Cancel and overwrite rejection are represented by Execute=false. The handler must
// not capture UI, read FileName, serialize, or open/truncate a target file.
var cancelled = new SaveAsHost(skin, "C:\\skins\\old.gxxskin", dialogResult: false, existingFile: [1, 2, 3]);
int cancelledSerializeCalls = 0;
TFrmLoginSkin_btnSaveAsClick.Execute(cancelled, _ => { cancelledSerializeCalls++; return []; });
Check(cancelled.Events.SequenceEqual(["dialog"]), "cancel stops immediately after Execute");
Check(cancelledSerializeCalls == 0 && cancelled.FileNameReadCount == 0 && cancelled.OpenCount == 0,
    "cancel does not access path, serialize, or open output");
Check(cancelled.ExistingFile.SequenceEqual(new byte[] { 1, 2, 3 }), "cancel leaves an existing file untouched");
Check(cancelled.LastFilter == TFrmLoginSkin_btnSaveAsClick.SaveFilter, "save filter passed unchanged");
Check(cancelled.LastDefaultExtension == "geeskin" && cancelled.LastTitle == "", "DFM dialog defaults passed unchanged");

// Accepted overwrite: apply the visible controls before reading the dialog's filename;
// serialize only after the forced path is computed; create/truncate output last.
var accepted = new SaveAsHost(skin, "C:\\skins\\custom.geeskin", dialogResult: true, existingFile: [9, 9, 9]);
byte[]? observedBytes = null;
TFrmLoginSkin_btnSaveAsClick.Execute(accepted, data =>
{
    accepted.Events.Add("serialize");
    observedBytes = LoginSkinFile.Save(data);
    return observedBytes;
});
Check(accepted.Events.SequenceEqual(["dialog", "apply", "filename", "skin", "serialize", "open", "write", "dispose"]),
    "accepted call and stream ownership order");
Check(accepted.LastCreatedPath == "C:\\skins\\custom.gxxskin", "existing alternate extension is replaced");
Check(accepted.FileNameReadCount == 1 && accepted.OpenCount == 1 && accepted.OutputDisposed,
    "path read once and output stream closed by handler");
Check(observedBytes is not null && accepted.ExistingFile.SequenceEqual(observedBytes),
    "overwrite truncates prior bytes and writes full serialized skin");
Check(BinaryPrimitives.ReadInt32LittleEndian(accepted.ExistingFile.AsSpan(16, 4)) == 5,
    "writer preserves skin format version");
Check(BinaryPrimitives.ReadInt32LittleEndian(accepted.ExistingFile.AsSpan(20, 4)) == accepted.ExistingFile.Length - 28,
    "writer stores payload length in header");
Check(LoginSkinFile.Crc32(accepted.ExistingFile.AsSpan(28)) ==
      BinaryPrimitives.ReadUInt32LittleEndian(accepted.ExistingFile.AsSpan(24, 4)),
    "writer stores CRC for serialized payload");
using (var roundTrip = new LoginSkinData())
{
    Check(LoginSkinFile.TryLoad(accepted.ExistingFile, roundTrip), "written file passes the matching skin reader");
    Check(roundTrip.GetByte(0x677) == 0xA5 && roundTrip.GetInt32(0x6C3) == unchecked((int)0x12345678),
        "serialized fixed fields round trip");
    Check(roundTrip.GetStream(0x6F4).ToArray().SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
        "marquee stream bytes round trip");
    Check(roundTrip.GetStream(0x708).ToArray().SequenceEqual(new byte[] { 0x10, 0x20, 0x30 }),
        "button stream bytes round trip");
    Check(roundTrip.GetStream(0x7F4).ToArray().SequenceEqual(new byte[] { 0xF1, 0xF2 }),
        "customer-service stream bytes round trip");
}

Check(TFrmLoginSkin_btnSaveAsClick.ChangeFileExtension("C:\\skins\\plain", ".gxxskin") == "C:\\skins\\plain.gxxskin",
    "path without extension gains forced extension");
Check(TFrmLoginSkin_btnSaveAsClick.ChangeFileExtension("C:\\skins\\folder.ext\\plain", ".gxxskin") ==
      "C:\\skins\\folder.ext\\plain.gxxskin", "directory dots do not become file extension");
Check(TFrmLoginSkin_btnSaveAsClick.ChangeFileExtension("relative.name.skin", ".gxxskin") ==
      "relative.name.gxxskin", "only final extension is replaced");

// Failure ordering mirrors Delphi: apply errors prevent filename access; serialization
// errors prevent target creation; output write errors still dispose the owned stream.
var applyFailure = new SaveAsHost(skin, "unused.skin", true, []);
applyFailure.ApplyException = new ApplicationException("apply failed");
Expect<ApplicationException>(() => TFrmLoginSkin_btnSaveAsClick.Execute(applyFailure, _ => []), "apply exception propagates");
Check(applyFailure.Events.SequenceEqual(["dialog", "apply"]) && applyFailure.OpenCount == 0,
    "failed apply prevents filename read and serialization");

var serializationFailure = new SaveAsHost(skin, "unused.skin", true, []);
Expect<ApplicationException>(() => TFrmLoginSkin_btnSaveAsClick.Execute(serializationFailure,
    _ => { serializationFailure.Events.Add("serialize"); throw new ApplicationException("serialize failed"); }),
    "serialization exception propagates");
Check(serializationFailure.Events.SequenceEqual(["dialog", "apply", "filename", "skin", "serialize"]) && serializationFailure.OpenCount == 0,
    "serialization failure occurs before destination file creation");

var writeFailure = new SaveAsHost(skin, "C:\\skins\\broken.gxxskin", true, []) { WriteException = new IOException("disk full") };
Expect<IOException>(() => TFrmLoginSkin_btnSaveAsClick.Execute(writeFailure, _ => [1, 2, 3]), "write exception propagates");
Check(writeFailure.OutputDisposed && writeFailure.Events[^1] == "dispose", "write failure disposes owned output stream");

Console.WriteLine("Fragment 130 behavior checks passed.");

sealed class SaveAsHost(LoginSkinData skin, string fileName, bool dialogResult, byte[] existingFile)
    : ITFrmLoginSkinSaveAsHost
{
    private readonly LoginSkinData _skin = skin;
    public List<string> Events { get; } = [];
    public LoginSkinData SkinData { get { Events.Add("skin"); return _skin; } }
    public byte[] ExistingFile { get; private set; } = existingFile.ToArray();
    public string? LastFilter { get; private set; }
    public string? LastTitle { get; private set; }
    public string? LastDefaultExtension { get; private set; }
    public string? LastCreatedPath { get; private set; }
    public int FileNameReadCount { get; private set; }
    public int OpenCount { get; private set; }
    public bool OutputDisposed { get; private set; }
    public Exception? ApplyException { get; set; }
    public Exception? WriteException { get; set; }

    public string SaveDialogFileName
    {
        get { Events.Add("filename"); FileNameReadCount++; return fileName; }
    }

    public bool ExecuteSaveDialog(string filter, string title, string defaultExtension)
    {
        Events.Add("dialog");
        LastFilter = filter;
        LastTitle = title;
        LastDefaultExtension = defaultExtension;
        return dialogResult;
    }

    public void ApplyUiToSkin()
    {
        Events.Add("apply");
        if (ApplyException is not null) throw ApplyException;
        _skin.SetByte(0x677, 0xA5);
    }

    public Stream CreateOverwriteFile(string path)
    {
        Events.Add("open");
        OpenCount++;
        LastCreatedPath = path;
        ExistingFile = [];
        return new OutputStream(this);
    }

    private sealed class OutputStream(SaveAsHost owner) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            owner.Events.Add("write");
            if (owner.WriteException is not null) throw owner.WriteException;
            base.Write(buffer, offset, count);
            owner.ExistingFile = ToArray();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                owner.Events.Add("dispose");
                owner.OutputDisposed = true;
            }
            base.Dispose(disposing);
        }
    }
}
