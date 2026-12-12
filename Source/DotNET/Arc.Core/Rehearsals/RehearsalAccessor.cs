// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Switching;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the default <see cref="IRehearsalAccessor"/>.
/// </summary>
/// <param name="requests">The <see cref="IHttpRequestContextAccessor"/> giving the current request.</param>
[IgnoreConvention]
public class RehearsalAccessor(IHttpRequestContextAccessor requests) : IRehearsalAccessor
{
    static readonly AsyncLocal<RehearsalContext?> _entered = new();

    /// <inheritdoc/>
    public RehearsalContext Current
    {
        get
        {
            if (_entered.Value is { } entered)
            {
                return entered;
            }

            if (requests.Current is not { } request)
            {
                return RehearsalContext.Production;
            }

            // The request pipeline resolves after authentication; resolving here is the fallback for hosts that did not.
            var resolution = RehearsalResolutions.Cached(request) ?? RehearsalResolutions.For(request).AsTask().GetAwaiter().GetResult();
            return resolution.Context ?? throw new RehearsalNotAllowed(resolution.Refusal!.Value, resolution.RequestedRehearsal);
        }
    }

    /// <inheritdoc/>
    public IDisposable Enter(RehearsalDefinition? rehearsal)
    {
        var previous = _entered.Value;
        _entered.Value = new(rehearsal, null, AvailabilityOverridePermission.None, RehearsalTrust.Scope);
        return new Scope(() => _entered.Value = previous);
    }

    sealed class Scope(Action leave) : IDisposable
    {
        public void Dispose() => leave();
    }
}
