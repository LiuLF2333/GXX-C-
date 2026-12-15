using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Runtime.Intrinsics.X86;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/HardInfo.pas. Windows hardware queries use the original
/// SMART/ATA control codes and naturally fail when Windows policy, a storage driver,
/// virtualization, or permissions prevent access. Callers should treat empty/false
/// results as an unavailable identifier. The legacy NetBIOS LANA index is approximated
/// by NetworkInterface enumeration order because NetBIOS is not supported on all modern
/// Windows installations.
/// </summary>
public static class HardInfo
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 1;
    private const uint ShareWrite = 2;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x80;
    private const uint DfpReceiveDriveData = 0x0007C088;
    private const uint IoctlScsiMiniport = 0x0004D008;
    private const uint IoctlScsiMiniportIdentify = 0x001B0501;
    private const int IdentifyBufferSize = 512;
    private const int IdentifyInputSize = 32; // sizeof packed Delphi SENDCMDINPARAMS - trailing byte
    private const int IdentifyOutputSize = 528; // 16-byte output header plus 512-byte IDENTIFY sector

    /// <summary>Returns the legacy Windows version label, including the low word of the build.</summary>
    public static string GetWindowsVersion()
    {
        if (!OperatingSystem.IsWindows()) return "Unknown Platform";
        var info = new OsVersionInfo { Size = Marshal.SizeOf<OsVersionInfo>() };
        try
        {
            if (!GetVersionEx(ref info))
            {
                var version = Environment.OSVersion.Version;
                info.PlatformId = 2;
                info.Major = (uint)version.Major;
                info.Minor = (uint)version.Minor;
                info.Build = (uint)Math.Max(0, version.Build);
                info.ServicePack = Environment.OSVersion.ServicePack;
            }
        }
        catch (EntryPointNotFoundException)
        {
            var version = Environment.OSVersion.Version;
            info.PlatformId = 2;
            info.Major = (uint)version.Major;
            info.Minor = (uint)version.Minor;
            info.Build = (uint)Math.Max(0, version.Build);
            info.ServicePack = Environment.OSVersion.ServicePack;
        }

        string label = info.PlatformId switch
        {
            0 => "Windows 3.11",
            1 when info.Minor == 0 => "Windows 95",
            1 when info.Minor == 10 => info.ServicePack.Length > 0 && info.ServicePack[0] == 'A' ? "Windows 98 SE" : "Windows 98",
            1 when info.Minor == 90 => "Windows Millenium",
            1 => "Unknown Version",
            2 when info.Major is 3 or 4 => $"Windows NT {info.Major}.{info.Minor}",
            2 when info.Major == 5 && info.Minor == 0 => "Windows 2000",
            2 when info.Major == 5 && info.Minor == 1 => "Windows Whistler",
            2 when info.Major == 5 => string.Empty,
            2 => "Unknown Version",
            _ => "Unknown Platform"
        };
        if (info.PlatformId == 2 && !string.IsNullOrEmpty(info.ServicePack))
            label += " Service pack: " + info.ServicePack;
        return label + ", Build: " + (info.Build & 0xFFFF).ToString(CultureInfo.CurrentCulture);
    }

    public static string GetDisplayDevice()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        try
        {
            var device = new DisplayDevice { Size = (uint)Marshal.SizeOf<DisplayDevice>() };
            var devices = new List<(string DeviceName, string DeviceString)>();
            for (uint index = 0; EnumDisplayDevices(null, index, ref device, 0); index++)
            {
                devices.Add((device.DeviceName, device.DeviceString));
                device = new DisplayDevice { Size = (uint)Marshal.SizeOf<DisplayDevice>() };
            }
            return SelectDisplayDevice(devices);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            return string.Empty;
        }
    }

    // The Pascal loop does not stop when it finds DISPLAY1, so a later matching
    // entry replaces the earlier result. Keep that last-match behavior explicit.
    internal static string SelectDisplayDevice(IEnumerable<(string DeviceName, string DeviceString)> devices)
    {
        string result = string.Empty;
        foreach (var device in devices)
            if (device.DeviceName is @"\\.\Display1" or @"\\.\DISPLAY1")
                result = device.DeviceString.TrimEnd('\0');
        return result;
    }

    public static int GetDisplayFrequency()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var mode = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
        return EnumDisplaySettings(null, uint.MaxValue, ref mode) ? checked((int)mode.DisplayFrequency) : 0;
    }

    /// <summary>Returns the first physical disk's ATA serial, or an empty string if unavailable.</summary>
    public static string GetIdeSerialNumber()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        using SafeFileHandle disk = CreateFile(@"\\.\PhysicalDrive0", GenericRead | GenericWrite,
            ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (disk.IsInvalid) return string.Empty;
        byte[] input = MakeIdentifyInput();
        byte[] output = new byte[IdentifyOutputSize];
        // The Delphi output allocation is 16-byte header + 512-byte sector - 1;
        // drivers can therefore report 527 bytes for this successful request.
        // Only the 20-byte serial field (at offset 36) is consumed here.
        if (!DeviceIoControl(disk, DfpReceiveDriveData, input, (uint)input.Length,
                output, (uint)output.Length, out uint returned, IntPtr.Zero) || returned < 56)
            return string.Empty;
        return ReadAtaString(output.AsSpan(16 + 20, 20), stopAtNull: true);
    }

    /// <summary>
    /// Reads serial, model, firmware and capacity from the SCSI miniport IDENTIFY request.
    /// The interface keeps the original unsigned 32-bit sector fields.
    /// </summary>
    public static bool TryGetIdeDiskSerialNumber(out string serialNumber, out string modelNumber,
        out string firmwareRev, out uint totalAddressableSectors, out uint sectorCapacity,
        out ushort sectorsPerTrack)
    {
        serialNumber = modelNumber = firmwareRev = string.Empty;
        totalAddressableSectors = sectorCapacity = 0;
        sectorsPerTrack = 0;
        if (!OperatingSystem.IsWindows()) return false;

        using SafeFileHandle scsi = CreateFile(@"\\.\Scsi0:", GenericRead | GenericWrite,
            ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (scsi.IsInvalid) return false;

        const int srbSize = 28;
        int dataSize = IdentifyInputSize + IdentifyBufferSize;
        byte[] packet = new byte[srbSize + dataSize];
        BinaryPrimitives.WriteUInt32LittleEndian(packet, srbSize);
        Encoding.ASCII.GetBytes("SCSIDISK").CopyTo(packet, 4);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(12), 2); // driver timeout seconds
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(16), IoctlScsiMiniportIdentify);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(24), (uint)dataSize);
        MakeIdentifyInput().CopyTo(packet, srbSize);

        if (!DeviceIoControl(scsi, IoctlScsiMiniport, packet, (uint)packet.Length,
                packet, (uint)packet.Length, out uint bytesReturned, IntPtr.Zero))
            return false;

        // Source casts pOutData+16 to TIdSector. pOutData begins at packet+28.
        int sector = srbSize + 16;
        if (bytesReturned < sector + 512) return false;
        ReadOnlySpan<byte> identify = packet.AsSpan(sector, 512);
        serialNumber = ReadAtaString(identify.Slice(20, 20));
        firmwareRev = ReadAtaString(identify.Slice(46, 8));
        modelNumber = ReadAtaString(identify.Slice(54, 40));
        // The Pascal routine calls its generic ChangeByteOrder helper on these
        // numeric fields too, reversing the field bytes before interpreting them.
        totalAddressableSectors = BinaryPrimitives.ReadUInt32BigEndian(identify.Slice(120, 4));
        sectorCapacity = BinaryPrimitives.ReadUInt32BigEndian(identify.Slice(114, 4));
        sectorsPerTrack = BinaryPrimitives.ReadUInt16BigEndian(identify.Slice(112, 2));
        return true;
    }

    /// <summary>Legacy Pascal var-parameter convenience overload.</summary>
    public static bool GetIdeDiskSerialNumber(ref string serialNumber, ref string modelNumber,
        ref string firmwareRev, ref uint totalAddressableSectors, ref uint sectorCapacity,
        ref ushort sectorsPerTrack)
    {
        bool ok = TryGetIdeDiskSerialNumber(out string serial, out string model, out string firmware,
            out uint sectors, out uint capacity, out ushort perTrack);
        if (ok)
        {
            serialNumber = serial;
            modelNumber = model;
            firmwareRev = firmware;
            totalAddressableSectors = sectors;
            sectorCapacity = capacity;
            sectorsPerTrack = perTrack;
        }
        return ok;
    }

    public static string GetCpuIDstringEx()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        var system = new SystemInfo();
        GetSystemInfo(ref system);
        return string.Concat(system.OemId.ToString(CultureInfo.InvariantCulture),
            system.ProcessorCount.ToString(CultureInfo.InvariantCulture),
            system.ProcessorType.ToString(CultureInfo.InvariantCulture),
            system.ProcessorRevision.ToString(CultureInfo.InvariantCulture));
    }

    public static string GetCpuName()
    {
        if (!X86Base.IsSupported) return string.Empty;
        Span<byte> name = stackalloc byte[48];
        for (int block = 0; block < 3; block++)
        {
            int leaf = unchecked((int)(0x80000002u + (uint)block));
            var regs = X86Base.CpuId(leaf, 0);
            int offset = block * 16;
            BinaryPrimitives.WriteInt32LittleEndian(name.Slice(offset, 4), regs.Eax);
            BinaryPrimitives.WriteInt32LittleEndian(name.Slice(offset + 4, 4), regs.Ebx);
            BinaryPrimitives.WriteInt32LittleEndian(name.Slice(offset + 8, 4), regs.Ecx);
            BinaryPrimitives.WriteInt32LittleEndian(name.Slice(offset + 12, 4), regs.Edx);
        }
        int terminator = name.IndexOf((byte)0);
        return Encoding.Latin1.GetString(terminator < 0 ? name : name[..terminator]);
    }

    /// <summary>Legacy M2SERVER count string; CountSetBits's source behavior is retained.</summary>
    public static string GetCPUCount()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        uint bytes = 0;
        _ = GetLogicalProcessorInformation(IntPtr.Zero, ref bytes);
        if (bytes == 0) return string.Empty;
        IntPtr buffer = Marshal.AllocHGlobal(checked((int)bytes));
        try
        {
            if (!GetLogicalProcessorInformation(buffer, ref bytes)) return string.Empty;
            int size = Marshal.SizeOf<LogicalProcessorInformation>();
            int count = (int)(bytes / (uint)size);
            int cores = 0, numa = 0, logical = 0, packages = 0;
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<LogicalProcessorInformation>(IntPtr.Add(buffer, checked(i * size)));
                switch (item.Relationship)
                {
                    case 0: cores++; break; // RelationProcessorCore
                    case 1: numa++; break;  // RelationNumaNode
                    case 2:
                        // Delphi CountSetBits overwrites rather than accumulates its count and
                        // consequently returns one iff mask bit 1 (the second-lowest bit) is clear.
                        if ((item.ProcessorMask.ToUInt64() & 2) == 0) logical++;
                        break;
                    case 3: packages++; break; // RelationProcessorPackage
                }
            }
            return string.Format(CultureInfo.InvariantCulture,
                "NumaNodes={0} PhysicalProcessorPackages={1} ProcessorCores={2} LogicalProcessors={3}",
                numa, packages, cores, logical);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public static string GetMemorySize()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return string.Empty;
        ulong size = status.TotalPhysical;
        if (size > 1024UL * 1024 * 1024) return Math.Round(size / (1024d * 1024 * 1024), MidpointRounding.ToEven).ToString(CultureInfo.CurrentCulture) + "GB";
        if (size > 1024UL * 1024) return Math.Round(size / (1024d * 1024), MidpointRounding.ToEven).ToString(CultureInfo.CurrentCulture) + "MB";
        if (size > 1024UL) return Math.Round(size / 1024d, MidpointRounding.ToEven).ToString(CultureInfo.CurrentCulture) + "KB";
        return size.ToString(CultureInfo.CurrentCulture) + "Bytes";
    }

    public static string GetAdapterMac(int adapterNumber)
    {
        if (adapterNumber < 0) return string.Empty;
        try
        {
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            return adapterNumber < interfaces.Length
                ? Convert.ToHexString(interfaces[adapterNumber].GetPhysicalAddress().GetAddressBytes())
                : string.Empty;
        }
        catch (NetworkInformationException) { return string.Empty; }
        catch (PlatformNotSupportedException) { return string.Empty; }
    }

    public static string GetNetCardName()
    {
        if (!OperatingSystem.IsWindows()) return string.Empty;
        try
        {
            using RegistryKey? root = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkCards", writable: false);
            if (root is null) return string.Empty;
            // Keep the registry's enumeration order: the Pascal RegEnumKeyEx
            // helper chooses the first returned NetworkCards subkey.
            foreach (string keyName in root.GetSubKeyNames())
            {
                using RegistryKey? key = root.OpenSubKey(keyName, writable: false);
                string? service = key?.GetValue("ServiceName") as string;
                if (!string.IsNullOrEmpty(service)) return service;
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
        return string.Empty;
    }

    public static string GetNetCardMac(string netCardName)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(netCardName)) return string.Empty;
        using SafeFileHandle device = CreateFile(@"\\.\" + netCardName, GenericRead | GenericWrite,
            ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (device.IsInvalid) return string.Empty;
        byte[] input = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(input, 0x01010101); // OID_802_3_PERMANENT_ADDRESS
        byte[] output = new byte[256];
        if (!DeviceIoControl(device, 0x00170002, input, 4, output, (uint)output.Length,
                out uint returned, IntPtr.Zero) || returned == 0 || returned > output.Length)
            return string.Empty;
        return Convert.ToHexString(output.AsSpan(0, (int)returned));
    }

    public static string FormatMac(string mac)
    {
        if (mac is null || mac.Length < 12) return string.Empty;
        return string.Join('-', Enumerable.Range(0, 6).Select(i => mac.Substring(i * 2, 2)));
    }

    private static byte[] MakeIdentifyInput()
    {
        byte[] input = new byte[IdentifyInputSize];
        BinaryPrimitives.WriteUInt32LittleEndian(input, IdentifyBufferSize);
        input[5] = 1;       // bSectorCountReg
        input[6] = 1;       // bSectorNumberReg
        input[9] = 0xA0;    // bDriveHeadReg
        input[10] = 0xEC;   // IDENTIFY DEVICE
        return input;
    }

    private static string ReadAtaString(ReadOnlySpan<byte> bytes, bool stopAtNull = false)
    {
        byte[] data = bytes.ToArray();
        for (int i = 0; i + 1 < data.Length; i += 2)
            (data[i], data[i + 1]) = (data[i + 1], data[i]);
        int length = stopAtNull ? Array.IndexOf(data, (byte)0) : -1;
        if (length < 0) length = data.Length;
        return Encoding.Latin1.GetString(data, 0, length);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OsVersionInfo
    {
        public int Size;
        public uint Major;
        public uint Minor;
        public uint Build;
        public uint PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ServicePack;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public ushort SpecVersion, DriverVersion, Size, DriverExtra;
        public uint Fields;
        // The Delphi helper only reads display frequency; reserve the native 16-byte union.
        public ushort Orientation, PaperSize, PaperLength, PaperWidth, Scale, Copies, DefaultSource, PrintQuality;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public ushort LogPixels;
        public uint BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
        public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemInfo
    {
        public uint OemId;
        public uint PageSize;
        public IntPtr MinimumApplicationAddress;
        public IntPtr MaximumApplicationAddress;
        public UIntPtr ActiveProcessorMask;
        public uint ProcessorCount;
        public uint ProcessorType;
        public uint AllocationGranularity;
        public ushort ProcessorLevel;
        public ushort ProcessorRevision;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct MemoryStatusEx
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LogicalProcessorInformation
    {
        public UIntPtr ProcessorMask;
        public int Relationship;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] Information;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security,
        uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, uint inputSize,
        byte[] output, uint outputSize, out uint bytesReturned, IntPtr overlapped);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetVersionExW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVersionEx(ref OsVersionInfo version);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice displayDevice, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(string? device, uint modeNumber, ref DevMode mode);

    [DllImport("kernel32.dll")]
    private static extern void GetSystemInfo(ref SystemInfo info);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint returnedLength);
}
