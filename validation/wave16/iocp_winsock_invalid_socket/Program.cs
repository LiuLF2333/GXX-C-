using GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(IocpWinsock2.INVALID_SOCKET == nuint.MaxValue,
    "INVALID_SOCKET must set every native SOCKET bit");
Check(TSocket.Invalid.Value == IocpWinsock2.INVALID_SOCKET,
    "the Delphi-style TSocket sentinel must agree with INVALID_SOCKET");
Check(new TSocket(IocpWinsock2.INVALID_SOCKET).IsInvalid,
    "a failed native socket result must be recognized as invalid");
Check(!new TSocket((nuint)uint.MaxValue - 1).IsInvalid,
    "ordinary native socket values must not be treated as invalid");

Console.WriteLine($"WinSock INVALID_SOCKET check passed for {IntPtr.Size * 8}-bit SOCKET.");
