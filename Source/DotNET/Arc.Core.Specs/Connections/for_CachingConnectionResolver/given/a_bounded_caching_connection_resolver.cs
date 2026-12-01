// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Time.Testing;

namespace Cratis.Arc.Connections.for_CachingConnectionResolver.given;

public class a_bounded_caching_connection_resolver : Specification
{
    protected static readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);
    protected IConnectionResolver _inner;
    protected FakeTimeProvider _time;
    protected CachingConnectionResolver _resolver;

    protected virtual int Capacity => CachingConnectionResolver.DefaultCapacity;

    void Establish()
    {
        _time = new(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero));
        _inner = Substitute.For<IConnectionResolver>();
        _inner.Resolve(Arg.Any<ConnectionRequest>(), Arg.Any<CancellationToken>()).Returns(_ => new ResolvedConnection(Database: TenantOf(_.Arg<ConnectionRequest>())));
        _resolver = new(_inner, _cacheDuration, _time, Capacity);
    }

    protected static ConnectionRequest ForTenant(string tenant) =>
        new(WellKnownConnectionStorage.SqlServer, ConnectionPurpose.Runtime, new Dictionary<string, string> { ["tenant"] = tenant });

    protected int ResolutionsFor(string tenant) =>
        _inner.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IConnectionResolver.Resolve) && TenantOf((ConnectionRequest)_.GetArguments()[0]!) == tenant);

    static string TenantOf(ConnectionRequest request) => request.Scope["tenant"];
}
