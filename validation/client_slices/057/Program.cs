using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var events = new List<string>();
var first = new FakeImageLibrary("first", initialized: true, events);
var unavailable = new FakeImageLibrary("unavailable", initialized: false, events);
var repeated = new FakeImageLibrary("repeated", initialized: true, events);
var resolver = new FakeResolver(index => index == 0 ? repeated : null, events);
var policy = new ImageListCachePolicy([first, null, unavailable, repeated, repeated], resolver);

Check(policy.Count == 5, "preserve backing slot count");
Check(ReferenceEquals(policy.GetSlot(0), first) && ReferenceEquals(policy.GetSlot(3), repeated) && ReferenceEquals(policy.GetSlot(4), repeated), "preserve slot order and reference identity");
policy.SetSlot(-1, unavailable);
policy.SetSlot(5, unavailable);
Check(ReferenceEquals(policy.GetSlot(0), first) && ReferenceEquals(policy.GetSlot(3), repeated), "out-of-range SetIndex is ignored");
policy.SetSlot(1, null);
Check(policy.GetSlot(1) is null, "valid SetIndex accepts null");

policy.FreeOldMemorys();
Check(events.SequenceEqual(["free:first", "free:repeated", "free:repeated"]), "free walks initialized slots in order, preserving duplicate references");

events.Clear();
policy.ClearCache();
Check(events.SequenceEqual(["clear:first", "clear:repeated", "clear:repeated"]), "clear walks initialized slots in order, preserving duplicate references");

events.Clear();
int x = 31, y = -7;
object? texture = policy.GetCachedImage(77, ref x, ref y);
Check(ReferenceEquals(texture, repeated.Texture), "GetCachedImage uses virtual IndexOf(0), not backing slot 0");
Check(resolver.Indices.SequenceEqual([0]), "wrapper resolves exactly Indexs[0]");
Check(repeated.RequestedIndexes.SequenceEqual([77]), "requested image index is passed unchanged to first resolved library");
Check(x == 17 && y == -9, "offsets flow through the underlying library");
Check(events.SequenceEqual(["resolve:0", "get:repeated:77"]), "lookup call order");

events.Clear();
var nilResolver = new FakeResolver(_ => null, events);
x = 3;
y = 4;
var nilPolicy = new ImageListCachePolicy([first], nilResolver);
Check(nilPolicy.GetCachedImage(10, ref x, ref y) is null, "nil Indexs[0] returns nil texture");
Check((x, y) == (3, 4), "nil image list leaves caller offsets unchanged");
Check(events.SequenceEqual(["resolve:0"]), "nil path does not call an image library");

Console.WriteLine("ImageList cache policy checks passed.");

sealed class FakeImageLibrary(string name, bool initialized, List<string> events) : IImageCacheLibrary
{
    public bool Initialized { get; set; } = initialized;
    public object Texture { get; } = new();
    public List<int> RequestedIndexes { get; } = [];

    public void ClearCache() => events.Add($"clear:{name}");
    public void FreeOldMemorys() => events.Add($"free:{name}");

    public object? GetCachedImage(int imageIndex, ref int offsetX, ref int offsetY)
    {
        events.Add($"get:{name}:{imageIndex}");
        RequestedIndexes.Add(imageIndex);
        offsetX = 17;
        offsetY = -9;
        return Texture;
    }
}

sealed class FakeResolver(Func<int, IImageCacheLibrary?> resolve, List<string> events) : IImageListIndexResolver
{
    public List<int> Indices { get; } = [];
    public IImageCacheLibrary? IndexOf(int index)
    {
        events.Add($"resolve:{index}");
        Indices.Add(index);
        return resolve(index);
    }
}
