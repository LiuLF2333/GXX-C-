namespace GameOfGeeM2.CSharp.GameCenter;
public sealed class GameCenterBackupTask { public string SourceDirectory { get; set; } = string.Empty; public string DestDirectory { get; set; } = string.Empty; public int Hour { get; set; } public int Minute { get; set; } public int Mode { get; set; } public bool Start { get; set; } = true; public bool IsCompress { get; set; } = true; }
