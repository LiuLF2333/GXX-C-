namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public static partial class DxCanvas
{
    private static RgbQuad[] CreateDefaultColorTable()
    {
        // Client-HGE/ReadResources/GameImages.pas ColorArray: 256 little-endian BGRA quads.
        const string encoded = "AAAAAAAAgAAAgAAAAICAAIAAAACAAIAAgIAAAMDAwACXgFUAyLmdAHNzewApKS0AUlJaAFpaYwA5OUIAGBgdABAQGAAYGCkACAgQAHF58gBfZ+EAWlr/ADEx/wBSWtYAABCUABgplAAACDkAABBzAAAYtQBSY70AEBhCAJmq/wAAEFoAKTlzADFKpQBze5QAMVK9ABAhUgAYMXsAEBgtADFKjAAAKZQAADG9AFJzxgAYMWsAQmvGAABKzgA5Y6UAGDFaAAAQKgAACBUAABg6AAAACAAAACkAAABKAAAAnQAAANwAAADeAAAA+wBSc5wASmuUAClKcwAYMVIAGEqMABFEiAAAIUoAEBghAFqU1gAha8YAAGvvAAB3/wCElKUAITFCAAgQGAAIGCkAABAhABgpOQA5Y4wAEClCABhCawAYSnsAAEqUAHuEjABaY2sAOUJKABghKQApOUYAlKW1AFprewCUsc4Ac4ylAFpzjABzlLUAc6XWAEql7wCMxu8AQmN7ADlWawBalL0AADljAK3G1gApQlIAGGOUAK3W7wBjjKUASlpjAHulvQAYQloAMYy9ACkxNQBjhJQASmt7AFqMpQApSloAOXucABAxQgAhre8AABAYAAAhKQAAa5wAWoSUABhCUgApWmsAIWN7ACF7nAAApd4AOVJaABApMQB7vc4AOVpjAEqElAAppcYAGJwQAEqMQgBCjDEAKZQQABAYCAAYGAgAECkIAClCGACttaUAc3NrACkpGABKQhgASkIxAN7GYwD/3UQA79aMADlrcwA53vcAjO/3AADn9wBaa2sApYxaAO+1OQDOnEoAtYQxAGtSMQDW3t4Atb29AISMjADe9/cAGAgAADkYCAApEAgAABgIAAApCAClUgAA3nsAAEopEABrORAAjFIQAKVaIQBaMRAAhEIQAIRSMQAxIRgAe1pKAKVrUgBjOSkA3koQACEpKQA5SkoAGCkpAClKSgBCe3sASpycAClaWgAUQkIAADk5AABZWQAsNcoAIXNrAAAxKQAQOTEAGDkxAABKQgAYY1IAKXNaABhKMQAAIRgAADEYABA5GABKhGMASr1rAEq1YwBKvWMASpxaADmMSgBKxmMAStZjAEqEUgApczEAWsZjAEq9UgAA/xAAGCkYAEqISgBK50oAAFoAAACIAAAAlAAAAN4AAADuAAAA+wAAlFpKALVzYwDWjHsA1ntrAP+IdwDOxsYAnJSUAMaUnAA5MTEAhBgpAIQAGABSQkoAe0JSAHNaYwD3tc4AnHuMAMwidwD/qt0AKrTwAJ8A3wCzF+MA8Pv/AKSgoACAgIAAAAD/AAD/AAAA//8A/wAAAP8A/wD//wAA////AA==";
        byte[] bytes = System.Convert.FromBase64String(encoded);
        if (bytes.Length != 1024)
            throw new System.InvalidOperationException("The Delphi default palette must have 256 entries.");

        var table = new RgbQuad[256];
        for (var index = 0; index < table.Length; index++)
            table[index] = new RgbQuad(bytes[index * 4], bytes[index * 4 + 1], bytes[index * 4 + 2], bytes[index * 4 + 3]);
        return table;
    }
}
