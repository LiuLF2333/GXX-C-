# Wave 21 validation

Wave 21 adds focused checks for the remaining GameCenter, DBServer, LoginGate, and SelGate host
boundaries. Each project lists its source files explicitly, so generated
`obj`/`bin` files are not compiled accidentally. Run the checks from
`GameOfGeeM2/CSharpPort` with `-c Release`.

The security build boundary and permanently excluded ClientBass/BASS projects
are documented in [SAFE_BUILD.md](SAFE_BUILD.md). Do not add those projects to
the validator loop below.

## Validators

| Area | Project | Coverage |
| --- | --- | --- |
| GameCenter backup path migration | `validation/wave21/gmain_rebase/GMain.Rebase.Check.csproj` | Delphi-compatible case-insensitive root replacement, source/destination validation, partial `BackList.txt` writes, and `ClearServer` path rebasing. |
| GameCenter ClearServer config | `validation/wave21/clearserver_config/ClearServer.Config.Check.csproj` | `MyGetTxt`, `MyGetFile`, and `MyGetDir` defaults, persistence, and root rebasing. |
| GameCenter AutoStart | `validation/wave21/gamecenter_autostart/GameCenterAutoStart.Check.csproj` | `[Setup] AutoStart` read/write behavior and immediate UI state updates. |
| GameCenter backup composition | `validation/wave21/gamecenter_composition/GameCenterBackupComposition.Check.csproj` | Persisted-task synchronization, start/stop/clear/dispose lifecycle, and timer-backed host composition. |
| GameCenter configuration lifecycle | `validation/wave21/gamecenter_config/GameCenter.ConfigLifecycle.Check.csproj` | Initialization order, `BackList.txt` defaults/filtering, startup timer, delayed cleanup, and disposal. |
| GameCenter default tasks | `validation/wave21/gamecenter_default_tasks/GameCenterDefaultBackupTask.Check.csproj` | Default backup task creation and schedule/mode defaults. |
| DBServer runtime composition | `validation/wave21/dbserver_runtime/DbServerRuntimeComposition.Check.csproj` | Provider-neutral runtime creation, MySQL HumanExport data source, menu wiring, lifecycle hooks, and disposal. |
| HumanExport query errors | `validation/wave21/humanexport_errors/HumanExport.Errors.Check.csproj` | Delphi-compatible exception reporting and empty-result fallback for role/mobile queries. |
| HumanExport menu | `validation/wave21/humanexport_menu/HumanExportMenu.Check.csproj` | Owner propagation, fresh modal form/host per invocation, and modal result forwarding. |
| PE artifact provenance | `validation/wave21/pe_metadata/PeMetadata.Check.csproj` | Read-only CLR/PE metadata, CodeView/PDB provenance, assembly naming, and explicit non-BASS/quarantined-checker exclusion. |
| PE artifact SHA-256 manifest | `validation/wave21/pe_manifest/PeManifest.Check.csproj` | Read-only SHA-256 fingerprints for the four approved non-BASS Release artifacts; rejects BASS/quarantined checker names. |
| M2Engine process messages | `validation/wave21/object_messages/ObjectMessages.Check.csproj` | `SendMsg`/delayed/update queue semantics, offline/dummy/ghost filtering, payload bytes, due-time handling, and Delphi source anchors. |
| SelGate session composition | `validation/wave21/selgate_session/SelGate.Session.Check.csproj` | Session lookup, client-thread ownership, callback routing, and lifecycle/disposal semantics. |

| LoginGate session composition | `validation/wave21/logingate_session/LoginGate.Session.Check.csproj` | Session lookup, lifecycle, timer and callback routing seams. |
| Protocol constants | `validation/wave21/protocol_constants/Protocol.Constants.Check.csproj` | Shared command/constant mappings used by LoginGate and server hosts. |
| Launcher ACP | `validation/wave21/launcher_acp/Launcher.Acp.Check.csproj` | Windows ACP conversion and launcher configuration boundaries. |
| M2Engine gameplay | `validation/wave21/m2_gameplay/M2Gameplay.Integration.Check.csproj` | Remaining ObjDummy/CustomActor behavior seams and host dependencies. |
| Safe build matrix | `validation/wave21/safe_build/SafeReleaseBuild.Check.csproj` | Explicit source manifests and exclusion of ClientBass/BASS and generated outputs. |
| Security inventory | `validation/wave21/security_inventory/Security.Inventory.Check.csproj` | Read-only verification that Huorong-quarantined ProjectAudit artifacts and BASS projects remain excluded. |

Additional M2Engine and client boundary checks:

| Area | Project | Coverage |
| --- | --- | --- |
| M2 payload encoding | `validation/wave21/m2_payload/M2Payload.Check.csproj` | ACP/AnsiString byte encoding, exact `BuffLen`, embedded NUL handling, and no implicit terminator. |
| M2 message encoding | `validation/wave21/m2_message_encoding/M2MessageEncoding.Check.csproj` | System ACP defaults, strict fallback behavior, and NUL-terminated message helper. |
| M2 process-message ABI | `validation/wave21/process_message_abi/ProcessMessageAbi.Check.csproj` | x64 `TProcessMessage` field offsets and 64-byte packed layout. |
| M2 gameplay constants | `validation/wave21/gameplay_message_constants/GameplayMessageConstants.Check.csproj` | Source-backed action/attack/movement message identifiers and predicates. |
| M2 map/scene host | `validation/wave21/m2_map_scene/MapSceneAdapter.Check.csproj` | Walkability, occupancy, next-position edge cases, and scene callbacks. |
| M2 object messages | `validation/wave21/object_messages/ObjectMessages.Check.csproj` | Queue replacement, delay/tick-wrap, offline/ghost filtering, and payload dispatch. |
| M2 update delays | `validation/wave21/send_update_policy/SendUpdatePolicy.Check.csproj` | `SendUpdateMsgA` delay caps, unknown-message default, and tick-wrap handling. |
| ObjDummy movement | `validation/wave21/objdummy_movement/ObjDummy.Movement.Check.csproj` | Navigation, pickup ordering, arrival cleanup, and unsigned tick differences. |
| ObjDummy attack host | `validation/wave21/dummy_attack_host/DummyAttackHost.Check.csproj` | Injected combat callbacks, cooldowns, and class-specific attack ordering. |
| CustomActor rendering | `validation/wave21/customactor_render/CustomActorRender.Check.csproj` | Draw-order plans and renderer host dispatch. |

