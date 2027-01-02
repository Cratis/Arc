// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

/// <summary>
/// A subscribe request is answered as soon as the subscription is established, and its services are disposed with it. The
/// query it subscribed keeps running and uses its dependencies every time it reads again, so it has to be performed through
/// the subscription's own scope, which lives until the subscription ends.
/// </summary>
public class and_the_subscribe_request_has_ended : given.a_scoped_subscription_container
{
    IServiceProvider _performedWith;
    ScopedProbe _dependency;

    void Establish()
    {
        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _performedWith = call.Arg<IServiceProvider>();
                _dependency = _performedWith.GetRequiredService<ScopedProbe>();
                _resolvedDuringPerform.Enqueue(_httpRequestContextAccessor.Current.RequestServices.GetRequiredService<ScopedProbe>());
                return _performResult(call.Arg<CancellationToken>());
            });
    }

    async Task Because() => await RunConnection(() => Task.CompletedTask);

    [Fact] void should_not_perform_the_query_with_the_services_of_the_subscribe_request() => _performedWith.ShouldNotBeSame(_admissionServices);
    [Fact] void should_give_the_query_the_dependencies_of_its_subscription() => _dependency.ShouldBeSame(_resolvedDuringPerform.Single());
    [Fact] void should_not_give_the_query_a_dependency_of_the_root_container() => _dependency.ShouldNotBeSame(_rootProbe);
}
