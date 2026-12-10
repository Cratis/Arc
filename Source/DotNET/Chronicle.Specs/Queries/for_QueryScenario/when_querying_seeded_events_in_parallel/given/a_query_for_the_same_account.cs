// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Chronicle.Testing.Queries;
using Cratis.Arc.Http;
using Cratis.Arc.Queries;
using Cratis.Arc.Testing.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_querying_seeded_events_in_parallel.given;

public class a_query_for_the_same_account : Specification
{
    static readonly Barrier _bothSeeded = new(2);

    protected static readonly ParallelAccountId AccountId = new("parallel-query-account");

    readonly QueryScenario<ParallelAccount> _scenario = new();
    readonly CurrentPrincipalAccessor _principalAccessor = new(new HttpRequestContextAccessor());

    protected void Seed()
    {
        _scenario.Services.AddArcAuthorizationPolicy<AllowGuestPolicy>(nameof(AllowGuestPolicy), evaluatesAnonymous: true);
        _scenario.Services.AddSingleton<ICurrentPrincipalAccessor>(_principalAccessor);
        _scenario.Given.ForEventSource(AccountId).Events(new ParallelAccountChanged(AccountId));
    }

    protected async Task<QueryResult> Query(string name)
    {
        using var scope = _principalAccessor.BeginScope(new ClaimsPrincipal(new ClaimsIdentity([], null)));
        if (!_bothSeeded.SignalAndWait(TimeSpan.FromSeconds(15)))
        {
            throw new TimeoutException();
        }

        return await _scenario.Perform(name, new QueryArguments { ["accountId"] = AccountId });
    }

    void Destroy() => _scenario.Dispose();
}
