// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Authorization;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Http;
using Cratis.Arc.Queries.for_QueryEndpointMapper.given;
using Cratis.Arc.Validation;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Commands.for_CommandEndpointMapper;

public class when_a_custom_pipeline_returns_a_retryable_failure : Specification
{
    (IHttpRequestContext Context, CommandResult Written) _withDelay;
    (IHttpRequestContext Context, CommandResult Written) _withZeroDelay;
    (IHttpRequestContext Context, CommandResult Written) _withoutDelay;

    async Task Because()
    {
        _withDelay = await Execute(TimeSpan.FromMilliseconds(1500), registerExceptionMapper: true);
        _withZeroDelay = await Execute(TimeSpan.Zero);
        _withoutDelay = await Execute(null);
    }

    [Fact] void should_ignore_the_exception_mappers_retry_header() => _withDelay.Context.DidNotReceive().SetResponseHeader("Retry-After", "5");

    [Theory]
    [InlineData(1500)]
    [InlineData(0)]
    [InlineData(null)]
    void should_report_service_unavailable(int? milliseconds) => ResponseFor(milliseconds).Context.Received(1).SetStatusCode(503);

    [Theory]
    [InlineData(1500, "2")]
    [InlineData(0, "0")]
    [InlineData(null, null)]
    void should_write_the_retry_header_when_a_delay_is_supplied(int? milliseconds, string? expectedHeader)
    {
        var (context, _) = ResponseFor(milliseconds);
        if (expectedHeader is null)
        {
            context.DidNotReceive().SetResponseHeader("Retry-After", Arg.Any<string>());
        }
        else
        {
            context.Received(1).SetResponseHeader("Retry-After", expectedHeader);
        }
    }

    [Theory]
    [InlineData(1500)]
    [InlineData(0)]
    [InlineData(null)]
    void should_write_the_delay_in_the_result(int? milliseconds) =>
        ResponseFor(milliseconds).Written.RetryAfter.ShouldEqual(milliseconds.HasValue ? TimeSpan.FromMilliseconds(milliseconds.Value) : null);

    static async Task<(IHttpRequestContext, CommandResult)> Execute(TimeSpan? delay, bool registerExceptionMapper = false)
    {
        var id = CorrelationId.New();
        var result = delay is { } value ? CommandResult.Retryable(id, "x", value) : CommandResult.Retryable(id, "x");
        var pipeline = Substitute.For<ICommandPipeline>();
        pipeline.Execute(Arg.Any<object>(), Arg.Any<IServiceProvider>(), Arg.Any<ValidationResultSeverity?>()).Returns(result);
        var handler = Substitute.For<ICommandHandler>();
        handler.CommandType.Returns(typeof(SomeCommand));
        handler.Location.Returns(["Features", "Commands"]);
        var handlers = Substitute.For<ICommandHandlerProviders>();
        handlers.Handlers.Returns([handler]);
        var correlation = Substitute.For<ICorrelationIdAccessor>();
        correlation.Current.Returns(id);
        var serviceCollection = new ServiceCollection()
            .AddLogging()
            .AddSingleton(handlers)
            .AddSingleton(pipeline)
            .AddSingleton(correlation)
            .AddSingleton(Options.Create(new ArcOptions { ExposeExceptionDetails = true }))
            .AddSingleton(new AuthorizationDeclarations(new KnownInstancesOf<IAnonymousEvaluator>([]), new KnownInstancesOf<IAuthorizationAttributeEvaluator>([])));
        if (registerExceptionMapper)
        {
            var exception = new InvalidOperationException("private failure detail");
            var mapped = new ExceptionResponse(HttpStatusCode.ServiceUnavailable, "mapped_failure", new Dictionary<string, string> { ["Retry-After"] = "5" });
            result.ExceptionResponseCandidate = new ExceptionResponseCandidate(exception) { IsAttempted = true, Response = mapped };
            var exceptionMapper = Substitute.For<IExceptionResponseMapper>();
            exceptionMapper.TryMap(exception, out Arg.Any<ExceptionResponse>()).Returns(call =>
            {
                call[1] = mapped;
                return true;
            });
            serviceCollection.AddSingleton<IInstancesOf<IExceptionResponseMapper>>(new KnownInstancesOf<IExceptionResponseMapper>([exceptionMapper]));
        }

        await using var services = serviceCollection.BuildServiceProvider();
        var mapper = new a_recording_endpoint_mapper();
        mapper.MapCommandEndpoints(services);
        var context = Substitute.For<IHttpRequestContext>();
        context.RequestServices.Returns(services);
        context.Headers.Returns(new Dictionary<string, string>());
        context.ReadBodyAsJson(typeof(SomeCommand), Arg.Any<CancellationToken>()).Returns(new SomeCommand(0, string.Empty));
        CommandResult written = null!;
        context.WriteResponseAsJson(Arg.Any<object?>(), Arg.Any<Type>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            written = (CommandResult)call[0]!;
            return Task.CompletedTask;
        });
        await mapper.Mapped[0].Handler(context);
        return (context, written);
    }

    (IHttpRequestContext Context, CommandResult Written) ResponseFor(int? milliseconds) => milliseconds switch
    {
        1500 => _withDelay,
        0 => _withZeroDelay,
        _ => _withoutDelay
    };
}
