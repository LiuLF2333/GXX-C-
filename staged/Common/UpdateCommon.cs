// C# port of GameOfGeeM2/Common/UpdateCommon.pas.
// This unit contains only the active client-update protocol constants and type declarations;
// the commented CM_MAINHANDLE value and implementation section have no runtime behavior.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace GameOfGeeM2.CSharp.Common;

public static class UpdateCommon
{
    public const uint CHECKCODE1 = 0xAA55AA55;
    public const uint CHECKCODE2 = 0xFFBBA0DA;
    public const uint CHECKCODE3 = 0xCCD1A05F;
    public const uint CHECKCODE4 = 0xE05FABF3;

    public const int CM_SOCKETCONNECT = 100;
    public const int CM_UPDATEBUFFER = 101;
    public const int CM_STARTUPDATE = 102;
    public const int CM_GATECHECK = 103;
    public const int CM_CHECK_CODE_RECV = 104;

    public const int SM_UPDATEBUFFER_OK = 1000;
    public const int SM_UPDATEBUFFER_FAIL = 1001;
    public const int SM_GATECHECK = 1003;

    public const int WM_DATA = 202;
    public const int WM_COMPDATA = 203;
    public const int WM_UPDATE_OK = 204;
    public const int WM_UPDATE_FAIL = 205;
    public const int WM_UPDATE_STOP = 206;
    public const int WM_CHECK_CODE = 207;
}

// Delphi's default minimum enum size in this unit is one byte.
public enum TUpdateFileType : byte
{
    utFiles = 0,
    utImage = 1,
    utIndex = 2
}

public enum TUpdateDirectory : byte
{
    dtData = 0,
    dtMap = 1,
    dtWav = 2,
    dtMusic = 3,
    dtSelf = 4
}

/// <summary>Callback used by the updater when it saves an indexed stream to a file.</summary>
public delegate void TStreamSaveToFile(object? sender, MemoryStream stream, int index, string fileName);

/// <summary>Wire header from the Delphi packed TSocketBuffer record (26 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSocketBuffer
{
    public uint dwCode1;
    public uint dwCode2;
    public uint dwCode3;
    public uint dwCode4;
    public uint dwCrc;
    public ushort Ident;
    public int nLength;
}

/// <summary>
/// In-process work item. The original client project targets Win32, so THandle is 32 bits;
/// enum and Boolean fields retain Delphi's one-byte storage.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TUpdateInfo
{
    public uint Handle;
    public TUpdateFileType DataType;
    public TUpdateDirectory Directory;
    public int Index;
    public int Position;
    [MarshalAs(UnmanagedType.I1)] public bool Result;
}

/// <summary>Packed archive-key record consumed by TGameImages.UpdateIndex (178 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TPakKey
{
    public int ImageCount;
    public ushort PakType;
    // InlineArray fields preserve Delphi's always-present fixed arrays even in default(TPakKey).
    // ByValArray marshaling has the right declared size, but default array references are null.
    public TPakKeyData KeyData;
    public TPakChain Chain;
    public TPakReserve Reserve;
}

[InlineArray(32)]
public struct TPakKeyData
{
    private uint _element0;
}

[InlineArray(20)]
public struct TPakChain
{
    private byte _element0;
}

[InlineArray(6)]
public struct TPakReserve
{
    private int _element0;
}
