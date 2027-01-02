// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Queries.for_ObservableQueryDemultiplexer.when_handling_sse_subscribe;

/// <summary>
/// A subscribe request is answered as soon as the subscription is established, and its services are disposed with it. The
/// query it subscribed keeps running and uses its dependencies every time it reads again, so it has to be performed with
/// services that live as long as the stream does.
/// </summary>
public class and_the_subscribe_request_has_ended : given.a_scoped_subscription_container
{
    IServiceProvider _performedWith;

    void Establish()
    {
        _streamServices = new ServicesOfTheStream(_guardedServiceProvider);
        _queryPipeline.Perform(Arg.Any<FullyQualifiedQueryName>(), Arg.Any<QueryArguments>(), Arg.Any<Paging>(), Arg.Any<Sorting>(), Arg.Any<IServiceProvider>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _performedWith = call.Arg<IServiceProvider>();
                return _performResult(call.Arg<CancellationToken>());
            });
    }

    async Task Because() => await RunConnection(() => Task.CompletedTask);

    [Fact] void should_perform_the_query_with_the_services_of_the_stream() => _performedWith.ShouldBeSame(_streamServices);
    [Fact] void should_not_perform_the_query_with_the_services_of_the_subscribe_request() => _performedWith.ShouldNotBeSame(_admissionServices);

    sealed class ServicesOfTheStream(IServiceProvider services) : IServiceProvider
    {
        public object? GetService(Type serviceType) => services.GetService(serviceType);
    }
}
