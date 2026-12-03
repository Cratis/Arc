// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_CachingConnectionResolver;

public class when_time_passes : given.a_bounded_caching_connection_resolver
{
    int _afterTheFirstExpires;
    int _afterBothExpire;

    async Task Because()
    {
        await _resolver.Resolve(ForTenant("first"));
        _time.Advance(TimeSpan.FromMinutes(1));
        await _resolver.Resolve(ForTenant("second"));
        _time.Advance(_cacheDuration - TimeSpan.FromMinutes(1));
        _afterTheFirstExpires = _resolver.Count;
        _time.Advance(_cacheDuration);
        _afterBothExpire = _resolver.Count;
    }

    [Fact] void should_drop_an_expired_entry_without_it_being_requested() => _afterTheFirstExpires.ShouldEqual(1);
    [Fact] void should_drop_every_expired_entry_eventually() => _afterBothExpire.ShouldEqual(0);
}
