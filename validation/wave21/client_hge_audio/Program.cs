using System.Text.RegularExpressions;
static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
var csharp=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"SoundUtil.cs"));
var pascal=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"SoundUtil.pas"));
Check(csharp.Contains("MaxSoundCount = 50",StringComparison.Ordinal),"sound queue max bound");
Check(csharp.Contains("RecentRequestMilliseconds = 80",StringComparison.Ordinal),"sound request age bound");
var pathsBlock=Regex.Match(csharp,@"BuiltInSounds\s*=\s*\[(.*?)\];",RegexOptions.Singleline).Groups[1].Value;
var namesBlock=Regex.Match(csharp,@"BuiltInSoundNames\s*=\s*\[(.*?)\];",RegexOptions.Singleline).Groups[1].Value;
var pathCount=pathsBlock.Split(',',StringSplitOptions.RemoveEmptyEntries).Length;
var nameCount=namesBlock.Split(',',StringSplitOptions.RemoveEmptyEntries).Length;
Check(pathCount==48,$"expected 48 built-in sound paths, got {pathCount}");
Check(nameCount==48,$"expected 48 built-in sound names, got {nameCount}");
var pasAdds=Regex.Matches(pascal,@"g_SoundList\.Add\(sf_").Count;
Check(pasAdds==48,$"Pascal built-in add count changed: {pasAdds}");
foreach(var anchor in new[]{"procedure LoadSoundList","procedure PlaySound(idx:Integer)","procedure PlaySound(const sFileName:string; LoopCount:Integer","procedure PlayMp3","procedure ItemClickSound"})Check(pascal.Contains(anchor,StringComparison.Ordinal),"missing Pascal source anchor: "+anchor);
foreach(var anchor in new[]{"LoadSoundList","PlaySound(int index)","PlayMusic","PlayMp3","ItemClickSound"})Check(csharp.Contains(anchor,StringComparison.Ordinal),"missing C# audio slice: "+anchor);
Console.WriteLine("Client-HGE audio source parity checks passed.");
