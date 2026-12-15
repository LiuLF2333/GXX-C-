using GameOfGeeM2.CSharp.ClientHge;

var api = new FakeApi();
if (!AntiPlugPrivilege.EnableDebugPrivilege(api)) throw new Exception("Expected privilege API success.");
if (api.Access != (AntiPlugPrivilege.TokenQuery | AntiPlugPrivilege.TokenAdjustPrivileges)) throw new Exception("Token access mismatch.");
if (api.Privileges.PrivilegeCount != 1 || api.Privileges.Privileges.Luid.LowPart != 123 ||
    api.Privileges.Privileges.Luid.HighPart != -7 || api.Privileges.Privileges.Attributes != AntiPlugPrivilege.SePrivilegeEnabled)
    throw new Exception("TOKEN_PRIVILEGES contents mismatch.");
if (api.ClosedToken != 42) throw new Exception("Token was not closed.");

var lookupFailure = new FakeApi { LookupResult = false };
if (AntiPlugPrivilege.EnableDebugPrivilege(lookupFailure)) throw new Exception("Lookup failure must return false.");
if (lookupFailure.ClosedToken != 42) throw new Exception("Opened token must be closed after lookup failure.");

var adjustFailure = new FakeApi { AdjustResult = false };
if (AntiPlugPrivilege.EnableDebugPrivilege(adjustFailure)) throw new Exception("Adjust failure must return false.");
Console.WriteLine("uAntiPlug privilege-path checks passed.");

sealed class FakeApi : IAntiPlugPrivilegeApi
{
    public uint Access { get; private set; }
    public nint ClosedToken { get; private set; }
    public AntiPlugTokenPrivileges Privileges { get; private set; }
    public bool LookupResult { get; init; } = true;
    public bool AdjustResult { get; init; } = true;
    public nint GetCurrentProcess() => 1;
    public bool OpenProcessToken(nint process, uint desiredAccess, out nint token)
    { Access = desiredAccess; token = 42; return true; }
    public bool LookupPrivilegeValue(string? systemName, string privilegeName, out AntiPlugLuid luid)
    { luid = new AntiPlugLuid { LowPart = 123, HighPart = -7 }; return LookupResult; }
    public bool AdjustTokenPrivileges(nint token, bool disableAllPrivileges, AntiPlugTokenPrivileges newState,
        uint previousStateBufferLength, out AntiPlugTokenPrivileges previousState, out uint returnLength)
    { Privileges = newState; previousState = default; returnLength = 0; return AdjustResult; }
    public bool CloseHandle(nint handle) { ClosedToken = handle; return true; }
}
