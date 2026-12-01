// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_CachingConnectionResolver.when_resolving;

public class beyond_the_capacity : given.a_bounded_caching_connection_resolver
{
    protected override int Capacity => 2;

    async Task Because()
    {
        await _resolver.Resolve(ForTenant("first"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await _resolver.Resolve(ForTenant("second"));
        _time.Advance(TimeSpan.FromSeconds(1));
        await _resolver.Resolve(ForTenant("third"));
        await _resolver.Resolve(ForTenant("second"));
        await _resolver.Resolve(ForTenant("third"));
        await _resolver.Resolve(ForTenant("first"));
    }

    [Fact] void should_keep_no_more_than_the_capacity() => _resolver.Count.ShouldEqual(2);
    [Fact] void should_serve_the_second_from_the_cache() => ResolutionsFor("second").ShouldEqual(1);
    [Fact] void should_serve_the_third_from_the_cache() => ResolutionsFor("third").ShouldEqual(1);
    [Fact] void should_resolve_the_entry_that_expired_soonest_again() => ResolutionsFor("first").ShouldEqual(2);
}
