namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;
public sealed class SafeFilterIpRangeRecord { public int StartIp { get; set; } public int EndIp { get; set; } }
public readonly record struct SafeFilterInputResult(bool Accepted, string Text);
public interface ISafeFilterIpSectionAddHost
{
    SafeFilterInputResult PromptForText(string title,string prompt,string defaultText);
    string CopyPCharText(string value);
    int ParseIpv4ToHostOrder(string value);
    void ShowMessageBox(string message,string caption,int flags);
    SafeFilterIpRangeRecord AllocateRangeRecord();
    void AddGlobalRange(SafeFilterIpRangeRecord range);
    string FormatHostOrderIpv4(int address);
    void AddDisplayedRange(string text,SafeFilterIpRangeRecord range);
    void SaveIpSectionList();
}
public static class SafeFilterIpSectionAddPolicy
{
    public const string Title="过滤IP段信息", StartPrompt="请输入起始IP地址: ", StartExample="如：202.103.100.1";
    public const string EndPrompt="请输入结束IP地址: ", EndExample="如：202.103.100.100";
    public const string InvalidAddressMessage="输入的地址格式不正确！", RangeOrderMessage="结束地址不能小于开始地址";
    public const string MessageCaption="提示信息";
    public const int MessageFlags=0x40;
    public static void Handle(object? sender, ISafeFilterIpSectionAddHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _=sender;
        SafeFilterInputResult first=host.PromptForText(Title,StartPrompt,StartExample);
        if(!first.Accepted)return;
        string firstText=host.CopyPCharText(first.Text);
        int start=host.ParseIpv4ToHostOrder(firstText);
        if(start==-1){host.ShowMessageBox(InvalidAddressMessage,MessageCaption,MessageFlags);return;}
        SafeFilterInputResult second=host.PromptForText(Title,EndPrompt,EndExample);
        if(!second.Accepted)return;
        string secondText=host.CopyPCharText(second.Text);
        int end=host.ParseIpv4ToHostOrder(secondText);
        if(end==-1){host.ShowMessageBox(InvalidAddressMessage,MessageCaption,MessageFlags);return;}
        if(unchecked((uint)end)<unchecked((uint)start)){host.ShowMessageBox(RangeOrderMessage,MessageCaption,MessageFlags);return;}
        SafeFilterIpRangeRecord range=host.AllocateRangeRecord();
        ArgumentNullException.ThrowIfNull(range);
        range.StartIp=start; range.EndIp=end;
        host.AddGlobalRange(range);
        string startAddress=host.FormatHostOrderIpv4(start);
        string endAddress=host.FormatHostOrderIpv4(end);
        string display=string.Concat(startAddress," - ",endAddress);
        host.AddDisplayedRange(display,range);
        host.SaveIpSectionList();
    }
}
