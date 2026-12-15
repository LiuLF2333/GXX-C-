namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

public readonly record struct BackupTaskAddInput(
    string? SourceText, string? DestinationText, bool ModeOne,
    ushort HourOne, ushort MinuteOne, ushort HourTwo, ushort MinuteTwo,
    bool IsCompress);

public readonly record struct BackupTaskEntry(
    string SourceDirectory, string DestinationDirectory, ushort Hour,
    ushort Minute, byte Mode, bool Start, bool IsCompress);

public interface IBackupTaskAddHost
{
    bool ContainsSource(string sourceDirectory);
    void Add(BackupTaskEntry entry);
    void RefreshView();
    void ShowInfo(string message);
}

public enum BackupTaskAddResult { Added, MissingSource, MissingDestination, DuplicateSource }

/// <summary>Ports TfrmMain.ButtonBackAddClick, excluding VCL controls and list implementation.</summary>
public static class BackupTaskAddPolicy
{
    public static BackupTaskAddResult Add(BackupTaskAddInput input, IBackupTaskAddHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string source = (input.SourceText ?? string.Empty).Trim();
        string destination = (input.DestinationText ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            host.ShowInfo("请选择数据目录！！！");
            return BackupTaskAddResult.MissingSource;
        }
        if (destination.Length == 0)
        {
            host.ShowInfo("请选择备份目录！！！");
            return BackupTaskAddResult.MissingDestination;
        }
        if (host.ContainsSource(source))
        {
            host.ShowInfo("此数据目录已经存在！！！");
            return BackupTaskAddResult.DuplicateSource;
        }
        ushort hour = input.ModeOne ? input.HourOne : input.HourTwo;
        ushort minute = input.ModeOne ? input.MinuteOne : input.MinuteTwo;
        byte mode = input.ModeOne ? (byte)0 : (byte)1;
        host.Add(new BackupTaskEntry(source, destination, hour, minute, mode, true, input.IsCompress));
        host.RefreshView();
        host.ShowInfo("增加成功！！！");
        return BackupTaskAddResult.Added;
    }
}
