// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

public class and_query_policy_resolution_fails_for_an_unknown_connection : given.a_guarded_sse_connection
{
    const string QueryId = "unknown-connection";

    void Establish()
    {
        _queryIds = [];
        _admissionServices = new ServiceCollection().AddSingleton(_fallbackAuthorization).BuildServiceProvider();
    }

    protected override void ConfigureGuards(IServiceCollection services, List<Type> guardTypes)
    {
        ConfigureGuestQuery(services);
        var runtime = Substitute.For<IAuthorizationPolicyRuntime>();
        runtime.Resolve(Arg.Any<IReadOnlyList<AuthorizationRequirement>>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<IAuthorizationPolicyResolution>(new PolicyProviderUnavailable()));
        services.AddSingleton(runtime);
    }

    async Task Because() => await RunConnection(async () =>
    {
        _connectionId = "unknown";
        await _hub.HandleSSESubscribe(CreateSubscribeContext(QueryId));
    });

    [Fact] void should_report_the_connection_as_not_found() => _subscribeStatusCodes[QueryId].ShouldEqual(404);

    class PolicyProviderUnavailable : Exception;
}
