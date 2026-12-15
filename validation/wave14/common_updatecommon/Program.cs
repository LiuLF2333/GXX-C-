using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = FindGameRoot();
string source = File.ReadAllText(Path.Combine(root, "Common", "UpdateCommon.pas"));
string candidate = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "Common", "UpdateCommon.cs"));

// This Pascal unit is a declarations-only protocol helper. There are no file
// copy, path default, version/resource naming, or failure-handling routines to port.
string interfaceText = source.Split("implementation", StringSplitOptions.None)[0];
Check(interfaceText.Contains("unit UpdateCommon;", StringComparison.Ordinal), "source unit identity");
Check(interfaceText.Contains("TStreamSaveToFile = procedure(Sender: TObject; Stream: TMemoryStream; Index: Integer; const FileName: string) of object;", StringComparison.Ordinal),
    "source callback uses TMemoryStream and an object method");
Check(interfaceText.Contains("TUpdateInfo = record", StringComparison.Ordinal) &&
      interfaceText.Contains("TPakKey = packed record", StringComparison.Ordinal) &&
      interfaceText.Contains("TSocketBuffer = packed record", StringComparison.Ordinal),
    "source declares exactly the protocol and work-item records under audit");
Check(!source.Contains("CopyFile", StringComparison.OrdinalIgnoreCase) &&
      !source.Contains("FileCopy", StringComparison.OrdinalIgnoreCase) &&
      !source.Contains("Version", StringComparison.OrdinalIgnoreCase) &&
      !source.Contains("Resource", StringComparison.OrdinalIgnoreCase),
    "no file-copy, version, or resource behavior exists in the helper");
Check(candidate.Contains("MemoryStream stream", StringComparison.Ordinal) &&
      !candidate.Contains("TStreamSaveToFile(object? sender, Stream stream", StringComparison.Ordinal),
    "candidate callback retains the source's concrete memory-stream contract");

uint[] protocolCodes = [
    UpdateCommon.CHECKCODE1, UpdateCommon.CHECKCODE2,
    UpdateCommon.CHECKCODE3, UpdateCommon.CHECKCODE4
];
Check(protocolCodes.SequenceEqual(new uint[] { 0xAA55AA55, 0xFFBBA0DA, 0xCCD1A05F, 0xE05FABF3 }),
    "packet check codes");
Check(UpdateCommon.CM_SOCKETCONNECT == 100 && UpdateCommon.CM_UPDATEBUFFER == 101 &&
      UpdateCommon.CM_STARTUPDATE == 102 && UpdateCommon.CM_GATECHECK == 103 &&
      UpdateCommon.CM_CHECK_CODE_RECV == 104, "client command values");
Check(UpdateCommon.SM_UPDATEBUFFER_OK == 1000 && UpdateCommon.SM_UPDATEBUFFER_FAIL == 1001 &&
      UpdateCommon.SM_GATECHECK == 1003, "server message values");
Check(UpdateCommon.WM_DATA == 202 && UpdateCommon.WM_COMPDATA == 203 &&
      UpdateCommon.WM_UPDATE_OK == 204 && UpdateCommon.WM_UPDATE_FAIL == 205 &&
      UpdateCommon.WM_UPDATE_STOP == 206 && UpdateCommon.WM_CHECK_CODE == 207,
    "window message values");

Check(Enum.GetValues<TUpdateFileType>().Select(value => (byte)value).SequenceEqual(new byte[] { 0, 1, 2 }),
    "file type enum ordinals");
Check(Enum.GetValues<TUpdateDirectory>().Select(value => (byte)value).SequenceEqual(new byte[] { 0, 1, 2, 3, 4 }),
    "update directory enum ordinals");

Check(Marshal.SizeOf<TSocketBuffer>() == 26, "packed socket header size");
Check(Marshal.OffsetOf<TSocketBuffer>(nameof(TSocketBuffer.dwCrc)).ToInt32() == 16 &&
      Marshal.OffsetOf<TSocketBuffer>(nameof(TSocketBuffer.Ident)).ToInt32() == 20 &&
      Marshal.OffsetOf<TSocketBuffer>(nameof(TSocketBuffer.nLength)).ToInt32() == 22,
    "packed socket header offsets");

Check(Marshal.SizeOf<TUpdateInfo>() == 20, "Win32 work-item record size");
Check(Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Handle)).ToInt32() == 0 &&
      Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.DataType)).ToInt32() == 4 &&
      Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Directory)).ToInt32() == 5 &&
      Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Index)).ToInt32() == 8 &&
      Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Position)).ToInt32() == 12 &&
      Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Result)).ToInt32() == 16,
    "Win32 work-item record offsets and one-byte Boolean");

Check(Marshal.SizeOf<TPakKey>() == 178, "packed archive-key record size");
Check(Marshal.OffsetOf<TPakKey>(nameof(TPakKey.ImageCount)).ToInt32() == 0 &&
      Marshal.OffsetOf<TPakKey>(nameof(TPakKey.PakType)).ToInt32() == 4 &&
      Marshal.OffsetOf<TPakKey>(nameof(TPakKey.KeyData)).ToInt32() == 6 &&
      Marshal.OffsetOf<TPakKey>(nameof(TPakKey.Chain)).ToInt32() == 134 &&
      Marshal.OffsetOf<TPakKey>(nameof(TPakKey.Reserve)).ToInt32() == 154,
    "packed archive-key record offsets");

MethodInfo invoke = typeof(TStreamSaveToFile).GetMethod("Invoke")!;
ParameterInfo[] parameters = invoke.GetParameters();
Check(invoke.ReturnType == typeof(void) && parameters.Length == 4 &&
      parameters[0].ParameterType == typeof(object) &&
      parameters[1].ParameterType == typeof(MemoryStream) &&
      parameters[2].ParameterType == typeof(int) &&
      parameters[3].ParameterType == typeof(string),
    "object callback signature matches TMemoryStream and argument order");

Console.WriteLine("Wave14 common_updatecommon strict WAE checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Common", "UpdateCommon.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}
