using System;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

using GameOfGeeM2.CSharp.ClientHge.Engine;

/// <summary>
/// Composition boundary for the recovered <see cref="CustomActor"/> unit.
/// Delphi keeps these services in process-wide client globals; the staged port
/// exposes them through <see cref="TActor.Runtime"/>.  This scope binds the
/// runtime for a host lifetime and restores the previous binding on disposal,
/// so tests and multiple embedded clients do not leak a global service.
/// </summary>
public sealed class CustomActorHostComposition : IDisposable
{
    private readonly IClientActorRuntime _runtime;
    private readonly IClientActorRuntime? _previous;
    private bool _disposed;

    private CustomActorHostComposition(IClientActorRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _previous = TActor.Runtime;
        TActor.Runtime = runtime;
    }

    /// <summary>Binds an actor runtime until the returned scope is disposed.</summary>
    public static CustomActorHostComposition Bind(IClientActorRuntime runtime) =>
        new(runtime);

    /// <summary>Creates an actor using the host's already-bound runtime.</summary>
    public CustomActor Create(TClientCustomMonsterConfig config)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(config);
        return new CustomActor(config);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        // Do not overwrite a newer host binding if a caller intentionally
        // replaced the process binding while this scope was alive.
        if (ReferenceEquals(TActor.Runtime, _runtime))
            TActor.Runtime = _previous;
        _disposed = true;
    }
}
