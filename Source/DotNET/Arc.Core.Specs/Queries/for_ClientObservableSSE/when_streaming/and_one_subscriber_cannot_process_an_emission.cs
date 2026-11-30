// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.Http;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.for_ClientObservableSSE.when_streaming;

public class and_one_subscriber_cannot_process_an_emission
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_end_only_the_failed_connection(bool failWhileWriting)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var failedScope = services.CreateAsyncScope();
        await using var healthyScope = services.CreateAsyncScope();
        using var subject = new Subject<int>();
        var interceptors = Substitute.For<IReadModelInterceptors>();
        interceptors.Intercept(Arg.Any<Type>(), Arg.Any<IEnumerable<object>>(), Arg.Any<IServiceProvider>())
            .Returns(call => Task.FromResult(call.Arg<IEnumerable<object>>()));
        var failedRequest = CreateRequest(failedScope.ServiceProvider, timeout.Token);
        if (failWhileWriting)
        {
            failedRequest.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new IOException()));
        }
        else
        {
            interceptors.Intercept(Arg.Any<Type>(), Arg.Any<IEnumerable<object>>(), failedScope.ServiceProvider)
                .Returns(Task.FromException<IEnumerable<object>>(new InvalidOperationException()));
        }

        var healthyRequest = CreateRequest(healthyScope.ServiceProvider, timeout.Token);
        var healthyUpdate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        healthyRequest.Write(Arg.Is<string>(frame => frame.Contains("\"data\":2", StringComparison.Ordinal)), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                healthyUpdate.TrySetResult();
                return Task.CompletedTask;
            });
        var observable = new ClientObservableSSE<int>(
            new QueryContext("Controller.Watch", CorrelationId.New(), Paging.NotPaged, Sorting.None),
            subject,
            interceptors,
            Substitute.For<IHttpRequestContextAccessor>(),
            Options.Create(new ArcOptions()),
            Substitute.For<IHostApplicationLifetime>(),
            Substitute.For<IObservableQueryEmissionGuards>(),
            Substitute.For<ILogger<ClientObservableSSE<int>>>());

        var failedConnection = observable.HandleConnection(failedRequest);
        var healthyConnection = observable.HandleConnection(healthyRequest);
        try
        {
            subject.OnNext(1);
            await failedConnection.WaitAsync(timeout.Token);
            subject.OnNext(2);
            await healthyUpdate.Task.WaitAsync(timeout.Token);
            healthyConnection.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            subject.OnCompleted();
            await Task.WhenAll(failedConnection, healthyConnection).WaitAsync(timeout.Token);
        }
    }

    static IHttpRequestContext CreateRequest(IServiceProvider services, CancellationToken cancellationToken)
    {
        var request = Substitute.For<IHttpRequestContext>();
        request.RequestServices.Returns(services);
        request.RequestAborted.Returns(cancellationToken);
        request.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        return request;
    }
}
