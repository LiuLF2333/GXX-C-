using System.Globalization;
using GameOfGeeM2.CSharp.MicroServer;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Six published buttons routed to the same Delphi TFrmMain click handler.</summary>
public enum ProtectFileCommand
{
    AddProtectFile,
    DeleteProtectFile,
    ClearProtectFiles,
    AddImageIndexes,
    DeleteImageIndex,
    ClearImageIndexes
}

/// <summary>
/// Required host operations for the VCL form, manager, and modal dialogs. Calls remain
/// separate so source ordering, re-read selection behavior, and partial effects on errors
/// are observable. Lock cleanup is deliberately explicit: Delphi has no finally here.
/// </summary>
public interface IProtectFileCommandHost
{
    int ProtectFileItemIndex { get; }
    int ImageIndexItemIndex { get; }
    int ImageIndexCount { get; }
    object? GetProtectFileObject(int index);
    string GetImageIndexText(int index);
    bool TryPromptProtectFile(ref string fileName);
    bool TryPromptImageIndexes(string protectFileName, ref nint[] indexes);
    void BeginManagerUpdate();
    void EndManagerUpdate();
    ProtectFile? AddProtectFile(string name);
    void RemoveProtectFile(ProtectFile? protectFile);
    void ClearProtectFiles();
    bool AddImageIndex(ProtectFile protectFile, int index);
    void DeleteImageIndex(ProtectFile protectFile, int index);
    void ClearImageIndexes(ProtectFile protectFile);
    void AddProtectFileRow(string name, object protectFile);
    void DeleteProtectFileRow(int index);
    void ClearProtectFileRows();
    void ClearImageIndexRows();
    void AddImageIndexRow(string index);
    void DeleteImageIndexRow(int index);
    void RefreshProtectFileButtons();
    void SetSettingsEnabled(bool enabled);
    void ShowDuplicateProtectFileMessage(string message);
}

public static class ProtectFileCommands
{
    public const string DuplicateMessage = "你输入的文件已经存在!";

    public static void Dispatch(ProtectFileCommand command, IProtectFileCommandHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        switch (command)
        {
            case ProtectFileCommand.AddProtectFile:
                AddProtectFile(host);
                break;
            case ProtectFileCommand.DeleteProtectFile:
                DeleteProtectFile(host);
                break;
            case ProtectFileCommand.ClearProtectFiles:
                ClearProtectFiles(host);
                break;
            case ProtectFileCommand.AddImageIndexes:
                AddImageIndexes(host);
                break;
            case ProtectFileCommand.DeleteImageIndex:
                DeleteImageIndex(host);
                break;
            case ProtectFileCommand.ClearImageIndexes:
                ClearImageIndexes(host);
                break;
        }
    }

    private static void AddProtectFile(IProtectFileCommandHost host)
    {
        string fileName = string.Empty;
        if (!host.TryPromptProtectFile(ref fileName)) return;

        host.BeginManagerUpdate();
        ProtectFile? protectFile = host.AddProtectFile(fileName);
        host.EndManagerUpdate();
        if (protectFile is null)
        {
            host.ShowDuplicateProtectFileMessage(DuplicateMessage);
            return;
        }

        host.AddProtectFileRow(fileName, protectFile);
        host.RefreshProtectFileButtons();
        host.SetSettingsEnabled(true);
    }

    private static void DeleteProtectFile(IProtectFileCommandHost host)
    {
        if (host.ProtectFileItemIndex < 0) return;

        ProtectFile? protectFile = host.GetProtectFileObject(host.ProtectFileItemIndex) as ProtectFile;
        host.BeginManagerUpdate();
        host.RemoveProtectFile(protectFile);
        host.EndManagerUpdate();
        // Delphi re-reads ItemIndex after manager removal rather than retaining the first value.
        host.DeleteProtectFileRow(host.ProtectFileItemIndex);
        host.ClearImageIndexRows();
        host.SetSettingsEnabled(true);
    }

    private static void ClearProtectFiles(IProtectFileCommandHost host)
    {
        host.BeginManagerUpdate();
        host.ClearProtectFiles();
        host.EndManagerUpdate();
        host.ClearProtectFileRows();
        host.ClearImageIndexRows();
        host.RefreshProtectFileButtons();
        host.SetSettingsEnabled(true);
    }

    private static void AddImageIndexes(IProtectFileCommandHost host)
    {
        if (host.ProtectFileItemIndex < 0) return;
        ProtectFile? protectFile = host.GetProtectFileObject(host.ProtectFileItemIndex) as ProtectFile;
        if (protectFile is null) return;

        nint[] indexes = [];
        if (!host.TryPromptImageIndexes(protectFile.Name, ref indexes)) return;
        host.BeginManagerUpdate();
        for (int i = 0; i < indexes.Length; i++)
        {
            // The x64 Delphi call passes an Integer despite the NativeInt array element.
            int index = unchecked((int)indexes[i]);
            if (host.AddImageIndex(protectFile, index))
                host.AddImageIndexRow(indexes[i].ToString(CultureInfo.InvariantCulture));
        }
        host.EndManagerUpdate();
        host.RefreshProtectFileButtons();
        host.SetSettingsEnabled(true);
    }

    private static void DeleteImageIndex(IProtectFileCommandHost host)
    {
        if (host.ProtectFileItemIndex < 0) return;
        ProtectFile? protectFile = host.GetProtectFileObject(host.ProtectFileItemIndex) as ProtectFile;
        if (protectFile is null || host.ImageIndexItemIndex < 0) return;

        string itemText = host.GetImageIndexText(host.ImageIndexItemIndex);
        int index = ProtectFileManager.TryStrToInt(itemText, out int parsed) ? parsed : -1;
        host.BeginManagerUpdate();
        host.DeleteImageIndex(protectFile, index);
        host.EndManagerUpdate();
        host.DeleteImageIndexRow(host.ImageIndexItemIndex);
        host.RefreshProtectFileButtons();
        host.SetSettingsEnabled(true);
    }

    private static void ClearImageIndexes(IProtectFileCommandHost host)
    {
        if (host.ProtectFileItemIndex < 0) return;
        ProtectFile? protectFile = host.GetProtectFileObject(host.ProtectFileItemIndex) as ProtectFile;
        if (protectFile is null || host.ImageIndexCount <= 0) return;

        host.BeginManagerUpdate();
        host.ClearImageIndexes(protectFile);
        host.EndManagerUpdate();
        host.ClearImageIndexRows();
        host.RefreshProtectFileButtons();
        host.SetSettingsEnabled(true);
    }
}
