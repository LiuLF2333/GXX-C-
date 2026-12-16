# Wave 33 / 001 — DataManage source audit

Compared `GameOfGeeM2/M2Engine/DataManage.pas` with `staged/M2Engine/DataManage.cs` and its COM-apartment helper.

The reviewed paths include `CreateAccessDB` invocation and its intentionally unused result, shop-table/index creation, Jet connection defaults, initial-connect error logging, reconnect and disconnect state, exact table-name lookup, replacement of a table wrapper, query forwarding, recursive critical-section use, and COM initialize/uninitialize pairing. The existing C# slice retains the unit-global query behavior by directing table access through the currently active shared database state. No source-backed production change was needed in this review.

One deliberate safety boundary remains for multiple live engines. Delphi stores the connection and query in unit globals. If a newer engine is destroyed while an older one remains alive, those globals point to freed objects. The C# slice retains its existing shared-state stack and restores the older state after the newer engine is disposed. This differs from the unsafe Delphi lifetime edge, and `port_055` explicitly checks the safe restoration. The review leaves that behavior unchanged.

Release checks passed on this host:

```powershell
dotnet run --project validation/port_055/Port055.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave6/012/DataManageComApartmentPolicy.Check.csproj --configuration Release -p:NuGetAudit=false
```

The first exercises table/query behavior, shared active state, connection failures, recursive locking, and COM lifetime callbacks using fakes. The second exercises apartment cleanup on normal and exceptional construction/destruction. Neither test creates an Access database or requires the Jet provider.
