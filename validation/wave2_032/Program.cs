using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(string name, object actual, object expected)
{
    if (!actual.Equals(expected))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var constants = typeof(CommonConstants).GetFields(BindingFlags.Public | BindingFlags.Static)
    .Where(field => field.IsLiteral)
    .ToDictionary(field => field.Name, field => (int)field.GetRawConstantValue()!);
Check("unique Common constant count", constants.Count, 94);
Check(nameof(CommonConstants.SS_OPENSESSION), constants[nameof(CommonConstants.SS_OPENSESSION)], 1000);
Check(nameof(CommonConstants.DB_LOADHUMANRCD), constants[nameof(CommonConstants.DB_LOADHUMANRCD)], 1000);
Check(nameof(CommonConstants.DBR_LOADHUMANRCD), constants[nameof(CommonConstants.DBR_LOADHUMANRCD)], 11000);
Check(nameof(CommonConstants.DBR_FAIL), constants[nameof(CommonConstants.DBR_FAIL)], 8888);
Check(nameof(CommonConstants.GM_SEARCHUSER), constants[nameof(CommonConstants.GM_SEARCHUSER)], 133);
Check(nameof(CommonConstants.SM_SEARCHUSER_FAIL), constants[nameof(CommonConstants.SM_SEARCHUSER_FAIL)], 135);

Check("program enum storage", Enum.GetUnderlyingType(typeof(TProgamType)), typeof(byte));
Check("client UI enum storage", Enum.GetUnderlyingType(typeof(TClientUIType)), typeof(byte));
Check("program first ordinal", (byte)TProgamType.tDBServer, (byte)0);
Check("program last ordinal", (byte)TProgamType.tRunGate7, (byte)15);
Check("client UI ordinal", (byte)TClientUIType.cvMirReturn, (byte)6);

Check("TM2ServerConfig size", Marshal.SizeOf<TM2ServerConfig>(), 12);
Check("nOffset offset", Marshal.OffsetOf<TM2ServerConfig>(nameof(TM2ServerConfig.nOffset)).ToInt64(), 0L);
Check("nParam offset", Marshal.OffsetOf<TM2ServerConfig>(nameof(TM2ServerConfig.nParam)).ToInt64(), 4L);
Check("nSize offset", Marshal.OffsetOf<TM2ServerConfig>(nameof(TM2ServerConfig.nSize)).ToInt64(), 8L);

var config = new TM2ServerConfig { nOffset = -7, nParam = 0xA1B2C3D4, nSize = 21 };
var bytes = new byte[Marshal.SizeOf<TM2ServerConfig>()];
var memory = Marshal.AllocHGlobal(bytes.Length);
try
{
    Marshal.StructureToPtr(config, memory, false);
    Marshal.Copy(memory, bytes, 0, bytes.Length);
}
finally
{
    Marshal.FreeHGlobal(memory);
}
Check("packed nOffset", BitConverter.ToInt32(bytes, 0), -7);
Check("packed nParam", BitConverter.ToUInt32(bytes, 4), 0xA1B2C3D4u);
Check("packed nSize", BitConverter.ToInt32(bytes, 8), 21);

Console.WriteLine("Common wave 2 constants and packed-record checks passed.");
