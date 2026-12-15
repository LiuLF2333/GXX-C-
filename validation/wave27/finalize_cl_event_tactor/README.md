# Wave 27 Client-HGE cache release and disposal

The Delphi `TClEvent.Finalize` and `TActor.Finalize` methods release cached
graphics state while keeping the object reusable. In C#, those operations are
named `ReleaseCachedSurfaces` and `FinalizeActorResources` respectively; terminal
object teardown uses `IDisposable.Dispose` and has no finalizer because the
renderer owns the native texture resources.

The focused check links `clEvent.cs` directly into a warnings-as-errors project
and exercises its primary and secondary texture cache release through a
recording event runtime. It also exercises reusable actor cache reset and
terminal disposal through `ClientActor.Core.Port`, and checks the Delphi source
anchors and C# source API shape.

Run it with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave27\finalize_cl_event_tactor\FinalizeClientComponents.Check.csproj -c Release
```