The DBServer HumanExport path now has a provider-neutral composition root.  The
runtime factory owns the role-database lifetime, adapts MySQL role and mobile
queries to the export data source, and creates a fresh modal export form for
each menu invocation while forwarding the DBServer owner.  Query failures are
reported through the injected diagnostics callback and return empty results,
matching Delphi's `THumanDB` wrappers; the menu adapter preserves that boundary
without embedding provider configuration in the form.

To run every Wave 21 validator in PowerShell:

```powershell
Get-ChildItem validation/wave21 -Recurse -Filter *.csproj |
  Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
  ForEach-Object { dotnet run --project $_.FullName -c Release --no-restore }
```

The production projects remain separately validated with warnings treated as
errors:

```text
dotnet build GameCenter.Port.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
dotnet build DBServer.Setting.Port.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
```

The PE provenance check is read-only and never loads or executes a managed or
native image. It inspects only the four existing non-BASS Release artifacts;
`ClientBass.Port.dll` and `ClientBass.ProjectAudit.Check.dll` are intentionally
excluded because Huorong previously quarantined the audit checker.

ClientBass/BASS projects and the quarantined ProjectAudit checker are outside
the migration and are not built by these checks.

## M2Engine gameplay integration audit

Wave 21 also assigns the remaining M2Engine gameplay boundary work to isolated
audits.  These checks deliberately keep the existing behavior slices intact
while making their host dependencies explicit:

| Area | Boundary under review | Current status |
| --- | --- | --- |
| `ObjDummy` | Movement, target selection, direction changes, and the `TPlayObject` hierarchy | Behavior slice is source-checked; full hierarchy composition is still host-owned. |
| `CustomActor` | Target/effect state and `PlayScene` effect-list lifecycle | Parsing and state helpers are source-checked; renderer/effect host services remain injectable seams. |
| Combat host | Attack and damage callbacks used by gameplay objects | Adapter work is isolated from the Delphi units; no behavior-free gameplay stubs are introduced. |
| Map/scene host | Walkability, occupancy, and scene lookup services | Map ABI and coordinate helpers are covered; a complete scene runtime is still pending. |
| Renderer/audio host | Draw, animation, and sound/effect dispatch | Existing client slices remain buildable; concrete renderer/audio ownership stays with the application host. |

The full `StagedAudit.csproj` is therefore expected to continue reporting
unresolved symbols in `ObjDummy.cs` and `CustomActor.cs` until those concrete
host services are composed.  The portable audit and focused validators remain
the authoritative checks for the behavior slices that are already integrated.

Additional Wave 21 validators now present:

| Area | Project | Coverage |
| --- | --- | --- |
| Client WinSock extensions | `validation/wave21/clientwinsock_ext/ClientWinSockExtensions.Check.csproj` | Delphi-compatible socket extension defaults and source anchors. |
| M2 gameplay host | `validation/wave21/m2_gameplay/M2Gameplay.Integration.Check.csproj` | Gameplay host adapters for attack and target dispatch boundaries. |
| Dummy attack host | `validation/wave21/dummy_attack_host/DummyAttackHost.Check.csproj` | `ObjDummy` attack callback composition and lifecycle. |
| LoginGate lifecycle | `validation/wave21/logingate_lifecycle/LoginGate.Lifecycle.Check.csproj` | Start/stop ordering and timer/config seams. |
| LoginGate session | `validation/wave21/logingate_session/LoginGate.Session.Check.csproj` | Session lookup, callback routing, and disposal boundaries. |
| SelGate session | `validation/wave21/selgate_session/SelGate.Session.Check.csproj` | Session lifecycle and callback composition. |
| Launcher ACP | `validation/wave21/launcher_acp/Launcher.Acp.Check.csproj` | System ACP persistence and text conversion. |
| Launcher startup | `validation/wave21/launcher_startup/Launcher.Startup.Check.csproj` | Startup configuration and process lifecycle ordering. |
| PE metadata | `validation/wave21/pe_metadata/PeMetadata.Check.csproj` | Delphi-compatible PE metadata parsing boundaries. |
| Protocol constants | `validation/wave21/protocol_constants/Protocol.Constants.Check.csproj` | Shared command/constant mappings used by LoginGate and server hosts. |
| Safe Release build | `validation/wave21/safe_build/SafeReleaseBuild.Check.csproj` | Exclusion of ClientBass/BASS and the quarantined audit checker from the strict matrix. |
# GShare persistence

`gshare_persistence/GShare.Persistence.Check.csproj` verifies the managed GameCenter configuration writer against Delphi `GMain.SaveConfig`: key names, 16-bit DataSaveDB port wrapping, RunGate port persistence, and omission of transient RunGate start flags.

