// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelOverlays"/>.
/// </summary>
/// <param name="rehearsals">The <see cref="IRehearsalAccessor"/> giving the rehearsal of the current work.</param>
[IgnoreConvention]
public class ReadModelOverlays(IRehearsalAccessor rehearsals) : IReadModelOverlays
{
    static readonly AsyncLocal<ReadModelOverlay?> _entered = new();

    /// <inheritdoc/>
    public ReadModelOverlay Current =>
        _entered.Value ?? (rehearsals.Current.Name is { } rehearsal ? ReadModelOverlay.ForRehearsal(rehearsal) : ReadModelOverlay.Production);

    /// <inheritdoc/>
    public IDisposable Enter(ReadModelOverlay overlay)
    {
        var previous = _entered.Value;
        _entered.Value = overlay;
        return new Scope(() => _entered.Value = previous);
    }

    sealed class Scope(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
