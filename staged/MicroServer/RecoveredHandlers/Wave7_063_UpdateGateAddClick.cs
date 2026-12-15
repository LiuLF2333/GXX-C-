using System;
using System.Globalization;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public enum UpdateGateSocketEvent
{
    Connect,
    Disconnect,
    Read,
    Error
}

public enum UpdateGateClientType
{
    NonBlocking = 0
}

public interface IUpdateGateAddSocket
{
    void SetHandler(UpdateGateSocketEvent eventType, string handlerName);
    void SetClientType(UpdateGateClientType clientType);
}

public interface IUpdateGateAddServerRecord
{
    IUpdateGateAddSocket Socket { get; }
}

public interface IUpdateGateAddTree
{
    object? GeneralRoot { get; }
    object? ProtectedRoot { get; }
    void AddChildObject(object parent, string text, IUpdateGateAddServerRecord record);
    void AddObject(object? parent, string text, IUpdateGateAddServerRecord record);
    void Invalidate();
}

/// <summary>Required application callbacks used by TfrmMain.btnAddClick.</summary>
public interface IUpdateGateAddHost
{
    string IpText { get; }
    string PortText { get; }
    int GroupIndex { get; }
    string KeywordText { get; }
    IUpdateGateAddTree Tree { get; }
    IUpdateGateAddServerRecord AddServer(string ip, ushort port, int group, string keyword);
    int ParseDelphiStrToInt(string value);
    void RewriteServerInfoFile();
    void ShowMessage(string text);
}

/// <summary>Ports the recovered TfrmMain.btnAddClick control flow.</summary>
public static class UpdateGateAddClickPolicy
{
    public const string SuccessMessage = "添加成功";
    public const string ConnectHandler = "Method_4B3334";
    public const string DisconnectHandler = "Method_4B3478";
    public const string ReadHandler = "Method_4B35D4";
    public const string ErrorHandler = "Method_4B3824";

    public static void Handle(IUpdateGateAddHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string ip = TrimLikeDelphi(host.IpText ?? string.Empty);
        int parsedPort = host.ParseDelphiStrToInt(TrimLikeDelphi(host.PortText ?? string.Empty));
        ushort port = unchecked((ushort)parsedPort);
        int group = host.GroupIndex;
        string keyword = TrimLikeDelphi(host.KeywordText ?? string.Empty);

        if (ip.Length == 0 || port == 0 || keyword.Length == 0)
            return;

        IUpdateGateAddServerRecord record = host.AddServer(ip, port, group, keyword);
        IUpdateGateAddSocket socket = record.Socket;
        socket.SetHandler(UpdateGateSocketEvent.Connect, ConnectHandler);
        socket.SetHandler(UpdateGateSocketEvent.Disconnect, DisconnectHandler);
        socket.SetHandler(UpdateGateSocketEvent.Read, ReadHandler);
        socket.SetHandler(UpdateGateSocketEvent.Error, ErrorHandler);
        socket.SetClientType(UpdateGateClientType.NonBlocking);

        host.RewriteServerInfoFile();

        IUpdateGateAddTree tree = host.Tree;
        object? generalRoot = tree.GeneralRoot;
        object? protectedRoot = tree.ProtectedRoot;
        string text = string.Concat(ip, ":", port.ToString(CultureInfo.InvariantCulture), " ", keyword);
        if (generalRoot is not null && protectedRoot is not null)
        {
            if (group == 0)
                tree.AddChildObject(generalRoot, text, record);
            else
                tree.AddChildObject(protectedRoot, text, record);
        }
        else
        {
            tree.AddObject(null, text, record);
        }

        tree.Invalidate();
        host.ShowMessage(SuccessMessage);
    }

    private static string TrimLikeDelphi(string value)
    {
        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= ' ') first++;
        while (last >= first && value[last] <= ' ') last--;
        return first == 0 && last == value.Length - 1
            ? value
            : value.Substring(first, last - first + 1);
    }
}
