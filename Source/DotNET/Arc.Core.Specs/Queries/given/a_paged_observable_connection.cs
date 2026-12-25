// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using System.Security.Claims;
using System.Text.Json;
using Cratis.Arc.Http;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.given;

public class a_paged_observable_connection : Specification
{
    protected static readonly PagingInfo ExpectedPaging = new(2, 10, 73);

    protected static object? EmittedValue(string shape) => shape switch
    {
        "collection" => (int[])[1, 2],
        "string" => "result",
        "value" => 42,
        _ => null
    };

    protected static async Task<PagingInfo> CapturePaging(object? value, bool useSse)
    {
        using var subject = new BehaviorSubject<object?>(value);
        var sent = new TaskCompletionSource<PagingInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        await RunConnection(subject, useSse, RecordPaging, _ => sent.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        return await sent.Task;

        Task RecordPaging(QueryResult result)
        {
            sent.TrySetResult(result.Paging);
            return Task.CompletedTask;
        }
    }

    protected static async Task<long[]> CaptureTotalsOfOverlappingEmissions(bool useSse)
    {
        using var subject = new Subject<object?>();
        var firstSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var totals = new List<long>();
        await RunConnection(subject, useSse, RecordTotal, Emit);

        return [.. totals];

        async Task RecordTotal(QueryResult result)
        {
            totals.Add(result.Paging.TotalItems);
            if (totals.Count == 1)
            {
                firstSent.TrySetResult();
                await release.Task;
            }
            else if (totals.Count == 3)
            {
                allSent.TrySetResult();
            }
        }

        async Task Emit(QueryContext queryContext)
        {
            try
            {
                queryContext.TotalItems = 31;
                subject.OnNext(new[] { "first" });
                await firstSent.Task.WaitAsync(TimeSpan.FromSeconds(5));
                queryContext.TotalItems = 47;
                subject.OnNext(new[] { "second" });
                queryContext.TotalItems = 53;
                subject.OnNext(new[] { "third" });
            }
            finally
            {
                release.TrySetResult();
            }

            await allSent.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    protected static async Task<long> CaptureTotalOfReplayedPage(bool useSse, int total, int nextTotal)
    {
        using var subject = new BehaviorSubject<object?>(null);
        var sent = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        await RunConnection(subject, useSse, RecordTotal, _ => sent.Task.WaitAsync(TimeSpan.FromSeconds(5)), BeforeConnecting);

        return await sent.Task;

        Task RecordTotal(QueryResult result)
        {
            sent.TrySetResult(result.Paging.TotalItems);
            return Task.CompletedTask;
        }

        void BeforeConnecting(QueryContext queryContext)
        {
            subject.OnNext(PageProvider.PageOf(queryContext, total, "current"));
            PageProvider.Count(queryContext, nextTotal);
        }
    }

    static async Task RunConnection(
        ISubject<object?> subject,
        bool useSse,
        Func<QueryResult, Task> send,
        Func<QueryContext, Task> emit,
        Action<QueryContext>? beforeConnecting = null)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var queryContext = new QueryContext("TestQuery", CorrelationId.New(), new Paging(2, 10, true), Sorting.None)
        {
            TotalItems = 73
        };
        var context = Substitute.For<IHttpRequestContext>();
        context.RequestServices.Returns(services);
        context.RequestAborted.Returns(CancellationToken.None);
        context.User.Returns(new ClaimsPrincipal());
        var interceptors = Substitute.For<IReadModelInterceptors>();
        interceptors.Intercept(Arg.Any<Type>(), Arg.Any<IEnumerable<object>>(), Arg.Any<IServiceProvider>())
            .Returns(call => Task.FromResult(call.ArgAt<IEnumerable<object>>(1)));
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.ApplicationStopping.Returns(CancellationToken.None);
        var guards = Substitute.For<IObservableQueryEmissionGuards>();
        var accessor = Substitute.For<IHttpRequestContextAccessor>();
        IClientObservable observable;
        if (useSse)
        {
            var options = Options.Create(new ArcOptions());
            context.Write(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                var result = JsonSerializer.Deserialize<QueryResult>(call.Arg<string>()["data: ".Length..].Trim(), options.Value.JsonSerializerOptions)!;
                return send(result);
            });
            observable = new ClientObservableSSE<object?>(queryContext, subject, interceptors, accessor, options, lifetime, guards, Substitute.For<ILogger<ClientObservableSSE<object?>>>());
        }
        else
        {
            var socket = Substitute.For<IWebSocket>();
            var sockets = Substitute.For<IWebSocketContext>();
            sockets.AcceptWebSocket().Returns(socket);
            context.WebSockets.Returns(sockets);
            var incoming = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = Substitute.For<IWebSocketConnectionHandler>();
            handler.HandleIncomingMessages(Arg.Any<IWebSocket>(), Arg.Any<SemaphoreSlim>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    await using var registration = call.Arg<CancellationToken>().Register(() => incoming.TrySetResult());
                    await incoming.Task;
                });
            handler.SendMessage(Arg.Any<IWebSocket>(), Arg.Any<QueryResult>(), Arg.Any<SemaphoreSlim>(), Arg.Any<CancellationToken>()).Returns(async call =>
            {
                await send(call.Arg<QueryResult>());
                return null;
            });
            observable = new ClientObservable<object?>(queryContext, subject, interceptors, accessor, handler, lifetime, guards, Substitute.For<ILogger<ClientObservable<object?>>>());
        }

        beforeConnecting?.Invoke(queryContext);
        var connection = observable.HandleConnection(context);
        try
        {
            await emit(queryContext);
        }
        finally
        {
            subject.OnCompleted();
            await connection.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
