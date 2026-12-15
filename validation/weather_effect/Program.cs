using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Offset(string name, int expected)
{
    int actual = checked((int)Marshal.OffsetOf<TWeateherEffect>(name));
    Check(actual == expected, $"{name} offset: expected {expected}, got {actual}");
}

Check(Marshal.SizeOf<TWeateherEffect>() == 69, $"record size {Marshal.SizeOf<TWeateherEffect>()}");
Offset(nameof(TWeateherEffect.boIsUsed), 0);
Offset(nameof(TWeateherEffect.boIsDark), 1);
Offset(nameof(TWeateherEffect.dwIndex), 2);
Offset(nameof(TWeateherEffect.sMusic), 6);
Offset(nameof(TWeateherEffect.dwStartOffset), 57);
Offset(nameof(TWeateherEffect.dwEndOffset), 61);
Offset(nameof(TWeateherEffect.dwTick), 65);

var table = WeatherEffectDefinitions.CreateDefaults();
Check(table.Length == 22, "weather table count");
Check(table.All(x => !x.boIsUsed && !x.boIsDark && x.dwIndex == 0 && x.dwTick == 0), "default state fields");
Check(table.Take(22).All(x => x.GetMusic(Encoding.Latin1).Length == 0), "empty default music");
Check(table[0].dwStartOffset == 0 && table[0].dwEndOffset == 9, "sand offsets");
Check(table[1].dwStartOffset == 0 && table[1].dwEndOffset == 9, "petal offsets");
Check(table[2].dwStartOffset == 110 && table[2].dwEndOffset == 149, "snow offsets");
uint[] starts = [0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 360, 390, 420, 450, 480, 510, 540, 570];
uint[] ends = [29, 59, 89, 119, 149, 179, 209, 239, 269, 299, 359, 389, 419, 449, 479, 509, 539, 569, 599];
for (int i = 0; i < starts.Length; i++)
{
    var item = table[WeatherEffectDefinitions.FirstNumberedEffectIndex + i];
    Check(item.dwStartOffset == starts[i] && item.dwEndOffset == ends[i], $"numbered entry {i} offsets");
}

var weather = TWeateherEffect.Create(true, true, 0x12345678, "music.mp3", 4, 12, 0xABCDEF01,
    Encoding.Latin1);
Check(weather.sMusic.Length == 51 && weather.sMusic[0] == 9, "ShortString[50] storage");
Check(weather.GetMusic(Encoding.Latin1) == "music.mp3", "ShortString round-trip");
weather.SetMusic(new string('x', 80), Encoding.ASCII);
Check(weather.sMusic[0] == 50 && weather.GetMusic(Encoding.ASCII).Length == 50, "ShortString byte truncation");

Console.WriteLine("PASS packed layout: TWeateherEffect size 69, offsets match Delphi packed fields");
Console.WriteLine("PASS weather defaults: 22 entries, all 19 numbered ranges and base effects");
Console.WriteLine("PASS ShortString[50]: byte length, round-trip and truncation");
