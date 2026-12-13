// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore.Connections;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Arc.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// Represents the tenant, connection purpose and read model overlay an observer subscribed under, restored whenever it
/// re-queries.
/// </summary>
/// <param name="tenant">The tenant captured at subscription, if any.</param>
/// <param name="purpose">The connection purpose captured at subscription.</param>
/// <param name="overlays">The <see cref="IReadModelOverlays"/> to enter the overlay with, if any.</param>
/// <param name="overlay">The <see cref="ReadModelOverlay"/> captured at subscription.</param>
sealed class ObserverContext(TenantId? tenant, ConnectionPurpose purpose, IReadModelOverlays? overlays, ReadModelOverlay overlay)
{
    /// <summary>
    /// Gets the <see cref="ReadModelOverlay"/> the observer reads through.
    /// </summary>
    internal ReadModelOverlay Overlay => overlay;

    /// <summary>
    /// Capture the context of the current execution flow.
    /// </summary>
    /// <param name="services">The <see cref="IServiceProvider"/> to find the tenant accessor in.</param>
    /// <returns>The captured <see cref="ObserverContext"/>.</returns>
    internal static ObserverContext Capture(IServiceProvider services)
    {
        var overlays = services.GetService<IReadModelOverlays>();
        return new(services.GetService<ITenantIdAccessor>()?.Current, ConnectionPurposeScope.Current, overlays, overlays?.Current ?? ReadModelOverlay.Production);
    }

    /// <summary>
    /// Begin a scope on the current execution flow with the captured context.
    /// </summary>
    /// <returns>An <see cref="IDisposable"/> that restores the previous context when disposed.</returns>
    internal IDisposable Begin() => new Scopes(tenant, purpose, overlay.IsProduction ? null : overlays?.Enter(overlay));

    sealed class Scopes : IDisposable
    {
        readonly IDisposable _purpose;
        readonly IDisposable? _emission;
        readonly IDisposable? _connection;
        readonly IDisposable? _overlay;

        public Scopes(TenantId? tenant, ConnectionPurpose purpose, IDisposable? overlay)
        {
            _overlay = overlay;
            _purpose = ConnectionPurposeScope.Begin(purpose);
            if (tenant is { } captured)
            {
                _emission = TenantIdAccessor.Independent.BeginEmission(captured);
                _connection = ConnectionTenantScope.Begin(captured);
            }
        }

        public void Dispose()
        {
            _overlay?.Dispose();
            _connection?.Dispose();
            _emission?.Dispose();
            _purpose.Dispose();
        }
    }
}
