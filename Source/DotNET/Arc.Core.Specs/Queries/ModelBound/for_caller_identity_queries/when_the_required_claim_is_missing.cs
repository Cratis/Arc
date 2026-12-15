// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_caller_identity_queries;

public class when_the_required_claim_is_missing : given.a_caller_identity_query
{
    bool _dependencyResolved;
    QueryResult _stagedResult;
    QueryResult _hostedResult;

    async Task Because()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));
        _stagedResult = await Perform<ReadModel>(principal, new QueryArguments { ["pageSize"] = "invalid" }, RegisterDependency, hosted: false);
        _hostedResult = await Perform<ReadModel>(principal, new QueryArguments { ["pageSize"] = "invalid" }, RegisterDependency, hosted: true);
    }

    [Fact] void should_refuse_to_resolve_query_dependencies() => _dependencyResolved.ShouldBeFalse();
    [Fact] void should_refuse_the_query_as_unauthorized() => _stagedResult.IsAuthorized.ShouldBeFalse();
    [Fact] void should_refuse_the_query_as_unauthorized_even_hostedResult() => _hostedResult.IsAuthorized.ShouldBeFalse();

    void RegisterDependency(IServiceCollection services) => services.AddScoped<Dependency>(_ =>
    {
        _dependencyResolved = true;
        throw new InvalidOperationException();
    });

    public record Dependency;

    public record ReadModel(string Id)
    {
        public static ReadModel Query(int pageSize, Dependency dependency, [CallerIdentity(CallerIdentityPart.Id)] string callerId) => new(callerId);
    }
}
