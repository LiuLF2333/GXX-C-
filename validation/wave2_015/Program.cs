using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(UpdateCommon.CHECKCODE1 == 0xAA55AA55u, "CHECKCODE1");
Check(UpdateCommon.CHECKCODE2 == 0xFFBBA0DAu, "CHECKCODE2");
Check(UpdateCommon.CHECKCODE3 == 0xCCD1A05Fu, "CHECKCODE3");
Check(UpdateCommon.CHECKCODE4 == 0xE05FABF3u, "CHECKCODE4");
Check(UpdateCommon.CM_SOCKETCONNECT == 100 && UpdateCommon.CM_CHECK_CODE_RECV == 104, "client messages");
Check(UpdateCommon.SM_UPDATEBUFFER_OK == 1000 && UpdateCommon.SM_GATECHECK == 1003, "server messages");
Check(UpdateCommon.WM_DATA == 202 && UpdateCommon.WM_CHECK_CODE == 207, "window messages");
Check((byte)TUpdateFileType.utFiles == 0 && (byte)TUpdateFileType.utIndex == 2, "file enum");
Check((byte)TUpdateDirectory.dtData == 0 && (byte)TUpdateDirectory.dtSelf == 4, "directory enum");
Check(Marshal.SizeOf<TSocketBuffer>() == 26, $"TSocketBuffer size {Marshal.SizeOf<TSocketBuffer>()}");
Check(Marshal.OffsetOf<TSocketBuffer>(nameof(TSocketBuffer.Ident)).ToInt32() == 20, "TSocketBuffer Ident offset");
Check(Marshal.OffsetOf<TSocketBuffer>(nameof(TSocketBuffer.nLength)).ToInt32() == 22, "TSocketBuffer nLength offset");
Check(Marshal.SizeOf<TPakKey>() == 178, $"TPakKey size {Marshal.SizeOf<TPakKey>()}");
Check(Marshal.OffsetOf<TPakKey>(nameof(TPakKey.KeyData)).ToInt32() == 6, "TPakKey KeyData offset");
Check(Marshal.OffsetOf<TPakKey>(nameof(TPakKey.Chain)).ToInt32() == 134, "TPakKey Chain offset");
Check(Marshal.OffsetOf<TPakKey>(nameof(TPakKey.Reserve)).ToInt32() == 154, "TPakKey Reserve offset");
const int handleSize = 4; // Delphi Client.dproj targets Win32.
const int expectedIndexOffset = 8;
const int expectedInfoSize = 20;
Check(Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Handle)).ToInt32() == 0, "TUpdateInfo handle offset");
Check(Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.DataType)).ToInt32() == handleSize, "TUpdateInfo DataType offset");
Check(Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Directory)).ToInt32() == handleSize + 1, "TUpdateInfo Directory offset");
Check(Marshal.OffsetOf<TUpdateInfo>(nameof(TUpdateInfo.Index)).ToInt32() == expectedIndexOffset, "TUpdateInfo Index offset");
Check(Marshal.SizeOf<TUpdateInfo>() == expectedInfoSize, $"TUpdateInfo size {Marshal.SizeOf<TUpdateInfo>()}");

var packet = new TSocketBuffer
{
    dwCode1 = UpdateCommon.CHECKCODE1,
    dwCode2 = UpdateCommon.CHECKCODE2,
    dwCode3 = UpdateCommon.CHECKCODE3,
    dwCode4 = UpdateCommon.CHECKCODE4,
    dwCrc = 0x12345678,
    Ident = 0x3412,
    nLength = 0x01020304
};
IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf<TSocketBuffer>());
try
{
    Marshal.StructureToPtr(packet, memory, false);
    byte[] bytes = new byte[Marshal.SizeOf<TSocketBuffer>()];
    Marshal.Copy(memory, bytes, 0, bytes.Length);
    Check(bytes[0] == 0x55 && bytes[1] == 0xAA, "little-endian code");
    Check(bytes[16] == 0x78 && bytes[17] == 0x56, "little-endian CRC");
    Check(bytes[20] == 0x12 && bytes[21] == 0x34, "little-endian Ident");
    Check(bytes[22] == 0x04 && bytes[23] == 0x03, "little-endian length");
}
finally
{
    Marshal.FreeHGlobal(memory);
}

Console.WriteLine("Wave2_015 checks passed.");
