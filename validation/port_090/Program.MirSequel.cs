using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

var host = new FakeHost(800);
host.Image("DChatMemo.ScrollImageIndex").Hot = -8;
host.Image("DChatMemo.ScrollImageIndex").Down = -9;
var form = new TSequelWindows(host);
if (form.ClientVersion != "cvMirSequel") throw new Exception("ClientVersion mismatch.");
using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
form.LoadFromStream(stream);
if (!host.Events.SequenceEqual(new[] { "base" })) throw new Exception("Base load ordering mismatch.");
Check(host.Control("DLogin").ImageIndex, 1, null, null);
Check(host.Control("DServerDlg").ImageIndex, 0, null, null);
Check(host.Control("DSelectChr").ImageIndex, 2, null, null);
Check(host.Control("DHeroStateDlg185").ImageIndex, 10, null, null);
foreach (var (name, up) in new[]
{
    ("DMyBag", 30), ("DMyMagic", 40), ("DMyState", 50), ("DVoice", 60),
    ("DWeb", 80), ("DBotMission", 90), ("DActionLog", 521), ("DControlHelp", 100),
    ("DBotExit", 110), ("DBotFriend", 120), ("DBotTrade", 130), ("DBotRank", 140),
    ("DBotWhisper", 150), ("DBotLogout", 160), ("DBotGuild", 170), ("DBotGroup", 190),
    ("DBotMiniMap", 200)
})
    Check(host.Control(name).ImageIndex, up, up + 1, up + 2);
for (var i = 1; i <= 6; i++)
{
    var up = 210 + i * 10;
    Check(host.Control($"DBotFunc{i}").ImageIndex, up, up + 1, up + 2);
}
Check(host.Image("DChatMemo.PrevImageIndex"), 501, 502, 503);
Check(host.Image("DChatMemo.NextImageIndex"), 504, 505, 506);
Check(host.Image("DChatMemo.BarImageIndex"), 507, 508, 509);
var scroll = host.Image("DChatMemo.ScrollImageIndex");
if (scroll.ImageType != 15 || scroll.Up != 500 || scroll.Hot != -8 || scroll.Down != -9)
    throw new Exception("Scroll thumb should change only image type and Up index.");
if (host.Control("DMyBag").Left != 86 || host.Control("DMyBag").Top != 90 ||
    host.Control("DMyMagic").Left != 86 || host.Control("DMyMagic").Top != 88 ||
    host.Control("DMyState").Left != 86 || host.Control("DMyState").Top != 88 ||
    host.Control("DVoice").Left != 86 || host.Control("DVoice").Top != 88)
    throw new Exception("First-load control offsets mismatch.");

form.LoadFromStream(stream);
if (host.Control("DMyBag").Left != 72 || host.Control("DMyBag").Top != 80 ||
    host.Control("DMyMagic").Left != 72 || host.Control("DMyMagic").Top != 76 ||
    host.Control("DMyState").Left != 72 || host.Control("DMyState").Top != 76 ||
    host.Control("DVoice").Left != 72 || host.Control("DVoice").Top != 76)
    throw new Exception("Repeated load must apply offsets cumulatively.");

var host1024 = new FakeHost(1024);
new TSequelWindows(host1024).LoadFromStream(stream);
if (host1024.Control("DSelectChr").ImageIndex.ImageType != 6 ||
    host1024.Control("DSelectChr").ImageIndex.Up != 777 ||
    host1024.Control("DSelectChr").ImageIndex.Hot != 778 ||
    host1024.Control("DSelectChr").ImageIndex.Down != 779)
    throw new Exception("1024px branch must leave inherited selection image unchanged.");

Console.WriteLine("MirSequel window behavior checks passed.");

static void Check(IMirSequelImageIndex image, int up, int? hot, int? down)
{
    if (image.ImageType != 15 || image.Up != up || image.Hot != (hot ?? -74) || image.Down != (down ?? -75))
        throw new Exception($"Unexpected image indices: type={image.ImageType}, up={image.Up}, hot={image.Hot}, down={image.Down}.");
}

sealed class FakeImage : IMirSequelImageIndex
{
    public int ImageType { get; set; } = -73;
    public int Up { get; set; } = -72;
    public int Hot { get; set; } = -74;
    public int Down { get; set; } = -75;
}

sealed class FakeControl : IMirSequelControl
{
    public int Left { get; set; } = 100;
    public int Top { get; set; } = 100;
    public IMirSequelImageIndex ImageIndex { get; } = new FakeImage();
}

sealed class FakeHost : IMirSequelWindowsHost
{
    private readonly Dictionary<string, FakeControl> _controls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FakeImage> _images = new(StringComparer.Ordinal);
    public FakeHost(int width) { ScreenWidth = width; }
    public int ScreenWidth { get; }
    public List<string> Events { get; } = new();
    public IMirSequelControl GetControl(string name) => _controls.TryGetValue(name, out var c) ? c : _controls[name] = new FakeControl();
    public IMirSequelImageIndex GetImageIndex(string name) => _images.TryGetValue(name, out var i) ? i : _images[name] = new FakeImage();
    public FakeControl Control(string name) => (FakeControl)GetControl(name);
    public FakeImage Image(string name) => (FakeImage)GetImageIndex(name);
    public void BaseLoadFromStream(Stream stream)
    {
        Events.Add("base");
        stream.Position = 0;
        Control("DLogin").ImageIndex.Up = 999;
        if (ScreenWidth == 1024)
        {
            var selection = Control("DSelectChr").ImageIndex;
            selection.ImageType = 6;
            selection.Up = 777;
            selection.Hot = 778;
            selection.Down = 779;
        }
    }
}
