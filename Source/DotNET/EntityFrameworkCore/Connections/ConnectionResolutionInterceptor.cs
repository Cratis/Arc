// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Runtime.CompilerServices;
using Cratis.Arc.Connections;
using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Arc.EntityFrameworkCore.Connections;

/// <summary>
/// Represents a <see cref="DbConnectionInterceptor"/> that resolves the connection for the current tenant and purpose
/// every time a connection opens.
/// </summary>
/// <remarks>
/// <para>
/// Resolving when the connection opens rather than when the context is created is what makes this work with pooled
/// <c>DbContext</c> factories: a pooled context keeps its connection object, but every lease opens it again for whoever
/// is leasing it. The resolution is applied over the connection string the context was configured with, never over one
/// resolved for an earlier lease.
/// </para>
/// <para>
/// The purpose is <see cref="ConnectionPurpose.Runtime"/> unless <see cref="ConnectionPurposeScope"/> says otherwise. When
/// a connection fails to authenticate, the cached resolution is dropped so the next attempt picks up rotated credentials.
/// </para>
/// </remarks>
/// <param name="resolver">The <see cref="ICachingConnectionResolver"/> to resolve through.</param>
/// <param name="tenantIdAccessor">The <see cref="ITenantIdAccessor"/> for the current tenant.</param>
[IgnoreConvention]
public class ConnectionResolutionInterceptor(ICachingConnectionResolver resolver, ITenantIdAccessor tenantIdAccessor) : DbConnectionInterceptor
{
    readonly ConditionalWeakTable<DbConnection, string> _configured = [];

    /// <summary>
    /// Check whether an exception means the connection failed to authenticate.
    /// </summary>
    /// <param name="exception">The <see cref="Exception"/>.</param>
    /// <returns>True if it is an authentication failure, false if not.</returns>
    public static bool IsAuthenticationFailure(Exception? exception) => exception switch
    {
        null => false,
        DbException database when DatabaseProviders.All.Any(_ => _.IsAuthenticationFailure(database)) => true,

        // The server's own error decides; what it wraps must not cause another credential refresh.
        DbException database when DatabaseProviders.IsDriverServerException(database) => false,
        _ => IsAuthenticationFailure(exception.InnerException)
    };

    /// <inheritdoc/>
    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
    {
        // EF Core opens synchronously here, so the resolution is waited for. It is cached, so this only waits when the
        // cache is empty or expired.
        EnsureProviderFor(eventData);
        Apply(connection, resolver.Resolve(RequestFor(connection)).GetAwaiter().GetResult());
        return result;
    }

    /// <inheritdoc/>
    public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        EnsureProviderFor(eventData);
        Apply(connection, await resolver.Resolve(RequestFor(connection), cancellationToken));
        return result;
    }

    /// <inheritdoc/>
    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData) =>
        InvalidateOnAuthenticationFailure(connection, eventData.Exception);

    /// <inheritdoc/>
    public override Task ConnectionFailedAsync(DbConnection connection, ConnectionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        InvalidateOnAuthenticationFailure(connection, eventData.Exception);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Fails with the missing provider named. The context knows its database, while the connection alone could only be reported as unsupported.
    /// </summary>
    /// <param name="eventData">The event data of the connection being opened.</param>
    static void EnsureProviderFor(ConnectionEventData? eventData) =>
        DatabaseProviders.ForProviderName(eventData?.Context?.Database.ProviderName);

    ConnectionRequest RequestFor(DbConnection connection) =>
        ConnectionRequest.ForTenant(connection.GetConnectionStorage(), ConnectionPurposeScope.Current, ConnectionTenantScope.Current ?? tenantIdAccessor.Current);

    void Apply(DbConnection connection, ResolvedConnection resolved)
    {
        var configured = _configured.GetValue(connection, static _ => _.ConnectionString);
        connection.ApplyResolvedConnection(configured, resolved);
    }

    void InvalidateOnAuthenticationFailure(DbConnection connection, Exception exception)
    {
        if (IsAuthenticationFailure(exception))
        {
            resolver.Invalidate(RequestFor(connection));
        }
    }
}
