// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Connections.for_CachingConnectionResolver.when_resolving;

public class for_distinct_scopes : given.a_caching_connection_resolver
{
    ConnectionRequest _first;
    ConnectionRequest _second;
    ResolvedConnection _firstResult;
    ResolvedConnection _secondResult;

    void Establish()
    {
        _first = _request with { Scope = new Dictionary<string, string> { ["label"] = "blue|zone=west" } };
        _second = _request with { Scope = new Dictionary<string, string> { ["label"] = "blue", ["zone"] = "west" } };
        _inner.Resolve(_first, Arg.Any<CancellationToken>()).Returns(new ResolvedConnection(Database: "first"));
        _inner.Resolve(_second, Arg.Any<CancellationToken>()).Returns(new ResolvedConnection(Database: "second"));
    }

    async Task Because()
    {
        _firstResult = await _resolver.Resolve(_first);
        _secondResult = await _resolver.Resolve(_second);
    }

    [Fact] void should_use_the_first_scope_for_its_connection() => _firstResult.Database.ShouldEqual("first");
    [Fact] void should_use_the_second_scope_for_its_connection() => _secondResult.Database.ShouldEqual("second");
}
