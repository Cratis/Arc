// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_CachingConnectionResolver.when_resolving;

public class beyond_the_capacity_with_expired_entries : given.a_bounded_caching_connection_resolver
{
    protected override int Capacity => 2;

    void Establish() =>
        _inner.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope["tenant"] != "third"), Arg.Any<CancellationToken>())
            .Returns(_ => new ResolvedConnection(ExpiresAt: _time.GetUtcNow() + CachingConnectionResolver.ExpiryMargin + TimeSpan.FromSeconds(30)));

    async Task Because()
    {
        await _resolver.Resolve(ForTenant("first"));
        await _resolver.Resolve(ForTenant("second"));
        _time.Advance(TimeSpan.FromSeconds(31));
        await _resolver.Resolve(ForTenant("third"));
    }

    [Fact] void should_drop_every_expired_entry() => _resolver.Count.ShouldEqual(1);
}
