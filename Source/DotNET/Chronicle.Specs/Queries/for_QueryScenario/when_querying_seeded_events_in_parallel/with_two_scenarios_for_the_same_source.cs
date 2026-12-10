// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Queries;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_querying_seeded_events_in_parallel;

public class with_two_scenarios_for_the_same_source : Specification
{
    readonly ParallelAccountId _source = new(EventSourceId.New().Value);
    readonly ParallelAccountId _firstAccount = new("first-account");
    readonly ParallelAccountId _secondAccount = new("second-account");
    readonly QueryScenario<ParallelAccount> _first = new();
    readonly QueryScenario<ParallelAccount> _second = new();
    QueryResult[] _results = [];

    void Establish()
    {
        Seed(_first, _firstAccount);
        Seed(_second, _secondAccount);
    }

    async Task Because()
    {
        // Meet at the reads, after both query pipelines have started, regardless of xUnit scheduling.
        using var beforeRead = new Barrier(2);
        _first.Services.AddSingleton(beforeRead);
        _second.Services.AddSingleton(beforeRead);
        var first = Task.Run(() => Perform(_first, nameof(ParallelAccount.ById)));
        var second = Task.Run(() => Perform(_second, nameof(ParallelAccount.ByAlternativeId)));
        _results = await Task.WhenAll(first, second);
    }

    [Fact]
    void should_return_the_account_seeded_by_each_scenario()
    {
        Assert.All(_results, result => Assert.True(result.IsSuccess, string.Join("; ", result.ExceptionMessages)));
        _results.Select(result => (result.Data as ParallelAccount)?.AccountId).ShouldEqual([_firstAccount, _secondAccount]);
    }

    void Destroy()
    {
        _first.Dispose();
        _second.Dispose();
    }

    void Seed(QueryScenario<ParallelAccount> scenario, ParallelAccountId account)
    {
        var caller = Substitute.For<ICurrentPrincipalAccessor>();
        caller.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity()));
        scenario.Services.AddSingleton(caller);
        scenario.Services.AddArcAuthorizationPolicy<AllowGuestPolicy>(nameof(AllowGuestPolicy), evaluatesAnonymous: true);
        scenario.Given.ForEventSource(_source).Events(new ParallelAccountChanged(account));
    }

    Task<QueryResult> Perform(QueryScenario<ParallelAccount> scenario, string query) =>
        scenario.Perform(query, new QueryArguments { ["accountId"] = _source });
}
