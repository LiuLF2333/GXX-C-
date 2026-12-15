using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

CheckBasicGroupVersionGate();
CheckExGroupVersionGate();
CheckExHintVersionGate();
Console.WriteLine("Client GUI version-gate checks passed.");

static void CheckBasicGroupVersionGate()
{
    foreach (int version in new[] { 20160408, 20160409 })
    {
        byte[] fixture = BuildFile(version, ["GroupA"], includeControlExtension: version >= 20160409);
        var loader = new DxGuiLoader(new Factory(), new Properties(), ansiEncoding: Encoding.ASCII);
        using var stream = new MemoryStream(fixture, writable: false);
        loader.LoadControlFromStream(stream, null);
        Check(loader.LastFileHeader?.Groups.SequenceEqual(version >= 20160409 ? ["GroupA"] : []) == true,
            $"basic loader group cutoff at {version}");
    }
}

static void CheckExGroupVersionGate()
{
    foreach (int version in new[] { 20160408, 20160409 })
    {
        byte[] fixture = BuildFile(version, ["GroupA"], includeControlExtension: version >= 20160409);
        var host = new Host();
        var loader = new DxGuiExLoader(host, new NoOpDecryptor(), Encoding.ASCII, ["Root"]);
        using var stream = new MemoryStream(fixture, writable: false);
        loader.LoadControlFromStream(stream, null);
        Check(loader.Groups.SequenceEqual(version >= 20160409 ? ["GroupA"] : []),
            $"extended loader group cutoff at {version}");
        long expectedHeaderOffset = version >= 20160409 ? 66 : 56;
        Check(loader.Records.Count == 1 && loader.Records[0].HeaderOffset == expectedHeaderOffset,
            $"control starts at header boundary for {version}");
        Check(host.Controls.Count == 1 && host.Controls[0].Name == "Root",
            $"extended loader parses first control after group gate at {version}");
    }
}

static void CheckExHintVersionGate()
{
    byte[] fixture = BuildFile(20180618, [], includeControlExtension: true, hintLength: 4, payload: "DATA");
    var host = new Host();
    var loader = new DxGuiExLoader(host, new NoOpDecryptor(), Encoding.ASCII, ["Root"]);
    using var stream = new MemoryStream(fixture, writable: false);
    loader.LoadControlFromStream(stream, null);
    Check(host.Controls.Count == 1, "pre-hint-version control parsed");
    Check(host.Controls[0].ShowName == "Show", "pre-hint-version show-name remains supported");
    Check(host.Controls[0].Hint.Length == 0, "pre-20180619 hint field is ignored");
    Check(host.Payloads.Single().Skip(48).SequenceEqual(Encoding.ASCII.GetBytes("ShowDATA")),
        "pre-hint-version bounded payload retains the legacy extension strings");
}

static byte[] BuildFile(int version, string[] groups, bool includeControlExtension,
    ushort hintLength = 0, string payload = "")
{
    using var stream = new MemoryStream();
    var fileHeader = new byte[56];
    fileHeader[36] = 3;
    BinaryPrimitives.WriteUInt16LittleEndian(fileHeader.AsSpan(38), checked((ushort)groups.Length));
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(40), version);
    BinaryPrimitives.WriteInt32LittleEndian(fileHeader.AsSpan(44), 1);
    stream.Write(fileHeader);
    if (version >= 20160409)
    {
        foreach (string group in groups)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(group);
            WriteInt32(stream, bytes.Length);
            stream.Write(bytes);
        }
    }

    byte[] controlHeader = new byte[40];
    controlHeader[0] = (byte)GuiType.Form;
    BinaryPrimitives.WriteInt32LittleEndian(controlHeader.AsSpan(9), 10);
    BinaryPrimitives.WriteInt32LittleEndian(controlHeader.AsSpan(13), 10);
    controlHeader[18] = 1;
    BinaryPrimitives.WriteInt32LittleEndian(controlHeader.AsSpan(28), 4);
    stream.Write(controlHeader);
    stream.Write(Encoding.ASCII.GetBytes("Root"));
    if (includeControlExtension)
    {
        byte[] extension = new byte[48];
        BinaryPrimitives.WriteInt32LittleEndian(extension.AsSpan(0), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(extension.AsSpan(8), hintLength);
        stream.Write(extension);
        stream.Write(Encoding.ASCII.GetBytes("Show"));
    }
    stream.Write(Encoding.ASCII.GetBytes(payload));
    return stream.ToArray();
}

static void WriteInt32(Stream stream, int value)
{
    Span<byte> bytes = stackalloc byte[4];
    BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
    stream.Write(bytes);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Factory : IDxGuiControlFactory
{
    public DxGuiControl? Create(GuiType type, DxGuiControl? parent) => new() { Type = type };
}

sealed class Properties : IDxGuiComponentPropertyReader
{
    public void ReadProperties(GuiPayloadReader reader, DxGuiControl control, int guiVersion) { }
}

sealed class NoOpDecryptor : IDxGuiExHeaderDecryptor
{
    public void Decrypt(Span<byte> encryptedHeader) { }
}

sealed class Host : IDxGuiExHost
{
    public List<DxGuiControl> Controls { get; } = [];
    public List<byte[]> Payloads { get; } = [];
    public DxGuiControl? CreateControl(GuiType type, DxGuiControl? parent)
    {
        var control = new DxGuiControl { Type = type };
        Controls.Add(control);
        return control;
    }
    public void ApplyComponentPayload(DxGuiControl control, GuiType type, int guiVersion, Stream boundedBody)
    {
        using var bytes = new MemoryStream();
        boundedBody.CopyTo(bytes);
        Payloads.Add(bytes.ToArray());
    }
    public bool IsKnownControlName(string name) => name == "Root";
    public Stream? OpenResource(string resourceName, string resourceType) => null;
    public void Log(string message) { }
}
