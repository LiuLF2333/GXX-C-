using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var config = new GameCenterConfig
{
    GameDirectory = @"D:\MirServer\",
    DbServerDirectory = "DBServer\\",
    DbServerConfigDirectory = "FDB\\",
    LoginServerDirectory = "LoginSrv\\",
    LoginServerIdDirectory = "IDDB\\"
};

var tasks = GameCenterDefaultBackupTaskPolicy.Create(config, @"C:\GameCenter");
Check(tasks.Count == 2, "Delphi creates two default rows");
Check(tasks[0].SourceDirectory == @"D:\MirServer\DBServer\FDB\", "DB source uses Game root + DBServer + FDB");
Check(tasks[1].SourceDirectory == @"D:\MirServer\LoginSrv\IDDB\", "Login source uses Game root + LoginSrv + IDDB");
Check(tasks.All(x => x.DestDirectory == @"C:\GameCenter\数据备份"), "destination uses executable directory and 数据备份");
Check(tasks.All(x => x.Hour == 6 && x.Minute == 0 && x.Mode == 1 && x.Start && x.IsCompress),
    "default schedule and compression match Delphi");

var noTrailingSlash = new GameCenterConfig { GameDirectory = @"E:\Game" };
var joined = GameCenterDefaultBackupTaskPolicy.Create(noTrailingSlash, @"C:\Host")[0].SourceDirectory;
Check(joined == @"E:\Game\DBServer\FDB\", "joining adds a separator only when needed");
Check(GameCenterDefaultBackupTaskPolicy.JoinLegacy(@"D:\", "DBServer\\") == @"D:\DBServer\",
    "joining preserves legacy trailing separators");

Console.WriteLine("GameCenter default backup task checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
