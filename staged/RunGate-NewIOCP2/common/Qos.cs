using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

/// <summary>Winsock QoS service type values from qos.h.</summary>
public static class QosConstants
{
    public const uint SERVICETYPE_NOTRAFFIC = 0x00000000;
    public const uint SERVICETYPE_BESTEFFORT = 0x00000001;
    public const uint SERVICETYPE_CONTROLLEDLOAD = 0x00000002;
    public const uint SERVICETYPE_GUARANTEED = 0x00000003;
    public const uint SERVICETYPE_NETWORK_UNAVAILABLE = 0x00000004;
    public const uint SERVICETYPE_GENERAL_INFORMATION = 0x00000005;
    public const uint SERVICETYPE_NOCHANGE = 0x00000006;
    public const uint SERVICETYPE_NONCONFORMING = 0x00000009;
    public const uint SERVICETYPE_NETWORK_CONTROL = 0x0000000A;
    public const uint SERVICETYPE_QUALITATIVE = 0x0000000D;

    public const uint SERVICE_BESTEFFORT = 0x80010000;
    public const uint SERVICE_CONTROLLEDLOAD = 0x80020000;
    public const uint SERVICE_GUARANTEED = 0x80040000;
    public const uint SERVICE_QUALITATIVE = 0x80200000;
    public const uint SERVICE_NO_TRAFFIC_CONTROL = 0x81000000;
    public const uint SERVICE_NO_QOS_SIGNALING = 0x40000000;

    public const uint QOS_NOT_SPECIFIED = 0xFFFFFFFF;
    public const uint POSITIVE_INFINITY_RATE = 0xFFFFFFFE;

    public const uint QOS_GENERAL_ID_BASE = 2000;
    public const uint QOS_OBJECT_END_OF_LIST = QOS_GENERAL_ID_BASE + 1;
    public const uint QOS_OBJECT_SD_MODE = QOS_GENERAL_ID_BASE + 2;
    public const uint QOS_OBJECT_SHAPING_RATE = QOS_GENERAL_ID_BASE + 3;
    public const uint QOS_OBJECT_DESTADDR = QOS_GENERAL_ID_BASE + 4;

    public const uint TC_NONCONF_BORROW = 0;
    public const uint TC_NONCONF_SHAPE = 1;
    public const uint TC_NONCONF_DISCARD = 2;
    public const uint TC_NONCONF_BORROW_PLUS = 3;
}

/// <summary>Pascal SERVICETYPE is a DWORD alias, not a managed enum.</summary>
public static class QosTypes
{
    public const int FlowSpecSize = 32;
    public const int QosObjectHeaderSize = 8;
    public const int QosShapeDiscardModeSize = 12;
    public const int QosShapingRateSize = 12;
}

/// <summary>
/// Winsock IOCTL values used to get/set QoS. These are repeated here because
/// qos.h documents them alongside the QoS payloads, while Delphi's source
/// obtains the same values from IocpWinsock2.pas.
/// </summary>
public static class QosIoctl
{
    private const uint IOC_IN = 0x80000000;
    private const uint IOC_OUT = 0x40000000;
    private const uint IOC_WS2 = 0x08000000;
    private const uint IOC_VOID = 0x20000000;
    private const uint IOC_INOUT = IOC_IN | IOC_OUT;

    public const uint SIO_ASSOCIATE_HANDLE = IOC_INOUT | IOC_WS2 | 1;
    public const uint SIO_ENABLE_CIRCULAR_QUEUEING = IOC_VOID | IOC_WS2 | 2;
    public const uint SIO_FIND_ROUTE = IOC_OUT | IOC_WS2 | 3;
    public const uint SIO_FLUSH = IOC_VOID | IOC_WS2 | 4;
    public const uint SIO_GET_BROADCAST_ADDRESS = IOC_OUT | IOC_WS2 | 5;
    public const uint SIO_GET_EXTENSION_FUNCTION_POINTER = IOC_INOUT | IOC_WS2 | 6;
    public const uint SIO_GET_QOS = IOC_INOUT | IOC_WS2 | 7;
    public const uint SIO_GET_GROUP_QOS = IOC_INOUT | IOC_WS2 | 8;
    public const uint SIO_MULTIPOINT_LOOPBACK = IOC_INOUT | IOC_WS2 | 9;
    public const uint SIO_MULTICAST_SCOPE = IOC_INOUT | IOC_WS2 | 10;
    public const uint SIO_SET_QOS = IOC_INOUT | IOC_WS2 | 11;
    public const uint SIO_SET_GROUP_QOS = IOC_INOUT | IOC_WS2 | 12;
}

/// <summary>
/// Winsock FLOWSPEC: eight ULONG fields, sequential 4-byte alignment. Field
/// names intentionally follow the Delphi/Windows spelling for source parity.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct QosFlowSpec
{
    public uint TokenRate;
    public uint TokenBucketSize;
    public uint PeakBandwidth;
    public uint Latency;
    public uint DelayVariation;
    public uint ServiceType;
    public uint MaxSduSize;
    public uint MinimumPolicedSize;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct QosObjectHeader
{
    public uint ObjectType;
    public uint ObjectLength;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct QosShapeDiscardMode
{
    public QosObjectHeader ObjectHdr;
    public uint ShapeDiscardMode;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct QosShapingRate
{
    public QosObjectHeader ObjectHdr;
    public uint ShapingRate;
}
