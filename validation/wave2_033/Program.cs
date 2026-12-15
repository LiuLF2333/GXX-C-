using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

Check(Marshal.SizeOf<QosFlowSpec>() == 32, "FLOWSPEC is 32 bytes");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.TokenRate)).ToInt32() == 0, "TokenRate offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.TokenBucketSize)).ToInt32() == 4, "TokenBucketSize offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.PeakBandwidth)).ToInt32() == 8, "PeakBandwidth offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.Latency)).ToInt32() == 12, "Latency offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.DelayVariation)).ToInt32() == 16, "DelayVariation offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.ServiceType)).ToInt32() == 20, "ServiceType offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.MaxSduSize)).ToInt32() == 24, "MaxSduSize offset");
Check(Marshal.OffsetOf<QosFlowSpec>(nameof(QosFlowSpec.MinimumPolicedSize)).ToInt32() == 28, "MinimumPolicedSize offset");

Check(Marshal.SizeOf<QosObjectHeader>() == 8, "QOS_OBJECT_HDR is 8 bytes");
Check(Marshal.OffsetOf<QosObjectHeader>(nameof(QosObjectHeader.ObjectType)).ToInt32() == 0, "ObjectType offset");
Check(Marshal.OffsetOf<QosObjectHeader>(nameof(QosObjectHeader.ObjectLength)).ToInt32() == 4, "ObjectLength offset");
Check(Marshal.SizeOf<QosShapeDiscardMode>() == 12, "QOS_SD_MODE is 12 bytes");
Check(Marshal.OffsetOf<QosShapeDiscardMode>(nameof(QosShapeDiscardMode.ObjectHdr)).ToInt32() == 0, "shape header offset");
Check(Marshal.OffsetOf<QosShapeDiscardMode>(nameof(QosShapeDiscardMode.ShapeDiscardMode)).ToInt32() == 8, "shape mode offset");
Check(Marshal.SizeOf<QosShapingRate>() == 12, "QOS_SHAPING_RATE is 12 bytes");
Check(Marshal.OffsetOf<QosShapingRate>(nameof(QosShapingRate.ShapingRate)).ToInt32() == 8, "shaping rate offset");
Check(Marshal.SizeOf<QOS>() == (IntPtr.Size == 8 ? 80 : 72), "QOS native aggregate layout");
Check(Marshal.OffsetOf<QOS>(nameof(QOS.ProviderSpecific)).ToInt32() == 64, "QOS provider buffer follows two flow specs");
Check(Marshal.SizeOf<QOS32>() == 72, "QOS32 layout");
Check(Marshal.OffsetOf<QOS32>(nameof(QOS32.ProviderSpecific)).ToInt32() == 64, "QOS32 provider buffer offset");
Check(Marshal.SizeOf<QOS64>() == 80, "QOS64 layout");
Check(Marshal.OffsetOf<QOS64>(nameof(QOS64.ProviderSpecific)).ToInt32() == 64, "QOS64 provider buffer offset");

Check(QosConstants.SERVICETYPE_NOTRAFFIC == 0, "service no traffic");
Check(QosConstants.SERVICETYPE_BESTEFFORT == 1, "service best effort");
Check(QosConstants.SERVICETYPE_CONTROLLEDLOAD == 2, "service controlled load");
Check(QosConstants.SERVICETYPE_GUARANTEED == 3, "service guaranteed");
Check(QosConstants.SERVICETYPE_NETWORK_UNAVAILABLE == 4, "service unavailable");
Check(QosConstants.SERVICETYPE_GENERAL_INFORMATION == 5, "service general information");
Check(QosConstants.SERVICETYPE_NOCHANGE == 6, "service no change");
Check(QosConstants.SERVICETYPE_NONCONFORMING == 9, "service nonconforming");
Check(QosConstants.SERVICETYPE_NETWORK_CONTROL == 10, "service network control");
Check(QosConstants.SERVICETYPE_QUALITATIVE == 13, "service qualitative");
Check(QosConstants.SERVICE_BESTEFFORT == 0x80010000, "SERVICE_BESTEFFORT");
Check(QosConstants.SERVICE_CONTROLLEDLOAD == 0x80020000, "SERVICE_CONTROLLEDLOAD");
Check(QosConstants.SERVICE_GUARANTEED == 0x80040000, "SERVICE_GUARANTEED");
Check(QosConstants.SERVICE_QUALITATIVE == 0x80200000, "SERVICE_QUALITATIVE");
Check(QosConstants.SERVICE_NO_TRAFFIC_CONTROL == 0x81000000, "SERVICE_NO_TRAFFIC_CONTROL");
Check(QosConstants.SERVICE_NO_QOS_SIGNALING == 0x40000000, "SERVICE_NO_QOS_SIGNALING");
Check(QosConstants.QOS_NOT_SPECIFIED == uint.MaxValue, "QOS_NOT_SPECIFIED");
Check(QosConstants.POSITIVE_INFINITY_RATE == 0xFFFFFFFE, "POSITIVE_INFINITY_RATE");
Check(QosConstants.QOS_OBJECT_END_OF_LIST == 2001, "end-of-list object id");
Check(QosConstants.QOS_OBJECT_SD_MODE == 2002, "shape/discard object id");
Check(QosConstants.QOS_OBJECT_SHAPING_RATE == 2003, "shaping-rate object id");
Check(QosConstants.QOS_OBJECT_DESTADDR == 2004, "destination address object id");
Check(QosConstants.TC_NONCONF_BORROW_PLUS == 3, "borrow-plus mode");

Check(QosIoctl.SIO_GET_QOS == 0xC8000007, "SIO_GET_QOS");
Check(QosIoctl.SIO_GET_GROUP_QOS == 0xC8000008, "SIO_GET_GROUP_QOS");
Check(QosIoctl.SIO_SET_QOS == 0xC800000B, "SIO_SET_QOS");
Check(QosIoctl.SIO_SET_GROUP_QOS == 0xC800000C, "SIO_SET_GROUP_QOS");
Check(QosIoctl.SIO_GET_EXTENSION_FUNCTION_POINTER == 0xC8000006, "extension function ioctl");
Check(QosIoctl.SIO_ENABLE_CIRCULAR_QUEUEING == 0x28000002, "circular queueing ioctl");
Console.WriteLine($"QoS layout/value checks passed on {IntPtr.Size * 8}-bit process.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
