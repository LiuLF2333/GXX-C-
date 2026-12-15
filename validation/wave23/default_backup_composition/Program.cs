using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var config = new GameCenterConfig { GameDirectory = @"D:\MirServer\" };
var rows = new List<GameCenterBackupTask>();
var order = new List<string>();
var added = GameCenterDefaultBackupComposition.EnsureDefaults(config, @"C:\Host", rows,
    () => order.Add("refresh"), () => order.Add("persist"));
Check(added && rows.Count == 2, "empty list receives exactly two rows");
Check(order.SequenceEqual(new[] { "refresh", "persist" }), "refresh precedes persistence");
Check(rows[0].SourceDirectory == @"D:\MirServer\DBServer\FDB\", "database source");
Check(rows[1].SourceDirectory == @"D:\MirServer\LoginSrv\IDDB\", "login source");
Check(rows.All(x => x.DestDirectory == @"C:\Host\数据备份"), "destination path");
Check(!GameCenterDefaultBackupComposition.EnsureDefaults(config, @"C:\Host", rows), "non-empty list is unchanged");
Console.WriteLine("GameCenter default backup composition checks passed.");
static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
