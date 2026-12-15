using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
IntPtr data = IntPtr.Zero;
IntPtr block = IntPtr.Zero;
try
{
    byte[] payload = Encoding.GetEncoding(936).GetBytes("中文消息\0尾部");
    data = Marshal.AllocHGlobal(payload.Length);
    Marshal.Copy(payload, 0, data, payload.Length);
    var copy = new LauncherCopyDataPolicy.CopyDataStruct { DataId = 7, ByteCount = payload.Length, Data = data };
    block = Marshal.AllocHGlobal(Marshal.SizeOf<LauncherCopyDataPolicy.CopyDataStruct>());
    Marshal.StructureToPtr(copy, block, false);
    if (LauncherCopyDataPolicy.Decode(block, Encoding.GetEncoding(936)) != "中文消息") throw new Exception("NUL/ACP decode mismatch");
    if (LauncherCopyDataPolicy.Decode(IntPtr.Zero) != string.Empty) throw new Exception("null decode mismatch");
    if (LauncherCopyDataPolicy.ExtractIdentifier(new IntPtr(unchecked((long)0x12340000))) != 0x1234) throw new Exception("identifier mismatch");
    Console.WriteLine("Launcher WM_COPYDATA checks passed");
}
finally
{
    if (block != IntPtr.Zero) Marshal.FreeHGlobal(block);
    if (data != IntPtr.Zero) Marshal.FreeHGlobal(data);
}
