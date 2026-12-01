// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_CachingConnectionResolver.when_resolving;

public class beyond_the_capacity_while_resolving : given.a_bounded_caching_connection_resolver
{
    readonly TaskCompletionSource<ResolvedConnection> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ResolvedConnection> _second = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ResolvedConnection[] _results;

    protected override int Capacity => 1;

    void Establish()
    {
        _inner.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope["tenant"] == "first"), Arg.Any<CancellationToken>()).Returns(_first.Task);
        _inner.Resolve(Arg.Is<ConnectionRequest>(_ => _.Scope["tenant"] == "second"), Arg.Any<CancellationToken>()).Returns(_second.Task);
    }

    async Task Because()
    {
        var waiting = new[]
        {
            _resolver.Resolve(ForTenant("first")),
            _resolver.Resolve(ForTenant("second")),
            _resolver.Resolve(ForTenant("first")),
            _resolver.Resolve(ForTenant("second"))
        };
        _first.SetResult(new(Database: "first"));
        _second.SetResult(new(Database: "second"));
        _results = await Task.WhenAll(waiting);
    }

    [Fact] void should_share_the_resolution_of_the_first() => ResolutionsFor("first").ShouldEqual(1);
    [Fact] void should_share_the_resolution_of_the_second() => ResolutionsFor("second").ShouldEqual(1);
    [Fact] void should_return_each_resolution_to_its_requests() => string.Join(',', _results.Select(_ => _.Database)).ShouldEqual("first,second,first,second");
}
