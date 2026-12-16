# Wave 33 / 007 — M2Locker read-timeout parity

Compared `M2Engine/M2Locker.pas` with `staged/M2Engine/M2Locker.cs`, focusing on `TSafeList`, `TSafeStringList`, and `TM2CriticalSection` read-lock diagnostics and lock-id cleanup.

Delphi's `TSafeList.LockR` leaves its failed-read diagnostic commented out, and `TSafeList.UnLockR` does not clear `FLockerID`. `TSafeStringList.LockR` and `TM2CriticalSection.LockR` report a failed read, while their read-unlock methods clear `FLockerID`. The C# shared lock wrapper previously emitted read-timeout diagnostics for all three and cleared the lock ID after every final read unlock. It now applies the Delphi policies by lock type.

The focused Release check source-anchors these branches, acquires a write lock on one task, holds a competing read attempt through the one-second timeout, and verifies diagnostic count/message and retained owner ID. It also checks successful read-unlock behavior for each wrapper type.

```powershell
dotnet run --project validation/wave33/007/M2LockerParity.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave6/035/M2LockerWrapperPolicy.Check.csproj --configuration Release -p:NuGetAudit=false
```

Both Release checks passed.

## Lock ownership boundary

The Delphi spin-lock wrappers call `EndRead` or `EndWrite` without proving the current thread acquired the lock. The C# `ReaderWriterLockSlim` wrapper intentionally returns from an unmatched unlock, which avoids decrementing another thread's packed state or releasing its lock. This ownership-safe behavior remains. The change in this audit only aligns per-wrapper diagnostic and last-lock-id behavior.
